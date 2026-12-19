using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 24 (user Q-T; Research/BAKAL-SKASA-IMPL-20261120.md "24라운드"): 사룡 스피라찌 FBreath's PoisonRainManager ChaseDrops as
    //  derived from confirmed sim state (DragonAction == DragonActFBreath, DragonSub / DragonSubTick of SpzFbRules.SubLoop / SubEnd, the next
    //  action's DragonActionTick when the loop is cut) so every client draws the same drops. Dump: Research/bakal-skasa-impl-20261120/r21/
    //  sparazzi-fbreath.txt (checked against cache.pkl). Art: Tools/ImportDragonGimmicks22.py sp_g_cd_drop / sp_g_cd_end / sp_g_cd_fx -> gimmick.json;
    //  sound: Tools/ImportBakalDragonAudio.py cue 'cd_drop' (R_SPIRAZZI_POISON_EXP).
    //  * FBreath_Loop.act ON SET ACTION: CREATE PASSIVEOBJECT 109085180 (PoisonRainManager) at MAP map_center_x / map_center_y. Its body
    //    TargetMaker.ani ([LOOP] 1, 8 x 260 = 2080 ms) is RGBA alpha 0 on every frame -> nothing drawn. Frames 1..6 each: DO BEHAVIOR (now) + two
    //    DELAY DO BEHAVIOR (f1: 0 / 3 480 / 5 780, f2: 1 / 4 360 / 2 160, f3: 1 / 2 180 / 3 520, f4: 3 / 4 180 / 1 520, f5: 4 / 2 240 / 0 360,
    //    f6: 5 / 3 520 / 2 720). Behaviour b = CREATE PASSIVEOBJECT 109085187 (ChaseDrop) at MAP legacyRandom in sector x (0-590 / 590-1080 /
    //    1080-1770)[b % 3] x y (0-230 / 230-460)[b / 3], [MOVABLE POS ONLY]. Behaviour 6 (CHECK TIME 1000, no 109014470 / 109014950 in the
    //    FBreath loop etc action) destroys the manager.
    //  * ChaseDrop ([layer] bottom): Basic = dummy_loop + SIMPLE WARNING [SIZE] 200 (TIME 1200, POST 100, GAUGE ALPHA 178, not following);
    //    CHECK TIME 1200 -> Drop (PoisonRainBottomStart_00 + SUB _01.._06; frame 0 animation object ChaseDrop_23 (+ .als), frame 2 (250 ms) PLAY
    //    SOUND R_SPIRAZZI_POISON_EXP, frame 3 (650 ms) is_remain_bottom 0 -> End); End (PoisonRainBottomEnd_00 + SUB _01.._03) frame 1 (500 ms)
    //    DESTROY -> ChaseDrop_23 dies with it (DESTROY WHEN PARENT DIE) at 1150 ms of its 1170 ms. ChaseDrop_Loop / ChaseDropBomb never appear.
    //  READINGS (미확인, labelled): the original legacyRandom draws cannot be reproduced -> each drop's point is a hash of (FBreath DragonActionTick,
    //  spawn index) inside its sector (PROJECT RULE); [MOVABLE POS ONLY] = re-draw (up to 4 hashes) until DragonRules.Walkable, else no drop; the
    //  manager's CHECK TIME runs from its creation (checks at 1000, 2000, ... ms), so after a full 4800 ms loop it dies at 5000 ms; a DELAY DO
    //  BEHAVIOUR still pending when the manager dies does not fire; drops are removed with Spirazzi (parent dead: Last action / another dragon).
    //  No LINQ / no allocation in the draw paths (static tables, scalar trackers).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            static readonly byte[] R24Beh = { 0, 3, 5, 1, 4, 2, 1, 2, 3, 3, 4, 1, 4, 2, 0, 5, 3, 2 };
            static readonly short[] R24Delay = { 0, 480, 780, 0, 360, 160, 0, 180, 520, 0, 180, 520, 0, 240, 360, 0, 520, 720 };
            static readonly short[] R24X0 = { 0, 590, 1080 }, R24X1 = { 590, 1080, 1770 };
            const int R24FrameMs = 260,
                R24CycleMs = 2080,
                R24CheckMs = 1000,
                R24WarnMs = 1200,
                R24WarnPostMs = 100,
                R24DropMs = 650,
                R24EndMs = 500,
                R24SoundMs = 250,
                R24Size = 200;
            const int R24LifeMs = R24WarnMs + R24DropMs + R24EndMs; // 2350 ms from creation to DESTROY
            int r24Act = -1, r24Loop = -1, r24LoopEnd = -1, r24Heard = -1, r24Dragon = -1;

            // the FBreath loop's start / end ticks from confirmed sim state (kept after the action ends: the drops outlive it)
            void R24Track()
            {
                if (A.sim == null)
                {
                    return;
                }

                if (A.sim.BakalDragon != r24Dragon)
                {
                    r24Dragon = A.sim.BakalDragon;
                    r24Act = r24Loop = r24LoopEnd = -1;
                }

                if (!G22Spz)
                {
                    return;
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActFBreath)
                {
                    if (A.sim.DragonActionTick != r24Act)
                    {
                        r24Act = A.sim.DragonActionTick;
                        r24Loop = r24LoopEnd = -1;
                    }

                    int sub = A.sim.DragonSub;

                    if (sub == RaidSimulation.SpzFbRules.SubLoop)
                    {
                        r24Loop = A.sim.DragonSubTick;
                    }
                    else if (sub == RaidSimulation.SpzFbRules.SubEnd)
                    {
                        r24LoopEnd = A.sim.DragonSubTick;

                        if (r24Loop < 0)
                        {
                            r24Loop = r24LoopEnd - R24CeilTicks(RaidSimulation.SpzFbRules.LoopMs);
                        }
                    }
                }
                else if (r24Loop >= 0 && r24LoopEnd < 0)
                {
                    r24LoopEnd = A.sim.DragonActionTick; // the loop was cut: the next action's start tick
                }
            }

            static int R24CeilTicks(int ms)
            {
                int n = DragonRules.Ticks(ms);

                while (DragonRules.Ms(n) < ms)
                {
                    n++;
                }

                return n;
            }

            bool R24Alive => A.sim != null
                && A.sim.InDragonBossRoom
                && G22Spz
                && A.sim.DragonAction != RaidSimulation.DragonActLast
                && r24Loop >= 0;

            // the manager's death (ms after its creation): the first CHECK TIME tick with nobody in the loop; open while the loop runs
            int R24ManagerEndMs()
            {
                if (r24LoopEnd < 0)
                {
                    return int.MaxValue;
                }

                int len = DragonRules.Ms(r24LoopEnd - r24Loop);
                return Mathf.Max(1, (len + R24CheckMs - 1) / R24CheckMs) * R24CheckMs;
            }

            // spawn k of cycle c: ms after the manager's creation (-1 = never made)
            static int R24SpawnMs(int c, int k, int managerEnd)
            {
                int s = c * R24CycleMs + (k / 3 + 1) * R24FrameMs + R24Delay[k];
                return s < managerEnd ? s : -1;
            }

            // PROJECT RULE (see header): the drop's map point from a hash of (FBreath DragonActionTick, spawn index) inside its sector
            bool R24Point(int index, int b, out Vector2 w)
            {
                var g = A.sim.CurrentDragonGeo;
                int sx = b % 3;
                float y0 = b < 3 ? 0f : 230f;

                for (uint t = 0; t < 4u; t++)
                {
                    uint hx = G21Hash((uint)r24Act, (uint)index, 240u + t * 2u), hy = G21Hash((uint)r24Act, (uint)index, 241u + t * 2u);
                    w = DragonRules.World(g, R24X0[sx] + hx % (uint)(R24X1[sx] - R24X0[sx]), y0 + hy % 230u);

                    if (DragonRules.Walkable(g, w))
                    {
                        return true;
                    }
                }

                w = default(Vector2);
                return false;
            }

            // ================= under the actors (ChaseDrop is [layer] bottom): warning circle, Drop / End stacks =================
            void DrawSpirazziChaseDropGround()
            {
                R24Track();

                if (!R24Alive)
                {
                    return;
                }

                float now = (A.PresentationVisualTick - r24Loop) * 1000f / 60f;

                if (now < 0f)
                {
                    return;
                }

                int end = R24ManagerEndMs();

                if (end != int.MaxValue && now >= end + R24LifeMs)
                {
                    return;
                }

                for (int c = 0; c * R24CycleMs + R24FrameMs <= now && c * R24CycleMs + R24FrameMs < end; c++)
                {
                    for (int k = 0; k < 18; k++)
                    {
                        int s = R24SpawnMs(c, k, end);

                        if (s < 0)
                        {
                            continue;
                        }

                        float age = now - s;

                        if (age < 0f || age >= R24LifeMs)
                        {
                            continue;
                        }

                        Vector2 w;

                        if (!R24Point(c * 18 + k, R24Beh[k], out w))
                        {
                            continue;
                        }

                        var at = A.ScreenPoint(w);

                        if (age < R24WarnMs + R24WarnPostMs)
                        {
                            A.DrawSimpleWarningCircleAlpha(
                                at,
                                R24Size,
                                age / 1000f,
                                R24WarnMs / 1000f,
                                R24WarnPostMs / 1000f,
                                0,
                                G21GaugeA,
                                1f);
                        }

                        if (age >= R24WarnMs + R24DropMs)
                        {
                            A.NfDraw("sp_g_cd_end", (age - R24WarnMs - R24DropMs) / 1000f, at, 1, 1, false);
                        }
                        else if (age >= R24WarnMs)
                        {
                            A.NfDraw("sp_g_cd_drop", (age - R24WarnMs) / 1000f, at, 1, 1, false);
                        }
                    }
                }
            }

            // ================= above the actors: Drop frame 0's ChaseDrop_23 (normal layer, dies with the drop) =================
            void DrawSpirazziChaseDropOver()
            {
                R24Track();

                if (!R24Alive)
                {
                    return;
                }

                float now = (A.PresentationVisualTick - r24Loop) * 1000f / 60f;

                if (now < R24WarnMs)
                {
                    return;
                }

                int end = R24ManagerEndMs();

                if (end != int.MaxValue && now >= end + R24LifeMs)
                {
                    return;
                }

                for (int c = 0; c * R24CycleMs + R24FrameMs <= now && c * R24CycleMs + R24FrameMs < end; c++)
                {
                    for (int k = 0; k < 18; k++)
                    {
                        int s = R24SpawnMs(c, k, end);

                        if (s < 0)
                        {
                            continue;
                        }

                        float age = now - s - R24WarnMs;

                        if (age < 0f || age >= R24DropMs + R24EndMs)
                        {
                            continue;
                        }

                        Vector2 w;

                        if (!R24Point(c * 18 + k, R24Beh[k], out w))
                        {
                            continue;
                        }

                        A.NfDraw("sp_g_cd_fx", age / 1000f, A.ScreenPoint(w), 1, 1, false);
                    }
                }
            }

            // ================= sound: Drop frame 2 R_SPIRAZZI_POISON_EXP (once per frame however many drops) =================
            void UpdateSpirazziChaseDropSounds()
            {
                if (!A.inGame)
                {
                    return;
                }

                R24Track();

                if (!R24Alive || A.sim.Mode != EncounterMode.Fighting)
                {
                    return;
                }

                int nowT = A.sim.TickIndex, end = R24ManagerEndMs(), newest = r24Heard;
                bool play = false;

                if (end != int.MaxValue && nowT > r24Loop + DragonRules.Ticks(end + R24LifeMs))
                {
                    return;
                }

                for (int c = 0; r24Loop + DragonRules.Ticks(c * R24CycleMs + R24FrameMs) <= nowT && c * R24CycleMs + R24FrameMs < end; c++)
                {
                    for (int k = 0; k < 18; k++)
                    {
                        int s = R24SpawnMs(c, k, end);

                        if (s < 0)
                        {
                            continue;
                        }

                        int t = r24Loop + DragonRules.Ticks(s + R24WarnMs + R24SoundMs);

                        if (t > nowT || t <= r24Heard)
                        {
                            continue;
                        }

                        Vector2 w;

                        if (!R24Point(c * 18 + k, R24Beh[k], out w))
                        {
                            continue;
                        }

                        if (t > newest)
                        {
                            newest = t;
                        }

                        if (nowT - t < 12)
                        {
                            play = true;
                        }
                    }
                }

                r24Heard = newest;

                if (play)
                {
                    A.LoadDragonCues();

                    if (A.dgCues != null)
                    {
                        G21Cue(DragonRules.Spirazzi, "cd_drop");
                    }
                }
            }
        }
    }
}
