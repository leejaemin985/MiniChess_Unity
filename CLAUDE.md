# MiniChess

캐릭터와 스킬로 겨루는 턴제 전술 게임. 게임 이름은 Rune Skirmisher 이고, 코드와 저장소 이름은 MiniChess 를 그대로 쓴다. 이 저장소는 Unity 클라이언트이고, 규칙 엔진(Core)은 서브모듈, 온라인 서버는 별도 저장소다.

## 저장소

| 위치 | 내용 |
|---|---|
| `Assets/Scripts/Core` | 규칙 엔진과 프로토콜. 서브모듈(`MiniChess_Core`). 작업 전에 `Core/README.md` 를 읽는다. 게임 규칙과 기획 결정은 `Core/GAME_DESIGN.md` |
| `Assets/Scripts/Client` | Unity 클라이언트(`MiniChess.Client` 어셈블리): 화면, 입력, 연출, 네트워크. 작업 전에 `Assets/Scripts/Client/README.md` 를 읽는다 |
| `Assets/Scripts/Bot` | 로컬 대전 봇(`MiniChess.Bot` 어셈블리, Core 만 참조) |
| `Tests/` | .NET 테스트. `MiniChess.Bot.Tests`(봇), `MiniChess.Client.Logic.Tests`(Unity 를 모르는 클라이언트 로직 `Assets/Scripts/Client/Logic`). 소스를 직접 컴파일한다 |
| `../MiniChess_server` | ASP.NET Core WebSocket 서버. Core 를 `Core/` 서브모듈로 따로 체크아웃한다. 작업 전에 그 저장소의 `README.md` 를 읽는다. 클라이언트 쪽 짝은 `Assets/Scripts/Client/Logic/Network` |
| `../MiniChess_EffectTest` | 이펙트(VFX) 시험용 Unity 프로젝트. 완성한 것만 이 저장소로 옮긴다 |

- Core 를 바꾸면 이 저장소와 서버의 서브모듈 포인터를 각각 올린다. 온라인 경기는 양쪽의 `ProtocolInfo.Version` 과 `OnlineMatch.ConfigHash()` 가 같아야 붙는다.
- Unity 2022.3.55f1. Core 는 netstandard2.1, C# 9 로 Unity 와 서버가 같이 쓴다.

## 확인 명령

- Core: `Assets/Scripts/Core` 에서 `dotnet test tests/MiniChess.Core.Tests`. Core 저장소는 push 하면 CI 가 빌드(경고도 실패)와 테스트를 돌린다.
- 봇: `dotnet test Tests/MiniChess.Bot.Tests`
- 클라이언트 로직: `dotnet test Tests/MiniChess.Client.Logic.Tests`. 이 저장소는 main 에 push 하면 CI 가 클라이언트 로직과 봇을 빌드(경고도 실패)하고 테스트한다
- 클라이언트 컴파일: `dotnet build MiniChess.Client.csproj`(Unity 를 열지 않아도 된다). 이 프로젝트 파일은 Unity 가 만든 것(git 제외)이라 소스 목록이 고정돼 있다. .cs 파일을 추가, 삭제, 이름 변경했으면 Unity 가 다시 만들기 전까지 반영되지 않으므로, 그때는 Unity Editor 에서 unity-mcp 스킬로 확인한다(연결 설정은 `.claude/unity-mcp-setup.md`).
- push 전 확인: `.githooks/pre-push` 가 위의 클라이언트 컴파일(에디터 어셈블리 포함)과 로직·봇 빌드(경고도 실패)·테스트를 돌리고, 실패하거나 Unity 가 만든 csproj 의 소스 목록이 지금 파일과 다르면 push 를 멈춘다. 저장소를 받은 뒤 한 번 `git config core.hooksPath .githooks` 로 켠다. Unity 컴파일은 라이선스 문제로 CI 에 두지 않았다.

## 작업 규칙

- 3개 이상 파일을 고치는 작업은 계획(대상 파일, 변경 내용, 영향 범위)을 먼저 보이고 확인을 받은 뒤 진행한다.
- 기능 개발과 버그 수정은 근본적 방법, 실용적 방법, 추천을 함께 제시한다. 단순 작업은 생략한다.
- 애매하면 묻는다.
- 고칠 모듈에 README.md 가 있으면 먼저 읽는다.
- 클라이언트 구조(폴더, 규칙, 흐름, 체크리스트)를 바꾸면 `Assets/Scripts/Client/README.md` 7장의 조건에 해당하는지 확인해 고친다.
- Core 코드를 바꾸면 커밋 전에 `Core/README.md` 6장(이 문서를 고쳐야 할 때)의 조건에 해당하는지 확인해 README 를 고치고, 규칙이나 수치가 바뀌었으면 `Core/GAME_DESIGN.md` 의 해당 절도 고친다. 이름만 맞는지가 아니라 설명이 지금 동작과 맞는지 본다.
- 커밋은 요청할 때만 하고, 논리적 단위로 나눈다.

## 커밋 메시지

`{type}({scope}): {한국어 설명}`. type 은 feat, fix, refactor, style, docs, test, chore, perf, ci.

```
fix(Status): 스냅샷 복원 시 호위 피해 감소가 0이 되던 문제 수정
chore(Core): Core 를 주석 정리 커밋으로 갱신
```
