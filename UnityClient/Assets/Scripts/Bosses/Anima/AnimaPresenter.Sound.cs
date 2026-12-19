namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        {
            // 2026-12-12 sound audit round 2: 각인된 아니마 (NabelStage 0, phases 1 / 2: bodies anima1 / anima2) original body sounds -- the body ANI / act cues of the pose the sim reports
            //  (RaidDemoApp.BossPoseSound.cs, Resources/Sound/nabel_boss_sounds.json boss "anima", Tools/ImportNabelBossAudio.py). The
            //  hand-placed pattern sounds of this presenter (NabelCue / Resources.Load) stay where they are; the table leaves their tags out.
            //  Called once a frame from RaidDemoApp.UpdateSounds (RaidDemoApp.Sound.cs).
            internal void SoundTick()
            {
                var sim = A.sim;

                if (sim != null && sim.IsNabel && sim.NabelStage == 0)
                {
                    A.BossPoseSoundTick("anima");
                }
            }
        }
    }
}
