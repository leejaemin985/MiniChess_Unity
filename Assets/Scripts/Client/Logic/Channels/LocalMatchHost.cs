using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Events;
using MiniChess.Core.Presets;
using MiniChess.Core.Setup;
using MiniChess.Protocol;

namespace MiniChess.Client.Channels
{
    /// <summary>로컬 경기를 만들 때의 설정(GameSession 인스펙터와 인게임 설정 창의 값).</summary>
    public sealed class LocalMatchSettings
    {
        /// <summary>켜진 캐릭터와 스펠. null 이면 빌드에 든 전부.</summary>
        public ContentRelease Content { get; set; }

        /// <summary>배치 단계를 건너뛰고 라인업을 자동 배치해 바로 Battle 로 시작하는지.</summary>
        public bool QuickStart { get; set; }

        /// <summary>Quick Start 라인업(코어 캐릭터 Id). 빈 칸은 무시하고, 남는 게 없으면 프리셋 기본 구성. 꺼진 캐릭터는 켜진 다른 캐릭터로 바꾼다.</summary>
        public IReadOnlyList<string> Player1Lineup { get; set; }
        public IReadOnlyList<string> Player2Lineup { get; set; }

        /// <summary>팀을 봇이 조작하는지. 테스트 모드를 적용할 팀과 정보를 숨길 팀을 정한다.</summary>
        public bool Player1IsBot { get; set; }
        public bool Player2IsBot { get; set; }

        /// <summary>Test Mode(사람이 조작하는 팀에만): AP 를 쓰지 않음, 턴당 1회 제한/행동 종료 무시, 장판 설치 수 한도 무시.</summary>
        public bool TestFreeAp { get; set; }
        public bool TestUnlimitedActions { get; set; }
        public bool TestUnlimitedZones { get; set; }

        public bool IsBot(Team team) => team == Team.Player1 ? Player1IsBot : Player2IsBot;
    }

    /// <summary>
    /// 로컬 경기의 진행 쪽(서버 역할). 실제 경기(Authority, 판정 전용)를 갖고, 명령을 바로 실행한다.
    /// 사람 한 팀 vs 봇이면 온라인과 같은 경로로 사람 팀 시점 스냅샷과 걸러진 이벤트만 넘긴다(숨김 규칙은 GameProjection 한 곳).
    /// 한 화면 교대와 봇끼리는 숨길 상대가 없으므로 실제 경기 그대로를 시점 경기로 넘긴다.
    /// </summary>
    public sealed class LocalMatchHost : IMatchChannel
    {
        /// <summary>정보를 숨겨 보여 줄 팀(사람이 한 팀, 상대가 봇일 때 사람 팀). 없으면 null.</summary>
        private readonly Team? _hiddenViewer;

        /// <summary>켜진 캐릭터와 스펠(LocalMatchSettings.Content).</summary>
        private readonly ContentRelease _content;

        /// <summary>시점 경기를 다시 만들 때 쓰는 설정. 실제 경기 규칙(테스트 규칙 포함)을 그대로 쓴다.</summary>
        private GameConfig _viewConfig;

        /// <summary>코어 오류(경기 무효 처리)를 남길 곳.</summary>
        private readonly IClientLog _log;

        private LocalMatchHost(GameController authority, ContentRelease content, Team? hiddenViewer, IClientLog log)
        {
            Authority = authority;
            _content = content;
            _hiddenViewer = hiddenViewer;
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>실제 경기(판정 전용). 명령은 여기에 실행하고, 봇도 이것을 보고 판단한다. 화면과 사람의 조회는 시점 경기(CreateView)를 쓴다.</summary>
        public GameController Authority { get; }

        /// <summary>로컬은 바로 실행하므로 기다리는 결과가 없다.</summary>
        public bool IsAwaitingResult => false;

        /// <inheritdoc />
        public event Action<GameController, IReadOnlyList<GameEvent>> Updated;

        /// <inheritdoc />
        public event Action<CommandMessage, string> Rejected;

        /// <summary>
        /// 설정대로 경기를 만든다. 배치 단계부터 시작하고, Quick Start 면 라인업을 자동 배치해 바로 Battle 로 시작한다.
        /// 설정 누락이면 GameConfigException, 배치 규칙 위반(같은 캐릭터 중복 등)이면 InvalidOperationException.
        /// </summary>
        /// <param name="log">코어 오류(경기 무효 처리)를 남길 곳.</param>
        public static LocalMatchHost Create(LocalMatchSettings settings, IClientLog log)
        {
            return new LocalMatchHost(CreateGame(settings), settings.Content, GetHiddenViewer(settings), log);
        }

        /// <summary>화면에 보일 시점 경기. 숨길 팀이 있으면 그 팀 시점 스냅샷으로 다시 만들고, 없으면 실제 경기 그대로.</summary>
        public GameController CreateView()
        {
            if (!_hiddenViewer.HasValue)
                return Authority;

            // 실제 경기와 같은 규칙(테스트 규칙 포함)으로 만들어야 칸 표시/버튼 판정이 실제 경기와 맞는다.
            if (_viewConfig == null)
            {
                _viewConfig = OnlineMatch.CreateConfig(_content);
                _viewConfig.Rules = Authority.State.Rules;
            }

            return GameController.Restore(_viewConfig, Authority.GetSnapshot(_hiddenViewer.Value));
        }

        /// <summary>
        /// 명령을 실제 경기에 실행한다. 거부면 Rejected 후 false.
        /// 성공이면 시점 경기와 그 시점에서 보이는 이벤트로 Updated 후 true(숨길 팀이 있으면 온라인과 똑같이 걸러진다).
        /// 코어가 예외를 던지면 상태가 처리 도중에 멈췄을 수 있으므로 서버처럼 경기를 무효 처리하고(GameController.Abort),
        /// 그 종료를 Updated 로 알린 뒤 true(상태가 바뀌었으므로 부른 쪽이 거부로 보고 선택을 되돌리지 않게 한다).
        /// </summary>
        public bool Submit(Team team, CommandMessage command)
        {
            CommandOutcome outcome;
            try
            {
                outcome = CommandExecutor.Execute(Authority, team, command);
            }
            catch (Exception e)
            {
                _log.Error($"[LocalMatchHost] 명령 처리 중 코어 오류로 경기를 무효 처리합니다: {command?.GetType().Name} ({team})");
                _log.Exception(e);
                NotifyUpdated(Authority.Abort());
                return true;
            }

            if (!outcome.Success)
            {
                Rejected?.Invoke(command, outcome.Reason);
                return false;
            }

            NotifyUpdated(outcome.Events);
            return true;
        }

        /// <summary>시점 경기와 그 시점에서 보이는 이벤트로 Updated 를 알린다.</summary>
        private void NotifyUpdated(IReadOnlyList<GameEvent> events)
        {
            IReadOnlyList<GameEvent> visible = _hiddenViewer.HasValue
                ? Authority.GetVisibleEvents(_hiddenViewer.Value, events)
                : events;
            Updated?.Invoke(CreateView(), visible);
        }

        private static GameController CreateGame(LocalMatchSettings settings)
        {
            GameConfig config = OnlineMatch.CreateConfig(settings.Content);
            config.Rules = CreateRules(settings);
            if (!settings.QuickStart)
                return GameController.Create(config);

            return QuickBattleFactory.Create(
                config.Rules,
                config.Map,
                config.Characters,
                ToLineup(settings.Player1Lineup, config.Characters),
                ToLineup(settings.Player2Lineup, config.Characters),
                config.Skills);
        }

        /// <summary>로컬 경기 규칙: 프리셋 규칙에 테스트 모드(사람이 조작하는 팀에만)를 얹는다.</summary>
        private static GameRuleData CreateRules(LocalMatchSettings settings)
        {
            GameRuleData rules = PrototypeTestPreset.CreateRules();
            if (settings.TestFreeAp || settings.TestUnlimitedActions || settings.TestUnlimitedZones)
            {
                rules.Test = new TestRuleData
                {
                    FreeAp = settings.TestFreeAp,
                    UnlimitedActions = settings.TestUnlimitedActions,
                    UnlimitedZones = settings.TestUnlimitedZones,
                    Teams = new[] { Team.Player1, Team.Player2 }.Where(team => !settings.IsBot(team)).ToArray(),
                };
            }

            return rules;
        }

        /// <summary>
        /// 라인업에서 빈 칸("(없음)")을 뺀 구성. 남는 게 없으면 프리셋 기본 구성.
        /// 꺼진 캐릭터는 구성에 없는 켜진 캐릭터로 바꾼다(바꿀 것이 없으면 남겨 두고, 없는 Id 로 코어가 거절한다).
        /// </summary>
        private static IReadOnlyList<string> ToLineup(IReadOnlyList<string> ids, IReadOnlyList<CharacterDefinition> enabled)
        {
            List<string> lineup = ids?.Where(id => !string.IsNullOrEmpty(id)).ToList() ?? new List<string>();
            if (lineup.Count == 0)
                lineup.AddRange(PrototypeTestPreset.CreateStartingLineup());

            var spares = new Queue<string>(enabled.Where(character => character.GetMissingFields().Count == 0).Select(character => character.Id).Except(lineup));
            return lineup.Select(id => enabled.Any(character => character.Id == id) || spares.Count == 0 ? id : spares.Dequeue()).ToList();
        }

        /// <summary>사람이 한 팀, 상대가 봇이면 사람 팀. 한 화면 교대와 봇끼리는 전부 공개라 null.</summary>
        private static Team? GetHiddenViewer(LocalMatchSettings settings)
        {
            if (settings.Player1IsBot == settings.Player2IsBot)
                return null;

            return settings.Player1IsBot ? Team.Player2 : Team.Player1;
        }
    }
}
