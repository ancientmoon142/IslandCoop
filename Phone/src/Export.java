// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;

/** Stream an explicit local export and verify its SHA256 without buffering the APK. */
final class Export {
    static final String INSTALLER = "LemonLoaderInstaller.apk";
    static final String FIX = "IslandCoop-Framework-Fix-test3.apk";
    static final String SOURCES = "Sources.zip";
    static final String SHA = "fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78";
    private static final int LIMIT = 64 * 1024 * 1024;

    static String installerName(String fixHash) {
        return fixHash.isEmpty() ? INSTALLER : FIX;
    }

    static String installerHash(String fixHash) {
        return fixHash.isEmpty() ? SHA : fixHash;
    }

    static int copy(InputStream input, OutputStream output, String expected) throws IOException {
        if (input == null || expected == null)
            throw new IOException("无法读取文件");
        MessageDigest sha;
        try {
            sha = MessageDigest.getInstance("SHA-256");
        } catch (NoSuchAlgorithmException e) {
            throw new IOException(e);
        }
        byte[] block = new byte[32768];
        int n, length = 0;
        while ((n = input.read(block)) != -1) {
            if (n <= 0 || length > LIMIT - n)
                throw new IOException("文件大小异常");
            sha.update(block, 0, n);
            if (output != null)
                output.write(block, 0, n);
            length += n;
        }
        StringBuilder hex = new StringBuilder(64);
        for (byte b : sha.digest())
            hex.append(Character.forDigit((b & 255) >>> 4, 16)).append(Character.forDigit(b & 15, 16));
        if (length == 0 || !expected.equals(hex.toString()))
            throw new IOException("文件校验失败");
        return length;
    }
}
