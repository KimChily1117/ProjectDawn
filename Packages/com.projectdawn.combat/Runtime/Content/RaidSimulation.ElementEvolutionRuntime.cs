#nullable disable
using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        static bool ElementChangesFootprint(int n, int choice) => n == 55 || n == 58 || n == 59 || n == 111 || n == 307 ||
            (n == 113 || n == 34 || n == 27) && choice == 2;

        static int RuneElement(int skill)
        {
            switch (skill)
            {
                case 27:
                case 57:
                    return RaidElementRules.Fire;
                case 31:
                case 55:
                    return RaidElementRules.Light;
                case 56:
                case 59:
                    return RaidElementRules.Water;
                case 26:
                case 58:
                    return RaidElementRules.Dark;
                default:
                    return -1;
            }
        }

        void FinishElementEvolutionCast(PlayerState player, SkillDef def)
        {
            int choice = RaidVpEffects.Choice(player, def.Id);

            if (def.SourceListIndex == 27 && choice == 1)
            {
                player.Invulnerable = Math.Max(1f, player.Invulnerable);
            }

            if (def.SourceListIndex == 111 && choice == 2)
            {
                player.ElementVeilUntil = TickIndex + SourceBuffTicks(def.ReleaseAt / player.ActionRate + 15f);
            }

            int element = RuneElement(def.SourceListIndex);

            if (element < 0)
            {
                return;
            }

            int mask = 1 << element;
            // Growth stages 2..4 accept runes. The final stage lasts 1100 ms before the 200 ms explosion startup.
            var crystal = Zones.Find(z => z.FromPlayer && z.ElementEvolution == 2 && z.Skill >= SkillBook.LegacySkillCount &&
                z.OwnerId == player.Id && z.RoomId == player.RoomId && SkillBook.Get((SkillId)z.Skill).SourceListIndex == 307 &&
                z.Age >= -3.25f && z.Age < -1.30f && (z.ElementRuneMask & mask) == 0);

            if (crystal == null)
            {
                return;
            }

            crystal.ElementRuneMask |= mask;
            crystal.Damage += SkillBook.ElementDamageSum(def) * CastDamageMultiplier(player, def.Id, def, RaidVpEffects.Of(player, def.Id));

            foreach (var z in Zones.ToArray())
            {
                if (SameSpell(z, player, (int)def.Id))
                {
                    RemoveZone(z);
                }
            }

            if (def.SourceListIndex == 55 || def.SourceListIndex == 59)
            {
                player.ActionDuration = Math.Min(player.ActionDuration, def.ReleaseAt + .32f);
                player.AttackTime = Math.Min(player.AttackTime, player.ActionDuration / player.ActionRate);
            }
        }

        bool TryDetonateElement(PlayerState p, SkillDef d, float[] pending)
        {
            if (d.SourceListIndex != 111 && d.SourceListIndex != 307 || RaidVpEffects.Choice(p, d.Id) != 1)
            {
                return false;
            }

            bool crystal = d.SourceListIndex == 307;
            int last = crystal ? 0 : 1;
            var blast = Zones.Find(z => z.FromPlayer && z.OwnerId == p.Id && z.RoomId == p.RoomId && z.Skill == (int)d.Id &&
                z.ElementEvolution == 1 && z.HitIndex == last && z.Age < 0 && z.Age >= -(d.Hits[last].Delay - d.ReleaseAt));

            if (blast == null)
            {
                return false;
            }

            if (!crystal)
            {
                foreach (var field in Zones.ToArray())
                {
                    if (field != blast && field.OwnerId == p.Id && field.Skill == blast.Skill &&
                            field.SourceAction == blast.SourceAction && field.RoomId == blast.RoomId)
                    {
                        RemoveZone(field);
                    }
                }
            }

            blast.Age = Math.Max(blast.Age, crystal ? -.20f : -.32f);
            pending[(int)d.Id] = 0;
            return true;
        }

        static bool ElementChainSpell(int n) => n == 27 || n == 55 || n == 58 || n == 59;

        bool TryElementChain(PlayerState p, float[] pending, V move, int facingBeforeInput)
        {
            if (p.Job != CharacterJob.FemaleElementalist || p.AttackTime <= 0 ||
                SkillBook.Get(p.ActiveSkill).SourceListIndex != 113 || RaidVpEffects.Choice(p, p.ActiveSkill) != 1)
            {
                return false;
            }

            var quake = Zones.Find(z => SameSpell(z, p, (int)p.ActiveSkill));

            if (quake == null || p.ActionElapsed < SkillBook.For(p, p.ActiveSkill).ReleaseAt)
            {
                return false;
            }

            foreach (var src in SkillBook.All)
            {
                if (src.OwnerJob != p.Job || !ElementChainSpell(src.SourceListIndex))
                {
                    continue;
                }

                int id = (int)src.Id;

                if (pending[id] <= 0 || pending[id] < Elapsed)
                {
                    continue;
                }

                var d = SkillBook.For(p, src.Id);
                var vp = RaidVpEffects.Of(p, src.Id);

                if (!VpCanCast(p, id, vp) || p.Mp < RaidPieceEffects.MpCost(p, d.Mp))
                {
                    continue;
                }

                pending[id] = 0;
                PieceSpendMp(p, d);
                VpSpendCooldown(p, id, vp, d.Cooldown * RaidSetEffects.SkillCooldownRate(p, d));
                var choice = RaidVpEffects.Choice(p, d.Id);
                float power = CastDamageMultiplier(p, src.Id, d, vp);
                float range = MuseRules.RangeMultiplier(p, TickIndex) * vp.Range * SetRange(p);
                int hit = 0;

                foreach (var h in d.Hits)
                {
                    for (int j = 0; j < Math.Max(1, h.Repeat); j++)
                    {
                        float delay = Math.Max(0, h.Delay - d.ReleaseAt) + j * h.Interval;

                        if (d.SourceListIndex == 55 && choice != 2)
                        {
                            delay = ElementalistEngineSource.ThunderStrikeLeadMs * .001f +
                            (choice == 1 ? .5f : 0f) + hit * ThunderShotInterval(d);
                        }

                        AddZone(new AttackZone
                        {
                            FromPlayer = true,
                            Skill = id,
                            HitIndex = hit++,
                            OwnerId = p.Id,
                            RoomId = p.RoomId,
                            SourceAction = p.ActionSequence,
                            ElementEvolution = choice,
                            Center = quake.Center,
                            Offset = new V(h.Offset.x * p.Facing, h.Offset.y),
                            HalfSize = h.Half * range,
                            Shape = h.Shape,
                            Radius = h.Radius * range,
                            Damage = power * h.Damage,
                            ActiveTime = h.Active,
                            Recovery = h.Recovery,
                            PlaybackRate = p.ActionRate,
                            Age = -delay,
                            Facing = p.Facing,
                            RestoredElementPotential = !p.RestoredElementPotentialOff && SkillBook.HasUpperElementOption(d),
                            RestoredThunderStrike = d.LearnedThunderStrike,
                            BoxEntry = -1,
                            Tag = d.Name
                        });
                    }
                }

                ElementOnCast(p, src.Id);

                if (src.SourceListIndex == 27 && choice == 1)
                {
                    p.Invulnerable = Math.Max(1f, p.Invulnerable);
                }

                Emit("Skill", quake.Center, id, p.Id);
                return true;
            }

            return false;
        }

        bool ElementEvolutionSensor(AttackZone z, int skill)
        {
            if (z.HitIndex != 0 || !(skill == 58 && z.ElementEvolution == 2 || skill == 111 && z.ElementEvolution == 1))
            {
                return false;
            }

            foreach (var mob in NabelObjectives)
            {
                if (!mob.Active || mob.Hp <= 0 || mob.RoomId != z.RoomId || mob.Kind != NabelObjectiveKind.CorridorMob ||
                    NabelMobElite(mob.Variant) || !Intersects(z, mob.Position, NabelMobHalf(mob.Variant)))
                {
                    continue;
                }

                mob.RestoredLateDarkHoldUntil = Math.Max(mob.RestoredLateDarkHoldUntil, TickIndex + 2);

                if (skill == 111)
                {
                    mob.RestoredIceSlowUntil = Math.Max(mob.RestoredIceSlowUntil, TickIndex + 2);
                }
            }

            if (z.Age >= z.ActiveTime)
            {
                RemoveZone(z);
            }

            return true;
        }

        float ElementVeilProtection(PlayerState p)
        {
            foreach (var z in Zones)
            {
                if (z.ElementEvolution != 2 || z.OwnerId != p.Id || z.RoomId != p.RoomId || z.Skill < SkillBook.LegacySkillCount ||
                   SkillBook.Get((SkillId)z.Skill).SourceListIndex != 111 || z.HitIndex != 0 || z.Age < 0 || z.Age >= 2f)
                {
                    continue;
                }

                if (Intersects(z, p.Position, V.zero))
                {
                    return .4f;
                }
            }

            return 1f;
        }

        void ApplyGateElementDose(AttackZone z, NabelObjective mob, float dealt)
        {
            if (z.ElementEvolution != 1 || z.Skill < SkillBook.LegacySkillCount || SkillBook.Get((SkillId)z.Skill).SourceListIndex != 34)
            {
                return;
            }

            int mask = GateElementMask(z);
            bool burn = mask == 1 << RaidElementRules.Fire;

            if (!burn && mask != 1 << RaidElementRules.Light)
            {
                return;
            }

            ref var doses = ref (mob == null ? ref Boss.RestoredLateNenDoses : ref mob.RestoredLateNenDoses);
            // thegate.skl [damage group] vp1 [sub attack] vp_burn and vp_light are both 0.0023 of the fused attack.
            var dose = new NenShockDose
            {
                Owner = z.OwnerId,
                Skill = z.Skill,
                Action = z.SourceAction,
                Hit = z.HitIndex,
                Next = TickIndex + RaidSetEffects.Ticks(500),
                Until = TickIndex + RaidSetEffects.Ticks(5000),
                Tenth = dealt * .0023f * .1f,
                Phase = mob == null ? Boss.Phase : 0,
                Room = z.RoomId,
                PeriodicBurn = burn
            };
            var next = new NenShockDose[doses.Length + 1];
            Array.Copy(doses, next, doses.Length);
            next[doses.Length] = dose;
            doses = next;
        }

        void ApplyElementEvolutionContact(AttackZone z, NabelObjective mob, int index)
        {
            if (NabelMobElite(mob.Variant))
            {
                return;
            }

            int until = TickIndex + SourceBuffTicks(3f);

            if (index == 27 && z.ElementEvolution == 2)
            {
                var delta = z.Center - mob.Position;

                if (delta.sqrMagnitude > 0)
                {
                    mob.Position += delta.normalized * Math.Min(delta.magnitude, 150f * ElementPixelX * .18f);
                }
            }
            else if (index == 59 && z.ElementEvolution == 2 && z.HitIndex == 0 && MobFreezable(mob))
            {
                mob.FrozenUntilTick = Math.Max(mob.FrozenUntilTick, until);

                if (mob.State == 1 || mob.State == 2)
                {
                    mob.State = 0;
                    mob.StateStartTick = TickIndex;
                }
            }
            else if (index == 58 && z.ElementEvolution == 1 && z.HitIndex == 15)
            {
                mob.ElementBlindUntil = mob.RestoredIceSlowUntil = TickIndex + SourceBuffTicks(5f);
            }
            else if (index == 34 && z.ElementEvolution == 1)
            {
                mob.RestoredLateDarkHoldUntil = Math.Max(mob.RestoredLateDarkHoldUntil, until);
                int mask = GateElementMask(z);

                if (mask == (1 << RaidElementRules.Water))
                {
                    mob.RestoredIceSlowUntil = Math.Max(mob.RestoredIceSlowUntil, until);
                }
                else if (mask == (1 << RaidElementRules.Dark))
                {
                    mob.ElementBlindUntil = Math.Max(mob.ElementBlindUntil, until);
                }
                else if (mask == (1 << RaidElementRules.Fire))
                {
                    mob.ElementBurnUntil = TickIndex + SourceBuffTicks(5f);
                }
                else if (mask == (1 << RaidElementRules.Light))
                {
                    mob.ElementShockUntil = TickIndex + SourceBuffTicks(5f);
                }
            }
        }
    }
}
