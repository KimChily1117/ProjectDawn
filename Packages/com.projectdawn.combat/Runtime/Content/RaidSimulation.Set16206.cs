#nullable disable
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16206 세렌디피티 equipment skills.
    //  appendage/equipment/115lv_equipment/serendipity/{1percent_dummy 41888, lucky_wing 41725, all_elemental_attack 41726,
    //  all_elemental_attack_effect 41734, god_bless 41730, god_bless_dummy 41735, serendipity_count 41955 / _ui 41956}.apd, passive object
    //  109128013 16206_partset/increasing_skill_damage_effect.obj (a look, no attack), explains <37::16206_set15> / <4::equipment_skill_explain_05_00>.
    //  epic.etc:
    //   [첫 번째 행운] always-on `skill attack bonus rate` 3 -> RaidSetEffects.TierFinalRate (earlier round, unchanged).
    //   trial: [if] [not my appendage] 41888 [attack success] 1 [start cooltime on equip] 10000 [then] ap 41888 for [equipment duration] 1000
    //    -> one trial per second of hits ("발동 시도 쿨타임 1초"), none in the first 10 s after equipping.
    //   [on start appendage] 41888 without the wing (41725): [probability] 3 -> [두 번째 행운] (ap 41726 `all elemental attack` 33 for 33000 ms,
    //    [renewal appendage] 1); [probability] 3 -> [신의 축복] (ap 41730): [specified remain skill cooltime change] `longest cool time skill`,
    //    [level condition] > 0, [cooltime condition] <= 33000, % -100, [except awakening skill] 1 -> the longest remaining cool time (<= 33 s)
    //    is reset; with [check count of cooltime skill] >= 3 also ap 41735 (duration 32000, max overlap 1, no renewal) whose start resets
    //    EVERY cool time <= 33 s (the "쿨타임 33초" of that part = 41735 cannot start again while it lasts). [on start appendage] 41730 ->
    //    [두 번째 행운] as well ("[두 번째 행운] 즉시 발동").
    //   [행운의 날개] (B): [use command] 1 [cooltime] 66000 [start cooltime on equip] 33000 [then] ap 41725 + 41726 for 33000 ms; while 41725
    //    is on, the same three rolls use [probability] 9 ("발동 확률이 33초 동안 3배"); [on end appendage] 41725 -> [신의 축복] at 100 %
    //    ("[행운의 날개] 종료 시 [신의 축복]을 발동하고 33초 후 재시전 가능" = the 66 s command cool time).
    //  Rolls: RaidSimulation.SetRoll (deterministic, percent 0..99); QA PROJECT_DAWN_QA_SET_PROC=1 makes them succeed.
    //  미확인 (PROJECT RULE where acted on):
    //   * [check count of cooltime skill] `<=` 2 1 / `>=` 3 1: the trailing 1 is not decoded; counted = skills of the job (level > 0) with a
    //     cool time running, awakenings / the basic attack / the dodge excluded.
    //   * [except skill list group] 1: the list is not decoded -> only awakenings (and the basic attack / dodge, not skills) are excluded.
    //   * [cooltime] 500 [grouping cooltime index] 1 on the rolls: no effect here (a trial already comes at most once per 1000 ms).
    //   * [두 번째 행운] `all elemental attack` 33 reaches the element strength only through the shared EquipStrength (diff for the lead in the
    //     2026-12-11 report: + RaidSetSkills.ElementStrengthBonus(p)); 41955 / 41956 are the 33 s UI counter (not drawn).
    //  Not applied: the [special object damage rate] 13.5 (109128013 has no attack), the wing / blessing looks (events SetLuckSecond /
    //   SetLuckBless / SetLuckBlessAll / SetLuckWing / SetLuckWingEnd are emitted).
    public static partial class RaidSetSkills
    {
        public const int Serendipity16206 = 16206;
        public const int LuckTrialMs = 1000, LuckEquipDelayMs = 10000, LuckWingEquipDelayMs = 33000, LuckWingMs = 33000, LuckWingCoolMs = 66000;
        public const int LuckSecondMs = 33000, LuckBlessAllMs = 32000, LuckChancePct = 3, LuckWingChancePct = 9, LuckSecondElement = 33;
        public const float LuckRemainLimit = 33f; // [cooltime condition] <= 33000
        // SetSkillI slots (16206)
        public const int LuckEquipTick = 0, LuckTrialUntil = 1, LuckSecondUntil = 2, LuckWingUntil = 3, LuckWingReady = 4, LuckBlessAllUntil = 5,
            LuckSecondOn = 6, LuckBlessCount = 7, LuckSecondCount = 8, LuckResetCount = 9;

        // [두 번째 행운] `all elemental attack` +33 (each element) while ap 41726 lasts; 0 otherwise
        public static int ElementStrengthBonus(PlayerState p) => p != null
            && p.SetSkillOwner == Serendipity16206
            && RaidPcLoadout.EffectSet(p) == Serendipity16206
            && p.SetSkillI[LuckSecondOn] != 0
            ? LuckSecondElement
            : 0;
    }

    public partial class RaidSimulation
    {
        partial void Tick16206(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            int[] s = p.SetSkillI;

            if (s[RaidSetSkills.LuckEquipTick] == 0)
            {
                s[RaidSetSkills.LuckEquipTick] = TickIndex + 1; // the equip moment (+1 so tick 0 is a value); [start cooltime on equip] counts from here
            }

            if (s[RaidSetSkills.LuckSecondOn] != 0 && TickIndex >= s[RaidSetSkills.LuckSecondUntil])
            {
                s[RaidSetSkills.LuckSecondOn] = 0;
            }

            if (s[RaidSetSkills.LuckWingUntil] > 0 && TickIndex >= s[RaidSetSkills.LuckWingUntil])
            {
                s[RaidSetSkills.LuckWingUntil] = 0;
                Emit("SetLuckWingEnd", p.Position, 0f, p.Id);

                if (p.Hp > 0f && !p.Departed)
                {
                    LuckBless(p); // [on end appendage] 41725: [probability] 100
                }
            }

            if (p.Hp <= 0f || p.Departed)
            {
                return;
            }

            bool pressed = false;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    pressed = true;
                }
            }

            int equip = s[RaidSetSkills.LuckEquipTick] - 1;

            if (pressed
                && TickIndex >= s[RaidSetSkills.LuckWingReady]
                && TickIndex >= equip + RaidSetEffects.Ticks(RaidSetSkills.LuckWingEquipDelayMs))
            {
                s[RaidSetSkills.LuckWingUntil] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.LuckWingMs);
                s[RaidSetSkills.LuckWingReady] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.LuckWingCoolMs);
                Emit("SetLuckWing", p.Position, RaidSetSkills.LuckWingMs / 1000f, p.Id);
                LuckSecond(p); // ap 41726 with the wing
            }
        }

        partial void Hit16206(PlayerState p, AttackZone zone, Vector2 target)
        {
            int[] s = p.SetSkillI;

            if (s[RaidSetSkills.LuckEquipTick] == 0 || TickIndex < s[RaidSetSkills.LuckTrialUntil])
            {
                return;
            }

            if (TickIndex < s[RaidSetSkills.LuckEquipTick] - 1 + RaidSetEffects.Ticks(RaidSetSkills.LuckEquipDelayMs))
            {
                return; // [start cooltime on equip] 10000
            }

            s[RaidSetSkills.LuckTrialUntil] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.LuckTrialMs); // ap 41888, 1000 ms
            int chance = s[RaidSetSkills.LuckWingUntil] > TickIndex ? RaidSetSkills.LuckWingChancePct : RaidSetSkills.LuckChancePct;

            if (QaSetProcAlways || SetRoll(p, 60, 1) < chance)
            {
                LuckSecond(p);
            }

            if (QaSetProcAlways || SetRoll(p, 61, 2) < chance)
            {
                LuckBless(p);
            }
        }

        // [두 번째 행운]: ap 41726 (33 s, renewed)
        void LuckSecond(PlayerState p)
        {
            p.SetSkillI[RaidSetSkills.LuckSecondUntil] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.LuckSecondMs);
            p.SetSkillI[RaidSetSkills.LuckSecondOn] = 1;
            p.SetSkillI[RaidSetSkills.LuckSecondCount]++;
            Emit("SetLuckSecond", p.Position, RaidSetSkills.LuckSecondMs / 1000f, p.Id);
        }

        // [신의 축복]: ap 41730 (-> [두 번째 행운]) + the longest remaining cool time reset; three or more cool times running -> ap 41735 (32 s,
        //  no renewal) whose start resets every remaining cool time <= 33 s
        void LuckBless(PlayerState p)
        {
            bool many = LuckCoolingCount(p) >= 3;
            p.SetSkillI[RaidSetSkills.LuckBlessCount]++;
            Emit("SetLuckBless", p.Position, many ? 1f : 0f, p.Id);
            LuckSecond(p); // [on start appendage] 41730

            if (many && TickIndex >= p.SetSkillI[RaidSetSkills.LuckBlessAllUntil])
            {
                p.SetSkillI[RaidSetSkills.LuckBlessAllUntil] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.LuckBlessAllMs);
                int n = 0;

                for (int i = 0; i < p.Cooldowns.Length; i++)
                {
                    if (LuckResettable(p, i))
                    {
                        p.Cooldowns[i] = 0f;
                        n++;
                    }
                }

                p.SetSkillI[RaidSetSkills.LuckResetCount] += n;
                Emit("SetLuckBlessAll", p.Position, n, p.Id);
            }

            int longest = -1;

            for (int i = 0; i < p.Cooldowns.Length; i++)
            {
                if (LuckResettable(p, i) && (longest < 0 || p.Cooldowns[i] > p.Cooldowns[longest]))
                {
                    longest = i;
                }
            }

            if (longest >= 0)
            {
                p.Cooldowns[longest] = 0f;
                p.SetSkillI[RaidSetSkills.LuckResetCount]++;
            }
        }

        bool LuckCooling(PlayerState p, int i)
        {
            var id = (SkillId)i;

            if (p.Cooldowns[i] <= 0f || id == SkillId.Basic || id == SkillId.Dash || !SkillBook.CanUse(p.Job, id))
            {
                return false; // [level condition] > 0 = a skill the wearer has
            }

            return !IsAwakeningSkill(SkillBook.Get(id, p.Job)); // [except awakening skill] 1
        }

        bool LuckResettable(PlayerState p, int i) => LuckCooling(p, i) && p.Cooldowns[i] <= RaidSetSkills.LuckRemainLimit + 1e-4f;

        int LuckCoolingCount(PlayerState p)
        {
            int n = 0;

            for (int i = 0; i < p.Cooldowns.Length; i++)
            {
                if (LuckCooling(p, i))
                {
                    n++;
                }
            }

            return n;
        }
    }
}
