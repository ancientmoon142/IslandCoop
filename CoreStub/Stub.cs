// SPDX-License-Identifier: GPL-3.0-only
namespace UnityEngine;
// Mirrors the target APK subset. identifier, version and unityVersion are absent.
public static class Application
{
    public static string persistentDataPath
    {
        get; set;
    }
}

public readonly record struct Rect(float x, float y, float width, float height);
public static class Screen
{
    public static int width { get; set; } = 1280; public static int height { get; set; } = 720;
}
