using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 화학자 기본 공격 약병 투척(FX_ChemistThrow). 손을 떠난 보라 약병이 앞뒤로 뒤집히며 포물선으로 날아가고, 뒤로 보라 독 연기와 불티를 흘린다.
    /// 도착하면 약병은 사라지고(hideOnArrive) 맞은 자리에서 보라 불꽃(impact)이 터진다.
    /// 손에 든 약병은 무기의 숨김 구간(CharacterWeapon.hideWindows, 손을 놓는 프레임부터)이 감춘다. 손을 놓는 시점은 공격 클립의 Hit 이벤트와 맞춘다.
    /// </summary>
    public sealed class PotionThrowEffect : ProjectileEffect
    {
        [Tooltip("날아가는 동안 뒤집히며 도는 부분(약병). 투사체 아래에 둔다.")]
        [SerializeField] private Transform spinner;
        [Tooltip("도는 속도(도/초). 투사체 옆축(날아가는 방향의 오른쪽) 기준으로 앞뒤로 뒤집힌다.")]
        [SerializeField] private float spinSpeed = 900f;

        protected override void OnLaunched()
        {
            if (spinner != null)
                spinner.localRotation = Quaternion.identity;
        }

        protected override void Update()
        {
            if (spinner != null && IsFlying)
                spinner.Rotate(Projectile.right, spinSpeed * Time.deltaTime, Space.World);

            base.Update();
        }
    }
}
