# Godot MMD — source-only preview

Godot 4.7.1 .NET / Windows x64 的 MMD 插件源码：PMX 导入、VMD 模型与镜头动画、音频同步播放，以及 Bullet 刚体物理集成。

由 B站 UP主 **paper朱** 发起并维护。欢迎到 [paper朱的B站主页](https://space.bilibili.com/475323100) 交流 Godot、MMD 和插件使用心得。

[B站主页](https://space.bilibili.com/475323100) · [GitHub 源码](https://github.com/PUBG11S1/godot-mmd-autouse) · [插件随包说明](addons/godot_mmd/README.md)

自主代码采用 [MIT License](LICENSE)，版权署名为 `Copyright (c) 2026 paper朱`，允许商用及闭源集成，须保留版权与许可声明。第三方依赖和素材遵守各自许可。

如果这个项目帮到了你，欢迎 Star、关注作者，或在作品介绍中自愿注明项目来源；这些都不是使用条件。插件启用后，也可通过 Godot 的「项目 → 工具 → Godot MMD — paper朱的B站主页」主动访问，不会自动弹出网页。

> **当前仓库仅公开源码，不是完整的一键安装发行包。** Windows 原生物理库 `libbulletc.dll` 的具体二进制构建来源和再分发依据尚在核查，因此本仓库不包含该 DLL，也不附带角色模型、动作、音乐或截图。源码可以编译；运行 Bullet 物理、执行完整物理验收和制作安装包前，必须先自行准备授权明确、ABI 兼容的原生库。

## 已实现的功能

- PMX 2.0/2.1 模型：网格、骨架、材质贴图、顶点表情、刚体与关节定义。
- VMD 模型动作与独立镜头动作导入、骨骼采样及 IK。
- 同一播放控制器管理模型、镜头和声音；支持播放、暂停、停止、跳转、倍速和循环。
- Bullet 刚体、碰撞组、6DOF 弹簧关节、动画跟随及混合模式集成。**实际模拟需要另行提供原生 DLL。**
- Windows 拖拽安装器源码，包含备份、依赖配置、编译检查和失败回滚。**本源码仓库缺少原生 DLL 时，安装器会在复制前停止，不能直接拖拽安装。**
- MMD 风格卡通光照；通用示例场景为 `demo/main.tscn`。

## 编译源码

需要 Windows x64、Godot **4.7.1 .NET** 和 .NET 8 或更新的 x64 SDK。标准版 Godot 不支持此 C# 插件。首次恢复可能联网下载 NuGet 依赖。

```powershell
dotnet restore GodotMmd.csproj
dotnet build GodotMmd.csproj --no-restore
dotnet run --project tests/GodotMmd.Core.Tests/GodotMmd.Core.Tests.csproj
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/installer/config.tests.ps1
```

未提供原生 DLL 时，C# 项目跳过该文件的输出复制，允许编译和检查源码；这**不表示 Bullet 物理可以运行**。不要把仅编译成功当成完整功能验收通过。

## 原生物理依赖

托管依赖为 NuGet `RhuBulletSharp` **1.2.5**，关联上游为 [RhubarbVR/BulletSharpPInvoke](https://github.com/RhubarbVR/BulletSharpPInvoke)。`libbulletc` 是 Bullet 的 C 接口，需要兼容的 Windows x64 构建。

请从授权明确的上游源码版本自行构建或取得合法分发的兼容二进制，并核对许可证、组成、架构及 ABI。当前仓库不提供未经验证的下载地址或声称可直接复现的构建版本。详情见 [第三方依赖与历史来源记录](addons/godot_mmd/native/THIRD_PARTY_NOTICES.md)。该记录保留旧本地二进制的信息，**不表示本仓库包含它**。

准备好经过核查的 DLL 后，将其放到：

```text
addons/godot_mmd/native/win-x64/libbulletc.dll
```

随后重新编译。原生依赖齐备后才能运行完整验证和制作可安装包：

```powershell
.\scripts\verify.ps1 -GodotPath "C:\path\to\Godot_v4.7.1-stable_mono_win64_console.exe"
.\scripts\package.ps1
```

`tests/installer/install.tests.ps1`、发布包检查和 Bullet 运行时测试需要原生 DLL；没有该文件时不要把这些测试未运行或预检停止描述成通过。

## 使用

以下流程须先准备好原生依赖：

1. 用 .NET 版 Godot 打开根目录 `project.godot`，编译后确认 Godot MMD 插件启用。
2. 将你有权使用的 PMX 及完整贴图目录、模型 VMD 和音频文件放进工程。
3. 打开 `demo/main.tscn`，把 PMX 场景实例放在 `ModelSlot` 下面，在模型根节点的 `Motion` 属性指定动作。
4. 在 `Audio.Stream` 指定音频；有独立镜头 VMD 时，在 `MmdCamera.Motion` 指定镜头动作。纯镜头 VMD 会自动识别。
5. 按 F6 运行当前场景并点击播放。通用示例自动连接模型、相机和声音。

## 限制与授权边界

- 这是实验性插件，不是原版 MMD 的逐帧复刻，不保证所有模型或动作零穿插。
- SDEF/QDEF 当前走线性权重兼容渲染；不完整支持 PMD、PMM、VPD、MME、软体和非顶点 morph 合成。
- 每个模型使用独立 Bullet 世界，不自动与 Godot/Jolt 场景物体碰撞；复杂模型不推荐切换实验性原生物理路径。
- 模型专用物理调校代码仅对相应模型适用，不是其他模型的通用修复方案。
- `demo/xin_*` 及对应可选测试保留模型专用实现，但其私有素材未提供；`-IncludePrivateDemo` 不适用于刚克隆的源码仓库。
- 原生依赖再分发核查、导出程序部署、广泛模型兼容及依赖漏洞审计仍须另行完成。
- 插件代码的 MIT 许可不授予任何角色、贴图、动作或音乐的使用权。请自行遵守素材来源的授权。

安装器行为和回滚边界见 [Windows 安装器说明](docs/windows-installer.md)。该说明中的完整安装包流程以原生依赖已经准备齐全为前提。

## 测试与贡献

核心解析/动画/时钟/物理策略测试使用自制合成数据，不依赖私有模型或原生 DLL。反馈问题时请提供 Godot/.NET 版本、复现步骤和已脱敏日志；请勿在 Issue 或 PR 上传未经允许再分发的模型、动作、音乐、账号令牌或私人文件。

作者入口的启用、禁用与重新启用回归测试不需要物理 DLL：

```powershell
# 先完成上面的 C# 编译，再替换为本机 Godot .NET 控制台程序路径。
& "C:\path\to\Godot_v4.7.1-stable_mono_win64_console.exe" --headless --editor --path . --script res://tests/smoke/editor_branding.gd
```

该测试只检查主页菜单的注册和清理，不会打开浏览器，也不能替代原生物理或完整安装验收。

本项目仅为独立插件，不代表或获得 Godot、MMD 或相关游戏权利人的官方背书。
