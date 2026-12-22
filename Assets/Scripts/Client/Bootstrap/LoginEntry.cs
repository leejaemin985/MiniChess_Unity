using System;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Client.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 앱의 진입점(로그인 씬 Login, 빌드 씬 목록의 맨 앞). 로그인 화면을 잇고, 아이디/비밀번호로 가입하거나 로그인하면(서버 LoginProfile.ServerUrl)
    /// 로그인한 것을 LoginProfile 에 넘긴 뒤 경기 씬(GameSession 이 있는 Battle)을 불러와 로그인 씬과 바꾼다. 불러오는 동안 로그인 화면은 그대로 보인다.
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

        /// <summary>로그인(또는 가입)을 보내고 답을 기다리는 동안 화면을 막는다. 실패하면 안내를 띄우고 다시 입력하게 한다.</summary>
        private void Submit(string loginId, string password, Action<string, string, string, Action<string>> send)
        {
            loginScreen.SetBusy(true);
            send(LoginProfile.ServerUrl, loginId, password, error =>
            {
                if (error != null)
                {
                    loginScreen.SetBusy(false);
                    loginScreen.ShowMessage(error);
                    return;
                }

                LoginProfile.Session = _account.Session;
                LoginProfile.Nickname = _account.Profile.Nickname;
                SceneManager.LoadSceneAsync(battleScene);
            });
        }
    }
}
