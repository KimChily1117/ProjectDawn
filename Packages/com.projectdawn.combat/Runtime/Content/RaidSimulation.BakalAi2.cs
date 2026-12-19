#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-30 Bakal ORIGINAL patterns, stage 2: the remaining normal attacks (P1 DashPunch / ShoulderTackle / DashFloorPunch / DashRandomAtk /
    //  CastMeteo, P2 Meteor_1 / TackleBreath / WildCannon / Jump / TimeBomb) and every action's object spawns (fire makers, pillars, floors).
    //  Specs: Research/bakal-patterns-20261130/P1-NORMAL-SPEC.md 5, 8, 9, 10 / P2-NORMAL-SPEC.md A0-A15 / MAIN-PATTERNS-INVENTORY.md 1.7, B.7.
    //   trunc(cos(angle) * a), y = trunc(sin(angle) * b) px/s, z 0, set once per call (the movement component's axis setter). SET SPEED MULTIPLE
    //   CONTROL 0.5 = current velocity x 0.5 (EQ-MOVE-HIT 4-2). Project reading (미확인): the velocity ends with the action.
    //  Readings kept from stage 1: [FRAME] n fires once per action at the first tick whose clip frame >= n (a skipped short frame still fires);
    //   [FRAME SET] fires on every loop pass; SET FRAME rewinds the clip without clearing the once flags (EQ-TRIGGER 0; U5 -> data reading);
    //   ON ATTACK SUCCESS = this action's body hit a player this tick; same-action SET CUSTOM ACTION = a restart (U4).
    public partial class RaidSimulation
    {
        static short[] Sb(params short[] v) => v;

        public static void AddBakalStage2Defs(System.Collections.Generic.List<BakalActDef> l)
        {
            // ---- phase 1 ----
            // 5-1 Attack_DashPunch_1 (slot 4) bonus 150, no SET DIRECTION; warning (no TYPE) PARENT 95 / 5 500 x 100 1200 + 200; f11 (2666) -> etc 0
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 4,
                Cool = 4,
                Name = "Attack_DashPunch_1",
                Clip = "bakal1/attack_dashpunch_1/bakalwarstomp_body",
                Art = "p1_dashpunch1",
                Bonus = 150,
                Face = false,
                BoxFrames = new[] { 8 },
                Boxes = new[] { Sb(-165, -40, 0, 499, 80, 193, -103, -60, 0, 384, 130, 228) },
                Warns = new[] { 0, 95, 5, 500, 100, 1200, 200, 1 },
                NextId = 1100,
                NextAtMs = 2666
            });
            // 5-2 Attack_DashPunch_1_2 (etc 0) chase loop, no boxes; ends at dungeonTime + 1000 -> etc 1 (script)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = -1,
                Cool = 4,
                Id = 1100,
                Name = "Attack_DashPunch_1_2",
                Clip = "bakal1/attack_dashpunch_1_2/dashattack02_body",
                Art = "p1_dashpunch12",
                Face = true,
                Loop = true
            });
            // 5-3 Attack_DashPunch_1_3 (etc 1) bonus 500, one hit; f0 SET DIRECTION, move f4..f5 150 ACCEL, warning BOX 1000 x 100 1000 + 200 (rest: script)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = -1,
                Cool = 4,
                Id = 1101,
                Name = "Attack_DashPunch_1_3",
                Clip = "bakal1/attack_dashpunch_1_3/dashattack03_body",
                Art = "p1_dashpunch13",
                Bonus = 500,
                BoxFrames = new[] { 5, 6, 7, 8 },
                Boxes = new[]
                {
                    Sb(-50, -50, 0, 143, 100, 220),
                    Sb(-50, -50, 0, 212, 100, 220),
                    Sb(-50, -50, 0, 663, 100, 332),
                    Sb(-50, -50, 0, 212, 100, 220)
                },
                Moves = new[] { 0, 4, 5, 150, 1 },
                Warns = new[] { 0, 0, 0, 1000, 100, 1000, 200, 0 }
            });
            // 8-1 Attack_ShoulderTackle_1 (slot 7) chase loop; CHECK TIME 1000 -> etc 2 (script)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 7,
                Cool = 7,
                Name = "Attack_ShoulderTackle_1",
                Clip = "bakal1/attack_shouldertackle_1/attack_shouldertackle_1",
                Art = "p1_shtackle1",
                Face = true,
                Loop = true
            });
            // 8-2 Attack_ShoulderTackle_1_2 (etc 2) bonus -60, RESET 300, boxes f6-f9; dash to the saved target f6..f9, 100 px f10..f14; x3 (script)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = -1,
                Cool = 7,
                Id = 1102,
                Name = "Attack_ShoulderTackle_1_2",
                Clip = "bakal1/attack_shouldertackle_1_2/shouldertackle_body",
                Art = "p1_tackle",
                Bonus = -60,
                ResetMs = 300,
                Face = false,
                BoxFrames = new[] { 6, 7, 8, 9 },
                Boxes = new[]
                {
                    Sb(-93, -20, 0, 234, 40, 282),
                    Sb(-93, -20, 0, 234, 40, 282),
                    Sb(-93, -20, 0, 234, 40, 282),
                    Sb(-93, -20, 0, 234, 40, 282)
                },
                Moves = new[] { 1360, 10, 14, 100, 1 }
            });
            // 9 Attack_DashFloorPunch_1 (slot 8): no body box; warning (no TYPE) PARENT 400 / 0 550 x 100 900 + 200; RESTART COOLTIME 8 at f10 (3640)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 8,
                Cool = 8,
                Name = "Attack_DashFloorPunch_1",
                Clip = "bakal1/attack_dashfloorpunch_1/dashfloorpunch_07",
                Art = "p1_floorpunch",
                Face = false,
                Warns = new[] { 0, 400, 0, 550, 100, 900, 200, 1 },
                RestartMs = 3640
            });
            // 10 Attack_DashRandomAtk (slot 13): chase 500 ms then SET ATTACK ACTION rs(0..3) (script)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 13,
                Cool = 13,
                Name = "Attack_DashRandomAtk",
                Clip = "bakal1/attack_dashrandomatk/attack_dashrandomatk",
                Art = "p1_dashrandom",
                Face = true,
                Loop = true
            });
            // 1.7 Attack_CastMeteo_1 (attack 5, proc-forced every 15 s): ON SET ACTION SET DIRECTION TO TARGET; f0 side-room meteors, f7 marks (script)
            l.Add(new BakalActDef
            {
                Phase = 1,
                Slot = 5,
                Cool = 5,
                Name = "Attack_CastMeteo_1",
                Clip = "bakal1/attack_castmeteo_1/mainpattern01casting_body",
                Art = "p1_castmeteo",
                Face = true
            });
            // ---- phase 2 ----
            // A5 Attack_Meteor_1 (slot 5): no boxes; meteospawner shots at 0 / 120 / 150 / 300 / 450 ms (script)
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 5,
                Cool = 5,
                Name = "Attack_Meteor_1",
                Clip = "bakal2/attack_meteor_1/attack_meteor_1",
                Art = "p2_meteor",
                Face = false
            });
            // A6a Attack_TackleBreath_1 (slot 6) bonus 150; boxes f13-f15, f24; warnings f1 at the random target (700 x 100 1800 + 200), f15 PARENT 120 / 20 600 x 100
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 6,
                Cool = 6,
                Name = "Attack_TackleBreath_1",
                Clip = "bakal2/attack_tacklebreath_1/effect/bakalbreathtacklejumpattack_54",
                Art = "p2_tbreath1",
                Bonus = 150,
                Face = false,
                BoxFrames = new[] { 13, 14, 15, 24 },
                Boxes = new[]
                {
                    TbBox,
                    TbBox,
                    TbBox,
                    Sb(-170, 0, 0, 580, 40, 200, -130, -25, 0, 500, 90, 200, -100, -40, 0, 440, 120, 200, -30, -55, 0, 300, 150, 200)
                },
                Warns = new[] { 90, 0, 0, 700, 100, 1800, 200, 1, 2130, 120, 20, 600, 100, 1000, 200, 1 },
                NextId = 2105,
                NextAtMs = 4342
            });
            // A6b Attack_TackleBreath_1_1 (etc 5) bonus -50, RESET 300; turn around, chaser, dash f5..f8 (script); f12 (2020) -> etc 6
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 6,
                Id = 2105,
                Name = "Attack_TackleBreath_1_1",
                Clip = "bakal2/attack_tacklebreath_1_1/attack_tacklebreath_body",
                Art = "p2_tbreath11",
                Bonus = -50,
                ResetMs = 300,
                Face = false,
                BoxFrames = new[] { 5, 6, 7, 8 },
                Boxes = new[]
                {
                    Sb(-31, -50, 0, 182, 100, 269),
                    Sb(-31, -50, 0, 182, 100, 269),
                    Sb(-31, -50, 0, 174, 100, 269),
                    Sb(-31, -50, 0, 242, 100, 216)
                },
                NextId = 2106,
                NextAtMs = 2020
            });
            // A6c Attack_TackleBreath_1_2 (etc 6) [UNINTERRUPTIBLE] bonus 75, RESET 300; turn around; warning BOX PARENT 0 / 15 1200 x 185 1200 + 0; move f10..f15 -25 ACCEL; RESTART 6 at f21
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 6,
                Id = 2106,
                Name = "Attack_TackleBreath_1_2",
                Clip = "bakal2/attack_tacklebreath_1_2/bakalbreathtacklebreathburst_body",
                Art = "p2_tbreath12",
                Bonus = 75,
                ResetMs = 300,
                Face = false,
                Uninterruptible = true,
                BoxFrames = new[] { 10, 11, 12, 13, 14, 15 },
                Boxes = new[]
                {
                    Sb(96, -75, 0, 600, 180, 340),
                    Sb(96, -75, 0, 637, 180, 340),
                    Sb(96, -75, 0, 1055, 180, 340),
                    Sb(96, -75, 0, 1067, 180, 340),
                    Sb(96, -75, 0, 1073, 180, 340),
                    Sb(96, -75, 0, 1104, 180, 340)
                },
                Moves = new[] { 1260, 10, 15, -25, 1 },
                Warns = new[] { 90, 0, 15, 1200, 185, 1200, 0, 0 },
                RestartMs = 3120
            });
            // A13a Attack_WildCannon_1 (slot 13) [UNINTERRUPTIBLE]; boxes f14-f17 with the default attack info (damage 미확인 U4 -> no damage); f18 (2400) -> etc 29
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 13,
                Cool = 13,
                Name = "Attack_WildCannon_1",
                Clip = "bakal2/attack_wildcannon_1/wildcannonstart_body",
                Art = "p2_cannon1",
                Bonus = float.NaN,
                Uninterruptible = true,
                BoxFrames = new[] { 14, 15, 16, 17 },
                Boxes = new[]
                {
                    Sb(0, -60, 0, 183, 120, 345),
                    Sb(0, -60, 0, 183, 120, 345),
                    Sb(0, -60, 0, 183, 120, 400),
                    Sb(0, -60, 0, 140, 120, 420)
                },
                Warns = new[] { 1160, 0, 0, 950, 140, 1800, 100, 0 },
                NextId = 2129,
                NextAtMs = 2400
            });
            // A13b Attack_WildCannon_1_1 (etc 29) [UNINTERRUPTIBLE] bonus -50, one hit + BEGIN GRAB; f17 (1290) -> etc 44
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 13,
                Id = 2129,
                Name = "Attack_WildCannon_1_1",
                Clip = "bakal2/attack_wildcannon_1_1/attack_wildcannon_1_1",
                Art = "p2_cannon11",
                Bonus = -50,
                Face = false,
                Uninterruptible = true,
                BoxFrames = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 },
                Boxes = new[] { WcA, WcA, WcB, WcB, WcB, WcB, WcB, WcB, WcB, WcB, WcB, WcB, WcB, WcB },
                NextId = 2144,
                NextAtMs = 1290
            });
            // A13c Attack_WildCannon_1_2 (etc 44) [UNINTERRUPTIBLE] bonus 50; warning (no TYPE) 700 x 100 1140 + 200; boxes f7-f8; resets 1210 / 1360 / 1510
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 13,
                Id = 2144,
                Name = "Attack_WildCannon_1_2",
                Clip = "bakal2/attack_wildcannon_1_2/attack_wildcannon_1_2",
                Art = "p2_cannon12",
                Bonus = 50,
                Face = false,
                Uninterruptible = true,
                BoxFrames = new[] { 7, 8 },
                Boxes = new[] { Wc2, Wc2 },
                Warns = new[] { 0, 0, 0, 700, 100, 1140, 200, 1 }
            });
            // A14a Attack_Jump_1 (slot 14) [UNINTERRUPTIBLE]; jumptarget; warning (no TYPE) at it 500 x 100 1100 + 200; f7 (1200) -> etc 30
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = 14,
                Cool = 14,
                Name = "Attack_Jump_1",
                Clip = "bakal2/attack_jump_1/attack_jump_1",
                Art = "p2_jump",
                Face = false,
                Uninterruptible = true,
                Warns = new[] { 120, 0, 0, 500, 100, 1100, 200, 1 },
                NextId = 2130,
                NextAtMs = 1200
            });
            // A14b Attack_Jump_1_1 (etc 30) [UNINTERRUPTIBLE]; boxes f1 / f2; Attack_Jump_1_1 defined twice (150 / 100, U5) -> the first (150) used, 미확인
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = 14,
                Id = 2130,
                Name = "Attack_Jump_1_1",
                Clip = "bakal2/attack_jump_1_1/attack_jump_1_1",
                Art = "p2_jumpland",
                Bonus = 150,
                Face = false,
                Uninterruptible = true,
                BoxFrames = new[] { 1, 2 },
                Boxes = new[] { JumpF1, JumpF2 },
                RestartMs = 1400
            });
            // B.7 Attack_TimeBomb_1 (etc 2, proc every 15 s): f0 side-room meteors, f7 nobody-here meteor, f8 marks (script)
            l.Add(new BakalActDef
            {
                Phase = 2,
                Slot = -1,
                Cool = -1,
                Id = 2102,
                Name = "Attack_TimeBomb_1",
                Clip = "bakal2/attack_timebomb_1/attack_timebomb_1",
                Art = "p2_timebomb",
                Face = true
            });
        }
        static readonly short[] TbBox = Sb(
            -230,
            30,
            0,
            700,
            40,
            349,
            -180,
            0,
            0,
            600,
            102,
            349,
            -130,
            -20,
            0,
            500,
            140,
            349,
            -80,
            -35,
            0,
            400,
            170,
            349,
            20,
            -45,
            0,
            200,
            190,
            349);
        static readonly short[] WcA = Sb(-100, -70, 0, 360, 140, 270), WcB = Sb(0, -70, 0, 260, 140, 270);
        static readonly short[] Wc2 = Sb(
            -200,
            -85,
            0,
            400,
            170,
            500,
            -250,
            -70,
            0,
            500,
            140,
            500,
            -150,
            -90,
            0,
            300,
            180,
            500,
            -50,
            -100,
            0,
            100,
            197,
            500,
            -300,
            -50,
            0,
            600,
            100,
            500,
            -340,
            -20,
            0,
            680,
            40,
            500);
        static readonly short[] JumpF2 = Sb(
            50,
            -34,
            -50,
            100,
            132,
            100,
            -49,
            -22,
            -55,
            299,
            102,
            114,
            -87,
            -14,
            -50,
            372,
            86,
            100,
            3,
            -37,
            -64,
            199,
            133,
            130,
            50,
            15,
            -50,
            100,
            30,
            100,
            50,
            15,
            -67,
            100,
            30,
            139,
            -129,
            15,
            -26,
            459,
            30,
            57,
            -140,
            15,
            -14,
            483,
            30,
            31);
        static readonly short[] JumpF1 = Sb(50, -34, -50, 100, 132, 100, -49, -22, -55, 299, 102, 114, -87, -14, -50, 372, 86, 100, 3, -37, -64, 199, 133, 130,
         50, 15, -50, 100, 30, 100, 50, 15, -50, 100, 30, 100, 50, 15, -50, 100, 30, 100, 50, 15, -50, 100, 30, 100, 50, 15, -50, 100, 30, 100, 50, 15, -50, 100, 30, 100, 50, 15, -50, 100, 30, 100,
         50, 15, -67, 100, 30, 139, -129, 15, -26, 459, 30, 57, -140, 15, -14, 483, 30, 31);
        // side-room dummies 109105647 (maps 100007430-433 / 435-438, rooms 0-3 / 5-8), map px relative to the room origin 670 / 310 (phase 2 rooms:
        //  the meteor is created at the room's mapposdummy = the origin -> 0 / 0)
        static readonly short[] SideDummyX =
        {
            654 - 670,
            638 - 670,
            638 - 670,
            689 - 670,
            0,
            732 - 670,
            702 - 670,
            625 - 670,
            729 - 670
        },
            SideDummyY = { 280 - 310, 288 - 310, 288 - 310, 296 - 310, 0, 307 - 310, 313 - 310, 307 - 310, 307 - 310 };

        // ---------------- script helpers ----------------
        bool BkF(BakalActDef d, int f, float cms)
        {
            var v = BakalAiVar;

            if (f >= 31 || (v[BakalAiRules.VOnce] & (1 << f)) != 0)
            {
                return false;
            }

            if (cms < MonsterPoseClips.MsBeforeFrame(d.Handle, f))
            {
                return false;
            }

            v[BakalAiRules.VOnce] |= 1 << f;
            return true;
        }

        // a custom once-event bit (DELAY DO BEHAVIOR times, timers)
        bool BkE(int bit, bool cond)
        {
            var v = BakalAiVar;

            if (!cond || (v[BakalAiRules.VOnce2] & (1 << bit)) != 0)
            {
                return false;
            }

            v[BakalAiRules.VOnce2] |= 1 << bit;
            return true;
        }

        // [FRAME SET] on a looping clip: the frame's start crossed this tick on any pass
        bool BkFrameSet(BakalActDef d, int f, float cms, float cprev)
        {
            long tot = MonsterPoseClips.TotalMs(d.Handle);

            if (tot <= 0)
            {
                return false;
            }

            int st = MonsterPoseClips.MsBeforeFrame(d.Handle, f);

            if (TickIndex == BakalAiVar[BakalAiRules.VTick])
            {
                return st == 0;
            }

            double a = Math.Floor((cms - st) / (double)tot), b = Math.Floor((cprev - st) / (double)tot);
            return cms >= st && a > b;
        }
        Vector2 BkBossPx => BakalPx(Boss.Position);
        int BkDir => BakalAiFacing;

        void BkFace(PlayerState t)
        {
            if (t != null && Math.Abs(t.Position.x - Boss.Position.x) > .001f)
            {
                BakalAiVar[BakalAiRules.VFacing] = t.Position.x > Boss.Position.x ? 1 : -1;
            }
        }

        PlayerState BkPlayer(int id)
        {
            if (id < 0)
            {
                return null;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    return Players[i];
                }
            }

            return null;
        }

        PlayerState BkRandomRoomPlayer()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.RoomId == BossRoomId)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.RoomId == BossRoomId)
                {
                    if (k == 0)
                    {
                        return q;
                    }

                    k--;
                }
            }

            return null;
        }

        // [MOVE TO TARGET EX] a b c d (header)
        void BkMoveToTargetEx(int a, int b, int c, int dd)
        {
            var t = BakalTarget();

            if (t == null)
            {
                return;
            }

            var s = BkBossPx;
            var q = BakalPx(t.Position);
            int dir = BkDir;
            int cx = (int)Math.Round(q.x) + (dir > 0
                ? c
                : -c),
                cy = (int)Math.Round(q.y) + dd,
                sx = (int)Math.Round(s.x),
                sy = (int)Math.Round(s.y);
            float fdx = cx - sx, fdy = (cy - sy) * 100f / 29f;
            int deg = (int)(Math.Atan2(fdy, fdx) * 57.2958);
            int ang = ((360 + deg) % 360 + 360) % 360;
            double r = ang * 0.0174533;
            BakalAiVar[BakalAiRules.VVelX] = (int)(Math.Cos(r) * a);
            BakalAiVar[BakalAiRules.VVelY] = (int)(Math.Sin(r) * b);
        }

        void BkSpeedHalf()
        {
            BakalAiVar[BakalAiRules.VVelX] = (int)(BakalAiVar[BakalAiRules.VVelX] * .5f);
            BakalAiVar[BakalAiRules.VVelY] = (int)(BakalAiVar[BakalAiRules.VVelY] * .5f);
        }

        // script move: absolute destination (world) + z (px) over real ms [a, b]; type 0 linear / 1 ACCEL / 2 EASING CIRC OUT (U6 reading); next = code run at the end
        void BkMove(Vector2 to, int toZ, float a, float b, int type, int next = 0)
        {
            var v = BakalAiVar;
            v[BakalAiRules.VSmOn] = 1;
            v[BakalAiRules.VSmFromX] = BakalAiFixed(Boss.Position.x);
            v[BakalAiRules.VSmFromY] = BakalAiFixed(Boss.Position.y);
            v[BakalAiRules.VSmFromZ] = v[BakalAiRules.VBossZ];
            v[BakalAiRules.VSmToX] = BakalAiFixed(to.x);
            v[BakalAiRules.VSmToY] = BakalAiFixed(to.y);
            v[BakalAiRules.VSmToZ] = toZ;
            v[BakalAiRules.VSmA] = (int)Math.Round(a);
            v[BakalAiRules.VSmB] = (int)Math.Round(b);
            v[BakalAiRules.VSmType] = type;
            v[BakalAiRules.VSmNext] = next;
        }

        Vector2 BkFwd(float px) => Boss.Position + new Vector2(BkDir * px / BakalAiRules.PxX, 0f);

        // spawn helpers (relative to the boss in map px; x by the given direction)
        int BkSpawn(int kind, float dxPx, float dyPx, int dir, int p0 = 0, int p1 = 0, int p2 = 0, int p3 = 0, int p4 = 0)
        {
            var s = BkBossPx;
            return BakalObjSpawn(kind, BossRoomId, s.x + dxPx * dir, s.y + dyPx, 0, dir, p0, p1, p2, p3, p4);
        }

        // [CREATE PASSIVEOBJECT CIRCLE]: A_i = trunc(i / n * 360) + start, centre = boss + (ox by facing, oy); x = cx + trunc(cos A D) + jitter,
        //  y = cy + trunc(sin A D rate) + jitter; MOVABLE POS ONLY -> points outside the room box are skipped
        void BkCircle(int kind, int n, int dist, int ox, int oy, int start, int jx, int jy, bool movableOnly, int p0, int p1)
        {
            var s = BkBossPx;
            float cx = s.x + ox * BkDir, cy = s.y + oy;

            for (int i = 0; i < n; i++)
            {
                double a = ((int)(i * 360.0 / n) + start) * Math.PI / 180.0;
                float x = cx + (int)Math.Truncate(Math.Cos(a) * dist), y = cy + (int)Math.Truncate(Math.Sin(a) * dist * .29);

                if (jx > 0)
                {
                    x += BkRr(-jx, jx);
                }

                if (jy > 0)
                {
                    y += BkRr(-jy, jy);
                }

                if (movableOnly && (Math.Abs(x) > BakalObjRules.RoomHalfXPx || Math.Abs(y) > BakalObjRules.RoomHalfYPx))
                {
                    continue;
                }

                BakalObjSpawn(kind, BossRoomId, x, y, 0, BkDir, p0, p1);
            }
        }

        void BkMapPillar(int mx, int my)
        {
            int ph = 2;
            BakalObjSpawn(
                BakalObjRules.Pillar2,
                BossRoomId,
                mx - BakalObjRules.OriginX(ph),
                my - BakalObjRules.OriginY(ph),
                0,
                BkDir,
                1400,
                2500);
        }

        void BkWarnAt(int wi, Vector2 world)
        {
            int ix = wi == 0 ? BakalAiRules.VW0X : BakalAiRules.VW1X;
            BakalAiVar[ix] = BakalAiFixed(world.x);
            BakalAiVar[ix + 1] = BakalAiFixed(world.y);
        }

        // the action's own CHECK TIME EX n IMMEDIATE timer (one per action; VTimerNext = next firing ms, 0 = off)
        bool BkTimer(float ms, int every)
        {
            var v = BakalAiVar;

            if (v[BakalAiRules.VTimerNext] <= 0 || ms < v[BakalAiRules.VTimerNext] - 0.001f)
            {
                return false;
            }

            v[BakalAiRules.VTimerNext] += every;
            return true;
        }

        void BkTimerOn(float ms)
        {
            BakalAiVar[BakalAiRules.VTimerNext] = Math.Max(1, (int)Math.Floor(ms));
        }

        // ---------------- per-action scripts (true = the action changed / ended this tick) ----------------
        bool BakalScript(BakalActDef d, float ms, float prev, float cms, float cprev)
        {
            var v = BakalAiVar;
            int dir = BkDir;

            switch (d.Id)
            {
                // ---- phase 1 normal 1 / 2 / 3: fire_maker_halfcircle (ARG rpm 29 time) ----
                case 100:
                    if (BkF(d, 0, cms))
                    {
                        BkSpawn(BakalObjRules.Half, 0, 120, dir, dir > 0 ? -80 : 80, 29, 450);
                    }

                    if (BkF(d, 4, cms))
                    {
                        BkSpawn(BakalObjRules.Half, 0, -180, dir, dir > 0 ? 60 : -60, 29, 750);
                    }

                    break;
                case 101:
                    if (BkF(d, 0, cms))
                    {
                        BkSpawn(BakalObjRules.Half, 0, -120, dir, dir > 0 ? 80 : -80, 29, 450);
                    }

                    if (BkF(d, 6, cms))
                    {
                        BkSpawn(BakalObjRules.Half, 0, 180, dir, dir > 0 ? -60 : 60, 29, 750);
                    }

                    break;
                case 102:
                    if (BkF(d, 0, cms))
                    {
                        BkSpawn(BakalObjRules.Half, 0, 120, dir, dir > 0 ? -80 : 80, 29, 450);
                    }

                    if (BkF(d, 6, cms))
                    {
                        BkSpawn(BakalObjRules.Half, 0, -180, dir, dir > 0 ? 60 : -60, 29, 750);
                    }

                    break;
                // WarStomp: f2 CIRCLE firepillar 8 x 500, f3 10 x 800 (rate 0.29, OFFSET 95 5)
                case 103:
                    if (BkF(d, 2, cms))
                    {
                        BkCircle(BakalObjRules.Pillar1, 8, 500, 95, 5, 0, 0, 0, false, 0, 0);
                    }

                    if (BkF(d, 3, cms))
                    {
                        BkCircle(BakalObjRules.Pillar1, 10, 800, 95, 5, 0, 0, 0, false, 0, 0);
                    }

                    break;
                // Head: f0 4 x fire_maker_line POS 350 0 0, ARG rr(quadrant) 1600 400
                case 106:
                    if (BkF(d, 0, cms))
                    {
                        for (int q = 0; q < 4; q++)
                        {
                            BkSpawn(BakalObjRules.Line1, 350, 0, dir, BkRr(q * 90, q * 90 + 90), 1600, 400);
                        }
                    }

                    break;
                // Breath: f3 2 x fire_maker_circle_out; f10 4 x breathesideexpmovement
                case 117:
                    if (BkF(d, 3, cms))
                    {
                        BkSpawn(BakalObjRules.CircleOut1, 0, 20, dir, -25, 29, 3000, 600, 0);
                        BkSpawn(BakalObjRules.CircleOut1, 0, -20, dir, -25, 29, 3000, 600, 180);
                    }
                    if (BkF(d, 10, cms))
                    {
                        BkSpawn(BakalObjRules.BreathMove, 0, -10, dir, 1);
                        BkSpawn(BakalObjRules.BreathMove, 0, 0, dir, 2);
                        BkSpawn(BakalObjRules.BreathMove, 0, 0, dir, 3);
                        BkSpawn(BakalObjRules.BreathMove, 0, 10, dir, 4);
                    }
                    break;
                // DashPunch_1: f0 16 firepillars at MAP random spots (4 quadrants x 4); f8 SLOW on every player (U14 -> not applied)
                case 104:
                    if (BkF(d, 0, cms))
                    {
                        int ox = BakalObjRules.OriginX(1), oy = BakalObjRules.OriginY(1);

                        for (int q = 0; q < 4; q++)
                        {
                            for (int k = 0; k < 4; k++)
                            {
                                int mx = (q & 1) == 0 ? BkLr(50, 650) : BkLr(650, 1300), my = q < 2 ? BkLr(150, 250) : BkLr(250, 450);
                                BakalObjSpawn(BakalObjRules.Pillar1, BossRoomId, mx - ox, my - oy, 0, dir);
                            }
                        }
                    }
                    break;
                case 1100:
                    return BkScriptDashPunch12(d, ms, cms, cprev);
                case 1101:
                    return BkScriptDashPunch13(d, ms, cms);
                case 107:
                    if (BkF(d, 0, cms))
                    {
                        var t = BkRandomRoomPlayer();
                        v[BakalAiRules.VSaved] = t != null ? t.Id : -1;
                        v[BakalAiRules.VLoop] = 0;
                    }
                    return BkScriptChase(d, ms, cms, cprev, 550, 300, -400, 0, true, 1000, 1102);
                case 1102:
                    return BkScriptShoulder(d, ms, cms);
                case 108:
                    if (BkF(d, 5, cms))
                    {
                        BkSpawn(BakalObjRules.Stone, 0, -1, dir);
                    }

                    if (BkF(d, 7, cms))
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            BkSpawn(BakalObjRules.Pillar1, BkLr(-200, 0), BkLr(0, 200), dir);
                        }

                        for (int k = 0; k < 2; k++)
                        {
                            BkSpawn(BakalObjRules.Pillar1, BkLr(-200, 0), BkLr(-200, 0), dir);
                        }

                        BkSpawn(BakalObjRules.Line1, 500, 0, dir, BkRr(270, 315), 1600, 400);
                        BkSpawn(BakalObjRules.Line1, 500, 0, dir, BkRr(315, 360), 1600, 400);
                        BkSpawn(BakalObjRules.Line1, 500, 0, dir, BkRr(0, 45), 1600, 400);
                        BkSpawn(BakalObjRules.Line1, 500, 0, dir, BkRr(45, 90), 1600, 400);
                    }
                    break;
                case 113:
                    {
                        if (BkF(d, 0, cms))
                        {
                            BkMoveToTargetEx(150, 50, -150, 0);
                        }

                        BkFace(BakalTarget());

                        if (ms >= 500)
                        {
                            int pick = (int)(NextRandom() % 4u);
                            var n = BakalAiRules.SlotDef(1, pick);
                            EndBakalAct();

                            if (n != null)
                            {
                                BeginBakalAct(n, BakalTarget());
                            }

                            return true;
                        }

                        break;
                    }
                case 105:
                    BkScriptCastMeteo(d, cms, false);
                    break;
                // ---- phase 2 ----
                case 200:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VDist] = 200;
                    }

                    if (BkF(d, 4, cms))
                    {
                        BkSpawn(BakalObjRules.Curve, 0, 120, dir, 20, 1250, 600, -15);
                        BkSpawn(BakalObjRules.Curve, 0, -120, dir, -20, 1250, 600, 15);
                        BkTimerOn(ms);
                    }
                    while (BkTimer(ms, 50))
                    {
                        v[BakalAiRules.VDist] += BkRr(30, 150);

                        if (v[BakalAiRules.VDist] <= 1000)
                        {
                            BkSpawn(BakalObjRules.Pillar2, v[BakalAiRules.VDist], BkRr(-30, 30), dir, 1200, 1000);
                        }
                    }
                    break;
                case 201:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VDist] = 200;
                    }

                    if (BkF(d, 7, cms))
                    {
                        BkSpawn(BakalObjRules.Curve, 0, 60, dir, 45, 1600, 600, 10);
                        BkSpawn(BakalObjRules.Curve, 0, -60, dir, -45, 1600, 600, -10);
                        BkTimerOn(ms);
                    }
                    while (BkTimer(ms, 50))
                    {
                        v[BakalAiRules.VDist] += BkRr(30, 100);
                        int dd = v[BakalAiRules.VDist];

                        if (dd <= 1000)
                        {
                            BkSpawn(BakalObjRules.Pillar2, dd, BkRr(-30, 30) - dd * .2f, dir, 1200, 1000);
                        }

                        v[BakalAiRules.VDist] += BkRr(30, 100);
                        dd = v[BakalAiRules.VDist];
                        BkSpawn(BakalObjRules.Pillar2, dd, BkRr(-30, 30) + dd * .2f, dir, 1200, 1000);
                    }
                    break;
                case 202:
                    if (BkF(d, 5, cms))
                    {
                        bool b4 = (NextRandom() & 1u) == 0;
                        int rpm = b4 ? -20 : 20, a0 = b4 ? 0 : 45;
                        BkSpawn(BakalObjRules.CircleOut2, 0, 60, dir, rpm, 29, 1200, 800, a0);
                        BkSpawn(BakalObjRules.CircleOut2, 100, 0, dir, rpm, 29, 1200, 800, a0 + 90);
                        BkSpawn(BakalObjRules.CircleOut2, 0, -60, dir, rpm, 29, 1200, 800, a0 + 180);
                        BkSpawn(BakalObjRules.CircleOut2, -100, 0, dir, rpm, 29, 1200, 800, a0 + 270);
                    }
                    break;
                case 203:
                    {
                        int f6 = MonsterPoseClips.MsBeforeFrame(d.Handle, 6);

                        if (BkE(0, cms >= f6))
                        {
                            BkSpawn(BakalObjRules.DashBottom, 0, 0, dir);
                        }

                        if (BkE(1, cms >= f6 + 40))
                        {
                            BkSpawn(BakalObjRules.DashBottom, 0, 0, dir);
                        }

                        if (BkE(2, cms >= f6 + 100))
                        {
                            BkSpawn(BakalObjRules.DashBottom, 0, 0, dir);
                        }

                        if (BkE(3, cms >= f6 + 240))
                        {
                            BkSpawn(BakalObjRules.DashBottom, 0, 0, dir);
                        }

                        if (BkF(d, 8, cms))
                        {
                            for (int q = 0; q < 4; q++)
                            {
                                BkSpawn(BakalObjRules.Line2, 0, 0, dir, BkRr(90 + q * 45, 135 + q * 45), 1800, 700);
                            }
                        }

                        break;
                    }
                case 204:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VDist] = 0;
                    }

                    if (BkF(d, 8, cms))
                    {
                        v[BakalAiRules.VAngle] = BkRr(30, 120);
                        BkTimerOn(ms);
                    }
                    while (BkTimer(ms, 150))
                    {
                        v[BakalAiRules.VDist] += 250;
                        BkCircle(BakalObjRules.Pillar2, 6, v[BakalAiRules.VDist], 200, 0, v[BakalAiRules.VAngle], 70, 50, true, 1500, 1000);
                    }
                    break;
                case 2103:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VDist] = 1500;
                        v[BakalAiRules.VTimerNext] = 0;
                    }
                    if (BkF(d, 2, cms))
                    {
                        v[BakalAiRules.VAngle] += BkRr(30, 60);
                        BkTimerOn(ms);
                    }
                    while (BkTimer(ms, 200))
                    {
                        v[BakalAiRules.VDist] -= 150;
                        BkCircle(BakalObjRules.Pillar2, 6, v[BakalAiRules.VDist], 200, 0, v[BakalAiRules.VAngle], 70, 50, true, 1600, 1000);
                    }
                    break;
                case 2104:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VDist] = 250;
                        v[BakalAiRules.VTimerNext] = 0;
                    }
                    if (BkF(d, 9, cms))
                    {
                        v[BakalAiRules.VAngle] += BkRr(30, 60);
                        BkTimerOn(ms);
                    }
                    while (BkTimer(ms, 150))
                    {
                        v[BakalAiRules.VDist] += 150;
                        BkCircle(BakalObjRules.Pillar2, 6, v[BakalAiRules.VDist], 200, 0, v[BakalAiRules.VAngle], 70, 50, true, 1500, 1000);
                    }
                    break;
                case 215:
                    if (BkF(d, 15, cms))
                    {
                        BkSpawn(BakalObjRules.Curve, 0, 0, dir, BkRr(50, 80), 1200, 800, -8);
                        BkSpawn(BakalObjRules.Curve, 0, 0, dir, BkRr(100, 120), 1200, 800, -12);
                        BkSpawn(BakalObjRules.Curve, 0, 0, dir, BkRr(-80, -50), 1200, 800, 8);
                        BkSpawn(BakalObjRules.Curve, 0, 0, dir, BkRr(-120, -100), 1200, 800, 12);
                    }
                    break;
                case 205:
                    BkScriptMeteor1(d, ms);
                    break;
                case 206:
                    BkScriptTackleBreath1(d, ms, cms);
                    break;
                case 2105:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VFacing] = -v[BakalAiRules.VFacing];
                    }

                    BkChaser(d, ms, prev, MonsterPoseClips.MsBeforeFrame(d.Handle, 1));
                    if (BkF(d, 5, cms))
                    {
                        BkMove(BakalAiChaser, v[BakalAiRules.VBossZ], ms, ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 9) - cms, 1);
                    }

                    break;
                case 2106:
                    if (BkF(d, 0, cms))
                    {
                        v[BakalAiRules.VFacing] = -v[BakalAiRules.VFacing];
                    }

                    if (BkF(d, 10, cms))
                    {
                        BkSpawn(BakalObjRules.Curve, 0, 0, BkDir, BkRr(40, 70), 1500, 800, -10);
                        BkSpawn(BakalObjRules.Curve, 0, 0, BkDir, BkRr(100, 120), 1500, 800, -15);
                        BkSpawn(BakalObjRules.Curve, 0, 0, BkDir, BkRr(-70, -40), 1500, 800, 10);
                        BkSpawn(BakalObjRules.Curve, 0, 0, BkDir, BkRr(-120, -100), 1500, 800, 15);
                    }
                    break;
                case 213:
                    if (BkF(d, 14, cms))
                    {
                        BkMove(BkFwd(70), 240, ms, ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 18) - cms, 1);
                        v[BakalAiRules.VResetNext] = (int)ms + 120;
                    }
                    if (v[BakalAiRules.VResetNext] > 0
                        && ms > v[BakalAiRules.VResetNext]
                        && cms < MonsterPoseClips.MsBeforeFrame(d.Handle, 18))
                    {
                        v[BakalAiRules.VResetNext] += 120;
                        v[BakalAiRules.VHits] = 0;
                    }
                    break;
                case 2129:
                    if (BkF(d, 0, cms))
                    {
                        BkMove(BkFwd(200), 0, ms, ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 4), 1);
                    }

                    if (BkF(d, 4, cms))
                    {
                        BkMove(BkFwd(450), 0, ms, ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 15) - cms, 1);
                    }

                    BkHoldGrab();
                    break;
                case 2144:
                    {
                        if (BkF(d, 0, cms))
                        {
                            v[BakalAiRules.VBossZ] = 0;
                        }

                        int f5 = MonsterPoseClips.MsBeforeFrame(d.Handle, 5), f7 = MonsterPoseClips.MsBeforeFrame(d.Handle, 7);

                        for (int k = 0; k < 5; k++)
                        {
                            if (BkE(k, cms >= f5 + 300 * k))
                            {
                                BkMapPillar(BkLr(50, 725), BkLr(270, 420));
                                BkMapPillar(BkLr(725, 1400), BkLr(270, 420));
                                BkMapPillar(BkLr(50, 725), BkLr(420, 570));
                                BkMapPillar(BkLr(725, 1400), BkLr(420, 570));
                            }
                        }

                        for (int k = 1; k <= 3; k++)
                        {
                            if (BkE(8 + k, cms >= f7 + 150 * k))
                            {
                                v[BakalAiRules.VHits] = 0;
                            }
                        }

                        break;
                    }
                case 214:
                    if (BkF(d, 0, cms))
                    {
                        float jx = BkLr(-100, 100), jy = BkLr(-50, 50);
                        jx = Mathf.Clamp(jx, -BakalObjRules.RoomHalfXPx, BakalObjRules.RoomHalfXPx);
                        jy = Mathf.Clamp(jy, -BakalObjRules.RoomHalfYPx, BakalObjRules.RoomHalfYPx);
                        v[BakalAiRules.VJumpX] = (int)jx;
                        v[BakalAiRules.VJumpY] = (int)jy;
                    }
                    if (BkF(d, 1, cms))
                    {
                        BkWarnAt(0, BakalWorld(v[BakalAiRules.VJumpX], v[BakalAiRules.VJumpY]));
                    }

                    if (BkF(d, 2, cms))
                    {
                        BkMove(BkFwd(25), 350, ms, ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 7) - cms, 2);
                    }

                    break;
                case 2130:
                    if (BkF(d, 0, cms))
                    {
                        BkMove(
                            BakalWorld(v[BakalAiRules.VJumpX] - 85 * BkDir, v[BakalAiRules.VJumpY] - 20),
                            0,
                            ms,
                            ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 2),
                            1);
                    }

                    if (BkF(d, 1, cms))
                    {
                        BkSpawn(BakalObjRules.Line1, 0, 0, dir, BkRr(0, 120), 1600, 450);
                        BkSpawn(BakalObjRules.Line1, 0, 0, dir, BkRr(120, 240), 1600, 450);
                        BkSpawn(BakalObjRules.Line1, 0, 0, dir, BkRr(240, 360), 1600, 450);
                    }
                    break;
                case 2102:
                    BkScriptCastMeteo(d, cms, true);
                    break;
            }

            return BakalMainScript(d, ms, prev, cms, cprev); // 2026-12-01 stage 3 main actions (RaidSimulation.BakalMainCore.cs)
        }

        // 5-2 / 8-1 / 10: FRAME SET 0 4 -> (step_fire) + MOVE TO TARGET EX; FRAME SET 1 2 5 6 -> x0.5; SET DIRECTION TO TARGET every pass
        bool BkScriptChase(
            BakalActDef d,
            float ms,
            float cms,
            float cprev,
            int a,
            int b,
            int c,
            int dd,
            bool stepFire,
            int endMs,
            int nextId)
        {
            if (BkFrameSet(d, 0, cms, cprev) || BkFrameSet(d, 4, cms, cprev))
            {
                if (stepFire)
                {
                    BkSpawn(BakalObjRules.Step, 0, 0, BkDir, 800);
                }

                BkMoveToTargetEx(a, b, c, dd);
            }

            if (BkFrameSet(d, 1, cms, cprev)
                || BkFrameSet(d, 2, cms, cprev)
                || BkFrameSet(d, 5, cms, cprev)
                || BkFrameSet(d, 6, cms, cprev))
            {
                BkSpeedHalf();
            }

            BkFace(BakalTarget());

            if (d.Id == 107 ? ms > endMs : ms >= endMs)
            {
                BakalChain(nextId);
                return true;
            }

            return false;
        }

        bool BkScriptDashPunch12(BakalActDef d, float ms, float cms, float cprev) => BkScriptChase(
            d,
            ms,
            cms,
            cprev,
            550,
            300,
            -400,
            0,
            true,
            1000,
            1101);

        // 5-3 Attack_DashPunch_1_3 (P1 spec 5-3 flow 1-9). VFlags: 1 = T1 / T4 / T5 / T6 / T9 on, 2 = the TIME move (f6) running, 4 = hit this action
        bool BkScriptDashPunch13(BakalActDef d, float ms, float cms)
        {
            var v = BakalAiVar;
            int h = d.Handle;

            if (BkF(d, 5, cms))
            {
                v[BakalAiRules.VFlags] |= 1;
                v[BakalAiRules.VPunchMax] = (int)ms;
                v[BakalAiRules.VNextT1] = (int)(ms + 1000f / 60f) + 100;
            }

            if (BkF(d, 6, cms))
            {
                BkMove(BkFwd(400), 0, ms, ms + 200, 0);
                v[BakalAiRules.VFlags] |= 2;
            }

            if ((v[BakalAiRules.VFlags] & 2) != 0 && v[BakalAiRules.VSmOn] == 0)
            {
                v[BakalAiRules.VFlags] &= ~2;
            }

            if ((v[BakalAiRules.VFlags] & 1) != 0)
            {
                if (ms > v[BakalAiRules.VNextT1])
                {
                    v[BakalAiRules.VNextT1] += 100;
                    BkSpawn(BakalObjRules.DashBottom, 0, -1, BkDir);
                }

                if ((v[BakalAiRules.VFlags] & 4) != 0)
                {
                    v[BakalAiRules.VFlags] &= ~1;
                    BkSetFrame(d, 8, ms);
                    Emit("BakalPunchBomb", Boss.Position, 0, -1);
                } // B4 ON ATTACK SUCCESS
                else if (BkF(d, 7, cms))
                {
                    BkSetFrame(d, 6, ms); // T5 FRAME 7 -> SET FRAME 6 (once)
                }
                else
                {
                    float x = BkBossPx.x;
                    bool wall = (BkDir > 0
                        ? x >= BakalObjRules.RoomHalfXPx - 100
                        : x <= -BakalObjRules.RoomHalfXPx + 100); // T6 IS END MAP RANGE CHECK 100 (U13 reading)
                    if (wall || ms > v[BakalAiRules.VPunchMax] + 700)
                    {
                        v[BakalAiRules.VFlags] &= ~1;
                        BkSetFrame(d, 8, ms);
                        Emit("BakalPunchBomb", Boss.Position, 1, -1); // B6
                        BkSpawn(BakalObjRules.Line1, 0, 0, BkDir, BkRr(90, 150), 1800, 500);
                        BkSpawn(BakalObjRules.Line1, 0, 0, BkDir, BkRr(150, 210), 1800, 500);
                        BkSpawn(BakalObjRules.Line1, 0, 0, BkDir, BkRr(210, 270), 1800, 500);
                    }
                }
            }

            cms = ms - v[BakalAiRules.VWarp];

            if (BkF(d, 8, cms) && (v[BakalAiRules.VFlags] & 2) == 0)
            {
                BkMove(BkFwd(300), 0, ms, ms + (MonsterPoseClips.TotalMs(h) - MonsterPoseClips.MsBeforeFrame(h, 8)), 1); // T8
            }

            return false;
        }

        // SET FRAME n: rewind / advance the clip to frame n's start; a running interpolation snaps to its destination (frame went back)
        void BkSetFrame(BakalActDef d, int f, float ms)
        {
            var v = BakalAiVar;
            int st = MonsterPoseClips.MsBeforeFrame(d.Handle, f);

            if (v[BakalAiRules.VSmOn] != 0 && (v[BakalAiRules.VFlags] & 2) == 0)
            {
                Boss.Position = ArenaMove(Boss.Position, BakalAiFixedToWorld(v[BakalAiRules.VSmToX], v[BakalAiRules.VSmToY]));
                v[BakalAiRules.VSmOn] = 0;
            }

            v[BakalAiRules.VWarp] = (int)Math.Round(ms - st);
        }

        // 8-2 Attack_ShoulderTackle_1_2 (x3 with LoopCount)
        bool BkScriptShoulder(BakalActDef d, float ms, float cms)
        {
            var v = BakalAiVar;
            var t = BkPlayer(v[BakalAiRules.VSaved]);
            bool tOk = t != null && t.Hp > 0 && !t.Departed && t.RoomId == BossRoomId;

            if (BkF(d, 0, cms))
            {
                BakalStartCool(7);
                Emit("BakalTackleLine", Boss.Position, v[BakalAiRules.VLoop], tOk ? t.Id : -1);
            }

            if (tOk && cms < MonsterPoseClips.MsBeforeFrame(d.Handle, 6))
            {
                BkFace(t); // FRAME SET 0..5 SET DIRECTION TO CHECKUP
            }

            if (BkF(d, 4, cms) && tOk)
            {
                BkMove(
                    t.Position,
                    0,
                    MonsterPoseClips.MsBeforeFrame(d.Handle, 6),
                    MonsterPoseClips.MsBeforeFrame(d.Handle, 10),
                    1); // to the saved target (U16 INTERPOLATION OFFSET 200 not applied)
            }

            int f6 = MonsterPoseClips.MsBeforeFrame(d.Handle, 6);
            int[] del = { 0, 30, 90, 150, 200, 250 };

            for (int k = 0; k < del.Length; k++)
            {
                if (BkE(k, cms >= f6 + del[k]))
                {
                    BkSpawn(BakalObjRules.DashBottom, 0, 0, BkDir);
                }
            }

            if (BkF(d, 15, cms) && v[BakalAiRules.VLoop] < 2)
            {
                v[BakalAiRules.VLoop]++;
                BakalChain(1102);
                return true;
            }

            if (BkF(d, 16, cms))
            {
                BakalStartCool(7);
            }

            return false;
        }

        // A3 / A6b chaser (P2 spec P9): created at `at` ms 1000 px ahead, y on the player with the smallest |dy|, follows 600 ms, then frozen
        void BkChaser(BakalActDef d, float ms, float prev, float at)
        {
            var v = BakalAiVar;

            if (ms >= at && prev < at)
            {
                var pos = Boss.Position + new Vector2(BkDir * 1000f / BakalAiRules.PxX, 0f);
                PlayerState best = null;
                float bd = float.MaxValue;

                for (int i = 0; i < Players.Count; i++)
                {
                    var q = Players[i];

                    if (q.Hp <= 0 || q.Departed || q.RoomId != BossRoomId)
                    {
                        continue;
                    }

                    float dy = Math.Abs(BakalPx(q.Position).y - BakalPx(pos).y);

                    if (dy < bd)
                    {
                        bd = dy;
                        best = q;
                    }
                }

                if (best != null)
                {
                    pos = new Vector2(pos.x, best.Position.y);
                }

                v[BakalAiRules.VChaserX] = BakalAiFixed(pos.x);
                v[BakalAiRules.VChaserY] = BakalAiFixed(pos.y);
                v[BakalAiRules.VChaserTarget] = best != null ? best.Id : -1;

                if (best != null)
                {
                    v[BakalAiRules.VChaserDX] = BakalAiFixed(pos.x - best.Position.x);
                    v[BakalAiRules.VChaserDY] = BakalAiFixed(pos.y - best.Position.y);
                }
            }

            if (ms >= at && ms < at + 600 && v[BakalAiRules.VChaserTarget] >= 0)
            {
                var p = BkPlayer(v[BakalAiRules.VChaserTarget]);

                if (p != null)
                {
                    v[BakalAiRules.VChaserX] = BakalAiFixed(p.Position.x) + v[BakalAiRules.VChaserDX];
                    v[BakalAiRules.VChaserY] = BakalAiFixed(p.Position.y) + v[BakalAiRules.VChaserDY];
                }
            }
        }

        // A6a Attack_TackleBreath_1
        void BkScriptTackleBreath1(BakalActDef d, float ms, float cms)
        {
            var v = BakalAiVar;
            int h = d.Handle;

            if (BkF(d, 0, cms))
            {
                var t = BkRandomRoomPlayer();
                v[BakalAiRules.VSaved] = t != null ? t.Id : -1;
                BkFace(t);
            }

            if (BkF(d, 1, cms))
            {
                var t = BkPlayer(v[BakalAiRules.VSaved]);

                if (t != null && t.Hp > 0)
                {
                    var q = BakalPx(t.Position);
                    var s = BkBossPx;
                    BkWarnAt(0, t.Position);
                    v[BakalAiRules.VTgtX] = (int)Math.Round((q.x - s.x) * BkDir);
                    v[BakalAiRules.VTgtY] = (int)Math.Round(q.y - s.y);
                }
                else
                {
                    v[BakalAiRules.VTgtX] = 0;
                    v[BakalAiRules.VTgtY] = 0;
                }
            }

            if (BkF(d, 5, cms))
            {
                BkMove(
                    Boss.Position,
                    1000,
                    ms,
                    ms + MonsterPoseClips.MsBeforeFrame(h, 10) - cms,
                    1,
                    206); // rise, NEXT BEHAVIOR 3 (BkMoveEnd 206)
            }

            if (BkF(d, 12, cms))
            {
                BkMove(Boss.Position, 0, ms, ms + MonsterPoseClips.MsBeforeFrame(h, 13) - cms, 0);    // drop
            }

            int f13 = MonsterPoseClips.MsBeforeFrame(h, 13);

            for (int k = 0; k < 3; k++)
            {
                if (BkE(k, cms >= f13 + 400 * k))
                {
                    int c = (NextRandom() & 1u) == 0 ? 5 : -5;
                    BkSpawn(BakalObjRules.Curve, 0, 0, BkDir, BkRr(0, 180), 1200, 600, c);
                    BkSpawn(BakalObjRules.Curve, 0, 0, BkDir, BkRr(180, 360), 1200, 600, c);
                }
            }

            if (BkF(d, 15, cms))
            {
                v[BakalAiRules.VHits] = 0; // the action's one [ATTACKRECT] RESET
            }

            if (BkF(d, 24, cms))
            {
                BkCircle(BakalObjRules.Pillar2, 8, 500, 95, 5, 0, 0, 0, false, 1400, 2500);
            }

            if (BkF(d, 25, cms))
            {
                BkCircle(BakalObjRules.Pillar2, 10, 800, 95, 5, 45, 0, 0, false, 1400, 2500);
            }
        }

        // NEXT BEHAVIOR of a finished script move
        void BkMoveEnd(int code, float ms)
        {
            var v = BakalAiVar;
            var d = BakalAiDef;

            if (d == null)
            {
                return;
            }

            if (code == 206)
            { // A6a B3: OFFSET target_xpos - 120 / target_ypos - 50 from here, z stays, frames 10..11 ACCEL
                var s = BkBossPx;
                var to = BakalWorld(s.x + BkDir * (v[BakalAiRules.VTgtX] - 120), s.y + v[BakalAiRules.VTgtY] - 50);
                BkMove(
                    to,
                    v[BakalAiRules.VBossZ],
                    ms,
                    ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 12) - MonsterPoseClips.MsBeforeFrame(d.Handle, 10),
                    1);
            }
        }

        // A13b BEGIN GRAB (ROTATE 90, MAXTIME 3000): the first player hit is held in front of Bakal until this action changes (U17: the hold point
        //  and the grabbed player's state are engine-side; project reading: 150 px ahead at Bakal's feet, movement / skills locked by StunTime)
        void BkHoldGrab()
        {
            var v = BakalAiVar;
            var p = BkPlayer(v[BakalAiRules.VGrab]);

            if (p == null || p.Hp <= 0)
            {
                return;
            }

            p.Position = ArenaMoveFor(p, p.Position, Boss.Position + new Vector2(BkDir * 150f / BakalAiRules.PxX, 0f));
            p.StunTime = Math.Max(p.StunTime, FixedStep * 2);
        }

        // A5 Attack_Meteor_1: meteospawner Meteor_Shot / Meteor_Reset requests (U7 -> applied at once): 0 Shot + Reset, 120 Shot, 150 / 300 / 450 Shot
        void BkScriptMeteor1(BakalActDef d, float ms)
        {
            if (BkE(0, true))
            {
                BkMeteorShot();
                BakalAiVar[BakalAiRules.VMetCount] = 0;
            }

            if (BkE(1, BkF(d, 1, ms)))
            {
                BkMeteorShot();
            }

            for (int k = 0; k < 3; k++)
            {
                if (BkE(2 + k, ms >= 150 * (k + 1)))
                {
                    BkMeteorShot();
                }
            }
        }

        void BkMeteorShot()
        {
            var v = BakalAiVar;
            int c = v[BakalAiRules.VMetCount];
            int ox = BakalObjRules.OriginX(2), oy = BakalObjRules.OriginY(2);
            float dx, dy;
            int launch;

            if (c == 0)
            { // SELECT_CANDIDATE: 5 distinct of 0..19; SET_DESTINATION_HOMING at a random player
                int used = 0;

                for (int j = 0; j < 5; j++)
                {
                    int r;

                    do
                    {
                        r = (int)(NextRandom() % 20u);
                    }
                    while ((used & (1 << r)) != 0);

                    used |= 1 << r;
                    v[BakalAiRules.VCand0 + j] = r;
                }

                var t = BkRandomRoomPlayer();

                if (t == null)
                {
                    v[BakalAiRules.VMetCount] = 1;
                    return;
                }

                var q = BakalPx(t.Position);
                dx = q.x;
                dy = q.y;
                launch = v[BakalAiRules.VCand0];
            }
            else if (c <= 4)
            {
                dx = BkRr(100, 1300) - ox;
                dy = BkRr(300, 500) - oy;
                launch = v[BakalAiRules.VCand0 + c];
            }
            else
            {
                v[BakalAiRules.VMetCount] = c + 1;
                return;
            }

            v[BakalAiRules.VMetCount] = c + 1;
            int s = BakalObjSpawn(
                BakalObjRules.TargetMeteor,
                BossRoomId,
                BakalObjRules.LaunchX[launch] - ox,
                BakalObjRules.LaunchY[launch] - oy,
                0,
                1,
                (int)Math.Round(dx * BakalObjRules.Fx),
                (int)Math.Round(dy * BakalObjRules.Fx));
            Emit("BakalTargetMeteor", BakalWorld(dx, dy), s, -1);
        }

        // 1.7 CastMeteo (phase 1) / B.7 TimeBomb (phase 2): f0 2 random side rooms -> summonmeteo2 (ARG 15000); marks (ARG 20000 11000 / 12000) on 2
        //  random living players in Bakal's room without a mark at f7 / f8; nobody in Bakal's room -> summonmeteo3 (ARG 15000) on every player (p1) /
        //  one random player (p2) + the notice
        void BkScriptCastMeteo(BakalActDef d, float cms, bool timeBomb)
        {
            bool p1 = !timeBomb
                && BkM(BakalMainRules.MActive) == 9
                && Bm(BakalMainRules2.BmC0) == 1; // 2026-12-01 Is_Pattern1 == 1 (MainPattern1 window)
                                                  // 2026-12-01 stage 4 (attack_timebomb_1.act f0): Bakal in the centre (map index 16) -> 2 random other-room dummies (as before); Bakal elsewhere
                                                  //  (after WildCannonMap's room jump) -> o:current_map_index odd: randomRangeExcept(12,20, 12 14 16 18 20 cur) = rooms 1 3 5 7 (not his);
                                                  //  even: randomRangeExcept(12,20, 13 15 16 17 19 cur) = rooms 0 2 6 8 (not his); project room = index - 12
            int bkr = BossRoomId;
            bool listRooms = timeBomb && bkr != BossRoom && bkr >= 0 && bkr < 9;

            if (BkF(d, 0, cms) && !p1 && listRooms)
            {
                int[] pool = (bkr & 1) == 1 ? new[] { 1, 3, 5, 7 } : new[] { 0, 2, 6, 8 };
                int n = 0;
                int[] c = new int[4];

                for (int i = 0; i < 4; i++)
                {
                    if (pool[i] != bkr)
                    {
                        c[n++] = pool[i];
                    }
                }

                for (int k = 0; k < 2 && n > 0; k++)
                {
                    int j = (int)(NextRandom() % (uint)n);
                    int r = c[j];
                    c[j] = c[--n];
                    BakalObjSpawn(BakalObjRules.Meteor, r, 0, 0, 0, 1, 15000, 2);
                    Emit("BakalSideMeteor", Vector2.zero, r, -1);
                }
            }

            if (BkF(d, 0, cms) && !p1 && !listRooms)
            {
                int used = 0;

                for (int k = 0; k < 2; k++)
                {
                    int r;

                    do
                    {
                        r = (int)(NextRandom() % 8u);

                        if (r >= 4)
                        {
                            r++;
                        }
                    } while ((used & (1 << r)) != 0);

                    used |= 1 << r;
                    int sx = timeBomb ? 0 : SideDummyX[r], sy = timeBomb ? 0 : SideDummyY[r];
                    BakalObjSpawn(BakalObjRules.Meteor, r, sx, sy, 0, 1, 15000, 2);
                    Emit("BakalSideMeteor", Vector2.zero, r, -1);
                }
            }

            bool f7 = BkF(d, 7, cms), f8 = timeBomb && BkF(d, 8, cms);

            if (timeBomb ? f8 : f7)
            {
                int n = 0;
                int[] ids = new int[4];

                for (int i = 0; i < Players.Count; i++)
                {
                    var q = Players[i];

                    if (q.Hp <= 0 || q.Departed || !p1 && q.RoomId != BossRoomId || BkHasMark(q.Id))
                    {
                        continue;
                    }

                    if (n < 4)
                    {
                        ids[n++] = q.Id;
                    }
                }

                for (int k = 0; k < 2 && n > 0; k++)
                {
                    int j = (int)(NextRandom() % (uint)n);
                    int id = ids[j];
                    ids[j] = ids[--n];
                    int s = BakalObjSpawn(BakalObjRules.Mark, BkPlayer(id).RoomId, 0, 0, 0, 1, 20000, timeBomb ? 12000 : 11000);

                    if (s >= 0)
                    {
                        BakalObj[s * BakalObjRules.Stride + BakalObjRules.OOwner] = id;
                        var p = BkPlayer(id);
                        var q = BakalPx(p.Position);
                        BakalObj[s * BakalObjRules.Stride + BakalObjRules.OX] = (int)Math.Round(q.x * BakalObjRules.Fx);
                        BakalObj[s * BakalObjRules.Stride + BakalObjRules.OY] = (int)Math.Round(q.y * BakalObjRules.Fx);
                        BmPgGive(id);
                    } // summonmeteotarget base.act f0: [BAKAL PATHGATE APPENDAGE] 0 1 (BakalMainCore.cs path gate)
                    Emit("BakalMarked", BkPlayer(id).Position, 0, id);
                }
            }

            if (f7 && !p1)
            {
                bool anyHere = false, any = false;

                for (int i = 0; i < Players.Count; i++)
                {
                    var q = Players[i];

                    if (q.Hp <= 0 || q.Departed)
                    {
                        continue;
                    }

                    any = true;

                    if (q.RoomId == BossRoomId)
                    {
                        anyHere = true;
                    }
                }

                if (any && !anyHere)
                {
                    Emit("BakalNoTargetMeteor", Boss.Position, (int)(NextRandom() & 1u), -1);

                    if (!timeBomb)
                    {
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var q = Players[i];

                            if (q.Hp <= 0 || q.Departed)
                            {
                                continue;
                            }

                            var pq = BakalPx(q.Position);
                            BakalObjSpawn(BakalObjRules.Meteor, q.RoomId, pq.x, pq.y, 0, 1, 15000, 3);
                        }
                    }
                    else
                    {
                        int cnt = 0;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            if (Players[i].Hp > 0 && !Players[i].Departed)
                            {
                                cnt++;
                            }
                        }

                        int k = (int)(NextRandom() % (uint)Math.Max(1, cnt));

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var q = Players[i];

                            if (q.Hp <= 0 || q.Departed)
                            {
                                continue;
                            }

                            if (k-- == 0)
                            {
                                var pq = BakalPx(q.Position);
                                BakalObjSpawn(BakalObjRules.Meteor, q.RoomId, pq.x, pq.y, 0, 1, 15000, 3);
                            }
                        }
                    }
                }
            }
        }

        bool BkHasMark(int id)
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalObjRules.Mark && BakalObj[b + BakalObjRules.OOwner] == id && BakalObj[b + BakalObjRules.OAct] < 2)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
