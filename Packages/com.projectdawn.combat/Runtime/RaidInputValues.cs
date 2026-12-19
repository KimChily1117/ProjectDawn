namespace ProjectDawn.Combat
{
    /// <summary>Wire-level domains, before a host may propose an authenticated action.</summary>
    public static class RaidInputValues
    {
        public const int MaxSkillCount = 63;

        public static bool IsSkillMask(long value, int skillCount) =>
            value >= 0 && skillCount > 0 && skillCount <= MaxSkillCount &&
            (skillCount == MaxSkillCount || value < (1L << skillCount));

        public static bool IsInt32(long value) => value >= int.MinValue && value <= int.MaxValue;
    }
}
