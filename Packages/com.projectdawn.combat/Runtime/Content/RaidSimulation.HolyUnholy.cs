#nullable disable
using System;
using System.Collections.Generic;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-11 (user: "그럼 칠흑옵션을 구현해야지"): 16205 칠흑의 정화 set option. The 서약 "정화 : 심연의 타락" part was removed the same
    //  day (user: "서약옵션은 제거") -- RaidHolyUnholy.Oath is always false.
    //  etc/115lvability2/equipmentoath/16205_purify/2/primitive.etc, appendages appendage/equipment/115lv_equipment/holy_unholy/**.
    //  epic.etc:
    //   [command] (USEITEMSKILL) + [if] [use command] 1 [parameter state] 0 0|1 [cooltime] 300000 [grouping cooltime index] 1 [then]
    //    [set parameter state] 0 1|0 -> the [장비 옵션 조작키] (B) switches 정화 <-> 타락, one 300 s cool time for both directions.
    //    State 0 (정화) is the default ([time] 100 [parameter state] 0 0 -> appendages 41654 / 41652 / 41653): "던전 입장 시 정화 상태가 기본 적용".
    //   정화 (state 0): ap 41652 Cooltime_30.apd `change status` `skill attack bonus rate` 17.5 (= 최종 데미지 +17.5 %), ap 41653 Cooltime_45.apd
    //    `skill data up` [all] [cooltime] % -30 ([int data] -1 -1 1 -- text "(각성기 제외)"), [time] 1000 [restore] hp / mp % 0.5,
    //    [time] 10000 ap 41611 Holy_Shield.apd `shield` [int data] 10 ... (text "10초마다 HP MAX 10% 보호막 생성").
    //   타락 (state 1): ap 41844 Cooltime_35.apd `skill data up` [all] [cooltime] % -55, ap 42460 OD32.5.apd special object damage 0.175,
    //    ap 41846 UnHoly_superarmor.apd `super armor`, ap 42060 3set_aerialjump.apd (one more jump in the air).
    //   [special object damage rate] 15 (top level): this set has no object of its own here -> nothing to act on (미적용, same as 16206).
    //  서약 2 primitive (the Dark Templar / Elementalist live characters, API oath.setInfo "정화 : 심연의 타락" 태초, text "무너진 신념 /
    //   [칠흑의 정화] 발동 불가 / [정화], [타락] 대신 아래의 옵션 적용"): ap 42800 Oath/Cooltime_70.apd [all] [cooltime] % -70, ap 42808
    //   ObjAtk_195.apd special object damage 0.195 (no object: 미적용), [restore] hp / mp % 0.75 every 1000 ms, ap 42806 Shield_Max30.apd
    //   `shield hp max data` 0.3, ap 42811 TripleJump.apd. The text's [균형] (HP/MP 회복, 10초마다 보호막, 슈퍼 아머, 추가 점프) stays on
    //   with the oath; how the engine keeps the set's own state-0 / state-1 blocks running beside the oath file is 미확인 -> read from the
    //   text: regen 0.75 %/s (the oath's own value; "0.25% 추가" on the set's 0.5), shield 10 % x 1.3 every 10 s, super armor always.
    //  Cool time: the `skill data up` cooltime % multiplies like the other appendage cool times (RaidCooldownOptions), non-awakening skills
    //  Not applied: the extra jumps (no air jump count in this simulation), special object damage (no object), the original state
    //   effects (HolyA* / UnHolyA* / Harmony* animations: not drawn yet; events SetHolyMode / SetHolyShield are emitted).
    public static class RaidHolyUnholy
    {
        public const int Set = 16205;
        public const int CommandCoolMs = 300000, ShieldEveryMs = 10000, RegenEveryMs = 1000;
        public const float PurifyFinal = 1.175f, PurifyCooldown = .70f, CorruptCooldown = .45f, OathCooldown = .30f;
        public const float SetRegen = .005f, OathRegen = .0075f, ShieldHpMax = .10f, OathShieldMax = 1.3f;
        public const int Purify = 0, Corrupt = 1;

        public static bool Worn(PlayerState p) => p != null && RaidSetEffects.SetPointTiers && RaidPcLoadout.EffectSet(p) == Set;

        // 서약 "정화 : 심연의 타락": REMOVED (user 2026-12-11 "서약옵션은 제거하고 아이템 고유 스킬들 옵션만 복구하자") -- always false;
        //  the numbers stay in the header comment for reference
        public static bool Oath(PlayerState p) => false;

        public static float FinalRate(PlayerState p) => Worn(p) && !Oath(p) && p.HolyMode == Purify ? PurifyFinal : 1f;

        // non-awakening skills only ("각성기 제외")
        public static float CooldownRate(PlayerState p, SkillDef d)
        {
            if (!Worn(p) || d == null || d.Kind == SkillKind.Awakening || RaidAwakeningLink.TierOf(d) > 0)
            {
                return 1f;
            }

            return Oath(p) ? OathCooldown : p.HolyMode == Corrupt ? CorruptCooldown : PurifyCooldown;
        }

        public static bool SuperArmor(PlayerState p) => Worn(p) && (Oath(p) || p.HolyMode == Corrupt);

        static bool Balance(PlayerState p) => Oath(p) || p.HolyMode == Purify; // regen + shield

        public static float Regen(PlayerState p) => Oath(p) ? OathRegen : SetRegen;

        public static float ShieldOf(PlayerState p) => p.MaxHp * ShieldHpMax * (Oath(p) ? OathShieldMax : 1f);

        public static bool CommandReady(PlayerState p, int tick) => Worn(p) && !Oath(p) && tick >= p.HolyCmdReady;

        public static float CommandLeft(PlayerState p, int tick) => Math.Max(0, p.HolyCmdReady - tick) * RaidSimulation.FixedStep;

        internal static bool BalanceOn(PlayerState p) => Balance(p);
    }

    public partial class RaidSimulation
    {
        // per tick from ApplySetEffects: the 정화 / 타락 switch (B), regen every 1000 ms, the shield every 10000 ms
        void ApplyHolyUnholy(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            if (!RaidHolyUnholy.Worn(p))
            {
                p.HolyMode = RaidHolyUnholy.Purify;
                p.HolyShield = 0f;
                return;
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

            if (pressed && RaidHolyUnholy.CommandReady(p, TickIndex))
            {
                p.HolyMode = p.HolyMode == RaidHolyUnholy.Purify ? RaidHolyUnholy.Corrupt : RaidHolyUnholy.Purify;
                p.HolyCmdReady = TickIndex + RaidSetEffects.Ticks(RaidHolyUnholy.CommandCoolMs);
                Emit("SetHolyMode", p.Position, p.HolyMode, p.Id);
            }

            if (!RaidHolyUnholy.BalanceOn(p))
            {
                p.HolyShield = 0f; // 타락 removes ap 41611 (the shield)
                return;
            }

            if (TickIndex >= p.HolyRegenNext)
            {
                p.HolyRegenNext = TickIndex + RaidSetEffects.Ticks(RaidHolyUnholy.RegenEveryMs);
                float r = RaidHolyUnholy.Regen(p);

                if (p.Hp < p.MaxHp)
                {
                    p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * r);
                }

                if (p.Mp < p.MaxMp)
                {
                    p.Mp = Mathf.Min(p.MaxMp, p.Mp + p.MaxMp * r);
                }
            }

            if (TickIndex >= p.HolyShieldNext)
            {
                p.HolyShieldNext = TickIndex + RaidSetEffects.Ticks(RaidHolyUnholy.ShieldEveryMs);
                p.HolyShield = RaidHolyUnholy.ShieldOf(p); // [renewal appendage] 1: a new shield replaces what is left
                Emit("SetHolyShield", p.Position, p.HolyShield, p.Id);
            }
        }

        // damage to a player: the 칠흑 shield takes it first
        float AbsorbHolyShield(PlayerState p, float damage)
        {
            if (damage <= 0f || p.HolyShield <= 0f)
            {
                return damage;
            }

            float taken = Mathf.Min(p.HolyShield, damage);
            p.HolyShield -= taken;
            return damage - taken;
        }
    }
}
