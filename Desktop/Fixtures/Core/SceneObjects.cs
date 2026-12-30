// SPDX-License-Identifier: GPL-3.0-only
// In-memory hierarchy for both test runners. No game data or Unity renderer.
using System;
using System.Collections.Generic;
using System.Linq;
#if !ISLAND_DESKTOP
using Il2CppInterop.Runtime;
#endif

namespace UnityEngine;

public class Object
{
    public static int Destroyed;
    public virtual string name { get; set; }
    bool removed;
    public static implicit operator bool(Object o) => !ReferenceEquals(o, null) && !o.removed;
    public static bool operator ==(Object x, Object y) => ReferenceEquals(x, y);
    public static bool operator !=(Object x, Object y) => !ReferenceEquals(x, y);
    public override bool Equals(object other) => ReferenceEquals(this, other);
    public override int GetHashCode() => base.GetHashCode();
    public static void Destroy(Object o)
    {
        o.removed = true;
        Destroyed++;
    }
    public static void DontDestroyOnLoad(Object o) { }
}

public class Component : Object
{
    public GameObject gameObject { get; internal set; }
    public Transform transform => gameObject.transform;
    public override string name { get => gameObject.name; set => gameObject.name = value; }
}

public class Behaviour : Component { }
public class MonoBehaviour : Behaviour { }
public class ScriptableObject : Object { }

public class GameObject : Object
{
    public static List<GameObject> Record;
    readonly List<Component> parts = new();
    public bool activeSelf { get; private set; } = true;
    public bool activeInHierarchy => this && activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);
    public Transform transform { get; }

#if ISLAND_DESKTOP
    public GameObject(string name, params Type[] components) : this(name, components.AsEnumerable()) { }
    public Component AddComponent(Type type) => Attach(type);
    public Component GetComponent(Type type) => parts.FirstOrDefault(type.IsInstanceOfType);
#else
    public GameObject(string name) : this(name, Array.Empty<Type>()) { }
    public GameObject(string name, Il2CppReferenceArray<Il2CppSystem.Type> types)
        : this(name, Enumerable.Range(0, types.Length).Select(n => types[n].Managed)) { }
    public ObjectReference AddComponent(Il2CppSystem.Type type) => new(Attach(type.Managed));
    public ObjectReference GetComponent(Il2CppSystem.Type type) => new(parts.FirstOrDefault(type.Managed.IsInstanceOfType));
#endif
    GameObject(string name, IEnumerable<Type> components)
    {
        this.name = name;
        transform = (RectTransform)Attach(typeof(RectTransform));
        foreach (var type in components)
            if (type != typeof(RectTransform)) Attach(type);
        Record?.Add(this);
    }

    public T GetComponent<T>() where T : Component => parts.OfType<T>().FirstOrDefault();
    public Component Attach(Type type)
    {
        var value = (Component)Activator.CreateInstance(type);
        value.gameObject = this;
        parts.Add(value);
        return value;
    }
    public void SetActive(bool value) => activeSelf = value;
}

public class Transform : Component
{
    readonly List<Transform> children = new();
    public Transform parent { get; private set; }
    public Transform root => parent == null ? this : parent.root;
    public int childCount => children.Count;
    public Transform GetChild(int index) => children[index];
    public void SetParent(Transform value, bool stay)
    {
        parent?.children.Remove(this);
        parent = value;
        value?.children.Add(this);
    }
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
    public float x, y;
    public Vector2(float x, float y) { this.x = x; this.y = y; }
}
public struct Color
{
    public static Color clear => new();
}
public static class Resources
{
    public static Object[] Templates = Array.Empty<Object>();
#if ISLAND_DESKTOP
    public static Object[] FindObjectsOfTypeAll(Type type) => Templates.Where(type.IsInstanceOfType).ToArray();
#else
    public static Il2CppReferenceArray<ObjectReference> FindObjectsOfTypeAll(Il2CppSystem.Type type) =>
        new(Templates.Where(type.Managed.IsInstanceOfType).Select(o => new ObjectReference(o)).ToArray());
#endif
}
