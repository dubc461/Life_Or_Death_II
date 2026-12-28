using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Lord2Patch
{
    // Dual-region W^X x86-32 emitter: executable code (_codeBuf -> RX) and writable data/strings (_dataBuf -> RW).
    internal sealed class Asm32
    {
        public readonly uint CodeBaseVa;
        public readonly uint DataBaseVa;
        private readonly List<byte> _codeBuf = new List<byte>();
        private readonly List<byte> _dataBuf = new List<byte>();
        private readonly Dictionary<string, uint> _labels = new Dictionary<string, uint>();
        private readonly List<Fixup> _fixups = new List<Fixup>();

        private struct Fixup
        {
            public int Pos;
            public string Label;
            public uint AbsTarget;
            public bool IsAbs;
        }

        public Asm32(uint codeBaseVa, uint dataBaseVa)
        {
            CodeBaseVa = codeBaseVa;
            DataBaseVa = dataBaseVa;
        }

        public uint CurVa { get { return CodeBaseVa + (uint)_codeBuf.Count; } }
        public int Length { get { return _codeBuf.Count; } }

        public void Align(int n)
        {
            while ((_codeBuf.Count % n) != 0) _codeBuf.Add(0x90);
        }

        public void AlignData(int n)
        {
            while ((_dataBuf.Count % n) != 0) _dataBuf.Add(0x00);
        }

        public uint Label(string name)
        {
            uint va = CurVa;
            _labels[name] = va;
            return va;
        }

        public void B(params byte[] bytes) { _codeBuf.AddRange(bytes); }

        public void U32(uint v)
        {
            _codeBuf.Add((byte)(v & 0xff));
            _codeBuf.Add((byte)((v >> 8) & 0xff));
            _codeBuf.Add((byte)((v >> 16) & 0xff));
            _codeBuf.Add((byte)((v >> 24) & 0xff));
        }


        public uint AddAsciiZ(string s)
        {
            AlignData(4);
            uint va = DataBaseVa + (uint)_dataBuf.Count;
            byte[] b = Encoding.GetEncoding(936).GetBytes(s ?? "");
            _dataBuf.AddRange(b);
            _dataBuf.Add(0);
            return va;
        }

        public uint AddDataBytes(byte[] data)
        {
            AlignData((data != null && data.Length >= 8) ? 8 : 4);
            uint va = DataBaseVa + (uint)_dataBuf.Count;
            if (data != null && data.Length > 0) _dataBuf.AddRange(data);
            return va;
        }

        public void JmpAbs(uint target) { _codeBuf.Add(0xe9); EmitRel(target); }
        public void CallAbs(uint target) { _codeBuf.Add(0xe8); EmitRel(target); }
        public void JccAbs(byte op2, uint target) { _codeBuf.Add(0x0f); _codeBuf.Add(op2); EmitRel(target); }

        public void Jmp(string label) { _codeBuf.Add(0xe9); EmitLabelRel(label); }
        public void Call(string label) { _codeBuf.Add(0xe8); EmitLabelRel(label); }
        public void Je(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x84); EmitLabelRel(label); }
        public void Jne(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x85); EmitLabelRel(label); }
        public void Jl(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x8c); EmitLabelRel(label); }
        public void Jle(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x8e); EmitLabelRel(label); }
        public void Jg(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x8f); EmitLabelRel(label); }
        public void Jge(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x8d); EmitLabelRel(label); }
        public void Jb(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x82); EmitLabelRel(label); }
        public void Ja(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x87); EmitLabelRel(label); }
        public void Jae(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x83); EmitLabelRel(label); }
        public void Jbe(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x86); EmitLabelRel(label); }
        public void Js(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x88); EmitLabelRel(label); }
        public void Jns(string label) { _codeBuf.Add(0x0f); _codeBuf.Add(0x89); EmitLabelRel(label); }

        private void EmitRel(uint target)
        {
            _fixups.Add(new Fixup { Pos = _codeBuf.Count, AbsTarget = target, IsAbs = true });
            U32(0);
        }

        private void EmitLabelRel(string label)
        {
            _fixups.Add(new Fixup { Pos = _codeBuf.Count, Label = label, IsAbs = false });
            U32(0);
        }

        public byte[] Build()
        {
            byte[] arr = _codeBuf.ToArray();
            foreach (var fx in _fixups)
            {
                uint target = fx.IsAbs ? fx.AbsTarget : _labels[fx.Label];
                uint nextIp = CodeBaseVa + (uint)fx.Pos + 4u;
                int rel = unchecked((int)(target - nextIp));
                arr[fx.Pos] = (byte)(rel & 0xff);
                arr[fx.Pos + 1] = (byte)((rel >> 8) & 0xff);
                arr[fx.Pos + 2] = (byte)((rel >> 16) & 0xff);
                arr[fx.Pos + 3] = (byte)((rel >> 24) & 0xff);
            }
            return arr;
        }

        public byte[] BuildData()
        {
            return _dataBuf.ToArray();
        }
    }

    public sealed class PatchSig
    {
        public readonly string Name;
        public readonly uint Va;
        public readonly byte[] Expected;

        public PatchSig(string name, uint va, string hex)
        {
            Name = name;
            Va = va;
            Expected = ParseHex(hex);
        }

        public static byte[] ParseHex(string hex)
        {
            string[] parts = hex.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            byte[] outB = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++) outB[i] = Convert.ToByte(parts[i], 16);
            return outB;
        }

        public static string ToHex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 3);
            for (int i = 0; i < b.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(b[i].ToString("x2"));
            }
            return sb.ToString();
        }
    }

    public static partial class PatchEngine
    {
        // Key IAT slots in Lord2.exe (.idata)
        internal const uint IatSleep = 0x00460384u;
        internal const uint IatLoadLibraryA = 0x0046040cu;
        internal const uint IatGetModuleHandleA = 0x00460458u;
        internal const uint IatGetProcAddress = 0x0046045cu;
        internal const uint IatCreateFontA = 0x00460374u;
        internal const uint IatTextOutA = 0x00460364u;
        internal const uint IatGetTextExtentPointA = 0x0046036cu;
        internal const uint IatEnterCriticalSection = 0x0046037cu;
        internal const uint IatLeaveCriticalSection = 0x00460438u;
        internal const uint IatTimeKillEvent = 0x00460514u;

        // Display / resolution constants
        public const int MinBattleW = BattleResolution.MinWidth;
        public const int MinBattleH = BattleResolution.MinHeight;
        public const int MaxBattleW = BattleResolution.MaxWidth;
        public const int MaxBattleH = BattleResolution.MaxHeight;

        public static bool TryParseResolution(string spec, out bool isAuto, out int width, out int height)
        {
            string key = BattleResolution.Normalize(spec, out width, out height);
            isAuto = key == "auto";
            return key != null && key != "0";
        }

        // Parses hotkey names ("F1".."F12", or empty/"none"/"off"/"0" -> disabled).
        public static bool TryParseHotkeyVk(string name, out uint vk)
        {
            int n = PatchConfig.FunctionKey(name);
            vk = n == 0 ? 0u : (uint)(0x70 + n - 1);
            return n != 0;
        }

        // Key globals in Lord2.exe
        internal const uint GMainGame = 0x0045aec8u;
        internal const uint GMap = 0x0045aeccu;
        internal const uint GStationMgr = 0x0045aed0u;
        internal const uint GThingMgr = 0x0045aed4u;
        internal const uint GMciMusic = 0x0045b084u;
        internal const uint GActiveSurface = 0x0045b0b0u;
        internal const uint GActiveMovie = 0x0045b088u;
        internal const uint GActiveWndProcCb = 0x0045b098u;
        internal const uint GInModalFreeze = 0x0045dfccu;
        internal const uint GActivePopup = 0x0045dfecu;
        internal const uint GpDSound = 0x0045dfe8u;
        internal const uint GNet = 0x0045af40u;
        internal const uint GTitleScreen = 0x0045a89cu;
        internal const uint GCurMission = 0x0045a928u;
        internal const uint GEmptyStr = 0x0045af14u;
        internal const uint GHasMsg = 0x0045af38u;
        internal const uint GEngine = 0x0045af28u;
        internal const uint GHwnd = 0x0045b0c8u;
        internal const uint GScreenSize = 0x0045b0d8u;
        internal const uint GScanlineBright = 0x0045a935u;
        internal const uint MainGameEdgeScroll = 0x0040a4e0u;
        internal const uint MainGameWndProcThunk = 0x0040cd00u;
        internal const uint TitleScreenWndProcThunk = 0x00402500u;
        internal const uint TitleScreenDtor = 0x00402330u;
        internal const uint CampaignMapCtor = 0x00406830u;
        internal const uint MainGameCtor = 0x00409090u;
        internal const uint MainGameRebuildCommandBar = 0x0040d430u;
        internal const uint MainGameClampCamera = 0x0040df20u;
        internal const uint MainGameSetStatusText = 0x0040fd40u;
        internal const uint EngineStopAllWaves = 0x00440d50u;
        internal const uint EngineStopLoopingWaves = 0x00440d90u;
        internal const uint HelpDrawPage = 0x00407a60u;
        internal const uint AudioPlayWaveFromRes = 0x00401bc0u;
        internal const uint GAudioMgr = 0x0045a8d0u;
        internal const uint StrHelpClickWav = 0x0045487cu;
        internal const uint SaveFileSave = 0x0041c100u;
        internal const uint SaveFileLoad = 0x0041c420u;
        internal const uint MissionResetVitals = 0x00415aa0u;
        internal const uint StationMgrApplyLocks = 0x00423e20u;
        internal const uint StationMgrLoadAssets = 0x00424840u;
        internal const uint AiAssignBaseGroupId = 0x0041a2c0u;
        internal const uint AiLoadDesignBlueMap = 0x0041a380u;
        internal const uint AiReloadAllBlueMaps = 0x0041a7e0u;
        internal const uint MciMusicPlay = 0x0043f340u;
        internal const uint EngineSetStateCb = 0x00440b60u;
        internal const uint GHoveredMitem = 0x0045b0b4u;
        internal const uint AviStateWndProcThunk = 0x004021c0u;
        internal const uint ExitFaceWndProcThunk = 0x00402820u;
        internal const uint CampaignMapWndProcThunk = 0x004074d0u;
        internal const uint HelpWndProcThunk = 0x004088f0u;
        internal const uint CutsceneRouterThunk = 0x00409060u;
        internal const uint GvictoryWndProcThunk = 0x004128b0u;
        // Shared RW dataPtr addresses for dual-track CD-DA BGM state machine (reset per ApplyInProcess)
        internal static uint BgmVaIsFile;
        internal static uint BgmVaDev0;
        internal static uint BgmVaDev1;
        internal static uint BgmVaCurIdx;
        internal static uint BgmVaNotifyAdv;
        internal static uint BgmVaOpenErr0;
        internal static uint BgmVaOpenErr1;
        internal static uint BgmVaPlayErr;
        internal static uint BgmVaPlayCount;
        internal static uint BgmVaStr0;
        internal static uint BgmVaStr1;
        internal static bool BgmTrack0IsWav;
        internal static bool BgmTrack1IsWav;
        internal const uint FnNew = 0x00442240u;
        internal const uint FnDelete = 0x00442230u;
        internal const uint FnSurfaceCtor = 0x00438650u;
        internal const uint FnSurfaceDtor = 0x004387e0u;

        internal static readonly PatchSig[] CoreSignatures = new[]
        {
            new PatchSig("peek_msg_fix",       0x00441b21u, "ff d6 85 c0 8d 54 24 10 0f 95 c1 52 88 0d 38 af 45 00 ff d7 8d 44 24 10 50 ff d5"),
            new PatchSig("edge_scroll_fix",    0x0040a4e0u, "53 55 56 8b 74 24 18"),
            new PatchSig("virtual_clock",      0x00442c20u, "83 ec 0c 8d 44 24 00"),
            new PatchSig("no_alttab_kill",     0x004415d9u, "0f 85 83 01 00 00"),
            new PatchSig("fix_1024x768",       0x0040cd73u, "8b 7c 24 10 8b 5c 24 10"),
            new PatchSig("hires_setmode",      0x00440822u, "8b 10 6a 10 68 00 03 00 00 68 00 04 00 00 50 ff 52 54 66 c7 05 d8 b0 45 00 00 04 66 c7 05 da b0 45 00 00 03 eb 56"),
            new PatchSig("hires_ctor_mode",    0x00409311u, "a0 29 a9 45 00"),
            new PatchSig("hires_resetbf_br",   0x0040cd56u, "74 0f 48 75 18"),
            new PatchSig("hires_ground_hook",  0x00416467u, "a0 35 a9 45 00"),
            new PatchSig("hires_render_guard", 0x0040cae3u, "8a 46 09 84 c0"),
            new PatchSig("hires_dirty_rect",   0x0040fdf0u, "51 53 55 56 57 8b f9 89 7c 24 10"),
            new PatchSig("hires_dirty_selbox", 0x0040ff70u, "51 53 55 56 57 8b f9 89 7c 24 10"),
            new PatchSig("hires_panel_clamp",  0x0040ba5au, "b9 13 00 00 00 2b c8"),
            new PatchSig("skip_avi_call",      0x00401f24u, "e8 f7 f1 ff ff 68 c0 21 40 00"),
            new PatchSig("boot_load_save_hook",0x004158e8u, "8d 4c 24 04 51 8b ce e8 ac 06 00 00"),
            new PatchSig("briefing_ctor_help", 0x004078c1u, "8b ce e8 98 01 00 00"),
            new PatchSig("help_wndproc_nav",   0x0040838bu, "8b 84 24 34 01 00 00 8b 8e 24 01 00 00"),
            new PatchSig("skip_avi_on_error",  0x0043f170u, "85 c0 75 16 68 f8 78 45 00"),
            new PatchSig("avi_rel_null_guard", 0x0043e632u, "50 e8 46 35 00 00"),
            new PatchSig("fix_cd_path",        0x00401120u, "81 ec 0c 02 00 00"),
            new PatchSig("cd_ground_map",      0x00416324u, "bf 98 4e 45 00"),
            new PatchSig("cd_ground_console",  0x0040ed0cu, "bf 98 4e 45 00"),
            new PatchSig("fix_minimap_swap",   0x004165a0u, "66 8b 47 0a 33 c9 0f af c2 33 d2 66 8b 4f 08 66 8b 55 0a 81 e6 ff ff 00 00 89 54 24 24 8b 6c 24 24 99 f7 fd 8b e8 8b c1 0f af 44 24 18 99 f7 fe 0f af c1"),
            new PatchSig("fix_ai_yclamp",      0x00414c52u, "8b 01 8b 0f 3b c8 7c 03"),
            new PatchSig("fix_luckybird_cy",   0x004203f4u, "ee 0a 00 00"),
            new PatchSig("fix_mining_tail",    0x0042f3f6u, "3b c3 7f 08 89 5e 58 e9 2e fe ff ff"),
            new PatchSig("fix_drawline",       0x0043a3b0u, "a1 b0 b0 45 00"),
            new PatchSig("fix_hud_seconds",    0x0040dc4eu, "8d 04 11 8b c8 c1 e1 04 2b c8 c1 e1 02 2b f9"),
            new PatchSig("fix_flc_skip",       0x0043b720u, "51 8b 44 24 08"),
            new PatchSig("fix_mp_cheat_block", 0x0040dfadu, "0f 85 d6 00 00 00"),
            new PatchSig("fix_mp_0x0c_1",      0x0041acdcu, "c6 44 24 25 00"),
            new PatchSig("fix_mp_0x0c_2",      0x0041ad5du, "c6 44 24 25 00"),
            new PatchSig("fix_mp_0x0c_3",      0x0042e8eeu, "c6 44 24 21 00"),
            new PatchSig("fix_mp_0x0c_4",      0x0042ed5eu, "c6 44 24 25 00"),
            new PatchSig("cp936_CreateFontA",  0x0043d130u, "ff 15 74 03 46 00"),
            new PatchSig("cp936_TextOutA",     0x0043d371u, "ff 15 64 03 46 00"),
            new PatchSig("cp936_GetTextExtA",  0x0043d242u, "ff 15 6c 03 46 00"),
            new PatchSig("cp936_MsgBoxA_1",    0x00441356u, "ff 15 d0 04 46 00"),
            new PatchSig("cp936_MsgBoxA_2",    0x004413cbu, "ff 15 d0 04 46 00"),
            new PatchSig("cp936_MsgBoxA_3",    0x0044197du, "ff 15 d0 04 46 00"),
        };

        private static readonly Dictionary<string, PatchSig> ByName = new Dictionary<string, PatchSig>(StringComparer.Ordinal);

        static PatchEngine()
        {
            foreach (var group in new[] { CoreSignatures, UiInputSignatures, MapAiSaveSignatures,
                                          SimCombatSignatures, GfxMediaSignatures, ThingNetSignatures })
                foreach (PatchSig sig in group) ByName.Add(sig.Name, sig);
        }

        private static PatchSig GetSig(string name)
        {
            return ByName[name];
        }

        #region Win32 P/Invoke (In-Process W^X only — zero cross-process APIs)
        private const uint PAGE_READWRITE = 0x04;
        private const uint PAGE_EXECUTE_READ = 0x20;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;

        private static IntPtr s_codeCavePtr = IntPtr.Zero;
        private static IntPtr s_dataCavePtr = IntPtr.Zero;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFree(IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtect(IntPtr lpAddress, UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushInstructionCache(IntPtr hProcess, IntPtr lpBaseAddress, UIntPtr dwSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetModuleHandleA(string lpModuleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr LoadLibraryA(string lpLibFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryPerformanceFrequency(out long lpFrequency);

        #endregion

        private static string TryGetShortAsciiPath(string fullPath)
        {
            if (Lord2Shared.GameResources.IsAscii(fullPath)) return fullPath;
            string shortPath = Lord2Shared.GameResources.ShortPath(fullPath);
            if (shortPath != null && Lord2Shared.GameResources.IsAscii(shortPath) && File.Exists(shortPath))
                return shortPath;
            return fullPath;
        }

        private static uint AddAnsiPathZ(Asm32 asm, string s)
        {
            if (string.IsNullOrEmpty(s)) return asm.AddAsciiZ("");
            if (Lord2Shared.GameResources.IsAscii(s)) return asm.AddAsciiZ(s);
            byte[] raw = Encoding.Default.GetBytes(s);
            byte[] z = new byte[raw.Length + 1];
            Array.Copy(raw, 0, z, 0, raw.Length);
            return asm.AddDataBytes(z);
        }

        private static byte TryReadMsnMissionIndex(string bootSaveStr, string targetGameDir)
        {
            int fromName = Lord2Shared.SaveCompatibility.MissionFromName(bootSaveStr);
            if (fromName >= 0) return (byte)fromName;
            byte fallback = 0;
            try
            {
                string fullPath = bootSaveStr;
                if (!Path.IsPathRooted(fullPath) && !string.IsNullOrEmpty(targetGameDir))
                    fullPath = Path.Combine(targetGameDir, fullPath);
                if (File.Exists(fullPath))
                {
                    using (var fs = File.OpenRead(fullPath))
                    {
                        if (fs.Length >= 0xA948 + 12)
                        {
                            byte[] hdr4 = new byte[4];
                            fs.Position = 0xA934;
                            if (fs.Read(hdr4, 0, 4) == 4)
                            {
                                uint s1Off = BitConverter.ToUInt32(hdr4, 0);
                                if (s1Off >= 0xA948 && s1Off + 9 <= fs.Length)
                                {
                                    fs.Position = s1Off + 8;
                                    int b = fs.ReadByte();
                                    if (b >= 0 && b <= 17) return (byte)b;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return fallback;
        }

        internal static uint ResolveProc(string dll, string fn)
        {
            IntPtr h = GetModuleHandleA(dll);
            if (h == IntPtr.Zero) h = LoadLibraryA(dll);
            if (h == IntPtr.Zero) throw new InvalidOperationException("LoadLibraryA failed for " + dll);
            IntPtr p = GetProcAddress(h, fn);
            if (p == IntPtr.Zero) throw new InvalidOperationException("GetProcAddress failed for " + dll + "!" + fn);
            return unchecked((uint)p.ToInt32());
        }

        private static bool VerifyAndWrite(PatchSig sig, byte[] replacement, Action<string> log)
        {
            byte[] cur = new byte[sig.Expected.Length];
            IntPtr vaPtr = (IntPtr)unchecked((int)sig.Va);
            Marshal.Copy(vaPtr, cur, 0, cur.Length);
            for (int i = 0; i < cur.Length; i++)
            {
                if (cur[i] != sig.Expected[i])
                {
                    log(string.Format("SKIP {0}: byte mismatch at 0x{1:x8} exp=[{2}] act=[{3}]", sig.Name, sig.Va, PatchSig.ToHex(sig.Expected), PatchSig.ToHex(cur)));
                    return false;
                }
            }
            return WriteBytesInProcess(sig.Va, replacement, log, sig.Name);
        }

        internal static bool WriteBytesInProcess(uint va, byte[] data, Action<string> log, string tag)
        {
            IntPtr vaPtr = (IntPtr)unchecked((int)va);
            uint oldProt;
            if (!VirtualProtect(vaPtr, (UIntPtr)data.Length, PAGE_READWRITE, out oldProt))
            {
                log(string.Format("FAIL {0}: VirtualProtect(RW) at 0x{1:x8} err={2}", tag, va, Marshal.GetLastWin32Error()));
                return false;
            }
            Marshal.Copy(data, 0, vaPtr, data.Length);
            uint dummy;
            bool restored = VirtualProtect(vaPtr, (UIntPtr)data.Length, oldProt, out dummy);
            FlushInstructionCache(GetCurrentProcess(), vaPtr, (UIntPtr)data.Length);
            if (!restored) log(string.Format("WARN {0}: VirtualProtect restore failed at 0x{1:x8} err={2}", tag, va, Marshal.GetLastWin32Error()));
            return true;
        }

        internal static byte[] MakeJmpPatch(uint fromVa, uint toVa, int totalLen)
        {
            byte[] b = new byte[totalLen];
            for (int i = 0; i < totalLen; i++) b[i] = 0x90;
            b[0] = 0xe9;
            int rel = unchecked((int)(toVa - (fromVa + 5u)));
            b[1] = (byte)(rel & 0xff);
            b[2] = (byte)((rel >> 8) & 0xff);
            b[3] = (byte)((rel >> 16) & 0xff);
            b[4] = (byte)((rel >> 24) & 0xff);
            return b;
        }

        // Keep instruction boundaries that are shared with other game paths.
        // VerifyAndWrite still checks the entire original signature.
        internal static byte[] MakeJmpWindow(PatchSig sig, uint toVa, int prefix, int suffix)
        {
            int length = sig.Expected.Length - prefix - suffix;
            if (prefix < 0 || suffix < 0 || length < 5)
                throw new ArgumentException("Invalid jump window for " + sig.Name);
            byte[] result = (byte[])sig.Expected.Clone();
            Array.Copy(MakeJmpPatch(sig.Va + (uint)prefix, toVa, length), 0, result, prefix, length);
            return result;
        }

        internal static byte[] MakeCallPatch(uint fromVa, uint toVa, int totalLen)
        {
            byte[] b = new byte[totalLen];
            for (int i = 0; i < totalLen; i++) b[i] = 0x90;
            b[0] = 0xe8;
            int rel = unchecked((int)(toVa - (fromVa + 5u)));
            b[1] = (byte)(rel & 0xff);
            b[2] = (byte)((rel >> 8) & 0xff);
            b[3] = (byte)((rel >> 16) & 0xff);
            b[4] = (byte)((rel >> 24) & 0xff);
            return b;
        }

        public static int ApplyInProcess(PatchConfig cfg, string cdDirOnDisk, string cdPrefix, string gameDir, Action<string> log)
        {
            if (s_codeCavePtr != IntPtr.Zero) return 0;

            // Strict W^X dual-region allocation:
            //   codePtr (128 KB): allocated RW -> uploaded -> flipped permanently to PAGE_EXECUTE_READ (0x20, RX)
            //   dataPtr (256 KB): allocated RW -> uploaded -> kept PAGE_READWRITE (0x04, RW, non-executable)
            const uint CodeSize = 131072;
            const uint DataSize = 262144;
            IntPtr codePtr = VirtualAlloc(IntPtr.Zero, (UIntPtr)CodeSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
            IntPtr dataPtr = VirtualAlloc(IntPtr.Zero, (UIntPtr)DataSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
            if (codePtr == IntPtr.Zero || dataPtr == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                if (codePtr != IntPtr.Zero) VirtualFree(codePtr, UIntPtr.Zero, MEM_RELEASE);
                if (dataPtr != IntPtr.Zero) VirtualFree(dataPtr, UIntPtr.Zero, MEM_RELEASE);
                throw new InvalidOperationException("VirtualAlloc (W^X dual-region) failed: err=" + err);
            }

            uint codeBase = unchecked((uint)codePtr.ToInt32());
            uint dataBase = unchecked((uint)dataPtr.ToInt32());
            var asm = new Asm32(codeBase, dataBase);
            var applied = new List<string>();
            var patchJobs = new List<Action>();

            // Resolve needed KnownDLL exports (kernel32/user32/gdi32).
            // Non-KnownDLL exports (e.g. winmm.dll!timeBeginPeriod) remain resolved inside Lord2.exe via IAT!
            uint fnGetFileAttributesA = ResolveProc("kernel32.dll", "GetFileAttributesA");
            uint fnCreateDirectoryA = ResolveProc("kernel32.dll", "CreateDirectoryA");
            uint fnFindFirstFileA = ResolveProc("kernel32.dll", "FindFirstFileA");
            uint fnFindNextFileA = ResolveProc("kernel32.dll", "FindNextFileA");
            uint fnFindClose = ResolveProc("kernel32.dll", "FindClose");
            uint fnWsprintfA = ResolveProc("user32.dll", "wsprintfA");
            uint fnQpc = ResolveProc("kernel32.dll", "QueryPerformanceCounter");
            uint fnGetCurPid = ResolveProc("kernel32.dll", "GetCurrentProcessId");
            uint fnPostMessageA = ResolveProc("user32.dll", "PostMessageA");
            uint fnGetFgWnd = ResolveProc("user32.dll", "GetForegroundWindow");
            uint fnGetWndPid = ResolveProc("user32.dll", "GetWindowThreadProcessId");
            uint fnGetAsyncKeyState = ResolveProc("user32.dll", "GetAsyncKeyState");
            uint fnGetSystemMetrics = ResolveProc("user32.dll", "GetSystemMetrics");
            uint fnSystemParamsInfoA = ResolveProc("user32.dll", "SystemParametersInfoA");
            uint fnAdjustWindowRectEx = ResolveProc("user32.dll", "AdjustWindowRectEx");
            uint fnMultiByteToWideChar = ResolveProc("kernel32.dll", "MultiByteToWideChar");
            uint fnCreateFontA = ResolveProc("gdi32.dll", "CreateFontA");
            uint fnTextOutW = ResolveProc("gdi32.dll", "TextOutW");
            uint fnTextOutA = ResolveProc("gdi32.dll", "TextOutA");
            uint fnGetTextExtentPoint32W = ResolveProc("gdi32.dll", "GetTextExtentPoint32W");
            uint fnGetTextExtentPointA = ResolveProc("gdi32.dll", "GetTextExtentPointA");
            uint fnMessageBoxW = ResolveProc("user32.dll", "MessageBoxW");

            // Embedded ASCIIZ strings (allocated in RW dataPtr)
            string targetGameDir = gameDir;
            asm.Align(4);
            uint vaStrCdDir = AddAnsiPathZ(asm, cdPrefix);
            string[] bgmPaths = ResolveExternalBgmPaths(cfg, targetGameDir, cdDirOnDisk, log);
            string bgmFileNorm = bgmPaths[0];
            string bgmFile2Norm = bgmPaths[1];
            uint vaStrBgmFile = AddAnsiPathZ(asm, bgmFileNorm);
            uint vaStrBgmFile2 = AddAnsiPathZ(asm, bgmFile2Norm);
            BgmVaStr0 = vaStrBgmFile;
            BgmVaStr1 = vaStrBgmFile2;
            BgmTrack0IsWav = bgmFileNorm.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
            BgmTrack1IsWav = bgmFile2Norm.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
            BgmVaIsFile = asm.AddDataBytes(new byte[4]);
            BgmVaDev0 = asm.AddDataBytes(new byte[4]);
            BgmVaDev1 = asm.AddDataBytes(new byte[4]);
            BgmVaCurIdx = asm.AddDataBytes(new byte[4]);
            BgmVaNotifyAdv = asm.AddDataBytes(new byte[4]);
            BgmVaOpenErr0 = asm.AddDataBytes(new byte[4]);
            BgmVaOpenErr1 = asm.AddDataBytes(new byte[4]);
            BgmVaPlayErr = asm.AddDataBytes(new byte[4]);
            BgmVaPlayCount = asm.AddDataBytes(new byte[4]);
            uint vaStrWinmm = asm.AddAsciiZ("winmm.dll");
            uint vaStrTimeBeginPeriod = asm.AddAsciiZ("timeBeginPeriod");
            uint vaStrFallbackFont = asm.AddAsciiZ(string.IsNullOrEmpty(cfg.FontFallback) ? "KaiTi" : cfg.FontFallback);

            string qsDirNorm = cfg.SaveDirectory(log);
            uint vaStrQsDir = asm.AddAsciiZ(qsDirNorm);
            uint vaStrQsPatFmt = asm.AddAsciiZ("%s\\M%02u_*.SAV");
            uint vaStrQsNameFmt = asm.AddAsciiZ("%s\\M%02u_%03u.SAV");
            uint vaStrQsOkFmt = asm.AddAsciiZ("QuickSave OK: %s");
            uint vaStrQsFailFmt = asm.AddAsciiZ("QuickSave FAILED: %s");
            uint vaStrQlOkFmt = asm.AddAsciiZ("QuickLoad OK: %s");
            uint vaStrQlFailFmt = asm.AddAsciiZ("QuickLoad FAILED (missing/invalid): %s");
            uint vaStrQlNoneFmt = asm.AddAsciiZ("QuickLoad FAILED (no save found): %s\\M%02u_*.SAV");

            int bootMode = 0; // 0=normal, 1=campaign battle, 2=save file, 3=campaign briefing (CampaignMap_Ctor)
            bool bootIsMsn = false;
            string bootSaveStr = "";
            if (!string.IsNullOrEmpty(cfg.BootSavePath))
            {
                bootMode = 2;
                bootSaveStr = cfg.BootSavePath.Trim();
                bootIsMsn = bootSaveStr.EndsWith(".MSN", StringComparison.OrdinalIgnoreCase);
            }
            else if (cfg.BootMission >= 0 && cfg.BootMission <= 17)
            {
                bootMode = cfg.MissionBriefing ? 3 : 1;
            }
            uint vaStrBootSavePath = asm.AddAsciiZ(bootSaveStr);

            uint saveVk = 0, loadVk = 0;
            bool hasSaveVk = cfg.QuickSaveEnable && TryParseHotkeyVk(cfg.QuickSaveKey, out saveVk);
            bool hasLoadVk = cfg.QuickSaveEnable && TryParseHotkeyVk(cfg.QuickLoadKey, out loadVk);
            bool enableQuickSave = cfg.QuickSaveEnable && cfg.PeekMsgFix && (hasSaveVk || hasLoadVk);
            bool enableBootJump = (bootMode != 0) && cfg.PeekMsgFix;
            if (cfg.QuickSaveEnable && !cfg.PeekMsgFix)
                log("WARN: quick_save_enable requires peek_msg_fix=1; skipping quick save/load hotkeys.");
            if (bootMode != 0 && !cfg.PeekMsgFix)
                log("WARN: boot mission/save requires peek_msg_fix=1; skipping direct boot.");
            if (hasSaveVk && hasLoadVk && saveVk == loadVk)
            {
                log("WARN: quick_save_key equals quick_load_key; disabling quick_load_key.");
                hasLoadVk = false;
                loadVk = 0;
            }
            long qpcFreqRaw;
            QueryPerformanceFrequency(out qpcFreqRaw);
            if (qpcFreqRaw < 1000 || qpcFreqRaw > uint.MaxValue)
                throw new InvalidOperationException("Unsupported QPC frequency: " + qpcFreqRaw);
            uint qpcFreq = (uint)qpcFreqRaw;

            asm.Align(8);
            uint vaTimerInitFlag = asm.AddDataBytes(new byte[4]);
            asm.Align(8);
            uint vaLastIdleQpc = asm.AddDataBytes(new byte[8]);
            uint vaLastScrollQpc = asm.AddDataBytes(new byte[8]);
            uint vaLastArrowQpc = asm.AddDataBytes(new byte[8]);
            uint vaInArrowScroll = asm.AddDataBytes(new byte[4]);
            // Lookup table indexed by (dx+1)*3 + (dy+1) -> MainGame_EdgeScroll WM_COMMAND (4..11)
            // (-1,-1)=8(UL) (-1,0)=4(L) (-1,+1)=9(DL) (0,-1)=6(U) (0,0)=0 (0,+1)=7(D) (+1,-1)=10(UR) (+1,0)=5(R) (+1,+1)=11(DR)
            uint vaArrowDirTable = asm.AddDataBytes(new byte[] { 8, 4, 9, 6, 0, 7, 10, 5, 11 });
            asm.Align(8);
            uint vaVirtInited = asm.AddDataBytes(new byte[4]);
            uint vaVirtMs = asm.AddDataBytes(new byte[4]);
            uint vaQpcRem = asm.AddDataBytes(new byte[4]);
            uint vaSpeedRem = asm.AddDataBytes(new byte[4]);
            uint vaLastVirtQpc = asm.AddDataBytes(new byte[8]);
            uint vaTmpQpc = asm.AddDataBytes(new byte[8]);
            uint vaTmpPid = asm.AddDataBytes(new byte[4]);
            asm.Align(8);
            uint vaResW = asm.AddDataBytes(new byte[4]);
            uint vaResH = asm.AddDataBytes(new byte[4]);
            uint vaForceFullDirty = asm.AddDataBytes(new byte[4]);
            uint vaWorkRect = asm.AddDataBytes(new byte[16]);
            uint vaPadRect = asm.AddDataBytes(new byte[16]);
            // Scratch variables for ground background bilinear resize
            uint vaGrSrcW = asm.AddDataBytes(new byte[4]);
            uint vaGrSrcH = asm.AddDataBytes(new byte[4]);
            uint vaGrDstW = asm.AddDataBytes(new byte[4]);
            uint vaGrDstH = asm.AddDataBytes(new byte[4]);
            uint vaGrSrcPix = asm.AddDataBytes(new byte[4]);
            uint vaGrDstPix = asm.AddDataBytes(new byte[4]);
            uint vaGrNewSurf = asm.AddDataBytes(new byte[4]);
            uint vaGrStepX = asm.AddDataBytes(new byte[4]);
            uint vaGrStepY = asm.AddDataBytes(new byte[4]);
            uint vaGrFy = asm.AddDataBytes(new byte[4]);
            uint vaGrFx = asm.AddDataBytes(new byte[4]);
            uint vaGrRowIdx = asm.AddDataBytes(new byte[4]);
            uint vaGrColIdx = asm.AddDataBytes(new byte[4]);
            uint vaGrTx = asm.AddDataBytes(new byte[4]);
            uint vaGrTy = asm.AddDataBytes(new byte[4]);
            uint vaGrItx = asm.AddDataBytes(new byte[4]);
            uint vaGrIty = asm.AddDataBytes(new byte[4]);
            uint vaGrRow0 = asm.AddDataBytes(new byte[4]);
            uint vaGrRow1 = asm.AddDataBytes(new byte[4]);
            uint vaGrP00 = asm.AddDataBytes(new byte[4]);
            uint vaGrP01 = asm.AddDataBytes(new byte[4]);
            uint vaGrP10 = asm.AddDataBytes(new byte[4]);
            uint vaGrP11 = asm.AddDataBytes(new byte[4]);
            uint vaGrDstRow = asm.AddDataBytes(new byte[4]);
            byte resolvedBootMissionByte = 0;
            if (bootMode == 1 || bootMode == 3)
            {
                resolvedBootMissionByte = (byte)cfg.BootMission;
            }
            else if (bootMode == 2 && bootIsMsn && cfg.FixSaveloadState)
            {
                resolvedBootMissionByte = TryReadMsnMissionIndex(bootSaveStr, targetGameDir);
            }

            asm.Align(4);
            uint vaBootMode = asm.AddDataBytes(new byte[] { (byte)(enableBootJump ? bootMode : 0), 0, 0, 0 });
            uint vaBootMissionIdx = asm.AddDataBytes(new byte[] { resolvedBootMissionByte, 0, 0, 0 });
            uint vaUseBootSave = asm.AddDataBytes(new byte[4]);
            uint vaBootIsMsn = asm.AddDataBytes(new byte[] { (byte)(bootIsMsn ? 1 : 0), 0, 0, 0 });
            // Buffers for mission-numbered non-overwriting quick saves (Mxx_NNN.SAV)
            uint vaQsWorkPath = asm.AddDataBytes(new byte[260]);
            uint vaQsLastPath = asm.AddDataBytes(new byte[260]);
            uint vaQsLastMission = asm.AddDataBytes(new byte[] { 0xff, 0, 0, 0 });
            uint vaQsStatusBuf = asm.AddDataBytes(new byte[320]);
            uint vaQsFindData = asm.AddDataBytes(new byte[320]);

            bool resAuto;
            int resCfgW, resCfgH;
            bool useCustomRes = TryParseResolution(cfg.Resolution, out resAuto, out resCfgW, out resCfgH);
            log(string.Format("Resolution config: raw=\"{0}\" -> enabled={1} auto={2} size={3}x{4}",
                cfg.Resolution ?? "", useCustomRes, resAuto, resCfgW, resCfgH));

            int idleTickMs = Math.Max(1, Math.Min(100, cfg.IdleTickMs));
            int scrollMaxStep = Math.Max(1, Math.Min(40, cfg.ScrollMaxStep));
            int scrollIntervalMs = Math.Max(1, Math.Min(200, cfg.ScrollIntervalMs));
            int arrowStep = cfg.ArrowScrollStep > 0 ? Math.Max(1, Math.Min(40, cfg.ArrowScrollStep)) : scrollMaxStep;
            int maxDtMs = Math.Max(1, Math.Min(500, cfg.MaxDtMs));
            double clampedSpeed = Math.Max(0.25, Math.Min(4.0, cfg.GameSpeed));
            int speedMilli = (int)Math.Round(clampedSpeed * 1000.0);
            int effectiveIdleMs = idleTickMs;
            if (cfg.FixFpsPhysics && cfg.VirtualClock && clampedSpeed < 1.0)
            {
                effectiveIdleMs = Math.Min(200, Math.Max(idleTickMs, (int)Math.Ceiling(Math.Max(16, idleTickMs) / clampedSpeed)));
            }
            uint idleTicks = (uint)((ulong)qpcFreq * (ulong)effectiveIdleMs / 1000UL);
            uint scrollTicks = (uint)((ulong)qpcFreq * (ulong)scrollIntervalMs / 1000UL);
            uint maxDtTicks = (uint)((ulong)qpcFreq * (ulong)maxDtMs / 1000UL);
            // Decide on launcher side whether 楷体_GB2312 is installed (skip face swap if present!)
            bool hasKaiTiGb2312 = IsFontInstalled("楷体_GB2312");
            log(string.Format("Font check: 楷体_GB2312 installed={0}, fallback={1}; QPC={2}Hz speed={3}x({4}) maxDt={5}ms unfocusPause={6}",
                hasKaiTiGb2312, cfg.FontFallback, qpcFreq, clampedSpeed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                speedMilli, maxDtMs, cfg.PauseOnUnfocus));

            bool enableArrowScroll = cfg.ArrowKeyScroll && cfg.PeekMsgFix;
            bool enableKbSkipOnly = cfg.KeyboardSkipOnly && cfg.PeekMsgFix;
            if (cfg.ArrowKeyScroll && !cfg.PeekMsgFix)
                log("WARN: arrow_key_scroll requires peek_msg_fix=1; skipping arrow_key_scroll.");
            if (cfg.KeyboardSkipOnly && !cfg.PeekMsgFix)
                log("WARN: keyboard_skip_only requires peek_msg_fix=1; skipping keyboard_skip_only.");
            if (enableKbSkipOnly)
                applied.Add("keyboard_skip_only(7screens)");

            // 1a. arrow_key_scroll helper (called from peek_msg_fix on real-msg & idle paths)
            uint vaArrowFn = 0;
            if (enableArrowScroll)
            {
                asm.Align(16);
                vaArrowFn = asm.Label("arrow_key_scroll");
                EmitArrowKeyScroll(asm, fnQpc, fnGetFgWnd, fnGetAsyncKeyState,
                    GHwnd, GActiveMovie, GInModalFreeze, GActiveWndProcCb, MainGameWndProcThunk, GMainGame,
                    MainGameEdgeScroll, scrollTicks, arrowStep,
                    vaLastArrowQpc, vaLastScrollQpc, vaTmpQpc, vaInArrowScroll, vaArrowDirTable);
                applied.Add("arrow_key_scroll(step=" + arrowStep + ",dt=" + scrollIntervalMs + "ms,qpc)");
            }

            // Shared post-load state synchronization helper (defined in PatchFixes_MapAiSave.cs)
            uint vaPostLoadCleanup = EmitSaveLoadCleanupHelper(asm, cfg);

            // 1a2. boot_jump helper (one-shot direct launch into Mission N or personal save)
            uint vaBootFn = 0;
            if (enableBootJump)
            {
                asm.Align(16);
                vaBootFn = asm.Label("boot_jump");
                EmitBootJumpHelper(asm, vaBootMode, vaBootMissionIdx, vaUseBootSave, vaBootIsMsn, cfg.FixSaveloadState);
                applied.Add(bootMode == 1
                    ? ("boot_mission(" + (cfg.BootMission + 1) + "/" + cfg.BootMission + ".msn)")
                    : bootMode == 3
                        ? ("boot_mission_briefing(" + (cfg.BootMission + 1) + "/" + cfg.BootMission + ".msn)")
                        : ("boot_save(" + Path.GetFileName(bootSaveStr) + ")"));
            }

            // 1a3. quick_save / quick_load action helpers (isolated dir, Mxx_NNN.SAV, never overwrites, never touches 0..9.SAV)
            uint vaFindMaxSeqFn = 0;
            uint vaQuickSaveFn = 0;
            uint vaQuickLoadFn = 0;
            if (enableQuickSave)
            {
                asm.Align(16);
                vaFindMaxSeqFn = asm.Label("find_max_mission_seq");
                EmitFindMaxMissionSeq(asm, fnWsprintfA, fnFindFirstFileA, fnFindNextFileA, fnFindClose,
                    vaStrQsDir, vaStrQsPatFmt, vaQsWorkPath, vaQsFindData);
                if (hasSaveVk)
                {
                    asm.Align(16);
                    vaQuickSaveFn = asm.Label("quick_save_action");
                    EmitQuickSaveAction(asm, fnCreateDirectoryA, fnGetFileAttributesA, fnWsprintfA, vaFindMaxSeqFn,
                        vaStrQsDir, vaStrQsNameFmt, vaQsWorkPath, vaQsLastPath, vaQsLastMission, vaQsStatusBuf,
                        vaStrQsOkFmt, vaStrQsFailFmt);
                }
                if (hasLoadVk)
                {
                    // F9 can discover saves written by older patch builds without
                    // going through the launcher. Check the chosen file as well.
                    s_checkQuickLoad = delegate(IntPtr buffer)
                    {
                        try
                        {
                            string name = Marshal.PtrToStringAnsi(buffer);
                            string staged = Lord2Shared.SaveCompatibility.StageForBoot(targetGameDir, name, log);
                            byte[] bytes = Encoding.ASCII.GetBytes(staged + "\0");
                            if (bytes.Length > 260) return 0;
                            Marshal.Copy(bytes, 0, buffer, bytes.Length);
                            if (log != null) log("QuickLoad validated: " + staged);
                            return 1;
                        }
                        catch (Exception ex)
                        {
                            if (log != null) log("QuickLoad refused: " + ex.Message);
                            return 0;
                        }
                    };
                    asm.Align(16);
                    vaQuickLoadFn = asm.Label("quick_load_action");
                    EmitQuickLoadAction(asm, fnGetFileAttributesA, fnWsprintfA, vaFindMaxSeqFn,
                        vaStrQsDir, vaStrQsNameFmt, vaQsWorkPath, vaQsLastPath, vaQsLastMission, vaQsStatusBuf,
                        vaStrQlOkFmt, vaStrQlFailFmt, vaStrQlNoneFmt, vaPostLoadCleanup, cfg.FixSaveloadState);
                }
                string qsDesc = (hasSaveVk ? cfg.QuickSaveKey.ToUpperInvariant() : "off") + "/" +
                                (hasLoadVk ? cfg.QuickLoadKey.ToUpperInvariant() : "off");
                applied.Add("quick_save(" + qsDesc + "->" + qsDirNorm + "\\Mxx_NNN.SAV)");
            }

            // 1. peek_msg_fix (0x00441b21, 27 B)
            // Lord2.exe has ZERO SetTimer calls — Briefing/CampaignMap scroll & MainGame_SimTick run inside WndProc
            // even when PeekMessageA==0 (g_HasMsg=0). Call timeBeginPeriod(1) once inside Lord2.exe, dispatch real
            // messages (sleeping 1ms on WM_COMMAND 4..11 edge-scroll floods), and when idle invoke WndProc(hWnd,0,0,0)
            // paced by real QPC to idle_tick_ms (~60 Hz) so animations & sim stay smooth with low CPU and zero stale messages.
            if (cfg.PeekMsgFix)
            {
                asm.Align(16);
                uint entry = asm.Label("peek_msg_fix");
                asm.B(0x80, 0x3d); asm.U32(vaTimerInitFlag); asm.B(0x00);
                asm.Jne("peek_go");
                asm.B(0xc6, 0x05); asm.U32(vaTimerInitFlag); asm.B(0x01);
                // Resolve winmm.dll!timeBeginPeriod(1) inside Lord2.exe via IAT (winmm.dll is NOT a KnownDLL!)
                asm.B(0x68); asm.U32(vaStrWinmm);
                asm.B(0xff, 0x15); asm.U32(IatGetModuleHandleA);
                asm.B(0x85, 0xc0); asm.Jne("peek_have_winmm");
                asm.B(0x68); asm.U32(vaStrWinmm);
                asm.B(0xff, 0x15); asm.U32(IatLoadLibraryA);
                asm.B(0x85, 0xc0); asm.Je("peek_go");
                asm.Label("peek_have_winmm");
                asm.B(0x68); asm.U32(vaStrTimeBeginPeriod);
                asm.B(0x50);
                asm.B(0xff, 0x15); asm.U32(IatGetProcAddress);
                asm.B(0x85, 0xc0); asm.Je("peek_go");
                asm.B(0x6a, 0x01, 0xff, 0xd0);

                asm.Label("peek_go");
                asm.B(0xff, 0xd6);                               // call esi (PeekMessageA)
                asm.B(0x85, 0xc0, 0x0f, 0x95, 0xc1, 0x88, 0x0d); asm.U32(GHasMsg);
                asm.B(0x85, 0xc0); asm.Je("peek_idle");
                if (enableQuickSave)
                {
                    // Intercept quick-save / quick-load hotkeys BEFORE DispatchMessageA so Lord2's 0x61..0x7a
                    // control-group handler never sees them as bogus group keys.
                    EmitQuickSaveMsgIntercept(asm, fnGetFgWnd, fnGetAsyncKeyState,
                        saveVk, loadVk, vaQuickSaveFn, vaQuickLoadFn, "peek_dispatch", "peek_done");
                    asm.Label("peek_dispatch");
                }
                if (enableKbSkipOnly)
                {
                    // Block mouse-click skipping on AVI/Intro/Exit/Briefing/Help(blank)/Victory/Score screens
                    // and map Space/Enter(/Esc on Victory & Score) to advance them.
                    EmitKeyboardSkipOnlyIntercept(asm, "peek_real_dispatch", "peek_done");
                    asm.Label("peek_real_dispatch");
                }
                asm.B(0x8d, 0x54, 0x24, 0x10, 0x52, 0xff, 0xd7); // TranslateMessage
                asm.B(0x8d, 0x44, 0x24, 0x10, 0x50, 0xff, 0xd5); // DispatchMessageA
                if (enableBootJump)
                {
                    asm.CallAbs(vaBootFn);
                }
                if (enableArrowScroll)
                {
                    asm.CallAbs(vaArrowFn);
                }
                // Yield 1ms on self-feeding WM_COMMAND 4..11 edge-scroll floods
                asm.B(0x81, 0x7c, 0x24, 0x14); asm.U32(0x111);
                asm.Jne("peek_done");
                asm.B(0x8b, 0x44, 0x24, 0x18);
                asm.B(0x83, 0xf8, 0x04); asm.Jb("peek_done");
                asm.B(0x83, 0xf8, 0x0b); asm.Ja("peek_done");
                asm.B(0x6a, 0x01, 0xff, 0x15); asm.U32(IatSleep);
                asm.JmpAbs(0x00441b3cu);

                asm.Label("peek_idle");
                // WinMain's original PeekMessageA filters on g_hWnd, so poll thread-level WM_QUIT (hwnd==NULL) separately.
                asm.B(0x6a, 0x01, 0x6a, 0x12, 0x6a, 0x12, 0x6a, 0x00); // PM_REMOVE, WM_QUIT, WM_QUIT, hWnd=NULL
                asm.B(0x8d, 0x44, 0x24, 0x20, 0x50);                   // lea eax, [esp+0x10+0x10] (&msg); push eax
                asm.B(0xff, 0xd6);                                     // call esi (PeekMessageA)
                asm.B(0x85, 0xc0);
                asm.Je("peek_no_quit");
                asm.B(0xc6, 0x05); asm.U32(0x0045af37u); asm.B(0x01);  // g_QuitFlag = 1
                asm.Jmp("peek_done");
                asm.Label("peek_no_quit");
                // While Cinepak AVI is playing, don't inject idle WndProc ticks or sleep
                asm.B(0x83, 0x3d); asm.U32(GActiveMovie); asm.B(0x00);
                asm.Jne("peek_done");
                if (enableBootJump)
                {
                    asm.CallAbs(vaBootFn);
                }
                if (enableArrowScroll)
                {
                    // If an arrow key triggered a scroll step, render immediately on peek_tick (0-frame lag)
                    asm.CallAbs(vaArrowFn);
                    asm.B(0x85, 0xc0);
                    asm.Jne("peek_tick_now");
                }
                // Real QPC check: nowQpc - lastIdleQpc >= idleTicks?
                asm.B(0x68); asm.U32(vaTmpQpc);
                asm.B(0xb8); asm.U32(fnQpc); asm.B(0xff, 0xd0);
                asm.Label("peek_tick_cmp");
                asm.B(0xa1); asm.U32(vaTmpQpc);
                asm.B(0x8b, 0x15); asm.U32(vaTmpQpc + 4);
                asm.B(0x2b, 0x05); asm.U32(vaLastIdleQpc);
                asm.B(0x1b, 0x15); asm.U32(vaLastIdleQpc + 4);
                asm.B(0x85, 0xd2); asm.Jne("peek_tick");
                asm.B(0x3d); asm.U32(idleTicks);
                asm.Jae("peek_tick");
                asm.B(0x6a, 0x01, 0xff, 0x15); asm.U32(IatSleep);
                asm.JmpAbs(0x00441b3cu);

                asm.Label("peek_tick_now");
                asm.B(0x68); asm.U32(vaTmpQpc);
                asm.B(0xb8); asm.U32(fnQpc); asm.B(0xff, 0xd0);
                asm.Label("peek_tick");
                asm.B(0xa1); asm.U32(vaTmpQpc);
                asm.B(0xa3); asm.U32(vaLastIdleQpc);
                asm.B(0xa1); asm.U32(vaTmpQpc + 4);
                asm.B(0xa3); asm.U32(vaLastIdleQpc + 4);
                // Call WndProc(g_hWnd, WM_NULL=0, 0, 0) with g_HasMsg==0 (zero stale messages!)
                asm.B(0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00);
                asm.B(0xff, 0x35); asm.U32(GHwnd);
                asm.CallAbs(0x004413e0u);
                asm.Label("peek_done");
                asm.JmpAbs(0x00441b3cu);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("peek_msg_fix"), MakeJmpPatch(0x00441b21u, entry, 27), log))
                        applied.Add("peek_msg_fix(idle=" + idleTickMs + "ms,qpc)");
                });
            }

            // 1b. edge_scroll_fix (MainGame_EdgeScroll @ 0x0040a4e0, 7 B)
            // Uses REAL QPC time so scrolling stays responsive regardless of game_speed!
            if (cfg.EdgeScrollFix)
            {
                asm.Align(16);
                uint esEntry = asm.Label("edge_scroll_fix");
                asm.B(0x81, 0x7c, 0x24, 0x08); asm.U32(0x111);   // cmp [esp+8], WM_COMMAND
                asm.Jne("es_orig");
                asm.B(0x8b, 0x44, 0x24, 0x0c);                   // eax = cmd ([esp+12])
                asm.B(0x83, 0xf8, 0x04); asm.Jb("es_orig");
                asm.B(0x83, 0xf8, 0x0b); asm.Ja("es_orig");
                // Synthetic arrow-key calls are already QPC-paced and fixed-stepped; skip clamp/cooldown.
                asm.B(0x80, 0x3d); asm.U32(vaInArrowScroll); asm.B(0x00);
                asm.Jne("es_orig");
                asm.B(0x51);                                     // save this (ecx)
                asm.B(0x68); asm.U32(vaTmpQpc);
                asm.B(0xb8); asm.U32(fnQpc); asm.B(0xff, 0xd0);
                asm.B(0x59);                                     // restore this (ecx)
                asm.B(0xa1); asm.U32(vaTmpQpc);
                asm.B(0x8b, 0x15); asm.U32(vaTmpQpc + 4);
                asm.B(0x2b, 0x05); asm.U32(vaLastScrollQpc);
                asm.B(0x1b, 0x15); asm.U32(vaLastScrollQpc + 4);
                asm.B(0x85, 0xd2); asm.Jne("es_allow");
                asm.B(0x3d); asm.U32(scrollTicks);
                asm.Jae("es_allow");
                asm.B(0xc2, 0x10, 0x00);                         // ret 0x10 (cooldown active)
                asm.Label("es_allow");
                asm.B(0xa1); asm.U32(vaTmpQpc);
                asm.B(0xa3); asm.U32(vaLastScrollQpc);
                asm.B(0xa1); asm.U32(vaTmpQpc + 4);
                asm.B(0xa3); asm.U32(vaLastScrollQpc + 4);
                asm.B(0x81, 0x79, 0x18); asm.U32((uint)scrollMaxStep);
                asm.Jle("es_orig");
                asm.B(0xc7, 0x41, 0x18); asm.U32((uint)scrollMaxStep);
                asm.Label("es_orig");
                asm.B(0x53, 0x55, 0x56, 0x8b, 0x74, 0x24, 0x18); // original 7 B
                asm.JmpAbs(0x0040a4e7u);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("edge_scroll_fix"), MakeJmpPatch(0x0040a4e0u, esEntry, 7), log))
                        applied.Add("edge_scroll_fix(step=" + scrollMaxStep + ",dt=" + scrollIntervalMs + "ms,qpc)");
                });
            }

            // 1c. virtual_clock (FUN_00442c20, 7 B) — monotonic QPC + max_dt_ms clamp + unfocus auto-pause + game_speed
            if (cfg.VirtualClock)
            {
                asm.Align(16);
                uint vcEntry = asm.Label("virtual_clock");
                EmitVirtualClock(asm, fnQpc, fnGetFgWnd, fnGetWndPid, fnGetCurPid,
                    GHwnd, GActiveMovie, qpcFreq, maxDtMs, maxDtTicks,
                    cfg.PauseOnUnfocus, speedMilli,
                    vaVirtInited, vaLastVirtQpc, vaTmpQpc, vaTmpPid, vaQpcRem, vaSpeedRem, vaVirtMs, true);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("virtual_clock"), MakeJmpPatch(0x00442c20u, vcEntry, 7), log))
                        applied.Add(string.Format("virtual_clock(maxDt={0}ms,unfocus={1},speed={2}x)",
                            maxDtMs, cfg.PauseOnUnfocus ? 1 : 0, clampedSpeed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
                });
            }

            // 2. no_alttab_kill (0x004415d9, 6 B inline)
            if (cfg.NoAltTabKill)
            {
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("no_alttab_kill"), new byte[] { 0xe9, 0x84, 0x01, 0x00, 0x00, 0x90 }, log))
                        applied.Add("no_alttab_kill");
                });
            }

            // 3. fix_1024x768 & custom high-resolution battlefield support
            bool needDirtyGuards = useCustomRes || cfg.Fix1024x768;
            uint vaRenderGuard = 0, vaDirtyRectGuard = 0, vaDirtySelGuard = 0;
            if (needDirtyGuards)
            {
                asm.Align(16);
                vaRenderGuard = asm.Label("hires_render_guard");
                // Replaces 0x0040cae3 (5 B: mov al, [esi+9]; test al, al)
                asm.B(0x8a, 0x46, 0x09);                 // mov al, [esi+9]
                asm.B(0x84, 0xc0);                       // test al, al
                asm.Je("hrg_zero");
                asm.B(0x80, 0x3d); asm.U32(vaForceFullDirty); asm.B(0x00);
                asm.Je("hrg_nonzero");
                asm.B(0xc6, 0x46, 0x09, 0x01);           // mov byte [esi+9], 1
                asm.Label("hrg_nonzero");
                asm.B(0xb0, 0x01, 0x84, 0xc0);           // mov al, 1; test al, al (ZF=0)
                asm.JmpAbs(0x0040cae8u);
                asm.Label("hrg_zero");
                asm.B(0x32, 0xc0, 0x84, 0xc0);           // xor al, al; test al, al (ZF=1)
                asm.JmpAbs(0x0040cae8u);

                asm.Align(16);
                vaDirtyRectGuard = asm.Label("hires_dirty_rect");
                EmitMarkDirtyGuard(asm, vaForceFullDirty, 0x0040fdfbu);

                asm.Align(16);
                vaDirtySelGuard = asm.Label("hires_dirty_selbox");
                EmitMarkDirtyGuard(asm, vaForceFullDirty, 0x0040ff7bu);
            }

            if (useCustomRes)
            {
                asm.Align(16);
                uint vaSetMode = asm.Label("hires_setmode");
                EmitHiResSetDisplayMode(asm, resAuto, resCfgW, resCfgH, cfg.Windowed != 0,
                    fnGetSystemMetrics, fnSystemParamsInfoA, fnAdjustWindowRectEx,
                    GScreenSize, vaResW, vaResH, vaForceFullDirty, vaWorkRect, vaPadRect);

                asm.Align(16);
                uint vaResetBf = asm.Label("hires_resetbf");
                // Read resolved battle size from vaResW/vaResH (fallback 1024x768 if unset)
                asm.B(0x8b, 0x1d); asm.U32(vaResW);      // mov ebx, [vaResW]
                asm.B(0x8b, 0x3d); asm.U32(vaResH);      // mov edi, [vaResH]
                asm.B(0x85, 0xdb); asm.Jne("hrbf_ok");
                asm.B(0xbb); asm.U32(1024);
                asm.B(0xbf); asm.U32(768);
                asm.Label("hrbf_ok");
                asm.JmpAbs(0x0040cd7bu);

                asm.Align(16);
                uint vaGroundResize = asm.Label("hires_ground_resize");
                EmitGroundResizeCave(asm, GScreenSize, GEngine, GScanlineBright,
                    FnNew, FnDelete, FnSurfaceCtor, FnSurfaceDtor,
                    vaGrSrcW, vaGrSrcH, vaGrDstW, vaGrDstH, vaGrSrcPix, vaGrDstPix, vaGrNewSurf,
                    vaGrStepX, vaGrStepY, vaGrFy, vaGrFx, vaGrRowIdx, vaGrColIdx,
                    vaGrTx, vaGrTy, vaGrItx, vaGrIty, vaGrRow0, vaGrRow1,
                    vaGrP00, vaGrP01, vaGrP10, vaGrP11, vaGrDstRow);

                asm.Align(16);
                uint vaPanelClamp = asm.Label("hires_panel_clamp");
                // Replaces 0x0040ba5a (7 B: mov ecx, 19; sub ecx, eax). Page 0 has 20 slots, Page 1 has 19 slots.
                asm.B(0xb9); asm.U32(cfg.FixHiresPanelHit ? 20u : 19u);
                if (cfg.FixHiresPanelHit)
                {
                    asm.B(0x80, 0xbe, 0x84, 0x09, 0x00, 0x00, 0x00); // cmp byte [esi+0x984], 0
                    asm.Je("hpc_tot");
                    asm.B(0x49);                                     // dec ecx -> 19 for page 1
                    asm.Label("hpc_tot");
                }
                asm.B(0x2b, 0xc8);                       // sub ecx, eax
                asm.B(0x85, 0xc9);                       // test ecx, ecx
                asm.Jge("hpc_ok");
                asm.B(0x33, 0xc9);                       // xor ecx, ecx
                asm.Label("hpc_ok");
                asm.JmpAbs(0x0040ba61u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("hires_setmode"), MakeJmpPatch(0x00440822u, vaSetMode, 38), log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_ctor_mode"), new byte[] { 0xb0, 0x02, 0x90, 0x90, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("fix_1024x768"), MakeJmpPatch(0x0040cd73u, vaResetBf, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_resetbf_br"), new byte[] { 0xeb, 0x1b, 0x90, 0xeb, 0x18 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_ground_hook"), MakeJmpPatch(0x00416467u, vaGroundResize, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_render_guard"), MakeJmpPatch(0x0040cae3u, vaRenderGuard, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_dirty_rect"), MakeJmpPatch(0x0040fdf0u, vaDirtyRectGuard, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_dirty_selbox"), MakeJmpPatch(0x0040ff70u, vaDirtySelGuard, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("hires_panel_clamp"), MakeJmpPatch(0x0040ba5au, vaPanelClamp, 7), log)) ok++;
                    string desc = resAuto ? "auto" : (resCfgW + "x" + resCfgH);
                    if (ok == 9) applied.Add("high_res(" + desc + ",9/9)");
                    else log("WARN: high_res partial=" + ok + "/9");
                });
            }
            else
            {
                if (cfg.Fix1024x768)
                {
                    asm.Align(16);
                    uint entry = asm.Label("fix_1024x768");
                    // 1024 and 768 are not multiples of 40px, so force full-frame dirty=1 to prevent stale 24x8px strips (GFX-11).
                    asm.B(0xc6, 0x05); asm.U32(vaForceFullDirty); asm.B(0x01);
                    asm.B(0xbb); asm.U32(1024); // mov ebx, 1024
                    asm.B(0xbf); asm.U32(768);  // mov edi, 768
                    asm.JmpAbs(0x0040cd7bu);

                    // Also resize 1000x1000 G*.BMP ground surface when 1024x768 mode is active!
                    asm.Align(16);
                    uint vaGroundResize1024 = asm.Label("fix_1024_ground_resize");
                    EmitGroundResizeCave(asm, GScreenSize, GEngine, GScanlineBright,
                        FnNew, FnDelete, FnSurfaceCtor, FnSurfaceDtor,
                        vaGrSrcW, vaGrSrcH, vaGrDstW, vaGrDstH, vaGrSrcPix, vaGrDstPix, vaGrNewSurf,
                        vaGrStepX, vaGrStepY, vaGrFy, vaGrFx, vaGrRowIdx, vaGrColIdx,
                        vaGrTx, vaGrTy, vaGrItx, vaGrIty, vaGrRow0, vaGrRow1,
                        vaGrP00, vaGrP01, vaGrP10, vaGrP11, vaGrDstRow);

                    patchJobs.Add(() =>
                    {
                        int ok = 0;
                        if (VerifyAndWrite(GetSig("fix_1024x768"), MakeJmpPatch(0x0040cd73u, entry, 8), log)) ok++;
                        if (VerifyAndWrite(GetSig("hires_ground_hook"), MakeJmpPatch(0x00416467u, vaGroundResize1024, 5), log)) ok++;
                        if (VerifyAndWrite(GetSig("hires_render_guard"), MakeJmpPatch(0x0040cae3u, vaRenderGuard, 5), log)) ok++;
                        if (VerifyAndWrite(GetSig("hires_dirty_rect"), MakeJmpPatch(0x0040fdf0u, vaDirtyRectGuard, 11), log)) ok++;
                        if (VerifyAndWrite(GetSig("hires_dirty_selbox"), MakeJmpPatch(0x0040ff70u, vaDirtySelGuard, 11), log)) ok++;
                        if (ok == 5) applied.Add("fix_1024x768(5/5)");
                        else log("WARN: fix_1024x768 partial=" + ok + "/5");
                    });
                }
                if (cfg.FixHiresPanelHit)
                {
                    asm.Align(16);
                    uint vaPanelClampStd = asm.Label("std_panel_clamp");
                    asm.B(0xb9); asm.U32(20u);
                    asm.B(0x80, 0xbe, 0x84, 0x09, 0x00, 0x00, 0x00); // cmp byte [esi+0x984], 0
                    asm.Je("spc_tot");
                    asm.B(0x49);                                     // dec ecx -> 19 for page 1
                    asm.Label("spc_tot");
                    asm.B(0x2b, 0xc8);
                    asm.B(0x85, 0xc9);
                    asm.Jge("spc_ok");
                    asm.B(0x33, 0xc9);
                    asm.Label("spc_ok");
                    asm.JmpAbs(0x0040ba61u);
                    patchJobs.Add(() =>
                    {
                        if (VerifyAndWrite(GetSig("hires_panel_clamp"), MakeJmpPatch(0x0040ba5au, vaPanelClampStd, 7), log))
                            applied.Add("fix_panel_scroll_20");
                    });
                }
            }

            // 4. fix_cd_path (0x00401120, 6 B) - __fastcall int(void* this = ecx)
            if (cfg.FixCdPath)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_cd_path");
                // GameResources already selected and validated the location.
                // Copy only that prefix to this->cdRoot, including the NUL.
                asm.B(0x56, 0x57);                         // push esi, edi
                asm.B(0xbe); asm.U32(vaStrCdDir);          // mov esi, cdPrefix
                asm.B(0x8d, 0x79, 0x69);                   // lea edi, [ecx+0x69]
                asm.Label("cd_cp");
                asm.B(0x8a, 0x06, 0x88, 0x07, 0x46, 0x47, 0x84, 0xc0);
                asm.Jne("cd_cp");
                asm.B(0x5f, 0x5e);                         // pop edi, esi
                asm.B(0xb8); asm.U32(1);                   // mov eax, 1
                asm.B(0xc3);                               // ret

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_cd_path"), MakeJmpPatch(0x00401120u, entry, 6), log))
                        applied.Add("fix_cd_path");
                });

                // ResFile_Open treats a dot anywhere in a path as an extension.
                // For dotted directories, supply the full archive name at the
                // two Ground lookups without changing other archive handling.
                if (cdPrefix.IndexOf('.') >= 0)
                {
                    byte[] loadGround = new byte[5];
                    loadGround[0] = 0xbf; // mov edi, "Ground.RES"
                    BitConverter.GetBytes(asm.AddAsciiZ("Ground.RES")).CopyTo(loadGround, 1);
                    patchJobs.Add(() =>
                    {
                        bool map = VerifyAndWrite(GetSig("cd_ground_map"), loadGround, log);
                        bool console = VerifyAndWrite(GetSig("cd_ground_console"), loadGround, log);
                        if (map && console) applied.Add("cd_ground_ext(2/2)");
                    });
                }
            }

            // 5a. skip_avi (0x00401f24, 5 B call -> cave) — also forced on direct mission/save boot
            if (cfg.SkipAvi || enableBootJump)
            {
                asm.Align(16);
                uint entry = asm.Label("skip_avi");
                asm.CallAbs(0x00401120u); // still run CheckGameCD (hooked by fix_cd_path)
                asm.B(0x68); asm.U32(AviStateWndProcThunk);
                asm.B(0xb9); asm.U32(GEngine);
                asm.CallAbs(EngineSetStateCb);
                asm.B(0xc6, 0x83); asm.U32(0x104); asm.B(0x01); // [ebx+0x104] = 1
                // PostMessageA(g_hWnd, 0x111, 0x0d, 0)
                asm.B(0x6a, 0x00, 0x6a, 0x0d, 0x68); asm.U32(0x111);
                asm.B(0xff, 0x35); asm.U32(GHwnd);
                asm.B(0xb8); asm.U32(fnPostMessageA); asm.B(0xff, 0xd0);
                asm.JmpAbs(0x00401f9au); // pop edi; pop esi; [ebx+0x104]=1; mov eax,ebx; epilogue
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("skip_avi_call"), MakeJmpPatch(0x00401f24u, entry, 5), log))
                        applied.Add(cfg.SkipAvi ? "skip_avi" : "skip_avi(boot)");
                });
            }
            // 5b. skip_avi_on_error (0x0043f16d, 9 B inside Movie_Ctor after AviPlayer_Open)
            else if (cfg.SkipAviOnError)
            {
                asm.Align(16);
                uint entry = asm.Label("skip_avi_on_error");
                asm.B(0x85, 0xc0); // test eax, eax
                asm.Jne("avi_open_ok");
                // Set movie valid=0, post WM_COMMAND(0x0d) so AviState cleanly transitions instead of Error_LogAndExit
                asm.B(0xc6, 0x46, 0x0c, 0x00); // mov byte [esi+0x0c], 0
                asm.B(0x6a, 0x00, 0x6a, 0x0d, 0x68); asm.U32(0x111);
                asm.B(0xff, 0x35); asm.U32(GHwnd);
                asm.B(0xb8); asm.U32(fnPostMessageA); asm.B(0xff, 0xd0);
                // Jump cleanly to Movie_Ctor epilogue at 0x0043f1c9 (preserving [esi+0x0c] = 0!)
                asm.B(0x8b, 0x4c, 0x24, 0x08);                         // mov ecx, [esp+0x08]
                asm.B(0x8b, 0xc6);                                     // mov eax, esi
                asm.B(0x64, 0x89, 0x0d); asm.U32(0);                   // mov fs:[0], ecx
                asm.B(0x5e, 0x83, 0xc4, 0x10, 0xc2, 0x1c, 0x00);       // pop esi; add esp, 0x10; ret 0x1c
                asm.Label("avi_open_ok");
                asm.JmpAbs(0x0043f18au);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("skip_avi_on_error"), MakeJmpPatch(0x0043f170u, entry, 9), log))
                        applied.Add("skip_avi_on_error");
                });
            }

            // 5c. Guard AVIStreamRelease(NULL) in AviPlayer_CloseStreams (0x0043e632, 6 B)
            if (cfg.SkipAviOnError || cfg.SkipAvi)
            {
                asm.Align(16);
                uint entryRel = asm.Label("avi_rel_null_guard");
                asm.B(0x85, 0xc0); // test eax, eax
                asm.Je("avi_rel_skip");
                asm.B(0x50);       // push eax
                asm.CallAbs(0x00441b7eu); // AVIStreamRelease
                asm.Label("avi_rel_skip");
                asm.JmpAbs(0x0043e638u);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("avi_rel_null_guard"), MakeJmpPatch(0x0043e632u, entryRel, 6), log))
                        applied.Add("avi_rel_null_guard");
                });
            }

            // 5d. boot_load_save_hook (0x004158e8, 12 B inside Mission_InitMapByMode case 2)
            if ((enableBootJump && bootMode == 2) || cfg.FixSaveloadState)
            {
                asm.Align(16);
                uint blsEntry = asm.Label("boot_load_save_hook");
                EmitBootLoadSaveHook(asm, vaUseBootSave, vaBootIsMsn, vaStrBootSavePath, vaPostLoadCleanup, cfg.FixSaveloadState);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("boot_load_save_hook"), MakeJmpPatch(0x004158e8u, blsEntry, 12), log))
                        applied.Add("boot_load_save_hook");
                });
            }

            // 6. fix_minimap_swap (0x004165a0..0x004165d3, 51 B) — forced on when custom high-res resizes ground non-square
            if (cfg.FixMinimapSwap || useCustomRes)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_minimap_swap");
                // Entry state: edi=mapGround, ebp=ground, edx=srcX (masked 0xffff), esi=srcW (unmasked), [esp+0x18]=srcY, bx=color
                asm.B(0x53);                                     // push ebx (save color)
                asm.B(0x0f, 0xb7, 0x4f, 0x08);                   // movzx ecx, word [edi+0x08] (dstW)
                asm.B(0x0f, 0xb7, 0x5d, 0x0a);                   // movzx ebx, word [ebp+0x0a] (srcH)
                asm.B(0x81, 0xe6, 0xff, 0xff, 0x00, 0x00);       // and esi, 0xffff (srcW)
                // dstX = (dstW * srcX) / srcW
                asm.B(0x8b, 0xc1);                               // mov eax, ecx
                asm.B(0x0f, 0xaf, 0xc2);                         // imul eax, edx
                asm.B(0x99, 0xf7, 0xfe);                         // cdq; idiv esi
                asm.B(0x50);                                     // push eax (save dstX)
                // dstY = (dstH * srcY) / srcH
                asm.B(0x0f, 0xb7, 0x47, 0x0a);                   // movzx eax, word [edi+0x0a] (dstH)
                asm.B(0x0f, 0xaf, 0x44, 0x24, 0x20);             // imul eax, [esp+0x20] (srcY; +8 due to 2 pushes)
                asm.B(0x99, 0xf7, 0xfb);                         // cdq; idiv ebx (srcH)
                // offset: 0x4165d3 executes `mov ecx,[esp+0x10]; add ebp,eax` itself!
                asm.B(0x0f, 0xaf, 0xc1);                         // imul eax, ecx (dstY * dstW)
                asm.B(0x5d);                                     // pop ebp (dstX)
                asm.B(0x5b);                                     // pop ebx (restore color)
                asm.JmpAbs(0x004165d3u);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_minimap_swap"), MakeJmpPatch(0x004165a0u, entry, 51), log))
                        applied.Add("fix_minimap_swap");
                });
            }

            // 7. fix_ai_yclamp (0x00414c52, 8 B)
            if (cfg.FixAiYClamp)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_ai_yclamp");
                asm.B(0x8b, 0x41, 0x04); // mov eax, [ecx+4] (map height!)
                asm.B(0x8b, 0x0f);       // mov ecx, [edi]
                asm.B(0x3b, 0xc8);       // cmp ecx, eax
                asm.B(0x7c, 0x03);       // jl +3
                asm.B(0x48, 0x89, 0x07); // dec eax; mov [edi], eax
                asm.JmpAbs(0x00414c5du);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_ai_yclamp"), MakeJmpPatch(0x00414c52u, entry, 8), log))
                        applied.Add("fix_ai_yclamp");
                });
            }

            // 8. fix_luckybird_cy (0x004203f4, 4 B inline: 0x0aee -> 0x0a06)
            if (cfg.FixLuckyBirdCy)
            {
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_luckybird_cy"), new byte[] { 0x06, 0x0a, 0x00, 0x00 }, log))
                        applied.Add("fix_luckybird_cy");
                });
            }

            // 9. fix_mining_tail (0x0042f3f6, 12 B)
            if (cfg.FixMiningTail)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_mining_tail");
                // Entry: eax = newPower = oldPower - chunk, edx = chunk (maxPower/10), ebx = 0, esi = station
                asm.B(0x3b, 0xc3); // cmp eax, ebx
                asm.Jg("mine_normal");
                asm.B(0x03, 0xc2); // add eax, edx -> eax = remaining oldPower
                asm.B(0x85, 0xc0); // test eax, eax
                asm.Jle("mine_zero");
                asm.B(0x51, 0x57, 0x8b, 0xf8);             // push ecx, edi; mov edi, eax (rem)
                asm.B(0x33, 0xc0, 0x8a, 0x46, 0x12);       // xor eax,eax; mov al,[esi+0x12]
                asm.B(0x8d, 0x0c, 0x80);                   // ecx = 5a
                asm.B(0x8d, 0x0c, 0xc9);                   // ecx = 45a
                asm.B(0x8d, 0x04, 0x48);                   // eax = 91a (x8 = 0x2d8)
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);     // ecx = g_MainGame
                asm.B(0x01, 0xbc, 0xc1); asm.U32(0xbe8);   // add [ecx+eax*8+0xbe8], edi
                asm.B(0x01, 0xbc, 0xc1); asm.U32(0xe18);   // add [ecx+eax*8+0xe18], edi
                asm.B(0x5f, 0x59);                         // pop edi, ecx
                asm.Label("mine_zero");
                asm.B(0x89, 0x5e, 0x58);                   // mov [esi+0x58], ebx (0)
                asm.JmpAbs(0x0042f230u);
                asm.Label("mine_normal");
                asm.JmpAbs(0x0042f402u);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_mining_tail"), MakeJmpPatch(0x0042f3f6u, entry, 12), log))
                        applied.Add("fix_mining_tail");
                });
            }

            // 10. fix_drawline (0x0043a3b0, Bresenham 16bpp clipped __cdecl(x1,y1,x2,y2,color))
            if (cfg.FixDrawLine)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_drawline");
                EmitBresenhamDrawLine(asm);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_drawline"), MakeJmpPatch(0x0043a3b0u, entry, 5), log))
                        applied.Add("fix_drawline");
                });
            }

            // 11. fix_hud_seconds (0x0040dc4e, 15 B)
            if (cfg.FixHudSeconds)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_hud_seconds");
                EmitFixHudSeconds(asm);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_hud_seconds"), MakeJmpPatch(0x0040dc4eu, entry, 15), log))
                        applied.Add("fix_hud_seconds");
                });
            }

            // 12. fix_flc_skip (0x0043b720, __thiscall void(void* this, const uint16_t* data))
            if (cfg.FixFlcSkip)
            {
                asm.Align(16);
                uint entry = asm.Label("fix_flc_skip");
                EmitFlcDecodeColor256(asm);
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_flc_skip"), MakeJmpPatch(0x0043b720u, entry, 5), log))
                        applied.Add("fix_flc_skip");
                });
            }

            // 13. fix_mp_cheat_block (0x0040dfad, 6 B inline)
            if (cfg.FixMpCheatBlock)
            {
                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("fix_mp_cheat_block"), new byte[] { 0xe9, 0xd7, 0x00, 0x00, 0x00, 0x90 }, log))
                        applied.Add("fix_mp_cheat_block");
                });
            }

            // 14. fix_mp_0x0c_sender (4 sites)
            if (cfg.FixMp0x0cSender)
            {
                asm.Align(16);
                uint c1 = asm.Label("mp0c_1");
                asm.B(0x52);                           // push edx
                asm.B(0x8b, 0x15); asm.U32(GMainGame); // mov edx, [g_MainGame]
                asm.B(0x8a, 0x52, 0x29);               // mov dl, [edx+0x29]
                asm.B(0x88, 0x54, 0x24, 0x29);         // mov [esp+0x29], dl (+4 for push edx)
                asm.B(0x5a);                           // pop edx
                asm.JmpAbs(0x0041ace1u);

                asm.Align(16);
                uint c2 = asm.Label("mp0c_2");
                asm.B(0x52);
                asm.B(0x8b, 0x15); asm.U32(GMainGame);
                asm.B(0x8a, 0x52, 0x29);
                asm.B(0x88, 0x54, 0x24, 0x29);
                asm.B(0x5a);
                asm.JmpAbs(0x0041ad62u);

                asm.Align(16);
                uint c3 = asm.Label("mp0c_3");
                asm.B(0x52);                           // push edx (0x42e8cc overwrote dl with &pkt!)
                asm.B(0x8b, 0x15); asm.U32(GMainGame); // mov edx, [g_MainGame]
                asm.B(0x8a, 0x52, 0x29);               // mov dl, [edx+0x29]
                asm.B(0x88, 0x54, 0x24, 0x25);         // mov [esp+0x21+4], dl
                asm.B(0x5a);                           // pop edx
                asm.JmpAbs(0x0042e8f3u);

                asm.Align(16);
                uint c4 = asm.Label("mp0c_4");
                asm.B(0x52);                           // push edx (0x42ed3c overwrote dl with &pkt!)
                asm.B(0x8b, 0x15); asm.U32(GMainGame); // mov edx, [g_MainGame]
                asm.B(0x8a, 0x52, 0x29);               // mov dl, [edx+0x29]
                asm.B(0x88, 0x54, 0x24, 0x29);         // mov [esp+0x25+4], dl
                asm.B(0x5a);                           // pop edx
                asm.JmpAbs(0x0042ed63u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("fix_mp_0x0c_1"), MakeJmpPatch(0x0041acdcu, c1, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("fix_mp_0x0c_2"), MakeJmpPatch(0x0041ad5du, c2, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("fix_mp_0x0c_3"), MakeJmpPatch(0x0042e8eeu, c3, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("fix_mp_0x0c_4"), MakeJmpPatch(0x0042ed5eu, c4, 5), log)) ok++;
                    if (ok == 4) applied.Add("fix_mp_0x0c_sender(4/4)");
                    else log("WARN: fix_mp_0x0c_sender partial=" + ok + "/4");
                });
            }

            // 15. cp936_hooks (.text call [IAT] hooks — immune to ntdll LdrpSnapIAT)
            if (cfg.Cp936Hooks)
            {
                asm.Align(16);
                uint vaCreateFontHook = asm.Label("hook_CreateFontA");
                // CreateFontA has 14 args (0x38 B). fdwCharSet is arg #9 -> [esp+0x24], lpszFace is arg #14 -> [esp+0x38]
                asm.B(0x83, 0x7c, 0x24, 0x24, 0x01); // cmp dword [esp+0x24], 1 (DEFAULT_CHARSET)
                asm.Jne("cf_face");
                asm.B(0xc7, 0x44, 0x24, 0x24); asm.U32(134); // GB2312_CHARSET
                asm.Label("cf_face");
                if (!hasKaiTiGb2312 && !string.IsNullOrEmpty(cfg.FontFallback))
                {
                    asm.B(0x83, 0x7c, 0x24, 0x38, 0x00); // cmp dword [esp+0x38], 0
                    asm.Je("cf_go");
                    asm.B(0xc7, 0x44, 0x24, 0x38); asm.U32(vaStrFallbackFont);
                    asm.Label("cf_go");
                }
                asm.B(0xff, 0x25); asm.U32(IatCreateFontA); // jmp dword ptr [IAT CreateFontA]

                asm.Align(16);
                uint vaTextOutHook = asm.Label("hook_TextOutA");
                EmitTextOutAHook(asm, fnMultiByteToWideChar, fnTextOutW, IatTextOutA);

                asm.Align(16);
                uint vaExtentHook = asm.Label("hook_GetTextExtentPointA");
                EmitGetTextExtentAHook(asm, fnMultiByteToWideChar, fnGetTextExtentPoint32W, IatGetTextExtentPointA);

                asm.Align(16);
                uint vaMsgBoxHook = asm.Label("hook_MessageBoxA");
                EmitMessageBoxAHook(asm, fnMultiByteToWideChar, fnMessageBoxW);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("cp936_CreateFontA"), MakeCallPatch(0x0043d130u, vaCreateFontHook, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("cp936_TextOutA"),    MakeCallPatch(0x0043d371u, vaTextOutHook, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("cp936_GetTextExtA"), MakeCallPatch(0x0043d242u, vaExtentHook, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("cp936_MsgBoxA_1"),   MakeCallPatch(0x00441356u, vaMsgBoxHook, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("cp936_MsgBoxA_2"),   MakeCallPatch(0x004413cbu, vaMsgBoxHook, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("cp936_MsgBoxA_3"),   MakeCallPatch(0x0044197du, vaMsgBoxHook, 6), log)) ok++;
                    if (ok == 6) applied.Add("cp936_hooks(6/6)");
                    else log("WARN: cp936_hooks partial=" + ok + "/6");
                });
            }

            // 16. help_new_units_first (reorder Briefing_Ctor unit help so current mission's first-debut units appear first)
            if (cfg.HelpNewUnitsFirst)
            {
                byte[] debutMission256, hasAhelp256;
                int debutCount = BuildHelpUnitTables(cdDirOnDisk, out debutMission256, out hasAhelp256);
                asm.Align(4);
                uint vaDebutMission = asm.AddDataBytes(debutMission256);
                uint vaHasAhelp = asm.AddDataBytes(hasAhelp256);
                uint vaOrderedIds = asm.AddDataBytes(new byte[256]);
                uint vaHelpCount = asm.AddDataBytes(new byte[4]);
                uint vaHelpPos = asm.AddDataBytes(new byte[4]);

                asm.Align(16);
                uint vaBriefingHook = asm.Label("briefing_ctor_help");
                EmitBriefingReorderHook(asm, vaDebutMission, vaHasAhelp, vaOrderedIds, vaHelpCount, vaHelpPos);

                asm.Align(16);
                uint vaHelpNavHook = asm.Label("help_wndproc_nav");
                EmitHelpNavHook(asm, vaOrderedIds, vaHelpCount, vaHelpPos);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("briefing_ctor_help"), MakeJmpPatch(0x004078c1u, vaBriefingHook, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("help_wndproc_nav"), MakeJmpPatch(0x0040838bu, vaHelpNavHook, 13), log)) ok++;
                    if (ok == 2) applied.Add("help_new_units_first(debuts=" + debutCount + ")");
                    else log("WARN: help_new_units_first partial=" + ok + "/2");
                });
            }

            // 17. Subsystem bug-fix modules (individually toggleable)
            ApplyFixes_UiInput(asm, cfg, applied, patchJobs, log);
            ApplyFixes_MapAiSave(asm, cfg, vaPostLoadCleanup, vaStrBootSavePath, applied, patchJobs, log);
            ApplyFixes_SimCombat(asm, cfg, applied, patchJobs, log);
            int bgmTrackCount = (!string.IsNullOrEmpty(bgmFileNorm) ? 1 : 0) + (!string.IsNullOrEmpty(bgmFile2Norm) ? 1 : 0);
            ApplyFixes_GfxMedia(asm, cfg, vaStrBgmFile, bgmTrackCount, applied, patchJobs, log);
            ApplyFixes_ThingNet(asm, cfg, applied, patchJobs, log);

            // Build & upload dual-region W^X blocks BEFORE writing any jumps into .text
            byte[] codeBytes = asm.Build();
            byte[] dataBytes = asm.BuildData();
            if (codeBytes.Length > CodeSize || dataBytes.Length > DataSize)
            {
                VirtualFree(codePtr, UIntPtr.Zero, MEM_RELEASE);
                VirtualFree(dataPtr, UIntPtr.Zero, MEM_RELEASE);
                throw new InvalidOperationException(string.Format(
                    "W^X cave overflow: code={0}/{1} data={2}/{3}",
                    codeBytes.Length, CodeSize, dataBytes.Length, DataSize));
            }

            // Data/BSS stays PAGE_READWRITE (non-executable RW)
            if (dataBytes.Length > 0) Marshal.Copy(dataBytes, 0, dataPtr, dataBytes.Length);
            // Code copied while RW, then permanently flipped to PAGE_EXECUTE_READ (RX)
            if (codeBytes.Length > 0) Marshal.Copy(codeBytes, 0, codePtr, codeBytes.Length);
            uint oldCodeProt;
            if (!VirtualProtect(codePtr, (UIntPtr)CodeSize, PAGE_EXECUTE_READ, out oldCodeProt))
            {
                int err = Marshal.GetLastWin32Error();
                VirtualFree(codePtr, UIntPtr.Zero, MEM_RELEASE);
                VirtualFree(dataPtr, UIntPtr.Zero, MEM_RELEASE);
                throw new InvalidOperationException("VirtualProtect(RX) on codePtr failed: err=" + err);
            }
            FlushInstructionCache(GetCurrentProcess(), codePtr, (UIntPtr)CodeSize);

            s_codeCavePtr = codePtr;
            s_dataCavePtr = dataPtr;

            foreach (var job in patchJobs) job();

            log(string.Format("W^X cave uploaded: code=0x{0:x8} (used={1}/{2} B, RX) data=0x{3:x8} (used={4}/{5} B, RW); applied={6}: {7}",
                codeBase, codeBytes.Length, CodeSize, dataBase, dataBytes.Length, DataSize, applied.Count, string.Join(", ", applied)));
            return applied.Count;
        }

        // __cdecl uint32_t arrow_key_scroll(void)
        // Polls VK_LEFT/RIGHT/UP/DOWN via GetAsyncKeyState and drives MainGame_EdgeScroll (WM_COMMAND 4..11)
        // with fixed arrowStep paced by real QPC. Returns 1 if scrolled, 0 otherwise.
        internal static void EmitArrowKeyScroll(
            Asm32 asm, uint fnQpc, uint fnGetFgWnd, uint fnGetAsyncKeyState,
            uint vaGhWnd, uint vaGActiveMovie, uint vaGInModalFreeze, uint vaGActiveWndProcCb,
            uint vaMainGameThunk, uint vaGMainGame, uint fnEdgeScroll,
            uint scrollTicks, int arrowStep,
            uint vaLastArrowQpc, uint vaLastScrollQpc, uint vaTmpQpc, uint vaInArrowScroll, uint vaDirTable)
        {
            string pfx = "aks" + asm.Length + "_";
            asm.B(0x53, 0x56, 0x57);                             // push ebx, esi, edi

            // Fast in-memory guards (zero Win32 syscalls outside active battle)
            asm.B(0x83, 0x3d); asm.U32(vaGActiveMovie); asm.B(0x00);
            asm.Jne(pfx + "ret0");
            asm.B(0x80, 0x3d); asm.U32(vaGInModalFreeze); asm.B(0x00);
            asm.Jne(pfx + "ret0");
            asm.B(0x81, 0x3d); asm.U32(vaGActiveWndProcCb); asm.U32(vaMainGameThunk);
            asm.Jne(pfx + "ret0");
            asm.B(0x8b, 0x35); asm.U32(vaGMainGame);             // esi = g_MainGame
            asm.B(0x85, 0xf6); asm.Je(pfx + "ret0");
            asm.B(0x83, 0x7e, 0x2c, 0x00);                       // [esi+0x2c] viewport surface
            asm.Je(pfx + "ret0");
            asm.B(0x80, 0xbe); asm.U32(0x76c); asm.B(0x00);      // [esi+0x76c] console open
            asm.Jne(pfx + "ret0");

            // Focus guard: hWnd != 0 && GetForegroundWindow() == hWnd
            asm.B(0x8b, 0x1d); asm.U32(vaGhWnd);                 // ebx = g_hWnd
            asm.B(0x85, 0xdb); asm.Je(pfx + "ret0");
            asm.B(0xb8); asm.U32(fnGetFgWnd); asm.B(0xff, 0xd0);
            asm.B(0x3b, 0xc3); asm.Jne(pfx + "ret0");

            // Suppress when Ctrl (0x11) or Alt (0x12) is held (Shift allowed)
            asm.B(0x6a, 0x11, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0);
            asm.B(0xf6, 0xc4, 0x80); asm.Jne(pfx + "ret0");      // test ah, 0x80
            asm.B(0x6a, 0x12, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0);
            asm.B(0xf6, 0xc4, 0x80); asm.Jne(pfx + "ret0");

            // Compute dx = (right?1:0) - (left?1:0) in ebx, dy = (down?1:0) - (up?1:0) in edi
            asm.B(0x33, 0xdb, 0x33, 0xff);                       // ebx=dx=0, edi=dy=0
            asm.B(0x6a, 0x25, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0); // VK_LEFT
            asm.B(0xf6, 0xc4, 0x80); asm.Je(pfx + "nl");
            asm.B(0x4b);                                         // dx--
            asm.Label(pfx + "nl");
            asm.B(0x6a, 0x27, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0); // VK_RIGHT
            asm.B(0xf6, 0xc4, 0x80); asm.Je(pfx + "nr");
            asm.B(0x43);                                         // dx++
            asm.Label(pfx + "nr");
            asm.B(0x6a, 0x26, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0); // VK_UP
            asm.B(0xf6, 0xc4, 0x80); asm.Je(pfx + "nu");
            asm.B(0x4f);                                         // dy--
            asm.Label(pfx + "nu");
            asm.B(0x6a, 0x28, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0); // VK_DOWN
            asm.B(0xf6, 0xc4, 0x80); asm.Je(pfx + "nd");
            asm.B(0x47);                                         // dy++
            asm.Label(pfx + "nd");

            // Opposite keys cancel out: idx = (dx+1)*3 + (dy+1)
            asm.B(0x8d, 0x43, 0x01);                             // eax = dx + 1
            asm.B(0x8d, 0x04, 0x40);                             // eax = (dx + 1) * 3
            asm.B(0x8d, 0x44, 0x38, 0x01);                       // eax = (dx + 1) * 3 + dy + 1
            asm.B(0x0f, 0xb6, 0x80); asm.U32(vaDirTable);        // eax = cmd (0 or 4..11)
            asm.B(0x85, 0xc0); asm.Je(pfx + "ret0");
            asm.B(0x8b, 0xf8);                                   // edi = cmd

            // Real QPC cooldown check: nowQpc - lastArrowQpc >= scrollTicks
            asm.B(0x68); asm.U32(vaTmpQpc);
            asm.B(0xb8); asm.U32(fnQpc); asm.B(0xff, 0xd0);
            asm.B(0xa1); asm.U32(vaTmpQpc);
            asm.B(0x8b, 0x15); asm.U32(vaTmpQpc + 4);
            asm.B(0x2b, 0x05); asm.U32(vaLastArrowQpc);
            asm.B(0x1b, 0x15); asm.U32(vaLastArrowQpc + 4);
            asm.B(0x85, 0xd2); asm.Jne(pfx + "do");
            asm.B(0x3d); asm.U32(scrollTicks);
            asm.Jb(pfx + "ret0");

            asm.Label(pfx + "do");
            // Update both lastArrowQpc and lastScrollQpc (no double-scroll with mouse edge)
            asm.B(0xa1); asm.U32(vaTmpQpc);
            asm.B(0xa3); asm.U32(vaLastArrowQpc);
            asm.B(0xa3); asm.U32(vaLastScrollQpc);
            asm.B(0xa1); asm.U32(vaTmpQpc + 4);
            asm.B(0xa3); asm.U32(vaLastArrowQpc + 4);
            asm.B(0xa3); asm.U32(vaLastScrollQpc + 4);

            // Fixed smooth step: save [esi+0x18], set arrowStep, call MainGame_EdgeScroll(esi,0,0x111,cmd,0), restore
            asm.B(0x8b, 0x5e, 0x18);                             // ebx = old scrollSpeed
            asm.B(0xc7, 0x46, 0x18); asm.U32((uint)arrowStep);
            asm.B(0xc6, 0x05); asm.U32(vaInArrowScroll); asm.B(0x01);
            asm.B(0x6a, 0x00);                                   // arg4 unused lParam = 0
            asm.B(0x57);                                         // arg3 cmd (4..11)
            asm.B(0x68); asm.U32(0x111);                         // arg2 WM_COMMAND
            asm.B(0x6a, 0x00);                                   // arg1 unused hwnd = 0
            asm.B(0x8b, 0xce);                                   // ecx = g_MainGame
            asm.B(0xb8); asm.U32(fnEdgeScroll); asm.B(0xff, 0xd0);
            asm.B(0xc6, 0x05); asm.U32(vaInArrowScroll); asm.B(0x00);
            asm.B(0x89, 0x5e, 0x18);                             // restore old scrollSpeed

            asm.B(0xb8); asm.U32(1);                             // return 1 (scrolled)
            asm.B(0x5f, 0x5e, 0x5b, 0xc3);

            asm.Label(pfx + "ret0");
            asm.B(0x33, 0xc0);                                   // return 0
            asm.B(0x5f, 0x5e, 0x5b, 0xc3);
        }

        // Pure 64-bit integer fixed-point virtual monotonic clock (zero x87 FPU touch, safe against QPC jumps/wrap).
        // Signature: __cdecl uint32_t clock_ms(void)
        internal static void EmitVirtualClock(
            Asm32 asm, uint fnQpc, uint fnGetFgWnd, uint fnGetWndPid, uint fnGetCurPid,
            uint vaGhWnd, uint vaGActiveMovie, uint qpcFreq, int maxDtMs, uint maxDtTicks,
            bool pauseOnUnfocus, int speedMilli,
            uint vaInited, uint vaLastQpc, uint vaTmpQpc, uint vaTmpPid, uint vaQpcRem, uint vaSpeedRem, uint vaVirtMs,
            bool checkProcessOwner)
        {
            string pfx = "vc" + asm.Length + "_";
            asm.B(0x53, 0x56);                                   // push ebx, esi
            // QueryPerformanceCounter(&tmpQpc)
            asm.B(0x68); asm.U32(vaTmpQpc);
            asm.B(0xb8); asm.U32(fnQpc); asm.B(0xff, 0xd0);

            // First call: initialize baseline (virtMs = 1000, lastQpc = now)
            asm.B(0x83, 0x3d); asm.U32(vaInited); asm.B(0x00);
            asm.Jne(pfx + "running");
            asm.B(0xc7, 0x05); asm.U32(vaInited); asm.U32(1);
            asm.B(0xc7, 0x05); asm.U32(vaVirtMs); asm.U32(1000);
            asm.B(0xc7, 0x05); asm.U32(vaQpcRem); asm.U32(0);
            asm.B(0xc7, 0x05); asm.U32(vaSpeedRem); asm.U32(0);
            asm.B(0xa1); asm.U32(vaTmpQpc); asm.B(0xa3); asm.U32(vaLastQpc);
            asm.B(0xa1); asm.U32(vaTmpQpc + 4); asm.B(0xa3); asm.U32(vaLastQpc + 4);
            asm.Jmp(pfx + "ret");

            asm.Label(pfx + "running");
            // delta = nowQpc - lastQpc; lastQpc = nowQpc (always update baseline so no backlog burst on unpause/refocus!)
            asm.B(0xa1); asm.U32(vaTmpQpc);
            asm.B(0x8b, 0x15); asm.U32(vaTmpQpc + 4);
            asm.B(0x8b, 0xc8, 0x8b, 0xf2);                       // ecx=nowLo, esi=nowHi
            asm.B(0x2b, 0x05); asm.U32(vaLastQpc);               // eax = deltaLo
            asm.B(0x1b, 0x15); asm.U32(vaLastQpc + 4);           // edx = deltaHi
            asm.B(0x89, 0x0d); asm.U32(vaLastQpc);
            asm.B(0x89, 0x35); asm.U32(vaLastQpc + 4);

            // Reject negative delta (signed deltaHi < 0)
            asm.B(0x85, 0xd2); asm.Jl(pfx + "ret");

            // Check movie active: leave AVI playback on real 1.0x unpaused clock for A/V lip sync
            asm.B(0x83, 0x3d); asm.U32(vaGActiveMovie); asm.B(0x00);
            asm.Jne(pfx + "real1x");

            // Save deltaLo/deltaHi across unfocus Win32 calls
            if (pauseOnUnfocus)
            {
                asm.B(0x50, 0x52);                               // push eax(deltaLo), edx(deltaHi)
                asm.B(0x8b, 0x35); asm.U32(vaGhWnd);             // esi = g_hWnd
                asm.B(0x85, 0xf6); asm.Je(pfx + "focused");      // if hWnd==0 don't pause yet
                asm.B(0xb8); asm.U32(fnGetFgWnd); asm.B(0xff, 0xd0);
                asm.B(0x3b, 0xc6); asm.Je(pfx + "focused");      // fg == g_hWnd
                if (checkProcessOwner)
                {
                    // Don't freeze if foreground window belongs to same PID (e.g. game-owned MessageBox/Dialog)
                    asm.B(0x85, 0xc0); asm.Je(pfx + "paused");
                    asm.B(0x68); asm.U32(vaTmpPid);
                    asm.B(0x50);                                 // fg
                    asm.B(0xb8); asm.U32(fnGetWndPid); asm.B(0xff, 0xd0);
                    asm.B(0xb8); asm.U32(fnGetCurPid); asm.B(0xff, 0xd0);
                    asm.B(0x3b, 0x05); asm.U32(vaTmpPid);
                    asm.Je(pfx + "focused");
                }
                asm.Label(pfx + "paused");
                asm.B(0x5a, 0x58);                               // pop edx, eax
                asm.B(0xc7, 0x05); asm.U32(vaQpcRem); asm.U32(0);
                asm.Jmp(pfx + "ret");
                asm.Label(pfx + "focused");
                asm.B(0x5a, 0x58);                               // pop edx, eax
            }

            // Compute rawDtMs = clamp((delta * 1000 + qpcRem) / qpcFreq, 0, maxDtMs)
            asm.B(0x85, 0xd2); asm.Jne(pfx + "clamp");
            asm.B(0x3d); asm.U32(maxDtTicks);
            asm.Jae(pfx + "clamp");
            // eax = deltaLo < maxDtTicks -> safe 64-bit mul 1000 + qpcRem / qpcFreq
            asm.B(0xb9); asm.U32(1000);
            asm.B(0xf7, 0xe1);                                   // edx:eax = deltaLo * 1000
            asm.B(0x03, 0x05); asm.U32(vaQpcRem);                // + qpcRem
            asm.B(0x83, 0xd2, 0x00);                             // adc edx, 0
            asm.B(0xb9); asm.U32(qpcFreq);
            asm.B(0x3b, 0xd1); asm.Jae(pfx + "clamp");           // overflow guard before div
            asm.B(0xf7, 0xf1);                                   // eax = rawDtMs, edx = newQpcRem
            asm.B(0x89, 0x15); asm.U32(vaQpcRem);
            asm.B(0x3d); asm.U32((uint)maxDtMs);
            asm.Jbe(pfx + "scale");
            asm.Label(pfx + "clamp");
            asm.B(0xb8); asm.U32((uint)maxDtMs);
            asm.B(0xc7, 0x05); asm.U32(vaQpcRem); asm.U32(0);

            asm.Label(pfx + "scale");
            // Apply speed_milli with fractional remainder: scaled = (rawDtMs * speedMilli + speedRem) / 1000
            asm.B(0xbb); asm.U32((uint)speedMilli);
            asm.B(0xf7, 0xe3);                                   // edx:eax = rawDtMs * speedMilli
            asm.B(0x03, 0x05); asm.U32(vaSpeedRem);
            asm.B(0x83, 0xd2, 0x00);
            asm.B(0xb9); asm.U32(1000);
            asm.B(0xf7, 0xf1);                                   // eax = scaledDtMs, edx = newSpeedRem
            asm.B(0x89, 0x15); asm.U32(vaSpeedRem);
            asm.B(0x01, 0x05); asm.U32(vaVirtMs);
            asm.Jmp(pfx + "ret");

            asm.Label(pfx + "real1x");
            // Unscaled 1.0x clamped real elapsed ms while movie plays
            asm.B(0x85, 0xd2); asm.Jne(pfx + "rclamp");
            asm.B(0x3d); asm.U32(maxDtTicks);
            asm.Jae(pfx + "rclamp");
            asm.B(0xb9); asm.U32(1000);
            asm.B(0xf7, 0xe1);
            asm.B(0x03, 0x05); asm.U32(vaQpcRem);
            asm.B(0x83, 0xd2, 0x00);
            asm.B(0xb9); asm.U32(qpcFreq);
            asm.B(0x3b, 0xd1); asm.Jae(pfx + "rclamp");
            asm.B(0xf7, 0xf1);
            asm.B(0x89, 0x15); asm.U32(vaQpcRem);
            asm.Jmp(pfx + "radd");
            asm.Label(pfx + "rclamp");
            asm.B(0xb8); asm.U32((uint)maxDtMs);
            asm.B(0xc7, 0x05); asm.U32(vaQpcRem); asm.U32(0);
            asm.Label(pfx + "radd");
            asm.B(0x01, 0x05); asm.U32(vaVirtMs);

            asm.Label(pfx + "ret");
            asm.B(0xa1); asm.U32(vaVirtMs);                      // eax = virtMs
            asm.B(0x5e, 0x5b);                                   // pop esi, ebx
            asm.B(0xc3);                                         // ret
        }

        private static string[] ResolveExternalBgmPaths(PatchConfig cfg, string targetGameDir, string cdDirOnDisk, Action<string> log)
        {
            var found = Lord2Shared.GameResources.FindBgmFiles(cfg, targetGameDir, cdDirOnDisk, log);
            string[] result = new[] { "", "" };
            for (int i = 0; i < found.Count && i < 2; i++)
            {
                string fullPath = found[i];
                string mciPath = fullPath;
                if (!string.IsNullOrEmpty(targetGameDir))
                {
                    try
                    {
                        string fullGame = Path.GetFullPath(targetGameDir).TrimEnd('\\', '/') + "\\";
                        if (fullPath.StartsWith(fullGame, StringComparison.OrdinalIgnoreCase))
                        {
                            string rel = fullPath.Substring(fullGame.Length);
                            if (rel.Length > 0 && Lord2Shared.GameResources.IsAscii(rel))
                                mciPath = rel;
                            else
                                mciPath = TryGetShortAsciiPath(fullPath);
                        }
                        else
                        {
                            mciPath = TryGetShortAsciiPath(fullPath);
                        }
                    }
                    catch { }
                }
                else
                {
                    mciPath = TryGetShortAsciiPath(fullPath);
                }
                result[i] = mciPath;
            }

            if (log != null)
            {
                if (result[0].Length > 0 && result[1].Length > 0)
                    log("External BGM tracks detected (2): " + result[0] + " + " + result[1] + " (seamless Track2<->Track3 loop)");
                else if (result[0].Length > 0)
                    log("External BGM file detected (1): " + result[0]);
            }
            return result;
        }

        private static bool IsFontInstalled(string name)
        {
            try
            {
                using (var col = new System.Drawing.Text.InstalledFontCollection())
                {
                    foreach (var fam in col.Families)
                    {
                        if (string.Equals(fam.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        // One-shot jump from TitleScreen (0x00402500) straight into MainGame_Ctor(1 or 2) or CampaignMap_Ctor(1,1,1).
        // mode: 1=direct battle, 2=load save, 3=mission briefing (CampaignMap_Ctor -> Briefing_Ctor -> MainGame_Ctor).
        // Preserves ALL GPRs (pushad/popad), safe to call from peek_msg_fix.
        internal static void EmitBootJumpHelper(Asm32 asm, uint vaBootMode, uint vaBootMissionIdx, uint vaUseBootSave, uint vaBootIsMsn, bool fixSaveloadState)
        {
            string pfx = "bj" + asm.Length + "_";
            asm.B(0x80, 0x3d); asm.U32(vaBootMode); asm.B(0x00);
            asm.Je(pfx + "ret");
            asm.B(0x81, 0x3d); asm.U32(GActiveWndProcCb); asm.U32(TitleScreenWndProcThunk);
            asm.Jne(pfx + "ret");

            asm.B(0x60); // pushad
            // Read & clear vaBootMode first to prevent re-entrancy
            asm.B(0x0f, 0xb6, 0x1d); asm.U32(vaBootMode);     // ebx = mode (1, 2, or 3)
            asm.B(0xc6, 0x05); asm.U32(vaBootMode); asm.B(0x00);

            // Destroy g_TitleScreen if alive
            asm.B(0x8b, 0x35); asm.U32(GTitleScreen);         // esi = g_TitleScreen
            asm.B(0x85, 0xf6); asm.Je(pfx + "no_ts");
            asm.B(0x8b, 0xce);
            asm.B(0xb8); asm.U32(TitleScreenDtor); asm.B(0xff, 0xd0);
            asm.B(0x56);
            asm.B(0xb8); asm.U32(FnDelete); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x04);
            asm.B(0xc7, 0x05); asm.U32(GTitleScreen); asm.U32(0);
            asm.Label(pfx + "no_ts");

            // Stop IntroFace's MMUSIC2.WAV (matching MainMenu_Dtor / Briefing_Dtor) so cover music never leaks into battle
            asm.B(0xb9); asm.U32(GEngine);
            asm.B(0xb8); asm.U32(EngineStopAllWaves); asm.B(0xff, 0xd0);

            // mode==3 -> set g_CurMission, open CampaignMap_Ctor(new(0x2c), 1, 1, 1)
            asm.B(0x83, 0xfb, 0x03); asm.Jne(pfx + "not_brief");
            asm.B(0xa0); asm.U32(vaBootMissionIdx);
            asm.B(0xa2); asm.U32(GCurMission);
            asm.B(0x6a, 0x2c);
            asm.B(0xb8); asm.U32(FnNew); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x04);
            asm.B(0x85, 0xc0); asm.Je(pfx + "done");
            asm.B(0x6a, 0x01, 0x6a, 0x01, 0x6a, 0x01);        // param_3=1 (from menu), param_2=1, param_1=1
            asm.B(0x8b, 0xc8);                                // ecx = this
            asm.B(0xb8); asm.U32(CampaignMapCtor); asm.B(0xff, 0xd0);
            asm.Jmp(pfx + "done");

            asm.Label(pfx + "not_brief");
            // mode==1 -> set g_CurMission; mode==2 -> arm vaUseBootSave (and sync g_CurMission if direct .MSN)
            asm.B(0x83, 0xfb, 0x01); asm.Jne(pfx + "mode2");
            asm.B(0xa0); asm.U32(vaBootMissionIdx);
            asm.B(0xa2); asm.U32(GCurMission);
            asm.Jmp(pfx + "alloc");
            asm.Label(pfx + "mode2");
            if (fixSaveloadState)
            {
                asm.B(0x80, 0x3d); asm.U32(vaBootIsMsn); asm.B(0x00);
                asm.Je(pfx + "no_msn_cur");
                asm.B(0xa0); asm.U32(vaBootMissionIdx);
                asm.B(0xa2); asm.U32(GCurMission);
                asm.Label(pfx + "no_msn_cur");
            }
            asm.B(0xc6, 0x05); asm.U32(vaUseBootSave); asm.B(0x01);

            asm.Label(pfx + "alloc");
            asm.B(0x68); asm.U32(0x22a8u);
            asm.B(0xb8); asm.U32(FnNew); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x04);
            asm.B(0x85, 0xc0); asm.Je(pfx + "done");
            asm.B(0x53);                                      // push mode (1 or 2)
            asm.B(0x8b, 0xc8);                                // ecx = this
            asm.B(0xb8); asm.U32(MainGameCtor); asm.B(0xff, 0xd0);

            // Kick music on mode==2 (mode==1 plays via mission start or harmless either way)
            asm.B(0x83, 0xfb, 0x02); asm.Jne(pfx + "done");
            asm.B(0x8b, 0x0d); asm.U32(GMciMusic);
            asm.B(0x85, 0xc9); asm.Je(pfx + "done");
            asm.B(0xb8); asm.U32(MciMusicPlay); asm.B(0xff, 0xd0);

            asm.Label(pfx + "done");
            asm.B(0x61); // popad
            asm.Label(pfx + "ret");
            asm.B(0xc3);
        }

        // Replaces 0x004158e8 (12 B) inside Mission_InitMapByMode case 2 (esi = g_Map).
        internal static void EmitBootLoadSaveHook(
            Asm32 asm, uint vaUseBootSave, uint vaBootIsMsn, uint vaBootSavePath,
            uint vaPostLoadCleanup, bool fixSaveloadState)
        {
            string pfx = "bls" + asm.Length + "_";
            asm.B(0x80, 0x3d); asm.U32(vaUseBootSave); asm.B(0x00);
            asm.Je(pfx + "orig");
            asm.B(0xc6, 0x05); asm.U32(vaUseBootSave); asm.B(0x00);
            asm.B(0x68); asm.U32(vaBootSavePath);
            asm.B(0x8b, 0xce);                                // ecx = g_Map
            asm.B(0xb8); asm.U32(SaveFileLoad); asm.B(0xff, 0xd0);
            asm.B(0x84, 0xc0); asm.Je(pfx + "cont");
            asm.B(0x80, 0x3d); asm.U32(vaBootIsMsn); asm.B(0x00);
            asm.Je(pfx + "cont");
            asm.B(0x8b, 0xce); asm.B(0xb8); asm.U32(MissionResetVitals); asm.B(0xff, 0xd0);
            asm.B(0x8b, 0x0d); asm.U32(GStationMgr); asm.B(0xb8); asm.U32(StationMgrApplyLocks); asm.B(0xff, 0xd0);
            if (fixSaveloadState)
            {
                // Load Section 5 AI blueprints directly from vaBootSavePath instead of hardcoded "%s%d.MSN" (0.MSN)
                asm.B(0x53, 0x57);                            // push ebx, edi
                asm.B(0xbf); asm.U32(1u);                     // edi = playerId = 1..7
                asm.Label(pfx + "bp_plr");
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x85, 0xc0); asm.Je(pfx + "bp_end");
                asm.B(0x69, 0xcf); asm.U32(0x2d8u);           // imul ecx, edi, 0x2d8
                asm.B(0x80, 0xb8, 0xe5, 0x0b, 0x00, 0x00, 0x02); // cmp byte [eax+ecx+0xbe5], 2 (AI)
                asm.Jne(pfx + "bp_next_p");
                asm.B(0x33, 0xdb);                            // ebx = slot = 0..4
                asm.Label(pfx + "bp_slot");
                asm.B(0x53, 0x57, 0x6a, 0x00);                // push slot, playerId, 0
                asm.B(0x68); asm.U32(vaBootSavePath);         // push filePath
                asm.B(0x53, 0x57);                            // push slot, playerId
                asm.B(0x8b, 0xce);                            // ecx = g_Map
                asm.CallAbs(AiLoadDesignBlueMap);             // __thiscall ret 0x18
                asm.B(0x53, 0x57);                            // push slot, playerId
                asm.B(0x8b, 0xce);                            // ecx = g_Map
                asm.CallAbs(AiAssignBaseGroupId);             // __thiscall ret 0x08
                asm.B(0x43, 0x83, 0xfb, 0x05);
                asm.Jb(pfx + "bp_slot");
                asm.Label(pfx + "bp_next_p");
                asm.B(0x47, 0x83, 0xff, 0x08);
                asm.Jb(pfx + "bp_plr");
                asm.Label(pfx + "bp_end");
                asm.B(0x5f, 0x5b);                            // pop edi, ebx
            }
            else
            {
                asm.B(0x8b, 0xce); asm.B(0xb8); asm.U32(AiReloadAllBlueMaps); asm.B(0xff, 0xd0);
            }
            asm.Jmp(pfx + "cont");

            asm.Label(pfx + "orig");
            asm.B(0x8d, 0x4c, 0x24, 0x04, 0x51, 0x8b, 0xce);
            asm.CallAbs(0x00415fa0u);

            asm.Label(pfx + "cont");
            // Run StationMgr_LoadAssets BEFORE vaPostLoadCleanup so command-bar icons are loaded!
            asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
            asm.CallAbs(StationMgrLoadAssets);
            if (vaPostLoadCleanup != 0)
            {
                asm.CallAbs(vaPostLoadCleanup);
            }
            asm.JmpAbs(0x004158ffu);
        }

        // Inline check inside peek_msg_fix right before TranslateMessage/DispatchMessageA.
        // Preserves esi/edi/ebp/ebx (only clobbers eax/ecx/edx).
        // MSG stack layout: [esp+0x14]=message, [esp+0x18]=wParam, [esp+0x1c]=lParam.
        private static void EmitKeyboardSkipOnlyIntercept(Asm32 asm, string dispatchLabel, string swallowDoneLabel)
        {
            string pfx = "kbs" + asm.Length + "_";
            asm.B(0x8b, 0x0d); asm.U32(GActiveWndProcCb);      // ecx = g_ActiveWndProcCb
            asm.B(0x8b, 0x44, 0x24, 0x14);                     // eax = msg.message

            // Classify active screen callback
            // Group A (native key skip, block mouse 0x201..0x209): AviState, IntroFace, ExitFace
            asm.B(0x81, 0xf9); asm.U32(AviStateWndProcThunk); asm.Je(pfx + "block_mouse");
            asm.B(0x81, 0xf9); asm.U32(TitleScreenWndProcThunk); asm.Je(pfx + "block_mouse");
            asm.B(0x81, 0xf9); asm.U32(ExitFaceWndProcThunk); asm.Je(pfx + "block_mouse");

            // Group B (block mouse, map Space/Enter -> 0x201; Esc stays native back): CampaignMap, Help
            asm.B(0x81, 0xf9); asm.U32(CampaignMapWndProcThunk); asm.Je(pfx + "grp_b");
            asm.B(0x81, 0xf9); asm.U32(HelpWndProcThunk); asm.Je(pfx + "grp_help");

            // Group C (block mouse, map Space/Enter/Esc -> 0x201): MissionScore/CutsceneRouter, GVICTORY
            asm.B(0x81, 0xf9); asm.U32(CutsceneRouterThunk); asm.Je(pfx + "grp_c");
            asm.B(0x81, 0xf9); asm.U32(GvictoryWndProcThunk); asm.Je(pfx + "grp_c");
            asm.Jmp(dispatchLabel);

            // Group A: swallow mouse button messages 0x201..0x209
            asm.Label(pfx + "block_mouse");
            asm.B(0x3d); asm.U32(0x201u); asm.Jb(dispatchLabel);
            asm.B(0x3d); asm.U32(0x209u); asm.Ja(dispatchLabel);
            asm.Jmp(swallowDoneLabel);

            // Help screen: allow left button click/up ONLY when hovering an arrow Mitem (g_HoveredMitem != 0)
            asm.Label(pfx + "grp_help");
            asm.B(0x3d); asm.U32(0x201u); asm.Je(pfx + "help_lbtn");
            asm.B(0x3d); asm.U32(0x202u); asm.Je(pfx + "help_lbtn");
            asm.B(0x3d); asm.U32(0x203u); asm.Jb(pfx + "help_key");
            asm.B(0x3d); asm.U32(0x209u); asm.Jbe(swallowDoneLabel);
            asm.Jmp(pfx + "help_key");

            asm.Label(pfx + "help_lbtn");
            asm.B(0x83, 0x3d); asm.U32(GHoveredMitem); asm.B(0x00);
            asm.Jne(dispatchLabel);
            asm.Jmp(swallowDoneLabel);

            asm.Label(pfx + "help_key");
            asm.B(0x3d); asm.U32(0x100u); asm.Jne(dispatchLabel);
            asm.B(0x8b, 0x54, 0x24, 0x18);                     // edx = vk
            asm.B(0x83, 0xfa, 0x20); asm.Je(pfx + "help_adv"); // VK_SPACE
            asm.B(0x83, 0xfa, 0x0d); asm.Je(pfx + "help_adv"); // VK_RETURN
            asm.Jmp(dispatchLabel);

            asm.Label(pfx + "help_adv");
            asm.B(0xf7, 0x44, 0x24, 0x1c); asm.U32(0x40000000u); asm.Jne(swallowDoneLabel);
            // Call Help_WndProcThunk(g_hWnd, WM_LBUTTONDOWN, 0, 0) directly with g_HoveredMitem=0 so
            // WndProc's cursor hit-test cannot overwrite g_HoveredMitem and block Space/Enter advance.
            asm.B(0x60);                                        // pushad
            asm.B(0xc7, 0x05); asm.U32(GHoveredMitem); asm.U32(0);
            asm.B(0x6a, 0x00, 0x6a, 0x00);                      // lParam=0, wParam=0
            asm.B(0x68); asm.U32(0x201u);                       // WM_LBUTTONDOWN
            asm.B(0xff, 0x35); asm.U32(GHwnd);                  // push [g_hWnd]
            asm.B(0xb8); asm.U32(HelpWndProcThunk);
            asm.B(0xff, 0xd0);                                  // __stdcall ret 0x10
            asm.B(0x61);                                        // popad
            asm.Jmp(swallowDoneLabel);

            // Group B (CampaignMap): swallow 0x201..0x209, map Space/Enter -> 0x201 (Esc stays native back)
            asm.Label(pfx + "grp_b");
            asm.B(0x3d); asm.U32(0x201u); asm.Jb(pfx + "b_key");
            asm.B(0x3d); asm.U32(0x209u); asm.Jbe(swallowDoneLabel);
            asm.Label(pfx + "b_key");
            asm.B(0x3d); asm.U32(0x100u); asm.Jne(dispatchLabel);
            asm.B(0x8b, 0x54, 0x24, 0x18);
            asm.B(0x83, 0xfa, 0x20); asm.Je(pfx + "chk_rep");
            asm.B(0x83, 0xfa, 0x0d); asm.Je(pfx + "chk_rep");
            asm.Jmp(dispatchLabel);

            // Group C (MissionScore / GVICTORY): swallow 0x201..0x209, map Space/Enter/Esc -> 0x201
            asm.Label(pfx + "grp_c");
            asm.B(0x3d); asm.U32(0x201u); asm.Jb(pfx + "c_key");
            asm.B(0x3d); asm.U32(0x209u); asm.Jbe(swallowDoneLabel);
            asm.Label(pfx + "c_key");
            asm.B(0x3d); asm.U32(0x100u); asm.Jne(dispatchLabel);
            asm.B(0x8b, 0x54, 0x24, 0x18);
            asm.B(0x83, 0xfa, 0x20); asm.Je(pfx + "chk_rep");
            asm.B(0x83, 0xfa, 0x0d); asm.Je(pfx + "chk_rep");
            asm.B(0x83, 0xfa, 0x1b); asm.Je(pfx + "chk_rep");
            asm.Jmp(dispatchLabel);

            asm.Label(pfx + "chk_rep");
            asm.B(0xf7, 0x44, 0x24, 0x1c); asm.U32(0x40000000u); asm.Jne(swallowDoneLabel);

            asm.Label(pfx + "to_lbtn");
            asm.B(0xc7, 0x44, 0x24, 0x14); asm.U32(0x201u);    // msg.message = WM_LBUTTONDOWN
            asm.B(0xc7, 0x44, 0x24, 0x18); asm.U32(0);
            asm.B(0xc7, 0x44, 0x24, 0x1c); asm.U32(0);
            asm.Jmp(dispatchLabel);
        }

        // Inline check inside peek_msg_fix right after PeekMessageA != 0.
        // MSG stack layout: [esp+0x14]=message, [esp+0x18]=wParam(vk), [esp+0x1c]=lParam.
        // Swallows WM_KEYDOWN/WM_KEYUP for quick save/load hotkeys when in-game guards pass.
        private static void EmitQuickSaveMsgIntercept(
            Asm32 asm, uint fnGetFgWnd, uint fnGetAsyncKeyState,
            uint saveVk, uint loadVk, uint vaQuickSaveFn, uint vaQuickLoadFn,
            string dispatchLabel, string swallowDoneLabel)
        {
            string pfx = "qsi" + asm.Length + "_";
            asm.B(0x8b, 0x44, 0x24, 0x14);                    // eax = msg.message
            asm.B(0x3d); asm.U32(0x100u); asm.Je(pfx + "chk_vk");
            asm.B(0x3d); asm.U32(0x101u); asm.Je(pfx + "chk_vk");
            asm.Jmp(dispatchLabel);

            asm.Label(pfx + "chk_vk");
            asm.B(0x8b, 0x4c, 0x24, 0x18);                    // ecx = vk
            if (saveVk != 0)
            {
                asm.B(0x81, 0xf9); asm.U32(saveVk);
                asm.Je(pfx + "hit");
            }
            if (loadVk != 0)
            {
                asm.B(0x81, 0xf9); asm.U32(loadVk);
                asm.Je(pfx + "hit");
            }
            asm.Jmp(dispatchLabel);

            asm.Label(pfx + "hit");
            // In-game safety guards
            asm.B(0x83, 0x3d); asm.U32(GActiveMovie); asm.B(0x00); asm.Jne(dispatchLabel);
            asm.B(0x80, 0x3d); asm.U32(GInModalFreeze); asm.B(0x00); asm.Jne(dispatchLabel);
            asm.B(0x83, 0x3d); asm.U32(GActivePopup); asm.B(0x00); asm.Jne(dispatchLabel);
            asm.B(0x81, 0x3d); asm.U32(GActiveWndProcCb); asm.U32(MainGameWndProcThunk); asm.Jne(dispatchLabel);
            asm.B(0x8b, 0x15); asm.U32(GMainGame);
            asm.B(0x85, 0xd2); asm.Je(dispatchLabel);
            asm.B(0x83, 0x7a, 0x2c, 0x00); asm.Je(dispatchLabel);
            asm.B(0x80, 0xba); asm.U32(0x76cu); asm.B(0x00); asm.Jne(dispatchLabel); // console open
            asm.B(0x83, 0x3d); asm.U32(GMap); asm.B(0x00); asm.Je(dispatchLabel);

            // Suppress if Ctrl/Alt held (preserve esi/edi/ebp!)
            asm.B(0x60); // pushad
            asm.B(0xb8); asm.U32(fnGetFgWnd); asm.B(0xff, 0xd0);
            asm.B(0x3b, 0x05); asm.U32(GHwnd); asm.Jne(pfx + "pop_pass");
            asm.B(0x6a, 0x11, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0);
            asm.B(0xf6, 0xc4, 0x80); asm.Jne(pfx + "pop_pass");
            asm.B(0x6a, 0x12, 0xb8); asm.U32(fnGetAsyncKeyState); asm.B(0xff, 0xd0);
            asm.B(0xf6, 0xc4, 0x80); asm.Jne(pfx + "pop_pass");
            asm.B(0x61); // popad

            // Swallow WM_KEYUP and auto-repeat WM_KEYDOWN
            asm.B(0x81, 0x7c, 0x24, 0x14); asm.U32(0x101u); asm.Je(swallowDoneLabel);
            asm.B(0xf7, 0x44, 0x24, 0x1c); asm.U32(0x40000000u); asm.Jne(swallowDoneLabel);

            if (saveVk != 0)
            {
                asm.B(0x81, 0x7c, 0x24, 0x18); asm.U32(saveVk);
                asm.Jne(pfx + "try_load");
                asm.CallAbs(vaQuickSaveFn);
                asm.Jmp(swallowDoneLabel);
            }
            asm.Label(pfx + "try_load");
            if (loadVk != 0)
            {
                asm.CallAbs(vaQuickLoadFn);
            }
            asm.Jmp(swallowDoneLabel);

            asm.Label(pfx + "pop_pass");
            asm.B(0x61); // popad
            asm.Jmp(dispatchLabel);
        }

        // Scans <dir>\M%02u_*.SAV using FindFirstFileA/FindNextFileA and returns highest numeric sequence (0 if none).
        // Input: ecx = 1-based mission index (0..99). Output: eax = maxSeq. Preserves ebx/esi/edi/ebp.
        internal static void EmitFindMaxMissionSeq(
            Asm32 asm, uint fnWsprintfA, uint fnFindFirstFileA, uint fnFindNextFileA, uint fnFindClose,
            uint vaStrDir, uint vaStrPatFmt, uint vaWorkPath, uint vaFindData)
        {
            string pfx = "fms" + asm.Length + "_";
            asm.B(0x53, 0x56, 0x57);                            // push ebx, esi, edi
            asm.B(0x33, 0xff);                                  // edi = maxSeq = 0
            asm.B(0x8b, 0xd9);                                  // ebx = mission1

            // wsprintfA(vaWorkPath, "%s\\M%02u_*.SAV", vaStrDir, mission1)  [__cdecl: add esp, 16]
            asm.B(0x53);                                        // push mission1
            asm.B(0x68); asm.U32(vaStrDir);
            asm.B(0x68); asm.U32(vaStrPatFmt);
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x10);

            // hFind = FindFirstFileA(vaWorkPath, vaFindData)
            asm.B(0x68); asm.U32(vaFindData);
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0xb8); asm.U32(fnFindFirstFileA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xf8, 0xff); asm.Je(pfx + "done");      // INVALID_HANDLE_VALUE
            asm.B(0x8b, 0xf0);                                  // esi = hFind

            asm.Label(pfx + "loop");
            // Skip directories (FILE_ATTRIBUTE_DIRECTORY = 0x10)
            asm.B(0xf6, 0x05); asm.U32(vaFindData); asm.B(0x10);
            asm.Jne(pfx + "next");

            // Validate cFileName (at vaFindData + 0x2C) starts with M/m + 2 chars + '_'
            asm.B(0xba); asm.U32(vaFindData + 44u);             // edx = cFileName
            asm.B(0x8a, 0x1a);                                  // bl = cFileName[0]
            asm.B(0x80, 0xcb, 0x20);                            // tolower
            asm.B(0x80, 0xfb, 0x6d); asm.Jne(pfx + "next");     // 'm'
            asm.B(0x80, 0x7a, 0x03, 0x5f); asm.Jne(pfx + "next"); // '_'
            asm.B(0x83, 0xc2, 0x04);                            // edx = digits start
            asm.B(0x33, 0xc0, 0x33, 0xc9);                      // eax = val = 0, ecx = digitCount = 0

            asm.Label(pfx + "digit");
            asm.B(0x8a, 0x1a);                                  // bl = *edx
            asm.B(0x80, 0xfb, 0x2e); asm.Je(pfx + "end_dig");   // '.'
            asm.B(0x80, 0xeb, 0x30);                            // bl -= '0'
            asm.B(0x80, 0xfb, 0x09); asm.Ja(pfx + "next");      // non-digit
            asm.B(0x3d); asm.U32(200000000u); asm.Ja(pfx + "next"); // overflow guard
            asm.B(0x6b, 0xc0, 0x0a);                            // eax *= 10
            asm.B(0x0f, 0xb6, 0xdb);                            // ebx = (uint)bl
            asm.B(0x03, 0xc3);                                  // eax += ebx
            asm.B(0x41, 0x42);                                  // ecx++, edx++
            asm.Jmp(pfx + "digit");

            asm.Label(pfx + "end_dig");
            asm.B(0x85, 0xc9); asm.Je(pfx + "next");            // require >= 1 digit
            // Confirm exact ".SAV\0" (case-insensitive)
            asm.B(0x8a, 0x5a, 0x01, 0x80, 0xcb, 0x20, 0x80, 0xfb, 0x73); asm.Jne(pfx + "next"); // 's'
            asm.B(0x8a, 0x5a, 0x02, 0x80, 0xcb, 0x20, 0x80, 0xfb, 0x61); asm.Jne(pfx + "next"); // 'a'
            asm.B(0x8a, 0x5a, 0x03, 0x80, 0xcb, 0x20, 0x80, 0xfb, 0x76); asm.Jne(pfx + "next"); // 'v'
            asm.B(0x80, 0x7a, 0x04, 0x00); asm.Jne(pfx + "next");
            asm.B(0x3b, 0xc7); asm.Jbe(pfx + "next");           // if val <= maxSeq skip
            asm.B(0x8b, 0xf8);                                  // maxSeq = val

            asm.Label(pfx + "next");
            asm.B(0x68); asm.U32(vaFindData);
            asm.B(0x56);                                        // push hFind
            asm.B(0xb8); asm.U32(fnFindNextFileA); asm.B(0xff, 0xd0);
            asm.B(0x85, 0xc0); asm.Jne(pfx + "loop");

            asm.B(0x56);                                        // push hFind
            asm.B(0xb8); asm.U32(fnFindClose); asm.B(0xff, 0xd0);

            asm.Label(pfx + "done");
            asm.B(0x8b, 0xc7);                                  // return maxSeq
            asm.B(0x5f, 0x5e, 0x5b, 0xc3);
        }

        // Emits inline ASCIIZ copy from esi -> edi (clobbers al, esi, edi).
        private static void EmitCopyAsciiZ(Asm32 asm)
        {
            string lbl = "cpz" + asm.Length + "_l";
            asm.B(0xfc);                                        // cld
            asm.Label(lbl);
            asm.B(0xac, 0xaa, 0x84, 0xc0);                      // lodsb; stosb; test al, al
            asm.Jne(lbl);
        }

        // Saves to <dir>\M%02u_%03u.SAV using current mission byte (g_MainGame+0x28) + next unused sequence.
        // Never overwrites any existing save file. Preserves ALL GPRs (pushad/popad).
        private static void EmitQuickSaveAction(
            Asm32 asm, uint fnCreateDirectoryA, uint fnGetFileAttributesA, uint fnWsprintfA, uint vaFindMaxSeqFn,
            uint vaStrDir, uint vaStrNameFmt, uint vaWorkPath, uint vaLastPath, uint vaLastMission, uint vaStatusBuf,
            uint vaStrOkFmt, uint vaStrFailFmt)
        {
            string pfx = "qsa" + asm.Length + "_";
            asm.B(0x60); // pushad
            // CreateDirectoryA(dir, NULL)
            asm.B(0x6a, 0x00, 0x68); asm.U32(vaStrDir);
            asm.B(0xb8); asm.U32(fnCreateDirectoryA); asm.B(0xff, 0xd0);

            // mission1 = (*(uint8_t*)(g_MainGame + 0x28)) + 1; clamp >99 -> 0
            asm.B(0xa1); asm.U32(GMainGame);
            asm.B(0x0f, 0xb6, 0x48, 0x28);
            asm.B(0x41);
            asm.B(0x83, 0xf9, 0x63); asm.Jbe(pfx + "mok");
            asm.B(0x33, 0xc9);
            asm.Label(pfx + "mok");
            asm.B(0x8b, 0xd9);                                  // ebx = mission1

            // maxSeq = find_max_mission_seq(ecx = mission1)
            asm.CallAbs(vaFindMaxSeqFn);
            asm.B(0x8d, 0x78, 0x01);                            // edi = seq = maxSeq + 1

            // Find first unused path via GetFileAttributesA (extra zero-overwrite guarantee)
            asm.Label(pfx + "fmt");
            asm.B(0x57);                                        // push seq
            asm.B(0x53);                                        // push mission1
            asm.B(0x68); asm.U32(vaStrDir);
            asm.B(0x68); asm.U32(vaStrNameFmt);
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x14);                            // __cdecl add esp, 20

            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0xb8); asm.U32(fnGetFileAttributesA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xf8, 0xff); asm.Je(pfx + "free");
            asm.B(0x47);                                        // seq++
            asm.Jmp(pfx + "fmt");

            asm.Label(pfx + "free");
            // SaveFile_Save(g_Map, vaWorkPath, GEmptyStr)
            asm.B(0x68); asm.U32(GEmptyStr);
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0x8b, 0x0d); asm.U32(GMap);
            asm.B(0xb8); asm.U32(SaveFileSave); asm.B(0xff, 0xd0);
            asm.B(0x84, 0xc0); asm.Je(pfx + "fail");

            // Remember vaWorkPath + mission byte as latest quick-save path for F9
            asm.B(0xbe); asm.U32(vaWorkPath);
            asm.B(0xbf); asm.U32(vaLastPath);
            EmitCopyAsciiZ(asm);
            asm.B(0xa1); asm.U32(GMainGame);
            asm.B(0x8a, 0x40, 0x28);
            asm.B(0xa2); asm.U32(vaLastMission);

            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0x68); asm.U32(vaStrOkFmt);
            asm.Jmp(pfx + "fmt_status");

            asm.Label(pfx + "fail");
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0x68); asm.U32(vaStrFailFmt);

            asm.Label(pfx + "fmt_status");
            asm.B(0x68); asm.U32(vaStatusBuf);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x0c);                            // __cdecl add esp, 12

            asm.B(0x6a, 0x01, 0x68); asm.U32(vaStatusBuf);
            asm.B(0x8b, 0x0d); asm.U32(GMainGame);
            asm.B(0xb8); asm.U32(MainGameSetStatusText); asm.B(0xff, 0xd0);
            asm.B(0x8b, 0x0d); asm.U32(GMainGame);
            asm.B(0xc6, 0x41, 0x09, 0x01);                      // force redraw
            asm.B(0x61); // popad
            asm.B(0xc3);
        }

        // Use the session's latest save or the highest sequence for the current mission.
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CheckQuickLoad(IntPtr workPath);
        private static CheckQuickLoad s_checkQuickLoad;

        private static void EmitQuickLoadAction(
            Asm32 asm, uint fnGetFileAttributesA, uint fnWsprintfA, uint vaFindMaxSeqFn,
            uint vaStrDir, uint vaStrNameFmt, uint vaWorkPath, uint vaLastPath, uint vaLastMission, uint vaStatusBuf,
            uint vaStrOkFmt, uint vaStrFailFmt, uint vaStrNoneFmt,
            uint vaPostLoadCleanup, bool fixSaveloadState)
        {
            string pfx = "qla" + asm.Length + "_";
            asm.B(0x60); // pushad

            // 1. Prefer vaLastPath if non-empty, belongs to current mission (when fixSaveloadState), and exists on disk
            asm.B(0x80, 0x3d); asm.U32(vaLastPath); asm.B(0x00);
            asm.Je(pfx + "scan");
            if (fixSaveloadState)
            {
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x28);
                asm.B(0x3a, 0x05); asm.U32(vaLastMission);
                asm.Jne(pfx + "scan");
            }
            asm.B(0x68); asm.U32(vaLastPath);
            asm.B(0xb8); asm.U32(fnGetFileAttributesA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xf8, 0xff); asm.Je(pfx + "scan");
            asm.B(0xbe); asm.U32(vaLastPath);
            asm.B(0xbf); asm.U32(vaWorkPath);
            EmitCopyAsciiZ(asm);
            asm.Jmp(pfx + "do_load");

            // 2. Otherwise scan current mission's highest Mxx_NNN.SAV
            asm.Label(pfx + "scan");
            asm.B(0xa1); asm.U32(GMainGame);
            asm.B(0x0f, 0xb6, 0x48, 0x28);
            asm.B(0x41);
            asm.B(0x83, 0xf9, 0x63); asm.Jbe(pfx + "mok");
            asm.B(0x33, 0xc9);
            asm.Label(pfx + "mok");
            asm.B(0x8b, 0xd9);                                  // ebx = mission1
            asm.CallAbs(vaFindMaxSeqFn);
            asm.B(0x85, 0xc0); asm.Je(pfx + "none");
            asm.B(0x50);                                        // push maxSeq
            asm.B(0x53);                                        // push mission1
            asm.B(0x68); asm.U32(vaStrDir);
            asm.B(0x68); asm.U32(vaStrNameFmt);
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x14);                            // __cdecl add esp, 20

            asm.Label(pfx + "do_load");
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.CallAbs(unchecked((uint)Marshal.GetFunctionPointerForDelegate(s_checkQuickLoad).ToInt32()));
            asm.B(0x85, 0xc0); asm.Je(pfx + "fail");
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0x8b, 0x0d); asm.U32(GMap);
            asm.B(0xb8); asm.U32(SaveFileLoad); asm.B(0xff, 0xd0);
            asm.B(0x84, 0xc0); asm.Je(pfx + "fail");

            asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
            asm.B(0x85, 0xc9); asm.Je(pfx + "no_st");
            asm.B(0xb8); asm.U32(StationMgrLoadAssets); asm.B(0xff, 0xd0);
            asm.Label(pfx + "no_st");
            asm.B(0x8b, 0x0d); asm.U32(GMciMusic);
            asm.B(0x85, 0xc9); asm.Je(pfx + "no_mus");
            asm.B(0xb8); asm.U32(MciMusicPlay); asm.B(0xff, 0xd0);
            asm.Label(pfx + "no_mus");
            asm.B(0x8b, 0x0d); asm.U32(GMainGame);
            asm.B(0xc7, 0x41, 0x1c, 0x00, 0x00, 0x00, 0x00);
            if (vaPostLoadCleanup != 0)
            {
                asm.CallAbs(vaPostLoadCleanup);
            }
            if (fixSaveloadState)
            {
                asm.B(0xbe); asm.U32(vaWorkPath);
                asm.B(0xbf); asm.U32(vaLastPath);
                EmitCopyAsciiZ(asm);
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x28);
                asm.B(0xa2); asm.U32(vaLastMission);
            }
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0x68); asm.U32(vaStrOkFmt);
            asm.B(0x68); asm.U32(vaStatusBuf);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x0c);
            asm.Jmp(pfx + "status");

            asm.Label(pfx + "fail");
            asm.B(0x68); asm.U32(vaWorkPath);
            asm.B(0x68); asm.U32(vaStrFailFmt);
            asm.B(0x68); asm.U32(vaStatusBuf);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x0c);
            asm.Jmp(pfx + "status");

            asm.Label(pfx + "none");
            asm.B(0x53);                                        // push mission1
            asm.B(0x68); asm.U32(vaStrDir);
            asm.B(0x68); asm.U32(vaStrNoneFmt);
            asm.B(0x68); asm.U32(vaStatusBuf);
            asm.B(0xb8); asm.U32(fnWsprintfA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x10);

            asm.Label(pfx + "status");
            asm.B(0x6a, 0x01, 0x68); asm.U32(vaStatusBuf);
            asm.B(0x8b, 0x0d); asm.U32(GMainGame);
            asm.B(0xb8); asm.U32(MainGameSetStatusText); asm.B(0xff, 0xd0);
            asm.B(0x8b, 0x0d); asm.U32(GMainGame);
            asm.B(0xc6, 0x41, 0x09, 0x01);                      // force redraw
            asm.B(0x61); // popad
            asm.B(0xc3);
        }

        private static readonly int[] KnownAhelpIds = new[]
        {
            0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,
            20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,
            42,43,44,45,46,47,48,49,58,62,63,64,115,116
        };

        // Computes per-unit campaign first-debut mission index (0..17, or 0xFF if never) from 0.msn..17.msn.
        internal static int BuildHelpUnitTables(string cdDir, out byte[] debutMission256, out byte[] hasAhelp256)
        {
            debutMission256 = new byte[256];
            hasAhelp256 = new byte[256];
            for (int i = 0; i < 256; i++) debutMission256[i] = 0xFF;
            foreach (int id in KnownAhelpIds)
            {
                if (id >= 0 && id < 256) hasAhelp256[id] = 1;
            }
            int found = 0;
            if (string.IsNullOrEmpty(cdDir) || !Directory.Exists(cdDir)) return 0;
            for (int m = 0; m < 18; m++)
            {
                string path = Path.Combine(cdDir, m + ".msn");
                if (!File.Exists(path)) continue;
                try
                {
                    using (var fs = File.OpenRead(path))
                    {
                        if (fs.Length < 0xA948 + 8) continue;
                        byte[] hdr4 = new byte[4];
                        fs.Position = 0xA93C;
                        if (fs.Read(hdr4, 0, 4) != 4) continue;
                        uint s3Off = BitConverter.ToUInt32(hdr4, 0);
                        if (s3Off < 0xA948 || s3Off + 8 > fs.Length) continue;
                        fs.Position = s3Off;
                        byte[] s3Hdr = new byte[8];
                        if (fs.Read(s3Hdr, 0, 8) != 8) continue;
                        int bkCnt = BitConverter.ToUInt16(s3Hdr, 6);
                        if (bkCnt > 256) bkCnt = 256;
                        if (s3Off + 8 + bkCnt > fs.Length) bkCnt = (int)(fs.Length - s3Off - 8);
                        byte[] mask = new byte[bkCnt];
                        int read = fs.Read(mask, 0, bkCnt);
                        for (int id = 0; id < read; id++)
                        {
                            if (mask[id] != 0 && hasAhelp256[id] != 0 && debutMission256[id] == 0xFF)
                            {
                                debutMission256[id] = (byte)m;
                                found++;
                            }
                        }
                    }
                }
                catch { }
            }
            return found;
        }

        // Replaces 0x004078c1 (7 B) in Briefing_Ctor: builds orderedIds = [first-debut units..., older units...]
        // filtered by this[0x13c+id] != 0 && hasAhelp[id] != 0, sets this[0x0c] = orderedIds[0], then calls Help_DrawPage.
        internal static void EmitBriefingReorderHook(
            Asm32 asm, uint vaDebutMission, uint vaHasAhelp, uint vaOrderedIds, uint vaHelpCount, uint vaHelpPos)
        {
            string pfx = "brh" + asm.Length + "_";
            asm.B(0x60);                                        // pushad
            asm.B(0x0f, 0xb6, 0x1d); asm.U32(GCurMission);      // ebx = (uint8_t)g_CurMission
            asm.B(0x33, 0xff);                                  // edi = count = 0

            // Pass 1: units whose debutMission[id] == curMission
            asm.B(0x33, 0xd2);                                  // edx = id = 0
            asm.Label(pfx + "p1");
            asm.B(0x80, 0xbc, 0x16); asm.U32(0x13cu); asm.B(0x00); // cmp byte [esi+edx+0x13c], 0
            asm.Je(pfx + "p1n");
            asm.B(0x80, 0xba); asm.U32(vaHasAhelp); asm.B(0x00);   // cmp byte [edx+vaHasAhelp], 0
            asm.Je(pfx + "p1n");
            asm.B(0x0f, 0xb6, 0x82); asm.U32(vaDebutMission);      // eax = debutMission[edx]
            asm.B(0x3b, 0xc3); asm.Jne(pfx + "p1n");
            asm.B(0x88, 0x97); asm.U32(vaOrderedIds);              // orderedIds[edi] = dl
            asm.B(0x47);                                           // edi++
            asm.Label(pfx + "p1n");
            asm.B(0x42);                                           // edx++
            asm.B(0x81, 0xfa); asm.U32(256u); asm.Jb(pfx + "p1");

            // Pass 2: remaining available units (debutMission[id] != curMission)
            asm.B(0x33, 0xd2);                                     // edx = id = 0
            asm.Label(pfx + "p2");
            asm.B(0x80, 0xbc, 0x16); asm.U32(0x13cu); asm.B(0x00);
            asm.Je(pfx + "p2n");
            asm.B(0x80, 0xba); asm.U32(vaHasAhelp); asm.B(0x00);
            asm.Je(pfx + "p2n");
            asm.B(0x0f, 0xb6, 0x82); asm.U32(vaDebutMission);
            asm.B(0x3b, 0xc3); asm.Je(pfx + "p2n");
            asm.B(0x88, 0x97); asm.U32(vaOrderedIds);
            asm.B(0x47);
            asm.Label(pfx + "p2n");
            asm.B(0x42);
            asm.B(0x81, 0xfa); asm.U32(256u); asm.Jb(pfx + "p2");

            asm.B(0x89, 0x3d); asm.U32(vaHelpCount);               // helpCount = edi
            asm.B(0xc7, 0x05); asm.U32(vaHelpPos); asm.U32(0);     // helpPos = 0
            asm.B(0x85, 0xff); asm.Je(pfx + "done");
            asm.B(0x0f, 0xb6, 0x05); asm.U32(vaOrderedIds);        // eax = orderedIds[0]
            asm.B(0x89, 0x46, 0x0c);                               // this[0x0c] = eax

            asm.Label(pfx + "done");
            asm.B(0x61);                                           // popad
            asm.B(0x8b, 0xce);                                     // mov ecx, esi
            asm.CallAbs(HelpDrawPage);                             // Help_DrawPage(this)
            asm.JmpAbs(0x004078c8u);
        }

        // Replaces 0x0040838b (13 B) in Help_WndProc WM_COMMAND handling: navigates orderedIds[0..helpCount-1]
        // for A_UP (+0x124), A_DOWN (+0x128), A_HOME (+0x12c), A_END (+0x130).
        internal static void EmitHelpNavHook(Asm32 asm, uint vaOrderedIds, uint vaHelpCount, uint vaHelpPos)
        {
            string pfx = "hnv" + asm.Length + "_";
            asm.B(0x8b, 0x0d); asm.U32(vaHelpCount);               // ecx = helpCount
            asm.B(0x85, 0xc9); asm.JccAbs(0x84, 0x00408728u);      // if (helpCount == 0) return 0 (prevent infinite loop)
            asm.B(0x8b, 0x84, 0x24); asm.U32(0x134u);              // eax = lParam (clicked Mitem*)
            asm.B(0x8b, 0x15); asm.U32(vaHelpPos);                 // edx = helpPos

            asm.B(0x3b, 0x86); asm.U32(0x124u); asm.Je(pfx + "up");
            asm.B(0x3b, 0x86); asm.U32(0x128u); asm.Je(pfx + "down");
            asm.B(0x3b, 0x86); asm.U32(0x12cu); asm.Je(pfx + "home");
            asm.B(0x3b, 0x86); asm.U32(0x130u); asm.Je(pfx + "end");
            asm.JmpAbs(0x00408728u);                               // unmatched control -> return 0

            asm.Label(pfx + "up");
            asm.B(0x85, 0xd2); asm.Jne(pfx + "up_dec");
            asm.B(0x8b, 0xd1);                                     // wrap 0 -> count
            asm.Label(pfx + "up_dec");
            asm.B(0x4a);                                           // pos--
            asm.Jmp(pfx + "apply");

            asm.Label(pfx + "down");
            asm.B(0x42);                                           // pos++
            asm.B(0x3b, 0xd1); asm.Jb(pfx + "apply");
            asm.B(0x33, 0xd2);                                     // wrap count -> 0
            asm.Jmp(pfx + "apply");

            asm.Label(pfx + "home");
            asm.B(0x33, 0xd2);                                     // pos = 0
            asm.Jmp(pfx + "apply");

            asm.Label(pfx + "end");
            asm.B(0x8d, 0x51, 0xff);                               // pos = count - 1

            asm.Label(pfx + "apply");
            asm.B(0x89, 0x15); asm.U32(vaHelpPos);
            asm.B(0x0f, 0xb6, 0x82); asm.U32(vaOrderedIds);        // eax = orderedIds[pos]
            asm.B(0x89, 0x46, 0x0c);                               // this[0x0c] = eax
            asm.B(0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00);
            asm.B(0x68); asm.U32(StrHelpClickWav);
            asm.B(0xb9); asm.U32(GAudioMgr);
            asm.CallAbs(AudioPlayWaveFromRes);
            asm.B(0x8b, 0xce);
            asm.CallAbs(HelpDrawPage);
            asm.JmpAbs(0x00408728u);
        }

        // Replaces 0x0040dc4e (15 B) in MainGame_DrawMoneyAndHud.
        // Entry: ecx = min ([esp+0x1c]), edx = hour ([esp+0x18]), edi = totalSec.
        // Computes edi = totalSec - (hour * 60 + min) * 60 and jumps to 0x0040dc5d.
        internal static void EmitFixHudSeconds(Asm32 asm)
        {
            asm.B(0x6b, 0xc2, 0x3c); // imul eax, edx, 60  (hour * 60)
            asm.B(0x03, 0xc1);       // add eax, ecx        (hour * 60 + min)
            asm.B(0x6b, 0xc8, 0x3c); // imul ecx, eax, 60  ((hour * 60 + min) * 60)
            asm.B(0x2b, 0xf9);       // sub edi, ecx        (totalSec - elapsed_whole_mins*60)
            asm.JmpAbs(0x0040dc5du);
        }

        // Standard clipped integer Bresenham line drawer: __cdecl void(int x1, int y1, int x2, int y2, uint16_t color)
        private static void EmitBresenhamDrawLine(Asm32 asm)
        {
            // Prologue: push ebp, ebx, esi, edi; sub esp, 28
            // locals: [esp+0]=pixels, [esp+4]=w, [esp+8]=h, [esp+12]=dx, [esp+16]=dy, [esp+20]=sx, [esp+24]=sy
            // args after 4 pushes + 28 = +44 (0x2c): x1=[esp+0x30], y1=[esp+0x34], x2=[esp+0x38], y2=[esp+0x3c], col=[esp+0x40]
            asm.B(0x55, 0x53, 0x56, 0x57);
            asm.B(0x83, 0xec, 0x1c);
            asm.B(0xa1); asm.U32(GActiveSurface);       // eax = g_ActiveSurface
            asm.B(0x85, 0xc0); asm.Je("dl_ret");
            asm.B(0x80, 0x78, 0x01, 0x02);              // cmp byte [eax+1], 2
            asm.Jne("dl_ret");
            asm.B(0x8b, 0x48, 0x04, 0x89, 0x0c, 0x24);  // pixels = [eax+4]
            asm.B(0x0f, 0xb7, 0x48, 0x08, 0x89, 0x4c, 0x24, 0x04); // w
            asm.B(0x0f, 0xb7, 0x48, 0x0a, 0x89, 0x4c, 0x24, 0x08); // h
            // edi = x1, esi = y1
            asm.B(0x8b, 0x7c, 0x24, 0x30);
            asm.B(0x8b, 0x74, 0x24, 0x34);
            // dx = abs(x2 - x1), sx = x1 < x2 ? 1 : -1
            asm.B(0x8b, 0x44, 0x24, 0x38, 0x2b, 0xc7);  // eax = x2 - x1
            asm.B(0xbb); asm.U32(1);                    // ebx = 1
            asm.B(0x85, 0xc0); asm.Jge("dl_dxpos");
            asm.B(0xf7, 0xd8, 0xf7, 0xdb);              // neg eax; neg ebx
            asm.Label("dl_dxpos");
            asm.B(0x89, 0x44, 0x24, 0x0c);              // [esp+12] = dx
            asm.B(0x89, 0x5c, 0x24, 0x14);              // [esp+20] = sx
            // dy = -abs(y2 - y1), sy = y1 < y2 ? 1 : -1
            asm.B(0x8b, 0x44, 0x24, 0x3c, 0x2b, 0xc6);  // eax = y2 - y1
            asm.B(0xbb); asm.U32(1);
            asm.B(0x85, 0xc0); asm.Jge("dl_dypos");
            asm.B(0xf7, 0xd8, 0xf7, 0xdb);
            asm.Label("dl_dypos");
            asm.B(0xf7, 0xd8);                          // dy = -abs(...)
            asm.B(0x89, 0x44, 0x24, 0x10);              // [esp+16] = dy
            asm.B(0x89, 0x5c, 0x24, 0x18);              // [esp+24] = sy
            // ebp = err = dx + dy
            asm.B(0x8b, 0x6c, 0x24, 0x0c, 0x03, 0x6c, 0x24, 0x10);

            asm.Label("dl_loop");
            // if (0 <= edi < w && 0 <= esi < h) plot
            asm.B(0x85, 0xff); asm.Jl("dl_skip");
            asm.B(0x3b, 0x7c, 0x24, 0x04); asm.Jge("dl_skip");
            asm.B(0x85, 0xf6); asm.Jl("dl_skip");
            asm.B(0x3b, 0x74, 0x24, 0x08); asm.Jge("dl_skip");
            asm.B(0x8b, 0x44, 0x24, 0x04);              // eax = w
            asm.B(0x0f, 0xaf, 0xc6);                    // imul eax, esi
            asm.B(0x03, 0xc7);                          // add eax, edi
            asm.B(0x8b, 0x0c, 0x24);                    // ecx = pixels
            asm.B(0x66, 0x8b, 0x5c, 0x24, 0x40);        // mov bx, [esp+0x40] (color)
            asm.B(0x66, 0x89, 0x1c, 0x41);              // mov [ecx + eax*2], bx

            asm.Label("dl_skip");
            // if (x == x2 && y == y2) break
            asm.B(0x3b, 0x7c, 0x24, 0x38); asm.Jne("dl_step");
            asm.B(0x3b, 0x74, 0x24, 0x3c); asm.Je("dl_ret");

            asm.Label("dl_step");
            asm.B(0x89, 0xea);                   // mov edx, ebp (err)
            asm.B(0x01, 0xd2);                   // add edx, edx (e2 = 2 * err)
            asm.B(0x3b, 0x54, 0x24, 0x10);       // cmp edx, dy
            asm.Jl("dl_no_x");
            asm.B(0x03, 0x6c, 0x24, 0x10);       // err += dy
            asm.B(0x03, 0x7c, 0x24, 0x14);       // x += sx
            asm.Label("dl_no_x");
            asm.B(0x3b, 0x54, 0x24, 0x0c);       // cmp edx, dx
            asm.Jg("dl_no_y");
            asm.B(0x03, 0x6c, 0x24, 0x0c);       // err += dx
            asm.B(0x03, 0x74, 0x24, 0x18);       // y += sy
            asm.Label("dl_no_y");
            asm.Jmp("dl_loop");

            asm.Label("dl_ret");
            asm.B(0x83, 0xc4, 0x1c);             // add esp, 28
            asm.B(0x5f, 0x5e, 0x5b, 0x5d);       // pop edi, esi, ebx, ebp
            asm.B(0xc3);                         // ret
        }

        private static void EmitFlcDecodeColor256(Asm32 asm)
        {
            // __thiscall void FLC_DecodeColor256(void* this = ecx, const uint8_t* data = [esp+4])
            asm.B(0x53, 0x55, 0x56, 0x57);             // push ebx, ebp, esi, edi
            asm.B(0x8b, 0x74, 0x24, 0x14);             // esi = data
            asm.B(0x85, 0xf6); asm.Je("flc_done");     // if (!data) return
            asm.B(0x8b, 0x99); asm.U32(0x1b4);         // ebx = *(uint8_t**)(this + 0x1b4)
            asm.B(0x85, 0xdb); asm.Je("flc_done");
            asm.B(0x0f, 0xb7, 0x2e);                   // movzx ebp, word [esi] (packets)
            asm.B(0x83, 0xc6, 0x02);                   // esi += 2
            asm.B(0x33, 0xff);                         // edi = colorIdx = 0
            asm.B(0x85, 0xed); asm.Je("flc_done");
            asm.Label("flc_pkt");
            asm.B(0x0f, 0xb6, 0x06);                   // al = skip = [esi]
            asm.B(0x0f, 0xb6, 0x4e, 0x01);             // ecx = count = [esi+1]
            asm.B(0x83, 0xc6, 0x02);                   // esi += 2
            asm.B(0x03, 0xf8);                         // colorIdx += skip
            asm.B(0x85, 0xc9); asm.Jne("flc_cnt_ok");
            asm.B(0xb9); asm.U32(256);                 // count==0 -> 256
            asm.Label("flc_cnt_ok");
            asm.Label("flc_rgb");
            asm.B(0x81, 0xff); asm.U32(256);           // cmp edi, 256
            asm.Jge("flc_skip3");
            asm.B(0x8a, 0x06, 0x88, 0x04, 0xbb);       // mov al, [esi];   mov [ebx + edi*4], al
            asm.B(0x8a, 0x46, 0x01, 0x88, 0x44, 0xbb, 0x01); // mov [ebx + edi*4 + 1], al
            asm.B(0x8a, 0x46, 0x02, 0x88, 0x44, 0xbb, 0x02); // mov [ebx + edi*4 + 2], al
            asm.Label("flc_skip3");
            asm.B(0x83, 0xc6, 0x03);                   // esi += 3
            asm.B(0x47);                               // edi++
            asm.B(0x49);                               // ecx--
            asm.Jne("flc_rgb");
            asm.B(0x4d);                               // ebp--
            asm.Jne("flc_pkt");
            asm.Label("flc_done");
            asm.B(0x5f, 0x5e, 0x5d, 0x5b);
            asm.B(0xc2, 0x04, 0x00);                   // ret 4
        }

        // Clean TextOutA(hdc, x, y, lpStr, c) -> MultiByteToWideChar(936) -> TextOutW
        private static void EmitTextOutAHook(Asm32 asm, uint fnMb2Wc, uint fnTextOutW, uint iatTextOutA)
        {
            // args: [esp+4]=hdc, [esp+8]=x, [esp+12]=y, [esp+16]=lpStr, [esp+20]=c
            asm.B(0x56, 0x57);                         // push esi, edi (+8)
            asm.B(0x8b, 0x74, 0x24, 0x18);             // esi = lpStr
            asm.B(0x8b, 0x7c, 0x24, 0x1c);             // edi = c
            asm.B(0x85, 0xf6); asm.Je("to_orig");
            asm.B(0x85, 0xff); asm.Jle("to_orig");
            asm.B(0x81, 0xff); asm.U32(512); asm.Jg("to_orig");
            asm.B(0x81, 0xec); asm.U32(0x404);         // sub esp, 0x404 (wbuf[512])
            // MultiByteToWideChar(936, 0, esi, edi, esp, 512)
            asm.B(0x68); asm.U32(512);
            asm.B(0x8d, 0x44, 0x24, 0x04, 0x50);       // lea eax, [esp+4]; push eax
            asm.B(0x57, 0x56, 0x6a, 0x00, 0x68); asm.U32(936);
            asm.B(0xb8); asm.U32(fnMb2Wc); asm.B(0xff, 0xd0);
            asm.B(0x85, 0xc0); asm.Je("to_fallback");
            // TextOutW(hdc, x, y, wbuf, wlen) -> args shifted by 0x404 + 8 = 0x40c
            asm.B(0x50);                               // wlen (+4 -> 0x410)
            asm.B(0x8d, 0x4c, 0x24, 0x04, 0x51);       // wbuf (+8 -> 0x414)
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x414 + 0x0c); // y
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x418 + 0x08); // x
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x41c + 0x04); // hdc
            asm.B(0xb8); asm.U32(fnTextOutW); asm.B(0xff, 0xd0);
            asm.B(0x81, 0xc4); asm.U32(0x404);
            asm.B(0x5f, 0x5e);
            asm.B(0xc2, 0x14, 0x00);                   // ret 20
            asm.Label("to_fallback");
            asm.B(0x81, 0xc4); asm.U32(0x404);
            asm.Label("to_orig");
            asm.B(0x5f, 0x5e);
            asm.B(0xff, 0x25); asm.U32(iatTextOutA);   // jmp dword ptr [IAT TextOutA]
        }

        // Clean GetTextExtentPointA(hdc, lpStr, c, lpSize) -> MultiByteToWideChar(936) -> GetTextExtentPoint32W
        private static void EmitGetTextExtentAHook(Asm32 asm, uint fnMb2Wc, uint fnExtentW, uint iatExtentA)
        {
            // args: [esp+4]=hdc, [esp+8]=lpStr, [esp+12]=c, [esp+16]=lpSize
            asm.B(0x56, 0x57);                         // +8
            asm.B(0x8b, 0x74, 0x24, 0x10);             // esi = lpStr
            asm.B(0x8b, 0x7c, 0x24, 0x14);             // edi = c
            asm.B(0x85, 0xf6); asm.Je("ex_orig");
            asm.B(0x85, 0xff); asm.Jle("ex_orig");
            asm.B(0x81, 0xff); asm.U32(512); asm.Jg("ex_orig");
            asm.B(0x81, 0xec); asm.U32(0x404);
            asm.B(0x68); asm.U32(512);
            asm.B(0x8d, 0x44, 0x24, 0x04, 0x50);
            asm.B(0x57, 0x56, 0x6a, 0x00, 0x68); asm.U32(936);
            asm.B(0xb8); asm.U32(fnMb2Wc); asm.B(0xff, 0xd0);
            asm.B(0x85, 0xc0); asm.Je("ex_fallback");
            // GetTextExtentPoint32W(hdc, wbuf, wlen, lpSize)
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x404 + 0x18); // lpSize
            asm.B(0x50);                                     // wlen (+4)
            asm.B(0x8d, 0x4c, 0x24, 0x08, 0x51);             // wbuf (+8)
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x404 + 0x0c + 0x0c); // hdc
            asm.B(0xb8); asm.U32(fnExtentW); asm.B(0xff, 0xd0);
            asm.B(0x81, 0xc4); asm.U32(0x404);
            asm.B(0x5f, 0x5e);
            asm.B(0xc2, 0x10, 0x00);                   // ret 16
            asm.Label("ex_fallback");
            asm.B(0x81, 0xc4); asm.U32(0x404);
            asm.Label("ex_orig");
            asm.B(0x5f, 0x5e);
            asm.B(0xff, 0x25); asm.U32(iatExtentA);    // jmp dword ptr [IAT GetTextExtentPointA]
        }

        // Clean MessageBoxA(hWnd, lpText, lpCap, uType) -> MultiByteToWideChar(936) -> MessageBoxW
        private static void EmitMessageBoxAHook(Asm32 asm, uint fnMb2Wc, uint fnMsgW)
        {
            // args: [esp+4]=hWnd, [esp+8]=lpText, [esp+12]=lpCap, [esp+16]=uType
            asm.B(0x56, 0x57);                         // +8
            asm.B(0x81, 0xec); asm.U32(0x800);         // [esp..0x400]=wText(512 WCHAR), [esp+0x400..0x800]=wCap(512 WCHAR)
            // Zero first WCHAR of both buffers
            asm.B(0x66, 0xc7, 0x04, 0x24, 0x00, 0x00);
            asm.B(0x66, 0xc7, 0x84, 0x24); asm.U32(0x400); asm.B(0x00, 0x00);
            // Convert lpText if != NULL
            asm.B(0x8b, 0xb4, 0x24); asm.U32(0x810);   // lpText
            asm.B(0x85, 0xf6); asm.Je("mb_cap");
            asm.B(0x68); asm.U32(511);
            asm.B(0x8d, 0x44, 0x24, 0x04, 0x50);
            asm.B(0x6a, 0xff, 0x56, 0x6a, 0x00, 0x68); asm.U32(936);
            asm.B(0xb8); asm.U32(fnMb2Wc); asm.B(0xff, 0xd0);
            asm.B(0x66, 0xc7, 0x84, 0x24); asm.U32(0x3fe); asm.B(0x00, 0x00); // guarantee NUL terminator
            asm.Label("mb_cap");
            // Convert lpCap if != NULL
            asm.B(0x8b, 0xbc, 0x24); asm.U32(0x814);   // lpCap
            asm.B(0x85, 0xff); asm.Je("mb_call");
            asm.B(0x68); asm.U32(511);
            asm.B(0x8d, 0x84, 0x24); asm.U32(0x404); asm.B(0x50);
            asm.B(0x6a, 0xff, 0x57, 0x6a, 0x00, 0x68); asm.U32(936);
            asm.B(0xb8); asm.U32(fnMb2Wc); asm.B(0xff, 0xd0);
            asm.B(0x66, 0xc7, 0x84, 0x24); asm.U32(0x7fe); asm.B(0x00, 0x00); // guarantee NUL terminator
            asm.Label("mb_call");
            // MessageBoxW(hWnd, wText, wCap, uType)
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x818);         // uType
            asm.B(0x8d, 0x84, 0x24); asm.U32(0x404); asm.B(0x50); // wCap (+4)
            asm.B(0x8d, 0x44, 0x24, 0x08, 0x50);             // wText (+8)
            asm.B(0xff, 0xb4, 0x24); asm.U32(0x80c + 0x0c);  // hWnd (+12)
            asm.B(0xb8); asm.U32(fnMsgW); asm.B(0xff, 0xd0);
            asm.B(0x81, 0xc4); asm.U32(0x800);
            asm.B(0x5f, 0x5e);
            asm.B(0xc2, 0x10, 0x00);                   // ret 16
        }

        // Replaces Engine_SetDisplayMode resMode==2 block (0x00440822..0x00440848, 38 B).
        // Entry: eax=IDirectDraw*, esi=g_Engine, ebp=0.
        // Exit : jumps to 0x0044089e with eax=HRESULT, esi=g_Engine, ebp=0.
        internal static void EmitHiResSetDisplayMode(
            Asm32 asm, bool resAuto, int cfgW, int cfgH, bool windowed,
            uint fnGetSystemMetrics, uint fnSystemParamsInfoA, uint fnAdjustWindowRectEx,
            uint vaScreenSize, uint vaResW, uint vaResH, uint vaForceFullDirty, uint vaWorkRect, uint vaPadRect)
        {
            string pfx = "hsm" + asm.Length + "_";
            asm.B(0x53, 0x57, 0x50); // push ebx, edi, eax (save IDirectDraw*)

            if (resAuto)
            {
                // Resolve inside Lord2.exe's DPI context so auto matches DdrawProxy pixel-for-pixel
                asm.B(0x6a, 0x00, 0xb8); asm.U32(fnGetSystemMetrics); asm.B(0xff, 0xd0); // SM_CXSCREEN
                asm.B(0x8b, 0xd8);                                                        // ebx = w
                asm.B(0x6a, 0x01, 0xb8); asm.U32(fnGetSystemMetrics); asm.B(0xff, 0xd0); // SM_CYSCREEN
                asm.B(0x8b, 0xf8);                                                        // edi = h
                if (windowed)
                {
                    // SPI_GETWORKAREA (0x30)
                    asm.B(0x6a, 0x00);
                    asm.B(0x68); asm.U32(vaWorkRect);
                    asm.B(0x6a, 0x00, 0x6a, 0x30);
                    asm.B(0xb8); asm.U32(fnSystemParamsInfoA); asm.B(0xff, 0xd0);
                    asm.B(0x85, 0xc0); asm.Je(pfx + "clamp");
                    // AdjustWindowRectEx(&padRect, WS_OVERLAPPED|CAPTION|SYSMENU|MINIMIZEBOX|VISIBLE, FALSE, 0)
                    asm.B(0x33, 0xc0);
                    asm.B(0xa3); asm.U32(vaPadRect);
                    asm.B(0xa3); asm.U32(vaPadRect + 4);
                    asm.B(0xa3); asm.U32(vaPadRect + 8);
                    asm.B(0xa3); asm.U32(vaPadRect + 12);
                    asm.B(0x6a, 0x00, 0x6a, 0x00);
                    asm.B(0x68); asm.U32(0x10CA0000u);
                    asm.B(0x68); asm.U32(vaPadRect);
                    asm.B(0xb8); asm.U32(fnAdjustWindowRectEx); asm.B(0xff, 0xd0);
                    // availW = (work.right - work.left) - (pad.right - pad.left)
                    asm.B(0xa1); asm.U32(vaWorkRect + 8);
                    asm.B(0x2b, 0x05); asm.U32(vaWorkRect);
                    asm.B(0x2b, 0x05); asm.U32(vaPadRect + 8);
                    asm.B(0x03, 0x05); asm.U32(vaPadRect);
                    asm.B(0x3b, 0xc3); asm.Jge(pfx + "wk_w_ok");
                    asm.B(0x8b, 0xd8);
                    asm.Label(pfx + "wk_w_ok");
                    // availH = (work.bottom - work.top) - (pad.bottom - pad.top)
                    asm.B(0xa1); asm.U32(vaWorkRect + 12);
                    asm.B(0x2b, 0x05); asm.U32(vaWorkRect + 4);
                    asm.B(0x2b, 0x05); asm.U32(vaPadRect + 12);
                    asm.B(0x03, 0x05); asm.U32(vaPadRect + 4);
                    asm.B(0x3b, 0xc7); asm.Jge(pfx + "clamp");
                    asm.B(0x8b, 0xf8);
                }
                asm.Label(pfx + "clamp");
                // Clamp w to [640, 3840], even
                asm.B(0x81, 0xfb); asm.U32(MinBattleW); asm.Jge(pfx + "wmin");
                asm.B(0xbb); asm.U32(MinBattleW);
                asm.Label(pfx + "wmin");
                asm.B(0x81, 0xfb); asm.U32(MaxBattleW); asm.Jle(pfx + "wmax");
                asm.B(0xbb); asm.U32(MaxBattleW);
                asm.Label(pfx + "wmax");
                asm.B(0x83, 0xe3, 0xfe); // and ebx, ~1
                // Clamp h to [480, 2160], even
                asm.B(0x81, 0xff); asm.U32(MinBattleH); asm.Jge(pfx + "hmin");
                asm.B(0xbf); asm.U32(MinBattleH);
                asm.Label(pfx + "hmin");
                asm.B(0x81, 0xff); asm.U32(MaxBattleH); asm.Jle(pfx + "hmax");
                asm.B(0xbf); asm.U32(MaxBattleH);
                asm.Label(pfx + "hmax");
                asm.B(0x83, 0xe7, 0xfe); // and edi, ~1
            }
            else
            {
                asm.B(0xbb); asm.U32((uint)cfgW);
                asm.B(0xbf); asm.U32((uint)cfgH);
            }

            // Store resolved dimensions
            asm.B(0x89, 0x1d); asm.U32(vaResW);
            asm.B(0x89, 0x3d); asm.U32(vaResH);

            // Force full-frame dirty=1 for all custom high-res modes (>800x600 or non-40px aligned)
            // to bypass the untested dirty==2 partial-tile path (observed AV at 0x004384D1 in 1600x1200).
            asm.B(0xc6, 0x05); asm.U32(vaForceFullDirty); asm.B(0x01);
            asm.B(0x81, 0xfb); asm.U32(800); asm.Ja(pfx + "ff_done");
            asm.B(0x81, 0xff); asm.U32(600); asm.Ja(pfx + "ff_done");
            asm.B(0x8b, 0xc3, 0x33, 0xd2, 0xb9); asm.U32(40); asm.B(0xf7, 0xf1); // w % 40
            asm.B(0x85, 0xd2); asm.Jne(pfx + "ff_done");
            asm.B(0x8b, 0xc7, 0x33, 0xd2, 0xb9); asm.U32(40); asm.B(0xf7, 0xf1); // h % 40
            asm.B(0x85, 0xd2); asm.Jne(pfx + "ff_done");
            asm.B(0xc6, 0x05); asm.U32(vaForceFullDirty); asm.B(0x00);
            asm.Label(pfx + "ff_done");

            // Call IDirectDraw::SetDisplayMode(dd, w, h, 16)
            asm.B(0x58);                                     // pop eax (IDirectDraw*)
            asm.B(0x8b, 0x10);                               // mov edx, [eax]
            asm.B(0x6a, 0x10);                               // bpp = 16
            asm.B(0x57);                                     // h
            asm.B(0x53);                                     // w
            asm.B(0x50);                                     // this (IDirectDraw*)
            asm.B(0xff, 0x52, 0x54);                         // call [edx+0x54]

            // g_ScreenSize = (h << 16) | w
            asm.B(0x66, 0x89, 0x1d); asm.U32(vaScreenSize);
            asm.B(0x66, 0x89, 0x3d); asm.U32(vaScreenSize + 2);

            asm.B(0x5f, 0x5b);                               // pop edi, ebx
            asm.JmpAbs(0x0044089eu);
        }

        // Guard for MainGame_MarkDirtyRect (0x40fdf0) and MainGame_MarkSelectionBoxDirty (0x40ff70).
        // Entry: ecx=this, 4 stack args (ret 0x10). Replaces first 11 bytes of original prologue.
        private static void EmitMarkDirtyGuard(Asm32 asm, uint vaForceFullDirty, uint vaOrigCont)
        {
            string pfx = "mdg" + asm.Length + "_";
            asm.B(0x80, 0x3d); asm.U32(vaForceFullDirty); asm.B(0x00);
            asm.Je(pfx + "orig");
            asm.B(0x80, 0x79, 0x09, 0x01);       // cmp byte [ecx+9], 1
            asm.Je(pfx + "ret0");
            asm.B(0xc6, 0x41, 0x09, 0x01);       // mov byte [ecx+9], 1
            asm.B(0xb0, 0x01);                   // mov al, 1
            asm.B(0xc2, 0x10, 0x00);             // ret 0x10
            asm.Label(pfx + "ret0");
            asm.B(0x32, 0xc0);                   // xor al, al
            asm.B(0xc2, 0x10, 0x00);             // ret 0x10
            asm.Label(pfx + "orig");
            asm.B(0x51, 0x53, 0x55, 0x56, 0x57, 0x8b, 0xf9, 0x89, 0x7c, 0x24, 0x10);
            asm.JmpAbs(vaOrigCont);
        }

        // Resizes MapMgr->ground (ebp+0x18) when smaller than viewport+2 so Map_RenderViewport never underflows.
        // Uses uniform aspect-preserving cover scaling (zero stretching) with bilinear RGB565 interpolation.
        // Replaces 5 B at 0x00416467 (mov al, [g_ScanlineBright]).
        internal static void EmitGroundResizeCave(
            Asm32 asm, uint vaScreenSize, uint vaEngine, uint vaScanlineBright,
            uint fnNew, uint fnDelete, uint fnSurfaceCtor, uint fnSurfaceDtor,
            uint vaSrcW, uint vaSrcH, uint vaDstW, uint vaDstH, uint vaSrcPix, uint vaDstPix, uint vaNewSurf,
            uint vaStepX, uint vaStepY, uint vaFy, uint vaFx, uint vaRowIdx, uint vaColIdx,
            uint vaTx, uint vaTy, uint vaItx, uint vaIty, uint vaRow0, uint vaRow1,
            uint vaP00, uint vaP01, uint vaP10, uint vaP11, uint vaDstRow)
        {
            string pfx = "grs" + asm.Length + "_";
            asm.B(0x60); // pushad
            asm.B(0x8b, 0x5d, 0x18);                         // ebx = [ebp+0x18] (oldSurf)
            asm.B(0x85, 0xdb); asm.Je(pfx + "skip");
            asm.B(0x8b, 0x43, 0x04);                         // eax = oldSurf->pixels
            asm.B(0x85, 0xc0); asm.Je(pfx + "skip");
            asm.B(0xa3); asm.U32(vaSrcPix);

            asm.B(0x0f, 0xb7, 0x43, 0x08);                   // srcW
            asm.B(0xa3); asm.U32(vaSrcW);
            asm.B(0x0f, 0xb7, 0x4b, 0x0a);                   // srcH
            asm.B(0xa3); asm.U32(vaSrcH);
            asm.B(0x83, 0xf8, 0x02); asm.Jl(pfx + "skip");
            asm.B(0x83, 0xf9, 0x02); asm.Jl(pfx + "skip");

            // viewW = [g_ScreenSize], viewH = [g_ScreenSize+2]
            asm.B(0x0f, 0xb7, 0x35); asm.U32(vaScreenSize);
            asm.B(0x0f, 0xb7, 0x3d); asm.U32(vaScreenSize + 2);
            // Resize only if srcW <= viewW + 1 || srcH <= viewH + 1
            asm.B(0x8d, 0x56, 0x01);                         // viewW + 1
            asm.B(0x3b, 0xc2); asm.Jle(pfx + "need");
            asm.B(0x8d, 0x57, 0x01);                         // viewH + 1
            asm.B(0x3b, 0xca); asm.Jg(pfx + "skip");

            asm.Label(pfx + "need");
            // needW = viewW + 200 (esi), needH = viewH + 200 (edi)
            asm.B(0x81, 0xc6); asm.U32(200);
            asm.B(0x81, 0xc7); asm.U32(200);
            // candH = (needW * srcH + srcW - 1) / srcW
            asm.B(0x8b, 0xc6);
            asm.B(0xf7, 0x25); asm.U32(vaSrcH);
            asm.B(0x03, 0x05); asm.U32(vaSrcW);
            asm.B(0x48, 0x83, 0xd2, 0x00);
            asm.B(0xf7, 0x35); asm.U32(vaSrcW);              // eax = candH
            asm.B(0x3b, 0xc7); asm.Jge(pfx + "dh_ok");
            asm.B(0x8b, 0xc7);                               // max(needH, candH)
            asm.Label(pfx + "dh_ok");
            asm.B(0xa3); asm.U32(vaDstH);
            // candW = (needH * srcW + srcH - 1) / srcH
            asm.B(0x8b, 0xc7);
            asm.B(0xf7, 0x25); asm.U32(vaSrcW);
            asm.B(0x03, 0x05); asm.U32(vaSrcH);
            asm.B(0x48, 0x83, 0xd2, 0x00);
            asm.B(0xf7, 0x35); asm.U32(vaSrcH);              // eax = candW
            asm.B(0x3b, 0xc6); asm.Jge(pfx + "dw_ok");
            asm.B(0x8b, 0xc6);                               // max(needW, candW)
            asm.Label(pfx + "dw_ok");
            asm.B(0x40, 0x83, 0xe0, 0xfe);                   // round up to even width
            asm.B(0xa3); asm.U32(vaDstW);

            // Safety cap: don't exceed 8192x8192 (~128 MB)
            asm.B(0x3d); asm.U32(8192); asm.Ja(pfx + "skip");
            asm.B(0x81, 0x3d); asm.U32(vaDstH); asm.U32(8192); asm.Ja(pfx + "skip");

            // Allocate new Surface via game's own allocator & ctor
            asm.B(0x6a, 0x2c);
            asm.B(0xb8); asm.U32(fnNew); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x04);
            asm.B(0x85, 0xc0); asm.Je(pfx + "skip");
            asm.B(0x6a, 0x00);                               // extBuf = NULL
            asm.B(0xff, 0x35); asm.U32(vaDstH);
            asm.B(0xff, 0x35); asm.U32(vaDstW);
            asm.B(0x6a, 0x02);                               // type = 2
            asm.B(0x8b, 0xc8);
            asm.B(0xb8); asm.U32(fnSurfaceCtor); asm.B(0xff, 0xd0);
            asm.B(0x85, 0xc0); asm.Je(pfx + "skip");
            asm.B(0x8b, 0x48, 0x04);                         // dstPix
            asm.B(0x85, 0xc9); asm.Je(pfx + "free_fail");
            asm.B(0xa3); asm.U32(vaNewSurf);
            asm.B(0x89, 0x0d); asm.U32(vaDstPix);

            // Precompute 16.16 fixed-point steps: step = ((src - 1) << 16) / (dst - 1)
            asm.B(0xa1); asm.U32(vaSrcW); asm.B(0x48, 0xc1, 0xe0, 0x10, 0x33, 0xd2);
            asm.B(0x8b, 0x0d); asm.U32(vaDstW); asm.B(0x49, 0xf7, 0xf1);
            asm.B(0xa3); asm.U32(vaStepX);
            asm.B(0xa1); asm.U32(vaSrcH); asm.B(0x48, 0xc1, 0xe0, 0x10, 0x33, 0xd2);
            asm.B(0x8b, 0x0d); asm.U32(vaDstH); asm.B(0x49, 0xf7, 0xf1);
            asm.B(0xa3); asm.U32(vaStepY);

            // Check if RGB565 (R=0xf800, G=0x07e0, B=0x001f); else nearest-neighbor fallback
            asm.B(0x66, 0x81, 0x3d); asm.U32(vaEngine + 0x30b4); asm.B(0x00, 0xf8);
            asm.Jne(pfx + "nearest");
            asm.B(0x66, 0x81, 0x3d); asm.U32(vaEngine + 0x30b6); asm.B(0xe0, 0x07);
            asm.Jne(pfx + "nearest");
            asm.B(0x66, 0x81, 0x3d); asm.U32(vaEngine + 0x30b8); asm.B(0x1f, 0x00);
            asm.Jne(pfx + "nearest");

            // Bilinear RGB565 scaling loop
            asm.B(0x33, 0xc0);
            asm.B(0xa3); asm.U32(vaFy);
            asm.B(0xa3); asm.U32(vaRowIdx);
            asm.B(0xa1); asm.U32(vaDstPix);
            asm.B(0xa3); asm.U32(vaDstRow);

            asm.Label(pfx + "y_loop");
            asm.B(0xa1); asm.U32(vaFy);
            asm.B(0x8b, 0xd0, 0xc1, 0xea, 0x10);             // sy0 = fy >> 16
            asm.B(0xc1, 0xe8, 0x08, 0x25); asm.U32(0xff);    // ty = (fy >> 8) & 0xff
            asm.B(0xa3); asm.U32(vaTy);
            asm.B(0xb9); asm.U32(256); asm.B(0x2b, 0xc8);    // ity = 256 - ty
            asm.B(0x89, 0x0d); asm.U32(vaIty);
            // sy1 = min(sy0 + 1, srcH - 1)
            asm.B(0x8d, 0x4a, 0x01);
            asm.B(0x8b, 0x35); asm.U32(vaSrcH); asm.B(0x4e);
            asm.B(0x3b, 0xce); asm.Jle(pfx + "sy1_ok");
            asm.B(0x8b, 0xce);
            asm.Label(pfx + "sy1_ok");
            // row0 = srcPix + sy0 * srcW * 2; row1 = srcPix + sy1 * srcW * 2
            asm.B(0x8b, 0x35); asm.U32(vaSrcW);
            asm.B(0x8b, 0xc2, 0x0f, 0xaf, 0xc6, 0xd1, 0xe0, 0x03, 0x05); asm.U32(vaSrcPix);
            asm.B(0xa3); asm.U32(vaRow0);
            asm.B(0x8b, 0xc1, 0x0f, 0xaf, 0xc6, 0xd1, 0xe0, 0x03, 0x05); asm.U32(vaSrcPix);
            asm.B(0xa3); asm.U32(vaRow1);

            asm.B(0x33, 0xc0);
            asm.B(0xa3); asm.U32(vaFx);
            asm.B(0xa3); asm.U32(vaColIdx);
            asm.B(0x8b, 0x3d); asm.U32(vaDstRow);            // edi = dst pixel ptr

            asm.Label(pfx + "x_loop");
            asm.B(0xa1); asm.U32(vaFx);
            asm.B(0x8b, 0xd0, 0xc1, 0xea, 0x10);             // sx0 = fx >> 16
            asm.B(0xc1, 0xe8, 0x08, 0x25); asm.U32(0xff);    // tx = (fx >> 8) & 0xff
            asm.B(0xa3); asm.U32(vaTx);
            asm.B(0xb9); asm.U32(256); asm.B(0x2b, 0xc8);    // itx = 256 - tx
            asm.B(0x89, 0x0d); asm.U32(vaItx);
            // sx1 = min(sx0 + 1, srcW - 1)
            asm.B(0x8d, 0x4a, 0x01);
            asm.B(0x8b, 0x35); asm.U32(vaSrcW); asm.B(0x4e);
            asm.B(0x3b, 0xce); asm.Jle(pfx + "sx1_ok");
            asm.B(0x8b, 0xce);
            asm.Label(pfx + "sx1_ok");
            // Fetch 4 16bpp pixels (edx=sx0, ecx=sx1)
            asm.B(0x8b, 0x35); asm.U32(vaRow0);              // esi = row0
            asm.B(0x0f, 0xb7, 0x04, 0x56);                   // eax = p00 = *(uint16*)(esi + edx*2)
            asm.B(0xa3); asm.U32(vaP00);
            asm.B(0x0f, 0xb7, 0x04, 0x4e);                   // eax = p01 = *(uint16*)(esi + ecx*2)
            asm.B(0xa3); asm.U32(vaP01);
            asm.B(0x8b, 0x35); asm.U32(vaRow1);              // esi = row1
            asm.B(0x0f, 0xb7, 0x04, 0x56);                   // eax = p10 = *(uint16*)(esi + edx*2)
            asm.B(0xa3); asm.U32(vaP10);
            asm.B(0x0f, 0xb7, 0x04, 0x4e);                   // eax = p11 = *(uint16*)(esi + ecx*2)
            asm.B(0xa3); asm.U32(vaP11);

            // Blend R (>>11, 5-bit): result packed into ebx (<<11)
            EmitBilinearChan565(asm, 11, 0x1fu, vaP00, vaP01, vaP10, vaP11, vaTx, vaItx, vaTy, vaIty);
            asm.B(0xc1, 0xe0, 0x0b);                         // shl eax, 11
            asm.B(0x8b, 0xd8);                               // mov ebx, eax
            // Blend G (>>5, 6-bit)
            EmitBilinearChan565(asm, 5, 0x3fu, vaP00, vaP01, vaP10, vaP11, vaTx, vaItx, vaTy, vaIty);
            asm.B(0xc1, 0xe0, 0x05);                         // shl eax, 5
            asm.B(0x0b, 0xd8);                               // or ebx, eax
            // Blend B (>>0, 5-bit)
            EmitBilinearChan565(asm, 0, 0x1fu, vaP00, vaP01, vaP10, vaP11, vaTx, vaItx, vaTy, vaIty);
            asm.B(0x0b, 0xd8);                               // or ebx, eax

            asm.B(0x66, 0x89, 0x1f);                         // mov [edi], bx
            asm.B(0x83, 0xc7, 0x02);                         // edi += 2
            asm.B(0xa1); asm.U32(vaStepX);
            asm.B(0x01, 0x05); asm.U32(vaFx);                // fx += stepX
            asm.B(0xff, 0x05); asm.U32(vaColIdx);
            asm.B(0xa1); asm.U32(vaColIdx);
            asm.B(0x3b, 0x05); asm.U32(vaDstW);
            asm.Jl(pfx + "x_loop");

            // Advance dstRow and fy
            asm.B(0x89, 0x3d); asm.U32(vaDstRow);            // dstRow = edi
            asm.B(0xa1); asm.U32(vaStepY);
            asm.B(0x01, 0x05); asm.U32(vaFy);
            asm.B(0xff, 0x05); asm.U32(vaRowIdx);
            asm.B(0xa1); asm.U32(vaRowIdx);
            asm.B(0x3b, 0x05); asm.U32(vaDstH);
            asm.Jl(pfx + "y_loop");
            asm.Jmp(pfx + "swap");

            // Nearest-neighbor fallback for non-RGB565 pixel formats (e.g. RGB555)
            asm.Label(pfx + "nearest");
            asm.B(0x33, 0xc0);
            asm.B(0xa3); asm.U32(vaFy);
            asm.B(0xa3); asm.U32(vaRowIdx);
            asm.B(0x8b, 0x3d); asm.U32(vaDstPix);
            asm.Label(pfx + "ny_loop");
            asm.B(0xa1); asm.U32(vaFy); asm.B(0xc1, 0xe8, 0x10); // sy
            asm.B(0x0f, 0xaf, 0x05); asm.U32(vaSrcW);
            asm.B(0xd1, 0xe0, 0x03, 0x05); asm.U32(vaSrcPix);
            asm.B(0x8b, 0xf0);                                   // esi = srcRow
            asm.B(0x33, 0xc9);                                   // ecx = x = 0
            asm.B(0x33, 0xd2);                                   // edx = fx = 0
            asm.B(0x8b, 0x1d); asm.U32(vaStepX);                 // ebx = stepX
            asm.Label(pfx + "nx_loop");
            asm.B(0x8b, 0xc2, 0xc1, 0xe8, 0x10);                 // sx = fx >> 16
            asm.B(0x66, 0x8b, 0x04, 0x46);                       // ax = *(uint16*)(esi + sx*2)
            asm.B(0x66, 0x89, 0x07);                             // *(uint16*)edi = ax
            asm.B(0x83, 0xc7, 0x02);
            asm.B(0x03, 0xd3);                                   // fx += stepX
            asm.B(0x41);                                         // x++
            asm.B(0x3b, 0x0d); asm.U32(vaDstW);
            asm.Jl(pfx + "nx_loop");
            asm.B(0xa1); asm.U32(vaStepY);
            asm.B(0x01, 0x05); asm.U32(vaFy);
            asm.B(0xff, 0x05); asm.U32(vaRowIdx);
            asm.B(0xa1); asm.U32(vaRowIdx);
            asm.B(0x3b, 0x05); asm.U32(vaDstH);
            asm.Jl(pfx + "ny_loop");

            // Swap mapMgr->ground ([ebp+0x18]) to newSurf and destroy oldSurf
            asm.Label(pfx + "swap");
            asm.B(0x8b, 0x5d, 0x18);                             // ebx = oldSurf
            asm.B(0x8b, 0x0d); asm.U32(vaNewSurf);
            asm.B(0x89, 0x4d, 0x18);                             // [ebp+0x18] = newSurf
            asm.B(0xc6, 0x01, 0x00);                             // *(byte*)newSurf = 0
            asm.B(0x85, 0xdb); asm.Je(pfx + "skip");
            asm.B(0x8b, 0xcb);                                   // ecx = oldSurf
            asm.B(0xb8); asm.U32(fnSurfaceDtor); asm.B(0xff, 0xd0);
            asm.B(0x53);
            asm.B(0xb8); asm.U32(fnDelete); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x04);
            asm.Jmp(pfx + "skip");

            asm.Label(pfx + "free_fail");
            asm.B(0x8b, 0xd8);                                   // ebx = newSurf
            asm.B(0x8b, 0xcb);
            asm.B(0xb8); asm.U32(fnSurfaceDtor); asm.B(0xff, 0xd0);
            asm.B(0x53);
            asm.B(0xb8); asm.U32(fnDelete); asm.B(0xff, 0xd0);
            asm.B(0x83, 0xc4, 0x04);

            asm.Label(pfx + "skip");
            asm.B(0x61); // popad
            asm.B(0xa0); asm.U32(vaScanlineBright);
            asm.JmpAbs(0x0041646cu);
        }

        // Emits bilinear blend of one RGB565 channel into EAX (clobbers EAX, ECX, EDX, ESI, EDI preserved!).
        private static void EmitBilinearChan565(
            Asm32 asm, int shift, uint mask,
            uint vaP00, uint vaP01, uint vaP10, uint vaP11,
            uint vaTx, uint vaItx, uint vaTy, uint vaIty)
        {
            // top = (c00 * itx + c01 * tx) -> esi
            asm.B(0xa1); asm.U32(vaP00);
            if (shift > 0) asm.B(0xc1, 0xe8, (byte)shift);
            asm.B(0x25); asm.U32(mask);
            asm.B(0x0f, 0xaf, 0x05); asm.U32(vaItx);
            asm.B(0x8b, 0xf0);
            asm.B(0xa1); asm.U32(vaP01);
            if (shift > 0) asm.B(0xc1, 0xe8, (byte)shift);
            asm.B(0x25); asm.U32(mask);
            asm.B(0x0f, 0xaf, 0x05); asm.U32(vaTx);
            asm.B(0x03, 0xf0);                                   // esi = top
            asm.B(0x0f, 0xaf, 0x35); asm.U32(vaIty);             // esi = top * ity
            // bot = (c10 * itx + c11 * tx) -> ecx
            asm.B(0xa1); asm.U32(vaP10);
            if (shift > 0) asm.B(0xc1, 0xe8, (byte)shift);
            asm.B(0x25); asm.U32(mask);
            asm.B(0x0f, 0xaf, 0x05); asm.U32(vaItx);
            asm.B(0x8b, 0xc8);
            asm.B(0xa1); asm.U32(vaP11);
            if (shift > 0) asm.B(0xc1, 0xe8, (byte)shift);
            asm.B(0x25); asm.U32(mask);
            asm.B(0x0f, 0xaf, 0x05); asm.U32(vaTx);
            asm.B(0x03, 0xc8);                                   // ecx = bot
            asm.B(0x0f, 0xaf, 0x0d); asm.U32(vaTy);              // ecx = bot * ty
            // eax = (top * ity + bot * ty + 0x8000) >> 16
            asm.B(0x8d, 0x04, 0x0e);
            asm.B(0x05); asm.U32(0x8000u);
            asm.B(0xc1, 0xe8, 0x10);
        }
    }
}
