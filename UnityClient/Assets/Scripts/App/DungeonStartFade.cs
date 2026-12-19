namespace DnfRaidDemo
{
    // 2026-12-12 transition (user: "출발할때도 마을에서 던전으로 이어지는 효과있는데 그거 분석해서 넣어주고"). The original's town -> dungeon
    //     Common/Etc/MonoLayer.img frame 0 (a 40 x 40 black texel, read from the NPK) tinted (A << 24) | 0xFFFFFF, A = 255 -> 0 linear over
    //     never run it either.
    //   미확인: which [dungeon type] strings are 0x5d / 0x94 (the string -> enum step was not found), so every raid uses the 300 ms curve; the
    //   return to town keeps the 0.35 s fade-in (it is not CNRDDungeon's fade).
    internal static class DungeonStartFade
    {
        public const float Seconds = .3f;
        public const float LongSeconds = 2f;    // types 0x5d / 0x94 (미확인 which) -- not used

        // MonoLayer #0 alpha (0..1) at `t` seconds after the arrival
        public static float Alpha(float t) => t <= 0f ? 1f : t >= Seconds ? 0f : 1f - t / Seconds;
    }
}
