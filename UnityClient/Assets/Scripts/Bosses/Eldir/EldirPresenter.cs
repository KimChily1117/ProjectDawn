using ProjectDawn.Bosses;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Phase 5: Eldir (engraved Eldir, Nabel raid stage 1, boss phase 1). The prototype (phase 2) is its own presenter later.
        //  Nested in RaidDemoApp so the moved code still reaches the legacy helpers it shares with the other bosses (DrawEffect, ScreenPoint,
        //  the SIMPLE WARNING painters, MapSpace, AnimaClip, ...) through A; it lifts out of RaidDemoApp once those become services.
        //  Step 5b routed the slots here; step 5c moved the bodies from RaidDemoApp.Eldir*.cs into EldirPresenter.*.cs (same code; members of
        //  RaidDemoApp are reached as A.x, QA captures through Qa). Helpers other bosses / jobs call stayed in RaidDemoApp.EldirShared.cs.
        internal sealed partial class EldirPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;

            internal EldirPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }

            public override string Name
            {
                get
                {
                    return "Eldir";
                }
            }

            // v133b Scan_Survival shockfield floor + ring (EldirPresenter.Numbers.cs)
            public override void GroundFloor()
            {
                DrawEldirScanFloor();
            }

            // v135 structures' BOTTOM parts and SIMPLE WARNINGs, v186 drone laser, v190 drone missile, v192 drone arc
            public override void GroundEffects()
            {
                DrawEldirBuildGround();
                DrawEldirLaserGround();
                DrawEldirMissileGround();
                DrawEldirArcGround();
            }

            // v135 structure bodies sorted with the actors
            public override void BeginActors()
            {
                BeginEldirBuildActors();
            }

            public override void ActorsTo(float floorY)
            {
                DrawEldirBuildActorsTo(floorY);
            }

            // v183.. the attack actions' own BASE ANIs
            public override bool BossBody(Vector2 at)
            {
                return DrawEldirAttackBody(at);
            }

            // Eldir's zones (tags Eldir* and NabelEldir*): disjoint from every other zone handler of the Nabel warning dispatch, and every test
            //  below returns false without side effects for other tags, so running them before the prototype / Anima checks draws the same.
            public override bool Zone(AttackZone z)
            {
                if (EldirLaserZone(z))
                {
                    return true;          // v186 D_L: drawn by its own passes
                }

                if (EldirMissileZone(z))
                {
                    return true;        // v190 D_M
                }

                if (EldirArcZone(z))
                {
                    return true;            // v192 D_A
                }

                if (EldirPopZone(z))
                {
                    return true;            // v185 Pop_Up: drawn by its own cover pass
                }

                if (DrawEldirPulseZone(z))
                {
                    return true;      // v184 Build_Up: sphere falls and pulse explosions
                }

                if (DrawEldirNormalZone(z))
                {
                    return true;     // v183 Eldir phase-1 source normal attacks (EldirPresenter.Normal.cs)
                }

                if (z.Tag == "NabelEldirFieldWarn")
                {
                    if (z.Age < z.Telegraph + .2f)
                    {
                        A.DrawSimpleWarningRing(A.ScreenPoint(z.Center), 3000, 1000, A.WarningFrameAge(z), z.Telegraph, .2f, 0);
                    }

                    return true;
                } // v133 shockfield RING 3000 / 1000, 1500 ms
                if (z.Tag == "NabelEldirShock" || z.Tag == "NabelEldirNumberSnipe")
                {
                    return true;
                }

                if (z.Tag == "NabelEldirArc"
                    || z.Tag == "NabelEldirRadial"
                    || z.Tag == "NabelEldirHammer"
                    || z.Tag == "NabelEldirHammerRing")
                {
                    return true; // v135 structure hits: the art is the structures' own
                }

                return false;
            }

            // v135 the rest of the bodies, then COVER parts
            public override void CoverEffects()
            {
                DrawEldirBuildCover();
                DrawEldirLaserCover();
                DrawEldirMissileCover();
                DrawEldirArcCover();
                DrawEldirPopCover();
            }

            // v133 Scan_Survival walls / digits
            public override bool Objective(NabelObjective o)
            {
                return DrawEldirNumberObjective(o);
            }

            // v133 Scan_Survival value + screen gauge, SuperGun screen warning
            public override void ObjectiveHud()
            {
                DrawEldirNumberHud();
            }
        }
    }
}
