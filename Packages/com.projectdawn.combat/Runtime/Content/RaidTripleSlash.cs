#nullable disable
namespace DnfRaidDemo
{
    // v138 (user 2026-11-12: "단공참 원작대로 5회 연속 입력"; "단공참 전진은 스텟의 영향 (이동속도, 공격속도)"):
    //  Triple Slash (.skl explain_18095): each press is one slash, "최대 5회까지 연속 사용 가능, 쿨타임은 연속 사용을 중단하거나 최대 횟수 시전 시 적용".
    //   * a press while a slash of the chain is live casts the next slash: the body ANIs tripleslash1 -> 2 -> 3 -> 1 -> 2
    //     (SkillId TripleSlash / TripleSlash2 / TripleSlash3; the order after the third is not in the data: cycling is an assumption);
    //   * MP is paid by the first slash; the cool time starts when a slash ends without a further press, or with the 5th slash;
    //   * hits: [damage info] attack1 (slashes 1-4, 58.33 %, [multi hit] code 2 = two hits) / attack2 (5th, 41.66 %, one hit);
    //   * step: [static data] 600 -1000 read as a start speed of 600 px/s slowed by 1000 px/s^2 (it stops after 0.6 s, the length of a slash
    //     ANI; assumption) -- x MoveSpeedScale (farther) and on the action clock (attack speed: faster, same distance).
    public static class RaidTripleSlash
    {
        public const int MaxSlashes = 5;
        // 2026-11-20 original %: the 5th slash's one box = attack2's total (RaidSkillRates; was .4166 / (.5833 / 2) of the old shares)
        public static float FifthScale => RaidSkillRates.TripleSlashFifthScale;
        public const float SpeedPx = 600f, DecelPx = 1000f;
        static readonly SkillId[] Cycle = { SkillId.TripleSlash, SkillId.TripleSlash2, SkillId.TripleSlash3 };

        public static bool Is(SkillId id) => id == SkillId.TripleSlash || id == SkillId.TripleSlash2 || id == SkillId.TripleSlash3;

        public static bool CanContinue(PlayerState p) => p.TripleStep > 0 && p.TripleStep < MaxSlashes && Is(p.ActiveSkill)
         && p.ActionDuration > 0f && p.ActionElapsed < p.ActionDuration;

        public static SkillId Next(PlayerState p) => Cycle[p.TripleStep % Cycle.Length];

        // counts the slash; true for the 5th (which also ends the chain and starts the cool time)
        internal static bool Begin(PlayerState p, bool next)
        {
            p.TripleStep = next ? p.TripleStep + 1 : 1;

            if (p.TripleStep < MaxSlashes)
            {
                return false;
            }

            EndChain(p);
            return true;
        }

        internal static void EndChain(PlayerState p)
        {
            p.Cooldowns[(int)SkillId.TripleSlash] = SkillBook.Get(SkillId.TripleSlash, p.Job).Cooldown * RaidSetEffects.SkillCooldownRate(
                p,
                SkillBook.Get(SkillId.TripleSlash, p.Job)) * RaidVpEffects.Of(p, SkillId.TripleSlash).Cool;
            p.TripleStep = 0;
        }

        internal static void Step(PlayerState p)
        {
            float unit = RaidPcSkills.HitScale / RaidPcSkills.PxX * (p.MoveSpeedScale + RaidBerserkerBuffs.SpeedBonus(p)); // source px -> world units, x move speed (+ v139 buffs)
            p.LungeDelay = 0f;
            p.LungeTime = SpeedPx / DecelPx / p.ActionRate;
            p.LungeSpeed = SpeedPx * unit * p.ActionRate * p.Facing;
            p.LungeDecel = DecelPx * unit * p.ActionRate * p.ActionRate * p.Facing;
        }
    }
}
