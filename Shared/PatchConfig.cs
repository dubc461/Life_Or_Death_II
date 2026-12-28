using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

// Shared by the launcher and patch DLL.
namespace Lord2Patch
{
    public sealed class PatchConfig
    {
        // [display]
        public int Windowed = 0;
        public int Scale = 0;
        public int KeepAspect = 1;
        public int FpsCap = 60;
        public string Resolution = "auto";
        public bool HighResTimer = true;
        public bool AsyncPresent = true;
        public int PresentCoalesceMs = 2;
        public bool SmoothScale = false;

        // [gameplay]
        public int IdleTickMs = 16;
        public bool EdgeScrollFix = true;
        public int ScrollMaxStep = 12;
        public int ScrollIntervalMs = 20;
        public bool ArrowKeyScroll = true;
        public int ArrowScrollStep = 0;
        public bool HelpNewUnitsFirst = true;
        public bool KeyboardSkipOnly = true;

        // [clock]
        public bool VirtualClock = true;
        public int MaxDtMs = 100;
        public bool PauseOnUnfocus = true;
        public double GameSpeed = 1.0;

        // [paths]
        public string CdDir = "";
        public string BgmFile = "";

        // [compat]
        public bool SingleInstance = true;
        public bool PeekMsgFix = true;
        public bool NoAltTabKill = true;
        public bool Fix1024x768 = true;
        public bool SkipAvi = false;
        public bool SkipAviOnError = true;
        public bool FixCdPath = true;
        public bool Cp936Hooks = true;
        public string FontFallback = "KaiTi";

        // [bugfixes]
        public bool FixFpsPhysics = true;
        public bool FixSaveloadState = true;
        public bool FixHiresPanelHit = true;
        public bool FixMinimapScanline = true;
        public bool FixSpawnUaf = true;
        public bool FixDsoundNull = true;
        public bool FixBgm = true;
        public bool FixAviTimerRace = true;
        public bool FixJumpCabin = true;
        public bool FixFileBounds = true;
        public bool FixConsoleCmd = true;
        public bool FixHudSeconds = true;
        public bool FixVictoryScore = true;
        public bool FixScoreFreeze = true;
        public bool FixMiningTail = true;
        public bool FixLuckyBirdCy = true;
        public bool FixChainExplosion = true;
        public bool FixWeaponScatter = true;
        public bool FixMineAggro = true;
        public bool FixObserverSalvage = true;
        public bool FixMissionLocks = true;
        public bool FixAiFleeAlert = true;
        public bool FixAiTactics = true;
        public bool FixCmdcardDedup = true;
        public bool FixGhostDrag = true;
        public bool FixVkGroups = true;
        public bool FixMinimapSwap = true;
        public bool FixMinimapInput = true;
        public bool FixAiYClamp = true;
        public bool FixDrawLine = true;
        public bool FixSpriteSpans = true;
        public bool FixFlcSkip = true;
        public bool FixFontCache = true;
        public bool FixBriefingPreview = true;
        public bool FixSimMinor = true;

        // [multiplayer]
        public bool FixMpCheatBlock = true;
        public bool FixMp0x0cSender = true;
        public bool FixMpSecurityInit = true;

        // [saves]
        public bool QuickSaveEnable = true;
        internal const string DefaultSaveDir = "launcher_saves";
        public string QuickSaveDir = DefaultSaveDir;
        public string QuickSaveKey = "F5";
        public string QuickLoadKey = "F9";
        public bool MissionBriefing = true;

        // One-shot launch overrides (not persisted to lord2patch.ini)
        public int BootMission = -1;     // 0..17 (.msn index), -1 = disabled
        public string BootSavePath = ""; // ASCII/CP936 .SAV/.MSN path to load directly on launch

        // [debug]
        public bool DebugLog = true;
        public string LogFile = "lord2patch.log";

        // One table drives INI sections, parsing and the launcher's grouped switch.
        // fix_cd_path stays independent so changing the group never changes resource lookup.
        internal sealed class FixSetting
        {
            internal readonly string Section;
            internal readonly Func<PatchConfig, bool> Read;
            internal readonly Action<PatchConfig, bool> Write;

            internal FixSetting(string section, Func<PatchConfig, bool> read, Action<PatchConfig, bool> write)
            {
                Section = section;
                Read = read;
                Write = write;
            }
        }

        internal static readonly Dictionary<string, FixSetting> Fixes = new Dictionary<string, FixSetting>
        {
            { "virtual_clock", new FixSetting("clock", c => c.VirtualClock, (c, v) => c.VirtualClock = v) },
            { "fix_1024x768", new FixSetting("compat", c => c.Fix1024x768, (c, v) => c.Fix1024x768 = v) },
            { "fix_fps_physics", new FixSetting("bugfixes", c => c.FixFpsPhysics, (c, v) => c.FixFpsPhysics = v) },
            { "fix_saveload_state", new FixSetting("bugfixes", c => c.FixSaveloadState, (c, v) => c.FixSaveloadState = v) },
            { "fix_hires_panel_hit", new FixSetting("bugfixes", c => c.FixHiresPanelHit, (c, v) => c.FixHiresPanelHit = v) },
            { "fix_minimap_scanline", new FixSetting("bugfixes", c => c.FixMinimapScanline, (c, v) => c.FixMinimapScanline = v) },
            { "fix_spawn_uaf", new FixSetting("bugfixes", c => c.FixSpawnUaf, (c, v) => c.FixSpawnUaf = v) },
            { "fix_dsound_null", new FixSetting("bugfixes", c => c.FixDsoundNull, (c, v) => c.FixDsoundNull = v) },
            { "fix_bgm", new FixSetting("bugfixes", c => c.FixBgm, (c, v) => c.FixBgm = v) },
            { "fix_avi_timer_race", new FixSetting("bugfixes", c => c.FixAviTimerRace, (c, v) => c.FixAviTimerRace = v) },
            { "fix_jump_cabin", new FixSetting("bugfixes", c => c.FixJumpCabin, (c, v) => c.FixJumpCabin = v) },
            { "fix_file_bounds", new FixSetting("bugfixes", c => c.FixFileBounds, (c, v) => c.FixFileBounds = v) },
            { "fix_console_cmd", new FixSetting("bugfixes", c => c.FixConsoleCmd, (c, v) => c.FixConsoleCmd = v) },
            { "fix_hud_seconds", new FixSetting("bugfixes", c => c.FixHudSeconds, (c, v) => c.FixHudSeconds = v) },
            { "fix_victory_score", new FixSetting("bugfixes", c => c.FixVictoryScore, (c, v) => c.FixVictoryScore = v) },
            { "fix_score_freeze", new FixSetting("bugfixes", c => c.FixScoreFreeze, (c, v) => c.FixScoreFreeze = v) },
            { "fix_mining_tail", new FixSetting("bugfixes", c => c.FixMiningTail, (c, v) => c.FixMiningTail = v) },
            { "fix_luckybird_cy", new FixSetting("bugfixes", c => c.FixLuckyBirdCy, (c, v) => c.FixLuckyBirdCy = v) },
            { "fix_chain_explosion", new FixSetting("bugfixes", c => c.FixChainExplosion, (c, v) => c.FixChainExplosion = v) },
            { "fix_weapon_scatter", new FixSetting("bugfixes", c => c.FixWeaponScatter, (c, v) => c.FixWeaponScatter = v) },
            { "fix_mine_aggro", new FixSetting("bugfixes", c => c.FixMineAggro, (c, v) => c.FixMineAggro = v) },
            { "fix_observer_salvage", new FixSetting("bugfixes", c => c.FixObserverSalvage, (c, v) => c.FixObserverSalvage = v) },
            { "fix_mission_locks", new FixSetting("bugfixes", c => c.FixMissionLocks, (c, v) => c.FixMissionLocks = v) },
            { "fix_ai_flee_alert", new FixSetting("bugfixes", c => c.FixAiFleeAlert, (c, v) => c.FixAiFleeAlert = v) },
            { "fix_ai_tactics", new FixSetting("bugfixes", c => c.FixAiTactics, (c, v) => c.FixAiTactics = v) },
            { "fix_cmdcard_dedup", new FixSetting("bugfixes", c => c.FixCmdcardDedup, (c, v) => c.FixCmdcardDedup = v) },
            { "fix_ghost_drag", new FixSetting("bugfixes", c => c.FixGhostDrag, (c, v) => c.FixGhostDrag = v) },
            { "fix_vk_groups", new FixSetting("bugfixes", c => c.FixVkGroups, (c, v) => c.FixVkGroups = v) },
            { "fix_minimap_swap", new FixSetting("bugfixes", c => c.FixMinimapSwap, (c, v) => c.FixMinimapSwap = v) },
            { "fix_minimap_input", new FixSetting("bugfixes", c => c.FixMinimapInput, (c, v) => c.FixMinimapInput = v) },
            { "fix_ai_yclamp", new FixSetting("bugfixes", c => c.FixAiYClamp, (c, v) => c.FixAiYClamp = v) },
            { "fix_drawline", new FixSetting("bugfixes", c => c.FixDrawLine, (c, v) => c.FixDrawLine = v) },
            { "fix_sprite_spans", new FixSetting("bugfixes", c => c.FixSpriteSpans, (c, v) => c.FixSpriteSpans = v) },
            { "fix_flc_skip", new FixSetting("bugfixes", c => c.FixFlcSkip, (c, v) => c.FixFlcSkip = v) },
            { "fix_font_cache", new FixSetting("bugfixes", c => c.FixFontCache, (c, v) => c.FixFontCache = v) },
            { "fix_briefing_preview", new FixSetting("bugfixes", c => c.FixBriefingPreview, (c, v) => c.FixBriefingPreview = v) },
            { "fix_sim_minor", new FixSetting("bugfixes", c => c.FixSimMinor, (c, v) => c.FixSimMinor = v) },
            { "fix_mp_cheat_block", new FixSetting("multiplayer", c => c.FixMpCheatBlock, (c, v) => c.FixMpCheatBlock = v) },
            { "fix_mp_0x0c_sender", new FixSetting("multiplayer", c => c.FixMp0x0cSender, (c, v) => c.FixMp0x0cSender = v) },
            { "fix_mp_security_init", new FixSetting("multiplayer", c => c.FixMpSecurityInit, (c, v) => c.FixMpSecurityInit = v) },
        };

        public static PatchConfig Load(string iniPath)
        {
            return File.Exists(iniPath) ? Parse(File.ReadAllText(iniPath)) : new PatchConfig();
        }

        internal static PatchConfig Parse(string text, PatchConfig defaults = null)
        {
            // A pending UI overlay must not mutate the cached on-disk settings.
            var cfg = defaults == null ? new PatchConfig() : (PatchConfig)defaults.MemberwiseClone();
            foreach (var entry in Lord2Shared.PatchIni.Read(text.Split('\n')))
                ApplyKey(cfg, entry.Key, entry.Value);
            cfg.FpsCap = Math.Max(0, cfg.FpsCap);
            cfg.Scale = Math.Max(0, cfg.Scale);
            cfg.PresentCoalesceMs = Math.Max(0, Math.Min(8, cfg.PresentCoalesceMs));
            return cfg;
        }

        private static bool ToBool(string value, bool fallback)
        {
            if (value == "1") return true;
            if (value == "0") return false;
            return fallback;
        }

        private static int ToInt(string value, int fallback)
        {
            int n;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        public string SaveDirectory(Action<string> log = null)
        {
            string dir = (QuickSaveDir ?? "").Trim().TrimEnd('\\', '/');
            if (dir.Length > 200 && log != null)
                log("WARN: quick_save_dir exceeds 200 chars; falling back to " + DefaultSaveDir + ".");
            return dir.Length == 0 || dir.Length > 200 ? DefaultSaveDir : dir;
        }

        internal static int FunctionKey(string raw)
        {
            string key = (raw ?? "").Trim().ToUpperInvariant();
            int n;
            return key.Length >= 2 && key.Length <= 3 && key[0] == 'F' && key[1] != '0' &&
                int.TryParse(key.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out n) &&
                n >= 1 && n <= 12 ? n : 0;
        }

        private static string Hotkey(string raw, string fallback)
        {
            if (string.Equals(raw, "none", StringComparison.OrdinalIgnoreCase)) return "none";
            int n = FunctionKey(raw);
            return n == 0 ? fallback : "F" + n.ToString(CultureInfo.InvariantCulture);
        }

        private static void ApplyKey(PatchConfig c, string key, string val)
        {
            FixSetting fix;
            if (Fixes.TryGetValue(key, out fix))
            {
                if (val == "0" || val == "1") fix.Write(c, val == "1");
                return;
            }
            switch (key)
            {
                case "windowed": c.Windowed = ToBool(val, c.Windowed != 0) ? 1 : 0; break;
                case "scale": c.Scale = ToInt(val, c.Scale); break;
                case "keep_aspect": c.KeepAspect = ToBool(val, c.KeepAspect != 0) ? 1 : 0; break;
                case "fps_cap": c.FpsCap = ToInt(val, c.FpsCap); break;
                case "resolution": c.Resolution = BattleResolution.Normalize(val) ?? c.Resolution; break;
                case "smooth_scale": c.SmoothScale = ToBool(val, c.SmoothScale); break;
                case "high_res_timer": c.HighResTimer = ToBool(val, c.HighResTimer); break;
                case "async_present": c.AsyncPresent = ToBool(val, c.AsyncPresent); break;
                case "present_coalesce_ms": c.PresentCoalesceMs = ToInt(val, c.PresentCoalesceMs); break;
                case "idle_tick_ms": c.IdleTickMs = ToInt(val, c.IdleTickMs); break;
                case "edge_scroll_fix": c.EdgeScrollFix = ToBool(val, c.EdgeScrollFix); break;
                case "scroll_max_step": c.ScrollMaxStep = ToInt(val, c.ScrollMaxStep); break;
                case "scroll_interval_ms": c.ScrollIntervalMs = ToInt(val, c.ScrollIntervalMs); break;
                case "arrow_key_scroll": c.ArrowKeyScroll = ToBool(val, c.ArrowKeyScroll); break;
                case "arrow_scroll_step": c.ArrowScrollStep = ToInt(val, c.ArrowScrollStep); break;
                case "help_new_units_first": c.HelpNewUnitsFirst = ToBool(val, c.HelpNewUnitsFirst); break;
                case "keyboard_skip_only": c.KeyboardSkipOnly = ToBool(val, c.KeyboardSkipOnly); break;
                case "max_dt_ms": c.MaxDtMs = ToInt(val, c.MaxDtMs); break;
                case "pause_on_unfocus": c.PauseOnUnfocus = ToBool(val, c.PauseOnUnfocus); break;
                case "game_speed":
                    double sp;
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out sp) &&
                        !double.IsNaN(sp) && !double.IsInfinity(sp))
                        c.GameSpeed = Math.Max(0.25, Math.Min(4.0, sp));
                    break;
                case "cd_dir": c.CdDir = val; break;
                case "bgm_file": c.BgmFile = val.Trim(); break;
                case "single_instance": c.SingleInstance = ToBool(val, c.SingleInstance); break;
                case "peek_msg_fix": c.PeekMsgFix = ToBool(val, c.PeekMsgFix); break;
                case "no_alttab_kill": c.NoAltTabKill = ToBool(val, c.NoAltTabKill); break;
                case "skip_avi": c.SkipAvi = ToBool(val, c.SkipAvi); break;
                case "skip_avi_on_error": c.SkipAviOnError = ToBool(val, c.SkipAviOnError); break;
                case "fix_cd_path": c.FixCdPath = ToBool(val, c.FixCdPath); break;
                case "cp936_hooks": c.Cp936Hooks = ToBool(val, c.Cp936Hooks); break;
                case "font_fallback": if (val.Length > 0) c.FontFallback = val; break;
                case "quick_save_enable": c.QuickSaveEnable = ToBool(val, c.QuickSaveEnable); break;
                case "quick_save_dir": c.QuickSaveDir = val; break;
                case "quick_save_key": c.QuickSaveKey = Hotkey(val, c.QuickSaveKey); break;
                case "quick_load_key": c.QuickLoadKey = Hotkey(val, c.QuickLoadKey); break;
                case "mission_briefing": c.MissionBriefing = ToBool(val, c.MissionBriefing); break;
                case "debug_log": c.DebugLog = ToBool(val, c.DebugLog); break;
                case "log_file": if (val.Length > 0) c.LogFile = val; break;
            }
        }
    }

    // Normalize to "0", "auto" or an even WxH. Keep manual INI values compatible
    // with the engine's limits.
    public static class BattleResolution
    {
        internal const int MinWidth = 640, MaxWidth = 3840;
        internal const int MinHeight = 480, MaxHeight = 2160;

        public static string Normalize(string raw)
        {
            int w, h;
            return Normalize(raw, out w, out h);
        }

        internal static string Normalize(string raw, out int width, out int height)
        {
            width = height = 0;
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim().ToLowerInvariant();
            if (s == "0" || s == "auto") return s;
            string[] parts = s.Split('x', '×');
            int w, h;
            if (parts.Length != 2 ||
                !int.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out w) ||
                !int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out h) ||
                w <= 0 || h <= 0) return null;
            width = Math.Max(MinWidth, Math.Min(MaxWidth, w)) & ~1;
            height = Math.Max(MinHeight, Math.Min(MaxHeight, h)) & ~1;
            return string.Format(CultureInfo.InvariantCulture, "{0}x{1}", width, height);
        }
    }
}
