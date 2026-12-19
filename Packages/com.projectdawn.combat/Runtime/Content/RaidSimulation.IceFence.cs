using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int RestoredIceFenceUntil, RestoredIceFenceRoom, RestoredIceFenceFacing, RestoredIceFenceAction;
        public V RestoredIceFenceOrigin;
        public float[] RestoredIceFenceHp = new float[5];
    }

    public partial class RaidSimulation
    {
        // Counter-clockwise from the front panel; hit indices follow the original draw list.
        static readonly V[] IceFencePoints = { new V(65, 32), new V(-65, 32), new V(128, -6), new V(-125, -9), new V(0, -37) };
        static readonly int[] IceFencePolygon = { 4, 2, 0, 1, 3 };

        public static V IceFencePosition(PlayerState owner, int panel)
        {
            if (owner == null || panel < 0 || panel >= IceFencePoints.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(panel));
            }

            var offset = IceFencePoints[panel];
            return owner.RestoredIceFenceOrigin + new V(offset.x * owner.RestoredIceFenceFacing * ElementPixelX, offset.y * ElementPixelY);
        }

        void RaiseIceFence(AttackZone zone)
        {
            var p = Players.Find(a => a.Id == zone.OwnerId && a.RoomId == zone.RoomId);

            if (p == null || p.RestoredIceFenceAction == zone.SourceAction)
            {
                return;
            }

            p.RestoredIceFenceAction = zone.SourceAction;
            p.RestoredIceFenceUntil = TickIndex + SourceBuffTicks(2.960f);
            p.RestoredIceFenceOrigin = zone.Center - zone.Offset;
            p.RestoredIceFenceRoom = zone.RoomId;
            p.RestoredIceFenceFacing = zone.Facing;

            for (int i = 0; i < 5; i++)
            {
                p.RestoredIceFenceHp[i] = 69804f;
            }
        }

        static bool InsideIceFence(PlayerState owner, V world)
        {
            V local = world - owner.RestoredIceFenceOrigin;
            local.x = local.x / ElementPixelX * owner.RestoredIceFenceFacing;
            local.y /= ElementPixelY;
            bool intact = false;

            for (int i = 0; i < IceFencePolygon.Length; i++)
            {
                int ix = IceFencePolygon[i];
                intact |= owner.RestoredIceFenceHp[ix] > 0;
                V a = IceFencePoints[ix], b = IceFencePoints[IceFencePolygon[(i + 1) % 5]];

                if ((b.x - a.x) * (local.y - a.y) - (b.y - a.y) * (local.x - a.x) < 0)
                {
                    return false;
                }
            }

            return intact;
        }

        bool IceFenceProtects(PlayerState player)
        {
            foreach (var owner in Players)
            {
                if (owner.RestoredIceFenceUntil > TickIndex && owner.RestoredIceFenceRoom == player.RoomId &&
                InsideIceFence(owner, player.Position))
                {
                    return true;
                }
            }

            return false;
        }

        void HitIceFences(AttackZone hostile)
        {
            if (hostile.Damage <= 0)
            {
                return;
            }

            foreach (var p in Players)
            {
                if (p.RestoredIceFenceUntil <= TickIndex || p.RestoredIceFenceRoom != hostile.RoomId)
                {
                    continue;
                }

                for (int i = 0; i < 5; i++)
                {
                    int key = -780000 - p.Id * 5 - i;

                    if (p.RestoredIceFenceHp[i] <= 0 || HasHit(hostile, key))
                    {
                        continue;
                    }

                    var point = IceFencePoints[i];
                    bool side = i == 2 || i == 3, front = i == 4;
                    // Last frame of back1/side1/front1, taking account of the mirrored side panel.
                    float centerX = side ? (i == 2 ? -20 : 20) : front ? .5f : -.5f;
                    float centerY = front ? 0 : -2.5f;
                    V center = p.RestoredIceFenceOrigin + new V(
                        (point.x + centerX) * p.RestoredIceFenceFacing * ElementPixelX,
                        (point.y + centerY) * ElementPixelY);
                    V half = new V(
                        (side ? 20 : front ? 37.5f : 32.5f) * ElementPixelX,
                        (side ? 22.5f : front ? 15 : 17.5f) * ElementPixelY);

                    if (!Intersects(hostile, center, half))
                    {
                        continue;
                    }

                    MarkHit(hostile, key);
                    p.RestoredIceFenceHp[i] = Math.Max(0, p.RestoredIceFenceHp[i] - hostile.Damage);
                }
            }
        }

        void IceFenceSlow(NabelObjective mob)
        {
            foreach (var owner in Players)
            {
                if (owner.RestoredIceFenceUntil > TickIndex
                    && owner.RestoredIceFenceRoom == mob.RoomId
                    && InsideIceFence(owner, mob.Position))
                {
                    mob.RestoredIceSlowUntil = TickIndex + SourceBuffTicks(3);
                    return;
                }
            }
        }

        void ApplyElementIceStatus(AttackZone zone, NabelObjective mob)
        {
            if (!zone.FromPlayer || zone.Skill < SkillBook.LegacySkillCount)
            {
                return;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);

            if (def.OwnerJob != CharacterJob.FemaleElementalist)
            {
                return;
            }

            if (zone.ElementEvolution > 0)
            {
                ApplyElementEvolutionContact(zone, mob, def.SourceListIndex);
            }

            if (def.SourceListIndex != 16 && def.SourceListIndex != 59)
            {
                return;
            }

            if (def.SourceListIndex == 59 && zone.ElementEvolution == 2)
            {
                return;
            }

            var owner = Players.Find(p => p.Id == zone.OwnerId);

            if (owner == null)
            {
                return;
            }

            bool charged = zone.RestoredChargeFraction >= .9999f;

            if (def.SourceListIndex == 16)
            {
                if (!charged)
                {
                    return;
                }

                mob.RestoredLateFrostHeadUntil = TickIndex + SourceBuffTicks(2);
                TryFreeze(owner, mob, 32.1f, 2793, 16, 115);
            }
            else
            {
                if (charged)
                {
                    mob.RestoredLateArcticUntil = TickIndex + SourceBuffTicks(3);
                }

                TryFreeze(owner, mob, 83.4f, 2053, 59, 99);
            }
        }

        float ElementMobSpeed(NabelObjective o, bool attack = false)
        {
            float speed = o.RestoredIceSlowUntil > TickIndex
                ? .5f
                : o.RestoredLateImmolationUntil > TickIndex ? .6f : o.RestoredDisenchantedUntil > TickIndex ? .8f : 1f;

            if (o.RestoredLateFrostHeadUntil > TickIndex)
            {
                speed = Math.Min(speed, attack ? .817f : .45f);
            }

            if (o.RestoredLateArcticUntil > TickIndex)
            {
                speed = Math.Min(speed, attack ? .806f : .417f);
            }

            return speed;
        }
    }
}
