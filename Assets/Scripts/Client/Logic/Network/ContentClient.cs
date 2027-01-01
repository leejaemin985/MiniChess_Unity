using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 게시된 콘텐츠(켜진 캐릭터와 스펠, 수치, 써야 할 자원)를 서버에서 받아 둔다. 로비에서 미리 받을 캐릭터 정보, 로컬 경기, 자원 맞추기(GameSession.Content)가 이것을 쓴다.
    /// 온라인 경기는 이것이 아니라 그 경기의 것(MatchStartedMessage.Content)을 쓴다.
    /// 서버에 닿지 못했거나 받은 것을 쓸 수 없으면(이 빌드에 없는 Id 등) 로그만 남기고 지금 것을 그대로 쓴다.
    /// 수치는 해시로 오므로 가진 것이 아니면 이어서 받고(BalanceClient), 다 받은 뒤에 바꾼다.
    /// 처음에는 마지막으로 받아 간직한 것(IContentStore)이고, 받은 적이 없으면 이 빌드에 든 전부다.
    /// </summary>
    public sealed class ContentClient
    {
        private readonly IHttpTransport _http;
        private readonly IContentStore _store;
        private readonly BalanceClient _balances;
        private readonly IClientLog _log;

        /// <summary>요청 차례. 새로 받으면 늘어, 늦게 온 앞 요청의 답을 버린다.</summary>
        private int _attempt;

        /// <param name="http">HTTP 요청을 보내는 곳(Unity 는 UnityHttpTransport).</param>
        /// <param name="store">받은 것을 간직하는 곳(Unity 는 PlayerPrefsContent).</param>
        /// <param name="balances">수치를 찾거나 받는 곳.</param>
        public ContentClient(IHttpTransport http, IContentStore store, BalanceClient balances, IClientLog log)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _balances = balances ?? throw new ArgumentNullException(nameof(balances));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            ContentRelease stored = Read(_store.Load(), out _);
            Current = stored != null && _balances.TryFill(stored) ? stored : ContentRelease.All();
        }

        /// <summary>지금 쓰는 콘텐츠.</summary>
        public ContentRelease Current { get; private set; }

        /// <summary>서버에서 쓸 수 있는 콘텐츠를 받았다(앞의 것과 같을 때도. Current 를 다시 읽는다).</summary>
        public event Action Received;

        /// <summary>lobbyUrl 서버의 게시된 콘텐츠(ProtocolInfo.ContentPath)를 받는다.</summary>
        public void Refresh(string lobbyUrl)
        {
            int attempt = ++_attempt;
            if (!ServerAddress.TryGetLobbyUri(lobbyUrl, out Uri lobby))
                return;

            _http.Send("GET", ServerAddress.HttpUri(lobby, ProtocolInfo.ContentPath), null, null, (status, body) =>
            {
                if (attempt == _attempt)
                    Receive(attempt, lobby, status, body);
            });
        }

        private void Receive(int attempt, Uri lobby, int status, string body)
        {
            if (status != 200)
            {
                _log.Warning($"[ContentClient] 게시된 콘텐츠를 받지 못해 지금 것({Current.Number}번)을 씁니다: HTTP {status}");
                return;
            }

            ContentRelease release = Read(body, out string problem);
            if (release == null)
            {
                _log.Warning($"[ContentClient] 받은 콘텐츠를 쓸 수 없어 지금 것({Current.Number}번)을 씁니다: {problem}");
                return;
            }

            if (_balances.TryFill(release))
            {
                Use(release, body);
                return;
            }

            _balances.Fetch(lobby, release, received =>
            {
                if (received && attempt == _attempt)
                    Use(release, body);
            });
        }

        private void Use(ContentRelease release, string body)
        {
            Current = release;
            _balances.Keep(release.Balance);
            _store.Save(body);
            Received?.Invoke();
        }

        /// <summary>JSON 을 읽는다. 이 빌드에서 쓸 수 없으면 null 과 이유.</summary>
        private static ContentRelease Read(string json, out string problem)
        {
            ContentRelease release = string.IsNullOrEmpty(json) ? null : ProtocolJson.DecodeBody<ContentRelease>(json);
            if (release == null)
            {
                problem = "내용이 없거나 형식이 잘못됨";
                return null;
            }

            IReadOnlyList<string> problems = release.FindProblems();
            problem = string.Join(", ", problems);
            return problems.Count == 0 ? release : null;
        }
    }
}
