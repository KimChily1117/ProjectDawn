using System;
using System.Collections.Generic;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        public static int GateElementMask(AttackZone z) =>
            z.RestoredGateElementMask != 0 ? z.RestoredGateElementMask : 1 << RaidElementRules.Water;

        void SelectGateElement(PlayerState owner, V move)
        {
            if (owner.Job != CharacterJob.FemaleElementalist || owner.ActionDuration <= 0f || move.sqrMagnitude < .01f)
            {
                return;
            }

            var skill = SkillBook.Get(owner.ActiveSkill);

            if (skill.SourceListIndex != 34 || owner.ActionElapsed > SkillBook.For(owner, owner.ActiveSkill).ReleaseAt)
            {
                return;
            }

            // Cardinal layout from the original MagicCircle.img frame 1. The Korean SKL
            // confirms directional selection; the native key-to-element table is unavailable.
            bool horizontal = Math.Abs(move.x) > Math.Abs(move.y);
            int mask = 1 << (horizontal ? (move.x > 0 ? RaidElementRules.Fire : RaidElementRules.Dark) :
                (move.y > 0 ? RaidElementRules.Water : RaidElementRules.Light));

            foreach (var z in Zones)
            {
                if (z.RestoredGate && z.OwnerId == owner.Id && z.SourceAction == owner.ActionSequence && z.RoomId == owner.RoomId)
                {
                    z.RestoredGateElementMask = mask;
                }
            }
        }

        bool GateEligible(V center, V target) =>
            Math.Abs(target.x - center.x) <= 600 * ElementPixelX && Math.Abs(target.y - center.y) <= 250 * ElementPixelY;

        //  shuffled (the engine: the client's global mt19937 = asynchronous; here the sim's deterministic generator, same rule), up to
        //  static[0] 20 -> the packet order = gate index i. Range: the existing 600 x 250 px half box (static[16] / 2, static[17] / 2);
        static readonly int[] GateCategoryOrder = { 2, 3, 1, 0 };
        readonly List<int> gateCandidates = new List<int>(), gateCategories = new List<int>();

        List<int> FindGateTargets(PlayerState p)
        {
            gateCandidates.Clear();
            gateCategories.Clear();

            if (!NabelCorridor
                && p.RoomId == BossRoomId
                && Boss.Hp > 0
                && !BossUntargetable
                && Boss.TransitionTime <= 0
                && GateEligible(p.Position, CurrentBossHurtCentre))
            {
                gateCandidates.Add(-1);
                gateCategories.Add(GateTargetCategory(-1));
            }

            if (NabelCorridor)
            {
                foreach (var o in NabelObjectives)
                {
                    if (o.Active
                        && o.Hp > 0
                        && o.RoomId == p.RoomId
                        && o.Kind == NabelObjectiveKind.CorridorMob
                        && GateEligible(p.Position, o.Position))
                    {
                        gateCandidates.Add(-1000 - o.Id);
                        gateCategories.Add(GateTargetCategory(-1000 - o.Id));
                    }
                }
            }

            var targets = new List<int>();

            foreach (int cat in GateCategoryOrder)
            {
                int first = targets.Count;

                for (int k = 0; k < gateCandidates.Count; k++)
                {
                    if (gateCategories[k] == cat)
                    {
                        targets.Add(gateCandidates[k]);
                    }
                }

                for (int k = targets.Count - 1; k > first; k--)
                {
                    int r = first + (int)(NextRandom() % (uint)(k - first + 1));
                    int t = targets[k];
                    targets[k] = targets[r];
                    targets[r] = t;
                } // Fisher-Yates
            }

            if (targets.Count > GateMaxTargets)
            {
                targets.RemoveRange(GateMaxTargets, targets.Count - GateMaxTargets);
            }

            return targets;
        }

        //  thegate-monster-height-category.json (round 9). The seven kinds the raid maps do not list (Bakal 1/2, Skasa, Hismar, Spirazzi,
        public const int SandbagGateHeight = 222;

        public int GateTargetHeight(int target)
        {
            if (target == -1)
            {
                if (IsTraining)
                {
                    // 2026-12-11 수련의 방 sandbag / gold sandbag (monster/poongjintrainingroom/{sandbag,goldsandbag}): no [fixed height],
                    //  [waiting action] Stay.act -> Stay.ani frame 0 = Sandbag.img / GoldSandbag.img #0, key y 158, [IMAGE POS] y -380 -> 222
                    //  (Research/elem-movecast-gate-20261211/sandbag-gate-height.json). Was the Bakal value 200 / 300.
                    return SandbagGateHeight;
                }

                if (IsErgon)
                {
                    return -1; // 2026-12-11 ergon_phase_1: the crystal start height is not traced (미확인 -> 2D fallback)
                }

                if (IsNabel)
                {
                    if (NabelStage == 2)
                    {
                        return NabelBossPhase == 1 ? 127 : 163;
                    }

                    if (NabelStage == 0)
                    {
                        return 144;
                    }

                    if (NabelStage == 1)
                    {
                        return NabelBossPhase == 1 ? 128 : 0;
                    }

                    return -1;
                }

                if (InDragonBossRoom)
                {
                    return 300;
                }

                return Boss.Phase == 1 ? 200 : 300;
            }

            int id = -1000 - target;

            foreach (var o in NabelObjectives)
            {
                if (o.Id == id)
                {
                    if (o.Kind != NabelObjectiveKind.CorridorMob)
                    {
                        return -1;
                    }

                    switch (o.Variant)
                    {
                        case MobSeeker:
                            return 116;
                        case MobSeekerB:
                            return 103;
                        case MobBot:
                            return 35;
                        case MobNightmare:
                            return 196;
                        case MobDragonSoldier:
                        case MobDragonSoldierBoss:
                            return 203;
                        case MobDrake:
                            return 157;
                        case MobDrakeSoldier:
                            return 118;
                        case MobDrakeRider:
                            return 158;
                        default:
                            return -1;
                    }
                }
            }

            return -1;
        }

        public int GateTargetCategory(int target)
        {
            if (target == -1)
            {
                return IsNabel || IsErgon ? 2 : 0; // Nabel / Anima / Eldir / Prototype = map [boss]; Bakal and the dragons: constructor default 0; 2026-12-11 Ergon: 100011750 [monster] 109016918 `[boss]`
            }

            return 0; // every corridor mob: map [normal] or not on a raid map (nightmare) -> 0
        }

        // crystal j x spread (mode static[7] 0, 14223dcd1): (-1)^j x lerp(-30, 30, j, 10) px, not mirrored
        public static float GateSpreadPx(int j)
        {
            float v = -30f + 60f * j / 10f;
            return (j & 1) == 0 ? v : -v;
        }
        public const int GateRecordedFirstMs = 1028; // the recorded first contact the generated hit delays use (BuildRestoredElementalist.py)
        public static readonly short[] GateCrystalBox =
        {
            -13,
            -50,
            -12,
            27,
            100,
            33
        }; // <element>_crystal.ani frame 0 [ATTACK BOX] (one frame, held)

        bool LocateGate(AttackZone z)
        {
            V at;

            if (z.TargetId == -1)
            {
                if (z.RoomId != BossRoomId || Boss.Hp <= 0 || BossUntargetable || Boss.TransitionTime > 0)
                {
                    return false;
                }

                at = CurrentBossHurtCentre;
            }
            else
            {
                NabelObjective? o = null;

                foreach (var m in NabelObjectives)
                {
                    if (m.Id == -1000 - z.TargetId && m.Active && m.Hp > 0 && m.RoomId == z.RoomId)
                    {
                        o = m;
                        break;
                    }
                }

                if (o == null)
                {
                    return false;
                }

                at = o.Position;
            }

            if (z.GateIndex < 0)
            {
                z.Center = at + z.Offset;
                return true;
            }

            // crystal: engine mover 1413c8960 / ease 14731bc50 (round 7): xy decelerates from the creation point to the target's current
            //  position, z accelerates down from target z + key + 100 to target z, over static[5] 300 ms; the target point = its feet when
            //  its pose is proven (pose position), else the old hurt centre
            float tz = 0f;

            if (MonsterBodyPose(z.TargetId, out var pose))
            {
                at = pose.Position;
                tz = pose.HeightPx;
            }

            if (z.Age < 0f)
            {
                z.Center = at + new V(GateSpreadPx(z.HitIndex) * ElementPixelX, 0f);
                z.GateZ = 0f;
                return true;
            }

            if (!z.GateBorn)
            {
                z.GateBorn = true;
                z.GateFrom = at + new V(GateSpreadPx(z.HitIndex) * ElementPixelX, 0f);
                int key = GateTargetHeight(z.TargetId);
                z.GateZ0 = key < 0 ? -1f : tz + key + 100f;
            }

            float u = Math.Min(1f, Math.Max(0f, z.Age / (GateFallMs * .001f)));
            z.Center = z.GateFrom + (at - z.GateFrom) * (2f * u - u * u);
            z.GateZ = z.GateZ0 < 0f ? 0f : tz + (z.GateZ0 - tz) * (1f - u * u);
            return true;
        }

        // the crystal's hit (+1 / 0), or -1 = decide with the 2D test (only on the creation tick: no proven pose or no target key)
        int GateCrystalDecision(AttackZone z, int target)
        {
            if (target != z.TargetId || z.Age < 0f || z.Age > GateFallMs * .001f + 1e-4f)
            {
                return 0;
            }

            bool firstTick = z.Age - FixedStep * Math.Max(z.PlaybackRate, .0001f) < 0f;

            if (z.GateZ0 < 0f || !MonsterBodyPose(target, out var pose) || pose.Clip == null || pose.Assumed)
            {
                return firstTick ? -1 : 0;
            }

            if (z.GateZ <= 0f)
            {
                return 0; // 142240d30: only while the crystal z > 0
            }

            int tc = pose.Clip.BoxCount(pose.Frame);
            Hit3DDecisions++;
            float k = RaidPlayerAttackBoxes.PlayerBoxScale,
                B0 = GateCrystalBox[0] * k,
                B1 = GateCrystalBox[1] * k,
                B2 = GateCrystalBox[2] * k,
                B3 = GateCrystalBox[3] * k,
                B4 = GateCrystalBox[4] * k,
                B5 = GateCrystalBox[5] * k;
            float ax = z.Center.x * RaidPlayerAttackBoxes.PxX + B0, ay = -z.Center.y * RaidPlayerAttackBoxes.PxY + B1, az = z.GateZ + B2;
            float tx = pose.Position.x * RaidPlayerAttackBoxes.PxX, ty = -pose.Position.y * RaidPlayerAttackBoxes.PxY;

            for (int j = 0; j < tc; j++)
            { // 142230410: both sides only add the object's x / y / z (no mirroring in this path)
                var mb = RaidDamageBoxes.MonsterBox(pose, j);

                if (RaidPlayerAttackBoxes.Overlap(ax, ay, az, B3, B4, B5, tx + mb.X, ty + mb.Y, pose.HeightPx + mb.Z, mb.W, mb.D, mb.H))
                {
                    return 1;
                }
            }

            return 0;
        }

        void AddCastZone(AttackZone z, List<int> gates)
        {
            if (gates == null)
            {
                AddZone(z);
                return;
            }

            float rate = GateCountDamageRate(gates.Count);

            for (int i = 0; i < gates.Count; i++)
            {
                int target = gates[i];
                var at = z.Clone();
                at.TargetId = target;
                at.RestoredGate = true;
                at.Damage *= rate;
                // 2026-11-30 engine crystal clock for every gate (packet order = gate index i): crystal j is made at GateCrystalCreateMs(i, j);
                //  the generated delay is the recorded contact 1028 + 150 j ms, so the zone starts (52 + 100 i) ms later (both after the release,
                //  where cast speed shifts them equally); it falls 300 ms (hit once on the first 3D overlap) and its shock follows at creation
                //  + 300 (presentation: the zone lives until then)
                at.GateIndex = i;
                at.Age -= (GateCrystalCreateMs(i, at.HitIndex) - GateRecordedFirstMs - GateCrystalIntervalMs * at.HitIndex) * .001f;
                at.Telegraph = 0f;
                at.ActiveTime = GateFallMs * .001f;
                at.Recovery = Math.Max(at.Recovery, 2f * FixedStep);

                if (LocateGate(at))
                {
                    AddZone(at);
                }
            }
        }

        //  14223b2a8 with n = creation int #6 = the target count of the cast packet; saved in
        //  rate = 1 + (static[0] - n) * ((int)level column 2 - 100) / (static[0] - 1) * 0.01, float32 in that order.
        //  thegate.skl: static[0] = 20 (maximum targets), level column 2 = 110 (*Rate100) -> n = 1: 1.10, n = 20: 1.00, linear between.
        public const int GateMaxTargets = 20, GateRate100 = 110;

        // VP2 얼티밋 게이트 (thegate.skl option static[28] + 1): TheGateVP.obj is created at (static[32], 0, static[33]) from the caster
        //  its Loop [ATTACK BOX] -325 -70 -438 650 140 374 reaches from 68 px under the floor to 306 px up (source px, x 1.15 in the sim).
        //  Multi hit: [damage group] vp2 [multi hit] attack1 default 10 170.
        public const int GateVpForwardPx = 350, GateVpHeightPx = 370;

        //  gate creation = thegatecast_body SET FLAG 2 (frame 14 start = 14 x 60 ms; project path: the body plays without the
        //   input jump, i.e. the direction is processed right after SET FLAG 0 -- the round 3 convention), creation packet 142235f99;
        //  gate i: state 3 timer static[6] 100 x i (14223d49f) -> state 4: {element}/Start/{element}_Magic.ani (TheGate.obj
        //   [etc motion] 0..3, one 960 ms frame, speed static[8] 100 %) timer = length / 4 = 240 (14223d762) -> state 5: crystal j
        //   every attack1 interval 150 ms, j < 10 (14223d86e/14223d905);
        //  crystal j falls static[5] 300 ms (mover 1413c8960, ease 14731bc50) and is replaced by *_shock at the end (142234740).
        public const int GateSetFlag2Ms = 840, GateIndexStepMs = 100, GateStartQuarterMs = 240, GateCrystalIntervalMs = 150, GateFallMs = 300;

        public static int GateCrystalCreateMs(int gateIndex, int crystal) =>
            GateSetFlag2Ms + GateIndexStepMs * gateIndex + GateStartQuarterMs + GateCrystalIntervalMs * crystal;

        public static float GateCountDamageRate(int n)
        {
            float step = (float)(GateRate100 - 100) / (float)(GateMaxTargets - 1);
            return (float)(GateMaxTargets - n) * step * .01f + 1f;
        }

        void DisenchantTargets(PlayerState p)
        {
            foreach (var o in NabelObjectives)
            {
                if (o.RoomId != p.RoomId || !o.Active || o.Kind != NabelObjectiveKind.CorridorMob || o.Hp <= 0)
                {
                    continue;
                }

                var delta = o.Position - p.Position;
                float x = delta.x / ElementPixelX, y = delta.y / ElementPixelY;

                if (x * x + y * y <= 600 * 600)
                {
                    o.RestoredDisenchantedUntil = TickIndex + SourceBuffTicks(10);
                }
            }
        }
    }
}
