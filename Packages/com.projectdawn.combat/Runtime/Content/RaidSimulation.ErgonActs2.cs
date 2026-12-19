#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 stage 2 -- the timelines of the Proc normal-pool picks 0 / 2 / 6 / 7 / 8 / 9 / 14 and Neutralize
    //  (Research/ergon-extreme-20261211/stage2/STAGE2.md §2; sec-A-normal.md, sec-B §2-§4, sec-D D1-D3). Same clock / trigger rules as
    //  stage 1 (RaidSimulation.ErgonActs.cs header). SET ATTACK ACTION 21 / 22 = Rest / Rest_Short (P1-SPEC 2-2: the etc Rest / Rest_Short
    //  are never set on ME); SET CUSTOM ACTION n = ErgonCustom(n).
    //  PROJECT RULES / 미확인 (STAGE2.md):
    //   - boss Z (PARABOLA jumps, USE ZPOS OFFSET rises / landings, FLOATING WAVE) is not modelled: a PARABOLA to the map centre is a
    //     linear move over its frames, a pure Z interpolation is skipped;
    //   - N0 f25 TELEPORT TARGET: the target = the nearest living player (the AI's target; which target the engine uses is 미확인);
    //   - N2 / N2_1 groundmiddlerock POS y has no MAP / PARENT keyword: read as boss-relative (미확인);
    //   - OnePiece_1_2 random(3) = 0..2 (the engine's random(n) range is 미확인);
    //   - quakeshape POS PARENT offsets (MainPattern_2_2 / 2_3) are not mirrored by the boss direction; MainPattern_2_3's offsets use the
    //     literal "pattern_count + cos(rad(30))" numbers of the data (intent 미확인).
    public partial class RaidSimulation
    {
        // legacyRandom(-70, -310): a descending range, read as -310 .. -71 (PROJECT RULE: ErLr returns a for b <= a)
        int ErgonLrDown(int a, int b) => ErLr(b, a);

        static int ErgonCustom(int n) => n == 3 ? ErgonRules.ActRest : n == 27 ? ErgonRules.ActRestShort : 200 + n;

        bool ErgonIsHiddenStage2(ErgonRules.Act d, double e)
        {
            switch (d.Id)
            {
                case ErgonRules.ActOP1:
                case ErgonRules.ActOP2:
                    return e >= d.Start[6]; // f6 NAME HIDE ON
                case ErgonRules.ActOP1_2:
                case ErgonRules.ActOP2_2:
                    return true;
                case ErgonRules.ActOP1_3:
                case ErgonRules.ActOP2_3:
                    return e < d.Start[2]; // f2 NAME HIDE OFF
                default:
                    return false;
            }
        }

        int ErgonRandomSeat()
        {
            int alive = ErgonAliveCount();

            if (alive <= 0)
            {
                return -1;
            }

            int pick = (int)(NextRandom() % (uint)alive), seat = -1;

            foreach (var p in Players)
            {
                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId && pick-- == 0)
                {
                    seat = p.Id;
                }
            }

            return seat;
        }

        void ErgonKillQuakes(bool keepMoveStraight)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.Quake && !(keepMoveStraight && (int)ErgonObjP(i, 0) == 0))
                {
                    ErgonKill(i);
                }
            }
        }

        // ON SET ACTION + frame 0 of the stage-2 actions
        void ErgonActEnter2(int id)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            switch (id)
            {
                case ErgonRules.ActNeutralize:
                    ClearErgonObjects(); // T2 / T3: the hidden monster and the 53 passive kinds
                    ErgonRestPatternHook(); // T4 f0: pattern_state == 3 -> PROC T8
                    break;
                case ErgonRules.ActN2_1:
                {
                    float ty = s.y > ErgonRules.MapYCenter ? ErgonRules.MapYCenter - ErRr(70, 110) : ErgonRules.MapYCenter + ErRr(70, 110); // GO_UP / GO_DOWN
                    ErgonMoveTo(ErgonRules.Get(id), 0, 1, new Vector2(s.x, ty), 1);
                    break;
                }
                case ErgonRules.ActN0:
                    ErgonSpawnBigRock(ErRel(150, 0).x, s.y, ErDir, 1000, true, 1f); // f0 bigrock POS 150 0 100 ARG (1000, 1)
                    break;
                case ErgonRules.ActN6:
                    v[ErgonRules.VFacing] = 1; // ON SET: SET DIRECTION RIGHT
                    break;
                case ErgonRules.ActN6_2:
                    ErgonShuffle(ErgonRules.VA, 0, 2); // GET_ZONE_0..2
                    v[ErgonRules.VD] = 0;
                    ErgonSpawnQuake(s.x, s.y, 3, 300, 1, 500, 150, 8);
                    ErgonSpawnQuake(s.x, s.y, 8, 600, -1, 500, 150, 7);
                    break;
                case ErgonRules.ActN6_3:
                    ErgonKillQuakes(true); // f0 destroy the quakeshapes
                    ErgonSpawn(ErgonObjRules.Shower, s.x, s.y, ErDir, 2400, 600, 1200, 1, 13, 1);
                    break;
                case ErgonRules.ActSS1:
                    ErgonSpawn(ErgonObjRules.Shower, ErgonRules.MapXCenter, ErgonRules.MapYCenter, ErDir, 2800, 800, 2000, 1, 8, 0);
                    break;
                case ErgonRules.ActSS1_2:
                    v[ErgonRules.VA] = ErRr(0, 360); // INIT_ANGLE (only B3 / B4 use it; never called)
                    ErgonSpawnQuake(ErgonRules.MapXCenter, ErgonRules.MapYCenter, 3, 400);
                    ErgonSs12Clones(); // T3 CHECK TIME EX 3000 IMMEDIATE: the first firing (frame 0)
                    break;
                case ErgonRules.ActSS1_3:
                    ErgonSpawnBigRock(s.x, s.y, ErDir, 1000, false, 1.5f); // f0 bigrock POS 0 0 200, SCALE 1.5, no ARG (create var defaults)
                    break;
                case ErgonRules.ActSS1_4:
                    ErgonKillQuakes(true);
                    break;
                case ErgonRules.ActOP1_2:
                case ErgonRules.ActOP2_2:
                    ErgonOnePieceStart(id == ErgonRules.ActOP2_2);
                    break;
                case ErgonRules.ActOP1_3:
                case ErgonRules.ActOP2_3:
                    Boss.Position = ErgonAt(v[ErgonRules.VOpX], v[ErgonRules.VOpY]); // f0 TELEPORT MAP (target_x_pos, target_y_pos), Z 50
                    break;
                case ErgonRules.ActMP2:
                    ErgonShuffle(ErgonRules.VMp2, 18, 22); // GET_ORDER: three distinct of 18..22 ...
                    v[ErgonRules.VMp2 + 3] = 3; // ... then 3, 3
                    v[ErgonRules.VMp2 + 4] = 3;
                    break;
                default:
                    ErgonActEnter3(id); // stage 3: pillars / mains / Escape (RaidSimulation.ErgonPillars.cs / ErgonMains.cs)
                    break;
            }

            if (id >= ErgonRules.ActMP2_1 && id <= ErgonRules.ActMP2_1 + 4)
            {
                for (int k = 0; k < 4; k++)
                {
                    v[ErgonRules.VMp2 + k] = v[ErgonRules.VMp2 + k + 1]; // UPDATE_NEXT_PATTERN
                }

                v[ErgonRules.VMp2 + 4] = 3;
                ErgonMp2Enter(id - ErgonRules.ActMP2_1 + 1);
            }
        }

        // OnePiece_1_2 / 2_2 frame 0 (T0 creates first, T1 then turns the boss)
        void ErgonOnePieceStart(bool two)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            int a = two ? 5 : ErLr(0, 3); // GET_RANDOM random(3) / 5
            int seat = ErgonRandomSeat();
            v[ErgonRules.VOpX] = ErRr(500, 1500); // GET_POS
            v[ErgonRules.VOpY] = ErRr(300, 500);
            int[] ks = two ? new[] { 1, 2, 4, 5 } : new[] { 1, 3, 5 };
            int[] near = two ? new[] { 800, 400, 300, 300 } : new[] { 800, 400, 300 };
            int[] farK = two ? new[] { 1, 2, 4, 5 } : new[] { 3, 5, 1 };
            int[] far = two ? new[] { 2000, 1600, 1200, 1200 } : new[] { 2000, 1600, 1200 };

            for (int k = 0; k < ks.Length; k++)
            {
                ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, ErDir, two ? 2 : 1, (a + ks[k]) % 6 * 60, 0);
            }

            for (int k = 0; k < ks.Length; k++)
            {
                ErgonOnePieceRock(s, a, ks[k], 250, near[k], seat);
            }

            for (int k = 0; k < farK.Length; k++)
            {
                ErgonOnePieceRock(s, a, farK[k], 650, far[k], seat);
            }

            int deg = a * 60;
            v[ErgonRules.VFacing] = deg >= 90 && deg <= 270 ? 1 : -1; // T1: SET DIRECTION RIGHT / LEFT
        }

        // groundtargetmiddlerock POS (R cos(t) x getDir(), -R 0.29 sin(t)), FIX RIGHT, ARG (legacyRandom(10, 20), legacyRandom(-70, -310), wait, seat)
        void ErgonOnePieceRock(Vector2 s, int a, int k, float r, float wait, int seat)
        {
            if (seat < 0)
            {
                return; // no living player to target
            }

            double t = (a + k) % 6 * 60 * Math.PI / 180.0;
            ErgonSpawnMiddleRock(s.x + r * (float)Math.Cos(t) * ErDir, s.y - r * ErgonRules.Rate * (float)Math.Sin(t), 1, ErLr(10, 20), ErgonLrDown(-70, -310), wait, seat);
        }

        void ErgonMp2Enter(int sub)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            if (sub == 1)
            {
                ErgonMp21Pair(0); // INIT_POS target_x_pos 0, target_y_pos map_y_center; ON SET B0
                v[ErgonRules.VA] = 1; // T1 IMMEDIATE at frame 0: NEXT_POS (+350) then B0
                ErgonMp21Pair(350);

                for (int k = 0; k < 2; k++)
                {
                    int seat = ErgonRandomSeatExcept(k == 0 ? -1 : v[ErgonRules.VC]); // GET TARGET RANDOM 2
                    v[ErgonRules.VC] = seat;

                    var t = seat < 0 ? null : Players.Find(p => p.Id == seat);

                    if (t != null)
                    {
                        var q = ErgonPx(t.Position);
                        ErgonSpawnQuake(q.x, q.y, 6, 400, 1, 45, 50, 12, 3000, 200, seat);
                    }
                }
            }
        }

        int ErgonRandomSeatExcept(int not)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                int s = ErgonRandomSeat();

                if (s != not || ErgonAliveCount() < 2)
                {
                    return s == not ? -1 : s;
                }
            }

            return -1;
        }

        void ErgonMp21Pair(float x)
        {
            ErgonSpawnQuake(x, ErgonRules.MapYCenter, 0, 100, 1, 30, 50, 15, 3000, 800);
            ErgonSpawnQuake(x, ErgonRules.MapYCenter, 0, 100, 1, -30, 50, 15, 3000, 800);
        }

        // periodic with a varying period (CHECK TIME EX rr(a, b) IMMEDIATE): VA / VB hold the next firing ms
        bool ErRandomPeriodic(ErgonRules.Act d, double e, int slot, int from, int frameHi, int lo, int hi)
        {
            var v = ErgonAiVar;

            if (e < d.Start[from] || d.FrameAt(e) > frameHi)
            {
                return false;
            }

            if (v[slot] == 0)
            {
                v[slot] = d.Start[from];
            }

            if (e < v[slot])
            {
                return false;
            }

            v[slot] += ErRr(lo, hi);
            return true;
        }

        // N2 / N2_1 rocks (T1 / T2 airsmallrock, T4 groundmiddlerock)
        void ErgonN2Rocks(ErgonRules.Act d, double e, double pe)
        {
            var s = ErgonBossPx;

            while (ErRandomPeriodic(d, e, ErgonRules.VA, 2, 13, 40, 50))
            {
                var at = ErRel(ErLr(-250, 200), ErLr(-100, 100));
                ErgonSpawnAirRock(at.x, at.y, ErLr(15, 45));
            }

            while (ErRandomPeriodic(d, e, ErgonRules.VB, 2, 13, 30, 50))
            {
                for (int k = 0; k < 2; k++)
                {
                    ErgonSpawnAirRock(ErLr(80, 1600), s.y + ErLr(-100, 100), ErLr(15, 25));
                }
            }

            if (ErPeriodic(d, e, pe, d.Start[8], 20, true, 15)) // every 20 ms: at most one firing per 16.7 ms tick
            {
                float y = s.y + (ErHalf() ? -1 : 1) * ErLr(100, 300); // randomSelect(-1, 1) x legacyRandom(100, 300)
                ErgonSpawnMiddleRock(ErLr(100, 1500), y, ErDir, ErLr(300, 500), ErgonLrDown(-70, -310), -1, -1);
            }
        }

        // true = the action chained / ended
        bool ErgonActStep2(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            switch (id)
            {
                case ErgonRules.ActN0:
                    if (ErFrame(d, 6, e, pe))
                    {
                        var c = ErRel(150, 0);
                        ErgonSpawn(ErgonObjRules.Ring, c.x, c.y, 1, 600, 350, 1600, 1);
                        ErgonSpawn(ErgonObjRules.Ring, c.x, c.y, 1, 850, 600, 2100, 1);
                        ErgonSpawn(ErgonObjRules.Ring, c.x, c.y, 1, 1100, 850, 2600, 1);
                        ErgonSpawn(ErgonObjRules.Ring, c.x, c.y, 1, 1350, 1100, 3100, 1);
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        ErgonMoveTo(d, 19, 23, ErRel(150, 0), 1);
                    }

                    if (ErFrame(d, 25, e, pe))
                    {
                        var t = ErgonTarget();

                        if (t != null)
                        {
                            Boss.Position = ErgonAt(ErgonPx(t.Position).x, ErgonPx(t.Position).y); // TELEPORT TARGET 0 0 0
                        }
                    }

                    if (ErFrame(d, 26, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // SET DIRECTION REVERSE
                        var b = ErgonBossPx;
                        ErgonWarnRing(b.x, b.y, 1600, 300, 1200, 0);
                        ErgonMoveTo(d, 26, 31, ErRel(100, 0), 1);
                    }

                    if (ErFrame(d, 28, e, pe))
                    {
                        ErgonSpawn(ErgonObjRules.Ring, s.x, s.y, 1, 500, 300, 600, 0);
                        ErgonSpawn(ErgonObjRules.Ring, s.x, s.y, 1, 800, 500, 700, 0);
                        ErgonSpawn(ErgonObjRules.Ring, s.x, s.y, 1, 1100, 800, 800, 0);
                        ErgonSpawn(ErgonObjRules.Ring, s.x, s.y, 1, 1500, 1100, 900, 0);
                    }

                    if (ErFrame(d, 32, e, pe))
                    {
                        ErgonMoveTo(d, 32, 34, ErRel(100, 0), 1);
                    }

                    return ErgonChainAt(d, e, pe, 41, ErgonRules.ActRest);
                case ErgonRules.ActN2:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonMoveTo(d, 1, 10, ErRel(500, 0), 3);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonMoveTo(d, 11, 13, ErRel(200, 0), 1);
                    }

                    ErgonN2Rocks(d, e, pe);

                    if (ErFrame(d, 14, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // SET DIRECTION MY OPPOSITE DIRECTION
                    }

                    return ErgonChainAt(d, e, pe, 25, ErgonRules.ActN2_1);
                case ErgonRules.ActN2_1:
                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonMoveTo(d, 2, 10, ErRel(700, 0), 4);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonMoveTo(d, 11, 13, ErRel(200, 0), 1);
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        ErgonMoveTo(d, 14, 17, ErRel(-400, 0), 1);
                    }

                    ErgonN2Rocks(d, e, pe);
                    return ErgonChainAt(d, e, pe, 24, ErgonRules.ActRestShort);
                case ErgonRules.ActN6:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonMoveTo(d, 1, 7, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 0);
                    }

                    return ErgonChainAt(d, e, pe, 18, ErgonRules.ActN6_2);
                case ErgonRules.ActN6_2:
                    if (e >= 2000 && (int)(e / 2000) != (int)(pe / 2000)) // CHECK TIME 2000
                    {
                        int n = v[ErgonRules.VD]++;

                        if (n >= 3)
                        {
                            ErgonChain(ErgonRules.ActN6_3);
                            return true;
                        }

                        int z = v[ErgonRules.VA + n];
                        float outer = z == 0 ? 600 : z == 1 ? 1200 : 3000, inner = z == 0 ? 0 : z == 1 ? 600 : 1200;
                        ErgonSpawn(ErgonObjRules.Ring, s.x, s.y, 1, outer, inner, 1300, 1); // FIX RIGHT
                    }

                    return false;
                case ErgonRules.ActN6_3:
                    return ErgonChainAt(d, e, pe, 11, ErgonRules.ActRestShort);
                case ErgonRules.ActSS1:
                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonMoveTo(d, 12, 19, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 0);
                    }

                    return ErgonChainAt(d, e, pe, 23, ErgonCustom(4));
                case ErgonRules.ActSS1_2:
                    if (ErPeriodic(d, e, pe, 0, 3000, true, d.Frames))
                    {
                        ErgonSs12Clones(); // 3000 / 6000
                    }

                    if (ErFrame(d, 50, e, pe) && ErgonBigRockExists())
                    {
                        ErgonBigRocksToLoop();
                    }

                    return ErgonChainAt(d, e, pe, 53, ErgonCustom(5));
                case ErgonRules.ActSS1_3:
                    if (ErFrame(d, 15, e, pe))
                    {
                        ErgonSpawn(ErgonObjRules.Shower, s.x, s.y, ErDir, 2800, 800, 2000, 1, 10, 1);
                    }

                    if (ErFrame(d, 30, e, pe))
                    {
                        ErgonBigRocksToLoop();
                    }

                    return ErgonChainAt(d, e, pe, 30, ErgonCustom(6));
                case ErgonRules.ActSS1_4:
                    return ErgonChainAt(d, e, pe, 8, ErgonRules.ActRestShort);
                case ErgonRules.ActOP1:
                    return ErgonChainAt(d, e, pe, 13, ErgonCustom(9));
                case ErgonRules.ActOP2:
                    return ErgonChainAt(d, e, pe, 14, ErgonCustom(11));
                case ErgonRules.ActOP1_2:
                    return ErgonChainAt(d, e, pe, 11, ErgonCustom(10));
                case ErgonRules.ActOP2_2:
                    return ErgonChainAt(d, e, pe, 9, ErgonCustom(23));
                case ErgonRules.ActOP1_3:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonWarnRing(s.x, s.y, 2400, 400, 3120, 200);
                    }

                    ErgonOnePieceBands(d, e);
                    return ErgonChainAt(d, e, pe, 26, ErgonRules.ActRest);
                case ErgonRules.ActOP2_3:
                    if (ErFrame(d, 1, e, pe))
                    {
                        double c135 = Math.Cos(135 * Math.PI / 180), s135 = Math.Sin(135 * Math.PI / 180), c45 = Math.Cos(45 * Math.PI / 180), s45 = Math.Sin(45 * Math.PI / 180);
                        var p1 = ErRel((float)(-1500 * c135), (float)(1500 * ErgonRules.Rate * s135));
                        var p2 = ErRel((float)(-1500 * c45), (float)(1500 * ErgonRules.Rate * s45));
                        ErgonSpawn(ErgonObjRules.Line, p1.x, p1.y, ErDir, 5000, 200, 135, 3120, 30, 100);
                        ErgonSpawn(ErgonObjRules.Line, p2.x, p2.y, ErDir, 5000, 200, 45, 3120, 30, 100);
                    }

                    return ErgonChainAt(d, e, pe, 26, ErgonRules.ActRest);
                case ErgonRules.ActMP2:
                    return ErgonChainAt(d, e, pe, 12, ErgonCustom(v[ErgonRules.VMp2]));
            }

            if (id >= ErgonRules.ActMP2_1 && id <= ErgonRules.ActMP2_1 + 4)
            {
                return ErgonMp2Step(id - ErgonRules.ActMP2_1 + 1, d, e, pe);
            }

            return ErgonActStep3(id, d, e, pe); // stage 3 (RaidSimulation.ErgonMains.cs)
        }

        // StoneShower_1_2 B5: five ergonclones (5, rr(-90, 90), 400) at POS 0 0 MAP 150, USE MY / REVERSE DIRECTION alternating
        void ErgonSs12Clones()
        {
            var s = ErgonBossPx;

            for (int k = 0; k < 5; k++)
            {
                ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, k % 2 == 0 ? ErDir : -ErDir, 5, ErRr(-90, 90), 400);
            }
        }

        bool ErgonChainAt(ErgonRules.Act d, double e, double pe, int frame, int next)
        {
            if (ErFrame(d, frame, e, pe))
            {
                ErgonChain(next);
                return true;
            }

            return false;
        }

        // OnePiece_1_3 T13-T17: IS IN FRAME 14+k .. 15+k, 1200 - 200k > DISTANCE > 1000 - 200k from the boss, APPEND HIT, T18 CHECK TIME 100
        //  LAST ATTACKSUCCESSES RESET; Attack_OnePiece_1_3.atk bonus 300. VE = hit mask, VF = reset window.
        void ErgonOnePieceBands(ErgonRules.Act d, double e)
        {
            var v = ErgonAiVar;
            int window = (int)(e / 100);

            if (window != v[ErgonRules.VF])
            {
                v[ErgonRules.VF] = window;
                v[ErgonRules.VE] = 0;
            }

            var s = ErgonBossPx;

            for (int k = 0; k < 5; k++)
            {
                if (e < d.Start[14 + k] || e >= d.Start[16 + k])
                {
                    continue;
                }

                float hi = 1200 - 200 * k, lo = 1000 - 200 * k;

                foreach (var p in Players)
                {
                    int bit = 1 << (p.Id & 31);

                    if (!ErgonCanHit(p) || (v[ErgonRules.VE] & bit) != 0)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    int dist = ErgonEngineDistance(q.x - s.x, q.y - s.y);

                    if (dist < hi && dist > lo)
                    {
                        v[ErgonRules.VE] |= bit;
                        v[ErgonRules.VLastHits]++;
                        DragonHit(p, 300, "ErgonOnePieceRing", ErgonRules.ActOP1_3);
                    }
                }
            }
        }

        bool ErgonMp2Step(int sub, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            int end;

            switch (sub)
            {
                case 1: // T1: IS IN FRAME 0-7, CHECK TIME EX 250 REPEAT 6 IMMEDIATE: NEXT_POS (+350) then the pair
                    if (ErPeriodic(d, e, pe, 0, 250, true, 7) && v[ErgonRules.VA] < 6)
                    {
                        v[ErgonRules.VA]++;
                        ErgonMp21Pair(350 * v[ErgonRules.VA]);
                    }

                    end = 11;
                    break;
                case 2: // T1: IS IN FRAME 4-80, CHECK TIME EX 500 IMMEDIATE: ADD_ANGLE then two
                    if (ErPeriodic(d, e, pe, d.Start[4], 500, true, 80))
                    {
                        int a = v[ErgonRules.VA] = (v[ErgonRules.VA] + 30) % 360;
                        double r = a * Math.PI / 180.0;
                        ErgonSpawnQuake(s.x, s.y, 0, 100, 1, ErgonCircleToEllipse(a, .79f), 50, 15, 1500, 800);
                        ErgonSpawnQuake(s.x - 450 * (float)Math.Cos(r), s.y + 450 * .79f * (float)Math.Sin(r), 0, 100, 1, ErgonCircleToEllipse(290 + a, .79f), 50, 15, 1800, 800);
                    }

                    end = 105;
                    break;
                case 3:
                {
                    float c = v[ErgonRules.VA];

                    if (ErFrame(d, 10, e, pe) || ErFrame(d, 15, e, pe) || ErFrame(d, 19, e, pe))
                    {
                        v[ErgonRules.VA] = 0; // INIT_COUNT
                    }

                    if (ErPeriodic(d, e, pe, d.Start[6], 100, true, 9))
                    {
                        ErgonMp23(c + Cos(30), c - Sin(30), 30);
                        v[ErgonRules.VA] += 100;
                    }

                    if (ErPeriodic(d, e, pe, d.Start[11], 100, true, 14))
                    {
                        ErgonMp23(c + Cos(120), -(c - Sin(120)), 120);
                        v[ErgonRules.VA] += 100;
                    }

                    if (ErPeriodic(d, e, pe, d.Start[16], 100, true, 18))
                    {
                        ErgonMp23(c + Cos(210), c - Sin(210), 210);
                        v[ErgonRules.VA] -= 100;
                    }

                    if (ErPeriodic(d, e, pe, d.Start[20], 100, true, 22))
                    {
                        c = v[ErgonRules.VA] -= 100; // T9: DECREASE_COUNT first
                        ErgonMp23(c + Cos(300), -(c - Sin(300)), 300);
                    }

                    end = 33;
                    break;
                }
                case 4: // T1: IS IN FRAME 4-48, CHECK TIME EX 200 IMMEDIATE
                    if (ErPeriodic(d, e, pe, d.Start[4], 200, true, 48))
                    {
                        int c = v[ErgonRules.VA];

                        if (c < 1700)
                        {
                            ErgonSpawnQuake(ErgonRules.MapXStart - 200 + c, ErgonRules.MapYEnd, 0, 120, 1, 30, 50, 15, 1000);
                        }
                        else
                        {
                            ErgonSpawnQuake(ErgonRules.MapXEnd + 600 - (c - 1700), ErgonRules.MapYEnd, 0, 120, 1, 150, 50, 15, 1000);
                        }

                        v[ErgonRules.VA] = c + 400;
                    }

                    end = 53;
                    break;
                default: // 5: T3 IS IN FRAME 4-80, CHECK TIME EX 200 IMMEDIATE: ADD_COUNT then two
                    if (ErPeriodic(d, e, pe, d.Start[4], 200, true, 80))
                    {
                        int c = v[ErgonRules.VA] += 400;
                        ErgonSpawnQuake(ErgonRules.MapXStart - 400 + c, 600, 0, 120, 1, 30, 50, 15, 1800);
                        ErgonSpawnQuake(ErgonRules.MapXEnd + 400 - c, 600, 0, 120, 1, 150, 50, 15, 1800);
                    }

                    end = 33;
                    break;
            }

            if (!ErFrame(d, end, e, pe))
            {
                return false;
            }

            int next = v[ErgonRules.VMp2];

            if (next != 3)
            {
                ErgonChain(ErgonCustom(next)); // SET CUSTOM ACTION o:main_pattern_2_1
                return true;
            }

            if (sub == 5)
            {
                ErgonExtendPillarTimer(); // MainPattern_2_5 B5: PROC T25 ON
            }

            ErgonChain(ErgonRules.ActRest); // SET ATTACK ACTION 21
            return true;

            static float Cos(float deg) => (float)Math.Cos(deg * Math.PI / 180.0);
            static float Sin(float deg) => (float)Math.Sin(deg * Math.PI / 180.0);
        }

        // MainPattern_2_3 quakes: POS PARENT (dx, dy), ARG (0, 120, 1, angle, 50, 15, 1800)
        void ErgonMp23(float dx, float dy, float angle)
        {
            var s = ErgonBossPx;
            ErgonSpawnQuake(s.x + dx, s.y + dy, 0, 120, 1, angle, 50, 15, 1800);
        }
    }
}
