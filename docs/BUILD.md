# 从源码构建

在有执行权限的目录构建。Android 上请使用 Termux 私有主目录，共享下载目录用于存放成品。所有命令从项目根目录执行，每个代码块均为一行。构建本项目无需提供游戏安装包或存档。

## 加载器与模组

准备 Bash、Git、.NET 8 SDK、Python 3.10 或更新版本、curl、unzip、zip 和 coreutils。项目的 global.json 在 8.0 系列内选择 SDK，NuGet.Config 清空远端源。开发手机用的是 ARM64 Termux .NET SDK 8.0.128。

```sh
bash tools/check.sh
```

这条命令执行源码审计、加载器与模组的 Release 构建、单进程测试、四进程 TLS 回环组队和模拟目录部署。输出为 `Build/CSTIModLoader.dll`、`Build/IslandCoop.dll` 与 `Build/checks.sha256`。也可分别使用 `bash run.sh`、`bash test-four.sh`、`bash test-deploy.sh`。

首次运行会从[官方发行版](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1)取得 melon_data.zip。使用离线缓存时，设置 `CSTI_MELON_ARCHIVE` 为已取得的原始压缩包的绝对路径。脚本验证归档和三个引用文件的 SHA-256。归档的预期 SHA-256 如下。

```text
1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6
```

不要用游戏目录中的 DLL 替换构建引用。不要分发 refs 下的文件。SDK 通用构建使用 Linux 或 Termux 的命令行工具。测试中的 Unity 和游戏对象由独立编写的测试类提供。

## Android 离线助手

需要 JDK 17 或更新版本、Android 构建工具中的 aapt、aapt2、zipalign 和 apksigner，以及 OpenSSL。开发手机使用了 ARM64 OpenJDK 21 和可在该手机执行的 aapt2。系统软件包的可用性取决于 Termux 环境。确认实际命令可执行后依次运行。

```sh
bash Phone/prepare.sh
```

```sh
bash Phone/test.sh
```

```sh
bash Phone/build.sh
```

准备脚本会获取带固定摘要的 Android 29 编译接口、ECJ 3.38.0、R8 8.3.37。已存在的文件会重新核验。生成的 APK 位于 `Phone/out`。应用最低 API 29，目标 API 34，应用代码只引用 API 29 可用接口。输出经过 ZIP 对齐、签名、Android 10 验签与内嵌 DLL 校验。

| 环境变量 | 用途 |
| --- | --- |
| `PHONE_TOOLS` | 存放 android.jar、ecj.jar 和 r8.jar 的绝对路径，默认 phone-tools |
| `JAVA_BIN`、`AAPT2_BIN` | 指定 Java 与 aapt2 可执行文件 |
| `AAPT_JAR` | aapt2 的资源链接接口，默认使用 android.jar |
| `SIGN_CP` | 存放 apksigner 和 apksig 类的 Java classpath |
| `COOP_KEY_DIR` | 私有签名目录，默认位于用户主目录的 .csti-coop-sign 下 |
| `CSTI_TEST_APK` | 可选的本地游戏副本，只供静态校验，使用绝对路径 |
| `CSTI_INSTALLER` | 可选的官方框架安装器，仅校验指定版本的摘要和清单 |

首次自建助手会在私有目录生成本机签名材料。妥善离线保管，不能提交或转发。使用其他签名重建的 APK 无法直接覆盖安装原助手。工具不会自行卸载助手或游戏。公开证书用于核对原发行方身份，无法用来签名。

## ARM64 Termux 全量测试

若使用 proot，确保 HOME、PREFIX、TMPDIR 和 PATH 指向可用的 Termux 环境。手机测试使用 `$PREFIX/lib/dotnet/dotnet` 和系统 dalvikvm。所有依赖就绪后可一次运行整个手机流程。

```sh
bash tools/check.sh --phone
```

该命令包含框架内置的 Android .NET 8.0.6 运行库、助手 ART 测试以及 APK 模组的四进程模拟菜单联机。请先退出游戏，保留回环端口 41835 可用。设置 `COOP_EXTERNAL=1` 后，还会在下载目录创建一次性测试目录并校验共享存储。测试不会写入实际游戏目录。检查日志保存在 .local/check 内，请只公开脱敏摘要。

## 测试数据与可重复构建

源码包不含 0.2、0.3、0.4 二进制。旧版文件存在于同级历史构建目录时，助手和部署测试还会执行实际旧版升级用例。干净源码包中的部署测试用临时文件模拟成对升级。

构建已启用确定性编译、固定路径映射、稳定 ZIP 顺序与时间戳。使用相同工具链和签名环境才能要求安装包逐字节一致。其他构建者可比较 DLL 或 DEX 内容，独立签名会改变整包摘要。参见[发行流程](RELEASE.md)。
