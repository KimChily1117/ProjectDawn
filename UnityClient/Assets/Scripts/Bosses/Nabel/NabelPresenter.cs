using ProjectDawn.Bosses;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Phase 5i: Nabel and the Nabel raid's draw dispatch (the body chain over the stages -- Anima / Eldir / the prototype / Nabel --,
        //  the floors above the map pictures, the zone warnings, the objectives and the world overlay), Nabel's phase-1 / phase-2 bodies,
        //  the fire / heat / water / snow mains, the weather, buildings, clear spheres and QTE, banish rooms, the parrying checker and the
        //  two incoming stacks. Nested in RaidDemoApp like the other presenters.
        //  Slots: RaidEffects (the NabelEffects cover section). The rest is reached from the legacy code through NabelView (counted seams,
        //  Docs/architecture/client-skeleton-20261204.md): the boss actor, zone and floor dispatch, the overlay / HUD calls, the side-map
        //  Nabel in the actor loop, the camera zoom / focus of the incoming stacks, the preload and the cinematic body prepare.
        //  Not here (they stay in RaidDemoApp): the input latches and raid art loader, the fire-import effect helpers (NfDraw ...: shared by
        //  every boss and the jobs, RaidDemoApp.NabelShared.cs), the QA / review bots (RaidDemoApp.NabelBots.cs), the board, field, town,
        //  corridor, rewards, notices, coop / guard / element HUDs, audio, cinematics and the QA modes (RaidDemoApp.Nabel*.cs).
        internal sealed partial class NabelPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;

            internal NabelPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }

            public override string Name
            {
                get
                {
                    return "Nabel";
                }
            }

            // the legacy NabelEffects cover section of DrawGame, same calls and effect-rate scopes
            public override void RaidEffects()
            {
                using (A.FxSlow())
                {
                    DrawNabelFireFx(); // v75 Nabel phase-2 source effects
                    DrawNabelSecondIncomingOver(); // 2026-12-07 incoming_second COVER layer (NabelPresenter.IncomingSecond.cs)
                    DrawNabelP1Spears(); // v107 Nabel phase-1 falling spears
                    DrawNabelFireMain2Over(); // v90 Fire_Main_2 objects
                    DrawNabelFireMain0Over(); // v91 Fire_Main_0 objects
                }
                DrawNabelParryUs(); // v92 parrying checker + parry-success burst
                using (A.FxSlow())
                {
                    DrawNabelBanOver(); // v94 banish rooms: side-map objects, barrier, gauge
                    DrawNabelClearSpheres(); // v95 clear spheres, their bursts, clearend hits
                }
            }
        }
    }
}
