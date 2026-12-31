using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Lord2Patch
{
    public static partial class PatchEngine
    {
        // Local game VAs used exclusively by UI / Input fixes (kept private to avoid cross-file coupling).
        private const uint UiGBackBufferSurface = 0x0045af3cu;
        private const uint UiGScreenSize = 0x0045b0d8u;
        private const uint UiGMissionScore = 0x0045a8b4u;
        private const uint UiGPlayerNameBuf = 0x0045ae49u;
        private const uint UiGWndPrevMouseBtn = 0x0045b0a8u;
        private const uint UiGQuitFlag = 0x0045af37u;
        private const uint UiGDblClickTimer = 0x0045af34u;
        private const uint UiGMouseX = 0x0045b0a0u;
        private const uint UiGMouseY = 0x0045b0a4u;
        private const uint UiIatGetKeyState = 0x004604a0u;
        private const uint UiIatGlobalFree = 0x00460410u;
        private const uint UiStrPctD = 0x004548ecu;

        private const uint UiFnHitTestCommandSlot = 0x0040d970u;
        private const uint UiFnGfxSetActiveSurface = 0x00438830u;
        private const uint UiFnGfxBlitOpaque = 0x00438bd0u;
        private const uint UiFnGfxBlitColorKey = 0x00438ff0u;
        private const uint UiFnGdiFontDrawText = 0x0043d290u;
        private const uint UiFnCursorActivate = 0x0043cd30u;
        private const uint UiFnSprintf = 0x00441d70u;
        private const uint UiFnStationPlayVoice = 0x00431210u;
        private const uint UiFnMciMusicStop = 0x0043f370u;

        internal static readonly PatchSig[] UiInputSignatures = new[]
        {
            // 1. fix_hires_panel_hit (A5 + B3: 6 panel y2 hit-rect clamp sites + GOQBOX drop rect validation)
            new PatchSig("ui_hires_hit_hover",    0x004102a5u, "8d 54 0b ff 33 db"),
            new PatchSig("ui_hires_hit_lbtn_bld", 0x0040c013u, "8d 54 0b ff 33 db"),
            new PatchSig("ui_hires_hit_lbtn_que", 0x0040c162u, "8d 54 0b ff 33 db"),
            new PatchSig("ui_hires_hit_goqbox",   0x0040c297u, "55 6a 00 8b ce e8 cf 16 00 00"),
            new PatchSig("ui_hires_hit_lbtn_cmd", 0x0040c33bu, "8d 54 0b ff 33 db"),
            new PatchSig("ui_hires_hit_rbtn_dn",  0x0040c8acu, "8d 54 0b ff 33 db"),
            new PatchSig("ui_hires_hit_rbtn_up",  0x0040c9dcu, "8d 54 0b ff 33 db"),

            // 2. fix_console_cmd (B1-6: 60-char console input cap + "I AM " prefix match & 8-char name cap)
            new PatchSig("ui_console_len_cap",    0x0040b83du, "3c ff 73 08"),
            new PatchSig("ui_console_iam_cmd",    0x0040e090u, "bb 02 00 00 00"),

            // 3. fix_victory_score (B2-1: 64-bit integer victory score math clamped [0, 100])
            new PatchSig("ui_victory_score",      0x00412331u, "8b 4c 24 40 8b c5"),

            // 4. fix_score_freeze (B2-16: non-blocking MissionScore_DrawStars pump + Cutscene_Router_WndProc WM_PAINT)
            new PatchSig("ui_score_draw_stars",   0x00408cf0u, "b8 67 66 66 66 83 ec 34"),
            new PatchSig("ui_score_router_paint", 0x00408dc6u, "0f 84 25 02 00 00"),

            // 5. fix_ghost_drag (B2-9: orphan LButtonUp guard, single-click +0x530 clear, Briefing/Help return cursor restore)
            new PatchSig("ui_ghost_lbtnup_guard", 0x0040bc3fu, "8a 86 30 05 00 00 84 c0 74 6c"),
            new PatchSig("ui_ghost_lbtnup_clear", 0x0040c42bu, "33 c0 89 86 34 05 00 00"),
            new PatchSig("ui_ghost_ret_campmap",  0x004073cau, "a1 c8 ae 45 00 85 c0 74 04 c6 40 09 01"),
            new PatchSig("ui_ghost_ret_help_clk", 0x00408313u, "a1 c8 ae 45 00 3b c3 74 04 c6 40 09 01"),
            new PatchSig("ui_ghost_ret_help_esc", 0x004086d6u, "a1 c8 ae 45 00 3b c3 74 04 c6 40 09 01"),

            // 6. fix_vk_groups (B2-10 + A6-1: VK_NUMPAD0..9 group mapping, F1..F11 drop, NetChoose Shift/numpad/underscore)
            new PatchSig("ui_vk_groups_main",     0x0040b6e1u, "3c 30 72 04 3c 39 76 18"),
            new PatchSig("ui_vk_netchoose_name",  0x0040408eu, "83 fa 61 72 05 83 fa 7a"),

            // 7. fix_briefing_preview (B3: Briefing_Ctor (200,100) -> (190,35) preview background capture)
            new PatchSig("ui_briefing_preview",   0x0040771cu, "6a 64 68 c8 00 00 00"),

            // 8. P-UI-01: Popup_Ctor / Popup_Dtor stack keeping g_ActivePopup (0x0045DFEC) accurate
            new PatchSig("ui_popup_ctor",         0x0043f3c2u, "89 35 ec df 45 00"),
            new PatchSig("ui_popup_dtor",         0x0043f4d0u, "56 8b f1 57 b9 28 af 45 00"),

            // 9. UI-01: CHANGE GROUND bounded copy (<= 8 chars + NUL -> <= 13 B with .BMP, never touches MapMgr+0x18)
            new PatchSig("ui_change_ground_cap",  0x0040ed74u, "8b c1 8b f7 8b fa c1 e9 02 f3 a5 8b c8 83 e1 03 f3 a4"),

            // 10. UI-02: safe_sprintf_80 replacing 14 ExecConsoleCmd calls writing local_280[21] (84 B)
            new PatchSig("ui_con_fmt_01",         0x0040e4ecu, "e8 7f 38 03 00"),
            new PatchSig("ui_con_fmt_02",         0x0040e51au, "e8 51 38 03 00"),
            new PatchSig("ui_con_fmt_03",         0x0040e6c2u, "e8 a9 36 03 00"),
            new PatchSig("ui_con_fmt_04",         0x0040e6f0u, "e8 7b 36 03 00"),
            new PatchSig("ui_con_fmt_05",         0x0040e94au, "e8 21 34 03 00"),
            new PatchSig("ui_con_fmt_06",         0x0040ee24u, "e8 47 2f 03 00"),
            new PatchSig("ui_con_fmt_07",         0x0040f0cdu, "e8 9e 2c 03 00"),
            new PatchSig("ui_con_fmt_08",         0x0040f20eu, "e8 5d 2b 03 00"),
            new PatchSig("ui_con_fmt_09",         0x0040f370u, "e8 fb 29 03 00"),
            new PatchSig("ui_con_fmt_10",         0x0040f8cfu, "e8 9c 24 03 00"),
            new PatchSig("ui_con_fmt_11",         0x0040f96fu, "e8 fc 23 03 00"),
            new PatchSig("ui_con_fmt_12",         0x0040f9f9u, "e8 72 23 03 00"),
            new PatchSig("ui_con_fmt_13",         0x0040fa52u, "e8 19 23 03 00"),
            new PatchSig("ui_con_fmt_14",         0x0040fb1bu, "e8 50 22 03 00"),

            // 11. UI-10 (CHANGE HUMAN 32-bit range + no self->AI) & UI-15 (ZYSUMMER full match)
            new PatchSig("ui_change_human",       0x0040ef95u, "84 c0 7c 40 3c 08 7d 3c 0f be c8"),
            new PatchSig("ui_zysummer_len",       0x0040e176u, "6a 16 68 84 51 45 00"),

            // 12. UI-16 (NetSetup '+' cap 10) & UI-17 (color < 8 + zero local_5a[4])
            new PatchSig("ui_netsetup_plus",      0x004051ddu, "3c 09 73 1b"),
            new PatchSig("ui_netsetup_op1_col",   0x004048c2u, "88 94 08 a4 11 00 00"),
            new PatchSig("ui_netsetup_op2_col",   0x00404839u, "8a 5d f9 88 9c 01 a4 11 00 00"),
            new PatchSig("ui_netsetup_op2_zero",  0x00404a8eu, "bd 88 11 00 00"),

            // 13. UI-05 & UI-19 (owner checks on Shift-select/orders, hide==100, enemy voice)
            new PatchSig("ui_click_sel_p2",       0x0041daefu, "80 fb 01 75 1c"),
            new PatchSig("ui_click_sel_p3",       0x0041db3fu, "80 fb 01 75 1c"),
            new PatchSig("ui_click_sel_p3_voice", 0x0041db78u, "6a 00 8b cf e8 8f 36 01 00"),
            new PatchSig("ui_order_move_own",     0x0041e25cu, "8b 0d c8 ae 45 00"),
            new PatchSig("ui_order_atk_own",      0x0041e386u, "a1 c8 ae 45 00"),
            new PatchSig("ui_ctrl_point",         0x0040cc35u, "e8 46 35 00 00"),
            new PatchSig("ui_ctrl_cursor",        0x00410572u, "33 db c7 44 24 28 08 00 00 00"),
            new PatchSig("ui_order_spc_own",      0x0041e422u, "a1 c8 ae 45 00"),

            // 14. UI-07 (Mem_Malloc full-table GlobalFree) & UI-08 (Mem_Free validate before GlobalFree)
            new PatchSig("ui_mem_malloc_full",    0x0044102du, "33 c0 5f 5e 5d 5b c2 08 00"),
            new PatchSig("ui_mem_free_nop",       0x0044109au, "57 ff 15 10 04 46 00"),
            new PatchSig("ui_mem_free_found",     0x004410d5u, "81 e1 ff ff 00 00 5f"),

            // 15. UI-11 (Error_LogAndExit / Error_Prompt bounded formatting)
            new PatchSig("ui_err_vsprintf_1",     0x004412f9u, "e8 c2 1b 00 00"),
            new PatchSig("ui_err_vsprintf_2",     0x004413a8u, "e8 13 1b 00 00"),

            // 16. UI-18 (Goption zero +0x6dc/+0x6e8/+0x6ec on WM_INITDIALOG)
            new PatchSig("ui_goption_zero",       0x00410b6eu, "8b 44 24 38 3d 00 01 00 00"),

            // 17. UI-20 (BoxSelect threshold + WM_MOUSEMOVE jitter tolerance) & UI-26#4 (no fake LBUTTONUP(0,0))
            new PatchSig("ui_box_select_thresh",  0x0040bc49u, "8b 86 34 05 00 00"),
            new PatchSig("ui_box_draw_thresh",    0x0040d1f3u, "8b 86 34 05 00 00"),
            new PatchSig("ui_dblclick_jitter",    0x00441628u, "8b 44 24 2c 66 c7 05 34 af 45 00 d0 07"),
            new PatchSig("ui_outside_lbtnup",     0x0044165cu, "6a 00 6a 00 68 02 02 00 00 53 ff d6"),

            // 18. UI-22 (Gsave failure status feedback) & UI-25 (WinMain ReleaseDC desktop HDC)
            new PatchSig("ui_gsave_check",        0x00411273u, "e8 88 ae 00 00 eb 10"),
            new PatchSig("ui_winmain_reldc",      0x004419b2u, "6a 67 56 66 a3 ce b0 45 00"),

            // 19. UI-26 #1 (null guards on g_MciMusic / g_ActivePopup)
            new PatchSig("ui_shutdown_mci_null",  0x004405e6u, "8b 8d 5c 01 00 00 e8 7f ed ff ff"),
            new PatchSig("ui_mcinotify_null",     0x004416a8u, "8b 0d 84 b0 45 00 8b 44 24 2c"),
            new PatchSig("ui_infopopup_null",     0x00401590u, "a1 ec df 45 00 56 8b 48 08"),

            // 20. UI-26 #6 (Help_WndProc bounded 256-iteration guard when help_new_units_first=0; reuses CoreSignatures["help_wndproc_nav"])
            new PatchSig("ui_help_loop_up",       0x00408419u, "8b 46 0c 48 89 46 0c"),
            new PatchSig("ui_help_loop_dn",       0x004084deu, "8b 4e 0c 41 8b c1 89 4e 0c"),
            new PatchSig("ui_help_loop_home",     0x0040859au, "8b 4e 0c 41 8b c1 89 4e 0c"),
            new PatchSig("ui_help_loop_end",      0x0040865eu, "8b 46 0c 48 89 46 0c"),
        };

        private static byte[] MakeUiJccPatch(byte jccOp2, uint fromVa, uint toVa)
        {
            byte[] b = new byte[6];
            b[0] = 0x0f;
            b[1] = jccOp2;
            int rel = unchecked((int)(toVa - (fromVa + 6u)));
            b[2] = (byte)(rel & 0xff);
            b[3] = (byte)((rel >> 8) & 0xff);
            b[4] = (byte)((rel >> 16) & 0xff);
            b[5] = (byte)((rel >> 24) & 0xff);
            return b;
        }

        internal static void ApplyFixes_UiInput(
            Asm32 asm, PatchConfig cfg,
            List<string> applied, List<Action> patchJobs, Action<string> log)
        {
            // 1. fix_hires_panel_hit (A5 + B3)
            if (cfg.FixHiresPanelHit)
            {
                asm.Align(16);
                uint vaClampY2 = asm.Label("ui_clamp_panel_y2");
                EmitUiPanelY2ClampHelper(asm);

                asm.Align(16);
                uint vaGoqbox = asm.Label("ui_goqbox_drop_check");
                EmitUiGoqboxDropHook(asm);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_hover"),    MakeCallPatch(0x004102a5u, vaClampY2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_lbtn_bld"), MakeCallPatch(0x0040c013u, vaClampY2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_lbtn_que"), MakeCallPatch(0x0040c162u, vaClampY2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_goqbox"),   MakeJmpPatch(0x0040c297u, vaGoqbox, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_lbtn_cmd"), MakeCallPatch(0x0040c33bu, vaClampY2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_rbtn_dn"),  MakeCallPatch(0x0040c8acu, vaClampY2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_hires_hit_rbtn_up"),  MakeCallPatch(0x0040c9dcu, vaClampY2, 6), log)) ok++;
                    if (ok == 7) applied.Add("fix_hires_panel_hit(7/7)");
                    else log("WARN: fix_hires_panel_hit partial=" + ok + "/7");
                });
            }

            // 2. fix_console_cmd (B1-6)
            if (cfg.FixConsoleCmd)
            {
                asm.Align(16);
                uint vaIamHook = asm.Label("ui_console_iam_hook");
                EmitUiConsoleIamHook(asm);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_console_len_cap"), new byte[] { 0x3c, 0x3c, 0x73, 0x08 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_console_iam_cmd"), MakeJmpPatch(0x0040e090u, vaIamHook, 5), log)) ok++;
                    if (ok == 2) applied.Add("fix_console_cmd(2/2)");
                    else log("WARN: fix_console_cmd partial=" + ok + "/2");
                });
            }

            // 3. fix_victory_score (B2-1)
            if (cfg.FixVictoryScore)
            {
                asm.Align(4);
                uint vaVicDenLo = asm.AddDataBytes(new byte[4]);
                uint vaVicDenHi = asm.AddDataBytes(new byte[4]);

                asm.Align(16);
                uint vaVictoryHook = asm.Label("ui_victory_score_hook");
                EmitUiVictoryScoreHook(asm, vaVicDenLo, vaVicDenHi);

                patchJobs.Add(delegate
                {
                    if (VerifyAndWrite(GetSig("ui_victory_score"), MakeJmpPatch(0x00412331u, vaVictoryHook, 6), log))
                        applied.Add("fix_victory_score");
                });
            }

            // 4. fix_score_freeze (B2-16)
            if (cfg.FixScoreFreeze)
            {
                uint fnGetTickCount = ResolveProc("kernel32.dll", "GetTickCount");
                uint fnSleep = ResolveProc("kernel32.dll", "Sleep");
                uint fnPeekMessageA = ResolveProc("user32.dll", "PeekMessageA");
                uint fnTranslateMessage = ResolveProc("user32.dll", "TranslateMessage");
                uint fnDispatchMessageA = ResolveProc("user32.dll", "DispatchMessageA");
                uint fnPostQuitMessage = ResolveProc("user32.dll", "PostQuitMessage");

                asm.Align(4);
                uint vaScoreSkipAnim = asm.AddDataBytes(new byte[4]);
                uint vaScoreStartTick = asm.AddDataBytes(new byte[4]);

                asm.Align(16);
                uint vaBlitScoreSurf = asm.Label("ui_blit_mission_score");
                EmitUiBlitMissionScoreHelper(asm);

                asm.Align(16);
                uint vaDrawStarsHook = asm.Label("ui_score_draw_stars");
                EmitUiScoreDrawStarsHook(
                    asm, cfg.KeyboardSkipOnly,
                    fnGetTickCount, fnSleep, fnPeekMessageA, fnTranslateMessage, fnDispatchMessageA, fnPostQuitMessage,
                    vaScoreSkipAnim, vaScoreStartTick, vaBlitScoreSurf);

                asm.Align(16);
                uint vaRouterPaintStub = asm.Label("ui_score_router_paint");
                EmitUiScoreRouterPaintStub(asm, vaBlitScoreSurf);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_score_draw_stars"),   MakeJmpPatch(0x00408cf0u, vaDrawStarsHook, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_score_router_paint"), MakeUiJccPatch(0x84, 0x00408dc6u, vaRouterPaintStub), log)) ok++;
                    if (ok == 2) applied.Add("fix_score_freeze(2/2)");
                    else log("WARN: fix_score_freeze partial=" + ok + "/2");
                });
            }

            // 5. fix_ghost_drag (B2-9)
            if (cfg.FixGhostDrag)
            {
                asm.Align(16);
                uint vaGhostGuard = asm.Label("ui_ghost_lbtnup_guard");
                EmitUiGhostLbtnUpGuard(asm);

                asm.Align(16);
                uint vaGhostClear = asm.Label("ui_ghost_lbtnup_clear");
                EmitUiGhostLbtnUpClear(asm);

                asm.Align(16);
                uint vaOverlayRestore = asm.Label("ui_ghost_overlay_restore");
                EmitUiOverlayReturnRestoreHelper(asm);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_ghost_lbtnup_guard"), MakeJmpPatch(0x0040bc3fu, vaGhostGuard, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_ghost_lbtnup_clear"), MakeJmpPatch(0x0040c42bu, vaGhostClear, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_ghost_ret_campmap"),  MakeCallPatch(0x004073cau, vaOverlayRestore, 13), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_ghost_ret_help_clk"), MakeCallPatch(0x00408313u, vaOverlayRestore, 13), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_ghost_ret_help_esc"), MakeCallPatch(0x004086d6u, vaOverlayRestore, 13), log)) ok++;
                    if (ok == 5) applied.Add("fix_ghost_drag(5/5)");
                    else log("WARN: fix_ghost_drag partial=" + ok + "/5");
                });
            }

            // 6. fix_vk_groups (B2-10 + A6-1)
            if (cfg.FixVkGroups)
            {
                asm.Align(16);
                uint vaVkMain = asm.Label("ui_vk_groups_main");
                EmitUiVkGroupsMainHook(asm);

                asm.Align(16);
                uint vaVkNetChoose = asm.Label("ui_vk_netchoose_name");
                EmitUiVkNetChooseHook(asm);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_vk_groups_main"),    MakeJmpPatch(0x0040b6e1u, vaVkMain, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_vk_netchoose_name"), MakeJmpPatch(0x0040408eu, vaVkNetChoose, 8), log)) ok++;
                    if (ok == 2) applied.Add("fix_vk_groups(2/2)");
                    else log("WARN: fix_vk_groups partial=" + ok + "/2");
                });
            }

            // 7. fix_briefing_preview (B3: push 35; push 190 instead of push 100; push 200)
            if (cfg.FixBriefingPreview)
            {
                patchJobs.Add(delegate
                {
                    if (VerifyAndWrite(GetSig("ui_briefing_preview"), new byte[] { 0x6a, 0x23, 0x68, 0xbe, 0x00, 0x00, 0x00 }, log))
                        applied.Add("fix_briefing_preview");
                });
            }

            // 8. P-UI-01: Popup_Ctor / Popup_Dtor stack keeping g_ActivePopup (0x0045DFEC) accurate
            if (cfg.QuickSaveEnable || cfg.FixGhostDrag || cfg.FixSaveloadState || cfg.PeekMsgFix)
            {
                asm.Align(4);
                uint vaPopupDepth = asm.AddDataBytes(new byte[4]);
                uint vaPopupStack = asm.AddDataBytes(new byte[16 * 4]);

                asm.Align(16);
                uint vaPopCtor = asm.Label("ui_popup_ctor");
                asm.B(0x50, 0x52);                                 // push eax, edx
                asm.B(0x8b, 0x15); asm.U32(vaPopupDepth);          // edx = depth
                asm.B(0x83, 0xfa, 0x10); asm.Jae("upc_store");     // cap at 16 nested popups
                asm.B(0xa1); asm.U32(GActivePopup);                // eax = previous g_ActivePopup
                asm.B(0x89, 0x04, 0x95); asm.U32(vaPopupStack);    // stack[depth] = prev
                asm.B(0x42);                                       // depth++
                asm.B(0x89, 0x15); asm.U32(vaPopupDepth);
                asm.Label("upc_store");
                asm.B(0x89, 0x35); asm.U32(GActivePopup);          // g_ActivePopup = esi (this)
                asm.B(0x5a, 0x58);                                 // pop edx, eax
                asm.JmpAbs(0x0043f3c8u);

                asm.Align(16);
                uint vaPopDtor = asm.Label("ui_popup_dtor");
                // Entry: ecx = this (Popup*)
                asm.B(0x50, 0x52, 0x56);                           // push eax, edx, esi
                asm.B(0x8b, 0x15); asm.U32(vaPopupDepth);          // edx = depth
                asm.B(0x85, 0xd2); asm.Jne("upd_nonempty");
                asm.B(0xc7, 0x05); asm.U32(GActivePopup); asm.U32(0u);
                asm.Jmp("upd_done");

                asm.Label("upd_nonempty");
                asm.B(0x3b, 0x0d); asm.U32(GActivePopup);          // cmp ecx, g_ActivePopup
                asm.Jne("upd_not_top");
                asm.B(0x4a);                                       // edx = depth - 1
                asm.B(0x89, 0x15); asm.U32(vaPopupDepth);
                asm.B(0x8b, 0x04, 0x95); asm.U32(vaPopupStack);    // eax = stack[depth - 1]
                asm.B(0xa3); asm.U32(GActivePopup);                // restore parent (or 0)
                asm.Jmp("upd_done");

                asm.Label("upd_not_top");
                // Remove out-of-order entry from stack[0..depth-1] if present
                asm.B(0x8b, 0xf2);                                 // esi = idx = depth
                asm.Label("upd_scan");
                asm.B(0x85, 0xf6); asm.Je("upd_done");
                asm.B(0x4e);                                       // esi--
                asm.B(0x39, 0x0c, 0xb5); asm.U32(vaPopupStack);    // cmp stack[esi], ecx
                asm.Jne("upd_scan");
                asm.Label("upd_shift");
                asm.B(0x8d, 0x46, 0x01);                           // eax = esi + 1
                asm.B(0x3b, 0xc2); asm.Jae("upd_shrunk");
                asm.B(0x8b, 0x04, 0x85); asm.U32(vaPopupStack);
                asm.B(0x89, 0x04, 0xb5); asm.U32(vaPopupStack);
                asm.B(0x46);
                asm.Jmp("upd_shift");
                asm.Label("upd_shrunk");
                asm.B(0x4a);
                asm.B(0x89, 0x15); asm.U32(vaPopupDepth);

                asm.Label("upd_done");
                asm.B(0x5e, 0x5a, 0x58);                           // pop esi, edx, eax
                asm.B(0x56, 0x8b, 0xf1, 0x57, 0xb9); asm.U32(GEngine);
                asm.JmpAbs(0x0043f4d9u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_popup_ctor"), MakeJmpPatch(0x0043f3c2u, vaPopCtor, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_popup_dtor"), MakeJmpPatch(0x0043f4d0u, vaPopDtor, 9), log)) ok++;
                    if (ok == 2) applied.Add("fix_active_popup_stack(2/2)");
                    else log("WARN: fix_active_popup_stack partial=" + ok + "/2");
                });
            }

            // 9. UI-01, UI-02, UI-10, UI-15 (console safety & commands)
            if (cfg.FixConsoleCmd)
            {
                uint fnWvsprintfA = ResolveProc("user32.dll", "wvsprintfA");
                asm.Align(4);
                uint vaSafeFmtBuf = asm.AddDataBytes(new byte[1024]);

                // UI-01: clamp CHANGE GROUND filename to max 8 chars + NUL (total <= 13 B with .BMP, never touches MapMgr+0x18)
                asm.Align(16);
                uint vaCgCap = asm.Label("ui_change_ground_cap");
                asm.B(0x8b, 0xf7);                                 // esi = src (local_214)
                asm.B(0x8b, 0xfa);                                 // edi = dst (MapMgr+0x08)
                asm.B(0x83, 0xf9, 0x09); asm.Jbe("ucg_len_ok");    // <= 9 bytes (8 chars + NUL)
                asm.B(0xb9); asm.U32(8u);
                asm.B(0xfc, 0xf3, 0xa4);                           // copy 8 bytes
                asm.B(0xc6, 0x07, 0x00);                           // NUL terminate at +8
                asm.JmpAbs(0x0040ed86u);
                asm.Label("ucg_len_ok");
                asm.B(0x8b, 0xc1, 0xc1, 0xe9, 0x02, 0xf3, 0xa5, 0x8b, 0xc8, 0x83, 0xe1, 0x03, 0xf3, 0xa4);
                asm.JmpAbs(0x0040ed86u);

                // UI-02: __cdecl int safe_sprintf_80(char* dst, const char* fmt, ...)
                asm.Align(16);
                uint vaSafeSprintf80 = asm.Label("ui_safe_sprintf_80");
                asm.B(0x53, 0x56, 0x57);                           // +12
                asm.B(0x8b, 0x74, 0x24, 0x10);                     // esi = dst
                asm.B(0x8b, 0x4c, 0x24, 0x14);                     // ecx = fmt
                asm.B(0x8d, 0x54, 0x24, 0x18);                     // edx = va_list
                asm.B(0xc6, 0x05); asm.U32(vaSafeFmtBuf); asm.B(0x00);
                asm.B(0x52, 0x51, 0x68); asm.U32(vaSafeFmtBuf);
                asm.B(0xb8); asm.U32(fnWvsprintfA); asm.B(0xff, 0xd0); // __stdcall ret 12
                asm.B(0x8b, 0xfe);                                 // edi = dst
                asm.B(0xbe); asm.U32(vaSafeFmtBuf);                // esi = tmp buf
                asm.B(0xb9); asm.U32(80u);                         // max 80 chars + NUL
                asm.B(0x33, 0xdb);                                 // ebx = copied count
                asm.Label("uss80_cp");
                asm.B(0x8a, 0x06);
                asm.B(0x84, 0xc0); asm.Je("uss80_term");
                asm.B(0x88, 0x07);
                asm.B(0x46, 0x47, 0x43, 0x49);
                asm.Jne("uss80_cp");
                asm.Label("uss80_term");
                asm.B(0xc6, 0x07, 0x00);
                asm.B(0x8b, 0xc3);                                 // return copied count
                asm.B(0x5f, 0x5e, 0x5b, 0xc3);

                // UI-10: CHANGE HUMAN= full 32-bit [0..7] check & don't turn self into AI
                asm.Align(16);
                uint vaChangeHuman = asm.Label("ui_change_human");
                asm.B(0x85, 0xc0); asm.JccAbs(0x8c, 0x0040efd9u);  // jl err
                asm.B(0x83, 0xf8, 0x08); asm.JccAbs(0x8d, 0x0040efd9u); // jge err
                asm.B(0x8b, 0xc8);                                 // ecx = newHuman
                asm.B(0x69, 0xd1); asm.U32(0x2d8u);                // edx = newHuman * 0x2d8
                asm.B(0xc6, 0x84, 0x2a); asm.U32(0xbe5u); asm.B(0x01); // player[new].ctrl = 1 (Human)
                asm.B(0x3a, 0x4d, 0x29); asm.Je("uch_same");       // new == old -> keep Human!
                asm.B(0x0f, 0xb6, 0x55, 0x29);                     // edx = oldHuman
                asm.B(0x69, 0xd2); asm.U32(0x2d8u);
                asm.B(0xc6, 0x84, 0x2a); asm.U32(0xbe5u); asm.B(0x02); // player[old].ctrl = 2 (AI)
                asm.Label("uch_same");
                asm.B(0x88, 0x4d, 0x29);                           // curHuman = cl
                asm.B(0xc6, 0x45, 0x09, 0x01);                     // redraw
                asm.B(0x6a, 0x01, 0x68); asm.U32(0x00454e1cu);     // push 1; push "Change Human OK!"
                asm.JmpAbs(0x0040efd4u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_change_ground_cap"), MakeJmpPatch(0x0040ed74u, vaCgCap, 18), log)) ok++;
                    string[] fmtNames = new[]
                    {
                        "ui_con_fmt_01","ui_con_fmt_02","ui_con_fmt_03","ui_con_fmt_04","ui_con_fmt_05",
                        "ui_con_fmt_06","ui_con_fmt_07","ui_con_fmt_08","ui_con_fmt_09","ui_con_fmt_10",
                        "ui_con_fmt_11","ui_con_fmt_12","ui_con_fmt_13","ui_con_fmt_14"
                    };
                    for (int fi = 0; fi < fmtNames.Length; fi++)
                    {
                        PatchSig fs = GetSig(fmtNames[fi]);
                        if (VerifyAndWrite(fs, MakeCallPatch(fs.Va, vaSafeSprintf80, 5), log)) ok++;
                    }
                    if (VerifyAndWrite(GetSig("ui_change_human"), MakeJmpPatch(0x0040ef95u, vaChangeHuman, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_zysummer_len"), new byte[] { 0x6a, 0x18, 0x68, 0x84, 0x51, 0x45, 0x00 }, log)) ok++;
                    if (ok == 17) applied.Add("fix_console_safety(17/17)");
                    else log("WARN: fix_console_safety partial=" + ok + "/17");
                });
            }

            // 10. UI-16 & UI-17 (NetSetup mine cap 10, color < 8, zero uninit local_5a[4])
            if (cfg.FixMpSecurityInit)
            {
                asm.Align(16);
                uint vaNsOp1 = asm.Label("ui_netsetup_op1_col");
                asm.B(0x80, 0xe2, 0x07);                           // and dl, 7
                asm.B(0x88, 0x94, 0x08, 0xa4, 0x11, 0x00, 0x00);   // mov [eax+ecx+0x11a4], dl
                asm.JmpAbs(0x004048c9u);

                asm.Align(16);
                uint vaNsOp2 = asm.Label("ui_netsetup_op2_col");
                asm.B(0x8a, 0x5d, 0xf9);                           // mov bl, [ebp-7]
                asm.B(0x80, 0xe3, 0x07);                           // and bl, 7
                asm.B(0x88, 0x9c, 0x01, 0xa4, 0x11, 0x00, 0x00);   // mov [ecx+eax+0x11a4], bl
                asm.JmpAbs(0x00404843u);

                asm.Align(16);
                uint vaNsSend = asm.Label("ui_netsetup_op2_zero");
                asm.B(0x66, 0xc7, 0x44, 0x24, 0x2e, 0x00, 0x00);   // word [esp+0x2e] = 0 (local_5a[4])
                asm.B(0xbd, 0x88, 0x11, 0x00, 0x00);               // mov ebp, 0x1188
                asm.JmpAbs(0x00404a93u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ui_netsetup_plus"),     new byte[] { 0x3c, 0x0a, 0x73, 0x1b }, log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_netsetup_op1_col"),  MakeJmpPatch(0x004048c2u, vaNsOp1, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_netsetup_op2_col"),  MakeJmpPatch(0x00404839u, vaNsOp2, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_netsetup_op2_zero"), MakeJmpPatch(0x00404a8eu, vaNsSend, 5), log)) ok++;
                    if (ok == 4) applied.Add("fix_netsetup_ui(4/4)");
                    else log("WARN: fix_netsetup_ui partial=" + ok + "/4");
                });
            }

            // 11. UI-05, UI-07, UI-08, UI-11, UI-18, UI-19, UI-20, UI-22, UI-25, UI-26 (#1, #4, #6)
            if (cfg.FixSimMinor)
            {
                uint fnWvsprintfA = ResolveProc("user32.dll", "wvsprintfA");
                uint fnGetDesktopWnd = ResolveProc("user32.dll", "GetDesktopWindow");
                uint fnReleaseDC = ResolveProc("user32.dll", "ReleaseDC");

                asm.Align(4);
                uint vaErrFmtBuf = asm.AddDataBytes(new byte[1024]);
                uint vaDblValid = asm.AddDataBytes(new byte[4]);
                uint vaDblAnchorX = asm.AddDataBytes(new byte[4]);
                uint vaDblAnchorY = asm.AddDataBytes(new byte[4]);
                uint vaHelpLoopGuard = asm.AddDataBytes(new byte[4]);
                uint vaStrSaveFail = asm.AddAsciiZ("Save Failed!");

                // UI-05 & UI-19: ClickSelect pvVar2 (esi)
                asm.Align(16);
                uint vaCsP2 = asm.Label("ui_click_sel_p2");
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x29);                           // al = localPlayer
                asm.B(0x3a, 0x46, 0x12);                           // cmp [esi+0x12], al
                asm.Je("ucsp2_orig");
                asm.B(0x66, 0x83, 0xbe); asm.U32(0x13eu); asm.B(0x64); // hide == 100?
                asm.JccAbs(0x84, 0x0041db81u);
                asm.B(0x80, 0xfb, 0x01);                           // Shift multi-select enemy blocked!
                asm.JccAbs(0x84, 0x0041db81u);
                asm.Label("ucsp2_orig");
                asm.B(0x80, 0xfb, 0x01);
                asm.JccAbs(0x85, 0x0041db10u);
                asm.JmpAbs(0x0041daf4u);

                // UI-05 & UI-19: ClickSelect pvVar3 (edi)
                asm.Align(16);
                uint vaCsP3 = asm.Label("ui_click_sel_p3");
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x29);
                asm.B(0x3a, 0x47, 0x12);                           // cmp [edi+0x12], al
                asm.Je("ucsp3_orig");
                asm.B(0x66, 0x83, 0xbf); asm.U32(0x13eu); asm.B(0x64); // hide == 100?
                asm.JccAbs(0x84, 0x0041db81u);
                asm.B(0x80, 0xfb, 0x01);
                asm.JccAbs(0x84, 0x0041db81u);
                asm.Label("ucsp3_orig");
                asm.B(0x80, 0xfb, 0x01);
                asm.JccAbs(0x85, 0x0041db60u);
                asm.JmpAbs(0x0041db44u);

                // UI-19: ClickSelect pvVar3 voice only for localPlayer's own station
                asm.Align(16);
                uint vaCsP3Voice = asm.Label("ui_click_sel_p3_voice");
                // Both selection paths already pushed the sound index. The
                // first uses ESI, the second EDI. Each places its unit in ECX.
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x29);
                asm.B(0x3a, 0x41, 0x12);
                asm.Je("ucsp3_play");
                asm.B(0x83, 0xc4, 0x04); // match Station_PlayVoice's ret 4
                asm.JmpAbs(0x0041db81u);
                asm.Label("ucsp3_play");
                asm.CallAbs(UiFnStationPlayVoice);
                asm.JmpAbs(0x0041db81u);

                // UI-05: OrderMove owner check (both player and AI branches)
                asm.Align(16);
                uint vaOmOwn = asm.Label("ui_order_move_own");
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.B(0x8a, 0x41, 0x29);                           // al = localPlayer
                asm.B(0x8a, 0x4c, 0x24, 0x2c);                     // cl = param_1
                asm.B(0x38, 0x4e, 0x12);                           // cmp [esi+0x12], cl
                asm.JccAbs(0x85, 0x0041e338u);
                asm.B(0x3a, 0xc8);                                 // param_1 == localPlayer?
                asm.Jne("uom_ai");
                asm.B(0x80, 0xbe); asm.U32(0x8au); asm.B(0x00);
                asm.JccAbs(0x85, 0x0041e291u);
                asm.JmpAbs(0x0041e338u);
                asm.Label("uom_ai");
                asm.B(0x8a, 0x54, 0x24, 0x30);                     // dl = param_2 (groupId)
                asm.B(0x38, 0x96); asm.U32(0x8bu);
                asm.JccAbs(0x84, 0x0041e291u);
                asm.JmpAbs(0x0041e338u);

                uint vaCtrlPoint, vaCtrlCursor;
                EmitForceAttackInput(asm, out vaCtrlPoint, out vaCtrlCursor);

                // UI-05: OrderAttack owner check
                asm.Align(16);
                uint vaOaOwn = asm.Label("ui_order_atk_own");
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x29);
                asm.B(0x8a, 0x4c, 0x24, 0x1c);                     // cl = param_1
                asm.B(0x38, 0x4e, 0x12);                           // cmp [esi+0x12], cl
                asm.JccAbs(0x85, 0x0041e3d5u);
                asm.B(0x3a, 0xc8);
                asm.Jne("uoa_ai");
                asm.B(0x80, 0xbe); asm.U32(0x8au); asm.B(0x00);
                asm.JccAbs(0x84, 0x0041e3d5u);
                asm.Jmp("ctrl_local_order");
                asm.Label("uoa_ai");
                asm.B(0x8a, 0x4c, 0x24, 0x20);                     // cl = param_2
                asm.B(0x38, 0x8e); asm.U32(0x8bu);
                asm.JccAbs(0x84, 0x0041e3b2u);
                asm.JmpAbs(0x0041e3d5u);

                // UI-05: OrderSpecial owner check (preserves ecx = station*)
                asm.Align(16);
                uint vaOsOwn = asm.Label("ui_order_spc_own");
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x40, 0x29);
                asm.B(0x8a, 0x54, 0x24, 0x18);                     // dl = param_1
                asm.B(0x38, 0x51, 0x12);                           // cmp [ecx+0x12], dl
                asm.JccAbs(0x85, 0x0041e455u);
                asm.B(0x3a, 0xd0);
                asm.Jne("uos_ai");
                asm.B(0x80, 0xb9); asm.U32(0x8au); asm.B(0x00);
                asm.JccAbs(0x85, 0x0041e44du);
                asm.JmpAbs(0x0041e455u);
                asm.Label("uos_ai");
                asm.B(0x8a, 0x54, 0x24, 0x1c);                     // dl = param_2
                asm.B(0x38, 0x91); asm.U32(0x8bu);
                asm.JccAbs(0x84, 0x0041e44du);
                asm.JmpAbs(0x0041e455u);

                // UI-07: Mem_Malloc full table -> GlobalFree(edi) before return 0
                asm.Align(16);
                uint vaMmFull = asm.Label("ui_mem_malloc_full");
                asm.B(0x57, 0xff, 0x15); asm.U32(UiIatGlobalFree);
                asm.B(0x33, 0xc0, 0x5f, 0x5e, 0x5d, 0x5b, 0xc2, 0x08, 0x00);

                // UI-08: Mem_Free call GlobalFree(edi) only after slot found
                asm.Align(16);
                uint vaMfFound = asm.Label("ui_mem_free_found");
                asm.B(0x51, 0x57, 0xff, 0x15); asm.U32(UiIatGlobalFree);
                asm.B(0x59);
                asm.B(0x81, 0xe1, 0xff, 0xff, 0x00, 0x00, 0x5f);
                asm.JmpAbs(0x004410dcu);

                // UI-11: __cdecl int safe_vsprintf_255(char* dst, const char* fmt, va_list ap)
                asm.Align(16);
                uint vaSafeVsprintf = asm.Label("ui_safe_vsprintf_255");
                asm.B(0x53, 0x56, 0x57);                           // +12
                asm.B(0x8b, 0x7c, 0x24, 0x10);                     // dst
                asm.B(0x8b, 0x4c, 0x24, 0x14);                     // fmt
                asm.B(0x8b, 0x54, 0x24, 0x18);                     // ap
                asm.B(0xc6, 0x05); asm.U32(vaErrFmtBuf); asm.B(0x00);
                asm.B(0x52, 0x51, 0x68); asm.U32(vaErrFmtBuf);
                asm.B(0xb8); asm.U32(fnWvsprintfA); asm.B(0xff, 0xd0);
                asm.B(0xbe); asm.U32(vaErrFmtBuf);
                asm.B(0xb9); asm.U32(255u);
                asm.B(0x33, 0xdb);
                asm.Label("usv_cp");
                asm.B(0x8a, 0x06);
                asm.B(0x84, 0xc0); asm.Je("usv_term");
                asm.B(0x88, 0x07);
                asm.B(0x46, 0x47, 0x43, 0x49);
                asm.Jne("usv_cp");
                asm.Label("usv_term");
                asm.B(0xc6, 0x07, 0x00);
                asm.B(0x8b, 0xc3);
                asm.B(0x5f, 0x5e, 0x5b, 0xc3);

                // UI-18: Goption zero +0x6dc/+0x6e8/+0x6ec on WM_INITDIALOG (0x110)
                asm.Align(16);
                uint vaGoptZero = asm.Label("ui_goption_zero");
                asm.B(0x8b, 0x44, 0x24, 0x38);
                asm.B(0x3d); asm.U32(0x110u);
                asm.Jne("ugz_done");
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.B(0x85, 0xc9); asm.Je("ugz_done");
                asm.B(0xc7, 0x81); asm.U32(0x6dcu); asm.U32(0u);
                asm.B(0xc7, 0x81); asm.U32(0x6e8u); asm.U32(0u);
                asm.B(0xc7, 0x81); asm.U32(0x6ecu); asm.U32(0u);
                asm.Label("ugz_done");
                asm.B(0x3d); asm.U32(0x100u);
                asm.JmpAbs(0x00410b77u);

                // UI-20: Draw and commit exactly the same world-space rectangle.
                asm.Align(16);
                uint vaBoxThresh = asm.Label("ui_box_select_thresh");
                EmitBoxDragBranch(asm, true, 0x0040bc7bu, 0x0040bcb5u);
                asm.Align(16);
                uint vaBoxDraw = asm.Label("ui_box_draw_thresh");
                EmitBoxDragBranch(asm, true, 0x0040d22bu, 0x0040d31fu);

                // UI-20: WM_MOUSEMOVE anchor jitter guard (ignore < 5px shake during 500ms double-click window)
                asm.Align(16);
                uint vaDblJitter = asm.Label("ui_dblclick_jitter");
                asm.B(0x52);                                       // save edx
                asm.B(0x8b, 0x44, 0x24, 0x30);                     // eax = lParam ([esp+0x2c+4])
                asm.B(0x66, 0x81, 0x3d); asm.U32(UiGDblClickTimer); asm.B(0xf4, 0x01); // < 500ms?
                asm.Jae("udj_break");
                asm.B(0x83, 0x3d); asm.U32(vaDblValid); asm.B(0x00);
                asm.Jne("udj_cmp");
                asm.B(0x8b, 0x15); asm.U32(UiGMouseX); asm.B(0x89, 0x15); asm.U32(vaDblAnchorX);
                asm.B(0x8b, 0x15); asm.U32(UiGMouseY); asm.B(0x89, 0x15); asm.U32(vaDblAnchorY);
                asm.B(0xc7, 0x05); asm.U32(vaDblValid); asm.U32(1u);
                asm.Label("udj_cmp");
                asm.B(0x0f, 0xbf, 0xd0);                           // edx = (short)lParam (newX)
                asm.B(0x2b, 0x15); asm.U32(vaDblAnchorX);
                asm.Jns("udj_xp"); asm.B(0xf7, 0xda); asm.Label("udj_xp");
                asm.B(0x83, 0xfa, 0x05); asm.Jge("udj_break");
                asm.B(0x8b, 0xd0, 0xc1, 0xfa, 0x10);               // edx = (short)(lParam >> 16) (newY)
                asm.B(0x2b, 0x15); asm.U32(vaDblAnchorY);
                asm.Jns("udj_yp"); asm.B(0xf7, 0xda); asm.Label("udj_yp");
                asm.B(0x83, 0xfa, 0x05); asm.Jl("udj_done");
                asm.Label("udj_break");
                asm.B(0x66, 0xc7, 0x05); asm.U32(UiGDblClickTimer); asm.B(0xd0, 0x07); // = 2000
                asm.B(0xc7, 0x05); asm.U32(vaDblValid); asm.U32(0u);
                asm.Label("udj_done");
                asm.B(0x5a);
                asm.JmpAbs(0x00441635u);

                // UI-26 #4: Outside release cancels drag flag without synthesizing bogus WM_LBUTTONUP(0, 0)
                asm.Align(16);
                uint vaOutUp = asm.Label("ui_outside_lbtnup");
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.B(0x85, 0xc9); asm.Je("uou_clr");
                asm.B(0xc6, 0x81); asm.U32(0x530u); asm.B(0x00);
                asm.Label("uou_clr");
                asm.B(0x83, 0x25); asm.U32(UiGWndPrevMouseBtn); asm.B(0xfe);
                asm.JmpAbs(0x00441668u);

                // UI-22: Gsave checks SaveFile_Save() return value and notifies player on failure
                asm.Align(16);
                uint vaGsaveChk = asm.Label("ui_gsave_check");
                asm.CallAbs(SaveFileSave);                         // __thiscall ret 8
                asm.B(0x84, 0xc0); asm.JccAbs(0x85, 0x0041128au);  // success -> close popup
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.B(0x85, 0xc9); asm.JccAbs(0x84, 0x0041128au);
                asm.B(0x6a, 0x01, 0x68); asm.U32(vaStrSaveFail);
                asm.CallAbs(MainGameSetStatusText);                // __thiscall ret 8
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.B(0xc6, 0x41, 0x09, 0x01);                     // force HUD redraw
                asm.JmpAbs(0x0041128au);

                // UI-25: WinMain ReleaseDC(GetDesktopWindow(), hdc)
                asm.Align(16);
                uint vaWmRelDc = asm.Label("ui_winmain_reldc");
                asm.B(0x66, 0xa3); asm.U32(0x0045b0ceu);           // g_DesktopH = ax
                asm.B(0xb8); asm.U32(fnGetDesktopWnd); asm.B(0xff, 0xd0);
                asm.B(0x57, 0x50);                                 // push hdc (edi); push hwnd
                asm.B(0xb8); asm.U32(fnReleaseDC); asm.B(0xff, 0xd0);
                asm.B(0x6a, 0x67, 0x56);
                asm.JmpAbs(0x004419bbu);

                // UI-26 #1a: Engine_Shutdown null-guard g_MciMusic
                asm.Align(16);
                uint vaShutMci = asm.Label("ui_shutdown_mci_null");
                asm.B(0x8b, 0x8d); asm.U32(0x15cu);
                asm.B(0x85, 0xc9); asm.Je("usm_skip");
                asm.CallAbs(UiFnMciMusicStop);
                asm.Label("usm_skip");
                asm.JmpAbs(0x004405f1u);

                // UI-26 #1b: WndProc MM_MCINOTIFY null-guard g_MciMusic + signal dual-track advance on MCI_NOTIFY_SUCCESSFUL (1)
                asm.Align(16);
                uint vaMciNot = asm.Label("ui_mcinotify_null");
                asm.B(0x8b, 0x0d); asm.U32(GMciMusic);
                asm.B(0x85, 0xc9); asm.JccAbs(0x84, 0x00441762u);
                asm.B(0x8b, 0x44, 0x24, 0x2c);                       // mov eax, [esp+0x2c] (lParam = wDeviceID)
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);                 // and eax, 0xffff
                asm.B(0x3b, 0x41, 0x28);                             // cmp eax, [ecx+0x28]
                asm.JccAbs(0x85, 0x00441762u);
                asm.B(0x83, 0x7c, 0x24, 0x28, 0x01);                 // cmp dword [esp+0x28], 1 (MCI_NOTIFY_SUCCESSFUL)
                asm.JccAbs(0x85, 0x00441762u);
                if (cfg.FixBgm && BgmVaNotifyAdv != 0u)
                {
                    asm.B(0xc7, 0x05); asm.U32(BgmVaNotifyAdv); asm.U32(1u);
                    asm.CallAbs(0x0043f340u);                        // MciMusic_Play (advances Track 2 <-> Track 3)
                    asm.B(0xc7, 0x05); asm.U32(BgmVaNotifyAdv); asm.U32(0u);
                }
                else
                {
                    asm.CallAbs(0x0043f340u);
                }
                asm.JmpAbs(0x00441762u);

                // UI-26 #1c: UI_InfoPopup_WndProc null-guard g_ActivePopup before [eax+8]
                asm.Align(16);
                uint vaInfoPop = asm.Label("ui_infopopup_null");
                asm.B(0xa1); asm.U32(GActivePopup);
                asm.B(0x85, 0xc0); asm.Je("uip_ret0");
                asm.B(0x56, 0x8b, 0x48, 0x08);
                asm.JmpAbs(0x00401599u);
                asm.Label("uip_ret0");
                asm.B(0x33, 0xc0, 0xc2, 0x14, 0x00);

                // UI-26 #6: Help_WndProc loop iteration cap (only when help_new_units_first=0)
                uint vaHReset = 0, vaHUp = 0, vaHDn = 0, vaHHome = 0, vaHEnd = 0;
                if (!cfg.HelpNewUnitsFirst)
                {
                    asm.Align(16);
                    vaHReset = asm.Label("ui_help_nav_reset");
                    asm.B(0xc7, 0x05); asm.U32(vaHelpLoopGuard); asm.U32(0u);
                    asm.B(0x8b, 0x84, 0x24); asm.U32(0x134u);
                    asm.B(0x8b, 0x8e); asm.U32(0x124u);
                    asm.JmpAbs(0x00408398u);

                    asm.Align(16);
                    vaHUp = asm.Label("ui_help_loop_up");
                    asm.B(0xff, 0x05); asm.U32(vaHelpLoopGuard);
                    asm.B(0x81, 0x3d); asm.U32(vaHelpLoopGuard); asm.U32(256u);
                    asm.Jbe("uhup_ok");
                    asm.B(0xc7, 0x05); asm.U32(vaHelpLoopGuard); asm.U32(0u);
                    asm.JmpAbs(0x0040843cu);
                    asm.Label("uhup_ok");
                    asm.B(0x8b, 0x46, 0x0c, 0x48, 0x89, 0x46, 0x0c);
                    asm.JmpAbs(0x00408420u);

                    asm.Align(16);
                    vaHDn = asm.Label("ui_help_loop_dn");
                    asm.B(0xff, 0x05); asm.U32(vaHelpLoopGuard);
                    asm.B(0x81, 0x3d); asm.U32(vaHelpLoopGuard); asm.U32(256u);
                    asm.Jbe("uhdn_ok");
                    asm.B(0xc7, 0x05); asm.U32(vaHelpLoopGuard); asm.U32(0u);
                    asm.JmpAbs(0x00408505u);
                    asm.Label("uhdn_ok");
                    asm.B(0x8b, 0x4e, 0x0c, 0x41, 0x8b, 0xc1, 0x89, 0x4e, 0x0c);
                    asm.JmpAbs(0x004084e7u);

                    asm.Align(16);
                    vaHHome = asm.Label("ui_help_loop_home");
                    asm.B(0xff, 0x05); asm.U32(vaHelpLoopGuard);
                    asm.B(0x81, 0x3d); asm.U32(vaHelpLoopGuard); asm.U32(256u);
                    asm.Jbe("uhhm_ok");
                    asm.B(0xc7, 0x05); asm.U32(vaHelpLoopGuard); asm.U32(0u);
                    asm.JmpAbs(0x004085c9u);
                    asm.Label("uhhm_ok");
                    asm.B(0x8b, 0x4e, 0x0c, 0x41, 0x8b, 0xc1, 0x89, 0x4e, 0x0c);
                    asm.JmpAbs(0x004085a3u);

                    asm.Align(16);
                    vaHEnd = asm.Label("ui_help_loop_end");
                    asm.B(0xff, 0x05); asm.U32(vaHelpLoopGuard);
                    asm.B(0x81, 0x3d); asm.U32(vaHelpLoopGuard); asm.U32(256u);
                    asm.Jbe("uhen_ok");
                    asm.B(0xc7, 0x05); asm.U32(vaHelpLoopGuard); asm.U32(0u);
                    asm.JmpAbs(0x00408681u);
                    asm.Label("uhen_ok");
                    asm.B(0x8b, 0x46, 0x0c, 0x48, 0x89, 0x46, 0x0c);
                    asm.JmpAbs(0x00408665u);
                }

                patchJobs.Add(delegate
                {
                    int ok = 0, expect = cfg.HelpNewUnitsFirst ? 23 : 28;
                    if (VerifyAndWrite(GetSig("ui_click_sel_p2"),       MakeJmpPatch(0x0041daefu, vaCsP2, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_click_sel_p3"),       MakeJmpPatch(0x0041db3fu, vaCsP3, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_click_sel_p3_voice"), MakeJmpWindow(GetSig("ui_click_sel_p3_voice"), vaCsP3Voice, 4, 0), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_order_move_own"),     MakeJmpPatch(0x0041e25cu, vaOmOwn, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_order_atk_own"),      MakeJmpPatch(0x0041e386u, vaOaOwn, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_ctrl_point"),         MakeJmpPatch(0x0040cc35u, vaCtrlPoint, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_ctrl_cursor"),        MakeJmpPatch(0x00410572u, vaCtrlCursor, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_order_spc_own"),      MakeJmpPatch(0x0041e422u, vaOsOwn, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_mem_malloc_full"),    MakeJmpPatch(0x0044102du, vaMmFull, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_mem_free_nop"),       new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_mem_free_found"),     MakeJmpPatch(0x004410d5u, vaMfFound, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_err_vsprintf_1"),     MakeCallPatch(0x004412f9u, vaSafeVsprintf, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_err_vsprintf_2"),     MakeCallPatch(0x004413a8u, vaSafeVsprintf, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_goption_zero"),       MakeJmpPatch(0x00410b6eu, vaGoptZero, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_box_select_thresh"),  MakeJmpPatch(0x0040bc49u, vaBoxThresh, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_box_draw_thresh"),    MakeJmpPatch(0x0040d1f3u, vaBoxDraw, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_dblclick_jitter"),    MakeJmpPatch(0x00441628u, vaDblJitter, 13), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_outside_lbtnup"),     MakeJmpPatch(0x0044165cu, vaOutUp, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_gsave_check"),        MakeJmpPatch(0x00411273u, vaGsaveChk, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_winmain_reldc"),      MakeJmpPatch(0x004419b2u, vaWmRelDc, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_shutdown_mci_null"),  MakeJmpPatch(0x004405e6u, vaShutMci, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_mcinotify_null"),     MakeJmpPatch(0x004416a8u, vaMciNot, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("ui_infopopup_null"),     MakeJmpPatch(0x00401590u, vaInfoPop, 9), log)) ok++;
                    if (!cfg.HelpNewUnitsFirst)
                    {
                        if (VerifyAndWrite(GetSig("help_wndproc_nav"),  MakeJmpPatch(0x0040838bu, vaHReset, 13), log)) ok++;
                        if (VerifyAndWrite(GetSig("ui_help_loop_up"),   MakeJmpPatch(0x00408419u, vaHUp, 7), log)) ok++;
                        if (VerifyAndWrite(GetSig("ui_help_loop_dn"),   MakeJmpPatch(0x004084deu, vaHDn, 9), log)) ok++;
                        if (VerifyAndWrite(GetSig("ui_help_loop_home"), MakeJmpPatch(0x0040859au, vaHHome, 9), log)) ok++;
                        if (VerifyAndWrite(GetSig("ui_help_loop_end"),  MakeJmpPatch(0x0040865eu, vaHEnd, 7), log)) ok++;
                    }
                    if (ok == expect) applied.Add("fix_ui_hardening(" + ok + "/" + expect + ")");
                    else log("WARN: fix_ui_hardening partial=" + ok + "/" + expect);
                });
            }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void BattleHoverFn(IntPtr game, IntPtr window, uint msg, int keys, int point);
        private static readonly BattleHoverFn s_battleHover = DdrawProxy.UpdateBattleHover;

        // ESI = selected station. Both the preview and the local order must
        // skip unarmed members of a mixed selection. Clobbers EAX and EDX.
        private static void EmitArmedStationTest(Asm32 asm)
        {
            asm.B(0x0f, 0xb6, 0x46, 0x10, 0x69, 0xc0); asm.U32(0xe8u);
            asm.B(0x8b, 0x15); asm.U32(GStationMgr);
            asm.B(0x03, 0x42, 0x04, 0xf6, 0x40, 0x04, 0x10);
        }

        private static void EmitForceAttackInput(Asm32 asm, out uint point, out uint cursor)
        {
            // DispatchEvent already pushed HWND, msg, wParam and lParam. Pass
            // MainGame as the fifth stack slot. The stdcall bridge pops all five.
            asm.Align(16);
            point = asm.Label("ui_ctrl_point");
            asm.B(0x56);                                    // push esi (MainGame)
            asm.CallAbs(unchecked((uint)Marshal.GetFunctionPointerForDelegate(s_battleHover).ToInt32()));
            asm.JmpAbs(0x0040cc3au);

            // After the native map pick and hidden-unit check, but BEFORE the
            // stock aggregate evaluates a weapon and changes shooter+0x144.
            // The original UI, minimap and placement paths retain their rules.
            asm.Align(16);
            cursor = asm.Label("ui_ctrl_cursor");
            asm.B(0xf6, 0x44, 0x24, 0x40, 0x08);            // hover copy of MK_CONTROL
            asm.Je("ctrl_cursor_stock");
            asm.B(0x66, 0x83, 0xbd); asm.U32(0x67cu); asm.B(0x00);
            asm.Jne("ctrl_cursor_stock");
            asm.B(0x33, 0xdb, 0x89, 0x5c, 0x24, 0x24);      // slot = 0, has armed selection = 0
            asm.Label("ctrl_scan");
            asm.B(0x8b, 0x74, 0x9f, 0x08, 0x85, 0xf6);      // edi = StationMgr
            asm.Je("ctrl_next");
            asm.B(0x80, 0xbe); asm.U32(0x8au); asm.B(0x00);
            asm.Je("ctrl_next");
            asm.B(0x8a, 0x46, 0x12, 0x3a, 0x45, 0x29);
            asm.Jne("ctrl_next");
            EmitArmedStationTest(asm);
            asm.Je("ctrl_next");
            asm.B(0xc6, 0x44, 0x24, 0x24, 0x01);
            asm.B(0x8b, 0x44, 0x24, 0x20);                 // picked station, or null for ground
            asm.Call("ctrl_weapon");
            asm.B(0x85, 0xc0);
            asm.JccAbs(0x85, 0x00410973u);                  // attack
            asm.Label("ctrl_next");
            asm.B(0x43, 0x81, 0xfb); asm.U32(4000u);
            asm.Jb("ctrl_scan");
            asm.B(0x80, 0x7c, 0x24, 0x24, 0x00);
            asm.JccAbs(0x85, 0x00410923u);                  // armed but incompatible
            asm.Label("ctrl_cursor_stock");
            asm.B(0x33, 0xdb, 0xc7, 0x44, 0x24, 0x28); asm.U32(8u);
            asm.JmpAbs(0x0041057cu);

            // ESI = shooter, EAX = target (null only for empty ground).
            // Return a weapon ID without leaving a preview weapon selected.
            asm.Align(16);
            asm.Label("ctrl_weapon");
            asm.B(0x85, 0xc0);
            asm.Je("ground_weapon");
            asm.B(0x3b, 0xc6);
            asm.Je("ctrl_none");
            asm.B(0xff, 0xb6); asm.U32(0x144u);
            asm.B(0x50, 0x56, 0x8b, 0x0d); asm.U32(GMap);
            asm.CallAbs(0x00419a50u);                        // Station_EvaluateWeaponTarget
            asm.B(0x8b, 0x96); asm.U32(0x144u);
            asm.B(0x8f, 0x86); asm.U32(0x144u);
            asm.B(0x84, 0xc0);
            asm.Je("ctrl_none");
            asm.B(0x8b, 0xc2, 0xc3);
            asm.Label("ctrl_none");
            asm.B(0x33, 0xc0, 0xc3);

            // StationMgr_OrderAttack: EBP/EDI = X/Y. Normal orders pass -1.
            // A lost or incompatible target never becomes a ground order.
            asm.Align(16);
            asm.Label("ctrl_local_order");
            asm.B(0x83, 0xfd, 0xff);
            asm.JccAbs(0x84, 0x0041e3b2u);
            EmitArmedStationTest(asm);
            asm.JccAbs(0x84, 0x0041e3d5u);
            asm.B(0x8b, 0x44, 0x24, 0x24, 0x85, 0xc0);
            asm.Je("ctrl_order_test");
            asm.B(0x50, 0x8b, 0x0d); asm.U32(GStationMgr);
            asm.CallAbs(FnStationGetById);
            asm.B(0x85, 0xc0);
            asm.JccAbs(0x84, 0x0041e3d5u);
            asm.Label("ctrl_order_test");
            asm.Call("ctrl_weapon");
            asm.B(0x85, 0xc0);
            asm.JccAbs(0x84, 0x0041e3d5u);
            asm.B(0x89, 0x86); asm.U32(0x144u);
            asm.JmpAbs(0x0041e3b2u);                        // original ID + XY, voice
        }

        // ESI = MainGame. The original push ecx at 0x40bc9c passes y1 to BoxSelect.
        // Load it before either axis can accept the drag, including right-to-left drags.
        // The minimap can be enabled independently of UI-20, so mirror the stock rule there.
        private static void EmitBoxDragBranch(Asm32 asm, bool allowNarrow, uint drag, uint click)
        {
            byte threshold = (byte)(allowNarrow ? 16 : 40);
            asm.B(0x8b, 0x8e); asm.U32(0x538u);                  // ecx = y1
            asm.B(0x8b, 0x86); asm.U32(0x534u);
            asm.B(0x2b, 0x86); asm.U32(0x53cu);                 // eax = x1 - x2
            asm.B(0x99, 0x33, 0xc2, 0x2b, 0xc2);               // cdq; xor eax,edx; sub eax,edx
            asm.B(0x83, 0xf8, threshold);
            if (allowNarrow) asm.JccAbs(0x83, drag);            // either axis >= 16
            else asm.JccAbs(0x82, click);                       // stock requires both >= 40
            asm.B(0x8b, 0xc1);
            asm.B(0x2b, 0x86); asm.U32(0x540u);                 // eax = y1 - y2
            asm.B(0x99, 0x33, 0xc2, 0x2b, 0xc2);
            asm.B(0x83, 0xf8, threshold);
            asm.JccAbs(0x83, drag);
            asm.JmpAbs(click);
        }

        // Shared 6-site call helper replacing `lea edx, [ebx+ecx-1]; xor ebx, ebx`.
        // Entry: ebx = viewH, ecx = panelY, eax = panelX (must preserve eax, ecx, esi, edi, ebp).
        // Exit : edx = min(panelY + viewH - 1, panelY + 1014), ebx = 0.
        private static void EmitUiPanelY2ClampHelper(Asm32 asm)
        {
            string pfx = "upy" + asm.Length + "_";
            asm.B(0x8d, 0x54, 0x0b, 0xff);                   // lea edx, [ebx+ecx-1]
            asm.B(0x8d, 0x99); asm.U32(1014u);               // lea ebx, [ecx+1014] (195 + 20*41 - 1)
            asm.B(0x3b, 0xd3);                               // cmp edx, ebx
            asm.Jle(pfx + "ok");
            asm.B(0x8b, 0xd3);                               // mov edx, ebx
            asm.Label(pfx + "ok");
            asm.B(0x33, 0xdb);                               // xor ebx, ebx
            asm.B(0xc3);                                     // ret
        }

        // Replaces 0x0040c297 (10 B) in MainGame_InputHandler WM_LBUTTONUP GOQBOX drop branch.
        // Entry: esi = MainGame*, edi = mouseX, ebp = mouseY. Preserves ebx, esi, edi, ebp.
        private static void EmitUiGoqboxDropHook(Asm32 asm)
        {
            string pfx = "ugq" + asm.Length + "_";
            asm.B(0x80, 0xbe); asm.U32(0x0accu); asm.B(0x00); // cmp byte [esi+0xacc], 0
            asm.Je(pfx + "abort");
            asm.B(0x8b, 0x86); asm.U32(0x0544u);              // mov eax, [esi+0x544] (panelSurf)
            asm.B(0x85, 0xc0); asm.Je(pfx + "abort");
            asm.B(0x8b, 0x48, 0x0c);                          // mov ecx, [eax+0x0c] (panelX)
            asm.B(0x8b, 0x50, 0x10);                          // mov edx, [eax+0x10] (panelY)

            // Require 0 <= (mouseX - panelX) < iconW (60, from CONTOPB [esi+0x728]+0x0c)
            asm.B(0x8b, 0xc7);                                // mov eax, edi
            asm.B(0x2b, 0xc1);                                // sub eax, ecx
            asm.B(0x8b, 0x8e); asm.U32(0x0728u);              // mov ecx, [esi+0x728]
            asm.B(0x85, 0xc9); asm.Je(pfx + "abort");
            asm.B(0x0f, 0xb7, 0x49, 0x0c);                    // movzx ecx, word [ecx+0x0c] (60)
            asm.B(0x3b, 0xc1);                                // cmp eax, ecx (unsigned)
            asm.Jae(pfx + "abort");

            // Require mouseY >= panelY + [esi+0x724] (195)
            asm.B(0x0f, 0xb7, 0x86); asm.U32(0x0724u);        // movzx eax, word [esi+0x724]
            asm.B(0x03, 0xc2);                                // add eax, edx
            asm.B(0x3b, 0xe8);                                // cmp ebp, eax
            asm.Jl(pfx + "abort");

            // Require mouseY <= min(panelY + viewH - 1, panelY + 1014)
            asm.B(0x8b, 0x46, 0x2c);                          // mov eax, [esi+0x2c] (viewSurf)
            asm.B(0x85, 0xc0); asm.Je(pfx + "abort");
            asm.B(0x0f, 0xb7, 0x40, 0x0a);                    // movzx eax, word [eax+0x0a] (viewH)
            asm.B(0x8d, 0x44, 0x10, 0xff);                    // lea eax, [eax+edx-1]
            asm.B(0x8d, 0x8a); asm.U32(1014u);                // lea ecx, [edx+1014]
            asm.B(0x3b, 0xc1);                                // cmp eax, ecx
            asm.Jle(pfx + "y2_ok");
            asm.B(0x8b, 0xc1);                                // mov eax, ecx
            asm.Label(pfx + "y2_ok");
            asm.B(0x3b, 0xe8);                                // cmp ebp, eax
            asm.Jg(pfx + "abort");

            // Valid command-bar drop: MainGame_HitTestCommandSlot(esi, edi, ebp)
            asm.B(0x55, 0x57);                                // push ebp; push edi
            asm.B(0x8b, 0xce);                                // mov ecx, esi
            asm.CallAbs(UiFnHitTestCommandSlot);
            asm.JmpAbs(0x0040c2a1u);

            asm.Label(pfx + "abort");
            asm.JmpAbs(0x0040c42bu);
        }

        // Replaces 0x0040e090 (5 B: mov ebx, 2) in MainGame_ExecConsoleCmd.
        // Entry: edi = this + 0x76d (uppercased command string).
        // Must leave ebx = 2 and edi intact when branching to 0x0040e118!
        private static void EmitUiConsoleIamHook(Asm32 asm)
        {
            string pfx = "uia" + asm.Length + "_";
            asm.B(0xbb); asm.U32(2u);                         // mov ebx, 2 (required by downstream strcmp loops!)
            asm.B(0x81, 0x3f); asm.U32(0x4d412049u);          // cmp dword [edi], "I AM"
            asm.Jne(pfx + "next_cmd");
            asm.B(0x80, 0x7f, 0x04, 0x20);                    // cmp byte [edi+4], ' '
            asm.Jne(pfx + "next_cmd");

            asm.B(0x8d, 0x77, 0x05);                          // lea esi, [edi+5]
            asm.B(0x80, 0x3e, 0x00);                          // cmp byte [esi], 0
            asm.Je(pfx + "done");                             // ignore empty "I AM " so player name isn't blanked

            asm.B(0xbf); asm.U32(UiGPlayerNameBuf);           // mov edi, g_PlayerNameBuf (8 chars + NUL max)
            asm.B(0xb9); asm.U32(8u);                         // mov ecx, 8
            asm.Label(pfx + "copy");
            asm.B(0x8a, 0x06);                                // mov al, [esi]
            asm.B(0x84, 0xc0);                                // test al, al
            asm.Je(pfx + "term");
            asm.B(0x88, 0x07);                                // mov [edi], al
            asm.B(0x46, 0x47, 0x49);                          // inc esi; inc edi; dec ecx
            asm.Jne(pfx + "copy");

            asm.Label(pfx + "term");
            asm.B(0xc6, 0x07, 0x00);                          // mov byte [edi], 0

            asm.Label(pfx + "done");
            asm.JmpAbs(0x0040fc2eu);

            asm.Label(pfx + "next_cmd");
            asm.JmpAbs(0x0040e118u);
        }

        // Replaces 0x00412331..0x0041238f in MainGame_Gvictory_WndProc with overflow-proof 64-bit integer math.
        // Entry: bp = enemyUnitsLost, bx = enemyBldgsLost, word [esp+0x40] = myUnitsLost,
        //        word [esp+0x10] = myBldgsLost, dword [esp+0x18] = elapsedSec, dword [esp+0x38] = spentSM.
        // Exit (0x00412390): esi = clamped score [0..100], edi = [esp+0x10], ebx/ebp/esp unchanged.
        private static void EmitUiVictoryScoreHook(Asm32 asm, uint vaDenLo, uint vaDenHi)
        {
            string pfx = "uvs" + asm.Length + "_";

            // 1. Signed 64-bit numerator:
            //    num = ((int)(bp) - (int)(word [esp+0x40])) * 10000000LL - (word [esp+0x10]) + (bx)
            asm.B(0x0f, 0xb7, 0xc5);                          // movzx eax, bp (enemyUnitsLost)
            asm.B(0x0f, 0xb7, 0x4c, 0x24, 0x40);              // movzx ecx, word [esp+0x40] (myUnitsLost)
            asm.B(0x2b, 0xc1);                                // sub eax, ecx
            asm.B(0xb9); asm.U32(10000000u);                  // mov ecx, 10000000
            asm.B(0xf7, 0xe9);                                // imul ecx -> edx:eax = diffUnits * 10,000,000

            asm.B(0x0f, 0xb7, 0x4c, 0x24, 0x10);              // movzx ecx, word [esp+0x10] (myBldgsLost)
            asm.B(0x2b, 0xc1);                                // sub eax, ecx
            asm.B(0x83, 0xda, 0x00);                          // sbb edx, 0

            asm.B(0x0f, 0xb7, 0xcb);                          // movzx ecx, bx (enemyBldgsLost)
            asm.B(0x03, 0xc1);                                // add eax, ecx
            asm.B(0x83, 0xd2, 0x00);                          // adc edx, 0

            // If num <= 0 -> score = 0
            asm.B(0x85, 0xd2);                                // test edx, edx
            asm.Jl(pfx + "zero");
            asm.Jne(pfx + "num_pos");
            asm.B(0x85, 0xc0);                                // test eax, eax
            asm.Jbe(pfx + "zero");

            asm.Label(pfx + "num_pos");
            asm.B(0x8b, 0xf0);                                // mov esi, eax (num_lo)
            asm.B(0x8b, 0xfa);                                // mov edi, edx (num_hi)

            // 2. Unsigned 64-bit denominator: den = ((uint64)elapsedSec * (uint64)spentSM) / 5
            asm.B(0x8b, 0x44, 0x24, 0x18);                    // mov eax, [esp+0x18] (elapsedSec)
            asm.B(0x85, 0xc0);                                // test eax, eax
            asm.Jle(pfx + "hundred");
            asm.B(0x8b, 0x4c, 0x24, 0x38);                    // mov ecx, [esp+0x38] (spentSM)
            asm.B(0x85, 0xc9);                                // test ecx, ecx
            asm.Jle(pfx + "hundred");

            asm.B(0xf7, 0xe1);                                // mul ecx -> edx:eax = prod64
            asm.B(0xa3); asm.U32(vaDenLo);                    // save prod_lo
            asm.B(0x8b, 0xc2);                                // mov eax, edx (prod_hi)
            asm.B(0x33, 0xd2);                                // xor edx, edx
            asm.B(0xb9); asm.U32(5u);                         // mov ecx, 5
            asm.B(0xf7, 0xf1);                                // div ecx -> eax = den_hi, edx = rem (<5)
            asm.B(0xa3); asm.U32(vaDenHi);
            asm.B(0xa1); asm.U32(vaDenLo);                    // mov eax, prod_lo
            asm.B(0xf7, 0xf1);                                // div ecx -> eax = den_lo (never overflows since edx < 5)
            asm.B(0x8b, 0x15); asm.U32(vaDenHi);              // mov edx, den_hi

            // If den == 0 (and num > 0) -> score = 100
            asm.B(0x85, 0xd2); asm.Jne(pfx + "div_init");
            asm.B(0x85, 0xc0); asm.Je(pfx + "hundred");

            // 3. Overflow-proof 64-bit bounded quotient q = min(100, floor(num / den))
            asm.Label(pfx + "div_init");
            asm.B(0x33, 0xc9);                                // xor ecx, ecx (q = 0)

            asm.Label(pfx + "div_loop");
            asm.B(0x3b, 0xfa);                                // cmp edi, edx (num_hi vs den_hi)
            asm.Jb(pfx + "div_done");
            asm.Ja(pfx + "div_sub");
            asm.B(0x3b, 0xf0);                                // cmp esi, eax (num_lo vs den_lo)
            asm.Jb(pfx + "div_done");

            asm.Label(pfx + "div_sub");
            asm.B(0x2b, 0xf0);                                // sub esi, eax
            asm.B(0x1b, 0xfa);                                // sbb edi, edx
            asm.B(0x41);                                      // inc ecx
            asm.B(0x83, 0xf9, 0x64);                          // cmp ecx, 100
            asm.Jb(pfx + "div_loop");

            asm.Label(pfx + "div_done");
            asm.B(0x8b, 0xf1);                                // mov esi, ecx
            asm.Jmp(pfx + "exit");

            asm.Label(pfx + "zero");
            asm.B(0x33, 0xf6);                                // xor esi, esi
            asm.Jmp(pfx + "exit");

            asm.Label(pfx + "hundred");
            asm.B(0xbe); asm.U32(100u);                       // mov esi, 100

            asm.Label(pfx + "exit");
            asm.B(0x8b, 0x7c, 0x24, 0x10);                    // mov edi, [esp+0x10] (expected by 0x004123ea push edi)
            asm.JmpAbs(0x00412390u);
        }

        // __fastcall helper: ecx = MissionScore*. Blits [ecx+4] (MASHOW_C surface) centered onto g_BackBufferSurface.
        // Leaves g_ActiveSurface = g_BackBufferSurface. Preserves ebx, ebp, esi, edi.
        private static void EmitUiBlitMissionScoreHelper(Asm32 asm)
        {
            string pfx = "ubs" + asm.Length + "_";
            asm.B(0x56, 0x57);                                // push esi; push edi
            asm.B(0x8b, 0x71, 0x04);                          // mov esi, [ecx+4] (mashowSurf)
            asm.B(0x85, 0xf6); asm.Je(pfx + "ret");
            asm.B(0x8b, 0x46, 0x04);                          // mov eax, [esi+4] (pixels)
            asm.B(0x85, 0xc0); asm.Je(pfx + "ret");
            asm.B(0x8b, 0x0d); asm.U32(UiGBackBufferSurface); // mov ecx, [g_BackBufferSurface]
            asm.B(0x85, 0xc9); asm.Je(pfx + "ret");
            asm.CallAbs(UiFnGfxSetActiveSurface);

            asm.B(0x0f, 0xb7, 0x4e, 0x08);                    // movzx ecx, word [esi+8]  (w)
            asm.B(0x0f, 0xb7, 0x7e, 0x0a);                    // movzx edi, word [esi+10] (h)

            // dstY = ((g_ScreenSize >> 16) - h) / 2
            asm.B(0x0f, 0xb7, 0x05); asm.U32(UiGScreenSize + 2u);
            asm.B(0x2b, 0xc7, 0x99, 0x2b, 0xc2, 0xd1, 0xf8);
            asm.B(0x50);                                      // push dstY

            // dstX = ((g_ScreenSize & 0xffff) - w) / 2
            asm.B(0x0f, 0xb7, 0x05); asm.U32(UiGScreenSize);
            asm.B(0x2b, 0xc1, 0x99, 0x2b, 0xc2, 0xd1, 0xf8);
            asm.B(0x50);                                      // push dstX

            asm.B(0x57);                                      // push h
            asm.B(0x51);                                      // push w
            asm.B(0xff, 0x76, 0x04);                          // push dword [esi+4] (pixels)
            asm.CallAbs(UiFnGfxBlitOpaque);
            asm.B(0x83, 0xc4, 0x14);                          // add esp, 20

            asm.Label(pfx + "ret");
            asm.B(0x5f, 0x5e);                                // pop edi; pop esi
            asm.B(0xc3);                                      // ret
        }

        // Replaces MissionScore_DrawStars @ 0x00408cf0 (__thiscall: ecx=this, [esp+4]=x, [esp+8]=y, [esp+12]=score -> ret 0x0c).
        // Draws stars & text onto [this+4] so WM_PAINT retains all stars/numbers, pumps Win32 messages during 150ms delays,
        // and fast-completes remaining stars immediately on key press (or click when !keyboardSkipOnly).
        private static void EmitUiScoreDrawStarsHook(
            Asm32 asm, bool keyboardSkipOnly,
            uint fnGetTickCount, uint fnSleep, uint fnPeekMessageA,
            uint fnTranslateMessage, uint fnDispatchMessageA, uint fnPostQuitMessage,
            uint vaScoreSkipAnim, uint vaScoreStartTick, uint vaBlitScoreSurf)
        {
            string pfx = "usd" + asm.Length + "_";
            // Frame: push ebx, ebp, esi, edi (-16); sub esp, 0x40 (-64) => +0x50 to return addr
            // [esp+0x00..0x1b] = MSG (28 B), [esp+0x20..0x3f] = textBuf (32 B)
            // [esp+0x54] = x, [esp+0x58] = y, [esp+0x5c] = score
            asm.B(0x53, 0x55, 0x56, 0x57);
            asm.B(0x83, 0xec, 0x40);
            asm.B(0x8b, 0xd9);                                // mov ebx, ecx (this)
            asm.B(0x8b, 0x74, 0x24, 0x54);                    // mov esi, [esp+0x54] (x)

            // First row in MissionScore_Ctor is always y == 0x8c: reset skip flag for each new score screen
            asm.B(0x81, 0x7c, 0x24, 0x58); asm.U32(0x8cu);
            asm.Jne(pfx + "row_origin");
            asm.B(0xc6, 0x05); asm.U32(vaScoreSkipAnim); asm.B(0x00);

            // MissionScore_Ctor passes coordinates on the original 640x480
            // screen. Both stars and digits now draw on the centered bitmap
            // (640x400 in MENU.RES), so remove its origin once per row.
            asm.Label(pfx + "row_origin");
            asm.B(0x8b, 0x4b, 0x04);                          // ecx = score surface
            asm.B(0x85, 0xc9); asm.Je(pfx + "epilogue");
            asm.B(0x0f, 0xb7, 0x41, 0x08);                    // eax = width
            asm.B(0xba); asm.U32(640u);
            asm.B(0x2b, 0xd0, 0xd1, 0xfa, 0x2b, 0xf2);        // esi -= (640 - width) / 2
            asm.B(0x0f, 0xb7, 0x41, 0x0a);                    // eax = height
            asm.B(0xba); asm.U32(480u);
            asm.B(0x2b, 0xd0, 0xd1, 0xfa, 0x29, 0x54, 0x24, 0x58); // y -= (480 - height) / 2

            asm.B(0x8b, 0x44, 0x24, 0x5c);                    // mov eax, [esp+0x5c] (score)
            asm.B(0x85, 0xc0); asm.Jle(pfx + "stars_done");
            asm.B(0x33, 0xd2);                                // xor edx, edx
            asm.B(0xb9); asm.U32(10u);                        // mov ecx, 10
            asm.B(0xf7, 0xf1);                                // div ecx -> eax = score / 10
            asm.B(0x83, 0xf8, 0x0a); asm.Jle(pfx + "cnt_ok");
            asm.B(0xb8); asm.U32(10u);
            asm.Label(pfx + "cnt_ok");
            asm.B(0x8b, 0xe8);                                // mov ebp, eax (starCount)
            asm.B(0x85, 0xed); asm.Jle(pfx + "stars_done");
            asm.B(0x33, 0xff);                                // xor edi, edi (i = 0)

            asm.Label(pfx + "star_loop");
            asm.B(0x80, 0x3d); asm.U32(vaScoreSkipAnim); asm.B(0x00);
            asm.Jne(pfx + "draw_star");
            asm.B(0x80, 0x3d); asm.U32(UiGQuitFlag); asm.B(0x00); // g_QuitFlag (byte at 0x0045af37)
            asm.Jne(pfx + "draw_star");

            // Record start tick for 150ms wait
            asm.B(0xb8); asm.U32(fnGetTickCount); asm.B(0xff, 0xd0);
            asm.B(0xa3); asm.U32(vaScoreStartTick);

            asm.Label(pfx + "pump_loop");
            asm.B(0x6a, 0x01);                                // PM_REMOVE
            asm.B(0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00);        // filterMax=0, filterMin=0, hWnd=NULL
            asm.B(0x8d, 0x44, 0x24, 0x10);                    // lea eax, [esp+0x10] (&msg)
            asm.B(0x50);
            asm.B(0xb8); asm.U32(fnPeekMessageA); asm.B(0xff, 0xd0);
            asm.B(0x85, 0xc0); asm.Je(pfx + "chk_time");

            asm.B(0x8b, 0x44, 0x24, 0x04);                    // mov eax, msg.message
            asm.B(0x83, 0xf8, 0x12);                          // WM_QUIT?
            asm.Jne(pfx + "not_quit");
            asm.B(0xc6, 0x05); asm.U32(vaScoreSkipAnim); asm.B(0x01);
            asm.B(0xc6, 0x05); asm.U32(UiGQuitFlag); asm.B(0x01);
            asm.B(0xff, 0x74, 0x24, 0x08);                    // push msg.wParam
            asm.B(0xb8); asm.U32(fnPostQuitMessage); asm.B(0xff, 0xd0);
            asm.Jmp(pfx + "draw_star");

            asm.Label(pfx + "not_quit");
            asm.B(0x3d); asm.U32(0x100u); asm.Je(pfx + "set_skip");  // WM_KEYDOWN -> fast-complete stars
            asm.B(0x3d); asm.U32(0x101u); asm.Je(pfx + "pump_loop"); // swallow WM_KEYUP
            asm.B(0x3d); asm.U32(0x102u); asm.Je(pfx + "pump_loop"); // swallow WM_CHAR
            if (!keyboardSkipOnly)
            {
                asm.B(0x3d); asm.U32(0x201u); asm.Je(pfx + "set_skip"); // WM_LBUTTONDOWN
                asm.B(0x3d); asm.U32(0x204u); asm.Je(pfx + "set_skip"); // WM_RBUTTONDOWN
            }
            asm.B(0x3d); asm.U32(0x201u); asm.Jb(pfx + "dispatch");
            asm.B(0x3d); asm.U32(0x209u); asm.Jbe(pfx + "pump_loop"); // swallow other mouse button msgs during anim

            asm.Label(pfx + "dispatch");
            asm.B(0x8d, 0x4c, 0x24, 0x00, 0x51);
            asm.B(0xb8); asm.U32(fnTranslateMessage); asm.B(0xff, 0xd0);
            asm.B(0x8d, 0x4c, 0x24, 0x00, 0x51);
            asm.B(0xb8); asm.U32(fnDispatchMessageA); asm.B(0xff, 0xd0);
            asm.B(0x83, 0x7c, 0x24, 0x04, 0x0f);              // WM_PAINT?
            asm.Jne(pfx + "pump_loop");
            asm.B(0x8b, 0xcb);                                // mov ecx, ebx
            asm.CallAbs(vaBlitScoreSurf);
            asm.Jmp(pfx + "pump_loop");

            asm.Label(pfx + "set_skip");
            asm.B(0xc6, 0x05); asm.U32(vaScoreSkipAnim); asm.B(0x01);
            asm.Jmp(pfx + "draw_star");

            asm.Label(pfx + "chk_time");
            asm.B(0x80, 0x3d); asm.U32(vaScoreSkipAnim); asm.B(0x00);
            asm.Jne(pfx + "draw_star");
            asm.B(0x80, 0x3d); asm.U32(UiGQuitFlag); asm.B(0x00);
            asm.Jne(pfx + "draw_star");
            asm.B(0xb8); asm.U32(fnGetTickCount); asm.B(0xff, 0xd0);
            asm.B(0x2b, 0x05); asm.U32(vaScoreStartTick);
            asm.B(0x3d); asm.U32(150u);
            asm.Jae(pfx + "draw_star");
            asm.B(0x6a, 0x05);                                // Sleep(5)
            asm.B(0xb8); asm.U32(fnSleep); asm.B(0xff, 0xd0);
            asm.Jmp(pfx + "pump_loop");

            asm.Label(pfx + "draw_star");
            // Draw Star5 onto [ebx+4] (MASHOW_C persistent memory surface)
            asm.B(0x8b, 0x4b, 0x04);                          // mov ecx, [ebx+4]
            asm.B(0x85, 0xc9); asm.Je(pfx + "adv_star");
            asm.CallAbs(UiFnGfxSetActiveSurface);

            asm.B(0x8b, 0x43, 0x0c);                          // mov eax, [ebx+0x0c] (Star5 IconGroup*)
            asm.B(0x85, 0xc0); asm.Je(pfx + "adv_star");
            asm.B(0x8b, 0x4c, 0x24, 0x58);                    // mov ecx, [esp+0x58] (y)
            asm.B(0x83, 0xe9, 0x04);                          // sub ecx, 4
            asm.B(0x51);                                      // push y - 4
            asm.B(0x56);                                      // push esi (x)
            asm.B(0x0f, 0xb7, 0x50, 0x0e, 0x52);              // movzx edx, word [eax+0x0e]; push h
            asm.B(0x0f, 0xb7, 0x48, 0x0c, 0x51);              // movzx ecx, word [eax+0x0c]; push w
            asm.B(0xff, 0x30);                                // push dword [eax] (pixels)
            asm.CallAbs(UiFnGfxBlitColorKey);
            asm.B(0x83, 0xc4, 0x14);                          // add esp, 20

            // Present star immediately unless fast-skipping (fast-skip presents full row at stars_done)
            asm.B(0x80, 0x3d); asm.U32(vaScoreSkipAnim); asm.B(0x00);
            asm.Jne(pfx + "adv_star");
            asm.B(0x8b, 0xcb);
            asm.CallAbs(vaBlitScoreSurf);

            asm.Label(pfx + "adv_star");
            asm.B(0x8b, 0x43, 0x0c);
            asm.B(0x85, 0xc0); asm.Je(pfx + "stars_done");
            asm.B(0x0f, 0xb7, 0x48, 0x0c);                    // movzx ecx, word [eax+0x0c]
            asm.B(0x8d, 0x74, 0x0e, 0x02);                    // lea esi, [esi+ecx+2]
            asm.B(0x47);                                      // inc edi
            asm.B(0x3b, 0xfd);                                // cmp edi, ebp
            asm.Jl(pfx + "star_loop");

            asm.Label(pfx + "stars_done");
            // sprintf(textBuf, "%d", score)
            asm.B(0xff, 0x74, 0x24, 0x5c);                    // push [esp+0x5c] (score)
            asm.B(0x68); asm.U32(UiStrPctD);                  // push "%d"
            asm.B(0x8d, 0x44, 0x24, 0x28);                    // lea eax, [esp+0x28] (textBuf at +0x20 + 8)
            asm.B(0x50);
            asm.CallAbs(UiFnSprintf);
            asm.B(0x83, 0xc4, 0x0c);                          // add esp, 12

            // Draw numeric score onto [ebx+4] and present to g_BackBufferSurface
            asm.B(0x8b, 0x4b, 0x04);
            asm.B(0x85, 0xc9); asm.Je(pfx + "epilogue");
            asm.CallAbs(UiFnGfxSetActiveSurface);

            asm.B(0x8b, 0x4b, 0x08);                          // mov ecx, [ebx+8] (GdiFont*)
            asm.B(0x85, 0xc9); asm.Je(pfx + "final_blit");
            asm.B(0x8d, 0x44, 0x24, 0x20, 0x50);              // lea eax, [esp+0x20]; push textBuf (+4)
            asm.B(0xff, 0x74, 0x24, 0x5c);                    // push [esp+0x5c] (y at +0x58 + 4)
            asm.B(0x56);                                      // push esi (x)
            asm.CallAbs(UiFnGdiFontDrawText);                 // __thiscall ret 0x0c

            asm.Label(pfx + "final_blit");
            asm.B(0x8b, 0xcb);                                // mov ecx, ebx
            asm.CallAbs(vaBlitScoreSurf);                     // blits [ebx+4] & restores g_ActiveSurface = g_BackBufferSurface

            asm.Label(pfx + "epilogue");
            asm.B(0x83, 0xc4, 0x40);
            asm.B(0x5f, 0x5e, 0x5d, 0x5b);
            asm.B(0xc2, 0x0c, 0x00);                          // ret 0x0c
        }

        // Target of Cutscene_Router_WndProc WM_PAINT `je` @ 0x00408dc6.
        private static void EmitUiScoreRouterPaintStub(Asm32 asm, uint vaBlitScoreSurf)
        {
            string pfx = "urp" + asm.Length + "_";
            asm.B(0x8b, 0x0d); asm.U32(UiGMissionScore);      // mov ecx, [g_MissionScore]
            asm.B(0x85, 0xc9); asm.Je(pfx + "ret1");
            asm.CallAbs(vaBlitScoreSurf);
            asm.Label(pfx + "ret1");
            asm.JmpAbs(0x00408ff1u);                          // mov eax, 1; ... ret 0x14
        }

        // Replaces 0x0040bc3f (10 B) in MainGame_InputHandler WM_LBUTTONUP:
        // If [esi+0x530] == 0 (orphan LButtonUp after closing Briefing/Help/Popup), jump to cleanup 0x0040c42b
        // instead of single-click handler 0x0040bcb5.
        private static void EmitUiGhostLbtnUpGuard(Asm32 asm)
        {
            string pfx = "ugg" + asm.Length + "_";
            asm.B(0x8a, 0x86); asm.U32(0x0530u);              // mov al, [esi+0x530]
            asm.B(0x84, 0xc0);                                // test al, al
            asm.Je(pfx + "orphan");
            asm.JmpAbs(0x0040bc49u);
            asm.Label(pfx + "orphan");
            asm.JmpAbs(0x0040c42bu);
        }

        // Replaces 0x0040c42b (8 B) in MainGame_InputHandler WM_LBUTTONUP cleanup:
        // Always clears byte [esi+0x530] = 0 alongside [esi+0x534..0x540] and [esi+0xacc].
        private static void EmitUiGhostLbtnUpClear(Asm32 asm)
        {
            asm.B(0x33, 0xc0);                                // xor eax, eax
            asm.B(0x88, 0x86); asm.U32(0x0530u);              // mov [esi+0x530], al
            asm.B(0x89, 0x86); asm.U32(0x0534u);              // mov [esi+0x534], eax
            asm.JmpAbs(0x0040c433u);
        }

        // Called from CampaignMap_WndProc (0x004073ca) and Help_WndProc (0x00408313, 0x004086d6) when returning to MainGame.
        // Marks MainGame dirty, clears stale drag/button state, and reactivates MainGame's default cursor immediately.
        private static void EmitUiOverlayReturnRestoreHelper(Asm32 asm)
        {
            string pfx = "uor" + asm.Length + "_";
            asm.B(0x60);                                      // pushad
            asm.B(0x8b, 0x35); asm.U32(GMainGame);            // mov esi, [g_MainGame]
            asm.B(0x85, 0xf6); asm.Je(pfx + "done");

            asm.B(0xc6, 0x46, 0x09, 0x01);                    // mov byte [esi+0x09], 1
            asm.B(0x33, 0xc0);                                // xor eax, eax
            asm.B(0x88, 0x86); asm.U32(0x0530u);              // mov [esi+0x530], al
            asm.B(0x89, 0x86); asm.U32(0x0534u);
            asm.B(0x89, 0x86); asm.U32(0x0538u);
            asm.B(0x89, 0x86); asm.U32(0x053cu);
            asm.B(0x89, 0x86); asm.U32(0x0540u);
            asm.B(0x88, 0x86); asm.U32(0x0accu);
            asm.B(0x83, 0x25); asm.U32(UiGWndPrevMouseBtn); asm.B(0xfe); // and dword [0x0045b0a8], ~1

            asm.B(0x8b, 0x8e); asm.U32(0x06acu);              // mov ecx, [esi+0x6ac] (default cursor)
            asm.B(0x85, 0xc9); asm.Je(pfx + "done");
            asm.CallAbs(UiFnCursorActivate);

            asm.Label(pfx + "done");
            asm.B(0x61);                                      // popad
            asm.B(0xc3);                                      // ret
        }

        // Replaces 0x0040b6e1 (8 B) in MainGame_InputHandler WM_KEYDOWN control-group dispatch.
        // Maps '0'..'9' (0x30..0x39) -> 10, 1..9; VK_NUMPAD0..9 (0x60..0x69) -> 10, 1..9; 'A'..'Z' (0x41..0x5a) -> 11..36;
        // rejects 0x6a..0x7a (numpad operators & F1..F11) to 0x0040b788.
        private static void EmitUiVkGroupsMainHook(Asm32 asm)
        {
            string pfx = "uvg" + asm.Length + "_";
            asm.B(0x83, 0xf8, 0x30); asm.Jb(pfx + "skip");
            asm.B(0x83, 0xf8, 0x39); asm.Jbe(pfx + "top_dig");
            asm.B(0x83, 0xf8, 0x41); asm.Jb(pfx + "skip");
            asm.B(0x83, 0xf8, 0x5a); asm.Jbe(pfx + "alpha");
            asm.B(0x83, 0xf8, 0x60); asm.Jb(pfx + "skip");
            asm.B(0x83, 0xf8, 0x69); asm.Jbe(pfx + "numpad");

            asm.Label(pfx + "skip");
            asm.JmpAbs(0x0040b788u);

            asm.Label(pfx + "top_dig");
            asm.B(0x83, 0xe8, 0x30);                          // sub eax, 0x30
            asm.Jne(pfx + "store");
            asm.B(0xb8); asm.U32(10u);
            asm.Jmp(pfx + "store");

            asm.Label(pfx + "numpad");
            asm.B(0x83, 0xe8, 0x60);                          // sub eax, 0x60
            asm.Jne(pfx + "store");
            asm.B(0xb8); asm.U32(10u);
            asm.Jmp(pfx + "store");

            asm.Label(pfx + "alpha");
            asm.B(0x83, 0xe8, 0x36);                          // sub eax, 0x36 ('A'->11 .. 'Z'->36)

            asm.Label(pfx + "store");
            asm.B(0x89, 0x44, 0x24, 0x48);                    // mov [esp+0x48], eax
            asm.JmpAbs(0x0040b732u);
        }

        // Replaces 0x0040408e (8 B) in NetChoose_WndProc WM_KEYDOWN player-name input.
        // Entry: edx = wParam (VK_*). Preserves ebx, ebp, esi, esp.
        // Valid character -> dl = ASCII byte, jmp 0x004040b5; otherwise jmp 0x0040473e.
        private static void EmitUiVkNetChooseHook(Asm32 asm)
        {
            string pfx = "uvn" + asm.Length + "_";

            // 1. Letters 'A'..'Z' (0x41..0x5a) respecting (Shift ^ CapsLock)
            asm.B(0x83, 0xfa, 0x41); asm.Jb(pfx + "chk_digit");
            asm.B(0x83, 0xfa, 0x5a); asm.Ja(pfx + "chk_numpad");
            asm.B(0x52);                                      // push edx (save VK)
            asm.B(0x6a, 0x10);                                // VK_SHIFT
            asm.B(0xff, 0x15); asm.U32(UiIatGetKeyState);
            asm.B(0xc1, 0xe8, 0x0f);                          // shr eax, 15
            asm.B(0x83, 0xe0, 0x01);                          // and eax, 1
            asm.B(0x50);                                      // push shiftDown
            asm.B(0x6a, 0x14);                                // VK_CAPITAL
            asm.B(0xff, 0x15); asm.U32(UiIatGetKeyState);
            asm.B(0x83, 0xe0, 0x01);                          // and eax, 1 (capsOn)
            asm.B(0x59);                                      // pop ecx (shiftDown)
            asm.B(0x5a);                                      // pop edx (VK)
            asm.B(0x33, 0xc1);                                // xor eax, ecx
            asm.Jne(pfx + "accept");                          // uppercase
            asm.B(0x80, 0xc2, 0x20);                          // add dl, 0x20 -> lowercase
            asm.Jmp(pfx + "accept");

            // 2. Top-row digits '0'..'9' (0x30..0x39) when Shift is not held
            asm.Label(pfx + "chk_digit");
            asm.B(0x83, 0xfa, 0x30); asm.Jb(pfx + "ignore");
            asm.B(0x83, 0xfa, 0x39); asm.Ja(pfx + "ignore");
            asm.B(0x52);
            asm.B(0x6a, 0x10);
            asm.B(0xff, 0x15); asm.U32(UiIatGetKeyState);
            asm.B(0x5a);
            asm.B(0xa9); asm.U32(0x8000u);                    // test eax, 0x8000
            asm.Jne(pfx + "ignore");
            asm.Jmp(pfx + "accept");

            // 3. Numpad digits VK_NUMPAD0..9 (0x60..0x69) -> '0'..'9'
            asm.Label(pfx + "chk_numpad");
            asm.B(0x83, 0xfa, 0x60); asm.Jb(pfx + "ignore");
            asm.B(0x83, 0xfa, 0x69); asm.Ja(pfx + "chk_sub");
            asm.B(0x80, 0xea, 0x30);                          // sub dl, 0x30
            asm.Jmp(pfx + "accept");

            // 4. Numpad '-' (VK_SUBTRACT = 0x6d) -> '-'
            asm.Label(pfx + "chk_sub");
            asm.B(0x83, 0xfa, 0x6d); asm.Jne(pfx + "chk_oem_minus");
            asm.B(0xb2, 0x2d);                                // mov dl, '-'
            asm.Jmp(pfx + "accept");

            // 5. VK_OEM_MINUS (0xbd): Shift -> '_', unshifted -> '-'
            asm.Label(pfx + "chk_oem_minus");
            asm.B(0x81, 0xfa); asm.U32(0xbdu);
            asm.Jne(pfx + "ignore");
            asm.B(0x6a, 0x10);
            asm.B(0xff, 0x15); asm.U32(UiIatGetKeyState);
            asm.B(0xb2, 0x5f);                                // mov dl, '_'
            asm.B(0xa9); asm.U32(0x8000u);
            asm.Jne(pfx + "accept");
            asm.B(0xb2, 0x2d);                                // mov dl, '-'

            asm.Label(pfx + "accept");
            asm.JmpAbs(0x004040b5u);

            asm.Label(pfx + "ignore");
            asm.JmpAbs(0x0040473eu);
        }
    }
}
