using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // Original reference: Bakal leaves the field, players evade fire, then he lands.
        // Exact lanes, cadence and damage below are explicitly demo-authored tuning.
        public bool BossAirborne => Zones.Any(z => z.Tag == DawnPatternRules.Flight
            && z.Age >= .3f
            && z.Age < DawnPatternRules.FlightSeconds);

        public bool BossUntargetable => NabelTransition
            || NabelPhaseTransitionActive
            || NabelM0Hidden
            || SkasaUnderground /* round 19 Skasa dive */ || BakalMainHidden /* 2026-12-01 pump: Bakal off the map */ || ErgonNoHurtBox /* 2026-12-12 Ergon phase 2 E156 / shift */ || Zones.Any(z => z.Tag == DawnPatternRules.Flight
                && z.Age >= 0
                && z.Age < DawnPatternRules.FlightSeconds + .9f);

        void BeginFlameFlight(ref float end)
        {
            Boss.PatternName = "불길 속에서 · 비행 중 화염 회피";
            var flight = Circle(Boss.Position, 0, 0, DawnPatternRules.FlightSeconds + 1.4f, 0, 0, DawnPatternRules.Flight);
            AddEnemy(flight, 0, ref end);
            int firstSafe = (int)(NextRandom() % 3);

            for (int wave = 0; wave < 5; wave++)
            {
                int safe = (firstSafe + wave) % 3;

                for (int lane = 0; lane < 3; lane++)
                {
                    if (lane == safe)
                    {
                        continue;
                    }

                    var breath = Box(
                        new Vector2(0, (lane - 1) * 2f),
                        new Vector2(9, .82f),
                        1.15f,
                        .24f,
                        .32f,
                        20,
                        DawnPatternRules.FlameBreath);
                    breath.Facing = wave % 2 == 0 ? 1 : -1;
                    breath.HitIndex = wave;
                    AddEnemy(breath, .6f + wave * 1.7f, ref end);
                }
            }

            // Landing is the existing jump-readable stomp; no meteor/room hazard rule changes.
            var landing = Box(Vector2.zero, new Vector2(9, 3), .9f, .14f, .36f, 16, StompTag);
            landing.GroundOnly = true;
            AddEnemy(landing, DawnPatternRules.FlightSeconds, ref end);
        }
    }
}
