using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 transition: which source-size phase-change clips (Tools/ImportErgonHd.py, Effects/RaidDemoApp.HdClipPages.cs) the Ergon raid
        //  will draw soon, read from the sim only. Pages stay resident while wanted (and HdKeepSeconds after), so each set is held only around its
        //  own window. PROJECT RULE (look-ahead windows are ours -- the original has no streaming):
        //   - E155 giant last + 3pchangeobject BackGround: from the giant mechanic / phase-2 HP <= 20 % until BackGround ends (arrival 550 + 5940 ms)
        //   - phase-3 arrival pictures (E21 / E22 / incomming objects): from arrival 4000 ms until the intro ends (E22 f31)
        //   - phase-2 arrival E121: from Last_PhaseShift until E121 has run
        static readonly string[] ErgonHdArrival3 =
        {
            "ergon3_incoming_11", "ergon3_incoming_bottom", "ergon3_smoke_start", "ergon3_smoke_loop", "ergon3_incomingspatialwave_00"
        };

        void ErgonHdLookAhead()
        {
            ErgonD2DStill(); // 2026-12-12 transition: phase 1 -> 2 dungeon-to-dungeon still (Bosses/Ergon/RaidDemoApp.ErgonD2DStill.cs)

            if (!HdClipsOn || sim == null || !sim.IsErgon || sim.Mode != EncounterMode.Fighting)
            {
                return;
            }

            bool p2Low = sim.ErgonPhase2 && sim.Boss.MaxHp > 0 && sim.Boss.Hp * 5L <= (long)sim.Boss.MaxHp;
            int arrive = sim.ErgonFinalMs; // -1 outside phase 3

            if (sim.ErgonGiant || sim.ErgonGiantLast || sim.ErgonToFinal || p2Low)
            {
                WantHdClip("ergon2_etc_155_full");
                WantHdClip("ergon3_change_background");
            }

            if (arrive >= 0 && arrive < RaidSimulation.ErgonFinalWalkMs + 5940)
            {
                WantHdClip("ergon3_change_background");
            }

            if (arrive >= 4000 && sim.ErgonFinalIntro)
            {
                foreach (var id in ErgonHdArrival3)
                {
                    WantHdClip(id);
                }
            }

            if (sim.ErgonShifting && !sim.ErgonToFinal || sim.ErgonPhase2 && sim.ErgonP2Count(ErgonP2Rules.PIncoming) == 0)
            {
                WantHdClip("ergon2_etc_121_full");
            }
        }
    }
}
