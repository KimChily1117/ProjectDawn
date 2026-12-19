using System;
using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public static partial class RaidNenCastProfiles
    {
        internal sealed class Entry
        {
            internal readonly float[] commit;
            internal readonly int[] elements;

            internal Entry(float[] commit, int[] elements)
            {
                this.commit = commit;
                this.elements = elements;
            }
        }

        public static int ElementMask(AttackZone zone, PlayerState owner)
        {
            if (owner == null || owner.Job != CharacterJob.FemaleNenMaster || zone.Skill < 0 || zone.Skill >= SkillBook.Count)
            {
                return 0;
            }

            if (zone.Skill == (int)SkillId.Basic && zone.PlainBasicStep >= 20 && zone.PlainBasicStep < 27)
            {
                return 1 << RaidElementRules.Light;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);

            if (def.OwnerJob != owner.Job || !Table.TryGetValue(def.SourceListIndex, out var entry) || zone.HitIndex < 0)
            {
                return 0;
            }

            return entry.elements[Math.Min(entry.elements.Length - 1, zone.HitIndex)];
        }
    }

    public static partial class RaidNenOrbit
    {
        public static Vector2 Point(int sphere, float seconds)
        {
            float ms = Math.Max(0, seconds * 1000) % 900f;
            int i = 0;

            while (i + 5 < Samples.Length && Samples[i + 5] <= ms)
            {
                i += 5;
            }

            int next = i + 5 < Samples.Length ? i + 5 : 0;
            float end = next == 0 ? 900 : Samples[next];
            int col = sphere == 0 ? 1 : 3;
            float t = (ms - Samples[i]) / (end - Samples[i]);
            return new Vector2(Samples[i + col] + (Samples[next + col] - Samples[i + col]) * t,
                Samples[i + col + 1] + (Samples[next + col + 1] - Samples[i + col + 1]) * t);
        }
    }

    public partial class RaidSimulation
    {
        void CancelNenWindup(PlayerState owner)
        {
            if (owner.Job != CharacterJob.FemaleNenMaster || owner.ActionDuration <= 0)
            {
                return;
            }

            var def = SkillBook.Get(owner.ActiveSkill);

            if (def.OwnerJob != owner.Job || !RaidNenCastProfiles.Table.TryGetValue(def.SourceListIndex, out var timing))
            {
                return;
            }

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var z = Zones[i];

                if (z.FromPlayer && z.OwnerId == owner.Id && z.RoomId == owner.RoomId && z.SourceAction == owner.ActionSequence &&
                    z.Skill == (int)def.Id && z.HitIndex >= 0 && z.HitIndex < timing.commit.Length && owner.ActionElapsed + .00001f < timing.commit[z.HitIndex])
                {
                    RemoveZone(z);
                }
            }
        }

        bool PositionNenOrbit(AttackZone z, float previousAge)
        {
            if (z.HitIndex == 2)
            {
                return false;
            }

            var owner = Players.Find(p => p.Id == z.OwnerId);

            if (owner == null || owner.Hp <= 0 || owner.Departed)
            {
                RemoveZone(z);
                return true;
            }

            if (previousAge < 0 && z.HitIndex == 0)
            {
                for (int i = Zones.Count - 1; i >= 0; i--)
                {
                    var old = Zones[i];

                    if (old.FromPlayer && old.OwnerId == z.OwnerId && old.Skill == z.Skill && old.SourceAction < z.SourceAction)
                    {
                        RemoveZone(old);
                    }
                }
            }

            if (owner.RestoredNenOrbitUntil > TickIndex)
            {
                return true;
            }

            z.RoomId = owner.RoomId;
            var offset = RaidNenOrbit.Point(z.HitIndex, z.Age);
            z.Center = owner.Position + new Vector2(offset.x / RaidPcSkills.PxX, 0);

            if ((int)Math.Floor(Math.Max(0, previousAge) / .9f) != (int)Math.Floor(z.Age / .9f))
            {
                _hitTargets.Remove(z.Id);
            }

            return false;
        }
    }
}

