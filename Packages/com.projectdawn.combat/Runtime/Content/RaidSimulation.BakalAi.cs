#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-30 (user: "바칼 원본 패턴으로도 바꿔줘") -- STAGE 1 of the original Bakal patterns. Replaces the project-made Bakal patterns
    //  (DawnPatternRules front strike / stomp x3 / Dawn meteor / charge / 메테오 낙인 / flame flight -- RaidSimulation.BeginPattern) in the
    //  Bakal boss room with the ORIGINAL normal-attack AI and the original action bodies. Specs (all numbers below come from them):
    //   Research/bakal-patterns-20261130/P1-NORMAL-SPEC.md (bakal.mob / bakal.ai / bakal.atk, phase 1)
    //   Research/bakal-patterns-20261130/P2-NORMAL-SPEC.md (bakal_2phase.mob / .ai / .atk, phase 2)
    //   Research/bakal-patterns-20261130/MAIN-PATTERNS-INVENTORY.md (proc.act schedulers, main patterns -- NOT built in stage 1)
    //   Research/bakal-patterns-20261130/INDEX.md (what is built / not built / 미확인)
    //
    // AI (both phases): [think term] 600 ms; Action_Normal trees exactly as the .ai (BakalAiRules.Think1 / Think2); [init cooltime] counted from
    //  the phase's first think, [cooltime] restarted when the attack starts (reading, as the prototype) and again at the act's RESTART COOLTIME
    //  frame. A pick that is cooling returns -1 (nothing that think). A pick whose action is NOT BUILT in stage 1 is skipped and counted
    //  (V[Skipped]) -- the convention used for Eldir / the prototype while their groups were unbuilt.
    //  'is target in attack area()' a b c d = front a / back b / up c / down d map px around the facing (프로젝트 해석, the dragons'
    //  DragonInArea reading; engine 미확인 U20 / U15). Target = the nearest living player in the boss room (프로젝트 해석, as the dragons).
    //  Movement between attacks: bakal.mob [keep range distance with target] 150 / [move speed] 450, DestinationSelect 11, MoveMethod 0 --
    //  the engine meaning is 미확인; PROJECT RULE (labelled): when idle and the target is not inside area (250 50 15 15) the boss walks
    //  toward (target x -+ 150 px, target y) at the project's existing boss walk speed 4.2 world units/s (RaidSimulation.BossProgram.cs).
    // Actions: body = the act's BASE ANI (MonsterPoseClips, original DELAYs), hits = that ANI's [ATTACK BOX]es of the frame shown this tick,
    //  3D against the player's current DAMAGE BOXes (map px x / y depth / z height, the dragons' DragonBoxTouches rule), one hit per player
    //  until an [ATTACKRECT] RESET (CHECK TIME 300 -> resets when t > 300 k ms). Damage = DragonEngineBonus(.atk bonus) (round 24 engine rule
    //  max(0, 100 + bonus) % through the project's 150 % -> 21 mapping). INTERPOLATION MOVE TARGET: recorded at its trigger (from = position
    //  then, to = + OFFSET forward), run from the start of frame a to the end of frame b; ACCEL = 2u - u^2, none = linear (NOTES INTERPOLATION).
    //  SIMPLE WARNINGs: origin = the boss's feet when created (fixed), drawn by the client from the def + V[Warn*].
    //  NOT BUILT in stage 1 (data in the specs): every passive object (fire makers / normal_fire / firepillar / dashpunchbottom / bottomstone /
    //  breathesideexp...), the .atk burn statuses (field meaning 미확인 U27), animation objects (client only), sounds.
    // Map px: Bakal room world (x, y) -> map px (x 56, -y 32) around the room centre; the original map centre o:map_center_x 670 / y 310 is
    //  the world origin (프로젝트 해석: the project's Bakal room is the Dawn box x +-9 / y +-3, not the original 1340 px map).
    // Ids: attack slots = phase * 100 + slot; etc actions = phase * 1000 + 100 + etc index (2103 / 2104).
    // State: int[] BakalAiVar (snapshot v82, Clone deep copy, DawnRaidTransport copy). MonsterPoseState [PoseKind] = BakalBodyRules.Action.
    public sealed class BakalActDef
    {
        public int Phase, Slot, Cool, Id;
        public string Clip, Art, Name;
        public float Bonus;
        public int ResetMs;
        public bool Face = true, Uninterruptible, Loop; // Loop: the BASE ANI loops (chase actions); Bonus NaN = default attack info (no damage, U4)
        public int[] BoxFrames = Array.Empty<int>();
        public short[][] Boxes = Array.Empty<short[]>();
        // INTERPOLATION MOVE TARGET: {recordMs, frameA, frameB, offsetPx, type 0 linear / 1 ACCEL}
        public int[] Moves = Array.Empty<int>();
        // SIMPLE WARNING: {atMs, posX, posY, w, h, timeMs, postMs, type 0 BOX / 1 no [TYPE] (미확인 U7 / U2, drawn as a box)}
        public int[] Warns = Array.Empty<int>();
        public int RestartMs = -1;      // RESTART COOLTIME frame start (ms), -1 none
        public int NextId = -1, NextAtMs = -1; // SET CUSTOM ACTION chain at that frame start (ms); -1 = ends at the clip's end
        public int Handle => MonsterPoseClips.Id(Clip);
    }

    public static class BakalAiRules
    {
        public const int ThinkMs = 600, ThinkTicks = 36;
        public const float WalkSpeed = 4.2f; // PROJECT RULE (the existing boss walk speed); [move speed] 450 meaning 미확인
        public const float PxX = 56f, PxY = 32f, HeightPx = 65f; // the room scale (DragonRules / MapSpace)
        public const int KeepRangePx = 150;
        // var slots
        public const int VAct = 0,
            VTick = 1,
            VFacing = 2,
            VHits = 3,
            VResets = 4,
            VPhaseInit = 5,
            VMoveFromX = 6,
            VMoveFromY = 7,
            VMoveIdx = 8,
            VW0X = 9,
            VW0Y = 10,
            VW1X = 11,
            VW1Y = 12,
         VChaserX = 13,
            VChaserY = 14,
            VChaserTarget = 15,
            VChaserDX = 16,
            VChaserDY = 17,
            VThinks = 18,
            VStarts = 19,
            VSkipped = 20,
            VCoolWaits = 21,
            VNoPick = 22,
            VWalking = 23,
         VCool = 24,
            CoolSlots = 20,
            VSlotStarts = 44,
         // 2026-11-30 stage 2 (RaidSimulation.BakalAi2.cs / BakalObjects.cs / BakalMains.cs)
         VBossZ = 64,
            VVelX = 65,
            VVelY = 66,
            VWarp = 67,
            VSaved = 68,
            VLoop = 69,
            VDist = 70,
            VAngle = 71,
            VPunchMax = 72,
            VFlags = 73,
            VNextT1 = 74,
            VOnce = 75,
            VOnce2 = 76,
         VSmOn = 77,
            VSmFromX = 78,
            VSmFromY = 79,
            VSmFromZ = 80,
            VSmToX = 81,
            VSmToY = 82,
            VSmToZ = 83,
            VSmA = 84,
            VSmB = 85,
            VSmType = 86,
            VSmNext = 87,
         VTgtX = 88,
            VTgtY = 89,
            VJumpX = 90,
            VJumpY = 91,
            VGrab = 92,
            VCastNext = 93,
            VMetCount = 94,
            VCand0 = 95 /* ..99 */,
            VTimerNext = 100,
            VResetNext = 101,
            VObjDropped = 102,
         VMain0 = 104 /* ..127: BakalMains.cs */,
            VLen = 128;
        public const int Fixed = 100; // positions stored x100 world units
        static short[] S(params short[] v) => v;
        // ---------------- phase 1 (bakal.mob) ----------------
        // [init cooltime] / [cooltime] per attack slot 0..17
        public static readonly int[] Init1 =
        {
            2500,
            2500,
            2500,
            7500,
            10000,
            7500,
            7500,
            10000,
            7500,
            25000,
            25000,
            25000,
            25000,
            7500,
            25000,
            25000,
            25000,
            10000
        };
        public static readonly int[] Cool1 =
        {
            3500,
            3500,
            3500,
            13000,
            18000,
            15000,
            15000,
            20000,
            13000,
            45000,
            45000,
            45000,
            45000,
            15000,
            45000,
            45000,
            45000,
            20000
        };
        public static readonly int[] Init2 =
        {
            2500,
            2500,
            2500,
            7500,
            12500,
            7500,
            12500,
            12500,
            25000,
            25000,
            25000,
            25000,
            25000,
            10000,
            7500,
            7500,
            20000,
            0,
            0,
            0
        };
        public static readonly int[] Cool2 =
        {
            5000,
            5000,
            5000,
            15000,
            25000,
            15000,
            25000,
            25000,
            45000,
            45000,
            45000,
            45000,
            45000,
            20000,
            15000,
            15000,
            40000,
            10000,
            20000,
            10000
        };
        public static readonly BakalActDef[] Defs = Build();

        static BakalActDef[] Build()
        {
            var l = new System.Collections.Generic.List<BakalActDef>();
            // P1-NORMAL-SPEC 1: Attack_Normal_1 (slot 0), bonus -25, CHECK TIME 300 reset
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 0,
                Cool = 0,
                Name = "Attack_Normal_1",
                Clip = "bakal1/attack_normal_1/attack01_body",
                Art = "p1_normal1",
                Bonus = -25,
                ResetMs = 300,
                BoxFrames = new[] { 3, 10, 11 },
                Boxes = new[] { S(-50, -50, 0, 350, 100, 173), S(-50, -50, 0, 350, 100, 257), S(-50, -50, 0, 350, 100, 257) },
                Moves = new[] { 0, 2, 3, 50, 1, 1510, 10, 11, 50, 1 },
                Warns = new[] { 0, 0, 0, 280, 100, 800, 200, 0, 1510, 0, 0, 350, 100, 800, 200, 0 }
            });
            // 2: Attack_Normal_2 (slot 1)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 1,
                Cool = 1,
                Name = "Attack_Normal_2",
                Clip = "bakal1/attack_normal_2/attack02_body",
                Art = "p1_normal2",
                Bonus = -25,
                ResetMs = 300,
                BoxFrames = new[] { 4, 5, 11 },
                Boxes = new[] { S(-25, -50, 0, 316, 100, 257), S(-25, -50, 0, 316, 100, 257), S(-100, -50, 0, 400, 100, 173) },
                Moves = new[] { 0, 3, 4, 50, 1, 1490, 10, 11, 50, 1 },
                Warns = new[] { 0, 0, 0, 350, 100, 600, 200, 0, 1490, 0, 0, 350, 100, 800, 200, 0 }
            });
            // 3: Attack_Normal_3 (slot 2)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 2,
                Cool = 2,
                Name = "Attack_Normal_3",
                Clip = "bakal1/attack_normal_3/attack03_body",
                Art = "p1_normal3",
                Bonus = -25,
                ResetMs = 300,
                BoxFrames = new[] { 5, 12, 13 },
                Boxes = new[] { S(-50, -40, 0, 350, 100, 300), S(-50, -50, 0, 350, 100, 257), S(-50, -50, 0, 350, 100, 257) },
                Moves = new[] { 0, 2, 5, 50, 1, 1140, 12, 13, 50, 1 },
                Warns = new[] { 0, 0, 0, 350, 100, 600, 200, 0, 1140, 0, 0, 350, 100, 600, 200, 0 }
            });
            // 4: Attack_WarStomp_1 (slot 3), bonus 200, no reset, no SET DIRECTION; warning without [TYPE] at PARENT 95 / 5; RESTART COOLTIME 3 at f10 1836
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 3,
                Cool = 3,
                Name = "Attack_WarStomp_1",
                Clip = "bakal1/attack_warstomp_1/bakalwarstomp_body",
                Art = "p1_warstomp",
                Bonus = 200,
                Face = false,
                BoxFrames = new[] { 8 },
                Boxes = new[] { S(-213, -45, 0, 622, 90, 272, -154, -70, 0, 495, 150, 298) },
                Warns = new[] { 0, 95, 5, 650, 100, 1200, 200, 1 },
                RestartMs = 1836
            });
            // 7: Attack_Head_1 (slot 6), bonus 300; move f5..f5 200 px linear; RESTART COOLTIME 6 at f9 2000
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 6,
                Cool = 6,
                Name = "Attack_Head_1",
                Clip = "bakal1/attack_head_1/headattack_body",
                Art = "p1_head",
                Bonus = 300,
                BoxFrames = new[] { 6 },
                Boxes = new[] { S(0, -50, 0, 287, 100, 177) },
                Moves = new[] { 0, 5, 5, 200, 0 },
                Warns = new[] { 0, 0, 0, 500, 100, 1000, 200, 0 },
                RestartMs = 2000
            });
            // 11: Attack_Breath_1 (slot 17), bonus 0, reset 300; RESTART COOLTIME 17 at f16 5216
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 17,
                Cool = 17,
                Name = "Attack_Breath_1",
                Clip = "bakal1/attack_breath_1/breath_body",
                Art = "p1_breath",
                Bonus = 0,
                ResetMs = 300,
                BoxFrames = new[] { 5, 6, 7, 8, 9, 10 },
                Boxes = new[]
                {
                    S(51, -50, 0, 151, 100, 183),
                    S(51, -50, 0, 311, 100, 183),
                    S(51, -50, 0, 530, 100, 183),
                    S(51, -50, 0, 530, 100, 183),
                    S(51, -50, 0, 650, 100, 285),
                    S(51, -50, 0, 650, 100, 285)
                },
                Warns = new[] { 0, 0, 0, 700, 100, 1000, 200, 0 },
                RestartMs = 5216
            });
            // ---------------- phase 2 (bakal_2phase.mob, P2-NORMAL-SPEC) ----------------
            // A0 Attack_Normal_1 (slot 0) bonus 75, no reset (B1 empty); move f4..f5 25 px ACCEL; warning PARENT 25 / 0 380 x 140, 1000 + 200
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 0,
                Cool = 0,
                Name = "Attack_Normal_1",
                Clip = "bakal2/attack_normal_1/attack_normal_1",
                Art = "p2_normal1",
                Bonus = 75,
                BoxFrames = new[] { 4, 5 },
                Boxes = new[] { S(0, -70, 0, 380, 140, 475), S(0, -70, 0, 380, 140, 475) },
                Moves = new[] { 0, 4, 5, 25, 1 },
                Warns = new[] { 0, 25, 0, 380, 140, 1000, 200, 0 }
            });
            // A1 Attack_Normal_2 (slot 1) bonus 75; SET DIRECTION at ON SET ACTION; move f7..f8 50 ACCEL; warning 380 x 140, 1000 + 200
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 1,
                Cool = 1,
                Name = "Attack_Normal_2",
                Clip = "bakal2/attack_normal_2/attack_normal_2",
                Art = "p2_normal2",
                Bonus = 75,
                BoxFrames = new[] { 7, 8 },
                Boxes = new[] { S(-100, -70, 0, 480, 140, 320), S(-100, -70, 0, 480, 140, 320) },
                Moves = new[] { 0, 7, 8, 50, 1 },
                Warns = new[] { 0, 0, 0, 380, 140, 1000, 200, 0 }
            });
            // A2 Attack_Normal_3 (slot 2) bonus 100, 8 boxes at f7; warning without [TYPE] PARENT 100 / 30 600 x 70, 1000 + 200
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 2,
                Cool = 2,
                Name = "Attack_Normal_3",
                Clip = "bakal2/attack_normal_3/attack_normal_3",
                Art = "p2_normal3",
                Bonus = 100,
                BoxFrames = new[] { 7 },
                Boxes = new[] { S(
                    -202,
                    5,
                    -52,
                    613,
                    24,
                    100,
                    -118,
                    -30,
                    -52,
                    500,
                    89,
                    100,
                    -64,
                    -55,
                    -52,
                    388,
                    144,
                    100,
                    62,
                    -67,
                    -52,
                    136,
                    169,
                    100,
                    -202,
                    5,
                    0,
                    613,
                    24,
                    300,
                    -118,
                    -30,
                    0,
                    500,
                    89,
                    300,
                    -64,
                    -55,
                    0,
                    388,
                    144,
                    300,
                    62,
                    -67,
                    0,
                    136,
                    169,
                    300) },
                Warns = new[] { 0, 100, 30, 600, 70, 1000, 200, 1 }
            });
            // A3 Attack_Tackle_1 (slot 3) bonus 100, reset 300; chaser (P9) + dash to it f6..f7 ACCEL, then f8..f9 200 px ACCEL (BakalTackleStep)
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 3,
                Cool = 3,
                Name = "Attack_Tackle_1",
                Clip = "bakal2/attack_tackle_1/attack_tackle_1",
                Art = "p2_tackle",
                Bonus = 100,
                ResetMs = 300,
                BoxFrames = new[] { 6, 7, 8 },
                Boxes = new[] { S(-103, -50, 0, 278, 100, 336), S(-103, -50, 0, 278, 100, 336), S(-3, -50, 0, 227, 100, 314) }
            });
            // A4a Attack_FireStomp_1 (slot 4) [UNINTERRUPTIBLE], no boxes, never turns (U26), f12 1950 -> etc 3
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 4,
                Cool = 4,
                Name = "Attack_FireStomp_1",
                Clip = "bakal2/attack_firestomp_1/attack_firestomp_1",
                Art = "p2_firestomp1",
                Face = false,
                Uninterruptible = true,
                NextId = 2103,
                NextAtMs = 1950
            });
            // A4b Attack_FireStomp_1_1 (etc 3) bonus 150; warning without [TYPE] PARENT 120 / 20 600 x 100, 800 + 240; f7 1820 -> etc 4
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 4,
                Id = 2103,
                Name = "Attack_FireStomp_1_1",
                Clip = "bakal2/attack_firestomp_1_1/effect/bakalstompfoot_body",
                Art = "p2_firestomp11",
                Bonus = 150,
                Face = false,
                Uninterruptible = true,
                BoxFrames = new[] { 5 },
                Boxes = new[] { S(
                    -170,
                    0,
                    0,
                    580,
                    40,
                    200,
                    -130,
                    -25,
                    0,
                    500,
                    90,
                    200,
                    -100,
                    -40,
                    0,
                    440,
                    120,
                    200,
                    -30,
                    -55,
                    0,
                    300,
                    150,
                    200) },
                Warns = new[] { 0, 120, 20, 600, 100, 800, 240, 1 },
                NextId = 2104,
                NextAtMs = 1820
            });
            // A4c Attack_FireStomp_1_2 (etc 4) bonus 250; warning without [TYPE] PARENT 120 / 20 700 x 100, 850 + 240; RESTART COOLTIME 4 at f13 1660
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 4,
                Id = 2104,
                Name = "Attack_FireStomp_1_2",
                Clip = "bakal2/attack_firestomp_1_2/attack_firestomp_1_2",
                Art = "p2_firestomp",
                Bonus = 250,
                Face = false,
                Uninterruptible = true,
                BoxFrames = new[] { 9, 10 },
                Boxes = new[]
                {
                    S(
                        -230,
                        0,
                        0,
                        700,
                        40,
                        349,
                        -180,
                        -30,
                        0,
                        600,
                        102,
                        349,
                        -130,
                        -50,
                        0,
                        500,
                        140,
                        349,
                        -80,
                        -65,
                        0,
                        400,
                        170,
                        349,
                        20,
                        -75,
                        0,
                        200,
                        190,
                        349),
                    S(
                        -230,
                        0,
                        0,
                        700,
                        40,
                        349,
                        -180,
                        -30,
                        0,
                        600,
                        102,
                        349,
                        -130,
                        -50,
                        0,
                        500,
                        140,
                        349,
                        -80,
                        -65,
                        0,
                        400,
                        170,
                        349,
                        20,
                        -75,
                        0,
                        200,
                        190,
                        349)
                },
                Warns = new[] { 0, 120, 20, 700, 100, 850, 240, 1 },
                RestartMs = 1660
            });
            // A15 Attack_Breath_1 (slot 15), attack info Attack_TackleBreath_1_2 (75), reset 300; warning BOX at f1 (90) PARENT 0 / 15 1100 x 185, 1500 + 100;
            //  move f10..f15 -25 px ACCEL recorded at f10 (1680)
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 15,
                Cool = 15,
                Name = "Attack_Breath_1",
                Clip = "bakal2/attack_breath_1/bakalbreathtacklebreathburst_body",
                Art = "p2_breath",
                Bonus = 75,
                ResetMs = 300,
                BoxFrames = new[] { 10, 11, 12, 13, 14, 15 },
                Boxes = new[]
                {
                    S(96, -75, 0, 600, 180, 350),
                    S(96, -75, 0, 800, 180, 350),
                    S(96, -75, 0, 1000, 180, 350),
                    S(96, -75, 0, 1050, 180, 350),
                    S(96, -75, 0, 1050, 180, 350),
                    S(96, -75, 0, 1050, 180, 350)
                },
                Moves = new[] { 1680, 10, 15, -25, 1 },
                Warns = new[] { 90, 0, 15, 1100, 185, 1500, 100, 0 }
            });
            RaidSimulation.AddBakalStage2Defs(l); // 2026-11-30 stage 2
            RaidSimulation.AddBakalStage3Defs(l); // 2026-12-01 stage 3 main patterns (RaidSimulation.BakalMainsP1.cs / P2.cs)
            var a = l.ToArray();

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].Id == 0)
                {
                    a[i].Id = a[i].Phase * 100 + a[i].Slot;
                }
            }

            return a;
        }

        public static BakalActDef Def(int id)
        {
            if (id < 0)
            {
                return null;
            }

            for (int i = 0; i < Defs.Length; i++)
            {
                if (Defs[i].Id == id)
                {
                    return Defs[i];
                }
            }

            return null;
        }

        public static BakalActDef SlotDef(int phase, int slot)
        {
            for (int i = 0; i < Defs.Length; i++)
            {
                if (Defs[i].Phase == phase && Defs[i].Slot == slot)
                {
                    return Defs[i];
                }
            }

            return null;
        }

        public static float Ease(int type, float u)
        {
            u = u < 0 ? 0 : u > 1 ? 1 : u;
            return type == 1 ? 2f * u - u * u : u;
        }
    }

    public partial class RaidSimulation
    {
        public int[] BakalAiVar = NewBakalAiVar();

        public static int[] NewBakalAiVar()
        {
            var v = new int[BakalAiRules.VLen];
            v[BakalAiRules.VAct] = -1;
            v[BakalAiRules.VFacing] = -1;
            v[BakalAiRules.VSaved] = -1;
            v[BakalAiRules.VGrab] = -1;
            return v;
        }
        public int BakalBossZ => BakalAiVar[BakalAiRules.VBossZ];

        // the clip time of the running action (SET FRAME moves it against the real time)
        public float BakalAiClipMs(int tick) => (tick - BakalAiVar[BakalAiRules.VTick]) * 1000f / 60f - BakalAiVar[BakalAiRules.VWarp];
        public Vector2 BakalJumpTarget => BakalWorld(BakalAiVar[BakalAiRules.VJumpX], BakalAiVar[BakalAiRules.VJumpY]);
        public int BakalSavedTarget => BakalAiVar[BakalAiRules.VSaved];
        // TEST-ONLY switch (default false, never set by the game, the server or the client): keeps the pre-2026-11-30 project pattern path
        //  (BeginPattern / ForcePattern 0 1 4 5 6 8) in the Bakal room so the generic zone-engine checks (UnityClient/Assets/Editor/SimulationChecks.cs:
        //  ground-only shockwave vs jump, one hit per attack id, telegraph -> active -> recovery data, zone-driven boss presentation) keep a fixture.
        //  Engine-internal; not in the snapshot (a decoded / restored simulation is always false).
        public bool LegacyDawnPatterns;

        bool BakalAiActive => !LegacyDawnPatterns
            && !IsNabel
            && !InDragonBossRoom
            && BakalBossHere
            && Mode == EncounterMode.Fighting
            && Boss.Hp > 0;
        public BakalActDef BakalAiDef => BakalAiRules.Def(BakalAiVar[BakalAiRules.VAct]);
        public int BakalAiTick => BakalAiVar[BakalAiRules.VTick];
        public int BakalAiFacing => BakalAiVar[BakalAiRules.VFacing] < 0 ? -1 : 1;

        public static Vector2 BakalPx(Vector2 w) => new Vector2(w.x * BakalAiRules.PxX, -w.y * BakalAiRules.PxY);

        public static Vector2 BakalWorld(float px, float py) => new Vector2(px / BakalAiRules.PxX, -py / BakalAiRules.PxY);
        float BakalAiMs => (TickIndex - BakalAiVar[BakalAiRules.VTick]) * FixedStep * 1000f;

        int BakalMsTicks(int ms) => (int)Math.Ceiling(ms * 60 / 1000.0);

        static Vector2 BakalAiFixedToWorld(int x, int y) => new Vector2(x / (float)BakalAiRules.Fixed, y / (float)BakalAiRules.Fixed);

        static int BakalAiFixed(float v) => (int)Math.Round(v * BakalAiRules.Fixed);

        public Vector2 BakalAiWarnOrigin(int k) => BakalAiFixedToWorld(
            BakalAiVar[k == 0 ? BakalAiRules.VW0X : BakalAiRules.VW1X],
            BakalAiVar[k == 0 ? BakalAiRules.VW0Y : BakalAiRules.VW1Y]);
        public Vector2 BakalAiChaser => BakalAiFixedToWorld(BakalAiVar[BakalAiRules.VChaserX], BakalAiVar[BakalAiRules.VChaserY]);

        PlayerState BakalTarget()
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp <= 0 || q.Departed || q.RoomId != BossRoomId)
                {
                    continue;
                }

                float d = (q.Position - Boss.Position).sqrMagnitude;

                if (d < bd)
                {
                    bd = d;
                    best = q;
                }
            }

            return best;
        }

        bool BakalInArea(PlayerState p, float front, float back, float up, float down)
        {
            if (p == null)
            {
                return false;
            }

            var s = BakalPx(Boss.Position);
            var q = BakalPx(p.Position);
            float dx = (q.x - s.x) * BakalAiFacing, dy = q.y - s.y;
            return dx <= front && dx >= -back && dy >= -up && dy <= down;
        }
        int[] BakalInit => Boss.Phase == 2 ? BakalAiRules.Init2 : BakalAiRules.Init1;
        int[] BakalCools => Boss.Phase == 2 ? BakalAiRules.Cool2 : BakalAiRules.Cool1;

        bool BakalCooling(int slot) => slot >= 0 && slot < BakalAiRules.CoolSlots && TickIndex < BakalAiVar[BakalAiRules.VCool + slot];

        void BakalStartCool(int slot)
        {
            if (slot < 0 || slot >= BakalCools.Length)
            {
                return;
            }

            BakalAiVar[BakalAiRules.VCool + slot] = TickIndex + BakalMsTicks(BakalCools[slot]);
        }

        // bakal.ai Action_Normal (phase 1) -- P1-NORMAL-SPEC 0-2
        int BakalThink1(PlayerState t)
        {
            bool R() => NextRandom() % 100u < 50u;

            if (BakalInArea(t, 250, 50, 15, 15))
            {
                if (R())
                {
                    if (R())
                    {
                        return BakalCooling(0) ? 2 : 0;
                    }

                    if (R())
                    {
                        return BakalCooling(7) ? 2 : 7;
                    }

                    return BakalCooling(1) ? 2 : 1;
                }

                if (R())
                {
                    return BakalCooling(3) ? -1 : 3;
                }

                if (R())
                {
                    return BakalCooling(6) ? -1 : 6;
                }

                return BakalCooling(4) ? -1 : 4;
            }

            if (BakalInArea(t, 450, 50, 15, 15))
            {
                if (R())
                {
                    return BakalCooling(6) ? -1 : 6;
                }

                if (R())
                {
                    return BakalCooling(7) ? -1 : 7;
                }

                return BakalCooling(4) ? -1 : 4;
            }

            if (R())
            {
                if (R())
                {
                    return BakalCooling(8) ? -1 : 8;
                }

                return BakalCooling(13) ? -1 : 13;
            }

            if (R())
            {
                return BakalCooling(7) ? -1 : 7;
            }

            return BakalCooling(17) ? -1 : 17;
        }

        // bakal_2phase.ai Action_Normal -- P2-NORMAL-SPEC 0.3
        int BakalThink2(PlayerState t)
        {
            bool R() => NextRandom() % 100u < 50u;

            if (BakalInArea(t, 250, 50, 15, 15))
            {
                if (R())
                {
                    if (R())
                    {
                        return BakalCooling(0) ? 2 : 0;
                    }

                    return BakalCooling(1) ? 2 : 1;
                }

                if (R())
                {
                    if (R())
                    {
                        return BakalCooling(5) ? -1 : 5;
                    }

                    return BakalCooling(15) ? -1 : 15;
                }

                if (R())
                {
                    return BakalCooling(4) ? -1 : 4;
                }

                return BakalCooling(14) ? -1 : 14;
            }

            if (BakalInArea(t, 450, 50, 15, 15))
            {
                if (R())
                {
                    return BakalCooling(3) ? -1 : 3;
                }

                return BakalCooling(13) ? -1 : 13;
            }

            if (R())
            {
                if (R())
                {
                    return BakalCooling(3) ? -1 : 3;
                }

                return BakalCooling(6) ? -1 : 6;
            }

            if (R())
            {
                return BakalCooling(15) ? -1 : 15;
            }

            return BakalCooling(5) ? -1 : 5;
        }

        void ResetBakalAi()
        {
            Array.Clear(BakalAiVar, 0, BakalAiVar.Length);
            BakalAiVar[BakalAiRules.VAct] = -1;
            BakalAiVar[BakalAiRules.VFacing] = -1;
            BakalAiVar[BakalAiRules.VSaved] = -1;
            BakalAiVar[BakalAiRules.VGrab] = -1;
            ClearBakalObjects();
            ResetBakalMains();
        }

        // phase 1 -> 2: Die.act frame 0 destroys every pattern passive (MAIN-PATTERNS-INVENTORY 1.9) -> objects cleared
        void BakalAiPhaseChanged()
        {
            var v = BakalAiVar;
            EndBakalAct();
            v[BakalAiRules.VAct] = -1;
            v[BakalAiRules.VPhaseInit] = 0;
            v[BakalAiRules.VWalking] = 0;
            ClearBakalObjects();
            ResetBakalMains();
        }

        // called every tick from the boss update (replaces BeginPattern(ChoosePattern()) for Bakal)
        void UpdateBakalAi()
        {
            if (!BakalAiActive)
            {
                return;
            }

            _patternRemaining = Mathf.Max(_patternRemaining, 1f); // the project patterns never start in the Bakal room
            var v = BakalAiVar;

            if (v[BakalAiRules.VPhaseInit] != Boss.Phase)
            {
                v[BakalAiRules.VPhaseInit] = Boss.Phase;
                var init = BakalInit;

                for (int i = 0; i < BakalAiRules.CoolSlots; i++)
                {
                    v[BakalAiRules.VCool + i] = i < init.Length ? TickIndex + BakalMsTicks(init[i]) : 0;
                }

                v[BakalAiRules.VCastNext] = TickIndex + BakalMsTicks(BakalMainRules.CastMeteoMs);
                BakalMainsPhaseStart();
            }

            if (v[BakalAiRules.VAct] >= 0)
            {
                StepBakalAct();
                return;
            }

            if (Boss.StaggerTime > 0f || Boss.TransitionTime > 0f || PhaseTransitionActive)
            {
                return;
            }

            if (UpdateBakalMainScheduler())
            {
                return; // 2026-11-30 stage 2: proc.act CastMeteo / TimeBomb every 15 s and the main patterns (BakalMains.cs)
            }

            var t = BakalTarget();

            if (t == null)
            {
                v[BakalAiRules.VWalking] = 0;
                return;
            }

            // facing ([change direction by target] 1, 프로젝트 해석: idle boss faces the target)
            if (Math.Abs(t.Position.x - Boss.Position.x) > .05f)
            {
                v[BakalAiRules.VFacing] = t.Position.x > Boss.Position.x ? 1 : -1;
            }

            if (TickIndex % BakalAiRules.ThinkTicks == 0)
            {
                v[BakalAiRules.VThinks]++;
                int pick = Boss.Phase == 2
                    ? (BakalFeverMode ? BakalThinkFever() : BakalThink2(t))
                    : BakalThink1(t); // stage 4: Bakal_2Phase_Fever.lua during the fever (BakalMainsP2Rooms.cs)
                if (pick < 0)
                {
                    v[BakalAiRules.VNoPick]++;
                }
                else
                {
                    var d = BakalAiRules.SlotDef(Boss.Phase == 2 ? 2 : 1, pick);

                    if (d == null)
                    {
                        v[BakalAiRules.VSkipped]++;
                        Emit("BakalAiSkip", Boss.Position, pick, -1);
                    } // stage 1: not built (INDEX.md)
                    else if (BakalCooling(pick))
                    {
                        v[BakalAiRules.VCoolWaits]++;
                    } // the tree's 0 / 1 / 7 -> 2 fallback does not check slot 2
                    else
                    {
                        BeginBakalAct(d, t);
                        return;
                    }
                }
            }

            // PROJECT RULE walk (see the header)
            if (!BakalInArea(t, 250, 50, 15, 15))
            {
                var s = BakalPx(Boss.Position);
                var q = BakalPx(t.Position);
                float side = s.x >= q.x ? 1 : -1;
                var goal = BakalWorld(q.x + side * BakalAiRules.KeepRangePx, q.y);
                var delta = goal - Boss.Position;

                if (delta.sqrMagnitude > .0004f)
                {
                    Boss.Position = ArenaMove(
                        Boss.Position,
                        Boss.Position + delta.normalized * Mathf.Min(delta.magnitude, BakalAiRules.WalkSpeed * FixedStep));
                    v[BakalAiRules.VWalking] = 1;
                }
                else
                {
                    v[BakalAiRules.VWalking] = 0;
                }
            }
            else
            {
                v[BakalAiRules.VWalking] = 0;
            }
        }

        // QA / tests / the client's pattern keys: start the built action of this attack slot in the current phase now (false = not built)
        public bool ForceBakalAct(int slot)
        {
            if (!BakalAiActive)
            {
                return false;
            }

            var d = BakalAiRules.SlotDef(Boss.Phase == 2 ? 2 : 1, slot);

            if (d == null)
            {
                return false;
            }

            if (BakalAiVar[BakalAiRules.VPhaseInit] != Boss.Phase)
            {
                UpdateBakalAi();
            }

            EndBakalAct();
            BeginBakalAct(d, BakalTarget());
            return true;
        }

        public int BakalAiCount(int slotVar) => BakalAiVar[slotVar];
        public bool BakalAiWalking => BakalAiVar[BakalAiRules.VWalking] != 0 && BakalAiVar[BakalAiRules.VAct] < 0;

        void BeginBakalAct(BakalActDef d, PlayerState t)
        {
            var v = BakalAiVar;

            if (d.Slot >= 0)
            {
                BakalStartCool(d.Slot);
                v[BakalAiRules.VStarts]++;

                if (d.Slot < BakalAiRules.CoolSlots)
                {
                    v[BakalAiRules.VSlotStarts + d.Slot]++;
                }
            }

            v[BakalAiRules.VAct] = d.Id;
            v[BakalAiRules.VTick] = TickIndex;
            v[BakalAiRules.VHits] = 0;
            v[BakalAiRules.VResets] = 0;
            v[BakalAiRules.VMoveIdx] = -1;
            v[BakalAiRules.VWalking] = 0;
            BakalActFresh();

            if (d.Face && t != null && Math.Abs(t.Position.x - Boss.Position.x) > .001f)
            {
                v[BakalAiRules.VFacing] = t.Position.x > Boss.Position.x ? 1 : -1;
            }

            v[BakalAiRules.VChaserTarget] = -1;
            Boss.PatternName = d.Name;
            Emit("BakalAct", Boss.Position, d.Id, -1);
            StepBakalAct();
        }

        void EndBakalAct()
        {
            var v = BakalAiVar;
            v[BakalAiRules.VAct] = -1;
            v[BakalAiRules.VMoveIdx] = -1;
            v[BakalAiRules.VChaserTarget] = -1;
            BakalActFresh();
            v[BakalAiRules.VBossZ] = 0;
        }

        // per-action state that a new action (also a chained / restarted etc action) starts without
        void BakalActFresh()
        {
            var v = BakalAiVar;
            v[BakalAiRules.VVelX] = 0;
            v[BakalAiRules.VVelY] = 0;
            v[BakalAiRules.VWarp] = 0;
            v[BakalAiRules.VFlags] = 0;
            v[BakalAiRules.VOnce] = 0;
            v[BakalAiRules.VOnce2] = 0;
            v[BakalAiRules.VSmOn] = 0;
            v[BakalAiRules.VGrab] = -1;
            v[BakalAiRules.VTimerNext] = 0;
            v[BakalAiRules.VResetNext] = 0;
        }

        // SET CUSTOM ACTION to an etc action (z, the saved target, LoopCount, attack_distance / target_angle carry over)
        void BakalChain(int id)
        {
            var v = BakalAiVar;
            var n = BakalAiRules.Def(id);
            int z = v[BakalAiRules.VBossZ];
            v[BakalAiRules.VAct] = -1;
            v[BakalAiRules.VMoveIdx] = -1;
            BakalActFresh();
            v[BakalAiRules.VBossZ] = z;

            if (n == null)
            {
                v[BakalAiRules.VBossZ] = 0;
                return;
            }

            v[BakalAiRules.VAct] = n.Id;
            v[BakalAiRules.VTick] = TickIndex;
            v[BakalAiRules.VHits] = 0;
            v[BakalAiRules.VResets] = 0;
            Boss.PatternName = n.Name;
            Emit("BakalAct", Boss.Position, n.Id, -1);
            StepBakalAct();
        }

        // a stagger (neutralize) ends a running action unless it is [UNINTERRUPTIBLE] (ENGINE-Q: neutralize can't cut UNINTERRUPTIBLE)
        void StepBakalActFrozen()
        {
            if (BakalAiActive && BakalAiVar[BakalAiRules.VAct] >= 0 && !PhaseTransitionActive)
            {
                var d = BakalAiDef;

                if (d != null && d.Uninterruptible)
                {
                    StepBakalAct();
                }
            }
        }

        void BakalAiStaggered()
        {
            var d = BakalAiDef;

            if (d != null && !d.Uninterruptible)
            {
                EndBakalAct();
            }
        }

        void StepBakalAct()
        {
            var v = BakalAiVar;
            var d = BakalAiDef;

            if (d == null)
            {
                EndBakalAct();
                return;
            }

            int h = d.Handle;
            var clip = MonsterPoseClips.Clip(h);

            if (clip == null)
            {
                EndBakalAct();
                return;
            }

            float ms = BakalAiMs, prev = ms - FixedStep * 1000f, cms = ms - v[BakalAiRules.VWarp], cprev = prev - v[BakalAiRules.VWarp];

            // MOVE TO TARGET EX velocity (map px / s) and the script move (BakalAi2.cs)
            if (v[BakalAiRules.VVelX] != 0 || v[BakalAiRules.VVelY] != 0)
            {
                Boss.Position = ArenaMove(
                    Boss.Position,
                    Boss.Position + new Vector2(
                        v[BakalAiRules.VVelX] / BakalAiRules.PxX / 60f,
                        -v[BakalAiRules.VVelY] / BakalAiRules.PxY / 60f));
            }

            if (v[BakalAiRules.VSmOn] != 0 && ms >= v[BakalAiRules.VSmA])
            {
                float A = v[BakalAiRules.VSmA], B = v[BakalAiRules.VSmB];
                float u = B > A ? Mathf.Clamp((ms - A) / (B - A), 0f, 1f) : 1f;
                int ty = v[BakalAiRules.VSmType];
                float w = ty == 1 ? 2f * u - u * u : ty == 2 ? (float)Math.Sqrt(Math.Max(0, 1 - (u - 1) * (u - 1))) : u;
                var from = BakalAiFixedToWorld(v[BakalAiRules.VSmFromX], v[BakalAiRules.VSmFromY]);
                var to = BakalAiFixedToWorld(v[BakalAiRules.VSmToX], v[BakalAiRules.VSmToY]);
                Boss.Position = ArenaMove(Boss.Position, from + (to - from) * w);
                v[BakalAiRules.VBossZ] = (int)Math.Round(v[BakalAiRules.VSmFromZ] + (v[BakalAiRules.VSmToZ] - v[BakalAiRules.VSmFromZ]) * w);

                if (u >= 1f)
                {
                    v[BakalAiRules.VSmOn] = 0;
                    int nx = v[BakalAiRules.VSmNext];

                    if (nx != 0)
                    {
                        BkMoveEnd(nx, ms);
                    }
                }
            }

            bool Crossed(int at) => at >= 0 && ms >= at && (prev < at || TickIndex == v[BakalAiRules.VTick] && at == 0);

            // warnings: record the origin when created (two per action at most)
            for (int k = 0, wi = 0; k + 7 < d.Warns.Length; k += 8, wi++)
            {
                if (!Crossed(d.Warns[k]))
                {
                    continue;
                }

                int ix = wi == 0 ? BakalAiRules.VW0X : BakalAiRules.VW1X;
                v[ix] = BakalAiFixed(Boss.Position.x);
                v[ix + 1] = BakalAiFixed(Boss.Position.y);
            }

            if (d.Phase == 2 && d.Slot == 3)
            {
                BakalTackleStep(ms, prev);
            }
            else if (v[BakalAiRules.VMoveIdx] >= 0)
            {
                int k = v[BakalAiRules.VMoveIdx] * 5;
                float a = MonsterPoseClips.MsBeforeFrame(h, d.Moves[k + 1]), b = MonsterPoseClips.MsBeforeFrame(h, d.Moves[k + 2] + 1);

                if (cms >= a && b > a)
                {
                    float u = (cms - a) / (b - a);
                    var from = BakalAiFixedToWorld(v[BakalAiRules.VMoveFromX], v[BakalAiRules.VMoveFromY]);
                    var to = from + new Vector2(BakalAiFacing * d.Moves[k + 3] / BakalAiRules.PxX, 0f);
                    Boss.Position = ArenaMove(Boss.Position, from + (to - from) * BakalAiRules.Ease(d.Moves[k + 4], u));

                    if (u >= 1f)
                    {
                        v[BakalAiRules.VMoveIdx] = -1;
                    }
                }
            }

            // INTERPOLATION MOVE TARGET records (after the running move took this tick's step)
            for (int k = 0, mi = 0; k + 4 < d.Moves.Length; k += 5, mi++)
            {
                if (!Crossed(d.Moves[k]))
                {
                    continue;
                }

                v[BakalAiRules.VMoveIdx] = mi;
                v[BakalAiRules.VMoveFromX] = BakalAiFixed(Boss.Position.x);
                v[BakalAiRules.VMoveFromY] = BakalAiFixed(Boss.Position.y);
            }

            // [ATTACKRECT] RESET (CHECK TIME n repeats when elapsed > n k)
            if (d.ResetMs > 0)
            {
                int r = ms <= 0 ? 0 : (int)((ms - 0.001f) / d.ResetMs);

                if (r != v[BakalAiRules.VResets])
                {
                    v[BakalAiRules.VResets] = r;
                    v[BakalAiRules.VHits] = 0;
                }
            }

            // stage 2 per-action script (object spawns, chases, conditional chains)
            if (BakalScript(d, ms, prev, cms, cprev))
            {
                return;
            }

            cms = ms - v[BakalAiRules.VWarp];
            // body [ATTACK BOX]es of the frame shown now
            int f = MonsterPoseClips.FrameAt(h, cms, d.Loop), bi = Array.IndexOf(d.BoxFrames, f);

            if (bi >= 0 && (d.Loop || cms < MonsterPoseClips.TotalMs(h)))
            {
                BakalBodyHits(d, d.Boxes[bi]);
            }

            if (d.RestartMs >= 0 && Crossed(d.RestartMs))
            {
                BakalStartCool(d.Cool);
            }

            if (d.NextId >= 0 && cms >= d.NextAtMs)
            {
                BakalChain(d.NextId);
                return;
            }

            if (!d.Loop && cms >= MonsterPoseClips.TotalMs(h))
            {
                EndBakalAct();
            }
        }

        // P2 A3 Attack_Tackle_1: chaser 109109989 at f1 (120 ms) 1000 px ahead, y snapped to the player with the smallest |dy|, following that player
        //  (SET MOVE PARENT WITH AXIS 1 1 1) for 600 ms, then frozen; f6..f7 (1080..1440) INTERPOLATION to the chaser (ACCEL, OFFSET 0), then
        //  NEXT BEHAVIOR 3 = f8..f9 (1440..1800) 200 px forward ACCEL (NEXT BEHAVIOR tick = the move's end, U22 reading).
        void BakalTackleStep(float ms, float prev)
        {
            var v = BakalAiVar;
            int h = BakalAiDef.Handle;

            if (ms >= 120 && prev < 120)
            {
                var at = Boss.Position + new Vector2(BakalAiFacing * 1000f / BakalAiRules.PxX, 0f);
                PlayerState best = null;
                float bd = float.MaxValue;

                for (int i = 0; i < Players.Count; i++)
                {
                    var q = Players[i];

                    if (q.Hp <= 0 || q.Departed || q.RoomId != BossRoomId)
                    {
                        continue;
                    }

                    float dy = Math.Abs(BakalPx(q.Position).y - BakalPx(at).y);

                    if (dy < bd)
                    {
                        bd = dy;
                        best = q;
                    }
                }

                if (best != null)
                {
                    at = new Vector2(at.x, best.Position.y);
                }

                v[BakalAiRules.VChaserX] = BakalAiFixed(at.x);
                v[BakalAiRules.VChaserY] = BakalAiFixed(at.y);
                v[BakalAiRules.VChaserTarget] = best != null ? best.Id : -1;

                if (best != null)
                {
                    v[BakalAiRules.VChaserDX] = BakalAiFixed(at.x - best.Position.x);
                    v[BakalAiRules.VChaserDY] = BakalAiFixed(at.y - best.Position.y);
                }
            }

            if (ms >= 120 && ms < 720 && v[BakalAiRules.VChaserTarget] >= 0)
            {
                PlayerState p = null;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Id == v[BakalAiRules.VChaserTarget])
                    {
                        p = Players[i];
                    }
                }

                if (p != null)
                {
                    v[BakalAiRules.VChaserX] = BakalAiFixed(p.Position.x) + v[BakalAiRules.VChaserDX];
                    v[BakalAiRules.VChaserY] = BakalAiFixed(p.Position.y) + v[BakalAiRules.VChaserDY];
                }
            }

            float a6 = MonsterPoseClips.MsBeforeFrame(h, 6),
                b7 = MonsterPoseClips.MsBeforeFrame(h, 8),
                b9 = MonsterPoseClips.MsBeforeFrame(
                h,
                10);

            if (ms >= a6 && prev < a6)
            {
                v[BakalAiRules.VMoveFromX] = BakalAiFixed(Boss.Position.x);
                v[BakalAiRules.VMoveFromY] = BakalAiFixed(Boss.Position.y);
            }

            if (ms >= a6 && ms < b7 + FixedStep * 1000f)
            {
                float u = (ms - a6) / (b7 - a6);
                var from = BakalAiFixedToWorld(v[BakalAiRules.VMoveFromX], v[BakalAiRules.VMoveFromY]);
                Boss.Position = ArenaMove(Boss.Position, from + (BakalAiChaser - from) * BakalAiRules.Ease(1, u));

                if (u >= 1f)
                {
                    v[BakalAiRules.VMoveFromX] = BakalAiFixed(Boss.Position.x);
                    v[BakalAiRules.VMoveFromY] = BakalAiFixed(Boss.Position.y);
                }
            }
            else if (ms >= b7 && ms < b9 + FixedStep * 1000f)
            {
                float u = (ms - b7) / (b9 - b7);
                var from = BakalAiFixedToWorld(v[BakalAiRules.VMoveFromX], v[BakalAiRules.VMoveFromY]);
                Boss.Position = ArenaMove(
                    Boss.Position,
                    from + new Vector2(BakalAiFacing * 200f / BakalAiRules.PxX, 0f) * BakalAiRules.Ease(1, u));
            }
        }
        RaidDamageBoxes.Box[] bakalBoxes;

        void BakalBodyHits(BakalActDef d, short[] boxes)
        {
            var s = BakalPx(Boss.Position);
            int dir = BakalAiFacing;

            if (bakalBoxes == null)
            {
                bakalBoxes = new RaidDamageBoxes.Box[8];
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << (p.Id & 31);

                if ((BakalAiVar[BakalAiRules.VHits] & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoomId)
                {
                    continue;
                }

                if (d.Id == 1119 && BakalBarrierProtects(p))
                {
                    continue; // 2026-12-01 MP3_4: the emblem barrier (BakalMainsP1.cs)
                }

                var q = BakalPx(p.Position);
                float pz = p.JumpHeight * BakalAiRules.HeightPx;
                int n = PlayerDamageBoxes(p, bakalBoxes);
                bool hit = false;

                for (int b = 0; b + 5 < boxes.Length && !hit; b += 6)
                {
                    float w = boxes[b + 3],
                        ax = dir > 0
                        ? s.x + boxes[b]
                        : s.x - boxes[b] - w,
                        ay = s.y + boxes[b + 1],
                        az = boxes[b + 2] + BakalAiVar[BakalAiRules.VBossZ],
                        ad = boxes[b + 4],
                        ah = boxes[b + 5];

                    for (int k = 0; k < n; k++)
                    {
                        var db = bakalBoxes[k];
                        float bx = q.x + db.X, by = q.y + db.Y, bz = pz + db.Z;

                        if (ax + w >= bx && bx + db.W >= ax && ay + ad >= by && by + db.D >= ay && az + ah >= bz && bz + db.H >= az)
                        {
                            hit = true;
                            break;
                        }
                    }
                }

                if (!hit)
                {
                    continue;
                }

                BakalAiVar[BakalAiRules.VHits] |= bit;

                if (d.Id == 1101)
                {
                    BakalAiVar[BakalAiRules.VFlags] |= 4;                                            // ON ATTACK SUCCESS (DashPunch_1_3)
                }

                if (d.Id == 2129 && BakalAiVar[BakalAiRules.VGrab] < 0)
                {
                    BakalAiVar[BakalAiRules.VGrab] = p.Id;          // BEGIN GRAB (WildCannon_1_1)
                }

                if (float.IsNaN(d.Bonus))
                {
                    Emit("BakalHitNoDamage", p.Position, d.Id, p.Id);
                    continue;
                }           // default attack info (U4)
                float end = 0;
                var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, DragonEngineBonus(d.Bonus), d.Name);
                z.TargetId = p.Id;
                z.SourceAction = d.Id;
                AddEnemy(z, 0, ref end);
                z.RoomId = BossRoomId;
                Emit("BakalHit", p.Position, d.Id, p.Id);
            }
        }
    }
}
