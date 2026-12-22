using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using TMPro;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 확정 전 배치(PlacementDraft.Pending)를 몸체 + 발밑 팀 색 고리 + 하단 편성 카드 번호로 보여준다.
    /// 몸체는 UnitView 와 같이 캐릭터 모델 프리팹(있으면, 상대 진영 쪽을 봄)을, 없으면 옅은 팀 색 캡슐을 쓴다.
    /// 확정되면 코어 유닛이 생겨 UnitsView 가 그리므로 여기서는 지운다.
    /// </summary>
    public class PlacementPreviewView : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float ghostLighten = 0.5f;

        private readonly List<GameObject> _ghosts = new List<GameObject>();
        private PlacementDraft _placement;
        private Func<BoardCoordinates> _coordinates;
        private Func<Team, Color> _teamColor;
        private Func<string, string> _characterName;
        private Func<string, GameObject> _bodyPrefab;
        private Func<Team, float> _facingYaw;

        /// <param name="bodyPrefab">캐릭터 Id → 몸체 모델 프리팹(없으면 null, 캡슐). null 이면 모두 캡슐.</param>
        /// <param name="facingYaw">팀 → 몸체가 바라볼 방향(도). null 이면 +z.</param>
        public void Initialize(
            PlacementDraft placement, Func<BoardCoordinates> coordinates, Func<Team, Color> teamColor, Func<string, string> characterName,
            Func<string, GameObject> bodyPrefab = null, Func<Team, float> facingYaw = null)
        {
            if (_placement != null)
                _placement.Changed -= Refresh;

            _placement = placement;
            _coordinates = coordinates;
            _teamColor = teamColor;
            _characterName = characterName;
            _bodyPrefab = bodyPrefab;
            _facingYaw = facingYaw;
            _placement.Changed += Refresh;
        }

        private void OnDestroy()
        {
            if (_placement != null)
                _placement.Changed -= Refresh;
        }

        private void Refresh()
        {
            Clear();

            BoardCoordinates coordinates = _coordinates();
            if (!_placement.PlacingTeam.HasValue || coordinates == null)
                return;

            Team team = _placement.PlacingTeam.Value;
            Color color = Color.Lerp(_teamColor(team), Color.white, ghostLighten);
            float facing = _facingYaw?.Invoke(team) ?? 0f;
            foreach (KeyValuePair<Position, string> pair in _placement.Pending)
            {
                string id = pair.Value;
                int index = 0;
                while (index < _placement.Lineup.Count && _placement.Lineup[index] != id)
                    index++;
                bool selected = _placement.SelectedCharacterId == id;
                _ghosts.Add(CreateGhost(coordinates.ToWorld(pair.Key), color, id, index + 1, selected, facing));
            }
        }

        private void Clear()
        {
            foreach (GameObject ghost in _ghosts)
            {
                if (ghost != null)
                    Destroy(ghost);
            }

            _ghosts.Clear();
        }

        private GameObject CreateGhost(Vector3 position, Color color, string id, int number, bool selected, float facingYaw)
        {
            var root = new GameObject($"Placement {_characterName(id)}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = position;

            GameObject bodyPrefab = _bodyPrefab?.Invoke(id);
            if (bodyPrefab != null)
            {
                // UnitView 와 같은 모델 몸체(피벗 발밑, 높이 1), 상대 진영 쪽을 본다.
                GameObject model = Instantiate(bodyPrefab, root.transform, false);
                model.name = "Body";
                model.transform.localRotation = Quaternion.Euler(0f, facingYaw, 0f) * model.transform.localRotation;
            }
            else
            {
                // UnitView 와 같은 크기(높이 1, 폭 0.6)의 캡슐.
                GameObject body = RuntimePrimitive.Create(PrimitiveType.Capsule);
                body.name = "Body";
                Destroy(body.GetComponent<Collider>()); // 클릭은 칸이 받는다
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = Vector3.up * 0.5f;
                body.transform.localScale = new Vector3(0.6f, 0.5f, 0.6f);
                SetColor(body.GetComponent<Renderer>(), color);
            }

            var gold = new Color32(0xF8, 0xCF, 0x84, 0xFF);
            CreateRing(root.transform, selected ? (Color)gold : color);

            // 한 줄에 여러 캐릭터가 붙어도 이름이 겹치지 않도록 카드와 같은 번호만 띄운다.
            var labelObject = new GameObject("LineupNumber");
            labelObject.transform.SetParent(root.transform, false);
            labelObject.transform.localPosition = Vector3.up * 1.1f;
            labelObject.AddComponent<Billboard>();

            var text = labelObject.AddComponent<TextMeshPro>();
            KoreanFont.Apply(text);
            text.text = number.ToString();
            text.fontSize = 3.6f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Bottom;
            text.enableWordWrapping = false;
            text.color = selected ? gold : new Color32(0x9B, 0xE5, 0xCE, 0xFF);
            text.outlineWidth = 0.35f;
            text.outlineColor = new Color32(0x15, 0x10, 0x22, 0xFF);
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.rectTransform.sizeDelta = new Vector2(0.6f, 0.4f);

            return root;
        }

        /// <summary>발밑에 옅은 팀 색 고리(UnitView 의 팀 고리와 같은 TeamRing).</summary>
        private static void CreateRing(Transform parent, Color color)
        {
            Renderer ring = TeamRing.Create(parent);
            if (ring != null)
                SetColor(ring, color);
        }

        private static void SetColor(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            RendererColor.SetBaseColor(renderer, block, color);
        }
    }
}
