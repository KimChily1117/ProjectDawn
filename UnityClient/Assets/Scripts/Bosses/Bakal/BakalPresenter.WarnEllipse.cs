using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-03 (user: "바칼 1페이즈 워닝사인만 타원형", the wider first request was rolled back): Bakal phase-1 warnings (BakalAi.cs) is drawn as the original elliptical floor warning
    //  (SystemSimpleWarning warningfloor_thin_circle layers, RaidDemoApp.SimpleWarning.cs) instead of the BOX art. Size / position / rotation / time /
    //  post / tone / gauge alphas stay the action's own [CREATE SIMPLE WARNING] values: the ellipse is the footprint of the box the data gives
    //  (w across, h deep, same centre, same rotation matrix the caller set). Warnings without [TYPE] (engine default 미확인 U7 / U2) are ellipses too.
    //  Phase 2 and the other monsters keep the BOX art.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
          // w x h = map px footprint (as DrawSimpleWarningBox); c = its centre. noGauge: no growing copy (same meaning as the BOX flag).
            void DrawBakalWarningShape(
                Vector2 c,
                float w,
                float h,
                float age,
                float time,
                float post,
                int tone = 0,
                bool noGauge = false,
                float gaugeAlpha = 1f,
                float bgAlpha = 1f)
            {
                if (age < 0 || age > time + post || w < 2f)
                {
                    return;
                }

                Sheet s;
                bool quarter;
                float cx, cy, k;

                if (!A.SwPick(w, out s, out quarter, out cx, out cy, out k))
                {
                    return;
                }

                int row;

                if (!s.ByFrame.TryGetValue(1, out row))
                {
                    return;
                }

                float ratio = s.Rows[row + 4] / Mathf.Max(1f, s.Rows[row + 3]); // the source ellipse's own depth / width (0.29)
                A.DrawSimpleWarningCircleAlpha(
                    c,
                    w,
                    age,
                    time,
                    post,
                    tone,
                    noGauge ? 0f : gaugeAlpha,
                    bgAlpha,
                    Mathf.Max(h, 4f) / (w * ratio));
            }

            // an enemy AttackZone of the sim (world units: 56 across / 32 deep per unit) as the same ellipse, for its telegraph time; no original warning exists
            //  for these zones, so it is sized from the hit area. Circle: Radius (x ZoneHorizontalScale), Ellipse / Box: HalfSize, Donut: the outer radius.
            void DrawBakalZoneWarning(AttackZone z, float post = .15f)
            {
                Vector2 p = A.ScreenPoint(z.Center);
                float w, h;

                if (z.Shape == ZoneShape.Box || z.Shape == ZoneShape.Ellipse)
                {
                    w = z.HalfSize.x * 112f;
                    h = z.HalfSize.y * 64f;
                }
                else
                {
                    w = z.Radius * 112f * RaidSimulation.ZoneHorizontalScale(z);
                    h = z.Radius * 64f;
                }

                var saved = A.MapSpace(p);
                DrawBakalWarningShape(p, w, h, A.WarningFrameAge(z), z.Telegraph, post, 0);
                GUI.matrix = saved;
            }
        }
    }
}
