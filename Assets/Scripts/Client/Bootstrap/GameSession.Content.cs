using System.Collections;
using System.Collections.Generic;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.State;

namespace MiniChess.Client.Bootstrap
{
    // 경기 자원 받기: 경기가 정해지면 맵과 전투 공용 자원을 받은 뒤 경기 화면을 열고, 편성이 공개되면 그 캐릭터들을 뒤에서 받는다.
    // 전투가 시작됐는데 캐릭터를 덜 받았으면 그 갱신부터 순서대로 미뤄 두었다가(_pendingUpdates) 다 받은 뒤 이어서 연출한다.
    // 기다리는 동안(IsPreparing)은 로딩 화면(LoadingView)이 덮는다. 서버의 제한 시간은 그동안에도 흐른다.
    public partial class GameSession
    {
        /// <summary>자원을 기다리는 경기 시작. 없으면 null.</summary>
        private GameController _pendingBegin;

        /// <summary>캐릭터 자원을 기다리는 갱신(온 순서). 하나라도 있으면 뒤에 온 것도 여기 선다.</summary>
        private readonly Queue<(GameController View, IReadOnlyList<GameEvent> Events)> _pendingUpdates =
            new Queue<(GameController, IReadOnlyList<GameEvent>)>();

        /// <summary>자원을 받는 중인지(PrepareRoutine 하나만 돈다).</summary>
        private bool _isLoadingContent;

        /// <summary>경기를 이어가려면 자원을 더 받아야 해서 화면이 기다리는 중인지. 그동안은 입력을 받지 않는다.</summary>
        public bool IsPreparing => _pendingBegin != null || _pendingUpdates.Count > 0;

        /// <summary>자원을 받지 못해 멈췄는지. RetryContent 로 다시 받는다.</summary>
        public bool HasContentFailed { get; private set; }

        /// <summary>받고 있는 자원의 진행률(0~1).</summary>
        public float ContentProgress => _content?.Loader.Progress ?? 0f;

        /// <summary>받지 못한 자원을 다시 받는다.</summary>
        public void RetryContent()
        {
            PrepareContent();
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
            // 받는 동안 경기가 바뀌거나 편성이 더 공개될 수 있으므로 한 단계를 마칠 때마다 필요한 것을 다시 본다.
            while (WantedState != null)
            {
                if (!IsStageReady)
                {
                    yield return PrepareStage();
                    if (!IsStageReady)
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

            if (WantedState != null && !IsStageReady)
                HasContentFailed = true;
            _isLoadingContent = false;
            ShowPending();
            StatusChanged?.Invoke();
        }

        /// <summary>경기 화면을 여는 데 필요한 맵과 전투 공용 자원이 있는지.</summary>
        private bool IsStageReady => screen.IsMapLoaded && _content.Battle != null;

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

        private IEnumerator PrepareStage()
        {
            // 맵과 공용 자원을 함께 받는다.
            UnityEngine.Coroutine map = StartCoroutine(screen.LoadMap(_content.Loader, mapScene));
            yield return _content.PrepareCommon();
            yield return map;
        }

        /// <summary>그 상태를 화면에 보일 자원이 다 있는지. 편성과 배치 단계는 캐릭터 모델을 보이지 않으므로 캐릭터를 기다리지 않는다.</summary>
        private bool CanShow(GameState state)
        {
            return IsStageReady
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
