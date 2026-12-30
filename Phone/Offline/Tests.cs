// SPDX-License-Identifier: GPL-3.0-only
// Local unit tests only. No Android device and no permission changes are involved.
using System;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Microsoft.Maui.ApplicationModel;
using H = MelonLoader.Installer.App.Utils.AndroidPermissionHandler;
namespace Android.Content.PM {
    public enum Permission { Denied=-1, Granted=0 }
    public class PackageManager {
        public bool CanRequestPackageInstalls() => T.failCheck ? throw new InvalidOperationException() : T.install;
    }
}
namespace Android.Content {
    public class Context {
        public string PackageName => System.Environment.GetEnvironmentVariable("CSTI_DIRECT") == "0"
            ? "local.island.coop.offlineinstaller" : "local.island.coop.frameworkinstall";
        public void StartActivity(Intent target) {
            ++T.attempts;
            if (T.attempts <= T.failures) throw new InvalidOperationException("No settings screen");
            T.intent = target;
        }
    }
    public enum ActivityFlags { NewTask=268435456 }
    public class Intent {
        public string action; public Android.Net.Uri uri;
        public Intent(string a) {action=a;}
        public Intent(string a, Android.Net.Uri u){action=a; uri=u;}
        public Intent AddFlags(ActivityFlags f) {return this;}
    }
}
namespace Android.Net {
    public class Uri {
        public string data;
        public static Uri Parse(string text){return new Uri{data=text};}
    }
}
namespace Android.App {
    public class Activity:Context {
        public bool IsFinishing, IsDestroyed;
        public PackageManager PackageManager = new();
    }
}
namespace Android.OS {
    public enum BuildVersionCodes { Q=29, R=30 }
    public static class Build { public static class VERSION {
        public static BuildVersionCodes SdkInt => (BuildVersionCodes)T.api;
    }}
    public static class Environment { public static bool IsExternalStorageManager {
        get {
            if(T.api<30) throw new MissingMethodException("No isExternalStorageManager API below 30");
            if(T.failCheck) throw new InvalidOperationException();
            return T.manager;
        }
    }}
}
namespace AndroidX.Core.Content {
    public static class ContextCompat {
        public static Permission CheckSelfPermission(Context c,string name){
            if(c==null || T.api>=30 || name!=T.read) throw new Exception("unexpected check");
            return (1 & T.grants)!=0 ? Permission.Granted : Permission.Denied;
        }
    }
}
namespace AndroidX.Core.App {
    public static class ActivityCompat {
        public static void RequestPermissions(Activity a,string[] names,int id){
            if(a==null||id!=6179||T.api>=30) throw new Exception("unexpected permission request");
            if(T.failures != 0) throw new InvalidOperationException();
            T.request=names;
        }
    }
}
namespace Microsoft.Maui.ApplicationModel { public static class Platform { public static Activity CurrentActivity {get;set;} } }
namespace MelonLoader.Installer.App.Utils {
    static class PopupHelper {
        public static System.Threading.Tasks.Task Alert(string message, string title, string cancel) {
            if (!message.Contains("系统设置") || !title.Contains("未确认")) throw new Exception();
            ++T.alerts;
            return System.Threading.Tasks.Task.CompletedTask;
        }
    }
}
static class T {
    internal static int attempts, failures, alerts;
    internal static bool failCheck;
    internal const string read="android.permission.READ_EXTERNAL_STORAGE";
    internal static int api,grants,count;
    internal static bool manager, install;
    internal static Intent intent;
    internal static string[] request;
    static void Check(bool value){if(!value)throw new Exception("failed test "+count); count++;}
    public static void Main(){
        foreach(int level in new[]{27,28,29,30,31,32,33,34,35,36,37}){
            api=level;
            intent=null;request=null;
            Platform.CurrentActivity=null;
            Check(!H.HasAccessToAllFiles()); H.TryGetAccessToAllFiles(); Check(request==null&&intent==null);
            Check(!H.CanInstallUnknownSources()); H.TryGetInstallUnknownSources(); Check(intent==null);
            var activity=Platform.CurrentActivity=new Activity();
            activity.IsDestroyed=true;
            Check(!H.CanInstallUnknownSources() && !H.HasAccessToAllFiles());
            H.TryGetInstallUnknownSources(); H.TryGetAccessToAllFiles(); Check(intent==null && request==null);
            activity.IsDestroyed=false; activity.IsFinishing=true;
            Check(!H.CanInstallUnknownSources() && !H.HasAccessToAllFiles());
            H.TryGetInstallUnknownSources(); H.TryGetAccessToAllFiles(); Check(intent==null && request==null);
            activity.IsFinishing=false;
            activity.PackageManager=null;
            Check(!H.CanInstallUnknownSources());
            activity.PackageManager=new PackageManager();
            install=true; failCheck=true; Check(!H.CanInstallUnknownSources());
            failCheck=false; Check(H.CanInstallUnknownSources());
            install=false; Check(!H.CanInstallUnknownSources());
            const string page="android.settings.MANAGE_UNKNOWN_APP_SOURCES";
            attempts=0; H.TryGetInstallUnknownSources();
            Check(attempts==1 && intent.action==page && intent.uri.data=="package:"+activity.PackageName);
            failures=1;attempts=0;intent=null;
            H.TryGetInstallUnknownSources();
            Check(attempts==2 && intent.action==page && intent.uri==null && alerts==0);
            failures=2;attempts=0;intent=null;
            H.TryGetInstallUnknownSources();
            Check(attempts==2 && intent==null && alerts==1 && !H.CanInstallUnknownSources());
            failures=0;alerts=0;
            if(level<30){
                bool thrown=false;
                try{_ = Android.OS.Environment.IsExternalStorageManager;}catch(MissingMethodException){thrown=true;}
                Check(thrown);
            }
            foreach(bool m in new[]{false,true}) {
                manager=m;
                for(grants=0;grants<=3;grants++){
                    request=null;intent=null;
                    Check(H.HasAccessToAllFiles()==(level<30?(grants&1)!=0:manager));
                    Check(request==null&&intent==null);
                    H.TryGetAccessToAllFiles();
                    if(level<30) Check(intent==null&&request.SequenceEqual(new[]{read}));
                    else Check(request==null&&intent.action=="android.settings.MANAGE_APP_ALL_FILES_ACCESS_PERMISSION"
                               &&intent.uri.data=="package:"+Platform.CurrentActivity.PackageName);
                }
            }
            if(level>=30) {
                failCheck=true;manager=true;
                Check(!H.HasAccessToAllFiles());
                failCheck=false;
                failures=1;attempts=0;intent=null;
                H.TryGetAccessToAllFiles();
                Check(attempts==2 && intent.action=="android.settings.MANAGE_ALL_FILES_ACCESS_PERMISSION" &&
                      intent.uri==null && alerts==0);
            }
            failures=2;attempts=0;intent=null;request=null;
            H.TryGetAccessToAllFiles();
            Check(attempts==(level>=30?2:0) && intent==null && request==null && alerts==1);
            failures=0;alerts=0;
            Console.WriteLine("PASS simulated API "+level);
        }
        Console.WriteLine(count+" permission assertions passed, using test doubles.");
    }
}
