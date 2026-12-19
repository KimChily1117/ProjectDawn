using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int RestoredLateJihadStage, RestoredLateSplitTarget;
        public bool RestoredLateJihadManual, RestoredLateJihadHeld, RestoredLateSplitMoved;
        public V RestoredLateJihadPoint, RestoredLateJihadOrigin;
        public float RestoredLateJihadExtra;
    }

    public partial class NabelObjective
    {
        public int RestoredLateDarkHoldUntil, RestoredLateImmolationUntil;
    }

    public partial class RaidSimulation
    {
        const float JihadCursorAt = .363f, JihadLockAt = .665f, ScaffoldHold = .9f;

        static bool LateDarkSkill(PlayerState p, int index) =>
            p.Job == CharacterJob.FemaleDarkTemplar && p.ActionDuration > 0 && SkillBook.Get(p.ActiveSkill).SourceListIndex == index;

        void BeginLateDarkCast(PlayerState p, SkillDef skill)
        {
            p.RestoredLateJihadStage = 0;
            p.RestoredLateSplitTarget = 0;
            p.RestoredLateSplitMoved = false;

            if (skill.SourceListIndex != 105 || RaidVpEffects.Choice(p, skill.Id) != 0)
            {
                return;
            }

            p.RestoredLateJihadStage = 1;
            p.RestoredLateJihadManual = false;
            p.RestoredLateJihadHeld = false;
            p.RestoredLateJihadExtra = 0;
            p.RestoredLateJihadOrigin = p.Position;
            p.RestoredLateJihadPoint = p.Position + new V(100 * SourceWorldX * p.Facing, 0);
        }

        void AdvanceLateDarkInput(PlayerState p, PlayerCommand cmd, V move, float[] pending)
        {
            if (p.Job != CharacterJob.FemaleDarkTemplar)
            {
                return;
            }

            if (LateDarkSkill(p, 70))
            {
                AdvanceDarkSplitChase(p);
            }

            if (!LateDarkSkill(p, 105) || p.RestoredLateJihadStage != 1)
            {
                return;
            }

            var def = SkillBook.Get(p.ActiveSkill);
            var strike = Zones.Find(z => z.OwnerId == p.Id && z.FromPlayer && z.RoomId == p.RoomId &&
                z.SourceAction == p.ActionSequence && z.Skill == (int)def.Id && z.HitIndex == 0);

            if (strike == null)
            {
                p.RestoredLateJihadStage = 0;
                return;
            }

            float dt = FixedStep * p.ActionRate;
            bool held = cmd != null && cmd.SkillHold;
            bool pressed = cmd != null && cmd.Pressed(def.Id);

            if (held || move.sqrMagnitude > .0001f || pressed)
            {
                p.RestoredLateJihadManual = true;
            }

            if (p.ActionElapsed >= JihadCursorAt)
            {
                float aimTime = Math.Min(dt, Math.Max(0, p.ActionElapsed - JihadCursorAt));

                if (p.RestoredLateJihadManual)
                {
                    V direction = move.sqrMagnitude > 1 ? move.normalized : move;
                    var to = p.RestoredLateJihadPoint + new V(
                        direction.x * 500 * SourceWorldX * aimTime,
                        direction.y * 500 * SourceWorldY * aimTime);
                    p.RestoredLateJihadPoint = new V(RaidMath.Clamp(to.x, -7.5f, 7.5f), RaidMath.Clamp(to.y, -2.6f, 2.6f));
                }
                else
                {
                    // Unsteered playback follows the neutral recorded demonstration.
                    float x = Math.Min(241f, 100f + 500f * Math.Max(0, p.ActionElapsed - JihadCursorAt));
                    p.RestoredLateJihadPoint = p.RestoredLateJihadOrigin + new V(x * p.ActionFacing * SourceWorldX, 0);
                }

                strike.Center = p.RestoredLateJihadPoint;
                bool confirm = pressed || (p.RestoredLateJihadHeld && !held);
                float clock = p.ActionElapsed - p.RestoredLateJihadExtra;

                if (confirm || (!held && clock >= JihadLockAt))
                {
                    float shift = Math.Min(0, clock - JihadLockAt);
                    p.RestoredLateJihadExtra += shift;
                    p.ActionDuration += shift;
                    p.AttackTime = Math.Max(0, p.AttackTime + shift / p.ActionRate);
                    strike.Age -= shift;
                    p.RestoredLateJihadStage = 2;
                    pending[(int)def.Id] = 0;
                }
                else if (held && clock >= JihadLockAt)
                {
                    p.RestoredLateJihadExtra += dt;
                    p.ActionDuration += dt;
                    p.AttackTime += FixedStep;
                    strike.Age -= dt;
                }
            }

            p.RestoredLateJihadHeld = held;
        }

        void MarkLateDarkContact(AttackZone zone, int target)
        {
            if (!zone.FromPlayer || zone.Skill < SkillBook.LegacySkillCount || zone.Skill >= SkillBook.Count || zone.Damage <= 0)
            {
                return;
            }

            var d = SkillBook.Get((SkillId)zone.Skill);

            if (d.OwnerJob != CharacterJob.FemaleDarkTemplar)
            {
                return;
            }

            if (d.SourceListIndex == 71)
            {
                DarkCruelContact(zone, target, d);
                return;
            }

            if (d.SourceListIndex != 70 && d.SourceListIndex != 78)
            {
                return;
            }

            var mob = target <= -1000 ? NabelObjectives.Find(o => o.Id == -1000 - target && o.Active && o.Hp > 0 &&
                            o.RoomId == zone.RoomId && o.Kind == NabelObjectiveKind.CorridorMob) : null;

            if (d.SourceListIndex == 78)
            {
                var caster = Players.Find(q => q.Id == zone.OwnerId);
                int v = RaidVpEffects.Choice(caster, d.Id);

                if (mob != null && v == 1 && !NabelMobElite(mob.Variant))
                {
                    mob.Position += (zone.Center - mob.Position) * .45f;
                }

                if (mob != null && (zone.HitIndex < 3 || v == 2) && !NabelMobElite(mob.Variant))
                {
                    mob.RestoredLateImmolationUntil = Math.Max(mob.RestoredLateImmolationUntil, TickIndex + SourceBuffTicks(5f));
                }

                return;
            }

            if (zone.HitIndex != 0 || (mob == null && (target != -1 || NabelCorridor)))
            {
                return;
            }

            var p = Players.Find(q => q.Id == zone.OwnerId && q.Job == d.OwnerJob && q.RoomId == zone.RoomId &&
                            q.ActionSequence == zone.SourceAction && q.ActiveSkill == d.Id);

            if (p == null || p.RestoredLateSplitTarget != 0)
            {
                return;
            }

            p.RestoredLateSplitTarget = target;

            if (mob != null && !NabelMobElite(mob.Variant))
            {
                mob.RestoredLateDarkHoldUntil = Math.Max(mob.RestoredLateDarkHoldUntil,
                                TickIndex + SourceBuffTicks(Math.Max(
                                    0,
                                    SkillBook.For(
                                        p,
                                        d.Id).Hits[SkillBook.For(p, d.Id).Hits.Length - 1].Delay - p.ActionElapsed) / p.ActionRate));
            }
        }

        void AdvanceDarkSplitChase(PlayerState p)
        {
            if (p.RestoredLateSplitMoved)
            {
                return;
            }

            int target = p.RestoredLateSplitTarget;

            if (target == 0 && p.ActionElapsed < .54f)
            {
                return; // The first authored box is live through 540 ms.
            }

            if (target != 0 && p.ActionElapsed < (RaidVpEffects.Choice(p, p.ActiveSkill) == 1 ? .38f : .68f))
            {
                return;
            }

            var mob = target <= -1000
                ? NabelObjectives.Find(o => o.Id == -1000 - target && o.Active && o.Hp > 0 && o.RoomId == p.RoomId)
                : null;
            bool boss = target == -1
                && !NabelCorridor
                && Boss.Hp > 0
                && !BossUntargetable
                && Boss.TransitionTime <= 0
                && p.RoomId == BossRoomId;

            if (!boss && mob == null)
            {
                foreach (var z in Zones.ToArray())
                {
                    if (z.OwnerId == p.Id && z.FromPlayer && z.SourceAction == p.ActionSequence &&
                    z.Skill == (int)p.ActiveSkill && z.HitIndex > 0)
                    {
                        RemoveZone(z);
                    }
                }

                p.RestoredLateSplitTarget = 0;
                p.RestoredLateSplitMoved = true;
                p.ActionDuration = p.ActionElapsed;
                p.AttackTime = 0;
                return;
            }

            var at = mob != null ? mob.Position : CurrentBossHurtCentre;
            p.Position = ArenaMoveFor(p, p.Position, at);

            foreach (var z in Zones)
            {
                if (z.OwnerId == p.Id && z.FromPlayer && z.SourceAction == p.ActionSequence &&
                z.Skill == (int)p.ActiveSkill && z.HitIndex > 0)
                {
                    z.Center = p.Position + z.Offset;
                }
            }

            p.RestoredLateSplitMoved = true;
        }

        static bool DarkSplitInvulnerable(PlayerState p) => LateDarkSkill(p, 70) && p.ActionElapsed < p.ActionDuration &&
            (RaidVpEffects.Choice(p, p.ActiveSkill) == 2 || RaidVpEffects.Choice(p, p.ActiveSkill) == 0 &&
            p.RestoredLateSplitTarget != 0 && p.ActionElapsed >= .38f);

        void ArmLateScaffold(AttackZone search, int target)
        {
            var bind = Zones.Find(z => z.OwnerId == search.OwnerId && z.FromPlayer && z.SourceAction == search.SourceAction &&
                z.Skill == search.Skill && z.HitIndex == 0 && z.RoomId == search.RoomId);

            if (bind == null)
            {
                return;
            }

            bind.RestoredLateScaffold = true;
            bind.Recovery = Math.Max(bind.Recovery, ScaffoldHold - bind.ActiveTime + FixedStep);

            if (target > -1000)
            {
                return;
            }

            var mob = NabelObjectives.Find(o => o.Id == -1000 - target
                && o.Active
                && o.RoomId == bind.RoomId
                && o.Kind == NabelObjectiveKind.CorridorMob);

            if (mob != null && !NabelMobElite(mob.Variant))
            {
                mob.RestoredLateDarkHoldUntil = Math.Max(mob.RestoredLateDarkHoldUntil,
                                TickIndex + SourceBuffTicks(ScaffoldHold / Math.Max(.001f, bind.PlaybackRate)));
            }
        }

        void ApplyLateScaffoldPull(AttackZone field, float previous)
        {
            if (!field.RestoredLateScaffold || !NabelCorridor)
            {
                return;
            }

            float dt = Math.Max(0f, Math.Min(ScaffoldHold, field.Age) - Math.Max(0, previous));

            if (dt <= 0)
            {
                return;
            }

            // The authored field's 240 x 200 px contact footprint and explosion clock are known.
            // Interpolate the unobserved attraction within that footprint until the explosion.
            float step = dt / Math.Max(dt, ScaffoldHold - Math.Max(0, previous));

            foreach (var mob in NabelObjectives)
            {
                if (mob.Active && mob.Hp > 0 && mob.RoomId == field.RoomId && mob.Kind == NabelObjectiveKind.CorridorMob &&
                                !NabelMobElite(mob.Variant) && mob.Id != -1000 - field.TargetId && Intersects(
                                    field,
                                    mob.Position,
                                    NabelMobHalf(mob.Variant)))
                {
                    mob.Position += (field.Center - mob.Position) * step;
                }
            }
        }
    }
}
