// SPDX-License-Identifier: GPL-3.0-only
// In-memory Android doubles, compiled only into the disposable .NET test directory.
using System;
using System.Collections.Generic;
using System.IO;
using Android.Content;
using Android.Content.PM;
using Android.App;

namespace Java.Lang
{
    public class Object : IDisposable
    {
        public IntPtr Handle => (IntPtr)31;
        public void Dispose() { }
    }
}
namespace Android.Runtime
{
    public struct JValue
    {
        public int Value;
        public JValue(int value) { Value = value; }
    }
    public static class JNIEnv
    {
        public static IntPtr GetObjectClass(IntPtr target) => target == (IntPtr)31 ? (IntPtr)81 : IntPtr.Zero;
        public static IntPtr GetMethodID(IntPtr type, string name, string args)
            => type == (IntPtr)81 && name == "abandonSession" && args == "(I)V" ? (IntPtr)88 : IntPtr.Zero;
        public static void CallVoidMethod(IntPtr target, IntPtr method, JValue[] args)
        {
            if (target != (IntPtr)31 || method != (IntPtr)88 || args.Length != 1 || args[0].Value != 42)
                throw new Exception("Wrong JNI call");
            ++PackageManager.Instance.PackageInstaller.Discards;
        }
        public static void DeleteLocalRef(IntPtr handle)
        {
            if (handle != (IntPtr)81) throw new Exception();
            ++PackageManager.Instance.PackageInstaller.Releases;
        }
    }
}
namespace Android.OS { public interface IBinder { } }
namespace Android.Net
{
    public class Uri
    {
        public string Value;
        public static Uri Parse(string value) => new Uri { Value=value };
    }
}
namespace Android.Content
{
    public partial class Context
    {
        public string PackageName => "local.test.installer";
        public PackageManager PackageManager => PackageManager.Instance;
        public Java.IO.File GetExternalFilesDir(string unused) => new();
        public void StartActivity(Intent target)
        {
            var api = PackageManager.PackageInstaller;
            if (!target.NewTask) throw new Exception("No flag");
            ++api.Launches;
            if (api.Fail == "prompt") throw new IOException("No confirmation handler");
        }
    }
    public abstract class BroadcastReceiver : Java.Lang.Object
    {
        public abstract void OnReceive(Context context, Intent intent);
    }
    public enum ActivityFlags { NewTask = 268435456 }
    public class IntentSender
    {
        public Intent Target;
        public int Code;
    }
    public class Intent : Java.Lang.Object
    {
        public readonly Dictionary<string,string> Extras = new();
        public Type Target;
        public int? Status;
        public bool NewTask;
        public Java.Lang.Object Prompt;
        public Intent() {}
        public Intent(string action) { }
        public Intent(string action, Android.Net.Uri data) { }
        public Intent(Context context, Type target) { Target = target; }
        public Intent PutExtra(string name, string value) { Extras[name]=value; return this; }
        public string GetStringExtra(string name) => Extras.GetValueOrDefault(name);
        public int GetIntExtra(string name, int fallback) => name=="android.content.pm.extra.STATUS" ? Status ?? fallback : fallback;
        public Java.Lang.Object GetParcelableExtra(string name) => name == "android.intent.extra.INTENT" ? Prompt : null;
        public Intent AddFlags(ActivityFlags flags) { NewTask=flags==ActivityFlags.NewTask; return this; }
    }
}
namespace Android.App
{
    public class Activity : Context
    {
        public bool IsFinishing { get; set; }
        public bool IsDestroyed { get; set; }
    }
    public enum StartCommandResult { NotSticky = 2 }
    public enum StartCommandFlags { None = 0 }
    public abstract class Service : Context
    {
        public int Stops;
        public void StopSelf() => ++Stops;
        public abstract StartCommandResult OnStartCommand(Intent intent, StartCommandFlags flags, int startId);
        public abstract Android.OS.IBinder OnBind(Intent intent);
    }
    public enum PendingIntentFlags { Mutable = 33554432, CancelCurrent = 268435456 }
    public class PendingIntent
    {
        public IntentSender IntentSender { get; private set; }
        public static PendingIntent GetService(Context context, int code, Intent target, PendingIntentFlags flags)
        {
            var api = PackageManager.Instance.PackageInstaller;
            if (target.Target?.FullName != "MelonLoader.Installer.App.Platforms.Android.PackageInstallerService" ||
                (int)flags != 301989888 || context != Application.Context ||
                string.IsNullOrEmpty(target.GetStringExtra("local.island.coop.PACKAGE_OPERATION")))
                throw new Exception("Unexpected callback");
            if (api.Fail == "sender" && code == 6172) return null;
            ++api.Senders;
            return new PendingIntent { IntentSender = new IntentSender { Target=target, Code=code } };
        }
    }
}
namespace Android.Content.PM
{
    public enum PackageInstallStatus { PendingUserAction=-1, Success=0 }
    public enum Permission { Denied=-1, Granted=0 }
    public enum PackageInfoFlags { None = 0 }
    public enum PackageInstallMode { FullInstall = 1 }
    public enum PackageInstallReason { User = 4 }
    public class PackageInfo { public string VersionName { get; set; } = "v1.05ac"; }
    public partial class ApplicationInfo
    {
        public string PublicSourceDir { get; set; }
        public IList<string> SplitPublicSourceDirs { get; set; }
    }
    public class PackageManager
    {
        public static PackageManager Instance = new();
        public PackageInstaller PackageInstaller { get; } = new();
        public bool Allowed=true, Present=true, EmptyList, BrokenQuery;
        public PackageInfo Metadata = new();
        public ApplicationInfo Game = new();
        public bool CanRequestPackageInstalls() => Allowed;
        public PackageInfo GetPackageInfo(string package, PackageInfoFlags flags)
            => Present && Game.PackageName == package ? Metadata : throw new Exception("Missing package");
        public ApplicationInfo GetApplicationInfo(string package, PackageInfoFlags flags)
            => Present && Game.PackageName == package ? Game : throw new Exception("Missing package");
        public IList<ApplicationInfo> GetInstalledApplications(PackageInfoFlags flags)
        {
            if (BrokenQuery) throw new Exception("Query failed");
            var apps = new List<ApplicationInfo>();
            if (EmptyList) return apps;
            apps.Add(new ApplicationInfo { PackageName="android" });
            if (Present) apps.Add(Game);
            return apps;
        }
    }
    public class PackageInstaller : Java.Lang.Object
    {
        public string Fail;
        public int Sessions, Writes, Syncs, Discards, Releases, Closes, Launches, Uninstalls, Commits, Senders;
        public readonly List<FileStream> Outputs = new();
        public Action<IntentSender> Dispatch;
        public Action AfterSync;
        public class SessionParams : Java.Lang.Object
        {
            internal bool Valid;
            public SessionParams(PackageInstallMode mode)
            {
                if ((int)mode != 1) throw new Exception();
            }
            public void SetInstallReason(PackageInstallReason reason) => Valid=(int)reason==4;
        }
        public class Session : Java.Lang.Object
        {
            readonly PackageInstaller owner;
            public Session(PackageInstaller parent) { owner=parent; }
            public Stream OpenWrite(string name, long offset, long size)
            {
                if (owner.Fail == "write") throw new IOException("Disk full");
                ++owner.Writes;
                if (offset != 0 || size <= 0 || name != owner.Writes+".apk") throw new Exception();
                var root = System.Environment.GetEnvironmentVariable("OFFLINE_TEST_ROOT");
                var stream = File.Create(Path.Combine(root,"mock-session-"+Guid.NewGuid().ToString()));
                owner.Outputs.Add(stream);
                return stream;
            }
            public void Fsync(Stream output)
            {
                if (owner.Fail == "sync") throw new IOException("Cannot save");
                if (output.Length == 0) throw new Exception();
                ++owner.Syncs;
                owner.AfterSync?.Invoke();
            }
            public void Commit(IntentSender result)
            {
                if (owner.Fail == "commit") throw new IOException("Commit refused");
                ++owner.Commits;
                owner.Dispatch(result);
            }
            public void Close() => ++owner.Closes;
        }
        public int CreateSession(SessionParams parameters)
        {
            if (Fail == "create") throw new IOException("No session");
            if (!parameters.Valid) throw new Exception();
            ++Sessions;
            return 42;
        }
        public Session OpenSession(int id)
        {
            if (Fail == "open" || id != 42) throw new IOException("Open refused");
            return new Session(this);
        }
        public void Uninstall(string package, IntentSender result)
        {
            if (package != PackageManager.Instance.Game.PackageName || Senders != 2 || Syncs == 0 ||
                Syncs != Writes || Outputs.Exists(stream => stream.CanWrite)) throw new Exception("Not staged");
            if (Fail == "uninstall") throw new IOException("Uninstall refused");
            ++Uninstalls;
            Dispatch(result);
        }
    }
}
