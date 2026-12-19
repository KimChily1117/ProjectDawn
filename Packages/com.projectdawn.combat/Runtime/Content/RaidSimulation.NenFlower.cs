using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        const float FlowerThreshold = 9888f, FlowerRadius1 = 730f * .60f / 800f;

        public static float NenFlowerStagger(int i)
        {
            double sin = Math.Sin((90 - (i + 2) * 60) * Math.PI / 180);
            return sin > .4 ? 0f : sin < -.6 ? 1f : .5f;
        }

        static float FlowerSize(int grade) => grade < 2 ? FlowerRadius1 : 730f * (grade == 2 ? .8f : 1f) / 800f;

        static float FlowerDamage(int grade) => grade < 2 ? .70f : grade == 2 ? .90f : 1f;

        public static int NenFlowerGrade(float lightDamage) => lightDamage >= FlowerThreshold
            ? 3
            : lightDamage >= FlowerThreshold * .6f ? 2 : lightDamage >= FlowerThreshold * .2f ? 1 : 0;

        static Vector2 FlowerCentreDelta(float size, int facing) => new Vector2(
            facing * 4f * size * RaidPcSkills.HitScale / RaidPcSkills.PxX,
            -5f * size * RaidPcSkills.HitScale / RaidPcSkills.PxY);

        void StartNenFlowers(PlayerState caster, SkillDef skill)
        {
            foreach (var seed in Zones)
            {
                if (!seed.FromPlayer
                    || seed.OwnerId != caster.Id
                    || seed.SourceAction != caster.ActionSequence
                    || seed.Skill != (int)skill.Id)
                {
                    continue;
                }

                seed.Age = -(.7f / caster.ActionRate + 20f + 1.05f);
                seed.PlaybackRate = 1f;
                seed.RestoredNenFlowerBornTick = TickIndex + RaidSetEffects.Ticks((int)System.Math.Round(700 / caster.ActionRate));
            }
        }

        bool ReleaseNenFlowers(PlayerState p, PlayerCommand cmd, float[] pending)
        {
            if (cmd == null || cmd.Skills == 0L || p.Job != CharacterJob.FemaleNenMaster)
            {
                return false;
            }

            var skill = SkillBook.NenChainBase(67);

            if (skill == null || !cmd.Pressed(skill.Id))
            {
                return false;
            }

            bool released = false;

            foreach (var seed in Zones)
            {
                if (!seed.FromPlayer || seed.OwnerId != p.Id || seed.RoomId != p.RoomId || seed.Skill != (int)skill.Id)
                {
                    continue;
                }

                int grade = NenFlowerGrade(seed.RestoredNenFlowerPower);

                if (grade == 0)
                {
                    continue;
                }

                float left = 1.05f + NenFlowerStagger(seed.HitIndex);

                if (seed.Age >= -left)
                {
                    continue;
                }

                seed.Age = -left;
                released = true;
            }

            if (released)
            {
                pending[(int)skill.Id] = 0f;
            }

            return released;
        }

        // The seed's drawn position `age` seconds after the throw (age < 0.5 s: straight line from the throw point, three-step ease below);
        //  the landed position for age >= 0.5 s. Presentation helper, reads no state it changes.
        public Vector2 NenFlowerAnchorAtAge(AttackZone seed, float age)
        {
            int grade = NenFlowerGrade(seed.RestoredNenFlowerPower);
            var anchor = seed.Center - FlowerCentreDelta(FlowerSize(grade), seed.Facing);

            if (age >= 0 && age < .5f)
            {
                double a = (90 - (seed.HitIndex + 2) * 60) * Math.PI / 180;
                var delta = new Vector2((float)Math.Cos(a) * 150f * RaidPcSkills.HitScale / RaidPcSkills.PxX * seed.Facing,
                    -(float)Math.Sin(a) * 43.5f * RaidPcSkills.HitScale / RaidPcSkills.PxY);
                float part = age < .166f ? age / .166f / 3f : 1f / 3f + (age - .166f) / .334f * 2f / 3f;
                anchor -= delta * (1f - part);
            }

            return anchor;
        }

        public bool NenFlowerPresentation(
            AttackZone seed,
            out Vector2 anchor,
            out int grade,
            out float age,
            out float gradeAge,
            out float endAge)
        {
            grade = NenFlowerGrade(seed.RestoredNenFlowerPower);
            age = (TickIndex - seed.RestoredNenFlowerBornTick) * FixedStep;
            gradeAge = grade > 0 ? (TickIndex - seed.RestoredNenFlowerGradeTick) * FixedStep : age - .50f;
            endAge = seed.Age + 1.05f;
            anchor = NenFlowerAnchorAtAge(seed, age);
            return age >= 0 && seed.Age < 0;
        }

        //  flower. ObjectEnd carries that moment for the client (Value/Skill = skill, TargetId = owner, HitIndex = flower slot).
        void EmitNenFlowerWither(AttackZone zone)
        {
            Emit("ObjectEnd", zone.Center - FlowerCentreDelta(FlowerSize(0), zone.Facing), zone.Skill, zone.OwnerId);
            var e = Events[Events.Count - 1];
            e.RoomId = zone.RoomId;
            e.Facing = zone.Facing < 0 ? -1 : 1;
            e.Skill = zone.Skill;
            e.HitIndex = zone.HitIndex;
            e.SourceAction = zone.SourceAction;
        }

        void FeedNenFlowers(AttackZone incoming)
        {
            if (incoming.Damage <= 0)
            {
                return;
            }

            var owner = Players.Find(p => p.Id == incoming.OwnerId);

            if ((ZoneElementMask(incoming, owner) & (1 << RaidElementRules.Light)) == 0)
            {
                return;
            }

            foreach (var plant in Zones)
            {
                if (!plant.FromPlayer || plant.RoomId != incoming.RoomId || plant.Skill < SkillBook.LegacySkillCount ||
                    plant.Age >= 0f || plant == incoming)
                {
                    continue;
                }

                var d = SkillBook.Get((SkillId)plant.Skill);

                if (d.OwnerJob != CharacterJob.FemaleNenMaster || d.SourceListIndex != 67 || plant.HitIndex < 0 || plant.HitIndex >= 6)
                {
                    continue;
                }

                int grade = NenFlowerGrade(plant.RestoredNenFlowerPower);

                if (grade == 3)
                {
                    continue;
                }

                float stagger = grade == 0 ? 0f : NenFlowerStagger(plant.HitIndex);
                float remaining = -plant.Age - 1.05f - stagger;

                if (remaining <= 0f || remaining > 19.5f)
                {
                    continue; // seed is hurt only after its 500ms throw
                }

                int handle = -1000000 - plant.Id;

                if (HasHit(incoming, handle))
                {
                    continue;
                }

                float oldScale = FlowerSize(grade);
                var at = plant.Center - FlowerCentreDelta(oldScale, plant.Facing);
                // seed/grade1/grade2 loop ANI have independent hurtboxes.
                var hurtCentre = at + new Vector2(
                    (grade == 0 ? -4f : grade == 1 ? -1f : 1f) * plant.Facing * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                    0);
                var half = new Vector2(
                    (grade == 1 ? 73f : 71f) * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                    15f * RaidPcSkills.HitScale / RaidPcSkills.PxY);

                if (!Intersects(incoming, hurtCentre, half))
                {
                    continue;
                }

                MarkHit(incoming, handle);
                plant.RestoredNenFlowerPower += incoming.Damage;
                int grown = NenFlowerGrade(plant.RestoredNenFlowerPower);

                if (grown == grade)
                {
                    continue;
                }

                plant.RestoredNenFlowerGradeTick = TickIndex;
                float newScale = FlowerSize(grown);
                plant.Damage *= FlowerDamage(grown) / FlowerDamage(grade);
                plant.Center = at + FlowerCentreDelta(newScale, plant.Facing);
                plant.HalfSize *= newScale / oldScale;

                if (grade == 0)
                {
                    plant.Age -= NenFlowerStagger(plant.HitIndex);
                }
            }
        }

        static bool NenPlayerIntersects(AttackZone zone, PlayerState p)
        {
            if (p.Job == CharacterJob.FemaleNenMaster && p.ActionDuration > 0 && p.ActionElapsed < p.ActionDuration &&
               SkillBook.Get(p.ActiveSkill).SourceListIndex == 2)
            {
                return Intersects(zone, p.Position + new Vector2(p.ActionFacing * 7.5f / RaidPcSkills.PxX, -.5f / RaidPcSkills.PxY),
                    new Vector2(20.5f / RaidPcSkills.PxX, 3.5f / RaidPcSkills.PxY));
            }

            return Intersects(zone, p.Position, PlayerHurtboxHalfSize);
        }
    }
}
