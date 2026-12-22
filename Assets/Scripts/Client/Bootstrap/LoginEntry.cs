using MiniChess.Client.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 앱의 진입점(로그인 씬 Login, 빌드 씬 목록의 맨 앞). 로그인 화면을 잇고, 로그인하면 아이디를 기억한 뒤(LoginProfile)
    /// 경기 씬(GameSession 이 있는 Battle)을 불러와 로그인 씬과 바꾼다. 불러오는 동안 로그인 화면은 그대로 보인다.
    /// 에디터에서 경기 씬으로 바로 플레이하면 로그인을 건너뛰고 마지막 아이디를 쓴다.
    /// 실제 로그인을 붙이면 로그인 결과(계정, 토큰)를 경기 씬에 넘기는 일도 여기서 한다.
    /// </summary>
    public class LoginEntry : MonoBehaviour
    {
        [SerializeField] private LoginScreenView loginScreen;
        [Tooltip("로그인하면 불러올 경기 씬 이름(빌드 씬 목록에 있어야 한다).")]
        [SerializeField] private string battleScene = "Battle";

        private void Start()
        {
            loginScreen.Bind();
            loginScreen.LoggedIn += OnLoggedIn;
        }

        private void OnLoggedIn(string id)
        {
            LoginProfile.Nickname = id;
            SceneManager.LoadSceneAsync(battleScene);
        }
    }
}
