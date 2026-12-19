using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 배치 단계 UI(편성을 확정한 뒤). 아래에서부터 [편성 변경 · 배치 확정] → [편성한 캐릭터 얼굴 버튼 한 줄] → [안내] 순으로 쌓는다.
    /// 캐릭터를 고르는 일은 캐릭터 선택 화면(CharacterSelectView)이 맡고, 여기서는 편성한 캐릭터만 골라 칸에 놓는다.
    /// 입력은 PlacementDraft 에 넘기고, 배치 단계가 아니거나 편성 전이면 숨는다.
    /// </summary>
    public class PlacementPanelView : MonoBehaviour
    {
        private static readonly Color AvailableColor = new Color(0.15f, 0.35f, 0.55f, 0.95f);
        private static readonly Color SelectedColor = HudPalette.Selected;
        private static readonly Color PlacedColor = new Color(HudPalette.Confirm.r, HudPalette.Confirm.g, HudPalette.Confirm.b, 0.95f);
        private static readonly Color DimFaceColor = new Color(0.55f, 0.55f, 0.55f, 1f);

        private const float ButtonWidth = 190f;
        private const float ButtonHeight = 220f;
        private const float ButtonSpacing = 210f;
        private const float NameHeight = 50f;
        private const float FaceInset = 6f;
        // 맨 아래는 편성 변경/배치 확정 버튼 자리.
        private const float BottomMargin = 140f;

        private GameSession _session;
        private PlacementDraft _placement;

        /// <summary>캐릭터 얼굴과 짧은 이름(로비 자원). 없으면 null.</summary>
        private CharacterVisualCatalog Characters => _session.Content.Lobby.Characters;

        private RectTransform _root;
        private TextMeshProUGUI _title;
        private Button _confirmButton;
        private readonly List<(string CharacterId, Button Button, Image Background, Image Face, TextMeshProUGUI Label)> _buttons =
            new List<(string, Button, Image, Image, TextMeshProUGUI)>();

        public static PlacementPanelView Create(Transform canvasRoot, GameSession session, PlacementDraft placement)
        {
            RectTransform root = UiFactory.CreateRect(canvasRoot, "PlacementPanel");
            UiFactory.Stretch(root);

            var view = root.gameObject.AddComponent<PlacementPanelView>();
            view.Build(root);
            view.Bind(session, placement);
            return view;
        }

        private void Build(RectTransform root)
        {
            _root = root;

            _title = UiFactory.CreateText(root, "Title", 34f, TextAlignmentOptions.Bottom);
            _title.enableWordWrapping = true; // 세로 화면에서 안내 문구가 두 줄로 넘어간다
            UiFactory.Place(_title.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, BottomMargin + ButtonHeight + 10f), new Vector2(1000f, 130f));

            Button change = UiFactory.CreateButton(root, "ChangeLineup", "편성 변경", AvailableColor, () => _placement.ReopenLineup());
            UiFactory.Place((RectTransform)change.transform, new Vector2(0.5f, 0f), new Vector2(-210f, 30f), new Vector2(360f, 90f));

            _confirmButton = UiFactory.CreateButton(root, "Confirm", "배치 확정", SelectedColor, () => _placement.Confirm());
            UiFactory.Place((RectTransform)_confirmButton.transform, new Vector2(0.5f, 0f), new Vector2(210f, 30f), new Vector2(360f, 90f));
        }

        private void Bind(GameSession session, PlacementDraft placement)
        {
            _session = session;
            _placement = placement;
            _placement.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_placement != null)
                _placement.Changed -= Refresh;
        }

        private void Refresh()
        {
            Team? team = _placement.PlacingTeam;
            bool visible = team.HasValue && _placement.IsLineupConfirmed;
            _root.gameObject.SetActive(visible);
            if (!visible)
                return;

            EnsureButtons();
            LayoutCharacterButtons();

            _title.text = $"{TeamText.Whose(team.Value, _session.SoleLocalTeam)} 배치  ({_placement.Pending.Count}/{_placement.RequiredCount})\n"
                + "<size=75%>캐릭터를 고르고 하이라이트된 자기 시작 칸을 클릭하세요. 놓인 칸을 다시 클릭하면 뺍니다.</size>";

            _confirmButton.interactable = _placement.CanConfirm;
        }

        /// <summary>편성한 캐릭터 버튼을 한 줄로 가운데 정렬한다. 고른 캐릭터는 강조, 놓은 캐릭터는 얼굴을 어둡게 한다.</summary>
        private void LayoutCharacterButtons()
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                (string characterId, Button button, Image background, Image face, TextMeshProUGUI _) = _buttons[i];
                float x = (i - (_buttons.Count - 1) * 0.5f) * ButtonSpacing;
                UiFactory.Place((RectTransform)button.transform, new Vector2(0.5f, 0f), new Vector2(x, BottomMargin), new Vector2(ButtonWidth, ButtonHeight));

                bool placed = _placement.IsPlaced(characterId);
                background.color = _placement.SelectedCharacterId == characterId ? SelectedColor : placed ? PlacedColor : AvailableColor;
                face.color = placed ? DimFaceColor : Color.white;
            }
        }

        /// <summary>확정한 편성으로 버튼을 만든다. 편성이 바뀌면 다시 만든다.</summary>
        private void EnsureButtons()
        {
            IReadOnlyList<string> lineup = _placement.Lineup;
            if (_buttons.Select(b => b.CharacterId).SequenceEqual(lineup))
                return;

            foreach (var entry in _buttons)
                Destroy(entry.Button.gameObject);
            _buttons.Clear();

            IReadOnlyList<CharacterDefinition> characters = _session.Game.GetCharacters();
            foreach (string characterId in lineup)
            {
                string id = characterId;
                Button button = UiFactory.CreateButton(_root, $"Character {id}", CharacterName(characters, id), AvailableColor,
                    () => _placement.SelectCharacter(id));

                Image face = UiFactory.CreatePanel(button.transform, "Face", Color.white);
                face.raycastTarget = false;
                face.preserveAspect = true;
                face.sprite = Characters != null ? Characters.FindFace(id) : null;
                face.enabled = face.sprite != null;
                face.rectTransform.anchorMin = Vector2.zero;
                face.rectTransform.anchorMax = Vector2.one;
                face.rectTransform.offsetMin = new Vector2(FaceInset, NameHeight);
                face.rectTransform.offsetMax = new Vector2(-FaceInset, -FaceInset);

                TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
                label.fontSize = 28f;
                label.transform.SetAsLastSibling();
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = new Vector2(1f, 0f);
                label.rectTransform.pivot = new Vector2(0.5f, 0f);
                label.rectTransform.offsetMin = Vector2.zero;
                label.rectTransform.offsetMax = new Vector2(0f, NameHeight);

                _buttons.Add((id, button, (Image)button.targetGraphic, face, label));
            }
        }

        /// <summary>선택 화면과 같은 짧은 이름. 없으면 코어 캐릭터 이름.</summary>
        private string CharacterName(IReadOnlyList<CharacterDefinition> characters, string characterId)
        {
            string coreName = characters.FirstOrDefault(c => c.Id == characterId)?.Name ?? characterId;
            return Characters != null ? Characters.FindShortName(characterId, coreName) : coreName;
        }
    }
}
