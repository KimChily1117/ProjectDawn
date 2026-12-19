#nullable disable
namespace DnfRaidDemo
{
    //  Skill level = min(max level of the job's growtype or awakening, 1 + (115 - [required level]) / [required level range]); item / avatar
    //  "+1 level" options are not counted (the item worker owns them).
    //
    //  내재된 힘  skill/<job>/latentability.skl (every advanced job, same row in all five lists): [dungeon] [static data] index 12 = 80,
    //    (global 14f2497a8) -> change-status types 0xa / 0xc / 0xb (attack / cast / move); static 10 and 11 are 0.
    //  낙화태염성  skill/fighter/fallingflower.skl (Nen Master 2nd awakening passive): [change status data] [ATTACK_SPEED] / [CAST_SPEED]
    //    `levelinfo` 1 `%`; level 14 (required 75, range 3) row = 660 / 510 / 150 / 50 -> col 1 x 0.1 = +51 % attack and cast.
    //  흩날리는 천염화  skill/fighter/nenshield.skl (Nen Master 1st awakening passive): [change status data] [CAST_SPEED] `levelinfo` 4 `%`,
    //    [MOVE_SPEED] `levelinfo` 5 `%`; level 23 (required 48, range 3) row = 30000 / 400 / 20000 / 0 / 160 / 160 / 215 / 380 -> +16.0 % cast, +16.0 % move.
    //  메모라이즈  skill/mage/castspeedup.skl (Elemental Master, growtype max 1): [dungeon] level 1 row = 450 / 200 / 280 / 200, [tooltip data]
    //    "캐스팅 속도 증가 : <소수1>%" = level col 0 x 0.1 -> +45.0 % cast, added to the cast-speed stat like every other
    //    cast % (USER DECISION 2026-12-11 "원본 형태로"; until then RaidElementMemorize.cs divided the casting phases by 1.45 on top of the
    //    stat). RaidElementMemorize.cs keeps only the -20 % / -28 % columns.
    //  유명세  skill/archer/popularity.skl (Muse 1st awakening passive): "[오라 효과] 모든 속도 증가 : <소수1>%" = level col 3 x 0.1; level 23
    //    (required 48, range 3) row = 345 / 509 / 509 / 133 / 133 / 133 -> +13.3 % attack / cast / move for the Muse and for party members
    //    inside "속도 증가 효과 적용 범위" = static 0 = 1000 px. Two Muses' auras are counted once (stacking 미확인).
    //  Already in other files with the same original values: 혈십자 +10 % attack / move and its HP stages, 폭주 +30 % (RaidBerserkerBuffs),
    //    태양의 숨결 +30 % / party +15 % attack and cast (RaidNenPartyRules), 쇼타임 +56.2 % cast (RaidTestJobBuffs), 스티그마 10 % + 헤럴드 오브
    //    다크니스 5 % move while a marked enemy is in the room (RaidSimulation.cs DarkMarkActive x 1.15).
    //    scaled by the worn-piece factor; the factor and the scale global 14f2497b8 are not decoded).
    public static class RaidJobPassiveSpeed
    {
        public const float LatentAbilityMove = .08f;
        public const float NenFallingFlowerSpeed = .51f;
        public const float NenShieldCast = .16f, NenShieldMove = .16f;
        public const float MusePopularityAura = .133f, MusePopularityRangePx = 1000f;
        public const float ElementMemorizeCast = .45f;

        public static float Attack(PlayerState p) => p != null && p.Job == CharacterJob.FemaleNenMaster ? NenFallingFlowerSpeed : 0f;

        public static float Cast(PlayerState p) => p == null
            ? 0f
            : p.Job == CharacterJob.FemaleNenMaster
                ? NenFallingFlowerSpeed + NenShieldCast
                : p.Job == CharacterJob.FemaleElementalist
                    ? ElementMemorizeCast
                    : 0f;

        public static float Move(PlayerState p) => p == null
            ? 0f
            : LatentAbilityMove + (p.Job == CharacterJob.FemaleNenMaster ? NenShieldMove : 0f);
    }

    public partial class RaidSimulation
    {
        // 유명세 aura: the Muse herself, and living party members of the same room within 1000 px of a living Muse.
        public float MusePopularitySpeed(PlayerState p)
        {
            if (p == null || p.Hp <= 0 || p.Departed)
            {
                return 0f;
            }

            if (p.Job == CharacterJob.Muse)
            {
                return RaidJobPassiveSpeed.MusePopularityAura;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var m = Players[i];

                if (m.Job != CharacterJob.Muse || m.Hp <= 0 || m.Departed || m.Disconnected || m.RoomId != p.RoomId)
                {
                    continue;
                }

                var delta = m.Position - p.Position;
                float x = delta.x * RaidPcSkills.PxX, y = delta.y * RaidPcSkills.PxY;

                if (x * x + y * y <= RaidJobPassiveSpeed.MusePopularityRangePx * RaidJobPassiveSpeed.MusePopularityRangePx)
                {
                    return RaidJobPassiveSpeed.MusePopularityAura;
                }
            }

            return 0f;
        }

        // the three entry points: BeginPlayerAction (attack), CastRateBase (cast), the walk / run step (move)
        public float PassiveAttackSpeed(PlayerState p) => RaidJobPassiveSpeed.Attack(p) + MusePopularitySpeed(p);

        public float PassiveCastSpeed(PlayerState p) => RaidJobPassiveSpeed.Cast(p) + MusePopularitySpeed(p);

        public float PassiveMoveSpeed(PlayerState p) => RaidJobPassiveSpeed.Move(p) + MusePopularitySpeed(p);
    }
}
