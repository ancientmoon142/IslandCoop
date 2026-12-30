// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

// Closing a room affects every seat. A live transfer requires a stronger
// warning than an ordinary disconnect, even if an order arrives mid-dialog.
public enum LeaveRisk { None, Team, Transfer }

public sealed partial class Session
{
    public LeaveRisk RequestLeave(LeaveRisk accepted = LeaveRisk.None)
    {
        if (Trade?.Pending != null && accepted != LeaveRisk.Transfer)
            return LeaveRisk.Transfer;
        if (server != null)
        {
            var risk = server.RequestLeave(accepted);
            if (risk != LeaveRisk.None)
                return risk;
        }
        Close("Offline");
        return LeaveRisk.None;
    }
}

public sealed partial class Overlay
{
    LeaveRisk leaveRisk;
    Guid leavingRoom;
    long leaveUntil;

    void RequestExit(View? board, LeaveRisk accepted)
    {
        Clear();
        bondUntil = 0;
        planning = false;
        showRoom = false;
        leaveRisk = state.RequestLeave(accepted);
        if (leaveRisk == LeaveRisk.None)
        {
            pin = "";
            return;
        }
        leavingRoom = board?.Room ?? Guid.Empty;
        leaveUntil = Room.Now + 12000;
    }

    bool DrawExit(View? board)
    {
        if (leaveRisk == LeaveRisk.None)
            return false;
        if (Room.Now >= leaveUntil || board?.Room != leavingRoom)
        {
            Clear();
            return false;
        }
        if (leaveRisk == LeaveRisk.Transfer)
        {
            Line(T("A transfer is unfinished", "仍有物资交接未完成"), 2);
            Line(T("Finish it in Camp before leaving", "建议先回到营地完成交接"), 3);
            Line(T("Recovery needs this host and the same saves", "恢复需要原房主 原存档和原营地"), 4);
        }
        else
        {
            Line(T("Leaving closes the room for everyone", "离开将关闭所有队员的房间"), 2);
            Line(T("Check with your teammates first", "请先和队友确认已完成交接"), 3);
        }
        if (Tap(T("Stay", "留在房间"), 5))
        {
            Clear();
            return true;
        }
        if (Tap(T("Leave anyway", "确认离开"), 7))
            RequestExit(board, leaveRisk);
        return true;
    }
}
