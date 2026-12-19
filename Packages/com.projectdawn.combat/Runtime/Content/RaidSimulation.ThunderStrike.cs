using System;
using System.Runtime.CompilerServices;
using ProjectDawn.Combat;
using Source = DnfRaidDemo.ThunderStrikeSource;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public bool RestoredElementPotentialOff;
        public bool RestoredThunderStrikeUnlearned;
    }

    public static partial class SkillBook
    {
        static class ThunderCache
        {
            internal static readonly ConditionalWeakTable<SkillDef, SkillDef[]> Casts =
                new ConditionalWeakTable<SkillDef, SkillDef[]>();
        }

        static SkillDef ElementSpellFor(PlayerState player, SkillDef timed)
        {
            if (timed.SourceListIndex == 15 && timed.OwnerJob == CharacterJob.FemaleElementalist)
            {
                return AirLanternFor(player, timed);
            }

            if (timed.SourceListIndex != 55 || timed.OwnerJob != CharacterJob.FemaleElementalist)
            {
                return ElementEvolutionFor(player, AssimilateFor(player, timed));
            }

            var variants = ThunderCache.Casts.GetValue(timed, ThunderForms);
            return ElementEvolutionFor(
                player,
                variants[(player.RestoredThunderStrikeUnlearned ? 0 : 1) | (player.RestoredElementPotentialOff ? 0 : 2)]);
        }

        static SkillDef[] ThunderForms(SkillDef timed)
        {
            var forms = new SkillDef[4];

            for (int i = 0; i < forms.Length; i++)
            {
                bool learned = (i & 1) != 0, potential = (i & 2) != 0;
                var cast = timed.Copy();
                cast.LearnedThunderStrike = learned;
                // The initial catalog can carry the reference-skill cooldown. Preserve any
                // legitimate Showtime multiplier while choosing the appropriate source cooldown.
                float ratio = timed.Cooldown / Get(timed.Id).Cooldown;
                cast.Cooldown = ratio * (learned ? Source.LearnedCooldownMs : Source.NormalCooldownMs) * .001f;
                cast.SourceElementMask = potential ? 15 : 1 << RaidElementRules.Light;
                cast.Hits = Array.ConvertAll(timed.Hits, h =>
                {
                    var copy = h.Copy();

                    if (learned)
                    {
                        copy.Damage *= Source.LearnedDamage;
                    }

                    // The separate hit and bolt ANIs outlast the 360 ms collision.
                    copy.Recovery = Math.Max(copy.Recovery, 1.08f - copy.Active);
                    return copy;
                });
                forms[i] = cast;
            }

            return forms;
        }
    }

    public partial class RaidSimulation
    {
        static float ThunderShotInterval(SkillDef def) =>
            (def.LearnedThunderStrike ? Source.LearnedIntervalMs : ElementalistEngineSource.ThunderIntervalMs) * .001f;

        static bool IsThunderZone(AttackZone zone)
        {
            if (!zone.FromPlayer || zone.Skill < SkillBook.LegacySkillCount || zone.Skill >= SkillBook.Count)
            {
                return false;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);
            return def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 55;
        }

        void PullPotentialThunder(AttackZone zone, float previous)
        {
            if (!zone.RestoredElementPotential || zone.RestoredThunderStrike || !NabelCorridor || !IsThunderZone(zone))
            {
                return;
            }

            // The original supplies a radius and contact window but no verified displacement curve.
            // Dawn uses constant-speed movement within that window, without moving bosses or elites.
            float elapsed = Math.Max(0, Math.Min(zone.ActiveTime, zone.Age) - Math.Max(0, previous));
            float maxStep = Source.PullRadiusPixels * elapsed / (Source.WindowMs * .001f);

            if (maxStep <= 0)
            {
                return;
            }

            foreach (var mob in NabelObjectives)
            {
                if (!mob.Active || mob.Hp <= 0 || mob.RoomId != zone.RoomId || mob.Kind != NabelObjectiveKind.CorridorMob ||
                    NabelMobElite(mob.Variant) || MobFrozen(mob))
                {
                    continue;
                }

                var d = zone.Center - mob.Position;
                var pixels = new V(d.x / ElementPixelX, d.y / ElementPixelY);
                float distance = pixels.magnitude;

                if (distance < .0001f || distance > Source.PullRadiusPixels)
                {
                    continue;
                }

                mob.Position += d * Math.Min(1f, maxStep / distance);
            }
        }

        void ApplyChargedThunderStun(AttackZone zone, NabelObjective mob)
        {
            if (zone.RestoredChargeFraction < .9999f || !IsThunderZone(zone) || NabelMobElite(mob.Variant))
            {
                return;
            }

            // 100% stun at maximum charge, 2053 ms from the rank 41 level table.
            mob.RestoredNenStunUntil = Math.Max(mob.RestoredNenStunUntil, TickIndex + RaidSetEffects.Ticks(Source.StunMs));

            if (mob.State == 1)
            {
                mob.State = 0;
                mob.StateStartTick = TickIndex;
            }
        }
    }
}
