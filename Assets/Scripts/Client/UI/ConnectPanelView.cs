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
    ///   - 입력 화면: 닉네임, 서버 주소 + 빠른 대전, 방 만들기(친구 대련), 방 코드 입력 + 참가, 로컬 플레이(+ 설정).
    ///     닉네임은 계정이 아니라 이번 접속에서 쓸 이름이다. 마지막으로 쓴 것을 기기에 기억해 다음에 미리 채운다(입력 편의).
    ///     경기 방식을 고르기 전, 그리고 온라인 연결이 끊겨 진행 중인 경기가 없을 때 보인다.
    ///   - 대기 화면: 빠른 대전 상대나 친구를 기다리는 동안 상태(방을 만들었으면 방 코드)와 취소 버튼을 보인다.
    /// 프리팹에는 서버 주소 입력칸, 연결 버튼(빠른 대전), 로컬 플레이 버튼만 있고, 나머지 버튼과 입력칸은 그것들을 복제해 코드로 만들고 배치한다.
    /// </summary>
    public class ConnectPanelView : MonoBehaviour
    {
        public const string ResourcePath = "UI/ConnectPanel";

        private const string AddressExample = "서버 주소를 입력하세요 (예: 192.168.100.23:5055)";

        /// <summary>마지막으로 쓴 닉네임을 기억하는 PlayerPrefs 키.</summary>
        private const string NicknamePrefKey = "MiniChess.Nickname";

        [Tooltip("보이고 숨길 묶음(캔버스 아래 패널).")]
        [SerializeField] private GameObject panel;
        [Tooltip("서버 주소 \"IP:포트\"(예: 192.168.100.23:5055) 또는 전체 주소(wss://.../ws). 입력칸에서 Enter 로 빠른 대전에 접속한다.")]
        [SerializeField] private TMP_InputField ipInput;
        [Tooltip("빠른 대전 버튼.")]
        [SerializeField] private Button connectButton;
        [Tooltip("비우면 로컬 플레이 버튼 없이 쓴다.")]
        [SerializeField] private Button localButton;

        private GameSession _session;
        private TMP_InputField _nicknameInput;
        private TMP_InputField _roomCodeInput;
        private TextMeshProUGUI _title;
        private string _inputTitle;
        private TextMeshProUGUI _waitingText;

        /// <summary>입력 화면에서만 보이는 것과 대기 화면에서만 보이는 것.</summary>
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
        /// 입력 화면: 프리팹의 연결 버튼을 빠른 대전으로 쓰고, 닉네임 입력칸, 방 만들기 버튼과 방 코드 입력칸, 참가 버튼을 복제해 만든다.
        /// 패널을 키워 닉네임 / 서버 주소 / 빠른 대전, 방 만들기 / 방 코드, 참가 / 로컬 플레이 다섯 줄로 놓는다.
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
            ipInput.onSubmit.AddListener(_ => OnQuickMatchClicked());

            SetLabel(connectButton, "빠른 대전");
            connectButton.onClick.AddListener(OnQuickMatchClicked);
            Place((RectTransform)connectButton.transform, -230f, -20f, 440f, 90f);

            Button createRoom = CloneButton(connectButton, "CreateRoom", "방 만들기", OnCreateRoomClicked);
            Place((RectTransform)createRoom.transform, 230f, -20f, 440f, 90f);

            _roomCodeInput = Instantiate(ipInput, ipInput.transform.parent);
            _roomCodeInput.name = "RoomCodeInput";
            _roomCodeInput.onSubmit = new TMP_InputField.SubmitEvent();
            _roomCodeInput.onSubmit.AddListener(_ => OnJoinRoomClicked());
            _roomCodeInput.text = string.Empty;
            _roomCodeInput.characterLimit = RoomCodes.Length;
            _roomCodeInput.onValidateInput = (text, index, c) => char.IsLetterOrDigit(c) && c < 128 ? char.ToUpperInvariant(c) : '\0';
            if (_roomCodeInput.placeholder is TMP_Text placeholder)
                placeholder.text = "방 코드 (6자리)";
            Place((RectTransform)_roomCodeInput.transform, -130f, -130f, 620f, 90f);

            Button joinRoom = CloneButton(connectButton, "JoinRoom", "참가", OnJoinRoomClicked);
            Place((RectTransform)joinRoom.transform, 330f, -130f, 240f, 90f);

            _inputViews.AddRange(new[] { _nicknameInput.gameObject, ipInput.gameObject, connectButton.gameObject, createRoom.gameObject, _roomCodeInput.gameObject, joinRoom.gameObject });

            if (localButton != null)
            {
                localButton.onClick.AddListener(OnLocalClicked);
                Place((RectTransform)localButton.transform, 0f, -245f, 420f, 80f);
                _inputViews.Add(localButton.gameObject);
                if (openLocalSettings != null)
                    _inputViews.Add(CreateSettingsButton(openLocalSettings).gameObject);
            }
        }

        /// <summary>대기 화면: 상태 문구(방 코드)와 취소 버튼.</summary>
        private void BuildWaitingView()
        {
            _waitingText = UiFactory.CreateText(panel.transform, "WaitingText", 44f, TextAlignmentOptions.Center);
            _waitingText.enableWordWrapping = true;
            Place(_waitingText.rectTransform, 0f, 60f, 900f, 260f);

            Button cancel = CloneButton(localButton != null ? localButton : connectButton, "CancelWaiting", "취소", () => _session.CancelOnline());
            Place((RectTransform)cancel.transform, 0f, -185f, 420f, 80f);

            _waitingViews.Add(_waitingText.gameObject);
            _waitingViews.Add(cancel.gameObject);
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
        /// 방식을 고르기 전, 온라인 상대를 기다리는 중, 또는 온라인 연결이 없고 진행 중인(끝나지 않은) 경기가 있거나 경기가 없을 때 보인다.
        /// 경기가 끝났는지는 서버에서 받은 기준(IsMatchOver)으로 본다. 경기가 끝나면 서버가 바로 연결을 닫는데,
        /// 화면은 마지막 행동 연출이 끝날 때까지 이전 상태라 State 로 보면 그 사이에 패널이 잠깐 뜬다.
        /// </summary>
        private void Refresh()
        {
            bool waiting = _session.IsWaitingForOpponent;
            bool disconnected = _session.IsOnline && !_session.HasConnection && !_session.IsMatchOver;
            panel.SetActive(!_session.IsModeChosen || disconnected || waiting);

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

            string code = _session.RoomCode;
            bool friend = _session.OnlineMatchMode != MatchMode.Quick;
            if (_title != null)
                _title.text = friend ? "친구 대련" : "빠른 대전";
            _waitingText.text = code != null ? $"방 코드\n<size=160%><b>{code}</b></size>\n친구가 이 코드를 입력하면 시작합니다"
                : _session.OnlineMatchMode == MatchMode.CreateRoom ? "방을 만드는 중..."
                : friend ? "방에 참가하는 중..."
                : "상대를 기다리는 중...";
        }

        private void OnQuickMatchClicked()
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

            string code = RoomCodes.Normalize(_roomCodeInput.text);
            if (!RoomCodes.IsValid(code))
            {
                _session.ReportFailure($"방 코드 {RoomCodes.Length}자리를 확인하세요");
                return;
            }

            _session.StartOnline(address, nickname, MatchMode.JoinRoom, code);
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
