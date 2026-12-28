using System;
using System.Collections.Generic;

namespace Lord2Patch
{
    public static partial class PatchEngine
    {
        private const uint GpDDraw = 0x0045dfd0u;
        private const uint GpDDPrimary = 0x0045dfd4u;
        private const uint GNetBuf = 0x0045aa45u;
        private const uint FnThingMgrGetById = 0x00433530u;
        private const uint FnThingMgrDeleteThing = 0x00433d00u;
        private const uint FnThingApplySpawnDamage = 0x004345e0u;
        private const uint FnStationMarkHpBarDirty = 0x00429660u;
        private const uint FnStationSetOwner = 0x004307a0u;
        private const uint FnDPlaySendPacket = 0x0043ff80u;
        private const uint FnMemMalloc = 0x00440fc0u;
        private const uint FnFclose = 0x00441ca0u;
        private const uint FnFwrite = 0x00442440u;
        private const uint FnFseek = 0x00442590u;
        private const uint FnStrncpy = 0x00442690u;
        private const uint IatMciSendCommandA = 0x00460510u;

        internal static readonly PatchSig[] ThingNetSignatures = new PatchSig[]
        {
            // P-NET-01 / NET-07: DPlay_ReceiveRoomPackets (0x00440000..0x00440120)
            new PatchSig("tn_dplay_recv_null",      0x00440000u, "83 ec 08 56 57"),
            new PatchSig("tn_dplay_recv_len",       0x00440026u, "c7 44 24 20 00 04 00 00 ff 51 64"),
            new PatchSig("tn_dplay_recv_err1",      0x00440078u, "b0 01 5f 5e"),
            new PatchSig("tn_dplay_recv_err2",      0x00440094u, "b0 01 5f 5e"),
            new PatchSig("tn_dplay_recv_err3",      0x004400cbu, "b0 01 5f 5e"),
            new PatchSig("tn_dplay_recv_err4",      0x004400e7u, "b0 01 5f 5e"),
            new PatchSig("tn_dplay_recv_err5",      0x00440103u, "b0 01 5f 5e"),
            new PatchSig("tn_dplay_recv_err_tail",  0x00440117u, "5f b0 01 5e 83 c4 08 c2 04 00"),

            // NET-05 / NET-09: MainGame_OnNetChangeUnit (avoids 0x0040afcd & 0x0040b431)
            new PatchSig("tn_net_op_minlen",        0x0040af98u, "33 c9 8a 0d 49 aa 45 00"),
            new PatchSig("tn_net_op08_bounds",      0x0040b04cu, "66 83 3d 61 aa 45 00 64"),
            new PatchSig("tn_net_op0d_guard",       0x0040b2d6u, "85 c0 74 0d 56 8b c8"),
            new PatchSig("tn_net_op0f_dedup",       0x0040b3a4u, "e8 87 81 02 00"),

            // NET-10: DirectPlay enumeration / selection safety (avoids 0x0043f6a0)
            new PatchSig("tn_dplay_enumsp_nul",     0x0043f5a5u, "e8 e6 30 00 00"),
            new PatchSig("tn_dplay_enumsess_chk",   0x0043f632u, "8b 74 24 08 25 ff ff 00 00 6a 50 8b 56 30"),
            new PatchSig("tn_dplay_enumsess_nul",   0x0043f64fu, "e8 3c 30 00 00"),
            new PatchSig("tn_dplay_selectsp_rel",   0x0043f8b9u, "85 c0 0f 85 8c 00 00 00"),
            new PatchSig("tn_dplay_enumsess_pdp",   0x0043fb31u, "8b 92 b4 11 00 00"),

            // THG-05: Thing_Spawn styleId bounds + defer spawn damage (avoids 0x00433cec)
            new PatchSig("tn_spawn_style_chk",      0x0043399au, "8a 44 24 48 8b 6c 24 44"),
            new PatchSig("tn_spawn_skip_early_dmg", 0x00433a09u, "33 c0 8a 46 06"),
            new PatchSig("tn_spawn_defer_dmg",      0x00433b1bu, "66 89 46 04 c6 06 01"),

            // THG-03 residual: easy-mode 2x damage SP-only (avoids 0x004347d0)
            new PatchSig("tn_dmg_easy_sp_only",     0x004347e7u, "8a 0d 2a a9 45 00"),

            // THG-06 / THG-07: InstantKill & Torpedo dirty bar + 0x0c sync + bubble throttle (avoids 0x00437a66)
            new PatchSig("tn_instakill_sync",       0x0043749du, "c7 40 50 00 00 00 00"),
            new PatchSig("tn_torpedo_bubble_cap",   0x00437ad5u, "e8 66 a7 00 00"),
            new PatchSig("tn_torpedo_kill_sync",    0x00437beeu, "c7 45 50 00 00 00 00"),

            // THG-08: CapturePod dist==0 capture & range<=0 self-destruct (avoids 0x004377ac)
            new PatchSig("tn_cappod_dist0",         0x00437781u, "66 85 db 0f 84 58 01 00 00"),
            new PatchSig("tn_cappod_range_die",     0x004378bcu, "77 28 8b 4c 24 14"),

            // THG-09: AntiAirMissile dist==0 & fuel exhaustion explode (avoids 0x004365cc)
            new PatchSig("tn_aa_dist0",             0x004366b2u, "66 85 ed 0f 84 81 01 00 00"),
            new PatchSig("tn_aa_fuel_exp",          0x004367beu, "89 4e 4c 85 c0 7e 77"),

            // AVS-03: Movie_Ctor NULL display/surface & StartTimer fail skip (avoids 0x0043f170)
            new PatchSig("tn_movie_null_disp",      0x0043f0f2u, "89 46 04 8b 0d d0 df 45 00 89 08"),
            new PatchSig("tn_movie_timer_fail",     0x0043f1aeu, "85 c0 75 16 68 ec 78 45 00"),

            // AVS-04 residual & AVS-07: AviPlayer_Open silent fallback & zero-chunks div guard
            new PatchSig("tn_avi_aud_open_silent",  0x0043ea99u, "85 c0 74 11 e8 d6 30 00 00"),
            new PatchSig("tn_avi_aud_ds_silent",    0x0043eb42u, "85 c0 74 11 e8 2d 30 00 00"),
            new PatchSig("tn_avi_div_chunks",       0x0043eaf9u, "8b 8b c0 00 00 00"),

            // AVS-05: MainGame_SaveAviTick float scaling & Restore/Lock failure guard
            new PatchSig("tn_saveavi_float",        0x0041b0b0u, "b8 67 66 66 66"),
            new PatchSig("tn_saveavi_lock_guard",   0x0041b12cu, "3d 1c 02 76 88 75 1d"),

            // AVS-06: BMP_SaveBuffer16ToFile malloc NULL check + 4B row pad + biSizeImage
            new PatchSig("tn_bmp_save_alloc",       0x0041b54fu, "8b c7 0f af c3 83 c4 04"),
            new PatchSig("tn_bmp_save_pad",         0x0041b608u, "33 ed 8b 54 24 68 8b 4c 24 6c"),
            new PatchSig("tn_bmp_save_imgsz",       0x0041b6a6u, "56 e8 f4 65 02 00"),

            // AVS-08: Bounded string copies + RIFF chunkSize wrap guard
            new PatchSig("tn_avistate_copy_cap",    0x00401ef7u, "83 c9 ff f2 ae f7 d1 2b f9"),
            new PatchSig("tn_wave_copy_cap",        0x0043dc0au, "83 c9 ff 33 c0 55 f2 ae f7 d1"),
            new PatchSig("tn_wave_strcat_cap",      0x0043dc40u, "75 28 bf b0 78 45 00"),
            new PatchSig("tn_wave_riff_guard",      0x0043dd9cu, "47 83 e7 fe 03 f7 3b f1 72 a8"),

            // AVS-09: AviPlayer_InitInterlaceMask surface & Lock guards
            new PatchSig("tn_avi_mask_null",        0x0043ebc2u, "89 87 ac 00 00 00 8b 90 a4 00 00 00"),
            new PatchSig("tn_avi_mask_lock",        0x0043ec29u, "8b d8 e8 60 f8 ff ff"),

            // AVS-10: PlayWaveSlot case-insensitive/.WAV dedup & MciMusic_Close flag reset
            new PatchSig("tn_playwave_ci",          0x00440c7du, "83 c0 04 8a 10 8a ca 3a 16 75 1c"),
            new PatchSig("tn_mci_close_clr",        0x0043f320u, "8a 41 26 84 c0 74 15"),
        };

        // Emits safe __stdcall helper: void SyncStationKill(void* station).
        // Preserves ebx, esi, edi, ebp. Calls Station_MarkHpBarDirty, and in Mode==3 sends opcode 0x0c (newHp=0)
        // when target.owner != 0 && target.owner != localPlayer && g_Net != 0 && g_Net->pDP != 0.
        private static uint EmitSyncStationKillHelper(Asm32 asm)
        {
            asm.Align(16);
            uint vaFn = asm.Label("tn_sync_kill_helper");
            asm.B(0x56);                               // push esi (save)
            asm.B(0x8b, 0x74, 0x24, 0x08);             // mov esi, [esp+8] (station*)
            asm.B(0x85, 0xf6);                         // test esi, esi
            asm.Je("tn_sk_ret");
            asm.B(0x8b, 0xce);                         // mov ecx, esi
            asm.CallAbs(FnStationMarkHpBarDirty);
            asm.B(0x8b, 0x0d); asm.U32(GMainGame);     // mov ecx, [GMainGame]
            asm.B(0x85, 0xc9);                         // test ecx, ecx
            asm.Je("tn_sk_ret");
            asm.B(0x80, 0x79, 0x08, 0x03);             // cmp byte [ecx+8], 3
            asm.Jne("tn_sk_ret");
            asm.B(0x8a, 0x56, 0x12);                   // mov dl, [esi+0x12] (targetOwner)
            asm.B(0x84, 0xd2);                         // test dl, dl
            asm.Je("tn_sk_ret");
            asm.B(0x8a, 0x41, 0x29);                   // mov al, [ecx+0x29] (localPlayer)
            asm.B(0x3a, 0xd0);                         // cmp dl, al
            asm.Je("tn_sk_ret");
            asm.B(0x8b, 0x0d); asm.U32(GNet);          // mov ecx, [GNet]
            asm.B(0x85, 0xc9);                         // test ecx, ecx
            asm.Je("tn_sk_ret");
            asm.B(0x83, 0xb9, 0xb4, 0x11, 0x00, 0x00, 0x00); // cmp dword [ecx+0x11b4], 0
            asm.Je("tn_sk_ret");
            // Build 16-byte opcode 0x0c packet on stack
            asm.B(0x83, 0xec, 0x10);                   // sub esp, 0x10
            asm.B(0xc7, 0x04, 0x24); asm.U32(0x12345678u); // [esp+0x00] = magic
            asm.B(0xc6, 0x44, 0x24, 0x04, 0x0c);       // [esp+0x04] = opcode 0x0c
            asm.B(0x88, 0x44, 0x24, 0x05);             // [esp+0x05] = sender (localPlayer)
            asm.B(0x88, 0x54, 0x24, 0x06);             // [esp+0x06] = targetOwner
            asm.B(0xc6, 0x44, 0x24, 0x07, 0x00);       // [esp+0x07] = pad 0
            asm.B(0x0f, 0xb7, 0x46, 0x02);             // movzx eax, word [esi+2] (station id)
            asm.B(0x89, 0x44, 0x24, 0x08);             // [esp+0x08] = stationId
            asm.B(0xc7, 0x44, 0x24, 0x0c, 0x00, 0x00, 0x00, 0x00); // [esp+0x0c] = newHp (0)
            asm.B(0x8b, 0xc4);                         // mov eax, esp
            asm.B(0x6a, 0x10);                         // push 0x10
            asm.B(0x50);                               // push eax
            asm.CallAbs(FnDPlaySendPacket);            // ecx = GNet
            asm.B(0x83, 0xc4, 0x10);                   // add esp, 0x10
            asm.Label("tn_sk_ret");
            asm.B(0x5e);                               // pop esi
            asm.B(0xc2, 0x04, 0x00);                   // ret 4
            return vaFn;
        }

        private static void EmitMovieCtorFailEpilogue(Asm32 asm, uint fnPostMessageA, bool postSkip)
        {
            asm.B(0xc6, 0x46, 0x0c, 0x00);             // mov byte [esi+0x0c], 0
            if (postSkip)
            {
                asm.B(0x6a, 0x00, 0x6a, 0x0d, 0x68); asm.U32(0x111u); // push 0; push 0x0d; push WM_COMMAND
                asm.B(0xff, 0x35); asm.U32(GHwnd);     // push dword [GHwnd]
                asm.B(0xb8); asm.U32(fnPostMessageA);
                asm.B(0xff, 0xd0);                     // call PostMessageA
            }
            asm.B(0x8b, 0x4c, 0x24, 0x08);             // mov ecx, [esp+0x08]
            asm.B(0x8b, 0xc6);                         // mov eax, esi
            asm.B(0x64, 0x89, 0x0d); asm.U32(0u);      // mov fs:[0], ecx
            asm.B(0x5e, 0x83, 0xc4, 0x10, 0xc2, 0x1c, 0x00); // pop esi; add esp, 0x10; ret 0x1c
        }

        internal static void ApplyFixes_ThingNet(
            Asm32 asm, PatchConfig cfg,
            List<string> applied, List<Action> patchJobs, Action<string> log)
        {
            // =========================================================================
            // 1. Multiplayer security: P-NET-01 / NET-07 / NET-05 / NET-09 / NET-10
            // =========================================================================
            if (cfg.FixMpSecurityInit)
            {
                asm.Align(4);
                uint vaLastNetRecvLen = asm.AddDataBytes(new byte[4]);
                uint vaEmptyByte = asm.AddDataBytes(new byte[] { 0, 0, 0, 0 });
                // Exact packet lengths sent by Lord2.exe for opcodes 0x05..0x11:
                // 0x05:8, 0x06:8, 0x07:56, 0x08:32, 0x09:16, 0x0a:44, 0x0b:24,
                // 0x0c:16, 0x0d:16, 0x0e:24, 0x0f:48, 0x10:12, 0x11:8
                uint vaOpcodeMinLen = asm.AddDataBytes(new byte[]
                {
                    8, 8, 56, 32, 16, 44, 24, 16, 16, 24, 48, 12, 8
                });

                // 1a. DPlay_ReceiveRoomPackets @ 0x00440000: NULL guard on this, outBuf, this+0x11b4
                asm.Align(16);
                uint vaRecvNull = asm.Label("tn_dplay_recv_null");
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.Je("tn_rn_fail");
                asm.B(0x83, 0x7c, 0x24, 0x04, 0x00);       // cmp dword [esp+4], 0
                asm.Je("tn_rn_fail");
                asm.B(0x83, 0xb9, 0xb4, 0x11, 0x00, 0x00, 0x00); // cmp dword [ecx+0x11b4], 0
                asm.Je("tn_rn_fail");
                asm.B(0x83, 0xec, 0x08, 0x56, 0x57);       // sub esp, 8; push esi; push edi
                asm.JmpAbs(0x00440005u);
                asm.Label("tn_rn_fail");
                asm.B(0x32, 0xc0, 0xc2, 0x04, 0x00);       // xor al, al; ret 4

                // 1b. DPlay_ReceiveRoomPackets @ 0x00440026: save actual dwDataSize & guard short/SESSIONLOST system msgs
                asm.Align(16);
                uint vaRecvLen = asm.Label("tn_dplay_recv_len");
                asm.B(0xc7, 0x44, 0x24, 0x20); asm.U32(0x400u); // mov dword [esp+0x20], 0x400
                asm.B(0xff, 0x51, 0x64);                   // call [ecx+0x64] (Receive, ret 0x18)
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Js("tn_rl_err");
                asm.B(0x8b, 0x54, 0x24, 0x08);             // mov edx, [esp+0x08] (dwDataSize)
                asm.B(0x89, 0x15); asm.U32(vaLastNetRecvLen);
                // If system message (idFrom == 0), guard dwDataSize < 4 and break loop on DPSYS_SESSIONLOST (0x103)
                asm.B(0x83, 0x7c, 0x24, 0x14, 0x00);       // cmp dword [esp+0x14], 0
                asm.Jne("tn_rl_cont");
                asm.B(0x83, 0xfa, 0x04);                   // cmp edx, 4
                asm.Jb("tn_rl_sys_ret2");
                asm.B(0x81, 0x3f); asm.U32(0x103u);        // cmp dword [edi], DPSYS_SESSIONLOST
                asm.Je("tn_rl_sys_ret0");
                asm.JmpAbs(0x00440031u);
                asm.Label("tn_rl_err");
                asm.B(0xc7, 0x05); asm.U32(vaLastNetRecvLen); asm.U32(0u);
                asm.Label("tn_rl_cont");
                asm.JmpAbs(0x00440031u);
                asm.Label("tn_rl_sys_ret2");
                asm.B(0xb0, 0x02, 0x5f, 0x5e, 0x83, 0xc4, 0x08, 0xc2, 0x04, 0x00);
                asm.Label("tn_rl_sys_ret0");
                asm.B(0x32, 0xc0, 0x5f, 0x5e, 0x83, 0xc4, 0x08, 0xc2, 0x04, 0x00);

                // 1c. DPlay_ReceiveRoomPackets @ 0x00440117 (P-NET-01): non-DP_OK -> 0; DP_OK with len>=6 -> 1
                asm.Align(16);
                uint vaRecvTail = asm.Label("tn_dplay_recv_err_tail");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Jne("tn_rt_fail");
                asm.B(0x83, 0x3d); asm.U32(vaLastNetRecvLen); asm.B(0x06); // cmp [len], 6
                asm.Jb("tn_rt_fail");
                asm.B(0x5f, 0xb0, 0x01, 0x5e, 0x83, 0xc4, 0x08, 0xc2, 0x04, 0x00); // return 1
                asm.Label("tn_rt_fail");
                asm.B(0x5f, 0x32, 0xc0, 0x5e, 0x83, 0xc4, 0x08, 0xc2, 0x04, 0x00); // return 0

                // 1d. MainGame_OnNetChangeUnit @ 0x0040af98: opcode min-length validation
                asm.Align(16);
                uint vaOpMinLen = asm.Label("tn_net_op_minlen");
                asm.B(0x33, 0xc9);                         // xor ecx, ecx
                asm.B(0x8a, 0x0d); asm.U32(GNetBuf + 4u);  // mov cl, [0x45aa49] (opcode)
                asm.B(0x8d, 0x41, 0xfb);                   // lea eax, [ecx - 5]
                asm.B(0x83, 0xf8, 0x0c);                   // cmp eax, 0x0c
                asm.JccAbs(0x87, 0x0040af68u);             // ja next_pkt
                asm.B(0x0f, 0xb6, 0x90); asm.U32(vaOpcodeMinLen); // movzx edx, byte [vaOpcodeMinLen + eax]
                asm.B(0x39, 0x15); asm.U32(vaLastNetRecvLen);     // cmp [vaLastNetRecvLen], edx
                asm.JccAbs(0x82, 0x0040af68u);             // jb next_pkt
                asm.JmpAbs(0x0040afa0u);

                // 1e. MainGame_OnNetChangeUnit case 0x08 @ 0x0040b04c: validate styleId < 255 (& < station count) and owner < 8
                asm.Align(16);
                uint vaOp08Bounds = asm.Label("tn_net_op08_bounds");
                asm.B(0x80, 0xfa, 0xff);                   // cmp dl, 0xff (styleId)
                asm.JccAbs(0x83, 0x0040af68u);             // jae next_pkt
                asm.B(0x80, 0xfe, 0x08);                   // cmp dh, 8 (owner)
                asm.JccAbs(0x83, 0x0040af68u);             // jae next_pkt
                asm.B(0x50);                               // push eax (preserve id)
                asm.B(0xa1); asm.U32(GStationMgr);         // mov eax, [GStationMgr]
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Je("tn_op08_bad");
                asm.B(0x51);                               // push ecx
                asm.B(0x0f, 0xb6, 0xca);                   // movzx ecx, dl
                asm.B(0x66, 0x3b, 0x08);                   // cmp cx, word [eax]
                asm.B(0x59);                               // pop ecx
                asm.Jae("tn_op08_bad");
                asm.B(0x58);                               // pop eax
                asm.B(0x66, 0x83, 0x3d); asm.U32(GNetBuf + 0x1cu); asm.B(0x64); // cmp word [0x45aa61], 100
                asm.JmpAbs(0x0040b054u);
                asm.Label("tn_op08_bad");
                asm.B(0x58);                               // pop eax
                asm.JmpAbs(0x0040af68u);

                // 1f. MainGame_OnNetChangeUnit case 0x0d @ 0x0040b2d6: skip on NULL or owner >= 8 (no Error_LogAndExit)
                asm.Align(16);
                uint vaOp0dGuard = asm.Label("tn_net_op0d_guard");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x84, 0x0040af68u);             // je next_pkt
                asm.B(0x83, 0xfe, 0x08);                   // cmp esi, 8
                asm.JccAbs(0x83, 0x0040af68u);             // jae next_pkt
                asm.B(0x56, 0x8b, 0xc8);                   // push esi; mov ecx, eax
                asm.JmpAbs(0x0040b2ddu);

                // 1g. MainGame_OnNetChangeUnit case 0x0f @ 0x0040b3a4 (NET-05 + NET-09):
                //     destroy existing Thing with same id, validate styleId < 50 & < *g_ThingMgr
                asm.Align(16);
                uint vaOp0fDedup = asm.Label("tn_net_op0f_dedup");
                asm.CallAbs(FnThingMgrGetById);            // ret 4; eax = existing Thing* or 0
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Je("tn_op0f_chk_style");
                asm.B(0x50);                               // push eax (save for FnDelete)
                asm.B(0x8b, 0xc8);                         // mov ecx, eax
                asm.CallAbs(FnThingMgrDeleteThing);        // __thiscall (thing)
                asm.CallAbs(FnDelete);                     // __cdecl FnDelete(thing) (arg already pushed)
                asm.B(0x83, 0xc4, 0x04);                   // add esp, 4
                asm.Label("tn_op0f_chk_style");
                asm.B(0x0f, 0xb6, 0x05); asm.U32(GNetBuf + 0x10u); // movzx eax, byte [0x45aa55] (styleId)
                asm.B(0x83, 0xf8, 0x32);                   // cmp eax, 50
                asm.JccAbs(0x83, 0x0040af68u);             // jae next_pkt
                asm.B(0x8b, 0x0d); asm.U32(GThingMgr);     // mov ecx, [GThingMgr]
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.JccAbs(0x84, 0x0040af68u);             // je next_pkt
                asm.B(0x66, 0x3b, 0x01);                   // cmp ax, word [ecx]
                asm.JccAbs(0x83, 0x0040af68u);             // jae next_pkt
                asm.JmpAbs(0x0040b3a9u);

                // 1h. DPlay_EnumSPsCallback @ 0x0043f5a5: force NUL terminator at dst[0x50]
                asm.Align(16);
                uint vaEnumSpNul = asm.Label("tn_dplay_enumsp_nul");
                asm.CallAbs(FnStrncpy);                    // returns dst in eax
                asm.B(0xc6, 0x40, 0x50, 0x00);             // mov byte [eax+0x50], 0
                asm.JmpAbs(0x0043f5aau);

                // 1i. DPlay_EnumSessionsCallback @ 0x0043f632 & 0x0043f64f: NULL check + NUL term
                asm.Align(16);
                uint vaEnumSessChk = asm.Label("tn_dplay_enumsess_chk");
                asm.B(0x8b, 0x74, 0x24, 0x08);             // mov esi, [esp+8] (lpSessionDesc)
                asm.B(0x85, 0xf6);                         // test esi, esi
                asm.Je("tn_es_ret0");
                asm.B(0x8b, 0x56, 0x30);                   // mov edx, [esi+0x30] (lpszSessionNameA)
                asm.B(0x85, 0xd2);                         // test edx, edx
                asm.Jne("tn_es_ok");
                asm.B(0xba); asm.U32(vaEmptyByte);         // mov edx, ""
                asm.Label("tn_es_ok");
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);       // and eax, 0xffff
                asm.B(0x6a, 0x50);                         // push 0x50
                asm.JmpAbs(0x0043f640u);
                asm.Label("tn_es_ret0");
                asm.B(0x33, 0xc0, 0x5e, 0xc2, 0x10, 0x00); // xor eax, eax; pop esi; ret 0x10

                asm.Align(16);
                uint vaEnumSessNul = asm.Label("tn_dplay_enumsess_nul");
                asm.CallAbs(FnStrncpy);                    // returns dst in eax
                asm.B(0xc6, 0x40, 0x50, 0x00);             // mov byte [eax+0x50], 0
                asm.JmpAbs(0x0043f654u);

                // 1j. DPlay_SelectSP @ 0x0043f8b9: Release initial IDirectPlay* on QueryInterface failure
                asm.Align(16);
                uint vaSelectSpRel = asm.Label("tn_dplay_selectsp_rel");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x84, 0x0043f8c1u);             // je qi_ok
                asm.B(0x8b, 0x4c, 0x24, 0x14);             // mov ecx, [esp+0x14]
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.JccAbs(0x84, 0x0043f94du);             // je fail_ret (0x43f94d: pop edi; pop esi; pop ebp; xor al,al; pop ebx; ret 4)
                asm.B(0x8b, 0x11);                         // mov edx, [ecx]
                asm.B(0x51);                               // push ecx
                asm.B(0xff, 0x52, 0x08);                   // call [edx+8] (Release)
                asm.B(0xc7, 0x44, 0x24, 0x14); asm.U32(0u);// clear local ptr
                asm.JmpAbs(0x0043f94du);

                // 1k. DPlay_EnumSessions @ 0x0043fb31: NULL guard on this+0x11b4
                asm.Align(16);
                uint vaEnumSessPdp = asm.Label("tn_dplay_enumsess_pdp");
                asm.B(0x8b, 0x92, 0xb4, 0x11, 0x00, 0x00); // mov edx, [edx+0x11b4]
                asm.B(0x85, 0xd2);                         // test edx, edx
                asm.Je("tn_esp_fail");
                asm.JmpAbs(0x0043fb37u);
                asm.Label("tn_esp_fail");
                asm.B(0x32, 0xc0, 0x5f, 0x83, 0xc4, 0x50, 0xc3); // xor al,al; pop edi; add esp,0x50; ret

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_null"), MakeJmpPatch(0x00440000u, vaRecvNull, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_len"), MakeJmpPatch(0x00440026u, vaRecvLen, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_err1"), new byte[] { 0x32, 0xc0, 0x5f, 0x5e }, log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_err2"), new byte[] { 0x32, 0xc0, 0x5f, 0x5e }, log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_err3"), new byte[] { 0x32, 0xc0, 0x5f, 0x5e }, log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_err4"), new byte[] { 0x32, 0xc0, 0x5f, 0x5e }, log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_err5"), new byte[] { 0x32, 0xc0, 0x5f, 0x5e }, log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_recv_err_tail"), MakeJmpPatch(0x00440117u, vaRecvTail, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_net_op_minlen"), MakeJmpPatch(0x0040af98u, vaOpMinLen, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_net_op08_bounds"), MakeJmpPatch(0x0040b04cu, vaOp08Bounds, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_net_op0d_guard"), MakeJmpPatch(0x0040b2d6u, vaOp0dGuard, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_net_op0f_dedup"), MakeJmpPatch(0x0040b3a4u, vaOp0fDedup, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_enumsp_nul"), MakeJmpPatch(0x0043f5a5u, vaEnumSpNul, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_enumsess_chk"), MakeJmpPatch(0x0043f632u, vaEnumSessChk, 14), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_enumsess_nul"), MakeJmpPatch(0x0043f64fu, vaEnumSessNul, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_selectsp_rel"), MakeJmpPatch(0x0043f8b9u, vaSelectSpRel, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_dplay_enumsess_pdp"), MakeJmpPatch(0x0043fb31u, vaEnumSessPdp, 6), log)) ok++;
                    if (ok > 0) applied.Add("tn_mp_security(" + ok + "/17)");
                });
            }

            // =========================================================================
            // 2. THG-05: Thing_Spawn styleId bounds & defer spawn damage past dedup/alloc
            // =========================================================================
            if (cfg.FixSpawnUaf)
            {
                asm.Align(16);
                uint vaSpawnStyle = asm.Label("tn_spawn_style_chk");
                asm.B(0x0f, 0xb6, 0x44, 0x24, 0x48);       // movzx eax, byte [esp+0x48] (styleId)
                asm.B(0x8b, 0x0d); asm.U32(GThingMgr);     // mov ecx, [GThingMgr]
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.JccAbs(0x84, 0x00433cd8u);             // je cleanup_fail
                asm.B(0x66, 0x3b, 0x01);                   // cmp ax, word [ecx]
                asm.JccAbs(0x83, 0x00433cd8u);             // jae cleanup_fail
                asm.B(0x8b, 0x6c, 0x24, 0x44);             // mov ebp, [esp+0x44]
                asm.JmpAbs(0x004339a2u);

                asm.Align(16);
                uint vaSpawnDefer = asm.Label("tn_spawn_defer_dmg");
                // Only the successful allocation path assigns a slot and activates
                // the object. Other paths branch directly to the shared check at
                // 433B22, which must remain a complete original instruction.
                asm.B(0x66, 0x89, 0x46, 0x04);             // mov word [esi+4], ax
                asm.B(0xc6, 0x06, 0x01);                   // mov byte [esi], 1 (active)
                asm.B(0x0f, 0xb6, 0x46, 0x06);             // movzx eax, byte [esi+6] (styleId)
                asm.B(0x8d, 0x14, 0x80);                   // lea edx, [eax+eax*4] (*5)
                asm.B(0x8b, 0x45, 0x04);                   // mov eax, [ebp+4] (Thingbk base)
                asm.B(0x8d, 0x04, 0xd0);                   // lea eax, [eax+edx*8] (Thingbk[styleId])
                asm.B(0xf6, 0x40, 0x04, 0x01);             // test byte [eax+4], 1 (flags & 1)
                asm.Je("tn_sd_skip");
                asm.B(0x0f, 0xb7, 0x48, 0x20);             // movzx ecx, word [eax+0x20] (arg4: dmg)
                asm.B(0x8b, 0x56, 0x14);                   // mov edx, [esi+0x14] (arg3: z)
                asm.B(0x51, 0x52, 0x57, 0x53);             // push ecx; push edx; push edi(y); push ebx(x)
                asm.B(0x8b, 0xce);                         // mov ecx, esi
                asm.CallAbs(FnThingApplySpawnDamage);      // __thiscall (x, y, z, dmg), ret 0x10
                asm.Label("tn_sd_skip");
                asm.JmpAbs(0x00433b22u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("tn_spawn_style_chk"), MakeJmpPatch(0x0043399au, vaSpawnStyle, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_spawn_skip_early_dmg"), MakeJmpPatch(0x00433a09u, 0x00433a34u, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_spawn_defer_dmg"), MakeJmpPatch(0x00433b1bu, vaSpawnDefer, 7), log)) ok++;
                    if (ok > 0) applied.Add("tn_spawn_bounds_dmg(" + ok + "/3)");
                });
            }

            // =========================================================================
            // 3. THG-03 / THG-06 / THG-07 / THG-08 / THG-09
            // =========================================================================
            if (cfg.FixSimMinor || cfg.FixMp0x0cSender)
            {
                uint vaSyncKillFn = EmitSyncStationKillHelper(asm);

                // THG-06: Thing_TickInstantKillTrigger @ 0x0043749d
                asm.Align(16);
                uint vaInstaKill = asm.Label("tn_instakill_sync");
                asm.B(0xc7, 0x40, 0x50, 0x00, 0x00, 0x00, 0x00); // mov dword [eax+0x50], 0
                asm.B(0x50);                                     // push eax (station*)
                asm.CallAbs(vaSyncKillFn);                       // stdcall ret 4
                asm.JmpAbs(0x004374a4u);

                // THG-07: Thing_TickTorpedo kill @ 0x00437bee
                asm.Align(16);
                uint vaTorpKill = asm.Label("tn_torpedo_kill_sync");
                asm.B(0xc7, 0x45, 0x50, 0x00, 0x00, 0x00, 0x00); // mov dword [ebp+0x50], 0
                asm.B(0x55);                                     // push ebp (station*)
                asm.CallAbs(vaSyncKillFn);                       // stdcall ret 4
                asm.JmpAbs(0x00437bf5u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("tn_instakill_sync"), MakeJmpPatch(0x0043749du, vaInstaKill, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_torpedo_kill_sync"), MakeJmpPatch(0x00437beeu, vaTorpKill, 7), log)) ok++;
                    if (ok > 0) applied.Add("tn_kill_sync(" + ok + "/2)");
                });
            }

            if (cfg.FixSimMinor)
            {
                uint fnGetTickCount = ResolveProc("kernel32.dll", "GetTickCount");

                asm.Align(4);
                uint vaTorpIds = asm.AddDataBytes(new byte[16 * 2]);    // 16 ushort slots
                uint vaTorpLastMs = asm.AddDataBytes(new byte[16 * 4]); // 16 dword timestamps

                // THG-03 residual: disable easy-mode 2x dmg in Mode==3 multiplayer
                asm.Align(16);
                uint vaDmgEasy = asm.Label("tn_dmg_easy_sp_only");
                asm.B(0x8a, 0x0d, 0x2a, 0xa9, 0x45, 0x00); // mov cl, [0x45a92a]
                asm.B(0x80, 0x7f, 0x08, 0x03);             // cmp byte [edi+8], 3
                asm.Jne("tn_de_done");
                asm.B(0xb1, 0x01);                         // mov cl, 1 (skip 2x branch)
                asm.Label("tn_de_done");
                asm.JmpAbs(0x004347edu);

                // THG-07: throttle torpedo bubble (Thing 18) spawn to >=50ms per torpedo ID
                asm.Align(16);
                uint vaTorpBubble = asm.Label("tn_torpedo_bubble_cap");
                asm.B(0xb8); asm.U32(fnGetTickCount);
                asm.B(0xff, 0xd0);                         // eax = nowMs
                asm.B(0x0f, 0xb7, 0x4e, 0x04);             // movzx ecx, word [esi+4] (thingId)
                asm.B(0x8b, 0xd1);                         // mov edx, ecx
                asm.B(0x83, 0xe2, 0x0f);                   // and edx, 0x0f (slot 0..15)
                asm.B(0x66, 0x3b, 0x0c, 0x55); asm.U32(vaTorpIds);    // cmp cx, word [vaTorpIds + edx*2]
                asm.Jne("tn_tb_emit");
                asm.B(0x8b, 0xc8);                         // mov ecx, eax
                asm.B(0x2b, 0x0c, 0x95); asm.U32(vaTorpLastMs);       // sub ecx, dword [vaTorpLastMs + edx*4]
                asm.B(0x83, 0xf9, 0x32);                   // cmp ecx, 50
                asm.Jae("tn_tb_emit");
                asm.B(0x83, 0xc4, 0x04);                   // add esp, 4 (pop pushed 0x58)
                asm.JmpAbs(0x00437b1fu);                   // skip bubble -> test ebx, ebx
                asm.Label("tn_tb_emit");
                asm.B(0x0f, 0xb7, 0x4e, 0x04);             // movzx ecx, word [esi+4]
                asm.B(0x66, 0x89, 0x0c, 0x55); asm.U32(vaTorpIds);    // mov [vaTorpIds + edx*2], cx
                asm.B(0x89, 0x04, 0x95); asm.U32(vaTorpLastMs);       // mov [vaTorpLastMs + edx*4], eax
                asm.CallAbs(FnNew);                        // original call FnNew(0x58)
                asm.JmpAbs(0x00437adau);

                // THG-08: CapturePod dist==0 capture & range<=0 self-destruct
                asm.Align(16);
                uint vaCapDist0 = asm.Label("tn_cappod_dist0");
                asm.B(0x66, 0x85, 0xdb);                   // test bx, bx
                asm.JccAbs(0x85, 0x0043778au);             // jne normal steering
                asm.B(0xc6, 0x46, 0x01, 0x01);             // mov byte [esi+1], 1
                asm.B(0x8b, 0x4c, 0x24, 0x14);             // mov ecx, [esp+0x14] (targetStation)
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.JccAbs(0x84, 0x004378dau);             // je epilog
                asm.B(0x66, 0x83, 0x7e, 0x18, 0x08);       // cmp word [esi+0x18], 8
                asm.JccAbs(0x83, 0x004378dau);             // jae epilog
                asm.B(0x0f, 0xb6, 0x56, 0x18);             // movzx edx, byte [esi+0x18]
                asm.B(0x52);                               // push edx
                asm.CallAbs(FnStationSetOwner);            // __thiscall (newOwner), ret 4
                asm.JmpAbs(0x004378dau);

                asm.Align(16);
                uint vaCapRngDie = asm.Label("tn_cappod_range_die");
                asm.Jbe("tn_crd_hit");
                asm.B(0x83, 0x7e, 0x4c, 0x00);             // cmp dword [esi+0x4c], 0
                asm.JccAbs(0x8e, 0x004378e2u);             // jle set dead=1 & return
                asm.JmpAbs(0x004378e6u);                   // else keep flying
                asm.Label("tn_crd_hit");
                asm.B(0x8b, 0x4c, 0x24, 0x14);             // mov ecx, [esp+0x14]
                asm.JmpAbs(0x004378c2u);

                // THG-09: AntiAirMissile dist==0 & fuel exhaustion trigger explosion
                asm.Align(16);
                uint vaAaDist0 = asm.Label("tn_aa_dist0");
                asm.B(0x66, 0x85, 0xed);                   // test bp, bp
                asm.JccAbs(0x85, 0x004366bbu);             // jne normal steering
                asm.B(0x8a, 0x4e, 0x06);                   // mov cl, [esi+6]
                asm.JmpAbs(0x004367e1u);                   // spawn AA explosion

                asm.Align(16);
                uint vaAaFuelExp = asm.Label("tn_aa_fuel_exp");
                asm.B(0x89, 0x4e, 0x4c);                   // mov [esi+0x4c], ecx
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Jg("tn_aaf_ok");
                asm.B(0x8a, 0x4e, 0x06);                   // mov cl, [esi+6]
                asm.JmpAbs(0x004367e1u);                   // spawn AA explosion
                asm.Label("tn_aaf_ok");
                asm.JmpAbs(0x004367c5u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("tn_dmg_easy_sp_only"), MakeJmpPatch(0x004347e7u, vaDmgEasy, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_torpedo_bubble_cap"), MakeJmpPatch(0x00437ad5u, vaTorpBubble, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_cappod_dist0"), MakeJmpPatch(0x00437781u, vaCapDist0, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_cappod_range_die"), MakeJmpPatch(0x004378bcu, vaCapRngDie, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_aa_dist0"), MakeJmpPatch(0x004366b2u, vaAaDist0, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_aa_fuel_exp"), MakeJmpPatch(0x004367beu, vaAaFuelExp, 7), log)) ok++;
                    if (ok > 0) applied.Add("tn_sim_minor(" + ok + "/6)");
                });
            }

            // =========================================================================
            // 4. AVI / SaveAvi / BMP / Wave / MCI
            // =========================================================================
            if (cfg.SkipAviOnError || cfg.FixAviTimerRace)
            {
                uint fnPostMessageA = ResolveProc("user32.dll", "PostMessageA");

                // AVS-03 part 1: Movie_Ctor @ 0x0043f0f2 (AviDisplay_Ctor NULL or CreateSurface NULL)
                asm.Align(16);
                uint vaMovieNullDisp = asm.Label("tn_movie_null_disp");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Je("tn_mnd_fail");
                asm.B(0x83, 0x78, 0x08, 0x00);             // cmp dword [eax+8], 0 (LPDIRECTDRAWSURFACE)
                asm.Je("tn_mnd_fail");
                asm.B(0x89, 0x46, 0x04);                   // mov [esi+4], eax
                asm.B(0x8b, 0x0d); asm.U32(GpDDraw);       // mov ecx, [GpDDraw]
                asm.B(0x89, 0x08);                         // mov [eax], ecx
                asm.JmpAbs(0x0043f0fdu);
                asm.Label("tn_mnd_fail");
                EmitMovieCtorFailEpilogue(asm, fnPostMessageA, cfg.SkipAviOnError);

                // AVS-03 part 2: Movie_Ctor @ 0x0043f1ae (StartTimer failed -> graceful skip when SkipAviOnError)
                asm.Align(16);
                uint vaMovieTimerFail = asm.Label("tn_movie_timer_fail");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x85, 0x0043f1c8u);             // jne ok (set [esi+0x0c]=1 & return)
                EmitMovieCtorFailEpilogue(asm, fnPostMessageA, cfg.SkipAviOnError);

                // AVS-04 residual: AviPlayer_Open @ 0x0043ea99 (no audio track -> silent video)
                asm.Align(16);
                uint vaAviAudSilent = asm.Label("tn_avi_aud_open_silent");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x84, 0x0043eaaeu);             // je open_ok
                asm.B(0xc7, 0x83, 0x90, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00); // [ebx+0x190] = 0
                asm.B(0xc7, 0x83, 0x20, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00); // [ebx+0x220] = 0
                asm.B(0xc7, 0x83, 0x24, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00); // [ebx+0x224] = 0
                asm.JmpAbs(0x0043eb57u);                   // return 1 (silent)

                // AVS-04 residual: AviPlayer_Open @ 0x0043eb42 (CreateSoundBuffer failed -> release audio stream & silent video)
                asm.Align(16);
                uint vaAviDsSilent = asm.Label("tn_avi_aud_ds_silent");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x84, 0x0043eb57u);             // je return 1
                asm.B(0x8b, 0x83, 0x90, 0x01, 0x00, 0x00); // mov eax, [ebx+0x190]
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Je("tn_ads_clr");
                asm.B(0x50);                               // push eax
                asm.CallAbs(0x00441b7eu);                  // AVIStreamRelease
                asm.Label("tn_ads_clr");
                asm.B(0xc7, 0x83, 0x90, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00); // [ebx+0x190] = 0
                asm.B(0xc7, 0x83, 0x20, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00); // [ebx+0x220] = 0
                asm.B(0xc7, 0x83, 0x24, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00); // [ebx+0x224] = 0
                asm.JmpAbs(0x0043eb57u);                   // return 1 (CloseStreams calls AVIFileExit once)

                // AVS-07: AviPlayer_Open @ 0x0043eaf9 (chunks == 0 -> clamp to 1)
                asm.Align(16);
                uint vaAviDivChunks = asm.Label("tn_avi_div_chunks");
                asm.B(0x8b, 0x8b, 0xc0, 0x00, 0x00, 0x00); // mov ecx, [ebx+0xc0]
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.Jne("tn_adc_ok");
                asm.B(0x41);                               // inc ecx
                asm.Label("tn_adc_ok");
                asm.JmpAbs(0x0043eaffu);

                // AVS-09: AviPlayer_InitInterlaceMask @ 0x0043ebc2 & 0x0043ec29
                asm.Align(16);
                uint vaAviMaskNull = asm.Label("tn_avi_mask_null");
                asm.B(0x89, 0x87, 0xac, 0x00, 0x00, 0x00); // mov [edi+0xac], eax
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x84, 0x0043ec5du);             // je epilog
                asm.B(0x8b, 0x90, 0xa4, 0x00, 0x00, 0x00); // mov edx, [eax+0xa4]
                asm.B(0x85, 0xd2);                         // test edx, edx
                asm.JccAbs(0x84, 0x0043ec5du);             // je epilog
                asm.JmpAbs(0x0043ebceu);

                asm.Align(16);
                uint vaAviMaskLock = asm.Label("tn_avi_mask_lock");
                asm.B(0x8b, 0xd8);                         // mov ebx, eax
                asm.CallAbs(0x0043e490u);                  // AviDDrawSurf_Lock (returns HRESULT: 0=OK)
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x85, 0x0043ec5du);             // jne epilog (Lock failed)
                asm.JmpAbs(0x0043ec30u);

                // AVS-05: MainGame_SaveAviTick float scaling + Restore/Lock failure guard
                asm.Align(8);
                uint vaF64_320 = asm.AddDataBytes(BitConverter.GetBytes(320.0));
                uint vaF64_200 = asm.AddDataBytes(BitConverter.GetBytes(200.0));

                asm.Align(16);
                uint vaSaveAviFloat = asm.Label("tn_saveavi_float");
                asm.B(0x0f, 0xb7, 0x47, 0x08);             // movzx eax, word [edi+8] (viewW)
                asm.B(0x50);                               // push eax
                asm.B(0xdb, 0x04, 0x24);                   // fild dword [esp]
                asm.B(0xdc, 0x35); asm.U32(vaF64_320);     // fdiv qword [320.0]
                asm.B(0xdd, 0x5c, 0x24, 0x1c);             // fstp qword [esp+0x1c] (esp0+0x18)
                asm.B(0x83, 0xc4, 0x04);                   // add esp, 4
                asm.B(0x0f, 0xb7, 0x47, 0x0a);             // movzx eax, word [edi+10] (viewH)
                asm.B(0x50);                               // push eax
                asm.B(0xdb, 0x04, 0x24);                   // fild dword [esp]
                asm.B(0xdc, 0x35); asm.U32(vaF64_200);     // fdiv qword [200.0]
                asm.B(0xdd, 0x5c, 0x24, 0x24);             // fstp qword [esp+0x24] (esp0+0x20)
                asm.B(0x83, 0xc4, 0x04);                   // add esp, 4
                asm.B(0x6a, 0x00, 0x6a, 0x00);             // push 0; push 0 (Lock args 5 & 4)
                asm.B(0x8b, 0x86, 0xd4, 0x0b, 0x00, 0x00); // mov eax, [esi+0xbd4] (frameIdx)
                asm.B(0x8b, 0xb6, 0xd8, 0x0b, 0x00, 0x00); // mov esi, [esi+0xbd8] (bufBase)
                asm.B(0xc7, 0x44, 0x24, 0x30); asm.U32(0x6cu); // mov dword [esp+0x30], 0x6c
                asm.B(0x69, 0xd0); asm.U32(0x1f400u);      // imul edx, eax, 0x1f400
                asm.B(0x03, 0xf2);                         // add esi, edx
                asm.B(0xa1); asm.U32(GpDDPrimary);         // mov eax, [GpDDPrimary]
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.Je("tn_saf_bail");
                asm.B(0x8b, 0x08);                         // mov ecx, [eax]
                asm.JmpAbs(0x0041b121u);
                asm.Label("tn_saf_bail");
                asm.B(0x83, 0xc4, 0x08);                   // add esp, 8 (pop 2 Lock args)
                asm.B(0x32, 0xc0);                         // xor al, al
                asm.JmpAbs(0x0041b090u);

                asm.Align(16);
                uint vaSaveAviLock = asm.Label("tn_saveavi_lock_guard");
                asm.B(0xbb); asm.U32(3u);                  // mov ebx, 3 (max retries)
                asm.Label("tn_sal_chk");
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x84, 0x0041b150u);             // je lock_ok
                asm.B(0x3d); asm.U32(0x8876021cu);         // cmp eax, DDERR_SURFACELOST
                asm.Jne("tn_sal_fail");
                asm.B(0x4b);                               // dec ebx
                asm.Js("tn_sal_fail");
                asm.B(0xa1); asm.U32(GpDDPrimary);         // mov eax, [GpDDPrimary]
                asm.B(0x85, 0xc0);
                asm.Je("tn_sal_fail");
                asm.B(0x8b, 0x08);                         // mov ecx, [eax]
                asm.B(0x50);                               // push eax
                asm.B(0xff, 0x51, 0x6c);                   // call [ecx+0x6c] (Restore)
                asm.B(0xa1); asm.U32(GpDDPrimary);         // mov eax, [GpDDPrimary]
                asm.B(0x85, 0xc0);
                asm.Je("tn_sal_fail");
                asm.B(0x8b, 0x08);                         // mov ecx, [eax]
                asm.B(0x6a, 0x00, 0x6a, 0x00);             // push 0; push 0
                asm.B(0x8d, 0x54, 0x24, 0x30);             // lea edx, [esp+0x30]
                asm.B(0x52, 0x6a, 0x00, 0x50);             // push edx; push 0; push eax
                asm.B(0xff, 0x51, 0x64);                   // call [ecx+0x64] (Lock)
                asm.Jmp("tn_sal_chk");
                asm.Label("tn_sal_fail");
                asm.B(0x32, 0xc0);                         // xor al, al
                asm.JmpAbs(0x0041b090u);

                // AVS-06: BMP_SaveBuffer16ToFile malloc NULL check + 4B row pad + biSizeImage
                asm.Align(4);
                uint vaBmpImgSize = asm.AddDataBytes(new byte[4]);

                asm.Align(16);
                uint vaBmpAlloc = asm.Label("tn_bmp_save_alloc");
                asm.B(0x8d, 0x04, 0x5b);                   // lea eax, [ebx+ebx*2] (w*3)
                asm.B(0x83, 0xc0, 0x03);                   // add eax, 3
                asm.B(0x83, 0xe0, 0xfc);                   // and eax, -4 (rowStride)
                asm.B(0x0f, 0xaf, 0xc7);                   // imul eax, edi (totalBytes)
                asm.B(0x83, 0xc4, 0x04);                   // add esp, 4 (pop ftell arg)
                asm.B(0xa3); asm.U32(vaBmpImgSize);        // save biSizeImage
                asm.B(0xb9); asm.U32(GEngine);             // mov ecx, GEngine
                asm.B(0x68); asm.U32(0x004554ccu);         // push "savebuf"
                asm.B(0x50);                               // push eax
                asm.B(0x89, 0x44, 0x24, 0x20);             // mov [esp+0x20], eax (SVar2)
                asm.CallAbs(FnMemMalloc);
                asm.B(0x85, 0xc0);                         // test eax, eax
                asm.JccAbs(0x85, 0x0041b56eu);             // jne alloc_ok
                asm.B(0x56);                               // push esi (fp)
                asm.CallAbs(FnFclose);
                asm.B(0x83, 0xc4, 0x04);                   // add esp, 4
                asm.B(0x32, 0xc0, 0x5b, 0x5f, 0x5e, 0x5d, 0x83, 0xc4, 0x4c, 0xc2, 0x10, 0x00);

                asm.Align(16);
                uint vaBmpPad = asm.Label("tn_bmp_save_pad");
                // Normal rows retain the original xor ebp,ebp. A zero-width
                // row goes directly to 41b60a with ebp already zero.
                asm.B(0x8d, 0x14, 0x5b);                   // lea edx, [ebx+ebx*2]
                asm.B(0xf7, 0xda);                         // neg edx
                asm.B(0x83, 0xe2, 0x03);                   // and edx, 3 (pad bytes)
                asm.Je("tn_bp_nopad");
                asm.B(0x8d, 0x48, 0xfe);                   // lea ecx, [eax-2]
                asm.Label("tn_bp_loop");
                asm.B(0xc6, 0x01, 0x00);                   // mov byte [ecx], 0
                asm.B(0x41, 0x4a);                         // inc ecx; dec edx
                asm.Jne("tn_bp_loop");
                asm.Label("tn_bp_nopad");
                asm.B(0x8b, 0x54, 0x24, 0x68);             // mov edx, [esp+0x68] (srcRow)
                asm.B(0x8d, 0x04, 0x1b);                   // lea eax, [ebx+ebx]
                asm.B(0x03, 0xd0);                         // add edx, eax
                asm.B(0x8b, 0x4c, 0x24, 0x6c);             // mov ecx, [esp+0x6c] (dstRow)
                asm.B(0x8d, 0x04, 0x5b);                   // lea eax, [ebx+ebx*2]
                asm.B(0x83, 0xc0, 0x03);                   // add eax, 3
                asm.B(0x83, 0xe0, 0xfc);                   // and eax, -4 (rowStride)
                asm.B(0x03, 0xc8);                         // add ecx, eax
                asm.JmpAbs(0x0041b61cu);

                asm.Align(16);
                uint vaBmpImgSz = asm.Label("tn_bmp_save_imgsz");
                asm.B(0x6a, 0x00, 0x6a, 0x22, 0x56);       // push 0 (SEEK_SET); push 0x22; push esi (fp)
                asm.CallAbs(FnFseek);
                asm.B(0x83, 0xc4, 0x0c);                   // add esp, 12
                asm.B(0x56, 0x6a, 0x01, 0x6a, 0x04);       // push fp; push 1; push 4
                asm.B(0x68); asm.U32(vaBmpImgSize);        // push &biSizeImage
                asm.CallAbs(FnFwrite);
                asm.B(0x83, 0xc4, 0x10);                   // add esp, 16
                asm.B(0x56);                               // push esi (fp)
                asm.CallAbs(FnFclose);
                asm.JmpAbs(0x0041b6acu);

                // AVS-08: AviState_Ctor bounded copy (max 0x103 + '\0')
                asm.Align(16);
                uint vaAviStateCap = asm.Label("tn_avistate_copy_cap");
                asm.B(0x8b, 0xf5);                         // mov esi, ebp (src)
                asm.B(0x8b, 0xfb);                         // mov edi, ebx (dst = this)
                asm.B(0xb9); asm.U32(0x103u);              // max chars
                asm.Label("tn_asc_loop");
                asm.B(0x8a, 0x06);                         // mov al, [esi]
                asm.B(0x88, 0x07);                         // mov [edi], al
                asm.B(0x84, 0xc0);                         // test al, al
                asm.Je("tn_asc_done");
                asm.B(0x46, 0x47, 0x49);                   // inc esi; inc edi; dec ecx
                asm.Jne("tn_asc_loop");
                asm.B(0xc6, 0x07, 0x00);                   // mov byte [edi], 0
                asm.Label("tn_asc_done");
                asm.JmpAbs(0x00401f12u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("tn_movie_null_disp"), MakeJmpPatch(0x0043f0f2u, vaMovieNullDisp, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_movie_timer_fail"), MakeJmpPatch(0x0043f1aeu, vaMovieTimerFail, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_avi_aud_open_silent"), MakeJmpPatch(0x0043ea99u, vaAviAudSilent, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_avi_aud_ds_silent"), MakeJmpPatch(0x0043eb42u, vaAviDsSilent, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_avi_div_chunks"), MakeJmpPatch(0x0043eaf9u, vaAviDivChunks, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_avi_mask_null"), MakeJmpPatch(0x0043ebc2u, vaAviMaskNull, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_avi_mask_lock"), MakeJmpPatch(0x0043ec29u, vaAviMaskLock, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_saveavi_float"), MakeJmpPatch(0x0041b0b0u, vaSaveAviFloat, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_saveavi_lock_guard"), MakeJmpPatch(0x0041b12cu, vaSaveAviLock, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_bmp_save_alloc"), MakeJmpPatch(0x0041b54fu, vaBmpAlloc, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_bmp_save_pad"), MakeJmpWindow(GetSig("tn_bmp_save_pad"), vaBmpPad, 2, 0), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_bmp_save_imgsz"), MakeJmpPatch(0x0041b6a6u, vaBmpImgSz, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("tn_avistate_copy_cap"), MakeJmpPatch(0x00401ef7u, vaAviStateCap, 9), log)) ok++;
                    if (ok > 0) applied.Add("tn_avi_media(" + ok + "/13)");
                });
            }

            // =========================================================================
            // 5. Wave & MCI audio fixes (AVS-08 Wave, AVS-10)
            // =========================================================================
            if (cfg.FixDsoundNull || cfg.FixBgm || cfg.FixAviTimerRace)
            {
                // AVS-08: Wave_LoadFromRes bounded copy (max 0x103 + '\0')
                asm.Align(16);
                uint vaWaveCopyCap = asm.Label("tn_wave_copy_cap");
                asm.B(0x55);                               // push ebp (preserve dst for _strupr at 0x43dc28)
                asm.B(0x8b, 0xf7);                         // mov esi, edi (src)
                asm.B(0x8b, 0xfd);                         // mov edi, ebp (dst)
                asm.B(0xb9); asm.U32(0x103u);
                asm.Label("tn_wcc_loop");
                asm.B(0x8a, 0x06);                         // mov al, [esi]
                asm.B(0x88, 0x07);                         // mov [edi], al
                asm.B(0x84, 0xc0);
                asm.Je("tn_wcc_done");
                asm.B(0x46, 0x47, 0x49);
                asm.Jne("tn_wcc_loop");
                asm.B(0xc6, 0x07, 0x00);
                asm.Label("tn_wcc_done");
                asm.JmpAbs(0x0043dc28u);

                // AVS-08: Wave_LoadFromRes bounded ".WAV" append
                asm.Align(16);
                uint vaWaveStrcatCap = asm.Label("tn_wave_strcat_cap");
                asm.B(0x85, 0xc0);                         // test eax, eax (from strstr at 0x43dc36; WAIT check!)
                asm.JccAbs(0x85, 0x0043dc6au);             // jne already_has_wav
                asm.B(0x8b, 0xfd);                         // mov edi, ebp (dst)
                asm.B(0x33, 0xc9);                         // xor ecx, ecx
                asm.Label("tn_wsc_len");
                asm.B(0x80, 0x3c, 0x0f, 0x00);             // cmp byte [edi+ecx], 0
                asm.Je("tn_wsc_found");
                asm.B(0x41);
                asm.B(0x81, 0xf9); asm.U32(0x103u);
                asm.Jb("tn_wsc_len");
                asm.Label("tn_wsc_found");
                asm.B(0x81, 0xf9); asm.U32(0xffu);         // max 0xff so +4 fits in 0x103 + '\0'
                asm.JccAbs(0x87, 0x0043dc6au);             // ja skip append
                asm.B(0x8d, 0x3c, 0x0f);                   // lea edi, [edi+ecx]
                asm.B(0xc7, 0x07, 0x2e, 0x57, 0x41, 0x56); // ".WAV"
                asm.B(0xc6, 0x47, 0x04, 0x00);             // '\0'
                asm.JmpAbs(0x0043dc6au);

                // AVS-08: Wave_LoadFromRes RIFF chunkSize wrap guard
                asm.Align(16);
                uint vaWaveRiffGuard = asm.Label("tn_wave_riff_guard");
                asm.B(0x81, 0xff); asm.U32(0xfffffffeu);   // cmp edi, 0xfffffffe
                asm.JccAbs(0x83, 0x0043dda6u);             // jae break_loop
                asm.B(0x8d, 0x47, 0x01);                   // lea eax, [edi+1]
                asm.B(0x83, 0xe0, 0xfe);                   // and eax, 0xfffffffe
                asm.B(0x03, 0xc6);                         // add eax, esi
                asm.JccAbs(0x82, 0x0043dda6u);             // jc break_loop (wrap)
                asm.B(0x3b, 0xc1);                         // cmp eax, ecx (end)
                asm.JccAbs(0x83, 0x0043dda6u);             // jae break_loop
                asm.B(0x8b, 0xf0);                         // mov esi, eax
                asm.JmpAbs(0x0043dd4eu);

                // AVS-10: Engine_PlayWaveSlot case-insensitive & optional .WAV suffix dedup
                asm.Align(16);
                uint vaPlayWaveCi = asm.Label("tn_playwave_ci");
                asm.B(0x8d, 0x48, 0x04);                   // lea ecx, [eax+4] (slot name)
                asm.B(0x8b, 0xd3);                         // mov edx, ebx (query name)
                asm.Label("tn_pw_loop");
                asm.B(0x8a, 0x01);                         // mov al, [ecx]
                asm.B(0x8a, 0x22);                         // mov ah, [edx]
                asm.B(0x3c, 0x41); asm.Jb("tn_pw_a_ok");
                asm.B(0x3c, 0x5a); asm.Ja("tn_pw_a_ok");
                asm.B(0x04, 0x20);
                asm.Label("tn_pw_a_ok");
                asm.B(0x80, 0xfc, 0x41); asm.Jb("tn_pw_b_ok");
                asm.B(0x80, 0xfc, 0x5a); asm.Ja("tn_pw_b_ok");
                asm.B(0x80, 0xc4, 0x20);
                asm.Label("tn_pw_b_ok");
                asm.B(0x3a, 0xc4);                         // cmp al, ah
                asm.Jne("tn_pw_diff");
                asm.B(0x84, 0xc0);                         // test al, al
                asm.Je("tn_pw_match");
                asm.B(0x41, 0x42);                         // inc ecx; inc edx
                asm.Jmp("tn_pw_loop");
                asm.Label("tn_pw_diff");
                asm.B(0x84, 0xc0);                         // al == 0? check if edx == ".wav"
                asm.Jne("tn_pw_chk_b0");
                asm.B(0x8b, 0xf2);                         // esi = edx
                asm.Jmp("tn_pw_chk_ext");
                asm.Label("tn_pw_chk_b0");
                asm.B(0x84, 0xe4);                         // ah == 0? check if ecx == ".wav"
                asm.Jne("tn_pw_nomatch");
                asm.B(0x8b, 0xf1);                         // esi = ecx
                asm.Label("tn_pw_chk_ext");
                asm.B(0x80, 0x3e, 0x2e); asm.Jne("tn_pw_nomatch"); // '.'
                asm.B(0x8a, 0x46, 0x01); asm.B(0x0c, 0x20); asm.B(0x3c, 0x77); asm.Jne("tn_pw_nomatch"); // 'w'
                asm.B(0x8a, 0x46, 0x02); asm.B(0x0c, 0x20); asm.B(0x3c, 0x61); asm.Jne("tn_pw_nomatch"); // 'a'
                asm.B(0x8a, 0x46, 0x03); asm.B(0x0c, 0x20); asm.B(0x3c, 0x76); asm.Jne("tn_pw_nomatch"); // 'v'
                asm.B(0x80, 0x7e, 0x04, 0x00); asm.Jne("tn_pw_nomatch"); // '\0'
                asm.Label("tn_pw_match");
                asm.B(0x33, 0xc0);                         // xor eax, eax (match)
                asm.JmpAbs(0x00440ca9u);
                asm.Label("tn_pw_nomatch");
                asm.B(0x83, 0xc8, 0xff);                   // or eax, -1 (mismatch)
                asm.JmpAbs(0x00440ca9u);

                // AVS-10 + dual-track CD-DA: MciMusic_Close @ 0x0043f320 closes both Track 2/3 MCI devices (or single CD-DA device)
                // and clears all opened/playing/state flags with zero handle leak.
                asm.Align(16);
                uint vaMciCloseClr = asm.Label("tn_mci_close_clr");
                asm.B(0x85, 0xc9);                         // test ecx, ecx
                asm.Je("tn_mc_done");
                asm.B(0x8a, 0x41, 0x26);                   // mov al, [ecx+0x26]
                asm.B(0x84, 0xc0);                         // test al, al
                asm.Je("tn_mc_done");
                asm.B(0x53, 0x56);                         // push ebx, esi
                asm.B(0x8b, 0xf1);                         // mov esi, ecx (this)
                asm.B(0xc7, 0x46, 0x02); asm.U32(0u);      // mciGenericParms.dwCallback = 0
                if (BgmVaIsFile != 0u && BgmVaDev0 != 0u && BgmVaDev1 != 0u)
                {
                    asm.B(0x83, 0x3d); asm.U32(BgmVaIsFile); asm.B(0x00);
                    asm.Je("tn_mc_cdda");

                    asm.B(0x33, 0xdb);
                    asm.B(0x87, 0x1d); asm.U32(BgmVaDev0);
                    asm.B(0x85, 0xdb); asm.Je("tn_mc_d1");
                    asm.B(0x8d, 0x46, 0x02);
                    asm.B(0x50, 0x6a, 0x02);               // MCI_WAIT
                    asm.B(0x68); asm.U32(0x0804u);         // MCI_CLOSE
                    asm.B(0x53);
                    asm.B(0xff, 0x15); asm.U32(IatMciSendCommandA);

                    asm.Label("tn_mc_d1");
                    asm.B(0x33, 0xdb);
                    asm.B(0x87, 0x1d); asm.U32(BgmVaDev1);
                    asm.B(0x85, 0xdb); asm.Je("tn_mc_fclr");
                    asm.B(0x8d, 0x46, 0x02);
                    asm.B(0x50, 0x6a, 0x02);
                    asm.B(0x68); asm.U32(0x0804u);
                    asm.B(0x53);
                    asm.B(0xff, 0x15); asm.U32(IatMciSendCommandA);

                    asm.Label("tn_mc_fclr");
                    asm.B(0xc7, 0x05); asm.U32(BgmVaIsFile); asm.U32(0u);
                    asm.B(0xc7, 0x05); asm.U32(BgmVaCurIdx); asm.U32(0u);
                    asm.B(0xc7, 0x05); asm.U32(BgmVaNotifyAdv); asm.U32(0u);
                    asm.Jmp("tn_mc_flags");
                }
                asm.Label("tn_mc_cdda");
                asm.B(0x8d, 0x46, 0x02);                   // lea eax, [esi+2] (&mciGenericParms)
                asm.B(0x8b, 0x4e, 0x28);                   // mov ecx, [esi+0x28] (wDeviceID)
                asm.B(0x50);                               // push eax
                asm.B(0x6a, 0x02);                         // push MCI_WAIT (2)
                asm.B(0x68); asm.U32(0x0804u);             // push MCI_CLOSE (0x0804)
                asm.B(0x51);                               // push ecx (wDeviceID)
                asm.B(0xff, 0x15); asm.U32(IatMciSendCommandA); // stdcall ret 0x10
                asm.Label("tn_mc_flags");
                asm.B(0xc6, 0x46, 0x26, 0x00);             // opened = 0
                asm.B(0xc6, 0x46, 0x27, 0x00);             // playing = 0
                asm.B(0xc7, 0x46, 0x28); asm.U32(0u);      // wDeviceID = 0
                asm.B(0x5e, 0x5b);                         // pop esi, ebx
                asm.Label("tn_mc_done");
                asm.B(0xc3);                               // ret

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (cfg.FixDsoundNull)
                    {
                        if (VerifyAndWrite(GetSig("tn_wave_copy_cap"), MakeJmpPatch(0x0043dc0au, vaWaveCopyCap, 10), log)) ok++;
                        if (VerifyAndWrite(GetSig("tn_wave_strcat_cap"), MakeJmpPatch(0x0043dc40u, vaWaveStrcatCap, 7), log)) ok++;
                        if (VerifyAndWrite(GetSig("tn_wave_riff_guard"), MakeJmpPatch(0x0043dd9cu, vaWaveRiffGuard, 10), log)) ok++;
                        if (VerifyAndWrite(GetSig("tn_playwave_ci"), MakeJmpPatch(0x00440c7du, vaPlayWaveCi, 11), log)) ok++;
                    }
                    if (cfg.FixBgm)
                    {
                        if (VerifyAndWrite(GetSig("tn_mci_close_clr"), MakeJmpPatch(0x0043f320u, vaMciCloseClr, 7), log)) ok++;
                    }
                    if (ok > 0) applied.Add("tn_wave_mci(" + ok + ")");
                });
            }
        }
    }
}
