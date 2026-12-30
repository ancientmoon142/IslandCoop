// SPDX-License-Identifier: GPL-3.0-only
using UnityEngine;
namespace Island;

public sealed partial class Overlay
{
    GUIStyle? style;
    Font? font;
    bool searched;
    internal bool ShowButton { get; set; } = true;
    internal Rect Bounds { get; private set; }

    internal void SetLanguage(bool chinese) => state.Game.UseLocalized = zh = chinese;

    internal void ForgetRoom()
    {
        ResetView();
        if (state.Visible)
            Toggle();
        pin = "";
        showRoom = false;
        Clear();
    }

    internal void Release()
    {
        ResetView();
        if (font != null)
            UnityEngine.Object.Destroy(font);
        font = null;
        style = null;
    }

    bool Keyboard(Event e)
    {
        if (e.type != EventType.KeyDown)
            return false;
        if (e.keyCode == KeyCode.F8)
            Toggle();
        else if (!state.Visible)
            return false;
        else if (page != Page.Closed && e.keyCode == KeyCode.Escape)
            GuideBack();
        else if (searching && page == Page.List)
        {
            if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
                searching = false;
            else if (e.keyCode == KeyCode.Delete)
                search = "";
            else if (e.keyCode == KeyCode.Backspace && search.Length > 0)
                search = Game.Plain(search.Substring(0, search.Length - 1), 28);
            else if ((e.control || e.command) && e.keyCode == KeyCode.V)
            {
                try { search = Game.Plain(GUIUtility.systemCopyBuffer ?? "", 28); }
                catch { }
            }
            else if (!e.control && !e.command && e.character != '\0' && !char.IsControl(e.character) &&
                e.character is not ('<' or '>') && !char.IsSurrogate(e.character) && search.Length < 28)
                search += e.character;
            indexed = -1;
            pageNumber = 0;
        }
        else if (e.keyCode == KeyCode.Escape)
        {
            if (edit != 0)
                edit = 0;
            else
                Toggle();
        }
        else if (edit == 0)
            return false;
        else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            edit = 0;
        else if (e.keyCode == KeyCode.Tab)
            edit = 3 - edit;
        else
        {
            string text = edit == 1 ? ip : pin;
            int limit = edit == 1 ? 15 : 6;
            bool Allowed(char c) => c is >= '0' and <= '9' || edit == 1 && c == '.';
            if ((e.control || e.command) && e.keyCode == KeyCode.V)
            {
                try
                {
                    string value = (GUIUtility.systemCopyBuffer ?? "").Trim();
                    if (value.Length > 0 && value.Length <= limit && value.All(Allowed))
                        text = value;
                }
                catch { /* Clipboard access is optional, e.g. on the Steam Deck. */ }
            }
            else if (e.keyCode == KeyCode.Backspace && text.Length > 0)
                text = text.Substring(0, text.Length - 1);
            else if (e.keyCode == KeyCode.Delete)
                text = "";
            else if (Allowed(e.character) && text.Length < limit)
                text += e.character;
            if (edit == 1)
                ip = text;
            else
                pin = text;
        }
        e.Use();
        return true;
    }

    // Keep the ten rows available on a small Steam Deck screen, and avoid
    // occupying the whole play area when a high-resolution monitor is used.
    bool Layout()
    {
        if (Keyboard(Event.current))
            return false;
        int sw = Screen.width, sh = Screen.height;
        Bounds = default;
        if (sw < 300 || sh < 240 || !state.Visible && !ShowButton)
        {
            ResetView();
            return false;
        }
        float scale = Compat.Clamp(Math.Min(sw / 1600f, sh / 900f), .82f, 2f);
        step = Math.Min((sh - 20) / 10f, 44 * scale);
        x = y = Math.Min(16 * scale, 10);
        w = state.Visible ? Math.Min(sw - 2 * x, 560 * scale) : 224 * scale;
        original = bookView.Begin(sw, sh, state.Visible, PageTitle(), w, step);
        // Native controls consume input using their own GraphicRaycaster.
        if (original) return true;
        Bounds = new Rect(x - 4, y - 4, (state.Visible ? w : w / 2) + 5,
            (state.Visible ? 10 : 1) * step + 4);
        style ??= new GUIStyle(GUI.skin.button) { richText = false, wordWrap = true };
        if (zh && !searched)
        {
            searched = true;
            try
            {
                font = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans CJK SC", "WenQuanYi Micro Hei", "SimHei", "Arial"
                }, 16);
                if (font != null)
                    style.font = font;
            }
            catch { /* The language switch always includes an ASCII label. */ }
        }
        if (state.Visible)
            GUI.Box(Bounds, "");
        return true;
    }

    bool Tap(string text, int row, int col = 0, int columns = 1)
    {
        float unit = w / columns;
        var area = new Rect(x + unit * col, y + step * row, unit - 3, step - 4);
        string label = Render(text);
        if (!state.Visible)
            label += "   F8";
        if (original) return bookView.Put(label, row, col, columns);
        int size = (int)Compat.Clamp(step * .36f, 11, 30);
        style!.fontSize = size;
        while (style.fontSize > 10 && style.CalcHeight(new GUIContent(label), area.width) > area.height)
            style.fontSize--;
        return GUI.Button(area, label, style);
    }
}

// IMGUI does not block EventSystem clicks. Put a transparent raycast target
// over the panel only, without disabling the game's other canvases.
internal sealed class InputShield : IDisposable
{
    GameObject? root;
    RectTransform? hit;
    Rect last;
    bool failed;
    readonly Action<string> warn;

    internal InputShield(Action<string> warn) => this.warn = warn;

    void Create()
    {
        var raycaster = Type.GetType("UnityEngine.UI.GraphicRaycaster, UnityEngine.UI", true)!;
        var image = Type.GetType("UnityEngine.UI.Image, UnityEngine.UI", true)!;
        root = new GameObject("IslandCoop Input", typeof(RectTransform), typeof(Canvas), raycaster);
        UnityEngine.Object.DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var child = new GameObject("Panel", typeof(RectTransform));
        hit = (RectTransform)child.transform;
        hit.SetParent(root.transform, false);
        hit.anchorMin = hit.anchorMax = hit.pivot = new Vector2(0, 1);
        var target = child.AddComponent(image);
        image.GetProperty("color")!.SetValue(target, Color.clear);
        image.GetProperty("raycastTarget")!.SetValue(target, true);
    }

    internal void Fit(Rect area)
    {
        if (failed)
            return;
        try
        {
            if (area.width <= 0)
            {
                if (root != null && root.activeSelf)
                    root.SetActive(false);
                return;
            }
            if (root == null)
            {
                last = default;
                Create();
            }
            if (!root!.activeSelf)
                root.SetActive(true);
            if (last.x != area.x || last.y != area.y || last.width != area.width || last.height != area.height)
            {
                hit!.anchoredPosition = new Vector2(area.x, -area.y);
                hit.sizeDelta = new Vector2(area.width, area.height);
                last = area;
            }
        }
        catch (Exception e)
        {
            Dispose();
            failed = true;
            warn("Could not block game UI behind the overlay: " + e.GetBaseException().GetType().Name);
        }
    }

    public void Dispose()
    {
        if (root != null)
            UnityEngine.Object.Destroy(root);
        root = null;
        hit = null;
    }
}
