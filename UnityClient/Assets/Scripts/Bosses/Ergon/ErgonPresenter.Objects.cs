using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 은자 에르곤 극 1페이즈 stage 1 -- the passive objects of RaidSimulation.ErgonObj (RaidSimulation.ErgonObjects.cs) on the
        //  presenter's slots (Docs/architecture/client-skeleton-20261204.md 결정 4):
        //   - Warnings: each object's own [CREATE SIMPLE WARNING] (sec-A §P: RING / ARC RING / BOX / CIRCLE with its TIME / POST) through the
        //     shared original-layer helpers (Raid/Warnings/RaidDemoApp.SimpleWarning.cs) in map space (ScreenAt + MapSpace, sizes = the ARG
        //     diameters in map px, angles = the engine circle-space angles on the 0.29-deep sheet, worldDepth false; boxes turned with
        //     RotateLocal by the engine's circleToEllipseAngle). Colour tones (FOA_RED / ERGON_RED / VIOLET) are 미확인 (sec-A #10): tone 0.
        //   - CoverEffects: the objects' BASE ANIs imported by Tools/ImportErgonArt.py (clone OnePiece_Under / Sting, wildcannon Loop,
        //     airsmallrock Energy012 / Direct). Objects without an imported ANI show only their warning. Stage 2: the small rock explosion is its
        //  own RockBoom object (drawn its whole 970 ms by ErgonPresenter.Objects2.cs, with the other stage-2 objects).
        //   - Zone: the sim's targeted Ergon hit zones (DragonHit, tag "Ergon*") are claimed so the generic zone art is not drawn.
        internal sealed partial class ErgonPresenter
        {
            public override bool Zone(AttackZone zone)
            {
                return A.sim != null && A.sim.IsErgon && zone.Tag != null && zone.Tag.StartsWith("Ergon", System.StringComparison.Ordinal);
            }

            Vector2 ErScreen(float mapX, float mapY) => A.ScreenAt(RaidSimulation.ErgonAt(mapX, mapY), 0);

            // refvideo 2026-12-12 (Research/ergon-extreme-20261211/refvideo/REFCOMPARE.md R2): [MAP EDGE CLIPPING Y POS] c:Warrning_Clipping_Pos
            //  (.mob create var 100) is on 88 of the 94 Ergon SIMPLE WARNINGs (13 / 14 boss acts, 75 / 80 objects); the reference (8:44,
            //  refcompare/r2-mp4-1-lines-*.png) shows the MP4_1 lines cut at one horizontal line just under the shore. Read as: not drawn above
            //  the screen line of map y = 100 (the walkable top is map y 113). Of the six warnings without the tag only attack_normal_4's
            //  CIRCLE 1201 is drawn here (ErgonWarn size 1201, unique): it stays uncut (quakedelete BOX / chasingmolequake BOX draw no warning).
            const float ErgonWarnClipMapY = 100f;

            // refvideo fill (2026-12-12) QA only, through the presenter QA hooks (--capture-anima-states; release: BossQaHooks.None): the first two
            //  warning rows of every kind are captured at fixed ages, so the fill growth can be laid next to the reference frame sequences
            //  (refcompare/fill/). One capture per frame; a missed age is taken on the next frame (the file name carries the real age).
            static readonly float[] ErgonWarnSeqAges = { .05f, .3f, .6f, .9f, 1.2f, 1.5f, 1.8f, 2.2f, 2.6f, 3.0f };
            int[] erSeqSpawn, erSeqNext;
            readonly int[] erSeqKindCount = new int[64];
            int erSeqFrame = -1;

            void ErgonWarnSeqCapture(RaidSimulation sim, int i, int k, float age)
            {
                if (!Qa.StateCaptures || k < 0 || k >= erSeqKindCount.Length)
                {
                    return;
                }

                if (erSeqSpawn == null)
                {
                    erSeqSpawn = new int[ErgonObjRules.Cap];
                    erSeqNext = new int[ErgonObjRules.Cap];

                    for (int j = 0; j < erSeqSpawn.Length; j++)
                    {
                        erSeqSpawn[j] = int.MinValue;
                    }
                }

                int spawn = sim.TickIndex - (int)(sim.ErgonObjMs(i) * 60f / 1000f);

                if (Mathf.Abs(spawn - erSeqSpawn[i]) > 2)
                {
                    erSeqSpawn[i] = spawn;
                    erSeqNext[i] = erSeqKindCount[k] < 2 ? 0 : ErgonWarnSeqAges.Length;
                    erSeqKindCount[k]++;
                }

                int n = erSeqNext[i];

                if (n >= ErgonWarnSeqAges.Length || age < ErgonWarnSeqAges[n] || erSeqFrame == Time.frameCount)
                {
                    return;
                }

                erSeqFrame = Time.frameCount;
                erSeqNext[i] = n + 1;
                Qa.Capture("warnseq-k" + k + "-t" + spawn + "-a" + ((int)(age * 1000f)).ToString("00000") + ".png");
            }

            public override void Warnings()
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon || sim.ErgonObj == null)
                {
                    return;
                }

                float ex = A.PresentationExtrapolation();
                float clipY = GUI.matrix.MultiplyPoint3x4(ErScreen(ErgonRules.MapXCenter, sim.ErgonPhase3 ? 60f : ErgonWarnClipMapY)).y;

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);

                    if (k == 0)
                    {
                        continue;
                    }

                    float x = sim.ErgonObjX(i), y = sim.ErgonObjY(i), age = sim.ErgonObjMs(i) / 1000f + ex;
                    int dir = sim.ErgonObjDir(i);

                    if ((k == ErgonObjRules.Warn || k == ErgonObjRules.WarnRing || k == ErgonP2ObjRules.WarnArc) && (sim.ErgonObjField(i, ErgonObjRules.Flags) & ErgonObjRules.FlagFollowBoss) != 0)
                    {
                        var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                        x = b.x;
                        y = b.y;
                    }

                    var at = ErScreen(x, y);
                    var saved = A.MapSpace(at);
                    // P2 attack_10, atk27_sunball and atk28_tornado omit MAP EDGE CLIPPING Y POS.
                    bool clip = k != ErgonP2ObjRules.SunBall0 && k != ErgonP2ObjRules.Tornado
                        && !(k == ErgonObjRules.Warn && (sim.ErgonObjField(i, ErgonObjRules.Flags) & ErgonObjRules.FlagNoClip) != 0);

                    if (clip)
                    {
                        A.SwClip(clipY);
                    }

                    try
                    {
                        A.SwRedTone(true); // refvideo fill 2026-12-12: FOA_RED look (RaidDemoApp.SimpleWarning.cs SwToneFoa, PROJECT RULE)
                        DrawErgonWarning(sim, i, k, at, age, dir, x, y);
                        ErgonWarnSeqCapture(sim, i, k, age);
                    }
                    finally
                    {
                        A.SwRedTone(false);
                        A.SwClipEnd();
                        GUI.matrix = saved;
                    }
                }
            }

            void DrawErgonWarning(RaidSimulation sim, int i, int k, Vector2 at, float age, int dir, float x, float y)
            {
                float P(int n) => sim.ErgonObjP(i, n);

                if (k >= ErgonGiantObj.First && k <= ErgonGiantObj.Last)
                {
                    GiantWarning(sim, i, k, at, age); // 2026-12-12 p2 giant (ErgonPresenter.P2Giant.cs)
                    return;
                }
                if (k >= ErgonField.Claw && k <= ErgonField.Last)
                {
                    LateWarning(sim, i, k, at, age);
                    return;
                }
                if (DrawErgonWarning2(sim, i, k, at, age, dir, x, y))
                {
                    return; // stage-2 kinds / quake types 0 and 6 / clone actions 1, 2, 5 (ErgonPresenter.Objects2.cs)
                }

                switch (k)
                {
                    case ErgonObjRules.Warn: // SIMPLE WARNING CIRCLE SIZE TIME POST
                        A.DrawSimpleWarningCircle(at, P(0), age, Mathf.Max(.001f, P(1) / 1000f), P(2) / 1000f, 0,
                            (sim.ErgonObjField(i, ErgonObjRules.Flags) & ErgonObjRules.FlagNoGauge) != 0);
                        break;
                    case ErgonObjRules.Ring: // is_warning 1: RING SIZE outer, inner TIME delay POST 200
                        if (P(3) >= 1)
                        {
                            if (P(1) <= 0)
                            {
                                A.DrawSimpleWarningCircle(at, P(0), age, P(2) / 1000f, .2f, 0);
                            }
                            else
                            {
                                A.DrawSimpleWarningRing(at, P(0), P(1), age, P(2) / 1000f, .2f, 0);
                            }
                        }

                        break;
                    case ErgonObjRules.Arc: // ARC RING SIZE outer angle, inner, ROTATE rotate, TIME delay POST 200
                        A.DrawSimpleWarningArc(at, P(0), P(1), RaidSimulation.ErgonWorldAngle(P(2), dir), P(3), age, P(4) / 1000f, .2f, 0, false);
                        break;
                    case ErgonObjRules.ArcTarget: // follows its player for 1200 ms (the sim's Aux), TIME delay POST 200
                        A.DrawSimpleWarningArc(at, P(0), P(1), sim.ErgonObjField(i, ErgonObjRules.Aux) / 100f, P(2), age, P(3) / 1000f, .2f, 0, false);
                        break;
                    case ErgonObjRules.ArcRing:
                    {
                        // The row lives through the sweep. Cap only the charge clock;
                        // the last 200 ms of the wind-up are not the end of danger.
                        sim.ErgonArcRingWarning(i, out float heading, out float span);
                        float time = P(4) * .001f, clock = Mathf.Min(age, time);
                        float inner = P(7) >= 1 ? 0 : P(0);
                        if (span < 360f)
                            A.DrawSimpleWarningArc(at, P(1), inner, heading, span, clock, time, 0, 0, false);
                        else if (inner <= 0)
                            A.DrawSimpleWarningCircle(at, P(1), clock, time, 0, 0);
                        else
                            A.DrawSimpleWarningRing(at, P(1), inner, clock, time, 0, 0);
                        break;
                    }
                    case ErgonObjRules.Line: // BOX (distance's ellipse length) x distance_y, TIME delay POST 400, ROTATE circleToEllipseAngle
                    {
                        float a = RaidSimulation.ErgonWorldAngle(P(2), dir) * Mathf.Deg2Rad, dist = P(0);
                        float sx = Mathf.Cos(a) * dist, sy = -ErgonRules.Rate * Mathf.Sin(a) * dist, len = Mathf.Sqrt(sx * sx + sy * sy);
                        ErgonBox(at, sx, sy, len, P(1) * (P(6) > 0 ? P(6) : 1f), age, P(3) / 1000f, .4f);
                        break;
                    }
                    case ErgonObjRules.Cannon: // BOX 2000 x 80 TIME 2000 POST 950 ROTATE angle (toward the aim point)
                    {
                        float dx = P(2) - x, dy = P(3) - y, l = Mathf.Max(.001f, Mathf.Sqrt(dx * dx + dy * dy));
                        ErgonBox(at, dx / l * 2000, dy / l * 2000, 2000, 80, age, 2f, .95f);
                        break;
                    }
                    case ErgonObjRules.AirRock: // Basic: CIRCLE 120 TIME 1000 POST 200 NO GAUGE
                        A.DrawSimpleWarningCircle(at, 120, age, 1f, .2f, 0, true);
                        break;
                    case ErgonObjRules.Quake: // 3_XRing: RING SIZE radius x 2 TIME 1 POST 99999 (8_TripleRing NO GAUGE BG 10)
                        A.DrawSimpleWarningCircle(at, P(1) * 2, age, .001f, 99999f, 0, true);
                        break;
                    case ErgonObjRules.Shower:
                        // The last live annulus outlasts the initial warning by 500 ms.
                        double elapsed = (sim.TickIndex - sim.ErgonObjField(i, ErgonObjRules.Born)) * (1000.0 / 60.0) - P(2);
                        if (RaidSimulation.ErgonShowerRange(elapsed, P(5) >= 1, P(0), P(1), out float low, out float high))
                        {
                            if (low > 0) A.DrawSimpleWarningRing(at, high, low, 1f, 1f, 1f, 0);
                            else A.DrawSimpleWarningCircleAt(at, high, 1f, 1f, 1f, 0);
                        }
                        else if (elapsed < 0 && P(3) >= 1)
                        {
                            if (P(1) <= 0)
                            {
                                A.DrawSimpleWarningCircle(at, P(0), age, P(2) / 1000f, .2f, 0);
                            }
                            else
                            {
                                A.DrawSimpleWarningRing(at, P(0), P(1), age, P(2) / 1000f, .2f, 0);
                            }
                        }

                        break;
                }
            }

            // a box from `at` along the map-px vector (sx, sy): its centre half way, turned to that vector on screen (RotateLocal)
            void ErgonBox(Vector2 at, float sx, float sy, float len, float wide, float age, float time, float post)
            {
                var c = at + new Vector2(sx * .5f, sy * .5f);
                float deg = Mathf.Atan2(sy, sx) * Mathf.Rad2Deg; // GUI y points down, the map px y too
                var keep = GUI.matrix;
                RotateLocal(deg, c);
                A.DrawSimpleWarningBox(c, len, wide, age, time, post, 0);
                GUI.matrix = keep;
            }

            public override void CoverEffects()
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon || sim.ErgonObj == null)
                {
                    return;
                }

                LoadArt();
                float ex = A.PresentationExtrapolation();
                IncomingObjects(sim, false, ex);
                var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                if (sim.ErgonToFinal || sim.ErgonFinalIntro)
                {
                    float opacity = sim.ErgonGiantLast ? (sim.ErgonActionSeconds + ex) * 2f : sim.ErgonToFinal ? sim.ErgonActionSeconds + ex - .64f
                        : (RaidSimulation.ErgonFinalWalkMs - sim.ErgonFinalMs) * .001f / .55f;
                    // Preserve the outgoing picture for the snapshot. Let the live intro fade up underneath it.
                    if (sim.ErgonToFinal) opacity = Mathf.Clamp01(opacity) * .2f;
                    if (opacity > 0f)
                        Fill(new Rect(-20000f, -20000f, 40000f, 40000f), new Color(0f, 0f, 0f, Mathf.Clamp01(opacity)));
                }
                if (sim.ErgonPhase3) { P3Cover(sim, ex); return; } // 2026-12-12 p3 (ErgonPresenter.P3.cs)
                if (sim.ErgonGiant)
                {
                    GiantCover(sim); // 2026-12-12 p2 giant: the cover-band pictures + FLASHes (ErgonPresenter.P2Giant.cs)
                    return;
                }
                if (sim.ErgonPhase2 && !sim.ErgonGiant && A.net != null) DrawMiddleAuras(sim, ex);
                DrawErgonFailScreen(sim, ex); // 2026-12-12 p2 stage 4: the punishment black + the COVER-layer body (ErgonPresenter.P2Mains2.cs)
                DrawErgonOccupations(sim, ex, false); // p1check: only the NORMAL-layer parts here; the BOTTOM-layer field is in GroundObjects (ErgonPresenter.Field.cs)

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);
                    float ms = sim.ErgonObjMs(i) + ex * 1000f, x = sim.ErgonObjX(i), y = sim.ErgonObjY(i);
                    int dir = sim.ErgonObjDir(i);

                    if (k != 0 && ErgonFailHides(sim, i, k, ex))
                    {
                        continue; // 2026-12-12 p2 stage 4: under the punishment black (ErgonPresenter.P2Mains2.cs)
                    }

                    if (k != 0 && DrawErgonCover2(sim, i, k, ms, x, y, dir))
                    {
                        continue; // ErgonPresenter.Objects2.cs
                    }

                    switch (k)
                    {
                        case ErgonObjRules.Clone:
                            if ((int)sim.ErgonObjP(i, 0) == 8)
                            { // GroundArcRing: INTERP f1-4 (60 -> 1040) 500 px toward clone_angle, ACCEL (the sim's PROJECT RULE centre)
                                float a = sim.ErgonObjP(i, 1) * Mathf.Deg2Rad, u = Mathf.Clamp01((ms - 60f) / 980f);
                                u = 2 * u - u * u;
                                A.DrawEffect("ergon_clone_onepiece_under", ms / 1000f, ErScreen(x + 500 * u * Mathf.Cos(a), y - 500 * u * ErgonRules.Rate * Mathf.Sin(a)),
                                    1f, dir, Color.white, false);
                            }
                            else
                            { // Sting_0: INTERP f6-15 (360 -> 1500) OFFSET 1500 QUINT, USE MY DIRECTION BASE
                                float u = Mathf.Clamp01((ms - 360f) / 1140f);
                                u = 1 - Mathf.Pow(1 - u, 5);
                                A.DrawEffect("ergon_clone_sting", ms / 1000f, ErScreen(x + dir * 1500 * u, y), 1f, dir, Color.white, false);
                            }

                            break;
                        case ErgonObjRules.Cannon:
                            if (ms >= 2200)
                            {
                                var p = RaidSimulation.ErgonCannonAt(x, y, sim.ErgonObjP(i, 2), sim.ErgonObjP(i, 3), ms);
                                A.DrawEffect("ergon_cannon_loop", (ms - 2200) / 1000f, ErScreen(p.x, p.y), 1f, dir, Color.white, true);
                            }

                            break;
                        case ErgonObjRules.AirRock:
                            if (ms < 1120)
                            {
                                A.DrawEffect("ergon_rock_energy", ms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                            }
                            else if (ms < 1560)
                            {
                                A.DrawEffect("ergon_rock_direct", (ms - 1120) / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                            }

                            break;
                    }
                }
            }
        }
    }
}
