# 生死之间 II（`Lord2.exe`）外置兼容补丁设计规范（`PATCH_SPEC.md`）

本文记录[补丁源码](src/)使用的地址、文件布局和[配置选项](../Assets/lord2patch.ini)。安装、部署和启动均不按主程序摘要识别版本。下列地址仅适用于对应布局，其他版本可能崩溃。

## 1. 主程序与 PE32 映射

光盘版 `Lord2.exe` 为 PE32 x86，映像基址 `0x00400000`，入口 `0x00442f30`，映像大小 `0x6c000`。表中地址区间不包含右端点。

| 节 | VA 范围 | 文件偏移 / 原始大小 |
| --- | --- | --- |
| `.text` | `[0x00401000, 0x0044d665)` | `0x00400 / 0x4c800` |
| `.rdata` | `[0x0044e000, 0x004501b0)` | `0x4cc00 / 0x02200` |
| `.data` | `[0x00451000, 0x0045f610)` | `0x4ee00 / 0x09a00` |
| `.idata` | `[0x00460000, 0x00460df2)` | `0x58800 / 0x00e00` |
| `.rsrc` | `[0x00461000, 0x0046b80c)` | `0x59600 / 0x0aa00` |

`raw = VA - 0x400c00` 只适用于本布局中的 `.text`。其余节按各自的 RVA 与文件偏移换算。`.data` 的 `[0x0045aa00, 0x0045f610)` 为加载时补零区，没有对应的磁盘内容。

### 1.1 关键多媒体/系统导入与 IAT 槽位

| DLL | 导入数量 | 关键函数及 IAT 槽位 |
| --- | --- | --- |
| `DDRAW.dll` | 1 | `DirectDrawCreate` (`0x00460328`) |
| `DSOUND.dll` | 1 | `DirectSoundCreate` (`0x0046033c`) |
| `DPLAYX.dll` | 2 | `Ordinal_2` (`0x00460330`), `Ordinal_1` (`0x00460334`) |
| `WINMM.dll` | 3 | `mciSendCommandA` (`0x00460510`), `timeKillEvent` (`0x00460514`), `timeSetEvent` (`0x00460518`) |
| `AVIFIL32.dll` | 8 | `AVIFileInit`, `AVIFileExit`, `AVIStreamOpenFromFileA`, `AVIStreamRelease`, `AVIStreamReadFormat`, `AVIStreamRead`, `AVIStreamLength`, `AVIStreamInfoA` |
| `MSVFW32.dll` | 3 | `ICLocate`, `ICSendMessage`, `ICDecompress` |
| `GDI32.dll` | 13 | `CreateFontA` (`0x00460374`), `TextOutA` (`0x00460364`), `GetTextExtentPointA` (`0x0046036c`), `DeleteObject`, `SelectObject`, `GetStockObject`, `SetTextColor`, `SetBkColor`, `SetStretchBltMode`, `GetPixel`, `SetPixel`, `GetDeviceCaps`, `RealizePalette` |
| `USER32.dll` | 33 | `CreateWindowExA` (`0x004604ec`), `SetWindowLongA` (`0x004604e4`), `GetCursorPos` (`0x004604ac`), `PeekMessageA` (`0x00460500`), `TranslateMessage` (`0x00460504`), `DispatchMessageA` (`0x004604fc`), `MessageBoxA` (`0x004604d0`), `DialogBoxParamA` (`0x004604d8`) |
| `KERNEL32.dll` | 62 | `Sleep` (`0x00460384`), `GetDriveTypeA` (`0x00460414`) |
| `ole32.dll` | 2 | `CoUninitialize` (`0x00460520`), `CoInitialize` (`0x00460524`) |

### 1.2 加载方式

- `Lord2Launcher.exe` 负责安装、补丁管理和游戏启动。游戏在自身进程内使用同目录 `ddraw.dll` 和 `DdrawProxyImpl.dll`。补丁不改写磁盘上的 `Lord2.exe`，其配置、日志、存档和派生媒体文件独立保存。详见第 7 节。


---

## 2. DirectDraw 代理（`ddraw.dll`）与 COM 方法

[反编译归档](../../Lord2_Decompiled_Docs/decompiled/) 和盘内指令显示，图形路径使用早期 DirectDraw 表面、GDI 和软件绘制。下表列出这些路径已识别的方法与代表性调用点。[DdrawProxy.cs](src/DdrawProxy.cs) 实际分配 32 个 DirectDraw 槽和 36 个 Surface 槽，分别显式绑定 6 个和 14 个方法，均含 `QueryInterface`、`AddRef`。未绑定的槽指向 `StubUnsupported`，不代表支持完整 DirectDraw 接口。

### 2.1 `IDirectDraw` 方法清单（除 `IUnknown::QueryInterface`/`AddRef` 外共 4 个）

| VTable 偏移 | 方法 | 代表性调用点 | 参数 / 标志与实测证据 |
| --- | --- | --- | --- |
| `+0x08` | `Release` | `Engine_Shutdown` (`0x004405e0`) | 退出释放 `g_Engine+0x30a8` |
| `+0x18` | `CreateSurface` | `Engine_SetDisplayMode` (`0x00440760`) ×2、`AviDisplay_CreateSurface` (`0x0043e110`)、`AviDDrawSurf_Create` (`0x0043e330`)、`AviPlayer_Open` (`0x0043e6f0`) | 详见 §2.3 |
| `+0x50` | `SetCooperativeLevel` | `Engine_SetDisplayMode` (`0x00440760` @ `0x004407e1`) | `(hWnd, 0x11)` = `DDSCL_FULLSCREEN \| DDSCL_EXCLUSIVE` |
| `+0x54` | `SetDisplayMode` | `Engine_SetDisplayMode` (`0x00440760` @ `0x0044081d`/`0x00440831`/`0x0044085d`/`0x00440889`) | 四处调用按地址顺序分别是默认 `640×480`、模式 2 `1024×768`、模式 1 `800×600`、模式 0 `640×480`，均为 16 位 |

### 2.2 `IDirectDrawSurface` 方法清单（除 `IUnknown::QI`/`AddRef` 外共 11 个）

| VTable 偏移 | 方法 | 代表性调用点 | 参数 / 标志与错误处理 |
| --- | --- | --- | --- |
| `+0x08` | `Release` | `Engine_Shutdown` ×2、`Engine_SetDisplayMode` ×2、`AviDDrawSurf_Dtor` (`0x0043e300`) | 释放主/辅/离屏表面 |
| `+0x14` | `Blt` | `AviDisplay_FillColor` (`0x0043e240`)、`AviDDrawSurf_FillColor` (`0x0043e530`)、`AviPlayer_RenderToSurface` (`0x0043f050`) | ① 颜色填充：`dwFlags=0x01000400` (`DDBLT_WAIT \| DDBLT_COLORFILL`)，`DDBLTFX.dwSize=100`, `dwFillColor` 位于 `+0x50`；② AVI 拉伸：`dwFlags=0x01000000` (`DDBLT_WAIT`), `lpDDBltFx=NULL`；检查 `DDERR_SURFACELOST` (`0x887601c2` / `-0x7789fe3e`) |
| `+0x1c` | `BltFast` | `AviDisplay_PresentToPrimary` (`0x0043e1e0`)、`AviDDrawSurf_BltFastTo` (`0x0043e410`) | ① 主屏呈像：`flags=0x10` (`DDBLTFAST_WAIT`)，源 `(0,0,639,479)`；② 扫描线蒙版叠加：`flags=0x11` (`DDBLTFAST_SRCCOLORKEY \| DDBLTFAST_WAIT`)；检查 `0x887601c2` |
| `+0x44` | `GetDC` | `GdiFont_Measure` (`0x0043d200`)、`GdiFont_DrawText` (`0x0043d290`)、`Engine_SetDisplayMode` (`0x00440760`)、`DDraw_ProbeColorFormat` (`0x0043dfa0`) | 获取表面 GDI `HDC`，用于 `SetPixel`/`GetPixel`/`FillRect`/`TextOutA`/`GetTextExtentPointA` |
| `+0x58` | `GetSurfaceDesc` | `AviPlayer_Open` (`0x0043e6f0` @ `0x0043e853`) | 代理槽 22 写入 108 B 的 `DDSURFACEDESC`，在 `+0x48` 填写 32 B 的 `DDPIXELFORMAT`，RGB565 掩码为 `0xf800 / 0x07e0 / 0x001f`。另有槽 21 (`+0x54`) 绑定 `GetPixelFormat`。 |
| `+0x60` | `IsLost` | `DDraw_RestoreIfLost` (`0x0043e280`) | 代理将软件表面报告为未丢失 |
| `+0x64` | `Lock` | 软件绘制、`GdiFont_DrawText`、`Engine_SetDisplayMode`、`DDraw_ProbeColorFormat`、`AviDDrawSurf_Lock` | 传入 108 B 的 `DDSURFACEDESC`。如 `0x0043d3c6` 调用后在 `0x0043d3c9` 比较 `0x8876021c`，与 `BltFast` 后比较的 `0x887601c2` 不同。 |
| `+0x68` | `ReleaseDC` | 与 `GetDC` 一一配对 | 释放 `HDC`（若为 DIBSection 内存 DC 则仅 `GdiFlush()` 并解锁/置空） |
| `+0x6c` | `Restore` | `DDraw_RestoreIfLost`、`AviDDrawSurf_Restore` | 返回 `DD_OK (0)` |
| `+0x74` | `SetColorKey` | `DDrawSurface_SetColorKey` (`0x0043e090`) | `dwFlags=8` (`DDCKEY_SRCBLT`)，保存 `dwColorSpaceLowValue`/`HighValue` 供 `BltFast(DDBLTFAST_SRCCOLORKEY)` 跳过色键像素 |
| `+0x80` | `Unlock` | 与 `Lock` 一一配对 | 主表面最终解锁后可请求呈现，实际输出使用 `StretchDIBits` |

> `Lord2.exe` 对 `DDRAW.dll` 的静态导入只有 `DirectDrawCreate`。当前实现由 IL 导出层和 C# 代理组成。表中 4 个 DirectDraw 方法和 11 个 Surface 方法均有对应实现，额外绑定的 `GetPixelFormat` 与 `GetSurfaceDesc` 使用不同的结构长度。

### 2.3 四类 `CreateSurface` 描述与代理实现方案

| 表面角色 | 调用点 | `DDSURFACEDESC` 字段 | 代理实现 |
| --- | --- | --- | --- |
| **主表面 `g_pDDPrimary`** (`engine+0x30ac`) | `0x0044091d` | `dwSize=0x6c`, `dwFlags=1` (`DDSD_CAPS`), `ddsCaps=0x200` (`DDSCAPS_PRIMARYSURFACE`) | 分配当前虚拟分辨率 (`640×480`/`800×600`/`1024×768`) 16bpp **top-down RGB565 DIBSection**（`biHeight = -h`, `BI_BITFIELDS`, `R=0xf800, G=0x07e0, B=0x001f`, `lPitch = w * 2`） |
| **GDI 暂存表面 `g_pDDBack`** (`engine+0x30b0`) | `0x00440986` | `dwSize=0x6c`, `dwFlags=7`, `dwWidth=640`, `dwHeight=40`, `ddsCaps=0x800` (`DDSCAPS_SYSTEMMEMORY`) | 同样分配 `640×40` top-down RGB565 DIBSection；`GetDC` 直接返回绑定该 DIB 的内存 `HDC`，`SetPixel` 探测可直接从像素读回 `0xf800`/`0x07e0`/`0x001f`（注意原版 `0x00440a20` 计算移位得 `R=11, G=6, B=0`，与 RGB565 兼容） |
| **AVI 合成/蒙版离屏面** | `0x0043e1c1`, `0x0043e37c` | `dwSize=0x6c`, `dwFlags=7`, `dwWidth/dwHeight`, `ddsCaps=0x40` (`DDSCAPS_OFFSCREENPLAIN`) | 分配 `(w,h)` RGB565 DIBSection，支持 `Blt` 色填、`BltFast` 拷贝与 `DDBLTFAST_SRCCOLORKEY` |
| **AVI 视频解码面** | `0x0043e835` | `dwSize=0x6c`, `dwFlags=7`, `dwWidth=bih.biWidth`, `dwHeight=bih.biHeight`, `ddsCaps=0x1800` (`SYSTEMMEMORY\|TEXTURE`) | 忽略 `0x1000` 纹理标志，按普通系统内存 RGB565 DIBSection 创建；`GetSurfaceDesc` (`+0x58`) 在 `+0x48` 返回 RGB565 `DDPIXELFORMAT` |

### 2.4 窗口、鼠标与呈现行为

1. **尺寸与坐标**。窗口过程收到 `WM_SIZE` 时，代理先更新实际视口，再向原窗口过程传入虚拟游戏宽高，避免把物理客户区尺寸写回游戏缓冲。`WM_MOVE` 后将游戏坐标原点归零。
2. **鼠标映射**。`GetCursorPos` 对应 `USER32.dll` 的 `0x004604ac` 槽。代理先转换到客户区，再按视口比例映射。窗口失焦时返回游戏中心。窗口模式下还为边框、标题栏保留滚屏区域。
3. **显示模式**。默认 `windowed=0`、`keep_aspect=1`，使用等比无边框显示。`windowed=1` 时使用有标题栏的窗口。`resolution` 控制战斗视野，`scale` 控制窗口缩放。
4. **呈现与节流**。主表面操作结束后请求呈现。默认 `async_present=1` 在后台线程读取快照，再调用 `StretchDIBits`。`present_coalesce_ms` 默认 2，读取范围为 0 到 8。`fps_cap` 默认 60，设为 0 关闭上限。`s_sync` 保护共享状态，表面仍被锁定时延后取得快照。
5. **像素行距**。代理创建由上向下的 RGB565 DIBSection，按 `(w * 2 + 3) & ~3` 计算行距。偶数宽时与 `w * 2` 相等。调用方应使用返回的 `lPitch`。

---

## 3. AVI 过场、光盘路径 (`g_CdRootPath`) 与音频/MCI 审计

### 3.1 AVI 调用链与 `ICLocate` 核验

- 调用链：`AviState_Ctor` (`0x00401ee0`) → `MyGame_CheckGameCD` (`0x00401120`) → `Engine_SetStateCallback(AviState_WndProcThunk)` → `Engine_StartMovie(g_CdRootPath + aviName, 1)` (`0x00440b90`) → `Movie_Ctor` (`0x0043f0a0`) → `AviPlayer_Open` (`0x0043e6f0`)。
- 盘内七个 AVI 的 `vids` 流处理器均为 `IV50`（`END.AVI` 写为小写 `iv50`）。`AviPlayer_Open` 从 `this+0xec` 读取处理器，从 `this+0x188` 与 `this+0x18c` 取输入和输出格式，经 `0x0043e962` 调用 `ICLocate` 的导入跳板。`fccType=0x63646976`（`vidc`），`wFlags=2`。这只识别了容器所请求的解码器，不能据此确定主机可以播放。
- `ICLocate` 返回值保存在 `this+0x17c`，后续判空时可使 `AviPlayer_Open` 返回 0。原始 `Movie_Ctor` 在 `0x0043f170` 测试结果，失败路径于 `0x0043f17e` 调用 `Error_LogAndExit`。`AviPlayer_StartTimer` 还有独立的失败路径。

#### 当前配置与回退范围

| 条件 | 当前 [PatchEngine.cs](src/PatchEngine.cs) 行为 |
| --- | --- |
| `skip_avi=0`、`skip_avi_on_error=1`，未直达任务或存档 | 模板默认值。尝试播放，`AviPlayer_Open` 失败时由 `skip_avi_on_error` 在 `0x0043f170` 处理，标记影片无效并发送 `WM_COMMAND(0x0d)`。此处无法捕获任意解码器或定时器故障。 |
| `skip_avi=1`，或直达任务、存档生效 | `skip_avi_call` 在 `0x00401f24` 处理。保留路径初始化与状态回调，发送同一结束消息后回到 `0x00401f9a`。直达模式依赖 `peek_msg_fix=1`。 |
| `skip_avi_on_error=1` 或 `skip_avi=1` | `avi_rel_null_guard` 在 `0x0043e632` 处理关闭空视频流的情况。 |
| 两项均为 0，且无直达模式 | 保留原始视频打开和失败处理。其他兼容选项仍由各自开关决定。 |

### 3.2 光盘数据目录 `g_CdRootPath`

盘内样本的 `.text` 中有 **7 条指令直接引用 `0x0045a939`**，分布在 6 个函数。初始化还通过对象字段 `+0x69` 间接访问，这种访问不计入直接引用数。

| 函数 | 引用指令 VA | 读取内容 |
| --- | --- | --- |
| `AviState_Ctor` | `0x00401f38` | 过场视频路径 |
| `Mission_PeekAvailableUnits` | `0x0040876b` | 任务文件 |
| `MainGame_ExecConsoleCmd` | `0x0040ecdc`、`0x0040f2c3` | 地面资源、任务文件 |
| `Mission_LoadByIndex` | `0x00415a59` | 按编号读取任务文件 |
| `Map_LoadGroundBMP` | `0x004162f8` | `GROUND.RES` |
| `AI_ReloadAllBlueMaps` | `0x0041a7fa` | 重新加载任务文件里的 AI 蓝图 |

任务文件用 `0x004548c8` 处的 `%s%d.MSN` 格式串，编号为 `0..17`。安装或检查 `cd_data\` 时应同时覆盖 18 个任务、`GROUND.RES` 和 7 个 AVI。只查到一段片头无法证明任务可用。

`GameResources.ResolveCdDir` 优先使用明确填写的 `[paths] cd_dir`，此分支只做路径处理。留空时依次探测游戏目录下的 `cd_data\`、游戏目录、`cd\`，再检查就绪的光驱。任一位置存在 `GROUND.RES` 或 `Name.avi` 即返回，全部未命中则返回 `cd_data\`。此方法只选择目录，安装和启动流程各自处理所需文件。

`fix_cd_path` 只把选定目录的前缀复制到游戏对象的 `+0x69`，不再扫描光驱。光盘文件在游戏根目录时使用空前缀。子目录优先使用相对路径，外部目录使用完整路径。`GameResources.NativeCdPrefix` 核对系统 ANSI 编码往返和 260 字节路径容量，必要时尝试 Windows 短路径。检查与启动共用这个转换。

原版 `ResFile_Open` 发现路径中有句点就不再追加 `.RES`。目录前缀含句点时，`cd_ground_map`（`0x00416324`）和 `cd_ground_console`（`0x0040ed0c`）分别让地图加载与控制台重载明确使用 `Ground.RES`。每处校验 5 字节，其他资源名保持原样。

### 3.3 DirectSound、背景音乐与多媒体定时器

| 组件 | 盘内指令依据 | 兼容性边界 |
| --- | --- | --- |
| `DirectSoundCreate` | `Engine_InitDirectSound` 在 `0x0044059f` 调用创建函数，`0x004405c0` 调用 `SetCooperativeLevel`，传入 `DSSCL_NORMAL=1` | 音频设备创建成功后，单个缓冲仍可能不可用。`fix_dsound_null` 对应 `Wave_IsFinished` 内 `0x0043df7a`。 |
| `mciSendCommandA` | `MciMusic_Open` 使用 `MCI_OPEN`、`MCI_SET`，设备类型为 `0x204`，时间格式为 `0x0a`。`MciMusic_Play` 在 `0x0043f354` 写入起始轨号 2，在 `0x0043f369` 发出 `MCI_PLAY` | 原始路径面向 CD 音轨。`fix_bgm` 支持本地音频文件，详见第 8.2 节。 |
| `timeSetEvent`、`timeKillEvent` | 启动 `0x0043ecb8`，停止 `0x0043ed41`，回调中 `0x0043ed85` 取消、`0x0043edc8` 重设 | `fix_avi_timer_race` 处理定时器和视频流的关闭顺序。需用实际播放、跳过和退出测试确认时序。 |

---

## 4. 中文编码与字体

### 4.1 盘内的文本 API 调用

| API | IAT 槽位 | `.text` 调用指令 VA | 当前处理 |
| --- | --- | --- | --- |
| `CreateFontA` | `0x00460374` | `0x0043d130` | `0x0043d112` 是传入 `DEFAULT_CHARSET=1` 的 `push` 指令。 |
| `TextOutA` | `0x00460364` | `0x0043d371` | CP936 解码后使用 `TextOutW`。 |
| `GetTextExtentPointA` | `0x0046036c` | `0x0043d242` | 用 `GetTextExtentPoint32W` 测量转换后的文本。 |
| `MessageBoxA` | `0x004604d0` | `0x00441356`、`0x004413cb`、`0x0044197d` | 转换标题和正文后使用 `MessageBoxW`。 |
| `DialogBoxParamA` | `0x004604d8` | `0x004412a8` | 保留原有对话框路径。 |

### 4.2 `cp936_hooks` 的适用范围

- `[compat] cp936_hooks=1` 是默认值。前四个 API 对应六条 `.text` 调用指令，均已和盘内原始字节比对。此选项仅处理这六个调用点，不会统一改写整个 IAT。`WinMain` 中较早的调用若发生在代理初始化之前，也不会受益。
- 字体处理在 `DEFAULT_CHARSET` 时改用 `GB2312_CHARSET=134`，实际仍通过 `CreateFontA` 创建。未找到“楷体_GB2312”且配置非空时使用 `font_fallback`，模板为 `KaiTi`。字体缺失、源文本本身为空格、位图内嵌文字均需分别处理。
- 激活后，`MultiByteToWideChar` 按代码页 936 转换绘制、测量及消息框文本。需要在目标系统确认中英文混排、行宽和回退字体的字形覆盖。

---

## 5. 代表性兼容选项和原始签名

各行列出的是**起始地址和核验长度**。实际读取的完整原始字节由 `PatchSig.Expected` 定义。运行阶段按所选配置核验目标字节。校验范围与实际修改范围可能不同。`single_instance` 使用互斥体，无对应游戏代码签名。

### 5.1 窗口、输入和媒体

| 选项或签名 | VA | 文件偏移 | 长度 | 复核结果 |
| --- | --- | --- | ---: | --- |
| `single_instance=1` | — | — | — | `DdrawProxy` 在游戏进程内持有 `Local\Lord2Patch_SingleInstance`。若互斥体已存在，记录后退出新实例。 |
| `peek_msg_fix=1` | `0x00441b21` | `0x40f21` | 27 | 最后一字节在 `0x00441b3b`。仅派发实际消息，空闲时按 QPC 与 `idle_tick_ms` 驱动游戏。方向键、快存快读和直达任务依赖此路径。 |
| `no_alttab_kill=1` | `0x004415d9` | `0x409d9` | 6 | 对应 `WM_SYSKEYUP` 与 Tab 的退出分支。原程序在 `0x004415df` 传入 4,000 ms。 |
| `fix_1024x768=1` | `0x0040cd73` | `0x0c173` | 8 | 两次读取同一栈槽，补丁明确给出战场宽高。自定义战斗分辨率也会使用此处。 |
| `skip_avi_call` | `0x00401f24` | `0x01324` | 10 | `skip_avi` 默认 0。该签名核验 10 B，实际处理首条 5 B 调用。 |
| `skip_avi_on_error=1` | `0x0043f170` | `0x3e570` | 9 | 影片打开失败时进入第 3.1 节所述回退。 |
| `avi_rel_null_guard` | `0x0043e632` | `0x3da32` | 6 | 关闭视频流前检查空对象。 |

### 5.2 游戏逻辑与渲染

| 签名 | VA | 文件偏移 | 长度 | 设计目的及核验点 |
| --- | --- | --- | ---: | --- |
| `fix_minimap_swap` | `0x004165a0` | `0x159a0` | 51 | 分别按源、目标宽高计算 X、Y。第二处乘法起于 `0x004165c8`。自定义分辨率也会启用。 |
| `fix_ai_yclamp` | `0x00414c52` | `0x14052` | 8 | 用高度限制 AI 集结点的 Y 坐标。 |
| `fix_luckybird_cy` | `0x004203f4` | `0x1f7f4` | 4 | 比对并写回完整的 4 B 位移，其中仅一个字节改变。改用 ID 11 自身高度计算中心。 |
| `fix_mining_tail` | `0x0042f3f6` | `0x2e7f6` | 12 | 卸载时保留末批余量。需要按不同货量测试结算。 |
| `fix_drawline` | `0x0043a3b0` | `0x397b0` | 5 | 签名在 `Gfx_DrawLine` 入口。旧代码的陡线除法在 `0x0043a4a2`、`0x0043a4a3`。 |
| `fix_hud_seconds` | `0x0040dc4e` | `0x0d04e` | 15 | 小时部分按 3,600 秒折算，关注跨小时的显示。 |
| `fix_flc_skip` | `0x0043b720` | `0x3ab20` | 5 | 调色板解码入口。包跳过量读取在 `0x0043b72b` 和 `0x0043b7df`。 |

### 5.3 联机选项

模板中的 `fix_mp_cheat_block`、`fix_mp_0x0c_sender`、`fix_mp_security_init` 均默认为 1。首项有一条主模块签名，第二项在主模块有四条。盘内样本均匹配。操作双方的版本、选项、网络组件和同步结果仍须在多机环境实测。静态检查不提供对端兼容性保证。

### 5.4 MAP-13 双武器槽与任务直启

`fix_sim_minor` 包含 [MAP-13](src/PatchFixes_MapAiSave.cs)。原程序的 `Station_EvaluateWeaponTarget` 会依次尝试两个武器槽。第一槽可立即开火时返回 2，否则还会试第二槽。若只找到超距武器，结果是 1。两个槽都不能打时结果为 0，补丁应还原评估前的武器。

`eval_wep_save` 保留开头 4 字节的初始化，两次读取共用其后的入口，只在首次读取时保存原武器。对照[伪 C](../../Lord2_Decompiled_Docs/decompiled/02_map_ai_saveload.c) 第 6556 至 6586 行和[任务 AI 说明](../../Lord2_Decompiled_Docs/docs/09-map-ai-and-campaign-logic.md)。

原盘 18 关中，只有末三关开局存在鱼雷发射器（ID 115），全部由玩家 2 控制。该单位满能量时在 AI 相位 3 评估本地玩家的根基座。三关的目标均为 501，最近距离也超过武器 46 的 4,000 像素射程。第一槽超距，第二槽为空，应返回 1。此处不触发鱼雷开火或扣费。

### 5.5 THG-05 特效槽位和伤害结算

[THG-05](src/PatchFixes_ThingNet.cs) 受 `fix_spawn_uaf` 控制。原版 `Thing_Spawn` 在没有空位或受限粒子无法取得前 1,001 个槽位时，会直接检查激活状态。旧版补丁把成功路径的激活操作和共用检查一起替换，导致分配失败时无法执行原检查。第 16 关只停用 MAP-13、只修正 MAP-13 两组分别在 34.66 秒和 34.34 秒退出。

修改后的 `tn_spawn_defer_dmg` 签名只覆盖成功时写入槽号和激活的 7 字节，保留原有的共用检查。生成伤害只在成功分配后结算。`Thing_ApplySpawnDamage` 的显式参数有坐标 X、Y、高度和基础伤害四项。详见[弹体与伤害参数勘误](../../Lord2_Decompiled_Docs/docs/08-thing-projectiles-and-fx.md)。

第 14 关延长测试后也在 47.57 秒退出。三次退出与 Windows 应用事件 1026 的记录 2675、2676、2679 对应，位置都在特效激活检查或紧随其后的失败处理。事件未记录瞬时对象数，不能区分具体的槽位限制。修正 THG-05 后，第 14 关以 1024×768 运行 105.39 秒，第 16 关以 1920×1080 运行 105.49 秒。两关在主动结束测试时均能响应。

### 5.6 其他共用入口

以下复核以盘内程序与当前源码的分支对应为依据。未逐一实测所有游戏操作。

| 功能 | 修正后的行为 |
| --- | --- |
| UI-19 单击语音 | 两种候选单位走同一个语音调用，按实际选中对象检查归属，只为己方发声。 |
| SIM-08 受击撤退 | 首选可反击友军和回退到己方建筑时都读取目标的父基地编号，再换算坐标。 |
| MAP-12 搜索空位 | 侧边不重复计算四个角，保留原左右列的共用判断。 |
| 采矿船和母舰转向 | 两个高度变化方向都使用同一帧号上限，避免误写目标高度。 |
| BMP 截图 | 行转换和跳过零宽行的路径都保留后续处理。此处核验长度由 6 增为 10 字节。 |
| AVS-10 播放音效 | 名称比较使用独立的完整循环。原循环内部的回边已不参与常规比较。 |

---

## 6. `lord2patch.ini` 配置与存档

### 6.1 配置模板

当前配置包含 **77 项 / 9 节区**，见模板 [lord2patch.ini](../Assets/lord2patch.ini)。配置文件中的分辨率、布尔值和资源目录规则见[安装与恢复指南](../../LOD2_COMPAT.md#启动选项)。

- `[display]` 9 项，包含 `resolution`、`fps_cap`、`smooth_scale`、`high_res_timer`、`async_present` 和 `present_coalesce_ms`
- `[gameplay]` 8 项（`idle_tick_ms`、边缘滚屏限速、方向键移镜、`help_new_units_first`、`keyboard_skip_only`）
- `[clock]` 4 项（`virtual_clock`、`max_dt_ms`、`pause_on_unfocus`、`game_speed`）
- `[paths]` 2 项（`cd_dir`、`bgm_file`）
- `[compat]` 9 项（`cp936_hooks` 默认开启，`skip_avi` 默认 `0`。原盘视频为 IV50，实际播放格式取决于安装时是否转码）
- `[bugfixes]` 35 项（覆盖全部 6 个补丁源码模块，完整键表见 [README.md](README.md) §4）
- `[multiplayer]` 3 项（`fix_mp_cheat_block`、`fix_mp_0x0c_sender` 默认 `1`、`fix_mp_security_init`）
- `[saves]` 5 项（隔离快存/快读 `F5`/`F9` 与 `mission_briefing`）
- `[debug]` 2 项（`debug_log`、`log_file`）

### 6.2 快存、快读和任务初始化

**首段长度随 AI 蓝图变化**。`0x0041c100` 的保存逻辑调用 `MainGame_SaveSection`，读取时 `0x0041c420` 调用 `MainGame_LoadSection`。第 1 段从文件偏移 `0xa948` 开始，第 2 段的偏移存放在 `0xa938`。玩家记录的固定部分为 `336 + 8 × (574 + 5 × 24 + 24) = 6,080 B`，另加实际存在的网格。

- 每个玩家有五个 24 B 蓝图槽头。`+0x02` 是网格边长，`+0x14` 的四字节值在磁盘上表示是否紧跟网格。`MainGame_LoadPlayerBlueMaps` 在 `0x0041307e` 读取，非零时分配新缓冲并于 `0x004130a9` 写回内存对象。因此新档使用 `0` 表示空槽、`1` 表示有网格。
- 每格有两层，每层固定三字节，计数非零时另读一字节。18 个原任务共 160 个有效槽，按该规则均能准确读到第 2 段。`7/12/13/15/16/17.MSN` 内部分层计数大于 1，若按计数读取会额外消耗 179 B。
- [PatchFixes_MapAiSave.cs](src/PatchFixes_MapAiSave.cs) 已改为保留存在标志。[SaveCompatibility.cs](../Shared/SaveCompatibility.cs) 在载入存档时校验首段结构。当前实现不推断缺失标志，也不生成修复副本。
- 任务初始化还会重设单位状态、应用关卡限制并从第 5 段重读 AI 蓝图，普通 `.SAV` 恢复不会重复这些任务初始化操作。原盘 `2.MSN` 和 `14.MSN` 第一段 `+8` 的任务编号都为 0。判断这两关必须保留数字文件名或原始的任务索引。`MissionFromName` 接受 `0..17`，`StageForBoot` 在需要暂存时保留数字文件名。

## 7. 构建、加载与验证

### 7.1 当前工具链

1. [build_ddraw.ps1](build_ddraw.ps1) 调用 .NET Framework 4.x 的 `csc.exe` 与 `ilasm.exe` 构建 x86 版 `DdrawProxyImpl.dll` 和 `ddraw.dll`。前者包含 `DdrawProxy.cs`、`PatchEngine.cs`、五个 `PatchFixes_*.cs`，以及共享的配置、资源和存档读取代码。后者提供 `DirectDrawCreate` 导出并从磁盘加载实现。
2. [build_dist.ps1](../Launcher/build_dist.ps1) 编译图形启动器 `Lord2Launcher.exe`，从 [Assets](../Assets/) 打包 INI 模板、FFmpeg 和双音轨。[SupportedGame.cs](../Launcher/src/SupportedGame.cs) 在部署阶段检查文件格式、资源边界及必要文件。[PatchIni.cs](../Shared/PatchIni.cs) 负责分节、引号和注释，[PatchConfig.cs](../Shared/PatchConfig.cs) 统一读取配置值，[GameResources.cs](../Shared/GameResources.cs) 统一探测光盘目录和背景音乐。[GameLaunch.cs](../Launcher/src/GameLaunch.cs) 处理图形界面发起的游戏启动、战役直达和读档。

### 7.2 进程内补丁

- 代理首次处理 `DirectDrawCreate` 时只对代理目录中的 `Lord2.exe` 初始化游戏补丁。它不核对主程序版本、摘要、映像尺寸或导入表布局。光标补丁单独检查目标槽。启动器可通过 `LORD2_OVERRIDE_MISSION`、`LORD2_OVERRIDE_BRIEFING`、`LORD2_OVERRIDE_LOADSAVE` 传递本次战役和读档选择。`PatchEngine.ApplyInProcess` 按配置决定启用项。
- 代码缓冲区容量 `131,072 B`，写入阶段为 `RW`，完成后改为 `RX` 并刷新指令缓存。数据缓冲区容量 `262,144 B`，保持 `RW`。这是补丁的两个独立分配区，与游戏 PE 的 `.data` 及其补零区分开。
- `VerifyAndWrite` 在应用所选项时逐字节核验签名。遇到不匹配会记录 `SKIP` 并返回失败。同组其他位置仍可能已生效，应同时检查 `WARN`、`FAIL` 及分组统计。写入时暂时使用 `PAGE_READWRITE`，写后尝试恢复原保护并刷新指令缓存。
- `high_res_timer` 控制代理初始化时的 `timeBeginPeriod(1)` 请求。消息泵代码还包含独立的计时器解析路径，不能仅凭一个配置值推断系统实际的计时精度。

## 8. 模块化补丁架构与全量修复矩阵（349 条签名）

### 8.1 六模块签名分布与零重叠校验

六个模块共定义 349 个独立的 `PatchSig`，覆盖 `.text` 中的 2,720 字节。运行日志按已启用的功能组计数，一个功能组可以涉及多个位置。

| 源码模块 | 签名字节数 | 签名数 | 关键功能 |
| --- | ---: | ---: | --- |
| `src/PatchEngine.cs` | 377 | **`40`** | 双区 `W^X` `Asm32`（`128 KB RX` + `256 KB RW`）、`ApplyInProcess`/`ResolveExternalBgmPaths`（`GetShortPathNameW` + `Encoding.Default` 外部中文路径）、RW `BgmVa*`（含遥测槽）；`UI-06`；`GFX-11`；`hires_panel_clamp`；`P-THG-01`；`PATCH-GFX-01/03`；`P-MAP-02` |
| `src/PatchFixes_UiInput.cs` | 488 | **`67`** | `P-UI-01`（16 层弹窗栈）；`UI-01/02/05/07/08/10/11/15..20/22/25/26(#1,#4,#6)`；`ui_score_draw_stars` 3× `0x0045af37`；`ui_mcinotify_null @ 0x004416a8`（标记通知后切轨） |
| `src/PatchFixes_GfxMedia.cs` | 384 | **`53`** | 双音轨 CD-DA BGM 加固（RW 4B 对齐 `MCI_*_PARMS`、`.wav` 优先 `waveaudio` `0x2202` 回退 `0x0202`、`OpenErr/PlayErr/PlayCount` 遥测、`gfx_bgm_simtick_720 @ 0x0040a6b3` + `gfx_bgm_mci_stop @ 0x0043f370`）；`AVS-02/04`；`NET-02/04/08`；`GFX-02/04/06..10/12/13/15/16/18/20/22/23/24/26`；配套 `DdrawProxy.cs`（`PATCH-GFX-02` + CWD 锁定 + 主线程 MCI 遥测） |
| `src/PatchFixes_MapAiSave.cs` | 598 | **`72`** | `P-MAP-01/03`、`MAP-04/06/07/11/12/13`（`eval_wep_entry @ 0x00419a50` 清零 `vaEvalHasSaved` 并空判门控）/`14/15/17/19/21/22a,b,c,e,h,i` |
| `src/PatchFixes_SimCombat.cs` | 532 | **`71`** | `P-THG-02/03`、`PATCH-SIM-02`、`SIM-01/02/05/06/07/08/10/11/12/14/18/19/21/24/25/26/27b,c,d,f,g` |
| `src/PatchFixes_ThingNet.cs` | 341 | **`46`** | `P-NET-01`、`NET-05/07/09/10`、`THG-03/05..09`、`AVS-03..10`（升级 `tn_mci_close_clr @ 0x0043f320` `xchg` 关闭双设备并清状态位） |

### 8.2 本地双轨背景音乐与光盘音轨

打包时将 `Lord2_Code\Assets\bgm` 下的两个 PCM WAV 无损压缩为 FLAC。安装器优先采用 ISO 内有效的 WAV，并将缺少的音轨从随包 FLAC 还原到 `cd_data`。游戏仍读取 WAV。下表列出原始 WAV 的规格。

| 项目文件 | 文件大小 | PCM 数据长度 | 时长 |
| --- | ---: | ---: | ---: |
| `LordII_Track2.wav` | 68,438,540 B | 68,438,496 B | 387.973 秒 |
| `LordII_Track3.wav` | 58,459,004 B | 58,458,960 B | 331.400 秒 |

两份文件均为 44.1 kHz、双声道、16 位 PCM，合计约 719.373 秒。原程序的 `MainGame_SimTick` 在 `0x0040a6ab` 与 `0x2d0`（720）比较。时长接近这个值，但不能据此认定文件来源、实际循环间隙或实机播放成功。

- **路径解析**。配置 `bgm_file` 时最多取两条存在的文件路径。留空时依次探测游戏目录下的 `cd_data\`、`CDDA\`、游戏目录、媒体目录及其中的 `CDDA\`。代理尝试切换到游戏目录，优先使用 ASCII 相对路径。外部路径的短文件名和系统代码页仍可能影响可用性。
- `gfx_bgm_mci_open @ 0x0043f2a0`：优先打开本地双轨 WAV/MP3（`.wav` 先试 `MCI_OPEN_TYPE | MCI_OPEN_ELEMENT | MCI_WAIT = 0x2202` + `"waveaudio"` 直达 `mciwave.dll`，失败回退 `0x0202`；第二轨失败降级单轨），记录 `OpenErr0/1`；无本地文件时回退真实 Red Book CD-DA（`>=2` 轨，`0x3002`）。
- `ui_mcinotify_null @ 0x004416a8`：`MM_MCINOTIFY` 且 `wParam==1` 匹配活跃设备时置 `vaBgmNotifyAdv=1` 调 `MciMusic_Play`（调用后清零）。
- `gfx_bgm_mci_play @ 0x0043f340`：`vaBgmNotifyAdv==1` 翻转 `vaCurBgmIdx^=1`（Track 2 ↔ Track 3）并清 `[g_MainGame+0x1c]`；`==0`（新开战局/读档/跳关）先不带 `NOTIFY` `MCI_STOP` 双设备并重置从 Track 2 头播；记录 `PlayErr` 并递增 `PlayCount`。
- `gfx_bgm_simtick_720 @ 0x0040a6b3`：`vaIsFileBgm!=0` 时先查 `MCI_STATUS_MODE`；若仍为 `MCI_MODE_PLAY (0x20e)` 仅清 `[ebp+0x1c]`（防止 `game_speed=2.0` 腰斩音轨），非播放态才调用 `MciMusic_Play` 兜底。
- `gfx_bgm_mci_stop @ 0x0043f370` 与 `tn_mci_close_clr @ 0x0043f320`：同步停止/关闭 `vaDev0`/`vaDev1` 并清理状态。句柄生命周期仍需在循环播放和退出时检查。
- 启用日志时，`DdrawProxy` 在主窗口线程观察 `PlayCount`。计数变化至少 500 毫秒后，下一次收到窗口消息时记录设备、播放状态、位置和长度。

### 8.3 已知限制

- **刻意保留 / 未改动项**（避免破坏原版结构、联机确定性或超出外置补丁范围）：
  - UI/系统：`DialogBoxParamA`（`RT_DIALOG #101 @ 0x004412a8`）、`UI-17` `uint16` 资金截断（`>65535`）、`UI-24`、`UI-26 #2/#3/#7/#8/#9`（`Mitem_Ctor` 40 槽泄漏 / `local_48[16]`）/`#10`（边框 `OR`）。
  - 地图/AI/仿真/实体/联机：`MAP-10`（联机确定性）、`SIM-23`（完工未调 `Player_RecalcBaseStats`）、`THG-10` / `THG-07` 穿石碰撞、`NET-06`（IPX→TCP 协议改写需外部封装层）。
- **尚未确认的行为**
  1. `PatchFixes_UiInput.cs` `ui_dblclick_jitter`：`vaDblValid` 仅在 `udj_break` 清零（500ms 内先点 A 微移再点远处 B 微移可能沿用 A 锚点）。
  2. `PatchFixes_GfxMedia.cs` 的 `gfx_avi_stop_timer` 在 `0x0043ed13` 对应原版 `Sleep(30)`。调用指令位于 `0x0043ed15`，目标是 `0x00460384` 的 `Sleep`。跳过影片后计时器的停止行为尚未确认。
