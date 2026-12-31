using MiniChess.Client.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 편성 단계의 남은 시간(모래시계 아이콘과 "0:42"). 제한 시간이 있을 때(온라인)만 보이고, 마지막 urgentSeconds 초에는 색을 바꾼다.
    /// 상단 정보 바(TopBarView)의 시간 게이지는 캐릭터 선택 화면에 가려지므로 이 화면에 따로 둔다.
    /// </summary>
    public class LineupTimerView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(0)] private int urgentSeconds = 10;
        [SerializeField] private Color normalColor = new Color(0.92f, 0.8f, 0.49f);
        [SerializeField] private Color urgentColor = new Color(1f, 0.42f, 0.36f);

        private GameSession _session;

        /// <summary>지금 보이는 초(-1 = 숨김). 처음 값은 어느 초와도 달라, 프리팹의 기본 글자가 반드시 바뀐다.</summary>
        private int _shownSeconds = int.MinValue;

        public void Bind(GameSession session)
        {
            _session = session;
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            float? left = _session != null ? _session.TurnTimeLeft : null;
            int seconds = left.HasValue ? Mathf.CeilToInt(left.Value) : -1;
            if (seconds == _shownSeconds)
                return;

            _shownSeconds = seconds;
            icon.enabled = text.enabled = seconds >= 0;
            if (seconds < 0)
                return;

            text.text = $"{seconds / 60}:{seconds % 60:00}";
            icon.color = text.color = seconds <= urgentSeconds ? urgentColor : normalColor;
        }
    }
}
