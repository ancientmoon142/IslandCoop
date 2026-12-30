// SPDX-License-Identifier: GPL-3.0-only
using Island;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using U = UnityEngine.Object;

// Use distinct opaque sentinels instead of any game assets. The fixture models
// component ownership, page geometry and uGUI events, not pixel rendering.
internal sealed class MenuScene : IDisposable
{
    readonly int oldWidth = Screen.width, oldHeight = Screen.height;
    public readonly GameObject Options;
    public readonly Image Paper;
    public readonly Button Style;
    public readonly TextMeshProUGUI Label;
    public int Invocations;
    public static IEnumerable<GameObject> Visible => GameObject.Record.Where(o => o.activeInHierarchy);
    public static IEnumerable<TextMeshProUGUI> Labels => Visible.Select(o => o.GetComponent<TextMeshProUGUI>()).Where(o => o != null);

    static GameObject Node(GameObject parent, string name)
    {
        var item = new GameObject(name);
        item.transform.SetParent(parent?.transform, false);
        return item;
    }
    static Image ImageAt(GameObject parent, string name)
    {
        var image = (Image)Node(parent, name).Attach(typeof(Image));
        image.sprite = new object();
        image.material = new object();
        image.type = 1;
        return image;
    }
    static TextMeshProUGUI TextAt(GameObject parent, string name)
    {
        var text = (TextMeshProUGUI)Node(parent, name).Attach(typeof(TextMeshProUGUI));
        text.font = new object();
        text.fontSharedMaterial = new object();
        text.text = "Template";
        text.richText = true;
        return text;
    }
    public MenuScene()
    {
#if ISLAND_DESKTOP
        Event.current = new Event();
        // Load the split module before the reflection-only bridge runs.
        _ = new Canvas();
#endif
        Screen.width = 1280;
        Screen.height = 720;
        GUI.Click = null;
        var prefab = new GameObject("MainCanvas");
        prefab.Attach(typeof(OptionsMenu));
        prefab.SetActive(false);
        Options = Node(Node(new GameObject("MainCanvas"), "Main"), "OptionsMenu");
        Options.SetActive(false);
        var body = Node(Options, "ShadowAndPopupWithTitle");
        var cover = ImageAt(body, "BookCover").gameObject;
        ImageAt(cover, "CoverFrame");
        ImageAt(cover, "PageShadow");
        Paper = ImageAt(cover, "Page");
        ImageAt(cover, "Frame");
        ImageAt(body, "Rings");
        var content = Node(body, "Content");
        TextAt(ImageAt(content, "Title").gameObject, "Text");
        var list = Node(Node(Node(content, "VerticalScrollView"), "Viewport"), "OptionsContent");
        TextAt(Node(list, "FontSet"), "FontSetLabel");
        var sample = ImageAt(list, "DefaultOptionsButton").gameObject;
        ImageAt(sample, "ButtonFill");
        var highlight = ImageAt(sample, "InteractionImage");
        Label = TextAt(sample, "ButtonText");
        Label.gameObject.Attach(typeof(DynamicFontText));
        Style = (Button)Node(sample, "ButtonObject").Attach(typeof(Button));
        Style.transition = 1;
        Style.colors = new object();
        Style.spriteState = new object();
        Style.targetGraphic = highlight;
        Style.onClick.Attach(() => Invocations++);
        EventSystem.current = new EventSystem();
        Resources.Templates = new U[] { prefab.GetComponent<OptionsMenu>(), Options.Attach(typeof(OptionsMenu)) };
        GameObject.Record = new();
    }

    public static Button Face(TextMeshProUGUI item) =>
        item.transform.parent.gameObject.name == "Entry" ? item.transform.parent.GetChild(0).gameObject.GetComponent<Button>() : null;
    public static Button Find(string label) => Labels.Where(t => t.text.StartsWith(label, StringComparison.Ordinal))
        .Select(Face).FirstOrDefault(b => b != null && b.gameObject.activeInHierarchy);

    public static void Press(Action draw, string label)
    {
        draw();
        if (!Fits()) throw new Exception("Overlapping or out of bounds in-game controls");
        var button = Find(label) ?? throw new Exception("Original button unavailable " + (label.Length == 1 ? "keypad" : label));
        button.onClick.Invoke();
        draw();
        draw();
    }

    public static bool Fits()
    {
        var rects = Visible.Where(o => o.name is "BookCover" or "Entry").Select(o => (RectTransform)o.transform).ToList();
        bool FitsScreen(RectTransform r)
        {
            float x = r.anchoredPosition.x, y = -r.anchoredPosition.y;
            return r.sizeDelta.x > 0 && r.sizeDelta.y > 0 && x >= 0 && y >= 0 &&
                x + r.sizeDelta.x <= Screen.width && y + r.sizeDelta.y <= Screen.height;
        }
        bool NoOverlap(RectTransform a, RectTransform b) =>
            a.anchoredPosition.x + a.sizeDelta.x <= b.anchoredPosition.x ||
            b.anchoredPosition.x + b.sizeDelta.x <= a.anchoredPosition.x ||
            -a.anchoredPosition.y + a.sizeDelta.y <= -b.anchoredPosition.y ||
            -b.anchoredPosition.y + b.sizeDelta.y <= -a.anchoredPosition.y;
        var buttons = rects.Where(t => t.name == "Entry").ToList();
        return buttons.Count > 0 && rects.All(FitsScreen) &&
            buttons.All(a => buttons.All(b => a == b || NoOverlap(a, b)));
    }

    public void Dispose()
    {
        FontsManager.Selected = null;
        Resources.Templates = Array.Empty<U>();
        EventSystem.current = null;
        GameObject.Record = null;
        GUI.Click = null;
        Screen.width = oldWidth;
        Screen.height = oldHeight;
    }
}

public static partial class Tests
{
    static void NativeMenuCases()
    {
        using var scene = new MenuScene();
        var log = new List<string>();
        var session = new Session(new Game(), null, log.Add);
        var panel = new Overlay(session);
        void Reset() => typeof(Overlay).GetMethod("ResetView", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance).Invoke(panel, null);
        void Tap(string label) => MenuScene.Press(panel.Draw, label);
        var caption = typeof(Overlay).GetMethod("Caption", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Static);
        Ok((string)caption.Invoke(null, new object[] { "岛\u00b7屿\u3002 / 补给\U0001f334\U00020001", true }) ==
            "岛 屿 补给 \U00020001", "display separators removed while preserving supplementary CJK letters");
        GUI.Click = "Coop";
        panel.Draw();
        Ok(GUI.Click == "Coop" && !session.Visible && MenuScene.Find("Coop") != null &&
            MenuScene.Visible.Single(o => o.GetComponent<Canvas>() != null).GetComponent<Canvas>().sortingOrder == 32764,
            "live game canvas picked ahead of inactive prefab and fallback   " + string.Join(" ", log));
        GUI.Click = null;
        var first = MenuScene.Find("Coop");
        first.onClick.Invoke();
        first.onClick.Invoke();
        Ok(!session.Visible, "native callbacks queue only one action until the plugin frame");
        panel.Draw();
        panel.Draw();
        var paper = MenuScene.Visible.Single(o => o.name == "Page").GetComponent<Image>();
        var entry = MenuScene.Labels.Single(t => t.text.StartsWith("Host LAN"));
        var face = MenuScene.Face(entry);
        Ok(session.Visible && MenuScene.Fits() && paper.sprite == scene.Paper.sprite && paper.material == scene.Paper.material &&
            paper.type == scene.Paper.type && !paper.raycastTarget &&
            MenuScene.Visible.Any(o => o.name == "BookCover" && o.GetComponent<Image>().raycastTarget),
            "stock book page and raycast surface come from the live menu");
        Ok(entry.font == scene.Label.font && entry.fontSharedMaterial == scene.Label.fontSharedMaterial &&
            !entry.richText && entry.enableAutoSizing && !entry.raycastTarget &&
            face.colors == scene.Style.colors && face.targetGraphic.sprite == scene.Style.targetGraphic.sprite &&
            face.targetGraphic != scene.Style.targetGraphic && face.navigation.mode == Navigation.Mode.None,
            "original fonts materials and button states with independent callbacks");
        var line = MenuScene.Labels.First(t => t.text.StartsWith("Trusted"));
        Ok(!MenuScene.Face(line).gameObject.activeSelf && !line.raycastTarget, "information rows cannot act as controls");
        MenuScene.Find("Hide Coop").onClick.Invoke();
        foreach (var size in new[] { (320, 240), (720, 1600), (1280, 720), (3440, 1440) })
        {
            (Screen.width, Screen.height) = size;
            panel.Draw();
            Ok(session.Visible && MenuScene.Fits(), "notebook geometry and stale tap rejection " + size.Item1 + "x" + size.Item2);
        }
        Tap("中文");
        Tap("房主地址");
        Tap("1");
        Tap("点");
        Tap("2");
        Ok(MenuScene.Labels.Any(t => t.text.EndsWith("1.2")) && MenuScene.Fits(), "native localized keypad accepts literal IPv4 digits");
        Tap("完成");
        Tap("岛屿手册");
        Tap("角色与开局");
        Ok(new[] { "猎人", "农夫", "游客", "人鱼", "自建角色" }.All(n => MenuScene.Find(n) != null) &&
            MenuScene.Labels.Any(t => t.text == "岛屿手册") && MenuScene.Fits() &&
            MenuScene.Labels.All(t => t.text.IndexOfAny(new[] { '\u00b7', '\u2022', '\u3002', '/', '\u3001', '\uff0c', '|' }) < 0),
            "four presets and a custom survivor in the localized game notebook");
        int total = GameObject.Record.Count;
        for (int i = 0; i < 30; i++) panel.Draw();
        Ok(GameObject.Record.Count == total && scene.Invocations == 0 && !scene.Options.activeSelf &&
            scene.Label.text == "Template" && scene.Label.richText, "steady frames reuse controls without editing or invoking game settings");
        Tap("关闭手册");
        Tap("EN");
        EventSystem.current = null;
        GUI.Click = "Hide Coop";
        panel.Draw();
        Ok(!session.Visible && GUI.Click == null && !MenuScene.Visible.Any(), "fallback after input loss removes every live raycast target");
        EventSystem.current = new EventSystem();
        FontsManager.Selected = new FontSettings { FontObject = new object(), FontMat = new object() };
        Reset();
        panel.Draw();
        Ok(MenuScene.Find("Coop") != null && MenuScene.Find("Coop") != first, "reentering a scene binds a fresh book");
        var localized = MenuScene.Labels.Single();
        Ok(localized.font == FontsManager.Selected.FontObject && localized.fontSharedMaterial == FontsManager.Selected.FontMat &&
            scene.Label.font != localized.font, "honor live game font preference before the inactive menu opens");
        first.onClick.Invoke();
        panel.Draw();
        Ok(!session.Visible, "old scene callbacks cannot open a new panel");
        Reset();
        object sprite = scene.Paper.sprite;
        scene.Paper.sprite = null;
        panel.Draw();
        Ok(!MenuScene.Visible.Any(), "missing page sprite cleans up a partially built canvas");
        scene.Paper.sprite = sprite;
        Reset();
#if !ISLAND_DESKTOP
        Ok(Il2CppInterop.Runtime.Il2CppType.Conversions > 0 && Il2CppInterop.Runtime.ObjectReference.Casts > 0 &&
            Il2CppInterop.Runtime.DelegateSupport.Callbacks > 0, "Android interop type array cast and event simulation");
        var mods = new TideMenu(new TideEngine(log.Add), log.Add);
        MenuScene.Press(mods.Draw, "Mods");
        Ok(MenuScene.Find("Close") != null && MenuScene.Visible.Any(o => o.GetComponent<Canvas>()?.sortingOrder == 32765)
            && MenuScene.Fits(), "Android Mods uses a separate original notebook");
        mods.Reset();
        Ok(!MenuScene.Visible.Any() && scene.Invocations == 0, "loader reset releases native controls without running original events");
#endif
    }
}
