using System;
using System.Collections.Generic;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 시작 화면의 접속 패널(프리팹 Resources/UI/ConnectPanel).
    ///   - 입력 화면: 닉네임, 서버 주소 + 빠른 입장, 방 만들기, 방 Id 입력 + 입장, 로컬 플레이(+ 설정).
    ///     닉네임은 계정이 아니라 이번 접속에서 쓸 이름이다. 마지막으로 쓴 것을 기기에 기억해 다음에 미리 채운다(입력 편의).
    ///     경기 방식을 고르기 전, 온라인 연결이 끊겨 진행 중인 경기가 없을 때, 서버 연결 없이 경기 화면이 없을 때 보인다.
    ///   - 대기방 화면: 방 Id 와 자리(닉네임#태그, 준비, 돌아오는 중), 준비/준비 취소와 나가기 버튼. 들어가는 중이나 경기에 들어가는 중에는 그 문구만 보인다.
    ///     임시 화면이다(대기방 화면 구성은 따로 정한다).
    /// 프리팹에는 서버 주소 입력칸, 연결 버튼(빠른 입장), 로컬 플레이 버튼만 있고, 나머지 버튼과 입력칸은 그것들을 복제해 코드로 만들고 배치한다.
    /// </summary>
    public class ConnectPanelView : MonoBehaviour
    {
        public const string ResourcePath = "UI/ConnectPanel";

        private const string AddressExample = "서버 주소를 입력하세요 (예: 192.168.100.23:5055)";

        /// <summary>마지막으로 쓴 닉네임을 기억하는 PlayerPrefs 키.</summary>
        private const string NicknamePrefKey = "MiniChess.Nickname";

        /// <summary>대기방의 자리 수(서버의 Room.Capacity, 경기 하나의 좌석 수).</summary>
        private const int RoomSeats = 2;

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

        /// <summary>입력 화면에서만 보이는 것과 대기방 화면에서만 보이는 것.</summary>
        private readonly List<GameObject> _inputViews = new List<GameObject>();
        private readonly List<GameObject> _waitingViews = new List<GameObject>();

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

            _session.StateChanged += Refresh;
            Refresh();
        }

        /// <summary>
        /// 입력 화면: 프리팹의 연결 버튼을 빠른 입장으로 쓰고, 닉네임 입력칸, 방 만들기 버튼과 방 Id 입력칸, 입장 버튼을 복제해 만든다.
        /// 패널을 키워 닉네임 / 서버 주소 / 빠른 입장, 방 만들기 / 방 Id, 입장 / 로컬 플레이 다섯 줄로 놓는다.
        /// </summary>
        private void BuildInputView(Action openLocalSettings)
        {
            ((RectTransform)panel.transform).sizeDelta = new Vector2(1000f, 700f);
            _title = panel.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
            _inputTitle = _title != null ? _title.text : null;
            if (_title != null)
                Place(_title.rectTransform, 0f, 295f, 900f, 70f);

            _nicknameInput = Instantiate(ipInput, ipInput.transform.parent);
            _nicknameInput.name = "NicknameInput";
            _nicknameInput.onSubmit = new TMP_InputField.SubmitEvent();
            _nicknameInput.text = PlayerPrefs.GetString(NicknamePrefKey, string.Empty);
            _nicknameInput.characterLimit = Nicknames.MaxLength;
            // 한글은 입력 중에 자음과 모음이 먼저 들어올 수 있어 막지 않는다(규칙에 맞는지는 접속할 때 본다).
            _nicknameInput.onValidateInput = (text, index, c) => Nicknames.IsAllowed(c) || (c >= 'ㄱ' && c <= 'ㅣ') ? c : '\0';
            if (_nicknameInput.placeholder is TMP_Text nicknamePlaceholder)
                nicknamePlaceholder.text = $"닉네임 (한글, 영문, 숫자 {Nicknames.MinLength}~{Nicknames.MaxLength}자)";
            Place((RectTransform)_nicknameInput.transform, 0f, 200f, 900f, 90f);

            Place((RectTransform)ipInput.transform, 0f, 90f, 900f, 90f);
            ipInput.onSubmit.AddListener(_ => OnQuickEntryClicked());

            SetLabel(connectButton, "빠른 입장");
            connectButton.onClick.AddListener(OnQuickEntryClicked);
            Place((RectTransform)connectButton.transform, -230f, -20f, 440f, 90f);

            Button createRoom = CloneButton(connectButton, "CreateRoom", "방 만들기", OnCreateRoomClicked);
            Place((RectTransform)createRoom.transform, 230f, -20f, 440f, 90f);

            _roomIdInput = Instantiate(ipInput, ipInput.transform.parent);
            _roomIdInput.name = "RoomIdInput";
            _roomIdInput.onSubmit = new TMP_InputField.SubmitEvent();
            _roomIdInput.onSubmit.AddListener(_ => OnJoinRoomClicked());
            _roomIdInput.text = string.Empty;
            _roomIdInput.characterLimit = RoomIds.Length;
            _roomIdInput.onValidateInput = (text, index, c) => char.IsLetterOrDigit(c) && c < 128 ? char.ToUpperInvariant(c) : '\0';
            if (_roomIdInput.placeholder is TMP_Text placeholder)
                placeholder.text = $"방 Id ({RoomIds.Length}자리)";
            Place((RectTransform)_roomIdInput.transform, -130f, -130f, 620f, 90f);

            Button joinRoom = CloneButton(connectButton, "JoinRoom", "입장", OnJoinRoomClicked);
            Place((RectTransform)joinRoom.transform, 330f, -130f, 240f, 90f);

            _inputViews.AddRange(new[] { _nicknameInput.gameObject, ipInput.gameObject, connectButton.gameObject, createRoom.gameObject, _roomIdInput.gameObject, joinRoom.gameObject });

            if (localButton != null)
            {
                localButton.onClick.AddListener(OnLocalClicked);
                Place((RectTransform)localButton.transform, 0f, -245f, 420f, 80f);
                _inputViews.Add(localButton.gameObject);
                if (openLocalSettings != null)
                    _inputViews.Add(CreateSettingsButton(openLocalSettings).gameObject);
            }
        }

        /// <summary>대기방 화면: 상태 문구(방 Id, 자리), 준비/준비 취소 버튼, 나가기 버튼.</summary>
        private void BuildWaitingView()
        {
            _waitingText = UiFactory.CreateText(panel.transform, "WaitingText", 40f, TextAlignmentOptions.Center);
            _waitingText.enableWordWrapping = true;
            Place(_waitingText.rectTransform, 0f, 60f, 900f, 320f);

            _readyButton = CloneButton(connectButton, "Ready", "준비", OnReadyClicked);
            Place((RectTransform)_readyButton.transform, -230f, -185f, 420f, 80f);

            Button leave = CloneButton(localButton != null ? localButton : connectButton, "LeaveRoom", "나가기", () => _session.CancelOnline());
            Place((RectTransform)leave.transform, 230f, -185f, 420f, 80f);

            _waitingViews.Add(_waitingText.gameObject);
            _waitingViews.Add(_readyButton.gameObject);
            _waitingViews.Add(leave.gameObject);
        }

        /// <summary>
        /// 로컬 플레이 버튼을 복제해 오른쪽에 설정 버튼을 둔다(같은 모양). 두 버튼이 원래 로컬 플레이 버튼 자리를 나눠 쓴다.
        /// </summary>
        private Button CreateSettingsButton(Action openLocalSettings)
        {
            const float gap = 20f;
            const float settingsWidth = 200f;

            var localRect = (RectTransform)localButton.transform;
            Vector2 size = localRect.sizeDelta;
            Vector2 center = localRect.anchoredPosition;
            float total = size.x + gap + settingsWidth;
            float left = center.x - total * 0.5f;

            Button settings = CloneButton(localButton, "LocalSettings", "설정", () => openLocalSettings());
            localRect.anchoredPosition = new Vector2(left + size.x * 0.5f, center.y);
            var settingsRect = (RectTransform)settings.transform;
            settingsRect.sizeDelta = new Vector2(settingsWidth, size.y);
            settingsRect.anchoredPosition = new Vector2(left + size.x + gap + settingsWidth * 0.5f, center.y);
            return settings;
        }

        /// <summary>source 와 같은 모양의 버튼을 같은 부모 아래에 만든다(원래 클릭 동작은 가져오지 않는다).</summary>
        private static Button CloneButton(Button source, string name, string label, UnityAction onClick)
        {
            Button button = Instantiate(source, source.transform.parent);
            button.name = name;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);
            SetLabel(button, label);
            return button;
        }

        private static void SetLabel(Button button, string label)
        {
            TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
                text.text = label;
        }

        /// <summary>패널 가운데 기준으로 놓는다.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            UiFactory.Place(rect, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(width, height));
        }

        private void OnDestroy()
        {
            if (_session != null)
                _session.StateChanged -= Refresh;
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
            bool noGame = _session.IsOnline && _session.State == null;
            bool disconnected = _session.IsOnline && !_session.HasConnection && !_session.IsMatchOver;
            panel.SetActive(!_session.IsModeChosen || disconnected || noGame);

            foreach (GameObject view in _inputViews)
                view.SetActive(!waiting);
            foreach (GameObject view in _waitingViews)
                view.SetActive(waiting);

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
            _waitingText.text = DescribeRoom(room);
        }

        /// <summary>대기방 문구: 방 Id 와 자리마다 닉네임#태그(나), 준비 여부. 빈 자리와 경기 뒤 아직 돌아오지 않은 자리도 보인다.</summary>
        private static string DescribeRoom(RoomStateMessage room)
        {
            var lines = new List<string> { $"방 Id <b>{room.RoomId}</b>" };
            List<RoomMember> members = room.Members ?? new List<RoomMember>();
            for (int i = 0; i < RoomSeats; i++)
            {
                if (i >= members.Count)
                {
                    lines.Add("(빈 자리)");
                    continue;
                }

                RoomMember member = members[i];
                string state = !member.InRoom ? "돌아오는 중" : member.Ready ? "준비" : "대기";
                lines.Add($"{member.Nickname}#{PlayerKeys.Tag(member.PlayerId)}{(i == room.YourIndex ? " (나)" : "")}  -  {state}");
            }

            lines.Add(members.Count < RoomSeats ? "상대가 들어오면 둘 다 준비해 시작합니다" : "둘 다 준비하면 경기를 시작합니다");
            return string.Join("\n", lines);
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
            nickname = Nicknames.Normalize(_nicknameInput.text);
            if (!Nicknames.IsValid(nickname))
            {
                _session.ReportFailure(OnlineMatchClient.NicknameRule);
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

            _session.ReportFailure(AddressExample);
            return false;
        }

        private void OnLocalClicked()
        {
            _session.StartLocal();
        }
    }
}
