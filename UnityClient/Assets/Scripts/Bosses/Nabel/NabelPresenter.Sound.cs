namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        {
            // 2026-12-12 sound audit round 2: 만들어진 신 나벨 (NabelStage 2, phases 1 / 2: bodies nabel1 / nabel2) original body sounds -- the body ANI / act cues of the pose the sim reports
            //  (RaidDemoApp.BossPoseSound.cs, Resources/Sound/nabel_boss_sounds.json boss "nabel", Tools/ImportNabelBossAudio.py). The
            //  hand-placed pattern sounds of this presenter (NabelCue / Resources.Load) stay where they are; the table leaves their tags out.
            //  Called once a frame from RaidDemoApp.UpdateSounds (RaidDemoApp.Sound.cs).
            internal void SoundTick()
            {
                var sim = A.sim;

                if (sim != null && sim.IsNabel && sim.NabelStage == 2)
                {
                    A.BossPoseSoundTick("nabel", SoundVar);
                }
            }

            // round 3 conditional cues (RaidDemoApp.BossPoseSound.cs): weather = c:current_weather of etc_44.act ([UPDATE VAR] in etc_5 before
            //  etc_44 starts) = sim.NabelP1Weather (RaidSimulation.NabelWeather.cs: 0 rain, 1 snow, 2 heat; copied to the live display with
            //  NabelP1Wx by DawnRaidTransport, as NabelPresenter.Weather.cs reads it). Outside phase 1 the value is unknown (nothing plays).
            int? SoundVar(string name)
            {
                var sim = A.sim;

                if (name == "weather" && sim != null && sim.NabelPhase1Active && sim.NabelP1Wx != null && sim.NabelP1Wx.Length > 0)
                {
                    return sim.NabelP1Weather;
                }

                return null;
            }
        }
    }
}
