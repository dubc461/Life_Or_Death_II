using System;
using System.Runtime.InteropServices;

namespace Lord2Patch
{
    public static unsafe partial class DdrawProxy
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputDevice
        {
            public ushort Page, Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawKeyboardInput
        {
            public uint Type, Size;
            public IntPtr Device, Param;
            public ushort Scan, Flags, Reserved, Key;
            public uint Message, Extra;
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterRawInputDevices(ref RawInputDevice device, uint count, uint size);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr handle, uint command, out RawKeyboardInput input,
            ref uint size, uint headerSize);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProcA(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int ShowCursor(bool show);

        // Only the game thread reads native cursor objects. Presentation
        // uses a private copy of the current 32x32 AND and XOR masks.
        private static readonly byte[] s_cursorMasks = new byte[256];
        private static IntPtr s_cursorSprite;
        private static int s_cursorFrame, s_cursorX, s_cursorY;

        // Only the window thread enters the original map picker. Calling the
        // hover routine directly never advances the simulation or issues orders.
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate void NativeHover(IntPtr game, IntPtr window, uint msg, int keys, int point);
        private static NativeHover s_nativeHover;

        private static bool s_fixForceAttack;
        private static bool s_ctrlLeftDown;
        private static int s_controlSides, s_rawSides;
        private static bool s_updatingHover;

        private static void InstallBattleInput(IntPtr window)
        {
            if (!s_isLord2Exe || !s_fixForceAttack) return;
            s_nativeHover = (NativeHover)Marshal.GetDelegateForFunctionPointer(
                (IntPtr)0x00410180, typeof(NativeHover));
            // Foreground only. Leave normal keyboard messages enabled.
            RawInputDevice keyboard = new RawInputDevice { Page = 1, Usage = 6, Target = window };
            RegisterRawInputDevices(ref keyboard, 1, (uint)sizeof(RawInputDevice));
        }

        private static void ResetBattleInput()
        {
            s_controlSides = s_rawSides = 0;
            s_ctrlLeftDown = false;
            ClearBattleCursor();
        }

        private static bool BattleFocused(IntPtr window)
        {
            if (s_nativeHover == null || !s_hasFocus || window != s_hookedHwnd ||
                !IsInActiveMainGameBattle() || GetForegroundWindow() != window) return false;
            // WM_INPUT can arrive outside the normal DispatchEvent path.
            // Respect the same loading and player gates as the native caller.
            byte* game = *(byte**)Lord2GMainGame;
            return *(uint*)PatchEngine.GMap != 0 && *(uint*)PatchEngine.GStationMgr != 0 &&
                game[1] == 0 && (game[8] != 3 || game[0xbe4 + game[0x29] * 0x2d8] != 0);
        }

        private static bool ControlDown()
        {
            // Key state from the message queue can lag a raw key release.
            return s_controlSides != 0 || GetAsyncKeyState(VK_CONTROL) < 0;
        }

        private static void OnBattleKeyboard(IntPtr window, IntPtr handle)
        {
            RawKeyboardInput input;
            uint size = (uint)sizeof(RawKeyboardInput);
            const uint RID_INPUT = 0x10000003, RIM_TYPEKEYBOARD = 1;
            if (GetRawInputData(handle, RID_INPUT, out input, ref size, (uint)(8 + 2 * IntPtr.Size)) !=
                sizeof(RawKeyboardInput) || input.Type != RIM_TYPEKEYBOARD || input.Key != VK_CONTROL ||
                (input.Flags & 4) != 0) return;

            OnControlChange(window, (input.Flags & 2) != 0 ? 2 : 1, (input.Flags & 1) == 0, true);
        }

        private static void OnControlChange(IntPtr window, int side, bool down, bool raw)
        {
            if (!BattleFocused(window))
            {
                ResetBattleInput();
                return;
            }

            // Raw and translated key events may arrive in separate batches.
            // Use one source per side, retaining a delivered press until its
            // release, including on keyboards that only send window messages.
            if (raw) s_rawSides |= side;
            else if ((s_rawSides & side) != 0)
            {
                // Discard the duplicate press, but allow key-up to recover
                // from a missed raw release. A subsequent press may come
                // from a keyboard which sends translated messages only.
                if (down) return;
                s_rawSides &= ~side;
                const int VK_LCONTROL = 0xa2, VK_RCONTROL = 0xa3;
                if (GetAsyncKeyState(side == 1 ? VK_LCONTROL : VK_RCONTROL) < 0) return;
            }
            int previous = s_controlSides;
            if (down) s_controlSides |= side;
            else s_controlSides &= ~side;
            if ((previous == 0) == (s_controlSides == 0)) return;

            UpdateBattleHover(*(IntPtr*)Lord2GMainGame, window, WM_INPUT,
                down ? MK_CONTROL : 0, 0);
        }

        private static IntPtr BattleButtonKeys(IntPtr window, uint msg, IntPtr wParam)
        {
            if (!BattleFocused(window)) return wParam;
            int keys = wParam.ToInt32();
            if (ControlDown() || (msg == WM_LBUTTONUP && s_ctrlLeftDown)) keys |= MK_CONTROL;
            // The original handler issues orders on release.
            s_ctrlLeftDown = msg == WM_LBUTTONDOWN && (keys & MK_CONTROL) != 0;
            return (IntPtr)keys;
        }

        private static bool TryBattlePoint(IntPtr window, out int point)
        {
            point = 0;
            POINT p;
            if (!GetCursorPos(out p) || !ScreenToClient(window, ref p)) return false;
            lock (s_sync)
            {
                if (s_activeDD == null || p.x < s_vpX || p.y < s_vpY ||
                    p.x >= s_vpX + s_vpW || p.y >= s_vpY + s_vpH) return false;
                int x, y;
                MapClientToGame(p.x, p.y, s_activeDD.GameW, s_activeDD.GameH, out x, out y);
                point = (y << 16) | (x & 0xffff);
                return true;
            }
        }

        // One path for the native dispatcher, idle, and immediate Ctrl changes.
        // The original message and mouse flags still go to MainGame_InputHandler.
        internal static void UpdateBattleHover(IntPtr game, IntPtr window, uint msg, int keys, int point)
        {
            if (s_updatingHover) return;
            s_updatingHover = true;
            try
            {
                bool button = msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP;
                bool controlKey = (msg == WM_KEYDOWN || msg == WM_KEYUP ||
                    msg == WM_SYSKEYDOWN || msg == WM_SYSKEYUP) && keys == VK_CONTROL;
                bool force = button || msg == WM_INPUT ? (keys & MK_CONTROL) != 0 :
                    (msg == WM_MOUSEMOVE && (keys & MK_CONTROL) != 0) || ControlDown();
                if (controlKey && !force && (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN))
                    return; // stale translated key-down after raw release

                bool refresh = force || controlKey || msg == WM_INPUT || s_cursorSprite != IntPtr.Zero;
                if (refresh && BattleFocused(window))
                {
                    // Button coordinates belong to the event. Hover and Ctrl
                    // release both need the current pointer, including at rest.
                    int live;
                    if (button) msg = WM_MOUSEMOVE;
                    else if (TryBattlePoint(window, out live))
                    {
                        point = live;
                        msg = WM_MOUSEMOVE;
                    }
                    else force = false;
                }
                else force = false;

                // This wParam copy is private to the native hover function.
                s_nativeHover(game, window, msg, force ? MK_CONTROL : 0, point);
                if (force) PublishBattleCursor((byte*)game, point);
                else ClearBattleCursor();
            }
            finally { s_updatingHover = false; }
        }

        // Commit only a fully resolved map cursor, without retaining the
        // native target pointer or modifying any pixels on the primary surface.
        private static void PublishBattleCursor(byte* game, int point)
        {
            byte* cursor = *(byte**)Lord2GActiveCursor;
            if (cursor == null || (cursor != *(byte**)(game + 0x6b8) && cursor != *(byte**)(game + 0x6a8)) ||
                *(ushort*)(cursor + 8) != 32 || *(ushort*)(cursor + 10) != 32 ||
                *(byte**)cursor == null || *(byte**)(cursor + 4) == null)
            {
                ClearBattleCursor();
                return;
            }

            int frame = *(ushort*)(cursor + 0x1a);
            if (frame >= *(ushort*)(cursor + 12)) { ClearBattleCursor(); return; }
            int x = (point & 0xffff) - *(ushort*)(cursor + 14);
            int y = (point >> 16) - *(ushort*)(cursor + 16);
            bool entering = s_cursorSprite == IntPtr.Zero;
            bool changed = s_cursorSprite != (IntPtr)cursor;
            if (!changed && s_cursorFrame == frame && s_cursorX == x && s_cursorY == y) return;
            lock (s_sync)
            {
                if (changed || s_cursorFrame != frame)
                {
                    fixed (byte* masks = s_cursorMasks)
                    {
                        CopyBytes(masks, *(byte**)cursor + frame * 128, 128);
                        CopyBytes(masks + 128, *(byte**)(cursor + 4) + frame * 128, 128);
                    }
                    s_cursorSprite = (IntPtr)cursor;
                    s_cursorFrame = frame;
                }
                s_cursorX = x;
                s_cursorY = y;
                MarkDirty();
            }
            if (entering) ShowCursor(false);
            // Submit a cursor change immediately, even if the next queued
            // message releases Ctrl before the asynchronous presenter wakes.
            if (changed) PresentSnapshotAndDraw();
            else PresentThrottled(false);
        }

        private static void ClearBattleCursor()
        {
            if (s_cursorSprite == IntPtr.Zero) return;
            lock (s_sync)
            {
                s_cursorSprite = IntPtr.Zero;
                MarkDirty();
            }
            PresentSnapshotAndDraw();
            ShowCursor(true);
        }

        // Composite the same monochrome masks as CreateCursor into the
        // top-down RGB565 snapshot. Leave the game's primary surface intact.
        private static void DrawBattleCursor(byte* pixels, int width, int height, int pitch)
        {
            int left = Math.Max(0, -s_cursorX), right = Math.Min(32, width - s_cursorX);
            int top = Math.Max(0, -s_cursorY), bottom = Math.Min(32, height - s_cursorY);
            for (int y = top; y < bottom; y++)
            {
                ushort* row = (ushort*)(pixels + (s_cursorY + y) * pitch);
                for (int x = left; x < right; x++)
                {
                    int offset = y * 4 + (x >> 3), bit = 0x80 >> (x & 7);
                    int value = (s_cursorMasks[offset] & bit) != 0 ? row[s_cursorX + x] : 0;
                    if ((s_cursorMasks[128 + offset] & bit) != 0) value ^= 0xffff;
                    row[s_cursorX + x] = (ushort)value;
                }
            }
        }
    }
}
