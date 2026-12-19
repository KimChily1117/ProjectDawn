#nullable disable
namespace DnfRaidDemo
{
    // 2026-11-21 round 6 (user: 나벨 1페이즈 보스 몸체 동작 먼저). Phase-1 body clip = the BASE ANI of the action that starts (client
    //  RaidDemoApp.NabelP1Body.cs, art Tools/ImportNabelP1Body.py). The phase-2 fields NabelBodyClip / NabelBodyClipTick (checkpointed, in the
    //  live display list) carry it with codes that cannot meet the phase-2 indices 0..10: 1000 + attack_N, 2000 + etc_N, P1BodyGroggy =
    //  the GROGGY group (etc_59 -> etc_60 loop -> etc_61, drawn on NabelVulnerableUntilTick).
    //  Set at: etc_44 (weather change), attack_28 / 36 / 0, 혹한의 회랑 SmSet (attack_4, etc_1, 70..79, 37) and its success groggy,
    //  서리 태풍 attack_7 / attack_2 / etc_7 and its success groggy.
    //  attack_28: frame 15 (1800 ms) restarts the action twice (o:att_28_repeat_max 3): NabelP1BodyAgeMs maps the clip clock.
    public partial class RaidSimulation
    {
        public const int P1BodyAttack = 1000, P1BodyEtc = 2000, P1BodyGroggy = 2059, P1Att28RewindMs = 1800;

        void PlayNabelP1Body(int code)
        {
            NabelBodyClip = code;
            NabelBodyClipTick = TickIndex;
        }

        public static float NabelP1BodyAgeMs(int clip, float ageMs)
        {
            if (clip == P1BodyAttack + 28 && ageMs >= 0 && ageMs < 2 * P1Att28RewindMs)
            {
                return ageMs % P1Att28RewindMs;
            }

            if (clip == P1BodyAttack + 28 && ageMs >= 2 * P1Att28RewindMs)
            {
                return ageMs - 2 * P1Att28RewindMs;
            }

            return ageMs;
        }
    }
}
