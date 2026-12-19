using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 은자 에르곤 극 1페이즈 p1done -- the MP4 field objects of RaidSimulation.ErgonField.cs on the same presenter slots as
        //  ErgonPresenter.Objects*.cs (Warnings / CoverEffects, map space through MapSpace / ScreenAt, sizes in map px):
        //   - quakeoccupation (sim table ErgonOcc, not ErgonObj rows): each state's composed clip from Tools/ImportErgonLayers.py
        //     (Resources/Ergon/manifest_layers.json, "_full" ids, drawn with Color.white and 1 / entry.scale): Basic / Start / Loop / End /
        //     Disable / Enable = basic.act .. etc_4.act BASE ANIs with their SUB ANI / ALS layers; the burst (quakeexplosion, ExpTick)
        //     is its own 750 ms clip at the occupation.
        //   - quakedelete: its Basic clip (the falling stone, [POS] TARGET z 600 EASING is in the clip's frames).
        //   - quakesaferotation: filled green band, transformed from the same engine rectangle as ErgonInBand.
        //   - aircrashrock: Basic / Loop / Explosion / End clips by the row state (Cur, state clock Aux).
        //   - kinesissmallrock: Rise (the rock to (d cos a, z d sin a) over 200 ms), Loop (warning CIRCLE 100 TIME 1200 POST 200 at the spot),
        //     Back (back over 300 ms); the rise / rock explosions are the stage-2 RockBoom rows. PROJECT RULE: the offset is not mirrored by
        //     the row's direction (the act's RANDOM_ANGLE 55..145 already spans both sides).
        //   - moonstonebludger / quakeline manager / stoneline manager: dummy creators (their occupations and Line / Quake rows are drawn).
        internal sealed partial class ErgonPresenter
        {
            // the composed clip when imported, else nothing (the BASE-only manifest has no object clips for these)
            bool ErFull(string id, float sec, Vector2 at, int facing, bool loop, float alpha = 1f)
            {
                return A.DrawEffect(id, sec, at, A.NfK(id), facing, new Color(1, 1, 1, alpha), loop);
            }

            // p1check (2026-12-11): the draw layers of the data (dump/objects-annotated.txt). quakeoccupation.obj [layer] bottom: Basic / Start /
            //  Loop / Disable / Enable are floor pictures under every actor and NORMAL-layer object (players, the boss, the hidden gimmick
            //  monster, the pillars), so they are drawn in the ground band (GroundObjects, the Bakal BOTTOM-layer slot) -- p1done drew them in
            //  CoverEffects, over the actors. End.act ON SET: [CHANGE LAYER] NORMAL (its explosion motion is a NORMAL-layer picture: cover band)
            //  + [CREATE ANIMATION OBJECT] WarningAreaEnd_00.ani [DRAW LAYER] BOTTOM (the floor fading out, 380 ms: ground band).
            //  quakeexplosion.obj 109123394 [layer] normal: cover band. emblemfinder_extreme.obj [layer] bottom: its body at the marked
            //  player's feet is drawn in the ground band too (the green ARC warning stays in Warnings with the other SIMPLE WARNINGs).
            //  PROJECT RULE: End's WarningAreaEnd [POS] TARGET 0 0 0 = the occupation's own point (its target is not kept by the sim).
            public override void GroundObjects()
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon || sim.ErgonObj == null)
                {
                    return;
                }

                LoadArt();
                float ex = A.PresentationExtrapolation();
                IncomingObjects(sim, true, ex);
                if (sim.ErgonPhase3)
                {
                    P3Ground(sim, ex); // 2026-12-12 p3: BOTTOM / behind-the-actors pictures (ErgonPresenter.P3.cs); the map is DungeonMaps/ergon3
                    return;
                }
                DrawErgonOccupations(sim, ex, true);
                DrawErgonImpactLayer(sim, true);
                GiantGround(sim); // 2026-12-12 p2 giant: the ground-band pictures (ErgonPresenter.P2Giant.cs)

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (sim.ErgonObjKind(i) == ErgonObjRules.Finder)
                    {
                        DrawErgonFinderBody(sim, i);
                    }
                    else if (sim.ErgonObjKind(i) == ErgonP2ObjRules.MoonExp && !ErgonFailHides(sim, i, ErgonP2ObjRules.MoonExp, ex))
                    {
                        DrawMoonFloor(sim, i, ex);
                    }
                }
            }

            // floor = true: the BOTTOM-layer pictures (ground band); false: the NORMAL-layer ones (End's explosion, the quakeexplosion burst)
            void DrawErgonOccupations(RaidSimulation sim, float ex, bool floor)
            {
                if (sim.ErgonOcc == null)
                {
                    return;
                }

                for (int i = 0; i < ErgonOccRules.Cap; i++)
                {
                    int st = sim.ErgonOccState(i);

                    if (st == 0)
                    {
                        continue;
                    }

                    var at = ErScreen(sim.ErgonOccX(i), sim.ErgonOccY(i));
                    float s = sim.ErgonOccStateMs(i) / 1000f + ex;

                    if (floor)
                    {
                        switch (st)
                        {
                            case ErgonOccRules.Basic: ErFull("ergon_quakeocc_basic_full", s, at, 1, true); break;
                            case ErgonOccRules.Start: ErFull("ergon_quakeocc_start_full", s, at, 1, false); break;
                            case ErgonOccRules.Loop: ErFull("ergon_quakeocc_loop_full", s, at, 1, true); break;
                            case ErgonOccRules.End: ErFull("ergon_a_quakeoccupation_warningareaend_00_full", s, at, 1, false); break;
                            case ErgonOccRules.Disable: ErFull("ergon_quakeocc_disable_full", s, at, 1, false); break;
                            case ErgonOccRules.Enable: ErFull("ergon_quakeocc_enable_full", s, at, 1, false); break;
                        }

                        continue;
                    }

                    if (st == ErgonOccRules.End)
                    {
                        ErFull("ergon_quakeocc_end_full", s, at, 1, false);
                    }

                    float e = sim.ErgonOccExpMs(i);

                    if (e >= 0)
                    {
                        ErFull("ergon_quakeexpl_basic_full", e / 1000f + ex, at, 1, false);
                    }
                }
            }

            // PROJECT RULE: let the occupation fade reveal the whole cleared strip.
            // A single suggested point misrepresents the usable width as the wave recedes.
            bool DrawErgonWarning4(RaidSimulation sim, int i, int k, Vector2 at, float age, int dir, float x, float y)
            {
                switch (k)
                {
                    case ErgonObjRules.SafeRotation:
                    {
                        float degrees = sim.ErgonObjField(i, ErgonObjRules.Cur) / 100f;
                        var keep = GUI.matrix;
                        try
                        {
                            // Rotate in engine space first, then project Y. Rotating a flat
                            // 350px strip after projection changed its width with the angle.
                            GUI.matrix = keep * Matrix4x4.Translate(at)
                                * Matrix4x4.Scale(new Vector3(1, ErgonRules.Rate, 1))
                                * Matrix4x4.Rotate(Quaternion.Euler(0, 0, -degrees))
                                * Matrix4x4.Translate(-(Vector3)at);
                            Fill(new Rect(at.x - 1500, at.y - 200, 3000, 400), new Color(.05f, .95f, .57f, .22f));
                            A.DrawSimpleWarningBox(at, 3000, 400, age, Mathf.Max(.001f, sim.ErgonObjP(i, 0) / 1000f), .2f, 3, true);
                        }
                        finally { GUI.matrix = keep; }
                        return true;
                    }
                    case ErgonObjRules.Kinesis:
                        if (sim.ErgonObjField(i, ErgonObjRules.Cur) == 2)
                        {
                            A.DrawSimpleWarningCircle(at, 100, ErStateMs(sim, i) / 1000f, 1.2f, .2f, 0);
                        }

                        return true;
                    case ErgonObjRules.QuakeDelete:
                    case ErgonObjRules.Bludger:
                    case ErgonObjRules.QuakeLineMgr:
                    case ErgonObjRules.StoneLineMgr:
                    case ErgonObjRules.AirCrash:
                        return true;
                }

                return false;
            }

            bool DrawErgonCover4(RaidSimulation sim, int i, int k, float ms, float x, float y, int dir)
            {
                switch (k)
                {
                    case ErgonObjRules.QuakeDelete:
                        ErFull("ergon_quakedelete_basic_full", ms / 1000f, ErScreen(x, y), 1, false);
                        return true;
                    case ErgonObjRules.AirCrash:
                    {
                        int st = sim.ErgonObjField(i, ErgonObjRules.Cur);
                        float s = ErStateMs(sim, i) / 1000f;
                        string clip = st == ErgonObjRules.AcLoop ? "ergon_aircrash_loop_full"
                            : st == ErgonObjRules.AcExplosion ? "ergon_aircrash_explosion_full"
                            : st == ErgonObjRules.AcEnd ? "ergon_aircrash_end_full" : "ergon_aircrash_basic_full";
                        ErFull(clip, s, ErScreen(x, y), 1, st == ErgonObjRules.AcLoop);
                        return true;
                    }
                    case ErgonObjRules.Kinesis:
                    {
                        int st = sim.ErgonObjField(i, ErgonObjRules.Cur);
                        float sms = ErStateMs(sim, i), d = sim.ErgonObjP(i, 0), a = sim.ErgonObjP(i, 2) * Mathf.Deg2Rad;
                        float u = st == 1 ? Mathf.Clamp01(sms / 200f) : st == 2 ? 1f : st == 3 ? 1f - Mathf.Clamp01(sms / 300f) : 0f;

                        if (st == 0)
                        {
                            return true;
                        }

                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x + d * Mathf.Cos(a) * u, y), d * Mathf.Sin(a) * u);
                        string clip = st == 1 ? "ergon_kinesis_rise_full" : st == 2 ? "ergon_kinesis_loop_full" : "ergon_kinesis_back_full";
                        ErFull(clip, sms / 1000f, p, dir, st == 2);
                        return true;
                    }
                    case ErgonObjRules.Bludger:
                    case ErgonObjRules.SafeRotation:
                    case ErgonObjRules.QuakeLineMgr:
                    case ErgonObjRules.StoneLineMgr:
                        return true;
                }

                return false;
            }
        }
    }
}
