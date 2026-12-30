// SPDX-License-Identifier: GPL-3.0-only
package local.island.check;

import android.app.Activity;
import android.app.Application;
import android.app.Service;
import android.content.BroadcastReceiver;
import android.content.ContentProvider;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.IntentSender;
import android.content.pm.PackageInstaller;
import android.content.pm.PackageManager;
import java.io.OutputStream;
import java.util.zip.ZipFile;

/** Link Android classes in a disposable ART process without running components. */
public final class ApkBindings {
    private static int count;
    private static void check(String name, Class<?> parent) throws Exception {
        Class<?> type = Class.forName(name, false, ApkBindings.class.getClassLoader());
        if (!parent.isAssignableFrom(type))
            throw new AssertionError(name);
        type.getDeclaredConstructors();
        type.getDeclaredMethods();
        ++count;
    }

    private static int api;

    private static void method(Class<?> owner, String name, Class<?>... args) throws Exception {
        owner.getMethod(name, args);
        ++api;
    }

    private static void checkPublicApis(int sdk) throws Exception {
        method(PackageManager.class, "canRequestPackageInstalls");
        method(PackageManager.class, "getPackageInstaller");
        method(PackageManager.class, "getApplicationInfo", String.class, int.class);
        method(PackageManager.class, "getPackageInfo", String.class, int.class);
        method(PackageInstaller.class, "createSession", PackageInstaller.SessionParams.class);
        method(PackageInstaller.class, "openSession", int.class);
        method(PackageInstaller.class, "abandonSession", int.class);
        method(PackageInstaller.class, "uninstall", String.class, IntentSender.class);
        method(PackageInstaller.Session.class, "openWrite", String.class, long.class, long.class);
        method(PackageInstaller.Session.class, "fsync", OutputStream.class);
        method(PackageInstaller.Session.class, "commit", IntentSender.class);
        method(PackageInstaller.Session.class, "close");
        method(PackageInstaller.SessionParams.class, "setInstallReason", int.class);
        method(PendingIntent.class, "getService", Context.class, int.class, Intent.class, int.class);
        method(Context.class, "getExternalFilesDir", String.class);
        method(Intent.class, "getParcelableExtra", String.class);
        method(Intent.class, "getIntExtra", String.class, int.class);
        if (sdk >= 30)
            method(android.os.Environment.class, "isExternalStorageManager");
        System.out.println("PUBLIC_ANDROID_APIS_PASS " + api + " SDK " + sdk);
    }

    public static void main(String[] args) throws Exception {
        checkPublicApis(Integer.parseInt(args[2]));
        check("crc64818b1ddcdb7b3f6b.MainActivity", Activity.class);
        check("crc64818b1ddcdb7b3f6b.MainApplication", Application.class);
        check("crc6448a6655f794b3cca.PackageInstallerService", Service.class);
        check("crc64ba438d8f48cf7e75.IntermediateActivity", Activity.class);
        check("crc640a8d9a12ddbf2cf2.EnergySaverBroadcastReceiver", BroadcastReceiver.class);
        check("mono.MonoRuntimeProvider", ContentProvider.class);
        try (ZipFile apk = new ZipFile(args[0])) {
            if (apk.getEntry("assets/IslandOffline/melon_data.zip").getSize() != 32815796)
                throw new AssertionError("Missing framework");
            if (apk.getEntry("assets/IslandOffline/Island.Generator.dll").getSize() < 1000 ||
                apk.getEntry("assets/IslandOffline/Island.Bootstrap.so").getSize() < 100000)
                throw new AssertionError("Missing startup files");
            if ((apk.getEntry("assets/IslandOffline/UnityDependencies_2019.4.38.zip") == null) != "1".equals(args[1]))
                throw new AssertionError("Wrong runtime variant");
            if ((apk.getEntry("assets/IslandOffline/unity-arm64.zip") == null) != "1".equals(args[1]))
                throw new AssertionError("Wrong build type");
        }
        System.out.println("ART_PAGE_SIZE " + android.system.Os.sysconf(android.system.OsConstants._SC_PAGESIZE));
        System.out.println("INSTALLER_ART_BINDINGS_PASS " + count);
    }
}
