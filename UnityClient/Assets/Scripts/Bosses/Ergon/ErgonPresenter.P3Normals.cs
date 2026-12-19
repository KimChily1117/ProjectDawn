using ProjectDawn.Combat;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 p3 B2 -- 은자 에르곤 극 3페이즈 normal attacks, slots 0..12 (client side of RaidSimulation.ErgonP3NormalsA / B + Common).
        //  Read from the sim only: the boss action + its clock (ErgonAction / ErgonActionSeconds) and the ErgonObj rows (kinds 202..209,
        //  220..238, 260..283). Drawn on the presenter slots through ErgonPresenter.P3.cs: P3Ground -> P3NormalGround (BOTTOM: floor
        //  circles / lines, floor warnings, the act effects marked BOTTOM), P3Cover -> P3NormalCover (NORMAL: bullets, avatars, drones,
        //  lasers, staffs, meteors, the boss's act effects). Pictures = the composed original clips of Tools/ImportErgonLayers.py --group p3
        //  ('ergon3_a_*' act / ANI effects, 'ergon3_po_<folder>_<action>' passive-object actions), each guarded by A.fx.ContainsKey;
        //  SIMPLE WARNINGs through the shared original-layer drawer (RaidDemoApp.SimpleWarning.cs, FOA_RED tone like ErgonPresenter.Objects).
        //  Sources: Research/ergon-extreme-20261211/p3/sec-A3a-normals-0-6.md, sec-A3b-normals-7-12.md, dump/boss-acts-annotated.txt
        //  ([CREATE ANIMATION OBJECT] ANIMATION FILE / POS / DRAW LAYER per trigger), dump/objects-annotated.txt (object acts, SCALE / ROTATE).
        //  Conventions: POS `TARGET` x y z = boss + (x mirrored by ErgonFacing, map y + y, height z); angles = the data's degrees (0 = +x
        //  mirrored by the row's direction, positive = up the screen), turned on screen with RotateLocal(-angle * facing).
        //  Not drawn (listed in the B2 report): the drone Current_Angle turn (not in the rows), object-made
        //  animation objects without timing in the rows (alterego appear / particles, bullet tails, laser warning, area_bottom).
        internal sealed partial class ErgonPresenter
        {
            // ---------------- act effects table ----------------
            struct P3ActFx
            {
                public int Act, Frame, UntilFrame;
                public float Plus, UntilPlus, X, Y, Z, LoopFrom, LoopTotal;
                public string Id;
                public bool Bottom;
            }

            const string P3A = "ergon3_a_attack_", P3D = "ergon3_a_dash_effect_", P3C = "ergon3_a_casting_effect_";
            const string P3TpS = P3D + "teleportstart_00", P3TpE = P3D + "teleportend_00";

            static P3ActFx Fx(int act, int frame, float plus, string id, float x, float y, float z, bool bottom = false)
            {
                return new P3ActFx { Act = act, Frame = frame, Plus = plus, Id = id, X = x, Y = y, Z = z, Bottom = bottom, UntilFrame = -1 };
            }

            // castingauraglow_00.ani: delays 200 48x40, inner loop (1, 40, 1000) until DELETE ANIMATION OBJECT
            static P3ActFx Glow(int act, int frame, float plus, string id, float x, float y, float z, int untilFrame, float untilPlus)
            {
                var e = Fx(act, frame, plus, id, x, y, z);
                e.UntilFrame = untilFrame;
                e.UntilPlus = untilPlus;
                e.LoopFrom = 200f;
                e.LoopTotal = 2120f;
                return e;
            }

            // dump/boss-acts-annotated.txt, per action: [FRAME] n / CHECK TIME (+ ms) -> [ANIMATION FILE] [POS] TARGET x y z [DRAW LAYER]
            static readonly P3ActFx[] P3ActTable =
            {
                // A0 attack_0_00: f0 TimeBulletCasting_03; T4 CHECK TIME 1000 (on at f0) _26 NORMAL + _Back BOTTOM
                Fx(ErgonP3Rules.NaA0, 0, 0, P3A + "0_effect_timebulletcasting_03", 0, 1, 0),
                Fx(ErgonP3Rules.NaA0, 0, 1000, P3A + "0_effect_timebulletcasting_26", 0, 1, 0),
                Fx(ErgonP3Rules.NaA0, 0, 1000, P3A + "0_effect_timebulletcasting_back", 0, 1, 0, true),
                // E0 attack_0_01: f2 TeleportEnd, f4 NormalAtt1St_00, f9 TeleportStart (custom 1)
                Fx(ErgonP3Rules.NaE0, 2, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaE0, 4, 0, P3A + "0_effect_normalatt1st_00", 0, 1, 0),
                Fx(ErgonP3Rules.NaE0, 9, 0, P3TpS, 0, 1, 0),
                // E1 attack_0_02: f2 TeleportEnd, f6 NormalAtt2St_00
                Fx(ErgonP3Rules.NaE1, 2, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaE1, 6, 0, P3A + "0_effect_normalatt2st_00", 0, 1, 0),
                // E65 attack_0_03: f0 TeleportStart, f1 TeleportEnd
                Fx(ErgonP3Rules.NaE65, 0, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.NaE65, 1, 0, P3TpE, 0, 1, 0),
                // A1 attack_1_00: f0 CastingAuraGlow_00 (-5, 1, 120) until f3; f3 GlowEnd + TeleportStart; f5 TeleportEnd
                Glow(ErgonP3Rules.NaA1, 0, 0, P3A + "1_effect_castingauraglow_00", -5, 1, 120, 3, 0),
                Fx(ErgonP3Rules.NaA1, 3, 0, P3A + "1_effect_castingauraglowend_00", -5, 1, 120),
                Fx(ErgonP3Rules.NaA1, 3, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.NaA1, 5, 0, P3TpE, 0, 1, 0),
                // A2 attack_2_00: f0 TeleportStart, f1 TeleportEnd, f8 Start_Effect_00 (0 0 0), f12 Casting_03, f12 + 1000 _26 + _Back BOTTOM
                Fx(ErgonP3Rules.NaA2, 0, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.NaA2, 1, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaA2, 8, 0, P3A + "2_effect_start_effect_00", 0, 0, 0),
                Fx(ErgonP3Rules.NaA2, 12, 0, P3A + "2_effect_timebulletcasting_03", 0, 1, 0),
                Fx(ErgonP3Rules.NaA2, 12, 1000, P3A + "2_effect_timebulletcasting_26", 0, 1, 0),
                Fx(ErgonP3Rules.NaA2, 12, 1000, P3A + "2_effect_timebulletcasting_back", 0, 1, 0, true),
                // E4 attack_2_01: f9 NormalAtt1St_00
                Fx(ErgonP3Rules.NaE4, 9, 0, P3A + "2_effect_normalatt1st_00", 0, 1, 0),
                // A3 attack_3_00: f2 TeleportStart (0 0 0), f5 TeleportEnd (0 0 0), f9 Casting_03
                Fx(ErgonP3Rules.NaA3, 2, 0, P3TpS, 0, 0, 0),
                Fx(ErgonP3Rules.NaA3, 5, 0, P3TpE, 0, 0, 0),
                Fx(ErgonP3Rules.NaA3, 9, 0, P3A + "3_effect_timebulletcasting_03", 0, 1, 0),
                // E5 attack_3_01: ON SET _26 (0 1 0) + _Back (0 0 0) BOTTOM
                Fx(ErgonP3Rules.NaE5, 0, 0, P3A + "3_effect_timebulletcasting_26", 0, 1, 0),
                Fx(ErgonP3Rules.NaE5, 0, 0, P3A + "3_effect_timebulletcasting_back", 0, 0, 0, true),
                // E6 attack_3_02: f1 Casting_03 (-85, 1, -100); f3 _26 (50, 1, -100) + Casting001_04
                Fx(ErgonP3Rules.NaE6, 1, 0, P3A + "3_effect_timebulletcasting_03", -85, 1, -100),
                Fx(ErgonP3Rules.NaE6, 3, 0, P3A + "3_effect_timebulletcasting_26", 50, 1, -100),
                Fx(ErgonP3Rules.NaE6, 3, 0, P3A + "3_effect_casting001_04", 0, 1, 0),
                // A4 attack_4_00: f1 TeleportStart, f3 TeleportEnd, f4 Casting002_05, f5 Area_Start_00, f14 Attack_1 glow until +5000, GlowEnd
                Fx(ErgonP3Rules.NaA4, 1, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.NaA4, 3, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaA4, 4, 0, P3A + "4_effect_casting002_05", 0, 1, 0),
                Fx(ErgonP3Rules.NaA4, 5, 0, P3A + "4_effect_area_start_00", 0, 1, 0),
                Glow(ErgonP3Rules.NaA4, 14, 0, P3A + "1_effect_castingauraglow_00", -5, 1, 120, 14, 5000),
                Fx(ErgonP3Rules.NaA4, 14, 5000, P3A + "1_effect_castingauraglowend_00", -5, 1, 120),
                // E7 attack_4_01: f0 Casting001_06, f2 _26 + _Back (0 0 0) BOTTOM
                Fx(ErgonP3Rules.NaE7, 0, 0, P3A + "4_effect_casting001_06", 0, 1, 0),
                Fx(ErgonP3Rules.NaE7, 2, 0, P3A + "4_effect_timebulletcasting_26", 0, 1, 0),
                Fx(ErgonP3Rules.NaE7, 2, 0, P3A + "4_effect_timebulletcasting_back", 0, 0, 0, true),
                // E68 attack_4_02: f2 TeleportStart (0 0 0), f6 TeleportEnd, f11 2DLaunchSphereEx_00 BOTTOM (0 0 0) + _05 NORMAL
                Fx(ErgonP3Rules.NaE68, 2, 0, P3TpS, 0, 0, 0),
                Fx(ErgonP3Rules.NaE68, 6, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaE68, 11, 0, P3A + "4_effect_2dlaunchsphereex_00", 0, 0, 0, true),
                Fx(ErgonP3Rules.NaE68, 11, 0, P3A + "4_effect_2dlaunchsphereex_05", 0, 1, 0),
                // A5 attack_5_00: f6 TeleportStart, f8 TeleportEnd + Casting001_03, f10 Casting001_04
                Fx(ErgonP3Rules.NaA5, 6, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.NaA5, 8, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaA5, 8, 0, P3A + "5_effect_casting001_03", 0, 1, 0),
                Fx(ErgonP3Rules.NaA5, 10, 0, P3A + "5_effect_casting001_04", 0, 1, 0),
                // E8 attack_5_01: f0 TeleportStart, f1 TeleportEnd, f3 Casting002_05, f12 Attack_11 Start_Effect_00 BOTTOM
                Fx(ErgonP3Rules.NaE8, 0, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.NaE8, 1, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.NaE8, 3, 0, P3A + "5_effect_casting002_05", 0, 1, 0),
                Fx(ErgonP3Rules.NaE8, 12, 0, P3A + "11_effect_start_effect_00", 0, 1, 0, true),
                // A6 attack_6_00: f3 NormalAtt2St_00, f9 glow (50, 1, 250) until f11, f11 GlowEnd
                Fx(ErgonP3Rules.NaA6, 3, 0, P3A + "6_effect_normalatt2st_00", 0, 1, 0),
                Glow(ErgonP3Rules.NaA6, 9, 0, P3A + "6_effect_castingauraglow_00", 50, 1, 250, 11, 0),
                Fx(ErgonP3Rules.NaA6, 11, 0, P3A + "6_effect_castingauraglowend_00", 50, 1, 250),
                // E19 attack_6_01: f1 DELAY 2500 Casting_03; f1 DELAY 4000 _26 + _Back (0 0 0) BOTTOM
                Fx(ErgonP3Rules.NaE19, 1, 2500, P3A + "6_effect_timebulletcasting_03", 0, 1, 0),
                Fx(ErgonP3Rules.NaE19, 1, 4000, P3A + "6_effect_timebulletcasting_26", 0, 1, 0),
                Fx(ErgonP3Rules.NaE19, 1, 4000, P3A + "6_effect_timebulletcasting_back", 0, 0, 0, true),
                // E20 attack_6_02: f4 NormalAtt1St_00
                Fx(ErgonP3Rules.NaE20, 4, 0, P3A + "6_effect_normalatt1st_00", 0, 1, 0),
                // A7 attack_7_00: f4 Start_Effect_00 (0 0 0) BOTTOM
                Fx(ErgonP3Rules.Act7_00, 4, 0, P3A + "7_effect_start_effect_00", 0, 0, 0, true),
                // A8 attack_8_00: f1 TeleportStart (0 0 0), f8 TeleportEnd (0 0 0), f23 AlterEgoCreate_02 (0, 1, 80)
                Fx(ErgonP3Rules.Act8_00, 1, 0, P3TpS, 0, 0, 0),
                Fx(ErgonP3Rules.Act8_00, 8, 0, P3TpE, 0, 0, 0),
                Fx(ErgonP3Rules.Act8_00, 23, 0, P3A + "8_effect_alteregocreate_02", 0, 1, 80),
                // E34 attack_8_04: f0 AlterEgoCreate_02 (0, 1, 80), f5 Start_Effect_00 BOTTOM
                Fx(ErgonP3Rules.Act8_04, 0, 0, P3A + "8_effect_alteregocreate_02", 0, 1, 80),
                Fx(ErgonP3Rules.Act8_04, 5, 0, P3A + "8_effect_start_effect_00", 0, 1, 0, true),
                // A9 attack_9_00: f0 Casting_03, f1 (LIMIT 1) _26 + _Back BOTTOM
                Fx(ErgonP3Rules.Act9_00, 0, 0, P3A + "9_effect_timebulletcasting_03", 0, 1, 0),
                Fx(ErgonP3Rules.Act9_00, 1, 0, P3A + "9_effect_timebulletcasting_26", 0, 1, 0),
                Fx(ErgonP3Rules.Act9_00, 1, 0, P3A + "9_effect_timebulletcasting_back", 0, 1, 0, true),
                // E30 attack_9_02: f1 TeleportStart, f4 TeleportEnd, f10 Casting002_05, f21 glow (0, 1, 120) until f29, f29 GlowEnd
                Fx(ErgonP3Rules.Act9_02, 1, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.Act9_02, 4, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.Act9_02, 10, 0, P3A + "9_effect_casting002_05", 0, 1, 0),
                Glow(ErgonP3Rules.Act9_02, 21, 0, P3A + "9_effect_castingauraglow_00", 0, 1, 120, 29, 0),
                Fx(ErgonP3Rules.Act9_02, 29, 0, P3A + "9_effect_castingauraglowend_00", 0, 1, 120),
                // A10 attack_10_00: f2 TeleportStart (0 0 0), f5 TeleportEnd (0 0 0)
                Fx(ErgonP3Rules.Act10_00, 2, 0, P3TpS, 0, 0, 0),
                Fx(ErgonP3Rules.Act10_00, 5, 0, P3TpE, 0, 0, 0),
                // E37 attack_10_01: f7 turns T3 / T4 on: CHECK TIME 1000 Casting_Pre_00, CHECK TIME 2000 _26 + _Back BOTTOM (all 0 0 0)
                Fx(ErgonP3Rules.Act10_01, 7, 1000, P3C + "casting_pre_00", 0, 0, 0),
                Fx(ErgonP3Rules.Act10_01, 7, 2000, P3C + "timebulletcasting_26", 0, 0, 0),
                Fx(ErgonP3Rules.Act10_01, 7, 2000, P3C + "timebulletcasting_back", 0, 0, 0, true),
                // E38 attack_10_02: f7 NormalAtt2St_00 (0 0 0)
                Fx(ErgonP3Rules.Act10_02, 7, 0, P3A + "10_effect_normalatt2st_00", 0, 0, 0),
                // A11 attack_11_00: f3 Start_Effect_00 BOTTOM
                Fx(ErgonP3Rules.Act11_00, 3, 0, P3A + "11_effect_start_effect_00", 0, 1, 0, true),
                // E28 attack_11_01: f2 TeleportStart, f3 TeleportEnd, f4 Attack_11_Effect_00
                Fx(ErgonP3Rules.Act11_01, 2, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.Act11_01, 3, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.Act11_01, 4, 0, P3A + "11_effect_attack_11_effect_00", 0, 1, 0),
                // A12 attack_12_00: f1 glow (-60, 1, 110) until f2, f2 CastingAuraGlow_End_00
                Glow(ErgonP3Rules.Act12_00, 1, 0, P3A + "12_effect_castingauraglow_00", -60, 1, 110, 2, 0),
                Fx(ErgonP3Rules.Act12_00, 2, 0, P3A + "12_effect_castingauraglow_end_00", -60, 1, 110),
                // E36 attack_12_02: ON SET TeleportStart, f1 TeleportEnd, f3 MagicSword_Pre_0, f4 MagicSword_Back (0, -1, 0) / _Bottom_00 / _Front_00
                Fx(ErgonP3Rules.Act12_02, 0, 0, P3TpS, 0, 1, 0),
                Fx(ErgonP3Rules.Act12_02, 1, 0, P3TpE, 0, 1, 0),
                Fx(ErgonP3Rules.Act12_02, 3, 0, P3A + "12_effect_magicsword_pre_0", 0, 1, 0),
                Fx(ErgonP3Rules.Act12_02, 4, 0, P3A + "12_effect_magicsword_back", 0, -1, 0),
                Fx(ErgonP3Rules.Act12_02, 4, 0, P3A + "12_effect_magicsword_bottom_00", 0, 1, 0),
                Fx(ErgonP3Rules.Act12_02, 4, 0, P3A + "12_effect_magicsword_front_00", 0, 1, 0),
            };

            // Existing P3 action metadata. Signed interval: negative means CHECK TIME EX IMMEDIATE,
            // positive CHECK TIME, zero FRAME SET. Source: p3_index.createdAnimations + boss-acts-annotated.
            readonly struct DashCue
            {
                public readonly int First, Last, Period, Y;
                public readonly string Clip;
                public DashCue(int first, int last, int period, int y, string clip)
                {
                    First = first; Last = last; Period = period; Y = y; Clip = clip;
                }
            }
            static readonly System.Collections.Generic.Dictionary<string, DashCue> P3DashCues =
                new System.Collections.Generic.Dictionary<string, DashCue>
            {
                { "ergon3_attack_0_01", new DashCue(0, 0, 50, 1, P3D + "dash_effect_body") },
                { "ergon3_attack_0_02", new DashCue(0, 0, 50, 1, P3D + "dash_effect_body") },
                { "ergon3_attack_0_03", new DashCue(0, 0, 100, 1, P3D + "backdash_effect_body") },
                { "ergon3_attack_10_00", new DashCue(4, 4, 100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_11_01", new DashCue(2, 2, 50, 1, P3D + "attack_11_dash_effect_body") },
                { "ergon3_attack_12_02", new DashCue(0, 0, 100, 1, P3D + "attack_12_dash_effect_body") },
                { "ergon3_attack_1_00", new DashCue(4, 4, 100, 1, P3D + "dash_effect_body") },
                { "ergon3_attack_2_00", new DashCue(0, 0, 100, 1, P3D + "dash_effect_body") },
                { "ergon3_attack_3_00", new DashCue(4, 4, -150, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_4_00", new DashCue(2, 2, 100, 1, P3D + "dash_effect_body") },
                { "ergon3_attack_5_00", new DashCue(6, 6, 100, 1, P3D + "dash_effect_body") },
                { "ergon3_attack_5_01", new DashCue(0, 0, 100, 1, P3D + "backdash_effect_body") },
                { "ergon3_attack_8_00", new DashCue(2, 8, 0, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_9_02", new DashCue(3, 3, 100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_0_00", new DashCue(3, 3, -150, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_0_04", new DashCue(3, 3, -150, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_0_05", new DashCue(5, 5, 200, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_1_00", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_1_01", new DashCue(10, 10, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_2_00", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_3_00", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_4_01", new DashCue(3, 3, 200, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_4_02", new DashCue(9, 14, 0, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_4_03", new DashCue(3, 3, 200, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_5_00", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_5_04", new DashCue(4, 4, 100, -1, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_6_00", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_6_03", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_6_05", new DashCue(3, 3, -100, 0, P3D + "dash_effect_body") },
                { "ergon3_attack_ex_6_07", new DashCue(6, 6, -100, 0, P3D + "dash_effect_body") },
            };

            struct TrailSample
            {
                public string Clip;
                public float X, Y, Born;
                public int Dir;
            }
            // PROJECT RULE: 16 samples cover the longest 400ms sheet at the shortest 50ms interval.
            // Keep the first observed position per interval. Don't invent historical positions on a late join.
            readonly TrailSample[] trail = new TrailSample[16];
            int trailNext, trailSeq = -1, trailCue = -1, trailTick = -1;
            void P3DashTrail(RaidSimulation sim, float ex)
            {
                if (trailTick > sim.TickIndex)
                {
                    System.Array.Clear(trail, 0, trail.Length);
                    trailSeq = -1;
                }
                trailTick = sim.TickIndex;
                float now = sim.TickIndex / 60f + ex;
                int act = sim.ErgonAction;
                var def = ErgonRules.Get(act);
                if (def?.Clip != null && P3DashCues.TryGetValue(def.Clip, out var cue) && cue.Last < def.Start.Length)
                {
                    if (trailSeq != sim.Boss.ActionSequence)
                    {
                        trailSeq = sim.Boss.ActionSequence;
                        trailCue = -1;
                    }
                    float ms = P3ActMs(sim, act);
                    float elapsed = ms - def.Start[cue.First];
                    if (elapsed >= 0 && (cue.Last + 1 >= def.Start.Length || ms < def.Start[cue.Last + 1]))
                    {
                        int slot = cue.First;
                        if (cue.Period != 0)
                            slot = Mathf.FloorToInt(elapsed / Mathf.Abs(cue.Period)) - (cue.Period > 0 ? 1 : 0);
                        else while (slot < cue.Last && ms >= def.Start[slot + 1]) slot++;
                        if (slot > trailCue)
                        {
                            var at = RaidSimulation.ErgonPx(sim.Boss.Position);
                            trail[trailNext] = new TrailSample { Clip = cue.Clip, X = at.x, Y = at.y + cue.Y, Born = now, Dir = sim.ErgonFacing };
                            trailNext = (trailNext + 1) % trail.Length;
                            trailCue = slot;
                        }
                    }
                }
                for (int i = 0; i < trail.Length; i++)
                {
                    var sample = trail[(trailNext + i) % trail.Length];
                    if (sample.Clip != null && now - sample.Born < .4f)
                        P3Fx(sample.Clip, (now - sample.Born) * 1000f, P3At(sample.X, sample.Y), sample.Dir);
                }
            }

            static bool P3IsNormalAct(int act) => act >= ErgonP3Rules.NaA0 && act <= ErgonP3Rules.NaA0 + 12 || act >= ErgonP3Rules.NaE0 && act < ErgonP3Rules.NaE0 + 100;

            void P3ActFxPass(RaidSimulation sim, bool bottom)
            {
                int act = sim.ErgonAction;

                var def = ErgonRules.Get(act);
                bool special = def != null && def.Clip != null && def.Clip.StartsWith("ergon3_attack_ex_", System.StringComparison.Ordinal);
                if (!special && !P3IsNormalAct(act)) return;
                var table = special ? P3ExActTable : P3ActTable;

                float ms = P3ActMs(sim, act);
                var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                int dir = sim.ErgonFacing;

                for (int n = 0; n < table.Length; n++)
                {
                    if (table[n].Act != act || table[n].Bottom != bottom)
                    {
                        continue;
                    }

                    var e = table[n];
                    float t = ms - P3Frame(act, e.Frame) - e.Plus;

                    if (t < 0f || e.UntilFrame >= 0 && ms >= P3Frame(act, e.UntilFrame) + e.UntilPlus)
                    {
                        continue;
                    }

                    if (e.LoopTotal > 0f)
                    {
                        t = P3Wrap(t, e.LoopTotal, e.LoopFrom);
                    }

                    P3Fx(e.Id, t, P3At(b.x + e.X * dir, b.y + e.Y, e.Z), dir);
                }

                // E32 attack_8_02 f3: Attack_8/Effect/Casting001_06 (0, 1, 80) DIRECTION RIGHT, ROTATE BY DEGREE o:Attack_8_Angle
                if (!bottom && act == ErgonP3Rules.Act8_02 && sim.ErgonP2Var != null)
                {
                    float a = sim.ErgonP2Var[ErgonP3Rules.PB8Angle] / 100f;
                    P3Rot(P3A + "8_effect_casting001_06", ms - P3Frame(act, 3), P3At(b.x, b.y + 1, 80), 1, false, a);
                }
            }

            // ---------------- helpers ----------------
            // an ANI with an inner loop (from .. total) repeated until its object goes: play once, then wrap inside the loop section
            static float P3Wrap(float ms, float total, float from) => ms < total ? ms : from + (ms - from) % Mathf.Max(1f, total - from);

            // ms in the row's current action: Cnt = the tick it started (0 = never changed: since birth)
            float P3RowMs(RaidSimulation sim, int i, float ex)
            {
                int c = sim.ErgonObjField(i, ErgonObjRules.Cnt);
                return (c != 0 ? (sim.TickIndex - c) * 1000f / 60f : sim.ErgonObjMs(i)) + ex * 1000f;
            }

            bool P3Nx(string id, float ms, Vector2 at, int facing, bool loop, float scale)
            {
                return P3Composite(id, ms, at, facing, loop, scale);
            }

            // The change flash is a one-shot at rune frame 1. The parent clock has
            // already been retimed for the longer opening warmup. Share the beam's
            // local matrix and UV cutoff so light cannot cross a moving blocker.
            void P3RuneChange(Vector2 at, float ms, float clipRight)
            {
                const string id = Passive + "water_laser_laser_laser_change";
                float age = (ms - ErgonP3Rules.Ex1LaserIntroMs) * .001f;
                if (age < 0f || !A.fx.TryGetValue(id, out var effect) || age >= EffectLength(effect)) return;
                int frame = EffectFrameAt(effect, effect.frameCount, age, false, 0f);
                if (frame < 0) return;
                var sheet = A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                if (sheet.Texture != null && sheet.ByFrame.TryGetValue(frame, out int row))
                    A.DrawPremulFrame(effect, sheet, row, at, A.NfK(id), 1, Color.white, clipRight);
            }

            // The existing water-laser atlases are composed in map units. The mask
            // is a blank placeholder, so trim the source UV using the replicated P6.
            void P3Beam(RaidSimulation sim, int i, float ms, bool fading, bool rune, float angle)
            {
                if (ms < 0 || Event.current.type != EventType.Repaint) return;
                string id = rune
                    ? (fading ? Po + "water_laser_rune_laser_end" : Po + "water_laser_rune_laser")
                    : (fading ? Po + "water_laser_laser_end" : Po + "water_laser_chase_laser");
                if (!A.fx.TryGetValue(id, out var effect)) return;
                if (rune && !fading)
                {
                    float warmup = sim.ErgonObjP(i, 7);
                    const float intro = ErgonP3Rules.Ex1LaserIntroMs;
                    if (warmup > intro) ms = ms < warmup ? ms * intro / warmup : ms - warmup + intro;
                }
                int frame = EffectFrameAt(effect, effect.frameCount, P3ClipMs(id, ms) / 1000f, !fading, 0f);
                if (frame < 0) return;
                var sheet = A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(frame, out int row)) return;

                float x = sim.ErgonObjX(i), y = sim.ErgonObjY(i);
                float length = Mathf.Clamp(sim.ErgonObjP(i, 6), 1f, 2000f);
                var at = P3At(x, y);
                var keep = A.MapSpace(at);
                try
                {
                    RotateLocal(-angle, at);
                    if (length > 1f)
                    {
                        float clipRight = at.x + length;
                        A.DrawPremulFrame(effect, sheet, row, at, A.NfK(id), 1, Color.white, clipRight);
                        if (rune && !fading) P3RuneChange(at, ms, clipRight);
                    }
                    if (!fading && length < 2000f)
                        P3Nx(Po + "water_laser_laser_spark", ms, at + Vector2.right * length, 1, true, 1f);
                }
                finally { GUI.matrix = keep; }
            }

            // angle: the data's degrees (0 = +x mirrored by facing, positive = up the screen)
            void P3Rot(string id, float ms, Vector2 at, int facing, bool loop, float angle, float scale = 1f)
            {
                if (ms < 0f || !A.fx.ContainsKey(id))
                {
                    return;
                }

                var keep = GUI.matrix;
                RotateLocal(-angle * facing, at);
                P3Composite(id, ms, at, facing, loop, scale);
                GUI.matrix = keep;
            }

            // [CREATE SIMPLE WARNING] COLOR FOA_RED, map px sizes around the projected point (the stage-1 Warnings pass does the same)
            void P3WarnCircle(Vector2 at, float size, float age, float time, float post, bool noGauge, float clipY)
            {
                var saved = A.MapSpace(at);

                if (clipY > -1e8f)
                {
                    A.SwClip(clipY);
                }

                A.SwRedTone(true);

                if (noGauge)
                {
                    A.DrawSimpleWarningCircleAlpha(at, size, age, time, post, 0, 0f, 1f);
                }
                else
                {
                    A.DrawSimpleWarningCircle(at, size, age, time, post, 0);
                }

                A.SwRedTone(false);
                A.SwClipEnd();
                GUI.matrix = saved;
            }

            void P3WarnRing(Vector2 at, float outer, float inner, float age, float time, float post, float clipY)
            {
                var saved = A.MapSpace(at);
                A.SwClip(clipY);
                A.SwRedTone(true);
                A.DrawSimpleWarningRing(at, outer, inner, age, time, post, 0);
                A.SwRedTone(false);
                A.SwClipEnd();
                GUI.matrix = saved;
            }

            // BOX from `at` along the data angle (up positive, FIX RIGHT unless facing says otherwise), length x width map px; centred = the box
            //  centre is `at` itself (POS -length / 2 boxes)
            void P3WarnBox(Vector2 at, float angle, int facing, float len, float wide, float age, float time, float post, bool centred, float clipY)
            {
                var saved = A.MapSpace(at);

                if (clipY > -1e8f)
                {
                    A.SwClip(clipY);
                }

                A.SwRedTone(true);
                float r = angle * Mathf.Deg2Rad;
                float sx = facing * Mathf.Cos(r) * len, sy = -Mathf.Sin(r) * len;
                var c = centred ? at : at + new Vector2(sx * .5f, sy * .5f);
                var keep = GUI.matrix;
                RotateLocal(Mathf.Atan2(sy, sx) * Mathf.Rad2Deg, c);
                A.DrawSimpleWarningBox(c, len, wide, age, time, post, 0);
                GUI.matrix = keep;
                A.SwRedTone(false);
                A.SwClipEnd();
                GUI.matrix = saved;
            }

            void DrawP3Lane(ErgonLaneClock lane, float fraction, float clip)
            {
                P3WarnBox(P3At(lane.X, lane.Y), lane.Angle, lane.Dir, lane.Length, lane.Width,
                    (lane.Age + Mathf.Clamp01(fraction * 60)) / 60f, lane.Lead / 60f, lane.Live / 30f, false, clip);
            }

            // Clip the staff path at the same map limits used to retire the projectile.
            void Staff8Warning(float x, float y, float angle, float ageMs, float delayMs)
            {
                float rad = angle * Mathf.Deg2Rad, dx = Mathf.Cos(rad), dy = -Mathf.Sin(rad);
                float w = dx > 0 ? ErgonP3Rules.Staff8MaxX - x : x - ErgonP3Rules.Staff8MinX;
                float h = dy > 0 ? ErgonP3Rules.Staff8MaxY - y : y - ErgonP3Rules.Staff8MinY;
                float length = Mathf.Min(w / Mathf.Max(.00001f, Mathf.Abs(dx)), h / Mathf.Max(.00001f, Mathf.Abs(dy)));
                if (length <= 0) return;
                P3WarnBox(P3At(x, y), angle, 1, length, 2 * ErgonP3Rules.Staff8Radius, ageMs * .001f,
                    (ErgonP3Rules.Staff8AimMs + delayMs) * .001f, 1f, false, -1e9f);
            }

            // The beam starts after its warning clip. Keep its edges visible while the body follows Y.
            void Beam7Warning(Vector2 at, int dir, float msLeft)
            {
                if (Event.current.type != EventType.Repaint) return;
                float half = ErgonP3Rules.Beam7Width * .5f;
                float x = dir > 0 ? at.x : at.x - ErgonP3Rules.Beam7Length;
                float lead = Mathf.Clamp01(msLeft / 1350f);
                var saved = A.MapSpace(at);
                try
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float y = at.y + side * half;
                        CueLine(x, y, ErgonP3Rules.Beam7Length, 2.5f, Alpha(HazardEdge, msLeft > 0 ? .82f : .6f));
                        if (msLeft > 0 && lead < 1f)
                            CueLine(x, y + side * lead * half, ErgonP3Rules.Beam7Length, 2f, Alpha(HazardClock, Mathf.Clamp01((1f - lead) * 8f)));
                    }
                }
                finally { GUI.matrix = saved; }
            }

            // ---------------- ground band (BOTTOM) ----------------
            void P3NormalGround(RaidSimulation sim, float ex)
            {
                if (sim.ErgonObj == null)
                {
                    return;
                }

                P3ActFxPass(sim, true);
                const float NoClip = -1e9f;
                float clipY = GUI.matrix.MultiplyPoint3x4(ErScreen(ErgonRules.MapXCenter, 60f)).y; // c:Warrning_Clipping_Pos (stage-1 phase-3 line)
                var b = RaidSimulation.ErgonPx(sim.Boss.Position);

                // E31 aims. The boss fires at E32 frame 3, later than its avatars.
                float e31 = P3ActMs(sim, ErgonP3Rules.Act8_01), e32 = P3ActMs(sim, ErgonP3Rules.Act8_02);
                float boxAge = e31 >= 0f ? e31 : e32 >= 0f ? ErgonP3Rules.Staff8AimMs + e32 : -1f;

                if (boxAge >= 0f && sim.ErgonP2Var != null)
                {
                    Staff8Warning(b.x, b.y - 80, sim.ErgonP2Var[ErgonP3Rules.PB8Angle] / 100f, boxAge, ErgonP3Rules.Staff8BossDelayMs);
                }

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);

                    if (k < ErgonP3Obj.Bullet || k > ErgonP3Obj.NormalBLast)
                    {
                        continue;
                    }

                    float x = sim.ErgonObjX(i), y = sim.ErgonObjY(i), age = sim.ErgonObjMs(i) + ex * 1000f;
                    int dir = sim.ErgonObjDir(i), cur = sim.ErgonObjField(i, ErgonObjRules.Cur);

                    switch (k)
                    {
                        case ErgonP3Obj.TbCircle:
                            P3TbCircle(sim, i, x, y, cur, P3RowMs(sim, i, ex));
                            break;
                        case ErgonP3Obj.TbLine:
                            P3TbLine(sim, i, x, y, cur, P3RowMs(sim, i, ex));
                            break;
                        case ErgonP3Obj.LineBoom:
                        {
                            // line_boom Line_Warning_0 / _1 (rs(0, 1)) until Pre_Delay, SET CUSTOM ROTATE o:Angle
                            float pre = sim.ErgonObjP(i, 2);

                            if (age < pre)
                            {
                                P3LineWarning(cur, age,
                                    P3At(x, y, sim.ErgonObjP(i, 4)), dir, sim.ErgonObjP(i, 0));
                            }

                            break;
                        }
                        case ErgonP3Obj.NaArea4:
                        {
                            // 109119008 [layer] bottom: Dummy_Area_Start (f3 2130) -> Loop -> End (420)
                            var at = P3At(x, y);
                            float st = P3RowMs(sim, i, ex);

                            if (cur == 0) P3Nx("ergon3_po_attack_4_dummy_area_start", age, at, dir, false, 1f);
                            else if (cur == 1) P3Nx("ergon3_po_attack_4_dummy_area_loop", st, at, dir, true, 1f);
                            else P3Nx("ergon3_po_attack_4_dummy_area_end", st, at, dir, false, 1f);
                            break;
                        }
                        case ErgonP3Obj.MeteorWarn:
                        {
                            DrawP3MeteorTarget(sim, i, P3At(x, y), age, P3RowMs(sim, i, ex), cur != 0);
                            break;
                        }
                        case ErgonP3Obj.NaTeleport4:
                            // Follow the clamped landing centre through the E68 impact.
                            P3WarnCircle(A.ScreenAt(sim.ErgonDropCenter(i), 0), 600, age / 1000f, RaidSimulation.ErgonDropWarningTicks() / 60f, .12f, false, NoClip);
                            break;
                        case ErgonP3Obj.BigLaser:
                            if (cur < 3)
                                Beam7Warning(P3At(x + dir * ErgonP3Rules.Beam7Offset, y), dir,
                                    sim.ErgonObjP(i, 1) + ErgonP3Rules.Beam7DelayMs - age);
                            break;
                        case ErgonP3Obj.Warn11:
                        {
                            float hit = sim.ErgonObjP(i, 1);
                            var at = P3At(x, y);
                            P3WarnCircle(at, 2 * ErgonP3Rules.Slam11Radius, age * .001f, hit * .001f, .3f, true, clipY);
                            DangerCircle(at, ErgonP3Rules.Slam11Radius, hit - age, 1350f, 100f, ErgonRules.Rate);
                            break;
                        }
                        case ErgonP3Obj.HWarn12:
                            if (ErgonLaneClock.Dash(sim, i, out var dash)) DrawP3Lane(dash, ex, clipY);
                            break;
                        case ErgonP3Obj.SplitStaff:
                            if (ErgonLaneClock.Split(sim, i, out var split)) DrawP3Lane(split, ex, NoClip);
                            break;
                        case ErgonP3Obj.NaBoom1:
                            // Frame 0 floor burst uses the impact row, independent of the moving bead.
                            P3Fx(ErgonAtlasPlan.BeadImpactFloor, age, P3At(x, y), dir);
                            break;
                        case ErgonP3Obj.NaBoomOut1:
                            // boom_out: RING SIZE 3000 600 TIME 1250 POST 500, MAP EDGE CLIPPING
                            P3WarnRing(P3At(x, y), 3000, 600, age / 1000f, 1.25f, .5f, clipY);
                            P3OuterBurst(x, y, age, true, sim.ErgonObjField(i, ErgonObjRules.Born));
                            break;
                        case ErgonP3Obj.Avatar8:
                        {
                            // Avatar attacks start 100 ms into the shot animation.
                            float st = P3RowMs(sim, i, ex);

                            if (cur == 2 || cur == 3)
                            {
                                Staff8Warning(x, y - 80, sim.ErgonObjP(i, 3), cur == 2 ? st : ErgonP3Rules.Staff8AimMs + st,
                                    ErgonP3Rules.Staff8AvatarDelayMs);
                            }

                            break;
                        }
                    }
                }
            }

            // 109119280 timebomb_circle: Start (OBJECT SCALE o:Circle_Size, speed 1920 / start delay: BATCH RELATIVE DELAY), Loop (blue, red after
            //  TimeBomb_End - 3000), Boom / End; Circle_Scale >= 400 uses the BigCircle pictures. [layer] close, CONTACT animation objects.
            void P3TbCircle(RaidSimulation sim, int i, float x, float y, int cur, float st)
            {
                float scale = sim.ErgonObjP(i, 1) / 100f;
                bool big = sim.ErgonObjP(i, 1) >= 400f;
                var at = P3At(x, y);
                const string C = "ergon3_a_passiveobject_time_bomb_circle_", B = "ergon3_a_passiveobject_time_bomb_bigcircle_";

                switch (cur)
                {
                    case 0:
                    {
                        float t = st * 1920f / Mathf.Max(1f, sim.ErgonObjP(i, 2));
                        P3Nx("ergon3_po_time_bomb_time_bomb_area_start", t, at, 1, false, scale);
                        P3Nx(big ? B + "timebulletbigcircle_start_00" : C + "timebulletcircle_start_01", t, at, 1, false, scale);
                        P3Nx(C + "circle_start_effect_01", t, P3At(x, y + 1), 1, false, scale);
                        break;
                    }
                    case 1:
                    {
                        P3Nx("ergon3_po_time_bomb_time_bomb_area_loop", st, at, 1, true, scale);
                        float red = st - (sim.ErgonObjP(i, 0) - 3000f);

                        if (red < 0f) P3Nx(big ? B + "timebulletbigcircle_loop_b_00" : C + "timebulletcircle_loop_b_00", st, at, 1, true, scale);
                        else if (big) P3Nx(B + "timebulletbigcircle_loop_r_00", P3Wrap(red, 3840f, 1920f), at, 1, false, scale);
                        else P3Nx(C + "timebulletcircle_loop_r_09", P3Wrap(red, 3264f, 1344f), at, 1, false, scale);
                        break;
                    }
                    default:
                        P3Nx("ergon3_po_time_bomb_time_bomb_area_boom", st, at, 1, false, scale);
                        P3Nx(big ? B + "timebulletbigcircle_last_00" : C + "timebulletcircle_last_01", st, at, 1, false, scale);
                        break;
                }
            }

            // 109119282 timebomb_line (SET DIRECTION RIGHT, SET CUSTOM ROTATE o:Line_Angle, OBJECT SCALE o:Line_Size = Line_Width / 150): the edges
            //  TimeBulletLineUp / Down at (cos(A +- 90), -sin(A +- 90)) x Line_Width, 3 copies 2000 apart along the line, ROTATE BY DEGREE A
            void P3TbLine(RaidSimulation sim, int i, float x, float y, int cur, float st)
            {
                float w = sim.ErgonObjP(i, 1), a = sim.ErgonObjP(i, 2), size = w / 150f;
                var at = P3At(x, y);
                const string L = "ergon3_a_passiveobject_time_bomb_line_";
                string up, down, po;
                float t = st;
                bool loop = false;

                switch (cur)
                {
                    case 0:
                        t = st * 1920f / Mathf.Max(1f, sim.ErgonObjP(i, 3));
                        po = "ergon3_po_time_bomb_time_bomb_line_start";
                        up = L + "timebulletlineup_start_10";
                        down = L + "timebulletlinedown_start_10";
                        P3Rot(L + "start_cover_effect_00", t, P3At(x, y + 1), 1, false, a, size);
                        break;
                    case 1:
                    {
                        po = "ergon3_po_time_bomb_time_bomb_line_loop";
                        float red = st - (sim.ErgonObjP(i, 0) - 3000f);
                        loop = red < 0f;
                        up = loop ? L + "timebulletlineup_loop_00" : L + "timebulletlineup_loop_r_00";
                        down = loop ? L + "timebulletlinedown_loop_00" : L + "timebulletlinedown_loop_r_00";
                        t = loop ? st : P3Wrap(red, 3264f, 1344f);
                        break;
                    }
                    default:
                        po = "ergon3_po_time_bomb_time_bomb_line_boom";
                        up = L + "timebulletlineup_end_00";
                        down = L + "timebulletlinedown_end_00";
                        break;
                }

                // Match the actual time-strip half width and angle in map space. The
                // red floor underneath is still dangerous, so keep the fill translucent.
                if (cur == 1 && sim.ErgonP3ExOn && sim.ErgonP3ExSlot == 18)
                {
                    var saved = A.MapSpace(at);
                    try
                    {
                        RotateLocal(-a, at);
                        Fill(new Rect(at.x - 3000, at.y - w, 6000, 2 * w), new Color(.04f, .67f, 1f, .14f));
                        for (int side = -1; side <= 1; side += 2)
                            Fill(new Rect(at.x - 3000, at.y + side * w - 2, 6000, 4), new Color(.16f, .9f, 1f, .85f));
                    }
                    finally { GUI.matrix = saved; }
                }
                P3Rot(po, cur == 1 ? st : t, at, 1, cur == 1, a, size);
                float r = a * Mathf.Deg2Rad, ux = Mathf.Cos(r + Mathf.PI * .5f) * w, uy = -Mathf.Sin(r + Mathf.PI * .5f) * w;
                float lx = Mathf.Cos(r) * 2000f, ly = -Mathf.Sin(r) * 2000f;

                for (int n = -1; n <= 1; n++)
                {
                    P3Rot(up, t, P3At(x + ux + n * lx, y + uy + n * ly), 1, loop, a);
                    P3Rot(down, t, P3At(x - ux + n * lx, y - uy + n * ly), 1, loop, a);
                }
            }
        }
    }
}
