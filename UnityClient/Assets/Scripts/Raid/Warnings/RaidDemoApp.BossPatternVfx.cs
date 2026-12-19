using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Asset provenance is verified; original ANI attachment/timing has not been recovered.
        // All playback uses the approved zone clock, never a separate damage timer.
        public static string BossPatternEffectId(string tag, int stage)
        {
            switch (tag)
            {
                case "NabelOrb":
                    return stage == 1 ? "eldir_electric_sphere" : stage == 2 ? "nabel_orb_break" : null;
                case "NabelSweep":
                    return "eldir_sweep_arc";
                case "NabelLaser":
                    return "eldir_laser";
                case "NabelJumpWave":
                    return "nabel_ground_wave";
                case "NabelJudgment":
                case "NabelDoomEntry":
                    return "nabel_doom_dome";
                case "NabelAnimaLure":
                case "NabelDirectionLure":
                    return "anima2_cube_explosion";
                case "NabelAnimaHazard":
                    return "anima_shockwave";
                case "NabelAnimaTrackerWave":
                case "NabelAnimaPathFinal":
                    return "anima_shockwave";
                case "NabelAnimaSplitLanding":
                    return "anima_cube_burst";
                case "NabelAnimaSplitLine":
                    return null; // Source ACT/ANI layers use DrawAnimaSourceSlash.
                case "NabelAnimaWave":
                    return "anima2_wave";
                case "NabelResearchLure":
                    return "eldir_electric_sphere";
                case "NabelSecurityGuard":
                case "NabelTowerExplosion":
                    return "eldir_electric_dome";
                case "NabelEldirWave":
                    return "eldir_ground_wave";
                case "NabelEldirGuard":
                    return "eldir_sweep_arc";
                case "NabelDoomSupport":
                    return "nabel_orb_break";
                case "NabelShieldHit":
                    return "nabel_defence_break";
                default:
                    return null; // Unknown failure effects retain explicit authoritative warning geometry.
            }
        }

        static bool IsBossPatternAdditive(string id) => id == "eldir_electric_sphere"
            || id == "eldir_electric_dome"
            || id == "eldir_sweep_arc"
            || id == "eldir_ground_wave"
            || id == "nabel_orb_break"
            || id == "nabel_doom_dome"
            || id == "nabel_defence_break";

        float BossPatternEffectScale(string id, float warningWidth)
        {
            BkEffect e;

            if (!fx.TryGetValue(id, out e) || e.frames == null)
            {
                return .6f;
            }

            int widest = 1;

            for (int i = 0; i + 6 < e.frames.Length; i += 7)
            {
                widest = Mathf.Max(widest, e.frames[i + 3]);
            }

            // Fit art to its local warning instead of covering the screen with each impact.
            // Ground warning geometry remains the exact collision reference.
            return Mathf.Clamp(warningWidth / widest, .2f, 1.4f);
        }
    }
}
