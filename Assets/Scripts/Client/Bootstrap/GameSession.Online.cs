using System;
using MiniChess.Client.Network;
using MiniChess.Client.UI;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Turns;
using MiniChess.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiniChess.Client.Bootstrap
{
    // 온라인: 로비의 서버 주소와 닉네임으로 로그인해 대기방에 들어가기, 방 목록, 준비, 방으로 돌아가기, 로비로 돌아가기, 경기 시작과 연결 끊김 알림, 로그인 씬으로 돌아가기.
    // 로그인 씬에서 아이디/비밀번호로 로그인했으면 그 서버(LoginServerUrl)에만 들어가고, 그 로그인이 끝나면(NeedsLogin) 로그인 씬으로 돌려보낸다.
    // 로그인 씬의 진행 중인 경기 알림에서 확인을 눌렀으면 시작하자마자 그 경기에 다시 들어간다(RejoinIfAsked).
    public partial class GameSession
    {
        /// <summary>아이디/비밀번호로 로그인한 서버의 로비 주소. 로비의 서버 주소 설정 대신 이 서버를 쓴다. 게스트면 null.</summary>
        public string LoginServerUrl => _match.Online.Account.Session?.LobbyUrl;

        /// <summary>
        /// 서버 주소로 로그인하고 접속해 온라인 경기를 시작한다. "IP:포트"(예: 192.168.100.23:5055) 또는 "IP"(포트는 기본 서버의 것).
        /// 경로와 스킴은 기본 서버(NetworkSettings.ServerUrl)를 따른다. "ws://" / "wss://" 로 시작하는 전체 주소(예: 터널 주소)는 그대로 쓴다.
        /// 비어 있으면 기본 서버.
        /// mode: 빠른 입장, 방 만들기, 방 입장(roomId 의 방).
        /// nickname: 그 서버의 게스트 계정 닉네임(Nicknames 규칙). 계정이 없으면 이 닉네임으로 만들고, 계정 닉네임과 다르면 바꾼다.
        /// </summary>
        public void StartOnline(string address, string nickname, MatchMode mode, string roomId = null)
        {
            // 주소를 만드는 기준은 늘 기본 서버다(입력한 전체 주소를 기준으로 삼으면 다음 "IP:포트" 입력이 그 스킴과 경로를 물려받는다).
            if (!_match.TryPrepareOnline(NetworkSettings.ServerUrl, OrDefaultServer(address), nickname, mode, roomId, out string error))
            {
                ReportFailure(error);
                return;
            }

            online = true;
            IsModeChosen = true;
            StartNewGame();
        }

        /// <summary>
        /// 서버 주소(StartOnline 과 같은 형식, 비어 있으면 기본 서버)의 방 목록을 받아 done 에 넘긴다. 실패하면 이유를 안내하고 null 을 넘긴다.
        /// 앞서 받던 목록은 버린다(그 done 은 불리지 않는다). 고른 방에는 StartOnline 의 방 입장으로 들어간다.
        /// 그 서버의 게시된 콘텐츠도 함께 새로 받는다(ContentClient. 로비가 보일 때마다 최신이 된다).
        /// </summary>
        public void FetchRoomList(string address, Action<RoomListResponse> done)
        {
            address = OrDefaultServer(address);
            if (!ServerAddress.TryResolve(NetworkSettings.ServerUrl, address, out string url))
            {
                ReportFailure(ServerAddress.FormatErrorText(address));
                done(null);
                return;
            }

            _release.Refresh(url);
            _roomList.Fetch(url, (list, error) =>
            {
                if (error != null)
                    ReportFailure(error);
                done(list);
            });
        }

        /// <summary>받던 방 목록을 그만둔다(그 done 은 불리지 않는다).</summary>
        public void CancelRoomList()
        {
            _roomList.Cancel();
        }

        /// <summary>온라인 연결과 받던 방 목록을 그만두고 로그아웃한 뒤 로그인 씬으로 돌아간다(로비의 뒤로 가기).</summary>
        public void ReturnToLogin()
        {
            _roomList.Cancel();
            _match.LeaveOnline();
            LoginProfile.Session = null;
            LoginProfile.Practice = false;
            SceneManager.LoadScene(loginScene);
        }

        /// <summary>들어갈 서버: 아이디/비밀번호로 로그인했으면 그 서버, 아니면 입력한 주소(비어 있으면 기본 서버 NetworkSettings.ServerUrl).</summary>
        private string OrDefaultServer(string address)
        {
            string loginServer = LoginServerUrl;
            if (loginServer != null)
                return loginServer;
            return string.IsNullOrWhiteSpace(address) ? NetworkSettings.ServerUrl : address.Trim();
        }

        /// <summary>
        /// 아이디/비밀번호 로그인이 끝났으면(토큰 만료, 서버가 거절, 다른 곳에서 로그인) 안내를 들고 로그인 씬으로 돌아가 다시 로그인하게 한다. 돌아가면 true.
        /// </summary>
        private bool ReturnToLoginIfExpired(string message)
        {
            if (!_match.Online.Account.NeedsLogin)
                return false;

            LoginProfile.Notice = message;
            ReturnToLogin();
            return true;
        }

        /// <summary>
        /// 로그인 씬의 진행 중인 경기 알림에서 확인을 눌렀으면(LoginProfile.RejoinMatch) 로그인한 서버의 그 경기에 다시 들어간다(MatchMode.Rejoin). 한 번만 한다.
        /// 그사이 경기가 끝났으면 서버가 거절하고, 그 안내와 함께 로비(방 목록)가 보인다.
        /// </summary>
        private void RejoinIfAsked()
        {
            if (!LoginProfile.RejoinMatch)
                return;

            LoginProfile.RejoinMatch = false;
            StartOnline(null, LoginProfile.Nickname, MatchMode.Rejoin);
        }

        /// <summary>대기방에서 나가(또는 로그인이나 들어가기를 그만두고) 접속 화면으로 돌아간다. 연결을 끊으면 서버가 그 자리를 비운다.</summary>
        public void CancelOnline()
        {
            _match.LeaveOnline();
            StatusChanged?.Invoke();
        }

        /// <summary>대기방에서 준비하거나 준비를 푼다. 두 사람이 모두 준비하면 서버가 경기를 시작한다.</summary>
        public void SetReady(bool ready)
        {
            _match.Online.SetReady(ready);
        }

        /// <summary>
        /// 끝난 온라인 경기의 결과 화면을 닫고 대기방 화면으로 간다. 대기방 연결은 경기가 끝날 때 이미 다시 이었다(OnlineMatchClient).
        /// 방으로 돌아가지 못했으면 접속 화면이 보인다.
        /// </summary>
        public void ShowRoom()
        {
            ClearMatchView();
            StateChanged?.Invoke();
        }

        /// <summary>
        /// 끝난 경기의 결과 화면을 닫고 로비(방 목록)로 간다. 온라인이면 다시 이은 대기방에서도 나간다. 경기 방식은 로비에서 다시 고른다.
        /// 연습(LoginProfile.Practice)이면 로비가 없으므로 로그인 씬으로 돌아간다.
        /// </summary>
        public void ReturnToLobby()
        {
            if (LoginProfile.Practice)
            {
                ReturnToLogin();
                return;
            }

            _match.LeaveOnline();
            online = false;
            IsModeChosen = false;
            ClearMatchView();
            StateChanged?.Invoke();
        }

        /// <summary>그 서버에 로그인한 뒤 접속해 고른 방식대로 대기방에 들어간다(MatchSession.ConnectLobby). 이전 경기 화면과 로컬 경기는 버린다.</summary>
        private void Connect()
        {
            _match.Online.Reset();
            ClearMatchView();
            StateChanged?.Invoke();
            _match.ConnectLobby(NetworkSettings.ServerUrl);
            // 로그인하는 동안도 연결이 있는 것으로 보인다(HasConnection). 접속 화면이 들어가는 중으로 바뀌게 알린다.
            StatusChanged?.Invoke();
        }

        /// <summary>보이던 경기 화면(온라인 경기, 로컬 경기)과 기다리던 경기 시작을 버린다.</summary>
        private void ClearMatchView()
        {
            ClearPending();
            Selection.Deselect();
            // 남은 연출이 끝나며 이전 경기 화면을 다시 걸지 않게(ApplyView) 버린다.
            screen.ClearPresentation();
            _match.Clear();
        }

        private void OnOnlineMatchStarted(GameController game, Team team)
        {
            BalanceText.Use(_match.Online.MatchBalance);
            BeginGame(game);
            string opponent = _match.Online.PlayerOf(TurnSystem.GetOpponent(team))?.Nickname ?? "상대";
            ReportFailure($"경기 시작: {opponent} 님과 대전 ({TeamText.Name(team)})");
        }

        /// <summary>
        /// 대기방에 들어가기 전의 로그인이 끝났다. 실패면 이유를 띄운다(접속하지 않았으므로 접속 화면이 다시 보인다).
        /// 아이디/비밀번호 로그인이 끝나서 실패했으면 로그인 씬으로 돌아간다.
        /// </summary>
        private void OnLoginFinished(string error)
        {
            if (error != null && ReturnToLoginIfExpired(error))
                return;
            if (error != null)
                ReportFailure(error);
            StatusChanged?.Invoke();
        }

        /// <summary>
        /// 서버 연결이 끊겼다. 경기가 끝나 닫힌 것이면 안내(message) 없이 화면만 갱신한다.
        /// 아이디/비밀번호 로그인이 끝나서 닫혔으면(대기방 참가가 LoginRequired 로 거절됨, 다른 곳에서 로그인해 대기방이나 경기에서 LoggedInElsewhere) 로그인 씬으로 돌아간다.
        /// </summary>
        private void OnOnlineClosed(string message)
        {
            if (message != null && ReturnToLoginIfExpired(message))
                return;
            if (message != null)
            {
                // 자원을 받는 사이 경기가 끊겼으면 받은 뒤에 그 경기를 열지 않는다.
                if (Game == null)
                    ClearPending();
                ReportFailure(message);
            }

            StatusChanged?.Invoke();
        }
    }
}
