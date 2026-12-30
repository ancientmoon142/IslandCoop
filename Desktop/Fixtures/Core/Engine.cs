// SPDX-License-Identifier: GPL-3.0-only
// Only the minimal Unity surface needed for the headless tests. Never shipped.
namespace UnityEngine
{
    public struct Rect
    {
        public float x { get; }
        public float y { get; }
        public float width { get; }
        public float height { get; }
        public Rect(float x, float y, float width, float height)
        {
            this.x = x;
            this.y = y;
            this.width = width;
            this.height = height;
        }
    }
    public static class Screen
    {
        public static int width { get; set; } = 1280;
        public static int height { get; set; } = 720;
    }
    public enum KeyCode { None = 0, Backspace = 8, Tab = 9, Return = 13, Escape = 27, V = 118, Delete = 127, KeypadEnter = 271, F8 = 289 }
    public enum SystemLanguage { Chinese = 6, English = 10, ChineseSimplified = 40, ChineseTraditional = 41 }
    public static class Application
    {
        public static SystemLanguage systemLanguage { get; set; } = SystemLanguage.English;
        public static bool runInBackground { get; set; }
        public static bool isEditor => false;
        public static string unityVersion => "2019.4.38f1";
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction<T, U>(T a, U b);
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { }
    public enum LoadSceneMode { Single, Additive }
    public static class SceneManager
    {
        public static event Events.UnityAction<Scene, LoadSceneMode> sceneLoaded;
        public static void Load(LoadSceneMode mode) => sceneLoaded?.Invoke(default, mode);
        public static bool Active => sceneLoaded != null;
    }
}
