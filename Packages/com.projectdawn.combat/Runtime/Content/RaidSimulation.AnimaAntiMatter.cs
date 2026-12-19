#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        //12 fixed damage and50px elevation projected without native Z-volume collision are Dawn adaptations.
        public const int AnimaAntiRise = 0, AnimaAntiCharge = 1, AnimaAntiFlight = 2;
        public const int AnimaAntiRiseTicks = 60, AnimaAntiChargeTicks = 90, AnimaAntiMoveTicks = 42, AnimaAntiLifeTicks = 90;

        public static float AnimaAntiHeight(NabelObjective o, float tick) => o.State == AnimaAntiRise
            ? 50 * Mathf.Clamp((tick - o.StateStartTick) / AnimaAntiRiseTicks, 0, 1)
            : 50;

        void SpawnAnimaAntiMatter(Vector2 at, int room)
        {
            Objective(NabelObjectiveKind.AnimaAntiMatter, at, -1, 1, 1);
            var o = NabelObjectives.Last();
            o.RoomId = room;
            o.State = AnimaAntiRise;
            o.NextActionTick = TickIndex + AnimaAntiRiseTicks;
            Emit("AnimaAntiAppear", at, o.Id, -1);
        }

        void UpdateAnimaAntiMatter()
        {
            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaAntiMatter).ToArray())
            {
                if (o.State == AnimaAntiFlight)
                {
                    float t = Mathf.Clamp((TickIndex - o.StateStartTick) / (float)AnimaAntiMoveTicks, 0, 1);
                    o.Position = o.Anchor + (o.Destination - o.Anchor) * t;

                    foreach (var zone in Zones.Where(z => z.Tag == "NabelAnimaAntiProjectile" && z.SourceAction == o.Id))
                    {
                        zone.Center = o.Position;
                    }
                }

                if (TickIndex < o.NextActionTick)
                {
                    continue;
                }

                if (o.State == AnimaAntiRise)
                {
                    var target = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == o.RoomId)
                     .OrderByDescending(p =>
                     {
                         var d = p.Position - o.Position;
                         return d.x * d.x * 56 * 56 + d.y * d.y * 32 * 32;
                     }).ThenBy(p => p.Id).FirstOrDefault();

                    if (target == null)
                    {
                        o.Active = false;
                        continue;
                    }

                    var delta = target.Position - o.Position;
                    var pixels = new Vector2(delta.x * 56, delta.y * 32);

                    if (pixels.magnitude < .001f)
                    {
                        pixels = new Vector2(1, 0);
                    }
                    else
                    {
                        pixels = pixels.normalized;
                    }

                    o.OwnerId = target.Id;
                    o.Anchor = o.Position;
                    o.Destination = o.Position + new Vector2(pixels.x * 2000 / 56, pixels.y * 2000 / 32);
                    o.State = AnimaAntiCharge;
                    o.StateStartTick = TickIndex;
                    o.NextActionTick = TickIndex + AnimaAntiChargeTicks;
                    o.ArcHeight = (float)(Math.Atan2(pixels.y, pixels.x) * 180 / Math.PI);
                    float end = 0;
                    var warning = Box(
                        (o.Anchor + o.Destination) * .5f,
                        new Vector2(1000 / 56f, 25 / 32f),
                        1.5f,
                        0,
                        0,
                        0,
                        "NabelAnimaAntiWarning");
                    warning.SourceAction = o.Id;
                    warning.RotationDegrees = o.ArcHeight;
                    AddEnemy(warning, 0, ref end);
                    warning.RoomId = o.RoomId;
                    Emit("AnimaAntiTarget", o.Position, o.Id, target.Id);
                    continue;
                }

                if (o.State == AnimaAntiCharge)
                {
                    o.State = AnimaAntiFlight;
                    o.StateStartTick = TickIndex;
                    o.NextActionTick = TickIndex + AnimaAntiLifeTicks;
                    float end = 0;
                    var projectile = Box(o.Position, new Vector2(30 / 56f, 25 / 32f), 0, 1.5f, 0, 12, "NabelAnimaAntiProjectile");
                    projectile.SourceAction = o.Id;
                    AddEnemy(projectile, 0, ref end);
                    projectile.RoomId = o.RoomId;
                    Emit("AnimaAntiLaunch", o.Position, o.Id, o.OwnerId);
                    continue;
                }

                o.Active = false;

                foreach (var zone in Zones.Where(z => z.SourceAction == o.Id
                    && (z.Tag == "NabelAnimaAntiProjectile" || z.Tag == "NabelAnimaAntiWarning"))
                    .ToArray())
                {
                    RemoveZone(zone);
                }
            }
        }
    }
}
