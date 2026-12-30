using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 팀 공용 AP 게이지(하단 패널 맨 위 한 줄). 왼쪽 글자는 "◆ AP 11 / 14", 오른쪽은 1 AP = 1칸, 칸 수는 최대 AP.
    ///   채워진 칸 = 보라, 빈 칸 = 짙은 회보라.
    ///   미리보기(쓸 AP): 채워진 칸의 오른쪽 끝부터 비용만큼 사선으로 바꾼다. 남은 AP 보다 비싸면 남은 칸만 사선으로 칠하고 글자를 경고색으로 바꾼다.
    /// 칸은 템플릿(비활성 자식)을 복제해 만든다. 모양은 프리팹(UnitInfoPanel 의 ApGauge)에서 바꾸고 참조만 유지하면 된다.
    /// </summary>
    public class ApGaugeView : MonoBehaviour
    {
        [Tooltip("\"◆ AP 11 / 14\".")]
        [SerializeField] private TMP_Text amountText;
        [Tooltip("칸을 가로로 늘어놓는 묶음(HorizontalLayoutGroup).")]
        [SerializeField] private Transform cellContainer;
        [Tooltip("칸 하나(Image). 비활성으로 두면 복제해 쓴다. 첫 자식 Image 가 미리보기 사선이다.")]
        [SerializeField] private Image cellTemplate;
        [Tooltip("AP 가 모자랄 때의 글자색.")]
        [SerializeField] private Color shortColor = new Color(1f, 0.42f, 0.36f);

        private readonly List<(Image Cell, Image Hatch)> _cells = new List<(Image, Image)>();

        private void Awake()
        {
            cellTemplate.gameObject.SetActive(false);
        }

        /// <param name="preview">미리보는 행동의 AP 비용. 0 이면 미리보기 없음.</param>
        public void Show(int current, int max, int preview)
        {
            max = Mathf.Max(0, max);
            current = Mathf.Clamp(current, 0, max);
            int spendFrom = current - Mathf.Clamp(preview, 0, current);

            amountText.text = $"{HudPalette.Diamond} AP {current} / {max}";
            amountText.color = preview > current ? shortColor : Color.white;

            while (_cells.Count < max)
            {
                Image cell = Instantiate(cellTemplate, cellContainer);
                _cells.Add((cell, cell.transform.GetChild(0).GetComponent<Image>()));
            }

            for (int i = 0; i < _cells.Count; i++)
            {
                (Image cell, Image hatch) = _cells[i];
                cell.gameObject.SetActive(i < max);
                bool filled = i < current;
                bool spending = filled && i >= spendFrom;
                Color color = filled ? HudPalette.ApFilled : HudPalette.ApEmpty;
                color.a = spending ? 0.55f : 1f;
                cell.color = color;
                hatch.color = HudPalette.ApPreview;
                hatch.enabled = spending;
            }
        }
    }
}
