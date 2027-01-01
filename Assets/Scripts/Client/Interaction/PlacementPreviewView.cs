using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using TMPro;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 확정 전 배치(PlacementDraft.Pending)를 몸체 + 발밑 옅은 팀 색 고리 + 이름으로 보여준다.
    /// 몸체는 UnitView 와 같이 캐릭터 모델 프리팹(있으면, 상대 진영 쪽을 봄)을, 없으면 옅은 팀 색 캡슐을 쓴다.
    /// 확정되면 코어 유닛이 생겨 UnitsView 가 그리므로 여기서는 지운다.
    /// </summary>
    public class PlacementPreviewView : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float ghostLighten = 0.5f;

        private readonly Dictionary<string, (GameObject Root, GhostLook Look)> _ghosts = new Dictionary<string, (GameObject Root, GhostLook Look)>();
        private PlacementDraft _placement;
        private Func<BoardCoordinates> _coordinates;
        private Func<Team, Color> _teamColor;
        private Func<string, string> _characterName;
        private Func<string, GameObject> _bodyPrefab;
        private Func<Team, float> _facingYaw;
        private Func<float> _unitScale;

        /// <param name="unitScale">몸 크기 배율(UnitView 와 같은 값).</param>
        /// <param name="bodyPrefab">캐릭터 Id → 몸체 모델 프리팹(없으면 null, 캡슐). null 이면 모두 캡슐.</param>
        /// <param name="facingYaw">팀 → 몸체가 바라볼 방향(도). null 이면 +z.</param>
        public void Initialize(
            PlacementDraft placement, Func<BoardCoordinates> coordinates, Func<Team, Color> teamColor, Func<string, string> characterName,
            Func<float> unitScale, Func<string, GameObject> bodyPrefab = null, Func<Team, float> facingYaw = null)
        {
            if (_placement != null)
                _placement.Changed -= Refresh;

            _placement = placement;
            _coordinates = coordinates;
            _teamColor = teamColor;
            _characterName = characterName;
            _unitScale = unitScale;
            _bodyPrefab = bodyPrefab;
            _facingYaw = facingYaw;
            _placement.Changed += Refresh;
        }

        private void OnDestroy()
        {
            if (_placement != null)
                _placement.Changed -= Refresh;
        }

        /// <summary>
        /// 배치가 바뀐 캐릭터의 몸체만 지우고 만든다. 캐릭터를 고르기만 해도 불리므로, 그대로인 캐릭터까지 다시 만들면
        /// 대기 동작과 머리카락, 옷자락의 흔들림이 매번 처음부터 시작한다.
        /// </summary>
        private void Refresh()
        {
            var wanted = new Dictionary<string, GhostLook>();
            BoardCoordinates coordinates = _coordinates();
            if (_placement.PlacingTeam.HasValue && coordinates != null)
            {
                Team team = _placement.PlacingTeam.Value;
                Color color = Color.Lerp(_teamColor(team), Color.white, ghostLighten);
                float facing = _facingYaw?.Invoke(team) ?? 0f;
                float scale = _unitScale();
                foreach (KeyValuePair<Position, string> pair in _placement.Pending)
                    wanted[pair.Value] = new GhostLook(coordinates.ToWorld(pair.Key), color, _bodyPrefab?.Invoke(pair.Value), facing, scale);
            }

            foreach (string characterId in _ghosts.Keys.ToList())
            {
                (GameObject root, GhostLook look) = _ghosts[characterId];
                if (root != null && wanted.TryGetValue(characterId, out GhostLook next) && next.Equals(look))
                    continue;

                if (root != null)
                    Destroy(root);
                _ghosts.Remove(characterId);
            }

            foreach (KeyValuePair<string, GhostLook> pair in wanted)
            {
                if (!_ghosts.ContainsKey(pair.Key))
                    _ghosts[pair.Key] = (CreateGhost(_characterName(pair.Key), pair.Value), pair.Value);
            }
        }

        /// <summary>레이가 맞는 몸체 중 가장 가까운 것의 칸(판정은 UnitView 와 같은 몸통 원기둥). 없으면 null.</summary>
        public Position? Pick(Ray ray)
        {
            Position? picked = null;
            BoardCoordinates coordinates = _coordinates();
            if (_ghosts.Count == 0 || coordinates == null)
                return null;

            float nearest = float.PositiveInfinity;
            float scale = _unitScale();
            foreach (Position cell in _placement.Pending.Keys)
            {
                float before = nearest;
                BodyPick.Cylinder(ray, coordinates.ToWorld(cell), BodyPick.Radius * scale, scale, ref nearest);
                if (nearest < before)
                    picked = cell;
            }

            return picked;
        }

        private GameObject CreateGhost(string label, GhostLook look)
        {
            var root = new GameObject($"Placement {label}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = look.Position;
            float scale = look.Scale;

            if (look.BodyPrefab != null)
            {
                // UnitView 와 같은 모델 몸체(피벗 발밑, 높이 1), 상대 진영 쪽을 본다.
                GameObject model = Instantiate(look.BodyPrefab, root.transform, false);
                model.name = "Body";
                model.transform.localScale *= scale;
                model.transform.localRotation = Quaternion.Euler(0f, look.FacingYaw, 0f) * model.transform.localRotation;
            }
            else
            {
                // UnitView 와 같은 크기(높이 1, 폭 0.6)의 캡슐.
                GameObject body = RuntimePrimitive.Create(PrimitiveType.Capsule);
                body.name = "Body";
                Destroy(body.GetComponent<Collider>()); // 클릭은 칸이 받는다
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = Vector3.up * (0.5f * scale);
                body.transform.localScale = new Vector3(0.6f, 0.5f, 0.6f) * scale;
                SetColor(body.GetComponent<Renderer>(), look.Color);
            }

            CreateRing(root.transform, look.Color, scale);

            var labelObject = new GameObject("Label");
            labelObject.transform.SetParent(root.transform, false);
            labelObject.transform.localPosition = Vector3.up * (scale + 0.1f);
            labelObject.AddComponent<Billboard>();

            var text = labelObject.AddComponent<TextMeshPro>();
            KoreanFont.Apply(text);
            text.text = $"<size=70%>{label}</size>";
            text.fontSize = 3f;
            text.alignment = TextAlignmentOptions.Bottom;
            text.enableWordWrapping = false;
            text.color = Color.white;
            text.outlineWidth = 0.25f;
            text.outlineColor = Color.black;
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.rectTransform.sizeDelta = new Vector2(2.5f, 1f);

            return root;
        }

        /// <summary>발밑에 옅은 팀 색 고리(UnitView 의 팀 고리와 같은 TeamRing).</summary>
        private static void CreateRing(Transform parent, Color color, float scale)
        {
            Renderer ring = TeamRing.Create(parent);
            if (ring == null)
                return;

            ring.transform.localScale *= scale;
            SetColor(ring, color);
        }

        private static void SetColor(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            RendererColor.SetBaseColor(renderer, block, color);
        }

        /// <summary>몸체를 만드는 데 쓴 값. 모두 같으면 다시 만들지 않는다.</summary>
        private readonly struct GhostLook : IEquatable<GhostLook>
        {
            public readonly Vector3 Position;
            public readonly Color Color;
            public readonly GameObject BodyPrefab;
            public readonly float FacingYaw;
            public readonly float Scale;

            public GhostLook(Vector3 position, Color color, GameObject bodyPrefab, float facingYaw, float scale)
            {
                Position = position;
                Color = color;
                BodyPrefab = bodyPrefab;
                FacingYaw = facingYaw;
                Scale = scale;
            }

            public bool Equals(GhostLook other) =>
                Position == other.Position && Color == other.Color && BodyPrefab == other.BodyPrefab &&
                Mathf.Approximately(FacingYaw, other.FacingYaw) && Mathf.Approximately(Scale, other.Scale);
        }
    }
}
