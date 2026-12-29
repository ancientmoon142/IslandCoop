// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using System.Reflection;
namespace Island;

public sealed partial class Overlay(Session state)
{
    MethodInfo? button;
    ConstructorInfo? rect;
    PropertyInfo? width, height;
    string ip = "", pin = "";
    int edit;
    bool showRoom;
    long bondUntil;
    string? notice;
    float x, y, w, step;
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
        float unit = w / columns;
        object area = rect!.Invoke(new object[] { x + unit * col, y + step * row, unit - 3, step - 4 });
        return (bool)button!.Invoke(null, new object[] { area, TextOf(text) })!;
    }
    static string Short(string text, int len) => text.Length <= len ? text : text[..len];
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
        Tap((edit == 1 ? T("Host IP   ", "房主地址   ") : T("Room code   ", "房间码   ")) + s + "_", 1);
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", "<" };
        for (int i = 0; i < keys.Length; i++)
        {
            if (!Tap(keys[i], 2 + i / 3, i % 3, 3))
                continue;
            if (i == 11)
            {
                if (s.Length > 0)
                    s = s[..^1];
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
    }
    public void Draw()
    {
        if (button == null)
            Bind();
        float sw = Convert.ToSingle(width!.GetValue(null)), sh = Convert.ToSingle(height!.GetValue(null));
        if (sw < 300 || sh < 240)
            return;
        step = Math.Clamp(Math.Min(sw, sh) / 10.6f, 21, 110);
        x = 12;
        y = step * .4f;
        w = Math.Min(sw - 24, Math.Max(220, step * 3.6f));
        if (state.Visible)
            w = Math.Min(sw - 24, Math.Max(250, step * 5.2f));
        int tabs = state.Active && state.Visible ? 3 : 2;
        if (Tap(state.Visible ? "Hide Co-op" : "Co-op", 0, 0, tabs))
        {
            state.Visible = !state.Visible;
            planning = false;
            showRoom = false;
            Clear();
            edit = 0;
            bondUntil = 0;
            notice = null;
            return;
        }
        if (state.Visible && Tap(zh ? "EN" : "中文 / CN", 0, tabs - 1, tabs))
        {
            zh = !zh;
            state.Game.UseLocalized = zh;
            Clear();
            bondUntil = 0;
            notice = null;
            return;
        }
        if (state.Active && state.Visible && Tap(state.CampOpen ? "Team" : "Camp", 0, 1, 3))
        {
            state.CampOpen = !state.CampOpen;
            planning = false;
            showRoom = false;
            bondUntil = 0;
            Clear();
            return;
        }
        if (!state.Visible)
            return;
        w = Math.Min(sw - 24, Math.Max(300, step * 7.5f));
        if (edit != 0)
        {
            Keypad();
            return;
        }
        if (!state.Active)
        {
            planning = false;
            showRoom = false;
            bondUntil = 0;
            Clear();
            var now = state.Current;
            Tap(now == null ? state.Game.State : Short(now.Who, 16) + " @ " + Short(now.Where, 20) + " / " + TextOf(state.Game.State), 1);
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
            Tap(notice ?? state.Message, 6);
            Tap(state.Game.CanSave ? T("Local save slot ", "本机存档 ") + state.Game.Slot + T(" / Bond off", " / 陪伴未启用") : T("Trusted Wi-Fi / Save not ready", "仅限可信网络 / 存档尚未就绪"), 7);
            if (Tap(T("Host storage   Island ", "房主仓库   营地 ") + state.Island + "   >", 8))
                state.NextIsland();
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
        Tap(state.Host ? state.Address : state.Message, 1, 0, 3);
        if (Tap(state.Host ? "PIN " + state.Code + "  >" : ip, 1, 1, 3) && state.Host)
        {
            showRoom = !showRoom;
            planning = false;
            Clear();
            bondUntil = 0;
            return;
        }
        if (state.Host && showRoom)
        {
            Tap(T("Host IP   ", "房主地址   ") + state.Address, 2);
            Tap(T("Room code   ", "房间码   ") + state.Code, 3);
            Tap(T("Check all four groups with guests", "让队友逐组核对以下校验码"), 4);
            Tap(state.Verification, 5);
            Tap(T("Different code? Cancel the join.", "校验码不一致时请取消连接"), 6);
            if (Tap(T("Back to team", "返回队伍"), 7))
                showRoom = false;
            return;
        }
        if (board == null)
        {
            string proof = state.Verification;
            if (proof.Length > 0)
            {
                Tap(T("Compare with the host screen", "请与房主屏幕核对下方校验码"), 2);
                Tap(proof, 3);
                if (Tap(T("Same code - connect", "完全一致，连接"), 4))
                    state.ConfirmHost(proof);
                if (Tap(T("Different - cancel", "不一致，取消"), 5))
                {
                    pin = "";
                    state.Close("Offline");
                }
            }
            else
                Tap(state.Message, 2);
            return;
        }
        if (planning)
        {
            DrawSchedule(board);
            return;
        }
        if (Tap(T("Team ", "队伍 ") + Minutes(board.Frontier) + T("   /   Together ", "   /   共同 ") + Minutes(board.Confirmed) + T("   /   Plan ", "   /   计划 ") + Minutes(board.Target) + T("   Schedule >", "   分工表 >"), 2))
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
            string place = (m.Nearby ? "*" : "") + Short(m.Where, 11);
            string job = m.Online ? (m.Action != null ? Short(m.Action.Title, 13) : TaskName(m.Job)) + " " + Minutes(m.Left) : TextOf("Offline");
            if (m.Call != Signal.None && m.Online)
                job += "   !" + SignalName(m.Call);
            string lag = m.At < board.Frontier ? T("   free ", "   空余 ") + Minutes(board.Frontier - m.At) : "";
            if (m.Online && m.Need is { } n)
                job += T("  Need ", "  缺 ") + ItemName(n.Item) + " x" + n.Count;
            if (Tap("#" + m.Slot + " " + who + " @ " + place + "   " + job + lag, row++) && m.Online && m.Nearby &&
                m.Need is { } request && state.Trade != null && state.Trade.Pending == null)
            {
                item = request.Item;
                state.CampOpen = true;
                facilities = false;
                Clear();
                bondUntil = 0;
                return;
            }
        }
        PlanControls();
        bool confirm = Room.Now < bondUntil;
        var bond = state.Effects ? T("Bond ON   -", "陪伴 已减 ") + state.Applied.ToString("0.##") : confirm ? "Apply to save? Tap again" : "Bond OFF";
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
        Tap(state.Current == null ? state.Game.State : state.EffectMessage.Length > 0 ? state.EffectMessage : state.Host ? state.Verification : state.Message, 8, 1, 2);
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
