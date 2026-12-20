using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 회원가입 패널로 바뀌기: 큰 로고는 위로 올라가며 사라지고 위쪽에 작은 워드마크와 뒤로 가기가 나타난다.
    // 배경은 언덕 끝이 회원가입 패널 바로 위에 오도록 올라가고, 로그인 입력 대신 회원가입 패널이 아래에서 올라온다.
    // 뒤로 가기(또는 Escape, 안드로이드 뒤로 가기 키)를 누르면 거꾸로 돌아간다. 가입하기와 약관 보기는 준비 중 안내만 띄운다(약관 동의는 지금 꺼 두었다).
    public partial class LoginScreenView
    {
        /// <summary>바뀌는 데 걸리는 시간(초).</summary>
        private const float TransitionDuration = 0.45f;

        /// <summary>큰 로고가 사라지며 올라가는 거리(UI 단위).</summary>
        private const float LogoRise = 160f;

        /// <summary>작은 워드마크와 뒤로 가기가 나타나며 올라오는 거리(UI 단위).</summary>
        private const float HeaderRise = 40f;

        /// <summary>회원가입 패널이 올라오는 거리(UI 단위).</summary>
        private const float PanelRise = 420f;

        /// <summary>올린 배경의 언덕 끝과 회원가입 패널 위 끝 사이 거리(UI 단위).</summary>
        private const float HorizonGap = 20f;

        /// <summary>올린 배경에서 남길 높이(backgroundKeep)와 위쪽 아래 끝 사이 거리(UI 단위).</summary>
        private const float KeepGap = 60f;

        /// <summary>바뀐 정도(0 = 로그인, 1 = 회원가입)와 향하는 쪽.</summary>
        private float _signUp;
        private float _signUpTarget;

        /// <summary>회원가입 때 배경을 올리는 거리(UI 단위). 열 때마다 화면 크기로 다시 잰다.</summary>
        private float _backgroundShift;

        private Vector2 _logoRest;
        private Vector2 _headerRest;
        private Vector2 _panelRest;

        private bool IsSigningUp => _signUpTarget > 0.5f;

        private void BindSignUp()
        {
            _logoRest = ((RectTransform)logo.transform).anchoredPosition;
            _headerRest = ((RectTransform)signUpHeader.transform).anchoredPosition;
            _panelRest = ((RectTransform)signUpPanel.transform).anchoredPosition;

            SetPasswordShown(signUpPasswordInput, signUpRevealIcon, false);
            signUpRevealButton.onClick.AddListener(() => TogglePassword(signUpPasswordInput, signUpRevealIcon));
            signUpBackButton.onClick.AddListener(CloseSignUp);
            signUpSubmitButton.onClick.AddListener(ShowPendingNotice);
            foreach (Button terms in termsButtons)
                terms.onClick.AddListener(ShowPendingNotice);
            SetNoticeAlpha(signUpNotice, 0f);

            ApplySignUp(0f);
            SetSignUpInteractable(false);
        }

        private void OpenSignUp()
        {
            _backgroundShift = GetBackgroundShift();
            SetSignUpTarget(1f);
        }

        private void CloseSignUp()
        {
            SetSignUpTarget(0f);
        }

        private void SetSignUpTarget(float target)
        {
            _signUpTarget = target;
            SetSignUpInteractable(IsSigningUp);

            // 떠 있던 안내는 다른 패널로 넘어가면 지운다.
            if (_shownNotice != null)
                SetNoticeAlpha(_shownNotice, 0f);
            _noticeUntil = -1f;
        }

        /// <summary>보이는 쪽만 누를 수 있게 한다(사라지는 쪽은 흐려지는 동안에도 막는다).</summary>
        private void SetSignUpInteractable(bool signingUp)
        {
            SetInteractable(loginForm, !signingUp);
            SetInteractable(signUpHeader, signingUp);
            SetInteractable(signUpPanel, signingUp);
        }

        private static void SetInteractable(CanvasGroup group, bool interactable)
        {
            group.interactable = interactable;
            group.blocksRaycasts = interactable;
        }

        private void UpdateSignUp()
        {
            if (IsSigningUp && Input.GetKeyDown(KeyCode.Escape))
                CloseSignUp();

            if (Mathf.Approximately(_signUp, _signUpTarget))
                return;

            _signUp = Mathf.MoveTowards(_signUp, _signUpTarget, Time.unscaledDeltaTime / TransitionDuration);
            ApplySignUp(_signUp);
        }

        /// <summary>바뀐 정도 t 에 맞춰 로고, 입력 묶음, 위쪽, 회원가입 패널, 배경을 놓는다. 양 끝에서 느려지는 대칭 곡선이라 도중에 방향을 바꿔도 튀지 않는다.</summary>
        private void ApplySignUp(float t)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);

            logo.alpha = 1f - Mathf.Clamp01(e * 1.6f);
            ((RectTransform)logo.transform).anchoredPosition = _logoRest + Vector2.up * (LogoRise * e);

            loginForm.alpha = 1f - Mathf.Clamp01(e * 3.5f);

            signUpHeader.alpha = Mathf.Clamp01((e - 0.35f) / 0.65f);
            ((RectTransform)signUpHeader.transform).anchoredPosition = _headerRest + Vector2.down * (HeaderRise * (1f - e));

            signUpPanel.alpha = Mathf.Clamp01((e - 0.15f) / 0.5f);
            ((RectTransform)signUpPanel.transform).anchoredPosition = _panelRest + Vector2.down * (PanelRise * (1f - e));

            var rect = (RectTransform)background.transform;
            var offset = new Vector2(0f, _backgroundShift * e);
            rect.offsetMin = offset;
            rect.offsetMax = offset;
        }

        /// <summary>
        /// 배경 그림의 언덕 끝(backgroundHorizon)이 회원가입 패널 위 끝보다 HorizonGap 위에 오도록 배경을 올릴 거리. 이미 그보다 위면 0.
        /// 다만 남길 높이(backgroundKeep)가 위쪽(화면 위에 붙음) 아래 끝보다 KeepGap 아래에 남도록 그 이상은 올리지 않는다(짧은 화면에서는 언덕이 패널 위 끝에 조금 걸친다).
        /// 배경은 화면을 꽉 채우고 uvRect 로 잘라 그리며(CoverImage), 회원가입 패널은 화면 바닥에 붙어 있다.
        /// </summary>
        private float GetBackgroundShift()
        {
            var rect = (RectTransform)background.transform;
            Rect uv = background.GetComponent<RawImage>().uvRect;
            if (uv.height <= 0f)
                return 0f;

            float height = rect.rect.height;
            float horizon = HeightFromBottom(backgroundHorizon, uv, height);
            var panel = (RectTransform)signUpPanel.transform;
            float panelTop = _panelRest.y + panel.rect.height * (1f - panel.pivot.y);

            float headerBottom = height - ((RectTransform)signUpHeader.transform).rect.height;
            float limit = headerBottom - KeepGap - HeightFromBottom(backgroundKeep, uv, height);
            return Mathf.Clamp(panelTop + HorizonGap - horizon, 0f, Mathf.Max(0f, limit));
        }

        /// <summary>배경 그림 위에서부터 fromTop 비율인 높이가 화면 아래에서 얼마나 떨어져 있는지(UI 단위, 배경을 올리기 전).</summary>
        private static float HeightFromBottom(float fromTop, Rect uv, float height)
        {
            return (1f - fromTop - uv.y) / uv.height * height;
        }
    }
}
