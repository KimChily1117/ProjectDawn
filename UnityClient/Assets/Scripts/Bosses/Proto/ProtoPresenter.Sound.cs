namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        {
            // 2026-12-12 sound audit round 2: 프로토타입 (NabelStage 1 phase 2: body prototype) original body sounds -- the body ANI / act cues of the pose the sim reports
            //  (RaidDemoApp.BossPoseSound.cs, Resources/Sound/nabel_boss_sounds.json boss "proto", Tools/ImportNabelBossAudio.py). The
            //  hand-placed pattern sounds of this presenter (NabelCue / Resources.Load) stay where they are; the table leaves their tags out.
            //  Called once a frame from RaidDemoApp.UpdateSounds (RaidDemoApp.Sound.cs).
            internal void SoundTick()
            {
                var sim = A.sim;

                if (sim != null && sim.IsNabel && sim.NabelStage == 1 && sim.NabelBossPhase == 2)
                {
                    A.BossPoseSoundTick("proto");
                }
            }
        }
    }
}
