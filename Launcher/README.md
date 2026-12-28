# 安装与兼容启动器

完整解压 [Lord2_Setup_Suite.zip](dist/Lord2_Setup_Suite.zip)。保留 `patch`、`bgm`、`tools` 及许可文件。图形界面使用方法见[安装与恢复指南](../../LOD2_COMPAT.md)。

## 安装与维护

打开 `Lord2Launcher.exe`，选择游戏 ISO 和安装目录，按需调整转码、快捷方式、安装补丁和备份选项，然后点击“安装游戏”。安装完成后，启动器自动从游戏目录重新打开。

已有安装可直接选择游戏目录。展开“游戏安装与兼容补丁”可更新或移除补丁，也可以选择快照还原。移除补丁会保留启动器、光盘资源、快捷方式和存档。

## 启动

在游戏目录打开启动器，调整分辨率、速度和操作设置，再点击“启动游戏”。选择关卡后点击“进入战役”可直接进入指定关卡。“先看任务简报”控制是否先显示简报。要继续游戏，可选择存档或浏览本地文件，再载入存档。

## 实现

- [MainWindow.xaml](src/MainWindow.xaml) 和 [MainWindow.cs](src/MainWindow.cs) 管理选项联动、进度、启动和窗口交接。
- [App.cs](src/App.cs) 复用同一套安装、补丁与配置写入逻辑。[GameLaunch.cs](src/GameLaunch.cs) 处理战役直达、读档和游戏进程，[SupportedGame.cs](src/SupportedGame.cs) 定义安装和补丁文件清单。
- [build_dist.ps1](build_dist.ps1) 构建图形启动器 `Lord2Launcher.exe`，并在 `Launcher\dist` 生成套件目录和 ZIP。
- [DiscImage.cs](src/DiscImage.cs) 只读打开 ISO。[IsoAndIs3.cs](src/IsoAndIs3.cs) 和 [Is5Archive.cs](src/Is5Archive.cs) 读取两种安装数据。
- [PatchBackup.cs](src/PatchBackup.cs) 只读取当前格式快照。[FileBatch.cs](src/FileBatch.cs) 在目标卷暂存变更，提交异常时回滚。
- [PatchIni.Editor.cs](src/PatchIni.Editor.cs) 负责保存配置，和运行时共用 [PatchIni.cs](../Shared/PatchIni.cs) 的解析规则。
- [构建说明](../README.md)包含随包 FFmpeg、背景音乐和发布校验的要求。
