using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        bool ConsumeNenObjectFlight(AttackZone zone, float previousAge)
        {
            if (zone.Skill < SkillBook.LegacySkillCount)
            {
                return false;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);

            if (def.OwnerJob != CharacterJob.FemaleNenMaster)
            {
                return false;
            }

            if (def.SourceListIndex == 67 && NenFlowerGrade(zone.RestoredNenFlowerPower) == 0)
            {
                EmitNenFlowerWither(zone);
                RemoveZone(zone);
                return true;
            }

            if (def.SourceListIndex == 9)
            {
                return ConsumeNenSuplex(zone);
            }

            if (def.SourceListIndex == 40)
            {
                return PositionNenOrbit(zone, previousAge);
            }

            if (def.SourceListIndex == 12)
            {
                if (zone.RestoredChargeFraction >= .9999f)
                {
                    PositionFullNenBall(zone, previousAge);
                    return false; // ChargeShoot.act has no hit-to-explosion transition.
                }

                if (zone.Velocity.sqrMagnitude > 0 && NenObjectReached(zone))
                {
                    zone.Velocity = Vector2.zero;
                    // First source contact window is 0..55ms, followed by an empty frame.
                    zone.HalfSize = new Vector2(
                        60f * 1.4f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        25f * 1.4f * RaidPcSkills.HitScale / RaidPcSkills.PxY);
                    zone.ActiveTime = zone.Age + .22f;
                }
                else if (zone.Velocity.sqrMagnitude == 0)
                {
                    float start = zone.ActiveTime - .22f;

                    if (zone.Age >= start + .055f && zone.Age < start + .11f)
                    {
                        return true;
                    }

                    if (zone.Age >= start + .11f && previousAge < start + .11f)
                    {
                        // Second source box x=-23..40, y=-15..15; preserve a target's single-hit ledger.
                        zone.Center += new Vector2(zone.Facing * 8.5f * 1.4f * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
                        zone.HalfSize = new Vector2(
                            31.5f * 1.4f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                            15f * 1.4f * RaidPcSkills.HitScale / RaidPcSkills.PxY);
                    }
                }

                return false;
            }

            if (def.SourceListIndex != 109)
            {
                return false;
            }

            // The first OBJ attack is a collision sensor. Only the bead and its final
            // detonation deal damage (start.act and end.act switch the custom attack info).
            if (zone.HitIndex != 0)
            {
                if (zone.Age < zone.ActiveTime)
                {
                    PullNenPrisonTargets(zone);
                }

                return false;
            }

            bool contact = NenObjectReached(zone);

            if (!contact && zone.Age < zone.ActiveTime)
            {
                return true;
            }

            float advance = Mathf.Max(0, zone.ActiveTime - Mathf.Max(0, zone.Age));

            if (advance > 0)
            {
                foreach (var pulse in Zones)
                {
                    if (pulse.HitIndex == 0 || !pulse.FromPlayer || pulse.Skill != zone.Skill || pulse.OwnerId != zone.OwnerId ||
                        pulse.RoomId != zone.RoomId || pulse.SourceAction != zone.SourceAction)
                    {
                        continue;
                    }

                    pulse.Age += advance;
                    pulse.Center -= zone.Velocity * advance;
                }
            }

            RemoveZone(zone);
            return true;
        }

        // (x centre, half width, half depth), in original ANI pixels; disappear reverses the first four frames.
        static readonly HitSpec FullNenBallReaction = new HitSpec { Reaction = 1, Push = 300f, Lift = 200f };
        static readonly float[] NenBallX = { 40.5f, 27.5f, -1.5f, 1f, 0f };
        static readonly float[] NenBallWidth = { 56.5f, 70.5f, 98.5f, 94f, 98f };
        static readonly float[] NenBallDepth = { 2f, 6f, 14f, 20f, 25f };

        static int NenBallFrame(float age, float life)
        {
            float fade = life - .28f;
            return age >= fade ? System.Math.Max(0, 3 - (int)((age - fade) / .07f)) : System.Math.Min(4, (int)(age / .07f));
        }

        public static float NenBallBoxOffsetPx(AttackZone zone) =>
            NenBallX[NenBallFrame(System.Math.Max(0f, zone.Age), zone.ActiveTime)] * 1.4f * RaidPcSkills.HitScale;

        static void PositionFullNenBall(AttackZone zone, float previousAge)
        {
            int next = NenBallFrame(zone.Age, zone.ActiveTime);
            int prev = previousAge < 0 ? -1 : NenBallFrame(previousAge, zone.ActiveTime);

            if (prev == next)
            {
                return;
            }

            float oldX = prev < 0 ? 11f : NenBallX[prev],
                oldWidth = prev < 0
                ? 45f
                : NenBallWidth[prev],
                oldDepth = prev < 0 ? 14f : NenBallDepth[prev];
            zone.Center.x += (NenBallX[next] - oldX) * zone.Facing * 1.4f * RaidPcSkills.HitScale / RaidPcSkills.PxX;
            zone.HalfSize.x *= NenBallWidth[next] / oldWidth;
            zone.HalfSize.y *= NenBallDepth[next] / oldDepth;
        }

        bool NenObjectReached(AttackZone zone)
        {
            bool contact = zone.RoomId == BossRoomId && Boss.Hp > 0 && Boss.TransitionTime <= 0 && !BossUntargetable &&
                PlayerZoneHits(zone, -1, CurrentBossHurtCentre, CurrentBossHurtboxHalfSize);

            if (!contact)
            {
                foreach (var target in NabelObjectives)
                {
                    if (!target.Active || target.RoomId != zone.RoomId)
                    {
                        continue;
                    }

                    bool mob = target.Kind == NabelObjectiveKind.CorridorMob && NabelCorridor;
                    bool tower = target.Kind == NabelObjectiveKind.SecurityTower && NabelMajorMechanicActive && NabelMechanicKind == 4;

                    if (mob
                        ? PlayerZoneHits(zone, -1000 - target.Id, target.Position, NabelMobHalf(target.Variant))
                        : tower && Intersects(zone, target.Position, new Vector2(.65f, .5f)))
                    {
                        contact = true;
                        break;
                    }
                }
            }

            if (!contact)
            {
                contact = ProtoTcGateReached(zone);
            }

            return contact;
        }

        void PullNenPrisonTargets(AttackZone pulse)
        {
            if (!NabelCorridor)
            {
                return;
            }

            // ACT start: range = static[2] * scale[1]/100, X/Y power = static[3/4] * scale[1]/100.
            // Use the room's existing ordinary-mob attraction rules, including elite/airborne immunity.
            const float distance = 150f, range = 250f * .78f, force = 260f * .78f;
            const float xUnit = RaidPcSkills.HitScale / RaidPcSkills.PxX, yUnit = RaidPcSkills.HitScale / RaidPcSkills.PxY;
            var anchor = pulse.Center - pulse.Offset + new Vector2(pulse.Facing * distance * xUnit, 0);
            float dt = FixedStep * pulse.PlaybackRate;

            foreach (var target in NabelObjectives)
            {
                if (!target.Active || target.RoomId != pulse.RoomId || target.Kind != NabelObjectiveKind.CorridorMob ||
                    NabelMobElite(target.Variant) || target.State == MobAir)
                {
                    continue;
                }

                Vector2 to = anchor - target.Position;
                float dx = to.x / xUnit, dy = to.y / yUnit;

                if (dx * dx + dy * dy > range * range)
                {
                    continue;
                }

                target.Position = new Vector2(Mathf.Clamp(
                    target.Position.x + Mathf.Clamp(to.x, -force * xUnit * dt, force * xUnit * dt),
                    -7.5f,
                    7.5f),
                                    Mathf.Clamp(
                                        target.Position.y + Mathf.Clamp(to.y, -force * yUnit * dt, force * yUnit * dt),
                                        -2.6f,
                                        2.6f));
            }
        }
    }
}
