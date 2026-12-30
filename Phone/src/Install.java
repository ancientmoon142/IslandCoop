// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.UUID;

/**
 * Installs only the two embedded DLLs in a user-selected, verified mod-loader directory.
 * All I/O is local. No game APK, game package data, external downloads, or save access.
 */
final class Install {
    static final String VERSION = "0.6.0-rc.1";
    static final String OLD_LOADER = "5e25a3919a06b50b20514ad1e058ad958cb7e169f218083858436346309cfbef";
    static final String GAME = "com.winterspringgames.survivaljourney";
    static final String ROOT = "primary:MelonLoader/" + GAME;
    static final String HOST = "5cd70450db040884645cc87694335eb2defbb8ce840fc149eed709ead3d2b03f";
    static final String OLD3 = "608875f112722754327bfc90351824ade7b2284543717f00a1e449d53861f5f9";
    static final String OLD4 = "38d2ac767f345ab20068e9b1457392db153c61e7656926d6933c6add9e03dee9";
    static final String OLD5_VERSION = "0.5.0-rc.1";
    static final String OLD5_LOADER = "e04d986e0a0ff1f6f86cdbba99b19a24b8162293552ede15cc94f2bd4fa2180b";
    static final String OLD5 = "c81b82c9c9b664154fceac3cfe0c7f573095b9d0c54aeffbd8d7904dfe6947e1";
    static final String LOADER = "CSTIModLoader.dll", MOD = "IslandCoop.dll";
    static final int LIMIT = 4 * 1024 * 1024;
    interface Tree {
        String find(String parent, String name, boolean directory) throws IOException;
        String create(String parent, String name, boolean directory) throws IOException;
        String rename(String id, String name) throws IOException;
        InputStream read(String id) throws IOException;
        OutputStream write(String id) throws IOException;
    }
    private final Tree fs;
    private final byte[] loader, plugin;
    private final String loaderSha, pluginSha;
    Install(Tree fs, byte[] loader, byte[] plugin, String loaderSha, String pluginSha) throws IOException {
        this.fs = fs;
        this.loader = loader;
        this.plugin = plugin;
        this.loaderSha = loaderSha;
        this.pluginSha = pluginSha;
        check(loader.length > 0 && plugin.length > 0 && digest(loader).equals(loaderSha)
                        && digest(plugin).equals(pluginSha),
                "内置文件校验失败 请重新获取完整安装包 ");
    }
    static void check(boolean ok, String message) throws IOException {
        if (!ok)
            throw new IOException(message);
    }
    static String root(Tree fs, String selected) throws IOException {
        if ("primary:MelonLoader".equals(selected))
            selected = fs.find(selected, GAME, true);
        check(ROOT.equals(selected),
                "请选择内部存储中的 MelonLoader 或其中的游戏包名目录 若没有该目录 请先检查框架 ");
        return selected;
    }
    static byte[] bytes(InputStream input, int limit) throws IOException {
        check(input != null, "无法读取文件 ");
        try (InputStream stream = input; ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            byte[] block = new byte[16384];
            int n;
            while ((n = stream.read(block)) != -1) {
                check(n > 0 && out.size() <= limit - n, "文件大小异常 ");
                out.write(block, 0, n);
            }
            return out.toByteArray();
        }
    }
    static String digest(byte[] content) {
        try {
            byte[] sum = MessageDigest.getInstance("SHA-256").digest(content);
            StringBuilder hex = new StringBuilder(64);
            for (byte b : sum)
                hex.append(Character.forDigit((b & 255) >>> 4, 16)).append(Character.forDigit(b & 15, 16));
            return hex.toString();
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }
    private String sha(String id) throws IOException {
        return id == null ? "" : digest(bytes(fs.read(id), LIMIT));
    }
    private String dir(String parent, String name, boolean create) throws IOException {
        if (parent == null)
            return null;
        String value = fs.find(parent, name, true);
        if (value == null && create)
            value = fs.create(parent, name, true);
        return value;
    }
    private String file(String parent, String name) throws IOException {
        return parent == null ? null : fs.find(parent, name, false);
    }
    private String tide(boolean create) throws IOException {
        return dir(dir(ROOT, "UserData", create), "TideMods", create);
    }
    private String plugins(boolean create) throws IOException {
        return dir(tide(create), "Plugins", create);
    }
    private String verifyBase() throws IOException {
        String host = file(dir(dir(ROOT, "MelonLoader", false), "net8", false), "MelonLoader.dll");
        check(host != null, "没有找到框架 请先配置 LemonLoader 0.6.5.1 并运行游戏到主菜单 ");
        check(HOST.equals(sha(host)), "框架与测试版本不一致 请核对 LemonLoader 0.6.5.1 ");
        String mods = dir(ROOT, "Mods", false);
        check(mods != null, "缺少 Mods 目录 请先运行配置好框架的游戏 然后完全退出 ");
        return mods;
    }
    static final class Report {
        final boolean ready;
        final String loaderVersion, version;

        Report(String loaderVersion, String version) {
            this.loaderVersion = loaderVersion;
            this.version = version;
            ready = VERSION.equals(loaderVersion) && VERSION.equals(version);
        }

        boolean isUpgrade() {
            return (!version.isEmpty() && !VERSION.equals(version))
                    || (!loaderVersion.isEmpty() && !VERSION.equals(loaderVersion));
        }
    }

    Report inspect() throws IOException {
        String mods = verifyBase();
        String h = sha(file(mods, LOADER));
        String loaderVersion = h.isEmpty() ? ""
                : h.equals(loaderSha)      ? VERSION
                : h.equals(OLD_LOADER)     ? "0.2"
                : h.equals(OLD5_LOADER)    ? OLD5_VERSION
                                           : null;
        check(loaderVersion != null, "已有其他加载器文件 已保留 请人工核对 ");
        String m = sha(file(plugins(false), MOD));
        String v = m.isEmpty()        ? ""
                : m.equals(pluginSha) ? VERSION
                : m.equals(OLD3)      ? "0.3"
                : m.equals(OLD4)      ? "0.4"
                : m.equals(OLD5)      ? OLD5_VERSION
                                      : null;
        check(v != null, "已有不同的 IslandCoop.dll 已保留 请人工核对 ");
        return new Report(loaderVersion, v);
    }

    String diagnostic() throws IOException {
        String id = file(dir(tide(false), "IslandCoop", false), "runtime.txt");
        if (id == null)
            return "暂无游戏内检测记录 进入测试存档并打开 Coop 后再检查 ";
        String last = new String(bytes(fs.read(id), 4096), java.nio.charset.StandardCharsets.UTF_8);
        if (!last.contains("CSTI_GAME_READY"))
            return "上次检测时游戏尚未就绪 载入存档后再打开 Coop ";
        String[] ids = {"save", "bond", "inventory", "sticks", "exchange", "rest"};
        String[] names = {"保存", "孤独感", "地面卡牌", "木棍识别", "物资转移", "休息"};
        StringBuilder off = new StringBuilder();
        for (int n = 0; n < ids.length; n++)
            if (!last.contains(ids[n] + "=True")) {
                if (off.length() > 0)
                    off.append(" ");
                off.append(names[n]);
            }
        return "上次检测已读取角色和位置 "
                + (off.length() == 0 ? "主要接口可识别 " : "尚未确认" + off + " ");
    }
    // Staging never creates a loadable file. Keep a verified backup beside
    // each old DLL. The document provider offers no multi-file transaction.
    private final class Change {
        final String parent, name, wanted, previous, oldVersion;
        String stage, backup;
        boolean installed;

        Change(String parent, String name, String wanted, String oldVersion, String previous) {
            this.parent = parent;
            this.name = name;
            this.wanted = wanted;
            this.oldVersion = oldVersion;
            this.previous = previous;
        }

        void stage(byte[] content) throws IOException {
            String current = sha(file(parent, name));
            if (wanted.equals(current))
                return;
            check(current.equals(previous), "目标文件已发生变化 请重新检查 ");
            stage = fs.create(parent, "Coop-" + UUID.randomUUID() + ".tmp", false);
            try (OutputStream out = fs.write(stage)) {
                check(out != null, "无法写入暂存文件 ");
                out.write(content);
                out.flush();
            }
            check(wanted.equals(sha(stage)), "暂存校验失败 未替换原文件 ");
        }

        void commit() throws IOException {
            if (stage == null)
                return;
            String current = file(parent, name);
            check(previous.equals(sha(current)), "原文件已发生变化 请重新检查 ");
            check(wanted.equals(sha(stage)), "暂存文件发生变化 请重新检查 ");
            if (current != null) {
                String copy = name + "." + oldVersion + "-" + UUID.randomUUID() + ".bak";
                backup = fs.rename(current, copy);
                check(previous.equals(sha(backup)), "旧版备份未通过校验 ");
            }
            check(file(parent, name) == null, "目标位置已被占用 ");
            String made = fs.rename(stage, name);
            installed = true;
            check(wanted.equals(sha(made)) && made.equals(file(parent, name)),
                    "安装后校验失败 请保留备份并再次检查 ");
        }

        void rollback() throws IOException {
            if (!installed && backup == null)
                return;
            String current = file(parent, name);
            if (installed && current != null) {
                check(wanted.equals(sha(current)), "检测到文件另有改动 已保留 ");
                fs.rename(current, "Coop-" + UUID.randomUUID() + ".tmp");
            }
            if (backup != null) {
                check(file(parent, name) == null && previous.equals(sha(backup)), "请检查 .bak 备份 ");
                check(previous.equals(sha(fs.rename(backup, name))), "还原后校验失败 ");
            }
        }
    }

    Report install() throws IOException {
        Report state = inspect();
        if (state.ready)
            return state;
        String mods = verifyBase();
        Change framework = new Change(mods, LOADER, loaderSha, state.loaderVersion,
                state.loaderVersion.isEmpty()                 ? ""
                        : VERSION.equals(state.loaderVersion) ? loaderSha
                        : OLD5_VERSION.equals(state.loaderVersion) ? OLD5_LOADER
                                                                   : OLD_LOADER);
        Change coop = new Change(plugins(true), MOD, pluginSha, state.version,
                state.version.isEmpty()                 ? ""
                        : VERSION.equals(state.version) ? pluginSha
                        : "0.3".equals(state.version) ? OLD3
                        : OLD5_VERSION.equals(state.version) ? OLD5
                                                             : OLD4);
        framework.stage(loader);
        coop.stage(plugin);
        verifyBase();
        try {
            framework.commit();
            coop.commit();
            Report result = inspect();
            check(result.ready, "文件尚未齐全 请检查目录后重试 ");
            return result;
        } catch (IOException | RuntimeException e) {
            boolean recovered = true;
            for (Change change : new Change[] {coop, framework}) {
                try {
                    change.rollback();
                } catch (Exception rollback) {
                    e.addSuppressed(rollback);
                    recovered = false;
                }
            }
            if (!recovered)
                throw new IOException("未能完整还原 请勿启动游戏 先检查两个 DLL 和 .bak 备份 ", e);
            throw e;
        }
    }
}
