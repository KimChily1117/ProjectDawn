using System;
using System.IO;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool bakalPatternReview;
        int bakalReviewStage = -1, bakalReviewShot;
        float bakalReviewEpoch, bakalReviewStart;
        readonly int[] bakalReviewPatterns = { 0, 8, 5, 0, 4, 5 };
        readonly float[] bakalReviewDurations = { 2.4f, 9.4f, 4.2f, 2.4f, 12f, 4.2f };

        bool StartBakalPatternReview(string[] args)
        {
            if (Array.IndexOf(args, "--bakal-pattern-review") < 0)
            {
                return false;
            }

            bakalPatternReview = true;
            Begin(NetworkRole.Offline);
            BakalView.LoadBakalPatterns();
            bakalReviewEpoch = -1;
            NextBakalReview();
            return true;
        }

        void NextBakalReview()
        {
            bakalReviewStage++;
            bakalReviewShot = 0;
            bakalReviewStart = Time.unscaledTime;

            if (bakalReviewStage >= bakalReviewPatterns.Length)
            {
                return;
            }

            // Explicit offline visual fixture. Actual four-player validation uses normal inputs separately.
            sim = new RaidSimulation(2) { PracticeInvulnerable = true, NetworkPatternGate = true };
            sim.Start();
            sim.Boss.Phase = bakalReviewStage >= 3 ? 2 : 1;
            sim.Boss.Position = new Vector2(1, 0);
            sim.Players[0].Position = new Vector2(-3, -.5f);
            sim.Players[1].Position = new Vector2(4, 1);
            sim.ForcePattern(bakalReviewPatterns[bakalReviewStage]);
            playedEvents.Clear();
            displayPositions.Clear();
            displayHeights.Clear();
        }

        void UpdateBakalPatternReview()
        {
            if (bakalReviewEpoch < 0)
            {
                bakalReviewEpoch = bakalReviewStart = Time.unscaledTime;
            }

            if (bakalReviewStage >= bakalReviewPatterns.Length)
            {
                File.WriteAllText(Path.Combine(smokeDirectory, "frames.json"), JsonUtility.ToJson(encounterFrames, true));
                File.WriteAllText(
                    Path.Combine(smokeDirectory, "bakal-review.json"),
                    "{\"offlineVisualFixture\":true,\"practiceInvulnerable\":true,\"stages\":6,\"errors\":" + errors + "}");
                Application.Quit(errors == 0 ? 0 : 1);
                return;
            }

            float age = Time.unscaledTime - bakalReviewStart;
            int desired = Mathf.FloorToInt(age * 60);

            while (sim.TickIndex < desired)
            {
                sim.NetworkTick(Array.Empty<PlayerCommand>(), -1);
            }

            foreach (var player in sim.Players)
            {
                displayPositions[player.Id] = player.Position;
                displayHeights[player.Id] = player.JumpHeight;
            }

            PlayEvents();
            UpdateSounds();
            UpdateCombatHud();
            encounterReviewTime = Time.unscaledTime - bakalReviewEpoch;

            if (Time.unscaledTime >= encounterNextCapture && !encounterCaptureBusy)
            {
                encounterNextCapture = Time.unscaledTime + 1f / 12;
                StartCoroutine(CaptureEncounterFrame());
            }

            if (age >= .5f + bakalReviewShot * .5f)
            {
                Capture("stage-" + bakalReviewStage + "-" + (bakalReviewShot++).ToString("D2") + ".png");
            }

            if (age >= bakalReviewDurations[bakalReviewStage])
            {
                NextBakalReview();
            }
        }
    }
}
