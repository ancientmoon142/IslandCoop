# 第三方组件与权利说明

IslandCoop 是非官方项目。项目原创程序由 IslandCoop contributors 以 [GPL-3.0-only](LICENSE) 提供，版权归相应贡献者。保留本声明与许可全文。再分发本项目的二进制文件时，请一并提供同一版本完整对应源码和构建脚本。

## 外部运行环境

  *Card Survival: Tropical Island* 及其名称、商标、美术、文字、游戏实现和资源由各自权利人拥有。用户自行取得授权副本。仓库仅含互操作所需的接口名称、标识、检查和独立编写的测试替身。

  [LemonLoader 0.6.5.1](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1) 的项目许可证见[上游 Apache-2.0 文本](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/LICENSE.md)。该框架和它的捆绑组件须另行取得，分别适用原许可。项目引用 MelonLoader，并在测试时解析 0Harmony 与 AssetRipper.VersionUtilities。

  [.NET 8](https://github.com/dotnet/runtime/blob/v8.0.6/LICENSE.TXT) 及外部框架提供的原生依赖使用其各自许可。本项目的 DLL 依赖框架提供的运行库。

## 构建与测试工具

构建脚本可下载校验过的 [Android 29 API 接口](https://android.googlesource.com/platform/prebuilts/sdk/+/refs/heads/main/29/public/)、[Eclipse ECJ](https://projects.eclipse.org/projects/eclipse.jdt) 和 [D8/R8](https://r8.googlesource.com/r8/)。构建时还需要 .NET SDK、JDK、Android 构建工具、OpenSSL 等本机工具。上游工具与游戏均未收录在发布资产中。

测试使用的 Assembly-CSharp、UnityEngine 等同名测试程序集从本仓库的简化测试代码编译，仅用于验证适配器。安装包内只有本项目的两个发布 DLL、助手程序、图标、界面资源和许可文件。加载器中的 SceneProbe 由本仓库源码构建。
