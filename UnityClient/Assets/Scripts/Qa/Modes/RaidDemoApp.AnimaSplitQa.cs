using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Test driver only: choose normal movement/Tab/healing inputs from announced hazards.
        // No HP, cooldown, objective, RNG or server state is changed by this choreography.
        PlayerCommand AnimaSplitQaCommand(PlayerState p, PlayerCommand c)
        {
            c.Run = true;
            var goal = NabelQaCoopGoal(p, Vector2.zero);

            // 2026-11-20 round 2 (solo run: the bot dodged the preparation lines and never held a target_floor 500 ms -> attack_8_0 failed at
            //  8850 ms): during the preparation walk straight onto the pad and stand on it (the lines hurt only at their end frames)
            if (sim.NabelMechanicPulse == -1)
            {
                NabelObjective pad = null;

                for (int i = 0; i < sim.NabelObjectives.Count; i++)
                {
                    var o = sim.NabelObjectives[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.AnimaSplitPickup)
                    {
                        pad = o;
                        break;
                    }
                }

                if (pad != null)
                {
                    var d = (Vector2)pad.Position - (Vector2)p.Position;
                    c.Move = d.magnitude > .12f ? d.normalized : Vector2.zero;
                    c.Run = d.magnitude > .6f;
                    return c;
                }
            }

            // Antimatter's 1.5-second zero-damage aiming lane is a real warning. Ignoring it
            // until the fast projectile appeared repeatedly killed the farthest party member.
            var hazards = sim.Zones.Where(z => z.RoomId == p.RoomId
                && !z.FromPlayer
                && (z.Damage > 0 || z.Tag == "NabelAnimaAntiWarning")
                && z.Age >= 0
                && z.Age < z.Telegraph + z.ActiveTime)
                .ToArray();
            bool canGuard = p.Guard.Charges > 0
                && p.StunTime <= 0
                && p.JumpHeight <= .01f
                && sim.TickIndex >= p.Guard.ActiveUntil
                && sim.TickIndex - nabelQaGuardAt > 20;
            var ownedSpheres = sim.NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere && o.OwnerId == p.Id)
                .Select(o => o.Id)
                .ToArray();
            var purple = hazards.Where(z => z.Tag == "NabelAnimaSplitLanding"
                && ownedSpheres.Contains(z.SourceAction)
                && z.GuardCue == 2
                && z.Telegraph - z.Age > 0
                && z.Telegraph - z.Age < .9f)
             .OrderBy(z => ((Vector2)z.Center - (Vector2)p.Position).sqrMagnitude).ThenBy(z => z.Telegraph - z.Age).FirstOrDefault();

            if (purple != null && canGuard)
            {
                goal = purple.Center;
            }

            foreach (var z in hazards)
            {
                float left = z.Telegraph - z.Age;
                // Red landings are hazards to avoid, not an opportunity to spend guard charges.
                // Preserve the normal dodge/path scoring below; guard only purple cues.
                // During this mechanic bots spend guard only on their own purple landing.
                // Guarding a crossing slash can accidentally parry a red ball as well and
                // send it along the ordinary-reflection diagonal instead of its landing arc.
                bool redOverlap = hazards.Any(red => red.Tag == "NabelAnimaSplitLanding" && red.GuardCue == 1 &&
                 red.Telegraph - red.Age < .2f && RaidSimulation.Intersects(red, p.Position, RaidSimulation.PlayerHurtboxHalfSize));

                if (canGuard
                    && z == purple
                    && !redOverlap
                    && left < .13f
                    && left > .025f
                    && RaidSimulation.Intersects(z, p.Position, RaidSimulation.PlayerHurtboxHalfSize))
                {
                    c.Guard = true;
                    nabelQaGuardAt = sim.TickIndex;
                    c.Move = Vector2.zero;
                    return c;
                }
            }

            // Evaluate announced landing times instead of standing on each ordinary cube.
            // Standing can reflect a cube incidentally during a slash guard; moving avoids that overlap.
            float speed = RaidActionTempo.RunSpeed * p.MoveSpeedScale * MuseRules.SpeedMultiplier(p, sim.TickIndex);
            float best = float.MaxValue;
            Vector2 selected = Vector2.zero;

            for (int option = 0; option < 33; option++)
            {
                float a = option * Mathf.PI / 16;
                Vector2 move = option == 32 ? Vector2.zero : new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 end = ClampAnimaQa((Vector2)p.Position + move * speed * .4f);
                float score = (end - goal).sqrMagnitude * (purple != null && canGuard ? 3f : .3f);

                foreach (var z in hazards)
                {
                    float left = z.Telegraph - z.Age;

                    if (left > .8f)
                    {
                        continue;
                    }

                    if (z == purple && canGuard)
                    {
                        continue;
                    }

                    float horizon = Mathf.Clamp(left + .025f, .04f, .8f);
                    Vector2 at = ClampAnimaQa((Vector2)p.Position + move * speed * horizon);
                    // Projectile centers are driven by the source objective, not AttackZone.Velocity.
                    // Predict that announced trajectory using a private zone copy; no simulation writes.
                    var predicted = z;

                    if (z.Tag == "NabelAnimaAntiProjectile")
                    {
                        var missile = sim.NabelObjectives.FirstOrDefault(o => o.Id == z.SourceAction
                            && o.Active
                            && o.Kind == NabelObjectiveKind.AnimaAntiMatter);

                        if (missile != null)
                        {
                            predicted = z.Clone();
                            float t = Mathf.Clamp01((sim.TickIndex + horizon * 60 - missile.StateStartTick) / RaidSimulation.AnimaAntiMoveTicks);
                            predicted.Center = missile.Anchor + (missile.Destination - missile.Anchor) * t;
                        }
                    }

                    if (RaidSimulation.Intersects(predicted, at, RaidSimulation.PlayerHurtboxHalfSize))
                    {
                        score += 1000 + z.Damage * 10;
                    }

                    if (z.Tag == "NabelAnimaSplitLanding")
                    {
                        // Landing warnings are floor ellipses; score the normalized clearance.
                        var d = at - (Vector2)z.Center;
                        float hx = z.HalfSize.x + .45f, hy = z.HalfSize.y + .3f;
                        float margin = 1 - Mathf.Sqrt(d.x * d.x / (hx * hx) + d.y * d.y / (hy * hy));

                        if (margin > 0)
                        {
                            score += margin * 20 * hx;
                        }
                    }
                }

                if (score < best)
                {
                    best = score;
                    selected = move;
                }
            }

            c.Move = selected;

            // If a damaging line or ordinary landing is about to connect and guard is
            // unavailable, use the normal limited dodge input and its real cooldown.
            if (p.Hp < p.MaxHp * .6f && !canGuard && p.Invulnerable <= 0 && p.Cooldowns[(int)SkillId.Dash] <= 0 &&
               hazards.Any(z => (z.Tag == "NabelAnimaSplitLine" || z.Tag == "NabelAnimaAntiProjectile" || z.Tag == "NabelAnimaSplitLanding" && z.GuardCue != 2) &&
                z.Telegraph - z.Age < .10f && z.Telegraph - z.Age > -.02f && RaidSimulation.Intersects(
                    z,
                    p.Position,
                    RaidSimulation.PlayerHurtboxHalfSize)))
            {
                c.Dash = true;
            }

            if (p.Job == CharacterJob.Muse
                && p.AttackTime <= 0
                && p.Cooldowns[(int)SkillId.MuseNightDream] <= 0
                && sim.Players.Any(other => other.Hp > 0 && other.Hp < other.MaxHp * .9f))
            {
                c.Skills = PlayerCommand.Bit(SkillId.MuseNightDream);
            }

            return c;
        }

        static Vector2 ClampAnimaQa(Vector2 p) => new Vector2(Mathf.Clamp(p.x, -8.6f, 8.6f), Mathf.Clamp(p.y, -2.7f, 2.7f));
    }
}
