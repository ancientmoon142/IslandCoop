// SPDX-License-Identifier: GPL-3.0-only
namespace UnityEngine;

public class ExitGUIException : Exception { }
public enum EventType { KeyDown = 4, Repaint = 7, Used = 12 }
public class Event
{
    public static Event current { get; set; } = new();
    public EventType type { get; set; } = EventType.Repaint;
    public KeyCode keyCode { get; set; }
    public char character { get; set; }
    public bool control { get; set; }
    public bool command { get; set; }
    public void Use() => type = EventType.Used;
}
public class GUIContent
{
    public GUIContent(string label) { }
}
public class GUISkin
{
    public GUIStyle button => new(null);
}
public class GUIStyle
{
    public GUIStyle(GUIStyle source) { }
    public bool richText { get; set; }
    public bool wordWrap { get; set; }
    public int fontSize { get; set; }
    public Font font { get; set; }
    public float CalcHeight(GUIContent content, float width) => fontSize;
}
public static class GUIUtility
{
    public static string systemCopyBuffer { get; set; }
}
public static class GUI
{
    public static string Click;
    public static readonly List<string> Labels = new();
    public static GUISkin skin => new();
    public static int depth { get; set; }

    public static void Box(Rect area, string text)
    {
        if (area.x < 0 || area.y < 0 || area.x + area.width > Screen.width || area.y + area.height > Screen.height)
            throw new Exception("Menu bounds");
    }

    public static bool Button(Rect area, string label, GUIStyle style)
    {
        Box(area, label);
        if (style.richText)
            throw new Exception("Untrusted text rendered as markup");
        if (label.IndexOfAny(new[] { '\u00b7', '\u2022', '\u3002', '/', '\u3001', '\uff0c', '|' }) >= 0)
            throw new Exception("Unwanted separator in desktop menu");
        Labels.Add(label);
        if (Click == null || !label.StartsWith(Click, StringComparison.Ordinal))
            return false;
        Click = null;
        return true;
    }
}
