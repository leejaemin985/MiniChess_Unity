using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 설치물(박격포)의 포구 지점. +Z 가 포신 방향이고, 부모가 설치물 루트다(설치물 프리팹의 루트 바로 아래에 둔다).
    /// 포격 발사 이펙트(MortarLaunchEffect)가 시전자 몸체에서 찾아, 발사 연기를 설치물 자리/방향에 맞추고 포탄을 여기서 포신 방향으로 쏜다.
    /// </summary>
    public class MortarMuzzle : MonoBehaviour
    {
        /// <summary>설치물 루트(포구의 부모). 발사 연기는 이 자리/방향 기준으로 놓인다.</summary>
        public Transform Deployed => transform.parent;
    }
}
