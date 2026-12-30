// SPDX-License-Identifier: GPL-3.0-only
namespace Island;
// Language is a local display setting. All protocol values stay language independent.
// An ASCII switch remains visible even if the Unity skin has no CJK glyphs.
public sealed partial class Overlay
{
    bool zh;
    string T(string original, string chinese) => zh ? chinese : original;
    static readonly string[] WorkNames = { "工作", "采集", "建造", "烹饪", "休息", "旅行", "交谈", "探索", "捕鱼", "狩猎", "耕种", "养殖", "制作", "研究", "治疗", "战斗", "潜水", "交接" };
    static readonly string[] Calls = { "无", "求助", "需要水", "需要食物", "集合", "等一下", "准备好" };
    static readonly string[] Goods ={
        "木棍","石头","绳索","木材","长木棍","纤维","纤维绳","燧石","燧石片","黏土",
        "泥砖","沙子","木板","木炭","椰子外皮","干树叶","灰烬","骨头","骨片","羽毛",
        "大石头","刨花","盐","棕榈叶","树叶床","简易床","木床","吊床","椅子","织布机","带遮盖的树叶床"};
    string TaskName(Job value) => zh ? WorkNames[(int)value] : value.ToString();
    string SignalName(Signal value) => zh ? Calls[(int)value] : value.ToString();
    string ItemName(int value) => zh ? Goods[value] : Materials.Label(value);
    string TextOf(string value)
    {
        if (!zh)
            return value;
        if (value.StartsWith("Reserving ", StringComparison.Ordinal))
            return "正在预留物品";
        if (value.StartsWith("Retry ", StringComparison.Ordinal))
            return "正在重连 " + value.Substring(6);
        return value switch
        {
            "Coop" => "联机",
            "Hide Coop" => "收起",
            "Camp" => "营地",
            "Team" => "队伍",
            "Leave" => "离开",
            "Host LAN" => "创建局域网房间",
            "Join LAN" => "加入局域网房间",
            "Clear" => "清除",
            "Done" => "完成",
            "Clear call" => "取消信号",
            "Fit" => "对齐工时",
            "Bond OFF" => "陪伴 未启用",
            "Apply to save? Tap again" => "再次点击启用孤独感调整",
            "Supplies" => "公共仓库",
            "Island" => "营地状况",
            "In stock" => "下一种有货的物资",
            "Store 1" => "存入 1 件",
            "Take 1" => "取出 1 件",
            "Remove and save" => "移走并保存游戏",
            "Receive and save" => "领取并保存游戏",
            "Card moved" => "物品已经转移",
            "No change" => "物品没有变化",
            "Confirm and save" => "确认并保存游戏",
            "Confirm unchanged?" => "确认没有变化",
            "Check your game before choosing" => "请先核对游戏中的实际卡牌",
            "No loose card" => "地面无可用卡牌",
            "Chest empty" => "此物资暂无库存",
            "Facility stays at this site" => "设施只能在本地点存取",
            "Loose materials only" => "仅支持合格的地面物资",
            "Rest unavailable" => "暂时不能休息",
            "Rest requested" => "已请求游戏内休息",
            "Check the Rest action" => "请检查休息是否生效",
            "Rest blocked in game" => "当前不满足原版休息条件",
            "No matching Rest" => "当前空余时间不足",
            "Wait for sync" => "等待同步",
            "Ready" => "已就绪",
            "Online" => "已连接",
            "Hosting" => "房间已创建",
            "Connecting" => "正在连接",
            "Offline" => "离线",
            "Disconnected" => "连接已断开",
            "Host paused" => "房主暂停了游戏",
            "Room full" => "房间已满",
            "Verify host" => "请核对房主校验码",
            "Verification expired" => "核对超时 请重新加入",
            "Try again in 30s" => "尝试过多 请稍后重试",
            "Host identity changed" => "房主校验码已变 请重新加入",
            "No character or area ID" => "缺少角色或地点编号",
            "Wrong camp or player" => "营地或玩家不匹配",
            "Wrong code" => "房间码错误",
            "Version mismatch" => "模组版本不同",
            "Clock incompatible" => "时间设置不同",
            "Wait for teammates" => "请等候队友",
            "Check LAN IP or code" => "请检查局域网地址和房间码",
            "Check private IPv4" => "请填写局域网 IPv4",
            "LAN unavailable" => "局域网不可用",
            "Game paused - rejoin" => "游戏暂停 请重新加入",
            "Room changed - rejoin" => "房间已改变 请重新加入",
            "Seat expired - rejoin" => "席位已过期 请重新加入",
            "Clock reversed - rejoin" => "时间回退 请核对存档后重连",
            "Save slot changed - rejoin" => "存档已切换 请重新加入",
            "Character changed" => "角色已变化",
            "Slow connection - rejoin" => "网络过慢 请重连",
            "Open a game save" or "Open a save to play" => "请先进入游戏存档",
            "Waiting for GameManager" => "等待游戏初始化",
            "Waiting for game or travel" => "正在载入或旅行",
            "Action running" => "正在行动",
            "Stat unavailable or busy" => "孤独感暂不可用 请等待空闲",
            "Bond stopped" => "已停止调整孤独感",
            "Wait for idle game" => "等待游戏空闲",
            "Save your game first" => "请先在原版游戏中保存",
            "Camp unavailable" or "Camp storage unavailable" => "暂时无法使用仓库",
            "Check camp data" or "Camp data unreadable" => "请核对仓库记录",
            "Shared ground supplies" => "同地点的队友可以存取",
            "Transfer complete" => "交接完成",
            "Reservation cancelled" => "已撤销预留",
            "Storage error - check journal" => "存储出错 请保留交接记录",
            "Check location" => "请核对地点",
            "Return to original site" => "请回到原地点",
            "Card count does not match" => "卡牌数量与选择不符",
            "Finish previous island order" => "请先回到上个营地完成交接",
            "No item in camp" or "Item already taken" => "该物资已被取走",
            "Catch up first" => "请先补齐时间差",
            "Review unavailable" or "Transfer unavailable" => "暂时无法交接",
            "No loose item" => "地面无可转移的卡牌",
            "Unverified item model" => "原版物品未通过校验",
            "Facility already here" => "当前已有同类设施",
            "Game changed" or "Card or site changed" => "卡牌或地点已变化",
            "Save slot unavailable" or "Use original save" => "请使用原来的存档",
            "Earlier save - check backup" => "发现旧存档 请核对备份",
            "Saved stock changed - check backup" => "存档物资不符 请核对备份",
            "Saved - confirming with host" => "游戏已保存 等待房主确认",
            "Saved character mismatch" => "存档角色不符 请核对存档",
            "Saved clock or route mismatch" => "存档时间或旅行地点不符",
            "Saved area mismatch" => "存档地点不符",
            "Saved stock mismatch" => "存档库存不符",
            "Order mismatch - check host" => "交接状态异常 请与房主核对",
            "Host storage error" => "房主存储出错 请保留记录",
            "Waiting for game" => "等待原版游戏处理",
            "Save not confirmed" => "保存未确认 请核对卡牌",
            "Recovering transfer" => "正在恢复交接",
            "Check your card" or "Check your card before resolving" => "请先核对地面卡牌",
            "Checking with host" => "等待房主核对",
            "Asking" => "请求中",
            "Applying" => "游戏处理中",
            "Committing" => "等待确认",
            "Aborting" => "正在撤销",
            _ => value
        };
    }
}
