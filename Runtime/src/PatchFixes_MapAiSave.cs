using System;
using System.Collections.Generic;

namespace Lord2Patch
{
    public static partial class PatchEngine
    {
        // Map / AI / Save-Load subsystem VAs in Lord2.exe (Mas* prefix avoids partial-class collisions)
        private const uint MasGActiveCursor = 0x0045b0c0u;
        private const uint MasFnFclose = 0x00441ca0u;
        private const uint MasFnFread = 0x00442250u;
        private const uint MasFnFwrite = 0x00442440u;
        private const uint MasFnRandMod = 0x00438260u;
        private const uint MasFnResFileClose = 0x0043a7e0u;
        private const uint MasFnFlcNextFrame = 0x0043afc0u;
        private const uint MasFnStationDestroyAndUnlink = 0x004258d0u;
        private const uint MasFnThingDelete = 0x00433d00u;
        private const uint MasFnStationGetById = 0x0041d780u;
        private const uint MasFnStationClickSelect = 0x0041da70u;
        private const uint MasFnStationIsIdle = 0x004309c0u;
        private const uint MasFnStationGetEffBaseId = 0x00430a40u;
        private const uint MasFnStationSetMoveOrder = 0x0042f8d0u;
        private const uint MasFnBaseFindFreeSlotNear = 0x00419500u;
        private const uint MasFnBaseWorldToGrid = 0x00418490u;
        private const uint MasFnMapCanPlaceRootStation = 0x00418800u;
        private const uint MasFnSpawnCompletedStation = 0x0041b7c0u;

        // 72 verified non-overlapping signatures for Map, Minimap, AI, and Save/Load fixes.
        public static readonly PatchSig[] MapAiSaveSignatures = new PatchSig[]
        {
            new PatchSig("file_peek_fclose1",    0x0040881cu, "68 9c 48 45 00"),
            new PatchSig("file_peek_fclose2",    0x00408845u, "68 84 48 45 00"),
            new PatchSig("file_peek_bkcap",      0x004088aau, "33 f6 83 c4 10 66 39 74 24 10"),
            new PatchSig("minimap_ctor_zero",    0x00409545u, "66 89 96 60 05 00 00"),
            new PatchSig("dtor_op07_zero",       0x0040a459u, "8a 47 29 8b 0d 40 af 45 00"),
            new PatchSig("dtor_op07_nul",        0x0040a48eu, "83 c4 0c 8d 4c 24 0c 6a 38 51"),
            new PatchSig("simtick_flc_null",     0x0040ab21u, "8b 8d 70 06 00 00 e8 94 04 03 00"),
            new PatchSig("minimap_lmb_reset",    0x0040ba85u, "c6 86 30 05 00 00 01"),
            new PatchSig("minimap_rect_201",     0x0040bad8u, "8d 51 78 52 8d 50 78"),
            new PatchSig("minimap_lmb_down",     0x0040bb02u, "a1 cc ae 45 00 8b 08"),
            new PatchSig("minimap_lmb_up",       0x0040bc17u, "c7 86 58 05 00 00 00 00 00 00"),
            new PatchSig("minimap_rect_6bc",     0x0040bfc8u, "8d 51 78 52 8d 50 78"),
            new PatchSig("minimap_rect_6c0",     0x0040c0f8u, "8d 51 78 52 8d 50 78"),
            new PatchSig("minimap_rect_200l",    0x0040c55du, "8d 51 78 81 e5 ff ff 00 00 52 8d 50 78"),
            new PatchSig("minimap_move_drag",    0x0040c57fu, "8b 86 44 05 00 00"),
            new PatchSig("minimap_rect_200r",    0x0040c6b4u, "8d 51 78 52 8d 50 78"),
            new PatchSig("minimap_rect_204",     0x0040c7c0u, "8d 51 78 52 8d 50 78"),
            new PatchSig("minimap_rect_205",     0x0040c972u, "8d 51 78 52 8d 50 78"),
            new PatchSig("minimap_hover_mul",    0x00410497u, "8b de b8 89 88 88 88"),
            new PatchSig("gload_post_sync",      0x00411a73u, "8b 94 24 2c 01 00 00 89 5a 1c eb 28"),
            new PatchSig("gload_keep_err",       0x00411a7fu, "8b 8c 24 2c 01 00 00 6a 01 68 14 af 45 00 e8 ae e2 ff ff"),
            new PatchSig("loadsec_pl_clamp",     0x00412eeau, "8a 45 29 5e 8d 0c 80"),
            new PatchSig("file_save_bm_noptr",   0x00412f39u, "53 6a 01 8d 4e fe 6a 18 51 e8 f9 f4 02 00"),
            new PatchSig("file_bluemap_init1",   0x00413107u, "8b 4e 12 83 c4 04"),
            new PatchSig("file_bluemap_init2",   0x00413168u, "8b 4e 12 83 c4 04"),
            new PatchSig("vic_fail_nofall",      0x0041348fu, "e8 4c 73 02 00 eb 08"),
            new PatchSig("ai_id10_phase1",       0x004139c8u, "8b 44 24 14 8b 4c 24 18 80 eb 02"),
            new PatchSig("ai_p1_keep_btype",     0x00413c9cu, "66 83 fe 25 74 27"),
            new PatchSig("ai_mute_havec",        0x004142dbu, "8b 4c 24 3c 6a 01 68 a8 52 45 00 e8 55 ba ff ff"),
            new PatchSig("ai_assault_board",     0x0041498eu, "8b 83 b8 0e 00 00"),
            new PatchSig("ai_case1_clamp",       0x0041509bu, "33 c9 66 8b 4e 02 50 51"),
            new PatchSig("ai_starport_built",    0x0041517bu, "32 db 33 f6 33 d2 33 ed"),
            new PatchSig("ai_starport_filter",   0x00415183u, "a1 d0 ae 45 00 8b 48 04 80 3c 29 00"),
            new PatchSig("ai_reconcile_turret",  0x004153adu, "81 e2 ff 00 00 00"),
            new PatchSig("mp_init_asteroids",    0x00415c99u, "6a 05 e8 c0 25 02 00"),
            new PatchSig("map_ground_bmp_cap",   0x00416383u, "bf a0 4e 45 00"),
            new PatchSig("minimap_scan_guard",   0x00416bf3u, "66 8b 81 6a 05 00 00"),
            new PatchSig("base_w2g_floor_x",     0x004184d9u, "b8 67 66 66 66 f7 e9"),
            new PatchSig("base_w2g_floor_y",     0x004184ffu, "b8 67 66 66 66 03 ca f7 e9"),
            new PatchSig("base_free_slot_c1",    0x004195cfu, "8b 44 24 34 8b 4c 24 28 8b 54 24 24 03 ca 8b f0 3b c1 89 4c 24 30 7f 3f"),
            new PatchSig("base_free_slot_c2",    0x0041961eu, "8b 44 24 34 8b 4c 24 30 3b c1 8b f0"),
            new PatchSig("map_nearest_base_rad", 0x004196f6u, "40 42 0f 00"),
            new PatchSig("eval_wep_entry",       0x00419a50u, "83 ec 08 53 55 56"),
            new PatchSig("eval_wep_save",        0x00419ab0u, "89 5c 24 1c 33 c0 8a 47 10"),
            new PatchSig("eval_wep_restore",     0x00419b9bu, "32 c0 5f 5e 5d 5b 83 c4 08 c2 08 00"),
            new PatchSig("save_bm_parent0_cnt",  0x00419d45u, "8b 01 85 c0 74 20"),
            new PatchSig("save_bm_parent0_wr",   0x00419da4u, "8b 1c 11 85 db 0f 84 2c 04 00 00"),
            new PatchSig("file_aiblue_fclose1",  0x0041a41fu, "8b 0d c8 ae 45 00"),
            new PatchSig("file_aiblue_fclose2",  0x0041a447u, "8b 0d c8 ae 45 00"),
            new PatchSig("base_chkgrid_floor",   0x0041a94bu, "8b 4f 14 33 ed 66 8b 68 48"),
            new PatchSig("base_chkgrid_b1",      0x0041a9deu, "49"),
            new PatchSig("base_chkgrid_b2",      0x0041a9ebu, "49"),
            new PatchSig("base_chkgrid_b3",      0x0041aa0du, "8d 4d ff"),
            new PatchSig("base_chkgrid_b4",      0x0041aa1au, "8d 55 ff"),
            new PatchSig("loadbe_hdr_chk",       0x0041bf0bu, "57 6a 01 8d 44 24 2c 6a 22 50 e8 36 63 02 00 83 c4 10"),
            new PatchSig("file_loadbe_fclose",   0x0041bf57u, "32 c0 5f 5e 5d 5b"),
            new PatchSig("loadbe_type_chk",      0x0041bf63u, "8b 44 24 50 8b 4c 24 4c 8b 54 24 54"),
            new PatchSig("loadbe_rd1_chk",       0x0041bfe8u, "e8 63 62 02 00 8b 4c 24 24 83 c4 10"),
            new PatchSig("loadbe_rd2_chk",       0x0041bffeu, "e8 4d 62 02 00 8b 44 24 28 83 c4 10"),
            new PatchSig("ai_id10_loadbe",       0x0041c040u, "8b 54 24 58 8b 44 24 10"),
            new PatchSig("file_save_hdr_zero",   0x0041c193u, "bf a0 43 45 00"),
            new PatchSig("saveload_ext_ci",      0x0041c435u, "68 b8 43 45 00 8b d9"),
            new PatchSig("file_load_fclose1",    0x0041c4eau, "8b 0d c8 ae 45 00"),
            new PatchSig("file_load_fclose2",    0x0041c512u, "8b 0d c8 ae 45 00"),
            new PatchSig("saveload_preclear",    0x0041c533u, "8b 84 24 44 a9 00 00"),
            new PatchSig("saveload_msn_sync",    0x0041c557u, "68 ec 4d 45 00"),
            new PatchSig("file_stmgr_bkcap",     0x004250bcu, "8b c3 55 25 ff ff 00 00"),
            new PatchSig("file_stmgr_alloc_chk", 0x004251a9u, "68 e0 01 00 00 e8 8d d0 01 00"),
            new PatchSig("file_stmgr_dup_chk",   0x004251d0u, "25 ff ff 00 00 89 74 87 04"),
            new PatchSig("file_thmgr_bkcap",     0x0043389cu, "8b 4d 04 8b c6 25 ff ff 00 00"),
            new PatchSig("file_thmgr_alloc_chk", 0x00433905u, "6a 58 e8 34 e9 00 00"),
            new PatchSig("file_thmgr_dup_chk",   0x00433929u, "25 ff ff 00 00 89 74 85 04"),
        };

        // Emits shared post-load state synchronization helper: __cdecl void post_load_cleanup(void).
        // Preserves all GPRs via pushad/popad. Returns 0 when !cfg.FixSaveloadState.
        internal static uint EmitSaveLoadCleanupHelper(Asm32 asm, PatchConfig cfg)
        {
            if (cfg == null || !cfg.FixSaveloadState)
                return 0u;

            asm.Align(16);
            string pfx = "plc" + asm.Length + "_";
            uint entry = asm.Label(pfx + "entry");

            asm.B(0x60);                                           // pushad
            asm.B(0x8b, 0x35); asm.U32(GMainGame);                 // mov esi, [g_MainGame]
            asm.B(0x85, 0xf6);                                     // test esi, esi
            asm.Je(pfx + "done");

            // 1. Stop any active looping weapon/ambient DirectSound buffers from pre-load battle
            asm.B(0xb9); asm.U32(GEngine);                         // mov ecx, GEngine (0x0045af28)
            asm.CallAbs(EngineStopLoopingWaves);                   // Engine_StopLoopingWaves

            // 2. Clear transient UI / drag / hover / target IDs in MainGame
            asm.B(0xc6, 0x46, 0x01, 0x00);                         // byte [esi+0x01] = 0
            asm.B(0xc6, 0x86, 0x30, 0x05, 0x00, 0x00, 0x00);       // byte [esi+0x530] = 0 (isBoxDragging)
            asm.B(0x33, 0xc0);                                     // xor eax, eax
            asm.B(0x89, 0x86, 0x34, 0x05, 0x00, 0x00);             // [esi+0x534] = 0
            asm.B(0x89, 0x86, 0x38, 0x05, 0x00, 0x00);             // [esi+0x538] = 0
            asm.B(0x89, 0x86, 0x3c, 0x05, 0x00, 0x00);             // [esi+0x53c] = 0
            asm.B(0x89, 0x86, 0x40, 0x05, 0x00, 0x00);             // [esi+0x540] = 0
            // Reset minimap zoom target double [esi+0x558] = 1.0 (0x3ff00000_00000000) so crosshair never hides
            asm.B(0x89, 0x86, 0x58, 0x05, 0x00, 0x00);             // [esi+0x558] = 0
            asm.B(0xc7, 0x86, 0x5c, 0x05, 0x00, 0x00, 0x00, 0x00, 0xf0, 0x3f);
            asm.B(0x89, 0x86, 0x78, 0x06, 0x00, 0x00);             // [esi+0x678] = 0
            asm.B(0x66, 0x89, 0x86, 0x7c, 0x06, 0x00, 0x00);       // word [esi+0x67c] = 0
            // Zero transient hover/target IDs [esi+0x680..0x6a4] (10 dwords; stop before +0x6a8 cursor pointers!)
            asm.B(0x8d, 0xbe, 0x80, 0x06, 0x00, 0x00);             // lea edi, [esi+0x680]
            asm.B(0xb9); asm.U32(10u);                             // mov ecx, 10
            asm.B(0xfc, 0xf3, 0xab);                               // cld; rep stosd
            asm.B(0xc6, 0x86, 0xcc, 0x0a, 0x00, 0x00, 0x00);       // byte [esi+0xacc] = 0 (isDraggingQueueItem)

            // 3. Sync money roller (+0x674) directly to localPlayer (+0x29)'s SM (+0xbe8 + pl*0x2d8)
            asm.B(0x0f, 0xb6, 0x46, 0x29);                         // movzx eax, byte [esi+0x29]
            asm.B(0x83, 0xf8, 0x07);                               // cmp eax, 7
            asm.Jbe(pfx + "pl_ok");
            asm.B(0x33, 0xc0);                                     // xor eax, eax
            asm.Label(pfx + "pl_ok");
            asm.B(0x69, 0xc0); asm.U32(0x2d8u);                    // imul eax, eax, 0x2d8
            asm.B(0x8b, 0x8c, 0x06, 0xe8, 0x0b, 0x00, 0x00);       // mov ecx, [esi+eax+0xbe8]
            asm.B(0x89, 0x8e, 0x74, 0x06, 0x00, 0x00);             // mov [esi+0x674], ecx

            // 4. Sanitize activeCmdPage (+0x984 <= 1) and clamp cmdScrollOffset (+0x988) to current screen height
            asm.B(0x80, 0xbe, 0x84, 0x09, 0x00, 0x00, 0x01);       // cmp byte [esi+0x984], 1
            asm.Jbe(pfx + "pg_ok");
            asm.B(0xc6, 0x86, 0x84, 0x09, 0x00, 0x00, 0x00);       // mov byte [esi+0x984], 0
            asm.Label(pfx + "pg_ok");
            asm.B(0xbb); asm.U32(20u);                             // mov ebx, 20 (total slots on page 0; 19 on page 1)
            asm.B(0x80, 0xbe, 0x84, 0x09, 0x00, 0x00, 0x00);
            asm.Je(pfx + "tot_ok");
            asm.B(0x4b);                                           // dec ebx -> 19
            asm.Label(pfx + "tot_ok");
            asm.B(0x8b, 0x8e, 0x28, 0x07, 0x00, 0x00);             // mov ecx, [esi+0x728] (cmdSlotRes)
            asm.B(0x85, 0xc9);
            asm.Je(pfx + "clamp_zero");
            asm.B(0x0f, 0xb7, 0x49, 0x0e);                         // movzx ecx, word [ecx+0x0e] (slotHeight)
            asm.B(0x85, 0xc9);
            asm.Je(pfx + "clamp_zero");
            asm.B(0x0f, 0xb7, 0x05); asm.U32(GScreenSize + 2u);    // movzx eax, word [g_ScreenH]
            asm.B(0x0f, 0xb7, 0x96, 0x24, 0x07, 0x00, 0x00);       // movzx edx, word [esi+0x724] (cmdGridTopY)
            asm.B(0x2b, 0xc2);                                     // sub eax, edx
            asm.Jle(pfx + "clamp_zero");
            asm.B(0x33, 0xd2);                                     // xor edx, edx
            asm.B(0xf7, 0xf1);                                     // div ecx -> eax = visibleSlots
            asm.B(0x2b, 0xd8);                                     // sub ebx, eax -> maxScroll = totalSlots - visibleSlots
            asm.Jg(pfx + "have_max");
            asm.Label(pfx + "clamp_zero");
            asm.B(0x33, 0xdb);                                     // xor ebx, ebx (maxScroll = 0)
            asm.Label(pfx + "have_max");
            asm.B(0x8b, 0x86, 0x88, 0x09, 0x00, 0x00);             // mov eax, [esi+0x988]
            asm.B(0x85, 0xc0);
            asm.Jge(pfx + "chk_hi");
            asm.B(0x33, 0xc0);
            asm.Label(pfx + "chk_hi");
            asm.B(0x3b, 0xc3);                                     // cmp eax, ebx
            asm.Jle(pfx + "wr_scr");
            asm.B(0x8b, 0xc3);                                     // mov eax, ebx
            asm.Label(pfx + "wr_scr");
            asm.B(0x89, 0x86, 0x88, 0x09, 0x00, 0x00);             // mov [esi+0x988], eax

            // 5. Clamp camera to current viewport & map bounds, and sync minimap camera tile cache (+0x560/+0x562)
            asm.B(0x83, 0x7e, 0x2c, 0x00);                         // cmp dword [esi+0x2c], 0
            asm.Je(pfx + "no_cam");
            asm.B(0x83, 0x3d); asm.U32(GMap); asm.B(0x00);
            asm.Je(pfx + "no_cam");
            asm.B(0x8b, 0xce);                                     // mov ecx, esi
            asm.CallAbs(MainGameClampCamera);                      // MainGame_ClampCamera
            asm.B(0x8b, 0x46, 0x20);                               // mov eax, [esi+0x20] (camX)
            asm.B(0xb9); asm.U32(40u);
            asm.B(0x99, 0xf7, 0xf9);                               // cdq; idiv ecx
            asm.B(0x66, 0x89, 0x86, 0x60, 0x05, 0x00, 0x00);       // mov [esi+0x560], ax
            asm.B(0x8b, 0x46, 0x24);                               // mov eax, [esi+0x24] (camY)
            asm.B(0x99, 0xf7, 0xf9);                               // cdq; idiv ecx
            asm.B(0x66, 0x89, 0x86, 0x62, 0x05, 0x00, 0x00);       // mov [esi+0x562], ax
            asm.Label(pfx + "no_cam");

            // 6. Rebuild right-hand command bar once surfaces (+0x544, +0x728) are initialized
            asm.B(0x83, 0xbe, 0x44, 0x05, 0x00, 0x00, 0x00);       // cmp dword [esi+0x544], 0
            asm.Je(pfx + "no_cmd");
            asm.B(0x83, 0xbe, 0x28, 0x07, 0x00, 0x00, 0x00);       // cmp dword [esi+0x728], 0
            asm.Je(pfx + "no_cmd");
            asm.B(0x8b, 0xce);                                     // mov ecx, esi
            asm.CallAbs(MainGameRebuildCommandBar);                // MainGame_RebuildCommandBar
            asm.Label(pfx + "no_cmd");

            // 7. Force full battlefield + HUD redraw
            asm.B(0xc6, 0x46, 0x09, 0x01);                         // mov byte [esi+0x09], 1

            asm.Label(pfx + "done");
            asm.B(0x61);                                           // popad
            asm.B(0xc3);                                           // ret
            return entry;
        }

        internal static void ApplyFixes_MapAiSave(
            Asm32 asm,
            PatchConfig cfg,
            uint vaPostLoadCleanup,
            uint vaStrBootSavePath,
            List<string> applied,
            List<Action> patchJobs,
            Action<string> log)
        {
            if (cfg == null) return;

            // =====================================================================
            // 1. FixSaveloadState (fix_saveload_state) — A2 / B1-3 / B2-19
            // =====================================================================
            if (cfg.FixSaveloadState)
            {
                // Helper: __fastcall int classify_save_ext(const char* path = ecx)
                // Scans path for final '.' or substring ".sav"/".msn" case-insensitively.
                // Returns eax = 1 for .sav, 2 for .msn, 0 otherwise. Preserves ebx, esi, edi, ebp.
                asm.Align(16);
                uint vaClassifyExt = asm.Label("map_classify_save_ext");
                asm.B(0x33, 0xc0);                                 // xor eax, eax (lastMatch = 0)
                asm.B(0x85, 0xc9);                                 // test ecx, ecx
                asm.Je("mce_ret");
                asm.Label("mce_loop");
                asm.B(0x8a, 0x11);                                 // mov dl, [ecx]
                asm.B(0x84, 0xd2);                                 // test dl, dl
                asm.Je("mce_ret");
                asm.B(0x80, 0xfa, 0x2e);                           // cmp dl, '.'
                asm.Jne("mce_next");
                // Check [ecx+1..3] case-insensitively
                asm.B(0x8a, 0x51, 0x01);                           // mov dl, [ecx+1]
                asm.B(0x84, 0xd2); asm.Je("mce_ret");
                asm.B(0x80, 0xca, 0x20);                           // or dl, 0x20
                asm.B(0x80, 0xfa, 0x73);                           // 's'
                asm.Je("mce_chk_sav");
                asm.B(0x80, 0xfa, 0x6d);                           // 'm'
                asm.Jne("mce_next");
                // Check "msn"
                asm.B(0x8a, 0x51, 0x02, 0x80, 0xca, 0x20, 0x80, 0xfa, 0x73);
                asm.Jne("mce_next");
                asm.B(0x8a, 0x51, 0x03, 0x80, 0xca, 0x20, 0x80, 0xfa, 0x6e);
                asm.Jne("mce_next");
                asm.B(0xb8); asm.U32(2u);                          // eax = 2 (.msn)
                asm.Jmp("mce_next");
                asm.Label("mce_chk_sav");
                asm.B(0x8a, 0x51, 0x02, 0x80, 0xca, 0x20, 0x80, 0xfa, 0x61);
                asm.Jne("mce_next");
                asm.B(0x8a, 0x51, 0x03, 0x80, 0xca, 0x20, 0x80, 0xfa, 0x76);
                asm.Jne("mce_next");
                asm.B(0xb8); asm.U32(1u);                          // eax = 1 (.sav)
                asm.Label("mce_next");
                asm.B(0x41);                                       // inc ecx
                asm.Jmp("mce_loop");
                asm.Label("mce_ret");
                asm.B(0xc3);                                       // ret

                // 1a. saveload_ext_ci (0x0041c435, 7 B): case-insensitive .SAV/.MSN check without null deref
                // CRITICAL: preserve original `mov ebx, ecx` (this = g_Map) from 0x0041c43a!
                asm.Align(16);
                uint vaExtCi = asm.Label("saveload_ext_ci");
                asm.B(0x8b, 0xd9);                                 // mov ebx, ecx (save this = g_Map)
                asm.B(0x8b, 0xcd);                                 // mov ecx, ebp (filePath)
                asm.CallAbs(vaClassifyExt);
                asm.B(0x85, 0xc0);                                 // test eax, eax
                asm.JccAbs(0x84, 0x0041c45bu);                     // je 0x0041c45b ("Not a Valid Format File.")
                asm.JmpAbs(0x0041c46au);                           // jmp 0x0041c46a (proceed to fopen)

                // 1b. saveload_preclear (0x0041c533, 7 B): destroy all old stations BEFORE MainGame_LoadSection
                // so destructor casualty increments hit old MainGame stats (immediately overwritten by Section 1)
                // instead of inflating the loaded save's casualty stats inside StationMgr_LoadSection!
                asm.Align(16);
                uint vaPreclear = asm.Label("saveload_preclear");
                asm.B(0x60);                                       // pushad
                asm.B(0x8b, 0x3d); asm.U32(GStationMgr);           // mov edi, [g_StationMgr]
                asm.B(0x85, 0xff);
                asm.Je("spc_done");
                asm.B(0x8d, 0x5f, 0x08);                           // lea ebx, [edi+8]
                asm.B(0xbd); asm.U32(4000u);                       // mov ebp, 4000
                asm.Label("spc_loop");
                asm.B(0x8b, 0x33);                                 // mov esi, [ebx]
                asm.B(0x85, 0xf6);
                asm.Je("spc_next");
                asm.B(0x8b, 0xce);                                 // mov ecx, esi
                asm.CallAbs(MasFnStationDestroyAndUnlink);            // Station_DestroyAndUnlink(esi)
                asm.B(0x56);                                       // push esi
                asm.CallAbs(FnDelete);                             // operator delete(esi)
                asm.B(0x83, 0xc4, 0x04);                           // add esp, 4
                asm.B(0xc7, 0x03, 0x00, 0x00, 0x00, 0x00);         // mov dword [ebx], 0
                asm.Label("spc_next");
                asm.B(0x83, 0xc3, 0x04);                           // add ebx, 4
                asm.B(0x4d);                                       // dec ebp
                asm.Jne("spc_loop");
                asm.Label("spc_done");
                asm.B(0x61);                                       // popad
                asm.B(0x8b, 0x84, 0x24, 0x44, 0xa9, 0x00, 0x00);   // mov eax, [esp+0xa944]
                asm.JmpAbs(0x0041c53au);

                // 1c. saveload_msn_sync (0x0041c557, 5 B): bidirectional mission-ID sync for .SAV and .MSN (any case)
                asm.Align(16);
                uint vaMsnSync = asm.Label("saveload_msn_sync");
                asm.B(0x8b, 0xcd);                                 // mov ecx, ebp (filePath)
                asm.CallAbs(vaClassifyExt);
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);             // mov ecx, [g_MainGame]
                asm.B(0x85, 0xc9);
                asm.JccAbs(0x84, 0x0041c59au);
                asm.B(0x83, 0xf8, 0x02);                           // cmp eax, 2 (.msn)
                asm.Je("sms_is_msn");
                // .SAV load: sync global g_CurMission = MainGame->curMission (+0x28)
                asm.B(0x8a, 0x41, 0x28);                           // mov al, [ecx+0x28]
                asm.B(0xa2); asm.U32(GCurMission);                 // mov [g_CurMission], al
                asm.JmpAbs(0x0041c59au);

                asm.Label("sms_is_msn");
                // Campaign mode == 1: g_CurMission is authoritative (including 2.msn / 14.msn whose s1+8 is 0)
                asm.B(0x80, 0x79, 0x08, 0x01);                     // cmp byte [ecx+0x08], 1
                asm.Jne("sms_msn_mode2");
                asm.B(0xa0); asm.U32(GCurMission);                 // mov al, [g_CurMission]
                asm.B(0x88, 0x41, 0x28);                           // mov [ecx+0x28], al
                asm.JmpAbs(0x0041c59au);

                asm.Label("sms_msn_mode2");
                // P-MAP-01: Direct .MSN load in mode != 1 — parse basename digit stem FIRST
                // (e.g. "cd_data\\2.msn" -> 2, "14.MSN" -> 14) so stale g_CurMission never hijacks 2.msn/14.msn!
                // Fall back to non-zero g_CurMission, else non-zero MainGame+0x28 only if stem has no digits.
                asm.B(0x56, 0x53);                                 // push esi, ebx
                asm.B(0x8b, 0xf5);                                 // mov esi, ebp (filePath)
                asm.B(0x8b, 0xde);                                 // mov ebx, esi (basename start)
                asm.Label("sms_find_base");
                asm.B(0x8a, 0x06);                                 // mov al, [esi]
                asm.B(0x84, 0xc0); asm.Je("sms_parse_go");
                asm.B(0x3c, 0x5c); asm.Je("sms_set_base");         // '\\'
                asm.B(0x3c, 0x2f); asm.Je("sms_set_base");         // '/'
                asm.B(0x3c, 0x3a); asm.Je("sms_set_base");         // ':'
                asm.B(0x46);
                asm.Jmp("sms_find_base");
                asm.Label("sms_set_base");
                asm.B(0x46);
                asm.B(0x8b, 0xde);                                 // ebx = char after slash
                asm.Jmp("sms_find_base");

                asm.Label("sms_parse_go");
                asm.B(0x33, 0xc0, 0x33, 0xd2);                     // eax = val = 0, edx = hasDigit = 0
                asm.Label("sms_dig_loop");
                asm.B(0x8a, 0x33);                                 // mov dh, [ebx]
                asm.B(0x80, 0xfe, 0x2e);                           // cmp dh, '.'
                asm.Je("sms_dig_end");
                asm.B(0x80, 0xee, 0x30);                           // sub dh, '0'
                asm.B(0x80, 0xfe, 0x09);                           // cmp dh, 9
                asm.Ja("sms_fallback");
                asm.B(0x6b, 0xc0, 0x0a);                           // imul eax, eax, 10
                asm.B(0x0f, 0xb6, 0xf6);                           // movzx esi, dh
                asm.B(0x03, 0xc6);                                 // add eax, esi
                asm.B(0xb2, 0x01);                                 // dl = 1
                asm.B(0x43);                                       // inc ebx
                asm.B(0x83, 0xf8, 0x63);                           // cmp eax, 99
                asm.Jbe("sms_dig_loop");
                asm.Jmp("sms_fallback");
                asm.Label("sms_dig_end");
                asm.B(0x84, 0xd2);
                asm.Je("sms_fallback");
                asm.B(0x88, 0x41, 0x28);                           // MainGame->curMission = al
                asm.B(0xa2); asm.U32(GCurMission);                 // g_CurMission = al
                asm.B(0x5b, 0x5e);                                 // pop ebx, esi
                asm.JmpAbs(0x0041c59au);

                asm.Label("sms_fallback");
                asm.B(0x5b, 0x5e);                                 // pop ebx, esi
                asm.B(0xa0); asm.U32(GCurMission);
                asm.B(0x84, 0xc0);
                asm.Je("sms_try_s1");
                asm.B(0x88, 0x41, 0x28);
                asm.JmpAbs(0x0041c59au);
                asm.Label("sms_try_s1");
                asm.B(0x8a, 0x41, 0x28);
                asm.B(0x84, 0xc0);
                asm.Je("sms_fb_done");
                asm.B(0xa2); asm.U32(GCurMission);
                asm.Label("sms_fb_done");
                asm.JmpAbs(0x0041c59au);

                // 1d. gload_post_sync (0x00411a73, 12 B): run post_load_cleanup after MainGame_Gload_WndProc load
                asm.Align(16);
                uint vaGloadSync = asm.Label("gload_post_sync");
                asm.B(0x8b, 0x94, 0x24, 0x2c, 0x01, 0x00, 0x00);   // mov edx, [esp+0x12c] (MainGame*)
                asm.B(0x89, 0x5a, 0x1c);                           // mov [edx+0x1c], ebx (0)
                if (vaPostLoadCleanup != 0u)
                {
                    asm.CallAbs(vaPostLoadCleanup);
                }
                asm.JmpAbs(0x00411aa7u);

                // 1e. gload_keep_err (0x00411a7f, 19 B inline): jump to 0x00411a92 without wiping SaveFile_Load's error text
                byte[] gloadKeepErrBytes = new byte[19];
                gloadKeepErrBytes[0] = 0xeb;
                gloadKeepErrBytes[1] = 0x11;
                for (int i = 2; i < 19; i++) gloadKeepErrBytes[i] = 0x90;

                // 1f. MAP-04: vic_fail_nofall (0x0041348f, 7 B): after GFAIL popup + ResFile_Close,
                // jump straight to epilogue (0x0041354d) instead of falling through to Mission 0 GVICTORY!
                asm.Align(16);
                uint vaVicNoFall = asm.Label("vic_fail_nofall");
                asm.CallAbs(MasFnResFileClose);
                asm.JmpAbs(0x0041354du);

                // 1g. MAP-22c: loadsec_pl_clamp (0x00412eea, 7 B): clamp MainGame->localPlayerId (+0x29) < 8
                asm.Align(16);
                uint vaLoadSecPl = asm.Label("loadsec_pl_clamp");
                asm.B(0x0f, 0xb6, 0x45, 0x29);                     // movzx eax, byte [ebp+0x29]
                asm.B(0x3c, 0x08);                                 // cmp al, 8
                asm.Jb("lsp_ok");
                asm.B(0x33, 0xc0);                                 // xor eax, eax
                asm.B(0x88, 0x45, 0x29);                           // mov [ebp+0x29], al
                asm.Label("lsp_ok");
                asm.B(0x5e);                                       // pop esi
                asm.B(0x8d, 0x0c, 0x80);                           // lea ecx, [eax+eax*4]
                asm.JmpAbs(0x00412ef1u);

                // 1h. MAP-19: save_bm_parent0_cnt (0x00419d45, 6 B) & save_bm_parent0_wr (0x00419da4, 11 B):
                // filter parentId == 0 consistently with AI_AssignBaseGroupId in both count and write passes
                asm.Align(16);
                uint vaSaveBmCnt = asm.Label("save_bm_parent0_cnt");
                asm.B(0x8b, 0x01);                                 // mov eax, [ecx]
                asm.B(0x85, 0xc0);                                 // test eax, eax
                asm.JccAbs(0x84, 0x00419d6bu);
                asm.B(0x83, 0x78, 0x04, 0x00);                     // cmp dword [eax+4], 0 (parentId)
                asm.JccAbs(0x85, 0x00419d6bu);
                asm.JmpAbs(0x00419d4bu);

                asm.Align(16);
                uint vaSaveBmWr = asm.Label("save_bm_parent0_wr");
                asm.B(0x8b, 0x1c, 0x11);                           // mov ebx, [ecx+edx]
                asm.B(0x85, 0xdb);                                 // test ebx, ebx
                asm.JccAbs(0x84, 0x0041a1dbu);
                asm.B(0x83, 0x7b, 0x04, 0x00);                     // cmp dword [ebx+4], 0 (parentId)
                asm.JccAbs(0x85, 0x0041a1dbu);
                asm.JmpAbs(0x00419dafu);

                // 1i. MAP-22b: simtick_flc_null (0x0040ab21, 11 B): guard FLC_NextFrame when FLC_Open returned NULL
                asm.Align(16);
                uint vaSimFlcNull = asm.Label("simtick_flc_null");
                asm.B(0x8b, 0x8d, 0x70, 0x06, 0x00, 0x00);         // mov ecx, [ebp+0x670]
                asm.B(0x85, 0xc9);                                 // test ecx, ecx
                asm.Je("sfn_skip");
                asm.CallAbs(MasFnFlcNextFrame);
                asm.Label("sfn_skip");
                asm.JmpAbs(0x0040ab2cu);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("saveload_ext_ci"), MakeJmpPatch(0x0041c435u, vaExtCi, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("saveload_preclear"), MakeJmpPatch(0x0041c533u, vaPreclear, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("saveload_msn_sync"), MakeJmpPatch(0x0041c557u, vaMsnSync, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("gload_post_sync"), MakeJmpPatch(0x00411a73u, vaGloadSync, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("gload_keep_err"), gloadKeepErrBytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("vic_fail_nofall"), MakeJmpPatch(0x0041348fu, vaVicNoFall, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("loadsec_pl_clamp"), MakeJmpPatch(0x00412eeau, vaLoadSecPl, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("save_bm_parent0_cnt"), MakeJmpPatch(0x00419d45u, vaSaveBmCnt, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("save_bm_parent0_wr"), MakeJmpPatch(0x00419da4u, vaSaveBmWr, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("simtick_flc_null"), MakeJmpPatch(0x0040ab21u, vaSimFlcNull, 11), log)) ok++;
                    if (ok == 10) applied.Add("fix_saveload_state(10/10)");
                    else log("WARN: fix_saveload_state partial=" + ok + "/10");
                });
            }

            // =====================================================================
            // 2. FixMinimapScanline (fix_minimap_scanline) — B1-1
            // =====================================================================
            if (cfg.FixMinimapScanline)
            {
                // 2a. minimap_ctor_zero (0x00409545, 7 B): zero MainGame+0x566..0x56b in MainGame_Ctor
                // CRITICAL: preserve eax (0x66666667 magic multiplier used at 0x0040954f)!
                asm.Align(16);
                uint vaMmCtor = asm.Label("minimap_ctor_zero");
                asm.B(0x66, 0x89, 0x96, 0x60, 0x05, 0x00, 0x00);   // mov [esi+0x560], dx
                asm.B(0x66, 0xc7, 0x86, 0x66, 0x05, 0x00, 0x00, 0x00, 0x00);             // word [esi+0x566] = 0
                asm.B(0xc7, 0x86, 0x68, 0x05, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);       // dword [esi+0x568] = 0
                asm.JmpAbs(0x0040954cu);

                // 2b. minimap_scan_guard (0x00416bf3, 7 B): bounds-guard scanline row ax < 120 (0x78) and self-heal to 0
                asm.Align(16);
                uint vaMmScan = asm.Label("minimap_scan_guard");
                asm.B(0x66, 0x8b, 0x81, 0x6a, 0x05, 0x00, 0x00);   // mov ax, [ecx+0x56a]
                asm.B(0x66, 0x3d, 0x78, 0x00);                     // cmp ax, 0x0078
                asm.Jb("mms_ok");
                asm.B(0x33, 0xc0);                                 // xor eax, eax
                asm.B(0x66, 0x89, 0x81, 0x6a, 0x05, 0x00, 0x00);   // mov [ecx+0x56a], ax
                asm.Label("mms_ok");
                asm.JmpAbs(0x00416bfau);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("minimap_ctor_zero"), MakeJmpPatch(0x00409545u, vaMmCtor, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_scan_guard"), MakeJmpPatch(0x00416bf3u, vaMmScan, 7), log)) ok++;
                    if (ok == 2) applied.Add("fix_minimap_scanline(2/2)");
                    else log("WARN: fix_minimap_scanline partial=" + ok + "/2");
                });
            }

            // =====================================================================
            // 3. FixFileBounds (fix_file_bounds) — B2-18
            // =====================================================================
            if (cfg.FixFileBounds)
            {
                asm.Align(4);
                uint vaDummyFread = asm.AddDataBytes(new byte[4]);

                // 3a. 7 error-path fclose sites across 4 readers (Help_PeekSavePreview, AI_LoadDesignBlueMap, Base_LoadBE, SaveFile_Load)
                asm.Align(16);
                uint vaPeekFc1 = asm.Label("file_peek_fclose1");
                asm.B(0x55); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x68, 0x9c, 0x48, 0x45, 0x00);
                asm.JmpAbs(0x00408821u);

                asm.Align(16);
                uint vaPeekFc2 = asm.Label("file_peek_fclose2");
                asm.B(0x55); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x68, 0x84, 0x48, 0x45, 0x00);
                asm.JmpAbs(0x0040884au);

                asm.Align(16);
                uint vaAiBlueFc1 = asm.Label("file_aiblue_fclose1");
                asm.B(0x56); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.JmpAbs(0x0041a425u);

                asm.Align(16);
                uint vaAiBlueFc2 = asm.Label("file_aiblue_fclose2");
                asm.B(0x56); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.JmpAbs(0x0041a44du);

                asm.Align(16);
                uint vaLoadBeFc = asm.Label("file_loadbe_fclose");
                asm.B(0x57); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x32, 0xc0, 0x5f, 0x5e, 0x5d, 0x5b);
                asm.JmpAbs(0x0041bf5du);

                asm.Align(16);
                uint vaLoadFc1 = asm.Label("file_load_fclose1");
                asm.B(0x57); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.JmpAbs(0x0041c4f0u);

                asm.Align(16);
                uint vaLoadFc2 = asm.Label("file_load_fclose2");
                asm.B(0x57); asm.CallAbs(MasFnFclose); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.JmpAbs(0x0041c518u);

                // 3b. 3 bkCount upper-bound caps
                // Help_PeekSavePreview (0x004088aa, 10 B): cap local stack mask loop [esp+0x10] <= 256 (0x0100)
                asm.Align(16);
                uint vaPeekBk = asm.Label("file_peek_bkcap");
                asm.B(0x33, 0xf6);                                 // xor esi, esi
                asm.B(0x83, 0xc4, 0x10);                           // add esp, 0x10
                asm.B(0x66, 0x81, 0x7c, 0x24, 0x10, 0x00, 0x01);   // cmp word [esp+0x10], 0x0100
                asm.Jbe("fpb_ok");
                asm.B(0x66, 0xc7, 0x44, 0x24, 0x10, 0x00, 0x01);   // mov word [esp+0x10], 0x0100
                asm.Label("fpb_ok");
                asm.B(0x66, 0x39, 0x74, 0x24, 0x10);               // cmp [esp+0x10], si
                asm.JmpAbs(0x004088b4u);

                // StationMgr_LoadSection (0x004250bc, 8 B): guard bx < word [edi] (*g_StationMgr == 255);
                // consume excess bytes via fread(vaDummyFread, 1, 1, ebp) so FILE* stream position stays aligned!
                asm.Align(16);
                uint vaStBk = asm.Label("file_stmgr_bkcap");
                asm.B(0x66, 0x3b, 0x1f);                           // cmp bx, [edi]
                asm.Jb("fsb_in");
                asm.B(0x55, 0x6a, 0x01, 0x6a, 0x01);               // push ebp; push 1; push 1
                asm.B(0x68); asm.U32(vaDummyFread);                // push vaDummyFread
                asm.CallAbs(MasFnFread);
                asm.B(0x83, 0xc4, 0x10);                           // add esp, 0x10
                asm.B(0x43);                                       // inc ebx
                asm.JmpAbs(0x00425123u);
                asm.Label("fsb_in");
                asm.B(0x8b, 0xc3, 0x55);                           // mov eax, ebx; push ebp
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);               // and eax, 0xffff
                asm.JmpAbs(0x004250c4u);

                // ThingMgr_LoadSection (0x0043389c, 10 B): guard si < word [ebp] (*g_ThingMgr == 50);
                // consume excess bytes via fread(vaDummyFread, 1, 1, edi) to keep FILE* aligned!
                asm.Align(16);
                uint vaThBk = asm.Label("file_thmgr_bkcap");
                asm.B(0x66, 0x3b, 0x75, 0x00);                     // cmp si, [ebp]
                asm.Jb("ftb_in");
                asm.B(0x57, 0x6a, 0x01, 0x6a, 0x01);               // push edi; push 1; push 1
                asm.B(0x68); asm.U32(vaDummyFread);                // push vaDummyFread
                asm.CallAbs(MasFnFread);
                asm.B(0x83, 0xc4, 0x10);                           // add esp, 0x10
                asm.JmpAbs(0x004338bau);
                asm.Label("ftb_in");
                asm.B(0x8b, 0x4d, 0x04, 0x8b, 0xc6);               // mov ecx, [ebp+4]; mov eax, esi
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);               // and eax, 0xffff
                asm.JmpAbs(0x004338a6u);

                // 3c. MainGame_LoadPlayerBlueMaps (0x00413107 & 0x00413168, 6 B each):
                // memset(eax, 0xff, count) right after FnNew(count) while keeping the vanilla 1-byte fread;
                // MAP-22a: if FnNew returned NULL, store 0 and skip fread(NULL, ...) completely!
                asm.Align(16);
                uint vaBmInit1 = asm.Label("file_bluemap_init1");
                asm.B(0x59);                                       // pop ecx (count arg of FnNew)
                asm.B(0x85, 0xc0); asm.Jne("fbi1_nonnull");
                asm.B(0x8b, 0x4e, 0x12);                           // mov ecx, [esi+0x12]
                asm.B(0x89, 0x44, 0x0f, 0x04);                     // mov [edi+ecx+4], eax (0)
                asm.JmpAbs(0x00413126u);                           // skip fread(NULL, ...)
                asm.Label("fbi1_nonnull");
                asm.B(0x85, 0xc9); asm.Je("fbi1_done");
                asm.B(0x57, 0x50);                                 // push edi; push eax
                asm.B(0x8b, 0xf8);                                 // mov edi, eax
                asm.B(0xb0, 0xff, 0xfc, 0xf3, 0xaa);               // mov al, 0xff; cld; rep stosb
                asm.B(0x58, 0x5f);                                 // pop eax; pop edi
                asm.Label("fbi1_done");
                asm.B(0x8b, 0x4e, 0x12);                           // mov ecx, [esi+0x12]
                asm.JmpAbs(0x0041310du);

                asm.Align(16);
                uint vaBmInit2 = asm.Label("file_bluemap_init2");
                asm.B(0x59);                                       // pop ecx (count arg of FnNew)
                asm.B(0x85, 0xc0); asm.Jne("fbi2_nonnull");
                asm.B(0x8b, 0x4e, 0x12);                           // mov ecx, [esi+0x12]
                asm.B(0x89, 0x44, 0x0f, 0x0c);                     // mov [edi+ecx+0x0c], eax (0)
                asm.JmpAbs(0x00413187u);                           // skip fread(NULL, ...)
                asm.Label("fbi2_nonnull");
                asm.B(0x85, 0xc9); asm.Je("fbi2_done");
                asm.B(0x57, 0x50);
                asm.B(0x8b, 0xf8);
                asm.B(0xb0, 0xff, 0xfc, 0xf3, 0xaa);
                asm.B(0x58, 0x5f);
                asm.Label("fbi2_done");
                asm.B(0x8b, 0x4e, 0x12);                           // mov ecx, [esi+0x12]
                asm.JmpAbs(0x0041316eu);

                // 3d. SaveFile_Save (0x0041c193, 5 B): zero full 0xa948-byte stack header ([esp+0x28..0xa96f])
                // before writing magic/preview/offsets so uninitialized stack memory never leaks to disk.
                asm.Align(16);
                uint vaSaveHdrZero = asm.Label("file_save_hdr_zero");
                asm.B(0x8d, 0x7c, 0x24, 0x28);                     // lea edi, [esp+0x28]
                asm.B(0xb9); asm.U32(0x2a52u);                     // mov ecx, 0xa948 / 4
                asm.B(0x33, 0xc0, 0xfc, 0xf3, 0xab);               // xor eax, eax; cld; rep stosd
                asm.B(0xbf, 0xa0, 0x43, 0x45, 0x00);               // mov edi, 0x004543a0
                asm.JmpAbs(0x0041c198u);

                // 3e. MAP-17: file_save_bm_noptr (0x00412f39, 14 B): copy 0x18 B header to scratch buf,
                // +0x14 is a presence flag on disk. MainGame_LoadPlayerBlueMaps reads
                // the following grid iff this DWORD is nonzero. Never store the heap
                // address and never clear a populated slot (it shifts later players).
                asm.Align(4);
                uint vaBmHdrScratch = asm.AddDataBytes(new byte[24]);
                asm.Align(16);
                uint vaSaveBmNoPtr = asm.Label("file_save_bm_noptr");
                asm.B(0x56, 0x57);                                 // push esi, edi
                asm.B(0x8d, 0x76, 0xfe);                           // lea esi, [esi-2]
                asm.B(0xbf); asm.U32(vaBmHdrScratch);
                asm.B(0xb9); asm.U32(6u);                          // 6 dwords = 24 B
                asm.B(0xfc, 0xf3, 0xa5);                           // cld; rep movsd
                asm.B(0x5f, 0x5e);                                 // pop edi, esi
                asm.B(0x83, 0x3d); asm.U32(vaBmHdrScratch + 0x14u); asm.B(0x00);
                asm.Je("save_bm_empty");
                asm.B(0xc7, 0x05); asm.U32(vaBmHdrScratch + 0x14u); asm.U32(1u);
                asm.Label("save_bm_empty");
                asm.B(0x53, 0x6a, 0x01, 0x6a, 0x18);               // push fp; push 1; push 0x18
                asm.B(0x68); asm.U32(vaBmHdrScratch);
                asm.CallAbs(MasFnFwrite);
                asm.JmpAbs(0x00412f47u);

                // 3f. MAP-06 residual: StationMgr_LoadSection & ThingMgr_LoadSection malloc null guard + duplicate ID free
                asm.Align(16);
                uint vaStAllocChk = asm.Label("file_stmgr_alloc_chk");
                asm.B(0x68, 0xe0, 0x01, 0x00, 0x00);
                asm.CallAbs(FnNew);
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x85, 0x004251b3u);
                asm.B(0x83, 0xc4, 0x04);
                asm.JmpAbs(0x004251dbu);                           // Error_LogAndExit cleanly on OOM

                asm.Align(16);
                uint vaStDupChk = asm.Label("file_stmgr_dup_chk");
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);               // and eax, 0xffff (1..4000)
                asm.B(0x8b, 0x4c, 0x87, 0x04);                     // mov ecx, [edi+eax*4+4]
                asm.B(0x85, 0xc9);
                asm.Je("fsdc_store");
                asm.B(0x50, 0x51);                                 // push id; push oldPtr
                asm.CallAbs(MasFnStationDestroyAndUnlink);         // ecx = oldPtr
                asm.CallAbs(FnDelete);                             // oldPtr still on top of stack
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x58);                                       // pop id
                asm.Label("fsdc_store");
                asm.B(0x89, 0x74, 0x87, 0x04);                     // mov [edi+eax*4+4], esi
                asm.JmpAbs(0x004251edu);

                asm.Align(16);
                uint vaThAllocChk = asm.Label("file_thmgr_alloc_chk");
                asm.B(0x6a, 0x58);
                asm.CallAbs(FnNew);
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x85, 0x0043390cu);
                asm.B(0x83, 0xc4, 0x04);
                asm.JmpAbs(0x00433934u);                           // Error_LogAndExit cleanly on OOM

                asm.Align(16);
                uint vaThDupChk = asm.Label("file_thmgr_dup_chk");
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);               // and eax, 0xffff (1..10000)
                asm.B(0x8b, 0x4c, 0x85, 0x04);                     // mov ecx, [ebp+eax*4+4]
                asm.B(0x85, 0xc9);
                asm.Je("ftdc_store");
                asm.B(0x50, 0x51);                                 // push id; push oldPtr
                asm.CallAbs(MasFnThingDelete);                     // ecx = oldPtr
                asm.CallAbs(FnDelete);
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x58);
                asm.Label("ftdc_store");
                asm.B(0x89, 0x74, 0x85, 0x04);                     // mov [ebp+eax*4+4], esi
                asm.JmpAbs(0x00433946u);

                // 3g. MAP-15 residual: Base_LoadBE header fread check, baseStationType/0x10000/gridSize<=100 check, cell fread/type check
                asm.Align(16);
                uint vaLoadBeFail = asm.Label("loadbe_close_ret0");
                asm.B(0xff, 0x74, 0x24, 0x14);                     // push local_34 (FILE*)
                asm.CallAbs(MasFnFclose);
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x32, 0xc0, 0x5f, 0x5e, 0x5d, 0x5b, 0x83, 0xc4, 0x38, 0xc2, 0x10, 0x00);

                asm.Align(16);
                uint vaLoadBeHdrChk = asm.Label("loadbe_hdr_chk");
                asm.B(0x57, 0x6a, 0x01);                           // push fp; push 1
                asm.B(0x8d, 0x44, 0x24, 0x2c);                     // lea eax, [esp+0x2c] (local_24)
                asm.B(0x6a, 0x22, 0x50);                           // push 0x22; push eax
                asm.CallAbs(MasFnFread);
                asm.B(0x83, 0xc4, 0x10);
                asm.B(0x83, 0xf8, 0x01);
                asm.Jne("loadbe_close_ret0");
                asm.JmpAbs(0x0041bf1du);

                asm.Align(16);
                uint vaLoadBeTypeChk = asm.Label("loadbe_type_chk");
                asm.B(0xa1); asm.U32(GStationMgr);
                asm.B(0x85, 0xc0); asm.Je("loadbe_close_ret0");
                asm.B(0x0f, 0xb6, 0x4c, 0x24, 0x44);               // movzx ecx, byte [esp+0x44] (local_4)
                asm.B(0x0f, 0xb7, 0x10);                           // movzx edx, word [eax] (*g_StationMgr)
                asm.B(0x3b, 0xca); asm.Jae("loadbe_close_ret0");
                asm.B(0x69, 0xc9, 0xe8, 0x00, 0x00, 0x00);         // ecx = typeId * 0xe8
                asm.B(0x03, 0x48, 0x04);                           // ecx = &Stationbk[typeId]
                asm.B(0xf7, 0x41, 0x04, 0x00, 0x00, 0x01, 0x00);   // flags1 & 0x10000
                asm.Je("loadbe_close_ret0");
                asm.B(0x66, 0x83, 0x79, 0x48, 0x64);               // gridSize <= 100
                asm.Ja("loadbe_close_ret0");
                asm.B(0x8b, 0x44, 0x24, 0x50);
                asm.B(0x8b, 0x4c, 0x24, 0x4c);
                asm.B(0x8b, 0x54, 0x24, 0x54);
                asm.JmpAbs(0x0041bf6fu);

                asm.Align(16);
                uint vaLoadBeRd1 = asm.Label("loadbe_rd1_chk");
                asm.CallAbs(MasFnFread);
                asm.B(0x83, 0xc4, 0x10);
                asm.B(0x83, 0xf8, 0x01);
                asm.Jne("loadbe_close_ret0");
                asm.B(0x0f, 0xb7, 0x44, 0x24, 0x18);               // local_30
                asm.B(0x66, 0x83, 0xf8, 0x02);
                asm.Jb("lbr1_ok");
                asm.B(0x83, 0xe8, 0x02);
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x66, 0x3b, 0x01);
                asm.Jb("lbr1_ok");
                asm.B(0x66, 0xc7, 0x44, 0x24, 0x18, 0x00, 0x00);   // invalidate OOB typeId
                asm.Label("lbr1_ok");
                asm.B(0x8b, 0x4c, 0x24, 0x14);                     // reload fp matching orig 0x0041bfed
                asm.JmpAbs(0x0041bff4u);

                asm.Align(16);
                uint vaLoadBeRd2 = asm.Label("loadbe_rd2_chk");
                asm.CallAbs(MasFnFread);
                asm.B(0x83, 0xc4, 0x10);
                asm.B(0x83, 0xf8, 0x01);
                asm.Jne("loadbe_close_ret0");
                asm.B(0x0f, 0xb7, 0x44, 0x24, 0x1c);               // local_2c
                asm.B(0x66, 0x83, 0xf8, 0x02);
                asm.Jb("lbr2_ok");
                asm.B(0x83, 0xe8, 0x02);
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x66, 0x3b, 0x01);
                asm.Jb("lbr2_ok");
                asm.B(0x66, 0xc7, 0x44, 0x24, 0x1c, 0x00, 0x00);   // invalidate OOB typeId
                asm.Label("lbr2_ok");
                asm.B(0x8b, 0x44, 0x24, 0x18);                     // reload local_30 matching orig 0x0041c003
                asm.JmpAbs(0x0041c00au);

                // 3h. MAP-22h: map_ground_bmp_cap (0x00416383, 5 B): bound MapMgr+0x08 (13 B) to <= 8 chars before appending ".BMP\0"
                asm.Align(16);
                uint vaGroundBmpCap = asm.Label("map_ground_bmp_cap");
                asm.B(0x8b, 0xf3);                                 // esi = ebx (MapMgr+0x08)
                asm.B(0x33, 0xc9);                                 // ecx = len = 0
                asm.Label("mgb_scan");
                asm.B(0x83, 0xf9, 0x08); asm.Jae("mgb_append");    // cap at 8 chars (8 + 4 + 1 = 13 B!)
                asm.B(0x80, 0x3c, 0x0e, 0x00); asm.Je("mgb_append");
                asm.B(0x41);
                asm.Jmp("mgb_scan");
                asm.Label("mgb_append");
                asm.B(0xc7, 0x04, 0x0e, 0x2e, 0x42, 0x4d, 0x50);   // ".BMP"
                asm.B(0xc6, 0x44, 0x0e, 0x04, 0x00);               // '\0'
                asm.JmpAbs(0x004163abu);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("file_peek_fclose1"), MakeJmpPatch(0x0040881cu, vaPeekFc1, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_peek_fclose2"), MakeJmpPatch(0x00408845u, vaPeekFc2, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_aiblue_fclose1"), MakeJmpPatch(0x0041a41fu, vaAiBlueFc1, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_aiblue_fclose2"), MakeJmpPatch(0x0041a447u, vaAiBlueFc2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_loadbe_fclose"), MakeJmpPatch(0x0041bf57u, vaLoadBeFc, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_load_fclose1"), MakeJmpPatch(0x0041c4eau, vaLoadFc1, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_load_fclose2"), MakeJmpPatch(0x0041c512u, vaLoadFc2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_peek_bkcap"), MakeJmpPatch(0x004088aau, vaPeekBk, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_stmgr_bkcap"), MakeJmpPatch(0x004250bcu, vaStBk, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_thmgr_bkcap"), MakeJmpPatch(0x0043389cu, vaThBk, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_bluemap_init1"), MakeJmpPatch(0x00413107u, vaBmInit1, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_bluemap_init2"), MakeJmpPatch(0x00413168u, vaBmInit2, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_save_hdr_zero"), MakeJmpPatch(0x0041c193u, vaSaveHdrZero, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_save_bm_noptr"), MakeJmpPatch(0x00412f39u, vaSaveBmNoPtr, 14), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_stmgr_alloc_chk"), MakeJmpPatch(0x004251a9u, vaStAllocChk, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_stmgr_dup_chk"), MakeJmpPatch(0x004251d0u, vaStDupChk, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_thmgr_alloc_chk"), MakeJmpPatch(0x00433905u, vaThAllocChk, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("file_thmgr_dup_chk"), MakeJmpPatch(0x00433929u, vaThDupChk, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("loadbe_hdr_chk"), MakeJmpPatch(0x0041bf0bu, vaLoadBeHdrChk, 18), log)) ok++;
                    if (VerifyAndWrite(GetSig("loadbe_type_chk"), MakeJmpPatch(0x0041bf63u, vaLoadBeTypeChk, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("loadbe_rd1_chk"), MakeJmpPatch(0x0041bfe8u, vaLoadBeRd1, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("loadbe_rd2_chk"), MakeJmpPatch(0x0041bffeu, vaLoadBeRd2, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("map_ground_bmp_cap"), MakeJmpPatch(0x00416383u, vaGroundBmpCap, 5), log)) ok++;
                    if (ok == 23) applied.Add("fix_file_bounds(23/23)");
                    else log("WARN: fix_file_bounds partial=" + ok + "/23");
                });
            }

            // =====================================================================
            // 4. FixAiTactics (fix_ai_tactics) — B2-4
            // =====================================================================
            if (cfg.FixAiTactics)
            {
                asm.Align(4);
                uint vaAiOutGx = asm.AddDataBytes(new byte[4]);
                uint vaAiOutGy = asm.AddDataBytes(new byte[4]);
                uint vaAiNthSlot = asm.AddDataBytes(new byte[4]);
                uint vaAiHasBot = asm.AddDataBytes(new byte[4]);

                // 4a. ai_reconcile_turret (0x004153ad, 6 B): skip buildings (0x01) & immobile turrets (0x400000)
                // when matching idle mobile ship in AI_ReconcileBlueprint (preserve eax = upper Station*!).
                asm.Align(16);
                uint vaAiRecTurret = asm.Label("ai_reconcile_turret");
                asm.B(0x81, 0xe2, 0xff, 0x00, 0x00, 0x00);         // and edx, 0xff
                asm.B(0x50, 0x51);                                 // push eax; push ecx
                asm.B(0x69, 0xc2, 0xe8, 0x00, 0x00, 0x00);         // imul eax, edx, 0xe8
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x8b, 0x49, 0x04);                           // ecx = Stationbk
                asm.B(0xf7, 0x44, 0x01, 0x04, 0x01, 0x00, 0x40, 0x00); // test dword [ecx+eax+4], 0x00400001
                asm.B(0x59, 0x58);                                 // pop ecx; pop eax
                asm.JccAbs(0x85, 0x004153beu);                     // jnz 0x004153be (skip turret/building)
                asm.JmpAbs(0x004153b3u);

                // 4b. ai_starport_built (0x0041517b, 8 B) & ai_starport_filter (0x00415183, 12 B):
                // require Starport (edi) to be completed (word [+0x13c] >= 100 && byte [+0x140] == 0)
                // and only queue mobile ships ((flags1 & 0x00400001) == 0 && (flags1 & 0x0c) != 0).
                asm.Align(16);
                uint vaAiSpBuilt = asm.Label("ai_starport_built");
                asm.B(0x66, 0x83, 0xbf, 0x3c, 0x01, 0x00, 0x00, 0x64); // cmp word [edi+0x13c], 100
                asm.JccAbs(0x82, 0x00415219u);                         // jb 0x00415219
                asm.B(0x80, 0xbf, 0x40, 0x01, 0x00, 0x00, 0x00);       // cmp byte [edi+0x140], 0
                asm.JccAbs(0x85, 0x00415219u);                         // jne 0x00415219
                asm.B(0x32, 0xdb, 0x33, 0xf6, 0x33, 0xd2, 0x33, 0xed); // xor bl,bl; xor esi,esi; xor edx,edx; xor ebp,ebp
                asm.JmpAbs(0x00415183u);

                asm.Align(16);
                uint vaAiSpFilter = asm.Label("ai_starport_filter");
                asm.B(0xa1); asm.U32(GStationMgr);
                asm.B(0x8b, 0x48, 0x04);                               // ecx = Stationbk
                asm.B(0x80, 0x3c, 0x29, 0x00);                         // cmp byte [ecx+ebp], 0
                asm.JccAbs(0x84, 0x004151fbu);                         // je 0x004151fb
                asm.B(0xf7, 0x44, 0x29, 0x04, 0x01, 0x00, 0x40, 0x00); // test dword [ecx+ebp+4], 0x00400001
                asm.JccAbs(0x85, 0x004151fbu);                         // jnz 0x004151fb (building or turret)
                asm.B(0xf6, 0x44, 0x29, 0x04, 0x0c);                   // test byte [ecx+ebp+4], 0x0c (air/ground mobile)
                asm.JccAbs(0x84, 0x004151fbu);                         // jz 0x004151fb
                asm.JmpAbs(0x00415191u);

                // 4c. ai_id10_phase1 (0x004139c8, 11 B) & ai_id10_loadbe (0x0041c040, 8 B):
                // subtract 20px (half tile) from worldY for ID 10 Missile Base (centerY=160 -> raw bl==12 / 0x0c)
                // so WorldToGrid((centerY - 20)/40) lands on the true blueprint row instead of +1 row south!
                asm.Align(16);
                uint vaAiId10P1 = asm.Label("ai_id10_phase1");
                asm.B(0x8b, 0x44, 0x24, 0x14);                     // mov eax, [esp+0x14] (worldY)
                asm.B(0x8b, 0x4c, 0x24, 0x18);                     // mov ecx, [esp+0x18] (worldX)
                asm.B(0x80, 0xeb, 0x02);                           // sub bl, 2
                asm.B(0x80, 0xfb, 0x0a);                           // cmp bl, 10 (Missile Base)
                asm.Jne("id10_p1_done");
                asm.B(0x83, 0xe8, 0x14);                           // sub eax, 20
                asm.B(0x89, 0x44, 0x24, 0x14);                     // mov [esp+0x14], eax
                asm.Label("id10_p1_done");
                asm.JmpAbs(0x004139d3u);

                asm.Align(16);
                uint vaAiId10Be = asm.Label("ai_id10_loadbe");
                asm.B(0x8b, 0x54, 0x24, 0x58);                     // mov edx, [esp+0x58] (worldY)
                asm.B(0x8b, 0x44, 0x24, 0x10);                     // mov eax, [esp+0x10] (worldX)
                asm.B(0x80, 0x7c, 0x24, 0x18, 0x0c);               // cmp byte [esp+0x18], 12 (raw encoded ID 10+2)
                asm.Jne("id10_be_done");
                asm.B(0x83, 0xea, 0x14);                           // sub edx, 20
                asm.Label("id10_be_done");
                asm.JmpAbs(0x0041c048u);

                // 4d. ai_assault_board (0x0041498e, 6 B): break flagship obstacle deadlock & multi-slot idle bot boarding
                // Stack at 0x0041498e: edi=MainGame*, ebx=edi+curAI*0x2d8, [esp+0x14]=moveX, [esp+0x18]=moveY,
                // [esp+0x1c]=flagship*, byte [esp+0x28]=curAI, [esp+0x2c]=target*.
                asm.Align(16);
                uint vaAiAssault = asm.Label("ai_assault_board");
                asm.B(0x8b, 0x83, 0xb8, 0x0e, 0x00, 0x00);         // mov eax, [ebx+0xeb8] (aiSubTargetId)
                asm.B(0x8b, 0x8b, 0xb0, 0x0e, 0x00, 0x00);         // mov ecx, [ebx+0xeb0] (aiActiveTargetId)
                asm.B(0x3b, 0xc1);                                 // cmp eax, ecx
                asm.Je("aab_board");

                // Flagship hasn't collided with primary target yet: check if aiSubTargetId != 0 (collided with obstacle!)
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x84, 0x00414a86u);                     // eax == 0 -> normal approach move

                // Lookup obstacle station by ID
                asm.B(0x50);                                       // push eax
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.CallAbs(MasFnStationGetById);                     // eax = subPtr (ret 4)
                asm.B(0x85, 0xc0);
                asm.Jne("aab_have_sub");
                asm.B(0xc7, 0x83, 0xb8, 0x0e, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);
                asm.JmpAbs(0x00414a86u);

                asm.Label("aab_have_sub");
                // If obstacle is an enemy station (owner != 0 && owner != curAI), opportunistically switch target & board!
                asm.B(0x8a, 0x50, 0x12);                           // mov dl, [eax+0x12] (owner)
                asm.B(0x84, 0xd2);
                asm.Je("aab_sidestep");                            // neutral asteroid -> sidestep!
                asm.B(0x3a, 0x54, 0x24, 0x28);                     // cmp dl, [esp+0x28] (curAI)
                asm.Je("aab_sidestep");                            // friendly base -> sidestep!
                // Opportunistic switch to blocking enemy base
                asm.B(0x8b, 0x8b, 0xb8, 0x0e, 0x00, 0x00);
                asm.B(0x89, 0x8b, 0xb0, 0x0e, 0x00, 0x00);         // aiActiveTargetId = aiSubTargetId
                asm.B(0x89, 0x44, 0x24, 0x2c);                     // [esp+0x2c] = subPtr
                asm.Jmp("aab_board");

                asm.Label("aab_sidestep");
                // Clear stale obstacle ID, advance orbit angle (+67 deg mod 360), and steer tangentially around obstacle
                asm.B(0xc7, 0x83, 0xb8, 0x0e, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);
                asm.B(0x8b, 0xc8);                                 // mov ecx, eax (subPtr)
                asm.B(0x8b, 0x83, 0xa4, 0x0e, 0x00, 0x00);         // eax = orbitAngle
                asm.B(0x83, 0xc0, 0x43);                           // add eax, 67
                asm.B(0x3d, 0x68, 0x01, 0x00, 0x00);               // cmp eax, 360
                asm.Jb("aab_ang_ok");
                asm.B(0x2d, 0x68, 0x01, 0x00, 0x00);               // sub eax, 360
                asm.Label("aab_ang_ok");
                asm.B(0x89, 0x83, 0xa4, 0x0e, 0x00, 0x00);
                asm.B(0x8b, 0x74, 0x24, 0x1c);                     // esi = flagship*
                asm.B(0x8b, 0x46, 0x14);                           // eax = flag.x
                asm.B(0x2b, 0x41, 0x14);                           // eax = dx = flag.x - sub.x
                asm.B(0x8b, 0x56, 0x18);                           // edx = flag.y
                asm.B(0x2b, 0x51, 0x18);                           // edx = dy = flag.y - sub.y
                // moveX = flag.x + dx - dy; moveY = flag.y + dy + dx
                asm.B(0x8b, 0x4e, 0x14);
                asm.B(0x03, 0xc8, 0x2b, 0xca);
                asm.B(0x89, 0x4c, 0x24, 0x14);
                asm.B(0x8b, 0x4e, 0x18);
                asm.B(0x03, 0xca, 0x03, 0xc8);
                asm.B(0x89, 0x4c, 0x24, 0x18);
                asm.JmpAbs(0x00414a86u);

                // Boarding loop: dispatch all IDLE capture bots in activeGroup across distinct free slots on target
                asm.Label("aab_board");
                asm.B(0xc7, 0x05); asm.U32(vaAiHasBot); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaAiNthSlot); asm.U32(0u);
                asm.B(0x33, 0xed);                                 // xor ebp, ebp (slotIdx = 0..3999)

                asm.Label("aab_loop");
                asm.B(0x8b, 0x15); asm.U32(GStationMgr);
                asm.B(0x8b, 0x74, 0xaa, 0x08);                     // mov esi, [edx + ebp*4 + 8]
                asm.B(0x85, 0xf6);
                asm.Je("aab_next");
                asm.B(0x8a, 0x44, 0x24, 0x28);                     // al = curAI
                asm.B(0x3a, 0x46, 0x12);                           // cmp al, [esi+0x12]
                asm.Jne("aab_next");
                asm.B(0x8a, 0x83, 0xb4, 0x0e, 0x00, 0x00);         // al = activeGroup
                asm.B(0x3a, 0x86, 0x8b, 0x00, 0x00, 0x00);         // cmp al, [esi+0x8b]
                asm.Jne("aab_next");
                asm.B(0x0f, 0xb6, 0x4e, 0x10);                     // movzx ecx, byte [esi+0x10] (typeId)
                asm.B(0x69, 0xc9, 0xe8, 0x00, 0x00, 0x00);         // imul ecx, ecx, 0xe8
                asm.B(0x8b, 0x42, 0x04);                           // eax = Stationbk
                asm.B(0xf6, 0x44, 0x08, 0x07, 0x20);               // test byte [eax+ecx+7], 0x20 (CAPTURE_UNIT)
                asm.Je("aab_next");

                // At least one capture bot is alive in the assault group -> do not retreat!
                asm.B(0xc7, 0x05); asm.U32(vaAiHasBot); asm.U32(1u);

                // Only issue boarding move order if the capture bot is completely idle (don't reset in-flight bots!)
                asm.B(0x8b, 0xce);                                 // mov ecx, esi
                asm.CallAbs(MasFnStationIsIdle);
                asm.B(0x84, 0xc0);
                asm.Je("aab_next");

                // Resolve targetBaseId = Station_GetEffectiveBaseId(target)
                asm.B(0x8b, 0x4c, 0x24, 0x2c);                     // ecx = target* ([esp+0x2c])
                asm.B(0x85, 0xc9);
                asm.Je("aab_next");
                asm.CallAbs(MasFnStationGetEffBaseId);
                asm.B(0x0f, 0xb7, 0xc0);                           // movzx eax, ax (targetBaseId)
                asm.B(0x50);                                       // save targetBaseId on stack ([esp] -> shifts +4!)

                // Try Base_FindFreeSlotNear(g_Map, target->x, target->y + 40, targetBaseId, &outGx, &outGy, nthSlot)
                asm.B(0x8b, 0x4c, 0x24, 0x30);                     // ecx = target* ([esp+0x2c + 4])
                asm.B(0xff, 0x35); asm.U32(vaAiNthSlot);           // arg 6: nthSlot
                asm.B(0x68); asm.U32(vaAiOutGy);                   // arg 5: &outGy
                asm.B(0x68); asm.U32(vaAiOutGx);                   // arg 4: &outGx
                asm.B(0x50);                                       // arg 3: targetBaseId
                asm.B(0x8b, 0x51, 0x18, 0x83, 0xc2, 0x28, 0x52);   // arg 2: target->y + 40
                asm.B(0xff, 0x71, 0x14);                           // arg 1: target->x
                asm.B(0x8b, 0x0d); asm.U32(GMap);
                asm.CallAbs(MasFnBaseFindFreeSlotNear);               // ret 0x18
                asm.B(0x3c, 0x01);
                asm.Jne("aab_fallback_w2g");
                asm.B(0xff, 0x05); asm.U32(vaAiNthSlot);           // nthSlot++
                asm.Jmp("aab_order");

                asm.Label("aab_fallback_w2g");
                asm.B(0x8b, 0x04, 0x24);                           // eax = saved targetBaseId
                asm.B(0x8b, 0x4c, 0x24, 0x30);                     // ecx = target*
                asm.B(0x68); asm.U32(vaAiOutGy);                   // arg 5: &outGy
                asm.B(0x68); asm.U32(vaAiOutGx);                   // arg 4: &outGx
                asm.B(0x50);                                       // arg 3: targetBaseId
                asm.B(0x8b, 0x51, 0x18, 0x83, 0xc2, 0x28, 0x52);   // arg 2: target->y + 40
                asm.B(0xff, 0x71, 0x14);                           // arg 1: target->x
                asm.B(0x8b, 0x0d); asm.U32(GMap);
                asm.CallAbs(MasFnBaseWorldToGrid);                    // ret 0x14

                asm.Label("aab_order");
                asm.B(0x58);                                       // pop eax (targetBaseId; stack restored!)
                asm.B(0x6a, 0x00);                                 // arg 5: 0
                asm.B(0x6a, 0x00);                                 // arg 4: 0
                asm.B(0xff, 0x35); asm.U32(vaAiOutGy);             // arg 3: outGy
                asm.B(0xff, 0x35); asm.U32(vaAiOutGx);             // arg 2: outGx
                asm.B(0x50);                                       // arg 1: targetBaseId
                asm.B(0x8b, 0xce);                                 // ecx = esi (capture bot)
                asm.CallAbs(MasFnStationSetMoveOrder);                // ret 0x14

                asm.Label("aab_next");
                asm.B(0x45);                                       // inc ebp
                asm.B(0x81, 0xfd); asm.U32(4000u);
                asm.Jb("aab_loop");

                asm.B(0x83, 0x3d); asm.U32(vaAiHasBot); asm.B(0x00);
                asm.JccAbs(0x85, 0x00414a86u);                     // hasBot != 0 -> hold flagship position
                asm.JmpAbs(0x00414a50u);                           // 0 capture bots left -> AI_PickFallbackPoint

                // 4e. ai_mute_havec (0x004142db, 16 B inline): skip `:haveC.` debug spoiler status print
                byte[] muteHaveCBytes = new byte[16];
                muteHaveCBytes[0] = 0xeb;
                muteHaveCBytes[1] = 0x0e;
                for (int i = 2; i < 16; i++) muteHaveCBytes[i] = 0x90;

                // 4f. MAP-22i: ai_p1_keep_btype (0x00413c9c, 6 B): skip tech1[0x22] (B-type missile) in Phase 1 overwrite
                asm.Align(16);
                uint vaAiKeepBtype = asm.Label("ai_p1_keep_btype");
                asm.B(0x66, 0x83, 0xfe, 0x25);                     // cmp si, 0x25
                asm.JccAbs(0x84, 0x00413cc9u);
                asm.B(0x66, 0x83, 0xfe, 0x22);                     // cmp si, 0x22
                asm.JccAbs(0x84, 0x00413cc9u);
                asm.JmpAbs(0x00413ca2u);

                // 4g. MAP-22e: ai_case1_clamp (0x0041509b, 8 B): clamp JumpCabin random (wx=eax, wy=[esp]) to [0, mapW/H-1]
                asm.Align(16);
                uint vaAiCase1Clamp = asm.Label("ai_case1_clamp");
                asm.B(0x8b, 0x15); asm.U32(GMap);                  // edx = g_Map
                asm.B(0x85, 0xd2); asm.Je("ac1_done");
                // Clamp wx (eax)
                asm.B(0x85, 0xc0); asm.Jge("ac1_x_hi");
                asm.B(0x33, 0xc0);
                asm.Label("ac1_x_hi");
                asm.B(0x8b, 0x0a);                                 // ecx = mapW
                asm.B(0x49); asm.Js("ac1_y");
                asm.B(0x3b, 0xc1); asm.Jle("ac1_y");
                asm.B(0x8b, 0xc1);
                // Clamp wy ([esp])
                asm.Label("ac1_y");
                asm.B(0x8b, 0x0c, 0x24);                           // ecx = wy
                asm.B(0x85, 0xc9); asm.Jge("ac1_y_hi");
                asm.B(0x33, 0xc9);
                asm.Label("ac1_y_hi");
                asm.B(0x52);                                       // push g_Map
                asm.B(0x8b, 0x52, 0x04);                           // edx = mapH
                asm.B(0x4a); asm.Js("ac1_y_wr");
                asm.B(0x3b, 0xca); asm.Jle("ac1_y_wr");
                asm.B(0x8b, 0xca);
                asm.Label("ac1_y_wr");
                asm.B(0x5a);
                asm.B(0x89, 0x0c, 0x24);                           // store clamped wy
                asm.Label("ac1_done");
                asm.B(0x33, 0xc9, 0x66, 0x8b, 0x4e, 0x02, 0x50, 0x51);
                asm.JmpAbs(0x004150a3u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("ai_reconcile_turret"), MakeJmpPatch(0x004153adu, vaAiRecTurret, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_starport_built"), MakeJmpPatch(0x0041517bu, vaAiSpBuilt, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_starport_filter"), MakeJmpPatch(0x00415183u, vaAiSpFilter, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_id10_phase1"), MakeJmpPatch(0x004139c8u, vaAiId10P1, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_id10_loadbe"), MakeJmpPatch(0x0041c040u, vaAiId10Be, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_assault_board"), MakeJmpPatch(0x0041498eu, vaAiAssault, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_mute_havec"), muteHaveCBytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_p1_keep_btype"), MakeJmpPatch(0x00413c9cu, vaAiKeepBtype, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("ai_case1_clamp"), MakeJmpPatch(0x0041509bu, vaAiCase1Clamp, 8), log)) ok++;
                    if (ok == 9) applied.Add("fix_ai_tactics(9/9)");
                    else log("WARN: fix_ai_tactics partial=" + ok + "/9");
                });
            }

            // =====================================================================
            // 5. FixMinimapInput (fix_minimap_input) — B2-11
            // =====================================================================
            if (cfg.FixMinimapInput)
            {
                asm.Align(4);
                uint vaMmLmbDown = asm.AddDataBytes(new byte[4]);
                uint vaMmLmbDrag = asm.AddDataBytes(new byte[4]);
                uint vaMmDownX = asm.AddDataBytes(new byte[4]);
                uint vaMmDownY = asm.AddDataBytes(new byte[4]);

                // 5a. 7 inline rect bound patches: 120px minimap spans [x0, x0+119] x [y0, y0+119] (0x78 -> 0x77)
                byte[] rect7Bytes = new byte[] { 0x8d, 0x51, 0x77, 0x52, 0x8d, 0x50, 0x77 };
                byte[] rect13Bytes = new byte[] { 0x8d, 0x51, 0x77, 0x81, 0xe5, 0xff, 0xff, 0x00, 0x00, 0x52, 0x8d, 0x50, 0x77 };

                // 5b. minimap_hover_mul (0x00410497, 7 B): exact (dx * mapW) / 120 & (dy * mapH) / 120 without /120 truncation!
                // At 0x00410497: ecx = this (MainGame*), edi = g_Map, esi = mouseX, [esp+0x14] = mouseY.
                asm.Align(16);
                uint vaMmHover = asm.Label("minimap_hover_mul");
                asm.B(0x8b, 0xc6);                                 // mov eax, esi (mouseX)
                asm.B(0x2b, 0x41, 0x0c);                           // sub eax, [ecx+0x0c] (minimapX)
                asm.B(0x0f, 0xaf, 0x07);                           // imul eax, [edi] (mapW)
                asm.B(0xbb); asm.U32(120u);                        // mov ebx, 120
                asm.B(0x99, 0xf7, 0xfb);                           // cdq; idiv ebx
                asm.B(0x8b, 0xf0);                                 // mov esi, eax (worldX)
                asm.B(0x89, 0x74, 0x24, 0x18);                     // mov [esp+0x18], esi
                asm.B(0x8b, 0x44, 0x24, 0x14);                     // mov eax, [esp+0x14] (mouseY)
                asm.B(0x2b, 0x41, 0x10);                           // sub eax, [ecx+0x10] (minimapY)
                asm.B(0x0f, 0xaf, 0x47, 0x04);                     // imul eax, [edi+0x04] (mapH)
                asm.B(0x99, 0xf7, 0xfb);                           // cdq; idiv ebx
                asm.B(0x8b, 0xf8);                                 // mov edi, eax (worldY)
                asm.JmpAbs(0x004104f8u);

                // 5c. minimap_lmb_reset (0x0040ba85, 7 B): reset minimap-press state at start of every WM_LBUTTONDOWN
                asm.Align(16);
                uint vaMmReset = asm.Label("minimap_lmb_reset");
                asm.B(0xc6, 0x05); asm.U32(vaMmLmbDown); asm.B(0x00);
                asm.B(0xc6, 0x05); asm.U32(vaMmLmbDrag); asm.B(0x00);
                asm.B(0xc6, 0x86, 0x30, 0x05, 0x00, 0x00, 0x01);   // byte [esi+0x530] = 1
                asm.JmpAbs(0x0040ba8cu);

                // 5d. minimap_lmb_down (0x0040bb02, 7 B): when left-clicking inside minimap, record minimap press,
                // clear [esi+0x530]=0 so dragging on minimap never draws a bogus green box on top-left battlefield,
                // and skip broken zoom write to [esi+0x558] so crosshair never disappears!
                asm.Align(16);
                uint vaMmDown = asm.Label("minimap_lmb_down");
                asm.B(0xc6, 0x86, 0x30, 0x05, 0x00, 0x00, 0x00);   // byte [esi+0x530] = 0
                asm.B(0x33, 0xc0);
                asm.B(0x89, 0x86, 0x34, 0x05, 0x00, 0x00);
                asm.B(0x89, 0x86, 0x38, 0x05, 0x00, 0x00);
                asm.B(0x89, 0x86, 0x3c, 0x05, 0x00, 0x00);
                asm.B(0x89, 0x86, 0x40, 0x05, 0x00, 0x00);
                asm.B(0xc6, 0x05); asm.U32(vaMmLmbDown); asm.B(0x01);
                asm.B(0xc6, 0x05); asm.U32(vaMmLmbDrag); asm.B(0x00);
                asm.B(0x89, 0x3d); asm.U32(vaMmDownX);             // edi = mouseX
                asm.B(0x89, 0x2d); asm.U32(vaMmDownY);             // ebp = mouseY
                asm.JmpAbs(0x0040bb2eu);

                // 5e. minimap_move_drag (0x0040c57f, 6 B): in WM_MOUSEMOVE (ebp=mouseX, edi=mouseY, esi=MainGame*),
                // flag minimap drag if cursor moved >= 6px from minimap press point.
                asm.Align(16);
                uint vaMmMove = asm.Label("minimap_move_drag");
                asm.B(0x80, 0x3d); asm.U32(vaMmLmbDown); asm.B(0x00);
                asm.Je("mmd_orig");
                asm.B(0x8b, 0xc5);                                 // eax = ebp (mouseX)
                asm.B(0x2b, 0x05); asm.U32(vaMmDownX);
                asm.Jns("mmd_x_pos");
                asm.B(0xf7, 0xd8);
                asm.Label("mmd_x_pos");
                asm.B(0x83, 0xf8, 0x06);
                asm.Jae("mmd_mark");
                asm.B(0x8b, 0xc7);                                 // eax = edi (mouseY)
                asm.B(0x2b, 0x05); asm.U32(vaMmDownY);
                asm.Jns("mmd_y_pos");
                asm.B(0xf7, 0xd8);
                asm.Label("mmd_y_pos");
                asm.B(0x83, 0xf8, 0x06);
                asm.Jb("mmd_orig");
                asm.Label("mmd_mark");
                asm.B(0xc6, 0x05); asm.U32(vaMmLmbDrag); asm.B(0x01);
                asm.Label("mmd_orig");
                asm.B(0x8b, 0x86, 0x44, 0x05, 0x00, 0x00);         // mov eax, [esi+0x544]
                asm.JmpAbs(0x0040c585u);

                // 5f. minimap_lmb_up (0x0040bc17, 10 B): in WM_LBUTTONUP (edi=mouseX, ebp=mouseY, esi=MainGame*)
                // - Keep [esi+0x558] = 1.0 (not 0.0!) so minimap zoom never breaks crosshair rendering.
                // - If press started on minimap:
                //   * If dragged >= 6px or released outside minimap -> swallow to 0x0040c42b (no mis-move or box-select!).
                //   * If clean click with default Arrow (+0x6ac): pan camera centered on minimap click & jmp 0x0040c42b!
                //   * If clean click with SELECT (+0x6b0): ClickSelect([esi+0x68c], [esi+0x690], shift) & jmp 0x0040c42b!
                //   * If clean click with command cursor (+0x6b4/+0x6d8/etc.): set [esi+0x530]=1 (for FixGhostDrag) & jmp 0x0040bc21!
                // - If press started on battlefield ([vaMmLmbDown]==0) and released over minimap as <40px aborted drag:
                //   swallow to 0x0040c42b instead of mis-moving selected army to minimap point!
                asm.Align(16);
                uint vaMmUp = asm.Label("minimap_lmb_up");
                asm.B(0xc7, 0x86, 0x58, 0x05, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);
                asm.B(0xc7, 0x86, 0x5c, 0x05, 0x00, 0x00, 0x00, 0x00, 0xf0, 0x3f); // 1.0

                asm.B(0x80, 0x3d); asm.U32(vaMmLmbDown); asm.B(0x00);
                asm.Je("mmu_from_bf");

                // Press started on minimap
                asm.B(0xc6, 0x05); asm.U32(vaMmLmbDown); asm.B(0x00);
                asm.B(0x80, 0x3d); asm.U32(vaMmLmbDrag); asm.B(0x00);
                asm.JccAbs(0x85, 0x0040c42bu);                     // dragged -> cancel cleanly

                // Also check release delta < 6px
                asm.B(0x8b, 0xc7); asm.B(0x2b, 0x05); asm.U32(vaMmDownX);
                asm.Jns("mmu_dx_p"); asm.B(0xf7, 0xd8); asm.Label("mmu_dx_p");
                asm.B(0x83, 0xf8, 0x06); asm.JccAbs(0x83, 0x0040c42bu);
                asm.B(0x8b, 0xc5); asm.B(0x2b, 0x05); asm.U32(vaMmDownY);
                asm.Jns("mmu_dy_p"); asm.B(0xf7, 0xd8); asm.Label("mmu_dy_p");
                asm.B(0x83, 0xf8, 0x06); asm.JccAbs(0x83, 0x0040c42bu);

                // Verify release (edi, ebp) is still inside [minimapX..+119] x [minimapY..+119] (on [esi+0x544])
                asm.B(0x8b, 0x96, 0x44, 0x05, 0x00, 0x00);         // edx = [esi+0x544] (minimapSurface*)
                asm.B(0x85, 0xd2); asm.JccAbs(0x84, 0x0040c42bu);
                asm.B(0x8b, 0xc7, 0x2b, 0x42, 0x0c);               // eax = edi - [edx+0x0c] (minimapX)
                asm.B(0x83, 0xf8, 0x78); asm.JccAbs(0x83, 0x0040c42bu); // unsigned >= 120 -> outside
                asm.B(0x8b, 0xc5, 0x2b, 0x42, 0x10);               // eax = ebp - [edx+0x10] (minimapY)
                asm.B(0x83, 0xf8, 0x78); asm.JccAbs(0x83, 0x0040c42bu);

                // Clean single left-click on minimap: inspect g_ActiveCursor
                asm.B(0xa1); asm.U32(MasGActiveCursor);
                asm.B(0x3b, 0x86, 0xb0, 0x06, 0x00, 0x00);         // SELECT cursor (+0x6b0)?
                asm.Je("mmu_select");
                asm.B(0x3b, 0x86, 0xac, 0x06, 0x00, 0x00);         // Default Arrow cursor (+0x6ac)?
                asm.Je("mmu_pan");
                // Active command cursor (Attack/Patrol/Build/etc.): mark valid click [esi+0x530]=1 and run native handler!
                asm.B(0xc6, 0x86, 0x30, 0x05, 0x00, 0x00, 0x01);
                asm.JmpAbs(0x0040bc21u);

                asm.Label("mmu_select");
                asm.B(0x33, 0xc0);
                asm.B(0xf6, 0x44, 0x24, 0x48, 0x04);               // MK_SHIFT in wParam?
                asm.Je("mmu_sel_push");
                asm.B(0x40);
                asm.Label("mmu_sel_push");
                asm.B(0x50);                                       // arg 3: shift
                asm.B(0xff, 0xb6, 0x90, 0x06, 0x00, 0x00);         // arg 2: hoverWorldY
                asm.B(0xff, 0xb6, 0x8c, 0x06, 0x00, 0x00);         // arg 1: hoverWorldX
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.CallAbs(MasFnStationClickSelect);              // ret 0x0c
                asm.JmpAbs(0x0040c42bu);

                asm.Label("mmu_pan");
                // Center camera on minimap point (consistent with right-click minimap pan) without issuing move order!
                asm.B(0x8b, 0x0d); asm.U32(GMap);
                asm.B(0x85, 0xc9); asm.JccAbs(0x84, 0x0040c42bu);
                asm.B(0x83, 0x7e, 0x2c, 0x00);                     // viewportSurface != NULL?
                asm.JccAbs(0x84, 0x0040c42bu);
                asm.B(0x8b, 0x96, 0x44, 0x05, 0x00, 0x00);         // edx = minimapSurface*
                asm.B(0x85, 0xd2); asm.JccAbs(0x84, 0x0040c42bu);
                asm.B(0x53);                                       // push ebx
                // camX = (edi - minimapX) * mapW / 120 - viewW / 2  (load viewportSurface AFTER cdq; idiv!)
                asm.B(0xbb); asm.U32(120u);
                asm.B(0x8b, 0xc7, 0x2b, 0x42, 0x0c);               // eax = edi - [edx+0x0c]
                asm.B(0x0f, 0xaf, 0x01);                           // imul eax, [ecx] (mapW)
                asm.B(0x99, 0xf7, 0xfb);                           // cdq; idiv ebx
                asm.B(0x8b, 0x56, 0x2c);                           // edx = [esi+0x2c] (viewportSurface*)
                asm.B(0x0f, 0xb7, 0x5a, 0x08, 0xd1, 0xeb, 0x2b, 0xc3);
                asm.B(0x89, 0x46, 0x20);
                // camY = (ebp - minimapY) * mapH / 120 - viewH / 2  (reload minimapSurface, then viewportSurface AFTER idiv!)
                asm.B(0x8b, 0x96, 0x44, 0x05, 0x00, 0x00);         // edx = [esi+0x544] (minimapSurface*)
                asm.B(0xbb); asm.U32(120u);
                asm.B(0x8b, 0xc5, 0x2b, 0x42, 0x10);               // eax = ebp - [edx+0x10]
                asm.B(0x0f, 0xaf, 0x41, 0x04);                     // imul eax, [ecx+4] (mapH)
                asm.B(0x99, 0xf7, 0xfb);                           // cdq; idiv ebx
                asm.B(0x8b, 0x56, 0x2c);                           // edx = [esi+0x2c] (viewportSurface*)
                asm.B(0x0f, 0xb7, 0x5a, 0x0a, 0xd1, 0xeb, 0x2b, 0xc3);
                asm.B(0x89, 0x46, 0x24);
                asm.B(0x5b);                                       // pop ebx
                asm.B(0x8b, 0xce);
                asm.CallAbs(MainGameClampCamera);
                asm.B(0xc6, 0x46, 0x09, 0x01);                     // redraw
                asm.JmpAbs(0x0040c42bu);

                asm.Label("mmu_from_bf");
                // If orphan release ([esi+0x530] == 0), pass through to 0x0040bc21 so FixGhostDrag handles it
                asm.B(0x80, 0xbe, 0x30, 0x05, 0x00, 0x00, 0x00);
                asm.JccAbs(0x84, 0x0040bc21u);
                // If cursor released inside minimap while NOT a full >=40x40 box-select, cancel instead of mis-moving army!
                asm.B(0x8b, 0x96, 0x44, 0x05, 0x00, 0x00);         // edx = [esi+0x544] (minimapSurface*)
                asm.B(0x85, 0xd2); asm.JccAbs(0x84, 0x0040bc21u);
                asm.B(0x8b, 0xc7, 0x2b, 0x42, 0x0c);               // eax = edi - [edx+0x0c]
                asm.B(0x83, 0xf8, 0x78); asm.JccAbs(0x83, 0x0040bc21u);
                asm.B(0x8b, 0xc5, 0x2b, 0x42, 0x10);               // eax = ebp - [edx+0x10]
                asm.B(0x83, 0xf8, 0x78); asm.JccAbs(0x83, 0x0040bc21u);
                // Inside minimap from battlefield press: check if |x2 - x1| >= 40 && |y2 - y1| >= 40
                asm.B(0x8b, 0x86, 0x3c, 0x05, 0x00, 0x00);
                asm.B(0x2b, 0x86, 0x34, 0x05, 0x00, 0x00);
                asm.Jns("mmu_bx_p"); asm.B(0xf7, 0xd8); asm.Label("mmu_bx_p");
                asm.B(0x83, 0xf8, 0x28); asm.JccAbs(0x82, 0x0040c42bu); // < 40 -> swallow!
                asm.B(0x8b, 0x86, 0x40, 0x05, 0x00, 0x00);
                asm.B(0x2b, 0x86, 0x38, 0x05, 0x00, 0x00);
                asm.Jns("mmu_by_p"); asm.B(0xf7, 0xd8); asm.Label("mmu_by_p");
                asm.B(0x83, 0xf8, 0x28); asm.JccAbs(0x82, 0x0040c42bu); // < 40 -> swallow!
                asm.JmpAbs(0x0040bc21u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("minimap_rect_201"), rect7Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_rect_6bc"), rect7Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_rect_6c0"), rect7Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_rect_200l"), rect13Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_rect_200r"), rect7Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_rect_204"), rect7Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_rect_205"), rect7Bytes, log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_hover_mul"), MakeJmpPatch(0x00410497u, vaMmHover, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_lmb_reset"), MakeJmpPatch(0x0040ba85u, vaMmReset, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_lmb_down"), MakeJmpPatch(0x0040bb02u, vaMmDown, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_move_drag"), MakeJmpPatch(0x0040c57fu, vaMmMove, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("minimap_lmb_up"), MakeJmpPatch(0x0040bc17u, vaMmUp, 10), log)) ok++;
                    if (ok == 12) applied.Add("fix_minimap_input(12/12)");
                    else log("WARN: fix_minimap_input partial=" + ok + "/12");
                });
            }

            // =====================================================================
            // 6. FixMpSecurityInit — Map part (fix_mp_security_init) — B2-17
            // =====================================================================
            if (cfg.FixMpSecurityInit)
            {
                asm.Align(4);
                uint vaMpTheme = asm.AddDataBytes(new byte[4]);
                uint vaMpStyle = asm.AddDataBytes(new byte[4]);
                uint vaMpCenterX = asm.AddDataBytes(new byte[4]);
                uint vaMpCenterY = asm.AddDataBytes(new byte[4]);
                uint vaMpSatLeft = asm.AddDataBytes(new byte[4]);
                uint vaMpTries = asm.AddDataBytes(new byte[4]);

                // P-MAP-03: Helper __cdecl int pick_mp_asteroid_style(int wantPower = [esp+4])
                // Counts matching prototypes for vaMpTheme FIRST, picks uniform RandMod(matchCnt),
                // then returns that exact prototype ID (eliminates 3/6 weighting bias on theme 0!).
                // Returns -1 if matchCnt == 0.
                asm.Align(16);
                uint vaFindAstStyle = asm.Label("mp_pick_asteroid_style");
                asm.B(0x53, 0x56, 0x57);                           // push ebx, esi, edi
                asm.B(0x83, 0xcf, 0xff);                           // edi = -1 (default)
                asm.B(0xa1); asm.U32(GStationMgr);
                asm.B(0x85, 0xc0); asm.Je("mfas_ret");
                asm.B(0x0f, 0xb7, 0x18);                           // ebx = count = word [eax]
                asm.B(0x8b, 0x48, 0x04);                           // ecx = Stationbk
                asm.B(0x85, 0xc9); asm.Je("mfas_ret");

                // Pass 1: count matching asteroids -> edx
                asm.B(0x51, 0x53);                                 // save Stationbk, count
                asm.B(0x33, 0xf6);                                 // id = 0
                asm.B(0x33, 0xd2);                                 // matchCnt = 0
                asm.Label("mfas_cnt_loop");
                asm.B(0x3b, 0xf3); asm.Jge("mfas_cnt_done");
                asm.B(0xf6, 0x41, 0x08, 0x80);                     // test byte [ecx+0x08], 0x80 (IS_ASTEROID)
                asm.Je("mfas_cnt_next");
                asm.B(0x0f, 0xb6, 0x05); asm.U32(vaMpTheme);
                asm.B(0x66, 0x39, 0x41, 0x4a);                     // cmp [ecx+0x4a], ax
                asm.Jne("mfas_cnt_next");
                asm.B(0x83, 0x7c, 0x24, 0x18, 0x00);               // wantPower ([esp+0x10 + 8])
                asm.Je("mfas_cnt_empty");
                asm.B(0x66, 0x83, 0x79, 0x3a, 0x00);
                asm.Jbe("mfas_cnt_next");
                asm.Jmp("mfas_cnt_hit");
                asm.Label("mfas_cnt_empty");
                asm.B(0x66, 0x83, 0x79, 0x3a, 0x00);
                asm.Jne("mfas_cnt_next");
                asm.Label("mfas_cnt_hit");
                asm.B(0x42);                                       // matchCnt++
                asm.Label("mfas_cnt_next");
                asm.B(0x46);
                asm.B(0x81, 0xc1, 0xe8, 0x00, 0x00, 0x00);
                asm.Jmp("mfas_cnt_loop");

                asm.Label("mfas_cnt_done");
                asm.B(0x5b, 0x59);                                 // pop count, Stationbk
                asm.B(0x85, 0xd2); asm.Je("mfas_ret");             // matchCnt == 0 -> -1

                // Uniform draw: targetOrd = RandMod(matchCnt) & 0xffff
                asm.B(0x51, 0x52);                                 // save Stationbk, matchCnt
                asm.B(0x52);
                asm.CallAbs(MasFnRandMod);
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);
                asm.B(0x5a, 0x59);                                 // pop matchCnt, Stationbk
                asm.B(0x50);                                       // save targetOrd on stack ([esp], shifts wantPower to +0x14!)

                // Pass 2: select prototype at matchIdx == targetOrd
                asm.B(0x33, 0xf6);                                 // id = 0
                asm.B(0x33, 0xd2);                                 // matchIdx = 0
                asm.Label("mfas_loop");
                asm.B(0x3b, 0xf3); asm.Jge("mfas_pop_ret");
                asm.B(0xf6, 0x41, 0x08, 0x80);
                asm.Je("mfas_next");
                asm.B(0x0f, 0xb6, 0x05); asm.U32(vaMpTheme);
                asm.B(0x66, 0x39, 0x41, 0x4a);
                asm.Jne("mfas_next");
                asm.B(0x83, 0x7c, 0x24, 0x14, 0x00);               // wantPower ([esp+0x10 + 4])
                asm.Je("mfas_want_empty");
                asm.B(0x66, 0x83, 0x79, 0x3a, 0x00);
                asm.Jbe("mfas_next");
                asm.Jmp("mfas_hit");
                asm.Label("mfas_want_empty");
                asm.B(0x66, 0x83, 0x79, 0x3a, 0x00);
                asm.Jne("mfas_next");
                asm.Label("mfas_hit");
                asm.B(0x3b, 0x14, 0x24);                           // cmp matchIdx, targetOrd
                asm.Je("mfas_found");
                asm.B(0x42);
                asm.Label("mfas_next");
                asm.B(0x46);
                asm.B(0x81, 0xc1, 0xe8, 0x00, 0x00, 0x00);
                asm.Jmp("mfas_loop");
                asm.Label("mfas_found");
                asm.B(0x8b, 0xfe);                                 // edi = id
                asm.Label("mfas_pop_ret");
                asm.B(0x58);                                       // pop targetOrd

                asm.Label("mfas_ret");
                asm.B(0x8b, 0xc7);
                asm.B(0x5f, 0x5e, 0x5b);
                asm.B(0xc3);

                // Helper: __cdecl int clamp_align40(int val = eax, int mapDim = ecx)
                // Clamps val into [240, max(240, mapDim - 240)] and aligns down to 40px grid.
                asm.Align(16);
                uint vaClamp40 = asm.Label("mp_clamp_align40");
                asm.B(0x81, 0xe9, 0xf0, 0x00, 0x00, 0x00);         // sub ecx, 240
                asm.B(0x81, 0xf9, 0xf0, 0x00, 0x00, 0x00);         // cmp ecx, 240
                asm.Jge("mca_hi_ok");
                asm.B(0xb9, 0xf0, 0x00, 0x00, 0x00);               // ecx = 240
                asm.Label("mca_hi_ok");
                asm.B(0x3d, 0xf0, 0x00, 0x00, 0x00);               // cmp eax, 240
                asm.Jge("mca_lo_ok");
                asm.B(0xb8, 0xf0, 0x00, 0x00, 0x00);               // eax = 240
                asm.Label("mca_lo_ok");
                asm.B(0x3b, 0xc1);                                 // cmp eax, ecx
                asm.Jle("mca_div");
                asm.B(0x8b, 0xc1);                                 // eax = ecx
                asm.Label("mca_div");
                asm.B(0xb9, 0x28, 0x00, 0x00, 0x00);               // ecx = 40
                asm.B(0x99, 0xf7, 0xf9);                           // cdq; idiv ecx
                asm.B(0x6b, 0xc0, 0x28);                           // imul eax, eax, 40
                asm.B(0xc3);

                // mp_init_asteroids (0x00415c99, 7 B): replaces one cluster iteration in Map_InitMultiplayer
                // Entry: ebp = g_Map, byte [esp+0x13] = theme, [esp+0x2c] = clusterIdx. Exit: jmp 0x00415efe!
                asm.Align(16);
                uint vaMpAst = asm.Label("mp_init_asteroids");
                asm.B(0x8a, 0x44, 0x24, 0x13);                     // mov al, [esp+0x13] (theme)
                asm.B(0xa2); asm.U32(vaMpTheme);

                // 1. Pick powered center asteroid style uniformly BEFORE Map_CanPlaceRootStation!
                asm.B(0x6a, 0x01);                                 // push wantPower=1
                asm.CallAbs(vaFindAstStyle);
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x88, 0x00415efeu);                     // js 0x00415efe (no matching style)
                asm.B(0xa3); asm.U32(vaMpStyle);

                // P-MAP-03: guard mapW/40 > 0 and mapH/40 > 0 before RandMod!
                asm.B(0x83, 0x7d, 0x00, 0x28);
                asm.JccAbs(0x8c, 0x00415efeu);
                asm.B(0x83, 0x7d, 0x04, 0x28);
                asm.JccAbs(0x8c, 0x00415efeu);

                // Retry up to 64 times to place center asteroid
                asm.B(0xc7, 0x05); asm.U32(vaMpTries); asm.U32(64u);
                asm.Label("mpa_c_try");
                // randX = (RandMod(mapW / 40) & 0xffff) * 40, clamped
                asm.B(0x8b, 0x45, 0x00);                           // eax = mapW ([ebp])
                asm.B(0xb9, 0x28, 0x00, 0x00, 0x00);
                asm.B(0x99, 0xf7, 0xf9);
                asm.B(0x50); asm.CallAbs(MasFnRandMod); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);
                asm.B(0x6b, 0xc0, 0x28);
                asm.B(0x8b, 0x4d, 0x00);
                asm.CallAbs(vaClamp40);
                asm.B(0x8b, 0xd8);                                 // ebx = centerX

                // randY = (RandMod(mapH / 40) & 0xffff) * 40, clamped
                asm.B(0x8b, 0x45, 0x04);                           // eax = mapH ([ebp+4])
                asm.B(0xb9, 0x28, 0x00, 0x00, 0x00);
                asm.B(0x99, 0xf7, 0xf9);
                asm.B(0x50); asm.CallAbs(MasFnRandMod); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);
                asm.B(0x6b, 0xc0, 0x28);
                asm.B(0x8b, 0x4d, 0x04);
                asm.CallAbs(vaClamp40);
                asm.B(0x8b, 0xf8);                                 // edi = centerY

                // Map_CanPlaceRootStation(ecx=ebp, styleId, ebx, edi)
                asm.B(0x57, 0x53);                                 // push wy; push wx
                asm.B(0xff, 0x35); asm.U32(vaMpStyle);             // push styleId (initialized!)
                asm.B(0x8b, 0xcd);
                asm.CallAbs(MasFnMapCanPlaceRootStation);             // ret 0x0c
                asm.B(0x84, 0xc0);
                asm.Jne("mpa_c_spawn");
                asm.B(0xff, 0x0d); asm.U32(vaMpTries);
                asm.Jne("mpa_c_try");
                asm.JmpAbs(0x00415efeu);

                asm.Label("mpa_c_spawn");
                asm.B(0x89, 0x1d); asm.U32(vaMpCenterX);
                asm.B(0x89, 0x3d); asm.U32(vaMpCenterY);
                // StationMgr_SpawnCompletedStation(ecx=ebp, 0, styleId, 0, ebx, edi, 0)
                asm.B(0x6a, 0x00, 0x57, 0x53, 0x6a, 0x00);
                asm.B(0xff, 0x35); asm.U32(vaMpStyle);
                asm.B(0x6a, 0x00);
                asm.B(0x8b, 0xcd);
                asm.CallAbs(MasFnSpawnCompletedStation);              // ret 0x18

                // 2. Spawn 2..4 unpowered satellite rocks around (centerX, centerY)
                asm.B(0x6a, 0x03); asm.CallAbs(MasFnRandMod); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);
                asm.B(0x83, 0xc0, 0x02);                           // 2..4 satellites
                asm.B(0xa3); asm.U32(vaMpSatLeft);

                asm.Label("mpa_s_loop");
                asm.B(0x83, 0x3d); asm.U32(vaMpSatLeft); asm.B(0x00);
                asm.JccAbs(0x8e, 0x00415efeu);                     // jle 0x00415efe

                // Resolve unpowered satellite style uniformly BEFORE Map_CanPlaceRootStation!
                asm.B(0x6a, 0x00);                                 // push wantPower=0
                asm.CallAbs(vaFindAstStyle);
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x88, 0x00415efeu);
                asm.B(0xa3); asm.U32(vaMpStyle);

                asm.B(0xc7, 0x05); asm.U32(vaMpTries); asm.U32(64u);
                asm.Label("mpa_s_try");
                // satX = clamp_align40(centerX + (25 - RandMod(50)) * 40, mapW)
                asm.B(0x6a, 0x32); asm.CallAbs(MasFnRandMod); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);
                asm.B(0xb9, 0x19, 0x00, 0x00, 0x00);
                asm.B(0x2b, 0xc8);
                asm.B(0x6b, 0xc1, 0x28);
                asm.B(0x03, 0x05); asm.U32(vaMpCenterX);
                asm.B(0x8b, 0x4d, 0x00);
                asm.CallAbs(vaClamp40);
                asm.B(0x8b, 0xd8);                                 // ebx = satX

                // satY = clamp_align40(centerY + (25 - RandMod(50)) * 40, mapH)
                asm.B(0x6a, 0x32); asm.CallAbs(MasFnRandMod); asm.B(0x83, 0xc4, 0x04);
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);
                asm.B(0xb9, 0x19, 0x00, 0x00, 0x00);
                asm.B(0x2b, 0xc8);
                asm.B(0x6b, 0xc1, 0x28);
                asm.B(0x03, 0x05); asm.U32(vaMpCenterY);
                asm.B(0x8b, 0x4d, 0x04);
                asm.CallAbs(vaClamp40);
                asm.B(0x8b, 0xf8);                                 // edi = satY

                asm.B(0x57, 0x53);
                asm.B(0xff, 0x35); asm.U32(vaMpStyle);
                asm.B(0x8b, 0xcd);
                asm.CallAbs(MasFnMapCanPlaceRootStation);
                asm.B(0x84, 0xc0);
                asm.Jne("mpa_s_spawn");
                asm.B(0xff, 0x0d); asm.U32(vaMpTries);
                asm.Jne("mpa_s_try");
                asm.Jmp("mpa_s_next");

                asm.Label("mpa_s_spawn");
                asm.B(0x6a, 0x00, 0x57, 0x53, 0x6a, 0x00);
                asm.B(0xff, 0x35); asm.U32(vaMpStyle);
                asm.B(0x6a, 0x00);
                asm.B(0x8b, 0xcd);
                asm.CallAbs(MasFnSpawnCompletedStation);

                asm.Label("mpa_s_next");
                asm.B(0xff, 0x0d); asm.U32(vaMpSatLeft);
                asm.Jmp("mpa_s_loop");

                // 6b. MAP-21: MainGame_Dtor opcode 0x07 quit packet sender — zero full 56 B packet + force name[39]='\0'
                asm.Align(16);
                uint vaDtorOp07Zero = asm.Label("dtor_op07_zero");
                asm.B(0x57);                                       // push edi
                asm.B(0x8d, 0x7c, 0x24, 0x10);                     // lea edi, [esp+0x10] (orig [esp+0x0c])
                asm.B(0xb9); asm.U32(14u);                         // 14 dwords = 56 B
                asm.B(0x33, 0xc0, 0xfc, 0xf3, 0xab);
                asm.B(0x5f);                                       // pop edi
                asm.B(0x8a, 0x47, 0x29);                           // mov al, [edi+0x29]
                asm.B(0x8b, 0x0d); asm.U32(GNet);                  // mov ecx, [g_Net]
                asm.JmpAbs(0x0040a462u);

                asm.Align(16);
                uint vaDtorOp07Nul = asm.Label("dtor_op07_nul");
                asm.B(0x83, 0xc4, 0x0c);                           // add esp, 0x0c (strncpy cleanup)
                asm.B(0xc6, 0x44, 0x24, 0x3f, 0x00);               // byte [esp+0x18+39] = 0
                asm.B(0x8d, 0x4c, 0x24, 0x0c);                     // lea ecx, [esp+0x0c]
                asm.B(0x6a, 0x38, 0x51);                           // push 0x38; push ecx
                asm.JmpAbs(0x0040a498u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("mp_init_asteroids"), MakeJmpPatch(0x00415c99u, vaMpAst, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("dtor_op07_zero"), MakeJmpPatch(0x0040a459u, vaDtorOp07Zero, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("dtor_op07_nul"), MakeJmpPatch(0x0040a48eu, vaDtorOp07Nul, 10), log)) ok++;
                    if (ok == 3) applied.Add("fix_mp_init_asteroids(3/3)");
                    else log("WARN: fix_mp_init_asteroids partial=" + ok + "/3");
                });
            }

            // =====================================================================
            // 7. FixSimMinor — Map/Grid geometry & targeting (MAP-07/11/12/13/14)
            // =====================================================================
            if (cfg.FixSimMinor)
            {
                asm.Align(4);
                uint vaEvalSavedWep = asm.AddDataBytes(new byte[4]);
                uint vaEvalHasSaved = asm.AddDataBytes(new byte[4]);

                // Helper: __fastcall int floor_div_40(int val = ecx) -> eax (rounds toward -infinity)
                asm.Align(16);
                uint vaFloorDiv40 = asm.Label("map_floor_div_40");
                asm.B(0x8b, 0xc1);                                 // mov eax, ecx
                asm.B(0x99);                                       // cdq
                asm.B(0xb9, 0x28, 0x00, 0x00, 0x00);               // mov ecx, 40
                asm.B(0xf7, 0xf9);                                 // idiv ecx
                asm.B(0x85, 0xd2);                                 // test edx, edx
                asm.B(0x79, 0x01);                                 // jns +1
                asm.B(0x48);                                       // dec eax
                asm.B(0xc3);

                // 7a. MAP-14: Base_WorldToGrid X & Y floor division toward -infinity
                asm.Align(16);
                uint vaW2gX = asm.Label("base_w2g_floor_x");
                asm.CallAbs(vaFloorDiv40);                         // ecx already holds deltaX
                asm.B(0x8b, 0x4c, 0x24, 0x14);                     // outGx
                asm.B(0x89, 0x01);
                asm.JmpAbs(0x004184f0u);

                asm.Align(16);
                uint vaW2gY = asm.Label("base_w2g_floor_y");
                asm.B(0x03, 0xca);                                 // add ecx, edx (deltaY)
                asm.CallAbs(vaFloorDiv40);
                asm.B(0x8b, 0x4c, 0x24, 0x18);                     // outGy
                asm.B(0x89, 0x01);
                asm.B(0x5e, 0xc2, 0x14, 0x00);                     // pop esi; ret 0x14

                // 7b. MAP-12: Base_FindFreeSlotNear — exclude top/bottom corners from left/right edge loops
                asm.Align(16);
                uint vaFsC1 = asm.Label("base_free_slot_c1");
                // Normal fall-through loads minY. The empty-row branch at
                // 41958c arrives at 4195d3 with the same value already in eax.
                asm.B(0x83, 0xc0, 0x28);                           // eax = minY + 40
                asm.B(0x8b, 0x4c, 0x24, 0x28);                     // ecx = cy - cx
                asm.B(0x03, 0x4c, 0x24, 0x24);                     // ecx = maxY
                asm.B(0x83, 0xe9, 0x28);                           // ecx = maxY - 40
                asm.B(0x89, 0x4c, 0x24, 0x30);                     // save maxY - 40 for both edge loops
                asm.B(0x8b, 0xf0);                                 // esi = y = minY + 40
                asm.B(0x3b, 0xc1);
                asm.JccAbs(0x8f, 0x00419626u);                     // jg right-col compare (eax, ecx already set!)
                asm.JmpAbs(0x004195e7u);

                asm.Align(16);
                uint vaFsC2 = asm.Label("base_free_slot_c2");
                asm.B(0x8b, 0x44, 0x24, 0x34);                     // eax = minY
                asm.B(0x83, 0xc0, 0x28);                           // eax = minY + 40
                asm.B(0x8b, 0x4c, 0x24, 0x30);                     // ecx = maxY - 40
                asm.JmpAbs(0x00419626u);                           // original cmp / mov esi,eax

                // 7c. MAP-13: Station_EvaluateWeaponTarget — clear flag on entry, save before loop, restore on return 0 iff edi!=0 && saved==1
                asm.Align(16);
                uint vaEvalEntry = asm.Label("eval_wep_entry");
                asm.B(0xc7, 0x05); asm.U32(vaEvalHasSaved); asm.U32(0u);
                asm.B(0x83, 0xec, 0x08, 0x53, 0x55, 0x56);         // replay orig 6 B
                asm.JmpAbs(0x00419a56u);

                asm.Align(16);
                uint vaEvalSave = asm.Label("eval_wep_save");
                // Both slots enter here. Only remember the pre-evaluation weapon
                // once, even if trying slot 0 changed the live selection.
                asm.B(0x83, 0x3d); asm.U32(vaEvalHasSaved); asm.B(0x00);
                asm.Jne("eval_wep_next");
                asm.B(0x8b, 0x87, 0x44, 0x01, 0x00, 0x00);         // eax = attacker+0x144
                asm.B(0xa3); asm.U32(vaEvalSavedWep);
                asm.B(0xc7, 0x05); asm.U32(vaEvalHasSaved); asm.U32(1u);
                asm.Label("eval_wep_next");
                asm.B(0x33, 0xc0, 0x8a, 0x47, 0x10);
                asm.JmpAbs(0x00419ab9u);

                asm.Align(16);
                uint vaEvalRestore = asm.Label("eval_wep_restore");
                asm.B(0x85, 0xff);                                 // test edi, edi
                asm.Je("ewr_skip");
                asm.B(0x83, 0x3d); asm.U32(vaEvalHasSaved); asm.B(0x00);
                asm.Je("ewr_skip");
                asm.B(0xc7, 0x05); asm.U32(vaEvalHasSaved); asm.U32(0u);
                asm.B(0xa1); asm.U32(vaEvalSavedWep);
                asm.B(0x89, 0x87, 0x44, 0x01, 0x00, 0x00);         // restore attacker+0x144
                asm.Label("ewr_skip");
                asm.B(0x32, 0xc0, 0x5f, 0x5e, 0x5d, 0x5b, 0x83, 0xc4, 0x08, 0xc2, 0x08, 0x00);

                // 7d. MAP-11: Base_CheckGridCollisions — floor division /40 + remove -1 off-by-one for strict '<' loops
                asm.Align(16);
                uint vaChkGridFloor = asm.Label("base_chkgrid_floor");
                asm.B(0x33, 0xed, 0x66, 0x8b, 0x68, 0x48);         // ebp = uVar7 (pv1.gridSize)
                asm.B(0x8b, 0x4f, 0x14);
                asm.B(0x2b, 0x8f, 0x74, 0x01, 0x00, 0x00);         // ecx = p1.x - p1.ox
                asm.CallAbs(vaFloorDiv40);
                asm.B(0x8b, 0xd8);                                 // ebx = p1_gx
                asm.B(0x8b, 0x4e, 0x14);
                asm.B(0x2b, 0x8e, 0x74, 0x01, 0x00, 0x00);         // ecx = pv1.x - pv1.ox
                asm.CallAbs(vaFloorDiv40);
                asm.B(0x2b, 0xd8);                                 // ebx = iVar6 = p1_gx - pv1_gx
                asm.B(0x89, 0x5c, 0x24, 0x20);                     // [esp+0x20] = iVar6
                asm.B(0x8b, 0x4f, 0x18);
                asm.B(0x2b, 0x8f, 0x78, 0x01, 0x00, 0x00);         // ecx = p1.y - p1.oy
                asm.CallAbs(vaFloorDiv40);
                asm.B(0x50);                                       // save p1_gy
                asm.B(0x8b, 0x4e, 0x18);
                asm.B(0x2b, 0x8e, 0x78, 0x01, 0x00, 0x00);         // ecx = pv1.y - pv1.oy
                asm.CallAbs(vaFloorDiv40);
                asm.B(0x5a);                                       // edx = p1_gy
                asm.B(0x2b, 0xd0);                                 // edx = iVar4 = p1_gy - pv1_gy
                asm.B(0x8b, 0xc2);                                 // eax = iVar4
                asm.B(0x8b, 0x54, 0x24, 0x4c);                     // edx = uVar3 (p1.gridSize)
                asm.JmpAbs(0x0041a9d7u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    // MAP-07: raise Map_FindNearestBase squared-distance limit 1,000,000 (1000px) -> 16,000,000 (4000px)
                    if (VerifyAndWrite(GetSig("map_nearest_base_rad"), new byte[] { 0x00, 0x24, 0xf4, 0x00 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("base_w2g_floor_x"), MakeJmpPatch(0x004184d9u, vaW2gX, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("base_w2g_floor_y"), MakeJmpPatch(0x004184ffu, vaW2gY, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("base_free_slot_c1"), MakeJmpWindow(GetSig("base_free_slot_c1"), vaFsC1, 4, 0), log)) ok++;
                    if (VerifyAndWrite(GetSig("base_free_slot_c2"), MakeJmpWindow(GetSig("base_free_slot_c2"), vaFsC2, 0, 4), log)) ok++;
                    if (VerifyAndWrite(GetSig("eval_wep_entry"), MakeJmpPatch(0x00419a50u, vaEvalEntry, 6), log)) ok++;
                    // Keep the original initialization at 419AB0. The stock
                    // second-slot loop at 419B77 branches directly to 419AB4,
                    // so the redirected 5-byte instruction must start there.
                    if (VerifyAndWrite(GetSig("eval_wep_save"), MakeJmpWindow(GetSig("eval_wep_save"), vaEvalSave, 4, 0), log)) ok++;
                    if (VerifyAndWrite(GetSig("eval_wep_restore"), MakeJmpPatch(0x00419b9bu, vaEvalRestore, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("base_chkgrid_floor"), MakeJmpPatch(0x0041a94bu, vaChkGridFloor, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("base_chkgrid_b1"), new byte[] { 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("base_chkgrid_b2"), new byte[] { 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("base_chkgrid_b3"), new byte[] { 0x8b, 0xcd, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("base_chkgrid_b4"), new byte[] { 0x8b, 0xd5, 0x90 }, log)) ok++;
                    if (ok == 13) applied.Add("fix_map_grid_minor(13/13)");
                    else log("WARN: fix_map_grid_minor partial=" + ok + "/13");
                });
            }
        }
    }
}
