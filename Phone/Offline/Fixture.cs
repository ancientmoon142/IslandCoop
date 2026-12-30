// SPDX-License-Identifier: GPL-3.0-only
// Minimal host doubles. They are compiled only in the test directory.
// Nothing here is included in the installer or installed on Android.
using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
#if ANDROID_MODEL
[assembly: System.Reflection.AssemblyVersion("0.0.0.0")]
namespace Java.IO
{
    public class File {
        public string AbsolutePath => Environment.GetEnvironmentVariable("OFFLINE_TEST_ROOT");
        public override string ToString() => AbsolutePath;
    }
}
namespace Java.Lang
{
    public interface ICharSequence { }
    public class String : ICharSequence, IDisposable
    {
        public String(string text) { }
        public void Dispose() { }
    }
}
namespace Android.OS
{
    public enum BuildVersionCodes { Pie = 28, Q = 29, R = 30 }
    public static class Build
    {
        public static class VERSION
        {
            public static BuildVersionCodes SdkInt { get; set; } = BuildVersionCodes.Q;
        }
    }
    public static class Environment
    {
        public static int SharedLookups;
        public static bool MissingVolume;
        public static Java.IO.File ExternalStorageDirectory
        {
            get { ++SharedLookups; return MissingVolume ? null : new(); }
        }
        public static bool IsExternalStorageManager { get; set; }
    }
}
namespace Android.Widget
{
    public enum ToastLength { Short, Long }
    public class Toast
    {
        public static int Shown;
        public static Toast MakeText(Content.Context context, Java.Lang.ICharSequence message, ToastLength length) => new();
        public void Show() => ++Shown;
    }
}
namespace Android.App
{
    public class Application { public static Content.Context Context { get; } = new(); }
}
namespace Android.Content
{
    public partial class Context
    {
        public Java.IO.File CacheDir { get; } = new();
        public Res.AssetManager Assets { get; } = new();
    }
}
namespace Android.Content.PM
{
    public class PackageItemInfo { public string PackageName { get; set; } }
    public partial class ApplicationInfo : PackageItemInfo { public string NativeLibraryDir { get; set; } }
}
namespace Android.Content.Res
{
    public class AssetManager
    {
        public static ZipArchive Signed;
        public static string Bad;
        public static int Reads;
        public Stream Open(string name)
        {
            ++Reads;
            if (name == Bad) return new MemoryStream(new byte[] { 7, 8, 9 });
            if (Bad == "absent") throw new FileNotFoundException();
            return Signed.GetEntry("assets/" + name).Open();
        }
    }
}
#elif ANDROIDX_MODEL
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
namespace AndroidX.Core.Content
{
    public static class ContextCompat
    {
        public static Android.Content.PM.Permission CheckSelfPermission(Android.Content.Context context,string name)
        {
            if (context==null || name!="android.permission.READ_EXTERNAL_STORAGE")
                throw new Exception("Unexpected permission");
            return Android.Content.PM.Permission.Granted;
        }
    }
}
namespace AndroidX.Core.App
{
    public static class ActivityCompat
    {
        public static void RequestPermissions(Android.App.Activity activity, string[] names, int id) =>
            throw new Exception("Unexpected permission request");
    }
}
#elif CONTROLS
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
namespace Microsoft.Maui.Controls.Xaml
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public class XamlResourceIdAttribute : Attribute
    {
        public XamlResourceIdAttribute(string id, string path, Type type) {}
    }
}
namespace Microsoft.Maui.Controls
{
    public class BindableObject
    {
        public Microsoft.Maui.Dispatching.IDispatcher Dispatcher => null;
    }
    public class Label : BindableObject {}
    public class Border : BindableObject {}
    public class ScrollView : BindableObject {}
    public class Command {}
    public class Application : BindableObject
    {
        public static Application Current { get; } = new();
        public Page MainPage { get; } = new();
    }
    public class Page
    {
        public static TaskCompletionSource<bool> Confirm;
        public static string Message;
        public static string Title;
        public static int Alerts, Questions;
        public Task DisplayAlert(string title, string message, string cancel)
        {
            ++Alerts;
            Message = message;
            Title = title;
            return Task.CompletedTask;
        }
        public Task<bool> DisplayAlert(string title, string message, string yes, string cancel)
        {
            ++Questions;
            Message = message;
            Title = title;
            return Confirm.Task;
        }
    }
    public class ContentPage : Page {}
    public class Shell {}
}
#elif ESSENTIALS
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
namespace Microsoft.Maui.ApplicationModel
{
    public static class Platform { public static Android.App.Activity CurrentActivity { get; set; } = new(); }
    public static class MainThread
    {
        public static bool IsMainThread { get; set; }
        public static readonly System.Collections.Concurrent.BlockingCollection<Action> Work = new();
        public static void BeginInvokeOnMainThread(Action callback) => Work.Add(callback);
        public static void Pump()
        {
            if (!Work.TryTake(out var action, System.Environment.GetEnvironmentVariable("CSTI_LIVE_UNITY") == "1" ? 155000 : 25000)) throw new TimeoutException("Missing UI callback");
            action();
        }
    }
}
#endif
