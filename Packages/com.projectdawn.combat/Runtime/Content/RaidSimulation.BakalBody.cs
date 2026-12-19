#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-11-30 (user: "바칼을 원본 애니메이션으로 다시 만들어줘"): Bakal phase 1 / 2 body = the original action ANIs of bakal.mob /
    //  every client and every judgement sees the same clip / frame (MonsterBodyPose(-1)). Art: Tools/ImportBakalOriginal.py -> BakalOriginal.
    //
    //  State (no new snapshot field): Bakal is never fought in a Nabel raid, so the Nabel-only MonsterPoseState slots are reused here
    //   [PoseKind] = BakalPose* kind, [PoseKindTick] = the kind's time zero (tick), [PoseActor] = Boss.Phase, [PoseAnimaFacing] = body facing.
    //  The project's patterns (DawnPatternRules / RaidSimulation.BeginPattern -- project-made, see Research/BAKAL-PATTERN-MONOTONY-AUDIT-20261122.md)
    //   keep their gameplay timing. Each is SHOWN with one original action (프로젝트 대응 -- the original AI picks other actions; table below).
    //   A clip with a damage frame is shifted so that frame meets the project's hit (the rule the Nabel mobs use, MobAttackSeconds):
    //   clip ms = hit frame ms + (t - project hit time); before the clip's start it holds frame 0. Timing differences are listed in
    //   Research/HANDOFF-bakal-original.md ("타이밍 불일치").
    //   kind          phase 1 action (frame)                      phase 2 action (frame)                project hit
    //   front (0)     Attack_Head_1  headattack_body f6 1140      Attack_Normal_1 f4 1000                 telegraph 0.9 s
    //   stomp (5)     Attack_WarStomp_1 f8 1536 (per wave)        Attack_FireStomp_1_2 f9 1000 (per wave) 0.9 + 1.3 k s
    //   meteor (6)    Attack_CastMeteo_1 from 0 (no hit frame)    Attack_Meteor_1 from 0                  --
    //   charge (8)    Attack_ShoulderTackle_1_2 f6 1000           Attack_Tackle_1 f6 1080                 each dash: telegraph 0.8 s
    //   brand (1)     --                                          Attack_Meteor_1 from 0                  --
    //   flight (4)    --                                          Attack_Jump_1 (f2 600 = lift-off at 0), Attack_Jump_1_1 f1 40 at the landing hit
    //   neutralize    Neutralize.act groggy_03 (loop)             Neutralize.act groggy_body (loop)
    //   move / idle   Move.act / Stay.act (loops)                 Move.act / Stay.act
    //   death         Die.act die.ani (hold)                      [last action] Die.act last/die.ani (hold)
    //  Stomp waves: the next wave's clip starts at the previous wave's hit (WarStomp's 1536 ms wind-up is longer than the 1.3 s gap), entering
    //   its clip so that its own hit frame still meets its wave.
    public static class BakalBodyRules
    {
        public const int Idle = 0,
            Move = 1,
            Neutralize = 2,
            Death = 3,
            Action = 20 /* 2026-11-30 original AI action (RaidSimulation.BakalAi.cs) */,
            Front = 10,
            Stomp = 11,
            Meteor = 12,
            Charge = 13,
            Brand = 14,
            Flight = 15;
        public const float FrontTell = .9f, StompTell = .9f, StompGap = 1.3f;
        public const int StompWaves = 3; // RaidSimulation.BeginPattern (0, default)
        public const float FlightLandTell = .9f; // RaidSimulation.FlameFlight.cs landing zone telegraph
        public const string Brand1Tag = "메테오 낙인"; // BeginPattern case 1 zones carry Boss.PatternName
    }

    public static partial class MonsterPoseTables
    {
        // [0] stay [1] move [2] neutralize [3] death [4] front [5] stomp [6] meteor [7] charge [8] jump [9] jump landing
        public static readonly int[] Bakal1 = A("bakal1/stay/stay", "bakal1/move/move", "bakal1/neutralize/groggy_03", "bakal1/die/die", "bakal1/attack_head_1/headattack_body",
         "bakal1/attack_warstomp_1/bakalwarstomp_body", "bakal1/attack_castmeteo_1/mainpattern01casting_body", "bakal1/attack_shouldertackle_1_2/shouldertackle_body", null, null);
        public static readonly int[] Bakal2 = A("bakal2/stay/stay", "bakal2/move/move", "bakal2/neutralize/groggy_body", "bakal2/last/die", "bakal2/attack_normal_1/attack_normal_1",
         "bakal2/attack_firestomp_1_2/attack_firestomp_1_2", "bakal2/attack_meteor_1/attack_meteor_1", "bakal2/attack_tackle_1/attack_tackle_1", "bakal2/attack_jump_1/attack_jump_1",
         "bakal2/attack_jump_1_1/attack_jump_1_1");
        // the damage / key frame of each slot (file order; -1 = played from 0): head f6, warstomp f8, tackle f6 | normal_1 f4, firestomp_1_2 f9, tackle_1 f6, jump_1 f2, jump_1_1 f1
        static readonly int[] Bakal1Key = { -1, -1, -1, -1, 6, 8, -1, 6, -1, -1 }, Bakal2Key = { -1, -1, -1, -1, 4, 9, -1, 6, 2, 1 };

        public static int BakalKeyMs(int phase, int slot)
        {
            var t = phase == 2 ? Bakal2 : Bakal1;
            var k = phase == 2 ? Bakal2Key : Bakal1Key;
            return slot < 0 || slot >= t.Length || k[slot] < 0 ? 0 : MonsterPoseClips.MsBeforeFrame(t[slot], k[slot]);
        }
    }

    public partial class RaidSimulation
    {
        bool BakalBodyActive => IsBakalContent && !InDragonBossRoom && (!BakalRouteEnabled || BakalBossHere);
        public int BakalPoseKind => BakalBodyActive ? MonsterPoseState[PoseKind] : -1;
        public int BakalPoseStartTick => MonsterPoseState[PoseKindTick];
        public int BakalFacing => MonsterPoseState[PoseAnimaFacing] < 0 ? -1 : 1;

        static int BakalSlot(int kind) => kind == BakalBodyRules.Idle ? 0 : kind == BakalBodyRules.Move ? 1 : kind == BakalBodyRules.Neutralize ? 2 : kind == BakalBodyRules.Death ? 3 :
         kind == BakalBodyRules.Front
             ? 4
             : kind == BakalBodyRules.Stomp
                 ? 5
                 : kind == BakalBodyRules.Meteor || kind == BakalBodyRules.Brand ? 6 : kind == BakalBodyRules.Charge ? 7 : -1;

        // the pattern kind a live zone shows now (-1 none); origin = the tick the clip's time zero belongs to
        int BakalPatternNow(out int origin)
        {
            origin = TickIndex;
            int kind = -1;
            AttackZone found = null;

            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];

                if (z.FromPlayer || z.RoomId != BossRoomId)
                {
                    continue;
                }

                int k = z.Tag == DawnPatternRules.Flight ? BakalBodyRules.Flight : z.Tag == "BossCharge" ? BakalBodyRules.Charge : z.Tag == DawnPatternRules.FrontStrike ? BakalBodyRules.Front :
                     z.Tag == "DawnMeteorImpact"
                         ? BakalBodyRules.Meteor
                         : z.Tag == BakalBodyRules.Brand1Tag ? BakalBodyRules.Brand : IsStompZone(z) ? BakalBodyRules.Stomp : -1;

                if (k < 0)
                {
                    continue;
                }

                if (kind == BakalBodyRules.Flight && k != BakalBodyRules.Flight)
                {
                    continue;
                }

                if (k == BakalBodyRules.Flight && kind != BakalBodyRules.Flight)
                {
                    kind = k;
                    found = z;
                    continue;
                }

                if (kind < 0)
                {
                    kind = k;
                    found = z;
                    continue;
                }

                if (k != kind)
                {
                    continue;
                }

                // charge: the youngest started dash (each dash restarts the clip); the others: the oldest zone = the pattern's first one
                if (k == BakalBodyRules.Charge ? (z.Age >= 0 && (found.Age < 0 || z.Age < found.Age)) : z.Age > found.Age)
                {
                    found = z;
                }
            }

            if (found != null && found.Age >= 0)
            {
                origin = TickIndex - (int)Math.Round(found.Age * 60f); // the zone was made at the pattern's time zero
            }

            return kind;
        }

        // per tick (UpdateMonsterPoseState): kind, its time zero, phase, facing
        void UpdateBakalPose(int[] s)
        {
            if (!BakalBodyActive)
            {
                return;
            }

            int kind, origin = TickIndex;

            if (Boss.Hp <= 0)
            {
                kind = BakalBodyRules.Death;
            }
            else if (Boss.StaggerTime > 0)
            {
                kind = BakalBodyRules.Neutralize;
            }
            else if (BakalAiVar[BakalAiRules.VAct] >= 0)
            {
                kind = BakalBodyRules.Action;
                origin = BakalAiVar[BakalAiRules.VTick];
            } // 2026-11-30 the original action's own BASE ANI from its start
            else
            {
                kind = BakalPatternNow(out origin);

                if (kind < 0
                    && s[PoseActor] == Boss.Phase
                    && s[PoseKind] >= BakalBodyRules.Front
                    && BakalPatternClip(s[PoseKind], (TickIndex - s[PoseKindTick]) * FixedStep, out _, out _))
                {
                    kind = s[PoseKind]; // the clip plays out
                }

                if (kind < 0)
                {
                    kind = TickIndex < BossMoveUntil || BakalAiWalking ? BakalBodyRules.Move : BakalBodyRules.Idle;
                }
            }

            bool restart = kind != s[PoseKind]
                || (kind == BakalBodyRules.Action && origin != s[PoseKindTick])
                || Boss.Phase != s[PoseActor]
                || (kind == BakalBodyRules.Charge && origin != s[PoseKindTick] && origin > s[PoseKindTick] + 2);

            if (restart)
            {
                s[PoseKind] = kind;
                s[PoseActor] = Boss.Phase;
                s[PoseKindTick] = kind >= BakalBodyRules.Front ? origin : TickIndex;
            }

            // facing: the front strike's / the charge's own direction, otherwise the nearest present player past 0.35 (client hysteresis)
            int face = 0;

            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];

                if (z.FromPlayer)
                {
                    continue;
                }

                if (z.Tag == DawnPatternRules.FrontStrike && z.Facing != 0)
                {
                    face = z.Facing;
                    break;
                }

                if (z.Tag == "BossCharge" && Math.Abs(z.Velocity.x) > .01f)
                {
                    face = z.Velocity.x > 0 ? 1 : -1;
                    break;
                }
            }

            if (kind != BakalBodyRules.Death && BakalAiActive)
            {
                face = BakalAiFacing; // 2026-11-30 the AI's facing (SET DIRECTION TO TARGET at the action start)
            }

            if (face == 0 && kind != BakalBodyRules.Death)
            {
                PlayerState best = null;
                float bd = float.MaxValue;

                for (int i = 0; i < Players.Count; i++)
                {
                    var q = Players[i];

                    if (q.Hp <= 0 || q.Departed || q.RoomId != BossRoomId)
                    {
                        continue;
                    }

                    float d = (q.Position - Boss.Position).sqrMagnitude;

                    if (d < bd)
                    {
                        bd = d;
                        best = q;
                    }
                }

                if (best != null && Math.Abs(best.Position.x - Boss.Position.x) > .35f)
                {
                    face = best.Position.x > Boss.Position.x ? 1 : -1;
                }
            }

            if (face != 0)
            {
                s[PoseAnimaFacing] = face;
            }
            else if (s[PoseAnimaFacing] == 0 || s[PoseAnimaFacing] < -1)
            {
                s[PoseAnimaFacing] = 1;
            }
        }

        // the pattern clip at `t` seconds after the kind's time zero: slot + clip ms; false once it has played out (or nothing is shown)
        bool BakalPatternClip(int kind, float t, out int slot, out float clipMs)
        {
            int ph = Boss.Phase == 2 ? 2 : 1;
            slot = BakalSlot(kind);
            clipMs = 0;

            if (kind == BakalBodyRules.Flight)
            {
                if (ph != 2)
                {
                    slot = -1;
                    return false;
                }

                if (t < DawnPatternRules.FlightSeconds)
                {
                    slot = 8;
                    clipMs = MonsterPoseTables.BakalKeyMs(2, 8) + t * 1000f; // lift-off frame at the flight start
                    return clipMs < MonsterPoseClips.TotalMs(MonsterPoseTables.Bakal2[8]);
                }                          // airborne: nothing drawn
                slot = 9;
                clipMs = Math.Max(
                    0,
                    MonsterPoseTables.BakalKeyMs(2, 9) + (t - DawnPatternRules.FlightSeconds - BakalBodyRules.FlightLandTell) * 1000f);
                return clipMs < MonsterPoseClips.TotalMs(MonsterPoseTables.Bakal2[9]);
            }

            if (slot < 0)
            {
                return false;
            }

            if (kind == BakalBodyRules.Brand && ph != 2)
            {
                return false;
            }

            var table = ph == 2 ? MonsterPoseTables.Bakal2 : MonsterPoseTables.Bakal1;

            if (table[slot] < 0)
            {
                return false;
            }

            float key = MonsterPoseTables.BakalKeyMs(ph, slot);

            if (kind == BakalBodyRules.Front)
            {
                clipMs = key + (t - BakalBodyRules.FrontTell) * 1000f;
            }
            else if (kind == BakalBodyRules.Charge)
            {
                clipMs = key + (t - DawnPatternRules.ChargeTell) * 1000f;
            }
            else if (kind == BakalBodyRules.Stomp)
            {
                // wave k hits at StompTell + k gap; its clip starts at max(hit - key, previous hit)
                int k = 0;

                for (int w = 1; w < BakalBodyRules.StompWaves; w++)
                {
                    float hit = BakalBodyRules.StompTell + w * BakalBodyRules.StompGap,
                        prev = hit - BakalBodyRules.StompGap,
                        start = Math.Max(
                        hit - key / 1000f,
                        prev + FixedStep);

                    if (t >= start - FixedStep * .5f)
                    {
                        k = w;
                    }
                } // the previous wave keeps its hit tick
                clipMs = key + (t - (BakalBodyRules.StompTell + k * BakalBodyRules.StompGap)) * 1000f;
            }
            else
            {
                clipMs = t * 1000f;
            }

            if (clipMs < 0)
            {
                clipMs = 0;
            }

            return clipMs < MonsterPoseClips.TotalMs(table[slot]);
        }

        // MonsterBodyPose(-1) for Bakal
        bool BakalBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (!BakalBodyActive)
            {
                return false;
            }

            var s = MonsterPoseState;
            int kind = s[PoseKind], ph = Boss.Phase == 2 ? 2 : 1;
            float t = (TickIndex - s[PoseKindTick]) * FixedStep + ahead;
            var table = ph == 2 ? MonsterPoseTables.Bakal2 : MonsterPoseTables.Bakal1;
            p.Flip = BakalFacing;
            p.Scale = 1f; // source px at the room's native map scale (ComposeBakalRaidMap: 1 map px = 1 screen px), as the dragons
            if (kind == BakalBodyRules.Action)
            {
                var d = BakalAiRules.Def(BakalAiVar[BakalAiRules.VAct]);

                if (d != null && d.Handle >= 0)
                {
                    p.ClipHandle = d.Handle;
                    ms = Math.Max(0, t * 1000f - BakalAiVar[BakalAiRules.VWarp]);
                    loop = d.Loop;
                    p.HeightPx = BakalAiVar[BakalAiRules.VBossZ];
                    return true;
                } /* stage 2: SET FRAME warp, chase loops, z */
                return UseLoop(ref p, ref ms, ref loop, table[0], Elapsed + ahead, true);
            }

            if (kind >= BakalBodyRules.Front)
            {
                if (BakalPatternClip(kind, t, out int slot, out float cm) && slot >= 0)
                {
                    var tb = slot >= 8 ? MonsterPoseTables.Bakal2 : table;
                    p.ClipHandle = tb[slot];
                    ms = cm;
                    loop = false;
                    return p.ClipHandle >= 0;
                }

                if (kind == BakalBodyRules.Flight)
                {
                    return false; // airborne
                }

                return UseLoop(ref p, ref ms, ref loop, table[0], Elapsed + ahead, true);
            }

            int sl = BakalSlot(kind);

            if (sl < 0)
            {
                sl = 0;
            }

            bool lp = kind != BakalBodyRules.Death;
            return UseLoop(ref p, ref ms, ref loop, table[sl], Math.Max(0, kind == BakalBodyRules.Idle ? Elapsed + ahead : t), lp);
        }
    }
}
