namespace DnfRaidDemo
{
    // Shared by host calculation, server replay and client prediction.
    // Jump physics, boss warnings and awakening cutscenes keep their authored clocks.
    public static class RaidActionTempo
    {
        public const float WalkSpeed = 5.5f;
        public const float RunSpeed = 8f;
        public const float AttackMoveSpeed = 0f;
        public const float NormalActionRate = 1.12f;
        // 2026-12-03 user: "넨마, 버서커 스킬이 너무 빨라서 ... 25프로정도 줄여달라, 모션이 다 빨라 / 몬스터는 지금 템포가 맞음":
        //  every player skill / attack / cast motion (body, hit timing and the effects that follow ActionRate) runs at x0.75.
        //  Awakenings keep their authored real-time schedule (cut-ins). Monsters are untouched. PROJECT_DAWN_PLAYER_TEMPO overrides (1 = old speed).
        public static float PlayerTempo = ReadTempo();

        static float ReadTempo()
        {
            float r;
            return float.TryParse(
                System.Environment.GetEnvironmentVariable("PROJECT_DAWN_PLAYER_TEMPO"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out r)
                && r > .05f
                && r < 4f
                ? r
                : .75f;
        }

        public static float Rate(SkillId skill, float equipmentRate) =>
            skill == SkillId.BloodRiven
                ? 2f * PlayerTempo
                : SkillBook.Get(skill).Tier > 0 ? 1f : equipmentRate * NormalActionRate * PlayerTempo;
    }
}
