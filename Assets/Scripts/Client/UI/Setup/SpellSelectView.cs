using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Spells;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 스펠 선택 창(캐릭터 선택 화면 프리팹 안). 화면을 어둡게 하고 아래쪽을 덮는다.
    /// 타일을 누르면 이름, 비용, 쿨타임, 설명만 바뀌고, 선택 완료를 눌러야 Confirmed 로 알린다. X 나 바깥을 누르면 그대로 닫는다.
    /// </summary>
    public class SpellSelectView : MonoBehaviour
    {
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Transform tileContainer;
        [SerializeField] private SpellTileView tileTemplate;
        [SerializeField] private TMP_Text nameText;
        [Tooltip("\"◆ 5 AP  |  쿨타임 5턴\" 처럼 스펠 이름 옆에 붙는 비용과 쿨타임.")]
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmText;
        [SerializeField] private Image confirmBorder;
        [SerializeField] private Color confirmTextColor = new Color32(0x2A, 0x21, 0x12, 0xFF);
        [SerializeField] private Color disabledConfirmTextColor = new Color(1f, 1f, 1f, 0.35f);
        [SerializeField] private Color confirmBorderColor = new Color32(0xFF, 0xF3, 0xA2, 0xFF);
        [SerializeField] private Color disabledConfirmBorderColor = new Color(1f, 1f, 1f, 0.35f);

        private readonly List<(SpellDefinition Spell, SpellTileView Tile)> _tiles = new List<(SpellDefinition, SpellTileView)>();
        private GameSession _session;
        private Team _team;
        private string _focusedId;

        /// <summary>선택 완료를 눌렀다(고른 스펠 Id).</summary>
        public event Action<string> Confirmed;

        public void Bind(GameSession session)
        {
            _session = session;
            tileTemplate.gameObject.SetActive(false);
            backdropButton.onClick.AddListener(Close);
            closeButton.onClick.AddListener(Close);
            confirmButton.onClick.AddListener(OnConfirmClicked);
            Close();
        }

        /// <param name="spellId">지금 고른 스펠. 없으면 null.</param>
        public void Open(Team team, string spellId)
        {
            _team = team;
            _focusedId = spellId;
            EnsureTiles();
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        /// <summary>경기의 스펠 목록으로 타일을 만든다. 새 경기에서 목록이 바뀌면 다시 만든다.</summary>
        private void EnsureTiles()
        {
            IReadOnlyList<SpellDefinition> spells = _session.Game.GetSpells();
            if (_tiles.Select(entry => entry.Spell).SequenceEqual(spells))
                return;

            foreach (var entry in _tiles)
            {
                entry.Tile.gameObject.SetActive(false);
                Destroy(entry.Tile.gameObject);
            }
            _tiles.Clear();

            foreach (SpellDefinition spell in spells)
            {
                SpellTileView tile = Instantiate(tileTemplate, tileContainer);
                tile.name = $"Spell {spell.Id}";
                tile.gameObject.SetActive(true);
                string id = spell.Id;
                tile.Button.onClick.AddListener(() => Focus(id));
                _tiles.Add((spell, tile));
            }
        }

        private void Focus(string spellId)
        {
            _focusedId = spellId;
            Refresh();
        }

        private void Refresh()
        {
            SpellVisualCatalog visuals = _session.Content.Lobby.Spells;
            SpellDefinition focused = null;
            foreach ((SpellDefinition spell, SpellTileView tile) in _tiles)
            {
                bool selected = spell.Id == _focusedId;
                if (selected)
                    focused = spell;

                Color color = Color.white;
                Sprite icon = visuals != null ? visuals.FindIcon(spell.Id, out color) : null;
                tile.Set(spell.Name, icon, color, selected);
            }

            confirmButton.interactable = focused != null;
            confirmText.color = focused != null ? confirmTextColor : disabledConfirmTextColor;
            confirmBorder.color = focused != null ? confirmBorderColor : disabledConfirmBorderColor;
            if (focused == null)
            {
                nameText.text = costText.text = string.Empty;
                descriptionText.text = "전투에서 쓸 스펠을 하나 고르세요";
                return;
            }

            nameText.text = focused.Name;
            costText.text = $"{HudPalette.Ap(_session.State.Rules.GetSpellCost(_team, focused))} AP  <color=#FFFFFF40>|</color>  "
                + $"쿨타임 {_session.State.Rules.Spell.CooldownTurns}턴  <color=#FFFFFF40>|</color>  {_session.State.Rules.Spell.UnlockRound}라운드부터";
            descriptionText.text = visuals != null ? visuals.FindDescription(focused.Id) : string.Empty;
        }

        private void OnConfirmClicked()
        {
            Close();
            Confirmed?.Invoke(_focusedId);
        }
    }
}
