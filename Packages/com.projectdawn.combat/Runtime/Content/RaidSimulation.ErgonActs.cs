#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 stage 1 -- the action timelines (sec-A-normal.md §2 / §4 / §5 / §6 / §8 / §9, P1-SPEC §5 Incoming).
    //  Frame times are the BASE ANI DELAY sums (ErgonRules.Acts); a [FRAME] n trigger fires on the tick its frame starts (frame 0 = the
    //  action's first tick, ErgonActEnter). CHECK TIME EX n [IMMEDIATE] fires at enable (+0 with IMMEDIATE) then every n while its IS IN
    //  FRAME window holds (ENGINE-Q7). Positions: "POS x y" = boss-relative map px with x mirrored by the boss direction, "MAP" = absolute.
    //  The body is superarmor (no reaction to player hits: the sim boss has no hit reactions besides the project stagger).
    public partial class RaidSimulation
    {
        // N4 hides the boss f37 .. f52 (NAME HIDE / SUB ANI FLAG off), Incoming shows it at f3 (SET VISIBILITY 1)
        public bool ErgonHidden
        {
            get
            {
                if (ErgonPhase3) return ErgonFinalMs < ErgonFinalRevealMs;
                if (!IsErgon)
                {
                    return false;
                }

                var d = ErgonRules.Get(ErgonAiVar[ErgonRules.VAct]);
                double e = ErgonActMs;

                if (d == null)
                {
                    return false;
                }

                if (d.Id == ErgonRules.ActIncoming)
                {
                    return e < d.Start[3];
                }

                if (d.Id == ErgonP2Rules.ActE156)
                {
                    return true; // 2026-12-12 phase 2: [init visible hide] until E121 ON SET SET VISIBLITY 1
                }

                return d.Id == ErgonRules.ActN4 && e >= d.Start[37] && e < d.Start[52] || ErgonIsHiddenStage2(d, e); // stage 2: OnePiece NAME HIDE
            }
        }

        // N4 teleport point (map px), for the client's DESTINATION_STONE mark
        public Vector2 ErgonTeleportPx => new Vector2(ErgonAiVar[ErgonRules.VC], ErgonAiVar[ErgonRules.VD]);

        int ErDir => ErgonAiVar[ErgonRules.VFacing] < 0 ? -1 : 1;

        Vector2 ErRel(float x, float y)
        {
            var s = ErgonBossPx;
            return new Vector2(s.x + x * ErDir, s.y + y);
        }

        // ON SET ACTION + the frame-0 triggers
        void ErgonActEnter(int id)
        {
            if (id >= 3000)
            {
                ErgonP3ActEnter(id); // 2026-12-12 p3 (RaidSimulation.ErgonP3.cs)
                return;
            }

            if (id >= 1000)
            {
                ErgonP2ActEnter(id); // 2026-12-12 phase 2 (RaidSimulation.ErgonP2Acts.cs)
                return;
            }

            var v = ErgonAiVar;
            var s = ErgonBossPx;

            switch (id)
            {
                case ErgonRules.ActIncoming:
                    ErgonIncomingBalance();
                    break;
                case ErgonRules.ActRest:
                case ErgonRules.ActRestShort:
                    if (id == ErgonRules.ActRest)
                    {
                        ErgonKillQuakes(true); // Rest f0 T1: quakeshapes not in etc 0 (type 0 MoveStraight stays)
                    }

                    break;
                case ErgonRules.ActN1:
                    v[ErgonRules.VA] = 0; // angle_count
                    break;
                case ErgonRules.ActN3:
                    ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 200, 1600, 45, 135, 1400, 30, 13.5f, 1);
                    ErgonWarn(s.x, s.y, 200, 1720, 1600, false, false);
                    break;
                case ErgonRules.ActN7:
                    ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 200, 1600, 215, 245, 1400, 30, 13.5f, 1);
                    ErgonWarn(s.x, s.y, 200, 1720, 1600, false, false);
                    break;
                case ErgonRules.ActN4:
                    v[ErgonRules.VB] = -1200; // INIT_POS target_x_pos
                    ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, ErDir, 8, 45, 1500, 500); // USE MY DIRECTION
                    ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, -ErDir, 8, 225, 1500, 500); // REVERSE
                    ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, ErDir, 8, 135, 1500, 500);
                    ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, -ErDir, 8, 315, 1500, 500);

                    foreach (int a in new[] { 45, 225, 135, 315 })
                    {
                        // GroundArcRing ON SET: arcringattacker (distance - onepiece_size, distance, a + 180, 180, 1400, 60, 30, 0) (PROJECT RULE centre)
                        double r = a * Math.PI / 180.0;
                        ErgonSpawn(ErgonObjRules.ArcRing, s.x + 500f * (float)Math.Cos(r), s.y - 500f * ErgonRules.Rate * (float)Math.Sin(r), 1,
                            1000, 1500, a + 180, 180, 1400, 60, 30, 0);
                    }

                    break;
                case ErgonRules.ActN5:
                {
                    v[ErgonRules.VA] = 0;
                    int tx = ErLr(ErgonRules.MapXCenter - 200, ErgonRules.MapXCenter + 200), ty = ErLr(ErgonRules.MapYCenter - 10, ErgonRules.MapYCenter + 10);
                    ErgonWarn(tx, ty, 200, 0, 15000, false, false);
                    ErgonSpawn(ErgonObjRules.Quake, tx, ty, 1, 3, 450, -1, 150, 8); // ARG (3, 450, -1, 100): type, radius, direction; timer / fast_angle default
                    ErgonMoveTo(ErgonRules.Get(id), 0, 4, new Vector2(tx, ty), 1);
                    ErgonSpawnCannon(0); // T9 f0
                    break;
                }
                default:
                    ErgonActEnter2(id); // stage 2 (RaidSimulation.ErgonActs2.cs)
                    break;
                case ErgonRules.ActN8:
                    ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 0, 800, 0, 270, 1140, 50, 30, 0);
                    break;
                case ErgonRules.ActN9:
                    ErgonMoveTo(ErgonRules.Get(id), 0, 6, new Vector2(ErRr(ErgonRules.MapXCenter - 200, ErgonRules.MapXCenter + 200),
                        ErRr(ErgonRules.MapYCenter - 100, ErgonRules.MapYCenter + 150)), 2);
                    break;
            }
        }

        // true = the action chained / ended
        bool ErgonActStep(int id, ErgonRules.Act d, double e, double pe)
        {
            if (id >= 1000)
            {
                return ErgonP2ActStep(id, d, e, pe); // 2026-12-12 phase 2 (RaidSimulation.ErgonP2Acts.cs)
            }

            var v = ErgonAiVar;

            switch (id)
            {
                case ErgonRules.ActIncoming:
                    if (ErFrame(d, 34, e, pe))
                    {
                        ErgonProcSet(ErgonRules.T7, true); // PROC T7 ON
                        ErgonNormalWaitOn(); // PROC T9 ON
                    }

                    if (ErFrame(d, 37, e, pe))
                    {
                        ErgonChain(ErgonRules.ActRest);
                        return true;
                    }

                    return false;
                case ErgonRules.ActRest:
                    if (ErFrame(d, 23, e, pe))
                    {
                        ErgonRestPatternHook();
                    }

                    return false;
                case ErgonRules.ActRestShort:
                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonRestPatternHook();
                    }

                    return false;
                case ErgonRules.ActN1:
                    return ErgonN1(d, e, pe);
                case ErgonRules.ActN3:
                case ErgonRules.ActN7:
                    return ErgonN3N7(id == ErgonRules.ActN7, d, e, pe);
                case ErgonRules.ActN4:
                    return ErgonN4(d, e, pe);
                case ErgonRules.ActN5:
                    return ErgonN5(d, e, pe);
                case ErgonRules.ActN8:
                    return ErgonN8(d, e, pe);
                case ErgonRules.ActN9:
                    return ErgonN9(d, e, pe);
            }

            return ErgonActStep2(id, d, e, pe); // stage 2 (RaidSimulation.ErgonActs2.cs)
        }

        // CHECK TIME EX period [IMMEDIATE] enabled at `from`: true on this tick's firing; `frameHi` = the last frame of the IS IN FRAME window
        bool ErPeriodic(ErgonRules.Act d, double e, double pe, double from, double period, bool immediate, int frameHi)
        {
            if (e < from || d.FrameAt(e) > frameHi)
            {
                return false;
            }

            double first = immediate ? from : from + period;

            if (e < first)
            {
                return false;
            }

            double k = Math.Floor((e - first) / period), at = first + k * period;
            return pe < at;
        }

        // §2 Attack_Normal_1: f10 boss CIRCLE 120 POST 6500 (removed on action change); f10..f39 every 500 IMMEDIATE (9 fire by the tick
        //  grid, 10th at 5880 = f40 is outside) two arcattackers FIX LEFT (2000, 150, n 45, 45) / (2000, 150, 180 + n 45, 45); f52 -> Rest_Short
        bool ErgonN1(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            if (ErFrame(d, 10, e, pe))
            {
                ErgonWarn(s.x, s.y, 120, 0, 6500, true, true);
            }

            if (ErPeriodic(d, e, pe, d.Start[10], 500, true, 39) && v[ErgonRules.VA] < 10)
            {
                int n = ++v[ErgonRules.VA];
                ErgonSpawn(ErgonObjRules.Arc, s.x, s.y, -1, 2000, 150, n * 45, 45, 2000);
                ErgonSpawn(ErgonObjRules.Arc, s.x, s.y, -1, 2000, 150, 180 + n * 45, 45, 2000);
            }

            if (ErFrame(d, 52, e, pe))
            {
                ErgonChain(ErgonRules.ActRestShort);
                return true;
            }

            return false;
        }

        // §4 Attack_Normal_3 / _7: f1 second arcring; f14 line(s) from 1500 behind the boss (x clamped to the map); f15 turn round; f20
        //  line(s) again with the new direction; f46 -> Rest
        bool ErgonN3N7(bool mirror, ErgonRules.Act d, double e, double pe)
        {
            var s = ErgonBossPx;

            if (ErFrame(d, 1, e, pe))
            {
                if (mirror)
                {
                    ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 200, 1600, 45, 135, 1800, 30, 13.5f, 1);
                }
                else
                {
                    ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 200, 1500, 215, 245, 1800, 30, 13.5f, 1);
                }
            }

            float lx = Math.Max(ErgonRules.MapXStart, Math.Min(ErgonRules.MapXEnd, s.x - 1500 * ErDir));

            if (ErFrame(d, 14, e, pe))
            {
                if (mirror)
                {
                    ErgonSpawn(ErgonObjRules.Line, lx, s.y - 240, ErDir, 3000, 230, 0, 1380, 50, 190);
                    ErgonSpawn(ErgonObjRules.Line, lx, s.y + 240, ErDir, 3000, 230, 0, 1380, 50, 190);
                }
                else
                {
                    ErgonSpawn(ErgonObjRules.Line, lx, s.y, ErDir, 3000, 200, 0, 1380, 50, 190);
                }
            }

            if (ErFrame(d, 15, e, pe))
            {
                ErgonAiVar[ErgonRules.VFacing] = -ErDir; // SET DIRECTION flip
            }

            if (ErFrame(d, 20, e, pe))
            {
                if (mirror)
                {
                    ErgonSpawn(ErgonObjRules.Line, lx, s.y, ErDir, 3000, 230, 0, 2200, 50, 190);
                }
                else
                {
                    ErgonSpawn(ErgonObjRules.Line, lx, s.y - 230, ErDir, 3000, 230, 0, 2200, 50, 190);
                    ErgonSpawn(ErgonObjRules.Line, lx, s.y + 230, ErDir, 3000, 230, 0, 2200, 50, 190);
                }
            }

            if (ErFrame(d, 46, e, pe))
            {
                ErgonChain(ErgonRules.ActRest);
                return true;
            }

            return false;
        }

        // §5 Attack_Normal_4
        bool ErgonN4(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            if (ErFrame(d, 25, e, pe))
            {
                v[ErgonRules.VC] = ErRr(400, 1200); // RANDOM_POS teleport_x / teleport_y
                v[ErgonRules.VD] = ErRr(250, 350);
                int c = ErgonSpawn(ErgonObjRules.Clone, s.x, s.y, ErDir, 4);

                if (c >= 0)
                {
                    ErgonObj[c * ErgonObjRules.Stride + ErgonObjRules.Cnt] = 100; // create var x_pos 100
                }
            }

            // T3 (f40-55) / T4 (f41-60): CHECK TIME EX 500 IMMEDIATE while target_x < 3000; T4 then target_x += 600
            if (ErPeriodic(d, e, pe, d.Start[40], 500, true, 55) && v[ErgonRules.VB] < 3000)
            {
                int tx = v[ErgonRules.VB];

                if (ErDir < 0)
                {
                    ErgonSpawn(ErgonObjRules.Line, tx, ErgonRules.MapYEnd + 100, ErDir, 3000, 100, 135, 1400, 30, 210);
                }
                else
                {
                    ErgonSpawn(ErgonObjRules.Line, 2000 - tx, ErgonRules.MapYStart - 100, ErDir, 3000, 100, -135, 1400, 30, 210);
                }
            }

            if (ErPeriodic(d, e, pe, d.Start[41], 500, true, 60) && v[ErgonRules.VB] < 3000)
            {
                int tx = v[ErgonRules.VB];

                if (ErDir < 0)
                {
                    ErgonSpawn(ErgonObjRules.Line, tx, ErgonRules.MapYStart - 100, ErDir, 3000, 100, -135, 1400, 30, 210);
                }
                else
                {
                    ErgonSpawn(ErgonObjRules.Line, 2000 - tx, ErgonRules.MapYEnd + 100, ErDir, 3000, 100, 135, 1400, 30, 210);
                }

                v[ErgonRules.VB] = tx + 600;
            }

            if (ErFrame(d, 51, e, pe))
            {
                Boss.Position = ErgonAt(v[ErgonRules.VC], v[ErgonRules.VD]); // TELEPORT MAP (teleport_x, teleport_y)
            }

            float px = v[ErgonRules.VC], py = v[ErgonRules.VD];

            if (ErFrame(d, 53, e, pe))
            {
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 800, 0, 1480, 1);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 2400, 1200, 1480, 1);
            }

            if (ErFrame(d, 62, e, pe))
            {
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 400, 0, 1300, 1);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 2400, 800, 1300, 1);
            }

            if (ErFrame(d, 67, e, pe))
            {
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 1000, 400, 1330, 1);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 2400, 1400, 1330, 1);
            }

            if (ErFrame(d, 80, e, pe))
            {
                ErgonWarn(px, py, 1201, 1600, 200, false, false, noClip: true);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 400, 0, 1480, 0);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 800, 400, 1530, 0);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 1000, 800, 1580, 0);
                ErgonSpawn(ErgonObjRules.Ring, px, py, 1, 1200, 1000, 1630, 0);
            }

            if (ErFrame(d, 97, e, pe))
            {
                ErgonChain(ErgonRules.ActRest);
                return true;
            }

            return false;
        }

        // §6 Attack_Normal_5
        bool ErgonN5(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            int[] cross = { 5, 32, 59, 86 };

            for (int c = 0; c < 4; c++)
            {
                if (!ErFrame(d, cross[c], e, pe))
                {
                    continue;
                }

                int r = ErLr(0, 1), b = (c == 1 ? r + 1 : r) * 45; // T1 / T3 / T4: legacyRandom(0,1) x 45 = 0; T2: (legacyRandom(0,1) + 1) x 45 = 45
                ErgonWarn(s.x, s.y, 200, 3000, 200, false, true);

                for (int k = 0; k < 4; k++)
                {
                    ErgonSpawn(ErgonObjRules.Arc, s.x, s.y, -1, 2400, 200, b + 90 * k, 45, 3000); // FIX LEFT
                }
            }

            // T5: CHECK TIME EX 4000 from f8 (no IMMEDIATE) within f8..f101 -> one random player -> arctargetattacker FIX LEFT
            if (ErPeriodic(d, e, pe, d.Start[8], 4000, false, 101))
            {
                int alive = ErgonAliveCount();

                if (alive > 0)
                {
                    int pick = (int)(NextRandom() % (uint)alive), seat = -1;

                    foreach (var p in Players)
                    {
                        if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId && pick-- == 0)
                        {
                            seat = p.Id;
                        }
                    }

                    int o = ErgonSpawn(ErgonObjRules.ArcTarget, s.x, s.y, -1, 2400, 200, 45, 2780, seat);

                    if (o >= 0)
                    {
                        var t = Players.Find(p => p.Id == seat);

                        if (t != null)
                        {
                            var q = ErgonPx(t.Position);
                            ErgonObj[o * ErgonObjRules.Stride + ErgonObjRules.Aux] = (int)Math.Round(ErgonEngineAngle(q.x - s.x, q.y - s.y) * 100);
                        }
                    }
                }
            }

            if (ErFrame(d, 40, e, pe))
            {
                ErgonSpawn(ErgonObjRules.Quake, s.x, s.y, 1, 8, 900, 1, 100, 7); // ARG (8, 900, 1, 300, 100, 7)
            }

            if (ErFrame(d, 31, e, pe) || ErFrame(d, 58, e, pe) || ErFrame(d, 87, e, pe))
            {
                ErgonSpawnCannon(0); // T9
            }

            if (ErFrame(d, 6, e, pe) || ErFrame(d, 33, e, pe) || ErFrame(d, 60, e, pe) || ErFrame(d, 89, e, pe))
            {
                ErgonSpawnCannon(ErLr(10, 12) == 10 ? 1 : 2); // T11 DO BEHAVIOR legacyRandom(10, 12): B10 ARG 1 / B11 ARG 2
            }

            if (ErFrame(d, 111, e, pe))
            {
                ErgonKillKind(ErgonObjRules.Quake); // T6
            }

            if (ErFrame(d, 112, e, pe))
            {
                ErgonChain(ErgonRules.ActRest);
                return true;
            }

            return false;
        }

        // §8 Attack_Normal_8
        bool ErgonN8(ErgonRules.Act d, double e, double pe)
        {
            var s = ErgonBossPx;

            if (ErFrame(d, 3, e, pe))
            {
                ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 800, 1500, 135, 270, 1140, 50, 30, 0);
            }

            if (ErFrame(d, 13, e, pe))
            {
                ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 0, 1200, 180, 270, 2040, 50, 30, 0);
            }

            if (ErFrame(d, 16, e, pe))
            {
                ErgonSpawn(ErgonObjRules.ArcRing, s.x, s.y, ErDir, 1200, 2000, 315, 270, 2040, 50, 30, 0);
            }

            if (ErFrame(d, 31, e, pe))
            {
                ErgonChain(ErgonRules.ActRest);
                return true;
            }

            return false;
        }

        int ErgonLastArcRing()
        {
            int last = -1, born = int.MinValue;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.ArcRing && ErgonObjField(i, ErgonObjRules.Born) >= born)
                {
                    born = ErgonObjField(i, ErgonObjRules.Born);
                    last = i;
                }
            }

            return last;
        }

        // §9 Attack_Normal_9 (no chain: back to the waiting action at 9070)
        bool ErgonN9(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;

            if (ErFrame(d, 7, e, pe))
            {
                var at = ErRel(200, ErRr(-50, 50));
                ErgonSpawn(ErgonObjRules.ArcRing, at.x, at.y, ErDir, 500, 900, 180, 360, 1380, 30, 30, 0);
            }

            if (ErFrame(d, 24, e, pe) || ErFrame(d, 33, e, pe))
            {
                int r = ErgonLastArcRing(); // 미확인 sec-A #8: the last one found

                if (r >= 0)
                {
                    bool first = ErFrame(d, 24, e, pe);
                    ErgonMoveTo(d, first ? 24 : 33, first ? 28 : 35, new Vector2(ErgonObjX(r), ErgonObjY(r)), 0);
                }
            }

            if (ErFrame(d, 25, e, pe))
            {
                var at = ErRel(300, ErRr(-50, 50));
                ErgonSpawn(ErgonObjRules.ArcRing, at.x, at.y, ErDir, 500, 900, 180, 360, 1080, 30, 30, 0);
            }

            if (ErFrame(d, 34, e, pe))
            {
                v[ErgonRules.VC] = -500; // RANDOM_POS teleport_x / teleport_y
                v[ErgonRules.VD] = ErRr(-100, 100);
                var at = ErRel(-500, v[ErgonRules.VD]);
                ErgonSpawn(ErgonObjRules.ArcRing, at.x, at.y, ErDir, 700, 1500, 180, 360, 1300, 30, 30, 0);
            }

            if (ErFrame(d, 37, e, pe))
            {
                ErgonMoveTo(d, 37, 41, ErRel(v[ErgonRules.VC], v[ErgonRules.VD]), 2);
            }

            var s = ErgonBossPx;

            if (ErFrame(d, 42, e, pe))
            {
                ErgonSpawn(ErgonObjRules.Shower, s.x, s.y, ErDir, 1000, 0, 1390, 1, 18, 0);
            }

            if (ErFrame(d, 50, e, pe))
            {
                ErgonSpawn(ErgonObjRules.Shower, s.x, s.y, ErDir, 400, 0, 1590, 1, 20, 1);
                ErgonSpawn(ErgonObjRules.Shower, s.x, s.y, ErDir, 2000, 800, 1690, 1, 5, 1);
            }

            return false;
        }
    }
}
