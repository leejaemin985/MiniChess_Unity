using System;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Core.State;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 경기 결과 화면(프리팹 Resources/UI/ResultScreen): 흐린 전장 위에 WIN / LOSE, 끝난 이유, 다시 하기와 로비로 이동 버튼.
    /// 끝난 경기를 보이는 동안 떠 있고, 상단 바는 이 위에 보인다(캔버스 순서). 결과와 문구는 ResultText 가 정한다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다. 큰 글자의 크기는 Word 의 크기다.
    /// </summary>
    public class ResultView : MonoBehaviour
    {
        public const string ResourcePath = "UI/ResultScreen";

        /// <summary>결과 하나의 모양: 글자 그림과 로비 버튼의 색.</summary>
        [Serializable]
        private struct Style
        {
            public Sprite word;
            [Tooltip("큰 글자 아래의 작은 글자(VICTORY, DEFEAT). 비우면 숨긴다.")]
            public Sprite caption;
            public Color buttonFill;
            [Tooltip("버튼 아래쪽의 밝은 빛.")]
            public Color buttonLight;
            public Color buttonBorder;
            [Tooltip("버튼 바깥으로 번지는 빛.")]
            public Color buttonGlow;
        }

        [Tooltip("보이고 숨길 묶음(캔버스 아래 화면 전체).")]
        [SerializeField] private CanvasGroup screen;
        [Tooltip("흐린 전장. 결과가 뜰 때 한 번 찍는다.")]
        [SerializeField] private RawImage backdrop;
        [SerializeField] private Image word;
        [SerializeField] private Image caption;
        [SerializeField] private TMP_Text message;

        [Header("Buttons")]
        [SerializeField] private Button againButton;
        [SerializeField] private TMP_Text againText;
        [SerializeField] private Button lobbyButton;
        [SerializeField] private TMP_Text lobbyText;
        [SerializeField] private Image lobbyFill;
        [SerializeField] private Image lobbyLight;
        [SerializeField] private Image lobbyBorder;
        [SerializeField] private Image lobbyGlow;

        [Header("Styles")]
        [SerializeField] private Style win;
        [SerializeField] private Style lose;
        [SerializeField] private Style draw;
        [SerializeField] private Style noContest;

        [Header("Motion")]
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.35f;
        [Tooltip("큰 글자가 나타나기 시작할 때의 배율.")]
        [SerializeField, Min(0f)] private float wordStartScale = 1.25f;

        private GameSession _session;
        private readonly BlurredScene _blurred = new BlurredScene();

        /// <summary>나타난 정도(0 ~ 1).</summary>
        private float _progress;

        public void Bind(GameSession session)
        {
            _session = session;

            KoreanFont.ApplyToDefaultTexts(gameObject);
            againText.text = ResultText.PlayAgain;
            lobbyText.text = LoginProfile.Practice ? ResultText.ToStart : ResultText.ToLobby;
            againButton.onClick.AddListener(PlayAgain);
            lobbyButton.onClick.AddListener(() => _session.ReturnToLobby());

            _session.StateChanged += Refresh;
            screen.gameObject.SetActive(false);
            Refresh();
        }

        private void OnDestroy()
        {
            _blurred.Release();
            if (_session != null)
                _session.StateChanged -= Refresh;
        }

        /// <summary>로컬은 새 경기, 온라인은 대기방으로 간다(방에서 다시 준비하면 다음 경기).</summary>
        private void PlayAgain()
        {
            if (_session.IsOnline)
                _session.ShowRoom();
            else
                _session.StartNewGame();
        }

        private void Refresh()
        {
            GameState state = _session.State;
            bool visible = state != null && state.IsGameOver;
            if (visible == screen.gameObject.activeSelf)
                return;

            screen.gameObject.SetActive(visible);
            if (!visible)
            {
                _blurred.Release();
                return;
            }

            message.text = ResultText.Message(state, _session.SoleLocalTeam);
            Apply(StyleOf(ResultText.Outcome(state, _session.SoleLocalTeam)));
            backdrop.texture = _blurred.Capture(Camera.main);
            backdrop.enabled = backdrop.texture != null;
            _progress = 0f;
            ApplyMotion();
        }

        private Style StyleOf(MatchOutcome outcome)
        {
            switch (outcome)
            {
                case MatchOutcome.Win: return win;
                case MatchOutcome.Lose: return lose;
                case MatchOutcome.Draw: return draw;
                default: return noContest;
            }
        }

        private void Apply(Style style)
        {
            word.sprite = style.word;
            caption.sprite = style.caption;
            caption.enabled = style.caption != null;
            lobbyFill.color = style.buttonFill;
            lobbyLight.color = style.buttonLight;
            lobbyBorder.color = style.buttonBorder;
            lobbyGlow.color = style.buttonGlow;
        }

        private void Update()
        {
            if (!screen.gameObject.activeSelf || _progress >= 1f)
                return;

            _progress = Mathf.MoveTowards(_progress, 1f, Time.unscaledDeltaTime / fadeSeconds);
            ApplyMotion();
        }

        private void ApplyMotion()
        {
            screen.alpha = _progress;
            word.rectTransform.localScale = Vector3.one * Mathf.Lerp(wordStartScale, 1f, Ease.OutCubic(_progress));
        }
    }
}
