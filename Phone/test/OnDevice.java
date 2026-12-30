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
            String sourceHash = (String) hashes.getDeclaredField("SOURCES").get(null);
            if (!sourceHash.isEmpty()) {
                String fix = "";
                boolean supportsFix = false;
                try {
                    fix = (String) hashes.getDeclaredField("FIX_SHA").get(null);
                    supportsFix = true;
                } catch (NoSuchFieldException legacy) {
                    // Original RC build contained only the unmodified installer.
                }
                String installer = fix.isEmpty() ? Export.INSTALLER : Export.FIX;
                if (supportsFix && (!Export.installerName(fix).equals(installer) ||
                        !Export.installerHash(fix).equals(fix.isEmpty() ? Export.SHA : fix)))
                    throw new AssertionError("Incorrect installer selection");
                for (String name : new String[] {installer, Export.SOURCES}) {
                    String expected = name.equals(Export.SOURCES) ? sourceHash : fix.isEmpty() ? Export.SHA : fix;
                    File target = new File(new File(argv[0]).getParentFile(), name);
                    try (java.io.InputStream from = apk.getInputStream(apk.getEntry("assets/" + name));
                            java.io.OutputStream to = new java.io.FileOutputStream(target)) {
                        Export.copy(from, to, expected);
                    }
                    try (java.io.InputStream saved = new java.io.FileInputStream(target)) {
                        if (Export.copy(saved, null, expected) != target.length())
                            throw new AssertionError("Export length mismatch");
                    }
                }
                System.out.println("PASS ART full installer and source exports verified from the signed APK");
            }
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
