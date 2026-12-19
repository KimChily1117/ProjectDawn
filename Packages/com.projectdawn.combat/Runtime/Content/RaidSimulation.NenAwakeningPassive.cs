#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int RestoredNenOrbitUntil;
    }

    public partial class RaidSimulation
    {
        bool NenHighestTarget(PlayerState caster, out Vector2 at, float maxPixels = 500f, bool forward = false)
        {
            at = default;
            int rank = -1;
            float best = maxPixels * maxPixels;

            if (caster.RoomId == BossRoomId && !NabelCorridor && Boss.Hp > 0 && !BossUntargetable && Boss.TransitionTime <= 0)
            {
                var p = CurrentBossHurtCentre;

                if ((!forward || (p.x - caster.Position.x) * caster.Facing >= 0) && NenPixelsSquared(caster.Position, p) <= best)
                {
                    at = p;
                    return true;
                }
            }

            foreach (var m in NabelObjectives)
            {
                if (!m.Active || m.Kind != NabelObjectiveKind.CorridorMob || m.RoomId != caster.RoomId)
                {
                    continue;
                }

                int priority = NabelMobElite(m.Variant) ? 1 : 0;
                float distance = NenPixelsSquared(caster.Position, m.Position);

                if (forward && (m.Position.x - caster.Position.x) * caster.Facing < 0
                    || distance > maxPixels * maxPixels
                    || priority < rank
                    || priority == rank && distance >= best)
                {
                    continue;
                }

                rank = priority;
                best = distance;
                at = m.Position;
            }

            return rank >= 0;
        }

        static float NenPixelsSquared(Vector2 a, Vector2 b)
        {
            float dx = (a.x - b.x) * RaidPcSkills.PxX, dy = (a.y - b.y) * RaidPcSkills.PxY;
            return dx * dx + dy * dy;
        }

        void AimNenClone(PlayerState p, SkillDef d)
        {
            if (!NenHighestTarget(p, out var target))
            {
                return;
            }

            foreach (var z in Zones)
            {
                if (z.FromPlayer && z.OwnerId == p.Id && z.SourceAction == p.ActionSequence && z.Skill == (int)d.Id)
                {
                    z.Center = target + z.Offset;
                }
            }
        }

        void TryShootNenOrbit(PlayerState p, SkillDef trigger)
        {
            if (trigger.SourceListIndex == 40 || p.RestoredNenOrbitUntil > TickIndex || !NenHighestTarget(p, out var target))
            {
                return;
            }

            switch (trigger.SourceListIndex)
            {
                case 8:
                case 12:
                case 15:
                case 16:
                case 24:
                case 25:
                case 26:
                case 30:
                case 36:
                case 42:
                case 67:
                case 79:
                case 90:
                case 100:
                case 109:
                case 110:
                case 120:
                case 121:
                case 128:
                case 129:
                    break;
                default:
                    return;
            }

            AttackZone first = null;

            foreach (var z in Zones)
            {
                if (z.FromPlayer && z.OwnerId == p.Id && z.RoomId == p.RoomId && z.HitIndex == 0 && z.Age >= 0 &&
                                z.Skill >= SkillBook.LegacySkillCount && SkillBook.Get((SkillId)z.Skill).SourceListIndex == 40)
                {
                    first = z;
                    break;
                }
            }

            if (first == null)
            {
                return;
            }

            float flight = (float)Math.Max(1, Math.Sqrt(NenPixelsSquared(p.Position, target))) * .001f;
            p.RestoredNenOrbitUntil = TickIndex + RaidSetEffects.Ticks(2000);
            AddZone(new AttackZone
            {
                Tag = "NenSpiralExplosion",
                FromPlayer = true,
                OwnerId = p.Id,
                RoomId = p.RoomId,
                SourceAction = p.ActionSequence,
                Skill = first.Skill,
                HitIndex = 2,
                Center = target,
                HalfSize = new Vector2(50f * RaidPcSkills.HitScale / RaidPcSkills.PxX, 15f * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                Shape = ZoneShape.Box,
                Facing = p.Facing,
                Damage = first.Damage * 8f,
                Age = -flight - .236f,
                ActiveTime = .072f
            });
        }
    }
}
