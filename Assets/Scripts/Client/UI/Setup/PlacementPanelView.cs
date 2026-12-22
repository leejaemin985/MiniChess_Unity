using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Core.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>편성 확정 후의 배치 패널. 카드 번호와 판 위의 번호는 같은 편성 순서를 따른다.</summary>
    public class PlacementPanelView : MonoBehaviour
    {
        private static readonly Color Gold = new Color32(0xF8, 0xCF, 0x84, 0xFF);
        private static readonly Color Ink = new Color32(0x21, 0x19, 0x30, 0xFF);
        private static readonly Color Placed = new Color32(0x9B, 0xE5, 0xCE, 0xFF);

        private const float Height = 494f;
        private const float CardHeight = 230f;
        private const float NameHeight = 54f;

        private sealed class Card
        {
            public string Id;
            public Button Button;
            public Image Face;
            public Image Border;
            public Image Badge;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Number;
        }

        private GameSession _session;
        private PlacementDraft _placement;
        private RectTransform _root;
        private RectTransform _row;
        private TextMeshProUGUI _instruction;
        private TextMeshProUGUI _counter;
        private Button _confirmButton;
        private TextMeshProUGUI _confirmLabel;
        private readonly List<Card> _cards = new List<Card>();

        public static PlacementPanelView Create(Transform canvasRoot, GameSession session, PlacementDraft placement)
        {
            RectTransform root = UiFactory.CreateRect(canvasRoot, "PlacementPanel");
            var view = root.gameObject.AddComponent<PlacementPanelView>();
            view._session = session;
            view._placement = placement;
            view.Build(root);
            placement.Changed += view.Refresh;
            view.Refresh();
            return view;
        }

        private void OnDestroy()
        {
            if (_placement != null)
                _placement.Changed -= Refresh;
        }

        private void Build(RectTransform root)
        {
            _root = root;
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(0f, Height);
            root.anchoredPosition = Vector2.zero;
            root.gameObject.AddComponent<Image>().color = new Color32(0x17, 0x14, 0x24, 0xFA);

            Image line = UiFactory.CreatePanel(root, "Edge", HudPalette.ApFilled);
            Place(line.rectTransform, 0f, 1f, Height - 2f, 2f, 0f);
            _instruction = UiFactory.CreateText(root, "Instruction", 34f, TextAlignmentOptions.Left);
            Place(_instruction.rectTransform, 0f, 0.8f, 394f, 94f, 36f);
            _instruction.enableAutoSizing = true;
            _instruction.fontSizeMin = 25f;
            _instruction.fontSizeMax = 34f;
            _counter = UiFactory.CreateText(root, "Count", 40f, TextAlignmentOptions.Right);
            Place(_counter.rectTransform, 0.8f, 1f, 394f, 94f, 28f);
            _counter.fontStyle = FontStyles.Bold;
            _counter.color = Gold;

            _row = UiFactory.CreateRect(root, "Lineup");
            Place(_row, 0f, 1f, 157f, CardHeight, 26f);

            Button change = UiFactory.CreateButton(root, "ChangeLineup", "편성 변경", HudPalette.ApEmpty, () => _placement.ReopenLineup());
            Place((RectTransform)change.transform, 0f, 0.40f, 24f, 112f, 34f);
            Round((Image)change.targetGraphic);
            Frame(change.transform, HudPalette.ButtonBorder, 2f);
            _confirmButton = UiFactory.CreateButton(root, "Confirm", "배치 확정", Gold, () => _placement.Confirm());
            Place((RectTransform)_confirmButton.transform, 0.40f, 1f, 24f, 112f, 34f);
            ((RectTransform)change.transform).offsetMax += new Vector2(22f, 0f);
            ((RectTransform)_confirmButton.transform).offsetMin -= new Vector2(22f, 0f);
            Round((Image)_confirmButton.targetGraphic);
            _confirmLabel = _confirmButton.GetComponentInChildren<TextMeshProUGUI>();
            _confirmLabel.fontStyle = FontStyles.Bold;
            _confirmLabel.fontSize = 39f;
        }

        private static void Place(RectTransform rect, float left, float right, float y, float height, float inset)
        {
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(right, 0f);
            rect.offsetMin = new Vector2(inset, y);
            rect.offsetMax = new Vector2(-inset, y + height);
        }

        private static void Round(Image image, float thickness = 0f)
        {
            image.sprite = RoundedSprite.GetShape(16f, thickness);
            image.type = Image.Type.Sliced;
        }

        private static Image Frame(Transform parent, Color color, float thickness)
        {
            Image frame = UiFactory.CreatePanel(parent, "Frame", color);
            frame.raycastTarget = false;
            UiFactory.Stretch(frame.rectTransform);
            Round(frame, thickness);
            return frame;
        }

        private void LateUpdate()
        {
            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0 || Screen.width <= 0 || Screen.height <= 0)
                return;

            float y = safe.yMin / Screen.height;
            _root.anchorMin = new Vector2(safe.xMin / Screen.width, y);
            _root.anchorMax = new Vector2(safe.xMax / Screen.width, y);
        }

        private void Refresh()
        {
            bool visible = _placement.PlacingTeam.HasValue && _placement.IsLineupConfirmed;
            _root.gameObject.SetActive(visible);
            if (!visible)
                return;

            EnsureCards();
            bool ready = _placement.CanConfirm;
            _counter.text = $"{_placement.Pending.Count} / {_placement.RequiredCount}";
            _instruction.text = ready ? "배치 완료 · 놓인 칸을 누르면 다시 고릅니다" : "캐릭터를 고른 뒤 표시된 빈칸을 누르세요";
            foreach (Card card in _cards)
            {
                bool placed = _placement.IsPlaced(card.Id);
                bool selected = _placement.SelectedCharacterId == card.Id;
                Color accent = selected ? Gold : placed ? Placed : HudPalette.ButtonBorder;
                card.Border.color = accent;
                card.Label.color = selected || placed ? accent : Color.white;
                card.Badge.color = selected || placed ? accent : Ink;
                card.Number.color = selected || placed ? Ink : Color.white;
                card.Face.color = placed && !selected ? Color.Lerp(Color.white, Ink, 0.38f) : Color.white;
                if (selected)
                    _instruction.text = $"<color=#F8CF84>{card.Label.text}</color>　·　{(placed ? "옮길 빈칸" : "배치할 빈칸")}을 누르세요";
            }

            _confirmButton.interactable = ready;
            _confirmButton.targetGraphic.color = ready ? Gold : HudPalette.ApEmpty;
            _confirmLabel.color = ready ? Ink : HudPalette.ButtonBorder;
        }

        private void EnsureCards()
        {
            IReadOnlyList<string> lineup = _placement.Lineup;
            if (_cards.Select(card => card.Id).SequenceEqual(lineup))
                return;

            foreach (Card card in _cards)
                Destroy(card.Button.gameObject);
            _cards.Clear();

            IReadOnlyList<CharacterDefinition> characters = _session.Game.GetCharacters();
            for (int i = 0; i < lineup.Count; i++)
            {
                string id = lineup[i];
                string name = characters.FirstOrDefault(c => c.Id == id)?.Name ?? id;
                _cards.Add(CreateCard(id, name, i, lineup.Count));
            }
        }

        private Card CreateCard(string id, string coreName, int index, int count)
        {
            var catalog = _session.Content.Lobby.Characters;
            string name = catalog != null ? catalog.FindShortName(id, coreName) : coreName;
            var card = new Card { Id = id };
            card.Button = UiFactory.CreateButton(_row, $"Character {id}", name, Ink, () => _placement.SelectCharacter(id));
            var rect = (RectTransform)card.Button.transform;
            Place(rect, (float)index / count, (float)(index + 1) / count, 0f, CardHeight, 8f);
            Round((Image)card.Button.targetGraphic);

            card.Label = card.Button.GetComponentInChildren<TextMeshProUGUI>();
            Place(card.Label.rectTransform, 0f, 1f, 3f, NameHeight, 8f);
            card.Label.enableAutoSizing = true;
            card.Label.fontSizeMax = 32f;
            card.Label.fontSizeMin = 21f;
            card.Label.fontStyle = FontStyles.Bold;
            card.Face = UiFactory.CreatePanel(rect, "Face", Color.white);
            card.Face.raycastTarget = false;
            card.Face.preserveAspect = true;
            card.Face.sprite = catalog != null ? catalog.FindFace(id) : null;
            card.Face.enabled = card.Face.sprite != null;
            Place(card.Face.rectTransform, 0f, 1f, NameHeight, CardHeight - NameHeight - 8f, 8f);

            card.Badge = UiFactory.CreatePanel(rect, "Badge", Ink);
            card.Badge.raycastTarget = false;
            Round(card.Badge);
            UiFactory.Place(card.Badge.rectTransform, Vector2.up, new Vector2(9f, -9f), new Vector2(47f, 47f));
            card.Number = UiFactory.CreateText(card.Badge.transform, "Number", 30f, TextAlignmentOptions.Center);
            card.Number.fontStyle = FontStyles.Bold;
            card.Number.text = (index + 1).ToString();
            UiFactory.Stretch(card.Number.rectTransform);
            card.Border = Frame(rect, HudPalette.ButtonBorder, 4f);
            return card;
        }
    }
}
