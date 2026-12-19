using MiniChess.Client.Common;
using MiniChess.Core.State;
using MiniChess.Core.Tokens;
using UnityEngine;

namespace MiniChess.Client.Board
{
    /// <summary>코어의 토큰 상태에 맞춰 HP/AP 프리팹을 보드 위에 표시한다.</summary>
    public class TokensView : MonoBehaviour
    {
        private GameObject _hpPrefab;
        private GameObject _apPrefab;
        private BoardCoordinates _coordinates;
        private Token _shown;
        private GameObject _marker;

        /// <param name="hpPrefab">HP 토큰 프리팹(전투 자원). null 이면 그 토큰을 그리지 않는다. apPrefab 도 같다.</param>
        public void Build(BoardCoordinates coordinates, GameObject hpPrefab, GameObject apPrefab)
        {
            Clear();
            _coordinates = coordinates;
            _hpPrefab = hpPrefab;
            _apPrefab = apPrefab;
        }

        /// <summary>온라인에서는 상태 객체가 매번 바뀌므로 토큰의 값으로 비교한다.</summary>
        public void Sync(GameState state)
        {
            Token token = state?.Token;
            if (token?.Kind == _shown?.Kind && token?.Position == _shown?.Position && token?.Team == _shown?.Team)
                return;

            Clear();
            if (token == null || _coordinates == null)
                return;

            GameObject prefab = GetPrefab(token.Kind);
            if (prefab == null)
                return;

            _marker = Instantiate(prefab, transform, false);
            _marker.name = $"Token {token.Kind} {token.Position}";
            _marker.transform.position = _coordinates.ToWorld(token.Position);
            _shown = token;
        }

        public void Clear()
        {
            if (_marker != null)
                Destroy(_marker);
            _marker = null;
            _shown = null;
        }

        private GameObject GetPrefab(TokenKind kind)
        {
            GameObject prefab = kind == TokenKind.Heal ? _hpPrefab : _apPrefab;
            if (prefab == null)
                Debug.LogError($"[TokensView] {kind} 토큰 프리팹이 없음", this);
            return prefab;
        }
    }
}
