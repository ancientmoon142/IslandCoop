// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop compatibility build, 2026-12-29. Uses Android 10 runtime permissions.
using Android.OS;
using Android.Content.PM;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Microsoft.Maui.ApplicationModel;
using Android.Content;
using Android.Net;
namespace MelonLoader.Installer.App.Utils;

public static class AndroidPermissionHandler
{
    public static bool HasAccessToAllFiles()
    {
        var activity = Platform.CurrentActivity;
        if (activity is null) return false;
        if ((int)Build.VERSION.SdkInt >= 30)
            return Android.OS.Environment.IsExternalStorageManager;
        return ContextCompat.CheckSelfPermission(activity, "android.permission.READ_EXTERNAL_STORAGE") == Permission.Granted
            && ContextCompat.CheckSelfPermission(activity, "android.permission.WRITE_EXTERNAL_STORAGE") == Permission.Granted;
    }

    public static void TryGetAccessToAllFiles()
    {
        var activity = Platform.CurrentActivity;
        if (activity is null) return;
        if ((int)Build.VERSION.SdkInt < 30)
        {
            ActivityCompat.RequestPermissions(activity, new[] {
                "android.permission.READ_EXTERNAL_STORAGE", "android.permission.WRITE_EXTERNAL_STORAGE"
            }, 6179);
            return;
        }
        var intent = new Intent("android.settings.MANAGE_APP_ALL_FILES_ACCESS_PERMISSION",
                                Uri.Parse("package:" + activity.PackageName));
        intent.AddFlags(ActivityFlags.NewTask);
        activity.StartActivity(intent);
    }
}
