using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Bot;
using MiniChess.Client.Channels;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Events;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;
using MiniChess.Core.Turns;
using MiniChess.Protocol;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 경기 진행의 Unity 를 모르는 쪽. 경기 방식(로컬, 온라인)에 맞는 진행 창구로 명령을 만들어 보내고,
    /// 보이는 경기(Game)와 경기 번호, 누가 조작하는 팀인지, 배치할 팀, 대기방 상태를 답한다. 화면(뷰, 연출, 맵)은 Unity 쪽 GameSession 과 BattleScreen 이 맡는다.
    /// 경기 방식과 팀 조작은 GameSession 의 설정(인스펙터, 설정 창이 바꾼 값)을 함수로 읽는다.
    ///   로컬: LocalMatchHost 가 명령을 실제 경기(Authority, 서버 역할)에 바로 실행한다. 요청 팀은 현재 턴의 팀(한 화면 교대 플레이) 또는 봇 팀이다.
    ///   온라인: OnlineMatchClient 가 명령을 서버에 보내기만 하고, 서버가 보낸 내 팀 시점 스냅샷으로 만든 경기를 화면에 쓴다.
    /// 어느 쪽이든 결과(시점 경기 + 보이는 이벤트)는 Updated 로, 거부 이유는 Rejected(화면 문구)로 알린다.
    /// </summary>
    public sealed class MatchSession
    {
        private readonly Func<bool> _isOnline;
        private readonly Func<Team, PlayerControl> _control;
        private readonly IClientLog _log;

        /// <summary>로컬 경기의 진행 쪽(실제 경기). 온라인이거나 아직 로컬 경기를 만들지 않았으면 null.</summary>
        private LocalMatchHost _local;

        /// <summary>접속 패널에 입력한 주소로 만든 로비 주소. 주소를 만드는 기준(GameSession.serverUrl)은 바꾸지 않는다.</summary>
        private string _lobbyUrl;

        /// <summary>접속 패널에서 입력한 닉네임(Nicknames.Normalize 한 값).</summary>
        private string _nickname;

        /// <summary>방 입장(MatchMode.JoinRoom)으로 들어갈 방 Id. 접속할 때 한 번 쓰고 비운다.</summary>
        private string _roomIdToJoin;

        /// <param name="online">온라인 경기의 서버 창구. 경기 방식과 상관없이 하나를 계속 쓴다(접속할 때마다 연결만 새로 만든다).</param>
        /// <param name="isOnline">지금 경기 방식이 온라인인지.</param>
        /// <param name="control">팀을 누가 조작하는지(로컬 설정).</param>
        public MatchSession(OnlineMatchClient online, Func<bool> isOnline, Func<Team, PlayerControl> control, IClientLog log)
        {
            Online = online;
            _isOnline = isOnline;
            _control = control;
            _log = log;
            Online.Updated += OnUpdated;
            Online.Rejected += OnRejected;
        }

        public OnlineMatchClient Online { get; }

        public bool IsOnline => _isOnline();

        /// <summary>
        /// 로컬 경기의 실제 경기(판정 전용, 서버 역할). 명령은 여기에 실행한다. 온라인이면 null(판정은 서버).
        /// 화면과 사람의 조회는 Game(시점 경기)을 쓴다.
        /// </summary>
        public GameController Authority => _local?.Authority;

        /// <summary>
        /// 이 화면의 시점 경기(표시와 조회 전용). 경기 화면을 열기 전이거나 온라인 상대를 기다리는 중이면 null.
        ///   온라인: 서버가 보낸 내 팀 시점 스냅샷으로 만든 경기.
        ///   로컬(사람 한 팀 vs 봇): 실제 경기(Authority)의 사람 팀 시점 스냅샷으로 만든 경기(온라인과 같은 숨김 규칙, GameProjection).
        ///   로컬(한 화면 교대, 봇끼리): 숨길 상대가 없으므로 실제 경기 그대로.
        /// </summary>
        public GameController Game { get; private set; }

        /// <summary>
        /// 지금 경기의 번호. 새 경기(Begin)와 경기 화면 닫기(Clear)마다 바뀐다.
        /// 온라인은 상태가 바뀔 때마다 Game 객체를 새로 만드므로(스냅샷 복원), "같은 경기인지"는 객체가 아니라 이 번호로 판단한다.
        /// </summary>
        public int MatchId { get; private set; }

        /// <summary>대기방에 들어간 방식(마지막으로 고른 것).</summary>
        public MatchMode OnlineMatchMode { get; private set; }

        /// <summary>서버 연결이 있는지(접속 시도 중 포함).</summary>
        public bool HasConnection => Online.HasConnection;

        /// <summary>온라인에서 이 클라이언트의 팀. 로컬이거나 아직 경기가 정해지지 않았으면 null.</summary>
        public Team? LocalTeam => Online.LocalTeam;

        /// <summary>
        /// 경기가 끝났는지. 온라인은 서버에서 받은 기준이라, 마지막 행동 연출이 끝나 화면(Game)에 반영되기 전에 먼저 끝난 것으로 바뀐다.
        /// 연결 상태 판단(경기가 끝나 닫혔는지)에 쓴다. 화면 표시는 State.IsGameOver 를 쓴다.
        /// </summary>
        public bool IsMatchOver => IsOnline ? Online.IsMatchOver : Game != null && Game.State.IsGameOver;

        /// <summary>
        /// 온라인에서 서버에 연결되어 있고 보여 줄 경기가 없는지(대기방에 들어가는 중, 대기방, 배정된 경기에 들어가는 중).
        /// 경기가 끝난 뒤에는 결과 화면을 닫아야(Clear) 이 상태가 된다.
        /// </summary>
        public bool IsInLobby => IsOnline && HasConnection && Game == null;

        /// <summary>들어가 있는 대기방의 마지막 상태. 대기방에 있지 않으면 null.</summary>
        public RoomStateMessage Room => IsOnline ? Online.Room : null;

        /// <summary>경기가 배정되어 경기에 들어가는 중인지(아직 경기 화면이 없다).</summary>
        public bool IsEnteringGame => IsOnline && Online.IsInGame && Game == null;

        /// <summary>서버를 기다리는 중인지(보낸 명령의 결과, 또는 끊긴 연결의 재접속). 기다리는 동안은 새 입력을 받지 않는다.</summary>
        public bool IsAwaitingServer => Online.IsAwaitingResult || Online.IsReconnecting;

        /// <summary>현재 턴(배치 단계면 배치)의 남은 시간(초, 온라인 전용). 제한이 없으면 null.</summary>
        public float? TurnTimeLeft => Online.TurnTimeLeft;

        /// <summary>
        /// 이 화면이 조작하는 팀이 하나뿐이면 그 팀(온라인: 내 팀, 로컬: 봇을 상대하는 사람 팀).
        /// 한 화면 교대(둘 다 사람), 봇끼리, 온라인에서 팀이 정해지기 전이면 null.
        /// </summary>
        public Team? SoleLocalTeam
        {
            get
            {
                bool player1 = IsLocallyControlled(Team.Player1);
                bool player2 = IsLocallyControlled(Team.Player2);
                if (player1 == player2)
                    return null;
                return player1 ? Team.Player1 : Team.Player2;
            }
        }

        /// <summary>화면을 어느 팀 진영 쪽에서 볼지. 조작하는 팀이 하나뿐이면 그 팀, 아니면(한 화면 교대, 봇끼리) Player1 쪽에서 본다.</summary>
        public Team ViewTeam => SoleLocalTeam ?? Team.Player1;

        /// <summary>진행 쪽이 명령 결과(시점 경기 + 그 시점에서 보이는 이벤트)를 알렸다.</summary>
        public event Action<GameController, IReadOnlyList<GameEvent>> Updated;

        /// <summary>명령이 거부되었다(로컬: 바로, 온라인: 결과가 왔을 때). 화면에 띄울 이유.</summary>
        public event Action<string> Rejected;

        /// <summary>온라인 경기에서 그 팀의 플레이어(닉네임, PlayerId). 로컬이거나 경기가 시작되기 전이면 null.</summary>
        public MatchPlayer PlayerOf(Team team) => IsOnline ? Online.PlayerOf(team) : null;

        /// <summary>팀을 봇이 조작하는지. 온라인에서는 봇을 쓰지 않는다.</summary>
        public bool IsBot(Team team)
        {
            return !IsOnline && _control(team) == PlayerControl.Bot;
        }

        /// <summary>이 화면의 사람이 조작하는 팀인지(로컬: 봇이 아닌 팀, 온라인: 내 팀).</summary>
        public bool IsLocallyControlled(Team team)
        {
            return IsOnline ? LocalTeam == team : !IsBot(team);
        }

        /// <summary>
        /// 지금 배치할 팀. 로컬은 선공 팀부터 한 팀씩, 온라인은 내 팀(아직 배치하지 않았을 때)만. 배치할 팀이 없으면 null.
        /// 봇 팀일 수 있으므로 사람 입력에 쓸 때는 IsLocallyControlled 로 거른다.
        /// </summary>
        public Team? GetPlacingTeam(GameState state)
        {
            if (state == null || state.Phase != GamePhase.Setup)
                return null;

            if (IsOnline)
                return LocalTeam.HasValue && !state.GetPlayer(LocalTeam.Value).HasPlaced ? LocalTeam : null;

            return GetNextPlacingTeam(state);
        }

        /// <summary>
        /// 로컬 경기에서 배치할 차례인 팀: 선공 팀부터, 아직 배치하지 않은 팀. 둘 다 배치했으면 null.
        /// 코어는 배치 순서를 정하지 않는다(온라인은 두 팀이 동시에 배치한다). 한 화면에서 번갈아 배치하려고 클라이언트가 정한 순서다.
        /// </summary>
        public static Team? GetNextPlacingTeam(GameState state)
        {
            Team first = state.Rules.Match.FirstTeam;
            if (!state.GetPlayer(first).HasPlaced)
                return first;

            Team second = TurnSystem.GetOpponent(first);
            return state.GetPlayer(second).HasPlaced ? (Team?)null : second;
        }

        #region Match

        /// <summary>
        /// 온라인 접속을 준비한다: 입력한 주소(ServerAddress.TryResolve, 기준은 baseUrl)와 닉네임(NicknameInput)을 검사하고,
        /// 대기방에 들어갈 방식을 기억한다. 잘못되었으면 안내(error)와 함께 false.
        /// </summary>
        public bool TryPrepareOnline(string baseUrl, string address, string nickname, MatchMode mode, string roomId, out string error)
        {
            if (!ServerAddress.TryResolve(baseUrl, address, out string url))
            {
                error = ServerAddress.FormatErrorText(address);
                return false;
            }

            if (!NicknameInput.TryNormalize(nickname, out nickname))
            {
                error = NicknameInput.Rule;
                return false;
            }

            _lobbyUrl = url;
            _nickname = nickname;
            OnlineMatchMode = mode;
            _roomIdToJoin = roomId;
            error = null;
            return true;
        }

        /// <summary>
        /// 준비한 방식대로 서버에 접속해 대기방에 들어간다. 준비한 주소가 없으면 fallbackUrl.
        /// 방 입장인데 들어갈 방 Id 가 없으면(한 번 쓴 방 Id 로 다시 접속하는 경우) 접속하지 않는다.
        /// </summary>
        public void ConnectLobby(string fallbackUrl)
        {
            string roomId = _roomIdToJoin;
            _roomIdToJoin = null;
            if (OnlineMatchMode == MatchMode.JoinRoom && roomId == null)
                return;

            Online.Connect(_lobbyUrl ?? fallbackUrl, OnlineMatchMode, _nickname, roomId);
        }

        /// <summary>
        /// 로컬 경기를 만들고 그 진행 쪽으로 바꾼다(이전 로컬 경기의 결과 알림은 끊는다). 화면에 쓸 시점 경기를 돌려준다.
        /// 만들 수 없으면(설정 누락, 배치 규칙 위반) 로그를 남기고 null(진행 쪽은 그대로).
        /// </summary>
        public GameController StartLocal(LocalMatchSettings settings)
        {
            LocalMatchHost host;
            try
            {
                host = LocalMatchHost.Create(settings, _log);
            }
            catch (Exception e) when (e is GameConfigException || e is InvalidOperationException)
            {
                // 설정 누락(GameConfigException) 또는 배치 규칙 위반(같은 캐릭터 중복 등, InvalidOperationException)
                _log.Error($"[MatchSession] 경기를 만들 수 없음: {e.Message}");
                return null;
            }

            SetLocal(host);
            return host.CreateView();
        }

        /// <summary>경기 화면을 열었다: 새 경기 번호로 이 경기를 보인다.</summary>
        public void Begin(GameController game)
        {
            MatchId++;
            Game = game;
        }

        /// <summary>보이던 경기(온라인 경기, 로컬 경기)를 버린다. 로컬 경기의 진행 쪽도 끊는다.</summary>
        public void Clear()
        {
            MatchId++;
            SetLocal(null);
            Game = null;
        }

        /// <summary>결과의 시점 경기를 보인다. 새로 만든 시점 경기(온라인, 로컬 숨김 경기)로 바뀌었으면 true(실제 경기 그대로면 false).</summary>
        public bool ApplyView(GameController view)
        {
            if (view == Game)
                return false;

            Game = view;
            return true;
        }

        private void SetLocal(LocalMatchHost host)
        {
            if (_local != null)
            {
                _local.Updated -= OnUpdated;
                _local.Rejected -= OnRejected;
            }

            _local = host;
            if (_local != null)
            {
                _local.Updated += OnUpdated;
                _local.Rejected += OnRejected;
            }
        }

        private void OnUpdated(GameController view, IReadOnlyList<GameEvent> events)
        {
            Updated?.Invoke(view, events);
        }

        private void OnRejected(CommandMessage command, string reason)
        {
            Rejected?.Invoke(FailReasonText.Describe(command, reason));
        }

        #endregion

        #region Commands

        /// <summary>한 팀의 배치를 확정한다. 두 팀이 모두 확정하면 코어가 Battle 을 시작한다.</summary>
        public bool TryPlaceUnits(Team team, IReadOnlyList<UnitPlacement> placements)
        {
            return Submit(team, new PlaceUnitsMessage
            {
                Placements = placements.Select(p => new PlacementEntry { CharacterId = p.CharacterId, Position = p.Position }).ToList(),
            });
        }

        public bool TryMove(Unit unit, Position destination)
        {
            return SubmitAsActor(new MoveMessage { UnitId = unit.Id, Destination = destination });
        }

        public bool TryAttack(Unit attacker, Unit target)
        {
            return SubmitAsActor(new AttackMessage { UnitId = attacker.Id, TargetUnitId = target.Id });
        }

        /// <summary>기본 공격으로 장애물을 친다.</summary>
        public bool TryAttackObstacle(Unit attacker, Position target)
        {
            return SubmitAsActor(new AttackObstacleMessage { UnitId = attacker.Id, Target = target });
        }

        /// <summary>스킬을 사용한다. 지정 칸은 지정 순, rotation 은 회전하는 범위의 스킬에만 의미가 있다.</summary>
        public bool TryUseSkill(Unit caster, string skillId, IReadOnlyList<Position> targets, AreaRotation rotation = AreaRotation.R0)
        {
            return SubmitAsActor(new UseSkillMessage { UnitId = caster.Id, SkillId = skillId, Targets = targets.ToList(), Rotation = rotation });
        }

        public bool TryEndTurn()
        {
            return SubmitAsActor(new EndTurnMessage());
        }

        /// <summary>봇이 고른 행동을 사람 입력과 같은 명령으로 보낸다. 요청 팀은 행동의 팀이다.</summary>
        public bool TrySubmitBotAction(BotAction action)
        {
            switch (action.Kind)
            {
                case BotActionKind.Move:
                    return Submit(action.Team, new MoveMessage { UnitId = action.UnitId, Destination = action.Cell });
                case BotActionKind.Attack:
                    return Submit(action.Team, new AttackMessage { UnitId = action.UnitId, TargetUnitId = action.TargetUnitId });
                case BotActionKind.AttackObstacle:
                    return Submit(action.Team, new AttackObstacleMessage { UnitId = action.UnitId, Target = action.Cell });
                case BotActionKind.UseSkill:
                    return Submit(action.Team, new UseSkillMessage
                    {
                        UnitId = action.UnitId, SkillId = action.SkillId, Targets = action.Targets.ToList(), Rotation = action.Rotation,
                    });
                case BotActionKind.EndTurn:
                    return Submit(action.Team, new EndTurnMessage());
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action.Kind, null);
            }
        }

        /// <summary>
        /// 명령을 지금 경기 방식의 진행 쪽으로 보낸다(턴 번호는 보이는 경기의 것). 로컬은 바로 실행해 성공 여부를 돌려준다.
        /// 온라인은 서버로 보내고 true 를 돌려준다(결과는 나중에 온다: 실패는 Rejected, 성공은 Updated).
        /// 보이는 경기가 없으면 보내지 않는다.
        /// </summary>
        public bool Submit(Team team, CommandMessage command)
        {
            if (Game == null)
                return false;

            command.TurnNumber = Game.State.TurnNumber;
            IMatchChannel channel = IsOnline ? (IMatchChannel)Online : _local;
            return channel != null && channel.Submit(team, command);
        }

        /// <summary>사람 입력의 요청 팀으로 보낸다: 로컬은 현재 턴의 팀, 온라인은 내 팀(서버가 연결 기준으로 다시 정한다).</summary>
        private bool SubmitAsActor(CommandMessage command)
        {
            if (Game == null)
                return false;

            Team team = IsOnline && LocalTeam.HasValue ? LocalTeam.Value : Game.State.CurrentTeam;
            return Submit(team, command);
        }

        #endregion
    }
}
