#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16209 고대 전장의 발키리 equipment skills.
    //  16209_set15_buff in Research/set-skills-20261211/explain_set15_16204_16208_16209.txt; ANI frames 16209/ani_frames.txt):
    //   [돌파] [command] (RIGHT) (USEITEMSKILL), [command tag] 0, [cooltime] 8000, [start cooltime on equip] 8000 -> ap 41957 atk_01.apd
    //    `state equipment appendage` object 109128130 16209_partset/atk_01.obj: atk_01_start.act (DashStart_Body 60 / 60 / 80 ms, frame 2
    //    -> custom action 0 at 120 ms) -> atk_01_loop.act (DashAttack_Body, [ATTACK BOX] -100 -50 0 200 100 200 on every frame, no
    //    [ATTACKRECT] RESET -> one hit per enemy; INTERPOLATION MOVE [FRAME] 0 10 OFFSET 800 ACCEL, MY DIRECTION; [CHECK TIME] 100 -> custom
    //    action 1) -> atk_01_end.act (DashEnd_Body 4 x 60 ms, INTERPOLATION MOVE [FRAME] 0 3 OFFSET 200). atk_01_attack.atk 139400 = 13,940 %
    //    (text "돌파 피해량 : 13,940%").
    //   [심판] [command] (DOWN) (USEITEMSKILL), tag 1, [cooltime] 15000 (from equip), [enemy exists] < 800 -> ap 41958 atk_02.apd object
    //    109128176 atk_02.obj: atk_02_basic.act [GET TARGET] 1 PRIORITY HIGH among MONSTER TEAM (text "가장 강한 적") -> [TELEPORT] TARGET -50
    //    MOVE ME + [SET MOVE PARENT WITH AXIS] 1 1 0 (the character goes with it; text "적 후방으로 이동"); Judgement_Body 18 x 38 ms,
    //    [ATTACK BOX] -100 -150 -50 400 300 400 on frames 10..12 (one hit at 380 ms). atk_02_attack.atk 259800 = 25,980 %.
    //   '발키리의 의지': [use skill condition] `use skill item` >= 1 -> [add check count] 41984 + 1 (Valkyrie_count.apd `check count` [int data]
    //    0 8 = max 8; text "무색 큐브 조각 소모 스킬 시전 시 '발키리의 의지' 획득 (최대 8)").
    //   [천벌] [attack success] + [check count appendage] 41984 >= 8 [cooltime] 20000 (from equip) -> count - 8, 'enemy' -1 [passive object]
    //    109128177 atk_03.obj: WrathOfGodStart_Body 8 x 60 ms (custom action 0 at frame 7 = 420 ms) -> atk_03_loop.act [ATTACK BOX] -400 -150 0
    //    800 300 300, [ATTACKRECT] RESET at 0 / 100 / ... / 900 ms -> 10 hits x 27,871 % (atk_03_attack.atk 278710; text "천벌 피해량 :
    //    278,710%", [simulator object damage] 162092 2787100). [buff character] yes: + heal_buff.obj 109132389 (look only) and [target] party
    //    800 [restore] hp % 10 / mp % 10 (text 16209_set15_buff "주변 800px 내 파티원 HP/MP 10% 회복").
    //  Not part of the epic tier: 강림 (16209_equipment_skill_explain_4, 120 s) and the oath texts -- not in epic.etc, not built.
    //  미확인 / PROJECT RULE (all labelled at the code):
    //   * `state equipment appendage` [int data] (50 0 50 0 250 200 150 150 0 1000 1 0 1 1) meaning is unknown (ENGINE-Q8: factory not
    //     analysed) -- no invincibility / super armor / input lock is given; the character is moved with the object (text "융합하여 돌진").
    //   * 돌파 distance: the loop is left after 100 ms of its 800 px / 600 ms ACCEL move -> read as linear (133 px), then the end's 200 px
    //     over 180 ms (frames 0..3); the curve of ACCEL is unknown. The hit is one box covering the loop's path, at the loop start.
    //   * 심판 side: TARGET -50 read as 50 px on the far side of the target from the wearer, the wearer then facing the target; "가장 강한
    //     적" = the boss when it is in range, else the mob with the largest MaxHp (ties: nearest).
    //   * the direction commands: (RIGHT) = |Move.x| > .5 (the wearer turns to it, as a DNF command input does), (DOWN) = Move.y < -.5; both
    //     held -> the larger axis. [is ready to parry] is not modelled (alive + not departed + no Valkyrie action running).
    //   * the 'party' of the heal includes the wearer and needs the same room.
    //  Zones use RaidSetEffects.BlueDragonTag ([no element] and no [attack success] recursion, like the other set objects) until the lead adds
    //   a set-skill tag.
    public static class RaidValkyrie
    {
        public const int Set = 16209;
        public const int DashCoolMs = 8000, JudgeCoolMs = 15000, WrathCoolMs = 20000, WillMax = 8;
        public const float DashRate = 139400f / 1000f, JudgeRate = 259800f / 1000f, WrathRate = 278710f / 1000f;
        // 돌파 timeline (ms from the press)
        public const int DashLoopMs = 120, DashLoopLenMs = 100, DashEndLenMs = 180, DashEndAniMs = 240;
        public const float DashLoopFullPx = 800f, DashLoopFullMs = 600f, DashEndPx = 200f, DashHalfXPx = 100f, DashHalfYPx = 50f;
        public static float DashLoopPx => DashLoopFullPx * DashLoopLenMs / DashLoopFullMs; // 133.3 px (linear reading, 미확인)
        // 심판
        public const float JudgeRangePx = 800f, JudgeBehindPx = 50f, JudgeOffsetXPx = 100f, JudgeHalfXPx = 200f, JudgeHalfYPx = 150f;
        public const int JudgeHitMs = 380, JudgeBodyMs = 684;
        // 천벌
        public const int WrathLoopMs = 420, WrathHits = 10, WrathEveryMs = 100;
        public const float WrathHalfXPx = 400f, WrathHalfYPx = 150f, HealRangePx = 800f, HealRate = .10f;

        // SetSkillI slots (ticks are stored + 1 where 0 means none)
        public const int IInit = 0, IDashReady = 1, IJudgeReady = 2, IWrathReady = 3, IWill = 4,
            IDashStart = 5, IDashFacing = 6, IDashHit = 7,
            IJudgeStart = 8, IJudgeFacing = 9, IJudgeRoom = 10,
            IWrathStart = 11, IWrathFacing = 12, IWrathRoom = 13, IWrathDone = 14;
        // SetSkillF slots
        public const int FDashMoved = 0, FJudgeX = 1, FJudgeY = 2, FWrathX = 3, FWrathY = 4;

        public static bool Worn(PlayerState p) => p != null && RaidSetEffects.SetPointTiers && RaidPcLoadout.EffectSet(p) == Set;

        public static int Will(PlayerState p) => Worn(p) ? p.SetSkillI[IWill] : 0;

        public static bool Busy(PlayerState p) => p.SetSkillI[IDashStart] != 0 || p.SetSkillI[IJudgeStart] != 0;
    }

    public partial class RaidSimulation
    {
        static float SetPx(float px) => px * RaidPcSkills.HitScale / RaidPcSkills.PxX;

        static float SetPy(float px) => px * RaidPcSkills.HitScale / RaidPcSkills.PxY;

        partial void Tick16209(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            if (!RaidValkyrie.Worn(p))
            {
                return;
            }

            var I = p.SetSkillI;

            if (I[RaidValkyrie.IInit] == 0)
            { // [start cooltime on equip] on all three
                I[RaidValkyrie.IInit] = 1;
                I[RaidValkyrie.IDashReady] = TickIndex + RaidSetEffects.Ticks(RaidValkyrie.DashCoolMs);
                I[RaidValkyrie.IJudgeReady] = TickIndex + RaidSetEffects.Ticks(RaidValkyrie.JudgeCoolMs);
                I[RaidValkyrie.IWrathReady] = TickIndex + RaidSetEffects.Ticks(RaidValkyrie.WrathCoolMs);
            }

            PlayerCommand press = null;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    press = c;
                }
            }

            if (press != null && p.Hp > 0f && !p.Departed && !RaidValkyrie.Busy(p))
            {
                float mx = press.Move.x, my = press.Move.y;
                bool right = Math.Abs(mx) > .5f, down = my < -.5f;

                if (right && down)
                {
                    right = Math.Abs(mx) >= Math.Abs(my);
                    down = !right;
                }

                if (right && TickIndex >= I[RaidValkyrie.IDashReady])
                {
                    p.Facing = mx > 0f ? 1 : -1;
                    I[RaidValkyrie.IDashReady] = TickIndex + RaidSetEffects.Ticks(RaidValkyrie.DashCoolMs);
                    I[RaidValkyrie.IDashStart] = TickIndex + 1;
                    I[RaidValkyrie.IDashFacing] = p.Facing;
                    I[RaidValkyrie.IDashHit] = 0;
                    p.SetSkillF[RaidValkyrie.FDashMoved] = 0f;
                    Emit("SetValkyrieDash", p.Position, p.Facing, p.Id);
                }
                else if (down && TickIndex >= I[RaidValkyrie.IJudgeReady] && JudgeTarget(p, out Vector2 target))
                {
                    int dir = target.x > p.Position.x ? 1 : target.x < p.Position.x ? -1 : p.Facing;
                    p.Position = ArenaMoveFor(p, p.Position, new Vector2(target.x + dir * SetPx(RaidValkyrie.JudgeBehindPx), target.y));
                    p.Facing = -dir;
                    I[RaidValkyrie.IJudgeReady] = TickIndex + RaidSetEffects.Ticks(RaidValkyrie.JudgeCoolMs);
                    I[RaidValkyrie.IJudgeStart] = TickIndex + 1;
                    I[RaidValkyrie.IJudgeFacing] = p.Facing;
                    I[RaidValkyrie.IJudgeRoom] = p.RoomId;
                    p.SetSkillF[RaidValkyrie.FJudgeX] = p.Position.x;
                    p.SetSkillF[RaidValkyrie.FJudgeY] = p.Position.y;
                    Emit("SetValkyrieJudge", p.Position, p.Facing, p.Id);
                }
            }

            DashStep(p);
            JudgeStep(p);
            WrathStep(p);
        }

        // 심판 target: [enemy exists] < 800 px and [GET TARGET] PRIORITY HIGH ("가장 강한 적")
        bool JudgeTarget(PlayerState p, out Vector2 target)
        {
            target = default;

            if (p.RoomId == BossRoomId
                && Boss.Hp > 0f
                && !BossUntargetable
                && Boss.TransitionTime <= 0f
                && SetDistancePx(p, Boss.Position) < RaidValkyrie.JudgeRangePx)
            {
                target = Boss.Position;
                return true;
            }

            bool found = false;
            float bestHp = 0f, bestDist = 0f;

            foreach (var o in NabelObjectives)
            {
                if (!o.Active || o.RoomId != p.RoomId || o.Kind != NabelObjectiveKind.CorridorMob)
                {
                    continue;
                }

                float dist = SetDistancePx(p, o.Position);

                if (dist >= RaidValkyrie.JudgeRangePx)
                {
                    continue;
                }

                if (!found || o.MaxHp > bestHp || (o.MaxHp == bestHp && dist < bestDist))
                {
                    found = true;
                    bestHp = o.MaxHp;
                    bestDist = dist;
                    target = o.Position;
                }
            }

            return found;
        }

        void DashStep(PlayerState p)
        {
            var I = p.SetSkillI;

            if (I[RaidValkyrie.IDashStart] == 0)
            {
                return;
            }

            int age = TickIndex - (I[RaidValkyrie.IDashStart] - 1);
            int facing = I[RaidValkyrie.IDashFacing];
            int loop = RaidSetEffects.Ticks(RaidValkyrie.DashLoopMs), loopLen = RaidSetEffects.Ticks(RaidValkyrie.DashLoopLenMs),
                endLen = RaidSetEffects.Ticks(RaidValkyrie.DashEndLenMs);

            if (I[RaidValkyrie.IDashHit] == 0 && age >= loop)
            { // one hit per enemy: a box over the loop's path, from where the loop starts
                I[RaidValkyrie.IDashHit] = 1;
                float half = RaidValkyrie.DashLoopPx * .5f;
                AddZone(new AttackZone
                {
                    Center = p.Position + new Vector2(facing * SetPx(half), 0f),
                    HalfSize = new Vector2(SetPx(RaidValkyrie.DashHalfXPx + half), SetPy(RaidValkyrie.DashHalfYPx)),
                    Shape = ZoneShape.Box,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidValkyrie.DashRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = RaidSetEffects.BlueDragonTag,
                    FromPlayer = true,
                    RoomId = p.RoomId,
                    OwnerId = p.Id,
                    SourceAction = -16209,
                    HitIndex = 0,
                    Skill = -1,
                    Facing = facing,
                    Age = 0f
                });
            }

            // travelled px wanted at this age: loop linear 0..133 px, then the end's 200 px over 180 ms
            float want = age <= loop ? 0f
                : age <= loop + loopLen ? RaidValkyrie.DashLoopPx * (age - loop) / loopLen
                : RaidValkyrie.DashLoopPx + RaidValkyrie.DashEndPx * Math.Min(1f, (age - loop - loopLen) / (float)endLen);
            float moved = p.SetSkillF[RaidValkyrie.FDashMoved];

            if (want > moved && p.Hp > 0f)
            {
                p.Position = ArenaMoveFor(p, p.Position, p.Position + new Vector2(facing * SetPx(want - moved), 0f));
                p.SetSkillF[RaidValkyrie.FDashMoved] = want;
            }

            if (age >= loop + loopLen + RaidSetEffects.Ticks(RaidValkyrie.DashEndAniMs))
            {
                I[RaidValkyrie.IDashStart] = 0;
            }
        }

        void JudgeStep(PlayerState p)
        {
            var I = p.SetSkillI;

            if (I[RaidValkyrie.IJudgeStart] == 0)
            {
                return;
            }

            int age = TickIndex - (I[RaidValkyrie.IJudgeStart] - 1);
            int facing = I[RaidValkyrie.IJudgeFacing];

            if (age == RaidSetEffects.Ticks(RaidValkyrie.JudgeHitMs))
            {
                var at = new Vector2(p.SetSkillF[RaidValkyrie.FJudgeX], p.SetSkillF[RaidValkyrie.FJudgeY]);
                AddZone(new AttackZone
                {
                    Center = at + new Vector2(facing * SetPx(RaidValkyrie.JudgeOffsetXPx), 0f),
                    HalfSize = new Vector2(SetPx(RaidValkyrie.JudgeHalfXPx), SetPy(RaidValkyrie.JudgeHalfYPx)),
                    Shape = ZoneShape.Box,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidValkyrie.JudgeRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = RaidSetEffects.BlueDragonTag,
                    FromPlayer = true,
                    RoomId = I[RaidValkyrie.IJudgeRoom],
                    OwnerId = p.Id,
                    SourceAction = -16209,
                    HitIndex = 1,
                    Skill = -1,
                    Facing = facing,
                    Age = 0f
                });
            }

            if (age >= RaidSetEffects.Ticks(RaidValkyrie.JudgeBodyMs))
            {
                I[RaidValkyrie.IJudgeStart] = 0;
            }
        }

        void WrathStep(PlayerState p)
        {
            var I = p.SetSkillI;

            if (I[RaidValkyrie.IWrathStart] == 0)
            {
                return;
            }

            int age = TickIndex - (I[RaidValkyrie.IWrathStart] - 1);
            var at = new Vector2(p.SetSkillF[RaidValkyrie.FWrathX], p.SetSkillF[RaidValkyrie.FWrathY]);
            int loop = RaidSetEffects.Ticks(RaidValkyrie.WrathLoopMs);

            while (I[RaidValkyrie.IWrathDone] < RaidValkyrie.WrathHits
                && age >= loop + RaidSetEffects.Ticks(I[RaidValkyrie.IWrathDone] * RaidValkyrie.WrathEveryMs))
            {
                int h = I[RaidValkyrie.IWrathDone]++;
                AddZone(new AttackZone
                {
                    Center = at,
                    HalfSize = new Vector2(SetPx(RaidValkyrie.WrathHalfXPx), SetPy(RaidValkyrie.WrathHalfYPx)),
                    Shape = ZoneShape.Box,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidValkyrie.WrathRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = RaidSetEffects.BlueDragonTag,
                    FromPlayer = true,
                    RoomId = I[RaidValkyrie.IWrathRoom],
                    OwnerId = p.Id,
                    SourceAction = -16209,
                    HitIndex = 2 + h,
                    Skill = -1,
                    Facing = I[RaidValkyrie.IWrathFacing],
                    Age = 0f
                });
            }

            if (I[RaidValkyrie.IWrathDone] >= RaidValkyrie.WrathHits)
            {
                I[RaidValkyrie.IWrathStart] = 0;
            }
        }

        // a skill with a cube cost was cast: '발키리의 의지' + 1 (max 8)
        partial void Cast16209(PlayerState p, SkillDef d)
        {
            if (!RaidValkyrie.Worn(p) || RaidCubes.Cost(d) < 1)
            {
                return;
            }

            var I = p.SetSkillI;

            if (I[RaidValkyrie.IWill] < RaidValkyrie.WillMax)
            {
                I[RaidValkyrie.IWill]++;
                Emit("SetValkyrieWill", p.Position, I[RaidValkyrie.IWill], p.Id);
            }
        }

        // [attack success] with 8 wills: 천벌 at the hit enemy (made by the next set step: no zones mid-loop); buffer: party heal
        partial void Hit16209(PlayerState p, AttackZone zone, Vector2 target)
        {
            var I = p.SetSkillI;

            if (!RaidValkyrie.Worn(p)
                || I[RaidValkyrie.IInit] == 0
                || I[RaidValkyrie.IWill] < RaidValkyrie.WillMax
                || TickIndex < I[RaidValkyrie.IWrathReady]
                || I[RaidValkyrie.IWrathStart] != 0)
            {
                return;
            }

            I[RaidValkyrie.IWill] -= RaidValkyrie.WillMax;
            I[RaidValkyrie.IWrathReady] = TickIndex + RaidSetEffects.Ticks(RaidValkyrie.WrathCoolMs);
            I[RaidValkyrie.IWrathStart] = TickIndex + 1 + 1; // starts at the next tick
            I[RaidValkyrie.IWrathFacing] = p.Facing;
            I[RaidValkyrie.IWrathRoom] = zone.RoomId;
            I[RaidValkyrie.IWrathDone] = 0;
            p.SetSkillF[RaidValkyrie.FWrathX] = target.x;
            p.SetSkillF[RaidValkyrie.FWrathY] = target.y;
            var e = Emit2("SetValkyrieWrath", target, RaidValkyrie.Set, -1);
            e.SourceId = p.Id;
            e.RoomId = zone.RoomId;
            e.Facing = p.Facing;

            if (!RaidBalance.IsBuffer(p.Job))
            {
                return;
            }

            Emit("SetValkyrieHeal", p.Position, RaidValkyrie.HealRate, p.Id); // heal_buff.obj 109132389 at the wearer

            foreach (var q in Players)
            {
                if (q.Hp <= 0f || q.Departed || q.RoomId != p.RoomId || SetDistancePx(q, p.Position) > RaidValkyrie.HealRangePx)
                {
                    continue;
                }

                q.Hp = Mathf.Min(q.MaxHp, q.Hp + q.MaxHp * RaidValkyrie.HealRate);
                q.Mp = Mathf.Min(q.MaxMp, q.Mp + q.MaxMp * RaidValkyrie.HealRate);
            }
        }
    }
}
