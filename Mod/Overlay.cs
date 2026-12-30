// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using System.Reflection;
namespace Island;

public sealed partial class Overlay(Session state)
{
    public Action<bool>? LanguageChanged { get; set; }
    readonly Visuals.NativeBook bookView = new(32764, state.ReportInterface);
    bool original;
    string PageTitle() => page != Page.Closed ? T("Island guide", "岛屿手册") :
        state.CampOpen && state.Active ? T("Camp", "营地") :
        state.Active ? T("Team", "队伍") : T("Island Coop", "岛屿联机");

    internal void ResetView()
    {
        bookView.Reset();
        original = false;
    }
    void Line(string text, int row, int col = 0, int columns = 1)
    {
        if (original) bookView.Put(Render(text), row, col, columns, false);
        else Tap(text, row, col, columns);
    }
    string ip = "", pin = "";
    int edit;
    bool showRoom;
    long bondUntil;
    string? notice;
    float x, y, w, step;
#if !ISLAND_DESKTOP
    MethodInfo? button;
    ConstructorInfo? rect;
    PropertyInfo? width, height;
    static Type Get(string type, string module)
    {
        string assembly = "UnityEngine." + module, name = "UnityEngine." + type;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            if (a.GetName().Name == assembly && a.GetType(name, false) is { } found)
                return found;
        return Type.GetType(name + ", " + assembly, true)!;
    }
    void Bind()
    {
        Type gui = Get("GUI", "IMGUIModule"), box = Get("Rect", "CoreModule"), screen = Get("Screen", "CoreModule");
        var f = typeof(float);
        rect = box.GetConstructor(new[] { f, f, f, f });
        width = screen.GetProperty("width");
        height = screen.GetProperty("height");
        button = gui.GetMethod("Button", BindingFlags.Public | BindingFlags.Static, null, new[] { box, typeof(string) }, null);
        if (rect == null || button == null || height == null || width == null)
            throw new NotSupportedException();
    }
    bool Tap(string text, int row, int col = 0, int columns = 1)
    {
        if (original) return bookView.Put(Render(text), row, col, columns);
        float unit = w / columns;
        object area = rect!.Invoke(new object[] { x + unit * col, y + step * row, unit - 3, step - 4 });
        return (bool)button!.Invoke(null, new object[] { area, Render(text) })!;
    }
#endif
    static string Short(string text, int len) => text.Length <= len ? text : Game.Plain(text, len);
    string Minutes(long ticks)
    {
        var r = state.Current;
        if (r == null)
            return "-";
        double m = ticks * state.Game.MinutesPerUnit;
        return m.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "m";
    }
    void Keypad()
    {
        string s = edit == 1 ? ip : pin;
        Line((edit == 1 ? T("Host IP   ", "房主地址   ") : T("Room code   ", "房间码   ")) + s, 1);
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", "<" };
        for (int i = 0; i < keys.Length; i++)
        {
            if (!Tap(i == 9 ? T("Dot", "点") : i == 11 ? T("Erase", "退格") : keys[i], 2 + i / 3, i % 3, 3))
                continue;
            if (i == 11)
            {
                if (s.Length > 0)
                    s = s.Substring(0, s.Length - 1);
            }
            else if (i == 9)
            {
                if (edit == 1 && s.Length < 15)
                    s += ".";
            }
            else if (s.Length < (edit == 1 ? 15 : 6))
                s += keys[i];
            if (edit == 1)
                ip = s;
            else
                pin = s;
            return;
        }
        if (Tap("Clear", 6, 0, 2))
        {
            if (edit == 1)
                ip = "";
            else
                pin = "";
        }
        if (Tap("Done", 6, 1, 2))
            edit = 0;
#if ISLAND_DESKTOP
        Line(T("Ctrl V paste     Tab switch     Enter done", "Ctrl V 粘贴     Tab 切换     回车完成"), 7);
#endif
    }
    public void Toggle()
    {
        CloseGuide();
        state.Visible = !state.Visible;
        planning = false;
        showRoom = false;
        Clear();
        edit = 0;
        bondUntil = 0;
        notice = null;
    }

    public void Draw()
    {
#if ISLAND_DESKTOP
        if (!Layout())
            return;
#else
        if (button == null)
            Bind();
        float sw = Convert.ToSingle(width!.GetValue(null)), sh = Convert.ToSingle(height!.GetValue(null));
        if (sw < 300 || sh < 240)
        {
            ResetView();
            return;
        }
        step = Compat.Clamp(Math.Min(sw, sh) / 10.6f, 21, 110);
        x = 12;
        y = step * .4f;
        w = Math.Min(sw - 24, Math.Max(220, step * 3.6f));
        if (state.Visible)
            w = Math.Min(sw - 24, Math.Max(250, step * 5.2f));
        original = bookView.Begin(sw, sh, state.Visible, PageTitle(),
            Math.Min(sw - 24, Math.Max(300, step * 7.5f)), step);
#endif
        try
        {
#if ISLAND_DESKTOP
            Contents(0);
#else
            Contents(sw);
#endif
        }
        finally { if (original) bookView.End(); }
    }

    void Contents(float sw)
    {
        int tabs = state.Active && state.Visible ? 3 : 2;
        if (Tap(state.Visible ? "Hide Coop" : "Coop", 0, 0, tabs))
        {
            Toggle();
            return;
        }
        if (state.Visible && Tap(zh ? "EN" : "中文   CN", 0, tabs - 1, tabs))
        {
            CloseGuide();
            zh = !zh;
            state.Game.UseLocalized = zh;
            LanguageChanged?.Invoke(zh);
            Clear();
            bondUntil = 0;
            notice = null;
            return;
        }
        if (state.Active && state.Visible && Tap(state.CampOpen ? "Team" : "Camp", 0, 1, 3))
        {
            CloseGuide();
            state.ShowStock(null);
            state.CampOpen = !state.CampOpen;
            planning = false;
            showRoom = false;
            bondUntil = 0;
            Clear();
            return;
        }
        if (!state.Visible)
            return;
#if !ISLAND_DESKTOP
        w = Math.Min(sw - 24, Math.Max(300, step * 7.5f));
#endif
        if (edit != 0)
        {
            Keypad();
            return;
        }
        if (page != Page.Closed)
        {
            DrawGuide();
            return;
        }
        if (!state.Active)
        {
            planning = false;
            showRoom = false;
            bondUntil = 0;
            Clear();
            var now = state.Current;
            Line(now == null ? state.Game.State : Short(now.Who, 16) + "   " + Short(now.Where, 20) + "   " + TextOf(state.Game.State), 1);
            if (Tap("Host LAN", 2))
            {
                notice = null;
                state.Begin();
                return;
            }
            if (Tap(T("Host IP   ", "房主地址   ") + (ip == "" ? T("Tap to enter", "点击输入") : ip), 3))
            {
                edit = 1;
                notice = null;
                return;
            }
            if (Tap(T("Room code   ", "房间码   ") + (pin == "" ? T("6 digits", "6 位数字") : pin), 4))
            {
                edit = 2;
                notice = null;
                return;
            }
            if (Tap("Join LAN", 5))
            {
                if (!IPAddress.TryParse(ip, out var addr) || addr.ToString() != ip || !Wire.Local(addr))
                {
                    notice = "Check private IPv4";
                    return;
                }
                notice = null;
                state.Begin(addr, pin);
                if (state.Active)
                    pin = "";
                return;
            }
            Line(notice ?? state.Message, 6);
            Line(state.Game.CanSave ? T("Local save slot ", "本机存档 ") + state.Game.Slot + T("   Bond off", "   陪伴未启用") : T("Trusted Wi-Fi   Save not ready", "仅限可信网络   存档尚未就绪"), 7);
            if (Tap(T("Host storage   Island ", "房主仓库   营地 ") + state.Island, 8))
                state.NextIsland();
            if (Tap(T("Island guide   Survivors", "岛屿手册   角色与开局"), 9))
                OpenGuide();
            return;
        }
        var board = state.Board;
        if (DrawExit(board))
            return;
        if (state.CampOpen && board != null)
        {
            DrawCamp(board);
            return;
        }
        if (Tap("Leave", 1, 2, 3))
        {
            RequestExit(board, LeaveRisk.None);
            return;
        }
        Line(state.Host ? state.Address : state.Message, 1, 0, 3);
        if (!state.Host)
            Line(ip, 1, 1, 3);
        else if (Tap("PIN " + state.Code, 1, 1, 3))
        {
            showRoom = !showRoom;
            planning = false;
            Clear();
            bondUntil = 0;
            return;
        }
        if (state.Host && showRoom)
        {
            if (Tap(T("Host IP   ", "房主地址   ") + state.Address +
                (state.HasNextAddress ? T("   Next IP", "   切换网卡") : ""), 2))
                state.NextAddress();
            Line(T("Room code   ", "房间码   ") + state.Code, 3);
            Line(T("Check all four groups with guests", "让队友逐组核对以下校验码"), 4);
            Line(state.Verification, 5);
            Line(T("Different code? Cancel the join.", "校验码不一致时请取消连接"), 6);
            if (state.Address == "LAN IPv4")
                Line(T("Find the private IPv4 in network settings", "请在系统网络设置中查看本机局域网 IPv4"), 8);
            if (Tap(T("Back to team", "返回队伍"), 7))
                showRoom = false;
            return;
        }
        if (board == null)
        {
            string proof = state.Verification;
            if (proof.Length > 0)
            {
                Line(T("Compare with the host screen", "请与房主屏幕核对下方校验码"), 2);
                Line(proof, 3);
                if (Tap(T("Same code - connect", "完全一致 连接"), 4))
                    state.ConfirmHost(proof);
                if (Tap(T("Different - cancel", "不一致 取消"), 5))
                {
                    pin = "";
                    state.Close("Offline");
                }
            }
            else
                Line(state.Message, 2);
            return;
        }
        if (planning)
        {
            DrawSchedule(board);
            return;
        }
        if (Tap(T("Team ", "队伍 ") + Minutes(board.Frontier) + T("   Together ", "   共同 ") + Minutes(board.Confirmed) + T("   Plan ", "   计划 ") + Minutes(board.Target) + T("   Schedule >", "   分工表 >"), 2))
        {
            planning = true;
            bondUntil = 0;
            Clear();
            return;
        }
        int row = 3;
        foreach (var m in board.Members)
        {
            string who = m.Slot == board.Slot ? T("You", "我") : Short(m.Who, 10);
            string place = (m.Nearby ? T("Near ", "同地 ") : "") + Short(m.Where, 11);
            string job = m.Online ? (m.Action != null ? Short(m.Action.Title, 13) : TaskName(m.Job)) + " " + Minutes(m.Left) : TextOf("Offline");
            if (m.Call != Signal.None && m.Online)
                job += "   " + SignalName(m.Call);
            string lag = m.At < board.Frontier ? T("   free ", "   空余 ") + Minutes(board.Frontier - m.At) : "";
            if (m.Online && m.Need is { } n)
                job += T("  Need ", "  缺 ") + ItemName(n.Item) + " x" + n.Count;
            if (m.Online && m.Target != null)
                job = GoalText(m.Target, 16);
            if (m.Online && m.Helping != null)
                job += T("   Helping", "   已认领");
            if (Tap(Seat(m.Slot) + " " + who + "   " + place + "   " + job + lag, row++) && m.Online)
            {
                if (m.Nearby && m.Need is { } request && state.Trade != null && state.Trade.Pending == null)
                    InspectSupply(request.Item);
                else if (m.Need == null)
                    OpenGuide(m.Slot);
                return;
            }
        }
        PlanControls();
        bool confirm = Room.Now < bondUntil;
        var bond = state.Effects ? T("Bond ON   reduced ", "陪伴 已减 ") + state.Applied.ToString("0.##") : confirm ? "Apply to save? Tap again" : "Bond OFF";
        if (Tap(bond, 8, 0, 2))
        {
            if (state.Effects || confirm)
            {
                state.ToggleEffects();
                bondUntil = 0;
            }
            else
                bondUntil = Room.Now + 4500;
        }
        Line(state.Current == null ? state.Game.State : state.EffectMessage.Length > 0 ? state.EffectMessage : state.Host ? state.Verification : state.Message, 8, 1, 2);
        if (Tap(T("Call  ", "信号  ") + SignalName(state.Call), 9, 0, 3))
        {
            state.SignalNext();
            return;
        }
        if (Tap("Clear call", 9, 1, 3))
        {
            state.ClearSignal();
            return;
        }
        if (Tap("Fit", 9, 2, 3))
            state.FitPlan();
    }
}
