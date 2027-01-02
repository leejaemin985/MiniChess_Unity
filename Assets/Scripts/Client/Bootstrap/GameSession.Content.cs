using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using MiniChess.Protocol;
using UnityEngine.SceneManagement;

namespace MiniChess.Client.Bootstrap
{
    // 자원 목록: 경기 씬이 시작할 때 쓸 목록을 정하고(OpenContent), 서버가 알린 것과 다르면 뒤에서 새로 준비한 뒤(SyncContent) 로비에서 경기 씬을 다시 열어 바꾼다.
    // 자원 받기: 로비에 들어오면 캐릭터 정보를 뒤에서 받고(PrepareLobby), 경기가 정해지면 맵과 전투 공용 자원을 받은 뒤 경기 화면을 열고, 편성이 공개되면 그 캐릭터들을 뒤에서 받는다.
    // 전투가 시작됐는데 캐릭터를 덜 받았으면 그 갱신부터 순서대로 미뤄 두었다가(_pendingUpdates) 다 받은 뒤 이어서 연출한다.
    // 기다리는 동안(IsPreparing)은 로딩 화면(LoadingView)이 덮는다. 서버의 제한 시간은 그동안에도 흐른다.
    public partial class GameSession
    {
        /// <summary>자원을 기다리는 경기 시작. 없으면 null.</summary>
        private GameController _pendingBegin;

        /// <summary>캐릭터 자원을 기다리는 갱신(온 순서). 하나라도 있으면 뒤에 온 것도 여기 선다.</summary>
        private readonly Queue<(GameController View, IReadOnlyList<GameEvent> Events)> _pendingUpdates =
            new Queue<(GameController, IReadOnlyList<GameEvent>)>();

        /// <summary>자원 목록을 정했는지. 그 전에는 자원을 불러오지 않는다.</summary>
        private bool _isContentOpen;

        /// <summary>서버가 알린 자원 목록을 준비하는 중인지(SyncContent 하나만 돈다).</summary>
        private bool _isSyncingContent;

        /// <summary>자원을 받는 중인지(PrepareRoutine 하나만 돈다).</summary>
        private bool _isLoadingContent;

        /// <summary>경기를 이어가려면 자원을 더 받아야 해서 화면이 기다리는 중인지. 그동안은 입력을 받지 않는다.</summary>
        public bool IsPreparing => _pendingBegin != null || _pendingUpdates.Count > 0;

        /// <summary>자원을 받지 못해 멈췄는지. RetryContent 로 다시 받는다.</summary>
        public bool HasContentFailed { get; private set; }

        /// <summary>받고 있는 자원의 진행률(0~1). 자원 목록을 정하기 전에는 아직 받기 시작하지 않았으므로 0.</summary>
        public float ContentProgress => _isContentOpen ? _content.Loader.Progress : 0f;

        /// <summary>받지 못한 자원을 다시 받는다.</summary>
        public void RetryContent()
        {
            PrepareContent();
        }

        /// <summary>경기 씬이 시작할 때: 쓸 자원 목록을 정하고 로비 자원을 받기 시작한다.</summary>
        private IEnumerator OpenContent()
        {
            yield return ContentCatalog.Open(NetworkSettings.ContentUrl);
            _isContentOpen = true;
            OnReleaseReceived();
        }

        /// <summary>서버의 게시된 콘텐츠를 받았다(로비가 방 목록을 받을 때마다). 켜진 캐릭터의 정보를 받고, 서버가 알린 자원이 지금 것과 다르면 맞춘다.</summary>
        private void OnReleaseReceived()
        {
            if (!_isContentOpen)
                return;

            PrepareLobby();
            if (!_isSyncingContent)
                StartCoroutine(SyncContent());
        }

        /// <summary>
        /// 서버가 알린 자원 목록을 준비하고, 로비에서 쉬고 있으면 경기 씬을 다시 열어 그 자원으로 바꾼다(불러온 것을 모두 풀어야 바꿀 수 있다. 로그인은 이어진다).
        /// 그사이 대기방이나 경기에 들어갔으면 지금 자원을 계속 쓰고, 로비로 돌아와 콘텐츠를 다시 받을 때 바꾼다.
        /// </summary>
        private IEnumerator SyncContent()
        {
            _isSyncingContent = true;
            ContentAssets wanted;
            do
            {
                wanted = PublishedAssets();
                yield return ContentCatalog.Prepare(wanted);
            }
            while (!ContentAssets.AreSame(wanted, PublishedAssets())); // 준비하는 사이 서버가 다른 목록을 알렸으면 그것으로 다시 한다.
            _isSyncingContent = false;
            if (ContentCatalog.HasPending && Game == null && _pendingBegin == null && !HasConnection)
                SceneManager.LoadScene(gameObject.scene.name);
        }

        /// <summary>지금 게시된 콘텐츠가 이 앱에 알리는 자원 목록. 없으면 null(앱에 든 것).</summary>
        private ContentAssets PublishedAssets() => _release.Current.FindAssets(ContentCatalog.Platform, ContentCatalog.Compatibility);

        /// <summary>로비에 있는 동안 켜진 캐릭터의 정보를 미리 받는다(콘텐츠를 받을 때마다 다시 불려 없는 것만 더 받는다). 덜 받았거나 실패한 것은 경기에 들어갈 때 PrepareStage 가 이어서 받는다.</summary>
        private void PrepareLobby()
        {
            StartCoroutine(_content.PrepareCharacterInfo(_content.MissingCharacterInfo(_release.Current.Characters)));
        }

        /// <summary>지금 경기에 필요한데 아직 없는 자원을 받기 시작한다. 이미 받는 중이면 그것이 이어서 받는다.</summary>
        private void PrepareContent()
        {
            if (_isLoadingContent)
                return;

            HasContentFailed = false;
            _isLoadingContent = true;
            StartCoroutine(PrepareRoutine());
            if (IsPreparing)
                StatusChanged?.Invoke();
        }

        private IEnumerator PrepareRoutine()
        {
            while (!_isContentOpen)
                yield return null;

            // 받는 동안 경기가 바뀌거나 편성이 더 공개될 수 있으므로 한 단계를 마칠 때마다 필요한 것을 다시 본다.
            while (WantedState != null)
            {
                if (!IsStageReady(WantedState))
                {
                    yield return PrepareStage(WantedState);
                    if (WantedState != null && !IsStageReady(WantedState))
                        break;
                }
                else
                {
                    IReadOnlyCollection<string> missing = _content.MissingCharacters(MatchCharacters.Collect(WantedState));
                    if (missing.Count == 0)
                        break;

                    yield return _content.PrepareCharacters(missing);
                    if (_content.MissingCharacters(missing).Count > 0)
                    {
                        HasContentFailed = true;
                        break;
                    }

                    if (Game != null)
                        screen.CreateWaitingUnits();
                }

                ShowPending();
            }

            if (WantedState != null && !IsStageReady(WantedState))
                HasContentFailed = true;
            _isLoadingContent = false;
            ShowPending();
            StatusChanged?.Invoke();
        }

        /// <summary>그 상태의 경기 화면을 여는 데 필요한 맵, 전투 공용 자원, 캐릭터 정보가 있는지.</summary>
        private bool IsStageReady(GameState state)
        {
            return screen.IsMapLoaded && _content.Battle != null && _content.MissingCharacterInfo(MatchCharacters.CollectInfo(state)).Count == 0;
        }

        /// <summary>자원을 맞춰야 할 가장 최신 경기 상태. 경기가 없으면 null.</summary>
        private GameState WantedState
        {
            get
            {
                GameState latest = _pendingBegin?.State ?? State;
                foreach ((GameController view, _) in _pendingUpdates)
                    latest = view.State;
                return latest;
            }
        }

        private IEnumerator PrepareStage(GameState state)
        {
            // 맵, 캐릭터 정보, 공용 자원을 함께 받는다.
            UnityEngine.Coroutine map = StartCoroutine(screen.LoadMap(_content.Loader, mapScene));
            UnityEngine.Coroutine info = StartCoroutine(_content.PrepareCharacterInfo(_content.MissingCharacterInfo(MatchCharacters.CollectInfo(state))));
            yield return _content.PrepareCommon();
            yield return map;
            yield return info;
        }

        /// <summary>그 상태를 화면에 보일 자원이 다 있는지. 편성과 배치 단계는 캐릭터 모델을 보이지 않으므로 캐릭터를 기다리지 않는다.</summary>
        private bool CanShow(GameState state)
        {
            return IsStageReady(state)
                && (!MatchCharacters.NeedsBodies(state) || _content.MissingCharacters(MatchCharacters.Collect(state)).Count == 0);
        }

        /// <summary>기다리던 경기 시작과 갱신 중 자원이 갖춰진 것을 순서대로 보인다.</summary>
        private void ShowPending()
        {
            if (_pendingBegin != null && CanShow(_pendingBegin.State))
            {
                GameController begin = _pendingBegin;
                _pendingBegin = null;
                OpenMatch(begin);
            }

            while (_pendingUpdates.Count > 0 && CanShow(_pendingUpdates.Peek().View.State))
            {
                (GameController view, IReadOnlyList<GameEvent> events) = _pendingUpdates.Dequeue();
                Present(view, events);
            }
        }

        private void ClearPending()
        {
            _pendingBegin = null;
            _pendingUpdates.Clear();
        }
    }
}
