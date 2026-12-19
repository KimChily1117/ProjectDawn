using System;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Opt-in local recording driver. Only ordinary input is sent; never change combat state.
        int impactStage = -1;
        bool impactObserved;
        readonly bool skillSyncValidation = Array.IndexOf(Environment.GetCommandLineArgs(), "--skill-sync-validation") >= 0;
        static readonly SkillId[] syncSkills ={SkillId.Basic,SkillId.GoreCross,SkillId.BloodSword,
            SkillId.RagingFury,SkillId.Bloodlust,SkillId.BloodyRave,SkillId.Rage,SkillId.OutrageBreak,SkillId.BrutalCrusher,
            SkillId.BloodBoom,SkillId.BloodSnatch,SkillId.ExtremeOverkill,SkillId.CruelEngage,SkillId.BloodScratch,
            SkillId.FatalBlood,SkillId.RampantMadness,SkillId.BloodRiven,SkillId.Destruction};
        static readonly SkillId[] impactSkills ={SkillId.Frenzy,SkillId.BloodBoom,SkillId.Rage,
            SkillId.BloodSnatch,SkillId.GoreCross,SkillId.ExtremeOverkill,SkillId.BloodSword,
            SkillId.BloodRiven,SkillId.BloodyRave};

        PlayerCommand ImpactShowcaseCommand()
        {
            int id = net.LocalPlayerId;
            var p = sim.Players[id];
            var command = RaidShowcase.Command(sim, id);
            command.Skills = 0;
            command.Basic = false;

            if (sim.Mode != EncounterMode.Fighting || p.Hp <= 0)
            {
                return command;
            }

            int stage = Mathf.Max(0, Mathf.FloorToInt((sim.Elapsed - 6) / (skillSyncValidation ? 8 : 6)));

            if (stage != impactStage)
            {
                impactStage = stage;
                impactObserved = false;
            }

            int dealer = 0;

            for (int i = 0; i < id; i++)
            {
                if (sim.Players[i].Job == CharacterJob.Berserker)
                {
                    dealer++;
                }
            }

            SkillId[][] overlaps ={new[]{SkillId.Frenzy,SkillId.Frenzy,SkillId.Frenzy},
                new[]{SkillId.BloodBoom,SkillId.Rage,SkillId.GoreCross},
                new[]{SkillId.ExtremeOverkill,SkillId.BloodSnatch,SkillId.GoreCross},
                new[]{SkillId.Rage,SkillId.BloodBoom,SkillId.GoreCross},
                new[]{SkillId.BloodSnatch,SkillId.ExtremeOverkill,SkillId.GoreCross}};
            var desired = skillSyncValidation
                ? syncSkills[(stage * 3 + dealer) % syncSkills.Length]
                : overlaps[Mathf.Min(stage, overlaps.Length - 1)][dealer % 3];
            bool danger = false;

            foreach (var z in sim.Zones)
            {
                if (z.FromPlayer || z.RoomId != p.RoomId || z.Age < 0 || z.Age > z.Telegraph + z.ActiveTime)
                {
                    continue;
                }

                if (z.GroundOnly && z.Telegraph - z.Age < .3f && z.Telegraph - z.Age > 0)
                {
                    command.Jump |= p.JumpHeight <= .001f;
                }

                if (z.Telegraph - z.Age < .45f && RaidSimulation.Intersects(z, p.Position, RaidSimulation.PlayerHurtboxHalfSize))
                {
                    danger = true;
                }
            }

            if (p.Invulnerable > 0)
            {
                command.Jump = command.Dash = false;
            }

            if (p.Job == CharacterJob.Muse)
            {
                if (!danger && p.AttackTime <= 0 && p.JumpHeight <= 0)
                {
                    foreach (var skill in new[] { SkillId.MuseLovelyTempo, SkillId.MuseNightDream, SkillId.MuseCultureShock })
                    {
                        if (p.Cooldowns[(int)skill] <= 0 && p.Mp >= SkillBook.Get(skill).Mp)
                        {
                            command.Skills = PlayerCommand.Bit(skill);
                            break;
                        }
                    }
                }

                command.Basic = false;
                return EvadeCharge(RoomAutoCommand(command));
            }

            if (p.ActiveSkill == desired && p.ActionDuration > 0 && (desired != SkillId.ExtremeOverkill || p.ActionOverkillFinish))
            {
                impactObserved = true;
            }

            if (!danger && p.RoomId == sim.BossRoomId)
            {
                float distance = desired == SkillId.ExtremeOverkill ? SkillBook.OverkillImpactForward : 1.6f;
                int side = sim.Boss.Position.x >= 0 ? 1 : -1;
                var goal = sim.Boss.Position - new Vector2(side * distance, 0);
                var delta = goal - p.Position;
                command.Move = delta.magnitude > .22f ? delta.normalized : Vector2.zero;

                if (p.AttackTime > 0)
                {
                    command.Move = Vector2.zero;
                }

                bool positioned = Mathf.Abs(delta.x) < .55f && Mathf.Abs(delta.y) < .7f;

                if (positioned && p.AttackTime <= 0 && p.JumpHeight <= 0 && !command.Jump)
                {
                    // Movement sets facing before skill dispatch in the authoritative tick.
                    // Do not send a backwards position correction together with the attack.
                    command.Move = new Vector2(side, 0);

                    if (p.Facing != side)
                    {
                        command.Move = new Vector2(side, 0);
                    }
                    else if (desired == SkillId.Basic)
                    {
                        command.Basic = true;
                    }
                    else if (sim.Elapsed >= 6
                        && !impactObserved
                        && p.Mp >= SkillBook.Get(desired).Mp
                        && (p.Cooldowns[(int)desired] <= 0 || desired == SkillId.ExtremeOverkill && p.OverkillTime > 0))
                    {
                        if (desired != SkillId.ExtremeOverkill || p.OverkillTime <= 0 || p.OverkillAge > 1.2f)
                        {
                            command.Skills = PlayerCommand.Bit(desired);
                        }
                    }
                }
            }

            return EvadeCharge(RoomAutoCommand(command));
        }
    }
}
