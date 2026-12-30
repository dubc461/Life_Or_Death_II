using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Lord2Patch
{
    public static unsafe partial class DdrawProxy
    {
        // ============================================================
        // Constants (DirectDraw 1.0 / Win32)
        // ============================================================
        private const int DD_OK = 0;
        private const int E_POINTER = unchecked((int)0x80004003);
        private const int E_NOINTERFACE = unchecked((int)0x80004002);
        private const int E_INVALIDARG = unchecked((int)0x80070057);
        private const int E_OUTOFMEMORY = unchecked((int)0x8007000E);
        private const int E_FAIL = unchecked((int)0x80004005);
        private const int DDERR_UNSUPPORTED = unchecked((int)0x80004001);
        private const int DDERR_GENERIC = unchecked((int)0x80004005);

        private const uint DDSD_CAPS = 0x00000001;
        private const uint DDSD_HEIGHT = 0x00000002;
        private const uint DDSD_WIDTH = 0x00000004;
        private const uint DDSD_PITCH = 0x00000008;
        private const uint DDSD_LPSURFACE = 0x00000800;
        private const uint DDSD_PIXELFORMAT = 0x00001000;

        private const uint DDSCAPS_OFFSCREENPLAIN = 0x00000040;
        private const uint DDSCAPS_PRIMARYSURFACE = 0x00000200;
        private const uint DDSCAPS_TEXTURE = 0x00001000;

        private const uint DDPF_RGB = 0x00000040;

        private const uint DDBLT_COLORFILL = 0x00000400;
        private const uint DDBLT_KEYDEST = 0x00002000;
        private const uint DDBLT_KEYSRC = 0x00008000;

        private const uint DDBLTFAST_SRCCOLORKEY = 0x00000001;
        private const uint DDBLTFAST_DESTCOLORKEY = 0x00000002;

        private const uint DDCKEY_DESTBLT = 0x00000001;
        private const uint DDCKEY_SRCBLT = 0x00000008;

        private const uint RMASK_565 = 0x0000F800;
        private const uint GMASK_565 = 0x000007E0;
        private const uint BMASK_565 = 0x0000001F;

        private const int BI_BITFIELDS = 3;
        private const uint DIB_RGB_COLORS = 0;
        private const uint SRCCOPY = 0x00CC0020;
        private const int COLORONCOLOR = 3;
        private const int HALFTONE = 4;

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const int GWL_WNDPROC = -4;

        private const uint WS_VISIBLE = 0x10000000;
        private const uint WS_POPUP = 0x80000000;
        private const uint WS_OVERLAPPED = 0x00000000;
        private const uint WS_CAPTION = 0x00C00000;
        private const uint WS_SYSMENU = 0x00080000;
        private const uint WS_MINIMIZEBOX = 0x00020000;
        private const uint WS_EX_TOPMOST = 0x00000008;

        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        private const int SPI_GETWORKAREA = 0x0030;

        private const uint WM_DESTROY = 0x0002;
        private const uint WM_KILLFOCUS = 0x0008;
        private const uint WM_MOVE = 0x0003;
        private const uint WM_SIZE = 0x0005;
        private const uint WM_ACTIVATEAPP = 0x001C;
        private const uint WM_PAINT = 0x000F;
        private const uint WM_ERASEBKGND = 0x0014;
        private const uint WM_SETCURSOR = 0x0020;
        private const uint WM_INPUT = 0x00ff;
        private const uint WM_KEYDOWN = 0x0100;
        private const uint WM_KEYUP = 0x0101;
        private const uint WM_SYSKEYDOWN = 0x0104;
        private const uint WM_SYSKEYUP = 0x0105;
        private const uint WM_MOUSEMOVE = 0x0200;
        private const uint WM_LBUTTONDOWN = 0x0201;
        private const uint WM_LBUTTONUP = 0x0202;
        private const uint WM_LBUTTONDBLCLK = 0x0203;
        private const int MK_CONTROL = 0x0008;
        private const int VK_CONTROL = 0x11;
        private const uint WM_RBUTTONDOWN = 0x0204;
        private const uint WM_RBUTTONUP = 0x0205;
        private const uint WM_RBUTTONDBLCLK = 0x0206;
        private const int HTCLIENT = 1;

        private const uint PAGE_READWRITE = 0x04;
        private const uint Lord2IatGetCursorPos = 0x004604AC;
        private const uint Lord2WinOriginX = 0x0045B0D0;
        private const uint Lord2WinOriginY = 0x0045B0D4;
        private const uint Lord2GMainGame = 0x0045AEC8;
        private const uint Lord2GActiveCursor = 0x0045B0C0;
        private const uint Lord2GActiveMovie = 0x0045B088;
        private const uint Lord2GActiveWndProcCb = 0x0045B098;
        private const uint Lord2GInModalFreeze = 0x0045DFCC;
        private const uint Lord2GActivePopup = 0x0045DFEC;
        private const uint Lord2MainGameWndProcThunk = 0x0040CD00;

        private static readonly Guid IID_IUnknown = new Guid("00000000-0000-0000-c000-000000000046");
        private static readonly Guid IID_IDirectDraw = new Guid("6c14db80-a733-11ce-a521-0020af0be560");
        private static readonly Guid IID_IDirectDrawSurface = new Guid("6c14db81-a733-11ce-a521-0020af0be560");

        // ============================================================
        // Win32 structs & P/Invoke
        // ============================================================
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO565
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
            public uint maskR;
            public uint maskG;
            public uint maskB;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO565 pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr ho);

        [DllImport("gdi32.dll")]
        private static extern bool GdiFlush();

        [DllImport("gdi32.dll")]
        private static extern int SaveDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool RestoreDC(IntPtr hdc, int nSavedDC);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr lppt);

        [DllImport("gdi32.dll")]
        private static extern int StretchDIBits(IntPtr hdc, int xDest, int yDest, int DestWidth, int DestHeight,
            int xSrc, int ySrc, int SrcWidth, int SrcHeight, IntPtr lpBits, ref BITMAPINFO565 lpbmi, uint iUsage, uint rop);

        [DllImport("gdi32.dll")]
        private static extern IntPtr GetStockObject(int i);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern int FillRect(IntPtr hDC, ref RECT lprc, IntPtr hbr);

        [DllImport("user32.dll")]
        private static extern int GetWindowLongA(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLongA(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern IntPtr CallWindowProcA(IntPtr lpPrevWndFunc, IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool AdjustWindowRectEx(ref RECT lpRect, uint dwStyle, bool bMenu, uint dwExStyle);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfoA(int uiAction, int uiParam, out RECT pvParam, int fWinIni);

        [DllImport("user32.dll")]
        private static extern bool ValidateRect(IntPtr hWnd, IntPtr lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadCursorA(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr hCursor);

        [DllImport("user32.dll")]
        private static extern IntPtr GetCursor();

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetModuleHandleA(string lpModuleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        [DllImport("kernel32.dll")]
        private static extern bool VirtualProtect(IntPtr lpAddress, UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint mciSendCommandA(uint mciId, uint uMsg, uint dwParam1, IntPtr dwParam2);

        [StructLayout(LayoutKind.Sequential)]
        private struct MCI_STATUS_PARMS
        {
            public IntPtr dwCallback;
            public uint dwReturn;
            public uint dwItem;
            public uint dwTrack;
        }

        // BGM MCI runtime telemetry (queried on main window thread due to MCI thread affinity)
        private static bool s_bgmPollInFlight;
        private static uint s_bgmLastPlayCount;
        private static long s_bgmPendingVerifyTick;
        // ============================================================
        // COM Delegate Signatures (__stdcall)
        // ============================================================
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryInterfaceFn(IntPtr self, IntPtr riid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint AddRefReleaseFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateSurfaceFn(IntPtr self, IntPtr lpDesc, out IntPtr lplpSurf, IntPtr pUnk);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetCooperativeLevelFn(IntPtr self, IntPtr hWnd, uint dwFlags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetDisplayModeFn(IntPtr self, uint w, uint h, uint bpp);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int BltFn(IntPtr self, IntPtr lpDestRect, IntPtr lpDDSrc, IntPtr lpSrcRect, uint dwFlags, IntPtr lpDDBltFx);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int BltFastFn(IntPtr self, uint dwX, uint dwY, IntPtr lpDDSrc, IntPtr lpSrcRect, uint dwTrans);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDCFn(IntPtr self, out IntPtr lphDC);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetPixelFormatFn(IntPtr self, IntPtr lpDDPixelFormat);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetSurfaceDescFn(IntPtr self, IntPtr lpDDSurfaceDesc);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SimpleSurfFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int LockFn(IntPtr self, IntPtr lpDestRect, IntPtr lpDesc, uint dwFlags, IntPtr hEvent);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ReleaseDCFn(IntPtr self, IntPtr hDC);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetColorKeyFn(IntPtr self, uint dwFlags, IntPtr lpDDColorKey);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int UnlockFn(IntPtr self, IntPtr lpSurfaceData);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int StubUnsupportedFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool GetCursorPosDelegate(out POINT lpPoint);

        // ============================================================
        // Managed COM Backing Classes
        // ============================================================
        private sealed class DirectDrawObj
        {
            public int Id;
            public IntPtr ComPtr;
            public uint RefCount = 1;
            public IntPtr Hwnd;
            public uint CoopFlags;
            public int GameW = 640;
            public int GameH = 480;
            public int Bpp = 16;
            public SurfaceObj Primary;
        }

        private sealed class SurfaceObj
        {
            public int Id;
            public IntPtr ComPtr;
            public DirectDrawObj Owner;
            public uint RefCount = 1;
            public int Width;
            public int Height;
            public int Pitch;
            public uint Caps;
            public bool IsPrimary;
            public IntPtr HBitmap;
            public IntPtr DibBits;
            public IntPtr MemDC;
            public IntPtr OldBitmap;
            public int SavedDC;
            public bool DcCheckedOut;
            public int LockCount;
            public bool HasSrcColorKey;
            public uint SrcKeyLow;
            public uint SrcKeyHigh;
            public bool HasDestColorKey;
            public uint DestKeyLow;
            public uint DestKeyHigh;
        }

        // ============================================================
        // Global State
        // ============================================================
        private static readonly object s_sync = new object();
        private static readonly List<Delegate> s_pinnedDelegates = new List<Delegate>();
        private static readonly Dictionary<int, DirectDrawObj> s_ddrawObjs = new Dictionary<int, DirectDrawObj>();
        private static readonly Dictionary<int, SurfaceObj> s_surfObjs = new Dictionary<int, SurfaceObj>();
        private static int s_nextId = 1;

        private static bool s_initialized;
        private static bool s_inProcPatched;
        private static Mutex s_singleInstanceMutex;
        private static IntPtr s_ddrawVtable;
        private static IntPtr s_surfaceVtable;

        // Config
        private static bool s_cfgWindowed = false;
        private static int s_cfgScale = 0;
        private static bool s_cfgKeepAspect = true;
        private static int s_cfgMaxFps = 60;
        private static bool s_cfgSmoothScale = false;
        private static bool s_cfgHighResTimer = true;
        private static bool s_cfgAsyncPresent = true;
        private static int s_cfgCoalesceMs = 2;
        private static string s_logPath = "";
        private static bool s_timerPeriodActive;

        // Active presentation & window state
        private static DirectDrawObj s_activeDD;
        private static IntPtr s_hookedHwnd;
        private static IntPtr s_origWndProc;
        private static IntPtr s_subclassWndProcPtr;
        private static IntPtr s_origGetCursorPos;
        private static IntPtr s_hookGetCursorPosPtr;
        private static bool s_isLord2Exe;
        private static bool s_hasFocus = true;
        private static int s_clientW = 640;
        private static int s_clientH = 480;
        private static int s_vpX = 0;
        private static int s_vpY = 0;
        private static int s_vpW = 640;
        private static int s_vpH = 480;
        private static bool s_needClearBars = true;

        private static bool s_dirty;
        private static long s_lastPresentTick;
        private static long s_minIntervalTicks;
        private static readonly object s_presentLock = new object();
        private static AutoResetEvent s_presentSignal;
        private static Thread s_presentThread;
        private static volatile bool s_stopPresent;
        private static IntPtr s_snapPtr;
        private static int s_snapCapacity;
        private static long s_presentCount;
        private static long s_presentTotalTicks;

        // ============================================================
        // Entrypoint called by ddraw_export.il (.export DirectDrawCreate)
        // ============================================================
        public static int DirectDrawCreate(IntPtr lpGUID, IntPtr lplpDD, IntPtr pUnkOuter)
        {
            try
            {
                lock (s_sync)
                {
                    EnsureInProcessPatched();
                    EnsureInitialized();
                    Log("DirectDrawCreate(guid=" + lpGUID + ", punk=" + pUnkOuter + ")");
                    if (lplpDD == IntPtr.Zero) return E_POINTER;
                    if (pUnkOuter != IntPtr.Zero) return E_INVALIDARG;

                    var obj = new DirectDrawObj
                    {
                        Id = s_nextId++,
                        RefCount = 1
                    };
                    IntPtr ptr = Marshal.AllocHGlobal(8);
                    Marshal.WriteIntPtr(ptr, 0, s_ddrawVtable);
                    Marshal.WriteInt32(ptr, 4, obj.Id);
                    obj.ComPtr = ptr;
                    s_ddrawObjs[obj.Id] = obj;
                    s_activeDD = obj;

                    Marshal.WriteIntPtr(lplpDD, 0, ptr);
                    Log("DirectDrawCreate -> obj#" + obj.Id + " ptr=0x" + ptr.ToInt64().ToString("X8"));
                    return DD_OK;
                }
            }
            catch (Exception ex)
            {
                Log("DirectDrawCreate EXCEPTION: " + ex);
                return E_FAIL;
            }
        }

        // ============================================================
        // In-Process W^X Patch Bootstrap (runs once on first DirectDrawCreate)
        // ============================================================
        private static void EnsureInProcessPatched()
        {
            if (s_inProcPatched) return;
            s_inProcPatched = true;

            // Other programs in this directory may also use DirectDraw.
            string gameDir = GetGameDirForPatch();
            string host;
            using (Process process = Process.GetCurrentProcess())
                host = Path.GetFullPath(process.MainModule.FileName);
            if (!string.Equals(host, Path.GetFullPath(Path.Combine(gameDir, "Lord2.exe")),
                StringComparison.OrdinalIgnoreCase))
                return;

            string prevCwd = "";
            try
            {
                prevCwd = Directory.GetCurrentDirectory();
                Directory.SetCurrentDirectory(gameDir);
            }
            catch { }

            string iniPath = Path.Combine(gameDir, "lord2patch.ini");
            PatchConfig cfg = PatchConfig.Load(iniPath);
            ApplyDisplayConfig(cfg, gameDir);

            // One-shot overrides do not change the INI.
            string envMission = Environment.GetEnvironmentVariable("LORD2_OVERRIDE_MISSION");
            if (!string.IsNullOrEmpty(envMission))
            {
                int m;
                if (int.TryParse(envMission.Trim(), out m) && m >= 0 && m <= 17)
                    cfg.BootMission = m;
            }
            string envBrief = Environment.GetEnvironmentVariable("LORD2_OVERRIDE_BRIEFING");
            if (!string.IsNullOrEmpty(envBrief))
            {
                string bTrim = envBrief.Trim().ToLowerInvariant();
                if (bTrim == "1" || bTrim == "true") cfg.MissionBriefing = true;
                else if (bTrim == "0" || bTrim == "false") cfg.MissionBriefing = false;
            }
            string envLoadSave = Environment.GetEnvironmentVariable("LORD2_OVERRIDE_LOADSAVE");
            if (!string.IsNullOrEmpty(envLoadSave))
            {
                string lsTrim = envLoadSave.Trim();
                if (lsTrim.Length > 0) cfg.BootSavePath = lsTrim;
            }

            Action<string> patchLog = WritePatchLog;
            patchLog("=== DdrawProxyImpl in-process W^X init ===");
            patchLog("CWD switched: " + prevCwd + " -> " + Directory.GetCurrentDirectory());
            patchLog("GameDir=" + gameDir + " INI=" + iniPath +
                " res=" + cfg.Resolution + " bootMission=" + cfg.BootMission +
                " briefing=" + cfg.MissionBriefing);

            if (cfg.SingleInstance)
            {
                bool createdNew = true;
                try
                {
                    s_singleInstanceMutex = new Mutex(true, @"Local\Lord2Patch_SingleInstance", out createdNew);
                }
                catch
                {
                    createdNew = true;
                }
                if (!createdNew)
                {
                    patchLog("Another Lord2 instance is already running (Local\\Lord2Patch_SingleInstance). Exiting.");
                    Environment.Exit(0);
                }
            }

            if (!string.IsNullOrEmpty(cfg.BootSavePath))
                cfg.BootSavePath = Lord2Shared.SaveCompatibility.StageForBoot(gameDir, cfg.BootSavePath, patchLog);

            if (cfg.QuickSaveEnable)
            {
                try
                {
                    Directory.CreateDirectory(Path.Combine(gameDir, cfg.SaveDirectory()));
                }
                catch { }
            }

            string cdDirFull = Lord2Shared.GameResources.ResolveCdDir(gameDir, cfg);
            patchLog("cd_dir resolved to: " + cdDirFull);
            string cdPrefix = "";
            if (cfg.FixCdPath)
            {
                cdPrefix = Lord2Shared.GameResources.LaunchCdPrefix(gameDir, cdDirFull, patchLog);
                if (cdPrefix == null)
                {
                    Environment.Exit(2);
                    return;
                }
                patchLog("cd_dir game prefix: " + (cdPrefix.Length == 0 ? "<game root>" : cdPrefix));
            }

            int n = PatchEngine.ApplyInProcess(cfg, cdDirFull, cdPrefix, gameDir, patchLog);
            s_isLord2Exe = true;
            patchLog("In-process patch complete: " + n + " feature group(s).");
        }

        private static string GetGameDirForPatch()
        {
            try
            {
                string asmLoc = typeof(DdrawProxy).Assembly.Location;
                if (!string.IsNullOrEmpty(asmLoc))
                {
                    string dir = Path.GetDirectoryName(asmLoc);
                    if (!string.IsNullOrEmpty(dir)) return dir.TrimEnd('\\', '/');
                }
            }
            catch { }
            return GetBaseDir().TrimEnd('\\', '/');
        }

        // ============================================================
        // Initialization, INI Loading & Logging
        // ============================================================
        private static void EnsureInitialized()
        {
            if (s_initialized) return;
            s_initialized = true;

            // The game loaded its settings before patching.
            if (!s_isLord2Exe)
            {
                string baseDir = GetBaseDir();
                string iniPath = Path.Combine(baseDir, "lord2patch.ini");
                if (File.Exists(iniPath))
                {
                    try { ApplyDisplayConfig(PatchConfig.Load(iniPath), baseDir); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            // s_isLord2Exe is set only after host identity and patch initialization succeed.
            Log("DdrawProxy init: ptrSize=" + IntPtr.Size + " isLord2=" + s_isLord2Exe +
                " windowed=" + s_cfgWindowed + " scale=" + s_cfgScale +
                " keepAspect=" + s_cfgKeepAspect + " maxFps=" + s_cfgMaxFps +
                " smooth=" + s_cfgSmoothScale + " async=" + s_cfgAsyncPresent +
                " hiTimer=" + s_cfgHighResTimer + " coalesceMs=" + s_cfgCoalesceMs);

            if (s_cfgHighResTimer && !s_timerPeriodActive)
            {
                if (timeBeginPeriod(1) == 0) s_timerPeriodActive = true;
            }

            if (s_cfgMaxFps > 0)
                s_minIntervalTicks = Stopwatch.Frequency / s_cfgMaxFps;
            else
                s_minIntervalTicks = 0;

            StartPresentThreadIfNeeded();

            // Build IDirectDraw vtable (32 slots = 128 bytes)
            IntPtr stubPtr = Pin(new StubUnsupportedFn(StubUnsupported));
            s_ddrawVtable = Marshal.AllocHGlobal(32 * 4);
            for (int i = 0; i < 32; i++) Marshal.WriteIntPtr(s_ddrawVtable, i * 4, stubPtr);

            Marshal.WriteIntPtr(s_ddrawVtable, 0 * 4, Pin(new QueryInterfaceFn(DD_QueryInterface)));
            Marshal.WriteIntPtr(s_ddrawVtable, 1 * 4, Pin(new AddRefReleaseFn(DD_AddRef)));
            Marshal.WriteIntPtr(s_ddrawVtable, 2 * 4, Pin(new AddRefReleaseFn(DD_Release)));
            Marshal.WriteIntPtr(s_ddrawVtable, 6 * 4, Pin(new CreateSurfaceFn(DD_CreateSurface)));
            Marshal.WriteIntPtr(s_ddrawVtable, 20 * 4, Pin(new SetCooperativeLevelFn(DD_SetCooperativeLevel)));
            Marshal.WriteIntPtr(s_ddrawVtable, 21 * 4, Pin(new SetDisplayModeFn(DD_SetDisplayMode)));

            // Build IDirectDrawSurface vtable (36 slots = 144 bytes)
            s_surfaceVtable = Marshal.AllocHGlobal(36 * 4);
            for (int i = 0; i < 36; i++) Marshal.WriteIntPtr(s_surfaceVtable, i * 4, stubPtr);

            Marshal.WriteIntPtr(s_surfaceVtable, 0 * 4, Pin(new QueryInterfaceFn(Surf_QueryInterface)));
            Marshal.WriteIntPtr(s_surfaceVtable, 1 * 4, Pin(new AddRefReleaseFn(Surf_AddRef)));
            Marshal.WriteIntPtr(s_surfaceVtable, 2 * 4, Pin(new AddRefReleaseFn(Surf_Release)));
            Marshal.WriteIntPtr(s_surfaceVtable, 5 * 4, Pin(new BltFn(Surf_Blt)));
            Marshal.WriteIntPtr(s_surfaceVtable, 7 * 4, Pin(new BltFastFn(Surf_BltFast)));
            Marshal.WriteIntPtr(s_surfaceVtable, 17 * 4, Pin(new GetDCFn(Surf_GetDC)));
            Marshal.WriteIntPtr(s_surfaceVtable, 21 * 4, Pin(new GetPixelFormatFn(Surf_GetPixelFormat)));
            Marshal.WriteIntPtr(s_surfaceVtable, 22 * 4, Pin(new GetSurfaceDescFn(Surf_GetSurfaceDesc)));
            Marshal.WriteIntPtr(s_surfaceVtable, 24 * 4, Pin(new SimpleSurfFn(Surf_IsLost)));
            Marshal.WriteIntPtr(s_surfaceVtable, 25 * 4, Pin(new LockFn(Surf_Lock)));
            Marshal.WriteIntPtr(s_surfaceVtable, 26 * 4, Pin(new ReleaseDCFn(Surf_ReleaseDC)));
            Marshal.WriteIntPtr(s_surfaceVtable, 27 * 4, Pin(new SimpleSurfFn(Surf_Restore)));
            Marshal.WriteIntPtr(s_surfaceVtable, 29 * 4, Pin(new SetColorKeyFn(Surf_SetColorKey)));
            Marshal.WriteIntPtr(s_surfaceVtable, 32 * 4, Pin(new UnlockFn(Surf_Unlock)));

            s_subclassWndProcPtr = Pin(new WndProcDelegate(SubclassedWndProc));
            s_hookGetCursorPosPtr = Pin(new GetCursorPosDelegate(HookedGetCursorPos));
        }

        private static IntPtr Pin(Delegate d)
        {
            s_pinnedDelegates.Add(d);
            return Marshal.GetFunctionPointerForDelegate(d);
        }

        private static string GetBaseDir()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(exeDir)) return exeDir;
            }
            catch { }
            return Environment.CurrentDirectory;
        }

        private static void ApplyDisplayConfig(PatchConfig cfg, string baseDir)
        {
            s_cfgWindowed = cfg.Windowed != 0;
            s_fixForceAttack = cfg.FixSimMinor;
            s_cfgScale = cfg.Scale;
            s_cfgKeepAspect = cfg.KeepAspect != 0;
            s_cfgMaxFps = cfg.FpsCap;
            s_cfgSmoothScale = cfg.SmoothScale;
            s_cfgHighResTimer = cfg.HighResTimer;
            s_cfgAsyncPresent = cfg.AsyncPresent;
            s_cfgCoalesceMs = cfg.PresentCoalesceMs;
            s_logPath = cfg.DebugLog ? Path.Combine(baseDir, cfg.LogFile) : null;
        }

        private static void Log(string msg)
        {
            if (string.IsNullOrEmpty(s_logPath)) return;
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [ddraw] " + msg + Environment.NewLine;
                File.AppendAllText(s_logPath, line, Encoding.UTF8);
            }
            catch { }
        }

        // ============================================================
        // Generic Stub & COM Lookup Helpers
        // ============================================================
        private static int StubUnsupported(IntPtr self)
        {
            Log("WARN: unsupported COM method called on 0x" + self.ToInt64().ToString("X8"));
            return DDERR_UNSUPPORTED;
        }

        private static DirectDrawObj GetDD(IntPtr self)
        {
            if (self == IntPtr.Zero) return null;
            int id = Marshal.ReadInt32(self, 4);
            DirectDrawObj obj;
            return s_ddrawObjs.TryGetValue(id, out obj) ? obj : null;
        }

        private static SurfaceObj GetSurf(IntPtr self)
        {
            if (self == IntPtr.Zero) return null;
            int id = Marshal.ReadInt32(self, 4);
            SurfaceObj obj;
            return s_surfObjs.TryGetValue(id, out obj) ? obj : null;
        }

        // ============================================================
        // IDirectDraw Methods
        // ============================================================
        private static int DD_QueryInterface(IntPtr self, IntPtr riid, out IntPtr ppv)
        {
            ppv = IntPtr.Zero;
            if (riid == IntPtr.Zero) return E_POINTER;
            Guid g = (Guid)Marshal.PtrToStructure(riid, typeof(Guid));
            if (g == IID_IUnknown || g == IID_IDirectDraw)
            {
                DD_AddRef(self);
                ppv = self;
                return DD_OK;
            }
            return E_NOINTERFACE;
        }

        private static uint DD_AddRef(IntPtr self)
        {
            lock (s_sync)
            {
                DirectDrawObj dd = GetDD(self);
                if (dd == null) return 0;
                return ++dd.RefCount;
            }
        }

        private static uint DD_Release(IntPtr self)
        {
            bool destroyed = false;
            lock (s_sync)
            {
                DirectDrawObj dd = GetDD(self);
                if (dd == null) return 0;
                if (--dd.RefCount == 0)
                {
                    if (s_presentCount > 0)
                    {
                        double avgMs = (s_presentTotalTicks * 1000.0) / (Stopwatch.Frequency * s_presentCount);
                        Log("Present stats: frames=" + s_presentCount + " avgGdiMs=" + avgMs.ToString("F2"));
                    }
                    Log("DD_Release obj#" + dd.Id + " -> destroyed");
                    if (s_activeDD == dd) s_activeDD = null;
                    s_ddrawObjs.Remove(dd.Id);
                    Marshal.FreeHGlobal(dd.ComPtr);
                    dd.ComPtr = IntPtr.Zero;
                    destroyed = true;
                }
                else
                {
                    return dd.RefCount;
                }
            }
            if (destroyed)
            {
                StopPresentThread();
                if (s_timerPeriodActive)
                {
                    timeEndPeriod(1);
                    s_timerPeriodActive = false;
                }
            }
            return 0;
        }

        private static int DD_SetCooperativeLevel(IntPtr self, IntPtr hWnd, uint dwFlags)
        {
            lock (s_sync)
            {
                DirectDrawObj dd = GetDD(self);
                if (dd == null) return E_INVALIDARG;
                dd.Hwnd = hWnd;
                dd.CoopFlags = dwFlags;
                Log("SetCooperativeLevel(hWnd=0x" + hWnd.ToInt64().ToString("X8") + ", flags=0x" + dwFlags.ToString("X") + ")");

                if (hWnd != IntPtr.Zero && IsWindow(hWnd))
                {
                    StartPresentThreadIfNeeded();
                    InstallWindowSubclass(hWnd);
                    InstallGetCursorPosHook();
                }
                return DD_OK;
            }
        }

        private static int DD_SetDisplayMode(IntPtr self, uint w, uint h, uint bpp)
        {
            ResetBattleInput();
            lock (s_sync)
            {
                DirectDrawObj dd = GetDD(self);
                if (dd == null) return E_INVALIDARG;
                if (w == 0 || h == 0) return E_INVALIDARG;
                dd.GameW = (int)w;
                dd.GameH = (int)h;
                dd.Bpp = bpp == 0 ? 16 : (int)bpp;
                Log("SetDisplayMode(" + dd.GameW + "x" + dd.GameH + "x" + dd.Bpp + ")");

                if (dd.Hwnd != IntPtr.Zero && IsWindow(dd.Hwnd))
                {
                    ApplyWindowLayout(dd.Hwnd, dd.GameW, dd.GameH);
                }
                return DD_OK;
            }
        }

        private static int DD_CreateSurface(IntPtr self, IntPtr lpDesc, out IntPtr lplpSurf, IntPtr pUnk)
        {
            lplpSurf = IntPtr.Zero;
            lock (s_sync)
            {
                DirectDrawObj dd = GetDD(self);
                if (dd == null || lpDesc == IntPtr.Zero) return E_INVALIDARG;

                uint dwFlags = (uint)Marshal.ReadInt32(lpDesc, 0x04);
                int descH = Marshal.ReadInt32(lpDesc, 0x08);
                int descW = Marshal.ReadInt32(lpDesc, 0x0C);
                uint caps = (uint)Marshal.ReadInt32(lpDesc, 0x68);

                bool isPrimary = (caps & DDSCAPS_PRIMARYSURFACE) != 0;
                int w = isPrimary ? dd.GameW : descW;
                int h = isPrimary ? dd.GameH : descH;
                if (w <= 0) w = dd.GameW;
                if (h <= 0) h = dd.GameH;

                // Ignore DDSCAPS_TEXTURE (0x1000) used by AVI decode surface (0x1800)
                uint effCaps = caps & ~DDSCAPS_TEXTURE;
                if (effCaps == 0) effCaps = DDSCAPS_OFFSCREENPLAIN;

                int pitch = ((w * 2) + 3) & ~3;
                BITMAPINFO565 bmi = new BITMAPINFO565
                {
                    biSize = 40,
                    biWidth = w,
                    biHeight = -h, // top-down
                    biPlanes = 1,
                    biBitCount = 16,
                    biCompression = BI_BITFIELDS,
                    biSizeImage = (uint)(pitch * h),
                    maskR = RMASK_565,
                    maskG = GMASK_565,
                    maskB = BMASK_565
                };

                IntPtr bits;
                IntPtr hBmp = CreateDIBSection(IntPtr.Zero, ref bmi, DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
                if (hBmp == IntPtr.Zero || bits == IntPtr.Zero)
                {
                    Log("ERROR: CreateDIBSection failed for " + w + "x" + h + " caps=0x" + caps.ToString("X"));
                    return E_OUTOFMEMORY;
                }

                // Zero-initialize surface buffer
                ZeroBytes((byte*)bits, pitch * h);

                var surf = new SurfaceObj
                {
                    Id = s_nextId++,
                    Owner = dd,
                    RefCount = 1,
                    Width = w,
                    Height = h,
                    Pitch = pitch,
                    Caps = effCaps,
                    IsPrimary = isPrimary,
                    HBitmap = hBmp,
                    DibBits = bits
                };

                IntPtr ptr = Marshal.AllocHGlobal(8);
                Marshal.WriteIntPtr(ptr, 0, s_surfaceVtable);
                Marshal.WriteInt32(ptr, 4, surf.Id);
                surf.ComPtr = ptr;
                s_surfObjs[surf.Id] = surf;
                if (isPrimary) dd.Primary = surf;

                lplpSurf = ptr;
                Log("CreateSurface -> surf#" + surf.Id + " " + w + "x" + h +
                    " pitch=" + pitch + " flags=0x" + dwFlags.ToString("X") +
                    " caps=0x" + caps.ToString("X") + (isPrimary ? " [PRIMARY]" : ""));
                return DD_OK;
            }
        }

        // ============================================================
        // IDirectDrawSurface Methods
        // ============================================================
        private static int Surf_QueryInterface(IntPtr self, IntPtr riid, out IntPtr ppv)
        {
            ppv = IntPtr.Zero;
            if (riid == IntPtr.Zero) return E_POINTER;
            Guid g = (Guid)Marshal.PtrToStructure(riid, typeof(Guid));
            if (g == IID_IUnknown || g == IID_IDirectDrawSurface)
            {
                Surf_AddRef(self);
                ppv = self;
                return DD_OK;
            }
            return E_NOINTERFACE;
        }

        private static uint Surf_AddRef(IntPtr self)
        {
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null) return 0;
                return ++s.RefCount;
            }
        }

        private static uint Surf_Release(IntPtr self)
        {
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null) return 0;
                if (--s.RefCount == 0)
                {
                    Log("Surf_Release surf#" + s.Id + (s.IsPrimary ? " [PRIMARY]" : ""));
                    if (s.Owner != null && s.Owner.Primary == s) s.Owner.Primary = null;
                    if (s.MemDC != IntPtr.Zero)
                    {
                        if (s.SavedDC != 0) { RestoreDC(s.MemDC, s.SavedDC); s.SavedDC = 0; }
                        if (s.OldBitmap != IntPtr.Zero) SelectObject(s.MemDC, s.OldBitmap);
                        DeleteDC(s.MemDC);
                        s.MemDC = IntPtr.Zero;
                    }
                    if (s.HBitmap != IntPtr.Zero)
                    {
                        DeleteObject(s.HBitmap);
                        s.HBitmap = IntPtr.Zero;
                    }
                    s_surfObjs.Remove(s.Id);
                    Marshal.FreeHGlobal(s.ComPtr);
                    s.ComPtr = IntPtr.Zero;
                    return 0;
                }
                return s.RefCount;
            }
        }

        private static int Surf_IsLost(IntPtr self)
        {
            return DD_OK;
        }

        private static int Surf_Restore(IntPtr self)
        {
            return DD_OK;
        }

        private static int Surf_GetPixelFormat(IntPtr self, IntPtr lpDDPixelFormat)
        {
            if (lpDDPixelFormat == IntPtr.Zero) return E_INVALIDARG;
            WritePixelFormat565(lpDDPixelFormat);
            return DD_OK;
        }

        private static int Surf_GetSurfaceDesc(IntPtr self, IntPtr lpDesc)
        {
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null || lpDesc == IntPtr.Zero) return E_INVALIDARG;
                ZeroBytes((byte*)lpDesc, 108);
                Marshal.WriteInt32(lpDesc, 0x00, 108);
                Marshal.WriteInt32(lpDesc, 0x04, (int)(DDSD_CAPS | DDSD_HEIGHT | DDSD_WIDTH | DDSD_PITCH | DDSD_PIXELFORMAT));
                Marshal.WriteInt32(lpDesc, 0x08, s.Height);
                Marshal.WriteInt32(lpDesc, 0x0C, s.Width);
                Marshal.WriteInt32(lpDesc, 0x10, s.Pitch);
                WritePixelFormat565(IntPtr.Add(lpDesc, 0x48));
                Marshal.WriteInt32(lpDesc, 0x68, (int)s.Caps);
                return DD_OK;
            }
        }

        private static void WritePixelFormat565(IntPtr p)
        {
            Marshal.WriteInt32(p, 0x00, 32);           // dwSize
            Marshal.WriteInt32(p, 0x04, (int)DDPF_RGB); // dwFlags
            Marshal.WriteInt32(p, 0x08, 0);            // dwFourCC
            Marshal.WriteInt32(p, 0x0C, 16);           // dwRGBBitCount
            Marshal.WriteInt32(p, 0x10, (int)RMASK_565);
            Marshal.WriteInt32(p, 0x14, (int)GMASK_565);
            Marshal.WriteInt32(p, 0x18, (int)BMASK_565);
            Marshal.WriteInt32(p, 0x1C, 0);            // dwRGBAlphaBitMask
        }

        private static int Surf_Lock(IntPtr self, IntPtr lpDestRect, IntPtr lpDesc, uint dwFlags, IntPtr hEvent)
        {
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null || lpDesc == IntPtr.Zero) return E_INVALIDARG;
                if (s.MemDC != IntPtr.Zero) GdiFlush();

                s.LockCount++;
                // Fill DDSURFACEDESC (size = 108 = 0x6c)
                ZeroBytes((byte*)lpDesc, 108);
                Marshal.WriteInt32(lpDesc, 0x00, 108);
                Marshal.WriteInt32(lpDesc, 0x04, (int)(DDSD_CAPS | DDSD_HEIGHT | DDSD_WIDTH | DDSD_PITCH | DDSD_LPSURFACE | DDSD_PIXELFORMAT));
                Marshal.WriteInt32(lpDesc, 0x08, s.Height);
                Marshal.WriteInt32(lpDesc, 0x0C, s.Width);
                Marshal.WriteInt32(lpDesc, 0x10, s.Pitch);
                Marshal.WriteIntPtr(lpDesc, 0x24, s.DibBits);
                WritePixelFormat565(IntPtr.Add(lpDesc, 0x48));
                Marshal.WriteInt32(lpDesc, 0x68, (int)s.Caps);
                return DD_OK;
            }
        }

        private static int Surf_Unlock(IntPtr self, IntPtr lpSurfaceData)
        {
            bool shouldPresent = false;
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null) return E_INVALIDARG;
                if (s.LockCount > 0) s.LockCount--;
                if (s.IsPrimary)
                {
                    // PATCH-GFX-02: only wake/present once all primary locks & DCs are released;
                    // always signal if dirty (e.g. a present attempt was deferred while locked).
                    if (s.LockCount == 0 && !s.DcCheckedOut)
                    {
                        bool prevDirty = s_dirty;
                        s_dirty = true;
                        shouldPresent = !prevDirty || (s_cfgAsyncPresent && s_presentThread != null);
                    }
                    else
                    {
                        s_dirty = true;
                    }
                }
            }
            if (shouldPresent) PresentThrottled(false);
            return DD_OK;
        }

        private static bool MarkDirty()
        {
            if (!s_dirty)
            {
                s_dirty = true;
                return true;
            }
            return false;
        }

        private static int Surf_GetDC(IntPtr self, out IntPtr lphDC)
        {
            lphDC = IntPtr.Zero;
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null) return E_INVALIDARG;
                if (s.MemDC == IntPtr.Zero)
                {
                    s.MemDC = CreateCompatibleDC(IntPtr.Zero);
                    if (s.MemDC == IntPtr.Zero) return DDERR_GENERIC;
                    s.OldBitmap = SelectObject(s.MemDC, s.HBitmap);
                }
                s.SavedDC = SaveDC(s.MemDC);
                s.DcCheckedOut = true;
                lphDC = s.MemDC;
                return DD_OK;
            }
        }

        private static int Surf_ReleaseDC(IntPtr self, IntPtr hDC)
        {
            bool shouldPresent = false;
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null) return E_INVALIDARG;
                if (s.MemDC != IntPtr.Zero)
                {
                    GdiFlush();
                    if (s.SavedDC != 0)
                    {
                        RestoreDC(s.MemDC, s.SavedDC);
                        s.SavedDC = 0;
                    }
                }
                s.DcCheckedOut = false;
                if (s.IsPrimary)
                {
                    if (s.LockCount == 0)
                    {
                        bool prevDirty = s_dirty;
                        s_dirty = true;
                        shouldPresent = !prevDirty || (s_cfgAsyncPresent && s_presentThread != null);
                    }
                    else
                    {
                        s_dirty = true;
                    }
                }
            }
            if (shouldPresent) PresentThrottled(false);
            return DD_OK;
        }

        private static int Surf_SetColorKey(IntPtr self, uint dwFlags, IntPtr lpDDColorKey)
        {
            lock (s_sync)
            {
                SurfaceObj s = GetSurf(self);
                if (s == null) return E_INVALIDARG;
                if ((dwFlags & DDCKEY_SRCBLT) != 0)
                {
                    if (lpDDColorKey == IntPtr.Zero)
                    {
                        s.HasSrcColorKey = false;
                    }
                    else
                    {
                        s.HasSrcColorKey = true;
                        s.SrcKeyLow = (uint)Marshal.ReadInt32(lpDDColorKey, 0) & 0xFFFF;
                        s.SrcKeyHigh = (uint)Marshal.ReadInt32(lpDDColorKey, 4) & 0xFFFF;
                        if (s.SrcKeyHigh < s.SrcKeyLow) s.SrcKeyHigh = s.SrcKeyLow;
                    }
                }
                if ((dwFlags & DDCKEY_DESTBLT) != 0)
                {
                    if (lpDDColorKey == IntPtr.Zero)
                    {
                        s.HasDestColorKey = false;
                    }
                    else
                    {
                        s.HasDestColorKey = true;
                        s.DestKeyLow = (uint)Marshal.ReadInt32(lpDDColorKey, 0) & 0xFFFF;
                        s.DestKeyHigh = (uint)Marshal.ReadInt32(lpDDColorKey, 4) & 0xFFFF;
                        if (s.DestKeyHigh < s.DestKeyLow) s.DestKeyHigh = s.DestKeyLow;
                    }
                }
                return DD_OK;
            }
        }

        private static int Surf_Blt(IntPtr self, IntPtr lpDestRect, IntPtr lpDDSrc, IntPtr lpSrcRect, uint dwFlags, IntPtr lpDDBltFx)
        {
            bool shouldPresent = false;
            lock (s_sync)
            {
                SurfaceObj dst = GetSurf(self);
                if (dst == null) return E_INVALIDARG;
                if (dst.MemDC != IntPtr.Zero) GdiFlush();

                int dx0 = 0, dy0 = 0, dx1 = dst.Width, dy1 = dst.Height;
                if (lpDestRect != IntPtr.Zero)
                {
                    dx0 = Marshal.ReadInt32(lpDestRect, 0);
                    dy0 = Marshal.ReadInt32(lpDestRect, 4);
                    dx1 = Marshal.ReadInt32(lpDestRect, 8);
                    dy1 = Marshal.ReadInt32(lpDestRect, 12);
                }

                // Clamp destination to surface bounds
                int cdx0 = dx0 < 0 ? 0 : dx0;
                int cdy0 = dy0 < 0 ? 0 : dy0;
                int cdx1 = dx1 > dst.Width ? dst.Width : dx1;
                int cdy1 = dy1 > dst.Height ? dst.Height : dy1;
                if (cdx1 <= cdx0 || cdy1 <= cdy0) return DD_OK;

                if ((dwFlags & DDBLT_COLORFILL) != 0 && lpDDBltFx != IntPtr.Zero)
                {
                    ushort fill = (ushort)(Marshal.ReadInt32(lpDDBltFx, 0x50) & 0xFFFF);
                    uint fill32 = (uint)fill | ((uint)fill << 16);
                    byte* dBase = (byte*)dst.DibBits;
                    int span = cdx1 - cdx0;
                    for (int y = cdy0; y < cdy1; y++)
                    {
                        ushort* row = (ushort*)(dBase + y * dst.Pitch) + cdx0;
                        int i = 0;
                        if ((((int)row) & 2) != 0 && span > 0)
                        {
                            row[0] = fill;
                            i = 1;
                        }
                        for (; i + 1 < span; i += 2)
                            *(uint*)(row + i) = fill32;
                        if (i < span)
                            row[i] = fill;
                    }
                    if (dst.IsPrimary) shouldPresent = MarkDirty();
                }
                else if (lpDDSrc != IntPtr.Zero)
                {
                    SurfaceObj src = GetSurf(lpDDSrc);
                    if (src == null) return E_INVALIDARG;
                    if (src.MemDC != IntPtr.Zero) GdiFlush();

                    int sx0 = 0, sy0 = 0, sx1 = src.Width, sy1 = src.Height;
                    if (lpSrcRect != IntPtr.Zero)
                    {
                        sx0 = Marshal.ReadInt32(lpSrcRect, 0);
                        sy0 = Marshal.ReadInt32(lpSrcRect, 4);
                        sx1 = Marshal.ReadInt32(lpSrcRect, 8);
                        sy1 = Marshal.ReadInt32(lpSrcRect, 12);
                    }
                    if (sx0 < 0) sx0 = 0;
                    if (sy0 < 0) sy0 = 0;
                    if (sx1 > src.Width) sx1 = src.Width;
                    if (sy1 > src.Height) sy1 = src.Height;
                    int sw = sx1 - sx0;
                    int sh = sy1 - sy0;
                    int dw = dx1 - dx0;
                    int dh = dy1 - dy0;
                    if (sw <= 0 || sh <= 0 || dw <= 0 || dh <= 0) return DD_OK;

                    bool useKeySrc = (dwFlags & DDBLT_KEYSRC) != 0 && src.HasSrcColorKey;
                    bool useKeyDest = (dwFlags & DDBLT_KEYDEST) != 0 && dst.HasDestColorKey;
                    ushort skLo = (ushort)src.SrcKeyLow, skHi = (ushort)src.SrcKeyHigh;
                    ushort dkLo = (ushort)dst.DestKeyLow, dkHi = (ushort)dst.DestKeyHigh;

                    byte* sBase = (byte*)src.DibBits;
                    byte* dBase = (byte*)dst.DibBits;

                    if (sw == dw && sh == dh && !useKeySrc && !useKeyDest && src != dst)
                    {
                        int adjSx0 = sx0 + (cdx0 - dx0);
                        int adjSy0 = sy0 + (cdy0 - dy0);
                        int copyBytes = (cdx1 - cdx0) * 2;
                        for (int y = 0; y < (cdy1 - cdy0); y++)
                        {
                            CopyBytes(dBase + (cdy0 + y) * dst.Pitch + cdx0 * 2,
                                      sBase + (adjSy0 + y) * src.Pitch + adjSx0 * 2,
                                      copyBytes);
                        }
                    }
                    else
                    {
                        // Handle self-overlap safely via row scratch when src == dst
                        ushort[] tempRow = (src == dst) ? new ushort[cdx1 - cdx0] : null;
                        for (int dy = cdy0; dy < cdy1; dy++)
                        {
                            int sy = sy0 + (int)(((long)(dy - dy0) * sh) / dh);
                            if (sy < sy0) sy = sy0;
                            if (sy >= sy1) sy = sy1 - 1;
                            ushort* sRow = (ushort*)(sBase + sy * src.Pitch);
                            ushort* dRow = (ushort*)(dBase + dy * dst.Pitch);

                            if (tempRow != null)
                            {
                                for (int dx = cdx0; dx < cdx1; dx++)
                                {
                                    int sx = sx0 + (int)(((long)(dx - dx0) * sw) / dw);
                                    if (sx < sx0) sx = sx0;
                                    if (sx >= sx1) sx = sx1 - 1;
                                    tempRow[dx - cdx0] = sRow[sx];
                                }
                                for (int dx = cdx0; dx < cdx1; dx++)
                                {
                                    ushort px = tempRow[dx - cdx0];
                                    if (useKeySrc && px >= skLo && px <= skHi) continue;
                                    if (useKeyDest && (dRow[dx] < dkLo || dRow[dx] > dkHi)) continue;
                                    dRow[dx] = px;
                                }
                            }
                            else
                            {
                                for (int dx = cdx0; dx < cdx1; dx++)
                                {
                                    int sx = sx0 + (int)(((long)(dx - dx0) * sw) / dw);
                                    if (sx < sx0) sx = sx0;
                                    if (sx >= sx1) sx = sx1 - 1;
                                    ushort px = sRow[sx];
                                    if (useKeySrc && px >= skLo && px <= skHi) continue;
                                    if (useKeyDest && (dRow[dx] < dkLo || dRow[dx] > dkHi)) continue;
                                    dRow[dx] = px;
                                }
                            }
                        }
                    }
                    if (dst.IsPrimary) shouldPresent = MarkDirty();
                }
            }
            if (shouldPresent) PresentThrottled(false);
            return DD_OK;
        }

        private static int Surf_BltFast(IntPtr self, uint dwX, uint dwY, IntPtr lpDDSrc, IntPtr lpSrcRect, uint dwTrans)
        {
            bool shouldPresent = false;
            lock (s_sync)
            {
                SurfaceObj dst = GetSurf(self);
                SurfaceObj src = GetSurf(lpDDSrc);
                if (dst == null || src == null) return E_INVALIDARG;
                if (dst.MemDC != IntPtr.Zero) GdiFlush();
                if (src.MemDC != IntPtr.Zero) GdiFlush();

                int sx0 = 0, sy0 = 0, sx1 = src.Width, sy1 = src.Height;
                if (lpSrcRect != IntPtr.Zero)
                {
                    sx0 = Marshal.ReadInt32(lpSrcRect, 0);
                    sy0 = Marshal.ReadInt32(lpSrcRect, 4);
                    sx1 = Marshal.ReadInt32(lpSrcRect, 8);
                    sy1 = Marshal.ReadInt32(lpSrcRect, 12);
                }
                if (sx0 < 0) sx0 = 0;
                if (sy0 < 0) sy0 = 0;
                if (sx1 > src.Width) sx1 = src.Width;
                if (sy1 > src.Height) sy1 = src.Height;

                int dx0 = (int)dwX;
                int dy0 = (int)dwY;
                if (dx0 < 0) { sx0 -= dx0; dx0 = 0; }
                if (dy0 < 0) { sy0 -= dy0; dy0 = 0; }

                int w = sx1 - sx0;
                int h = sy1 - sy0;
                if (dx0 + w > dst.Width) w = dst.Width - dx0;
                if (dy0 + h > dst.Height) h = dst.Height - dy0;
                if (w <= 0 || h <= 0) return DD_OK;

                bool useKeySrc = (dwTrans & DDBLTFAST_SRCCOLORKEY) != 0 && src.HasSrcColorKey;
                bool useKeyDest = (dwTrans & DDBLTFAST_DESTCOLORKEY) != 0 && dst.HasDestColorKey;
                ushort skLo = (ushort)src.SrcKeyLow, skHi = (ushort)src.SrcKeyHigh;
                ushort dkLo = (ushort)dst.DestKeyLow, dkHi = (ushort)dst.DestKeyHigh;

                byte* sBase = (byte*)src.DibBits;
                byte* dBase = (byte*)dst.DibBits;

                if (!useKeySrc && !useKeyDest && src != dst)
                {
                    int copyBytes = w * 2;
                    for (int y = 0; y < h; y++)
                    {
                        CopyBytes(dBase + (dy0 + y) * dst.Pitch + dx0 * 2,
                                  sBase + (sy0 + y) * src.Pitch + sx0 * 2,
                                  copyBytes);
                    }
                }
                else
                {
                    for (int y = 0; y < h; y++)
                    {
                        ushort* sRow = (ushort*)(sBase + (sy0 + y) * src.Pitch) + sx0;
                        ushort* dRow = (ushort*)(dBase + (dy0 + y) * dst.Pitch) + dx0;
                        for (int x = 0; x < w; x++)
                        {
                            ushort px = sRow[x];
                            if (useKeySrc && px >= skLo && px <= skHi) continue;
                            if (useKeyDest && (dRow[x] < dkLo || dRow[x] > dkHi)) continue;
                            dRow[x] = px;
                        }
                    }
                }
                if (dst.IsPrimary) shouldPresent = MarkDirty();
            }
            if (shouldPresent) PresentThrottled(false);
            return DD_OK;
        }

        // ============================================================
        // Window Layout, Viewport, Subclass & GetCursorPos Hook
        // ============================================================
        private static void InstallWindowSubclass(IntPtr hWnd)
        {
            if (s_hookedHwnd == hWnd) return;
            s_hookedHwnd = hWnd;
            int prev = GetWindowLongA(hWnd, GWL_WNDPROC);
            if (prev != 0 && (IntPtr)prev != s_subclassWndProcPtr)
            {
                s_origWndProc = (IntPtr)prev;
                SetWindowLongA(hWnd, GWL_WNDPROC, s_subclassWndProcPtr.ToInt32());
                InstallBattleInput(hWnd);
                Log("Installed WndProc subclass on hWnd=0x" + hWnd.ToInt64().ToString("X8") +
                    " prev=0x" + s_origWndProc.ToInt64().ToString("X8"));
            }
        }

        private static void InstallGetCursorPosHook()
        {
            if (!s_isLord2Exe || s_origGetCursorPos != IntPtr.Zero) return;
            try
            {
                IntPtr slot = (IntPtr)Lord2IatGetCursorPos;
                IntPtr user32 = GetModuleHandleA("user32.dll");
                IntPtr expected = user32 == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(user32, "GetCursorPos");
                if (expected == IntPtr.Zero || Marshal.ReadIntPtr(slot) != expected)
                {
                    Log("WARN: Skipped cursor hook, unexpected GetCursorPos slot.");
                    return;
                }
                uint oldProt;
                if (VirtualProtect(slot, (UIntPtr)4, PAGE_READWRITE, out oldProt))
                {
                    s_origGetCursorPos = Marshal.ReadIntPtr(slot);
                    Marshal.WriteIntPtr(slot, s_hookGetCursorPosPtr);
                    uint dummy;
                    VirtualProtect(slot, (UIntPtr)4, oldProt, out dummy);
                    Log("Hooked USER32!GetCursorPos IAT slot 0x004604AC (orig=0x" + s_origGetCursorPos.ToInt64().ToString("X8") + ")");
                }
            }
            catch (Exception ex)
            {
                Log("WARN: GetCursorPos IAT hook failed: " + ex.Message);
            }
        }

        private static void ApplyWindowLayout(IntPtr hWnd, int gameW, int gameH)
        {
            uint exStyle = (uint)GetWindowLongA(hWnd, GWL_EXSTYLE);
            exStyle &= ~WS_EX_TOPMOST; // Allow Alt+Tab cleanly on modern Windows
            SetWindowLongA(hWnd, GWL_EXSTYLE, (int)exStyle);

            if (s_cfgWindowed)
            {
                uint style = WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_VISIBLE;
                SetWindowLongA(hWnd, GWL_STYLE, (int)style);

                RECT work;
                if (!SystemParametersInfoA(SPI_GETWORKAREA, 0, out work, 0))
                {
                    work.left = 0; work.top = 0;
                    work.right = GetSystemMetrics(SM_CXSCREEN);
                    work.bottom = GetSystemMetrics(SM_CYSCREEN);
                }
                int workW = work.right - work.left;
                int workH = work.bottom - work.top;

                int scale = s_cfgScale;
                RECT pad = new RECT { left = 0, top = 0, right = 0, bottom = 0 };
                AdjustWindowRectEx(ref pad, style, false, exStyle);
                int availW = Math.Max(1, workW - (pad.right - pad.left));
                int availH = Math.Max(1, workH - (pad.bottom - pad.top));
                int maxSx = Math.Max(1, availW / gameW);
                int maxSy = Math.Max(1, availH / gameH);
                int maxScale = Math.Min(maxSx, maxSy);
                if (scale <= 0 || scale > maxScale)
                    scale = maxScale;
                int cw = gameW * scale;
                int ch = gameH * scale;
                if (cw > availW || ch > availH)
                {
                    double f = Math.Min((double)availW / cw, (double)availH / ch);
                    cw = Math.Max(1, (int)Math.Floor(cw * f));
                    ch = Math.Max(1, (int)Math.Floor(ch * f));
                }
                RECT wr = new RECT { left = 0, top = 0, right = cw, bottom = ch };
                AdjustWindowRectEx(ref wr, style, false, exStyle);
                int winW = wr.right - wr.left;
                int winH = wr.bottom - wr.top;
                int x = work.left + (workW - winW) / 2;
                int y = work.top + (workH - winH) / 2;
                if (x < work.left) x = work.left;
                if (y < work.top) y = work.top;
                SetWindowPos(hWnd, new IntPtr(-2) /*HWND_NOTOPMOST*/, x, y, winW, winH, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
                Log("Windowed layout: scale=" + scale + " client=" + cw + "x" + ch + " win=" + winW + "x" + winH + " pos=(" + x + "," + y + ")");
            }
            else
            {
                uint style = WS_POPUP | WS_VISIBLE;
                SetWindowLongA(hWnd, GWL_STYLE, (int)style);
                int sw = GetSystemMetrics(SM_CXSCREEN);
                int sh = GetSystemMetrics(SM_CYSCREEN);
                SetWindowPos(hWnd, new IntPtr(-2) /*HWND_NOTOPMOST*/, 0, 0, sw, sh, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
                Log("Borderless fullscreen layout: screen=" + sw + "x" + sh + " game=" + gameW + "x" + gameH);
            }
            UpdateViewport(hWnd, gameW, gameH);
        }

        private static void UpdateViewport(IntPtr hWnd, int gameW, int gameH)
        {
            RECT rc;
            if (!GetClientRect(hWnd, out rc)) return;
            int cw = rc.right - rc.left;
            int ch = rc.bottom - rc.top;
            if (cw <= 0 || ch <= 0 || gameW <= 0 || gameH <= 0) return;

            s_clientW = cw;
            s_clientH = ch;
            if (s_cfgKeepAspect)
            {
                double sx = (double)cw / gameW;
                double sy = (double)ch / gameH;
                double s = Math.Min(sx, sy);
                s_vpW = Math.Max(1, (int)Math.Round(gameW * s));
                s_vpH = Math.Max(1, (int)Math.Round(gameH * s));
                s_vpX = (cw - s_vpW) / 2;
                s_vpY = (ch - s_vpH) / 2;
            }
            else
            {
                s_vpX = 0;
                s_vpY = 0;
                s_vpW = cw;
                s_vpH = ch;
            }
            s_needClearBars = true;
        }

        private static int MapViewportPixel(int pixel, int viewSize, int gameSize, bool edgeScroll)
        {
            // StretchDIBits samples the center of the destination pixel. Only
            // the battle edge-scroll poll needs to reach a cropped outer texel.
            if (pixel < 0 || (edgeScroll && pixel == 0)) return 0;
            if (pixel >= viewSize || (edgeScroll && pixel == viewSize - 1)) return gameSize - 1;
            return (int)(((2L * pixel + 1) * gameSize) / (2L * viewSize));
        }

        private static void MapClientToGame(int cx, int cy, int gameW, int gameH, out int gx, out int gy,
            bool edgeScroll = false)
        {
            int vw = s_vpW > 0 ? s_vpW : gameW;
            int vh = s_vpH > 0 ? s_vpH : gameH;
            gx = MapViewportPixel(cx - s_vpX, vw, gameW, edgeScroll);
            gy = MapViewportPixel(cy - s_vpY, vh, gameH, edgeScroll);
        }

        private static IntPtr SubclassedWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            IntPtr orig = s_origWndProc;
            int gameW = 640, gameH = 480;
            lock (s_sync)
            {
                if (s_activeDD != null) { gameW = s_activeDD.GameW; gameH = s_activeDD.GameH; }
            }

            if (msg != WM_DESTROY)
            {
                PollBgmTelemetry();
            }

            if (msg == WM_ACTIVATEAPP) s_hasFocus = wParam != IntPtr.Zero;
            if (msg == WM_KILLFOCUS || msg == WM_DESTROY || (msg == WM_ACTIVATEAPP && !s_hasFocus))
                ResetBattleInput();
            if (s_nativeHover != null)
            {
                if (msg == WM_INPUT)
                {
                    if (wParam == IntPtr.Zero) OnBattleKeyboard(hWnd, lParam);
                    return DefWindowProcA(hWnd, msg, wParam, lParam);
                }
                if ((s_cursorSprite != IntPtr.Zero || s_rawSides != 0 || s_controlSides != 0 || s_ctrlLeftDown) &&
                    !IsInActiveMainGameBattle()) ResetBattleInput();
                if ((msg == WM_KEYDOWN || msg == WM_KEYUP || msg == WM_SYSKEYDOWN || msg == WM_SYSKEYUP) &&
                    wParam.ToInt32() == VK_CONTROL)
                    OnControlChange(hWnd, (lParam.ToInt32() & 0x01000000) != 0 ? 2 : 1,
                        msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN, false);
            }

            if (msg == WM_ERASEBKGND)
            {
                s_needClearBars = true;
                return (IntPtr)1;
            }
            else if (msg == WM_SIZE)
            {
                // Shield Lord2's g_ScreenSize and g_BackBufferSurface->w/h from real window size
                lock (s_sync) { UpdateViewport(hWnd, gameW, gameH); }
                IntPtr fakeLParam = (IntPtr)((gameH << 16) | (gameW & 0xFFFF));
                return CallWindowProcA(orig, hWnd, msg, wParam, fakeLParam);
            }
            else if (msg == WM_MOVE)
            {
                IntPtr res = CallWindowProcA(orig, hWnd, msg, wParam, lParam);
                if (s_isLord2Exe)
                {
                    // Keep g_Engine.windowOrigin=(0,0) so Cursor_TickAnimate matches virtualized GetCursorPos
                    Marshal.WriteInt32((IntPtr)Lord2WinOriginX, 0);
                    Marshal.WriteInt32((IntPtr)Lord2WinOriginY, 0);
                }
                return res;
            }
            else if (msg == WM_SETCURSOR)
            {
                int hit = lParam.ToInt32() & 0xFFFF;
                if (hit != HTCLIENT)
                {
                    ClearBattleCursor();
                    SetCursor(LoadCursorA(IntPtr.Zero, (IntPtr)32512)); // IDC_ARROW on titlebar/borders
                    return (IntPtr)1;
                }
            }
            else if (msg == WM_MOUSEMOVE || msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP ||
                     msg == WM_LBUTTONDBLCLK || msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP || msg == WM_RBUTTONDBLCLK)
            {
                if (s_nativeHover != null && (msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP))
                    wParam = BattleButtonKeys(hWnd, msg, wParam);
                int raw = lParam.ToInt32();
                int cx = (short)(raw & 0xFFFF);
                int cy = (short)((raw >> 16) & 0xFFFF);
                int gx, gy;
                lock (s_sync) { MapClientToGame(cx, cy, gameW, gameH, out gx, out gy); }
                lParam = (IntPtr)((gy << 16) | (gx & 0xFFFF));
            }
            else if (msg == WM_PAINT)
            {
                IntPtr res = CallWindowProcA(orig, hWnd, msg, wParam, lParam);
                ValidateRect(hWnd, IntPtr.Zero);
                bool shouldPresent;
                lock (s_sync)
                {
                    s_needClearBars = true;
                    shouldPresent = MarkDirty();
                }
                if (shouldPresent) PresentThrottled(false);
                return res;
            }
            else if (msg == WM_DESTROY)
            {
                lock (s_sync)
                {
                    if (s_activeDD != null && s_activeDD.Hwnd == hWnd) s_activeDD.Hwnd = IntPtr.Zero;
                    s_hookedHwnd = IntPtr.Zero;
                }
                StopPresentThread();
                return CallWindowProcA(orig, hWnd, msg, wParam, lParam);
            }

            IntPtr result = CallWindowProcA(orig, hWnd, msg, wParam, lParam);
            // Outside a forced preview Windows owns the normal game cursor.
            if (msg == WM_SETCURSOR && s_cursorSprite == IntPtr.Zero && BattleFocused(hWnd))
            {
                byte* cursor = *(byte**)Lord2GActiveCursor;
                if (cursor != null)
                {
                    IntPtr frame = *(IntPtr*)(cursor + 0x14);
                    if (frame != IntPtr.Zero && GetCursor() != frame) SetCursor(frame);
                }
            }
            return result;
        }

        private static void WritePatchLog(string msg)
        {
            if (string.IsNullOrEmpty(s_logPath)) return;
            try
            {
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine);
                File.AppendAllText(s_logPath, line, Encoding.UTF8);
            }
            catch { }
        }
        private static uint QueryMciStatus(uint devId, uint item, out uint err)
        {
            var sp = new MCI_STATUS_PARMS();
            sp.dwCallback = IntPtr.Zero;
            sp.dwReturn = 0;
            sp.dwItem = item;
            sp.dwTrack = 0;
            err = mciSendCommandA(devId, 0x0814u /* MCI_STATUS */, 0x0102u /* MCI_STATUS_ITEM | MCI_WAIT */, (IntPtr)(&sp));
            return sp.dwReturn;
        }

        private static string FormatMciMode(uint mode, uint err)
        {
            if (err != 0) return "err=" + err;
            if (mode == 526u) return "526(PLAY)";
            if (mode == 525u) return "525(STOP)";
            if (mode == 529u) return "529(PAUSE)";
            if (mode == 524u) return "524(NOT_READY)";
            return mode.ToString();
        }

        private static void LogBgmMciSnapshot(uint pc)
        {
            uint isFile = *(uint*)PatchEngine.BgmVaIsFile;
            uint curIdx = *(uint*)PatchEngine.BgmVaCurIdx;
            uint dev0 = *(uint*)PatchEngine.BgmVaDev0;
            uint dev1 = *(uint*)PatchEngine.BgmVaDev1;
            uint oe0 = *(uint*)PatchEngine.BgmVaOpenErr0;
            uint oe1 = *(uint*)PatchEngine.BgmVaOpenErr1;
            uint pe = *(uint*)PatchEngine.BgmVaPlayErr;
            uint activeDev = (isFile != 0 && curIdx != 0 && dev1 != 0) ? dev1 : dev0;
            uint modeErr = 0, posErr = 0, lenErr = 0;
            uint mode = 0, posMs = 0, lenMs = 0;
            if (activeDev != 0)
            {
                mode = QueryMciStatus(activeDev, 4u /* MCI_STATUS_MODE */, out modeErr);
                posMs = QueryMciStatus(activeDev, 2u /* MCI_STATUS_POSITION */, out posErr);
                lenMs = QueryMciStatus(activeDev, 1u /* MCI_STATUS_LENGTH */, out lenErr);
            }
            string line = string.Format(
                "BGM MCI verified: isFile={0} curIdx={1} dev0={2} (openErr={3}) dev1={4} (openErr={5}) activeDev={6} playCount={7} playErr={8} mode={9} posMs={10} lenMs={11}",
                isFile, curIdx, dev0, oe0, dev1, oe1, activeDev, pc, pe,
                FormatMciMode(mode, modeErr), posErr == 0 ? posMs.ToString() : ("err=" + posErr), lenErr == 0 ? lenMs.ToString() : ("err=" + lenErr));
            WritePatchLog(line);
        }

        private static void PollBgmTelemetry()
        {
            if (s_bgmPollInFlight || !s_isLord2Exe || string.IsNullOrEmpty(s_logPath)) return;
            if (PatchEngine.BgmVaPlayCount == 0u || PatchEngine.BgmVaIsFile == 0u) return;

            uint playCount = *(uint*)PatchEngine.BgmVaPlayCount;
            if (playCount == 0) return;
            if (playCount != s_bgmLastPlayCount)
            {
                s_bgmLastPlayCount = playCount;
                s_bgmPendingVerifyTick = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
                return;
            }
            if (s_bgmPendingVerifyTick == 0 || Stopwatch.GetTimestamp() < s_bgmPendingVerifyTick) return;

            s_bgmPendingVerifyTick = 0;
            s_bgmPollInFlight = true;
            try { LogBgmMciSnapshot(playCount); }
            catch (Exception ex) { WritePatchLog("WARN: PollBgmTelemetry exception: " + ex.Message); }
            finally { s_bgmPollInFlight = false; }
        }
        private static bool IsInActiveMainGameBattle()
        {
            if (!s_isLord2Exe) return true;
            if (*(uint*)Lord2GActiveWndProcCb != Lord2MainGameWndProcThunk) return false;
            if (*(uint*)Lord2GMainGame == 0) return false;
            if (*(uint*)Lord2GActiveMovie != 0) return false;
            if (*(byte*)Lord2GInModalFreeze != 0) return false;
            if (*(uint*)Lord2GActivePopup != 0) return false;
            return true;
        }

        private static bool HookedGetCursorPos(out POINT lpPoint)
        {
            bool ok = GetCursorPos(out lpPoint);
            IntPtr hWnd = s_hookedHwnd;
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return ok;

            int gameW = 640, gameH = 480;
            lock (s_sync)
            {
                if (s_activeDD != null) { gameW = s_activeDD.GameW; gameH = s_activeDD.GameH; }
            }

            // Lord2 ignores the return value. A failed poll at (0,0) would scroll
            // the camera between mouse-down and release, changing the world rectangle.
            if (!ok || !s_hasFocus || GetForegroundWindow() != hWnd)
            {
                lpPoint.x = gameW / 2;
                lpPoint.y = gameH / 2;
                return true;
            }

            POINT cli = lpPoint;
            if (!ScreenToClient(hWnd, ref cli))
            {
                lpPoint.x = gameW / 2;
                lpPoint.y = gameH / 2;
                return true;
            }

            bool inBattle = IsInActiveMainGameBattle();
            if (inBattle)
            {
                // In windowed battle mode, allow an outer border/titlebar margin band so edge-scrolling
                // isn't trapped on a 1px razor edge; outside that band neutralize to screen center.
                int padX = s_cfgWindowed ? 28 : 0;
                int padTop = s_cfgWindowed ? 36 : 0;
                int padBot = s_cfgWindowed ? 28 : 0;
                if (cli.x < -padX || cli.y < -padTop || cli.x >= s_clientW + padX || cli.y >= s_clientH + padBot)
                {
                    lpPoint.x = gameW / 2;
                    lpPoint.y = gameH / 2;
                    return true;
                }
            }
            else
            {
                if (cli.x < 0 || cli.y < 0 || cli.x >= s_clientW || cli.y >= s_clientH)
                {
                    lpPoint.x = gameW / 2;
                    lpPoint.y = gameH / 2;
                    return true;
                }
            }

            int gx, gy;
            lock (s_sync) { MapClientToGame(cli.x, cli.y, gameW, gameH, out gx, out gy, inBattle); }
            if (!inBattle && gameW > 2 && gameH > 2)
            {
                // Suppress pillarbox/letterbox black-bar WM_COMMAND(4..11) edge-scroll floods on non-battle screens
                if (gx < 1) gx = 1;
                else if (gx >= gameW - 1) gx = gameW - 2;
                if (gy < 1) gy = 1;
                else if (gy >= gameH - 1) gy = gameH - 2;
            }
            lpPoint.x = gx;
            lpPoint.y = gy;
            return true;
        }

        // ============================================================
        // Presentation (Async Double-Buffered GDI StretchDIBits + FPS Cap)
        // ============================================================
        private static void StartPresentThreadIfNeeded()
        {
            if (!s_cfgAsyncPresent || s_presentThread != null) return;
            s_stopPresent = false;
            if (s_presentSignal == null) s_presentSignal = new AutoResetEvent(false);
            s_presentThread = new Thread(PresentLoop);
            s_presentThread.IsBackground = true;
            s_presentThread.Name = "Lord2DdrawPresent";
            s_presentThread.Priority = ThreadPriority.AboveNormal;
            s_presentThread.Start();
        }

        private static void StopPresentThread()
        {
            Thread t;
            lock (s_sync)
            {
                t = s_presentThread;
                s_presentThread = null;
                s_stopPresent = true;
            }
            if (t != null)
            {
                try { if (s_presentSignal != null) s_presentSignal.Set(); } catch { }
                try { if (Thread.CurrentThread != t) t.Join(500); } catch { }
            }
            lock (s_presentLock)
            {
                if (s_snapPtr != IntPtr.Zero && s_presentThread == null)
                {
                    Marshal.FreeHGlobal(s_snapPtr);
                    s_snapPtr = IntPtr.Zero;
                    s_snapCapacity = 0;
                }
            }
        }

        private static void PresentThrottled(bool force)
        {
            if (s_cfgAsyncPresent && s_presentThread != null)
            {
                if (force)
                {
                    lock (s_sync) { s_dirty = true; }
                }
                AutoResetEvent sig = s_presentSignal;
                if (sig != null) sig.Set();
                return;
            }

            long now = Stopwatch.GetTimestamp();
            bool doNow = false;
            lock (s_sync)
            {
                if (s_activeDD == null || s_activeDD.Primary == null || s_activeDD.Hwnd == IntPtr.Zero)
                    return;
                SurfaceObj pri = s_activeDD.Primary;
                if (pri.LockCount > 0 || pri.DcCheckedOut)
                {
                    // Defer snapshot until final Unlock/ReleaseDC to prevent torn primary reads.
                    if (force) s_dirty = true;
                    return;
                }
                if (force || s_minIntervalTicks <= 0 || (now - s_lastPresentTick) >= s_minIntervalTicks)
                {
                    doNow = true;
                    s_lastPresentTick = now;
                    // s_dirty is cleared inside PresentSnapshotAndDraw once bytes are actually copied.
                    if (force) s_dirty = true;
                }
            }
            if (doNow) PresentSnapshotAndDraw();
        }

        private static void PresentLoop()
        {
            AutoResetEvent sig = s_presentSignal;
            while (!s_stopPresent)
            {
                bool hasDirty;
                bool locked;
                lock (s_sync)
                {
                    hasDirty = s_dirty;
                    SurfaceObj pri = (s_activeDD != null) ? s_activeDD.Primary : null;
                    locked = (pri != null && (pri.LockCount > 0 || pri.DcCheckedOut));
                }
                if (!hasDirty || locked)
                {
                    sig.WaitOne(locked ? 5 : 50);
                    continue;
                }

                if (s_minIntervalTicks > 0)
                {
                    long remTicks = s_minIntervalTicks - (Stopwatch.GetTimestamp() - s_lastPresentTick);
                    if (remTicks > 0)
                    {
                        int remMs = (int)((remTicks * 1000) / Stopwatch.Frequency);
                        if (remMs > 0) Thread.Sleep(remMs);
                    }
                }
                if (s_cfgCoalesceMs > 0)
                {
                    Thread.Sleep(s_cfgCoalesceMs);
                }
                if (s_stopPresent) break;

                PresentSnapshotAndDraw();
            }
        }

        private static void PresentSnapshotAndDraw()
        {
            lock (s_presentLock)
            {
                if (s_stopPresent) return;

                IntPtr hWnd;
                int w, h, pitch;
                int vpX, vpY, vpW, vpH, cw, ch;
                bool clearBars;
                IntPtr snap;

                lock (s_sync)
                {
                    DirectDrawObj dd = s_activeDD;
                    if (dd == null || dd.Primary == null) return;
                    SurfaceObj pri = dd.Primary;
                    hWnd = dd.Hwnd;
                    if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return;
                    if (!s_dirty) return;
                    if (pri.LockCount > 0 || pri.DcCheckedOut) return;

                    if (pri.MemDC != IntPtr.Zero) GdiFlush();

                    w = pri.Width;
                    h = pri.Height;
                    pitch = pri.Pitch;
                    int bytes = pitch * h;
                    if (bytes <= 0) return;

                    if (s_snapCapacity < bytes)
                    {
                        if (s_snapPtr != IntPtr.Zero) Marshal.FreeHGlobal(s_snapPtr);
                        s_snapPtr = Marshal.AllocHGlobal(bytes);
                        s_snapCapacity = bytes;
                    }
                    CopyBytes((byte*)s_snapPtr, (byte*)pri.DibBits, bytes);
                    snap = s_snapPtr;
                    if (s_cursorSprite != IntPtr.Zero) DrawBattleCursor((byte*)snap, w, h, pitch);

                    vpX = s_vpX; vpY = s_vpY; vpW = s_vpW; vpH = s_vpH;
                    cw = s_clientW; ch = s_clientH;
                    clearBars = s_needClearBars;
                    s_needClearBars = false;
                    s_dirty = false;
                    s_lastPresentTick = Stopwatch.GetTimestamp();
                }

                long t0 = Stopwatch.GetTimestamp();
                IntPtr wndDC = GetDC(hWnd);
                if (wndDC == IntPtr.Zero) return;
                try
                {
                    if (clearBars && (vpX > 0 || vpY > 0 || vpW < cw || vpH < ch))
                    {
                        IntPtr blackBrush = GetStockObject(4); // BLACK_BRUSH
                        if (vpY > 0)
                        {
                            RECT top = new RECT { left = 0, top = 0, right = cw, bottom = vpY };
                            FillRect(wndDC, ref top, blackBrush);
                            RECT bot = new RECT { left = 0, top = vpY + vpH, right = cw, bottom = ch };
                            FillRect(wndDC, ref bot, blackBrush);
                        }
                        if (vpX > 0)
                        {
                            RECT lft = new RECT { left = 0, top = 0, right = vpX, bottom = ch };
                            FillRect(wndDC, ref lft, blackBrush);
                            RECT rgt = new RECT { left = vpX + vpW, top = 0, right = cw, bottom = ch };
                            FillRect(wndDC, ref rgt, blackBrush);
                        }
                    }

                    int mode = s_cfgSmoothScale ? HALFTONE : COLORONCOLOR;
                    SetStretchBltMode(wndDC, mode);
                    if (s_cfgSmoothScale) SetBrushOrgEx(wndDC, 0, 0, IntPtr.Zero);

                    BITMAPINFO565 bmi = new BITMAPINFO565
                    {
                        biSize = 40,
                        biWidth = w,
                        biHeight = -h, // top-down
                        biPlanes = 1,
                        biBitCount = 16,
                        biCompression = BI_BITFIELDS,
                        biSizeImage = (uint)(pitch * h),
                        maskR = RMASK_565,
                        maskG = GMASK_565,
                        maskB = BMASK_565
                    };

                    StretchDIBits(wndDC, vpX, vpY, vpW, vpH,
                        0, 0, w, h,
                        snap, ref bmi, DIB_RGB_COLORS, SRCCOPY);
                }
                finally
                {
                    ReleaseDC(hWnd, wndDC);
                }
                long dt = Stopwatch.GetTimestamp() - t0;
                s_presentCount++;
                s_presentTotalTicks += dt;
            }
        }

        // ============================================================
        // Low-level Memory Helpers
        // ============================================================
        private static void ZeroBytes(byte* dst, int count)
        {
            int i = 0;
            while (i + 4 <= count)
            {
                *(uint*)(dst + i) = 0;
                i += 4;
            }
            while (i < count)
            {
                dst[i++] = 0;
            }
        }

        private static void CopyBytes(byte* dst, byte* src, int count)
        {
            int i = 0;
            while (i + 16 <= count)
            {
                *(ulong*)(dst + i) = *(ulong*)(src + i);
                *(ulong*)(dst + i + 8) = *(ulong*)(src + i + 8);
                i += 16;
            }
            while (i + 4 <= count)
            {
                *(uint*)(dst + i) = *(uint*)(src + i);
                i += 4;
            }
            while (i < count)
            {
                dst[i] = src[i];
                i++;
            }
        }
    }
}
