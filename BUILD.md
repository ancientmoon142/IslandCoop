# LemonLoader A10 Local (test1)

此版本仅用于排查安装器在安卓 10 的启动问题。请先阅读 NOTES.txt。它是基于上游安装器公开代码的独立兼容构建，使用单独的包名和本地签名。测试包和源码包应一同保留。安装器的原始代码和修改按 GPLv3 提供，第三方依赖保留原有许可。

## 输入和改动

上游参考为 [LemonLoader/MelonLoaderInstaller](https://github.com/LemonLoader/MelonLoaderInstaller/tree/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f)，源码目录 upstream 包含 Android 应用和 Core。官方没有在 APK 中声明可据以验证的精确提交，构建使用 [LemonLoader 0.6.5.1 的官方安装器 APK](https://github.com/LemonLoader/MelonLoader/releases/download/0.6.5.1/com.lavagang.melonloader.installer.apk) 作为已有组件的输入，先核验其 SHA-256。没有从头编译所有 MAUI 依赖。

src/Storage.cs 使用运行系统的 SDK 版本分支，在 27 到 29 上经 AndroidX 检查和请求系统存储权限，在 30 及以上保留原来的系统设置入口。src/Build.cs 用 Mono.Cecil 将这两个重新编译的方法合并到同一版本的安装器程序集，更新权限页提示，检查其他方法和类型标识。src/package.py 写入新应用标识、显示名称、许可和说明，保留原有权限与补丁引擎。新包由独立的本地密钥签名。源文件中不含任何私钥。

## 重建

需要 Bash、Python 3、.NET 8 SDK、OpenSSL、JDK、Android SDK Build Tools 的 aapt、zipalign 和 apksigner。将 Mono.Cecil 0.11.5 的 netstandard2.0 版本作为 Mono.Cecil.dll 放在本目录。可从 [NuGet](https://www.nuget.org/packages/Mono.Cecil/0.11.5) 获取。将上面的原始 APK 保存为 Official.apk。设置 DOTNET_ROOT 为 .NET 8 的安装目录，例如 /usr/share/dotnet。进入解压目录后运行以下命令。

```sh
mkdir -p work
python3 src/unpack.py Official.apk work
bash src/compiler.sh
bash src/sign.sh
```

安装器输入文件的 SHA-256 为 fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78。构建期间只读取本地文件，不安装应用。请在自己的目录保管 .signing，重新生成的签名与本次分发不同。独立构建时可自定义 SIGN_DIR。测试组合使用模拟的 Android 接口。测试没有在目标手机执行，不覆盖 MAUI 页面、网络或游戏实机运行。

## 验证结果

已验证安卓 10 API 29 的 APK 签名和 ZIP 对齐、安装器权限列表、各条目与程序集存储目录。权限测试含 211 条断言，覆盖 API 27、28、29、30、31、33、34 和 35。尚无华为真机的崩溃日志，测试版不能保证修复其他启动异常。

## 第三方代码说明

上游 Core/PatchSteps/GenerateCertificate.cs 含一个公开的备用签名常量。源码参考目录省略了这个文件，原文可在前述上游提交中查阅。重建本测试包只需按上面的步骤使用官方输入 APK，原始 Core 组件按字节保留，本地测试包的签名密钥与其无关。不要将本测试包当作官方更新或用它给重要游戏存档打补丁。
