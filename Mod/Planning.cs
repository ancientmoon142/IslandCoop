// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

/// <summary>
/// A read-only projection of concurrent work. A minute available to two
/// survivors can be spent by both. It is only one minute on the team clock.
/// </summary>
public sealed class Schedule
{
    public readonly record struct Row(Member Member, long Finish, long Unallocated);
    public long Until
    {
        get;
    }
    public long Reached
    {
        get;
    }
    public Row[] Rows
    {
        get;
    }

    public Schedule(View board)
    {
        // A disconnected teammate holds their seat briefly. Their unfulfilled
        // plans must not tell the remaining players to spend more time.
        var active = board.Members.Where(m => m.Online).ToArray();
        Reached = active.Select(m => m.At).DefaultIfEmpty(board.Confirmed).Max();
        Until = active.Select(m => m.At + m.Left).DefaultIfEmpty(Reached).Max();
        Rows = board.Members.OrderBy(m => m.Slot).Select(m =>
            new Row(m, m.At + m.Left, m.Online ? Until - m.At - m.Left : 0)).ToArray();
    }

    // A moving player can choose a shorter plan, but a live game action
    // continues to be counted until the game reports that it has finished.
    public int Allocation(View board, Reading sample, int? match = null, bool spentOnly = false)
    {
        long start = Rows.Single(r => r.Member.Slot == board.Slot).Member.At;
        var others = Rows.Where(r => r.Member.Online && r.Member.Slot != board.Slot &&
            (match == null || r.Member.Slot == match));
        long end = others.Select(r => spentOnly ? r.Member.At : r.Finish).DefaultIfEmpty(start).Max();
        return (int)Compat.Clamp(end - start, 0L, (long)sample.Daily * sample.Scale);
    }
}

public sealed partial class Session
{
    public void FitPlan(int? match = null, bool spentOnly = false)
    {
        if (Current == null || Board == null || !Active)
            return;
        if (match != null && !Board.Members.Any(m => m.Slot == match && m.Slot != Board.Slot && m.Online))
            return;
        deadline = Current.Clock + new Schedule(Board).Allocation(Board, Current, match, spentOnly);
        nextRead = 0;
    }
    public void ClearPlan()
    {
        if (Current == null || !Active)
            return;
        deadline = Current.Clock;
        nextRead = 0;
    }
}

public sealed partial class Overlay
{
    bool planning;
    View? lastSchedule;
    Schedule? schedule;

    void PlanControls()
    {
        if (Tap(T("Job  ", "工种  ") + TaskName(state.Job), 7, 0, 3))
        {
            state.Plan((Job)(((int)state.Job + 1) % WorkNames.Length), 0);
            return;
        }
        string one = Minutes(state.Current?.Scale ?? 1);
        if (Tap(T("Less ", "减少 ") + one, 7, 1, 3))
        {
            state.Plan(state.Job, -1);
            return;
        }
        if (Tap(T("Add ", "增加 ") + one, 7, 2, 3))
            state.Plan(state.Job, 1);
    }

    void DrawSchedule(View board)
    {
        if (!ReferenceEquals(board, lastSchedule))
        {
            schedule = new Schedule(board);
            lastSchedule = board;
        }
        var table = schedule!;
        if (Tap(T("Work schedule   Back", "分工时间表   返回队伍"), 2))
        {
            planning = false;
            return;
        }
        int row = 3;
        foreach (var line in table.Rows)
        {
            var m = line.Member;
            string who = m.Slot == board.Slot ? T("You", "我") : Short(m.Who, 8);
            string work = m.Action != null ? Short(m.Action.Title, 9) : TaskName(m.Job);
            string label = Seat(m.Slot) + " " + who + "   ";
            if (m.Online)
            {
                label += work + " " + Minutes(m.Left) + T("  End ", "  至 ") + Minutes(line.Finish)
                    + T("  Open ", "  待分 ") + Minutes(line.Unallocated);
            }
            else
                label += TextOf("Offline");
            if (Tap(label, row++) && m.Online && m.Slot != board.Slot)
            {
                state.FitPlan(m.Slot);
                return;
            }
        }
        PlanControls();
        if (Tap(T("Use gap", "补齐落后"), 8, 0, 3))
        {
            state.FitPlan(spentOnly: true);
            return;
        }
        if (Tap(T("Clear plan", "清空计划"), 8, 1, 3))
        {
            state.ClearPlan();
            return;
        }
        if (Tap("Fit", 8, 2, 3))
        {
            state.FitPlan();
            return;
        }
        Line(T("Tap a teammate to match their finish time", "点队友可对齐结束时间 不会自动耗时"), 9);
    }
}
