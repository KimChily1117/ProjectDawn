#nullable disable
namespace DnfRaidDemo
{
    // v139 (user 2026-11-12: "버프(폭주, 패시브) ... 다 가지고오자"; "원작 그대로 적용", "원작 속도 버프 적용"): the Berserker's buffs and passives with
    //  the PC .skl [level info] values at the skill's Berserker master level ([growtype maximum level] growtype 3) capped by what a level-115
    //  character can learn (required level + range), columns named by the .skl [skill option tooltip] (Skill.kor.str *_level_property):
    //   프렌지 Frenzy.skl L20       basic / skill attack +20.0 % (col 25), job-skill cool time -10 % (static 7, awakenings excluded)
    //   폭주 Reckless.skl L10       basic / skill attack +52.0 % (col 7), attack speed +30 % (col 5), move speed +30 % (col 4), phys. defence -5 % (col 1)
    //   혈십자 PinchPowerUp.skl L10 skill attack +46.7 % (col 18), attack / move speed +10 % (col 19 / 20); at HP <= 70 / 60 / 50 % (static 0 / 9 / 10)
    //                               attack and move speed +13 / +15.2 / +17.4 % more (col 2-3 / 6-7 / 10-11)
    //   블러드 인카넷 BloodInkanet.skl L14 +50 % (col 16)   갈증 Sacrifice.skl L10 +20 % (col 18; cast on entering a dungeon with Inkanet)
    //   무자비 Mercilessness.skl L7 +32 % (col 0)   찰나의 깨달음 InstantRealization3.skl L7 +14 %   내딛는 한걸음 TemporaryRealization3.skl L7 +8 %
    //  Scope (explain texts): Frenzy / Inkanet / Sacrifice / Mercilessness / the realizations raise "기본 공격과 붕산격, 고어 크로스를 포함한 버서커의 전직 계열
    //  스킬"; Reckless "기본/스킬 공격력" (every attack); Pinch "스킬 공격력" (skills, not the basic attack). They multiply (DNF stacks attack
    //  increases multiplicatively). Not modelled: HP costs (Frenzy 750 / 300 per 10 s, Sacrifice), hit rate / hit recovery / evasion,
    //  INT and magic defence, 각성의 실마리 (+14 % to one chosen awakening -- needs the choice), 사무치는 광기 / 다이하드 (active skills to add).
    public static class RaidBerserkerBuffs
    {
        public const float Frenzy = 1.20f,
            Reckless = 1.52f,
            Pinch = 1.467f,
            Inkanet = 1.50f,
            Sacrifice = 1.20f,
            Mercilessness = 1.32f,
            Instant = 1.14f,
            Temporary = 1.08f;
        public const float FrenzyCooldown = .9f, RecklessSpeed = .30f, RecklessDefence = .95f, PinchSpeed = .10f;
        static readonly float[] PinchHp = { .70f, .60f, .50f }, PinchStageSpeed = { .13f, .152f, .174f };

        public static bool IsToggle(SkillId skill) => skill == SkillId.Frenzy || skill == SkillId.Berserk;

        public static bool IsActive(PlayerState p, SkillId skill) => p != null && p.Job == CharacterJob.Berserker
         && (skill == SkillId.Frenzy && p.FrenzyTime > 0f || skill == SkillId.Berserk && p.BerserkTime > 0f);

        // the Berserker's job line: basic attack, its subclass skills and the two common skills the texts name (Hop Smash, Gore Cross)
        public static bool JobSkill(SkillId id) => id == SkillId.Basic || id == SkillId.HopSmash || id == SkillId.GoreCross
         || (int)id < 21 && id != SkillId.Dash && id != SkillId.Frenzy && id != SkillId.Berserk;

        // passives that are always on for a level-115 Berserker
        public static float Passive(SkillId id)
        {
            float m = 1f;

            if (JobSkill(id))
            {
                m *= Inkanet * Sacrifice * Mercilessness * Instant * Temporary;
            }

            if (id != SkillId.Basic)
            {
                m *= Pinch;
            }

            return m;
        }

        public static float DamageMul(PlayerState p, SkillId id)
        {
            if (p == null || p.Job != CharacterJob.Berserker)
            {
                return 1f;
            }

            return Passive(id) * (p.FrenzyTime > 0f && JobSkill(id) ? Frenzy : 1f) * (p.BerserkTime > 0f ? Reckless : 1f);
        }

        public static float CooldownMul(PlayerState p, SkillId id)
        {
            if (p == null || p.Job != CharacterJob.Berserker || p.FrenzyTime <= 0f || !JobSkill(id))
            {
                return 1f;
            }

            var def = SkillBook.Get(id);
            return def != null && def.Tier > 0 ? 1f : FrenzyCooldown;
        }

        static float PinchStage(PlayerState p)
        {
            if (p.VpPinchTime > 0f)
            {
                return PinchStageSpeed[PinchStageSpeed.Length - 1]; // v141 Blood Boom VP1: stage 3 for 20 s
            }

            float hp = p.MaxHp > 0f ? p.Hp / p.MaxHp : 1f, extra = 0f;

            for (int i = 0; i < PinchHp.Length; i++)
            {
                if (hp <= PinchHp[i])
                {
                    extra = PinchStageSpeed[i];
                }
            }

            return extra;
        }

        // attack / move speed added to the equipment scale (DNF adds speed percentages)
        public static float SpeedBonus(PlayerState p)
        {
            if (p == null || p.Job != CharacterJob.Berserker)
            {
                return 0f;
            }

            return PinchSpeed + PinchStage(p) + (p.BerserkTime > 0f ? RecklessSpeed : 0f);
        }

        public static float DefenceMul(PlayerState p) => p != null && p.Job == CharacterJob.Berserker && p.BerserkTime > 0f
            ? RecklessDefence
            : 1f;
    }

    // v210 (user 2026-11-19: "버프는 일단 무한지속이 맞고"): maintenance buffs last indefinitely once applied. The v207 HP measurement found
    //  Berserk (폭주, 600 s) running out unrecast and Lovely Tempo / 오늘의 주인공 last 300 s, while the RaidBalance boss HP (120 s per stage)
    //  assumes they stay up. Covered: Berserk (BerserkTime no longer counts down; the value stays the source BuffSeconds 600), Lovely Tempo
    //  (TempoUntil) and 오늘의 주인공 (MainStarUntil) are set to IndefiniteUntilTick. Frenzy was already a stance toggle (no countdown).
    //  NOT covered (timed on purpose): Muse awakenings On the Stage / FINALE / Encore, song results (speed, shield, heal, Rhapsody, Lucky,
    //  resist), VP speed, Khazan summon, Extreme Overkill, and every boss/combat window (groggy, vulnerability, invulnerability).
    //  Muse party buffs are cleared on death / departure (UpdateMuseBuffs) and on a new encounter (fresh
    //  MusePartyBuffState). Each Berserker maintenance buff can be switched off with its own skill, persists through death and is
    //  reset at encounter entry (ConfigureJobs / AutoBuffs). Set Indefinite false to restore the source durations.
    public static class RaidMaintenanceBuffs
    {
        public static readonly bool Indefinite = true;
        // A deadline no encounter reaches (int.MaxValue / 2 ticks = ~414 days at 60 Hz) that still leaves headroom against int overflow.
        public const int IndefiniteUntilTick = int.MaxValue / 2;

        public static int UntilTick(int now, int durationTicks) => Indefinite ? IndefiniteUntilTick : now + durationTicks;

        public static bool IsIndefinite(int untilTick) => untilTick >= IndefiniteUntilTick;
    }
}
