using UnityEngine;

namespace MiniChess.Client.UI
{
    // 회원가입으로 바뀌기: 로고는 그대로 두고, 로그인 입력 묶음이 위로 살짝 비키며 사라진 뒤 회원가입 입력 묶음이 아래에서 살짝 올라오며 나타난다.
    // 로그인으로 돌아가기(또는 Escape, 안드로이드 뒤로 가기 키)를 누르면 거꾸로 돌아간다. 회원가입은 준비 중 안내만 띄운다.
    public partial class LoginScreenView
    {
        /// <summary>바뀌는 데 걸리는 시간(초).</summary>
        private const float TransitionDuration = 0.3f;

        /// <summary>입력 묶음이 사라지거나 나타나며 움직이는 거리(UI 단위).</summary>
        private const float FormShift = 40f;

        /// <summary>바뀐 정도(0 = 로그인, 1 = 회원가입)와 향하는 쪽.</summary>
        private float _signUp;
        private float _signUpTarget;

        private Vector2 _loginRest;
        private Vector2 _signUpRest;

        private bool IsSigningUp => _signUpTarget > 0.5f;

        private void BindSignUp()
        {
            _loginRest = ((RectTransform)loginForm.transform).anchoredPosition;
            _signUpRest = ((RectTransform)signUpForm.transform).anchoredPosition;

            BindPasswordReveal(signUpPasswordInput, signUpRevealButton, signUpRevealIcon);
            BindPasswordReveal(signUpConfirmInput, signUpConfirmRevealButton, signUpConfirmRevealIcon);
            signUpSubmitButton.onClick.AddListener(ShowPendingNotice);
            signUpBackButton.onClick.AddListener(CloseSignUp);
            SetNoticeAlpha(signUpNotice, 0f);

            ApplySignUp(0f);
            SetSignUpInteractable(false);
        }

        private void OpenSignUp()
        {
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

            // 떠 있던 안내는 다른 묶음으로 넘어가면 지운다.
            if (_shownNotice != null)
                SetNoticeAlpha(_shownNotice, 0f);
            _noticeUntil = -1f;
        }

        /// <summary>보이는 쪽만 누를 수 있게 한다(사라지는 쪽은 흐려지는 동안에도 막는다).</summary>
        private void SetSignUpInteractable(bool signingUp)
        {
            SetInteractable(loginForm, !signingUp);
            SetInteractable(signUpForm, signingUp);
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

        /// <summary>바뀐 정도 t 에 맞춰 두 입력 묶음을 놓는다. 앞 절반에 로그인이 사라지고 뒤 절반에 회원가입이 나타나서 둘이 겹쳐 보이지 않는다.</summary>
        private void ApplySignUp(float t)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);

            loginForm.alpha = 1f - Mathf.Clamp01(e * 2f);
            ((RectTransform)loginForm.transform).anchoredPosition = _loginRest + Vector2.up * (FormShift * e);

            signUpForm.alpha = Mathf.Clamp01(e * 2f - 1f);
            ((RectTransform)signUpForm.transform).anchoredPosition = _signUpRest + Vector2.down * (FormShift * (1f - e));
        }
    }
}
