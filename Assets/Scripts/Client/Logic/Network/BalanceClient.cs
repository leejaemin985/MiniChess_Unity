using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 경기의 수치(GameBalance)를 해시로 찾아 준다. 서버는 해시만 알리므로(ContentRelease.BalanceHash), 가진 것이면 바로 쓰고 없을 때만 받는다.
    /// 가진 것은 빌드의 프리셋, 기기에 간직한 것(로비에서 마지막으로 받은 것), 앱을 켠 뒤 받은 것이다. 로비(ContentClient)와 온라인 경기(OnlineMatchClient)가 같이 쓴다.
    /// </summary>
    public sealed class BalanceClient
    {
        private readonly IHttpTransport _http;
        private readonly IContentStore _store;
        private readonly IClientLog _log;
        private readonly Dictionary<string, GameBalance> _known = new Dictionary<string, GameBalance>();

        /// <param name="http">HTTP 요청을 보내는 곳.</param>
        /// <param name="store">로비에서 받은 수치를 간직하는 곳(콘텐츠를 간직하는 곳과 다른 것).</param>
        public BalanceClient(IHttpTransport http, IContentStore store, IClientLog log)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            Add(GameBalance.Preset);
            Add(GameBalance.Read(_store.Load()));
        }

        /// <summary>release 가 알리는 수치를 가진 것에서 찾아 채운다(ContentRelease.Balance). 없으면 false 이고, Fetch 로 받아야 한다.</summary>
        public bool TryFill(ContentRelease release)
        {
            if (release.BalanceHash == null || !_known.TryGetValue(release.BalanceHash, out GameBalance balance))
                return false;

            release.Balance = balance;
            return true;
        }

        /// <summary>release 가 알리는 수치를 그 서버에서 받아 채우고 done(true) 를 부른다. 받지 못했거나 해시가 다르면 로그를 남기고 done(false).</summary>
        public void Fetch(Uri lobby, ContentRelease release, Action<bool> done)
        {
            _http.Send("GET", ServerAddress.HttpUri(lobby, $"{ProtocolInfo.BalancePath}/{release.BalanceHash}"), null, null, (status, body) =>
            {
                GameBalance balance = status == 200 ? GameBalance.Read(body) : null;
                if (balance == null || balance.Hash != release.BalanceHash)
                {
                    _log.Warning($"[BalanceClient] 수치 {release.BalanceHash} 를 받지 못했습니다: {(status == 200 ? "내용이 해시와 다름" : $"HTTP {status}")}");
                    done(false);
                    return;
                }

                Add(balance);
                release.Balance = balance;
                done(true);
            });
        }

        /// <summary>다음에 켤 때도 쓰도록 기기에 간직한다(하나만. 프리셋은 빌드에 있으므로 간직하지 않는다).</summary>
        public void Keep(GameBalance balance)
        {
            if (balance.Hash != GameBalance.Preset.Hash)
                _store.Save(balance.Text);
        }

        private void Add(GameBalance balance)
        {
            if (balance != null)
                _known[balance.Hash] = balance;
        }
    }
}
