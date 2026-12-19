using System;
using System.IO;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool nabelParryReview, nabelQteReview, nabelMaskReview;
        float parryReviewAt;
        int parryReviewWarm, parryReviewCapture;

        bool StartNabelParryReview(string[] args)
        {
            nabelQteReview = Array.IndexOf(args, "--nabel-qte-review") >= 0;
            nabelMaskReview = Array.IndexOf(args, "--nabel-mask-review") >= 0;

            if (Array.IndexOf(args, "--nabel-parry-review") < 0 && !nabelQteReview && !nabelMaskReview)
            {
                return false;
            }

            nabelParryReview = true;
            Begin(NetworkRole.Offline);
            sim = new RaidSimulation(1) { ContentId = 2 };
            sim.Start();
            LoadNabelArt();
            sim.Players[0].Position = Vector2.zero;
            sim.Zones.Add(new AttackZone
            {
                Id = 9101,
                RoomId = 4,
                Center = Vector2.zero,
                Radius = 2.6f,
                Shape = ZoneShape.Circle,
                Telegraph = 2.4f,
                ActiveTime = .1f,
                GuardCue = 2,
                Tag = "NabelDoomEntry"
            });
            parryReviewAt = Time.unscaledTime;
            encounterReviewAt = parryReviewAt;
            return true;
        }

        void UpdateNabelParryReview()
        {
            if (parryReviewWarm++ < 3)
            {
                parryReviewAt = Time.unscaledTime;
                encounterReviewAt = parryReviewAt;
                return;
            }

            float age = Time.unscaledTime - parryReviewAt;
            sim.Zones[0].Age = Mathf.Min(age, 2.39f);
            sim.TickIndex = Mathf.FloorToInt(age * 60);

            if (nabelMaskReview)
            {
                sim.Zones[0].Age = -1;
            }

            if (nabelQteReview)
            {
                sim.NabelStage = 2;
                sim.NabelMechanicKind = 6;
                sim.NabelMechanicEndTick = 1800;
                sim.NabelCoop.QteActor = 0;
                sim.NabelCoop.QteStart = 0;
                sim.NabelCoop.QtePhase = age < 1.2f ? 1 : age < 2.2f ? 2 : 3;
                sim.NabelCoop.QteProgress = age < 1.2f
                    ? 1
                    : Mathf.RoundToInt(Mathf.Clamp01((age - 1.2f)) * RaidSimulation.NabelClearGaugeMax);
                sim.NabelCoop.LastTimingCycle = 39;
                sim.NabelCoop.LastTap = 0;
                sim.Zones[0].Age = -1;
            }

            displayPositions[0] = sim.Players[0].Position;
            displayHeights[0] = 0;
            encounterReviewTime = age;

            if (age < 3.2f && Time.unscaledTime >= encounterNextCapture && !encounterCaptureBusy)
            {
                encounterNextCapture = Time.unscaledTime + 1f / 20;
                StartCoroutine(CaptureEncounterFrame());
            }

            float[] moments = { .45f, 1.3f, 2f, 2.28f };

            if (parryReviewCapture < moments.Length && age >= moments[parryReviewCapture])
            {
                Capture("parry-" + (parryReviewCapture++) + ".png");
            }

            if (age > 3.3f && !encounterCaptureBusy)
            {
                Directory.CreateDirectory(smokeDirectory);
                File.WriteAllText(Path.Combine(smokeDirectory, "frames.json"), JsonUtility.ToJson(encounterFrames, true));
                File.WriteAllText(
                    Path.Combine(smokeDirectory, "review.json"),
                    "{\"offlineVisualFixture\":true,\"errors\":" + errors + ",\"captures\":" + parryReviewCapture + "}");
                QuitWithEvidence(errors == 0 ? 0 : 1);
            }
        }

        void DrawNabelMaskReview()
        {
            if (!nabelMaskReview)
            {
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                var rect = new Rect(170 + i * 320, 250, 300, 280);

                if (i < 2)
                {
                    Fill(rect, i == 0 ? new Color(.015f, .02f, .03f) : Color.white);
                }

                DrawEffect("anima2_cube_explosion", .25f, new Vector2(rect.center.x, rect.center.y + 60), .55f, 1, Color.white, false);
                Label(
                    new Rect(rect.x, rect.yMax + 5, 300, 30),
                    i == 0 ? "어두운 배경" : i == 1 ? "밝은 배경" : "실제 전장 배경",
                    17,
                    gold,
                    true,
                    TextAnchor.MiddleCenter);
            }
        }
    }
}
