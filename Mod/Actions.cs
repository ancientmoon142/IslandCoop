// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

// Optional read-only activity. Remaining time is advisory. Only observed clock deltas
// settle a turn or companionship, even if an action is cancelled or gets interrupted.
public sealed record ActivityInfo(string Title, int Total, int Remaining, bool Away);
public sealed partial class Game
{
    string? actionKey;
    long firstObserved;
    public double MinutesPerUnit
    {
        get; private set;
    }
    void ReadTimeUnit(object settings, int daily, int scale)
    {
        MinutesPerUnit = 1440d / (daily * scale);
        try
        {
            if (Get(settings, "PointToHours") is float tick && tick > 0 && float.IsFinite(tick) && Math.Abs(tick * daily - 24) < 0.02)
                MinutesPerUnit = 60d * tick / scale;
            if (scale > 1 && Get(settings, "MiniTicksToHours") is float mini && mini > 0 && float.IsFinite(mini) && Math.Abs(mini * daily * scale - 24) < 0.02)
                MinutesPerUnit = 60d * mini;
        }
        catch { /* daily and mini-tick counts still determine the time conversion */ }
    }
    ActivityInfo? LiveAction(object manager, long clock, int daily, int scale)
    {
        if (!Flag(manager, "PerformingAction"))
        {
            actionKey = null;
            return null;
        }
        bool away = false;
        try
        {
            object? outside = Get(manager, "CurrentOutOfBaseAction");
            away = outside != null;
            object? action = outside ?? Get(manager, "RootAction");
            if (action == null)
            {
                actionKey = null;
                return null;
            }
            away |= Flag(action, "IsTravellingAction");
            var title = Display(action, "ActionName", away ? "Away" : "Action");
            var counter = Get(manager, "CurrentActionCounter") as int? ?? 0;
            var key = counter + "|" + Text(Get(action, "ActionName"), "LocalizationKey") + "|" + title;
            if (actionKey != key || clock < firstObserved)
            {
                firstObserved = clock;
                actionKey = key;
            }
            int ticks = Get(action, "TotalDaytimeCost") is int total && total > 0 ? total : Int(action, "DaytimeCost");
            int mini = Int(action, "MiniTicksCost");
            long cost = (long)ticks * scale + mini;
            if (mini < 0 || mini > scale || ticks < 0 || cost > (long)daily * scale)
                cost = 0;
            int left = (int)Math.Max(0, cost - (clock - firstObserved));
            return new(title, (int)cost, left, away);
        }
        catch
        {
            actionKey = null;
            return new(away ? "Away" : "Action", 0, 0, away);
        }
    }
}
