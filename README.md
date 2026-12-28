# 《生死之间 II》兼容补丁

游戏兼容补丁与图形启动器。

**[下载最新版兼容补丁（ZIP）](https://github.com/dubc461/Life_Or_Death_II/releases/latest/download/Lord2_Setup_Suite.zip)**

## 构建

在 Windows 下使用 .NET Framework 4.x 的 C# 编译器、IL 汇编器和 WPF。在仓库根目录运行以下命令，无需游戏 ISO。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build_all.ps1
```

打包需要 `Assets/tools/` 下的 `ffmpeg.exe` 和 [许可文件](Assets/tools/ffmpeg.LICENSE.txt)，以及 `Assets/bgm/` 下的 `LordII_Track2.wav` 和 `LordII_Track3.wav`。构建时音轨会无损压缩为 FLAC。

- 安装包输出到 `Launcher/dist/Lord2_Setup_Suite.zip`。运行 `.\build_all.ps1 -Clean` 清理构建产物。
- 重建 FFmpeg 时，在 MSYS2 中配置 LLVM-MinGW 和 GNU Make，使用全新解压的源码运行 `sh Assets/build_ffmpeg.sh /path/to/ffmpeg-9.1`。
- 离线光盘工具包括 [资源处理脚本](Assets/prepare_cd_data.mjs)（Node.js）和 [ISO 制作脚本](Assets/build_iso.ps1)（PowerShell）。

第三方项目引用、许可和 FFmpeg 源码分发说明见[第三方声明](THIRD_PARTY_NOTICES.md)。
