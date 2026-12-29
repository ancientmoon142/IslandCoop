// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
public static partial class Tests
{
    static async Task LanguageTests()
    {
        var gm = GameManager.Instance = new GameManager();
        GameLoad.Instance = new GameLoad();
        string folder = Directory.CreateTempSubdirectory("csti-ui-").FullName;
        var s = new Session(new Game(), folder);
        try
        {
            var model = new CardData { UniqueID = Materials.Id(0) };
            GameManager.GiveCard(model, true);
            var screen = new Overlay(s);
            void Press(string word)
            {
                UnityEngine.GUI.Click = word;
                screen.Draw();
                if (UnityEngine.GUI.Click != null)
                    throw new Exception("Button not found " + word);
            }
            Press("Co-op");
            s.Tick();
            Press("中文");
            Press("房主地址");
            Press("1");
            Press("清除");
            Press("完成");
            Press("房间码");
            Press("6");
            Press("完成");
            Ok(s.Game.UseLocalized && !s.Active, "Chinese LAN input without opening room");
            s.Begin(bind: IPAddress.Loopback, port: 0);
            s.Tick();
            Press("工种");
            Press("+ ");
            s.Tick();
            Ok(s.Job == Job.Gather && s.Current.Left == 4, "Chinese planning controls");
            using var peer = new Peer(R(0, "test_location@0", left: 11), IPAddress.Loopback, s.Code, s.Port, s.Identity);
            await Until(() => { s.Tick(); return s.Board?.Target == 11; });
            Press("对齐工时");
            s.Tick();
            Ok(s.Current.Left == 11 && s.Board.Confirmed == 0 && gm.DayTimePoints == 8, "fit a teammate plan to the exact mini-tick without spending time");
            Press("队伍 ");
            Press("清空计划");
            s.Tick();
            Ok(s.Current.Left == 0 && s.Job == Job.Gather, "clear a plan without changing the actual game job");
            Press("#2 ");
            s.Tick();
            Ok(s.Current.Left == 11 && gm.DayTimePoints == 8, "tapping a survivor copies only their finish time");
            Press("补齐落后");
            s.Tick();
            Ok(s.Current.Left == 0, "gap only does not consume future work");
            Press("对齐工时");
            s.Tick();
            Press("分工时间表");
            Ok(s.Current.Left == 11 && s.Board.Confirmed == 0, "roster Fit leaves the game clock untouched");
            Press("营地");
            await Task.Delay(240);
            s.Tick();
            Press("营地状况");
            Press("公共仓库");
            Press("存入 1 件");
            Ok(s.Trade.Pending == null && gm.Calls == 1, "localized store needs second confirmation");
            Press("EN");
            Press("Store 1");
            Ok(s.Trade.Pending == null && !s.Game.UseLocalized, "language switch cancels confirmation and leaves English fallback");
            Press("中文");
            Press("存入 1 件");
            Press("移走并保存游戏");
            await Until(() => { s.Tick(); return s.Trade.Pending == null && s.Board.Camp.Stock[0] == 1; });
            Ok(gm.AllCards.Count == 0 && GameLoad.Instance.Writes == 1, "Chinese transfer confirmation invokes one saved transfer");
            Press("队伍");
            Press("离开");
            Ok(s.Active, "one tap cannot close a room on other survivors");
            Press("留在房间");
            Ok(s.Active, "host cancels shutdown");
            Press("离开");
            Press("确认离开");
            Press("EN");
            Press("Hide Co-op");
            Ok(!s.Active && !s.Visible, "Chinese panel closes and switches back");
        }
        finally
        {
            s.Close("done");
            Directory.Delete(folder, true);
            GameManager.Instance = new GameManager();
            GameLoad.Instance = new GameLoad();
        }
    }
}
