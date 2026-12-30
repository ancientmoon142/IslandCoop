// SPDX-License-Identifier: GPL-3.0-only
public class OptionsMenu : UnityEngine.Component { }
public class DynamicFontText : UnityEngine.Component
{
    public string FontID = "Fixture";
}
public class FontSettings
{
    public object FontObject;
    public object FontMat { get; set; }
}
public static class FontsManager
{
    public static FontSettings Selected;
    public static FontSettings GetSettingsForID(string id) => id == "Fixture" ? Selected : null;
}

namespace UnityEngine.EventSystems
{
    public class EventSystem : Component
    {
        public static EventSystem current { get; set; }
    }
}

namespace TMPro
{
    public enum TextAlignmentOptions { Center }
    public enum TextOverflowModes { Truncate }
    public class TextMeshProUGUI : UnityEngine.Component
    {
        public object font { get; set; }
        public object fontSharedMaterial { get; set; }
        public UnityEngine.Color color { get; set; }
        public int fontStyle { get; set; }
        public float fontSizeMin { get; set; }
        public float fontSizeMax { get; set; }
        public float fontSize { get; set; }
        public bool enableWordWrapping { get; set; }
        public bool enableAutoSizing { get; set; }
        public bool richText { get; set; }
        public bool raycastTarget { get; set; }
        public string text { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public TextOverflowModes overflowMode { get; set; }
    }
}
