using MiniChess.Client.Network;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 설정(위쪽 톱니, 개발용): 닉네임(보기만), 서버 주소, 로컬 플레이, 로컬 경기 설정.
    // 아이디/비밀번호로 로그인했으면 서버 주소는 로그인한 서버(GameSession.LoginServerUrl)를 보이기만 한다(토큰은 그 서버에서만 쓴다).
    // 게스트면(에디터에서 경기 씬을 바로 실행) 서버 주소를 기기에 기억하고, 비워 두면 기본 서버(GameSession.DefaultServerUrl)다.
    // 웹 빌드는 페이지 주소의 ?server= 가 있으면 그것을 쓴다.
    // 대기방에서는 서버 주소와 로컬 플레이를 막는다(방에서 나가야 바꿀 수 있다). 닫으면 방 목록을 그 서버에서 다시 받는다.
    public partial class LobbyScreenView
    {
        private const string ServerPrefKey = "MiniChess.ServerAddress";

        /// <summary>설정의 서버 주소. 비어 있으면 GameSession 이 기본 서버를 쓴다. 아이디로 로그인했으면 GameSession 이 이 값 대신 로그인한 서버를 쓴다.</summary>
        private string ServerAddressSetting => serverInput.text.Trim();

        /// <summary>아이디/비밀번호로 로그인해 서버 주소를 바꿀 수 없는지.</summary>
        private bool ServerLocked => _session.LoginServerUrl != null;

        private void BindSettings()
        {
            string pageServer = ServerConnection.GetPageQueryParam("server");
            serverInput.text = ServerLocked ? _session.LoginServerUrl
                : !string.IsNullOrEmpty(pageServer) ? pageServer : PlayerPrefs.GetString(ServerPrefKey, string.Empty);
            settingsNickname.text = _nickname;

            foreach (Button close in settingsCloseButtons)
                close.onClick.AddListener(CloseSettings);
            localPlayButton.onClick.AddListener(OnLocalPlayClicked);
            localSettingsButton.gameObject.SetActive(_openLocalSettings != null);
            localSettingsButton.onClick.AddListener(() => _openLocalSettings?.Invoke());
            settingsPanel.SetActive(false);
        }

        private void OpenSettings()
        {
            serverInput.interactable = !InRoom && !ServerLocked;
            localPlayButton.interactable = !InRoom;
            settingsPanel.SetActive(true);
        }

        private void CloseSettings()
        {
            settingsPanel.SetActive(false);
            if (InRoom)
                return;

            if (!ServerLocked)
            {
                PlayerPrefs.SetString(ServerPrefKey, ServerAddressSetting);
                PlayerPrefs.Save();
            }

            FetchRooms();
        }

        private void OnLocalPlayClicked()
        {
            settingsPanel.SetActive(false);
            _session.StartLocal();
        }
    }
}
