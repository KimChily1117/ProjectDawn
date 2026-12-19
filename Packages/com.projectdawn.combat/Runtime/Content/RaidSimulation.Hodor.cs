using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public bool RestoredHodorActive;
        public int RestoredHodorRoom, RestoredHodorFacing, RestoredHodorAnimation, RestoredHodorStartTick;
        public int RestoredHodorOriginSequence, RestoredHodorSpawnTick, RestoredHodorBusyUntil;
        public int[] RestoredHodorCooldowns = new int[7];
        public V RestoredHodorPosition;
        public float RestoredHodorPower;
    }

    public partial class RaidSimulation
    {
        static readonly SkillDef Hodor = Array.Find(
            SkillBook.All,
            d => d.OwnerJob == CharacterJob.FemaleElementalist && d.SourceListIndex == 25);
        static readonly float[] HodorCooldownSeconds = { 2f, 2f, 2f, 3f, 5f, 8f, 2.328f };

        void PrepareHodorContract(PlayerState p, float power)
        {
            p.RestoredHodorActive = false;
            p.RestoredHodorSpawnTick = TickIndex + SourceBuffTicks(SkillBook.For(p, Hodor.Id).ReleaseAt / p.ActionRate + .796f);
            p.RestoredHodorOriginSequence = p.ActionSequence;
            p.RestoredHodorRoom = p.RoomId;
            p.RestoredHodorPosition = ArenaMoveFor(p, p.Position, p.Position + new V(p.Facing * 100 * ElementPixelX, 0));
            p.RestoredHodorFacing = p.Facing;
            p.RestoredHodorPower = power;
            p.RestoredHodorBusyUntil = 0;
            Array.Clear(p.RestoredHodorCooldowns, 0, p.RestoredHodorCooldowns.Length);
        }

        void HodorMotion(PlayerState p, int motion, bool restart = false)
        {
            if (restart || motion != p.RestoredHodorAnimation)
            {
                p.RestoredHodorStartTick = TickIndex;
                p.RestoredHodorAnimation = motion;
            }
        }

        void UpdateHodor(PlayerState owner)
        {
            if (owner.RestoredHodorSpawnTick == 0 && !owner.RestoredHodorActive)
            {
                return;
            }

            if (owner.Hp <= 0 || owner.Mp <= 0 || owner.Departed)
            {
                owner.RestoredHodorSpawnTick = 0;
                owner.RestoredHodorActive = false;
                return;
            }

            if (owner.RestoredHodorSpawnTick > 0)
            {
                if (owner.RestoredHodorSpawnTick > TickIndex)
                {
                    return;
                }

                owner.RestoredHodorSpawnTick = 0;
                owner.RestoredHodorActive = true;
                HodorMotion(owner, 0, true);
            }

            if (owner.RoomId != owner.RestoredHodorRoom)
            {
                owner.RestoredHodorRoom = owner.RoomId;
                owner.RestoredHodorPosition = owner.Position;
            }

            if (TickIndex < owner.RestoredHodorBusyUntil)
            {
                return;
            }

            V target = owner.Position;
            float nearest = 450f * 450f;
            bool found = false;

            void Consider(V v)
            {
                var delta = v - owner.RestoredHodorPosition;
                float x = delta.x / ElementPixelX, y = delta.y / ElementPixelY, d = x * x + y * y;

                if (d < nearest)
                {
                    target = v;
                    nearest = d;
                    found = true;
                }
            }

            if (!NabelCorridor && owner.RoomId == BossRoomId && !BossUntargetable && Boss.TransitionTime <= 0 && Boss.Hp > 0)
            {
                Consider(CurrentBossHurtCentre);
            }

            if (NabelCorridor)
            {
                foreach (var o in NabelObjectives)
                {
                    if (o.RoomId == owner.RoomId && o.Active && o.Hp > 0 && o.Kind == NabelObjectiveKind.CorridorMob)
                    {
                        Consider(o.Position);
                    }
                }
            }

            var offset = target - owner.RestoredHodorPosition;
            float dx = Math.Abs(offset.x / ElementPixelX), dy = Math.Abs(offset.y / ElementPixelY);

            if (Math.Abs(offset.x) > .001f)
            {
                owner.RestoredHodorFacing = offset.x < 0 ? -1 : 1;
            }

            if (found && dy < 50 && dx < 350)
            {
                int branch = -1;

                // Normal combat posture uses the original AI's close and mid-range gates.
                if (dx < 90 && dy < 20)
                {
                    branch = TickIndex >= owner.RestoredHodorCooldowns[0] ? 0 : 1;
                }
                else if (dx < 140 && dy < 40)
                {
                    branch = TickIndex >= owner.RestoredHodorCooldowns[1] ? 1 : 2;
                }
                else if (dx < 240)
                {
                    branch = TickIndex >= owner.RestoredHodorCooldowns[3] ? 3 : 2;
                }
                else
                {
                    branch = TickIndex >= owner.RestoredHodorCooldowns[5] ? 5 : 4;
                }

                if (branch >= 0 && TickIndex >= owner.RestoredHodorCooldowns[branch])
                {
                    StartHodorAttack(owner, branch, target);
                    return;
                }
            }

            if (dx > (found ? 45 : 100) || dy > (found ? 10 : 40))
            {
                // MOB move speed is 700. The original speed-to-screen calibration is kept distinct from attack box units.
                var toward = new V(offset.x / ElementPixelX, offset.y / ElementPixelY);
                float length = toward.magnitude, step = Math.Min(length, 70f * FixedStep);

                if (length > .00001f)
                {
                    owner.RestoredHodorPosition += new V(toward.x * ElementPixelX, toward.y * ElementPixelY) * (step / length);
                }

                HodorMotion(owner, 1);
            }
            else
            {
                HodorMotion(owner, 0);
            }
        }

        void StartHodorAttack(PlayerState p, int branch, V target)
        {
            int[] first = { 0, 1, 2, 3, 6, 11 }, last = { 0, 1, 2, 5, 10, 12 }, motion = { 2, 3, 4, 5, 6, 4 };
            HodorMotion(p, motion[branch], true);
            p.RestoredHodorCooldowns[branch] = TickIndex + SourceBuffTicks(HodorCooldownSeconds[branch]);
            p.RestoredHodorBusyUntil = TickIndex + SourceBuffTicks(branch == 3 ? .96f : branch == 1 || branch == 4 ? .48f : .32f);

            for (int i = first[branch]; i <= last[branch]; i++)
            {
                var h = Hodor.Hits[i];
                int f = p.RestoredHodorFacing;
                var off = new V(h.Offset.x * f, h.Offset.y);
                var velocity = new V(h.Velocity.x * f, h.Velocity.y);

                if (branch == 4)
                {
                    // Five stones leave the same throw in a fan. Only the original horizontal centre shot is calibrated.
                    double a = (i - 8) * Math.PI / 18;
                    velocity = new V(
                        (float)Math.Cos(a) * velocity.x,
                        (float)Math.Sin(a) * Math.Abs(velocity.x) * ElementPixelY / ElementPixelX);
                }

                V center = p.RestoredHodorPosition + off;

                if (i == 11)
                {
                    velocity = (target - center) / h.Active;
                }

                if (i == 12)
                {
                    center = target + off;
                }

                AddZone(new AttackZone
                {
                    OwnerId = p.Id,
                    RoomId = p.RoomId,
                    FromPlayer = true,
                    Tag = Hodor.Name,
                    Skill = (int)Hodor.Id,
                    SourceAction = p.RestoredHodorOriginSequence,
                    HitIndex = i,
                    Center = center,
                    HalfSize = h.Half,
                    Shape = h.Shape,
                    Facing = f,
                    Age = -h.Delay,
                    ActiveTime = h.Active,
                    Recovery = .1f,
                    Damage = h.Damage * p.RestoredHodorPower,
                    Offset = off,
                    Velocity = velocity,
                    PlaybackRate = 1f
                });
            }
        }
    }
}
