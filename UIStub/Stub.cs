// SPDX-License-Identifier: GPL-3.0-only
namespace UnityEngine;
public static class GUI
{
    public static string Click;
    public static bool Button(Rect area, string label)
    {
        if (area.x < 0 || area.y < 0 || area.x + area.width > Screen.width || area.y + area.height > Screen.height)
            throw new System.Exception("menu bounds");
        if (Click == null || !label.StartsWith(Click))
            return false;
        Click = null;
        return true;
    }
}
