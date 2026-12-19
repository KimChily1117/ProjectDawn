#nullable disable
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16201 짙은 그림자 equipment skills.
    //  appendage/equipment/115lv_equipment/shodow_killer/{shadow_check_count, shadow_check_count_ui, focus_on, chase}.apd,
    //  passiveobject/equipmentpassiveobject/115lv_equipment/shadow_killer/{cancel, chase}.obj + action/{cancel_basic, chase_basic, chase_end}.act,
    //  explains <37::16201_set2200_basic> / <37::16201_equipment_skill_explain_0_E> / <37::16201_equipment_skill_explain_1>.
    //  epic.etc:
    //   [if] [event use skill] `all` -1 [then] [add check count] 41812 + 1 -> one [그림자] stack per skill cast; ap 41812 `check count`
    //    [int data] 0 10, the UI ap 41813 [int data] 41812 10, text "(최대 10스택)" -> 0..10.
    //   [if] [use command] 1 [command tag] 0 [is ready to parry] [check count appendage] 41812 > 1 [then] ap 41821 focus_on.apd (state
    //    equipment appendage -> cancel.obj) + [add check count] 41812 -2 -> [그림자 속 죽음]: "스택 2개 소모, 캐릭터의 행동 중단 (각성기 제외)".
    //   [if] [use command] 1 [command tag] 1 [cooltime] 8000 [is ready to parry] [enemy exists] < 600 [check count appendage] 41812 > 6
    //    [then] ap 41815 chase.apd (-> chase.obj) + [add check count] 41812 -7 -> [희생양 추적]: "스택 7개 소모, 행동 중단 (각성기 제외),
    //    가장 강력한 적의 배후로 순간이동, 추적 범위 600px, 쿨타임 8초".
    //   chase_basic.act: at once [GET TARGET] 1 `PRIORITY` `HIGH` among same-map damageable monsters, saves its x / y (o:target_x_pos /
    //    o:target_y_pos), [SET MOVE PARENT WITH AXIS]; [CHECK TIME EX] 300 -> custom action 0 = chase_end.act: target [IS DIRECTION RIGHT] ->
    //    150 ms later [TELEPORT] MOVE PARENT to (target_x - 100, target_y - 1), [IS DIRECTION LEFT] -> (target_x + 100, target_y - 1); then
    //    [SET DIRECTION] `TO SAVE TARGET`. So the wearer lands 100 px behind the target 450 ms after the press, facing it.
    //  The cancel (ap 41821) and the chase (ap 41815) both stop the current action; awakenings are excluded ("각성기 제외"). The stacks are
    //   spent whenever the [if] passes (the [then] has no awakening condition); only the stop itself skips an awakening.
    //  PROJECT RULE (미확인): [command tag] -- 16201/epic.etc defines ONE [command] (USEITEMSKILL) but two tags; how the client picks tag 0 / 1
    //   is not in the data (16209 binds its tags to (RIGHT) / (DOWN) + the key). Here: the B key alone = tag 0 (cancel), B while a move
    //   direction is held = tag 1 (chase).
    //  PROJECT RULE (미확인): [is ready to parry] = alive, not departed, not in hit stun, not down (the engine condition is not decoded).
    //  PROJECT RULE (미확인): `PRIORITY` `HIGH` = the boss (alive, targetable, in the wearer's room); corridor mobs are not chase targets and do
    //   not count for [enemy exists]. The boss facing comes from its proven body pose (MonsterBodyPose Flip +1 = right); without a proven pose
    //   the wearer lands on the far side of the boss from where they stand.
    //  Not applied: cancel / chase looks (Cancle_* / Chase_* ANIs, flash, radial blur, sounds) -- events SetShadowStack / SetShadowCancel /
    //   SetShadowChase / SetShadowChaseLand are emitted for the client (no client code this round).
    public static partial class RaidSetSkills
    {
        public const int Shadow16201 = 16201;
        public const int ShadowMax = 10, ShadowCancelCost = 2, ShadowChaseCost = 7, ShadowChaseCoolMs = 8000, ShadowChaseSearchMs = 300, ShadowChaseMoveMs = 150;
        public const float ShadowChaseRangePx = 600f, ShadowBehindPx = 100f, ShadowBehindYPx = -1f;
        // SetSkillI slots (16201)
        public const int ShadowStacks = 0, ShadowChaseReady = 1, ShadowChaseSideTick = 2, ShadowChaseMoveTick = 3, ShadowChaseSide = 4, ShadowChaseRoom = 5,
            ShadowCancels = 6, ShadowChases = 7;
        // SetSkillF slots (16201): the saved target position (o:target_x_pos / o:target_y_pos)
        public const int ShadowTargetX = 0, ShadowTargetY = 1;

        public static int ShadowStackCount(PlayerState p) => p != null && p.SetSkillOwner == Shadow16201 ? p.SetSkillI[ShadowStacks] : 0;
    }

    public partial class RaidSimulation
    {
        partial void Cast16201(PlayerState p, SkillDef d)
        {
            if (d == null || d.Id == SkillId.Basic || d.Id == SkillId.Dash)
            {
                return; // [event use skill] `all`: skills only (the basic attack and the dodge are not skills, as RaidPieceEffects)
            }

            int before = p.SetSkillI[RaidSetSkills.ShadowStacks];
            p.SetSkillI[RaidSetSkills.ShadowStacks] = System.Math.Min(RaidSetSkills.ShadowMax, before + 1);

            if (p.SetSkillI[RaidSetSkills.ShadowStacks] != before)
            {
                Emit("SetShadowStack", p.Position, p.SetSkillI[RaidSetSkills.ShadowStacks], p.Id);
            }
        }

        partial void Tick16201(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            int[] s = p.SetSkillI;

            // a chase in flight: the side is read when chase_end starts (300 ms), the wearer moves 150 ms later
            if (s[RaidSetSkills.ShadowChaseSideTick] > 0 && TickIndex >= s[RaidSetSkills.ShadowChaseSideTick])
            {
                s[RaidSetSkills.ShadowChaseSideTick] = 0;
                s[RaidSetSkills.ShadowChaseSide] = ShadowTargetSide(p);
            }

            if (s[RaidSetSkills.ShadowChaseMoveTick] > 0 && TickIndex >= s[RaidSetSkills.ShadowChaseMoveTick])
            {
                s[RaidSetSkills.ShadowChaseMoveTick] = 0;
                ShadowChaseLand(p);
            }

            if (p.Hp <= 0f || p.Departed)
            {
                return;
            }

            PlayerCommand press = null;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    press = c;
                }
            }

            if (press == null || !ShadowReady(p))
            {
                return;
            }

            bool chaseTag = press.Move.sqrMagnitude > .0001f * .0001f; // PROJECT RULE: B + a held direction = [command tag] 1

            if (!chaseTag)
            {
                if (s[RaidSetSkills.ShadowStacks] > 1)
                {
                    s[RaidSetSkills.ShadowStacks] -= RaidSetSkills.ShadowCancelCost;
                    s[RaidSetSkills.ShadowCancels]++;
                    ShadowStop(p);
                    Emit("SetShadowCancel", p.Position, s[RaidSetSkills.ShadowStacks], p.Id);
                }

                return;
            }

            if (TickIndex < s[RaidSetSkills.ShadowChaseReady] || s[RaidSetSkills.ShadowStacks] <= 6 || !ShadowBossInReach(p, true))
            {
                return;
            }

            s[RaidSetSkills.ShadowStacks] -= RaidSetSkills.ShadowChaseCost;
            s[RaidSetSkills.ShadowChaseReady] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.ShadowChaseCoolMs);
            s[RaidSetSkills.ShadowChaseSideTick] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.ShadowChaseSearchMs);
            s[RaidSetSkills.ShadowChaseMoveTick] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.ShadowChaseSearchMs + RaidSetSkills.ShadowChaseMoveMs);
            s[RaidSetSkills.ShadowChaseRoom] = p.RoomId;
            s[RaidSetSkills.ShadowChases]++;
            p.SetSkillF[RaidSetSkills.ShadowTargetX] = Boss.Position.x; // [UPDATE VAR] at the search (chase_basic.act)
            p.SetSkillF[RaidSetSkills.ShadowTargetY] = Boss.Position.y;
            ShadowStop(p);
            Emit("SetShadowChase", p.Position, s[RaidSetSkills.ShadowStacks], p.Id);
        }

        // PROJECT RULE (미확인 [is ready to parry]): alive, not departed, not in hit stun, not down
        bool ShadowReady(PlayerState p) => p.Hp > 0f && !p.Departed && p.StunTime <= 0f && p.RestoredDownUntil <= TickIndex;

        // PROJECT RULE (미확인 `PRIORITY` `HIGH`): the boss, alive and targetable in the wearer's room; inRange = [enemy exists] < 600 px
        bool ShadowBossInReach(PlayerState p, bool inRange) => TrainingMobHittable
            && Boss.Hp > 0
            && !BossUntargetable
            && p.RoomId == BossRoomId
            && (!inRange || SetDistancePx(p, Boss.Position) < RaidSetSkills.ShadowChaseRangePx);

        // the current action stops (ap 41821 / 41815 "캐릭터의 행동 중단 (각성기 제외)"): like the skill-cancel backstep, unreleased hits of the
        //  stopped motion go away, committed projectiles stay
        void ShadowStop(PlayerState p)
        {
            if (p.AttackTime <= 0f && p.ActionDuration <= 0f)
            {
                return;
            }

            if (IsAwakeningSkill(SkillBook.Get(p.ActiveSkill)))
            {
                return;
            }

            Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == p.Id && z.SourceAction == p.ActionSequence && z.Follow && z.Age < 0);
            CancelPlayerAction(p);
            p.AttackTime = p.LungeTime = p.LungeDelay = 0f;
        }

        // chase_end.act: the target's direction (right -> land at x - 100, left -> x + 100)
        int ShadowTargetSide(PlayerState p)
        {
            if (MonsterBodyPose(-1, out var pose) && !pose.Assumed)
            {
                return pose.Flip < 0 ? 1 : -1;
            }

            // PROJECT RULE (no proven pose): the far side of the boss from the wearer
            return p.Position.x <= p.SetSkillF[RaidSetSkills.ShadowTargetX] ? 1 : -1;
        }

        void ShadowChaseLand(PlayerState p)
        {
            int[] s = p.SetSkillI;

            if (p.Hp <= 0f || p.Departed || p.RoomId != s[RaidSetSkills.ShadowChaseRoom])
            {
                return;
            }

            int side = s[RaidSetSkills.ShadowChaseSide] == 0 ? ShadowTargetSide(p) : s[RaidSetSkills.ShadowChaseSide];
            float tx = p.SetSkillF[RaidSetSkills.ShadowTargetX], ty = p.SetSkillF[RaidSetSkills.ShadowTargetY];
            var to = new Vector2(
                tx + side * RaidSetSkills.ShadowBehindPx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                ty + RaidSetSkills.ShadowBehindYPx * RaidPcSkills.HitScale / RaidPcSkills.PxY);
            p.Position = ArenaMoveFor(p, p.Position, to);
            p.Facing = tx >= p.Position.x ? 1 : -1; // [SET DIRECTION] `TO SAVE TARGET`
            s[RaidSetSkills.ShadowChaseSide] = 0;
            Emit("SetShadowChaseLand", p.Position, p.Facing, p.Id);
        }
    }
}
