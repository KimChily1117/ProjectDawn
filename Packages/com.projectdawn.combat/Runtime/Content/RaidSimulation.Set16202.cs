#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16202 노블 페어리 set equipment skills.
    //   etc/115lvability/equipmentsetpointtable/16202/epic.etc, appendage/equipment/115lv_equipment/noble_covenant/*.apd,
    //   passiveobject/equipmentpassiveobject/115lv_equipment/16202_partset/{summonmanager,firespirit,waterspirit,windspirit}/** (.obj/.act/.atk),
    //   frame times from the objects' BASE ANIs (16202/ani_detail.txt). Set texts <37::16202_summon> "요정들의 공격을 제어합니다. 공격 중지 <->
    //   공격 재개, 쿨타임 1초", <37::16202_setskill01> "요정들에게 합동 공격을 명령합니다. 페어리 소울 150 소모, 엘레멘탈 어택 피해량 244,580%".
    //  epic.etc gives ap 41588 / 41589 / 41590 (fire / water / wind dummies) -> fairymanager 109134795 Basic2.act summons 불꽃의 앰버 109127715,
    //   폭포의 아쿠아 109127716, 폭풍의 실키 109127717 near the wearer. Each fairy's manager Check.act:
    //    every 200 ms, an enemy within 1000 px -> the basic attack (custom action 2), then 2000 ms (water 3000 ms) before the next check.
    //    Basic attacks (the hit object is created at the target, "PRIORITY HIGH"):
    //     fire  Fire_Basic_attack.act frame 3 (300 ms) -> 109127919 Fire_basic.obj (FireA_00.ani, [ATTACK BOX] -150 -15 . 300 300 on frames
    //           15-18, frame 15 at 620 ms -> one hit at 920 ms); basic_attack.atk [equipment object damage] 297700
    //     water Water_Basic_attack.act frame 3 (360 ms) -> 109127921 Water_special.obj (WaterExplosion_00.ani box -100 -125 . 200 200 on
    //           frames 0 / 3 / 6, [ATTACKRECT] RESET at 2 and 5 -> hits at 0 / 150 / 300 ms of the object); special_attack.atk 123566
    //     wind  Wind_Basic_attack.act frame 0 -> 109128051 Wind_basic.obj (Slash000_ETC2_00.ani; from its frame 1 = 600 ms [CHECK TIME EX]
    //           100 [REPEAT] 4 [IMMEDIATE], enemies within 100 px -> [APPEND HIT AT DAMAGER POS]); basic_attack.atk 79350
    //    (the epic.etc [simulator object damage] confirms the totals: 297700 / 2000 ms, 370700 / 3000 ms (3 x 123566), 317400 / 2000 ms (4 x 79350))
    //   B ([use command] [command tag] 0, cool time 1000, grouping 0): ap 41900 hold <-> ap 41899 attack ([parameter state] 0 flips). Hold stops
    //    the checks; after the resume the fairies' 'AUTO ATTACK' trigger waits 2000 ms (water 3000 ms) before they attack again.
    //   Gauge (ap 41995 `check count` 0..200): [attack success] (cool time 1000) +10, [hit] (cool time 1000) -5; >= 150 -> ap 41977.
    //   [command tag] 1 (ap 41977, gauge >= 150, [enemy exists] < 1000, cool time 500): -150 and 109128081 SpecialAttackOn.act -> each fairy
    //    custom action 3 at once (also while held or mid basic attack):
    //     fire  Fire_Special_attack.act frame 2 (200 ms) -> 109127920 Fire_special.obj (FireB_00.ani box -200 -150 . 400 300 frames 11-13,
    //           frame 11 at 605 ms -> one hit at 805 ms); special_attack.atk 746839
    //     water Water_Special_attack.act frame 0 -> 109127922 Water_basic.obj at the target (RainLoopFront_00.ani; [CHECK TIME EX] 100
    //           [REPEAT] 10 [IMMEDIATE] within 300 px; destroyed at frame 18 = 1880 ms) -> 10 hits at 0..900 ms; special_attack2.atk 74684
    //     wind  Wind_Special_attack.act frame 0 -> 109128052 Wind_special.obj at the target (TornadoStartFront_00.ani; [CHECK TIME EX] 100
    //           [REPEAT] 10 [IMMEDIATE] within 200 px; destroyed at frame 5 = 1200 ms) -> 10 hits at 0..900 ms; special_attack.atk 85780
    //   [time] 500 [cooltime] 3000 -> [restore] hp / mp % 1 (the 16205 rule: % of the max).
    //  Damage: [equipment object damage] N -> N / 1000 x RaidPcLoadout.AttackTerm per hit (the rule of 16208 낙뢰 / 16204 청룡, 0.1 % units).
    //   The zones use SetSpellTag with SourceAction = -1 - po (no element: every .atk has [no element]; they do not trigger [attack success]).
    //  REPEAT N IMMEDIATE = N hits starting at once (the 16204 청룡 reading, which matches its set text).
    //  미확인 (reported): the elemental attack from the data is 746839 + 10 x 74684 + 10 x 85780 = 2,351,479 (235,148 %) while the set text and
    //   [simulator object damage] 162024 say 2,445,800 (244,580 %) -- the data is used. Tornado's frame-2 [SET TRIGGER ENABLE] 1 `ON` is read as
    //   not restarting its repeat count.
    //  기본값 (미확인): the fairies stay with the wearer (their roaming Move1 / teleport Move2 is not simulated): the 1000 px checks are measured
    //   from the wearer; "PRIORITY HIGH" = the boss when it is in reach, else the nearest mob; [POS] 0 0 0 under a CHECKUP OBJECT behaviour =
    //   at the target; the 200 / 250 ms check grids are not simulated (checks every tick); the first attack may come right after equipping.
    //  PROJECT RULE (one [장비 옵션 조작키] here, the data has two [command tag]s and no key mapping is proven): B issues tag 1 (엘레멘탈 어택)
    //   when its conditions hold (gauge >= 150, an enemy within 1000 px, its 500 ms cool time), otherwise tag 0 (공격 중지 <-> 재개).
    //  Not here: 실키 ap 41596 windbuff.apd `change status` attack / cast / move speed 150 (= +15 %, 10 s renewed every 500 ms = always on):
    //   the speed sums live in the shared RaidSetEffects (proposed diff in the 2026-12-11 report). Looks: events SetFairyAttack /
    //   SetFairySpecial / SetFairyHold / SetFairyGauge (no client code this round).
    public static class RaidNobleFairy
    {
        public const int Set = 16202;
        public const int Fire = 0, Water = 1, Wind = 2, Fairies = 3;
        public const int GaugeMax = 200, GaugeNeed = 150, GaugeGain = 10, GaugeLoss = 5, GaugeCoolMs = 1000;
        public const int HoldCoolMs = 1000, SpecialCoolMs = 500, RegenEveryMs = 3000;
        public const float RegenRate = .01f, CheckRangePx = 1000f;
        // per fairy: basic period (Check.act trigger 3), resume wait ('AUTO ATTACK'), basic object spawn time, basic / special busy time
        public static readonly int[] PeriodMs = { 2000, 3000, 2000 };
        public static readonly int[] ResumeMs = { 2000, 3000, 2000 };
        public static readonly int[] BasicSpawnMs = { 300, 360, 0 };
        public static readonly int[] BasicBusyMs = { 840, 880, 840 };   // SET CUSTOM ACTION 0 at atk1 frame 9 / 7 / 7
        public static readonly int[] SpecialBusyMs = { 1000, 840, 980 }; // SET CUSTOM ACTION 0 at atk2 frame 10 / 7 / 7
        public static readonly int[] BasicPo = { 109127919, 109127921, 109128051 };
        public static readonly int[] SpecialPo = { 109127920, 109127922, 109128052 };

        public struct Hit
        {
            public float Rate;     // [equipment object damage] / 1000 (x AttackTerm)
            public int[] Ms;       // from the attack start
            public float X0, X1, Y0, Y1, RadiusPx; // box (source px) or a circle radius (RadiusPx > 0)
        }

        public static readonly Hit[] Basic =
        {
            new Hit { Rate = 297700f / 1000f, Ms = new[] { 920 }, X0 = -150f, X1 = 150f, Y0 = -15f, Y1 = 285f },
            new Hit { Rate = 123566f / 1000f, Ms = new[] { 360, 510, 660 }, X0 = -100f, X1 = 100f, Y0 = -125f, Y1 = 75f },
            new Hit { Rate = 79350f / 1000f, Ms = new[] { 600, 700, 800, 900 }, RadiusPx = 100f },
        };

        public static readonly Hit[] Special =
        {
            new Hit { Rate = 746839f / 1000f, Ms = new[] { 805 }, X0 = -200f, X1 = 200f, Y0 = -150f, Y1 = 150f },
            new Hit { Rate = 74684f / 1000f, Ms = new[] { 0, 100, 200, 300, 400, 500, 600, 700, 800, 900 }, RadiusPx = 300f },
            new Hit { Rate = 85780f / 1000f, Ms = new[] { 0, 100, 200, 300, 400, 500, 600, 700, 800, 900 }, RadiusPx = 200f },
        };

        // SetSkillI slots: per fairy f: 4f ready tick, 4f+1 basic start tick + 1 (0 none), 4f+2 basic room, 4f+3 resume tick
        public const int IInit = 12, ISpecial = 13, ISpecialRoom = 14, IGauge = 15, IGainReady = 16, ILossReady = 17, IHold = 18,
            IHoldReady = 19, ISpecialReady = 20, IRegenNext = 21;
        // SetSkillF slots: 2f / 2f+1 basic target, 6 / 7 special target
        public const int FSpecialX = 6, FSpecialY = 7;

        public static bool Worn(PlayerState p) => p != null && RaidPcLoadout.EffectSet(p) == Set;

        public static int Gauge(PlayerState p) => Worn(p) ? p.SetSkillI[IGauge] : 0;

        public static bool Held(PlayerState p) => Worn(p) && p.SetSkillI[IHold] != 0;

        public static float ElementalAttackRate()
        {
            float r = 0f;

            foreach (var h in Special)
            {
                r += h.Rate * h.Ms.Length;
            }

            return r;
        }
    }

    public partial class RaidSimulation
    {
        partial void Tick16202(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            var I = p.SetSkillI;
            var F = p.SetSkillF;

            if (I[RaidNobleFairy.IInit] == 0)
            {
                I[RaidNobleFairy.IInit] = 1;

                for (int f = 0; f < RaidNobleFairy.Fairies; f++)
                {
                    I[4 * f] = TickIndex;
                    I[4 * f + 3] = TickIndex;
                }

                I[RaidNobleFairy.IRegenNext] = TickIndex;
            }

            if (p.Hp <= 0f || p.Departed)
            { // [my attack state] die: the fairies and their objects are removed
                for (int f = 0; f < RaidNobleFairy.Fairies; f++)
                {
                    I[4 * f + 1] = 0;
                }

                I[RaidNobleFairy.ISpecial] = 0;
                return;
            }

            if (TickIndex >= I[RaidNobleFairy.IRegenNext])
            {
                I[RaidNobleFairy.IRegenNext] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.RegenEveryMs);
                p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * RaidNobleFairy.RegenRate);
                p.Mp = Mathf.Min(p.MaxMp, p.Mp + p.MaxMp * RaidNobleFairy.RegenRate);
            }

            bool pressed = false;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    pressed = true;
                }
            }

            if (pressed)
            {
                FairyCommand(p);
            }

            int specialAge = I[RaidNobleFairy.ISpecial] > 0 ? TickIndex - (I[RaidNobleFairy.ISpecial] - 1) : -1;

            for (int f = 0; f < RaidNobleFairy.Fairies; f++)
            {
                bool specialBusy = specialAge >= 0 && specialAge < RaidSetEffects.Ticks(RaidNobleFairy.SpecialBusyMs[f]);

                if (I[RaidNobleFairy.IHold] == 0 && !specialBusy && I[4 * f + 1] == 0 && TickIndex >= I[4 * f] && TickIndex >= I[4 * f + 3]
                    && FairyTarget(p, out var target))
                {
                    I[4 * f + 1] = TickIndex + 1;
                    I[4 * f + 2] = p.RoomId;
                    I[4 * f] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.PeriodMs[f]);
                    F[2 * f] = target.x;
                    F[2 * f + 1] = target.y;
                    var e = Emit2("SetFairyAttack", target, f, -1);
                    e.SourceId = p.Id;
                    e.RoomId = p.RoomId;
                }

                if (I[4 * f + 1] > 0)
                {
                    int age = TickIndex - (I[4 * f + 1] - 1);
                    var h = RaidNobleFairy.Basic[f];
                    FairyHits(p, h, RaidNobleFairy.BasicPo[f], new Vector2(F[2 * f], F[2 * f + 1]), age, I[4 * f + 2]);

                    if (age >= RaidSetEffects.Ticks(h.Ms[h.Ms.Length - 1]))
                    {
                        I[4 * f + 1] = 0;
                    }
                }
            }

            if (specialAge >= 0)
            {
                var at = new Vector2(F[RaidNobleFairy.FSpecialX], F[RaidNobleFairy.FSpecialY]);
                int last = 0;

                for (int f = 0; f < RaidNobleFairy.Fairies; f++)
                {
                    var h = RaidNobleFairy.Special[f];
                    FairyHits(p, h, RaidNobleFairy.SpecialPo[f], at, specialAge, I[RaidNobleFairy.ISpecialRoom]);
                    last = Math.Max(last, RaidSetEffects.Ticks(h.Ms[h.Ms.Length - 1]));
                }

                if (specialAge >= last)
                {
                    I[RaidNobleFairy.ISpecial] = 0;
                }
            }
        }

        // the B key: tag 1 (엘레멘탈 어택) when it can fire, else tag 0 (공격 중지 <-> 재개) -- PROJECT RULE, see the header
        void FairyCommand(PlayerState p)
        {
            var I = p.SetSkillI;

            if (I[RaidNobleFairy.IGauge] >= RaidNobleFairy.GaugeNeed && TickIndex >= I[RaidNobleFairy.ISpecialReady] && FairyTarget(p, out var target))
            {
                I[RaidNobleFairy.IGauge] -= RaidNobleFairy.GaugeNeed;
                I[RaidNobleFairy.ISpecialReady] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.SpecialCoolMs);
                I[RaidNobleFairy.ISpecial] = TickIndex + 1;
                I[RaidNobleFairy.ISpecialRoom] = p.RoomId;
                p.SetSkillF[RaidNobleFairy.FSpecialX] = target.x;
                p.SetSkillF[RaidNobleFairy.FSpecialY] = target.y;

                for (int f = 0; f < RaidNobleFairy.Fairies; f++)
                { // custom action 3 replaces a running basic attack whose object is not out yet
                    if (I[4 * f + 1] > 0 && TickIndex - (I[4 * f + 1] - 1) < RaidSetEffects.Ticks(RaidNobleFairy.BasicSpawnMs[f]))
                    {
                        I[4 * f + 1] = 0;
                    }
                }

                var e = Emit2("SetFairySpecial", target, I[RaidNobleFairy.IGauge], -1);
                e.SourceId = p.Id;
                e.RoomId = p.RoomId;
                return;
            }

            if (TickIndex < I[RaidNobleFairy.IHoldReady])
            {
                return;
            }

            I[RaidNobleFairy.IHoldReady] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.HoldCoolMs);
            I[RaidNobleFairy.IHold] = I[RaidNobleFairy.IHold] == 0 ? 1 : 0;

            if (I[RaidNobleFairy.IHold] == 0)
            {
                for (int f = 0; f < RaidNobleFairy.Fairies; f++)
                {
                    I[4 * f + 3] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.ResumeMs[f]);
                }
            }

            Emit("SetFairyHold", p.Position, I[RaidNobleFairy.IHold], p.Id);
        }

        // "PRIORITY HIGH" within 1000 px of the wearer: the boss first, else the nearest mob (기본값)
        bool FairyTarget(PlayerState p, out Vector2 target)
        {
            target = p.Position;
            var near = SetEnemiesNear(p, RaidNobleFairy.CheckRangePx);

            if (near.Count == 0)
            {
                return false;
            }

            bool boss = p.RoomId == BossRoomId && Boss.Hp > 0f && !BossUntargetable && Boss.TransitionTime <= 0f
                && SetDistancePx(p, Boss.Position) <= RaidNobleFairy.CheckRangePx;
            target = near[0];

            if (!boss)
            {
                float best = float.MaxValue;

                foreach (var v in near)
                {
                    float d = SetDistancePx(p, v);

                    if (d < best)
                    {
                        best = d;
                        target = v;
                    }
                }
            }

            return true;
        }

        void FairyHits(PlayerState p, RaidNobleFairy.Hit h, int po, Vector2 at, int age, int room)
        {
            for (int i = 0; i < h.Ms.Length; i++)
            {
                if (RaidSetEffects.Ticks(h.Ms[i]) != age)
                {
                    continue;
                }

                bool circle = h.RadiusPx > 0f;
                float ox = circle ? 0f : (h.X0 + h.X1) * .5f, oy = circle ? 0f : (h.Y0 + h.Y1) * .5f;
                float hx = circle ? h.RadiusPx : (h.X1 - h.X0) * .5f, hy = circle ? h.RadiusPx : (h.Y1 - h.Y0) * .5f;
                AddZone(new AttackZone
                {
                    Center = at + new Vector2(ox * RaidPcSkills.HitScale / RaidPcSkills.PxX, oy * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    HalfSize = new Vector2(hx * RaidPcSkills.HitScale / RaidPcSkills.PxX, hy * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    Shape = circle ? ZoneShape.Ellipse : ZoneShape.Box,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = h.Rate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = SetSpellTag,
                    FromPlayer = true,
                    RoomId = room,
                    OwnerId = p.Id,
                    SourceAction = -1 - po,
                    HitIndex = i,
                    Skill = -1,
                    Facing = p.Facing,
                    Age = 0f
                });
            }
        }

        // [attack success] 1 [cooltime] 1000 -> ap 41995 + 10 (max 200)
        partial void Hit16202(PlayerState p, AttackZone zone, Vector2 target)
        {
            var I = p.SetSkillI;

            if (TickIndex < I[RaidNobleFairy.IGainReady] || I[RaidNobleFairy.IGauge] >= RaidNobleFairy.GaugeMax)
            {
                return;
            }

            I[RaidNobleFairy.IGainReady] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.GaugeCoolMs);
            I[RaidNobleFairy.IGauge] = Math.Min(RaidNobleFairy.GaugeMax, I[RaidNobleFairy.IGauge] + RaidNobleFairy.GaugeGain);
            Emit("SetFairyGauge", p.Position, I[RaidNobleFairy.IGauge], p.Id);
        }

        // [hit] 1 [cooltime] 1000 -> ap 41995 - 5 (min 0); the damage itself is unchanged
        partial void Incoming16202(PlayerState p, ref float damage)
        {
            var I = p.SetSkillI;

            if (TickIndex < I[RaidNobleFairy.ILossReady] || I[RaidNobleFairy.IGauge] <= 0)
            {
                return;
            }

            I[RaidNobleFairy.ILossReady] = TickIndex + RaidSetEffects.Ticks(RaidNobleFairy.GaugeCoolMs);
            I[RaidNobleFairy.IGauge] = Math.Max(0, I[RaidNobleFairy.IGauge] - RaidNobleFairy.GaugeLoss);
            Emit("SetFairyGauge", p.Position, I[RaidNobleFairy.IGauge], p.Id);
        }
    }
}
