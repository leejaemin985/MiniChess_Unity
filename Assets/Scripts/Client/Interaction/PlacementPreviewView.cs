using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 확정 전 배치(PlacementDraft.Pending)를 칸마다 동그란 얼굴(PlacementToken)로 보여준다.
    /// 확정하면 바로 지운다. 캐릭터 모델은 전투가 시작될 때 나타난다(UnitSpawnView).
    /// </summary>
    public class PlacementPreviewView : MonoBehaviour
    {
        private readonly Dictionary<string, PlacementToken> _tokens = new Dictionary<string, PlacementToken>();
        private PlacementDraft _placement;
        private Func<BoardCoordinates> _coordinates;
        private Func<string, Sprite> _face;

        /// <summary>토큰을 만든 팀. 한 화면 교대에서 다음 팀으로 넘어가면 색이 달라 다시 만든다.</summary>
        private Team? _team;

        /// <param name="face">캐릭터 Id → 얼굴 스프라이트(없으면 null, 빈 원).</param>
        public void Initialize(PlacementDraft placement, Func<BoardCoordinates> coordinates, Func<string, Sprite> face)
        {
            if (_placement != null)
                _placement.Changed -= Refresh;

            _placement = placement;
            _coordinates = coordinates;
            _face = face;
            _placement.Changed += Refresh;
        }

        private void OnDestroy()
        {
            if (_placement != null)
                _placement.Changed -= Refresh;
        }

        /// <summary>놓인 캐릭터의 토큰을 만들고 칸에 맞춰 옮긴다. 빠진 캐릭터의 토큰은 지운다.</summary>
        private void Refresh()
        {
            BoardCoordinates coordinates = _coordinates();
            Team? team = coordinates != null ? _placement.PlacingTeam : null;
            foreach (string characterId in _tokens.Keys.ToList())
            {
                if (team.HasValue && team == _team && _placement.IsPlaced(characterId))
                    continue;

                Destroy(_tokens[characterId].gameObject);
                _tokens.Remove(characterId);
            }

            _team = team;
            if (!team.HasValue)
                return;

            foreach (KeyValuePair<Position, string> pair in _placement.Pending)
            {
                if (!_tokens.TryGetValue(pair.Value, out PlacementToken token))
                {
                    token = PlacementToken.Create(transform, pair.Value, _face(pair.Value), team.Value, coordinates.CellSize);
                    _tokens[pair.Value] = token;
                }

                token.SetCell(coordinates.ToWorld(pair.Key));
                token.SetSelected(pair.Value == _placement.SelectedCharacterId);
            }
        }

        /// <summary>레이가 맞는 토큰 중 가장 가까운 것의 칸. 없으면 null.</summary>
        public Position? Pick(Ray ray)
        {
            Position? picked = null;
            float nearest = float.PositiveInfinity;
            foreach (KeyValuePair<Position, string> pair in _placement.Pending)
            {
                if (!_tokens.TryGetValue(pair.Value, out PlacementToken token) || !token.TryPick(ray, out float distance) || distance >= nearest)
                    continue;

                nearest = distance;
                picked = pair.Key;
            }

            return picked;
        }
    }
}
