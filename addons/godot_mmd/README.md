# godot-mmd-autouse · paper朱

作者与维护者：**paper朱** · [B站主页](https://space.bilibili.com/475323100)

面向 Windows x64 / Godot 4.7.1 .NET 的实验性 MMD 插件，提供 PMX 导入、VMD 模型与镜头动画、音频同步和 Bullet 刚体物理集成。

## 作者与交流

欢迎到 [paper朱的B站主页](https://space.bilibili.com/475323100) 交流 Godot、MMD 和插件使用心得。如果项目帮到了你，欢迎关注或在作品介绍中自愿注明项目来源；关注、Star 和宣传均不是使用条件。

插件启用后，可在 Godot 的「项目 → 工具 → godot-mmd-autouse — paper朱的B站主页」打开主页。只有点击该菜单时才会调用浏览器，不会在启动或安装时自动打开网页，也不收集访问统计。

## 文档与依赖

- [项目源码与完整使用说明](https://github.com/PUBG11S1/godot-mmd-autouse)
- 需要 Windows x64、Godot **4.7.1 .NET 版**及 .NET 8 或更新的 x64 SDK，不是标准版 Godot。
- 项目中还需包含 `src/GodotMmd.Core`、核心项目引用和 `RhuBulletSharp` **1.2.5** 包引用。先恢复依赖并编译，再启用插件；不能仅复制本目录就认为依赖已安装。
- 公开源码预览不包含 `native/win-x64/libbulletc.dll`；运行物理前须自行准备授权明确、ABI 兼容的 Windows x64 原生库。不是完整的一键安装发行包。
- 角色模型、贴图、动作、音乐等素材需自行合法取得，本项目不授予其使用权。

## 许可与署名

项目自主代码采用 [MIT License](LICENSE)，版权署名为 `Copyright (c) 2026 paper朱`。MIT 要求保留相应版权和许可声明，不要求用户关注作者或在作品界面展示宣传内容。第三方依赖保留各自作者和许可，见 [第三方声明](native/THIRD_PARTY_NOTICES.md)。
