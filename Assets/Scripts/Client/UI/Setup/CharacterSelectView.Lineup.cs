using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Visuals;
using MiniChess.Core.Data;
using MiniChess.Core.Spells;
using UnityEngine;

namespace MiniChess.Client.UI
{
    // 편성 칸과 스펠 칸, 보고 있는 캐릭터를 편성에 넣거나 빼는 버튼, 편성 확정.
    public partial class CharacterSelectView
    {
        private const string AddLabel = "편성에 추가";
        private const string RemoveLabel = "편성에서 빼기";
        private const string ConfirmLabel = "편성 확정";
        private const string WaitingLabel = "상대가 고르는 중";

        private void RefreshLineup()
        {
            int required = _placement.RequiredCount;
            while (_slots.Count < required)
            {
                int index = _slots.Count;
                CharacterCardView slot = Instantiate(slotTemplate, slotContainer);
                slot.name = $"Slot {index}";
                slot.Button.onClick.AddListener(() => OnSlotClicked(index));
                slot.RemoveButton.onClick.AddListener(() => OnSlotRemoveClicked(index));
                _slots.Add(slot);
            }

            IReadOnlyList<string> draft = _placement.LineupDraft;
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].gameObject.SetActive(i < required);
                if (i < draft.Count)
                    _slots[i].Set(FindFace(draft[i]), null, false, false, true, _placement.PickingTeam.HasValue);
                else
                    _slots[i].SetEmpty();
            }

            string whose = TeamText.Whose(LineupTeam, _session.SoleLocalTeam);
            lineupText.text = $"{whose} 편성\n<size=118%><color=#{ColorUtility.ToHtmlStringRGB(HudPalette.ApFilled)}>{draft.Count}</color>/{required}";

            RefreshAddButton();
            startButton.interactable = _placement.CanConfirmLineup;
            if (startText != null)
            {
                startText.text = _placement.IsWaitingForLineup ? WaitingLabel : ConfirmLabel;
                startText.color = startButton.interactable ? buttonTextColor : disabledButtonTextColor;
            }
        }

        /// <summary>"편성에 추가", 이미 넣은 캐릭터면 "편성에서 빼기". 편성이 다 찼거나 확정했으면 누를 수 없다.</summary>
        private void RefreshAddButton()
        {
            CharacterDefinition character = Find(_focusedId);
            bool inLineup = character != null && _placement.LineupDraft.Contains(character.Id);
            bool interactable = _placement.CanToggleLineup(character);

            addButton.interactable = interactable;
            addButton.image.color = !interactable ? Color.white : inLineup ? removeColor : addColor;
            addText.text = inLineup ? RemoveLabel : AddLabel;
            addText.color = !interactable ? disabledButtonTextColor : inLineup ? Color.white : buttonTextColor;
            addIconHorizontal.color = addIconVertical.color = addText.color;
            addIconVertical.enabled = !inLineup;
        }

        private void RefreshSpellSlot()
        {
            string spellId = _placement.SpellId;
            SpellDefinition spell = _session.Game.GetSpells().FirstOrDefault(s => s.Id == spellId);
            if (spell == null)
            {
                spellSlot.SetEmpty(emptySpellIcon, _placement.IsLineupFull && _placement.NeedsSpell);
                return;
            }

            SpellVisualCatalog visuals = _session.Content.Lobby.Spells;
            // 편성 줄의 스펠 칸은 보라색 바탕이라 스펠마다 다른 색 대신 흰 그림으로 보인다.
            Sprite icon = visuals != null ? visuals.FindIcon(spellId, out _) : null;
            spellSlot.Set(spell.Name, icon, Color.white, true);
        }

        private void OnSpellSlotClicked()
        {
            if (_placement.PickingTeam.HasValue)
                spellSelect.Open(_placement.SpellId);
        }

        /// <summary>채워진 편성 칸을 누르면 그 캐릭터를 본다.</summary>
        private void OnSlotClicked(int index)
        {
            if (index < _placement.LineupDraft.Count)
                Focus(_placement.LineupDraft[index]);
        }

        /// <summary>보고 있는 캐릭터를 편성에 넣거나 뺀다. 바뀌면 Changed → Refresh 로 다시 그린다.</summary>
        private void OnAddClicked()
        {
            _placement.ToggleLineup(Find(_focusedId));
        }

        /// <summary>편성 칸의 캐릭터를 뺀다. 바뀌면 Changed → Refresh 로 다시 그린다.</summary>
        private void OnSlotRemoveClicked(int index)
        {
            if (index < _placement.LineupDraft.Count)
                _placement.ToggleLineup(Find(_placement.LineupDraft[index]));
        }

        private void OnStartClicked()
        {
            // 확정이 반영되면 Changed → Refresh 에서 다음 팀으로 넘어가거나, 상대를 기다리거나, 이 화면이 닫힌다.
            _placement.ConfirmLineup();
        }
    }
}
