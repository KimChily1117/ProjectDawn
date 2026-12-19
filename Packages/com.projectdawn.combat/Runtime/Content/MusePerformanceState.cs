using System;
namespace DnfRaidDemo
{
    public enum MusePerformanceMode
    {
        None, Power, Groove, OnTheStage, Finale, Encore
    }

    [Serializable]
    public sealed class MusePerformanceState
    {
        public MusePerformanceMode Mode;
        public int StartTick, UntilTick, Power = 10, Groove = 10, PrefixCount, PendingScore = -1;
        public int[] Notes = Array.Empty<int>();
        public int Cursor, Correct, RandomNote, AdlibReadyTick, LastResourceAction = -1, LastResourceHit = -1;
        public int EncoreUntilTick, EncoreDurationTicks, EncoreSourceSkill, LastAwakeningTick;
        public int AwakeningBuffTick, AwakeningEndTick;
        public bool AwakeningBuffApplied;
        public int CompletedScore, CompletedScoreTick;
        public bool CompletedScoreEnhanced;
        public bool EncoreAvailable;
        // 2026-12-02 On the Stage cool time trim (SoundOfMuse_vp1/vp2_explain): seconds trimmed in the current cool time cycle (cap 25), tick of the next Sensation trigger
        public float StageCdTrimmed;
        public int SensationReadyTick;
        public float LastAwakeningStrength, LastAwakeningSpeed;
        // Character sheet values are Dawn's starting loadout. Original native stat formula is not recovered.
        public float Spirit = 2500, Strength = 1000, Intelligence = 1000;

        public MusePerformanceState Clone()
        {
            var c = (MusePerformanceState)MemberwiseClone();
            c.Notes = (int[])Notes.Clone();
            return c;
        }
    }

    [Serializable]
    public sealed class MusePartyBuffState
    {
        public int TempoUntil, TempoSource = -1, AwakeningUntil, AwakeningSource = -1;
        public float TempoStrength, TempoAttack, AwakeningStrength, AwakeningSpeed;
        public float TempoSelfDamage;
        public int RhapsodyUntil, SpeedUntil, RangeUntil, ShieldUntil, HealUntil, NextHealTick, ResistUntil;
        public int MainStarUntil;
        public float MainStarMaxHpBonus;
        public float SpeedBonus, RangeBonus, ShieldHp, HealFraction;

        public MusePartyBuffState Clone() => (MusePartyBuffState)MemberwiseClone();
    }

    public sealed class MuseScore
    {
        public readonly int Id;
        public readonly string Key, Name;
        public readonly MusePerformanceMode Mode;
        public readonly int[] Notes;
        public readonly int DurationTicks;
        public int Cost => Notes.Length;

        public MuseScore(int id, string key, string name, MusePerformanceMode mode, int seconds, params int[] notes)
        {
            Id = id;
            Key = key;
            Name = name;
            Mode = mode;
            DurationTicks = seconds * 60;
            Notes = notes;
        }
    }
}
