# 第三方组件与权利说明

IslandCoop 是非官方项目 项目原创程序由 IslandCoop contributors 以 [GPL-3.0-only](LICENSE) 提供 版权归相应贡献者 保留本声明与许可全文 再分发本项目的二进制文件时 请一并提供同一版本完整对应源码和构建脚本

## 外部运行环境

  *Card Survival: Tropical Island* 及其名称 商标 美术 文字 游戏实现和资源由各自权利人拥有 用户自行取得授权副本 仓库仅含互操作所需的接口名称 标识 检查和独立编写的测试替身

  [LemonLoader 0.6.5.1](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1) 的项目许可证见[上游 Apache-2.0 文本](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/LICENSE.md) 该框架和它的捆绑组件须另行取得 分别适用原许可 项目引用 MelonLoader 并在测试时解析 0Harmony 与 AssetRipper.VersionUtilities

  [.NET 8](https://github.com/dotnet/runtime/blob/v8.0.6/LICENSE.TXT) 及外部框架提供的原生依赖使用其各自许可 本项目的 DLL 依赖框架提供的运行库

## 安卓整合助手

完整版助手和整队合集包含独立的 [LemonLoader Installer](https://github.com/LemonLoader/MelonLoaderInstaller) 发布 APK 保持上游原样 由用户选择是否导出和运行 对应的 GPLv3 源码版本为 [39cddc6](https://github.com/LemonLoader/MelonLoaderInstaller/tree/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f) 框架运行时由上游工具另行获取

在助手中点导出两个项目的源码和许可 即可得到两份对应源码 GPLv3 文本 Inter 字体许可及校验清单 文件也可以从 APK 内 `assets/Sources.zip` 解包 详见 [原版安装器说明](Phone/Framework.txt) 和 [Inter 字体许可](Phone/Inter-License.txt)

## 安卓 403 修复工具

[独立修复工具](Phone/Offline/README.md) 是上述 GPLv3 安装器的非官方修改版 使用独立应用标识和签名 修改下载流程 存储兼容性 游戏筛选和备份提示 保留上游补丁引擎 对应源码和构建脚本随修复发布版提供 也可从修复整合助手导出

修复版附带未修改的 LemonLoader 0.6.5.1 框架数据 安装器内的 `assets/IslandOffline` 保留框架许可和声明 其中 dotnet 目录保留运行库和第三方许可 公开安装包不包含 Unity 运行库 玩家从 [上游依赖发布页](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/tag/2019.4.38) 单独取得相应文件 请留意 [上游说明](https://github.com/LavaGang/MelonLoader.UnityDependencies/blob/main/README.md) 和 [Unity 条款](https://unity.com/legal/editor-terms-of-service/software)

测试版 2 在私有暂存副本中使用修改后的安卓启动库和生成器  修改包括存储授权  文件暂存  本地生成与依赖验证  [上游 Apache 许可源码与声明](https://github.com/LemonLoader/MelonLoader/tree/92fd9ea97f75b4f7bed7d3c0a489a257095cc9f1) 和构建所需的 Rust 锁文件随源码附带  NativeSources.zip 随框架助手和对应源码提供依赖声明  colored  exe  pkbuffer 和 pkbuffer_derive 的原始源码  [启动压缩包](https://github.com/LavaGang/Unity-Runtime-Libraries/tree/499ad151080eed6125db0cbfb42440ba75a5a006) 由使用者单独取得

[Mono Cecil 0.11.5](https://www.nuget.org/packages/Mono.Cecil/0.11.5) 作为本地构建工具使用 修复工具不附带此构建依赖

## 电脑版随包组件

两个电脑版包均包含 [Bouncy Castle C# 2.7.0](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) 由 The Legion of the Bouncy Castle Inc. 以 MIT 许可提供 完整许可从 NuGet 原包复制到 `IslandCoop-docs/Licenses/BouncyCastle.md` 桌面插件使用游戏提供的 Unity Mono UnityEngine 和 Newtonsoft.Json 安装包不提供这些运行库

电脑版完整包还包含下列 BepInEx 5 x64 运行文件 安装包内许可位置为 `IslandCoop-docs/Licenses/` 仓库内对应位置为 `Desktop/Licenses/`

- [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) [BepInEx.Harmony](https://github.com/BepInEx/BepInEx.Harmony) [HarmonyX](https://github.com/BepInEx/HarmonyX/tree/v2.9.0) 和 [Harmony](https://github.com/pardeike/Harmony) 使用各自的 MIT 许可 保留附带的兼容程序集和上游更新记录
- [Mono.Cecil](https://github.com/jbevain/cecil/tree/0.10.4) 和 [MonoMod](https://github.com/MonoMod/MonoMod/tree/v22.01.29.01) 使用各自的 MIT 许可
- [UnityDoorstop 4.6.0](https://github.com/NeighTools/UnityDoorstop/tree/v4.6.0) 提供 `winhttp.dll` 完整包保留可独立替换的上游文件 LGPL 2.1 许可文本以及 `IslandCoop-docs/UnityDoorstop-4.6.0-source.zip` 内的对应上游源码和构建文件

## 构建与测试工具

构建脚本可下载校验过的 [Android 29 API 接口](https://android.googlesource.com/platform/prebuilts/sdk/+/refs/heads/main/29/public/) [Eclipse ECJ](https://projects.eclipse.org/projects/eclipse.jdt) 和 [D8/R8](https://r8.googlesource.com/r8/) 构建时还需要 .NET SDK JDK Android 构建工具 OpenSSL 等本机工具 上游工具与游戏均未收录在发布资产中

测试使用的 Assembly-CSharp UnityEngine 等同名测试程序集从本仓库的简化测试代码编译 仅用于验证适配器 安卓轻量助手内只有本项目的两个发布 DLL 助手程序 图标 界面资源和许可文件 加载器中的 SceneProbe 由本仓库源码构建
