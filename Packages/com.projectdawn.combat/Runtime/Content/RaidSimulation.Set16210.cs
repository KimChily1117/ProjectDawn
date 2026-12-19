#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16210 에테리얼 오브 아츠 (고위 여우) equipment skills.
    //  37::16210_set15_buff, 4::equipment_skill_explain_13_0 / 14_0 in Research/set-skills-20261211/strings_16207_16210_16212.txt):
    //   gauge = ap 41920 ethereal/checkcount3.apd `check count` [int data] 0 300 (0..300, one orb = 100: ap 41921 orbmanager3.apd `orb
    //    manager` [int data] 41920 100 3 30000 ...):
    //    [attack success] [cooltime] 1000 -> [add check count] 41920 + 8; [time] 1000 + [my appendage] 41920 -> + 3;
    //    [not my appendage] 41965 -> + 300 once and ap 41965 ("던전 입장 시 오브 게이지 모두 충전").
    //   [use command] [command tag] 1 (B here): orb manager idle ([check appendage condition] 41921 0), [cooltime] 30000, [start cooltime on
    //    equip] 30000, gauge >= 100 / 200 / 300 -> [action to appendage] 41921 1 1 / 2 / 3 -> 30 s [temporary type buff] ap 41919 / 41918 /
    //    41917 `skill attack bonus rate` 10 / 20 / 30 (= 최종 데미지 +10 % per orb, the project's 16205 rule), ap 42207 screene.apd
    //    (`god mode weapon` look) and passive object 109127873 16210_partset/dummy.obj (fox looks only: epic_0 / dummy_1 have no attack).
    //    Text: "게이지가 가득찬 오브를 모두 소모" -> the full orbs are spent (gauge - 100 x n).
    //   [command tag] 0: toggles [parameter state] 0 (auto, default 0 = off); state 1 + [attack success] + orb manager idle + gauge >= 300
    //    -> the 3-orb buff at once (that [if] has no [cooltime]).
    //   [buff option] ([buff character] `yes` blocks): the buff also makes 109132472 heal_aura.obj; [time] 100 + [my appendage] 41919 / 41918
    //    / 41917 + [cooltime] 1000 -> [target] `party` 500 [restore] hp / mp % 0.25 / 0.5 / 0.75 (text "주변 500px 내 파티원 ... 소모한 오브
    //    1개당 초당 HP/MP 0.25% 회복").
    //  미확인 / PROJECT RULE: there is ONE equipment key here (PlayerCommand.EquipmentCommand) -> B = [command tag] 1 (the buff); the auto
    //   toggle (tag 0) has no key yet, so auto stays at its original default OFF (RaidEthereal.SetAuto exists for a future key / tests).
    //   The gauge keeps charging during the buff (no condition stops it); the remainder below 100 is kept (only full orbs are spent: text).
    //   The entry fill ([time] 2000 1 500 poll) is applied on the first tick the set is worn. Looks (ap 42207, fox objects, heal circle)
    //   are client work: events SetEtherealBuff / SetEtherealEnd / SetEtherealOrb.
    public static class RaidEthereal
    {
        public const int Set = 16210;
        public const int GaugeMax = 300, OrbSize = 100, Orbs = 3, HitGain = 8, HitCoolMs = 1000, TickGain = 3, TickEveryMs = 1000, EntryFill = 300;
        public const int BuffMs = 30000, CommandCoolMs = 30000, HealEveryMs = 1000;
        public const float FinalPerOrb = .10f, HealPerOrb = .0025f, HealRangePx = 500f;

        // SetSkillI slots (ticks stored + 1, 0 = none)
        public const int IInit = 0, IGauge = 1, IHitReady = 2, IGainNext = 3, IBuffEnd = 4, IBuffOrbs = 5, ICmdReady = 6, IAuto = 7, IHealNext = 8;

        public static bool Worn(PlayerState p) => p != null && RaidSetEffects.SetPointTiers && RaidPcLoadout.EffectSet(p) == Set;

        public static int Gauge(PlayerState p) => Worn(p) ? p.SetSkillI[IGauge] : 0;

        public static int BuffOrbs(PlayerState p) => Worn(p) && p.SetSkillI[IBuffEnd] > 0 ? p.SetSkillI[IBuffOrbs] : 0;

        public static void SetAuto(PlayerState p, bool on)
        {
            if (Worn(p))
            {
                p.SetSkillI[IAuto] = on ? 1 : 0;
            }
        }
    }

    public partial class RaidSimulation
    {
        partial void Tick16210(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            if (!RaidEthereal.Worn(p))
            {
                return;
            }

            var I = p.SetSkillI;

            if (I[RaidEthereal.IInit] == 0)
            {
                I[RaidEthereal.IInit] = 1;
                I[RaidEthereal.IGauge] = RaidEthereal.EntryFill; // ap 41965: once per dungeon
                I[RaidEthereal.IGainNext] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.TickEveryMs) + 1;
                I[RaidEthereal.ICmdReady] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.CommandCoolMs) + 1; // [start cooltime on equip] 30000
                Emit("SetEtherealOrb", p.Position, I[RaidEthereal.IGauge], p.Id);
            }

            if (TickIndex >= I[RaidEthereal.IGainNext] - 1)
            {
                I[RaidEthereal.IGainNext] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.TickEveryMs) + 1;
                AddEtherealGauge(p, RaidEthereal.TickGain);
            }

            if (I[RaidEthereal.IBuffEnd] > 0 && TickIndex >= I[RaidEthereal.IBuffEnd] - 1)
            {
                I[RaidEthereal.IBuffEnd] = 0;
                I[RaidEthereal.IBuffOrbs] = 0;
                Emit("SetEtherealEnd", p.Position, 0f, p.Id);
            }

            bool pressed = false;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    pressed = true;
                }
            }

            if (pressed
                && p.Hp > 0f
                && !p.Departed
                && I[RaidEthereal.IBuffEnd] == 0
                && TickIndex >= I[RaidEthereal.ICmdReady] - 1
                && I[RaidEthereal.IGauge] >= RaidEthereal.OrbSize)
            {
                I[RaidEthereal.ICmdReady] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.CommandCoolMs) + 1;
                StartEtherealBuff(p, Math.Min(RaidEthereal.Orbs, I[RaidEthereal.IGauge] / RaidEthereal.OrbSize));
            }

            // buffer: party heal aura, every 1000 ms while the buff lasts
            if (I[RaidEthereal.IBuffEnd] > 0 && RaidBalance.IsBuffer(p.Job) && TickIndex >= I[RaidEthereal.IHealNext] - 1 && p.Hp > 0f && !p.Departed)
            {
                I[RaidEthereal.IHealNext] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.HealEveryMs) + 1;
                float r = RaidEthereal.HealPerOrb * I[RaidEthereal.IBuffOrbs];

                foreach (var q in Players)
                {
                    if (q.Hp <= 0f || q.Departed || q.RoomId != p.RoomId || SetDistancePx(q, p.Position) > RaidEthereal.HealRangePx)
                    {
                        continue;
                    }

                    q.Hp = Mathf.Min(q.MaxHp, q.Hp + q.MaxHp * r);
                    q.Mp = Mathf.Min(q.MaxMp, q.Mp + q.MaxMp * r);
                }
            }
        }

        void AddEtherealGauge(PlayerState p, int add)
        {
            var I = p.SetSkillI;
            int before = I[RaidEthereal.IGauge];
            I[RaidEthereal.IGauge] = Math.Min(RaidEthereal.GaugeMax, before + add);

            if (I[RaidEthereal.IGauge] / RaidEthereal.OrbSize != before / RaidEthereal.OrbSize)
            {
                Emit("SetEtherealOrb", p.Position, I[RaidEthereal.IGauge], p.Id);
            }
        }

        void StartEtherealBuff(PlayerState p, int orbs)
        {
            var I = p.SetSkillI;
            I[RaidEthereal.IGauge] -= orbs * RaidEthereal.OrbSize;
            I[RaidEthereal.IBuffOrbs] = orbs;
            I[RaidEthereal.IBuffEnd] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.BuffMs) + 1;
            I[RaidEthereal.IHealNext] = TickIndex + 1;
            Emit("SetEtherealBuff", p.Position, orbs, p.Id);
        }

        partial void Hit16210(PlayerState p, AttackZone zone, Vector2 target)
        {
            if (!RaidEthereal.Worn(p) || p.SetSkillI[RaidEthereal.IInit] == 0)
            {
                return;
            }

            var I = p.SetSkillI;

            if (TickIndex >= I[RaidEthereal.IHitReady] - 1)
            {
                I[RaidEthereal.IHitReady] = TickIndex + RaidSetEffects.Ticks(RaidEthereal.HitCoolMs) + 1;
                AddEtherealGauge(p, RaidEthereal.HitGain);
            }

            // auto ([parameter state] 0 1): full gauge + a hit -> the 3-orb buff (no cool time in that [if])
            if (I[RaidEthereal.IAuto] == 1 && I[RaidEthereal.IBuffEnd] == 0 && I[RaidEthereal.IGauge] >= RaidEthereal.GaugeMax)
            {
                StartEtherealBuff(p, RaidEthereal.Orbs);
            }
        }
    }

    public static partial class RaidSetSkills
    {
        static partial void Final16210(PlayerState p, ref float f)
        {
            int n = RaidEthereal.BuffOrbs(p);

            if (n > 0)
            {
                f *= 1f + RaidEthereal.FinalPerOrb * n;
            }
        }
    }
}
