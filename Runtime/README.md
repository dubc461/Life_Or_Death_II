# 生死之间 II — 末日传说 · 兼容补丁

## 1. 部署

通过[套件启动器](../Launcher/README.md)安装或移除补丁。游戏目录中生效的是 `ddraw.dll`、`DdrawProxyImpl.dll` 与 `lord2patch.ini`。子目录 `patch` 存放再次部署时使用的模板与文件。日常调整分辨率、游戏速度或操作设置无需更新补丁。

## 2. 模块

[GameLaunch.cs](../Launcher/src/GameLaunch.cs) 管理战役、读档选择和游戏进程。[PatchConfig.cs](../Shared/PatchConfig.cs)、[PatchIni.cs](../Shared/PatchIni.cs) 和 [GameResources.cs](../Shared/GameResources.cs) 负责配置和资源目录。[DdrawProxy.cs](src/DdrawProxy.cs) 在首次创建 DirectDraw 对象时加载设置并初始化补丁。[PatchEngine.cs](src/PatchEngine.cs) 和五个 `PatchFixes_*.cs` 按功能应用修改，位置分布见[补丁规范](PATCH_SPEC.md)。

游戏启动时不比对主程序版本或摘要。补丁应用时仅对要修改的位置逐项核对字节。未适配程序可能崩溃。

## 3. 启动与维护

打开游戏目录中的 `Lord2Launcher.exe`，通过[图形界面](../Launcher/README.md)启动游戏、进入战役或载入存档。分辨率等设置保存在 `lord2patch.ini`，下次启动游戏时生效。

战役和读档选择仅用于本次启动。启动器通过游戏子进程的环境变量传递这些信息，未选择的项会从子进程环境中清除。

| 环境变量 | 来源 |
| --- | --- |
| `LORD2_OVERRIDE_MISSION` | 界面选择的第 1 至 18 关，对应游戏内部编号 0 至 17 |
| `LORD2_OVERRIDE_BRIEFING` | “先看任务简报”开关，开启为 1，关闭为 0 |
| `LORD2_OVERRIDE_LOADSAVE` | 选中的 `.SAV` 或 `.MSN` 文件路径 |

## 4. `lord2patch.ini` 全量配置项说明（77 项 / 9 节区）

以 [lord2patch.ini](../Assets/lord2patch.ini) 为准。仅解析表中对应节的键名。布尔值只接受 `0` 或 `1`。

### `[display]`（9 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `windowed` | `0` | `0` = 无边框等比全屏，`1` = 窗口模式 |
| `scale` | `0` | `0` = 自动适应桌面，`1` / `2` / `3` = 整数倍缩放（窗口模式） |
| `keep_aspect` | `1` | `1` = 保持比例不拉伸（等比黑边），`0` = 拉伸铺满 |
| `resolution` | `auto` | 原版用 `0`，桌面用 `auto`。手写宽高如 `1920×1080`，界面和补丁均限制在 640×480 至 3840×2160 并向下取偶 |
| `fps_cap` | `60` | 软件 DIB 呈像节流上限（`0` = 不限） |
| `high_res_timer` | `1` | 启用 `timeBeginPeriod(1)` 提升 `Sleep(1)` / 帧节奏精度 |
| `async_present` | `1` | 后台双缓冲呈像线程 `PresentThread` |
| `present_coalesce_ms` | `2` | 脏区合并等待时间（ms） |
| `smooth_scale` | `0` | 缩放时启用平滑处理 |

### `[gameplay]`（8 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `idle_tick_ms` | `16` | 空闲帧调用 `WndProc(WM_NULL)` 驱动简介滚动/仿真的间隔（`16ms ≈ 60Hz`） |
| `edge_scroll_fix` | `1` | 限制边缘滚屏速率与步长（使用真实 QPC 时间） |
| `scroll_max_step` | `12` | 每次边缘滚屏最大像素步长（原版 `40px`） |
| `scroll_interval_ms` | `20` | 两次边缘滚屏最小间隔（ms；`12px / 20ms = 600px/s`） |
| `arrow_key_scroll` | `1` | 启用方向键移动镜头（复用 `MainGame_EdgeScroll` `4..11`；9 重门控） |
| `arrow_scroll_step` | `0` | 方向键每次移动像素步长（`0` = 复用 `scroll_max_step`，或 `1..40`） |
| `help_new_units_first` | `1` | 简报后单位介绍重排：新单位全部置顶；置 `0` 时启用 `UI-26 #6` 原序边界修复 |
| `keyboard_skip_only` | `1` | `1` = 过场/封面/简报/图鉴/胜利弹窗/评分仅允许键盘跳过（翻页箭头仍可点） |

### `[clock]`（4 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `virtual_clock` | `1` | 虚拟单调 QPC 时钟（替换原版 `_ftime` 墙钟 `FUN_00442c20`） |
| `max_dt_ms` | `100` | 单帧 `dt` 钳制上限（ms） |
| `pause_on_unfocus` | `1` | 窗口失焦自动暂停游戏时钟（切回零积压；同进程弹窗不暂停） |
| `game_speed` | `1.0` | 游戏倍速开关（`0.25 ~ 4.0`；不影响过场 AVI 与滚屏） |

### `[paths]`（2 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `cd_dir` | *(留空)* | 留空时默认探测 `cd_data\`、`.`、`.\cd\` 与光驱 `CD-ROM` |
| `bgm_file` | *(留空)* | 双轨示例为 `"cd_data\LordII_Track2.wav;cd_data\LordII_Track3.wav"`，双引号包住整个值。留空时按[资源探测顺序](../../LOD2_COMPAT.md#光盘资源与双音轨)查找 |

### `[compat]`（9 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `single_instance` | `1` | 命名互斥体防止双开（`DdrawProxyImpl.dll` 进程内持锁，直接双击 `Lord2.exe` 亦生效） |
| `peek_msg_fix` | `1` | 修复 `WinMain` 空队列自旋，独立轮询 `WM_QUIT`（`UI-06`）并按 `idle_tick_ms` 驱动空闲帧 |
| `no_alttab_kill` | `1` | 屏蔽 `WndProc` `WM_SYSKEYUP(0x105)+VK_TAB` 的 4s 强杀进程 |
| `fix_1024x768` | `1` | 修复 `ReSetBattleField` 在 `1024×768` 下的未初始化栈宽高 Bug（含 `GFX-11` 脏区守卫） |
| `skip_avi` | `0` | `0` = 正常播放 Cinepak 转码 AVI，`1` = 直接跳过全部过场视频 |
| `skip_avi_on_error` | `1` | AVI 解码失败时优雅跳过而不弹窗退出 |
| `fix_cd_path` | `1` | 游戏与启动器采用相同的目录规则。显式 `cd_dir` 优先，留空时依次探测 `cd_data\`、游戏目录、`cd\`、光驱 |
| `cp936_hooks` | `1` | Hook `CreateFontA` / `TextOutA` / `GetTextExtentPointA` / `MessageBoxA`（含 `PATCH-GFX-03` ANSI 回退与 NUL 封口） |
| `font_fallback` | `KaiTi` | 未安装 `楷体_GB2312` 时的回退字体名 |

### `[bugfixes]`（35 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `fix_fps_physics` | `1` | 修复 60FPS/变速下鱼雷/漂雷/战机/俘获弹整数步长截断与雅典娜主炮按帧叠伤 |
| `fix_saveload_state` | `1` | 修复读档战损虚增、瞬态 UI/循环音效残留、高分镜头/命令栏越界与 `.MSN` 直读串关 |
| `fix_hires_panel_hit` | `1` | 修复 `>1015p` 高分左下角透明侧栏吞没点击、20 槽滚动与快捷栏拖放判定 |
| `fix_minimap_scanline` | `1` | 修复 `MainGame_Ctor` 漏初始化小地图扫描线 `+0x56a` 导致首帧堆越界写 |
| `fix_spawn_uaf` | `1` | 修复 `Thing_Spawn` 同格去重与 `Station_Ctor` 满上限释放后返回悬空指针（UAF） |
| `fix_dsound_null` | `1` | 修复 `Wave_IsFinished` 漏判 `pDSBuffer==NULL` 导致音效缓冲创建失败崩溃 |
| `fix_bgm` | `1` | 修复点击/取消单位及关闭图鉴误杀音乐标签，严格隔离无 CD/外部 BGM 的战场音乐 |
| `fix_avi_timer_race` | `1` | 修复过场 AVI 跳过时多媒体定时器跨线程 UAF 竞态及音视频流/解码器/临界区泄漏（含 `PatchFixes_ThingNet.cs` 媒体/WAV/MCI 安全项） |
| `fix_jump_cabin` | `1` | 修复星际跳跃加速器（ID 1）`cargoCap==0` 除零隐患及目标满载单帧抽干 600 能量 |
| `fix_file_bounds` | `1` | 修复 4 处文件解析失败漏调 `fclose`、3 处 `bkCount` 越界及存档头残值，保留蓝图网格存在标志 |
| `fix_console_cmd` | `1` | 修复控制台输入 `>60` 字符栈溢出、`"I AM "` 改名匹配失效及 `UI-01/02/10/15` |
| `fix_hud_seconds` | `1` | 修复单局超过 1 小时后 HUD 秒数漏乘 `hour*60` |
| `fix_victory_score` | `1` | 修复过关评分净杀敌 `>=215` 或长局分母 32 位有符号整数溢出归零 |
| `fix_score_freeze` | `1` | 修复过关打星界面 `Sleep(150)*100` 阻塞主线程 15 秒未响应（支持按键快进，修正 `UiGQuitFlag`） |
| `fix_mining_tail` | `1` | 修复采矿船采集端与卸载端最后 `<=40 SM` 余量丢失及矿星枯竭后满载呆滞 |
| `fix_luckybird_cy` | `1` | 修复 ID 11 幸运鸟 `centerY` 误读 ID 12 高度（`30 → 40`） |
| `fix_chain_explosion` | `1` | 修复连环大爆炸篡改全局 `Thingbk[6]` 中心点并无符号零扩展负数越界 |
| `fix_weapon_scatter` | `1` | 修复 5 类直射/制导武器 Y 轴散射漏乘 2 恒偏北致静止小目标漏伤 |
| `fix_mine_aggro` | `1` | 修复空中漂雷（ID 63）与蜘蛛雷（ID 64）600px 警戒视野被 40px 射程覆盖 |
| `fix_observer_salvage` | `1` | 修复观察员（ID 42）残骸回收未打单次锁导致多机/微移无限刷钱 |
| `fix_mission_locks` | `1` | 修复战役第 7 关禁用幸运鸟锁错阵营位及建筑完工赠船未按阵营位校验解锁 |
| `fix_ai_flee_alert` | `1` | 修复逃跑 AI 与无武装建筑遇袭求援两处 `push edi -> esi` 寄存器笔误 |
| `fix_ai_tactics` | `1` | 修复 AI 星际港口误买固定炮塔自堵、ID 10 导弹基地行偏移、旗舰撞障与单兵占领 |
| `fix_cmdcard_dedup` | `1` | 修复多选同类生产建筑/航母时命令栏查重计数断层吞掉后续图标 |
| `fix_ghost_drag` | `1` | 修复单击漏清框选标志致关闭简报/图鉴幽灵大框选及返回战斗光标消失 |
| `fix_vk_groups` | `1` | 修复小键盘与 `F1..F11` 误当小写字母错绑编队及联机改名按键映射 |
| `fix_minimap_swap` | `1` | 修复 `Map_BuildMinimapGround` 小地图采样宽高除数互换（高分模式自动保持防越界） |
| `fix_minimap_input` | `1` | 修复小地图点击坐标先除后乘截断偏差与半成品左键缩放藏准星/误移部队 |
| `fix_ai_yclamp` | `1` | 修复 `AI_PickFallbackPoint` Y 坐标误用地图宽度裁剪 |
| `fix_drawline` | `1` | 使用裁剪 Bresenham 修复 `Gfx_DrawLine` 陡斜线退化为垂直线 |
| `fix_sprite_spans` | `1` | 修复 `IconGroup_ComputeRowSpans` 右端点少 1 致全游戏精灵每行最右 1px 被削去 |
| `fix_flc_skip` | `1` | 修复 `FLC_DecodeColor256` 漏加 `skip` 偏移及 `FLC_Open` 头部校验逻辑反写 |
| `fix_font_cache` | `1` | 修复 `GdiFont_DrawText` 未写回文本缓存键导致每帧重复 GDI/`DDLock` 渲染 |
| `fix_briefing_preview` | `1` | 修复简报/图鉴 3D 预览 `SSH%d.FLC` 背景备份坐标错位（`200,100 -> 190,35`） |
| `fix_sim_minor` | `1` | 修复护甲未初始化栈浮点、爆炸次生火焰随机上限、寻路递归锁与双武器射程等问题（含多项 UI/输入/实体加固） |

### `[multiplayer]`（3 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `fix_mp_cheat_block` | `1` | 联机 `Mode==3` 屏蔽 `MUST GIVE SPACEM=` 刷钱秘籍 |
| `fix_mp_0x0c_sender` | `1` | 修复 4 处 opcode `0x0c` 发送端硬编码 `sender=0` 导致房主丢包（第 3/4 处经 `P-THG-01` cave 保护 `edx`） |
| `fix_mp_security_init` | `1` | 修复联机退出包栈溢出、玩家数/发送者越界、收包报错死循环（`P-NET-01`）与联机地图初始化（含 `NET-05/07/09/10`） |

### `[saves]`（5 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `quick_save_enable` | `1` | 启用游戏内快存/快读快捷键（`Mxx_NNN.SAV` 递增存入隔离目录） |
| `quick_save_dir` | `launcher_saves` | 隔离存档目录（超过 `200` 字符自动回退 `"launcher_saves"` 并递归建目录） |
| `quick_save_key` | `F5` | 快速存档快捷键（`F1..F12`，或 `none` 禁用） |
| `quick_load_key` | `F9` | 快速读档快捷键（`F1..F12`，或 `none` 禁用） |
| `mission_briefing` | `1` | 直达战役时是否先进入任务介绍/星图（`0` = 直接进入战场，`1` = 先进入任务介绍） |

### `[debug]`（2 项）

| 配置项 | 默认值 | 说明 |
| --- | :---: | --- |
| `debug_log` | `1` | `1` = 启用诊断日志，`0` = 关闭 |
| `log_file` | `lord2patch.log` | 日志文件名（位于游戏目录下） |

---

[构建与离线工具](../README.md) · [实机验证](../../LOD2_LIVE_VALIDATION.md)
