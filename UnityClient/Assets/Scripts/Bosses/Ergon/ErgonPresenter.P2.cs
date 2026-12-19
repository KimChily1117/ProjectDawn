using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 은자 에르곤 극 2페이즈 stage 1 -- the phase-2 passive objects of RaidSimulation.ErgonObj (kinds 40-47,
        //  RaidSimulation.ErgonP2Objects.cs) on the same presenter slots as phase 1 (Warnings / CoverEffects, entered from
        //  ErgonPresenter.Objects2.cs before the phase-1 kinds; map space through MapSpace, map-px offsets, boxes turned with RotateLocal).
        //  Warnings (Research/ergon-extreme-20261211/p2/sec-A2-ai-normals.md §2):
        //   - atk9_tailattack Ready: ARC RING SIZE outer, 110 / inner, TIME o:time, POST 200, ROTATE rotate (kind 40)
        //   - the boss's ARC RING (A10 f4 / f14: 2000, 120 / 300, ROTATE -45 / +45) and BOX warnings (A10 f34, A11 f2 / f9 / f25, A12 f0)
        //     -- kinds 47 / 46; A10's CIRCLE 300 NO GAUGE is the phase-1 Warn kind 11
        //  Clips (Tools/ImportErgonP2Art.py, BASE ANIs only): moonslash Move (SlashClaw01Moon_01, SCALE), moonbottomexp Exp (MoonBoom_01 +
        //  MoonBoom_Bottom, SCALE), moonexp Start / Loop / Exp, the tail / stamp explosions MoonBoom_Back + MoonBoom_Bottom (AREA GENERATOR
        //  ArcRing: CREATE COUNT copies over the arc at SCALE ani_scale - 0.3 / the band's scale -- PROJECT RULE: spread evenly over the arc
        //  width at the band's mid radius; the engine's ArcRing placement is 미확인).
        //  Not drawn (미확인 / not imported): the body SUB ANI layers and cast / breath effects (AttackCast01Moon*, BreathMoon_22, MoonStamp*BodyFx,
        //  TailStompMoon_*), the BOTTOM-layer split (the bottom clips are drawn on the cover pass), moonexp's own warning (none found in
        //  the dump), colour tone FOA_RED (tone 0, the phase-1 rule).
        //  2026-12-12 stage 2 (the sun AI, RaidSimulation.ErgonP2Sun.cs): kinds 48-51 on the cover pass -- sunexp rings (each sunexp of
        //  RaidSimulation.ErgonSunExpAt: Basic / ExpReady2 / Exp2 composed stacks + their animation objects), sunslash (Move stack + the
        //  SlashClawCrackSun_00 trail every 25 ms, cut with the slash at 2000 ms: DESTROY WHEN PARENT DIE), and the sun acts' [CREATE ANIMATION
        //  OBJECT]s (TailSwingSun_Front / _Back / _Bottom, StampBomb01Sun_25 / _01, SunSomerSaultKick_Front / _00, AttackCast01SunLoop_00,
        //  Jump_01 / _04) as display rows with their [SCALE PERCENT] and [POS] z. Warnings: the phase-1 Warn / WarnRing kinds and WarnBox (46).
        //  Clips: Tools/ImportErgonP2Art.py + Tools/ImportErgonLayers.py --group p2 (full stacks, stored at scale 1). BOTTOM-layer clips are
        //  drawn on the cover pass (the stage-1 limit).
        internal sealed partial class ErgonPresenter
        {
            static bool IsErgonP2Kind(int k) => k >= ErgonP2ObjRules.First && k <= ErgonP2ObjRules.Last;

            // the warning pass (ErgonPresenter.Objects.cs Warnings -> DrawErgonWarning2): true = handled
            bool DrawErgonWarningP2(RaidSimulation sim, int i, int k, Vector2 at, float age, int dir, float x, float y)
            {
                float P(int n) => sim.ErgonObjP(i, n);

                switch (k)
                {
                    case ErgonP2ObjRules.MoonExp:
                        A.DrawMoonBoundary(sim, i, at, age);
                        return true;
                    case ErgonP2ObjRules.Tail: // ARC RING SIZE outer, 110 / inner, TIME o:time, POST 200, ROTATE rotate
                        A.DrawSimpleWarningArc(at, P(1), P(2), RaidSimulation.ErgonWorldAngle(P(3), dir), 110, age, P(0) / 1000f, .2f, 0, false);
                        return true;
                    case ErgonP2ObjRules.WarnArc: // (outer, angle, inner, time, post, rotate)
                        A.DrawSimpleWarningArc(at, P(0), P(2), RaidSimulation.ErgonWorldAngle(P(5), dir), P(1), age, P(3) / 1000f, P(4) / 1000f,
                            sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] == 1 ? 4 : 0, false); // Aux 1 = FOA_YELLOW (stage 4 E96 / E103)
                        return true;
                    case ErgonP2ObjRules.WarnBox: // (w, h, rotate, time, post): forward from the anchor along the facing, turned by rotate
                    {
                        // A11 T6 creates three simultaneous 2000 x 100 boxes. Their angles
                        // are in map pixels (±15°, 330 px at x=1300), not ellipse space.
                        if (sim.ErgonObjField(i, ErgonObjRules.Act) == ErgonP2Rules.ActA11 && P(3)==1240f)
                        {
                            if (P(2)==0) A.DrawErgonFork(at,dir,P(0),P(1),age,P(3)/1000f,P(4)/1000f);
                            return true;
                        }
                        float a = RaidSimulation.ErgonWorldAngle(P(2), dir) * Mathf.Deg2Rad, w = P(0);
                        float sx = Mathf.Cos(a) * w, sy = -ErgonRules.Rate * Mathf.Sin(a) * w;
                        ErgonBox(at, sx, sy, Mathf.Sqrt(sx * sx + sy * sy), P(1), age, P(3) / 1000f, P(4) / 1000f);
                        return true;
                    }
                }

                if (k >= ErgonP2ObjRules.MoonSphere && k <= ErgonP2ObjRules.Last)
                {
                    return DrawErgonWarningP2Main(sim, i, k, at, age); // 2026-12-12 stage 3 (ErgonPresenter.P2Mains.cs)
                }

                return IsErgonP2Kind(k); // the other phase-2 kinds have no warning
            }

            void DrawMoonFloor(RaidSimulation sim, int i, float ex)
            {
                float ms = sim.ErgonObjMs(i) + ex * 1000f;
                float start = sim.ErgonObjP(i, 0);
                if (ms < start) return;
                var at = ErScreen(sim.ErgonObjX(i), sim.ErgonObjY(i));
                int dir = sim.ErgonObjDir(i);
                float loopAt = start + ErgonP2ObjRules.MoonExpStartMs, impact = sim.ErgonMoonExpImpactMs(i);
                var tint = new Color(1, 1, 1, .65f);
                if (ms >= impact)
                    A.DrawEffect("ergon2_moonexp_bottom", (ms - impact) * .001f, at, 1f, dir, tint, false);
                else if (ms >= loopAt)
                    A.DrawEffect("ergon2_moonexp_loop", (ms - loopAt) * .001f, at, 1f, dir, tint, true);
                else
                    A.DrawEffect("ergon2_moonexp_start", (ms - start) * .001f, at, 1f, dir, tint, false);
            }

            // the cover pass (ErgonPresenter.Objects.cs CoverEffects -> DrawErgonCover2): true = handled
            bool DrawErgonCoverP2(RaidSimulation sim, int i, int k, float ms, float x, float y, int dir)
            {
                float P(int n) => sim.ErgonObjP(i, n);

                switch (k)
                {
                    case ErgonP2ObjRules.Tail:
                        if (ms >= P(0))
                        {
                            ErgonP2Booms(x, y, (P(1) + P(2)) * .25f, RaidSimulation.ErgonWorldAngle(P(3), dir), 110, (int)Mathf.Round(P(5)),
                                Mathf.Max(.1f, P(4) - .3f), (ms - P(0)) / 1000f, dir);
                        }

                        return true;
                    case ErgonP2ObjRules.Band: // five bands at 50 ms steps: SIZE 600 + 300 k / 300 + 300 k, SCALE .6 + .2 k, ROTATE r +-5, COUNT 2 + k
                        for (int b = 0; b < 5; b++)
                        {
                            float t = ms - 50 * b;

                            if (t >= 0)
                            {
                                float rot = 10 + P(0) + (b == 0 ? 0 : b % 2 == 1 ? 5 : -5);
                                ErgonP2Booms(x, y, (900 + 600 * b) * .25f, RaidSimulation.ErgonWorldAngle(rot, dir), 120, 2 + b, .6f + .2f * b, t / 1000f, dir);
                            }
                        }

                        return true;
                    case ErgonP2ObjRules.Slash:
                        A.DrawEffect("ergon2_moonslash", ms / 1000f, ErScreen(sim.ErgonP2MoverX(i, ms), y), P(1) > 0 ? P(1) : 1f, dir, Color.white, true);
                        return true;
                    case ErgonP2ObjRules.BottomExp:
                    {
                        var p = ErScreen(x, y);
                        float s = P(0) > 0 ? P(0) : 1f;
                        A.DrawEffect("ergon2_bottomexp_bottom", ms / 1000f, p, s, dir, Color.white, false);
                        A.DrawEffect("ergon2_bottomexp", ms / 1000f, p, s, dir, Color.white, false);
                        return true;
                    }
                    case ErgonP2ObjRules.MoonExp:
                    {
                        var p = ErScreen(x, y);
                        float exp = sim.ErgonMoonExpImpactMs(i);
                        if (ms >= exp)
                        {
                            // The burst is a cover effect. The telegraph and its
                            // bottom layer stay below actors, even in dense rows.
                            A.DrawEffect("ergon2_moonexp", (ms - exp) / 1000f, p, 1f, dir, new Color(1, 1, 1, .58f), false);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.SunRing:
                        DrawErgonSunRing(sim, i, ms, dir);
                        return true;
                    case ErgonP2ObjRules.SunSlash:
                    {
                        // sunslash Move (SlashClaw01Sun_01 + its 16 SUB ANIs, composed) at the 2000 px/s mover; CHECK TIME EX 25 REPEAT 60:
                        //  SlashClawCrackSun_00 (BOTTOM, MY DIRECTION, DESTROY WHEN PARENT DIE) where the slash was every 25 ms -> cut at the 2000 ms end
                        int cracks = Mathf.Min(ErgonP2SunRules.CrackCount, (int)(ms / ErgonP2SunRules.CrackMs) + 1);

                        for (int c = 0; c < cracks; c++)
                        {
                            float born = c * ErgonP2SunRules.CrackMs;
                            A.DrawEffect("ergon2_sunslash_crack", (ms - born) / 1000f, ErScreen(sim.ErgonP2MoverX(i, born), y), 1f, dir, Color.white, false);
                        }

                        // The attack fox and E100's outer slashes use a reduced scale in slot P1.
                        A.DrawEffect("ergon2_sunslash", ms / 1000f, ErScreen(sim.ErgonP2MoverX(i, ms), y), P(1) > 0f ? P(1) : 1f, dir, Color.white, true);
                        return true;
                    }
                    case ErgonP2ObjRules.SunFx:
                    {
                        // a sun act's [CREATE ANIMATION OBJECT] (RaidSimulation.ErgonP2Sun.cs ErgonP2SunFx): clip, [SCALE PERCENT], [POS] z
                        int c = Mathf.RoundToInt(P(0));

                        if (c >= 0 && c < ErgonP2SunFx.Clip.Length)
                        {
                            var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), P(2));
                            A.DrawEffect(ErgonP2SunFx.Clip[c], ms / 1000f, p, P(1) > 0 ? P(1) : 1f, dir, Color.white, c == ErgonP2SunFx.CastLoop);
                        }

                        return true;
                    }
                }

                if (k >= ErgonP2ObjRules.MoonSphere && k <= ErgonP2ObjRules.Last)
                {
                    return DrawErgonCoverP2Main(sim, i, k, ms, x, y, dir); // 2026-12-12 stage 3 (ErgonPresenter.P2Mains.cs)
                }

                return IsErgonP2Kind(k); // generators / warnings: nothing on the cover pass
            }

            // one sunexp ring (kind 49): every sunexp of RaidSimulation.ErgonSunExpAt through Basic (0..420, Sunboom_00 + SUB) -> ExpReady2
            //  (420..1420, ExpReady/Sunboom_Bottom + SUB, loop; + the ExpReady/Sunboom_Front animation object) -> Exp2 (1420.., Exp2/Sunboom_Front + SUB;
            //  + the Exp/Sunboom_Bottom animation object). No allocation.
            void DrawErgonSunRing(RaidSimulation sim, int i, float ms, int dir)
            {
                int n = Mathf.RoundToInt(sim.ErgonObjP(i, 0));

                for (int j = 0; j < n; j++)
                {
                    if (!sim.ErgonSunExpAt(i, j, out float ex, out float ey))
                    {
                        continue;
                    }

                    var p = ErScreen(ex, ey);

                    if (ms < ErgonP2SunRules.ReadyMs)
                    {
                        A.DrawEffect("ergon2_sunexp_basic", ms / 1000f, p, 1f, dir, Color.white, false);
                    }
                    else if (ms < ErgonP2SunRules.ExpMs)
                    {
                        float t = (ms - ErgonP2SunRules.ReadyMs) / 1000f;
                        A.DrawEffect("ergon2_sunexp_ready", t, p, 1f, dir, Color.white, true);
                        A.DrawEffect("ergon2_sunexp_ready_front", t, p, 1f, dir, Color.white, true);
                    }
                    else
                    {
                        float t = (ms - ErgonP2SunRules.ExpMs) / 1000f;
                        A.DrawEffect("ergon2_sunexp_exp_bottom", t, p, 1f, dir, Color.white, false);
                        A.DrawEffect("ergon2_sunexp_exp", t, p, 1f, dir, Color.white, false);
                    }
                }
            }

            // AREA GENERATOR ArcRing (MoonBoom_Back + MoonBoom_Bottom): `count` copies over `span` degrees around `centreDeg` at radius r (engine
            //  px, y x 0.29). No allocation (called per frame).
            void ErgonP2Booms(float x, float y, float r, float centreDeg, float span, int count, float scale, float t, int dir)
            {
                for (int n = 0; n < count; n++)
                {
                    float a = (centreDeg - span * .5f + span * (n + .5f) / Mathf.Max(1, count)) * Mathf.Deg2Rad;
                    var p = ErScreen(x + r * Mathf.Cos(a), y - ErgonRules.Rate * r * Mathf.Sin(a));
                    A.DrawEffect("ergon2_moonboom_bottom", t, p, scale, dir, Color.white, false);
                    A.DrawEffect("ergon2_moonboom_back", t, p, scale, dir, Color.white, false);
                }
            }
        }
    }
}
