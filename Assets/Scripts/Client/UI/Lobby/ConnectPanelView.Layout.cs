using System;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 화면 만들기: 프리팹의 입력 화면에 버튼을 더하고, 대기방 화면과 방 목록 화면을 코드로 만든다.
    public partial class ConnectPanelView
    {
        /// <summary>
        /// 입력 화면: 프리팹의 연결 버튼을 빠른 입장으로 쓰고, 닉네임 입력칸, 방 만들기와 방 목록 버튼, 방 Id 입력칸, 입장 버튼을 복제해 만든다.
        /// 패널을 키워 닉네임 / 서버 주소 / 빠른 입장, 방 만들기, 방 목록 / 방 Id, 입장 / 로컬 플레이 다섯 줄로 놓는다.
        /// </summary>
        private void BuildInputView(Action openLocalSettings)
        {
            ((RectTransform)panel.transform).sizeDelta = new Vector2(1000f, 700f);
            _title = panel.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
            _inputTitle = _title != null ? _title.text : null;
            if (_title != null)
                Place(_title.rectTransform, 0f, 295f, 900f, 70f);

            _nicknameInput = CreateNicknameInput();
            Place((RectTransform)_nicknameInput.transform, 0f, 200f, 900f, 90f);

            Place((RectTransform)ipInput.transform, 0f, 90f, 900f, 90f);
            ipInput.onSubmit.AddListener(_ => OnQuickEntryClicked());

            SetLabel(connectButton, "빠른 입장");
            connectButton.onClick.AddListener(OnQuickEntryClicked);
            Place((RectTransform)connectButton.transform, -305f, -20f, 290f, 90f);

            Button createRoom = CloneButton(connectButton, "CreateRoom", "방 만들기", OnCreateRoomClicked);
            Place((RectTransform)createRoom.transform, 0f, -20f, 290f, 90f);

            Button roomList = CloneButton(connectButton, "RoomList", "방 목록", OnRoomListClicked);
            Place((RectTransform)roomList.transform, 305f, -20f, 290f, 90f);

            _roomIdInput = CreateRoomIdInput();
            Place((RectTransform)_roomIdInput.transform, -130f, -130f, 620f, 90f);

            Button joinRoom = CloneButton(connectButton, "JoinRoom", "입장", OnJoinRoomClicked);
            Place((RectTransform)joinRoom.transform, 330f, -130f, 240f, 90f);

            _inputViews.AddRange(new[]
            {
                _nicknameInput.gameObject, ipInput.gameObject, connectButton.gameObject, createRoom.gameObject, roomList.gameObject,
                _roomIdInput.gameObject, joinRoom.gameObject,
            });

            if (localButton != null)
            {
                localButton.onClick.AddListener(OnLocalClicked);
                Place((RectTransform)localButton.transform, 0f, -245f, 420f, 80f);
                _inputViews.Add(localButton.gameObject);
                if (openLocalSettings != null)
                    _inputViews.Add(CreateSettingsButton(openLocalSettings).gameObject);
            }
        }

        /// <summary>닉네임 입력칸(서버 주소 입력칸 복제). 마지막으로 쓴 닉네임을 미리 채우고, 닉네임에 쓸 수 있는 글자만 받는다.</summary>
        private TMP_InputField CreateNicknameInput()
        {
            TMP_InputField input = Instantiate(ipInput, ipInput.transform.parent);
            input.name = "NicknameInput";
            input.onSubmit = new TMP_InputField.SubmitEvent();
            input.text = PlayerPrefs.GetString(NicknamePrefKey, string.Empty);
            input.characterLimit = Nicknames.MaxLength;
            // 한글은 입력 중에 자음과 모음이 먼저 들어올 수 있어 막지 않는다(규칙에 맞는지는 접속할 때 본다).
            input.onValidateInput = (text, index, c) => Nicknames.IsAllowed(c) || (c >= 'ㄱ' && c <= 'ㅣ') ? c : '\0';
            if (input.placeholder is TMP_Text placeholder)
                placeholder.text = $"닉네임 (한글, 영문, 숫자 {Nicknames.MinLength}~{Nicknames.MaxLength}자)";
            return input;
        }

        /// <summary>방 Id 입력칸(서버 주소 입력칸 복제). 영문과 숫자만 대문자로 받고, Enter 로 그 방에 입장한다.</summary>
        private TMP_InputField CreateRoomIdInput()
        {
            TMP_InputField input = Instantiate(ipInput, ipInput.transform.parent);
            input.name = "RoomIdInput";
            input.onSubmit = new TMP_InputField.SubmitEvent();
            input.onSubmit.AddListener(_ => OnJoinRoomClicked());
            input.text = string.Empty;
            input.characterLimit = RoomIds.Length;
            input.onValidateInput = (text, index, c) => char.IsLetterOrDigit(c) && c < 128 ? char.ToUpperInvariant(c) : '\0';
            if (input.placeholder is TMP_Text placeholder)
                placeholder.text = $"방 Id ({RoomIds.Length}자리)";
            return input;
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

        /// <summary>방 목록 화면: 방 줄(누르면 그 방에 입장, 들어갈 수 없는 방은 눌리지 않음), 상태 문구(받는 중, 빈 목록), 새로고침과 뒤로 버튼.</summary>
        private void BuildListView()
        {
            for (int i = 0; i < ListRows; i++)
            {
                int row = i;
                Button button = CloneButton(connectButton, $"RoomRow{i}", string.Empty, () => OnRoomRowClicked(row));
                Place((RectTransform)button.transform, 0f, 215f - i * 75f, 900f, 65f);
                _listRows.Add(button);
                _listViews.Add(button.gameObject);
            }

            _listText = UiFactory.CreateText(panel.transform, "RoomListText", 40f, TextAlignmentOptions.Center);
            Place(_listText.rectTransform, 0f, 30f, 900f, 120f);

            Button reload = CloneButton(connectButton, "RoomListReload", "새로고침", FetchRoomList);
            Place((RectTransform)reload.transform, -230f, -260f, 420f, 70f);

            Button back = CloneButton(localButton != null ? localButton : connectButton, "RoomListBack", "뒤로", CloseRoomList);
            Place((RectTransform)back.transform, 230f, -260f, 420f, 70f);

            _listViews.Add(_listText.gameObject);
            _listViews.Add(reload.gameObject);
            _listViews.Add(back.gameObject);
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
    }
}
