using System;
using System.Collections.Generic;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Protocol;

namespace MiniChess.Client.Channels
{
    /// <summary>
    /// 경기를 진행하는 쪽(로컬 실제 경기 LocalMatchHost, 온라인 서버 OnlineMatchClient)의 공통 창구.
    /// 명령(Protocol 메시지)을 받아 실행/전송하고, 결과를 "화면에 보일 시점 경기 + 연출할 이벤트"로 알린다.
    /// 화면과 연출은 모른다(받는 쪽이 연출한 뒤 시점 경기로 화면을 바꾼다).
    /// </summary>
    public interface IMatchChannel
    {
        /// <summary>
        /// 명령을 보낸다. 로컬은 바로 실행해 경기에 반영되었는지 돌려준다(반영되었으면 돌아오기 전에 Updated, 거부면 Rejected).
        /// 코어 오류로 경기가 무효 처리된 것도 반영으로 본다(LocalMatchHost.Submit).
        /// 온라인은 보냈으면 true 를 돌려주고 결과는 나중에 온다.
        /// </summary>
        bool Submit(Team team, CommandMessage command);

        /// <summary>보낸 명령의 결과를 기다리는 중인지(온라인). 로컬은 바로 실행하므로 항상 false.</summary>
        bool IsAwaitingResult { get; }

        /// <summary>명령이 반영되었다: 화면에 보일 시점 경기와, 그 시점에서 보이는 이벤트(연출할 것).</summary>
        event Action<GameController, IReadOnlyList<GameEvent>> Updated;

        /// <summary>명령이 거부되었다: 거부된 명령과 이유(코어 실패 enum 의 이름 또는 CommandOutcome 의 상수).</summary>
        event Action<CommandMessage, string> Rejected;
    }
}
