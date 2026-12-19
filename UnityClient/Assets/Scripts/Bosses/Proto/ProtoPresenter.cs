using ProjectDawn.Bosses;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Phase 5j: the prototype (선각자 엘디르, Eldir phase 2 = Nabel stage 1 phase 2): Normal_Slash 0-2, Dash_Attack, Spinning,
        //  Crack_Field, Dril_Drop, Laser_Surge, Infinity_Slash, Overload, Sword_Dance and the mains Frenzy / Tower_Calling. Nested in
        //  RaidDemoApp like the other presenters.
        //  Slots: GroundEffects / CoverEffects (registered after Eldir and before Anima: the legacy order Eldir -> prototype -> Anima 2),
        //  Zone (after Eldir's, as before). Through ProtoView (counted seams): the body in the Nabel chain (NabelPresenter.Raid.cs: it
        //  must stay before Eldir's BossBody) and the four pattern HUD bits in the Nabel element HUD (RaidDemoApp.NabelElementHud.cs).
        //  Not here: the clip helpers PnsLen / PnsOnce / PnsTurned / PnsAge / PnsLife (RaidDemoApp.ProtoShared.cs; Anima phase 2 uses
        //  them) and the QA modes (FrenzyQa, QaTowerAttack).
        internal sealed partial class ProtoPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;

            internal ProtoPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }

            public override string Name
            {
                get
                {
                    return "Proto";
                }
            }

            // v194.. the prototype's BOTTOM layers (and the client-state resets outside its phase)
            public override void GroundEffects()
            {
                DrawProtoNsGround();
            }

            // v194.. its COVER layers
            public override void CoverEffects()
            {
                DrawProtoNsCover();
            }

            // v194 Normal_Slash and the other groups: clock and hits, drawn by their own passes (the caller checks IsNabel / !FromPlayer)
            public override bool Zone(AttackZone zone)
            {
                return ProtoNsZone(zone);
            }
        }
    }
}
