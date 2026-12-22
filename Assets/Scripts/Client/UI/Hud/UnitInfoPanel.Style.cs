using System.Collections;
using MiniChess.Client.Common;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    public partial class UnitInfoPanel
    {
        private CanvasGroup _skillGroup;
        private int? _shownUnit;
        private Coroutine _reveal;
        private Image _confirmBorder;
        private HudAccent _actionLight;
        private HudAccent _leftGem;
        private HudAccent _rightGem;

        private void StyleBattlePanel()
        {
            bottom.GetComponent<Image>().color = new Color32(17, 15, 30, 249);
            var glow = HudAccent.Wash(Bottom, Color.clear, new Color32(71, 57, 103, 106));
            glow.transform.SetAsFirstSibling();
            var edge = HudAccent.Band(Bottom, new Color32(220, 195, 253, 226));
            edge.rectTransform.anchorMin = Vector2.up;
            edge.rectTransform.anchorMax = Vector2.one;
            edge.rectTransform.sizeDelta = new Vector2(0f, 3f);

            content.GetComponent<Image>().color = Color.clear;
            _skillGroup = skillContainer.gameObject.AddComponent<CanvasGroup>();
            hpText.color = new Color32(171, 231, 215, 255);
            hpFill.GetComponent<Image>().color = new Color32(90, 211, 177, 255);
            hpFill.parent.GetComponent<Image>().color = new Color32(14, 13, 29, 255);
            HudAccent.Wash(hpFill, Color.clear, new Color32(232, 255, 250, 89));
            HudPress.Attach(cancelButton);
            HudPress.Attach(rotateButton);
            var confirm = confirmButton.transform;
            _confirmBorder = confirm.Find("Border")?.GetComponent<Image>();
            _actionLight = HudAccent.Wash(confirm, new Color32(185, 100, 43, 64), new Color32(255, 248, 207, 90));
            _actionLight.rectTransform.sizeDelta = new Vector2(-6f, -6f);
            _actionLight.transform.SetAsFirstSibling();
            _leftGem = HudAccent.Jewel(confirm, new Vector2(0f, 0.5f), new Vector2(34f, 0f), 23f, Gold);
            _rightGem = HudAccent.Jewel(confirm, new Vector2(1f, 0.5f), new Vector2(-34f, 0f), 23f, Gold);
            confirmText.rectTransform.sizeDelta = new Vector2(-110f, 0f);
            HudPress.Attach(confirmButton);
        }

        private void StyleAction(bool ready, bool end)
        {
            _actionLight.enabled = ready;
            _leftGem.enabled = _rightGem.enabled = ready || end;
            _leftGem.color = _rightGem.color = ready ? new Color32(133, 78, 31, 225) : Gold;
            if (_confirmBorder != null)
                _confirmBorder.color = ready || end ? Gold : new Color32(102, 92, 139, 210);
            if (!ready && !end)
                confirmText.color = new Color32(226, 215, 244, 255);
        }

        // 스킬을 바꿀 때마다 재생하지 않고 선택한 유닛이 바뀔 때만 가볍게 들어온다.
        private void ShowSelection(int? unit)
        {
            if (_shownUnit == unit)
                return;
            _shownUnit = unit;
            if (_reveal != null)
                StopCoroutine(_reveal);
            _skillGroup.alpha = 1f;
            if (unit.HasValue && isActiveAndEnabled)
                _reveal = StartCoroutine(RevealSkills());
        }

        private IEnumerator RevealSkills()
        {
            float begin = Time.unscaledTime;
            for (float t = 0; t < 1f; t = (Time.unscaledTime - begin) / 0.16f)
            {
                _skillGroup.alpha = Mathf.Lerp(0.28f, 1f, Ease.OutQuad(t));
                yield return null;
            }
            _skillGroup.alpha = 1f;
            _reveal = null;
        }
    }
}
