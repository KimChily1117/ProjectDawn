using System;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly bool museOriginalQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--muse-original-qa") >= 0;
        long museQaEncounter = -1;
        int museQaLastTick;
        int museQaCastAt = -1000,
            museQaSongIndex,
            museQaPerformanceStart = -1,
            museQaCompletedStart = -1,
            museQaNextSongTick = 240,
            museQaLastMechanic = -1,
            museQaLogTick = -60;
        string museQaNoteKey = "", museQaReportKey = "", museQaPerformanceReport = "";
        bool museQaHadSong;
        int museQaScoreMask, museQaCompletedScoreTick = -1, museQaSelectedScore = 5, museQaSplitPrepareTick = -1;
        int museQaSplitGroggyTick = -1, museQaEncoreConfirmedTick = -1;
        MuseScore MuseQaScore => MuseMusicRules.Scores.First(s => s.Id == new[] { 5, 3, 4, 1, 6, 2 }[museQaSongIndex % 6]);

        // Input-only driver: never changes HP, cooldowns, gauge, server buffs or phase state.
        PlayerCommand MuseOriginalQaCommand(PlayerCommand command)
        {
            if (sim == null || command.PlayerId < 0 || command.PlayerId >= sim.Players.Count)
            {
                return command;
            }

            if (museQaEncounter != MuseEncounterKey || sim.TickIndex < museQaLastTick - 60)
            {
                museQaEncounter = MuseEncounterKey;
                museQaCastAt = -1000;
                museQaSongIndex = 0;
                museQaNextSongTick = 240;
                museQaPerformanceStart = museQaCompletedStart = museQaCompletedScoreTick = -1;
                museQaNoteKey = "";
                museQaHadSong = false;
                museQaScoreMask = 0;
                museQaSelectedScore = 5;
                museQaSplitPrepareTick = museQaSplitGroggyTick = museQaEncoreConfirmedTick = -1;
                museQaLastMechanic = -1;
                museQaLogTick = -60;
                museQaReportKey = "";
            }

            museQaLastTick = sim.TickIndex;

            if (sim.NabelMechanicKind >= 0)
            {
                museQaLastMechanic = sim.NabelMechanicKind;
            }

            if (sim.NabelMechanicKind == 8 && sim.NabelMechanicPulse == -2 && museQaSplitPrepareTick < 0)
            {
                museQaSplitPrepareTick = sim.TickIndex;
            }

            if (museOriginalQa)
            {
                RecordMuseQaState();
            }

            var p = sim.Players[command.PlayerId];

            if (p.Job != CharacterJob.Muse)
            {
                if (museOriginalQa)
                {
                    return MuseOriginalDealerQa(p, command);
                }

                return command;
            }

            long mechanicSkills = command.Skills;
            command.Skills = 0;
            command.Basic = false;
            command.MuseNote = 0;
            command.CancelMusePerformance = false;

            if (p.Hp <= 0 || sim.CinematicActive || sim.NabelQteActor(p.Id))
            {
                return command;
            }

            // Cleared mob room: stop any performance and walk out (the movement goal comes from the shared QA driver).
            if (sim.IsNabel && sim.NabelCorridor && !sim.NabelObjectives.Exists(o => o.Active && o.Kind == NabelObjectiveKind.CorridorMob))
            {
                if (MuseRules.IsPlaying(p))
                {
                    command.CancelMusePerformance = true;
                }

                return command;
            }

            var m = p.Muse;
            bool song = m.Mode == MusePerformanceMode.Power || m.Mode == MusePerformanceMode.Groove;

            // v206 --qa-tower-attack: while the bot walks to a tower (RaidDemoApp.QaTowerAttack.cs) keep its movement, stop a song (the ordinary
            //  cancel key) and start nothing; beside the tower the music / skill choice below runs as before
            if (QaTowerTravelling(p))
            {
                if (song)
                {
                    command.CancelMusePerformance = true;
                }

                return command;
            }

            if (m.CompletedScore > 0 && m.CompletedScoreTick != museQaCompletedScoreTick)
            {
                museQaCompletedScoreTick = m.CompletedScoreTick;
                museQaScoreMask |= 1 << m.CompletedScore;
            }

            bool mechanic = sim.IsNabel && sim.NabelMechanicKind >= 0 && !sim.NabelMechanicVulnerable;
            // Preserve the existing Anima movement/parry driver while a mechanic needs the party.
            // Do not strand the buffer on a traversal tile by starting an unrelated music action.
            // The source split success animation lasts 144 ticks before its 900-tick groggy.
            // Reapply the 12-second Rhapsody here using real notes, then cast FINALE at groggy.
            bool splitPreparation = museOriginalQa && sim.NabelMechanicKind == 8 && sim.NabelMechanicPulse == -2;

            if (mechanic && !splitPreparation)
            {
                if (song)
                {
                    command.CancelMusePerformance = true;
                }
                else
                {
                    command.Skills = mechanicSkills;
                }

                return command;
            }

            if (MuseRules.IsPlaying(p))
            {
                command.Move = Vector2.zero;

                if (museQaPerformanceStart != m.StartTick)
                {
                    museQaPerformanceStart = m.StartTick;
                    museQaNoteKey = "";
                    museQaHadSong = song;
                }

                int note = 0;

                if (song)
                {
                    if (m.PendingScore >= 0)
                    {
                        note = m.RandomNote;
                    }
                    else if (m.Notes.Length > 0 && m.PrefixCount < m.Notes.Length)
                    {
                        note = m.Notes[m.PrefixCount];
                    }
                    else
                    {
                        var chosen = museOriginalQa ? MuseMusicRules.Scores.First(s => s.Id == museQaSelectedScore) : MuseQaScore;
                        var score = chosen.Mode == m.Mode ? chosen : MuseMusicRules.Scores.First(s => s.Mode == m.Mode);
                        note = score.Notes[0];
                    }
                }
                else if (m.Cursor < m.Notes.Length)
                {
                    // StartTick already is the recovered input-window start, not the initial cast tick.
                    float interval = m.Mode == MusePerformanceMode.Finale ? .82f : .65f;

                    if (sim.TickIndex - m.StartTick >= m.Cursor * interval * 60)
                    {
                        note = m.Notes[m.Cursor];
                    }
                }

                string key = m.StartTick + "/" + m.Mode + "/" + m.Cursor + "/" + m.PendingScore;

                if (note > 0 && museQaNoteKey != key)
                {
                    command.MuseNote = note;
                    museQaNoteKey = key;
                    FlowRecord("MuseQaNote " + key + " value=" + note);
                }

                return command;
            }

            if (museQaHadSong && museQaCompletedStart != museQaPerformanceStart)
            {
                museQaCompletedStart = museQaPerformanceStart;
                museQaSongIndex++;
                museQaHadSong = false;
                museQaNextSongTick = sim.TickIndex + 180;
            }

            string report = m.LastAwakeningTick + "/" + m.Correct + "/" + m.EncoreAvailable;

            if (report != museQaPerformanceReport)
            {
                museQaPerformanceReport = report;
                FlowRecord("MuseQaPerformance " + report + " power=" + m.Power + " groove=" + m.Groove);
            }

            if (p.AttackTime > 0 || p.JumpHeight > .01f || sim.TickIndex - museQaCastAt < 35)
            {
                return command;
            }

            var b = MuseConfirmedBuffs(p);
            SkillId desired = SkillId.Basic;
            bool splitWindow = museOriginalQa && sim.IsNabel && museQaLastMechanic == 8 && sim.NabelMechanicVulnerable;
            bool preparedSongs = (museQaScoreMask & (1 << 5 | 1 << 3)) == (1 << 5 | 1 << 3);
            bool freshRhapsody = museQaSplitPrepareTick >= 0 && m.CompletedScore == 5 && m.CompletedScoreTick >= museQaSplitPrepareTick;
            bool tempoMissing = sim.Players.Any(a => a.Hp > 0
                && a.RoomId == p.RoomId
                && MuseConfirmedBuffs(a).TempoUntil <= MuseBuffClock + 120);
            bool mainStarMissing = sim.Players.Any(a => a.Hp > 0
                && a.RoomId == p.RoomId
                && MuseConfirmedBuffs(a).MainStarUntil <= MuseBuffClock + 120);

            if (m.EncoreAvailable && m.EncoreUntilTick > sim.TickIndex && (museOriginalQa || b.AwakeningUntil - MuseBuffClock < 420))
            {
                desired = SkillId.MuseEncore;
            }
            else if (tempoMissing && p.Cooldowns[(int)SkillId.MuseLovelyTempo] <= 0)
            {
                desired = SkillId.MuseLovelyTempo;
            }
            else if (mainStarMissing && p.Cooldowns[(int)SkillId.MuseMainStar] <= 0)
            {
                desired = SkillId.MuseMainStar;
            }
            else if (museOriginalQa
                && (splitPreparation || splitWindow)
                && !freshRhapsody
                && m.LastAwakeningTick <= 0
                && m.Power >= MuseMusicRules.Scores.First(s => s.Id == 5).Cost)
            {
                museQaSelectedScore = 5;
                desired = SkillId.MuseEffectorPower;
            }
            else if (splitWindow
                && preparedSongs
                && freshRhapsody
                && !tempoMissing
                && !mainStarMissing
                && m.LastAwakeningTick <= 0
                && p.Cooldowns[(int)SkillId.MuseFinale] <= 0)
            {
                desired = SkillId.MuseFinale;
            }
            else if (!splitPreparation
                && !splitWindow
                && sim.Players.Any(a => a.RoomId == p.RoomId && a.Hp > 0 && a.Hp < a.MaxHp * .7f)
                && p.Cooldowns[(int)SkillId.MuseNightDream] <= 0)
            {
                desired = SkillId.MuseNightDream;
            }
            else if (!museOriginalQa && sim.Elapsed > 10 && m.LastAwakeningTick <= 0 && p.Cooldowns[(int)SkillId.MuseFinale] <= 0)
            {
                desired = SkillId.MuseFinale;
            }
            else if (sim.Elapsed > 4 && sim.TickIndex >= museQaNextSongTick && (!museOriginalQa || !preparedSongs))
            {
                museQaSelectedScore = (museQaScoreMask & (1 << 5)) == 0 ? 5 : 3;
                var score = museOriginalQa ? MuseMusicRules.Scores.First(s => s.Id == museQaSelectedScore) : MuseQaScore;
                var mode = score.Mode;

                if ((mode == MusePerformanceMode.Power ? m.Power : m.Groove) >= score.Cost)
                {
                    desired = mode == MusePerformanceMode.Power ? SkillId.MuseEffectorPower : SkillId.MuseEffectorGroove;
                }
            }

            if (desired == SkillId.Basic && !splitPreparation && !splitWindow)
            {
                foreach (var skill in new[]
                {
                    SkillId.MuseCultureShock,
                    SkillId.MuseStreetPerformance,
                    SkillId.MusePoppingSpectrum,
                    SkillId.MuseSoundOfMuse,
                    SkillId.MuseVivid,
                    SkillId.MusePowerForte
                })
                {
                    if (p.Cooldowns[(int)skill] <= 0 && p.Mp >= SkillBook.Get(skill).Mp)
                    {
                        desired = skill;
                        break;
                    }
                }
            }

            if (desired != SkillId.Basic && p.Mp >= SkillBook.Get(desired).Mp)
            {
                command.Skills = PlayerCommand.Bit(desired);
                museQaCastAt = sim.TickIndex;
                FlowRecord("MuseQaCast " + desired + " tick=" + sim.TickIndex);
            }
            else
            {
                command.Basic = !splitPreparation && !splitWindow;
            }

            return command;
        }

        PlayerCommand MuseOriginalDealerQa(PlayerState p, PlayerCommand command)
        {
            if (!sim.IsNabel || sim.NabelStage != 0 || sim.NabelBossPhase != 1)
            {
                return command;
            }

            // Preserve the mechanics' normal movement/parry inputs. No damage fixture or HP setter.
            if (sim.NabelMechanicKind >= 0 && !sim.NabelMechanicVulnerable)
            {
                return command;
            }

            command.Basic = false;
            command.Skills = 0;

            if (p.Hp <= 0 || sim.CinematicActive || p.AttackTime > 0 || p.JumpHeight > .01f || NabelGuard.InStance(p.Guard, sim.TickIndex))
            {
                return command;
            }

            // Assemble during FINALE, not only after Encore. A leftward arrival leaves Facing=-1;
            // the cast tick must carry a normal right-direction input before the lunging skill.
            if (museQaSplitGroggyTick >= 0 && sim.NabelMechanicVulnerable)
            {
                var waiting = (Vector2)sim.Boss.Position + new Vector2(-1.6f, 0);
                Vector2 toWaiting = waiting - (Vector2)p.Position;
                command.Run = true;
                command.Move = toWaiting.magnitude > .18f ? toWaiting.normalized : p.Facing < 0 ? new Vector2(.02f, 0) : Vector2.zero;
            }

            SkillId desired = SkillId.Basic;

            if (p.FrenzyTime <= 0 && p.Cooldowns[(int)SkillId.Frenzy] <= 0)
            {
                desired = SkillId.Frenzy;
            }
            else if (p.BerserkTime <= 0 && p.Cooldowns[(int)SkillId.Berserk] <= 0)
            {
                desired = SkillId.Berserk;
            }
            else if (museQaEncoreConfirmedTick >= 0
                && sim.TickIndex >= museQaEncoreConfirmedTick + 65
                && museQaSplitGroggyTick >= 0
                && sim.NabelMechanicVulnerable
                && sim.TickIndex < museQaSplitGroggyTick + 900)
            {
                var goal = (Vector2)sim.Boss.Position + new Vector2(-1.6f, 0);
                Vector2 delta = goal - (Vector2)p.Position;
                command.Run = true;
                command.Move = delta.magnitude > .3f ? delta.normalized : new Vector2(.02f, 0);

                if (delta.magnitude > .65f)
                {
                    return command;
                }

                // Blood Riven's early rush damage fits after the full eight-second music action.
                // This final input layer intentionally overrides the generic recording skill order.
                foreach (var skill in new[]
                {
                    SkillId.BloodRiven,
                    SkillId.BloodSnatch,
                    SkillId.FatalBlood,
                    SkillId.RampantMadness,
                    SkillId.BloodBoom,
                    SkillId.Destruction
                })
                {
                    if (p.Cooldowns[(int)skill] <= 0 && p.Mp >= SkillBook.Get(skill).Mp)
                    {
                        desired = skill;
                        break;
                    }
                }
            }

            if (desired != SkillId.Basic && sim.TickIndex - museQaCastAt >= 12)
            {
                if (desired != SkillId.Frenzy && desired != SkillId.Berserk)
                {
                    command.Run = false;
                    command.Move = Vector2.right;
                }

                command.Skills = PlayerCommand.Bit(desired);
                museQaCastAt = sim.TickIndex;
                FlowRecord("MuseQaDealerCast " + desired + " tick=" + sim.TickIndex + " encoreConfirmed=" + museQaEncoreConfirmedTick + " groggyStart=" + museQaSplitGroggyTick);
            }

            return command;
        }

        void RecordMuseQaState()
        {
            int tick = net != null && net.IsDawn ? net.Dawn.ConfirmedTick : sim.TickIndex;

            if (tick - museQaLogTick < 15)
            {
                return;
            }

            var state = net != null && net.IsDawn ? net.Dawn.ConfirmedAuditSnapshot() : sim;

            if (state == null)
            {
                return;
            }

            var muse = state.Players.FirstOrDefault(p => p.Job == CharacterJob.Muse);

            if (muse == null)
            {
                return;
            }

            if (state.NabelStage == 0
                && state.Boss.Phase == 1
                && museQaLastMechanic == 8
                && state.NabelMechanicVulnerable
                && museQaSplitGroggyTick < 0)
            {
                museQaSplitGroggyTick = state.NabelVulnerableUntilTick - 900;
            }

            if (museQaEncoreConfirmedTick < 0
                && muse.ActiveSkill == SkillId.MuseEncore
                && muse.Muse.LastAwakeningTick > 0
                && muse.Muse.EncoreUntilTick > tick
                && !muse.Muse.EncoreAvailable)
            {
                museQaEncoreConfirmedTick = tick;
            }

            var m = muse.Muse;
            string key = state.NabelStage + "/" + state.Boss.Phase + "/" + m.Mode + "/" + m.Cursor + "/" + m.Correct + "/" + m.CompletedScore + "/" + m.EncoreAvailable;

            if (tick - museQaLogTick < 60 && museQaReportKey == key)
            {
                return;
            }

            museQaLogTick = tick;
            museQaReportKey = key;
            var detail = "[MUSE_QA] confirmed=true tick=" + tick + " jobs=" + string.Join(
                ",",
                state.Players.Select(p => p.Job.ToString())) +
             " phase=" + state.NabelStage + "/" + state.Boss.Phase + " groggy=" + Mathf.Max(0, state.NabelVulnerableUntilTick - tick) +
             " mode=" + m.Mode + " cursor=" + m.Cursor + " correct=" + m.Correct + " gauges=" + m.Power + "/" + m.Groove + " encore=" + m.EncoreAvailable +
             " activeSkill=" + (int)muse.ActiveSkill + " awakeningCast=" + m.LastAwakeningTick + " encoreConfirmed=" + museQaEncoreConfirmedTick + " selectedGroggy=" + museQaSplitGroggyTick +
             " score=" + m.CompletedScore + " enhanced=" + m.CompletedScoreEnhanced + " buffs=" + string.Join(
                 ";",
                 state.Players.Select(p =>
             {
                 var b = p.MuseBuffs;
                 return p.Id + ":" + b.TempoUntil + "/" + b.AwakeningUntil + "/" + b.RhapsodyUntil;
             })) +
             " hp=" + string.Join(",", state.Players.Select(p => p.Hp.ToString("F1"))) + " boss=" + state.Boss.Hp.ToString("F0");
            Debug.Log(detail);
            FlowRecord(detail);
        }
    }
}
