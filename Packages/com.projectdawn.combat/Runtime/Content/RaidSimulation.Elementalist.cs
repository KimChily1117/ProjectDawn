#nullable enable
using System;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        static SkillDef? RepeatedContactSkill(AttackZone zone)
        {
            if (zone.RestoredAssimilate != 0
                || !zone.FromPlayer
                || zone.Skill < SkillBook.LegacySkillCount
                || zone.Skill >= SkillBook.Count)
            {
                return null;
            }

            var def = SkillBook.All[zone.Skill];
            return def.ContactLimit > 1 ? def : null;
        }

        void AdvanceElementalistAim(PlayerState player, RaidVector move)
        {
            if (player.Job != CharacterJob.FemaleElementalist || player.ActionDuration <= 0)
            {
                return;
            }

            var def = SkillBook.For(player, player.ActiveSkill);

            if (def == null || def.AssimilateMode == 2 || (def.SourceListIndex != 11 && def.SourceListIndex != 57))
            {
                return;
            }

            float frame = FixedStep * player.ActionRate;
            float castTimeLeft = def.ReleaseAt - (player.ActionElapsed - frame);

            if (castTimeLeft <= .000001f)
            {
                return;
            }

            foreach (var zone in Zones)
            {
                if (!zone.FromPlayer || zone.OwnerId != player.Id || zone.SourceAction != player.ActionSequence ||
                    zone.Skill != (int)def.Id || zone.Age >= 0f)
                {
                    continue;
                }

                if (def.SourceListIndex == 57)
                {
                    // Flame Strike's Korean description specifies a cursor during casting.
                    // The first four static fields are interpreted as speed, default distance and X/Y limits.
                    const float px = RaidPcSkills.HitScale / RaidPcSkills.PxX, py = RaidPcSkills.HitScale / RaidPcSkills.PxY;
                    float step = Math.Min(frame, castTimeLeft) * 600f;
                    var delta = zone.Center - player.Position;
                    delta.x = RaidMath.Clamp(delta.x + move.x * step * px, -250f * px, 250f * px);
                    delta.y = RaidMath.Clamp(delta.y + move.y * step * py, -125f * py, 125f * py);
                    zone.Center = player.Position + delta;
                }
                else
                {
                    // Magic Missile samples the directional input at release. Preserve
                    // its forward default when the player lets go before that point.
                    var dir = move.sqrMagnitude > .0001f ? move.normalized : new RaidVector(zone.Facing, 0f);
                    float speed = def.Hits[0].Velocity.x;
                    zone.Velocity = new RaidVector(dir.x * speed, dir.y * speed * RaidPcSkills.PxX / RaidPcSkills.PxY);
                    zone.Center = player.Position + new RaidVector(dir.x * def.Hits[0].Offset.x,
                        dir.y * def.Hits[0].Offset.x * RaidPcSkills.PxX / RaidPcSkills.PxY);
                }
            }
        }

        void CancelElementalistWindup(PlayerState player)
        {
            if (player.Job != CharacterJob.FemaleElementalist || player.ActionDuration <= 0f)
            {
                return;
            }

            var def = SkillBook.For(player, player.ActiveSkill);

            if (def == null || (def.SourceListIndex != 11 && def.SourceListIndex != 57) || player.ActionElapsed >= def.ReleaseAt)
            {
                return;
            }

            Zones.RemoveAll(z => z.FromPlayer
                && z.OwnerId == player.Id
                && z.SourceAction == player.ActionSequence
                && z.Skill == (int)def.Id);
        }
    }
}
