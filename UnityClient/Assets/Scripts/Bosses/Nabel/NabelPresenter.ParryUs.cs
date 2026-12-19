using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v92 (user review: the white floor -> groggy gimmick recurs, its effect and damage window must be there).
    //  domeattackfalling warning.act: [CHARACTER PARRYING CHECKER] at MAP (x, y, 100) with the original checker animations
    //    BG Timing_00 (+ ALS Timing_bg / Timing_01), TIME GAUGE Timing_02, PERFECT Guard_Perfect_00, FAIL GuardFail_00
    //    (Contents/System/CharacterParryingSystem, composed with their ALS layers).
    //  parryingussuccess.act (ATTACK 36): FLASH SCREEN 200 / 2000 / 100 ms RGBA 0 0 0 200 on layer CLOSEBACK,
    //    Common/ParryingSuccess_00.ani at the boss z 100 (COVER), body ParryingUsSuccess.ani (server clip 8), 3000 ms at 175 %.
    //  Assumptions (engine behaviour, not data): the TIME GAUGE animation (1000 ms) is stretched over the warning time; the
    //  result shown at the checker is the room's result (any player parried), not each viewer's own.
    //  Not reproduced: CUSTOM TIME CONTROL 50 % for 500 ms.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            int cpsZoneId = -1;
            Vector2 cpsAt;
            float cpsResolvedAt = -1;

            // Behind the actors (CLOSEBACK): the dark flash of parryingussuccess.
            void DrawNabelParryFlash()
            {
                if (A.sim == null || !A.sim.IsNabel)
                {
                    return;
                }

                // simulation events only live 1.6 s, so the 2.3 s flash is timed from the 3000 ms weak window that starts with the action
                if (A.sim.TickIndex >= A.sim.NabelBossWeakUntilTick)
                {
                    return;
                }

                float age = (A.sim.TickIndex - (A.sim.NabelBossWeakUntilTick - 180)) / 60f;

                if (age < 0 || age > 2.3f)
                {
                    return;
                }

                float a = age < .2f ? age / .2f : age < 2.2f ? 1f : 1f - (age - 2.2f) / .1f;
                Fill(new Rect(-3000, -3000, 8000, 8000), new Color(0, 0, 0, 200f / 255f * Mathf.Clamp01(a)));
            }

            // Above the actors: the parrying checker on a white falling attack and the success burst on the boss.
            void DrawNabelParryUs()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 2 || NabelBanViewing)
                {
                    return;
                }

                A.LoadNabelFire();

                foreach (var z in A.sim.Zones)
                {
                    if (z.FromPlayer || z.Tag == null || !z.Tag.EndsWith("DomeWhite", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var at = A.ScreenAt(z.Center, 100);

                    if (z.Age >= 0 && z.Age < z.Telegraph)
                    {
                        cpsAt = at;
                        A.NfDraw("nf_cps_bg", z.Age, at, 1, 1, true);
                        A.NfDraw("nf_cps_gauge", z.Age / Mathf.Max(.01f, z.Telegraph), at, 1, 1, false);
                    }
                    else if (z.Age >= z.Telegraph && cpsZoneId != z.Id)
                    {
                        cpsZoneId = z.Id;
                        cpsAt = at;
                        cpsResolvedAt = Time.unscaledTime;
                    }
                }

                if (cpsResolvedAt >= 0)
                {
                    float a = Time.unscaledTime - cpsResolvedAt;

                    if (a > .85f)
                    {
                        cpsResolvedAt = -1;
                    }
                    else
                    {
                        A.NfDraw(A.sim.NabelN3[1] > 0 ? "nf_cps_perfect" : "nf_cps_fail", a, cpsAt, 1, 1, false);
                    }
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelParryingUsSuccess" && e.Age < .95f)
                    {
                        A.NfDraw("nf_parry_success", e.Age, A.ScreenAt(e.Position, 100), 1, 1, false);
                    }
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelBuildingEnd" && e.Age < 1.2f)
                    {
                        A.NfDraw("nf_building_end", e.Age, A.ScreenPoint(e.Position), 1, 1, false); // building end.act
                    }
                }
            }
        }
    }
}
