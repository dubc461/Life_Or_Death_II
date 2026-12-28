using System;
using System.Collections.Generic;

namespace Lord2Patch
{
    public static partial class PatchEngine
    {
        // VfW thunks, Win32 IATs & audio VAs in Lord2.exe (.text / IAT)
        private const uint FnAviFileExit = 0x00441b78u;
        private const uint FnAviStreamRelease = 0x00441b7eu;
        private const uint FnIcSendMessage = 0x00441b84u;
        private const uint GfxIatMciSendCommandA = 0x00460510u;
        private const uint GfxIatCloseHandle = 0x00460390u;
        private const uint GfxIatReadFile = 0x00460388u;
        private const uint GfxIatSetFilePointer = 0x00460440u;
        private const uint GfxFnEngineStopAllWaves = 0x00440d50u;
        private const uint GfxFnEngineStopWavesByTag = 0x00440de0u;
        private const uint GfxFnDrawLine = 0x0043a3b0u;
        private const uint GfxFnFlcWriteRowSpan = 0x0043b470u;
        private const uint GfxFnAviStopTimer = 0x0043ed10u;
        private const uint GfxFnAviOnTimer = 0x0043ed50u;
        private const uint GfxGlobalActiveResFile = 0x0045b0b8u;
        private const uint GfxGlobalEditMode = 0x0045ae48u;
        private const uint GfxStrOutBaseRange = 0x004555e8u;

        internal static readonly PatchSig[] GfxMediaSignatures = new[]
        {
            // B1-3: Wave_IsFinished null IDirectSoundBuffer* check
            new PatchSig("gfx_dsound_null",       0x0043df7au, "8b 01 8d 54 24 00"),

            // BGM fix: preserve tag==1 across select/cancel & in-game help; seamless dual-track (Track 2 <-> Track 3) MCI loop or CD-DA fallback
            new PatchSig("gfx_bgm_brief_dtor",    0x00407934u, "b9 28 af 45 00 e8 12 94 03 00"),
            new PatchSig("gfx_bgm_simtick_720",   0x0040a6b3u, "8b 0d 84 b0 45 00 e8 82 4c 03 00"),
            new PatchSig("gfx_bgm_mci_open",      0x0043f2a0u, "83 ec 0c 56 8b f1 57"),
            new PatchSig("gfx_bgm_mci_play",      0x0043f340u, "8a 41 26 84 c0 74 28"),
            new PatchSig("gfx_bgm_mci_stop",      0x0043f370u, "8a 41 26 84 c0 74 21"),
            new PatchSig("gfx_bgm_stop_loop",     0x00440dadu, "8a 86 08 01 00 00"),

            // AVS-02/04: AviPlayer async multimedia timer UAF barrier (independent BSS CS flag + StopTimer before videoStream Release)
            // Note: 0x0043e632 (avi_rel_null_guard) is owned by PatchEngine.cs; do NOT hook it here.
            new PatchSig("gfx_avi_ctor_init",     0x0043e5f1u, "8b c6 5f 5e c3"),
            new PatchSig("gfx_avi_close_ent",     0x0043e600u, "6a ff 68 88 d5 44 00"),
            new PatchSig("gfx_avi_close_leak",    0x0043e638u, "e8 3b 35 00 00"),
            new PatchSig("gfx_avi_time_cb",       0x0043ec80u, "8b 4c 24 0c e8 c7 00 00 00 c2 14 00"),
            new PatchSig("gfx_avi_start_tmr",     0x0043ec90u, "a1 e8 df 45 00 56"),
            new PatchSig("gfx_avi_stop_timer",    0x0043ed13u, "6a 1e ff 15 84 03 46 00"),

            // B2-2: IconGroup_ComputeRowSpans exclusive rowEnd (+1), col-0 scan (jge), and width==1 scan (jl)
            new PatchSig("gfx_span_w1",           0x0043c8e1u, "7e 2f"),
            new PatchSig("gfx_span_col0",         0x0043c8fau, "7f f2"),
            new PatchSig("gfx_span_end_inc",      0x0043c8feu, "33 c9 8b fb 66 8b 4e 0e"),

            // GFX-12 + GFX-07: GdiFont_DrawText cache + FillRect bottom 39->40 + EngFont 0x20..0x7E & GBK trail guards
            new PatchSig("gfx_font_hit_chk",      0x0043d2d3u, "3b c6 0f 84 57 01 00 00"),
            new PatchSig("gfx_font_fillrect_h",   0x0043d2f8u, "c7 44 24 28 27 00 00 00"),
            new PatchSig("gfx_font_store",        0x0043d42cu, "ff 92 80 00 00 00"),
            new PatchSig("gfx_engfont_glyph_rng", 0x0043ce8au, "8b 74 24 18 57"),
            new PatchSig("gfx_engfont_text_gbk",  0x0043d073u, "80 f9 a0 72 12 3c a0 72 0e"),

            // GFX-17 + GFX-06 + GFX-18: FLC header AND-logic, SS2 odd-width 0x8000 last-pixel fix, chunkSize>=6 guard
            new PatchSig("gfx_flc_hdr_1",         0x0043ae07u, "74 2b"),
            new PatchSig("gfx_flc_hdr_2",         0x0043ae11u, "74 21"),
            new PatchSig("gfx_flc_ss2_lastpx",    0x0043b5c3u, "8b 54 24 30 8d 4c 24 34"),
            new PatchSig("gfx_flc_chunk_min6",    0x0043b1c9u, "83 f9 04 76 46"),

            // GFX-02 residual: Map_RenderViewport clamp negative camX/camY & bgW<=viewW / bgH<=viewH -> srcX/srcY = 0
            new PatchSig("gfx_map_vp_camclamp",   0x00416d1fu, "8b 44 24 38 25 ff ff 00 00"),

            // GFX-04 residual: MainGame_DrawMoneyAndHud clamp funds (+0x674) < 0 to 0
            new PatchSig("gfx_hud_funds_clamp",   0x0040d9d8u, "8b be 74 06 00 00"),

            // GFX-10 + GFX-15: Minimap crosshair/scanline RGB565 saturating green + Pass 2 hide/edit parity
            new PatchSig("gfx_mm_xhair_h",        0x00416b6fu, "e8 3c 16 02 00 66 01 06 83 c4 0c"),
            new PatchSig("gfx_mm_xhair_v",        0x00416bc0u, "e8 eb 15 02 00 66 01 06 83 c4 0c"),
            new PatchSig("gfx_mm_scanline",       0x00416c35u, "e8 76 15 02 00 66 01 06 83 c4 0c"),
            new PatchSig("gfx_mm_units_pass2",    0x004168f5u, "66 83 bb 3e 01 00 00 00"),

            // GFX-08/09/13/23/26: BK%d_G build progress cache, dissolve green clamp, BlendGreenMono src read, BuildPreview all-X, div-by-zero guards
            new PatchSig("gfx_bkg_prog_dirty",    0x00429c67u, "8b 50 24 33 c9 66 8b 4f 02"),
            new PatchSig("gfx_dissolve_clamp1",   0x00429b07u, "83 c4 04 03 f0 eb 3b"),
            new PatchSig("gfx_dissolve_clamp2",   0x00429b40u, "83 c4 04 03 f0 eb 02"),
            new PatchSig("gfx_green_mono_src",    0x00438499u, "83 c4 0c 66 21 06"),
            new PatchSig("gfx_buildprev_allx",    0x0041ef44u, "8b 7c 24 10 8b 6c 24 40"),
            new PatchSig("gfx_selbar_div1",       0x0042b2f2u, "0f af c3 99 f7 7f 54"),
            new PatchSig("gfx_selbar_div2",       0x0042b316u, "0f af c3 99 f7 7f 54"),
            new PatchSig("gfx_rand_norep_z",      0x00438260u, "56 57 8b 7c 24 0c"),
            new PatchSig("gfx_rand_churn_z",      0x004382beu, "8b 74 24 0c 81 e6 ff ff 00 00"),

            // GFX-16/20(lossless)/22/24: ResFile bounds/close, BMP header/bounds/null, IconGroup empty/0-match guards
            new PatchSig("gfx_res_close",         0x0043a7e0u, "8b 01 50 ff 15 90 03 46 00"),
            new PatchSig("gfx_res_find_copy",     0x0043a841u, "8b fd 83 c9 ff 33 c0 f2 ae"),
            new PatchSig("gfx_res_read_clamp",    0x0043aa33u, "53 8b 5c 24 14"),
            new PatchSig("gfx_res_seek_safe",     0x0043aa60u, "8b 54 24 0c 8b 44 24 04"),
            new PatchSig("gfx_bmp_load_hdr",      0x0043bf03u, "66 83 3e 18 74 13"),
            new PatchSig("gfx_bmp_dec_guard",     0x0043bfa6u, "a1 b0 b0 45 00 8a 40 01"),
            new PatchSig("gfx_icongrp_empty",     0x0043c0fbu, "33 c0 89 45 00 66 89 45 0c"),
            new PatchSig("gfx_icongrp_zero",      0x0043c3e9u, "66 83 7d 10 00 c7 44 24 14 00 00 00 00"),

            // DirectPlay security portion kept here (DPlay_ReceiveRoomPackets 0x00440000..0x00440120 moved to PatchFixes_ThingNet.cs)
            new PatchSig("gfx_mp_op06_sender",    0x0040afcdu, "c6 84 c5 e4 0b 00 00 01"),
            new PatchSig("gfx_mp_op07_cap",       0x0040b431u, "68 51 aa 45 00"),
            new PatchSig("gfx_mp_enum_cap",       0x0043f6a0u, "8b 44 24 0c 6a 50"),
            new PatchSig("gfx_mp_send_null",      0x0043ff8fu, "8b 86 b4 11 00 00"),
            new PatchSig("gfx_mp_send_busy",      0x0043ffa6u, "3d 82 00 77 88 7e 35"),
        };

        internal static void ApplyFixes_GfxMedia(
            Asm32 asm, PatchConfig cfg, uint vaStrBgmFile, int bgmTrackCount,
            List<string> applied, List<Action> patchJobs, Action<string> log)
        {
            // 1. fix_dsound_null: Wave_IsFinished (0x0043df7a) null pDSBuffer check
            if (cfg.FixDsoundNull)
            {
                asm.Align(16);
                uint vaDsNull = asm.Label("gfx_dsound_null");
                asm.B(0x8b, 0x01);                           // mov eax, [ecx] (this->pDSBuffer)
                asm.B(0x85, 0xc0);                           // test eax, eax
                asm.JccAbs(0x84, 0x0043df9au);               // jz 0x0043df9a (mov al, 1; pop ecx; ret)
                asm.B(0x8d, 0x54, 0x24, 0x00);               // lea edx, [esp]
                asm.JmpAbs(0x0043df80u);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("gfx_dsound_null"), MakeJmpPatch(0x0043df7au, vaDsNull, 6), log))
                        applied.Add("fix_dsound_null");
                });
            }

            // 1b. fix_bgm: preserve tag==1 across select/cancel & in-game help;
            //     prioritize local dual-track WAV/MP3 (Track 2 <-> Track 3 seamless loop via MM_MCINOTIFY),
            //     falling back to genuine Red Book CD-DA (>=2 tracks); otherwise stay completely silent.
            if (cfg.FixBgm)
            {
                uint vaIsFileBgm = BgmVaIsFile;
                uint vaDev0 = BgmVaDev0;
                uint vaDev1 = BgmVaDev1;
                uint vaCurIdx = BgmVaCurIdx;
                uint vaNotifyAdv = BgmVaNotifyAdv;
                uint vaOpenErr0 = BgmVaOpenErr0;
                uint vaOpenErr1 = BgmVaOpenErr1;
                uint vaPlayErr = BgmVaPlayErr;
                uint vaPlayCount = BgmVaPlayCount;
                uint vaStrBgm2 = BgmVaStr1;
                uint vaStrWaveAudio = asm.AddAsciiZ("waveaudio");
                // 4-byte-aligned MCI parameter structs in RW dataPtr (avoids unaligned esi+0x06/0x1a/0x02 access)
                uint vaMciOpenParms = asm.AddDataBytes(new byte[20]);
                uint vaMciPlayParms = asm.AddDataBytes(new byte[12]);
                uint vaMciGenericParms = asm.AddDataBytes(new byte[8]);
                uint vaMciStatusParms = asm.AddDataBytes(new byte[16]);

                asm.Align(16);
                uint vaBgmStopLoop = asm.Label("gfx_bgm_stop_loop");
                asm.B(0x33, 0xc0);
                asm.B(0x80, 0xbe, 0x09, 0x01, 0x00, 0x00, 0x00);
                asm.Jne("bgm_sl_done");
                asm.B(0x8a, 0x86, 0x08, 0x01, 0x00, 0x00);
                asm.Label("bgm_sl_done");
                asm.JmpAbs(0x00440db3u);

                asm.Align(16);
                uint vaBgmBriefDtor = asm.Label("gfx_bgm_brief_dtor");
                asm.B(0x80, 0xbe, 0x36, 0x01, 0x00, 0x00, 0x00);
                asm.Jne("bgm_bd_all");
                asm.B(0x6a, 0x00);
                asm.B(0xb9); asm.U32(GEngine);
                asm.CallAbs(GfxFnEngineStopWavesByTag);
                asm.JmpAbs(0x0040793eu);
                asm.Label("bgm_bd_all");
                asm.B(0xb9); asm.U32(GEngine);
                asm.CallAbs(GfxFnEngineStopAllWaves);
                asm.JmpAbs(0x0040793eu);

                // MciMusic_Open (0x0043f2a0, 7 B): prioritize external Track 2 (+ optional Track 3) files before probing CD-DA
                // Uses 4-byte-aligned MCI_OPEN_PARMSA in RW dataPtr, explicit "waveaudio" + MCI_WAIT for .wav (fallback 0x0202).
                asm.Align(16);
                uint vaBgmMciOpen = asm.Label("gfx_bgm_mci_open");
                asm.B(0x53, 0x56, 0x57);                               // push ebx, esi, edi
                asm.B(0x8b, 0xf1);                                     // mov esi, ecx
                asm.B(0x8b, 0x3d); asm.U32(GfxIatMciSendCommandA);     // mov edi, [IAT mciSendCommandA]
                asm.B(0xc7, 0x05); asm.U32(vaIsFileBgm); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaDev0); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaDev1); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaCurIdx); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaNotifyAdv); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaOpenErr0); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaOpenErr1); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaPlayErr); asm.U32(0u);
                asm.B(0xc7, 0x05); asm.U32(vaPlayCount); asm.U32(0u);
                asm.B(0xc6, 0x46, 0x26, 0x00);                         // enabled = 0
                asm.B(0xc6, 0x46, 0x27, 0x00);                         // playing = 0
                asm.B(0xc7, 0x46, 0x28); asm.U32(0u);                  // wDeviceID = 0

                // 1) Local external BGM file(s) FIRST (avoids probing empty/unrelated virtual CD drives)
                if (vaStrBgmFile != 0u)
                {
                    asm.B(0x80, 0x3d); asm.U32(vaStrBgmFile); asm.B(0x00);
                    asm.Je("bgm_mo_try_cd");

                    EmitMciOpenElement(asm, "bgm_mo_t0", vaMciOpenParms, vaStrBgmFile, vaStrWaveAudio, BgmTrack0IsWav, vaOpenErr0);
                    asm.B(0x85, 0xc0);
                    asm.Jne("bgm_mo_try_cd");

                    asm.B(0x8b, 0x1d); asm.U32(vaMciOpenParms + 4u);   // wDeviceID
                    asm.B(0x89, 0x1d); asm.U32(vaDev0);
                    asm.B(0x89, 0x5e, 0x28);
                    asm.B(0xc6, 0x46, 0x26, 0x01);                     // enabled = 1
                    asm.B(0xc7, 0x05); asm.U32(vaIsFileBgm); asm.U32(1u);

                    // Optional second track (Track 3); failure degrades gracefully to single-track loop
                    if (vaStrBgm2 != 0u)
                    {
                        asm.B(0x80, 0x3d); asm.U32(vaStrBgm2); asm.B(0x00);
                        asm.Je("bgm_mo_done");

                        EmitMciOpenElement(asm, "bgm_mo_t1", vaMciOpenParms, vaStrBgm2, vaStrWaveAudio, BgmTrack1IsWav, vaOpenErr1);
                        asm.B(0x85, 0xc0);
                        asm.Jne("bgm_mo_done");

                        asm.B(0x8b, 0x1d); asm.U32(vaMciOpenParms + 4u);
                        asm.B(0x89, 0x1d); asm.U32(vaDev1);
                    }
                    asm.Jmp("bgm_mo_done");
                }

                // 2) Fallback: genuine Red Book CD-DA with >= 2 tracks
                asm.Label("bgm_mo_try_cd");
                asm.B(0xbb); asm.U32(vaMciOpenParms);
                asm.B(0xa1); asm.U32(GHwnd);
                asm.B(0x89, 0x03);                                     // dwCallback
                asm.B(0xc7, 0x43, 0x04); asm.U32(0u);                  // wDeviceID
                asm.B(0xc7, 0x43, 0x08); asm.U32(0x0204u);             // MCI_DEVTYPE_CD_AUDIO
                asm.B(0xc7, 0x43, 0x0c); asm.U32(0u);
                asm.B(0xc7, 0x43, 0x10); asm.U32(0u);
                asm.B(0x53);
                asm.B(0x68); asm.U32(0x3002u);                         // MCI_OPEN_TYPE | MCI_OPEN_TYPE_ID | MCI_WAIT
                asm.B(0x68); asm.U32(0x0803u);                         // MCI_OPEN
                asm.B(0x6a, 0x00);
                asm.B(0xff, 0xd7);
                asm.B(0x85, 0xc0);
                asm.Jne("bgm_mo_done");

                asm.B(0x8b, 0x5b, 0x04);                               // ebx = wDeviceID
                asm.B(0xb8); asm.U32(vaMciStatusParms);
                asm.B(0xc7, 0x00); asm.U32(0u);
                asm.B(0xc7, 0x40, 0x04); asm.U32(0u);
                asm.B(0xc7, 0x40, 0x08); asm.U32(3u);                  // MCI_STATUS_NUMBER_OF_TRACKS
                asm.B(0xc7, 0x40, 0x0c); asm.U32(0u);
                asm.B(0x50);
                asm.B(0x68); asm.U32(0x0102u);                         // MCI_STATUS_ITEM | MCI_WAIT
                asm.B(0x68); asm.U32(0x0814u);                         // MCI_STATUS
                asm.B(0x53);
                asm.B(0xff, 0xd7);
                asm.B(0x85, 0xc0);
                asm.Jne("bgm_mo_close_cd");
                asm.B(0x83, 0x3d); asm.U32(vaMciStatusParms + 4u); asm.B(0x02);
                asm.Jb("bgm_mo_close_cd");

                asm.B(0x89, 0x5e, 0x28);
                asm.B(0xc6, 0x46, 0x26, 0x01);
                asm.B(0xb8); asm.U32(vaMciStatusParms);
                asm.B(0xc7, 0x00); asm.U32(0u);
                asm.B(0xc7, 0x40, 0x04); asm.U32(10u);                 // MCI_FORMAT_TMSF
                asm.B(0x50);
                asm.B(0x68); asm.U32(0x0400u);                         // MCI_SET_TIME_FORMAT
                asm.B(0x68); asm.U32(0x080du);                         // MCI_SET
                asm.B(0x53);
                asm.B(0xff, 0xd7);
                asm.Jmp("bgm_mo_done");

                asm.Label("bgm_mo_close_cd");
                asm.B(0xb8); asm.U32(vaMciGenericParms);
                asm.B(0xc7, 0x00); asm.U32(0u);
                asm.B(0x50);
                asm.B(0x6a, 0x02);
                asm.B(0x68); asm.U32(0x0804u);                         // MCI_CLOSE
                asm.B(0x53);
                asm.B(0xff, 0xd7);

                asm.Label("bgm_mo_done");
                asm.B(0x8b, 0xc6);
                asm.B(0x5f, 0x5e, 0x5b);
                asm.B(0xc3);

                // MciMusic_Play (0x0043f340, 7 B): dual-track notify advance (Track2<->Track3) vs fresh start (stop both, reset to Track2)
                asm.Align(16);
                uint vaBgmMciPlay = asm.Label("gfx_bgm_mci_play");
                asm.B(0x85, 0xc9); asm.Je("bgm_mp_ret");
                asm.B(0x80, 0x79, 0x26, 0x00); asm.Je("bgm_mp_ret");
                asm.B(0x83, 0x3d); asm.U32(vaIsFileBgm); asm.B(0x00);
                asm.Je("bgm_mp_cdda");

                asm.B(0x53, 0x56);                                     // push ebx, esi
                asm.B(0x8b, 0xf1);                                     // mov esi, ecx (this)
                asm.B(0x33, 0xc0);
                asm.B(0x87, 0x05); asm.U32(vaNotifyAdv);               // eax = xchg [vaNotifyAdv], 0
                asm.B(0x85, 0xc0); asm.Je("bgm_mp_fresh");

                // Natural end via MM_MCINOTIFY: toggle Track 2 <-> Track 3 if vaDev1 != 0, reset MainGame+0x1c timer
                asm.B(0x83, 0x3d); asm.U32(vaDev1); asm.B(0x00);
                asm.Je("bgm_mp_sel_dev");
                asm.B(0x83, 0x35); asm.U32(vaCurIdx); asm.B(0x01);     // xor dword [vaCurIdx], 1
                asm.Label("bgm_mp_sel_dev");
                asm.B(0x8b, 0x15); asm.U32(vaDev0);
                asm.B(0x83, 0x3d); asm.U32(vaCurIdx); asm.B(0x00);
                asm.Je("bgm_mp_have_dev");
                asm.B(0x8b, 0x05); asm.U32(vaDev1);
                asm.B(0x85, 0xc0); asm.Je("bgm_mp_have_dev");
                asm.B(0x8b, 0xd0);
                asm.Label("bgm_mp_have_dev");
                asm.B(0x89, 0x56, 0x28);                               // this->wDeviceID = active dev
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x85, 0xc0); asm.Je("bgm_mp_file_go");
                asm.B(0xc7, 0x40, 0x1c); asm.U32(0u);                  // g_MainGame->bgmElapsedMs = 0
                asm.Jmp("bgm_mp_file_go");

                // Fresh start (new mission / load save / fallback): stop both devices without MCI_NOTIFY, reset to Track 2
                asm.Label("bgm_mp_fresh");
                asm.B(0xc7, 0x05); asm.U32(vaMciGenericParms); asm.U32(0u);
                asm.B(0x8b, 0x1d); asm.U32(vaDev0);
                asm.B(0x85, 0xdb); asm.Je("bgm_mp_f_s1");
                asm.B(0x68); asm.U32(vaMciGenericParms);
                asm.B(0x6a, 0x02);                                     // MCI_WAIT
                asm.B(0x68); asm.U32(0x0808u);                         // MCI_STOP
                asm.B(0x53);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.Label("bgm_mp_f_s1");
                asm.B(0x8b, 0x1d); asm.U32(vaDev1);
                asm.B(0x85, 0xdb); asm.Je("bgm_mp_f_rst");
                asm.B(0x68); asm.U32(vaMciGenericParms);
                asm.B(0x6a, 0x02);
                asm.B(0x68); asm.U32(0x0808u);
                asm.B(0x53);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.Label("bgm_mp_f_rst");
                asm.B(0xc7, 0x05); asm.U32(vaCurIdx); asm.U32(0u);
                asm.B(0x8b, 0x15); asm.U32(vaDev0);
                asm.B(0x89, 0x56, 0x28);

                asm.Label("bgm_mp_file_go");
                asm.B(0x85, 0xd2); asm.Je("bgm_mp_file_done");
                asm.B(0xc6, 0x46, 0x27, 0x01);                         // playing = 1
                asm.B(0x8b, 0x0d); asm.U32(GHwnd);
                asm.B(0xb8); asm.U32(vaMciPlayParms);
                asm.B(0x89, 0x08);                                     // dwCallback = g_hWnd
                asm.B(0xc7, 0x40, 0x04); asm.U32(0u);                  // dwFrom = 0 ms
                asm.B(0xc7, 0x40, 0x08); asm.U32(0u);
                asm.B(0x50);
                asm.B(0x6a, 0x05);                                     // MCI_NOTIFY | MCI_FROM
                asm.B(0x68); asm.U32(0x0806u);                         // MCI_PLAY
                asm.B(0x52);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.B(0xa3); asm.U32(vaPlayErr);                       // record MCI_PLAY return code
                asm.B(0xff, 0x05); asm.U32(vaPlayCount);               // inc dword [vaPlayCount]
                asm.Label("bgm_mp_file_done");
                asm.B(0x5e, 0x5b, 0xc3);

                // CD-DA Red Book playback (Track 2 onward, uninterrupted through Track 3)
                asm.Label("bgm_mp_cdda");
                asm.B(0xc6, 0x41, 0x27, 0x01);
                asm.B(0x8b, 0x15); asm.U32(GHwnd);
                asm.B(0xb8); asm.U32(vaMciPlayParms);
                asm.B(0x89, 0x10);
                asm.B(0xc7, 0x40, 0x04); asm.U32(2u);
                asm.B(0xc7, 0x40, 0x08); asm.U32(0u);
                asm.B(0x50);
                asm.B(0x6a, 0x05);
                asm.B(0x68); asm.U32(0x0806u);
                asm.B(0xff, 0x71, 0x28);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.B(0xa3); asm.U32(vaPlayErr);
                asm.B(0xff, 0x05); asm.U32(vaPlayCount);
                asm.Label("bgm_mp_ret");
                asm.B(0xc3);

                // MciMusic_Stop (0x0043f370, 7 B): stop both external track devices cleanly (MCI_WAIT, no notify)
                asm.Align(16);
                uint vaBgmMciStop = asm.Label("gfx_bgm_mci_stop");
                asm.B(0x85, 0xc9); asm.Je("bgm_ms_ret");
                asm.B(0x80, 0x79, 0x26, 0x00); asm.Je("bgm_ms_ret");
                asm.B(0x53, 0x56);
                asm.B(0x8b, 0xf1);
                asm.B(0xc6, 0x46, 0x27, 0x00);                         // playing = 0
                asm.B(0xc7, 0x05); asm.U32(vaMciGenericParms); asm.U32(0u);
                asm.B(0x83, 0x3d); asm.U32(vaIsFileBgm); asm.B(0x00);
                asm.Je("bgm_ms_cdda");

                asm.B(0x8b, 0x1d); asm.U32(vaDev0);
                asm.B(0x85, 0xdb); asm.Je("bgm_ms_s1");
                asm.B(0x68); asm.U32(vaMciGenericParms);
                asm.B(0x6a, 0x02);
                asm.B(0x68); asm.U32(0x0808u);                         // MCI_STOP
                asm.B(0x53);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.Label("bgm_ms_s1");
                asm.B(0x8b, 0x1d); asm.U32(vaDev1);
                asm.B(0x85, 0xdb); asm.Je("bgm_ms_done");
                asm.B(0x68); asm.U32(vaMciGenericParms);
                asm.B(0x6a, 0x02);
                asm.B(0x68); asm.U32(0x0808u);
                asm.B(0x53);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.Jmp("bgm_ms_done");

                asm.Label("bgm_ms_cdda");
                asm.B(0x68); asm.U32(vaMciGenericParms);
                asm.B(0x6a, 0x02);
                asm.B(0x68); asm.U32(0x0808u);
                asm.B(0xff, 0x76, 0x28);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.Label("bgm_ms_done");
                asm.B(0x5e, 0x5b);
                asm.Label("bgm_ms_ret");
                asm.B(0xc3);

                // MainGame_SimTick 720s timer (0x0040a6b3, 11 B): never cut off an actively playing external WAV/MP3 at high game_speed
                asm.Align(16);
                uint vaBgmSim720 = asm.Label("gfx_bgm_simtick_720");
                asm.B(0x8b, 0x0d); asm.U32(GMciMusic);
                asm.B(0x85, 0xc9); asm.Je("bgm_720_done");
                asm.B(0x83, 0x3d); asm.U32(vaIsFileBgm); asm.B(0x00);
                asm.Je("bgm_720_replay");
                asm.B(0x8b, 0x51, 0x28);                               // edx = active wDeviceID
                asm.B(0x85, 0xd2); asm.Je("bgm_720_replay");
                asm.B(0x83, 0xec, 0x10);                               // MCI_STATUS_PARMS (16 B)
                asm.B(0xc7, 0x04, 0x24); asm.U32(0u);                  // dwCallback
                asm.B(0xc7, 0x44, 0x24, 0x04); asm.U32(0u);            // dwReturn
                asm.B(0xc7, 0x44, 0x24, 0x08); asm.U32(4u);            // MCI_STATUS_MODE
                asm.B(0xc7, 0x44, 0x24, 0x0c); asm.U32(0u);            // dwTrack
                asm.B(0x8d, 0x04, 0x24);
                asm.B(0x50);
                asm.B(0x68); asm.U32(0x0102u);                         // MCI_STATUS_ITEM | MCI_WAIT
                asm.B(0x68); asm.U32(0x0814u);                         // MCI_STATUS
                asm.B(0x52);
                asm.B(0xff, 0x15); asm.U32(GfxIatMciSendCommandA);
                asm.B(0x8b, 0x54, 0x24, 0x04);                         // dwReturn
                asm.B(0x83, 0xc4, 0x10);
                asm.B(0x85, 0xc0); asm.Jne("bgm_720_replay");
                asm.B(0x81, 0xfa); asm.U32(0x020eu);                   // MCI_MODE_PLAY (526)
                asm.Je("bgm_720_done");                                // still playing -> keep playing, just reset timer at 0x40a6be
                asm.Label("bgm_720_replay");
                asm.B(0x8b, 0x0d); asm.U32(GMciMusic);
                asm.CallAbs(0x0043f340u);                              // MciMusic_Play fallback
                asm.Label("bgm_720_done");
                asm.JmpAbs(0x0040a6beu);                               // mov [ebp+0x1c], ebx (0)

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_bgm_stop_loop"),   MakeJmpPatch(0x00440dadu, vaBgmStopLoop, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bgm_brief_dtor"),  MakeJmpPatch(0x00407934u, vaBgmBriefDtor, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bgm_simtick_720"), MakeJmpPatch(0x0040a6b3u, vaBgmSim720, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bgm_mci_open"),    MakeJmpPatch(0x0043f2a0u, vaBgmMciOpen, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bgm_mci_play"),    MakeJmpPatch(0x0043f340u, vaBgmMciPlay, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bgm_mci_stop"),    MakeJmpPatch(0x0043f370u, vaBgmMciStop, 7), log)) ok++;
                    if (ok == 6)
                    {
                        string tag = bgmTrackCount >= 2 ? "2tracks" : (bgmTrackCount == 1 ? "1track" : "strict");
                        applied.Add("fix_bgm(6/6," + tag + ")");
                    }
                    else log("WARN: fix_bgm partial=" + ok + "/6");
                });
            }

            // 2. fix_avi_timer_race (AVS-02/04): Dekker barrier + independent BSS CS owner + StopTimer BEFORE videoStream release
            if (cfg.FixAviTimerRace)
            {
                uint fnDeleteCs = ResolveProc("kernel32.dll", "DeleteCriticalSection");
                asm.Align(4);
                uint vaStrMsvfw = asm.AddAsciiZ("msvfw32.dll");
                uint vaStrIcClose = asm.AddAsciiZ("ICClose");
                asm.Align(4);
                uint vaAviActiveObj = asm.AddDataBytes(new byte[4]); // independent active AviPlayer* (set in StartTimer, cleared atomically in StopTimer/Close/Ctor)
                uint vaAviCsOwner = asm.AddDataBytes(new byte[4]);   // independent CS owner AviPlayer* (never borrows frameMs +0xc8)
                uint vaAviInCb = asm.AddDataBytes(new byte[4]);      // active TimeCallback counter (Dekker barrier)
                uint vaFnIcClose = asm.AddDataBytes(new byte[4]);

                // 2a. AviPlayer_Ctor epilogue (0x0043e5f1, 5 B): zero +0xb0/+0xc4/+0xc8 and clear stale BSS ownership
                asm.Align(16);
                uint vaAviCtor = asm.Label("gfx_avi_ctor_init");
                asm.B(0xc7, 0x86, 0xb0, 0x00, 0x00, 0x00); asm.U32(0);
                asm.B(0xc7, 0x86, 0xc4, 0x00, 0x00, 0x00); asm.U32(0);
                asm.B(0xc7, 0x86, 0xc8, 0x00, 0x00, 0x00); asm.U32(0);
                asm.B(0x8b, 0xc6);                                   // mov eax, esi
                asm.B(0x33, 0xd2);                                   // xor edx, edx
                asm.B(0xf0, 0x0f, 0xb1, 0x15); asm.U32(vaAviActiveObj); // lock cmpxchg [vaAviActiveObj], edx
                asm.B(0x8b, 0xc6);
                asm.B(0xf0, 0x0f, 0xb1, 0x15); asm.U32(vaAviCsOwner);   // lock cmpxchg [vaAviCsOwner], edx
                asm.B(0x8b, 0xc6, 0x5f, 0x5e, 0xc3);                 // mov eax, esi; pop edi; pop esi; ret

                // 2b. AviPlayer_StartTimer entry (0x0043ec90, 6 B): mark independent CS & active object ownership
                // (InitializeCriticalSection already ran in AviPlayer_Open before StartTimer is ever called.)
                asm.Align(16);
                uint vaAviStart = asm.Label("gfx_avi_start_tmr");
                asm.B(0x85, 0xc9); asm.Je("avi_stm_no_own");
                asm.B(0x89, 0x0d); asm.U32(vaAviCsOwner);
                asm.B(0x89, 0x0d); asm.U32(vaAviActiveObj);
                asm.Label("avi_stm_no_own");
                asm.B(0xa1); asm.U32(GpDSound);
                asm.B(0x56);                                         // push esi
                asm.JmpAbs(0x0043ec96u);

                // 2c. AviPlayer_CloseStreams entry (0x0043e600, 7 B): stop timer & drain callbacks BEFORE 0x0043e632 releases videoStream
                asm.Align(16);
                uint vaAviCloseEnt = asm.Label("gfx_avi_close_ent");
                asm.B(0x60);                                         // pushad
                asm.B(0x8b, 0xf1);                                   // mov esi, ecx (this)
                asm.B(0x85, 0xf6); asm.Je("avi_ce_skip");
                asm.B(0x3b, 0x35); asm.U32(vaAviActiveObj);
                asm.Je("avi_ce_stop");
                asm.B(0x83, 0xbe, 0xc4, 0x00, 0x00, 0x00, 0x00);
                asm.Je("avi_ce_skip");
                asm.Label("avi_ce_stop");
                asm.B(0x8b, 0xce);
                asm.CallAbs(GfxFnAviStopTimer);                      // __fastcall ret
                asm.Label("avi_ce_skip");
                asm.B(0x61);                                         // popad
                asm.B(0x6a, 0xff, 0x68); asm.U32(0x0044d588u);       // push -1; push SEH handler
                asm.JmpAbs(0x0043e607u);

                // 2d. AviPlayer_TimeCallback (0x0043ec80, 12 B): Dekker-guarded callback entry (eliminates CS TOCTOU)
                asm.Align(16);
                uint vaAviTimeCb = asm.Label("gfx_avi_time_cb");
                asm.B(0xf0, 0xff, 0x05); asm.U32(vaAviInCb);         // lock inc [vaAviInCb]
                asm.B(0x8b, 0x4c, 0x24, 0x0c);                       // mov ecx, [esp+0x0c] (this)
                asm.B(0x85, 0xc9); asm.Je("avi_cb_dec");
                asm.B(0x3b, 0x0d); asm.U32(vaAviActiveObj);
                asm.Jne("avi_cb_dec");
                asm.B(0x3b, 0x0d); asm.U32(vaAviCsOwner);
                asm.Jne("avi_cb_dec");
                asm.B(0x83, 0xb9, 0xb0, 0x00, 0x00, 0x00, 0x00);     // playing != 0?
                asm.Je("avi_cb_dec");
                asm.B(0x56, 0x8b, 0xf1);                             // push esi; mov esi, ecx
                asm.B(0x8d, 0x86, 0xcc, 0x00, 0x00, 0x00);           // lea eax, [esi+0xcc]
                asm.B(0x50, 0xff, 0x15); asm.U32(IatEnterCriticalSection);
                asm.B(0x3b, 0x35); asm.U32(vaAviActiveObj);
                asm.Jne("avi_cb_unlock");
                asm.B(0x83, 0xbe, 0xb0, 0x00, 0x00, 0x00, 0x00);
                asm.Je("avi_cb_unlock");
                asm.B(0x8b, 0xce);
                asm.CallAbs(GfxFnAviOnTimer);
                asm.Label("avi_cb_unlock");
                asm.B(0x8d, 0x86, 0xcc, 0x00, 0x00, 0x00);
                asm.B(0x50, 0xff, 0x15); asm.U32(IatLeaveCriticalSection);
                asm.B(0x5e);                                         // pop esi
                asm.Label("avi_cb_dec");
                asm.B(0xf0, 0xff, 0x0d); asm.U32(vaAviInCb);         // lock dec [vaAviInCb]
                asm.B(0xc2, 0x14, 0x00);                             // ret 0x14

                // 2e. AviPlayer_StopTimer (0x0043ed13, 8 B): clear active owner, kill timer, wait for vaAviInCb==0, stop DSound
                asm.Align(16);
                uint vaAviStop = asm.Label("gfx_avi_stop_timer");
                asm.B(0x8b, 0xc6);                                   // mov eax, esi
                asm.B(0x33, 0xd2);                                   // xor edx, edx
                asm.B(0xf0, 0x0f, 0xb1, 0x15); asm.U32(vaAviActiveObj); // full barrier clear if owner==esi
                asm.B(0xc7, 0x86, 0xb0, 0x00, 0x00, 0x00); asm.U32(0);  // playing = 0
                asm.B(0x33, 0xd2);
                asm.B(0x87, 0x96, 0xc4, 0x00, 0x00, 0x00);           // xchg [esi+0xc4], edx
                asm.B(0x85, 0xd2); asm.Je("avi_st_no_tmr");
                asm.B(0x52, 0xff, 0x15); asm.U32(IatTimeKillEvent);
                asm.Label("avi_st_no_tmr");
                asm.B(0x53);                                         // push ebx
                asm.B(0xbb); asm.U32(500u);                          // bounded wait (~500ms) for in-flight callbacks
                asm.Label("avi_st_drain");
                asm.B(0x83, 0x3d); asm.U32(vaAviInCb); asm.B(0x00);
                asm.Je("avi_st_drained");
                asm.B(0x6a, 0x01, 0xff, 0x15); asm.U32(IatSleep);
                asm.B(0x4b); asm.Jne("avi_st_drain");
                asm.Label("avi_st_drained");
                asm.B(0x5b);                                         // pop ebx
                asm.B(0xa1); asm.U32(GpDSound);
                asm.B(0x85, 0xc0); asm.Je("avi_st_done");
                asm.B(0x8b, 0x86, 0x24, 0x02, 0x00, 0x00);
                asm.B(0x85, 0xc0); asm.Je("avi_st_done");
                asm.B(0x50, 0x8b, 0x08, 0xff, 0x51, 0x48);           // pDSBuf->Stop()
                asm.Label("avi_st_done");
                asm.B(0x5e, 0xc3);                                   // pop esi; ret

                // 2f. AviPlayer_CloseStreams cleanup (0x0043e638, 5 B): release audio stream & HIC, AVIFileExit, DeleteCS via independent flag
                asm.Align(16);
                uint vaAviClose = asm.Label("gfx_avi_close_leak");
                asm.B(0x57);                                         // push edi
                asm.B(0x3b, 0x35); asm.U32(vaAviActiveObj);
                asm.Je("avi_cl_stop");
                asm.B(0x83, 0xbe, 0xc4, 0x00, 0x00, 0x00, 0x00);
                asm.Je("avi_cl_stopped");
                asm.Label("avi_cl_stop");
                asm.B(0x8b, 0xce);
                asm.CallAbs(GfxFnAviStopTimer);
                asm.Label("avi_cl_stopped");
                asm.B(0xc7, 0x86, 0xe4, 0x00, 0x00, 0x00); asm.U32(0);

                // Release audio PAVISTREAM [esi+0x190]
                asm.B(0x33, 0xc0);
                asm.B(0x87, 0x86, 0x90, 0x01, 0x00, 0x00);
                asm.B(0x85, 0xc0); asm.Je("avi_cl_no_aud");
                asm.B(0x50);
                asm.CallAbs(FnAviStreamRelease);
                asm.Label("avi_cl_no_aud");

                // End decompression & ICClose([esi+0x17c])
                asm.B(0x33, 0xc0);
                asm.B(0x87, 0x86, 0x7c, 0x01, 0x00, 0x00);
                asm.B(0x85, 0xc0); asm.Je("avi_cl_no_hic");
                asm.B(0x8b, 0xf8);
                asm.B(0x6a, 0x00, 0x6a, 0x00, 0x68); asm.U32(0x400eu); // ICM_DECOMPRESS_END
                asm.B(0x57);
                asm.CallAbs(FnIcSendMessage);
                asm.B(0xa1); asm.U32(vaFnIcClose);
                asm.B(0x85, 0xc0); asm.Jne("avi_cl_have_icc");
                asm.B(0x68); asm.U32(vaStrMsvfw);
                asm.B(0xff, 0x15); asm.U32(IatGetModuleHandleA);
                asm.B(0x85, 0xc0); asm.Je("avi_cl_no_hic");
                asm.B(0x68); asm.U32(vaStrIcClose);
                asm.B(0x50);
                asm.B(0xff, 0x15); asm.U32(IatGetProcAddress);
                asm.B(0xa3); asm.U32(vaFnIcClose);
                asm.B(0x85, 0xc0); asm.Je("avi_cl_no_hic");
                asm.Label("avi_cl_have_icc");
                asm.B(0x57, 0xff, 0xd0);
                asm.Label("avi_cl_no_hic");

                asm.CallAbs(FnAviFileExit);

                // DeleteCriticalSection(esi+0xcc) iff independent vaAviCsOwner == esi
                asm.B(0x8b, 0xc6);                                   // mov eax, esi
                asm.B(0x33, 0xd2);                                   // xor edx, edx
                asm.B(0xf0, 0x0f, 0xb1, 0x15); asm.U32(vaAviCsOwner);
                asm.Jne("avi_cl_no_cs");
                asm.B(0x8d, 0x86, 0xcc, 0x00, 0x00, 0x00);
                asm.B(0x50, 0xb8); asm.U32(fnDeleteCs); asm.B(0xff, 0xd0);
                asm.Label("avi_cl_no_cs");
                asm.B(0x5f);                                         // pop edi
                asm.JmpAbs(0x0043e63du);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_avi_ctor_init"),  MakeJmpPatch(0x0043e5f1u, vaAviCtor, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_avi_close_ent"),  MakeJmpPatch(0x0043e600u, vaAviCloseEnt, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_avi_start_tmr"),  MakeJmpPatch(0x0043ec90u, vaAviStart, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_avi_time_cb"),    MakeJmpPatch(0x0043ec80u, vaAviTimeCb, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_avi_stop_timer"), MakeJmpPatch(0x0043ed13u, vaAviStop, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_avi_close_leak"), MakeJmpPatch(0x0043e638u, vaAviClose, 5), log)) ok++;
                    if (ok == 6) applied.Add("fix_avi_timer_race(6/6)");
                    else log("WARN: fix_avi_timer_race partial=" + ok + "/6");
                });
            }

            // 3. fix_sprite_spans: IconGroup_ComputeRowSpans (0x0043c8e1..0x0043c8fe)
            if (cfg.FixSpriteSpans)
            {
                asm.Align(16);
                uint vaSpanInc = asm.Label("gfx_span_end_inc");
                asm.B(0x40);
                asm.B(0x33, 0xc9, 0x8b, 0xfb, 0x66, 0x8b, 0x4e, 0x0e);
                asm.JmpAbs(0x0043c906u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_span_w1"),      new byte[] { 0x7c, 0x2f }, log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_span_col0"),    new byte[] { 0x7d, 0xf2 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_span_end_inc"), MakeJmpPatch(0x0043c8feu, vaSpanInc, 8), log)) ok++;
                    if (ok == 3) applied.Add("fix_sprite_spans(3/3)");
                    else log("WARN: fix_sprite_spans partial=" + ok + "/3");
                });
            }

            // 4. fix_font_cache + GFX-12 (FillRect bottom 39->40) + GFX-07 (EngFont 0x20..0x7E & GBK trail byte guards)
            if (cfg.FixFontCache)
            {
                asm.Align(16);
                uint vaFontHitChk = asm.Label("gfx_font_hit_chk");
                asm.B(0x85, 0xdb); asm.JccAbs(0x84, 0x0043d45fu);
                asm.B(0x80, 0x3b, 0x00); asm.JccAbs(0x84, 0x0043d45fu);
                asm.B(0x3b, 0xc6);
                asm.JccAbs(0x85, 0x0043d2dbu);
                asm.B(0x8b, 0x85, 0x00, 0x01, 0x00, 0x00);
                asm.B(0x3b, 0x85, 0x0c, 0x01, 0x00, 0x00);
                asm.JccAbs(0x85, 0x0043d2dbu);
                asm.B(0x8b, 0x85, 0x04, 0x01, 0x00, 0x00);
                asm.B(0x3b, 0x85, 0x10, 0x01, 0x00, 0x00);
                asm.JccAbs(0x85, 0x0043d2dbu);
                asm.JmpAbs(0x0043d432u);

                asm.Align(16);
                uint vaFontStore = asm.Label("gfx_font_store");
                asm.B(0xff, 0x92, 0x80, 0x00, 0x00, 0x00);
                asm.B(0x8b, 0xb4, 0x24, 0x9c, 0x00, 0x00, 0x00);
                asm.B(0x85, 0xf6); asm.Je("fnt_cp_done");
                asm.B(0x8d, 0x7d, 0x08);
                asm.B(0xb9); asm.U32(246u);
                asm.B(0xfc);
                asm.Label("fnt_cp");
                asm.B(0xac);
                asm.B(0xaa);
                asm.B(0x84, 0xc0); asm.Je("fnt_cp_ok");
                asm.B(0x49); asm.Jne("fnt_cp");
                asm.B(0xc6, 0x45, 0x08, 0x00);
                asm.Jmp("fnt_cp_done");
                asm.Label("fnt_cp_ok");
                asm.B(0x8b, 0x85, 0x0c, 0x01, 0x00, 0x00);
                asm.B(0x89, 0x85, 0x00, 0x01, 0x00, 0x00);
                asm.B(0x8b, 0x85, 0x10, 0x01, 0x00, 0x00);
                asm.B(0x89, 0x85, 0x04, 0x01, 0x00, 0x00);
                asm.Label("fnt_cp_done");
                asm.JmpAbs(0x0043d432u);

                // GFX-07a: EngFont_DrawGlyph (0x0043ce8a, 5 B): skip chars outside 0x20..0x7E
                asm.Align(16);
                uint vaEngGlyphRng = asm.Label("gfx_engfont_glyph_rng");
                asm.B(0x8b, 0x74, 0x24, 0x18);                       // mov esi, [esp+0x18] (ch)
                asm.B(0x81, 0xe6, 0xff, 0x00, 0x00, 0x00);           // and esi, 0xff
                asm.B(0x83, 0xfe, 0x20); asm.Jb("ef_gl_skip");
                asm.B(0x83, 0xfe, 0x7e); asm.Ja("ef_gl_skip");
                asm.B(0x57);                                         // push edi
                asm.JmpAbs(0x0043ce8fu);
                asm.Label("ef_gl_skip");
                asm.B(0x5e, 0x5d, 0x5b, 0xc2, 0x0c, 0x00);           // pop esi; pop ebp; pop ebx; ret 0x0c

                // GFX-07b: EngFont_DrawText (0x0043d073, 9 B): valid GBK skips 2B, invalid GBK trail or non-0x20..0x7E skips 1B
                asm.Align(16);
                uint vaEngTextGbk = asm.Label("gfx_engfont_text_gbk");
                asm.B(0x80, 0xf9, 0xa0); asm.Jb("ef_tx_ascii");      // lead < 0xA0?
                asm.B(0x3c, 0xa0); asm.Jae("ef_tx_gbk");             // valid GBK pair?
                asm.Jmp("ef_tx_skip1");                              // invalid GBK trail (< 0xA0) -> skip 1 byte safely
                asm.Label("ef_tx_gbk");
                asm.JmpAbs(0x0043d07cu);
                asm.Label("ef_tx_ascii");
                asm.B(0x80, 0xf9, 0x20); asm.Jb("ef_tx_skip1");
                asm.B(0x80, 0xf9, 0x7e); asm.Ja("ef_tx_skip1");
                asm.JmpAbs(0x0043d08au);
                asm.Label("ef_tx_skip1");
                asm.B(0x8b, 0x54, 0x24, 0x20);                       // mov edx, [esp+0x20] (text ptr)
                asm.B(0x45);                                         // inc ebp
                asm.JmpAbs(0x0043d0bdu);                             // mov eax, ebp; and eax, 0xffff; cmp [edx+eax], 0

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_font_hit_chk"),      MakeJmpPatch(0x0043d2d3u, vaFontHitChk, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_font_fillrect_h"),   new byte[] { 0xc7, 0x44, 0x24, 0x28, 0x28, 0x00, 0x00, 0x00 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_font_store"),        MakeJmpPatch(0x0043d42cu, vaFontStore, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_engfont_glyph_rng"), MakeJmpPatch(0x0043ce8au, vaEngGlyphRng, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_engfont_text_gbk"),  MakeJmpPatch(0x0043d073u, vaEngTextGbk, 9), log)) ok++;
                    if (ok == 5) applied.Add("fix_font_cache_and_bounds(5/5)");
                    else log("WARN: fix_font_cache_and_bounds partial=" + ok + "/5");
                });
            }

            // 5. fix_flc_skip extensions: GFX-17 header AND-logic + GFX-06 SS2 odd-width 0x8000 fix + GFX-18 chunkSize>=6
            // Note: GFX-14 FLC frame-rate formula is intentionally left untouched for asset compatibility.
            if (cfg.FixFlcSkip)
            {
                // GFX-06: FLC_DecodeSs2 (0x0043b5c3, 8 B): write 0x8000|val to x = width - 1, read next packet-count word, decode or y++
                asm.Align(16);
                uint vaSs2LastPx = asm.Label("gfx_flc_ss2_lastpx");
                asm.B(0x8b, 0x54, 0x24, 0x30);                       // mov edx, [esp+0x30] (dstFb)
                asm.B(0x8d, 0x4c, 0x24, 0x34);                       // lea ecx, [esp+0x34] (&local_byte)
                asm.B(0x51);                                         // push ecx
                asm.B(0x52);                                         // push edx
                asm.B(0x25, 0xff, 0xff, 0x00, 0x00);                 // and eax, 0xffff (y)
                asm.B(0x6a, 0x01);                                   // push 1 (count)
                asm.B(0x50);                                         // push eax (y)
                asm.B(0x0f, 0xb7, 0x8f, 0xac, 0x01, 0x00, 0x00);     // movzx ecx, word [edi+0x1ac] (width)
                asm.B(0x85, 0xc9); asm.Je("ss2_zero_w");
                asm.B(0x49);                                         // dec ecx (x = width - 1)
                asm.B(0x51);                                         // push ecx
                asm.B(0x8b, 0xcf);                                   // mov ecx, edi (this)
                asm.B(0x88, 0x5c, 0x24, 0x48);                       // mov [esp+0x48], bl (local_byte = val)
                asm.CallAbs(GfxFnFlcWriteRowSpan);                   // __thiscall ret 0x14
                asm.Jmp("ss2_after_px");
                asm.Label("ss2_zero_w");
                asm.B(0x83, 0xc4, 0x10);                             // drop 4 pushed args
                asm.Label("ss2_after_px");
                asm.B(0x8b, 0x44, 0x24, 0x14);                       // mov eax, [esp+0x14] (y)
                asm.B(0x0f, 0xb7, 0x1e);                             // movzx ebx, word [esi] (next packet count word)
                asm.B(0x83, 0xc6, 0x02);                             // add esi, 2
                asm.B(0xf7, 0xc3); asm.U32(0x0000c000u);             // test ebx, 0xc000
                asm.Jne("ss2_inc_y");                                // guard unexpected control word
                asm.B(0x85, 0xdb); asm.Jle("ss2_inc_y");             // 0 packets -> advance y
                asm.JmpAbs(0x0043b5fcu);                             // decode ebx packets on this row, then y++
                asm.Label("ss2_inc_y");
                asm.JmpAbs(0x0043b6fbu);                             // mov eax,[esp+0x14]; inc eax; mov [esp+0x14],eax; dec lines

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_flc_hdr_1"),      new byte[] { 0x75, 0x14 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_flc_hdr_2"),      new byte[] { 0x75, 0x0a }, log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_flc_ss2_lastpx"), MakeJmpPatch(0x0043b5c3u, vaSs2LastPx, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_flc_chunk_min6"), new byte[] { 0x83, 0xf9, 0x05, 0x76, 0x46 }, log)) ok++;
                    if (ok == 4) applied.Add("fix_flc_media(4/4)");
                    else log("WARN: fix_flc_media partial=" + ok + "/4");
                });
            }

            // 6. GFX-02 residual: Map_RenderViewport clamp negative camX/camY & bgW<=viewW / bgH<=viewH -> srcX/srcY = 0
            if (cfg.Fix1024x768)
            {
                asm.Align(16);
                uint vaMapCamClamp = asm.Label("gfx_map_vp_camclamp");
                asm.B(0x0f, 0xb7, 0x44, 0x24, 0x4c);                 // movzx eax, word [esp+0x4c] (bgW)
                asm.B(0x0f, 0xb7, 0x54, 0x24, 0x48);                 // movzx edx, word [esp+0x48] (viewW)
                asm.B(0x2b, 0xc2);                                   // sub eax, edx
                asm.Jg("mvp_x_pos");
                asm.B(0xc7, 0x44, 0x24, 0x38); asm.U32(0u);          // bgW <= viewW -> srcX = 0
                asm.Jmp("mvp_do_y");
                asm.Label("mvp_x_pos");
                asm.B(0x8b, 0x54, 0x24, 0x38);                       // mov edx, [esp+0x38] (srcX)
                asm.B(0x85, 0xd2); asm.Jge("mvp_x_ge0");
                asm.B(0x33, 0xd2);
                asm.Label("mvp_x_ge0");
                asm.B(0x3b, 0xd0); asm.Jl("mvp_x_ok");
                asm.B(0x8d, 0x50, 0xff);                             // max = bgW - viewW - 1
                asm.Label("mvp_x_ok");
                asm.B(0x89, 0x54, 0x24, 0x38);
                asm.Label("mvp_do_y");
                asm.B(0x0f, 0xb7, 0x44, 0x24, 0x44);                 // movzx eax, word [esp+0x44] (bgH)
                asm.B(0x0f, 0xb7, 0x54, 0x24, 0x40);                 // movzx edx, word [esp+0x40] (viewH)
                asm.B(0x2b, 0xc2);
                asm.Jg("mvp_y_pos");
                asm.B(0xc7, 0x44, 0x24, 0x3c); asm.U32(0u);          // bgH <= viewH -> srcY = 0
                asm.JmpAbs(0x00416d5cu);
                asm.Label("mvp_y_pos");
                asm.B(0x8b, 0x54, 0x24, 0x3c);                       // mov edx, [esp+0x3c] (srcY)
                asm.B(0x85, 0xd2); asm.Jge("mvp_y_ge0");
                asm.B(0x33, 0xd2);
                asm.Label("mvp_y_ge0");
                asm.B(0x3b, 0xd0); asm.Jl("mvp_y_ok");
                asm.B(0x8d, 0x50, 0xff);
                asm.Label("mvp_y_ok");
                asm.B(0x89, 0x54, 0x24, 0x3c);
                asm.JmpAbs(0x00416d5cu);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("gfx_map_vp_camclamp"), MakeJmpPatch(0x00416d1fu, vaMapCamClamp, 9), log))
                        applied.Add("fix_gfx02_camclamp");
                });
            }

            // 7. GFX-04 residual: MainGame_DrawMoneyAndHud clamp negative funds (+0x674) to 0
            if (cfg.FixHudSeconds)
            {
                asm.Align(16);
                uint vaFundsClamp = asm.Label("gfx_hud_funds_clamp");
                asm.B(0x8b, 0xbe, 0x74, 0x06, 0x00, 0x00);           // mov edi, [esi+0x674]
                asm.B(0x85, 0xff); asm.Jns("hud_f_ok");
                asm.B(0x33, 0xff);                                   // clamp < 0 -> 0
                asm.Label("hud_f_ok");
                asm.JmpAbs(0x0040d9deu);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("gfx_hud_funds_clamp"), MakeJmpPatch(0x0040d9d8u, vaFundsClamp, 6), log))
                        applied.Add("fix_gfx04_funds_clamp");
                });
            }

            // 8. GFX-10: Minimap crosshair & scanline RGB565 saturating green add (prevents carry into red bit 11)
            if (cfg.FixMinimapScanline)
            {
                uint vaMmH = EmitMinimapSatGreenCave(asm, "gfx_mm_xhair_h", false, 0x00416b8eu);
                uint vaMmV = EmitMinimapSatGreenCave(asm, "gfx_mm_xhair_v", false, 0x00416bdfu);
                uint vaMmS = EmitMinimapSatGreenCave(asm, "gfx_mm_scanline", true, 0x00416c5au);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_mm_xhair_h"),  MakeJmpPatch(0x00416b6fu, vaMmH, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_mm_xhair_v"),  MakeJmpPatch(0x00416bc0u, vaMmV, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_mm_scanline"), MakeJmpPatch(0x00416c35u, vaMmS, 11), log)) ok++;
                    if (ok == 3) applied.Add("fix_gfx10_minimap_satgreen(3/3)");
                    else log("WARN: fix_gfx10_minimap_satgreen partial=" + ok + "/3");
                });
            }

            // 9. GFX-15: Map_DrawMinimapUnits Pass 2 hide<100 || g_EditMode!=0 parity with Pass 1
            if (cfg.FixMinimapSwap)
            {
                asm.Align(16);
                uint vaMmPass2 = asm.Label("gfx_mm_units_pass2");
                asm.B(0x66, 0x83, 0xbb, 0x3e, 0x01, 0x00, 0x00, 0x64); // cmp word [ebx+0x13e], 100
                asm.JccAbs(0x82, 0x00416903u);                         // jb draw
                asm.B(0x80, 0x3d); asm.U32(GfxGlobalEditMode); asm.B(0x00);
                asm.JccAbs(0x84, 0x004169a8u);                         // je skip
                asm.JmpAbs(0x00416903u);

                patchJobs.Add(() =>
                {
                    if (VerifyAndWrite(GetSig("gfx_mm_units_pass2"), MakeJmpPatch(0x004168f5u, vaMmPass2, 8), log))
                        applied.Add("fix_gfx15_minimap_pass2");
                });
            }

            // 10. GFX-08/09/13/23/26
            if (cfg.FixSimMinor)
            {
                // GFX-08: BK%d_G scanline cache tracks build progress (+0x13c) per stationType
                byte[] initProg = new byte[512];
                for (int i = 0; i < initProg.Length; i++) initProg[i] = 0xff;
                asm.Align(4);
                uint vaLastBkGProg = asm.AddDataBytes(initProg);

                asm.Align(16);
                uint vaBkGProg = asm.Label("gfx_bkg_prog_dirty");
                asm.B(0x8b, 0x50, 0x24);                             // mov edx, [eax+0x24] (cached id)
                asm.B(0x33, 0xc9);
                asm.B(0x66, 0x8b, 0x4f, 0x02);                       // mov cx, [edi+0x02] (cur id)
                asm.B(0x3b, 0xd1); asm.Jne("bkg_miss");
                asm.B(0x0f, 0xb6, 0x4f, 0x10);                       // movzx ecx, byte [edi+0x10] (stationType)
                asm.B(0x66, 0x8b, 0x97, 0x3c, 0x01, 0x00, 0x00);     // mov dx, [edi+0x13c] (cur prog)
                asm.B(0x66, 0x3b, 0x14, 0x4d); asm.U32(vaLastBkGProg); // cmp dx, [vaLastBkGProg + ecx*2]
                asm.JccAbs(0x84, 0x0042a017u);                       // cache hit (same id AND same prog)
                asm.Label("bkg_miss");
                asm.B(0x0f, 0xb6, 0x4f, 0x10);
                asm.B(0x66, 0x8b, 0x97, 0x3c, 0x01, 0x00, 0x00);
                asm.B(0x66, 0x89, 0x14, 0x4d); asm.U32(vaLastBkGProg);
                asm.JmpAbs(0x00429c78u);                             // re-render

                // GFX-09: Station_Draw green dissolve RGB565 saturation clamp (<= 0x07C0)
                asm.Align(16);
                uint vaDis1 = asm.Label("gfx_dissolve_clamp1");
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x03, 0xf0);                                   // add esi, eax
                asm.B(0x81, 0xfe); asm.U32(0x07c0u);
                asm.Jbe("dis1_ok");
                asm.B(0xbe); asm.U32(0x07c0u);
                asm.Label("dis1_ok");
                asm.JmpAbs(0x00429b49u);

                asm.Align(16);
                uint vaDis2 = asm.Label("gfx_dissolve_clamp2");
                asm.B(0x83, 0xc4, 0x04);
                asm.B(0x03, 0xf0);
                asm.B(0x81, 0xfe); asm.U32(0x07c0u);
                asm.Jbe("dis2_ok");
                asm.B(0xbe); asm.U32(0x07c0u);
                asm.Label("dis2_ok");
                asm.JmpAbs(0x00429b49u);

                // GFX-13: Gfx_BlendGreenMonoSpan16 read source (*param_4 = [edi]) instead of dst (*param_3 = [esi])
                asm.Align(16);
                uint vaGreenMono = asm.Label("gfx_green_mono_src");
                asm.B(0x83, 0xc4, 0x0c);                             // add esp, 12
                asm.B(0x66, 0x23, 0x07);                             // and ax, [edi]
                asm.B(0x66, 0x89, 0x06);                             // mov [esi], ax
                asm.JmpAbs(0x004384a6u);

                // GFX-23: StationMgr_DrawBuildPreview draw red X for ALL invalid footprint tiles & set "Out Base Range" if local_30==0
                asm.Align(16);
                uint vaBuildPrevX = asm.Label("gfx_buildprev_allx");
                // Entry: esi=col, [esp+0x10]=row, [esp+0x34]=local_30, [esp+0x40]=color
                asm.B(0x53, 0x56, 0x57, 0x55);                       // push ebx, esi, edi, ebp (+0x10)
                asm.B(0x83, 0x7c, 0x24, 0x44, 0x00);                 // cmp [esp+0x44], 0 (local_30 == 0?)
                asm.Jne("bp_no_msg");
                asm.B(0x6a, 0x01);                                   // push 1
                asm.B(0x68); asm.U32(GfxStrOutBaseRange);            // push "Out Base Range" (localized)
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.CallAbs(MainGameSetStatusText);                  // __thiscall ret 8
                asm.Label("bp_no_msg");
                asm.B(0x8b, 0x5c, 0x24, 0x08);                       // ebx = saved col (esi)
                asm.B(0x8d, 0x1c, 0x9b);                             // col * 5
                asm.B(0xc1, 0xe3, 0x03);                             // x1 = col * 40
                asm.B(0x8b, 0x7c, 0x24, 0x20);                       // edi = row ([esp+0x10+0x10])
                asm.B(0x8d, 0x3c, 0xbf);                             // row * 5
                asm.B(0xc1, 0xe7, 0x03);                             // y1 = row * 40
                asm.B(0x8d, 0x73, 0x27);                             // x2 = x1 + 39
                asm.B(0x8d, 0x6f, 0x27);                             // y2 = y1 + 39
                // 6 Gfx_DrawLine(xA, yA, xB, yB, color) calls (__cdecl, add esp, 0x14 each)
                EmitBuildPrevLine(asm, 0x57, 0x56, 0x57, 0x53);      // (x1, y1) -> (x2, y1)
                EmitBuildPrevLine(asm, 0x55, 0x56, 0x55, 0x53);      // (x1, y2) -> (x2, y2)
                EmitBuildPrevLine(asm, 0x55, 0x53, 0x57, 0x53);      // (x1, y1) -> (x1, y2)
                EmitBuildPrevLine(asm, 0x55, 0x56, 0x57, 0x56);      // (x2, y1) -> (x2, y2)
                EmitBuildPrevLine(asm, 0x55, 0x56, 0x57, 0x53);      // (x1, y1) -> (x2, y2)
                EmitBuildPrevLine(asm, 0x57, 0x56, 0x55, 0x53);      // (x1, y2) -> (x2, y1)
                asm.B(0x5d, 0x5f, 0x5e, 0x5b);                       // pop ebp, edi, esi, ebx
                asm.JmpAbs(0x0041ef06u);                             // continue inner loop!

                // GFX-26a/b: Station_DrawSelectionBars maxHP ([edi+0x54]) <= 0 div-by-zero guards
                uint vaSelDiv1 = EmitSelBarDivCave(asm, "gfx_selbar_div1", 0x0042b2f9u);
                uint vaSelDiv2 = EmitSelBarDivCave(asm, "gfx_selbar_div2", 0x0042b31du);

                // GFX-26c: Math_RandModNoRepeat (0x00438260, 6 B) mod == 0 -> 0
                asm.Align(16);
                uint vaRandNoRep = asm.Label("gfx_rand_norep_z");
                asm.B(0x66, 0x83, 0x7c, 0x24, 0x04, 0x00);           // cmp word [esp+0x04], 0
                asm.Jne("rnr_ok");
                asm.B(0x33, 0xc0, 0xc3);                             // xor eax, eax; ret
                asm.Label("rnr_ok");
                asm.B(0x56, 0x57, 0x8b, 0x7c, 0x24, 0x0c);           // push esi; push edi; mov edi, [esp+0x0c]
                asm.JmpAbs(0x00438266u);

                // GFX-26d: Math_RandModChurn (0x004382be, 10 B) mod == 0 -> 0
                asm.Align(16);
                uint vaRandChurn = asm.Label("gfx_rand_churn_z");
                asm.B(0x8b, 0x74, 0x24, 0x0c);
                asm.B(0x81, 0xe6, 0xff, 0xff, 0x00, 0x00);
                asm.B(0x85, 0xf6); asm.Jne("rch_ok");
                asm.B(0x33, 0xc0, 0x5f, 0x5e, 0xc3);                 // xor eax, eax; pop edi; pop esi; ret
                asm.Label("rch_ok");
                asm.JmpAbs(0x004382c8u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_bkg_prog_dirty"),  MakeJmpPatch(0x00429c67u, vaBkGProg, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_dissolve_clamp1"), MakeJmpPatch(0x00429b07u, vaDis1, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_dissolve_clamp2"), MakeJmpPatch(0x00429b40u, vaDis2, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_green_mono_src"),  MakeJmpPatch(0x00438499u, vaGreenMono, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_buildprev_allx"),  MakeJmpPatch(0x0041ef44u, vaBuildPrevX, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_selbar_div1"),     MakeJmpPatch(0x0042b2f2u, vaSelDiv1, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_selbar_div2"),     MakeJmpPatch(0x0042b316u, vaSelDiv2, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_rand_norep_z"),    MakeJmpPatch(0x00438260u, vaRandNoRep, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_rand_churn_z"),    MakeJmpPatch(0x004382beu, vaRandChurn, 10), log)) ok++;
                    if (ok == 9) applied.Add("fix_gfx_render_minor(9/9)");
                    else log("WARN: fix_gfx_render_minor partial=" + ok + "/9");
                });
            }

            // 11. GFX-16/20(lossless)/22/24: ResFile bounds/close, BMP header/bounds/null (NO stride change!), IconGroup empty/0-match
            if (cfg.FixFileBounds)
            {
                // GFX-24: ResFile_Close (0x0043a7e0, 9 B): clear g_ActiveResFile ONLY if this == g_ActiveResFile
                asm.Align(16);
                uint vaResClose = asm.Label("gfx_res_close");
                asm.B(0x51);                                         // push ecx (this)
                asm.B(0x8b, 0x01);                                   // mov eax, [ecx] (hFile)
                asm.B(0x50);
                asm.B(0xff, 0x15); asm.U32(GfxIatCloseHandle);       // CloseHandle(hFile)
                asm.B(0x59);                                         // pop ecx (this)
                asm.B(0x39, 0x0d); asm.U32(GfxGlobalActiveResFile);  // cmp [g_ActiveResFile], ecx
                asm.Jne("rc_done");
                asm.B(0xc7, 0x05); asm.U32(GfxGlobalActiveResFile); asm.U32(0u);
                asm.Label("rc_done");
                asm.B(0xc3);

                // GFX-16a: ResFile_FindEntry (0x0043a841, 9 B): Mem_Malloc null guard + bounded 15B copy + NUL + zero entry count local_8
                asm.Align(16);
                uint vaResFindCopy = asm.Label("gfx_res_find_copy");
                asm.B(0x85, 0xd2); asm.JccAbs(0x84, 0x0043a9c9u);    // Mem_Malloc returned NULL -> return 0
                asm.B(0x8b, 0xf5);                                   // mov esi, ebp (src name)
                asm.B(0x8b, 0xfa);                                   // mov edi, edx (dst entry+0x00)
                asm.B(0xb9); asm.U32(15u);                           // max 15 chars (+1 NUL = 16B field)
                asm.Label("rf_cp");
                asm.B(0x8a, 0x06);                                   // mov al, [esi]
                asm.B(0x88, 0x07);                                   // mov [edi], al
                asm.B(0x84, 0xc0); asm.Je("rf_cp_done");
                asm.B(0x46, 0x47);
                asm.B(0x49); asm.Jne("rf_cp");
                asm.Label("rf_cp_done");
                asm.B(0xc6, 0x07, 0x00);                             // always NUL terminate at stop position
                asm.B(0xc6, 0x42, 0x0f, 0x00);                       // also guarantee byte [edx+15] = 0
                asm.B(0x66, 0xc7, 0x44, 0x24, 0x5c, 0x00, 0x00);     // local_8 = 0 (safe on truncated header read)
                asm.B(0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00);           // SetFilePointer args (0, NULL, 0)
                asm.B(0x89, 0x54, 0x24, 0x20);                       // save local_50 (shifted +0x0c)
                asm.JmpAbs(0x0043a86au);

                // GFX-16b: ResFile_Read (0x0043aa33, 5 B): clamp len <= size - cursor, advance cursor by actual bytesRead
                asm.Align(16);
                uint vaResRead = asm.Label("gfx_res_read_clamp");
                asm.B(0x53);                                         // push ebx
                asm.B(0x8b, 0x5c, 0x24, 0x14);                       // mov ebx, [esp+0x14] (len)
                asm.B(0x8b, 0x46, 0x10);                             // mov eax, [esi+0x10] (entry->size)
                asm.B(0x2b, 0x46, 0x18);                             // sub eax, [esi+0x18] (remaining)
                asm.Jbe("rr_zero");
                asm.B(0x3b, 0xd8); asm.Jbe("rr_len_ok");
                asm.B(0x8b, 0xd8);                                   // clamp len = remaining
                asm.Label("rr_len_ok");
                asm.B(0x8d, 0x44, 0x24, 0x18);                       // lea eax, [esp+0x18] (&bytesRead)
                asm.B(0xc7, 0x00); asm.U32(0u);                      // bytesRead = 0
                asm.B(0x6a, 0x00, 0x50, 0x53, 0x51, 0x52);
                asm.B(0xff, 0x15); asm.U32(GfxIatReadFile);
                asm.B(0x8b, 0x4e, 0x18);                             // cursor
                asm.B(0x03, 0x4c, 0x24, 0x18);                       // += actual bytesRead
                asm.B(0x89, 0x4e, 0x18);
                asm.B(0x5b, 0x5f, 0x0f, 0xbe, 0xc0, 0x5e, 0xc2, 0x0c, 0x00);
                asm.Label("rr_zero");
                asm.B(0x5b, 0x33, 0xc0, 0x5f, 0x5e, 0xc2, 0x0c, 0x00);

                // GFX-16c: ResFile_Seek (0x0043aa60, 8 B): validate 0 <= newCur < size BEFORE mutating entry->cursor
                asm.Align(16);
                uint vaResSeek = asm.Label("gfx_res_seek_safe");
                asm.B(0x8b, 0x54, 0x24, 0x0c);                       // edx = origin
                asm.B(0x8b, 0x44, 0x24, 0x04);                       // eax = entry
                asm.B(0x56, 0x57);                                   // push esi, edi
                asm.B(0x8b, 0x7c, 0x24, 0x10);                       // edi = offset
                asm.B(0x85, 0xd2); asm.Je("rs_set");
                asm.B(0x4a); asm.Je("rs_cur");
                asm.B(0x4a); asm.Je("rs_end");
                asm.B(0x8b, 0x70, 0x18); asm.Jmp("rs_chk");          // unknown origin: keep current
                asm.Label("rs_set");
                asm.B(0x8b, 0xf7); asm.Jmp("rs_chk");
                asm.Label("rs_cur");
                asm.B(0x8b, 0x70, 0x18); asm.B(0x03, 0xf7); asm.Jmp("rs_chk");
                asm.Label("rs_end");
                asm.B(0x8b, 0x70, 0x10); asm.B(0x03, 0xf7);
                asm.Label("rs_chk");
                asm.B(0x3b, 0x70, 0x10); asm.Jae("rs_fail");         // unsigned >= size -> fail WITHOUT mutating cursor!
                asm.B(0x89, 0x70, 0x18);                             // commit new cursor
                asm.B(0x8b, 0x50, 0x14); asm.B(0x03, 0xd6);          // offset + newCur
                asm.B(0x8b, 0x01);                                   // this->hFile
                asm.B(0x6a, 0x00, 0x6a, 0x00, 0x52, 0x50);
                asm.B(0xff, 0x15); asm.U32(GfxIatSetFilePointer);
                asm.B(0x5f, 0x5e, 0xc2, 0x0c, 0x00);
                asm.Label("rs_fail");
                asm.B(0x83, 0xc8, 0xff);                             // eax = -1
                asm.B(0x5f, 0x5e, 0xc2, 0x0c, 0x00);

                // GFX-20 (lossless header validation only; row stride width*3 intentionally untouched!)
                asm.Align(16);
                uint vaBmpHdr = asm.Label("gfx_bmp_load_hdr");
                asm.B(0x66, 0x83, 0x3e, 0x18); asm.JccAbs(0x85, 0x0043bf09u); // biBitCount != 24
                asm.B(0x66, 0x81, 0xbb, 0x04, 0x01, 0x00, 0x00, 0x42, 0x4d);  // bfType == 'BM'
                asm.JccAbs(0x85, 0x0043bf09u);
                asm.B(0x83, 0xbb, 0x24, 0x01, 0x00, 0x00, 0x00);              // biCompression == BI_RGB (0)
                asm.JccAbs(0x85, 0x0043bf09u);
                asm.B(0x8b, 0x83, 0x18, 0x01, 0x00, 0x00);                    // biWidth
                asm.B(0x85, 0xc0); asm.JccAbs(0x8e, 0x0043bf09u);             // <= 0
                asm.B(0x3d); asm.U32(8192u); asm.JccAbs(0x87, 0x0043bf09u);   // > 8192
                asm.B(0x8b, 0x83, 0x1c, 0x01, 0x00, 0x00);                    // biHeight
                asm.B(0x85, 0xc0); asm.JccAbs(0x8e, 0x0043bf09u);             // <= 0
                asm.B(0x3d); asm.U32(8192u); asm.JccAbs(0x87, 0x0043bf09u);   // > 8192
                asm.JmpAbs(0x0043bf1cu);

                // GFX-20 (lossless Mem_Malloc null & surface bounds guard; row stride width*3 untouched!)
                asm.Align(16);
                uint vaBmpDec = asm.Label("gfx_bmp_dec_guard");
                asm.B(0x85, 0xf6); asm.JccAbs(0x84, 0x0043c0bau);             // lineBuf == NULL -> pop & ret
                asm.B(0xa1); asm.U32(GActiveSurface);
                asm.B(0x85, 0xc0); asm.JccAbs(0x84, 0x0043c0afu);             // g_ActiveSurface == NULL -> free lineBuf & ret
                asm.B(0x80, 0x78, 0x01, 0x02); asm.Jne("bd_pass");            // only check surface type 2 pixel copy
                asm.B(0x83, 0x78, 0x04, 0x00); asm.JccAbs(0x84, 0x0043c0afu); // pixels == NULL
                asm.B(0x8b, 0x4c, 0x24, 0x20);                                // ecx = dstX
                asm.B(0x85, 0xc9); asm.JccAbs(0x88, 0x0043c0afu);             // dstX < 0
                asm.B(0x0f, 0xb7, 0x93, 0x40, 0x01, 0x00, 0x00);              // edx = bmpW
                asm.B(0x03, 0xca);                                            // dstX + bmpW
                asm.B(0x0f, 0xb7, 0x50, 0x08);                                // surfW
                asm.B(0x3b, 0xca); asm.JccAbs(0x8f, 0x0043c0afu);             // > surfW
                asm.B(0x8b, 0x4c, 0x24, 0x24);                                // ecx = dstY
                asm.B(0x85, 0xc9); asm.JccAbs(0x88, 0x0043c0afu);             // dstY < 0
                asm.B(0x0f, 0xb7, 0x93, 0x42, 0x01, 0x00, 0x00);              // edx = bmpH
                asm.B(0x03, 0xca);                                            // dstY + bmpH
                asm.B(0x0f, 0xb7, 0x50, 0x0a);                                // surfH
                asm.B(0x3b, 0xca); asm.JccAbs(0x8f, 0x0043c0afu);             // > surfH
                asm.Label("bd_pass");
                asm.B(0x8a, 0x40, 0x01);                                      // mov al, [eax+1]
                asm.JmpAbs(0x0043bfaeu);

                // GFX-22a: IconGroup_Load empty name clears this[1]/this[2] (prevents uninit free in Dtor)
                asm.Align(16);
                uint vaIgEmpty = asm.Label("gfx_icongrp_empty");
                asm.B(0x33, 0xc0);
                asm.B(0x89, 0x45, 0x00);
                asm.B(0x89, 0x45, 0x04);
                asm.B(0x89, 0x45, 0x08);
                asm.B(0x66, 0x89, 0x45, 0x0c);
                asm.JmpAbs(0x0043c104u);

                // GFX-22b: IconGroup_Load 0-match wildcard avoids uninitialized local_3d4/pcVar7
                asm.Align(16);
                uint vaIgZero = asm.Label("gfx_icongrp_zero");
                asm.B(0x66, 0x83, 0x7d, 0x10, 0x00);
                asm.Jne("ig_has_frames");
                asm.B(0x33, 0xc0);
                asm.B(0x89, 0x45, 0x00);
                asm.B(0x89, 0x45, 0x04);
                asm.B(0x89, 0x45, 0x08);
                asm.B(0x66, 0x89, 0x45, 0x0c);
                asm.B(0x66, 0x89, 0x45, 0x0e);
                asm.JmpAbs(0x0043c77du);                                      // pop ebx, esi; restore SEH; ret 4
                asm.Label("ig_has_frames");
                asm.B(0xc7, 0x44, 0x24, 0x14); asm.U32(0u);
                asm.JmpAbs(0x0043c3f6u);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_res_close"),     MakeJmpPatch(0x0043a7e0u, vaResClose, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_res_find_copy"), MakeJmpPatch(0x0043a841u, vaResFindCopy, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_res_read_clamp"),MakeJmpPatch(0x0043aa33u, vaResRead, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_res_seek_safe"), MakeJmpPatch(0x0043aa60u, vaResSeek, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bmp_load_hdr"),  MakeJmpPatch(0x0043bf03u, vaBmpHdr, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_bmp_dec_guard"), MakeJmpPatch(0x0043bfa6u, vaBmpDec, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_icongrp_empty"), MakeJmpPatch(0x0043c0fbu, vaIgEmpty, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_icongrp_zero"),  MakeJmpPatch(0x0043c3e9u, vaIgZero, 13), log)) ok++;
                    if (ok == 8) applied.Add("fix_gfx_file_bounds(8/8)");
                    else log("WARN: fix_gfx_file_bounds partial=" + ok + "/8");
                });
            }

            // 12. fix_mp_security_init (DirectPlay portion kept in GfxMedia; ReceiveRoomPackets moved to ThingNet):
            //     op 0x06 sender<8, op 0x07 name cap 40B (NET-02), EnumPlayers<7 + nameBuf[0x50]=0 (NET-04),
            //     SendPacket this+0x11b4!=NULL (NET-08) + DPERR_BUSY backoff.
            if (cfg.FixMpSecurityInit)
            {
                // 12a. Opcode 0x06 (0x0040afcd, 8 B): drop if sender >= 8
                asm.Align(16);
                uint vaMpOp06 = asm.Label("gfx_mp_op06_sender");
                asm.B(0x80, 0x3d); asm.U32(0x0045aa4au); asm.B(0x08);
                asm.JccAbs(0x83, 0x0040af68u);
                asm.B(0xc6, 0x84, 0xc5, 0xe4, 0x0b, 0x00, 0x00, 0x01);
                asm.JmpAbs(0x0040afd5u);

                // 12b. Opcode 0x07 (0x0040b431, 5 B): cap player name at 40 B (NET-02: never read into pad)
                asm.Align(16);
                uint vaMpOp07 = asm.Label("gfx_mp_op07_cap");
                asm.B(0xc6, 0x05); asm.U32(0x0045aa51u + 40u); asm.B(0x00);
                asm.B(0x68); asm.U32(0x0045aa51u);
                asm.JmpAbs(0x0040b436u);

                // 12c. DPlay_EnumPlayersCallback (0x0043f6a0, 6 B): stop at count>=7, null-check lpName/lpszShortNameA, force dst[0x50]=0 (NET-04)
                asm.Align(16);
                uint vaMpEnum = asm.Label("gfx_mp_enum_cap");
                asm.B(0xa1); asm.U32(GNet);
                asm.B(0x85, 0xc0); asm.Je("mp_ep_stop");
                asm.B(0x0f, 0xb7, 0x88, 0xe8, 0x0c, 0x00, 0x00);     // movzx ecx, word [eax+0xce8]
                asm.B(0x83, 0xf9, 0x07); asm.Jae("mp_ep_stop");
                asm.B(0x8d, 0x14, 0xc9);                             // edx = ecx * 9
                asm.B(0x8d, 0x14, 0xd2);                             // edx = ecx * 81 (0x51)
                asm.B(0xc6, 0x84, 0x10, 0x3a, 0x0d, 0x00, 0x00, 0x00); // dst[0x50] = 0 (0x0cea + 0x50 = 0x0d3a)
                asm.B(0x8b, 0x44, 0x24, 0x0c);                       // eax = lpName
                asm.B(0x85, 0xc0); asm.Je("mp_ep_skip");
                asm.B(0x83, 0x78, 0x08, 0x00); asm.Je("mp_ep_skip"); // lpName->lpszShortNameA == NULL
                asm.B(0x6a, 0x50);
                asm.JmpAbs(0x0043f6a6u);
                asm.Label("mp_ep_skip");
                asm.B(0xb8); asm.U32(1u); asm.B(0xc2, 0x14, 0x00);   // return TRUE (keep enumerating)
                asm.Label("mp_ep_stop");
                asm.B(0x33, 0xc0, 0xc2, 0x14, 0x00);                 // return FALSE (stop enum)

                // 12d. DPlay_SendPacket (0x0043ff8f, 6 B): NET-08 null check this+0x11b4 (IDirectPlay2*)
                asm.Align(16);
                uint vaMpSendNull = asm.Label("gfx_mp_send_null");
                asm.B(0x8b, 0x86, 0xb4, 0x11, 0x00, 0x00);           // mov eax, [esi+0x11b4]
                asm.B(0x85, 0xc0); asm.Jne("mp_sn_ok");
                asm.B(0x83, 0xc4, 0x08);                             // drop push edi; push ebx
                asm.JmpAbs(0x0043fff3u);                             // return 0
                asm.Label("mp_sn_ok");
                asm.JmpAbs(0x0043ff95u);

                // 12e. DPlay_SendPacket (0x0043ffa6, 7 B): bounded DPERR_BUSY retry with Sleep(1) + return 0 on any negative HRESULT
                asm.Align(16);
                uint vaMpSend = asm.Label("gfx_mp_send_busy");
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x89, 0x0043ffebu);
                asm.B(0x3d, 0x0e, 0x01, 0x77, 0x88);
                asm.JccAbs(0x85, 0x0043fff3u);
                asm.B(0x55, 0xbd); asm.U32(32u);
                asm.Label("mp_sp_retry");
                asm.B(0x6a, 0x01, 0xff, 0x15); asm.U32(IatSleep);
                asm.B(0x8b, 0x86, 0xb4, 0x11, 0x00, 0x00);
                asm.B(0x85, 0xc0); asm.Je("mp_sp_fail");
                asm.B(0x8b, 0x96, 0xb8, 0x11, 0x00, 0x00);
                asm.B(0x57, 0x53, 0x6a, 0x00, 0x6a, 0x00, 0x52, 0x50);
                asm.B(0x8b, 0x08, 0xff, 0x51, 0x68);
                asm.B(0x85, 0xc0); asm.Jns("mp_sp_ok");
                asm.B(0x3d, 0x0e, 0x01, 0x77, 0x88);
                asm.Jne("mp_sp_fail");
                asm.B(0x4d); asm.Jne("mp_sp_retry");
                asm.Label("mp_sp_fail");
                asm.B(0x5d);
                asm.JmpAbs(0x0043fff3u);
                asm.Label("mp_sp_ok");
                asm.B(0x5d);
                asm.JmpAbs(0x0043ffebu);

                patchJobs.Add(() =>
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("gfx_mp_op06_sender"), MakeJmpPatch(0x0040afcdu, vaMpOp06, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_mp_op07_cap"),    MakeJmpPatch(0x0040b431u, vaMpOp07, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_mp_enum_cap"),    MakeJmpPatch(0x0043f6a0u, vaMpEnum, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_mp_send_null"),   MakeJmpPatch(0x0043ff8fu, vaMpSendNull, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("gfx_mp_send_busy"),   MakeJmpPatch(0x0043ffa6u, vaMpSend, 7), log)) ok++;
                    if (ok == 5) applied.Add("fix_mp_dplay_security(5/5)");
                    else log("WARN: fix_mp_dplay_security partial=" + ok + "/5");
                });
            }
        }

        private static void EmitMciOpenElement(
            Asm32 asm, string pfx, uint vaOpenParms, uint vaStrPath, uint vaStrWaveAudio, bool isWav, uint vaOpenErr)
        {
            if (isWav)
            {
                // Prefer explicit "waveaudio" + MCI_WAIT (0x2202) to bypass broken .wav registry/DirectShow mappings
                asm.B(0xbb); asm.U32(vaOpenParms);
                asm.B(0xa1); asm.U32(GHwnd);
                asm.B(0x89, 0x03);                                     // dwCallback
                asm.B(0xc7, 0x43, 0x04); asm.U32(0u);                  // wDeviceID
                asm.B(0xc7, 0x43, 0x08); asm.U32(vaStrWaveAudio);      // lpstrDeviceType = "waveaudio"
                asm.B(0xc7, 0x43, 0x0c); asm.U32(vaStrPath);           // lpstrElementName
                asm.B(0xc7, 0x43, 0x10); asm.U32(0u);                  // lpstrAlias
                asm.B(0x53);
                asm.B(0x68); asm.U32(0x2202u);                         // MCI_OPEN_TYPE | MCI_OPEN_ELEMENT | MCI_WAIT
                asm.B(0x68); asm.U32(0x0803u);                         // MCI_OPEN
                asm.B(0x6a, 0x00);
                asm.B(0xff, 0xd7);
                asm.B(0x85, 0xc0);
                asm.Je(pfx + "_done");
            }

            // Fallback (or non-.wav such as .mp3): MCI_OPEN_ELEMENT | MCI_WAIT (0x0202)
            asm.B(0xbb); asm.U32(vaOpenParms);
            asm.B(0xa1); asm.U32(GHwnd);
            asm.B(0x89, 0x03);
            asm.B(0xc7, 0x43, 0x04); asm.U32(0u);
            asm.B(0xc7, 0x43, 0x08); asm.U32(0u);
            asm.B(0xc7, 0x43, 0x0c); asm.U32(vaStrPath);
            asm.B(0xc7, 0x43, 0x10); asm.U32(0u);
            asm.B(0x53);
            asm.B(0x68); asm.U32(0x0202u);                             // MCI_OPEN_ELEMENT | MCI_WAIT
            asm.B(0x68); asm.U32(0x0803u);                             // MCI_OPEN
            asm.B(0x6a, 0x00);
            asm.B(0xff, 0xd7);

            asm.Label(pfx + "_done");
            asm.B(0xa3); asm.U32(vaOpenErr);                           // store final MCI_OPEN return code
        }

        private static uint EmitMinimapSatGreenCave(Asm32 asm, string label, bool loadMainGameEcx, uint resumeVa)
        {
            asm.Align(16);
            uint va = asm.Label(label);
            asm.B(0x83, 0xc4, 0x0c);                                 // drop (0, 0x20, 0) args pushed before Gfx_PackRGB16
            asm.B(0x0f, 0xb7, 0x06);                                 // movzx eax, word [esi]
            asm.B(0x25); asm.U32(0x07c0u);                           // isolate green 5-bit channel (gShift=6 in RGB565)
            asm.B(0x05); asm.U32(0x0100u);                           // + Gfx_PackRGB16(0, 0x20, 0)
            asm.B(0x3d); asm.U32(0x07c0u);
            asm.Jbe(label + "_ok");
            asm.B(0xb8); asm.U32(0x07c0u);
            asm.Label(label + "_ok");
            asm.B(0x66, 0x89, 0x06);                                 // mov [esi], ax
            if (loadMainGameEcx)
            {
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);               // mov ecx, [g_MainGame]
            }
            asm.JmpAbs(resumeVa);
            return va;
        }

        private static void EmitBuildPrevLine(Asm32 asm, byte pushY2, byte pushX2, byte pushY1, byte pushX1)
        {
            asm.B(0xff, 0x74, 0x24, 0x50);                           // push dword [esp+0x50] (color)
            asm.B(pushY2);
            asm.B(pushX2);
            asm.B(pushY1);
            asm.B(pushX1);
            asm.CallAbs(GfxFnDrawLine);                              // __cdecl (5 args)
            asm.B(0x83, 0xc4, 0x14);                                 // add esp, 0x14
        }

        private static uint EmitSelBarDivCave(Asm32 asm, string label, uint resumeVa)
        {
            asm.Align(16);
            uint va = asm.Label(label);
            asm.B(0x0f, 0xaf, 0xc3);                                 // imul eax, ebx
            asm.B(0x83, 0x7f, 0x54, 0x00);                           // cmp dword [edi+0x54], 0
            asm.Jg(label + "_div");
            asm.B(0x33, 0xc0);                                       // maxHP <= 0 -> 0
            asm.Jmp(label + "_done");
            asm.Label(label + "_div");
            asm.B(0x99);                                             // cdq
            asm.B(0xf7, 0x7f, 0x54);                                 // idiv dword [edi+0x54]
            asm.Label(label + "_done");
            asm.JmpAbs(resumeVa);
            return va;
        }
    }
}
