using System;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Protocol.Accounts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로그인 씬(Login)의 로그인 화면(프리팹 Art/UI/Login/LoginScreen). 남색 바탕에 문양과 워드마크, 아이디/비밀번호 입력, 로그인,
    /// 회원가입과 비밀번호 찾기 링크로 이루어진다. 배치는 프리팹이 정하고, 이 컴포넌트는 동작만 잇는다.
    /// 서버는 모른다. 입력이 규칙(LoginInput)에 맞으면 LogInRequested 나 SignUpRequested 로 알리고, 보내고 받는 일은 LoginEntry 가 한다.
    /// 답을 기다리는 동안은 SetBusy 로 막고, 실패 안내는 ShowMessage 로 띄운다.
    ///   - 회원가입을 누르면 로고는 그대로 두고 입력 묶음만 회원가입으로 바뀐다(부분 파일 LoginScreenView.SignUp).
    ///   - 비밀번호 찾기는 준비 중 안내만 띄운다.
    ///   - 연습하기(서버 없이 봇과 대전)를 누르면 PracticeRequested 로 알린다.
    ///   - 진행 중인 경기 알림 창(MatchInProgress)이 화면 위에 숨어 있다. 띄우고 답을 받는 것은 LoginEntry 가 한다.
    ///   - 입력칸에서 Tab 을 누르면 보이는 입력 묶음의 다음 칸으로, Shift+Tab 이면 앞 칸으로 넘어간다(끝에서는 처음으로 돌아간다).
    /// </summary>
    public partial class LoginScreenView : MonoBehaviour
    {
        /// <summary>안내가 보이는 시간(초)과 그 끝에서 흐려지는 시간(초).</summary>
        private const float NoticeDuration = 2.4f;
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
        [Tooltip("서버 없이 봇과 두는 연습 버튼.")]
        [SerializeField] private Button practiceButton;
        [Tooltip("로그인 입력 아래의 안내 문구(실패, 준비 중). 잠깐 보였다가 흐려진다.")]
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
        [Tooltip("회원가입 입력 아래의 안내 문구(실패, 준비 중).")]
        [SerializeField] private TextMeshProUGUI signUpNotice;

        [Header("Match In Progress")]
        [Tooltip("로그인했는데 이 계정의 경기가 진행 중이면 띄우는 알림 창(화면 맨 위).")]
        [SerializeField] private MatchInProgressPopupView matchInProgressPopup;

        private bool _busy;
        private TextMeshProUGUI _shownNotice;
        private float _noticeUntil = -1f;

        /// <summary>Tab 으로 넘어가는 입력칸 순서(로그인, 회원가입).</summary>
        private TMP_InputField[] _loginFields;
        private TMP_InputField[] _signUpFields;

        /// <summary>로그인을 눌렀고 입력이 규칙에 맞다. 다듬은 아이디와 비밀번호를 넘긴다(비밀번호는 받은 그대로).</summary>
        public event Action<string, string> LogInRequested;

        /// <summary>가입을 눌렀고 아이디, 비밀번호, 비밀번호 확인이 규칙에 맞다. 다듬은 아이디와 비밀번호를 넘긴다.</summary>
        public event Action<string, string> SignUpRequested;

        /// <summary>연습하기를 눌렀다.</summary>
        public event Action PracticeRequested;

        /// <summary>진행 중인 경기 알림 창. Bind 가 숨겨 둔다.</summary>
        public MatchInProgressPopupView MatchInProgress => matchInProgressPopup;

        public void Bind()
        {
            KoreanFont.ApplyToDefaultTexts(gameObject);

            idInput.characterLimit = LoginIds.MaxLength;
            passwordInput.characterLimit = Passwords.MaxLength;
            BindPasswordReveal(passwordInput, revealButton, revealIcon);
            passwordInput.onSubmit.AddListener(_ => OnLoginClicked());
            loginButton.onClick.AddListener(OnLoginClicked);
            signUpButton.onClick.AddListener(OpenSignUp);
            findPasswordButton.onClick.AddListener(ShowPendingNotice);
            practiceButton.onClick.AddListener(() => PracticeRequested?.Invoke());
            SetNoticeAlpha(notice, 0f);

            BindSignUp();
            _loginFields = new[] { idInput, passwordInput };
            _signUpFields = new[] { signUpIdInput, signUpPasswordInput, signUpConfirmInput };
            matchInProgressPopup.Bind();
        }

        /// <summary>답을 기다리는 동안 입력과 버튼을 막는다(회원가입 전환과 뒤로 가기도 막는다).</summary>
        public void SetBusy(bool busy)
        {
            _busy = busy;
            SetSignUpInteractable(IsSigningUp);
        }

        /// <summary>지금 보이는 입력 묶음 아래에 안내(실패 이유 등)를 잠깐 띄운다.</summary>
        public void ShowMessage(string text)
        {
            ShowNotice(text);
        }

        private void Update()
        {
            UpdateSignUp();
            UpdateTabFocus();
            UpdateNotice();
        }

        /// <summary>입력칸에 포커스가 있을 때 Tab 이면 보이는 입력 묶음의 다음 칸, Shift+Tab 이면 앞 칸으로 옮긴다. 입력칸 밖이면 그대로 둔다.</summary>
        private void UpdateTabFocus()
        {
            if (_busy || !Input.GetKeyDown(KeyCode.Tab) || EventSystem.current == null)
                return;

            TMP_InputField[] fields = IsSigningUp ? _signUpFields : _loginFields;
            int index = Array.FindIndex(fields, field => field.gameObject == EventSystem.current.currentSelectedGameObject);
            if (index < 0)
                return;

            bool back = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            TMP_InputField next = fields[(index + (back ? fields.Length - 1 : 1)) % fields.Length];
            next.Select();
            next.ActivateInputField();
        }

        /// <summary>아이디가 규칙에 맞고 비밀번호가 비어 있지 않으면 로그인을 알린다. 아니면 무엇이 틀렸는지 안내한다.</summary>
        private void OnLoginClicked()
        {
            if (_busy)
                return;

            if (!LoginInput.TryNormalizeId(idInput.text, out string loginId))
                ShowNotice(LoginInput.IdRule);
            else if (string.IsNullOrEmpty(passwordInput.text))
                ShowNotice(LoginInput.PasswordMissing);
            else
                LogInRequested?.Invoke(loginId, passwordInput.text);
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
