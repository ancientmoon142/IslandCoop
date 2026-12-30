// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import static local.island.coop.Install.*;

import java.io.*;
import java.nio.file.*;
import java.util.*;

public final class Check {
    static final String M = ROOT + "/Mods", U = ROOT + "/UserData", T = U + "/TideMods", P = T + "/Plugins",
                        L = M + "/" + LOADER, A = P + "/" + MOD;
    static final String H = ROOT + "/MelonLoader/net8/MelonLoader.dll";
    static byte[] loader, plugin, host;
    static int passed;
    static void ok(boolean pass, String msg) {
        if (!pass)
            throw new AssertionError(msg);
        passed++;
        System.out.println("PASS " + msg);
    }
    interface Action {
        void go() throws Exception;
    }
    static void refused(Action action, String msg) throws Exception {
        try {
            action.go();
            throw new AssertionError(msg);
        } catch (IOException expected) {
            ok(true, msg);
        }
    }
    static final class Memory implements Tree {
        Map<String, byte[]> files = new HashMap<>();
        Set<String> dirs = new HashSet<>();
        boolean truncate, failRename, failMod;
        int writes;
        Memory() {
            dirs.addAll(Arrays.asList(ROOT, ROOT + "/MelonLoader", ROOT + "/MelonLoader/net8", M));
            files.put(H, host);
        }
        void place(byte[] old) {
            dirs.addAll(Arrays.asList(U, T, P));
            files.put(A, old);
        }
        Install engine() throws Exception {
            return new Install(this, loader, plugin, digest(loader), digest(plugin));
        }
        public String find(String parent, String name, boolean folder) {
            String path = parent + "/" + name;
            return (folder ? dirs.contains(path) : files.containsKey(path)) ? path : null;
        }
        public String create(String parent, String name, boolean directory) throws IOException {
            String id = parent + "/" + name;
            check(dirs.contains(parent) && !dirs.contains(id) && !files.containsKey(id), "conflict");
            writes++;
            if (directory)
                dirs.add(id);
            else
                files.put(id, new byte[0]);
            return id;
        }
        public String rename(String id, String name) throws IOException {
            if ((failRename || (failMod && name.equals(MOD))) && id.endsWith(".tmp"))
                throw new IOException("interrupted");
            String out = id.substring(0, id.lastIndexOf('/') + 1) + name;
            check(!files.containsKey(out) && files.containsKey(id), "rename");
            writes++;
            files.put(out, files.remove(id));
            return out;
        }
        public InputStream read(String id) {
            return new ByteArrayInputStream(files.get(id));
        }
        public OutputStream write(String id) throws IOException {
            check(id.endsWith(".tmp"), "must stage");
            return new ByteArrayOutputStream() {
                public void close() {
                    byte[] all = toByteArray();
                    files.put(id, truncate ? Arrays.copyOf(all, all.length / 2) : all);
                }
            };
        }
    }
    static byte[] readAsset(java.util.zip.ZipFile zip, String name) throws IOException {
        try (InputStream in = zip.getInputStream(zip.getEntry("assets/" + name))) {
            ByteArrayOutputStream data = new ByteArrayOutputStream();
            byte[] chunk = new byte[8192];
            int length;
            while ((length = in.read(chunk)) > 0)
                data.write(chunk, 0, length);
            return data.toByteArray();
        }
    }
    public static void main(String[] args) throws Exception {
        host = Files.readAllBytes(Paths.get("refs/MelonLoader.dll"));
        loader = Files.readAllBytes(Paths.get("Build", LOADER));
        plugin = Files.readAllBytes(Paths.get("Build", MOD));
        byte[] sample = "local export".getBytes("UTF-8");
        String expected = digest(sample);
        ByteArrayOutputStream exported = new ByteArrayOutputStream();
        ok(Export.copy(new ByteArrayInputStream(sample), exported, expected) == sample.length &&
                Arrays.equals(exported.toByteArray(), sample), "stream and verify a local export");
        refused(() -> Export.copy(new ByteArrayInputStream(new byte[0]), null, expected), "reject empty export");
        refused(() -> Export.copy(new ByteArrayInputStream(sample), null, digest(loader)), "reject export mismatch");
        Memory fs = new Memory();
        ok(root(fs, ROOT).equals(ROOT) && root(fs, "primary:MelonLoader").equals(ROOT),
                "selected local game or loader folder");
        refused(() -> root(fs, "primary:Download"), "wrong directory refused");
        refused(()
                        -> new Install(fs, plugin, loader, digest(loader), digest(plugin)),
                "unexpected payload refused");
        fs.files.remove(H);
        refused(() -> fs.engine().install(), "no write without framework");
        fs.files.put(H, plugin);
        refused(() -> fs.engine().install(), "wrong framework refused");
        fs.files.put(H, host);
        fs.files.put(L, host);
        refused(() -> fs.engine().install(), "unknown loader preserved");
        fs.files.remove(L);
        fs.place(loader);
        refused(() -> fs.engine().install(), "unknown mod preserved");
        ok(fs.writes == 0 && fs.files.get(A) == loader, "preflight failures all read-only");
        Memory clean = new Memory();
        ok(!clean.engine().inspect().ready && clean.writes == 0, "first scan makes no writes");
        ok(clean.engine().install().ready && Arrays.equals(clean.files.get(L), loader)
                        && Arrays.equals(clean.files.get(A), plugin),
                "both shipped DLLs verified");
        int first = clean.writes;
        ok(clean.engine().install().ready && first == clean.writes, "reinstall does not rewrite files");
        Memory broken = new Memory();
        broken.truncate = true;
        refused(() -> broken.engine().install(), "truncated write rejected");
        ok(!broken.files.containsKey(A) && !broken.files.containsKey(L),
                "partial writes never have loadable extension");
        broken.truncate = false;
        ok(broken.engine().install().ready, "retry after incomplete write");
        Memory second = new Memory();
        second.failMod = true;
        refused(() -> second.engine().install(), "second DLL interruption detected");
        ok(!second.files.containsKey(L) && !second.files.containsKey(A),
                "first install rolls back both files on failure");
        second.failMod = false;
        ok(second.engine().install().ready, "first install can be retried after rollback");
        Path loaderFile = Paths.get("../TideLoader-0.2/Build/" + LOADER);
        byte[] legacy = Files.isRegularFile(loaderFile) ? Files.readAllBytes(loaderFile) : null;
        if (legacy != null) {
            Memory update = new Memory();
            update.files.put(L, legacy);
            update.place(plugin);
            Report before = update.engine().inspect();
            ok(!before.ready && before.isUpgrade() && "0.2".equals(before.loaderVersion),
                    "identify old loader without changing mod");
            update.failRename = true;
            refused(() -> update.engine().install(), "interrupted loader replacement");
            ok(Arrays.equals(update.files.get(L), legacy), "interrupted upgrade restores original loader");
            update.failRename = false;
            ok(update.engine().install().ready && Arrays.equals(update.files.get(L), loader),
                    "loader upgrade to " + VERSION);
            ok(update.files.entrySet().stream().anyMatch(e
                       -> e.getKey().contains(".0.2-") && e.getKey().endsWith(".bak")
                               && Arrays.equals(e.getValue(), legacy)),
                    "old loader backup retained");
        }
        for (String v : new String[] {"0.3", "0.4"}) {
            Path path = Paths.get("../IslandCoop-" + v + "/Build/" + MOD);
            if (!Files.isRegularFile(path))
                continue;
            byte[] prev = Files.readAllBytes(path);
            Memory up = new Memory();
            up.place(prev);
            ok(up.engine().inspect().version.equals(v), "identify known " + v + " release");
            if (legacy != null) {
                up.files.put(L, legacy);
                up.failMod = true;
                refused(() -> up.engine().install(), "second rename stops paired " + v + " upgrade");
                ok(Arrays.equals(up.files.get(L), legacy) && Arrays.equals(up.files.get(A), prev),
                        "paired " + v + " update restores both originals");
                up.failMod = false;
            }
            up.failRename = true;
            refused(() -> up.engine().install(), "interrupted " + v + " replacement detected");
            ok(Arrays.equals(up.files.get(A), prev), "rollback restores " + v + " DLL after interruption");
            up.failRename = false;
            ok(up.engine().install().ready && Arrays.equals(up.files.get(A), plugin),
                    "upgrade " + v + " to " + VERSION);
            ok(up.files.entrySet().stream().anyMatch(
                       e -> e.getKey().endsWith(".bak") && Arrays.equals(e.getValue(), prev)),
                    "old " + v + " DLL retained as backup");
        }
        Path apk = Paths.get("Phone/out/IslandCoop-" + OLD5_VERSION + "-android.apk");
        if (Files.isRegularFile(apk)) {
            Memory previous = new Memory();
            byte[] oldLoader, oldMod;
            try (java.util.zip.ZipFile zip = new java.util.zip.ZipFile(apk.toFile())) {
                oldLoader = readAsset(zip, LOADER);
                oldMod = readAsset(zip, MOD);
            }
            previous.files.put(L, oldLoader);
            previous.place(oldMod);
            Report old = previous.engine().inspect();
            ok(OLD5_VERSION.equals(old.loaderVersion) && OLD5_VERSION.equals(old.version) && old.isUpgrade(),
                    "recognize both original " + OLD5_VERSION + " APK payloads");
            previous.failMod = true;
            refused(() -> previous.engine().install(), "interrupted " + OLD5_VERSION + " paired update");
            ok(Arrays.equals(previous.files.get(L), oldLoader) && Arrays.equals(previous.files.get(A), oldMod),
                    "recover both " + OLD5_VERSION + " DLLs");
            previous.failMod = false;
            ok(previous.engine().install().ready && Arrays.equals(previous.files.get(L), loader)
                            && Arrays.equals(previous.files.get(A), plugin),
                    "retry " + OLD5_VERSION + " paired update");
            for (byte[] payload : new byte[][] {oldLoader, oldMod})
                ok(previous.files.entrySet().stream().anyMatch(
                           e -> e.getKey().contains("." + OLD5_VERSION + "-") && e.getKey().endsWith(".bak")
                                   && Arrays.equals(e.getValue(), payload)), "verified " + OLD5_VERSION + " backup");
        }
        clean.dirs.add(T + "/IslandCoop");
        clean.files.put(T + "/IslandCoop/runtime.txt",
                "CSTI_GAME_READY save=True bond=False secret=private-data".getBytes("UTF-8"));
        String status = clean.engine().diagnostic();
        ok(!status.contains("private-data") && status.contains("孤独感") && !status.contains("保存"),
                "diagnostic flags without raw private messages");
        System.out.println("PHONE_TEST_PASS " + passed);
    }
}
