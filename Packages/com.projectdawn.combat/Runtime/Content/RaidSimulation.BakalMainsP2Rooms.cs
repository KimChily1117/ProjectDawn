#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL rebuild, stage 4: the phase-2 mains that take Bakal out of his arena (BossRoomId, RaidSimulation.Rooms.cs):
    //  FarBreath (atk 10: Bakal + every player to the extra room (2,3) = project room 9, 10 breath balls, farbreathmanager meteors, landcrash,
    //  FINAL DAMAGE buff), FeverTime (atk 12: 30 s damage race under the fever AI, then the firewall ring of rooms), and WildCannonMap's room jump
    //  (_1_3, BakalMainsP2.cs case 2133 -> BmWcmJump). Specs (every number below): Research/bakal-patterns-20261130/P2-FARBREATH-SPEC.md,
    //  P2-FEVER-SPEC.md (from the dumps / cache.pkl), MAIN-PATTERNS-INVENTORY.md B.3 / B.5 / B.6.
    //  Coordinates: room-local map px (BakalObj convention). Room (1,5) origin = mapposdummy 819 / 393; room (2,3) origin = one_map_center 1010 / 400
    //  (no mapposdummy there); the other phase-2 rooms use 819 / 393 (reading: the same map layout, no per-room dummy read).
    //  Readings (marked, listed in Research/HANDOFF-bakal-patterns.md "4단계"):
    //   * FarBreath: Bakal parks at the FarTower 1043 / 264 (MOVE MAP OBJECT POS arg order F1 미확인); the buff goes to every player whose
    //     farbreathbuff still exists = every party member (death / room move survival F3 미확인 -> kept); FINAL DAMAGE 135 = x1.35 (user rule).
    //     The landcrash shockwave hits each player once (APPEND HIT repeat count F4 미확인). Hazards outside the project room box (+-504 x +-96 px)
    //     cannot reach anyone (the stage-2 convention; room (2,3) is 2016 px wide in the original).
    //   * FeverTime: the per-seat damage record counts Bakal damage from the fever start (no PLAYER DAMAGE RECORD create in the data, F1 미확인);
    //     fever -30 % reduce = Bakal takes x1.3 for 30 s on top of everything else (stacking F3 미확인); 109015423 = normal soldier / 109015361 =
    //     special (monster.lst not cached, F2 reading); soldier HP = the project's flat RoomMobHp (as MP1); the special soldier's DamageSoul
    //     FINAL DAMAGE +65 = x1.65 (its text "파티 데미지 65% 증가"); getPlayerDieState 2 pulls (T5..T8) not applied (F5 미확인).
    //   * The fever-wave / field / bundle burn statuses (U27) are not applied, as every other Bakal burn.
    public static class BakalMainRules4
    {
        public const int FbManager = 49,
            FbMeteor = 50,
            FbBall = 51,
            FbSpread = 52,
            FbLandCrash = 53,
            FvWave = 54,
            FvField = 55,
            FvBundle = 56,
            FvFactory = 57,
            FvMeteor = 58,
         FvArea = 59,
            FvSoul = 60,
            FvMaker = 61;
        public const int FbSelect = 164;                 // farbreath_select + 1 (0 = -1, never picked; persists between FarBreaths)
        public const int NumFarBreath = 6;               // NUMBERSET kind: the farbreath_count pattern UI
        public const int FbOriginX = 1010, FbOriginY = 400; // room (2,3) one_map_center
        public const int Fx0 = 819, Fy0 = 393;              // room (1,5) mapposdummy
                                                            // ANI boxes (x y z w d h)
        public static readonly short[] BallDown = { -72, -50, -70, 141, 100, 150 };
        public static readonly short[] SpreadL = { -147, -100, -85, 347, 200, 198 }, SpreadR = { -198, -100, -85, 347, 200, 198 };
        public static readonly short[] FbMeteorBox = { -96, -25, -32, 188, 50, 64 };
        public static readonly short[] Wave =
        {
            -307,
            -124,
            0,
            370,
            204,
            297
        },
            Field = { -170, -298, 0, 342, 546, 60 },
            Bundle1 = { -280, -309, -1, 538, 644, 86 },
            Bundle2 = { -283, -301, 20, 580, 644, 86 };
        public static readonly short[] FvImpact = { -212, -141, 0, 454, 253, 314 };
        public static readonly short[] Tackle =
        {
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
            349
        };
        public static readonly short[] Stomp11 =
        {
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
            200
        };
        public static readonly short[] Stomp12 =
        {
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
            349
        };
        public static readonly short[] Nor1 = { 23, -70, 0, 330, 140, 475 },
            Nor2 = { -5, -70, 3, 340, 140, 293 },
            Nor3 =
        {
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
            300
        };
        // farbreathmanager (TargetMaker.ani 8 x 400 = 3200 ms loop): sector meteor events {ms in loop, sector 0..5}; player volleys at 400 / 2000
        public static readonly int[] MgrEvents =
        {
            400,
            0,
            1600,
            0,
            880,
            0,
            2080,
            0,
            800,
            1,
            2000,
            1,
            1160,
            1,
            2360,
            1,
            1200,
            2,
            2400,
            2,
            1600,
            3,
            2800,
            3,
            1700,
            3,
            2900,
            3,
            400,
            4,
            2000,
            4,
            820,
            4,
            2420,
            4,
            1420,
            5,
            3020,
            5
        };
        public static readonly int[] SectorX0 = { 0, 666, 1333, 0, 666, 1333 },
            SectorX1 =
        {
            666,
            1333,
            2000,
            666,
            1333,
            2000
        },
            SectorY0 = { 225, 225, 225, 388, 388, 388 },
            SectorY1 = { 388, 388, 388, 550, 550, 550 };
        // fever: the six flamewavemakers {room, map x, map y, direction 1 left / 2 right, start term ms}; r_2 = (2,4) repeats once more at 30000
        public static readonly int[] Makers =
        {
            5,
            -200,
            370,
            2,
            8000,
            3,
            1600,
            390,
            1,
            8000,
            2,
            1700,
            400,
            1,
            15000,
            6,
            -200,
            300,
            2,
            15000,
            1,
            1800,
            380,
            1,
            35000,
            7,
            -200,
            350,
            2,
            35000
        };
        public static readonly int[] MakerWaves = { -100, -180, 0, 100, -80, 0, 0, 80, 1, 50, 200, 0 };          // offset x, y, owner
        public static readonly int[] BakalWavesL =
        {
            0,
            -80,
            0,
            -110,
            0,
            0,
            -200,
            80,
            1,
            -150,
            150,
            0
        },
            BakalWavesR = { 210, -80, 0, 0, 0, 0, 200, 90, 1, 300, 150, 0 };
        public static readonly int[] WaitFields = { 3, 152, 509, 5, 1468, 466, 7, 100, 450, 6, 1441, 368, 6, 174, 450 };
        public static readonly int[] CentreFields = { 800, 261, 880, 390, 710, 496 };

        public static string Name(int k) => k == FbManager ? "farbreathmanager" : k == FbMeteor ? "farbreathmeteor" : k == FbBall ? "farbreathball" : k == FbSpread ? "farbreath_lrspread" : k == FbLandCrash ? "farbreathlandcrash" :
         k == FvWave
             ? "flamewave"
             : k == FvField
                 ? "flamefield"
                 : k == FvBundle
                     ? "flamefieldbundle"
                     : k == FvFactory
                         ? "meteorfactory"
                         : k == FvMeteor
                             ? "smallmeteor"
                             : k == FvArea ? "areaattackobject" : k == FvSoul ? "damagesoul" : k == FvMaker ? "summonmonstermaker" : "";
    }

    public partial class RaidSimulation
    {
        public static void AddBakalStage4DefsP2(System.Collections.Generic.List<BakalActDef> l)
        {
            BakalActDef A(int slot, int id, string name, string clip, string art, bool loop = false, int cool = -1)
            {
                var d = new BakalActDef
                {
                    Phase = 2,
                    Slot = slot,
                    Cool = cool,
                    Id = id,
                    Name = name,
                    Clip = clip,
                    Art = art,
                    Face = false,
                    Uninterruptible = true,
                    Loop = loop
                };
                l.Add(d);
                return d;
            }

            A(10, 0, "Attack_FarBreath_1", "bakal2/attack_farbreath_1/attack_farbreath_1", "p2_fb1");
            A(-1, 2116, "Attack_FarBreath_1_1", "bakal2/attack_farbreath_1_1/attack_farbreath_1_1", "p2_fb11", true);
            A(-1, 2117, "Attack_FarBreath_1_2", "bakal2/attack_farbreath_1_2/attack_farbreath_1_2", "p2_fb12");
            A(12, 0, "Attack_FeverTime_1", "bakal2/attack_fevertime_1/patternstart/attack_wildcannon_1_1", "p2_fv1");
            A(-1, 2122, "Attack_FeverTime_1_4_Start", "bakal2/attack_fevertime_1/casting/mainpattern05casting_body", "p2_fv14");
            A(-1, 2123, "Attack_FeverTime_1_1", "bakal2/attack_fevertime_1/howling/mainpattern05howling_body", "p2_fv11");
            A(-1, 2124, "Attack_FeverTime_1_2", "bakal2/attack_fevertime_1/landing/mainpattern05landing_body", "p2_fv12");
            A(-1, 2126, "Attack_FeverTime_1_5_Wait", "bakal2/attack_fevertime_1/patternwait/jump/mainpattern05jump_body", "p2_fv15");
            A(
                -1,
                2127,
                "Attack_FeverTime_1_6_Landing",
                "bakal2/attack_fevertime_1/patternwait/landing/mainpattern05landing_body",
                "p2_fv16");
            A(-1, 2125, "Attack_FeverTime_1_3", "bakal2/attack_fevertime_1/patternlast/patternlast", "p2_fv13");
            // fever AI attacks (Bakal_2Phase_Fever.lua): cooltimes 17 0 / 10000, 18 0 / 20000, 19 0 / 10000 (BakalAiRules.Init2 / Cool2)
            var t = A(
                17,
                0,
                "Attack_Fever_TackleJump",
                "bakal2/attack_fevertime_1/tacklejump/bakalbreathtacklejumpattack_54",
                "p2_fvtj",
                false,
                17);
            t.Face = true;
            var f = A(18, 0, "Attack_Fever_FireStomp_1", "bakal2/attack_fevertime_1/firestomp/attack_firestomp_1", "p2_fvfs", false, 18);
            f.Face = true;
            A(-1, 2141, "Attack_Fever_FireStomp_1_1", "bakal2/attack_fevertime_1/firestomp/effect/bakalstompfoot_body", "p2_fvfs11");
            A(-1, 2142, "Attack_Fever_FireStomp_1_2", "bakal2/attack_fevertime_1/firestomp/attack_firestomp_1_2", "p2_fvfs12");
            var n = A(19, 0, "Attack_Fever_Normal", "bakal2/attack_fevertime_1/normalattack/1/attack_normal_1", "p2_fvn", false, 19);
            n.Face = true;
        }

        // ---- rooms ----
        // MOVE MAP OBJECT POS on Bakal: he changes room (room-local px); a running script move is cancelled
        void BmBossToRoom(int room, float lx, float ly, int z)
        {
            BakalBossRoom = room;
            BakalAiVar[BakalAiRules.VSmOn] = 0;
            Boss.Position = ClampPosition(BakalWorld(
                Mathf.Clamp(lx, -BakalObjRules.RoomHalfXPx, BakalObjRules.RoomHalfXPx),
                Mathf.Clamp(ly, -BakalObjRules.RoomHalfYPx, BakalObjRules.RoomHalfYPx)));
            BakalAiVar[BakalAiRules.VBossZ] = z;
            Emit("BakalBossRoom", Boss.Position, room, -1);
        }

        int BmAliveIn(int room)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == room)
                {
                    n++;
                }
            }

            return n;
        }

        float BmPlayerZ(PlayerState p) => p.JumpHeight * BakalAiRules.HeightPx;

        // a body box set of Bakal against the players of his room (one hit per player per mask reset)
        void BmBossBoxes(short[] boxes, float bonus, int maskSlot, string tag, int src)
        {
            int mask = Bm(maskSlot);
            var s = BkBossPx;
            BakalBoxHits(BossRoomId, s.x, s.y, BakalAiVar[BakalAiRules.VBossZ], BkDir, boxes, ref mask, bonus, tag, src);
            BmSet(maskSlot, mask);
        }

        // ptInCircle(px, py, bx, by, r, 29): dx^2 + (dy / 0.29)^2 <= r^2 (reading), APPEND HIT on damage-enabled players of Bakal's room
        void BmCircleHit(float r, float bonus, string tag, int src)
        {
            var s = BkBossPx;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoomId || p.Invulnerable > 0)
                {
                    continue;
                }

                var q = BakalPx(p.Position);
                double dx = q.x - s.x, dy = (q.y - s.y) / .29;

                if (dx * dx + dy * dy <= r * r)
                {
                    BmHitPlayer(p, bonus, tag, src);
                }
            }
        }

        // ---- WildCannonMap_1_3: Bakal and the target jump to a random room with x != his x and y != his y (randomRangeExcept on each axis) ----
        void BmWcmJump()
        {
            int cur = BossRoomId < 9 ? BossRoomId : BossRoom, cx = cur % 3, cy = cur / 3;
            int nx = (int)(NextRandom() % 2u);

            if (nx >= cx)
            {
                nx++;
            }

            int ny = (int)(NextRandom() % 2u);

            if (ny >= cy)
            {
                ny++;
            }

            int room = ny * 3 + nx;
            var tp = BmWcmTargetPx();
            float lx = tp.x - 450, ly = tp.y; // MOVE MAP OBJECT POS x 'target_xpos - 450' y target_ypos z 600
            BmBossToRoom(room, lx, ly, 600);
            BkMove(Boss.Position, 0, 0, 300, 1);
            int t = Bm(BakalMainRules2.Target);

            if (t == -2)
            {
                for (int i = 0; i < BakalObjRules.Cap; i++)
                {
                    int b = i * BakalObjRules.Stride;

                    if (BakalObj[b] == BakalMainRules3.WcmDummy)
                    {
                        BakalObj[b + BakalObjRules.ORoom] = room;
                        BkObjSetPx(b, new Vector2(lx, ly));
                    }
                }
            }
            else
            {
                var p = BkPlayer(t);

                if (p != null && p.Hp > 0)
                {
                    BmMoveMap(p, room, lx, ly, 2000);
                }
            }

            Emit("BakalWcmJump", Boss.Position, room, t);
        }

        // ================= FarBreath (atk 10) =================
        bool BmScriptFarBreath(BakalActDef d, float ms, float cms)
        {
            switch (d.Id)
            {
                case 210:
                    if (BkE(0, true))
                    {
                        BmEndMeteors();
                        BmNotice(32);
                        BmSet(BmC0, 10);
                        BmPathGate(BakalMainRules2.PgRed, true);
                    } // FarBreath_1 f0 RED DUNGEON MODE (p2-actions-full.txt 1160)
                    if (BkE(1, ms >= 3440))
                    {
                        BkMove(Boss.Position, 1000, ms, ms + 120, 1);
                    }

                    if (BkE(2, ms >= 3560))
                    {
                        BmBossToRoom(BakalExtraRoom, 1043 - BakalMainRules4.FbOriginX, 264 - BakalMainRules4.FbOriginY, 1000);
                    }

                    if (BkE(3, ms >= 4860))
                    {
                        BkMove(Boss.Position, 250, ms, ms + 180, 1);

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Departed)
                            {
                                continue;
                            }

                            BmMoveMap(
                                p,
                                BakalExtraRoom,
                                BkRr(710, 1310) - BakalMainRules4.FbOriginX,
                                BkRr(300, 500) - BakalMainRules4.FbOriginY,
                                2000);
                        }
                    }
                    if (BkE(4, ms >= 5520))
                    {
                        for (int i = 0; i < Players.Count && i < 4; i++)
                        {
                            if (!Players[i].Departed)
                            {
                                BmSet(BakalMainRules2.PFlag + i, 1); // farbreathbuff on every player
                            }
                        }
                    }

                    if (BkE(5, ms >= 5880))
                    {
                        var s = BkBossPx;
                        BakalObjSpawn(BakalMainRules4.FbManager, BossRoomId, s.x, s.y, 0, 1);
                    }
                    if (BkE(6, ms >= 6120))
                    {
                        BmSet(BmC0 + 1, 10);
                        BmSet(BmC0 + 2, -1);
                        BmSet(BmC0 + 3, -1);
                        return BmChainIdle(2116);
                    }
                    break;
                case 2116:
                    {
                        if (BkE(0, true))
                        {
                            BmNum(BakalMainRules4.NumFarBreath, 10);
                            BakalAiVar[BakalAiRules.VBossZ] = 250;
                        }

                        int k = (int)(ms / 1860f);
                        float inLoop = ms - k * 1860f;

                        if (k > Bm(BmC0 + 2))
                        {
                            BmSet(BmC0 + 2, k); // f0: select := randomExcept(6, 1, select); count <= 0 -> FarBreath_1_2
                            int prev = Bm(BakalMainRules4.FbSelect) - 1;
                            int r;

                            if (prev < 0)
                            {
                                r = (int)(NextRandom() % 6u);
                            }
                            else
                            {
                                r = (int)(NextRandom() % 5u);

                                if (r >= prev)
                                {
                                    r++;
                                }
                            }

                            BmSet(BakalMainRules4.FbSelect, r + 1);

                            if (Bm(BmC0 + 1) <= 0)
                            {
                                BmNumEnd();
                                return BmChainIdle(2117);
                            }
                        }

                        if (inLoop >= 1260 && k > Bm(BmC0 + 3) && Bm(BmC0 + 1) > 0)
                        {
                            BmSet(BmC0 + 3, k);
                            int c = Bm(BmC0 + 1) - 1;
                            BmSet(BmC0 + 1, c);
                            BmNum(BakalMainRules4.NumFarBreath, c);
                            var s = BkBossPx;
                            BmFarBall(Bm(BakalMainRules4.FbSelect) - 1, s.x, s.y, BossRoomId);

                            if (c == 0)
                            {
                                BmKillKinds(BakalMainRules4.FbManager, BakalMainRules4.FbManager);
                            }
                        }

                        break;
                    }
                case 2117:
                    if (BkE(0, true))
                    {
                        BmKillKinds(BakalMainRules4.FbManager, BakalMainRules4.FbManager);
                        BmNumEnd();
                        BakalAiVar[BakalAiRules.VBossZ] = 250;
                    }
                    if (BkE(1, ms >= 2480))
                    {
                        BakalObjSpawn(
                            BakalMainRules4.FbLandCrash,
                            BakalExtraRoom,
                            1130 - BakalMainRules4.FbOriginX,
                            460 - BakalMainRules4.FbOriginY,
                            0,
                            1,
                            2400,
                            650);
                        BakalObjSpawn(BakalMainRules4.FbLandCrash, BossRoom, 120, 60, 0, 1, 2400, 650);
                    }
                    if (BkE(2, ms >= 3260))
                    {
                        BkMove(Boss.Position, 1000, ms, ms + 240, 1);
                    }

                    if (BkE(3, ms >= 3500))
                    {
                        BmBossToRoom(BossRoom, 0, 0, 1000);
                        BmNotice(33);
                        BmPathGate(BakalMainRules2.PgGreen, true);
                        BmPgStrip(); // f13 B9 GREEN DUNGEON MODE; B10 MOVE MAP + REMOVE APPENDAGE (p2-actions-full.txt 1993 / 2051)
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Departed)
                            {
                                continue;
                            }

                            BmMoveMap(p, BossRoom, BkRr(-300, 300), BkRr(-100, 100), 0);
                        }
                    }
                    // T6 (ON by B9, CHECK TIME 80): Bakal in (1,5) -> YELLOW MAP MODE (p2-actions-full.txt 2065); first check read as +80 ms (CHECK TIME's first
                    //  fire time is 미확인, inventory 4.3); Bakal is in (1,5) from f13 on
                    if (BkE(7, ms >= 3580) && BakalBossRoom == BossRoom)
                    {
                        BmPathGate(BakalMainRules2.PgYellow);
                    }

                    if (BkE(4, ms >= 4720))
                    {
                        BkMove(Boss.Position, 0, ms, ms + 120, 1);
                    }

                    if (BkE(5, ms >= 4840))
                    {
                        for (int i = 0; i < Players.Count && i < 4; i++)
                        {
                            var p = Players[i];

                            if (p.Departed || Bm(BakalMainRules2.PFlag + i) != 1)
                            {
                                continue;
                            }

                            BmSet(BakalMainRules2.PFlag + i, 0);
                            BmFinalDamage(p, BakalMainRules2.BuffMs);
                            Emit("BakalMoment", p.Position, 135, p.Id);
                        }
                    }

                    if (BkE(6, ms >= 6340))
                    {
                        BmEnd();
                    }

                    break;
            }

            return false;
        }

        // farbreathball ARG type at Bakal (z 380): 0..2 vertical drops, 3 / 4 lanes, 5 = a type 0 + a type 2
        void BmFarBall(int type, float x, float y, int room)
        {
            if (type == 5)
            {
                BmFarBall(0, x, y, room);
                BmFarBall(2, x, y, room);
                return;
            }

            int ox = BakalMainRules4.FbOriginX, oy = BakalMainRules4.FbOriginY;
            int dx, dy;

            if (type <= 2)
            {
                dx = (type == 0 ? BkRr(200, 800) : type == 1 ? BkRr(800, 1200) : BkRr(1200, 1800)) - ox;
                dy = 220 - oy;
            }
            else
            {
                dx = BkRr(600, 1400) - ox;
                dy = (type == 3 ? 300 : 500) - oy;
            }

            int s = BakalObjSpawn(BakalMainRules4.FbBall, room, x, y, 380, 1, type, dx, dy, type >= 3 ? 400 + BkLr(0, 100) : 0);

            if (s < 0)
            {
                return;
            }

            int b = s * BakalObjRules.Stride;
            BakalObj[b + BakalObjRules.OCX] = (int)Math.Round(x * BakalObjRules.Fx);
            BakalObj[b + BakalObjRules.OCY] = (int)Math.Round(y * BakalObjRules.Fx);
            Emit("BakalFarBall", BakalObjWorld(s), type, -1);
        }

        // ================= FeverTime (atk 12) =================
        // BmC0+1 fever mode, +2 hero seat + 1, +3 goal, +4 race start tick, +5 firewall end tick, +6 hidden, +7 wait start tick, +8 landed (P-T3 armed),
        //  +9 x1.3 taken until, +10 ring control start tick, +11 started makers mask, +12 wait 10 s done, +13 makers 2nd r_2 run; BmS0+40..43 per-seat record
        public bool BakalFeverMode => !IsNabel && BkM(BakalMainRules.MActive) == 12 && Boss.Phase == 2 && Bm(BmC0 + 1) == 1;
        public bool BakalFeverHidden => !IsNabel && BkM(BakalMainRules.MActive) == 12 && Boss.Phase == 2 && Bm(BmC0 + 6) == 1;

        public int BakalFeverRecord(int seat) => seat >= 0 && seat < 4 ? Bm(BakalMainRules2.BmS0 + 40 + seat) : 0;
        public int BakalFeverGoal => Bm(BmC0 + 3);
        public int BakalFeverHero => Bm(BmC0 + 2) - 1;
        float BmFeverTaken => !IsNabel && BkM(BakalMainRules.MActive) == 12 && TickIndex < Bm(BmC0 + 9) ? 1.3f : 1f;

        void BmFeverRecord(PlayerState owner, float amount)
        {
            if (!BakalFeverMode || owner == null)
            {
                return;
            }

            int k = BmSlotOf(owner);
            BmSet(BakalMainRules2.BmS0 + 40 + k, Bm(BakalMainRules2.BmS0 + 40 + k) + (int)Math.Round(amount));
        }

        // Bakal_2Phase_Fever.lua: ex = random(10), p = random(70) (1..n); each step only when off cooltime, else falls through
        int BakalThinkFever()
        {
            int ex = 1 + (int)(NextRandom() % 10u), p = 1 + (int)(NextRandom() % 70u);

            if (ex < 5)
            {
                if (p < 10 && !BakalCooling(0))
                {
                    return 0;
                }

                if (p < 20 && !BakalCooling(1))
                {
                    return 1;
                }

                if (p < 30 && !BakalCooling(2))
                {
                    return 2;
                }

                if (p < 50 && !BakalCooling(3))
                {
                    return 3;
                }

                if (p < 70 && !BakalCooling(15))
                {
                    return 15;
                }

                return -1;
            }

            if (p < 20 && !BakalCooling(17))
            {
                return 17;
            }

            if (p < 40 && !BakalCooling(18))
            {
                return 18;
            }

            if (p < 70 && !BakalCooling(19))
            {
                return 19;
            }

            return -1;
        }

        void BmAreaAttack(int delayMs)
        {
            var s = BkBossPx;
            int o = BakalObjSpawn(BakalMainRules4.FvArea, BossRoomId, s.x, s.y, 0, 1, delayMs);

            if (o >= 0)
            {
                Emit("BakalFeverArea", Boss.Position, delayMs, -1);
            }
        }

        static bool BmAwakening(int i)
        {
            if (i < 0 || i >= SkillBook.Count)
            {
                return true;
            }

            var id = (SkillId)i;
            return SkillBook.Get(id).Kind == SkillKind.Awakening || MuseRules.IsAwakening(id);
        }

        bool BmScriptFever(BakalActDef d, float ms, float cms)
        {
            switch (d.Id)
            {
                case 212:
                    if (BkE(0, true))
                    {
                        BmEndMeteors();
                        BmSet(BmC0, 12);
                        BkMove(Boss.Position, 1000, 0, 120, 1);

                        if (BossRoomId != BossRoom)
                        {
                            BmPathGate(BakalMainRules2.PgGreen);
                        }
                    } // FeverTime_1 ON SET ACTION: Bakal not in (1,5) -> GREEN (p2-actions-full.txt 3140)
                    if (BkE(1, ms >= 420))
                    {
                        BmNotice(41);
                        BmBossToRoom(BossRoom, 60 - BakalMainRules4.Fx0, 379 - BakalMainRules4.Fy0, 1000);
                        BmPathGate(BakalMainRules2.PgYellow); // T9 (Bakal in (1,5)) -> YELLOW, with T12's pull below (p2-actions-full.txt 3107; same moment as the sim's pull)
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (!p.Departed && p.RoomId != BossRoom)
                            {
                                BmMoveMap(p, BossRoom, 0, 0, 2000);
                            }
                        }
                    }
                    if (BkE(2, ms >= 2420))
                    {
                        BkMove(Boss.Position, 0, ms, ms + 60, 1);
                    }

                    if (BkE(3, ms >= 2630))
                    {
                        BkMove(BkFwd(200), 0, ms, 3110, 1);
                    }

                    if (BkE(4, ms >= 3830))
                    {
                        return BmChainIdle(2122);
                    }

                    break;
                case 2122:
                    if (BkE(0, ms >= 3050))
                    {
                        BmSet(BmC0 + 1, 1);
                        BmSet(BmC0 + 2, 0);
                        BmSet(BmC0 + 3, Math.Max(1, (int)Math.Round(Boss.MaxHp * .0016f)));
                        BmSet(BmC0 + 4, TickIndex);

                        for (int k = 0; k < 4; k++)
                        {
                            BmSet(BakalMainRules2.BmS0 + 40 + k, 0);
                        }

                        BmSet(BmC0 + 9, TickIndex + BakalMsTicks(30000));
                        BmCast(30000, 42, -1, BakalMainRules2.CastScreen);
                        Emit("BakalFeverStart", Boss.Position, Bm(BmC0 + 3), -1);
                    }
                    break;
                case 217: // Fever_TackleJump: target = a random player in the room; f18-f22 up, f23-f24 to the target (-120, -50), f25 down; boxes f26-f27
                    if (BkE(0, true))
                    {
                        var t = BkRandomInRoom(BossRoomId);
                        BmSet(BakalMainRules2.BmS0 + 44, t != null ? t.Id : -1);
                        BmAreaAttack(3790);
                        BmSet(BakalMainRules2.BmS0 + 45, 0);
                    }
                    if (BmF(d, 18, cms))
                    {
                        BkMove(
                            Boss.Position,
                            1000,
                            ms,
                            ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 23) - MonsterPoseClips.MsBeforeFrame(d.Handle, 18),
                            1);
                    }

                    if (BmF(d, 23, cms))
                    {
                        var t = BkPlayer(Bm(BakalMainRules2.BmS0 + 44));

                        if (t != null && t.RoomId == BossRoomId)
                        {
                            var q = BakalPx(t.Position);
                            BkMove(
                                BakalWorld(q.x - 120 * BkDir, q.y - 50),
                                1000,
                                ms,
                                ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 25) - MonsterPoseClips.MsBeforeFrame(d.Handle, 23),
                                1);
                        }
                    }
                    if (BmF(d, 25, cms))
                    {
                        BkMove(Boss.Position, 0, ms, ms + 90, 1);
                    }

                    if (cms >= MonsterPoseClips.MsBeforeFrame(d.Handle, 26) && cms < MonsterPoseClips.MsBeforeFrame(d.Handle, 28))
                    {
                        BmBossBoxes(BakalMainRules4.Tackle, 150, BakalMainRules2.BmS0 + 45, "BakalFeverTackle", 9217);
                    }

                    break;
                case 218: // Fever_FireStomp_1 -> etc 41 at f12
                    if (BkE(0, true))
                    {
                        BmAreaAttack(5730);
                    }

                    if (BmF(d, 12, cms))
                    {
                        return BmChainIdle(2141);
                    }

                    break;
                case 2141: // f2..: 4 x CIRCLE 6 firepillars 420 / 540 / 660 / 780 every 200 ms (OFFSET 200 0, RANDOM 70 50, START ANGLE 30 + sum rr(30,50)); f5 boxes; f8 -> etc 42
                    if (BkE(0, true))
                    {
                        BmSet(BakalMainRules2.BmS0 + 45, 0);
                        BmSet(BakalMainRules2.BmS0 + 46, 30);
                    }
                    for (int r = 0; r < 4; r++)
                    {
                        if (BkE(1 + r, cms >= MonsterPoseClips.MsBeforeFrame(d.Handle, 2) + 200 * r))
                        {
                            int a = Bm(BakalMainRules2.BmS0 + 46) + BkRr(30, 50);
                            BmSet(BakalMainRules2.BmS0 + 46, a);
                            BkCircle(BakalObjRules.Pillar2, 6, 420 + 120 * r, 200, 0, a, 70, 50, true, 2100, 2500);
                        }
                    }

                    if (BmF(d, 5, cms)
                        || cms >= MonsterPoseClips.MsBeforeFrame(d.Handle, 5) && cms < MonsterPoseClips.MsBeforeFrame(d.Handle, 6))
                    {
                        BmBossBoxes(BakalMainRules4.Stomp11, 150, BakalMainRules2.BmS0 + 45, "BakalFeverStomp", 9241);
                    }

                    if (BmF(d, 8, cms))
                    {
                        return BmChainIdle(2142);
                    }

                    break;
                case 2142:
                    if (BkE(0, true))
                    {
                        BmSet(BakalMainRules2.BmS0 + 45, 0);
                    }

                    if (cms >= MonsterPoseClips.MsBeforeFrame(d.Handle, 14) && cms < MonsterPoseClips.MsBeforeFrame(d.Handle, 15))
                    {
                        BmBossBoxes(BakalMainRules4.Stomp12, 250, BakalMainRules2.BmS0 + 45, "BakalFeverStomp2", 9242);
                    }

                    break;
                case 219:
                    { // Fever_Normal: attack info swaps f0 Normal_1 (75) / f12 Normal_2 (75) / f17 Normal_3 (100); RESET every frame 6-14 (reading: per box window)
                        if (BkE(0, true))
                        {
                            BmAreaAttack(4390);
                            BmSet(BakalMainRules2.BmS0 + 45, 0);
                        }

                        if (BmF(d, 4, cms))
                        {
                            BkMove(
                                BkFwd(80),
                                0,
                                ms,
                                ms + MonsterPoseClips.MsBeforeFrame(d.Handle, 6) - MonsterPoseClips.MsBeforeFrame(d.Handle, 4),
                                1);
                        }

                        if (BmF(d, 12, cms))
                        {
                            BmSet(BakalMainRules2.BmS0 + 45, 0);
                            BkMove(BkFwd(100), 0, ms, ms + 120, 1);
                        }

                        if (BmF(d, 23, cms))
                        {
                            BmSet(BakalMainRules2.BmS0 + 45, 0);
                        }

                        int f4 = MonsterPoseClips.MsBeforeFrame(d.Handle, 4),
                            f6 = MonsterPoseClips.MsBeforeFrame(d.Handle, 6),
                            f12 = MonsterPoseClips.MsBeforeFrame(
                            d.Handle,
                            12),
                            f14 = MonsterPoseClips.MsBeforeFrame(d.Handle, 14),
                            f23 = MonsterPoseClips.MsBeforeFrame(d.Handle, 23),
                            f24 = MonsterPoseClips.MsBeforeFrame(d.Handle, 24);

                        if (cms >= f4 && cms < f6)
                        {
                            BmBossBoxes(BakalMainRules4.Nor1, 75, BakalMainRules2.BmS0 + 45, "BakalFeverNormal", 9219);
                        }

                        if (cms >= f12 && cms < f14)
                        {
                            BmBossBoxes(BakalMainRules4.Nor2, 75, BakalMainRules2.BmS0 + 45, "BakalFeverNormal", 9219);
                        }

                        if (cms >= f23 && cms < f24)
                        {
                            BmBossBoxes(BakalMainRules4.Nor3, 100, BakalMainRules2.BmS0 + 45, "BakalFeverNormal", 9219);
                        }

                        if (BmF(d, 23, cms))
                        {
                            bool diag = BkRr(12, 13) == 13;

                            for (int k = 0; k < 4; k++)
                            {
                                int a = (diag ? 45 : 0) + 90 * k;
                                BkSpawn(BakalObjRules.CircleOut2, 0, 0, 1, k % 2 == 0 ? -20 : 20, 29, 1200, 800, a);
                            }
                        }

                        break;
                    }
                case 2123: // fever end
                    if (BkE(0, true))
                    {
                        BmSet(BmC0 + 1, 0);

                        for (int i = 0; i < Players.Count && i < 4; i++)
                        {
                            if (Players[i].RoomId == BossRoomId)
                            {
                                BmSet(BakalMainRules2.PFeverUntil + i, 0);
                            }
                        }

                        BmKillKinds(BakalMainRules4.FvArea, BakalMainRules4.FvArea);
                        BmCastCancel();
                        Emit("BakalFeverEnd", Boss.Position, Bm(BmC0 + 2) - 1, -1);
                    }
                    if (BkE(1, ms >= 540))
                    {
                        BakalObjSpawn(BakalMainRules4.FvMaker, 1, 0, 0, 0, 1, 0);
                        BakalObjSpawn(BakalMainRules4.FvMaker, 7, 0, 0, 0, 1, 0);
                    }
                    if (BkE(2, ms >= 660))
                    {
                        BakalObjSpawn(BakalMainRules4.FvFactory, 5, 0, 0, 0, 1, 0);
                        BakalObjSpawn(BakalMainRules4.FvFactory, 2, 0, 0, 0, 1, 0);
                        BakalObjSpawn(BakalMainRules4.FvFactory, 1, 0, 0, 0, 1, 1);
                    }
                    if (BkE(3, ms >= 1060))
                    {
                        foreach (int r in new[] { 5, 2, 3, 6 })
                        {
                            BakalObjSpawn(BakalMainRules4.FvMaker, r, 0, 0, 0, 1, 1);
                        }
                    }

                    if (BkE(4, ms >= 1360))
                    {
                        BakalObjSpawn(BakalMainRules4.FvFactory, 3, 0, 0, 0, 1, 0);
                        BakalObjSpawn(BakalMainRules4.FvFactory, 6, 0, 0, 0, 1, 0);
                        BakalObjSpawn(BakalMainRules4.FvFactory, 7, 0, 0, 0, 1, 1);
                    }
                    if (BkE(5, ms >= 2090))
                    {
                        BkMove(BakalWorld(810 - BakalMainRules4.Fx0, 400 - BakalMainRules4.Fy0), 1000, ms, ms + 300, 1);
                    }

                    if (BkE(6, ms >= 3890))
                    {
                        return BmChainIdle(2124);
                    }

                    break;
                case 2124: // landing at 810 / 400, the flame waves, the gates, the fields
                    if (BkE(0, true))
                    {
                        BmBossToRoom(BossRoom, 810 - BakalMainRules4.Fx0, 400 - BakalMainRules4.Fy0, 0);
                        BmKillKinds(BakalMainRules4.FvArea, BakalMainRules4.FvArea);
                        BmCastCancel();
                        BmCircleHit(350, 0, "BakalFeverImpact", 9224);
                        BmBakalWaves(1, BakalMainRules4.BakalWavesL);
                        BmSet(BakalMainRules2.BmS0 + 45, 0);
                    }
                    if (BkE(1, ms >= 960))
                    {
                        BmBakalWaves(2, BakalMainRules4.BakalWavesR);
                    }

                    if (BkE(2, ms >= 1560))
                    {
                        var m = BakalMainRules4.Makers;

                        for (int i = 0; i < m.Length; i += 5)
                        {
                            BmMakerWaves(m[i], m[i + 1] - BakalMainRules4.Fx0, m[i + 2] - BakalMainRules4.Fy0, m[i + 3]);
                        }
                    }
                    if (ms >= 2700 && ms < 5070)
                    {
                        if (((int)(ms / 500f)) != ((int)((ms - 1000f / 60f) / 500f)))
                        {
                            BmSet(BakalMainRules2.BmS0 + 45, 0);
                        }

                        BmBossBoxes(BakalMainRules4.FvImpact, 0, BakalMainRules2.BmS0 + 45, "BakalFeverImpact", 9224);
                    }
                    if (BkE(3, ms >= 4320))
                    {
                        BmGate(4, 0, -1, false);
                        BmGate(4, 0, 1, false);
                        BmGate(5, -1, 0, false);
                        BmGate(5, 0, -1, false);
                        BmGate(5, 0, 1, false);
                        BmGate(2, -1, 0, false);
                        BmGate(2, 0, 1, false);
                        BmGate(1, -1, 0, false);
                        BmGate(1, 1, 0, false);
                        BmGate(1, 0, 1, false);
                        BmGate(3, 1, 0, false);
                        BmGate(3, 0, -1, false);
                        BmGate(3, 0, 1, false);
                        BmGate(6, 1, 0, false);
                        BmGate(6, 0, -1, false);
                        BmGate(7, -1, 0, false);
                        BmGate(7, 1, 0, false);
                        BmGate(7, 0, -1, false);
                        Emit("BakalFeverGates", Boss.Position, 0, -1);
                        BmPathGate(BakalMainRules2.PgGreen);
                    } // FeverTime_1_2 f20 GREEN with GATE ENABLE (p2-actions-full.txt 3768)
                    if (BkE(4, ms >= 5070))
                    {
                        var w = BakalMainRules4.WaitFields;

                        for (int i = 0; i < w.Length; i += 3)
                        {
                            int f = BakalObjSpawn(
                                BakalMainRules4.FvField,
                                w[i],
                                w[i + 1] - BakalMainRules4.Fx0,
                                w[i + 2] - BakalMainRules4.Fy0,
                                0,
                                1,
                                1);

                            if (f >= 0)
                            {
                                BakalObjAct(f * BakalObjRules.Stride, 3);
                            }
                        }
                    }
                    if (BkE(5, ms >= 5820))
                    {
                        var c = BakalMainRules4.CentreFields;

                        for (int i = 0; i < c.Length; i += 2)
                        {
                            BakalObjSpawn(
                                BakalMainRules4.FvField,
                                BossRoom,
                                c[i] - BakalMainRules4.Fx0,
                                c[i + 1] - BakalMainRules4.Fy0,
                                0,
                                1,
                                0);
                        }

                        BmStartWaves(BossRoom);
                    }
                    if (BkE(6, ms >= 6170))
                    {
                        BmSet(BmC0 + 5, TickIndex + BakalMsTicks(55000));
                        BmSet(BmC0 + 10, TickIndex);
                        BmSet(BmC0 + 11, 0);
                        return BmChainIdle(2126);
                    }
                    break;
                case 2126: // off the map; T4 at 10 s; T3 (an alive player in Bakal's room after 10 s) / T2 50000 -> landing
                    if (BkE(0, true))
                    {
                        BmSet(BmC0 + 7, TickIndex);
                        BmSet(BmC0 + 12, 0);
                    }
                    if (BkE(1, ms >= 2160))
                    {
                        BmSet(BmC0 + 6, 1);
                        Emit("BakalFeverHide", Boss.Position, 0, -1);
                    }
                    if (BkE(2, ms >= 10000))
                    {
                        BmSet(BmC0 + 12, 1);
                        BmGate(1, 0, 1, true);
                        BmGate(7, 0, -1, true);

                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;
                            int k = BakalObj[b];

                            if ((k == BakalMainRules4.FvField || k == BakalMainRules4.FvBundle)
                                && BakalObj[b + BakalObjRules.ORoom] == BossRoom
                                && BakalObj[b + BakalObjRules.OAct] < 2)
                            {
                                BakalObjAct(b, 2);
                            }
                        }
                    }
                    if (Bm(BmC0 + 12) == 1 && BmAliveIn(BossRoom) > 0 || ms >= 50000)
                    {
                        return BmChainIdle(2127);
                    }

                    break;
                case 2127:
                    if (BkE(0, true))
                    {
                        BmSet(BmC0 + 6, 0);
                        BmBossToRoom(BossRoom, 810 - BakalMainRules4.Fx0, 400 - BakalMainRules4.Fy0, 1000);
                        BmPathGate(BakalMainRules2.PgYellow);
                    } // FeverTime_1_6_Landing ON SET ACTION YELLOW (p2-actions-full.txt 4611)
                    if (BkE(1, ms >= 2000))
                    {
                        BkMove(Boss.Position, 0, ms, ms + 60, 1);
                        BmCircleHit(425, 300, "BakalFeverLanding", 9227);
                        BmSet(BmC0 + 8, 1);
                    }
                    break;
                case 2125: // FeverTime_1_3
                    if (BkE(0, true))
                    {
                        BmSet(BmC0 + 5, 0);
                        BmSet(BmC0 + 8, 0);
                        BmPathGate(BakalMainRules2.PgYellow); // FeverTime_1_3 f0 YELLOW (p2-actions-full.txt 4043)
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;
                            int k = BakalObj[b];

                            if (k == BakalMainRules3.Soldier && BakalObj[b + BakalObjRules.OP2] > 0
                                || k >= BakalMainRules4.FvWave && k <= BakalMainRules4.FvMaker)
                            {
                                BakalObjKill(b);
                            }
                        }

                        BmSet(BakalMainRules2.Gates, 0);
                    }
                    if (BkE(1, ms >= 120))
                    {
                        var first = Players.Find(p => !p.Departed);

                        if (first != null && first.RoomId != BossRoom)
                        {
                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (!p.Departed)
                                {
                                    BmMoveMap(p, BossRoom, 0, 0, 2000);
                                }
                            }
                        }
                    }
                    if (BkE(2, ms >= 1080))
                    {
                        BmEnd();
                    }

                    break;
            }

            return false;
        }

        void BmBakalWaves(int dir, int[] w)
        {
            var s = BkBossPx;

            for (int i = 0; i < w.Length; i += 3)
            {
                BakalObjSpawn(BakalMainRules4.FvWave, BossRoom, s.x + w[i], s.y + w[i + 1], 0, dir == 1 ? -1 : 1, dir, 150, w[i + 2]);
            }
        }

        void BmMakerWaves(int room, float x, float y, int dir)
        {
            var w = BakalMainRules4.MakerWaves;

            for (int i = 0; i < w.Length; i += 3)
            {
                BakalObjSpawn(BakalMainRules4.FvWave, room, x + w[i], y + w[i + 1], 0, dir == 1 ? -1 : 1, dir, 90, w[i + 2]);
            }
        }

        void BmStartWaves(int room)
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules4.FvWave
                    && BakalObj[b + BakalObjRules.ORoom] == room
                    && BakalObj[b + BakalObjRules.OAct] == 0)
                {
                    BakalObjAct(b, 1);
                }
            }
        }

        // per tick while FeverTime runs (P-T1 / P-T2: the damage race; ControlFlameWave)
        void UpdateBmFever()
        {
            if (Bm(BmC0 + 1) == 1 && Bm(BmC0 + 2) == 0)
            {
                int goal = Bm(BmC0 + 3);

                for (int k = 0; k < 4 && k < Players.Count; k++)
                {
                    var p = Players[k];

                    if (p.Departed || p.RoomId != BossRoomId || Bm(BakalMainRules2.BmS0 + 40 + k) < goal)
                    {
                        continue;
                    }

                    BmSet(BmC0 + 2, k + 1);
                    Emit("BakalFeverHero", p.Position, k, p.Id);

                    for (int i = 0; i < Players.Count && i < 4; i++)
                    {
                        var q = Players[i];

                        if (q.Hp <= 0 || q.Departed || q.RoomId != BossRoomId)
                        {
                            continue;
                        }

                        BmSet(BakalMainRules2.PFeverUntil + i, TickIndex + BakalMsTicks(25000));

                        for (int c = 0; c < q.Cooldowns.Length; c++)
                        {
                            if (!BmAwakening(c))
                            {
                                q.Cooldowns[c] = 0f;
                            }
                        }

                        Emit("BakalFeverAura", q.Position, 60, q.Id);
                    }

                    break;
                }
            }

            if (Bm(BmC0 + 10) > 0)
            {
                float t = (TickIndex - Bm(BmC0 + 10)) * 1000f / 60f;
                var m = BakalMainRules4.Makers;
                int started = Bm(BmC0 + 11);

                for (int i = 0; i < 6; i++)
                {
                    if ((started & (1 << i)) != 0 || t < m[i * 5 + 4])
                    {
                        continue;
                    }

                    started |= 1 << i;
                    BmStartWaves(m[i * 5]);
                }

                if (Bm(BmC0 + 13) == 0 && t >= 30000)
                {
                    BmSet(BmC0 + 13, 1);
                    BmMakerWaves(m[10], m[11] - BakalMainRules4.Fx0, m[12] - BakalMainRules4.Fy0, m[13]);
                    BmStartWaves(m[10]);
                } // r_2 REPEAT 2
                BmSet(BmC0 + 11, started);
            }
        }

        bool UpdateBmFeverIdle()
        {
            // TARGET CASTING 30000 expiry: NEXT BEHAVIOR WHEN STAND -> etc 23
            if (Bm(BmC0 + 1) == 1 && BmCastDone)
            {
                BmCastCancel();
                BakalChain(2123);
                return true;
            }

            // P-T3 (after the landing): (a) end time reached or (b) every alive player in Bakal's room -> etc 25
            if (Bm(BmC0 + 8) == 1)
            {
                int alive = BmAliveCount();

                if (TickIndex >= Bm(BmC0 + 5) || alive > 0 && BmAliveIn(BossRoomId) >= alive)
                {
                    BmSet(BmC0 + 8, 0);
                    BakalChain(2125);
                    return true;
                }
            }

            return false;
        }

        // ---- objects ----
        bool UpdateBakalMainObjectP2Rooms(int s, int b, int k, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct], room = o[b + BakalObjRules.ORoom];

            switch (k)
            {
                case BakalMainRules4.FbManager:
                    {
                        if (BkM(BakalMainRules.MActive) != 10)
                        {
                            BakalObjKill(b);
                            return true;
                        }

                        float lt = age % 3200f, pt = (age - 1000f / 60f) % 3200f;

                        if (age < 1000f / 60f)
                        {
                            pt = -1;
                        }

                        bool wrap = lt < pt;
                        var ev = BakalMainRules4.MgrEvents;

                        for (int i = 0; i < ev.Length; i += 2)
                        {
                            int at = ev[i];

                            if (!(wrap ? (at > pt || at <= lt) : (at > pt && at <= lt)))
                            {
                                continue;
                            }

                            int sec = ev[i + 1];
                            BakalObjSpawn(
                                BakalMainRules4.FbMeteor,
                                room,
                                BkLr(BakalMainRules4.SectorX0[sec], BakalMainRules4.SectorX1[sec]) - BakalMainRules4.FbOriginX,
                                BkLr(BakalMainRules4.SectorY0[sec], BakalMainRules4.SectorY1[sec]) - BakalMainRules4.FbOriginY,
                                0,
                                1);
                        }

                        foreach (int at in new[] { 400, 2000 })
                        {
                            if (!(wrap ? (at > pt || at <= lt) : (at > pt && at <= lt)))
                            {
                                continue;
                            }

                            int n = Math.Max(1, BmAliveCount() / 2), got = 0, mask = 0;

                            for (int tries = 0; tries < 12 && got < n; tries++)
                            {
                                var p = BkRandomInRoom(room);

                                if (p == null)
                                {
                                    break;
                                }

                                if ((mask & (1 << p.Id)) != 0)
                                {
                                    continue;
                                }

                                mask |= 1 << p.Id;
                                got++;
                                var q = BakalPx(p.Position);
                                BakalObjSpawn(BakalMainRules4.FbMeteor, room, q.x + BkLr(-20, 20), q.y + BkLr(-20, 20), 0, 1);
                            }
                        }

                        return true;
                    }
                case BakalMainRules4.FbMeteor: // warning circle 200 2000 ms -> Drop: box f3 (180-240) bonus 200, DESTROY f28 (1680)
                    if (act == 0)
                    {
                        if (age >= 2000)
                        {
                            BakalObjAct(b, 1);
                        }

                        return true;
                    }
                    if (e >= 180 && e < 240)
                    {
                        BakalObjHitBoxes(b, BakalMainRules4.FbMeteorBox, 0, 200);
                    }

                    if (e >= 1680)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules4.FbBall:
                    {
                        int type = o[b + BakalObjRules.OP0];
                        float dx = o[b + BakalObjRules.OP1], dy = o[b + BakalObjRules.OP2];

                        if (act == 0)
                        { // flight 2000 ms, ATTACKRECT OFF
                            float u = Math.Min(
                                1f,
                                age / 2000f),
                                sx = o[b + BakalObjRules.OCX] / (float)BakalObjRules.Fx,
                                sy = o[b + BakalObjRules.OCY] / (float)BakalObjRules.Fx;

                            if (type <= 2)
                            {
                                BkObjSetPx(b, new Vector2(sx + (dx - sx) * u, sy + (dy - sy) * u));
                                o[b + BakalObjRules.OZ] = (int)Math.Round((380 + (60 - 380) * u) * BakalObjRules.Fx);
                            }
                            else
                            {
                                float a = 2 * u - u * u;
                                BkObjSetPx(b, new Vector2(sx + (dx - sx) * a, sy + (dy - sy) * a));
                                o[b + BakalObjRules.OZ] = (int)Math.Round((380 * (1 - u) + (int)Math.Truncate(Math.Sin(Math.PI * u) * o[b + BakalObjRules.OP3])) * BakalObjRules.Fx);
                            }

                            if (age >= 2000)
                            {
                                BakalObjAct(b, 1);
                                o[b + BakalObjRules.OCX] = (int)Math.Round(dx * BakalObjRules.Fx);
                                o[b + BakalObjRules.OCY] = (int)Math.Round(dy * BakalObjRules.Fx);

                                if (type <= 2)
                                {
                                    o[b + BakalObjRules.OZ] = 60 * BakalObjRules.Fx;
                                }
                                else
                                {
                                    o[b + BakalObjRules.OZ] = 0;
                                }

                                o[b + BakalObjRules.ONext2] = 0;
                                Emit("BakalFarBallLand", BakalObjWorld(s), type, -1);
                            }

                            return true;
                        }

                        if (type <= 2)
                        { // VerticalDown 1000 ms: y + 570, x shift -150 / 0 / +150, z -> 0; box every frame, RESET every 300
                            float u = Math.Min(1f, e / 1000f), shift = type == 0 ? -150 : type == 2 ? 150 : 0;
                            BkObjSetPx(b, new Vector2(dx + shift * u, dy + 570 * u));
                            o[b + BakalObjRules.OZ] = (int)Math.Round(60 * (1 - u) * BakalObjRules.Fx);

                            if (e > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += 300;
                                o[b + BakalObjRules.OHits] = 0;
                            }

                            BakalObjHitBoxes(b, BakalMainRules4.BallDown, 0, 300);

                            if (e >= 1000)
                            {
                                BakalObjKill(b);
                            }

                            return true;
                        }

                        // HorizonSpread 1000 ms: x -> 2800 (map); every 120 ms (from 0) a lrspread pair: right at the ball, left mirrored about the destination
                        {
                            float u = Math.Min(1f, e / 1000f), tx = 2800 - BakalMainRules4.FbOriginX;
                            var me = new Vector2(dx + (tx - dx) * u, dy);
                            BkObjSetPx(b, me);

                            if (e >= o[b + BakalObjRules.ONext2])
                            {
                                o[b + BakalObjRules.ONext2] += 120;
                                BakalObjSpawn(BakalMainRules4.FbSpread, room, me.x, me.y, 0, 1, 1);
                                BakalObjSpawn(BakalMainRules4.FbSpread, room, 2 * dx - me.x, me.y, 0, 1, 0);
                            }

                            if (e >= 1000)
                            {
                                BakalObjKill(b);
                            }
                        }
                        return true;
                    }
                case BakalMainRules4.FbSpread: // f0-f9 (0-600 ms) box, no RESET; DESTROY f19 (1140)
                    if (age < 600)
                    {
                        BakalObjHitBoxes(b, o[b + BakalObjRules.OP0] == 1 ? BakalMainRules4.SpreadR : BakalMainRules4.SpreadL, 0, 300);
                    }

                    if (age >= 1140)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules4.FbLandCrash:
                    { // warning circle 650 for delay 2400 -> ShockWave (room (2,3): destroyed at once)
                        if (act == 0)
                        {
                            if (age >= o[b + BakalObjRules.OP0])
                            {
                                if (room == BakalExtraRoom)
                                {
                                    BakalObjKill(b);
                                    return true;
                                }

                                BakalObjAct(b, 1);
                                o[b + BakalObjRules.OCount] = 600;
                                o[b + BakalObjRules.ONext2] = -1;
                            }

                            return true;
                        }

                        var me = BkObjPx(b);

                        if (e < 200)
                        {
                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];
                                int bit = 1 << (p.Id & 31);

                                if ((o[b + BakalObjRules.OHits] & bit) != 0
                                    || p.Hp <= 0
                                    || p.Departed
                                    || p.RoomId != room
                                    || p.Invulnerable > 0
                                    || BmPlayerZ(p) >= 150)
                                {
                                    continue;
                                }

                                var q = BakalPx(p.Position);
                                double ddx = q.x - me.x, ddy = (q.y - me.y) / .29;

                                if (ddx * ddx + ddy * ddy >= 325.0 * 325.0)
                                {
                                    continue;
                                }

                                o[b + BakalObjRules.OHits] |= bit;
                                BmHitPlayer(p, 300, "BakalLandCrash", 9053);
                            }
                        }

                        int ring = (int)(e / 200f);

                        if (ring <= 3 && ring > o[b + BakalObjRules.ONext2])
                        {
                            o[b + BakalObjRules.ONext2] = ring;
                            int dist = 600 + 150 * ring, n = BkRr(8, 12);

                            for (int i = 0; i < n; i++)
                            {
                                double a = (int)(i * 360.0 / n) * Math.PI / 180.0;
                                float x = me.x + (int)Math.Truncate(Math.Cos(a) * dist) + BkRr(
                                    -10,
                                    10),
                                    y = me.y + (int)Math.Truncate(Math.Sin(a) * dist * .29) + BkRr(-5, 5);
                                BakalObjSpawn(BakalObjRules.Pillar2, room, x, y, 0, 1, 1400, 2500);
                            }
                        }

                        if (e >= 3000)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules4.FvWave:
                    { // act 0 wait, 1 WaveStart (180 ms: +100 px), 2 WaveLeft / WaveRight (-+3000 px at speed), box RESET 500
                        if (act == 0)
                        {
                            return true;
                        }

                        int dir = o[b + BakalObjRules.ODir];

                        if (act == 1)
                        {
                            var me = BkObjPx(b);
                            me.x += dir * 100f / (180f * 60f / 1000f);
                            BkObjSetPx(b, me);

                            if (e >= 180)
                            {
                                BakalObjAct(b, 2);
                                o[b + BakalObjRules.OCX] = 0;
                                o[b + BakalObjRules.ONext2] = BkRr(2100, 2300);
                                o[b + BakalObjRules.OCount] = 0;
                            }

                            return true;
                        }

                        {
                            var me = BkObjPx(b);
                            float step = o[b + BakalObjRules.OP1] / 60f;
                            me.x += dir * step;
                            BkObjSetPx(b, me);
                            o[b + BakalObjRules.OCX] += (int)Math.Round(step * BakalObjRules.Fx);

                            if (e > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += 500;
                                o[b + BakalObjRules.OHits] = 0;
                            }

                            BakalObjHitBoxes(b, BakalMainRules4.Wave, 0, 200);

                            if (o[b + BakalObjRules.OP2] == 1 && o[b + BakalObjRules.OCount] < 10 && e >= o[b + BakalObjRules.ONext2])
                            {
                                o[b + BakalObjRules.OCount]++;
                                o[b + BakalObjRules.ONext2] += BkRr(2100, 2300);
                                BakalObjSpawn(
                                    BakalMainRules4.FvBundle,
                                    room,
                                    me.x - 150 * dir,
                                    me.y - 50,
                                    0,
                                    BkLr(0, 2) == 0 ? -1 : 1,
                                    1 + BkLr(0, 2));
                            }

                            if (o[b + BakalObjRules.OCX] >= 3000 * BakalObjRules.Fx || age >= 90000)
                            {
                                BakalObjKill(b);
                            }
                        }
                        return true;
                    }
                case BakalMainRules4.FvField:
                case BakalMainRules4.FvBundle:
                    { // act 3 wave-wait, 0 Start (600 / 720), 1 Loop (RESET 1000, 80000), 2 End (720)
                        bool field = k == BakalMainRules4.FvField;

                        if (act == 3)
                        {
                            var me = BkObjPx(b);

                            if ((int)(e / 200f) != (int)((e - 1000f / 60f) / 200f))
                            {
                                for (int i = 0; i < BakalObjRules.Cap; i++)
                                {
                                    int w = i * BakalObjRules.Stride;

                                    if (BakalObj[w] == BakalMainRules4.FvWave
                                        && BakalObj[w + BakalObjRules.ORoom] == room
                                        && Math.Abs(BkObjPx(w).x - me.x) <= 30)
                                    {
                                        BakalObjAct(b, 0);
                                        break;
                                    }
                                }
                            }

                            return true;
                        }

                        if (act == 0)
                        {
                            if (e >= (field ? 600 : 720))
                            {
                                BakalObjAct(b, 1);
                            }

                            return true;
                        }

                        if (act == 1)
                        {
                            if (e > o[b + BakalObjRules.ONext] + 700)
                            {
                                o[b + BakalObjRules.ONext] += 1000;
                                o[b + BakalObjRules.OHits] = 0;
                            }

                            BakalObjHitBoxes(
                                b,
                                field
                                    ? BakalMainRules4.Field
                                    : o[b + BakalObjRules.OP0] == 2 ? BakalMainRules4.Bundle2 : BakalMainRules4.Bundle1,
                                0,
                                200);

                            if (e >= 80000)
                            {
                                BakalObjAct(b, 2);
                            }

                            return true;
                        }

                        if (e >= 720)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules4.FvFactory:
                    { // normal rooms: 3 random + 1 chase; monster rooms (OP0 1): 2 random (rr re-rolled per firing, reading)
                        int want = o[b + BakalObjRules.OP0] == 1 ? 2 : 3;

                        if (o[b + BakalObjRules.OCount] < want
                            && age >= o[b + BakalObjRules.ONext2] + (o[b + BakalObjRules.OSpare] == 0
                                ? (o[b + BakalObjRules.OSpare] = BkRr(300, 500))
                                : o[b + BakalObjRules.OSpare]))
                        {
                            o[b + BakalObjRules.ONext2] += o[b + BakalObjRules.OSpare];
                            o[b + BakalObjRules.OSpare] = BkRr(300, 500);
                            o[b + BakalObjRules.OCount]++;
                            BakalObjSpawn(BakalMainRules4.FvMeteor, room, 0, 0, 0, 1, 1);
                        }

                        if (o[b + BakalObjRules.OP0] == 0 && o[b + BakalObjRules.OP1] == 0)
                        {
                            if (o[b + BakalObjRules.OR0] == 0)
                            {
                                o[b + BakalObjRules.OR0] = BkRr(200, 800);
                            }

                            if (age >= o[b + BakalObjRules.OR0])
                            {
                                o[b + BakalObjRules.OP1] = 1;
                                BakalObjSpawn(BakalMainRules4.FvMeteor, room, 0, 0, 0, 1, 0);
                            }
                        }

                        return true;
                    }
                case BakalMainRules4.FvMeteor:
                    { // act 0 RandomCreate (pos rr(300,1200) / rr(280,500), warning 1000), 1 Drop (boxes 280-400, back at 1480), 2 ChaseCreate (20000 / 21000)
                        bool random = o[b + BakalObjRules.OP0] == 1;

                        if (act == 0 && !random)
                        {
                            BakalObjAct(b, 2);
                            return true;
                        }

                        if (act == 0)
                        {
                            if (o[b + BakalObjRules.OSpare] == 0)
                            {
                                o[b + BakalObjRules.OSpare] = 1;
                                BkObjSetPx(b, new Vector2(BkRr(300, 1200) - BakalMainRules4.Fx0, BkRr(280, 500) - BakalMainRules4.Fy0));
                            }

                            if (e >= 1000)
                            {
                                BakalObjAct(b, 1);
                            }

                            return true;
                        }

                        if (act == 2)
                        {
                            if (o[b + BakalObjRules.OSpare] == 0 && e >= 20000)
                            {
                                o[b + BakalObjRules.OSpare] = 1;
                                var p = BkRandomInRoom(room);
                                var q = p != null ? BakalPx(p.Position) : Vector2.zero;
                                BkObjSetPx(b, new Vector2(q.x + BkRr(-50, 50), q.y + BkRr(-20, 20)));
                            }

                            if (e >= 21000)
                            {
                                BakalObjAct(b, 1);
                            }

                            return true;
                        }

                        if (e >= 280 && e < 400)
                        {
                            BakalObjHitBoxes(b, BakalMainRules3.MiniMeteor, 0, 100);
                        }

                        if (e >= 1480)
                        {
                            o[b + BakalObjRules.OSpare] = 0;
                            BakalObjAct(b, random ? 0 : 2);
                        }

                        return true;
                    }
                case BakalMainRules4.FvArea:
                    { // TARGET CASTING o:delay -> Attack: every damage-enabled player of its room with z < 10 (APPEND HIT, 400); DESTROY 225 ms later
                        int delay = o[b + BakalObjRules.OP0];

                        if (act == 0)
                        {
                            if (age >= delay)
                            {
                                BakalObjAct(b, 1);

                                for (int i = 0; i < Players.Count; i++)
                                {
                                    var p = Players[i];

                                    if (p.Hp <= 0 || p.Departed || p.RoomId != room || p.Invulnerable > 0 || BmPlayerZ(p) >= 10)
                                    {
                                        continue;
                                    }

                                    BmHitPlayer(p, 400, "BakalFeverArea", 9059);
                                }

                                Emit("BakalFeverAreaHit", BakalObjWorld(s), 0, -1);
                            }

                            return true;
                        }

                        if (e >= 225)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules4.FvSoul:
                    { // DamageSoul: a player within 50 px within 10000 ms -> FINAL DAMAGE +65 60000 ms on every player
                        if (age >= 10000)
                        {
                            BakalObjKill(b);
                            return true;
                        }

                        var me = BkObjPx(b);

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp <= 0 || p.Departed || p.RoomId != room || BkDist(BakalPx(p.Position), me) > 50)
                            {
                                continue;
                            }

                            for (int j = 0; j < Players.Count && j < 4; j++)
                            {
                                var q = Players[j];

                                if (q.Departed)
                                {
                                    continue;
                                }

                                BmFinalDamageRate(q, 60000, 165);
                            }

                            Emit("BakalDamageSoul", p.Position, 65, p.Id);
                            BakalObjKill(b);
                            break;
                        }

                        return true;
                    }
                case BakalMainRules4.FvMaker:
                    { // MakerBase: a player in the room -> MakeMeteor (4: 3 normal + 1 special) / MakeNormalOnlyMeteor (6), then WaitForGateOpen
                        bool normalOnly = o[b + BakalObjRules.OP0] == 1;

                        if (act == 0)
                        {
                            if (BmAliveIn(room) > 0)
                            {
                                BakalObjAct(b, 1);
                                o[b + BakalObjRules.OP1] = BkRr(0, 3);
                                o[b + BakalObjRules.OCount] = 0;
                            }

                            return true;
                        }

                        if (act == 1)
                        {
                            int n = normalOnly ? 6 : 4;
                            int c = o[b + BakalObjRules.OCount];

                            if (c < n && e >= 180 * c)
                            {
                                o[b + BakalObjRules.OCount] = c + 1;
                                bool special = !normalOnly && c == o[b + BakalObjRules.OP1];
                                int m = BakalObjSpawn(
                                    BakalMainRules3.Soldier,
                                    room,
                                    BkRr(850, 1050) - BakalMainRules4.Fx0,
                                    BkRr(330, 450) - BakalMainRules4.Fy0,
                                    0,
                                    BkLr(0, 2) == 0 ? -1 : 1,
                                    BmSoldierHp,
                                    0,
                                    special ? 2 : 1);

                                if (m >= 0)
                                {
                                    BakalObjAct(m * BakalObjRules.Stride, 8);
                                    Emit("BakalSoldier", BakalObjWorld(m), room, -1);
                                }
                            }

                            if (normalOnly && e >= 1500)
                            {
                                BakalObjAct(b, 2);
                            }
                            else if (!normalOnly && c >= n)
                            {
                                BakalObjKill(b);
                            }

                            return true;
                        }

                        // WaitForGateOpen: no normal soldier left in the room -> (2,5) UP / (2,4) LEFT / (0,5) DOWN / (0,6) RIGHT
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int w = i * BakalObjRules.Stride;

                            if (BakalObj[w] == BakalMainRules3.Soldier
                                && BakalObj[w + BakalObjRules.ORoom] == room
                                && BakalObj[w + BakalObjRules.OP2] == 1
                                && BakalObj[w + BakalObjRules.OAct] != 9)
                            {
                                return true;
                            }
                        }

                        if (room == 5)
                        {
                            BmGate(5, 0, -1, true);
                        }
                        else if (room == 2)
                        {
                            BmGate(2, -1, 0, true);
                        }
                        else if (room == 3)
                        {
                            BmGate(3, 0, 1, true);
                        }
                        else if (room == 6)
                        {
                            BmGate(6, 1, 0, true);
                        }

                        Emit("BakalFeverGateOpen", Vector2.zero, room, -1);
                        BakalObjKill(b);
                        return true;
                    }
            }

            return false;
        }

        // FINAL DAMAGE APPENDAGE with its own value (one appendage type: the latest value replaces the previous, reading); rate = factor x 100
        void BmFinalDamageRate(PlayerState p, int ms, int rate)
        {
            if (p == null)
            {
                return;
            }

            int k = BmSlotOf(p);
            BmSet(BakalMainRules2.PDmgUntil + k, TickIndex + BakalMsTicks(ms));
            BmSet(BakalMainRules2.PDmgRate + k, rate);
            Emit("BakalDamageBuff", p.Position, ms, p.Id);
        }
    }
}
