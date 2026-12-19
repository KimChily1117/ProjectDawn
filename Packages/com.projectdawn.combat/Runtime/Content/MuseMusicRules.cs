#nullable disable
using System;

namespace DnfRaidDemo
{
    public enum MuseMusicResultKind
    {
        Ignored, Progress, FixedComplete, SongComplete, SongFailed, AwakeningNote
    }

    public readonly struct MuseMusicResult
    {
        public readonly MuseMusicResultKind Kind;
        public readonly int ScoreId, Cost;
        public readonly bool Enhanced, UsedAdlib, Correct;

        public MuseMusicResult(MuseMusicResultKind kind, int scoreId = -1, bool enhanced = false,
            int cost = 0, bool usedAdlib = false, bool correct = false)
        {
            Kind = kind;
            ScoreId = scoreId;
            Enhanced = enhanced;
            Cost = cost;
            UsedAdlib = usedAdlib;
            Correct = correct;
        }
    }

    // Original recipes: MuseScoreInfo.etc / MuseScoreNoteSkillInfo.etc.
    // Timing and resources are authoritative ticks/bars; this class never applies party buffs.
    public static class MuseMusicRules
    {
        public const int TicksPerSecond = 60;
        public const int FixedInputTicks = 5 * TicksPerSecond;
        public const int RandomInputTicks = 3 * TicksPerSecond;
        public const int AdlibCooldownTicks = 30 * TicksPerSecond;

        // Note 1 = quarter, 2 = eighth, 3 = sixteenth. Score IDs preserve the source ETC.
        public static readonly MuseScore[] Scores =
        {
            new MuseScore(1, "Refresh", "기분 전환", MusePerformanceMode.Groove, 0, 2, 2),
            new MuseScore(2, "FeelRubato", "내 마음은 루바토", MusePerformanceMode.Groove, 2, 1, 1, 2, 3),
            new MuseScore(3, "SweetCantabile", "달콤한 칸타빌레", MusePerformanceMode.Groove, 5, 3, 2, 1),
            new MuseScore(4, "FeelHappy", "해피한 기분", MusePerformanceMode.Power, 15, 1, 1),
            new MuseScore(5, "AdrenalinRhapsody", "아드레날린 랩소디", MusePerformanceMode.Power, 12, 2, 2, 1, 3),
            new MuseScore(6, "LuckyCrescendo", "럭키 크레센도", MusePerformanceMode.Power, 20, 3, 1, 2)
        };

        public static void Begin(MusePerformanceState state, MusePerformanceMode mode, int tick,
            int randomNote, int[] awakeningNotes)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (mode != MusePerformanceMode.Power && mode != MusePerformanceMode.Groove &&
                            mode != MusePerformanceMode.OnTheStage && mode != MusePerformanceMode.Finale)
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }

            if (IsSong(mode) && !ValidNote(randomNote))
            {
                throw new ArgumentOutOfRangeException(nameof(randomNote));
            }

            if (!IsSong(mode))
            {
                if (awakeningNotes == null)
                {
                    throw new ArgumentNullException(nameof(awakeningNotes));
                }

                foreach (int note in awakeningNotes)
                {
                    if (!ValidNote(note))
                    {
                        throw new ArgumentOutOfRangeException(nameof(awakeningNotes));
                    }
                }
            }

            state.Mode = mode;
            state.StartTick = tick;
            // The battle layer sets the awakening performance deadline from its animation clock.
            state.UntilTick = IsSong(mode) ? tick + FixedInputTicks : 0;
            state.PrefixCount = 0;
            state.PendingScore = -1;
            state.Cursor = 0;
            state.Correct = 0;
            state.RandomNote = randomNote;
            state.Notes = IsSong(mode) ? Array.Empty<int>() : (int[])awakeningNotes.Clone();
            // Gauge, Adlib cooldown and Encore state deliberately survive a new performance.
        }

        public static MuseMusicResult Feed(MusePerformanceState state, int note, int tick)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (!IsActive(state.Mode))
            {
                return Ignored();
            }

            if (Expired(state, tick))
            {
                return Timeout(state, tick);
            }

            if (tick < state.StartTick || !ValidNote(note))
            {
                return Ignored();
            }

            if (!IsSong(state.Mode))
            {
                if (state.Cursor >= state.Notes.Length)
                {
                    return Ignored();
                }

                bool correct = note == state.Notes[state.Cursor];
                bool adlib = !correct && TryAdlib(state, tick);
                correct |= adlib;
                state.Cursor++;

                if (correct)
                {
                    state.Correct++;
                }

                // Dawn policy: every valid input advances one awakening slot, including mistakes.
                // Original native mistake progression and maximum note count remain unverified.
                return new MuseMusicResult(MuseMusicResultKind.AwakeningNote,
                    usedAdlib: adlib, correct: correct);
            }

            if (state.PendingScore >= 0)
            {
                bool correct = note == state.RandomNote;
                bool adlib = !correct && TryAdlib(state, tick);
                correct |= adlib;
                state.Cursor++;

                if (correct)
                {
                    state.Correct++;
                }

                return CompleteSong(state, correct, adlib);
            }

            MuseScore score;

            if (state.PrefixCount == 0)
            {
                score = FirstNoteScore(state.Mode, note);

                if (score == null || Gauge(state) < score.Cost)
                {
                    return Fail(state);
                }

                state.Notes = (int[])score.Notes.Clone();
            }
            else
            {
                score = SelectedScore(state);

                if (score == null || state.PrefixCount >= score.Notes.Length)
                {
                    return Fail(state);
                }
            }

            bool matched = note == score.Notes[state.PrefixCount];
            bool usedAdlib = !matched && TryAdlib(state, tick);

            if (!matched && !usedAdlib)
            {
                return Fail(state);
            }

            state.PrefixCount++;
            state.Cursor = state.PrefixCount;
            state.Correct++;

            if (state.PrefixCount < score.Notes.Length)
            {
                return new MuseMusicResult(MuseMusicResultKind.Progress, score.Id,
                                usedAdlib: usedAdlib, correct: true);
            }

            state.PendingScore = score.Id;
            state.UntilTick = tick + RandomInputTicks;
            // Dawn policy: settle the base effect when the extra random note resolves, not twice.
            return new MuseMusicResult(MuseMusicResultKind.FixedComplete, score.Id,
                usedAdlib: usedAdlib, correct: true);
        }

        public static MuseMusicResult Timeout(MusePerformanceState state, int tick)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (!IsActive(state.Mode) || !Expired(state, tick))
            {
                return Ignored();
            }

            if (IsSong(state.Mode))
            {
                return state.PendingScore >= 0 ? CompleteSong(state, false, false) : Fail(state);
            }

            state.Mode = MusePerformanceMode.None;
            // Preserve Cursor/Correct for the battle layer to grant earned Encore eligibility.
            return Ignored();
        }

        private static MuseMusicResult CompleteSong(MusePerformanceState state, bool enhanced, bool adlib)
        {
            MuseScore score = FindScore(state.PendingScore);

            if (score == null || score.Mode != state.Mode || Gauge(state) < score.Cost)
            {
                return Fail(state);
            }

            if (state.Mode == MusePerformanceMode.Power)
            {
                state.Power -= score.Cost;
            }
            else
            {
                state.Groove -= score.Cost;
            }

            state.Mode = MusePerformanceMode.None;
            // Original extra-note charge is unresolved. Dawn charges the fixed recipe once only.
            return new MuseMusicResult(MuseMusicResultKind.SongComplete, score.Id,
                enhanced, score.Cost, adlib, enhanced);
        }

        private static MuseMusicResult Fail(MusePerformanceState state)
        {
            int id = state.PendingScore;

            if (id < 0)
            {
                MuseScore selected = SelectedScore(state);

                if (selected != null)
                {
                    id = selected.Id;
                }
            }

            state.Mode = MusePerformanceMode.None;
            return new MuseMusicResult(MuseMusicResultKind.SongFailed, id);
        }

        private static bool TryAdlib(MusePerformanceState state, int tick)
        {
            if (tick < state.AdlibReadyTick)
            {
                return false;
            }

            state.AdlibReadyTick = tick + AdlibCooldownTicks;
            return true;
        }

        private static MuseScore FirstNoteScore(MusePerformanceMode mode, int note)
        {
            foreach (MuseScore score in Scores)
            {
                if (score.Mode == mode && score.Notes[0] == note)
                {
                    return score;
                }
            }

            return null;
        }

        private static MuseScore FindScore(int id)
        {
            foreach (MuseScore score in Scores)
            {
                if (score.Id == id)
                {
                    return score;
                }
            }

            return null;
        }

        private static MuseScore SelectedScore(MusePerformanceState state)
        {
            if (state.Notes == null || state.Notes.Length == 0)
            {
                return null;
            }

            MuseScore score = FirstNoteScore(state.Mode, state.Notes[0]);

            if (score == null || score.Notes.Length != state.Notes.Length)
            {
                return null;
            }

            for (int i = 0; i < score.Notes.Length; i++)
            {
                if (score.Notes[i] != state.Notes[i])
                {
                    return null;
                }
            }

            return score;
        }

        private static int Gauge(MusePerformanceState state) =>
            state.Mode == MusePerformanceMode.Power ? state.Power : state.Groove;

        private static bool IsSong(MusePerformanceMode mode) =>
            mode == MusePerformanceMode.Power || mode == MusePerformanceMode.Groove;

        private static bool IsActive(MusePerformanceMode mode) => IsSong(mode) ||
            mode == MusePerformanceMode.OnTheStage || mode == MusePerformanceMode.Finale;

        private static bool Expired(MusePerformanceState state, int tick) =>
            state.UntilTick > 0 && tick >= state.UntilTick;

        private static bool ValidNote(int note) => note >= 1 && note <= 3;

        private static MuseMusicResult Ignored() => new MuseMusicResult(MuseMusicResultKind.Ignored);
    }
}
