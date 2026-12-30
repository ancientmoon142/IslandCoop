// SPDX-License-Identifier: GPL-3.0-only
// Only the minimal Unity surface needed for the headless tests. Never shipped.
namespace UnityEngine
{
    public class Object
    {
        public static int Destroyed;
        public static bool operator ==(Object x, Object y) => ReferenceEquals(x, y);
        public static bool operator !=(Object x, Object y) => !ReferenceEquals(x, y);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
        public static void Destroy(Object o) => Destroyed++;
        public static void DontDestroyOnLoad(Object o) { }
    }
    public class Component : Object { }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class ScriptableObject : Object { }
    public class GameObject : Object
    {
        public bool activeSelf { get; private set; } = true;
        public Transform transform { get; } = new RectTransform();
        public GameObject(string name, params Type[] components) { }
        public T GetComponent<T>() where T : Component, new() => new();
        public Component AddComponent(Type type) => (Component)Activator.CreateInstance(type);
        public void SetActive(bool value) => activeSelf = value;
    }
    public class Transform : Component
    {
        public void SetParent(Transform parent, bool stay) { }
    }
    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
    }
    public struct Vector2
    {
        public Vector2(float x, float y) { }
    }
    public struct Color
    {
        public static Color clear => new();
    }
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
