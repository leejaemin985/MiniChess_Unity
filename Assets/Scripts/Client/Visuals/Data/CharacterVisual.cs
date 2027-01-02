using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 캐릭터 하나의 정보(키워드, 일러스트, 얼굴, 스킬 설명과 그림). 코어 캐릭터 Id 로 유닛과 연결한다(코어는 그림을 모른다).
    /// 캐릭터마다 한 묶음으로 로비에서부터 받는다(ContentAddress.CharacterInfo). 몸체, 무기, 이펙트를 여기서 가리키면 로비에서 함께 받게 되므로 CharacterBattleVisual 에 둔다.
    /// 얼굴은 일러스트 안의 정사각형 영역(중심 + 한 변 길이)으로 지정하며, 배경이 함께 보여도 된다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Character Visual", fileName = "CharacterVisual")]
    public class CharacterVisual : ScriptableObject
    {
        [SerializeField, CoreId(CoreIdKind.Character)] private string characterId;

        [Tooltip("캐릭터 선택 화면에서 역할 아래 보일 키워드. 예: 근접 · 분신 · 위치 교환")]
        [SerializeField] private string keywords;

        [SerializeField] private Sprite illustration;

        [Tooltip("얼굴 중심. 일러스트 기준 0~1, 왼쪽 아래가 (0, 0).")]
        [SerializeField] private Vector2 faceCenter = new Vector2(0.5f, 0.75f);

        [Tooltip("얼굴 정사각형 한 변 길이. 일러스트 가로 길이 대비 0~1.")]
        [SerializeField, Range(0.05f, 1f)] private float faceSize = 0.4f;

        [Tooltip("이 캐릭터의 스킬(추가 스킬 포함)마다 하나.")]
        [SerializeField] private List<SkillVisual> skills = new List<SkillVisual>();

        [NonSerialized] private Sprite _faceSprite;

        public string CharacterId => characterId;

        public string Keywords => keywords;
        public Sprite Illustration => illustration;
        public IReadOnlyList<SkillVisual> Skills => skills;

        /// <summary>얼굴 중심(일러스트 기준 0~1, 왼쪽 아래가 (0, 0)). 일러스트를 잘라 보일 때 얼굴 높이를 맞추는 데 쓴다.</summary>
        public Vector2 FaceCenter => faceCenter;

        /// <summary>
        /// 얼굴 정사각형(텍스처 픽셀 좌표). 일러스트 밖으로 나가지 않게 안쪽으로 밀어 넣는다.
        /// </summary>
        public Rect GetFaceRect()
        {
            Rect area = illustration.rect;
            float size = Mathf.Min(faceSize * area.width, area.width, area.height);

            float x = area.x + faceCenter.x * area.width - size * 0.5f;
            float y = area.y + faceCenter.y * area.height - size * 0.5f;
            x = Mathf.Clamp(x, area.x, area.xMax - size);
            y = Mathf.Clamp(y, area.y, area.yMax - size);

            return new Rect(x, y, size, size);
        }

        /// <summary>얼굴 영역만 잘라 만든 스프라이트(가로세로 1 유닛). 일러스트가 없으면 null.</summary>
        public Sprite GetFaceSprite()
        {
            if (illustration == null)
                return null;

            if (_faceSprite == null)
            {
                Rect rect = GetFaceRect();
                _faceSprite = Sprite.Create(illustration.texture, rect, new Vector2(0.5f, 0.5f), rect.width);
                _faceSprite.name = $"{name} Face";
            }

            return _faceSprite;
        }

        private void OnValidate()
        {
            // 얼굴 영역이 바뀌면 다음 조회 때 다시 만든다.
            _faceSprite = null;
        }
    }
}
