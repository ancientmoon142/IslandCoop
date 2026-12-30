// SPDX-License-Identifier: GPL-3.0-only
namespace UnityEngine;
public enum RenderMode { ScreenSpaceOverlay }
public class Canvas : Behaviour
{
    public RenderMode renderMode { get; set; }
    public int sortingOrder { get; set; }
}
