using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 모든 캐릭터가 같이 쓰는 얼굴 모양과 행동 아이콘. Resources/CharacterCommonVisual 에 둔다(기본 앱에 들어간다). 화면은 CharacterVisualCatalog 로 읽는다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Character Common Visual", fileName = "CharacterCommonVisual")]
    public class CharacterCommonVisual : ScriptableObject
    {
        public const string ResourcePath = "CharacterCommonVisual";

        [Header("Face Shape (비우면 원)")]
        [Tooltip("얼굴을 자를 모양. 흰색/불투명 부분만 보인다. 정사각형 스프라이트 권장.")]
        [SerializeField] private Sprite faceMask;
        [Tooltip("얼굴 뒤 테두리 모양. 팀 색으로 칠해진다. 정사각형 스프라이트 권장.")]
        [SerializeField] private Sprite faceFrame;

        [Header("Action Icons")]
        [Tooltip("기본 공격(유닛/장애물) 때 공격자 얼굴 위에 잠깐 띄우는 아이콘.")]
        [SerializeField] private Sprite basicAttackIcon;
        [Tooltip("스킬 시전 때 시전자 얼굴 위에 잠깐 띄우는 아이콘(모든 스킬 공통).")]
        [SerializeField] private Sprite skillCastIcon;

        public Sprite FaceMask => faceMask;
        public Sprite FaceFrame => faceFrame;
        public Sprite BasicAttackIcon => basicAttackIcon;
        public Sprite SkillCastIcon => skillCastIcon;
    }
}
