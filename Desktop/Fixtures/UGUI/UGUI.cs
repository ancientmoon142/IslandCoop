// SPDX-License-Identifier: GPL-3.0-only
namespace UnityEngine.UI;

public class GraphicRaycaster : Component { }
public class Image : Component
{
    public object sprite { get; set; }
    public object material { get; set; }
    public int type { get; set; }
    public float pixelsPerUnitMultiplier { get; set; } = 1;
    public Color color { get; set; }
    public static bool Blocking;
    bool raycast;
    public bool raycastTarget { get => raycast; set => Blocking = raycast = value; }
}

public struct Navigation
{
    public enum Mode { Automatic, None }
    public Mode mode { get; set; }
}
public class Button : Component
{
    public class ButtonClickedEvent
    {
        event System.Action handlers;
        public void Attach(System.Action action) => handlers += action;
#if ISLAND_DESKTOP
        public delegate void Callback();
        public void AddListener(Callback callback) => handlers += callback.Invoke;
#else
        public void AddListener(Il2CppSystem.Callback callback) => handlers += callback.Invoke;
#endif
        public void Invoke() => handlers?.Invoke();
    }
    public ButtonClickedEvent onClick { get; } = new();
    public Image targetGraphic { get; set; }
    public object colors { get; set; }
    public object spriteState { get; set; }
    public int transition { get; set; }
    public Navigation navigation { get; set; }
}
