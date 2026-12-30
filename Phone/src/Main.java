// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Bundle;
import android.provider.DocumentsContract;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

public final class Main extends Activity {
    private static final int PICK = 29, SAVE_INSTALLER = 31, SAVE_SOURCES = 32;
    private static final int INK = 0xff112f2d, MUTED = 0xff4f625e, TEAL = 0xff086b5c;
    private static final ExecutorService IO = Executors.newSingleThreadExecutor();
    private TextView heading, details, status;
    private Button choose, install;
    private Uri directory;
    private boolean busy = false;
    private int px(int dp) {
        return Math.round(dp * getResources().getDisplayMetrics().density);
    }
    private GradientDrawable fill(int color, int radius) {
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(color);
        bg.setCornerRadius(px(radius));
        return bg;
    }
    private void add(LinearLayout layer, View v, int gap) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        p.topMargin = px(gap);
        layer.addView(v, p);
    }
    private LinearLayout card(LinearLayout root, int tint) {
        LinearLayout group = new LinearLayout(this);
        group.setOrientation(LinearLayout.VERTICAL);
        group.setBackground(fill(tint, 18));
        group.setPadding(px(20), px(20), px(20), px(20));
        add(root, group, 14);
        return group;
    }
    private TextView label(LinearLayout parent, String text, int size, int color, boolean bold, int top) {
        TextView t = new TextView(this);
        t.setText(text);
        t.setTextColor(color);
        t.setTextSize(size);
        t.setLineSpacing(px(2), 1.1f);
        if (bold)
            t.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        add(parent, t, top);
        return t;
    }
    private Button action(LinearLayout parent, String caption, int bg, int fg) {
        Button b = new Button(this);
        b.setText(caption);
        b.setTextColor(fg);
        b.setTextSize(16);
        b.setAllCaps(false);
        b.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        b.setGravity(Gravity.CENTER);
        b.setBackground(fill(bg, 14));
        b.setMinHeight(px(54));
        b.setElevation(0);
        b.setPadding(px(10), px(12), px(10), px(12));
        add(parent, b, 14);
        return b;
    }
    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        ScrollView screen = new ScrollView(this);
        screen.setFillViewport(true);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setPadding(px(18), px(6), px(18), px(32));
        screen.addView(root);
        LinearLayout hero = card(root, 0xff073d3a);
        label(hero, "ISLAND COOP    " + Install.VERSION + (Hashes.FIX_SHA.isEmpty() ? "   候选版" : "   403 修复版 3"), 13, 0xffa5e8bd, true, 0);
        label(hero, "岛屿联机助手", 29, Color.WHITE, true, 6);
        label(hero, "卡牌生存 热带岛屿  v1.05ac\n每台手机安装一次 最多 4 人同玩 ", 15, 0xffd2e7df, false,
                7);
        if (!Hashes.SOURCES.isEmpty()) {
            LinearLayout first = card(root, 0xfffff0cf);
            label(first, "首次安装    先备份游戏数据", 19, INK, true, 0);
            label(first, "已装好 LemonLoader 的玩家直接选择目录\n"
                    + "首次使用请先确认存档和资源包能够恢复\n"
                    + "手机执行 Patch 会清除游戏数据", 15, 0xff753d12, true, 8);
            label(first, !Hashes.FIX_SHA.isEmpty()
                    ? "导出后用文件管理器安装岛屿联机框架助手\n"
                    + "在 Apps 选卡牌生存  先点准备并校验依赖\n"
                    + "首次下载约 25 MB  校验不会修改游戏\n"
                    + "在线校验无需安装或存储权限  手动导入时才需文件访问\n"
                    + "首次授予游戏存储权限后完全退出再启动\n"
                    + "完成框架安装后进游戏主菜单  退出再回到这里"
                    : "导出后用文件管理器安装官方框架工具\n"
                    + "打开工具选中游戏并按提示配置  需要联网\n"
                    + "游戏进入主菜单后完全退出  再回到这里", 15, MUTED, false, 8);
            action(first, Hashes.FIX_SHA.isEmpty() ? "导出官方框架安装包" : "导出框架修复工具", TEAL, Color.WHITE)
                    .setOnClickListener(exportButton(SAVE_INSTALLER));
        }
        LinearLayout main = card(root, Color.WHITE);
        status = label(main, "01    选择游戏的模组目录", 14, TEAL, true, 0);
        heading = label(main, "先检查 LemonLoader", 21, INK, true, 6);
        details = label(main,
                "在内部存储中选择 MelonLoader "
                        + "文件夹 或选择里面的游戏包名目录 只检查这款游戏的框架 模组和联机诊断结果 ",
                15, MUTED, false, 7);
        details.setTextIsSelectable(true);
        label(main, "MelonLoader\n" + Install.GAME, 13, MUTED, false, 10).setTextIsSelectable(true);
        install = action(main, "安装联机模组", TEAL, Color.WHITE);
        install.setVisibility(View.GONE);
        install.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                confirm();
            }
        });
        choose = action(main, "选择目录并检查", 0xffd9f0e6, TEAL);
        choose.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                pick();
            }
        });
        LinearLayout note = card(root, 0xfffff0cf);
        if (Hashes.SOURCES.isEmpty()) {
            label(note, "先备份存档", 16, 0xff753d12, true, 0);
            label(note, "框架需另行配置  手机执行 Patch 会清除游戏数据  没有可恢复的备份时请勿 Patch",
                    14, 0xff6a4819, false, 6);
        } else {
            label(note, "从旧版升级", 16, 0xff753d12, true, 0);
        }
        label(note, "升级前先用旧版完成交接 取回自建角色营地的物资 新版本会按自建配置区分营地 全队都要升级 ",
                14, 0xff6a4819, false, 6);
        LinearLayout help = card(root, Color.WHITE);
        label(help, "进入游戏后", 18, INK, true, 0);
        label(help,
                "1   点右上角 Mods 切换到 IslandCoop 核对下方校验值 再点 Load once 和 Run trusted "
                        + "DLL 每次重启都要授权 ",
                15, MUTED, false, 8);
        StringBuilder digest = new StringBuilder("IslandCoop.dll     SHA-256");
        for (int i = 0; i < 4; i++) {
            digest.append("\n").append(i + 1).append(" 共 4   ");
            digest.append(Hashes.MOD.substring(16 * i, 16 * (i + 1)).toUpperCase(java.util.Locale.ROOT));
        }
        TextView check = label(help, digest.toString(), 14, TEAL, true, 6);
        check.setTypeface(Typeface.MONOSPACE);
        check.setTextIsSelectable(true);
        label(help,
                "2   每人打开自己的存档 点左上角 Coop 房主选 Host LAN 其他人输入房主 IP 和六位房间码 点 "
                        + "Join LAN 仅用于可信局域网 房主点 PIN 展开房间信息 队友对照四组共 16 "
                        + "位校验码 完全相同时再点 Same code ",
                15, MUTED, false, 10);
        label(help,
                "3   点中文 CN 切换语言 点时间栏打开分工表 Fit 对齐工时 Bond "
                + "默认关闭 确认后可减轻孤独 Camp "
                        + "里可以求材料 存取会自动保存游戏 请等交接结束再退出 ",
                15, MUTED, false, 10);
        label(help,
                "4   在原版选择猎人 农夫 游客 人鱼或创建角色 读档后点营地里的岛屿手册 "
                        + "查看特质 蓝图和材料 点条目可发目标 点队员可接应 每人保留自己的世界进度 ",
                15, MUTED, false, 10);
        label(root, "本机离线处理     无需 Root     不读取游戏存档", 13, MUTED, false, 15)
                .setGravity(Gravity.CENTER);
        Button legal = action(root, "开源许可与源码     GPLv3", 0xffd9f0e6, TEAL);
        legal.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                license();
            }
        });
        if (!Hashes.SOURCES.isEmpty())
            action(root, "导出两个项目的源码和许可", 0xffd9f0e6, TEAL).setOnClickListener(exportButton(SAVE_SOURCES));
        setContentView(screen);
    }
    private void license() {
        try {
            String license = new String(Install.bytes(getAssets().open("LICENSE.txt"), 131072),
                    java.nio.charset.StandardCharsets.UTF_8);
            String summary = "IslandCoop " + Install.VERSION + "\n"
                    + "2026 IslandCoop contributors\n"
                    + ("本项目原创程序采用 "
                            + "GPL-3.0-only 按现状提供 不作担保 可依许可复制 修改和再分发 \n\n")
                    + (Hashes.SOURCES.isEmpty() ? "请随安装包一起提供源码和构建脚本"
                        : !Hashes.FIX_SHA.isEmpty()
                        ? "可在助手底部导出模组和修复工具的源码及许可\n"
                        + "框架助手是非官方修改版  内含原版 LemonLoader 框架包  不含游戏和 Unity 库"
                        : "可在助手底部导出联机模组及官方框架安装工具的源码和许可\n"
                        + "随附的 LemonLoader 安装工具来自官方 0.6.5.1 发行版  由原作者独立提供")
                    + "\n\n";
            new AlertDialog.Builder(this)
                    .setTitle("开源许可与源码")
                    .setMessage(summary + license)
                    .setPositiveButton("关闭", null)
                    .show();
        } catch (IOException error) {
            new AlertDialog.Builder(this)
                    .setMessage("未能读取许可证 请查看发行包内的 LICENSE ")
                    .setPositiveButton("关闭", null)
                    .show();
        }
    }
    private View.OnClickListener exportButton(int code) {
        return new View.OnClickListener() {
            public void onClick(View v) {
                export(code);
            }
        };
    }
    private void export(int code) {
        if (busy || Hashes.SOURCES.isEmpty())
            return;
        boolean installer = code == SAVE_INSTALLER;
        Intent request = new Intent(Intent.ACTION_CREATE_DOCUMENT);
        request.addCategory(Intent.CATEGORY_OPENABLE);
        request.putExtra(Intent.EXTRA_LOCAL_ONLY, true);
        request.setType(installer ? "application/vnd.android.package-archive" : "application/zip");
        request.putExtra(Intent.EXTRA_TITLE, installer ? Export.installerName(Hashes.FIX_SHA) : "IslandCoopSources.zip");
        try {
            startActivityForResult(request, code);
        } catch (Exception e) {
            inform("未能打开系统文件选择器", "请确认系统文件管理器可用");
        }
    }
    private void inform(String title, String body) {
        new AlertDialog.Builder(this).setTitle(title).setMessage(body).setPositiveButton("知道了", null).show();
    }
    private void writeExport(int code, Uri uri) {
        if (busy || Hashes.SOURCES.isEmpty())
            return;
        String provider = uri.getAuthority();
        if (!"content".equals(uri.getScheme()) || !DocumentsContract.isDocumentUri(this, uri)
                || !(LocalTree.PROVIDER.equals(provider) || "com.android.providers.downloads.documents".equals(provider))) {
            inform("请选择本地文件夹", "建议保存到手机内部存储的 Download 目录");
            return;
        }
        boolean installer = code == SAVE_INSTALLER;
        String asset = installer ? Export.installerName(Hashes.FIX_SHA) : Export.SOURCES;
        String sum = installer ? Export.installerHash(Hashes.FIX_SHA) : Hashes.SOURCES;
        busy = true;
        choose.setEnabled(false);
        install.setEnabled(false);
        CharSequence previous = status.getText();
        status.setText("正在导出并核对文件");
        IO.execute(new Runnable() {
            public void run() {
                boolean verified = false;
                try {
                    try (InputStream blank = getContentResolver().openInputStream(uri)) {
                        if (blank == null || blank.read() != -1)
                            throw new IOException("请选择新文件");
                    }
                    try (InputStream from = getAssets().open(asset);
                            OutputStream to = getContentResolver().openOutputStream(uri, "w")) {
                        if (to == null)
                            throw new IOException("无法写入");
                        Export.copy(from, to, sum);
                    }
                    try (InputStream saved = getContentResolver().openInputStream(uri)) {
                        Export.copy(saved, null, sum);
                    }
                    verified = true;
                } catch (Exception failure) {
                    // Never start or install the exported file. Report incomplete copies.
                }
                final boolean ok = verified;
                runOnUiThread(new Runnable() {
                    public void run() {
                        if (isDestroyed())
                            return;
                        finishWork();
                        install.setEnabled(true);
                        status.setText(previous);
                        if (!ok)
                            inform("导出没有通过校验", "请勿使用未完成的文件  换一个新的本地文件名重试");
                        else if (installer && !Hashes.FIX_SHA.isEmpty())
                            inform("框架修复工具已导出", "用文件管理器安装刚才保存的 APK\n"
                                    + "打开岛屿联机框架助手  选卡牌生存\n"
                                    + "先点准备并校验依赖  这一步不改游戏\n"
                                    + "在线校验无需授予安装或存储权限\n"
                                    + "Patch 会清除游戏数据  请先确认存档和 OBB 备份可以恢复");
                        else if (installer)
                            inform("官方框架安装包已导出", "在文件管理器中打开刚保存的安装包\n"
                                    + "先备份存档和资源包  确认可恢复后再操作\n"
                                    + "框架工具执行 Patch 时会清除游戏数据\n"
                                    + "框架配置好后进入游戏主菜单  退出后回到助手选择目录");
                        else
                            inform("源码和许可已导出", "已核对本地文件");
                    }
                });
            }
        });
    }
    private void pick() {
        if (busy)
            return;
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE);
        i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION);
        i.putExtra(DocumentsContract.EXTRA_INITIAL_URI,
                DocumentsContract.buildDocumentUri(LocalTree.PROVIDER, Install.ROOT));
        try {
            startActivityForResult(i, PICK);
        } catch (Exception e) {
            problem("无法打开系统文件选择器 可使用压缩包里的手动安装说明 ");
        }
    }
    @Override
    protected void onActivityResult(int code, int result, Intent data) {
        super.onActivityResult(code, result, data);
        if (result != RESULT_OK || data == null || data.getData() == null)
            return;
        if (code == SAVE_INSTALLER || code == SAVE_SOURCES) {
            writeExport(code, data.getData());
        } else if (code == PICK) {
            directory = data.getData();
            process(false);
        }
    }
    private void confirm() {
        if (busy || directory == null)
            return;
        new AlertDialog.Builder(this)
                .setTitle("游戏已完全退出吗")
                .setMessage(
                        "将放入 CSTIModLoader.dll 和 IslandCoop.dll 识别到支持的旧版文件时 会在旁边保留 "
                        + ".bak 备份 不会改动游戏安装包或存档 ")
                .setNegativeButton("取消", null)
                .setPositiveButton("已退出 继续",
                        new android.content.DialogInterface.OnClickListener() {
                            public void onClick(android.content.DialogInterface dialog, int which) {
                                process(true);
                            }
                        })
                .show();
    }
    private void problem(String explanation) {
        status.setText("尚未完成");
        heading.setText("请检查目录与版本");
        details.setText(explanation);
        install.setVisibility(View.GONE);
        choose.setText("重新选择目录");
    }
    private void process(boolean update) {
        if (busy || directory == null)
            return;
        busy = true;
        choose.setEnabled(false);
        choose.setAlpha(.6f);
        install.setVisibility(View.GONE);
        status.setText(update ? "02    写入并核对文件" : "01    正在检查");
        heading.setText(update ? "正在安装" : "读取框架版本");
        details.setText("请保持此窗口打开 ");
        final Uri selected = directory;
        IO.execute(new Runnable() {
            public void run() {
                try {
                    LocalTree fs = new LocalTree(getContentResolver(), selected);
                    Install engine =
                            new Install(fs, Install.bytes(getAssets().open(Install.LOADER), Install.LIMIT),
                                    Install.bytes(getAssets().open(Install.MOD), Install.LIMIT),
                                    Hashes.LOADER, Hashes.MOD);
                    Install.Report report = update ? engine.install() : engine.inspect();
                    String result;
                    try {
                        result = report.ready ? engine.diagnostic() : "";
                    } catch (Exception e) {
                        result = "暂时无法读取游戏内检测结果 ";
                    }
                    final String diag = result;
                    runOnUiThread(new Runnable() {
                        public void run() {
                            if (isDestroyed())
                                return;
                            finishWork();
                            if (report.ready) {
                                status.setText("03    两个 DLL 校验通过");
                                heading.setText("联机模组已就位");
                                details.setText("启动游戏 在 Mods 中授权 IslandCoop \n\n" + diag);
                            } else {
                                status.setText("02    LemonLoader 版本匹配");
                                boolean upgrade = report.isUpgrade();
                                heading.setText(upgrade ? "检测到可升级的旧版文件" : "可以安装联机模组");
                                details.setText(upgrade ? "升级前请先完成交接并取回旧版仓库物资 自建角色的仓库按角色配置分开"
                                                        : "请先彻底退出游戏 再安装加载器和联机模组 ");
                                install.setText(upgrade ? "备份旧 DLL 并升级" : "安装联机模组");
                                install.setVisibility(View.VISIBLE);
                            }
                            choose.setText("重新选择并检查");
                        }
                    });
                } catch (Exception e) {
                    final String msg = e instanceof IOException
                                    && e.getClass() == IOException.class && e.getMessage() != null
                            ? e.getMessage()
                            : "没有完成读写 请检查可用空间 文件访问权限和 .bak 备份 ";
                    runOnUiThread(new Runnable() {
                        public void run() {
                            if (!isDestroyed()) {
                                finishWork();
                                problem(msg);
                            }
                        }
                    });
                }
            }
        });
    }
    private void finishWork() {
        busy = false;
        choose.setEnabled(true);
        choose.setAlpha(1);
    }
}
