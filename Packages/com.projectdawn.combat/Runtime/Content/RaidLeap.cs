#nullable disable
using System.Collections.Generic;
namespace DnfRaidDemo
{
    // 2026-12-10 (user: "도약으로 뛰는 높이 올라가는거나 이런것도 구현하면 좋겠어"): 도약 (Leap) for the Berserker and the Muse, the same
    //  common skill the restored jobs already have (darktemplar_175 / elementalist_175 / nenmaster_175, Tools/BuildTestJobCombat.py).
    //  Source: skill/swordman/jumppowerup.skl = skill/archer/jumppowerup.skl (byte-identical text, Research/closing-20261208/dump):
    //   [buff skill], [type] [active], [maximum level] 1, [consume MP] 13 44, [casting time] 400, [cool time] 5000, [executable states]
    //   [stand] [dash], [command] (UP) , (BUFF), [static data] 200 (= the tooltip's "점프력이 20%% 향상"), [level info] 1 20000 (20 s),
    //   special feature "스킬키 재입력 시 도약 효과 종료". The cast body is the .chr [buff motion] (swordman Animation/Summon2.ani 600 ms, archer
    //   Animation/Buff.ani 320 ms), imported in 051dae29 (Tools/ImportBerserkerPcSkills.py leap / muse_leap, manifest castStretch): the client
    //   setStatus(8 = JUMP POWER, fixed, [static data] 200); procStatus case 8 adds 200 to the jump power base -> the jump's launch
    //   vz = 4000 x (jump power + 200) / 2584 px/s. Berserker 430 -> 630: apex 155.5 -> 333.7 px, 0.93 -> 1.37 s; Muse 440 -> 640:
    //   140.6 -> 297.4 px. The tooltip's "20%%" is only text (200 is not a per-mille rate in the engine).
    public static class RaidLeap
    {
        // Controls bits: the retired prototype ids 21 / 22 (SkillBook.Available refuses them, so no job claims these bits); every bit from 60
        //  up is taken for both jobs (60 백스텝, 61 퀵 스탠딩, 62 파동검 지열).
        public const int BerserkerBit = 21, MuseBit = 22;
        public const float CastSeconds = .4f, BuffSeconds = 20f, Bonus = .2f, Mp = 13f, Cooldown = 5f;

        // jumppowerup.skl [static data] 200 (identical in all 18 job folders): flat jump power points added while the buff runs
        public const int JumpPowerPoints = 200;

        internal static void Register(List<SkillDef> skills)
        {
            skills.Add(Make(SkillId.BerserkerLeap, CharacterJob.Berserker, "leap", "공통 스킬", "skill/swordman/jumppowerup.skl", BerserkerBit));
            skills.Add(Make(SkillId.MuseLeap, CharacterJob.Muse, "muse_leap", "공통 스킬", "skill/archer/jumppowerup.skl", MuseBit));
        }

        static SkillDef Make(SkillId id, CharacterJob job, string key, string group, string source, int bit) => new SkillDef
        {
            Id = id,
            OwnerJob = job,
            InputIndex = bit,
            ReservedInputIndex = bit,
            Key = key,
            Name = "도약",
            Group = group,
            SourcePath = source,
            SourceListIndex = 175,
            Kind = SkillKind.Buff,
            Clip = null, // no sim clip: the client draws the imported [buff motion] stretched to the 400 ms cast (051dae29)
            Icon = key,
            Slot = "",
            Duration = CastSeconds,
            Lock = CastSeconds,
            Mp = Mp,
            Cooldown = Cooldown,
            BuffSeconds = BuffSeconds,
            JumpPowerBonus = Bonus,
            Description = "일정 시간 동안 점프력이 20% 향상된다.\n도약 효과가 지속되는 동안 스킬키를 재입력하면 종료된다."
        };
    }
}
