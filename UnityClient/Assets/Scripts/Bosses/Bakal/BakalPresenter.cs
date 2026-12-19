using ProjectDawn.Bosses;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Phase 5: Bakal (the Bakal raid's bosses: Bakal himself -- original body, AI warnings, passive objects, mains and mains rooms, the
        //  break-window particles -- and the three dragons of the king's road, 냉룡 스카사 / 광룡 히스마 / 사룡 스피라찌, with their rounds 19-24
        //  and variety actions). Nested in RaidDemoApp like EldirPresenter.
        //  Step 5e routes the slots here (this file forwards to the legacy RaidDemoApp.Bakal*.cs partials: same calls, same order).
        //  Not here (they stay in RaidDemoApp): the route / board / commander-buff / lock-on HUD and commands, the road (prelude) mob dungeon
        //  and its gate, the dragon camera and floor maps, the Bakal music / ambience / dragon cues, the uGUI Bakal HUD (UiBakal), the
        //  offline pattern review mode, the Hismar 광기 gauge beside the player, and the older encounter / phase-two / stomp cinematics.
        internal sealed partial class BakalPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;

            internal BakalPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }

            public override string Name
            {
                get
                {
                    return "Bakal";
                }
            }

            // 2026-11-20 the dragons' ground parts (SIMPLE WARNINGs, ice / crash objects) right on the room floor
            public override void RoomGround()
            {
                DrawSkasaGround();
            }

            // 2026-12-07 BOTTOM-layer passive objects (fire sea / fire floors / fever fields) under the actors
            public override void GroundObjects()
            {
                DrawBakalObjectsFloor();
            }

            // 2026-12-07 NORMAL-layer flames of the fire floors, y-sorted with the actors
            public override void BeginActors()
            {
                BeginBakalEmbers();
            }

            public override void ActorsTo(float floorY)
            {
                DrawBakalEmbersTo(floorY);
            }

            // the dragon in its boss room replaces the main boss actor
            public override bool BossActor()
            {
                return DrawSkasaBoss();
            }

            // 2026-11-30 original action ANIs, then the older pattern bodies
            public override bool MainBody(Vector2 at)
            {
                return DrawBakalOriginalBody(at) || DrawBakalPatternBody(at);
            }

            // 2026-12-03 break-window damage-up particles
            public override void BossStatus()
            {
                DrawBakalDamageUp();
            }

            // round 22: the dragon grab's [ROTATE] tilt
            public override void PlayerPose(int playerId, Vector2 foot)
            {
                G22GrabTilt(playerId, foot);
            }

            // 2026-11-30 original summonmeteotarget / summonmeteo (the caller checks !sim.IsNabel)
            public override bool MeteorZone(AttackZone zone, Vector2 at)
            {
                return DrawBakalOriginalMeteor(zone, at);
            }

            public override bool PatternZone(AttackZone zone)
            {
                return DrawBakalVfxDetails(zone) || DrawBakalPatternEffect(zone);
            }

            // 2026-11-20 the dragons' explosions / fronts
            public override void PatternOver()
            {
                DrawSkasaOver();
            }

            // 2026-11-30 original action SIMPLE WARNINGs, then the passive objects (NORMAL / COVER layers) at the effect rate
            public override void Warnings()
            {
                DrawBakalAiWarnings();
                using (A.FxSlow())
                {
                    DrawBakalObjects();
                }
            }

            // 2026-12-01 mains HUD (fever race record / goal)
            public override void PatternHud()
            {
                DrawBakalMainHud();
            }
        }
    }
}
