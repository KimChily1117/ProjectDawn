#nullable disable
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16211 무리 사냥 equipment skills.
    //  appendage/equipment/115lv_equipment/war_howling/*.apd, passive object 109128384 16211_partset/howling_2.obj -> Action/Howling_Epic.act
    //  (BASE ANI EpicHowlingBack_06.ani) + AttackInfo/Howling_2.atk, etc/activestatustable_ex.etc, explain <37::16211_epic_basic>.
    //  epic.etc:
    //   solo (party count = 1): ap 41574 최종 +14.4 %, ap 41608 speeds +20 % / damage reduce 10 % -> RaidSetEffects.PackSolo (earlier round).
    //   [무리의 힘] (party count > 1, [buff character] `no`, [not my appendage] 41615): [target] `party` ap 41608 all_speed_5.apd = attack / move /
    //    cast speed + 200 (0.1 %) and physical / magical damage reduce percent 10 for the whole party, and it removes the buffer auras
    //    42512..42515 (text "[무리의 조력자] ... [무리의 힘] 적용 시 효과 해제") -> PackPowerParty / PackPowerSpeed / PackPowerTaken here; the
    //    shared PackHelper / SetDamageTaken must call them (diff for the lead in the 2026-12-11 report).
    //   [사냥의 전율] (B): [cooltime] 10000 [use command] 1 [buff character] `no` [party count] > 1 [then] [passive object] 109128384 at the
    //    wearer -> Howling_Epic.act: EpicHowlingBack_06.ani, 21 frames x [DELAY] 60, frames 0..19 [ATTACK BOX] -328 -15 -100 669 30 410
    //    (x y z w d h, ANI-local px; one attack -> each target once), Howling_2.atk [equipment object damage] 92000 (0.1 % -> 9,200 %, text
    //    "피해량 : 9,200%"), [no element], [active status] [burst] 100 -1 60000 3 (파열 100 %, 60 s, 3 = the max stack: "60초 동안 최대 중첩의
    //    파열 상태이상").
    //   파열 effect: text "(1/2/3) 중첩 시 (5/7/8)% 증가" (받는 피해) -> the boss takes x1.08 for 60 s after a howling hit (PackRuptureTaken; the
    //    activestatustable column of burst is not decoded -> the 8 % is the explain text's number). Only the boss is tracked (corridor mobs: 미구현).
    //  미확인 / not applied:
    //   * [time] 500 1 500 [cooltime] 10000 [target] `party` ap 41562 / 41563 `restore` hp / mp [float data] 0 10000 10000 ("10초마다 10초 동안
    //     HP/MP 10,000 회복"): an absolute original HP / MP amount -- the sim's player HP (100) has no proven scale to original HP -> not applied.
    //   * [passive object] arguments 0 0 0 0 -1 (ENGINE-Q8 Q5 미확인): placed at the wearer, facing the wearer's direction.
    //   * whether a passive object's hit counts as [attack success] (the shared SetZone list; diff for the lead adds the howling tag).
    //   * the howling look (EpicHowlingBottom_01 / EpicHowlingFront_08, OB_WP_WOLF_HOWL): event SetHowling is emitted.
    public static partial class RaidSetSkills
    {
        public const int Pack16211 = 16211;
        public const int HowlCoolMs = 10000, HowlFrameMs = 60, HowlAttackFrames = 20, HowlRuptureMs = 60000;
        public const float HowlRate = 92000f / 1000f; // [equipment object damage] 92000 (0.1 % units) = 9,200 %
        public const float HowlBoxX = -328f, HowlBoxY = -15f, HowlBoxW = 669f, HowlBoxD = 30f;
        public const float PackRuptureRate = 1.08f; // 3 stacks: "(1/2/3) 중첩 시 (5/7/8)%" (explain text)
        public const string HowlTag = "SetHowling";
        // SetSkillI slots (16211)
        public const int HowlReady = 0, HowlRuptureUntil = 1, HowlZoneId = 2, HowlCount = 3;
    }

    public partial class RaidSimulation
    {
        // DNF "buff character": the Muse is the project's buffer (as PackHelper)
        static bool PackBuffer(PlayerState q) => q.Job == CharacterJob.Muse;

        static bool PackWearer(PlayerState q) => q != null && RaidPcLoadout.EffectSet(q) == RaidSetSkills.Pack16211 && q.Hp > 0f && !q.Departed;

        // [무리의 힘]: a living non-buffer 16211 wearer in a party of more than one gives the party ap 41608 (one overlap)
        public bool PackPowerParty()
        {
            if (!RaidSetEffects.SetPointTiers || Players.Count < 2)
            {
                return false;
            }

            foreach (var q in Players)
            {
                if (PackWearer(q) && !PackBuffer(q))
                {
                    return true;
                }
            }

            return false;
        }

        // all speeds +20 % (ap 41608 + 200 each, 0.1 %); the same fraction as the solo PackSoloSpeed
        public float PackPowerSpeed(PlayerState p) => PackPowerParty() ? RaidSetEffects.PackSoloSpeed : 0f;

        // physical / magical damage reduce percent 10
        public float PackPowerTaken(PlayerState p) => PackPowerParty() ? RaidSetEffects.PackSoloTaken : 1f;

        // 파열 on the boss (60 s after a howling hit, 3 stacks): damage the boss takes x1.08
        public float PackRuptureTaken()
        {
            foreach (var q in Players)
            {
                if (q.SetSkillOwner == RaidSetSkills.Pack16211 && RaidPcLoadout.EffectSet(q) == RaidSetSkills.Pack16211
                    && q.SetSkillI[RaidSetSkills.HowlRuptureUntil] > TickIndex)
                {
                    return RaidSetSkills.PackRuptureRate;
                }
            }

            return 1f;
        }

        partial void Tick16211(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            int[] s = p.SetSkillI;

            // the live howling: a boss hit puts 파열 on it (once per howling)
            foreach (var z in Zones)
            {
                if (z.Tag == RaidSetSkills.HowlTag && z.OwnerId == p.Id && z.Id != s[RaidSetSkills.HowlZoneId] && HasHit(z, -1))
                {
                    PackRupture(p, z);
                }
            }

            if (p.Hp <= 0f || p.Departed || PackBuffer(p) || Players.Count < 2 || TickIndex < s[RaidSetSkills.HowlReady])
            {
                return; // [buff character] `no`, [party count] > 1, [cooltime] 10000
            }

            bool pressed = false;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    pressed = true;
                }
            }

            if (!pressed)
            {
                return;
            }

            s[RaidSetSkills.HowlReady] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.HowlCoolMs);
            s[RaidSetSkills.HowlCount]++;
            int facing = p.Facing < 0 ? -1 : 1;
            float cx = (RaidSetSkills.HowlBoxX + RaidSetSkills.HowlBoxW * .5f) * facing, cy = RaidSetSkills.HowlBoxY + RaidSetSkills.HowlBoxD * .5f;
            AddZone(new AttackZone
            {
                Center = p.Position + new Vector2(cx * RaidPcSkills.HitScale / RaidPcSkills.PxX, cy * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                HalfSize = new Vector2(
                    RaidSetSkills.HowlBoxW * .5f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                    RaidSetSkills.HowlBoxD * .5f * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                Shape = ZoneShape.Box,
                Telegraph = 0f,
                ActiveTime = RaidSetSkills.HowlAttackFrames * RaidSetSkills.HowlFrameMs / 1000f, // frames 0..19 carry the box (1200 ms)
                Recovery = 0f,
                Damage = RaidSetSkills.HowlRate * RaidPcLoadout.AttackTerm(this, p),
                Tag = RaidSetSkills.HowlTag,
                FromPlayer = true,
                RoomId = p.RoomId,
                OwnerId = p.Id,
                SourceAction = -5,
                HitIndex = 0,
                Skill = -1,
                Facing = facing,
                Age = 0f
            });
            Emit("SetHowling", p.Position, facing, p.Id);
        }

        // [attack success] path (only while the howling tag is not in SetZone): same rupture
        partial void Hit16211(PlayerState p, AttackZone zone, Vector2 target)
        {
            if (zone != null && zone.Tag == RaidSetSkills.HowlTag && zone.Id != p.SetSkillI[RaidSetSkills.HowlZoneId] && HasHit(zone, -1))
            {
                PackRupture(p, zone);
            }
        }

        void PackRupture(PlayerState p, AttackZone z)
        {
            p.SetSkillI[RaidSetSkills.HowlZoneId] = z.Id;
            p.SetSkillI[RaidSetSkills.HowlRuptureUntil] = TickIndex + RaidSetEffects.Ticks(RaidSetSkills.HowlRuptureMs);
            Emit("SetRupture", Boss.Position, RaidSetSkills.HowlRuptureMs / 1000f, p.Id);
        }
    }
}
