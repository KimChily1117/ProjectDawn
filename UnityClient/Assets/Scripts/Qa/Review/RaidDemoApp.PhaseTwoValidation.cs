using System;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Opt-in QA input driver: no HP edits, forced pattern selection or invulnerability.
        readonly bool phaseTwoValidation = Array.IndexOf(Environment.GetCommandLineArgs(), "--phase-two-validation") >= 0;

        PlayerCommand PhaseTwoValidationCommand()
        {
            int id = net.LocalPlayerId;
            var p = sim.Players[id];
            var cmd = RaidShowcase.Command(sim, id);
            cmd.Skills = 0;
            cmd.Basic = false;
            cmd.Dash = false;
            cmd.Jump = false;

            if (sim.Mode != EncounterMode.Fighting || p.Hp <= 0)
            {
                return cmd;
            }

            bool flight = sim.Zones.Any(z => z.Tag == DawnPatternRules.Flight && z.Age >= 0);
            bool danger = false, groundSoon = false;

            foreach (var z in sim.Zones)
            {
                if (z.FromPlayer || z.RoomId != p.RoomId || z.Age < 0 || z.Age > z.Telegraph + z.ActiveTime)
                {
                    continue;
                }

                float remaining = z.Telegraph - z.Age;

                if (z.GroundOnly && remaining < .7f)
                {
                    groundSoon = true;
                }

                if (z.GroundOnly && z.Age >= z.Telegraph * .85f && remaining > .01f)
                {
                    cmd.Jump |= p.JumpHeight <= .001f && p.Invulnerable <= 0;
                }

                if (!z.GroundOnly
                    && z.Tag != DawnPatternRules.Flight
                    && RaidSimulation.Intersects(z, p.Position, RaidSimulation.PlayerHurtboxHalfSize))
                {
                    danger = true;
                }
            }

            // After the ordinary HP transition, observe repeated phase-two attacks without rushing the kill.
            if (!danger && !groundSoon && !flight && p.AttackTime <= 0 && p.JumpHeight <= 0 && p.RoomId == sim.BossRoomId)
            {
                if (p.Job == CharacterJob.Muse)
                {
                    var skills = p.Hp < 85
                        ? new[] { SkillId.MuseNightDream, SkillId.MuseLovelyTempo, SkillId.MuseCultureShock }
                        : new[] { SkillId.MuseLovelyTempo, SkillId.MuseNightDream, SkillId.MuseCultureShock };

                    foreach (var skill in skills)
                    {
                        if (p.Cooldowns[(int)skill] <= 0 && p.Mp >= SkillBook.Get(skill).Mp)
                        {
                            cmd.Skills = PlayerCommand.Bit(skill);
                            break;
                        }
                    }
                }
                else if (sim.Boss.Phase == 1)
                {
                    int facing = p.Position.x < sim.Boss.Position.x ? 1 : -1;
                    Vector2 goal = sim.Boss.Position - new Vector2(facing * 1.5f, 0), delta = goal - p.Position;
                    cmd.Move = delta.magnitude > .2f ? delta.normalized : Vector2.zero;

                    if (Mathf.Abs(delta.x) < .55f && Mathf.Abs(delta.y) < .5f)
                    {
                        cmd.Move = new Vector2(facing, 0);

                        if (p.Facing == facing)
                        {
                            cmd.Basic = true;

                            if (p.OverkillTime > 0 && p.OverkillAge > 1.2f)
                            {
                                cmd.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
                            }
                            else
                            {
                                foreach (var skill in new[]
                                {
                                    SkillId.Destruction,
                                    SkillId.BloodRiven,
                                    SkillId.BloodSword,
                                    SkillId.BloodBoom,
                                    SkillId.GoreCross,
                                    SkillId.Rage,
                                    SkillId.BloodSnatch,
                                    SkillId.OutrageBreak
                                })
                                {
                                    if (p.Cooldowns[(int)skill] <= 0 && p.Mp >= SkillBook.Get(skill).Mp)
                                    {
                                        cmd.Skills = PlayerCommand.Bit(skill);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return EvadeCharge(RoomAutoCommand(cmd));
        }
    }
}
