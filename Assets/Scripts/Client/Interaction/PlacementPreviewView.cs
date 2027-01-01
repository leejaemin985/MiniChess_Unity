using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 배치 단계의 캐릭터(확정 전 배치와 확정한 팀, PlacementTokens)를 칸마다 동그란 얼굴(PlacementToken)로 보여준다.
    /// 전투가 시작되면 캐릭터 모델이 나타나므로(UnitSpawnView) 모두 지운다.
    /// </summary>
    public class PlacementPreviewView : MonoBehaviour
    {
        private readonly Dictionary<(Team Team, string CharacterId), PlacementToken> _tokens = new Dictionary<(Team, string), PlacementToken>();
        private PlacementDraft _placement;
        private Func<GameState> _state;
        private Func<BoardCoordinates> _coordinates;
        private Func<string, Sprite> _face;

        /// <param name="state">이 화면의 시점 경기 상태(확정한 팀의 배치를 읽는다).</param>
        /// <param name="face">캐릭터 Id → 얼굴 스프라이트(없으면 null, 빈 원).</param>
        public void Initialize(PlacementDraft placement, Func<GameState> state, Func<BoardCoordinates> coordinates, Func<string, Sprite> face)
        {
            if (_placement != null)
                _placement.Changed -= Refresh;

            _placement = placement;
            _state = state;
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
            List<PlacementTokenInfo> shown = PlacementTokens.Collect(_placement, coordinates != null ? _state() : null);
            foreach ((Team, string) key in _tokens.Keys.Except(shown.Select(info => (info.Team, info.CharacterId))).ToList())
            {
                Destroy(_tokens[key].gameObject);
                _tokens.Remove(key);
            }

            foreach (PlacementTokenInfo info in shown)
            {
                if (!_tokens.TryGetValue((info.Team, info.CharacterId), out PlacementToken token))
                {
                    token = PlacementToken.Create(transform, info.CharacterId, _face(info.CharacterId), info.Team, coordinates.CellSize);
                    _tokens[(info.Team, info.CharacterId)] = token;
                }

                token.SetCell(coordinates.ToWorld(info.Cell));
                token.SetSelected(info.IsSelected);
            }
        }

        /// <summary>레이가 맞는 확정 전 토큰 중 가장 가까운 것의 칸. 없으면 null(확정한 팀의 토큰은 누를 수 없다).</summary>
        public Position? Pick(Ray ray)
        {
            Position? picked = null;
            if (!_placement.PlacingTeam.HasValue)
                return picked;

            float nearest = float.PositiveInfinity;
            foreach (KeyValuePair<Position, string> pair in _placement.Pending)
            {
                if (!_tokens.TryGetValue((_placement.PlacingTeam.Value, pair.Value), out PlacementToken token) || !token.TryPick(ray, out float distance) || distance >= nearest)
                    continue;

                nearest = distance;
                picked = pair.Key;
            }

            return picked;
        }
    }
}
