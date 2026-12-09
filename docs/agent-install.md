# 用 AI Agent 安装 godot-mmd-autouse

适用：有本机终端和工程文件权限的编码 Agent。普通聊天 AI 可以解释步骤，但不能替你执行安装。

## 复制这段提示词

把下面的内容整体发给 Agent，并替换两个路径。只有 GitHub 源码时，第二项写「只有源码」。

```text
帮我把 godot-mmd-autouse 安装到一个现有的 Windows Godot .NET 工程。
目标工程文件夹或 project.godot：<填写绝对路径>
已解压的可信插件目录：<填写绝对路径，或写「只有源码」>

先做只读预检，按这份指引操作：
https://github.com/PUBG11S1/godot-mmd-autouse/blob/main/docs/agent-install.md

确认目标可信且编辑器已关闭，工程和插件源目录不重叠，目标已有一个
Godot.NET.Sdk/4.7.1 的 .csproj，并具备 Windows x64、Godot 4.7.1 .NET 版和 .NET 8+ x64 SDK。
确认插件目录有 scripts/install-mmd.ps1 及来源明确、兼容的 libbulletc.dll。
如果只有源码、缺依赖、环境不符，或路径不明确，先停下来告诉我缺什么，
不要自动下载 DLL、安装系统软件、升级 SDK、转换工程或手改配置绕过检查。

预检通过后，直接调用插件自带的 PowerShell 安装脚本，不要模拟鼠标拖拽。
只安装到我指定的工程，保留主场景、其他插件和现有设置。
最后报告结果、目标路径、备份或日志位置，以及是否真的做过编辑器与物理验证。
没有退出码 0 和 MMD_INSTALL_OK 就不要说安装成功。失败时先诊断，不连续重试。
```

## Agent 安装步骤

1. **先确认输入。** 工程根目录要有 `project.godot` 和恰好一个 `Godot.NET.Sdk/4.7.1` 的 `.csproj`；它必须使用单一、无条件的 `net8.0` 或更新目标框架。用 `dotnet --list-sdks` 确认已安装 x64 SDK（仅运行时不够），检查用户有 **.NET 版** Godot 4.7.1。确认用户已关闭目标工程的编辑器。只处理用户授权的可信工程：恢复依赖和编译会运行工程自带的 MSBuild 任务。安装前建议有提交记录或独立备份。
2. **区分来源。** 安装目录必须完整解压到目标工程之外，包含 `scripts/install-mmd.ps1`、`scripts/installer/`、`addons/godot_mmd/` 和 `src/GodotMmd.Core/`。同时检查 `addons/godot_mmd/native/win-x64/libbulletc.dll`：文件存在不代表来源或 ABI 已确认。不能确认就停，向用户说明缺项。GitHub **Code → Download ZIP** 只是源码，不含这个 DLL；仅需检查源码时，可以在源码工程中按 [README](../README.md#编译源码) 编译，不必改目标工程。确有授权、兼容的库时，按 [原生物理依赖](../README.md#原生物理依赖) 准备后再安装。
3. **运行已有入口。** 使用 Windows PowerShell，把示例中的两个路径替换成已核对的绝对路径。下面的进程级执行选项不修改系统或用户策略；只用于经用户确认可信的脚本。如果机器策略不允许执行，报告限制，不绕过它。

   ```powershell
   $installer = 'C:\MmdPlugin\scripts\install-mmd.ps1'
   $target = 'D:\MyGame\project.godot'
   & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $installer $target
   $installExit = $LASTEXITCODE
   ```

4. **核对结果。** 退出码为 `0` 且日志出现 `MMD_INSTALL_OK` 后，再只读检查目标有 `addons/godot_mmd/plugin.cfg`，且 `project.godot` 的 `[editor_plugins]` 启用列表包含 `res://addons/godot_mmd/plugin.cfg`。报告实际备份路径（在目标的 `.godot_mmd_install/` 下），并提醒用户重新打开 .NET 版 Godot。没打开编辑器、导入素材或运行 Bullet，就把这些项目标为「未验证」。
5. **失败就停。** 按 [安装器说明](windows-installer.md#失败备份与恢复) 检查报错、备份和 `install.log`。预检失败未必有日志。若出现 `MMD_INSTALL_ROLLBACK_INCOMPLETE`，保留备份和日志，要求人工核对后再处理；不要清空工程、覆盖配置或自动重试。

## 安装后第一次试播

用你有权使用的 PMX（保留贴图目录）、模型 VMD、可选镜头 VMD 和音频试播。可以在插件源码自带的 `demo/main.tscn` 里按 [试播步骤](../README.md#使用) 操作。安装器**不会**把示例场景或素材复制进你的目标工程，也不会替换主场景。
