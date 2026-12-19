#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16204 용투장의 난 (용왕) equipment skills.
    //  Research/set-skills-20261211/explain_set15_16204_16208_16209.txt):
    //   epic.etc always: ap 41523 Rising_Sun/Cube_Limit_Epic.apd `limit skill use item` [int data] 30 1 (text "소모량 30개로 고정" cap).
    //   [용왕의 불꽃] (default; [time] 200 + not 41864 / 41865 -> ap 41864 Red_effect.apd (look) + ap 41882 Consume_reduce_epic.apd
    //    `skill data up` [all] [skill consume item] + -3, [int data] 1 100 (text "무색 큐브 조각 소모량 3개 감소 - 최소 1개 이하로 감소하지 않음")
    //    + [unique stat by condition] 0..2 attack / cast / move speed + 100 (= 모든 속도 +10 %, already in RaidSetEffects.TierAllSpeedPercent).
    //   [용왕의 승천] 청룡: RaidSimulation.Elements.cs BlueDragon (unchanged).
    //   [재해가 깃든 여의주] [command] (USEITEMSKILL) + [if] [my appendage] 41864 [use command] 1 [command tag] 0 [cooltime] 60000 [then]
    //    [equipment duration] 30000 ap 41865 Red_effect_enforce.apd, remove 41864 / 41882 -> B: 30 s of [용왕의 여의주], cool time 60 s.
    //   [용왕의 여의주] (41865 and not 41864): [unique stat by condition] slots 0..2 speed + 300 (the same slots as the +100: 모든 속도 +30 %
    //    instead of +10 %), slot 3 `skill attack bonus rate` % 3 (= 최종 데미지 +3 %, the project's [skill attack bonus rate] rule as 16205),
    //    slot 4 `consume item rate` % 5000 (x51) with the 30 cap of ap 41523 -> every cube skill costs 30 (text "소모량 30개로 고정");
    //    [use skill condition] `use skill item` >= 1 [cooltime] 3000 [start cooltime on equip] 3000 -> 'enemy near' -1 [passive object]
    //    109128187 rising_sun/White_normal.obj: White_normal.act [CHECK TIME EX] 200 [REPEAT] 3 [IMMEDIATE] -> every enemy within
    //    [DISTANCE] <= 200 px [APPEND HIT AT DAMAGER POS]; White_normal.atk [equipment object damage] 50067 (0.1 % units) [no element]
    //    -> 3 x 5,006.7 % = 15,020 % (text "백룡 강습 피해량 : 15,020%", [simulator object damage] 162041 150200).
    //  Built here: the B command / 30 s state / 60 s cool time, 최종 +3 %, the cube costs (불꽃 max(1, n - 3), 여의주 30; both capped 30),
    //   백룡 (3 hits at 0 / 200 / 400 ms like the 청룡 reading of [CHECK TIME EX], 200 px circle at the nearest enemy, cool 3 s from equip).
    //  Needs the lead (shared files): the +20 % speed delta of 여의주 (DragonKingSpeedBonus below is not yet added into SetAttackSpeedBonus /
    //   SetCastSpeedBonus / SetMoveSpeedBonus), a set-skill zone tag (the white dragon uses RaidSetEffects.BlueDragonTag: [no element], no
    //   [attack success] recursion -- the same rules), RaidCubes.Ready with the changed cost (today a 여의주 skill can start with < 30 cubes
    //   and then takes what is left).
    //  미확인 / PROJECT RULE: [is ready to parry] on the command is not modelled (alive + not departed only); the 200 ms [time] poll that
    //   restores 불꽃 after the 30 s is taken as immediate; 'enemy near' = the nearest enemy of the wearer's room at any distance; with no
    //   enemy the white dragon is not spawned and its cool time is not spent; the 여의주 look (ap 41865 DragonSymbol*) is client work
    //   (events SetDragonPearl / SetDragonPearlEnd / SetWhiteDragon).
    public static class RaidDragonKing
    {
        public const int Set = 16204;
        public const int PearlMs = 30000, PearlCoolMs = 60000, WhiteCoolMs = 3000, WhiteHits = 3, WhiteEveryMs = 200;
        public const float PearlFinal = 1.03f, PearlSpeedDelta = .20f; // +30 % replaces the +10 % of 불꽃
        public const float WhiteRate = 50067f / 1000f, WhiteRangePx = 200f;
        public const int CubeReduce = 3, CubeMin = 1, CubeCap = 30, PearlCubeRatePct = 5000;

        // SetSkillI slots
        public const int IInit = 0, IPearlUntil = 1, ICmdReady = 2, IWhiteReady = 3, IWhiteStart = 4, IWhiteRoom = 5, IWhiteFacing = 6, IWhiteDone = 7;
        // SetSkillF slots
        public const int FWhiteX = 0, FWhiteY = 1;

        public static bool Worn(PlayerState p) => p != null && RaidSetEffects.SetPointTiers && RaidPcLoadout.EffectSet(p) == Set;

        public static bool Pearl(PlayerState p) => Worn(p) && p.SetSkillI[IPearlUntil] > 0;

        // cubes one cast of a skill with raw .skl [consume item] 3037 count `raw` takes
        public static int CubeUse(PlayerState p, int raw)
        {
            if (raw <= 0 || !Worn(p))
            {
                return raw;
            }

            int use = Pearl(p)
                ? raw * (100 + PearlCubeRatePct) / 100
                : Math.Max(CubeMin, raw - CubeReduce);
            return Math.Min(CubeCap, use);
        }
    }

    public partial class RaidSimulation
    {
        // 여의주 모든 속도 +30 % instead of +10 % (fraction, like the other Set*SpeedBonus parts)
        public float DragonKingSpeedBonus(PlayerState p) => RaidDragonKing.Pearl(p) ? RaidDragonKing.PearlSpeedDelta : 0f;

        partial void Tick16204(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            if (!RaidDragonKing.Worn(p))
            {
                return;
            }

            var I = p.SetSkillI;

            if (I[RaidDragonKing.IInit] == 0)
            {
                I[RaidDragonKing.IInit] = 1;
                I[RaidDragonKing.ICmdReady] = TickIndex;
                I[RaidDragonKing.IWhiteReady] = TickIndex + RaidSetEffects.Ticks(RaidDragonKing.WhiteCoolMs); // [start cooltime on equip] 3000
            }

            if (I[RaidDragonKing.IPearlUntil] > 0 && TickIndex >= I[RaidDragonKing.IPearlUntil])
            {
                I[RaidDragonKing.IPearlUntil] = 0; // ap 41865 ends -> 불꽃 (41864 / 41882) again
                Emit("SetDragonPearlEnd", p.Position, 0f, p.Id);
            }

            bool pressed = false;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    pressed = true;
                }
            }

            if (pressed && p.Hp > 0f && !p.Departed && I[RaidDragonKing.IPearlUntil] == 0 && TickIndex >= I[RaidDragonKing.ICmdReady])
            {
                I[RaidDragonKing.IPearlUntil] = TickIndex + RaidSetEffects.Ticks(RaidDragonKing.PearlMs);
                I[RaidDragonKing.ICmdReady] = TickIndex + RaidSetEffects.Ticks(RaidDragonKing.PearlCoolMs);
                Emit("SetDragonPearl", p.Position, RaidDragonKing.PearlMs / 1000f, p.Id);
            }

            WhiteDragonStep(p);
        }

        // a skill was cast (its MP and the raw cube count are already paid): the set's cube cost, then 백룡
        partial void Cast16204(PlayerState p, SkillDef d)
        {
            if (!RaidDragonKing.Worn(p) || p.SetSkillI[RaidDragonKing.IInit] == 0)
            {
                return;
            }

            int raw = RaidCubes.Cost(d);

            if (raw <= 0)
            {
                return; // [use skill condition] `use skill item` >= 1
            }

            if (p.Cubes >= 0)
            {
                p.Cubes = Math.Max(0, p.Cubes + raw - RaidDragonKing.CubeUse(p, raw));
            }

            var I = p.SetSkillI;

            if (!RaidDragonKing.Pearl(p) || TickIndex < I[RaidDragonKing.IWhiteReady])
            {
                return;
            }

            var near = SetEnemiesNear(p, float.MaxValue);

            if (near.Count == 0)
            {
                return;
            }

            Vector2 at = near[0];
            float best = SetDistancePx(p, at);

            for (int i = 1; i < near.Count; i++)
            {
                float dist = SetDistancePx(p, near[i]);

                if (dist < best)
                {
                    best = dist;
                    at = near[i];
                }
            }

            I[RaidDragonKing.IWhiteReady] = TickIndex + RaidSetEffects.Ticks(RaidDragonKing.WhiteCoolMs);
            I[RaidDragonKing.IWhiteStart] = TickIndex + 1; // stored + 1 (0 = none); the hits are made by the set step (Tick)
            I[RaidDragonKing.IWhiteRoom] = p.RoomId;
            I[RaidDragonKing.IWhiteFacing] = p.Facing;
            I[RaidDragonKing.IWhiteDone] = 0;
            p.SetSkillF[RaidDragonKing.FWhiteX] = at.x;
            p.SetSkillF[RaidDragonKing.FWhiteY] = at.y;
        }

        // 백룡: hit h at age h x 200 ms (IMMEDIATE = the first at once), every enemy within 200 px of the object
        void WhiteDragonStep(PlayerState p)
        {
            var I = p.SetSkillI;

            if (I[RaidDragonKing.IWhiteStart] == 0)
            {
                return;
            }

            int start = I[RaidDragonKing.IWhiteStart] - 1;
            int age = TickIndex - start;
            var at = new Vector2(p.SetSkillF[RaidDragonKing.FWhiteX], p.SetSkillF[RaidDragonKing.FWhiteY]);
            int room = I[RaidDragonKing.IWhiteRoom];

            if (I[RaidDragonKing.IWhiteDone] == 0)
            {
                var e = Emit2("SetWhiteDragon", at, RaidDragonKing.Set, -1);
                e.SourceId = p.Id;
                e.RoomId = room;
                e.Facing = I[RaidDragonKing.IWhiteFacing];
            }

            while (I[RaidDragonKing.IWhiteDone] < RaidDragonKing.WhiteHits
                && age >= RaidSetEffects.Ticks(I[RaidDragonKing.IWhiteDone] * RaidDragonKing.WhiteEveryMs))
            {
                int h = I[RaidDragonKing.IWhiteDone]++;
                AddZone(new AttackZone
                {
                    Center = at,
                    HalfSize = new Vector2(
                        RaidDragonKing.WhiteRangePx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        RaidDragonKing.WhiteRangePx * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    Shape = ZoneShape.Ellipse,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidDragonKing.WhiteRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = RaidSetEffects.BlueDragonTag, // [no element], not an [attack success] source (see the header)
                    FromPlayer = true,
                    RoomId = room,
                    OwnerId = p.Id,
                    SourceAction = -16204,
                    HitIndex = h,
                    Skill = -1,
                    Facing = I[RaidDragonKing.IWhiteFacing],
                    Age = 0f
                });
            }

            if (I[RaidDragonKing.IWhiteDone] >= RaidDragonKing.WhiteHits)
            {
                I[RaidDragonKing.IWhiteStart] = 0;
            }
        }
    }

    public static partial class RaidSetSkills
    {
        static partial void Final16204(PlayerState p, ref float f)
        {
            if (RaidDragonKing.Pearl(p))
            {
                f *= RaidDragonKing.PearlFinal;
            }
        }
    }
}
