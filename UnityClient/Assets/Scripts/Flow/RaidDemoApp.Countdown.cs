using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        int raidEntryStage = -1;
        AudioSource raidEntryVoice;

        void PreloadCountdownArt()
        {
            for (int i = 0; i < 30; i++)
            {
                RewardTexture("countdown", i);
            }

            foreach (int i in new[] { 0, 1, 2, 7 })
            {
                RewardTexture("bakal_message", i);
            }
        }

        // Original numbered frames retain their 150x150 canvas and anchors.
        // Each digit: quick arrival, readable hold, then original disintegration.
        void DrawOriginalCountdown(int number, float age, Vector2 center, float size)
        {
            int frame = age < .18f
                ? Mathf.Min(2, (int)(age / .06f))
                : age < .70f ? 3 + (int)((age - .18f) / .174f) : 6 + Mathf.Min(3, (int)((age - .70f) / .075f));
            RewardArt(
                "countdown",
                (3 - Mathf.Clamp(number, 1, 3)) * 10 + frame,
                new Rect(center.x - size / 2, center.y - size / 2, size, size));
        }

        bool MatchingRaidIsNabel => FlowTownContentId == ProjectDawn.Combat.RaidCatalog.Nabel;
        const float MatchingCountdownSeconds = 4f;
        float matchingCountdownAt = -1;

        bool MatchingCountdownActive => matchingCountdownAt >= 0
            && Time.realtimeSinceStartup - matchingCountdownAt < MatchingCountdownSeconds;

        void BeginMatchingCountdown()
        {
            if (matchingCountdownAt >= 0 || flowTrainingPending) // 2026-12-08 수련의 방: a solo entry, no matching countdown
            {
                return;
            }

            matchingCountdownAt = Time.realtimeSinceStartup;
            raidEntryStage = -1;
            FlowRecord("MatchingCountdownBegin");
        }

        void DrawMatchingCountdown()
        {
            if (matchingCountdownAt < 0)
            {
                return;
            }

            float elapsed = Time.realtimeSinceStartup - matchingCountdownAt;
            int stage = Mathf.Clamp((int)elapsed, 0, 3);

            // 4.9 follow-up 5: the self-made full-screen dim under the countdown is removed (the original countdown ANIs draw over the town)
            if (Event.current.type == EventType.Repaint && stage > raidEntryStage)
            {
                raidEntryStage = stage;
                FlowRecord("MatchingCountCue stage=" + stage + " age=" + elapsed.ToString(
                    "F3",
                    System.Globalization.CultureInfo.InvariantCulture));

                if (flowAuto)
                {
                    StartCoroutine(CaptureMatchingCue(stage));
                }

                if (stage < 3)
                {
                    AudioClip clip;

                    if (MatchingRaidIsNabel)
                    {
                        if (stage == 0)
                        {
                            var cue = NabelCueClips("NABEL_UI_COUNT");
                            clip = cue.Length > 0 ? cue[0] : null;
                        }
                        else
                        {
                            clip = null;
                        }
                    } // countdown_00.ani plays NABEL_UI_COUNT once (frame 3)
                    else if (FlowTownContentId != ProjectDawn.Combat.RaidCatalog.Bakal || !rewardSfx.TryGetValue("bk_ui_count", out clip))
                    {
                        clip = null;
                    }

                    if (clip != null)
                    {
                        if (raidEntryVoice == null)
                        {
                            raidEntryVoice = audioManager.CreateSource();
                            raidEntryVoice.playOnAwake = false;
                        }

                        raidEntryVoice.Stop();
                        raidEntryVoice.clip = clip;
                        raidEntryVoice.volume = .65f;
                        raidEntryVoice.Play();
                    }
                }
                else if (raidEntryVoice != null)
                {
                    raidEntryVoice.Stop();
                }
            }

            // v119 (user: 나벨 카운트다운 스프라이트, 나벨·바칼 문구 다르게): the Nabel raid uses its own source countdown and message
            //  plate -- contents/2025/artificialgodraid/ui/message/countdown_00.ani (+ dodge layer; "3 2 1" in 3.0 s) and
            //  message_00.ani. Not from data: the wording (the source message text is an engine string) and the position.
            if (MatchingRaidIsNabel)
            {
                LoadNabelBoardArt();
                float saved = partySkillOpacity;
                partySkillOpacity = 1;

                // 4.9 follow-up 5: the IMGUI raid-name line is removed (the name is in the original matching window's explain text)
                if (stage < 3)
                {
                    DrawEffect("nb_countdown", elapsed, new Vector2(640, 530), 1.6f, 1, Color.white, false);
                }
                else
                {
                    DrawEffect("nb_message", elapsed - 3, new Vector2(640, 470), 1.6f, 1, Color.white, false);
                    // 4.9: the self-made line "태초의 경계 조사 시작" under the source message plate is removed (no original string found)
                }

                partySkillOpacity = saved;
                return;
            }

            if (stage < 3)
            {
                // 4.9 follow-up 5: the IMGUI raid-name line is removed (matching window explain text)
                DrawOriginalCountdown(3 - stage, elapsed - stage, new Vector2(640, 380), 270);
            }
            else
            {
                float alpha = Mathf.Clamp01((elapsed - 3) / .08f);
                RewardArt("bakal_message", 0, new Rect(260, 307, 760, 116), alpha);
                RewardArt("bakal_message", 1, new Rect(310, 284, 660, 54), alpha);
                RewardArt("bakal_message", 2, new Rect(310, 409, 660, 54), alpha);
                RewardArt("bakal_message", 7, new Rect(471, 318, 338, 94), alpha);
            }
        }

        System.Collections.IEnumerator CaptureMatchingCue(int stage)
        {
            yield return new WaitForSecondsRealtime(.3f);
            yield return new WaitForEndOfFrame();

            if (AtMatching)
            {
                Capture("matching-count-" + stage + ".png");
            }
        }
    }
}
