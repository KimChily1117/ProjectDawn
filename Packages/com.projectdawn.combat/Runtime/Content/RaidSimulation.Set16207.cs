#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16207 한계를 넘어선 에너지 (충전) equipment skills.
    //  _buff_detail in Research/set-skills-20261211/strings_16207_16210_16212.txt):
    //   [리미터 해제] (ap 41532 / 42519 / 42521 / 42522): already built -- RaidSetEffects.SkillDamageRate / SetCooldownRate (unchanged here).
    //    "각성기 링크 해제" (ap 46001 / 41863 `unlinked awakening skill`): this project has no awakening link -> nothing to do.
    //   [한계에 다다른 에너지]: [event use skill] of a Lv100 skill ([check skill level] = 100 per character type; the mage list 391 / 394 /
    //    398 / 401 / 404, creator 411) -> [equipment duration] 2800 ap 41537 (imperial knight 1000; no such job here); [on end appendage]
    //    41537 -> [equipment duration] 4200 ap 41538; [my appendage] 41538 + [attack success] -> [target] `enemy` [passive object] 109128554
    //    super_energy/Special_bonus_epic.obj and [remove appendage] 41538. The object: Battery_Explosion_epic.act teleports to its parent (the
    //    hit enemy); BASE ANI ../Animation/SuperEnergy_Boom_02.ani: frame 0 DELAY 686, frame 1 [ATTACK BOX] -207 -15 -71 396 30 127 (later frames
    //    grow the box, no hit reset -> ONE hit at 686 ms); Battery_Explosion_epic.atk [equipment object damage] 4522500 (0.1 % units, the
    //    16204 청룡 rule) = 452,250 % ("에너지 피해량 : 452,250%"), [fire element], [equipment object skill damage] `third awakening skill`.
    //    Lv100 = awakening tier 3 here (RaidAwakeningLink.TierOf, the rule of SkillDamageRate).
    //   [에너지 충전]: [event use skill] Lv50 (tier 1) / Lv85 (tier 2), each [if] with its own [cooltime] 30000 ("동일한 스킬 간에는 쿨타임
    //    30초") -> [equipment duration] 30000 ap 41895 awaken_shield_epic.apd `shield` [int data] 10 (HP MAX 10 %), [max overlap] 2 ("최대
    //    20%"); [time] 1000 + [my appendage] 41895 + [stat change] `shield` >= 1 -> [restore] `mp` `%` 1 ("초당 MP 1% 회복").
    //   [buff option] (buffer only, text "50Lv, 100Lv 스킬 시전 시 30초간 파티원에게 슈퍼아머 부여"): tier 1 / 3 cast -> [target] `party` -1
    //    [equipment duration] 30000 ap 5457 `super armor` -> PlayerState.SetSuperArmorUntil of every party member (the Wesley field).
    //  미확인 / PROJECT RULE (not applied): [special object damage rate] 23 (tag only, semantics unproven); the `third awakening skill`
    //   damage class of the object (no extra multiplier); the object's [fire element] needs the shared ZoneElementMask (lead diff; until then
    //   the zone takes the owner's granted elements like any Skill -1 zone); the archer [not my appendage] 41424 (archer skills 57 / 68 toggle
    //   it -- no mapping to the Muse here); the order two shields are spent in (the one ending first goes first here); the buffer's
    //   "쿨타임 감소 옵션 미적용" in a party (shared SetCooldownRate, report).
    public static class RaidLimitEnergy
    {
        public const int Set = 16207;
        public const int ArmMs = 2800, WindowMs = 4200, BoomMs = 686, ShieldMs = 30000, ShieldCoolMs = 30000, RegenEveryMs = 1000, PartyArmorMs = 30000;
        public const float BoomRate = 4522500f / 1000f, ShieldHpMax = .10f, MpRegen = .01f;
        public const float BoomX0 = -207f, BoomX1 = 189f, BoomY0 = -15f, BoomY1 = 15f;
        public const string Tag = "SetSkill16207Energy";

        // SetSkillI slots (ticks are stored + 1, 0 = none)
        public const int IArmEnd = 0, IWindowEnd = 1, IBoomAt = 2, IBoomRoom = 3, IBoomFacing = 4, IShieldEndA = 5, IShieldEndB = 6,
            ICool50 = 7, ICool85 = 8, IRegenNext = 9, IInit = 10;
        // SetSkillF slots
        public const int FBoomX = 0, FBoomY = 1, FShieldA = 2, FShieldB = 3;

        public static bool Worn(PlayerState p) => p != null && RaidSetEffects.SetPointTiers && RaidPcLoadout.EffectSet(p) == Set;

        public static float Shield(PlayerState p) => Worn(p) ? p.SetSkillF[FShieldA] + p.SetSkillF[FShieldB] : 0f;
    }

    public partial class RaidSimulation
    {
        partial void Tick16207(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            if (!RaidLimitEnergy.Worn(p))
            {
                return;
            }

            var I = p.SetSkillI;
            var F = p.SetSkillF;

            if (I[RaidLimitEnergy.IInit] == 0)
            {
                I[RaidLimitEnergy.IInit] = 1;
                I[RaidLimitEnergy.IRegenNext] = TickIndex + 1;
            }

            // ap 41537 ends -> ap 41538 (4200 ms window for the first hit)
            if (I[RaidLimitEnergy.IArmEnd] > 0 && TickIndex >= I[RaidLimitEnergy.IArmEnd] - 1)
            {
                I[RaidLimitEnergy.IArmEnd] = 0;
                I[RaidLimitEnergy.IWindowEnd] = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.WindowMs) + 1;
                Emit("SetLimitEnergyReady", p.Position, RaidLimitEnergy.WindowMs / 1000f, p.Id);
            }

            if (I[RaidLimitEnergy.IWindowEnd] > 0 && TickIndex >= I[RaidLimitEnergy.IWindowEnd] - 1)
            {
                I[RaidLimitEnergy.IWindowEnd] = 0;
            }

            // the explosion's one hit
            if (I[RaidLimitEnergy.IBoomAt] > 0 && TickIndex >= I[RaidLimitEnergy.IBoomAt] - 1)
            {
                I[RaidLimitEnergy.IBoomAt] = 0;
                int facing = I[RaidLimitEnergy.IBoomFacing] == 0 ? 1 : I[RaidLimitEnergy.IBoomFacing];
                float ox = (RaidLimitEnergy.BoomX0 + RaidLimitEnergy.BoomX1) * .5f * facing, oy = (RaidLimitEnergy.BoomY0 + RaidLimitEnergy.BoomY1) * .5f;
                AddZone(new AttackZone
                {
                    Center = new Vector2(F[RaidLimitEnergy.FBoomX], F[RaidLimitEnergy.FBoomY]) + new Vector2(
                        ox * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        oy * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    HalfSize = new Vector2(
                        (RaidLimitEnergy.BoomX1 - RaidLimitEnergy.BoomX0) * .5f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        (RaidLimitEnergy.BoomY1 - RaidLimitEnergy.BoomY0) * .5f * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    Shape = ZoneShape.Box,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidLimitEnergy.BoomRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = RaidLimitEnergy.Tag,
                    FromPlayer = true,
                    RoomId = I[RaidLimitEnergy.IBoomRoom],
                    OwnerId = p.Id,
                    SourceAction = -16207,
                    HitIndex = 0,
                    Skill = -1,
                    Facing = facing,
                    Age = 0f
                });
            }

            // shields end after 30 s
            if (I[RaidLimitEnergy.IShieldEndA] > 0 && TickIndex >= I[RaidLimitEnergy.IShieldEndA] - 1)
            {
                I[RaidLimitEnergy.IShieldEndA] = 0;
                F[RaidLimitEnergy.FShieldA] = 0f;
            }

            if (I[RaidLimitEnergy.IShieldEndB] > 0 && TickIndex >= I[RaidLimitEnergy.IShieldEndB] - 1)
            {
                I[RaidLimitEnergy.IShieldEndB] = 0;
                F[RaidLimitEnergy.FShieldB] = 0f;
            }

            // [time] 1000 + shield >= 1 -> MP 1 % of MP MAX
            if (TickIndex >= I[RaidLimitEnergy.IRegenNext] - 1)
            {
                I[RaidLimitEnergy.IRegenNext] = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.RegenEveryMs) + 1;

                if (p.Hp > 0f && !p.Departed && RaidLimitEnergy.Shield(p) >= 1f && p.Mp < p.MaxMp)
                {
                    p.Mp = Mathf.Min(p.MaxMp, p.Mp + p.MaxMp * RaidLimitEnergy.MpRegen);
                }
            }
        }

        partial void Cast16207(PlayerState p, SkillDef d)
        {
            if (!RaidLimitEnergy.Worn(p) || d == null)
            {
                return;
            }

            var I = p.SetSkillI;
            int tier = RaidAwakeningLink.TierOf(d);

            if (tier == 3)
            { // ap 41537 ([renewal appendage] 1: a new cast restarts it), then the 4.2 s window
                I[RaidLimitEnergy.IArmEnd] = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.ArmMs) + 1;
                I[RaidLimitEnergy.IWindowEnd] = 0;
            }

            if (tier == 1 || tier == 2)
            {
                int cool = tier == 1 ? RaidLimitEnergy.ICool50 : RaidLimitEnergy.ICool85;

                if (TickIndex >= I[cool] - 1)
                {
                    I[cool] = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.ShieldCoolMs) + 1;
                    AddLimitShield(p);
                }
            }

            // [buff option]: a buffer's Lv50 / Lv100 cast gives the party 30 s of super armor (ap 5457)
            if ((tier == 1 || tier == 3) && RaidBalance.IsBuffer(p.Job))
            {
                int until = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.PartyArmorMs);

                foreach (var q in Players)
                {
                    if (q.Hp > 0f && !q.Departed)
                    {
                        q.SetSuperArmorUntil = Math.Max(q.SetSuperArmorUntil, until);
                    }
                }

                Emit("SetLimitPartyArmor", p.Position, RaidLimitEnergy.PartyArmorMs / 1000f, p.Id);
            }
        }

        // ap 41895: HP MAX 10 % for 30 s, [max overlap] 2 -- a third one replaces the one that ends first ([renewal appendage] 1)
        void AddLimitShield(PlayerState p)
        {
            var I = p.SetSkillI;
            var F = p.SetSkillF;
            int until = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.ShieldMs) + 1;
            float amount = p.MaxHp * RaidLimitEnergy.ShieldHpMax;
            bool useA = I[RaidLimitEnergy.IShieldEndA] == 0
                || I[RaidLimitEnergy.IShieldEndB] != 0 && I[RaidLimitEnergy.IShieldEndA] <= I[RaidLimitEnergy.IShieldEndB];

            if (useA)
            {
                I[RaidLimitEnergy.IShieldEndA] = until;
                F[RaidLimitEnergy.FShieldA] = amount;
            }
            else
            {
                I[RaidLimitEnergy.IShieldEndB] = until;
                F[RaidLimitEnergy.FShieldB] = amount;
            }

            Emit("SetLimitShield", p.Position, RaidLimitEnergy.Shield(p), p.Id);
        }

        partial void Hit16207(PlayerState p, AttackZone zone, Vector2 target)
        {
            if (!RaidLimitEnergy.Worn(p) || zone == null || zone.Tag == RaidLimitEnergy.Tag)
            {
                return;
            }

            var I = p.SetSkillI;

            if (I[RaidLimitEnergy.IWindowEnd] == 0)
            {
                return;
            }

            I[RaidLimitEnergy.IWindowEnd] = 0; // [remove appendage] 41538
            I[RaidLimitEnergy.IBoomAt] = TickIndex + RaidSetEffects.Ticks(RaidLimitEnergy.BoomMs) + 1;
            I[RaidLimitEnergy.IBoomRoom] = zone.RoomId;
            I[RaidLimitEnergy.IBoomFacing] = p.Facing;
            target = Set16207Body(target);
            p.SetSkillF[RaidLimitEnergy.FBoomX] = target.x;
            p.SetSkillF[RaidLimitEnergy.FBoomY] = target.y;
            var e = Emit2("SetLimitEnergy", target, RaidLimitEnergy.Set, -1);
            e.SourceId = p.Id;
            e.RoomId = zone.RoomId;
            e.Facing = p.Facing;
        }

        // a hit's target point -> the enemy body the object is attached to (boss hits pass Boss.Position; a dragon's hurt box is offset)
        Vector2 Set16207Body(Vector2 target)
        {
            return Math.Abs(target.x - Boss.Position.x) < 1e-4f && Math.Abs(target.y - Boss.Position.y) < 1e-4f ? CurrentBossHurtCentre : target;
        }

        partial void Incoming16207(PlayerState p, ref float damage)
        {
            if (damage <= 0f || !RaidLimitEnergy.Worn(p))
            {
                return;
            }

            var I = p.SetSkillI;
            var F = p.SetSkillF;
            bool aFirst = I[RaidLimitEnergy.IShieldEndB] == 0
                || I[RaidLimitEnergy.IShieldEndA] != 0 && I[RaidLimitEnergy.IShieldEndA] <= I[RaidLimitEnergy.IShieldEndB];
            int first = aFirst ? RaidLimitEnergy.FShieldA : RaidLimitEnergy.FShieldB, second = aFirst ? RaidLimitEnergy.FShieldB : RaidLimitEnergy.FShieldA;

            float t1 = Mathf.Min(F[first], damage);
            F[first] -= t1;
            damage -= t1;
            float t2 = Mathf.Min(F[second], damage);
            F[second] -= t2;
            damage -= t2;

            if (F[RaidLimitEnergy.FShieldA] <= 0f)
            {
                F[RaidLimitEnergy.FShieldA] = 0f;
                I[RaidLimitEnergy.IShieldEndA] = 0;
            }

            if (F[RaidLimitEnergy.FShieldB] <= 0f)
            {
                F[RaidLimitEnergy.FShieldB] = 0f;
                I[RaidLimitEnergy.IShieldEndB] = 0;
            }
        }
    }
}
