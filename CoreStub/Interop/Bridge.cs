// SPDX-License-Identifier: GPL-3.0-only
// A shape-only stand-in for the Android test runner. No native code or pointers.
// Independent counters ensure the runtime binding cannot skip these paths.
using System;

namespace Il2CppSystem
{
    public sealed class Type(System.Type managed)
    {
        public System.Type Managed { get; } = managed;
    }
    public sealed class Callback(Action action)
    {
        public void Invoke() => action();
    }
}

namespace Il2CppInterop.Runtime
{
    public static class Il2CppType
    {
        public static int Conversions;
        public static Il2CppSystem.Type From(Type type)
        {
            Conversions++;
            return new(type);
        }
    }

    public sealed class Il2CppReferenceArray<T>(T[] array)
    {
        public int Length => array.Length;
        public T this[int index] => array[index];
    }

    public sealed class ObjectReference(object target)
    {
        public static int Casts;
        public T TryCast<T>() where T : class
        {
            Casts++;
            return target as T;
        }
    }

    public static class DelegateSupport
    {
        public static int Callbacks;
        public static T ConvertDelegate<T>(Delegate action)
        {
            Callbacks++;
            return (T)(object)new Il2CppSystem.Callback((Action)action);
        }
    }
}
