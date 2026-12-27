# RuinsMap 판석 키트 원본

RuinsMap 바닥 판석(SM_RuinsSlab_01~15)과 돌 텍스처(T_RuinsStone_*)를 만드는 Blender 파일과 스크립트입니다. Unity 빌드에는 들어가지 않습니다.

| 파일 | 내용 |
|---|---|
| `RuinsMap_SlabKit.blend` | RS_Kit 씬. 판석 15종(Kit 컬렉션)과 7×7 미리보기 판(Board 컬렉션) |
| `RuinsMap_ObstacleTrials.blend` | 시험 삼아 만든 장애물(RS_Kit 의 W1~W4, N1~N6). Meshy 요청 때 모양 참고용 |
| `kitlib.py` | 판석 생성 함수(모양, 깨진 자리, 정점 색, 틈 그늘, UV, 노멀) |
| `kit.py` | 키트 15종과 미리보기 판을 다시 만든다 |
| `gen_tex.py` | 반복 돌 텍스처 3장을 `Assets/Art/Maps/RuinsMap/Floor/Textures` 에 쓴다. 윗면은 매끈하게 두고 은은한 얼룩만 넣는다(레퍼런스 TILE DETAIL). 금은 텍스처에 그리지 않고 판석 메시를 실제로 파거나 쪼갠다. 밝은 모서리는 텍스처가 아니라 재질의 `_EdgeColor` × 정점 색 R 이다. 돌 색은 `BASE`, 재질의 `_Tiling` 은 0.7 기준 |
| `export_fbx.py` | 판석 15종을 `Assets/Art/Maps/RuinsMap/Floor/Meshes` 에 FBX 로 내보낸다 |
| `layout.py` | 미리보기 판의 칸별 판석 번호를 출력한다(RuinsMap 씬 배치에 쓴 표) |
| `render_slabs.py` | 미리보기 렌더. 출력 폴더 `out` 을 먼저 만든다 |
| `meshy_part.py` | 삼각형 수가 이미 맞는 Meshy 원본에서 메시와 1024 텍스처 3장을 뽑는다: `blender -b --factory-startup --python meshy_part.py -- Edge_Low` |
| `bl.js` | Blender MCP 애드온 소켓(127.0.0.1:9876)으로 스크립트를 보낸다: `node bl.js kit.py` |

## 폴더

Unity 에셋은 `Assets/Art/Maps/RuinsMap` 아래에 부위별로 두고, 부위 안에서 `Meshes`, `Materials`, `Textures`, `Prefabs` 로 나눈다.

| 폴더 | 내용 |
|---|---|
| `Floor` | 판석, 줄눈 바닥 |
| `CaptureZone` | 점령지 |
| `Edge` | 가장자리 계단식 턱 |
| `Structure` | 큰 석조물: 크리스탈 제단, 깃발 탑, 크리스탈 기둥, 문양 기둥, 계단, 외곽 벽, 석상, 기둥, 아치, 성물함, 옛 돌담, 바위 돌담, 무너진 돌담 |
| `Prop` | 크리스탈과 그 빛, 깃발, 깃대 |
| `Obstacle` | 판 위 장애물: 무너진 벽, 덩굴 벽, 덮개돌 벽, 계단 벽, 옛 돌벽과 잔해 |
| `Backdrop` | 섬 주변 배경: 다리, 계단, 첨탑, 구름다리 |
| `Foliage` | 턱과 석조물에 얹는 넝쿨 |
| `Island` | 떠 있는 섬, 풀 |

- 이름: `SM_`(메시), `M_`(재질), `T_`(텍스처), `P_`(프리팹) + 폴더 이름 + 세부 이름. 예: `SM_CaptureZone_Base`, `P_Structure_Pillar`.
- Meshy 원본은 Unity 밖 `ArtSource/RuinsMap/Meshy/{부위}_{이름}/` 에 `{부위}_{이름}.fbx`, `.png`, `_normal.png` 로 둔다. 용량이 커서 git 에 넣지 않으므로 받은 PC 에만 있다.
- 셰이더, 하늘과 구름, 공용 돌 텍스처(`T_Stone_*`), 여러 부위가 쓰는 `M_GlowGround_Strong` 은 `Assets/Art/Environment` 에 둔다.
- 씬 하이어라키의 오브젝트는 옛 이름(`P_StonePillar` 등)을 그대로 쓴다.

## 다시 만들기

1. Blender 에서 `RuinsMap_SlabKit.blend` 를 열고 MCP 애드온 서버를 켠다.
2. `node bl.js kit.py` → `node bl.js export_fbx.py`. 텍스처를 바꿨으면 `node bl.js gen_tex.py`(열린 Blender 없이 `blender -b --python gen_tex.py` 로도 된다).
3. Unity 가 FBX/텍스처를 다시 가져온다. 파일 이름이 같으면 씬 연결은 그대로다. 배치(어느 칸에 몇 번)를 바꿨으면 `layout.py` 출력대로 RuinsMap 의 `Cell (x, y)/Slab` 메시를 다시 넣는다.

## 정점 색 (StoneSurface 셰이더가 읽는 값)

- R 모서리 닳음, G 깨진 면(깨진 자리 면은 0.9), B 아래쪽 때와 틈 그늘, A 조각 밝기.
- FBX 는 `colors_type='LINEAR'` 로 내보내 값이 그대로 들어간다(Unity 에서 확인함).
- 축: Blender (x, y) → Unity (−x, −z). Y 축 180° 회전과 같아서 거울상이 아니다.

## 금(메시)

- 01~06 통판, 07~10 끝까지 쪼개진 판석(`star_split`), 11~15 가장자리에서 들어와 안에서 끝나는 금(`edge_crack` → `cut_cracks`). `kit.py` 의 `SLABS` 에서 위치, 길이, 갈래, 방향을 정한다.
- 금은 두 번 판다: 얕은 V(밝은 턱, 정점 색 R = 1)와 좁고 깊은 홈(어두운 속, B = 1, A = 0).
- 깎는 연산이 실패하면 조각만 남을 수 있어 부피를 검사하고 금을 다시 그린다.
- 배치는 49칸 중 쪼개진 것 6, 부분 금 11. 점령 칸과 벽 칸에는 넣지 않는다.
- Blender 창 없이 `blender -b` 로도 `kit.py`, `export_fbx.py` 가 돈다. `RUINS_FBX_OUT` 으로 출력 폴더를 바꿀 수 있다.

## 줄눈 바닥

- 레퍼런스의 판석은 흙이 아니라 같은 계열의 돌 바닥 위에 얇게 얹혀 있다. 이끼는 네 판석이 만나는 자리 위주로 조금만 낀다.
- 텍스처: `gen_joint_tex.py` → `T_RuinsJoint_Albedo`(1024px = 4m = 4칸, uv = 월드 xz / 4). 재질 `M_RuinsFloorBed`(URP Lit).
- 메시: `Assets/Art/Maps/RuinsMap/Floor/Meshes/SM_RuinsMap_FloorBed.asset`(Unity 에디터에서 한 번 만든 것). 높이 -0.017 ~ -0.005 로 판석 윗면(약 +0.02)보다 3cm 쯤 낮다. 판석 y 가 0.013 보다 낮으면 앞쪽이 잠긴다. 판 바깥으로 14cm 나와 섬과의 틈을 막고, 판석 밑은 -0.13 평면 하나. 정점은 월드 좌표라 `Board/Floor Bed` 는 위치 0, 크기 1 이다.
- 섬 외벽 밑: `SM_RuinsMap_WallBed.asset`(같은 재질, uv = 월드 xz / 4, Unity 에디터에서 만든 것). 석대가 없는 앞면, 오른쪽 앞, 왼쪽 홈에 붙인 외벽(`Outer/Cliffs/Island Walls`)과 가장자리 턱 사이의 틈을 막는다. 높이 -0.035(왼쪽 홈 -0.05)이고, 외벽 윗면(메시 높이의 0.845)은 -0.01 에 맞췄다. 바닥은 외벽 가운데 줄까지만 깔아 외벽 윗면을 덮지 않는다.
- 판석 간격: 씬의 `Cell (x, y)/Slab` 가로세로 크기를 1.012 배로 두어 틈을 약 3.5cm 에서 2.3cm 로 좁혔다(FBX 는 그대로).
- 판석 윗모서리: `kitlib.py` 의 `SLAB_EDGE`(3cm). 넓게 둥글리면 그늘진 곡면까지 틈으로 보인다(6cm 일 때 화면의 틈이 칸의 5%, 3cm 에서 4%, 레퍼런스 3.5%). 위에서 본 귀퉁이 반지름은 `SLAB_BEVEL`(6cm).

## 점령지

- `capture_zone.py`: `Meshy/CaptureZone_Base`, `Meshy/CaptureZone_Star` 원본 두 개(돌 베이스, 별 크리스탈)에서 `SM_CaptureZone_Base/Star.fbx` 와 `T_CaptureZone_*` 를 뽑는다. 베이스 지름 0.96m, 별은 눕혀서 0.51m.
- 재질: `M_CaptureZone_Base`(URP Lit), `M_CaptureZone_Star`(`MiniChess/CaptureCrystal`: 텍스처의 밝은 모서리 선만 HDR 로 빛남). 바닥 빛은 `M_GlowGround_Strong` 을 같이 쓴다.
- 씬: `Board/Capture Zone`(3, 0.05, 3). `Cell (3, 3)` 의 자식으로 넣지 않는다. `CellView` 가 칸 자식의 `_BaseColor` 를 점령 칸 색(금색)으로 덮어쓴다.
- 동서남북 마름모: `Capture Zone/Gems` 아래 4개(지금은 꺼 둠). 메시는 토큰 보석(`SM_TokenGem`)을 눕혀 같이 쓰고, 재질은 `M_CaptureZone_Gem`(`MiniChess/Crystal`). 별보다 약하게 빛난다.
- 가운데 떠 있는 크리스탈: `Capture Zone/Float Crystal`(부모 크기를 상쇄해 자식은 실제 m 단위). `SM_CaptureZone_FloatCrystal` 은 `SM_Prop_CrystalShard` 를 세워 높이 0.32m 로 구운 메시(씬에서 0.19m 로 줄여 씀)(UV1 = 회전 중심), 재질 `M_CaptureZone_FloatCrystal`(`MiniChess/Crystal` 의 `_FLOATING` 켬). 빛줄기는 세로 판 2장에 `M_CaptureZone_Beam`(`MiniChess/GlowHalo`).
- 주변 조각 12개: `Float Crystal/Shards`. `SM_CaptureZone_Shards` 한 메시(삼각형 1,116)에 조각가 피격 파편(`SculptorShards`), 결정(`SM_CaptureZone_FloatCrystal`), 토큰 보석(`SM_TokenGem`)을 섞어 구웠다. 위치와 크기는 레퍼런스 POINT ZONE 에서 잰 값(크기는 0.8배)이고, UV1 에 조각 중심과 위상이 들어 있어 따로 움직인다. 재질 `M_CaptureZone_Shards`.
- 빛 번짐: `Float Crystal/Motes`. `SM_CaptureZone_GlowMotes`(판 44장: 바닥 빛, 공중 빛, 크리스탈과 조각의 빛 번짐, 알갱이) + `M_CaptureZone_GlowMotes`(`MiniChess/GlowMotes`). 바닥이 밝아 더하기만 하면 하얗게 뜨므로 뒤 색을 덜어 낸 뒤 더한다(`_Absorb`). `_BobHeight/_BobSpeed` 는 `M_CaptureZone_Shards` 와 같아야 조각과 같이 움직인다. 예전 `Halo` 는 꺼 둠.
- 라이트: `Float Crystal/Light`(실시간 포인트, 그림자 없음, 세기 1, 범위 1.8m).

## 가장자리 턱

- `meshy_part.py` 로 뽑은 2m 조각 3종. 삼각형 약 2,000개, 원점은 바닥 가운데, 계단 쪽이 +Z.

| 이름 | 모양 | 크기(폭 × 높이 × 깊이, m) |
|---|---|---|
| `SM_Edge_Low` | 낮은 두 단 | 1.91 × 0.32 × 0.67 |
| `SM_Edge_Post` | 두 단, 한쪽 끝에 낮은 기둥 | 1.91 × 0.48 × 0.57 |
| `SM_Edge_Pillar` | 세 단, 한쪽 끝에 무너진 기둥 | 1.90 × 0.66 × 0.74 |

- 재질 `M_Edge_*`(`MiniChess/PropSurface`)는 `M_Structure_LowWall` 의 값을 복사해 시작했다. FBX 에 연결해 두어 씬에 끌어다 놓으면 바로 입혀진다.
- 이 모델들은 잎이 노란 편이라 셰이더의 `_LeafGreen` 을 0.58 로 낮춰 잎으로 잡는다(기본값 0.95 = 옛 소품). 새 턱 조각의 재질은 `M_Edge_Low` 를 복사해 시작한다.
- `RuinsMap_Redesign` 의 `RuinsMap/Edge` 에 8개를 두었다. 레퍼런스의 타일 대비 크기에 맞춰 길이 1.3배, 두께 1.3~1.5배, 높이 1.3~1.65배로 키웠고, 기둥이 반대쪽에 와야 하는 곳은 X 스케일을 음수로 뒤집었다.

## 새 석조물

`meshy_part.py` 로 뽑았고 재질은 `M_Edge_Low` 를 복사했다. 원점은 바닥 가운데.

| 이름 | 모양 | 크기(폭 × 높이 × 깊이, m) | 삼각형 |
|---|---|---|---|
| `SM_Structure_CrystalAltar` | 크리스탈 받침 2개와 문양 석재 블록 | 1.89 × 1.17 × 0.90 | 2,964 |
| `SM_Structure_BannerTower` | 아치 문양이 있는 깃발 탑 | 1.86 × 1.90 × 1.44 | 1,970 |
| `SM_Structure_CrystalPillar` | 앞에 파란 천이 걸리고 위에 크리스탈을 꽂는 구멍이 있는 기둥 | 1.16 × 1.90 × 0.85 | 3,000 |
| `SM_Structure_RunePillar` | 파란 문양 판이 박힌 덩굴 돌기둥 | 1.79 × 1.90 × 1.27 | 3,000 |
| `SM_Structure_Stairs` | 양옆에 난간 벽이 있고 뒤가 막힌 5단 계단(내려가는 쪽이 +Z) | 1.36 × 1.25 × 1.90 | 2,000 |
| `SM_Structure_OuterWall` | 기둥 3개 사이를 돌벽으로 잇고 아래에 바위가 달린 섬 옆면 벽(앞뒤 모두 모양 있음) | 1.90 × 0.91 × 0.31 | 1,998 |
| `SM_Structure_LeftBastionFloor` | 왼쪽 석대 세 곳의 평평한 바닥(유니티에서 만든 메시, 바닥 판석 재질을 씀. 씬의 석대 자리에 맞춰 구워 석대를 옮기면 다시 만든다) | 석대 자리 그대로 | 78 |
| `SM_Structure_BoulderWall` | 큰 바위를 ㄱ자 돌담이 감싼 모서리(재질은 `M_Structure_OuterWall` 복사. 원본 돌이 보랏빛이지만 재질의 채도 낮춤으로 맞는다) | 1.90 × 1.81 × 1.20 | 2,000 |
| `SM_Structure_CollapsedWall` | 블록 벽이 한쪽(-Z 가 높음)에서 계단처럼 무너져 내린 돌담(재질은 `M_Structure_OuterWall` 복사) | 1.10 × 1.59 × 1.90 | 2,000 |
| `SM_Obstacle_BrokenWall` | 한쪽이 높게 남은 무너진 돌벽 | 1.90 × 1.27 × 0.92 | 3,000 |
| `SM_Obstacle_IvyWall` | 높은 기둥과 낮은 기둥 사이를 이은 덩굴 돌벽 | 1.90 × 1.42 × 0.90 | 2,964 |
| `SM_Obstacle_CappedWall` | 덮개돌 두 개가 얹힌 두꺼운 돌벽 | 1.90 × 1.09 × 0.96 | 2,940 |
| `SM_Obstacle_SteppedWall` | 한쪽으로 계단처럼 낮아지는 돌벽 | 1.90 × 1.07 × 0.82 | 3,000 |

## 넝쿨

`meshy_part.py` 로 뽑았고 재질은 `M_Obstacle_IvyWall` 을 복사해 양면(`_Cull` 0), 이끼 없음(`_Moss` 0)으로 바꿨다. 잎이 누런 편이라 거의 전부를 맵 잎 색으로 다시 칠한다(`_LeafDetect` 0.3, `_LeafGreen` 0.5, `_LeafRecolor` 0.95). 텍스처는 가져오기 설정에서 512 로 줄인다. 원점은 바닥 가운데.

| 이름 | 모양 | 크기(폭 × 높이 × 깊이, m) | 삼각형 |
|---|---|---|---|
| `SM_Foliage_IvyCreeper` | 바닥에 넓게 퍼지는 넝쿨 | 1.83 × 0.46 × 0.65 | 990 |
| `SM_Foliage_IvyClimber` | 덤불에서 줄기가 위로 타고 오르는 넝쿨 | 1.75 × 1.27 × 0.98 | 996 |
| `SM_Foliage_IvyHanging` | 아래로 늘어지는 넝쿨 | 0.97 × 1.72 × 0.35 | 970 |
| `SM_Foliage_IvyGarland` | 가늘고 긴 줄 모양 넝쿨 | 1.88 × 0.41 × 0.23 | 954 |
