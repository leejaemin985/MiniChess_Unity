using System;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로그인 씬(Login)의 로그인 화면(프리팹 Art/UI/Login/LoginScreen). 남색 바탕에 문양과 워드마크, 아이디/비밀번호 입력, 로그인,
    /// 회원가입과 비밀번호 찾기 링크로 이루어진다. 배치는 프리팹이 정하고, 이 컴포넌트는 동작만 잇는다.
    /// 경기 쪽은 모르고, 로그인하면 LoggedIn 만 알린다(다음 씬으로 넘기는 것은 LoginEntry).
    ///   - 서버에 아이디 로그인이 아직 없어, 아이디가 닉네임 규칙에 맞는지만 보고 알린다(비밀번호는 검사하지 않는다).
    ///     아이디는 경기 씬의 온라인 닉네임이 되고, 온라인 접속은 경기 씬의 로비에서 그 닉네임의 게스트 계정으로 한다.
    ///   - 회원가입을 누르면 로고는 그대로 두고 입력 묶음만 회원가입으로 바뀐다(부분 파일 LoginScreenView.SignUp). 가입은 아직 준비 중 안내만 띄운다.
    ///   - 비밀번호 찾기는 준비 중 안내만 띄운다.
    /// </summary>
    public partial class LoginScreenView : MonoBehaviour
    {
        /// <summary>준비 중 안내가 보이는 시간(초)과 그 끝에서 흐려지는 시간(초).</summary>
        private const float NoticeDuration = 1.6f;
        private const float NoticeFade = 0.4f;

        [Header("Login")]
        [Tooltip("로그인 입력 묶음. 회원가입으로 바뀔 때 사라진다.")]
        [SerializeField] private CanvasGroup loginForm;
        [SerializeField] private TMP_InputField idInput;
        [SerializeField] private TMP_InputField passwordInput;
        [Tooltip("비밀번호 보기/가리기 버튼과 그 아이콘.")]
        [SerializeField] private Button revealButton;
        [SerializeField] private Image revealIcon;
        [Tooltip("비밀번호 보기 아이콘: 가린 상태면 hiddenIcon(누르면 보임), 보이는 상태면 shownIcon. 회원가입 입력도 같이 쓴다.")]
        [SerializeField] private Sprite hiddenIcon;
        [SerializeField] private Sprite shownIcon;
        [SerializeField] private Button loginButton;
        [SerializeField] private Button signUpButton;
        [SerializeField] private Button findPasswordButton;
        [Tooltip("로그인 입력 아래의 준비 중 안내 문구. 잠깐 보였다가 흐려진다.")]
        [SerializeField] private TextMeshProUGUI notice;

        [Header("Sign Up")]
        [Tooltip("회원가입 입력 묶음. 로그인 입력과 같은 자리에서 바뀌어 나타난다.")]
        [SerializeField] private CanvasGroup signUpForm;
        [SerializeField] private TMP_InputField signUpIdInput;
        [SerializeField] private TMP_InputField signUpPasswordInput;
        [SerializeField] private Button signUpRevealButton;
        [SerializeField] private Image signUpRevealIcon;
        [SerializeField] private TMP_InputField signUpConfirmInput;
        [SerializeField] private Button signUpConfirmRevealButton;
        [SerializeField] private Image signUpConfirmRevealIcon;
        [SerializeField] private Button signUpSubmitButton;
        [Tooltip("로그인으로 돌아가기 링크.")]
        [SerializeField] private Button signUpBackButton;
        [Tooltip("회원가입 입력 아래의 준비 중 안내 문구.")]
        [SerializeField] private TextMeshProUGUI signUpNotice;

        private bool _loggedIn;
        private TextMeshProUGUI _shownNotice;
        private float _noticeUntil = -1f;

        /// <summary>로그인을 눌렀고 아이디가 규칙에 맞다(한 번만 울린다). 다듬은 아이디를 넘긴다. 비밀번호는 아직 검사하지 않는다.</summary>
        public event Action<string> LoggedIn;

        public void Bind()
        {
            KoreanFont.ApplyToDefaultTexts(gameObject);

            BindPasswordReveal(passwordInput, revealButton, revealIcon);
            passwordInput.onSubmit.AddListener(_ => OnLoginClicked());
            loginButton.onClick.AddListener(OnLoginClicked);
            signUpButton.onClick.AddListener(OpenSignUp);
            findPasswordButton.onClick.AddListener(ShowPendingNotice);
            SetNoticeAlpha(notice, 0f);

            BindSignUp();
        }

        private void Update()
        {
            UpdateSignUp();
            UpdateNotice();
        }

        /// <summary>
        /// 아이디가 규칙(지금은 닉네임 규칙)에 맞으면 로그인을 알린다. 다음 씬을 불러오는 동안 화면은 그대로 두고 더 누를 수 없게 한다.
        /// 맞지 않으면 규칙을 안내한다.
        /// </summary>
        private void OnLoginClicked()
        {
            if (_loggedIn)
                return;

            if (!NicknameInput.TryNormalize(idInput.text, out string id))
            {
                ShowNotice(NicknameInput.IdRule);
                return;
            }

            _loggedIn = true;
            loginForm.blocksRaycasts = false;
            LoggedIn?.Invoke(id);
        }

        /// <summary>비밀번호 입력을 가린 상태로 두고, 버튼으로 보기/가리기를 바꾸게 한다.</summary>
        private void BindPasswordReveal(TMP_InputField input, Button button, Image icon)
        {
            SetPasswordShown(input, icon, false);
            button.onClick.AddListener(() => SetPasswordShown(input, icon, input.contentType == TMP_InputField.ContentType.Password));
        }

        private void SetPasswordShown(TMP_InputField input, Image icon, bool shown)
        {
            input.contentType = shown ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            input.ForceLabelUpdate();
            if (icon != null)
                icon.sprite = shown ? shownIcon : hiddenIcon;
        }

        private void ShowPendingNotice()
        {
            ShowNotice("준비 중인 기능입니다");
        }

        /// <summary>지금 보이는 입력 묶음(로그인 또는 회원가입) 아래에 안내를 잠깐 띄운다.</summary>
        private void ShowNotice(string text)
        {
            TextMeshProUGUI target = IsSigningUp ? signUpNotice : notice;
            if (target == null)
                return;

            if (_shownNotice != null && _shownNotice != target)
                SetNoticeAlpha(_shownNotice, 0f);
            _shownNotice = target;
            target.text = text;
            _noticeUntil = Time.unscaledTime + NoticeDuration;
            SetNoticeAlpha(target, 1f);
        }

        private void UpdateNotice()
        {
            if (_noticeUntil < 0f)
                return;

            float left = _noticeUntil - Time.unscaledTime;
            SetNoticeAlpha(_shownNotice, Mathf.Clamp01(left / NoticeFade));
            if (left <= 0f)
                _noticeUntil = -1f;
        }

        private static void SetNoticeAlpha(TextMeshProUGUI text, float alpha)
        {
            if (text != null)
                text.alpha = alpha;
        }
    }
}
