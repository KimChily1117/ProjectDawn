using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-02 QA only, default OFF: --qa-muse-awakening-test (Run-Nabel4Trace.ps1 -QaMuseAwakening). A solo flow-auto Muse checks the awakening link in the real client:
    //  FINALE (3rd) -> On the Stage (1st) starts its own cool time on the skill bar -> trims -> cast when it is over -> FINALE refused while On the Stage cools.
    //  No sim rule is touched. Inputs go key -> slot -> PlayerCommand.Skills bit -> the normal command path (the auto bot's own skill picks are dropped while this runs;
    //  its note feeding while a performance is playing is kept). The slot layout is forced IN MEMORY only (no PlayerPrefs write), the Sound of Muse VP (the trim's
    //  condition) is forced in the loadout that RaidNetwork.LocalVpPacked sends. Optional shortened awakening cool times: PROJECT_DAWN_QA_AWK_CD_SCALE (RaidSetEffects.QaAwkCdScale).
    public static class MuseAwkQa
    {
        public static readonly bool On = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-muse-awakening-test") >= 0;
    }

    public sealed partial class RaidDemoApp
    {
        sealed class AwkPending
        {
            public int Tick, Before;
            public SkillId Skill;
            public string Key, Predicted;
            public float At;
        }
        readonly List<AwkPending> awkPending = new List<AwkPending>();
        SkillId[] awkQaLayout;
        float awkFinAt = -1,
            awkStageAt = -1,
            awkLastFin = -100,
            awkLastStage = -100,
            awkLastSong = -100,
            awkLastState = -100,
            awkLastRefuseShot = -100;
        int awkFinCast = -1,
            awkStageCast = -1,
            awkFinAccepted,
            awkStageAccepted,
            awkLastCompletedTick = -1,
            awkLastLastAwakening = int.MinValue,
            awkShots,
            awkFinBlocked,
            awkLastFinTier = -1;
        int awkNextFinShot = 1;
        float awkFinCastAt = -1, awkStageCastAt = -1;
        bool awkStageAfterShot, awkFinBlockShot;
        float awkStart = -1;

        // in-memory slot layout: the job's default layout (original default keys), never saved
        void AwkQaApplySlots()
        {
            if (awkQaLayout == null)
            {
                awkQaLayout = new SkillId[slots.Length];

                for (int i = 0; i < awkQaLayout.Length; i++)
                {
                    awkQaLayout[i] = SkillId.Basic;
                }

                foreach (SkillDef def in SkillBook.SkillsForJob(CharacterJob.Muse))
                {
                    int index = Array.IndexOf(SkillBook.SlotKeys, def.Slot);

                    if (index >= 0)
                    {
                        awkQaLayout[index] = def.Id;
                    }
                }

                // make sure the two awakenings (Y On the Stage, T FINALE) and both effector keys are on the bar
                Action<SkillId> ensure = id =>
                {
                    if (Array.IndexOf(awkQaLayout, id) >= 0)
                    {
                        return;
                    }

                    int free = Array.IndexOf(awkQaLayout, SkillId.Basic);

                    if (free >= 0)
                    {
                        awkQaLayout[free] = id;
                    }
                };
                ensure(SkillId.MuseOnTheStage);
                ensure(SkillId.MuseFinale);
                ensure(SkillId.MuseEffectorPower);
                ensure(SkillId.MuseEffectorGroove);
                Debug.Log("[QA_AWK] layout (memory only, PlayerPrefs untouched): " + string.Join(
                    " ",
                    Enumerable.Range(0, awkQaLayout.Length).Select(i => SlotLabel(i) + "=" + awkQaLayout[i])));
            }

            bool same = true;

            for (int i = 0; i < slots.Length && i < awkQaLayout.Length; i++)
            {
                if (slots[i] != awkQaLayout[i])
                {
                    same = false;
                    break;
                }
            }

            if (!same)
            {
                for (int i = 0; i < slots.Length && i < awkQaLayout.Length; i++)
                {
                    slots[i] = awkQaLayout[i];
                }
            }
        }

        int AwkSlotOf(SkillId id) => Array.IndexOf(slots, id);

        string AwkReason(PlayerState p, SkillId id)
        {
            SkillDef def = SkillBook.Get(id, p.Job);
            float own = p.Cooldowns[(int)id];

            if (own > 0f)
            {
                return "REFUSED:own-cooldown " + own.ToString("F1") + "s";
            }

            var first = RaidAwakeningLink.Linked(p, def);

            if (first != null && p.Cooldowns[(int)first.Id] > 0f)
            {
                return "REFUSED:link " + first.Name + " cooling " + p.Cooldowns[(int)first.Id].ToString("F1") + "s";
            }

            if (p.Mp < def.Mp)
            {
                return "REFUSED:mp " + (int)p.Mp + "<" + def.Mp;
            }

            return "OK" + (MuseRules.IsPlaying(p) ? "(cancels the running performance)" : "");
        }

        // returns the slot bit; logs the attempt
        long AwkPress(PlayerState p, SkillId id)
        {
            int slot = AwkSlotOf(id);

            if (slot < 0)
            {
                Debug.Log("[QA_AWK] press " + id + " NO-SLOT");
                return 0;
            }

            string key = SlotLabel(slot), predicted = AwkReason(p, id);
            awkPending.Add(new AwkPending
            {
                Tick = sim.TickIndex,
                Before = p.Muse.LastAwakeningTick,
                Skill = id,
                Key = key,
                Predicted = predicted,
                At = Time.unscaledTime
            });
            Debug.Log("[QA_AWK] press tick=" + sim.TickIndex + " t=" + sim.Elapsed.ToString("F2") + " key=" + key + " skill=" + id + " predicted=" + predicted + " " + AwkCds(p));
            FlowRecord("QaAwkPress " + key + " " + id + " " + predicted);
            return PlayerCommand.Bit(id);
        }

        string AwkCds(PlayerState p)
        {
            var m = p.Muse;
            return "cdFinale=" + p.Cooldowns[(int)SkillId.MuseFinale].ToString("F1") + " cdStage=" + p.Cooldowns[(int)SkillId.MuseOnTheStage].ToString("F1") +
             " waitFinale=" + RaidAwakeningLink.WaitLeft(p, SkillBook.Get(SkillId.MuseFinale, p.Job))
                 .ToString("F1") + " trimmed=" + m.StageCdTrimmed.ToString("F1") +
             " trimActive=" + RaidSimulation.StageCdTrimActive(p) + " mp=" + (int)p.Mp + " power=" + m.Power + " groove=" + m.Groove + " mode=" + m.Mode;
        }

        void AwkResolve(PlayerState p)
        {
            var m = p.Muse;

            if (m.LastAwakeningTick != awkLastLastAwakening)
            {
                awkLastLastAwakening = m.LastAwakeningTick;
                SkillId cast = m.EncoreSourceSkill == (int)SkillId.MuseFinale
                    ? SkillId.MuseFinale
                    : m.EncoreSourceSkill == (int)SkillId.MuseOnTheStage ? SkillId.MuseOnTheStage : SkillId.Basic;

                if (cast != SkillId.Basic && m.LastAwakeningTick > 0)
                {
                    var hit = awkPending.Where(a => a.Skill == cast && a.Before != m.LastAwakeningTick)
                        .OrderByDescending(a => a.Tick)
                        .FirstOrDefault();
                    Debug.Log("[QA_AWK] CAST-OBSERVED skill=" + cast + " castTick=" + m.LastAwakeningTick + " t=" + sim.Elapsed.ToString("F2") + " " + AwkCds(p));

                    if (hit != null)
                    {
                        Debug.Log("[QA_AWK] result key=" + hit.Key + " skill=" + hit.Skill + " pressTick=" + hit.Tick + " ACCEPTED (predicted " + hit.Predicted + ") delay=" + (m.LastAwakeningTick - hit.Tick) + " ticks");

                        foreach (var older in awkPending.Where(a => a.Skill == cast && a.Tick < hit.Tick).ToList())
                        {
                            Debug.Log("[QA_AWK] result key=" + older.Key + " skill=" + older.Skill + " pressTick=" + older.Tick + " REFUSED (no cast; predicted " + older.Predicted + ")");
                        }

                        awkPending.RemoveAll(a => a.Skill == cast && a.Tick <= hit.Tick);
                    }

                    if (cast == SkillId.MuseFinale)
                    {
                        awkFinAccepted++;
                        awkFinCast = m.LastAwakeningTick;
                        awkFinCastAt = Time.unscaledTime;
                        awkNextFinShot = 1;
                        AwkShot("finale-cast");
                    }
                    else
                    {
                        awkStageAccepted++;
                        awkStageCast = m.LastAwakeningTick;
                        awkStageCastAt = Time.unscaledTime;
                        awkStageAfterShot = false;
                    }
                }
            }

            foreach (var a in awkPending.Where(x => Time.unscaledTime - x.At > 2.5f).ToList())
            {
                awkPending.Remove(a);
                Debug.Log("[QA_AWK] result key=" + a.Key + " skill=" + a.Skill + " pressTick=" + a.Tick + " REFUSED (no cast within 2.5 s; predicted " + a.Predicted + ") " + AwkCds(p));

                if (a.Skill == SkillId.MuseFinale && awkStageAccepted > 0 && a.Predicted.Contains("link"))
                {
                    awkFinBlocked++;

                    if (!awkFinBlockShot)
                    {
                        awkFinBlockShot = true;
                        AwkShot("finale-blocked-by-stage-cd");
                    }
                }
            }
        }

        PlayerCommand MuseAwakeningQaCommand(PlayerCommand c)
        {
            if (!MuseAwkQa.On || sim == null || net == null || c == null || c.PlayerId < 0 || c.PlayerId >= sim.Players.Count)
            {
                return c;
            }

            PlayerState p = sim.Players[c.PlayerId];

            if (p.Job != CharacterJob.Muse)
            {
                return c;
            }

            AwkQaApplySlots();

            if (awkStart < 0)
            {
                awkStart = Time.unscaledTime;
                Debug.Log("[QA_AWK] start tick=" + sim.TickIndex + " " + AwkCds(p));
            }

            AwkResolve(p);
            var m = p.Muse;

            // trim bookkeeping: a completed score
            if (m.CompletedScore > 0 && m.CompletedScoreTick != awkLastCompletedTick)
            {
                awkLastCompletedTick = m.CompletedScoreTick;
                Debug.Log("[QA_AWK] SCORE-COMPLETED score=" + m.CompletedScore + " tick=" + m.CompletedScoreTick + " (expect cdStage -1 s while cooling, trimmed +1) " + AwkCds(p));
            }

            if (Time.unscaledTime - awkLastState >= 1f)
            {
                awkLastState = Time.unscaledTime;
                Debug.Log("[QA_AWK] state tick=" + sim.TickIndex + " t=" + sim.Elapsed.ToString("F1") + " " + AwkCds(p));
            }

            // timed captures
            if (awkFinCastAt >= 0)
            {
                float since = Time.unscaledTime - awkFinCastAt;

                if (awkNextFinShot == 1 && since >= 10f)
                {
                    awkNextFinShot = 2;
                    AwkShot("finale+10s");
                }
                else if (awkNextFinShot >= 2 && since >= (awkNextFinShot - 1) * 30f)
                {
                    AwkShot("finale+" + ((awkNextFinShot - 1) * 30) + "s");
                    awkNextFinShot++;
                }
            }

            if (awkStageCastAt >= 0 && !awkStageAfterShot && Time.unscaledTime - awkStageCastAt >= .4f)
            {
                awkStageAfterShot = true;
                AwkShot("stage-cast-after");
            }

            if (p.Hp <= 0 || sim.CinematicActive || sim.NabelAnyQteActor(p.Id))
            {
                return c;
            }

            bool playing = MuseRules.IsPlaying(p);
            c.Skills = 0; // the bot's own skill picks are dropped (its note feeding and basic attacks stay)
            long press = 0;
            float now = Time.unscaledTime;

            // 1) FINALE at ~5 s of sim time until it is accepted
            if (awkFinAccepted == 0 && sim.Elapsed >= 5f && now - awkLastFin >= 1f)
            {
                awkLastFin = now;
                press |= AwkPress(p, SkillId.MuseFinale);
            }
            // 2) after FINALE: On the Stage every second (refused while cooling); the moment its cool time is 0 it is pressed again at once
            else if (awkFinAccepted > 0 && awkStageAccepted == 0)
            {
                float stageCd = p.Cooldowns[(int)SkillId.MuseOnTheStage];

                if (now - awkLastStage >= 1f || stageCd <= 0f && now - awkLastStage >= .25f)
                {
                    if (stageCd <= 0f && !awkStagePre)
                    {
                        awkStagePre = true;
                        AwkShot("stage-before-cast");
                    }

                    awkLastStage = now;
                    press |= AwkPress(p, SkillId.MuseOnTheStage);
                }
            }
            // 3) after On the Stage: FINALE every second (own cool time first, then blocked while On the Stage cools)
            else if (awkStageAccepted > 0 && awkFinAccepted < 2 && now - awkLastFin >= 1f && now - awkStageCastAt >= 1.5f)
            {
                awkLastFin = now;
                press |= AwkPress(p, SkillId.MuseFinale);
            }

            // 4) score completions (the trim): effector songs while idle, any time On the Stage is cooling
            if (press == 0
                && !playing
                && p.AttackTime <= 0f
                && p.JumpHeight <= .01f
                && awkFinAccepted > 0
                && p.Cooldowns[(int)SkillId.MuseOnTheStage] > 0f
                && now - awkLastSong >= 1.5f)
            {
                SkillId song = SkillId.Basic;

                if (m.Power >= MuseMusicRules.Scores.First(s => s.Id == 5).Cost)
                {
                    song = SkillId.MuseEffectorPower;
                }
                else if (m.Groove >= MuseMusicRules.Scores.First(s => s.Id == 3).Cost)
                {
                    song = SkillId.MuseEffectorGroove;
                }

                if (song != SkillId.Basic && p.Mp >= SkillBook.Get(song, p.Job).Mp)
                {
                    awkLastSong = now;
                    press |= AwkPress(p, song);
                }
            }

            if (press != 0)
            {
                c.Skills |= press;
            }
            else if (!playing)
            {
                c.Basic = true; // builds the Power / Groove gauge for the next score
            }

            return c;
        }
        bool awkStagePre;

        void AwkShot(string label)
        {
            if (awkShots >= 40)
            {
                return;
            }

            awkShots++;
            string name = "awk-" + awkShots.ToString("00") + "-" + label.Replace('+', 'p') + ".png";
            Debug.Log("[QA_AWK] capture " + name + " tick=" + (sim != null ? sim.TickIndex : -1));
            StartCoroutine(AwkShotCo(name));
        }

        // the skill bar area (+ the buff row above it): UI space 1280x800 x 420..860, y 600..790 -> screen pixels (same matrix as OnGUI)
        System.Collections.IEnumerator AwkShotCo(string name)
        {
            yield return new WaitForEndOfFrame();

            try
            {
                float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
                float ox = (Screen.width - 1280 * scale) * .5f, oy = (Screen.height - 800 * scale) * .5f;
                int x = Mathf.Clamp(
                    Mathf.FloorToInt(ox + 420 * scale),
                    0,
                    Screen.width - 1),
                    w = Mathf.Min(Mathf.CeilToInt(440 * scale), Screen.width - x);
                int top = Mathf.Clamp(
                    Mathf.FloorToInt(oy + 600 * scale),
                    0,
                    Screen.height - 1),
                    h = Mathf.Min(Mathf.CeilToInt(190 * scale), Screen.height - top);
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(x, Screen.height - top - h, w, h), 0, 0, false);
                byte[] png = tex.EncodeToPNG();
                Destroy(tex);
                Directory.CreateDirectory(smokeDirectory);
                File.WriteAllBytes(Path.Combine(smokeDirectory, name), png);
            }
            catch (Exception e)
            {
                Debug.LogError("[QA_AWK] capture failed " + name + " " + e.Message);
            }
        }
    }
}
