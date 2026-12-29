# IslandCoop 0.5.0-rc.1

Android ARM64 局域网模组候选版，支持房主在内最多四人。每人控制原游戏自己的角色和存档，队伍可以并行分工、交流需求、在同地共享营地物资，并自行启用陪伴效果。地图、事件和战斗独立推进。

**适配目标**为 Card Survival: Tropical Island v1.05ac、Unity 2019.4.38f1、LemonLoader 0.6.5.1 和 Android 10 起的 ARM64 手机。请使用测试存档。尚未完成 Android 10 原游戏启动、四台真机联机、系统目录选择和实际游戏存档写入验收。

**先备份并验证能恢复。** 手机端配置框架可能清空游戏数据，详见[官方安装说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)。游戏和[第三方框架](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1)需另行取得。助手不会替你备份、安装框架或修改游戏包。

  安装助手为 IslandCoop-0.5.0-rc.1-android.apk。若需手动安装，下载同版本的 mod.zip，先看其中的快速开始。

  每次启动核对完整 DLL 摘要并授权。队友加入前对照房主的四组校验码。不要通过公网开放房间。

  从旧版升级前，先完成交接并取回旧库存。本版本协议与旧版不兼容，仓库不自动迁移。

  校验信息见 SHA256SUMS.txt、SHA256SUMS.sig、SIGNING-CERT.crt 和 build-info.json。测试范围见 VALIDATION.md。

  原创代码采用 GPL-3.0-only。对应源码和构建脚本见 IslandCoop-0.5.0-rc.1-source.zip，许可全文见 LICENSE。

This is a pre-release. Every player uses a separate local save. Back up first and use disposable saves. Full Android 10 and four-device gameplay validation is pending.
