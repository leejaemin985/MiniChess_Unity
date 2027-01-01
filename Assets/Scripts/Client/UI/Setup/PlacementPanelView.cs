using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 배치 단계의 화면 아래 패널(프리팹 Resources/UI/PlacementPanel). 위는 보고 있는 캐릭터(얼굴, 이름, 역할)와 놓은 수, 아래는 편성한 캐릭터의 원형 얼굴 한 줄.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다. 얼굴 버튼은 템플릿(비활성 자식)을 복제해 만든다.
    /// 캐릭터를 고르는 일은 캐릭터 선택 화면(CharacterSelectView)이 맡고, 여기서는 편성한 캐릭터만 골라 칸에 놓는다. 배치 완료 버튼은 상단 바(TopBarView)에 있다.
    /// 입력은 PlacementDraft 에 넘기고, 배치 중인 팀이 없으면 숨는다.
    /// </summary>
    public class PlacementPanelView : MonoBehaviour
    {
        public const string ResourcePath = "UI/PlacementPanel";

        [Serializable]
        private struct RoleIcon
        {
            public CharacterRole role;
            public Sprite icon;
        }

        [Tooltip("패널 바탕. 이 화면의 팀이 배치 중일 때만 보인다.")]
        [SerializeField] private GameObject bottom;

        [Header("Character (고른 캐릭터, 고르지 않았으면 마지막으로 본 캐릭터)")]
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image roleImage;
        [SerializeField] private TMP_Text roleText;
        [SerializeField] private RoleIcon[] roleIcons = Array.Empty<RoleIcon>();
        [SerializeField] private TMP_Text countText;

        [Header("Tokens")]
        [SerializeField] private PlacementTokenView tokenTemplate;
        [SerializeField] private Transform tokenContainer;

        private GameSession _session;
        private PlacementDraft _placement;
        private readonly List<(string CharacterId, PlacementTokenView View)> _tokens = new List<(string, PlacementTokenView)>();

        /// <summary>위쪽에 보이는 캐릭터. 편성이 바뀌면 첫 캐릭터로 돌아간다.</summary>
        private string _shownId;

        /// <summary>캐릭터 얼굴(로비 자원). 없으면 null.</summary>
        private CharacterVisualCatalog Characters => _session.Content.Lobby.Characters;

        public void Bind(GameSession session)
        {
            _session = session;
            _placement = session.Placement;
            KoreanFont.ApplyToDefaultTexts(gameObject);
            tokenTemplate.gameObject.SetActive(false);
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
            bool visible = _placement.PlacingTeam.HasValue;
            bottom.SetActive(visible);
            if (!visible)
                return;

            EnsureTokens();
            foreach ((string id, PlacementTokenView view) in _tokens)
                view.SetSelected(_placement.SelectedCharacterId == id);

            countText.text = PlacementText.Count(_placement.Pending.Count, _placement.RequiredCount);
            _shownId = _placement.SelectedCharacterId ?? _shownId;
            RefreshCharacter(Find(_shownId));
        }

        private void RefreshCharacter(CharacterDefinition character)
        {
            portrait.sprite = character != null ? FindFace(character.Id) : null;
            portrait.enabled = portrait.sprite != null;
            nameText.text = character != null ? character.Name : string.Empty;
            roleText.text = character != null ? RoleText.Name(character.Role) : string.Empty;
            roleImage.sprite = character != null ? FindRoleIcon(character.Role) : null;
            roleImage.enabled = roleImage.sprite != null;
        }

        /// <summary>확정한 편성으로 얼굴 버튼을 만든다. 편성이 바뀌면 다시 만든다.</summary>
        private void EnsureTokens()
        {
            IReadOnlyList<string> lineup = _placement.Lineup;
            if (_tokens.Select(token => token.CharacterId).SequenceEqual(lineup))
                return;

            foreach ((string _, PlacementTokenView view) in _tokens)
                Destroy(view.gameObject);
            _tokens.Clear();
            _shownId = lineup.FirstOrDefault();

            foreach (string id in lineup)
            {
                string characterId = id;
                CharacterDefinition character = Find(id);
                PlacementTokenView view = Instantiate(tokenTemplate, tokenContainer);
                view.name = $"Token {id}";
                view.gameObject.SetActive(true);
                view.Set(FindFace(id), character != null ? FindRoleIcon(character.Role) : null);
                view.Button.onClick.AddListener(() => _placement.SelectCharacter(characterId));
                _tokens.Add((id, view));
            }
        }

        private CharacterDefinition Find(string characterId) =>
            _session.Game.GetCharacters().FirstOrDefault(c => c.Id == characterId);

        private Sprite FindFace(string characterId) => Characters != null ? Characters.FindFace(characterId) : null;

        private Sprite FindRoleIcon(CharacterRole role) => roleIcons.FirstOrDefault(entry => entry.role == role).icon;
    }
}
