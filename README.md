# 《生死之间 II》兼容补丁

**[下载最新版兼容补丁（ZIP）](https://github.com/dubc461/Life_Or_Death_II/releases/latest/download/Lord2_Setup_Suite.zip)**。完整解压后运行 `Lord2Launcher.exe`，需自备原版游戏。

## 构建

在装有 .NET Framework 4.x 的 Windows 上，从仓库根目录运行以下命令，无需游戏 ISO。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build_all.ps1
```

安装包输出至 `Launcher/dist/Lord2_Setup_Suite.zip`。

[第三方声明](THIRD_PARTY_NOTICES.md)
