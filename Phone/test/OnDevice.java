// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import android.app.Activity;
import java.io.File;
import java.util.zip.ZipFile;

/** Loads the actual APK from the ART classpath. No activity launch, installation, or package access. */
public final class OnDevice {
    public static void main(String[] argv) throws Exception {
        ClassLoader app = OnDevice.class.getClassLoader();
        Class<?> ui = Class.forName("local.island.coop.Main", false, app);
        Class<?> tree = Class.forName("local.island.coop.LocalTree", false, app);
        if (!Activity.class.isAssignableFrom(ui) || !Install.Tree.class.isAssignableFrom(tree)
                || ui.getDeclaredMethods().length < 4 || tree.getDeclaredMethods().length < 5)
            throw new AssertionError("Android class binding");
        System.out.println("PASS actual Android ART resolves activity and storage adapter");
        try (ZipFile apk = new ZipFile(new File(argv[0]))) {
            byte[] a = Install.bytes(
                    apk.getInputStream(apk.getEntry("assets/" + Install.LOADER)), Install.LIMIT);
            byte[] b =
                    Install.bytes(apk.getInputStream(apk.getEntry("assets/" + Install.MOD)), Install.LIMIT);
            Class<?> hashes = Class.forName("local.island.coop.Hashes", false, app);
            String ha = (String) hashes.getDeclaredField("LOADER").get(null);
            String hb = (String) hashes.getDeclaredField("MOD").get(null);
            new Install(null, a, b, ha, hb);
            byte[] text = Install.bytes(apk.getInputStream(apk.getEntry("assets/LICENSE.txt")), 131072);
            if (!java.util.Arrays.equals(
                        text, java.nio.file.Files.readAllBytes(java.nio.file.Paths.get("LICENSE"))))
                throw new AssertionError("license mismatch");
            System.out.println("PASS embedded GPL-3.0 license matches repository");
        }
        System.out.println("PASS both compiled assets match embedded digests under ART");
        StorageTest.verify();
        Check.main(new String[0]);
        System.out.println("PHONE_ART_PASS");
    }
}
