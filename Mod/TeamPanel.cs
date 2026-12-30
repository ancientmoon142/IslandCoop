// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

public sealed partial class Overlay
{
    string GoalText(Goal goal, int length)
    {
        string label = goal.Title;
        if (goal.Card != null)
        {
            int index = Materials.Index(goal.Card);
            if (index >= 0)
                label = ItemName(index);
        }
        return IntentName(goal.Intent) + " " + Short(label, length) + (goal.Count > 1 ? " x" + goal.Count : "");
    }

    void DrawEntry(Handbook current, GuideEntry row)
    {
        string detail = row.OnHand is int present ?
            T("   Need ", "   所需 ") + row.Count + T("   Have ", "   现有 ") + present + T("   Short ", "   还缺 ") + row.Missing :
            "   " + CategoryName(row.Topic) + "   " + row.Detail;
        Line(row.Title + detail, 2);
        if (row.Source != null && Tap(T("Description", "查看说明"), 3, 0, 2))
        {
            Describe(row);
            return;
        }
        if (row.Source != null && history.Count < 6 && Tap(T("Related", "相关内容"), 3, 1, 2))
        {
            Visit(current, Shelf.Related, row);
            return;
        }
        if (state.Board == null)
        {
            Line(T("Start or join a LAN room to share a goal.", "联机后可以分享此目标"), 5);
            if (row.Perk != null)
            {
                ChangePerk(current, row);
                Line(bookMessage ?? T("Plan only   No perks unlocked", "规划用途 不会解锁或修改角色"), 9);
            }
            return;
        }
        if (Tap(T("Less 1", "减一"), 4, 0, 3)) amount = Math.Max(1, amount - 1);
        if (row.Missing is > 0 && row.Missing < row.Count)
        {
            if (Tap(T("Qty ", "数量 ") + amount + T("   Use gap", "   用缺额"), 4, 1, 3))
                amount = Compat.Clamp(row.Missing.Value, 1, 99);
        }
        else
            Line(T("Quantity ", "数量 ") + amount, 4, 1, 3);
        if (Tap(T("Add 1", "加一"), 4, 2, 3)) amount = Math.Min(99, amount + 1);
        Line(T("Post to team   replaces your previous request", "发给队友   会替换上一个目标或物资需求"), 5);
        for (int i = 0; i < intents.Length; ++i)
        {
            var action = (Intent)i;
            if (Tap(IntentName(action), 6 + i / 3, i % 3, 3))
            {
                bookMessage = state.Post(action, row.Topic, row.Title, amount, row.Card) ?
                    T("Shared   No card moved", "已分享 没有移动卡牌") :
                    T("Wait for trade or travel", "请等交接或旅行结束");
                return;
            }
        }
        if (Tap(T("Withdraw", "撤回目标"), 7, 2, 3))
        {
            state.Withdraw();
            bookMessage = T("Withdrawn", "已撤回");
            return;
        }
        if (row.Perk != null)
            ChangePerk(current, row);
        else if (row.Card != null && Materials.Index(row.Card) is int index && index >= 0 && state.Trade?.Pending == null)
        {
            if (Tap(T("Inspect in camp", "在仓库中查看"), 8))
                InspectSupply(index);
        }
        else
            Line(T("Goals do not run actions or change saves.", "发布目标不会代做动作或改写存档"), 8);
        Line(bookMessage ?? (state.Target != null ? GoalText(state.Target, 22) : T("No open goal", "尚未设置目标")), 9);
    }

    void InspectSupply(int index)
    {
        CloseGuide();
        state.ShowStock(null);
        state.CampOpen = true;
        facilities = false;
        item = index;
        bondUntil = 0;
    }

    void DrawPerson(View v)
    {
        var m = v.Members.FirstOrDefault(p => p.Slot == person);
        if (m == null || !m.Online)
        {
            Line("Offline", 2);
            return;
        }
        Line(m.Who + "     " + m.Where, 2);
        if (m.Role is { } feature)
        {
            string mode = feature.Safety is true ? T("   Safe mode", "   安全模式") : "";
            string level = feature.Difficulty is int score ? T("   Score ", "   难度 ") + score : "";
            string label = feature.Kind == Survivor.Other ? m.Who : RoleName(feature.Kind);
            Line(Short(label, 16) + T("   Day ", "   第 ") + feature.Day + T("", " 天") + mode, 3);
            Line(T("Perks ", "特质 ") + feature.Traits + level, 4);
        }
        if (m.Target is { } active)
        {
            Line(GoalText(active, 28) + "   " + CategoryName(active.Topic), 5);
            var helpers = v.Members.Where(p => p.Online && p.Helping == active.Token).Select(p => Seat(p.Slot));
            Line(T("Helping   ", "已认领   ") + string.Join(", ", helpers.DefaultIfEmpty("-")), 6);
            if (m.Slot == v.Slot)
            {
                if (Tap(T("Withdraw", "撤回目标"), 7))
                    state.Withdraw();
            }
            else
            {
                bool joined = state.Helping == active.Token;
                if (Tap(joined ? T("Cancel help", "取消认领") : T("I can help", "我来帮忙"), 7))
                    state.Assist(joined ? null : active.Token);
            }
            if (active.Card != null && Materials.Index(active.Card) is int index && index >= 0 && m.Nearby &&
                state.Trade?.Pending == null && Tap(T("Inspect in camp", "在仓库中查看"), 8))
                InspectSupply(index);
        }
        else
        {
            Line(m.Action?.Title ?? TaskName(m.Job), 5);
            Line(T("No open goal", "尚未设置目标"), 6);
            if (m.Slot == v.Slot && Tap(T("Job board", "选择工种"), 7))
                page = Page.Jobs;
        }
        if (m.Slot == v.Slot && state.Helping != null && Tap(T("Cancel help", "取消认领"), 9))
            state.Assist(null);
        else if (m.Slot != v.Slot && Tap(T("Match finish time", "对齐结束时间"), 9))
            state.FitPlan(m.Slot);
    }
}
