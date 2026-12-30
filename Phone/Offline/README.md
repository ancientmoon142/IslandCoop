# 安卓 403 和安装回调修复测试版 3

面向安卓 10 起的 ARM64 手机  只适用于卡牌生存 热带岛屿 v1.05ac 和 Unity 2019.4.38f1

[已装岛屿联机助手时只下载框架修复工具](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Framework-Fix-test3.apk)

[新玩家下载含模组和修复工具的整合助手](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Android-403-test3.apk)

**手机端 Patch 和还原应用都会重装游戏并清除应用数据  先备份存档和 OBB 并确认能够恢复**

[上游备份说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

### 看日志选处理方法

| 停住的位置 | 建议 |
| --- | --- |
| Retrieving release info from GitHub 后出现 403 | 关闭旧安装器  保留游戏  使用下面的准备并校验依赖 |
| 未能准备安装依赖或启动依赖 | 看直链失败时一节  可以用别的设备下载后传到手机 |
| 游戏已经打过补丁  首次启动报 Failed to Download UnityDependencies | 先看已安装框架的补救方法  不要重复 Patch |
| 游戏已正常进入主菜单并加载框架 | 无需更换框架  直接安装联机模组 |
| 提醒检测到大内存页 | 建议取消安装  上游仍有只按 4 KB 对齐的库 |
| 无法打开授权页面 | 在设置中找到岛屿联机框架助手  仅在线校验无需手动导入或安装权限 |
| 已有原版应用备份不匹配 | 保留旧备份  核对原版来源  游戏版本和分包  不要用当前打过补丁的游戏覆盖备份 |
| 操作被阻止  空间不足或设备不兼容 | 按提示核对设备策略  可用空间和游戏版本  不会自动重试 |
| 取消或等待超时 | 先在系统设置中确认游戏是否仍在  系统可能稍后才返回结果 |
| 已完成卸载但没有完成安装 | 先检查系统是否仍在安装  确认游戏缺失时请使用自己的原版安装包重装并恢复存档和 OBB |

### 使用方法

1. 关闭旧的 MelonLoader Installer  保留游戏和原有备份  已有匹配框架的人跳过安装框架
2. 整合助手用户点 **导出框架修复工具**  用文件管理器安装导出的 APK  单独下载修复工具的用户直接安装该 APK
3. 打开 **岛屿联机框架助手**  在 Apps 选卡牌生存  点 **准备并校验依赖**  等待校验成功  测试到这里就可以停下  这一步只准备框架文件  自动下载无需存储权限  校验不需要安装应用权限
4. 只有已确认可以恢复备份并接受重装的玩家才继续  保留自己的原版安装包  在 **Permissions** 中检查 **安装应用权限**  再选择 **Patch 安装框架**  再次确认备份后按系统提示操作  不要同时运行其他安装器
5. 首次给游戏存储授权后完全退出再启动  运行到主菜单后完全退出  回到 **岛屿联机助手** 点 **选择目录并检查**  选内部存储的 MelonLoader 文件夹  检查通过后点 **安装联机模组**
6. 启动游戏  在 Mods 选 IslandCoop  核对助手显示的全部校验值  只有一致且信任时才点 Load once 并在五秒内点 Run trusted DLL

**原版应用备份不能恢复存档**  框架助手在自己的应用专属目录 AppBackups 下保留原版 APK 和分包  卸载助手会删除该目录  请另行保管原版安装包和游戏数据  不同包名的工具之间不会自动迁移备份  缺少匹配备份时请勿反复操作  [安卓应用专属目录说明](https://developer.android.com/training/data-storage/app-specific)

测试版 3 新建备份时会将每个文件与安装中的原版比对  并保存 IslandCoop-Backup.sha256 记录  升级或还原时会再次核对  即使文件名和版本相同也会检查每个分包的内部标识  不要改动或删除校验记录

遇到同一助手旧版本留下的备份或校验记录缺失时  日志会提示没有历史校验记录  仍能核对包名  版本  分包标识和原生库  无法证明文件与当初的原版逐字节一致  请另外保管可信的原版安装包

### 安装回调和权限

[上游安装代码](https://github.com/LemonLoader/MelonLoaderInstaller/blob/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f/App/Utils/APKInstaller.cs) 和 [结果处理代码](https://github.com/LemonLoader/MelonLoaderInstaller/blob/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f/App/Platforms/Android/PackageInstallerService.cs) 依赖系统回调  在旧版程序集中模拟 [安卓安装结果](https://developer.android.com/reference/android/content/pm/PackageInstaller#STATUS_PENDING_USER_ACTION) 时复现了被阻止  存储异常  不兼容和超时后没有结束等待  系统没有提供确认界面时还会出现空引用

测试版 3 会先核验原版备份和待装文件  把所有 APK 写入 [系统安装会话](https://developer.android.com/reference/android/content/pm/PackageInstaller.Session) 并同步完成  然后才请求卸载  卸载和安装分别等待用户确认  各自最多等待五分钟  只接收当前操作的结果  系统报告成功后再核对游戏状态  此时仍可能因取消  系统错误或进程退出而中断

[上游安装器](https://github.com/LemonLoader/MelonLoaderInstaller/blob/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f/App/Utils/PatchRunner.cs#L295-L323) 按路径中的 arm64 字样推测库分包  测试版 3 逐个读取主包和 [已安装分包](https://developer.android.com/reference/android/content/pm/ApplicationInfo#splitPublicSourceDirs) 的 ZIP 目录  根据实际 ARM64 Unity 库所在位置写入启动库  语言等其他分包仍参与签名和安装  多个包包含相同 Unity 库或缺少库时停止

安装结果服务不再向外部应用开放  [应用可见性声明](https://developer.android.com/training/package-visibility/declaring) 只列出卡牌生存  启动查询直接按游戏包名查找  收到成功回调时才检查系统可见列表中的游戏状态  版本和分包发生变化时停止  授权页面不存在时尝试系统列表  两者都失败时提示手动检查 [安装未知应用设置](https://developer.android.com/reference/android/provider/Settings#ACTION_MANAGE_UNKNOWN_APP_SOURCES)

只有手动导入两个依赖文件时才需要开启 **Permissions** 中的 **手动导入文件**  安卓 10 申请读取权限  安卓 11 起系统会要求 [所有文件访问权限](https://developer.android.com/training/data-storage/manage-all-files)  仅在信任安装器时开启  校验成功后可以关闭  游戏启动所需的存储授权由游戏中的框架单独请求

### 直链失败时

公开版已内置框架和安装警告列表  首次从两个固定地址获取 Unity 文件共 24667847 字节  任一文件失败后已经通过校验的另一份可重复使用  首次校验建议留出充足空间  安装阶段还需要另存原应用和临时文件

| 用途 | 保留原文件名 | 字节数 | SHA256 |
| --- | --- | --- | --- |
| 安装游戏库 | [libunity.so.arm64-v8a](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a) | 23337616 | `978553704c68362ad88306f28d42b1eacc33c522daab559dabd92be16a9334fc` |
| 首次启动的 60 个模块 | [2019.4.38.zip](https://raw.githubusercontent.com/LavaGang/Unity-Runtime-Libraries/499ad151080eed6125db0cbfb42440ba75a5a006/2019.4.38.zip) | 1330231 | `b33c40a830cc29c0816176ec509c1ad7ec08241ad7a65b1679984954b079342a` |

下载受限时可在能访问 GitHub 的设备上取得这两个原文件  放到内部存储的 **Download** 顶层  不解压  不更改扩展名  回到框架助手先开启 **手动导入文件** 再点 **准备并校验依赖**  不需要账号或令牌

程序依次检查私有缓存  已获得授权时检查 Download 中的同名文件  最后才尝试上游 HTTPS 直链  启动包也接受文件名 `UnityDependencies_2019.4.38.zip` 并优先使用该名称  同名文件损坏时会停止并保留原文件  请核对两种名称下的文件  不要用网页提示内容代替原文件

### 已安装框架的补救方法

只适用于已经安装旧版 LemonLoader 0.6.5.1 且首次启动日志明确为 **Failed to Download UnityDependencies** 的情况  如果仍在安装器的 Retrieving release info 阶段  请跳过本节

1. 完全退出游戏  下载上表第二份压缩包并核对大小和 SHA256
2. 在内部存储依次打开下面列出的已有目录  缺少该目录时先核对框架和游戏的文件访问权限
3. 请保留原有文件  先备份该目录  若没有同名文件  将压缩包复制到这里并将副本命名为 `UnityDependencies_2019.4.38.zip`
4. 再启动游戏  旧生成器会在需要安装该版本时读取此文件  它会清理 UnityDependencies 子目录并在处理后删除压缩包副本  不要将个人文件放在此目录中

```text
MelonLoader
  com.winterspringgames.survivaljourney
    MelonLoader
      Dependencies
        Il2CppAssemblyGenerator
          UnityDependencies_2019.4.38.zip
```

如果旧生成器已记录相同版本却缺少模块  单纯放入 ZIP 可能被跳过  请保留日志和备份  这个方法也不会改变旧启动库的安卓权限处理  安装新的框架助手本身不会更改已经打过补丁的游戏

### 适用范围和依据

原版安装器在 [查询 GitHub 发布版本](https://github.com/LemonLoader/MelonLoaderInstaller/blob/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f/App/Utils/PatchRunner.cs#L205-L247) 时可能遇到 [接口限流](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)  这一步在重装游戏之前

框架被安装后还有独立的 [启动生成流程](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/Dependencies/Il2CppAssemblyGenerator/Core.cs#L59-L130)  [下载判断](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/Dependencies/Il2CppAssemblyGenerator/Packages/Models/PackageBase.cs#L17-L48)  [原版版本判断](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/Dependencies/Il2CppAssemblyGenerator/Packages/UnityDependencies.cs) 和 [旧解压清理行为](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/Dependencies/Il2CppAssemblyGenerator/FileHandler.cs#L66-L129)

本版使用生成器的本地模式  不请求远程配置或预生成包  不创建原版生成器的网络客户端  只有运行库来源和内容校验通过才继续  每次检查 60 个模块  仅替换缺失和损坏的对应文件  保留其他文件和输入压缩包  仍须在手机上本地生成游戏所需的程序集  可能需要时间和额外空间

[上游权限流程](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/Rust/Bootstrap/src/utils/perm_requester.rs#L57-L139) 使用 [安卓 11 才增加的接口](https://developer.android.com/reference/android/os/Environment#isExternalStorageManager())  本版在安卓 10 仅检查普通存储读写权限  安卓 11 起使用系统文件访问设置  每次启动最多请求一次  拒绝或请求未完成时跳过框架初始化  授权后要完全退出再启动  [应用专属权限页面可能不存在](https://developer.android.com/reference/android/provider/Settings#ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION)  如遇此情况会尝试打开系统授权总列表  两处都打不开时请在系统设置手动检查对应应用的文件访问权限

[上游复制流程](https://github.com/LemonLoader/MelonLoader/blob/0.6.5.1/Rust/Bootstrap/src/utils/apk_asset_manager.rs) 由逐文件暂存和长度检查替代  启动 ZIP 和生成器即使长度相同也与安装包内容核对  新启动库按 16 KB 对齐  上游其他库仍有 4 KB 对齐的部分  [Android 大内存页兼容说明](https://developer.android.com/guide/practices/page-sizes)  检测到大内存页时建议取消安装

校验依赖只检查文件  不证明游戏版本匹配或存档已备份  本工具只接受应用列表中包名为 `com.winterspringgames.survivaljourney` 的游戏  补丁前核对系统版本  Unity 版本和 ARM64 库  公开附件不含原版游戏和 Unity 库  不自动安装游戏  联机助手仅通过系统文件选择器导出和写入模组  框架助手保留可选的文件导入和系统安装权限  游戏的其他网络行为不在本版修复范围

### 构建输入

本目录是安装器 GPLv3 修改源码和测试  使用 [上游安装器源码参考](https://github.com/LemonLoader/MelonLoaderInstaller/tree/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f) 和 [官方发布 APK](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1)  发行 APK 没有声明精确的源码提交  通过哈希绑定官方 APK  保留上游编译过的界面依赖  利用 Mono Cecil 修改应用和补丁引擎的指定方法  引擎不再联网补取文件  不额外开启录音或调试  生成新签名失败时停止  不需要构建全部 MAUI 依赖

对应源码附件内的 IslandCoop-source.zip 含本目录和联机助手的源码  另有上游 App 和 Core 以及启动库和生成器的对应源码  NativeSources.zip 包含 Rust 依赖的声明和相关源码  解压 IslandCoop-source.zip 后在含有 Phone 文件夹的仓库根目录开始

需要 Bash  Python 3.12 起  Git  readelf  curl  unzip  .NET 8 SDK  OpenSSL  JDK  以及 Android SDK Build Tools 的 aapt  zipalign 和 apksigner  设置 DOTNET_ROOT 指向 .NET 8 SDK 根目录  使用自己的签名密钥并妥善保管  不要提交私钥

启动库使用 Rust 1.83.0 及其 aarch64-linux-android 目标  NDK r27c  API 29  和固定的 Cargo.lock  本机以 Termux Clang 连接 NDK 的 ARM64 API 29 库  常规 Linux 构建可使用下方的 NDK 工具链  Android 工具链环境变量应指向本机安装位置  支持通过 CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER 和 LLVM_STRIP 指定等效工具  上游代码有六条可变静态变量引用警告  还需要真机加载验证

```bash
rustup toolchain install 1.83.0
rustup target add --toolchain 1.83.0 aarch64-linux-android
export RUSTUP_TOOLCHAIN=1.83.0
export ANDROID_NDK_HOME=/path/to/android-ndk-r27c
export CSTI_RUNTIME_SOURCE="$(mktemp -d)"
git clone --depth 1 --branch 0.6.5.1 https://github.com/LemonLoader/MelonLoader.git "$CSTI_RUNTIME_SOURCE"
export CSTI_DIRECT=1
export CSTI_FRAMEWORK_DIR="$(mktemp -d)"
export INSTALL_SIGN_DIR="$(mktemp -d)"
src="$PWD/Phone/Offline"
(
  set -eu
  umask 077
  cd "$INSTALL_SIGN_DIR"
  openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out local.pem
  openssl pkcs8 -topk8 -nocrypt -in local.pem -outform DER -out android-key.pk8
  openssl req -new -x509 -key local.pem -out public.pem -days 7300 -sha256 -subj '/CN=Local Android build/'
  cd "$CSTI_FRAMEWORK_DIR"
  bash "$src/prepare.sh"
  bash "$src/Native/build.sh"
  bash "$src/compile.sh"
  bash "$src/sign.sh"
)
```

默认构建保留完整的官方框架包和警告列表  附加经过修改的生成器与安卓启动库  保留原 ZIP 直到解压完成  在私有目录核验并替换两个文件  加入已核验的启动压缩包  避免对整包原地改写  公开构建过程不下载 Unity 文件  上游输入由版本和摘要固定  变更 Rust 源码后应再次执行 Native 构建步骤  输出文件在 CSTI_FRAMEWORK_DIR  变更签名后不能作为现有安装器的同签名更新

要构建一体版助手  先按仓库里的 docs 文件夹中 BUILD.md 构建两个联机 DLL 和安卓工具  保留以上环境变量并在仓库根目录执行

```bash
bash Phone/build.sh --fix
COOP_TEST_HELPER=Phone/out/IslandCoop-Android-403-test3.apk bash Phone/test-art.sh
```

安卓 ART 测试需要有 dalvikvm 的 Android 环境  不启动 Activity  不调用系统安装程序  在安装器构建目录运行 `bash "$src/test-art.sh"` 可另行验证六个 Android 组件的类绑定和十八个公开系统接口  在 ARM64 Android 上运行 `bash "$src/Native/test-art.sh"` 可验证没有游戏 Activity 时 JNI 安全返回

### 安装器测试

安装器测试从签名 APK 读回应用和修改后的 Core 引擎  使用测试替身模拟 Android 资源  系统安装会话  结果回调和 MAUI 提示界面  临时目录模拟 Download  不会修改已安装应用  选择以下一种方式提供测试样本

```bash
cd "$CSTI_FRAMEWORK_DIR"
CSTI_UNITY_SAMPLE=/path/to/libunity.so.arm64-v8a CSTI_LIBRARIES_SAMPLE=/path/to/2019.4.38.zip bash "$src/test.sh"
CSTI_LIVE_UNITY=1 bash "$src/test.sh"
```

第一种只读本机样本  第二种额外发起上游 HTTPS 下载  可选 CSTI_TEST_APK 只读本机游戏压缩包的库目录和版本元数据  可选 CSTI_SECOND_RUNTIME 传入第二个 dotnet 主机路径  测试也会向上游组件模拟 403  429  404  500 和返回网页的 200  运行真实生成器的缓存和修复路径  用临时空白测试包检查文件布局  单包  独立原生库分包和主包带库另有语言包三种布局的改写及签名  测试包只用 zipalign 和 apksigner 校验  这些测试不覆盖真实安装器页面  系统重装  存档恢复或实机联机

可选的完整流程测试只接受临时空白应用  不传游戏样本  使用签名安装器里的框架  上面的两份依赖和模拟系统会话  对比会话内容及生成包的签名  测试临时目录退出时删除

```bash
unset CSTI_TEST_APK
CSTI_TEST_PIPELINE=1 CSTI_UNITY_SAMPLE=/path/to/libunity.so.arm64-v8a CSTI_LIBRARIES_SAMPLE=/path/to/2019.4.38.zip bash "$src/test.sh"
```

测试限制

- 对比测试的上游原版生成器在安卓命令行 Mono 8.0.6 读取 ZIP 时间戳时出现过间歇性崩溃  调用栈经过 TimeZoneInfo  目前无法确定原因  不要据此推断游戏实机启动结果
- 开发时也遇到过在暂存 ZIP 上原地更新时测试进程停住  现在改用原样解压再核对替换文件  需要的临时空间会大于下载包
- 在设备上运行过 ART 组件和接口检查  APK 改写与签名只针对临时生成的空白应用  上述结果不能代替真实游戏内测试

### 发布附件校验

校验发布版时使用独立获取的仓库源码和其中的 docs 签名证书  将同一测试版的十个附件下载到单独目录  在仓库根目录运行

```bash
python3 Phone/Offline/release.py --check /path/to/attachments
```

校验脚本先用项目证书验证签名清单  再检查各文件的摘要和嵌套压缩包  框架安装器使用之前安卓 10 测试版的独立签名  整合助手沿用联机助手的签名

项目维护者可使用原签名和 0.6.0-rc.1 轻量版及对应源码打包  设置 COOP_KEY_DIR 和上面的构建变量后执行  重新签名的个人构建不能生成项目的正式签名清单

```bash
python3 Phone/Offline/release.py --write dist/lemonloader-offline-test3 --legacy dist/IslandCoop-0.6.0-rc.1
```

本地构建可显式使用 CSTI_DIRECT=0 并自行提供符合使用条件的 `downloads/libunity.so.arm64-v8a` 和 `downloads/UnityDependencies_2019.4.38.zip` 以及上游许可  该分支不申请网络权限  不进入公开整合包和发布流程  组件适用各自许可  详见 DIRECT.txt  本工具没有获得游戏或框架作者的官方背书
