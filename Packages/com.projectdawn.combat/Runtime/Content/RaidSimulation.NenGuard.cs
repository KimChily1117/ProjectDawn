using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int RestoredNenGuardStart, RestoredNenGuardEnd, RestoredNenGuardRoom;
        public int RestoredNenGuardSample, RestoredNenGuardMembers;
        public float RestoredNenGuardX, RestoredNenGuardY, RestoredNenGuardHp;
    }

    public partial class RaidSimulation
    {
        const float NenGuardRadius = 217.5f, NenGuardScale = NenGuardRadius * .01f;

        void CreateNenGuard(PlayerState owner)
        {
            owner.RestoredNenGuardStart = TickIndex;
            owner.RestoredNenGuardEnd = TickIndex + 150;
            owner.RestoredNenGuardSample = owner.RestoredNenGuardMembers = 0;
            owner.RestoredNenGuardRoom = owner.RoomId;
            owner.RestoredNenGuardX = owner.Position.x;
            owner.RestoredNenGuardY = owner.Position.y;
            owner.RestoredNenGuardHp = 23338f;
        }

        void UpdateNenGuards()
        {
            foreach (var owner in Players)
            {
                if (owner.RestoredNenGuardEnd <= 0)
                {
                    continue;
                }

                if (owner.RestoredNenGuardHp <= 0 || TickIndex >= owner.RestoredNenGuardEnd)
                {
                    owner.RestoredNenGuardHp = 0;
                    owner.RestoredNenGuardEnd = owner.RestoredNenGuardMembers = 0;
                    continue;
                }

                // The original proc ACT requests an immediate scan, then every 80 ms.
                int sample = (TickIndex - owner.RestoredNenGuardStart) * 1000 / 4800;

                if (sample < owner.RestoredNenGuardSample)
                {
                    continue;
                }

                owner.RestoredNenGuardSample = sample + 1;
                int members = 0;

                foreach (var ally in Players)
                {
                    if (ally.Departed || ally.Hp <= 0 || ally.RoomId != owner.RestoredNenGuardRoom)
                    {
                        continue;
                    }

                    float dx = (ally.Position.x - owner.RestoredNenGuardX) * RaidPcSkills.PxX;
                    float dy = (ally.Position.y - owner.RestoredNenGuardY) * RaidPcSkills.PxY;
                    float z = Mathf.Max(ally.JumpHeight, SkillElevation(ally)) * 65f;

                    if (dx * dx + dy * dy <= NenGuardRadius * NenGuardRadius && z <= NenGuardRadius * 1.5f)
                    {
                        members |= 1 << ally.Id;
                    }
                }

                owner.RestoredNenGuardMembers = members;
            }
        }

        bool NenGuardProtects(PlayerState target)
        {
            foreach (var owner in Players)
            {
                if (owner.RestoredNenGuardEnd > TickIndex && owner.RestoredNenGuardHp > 0 && target.RoomId == owner.RestoredNenGuardRoom &&
                                (owner.RestoredNenGuardMembers & (1 << target.Id)) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        void HitNenGuardObjects(AttackZone hostile)
        {
            if (hostile.Damage <= 0)
            {
                return;
            }

            foreach (var owner in Players)
            {
                if (owner.RestoredNenGuardEnd <= TickIndex || owner.RestoredNenGuardHp <= 0 || hostile.RoomId != owner.RestoredNenGuardRoom)
                {
                    continue;
                }

                // This handle belongs to the breakable object. A single enemy area cannot bill it once per party member.
                int target = -700000 - owner.Id;

                if (HasHit(hostile, target))
                {
                    continue;
                }

                var centre = new Vector2(owner.RestoredNenGuardX + .5f * NenGuardScale / RaidPcSkills.PxX, owner.RestoredNenGuardY);
                var half = new Vector2(129.5f * NenGuardScale / RaidPcSkills.PxX, 20f * NenGuardScale / RaidPcSkills.PxY);

                if (!Intersects(hostile, centre, half))
                {
                    continue;
                }

                MarkHit(hostile, target);
                owner.RestoredNenGuardHp = Mathf.Max(0, owner.RestoredNenGuardHp - hostile.Damage);

                if (owner.RestoredNenGuardHp == 0)
                {
                    owner.RestoredNenGuardMembers = 0;
                }
            }
        }
    }
}

