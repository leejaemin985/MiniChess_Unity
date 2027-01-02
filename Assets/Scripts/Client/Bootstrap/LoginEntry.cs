using System;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Client.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 앱의 진입점(로그인 씬 Login, 빌드 씬 목록의 맨 앞). 로그인 화면을 잇고, 아이디/비밀번호로 가입하거나 로그인하면(기본 서버 NetworkSettings.ServerUrl.
    /// 로비와 경기도 이 서버에 들어간다) 로그인한 것을 LoginProfile 에 넘긴 뒤 경기 씬(GameSession 이 있는 Battle)을 불러와 로그인 씬과 바꾼다. 불러오는 동안 로그인 화면은 그대로 보인다.
    /// 로그인했는데 이 계정의 경기가 진행 중이면(다른 곳에서 하던 경기, 앱을 껐다 켬) 진행 중인 경기 알림을 띄운다.
    /// 확인을 누르면 경기 씬에서 그 경기에 바로 다시 들어가고(LoginProfile.RejoinMatch), 닫기나 X 를 누르면 앱을 끈다.
    /// 연습하기를 누르면 로그인하지 않고 경기 씬에서 바로 봇과 둔다(LoginProfile.Practice. 서버가 없어도 된다).
    /// 경기 씬에서 로그인 만료 등으로 돌아왔으면 그 안내(LoginProfile.Notice)를 띄운다.
    /// 에디터에서 경기 씬으로 바로 플레이하면 로그인을 건너뛰고 마지막 닉네임의 게스트 계정으로 들어간다.
    /// </summary>
    public class LoginEntry : MonoBehaviour
    {
        [SerializeField] private LoginScreenView loginScreen;
        [Tooltip("로그인하면 불러올 경기 씬 이름(빌드 씬 목록에 있어야 한다).")]
        [SerializeField] private string battleScene = "Battle";
        [Tooltip("계정 API 요청과 답의 요약을 로그에 남길지(비밀번호와 토큰은 남기지 않는다).")]
        [SerializeField] private bool logNetwork;

        /// <summary>계정 API 의 HTTP 요청. 씬을 떠날 때 보내는 중인 요청을 그만둔다.</summary>
        private readonly UnityHttpTransport _http = new UnityHttpTransport();
        private AccountClient _account;

        private void Start()
        {
            _account = new AccountClient(() => logNetwork, UnityClientLog.Instance, () => Time.realtimeSinceStartup, _http, new PlayerPrefsGuestKeys());
            loginScreen.Bind();
            loginScreen.LogInRequested += (loginId, password) => Submit(loginId, password, _account.LogInWithPassword);
            loginScreen.SignUpRequested += (loginId, password) => Submit(loginId, password, _account.SignUpWithPassword);
            loginScreen.PracticeRequested += StartPractice;
            loginScreen.MatchInProgress.Confirmed += () => LoadBattle(rejoin: true);
            loginScreen.MatchInProgress.Dismissed += Quit;

            if (LoginProfile.Notice != null)
            {
                loginScreen.ShowMessage(LoginProfile.Notice);
                LoginProfile.Notice = null;
            }
        }

        private void OnDestroy()
        {
            _account?.Cancel();
            _http.Dispose();
        }

        /// <summary>
        /// 로그인(또는 가입)을 보내고 답을 기다리는 동안 화면을 막는다. 실패하면 안내를 띄우고 다시 입력하게 한다.
        /// 로그인했으면 경기 씬으로 간다. 이 계정의 경기가 진행 중이면 먼저 알림 창으로 들어갈지 묻는다(그동안 로그인 화면은 막아 둔다).
        /// </summary>
        private void Submit(string loginId, string password, Action<string, string, string, Action<string>> send)
        {
            loginScreen.SetBusy(true);
            send(NetworkSettings.ServerUrl, loginId, password, error =>
            {
                if (error != null)
                {
                    loginScreen.SetBusy(false);
                    loginScreen.ShowMessage(error);
                    return;
                }

                LoginProfile.Session = _account.Session;
                LoginProfile.Nickname = _account.Profile.Nickname;
                if (_account.RejoinTimeLeft.HasValue)
                    loginScreen.MatchInProgress.Show(() => _account.RejoinTimeLeft);
                else
                    LoadBattle(rejoin: false);
            });
        }

        /// <summary>서버 없이 봇과 두는 경기를 바로 시작한다. 경기 씬을 불러오는 동안 화면을 막는다.</summary>
        private void StartPractice()
        {
            loginScreen.SetBusy(true);
            LoginProfile.Session = null;
            LoginProfile.Practice = true;
            LoadBattle(rejoin: false);
        }

        /// <summary>경기 씬을 불러온다. rejoin 이면 경기 씬이 시작하자마자 진행 중인 경기에 다시 들어간다.</summary>
        private void LoadBattle(bool rejoin)
        {
            LoginProfile.RejoinMatch = rejoin;
            SceneManager.LoadSceneAsync(battleScene);
        }

        /// <summary>
        /// 진행 중인 경기 알림을 닫았다(들어가지 않는다): 앱을 끈다. 에디터는 플레이를 멈춘다.
        /// 웹은 페이지가 스스로 탭을 닫을 수 없으므로 로그인한 것을 버리고 로그인 화면을 다시 쓰게 한다.
        /// 비운 좌석은 서버의 재접속 유예가 지나 끊김으로 진다.
        /// </summary>
        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
            LoginProfile.Session = null;
            loginScreen.SetBusy(false);
#else
            Application.Quit();
#endif
        }
    }
}
