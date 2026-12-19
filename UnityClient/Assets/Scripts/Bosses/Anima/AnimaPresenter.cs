using ProjectDawn.Bosses;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Phase 5h: Anima (the Nabel raid's stage 0 boss: source body / state clips, phase-1 cube / path / find / survive / screen / split
        //  patterns, phase-2 low / attack-safe / normal-kick patterns, the source slash timeline, the player shields). Nested in RaidDemoApp
        //  like EldirPresenter / BakalPresenter.
        //  Slots: GroundEffects / CoverEffects (phase 2), PlayerShields, WarningsOver. The Nabel raid's body chain, zone dispatch, objectives
        //  and the stage-0 -> 1 cinematic (RaidDemoApp.Nabel*.cs) still call the Anima parts through AnimaView (counted seams, see
        //  Docs/architecture/client-skeleton-20261204.md).
        //  Not here (they stay in RaidDemoApp.AnimaShared.cs): the source clip player (AnimaClip / DrawAnimaSlashLayer, used by Nabel,
        //  Eldir, Bakal, the prototype, Muse and the job effects), the grab lift (DrawPlayer), the zone tag test, the QA switch, and the
        //  Anima QA modes (RaidDemoApp.AnimaFirstQa.cs, AnimaSplitQa.cs).
        internal sealed partial class AnimaPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;

            internal AnimaPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }

            public override string Name
            {
                get
                {
                    return "Anima";
                }
            }

            // v214 phase 2 opening / low 0-2 ground parts (A2Phase: Nabel stage 0 phase 2; the prototype's are stage 1, so never both)
            public override void GroundEffects()
            {
                DrawAnima2Ground();
            }

            // v214 phase 2 cover parts (same gate)
            public override void CoverEffects()
            {
                DrawAnima2Cover();
            }

            // v133c the shields wrap the body: back layer behind the player, front layer over it
            public override void PlayerShields(PlayerState player, bool front)
            {
                DrawAnimaBodyShields(player, front);
            }

            // v131 cube change flashes / recall bursts that outlive their zones, then the source slashes (legacy DrawGame Warnings lines)
            public override void WarningsOver()
            {
                if (A.sim.IsNabel)
                {
                    using (A.FxSlow())
                    {
                        DrawAnimaLowLinger();
                    }
                }

                if (A.sim.IsNabel)
                {
                    foreach (var zone in A.sim.Zones)
                    {
                        if (!zone.FromPlayer && zone.RoomId == A.ViewedRoom && zone.Tag == AnimaSlashRules.Tag)
                        {
                            using (A.FxSlow())
                            {
                                DrawAnimaSourceSlash(zone);
                            }
                        }
                    }
                }
            }
        }
    }
}
