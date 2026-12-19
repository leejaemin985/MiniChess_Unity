using System;
using System.Collections.Generic;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 시작 화면의 접속 패널(프리팹 Resources/UI/ConnectPanel).
    ///   - 입력 화면: 닉네임, 서버 주소 + 빠른 입장, 방 만들기, 방 목록, 방 Id 입력 + 입장, 로컬 플레이(+ 설정).
    ///     닉네임은 그 서버의 게스트 계정 닉네임이다. 계정이 없으면 접속할 때 이 닉네임으로 만들고, 고친 뒤 접속하면 계정 닉네임을 바꾼다(GameSession.StartOnline).
    ///     마지막으로 쓴 것을 기기에 기억해 다음에 미리 채운다.
    ///     경기 방식을 고르기 전, 온라인 연결이 끊겨 진행 중인 경기가 없을 때, 서버 연결 없이 경기 화면이 없을 때 보인다.
    ///   - 방 목록 화면: 입력한 서버의 방 목록(방 Id, 인원, 상태). 들어갈 수 있는 방을 누르면 그 방 Id 로 입장한다. 새로고침, 뒤로.
    ///   - 대기방 화면: 방 Id 와 자리(닉네임#태그, 준비, 돌아오는 중), 서버 자리 대기 순번, 준비/준비 취소와 나가기 버튼. 들어가는 중이나 경기에 들어가는 중에는 그 문구만 보인다.
    ///     방 목록과 대기방은 임시 화면이다(화면 구성은 따로 정한다).
    /// 프리팹에는 서버 주소 입력칸, 연결 버튼(빠른 입장), 로컬 플레이 버튼만 있고, 나머지 버튼과 입력칸은 그것들을 복제해 코드로 만들고 배치한다.
    /// 화면 만들기(입력, 대기방, 방 목록 화면의 버튼과 글자 배치)는 부분 파일 ConnectPanelView.Layout 에 있다.
    /// </summary>
    public partial class ConnectPanelView : MonoBehaviour
    {
        public const string ResourcePath = "UI/ConnectPanel";

        /// <summary>마지막으로 쓴 닉네임을 기억하는 PlayerPrefs 키.</summary>
        private const string NicknamePrefKey = "MiniChess.Nickname";

        /// <summary>방 목록 화면에 보이는 줄 수. 넘는 방은 보이지 않는다(제목에 전체 수만 보인다).</summary>
        private const int ListRows = 6;

        [Tooltip("보이고 숨길 묶음(캔버스 아래 패널).")]
        [SerializeField] private GameObject panel;
        [Tooltip("서버 주소 \"IP:포트\"(예: 192.168.100.23:5055) 또는 전체 주소(wss://.../ws). 입력칸에서 Enter 로 빠른 입장한다.")]
        [SerializeField] private TMP_InputField ipInput;
        [Tooltip("빠른 입장 버튼.")]
        [SerializeField] private Button connectButton;
        [Tooltip("비우면 로컬 플레이 버튼 없이 쓴다.")]
        [SerializeField] private Button localButton;

        private GameSession _session;
        private TMP_InputField _nicknameInput;
        private TMP_InputField _roomIdInput;
        private TextMeshProUGUI _title;
        private string _inputTitle;
        private TextMeshProUGUI _waitingText;
        private Button _readyButton;

        /// <summary>방 목록 화면을 보고 있다(입력 화면에서 방 목록을 눌렀다). 대기방에 들어가면 대기방 화면이 먼저다.</summary>
        private bool _showingList;

        /// <summary>방 목록을 열 때 입력한 서버 주소와 닉네임. 새로고침과 방 입장에 쓴다.</summary>
        private string _listAddress;
        private string _listNickname;

        /// <summary>마지막으로 받은 방 목록(받는 중이거나 받지 못했으면 null)과 받는 중인지.</summary>
        private List<RoomSummary> _listedRooms;
        private bool _listLoading;

        private readonly List<Button> _listRows = new List<Button>();
        private TextMeshProUGUI _listText;

        /// <summary>입력 화면, 대기방 화면, 방 목록 화면에서만 보이는 것.</summary>
        private readonly List<GameObject> _inputViews = new List<GameObject>();
        private readonly List<GameObject> _waitingViews = new List<GameObject>();
        private readonly List<GameObject> _listViews = new List<GameObject>();

        /// <param name="openLocalSettings">로컬 경기 설정 창을 여는 동작. 주면 로컬 플레이 버튼 옆에 설정 버튼을 만든다.</param>
        public void Bind(GameSession session, Action openLocalSettings = null)
        {
            _session = session;

            KoreanFont.ApplyToDefaultTexts(gameObject);

            // 웹 빌드: 페이지 주소의 ?server=wss://... 를 미리 채운다(브라우저에서는 입력칸 붙여넣기가 불편하다).
            string server = ServerConnection.GetPageQueryParam("server");
            if (!string.IsNullOrEmpty(server))
                ipInput.text = server;

            BuildInputView(openLocalSettings);
            BuildWaitingView();
            BuildListView();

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

        /// <summary>
        /// 방식을 고르기 전, 온라인에서 경기 화면이 없을 때(대기방이면 대기방 화면, 연결이 없으면 입력 화면),
        /// 또는 온라인 연결이 없고 진행 중인(끝나지 않은) 경기가 있을 때 보인다.
        /// 경기가 끝났는지는 서버에서 받은 기준(IsMatchOver)으로 본다. 경기가 끝나면 서버가 바로 연결을 닫는데,
        /// 화면은 마지막 행동 연출이 끝날 때까지 이전 상태라 State 로 보면 그 사이에 패널이 잠깐 뜬다.
        /// 끝난 경기의 결과 화면에서는 숨기고, 결과 화면을 닫으면(GameSession.ShowRoom) 대기방 화면이 보인다.
        /// </summary>
        private void Refresh()
        {
            bool waiting = _session.IsInLobby;
            bool listing = !waiting && _showingList;
            bool noGame = _session.IsOnline && _session.State == null;
            bool disconnected = _session.IsOnline && !_session.HasConnection && !_session.IsMatchOver;
            panel.SetActive(!_session.IsModeChosen || disconnected || noGame);

            foreach (GameObject view in _inputViews)
                view.SetActive(!waiting && !listing);
            foreach (GameObject view in _waitingViews)
                view.SetActive(waiting);
            foreach (GameObject view in _listViews)
                view.SetActive(listing);

            if (listing)
            {
                RefreshList();
                return;
            }

            if (!waiting)
            {
                if (_title != null)
                    _title.text = _inputTitle;
                return;
            }

            RoomStateMessage room = _session.Room;
            if (_title != null)
                _title.text = "대기방";
            _readyButton.gameObject.SetActive(room != null);
            if (room == null)
            {
                _waitingText.text = _session.IsEnteringGame ? "경기에 입장하는 중..."
                    : _session.OnlineMatchMode == MatchMode.CreateRoom ? "방을 만드는 중..."
                    : "방에 들어가는 중...";
                return;
            }

            bool ready = room.Members != null && room.YourIndex < room.Members.Count && room.Members[room.YourIndex].Ready;
            SetLabel(_readyButton, ready ? "준비 취소" : "준비");
            _waitingText.text = LobbyText.Room(room);
        }

        /// <summary>방 목록 화면: 제목(전체 방 수), 방마다 한 줄(방 Id, 인원, 상태), 받는 중이거나 빈 목록이면 그 문구.</summary>
        private void RefreshList()
        {
            if (_title != null)
                _title.text = _listedRooms == null ? "방 목록" : $"방 목록 ({_listedRooms.Count}개)";

            _listText.text = _listLoading ? "불러오는 중..."
                : _listedRooms == null ? "목록을 받지 못했습니다"
                : _listedRooms.Count == 0 ? "열린 방이 없습니다"
                : string.Empty;

            for (int i = 0; i < _listRows.Count; i++)
            {
                RoomSummary room = !_listLoading && _listedRooms != null && i < _listedRooms.Count ? _listedRooms[i] : null;
                Button row = _listRows[i];
                row.gameObject.SetActive(room != null);
                if (room == null)
                    continue;

                SetLabel(row, LobbyText.RoomRow(room));
                row.interactable = room.CanEnter;
            }
        }

        /// <summary>닉네임과 서버 주소를 확인하고 방 목록 화면을 연다(목록은 그 서버에서 받는다).</summary>
        private void OnRoomListClicked()
        {
            if (!TryGetNickname(out string nickname) || !TryGetAddress(out string address))
                return;

            _listNickname = nickname;
            _listAddress = address;
            _showingList = true;
            FetchRoomList();
        }

        /// <summary>방 목록을 다시 받는다(받는 동안 줄을 숨긴다).</summary>
        private void FetchRoomList()
        {
            _listLoading = true;
            _listedRooms = null;
            Refresh();
            _session.FetchRoomList(_listAddress, list =>
            {
                _listLoading = false;
                _listedRooms = list?.Rooms;
                Refresh();
            });
        }

        private void CloseRoomList()
        {
            _session.CancelRoomList();
            _showingList = false;
            _listLoading = false;
            Refresh();
        }

        /// <summary>그 줄의 방에 방 Id 로 들어간다. 그사이 방이 차거나 사라졌으면 서버가 거절한다(RoomFull, RoomNotFound).</summary>
        private void OnRoomRowClicked(int row)
        {
            if (_listedRooms == null || row >= _listedRooms.Count)
                return;

            string roomId = _listedRooms[row].RoomId;
            CloseRoomList();
            _session.StartOnline(_listAddress, _listNickname, MatchMode.JoinRoom, roomId);
        }

        private void OnReadyClicked()
        {
            RoomStateMessage room = _session.Room;
            if (room?.Members == null || room.YourIndex >= room.Members.Count)
                return;

            _session.SetReady(!room.Members[room.YourIndex].Ready);
        }

        private void OnQuickEntryClicked()
        {
            if (TryGetNickname(out string nickname) && TryGetAddress(out string address))
                _session.StartOnline(address, nickname, MatchMode.Quick);
        }

        private void OnCreateRoomClicked()
        {
            if (TryGetNickname(out string nickname) && TryGetAddress(out string address))
                _session.StartOnline(address, nickname, MatchMode.CreateRoom);
        }

        private void OnJoinRoomClicked()
        {
            if (!TryGetNickname(out string nickname) || !TryGetAddress(out string address))
                return;

            string roomId = RoomIds.Normalize(_roomIdInput.text);
            if (!RoomIds.IsValid(roomId))
            {
                _session.ReportFailure($"방 Id {RoomIds.Length}자리를 확인하세요");
                return;
            }

            _session.StartOnline(address, nickname, MatchMode.JoinRoom, roomId);
        }

        /// <summary>입력한 닉네임이 규칙에 맞으면 기기에 기억해 두고(다음 실행에 미리 채움) true. 아니면 규칙을 안내한다.</summary>
        private bool TryGetNickname(out string nickname)
        {
            if (!NicknameInput.TryNormalize(_nicknameInput.text, out nickname))
            {
                _session.ReportFailure(NicknameInput.Rule);
                return false;
            }

            PlayerPrefs.SetString(NicknamePrefKey, nickname);
            PlayerPrefs.Save();
            return true;
        }

        private bool TryGetAddress(out string address)
        {
            address = ipInput.text.Trim();
            if (address.Length > 0)
                return true;

            _session.ReportFailure(ServerAddress.MissingText);
            return false;
        }

        private void OnLocalClicked()
        {
            _session.StartLocal();
        }
    }
}
