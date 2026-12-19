using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public bool RestoredPalmBraced, RestoredPalmArmored;
    }

    public partial class RaidSimulation
    {
        static readonly SkillDef Palm = Array.Find(
            SkillBook.All,
            s => s.OwnerJob == CharacterJob.FemaleElementalist && s.SourceListIndex == 14);
        static readonly HitSpec PalmThrow = new HitSpec { Reaction = HitReaction.Down, Push = 425, Lift = 360 };
        static readonly HitSpec PalmContact = new HitSpec { Reaction = HitReaction.Down, Push = 300, Lift = 50 };
        static readonly HitSpec PalmWall = new HitSpec { Reaction = HitReaction.Down, Push = 110, Lift = 720 };

        bool BeginPalmFlight(AttackZone z)
        {
            if (z.HitIndex == 0)
            {
                if (z.RestoredPalmLaunched)
                {
                    return false;
                }

                z.RestoredPalmLaunched = true;
                var p = Players.Find(a => a.Id == z.OwnerId && a.RoomId == z.RoomId && a.ActionSequence == z.SourceAction && a.Hp > 0);

                if (p != null)
                {
                    p.RestoredPalmArmored = z.RestoredChargeFraction >= .9999f;

                    if (!p.RestoredPalmBraced)
                    {
                        // Calibrated with the two original casts. The charged cast in the recording reaches the arena wall.
                        float speed = 675f + 200f * z.RestoredChargeFraction;
                        p.LungeSpeed = z.Facing * speed * ElementPixelX;
                        p.LungeTime = (164f + 36f * z.RestoredChargeFraction) / speed;
                        p.LungeDecel = 0;
                        p.LungeDelay = 0;
                    }
                }

                return false;
            }

            if (z.HitIndex != 1)
            {
                return false;
            }

            var victim = NabelObjectives.Find(m => m.Id == z.RestoredPalmVictim && m.RoomId == z.RoomId && m.Active && m.State == MobAir);

            if (victim == null)
            {
                RemoveZone(z);
                return true;
            }

            z.Center = victim.Position;
            bool wall = z.Facing * victim.Position.x >= 7.499f;

            if (wall && z.RestoredChargeFraction >= .9999f)
            {
                var bounce = z.Clone();
                bounce.HitIndex = 2;
                bounce.Age = 0;
                bounce.ActiveTime = FixedStep * 2;
                bounce.Damage = z.Damage * (47.7298117f / 57.8312391f);
                AddZone(bounce);
                RemoveZone(z);
                return true;
            }

            return false;
        }

        void AddPalmContact(AttackZone primary, NabelObjective victim)
        {
            if (primary.Skill != (int)Palm.Id || primary.HitIndex != 0 || victim.State != MobAir)
            {
                return;
            }

            var trail = primary.Clone();
            trail.HitIndex = 1;
            trail.RestoredPalmVictim = victim.Id;
            trail.Center = victim.Position;
            trail.RestoredSingleContact = false;
            trail.HalfSize = NabelMobHalf(victim.Variant);
            trail.Velocity = V.zero;
            trail.Damage = primary.Damage * (57.8312391f / 325.916584f);
            trail.Age = 0;
            trail.ActiveTime = 2;
            AddZone(trail);
        }
    }
}

