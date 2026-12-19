using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 은자 에르곤 극 2페이즈 stage 3 -- the moon main 0 objects (RaidSimulation.ErgonP2Mains.cs kinds 52-62) on the same presenter
        //  slots as stages 1-2 (Warnings / CoverEffects through DrawErgonWarningP2 / DrawErgonCoverP2; map space through MapSpace, no
        //  allocation per frame). Clips: Tools/ImportErgonP2Art.py (BASE ANIs) + Tools/ImportErgonLayers.py --group p2 (the act / .als stacks).
        //  Warnings (p2/dump/objects-annotated.txt):
        //   - atk0_moonball Start / Split: CREATE SIMPLE WARNING CIRCLE 150 / 100 TIME 90000 POST 200 NO GAUGE COLOR VIOLET, FOLLOWING, DESTROY
        //     WHEN PARENT DIE (tone 1, ring only)
        //   - etc61_attackobject: CIRCLE 900 TIME 1800 POST 200 (tone 0, FOA_RED -- the phase-1 rule)
        //   - E57 / E59's CIRCLE 700 / ARC RINGs / RING 4000 / 1900 are the stage-1 Warn / WarnArc / WarnRing kinds.
        //  Covers: moon sphere Start / Loop / End at z 450, moon balls Start (rises 140 px, ACCEL f0..f8) / Loop / Split / Exp / End, moon
        //  fox Incoming / Dash, sun fox Incoming / MoveReady / Move, the fox path marks (WarningPurple_00 / WarningYellow_00 every 100 ms,
        //  2050 ms each), moon floor Start / Loop / End, the sun aura Start / Loop (POS 0 1 30 on its holder), the stamp, the [CREATE
        //  ANIMATION OBJECT]s (ErgonP2MainFx) and the E57 / E59 AREA GENERATOR ArcRing booms (CrossBoom: PROJECT RULE spread, as stage 1).
        //  Not drawn: the fox incoming / end flashes of the
        //  door objects (109119109), the boss's SUB ANI-less acts' casting flashes.
        internal sealed partial class ErgonPresenter
        {
            static int ErP2Round(float v) => Mathf.RoundToInt(v);

            // the moon ball's ms in its current state (Aux = the state's tick)
            static float ErBallStateMs(RaidSimulation sim, int i) =>
                (sim.TickIndex - sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux]) * 1000f / 60f;

            bool DrawErgonWarningP2Main(RaidSimulation sim, int i, int k, Vector2 at, float age)
            {
                switch (k)
                {
                    case ErgonP2ObjRules.MoonBall:
                    {
                        int st = sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];

                        if (st == ErgonP2ObjRules.BallExp || st == ErgonP2ObjRules.BallEnd)
                        {
                            return true; // DESTROY WHEN PARENT DIE: the ball left Start / Loop / Split
                        }

                        bool small = sim.ErgonObjP(i, 0) >= 1;
                        A.DrawSimpleWarningCircle(at, small ? 100 : 150, age, 90f, .2f, 1, true);
                        return true;
                    }
                    case ErgonP2ObjRules.Stamp:
                        A.DrawSimpleWarningCircle(at, 900, age, ErgonP2ObjRules.StampMs / 1000f, .2f, 0);
                        return true;
                }

                return DrawErgonWarningP2Main2(sim, i, k, at, age); // 2026-12-12 stage 4 kinds 63-78 (ErgonPresenter.P2Mains2.cs)
            }

            bool DrawErgonCoverP2Main(RaidSimulation sim, int i, int k, float ms, float x, float y, int dir)
            {
                float P(int n) => sim.ErgonObjP(i, n);
                float t = ms / 1000f;

                switch (k)
                {
                    case ErgonP2ObjRules.MoonSphere:
                    {
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), P(0));

                        if (ms < ErgonP2ObjRules.SphereLoopMs)
                        {
                            A.DrawEffect("ergon2_moonsphere_start", t, p, 1f, dir, Color.white, false);
                        }
                        else if (ms < ErgonP2ObjRules.SphereEndMs)
                        {
                            A.DrawEffect("ergon2_moonsphere_loop", (ms - ErgonP2ObjRules.SphereLoopMs) / 1000f, p, 1f, dir, Color.white, true);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_moonsphere_end", (ms - ErgonP2ObjRules.SphereEndMs) / 1000f, p, 1f, dir, Color.white, false);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.MoonBall:
                    {
                        int st = sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];
                        float sms = ErBallStateMs(sim, i);
                        bool small = P(0) >= 1;
                        float scale = small ? 1f : 2f; // End f1 [SCALE] 2 (big) / Exp's balls without [SCALE]
                        // Start: INTERPOLATION MOVE f0 .. f8 OFFSET (0, 0, 140) ACCEL -> the ball hangs at z 140 (PROJECT RULE: ACCEL = t^2)
                        float u = Mathf.Clamp01(ms / ErgonP2ObjRules.BallStartMs);
                        float z = st == ErgonP2ObjRules.BallStart && !small ? 140f * u * u : 140f;
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), z);

                        switch (st)
                        {
                            case ErgonP2ObjRules.BallStart:
                                A.DrawEffect("ergon2_moonball_start", t, p, scale, dir, Color.white, false);
                                break;
                            case ErgonP2ObjRules.BallLoop:
                                A.DrawEffect("ergon2_moonball_loop", sms / 1000f, p, scale, dir, Color.white, true);
                                break;
                            case ErgonP2ObjRules.BallSplit:
                                A.DrawEffect("ergon2_moonball_split", sms / 1000f, p, scale, dir, Color.white, true);
                                break;
                            default:
                                A.DrawEffect("ergon2_moonball_exp", sms / 1000f, p, scale, dir, Color.white, false);
                                break;
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.MoonFox:
                        if (ms < ErgonP2ObjRules.MoonFoxDashMs)
                        {
                            A.DrawEffect("ergon2_moonfox_incoming", t, ErScreen(x, y), 1f, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_moonfox_dash", (ms - ErgonP2ObjRules.MoonFoxDashMs) / 1000f, ErScreen(x, y), 1f, dir, Color.white, true);
                        }

                        return true;
                    case ErgonP2ObjRules.SunFox:
                    {
                        float go = ErgonP2ObjRules.SunFoxReadyMs + ErgonP2ObjRules.SunFoxWaitMs;
                        int face = DoorFace(P(0), x);

                        if (ms < ErgonP2ObjRules.SunFoxReadyMs)
                        {
                            A.DrawEffect("ergon2_sunfox_incoming", t, ErScreen(x, y), 1f, face, Color.white, false);
                        }
                        else if (ms < go)
                        {
                            A.DrawEffect("ergon2_sunfox_moveready", (ms - ErgonP2ObjRules.SunFoxReadyMs) / 1000f, ErScreen(x, y), 1f, face, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_sunfox_move", (ms - go) / 1000f, ErScreen(x, y), 1f, face, Color.white, true);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.FoxPath:
                        DrawErgonFoxPath(i, sim, ms, x, y, dir);
                        return true;
                    case ErgonP2ObjRules.MoonFloor:
                    {
                        var p = ErScreen(x, y);

                        if (ms < ErgonP2ObjRules.FloorLoopMs)
                        {
                            A.DrawEffect("ergon2_floor_start", t, p, 1f, dir, Color.white, false);
                        }
                        else if (ms < ErgonP2ObjRules.FloorEndMs)
                        {
                            A.DrawEffect("ergon2_floor_loop", (ms - ErgonP2ObjRules.FloorLoopMs) / 1000f, p, 1f, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_floor_end", (ms - ErgonP2ObjRules.FloorEndMs) / 1000f, p, 1f, dir, Color.white, false);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.SunAura:
                    {
                        // POS 0 1 30 on the holder (FOLLOWING): AuraStart (Cur 1) 1050 ms, then AuraLoop (Cur 2)
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y + 1), 30);
                        int st = sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];

                        bool atk1 = ErIsAtk1Aura(sim, i); // 2026-12-12 stage 4: the moon main 1 aura (atk1_aura 109123110, ErgonPresenter.P2Mains2.cs)
                        if (atk1)
                        {
                            // atk1_aura AuraStart creates sunaura_bottom 109123130 (Loop: the WarningCircleThin200 stack) under the holder
                            A.DrawEffect("ergon2_sunaura_bottom_loop", t, ErScreen(x, y), 1f, 1, Color.white, true);
                        }

                        if (st <= 1 && ms < ErgonP2ObjRules.AuraLoopMs)
                        {
                            A.DrawEffect(atk1 ? "ergon2_atk1aura_start" : "ergon2_aura_start", t, p, 1f, 1, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect(atk1 ? "ergon2_atk1aura_loop" : "ergon2_aura_loop", (ms - ErgonP2ObjRules.AuraLoopMs) / 1000f, p, 1f, 1, Color.white, true);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.MainFx:
                    {
                        int c = ErP2Round(P(0));

                        if (c >= 0 && c < ErgonP2MainFx.Clip.Length)
                        {
                            var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), P(2));
                            A.DrawEffect(ErgonP2MainFx.Clip[c], t, p, P(1) > 0 ? P(1) : 1f, dir, Color.white, ErgonP2MainFx.Loop[c]);
                        }
                        else if (c >= 100)
                        {
                            DrawErgonP2Main2Fx(c - 100, t, x, y, P(2), P(1) > 0 ? P(1) : 1f, dir); // 2026-12-12 stage 4 (ErgonPresenter.P2Mains2.cs)
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.CrossBoom:
                        DrawErgonCrossBoom(x, y, ErP2Round(P(0)) == 57, ErP2Round(P(1)), t, dir);
                        return true;
                }

                return DrawErgonCoverP2Main2(sim, i, k, ms, x, y, dir); // FoxGen / Stamp (warning only); 2026-12-12 stage 4 kinds 63-78
            }

            // the sun fox faces its target door (SET DIRECTION TO the far side)
            static int DoorFace(float door, float x) => (ErP2Round(door) < 10 ? -1 : 1);

            // foxwarninggenerator / atk_0_foxwarninggenerator: [INTERPOLATION MOVE TARGET] at speed P0 to (P2, P3); CHECK TIME EX 100 REPEAT 50
            //  IMMEDIATE -> FOX_WARNING WarningPurple_00 (P1 0) / WarningYellow_00 (P1 1), 2050 ms each, MY DIRECTION, at the generator's point
            void DrawErgonFoxPath(int i, RaidSimulation sim, float ms, float x, float y, int dir)
            {
                float speed = sim.ErgonObjP(i, 0), tx = sim.ErgonObjP(i, 2), ty = sim.ErgonObjP(i, 3);
                float dx = tx - x, dy = ty - y, len = Mathf.Max(.001f, Mathf.Sqrt(dx * dx + dy * dy));
                float arrive = Mathf.Min(ErgonP2ObjRules.PathLimitMs, len / Mathf.Max(1f, speed) * 1000f);
                string clip = ErP2Round(sim.ErgonObjP(i, 1)) == 0 ? "ergon2_warningpurple_00" : "ergon2_warningyellow_00";
                int marks = Mathf.Min(ErgonP2ObjRules.PathMarks, (int)(Mathf.Min(ms, arrive) / ErgonP2ObjRules.PathMarkMs) + 1);

                for (int n = 0; n < marks; n++)
                {
                    float born = n * ErgonP2ObjRules.PathMarkMs, life = ms - born;

                    if (life < 0 || life > ErgonP2ObjRules.PathMarkLife)
                    {
                        continue;
                    }

                    float d = Mathf.Min(len, speed * born / 1000f);
                    A.DrawEffect(clip, life / 1000f, ErScreen(x + dx / len * d, y + dy / len * d), 1f, dir, Color.white, false);
                }
            }

            // E57 / E59 AREA GENERATOR ArcRing (MoonBoom_Back + MoonBoom_Bottom): phase 0 (2740) / 1 (3840) bands at 90 degrees around 0 / 180
            //  or 90 / 270, CREATE COUNT 5 / 7 / 10 for the 700-1100 / 1100-1500 / 1500-1900 bands; at 3840 also the outer rings 1900-2100 x 50 and
            //  2300-2500 x 70 over the whole turn; SCALE 0.9 (PROJECT RULE: spread evenly at the band's mid radius, as stage 1)
            void DrawErgonCrossBoom(float x, float y, bool first, int phase, float t, int dir)
            {
                int[] count = ErCrossCount;

                for (int b = 0; b < 3; b++)
                {
                    bool horizontalFirst = (b % 2 == 0) == first;
                    bool horizontal = horizontalFirst ? phase == 0 : phase == 1;
                    float r = (ErCrossOuter[b] + ErCrossOuter[b] - 400) * .25f;
                    float c0 = horizontal ? 0 : 90;
                    ErgonP2Booms(x, y, r, c0, 90, count[b], .9f, t, dir);
                    ErgonP2Booms(x, y, r, c0 + 180, 90, count[b], .9f, t, dir);
                }

                if (phase == 1)
                {
                    ErgonP2Booms(x, y, (2100 + 1900) * .25f, 0, 360, 50, .9f, t, dir);
                    ErgonP2Booms(x, y, (2500 + 2300) * .25f, 0, 360, 70, .9f, t, dir);
                }
            }

            static readonly int[] ErCrossCount = { 5, 7, 10 };
            static readonly float[] ErCrossOuter = { 1100, 1500, 1900 };

            // A0 109119102 atk_0_camera: the map centre, start 200 ms, destroyed at E49 3000 (the main's start) -> restore 500 ms. 2026-12-12 stage 4
            //  (p2s4/CAMZOOM-SPEC.md 3-2 / 3-3): its ZoomIn has no [CAMERA ZOOM] -> init_zoom 1.0 (the 1.1 is in ZoomOut, which no script calls);
            //  the room camera now applies the zoom (RaidDemoApp.ErgonRoom.cs). The other camera objects: ErgonMain2Camera (ErgonPresenter.P2Mains2.cs).
            bool ErgonMainCamera(RaidSimulation sim, out Vector2 focus, out float weight, out float zoom)
            {
                focus = new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY);
                zoom = 1f;
                weight = 0f;
                int act = sim.ErgonAction;
                float s = sim.ErgonActionSeconds + A.PresentationExtrapolation();

                switch (act)
                {
                    case ErgonP2Rules.ActA0:
                        weight = Mathf.Clamp01(s / .2f);
                        break;
                    case ErgonP2Rules.ActE47:
                    case ErgonP2Rules.ActE48:
                        weight = 1f;
                        break;
                    case ErgonP2Rules.ActE49:
                        weight = s < 3f ? 1f : 1f - Mathf.Clamp01((s - 3f) / .5f);
                        break;
                    case ErgonP2Rules.ActE50:
                        weight = sim.ErgonP2Var[ErgonP2Rules.PMainTimer] > 0 && s < .5f && sim.TickIndex - sim.ErgonP2Var[ErgonP2Rules.PMainTimer] < 30
                            ? 1f - Mathf.Clamp01(s / .5f) : 0f;
                        break;
                }

                return weight > 0f || ErgonMain2Camera(sim, out focus, out weight, out zoom);
            }
        }
    }
}
