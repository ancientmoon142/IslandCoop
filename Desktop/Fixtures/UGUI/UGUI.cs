// SPDX-License-Identifier: GPL-3.0-only
namespace UnityEngine.UI;
public class GraphicRaycaster : Component { }
public class Image : Component
{
    public Color color { get; set; }
    public static bool Blocking;
    public bool raycastTarget { set => Blocking = value; }
}
