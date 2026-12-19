using System;
using System.Runtime.CompilerServices;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;
using Source = DnfRaidDemo.AssimilateSource;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        // The regular demo uses the learned level-115 form. Pre-awakening fixtures can select the original spell.
        public bool RestoredPreAssimilateProfile;
    }

    public static partial class SkillBook
    {
        static class AssimilateCache
        {
            internal static readonly ConditionalWeakTable<SkillDef, SkillDef> Variants =
                new ConditionalWeakTable<SkillDef, SkillDef>();
        }

        internal static SkillDef AssimilateFor(PlayerState player, SkillDef timed)
        {
            if (player.RestoredPreAssimilateProfile || timed.OwnerJob != CharacterJob.FemaleElementalist ||
                (timed.SourceListIndex != 26 && timed.SourceListIndex != 57))
            {
                return timed;
            }

            return AssimilateCache.Variants.GetValue(timed, BuildAssimilate);
        }

        static SkillDef BuildAssimilate(SkillDef timed)
        {
            const float x = RaidPcSkills.HitScale / RaidPcSkills.PxX, y = RaidPcSkills.HitScale / RaidPcSkills.PxY;
            var def = timed.Copy();
            var original = timed.Hits[0];

            if (timed.SourceListIndex == 26)
            {
                def.AssimilateMode = 1;
                def.ContactLimit = 0;
                def.ContactInterval = 0;
                def.SourceElementMask = (1 << RaidElementRules.Dark) | (1 << RaidElementRules.Light);
                var first = new HitSpec
                {
                    Delay = def.ReleaseAt + Source.FirstMs * .001f,
                    Active = Source.PeriodMs * .001f,
                    Recovery = Source.Pulses * Source.PeriodMs * .001f,
                    Offset = original.Offset,
                    Half = new V(Source.FirstHalfX * x, Source.PulseHalfY * y),
                    Damage = original.Damage * Source.PulseRate,
                    Reaction = HitReaction.Damage,
                    Lift = Source.PulseLift,
                    Push = Source.PulsePush
                };
                var pulses = first.Copy();
                pulses.Delay += Source.PeriodMs * .001f;
                pulses.Repeat = Source.Pulses - 1;
                pulses.Interval = Source.PeriodMs * .001f;
                pulses.Recovery = 0;
                pulses.Half = new V(Source.PulseHalfX * x, Source.PulseHalfY * y);
                var explosion = new HitSpec
                {
                    Delay = first.Delay + Source.Pulses * Source.PeriodMs * .001f,
                    Active = Source.EndActiveMs * .001f,
                    Recovery = .12f,
                    Offset = original.Offset,
                    Half = new V(Source.EndHalfX * x, Source.EndHalfY * y),
                    Damage = original.Damage * Source.EndRate,
                    Reaction = HitReaction.Down,
                    Push = Source.EndPush,
                    Lift = Source.EndLift
                };
                def.Hits = new[] { first, pulses, explosion };
            }
            else
            {
                def.AssimilateMode = 2;
                def.SourceElementMask = (1 << RaidElementRules.Fire) | (1 << RaidElementRules.Water);
                var probe = new HitSpec
                {
                    Delay = def.ReleaseAt + Source.FreezeOpenMs * .001f,
                    Active = (Source.FreezeCloseMs - Source.FreezeOpenMs) * .001f,
                    Offset = original.Offset,
                    Half = new V(Source.FreezeHalfX * x, Source.FreezeHalfY * y),
                    Recovery = .92f,
                    Reaction = HitReaction.None
                };
                var burn = original.Copy();
                burn.Delay = def.ReleaseAt + Source.BurnMs * .001f;
                burn.Recovery = Math.Max(0f, 1.04f - burn.Active);
                burn.Lift = original.Lift * Source.LaunchPercent / 100f;
                burn.Offset = V.zero;
                def.Hits = new[] { probe, burn };
            }

            return def;
        }

        internal static HitSpec? AssimilateHit(SkillDef def, int index)
        {
            if (index < 0)
            {
                return null;
            }

            foreach (var h in def.Hits)
            {
                if (index < h.Repeat)
                {
                    return h;
                }

                index -= h.Repeat;
            }

            return null;
        }

        internal static HitSpec? AssimilateZoneHit(AttackZone z)
        {
            return AssimilateHit(AssimilateCache.Variants.GetValue(Get((SkillId)z.Skill), BuildAssimilate), z.HitIndex);
        }
    }

    public partial class RaidSimulation
    {
        void BeginAssimilateFlame(PlayerState p, SkillDef def, float multiplier, float range)
        {
            var h = def.Hits[0];
            var offset = new V(h.Offset.x * p.Facing, h.Offset.y);
            AddZone(new AttackZone
            {
                RestoredAssimilate = 2,
                RestoredAssimilatePower = def.Hits[1].Damage * multiplier,
                SourceAction = p.ActionSequence,
                Skill = (int)def.Id,
                OwnerId = p.Id,
                RoomId = p.RoomId,
                FromPlayer = true,
                Facing = p.Facing,
                Offset = offset,
                Center = p.Position + offset,
                HalfSize = h.Half * range,
                Shape = h.Shape,
                PlaybackRate = p.ActionRate,
                Tag = def.Name,
                Age = -h.Delay,
                ActiveTime = h.Active,
                Recovery = h.Recovery
            });
        }

        bool ConsumeAssimilateProbe(AttackZone zone)
        {
            if (zone.RestoredAssimilate != 2)
            {
                return false;
            }

            void Hold(int target, NabelObjective? mob)
            {
                if (HasHit(zone, target))
                {
                    return;
                }

                MarkHit(zone, target);

                if (mob != null && MobFreezable(mob))
                {
                    bool fresh = !MobFrozen(mob);
                    mob.FrozenUntilTick = Math.Max(mob.FrozenUntilTick, TickIndex + RaidSetEffects.Ticks(Source.HoldMs));

                    if (mob.State == 1 || mob.State == 2)
                    {
                        mob.State = 0;
                        mob.StateStartTick = TickIndex;
                    }

                    if (fresh)
                    {
                        var ev = Emit2("StatusFreeze", mob.Position, mob.Id, zone.OwnerId);
                        ev.SourceId = zone.OwnerId;
                        ev.Skill = zone.Skill;
                        ev.RoomId = zone.RoomId;
                    }
                }

                var burn = zone.Clone();
                burn.Damage = zone.RestoredAssimilatePower;
                burn.RestoredAssimilatePower = 0;
                burn.RestoredAssimilate = 3;
                burn.HitIndex = 1;
                burn.TargetId = target;
                burn.RestoredGate = true;
                burn.Offset = V.zero;
                burn.Age = zone.Age + (Source.FreezeOpenMs - Source.BurnMs) * .001f;
                var strike = SkillBook.AssimilateZoneHit(burn)!;
                burn.ActiveTime = strike.Active;
                burn.Recovery = strike.Recovery;

                if (LocateGate(burn))
                {
                    AddZone(burn);
                }
            }

            if (!NabelCorridor && zone.RoomId == BossRoomId && Boss.Hp > 0 && !BossUntargetable &&
                Boss.TransitionTime <= 0 && Intersects(zone, CurrentBossHurtCentre, CurrentBossHurtboxHalfSize))
            {
                Hold(-1, null);
            }

            if (NabelCorridor)
            {
                foreach (var o in NabelObjectives)
                {
                    if (o.Active && o.Hp > 0 && o.Kind == NabelObjectiveKind.CorridorMob && o.RoomId == zone.RoomId &&
                                    Intersects(zone, o.Position, NabelMobHalf(o.Variant)))
                    {
                        Hold(-1000 - o.Id, o);
                    }
                }
            }

            return true;
        }
    }
}
