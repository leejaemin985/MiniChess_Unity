using System;
using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로그인 씬(Login)의 로그인 화면(프리팹 Art/UI/Login/LoginScreen). 배경, 문양과 워드마크, 이메일/비밀번호 입력, 로그인 유지,
    /// 비밀번호 찾기, 로그인, 회원가입으로 이루어진다. 배치는 프리팹이 정하고, 이 컴포넌트는 동작만 잇는다.
    /// 경기 쪽은 모르고, 로그인하면 LoggedIn 만 알린다(다음 씬으로 넘기는 것은 LoginEntry).
    ///   - 서버에 이메일 로그인이 아직 없어 로그인은 입력을 검사하지 않고 바로 알린다(온라인 접속은 경기 씬의 접속 패널에서 게스트 계정으로 한다).
    ///   - 회원가입을 누르면 같은 화면 안에서 회원가입 패널로 바뀐다(부분 파일 LoginScreenView.SignUp). 가입하기는 아직 준비 중 안내만 띄운다.
    ///   - 비밀번호 찾기는 준비 중 안내만 띄운다. 약관 동의는 내용이 정해지지 않아 프리팹에서 꺼 두었다.
    ///   - 로그인 유지를 켜고 로그인하면 이메일과 유지 여부를 기기에 기억해 다음에 미리 채운다.
    /// </summary>
    public partial class LoginScreenView : MonoBehaviour
    {
        private const string EmailPrefKey = "MiniChess.Login.Email";
        private const string KeepPrefKey = "MiniChess.Login.Keep";

        /// <summary>준비 중 안내가 보이는 시간(초)과 그 끝에서 흐려지는 시간(초).</summary>
        private const float NoticeDuration = 1.6f;
        private const float NoticeFade = 0.4f;

        [Header("Background")]
        [Tooltip("배경을 화면 비율에 맞춰 꽉 채워 그리는 곳(넘치는 쪽은 잘라낸다). 회원가입 때 위로 올라간다.")]
        [SerializeField] private CoverImage background;
        [SerializeField] private Sprite backgroundSprite;
        [Tooltip("화면이 배경보다 가로로 길어 위아래를 자를 때 보일 세로 위치(0 = 아래, 0.5 = 가운데, 1 = 위).")]
        [SerializeField, Range(0f, 1f)] private float backgroundFocus = 0.5f;
        [Tooltip("배경 그림에서 언덕이 끝나는 높이(그림 위에서부터의 비율). 회원가입 때 이 높이가 회원가입 패널 위 끝에 오도록 배경을 올린다.")]
        [SerializeField, Range(0f, 1f)] private float backgroundHorizon = 0.62f;
        [Tooltip("회원가입 때도 위쪽(작은 워드마크) 아래에 남길 배경 높이(그림 위에서부터의 비율, 해). 화면이 짧아 언덕을 패널 위까지 올리면 이 높이가 위쪽에 가릴 때는 덜 올린다.")]
        [SerializeField, Range(0f, 1f)] private float backgroundKeep = 0.4f;

        [Header("Login")]
        [Tooltip("큰 로고(문양과 워드마크). 회원가입으로 바뀔 때 위로 올라가며 사라진다.")]
        [SerializeField] private CanvasGroup logo;
        [Tooltip("로그인 입력 묶음. 회원가입으로 바뀔 때 사라진다.")]
        [SerializeField] private CanvasGroup loginForm;
        [SerializeField] private TMP_InputField emailInput;
        [SerializeField] private TMP_InputField passwordInput;
        [Tooltip("비밀번호 보기/가리기 버튼과 그 아이콘.")]
        [SerializeField] private Button revealButton;
        [SerializeField] private Image revealIcon;
        [Tooltip("비밀번호 보기 아이콘: 가린 상태면 hiddenIcon, 보이는 상태면 shownIcon. 회원가입 패널도 같이 쓴다.")]
        [SerializeField] private Sprite hiddenIcon;
        [SerializeField] private Sprite shownIcon;
        [SerializeField] private Toggle keepToggle;
        [SerializeField] private Button findPasswordButton;
        [SerializeField] private Button loginButton;
        [SerializeField] private Button signUpButton;
        [Tooltip("로그인 화면의 준비 중 안내 문구. 잠깐 보였다가 흐려진다.")]
        [SerializeField] private TextMeshProUGUI notice;

        [Header("Sign Up")]
        [Tooltip("회원가입 화면 위쪽(뒤로 가기, 작은 워드마크). 회원가입으로 바뀔 때 나타난다.")]
        [SerializeField] private CanvasGroup signUpHeader;
        [Tooltip("회원가입 패널(바닥에 붙인다). 회원가입으로 바뀔 때 아래에서 올라온다.")]
        [SerializeField] private CanvasGroup signUpPanel;
        [SerializeField] private Button signUpBackButton;
        [SerializeField] private TMP_InputField signUpPasswordInput;
        [SerializeField] private Button signUpRevealButton;
        [SerializeField] private Image signUpRevealIcon;
        [Tooltip("약관 보기 버튼들.")]
        [SerializeField] private Button[] termsButtons = new Button[0];
        [SerializeField] private Button signUpSubmitButton;
        [Tooltip("회원가입 패널의 준비 중 안내 문구.")]
        [SerializeField] private TextMeshProUGUI signUpNotice;

        private bool _loggedIn;
        private TextMeshProUGUI _shownNotice;
        private float _noticeUntil = -1f;

        /// <summary>로그인을 눌렀다(한 번만 울린다). 지금은 입력을 검사하지 않는다.</summary>
        public event Action LoggedIn;

        public void Bind()
        {
            KoreanFont.ApplyToDefaultTexts(gameObject);
            if (background != null)
                background.Set(backgroundSprite, backgroundFocus, Color.white);

            bool keep = PlayerPrefs.GetInt(KeepPrefKey, 0) == 1;
            keepToggle.isOn = keep;
            if (keep)
                emailInput.text = PlayerPrefs.GetString(EmailPrefKey, "");

            SetPasswordShown(passwordInput, revealIcon, false);
            revealButton.onClick.AddListener(() => TogglePassword(passwordInput, revealIcon));
            passwordInput.onSubmit.AddListener(_ => OnLoginClicked());
            loginButton.onClick.AddListener(OnLoginClicked);
            findPasswordButton.onClick.AddListener(ShowPendingNotice);
            signUpButton.onClick.AddListener(OpenSignUp);
            SetNoticeAlpha(notice, 0f);

            BindSignUp();
        }

        private void Update()
        {
            UpdateSignUp();
            UpdateNotice();
        }

        /// <summary>입력과 유지 여부를 기억하고 로그인을 알린다. 다음 씬을 불러오는 동안 화면은 그대로 두고 더 누를 수 없게 한다.</summary>
        private void OnLoginClicked()
        {
            if (_loggedIn)
                return;

            bool keep = keepToggle.isOn;
            PlayerPrefs.SetInt(KeepPrefKey, keep ? 1 : 0);
            if (keep)
                PlayerPrefs.SetString(EmailPrefKey, emailInput.text.Trim());
            else
                PlayerPrefs.DeleteKey(EmailPrefKey);
            PlayerPrefs.Save();

            _loggedIn = true;
            loginForm.blocksRaycasts = false;
            LoggedIn?.Invoke();
        }

        private void TogglePassword(TMP_InputField input, Image icon)
        {
            SetPasswordShown(input, icon, input.contentType == TMP_InputField.ContentType.Password);
        }

        private void SetPasswordShown(TMP_InputField input, Image icon, bool shown)
        {
            input.contentType = shown ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            input.ForceLabelUpdate();
            if (icon != null)
                icon.sprite = shown ? shownIcon : hiddenIcon;
        }

        /// <summary>지금 보이는 패널(로그인 또는 회원가입)의 안내 자리에 준비 중 안내를 잠깐 띄운다.</summary>
        private void ShowPendingNotice()
        {
            TextMeshProUGUI target = IsSigningUp ? signUpNotice : notice;
            if (target == null)
                return;

            if (_shownNotice != null && _shownNotice != target)
                SetNoticeAlpha(_shownNotice, 0f);
            _shownNotice = target;
            target.text = "준비 중인 기능입니다";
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
