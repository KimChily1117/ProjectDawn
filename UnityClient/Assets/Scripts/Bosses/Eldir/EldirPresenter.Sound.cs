namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        {
            // 2026-12-12 sound audit round 2: 선각자 엘디르 (NabelStage 1 phase 1: body eldir) original body sounds -- the body ANI / act cues of the pose the sim reports
            //  (RaidDemoApp.BossPoseSound.cs, Resources/Sound/nabel_boss_sounds.json boss "eldir", Tools/ImportNabelBossAudio.py). The
            //  hand-placed pattern sounds of this presenter (NabelCue / Resources.Load) stay where they are; the table leaves their tags out.
            //  Called once a frame from RaidDemoApp.UpdateSounds (RaidDemoApp.Sound.cs).
            internal void SoundTick()
            {
                var sim = A.sim;

                if (sim != null && sim.IsNabel && sim.NabelStage == 1 && sim.NabelBossPhase == 1)
                {
                    A.BossPoseSoundTick("eldir");
                }
            }
        }
    }
}
