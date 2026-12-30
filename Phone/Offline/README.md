# 安卓 403 修复版

适用于卡牌生存 热带岛屿 v1.05ac 的 Android ARM64 版

[已装岛屿联机助手时只下载框架修复工具](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/IslandCoop-Framework-Fix-test1.apk)

[新玩家下载含模组和修复工具的整合助手](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/IslandCoop-Android-403-test1.apk)

**手机端 Patch 和还原应用都会重装游戏并清除应用数据  先备份存档和 OBB 并确认能够恢复**

[上游备份说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

### 使用方法

1. 关闭旧的 MelonLoader Installer  保留游戏和原有备份  已有匹配框架的人跳过安装框架
2. 整合助手用户点 **导出框架修复工具**  用文件管理器安装导出的 APK  单独下载修复工具的用户直接安装该 APK
3. 打开 **岛屿联机框架助手**  在 Apps 选卡牌生存  点 **准备并校验依赖**  等待校验成功  测试到这里就可以停下  这一步只准备框架文件
4. 只有已确认可以恢复备份并接受重装的玩家才继续  选择 **Patch 安装框架**  再次确认备份后按系统提示操作  不要同时运行其他安装器
5. 配置好框架后把游戏运行到主菜单并完全退出  回到 **岛屿联机助手** 点 **选择目录并检查**  选内部存储的 MelonLoader 文件夹  检查通过后点 **安装联机模组**
6. 启动游戏  在 Mods 选 IslandCoop  核对助手显示的全部校验值  只有一致且信任时才点 Load once 并在五秒内点 Run trusted DLL

**原版应用备份不能恢复存档**  安装器使用独立包名和签名  原有应用列表和安装备份可能共用上游目录  不要自行删除

### 直链失败时

框架和安装警告列表已经内置  安装器不再查询 GitHub 发布版本接口  首次需要单独取得约 23 MB 的 ARM64 Unity 依赖  如果本机网络访问不了 GitHub 可在能访问的设备上下载后传到手机

[下载上游 2019 4 38 ARM64 文件](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a)

把原始文件放在内部存储的 **Download** 目录第一层  保留完整文件名 `libunity.so.arm64-v8a`  不要解压或重命名为 ZIP  回到框架助手再点 **准备并校验依赖**

安装器优先核验自己的缓存  再检查 Download 目录中的原始文件  两者都没有时才会联网  错误的同名文件会使检查停止  请核对后再试  不需要 GitHub 账号或令牌

文件长度为 23337616 字节  SHA256 为 `978553704c68362ad88306f28d42b1eacc33c522daab559dabd92be16a9334fc`

### 适用范围

这个独立测试版处理的是原安装器在 Downloading MelonLoader data 时出现的 403 rate limit exceeded  该错误处于框架下载阶段  在重装游戏之前  详情见 [上游代码](https://github.com/LemonLoader/MelonLoaderInstaller/blob/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f/App/Utils/PatchRunner.cs#L205-L247) 和 [GitHub 限流说明](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)

本工具只接受应用列表中包名为 `com.winterspringgames.survivaljourney` 的游戏  进入补丁引擎前检查 Unity 2019.4.38f1 和 ARM64 库  依赖校验成功不代表游戏版本或存档已验证  游戏首次启动可能还需要联网

公开附件不包含原版游戏和 Unity 库  不会自动安装游戏  两种助手的权限不同  联机助手通过系统文件选择器导出和写入模组  框架助手保留上游安装器的文件访问和应用安装权限

### 构建输入

本目录是安装器 GPLv3 修改源码和测试  使用 [上游安装器源码参考](https://github.com/LemonLoader/MelonLoaderInstaller/tree/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f) 和 [官方发布 APK](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1)  发行 APK 没有声明精确的源码提交  通过哈希绑定官方 APK  保留上游编译过的界面依赖和补丁引擎  利用 Mono Cecil 合并重新编译的应用方法  不需要构建全部 MAUI 依赖

对应源码附件内的 IslandCoop-source.zip 含本目录和联机助手的源码  另一份压缩包包含上游 App 和 Core  解压 IslandCoop-source.zip 后在含有 Phone 文件夹的仓库根目录开始

需要 Bash  Python 3  curl  unzip  .NET 8 SDK  OpenSSL  JDK  以及 Android SDK Build Tools 的 aapt  zipalign 和 apksigner  设置 DOTNET_ROOT 指向 .NET 8 SDK 根目录  使用自己的签名密钥并妥善保管  不要提交私钥

```bash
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
  bash "$src/compile.sh"
  bash "$src/sign.sh"
)
```

默认构建只含框架和警告列表  此过程不下载 Unity 文件  所有编译输入都由固定的 SHA256 校验  输出文件在 CSTI_FRAMEWORK_DIR  变更签名后不能作为现有安装器的同签名更新

要构建一体版助手  先按仓库里的 docs 文件夹中 BUILD.md 构建两个联机 DLL 和安卓工具  保留以上环境变量并在仓库根目录执行

```bash
bash Phone/build.sh --fix
COOP_TEST_HELPER=Phone/out/IslandCoop-Android-403-test1.apk bash Phone/test-art.sh
```

安卓 ART 测试需要有 dalvikvm 的 Android 环境  不启动 Activity  不调用系统安装程序  在安装器构建目录运行 `bash "$src/test-art.sh"` 可另行验证六个 Android 组件的类绑定

### 安装器测试

安装器测试使用签名 APK 中的真实应用程序集和原版 Core 解压逻辑  替换 Android 资源和 MAUI 提示接口  临时目录模拟 Download  不会修改已安装应用  选择以下一种方式提供测试样本

```bash
cd "$CSTI_FRAMEWORK_DIR"
CSTI_UNITY_SAMPLE=/path/to/libunity.so.arm64-v8a bash "$src/test.sh"
CSTI_LIVE_UNITY=1 bash "$src/test.sh"
```

第一种只读本机样本  第二种额外发起上游 HTTPS 下载  可选 CSTI_TEST_APK 只读本机游戏压缩包的库目录和版本元数据  可选 CSTI_SECOND_RUNTIME 传入第二个 dotnet 主机路径  这些测试不覆盖真实安装器页面  系统重装  存档恢复或实机联机

### 发布附件校验

校验发布版时使用独立获取的仓库源码和其中的 docs 签名证书  将同一测试版的十个附件下载到单独目录  在仓库根目录运行

```bash
python3 Phone/Offline/release.py --check /path/to/attachments
```

校验脚本先用项目证书验证签名清单  再检查各文件的摘要和嵌套压缩包  框架安装器使用之前安卓 10 测试版的独立签名  整合助手沿用联机助手的签名

项目维护者可使用原签名和 0.6.0-rc.1 轻量版及对应源码打包  设置 COOP_KEY_DIR 和上面的构建变量后执行  重新签名的个人构建不能生成项目的正式签名清单

```bash
python3 Phone/Offline/release.py --write dist/lemonloader-offline-test1 --legacy dist/IslandCoop-0.6.0-rc.1
```

本地构建可显式使用 CSTI_DIRECT=0 并自行提供符合使用条件的 Unity 文件和上游许可  该分支不申请网络权限  不进入公开整合包和发布流程  组件适用各自许可  详见 DIRECT.txt  本工具没有获得游戏或框架作者的官方背书
