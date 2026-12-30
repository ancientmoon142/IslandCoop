// SPDX-License-Identifier: GPL-3.0-only
// These adapters run in a scratch directory. They never start the loader.
using System;
using AssetRipper.VersionUtilities;
[assembly: System.Reflection.AssemblyVersion("0.6.5.0")]
namespace MelonLoader.Modules
{
    public abstract class MelonModule
    {
        public MelonLogger.Instance LoggerInstance { get; } = new();
        public virtual void OnInitialize() { }
    }
}
namespace MelonLoader
{
    public static class MelonLaunchOptions
    {
        public static class Il2CppAssemblyGenerator
        {
            public static bool OfflineMode => false;
            public static string ForceRegex => null;
        }
    }
    public static class MelonLogger
    {
        public static string Failure;
        public static void ThrowInternalFailure(string msg) => Failure = msg;
        public sealed class Instance
        {
            public void Msg(string msg) { }
            public void Error(string msg) { }
        }
    }
    public static class MelonUtils
    {
        public static bool IsWindows => false;
        public static string ComputeSimpleSHA512Hash(string path) =>
            path == "mock-unchanged" ? "unchanged" : throw new InvalidOperationException("Unexpected test path");
    }
    public static class MelonDebug { public static void Msg(string msg) { } }
    public delegate TResult LemonFunc<T, TResult>(T argument);
    public static class MelonPreferences
    {
        public static Preferences.MelonPreferences_ReflectiveCategory CreateCategory<T>(string name, string desc) => new();
    }
}
namespace MelonLoader.InternalUtils
{
    public static class UnityInformationHandler
    {
        public static UnityVersion EngineVersion => UnityVersion.Parse("2019.4.38f1");
    }
}
namespace MelonLoader.Preferences
{
    public sealed class MelonPreferences_ReflectiveCategory
    {
        public void SetFilePath(string path, bool a, bool b) { }
        public void DestroyFileWatcher() { }
        public static bool Warm;
        public T GetValue<T>()
        {
            T value = Activator.CreateInstance<T>();
            if (Warm)
            {
                typeof(T).GetField("GameAssemblyHash").SetValue(value, "unchanged");
                typeof(T).GetField("UnityVersion").SetValue(value, "2019.4.38");
            }
            return value;
        }
        public void SaveToFile(bool print) { }
    }
}
namespace MelonLoader.Lemons.Cryptography
{
    // Field type on an unrelated package checked with "is" by PackageBase.
    public sealed class LemonSHA512 { }
}
namespace Semver
{
    // Loader type required by the Cpp2IL class initializer. The Android
    // path in the signed assembly does not compare any version objects.
    public sealed class SemVersion
    {
        public static SemVersion Parse(string version, bool strict) => new();
    }
}
namespace MelonLoader.Utils
{
    public static class MelonEnvironment
    {
        public static string MelonBaseDirectory => throw new InvalidOperationException("No remote assemblies");
        public static string Il2CppAssembliesDirectory => throw new InvalidOperationException("No real output directory");
        public static string MelonManagedDirectory => throw new InvalidOperationException("No real game");
    }
}
