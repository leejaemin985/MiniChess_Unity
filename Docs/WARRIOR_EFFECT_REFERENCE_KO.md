# 전사 이펙트 레퍼런스 분석

분석일: 2026-11-15.

대상은 `../MiniChess_EffectTest/Assets`의 다음 두 팩이다.

- `KriptoFX/Realistic Effects Pack v4/Effects/Prefabs`: 완성형 Effects 31개와 EffectParts의 하위 프리팹 27개.
- `OrdosFX/Magic Slashes FX/Prefabs/EffectPrefabs`: 프리팹 23개.

프리팹 계층, GUID로 연결된 머티리얼·텍스처·셰이더, 셰이더의 실제 블렌딩과 샘플링 코드를 확인했다. 이 문서의 적합도는 구조에 근거한 제작 후보 판단이다. EffectTest에서 실제 재생 화면·탑다운 가독성·WebGL 성능은 검증하지 않았다. 원본 및 클라이언트의 게임 에셋은 수정하거나 가져오지 않았다.

## 판단

충분한 참고 소스가 있다. **Ordos의 검은 참격을 기본 형태로 삼고, KriptoFX의 무색 굴절과 연기·충격파를 짧게 더하는 구성**이 컨셉과 맞는다.

색 없는 표현을 모두 굴절 하나로 만들면 배경의 복잡도에 따라 존재감이 달라진다. 따라서 무채색 노이즈로 칼날의 덩어리감을 만들고, 검정이 힘의 중심을 잡고, 남색은 얇은 보조선으로 쓰는 방향이 적합하다. 실제 배경 굴절은 그 주변의 공기 압축과 바람에 사용한다.

## Ordos 후보

아래 경로의 기준은 `OrdosFX/Magic Slashes FX/Prefabs/EffectPrefabs/`이다. 파티클 수는 프리팹에 직렬화된 ParticleSystem 컴포넌트 수이며 실행 비용 측정치가 아니다.

| 우선순위 | 프리팹 | 확인한 구조 | 적합한 용도 | 커스터마이즈 방향 |
|---|---|---|---|---|
| 1 | `Eff7_Slash.prefab` | `BlackRing`, `ColorRing`, 파티클 2개, Point light 1개 | 가장 단순한 기본 참격 원형 | 검은 칼날을 유지하고 초록 계열 ColorRing을 저채도 남색으로 변경. 불필요한 조명 제거 |
| 1 | `Eff1_Left.prefab`, `Eff1_Right.prefab` | 검정/색상 Ring, 검정/색상 입자, Quads, 각 파티클 5개 | 좌우 방향이 다른 기본 공격 | 붉은 Ring·입자를 남색/무채색으로 변경. Quads와 과한 불꽃 입자는 줄이기 |
| 1 | `Eff6.prefab` | `BlackRing`, `BlackHits`, `ColorRing`, `ColorHits`, `Lines`, `Target`, 파티클 6개 | 강타의 참격+타격 묶음 | 검은 칼날과 피격 모양을 중심으로 사용하고 청록·파랑을 남색으로 낮추기 |
| 2 | `Eff10_Slash.prefab` | `Wave1/2`, `Wave1Color/2Color`, 파티클 4개 | 강타 또는 돌진 도착의 겹참격 | 두 Wave 레이어의 간격·크기·시간차를 조절하고 초록 계열을 남색으로 변경 |
| 2 | `Eff10_Jump.prefab`, `Eff11_Jump.prefab` | Dust, Trail, 검정 입자와 색상 입자. 각각 파티클 7/9개 | 돌진 출발·도착의 흙먼지와 속도선 | Jump 전체 연출을 쓰기보다 Dust/Trail/BlackParticles만 추출 |
| 3 | `Eff8.prefab` | 검정/색상 Ring 여러 개와 Wave, 파티클 10개 | 더 큰 스킬 연출의 형태 참고 | 기본 공격에는 레이어가 많다. 일부 Ring/Wave만 선택 |

### 참격 머티리얼과 셰이더

- `Materials/Eff7_Slash.mat`, `Eff1_Left.mat`, `Eff1_Right.mat`, `Eff6_Slash.mat`, `Eff10_Wave.mat`은 `Shaders/SlashShader.shader`를 사용한다.
- 대응하는 `*Color.mat` 또는 `*1.mat`은 색상 레이어다. 예: `Eff6_SlashColor.mat`, `Eff10_WaveColor.mat`.
- 셰이더 이름은 `Slash/BlendDistortionCutout`이다.
- 실제 렌더링은 `Blend SrcAlpha OneMinusSrcAlpha`, `Cull Off`, `ZWrite Off`이다. Additive 전용이 아니어서 검정과 남색을 표현할 수 있다. 머티리얼에 남은 `_SrcBlend`, `_DstBlend`, `_ZWrite` 저장값보다 셰이더에 고정된 렌더 상태를 기준으로 봐야 한다.
- `_MainTex`는 `BlackScratches.png`/`WhiteScratches.png` 계열, `_DistTex`와 `_CutoutTex`는 `Noise.png`다. `Eff6_3.mat`은 `Slash1.png`를 사용한다.
- `_DistStrength.xy`는 UV 왜곡량, `.zw`는 시간에 따른 노이즈 이동 속도다. 실제로 `_Time.x * _DistStrength.zw`를 사용한다.
- `USE_ALPHA_CUTOUT`에서는 파티클의 정점 알파를 소멸 마스크에 사용한다. 단순 전체 페이드와 다르게 노이즈로 잘려 나가는 모양을 만들 수 있다.
- 정점 UV의 `.zw`도 오프셋에 사용하므로 프리팹의 메시 UV·렌더러·파티클 설정을 함께 보존해야 한다. 텍스처와 머티리얼만 평면에 붙이는 것으로 원래 모양이 재현되지는 않는다.
- 이 셰이더의 Distortion은 **칼날 텍스처의 UV 왜곡**이다. 배경 화면을 샘플링하거나 굴절시키지 않는다.
- `SlashParticles.shader` (`Slash/Blended`)도 알파 블렌딩이며 `_AlphaPow`, `_AlphaMul`로 입자 농도를 조절한다. `BlackSparks`의 검정 입자 레이어에 적합하다.

## KriptoFX 후보

아래 경로의 기준은 `KriptoFX/Realistic Effects Pack v4/Effects/Prefabs/`이다.

| 우선순위 | 프리팹 | 추출 후보 | 적합한 용도 | 제외/수정할 요소 |
|---|---|---|---|---|
| 1 | `Effects/Effect21.prefab` | `Trail`, `TrailDistortion`, `Distortion`, `Fog` | 돌진 중 공기 흐름·굴절 잔상 | 원본 투사체 이동/충돌 제어는 게임 이동 연출로 대체 |
| 1 | `EffectParts/CollisionEffects/Effect21_Collision.prefab` | `Wind`, `DistortExplosion`, `HeatDistortion`, Explosion 계열 | 강타·돌진 도착의 짧은 압력파 | 원본 CamShake·조명·Audio·Decal 등은 필요한 것만 선택 |
| 1 | `Effects/Effect19.prefab` | `WaveBlack`, `WaveFog`, `WaveDistortion`, `DistortExplosion` | 강타의 검은 노이즈 충격파 | 큰 바위·붉은 발광·다중 PostEffect를 그대로 가져오지 않기 |
| 2 | `Effects/Effect20.prefab` | `DistortExplosion`, Rocks, Hit | 압축된 타격감과 파편 | 지면 파손·데칼·파편은 해당 타격의 필요성에 따라 최소화 |
| 2 | `Effects/Effect22.prefab` | `Wind`, `DistortExplosionWave`, `DistortExplosion` | 무색 바람/압력파 형태 참고 | 얼음 메시·Frozen 계열·대량 파편을 포함한 전체 프리팹은 제외 |
| 3 | `Effects/Effect11.prefab` | `Tornado`, `Distortion`, `Cloud` | 회전하는 바람의 노이즈·메시 변형 참고 | 불꽃·회오리 전체는 근접 기본 공격보다 규모가 크다 |

### 핵심 머티리얼

- 돌진 잔상: `Materials/Effect21/TrailDistortion.mat`, `DistortionShot.mat`, `Trail.mat`, `Fog1.mat`.
- 강타 충격파: `Materials/Effect19/WaveBlack.mat`, `Wave 4.mat`, `Distort 1.mat`.
- 짧은 충격 굴절: `Materials/Effect20/Distort.mat`.
- `Effect21/TrailDistortion.mat`은 `Distortion4.png`, `Trail4.png`, `Distortion3.png`를 참조한다.
- `Effect19/WaveBlack.mat`은 `Fog4.png`와 검정 Tint를 사용한다. 이름과 오래된 `BlendMul` 키워드만 보고 곱셈 블렌딩이라고 단정할 수 없다. 현재 저장값은 `_SrcMode=5`, `_DstMode=10`이고 현재 Particle 셰이더는 이 두 프로퍼티로 블렌딩한다.

### 실제 배경 굴절

`RFX4_UberDistortion.shader` (`KriptoFX/RFX4/Distortion`)는 `_CameraOpaqueTexture`를 실제로 샘플링한다.

- `_Distortion`: 화면 픽셀 크기를 기준으로 한 노멀 기반 굴절 강도.
- `_MainColor`, `_TintColor`, `_TintDistortion`: 굴절 표면의 색상 관련 제어.
- `_UseFresnel`, `_FresnelColor`, `_FresnelDistort`: 가장자리 색과 추가 굴절.
- 노멀/높이 텍스처와 Cutout/Flipbook 설정으로 흐름과 소멸을 구성한다.

무색 공기 표현에서는 발광/유색 Fresnel을 줄이고 중립적인 색으로 맞추는 방향이 적합하다. 현재 클라이언트 URP는 Opaque Texture가 켜져 있으므로 필요한 입력을 제공할 기반이 있다. 다만 투명 오브젝트 전체가 이 텍스처에 포함되는 것은 아니므로 토큰·투명 이펙트와 겹치는 장면은 실제 화면에서 확인해야 한다.

실제 배경을 굴절시키려면 배경 영상이 보여야 하므로 이것만으로 완전히 불투명한 덩어리를 만들지는 않는다. 요청한 불투명한 노이즈의 무게감은 별도의 무채색/검정 알파 레이어로 만들고 굴절을 보조하는 편이 자연스럽다.

`RFX4_UberParticleShader.shader`는 노이즈 UV 왜곡, Cutout, Fresnel, 블렌딩 모드를 제공한다. 검정 레이어에는 Alpha Blend를 사용하고, 남색은 과도한 HDR·Bloom으로 흰색/전기색처럼 보이지 않게 조절해야 한다.

## 전사의 공격/스킬에 대입

현재 코어의 전사는 `WARRIOR`이며 스킬은 단일 대상 고피해 `WARRIOR_SMASH`와 직선 이동 후 전방 타격 `WARRIOR_DASH`다.

| 동작 | 먼저 만들 구성 | 후보 조합 |
|---|---|---|
| 기본 공격 | 검은 한 겹 참격 + 남색 얇은 보조선 + 짧은 무채색 타격 | `Eff7_Slash` 또는 `Eff1_Left/Right` |
| 강타 | 두꺼운 검은 참격 + 압축 굴절 + 짧게 번지는 검은 노이즈 | `Eff6` 또는 `Eff10_Slash` + `Effect19/WaveBlack` + 충격 굴절 |
| 돌진 출발 | 작은 먼지와 몸을 감싸는 무색 압력 | `Eff10_Jump`의 Dust/Trail 일부 |
| 돌진 이동 | 이동 방향으로 길게 당기는 무색 굴절과 짧은 남색 흔적 | `Effect21/TrailDistortion` + Fog 일부 |
| 돌진 도착 | 짧고 날카로운 검정 참격 + 작은 압력파 | `Eff7_Slash` 또는 `Eff6`의 Hit + `Effect21_Collision` 일부 |

이는 제작 제안이며 아직 프리팹을 조합하거나 게임에 연결하지 않았다. 타일 게임의 단일 대상 타격이 광역 공격처럼 보이지 않도록 강타 충격파의 반경과 남는 시간을 제한하는 것이 좋다.

기존 클라이언트에는 `SkillEffectCatalog.asset`의 `WARRIOR_SMASH.hitEffect`에 `Art/Effects/WarriorSmash/FX_WarriorSmash.prefab`, `WARRIOR_DASH.pathEffect`에 `Art/Effects/WarriorDash/FX_WarriorDashPath.prefab`, `WARRIOR_DASH.travelEffect`에 `Art/Effects/WarriorHit/FX_WarriorDashHit.prefab`이 연결되어 있다. 기본 공격은 `AttackEffectsView`에서 공격자의 풀을 통해 타격 이펙트를 재생한다. 제작 후에는 이 기존 타입과 수명 관리에 맞춰 연결할 수 있다.

## 제작 시 확인할 항목

1. 먼저 `Eff7_Slash`, `Eff6`, `Effect21`, `Effect19` 네 후보만 EffectTest에서 비교 재생한다.
2. 검정·남색·무채색 레이어를 분리한다. 색 변경은 머티리얼뿐 아니라 ParticleSystem의 Start Color, Color over Lifetime 및 조명에도 적용한다.
3. 원본 전용 비행·충돌·중력·카메라 흔들기·후처리·데모 제어는 필요한 것만 선택한다. 게임 판정은 기존 코어 이벤트를 따른다.
4. 파티클 메시와 UV, 머티리얼의 노이즈/마스크 텍스처, 관련 애니메이션을 함께 확인한다.
5. 오래된 직렬화와 키워드가 섞여 있다. 일부 머티리얼은 URP/Lit로 변환되어 원래 셰이더용 프로퍼티도 남아 있다. 저장값에 프로퍼티가 존재한다고 현재 셰이더에서 실제 사용하는 것은 아니다.
6. CG/UnityCG 기반 셰이더와 깊이 텍스처, Soft Particles는 대상 URP/WebGL에서 실제 컴파일·렌더링을 검증한다. 코드 형태만으로 호환/비호환을 단정하지 않는다.
7. 탑다운 시점, 캐릭터와 한 칸의 상대 크기, 공격 방향, 재사용 시 초기화, 투명 오버드로를 점검한 뒤 필요한 의존성만 클라이언트로 옮긴다.
