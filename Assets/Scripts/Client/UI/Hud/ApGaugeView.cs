using System.Collections.Generic;
using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 팀 공용 AP 게이지(하단 패널, 스킬 버튼 위). 1 AP = 1칸, 칸 수는 최대 AP.
    ///   채워진 칸 = 라벤더, 빈 칸 = 짙은 회보라. 왼쪽 글자는 "AP 12 / 14".
    ///   미리보기(쓸 AP): 채워진 칸의 오른쪽 끝부터 비용만큼 호박색 사선으로 바꾸고 오른쪽에 "→ 9"(쓰고 남을 AP).
    ///   남은 AP 보다 비싸면 남은 칸만 사선으로 칠하고 "→ 부족"을 경고색으로 띄운다.
    /// 칸은 템플릿(비활성 자식)을 복제해 만든다. 모양은 프리팹(UnitInfoPanel 의 ApGauge)에서 바꾸고 참조만 유지하면 된다.
    /// </summary>
    public class ApGaugeView : MonoBehaviour
    {
        [Tooltip("\"AP 12 / 14\".")]
        [SerializeField] private TMP_Text amountText;
        [Tooltip("미리보기 중 \"→ 9\". 미리보기가 없으면 숨긴다.")]
        [SerializeField] private TMP_Text afterText;
        [Tooltip("칸을 가로로 늘어놓는 묶음(HorizontalLayoutGroup).")]
        [SerializeField] private Transform cellContainer;
        [Tooltip("칸 하나의 크기와 위치를 정하는 템플릿. 결정과 소모 예고는 HudAccent로 그린다.")]
        [SerializeField] private Image cellTemplate;
        [SerializeField] private Color shortColor = new Color(1f, 0.42f, 0.36f);

        private readonly List<(HudAccent Cell, HudAccent Hatch)> _cells = new List<(HudAccent, HudAccent)>();
        private int _spending;

        private void Awake()
        {
            cellTemplate.gameObject.SetActive(false);
            var row = (RectTransform)cellContainer;
            row.sizeDelta = new Vector2(row.sizeDelta.x, 23f);
            row.anchoredPosition -= new Vector2(0, 2.5f);
            cellContainer.GetComponent<HorizontalLayoutGroup>().spacing = 1f;
        }

        /// <param name="preview">미리보는 행동의 AP 비용. 0 이면 미리보기 없음.</param>
        public void Show(int current, int max, int preview)
        {
            max = Mathf.Max(0, max);
            current = Mathf.Clamp(current, 0, max);
            preview = Mathf.Max(0, preview);
            int hatched = Mathf.Min(preview, current);

            amountText.text = $"<color=#C8ACFF>AP</color>  <b>{current}</b><size=80%><color=#BAB1D3> / {max}</color></size>";
            _spending = hatched;
            afterText.gameObject.SetActive(preview > 0);
            if (preview > 0)
            {
                bool enough = preview <= current;
                afterText.text = enough ? $"→ {current - preview} AP" : "→ 부족";
                afterText.color = enough ? HudPalette.ApPreview : shortColor;
            }

            EnsureCells(max);
            for (int i = 0; i < _cells.Count; i++)
            {
                (HudAccent cell, HudAccent hatch) = _cells[i];
                bool used = i < max;
                cell.transform.parent.gameObject.SetActive(used);
                if (!used)
                    continue;

                bool filled = i < current;
                bool spending = filled && i >= current - hatched;
                cell.color = spending ? HudPalette.ApPreview * new Color(1f, 1f, 1f, 0.32f) : filled ? HudPalette.ApFilled : new Color32(57, 53, 79, 146);
                hatch.enabled = spending;
            }
        }

        private void EnsureCells(int count)
        {
            while (_cells.Count < count)
            {
                Image cell = Instantiate(cellTemplate, cellContainer);
                cell.gameObject.SetActive(true);
                cell.enabled = false;
                foreach (Transform child in cell.transform)
                    child.gameObject.SetActive(false);

                HudAccent gem = HudAccent.Crystal(cell.transform);
                HudAccent cost = HudAccent.Crystal(cell.transform, true);
                cost.color = HudPalette.ApPreview;
                _cells.Add((gem, cost));
            }
        }

        private void Update()
        {
            if (_spending == 0)
                return;
            float alpha = 0.87f + 0.13f * Mathf.Sin(Time.unscaledTime * 5f);
            foreach (var item in _cells)
            {
                if (item.Hatch.enabled)
                    item.Hatch.canvasRenderer.SetAlpha(alpha);
            }
        }
    }
}
