using System;
using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로그인 화면 위의 진행 중인 경기 알림 창(프리팹 Art/UI/Login/LoginScreen 안). 로그인했는데 이 계정의 경기가 아직 진행 중이면
    /// (다른 곳에서 하던 경기, 앱을 껐다 켬) 띄운다. 화면 전체를 덮는 어두운 바탕 위에 제목, 다시 들어갈 수 있는 남은 시간, 확인과 닫기, 오른쪽 위 X 가 있다.
    /// 남은 시간은 보이는 동안 매 프레임 다시 쓴다. 확인은 Confirmed, 닫기와 X 는 Dismissed 로 알리고 무엇을 할지는 LoginEntry 가 정한다.
    /// 배치는 프리팹이 정하고, 이 컴포넌트는 동작만 잇는다. 문구는 LobbyText.
    /// </summary>
    public class MatchInProgressPopupView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI title;
        [Tooltip("다시 들어갈 수 있는 남은 시간 안내.")]
        [SerializeField] private TextMeshProUGUI body;
        [SerializeField] private Button confirmButton;
        [Tooltip("닫기 버튼과 오른쪽 위 X. 어느 쪽이든 Dismissed 로 알린다.")]
        [SerializeField] private Button[] dismissButtons = new Button[0];

        /// <summary>다시 들어갈 수 있는 남은 시간(초)을 그때그때 준다. 띄우기 전에는 null.</summary>
        private Func<float?> _timeLeft;

        /// <summary>확인을 눌렀다(그 경기에 들어간다). 창은 이미 닫혔다.</summary>
        public event Action Confirmed;

        /// <summary>닫기나 X 를 눌렀다(들어가지 않는다). 창은 이미 닫혔다.</summary>
        public event Action Dismissed;

        public void Bind()
        {
            KoreanFont.ApplyToDefaultTexts(gameObject);
            title.text = LobbyText.MatchInProgressTitle;
            confirmButton.onClick.AddListener(() => Close(Confirmed));
            foreach (Button button in dismissButtons)
                button.onClick.AddListener(() => Close(Dismissed));
            gameObject.SetActive(false);
        }

        /// <summary>창을 띄운다. timeLeft 는 다시 들어갈 수 있는 남은 시간(초)을 준다(AccountClient.RejoinTimeLeft).</summary>
        public void Show(Func<float?> timeLeft)
        {
            _timeLeft = timeLeft;
            gameObject.SetActive(true);
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (_timeLeft != null)
                body.text = LobbyText.MatchInProgressBody(_timeLeft() ?? 0f);
        }

        private void Close(Action then)
        {
            gameObject.SetActive(false);
            then?.Invoke();
        }
    }
}
