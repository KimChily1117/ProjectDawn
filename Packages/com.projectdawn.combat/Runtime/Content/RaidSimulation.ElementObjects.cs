using System;
using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        const float ElementPixelX = 1.15f / 56f, ElementPixelY = 1.15f / 32f;

        bool ElementObjectContact(AttackZone z)
        {
            if (!NabelCorridor && z.RoomId == BossRoomId && Boss.Hp > 0 && Boss.TransitionTime <= 0 && !BossUntargetable &&
               PlayerZoneHits(z, -1, CurrentBossHurtCentre, CurrentBossHurtboxHalfSize))
            {
                return true;
            }

            foreach (var o in NabelObjectives)
            {
                if (!o.Active || o.RoomId != z.RoomId)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.CorridorMob
                    && NabelCorridor
                    && PlayerZoneHits(z, -1000 - o.Id, o.Position, NabelMobHalf(o.Variant)))
                {
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.SecurityTower && NabelMajorMechanicActive && NabelMechanicKind == 4 &&
                                   Intersects(z, o.Position, new Vector2(.65f, .5f)))
                {
                    return true;
                }
            }

            return ProtoTcGateReached(z) || ReliefDroneReached(z);
        }

        // LaunchFrostHead.rep first shows the bounce 433 ms after release.
        // The newer frosthead_jump.ani owns one 80 ms box of 70 x 30 source pixels.
        public static bool FrostHeadBouncing(float age) => age >= .433f && age % .433f < .08f;

        bool ConsumeElementObject(AttackZone zone, float previous)
        {
            if (zone.Skill < SkillBook.LegacySkillCount)
            {
                return false;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);

            if (def.OwnerJob != CharacterJob.FemaleElementalist)
            {
                return false;
            }

            int skill = def.SourceListIndex;

            if (skill == 16 || skill == 17 || skill == 25 && zone.HitIndex >= 2 && zone.HitIndex <= 10)
            {
                zone.RestoredSingleContact = true;
            }

            if (skill == 14)
            {
                return BeginPalmFlight(zone);
            }

            if (skill == 365)
            {
                return KeepOutContact(zone);
            }

            if (zone.ElementEvolution > 0 && ElementEvolutionSensor(zone, skill))
            {
                return true;
            }

            if (skill == 58 && zone.ElementEvolution != 2 && zone.HitIndex == ElementalistEngineSource.NightHollowPullHit)
            {
                return NightHollowPull(zone, previous);
            }

            if (skill == 56 && zone.HitIndex == 0)
            {
                RaiseIceFence(zone);
            }

            float before = Math.Max(0, previous), after = Math.Min(zone.ActiveTime, Math.Max(0, zone.Age));

            if (skill == 15 && zone.HitIndex == 0)
            {
                const float launch = .16f;
                float travel = Math.Max(0, after - launch) - Math.Max(0, before - launch);

                if (zone.RestoredAirLantern)
                {
                    MoveAirLantern(zone, after - before);
                }
                else
                {
                    zone.Center.x += zone.Facing * 400f * ElementPixelX * travel;
                }

                bool hit = ElementObjectContact(zone);

                if (hit || after >= zone.ActiveTime || zone.RestoredAirLantern && zone.RestoredLanternHeightPx <= 0)
                {
                    var explosion = Zones.Find(z => z.FromPlayer && z.RoomId == zone.RoomId && z.OwnerId == zone.OwnerId &&
                       z.Skill == zone.Skill && z.SourceAction == zone.SourceAction && z.HitIndex == 1);

                    if (explosion != null)
                    {
                        if (hit)
                        {
                            explosion.Center = zone.Center + explosion.Offset - zone.Offset;
                            explosion.RestoredLanternHeightPx = zone.RestoredLanternHeightPx;
                            explosion.Age = -FixedStep * explosion.PlaybackRate;
                        }
                        else
                        {
                            RemoveZone(explosion);
                        }
                    }

                    RemoveZone(zone);
                }

                return true;
            }

            if (skill == 16 || skill == 17)
            {
                if (_hitTargets.TryGetValue(zone.Id, out var hits) && hits.Count > 0)
                {
                    RemoveZone(zone);
                    return true;
                }

                if (skill == 16 && FrostHeadBouncing(after) != FrostHeadBouncing(before))
                {
                    bool jump = FrostHeadBouncing(after);
                    float scale = zone.HalfSize.x / ((jump ? 18.5f : 35f) * ElementPixelX);
                    zone.HalfSize = new Vector2((jump ? 35f : 18.5f) * ElementPixelX * scale, (jump ? 15f : 18f) * ElementPixelY * scale);
                    zone.Center.x += (jump ? .5f : -.5f) * ElementPixelX * scale * zone.Facing;
                }

                if (skill == 17)
                {
                    zone.Center += OrbOffset(zone.HitIndex, after, zone.Facing) - OrbOffset(zone.HitIndex, before, zone.Facing);
                }
                else if ((int)(after / .433f) > (int)(before / .433f))
                {
                    Vector2 closest = default;
                    float nearest = float.MaxValue;

                    void Consider(Vector2 position)
                    {
                        var delta = position - zone.Center;
                        float d = delta.sqrMagnitude;

                        if (d < nearest)
                        {
                            closest = delta;
                            nearest = d;
                        }
                    }

                    if (!NabelCorridor && zone.RoomId == BossRoomId && Boss.Hp > 0 && !BossUntargetable && Boss.TransitionTime <= 0)
                    {
                        Consider(CurrentBossHurtCentre);
                    }

                    if (NabelCorridor)
                    {
                        foreach (var o in NabelObjectives)
                        {
                            if (o.Active && o.RoomId == zone.RoomId && o.Kind == NabelObjectiveKind.CorridorMob)
                            {
                                Consider(o.Position);
                            }
                        }
                    }

                    if (nearest < float.MaxValue && nearest > .00001f)
                    {
                        const float speed = 205f * ElementPixelX;
                        var dir = new Vector2(closest.x, closest.y * ElementPixelX / ElementPixelY).normalized;
                        var old = new Vector2(zone.Velocity.x, zone.Velocity.y * ElementPixelX / ElementPixelY).normalized;
                        var merged = (old * .739f + dir * .261f).normalized;
                        zone.Velocity = new Vector2(merged.x * speed, merged.y * speed * ElementPixelY / ElementPixelX);
                    }
                }
            }

            if (skill == 18 && zone.HitIndex == 1)
            {
                var owner = Players.Find(p => p.Id == zone.OwnerId && p.RoomId == zone.RoomId);

                if (owner != null)
                {
                    zone.Center.y = owner.Position.y + zone.Offset.y;
                }
            }

            return false;
        }

        //  night_hollow): the zero-damage sensor zone lives from the black hole's creation until it enters Exp. Every 250 ms of its age (first
        //  at once) the targets are refreshed: an ordinary corridor mob inside the ellipse sqrt(dx^2 + trunc(dy / 0.29)^2) <= static[3] / 2 is
        //  pulled (NabelObjective.RestoredPullZone = this zone), one outside it is released. Each tick a pulled mob moves toward the centre per
        //  axis at lerp(level[0], level[1], v) px/s in x and lerp(level[2], level[3], v) px/s in y, x 0.8 on each axis while both move, clamped
        //  at the centre. Deterministic (no RNG). Elites, airborne mobs (the static[4] height limit; the sim has no mob height) and the boss
        bool NightHollowPull(AttackZone zone, float previous)
        {
            float age = Math.Max(0f, zone.Age), before = Math.Max(0f, previous);
            bool ending = zone.Age + FixedStep * zone.PlaybackRate >= zone.ActiveTime;
            float refresh = ElementalistEngineSource.NightHollowPullRefreshMs * .001f;
            bool refreshNow = previous < 0f || (int)(age / refresh) != (int)(before / refresh);
            float v = Math.Max(0f, Math.Min(1f, zone.RestoredChargeFraction));
            float vx = ElementalistEngineSource.NightHollowPullSpeedXMin + (ElementalistEngineSource.NightHollowPullSpeedXMax - ElementalistEngineSource.NightHollowPullSpeedXMin) * v;
            float vy = ElementalistEngineSource.NightHollowPullSpeedYMin + (ElementalistEngineSource.NightHollowPullSpeedYMax - ElementalistEngineSource.NightHollowPullSpeedYMin) * v;
            float range = zone.ElementEvolution == 1 ? 1.3f : 1f;
            vx *= range;
            vy *= range;
            float radius = ElementalistEngineSource.NightHollowPullRadiusPx * range;
            // the black hole origin: the cast position + "bh x offset" ahead (the sensor centre also carries the Loop ANI box shift)
            var centre = zone.Center - zone.Offset + new Vector2(
                ElementalistEngineSource.NightHollowPullAheadPx * ElementPixelX * zone.Facing,
                0f);

            foreach (var o in NabelObjectives)
            {
                if (o.RoomId != zone.RoomId || o.Kind != NabelObjectiveKind.CorridorMob)
                {
                    continue;
                }

                bool eligible = NabelCorridor
                    && o.Active
                    && o.Hp > 0
                    && !NabelMobElite(o.Variant)
                    && o.State != MobAir
                    && o.State != MobDead;

                if (ending || !eligible)
                {
                    if (o.RestoredPullZone == zone.Id)
                    {
                        o.RestoredPullZone = 0;
                    }

                    continue;
                }

                if (refreshNow)
                {
                    var d = o.Position - centre;
                    float px = d.x / ElementPixelX, py = (float)Math.Truncate(d.y / ElementPixelY / .29f);
                    bool inside = px * px + py * py <= radius * radius;

                    // a stale id (its zone removed by a room change or a cancel) does not block a new capture
                    if (inside
                        && o.RestoredPullZone != zone.Id
                        && (o.RestoredPullZone == 0 || !Zones.Exists(z => z.Id == o.RestoredPullZone)))
                    {
                        o.RestoredPullZone = zone.Id;
                    }
                    else if (!inside && o.RestoredPullZone == zone.Id)
                    {
                        o.RestoredPullZone = 0;
                    }
                }

                if (o.RestoredPullZone != zone.Id)
                {
                    continue;
                }

                var delta = centre - o.Position;
                float dx = delta.x / ElementPixelX, dy = delta.y / ElementPixelY;
                float sx = vx * FixedStep, sy = vy * FixedStep;
                bool both = Math.Abs(dx) > .0001f && Math.Abs(dy) > .0001f;

                if (both)
                {
                    sx *= ElementalistEngineSource.NightHollowPullDiagonalPct * .01f;
                    sy *= ElementalistEngineSource.NightHollowPullDiagonalPct * .01f;
                }

                float mx = Math.Sign(dx) * Math.Min(Math.Abs(dx), sx), my = Math.Sign(dy) * Math.Min(Math.Abs(dy), sy);
                o.Position += new Vector2(mx * ElementPixelX, my * ElementPixelY);
            }

            if (ending)
            {
                RemoveZone(zone);
            }

            return true;
        }
    }
}
