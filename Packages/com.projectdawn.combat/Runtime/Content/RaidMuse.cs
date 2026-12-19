#nullable disable
using System;
using System.Linq;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public enum CharacterJob
    {
        Berserker = 0, Muse = 1, FemaleDarkTemplar = 2, FemaleElementalist = 3, FemaleNenMaster = 4
    }

    public static partial class MuseRules
    {
        // The native spirit/stat/independent-attack resolver has NOT been recovered.
        public const int PowerDurationTicks = 18000, SpeedDurationTicks = 900;
        public const float PowerBonus = .20f, SpeedBonus = .20f, HealFraction = .20f;
        // v208 (user 2026-11-19 "원본 값 그대로 (1.28배)"): the Dawn awakening scale (x24, v207 and earlier) is removed -- each awakening
        //  applies its own original amplification (Research/muse-awakening-20261119.md): On the Stage Lv12 strength 366.8 + speed .195,
        //  Finale (1st-awakening link) Lv1 = 109 % strength / 100 % speed of On the Stage. Unconfirmed, kept as before (research 미확인 1/2):
        //  the spirit/2500 factor on the awakenings, and the chosen levels (Stage Lv12, Finale Lv1, Tempo Lv1).
        public const float DawnStatDivisor = 250f, DawnSpiritReference = 2500f;
        public const float DawnAttackPointsPerUnit = 10f;
        public const int FinaleTicks = 2100, StageTicks = 1500, FinaleCooldownTicks = 16200, StageCooldownTicks = 9600;
        public const float SourceStageStrengthLevel12 = 366.8f, SourceStageSpeedLevel12 = .195f, SourceFinaleRateLevel1 = 1.09f;
        // Original awakening buffs (onthestage.skl Lv12 col3 x .1 / col1 x .1 %; finalespecialstory.skl Lv1 col2 % / col4 %). The 2nd awakening
        //  INTRO has no buff in the original; the 2nd-awakening-linked FINALE (24 %, 20 s, stacks with On the Stage) is not implemented.
        public const float SourceFinaleSpeedRateLevel1 = 1f;

        public static float AwakeningStrength(SkillId skill, float spiritScale) => SourceStageStrengthLevel12 * (skill == SkillId.MuseFinale
            ? SourceFinaleRateLevel1
            : 1f) * spiritScale;

        public static float AwakeningSpeed(SkillId skill) => SourceStageSpeedLevel12 * (skill == SkillId.MuseFinale
            ? SourceFinaleSpeedRateLevel1
            : 1f);
        public const float SourceTempoStrengthLevel1 = 163.8497f, SourceTempoAttackLevel1 = 38.46906f;
        // FeastOfSound Lv1 col5, Popularity Lv23 col0, BrandNew Lv14 col1, EpisodeOfHarmony Lv7 col0.
        // Episode excludes source indices 3, 6 and 7, outside the currently playable Muse profession kit.
        public const float ProfessionDamage = 1.15f * 1.345f * 1.50f * 1.32f;

        public static float PassiveDamage(SkillId id) => id == SkillId.Basic || IsPlayable(id) ? ProfessionDamage : 1f;

        public static bool ValidJob(CharacterJob job) => job >= CharacterJob.Berserker && job <= CharacterJob.FemaleNenMaster;

        public static bool IsPlayable(SkillId skill) => (int)skill >= 24 && (int)skill <= 48;

        public static bool IsAwakening(SkillId s) => s == SkillId.MuseOnTheStage || s == SkillId.MuseFinale || s == SkillId.MuseIntro;

        public static bool IsPlaying(PlayerState p) => p.Job == CharacterJob.Muse && p.Muse.Mode != MusePerformanceMode.None;

        public static float SpiritScale(PlayerState p) => Math.Max(0, p.Muse.Spirit) / DawnSpiritReference;

        public static float DamageMultiplier(PlayerState p, int tick, bool physical = false, float areaStat = 0f, bool independent = false)
        {
            if (p.Hp <= 0 || p.Departed)
            {
                return 1;
            }

            var b = p.MuseBuffs;
            StatBuffs(p, tick, out float tempo, out float strength, out float attack);

            if (tempo == 0 && strength == 0)
            {
                return 1f;
            }

            RaidPcLoadout.AttackStats(p, physical, out var weapon, out var baseStat, independent);
            return (1 + strength / (DawnStatDivisor + Math.Max(
                0,
                baseStat + areaStat))) * (1 + attack / Math.Max(1f, weapon)) * (b.TempoUntil > tick
                ? 1 + b.TempoSelfDamage
                : 1); // 2026-12-02 r2: Adrenalin Rhapsody = adrenalinrhapsody.skl [static data] 5 1000 12000 100 -> 12 s, 1000 px, Lovely Tempo effect +10.0 % (the x1.1 on strength / attack above); no other damage effect in the data; the Muse own TempoSelfDamage is NOT amplified (unproven)
        }

        // the stat points a Muse buff adds right now: 러블리 템포 (x1.1 under 아드레날린 랩소디) + 온 더 스테이지 / 피날레 -> 힘·지능 (strength) and
        //  공격력 (attack). Used by DamageMultiplier and, for display, by the 캐릭터 정보 window (2026-12-11).
        public static void StatBuffs(PlayerState p, int tick, out float tempo, out float strength, out float attack)
        {
            var b = p.MuseBuffs;
            tempo = b.TempoUntil > tick ? (b.RhapsodyUntil > tick ? 1.1f : 1f) : 0;
            strength = b.TempoStrength * tempo + (b.AwakeningUntil > tick ? b.AwakeningStrength : 0);
            attack = b.TempoAttack * tempo;
        }

        public static float SpeedMultiplier(PlayerState p, int tick) => p.Hp > 0 && !p.Departed
            ? 1 + (p.MuseBuffs.SpeedUntil > tick ? p.MuseBuffs.SpeedBonus : 0) + (p.MuseBuffs.AwakeningUntil > tick
                ? p.MuseBuffs.AwakeningSpeed
                : 0)
            : 1;

        public static float RangeMultiplier(PlayerState p, int tick) => p.MuseBuffs.RangeUntil > tick ? 1 + p.MuseBuffs.RangeBonus : 1;
        public static readonly SkillDef Basic = new SkillDef
        {
            Id = SkillId.Basic,
            Key = "muse_basic",
            Name = "뮤즈 기본 공격",
            Clip = "muse_basic",
            Kind = SkillKind.Basic,
            Cooldown = .36f,
            Lock = .24f,
            Duration = .36f,
            Hits = new[] { new HitSpec
            {
                Delay = .13f/*v152 'CreateArrowMuse' 230 of 640 ms (museattack1) on the Dawn .36 s action*/,
                Offset = new RaidVector(.7f, 0),
                Half = new RaidVector(.38f, .45f),
                Velocity = new RaidVector(11, 0),
                Active = .65f,
                Recovery = .1f,
                Damage = RaidSkillRates.MuseBasic/*2026-11-20 original % (was Dawn 48)*/} }
        };
    }

    public partial class RaidSimulation
    {
        public void ConfigureJobs(CharacterJob[] jobs)
        {
            if (TickIndex != 0)
            {
                throw new InvalidOperationException("Jobs are fixed after encounter entry");
            }

            if (jobs == null || jobs.Length != Players.Count || jobs.Any(j => !MuseRules.ValidJob(j)))
            {
                throw new ArgumentException("Invalid job roster", nameof(jobs));
            }

            Jobs = (CharacterJob[])jobs.Clone();

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.Job = jobs[i];
                p.Muse = new MusePerformanceState();
                p.MuseBuffs = new MusePartyBuffState();
                p.RestoredNenTiger = p.Job == CharacterJob.FemaleNenMaster; // Female White Tiger is learned and automatically cast at dungeon entry.
                p.FrenzyTime = p.BerserkTime = p.OverkillTime = p.OverkillAge = 0;

                if (AutoBuffs && p.Job == CharacterJob.FemaleNenMaster)
                {
                    // 2026-12-11 태양의 숨결 (lighttoleranceup.skl): "던전 입장 및 사망 후 부활 시 자동으로 시전", dungeon duration column 0 (no end)
                    //  -> the Nen Master's own +30 % attack / cast speed from the start (party members still get theirs at a cast)
                    p.RestoredNenSunSource = p.Id + 1;
                }

                if (AutoBuffs && p.Job == CharacterJob.Berserker)
                {
                    p.FrenzyTime = SkillBook.Get(SkillId.Frenzy).BuffSeconds;
                    p.BerserkTime = SkillBook.Get(SkillId.Berserk).BuffSeconds;
                }

                RaidPcLoadout.SetManaCapacity(p, RaidPcLoadout.BaseMana(p.Job));

                if (PcLoadout)
                {
                    RaidPcLoadout.Apply(p); // v140
                }
            }

            // v209 (user 2026-11-19 "버퍼없이 들어가면 솔플만 가능. (1인 비율로 조장)" -> "HP를 인원 × 1인 HP로"): the boss HP depends on the
            //  roster, so it is decided here, once the real jobs are known (Start ran before with the default all-Berserker roster). TickIndex is 0.
            Boss.Hp = Boss.MaxHp = IsNabel ? NabelStageHp() : IsTraining ? TrainingBossHp() : IsErgon ? ErgonBossHp() : EntryBakalBossHp();
        }

        // PC equipment round 2 (2026-11-19): each fighter's chosen set / weapon (0 = job default), fixed at entry like the jobs
        public void ConfigureLoadouts(int[] sets, int[] weapons)
        {
            if (TickIndex != 0)
            {
                throw new InvalidOperationException("Loadouts are fixed after encounter entry");
            }

            if (sets == null || weapons == null || sets.Length != Players.Count || weapons.Length != Players.Count)
            {
                throw new ArgumentException("Invalid loadout roster");
            }

            for (int i = 0; i < Players.Count; i++)
            {
                PcSets[i] = sets[i];
                PcWeapons[i] = weapons[i];
                var p = Players[i];
                p.PcSetId = sets[i];
                p.PcWeaponId = weapons[i];

                if (PcLoadout)
                {
                    RaidPcLoadout.Apply(p);
                }
            }
        }

        // v209: true when the entry roster holds a buffer job (RaidBalance.IsBuffer: Muse). Jobs is fixed at entry and kept through disconnects.
        public bool PartyHasBuffer => RaidBalance.HasBuffer(
            BattlePartyJobs,
            BattlePartySize); // 2026-12-06 owner party only (interfere, user decision 2); == Jobs / Players.Count for one party
        long EntryBakalBossHp() => RaidHp.FromTable(RaidBalance.BossHp(
            BattlePartySize,
            PartyHasBuffer) * RaidBalance.BakalSoloHpFactor(BattlePartySize) * QaBossHpScale); // 2026-12-11 integer HP: the float table product, rounded once // v214q QA only, 1 unless PROJECT_DAWN_QA_BOSS_HP_SCALE; 2026-12-01 solo x .7
    }
}
