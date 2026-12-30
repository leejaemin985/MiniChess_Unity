using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 팀 스펠: 오른쪽 아래 버튼(전투 중 늘 보임)과, 지정 중에 유닛 정보 자리에 보이는 스펠 정보와 패널 위 안내 문구.
    public partial class UnitInfoPanel
    {
        [Header("Spell")]
        [SerializeField] private Button spellButton;
        [SerializeField] private Image spellFill;
        [SerializeField] private Image spellBorder;
        [SerializeField] private Image spellIcon;
        [Tooltip("다시 쓸 수 있을 때까지 남은 내 턴 수. 쿨타임이 아니면 숨긴다.")]
        [SerializeField] private TMP_Text spellCooldownText;
        [SerializeField] private Color spellIconColor = new Color32(0xB5, 0x7C, 0xF0, 0xFF);
        [Tooltip("해금 전이나 쿨타임 중일 때의 아이콘 색.")]
        [SerializeField] private Color spellIconOffColor = new Color32(0x5E, 0x50, 0x70, 0xFF);

        [Tooltip("스펠 정보 줄. 스펠 지정 중에 유닛 정보 대신 보인다.")]
        [SerializeField] private GameObject spellRow;
        [SerializeField] private Image spellRowIcon;
        [SerializeField] private TMP_Text spellNameText;
        [Tooltip("\"쿨타임 5턴\".")]
        [SerializeField] private TMP_Text spellInfoText;
        [Tooltip("패널 위 안내(\"기절시킬 적을 선택하세요\"). 고를 것이 남아 있을 때만 보인다.")]
        [SerializeField] private GameObject spellPrompt;
        [SerializeField] private TMP_Text spellPromptText;

        /// <summary>스펠 아이콘/설명/안내 문구(로비 자원). 없으면 null.</summary>
        private SpellVisualCatalog _spellVisuals;
        private bool _hoverSpell;

        private void BindSpell()
        {
            _spellVisuals = _session.Content.Lobby.Spells;
            spellButton.onClick.AddListener(OnSpellClicked);
            HoverRelay relay = HoverRelay.Attach(spellButton.gameObject);
            relay.Entered += () => { _hoverSpell = true; RefreshTooltip(); };
            relay.Exited += () => { _hoverSpell = false; RefreshTooltip(); };
        }

        private void OnSpellClicked()
        {
            if (_selection.IsSpellPending)
                _selection.CancelSpell();
            else
                _selection.BeginSpell();
        }

        /// <summary>이 화면이 보일 팀의 스펠. 전투 중이 아니거나 고르지 않았으면 null.</summary>
        private SpellInfo ShownSpell()
        {
            GameState state = _session.State;
            return state != null && state.Phase == GamePhase.Battle && !state.IsGameOver ? _session.Game.GetSpell(HudTeam(state)) : null;
        }

        private void RefreshSpell()
        {
            SpellInfo spell = ShownSpell();
            bool pending = spell != null && _selection.IsSpellPending;
            spellButton.gameObject.SetActive(spell != null);
            spellRow.SetActive(pending);
            string prompt = pending ? _spellVisuals?.FindPrompt(spell.Definition.Id, _selection.SpellChosenCount) : null;
            spellPrompt.SetActive(prompt != null);
            if (spell == null)
                return;

            bool usable = spell.Usable == SpellFailReason.None;
            Sprite icon = _spellVisuals?.FindIcon(spell.Definition.Id, out _);
            spellIcon.sprite = icon;
            spellIcon.color = pending ? Color.white : usable ? spellIconColor : spellIconOffColor;
            spellFill.color = pending ? activeColor : buttonColor;
            spellBorder.color = pending ? activeBorderColor : usable ? spellIconColor : spellIconOffColor;
            spellCooldownText.gameObject.SetActive(!usable && spell.CooldownLeft > 0);
            spellCooldownText.text = spell.CooldownLeft.ToString();
            if (!pending)
                return;

            spellRowIcon.sprite = icon;
            spellNameText.text = spell.Definition.Name;
            spellInfoText.text = $"쿨타임 {_session.State.Rules.Spell.CooldownTurns}턴";
            spellPromptText.text = prompt;
        }

        /// <summary>"스펠 사용". AP 를 쓰는 규칙일 때만 뒤에 비용을 붙인다.</summary>
        private string SpellConfirmLabel()
        {
            int cost = _selection.PreviewApCost;
            return cost > 0 ? $"스펠 사용 {ConfirmCost(cost)}" : "스펠 사용";
        }

        private bool TryGetSpellText(out string text)
        {
            SpellInfo spell = ShownSpell();
            text = spell != null ? $"{spell.Definition.Name}  {_spellVisuals?.FindDescription(spell.Definition.Id)}" : null;
            return text != null;
        }
    }
}
