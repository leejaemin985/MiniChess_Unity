using System.Collections.Generic;
using MiniChess.Protocol;

namespace MiniChess.Client.UI
{
    // 방 목록: 서버에서 받은 방을 검색어(방 Id)와 입장 가능만 보기로 걸러(LobbyText.Filter) 줄로 보인다.
    // 줄은 프리팹의 줄 틀을 복제해 늘려 가며 다시 쓰고, 한 번에 한 줄만 펼친다. 목록은 이 화면이 새로 보일 때와 새로고침을 누를 때 받는다.
    // 방 만들기, 빠른 입장, 줄의 입장하기는 설정의 서버 주소와 로그인 닉네임으로 서버에 들어간다.
    public partial class LobbyScreenView
    {
        private readonly List<RoomRowView> _rows = new List<RoomRowView>();

        /// <summary>마지막으로 받은 방 목록. 받기 전이거나 받지 못했으면 null.</summary>
        private List<RoomSummary> _rooms;
        private bool _listLoading;
        private bool _listFailed;

        /// <summary>펼친 줄의 방 Id. 없으면 null.</summary>
        private string _expandedRoomId;

        /// <summary>방 목록 화면이 보이는 중이다(새로 보일 때 목록을 받으려고 기억한다).</summary>
        private bool _listVisible;

        private void BindRoomList()
        {
            rowTemplate.gameObject.SetActive(false);
            refreshButton.onClick.AddListener(FetchRooms);
            searchInput.onValueChanged.AddListener(_ => RefreshList());
            enterableToggle.onValueChanged.AddListener(_ => RefreshList());
            createRoomButton.onClick.AddListener(() => StartOnline(MatchMode.CreateRoom));
            quickEntryButton.onClick.AddListener(() => StartOnline(MatchMode.Quick));
        }

        /// <summary>방 목록을 다시 받는다(받는 동안 줄을 숨기고 불러오는 중 안내를 띄운다).</summary>
        private void FetchRooms()
        {
            _listLoading = true;
            _listFailed = false;
            RefreshList();
            _session.FetchRoomList(ServerAddressSetting, list =>
            {
                _listLoading = false;
                _listFailed = list == null;
                _rooms = list?.Rooms;
                RefreshList();
            });
        }

        private void RefreshList()
        {
            List<RoomSummary> shown = _listLoading || _rooms == null
                ? new List<RoomSummary>()
                : LobbyText.Filter(_rooms, searchInput.text, enterableToggle.isOn);
            listStatus.text = LobbyText.ListStatus(_listLoading, _listFailed, _rooms?.Count ?? 0, shown.Count);

            while (_rows.Count < shown.Count)
                _rows.Add(CreateRow());

            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < shown.Count;
                _rows[i].gameObject.SetActive(used);
                if (!used)
                    continue;

                _rows[i].Show(shown[i]);
                _rows[i].SetExpanded(shown[i].RoomId == _expandedRoomId);
            }
        }

        private RoomRowView CreateRow()
        {
            RoomRowView row = Instantiate(rowTemplate, rowTemplate.transform.parent);
            row.Bind(mapSprite, OnRowToggled, OnRowEntered);
            return row;
        }

        private void OnRowToggled(RoomRowView row)
        {
            _expandedRoomId = _expandedRoomId == row.RoomId ? null : row.RoomId;
            RefreshList();
        }

        /// <summary>그 줄의 방에 방 Id 로 들어간다. 그사이 방이 차거나 사라졌으면 서버가 거절한다(RoomFull, RoomNotFound).</summary>
        private void OnRowEntered(RoomRowView row)
        {
            StartOnline(MatchMode.JoinRoom, row.RoomId);
        }

        private void StartOnline(MatchMode mode, string roomId = null)
        {
            _session.CancelRoomList();
            _listLoading = false;
            _session.StartOnline(ServerAddressSetting, _nickname, mode, roomId);
        }
    }
}
