#nullable disable
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        void PrepareNenSuplexThunder(PlayerState p, SkillDef d)
        {
            float school = RaidPcLoadout.AttackTerm(this, p, false) / System.Math.Max(.0001f, RaidPcLoadout.AttackTerm(this, p, true));

            foreach (var z in Zones)
            {
                if (z.FromPlayer && z.Skill == (int)d.Id && z.HitIndex >= 3 && z.OwnerId == p.Id && z.SourceAction == p.ActionSequence)
                {
                    z.Damage *= school;
                }
            }
        }

        bool ConsumeNenSuplex(AttackZone z)
        {
            if (z.HitIndex == 1 || z.HitIndex >= 3)
            {
                if (z.RestoredNenGrabVictim == 0)
                {
                    return true;
                }

                var victim = NabelObjectives.Find(o => o.Active && -1000 - o.Id == z.RestoredNenGrabVictim && o.RoomId == z.RoomId);

                if (victim == null)
                {
                    return true;
                }

                if (z.HitIndex == 1)
                {
                    victim.Position = z.Center;
                }
                else
                {
                    z.Center = victim.Position; // InstantAttack in basic.act uses the original grabbed object's ID.
                }

                return false;
            }

            if (z.HitIndex != 0)
            {
                return false;
            }

            NabelObjective grabbed = null;

            if (NabelCorridor)
            {
                foreach (var o in NabelObjectives)
                {
                    if (!o.Active || o.RoomId != z.RoomId || o.Kind != NabelObjectiveKind.CorridorMob || NabelMobElite(o.Variant) ||
                        !PlayerZoneHits(z, -1000 - o.Id, o.Position, NabelMobHalf(o.Variant)))
                    {
                        continue;
                    }

                    if (grabbed == null || (o.Position - z.Center).sqrMagnitude < (grabbed.Position - z.Center).sqrMagnitude)
                    {
                        grabbed = o;
                    }
                }
            }

            if (grabbed == null && z.Age < z.ActiveTime)
            {
                return true;
            }

            var owner = Players.Find(p => p.Id == z.OwnerId);

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var future = Zones[i];

                if (future.Skill != z.Skill || future.HitIndex == 0 || future.SourceAction != z.SourceAction ||
                    !future.FromPlayer || future.OwnerId != z.OwnerId || future.RoomId != z.RoomId)
                {
                    continue;
                }

                if (grabbed == null)
                {
                    RemoveZone(future);
                    continue;
                }

                int target = -1000 - grabbed.Id;

                if (future.HitIndex == 1)
                {
                    future.RestoredNenGrabVictim = target;
                    grabbed.RestoredNenStunUntil = TickIndex + RaidSetEffects.Ticks((int)(-future.Age * 1000 / System.Math.Max(
                        .01f,
                        future.PlaybackRate)));
                }
                else if (future.HitIndex == 2)
                {
                    MarkHit(future, target); // The radial shockwave excludes the thrown object.
                }
                else
                {
                    future.RestoredNenGrabVictim = target;
                }
            }

            if (owner != null && owner.ActionSequence == z.SourceAction)
            {
                if (grabbed == null)
                {
                    owner.ActionDuration = owner.ActionElapsed;
                    owner.AttackTime = 0f;
                }
                else
                {
                    owner.Invulnerable = System.Math.Max(
                        owner.Invulnerable,
                        (owner.ActionDuration - owner.ActionElapsed) / System.Math.Max(.01f, owner.ActionRate));
                }
            }

            RemoveZone(z);
            return true;
        }
    }
}
