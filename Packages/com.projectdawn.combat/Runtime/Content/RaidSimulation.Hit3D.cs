#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-11-30 original hit method for player attacks (RaidPlayerAttackBoxes.cs): the attack zone's source frame [ATTACK BOX]es against the
    //  target's current-frame [DAMAGE BOX]es (RaidMonsterPose.cs) in 3D. Used only when BOTH sides are proven: the zone is bound to a generated
    //  entry (AttackZone.BoxEntry) and MonsterBodyPose returns a pose with at least one box row table. Otherwise the caller keeps its 2D test
    //  (PlayerZoneHits). Allocation-free; no LINQ.
    public partial class RaidSimulation
    {
        // per-run counters (not state): how many player-vs-monster decisions took each path -- for the balance harness / tests
        public long Hit3DDecisions, Hit2DFallbacks;

        // the player's height in map px (JumpHeight 1 = 65 px, the client's draw rule; skill arcs via SkillElevation)
        public static float PlayerHeightPx(PlayerState p) => p == null
            ? 0f
            : Math.Max(p.JumpHeight, SkillElevation(p)) * RaidPlayerAttackBoxes.JumpPx;

        // +1 overlap, 0 no overlap this tick, -1 not decidable in 3D (keep 2D)
        public int PlayerHit3D(AttackZone zone, int target)
        {
            if (zone == null || !zone.FromPlayer)
            {
                return -1;
            }

            if (zone.RestoredGate && zone.GateIndex >= 0)
            {
                return GateCrystalDecision(zone, target); // The Gate crystal (ElementGates.cs)
            }

            if (zone.BoxEntry < 0 || zone.RestoredGate)
            {
                return -1;
            }

            if (!MonsterBodyPose(target, out var pose) || pose.Clip == null || pose.Assumed)
            {
                return -1;
            }

            return PlayerHit3D(zone, in pose);
        }

        public int PlayerHit3D(AttackZone zone, in MonsterPose pose)
        {
            var e = RaidPlayerAttackBoxes.Get(zone.BoxEntry);

            if (e == null)
            {
                return -1;
            }

            int tc = pose.Clip.BoxCount(pose.Frame);

            if (tc <= 0)
            {
                Hit3DDecisions++;
                return 0;
            } // a frame without a [DAMAGE BOX] cannot be hit by ATTACK BOX judgements (engine: no boxes -> fail)
              // the hit's own clock (source time): zone.Age advances by FixedStep x PlaybackRate from -delay; the active window starts at Telegraph
            float local = Math.Min(Math.Max(zone.Age - zone.Telegraph, 0f), Math.Max(0f, zone.ActiveTime));
            float span = FixedStep * Math.Max(zone.PlaybackRate, 0.0001f);
            float fromMs = (local - span) * 1000f, toMs = local * 1000f;
            PlayerState owner = null;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == zone.OwnerId)
                {
                    owner = Players[i];
                    break;
                }
            }

            float zBase = zone.Follow && owner != null ? PlayerHeightPx(owner) : zone.BoxHeightPx;
            // placement: the hit's union box centre sits where the sim keeps the zone centre (Center = caster + facing x Offset for body / spawned
            //  boxes, moved by the zone velocity, the follow rule, an aim point or a gate target -- the same point the 2D test used); each source
            //  box keeps its offset from that centre (mirrored about it when the attack faces left: engine x = -x - w)
            float zx = zone.Center.x * RaidPlayerAttackBoxes.PxX, zy = -zone.Center.y * RaidPlayerAttackBoxes.PxY;
            float k = RaidPlayerAttackBoxes.PlayerBoxScale, s = e.Scale;
            float rx = e.Hx > 0f ? zone.HalfSize.x / e.Hx : 1f, ry = e.Hy > 0f ? zone.HalfSize.y / e.Hy : rx; // range bonus (2D rule kept)
            float cx = e.Ox * RaidPlayerAttackBoxes.PxX / k, cy = -e.Oy * RaidPlayerAttackBoxes.PxY / k; // hit centre, raw source px (unfacing)
            int face = zone.Facing < 0 ? -1 : 1;
            float tx = pose.Position.x * RaidPlayerAttackBoxes.PxX, ty = -pose.Position.y * RaidPlayerAttackBoxes.PxY, tz = pose.HeightPx;
            Hit3DDecisions++;

            for (int f = 0; f < e.FrameCount; f++)
            {
                if (e.Timing == 0)
                {
                    float a = e.StartMs(f), b = a + e.LengthMs(f);

                    if (!(a <= toMs && b > fromMs))
                    {
                        continue;
                    }
                } // frames shown during this tick
                for (int bi = e.BoxStart[f]; bi < e.BoxStart[f + 1]; bi++)
                {
                    int o = bi * 6;
                    var B = e.Boxes;
                    // object placement (source px), then the range bonus about the hit centre, then the 1.15 player draw scale
                    float x = e.OriginX + s * B[o] - cx,
                        y = e.OriginY + s * B[o + 1] - cy,
                        z = s * B[o + 2],
                        w = s * B[o + 3],
                        d = s * B[o + 4],
                        h = s * B[o + 5];
                    x *= rx;
                    w *= rx;
                    y *= ry;
                    d *= ry; // range bonus about the hit centre
                    x *= k;
                    y *= k;
                    z *= k;
                    w *= k;
                    d *= k;
                    h *= k; // the 1.15 player draw scale
                    if (face < 0)
                    {
                        x = -x - w;
                    }

                    float ax = zx + x, ay = zy + y, az = zBase + z;

                    for (int j = 0; j < tc; j++)
                    {
                        var mb = RaidDamageBoxes.MonsterBox(pose, j);
                        float bx = mb.X;

                        if (pose.Flip < 0)
                        {
                            bx = -mb.X - mb.W;
                        }

                        if (RaidPlayerAttackBoxes.Overlap(ax, ay, az, w, d, h, tx + bx, ty + mb.Y, tz + mb.Z, mb.W, mb.D, mb.H))
                        {
                            return 1;
                        }
                    }
                }
            }

            return 0;
        }

        // the decision every player-vs-monster hit test uses: 3D where proven, else the old 2D test
        bool PlayerZoneHits(AttackZone zone, int target, Vector2 centre, Vector2 half)
        {
            int r = zone.FromPlayer ? PlayerHit3D(zone, target) : -1;

            if (r >= 0)
            {
                return r > 0;
            }

            if (zone.FromPlayer)
            {
                Hit2DFallbacks++;
            }

            return Intersects(zone, centre, half);
        }

        // an objective outside NabelObjectives (EldirObjects: Tower_Calling towers) -- same pose rules as the -1000 - Id targets
        bool PlayerZoneHitsObjective(AttackZone zone, NabelObjective o, Vector2 half)
        {
            if (zone.FromPlayer && zone.BoxEntry >= 0 && !zone.RestoredGate)
            {
                var pose = default(MonsterPose);
                pose.ClipHandle = -1;
                pose.Flip = 1;
                pose.Scale = 1f;
                float ms = 0;
                bool loop = false;

                if (o.Active && ObjectiveBody(o, 0f, ref pose, ref ms, ref loop) && pose.ClipHandle >= 0)
                {
                    pose.Position = o.Position;
                    pose.Clip = MonsterPoseClips.Clip(pose.ClipHandle);
                    pose.ClipMs = ms;
                    pose.Frame = MonsterPoseClips.FrameAt(pose.ClipHandle, ms, loop);

                    if (pose.Clip != null && pose.Frame >= 0 && !pose.Assumed)
                    {
                        int r = PlayerHit3D(zone, in pose);

                        if (r >= 0)
                        {
                            return r > 0;
                        }
                    }
                }
            }

            if (zone.FromPlayer)
            {
                Hit2DFallbacks++;
            }

            return Intersects(zone, o.Position, half);
        }
    }
}
