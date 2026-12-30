using System;
using System.Collections.Generic;

namespace Lord2Patch
{
    public static partial class PatchEngine
    {
        private const uint GCmdCardCount = 0x0045af18u;
        private const uint GPathRecDepth = 0x0045af24u;
        private const uint FnStationMarkDirtyRect = 0x004294e0u;
        private const uint FnStationGetById = 0x0041d780u;
        private const uint FnStationRefundBuildCost = 0x00424e10u;
        private const uint FnStationDeleteById = 0x0041b900u;
        private const uint FnStationDestroyAndUnlink = 0x004258d0u;
        private const uint FnStationSpawnConstructing = 0x0041b940u;
        private const uint FnStationAlertAllies = 0x004304f0u;
        private const uint FnStationSetAttackOrder = 0x0042f9a0u;
        private const uint FnThingMarkDirtyRect = 0x00434550u;
        private const uint FnRandModNoRepeat = 0x00438260u;
        private const uint FnFree = 0x00442230u;

        internal static readonly PatchSig[] SimCombatSignatures = new PatchSig[]
        {
            // B1-2: FixSpawnUaf (+ SIM-01 / SIM-02 UAF guards)
            new PatchSig("sim_spawn_null_chk", 0x0041b9adu, "e8 2e db 00 00"),
            new PatchSig("sim_tickall_uaf",    0x0041d687u, "84 db 75 14 66 83 be 3c 01 00 00 64"),
            new PatchSig("sim_ctor_fail_null", 0x00425325u, "83 c4 04 e9 8b 05 00 00"),
            new PatchSig("sim_tick_oob_ret",   0x00425c4cu, "e8 af 5c ff ff"),
            new PatchSig("sim_thing_uaf",      0x00433ce3u, "56 e8 47 e5 00 00 83 c4 04"),

            // B3: FixSimMinor (group centroid, dirty rect, collision, bounds, queues, blast symmetry, boarding, base transfer)
            new PatchSig("sim_coll_null_1",    0x0041ac7bu, "8b 40 04 8b 0d d0 ae 45 00"),
            new PatchSig("sim_coll_null_2",    0x0041ad00u, "8b 48 04 51 8b 0d d0 ae 45 00"),
            new PatchSig("sim_coll_ai_ally",   0x0041ae62u, "80 b8 e5 0b 00 00 02 75 1c"),
            new PatchSig("sim_center_group",   0x0041e13bu, "8b 74 24 18 8b 7c 24 18"),
            new PatchSig("sim_style_rect",     0x0041faf6u, "8b 4c 24 10 8d 54 0a ff"),

            // B2-12: FixMineAggro
            new PatchSig("sim_mine64_flag",    0x004216c0u, "c7 80 08 3a 00 00 00 0c 00 00"),
            new PatchSig("sim_mine_sight",     0x004254d5u, "8b 4c d1 04 f6 c1 10 74 54"),
            new PatchSig("sim_mine_chase",     0x0042f880u, "56 8b f1 80 7e 10 3f"),

            // B2-8: FixCmdcardDedup
            new PatchSig("sim_cmdcard_dedup",  0x00422520u, "51 8a 54 24 0c 53"),

            // B2-14: FixMissionLocks
            new PatchSig("sim_lock_m7_lucky",  0x0042426eu, "80 a0 f8 09 00 00 fb"),
            new PatchSig("sim_free_mineboat",  0x00426196u, "8a 81 88 21 00 00 84 c0 76 26"),
            new PatchSig("sim_free_satellite", 0x004261ecu, "8a 81 50 10 00 00 84 c0 0f 86 21 02 00 00"),

            // B2-13: FixObserverSalvage
            new PatchSig("sim_observer_lock",  0x00426894u, "33 c9 66 8b 4f 02 89 4e 70"),

            // B3: FixSimMinor (tick capture hijack, ID4 reset, grid bounds, area clamp, energy dirty rect, pathfinding, mobile base)
            new PatchSig("sim_tick_no_hijack", 0x00425e50u, "88 96 a8 01 00 00 e8 95 a6 00 00"),
            new PatchSig("sim_id4_reset_76",   0x00427244u, "66 3b 48 12 72 15"),
            new PatchSig("sim_plusin_bounds",  0x00427d88u, "8b 4c 24 14 85 c9 0f 8c 39 04 00 00"),
            new PatchSig("sim_remgrid_bounds", 0x00428662u, "8b 44 24 10 85 c0 89 54 24 2c 0f 8c ef 04 00 00"),
            new PatchSig("sim_remgrid_area",   0x00428832u, "79 0a"),
            new PatchSig("sim_energy_dirty",   0x00429741u, "8d 54 37 ff"),
            new PatchSig("sim_path_step_oob",  0x0042b618u, "8b 0f 0f af 06 8b 93 70 01 00 00"),
            new PatchSig("sim_path_reclock",   0x0042ba3du, "32 c0 5d 5b 83 c4 18 c3"),
            new PatchSig("sim_path_zero_len",  0x0042bdadu, "81 e6 ff ff 00 00"),
            new PatchSig("sim_mb_skip_dying",  0x0042c496u, "0f 85 f7 00 00 00"),
            new PatchSig("sim_mb_prop_zero",   0x0042c579u, "c7 44 24 14 00 00 00 00"),

            // A1: FixFpsPhysics (airborne unit movement, SIM-07 -22.5 deg removal & altitude transitions)
            new PatchSig("sim_air_step",       0x0042ccafu, "33 c0 66 8b 46 64"),
            new PatchSig("sim_air_alt",        0x0042ce07u, "8b 7e 28 8b 46 1c"),
            new PatchSig("sim_air_lt40_ang",   0x0042d016u, "dc 25 b8 e0 44 00"),
            new PatchSig("sim_air_xy",         0x0042d0bau, "db 46 14 db 46 40"),

            // B3: FixSimMinor (dogfight grounded fire check & carrier boarding owner check)
            new PatchSig("sim_dogfight_alt",   0x0042d963u, "83 7c 24 14 09 73 43"),
            new PatchSig("sim_tryboard_own1",  0x0042da48u, "8b 52 04 84 5c ca 08 74 0d"),
            new PatchSig("sim_tryboard_own2",  0x0042dabdu, "8b 52 04 84 5c ca 08 75 21"),

            // B1-5: FixJumpCabin
            new PatchSig("sim_jump_div0",      0x0042db20u, "8b 46 5c 8a 8e ab 01 00 00 99 f7 f9"),
            new PatchSig("sim_jump_nodrain",   0x0042dbc8u, "2b c7 89 46 58"),
            new PatchSig("sim_jump_deduct",    0x0042dc19u, "8b f8 85 ff 75 48"),

            // B3: FixSimMinor (factory NULL spawn refund & symmetric blast radii)
            new PatchSig("sim_factory_spawn",  0x0042e3a1u, "e8 9a d5 fe ff"),
            new PatchSig("sim_forlorn_sym_x",  0x0042e907u, "0f 8c 03 ff ff ff"),
            new PatchSig("sim_forlorn_sym_y",  0x0042e918u, "0f 8c e1 fe ff ff"),
            new PatchSig("sim_btype_sym_x",    0x0042ed77u, "0f 8c 02 ff ff ff"),
            new PatchSig("sim_btype_sym_y",    0x0042ed88u, "0f 8c e0 fe ff ff"),

            // B3 & B2-5: MineBoat clamp, harvest tail & depleted asteroid return
            new PatchSig("sim_mineboat_clamp", 0x0042f100u, "66 3b c5 76 03 89 6e 28"),
            new PatchSig("sim_mining_harvest", 0x0042f202u, "8b 41 58 3b c2 7e 24"),
            new PatchSig("sim_mining_strand",  0x0042f333u, "85 db 74 62 8b 7b 04"),
            new PatchSig("sim_carrier_clamp",  0x0042f7d0u, "66 3b c5 76 03 89 6e 28"),

            // B3: FixSimMinor (attack stale coords, queue refund, torpedo SM pre-check)
            new PatchSig("sim_atk_stale_xy",   0x0042fb16u, "8b 4e 68 8b 56 6c 89 4e 20 89 56 24"),
            new PatchSig("sim_atk_ground",     0x0042d165u, "8b 4e 70 51 8b 0d d0 ae 45 00"),
            new PatchSig("sim_flushq_refund",  0x0042fcc3u, "84 c0 0f 84 9c 01 00 00"),
            new PatchSig("sim_torp_check_sm",  0x00430006u, "8b 44 d1 08 f6 c4 20 74 09"),

            // B2-3: FixAiFleeAlert (+ SIM-08 flee fallback to nearest friendly building)
            new PatchSig("sim_alert_allies",   0x004305a6u, "55 57 e8 a3 94 fe ff"),
            new PatchSig("sim_flee_base",      0x004306bfu, "52 57 e8 8a 93 fe ff"),
            new PatchSig("sim_flee_fallback",  0x0043074fu, "85 ed 74 3e 8b 4d 04"),

            // B3: FixSimMinor (base transfer turrets, deck worker spawn, boarding loss stat, unload null, FPU & blast flame)
            new PatchSig("sim_xfer_turrets",   0x0043091eu, "f6 44 0a 04 01 74 5e"),
            new PatchSig("sim_deckbot_spawn",  0x00430b86u, "66 8b 54 c1 0c 52"),
            new PatchSig("sim_board_no_loss",  0x0043142eu, "e8 9d 44 ff ff"),
            new PatchSig("sim_unload_null",    0x00431556u, "8b 50 04 33 c9 66 8b 4e 02"),
            new PatchSig("sim_dmg_fld1",       0x004347d0u, "dd 44 24 10"),
            new PatchSig("sim_blast_flame",    0x00435059u, "6a 02 e8 00 32 00 00"),

            // B2-7: FixWeaponScatter (5 projectile Y-scatter sites)
            new PatchSig("sim_scatter_1",      0x00434d0du, "66 8b 4c 38 1c 51"),
            new PatchSig("sim_scatter_2",      0x00435b6cu, "66 8b 4c 38 1c 51"),
            new PatchSig("sim_scatter_3",      0x004360acu, "66 8b 4c 38 1c 51"),
            new PatchSig("sim_scatter_4",      0x004365ccu, "66 8b 4c 38 1c 51"),
            new PatchSig("sim_scatter_5",      0x0043708cu, "66 8b 4c 38 1c 51"),

            // B2-6: FixChainExplosion
            new PatchSig("sim_chain_expl",     0x004353aeu, "b9 28 00 00 00 83 c4 04"),

            // A1: FixFpsPhysics (CarpetBomb cell gate, CapturePod turn/move, Torpedo move/range)
            new PatchSig("sim_carpet_init",    0x0043750cu, "89 44 24 1c 89 46 34"),
            new PatchSig("sim_carpet_step",    0x004375b5u, "a1 c8 ae 45 00"),
            new PatchSig("sim_carpet_cell",    0x00437662u, "6a 58 e8 d7 ab 00 00"),
            new PatchSig("sim_cappod_phys",    0x004377acu, "3b c1 7d 2b 8b d1"),
            new PatchSig("sim_torpedo_phys",   0x00437a66u, "a1 c8 ae 45 00"),
        };

        private static uint EmitGroundAttack(Asm32 asm)
        {
            // Station_UpdateCombat normally evaluates a null station and clears
            // both coordinates before its existing ground-fire code can run.
            asm.Align(16);
            uint entry = asm.Label("sim_atk_ground");
            asm.B(0x8b, 0x4e, 0x70, 0x85, 0xc9);
            asm.Jne("atk_target_id");
            asm.B(0x83, 0x7e, 0x68, 0x00);
            asm.Jl("atk_target_id");
            asm.B(0x83, 0x7e, 0x6c, 0x00);
            asm.Jl("atk_target_id");
            asm.B(0xa1); asm.U32(GMainGame);
            asm.B(0x8a, 0x40, 0x29, 0x38, 0x46, 0x12);
            asm.Jne("atk_target_id");                       // leave AI orders unchanged
            asm.Call("ground_weapon");
            asm.B(0x85, 0xc0);
            asm.JccAbs(0x84, 0x0042d185u);                 // invalid order: clear
            asm.B(0x89, 0x86); asm.U32(0x144u);
            asm.JmpAbs(0x0042d195u);                       // original range, aim and fire
            asm.Label("atk_target_id");
            asm.B(0x51, 0x8b, 0x0d); asm.U32(GStationMgr);
            asm.JmpAbs(0x0042d16fu);

            // ESI = shooter, EAX = usable surface weapon or zero. Preserve
            // nonvolatile registers for both the order loop and combat tick.
            asm.Align(16);
            asm.Label("ground_weapon");
            asm.B(0x53, 0x57, 0x0f, 0xb6, 0x46, 0x10);
            asm.B(0x69, 0xf8); asm.U32(0xe8u);
            asm.B(0xa1); asm.U32(GStationMgr);
            asm.B(0x03, 0x78, 0x04);                       // edi = station definition
            asm.B(0xf6, 0x47, 0x04, 0x10);
            asm.Je("ground_none");
            asm.B(0x8b, 0x46, 0x58, 0x85, 0xc0);
            asm.Jle("ground_none");
            asm.B(0xf6, 0x47, 0x09, 0x20);                 // full-charge weapon
            asm.Je("ground_slots");
            asm.B(0x3b, 0x46, 0x5c);
            asm.Jl("ground_none");
            asm.Label("ground_slots");
            asm.B(0x33, 0xdb);
            asm.Label("ground_slot");
            asm.B(0x8b, 0x44, 0x9f, 0x40, 0x85, 0xc0);
            asm.Jle("ground_next");
            asm.B(0x56, 0x50);
            asm.CallAbs(0x00419bc0u);                       // Weapon_GetProjectileIdPlus1
            asm.B(0x66, 0x85, 0xc0);
            asm.Je("ground_next");
            asm.B(0x48, 0x50, 0x6a, 0x00, 0x50);
            asm.CallAbs(0x00419960u);                       // Weapon_GetTargetModeScore: ground
            asm.B(0x5a, 0x85, 0xc0);
            asm.Jne("ground_ok");
            asm.B(0x6a, 0x02, 0x52);
            asm.CallAbs(0x00419960u);                       // or structures, never air-only
            asm.B(0x85, 0xc0);
            asm.Jne("ground_ok");
            asm.Label("ground_next");
            asm.B(0x43, 0x83, 0xfb, 0x02);
            asm.Jb("ground_slot");
            asm.Label("ground_none");
            asm.B(0x33, 0xc0, 0x5f, 0x5b, 0xc3);
            asm.Label("ground_ok");
            asm.B(0x8b, 0x44, 0x9f, 0x40, 0x5f, 0x5b, 0xc3);
            return entry;
        }

        // The opposite turn also jumps directly to the old write at +5.
        // Reuse the same comparison and 16-bit write for both headings.
        private static byte[] MakeTurnClamp(PatchSig sig, uint target)
        {
            if (sig.Expected.Length != 8) throw new ArgumentException(sig.Name);
            byte[] result = MakeJmpPatch(sig.Va, target, sig.Expected.Length);
            result[5] = 0xeb;
            result[6] = 0xf9; // short jump from +7 back to +0
            return result;
        }

        internal static void ApplyFixes_SimCombat(
            Asm32 asm, PatchConfig cfg,
            List<string> applied, List<Action> patchJobs, Action<string> log)
        {
            // 1. FixFpsPhysics: 60Hz+ & low-GameSpeed sub-pixel physics + CarpetBomb per-tile damage gate
            //    All sub-pixel accumulators live in dedicated code-cave BSS arrays (zero Station/Thing struct byte borrowing).
            if (cfg.FixFpsPhysics)
            {
                asm.Align(8);
                uint vaConst0_02 = asm.AddDataBytes(BitConverter.GetBytes(0.02));
                uint vaConst256 = asm.AddDataBytes(BitConverter.GetBytes(256.0));
                uint vaConst0_32 = asm.AddDataBytes(BitConverter.GetBytes(0.32));
                uint vaConst0_512 = asm.AddDataBytes(BitConverter.GetBytes(0.512));

                // Station sub-pixel BSS: 4001 * 4 B indexed by stationId (1..4000): +0=fracAlt, +1=fracX, +2=fracY
                asm.Align(16);
                uint vaStationSub = asm.AddDataBytes(new byte[4001 * 4]);

                // Thing sub-pixel BSS: 2048 * 8 B indexed by (thingId & 2047):
                // +0..1=tagId(u16), +2=b0(fracStep/fracTurn), +3=b1(cellValid/fracX), +4=b2(fracY)/cellX(u16 for CarpetBomb), +5=fracRange, +6..7=cellY(u16 for CarpetBomb)
                asm.Align(16);
                uint vaThingSub = asm.AddDataBytes(new byte[2048 * 8]);

                // Helper: lookup &vaThingSub[(thing->id & 2047) * 8] in ecx, resetting if firstTick!=0 or tagId!=thing->id.
                // Preserves eax, edx, ebx, esi, edi, ebp.
                asm.Align(16);
                uint vaGetThingSubReset0 = asm.Label("sim_get_tsub_rst0");
                asm.B(0x50);                                     // push eax
                asm.B(0x0f, 0xb7, 0x46, 0x04);                   // movzx eax, word [esi+4] (thingId)
                asm.B(0x8b, 0xc8);                               // mov ecx, eax
                asm.B(0x81, 0xe1); asm.U32(0x7ffu);              // and ecx, 0x7ff
                asm.B(0x8d, 0x0c, 0xcd); asm.U32(vaThingSub);    // lea ecx, [vaThingSub + ecx*8]
                asm.B(0x80, 0x7e, 0x02, 0x00);                   // cmp byte [esi+2], 0 (firstTick)
                asm.Jne("sim_tsr_init");
                asm.B(0x66, 0x39, 0x01);                         // cmp [ecx], ax (tagId == thingId?)
                asm.Je("sim_tsr_done");
                asm.Label("sim_tsr_init");
                asm.B(0x66, 0x89, 0x01);                         // mov [ecx], ax
                asm.B(0x66, 0xc7, 0x41, 0x02, 0x00, 0x00);       // mov word [ecx+2], 0
                asm.B(0xc7, 0x41, 0x04, 0x00, 0x00, 0x00, 0x00); // mov dword [ecx+4], 0
                asm.Label("sim_tsr_done");
                asm.B(0x58);                                     // pop eax
                asm.B(0xc3);                                     // ret

                // Helper for CarpetBomb step/cell (after sim_carpet_init already ran on Tick 0): only resets on tag mismatch.
                // Preserves eax, edx, ebx, esi, edi, ebp.
                asm.Align(16);
                uint vaGetThingSubCarpet = asm.Label("sim_get_tsub_carpet");
                asm.B(0x50);                                     // push eax
                asm.B(0x0f, 0xb7, 0x46, 0x04);                   // movzx eax, word [esi+4]
                asm.B(0x8b, 0xc8);                               // mov ecx, eax
                asm.B(0x81, 0xe1); asm.U32(0x7ffu);              // and ecx, 0x7ff
                asm.B(0x8d, 0x0c, 0xcd); asm.U32(vaThingSub);    // lea ecx, [vaThingSub + ecx*8]
                asm.B(0x66, 0x39, 0x01);                         // cmp [ecx], ax
                asm.Je("sim_tsc_done");
                asm.B(0x66, 0x89, 0x01);                         // mov [ecx], ax
                asm.B(0x66, 0xc7, 0x41, 0x02, 0x80, 0x00);       // b0 = 0x80, b1 = 0
                asm.B(0xc7, 0x41, 0x04, 0x00, 0x00, 0x00, 0x00);
                asm.Label("sim_tsc_done");
                asm.B(0x58);                                     // pop eax
                asm.B(0xc3);                                     // ret

                // 1a. Station_MoveAirborneOrTransition float step (0x0042ccaf -> 0x0042cce1)
                asm.Align(16);
                uint vaAirStep = asm.Label("sim_air_step");
                asm.B(0x83, 0x7e, 0x1c, 0x00);                   // cmp dword [esi+0x1c], 0 (grounded?)
                asm.Jne("sim_air_step_go");
                asm.B(0x0f, 0xb7, 0x4e, 0x02);                   // movzx ecx, word [esi+2] (stationId)
                asm.B(0x81, 0xf9); asm.U32(4000u);               // cmp ecx, 4000
                asm.Ja("sim_air_step_go");
                asm.B(0x66, 0xc7, 0x04, 0x8d); asm.U32(vaStationSub + 1u); asm.B(0x00, 0x00); // mov word [vaStationSub+1+ecx*4], 0
                asm.Label("sim_air_step_go");
                asm.B(0x0f, 0xb7, 0x46, 0x64);                   // movzx eax, word [esi+0x64] (speed)
                asm.B(0x0f, 0xb7, 0x4a, 0x0c);                   // movzx ecx, word [edx+0x0c] (dtMs)
                asm.B(0x0f, 0xaf, 0xc1);                         // imul eax, ecx
                asm.B(0x50);                                     // push eax (stack slot for Math_DistFloat arg 4)
                asm.B(0xdb, 0x04, 0x24);                         // fild dword [esp]
                asm.B(0xdc, 0x0d); asm.U32(vaConst0_02);         // fmul qword [0.02]
                asm.B(0xdd, 0x5c, 0x24, 0x20);                   // fstp qword [esp+0x20] (double step, FPU empty)
                asm.JmpAbs(0x0042cce1u);

                // 1b. Station_MoveAirborneOrTransition sub-pixel altitude transition (0x0042ce07 -> 0x0042ceb0/ceb2)
                asm.Align(16);
                uint vaAirAlt = asm.Label("sim_air_alt");
                asm.B(0x8b, 0x7e, 0x28);                         // mov edi, [esi+0x28] (targetAlt, preserved on exit!)
                asm.B(0x8b, 0x46, 0x1c);                         // mov eax, [esi+0x1c] (oldAlt)
                asm.B(0x3b, 0xf8);                               // cmp edi, eax
                asm.Jne("sim_air_alt_chg");
                asm.B(0x0f, 0xb7, 0x4e, 0x02);                   // movzx ecx, word [esi+2]
                asm.B(0x81, 0xf9); asm.U32(4000u);
                asm.Ja("sim_air_alt_no");
                asm.B(0xc6, 0x04, 0x8d); asm.U32(vaStationSub); asm.B(0x00); // mov byte [vaStationSub+ecx*4], 0
                asm.Label("sim_air_alt_no");
                asm.JmpAbs(0x0042ceb2u);                         // no altitude transition

                asm.Label("sim_air_alt_chg");
                asm.B(0xdd, 0x44, 0x24, 0x1c);                   // fld qword [esp+0x1c] (step)
                asm.B(0xdc, 0x0d); asm.U32(vaConst256);          // fmul qword [256.0]
                asm.B(0x0f, 0xb6, 0x56, 0x10);                   // movzx edx, byte [esi+0x10] (styleId)
                asm.B(0x69, 0xd2, 0xe8, 0x00, 0x00, 0x00);       // imul edx, edx, 0xe8
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);         // mov ecx, [g_StationMgr]
                asm.B(0x8b, 0x49, 0x04);                         // mov ecx, [ecx+4] (Stationbk*)
                asm.B(0xf6, 0x44, 0x11, 0x08, 0x08);             // test byte [ecx+edx+8], 8 (FAST_ALT)
                asm.Jne("sim_air_alt_fast");
                asm.B(0xdc, 0x0d); asm.U32(0x0044e0a8u);         // fmul qword [0.25]
                asm.Label("sim_air_alt_fast");
                asm.B(0x3b, 0xf8);                               // cmp edi, eax
                asm.Jg("sim_air_alt_pos");
                asm.B(0xd9, 0xe0);                               // fchs (descending)
                asm.Label("sim_air_alt_pos");
                asm.B(0x50);                                     // push eax (scratch slot)
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp] (FPU empty)
                asm.B(0x5a);                                     // pop edx (dAlt256)
                asm.B(0x53);                                     // push ebx (preserve movedAlt == 0)
                asm.B(0x0f, 0xb7, 0x5e, 0x02);                   // movzx ebx, word [esi+2] (stationId)
                asm.B(0x81, 0xfb); asm.U32(4000u);
                asm.Jbe("sim_air_alt_idok");
                asm.B(0x33, 0xdb);                               // xor ebx, ebx
                asm.Label("sim_air_alt_idok");
                asm.B(0x0f, 0xb6, 0x0c, 0x9d); asm.U32(vaStationSub); // movzx ecx, byte [vaStationSub + ebx*4]
                asm.B(0x03, 0xca);                               // add ecx, edx
                asm.B(0x88, 0x0c, 0x9d); asm.U32(vaStationSub);  // mov [vaStationSub + ebx*4], cl
                asm.B(0x5b);                                     // pop ebx
                asm.B(0xc1, 0xf9, 0x08);                         // sar ecx, 8
                asm.B(0x8d, 0x14, 0x08);                         // lea edx, [eax+ecx] (newAlt)
                asm.B(0x3b, 0xf8);                               // cmp edi, eax (was rising?)
                asm.Jl("sim_air_alt_desc");
                asm.B(0x3b, 0xd7); asm.Jle("sim_air_alt_store");
                asm.B(0x8b, 0xd7);
                asm.Jmp("sim_air_alt_store");
                asm.Label("sim_air_alt_desc");
                asm.B(0x3b, 0xd7); asm.Jge("sim_air_alt_nonneg");
                asm.B(0x8b, 0xd7);
                asm.Label("sim_air_alt_nonneg");
                asm.B(0x85, 0xd2); asm.Jge("sim_air_alt_store");
                asm.B(0x33, 0xd2);
                asm.Label("sim_air_alt_store");
                asm.B(0x89, 0x56, 0x1c);                         // mov [esi+0x1c], edx
                asm.JmpAbs(0x0042ceb0u);                         // mov bl, 1

                // 1c. Station_MoveAirborneOrTransition sub-pixel XY cruise (0x0042d0ba -> 0x0042d0f7; SIM-07 removes wrong -22.5 deg)
                asm.Align(16);
                uint vaAirXy = asm.Label("sim_air_xy");
                asm.B(0xdb, 0x46, 0x40);                         // fild dword [esi+0x40] (angle)
                asm.B(0xdc, 0x0d); asm.U32(0x0044e098u);         // fmul qword [pi/180]
                asm.B(0xd9, 0xfb);                               // fsincos (ST0=cos, ST1=sin)
                asm.B(0xdd, 0x44, 0x24, 0x1c);                   // fld qword [esp+0x1c] (step)
                asm.B(0xdc, 0x0d); asm.U32(vaConst256);          // fmul qword [256.0] (ST0=step256, ST1=cos, ST2=sin)
                asm.B(0xd9, 0xc9);                               // fxch st(1)
                asm.B(0xd8, 0xc9);                               // fmul st(0), st(1) (dx256)
                asm.B(0x50);                                     // push eax
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp]
                asm.B(0x58);                                     // pop eax (dx256)
                asm.B(0xde, 0xc9);                               // fmulp st(1), st(0) (step256*sin)
                asm.B(0xd9, 0xe0);                               // fchs (-step256*sin)
                asm.B(0x52);                                     // push edx
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp] (FPU empty)
                asm.B(0x5a);                                     // pop edx (dy256)
                asm.B(0x53);                                     // push ebx
                asm.B(0x0f, 0xb7, 0x5e, 0x02);                   // movzx ebx, word [esi+2] (stationId)
                asm.B(0x81, 0xfb); asm.U32(4000u);
                asm.Jbe("sim_air_xy_idok");
                asm.B(0x33, 0xdb);                               // xor ebx, ebx
                asm.Label("sim_air_xy_idok");
                asm.B(0x0f, 0xb6, 0x0c, 0x9d); asm.U32(vaStationSub + 1u); // movzx ecx, byte [vaStationSub + 1 + ebx*4]
                asm.B(0x03, 0xc1);                               // add eax, ecx
                asm.B(0x88, 0x04, 0x9d); asm.U32(vaStationSub + 1u);       // mov [vaStationSub + 1 + ebx*4], al
                asm.B(0xc1, 0xf8, 0x08);                         // sar eax, 8
                asm.B(0x01, 0x46, 0x14);                         // add [esi+0x14], eax
                asm.B(0x0f, 0xb6, 0x0c, 0x9d); asm.U32(vaStationSub + 2u); // movzx ecx, byte [vaStationSub + 2 + ebx*4]
                asm.B(0x03, 0xd1);                               // add edx, ecx
                asm.B(0x88, 0x14, 0x9d); asm.U32(vaStationSub + 2u);       // mov [vaStationSub + 2 + ebx*4], dl
                asm.B(0xc1, 0xfa, 0x08);                         // sar edx, 8
                asm.B(0x01, 0x56, 0x18);                         // add [esi+0x18], edx
                asm.B(0x5b);                                     // pop ebx
                asm.JmpAbs(0x0042d0f7u);

                // 1d. Thing_TickCarpetBomb first-tick init & step & per-40px-cell explosion gate
                asm.Align(16);
                uint vaCarpetInit = asm.Label("sim_carpet_init");
                asm.B(0x89, 0x44, 0x24, 0x1c);                   // mov [esp+0x1c], eax
                asm.B(0x89, 0x46, 0x34);                         // mov [esi+0x34], eax
                asm.B(0x0f, 0xb7, 0x4e, 0x04);                   // movzx ecx, word [esi+4] (thingId)
                asm.B(0x8b, 0xd1);                               // mov edx, ecx
                asm.B(0x81, 0xe1); asm.U32(0x7ffu);              // and ecx, 0x7ff
                asm.B(0x8d, 0x0c, 0xcd); asm.U32(vaThingSub);    // lea ecx, [vaThingSub + ecx*8]
                asm.B(0x66, 0x89, 0x11);                         // mov [ecx], dx (tagId)
                asm.B(0x66, 0xc7, 0x41, 0x02, 0x80, 0x00);       // b0 = 0x80 (sub-pixel 0.5), b1 = 0 (reset cell flag)
                asm.B(0xc7, 0x41, 0x04, 0x00, 0x00, 0x00, 0x00); // clear b2/pad/w6
                asm.JmpAbs(0x00437513u);

                asm.Align(16);
                uint vaCarpetStep = asm.Label("sim_carpet_step");
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x0f, 0xb7, 0x4e, 0x4a);                   // movzx ecx, word [esi+0x4a] (speed)
                asm.B(0x0f, 0xb7, 0x50, 0x0c);                   // movzx edx, word [eax+0x0c] (dtMs)
                asm.B(0x0f, 0xaf, 0xca);                         // imul ecx, edx
                asm.B(0xc1, 0xe1, 0x08);                         // shl ecx, 8
                asm.B(0x8b, 0xc1, 0x33, 0xd2);                   // mov eax, ecx; xor edx, edx
                asm.B(0xb9); asm.U32(200u);                      // mov ecx, 200 (P-THG-02: original imul 0x51eb851f; sar 6 == /200)
                asm.B(0xf7, 0xf1);                               // div ecx
                asm.CallAbs(vaGetThingSubCarpet);                // ecx = &vaThingSub[slot] (preserves eax)
                asm.B(0x0f, 0xb6, 0x51, 0x02);                   // movzx edx, byte [ecx+2] (b0 = fracStep)
                asm.B(0x03, 0xc2);                               // add eax, edx
                asm.B(0x88, 0x41, 0x02);                         // mov [ecx+2], al
                asm.B(0xc1, 0xe8, 0x08);                         // shr eax, 8
                asm.B(0x8b, 0xf8);                               // mov edi, eax
                asm.B(0xdb, 0x46, 0x40);                         // fild dword [esi+0x40]
                asm.B(0x51);                                     // push ecx (slot for fstp [esp])
                asm.JmpAbs(0x004375e0u);

                asm.Align(16);
                uint vaCarpetCell = asm.Label("sim_carpet_cell");
                asm.B(0x8b, 0x46, 0x0c, 0x99);                   // mov eax, [esi+0x0c]; cdq
                asm.B(0xb9); asm.U32(40u);                       // mov ecx, 40
                asm.B(0xf7, 0xf9);                               // idiv ecx -> eax = cellX
                asm.B(0x8b, 0xe8);                               // mov ebp, eax (16-bit cellX)
                asm.B(0x8b, 0x46, 0x10, 0x99);                   // mov eax, [esi+0x10]; cdq
                asm.B(0xf7, 0xf9);                               // idiv ecx -> eax = cellY (16-bit)
                asm.CallAbs(vaGetThingSubCarpet);                // ecx = &vaThingSub[slot] (preserves eax, ebp)
                asm.B(0x80, 0x79, 0x03, 0xa5);                   // cmp byte [ecx+3], 0xa5 (b1 = cellValid)
                asm.Jne("sim_carpet_new");
                asm.B(0x66, 0x39, 0x69, 0x04);                   // cmp [ecx+4], bp (lastCellX)
                asm.Jne("sim_carpet_new");
                asm.B(0x66, 0x39, 0x41, 0x06);                   // cmp [ecx+6], ax (lastCellY)
                asm.JccAbs(0x84, 0x004376a1u);                   // je 0x004376a1 (skip duplicate explosion in same cell)
                asm.Label("sim_carpet_new");
                asm.B(0xc6, 0x41, 0x03, 0xa5);                   // mov byte [ecx+3], 0xa5
                asm.B(0x66, 0x89, 0x69, 0x04);                   // mov [ecx+4], bp
                asm.B(0x66, 0x89, 0x41, 0x06);                   // mov [ecx+6], ax
                asm.B(0x6a, 0x58);                               // push 0x58
                asm.CallAbs(FnNew);
                asm.JmpAbs(0x00437669u);

                // 1e. Thing_TickCapturePod sub-degree homing turn + sub-pixel XY move (0x004377ac -> 0x00437881)
                asm.Align(16);
                uint vaCapPod = asm.Label("sim_cappod_phys");
                asm.B(0x8b, 0xe8);                               // mov ebp, eax (targetAngle)
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x0f, 0xb7, 0x56, 0x4a);                   // movzx edx, word [esi+0x4a] (speed)
                asm.B(0x0f, 0xb7, 0x40, 0x0c);                   // movzx eax, word [eax+0x0c] (dtMs)
                asm.B(0x0f, 0xaf, 0xd0);                         // imul edx, eax (prod)
                asm.B(0x85, 0xd2);                               // test edx, edx
                asm.Jne("sim_cap_active");
                asm.B(0x33, 0xff);                               // xor edi, edi
                asm.B(0x8b, 0x4e, 0x14);                         // mov ecx, [esi+0x14]
                asm.B(0x33, 0xc0);                               // xor eax, eax
                asm.B(0x8b, 0xeb);                               // mov ebp, ebx
                asm.JmpAbs(0x00437881u);

                asm.Label("sim_cap_active");
                asm.B(0x51);                                     // push ecx (save curAngle across helper)
                asm.B(0x52);                                     // push edx (save prod)
                asm.B(0x8b, 0xc2, 0xc1, 0xe0, 0x08);             // mov eax, edx; shl eax, 8
                asm.B(0x33, 0xd2);                               // xor edx, edx
                asm.B(0xbf); asm.U32(2500u);                     // mov edi, 2500
                asm.B(0xf7, 0xf7);                               // div edi -> dTurn256
                asm.B(0x85, 0xc0); asm.Jne("sim_cap_dt_ok");
                asm.B(0xb8); asm.U32(1u);
                asm.Label("sim_cap_dt_ok");
                asm.CallAbs(vaGetThingSubReset0);                // ecx = &vaThingSub[slot] (preserves eax)
                asm.B(0x0f, 0xb6, 0x51, 0x02);                   // movzx edx, byte [ecx+2] (b0 = fracTurn)
                asm.B(0x03, 0xc2);                               // add eax, edx
                asm.B(0x88, 0x41, 0x02);                         // mov [ecx+2], al
                asm.B(0xc1, 0xe8, 0x08);                         // shr eax, 8 (turnStep)
                asm.B(0x8b, 0xf8);                               // mov edi, eax
                asm.B(0x5a);                                     // pop edx (prod)
                asm.B(0x59);                                     // pop ecx (curAngle)
                asm.B(0x52);                                     // push edx (keep prod on stack)
                asm.B(0x8b, 0xc5, 0x2b, 0xc1);                   // mov eax, ebp; sub eax, ecx
                asm.B(0x05); asm.U32(540u);                      // add eax, 540
                asm.B(0x99);                                     // cdq
                asm.B(0xbd); asm.U32(360u);                      // mov ebp, 360
                asm.B(0xf7, 0xfd);                               // idiv ebp
                asm.B(0x81, 0xea); asm.U32(180u);                // sub edx, 180 (diff in [-180, 179])
                asm.Je("sim_cap_turn_done");
                asm.Jl("sim_cap_turn_neg");
                asm.B(0x3b, 0xfa); asm.Jle("sim_cap_add_pos");
                asm.B(0x8b, 0xfa);
                asm.Label("sim_cap_add_pos");
                asm.B(0x03, 0xcf);
                asm.Jmp("sim_cap_turn_done");
                asm.Label("sim_cap_turn_neg");
                asm.B(0xf7, 0xda);                               // neg edx
                asm.B(0x3b, 0xfa); asm.Jle("sim_cap_sub_neg");
                asm.B(0x8b, 0xfa);
                asm.Label("sim_cap_sub_neg");
                asm.B(0x2b, 0xcf);
                asm.Label("sim_cap_turn_done");
                asm.B(0x8d, 0x81, 0x68, 0x01, 0x00, 0x00);       // lea eax, [ecx+360]
                asm.B(0x99);                                     // cdq
                asm.B(0xbd); asm.U32(360u);
                asm.B(0xf7, 0xfd);                               // idiv ebp
                asm.B(0x89, 0x56, 0x34);                         // mov [esi+0x34], edx

                // Clamp prod <= dist * 500
                asm.B(0x0f, 0xb7, 0xc3);                         // movzx eax, bx (dist)
                asm.B(0x69, 0xc0, 0xf4, 0x01, 0x00, 0x00);       // imul eax, eax, 500
                asm.B(0x39, 0x04, 0x24);                         // cmp [esp], eax
                asm.Jle("sim_cap_prod_ok");
                asm.B(0x89, 0x04, 0x24);                         // mov [esp], eax
                asm.Label("sim_cap_prod_ok");

                asm.B(0xdb, 0x46, 0x34);                         // fild dword [esi+0x34]
                asm.B(0xd8, 0x0d); asm.U32(0x0044e044u);         // fmul dword [pi/180f]
                asm.B(0xd9, 0xfb);                               // fsincos (ST0=cos, ST1=sin)
                asm.B(0xdb, 0x04, 0x24);                         // fild dword [esp] (prod)
                asm.B(0xdc, 0x0d); asm.U32(vaConst0_512);        // fmul qword [256.0/500.0]
                asm.B(0x50);                                     // push eax (scratch slot; [esp+4]=prod)
                asm.B(0xd9, 0xc9);                               // fxch st(1)
                asm.B(0xd8, 0xc9);                               // fmul st(0), st(1)
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp]
                asm.B(0x58);                                     // pop eax (dx256)
                asm.B(0xde, 0xc9);                               // fmulp st(1), st(0)
                asm.B(0xd9, 0xe0);                               // fchs
                asm.B(0x52);                                     // push edx
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp] (FPU empty)
                asm.B(0x5a);                                     // pop edx (dy256)

                // Lookup entry pointer (already initialized above in this same tick via vaGetThingSubReset0!)
                asm.CallAbs(vaGetThingSubCarpet);                // ecx = &vaThingSub[slot] (preserves eax, edx)
                asm.B(0x0f, 0xb6, 0x79, 0x03);                   // movzx edi, byte [ecx+3] (b1 = fracX)
                asm.B(0x03, 0xc7);                               // add eax, edi
                asm.B(0x88, 0x41, 0x03);                         // mov [ecx+3], al
                asm.B(0xc1, 0xf8, 0x08);                         // sar eax, 8
                asm.B(0x01, 0x46, 0x0c);                         // add [esi+0x0c], eax
                asm.B(0x0f, 0xb6, 0x79, 0x04);                   // movzx edi, byte [ecx+4] (b2 = fracY)
                asm.B(0x03, 0xd7);                               // add edx, edi
                asm.B(0x88, 0x51, 0x04);                         // mov [ecx+4], dl
                asm.B(0xc1, 0xfa, 0x08);                         // sar edx, 8
                asm.B(0x01, 0x56, 0x10);                         // add [esi+0x10], edx

                asm.B(0x58);                                     // pop eax (clamped prod)
                asm.B(0xb9); asm.U32(256u);                      // mov ecx, 256
                asm.B(0xf7, 0xe1);                               // mul ecx (edx:eax = prod * 256)
                asm.B(0x05); asm.U32(250u);                      // add eax, 250
                asm.B(0x83, 0xd2, 0x00);                         // adc edx, 0
                asm.B(0xb9); asm.U32(500u);                      // mov ecx, 500
                asm.B(0xf7, 0xf1);                               // div ecx -> step256 (exact 1/256 px matching XY move)
                asm.CallAbs(vaGetThingSubCarpet);                // ecx = &vaThingSub[slot] (preserves eax, ebx)
                asm.B(0x0f, 0xb6, 0x79, 0x05);                   // movzx edi, byte [ecx+5] (fracRange)
                asm.B(0x03, 0xc7);                               // add eax, edi
                asm.B(0x88, 0x41, 0x05);                         // mov [ecx+5], al
                asm.B(0xc1, 0xe8, 0x08);                         // shr eax, 8 (no forced min-1 range drain!)
                asm.B(0x0f, 0xb7, 0xcb);                         // movzx ecx, bx (dist)
                asm.B(0x3b, 0xc1); asm.Jle("sim_cap_rng_max");
                asm.B(0x8b, 0xc1);
                asm.Label("sim_cap_rng_max");
                asm.B(0x8b, 0xf8);                               // mov edi, eax
                asm.B(0x8b, 0x4e, 0x14);                         // mov ecx, [esi+0x14]
                asm.B(0x8b, 0xc1);                               // mov eax, ecx
                asm.B(0x0f, 0xaf, 0xc7);                         // imul eax, edi
                asm.B(0x8b, 0xeb);                               // mov ebp, ebx
                asm.JmpAbs(0x00437881u);

                // 1f. Thing_TickTorpedo sub-pixel XY move + matching sub-pixel range decrement (0x00437a66 -> 0x00437ad5)
                asm.Align(16);
                uint vaTorpedo = asm.Label("sim_torpedo_phys");
                asm.B(0x8b, 0xce);                               // mov ecx, esi
                asm.CallAbs(FnThingMarkDirtyRect);
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x0f, 0xb7, 0x4e, 0x4a);                   // movzx ecx, word [esi+0x4a] (speed)
                asm.B(0x0f, 0xb7, 0x50, 0x0c);                   // movzx edx, word [eax+0x0c] (dtMs)
                asm.B(0x0f, 0xaf, 0xca);                         // imul ecx, edx (prod)
                asm.B(0x33, 0xff);                               // xor edi, edi
                asm.B(0x85, 0xc9);                               // test ecx, ecx
                asm.Je("sim_torp_done");
                asm.B(0x51);                                     // push ecx (prod)
                asm.B(0x8b, 0xc1);                               // mov eax, ecx
                asm.B(0xb9); asm.U32(256u);                      // mov ecx, 256
                asm.B(0xf7, 0xe1);                               // mul ecx
                asm.B(0x05); asm.U32(400u);                      // add eax, 400
                asm.B(0x83, 0xd2, 0x00);                         // adc edx, 0
                asm.B(0xb9); asm.U32(800u);                      // mov ecx, 800
                asm.B(0xf7, 0xf1);                               // div ecx -> step256
                asm.B(0x8b, 0xf8);                               // mov edi, eax (save step256 across FPU)
                asm.B(0xdb, 0x46, 0x34);                         // fild dword [esi+0x34]
                asm.B(0xd8, 0x0d); asm.U32(0x0044e044u);         // fmul dword [pi/180f]
                asm.B(0xd9, 0xfb);                               // fsincos
                asm.B(0xdb, 0x04, 0x24);                         // fild dword [esp] (prod)
                asm.B(0xdc, 0x0d); asm.U32(vaConst0_32);         // fmul qword [256.0/800.0]
                asm.B(0xd9, 0xc9);                               // fxch st(1)
                asm.B(0xd8, 0xc9);                               // fmul st(0), st(1)
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp]
                asm.B(0x58);                                     // pop eax (dx256)
                asm.B(0xde, 0xc9);                               // fmulp st(1), st(0)
                asm.B(0xd9, 0xe0);                               // fchs
                asm.B(0x52);                                     // push edx
                asm.B(0xdb, 0x1c, 0x24);                         // fistp dword [esp] (FPU empty)
                asm.B(0x5a);                                     // pop edx (dy256)
                asm.CallAbs(vaGetThingSubReset0);                // ecx = &vaThingSub[slot] (preserves eax, edx, edi)
                asm.B(0x53);                                     // push ebx
                asm.B(0x0f, 0xb6, 0x59, 0x03);                   // movzx ebx, byte [ecx+3] (b1 = fracX)
                asm.B(0x03, 0xc3);                               // add eax, ebx
                asm.B(0x88, 0x41, 0x03);                         // mov [ecx+3], al
                asm.B(0xc1, 0xf8, 0x08);                         // sar eax, 8
                asm.B(0x01, 0x46, 0x0c);                         // add [esi+0x0c], eax
                asm.B(0x0f, 0xb6, 0x59, 0x04);                   // movzx ebx, byte [ecx+4] (b2 = fracY)
                asm.B(0x03, 0xd3);                               // add edx, ebx
                asm.B(0x88, 0x51, 0x04);                         // mov [ecx+4], dl
                asm.B(0xc1, 0xfa, 0x08);                         // sar edx, 8
                asm.B(0x01, 0x56, 0x10);                         // add [esi+0x10], edx
                asm.B(0x0f, 0xb6, 0x59, 0x05);                   // movzx ebx, byte [ecx+5] (fracRange)
                asm.B(0x03, 0xfb);                               // add edi, ebx
                asm.B(0x8b, 0xc7);                               // mov eax, edi
                asm.B(0x88, 0x41, 0x05);                         // mov [ecx+5], al
                asm.B(0xc1, 0xef, 0x08);                         // shr edi, 8 (no forced min-1 range drain!)
                asm.B(0x5b);                                     // pop ebx
                asm.Label("sim_torp_done");
                asm.B(0x6a, 0x58);                               // push 0x58
                asm.JmpAbs(0x00437ad5u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_air_step"),     MakeJmpPatch(0x0042ccafu, vaAirStep, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_air_alt"),      MakeJmpPatch(0x0042ce07u, vaAirAlt, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_air_lt40_ang"), new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_air_xy"),       MakeJmpPatch(0x0042d0bau, vaAirXy, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_carpet_init"),  MakeJmpPatch(0x0043750cu, vaCarpetInit, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_carpet_step"),  MakeJmpPatch(0x004375b5u, vaCarpetStep, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_carpet_cell"),  MakeJmpPatch(0x00437662u, vaCarpetCell, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_cappod_phys"),  MakeJmpPatch(0x004377acu, vaCapPod, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_torpedo_phys"), MakeJmpPatch(0x00437a66u, vaTorpedo, 5), log)) ok++;
                    if (ok == 9) applied.Add("fix_fps_physics(9/9)");
                    else log("WARN: fix_fps_physics partial=" + ok + "/9");
                });
            }

            // 2. FixSpawnUaf: return NULL after Thing_Spawn/Station_Ctor delete + guard SpawnConstructingStation NULL + SIM-01/SIM-02 UAF
            if (cfg.FixSpawnUaf)
            {
                asm.Align(16);
                uint vaSpawnNullChk = asm.Label("sim_spawn_null_chk");
                asm.B(0x85, 0xc9);                               // test ecx, ecx
                asm.Je("sim_snc_skip");
                asm.CallAbs(FnStationMarkDirtyRect);
                asm.Label("sim_snc_skip");
                asm.JmpAbs(0x0041b9b2u);

                // SIM-02: StationMgr_TickAll (0x0041d687 -> 0x0041d693 / 0x0041d69f): verify slot still points to live esi after Station_Tick
                asm.Align(16);
                uint vaTickAllUaf = asm.Label("sim_tickall_uaf");
                asm.B(0x84, 0xdb);                               // test bl, bl (1% GC frame?)
                asm.JccAbs(0x85, 0x0041d69fu);
                asm.B(0x39, 0x37);                               // cmp [edi], esi
                asm.JccAbs(0x85, 0x0041d69fu);                   // slot freed or replaced inside Station_Tick
                asm.B(0x66, 0x83, 0xbe, 0x3c, 0x01, 0x00, 0x00, 0x64); // cmp word [esi+0x13c], 100
                asm.JmpAbs(0x0041d693u);

                asm.Align(16);
                uint vaCtorFailNull = asm.Label("sim_ctor_fail_null");
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4
                asm.B(0x33, 0xf6);                               // xor esi, esi (epilogue does mov eax, esi; pop edi, esi...)
                asm.JmpAbs(0x004258b8u);

                // SIM-01: Station_Tick (0x00425c4e): return immediately after OOB alt==0 StationMgr_DeleteStationById (prevents 950-line UAF)
                asm.Align(16);
                uint vaTickOobRet = asm.Label("sim_tick_oob_ret");
                asm.CallAbs(FnStationDeleteById);                // __thiscall ret 4 (cleans pushed id)
                asm.JmpAbs(0x00427787u);                         // Station_Tick SEH/register epilogue

                // CRITICAL: hook failure-only `push esi; call free; add esp, 4` at 0x00433ce3 (NOT shared epilogue 0x00433cec,
                // which is also the target of single-player/local-only success branches 0x00433c42 & 0x00433c4e!).
                asm.Align(16);
                uint vaThingFailNull = asm.Label("sim_thing_uaf");
                asm.B(0x56);                                     // push esi
                asm.CallAbs(FnFree);                             // call 0x00442230 (free)
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4
                asm.B(0x33, 0xf6);                               // xor esi, esi (so 0x00433cec mov eax, esi returns NULL)
                asm.JmpAbs(0x00433cecu);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_spawn_null_chk"), MakeJmpPatch(0x0041b9adu, vaSpawnNullChk, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_tickall_uaf"),    MakeJmpPatch(0x0041d687u, vaTickAllUaf, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_ctor_fail_null"), MakeJmpPatch(0x00425325u, vaCtorFailNull, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_tick_oob_ret"),   MakeJmpPatch(0x00425c4cu, vaTickOobRet, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_thing_uaf"),      MakeJmpPatch(0x00433ce3u, vaThingFailNull, 9), log)) ok++;
                    if (ok == 5) applied.Add("fix_spawn_uaf(5/5)");
                    else log("WARN: fix_spawn_uaf partial=" + ok + "/5");
                });
            }

            // 3. FixJumpCabin: guard cargoCap == 0 before idiv + deduct energy only on successful teleport spawn
            if (cfg.FixJumpCabin)
            {
                asm.Align(16);
                uint vaJumpDiv = asm.Label("sim_jump_div0");
                asm.B(0x8a, 0x8e, 0xab, 0x01, 0x00, 0x00);       // mov cl, [esi+0x1ab] (ecx high 24 bits already 0)
                asm.B(0x85, 0xc9);                               // test ecx, ecx
                asm.JccAbs(0x84, 0x0042de3eu);                   // jz epilogue
                asm.B(0x8b, 0x46, 0x5c);                         // mov eax, [esi+0x5c]
                asm.B(0x99, 0xf7, 0xf9);                         // cdq; idiv ecx
                asm.JmpAbs(0x0042db2cu);

                asm.Align(16);
                uint vaJumpDeduct = asm.Label("sim_jump_deduct");
                asm.B(0x8b, 0xf8);                               // mov edi, eax
                asm.B(0x85, 0xff);                               // test edi, edi
                asm.JccAbs(0x84, 0x0042dc1fu);                   // jz 0x0042dc1f (do not deduct energy on failure)
                asm.B(0x8b, 0x44, 0x24, 0x20);                   // mov eax, [esp+0x20] (costPerUnit)
                asm.B(0x29, 0x46, 0x58);                         // sub [esi+0x58], eax
                asm.JmpAbs(0x0042dc67u);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_jump_div0"),    MakeJmpPatch(0x0042db20u, vaJumpDiv, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_jump_nodrain"), new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_jump_deduct"),  MakeJmpPatch(0x0042dc19u, vaJumpDeduct, 6), log)) ok++;
                    if (ok == 3) applied.Add("fix_jump_cabin(3/3)");
                    else log("WARN: fix_jump_cabin partial=" + ok + "/3");
                });
            }

            // 4. FixMiningTail (harvest extension): collect final 1..40 SM from asteroid & return with cargo when last rock depletes
            if (cfg.FixMiningTail)
            {
                asm.Align(16);
                uint vaMineHarv = asm.Label("sim_mining_harvest");
                asm.B(0x8b, 0x41, 0x58);                         // mov eax, [ecx+0x58] (asteroid->power)
                asm.B(0x3b, 0xc2);                               // cmp eax, edx (chunk = 40)
                asm.JccAbs(0x8f, 0x0042f209u);                   // jg normal harvest (> 40)
                asm.B(0x85, 0xc0);                               // test eax, eax
                asm.Jle("sim_mh_zero");
                asm.B(0x01, 0x46, 0x58);                         // add [esi+0x58], eax (collect remaining 1..40 SM)
                asm.Label("sim_mh_zero");
                asm.B(0x89, 0x59, 0x58);                         // mov [ecx+0x58], ebx (asteroid->power = 0)
                asm.B(0x8b, 0x46, 0x5c);                         // mov eax, [esi+0x5c] (boat->maxPower)
                asm.B(0x39, 0x46, 0x58);                         // cmp [esi+0x58], eax
                asm.JccAbs(0x8c, 0x0042f230u);                   // jl 0x0042f230 (not full -> search nearby asteroid)
                asm.B(0x89, 0x46, 0x58);                         // mov [esi+0x58], eax (clamp to maxPower)
                asm.JmpAbs(0x0042f479u);                         // return to nearest refinery

                asm.Align(16);
                uint vaMineStrand = asm.Label("sim_mining_strand");
                asm.B(0x85, 0xdb);                               // test ebx, ebx (found next asteroid?)
                asm.Je("sim_ms_none");
                asm.B(0x8b, 0x7b, 0x04);                         // mov edi, [ebx+4]
                asm.JmpAbs(0x0042f33au);
                asm.Label("sim_ms_none");
                asm.B(0x83, 0x7e, 0x58, 0x00);                   // cmp dword [esi+0x58], 0
                asm.JccAbs(0x8f, 0x0042f479u);                   // jg 0x0042f479 (cargo > 0 -> return to refinery!)
                asm.JmpAbs(0x0042f399u);                         // epilogue ret

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_mining_harvest"), MakeJmpPatch(0x0042f202u, vaMineHarv, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_mining_strand"),  MakeJmpPatch(0x0042f333u, vaMineStrand, 7), log)) ok++;
                    if (ok == 2) applied.Add("fix_mining_harvest(2/2)");
                    else log("WARN: fix_mining_harvest partial=" + ok + "/2");
                });
            }

            // 5. FixChainExplosion: signed local [-39..+40] offsets without corrupting Thingbk[6].centerX/Y
            if (cfg.FixChainExplosion)
            {
                asm.Align(16);
                uint vaChain = asm.Label("sim_chain_expl");
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4 (clean first rand(0x50) arg)
                asm.B(0x0f, 0xb7, 0xc0);                         // movzx eax, ax
                asm.B(0xbb); asm.U32(0x28u);                     // mov ebx, 40
                asm.B(0x2b, 0xd8);                               // sub ebx, eax (signed dx)
                asm.B(0x03, 0x5e, 0x0c);                         // add ebx, [esi+0x0c] (x + dx)
                asm.B(0x6a, 0x50);                               // push 0x50
                asm.CallAbs(FnRandModNoRepeat);
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4
                asm.B(0x0f, 0xb7, 0xc0);                         // movzx eax, ax
                asm.B(0xb9); asm.U32(0x28u);                     // mov ecx, 40
                asm.B(0x2b, 0xc8);                               // sub ecx, eax (signed dy)
                asm.B(0x03, 0x4e, 0x10);                         // add ecx, [esi+0x10] (y + dy)
                asm.B(0x51);                                     // push ecx (save y + dy across FnNew)
                asm.B(0x6a, 0x58);                               // push 0x58
                asm.CallAbs(FnNew);
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4
                asm.B(0x59);                                     // pop ecx (y + dy)
                asm.B(0x89, 0x44, 0x24, 0x08);                   // mov [esp+8], eax
                asm.B(0xc7, 0x44, 0x24, 0x14, 0x00, 0x00, 0x00, 0x00); // mov dword [esp+0x14], 0 (SEH state)
                asm.B(0x85, 0xc0);                               // test eax, eax
                asm.JccAbs(0x84, 0x00435456u);                   // jz 0x00435456
                asm.B(0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00, 0x6a, 0x00); // syncNet, targetY, targetX, targetId, angle
                asm.B(0xff, 0x76, 0x14);                         // push dword [esi+0x14] (z)
                asm.B(0x87, 0xd9);                               // xchg ebx, ecx -> ebx = y + dy, ecx = x + dx
                asm.JmpAbs(0x00435445u);                         // mov edx,[esi+8]; push ebx; push ecx; push 0; push 2; push edx; mov ecx,eax; call Thing_Spawn

                patchJobs.Add(delegate
                {
                    if (VerifyAndWrite(GetSig("sim_chain_expl"), MakeJmpPatch(0x004353aeu, vaChain, 8), log))
                        applied.Add("fix_chain_explosion");
                });
            }

            // 6. FixWeaponScatter: double Y scatter (* 2) across all 5 projectile/missile functions
            if (cfg.FixWeaponScatter)
            {
                asm.Align(16);
                uint vaScatterY = asm.Label("sim_scatter_y2");
                asm.B(0x5a);                                     // pop edx (return VA)
                asm.B(0x0f, 0xb7, 0x4c, 0x38, 0x1c);             // movzx ecx, word [eax+edi+0x1c]
                asm.B(0xd1, 0xe1);                               // shl ecx, 1
                asm.B(0x51);                                     // push ecx (arg to Math_RandModNoRepeat)
                asm.B(0xff, 0xe2);                               // jmp edx

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_scatter_1"), MakeCallPatch(0x00434d0du, vaScatterY, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_scatter_2"), MakeCallPatch(0x00435b6cu, vaScatterY, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_scatter_3"), MakeCallPatch(0x004360acu, vaScatterY, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_scatter_4"), MakeCallPatch(0x004365ccu, vaScatterY, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_scatter_5"), MakeCallPatch(0x0043708cu, vaScatterY, 6), log)) ok++;
                    if (ok == 5) applied.Add("fix_weapon_scatter(5/5)");
                    else log("WARN: fix_weapon_scatter partial=" + ok + "/5");
                });
            }

            // 7. FixCmdcardDedup: compact command card buttons into first cmdType==0 slot & sync g_CmdCardCount
            if (cfg.FixCmdcardDedup)
            {
                asm.Align(16);
                uint vaPushBtn = asm.Label("sim_cmdcard_dedup");
                // __stdcall void(ushort slotIdx, byte cmdType, byte itemId, uint param, byte dedup) -> ret 0x14
                asm.B(0x53, 0x56, 0x57);                         // push ebx, esi, edi (+0x0c)
                asm.B(0x8b, 0x35); asm.U32(GMainGame);           // mov esi, [g_MainGame]
                asm.B(0x85, 0xf6); asm.Je("sim_cmd_done");
                asm.B(0x8a, 0x54, 0x24, 0x14);                   // mov dl, [esp+0x14] (cmdType)
                asm.B(0x8a, 0x5c, 0x24, 0x18);                   // mov bl, [esp+0x18] (itemId)
                asm.B(0x33, 0xc9);                               // xor ecx, ecx (slot = 0)
                asm.Label("sim_cmd_loop");
                asm.B(0x8a, 0x84, 0xce, 0x2c, 0x0a, 0x00, 0x00); // mov al, [esi+ecx*8+0xa2c]
                asm.B(0x84, 0xc0);                               // test al, al
                asm.Je("sim_cmd_write");                         // first empty slot -> insert here
                asm.B(0x80, 0x7c, 0x24, 0x20, 0x00);             // cmp byte [esp+0x20], 0 (dedup?)
                asm.Je("sim_cmd_next");
                asm.B(0x3a, 0xc2);                               // cmp al, dl
                asm.Jne("sim_cmd_next");
                asm.B(0x38, 0x9c, 0xce, 0x2d, 0x0a, 0x00, 0x00); // cmp [esi+ecx*8+0xa2d], bl
                asm.Je("sim_cmd_dup");
                asm.Label("sim_cmd_next");
                asm.B(0x41, 0x83, 0xf9, 0x14);                   // inc ecx; cmp ecx, 20
                asm.Jl("sim_cmd_loop");
                asm.B(0xc7, 0x05); asm.U32(GCmdCardCount); asm.U32(20u);
                asm.Jmp("sim_cmd_done");

                asm.Label("sim_cmd_dup");
                asm.B(0x41, 0x83, 0xf9, 0x14);                   // inc ecx; cmp ecx, 20
                asm.Jge("sim_cmd_sync");
                asm.B(0x80, 0xbc, 0xce, 0x2c, 0x0a, 0x00, 0x00, 0x00); // cmp byte [esi+ecx*8+0xa2c], 0
                asm.Jne("sim_cmd_dup");
                asm.Label("sim_cmd_sync");
                asm.B(0x89, 0x0d); asm.U32(GCmdCardCount);       // mov [g_CmdCardCount], ecx
                asm.Jmp("sim_cmd_done");

                asm.Label("sim_cmd_write");
                asm.B(0x88, 0x94, 0xce, 0x2c, 0x0a, 0x00, 0x00); // mov [esi+ecx*8+0xa2c], dl
                asm.B(0x88, 0x9c, 0xce, 0x2d, 0x0a, 0x00, 0x00); // mov [esi+ecx*8+0xa2d], bl
                asm.B(0x8b, 0x44, 0x24, 0x1c);                   // mov eax, [esp+0x1c] (param)
                asm.B(0x89, 0x84, 0xce, 0x30, 0x0a, 0x00, 0x00); // mov [esi+ecx*8+0xa30], eax
                asm.B(0x41);                                     // inc ecx
                asm.B(0x89, 0x0d); asm.U32(GCmdCardCount);       // mov [g_CmdCardCount], ecx

                asm.Label("sim_cmd_done");
                asm.B(0x5f, 0x5e, 0x5b);                         // pop edi, esi, ebx
                asm.B(0xc2, 0x14, 0x00);                         // ret 0x14

                patchJobs.Add(delegate
                {
                    if (VerifyAndWrite(GetSig("sim_cmdcard_dedup"), MakeJmpPatch(0x00422520u, vaPushBtn, 6), log))
                        applied.Add("fix_cmdcard_dedup");
                });
            }

            // 8. FixMineAggro: restore 600px (15-tile) sight for ID 63/64 mines + ID 64 Spider Mine deck chase
            if (cfg.FixMineAggro)
            {
                asm.Align(16);
                uint vaMineSight = asm.Label("sim_mine_sight");
                asm.B(0xf6, 0x40, 0x09, 0x80);                   // test byte [eax+9], 0x80 (flags2 & 0x8000)
                asm.Je("sim_ms_weap");
                asm.B(0x66, 0x8b, 0x48, 0x48);                   // mov cx, [eax+0x48] (param48 = 600)
                asm.B(0x66, 0x89, 0x4e, 0x62);                   // mov [esi+0x62], cx (sightPx)
                asm.JmpAbs(0x00425561u);
                asm.Label("sim_ms_weap");
                asm.B(0x8b, 0x48, 0x04);                         // mov ecx, [eax+4] (flags1)
                asm.B(0xf6, 0xc1, 0x10);                         // test cl, 0x10 (HAS_WEAPON)
                asm.JccAbs(0x84, 0x00425532u);                   // jz 0x00425532
                asm.JmpAbs(0x004254deu);

                asm.Align(16);
                uint vaMineChase = asm.Label("sim_mine_chase");
                asm.B(0x56, 0x8b, 0xf1);                         // push esi; mov esi, ecx
                asm.B(0x80, 0x7e, 0x10, 0x3f);                   // cmp byte [esi+0x10], 0x3f (ID 63 Floating Mine)
                asm.JccAbs(0x84, 0x0042f889u);
                asm.B(0x80, 0x7e, 0x10, 0x40);                   // cmp byte [esi+0x10], 0x40 (ID 64 Spider Mine)
                asm.Jne("sim_mc64_ret");
                asm.B(0x8b, 0x46, 0x70);                         // mov eax, [esi+0x70] (targetId)
                asm.B(0x85, 0xc0); asm.Je("sim_mc64_ret");
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x50);                                     // push eax
                asm.CallAbs(FnStationGetById);
                asm.B(0x85, 0xc0); asm.Jne("sim_mc64_alive");
                asm.B(0xc7, 0x46, 0x70, 0x00, 0x00, 0x00, 0x00); // target died -> clear targetId
                asm.Jmp("sim_mc64_ret");
                asm.Label("sim_mc64_alive");
                asm.B(0x83, 0x7e, 0x1c, 0x00); asm.Jne("sim_mc64_ret"); // grounded
                asm.B(0x66, 0x83, 0xbe, 0x94, 0x00, 0x00, 0x00, 0x00); asm.Jne("sim_mc64_ret"); // pathLen == 0 (SIM-27b)
                asm.B(0x8b, 0x46, 0x14, 0x3b, 0x46, 0x20); asm.Jne("sim_mc64_ret"); // x == moveX (allows chase off spawnTile!)
                asm.B(0x8b, 0x46, 0x18, 0x3b, 0x46, 0x24); asm.Jne("sim_mc64_ret"); // y == moveY
                asm.B(0x6a, 0x01, 0x6a, 0xff, 0x6a, 0xff);       // chaseFlag=1, targetY=-1, targetX=-1
                asm.B(0xff, 0x76, 0x70);                         // push dword [esi+0x70] (targetId)
                asm.B(0x8b, 0xce);                               // mov ecx, esi
                asm.CallAbs(FnStationSetAttackOrder);
                asm.Label("sim_mc64_ret");
                asm.B(0x5e, 0xc3);                               // pop esi; ret

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_mine64_flag"), new byte[] { 0xc7, 0x80, 0x08, 0x3a, 0x00, 0x00, 0x00, 0x8c, 0x00, 0x00 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_mine_sight"),  MakeJmpPatch(0x004254d5u, vaMineSight, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_mine_chase"),  MakeJmpPatch(0x0042f880u, vaMineChase, 7), log)) ok++;
                    if (ok == 3) applied.Add("fix_mine_aggro(3/3)");
                    else log("WARN: fix_mine_aggro partial=" + ok + "/3");
                });
            }

            // 9. FixObserverSalvage: mark dying wreck (bit 31 of serialized +0x90) so each wreck pays out at most once
            if (cfg.FixObserverSalvage)
            {
                asm.Align(16);
                uint vaObsLock = asm.Label("sim_observer_lock");
                asm.B(0xf6, 0x87, 0x93, 0x00, 0x00, 0x00, 0x80); // test byte [edi+0x93], 0x80
                asm.JccAbs(0x85, 0x004269d9u);                   // jnz skip (already salvaged)
                asm.B(0x80, 0x8f, 0x93, 0x00, 0x00, 0x00, 0x80); // or byte [edi+0x93], 0x80
                asm.B(0x33, 0xc9);                               // xor ecx, ecx
                asm.B(0x66, 0x8b, 0x4f, 0x02);                   // mov cx, [edi+2]
                asm.B(0x89, 0x4e, 0x70);                         // mov [esi+0x70], ecx
                asm.JmpAbs(0x0042689du);

                patchJobs.Add(delegate
                {
                    if (VerifyAndWrite(GetSig("sim_observer_lock"), MakeJmpPatch(0x00426894u, vaObsLock, 9), log))
                        applied.Add("fix_observer_salvage");
                });
            }

            // 10. FixMissionLocks: Mission 7 lock human localPlayer bit on Lucky Bird + per-owner bit check for free ships
            if (cfg.FixMissionLocks)
            {
                asm.Align(16);
                uint vaLockM7 = asm.Label("sim_lock_m7_lucky");
                asm.B(0x8b, 0x15); asm.U32(GMainGame);
                asm.B(0x85, 0xd2); asm.Je("sim_m7_fb");
                asm.B(0x0f, 0xb6, 0x4a, 0x29);                   // movzx ecx, byte [edx+0x29] (localPlayer)
                asm.B(0xb2, 0x01, 0xd2, 0xe2, 0xf6, 0xd2);       // mov dl, 1; shl dl, cl; not dl
                asm.B(0x20, 0x90, 0xf8, 0x09, 0x00, 0x00);       // and [eax+0x9f8], dl
                asm.B(0x5e, 0x5b, 0xc3);                         // pop esi; pop ebx; ret
                asm.Label("sim_m7_fb");
                asm.B(0x80, 0xa0, 0xf8, 0x09, 0x00, 0x00, 0xfd); // fallback: clear Player 1 bit
                asm.B(0x5e, 0x5b, 0xc3);

                asm.Align(16);
                uint vaFreeMineBoat = asm.Label("sim_free_mineboat");
                asm.B(0x8a, 0x81, 0x88, 0x21, 0x00, 0x00);       // mov al, [ecx+0x2188] (Stationbk[37].unlockMask)
                asm.B(0x8a, 0x4e, 0x12);                         // mov cl, [esi+0x12] (owner)
                asm.B(0xb2, 0x01, 0xd2, 0xe2);                   // mov dl, 1; shl dl, cl
                asm.B(0x84, 0xc2);                               // test al, dl
                asm.JccAbs(0x84, 0x004261c6u);                   // jz skip
                asm.JmpAbs(0x004261a0u);

                asm.Align(16);
                uint vaFreeSat = asm.Label("sim_free_satellite");
                asm.B(0x8a, 0x81, 0x50, 0x10, 0x00, 0x00);       // mov al, [ecx+0x1050] (Stationbk[18].unlockMask)
                asm.B(0x8a, 0x4e, 0x12);                         // mov cl, [esi+0x12] (owner)
                asm.B(0xb2, 0x01, 0xd2, 0xe2);                   // mov dl, 1; shl dl, cl
                asm.B(0x84, 0xc2);                               // test al, dl
                asm.JccAbs(0x84, 0x0042641bu);                   // jz skip
                asm.JmpAbs(0x004261fau);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_lock_m7_lucky"),  MakeJmpPatch(0x0042426eu, vaLockM7, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_free_mineboat"),  MakeJmpPatch(0x00426196u, vaFreeMineBoat, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_free_satellite"), MakeJmpPatch(0x004261ecu, vaFreeSat, 14), log)) ok++;
                    if (ok == 3) applied.Add("fix_mission_locks(3/3)");
                    else log("WARN: fix_mission_locks partial=" + ok + "/3");
                });
            }

            // 11. FixAiFleeAlert: fix two `push edi` -> `push esi` typos + SIM-08 fallback flee to nearest friendly building
            if (cfg.FixAiFleeAlert)
            {
                asm.Align(16);
                uint vaFleeFallback = asm.Label("sim_flee_fallback");
                asm.B(0x85, 0xed);                               // test ebp, ebp (armed ally found?)
                asm.Jne("sim_ff_found");                         // both paths need parentId
                // Fallback scan: closest s != 0 && s != edi && s.owner == edi.owner && s.parentId != 0 && (flags1 & 1) != 0
                asm.B(0xbb); asm.U32(0x7fffffffu);               // bestDistSq = INT_MAX
                asm.B(0x33, 0xed);                               // best = NULL
                asm.B(0x33, 0xf6);                               // esi = 0 (slot index)
                asm.Label("sim_ff_loop");
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x8b, 0x44, 0xb1, 0x08);                   // mov eax, [ecx + esi*4 + 8]
                asm.B(0x85, 0xc0); asm.Je("sim_ff_next");
                asm.B(0x3b, 0xc7); asm.Je("sim_ff_next");        // skip self
                asm.B(0x8a, 0x50, 0x12);                         // mov dl, [eax+0x12]
                asm.B(0x3a, 0x57, 0x12); asm.Jne("sim_ff_next"); // same owner
                asm.B(0x83, 0x78, 0x04, 0x00); asm.Je("sim_ff_next"); // has parentId != 0
                asm.B(0x0f, 0xb6, 0x50, 0x10);                   // movzx edx, byte [eax+0x10]
                asm.B(0x69, 0xd2, 0xe8, 0x00, 0x00, 0x00);       // imul edx, edx, 0xe8
                asm.B(0x8b, 0x49, 0x04);                         // mov ecx, [ecx+4] (Stationbk*)
                asm.B(0xf6, 0x44, 0x11, 0x04, 0x01);             // test byte [ecx+edx+4], 1 (IS_BUILDING)
                asm.Je("sim_ff_next");
                asm.B(0x50);                                     // push eax (candidate s)
                asm.B(0x8b, 0x48, 0x14, 0x2b, 0x4f, 0x14);       // ecx = s.x - edi.x
                asm.B(0x8b, 0xc1, 0x99);                         // mov eax, ecx; cdq
                asm.B(0xb9); asm.U32(40u);
                asm.B(0xf7, 0xf9);                               // eax = dx / 40
                asm.B(0x0f, 0xaf, 0xc0);                         // eax = (dx/40)^2
                asm.B(0x50);                                     // push eax (dxSq)
                asm.B(0x8b, 0x44, 0x24, 0x04);                   // eax = candidate s
                asm.B(0x8b, 0x40, 0x18, 0x2b, 0x47, 0x18);       // dy = s.y - edi.y
                asm.B(0x99);
                asm.B(0xf7, 0xf9);                               // eax = dy / 40
                asm.B(0x0f, 0xaf, 0xc0);                         // eax = (dy/40)^2
                asm.B(0x5a);                                     // pop edx (dxSq)
                asm.B(0x03, 0xc2);                               // eax = distSq
                asm.B(0x5a);                                     // pop edx (candidate s)
                asm.B(0x3b, 0xc3); asm.Jge("sim_ff_next");
                asm.B(0x8b, 0xd8);                               // bestDistSq = distSq
                asm.B(0x8b, 0xea);                               // best = s
                asm.Label("sim_ff_next");
                asm.B(0x46);                                     // inc esi
                asm.B(0x81, 0xfe); asm.U32(4000u);
                asm.Jl("sim_ff_loop");
                asm.B(0x85, 0xed);                               // test ebp, ebp
                asm.JccAbs(0x84, 0x00430791u);                   // still none -> return
                asm.Label("sim_ff_found");
                asm.B(0x8b, 0x4d, 0x04);                         // mov ecx, [ebp+4]
                asm.JmpAbs(0x00430756u);                         // Base_WorldToGrid + SetMoveOrder

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_alert_allies"),  new byte[] { 0x55, 0x56, 0xe8, 0xa3, 0x94, 0xfe, 0xff }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_flee_base"),     new byte[] { 0x52, 0x56, 0xe8, 0x8a, 0x93, 0xfe, 0xff }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_flee_fallback"), MakeJmpPatch(0x0043074fu, vaFleeFallback, 7), log)) ok++;
                    if (ok == 3) applied.Add("fix_ai_flee_alert(3/3)");
                    else log("WARN: fix_ai_flee_alert partial=" + ok + "/3");
                });
            }

            // 12. FixSimMinor: B3 minor simulation, pathfinding, animation clamp, dirty rect & group centroid fixes
            if (cfg.FixSimMinor)
            {
                // 12a. True arithmetic mean centroid in StationMgr_CenterOnGroup (0x0041e13b -> 0x0041e1ab)
                asm.Align(16);
                uint vaCenterGrp = asm.Label("sim_center_group");
                asm.B(0x33, 0xf6, 0x33, 0xff, 0x33, 0xdb);       // xor esi, esi; xor edi, edi; xor ebx, ebx
                asm.B(0x8d, 0x69, 0x08);                         // lea ebp, [ecx+8]
                asm.B(0x8b, 0x15); asm.U32(GMainGame);
                asm.B(0x8a, 0x62, 0x29);                         // mov ah, [edx+0x29] (localPlayer; al = groupId)
                asm.B(0xb9); asm.U32(4000u);                     // mov ecx, 4000
                asm.Label("sim_cg_loop");
                asm.B(0x8b, 0x55, 0x00);                         // mov edx, [ebp]
                asm.B(0x85, 0xd2); asm.Je("sim_cg_next");
                asm.B(0x38, 0x82, 0x8b, 0x00, 0x00, 0x00);       // cmp [edx+0x8b], al
                asm.Jne("sim_cg_next");
                asm.B(0x38, 0x62, 0x12);                         // cmp [edx+0x12], ah
                asm.Jne("sim_cg_next");
                asm.B(0x03, 0x72, 0x14);                         // add esi, [edx+0x14] (sumX)
                asm.B(0x03, 0x7a, 0x18);                         // add edi, [edx+0x18] (sumY)
                asm.B(0x43);                                     // inc ebx (count)
                asm.Label("sim_cg_next");
                asm.B(0x83, 0xc5, 0x04);                         // add ebp, 4
                asm.B(0x49); asm.Jne("sim_cg_loop");             // dec ecx; jnz
                asm.B(0x85, 0xdb);                               // test ebx, ebx
                asm.JccAbs(0x84, 0x0041e1e9u);                   // jz epilogue
                asm.B(0x8b, 0xc6, 0x99, 0xf7, 0xfb, 0x8b, 0xf0); // esi = sumX / count
                asm.B(0x8b, 0xc7, 0x99, 0xf7, 0xfb, 0x8b, 0xf8); // edi = sumY / count
                asm.JmpAbs(0x0041e1abu);

                // 12b. StationMgr_InvalidateStyleRect subtract centerX/centerY on right/bottom bounds (0x0041faf6 -> 0x0041fb22)
                asm.Align(16);
                uint vaStyleRect = asm.Label("sim_style_rect");
                asm.B(0x8b, 0x4c, 0x24, 0x10);                   // mov ecx, [esp+0x10] (worldY)
                asm.B(0x0f, 0xb7, 0x70, 0x2e);                   // movzx esi, word [eax+0x2e] (centerY)
                asm.B(0x2b, 0xce);                               // sub ecx, esi (top)
                asm.B(0x8d, 0x14, 0x11);                         // lea edx, [ecx+edx] (top + height)
                asm.B(0x52);                                     // push edx (y2)
                asm.B(0x8b, 0x54, 0x24, 0x10);                   // mov edx, [esp+0x10] (worldX)
                asm.B(0x0f, 0xb7, 0x70, 0x2c);                   // movzx esi, word [eax+0x2c] (centerX)
                asm.B(0x2b, 0xd6);                               // sub edx, esi (left)
                asm.B(0x0f, 0xb7, 0x70, 0x0c);                   // movzx esi, word [eax+0x0c] (width)
                asm.B(0x03, 0xf2);                               // add esi, edx (left + width)
                asm.B(0x56);                                     // push esi (x2)
                asm.B(0x49, 0x51);                               // dec ecx; push ecx (y1 = top - 1)
                asm.JmpAbs(0x0041fb22u);                         // mov ecx,[g_MainGame]; dec edx; push edx; call MarkDirtyRect

                // 12c. Path_FindGroundPath release recursion lock on NULL parent & guard pathLen == 0 on (0,0)
                asm.Align(16);
                uint vaPathRec = asm.Label("sim_path_reclock");
                asm.B(0xfe, 0x0d); asm.U32(GPathRecDepth);       // dec byte [0x0045af24]
                asm.B(0x32, 0xc0, 0x5d, 0x5b, 0x83, 0xc4, 0x18, 0xc3);

                asm.Align(16);
                uint vaPathZero = asm.Label("sim_path_zero_len");
                asm.B(0x81, 0xe6, 0xff, 0xff, 0x00, 0x00);       // and esi, 0xffff
                asm.B(0x85, 0xf6);                               // test esi, esi
                asm.JccAbs(0x84, 0x0042bdd7u);                   // jz return 0
                asm.JmpAbs(0x0042bdb3u);

                // 12d. Station_CombatDogfightFire enforce alt >= 20 on distSq < 9 close-in branch
                asm.Align(16);
                uint vaDogfight = asm.Label("sim_dogfight_alt");
                asm.B(0x83, 0x7e, 0x1c, 0x14);                   // cmp dword [esi+0x1c], 20
                asm.JccAbs(0x8c, 0x0042d9adu);                   // jl epilogue
                asm.B(0x83, 0x7c, 0x24, 0x14, 0x09);             // cmp dword [esp+0x14], 9
                asm.JccAbs(0x83, 0x0042d9adu);                   // jae epilogue
                asm.JmpAbs(0x0042d96au);

                // 12e. Station_RunMineBoat & Station_RunCarrierDeckAnim clamp word [esi+0x4c] instead of [esi+0x28]
                asm.Align(16);
                uint vaMineClamp = asm.Label("sim_mineboat_clamp");
                asm.B(0x66, 0x3b, 0xc5);                         // cmp ax, bp
                asm.B(0x76, 0x04);                               // jbe +4
                asm.B(0x66, 0x89, 0x6e, 0x4c);                   // mov [esi+0x4c], bp
                asm.JmpAbs(0x0042f108u);

                asm.Align(16);
                uint vaCarrierClamp = asm.Label("sim_carrier_clamp");
                asm.B(0x66, 0x3b, 0xc5);                         // cmp ax, bp
                asm.B(0x76, 0x04);                               // jbe +4
                asm.B(0x66, 0x89, 0x6e, 0x4c);                   // mov [esi+0x4c], bp
                asm.JmpAbs(0x0042f7d8u);

                // 12f. Station_SpawnDeckRepairBots (0x00430b86 -> 0x00430be6 / 0x00430c5c):
                //      use centerX/centerY (+0x2c/+0x2e) instead of width/2, height/2 and pre-verify walkable mask/pixel
                //      (matching Thing_CanWorkerWalkAt) before calling Thing_Spawn(0x23), preventing roof spawn/death churn.
                //      Entry: esi = &Stationbk[styleId], edi = Station*, ebp = 0 (must keep ebp == 0, edi == Station*).
                asm.Align(16);
                uint vaDeckBotSpawn = asm.Label("sim_deckbot_spawn");
                asm.B(0x66, 0x83, 0x7e, 0x0c, 0x00);             // cmp word [esi+0x0c], 0 (width)
                asm.JccAbs(0x84, 0x00430c5cu);
                asm.B(0x66, 0x83, 0x7e, 0x0e, 0x00);             // cmp word [esi+0x0e], 0 (height)
                asm.JccAbs(0x84, 0x00430c5cu);
                asm.B(0x8b, 0x56, 0x10);                         // mov edx, [esi+0x10] (iconGroup)
                asm.B(0x85, 0xd2);
                asm.JccAbs(0x84, 0x00430c5cu);
                asm.B(0x83, 0x3a, 0x00);                         // cmp dword [edx], 0 (frame0 pixels)
                asm.JccAbs(0x84, 0x00430c5cu);
                asm.B(0x6a, 0x08);                               // push 8 (up to 8 sampling attempts per slot)
                asm.Label("sim_db_try");
                asm.B(0x0f, 0xb7, 0x46, 0x0c);                   // movzx eax, word [esi+0x0c] (width)
                asm.B(0x50);
                asm.CallAbs(FnRandModNoRepeat);
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4
                asm.B(0x0f, 0xb7, 0xd8);                         // movzx ebx, ax (rX in 0..width-1)
                asm.B(0x0f, 0xb7, 0x46, 0x0e);                   // movzx eax, word [esi+0x0e] (height)
                asm.B(0x50);
                asm.CallAbs(FnRandModNoRepeat);
                asm.B(0x83, 0xc4, 0x04);                         // add esp, 4
                asm.B(0x0f, 0xb7, 0xc8);                         // movzx ecx, ax (rY in 0..height-1)
                asm.B(0x51);                                     // push ecx (save rY)
                asm.B(0x8b, 0xc1, 0x33, 0xd2);                   // mov eax, ecx; xor edx, edx
                asm.B(0xb9); asm.U32(40u);                       // mov ecx, 40
                asm.B(0xf7, 0xf1);                               // div ecx -> eax = ty
                asm.B(0x83, 0xc0, 0x07);                         // add eax, 7
                asm.B(0x6b, 0xc0, 0x0c);                         // imul eax, eax, 12
                asm.B(0x50);                                     // push eax ((ty+7)*12)
                asm.B(0x8b, 0xc3, 0x33, 0xd2);                   // mov eax, ebx; xor edx, edx
                asm.B(0xf7, 0xf1);                               // div ecx -> eax = tx
                asm.B(0x5a);                                     // pop edx ((ty+7)*12)
                asm.B(0x03, 0xd0);                               // add edx, eax
                asm.B(0x8a, 0x04, 0x16);                         // mov al, [esi+edx] (maskChar)
                asm.B(0x59);                                     // pop ecx (restore rY)
                asm.B(0x3c, 0x58); asm.Je("sim_db_next");        // 'X' -> retry
                asm.B(0x3c, 0x41); asm.Je("sim_db_next");        // 'A' -> retry
                asm.B(0x0f, 0xb7, 0x46, 0x0c);                   // movzx eax, word [esi+0x0c] (width)
                asm.B(0x0f, 0xaf, 0xc1);                         // imul eax, ecx (rY * width)
                asm.B(0x03, 0xc3);                               // add eax, ebx (rY * width + rX)
                asm.B(0x8b, 0x56, 0x10);                         // mov edx, [esi+0x10] (iconGroup)
                asm.B(0x8b, 0x12);                               // mov edx, [edx] (pixels)
                asm.B(0x66, 0x83, 0x3c, 0x42, 0x00);             // cmp word [edx+eax*2], 0
                asm.Je("sim_db_next");
                asm.B(0x5a);                                     // pop edx (pop retry counter)
                asm.B(0x0f, 0xb7, 0x46, 0x2c);                   // movzx eax, word [esi+0x2c] (centerX)
                asm.B(0x03, 0x5f, 0x14);                         // add ebx, [edi+0x14] (station->x + rX)
                asm.B(0x2b, 0xd8);                               // sub ebx, eax (worldX = station->x - centerX + rX)
                asm.B(0x0f, 0xb7, 0x46, 0x2e);                   // movzx eax, word [esi+0x2e] (centerY)
                asm.B(0x03, 0x4f, 0x18);                         // add ecx, [edi+0x18] (station->y + rY)
                asm.B(0x2b, 0xc8);                               // sub ecx, eax (worldY = station->y - centerY + rY)
                asm.B(0x8b, 0xf1);                               // mov esi, ecx (esi = worldY)
                asm.JmpAbs(0x00430be6u);                         // Base_GetCellAtWorld check + Thing_Spawn(0x23)
                asm.Label("sim_db_next");
                asm.B(0xff, 0x0c, 0x24);                         // dec dword [esp]
                asm.Jne("sim_db_try");
                asm.B(0x5a);                                     // pop edx (pop retry counter)
                asm.JmpAbs(0x00430c5cu);                         // skip slot this tick

                // 12g. SIM-12: HandleBaseCollision NULL guards after Base_GetCellAtWorld (avoid touching 0x41acdc/0x41ad5d)
                asm.Align(16);
                uint vaCollNull1 = asm.Label("sim_coll_null_1");
                asm.B(0x85, 0xc0); asm.JccAbs(0x84, 0x0041aceeu);
                asm.B(0x8b, 0x40, 0x04);
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.JmpAbs(0x0041ac84u);

                asm.Align(16);
                uint vaCollNull2 = asm.Label("sim_coll_null_2");
                asm.B(0x85, 0xc0); asm.JccAbs(0x84, 0x0041ad73u);
                asm.B(0x8b, 0x48, 0x04);
                asm.B(0x51);
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.JmpAbs(0x0041ad0au);

                // 12h. SIM-18: HandleBaseCollision do not overwrite player.aiTargetId on friendly collision
                asm.Align(16);
                uint vaCollAiAlly = asm.Label("sim_coll_ai_ally");
                asm.B(0x80, 0xb8, 0xe5, 0x0b, 0x00, 0x00, 0x02); // cmp byte [eax+0xbe5], 2 (AI player?)
                asm.JccAbs(0x85, 0x0041ae87u);
                asm.B(0x8a, 0x57, 0x12);                         // mov dl, [edi+0x12] (pvVar1.owner)
                asm.B(0x3a, 0x56, 0x12);                         // cmp dl, [esi+0x12] (other.owner)
                asm.JccAbs(0x84, 0x0041ae87u);                   // friendly -> do not set aiTargetId
                asm.JmpAbs(0x0041ae6bu);

                // 12i. SIM-27d: Station_Tick do not hijack local human player's idle units on base capture
                asm.Align(16);
                uint vaTickNoHijack = asm.Label("sim_tick_no_hijack");
                asm.B(0x88, 0x96, 0xa8, 0x01, 0x00, 0x00);       // mov [esi+0x1a8], dl
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x8a, 0x4e, 0x12);                         // mov cl, [esi+0x12]
                asm.B(0x3a, 0x48, 0x29);                         // cmp cl, [eax+0x29] (localPlayer)
                asm.Je("sim_tnh_skip");
                asm.B(0x8b, 0xce);                               // mov ecx, esi
                asm.CallAbs(FnStationAlertAllies);               // __thiscall ret 8 (cleans pushed 0, edi)
                asm.JmpAbs(0x00425e5bu);
                asm.Label("sim_tnh_skip");
                asm.B(0x83, 0xc4, 0x08);                         // clean pushed 0, edi
                asm.JmpAbs(0x00425e5bu);

                // 12j. SIM-27c: Station_Tick ID 4 reset +0x76 timer when expired
                asm.Align(16);
                uint vaId4Reset76 = asm.Label("sim_id4_reset_76");
                asm.B(0x66, 0x3b, 0x48, 0x12);                   // cmp cx, [eax+0x12]
                asm.JccAbs(0x82, 0x0042725fu);                   // jb skip
                asm.B(0x66, 0xc7, 0x46, 0x76, 0x00, 0x00);       // mov word [esi+0x76], 0
                asm.JmpAbs(0x0042724au);

                // 12k. SIM-10: strict 0 <= gx, gy < gridSize in PlusInObject & RemoveFromBaseGrid (<40px units)
                asm.Align(16);
                uint vaPlusInBounds = asm.Label("sim_plusin_bounds");
                asm.B(0x8b, 0x4c, 0x24, 0x14);                   // mov ecx, [esp+0x14] (gx)
                asm.B(0x85, 0xc9);
                asm.JccAbs(0x8c, 0x004281cdu);                   // gx < 0
                asm.B(0x8b, 0x44, 0x24, 0x28);                   // mov eax, [esp+0x28] (gridSize)
                asm.B(0x3b, 0xc8);
                asm.JccAbs(0x8d, 0x004281cdu);                   // gx >= gridSize
                asm.B(0x8b, 0x4c, 0x24, 0x1c);                   // mov ecx, [esp+0x1c] (gy)
                asm.B(0x85, 0xc9);
                asm.JccAbs(0x8c, 0x004281cdu);                   // gy < 0
                asm.B(0x3b, 0xc8);
                asm.JccAbs(0x8d, 0x004281cdu);                   // gy >= gridSize
                asm.B(0x8b, 0x4c, 0x24, 0x14);                   // restore ecx = gx for 0x427d94
                asm.JmpAbs(0x00427d94u);

                asm.Align(16);
                uint vaRemGridBounds = asm.Label("sim_remgrid_bounds");
                asm.B(0x8b, 0x44, 0x24, 0x10);                   // mov eax, [esp+0x10] (gx)
                asm.B(0x89, 0x54, 0x24, 0x2c);                   // mov [esp+0x2c], edx (h/40)
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x8c, 0x00428b61u);                   // gx < 0
                asm.B(0x3b, 0xc3);
                asm.JccAbs(0x8d, 0x00428b61u);                   // gx >= gridSize
                asm.B(0x85, 0xc9);
                asm.JccAbs(0x8c, 0x00428b61u);                   // gy < 0
                asm.B(0x3b, 0xcb);
                asm.JccAbs(0x8d, 0x00428b61u);                   // gy >= gridSize
                asm.JmpAbs(0x00428672u);

                // 12l. SIM-19: Path_StepAndCheckPassable bounds check before indexing base grid
                asm.Align(16);
                uint vaPathStepOob = asm.Label("sim_path_step_oob");
                asm.B(0x8b, 0x0f);                               // mov ecx, [edi] (nextX)
                asm.B(0x85, 0xc9);
                asm.JccAbs(0x8c, 0x0042b640u);
                asm.B(0x3b, 0xc8);
                asm.JccAbs(0x8d, 0x0042b640u);
                asm.B(0x8b, 0x16);                               // mov edx, [esi] (nextY)
                asm.B(0x85, 0xd2);
                asm.JccAbs(0x8c, 0x0042b640u);
                asm.B(0x3b, 0xd0);
                asm.JccAbs(0x8d, 0x0042b640u);
                asm.B(0x0f, 0xaf, 0xc2);                         // imul eax, edx (gridSize * nextY)
                asm.B(0x8b, 0x93, 0x70, 0x01, 0x00, 0x00);       // mov edx, [ebx+0x170]
                asm.JmpAbs(0x0042b623u);

                // 12m. SIM-26: TryBoardNearbyCarrier verify carrier.owner == unit.owner
                asm.Align(16);
                uint vaTryBoardOwn1 = asm.Label("sim_tryboard_own1");
                asm.B(0x8b, 0x52, 0x04);                         // mov edx, [edx+4]
                asm.B(0x84, 0x5c, 0xca, 0x08);                   // test [edx+ecx*8+8], bl (0x20)
                asm.JccAbs(0x84, 0x0042da5eu);
                asm.B(0x8a, 0x50, 0x12);                         // mov dl, [eax+0x12] (carrier.owner)
                asm.B(0x3a, 0x57, 0x12);                         // cmp dl, [edi+0x12] (unit.owner)
                asm.JccAbs(0x85, 0x0042da5eu);
                asm.JmpAbs(0x0042da51u);

                asm.Align(16);
                uint vaTryBoardOwn2 = asm.Label("sim_tryboard_own2");
                asm.B(0x8b, 0x52, 0x04);                         // mov edx, [edx+4]
                asm.B(0x84, 0x5c, 0xca, 0x08);                   // test [edx+ecx*8+8], bl (0x20)
                asm.JccAbs(0x84, 0x0042dac6u);
                asm.B(0x8a, 0x50, 0x12);                         // mov dl, [eax+0x12]
                asm.B(0x3a, 0x57, 0x12);                         // cmp dl, [edi+0x12]
                asm.JccAbs(0x84, 0x0042dae7u);
                asm.JmpAbs(0x0042dac6u);

                // 12n. SIM-25: Station_RunFactory refund & restore queue count if SpawnConstructingStation returns NULL
                asm.Align(16);
                uint vaFactorySpawn = asm.Label("sim_factory_spawn");
                asm.CallAbs(FnStationSpawnConstructing);
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x85, 0x0042e3a6u);
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x55);                                     // push ebp (styleId)
                asm.B(0x56);                                     // push esi (factory)
                asm.CallAbs(FnStationRefundBuildCost);           // __thiscall ret 8
                asm.B(0xa1); asm.U32(GMainGame);
                asm.B(0x0f, 0xb6, 0x4e, 0x12);                   // movzx ecx, byte [esi+0x12]
                asm.B(0x69, 0xc9, 0xd8, 0x02, 0x00, 0x00);       // imul ecx, ecx, 0x2d8
                asm.B(0x8b, 0xd5);                               // mov edx, ebp
                asm.B(0x81, 0xe2); asm.U32(0xffffu);
                asm.B(0x01, 0xc8);                               // add eax, ecx (g_MainGame + owner*0x2d8)
                asm.B(0xfe, 0x84, 0x10, 0xf0, 0x0b, 0x00, 0x00); // inc byte [eax+edx+0xbf0] (restore queue count)
                asm.JmpAbs(0x0042e3f8u);

                uint vaGroundAttack = EmitGroundAttack(asm);

                // 12o. SIM-14: Station_SetAttackOrder copy fresh param_2/param_3 instead of stale +0x68/+0x6c
                asm.Align(16);
                uint vaAtkStaleXy = asm.Label("sim_atk_stale_xy");
                asm.B(0x8b, 0x44, 0x24, 0x18);                   // mov eax, [esp+0x18] (param_2)
                asm.B(0x8b, 0x4c, 0x24, 0x1c);                   // mov ecx, [esp+0x1c] (param_3)
                asm.B(0x89, 0x46, 0x20);                         // mov [esi+0x20], eax
                asm.B(0x89, 0x4e, 0x24);                         // mov [esi+0x24], ecx
                asm.JmpAbs(0x0042fb2au);

                // 12p. SIM-05: Station_FlushUnitQueue refund & exit loop when Base_FindFreeSlotNear returns 0
                asm.Align(16);
                uint vaFlushQRefund = asm.Label("sim_flushq_refund");
                asm.B(0x84, 0xc0);
                asm.JccAbs(0x85, 0x0042fccbu);
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x53);                                     // push ebx (styleId)
                asm.B(0x56);                                     // push esi (this)
                asm.CallAbs(FnStationRefundBuildCost);           // __thiscall ret 8
                asm.JmpAbs(0x0042fea7u);                         // epilogue

                // 12q. SIM-06: Station_FireWeapon check player.sm >= 500 BEFORE zeroing torpedo launcher power
                asm.Align(16);
                uint vaTorpCheckSm = asm.Label("sim_torp_check_sm");
                asm.B(0x8b, 0x44, 0xd1, 0x08);                   // mov eax, [ecx+edx*8+8] (flags2)
                asm.B(0xf6, 0xc4, 0x20);                         // test ah, 0x20 (flags2 & 0x2000)
                asm.JccAbs(0x84, 0x00430018u);                   // normal weapon -> dec power
                asm.B(0x83, 0xbe, 0x44, 0x01, 0x00, 0x00, 0x2e); // cmp dword [esi+0x144], 0x2e
                asm.Jne("sim_tcs_zero");
                asm.B(0x0f, 0xb6, 0x46, 0x12);                   // movzx eax, byte [esi+0x12]
                asm.B(0x69, 0xc0, 0xd8, 0x02, 0x00, 0x00);       // imul eax, eax, 0x2d8
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);           // mov ecx, [g_MainGame] (expected by 0x0043011b)
                asm.B(0x01, 0xc8);                               // add eax, ecx (g_MainGame + owner*0x2d8)
                asm.B(0x81, 0xb8, 0xe8, 0x0b, 0x00, 0x00); asm.U32(500u); // cmp dword [eax+0xbe8], 500
                asm.Jge("sim_tcs_zero");
                asm.JmpAbs(0x0043011bu);
                asm.Label("sim_tcs_zero");
                asm.B(0xc7, 0x46, 0x58, 0x00, 0x00, 0x00, 0x00); // mov dword [esi+0x58], 0
                asm.JmpAbs(0x0043001bu);

                // 12r. SIM-27f: Station_TransferBaseOwnership also transfer mounted turrets (flags1 & 0x00400001)
                asm.Align(16);
                uint vaXferTurrets = asm.Label("sim_xfer_turrets");
                asm.B(0xf7, 0x44, 0x0a, 0x04); asm.U32(0x00400001u); // test dword [edx+ecx+4], 0x00400001
                asm.JccAbs(0x84, 0x00430983u);
                asm.JmpAbs(0x00430925u);

                // 12s. SIM-26: Station_BoardCarrier undo false unitLosses increment while keeping opcode 0x09 sync
                asm.Align(16);
                uint vaBoardNoLoss = asm.Label("sim_board_no_loss");
                asm.B(0x33, 0xc0);                               // xor eax, eax
                asm.B(0x80, 0x7d, 0x00, 0x00);                   // cmp byte [ebp], 0
                asm.Je("sim_bnl_call");
                asm.B(0x8b, 0x0d); asm.U32(GStationMgr);
                asm.B(0x8b, 0x49, 0x04);                         // mov ecx, [ecx+4]
                asm.B(0x0f, 0xb6, 0x55, 0x10);                   // movzx edx, byte [ebp+0x10]
                asm.B(0x69, 0xd2, 0xe8, 0x00, 0x00, 0x00);       // imul edx, edx, 0xe8
                asm.B(0xf6, 0x44, 0x11, 0x04, 0x01);             // test byte [ecx+edx+4], 1 (IS_BUILDING)
                asm.Jne("sim_bnl_call");
                asm.B(0x0f, 0xb6, 0x45, 0x12);                   // movzx eax, byte [ebp+0x12]
                asm.B(0x40);                                     // inc eax (owner+1)
                asm.Label("sim_bnl_call");
                asm.B(0x50);                                     // push eax
                asm.B(0x8b, 0xcd);                               // mov ecx, ebp
                asm.CallAbs(FnStationDestroyAndUnlink);
                asm.B(0x58);                                     // pop eax
                asm.B(0x85, 0xc0); asm.Je("sim_bnl_done");
                asm.B(0x48);                                     // dec eax (owner)
                asm.B(0x83, 0xf8, 0x08); asm.Jae("sim_bnl_done");
                asm.B(0x69, 0xc0, 0xd8, 0x02, 0x00, 0x00);       // imul eax, eax, 0x2d8
                asm.B(0x8b, 0x0d); asm.U32(GMainGame);
                asm.B(0x83, 0xbc, 0x01, 0x14, 0x0e, 0x00, 0x00, 0x00); // cmp dword [ecx+eax+0xe14], 0
                asm.Jle("sim_bnl_done");
                asm.B(0xff, 0x8c, 0x01, 0x14, 0x0e, 0x00, 0x00); // dec dword [ecx+eax+0xe14]
                asm.Label("sim_bnl_done");
                asm.JmpAbs(0x00431433u);

                // 12t. SIM-26: Station_UnloadCargoSlot guard Base_GetCellAtWorld NULL
                asm.Align(16);
                uint vaUnloadNull = asm.Label("sim_unload_null");
                asm.B(0x85, 0xc0);
                asm.JccAbs(0x84, 0x0043179bu);
                asm.B(0x8b, 0x50, 0x04);                         // mov edx, [eax+4]
                asm.B(0x33, 0xc9);                               // xor ecx, ecx
                asm.B(0x66, 0x8b, 0x4e, 0x02);                   // mov cx, [esi+2]
                asm.JmpAbs(0x0043155fu);

                patchJobs.Add(delegate
                {
                    int ok = 0;
                    if (VerifyAndWrite(GetSig("sim_coll_null_1"),    MakeJmpPatch(0x0041ac7bu, vaCollNull1, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_coll_null_2"),    MakeJmpPatch(0x0041ad00u, vaCollNull2, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_coll_ai_ally"),   MakeJmpPatch(0x0041ae62u, vaCollAiAlly, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_center_group"),   MakeJmpPatch(0x0041e13bu, vaCenterGrp, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_style_rect"),     MakeJmpPatch(0x0041faf6u, vaStyleRect, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_tick_no_hijack"), MakeJmpPatch(0x00425e50u, vaTickNoHijack, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_id4_reset_76"),   MakeJmpPatch(0x00427244u, vaId4Reset76, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_plusin_bounds"),  MakeJmpPatch(0x00427d88u, vaPlusInBounds, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_remgrid_bounds"), MakeJmpPatch(0x00428662u, vaRemGridBounds, 16), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_remgrid_area"),   new byte[] { 0x7f, 0x0a }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_energy_dirty"),   new byte[] { 0x8d, 0x57, 0x14, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_path_step_oob"),  MakeJmpPatch(0x0042b618u, vaPathStepOob, 11), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_path_reclock"),   MakeJmpPatch(0x0042ba3du, vaPathRec, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_path_zero_len"),  MakeJmpPatch(0x0042bdadu, vaPathZero, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_mb_skip_dying"),  new byte[] { 0x0f, 0x85, 0xe5, 0x00, 0x00, 0x00 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_mb_prop_zero"),   new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_dogfight_alt"),   MakeJmpPatch(0x0042d963u, vaDogfight, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_tryboard_own1"),  MakeJmpPatch(0x0042da48u, vaTryBoardOwn1, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_tryboard_own2"),  MakeJmpPatch(0x0042dabdu, vaTryBoardOwn2, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_factory_spawn"),  MakeJmpPatch(0x0042e3a1u, vaFactorySpawn, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_forlorn_sym_x"),  new byte[] { 0x0f, 0x8e, 0x03, 0xff, 0xff, 0xff }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_forlorn_sym_y"),  new byte[] { 0x0f, 0x8e, 0xe1, 0xfe, 0xff, 0xff }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_btype_sym_x"),    new byte[] { 0x0f, 0x8e, 0x02, 0xff, 0xff, 0xff }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_btype_sym_y"),    new byte[] { 0x0f, 0x8e, 0xe0, 0xfe, 0xff, 0xff }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_mineboat_clamp"), MakeTurnClamp(GetSig("sim_mineboat_clamp"), vaMineClamp), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_carrier_clamp"), MakeTurnClamp(GetSig("sim_carrier_clamp"), vaCarrierClamp), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_atk_stale_xy"),   MakeJmpPatch(0x0042fb16u, vaAtkStaleXy, 12), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_atk_ground"),     MakeJmpPatch(0x0042d165u, vaGroundAttack, 10), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_flushq_refund"),  MakeJmpPatch(0x0042fcc3u, vaFlushQRefund, 8), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_torp_check_sm"),  MakeJmpPatch(0x00430006u, vaTorpCheckSm, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_xfer_turrets"),   MakeJmpPatch(0x0043091eu, vaXferTurrets, 7), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_deckbot_spawn"),  MakeJmpPatch(0x00430b86u, vaDeckBotSpawn, 6), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_board_no_loss"),  MakeJmpPatch(0x0043142eu, vaBoardNoLoss, 5), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_unload_null"),    MakeJmpPatch(0x00431556u, vaUnloadNull, 9), log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_dmg_fld1"),       new byte[] { 0xd9, 0xe8, 0x90, 0x90 }, log)) ok++;
                    if (VerifyAndWrite(GetSig("sim_blast_flame"),    new byte[] { 0x6a, 0x03, 0xe8, 0x00, 0x32, 0x00, 0x00 }, log)) ok++;
                    if (ok == 36) applied.Add("fix_sim_minor(36/36)");
                    else log("WARN: fix_sim_minor partial=" + ok + "/36");
                });
            }
        }
    }
}
