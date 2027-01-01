using MiniChess.Bot;
using MiniChess.Client.Channels;
using MiniChess.Client.Players;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    // 로컬 경기 설정: 인스펙터의 봇, 테스트 모드, Quick Start 값을 읽고 쓰는 접근자(BotDriver, 인게임 설정 창이 쓴다)와 그 값으로 만드는 로컬 경기 설정.
    // 값(직렬화 필드)은 인스펙터 순서를 지키려고 본 파일에 둔다.
    public partial class GameSession
    {
        public float BotActionDelay => botActionDelay;
        public int BotSeed => botSeed;

        public BotDifficulty GetBotDifficulty(Team team)
        {
            return team == Team.Player1 ? player1BotDifficulty : player2BotDifficulty;
        }


        // 인게임 설정 창(LocalSettingsPanelView)이 Inspector 값을 바꾼다. 저장하지 않으므로 앱을 다시 켜면 Inspector 값으로 돌아간다.
        // 설정 창은 경기가 없을 때(로비)만 열리고, 바꾼 값은 다음 로컬 경기 시작(StartLocal/StartNewGame)부터 쓰인다.

        public PlayerControl GetControl(Team team)
        {
            return team == Team.Player1 ? player1Control : player2Control;
        }

        public void SetControl(Team team, PlayerControl control)
        {
            if (team == Team.Player1)
                player1Control = control;
            else
                player2Control = control;
        }

        public void SetBotDifficulty(Team team, BotDifficulty difficulty)
        {
            if (team == Team.Player1)
                player1BotDifficulty = difficulty;
            else
                player2BotDifficulty = difficulty;
        }

        /// <summary>Test Mode: 사람 팀의 이동/기본 공격/스킬이 AP 를 쓰지 않는다.</summary>
        public bool TestFreeAp
        {
            get => testFreeAp;
            set => testFreeAp = value;
        }

        /// <summary>Test Mode: 사람 팀의 기본 공격/스킬 턴당 1회 제한과 행동 종료를 무시한다.</summary>
        public bool TestUnlimitedActions
        {
            get => testUnlimitedActions;
            set => testUnlimitedActions = value;
        }

        /// <summary>Test Mode: 사람 팀의 장판 동시 설치 수 한도를 무시한다.</summary>
        public bool TestUnlimitedZones
        {
            get => testUnlimitedZones;
            set => testUnlimitedZones = value;
        }


        /// <summary>난이도가 Custom 일 때 쓰는 팀의 탐색 설정.</summary>
        public BotSearchConfig GetBotSearch(Team team)
        {
            return team == Team.Player1 ? player1BotSearch : player2BotSearch;
        }

        /// <summary>로컬 경기 설정: 인스펙터(인게임 설정 창이 바꾼 값 포함)의 Quick Start, 조작, 테스트 모드와 지금 켜진 콘텐츠.</summary>
        private LocalMatchSettings CreateLocalSettings()
        {
            return new LocalMatchSettings
            {
                Content = _release.Current,
                QuickStart = quickStart,
                Player1Lineup = player1Lineup,
                Player2Lineup = player2Lineup,
                Player1IsBot = IsBot(Team.Player1),
                Player2IsBot = IsBot(Team.Player2),
                TestFreeAp = testFreeAp,
                TestUnlimitedActions = testUnlimitedActions,
                TestUnlimitedZones = testUnlimitedZones,
            };
        }
    }
}
