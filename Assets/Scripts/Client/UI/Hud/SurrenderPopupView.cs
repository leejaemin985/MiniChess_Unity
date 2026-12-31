using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 기권 확인 창(BattleMenu 프리팹 안). 화면 전체를 어둡게 덮고 제목, 질문, 안내, 계속하기와 기권 버튼을 보인다.
    /// 기권은 Confirmed 로 알리고, 계속하기나 창 바깥은 닫기만 한다. 문구는 BattleMenuText.
    /// </summary>
    public class SurrenderPopupView : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text question;
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmText;
        [SerializeField] private Button cancelButton;
        [SerializeField] private TMP_Text cancelText;
        [Tooltip("창 바깥 어두운 곳. 누르면 계속하기와 같다.")]
        [SerializeField] private Button backdrop;

        /// <summary>기권을 눌렀다. 창은 이미 닫혔다.</summary>
        public event Action Confirmed;

        public void Bind()
        {
            title.text = BattleMenuText.Surrender;
            question.text = BattleMenuText.SurrenderQuestion;
            body.text = BattleMenuText.SurrenderBody;
            confirmText.text = BattleMenuText.Surrender;
            cancelText.text = BattleMenuText.KeepPlaying;
            cancelButton.onClick.AddListener(Hide);
            backdrop.onClick.AddListener(Hide);
            confirmButton.onClick.AddListener(() =>
            {
                Hide();
                Confirmed?.Invoke();
            });
            Hide();
        }

        public void Show() => gameObject.SetActive(true);

        public void Hide() => gameObject.SetActive(false);
    }
}
