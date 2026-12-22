using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    public partial class UnitInfoPanel
    {
        // 선택 전에는 아군 카드가 스킬 줄을 대신한다. 보드와 같은 선택 경로를 사용한다.
        private RectTransform _roster;
        private TMP_Text _rosterTitle;
        private readonly List<RosterCard> _cards = new List<RosterCard>();

        private sealed class RosterCard
        {
            public int UnitId;
            public Button Button;
            public Image Face;
            public TMP_Text Label;
        }

        private void BuildRoster()
        {
            _roster = UiFactory.CreateRect(Bottom, "Roster");
            _roster.anchorMin = Vector2.zero;
            _roster.anchorMax = Vector2.right;
            _roster.pivot = new Vector2(0.5f, 0f);
            _roster.anchoredPosition = new Vector2(0f, 156f);
            _roster.sizeDelta = new Vector2(-72f, 340f);
            _rosterTitle = UiFactory.CreateText(_roster, "Title", 34f, TextAlignmentOptions.Center);
            UiFactory.Place(_rosterTitle.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(970f, 58f));
            _rosterTitle.color = Gold;
        }

        private RosterCard AddCard()
        {
            var card = new RosterCard();
            card.Button = UiFactory.CreateButton(_roster, "Unit", string.Empty, new Color32(48, 42, 66, 255), () =>
            {
                Unit current = _session.State?.FindUnit(card.UnitId);
                if (_selection.Displayed == null && current != null && current.IsOnBoard)
                    _selection.OnCellClicked(current.Position);
            });
            card.Button.gameObject.AddComponent<RoundedFrame>().Thickness = 0f;
            card.Label = card.Button.GetComponentInChildren<TMP_Text>();
            card.Label.enableAutoSizing = true;
            card.Label.fontSizeMin = 20f;
            card.Label.fontSizeMax = 33f;
            card.Label.rectTransform.anchorMax = Vector2.right;
            card.Label.rectTransform.pivot = new Vector2(0.5f, 0f);
            card.Label.rectTransform.sizeDelta = new Vector2(-8f, 94f);
            card.Label.rectTransform.anchoredPosition = new Vector2(0f, 7f);
            card.Face = UiFactory.CreatePanel(card.Button.transform, "Face", Color.white);
            card.Face.raycastTarget = false;
            card.Face.preserveAspect = true;
            UiFactory.Place(card.Face.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -13f), new Vector2(144f, 144f));
            _cards.Add(card);
            return card;
        }

        private void RefreshRoster(bool show)
        {
            _roster.gameObject.SetActive(show);
            if (!show)
                return;
            GameState state = _session.State;
            Team team = _session.SoleLocalTeam ?? state.CurrentTeam;
            bool ownTurn = _session.IsLocallyControlled(state.CurrentTeam);
            _rosterTitle.text = _session.IsBusy ? "행동 중" : ownTurn ? "전장에서 또는 아래에서 기물을 선택하세요" : "기물을 누르면 정보를 볼 수 있습니다";
            int count = 0;
            foreach (Unit unit in state.AllUnits())
            {
                if (unit.Team != team || !unit.IsOnBoard || unit.IsSummon)
                    continue;
                var card = count < _cards.Count ? _cards[count] : AddCard();
                card.UnitId = unit.Id;
                card.Button.gameObject.SetActive(true);
                card.Button.interactable = !_session.IsBusy;
                card.Face.sprite = FindFace(unit);
                card.Face.enabled = card.Face.sprite != null;
                bool ended = ownTurn && unit.TurnState.ActionsEnded;
                card.Face.color = ended ? Color.gray : Color.white;
                string status = ended ? "행동 종료" : $"HP  {unit.Stats.CurrentHp} / {unit.Stats.MaxHp}";
                card.Label.text = $"{ShortName(unit)}\n<size=83%><color=#A7E3C4>{status}</color></size>";
                count++;
            }
            float width = Mathf.Min(234f, 1008f / Mathf.Max(count, 1) - 16f);
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].Button.gameObject.SetActive(i < count);
                float x = (i - (count - 1) * 0.5f) * (width + 16f);
                UiFactory.Place((RectTransform)_cards[i].Button.transform, new Vector2(0.5f, 0f), new Vector2(x, 0f), new Vector2(width, 268f));
            }
        }
    }
}
