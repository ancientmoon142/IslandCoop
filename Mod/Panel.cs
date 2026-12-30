// SPDX-License-Identifier: GPL-3.0-only
namespace Island;
public sealed partial class Overlay
{
    int item, member;
    bool facilities;
    string? pendingAction;
    long expires;
    Guid lastRoom;
    string lastSite = "";
    void Clear()
    {
        leaveRisk = LeaveRisk.None;
        pendingAction = null;
        expires = 0;
    }
    bool Twice(string id, string label, string ask, int row, int column, int columns)
    {
        bool confirmed = pendingAction == id && Room.Now < expires;
        if (!Tap(confirmed ? ask : label, row, column, columns))
            return false;
        if (confirmed)
        {
            Clear();
            return true;
        }
        pendingAction = id;
        expires = Room.Now + 4500;
        return false;
    }
    void DrawCamp(View v)
    {
        if (v.Room != lastRoom || lastSite != state.Current?.Site)
        {
            knownNames.Clear();
            lastRoom = v.Room;
            lastSite = state.Current?.Site ?? "";
            Clear();
            member = 0;
        }
        if (Tap("Supplies", 1, 0, 4))
        {
            state.ShowStock(null);
            facilities = false;
            Clear();
            return;
        }
        if (Tap(T("More stock", "扩展仓库"), 1, 1, 4))
        {
            More(false);
            return;
        }
        if (Tap("Island", 1, 2, 4))
        {
            state.ShowStock(null);
            facilities = true;
            Clear();
            return;
        }
        if (Tap(T("Island guide", "岛屿手册"), 1, 3, 4))
        {
            state.ShowStock(null);
            OpenGuide();
            return;
        }
        if (facilities)
        {
            member %= v.Members.Length;
            var m = v.Members[member];
            if (Tap(Seat(m.Slot) + " " + m.Who + "     " + m.Where, 2))
            {
                member = (member + 1) % v.Members.Length;
                Clear();
                return;
            }
            Line(T("Weather    ", "天气    ") + (m.Scene?.Weather ?? T("Unknown", "未知")), 3);
            string list = m.Scene?.Buildings ?? "-";
            Line(T("Base   ", "设施   ") + Short(list, 36), 4);
            if (list.Length > 36)
                Line(Short(list.Substring(36), 42), 5);
            Line(T("Project   ", "建造   ") + Short(m.Scene?.Project ?? "-", 35), 6);
            Line(!m.Online ? "Offline" : m.Action != null ? Short(m.Action.Title, 26) + "  " + Minutes(m.Action.Remaining) : T("Plan   ", "计划   ") + TaskName(m.Job) + "  " + Minutes(m.Left), 7);
        }
        else
        {
            if (v.Camp == null || state.Trade == null)
            {
                Line(state.Game.CanSave ? "Camp storage unavailable" : "Save your game first", 2);
            }
            else
            {
                var c = v.Camp;
                var move = state.Trade.Pending;
                if (move?.Order.Extra != null || move == null && state.StockPage != null)
                {
                    DrawMore(c, state.Trade);
                    return;
                }
                if (move != null)
                    item = move.Order.Item;
                if (item < 0 || item >= Materials.Count)
                    item = 0;
                int local = state.Loose.FirstOrDefault(b => b.Item == item)?.Count ?? 0;
                string kind = Materials.Facility(item) ? T("  fixed site", "  固定地点") : "";
                Line(Short(state.Current?.Where ?? "-", 18) + "   " + ItemName(item) + kind, 2);
                Line(T("Loose ", "地面 ") + local + T("   Shared ", "   共享 ") + c.Stock[item], 3);
                if (move == null)
                {
                    if (Tap(T("Prev", "上一个"), 4, 0, 3))
                    {
                        item = (item + Materials.Count - 1) % Materials.Count;
                        Clear();
                        return;
                    }
                    if (Tap("In stock", 4, 1, 3))
                    {
                        for (int i = 1; i <= Materials.Count; i++)
                        {
                            int k = (item + i) % Materials.Count;
                            if (c.Stock[k] > 0 || state.Loose.Any(b => b.Item == k))
                            {
                                item = k;
                                break;
                            }
                        }
                        Clear();
                        return;
                    }
                    if (Tap(T("Next", "下一个"), 4, 2, 3))
                    {
                        item = (item + 1) % Materials.Count;
                        Clear();
                        return;
                    }
                    if (local > 0)
                    {
                        if (Twice("put" + item, "Store 1", "Remove and save", 5, 0, 2))
                            state.Transfer(Direction.Store, item);
                    }
                    else
                        Line("No loose card", 5, 0, 2);
                    if (c.Stock[item] > 0)
                    {
                        if (Twice("take" + item, "Take 1", "Receive and save", 5, 1, 2))
                            state.Transfer(Direction.Take, item);
                    }
                    else
                        Line("Chest empty", 5, 1, 2);
                    int qty = state.Need?.Item == item ? state.Need.Count : 0;
                    if (Tap(T("Need ", "求材料 ") + qty + T(" Add", " 增加"), 6, 0, 3))
                    {
                        Clear();
                        state.AskFor(item, 1);
                        return;
                    }
                    if (Tap(T("Need less", "需求减 1"), 6, 1, 3))
                    {
                        Clear();
                        state.AskFor(item, -1);
                        return;
                    }
                    if (Tap(T("Clear need", "撤回需求"), 6, 2, 3))
                    {
                        Clear();
                        state.AskFor(item, 0);
                        return;
                    }
                }
                else
                {
                    Line((move.Order.Direction == Direction.Store ? T("Store", "存入") : T("Take", "领取")) + T(" 1   Before ", " 1   原来地面有 ") + move.Before.Count + T(" loose", " 件"), 4);
                    if (state.Trade.Review)
                    {
                        if (Twice("moved", "Card moved", "Confirm and save", 5, 0, 2))
                            state.Resolve(true);
                        if (Twice("unchanged", "No change", "Confirm unchanged?", 5, 1, 2))
                            state.Resolve(false);
                        Line("Check your game before choosing", 6);
                    }
                    else
                        Line(T("Order    ", "交接    ") + TextOf(move.State.ToString()), 5);
                }
                Line(Short(state.Trade.Status, 48), 7);
            }
        }
        int cost = state.RestUnits;
        if (cost > 0 && cost <= state.Gap && state.Trade?.Pending == null)
        {
            if (Twice("rest" + cost, T("Rest ", "休息 ") + Minutes(cost), T("Spend ", "耗时 ") + Minutes(cost) + "?", 8, 0, 2))
                state.CatchUp();
        }
        else
            Line("Rest unavailable", 8, 0, 2);
        Line(T("Free ", "空余 ") + Minutes(state.Gap), 8, 1, 2);
        Line(state.CampMessage.Length > 0 ? state.CampMessage : state.Message, 9);
    }
}
