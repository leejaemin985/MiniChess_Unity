using System.Collections.Generic;
using System.Linq;
using MiniChess.Protocol;
using MiniChess.Protocol.Accounts;
using MiniChess.Protocol.Connection;

namespace MiniChess.Client.Network
{
    // 화면 안내 문구(연결이 닫힌 이유, 연결 오류)와 로그용 메시지 요약.
    public sealed partial class OnlineMatchClient
    {
        /// <summary>
        /// 연결이 닫혔을 때 띄울 안내. 끝난 경기의 인게임 연결을 서버가 닫은 것이면 null.
        /// 닫히기 전에 받은 서버 오류(거절, 무효 처리의 이유)가 있으면 그것을 띄운다(안내 칸은 하나라 "끊겼습니다"를 띄우면 이유가 덮인다).
        /// </summary>
        private string CloseNotice(IServerConnection connection)
        {
            if (IsMatchOver && _entry != null)
                return null;
            if (_errorSinceLastState != null)
                return _errorSinceLastState;

            return connection.CloseReason != null ? $"서버 연결 실패: {connection.CloseReason}" : "서버 연결이 끊겼습니다";
        }

        /// <summary>연결 오류를 화면에 띄울 문구로 바꾼다(코드 기준).</summary>
        private string ErrorText(ErrorMessage error)
        {
            switch (error.Code)
            {
                case ConnectionErrors.UpdateRequired: return "게임 버전이 서버와 다릅니다. 최신 버전으로 업데이트하세요";
                case ConnectionErrors.ServerFull: return "서버가 가득 찼습니다. 잠시 후 다시 시도하세요";
                case ConnectionErrors.TooManyConnections: return "같은 곳에서 접속한 연결이 너무 많습니다. 잠시 후 다시 시도하세요";
                case ConnectionErrors.Maintenance:
                    return LocalTeam.HasValue && IsInGame ? "서버 점검으로 경기가 무효 처리되었습니다" : "서버 점검 중입니다. 잠시 후 다시 접속하세요";
                case ConnectionErrors.LoginRequired: return AccountClient.FailureText(401, AccountErrors.LoginRequired);
                case ConnectionErrors.LoggedInElsewhere: return AccountClient.FailureText(401, AccountErrors.LoggedInElsewhere);
                case ConnectionErrors.RoomNotFound:
                    // 방으로 돌아갈 때 거절되면 돌아오는 시간이 지나 자리가 비워졌거나 방이 사라진 것이다. 경기 다시 들어가기면 그사이 경기가 끝난 것이다.
                    if (_returningToRoom)
                        return "대기방이 사라졌습니다. 다시 접속하세요";
                    return _join?.Mode == MatchMode.Rejoin ? "진행 중이던 경기가 이미 끝났습니다" : "방을 찾을 수 없습니다. 방 Id 를 확인하세요";
                case ConnectionErrors.RoomFull: return "방이 가득 찼거나 경기 중입니다";
                case ConnectionErrors.EntryDenied:
                    // 재접속 때 거절되면 끊긴 사이 경기가 끝나 세션이 없어진 것이다.
                    return IsReconnecting ? "연결이 끊긴 사이 경기가 끝났습니다" : "경기에 입장하지 못했습니다. 다시 접속하세요";
                case ConnectionErrors.MatchCancelled: return "상대가 입장하지 않아 경기가 취소되었습니다";
                case ConnectionErrors.MatchAborted: return "서버 오류로 경기가 무효 처리되었습니다";
                case ConnectionErrors.InvalidMessage: return "서버가 요청을 처리하지 못했습니다";
                default: return $"알 수 없는 오류입니다 ({error.Code})";
            }
        }

        /// <summary>로그용 한 줄 요약.</summary>
        private static string Describe(ServerMessage message)
        {
            switch (message)
            {
                case null: return "(해석할 수 없는 메시지)";
                case RoomStateMessage room: // 방 토큰은 남기지 않는다
                    return $"RoomState: {room.RoomId}, you #{room.YourIndex}, "
                        + string.Join(" / ", (room.Members ?? new List<RoomMember>()).Select(m => $"{m.Nickname}{(m.Ready ? " ready" : "")}{(m.InRoom ? "" : " away")}"));
                case GameAssignedMessage assigned: return $"GameAssigned: session {assigned.SessionId}"; // 좌석 토큰은 남기지 않는다
                case MatchStartedMessage started: return $"MatchStarted: {started.YourTeam}";
                case CommandResultMessage result: return $"CommandResult #{result.RequestId}: {(result.Success ? "ok" : result.Reason)}";
                case StateUpdateMessage update:
                    return $"StateUpdate ({(update.Snapshot != null ? $"full, turn {update.Snapshot.TurnNumber}" : "changes")}): "
                        + string.Join(", ", (update.Events ?? new List<EventEnvelope>()).Select(e => e.Type));
                case OpponentConnectionMessage opponent:
                    return $"OpponentConnection: {(opponent.Connected ? "back" : $"away, {opponent.ReconnectTimeLeftMs}ms left")}";
                case ErrorMessage error: return $"Error {error.Code}";
                default: return MessageTypes.NameOf(message.GetType());
            }
        }
    }
}
