using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.Snapshots;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    // 경기: 명령 보내기와 결과 기다리기, 경기 시작, 상태 갱신(차이 적용), 턴 마감, 스냅샷 복원.
    public sealed partial class OnlineMatchClient
    {
        /// <summary>명령을 서버로 보낸다. 보냈으면 true(결과는 나중에 Updated/Rejected 로 온다). 보낼 수 없으면 안내를 띄우고 false.</summary>
        public bool Submit(Team team, CommandMessage command)
        {
            if (IsReconnecting)
            {
                Notice?.Invoke("서버에 다시 접속하는 중입니다");
                return false;
            }
            if (_connection == null || _connection.IsClosed)
            {
                Notice?.Invoke("서버에 연결되어 있지 않습니다");
                return false;
            }
            if (_pendingCommand != null && !(_pendingCommand is SurrenderMessage) && command is SurrenderMessage surrender)
            {
                _queuedSurrender = surrender;
                return true;
            }
            if (_pendingCommand != null)
            {
                Notice?.Invoke("이전 요청을 처리하는 중입니다");
                return false;
            }

            command.RequestId = ++_lastRequestId;
            _pendingCommand = command;
            _pendingSince = _clock();
            Log($"=> {MessageTypes.NameOf(command.GetType())} #{command.RequestId} ({team}, turn {command.TurnNumber})");
            _ = _connection.SendAsync(command);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 경기 시작, 또는 같은 경기에 다시 들어갔다(재접속, 앱 복귀). 다시 들어간 것이면 경기를 새로 열지 않고
        /// 지금 상태로 화면만 맞춘다(Updated, 이벤트 없음). 끊긴 사이의 일은 연출 없이 상태로만 반영된다.
        /// </summary>
        private void OnMatchStarted(MatchStartedMessage started)
        {
            GameController game = Restore(started.Snapshot);
            if (game == null)
                return;

            _snapshots.Reset(started.Snapshot);
            bool resumed = LocalTeam.HasValue;
            _staleConnection?.Dispose();
            _staleConnection = null;
            IsReconnecting = false;
            SetTurnDeadline(started.TurnTimeLeftMs);
            _errorSinceLastState = null;
            LocalTeam = started.YourTeam;
            _players = started.Players ?? new List<MatchPlayer>();
            IsMatchOver = game.State.IsGameOver;
            if (resumed)
            {
                Notice?.Invoke("경기에 다시 접속했습니다");
                Updated?.Invoke(game, Array.Empty<GameEvent>());
            }
            else
            {
                MatchStarted?.Invoke(game, started.YourTeam);
            }

            Changed?.Invoke();
        }

        private void OnCommandResult(CommandResultMessage result)
        {
            if (_pendingCommand == null || result.RequestId != _pendingCommand.RequestId)
                return;

            CommandMessage command = _pendingCommand;
            _pendingCommand = null;
            if (!result.Success)
                Rejected?.Invoke(command, result.Reason);
            SendQueuedSurrender();
            Changed?.Invoke();
        }

        /// <summary>앞 명령을 기다리는 동안 누른 기권이 있으면 보낸다. 그사이 경기가 끝났으면 버린다.</summary>
        private void SendQueuedSurrender()
        {
            SurrenderMessage surrender = _queuedSurrender;
            _queuedSurrender = null;
            if (surrender != null && !IsMatchOver && LocalTeam.HasValue)
                Submit(LocalTeam.Value, surrender);
        }

        /// <summary>
        /// 서버의 상태 변화: 받은 차이를 마지막 상태에 적용한 스냅샷(재동기화의 답이면 전체)으로 경기를 새로 만들어 이벤트와 함께 넘긴다.
        /// 적용한 상태가 서버의 해시와 다르면 전체 상태를 한 번 다시 요청하고, 그것이 올 때까지의 상태 변화는 버린다(그동안의 일은 연출 없이 상태로만 반영된다).
        /// </summary>
        private void OnStateUpdate(StateUpdateMessage update)
        {
            GameSnapshot snapshot = _snapshots.Receive(update, out bool resync);
            if (snapshot == null)
            {
                if (resync)
                {
                    _log.Warning("[OnlineMatchClient] 받은 상태가 서버와 어긋나 전체 상태를 다시 요청합니다");
                    _ = _connection?.SendAsync(new ResyncMessage());
                }

                return;
            }

            GameController game = Restore(snapshot);
            if (game == null)
                return;

            List<GameEvent> events = (update.Events ?? new List<EventEnvelope>())
                .Select(ProtocolJson.ReadEvent)
                .Where(gameEvent => gameEvent != null)
                .ToList();

            SetTurnDeadline(update.TurnTimeLeftMs);
            _errorSinceLastState = null;
            IsMatchOver = game.State.IsGameOver;
            Updated?.Invoke(game, events);

            // 무효 처리(Aborted)의 이유(서버 오류, 서버 점검)는 서버가 이어서 오류 코드로 보낸다(ErrorText).
            foreach (GameEndedEvent ended in events.OfType<GameEndedEvent>())
            {
                if (ended.Reason == GameEndReason.Disconnect && ended.Winner == LocalTeam)
                    Notice?.Invoke("상대의 연결이 끊겼습니다");
                else if (ended.Reason == GameEndReason.Disconnect && ended.Winner == null)
                    Notice?.Invoke("전투 시작 전에 상대의 연결이 끊겨 승패 없이 끝났습니다");
                else if (ended.Reason == GameEndReason.Surrender && ended.Winner == LocalTeam)
                    Notice?.Invoke("상대가 기권했습니다");
            }
        }

        private void SetTurnDeadline(int? turnTimeLeftMs)
        {
            _turnDeadline = turnTimeLeftMs.HasValue ? _clock() + turnTimeLeftMs.Value / 1000f : (float?)null;
        }

        /// <summary>
        /// 서버 스냅샷으로 경기를 만든다(표시/조회 전용). 만들 수 없으면 화면이 서버와 어긋난 채 멈추므로,
        /// 연결을 끊고 안내를 띄운 뒤 null 을 돌려준다.
        /// </summary>
        private GameController Restore(GameSnapshot snapshot)
        {
            try
            {
                _viewConfig = _viewConfig ?? OnlineMatch.CreateConfig();
                return OnlineMatch.Restore(_viewConfig, snapshot);
            }
            catch (Exception e)
            {
                _log.Error($"[OnlineMatchClient] 서버 상태를 복원할 수 없음: {e}");
                DropConnection("서버 상태를 화면에 옮기지 못했습니다. 다시 접속하세요");
                return null;
            }
        }
    }
}
