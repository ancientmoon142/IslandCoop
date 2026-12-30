# 从源码构建

在有执行权限的目录构建 Android 上请使用 Termux 私有主目录 共享下载目录用于存放成品 所有命令从项目根目录执行 每个代码块均为一行 构建本项目无需提供游戏安装包或存档

## Windows 和 Linux 电脑版

在项目根目录准备 .NET 8 SDK Python 3.10 及以上和 curl Linux 还需安装 Mono 6.12 运行环境及其常用系统程序集 例如发行版的 `mono-complete` Windows 使用 .NET Framework 4.7.2 或更新的 4.x 运行测试 可将 `python3` 改成 `py -3` 打包时源码审计还需 Bash 和 Git 使用已有 SDK 和 Mono 即可离线编译缓存过的依赖

```sh
python3 Desktop/build.py --pack
```

此命令先校验依赖 构建和运行桌面回归及两种四进程回环测试 再输出 `dist/desktop/` 仅测试时省略 `--pack` 不需要安卓构建工具 `Desktop/Plugin/bin/Release/net472/` 中仅 `IslandCoop.Desktop.dll` 和 `BouncyCastle.Cryptography.dll` 用于插件目录 安装包包括完整包 仅插件包 对应源码和 SHA-256 清单 两个安装包均在临时目录试装 源码来自当前工作区 请先检查 `git status --short --untracked-files=all` 并确认新增源码可公开 此流程不会推送仓库 签名或发布资源

`Desktop/prepare.py` 固定了 .NET Framework 4.7.2 接口 Unity 2019.4.38 模块接口 Unity Json.NET 3.0.2 BepInEx 5.4.21 与 5.4.23.6 Bouncy Castle 2.7.0 的下载来源和 SHA-256 插件按 BepInEx 5.4.21 和旧版 Unity 的公开接口子集编译 另用 Unity 2022 参考程序集核对调用 安装包使用游戏自带的 Unity 和 Json.NET `Desktop/pack.py` 还会校验和收录完整包内 UnityDoorstop 的上游源码 下载缓存默认为 `Desktop/refs/downloads` 可设置 `ISLAND_DESKTOP_CACHE` 指向离线缓存的绝对路径 不要将引用文件复制到游戏目录或提交到仓库

### 可选验证

- `python3 Desktop/build.py --legacy` 在临时副本中使用 BepInEx 5.4.21 和 Unity Json.NET 3.2.1 AOT 版重跑单进程测试
- `python3 Desktop/build.py --managed "/path/to/Card Survival - Tropical Island_Data/Managed"` 使用 Mono.Cecil 核对实际安装目录的接口 仅检查元数据 无需将游戏 DLL 放到仓库
- 先按下文执行 `bash run.sh` 构建 Android 测试 再执行 `python3 Desktop/build.py --mixed` 四个进程分别模拟电脑四人 电脑房主带两台安卓 安卓房主带两台电脑 菜单测试使用本机回环 TCP 41835 运行前请退出游戏
- `--apk /path/to/IslandCoop-0.6.0-rc.1-android.apk` 可替代 `--mixed` 仅用来源可核验的助手 APK 混合菜单测试会实际运行其中的插件字节 四进程协议测试仍使用当前编译的代码
- ARM64 Termux 上先分别构建两个测试项目 再运行 `COOP_DESKTOP=1 bash test-mobile.sh` 可用框架自带的 .NET 8.0.6 运行安卓进程与桌面 Mono 组队 可选 `COOP_DESKTOP_APK` 指向已核实的安装助手 `COOP_MONO` 指向 Mono 可执行文件
- 测试 协议限制及游戏内待验证项目见[电脑版说明](DESKTOP.md) 两端签名发布流程见[发行说明](RELEASE.md)

## Android 加载器与模组

准备 Bash Git .NET 8 SDK Python 3.10 或更新版本 curl unzip zip 和 coreutils 项目的 global.json 在 8.0 系列内选择 SDK NuGet.Config 清空远端源 开发手机用的是 ARM64 Termux .NET SDK 8.0.128

```sh
bash tools/check.sh
```

这条命令执行源码审计 加载器与模组的 Release 构建 单进程测试 四进程 TLS 回环组队和模拟目录部署 输出为 `Build/CSTIModLoader.dll` `Build/IslandCoop.dll` 与 `Build/checks.sha256` 也可分别使用 `bash run.sh` `bash test-four.sh` `bash test-deploy.sh`

首次运行会从[官方发行版](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1)取得 melon_data.zip 使用离线缓存时 设置 `CSTI_MELON_ARCHIVE` 为已取得的原始压缩包的绝对路径 脚本验证归档和三个引用文件的 SHA-256 归档的预期 SHA-256 如下

```text
1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6
```

不要用游戏目录中的 DLL 替换构建引用 不要分发 refs 下的文件 SDK 通用构建使用 Linux 或 Termux 的命令行工具 测试中的 Unity 和游戏对象由独立编写的测试类提供

## Android 离线助手

需要 JDK 17 或更新版本 Android 构建工具中的 aapt aapt2 zipalign 和 apksigner 以及 OpenSSL 开发手机使用了 ARM64 OpenJDK 21 和可在该手机执行的 aapt2 系统软件包的可用性取决于 Termux 环境 确认实际命令可执行后依次运行

```sh
bash Phone/prepare.sh
```

```sh
bash Phone/test.sh
```

```sh
bash Phone/build.sh
```

准备脚本会获取带固定摘要的 Android 29 编译接口 ECJ 3.38.0 R8 8.3.37 已存在的文件会重新核验 生成的 APK 位于 `Phone/out` 应用最低 API 29 目标 API 34 应用代码只引用 API 29 可用接口 输出经过 ZIP 对齐 签名 Android 10 验签与内嵌 DLL 校验

| 环境变量 | 用途 |
| --- | --- |
| `PHONE_TOOLS` | 存放 android.jar ecj.jar 和 r8.jar 的绝对路径 默认 phone-tools |
| `JAVA_BIN` `AAPT2_BIN` | 指定 Java 与 aapt2 可执行文件 |
| `AAPT_JAR` | aapt2 的资源链接接口 默认使用 android.jar |
| `SIGN_CP` | 存放 apksigner 和 apksig 类的 Java classpath |
| `COOP_KEY_DIR` | 私有签名目录 默认位于用户主目录的 .csti-coop-sign 下 |
| `CSTI_TEST_APK` | 可选的本地游戏副本 只供静态校验 使用绝对路径 |
| `CSTI_INSTALLER` | 构建整合助手时指向未经改动的原版框架安装器 APK |
| `CSTI_INSTALLER_SOURCE` | 可选的上游安装器 Git 工作目录 应包含固定版本提交 |
| `CSTI_PC_MANAGED` | 可选的电脑 Managed 绝对目录 只读核对接口和数据结构 |
| `ISLAND_PREVIOUS_DESKTOP` | 可选的旧版电脑安装包 用临时目录测试升级和回退 |

首次自建助手会在私有目录生成本机签名材料 妥善离线保管 不能提交或转发 使用其他签名重建的 APK 无法直接覆盖安装原助手 工具不会自行卸载助手或游戏 公开证书用于核对原发行方身份 无法用来签名

## 整合助手与整队合集

从 [上游发布页](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1) 取得 `com.lavagang.melonloader.installer.apk` 将其绝对路径设为 `CSTI_INSTALLER`

```sh
bash Phone/build.sh --full
```

构建器按固定摘要检查安装器 从 [上游提交](https://github.com/LemonLoader/MelonLoaderInstaller/tree/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f) 获取对应源码 核对内容后将原 APK 两份源码和许可证写入完整版助手 可以通过 `CSTI_INSTALLER_SOURCE` 复用已有 Git 仓库

## 安卓 403 修复版

[框架安装器和整合助手的构建与验证](../Phone/Offline/README.md)

测试版 2 使用独立的 Rust 安卓启动库和本地生成器  构建前按修复版说明设置 CSTI_RUNTIME_SOURCE 和 ANDROID_NDK_HOME  准备完成后依次执行 Native 构建  安装器编译  签名  测试  上游运行库样本只参与测试和自用构建

修复整合助手使用 `bash Phone/build.sh --fix` 单独构建  需要先完成公开框架安装器的签名和校验  保留原有轻量版和完整版的构建入口

## ARM64 Termux 全量测试

若使用 proot 确保 HOME PREFIX TMPDIR 和 PATH 指向可用的 Termux 环境 手机测试使用 `$PREFIX/lib/dotnet/dotnet` 和系统 dalvikvm 所有依赖就绪后可一次运行整个手机流程

```sh
bash tools/check.sh --phone
```

该命令包含框架内置的 Android .NET 8.0.6 运行库 助手 ART 测试以及 APK 模组的四进程模拟菜单联机 请先退出游戏 保留回环端口 41835 可用 设置 `COOP_EXTERNAL=1` 后 还会在下载目录创建一次性测试目录并校验共享存储 测试不会写入实际游戏目录 检查日志保存在 .local/check 内 请只公开脱敏摘要

同时具备两端工具链时使用下列命令 其中包括两个助手 APK 的构建与 ART 检查 两版 BepInEx 及四进程混合组队

```sh
bash tools/check.sh --all
```

同时指定 `CSTI_TEST_APK` 和 `CSTI_PC_MANAGED` 时还会核对原版注册表 在两端模拟手册浏览 同名自建角色存档检查和四人队伍数据互读 不会执行原版程序 已编译两个测试工程时可独立运行

```sh
python3 tools/check_content.py "$CSTI_TEST_APK" "$CSTI_PC_MANAGED"
```

整队合集和签名清单由 `bash tools/release.sh` 在提交后生成 需要同一套工具 本地依赖和与公开证书对应的签名材料

## 测试数据与可重复构建

源码包不含 0.2 至 0.5 的历史二进制 旧版文件存在于同级历史构建目录时 助手和部署测试还会执行实际旧版升级用例 干净源码包中的部署测试用临时文件模拟成对升级

构建已启用确定性编译 固定路径映射 稳定 ZIP 顺序与时间戳 使用相同工具链和签名环境才能要求安装包逐字节一致 其他构建者可比较 DLL 或 DEX 内容 独立签名会改变整包摘要 参见[发行流程](RELEASE.md)
