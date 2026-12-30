// SPDX-License-Identifier: GPL-3.0-only
package local.island.check;

import android.app.Activity;
import android.app.Application;
import android.app.Service;
import android.content.BroadcastReceiver;
import android.content.ContentProvider;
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

    public static void main(String[] args) throws Exception {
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
