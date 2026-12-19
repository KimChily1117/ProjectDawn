using System;
using System.Linq;
using ProjectDawn.Combat;
using Server.Game.Storage;

namespace Server.Game.Room
{
    // 깨어난 숲 (극): retreat and continue. A run starts at the phase its members chose (MatchManager) and every newly reached phase is
    // remembered at once, so it does not matter how the run ends (후퇴, defeat, lost connection).
    public partial class GameRoom
    {
        private int _forestPhase;

        // Before the engine takes the state. True when the run is a continued one: it is not a full clear time, so it is not ranked.
        private bool BeginForestPhase(RaidContentState content)
        {
            if (!content.Simulation.IsErgon) return false;
            _forestPhase = Math.Clamp(_raidRoster[0].ForestStartPhase, 1, 3);
            if (_forestPhase == 1)
            {
                ForestProgress.Save(_raidRoster.Select(ForestMember).ToArray(), 1); // 처음부터
                return false;
            }

            content.Simulation.StartErgonAt(_forestPhase);
            Console.WriteLine($"[FOREST_PROGRESS] continue phase={_forestPhase} members={_raidRoster.Length}");
            return true;
        }

        private ForestProgress.Member ForestMember(ClientSession session) =>
            new ForestProgress.Member(session.MyPlayer.PlayerDbId, session.MyPlayer.Info.Name, _squad);

        private void ObserveForestPhase(DnfRaidDemo.RaidSimulation sim)
        {
            if (!sim.IsErgon || _forestPhase < 1) return;
            bool clear = sim.Mode == DnfRaidDemo.EncounterMode.Victory;
            if (!clear && sim.ErgonPhaseNow <= _forestPhase) return;
            _forestPhase = clear ? 0 : sim.ErgonPhaseNow;
            ForestProgress.Save(_raidRoster.Where((s, i) => !sim.Players[i].Departed).Select(ForestMember).ToArray(), clear ? 1 : _forestPhase);
        }
    }
}
