# 加载器接口

`CSTIModLoader.dll` 通过 LemonLoader 作为 MelonMod 运行。它在初始化和场景回调中尝试绑定指定游戏，最多六次。包名、版本与 Unity 任一不符时保留未激活状态。遇到被裁剪的 Unity 属性时使用框架提供的版本信息。若包名缺失，只接受以目标应用专属 files 路径结尾的备用标识。

## 文件布局

以游戏的 `MelonLoader/com.winterspringgames.survivaljourney` 目录为起点。

| 路径 | 用途 |
| --- | --- |
| `Mods/CSTIModLoader.dll` | 框架加载的入口 |
| `UserData/TideMods/Plugins/*.dll` | 经玩家授权的外部模组 |
| `UserData/TideMods/disabled.txt` | 一行一个停用的模组标识 |
| `UserData/TideMods/no-menu.flag` | 该文件存在时隐藏授权菜单，外部模组不会运行 |
| `UserData/TideMods/loader.log` | 启动、接口与场景诊断，超过 512 KiB 后于下次启动轮转 |
| `UserData/TideMods/IslandCoop/` | 联机诊断和本机交接记录，请勿公开上传 |

内置 SceneProbe 来自本仓库的 `loader/Probe`，只观察场景。外部模组按文件名排序，最多检查 64 个 DLL，每个最多 8 MiB。标识取文件名去掉扩展名，长度 1 至 64，使用 ASCII 字母、数字、点、连字符或下划线。标识忽略大小写去重，不能替换内置模组。

## 编写插件

目标框架为 .NET 8。下面是可编译成类库的最小入口。类位于全局命名空间，方法必须是公开静态方法并返回字符串。

```csharp
public static class TideEntry
{
    public static string Start() => "Hello from my mod";
    public static string Scene(int index, string name) => $"Scene {index}";
}
```

在 `Start` 中订阅需要的事件。处理初始化失败时应自行撤销订阅，并在应用退出时清理资源。场景切换时销毁旧游戏对象引用。网络线程只能提交数据，Unity 对象仅在主线程访问。不要在返回字符串中包含账号、地址、存档名或其他私人信息。

`Mods` 菜单显示完整的 SHA-256。先点 `Load once`，5 秒内再次确认。加载器重新读取文件、核对内容，再从已核验的字节加载程序集。旧的共享目录白名单没有执行权限。已加载的代码要到进程退出才会卸载，停用选项在下次启动生效。插件初始化或场景回调异常会被隔离，插件自行订阅的回调需要自己负责。

## 故障排查

  看不到 Mods 时先检查框架是否启动，是否存在 no-menu.flag，以及包名与引擎是否匹配。

  看到 UNTRUSTED 表示等待核对。遇到 ERROR 时完全退出，核对 DLL 和脱敏后的错误类别。

  看不到 Co-op 时确认加载日志有 CSTI_COOP_READY。载入测试存档后打开面板，检查 runtime.txt 中的 CSTI_GAME_READY。save、bond、inventory、sticks、exchange 和 rest 表示可识别能力，仍需逐项实测。

  直接放进框架 Mods 目录的其他 DLL 不受此加载器菜单控制。只能使用可信来源的框架和模组。
