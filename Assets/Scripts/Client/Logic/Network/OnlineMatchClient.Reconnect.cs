using System;
using System.Linq;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    // 재접속: 경기 중 끊기거나 앱이 오래 멈췄다 돌아오면 같은 좌석 토큰으로 다시 들어간다.
    public sealed partial class OnlineMatchClient
    {
        /// <summary>
        /// 재접속을 그만두는 시간(초). 서버의 재접속 유예(운영 설정)보다 넉넉히 잡는다.
        /// 서버가 끊김을 늦게 알아챌 수 있고, 그 전에 경기가 끝났으면 서버가 입장을 거절(EntryDenied)해 일찍 끝난다.
        /// </summary>
        private const float ReconnectWindowSeconds = 30f;

        /// <summary>재접속 시도 사이의 간격(초). 시도가 늘면 마지막 값을 계속 쓴다.</summary>
        private static readonly float[] ReconnectDelays = { 0f, 1f, 2f, 4f, 5f };

        /// <summary>재접속을 그만두는 시각과 다음 시도 시각(_clock 기준), 시도 횟수. 재접속 중일 때만 쓴다.</summary>
        private float _reconnectUntil;
        private float _nextReconnectAt;
        private int _reconnectAttempts;

        /// <summary>앱 복귀로 새로 접속하는 동안 남겨 둔 앞 연결. 새 연결이 좌석을 넘겨받으면(경기 상태가 오면) 버린다.</summary>
        private IServerConnection _staleConnection;

        /// <summary>끊겼을 때 같은 좌석으로 다시 들어갈 수 있는지: 경기에 들어갔고, 경기가 끝나지 않았고, 서버가 닫는다고 알리지 않았다.</summary>
        private bool CanReconnect => _entry != null && !IsMatchOver && !_closedByServer;

        /// <summary>
        /// 앱이 백그라운드에서 돌아왔다. 연결 확인(Ping) 간격보다 오래 멈춰 있었으면 연결이 살아 있는지 믿을 수 없으므로 같은 좌석으로 새로 접속한다.
        /// 앞 연결은 새 연결이 좌석을 넘겨받을 때까지 남겨 둔다(먼저 닫으면 서버가 끊김으로 보고 상대에게 알린다).
        /// </summary>
        public void OnResumed(float pausedSeconds)
        {
            if (pausedSeconds < ProtocolInfo.PingIntervalSeconds || _connection == null || IsReconnecting || !CanReconnect)
                return;

            Log($"resumed after {pausedSeconds:0}s, reconnecting");
            _staleConnection?.Dispose();
            _staleConnection = _connection;
            _connection = null;
            _pendingCommand = null;
            ScheduleReconnect("서버에 다시 접속하는 중...");
        }

        /// <summary>다음 재접속 시도를 잡는다. 재접속 중이 아니었으면 시작하고 notice 를 띄운다.</summary>
        private void ScheduleReconnect(string notice)
        {
            float now = _clock();
            if (!IsReconnecting)
            {
                IsReconnecting = true;
                _reconnectAttempts = 0;
                _reconnectUntil = now + ReconnectWindowSeconds;
                Notice?.Invoke(notice);
            }

            _nextReconnectAt = now + ReconnectDelays[Math.Min(_reconnectAttempts, ReconnectDelays.Length - 1)];
            Changed?.Invoke();
        }

        /// <summary>재접속 중이면 때가 된 시도를 한다(연결이 없을 때 매 프레임). 그만둘 시간이 지났으면 연결이 끊긴 것으로 끝낸다.</summary>
        private void TickReconnect()
        {
            if (!IsReconnecting || _clock() < _nextReconnectAt)
                return;

            if (_clock() > _reconnectUntil)
            {
                Log("giving up reconnecting");
                IsReconnecting = false;
                _turnDeadline = null;
                Closed?.Invoke("서버에 다시 접속하지 못했습니다");
                return;
            }

            _reconnectAttempts++;
            _errorSinceLastState = null;
            Log($"reconnecting (attempt {_reconnectAttempts})");
            Open(_gameUri, _entry, null);
        }
    }
}
