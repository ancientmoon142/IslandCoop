// SPDX-License-Identifier: GPL-3.0-only
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Island.Visuals;

// The game owns the template, fonts, sprites and materials. Never instantiate a
// game prefab: it can contain persistent events that affect saves or purchases.
// Only add stock Unity components on objects that belong to this overlay.
internal sealed class OriginalUI
{
    const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;
    const BindingFlags Static = BindingFlags.Public | BindingFlags.Static;
    readonly Dictionary<(Type, string), PropertyInfo> properties = new();
    readonly Dictionary<Type, object> engineTypes = new();
    readonly Type go = Resolve("UnityEngine.GameObject");
    readonly Type rect = Resolve("UnityEngine.RectTransform");
    readonly Type vector = Resolve("UnityEngine.Vector2");
    readonly Type unityObject = Resolve("UnityEngine.Object");
    readonly Type eventSystem = Resolve("UnityEngine.EventSystems.EventSystem");
    readonly MethodInfo add, component, alive, destroy;
    readonly MethodInfo? nativeType;
    readonly ConstructorInfo? construct;
    internal readonly Type Image = Resolve("UnityEngine.UI.Image");
    internal readonly Type Text = Resolve("TMPro.TextMeshProUGUI");
    internal readonly Type Button = Resolve("UnityEngine.UI.Button");
    internal readonly Type Canvas = Resolve("UnityEngine.Canvas");
    internal readonly Type Raycaster = Resolve("UnityEngine.UI.GraphicRaycaster");

    static Type Resolve(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            string id = assembly.GetName().Name ?? "";
            if (id.StartsWith("Il2Cpp", StringComparison.Ordinal)) id = id.Substring(6);
            if (id != "Assembly-CSharp" && id != "Assembly_CSharp" && id != "Unity.TextMeshPro" &&
                id != "TMPro" && !id.StartsWith("UnityEngine", StringComparison.Ordinal))
                continue;
            var type = assembly.GetType(name, false) ?? assembly.GetType("Il2Cpp" + name, false)
                ?? assembly.GetType("Il2Cpp." + name, false);
            if (type != null) return type;
        }
        // In an IL2CPP process only assemblies referenced by a mod may have
        // a managed wrapper loaded. Ask the loader for these known modules.
        string module = name.StartsWith("TMPro.", StringComparison.Ordinal) ? "Unity.TextMeshPro" :
            name.StartsWith("UnityEngine.UI.", StringComparison.Ordinal) ||
            name.StartsWith("UnityEngine.EventSystems.", StringComparison.Ordinal) ? "UnityEngine.UI" :
            name == "UnityEngine.Canvas" ? "UnityEngine.UIModule" :
            name.StartsWith("UnityEngine.", StringComparison.Ordinal) ? "UnityEngine.CoreModule" : "Assembly-CSharp";
        foreach (string id in new[] { module, "Il2Cpp" + module, "Il2Cpp" + module.Replace('-', '_') }.Distinct())
        {
            try
            {
                var assembly = Assembly.Load(new AssemblyName(id));
                var type = assembly.GetType(name, false) ?? assembly.GetType("Il2Cpp" + name, false)
                    ?? assembly.GetType("Il2Cpp." + name, false);
                if (type != null) return type;
            }
            catch (Exception e) when (e is System.IO.IOException or BadImageFormatException or TypeLoadException) { }
        }
        throw new TypeLoadException(name);
    }

    static MethodInfo ForType(Type owner, string name, BindingFlags flags) =>
        owner.GetMethods(flags).First(m => !m.IsGenericMethod && m.Name == name && m.GetParameters().Length == 1 &&
            m.GetParameters()[0].ParameterType.FullName is "System.Type" or "Il2CppSystem.Type");

    internal OriginalUI()
    {
        add = ForType(go, "AddComponent", Public);
        component = ForType(go, "GetComponent", Public);
        if (add.GetParameters()[0].ParameterType != typeof(Type))
        {
            var interop = Type.GetType("Il2CppInterop.Runtime.Il2CppType, Il2CppInterop.Runtime", true)!;
            nativeType = interop.GetMethod("From", Static, null, new[] { typeof(Type) }, null)
                ?? throw new MissingMethodException("Il2CppType.From");
        }
        construct = go.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == 2 &&
            c.GetParameters()[0].ParameterType == typeof(string) &&
            (c.GetParameters()[1].ParameterType == typeof(Type[]) ||
             c.GetParameters()[1].ParameterType.Name.StartsWith("Il2CppReferenceArray", StringComparison.Ordinal)));
        alive = unityObject.GetMethod("op_Implicit", Static, null, new[] { unityObject }, null)
            ?? throw new MissingMethodException("Unity object lifetime");
        destroy = unityObject.GetMethod("Destroy", Static, null, new[] { unityObject }, null)
            ?? throw new MissingMethodException("Unity Object Destroy");
    }

    object EngineType(Type type)
    {
        if (nativeType == null) return type;
        if (!engineTypes.TryGetValue(type, out object? result))
            engineTypes[type] = result = nativeType.Invoke(null, new object[] { type }) ?? throw new TypeLoadException(type.Name);
        return result;
    }

    // IL2CPP returns a base-class wrapper for non-generic GetComponent and AddComponent.
    static object? As(object? value, Type type)
    {
        if (value == null || type.IsInstanceOfType(value)) return value;
        var cast = value.GetType().GetMethods(Public).FirstOrDefault(m =>
            m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
        return cast?.MakeGenericMethod(type).Invoke(value, null);
    }

    PropertyInfo Property(Type type, string name)
    {
        if (properties.TryGetValue((type, name), out var result)) return result;
        for (Type? owner = type; owner != null; owner = owner.BaseType)
        {
            result = owner.GetProperty(name, Public | BindingFlags.DeclaredOnly);
            if (result != null) return properties[(type, name)] = result;
        }
        throw new MissingMemberException(type.Name, name);
    }
    internal object? Value(object source, string key) => Property(source.GetType(), key).GetValue(source);
    internal object Read(object source, string key) => Value(source, key) ?? throw new InvalidOperationException(key);
    internal void Set(object destination, string key, object? value) =>
        Property(destination.GetType(), key).SetValue(destination, value);
    internal void Option(object destination, string key, string name)
    {
        var setting = Property(destination.GetType(), key);
        setting.SetValue(destination, Enum.Parse(setting.PropertyType, name));
    }
    internal void Copy(object source, object destination, params string[] keys)
    {
        foreach (var key in keys) Set(destination, key, Value(source, key));
    }
    internal bool Exists(object? value) => value != null && alive.Invoke(null, new[] { value }) is true;
    internal bool HasInput => Exists(eventSystem.GetProperty("current", Static)?.GetValue(null));
    internal void Active(object item, bool visible) =>
        go.GetMethod("SetActive", new[] { typeof(bool) })!.Invoke(item, new object[] { visible });
    internal void Remove(object? item)
    {
        if (!Exists(item)) return;
        try { Active(item!, false); }
        finally { destroy.Invoke(null, new[] { item }); }
    }
    internal object Add(object item, Type kind) =>
        As(add.Invoke(item, new[] { EngineType(kind) }), kind) ?? throw new InvalidOperationException(kind.Name);
    internal object Part(object item, Type kind) =>
        As(component.Invoke(item, new[] { EngineType(kind) }), kind) ?? throw new MissingMemberException(kind.Name);

    internal object Create(string name, object? parent)
    {
        object item;
        if (construct == null)
        {
            item = Activator.CreateInstance(go, name)!;
            try { Add(item, rect); }
            catch { Remove(item); throw; }
        }
        else
        {
            object components = new[] { rect };
            if (nativeType != null)
            {
                Type array = construct.GetParameters()[1].ParameterType;
                var entries = Array.CreateInstance(add.GetParameters()[0].ParameterType, 1);
                entries.SetValue(EngineType(rect), 0);
                components = Activator.CreateInstance(array, new object[] { entries })!;
            }
            item = construct.Invoke(new object[] { name, components });
        }
        try
        {
            if (parent == null) Active(item, false);
            else
            {
                var transform = Read(item, "transform");
                transform.GetType().GetMethods(Public).First(m => m.Name == "SetParent" &&
                    m.GetParameters().Length == 2).Invoke(transform, new[] { Read(parent, "transform"), (object)false });
            }
            return item;
        }
        catch { Remove(item); throw; }
    }

    internal object Pair(float x, float y) => Activator.CreateInstance(vector, x, y)!;
    internal void Place(object item, float x, float y, float width, float height, bool stretch = false)
    {
        var transform = As(Read(item, "transform"), rect) ?? throw new MissingMemberException("RectTransform");
        object top = Pair(0, 1);
        Set(transform, "anchorMin", stretch ? Pair(0, 0) : top);
        Set(transform, "anchorMax", stretch ? Pair(1, 1) : top);
        Set(transform, "pivot", stretch ? Pair(.5f, .5f) : top);
        Set(transform, "anchoredPosition", Pair(x, -y));
        Set(transform, "sizeDelta", Pair(width, height));
    }

    internal object Child(object root, params string[] path)
    {
        object tr = Read(root, "transform");
        foreach (string key in path)
        {
            var next = tr.GetType().GetMethod("GetChild", new[] { typeof(int) })!;
            int count = (int)Read(tr, "childCount");
            object? child = null;
            for (int i = 0; i < count && i < 256; ++i)
            {
                object candidate = next.Invoke(tr, new object[] { i })!;
                if (Read(candidate, "name") as string == key) { child = candidate; break; }
            }
            tr = child ?? throw new MissingMemberException("Missing interface element " + key);
        }
        return Read(tr, "gameObject");
    }

    internal object Options()
    {
        // OptionsMenu is normally inactive. Reject prefab assets by insisting
        // on the active root of the main menu or gameplay canvas.
        var options = Resolve("OptionsMenu");
        object all = ForType(Resolve("UnityEngine.Resources"), "FindObjectsOfTypeAll", Static)
            .Invoke(null, new[] { EngineType(options) })!;
        int count = all is Array list ? list.Length : Convert.ToInt32(Read(all, "Length"));
        for (int i = 0; i < count && i < 64; ++i)
        {
            object? candidate = all is Array values ? values.GetValue(i) :
                all.GetType().GetProperty("Item")!.GetValue(all, new object[] { i });
            var source = As(candidate, options);
            if (!Exists(source)) continue;
            var root = Read(Read(source!, "transform"), "root");
            if (Read(root, "name") as string == "MainCanvas" &&
                Read(Read(root, "gameObject"), "activeInHierarchy") is true)
                return Read(source!, "gameObject");
        }
        throw new InvalidOperationException("Game menus not yet available");
    }

    // Inactive option labels may still have the default font until first
    // opened. Read the same setting as DynamicFontText without activating it.
    internal Func<(object? Font, object? Material)> FontSet(object label)
    {
        object? Member(object owner, string name) => owner.GetType().GetField(name, Public)?.GetValue(owner)
            ?? owner.GetType().GetProperty(name, Public)?.GetValue(owner);
        try
        {
            var dynamic = Part(Read(label, "gameObject"), Resolve("DynamicFontText"));
            var key = Member(dynamic, "FontID") as string;
            var get = Resolve("FontsManager").GetMethod("GetSettingsForID", Static, null, new[] { typeof(string) }, null);
            if (!string.IsNullOrEmpty(key) && get != null)
                return () =>
                {
                    try
                    {
                        var settings = get.Invoke(null, new object[] { key! });
                        if (settings != null && Member(settings, "FontObject") is { } font)
                            return (font, Member(settings, "FontMat"));
                    }
                    catch { /* The font manager may still be initializing. */ }
                    return (null, null);
                };
        }
        catch { /* A compatible label without a dynamic font still has its own style. */ }
        return () => (null, null);
    }

    internal void Listen(object button, Action click)
    {
        object ev = Read(button, "onClick");
        var register = ev.GetType().GetMethods(Public).First(m => m.Name == "AddListener" && m.GetParameters().Length == 1);
        Type listener = register.GetParameters()[0].ParameterType;
        object callback;
        if (typeof(Delegate).IsAssignableFrom(listener))
            callback = Delegate.CreateDelegate(listener, click.Target, click.Method);
        else
        {
            var bridge = Type.GetType("Il2CppInterop.Runtime.DelegateSupport, Il2CppInterop.Runtime", true)!;
            callback = bridge.GetMethods(Static).First(m => m.Name == "ConvertDelegate" && m.IsGenericMethodDefinition)
                .MakeGenericMethod(listener).Invoke(null, new object[] { click })!;
        }
        register.Invoke(ev, new[] { callback });
    }
}
