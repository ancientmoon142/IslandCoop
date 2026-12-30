// SPDX-License-Identifier: GPL-3.0-only
using System.Windows.Forms;
using static IslandSetup.Setup;
namespace IslandSetup;

internal static class Wizard
{
    internal static int Run()
    {
        Application.EnableVisualStyles();
        string title = T("IslandCoop    Windows setup", "岛屿联机    电脑版安装");
        try
        {
            string? destination = null;
            try { destination = FindGame(); }
            catch (Exception) { /* Manual selection also works for nonstandard Steam libraries. */ }
            if (destination != null)
            {
                var choice = MessageBox.Show(
                    T("Found the game in this folder", "找到游戏目录") + "\n\n" + destination + "\n\n" +
                    T("Select No to choose another game folder", "使用这个目录请选择是    选择其他目录请点否"),
                    title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
                if (choice == DialogResult.Cancel) return 0;
                if (choice == DialogResult.No) destination = null;
            }
            if (destination == null)
            {
                using var picker = new OpenFileDialog
                {
                    Title = T("Choose Card Survival in your Steam library", "请选择 Steam 游戏目录中的原版游戏程序"),
                    FileName = Game, Filter = "Card Survival|" + Game, RestoreDirectory = true,
                    CheckFileExists = true, CheckPathExists = true
                };
                if (picker.ShowDialog() != DialogResult.OK) return 0;
                destination = Path.GetDirectoryName(picker.FileName);
            }
            if (destination == null || !IsGame(destination)) throw new InvalidDataException();
            int count = Install(destination, false);
            if (count > 0)
            {
                string action = FilePresent(destination, "BepInEx/core/BepInEx.dll")
                    ? T("Keep the installed framework and update the mod", "保留已有框架    安装或更新联机插件")
                    : T("Install the framework and mod", "安装框架和联机插件");
                if (MessageBox.Show(action + "\n\n" + destination + "\n\n" +
                    T("Exit the game and back up saves before continuing\nFinish pending transfers in the old mod first",
                        "请先退出游戏并备份存档\n升级前请先用旧版本完成交接并取回自建角色仓库物资"),
                    title, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
                    != DialogResult.OK) return 0;
                Install(destination, true);
                Check(Install(destination, false) == 0);
            }
            MessageBox.Show(T("Files verified\nStart the game in Steam and open a save\nPress F8 to show Coop",
                "文件已核对\n从 Steam 启动游戏并打开存档\n按 F8 打开联机面板    选择中文切换语言"), title);
            return 0;
        }
        catch (Exception)
        {
            MessageBox.Show(T("Setup stopped\nCheck the extracted package and selected game version\nUnknown files and loaders cannot be replaced\nSee the included guide",
                "安装已停止\n请确认完整解压并选中了原版电脑游戏\n请先检查已有框架和同名文件\n排查方法见随包说明"),
                title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}
