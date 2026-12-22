using System;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 경기 씬의 로비(프리팹 Resources/UI/LobbyScreen). 위쪽 바(뒤로 가기, 문양과 워드마크, 설정 톱니) 아래에 두 화면 중 하나가 보인다.
    ///   - 방 목록(부분 파일 LobbyScreenView.RoomList): 서버의 방 목록, 방 Id 검색과 입장 가능만 보기, 줄을 펼쳐 입장, 방 만들기, 빠른 입장.
    ///     뒤로 가기(또는 Escape, 안드로이드 뒤로 가기 키)는 로그인 씬으로 돌아간다.
    ///   - 대기방(부분 파일 LobbyScreenView.Room): 방 제목과 인원, 맵 그림과 경기 방식, 두 자리(초상화는 아직 비운다), 안내, 준비/준비 취소. 뒤로 가기는 방에서 나간다.
    ///   - 설정(부분 파일 LobbyScreenView.Settings): 개발용. 서버 주소, 로컬 플레이, 로컬 경기 설정.
    /// 닉네임은 로그인한 계정의 닉네임(LoginProfile.Nickname. 처음에는 아이디)이다. 서버에 방 제목, 방장 닉네임, 잠금, 맵 선택, 채팅이 아직 없어
    /// 방 제목은 방 Id 이고 모든 방이 같은 맵이다(맵 그림은 시안에서 자른 임시 그림).
    /// 경기 방식을 고르기 전, 온라인에서 경기 화면이 없을 때, 온라인 연결이 끊겨 진행 중인 경기가 없을 때 보인다.
    /// 배치는 프리팹이 정하고, 이 컴포넌트는 동작만 잇는다.
    /// </summary>
    public partial class LobbyScreenView : MonoBehaviour
    {
        public const string ResourcePath = "UI/LobbyScreen";

        [Tooltip("보이고 숨길 묶음(캔버스 아래 화면 전체).")]
        [SerializeField] private GameObject screen;

        [Header("Header")]
        [SerializeField] private Button backButton;
        [SerializeField] private Button settingsButton;

        [Header("Map")]
        [Tooltip("방 목록 펼침과 대기방 위쪽의 맵 그림. 서버에 맵 선택이 없어 모든 방이 같다.")]
        [SerializeField] private Sprite mapSprite;

        [Header("Room List")]
        [SerializeField] private GameObject listScreen;
        [SerializeField] private Button refreshButton;
        [SerializeField] private TMP_InputField searchInput;
        [SerializeField] private Toggle enterableToggle;
        [Tooltip("방 목록 줄의 틀(꺼 둔다). 방 수만큼 복제해 같은 부모 아래에 둔다.")]
        [SerializeField] private RoomRowView rowTemplate;
        [Tooltip("불러오는 중, 빈 목록 같은 안내(목록 자리 가운데).")]
        [SerializeField] private TextMeshProUGUI listStatus;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private Button quickEntryButton;

        [Header("Room")]
        [SerializeField] private GameObject roomScreen;
        [SerializeField] private TextMeshProUGUI roomTitle;
        [SerializeField] private TextMeshProUGUI roomCount;
        [SerializeField] private CoverImage roomMap;
        [SerializeField] private TextMeshProUGUI matchSummary;
        [SerializeField] private RoomSeatView[] seats = new RoomSeatView[0];
        [SerializeField] private TextMeshProUGUI roomStatus;
        [SerializeField] private Button readyButton;
        [SerializeField] private TextMeshProUGUI readyLabel;
        [Tooltip("준비 버튼의 금색 채움. 준비하면 꺼서 테두리만 남긴다(준비 취소).")]
        [SerializeField] private Image readyFill;
        [Tooltip("준비 버튼 글자 색(채움 위, 테두리만일 때).")]
        [SerializeField] private Color readyLabelColor = new Color(0.12f, 0.11f, 0.11f);
        [SerializeField] private Color cancelLabelColor = new Color(0.92f, 0.75f, 0.42f);

        [Header("Settings")]
        [SerializeField] private GameObject settingsPanel;
        [Tooltip("설정 닫기(닫기 버튼, 바깥 어두운 곳).")]
        [SerializeField] private Button[] settingsCloseButtons = new Button[0];
        [SerializeField] private TextMeshProUGUI settingsNickname;
        [SerializeField] private TMP_InputField serverInput;
        [SerializeField] private Button localPlayButton;
        [SerializeField] private Button localSettingsButton;

        private GameSession _session;
        private Action _openLocalSettings;
        private string _nickname;

        /// <param name="openLocalSettings">로컬 경기 설정 창을 여는 동작. 비우면 설정의 로컬 경기 설정 버튼을 숨긴다.</param>
        public void Bind(GameSession session, Action openLocalSettings)
        {
            _session = session;
            _openLocalSettings = openLocalSettings;
            _nickname = LoginProfile.Nickname;

            KoreanFont.ApplyToDefaultTexts(gameObject);
            backButton.onClick.AddListener(OnBackClicked);
            settingsButton.onClick.AddListener(OpenSettings);
            BindRoomList();
            BindRoom();
            BindSettings();

            _session.StateChanged += Refresh;
            _session.StatusChanged += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session == null)
                return;

            _session.StateChanged -= Refresh;
            _session.StatusChanged -= Refresh;
        }

        private void Update()
        {
            if (!screen.activeSelf || !Input.GetKeyDown(KeyCode.Escape))
                return;

            if (settingsPanel.activeSelf)
                CloseSettings();
            else
                OnBackClicked();
        }

        /// <summary>대기방에 있다(들어가는 중 포함). 아니면 방 목록 화면이다.</summary>
        private bool InRoom => _session.IsInLobby;

        /// <summary>
        /// 보일 때(방식을 고르기 전, 온라인에서 경기 화면이 없을 때, 연결이 끊겨 진행 중인 경기가 없을 때) 대기방이면 대기방, 아니면 방 목록을 보인다.
        /// 경기가 끝났는지는 서버에서 받은 기준(IsMatchOver)으로 본다. 경기가 끝나면 서버가 바로 연결을 닫는데,
        /// 화면은 마지막 행동 연출이 끝날 때까지 이전 상태라 State 로 보면 그 사이에 로비가 잠깐 뜬다.
        /// 끝난 경기의 결과 화면에서는 숨기고, 결과 화면을 닫으면(GameSession.ShowRoom) 대기방이 보인다.
        /// 방 목록은 그 화면이 새로 보일 때마다 다시 받는다.
        /// </summary>
        private void Refresh()
        {
            bool noGame = _session.IsOnline && _session.State == null;
            bool disconnected = _session.IsOnline && !_session.HasConnection && !_session.IsMatchOver;
            bool visible = !_session.IsModeChosen || disconnected || noGame;
            bool listing = visible && !InRoom;

            screen.SetActive(visible);
            listScreen.SetActive(listing);
            roomScreen.SetActive(visible && InRoom);
            if (!visible)
                settingsPanel.SetActive(false);

            bool listShown = listing && !_listVisible;
            _listVisible = listing;
            if (listShown)
                FetchRooms();
            else if (listing)
                RefreshList();
            if (visible && InRoom)
                RefreshRoom();
        }

        private void OnBackClicked()
        {
            if (InRoom)
                _session.CancelOnline();
            else
                _session.ReturnToLogin();
        }
    }
}
