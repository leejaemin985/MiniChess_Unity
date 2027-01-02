# MiniChess Client

미니체스의 Unity 클라이언트(`MiniChess.Client` 어셈블리)다. 화면, 입력, 연출, 네트워크를 맡는다.
경기 규칙은 Core(`Assets/Scripts/Core`, 서브모듈)가 판정하고, 클라이언트는 그 결과를 그리기만 한다. Unity 2022.3, URP.

이 문서는 코드를 처음 읽는 사람(AI 포함)이 어디를 보면 되는지 빠르게 찾게 하는 지도다.
세부 동작은 각 타입의 요약 주석이 기준이다. 문서와 코드가 다르면 코드가 맞고, 이 문서를 고친다.

## 1. 구성

| 경로 | 내용 |
|---|---|
| `Assets/Scripts/Client/` | 런타임 코드(`MiniChess.Client.asmdef`). 이 문서의 대부분 |
| `Assets/Scripts/Client/Logic/` | Unity 를 모르는 클라이언트 로직(`MiniChess.Client.Logic.asmdef`, Unity 참조 금지): 경기 진행(진행 창구, 명령, 조작 팀, 대기방 상태), 온라인 연결과 서버 주소, 계정 로그인(아이디/비밀번호, 게스트), 전투 선택과 배치(클릭 판단과 하이라이트), 화면 문구(실패, 팀, 대기방, 점령), 연출이 읽는 이벤트 해석(스킬 이벤트 묶기, 이동 경로), 표시 데이터가 쓰는 코어 Id 목록. `MiniChess.Client` 가 참조하고, `Tests/` 에서 Unity 없이 테스트한다 |
| `Assets/Scripts/Client/Editor/` | 에디터 메뉴와 도구(`MiniChess.Client.Editor.asmdef`): 캐릭터와 상태 표시 데이터 만들기, 몸체 프리팹, 맵 메시와 텍스처 굽기, 따로 받는 자원의 묶음과 빌드, WebGL 빌드 |
| `Assets/Scripts/Bot/` | 로컬 대전 봇(`MiniChess.Bot`). Core 만 참조하고, `Players/BotDriver` 가 부른다 |
| `Tests/` | .NET 테스트. `MiniChess.Client.Logic`, `MiniChess.Bot` 이 Logic 폴더와 봇 소스를 Unity 와 같은 조건(netstandard2.1, C# 9)으로 컴파일하고, `*.Tests` 가 테스트한다 |
| `.github/workflows/ci.yml` | main 에 push 하면 클라이언트 로직과 봇을 빌드(경고도 실패)하고 테스트한다. 표시 데이터(카탈로그, 캐릭터와 상태 표시 에셋)가 가리키는 코어 Id 와 3장의 폴더·참조 규칙(`ClientStructureTests`)도 확인한다. Unity 가 필요한 나머지 클라이언트 코드의 컴파일은 확인하지 못한다(개인용 Unity 라이선스는 CI 에서 활성화가 불안정하다). 그것은 push 전 hook 이 이 PC 에서 확인한다 |
| `.githooks/pre-push` | push 전 확인: 클라이언트 컴파일(Unity 가 만든 csproj, 에디터 어셈블리 포함)과 CI 와 같은 로직·봇 빌드·테스트. 저장소를 받은 뒤 한 번 `git config core.hooksPath .githooks` 로 켠다 |
| `Assets/Scenes/Login.unity` | 시작 씬(빌드 씬 목록의 맨 앞). 로그인 화면과 `LoginEntry` 만 있고, 로그인하면 경기 씬으로 바꾼다 |
| `Assets/Scenes/Battle.unity` | 경기 씬. `GameSession` 하나가 나머지를 만든다. 에디터에서 이 씬으로 바로 플레이하면 로그인을 건너뛰고 마지막 닉네임의 게스트 계정으로 들어간다 |
| `Assets/Scenes/RuinsMap.unity` | 맵 씬(판, 섬, 석조물, 하늘, 조명). 빌드 씬 목록에 넣지 않고 따로 받는 자원(4장 경기 자원 받기)으로 둔다. `MapLoader` 가 additive 로 불러온다(어느 씬인지는 `Battle` 씬의 `GameSession` 이 정한다). `Scenes/Test/` 는 시험용 |
| `Assets/Resources/` | 표시 데이터(캐릭터 공용 모양과 아이콘, 상태, 스펠), `GameOptions`, UI 프리팹, 한글 폰트. 표시 데이터는 `GameContent` 만 불러온다(3장 9번) |
| `Assets/Art/` | 모델, 애니메이션(`Animations/AC_Unit` 과 캐릭터별 오버라이드), 이펙트(`Effects/{이름}/`), 환경, UI(`UI/Brand` 게임 문양과 워드마크, `UI/Icons`, `UI/Frames` 흰색 9-slice 프레임 그림(늘어날 구간은 Sprite Editor 의 Border, 색은 Image Color, 그림 2픽셀 = UI 1, 더 둥글게 쓰려면 Pixels Per Unit Multiplier 를 낮춘다. `RoundedFrame` 과 함께 붙이지 않는다. 지금은 스펠 선택 창과 스펠 칸이 쓴다), `UI/Popup` 확인 창 장식 그림(창 색과 테두리는 `UI/Frames` 를 쓰고, 흰 그림의 색은 Image Color), `UI/Result` 결과 화면의 글자 그림과 버튼 빛, `UI/Placement` 배치 화면의 얼굴 고리와 배지(색이 들어 있음), 알약 모양 칸, 옅어지는 선, 아래 배경(시안에서 자름), `UI/Login` 로그인 화면 프리팹, `UI/Lobby` 로비의 맵 그림(시안에서 자른 임시)과 그라데이션, `UI/Reference` 디자인 시안). 로비 프리팹은 HUD 가 불러오므로 `Resources/UI` 에 있다 |

확인:
- 컴파일: 저장소 루트에서 `dotnet build MiniChess.Client.csproj`(Unity 를 열지 않아도 된다). 이 csproj 는 Unity 가 만든 것이라 소스 목록이 고정돼 있다. .cs 파일을 추가, 삭제, 이름 변경했으면 Unity Editor 에서 새로고침하고 콘솔 에러를 확인한다(unity-mcp, 연결은 `.claude/unity-mcp-setup.md`).
- 테스트: `dotnet test Tests/MiniChess.Client.Logic.Tests`(클라이언트 로직), `dotnet test Tests/MiniChess.Bot.Tests`(봇).
- push 하면 `.githooks/pre-push` 가 위 둘을 돌린다. csproj 의 소스 목록이 지금 파일과 다르면(Unity 가 아직 다시 만들지 않았으면) 새로고침하라고 알리고 멈춘다. 급하면 `git push --no-verify`.

## 2. 깨면 안 되는 규칙

1. **경기 상태는 Core 가 정한다.** 화면은 `GameSession.Game`(시점 경기)의 `State` 와 `Get*` 조회로 그리기만 한다. 상태를 바꾸는 길은 `GameSession.Try*` → 명령 메시지(Protocol) 하나뿐이다. 사거리, 비용, 가능 여부를 클라이언트에서 다시 계산하지 않는다. 필요한 조회가 없으면 Core 의 `GameController` 에 더한다.
2. **화면의 경기는 조회 전용이다.** 온라인과 로컬(사람 vs 봇)은 스냅샷을 복원한 경기(`GameController.Restore`)라 명령을 실행하면 예외가 난다. 상태가 바뀔 때마다 새 객체가 되므로 유닛은 객체가 아니라 Id 로 붙잡고, 같은 경기인지는 `GameSession.MatchId` 로 본다.
3. **결과는 연출을 거쳐 반영한다.** `BattlePresenter` 가 이벤트를 먼저 연출하고, 타격 시점에 화면을 새 시점 경기로 바꾼다(`GameSession.ApplyView`). 연출 중(`IsPresenting`)과 서버 결과나 재접속을 기다리는 중(`IsAwaitingServer`)에는 입력을 받지 않는다(`IsBusy`). 연출은 이벤트만 보고 그린다(HP 차이 등으로 추측하지 않는다).
4. **숨긴 정보는 화면에 없다.** 상대의 덫과 포격 조준 칸은 시점 경기에 들어 있지 않다. 화면이 이를 알 수 없다는 전제로 만든다.
5. **이펙트는 풀에서 꺼내고 돌려준다.** `EffectPool` 에서 꺼내고 `EffectBase.Release` 로 돌려준다. `Instantiate`/`Destroy` 로 직접 만들지 않는다. 풀은 시전자(`EffectCaster`) 단위이고 새 경기 때 비운다. `EffectBase` 파생이 `Update` 나 `OnDisable` 을 쓰면 base 를 호출한다.
6. **Unity 없이 테스트할 로직은 `Logic/` 에 둔다.** `Logic/` 은 UnityEngine 을 참조할 수 없다. 시간, 로그, 서버 연결처럼 Unity 가 필요한 것은 바깥에서 받는다(시계 함수, `IClientLog`, `IServerConnection`). 연결 흐름, 명령 만들기, 클릭 판단, 규칙 결과 해석, 화면 문구 만들기, 이벤트 해석(어떤 이벤트를 묶고 어떤 종류로 볼지)처럼 화면과 무관한 판단을 MonoBehaviour 에 넣지 않는다(MonoBehaviour 는 입력과 그리기를 잇기만 한다). 옮긴 판단에는 `Tests/MiniChess.Client.Logic.Tests` 에 테스트를 둔다.

## 3. 폴더와 코드 규칙 (`Assets/Scripts/Client/`)

### 규칙
1. **폴더 하나는 책임 하나다.** 아래 표의 폴더가 영역이고, 네임스페이스는 영역을 따른다(`MiniChess.Client.{영역}`, `Logic/X` 는 `X`, `Visuals/Effects` 는 `Visuals.Effects`). 영역 안의 분류용 하위 폴더(`Data/`, `Kinds/`, `Characters/{캐릭터}/` 등)는 네임스페이스를 늘리지 않는다. 표에 없는 영역 폴더를 만들면 이 장과 `ClientStructureTests` 의 표를 같이 고친다.
2. **참조 방향.**
   - 앱 쪽(`Bootstrap`, `UI`, `Interaction`, `Players`, `Network`, `Channels`)은 서로 참조할 수 있고, 경기에는 `GameSession` 으로 접근한다.
   - 화면 쪽은 `Presentation` → `Board`, `Units` → `Visuals`(`Visuals.Effects` 포함) → `Common` 방향으로만 참조한다. `Board` 와 `Units` 는 서로 모르고, 화면 쪽은 앱 쪽을 모른다. 양쪽이 같이 쓰는 그리기 도구는 `Common/` 에 둔다.
   - `Logic/` 은 Core, Protocol, 봇(`MiniChess.Bot`)만 참조한다(asmdef 가 막는다).
   - 1, 2 는 `Tests/MiniChess.Client.Logic.Tests` 의 `ClientStructureTests` 가 확인한다(6번 크기도).
3. **판단과 문구는 `Logic/`** 에 두고 테스트한다(2장 6번).
4. **공용 코드는 캐릭터를 모른다.** `Characters/` 아래 타입은 같은 캐릭터 폴더와 그 캐릭터의 프리팹에서만 쓴다. 공용 코드(연출, 유닛, 보드, 공용 이펙트 종류)가 캐릭터 전용 동작을 불러야 하면 공용 종류 클래스의 가상 멤버나 인터페이스로 연다(예: `WarpEffect.BeginWalk`, `LineEffect.ArriveTime`/`SetTargetFacing`, `IWorldSpacePart`). `ClientStructureTests` 가 확인한다.
5. **캐릭터 전용 코드는 `Characters/{캐릭터}/`** 에 둔다(`Visuals/Characters/` 는 부품, `Visuals/Effects/Characters/` 는 이펙트). 폴더 이름은 `Assets/Art/Characters/{캐릭터}` 와 같다.
6. **크기.** 파일이 400줄을 넘으면 기능별 partial 파일(`타입.기능.cs`, 예: `UnitBody.Blink.cs`, `BattlePresenter.Events.cs`)이나 별도 클래스로 나눈다. 본 파일의 요약 주석이 부분 파일을 안내하므로, 한 기능을 고칠 때는 그 부분 파일만 읽으면 된다. 메서드는 60줄을 넘지 않게 단계별로 나눈다. MonoBehaviour 의 직렬화 필드는 인스펙터 순서가 바뀌지 않게 본 파일에 둔다. `ClientStructureTests` 가 런타임 코드(`Editor/` 밖)를 확인한다. 에디터 도구는 한 번 돌려 에셋을 만드는 생성 코드(메시, 텍스처 굽기)가 많아 이 기준에서 뺀다.
7. **이름 끝말.** `View`(상태를 그리는 MonoBehaviour, 판단 없음), `Controller`(입력을 받아 Logic 에 넘기는 연결), `Catalog`(표시 데이터 목록), `Effect`(풀링 이펙트), `Text`(화면 문구 만들기, Logic), `Menu`/`Builder`/`Baker`(에디터 도구).
8. **공용 수식은 `Common/` 의 도우미를 쓴다.** 이징(`Ease`), 렌더러 기본 색 적용(`RendererColor`), 곡선(`Spline`), 팀 고리(`TeamRing`) 같은 것을 파일마다 다시 쓰지 않는다. UI 색은 `HudPalette`.
9. **기본 앱은 가볍게 두고, 게임 내용 자원은 `GameContent` 만 불러온다.**
   - 기본 앱(`Resources`, 빌드 씬)에는 늘 필요한 것만 둔다: 상태와 스펠의 아이콘과 설명, UI 프리팹, 글꼴, 판 표시 재질(`Art/Common/Board`), `GameOptions`. 늘 들어 있는 기본 자원은 쓰는 곳이 바로 불러온다.
   - 캐릭터마다 있는 것은 모두 캐릭터별 묶음으로 따로 받는다(Addressables). 정보(`CharacterVisual`: 소개, 일러스트, 얼굴, 스킬 설명과 그림)는 로비에서부터, 나머지는 경기 때 받는다.
   - 경기에서만 쓰는 것도 따로 받는다: 맵 씬, 전투 공용 자원(`BattleCommonAssets`: 칸 효과, 상태 이펙트, 실드 막, 토큰, 스폰 빛), 캐릭터별 전투 자원(`CharacterBattleVisual`: 몸체, 무기, 기본 공격과 스킬 이펙트). 에셋은 `Art/Battle`, `Art/CharacterVisuals/Battle` 에 있다.
   - 기본 앱의 에셋이 따로 받는 에셋을 가리키지 않는다. 한 곳이라도 가리키면 그 자원이 통째로 기본 앱에도 들어간다. `ClientStructureTests` 가 확인한다.
   - Addressables 는 `Common/ContentLoader`(불러오기)와 `Common/ContentCatalog`(어느 자원 목록을 쓸지)에서만 부르고, 주소는 `ContentAddress` 로 만든다. 무엇을 언제 받고 풀지는 `GameContent`(자원)와 `MapLoader`(맵)가 정한다. 늘 코루틴으로 받는다(웹은 기다려서 바로 얻을 수 없다).
   - UI 는 로비 자원을 `GameSession.Content` 로 읽고, 전투 자원은 `BattleScreen` 이 뷰마다 필요한 것만 넘긴다. 뷰는 넘겨받은 것만 쓴다.
   - 앱에 넣을지 서버에서 받을지는 빌드가 정하고(`ContentBuildProcessor`), 배포한 뒤에는 서버가 알린 자원이 다르면 새로 받는다(4장 자원 맞추기). 불러오는 쪽은 어디서 온 것인지 구분하지 않는다.
10. **서버 주소와 네트워크 값은 `Logic/Network/NetworkSettings` 한 곳에 둔다.** 기본 서버(호스트, 포트, 스킴)와 클라이언트가 정하는 시간(연결, HTTP, 명령 결과, 재접속)은 여기서만 정하고, 쓰는 곳은 이 값을 읽는다. 인스펙터나 파일마다 주소와 시간을 따로 두지 않는다. 서버와 같아야 하는 값(경로, Ping 간격, 연결 감시 시간)은 Core 의 `ProtocolInfo` 에 있다.

### 폴더 지도

| 폴더 | 책임 | 먼저 볼 타입 |
|---|---|---|
| `Bootstrap/`, `Logic/Bootstrap/` | 앱과 경기의 진입점. 로그인 씬에서 로그인 화면을 잇고 아이디/비밀번호로 로그인하면 로그인한 것과 닉네임을 넘긴 뒤(`LoginProfile`) 경기 씬을 불러오며(`LoginEntry`), 경기 진행과 조작을 잇고(`GameSession`: 인스펙터 설정, 경기 화면을 열고 결과를 반영하는 때, 선택·배치·HUD·봇, 앱 생명주기), 경기 화면의 뷰를 만들어 잇고(`BattleScreen`: 맵, 판·유닛·이펙트 뷰, 연출, 카메라, 판 입력), 게임 내용 자원을 불러 넘기고(`GameContent`: 로비, 전투), 경기 자원을 받을 때까지 경기 시작과 연출을 미루고(`GameSession.Content`. 필요한 캐릭터와 기다릴 단계는 Logic 의 `MatchCharacters`), 경기 방식(로컬, 온라인)을 시작하고 명령을 보낸다. 진행 창구 고르기, 명령 만들기(봇 행동 포함), 보이는 경기와 경기 번호, 조작 팀과 화면을 볼 팀, 배치 순서, 대기방 상태는 Logic(`MatchSession`) | `GameSession`, `BattleScreen`, `GameContent`, `MatchSession` |
| `Logic/Channels/` | 경기를 진행하는 쪽의 공통 창구. 로컬은 실제 경기(`Authority`)를 바로 실행한다 | `IMatchChannel`, `LocalMatchHost` |
| `Logic/Network/`, `Network/` | 네트워크 설정(기본 서버 주소, 시간 값), 서버 연결, 대기방, 재접속, 상태 차이 적용, 서버 주소와 닉네임 검사, 계정 로그인(아이디/비밀번호 가입과 로그인, 다른 씬으로 넘기기, 게스트 계정 만들기, 게스트 키로 로그인, 닉네임 맞추기, 접속 토큰)과 아이디/비밀번호 입력 검사(`LoginInput`)는 Logic. Unity 쪽은 HTTP 요청(UnityWebRequest), 게스트 키 저장(PlayerPrefs, 서버마다), 방 목록, 받은 콘텐츠 저장(PlayerPrefs). 켜진 캐릭터와 스펠을 서버에서 받아 두는 것(`ContentClient`)과 경기의 수치를 해시로 찾거나 받는 것(`BalanceClient`)은 Logic | `NetworkSettings`, `OnlineMatchClient`, `AccountClient`, `ContentClient`, `BalanceClient`, `IServerConnection`, `ServerConnection`, `ServerAddress`, `UnityHttpTransport`, `RoomListClient` |
| `Interaction/`, `Logic/Interaction/` | 입력: 칸 선택, 후보 고르기와 확정, 배치(놓기, 탭이나 끌기로 옮기기, 맞바꾸기)와 배치 미리보기(확정 전에는 모델 대신 얼굴 토큰 `PlacementToken`), 카메라 조작. 전투 선택과 배치(편성, 스펠, 확정 전 배치)의 판단과 칠할 칸은 Logic(`BattleSelection`, `PlacementDraft`, 경기 쪽은 `ISelectionHost`, `IPlacementHost`), Unity 쪽은 입력 연결과 그리기(`SelectionController`, `PlacementController`) | `BattleSelection`, `PlacementDraft`, `SelectionController`, `PlacementController`, `BoardInput`, `BoardCameraInput` |
| `Players/` | 봇 팀 조작 | `BotDriver` |
| `UI/`, `Logic/UI/` | `Hud/`(전투 중 HUD, 유닛 정보 패널, 상단 바, 전투 메뉴와 기권 확인 창, 결과 화면), `Setup/`(캐릭터 선택과 스펠 선택 창, 편성 남은 시간, 대진 화면, 배치 패널, 경기 자원을 받는 로딩 화면), `Lobby/`(로그인 화면과 진행 중인 경기 알림, 로비: 방 목록·대기방·개발용 설정, 로컬 설정), `Widgets/`(UI 부품, 팔레트). 화면 문구(실패, 팀 이름, 로비, 점령, 결과), 방 목록 거르기, 대진 화면을 보일 때(`VersusReveal`)는 Logic | `HudView`, `UnitInfoPanel`, `LobbyScreenView`, `LoginScreenView`, `FailReasonText`, `LobbyText` |
| `Presentation/`, `Logic/Presentation/` | 이벤트 연출과 타격 시점 반영, 한 번 재생하는 연출(스킬·상태 이펙트, 기본 공격 이펙트, 피해 숫자, 전투 시작 스폰). 이벤트 해석(스킬 사용별 묶기, 유닛별 이동 경로, 덫과 호위 이벤트 찾기)은 Logic | `BattlePresenter`, `SkillEffectsView`, `StatusEffectsView`, `AttackEffectsView`, `DamageNumbersView`, `UnitSpawnView`, `SkillCastGroup`, `MovePath` |
| `Board/`, `Logic/Board/` | 맵 씬 불러오기, 칸 표시와 하이라이트(종류 `CellHighlight` 는 Logic), 경기 상태를 따라 그리는 칸 효과 이펙트, 토큰 | `MapLoader`, `MapSceneSettings`, `BoardView`, `FieldEffectsView`, `TokensView` |
| `Units/`, `Logic/Units/` | 유닛 표시와 이동 연출(방식 `UnitMoveStyle` 은 Logic). 유닛 하나는 `UnitView` 가 바깥 창구이고 같은 오브젝트의 세 부분을 묶는다: 몸체(`UnitBody`: 모델, 동작, 재질 연출), 붙는 표시(`UnitOverhead`: 팀 고리, 얼굴 배지, HP 바, 상태 배지, 실드 막, 행동 아이콘), 움직임(`UnitMotion`: 칸 이동, 대시, 관문, 몸 돌리기) | `UnitsView`, `UnitView`, `UnitBody`, `UnitOverhead`, `UnitMotion` |
| `Visuals/` | `Data/`(캐릭터, 상태, 스킬 설명, 스펠의 표시 데이터와 카탈로그, 따로 받는 캐릭터 전투 자원), `Animation/`(동작 종류, 클립 이벤트), `Rig/`(무기, 손, 무기 궤적, 설치 자세, 머리카락·옷자락 흔들림 뼈), `Characters/{캐릭터}/`(캐릭터 전용 부품), `Props/`(맵 소품 동작) | `CharacterVisualCatalog`, `CharacterVisual`, `CharacterBattleVisual`, `StatusVisualCatalog`, `SkillDescriptionCatalog`, `SpellVisualCatalog` |
| `Visuals/Effects/` | `Pooling/`(이펙트 기반과 풀, 시전자), `Catalogs/`(스킬, 칸 효과, 상태의 이펙트 카탈로그), `Kinds/`(공용 종류: 타격, 시전, 장판, 투사체, 선, 밀기, 워프 등), `Characters/{캐릭터}/`(캐릭터 전용 이펙트) | `EffectBase`, `EffectPool`, `EffectPoolSystem`, `EffectCaster`, `SkillEffectCatalog`, `FieldEffectCatalog` |
| `Common/`, `Logic/Common/` | 따로 받는 자원의 주소와 불러오기, 쓸 자원 목록 정하기, 좌표 변환, 카메라 리그, 표시 옵션, 한글 폰트, 성능 기록, 로그(Logic 의 `IClientLog` 와 Unity 구현 `UnityClientLog`), 코어 Id 목록(Logic 의 `CoreIds`), 화면 쪽과 앱 쪽이 같이 쓰는 그리기 도구(`UiFactory`, `RoundedSprite`, `BlurredScene`, `UnitHpBar`, `TeamRing`), 공용 수식(`Ease`, `Spline`, `RendererColor`) | `ContentLoader`, `ContentCatalog`, `ContentAddress`, `BoardCoordinates`, `BoardCameraRig`, `GameOptions`, `FrameLogger`, `IClientLog`, `CoreIds` |
| `Editor/` | 메뉴 도구(`MiniChess/...`): `Characters/`(표시 데이터, 몸체 프리팹), `ModelImport/`(모델 가져오기 후처리), `Data/`(Id 드롭다운, 상태 표시 데이터), `Board/`(토큰 메시), `Build/`(WebGL), `Content/`(따로 받는 자원의 묶음과 빌드), `Environment/`(맵 메시와 텍스처) | `CharacterVisualMenu`, `CharacterBodyPrefabMenu`, `StatusVisualMenu`, `ContentGroupsMenu`, `ContentBuildProcessor`, `WebGLBuildMenu` |

## 4. 처리 흐름

### 시작
앱은 로그인 씬(`Login`)에서 시작한다. `LoginEntry` 가 로그인 화면(`LoginScreenView`)을 잇는다. 화면은 서버를 모르고, 입력이 규칙(`LoginInput`)에 맞으면 `LogInRequested`, `SignUpRequested` 만 알린다. `LoginEntry` 가 기본 서버(`NetworkSettings.ServerUrl`)에 아이디/비밀번호로 로그인하거나 가입하고(`AccountClient`, 답을 기다리는 동안 화면을 막고 실패하면 안내를 띄운다), 로그인한 것(`AccountSession`)과 닉네임을 `LoginProfile` 에 넘긴 뒤 경기 씬(`Battle`)을 불러와 로그인 씬과 바꾼다. 회원가입(아이디, 비밀번호, 비밀번호 확인)은 로고는 그대로 두고 입력 묶음만 바뀐다. 로그인은 기기에 기억하지 않는다(앱을 켤 때마다 로그인한다).
"서버 없이 연습하기"를 누르면 로그인하지 않고 경기 씬으로 가서(`LoginProfile.Practice`) 로비 없이 바로 봇과 로컬 경기를 시작한다(`GameSession.PreparePractice`). 서버에 아무것도 묻지 않아 게임 서버가 없는 웹 페이지에서도 된다. 결과 화면에서 나가면 로비 대신 로그인 씬으로 돌아간다.
로그인했는데 이 계정의 경기가 진행 중이면(다른 곳에서 하던 경기, 앱을 껐다 켬. 서버가 `AccountClient.RejoinTimeLeft` 로 남은 시간을 알린다) 로그인 화면 위에 진행 중인 경기 알림(`MatchInProgressPopupView`, 로그인 화면 프리팹 안)을 띄운다. 확인을 누르면 `LoginProfile.RejoinMatch` 를 켜고 경기 씬을 불러오며, 경기 씬은 시작하자마자 로비를 거치지 않고 그 경기에 다시 들어간다(`GameSession.RejoinIfAsked` → `MatchMode.Rejoin`). 닫기나 X 는 앱을 끈다(에디터는 플레이를 멈추고, 웹은 탭을 닫을 수 없어 로그인 화면으로 돌아간다).
경기 씬에서는 `GameSession` 이 `Awake` 에서 로비 자원을 불러오고(`GameContent.Load`) 경기 화면(`BattleScreen`, 그 아래 판·유닛·이펙트 뷰와 연출, 카메라)과 조작(선택, 배치, HUD, 봇)을 만들어(인스펙터 참조가 비어 있으면 자식으로 만든다) `Start` 에서 서로 잇는다. `Start` 는 켜진 캐릭터의 정보를 뒤에서 받기 시작한다(`PrepareLobby`). 맵과 전투 자원은 이때 받지 않는다.
그 위를 로비(`LobbyScreenView`)가 덮는다. 방 목록에서 방 만들기, 빠른 입장, 방 입장을 고르면 온라인(`StartOnline`)으로, 위쪽 톱니의 개발용 설정(서버 주소, 로컬 플레이)에서 로컬 플레이를 고르면 로컬(`StartLocal`)로 경기를 만든다. 아이디로 로그인했으면 서버는 로그인한 서버(`GameSession.LoginServerUrl`)이고 설정의 서버 주소는 보이기만 한다. 게스트(에디터에서 경기 씬을 바로 실행)면 설정의 서버 주소를 쓰고, 비워 두면 기본 서버(`NetworkSettings.ServerUrl`)를 쓴다. 로비의 뒤로 가기는 방에서 나가거나(대기방) 로그아웃하고 로그인 씬으로 돌아간다(방 목록). 경기가 정해지면 `BeginGame` 이 경기 자원을 받고, `OpenMatch` 가 맵 씬의 칸이 코어 보드와 맞는지 본 뒤(`MapSceneSettings.Validate`) 경기 화면을 연다(`BattleScreen.Open`: 뷰를 지으며 전투 자원을 넘긴다).

### 경기 자원 받기
`GameSession.Content` 가 경기 상태를 보고 없는 것만 받는다.
1. 경기가 정해지면 맵과 전투 공용 자원, 로비에서 덜 받은 캐릭터 정보를 받는다(편성 중이면 고를 수 있는 캐릭터 전부, 진행 중인 경기에 다시 들어가면 그 경기의 캐릭터만). 다 받을 때까지 로딩 화면(`LoadingView`)이 덮고, 받은 뒤 캐릭터 선택 화면을 연다.
2. 두 팀의 편성이 공개되면(`Setup`) 그 경기에 나온 캐릭터의 전투 자원을 뒤에서 받는다. 대진 화면과 배치는 얼굴만 쓰므로 그동안 진행된다.
3. `Battle` 이 시작됐는데 덜 받았으면 그 갱신부터 순서대로 미뤄 두고(`IsPreparing`) 로딩 화면을 보인다. 다 받으면 미룬 것부터 이어서 연출한다. 온라인이면 서버의 제한 시간은 그동안에도 흐른다.
4. 받지 못하면 몇 번 다시 해 보고, 그래도 안 되면 로딩 화면이 다시 시도와 로비로 이동을 보인다.
5. 맵과 직전 경기의 캐릭터는 로비로 나가도 남겨 두고(다시 하기), 다음 경기를 열 때 그 경기에 없는 캐릭터를 푼다.

빌드할 때 `ContentBuildProcessor` 가 묶음을 새로 만든다. 웹이 아닌 빌드(Steam)는 모두 앱에 넣는다. 웹은 `NetworkSettings.ContentUrl` 이 비어 있으면 페이지와 같은 곳(`StreamingAssets`)에 두고, 주소가 있으면 앱에서 빼 그 주소에서 받는다(아래 게시와 같은 폴더가 나온다). 둘 다 첫 화면 데이터에는 들지 않고 필요할 때 받는다.
휴대폰 브라우저의 메모리를 줄이려고 웹에서만 맵의 노멀과 거칠기 텍스처(`Assets/Art/Maps` 의 `_Normal`, `_Roughness`)를 절반 크기로 쓴다. 묶음을 맞출 때 `MapTextureWebSize` 가 텍스처의 WebGL 설정을 맞추므로 손으로 고치지 않는다. 휴대폰의 화면 해상도는 페이지 템플릿(`Assets/WebGLTemplates/MiniChessPWA/index.html`)이 2배까지로 제한한다.
에디터에서는 묶음 없이 에셋을 바로 읽는다. 실제 묶음으로 확인하려면 메뉴 `MiniChess/Content/Build Content (Active Platform)` 을 돌리고 Addressables Groups 창의 Play Mode Script 를 Use Existing Build 로 바꾼다.

### 자원 맞추기
앱을 다시 배포하지 않고 그림, 모델, 맵을 바꾼다. 지금 쓸 자원은 게임 서버가 플랫폼과 자원 호환 번호마다 자원 목록 파일의 주소와 해시로 알린다(`ContentRelease.Assets`). `ContentCatalog` 가 맞추고, 때는 `GameSession.Content` 가 정한다.
1. 로비에서 콘텐츠를 받을 때마다 해시를 비교한다. 다르면 목록을 받아 해시를 확인하고 기기에 저장한다(`Prepare`). 묶음은 파일 이름의 해시로 비교해 앱에도 기기에도 없는 것만 받는다. 웹이 아니면 이때 모두 받고, 웹은 쓸 때 받는다.
2. 준비가 끝났고 로비에서 쉬고 있으면(대기방, 경기가 아니면) 경기 씬을 다시 연다. 씬이 시작할 때 목록을 바꾼다(`Open`). 대기방이나 경기 중이면 로비로 돌아왔을 때 한다.
3. 준비한 목록은 기억해 다음에 켤 때 처음부터 쓴다. 서버에 닿지 못해도 같다. 앱이 새로 설치됐으면 앱에 든 것부터 쓰고 서버에 다시 확인한다.
- 서버에 맞는 항목이 없으면 앱에 든 자원을 쓴다. 받지 못하거나 해시가 다르면 로그를 남기고 지금 것을 계속 쓴다.
- 자원은 이미 배포한 앱의 코드로 읽는다. 앱이 읽을 수 없게 바꿨으면 `ContentCatalog.Compatibility` 를 올리고 앱을 배포한다. 옛 앱은 자기 번호의 항목만 본다.
- 에디터에서 묶음 없이 에셋을 바로 읽을 때는 맞추지 않는다.

게시: 메뉴 `MiniChess/Content/Publish Content (Active Platform)` 이 `ServerData/{플랫폼}` 을 만든다. 지금 자원 서버는 S3 버킷(`NetworkSettings.ContentUrl`)이고, 올리는 키는 서버 저장소의 `.env`(`AWS_*`)에만 둔다.
1. `assets.json` 을 뺀 전부를 폴더 모양 그대로 자원 서버에 올린다. 이전 파일은 지우지 않는다(아직 쓰는 앱이 있고, 되돌릴 때도 쓴다). 웹은 자원 서버가 CORS 를 열고, 묶음과 `catalog_*.json` 에 `Cache-Control: public, max-age=31536000, immutable` 을 붙여야 한다(웹은 Unity 가 묶음을 저장하지 않아, 없으면 방문할 때마다 다시 받는다. 이름에 해시가 있어 오래 저장해도 된다).
2. `assets.json` 의 내용을 게임 서버의 게시 파일 `Assets` 에 넣는다(서버 README "켜진 콘텐츠"). `NetworkSettings.ContentUrl` 이 비어 있으면 `CatalogUrl` 앞에 자원 서버 주소를 붙인다.
3. 플랫폼마다 따로 한다(`Windows`, `WebGL`). 앱을 새로 배포할 때도 같은 자원으로 게시한다. 하지 않으면 새 앱이 서버가 알린 옛 자원으로 돌아간다.

### 켜진 콘텐츠
어떤 캐릭터와 스펠이 켜져 있는지는 서버가 정한다(Core 의 `ContentRelease`). 꺼진 것은 코어 경기에 등록되지 않아 화면에도 나오지 않으므로, 화면은 켜졌는지 따로 묻지 않고 경기의 목록(`State.Characters`, `Game.GetSpells()`)을 그대로 보인다.
- 로비: `ContentClient` 가 방 목록을 받을 때마다 같은 서버에서 새로 받아 기기에 간직한다(써야 할 자원도 여기에 있다). 로비에서 미리 받을 캐릭터 정보와 로컬 경기(`LocalMatchSettings.Content`)가 이것을 쓴다. 서버에 닿지 못하면 마지막으로 받은 것을, 받은 적이 없으면 빌드에 든 전부를 쓴다.
- 온라인 경기: 서버가 경기 시작(`MatchStartedMessage.Content`)에 실어 보낸 것을 그 경기 끝까지 쓴다. 로비에서 받은 것과 달라도 된다.

### 경기의 수치
체력, 피해량, 사거리, AP 같은 수치도 서버가 정한다(Core 의 `GameBalance`). 서버는 해시(`ContentRelease.BalanceHash`)만 알리고, `BalanceClient` 가 가진 것(빌드의 프리셋, 기기에 간직한 것, 앞서 받은 것)에서 찾아 없을 때만 받는다.
- 로비: 콘텐츠를 받을 때 함께 맞춘다. 수치를 받지 못하면 콘텐츠도 바꾸지 않고 지금 것을 쓴다.
- 온라인 경기: 경기 시작이 알린 수치가 없으면(로비에 있는 사이 바뀜) 받은 뒤에 시작하고, 받지 못하면 받을 때까지 다시 한다. 다른 수치로 시작하지 않는다.
- 로컬 경기: 로비에서 받은 수치를 쓴다. 에디터에서는 늘 프리셋이라, 프리셋을 고치면 바로 시험할 수 있다.
- 설명 문구의 자리표시자(`BalanceText`)는 지금 경기의 수치로 채운다. 범위 모양(3×3, 십자 등)과 "다음 턴" 처럼 글로 적은 것은 따라 바뀌지 않으므로, 서버에서 그 수치를 바꿀 때는 문구도 고쳐 자원으로 게시한다. 화면에 수치를 보일 때는 프리셋을 직접 읽지 않고 경기(`State`, `GetSkills`)나 `BalanceText` 를 쓴다.

### 편성과 배치
경기가 만들어지면 코어의 단계(`GamePhase`)를 따라 화면이 바뀐다. 두 단계의 확정 전 입력은 `PlacementDraft` 가 맡고, 확정한 편성은 경기 상태에서 읽는다.
1. `Lineup`: 캐릭터 선택 화면(`CharacterSelectView`)에서 캐릭터와 스펠을 골라 확정한다(`TrySelectLineup`). 카드를 누르면 정보만 보이고, 추가 버튼으로 편성에 넣는다. 빼기는 같은 버튼이나 편성 칸의 X 로 한다. 로컬 경기에서만 뒤로 가기로 로비에 나갈 수 있다. 상대가 아직이면 고른 것을 잠그고 기다린다. 한 화면 교대는 선공 팀부터 차례로 고르고, 봇은 사람을 기다리지 않고 고른다. 상대 편성은 두 팀이 모두 확정할 때까지 코어가 숨긴다.
2. `Setup` 시작: 대진 화면(`VersusView`)이 두 팀의 편성과 스펠을 경기마다 한 번 보인다. 버튼을 누르거나 시간이 지나면 닫힌다. 배치 제한 시간은 그동안에도 흐른다.
3. `Setup`: 배치 패널(`PlacementPanelView`)과 보드로 자리를 정하고(놓은 캐릭터는 고른 뒤 다른 칸을 누르거나 끌어서 옮기고, 다른 캐릭터의 칸이면 맞바꾼다. 놓은 캐릭터에서 시작한 한 손가락 끌기는 카메라를 돌리지 않는다), 상단 바(`TopBarView`)의 배치 완료 버튼으로 확정한다(`TryPlaceUnits`). 확정하면 얼굴 토큰을 바로 지우고, 유닛은 전투가 시작될 때까지 보이지 않는다. 두 팀이 모두 확정하면 `Battle` 이 시작된다.
4. `Battle` 시작: 유닛이 두 팀 동시에, 팀마다 배치한 순서대로 한 명씩(`SpawnOrder`) 빛줄기와 함께 나타난다(`UnitSpawnView`, 모습과 시간은 `Art/Battle/Effects/FX_SpawnLight`). 다 나타날 때까지 행동 연출처럼 입력과 다음 갱신을 막는다(`BattlePresenter.Hold`). 이미 전투 중인 경기를 열면(재접속, 자동 배치) 하지 않는다.

### 명령 하나
1. `BattleSelection`(입력은 `SelectionController` 가 넘기고, 칠할 칸도 그것이 보드에 그린다): 클릭 → 후보 → 확정 → `GameSession.TryMove` / `TryAttack` / `TryUseSkill` / `TryCastSpell` 등. 팀 스펠은 유닛 선택과 무관한 지정 모드다(`BattleSelection.Spell`, `PendingSpell`)
2. `MatchSession.Submit`(요청 팀과 턴 번호를 채운다) → `IMatchChannel.Submit`. 로컬은 `LocalMatchHost` 가 `CommandExecutor` 로 바로 실행하고, 온라인은 `OnlineMatchClient` 가 서버로 보낸다.
3. 반영되면 `Updated(시점 경기, 보이는 이벤트)` → `GameSession.OnMatchUpdated` → `BattleScreen.Present` → `BattlePresenter.Present`
4. 기본 공격과 타격 이벤트가 있는 스킬은 모션을 먼저 시작하고, 타격 시점까지 나머지 연출과 반영을 미룬다. 그동안 온 갱신은 차례를 기다린다.
5. `ApplyView` → `BattleScreen.Sync`(뷰 `Rebind`, `Sync`) → `StateChanged` → 선택, 배치, HUD, 봇이 다시 그린다.

`StateChanged` 는 보이는 경기가 바뀔 때(새 경기, 결과 반영, 경기 화면 닫기)만 울린다. 연결과 대기방, 서버 결과 대기, 연출 시작 같은 진행 상태는 `StatusChanged` 로 따로 알리고, 버튼과 접속 화면(HUD, 유닛 정보 패널, 로비, 상단 바)만 받는다. 선택은 행동을 보낼 때 후보를 지우고, 경기 상태가 바뀔 때만 다시 맞춘다(안내나 재접속으로 고르던 스킬 대상이 지워지지 않는다).

거부되면 `Rejected` → `FailReasonText` → 토스트(`GameSession.ActionFailed`). 행동하기 전에 이유를 보일 때는 Core 조회(`GetBasicAttackFailReason`, `GetAttackObstacleFailReason`, `GetSkillFailReason`, `SkillInfo.Usable`, `SpellInfo.Usable`, `MovePreview.FailReason`)를 쓴다.

### 로컬 경기
`LocalMatchHost` 가 실제 경기(`Authority`)를 갖는다. 사람 한 팀 vs 봇이면 사람 팀 시점 스냅샷과 걸러진 이벤트를 넘겨 온라인과 같은 숨김 규칙을 쓴다. 한 화면 교대와 봇끼리는 실제 경기를 그대로 넘긴다.
봇(`BotDriver`)은 `Authority` 를 보고 판단하고(별도 스레드, WebGL 은 메인 스레드), 사람과 같은 경로로 요청한다. 봇이 판단하는 동안 사람이 기권하면 그 판단은 버린다. 명령 처리 중 Core 예외가 나면 서버처럼 경기를 무효 처리한다.
테스트 모드(AP 무료, 행동 제한 무시, 장판 수 한도 무시)는 로컬 설정 창에서 켜고 사람 팀에만 걸린다.

### 온라인
`OnlineMatchClient` 가 연결과 메시지를 맡는다(받은 메시지는 메인 스레드 `Tick` 에서 처리한다). 기본 서버와 시간 값은 `NetworkSettings`(3장 10번)이고, 실행 중에는 로비 설정의 서버 주소(게스트)나 웹 페이지 주소의 `?server=` 로 다른 서버에 붙는다. 기본 서버는 배포 서버(wss)다. 개발 PC 의 서버는 TLS 가 없어 `ws://` 로 시작하는 전체 주소로 적고, `localhost` 대신 `127.0.0.1` 을 쓴다(서버는 IPv4 로만 받는데 Windows 는 `localhost` 를 IPv6 로 먼저 시도해 연결마다 약 2초 늦다).
로비 방 목록(빠른 입장, 방 만들기, 방 입장) → 로그인 → 대기방 → 두 사람이 준비 → 인게임 연결 → 받은 스냅샷으로 경기 복원. 서버에 방 제목, 방장 닉네임, 잠금, 맵 선택, 채팅이 아직 없어 로비는 방 Id 를 제목으로 쓰고 모든 방이 같은 맵이다.
- 로그인(`AccountClient`, 로비에서 방에 들어갈 때 `MatchSession.ConnectLobby`):
  - 아이디/비밀번호: 로그인 씬에서 로그인한 것을 경기 씬의 `AccountClient` 가 이어받고(`Resume`), 그 서버의 받은 토큰만 쓴다. 비밀번호는 간직하지 않으므로 토큰이 만료되거나 서버가 거절하면(`NeedsLogin`) 게스트로 넘어가지 않고 안내(`LoginProfile.Notice`)를 들고 로그인 씬으로 돌아간다.
  - 게스트(에디터에서 경기 씬을 바로 실행했을 때만): 그 서버용으로 간직한 게스트 키로 로그인하고, 키가 없거나 서버가 모르는 키면 마지막 닉네임(`LoginProfile`)으로 게스트 계정을 만든다.
  - 계정 닉네임이 로비의 닉네임과 다르면 바꾼다. 받은 접속 토큰은 만료 전까지 다시 쓴다.
- 대기방 참가(방 복귀 포함)에 접속 토큰을 싣는다. 서버가 거절하면(`LoginRequired`) 게스트는 한 번 다시 로그인해 같은 참가를 다시 하고, 아이디 계정은 로그인 씬으로 돌아간다. 인게임 연결은 좌석 토큰을 쓴다.
- 한 계정은 한 곳에서만 로그인한다. 같은 계정이 다른 곳에서 로그인하면 서버가 `LoggedInElsewhere` 를 보낸다(참가 거절, 대기방이나 경기에서 내보냄, 닉네임 맞추기 실패). 그때는 다시 로그인하지 않고(그쪽을 밀어내게 된다) 토큰만 버린다(`AccountClient.DiscardToken`). 경기 중이었어도 재접속하거나 방으로 돌아가지 않는다(경기는 새 로그인이 이어받는다). 아이디 계정은 그 안내를 들고 로그인 씬으로 돌아가고, 게스트는 다음에 접속할 때 다시 로그인한다. 두 클라이언트로 시험할 때는 서로 다른 계정을 쓴다.
- 경기 다시 들어가기(`MatchMode.Rejoin`): 로그인 씬의 진행 중인 경기 알림에서 확인을 누르면 쓴다. 서버가 그 경기의 방 상태와 경기 배정(지금 좌석 토큰)을 이어서 보내므로 보통 경기처럼 인게임 연결로 옮겨 가고, 끝나면 그 방으로 돌아간다. 그사이 경기가 끝났으면 서버가 `RoomNotFound` 로 거절하고, "진행 중이던 경기가 이미 끝났습니다" 안내와 함께 로비(방 목록)가 보인다. 게스트(에디터에서 경기 씬을 바로 실행)는 로그인 씬이 없어 이 알림 없이 끊기기만 한다.
- 게스트 키는 서버(host:port)마다 따로 간직한다. 다른 서버에 붙어도 원래 서버의 키를 덮어쓰지 않게 하려는 것이다. 같은 PC 의 클라이언트는 PlayerPrefs 를 같이 써서 같은 계정이 된다(그래서 같은 PC 의 두 게스트 클라이언트는 서로를 밀어낸다).
상태 갱신은 차이로 받아 적용하고, 해시가 다르면 전체 상태를 다시 요청한다. 연결이 끊기면 같은 좌석으로 자동 재접속하고, 경기가 끝나면 같은 대기방으로 돌아간다. 끝난 이유는 토스트가 아니라 결과 화면이 보인다(`ResultText`). 결과 화면의 다시 하기는 그 대기방으로(로컬은 바로 새 경기), 로비로 이동은 방에서도 나가 방 목록으로 간다(`GameSession.ReturnToLobby`).
오류와 거부는 코드로 오고 문구는 클라이언트가 정한다(`OnlineMatchClient.ErrorText`, `FailReasonText`). 메시지 규칙은 Core README 4장(온라인), 서버 쪽은 `../MiniChess_server` README.

### 표시 데이터와 이펙트
- 표시 데이터는 카탈로그에서 코어 Id 로 찾는다. `GameContent` 가 불러 넘긴다(3장 9번).
  - 캐릭터 정보(`CharacterVisual`, 캐릭터마다 따로 받음): 키워드, 일러스트, 얼굴 영역, 스킬 설명과 아이콘(`SkillVisual`). 화면은 받은 것을 `CharacterVisualCatalog`, `SkillDescriptionCatalog` 로 찾는다. 모두가 같이 쓰는 얼굴 모양과 행동 아이콘은 `CharacterCommonVisual`(기본 앱)
  - 캐릭터 전투 자원(`CharacterBattleVisual`, 캐릭터마다 따로 받음): 몸체 프리팹, 애니메이터, 무기, 기본 공격 이펙트, 그 캐릭터 스킬의 이펙트
  - 스킬 이펙트(`SkillEffectCatalog`): 불러온 캐릭터들의 스킬 이펙트를 스킬 Id 로 찾는다. 범위 라인, 시전, 손 시전(한 손 또는 양손), 이동, 칸별 타격 같은 이펙트 종류
  - 칸 효과(`FieldEffectCatalog`), 상태 정보(`StatusVisualCatalog`: 이름, 아이콘, 색, 설명)와 상태 연출(`StatusEffectCatalog`: 몸체 머티리얼과 굳기/깨지기, 걸린 동안 애니메이션 멈춤, 걸릴 때/풀릴 때 이펙트), 스펠 아이콘과 색, 설명(`SpellVisualCatalog`)
  - 코어 Id 필드는 인스펙터에서 코어 목록 드롭다운(`[CoreId]`, 목록은 Logic 의 `CoreIds`)으로 고른다. 코어에 없는 Id 는 클라이언트 로직 테스트(`VisualCatalogTests`)가 잡는다.
- 이펙트는 시전자(`EffectCaster`)의 풀에서 꺼내 재생하고, 끝나면 풀로 돌아간다. 유닛에 붙인 이펙트(`HitEffect.Attach`, `HandCastEffect.Attach`)는 유닛이 꺼지면 풀 시스템이 다음 `LateUpdate` 에 거둔다.
- 연출 타이밍은 애니메이션 클립의 이벤트(Hit, Release, MoveStart, Land) 시간을 코드가 미리 읽어 정한다(`UnitAnimationEvents` 는 받기만 한다). 같은 시점을 이펙트에 따로 적지 않는다.
  - 손을 놓는 순간에 쏘는 조준형 투사체(정화, 압축열탄)는 시전 클립의 Hit 시간을 받아 발사한다(`ProjectileEffect.LaunchesOnCasterHit`, 이펙트의 프레임 값은 클립에 이벤트가 없을 때만 쓴다).
  - 밀려남/당겨짐은 그 스킬 이펙트가 닿는 시간(투사체 도착, `PushEffect.ImpactDelay`)에 출발하고, 모르면 `UnitsView` 의 기본 지연을 쓴다. 밀기 이펙트의 칸당 시간은 유닛 밀려남 값을 받는다.
  - 돌진 경로 이펙트(`PathEffect`)는 유닛의 돌진 시간(`UnitsView.DashDuration`)을 받고, 소환물 몸체는 소환 이펙트가 소환 칸에 닿는 시간(`LineEffect.ArriveTime`)에 솟아오른다(모르면 캐릭터 데이터의 등장 지연).

## 5. 작업별 체크리스트

### 새 캐릭터의 화면
1. 모델 `Art/Characters/{이름}/Model/{이름}.fbx` → 메뉴 `MiniChess/Build Character Body Prefabs`(몸체 프리팹)
   - 머리카락이나 옷자락을 흔들려면 모델에 뼈 줄기를 심는다. 이름은 `Hair_{줄기}_{번호}`, `Cloak_{줄기}_{번호}`(1번부터, 끝은 `_End`), 부모는 머리카락은 머리(등까지 내려오는 긴 머리는 윗가슴에 달고 목에서 머리와 섞는다. 머리에 달면 숙일 때 위로 뻗는다), 허리 망토는 골반, 어깨 망토는 어깨(쇄골)(등 전체를 덮는 한 장짜리는 윗가슴. 그 위에 얹힌 땋은 머리는 줄기를 따로 심지 말고 망토 가운데 줄기에 묶는다. 따로 흔들면 망토를 뚫는다), 목도리는 윗가슴, 소매(`Cloak_S…`)는 팔이다. 메뉴가 찾아 `SpringBones` 를 붙이고, 세기는 몸체 프리팹에서 조정한다(다시 만들어도 이어받는다).
2. 메뉴 `MiniChess/Create Missing Character Visuals` → 정보 에셋(`CharacterVisual`)에 일러스트(가로세로 4의 배수, 밉맵 끔. 켜면 압축되지 않는다)와 얼굴 영역, 전투 에셋(`CharacterBattleVisual`)에 무기와 기본 공격 이펙트를 채운다
3. 애니메이션: `AC_Unit` 의 오버라이드 컨트롤러(`AOC_{이름}`). 맞는 순간이 있는 클립에는 Hit 이벤트를 둔다
4. 스킬: 이펙트는 그 캐릭터의 `CharacterBattleVisual`, 설명과 아이콘은 그 캐릭터의 `CharacterVisual` 에 스킬 Id 로 등록
5. 새 상태이상이 있으면 메뉴 `MiniChess/Create Missing Status Visuals`
6. 그 캐릭터만 쓰는 코드는 `Visuals/Characters/{이름}/`(부품), `Visuals/Effects/Characters/{이름}/`(이펙트)에 둔다. 공용 코드에 그 타입을 적지 않는다(3장 4번)
7. 묶음은 빌드할 때 자동으로 만든다. 먼저 보려면 메뉴 `MiniChess/Content/Update Content Groups`

### 새 맵
1. `Assets/Scenes/{이름}Map.unity` 로 만든다(이름이 `Map` 으로 끝나는 씬을 맵으로 묶는다). 빌드 씬 목록에는 넣지 않는다.
2. `MapSceneSettings` 를 두고 칸을 코어 보드에 맞춘다.

### 새 스펠의 화면
- `SpellVisualCatalog` 에 스펠 Id 로 아이콘(흰색 투명), 색, 설명, 전투 안내 문구(고를 칸마다 하나, 지정 없는 스펠은 하나)를 등록한다(빠지면 `VisualCatalogTests` 가 잡는다). 이름, 해금 라운드는 코어 값을 쓴다. 스펠 선택 창은 코어의 스펠 목록을 그대로 보인다. 전투 하단 패널은 아이콘을 카탈로그 색 대신 HUD 보라색으로 칠한다(`UnitInfoPanel.Spell`).

### 새 이펙트
- 이펙트 시험 프로젝트(`../MiniChess_EffectTest`)에서 만들고, 완성한 것과 필요한 의존성만 `Assets/Art/Effects/{이름}/` 으로 옮긴다.
- 기준은 모바일이다. 이펙트 메시는 `CharacterToon` 대신 Unlit 이나 파티클 셰이더를 쓰고 그림자를 끈다. 큰 반투명 면이 겹치는 것(overdraw)과 머티리얼, 텍스처 수를 줄인다(모바일 텍스처 1K 안팎). 캐릭터별로 묶어 둔다.
- 스크립트는 종류에 맞는 `EffectBase` 파생을 붙이고, 캐릭터의 스킬이면 그 `CharacterBattleVisual`, 칸 효과와 상태면 `Art/Battle` 의 카탈로그에 등록한다. `Resources` 에 두거나 기본 앱 에셋에서 가리키지 않는다(3장 9번). 파티클만으로 되는 타격, 시전, 장판, 투사체는 `HitEffect`, `CastEffect`, `FieldEffect`, `ProjectileEffect` 를 그대로 붙인다(투사체의 꼬리, 빛, 도는 부분은 `ProjectileEffect` 의 선택 필드). 따로 하는 일(조준, 기 모으기 등)이 있을 때만 파생 클래스를 만든다. `LineEffect` 처럼 놓는 방법을 파생이 정하는 종류는 늘 파생 클래스가 필요하다. 공용 종류는 `Visuals/Effects/Kinds/`, 한 캐릭터만 쓰는 파생은 `Visuals/Effects/Characters/{캐릭터}/` 에 둔다.

### 새 카탈로그나 전투 공용 프리팹
1. 캐릭터와 무관한 정보(이름, 그림, 아이콘, 설명)면 `LobbyContent`, 경기 화면이 쓰는 모델과 이펙트면 `BattleCommonAssets`(에셋 `Art/Battle/BattleCommon`)와 `BattleContent` 에 속성을 더한다.
2. 로비 자원은 `GameContent` 가 `Resources` 에서 불러온다. 전투 공용 자원은 `BattleCommon` 에 이어 두면 함께 받는다.
3. 쓰는 곳에 넘긴다. 로비 자원은 UI 가 `GameSession.Content.Lobby` 로 읽고, 전투 자원은 `BattleScreen.Open` 이 뷰의 `Build` 로 넘긴다. 뷰에서 `Resources` 로 직접 불러오지 않는다(3장 9번).

### 서버와 주고받는 것을 바꿀 때
Core 의 Protocol 을 먼저 바꾸고(`ProtocolInfo.Version`, Core README 4장), 서버, 클라이언트 `Logic/Network/` 순으로 맞추고 `Tests/MiniChess.Client.Logic.Tests` 의 온라인 테스트도 고친다. Core 를 바꾸면 이 저장소와 서버의 서브모듈 포인터를 같은 커밋으로 올린다.
서버 주소(호스트, 포트, ws/wss)나 클라이언트의 시간 값만 바꿀 때는 `NetworkSettings` 만 고친다. 재접속을 그만두는 시간(`ReconnectWindowSeconds`)은 서버 운영 설정의 재접속 유예(`ReconnectGrace`)보다 길게 둔다.

## 6. 디버깅
- 네트워크 메시지 로그: `GameSession` 인스펙터의 `logNetwork`.
- 프레임 성능 기록: 에디터는 메뉴 `MiniChess/Debug/Frame Logger` 로 켠다(개발 빌드는 늘 켜짐). F9 로 일시정지, 플레이를 끝내면 요약과 CSV(`Logs/`)를 남긴다.
- 로컬 경기 설정(선공, 봇 난이도, 테스트 모드)은 로비 설정(톱니)의 로컬 경기 설정으로 바꾼다. 다음 로컬 경기부터 쓰이고 저장하지 않는다.

## 7. 이 문서를 고쳐야 할 때
- 기본 앱과 따로 받는 자원의 경계, 받는 때, 빌드별 위치가 바뀌었을 때(3장 9번, 4장)
- 폴더를 추가, 삭제, 이름 변경했을 때(영역 폴더면 `ClientStructureTests` 의 표도)
- 3장의 규칙을 바꿨을 때(`ClientStructureTests` 가 확인하는 규칙이면 테스트도)
- 2장의 규칙이나 4장의 흐름(명령, 연출, 로컬, 온라인)이 바뀌었을 때
- 5장 체크리스트의 단계가 바뀌었을 때(카탈로그나 메뉴가 바뀌었을 때)

개수, 버전 번호, 줄 번호처럼 자주 바뀌는 값은 적지 않는다.
