#nullable enable
using System;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public static partial class SkillBook
    {
        static SkillDef[] DarkNoctisBasics => DarkBranchTable.Basics;

        internal static SkillDef DarkNoctisBasic(int step) => DarkNoctisBasics[step];

        static class DarkBranchTable
        {
            internal static readonly SkillDef[] Basics = new SkillDef[5];
            internal static readonly System.Collections.Generic.Dictionary<(SkillId, int), SkillDef> Values =
                new System.Collections.Generic.Dictionary<(SkillId, int), SkillDef>();
        }
        static System.Collections.Generic.Dictionary<(SkillId, int), SkillDef> DarkVariants => DarkBranchTable.Values;

        internal static SkillDef DarkVariant(SkillDef skill, int branch) =>
            branch != 0 && DarkVariants.TryGetValue((skill.Id, branch), out var variant) ? variant : skill;
    }

    public partial class PlayerState
    {
        public int RestoredDarkMirrorCast, RestoredDarkMirrorAt, RestoredDarkMirrorUntil, RestoredDarkMirrorCharges;
        public int RestoredDarkMirrorRoom;
        public float RestoredDarkMirrorX, RestoredDarkMirrorY;
        public int RestoredDarkHideUntil, RestoredDarkHideRoom, RestoredDarkHideSkill, RestoredDarkCongestAt, RestoredDarkCongestCast;
        public float RestoredDarkHideX, RestoredDarkHideY;
        public bool RestoredDarkCongest, RestoredDarkGuardHeld;
        public int RestoredDarkVariant, RestoredDarkMarkTarget, RestoredDarkMarkRoom, RestoredDarkMarkUntil, RestoredDarkMarkAction;
        public bool RestoredDarkDashBasic;
    }

    public partial class RaidSimulation
    {
        // Dungeon SKL #69 rank 1. The benefit persists on recipients after grant.
        const int MirrorRankOneCharges = 4;
        const float MirrorReduction = .45f, MirrorDuration = 12f;
        const float SourceWorldX = 1.15f / 56f, SourceWorldY = 1.15f / 32f;

        static bool DarkFollowUp(PlayerState p, SkillDef skill)
        {
            if (skill.OwnerJob != CharacterJob.FemaleDarkTemplar || p.ActiveSkill != skill.Id ||
                p.ActionDuration <= 0 || p.ActionElapsed >= p.ActionDuration)
            {
                return false;
            }

            return (skill.SourceListIndex == 2 && p.ActionElapsed >= .18f && p.RestoredDarkVariant < 4) ||
                               (skill.SourceListIndex == 79 && p.ActionElapsed >= .5f && p.RestoredDarkVariant == 0);
        }

        static bool DarkChainLive(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleDarkTemplar
                || p.ActionDuration <= 0f
                || p.ActionElapsed >= p.ActionDuration
                || p.RestoredDarkVariant >= 4)
            {
                return false;
            }

            var def = SkillBook.Get(p.ActiveSkill);
            return def.OwnerJob == p.Job && def.SourceListIndex == 2;
        }

        static bool DarkLinkSkill(int n) => n == 45 || n == 61 || n == 63 || n == 64 || n == 68 || n == 70 || n == 71;

        static float DarkLinkAt(int n)
        {
            switch (n)
            {
                case 45:
                    return .48f;
                case 61:
                    return .72f;
                case 63:
                    return .24f;
                case 64:
                    return .24f;
                case 68:
                    return .42f;
                case 70:
                    return 2.12f;
                case 71:
                    return 1.08f;
                default:
                    return float.PositiveInfinity;
            }
        }

        static bool DarkCanLink(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleDarkTemplar || p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration)
            {
                return false;
            }

            var def = SkillBook.Get(p.ActiveSkill);
            return def.OwnerJob == p.Job && !(def.SourceListIndex == 64 && p.RestoredDarkVariant == 1) &&
                p.ActionElapsed >= DarkLinkAt(def.SourceListIndex);
        }

        bool DarkMarkActive(PlayerState p)
        {
            if (p.RestoredDarkMarkUntil <= TickIndex || p.RestoredDarkMarkRoom != p.RoomId)
            {
                return false;
            }

            if (p.RestoredDarkMarkTarget == -1)
            {
                return !NabelCorridor && p.RoomId == BossRoomId && Boss.Hp > 0f && !BossUntargetable;
            }

            return NabelObjectives.Exists(o => o.Active && o.Hp > 0 && o.RoomId == p.RoomId && o.Kind == NabelObjectiveKind.CorridorMob &&
                                                   p.RestoredDarkMarkTarget == -1000 - o.Id);
        }

        void DarkMarkOnHit(AttackZone z, int target)
        {
            if (!z.FromPlayer || z.Damage <= 0 || z.Skill < SkillBook.LegacySkillCount || (target != -1 && target > -1000))
            {
                return;
            }

            var sk = SkillBook.Get((SkillId)z.Skill);

            if (sk.OwnerJob != CharacterJob.FemaleDarkTemplar)
            {
                return;
            }

            switch (sk.SourceListIndex)
            {
                case 61:
                case 63:
                case 64:
                case 43:
                case 70:
                case 71:
                case 78:
                case 106:
                case 105:
                case 45:
                    break;
                default:
                    return;
            }

            var p = Players.Find(q => q.Id == z.OwnerId);

            if (p == null || p.RoomId != z.RoomId || p.Hp <= 0f || z.SourceAction < p.RestoredDarkMarkAction)
            {
                return;
            }

            if (target != -1
                && !NabelObjectives.Exists(o => o.Active
                    && o.RoomId == z.RoomId
                    && o.Kind == NabelObjectiveKind.CorridorMob
                    && target == -1000 - o.Id))
            {
                return;
            }

            if (p.RestoredDarkMarkAction == z.SourceAction && DarkMarkActive(p) && p.RestoredDarkMarkTarget != target)
            {
                return;
            }

            p.RestoredDarkMarkTarget = target;
            p.RestoredDarkMarkRoom = z.RoomId;
            p.RestoredDarkMarkAction = z.SourceAction;
            p.RestoredDarkMarkUntil = TickIndex + SourceBuffTicks(10f);
        }

        // Source learned bonuses: common critical mastery 10%, Herald adds magical 21.5%
        // and +40% critical damage. Dawn's established base critical factor is 1.5.
        float DarkCriticalDamage(AttackZone z, int target)
        {
            if (!z.FromPlayer || !SkillBook.Valid((SkillId)z.Skill))
            {
                return 1f;
            }

            var p = Players.Find(q => q.Id == z.OwnerId);

            if (p == null || p.Job != CharacterJob.FemaleDarkTemplar)
            {
                return 1f;
            }

            var def = SkillBook.Get((SkillId)z.Skill, p.Job);

            if (def.OwnerJob != p.Job)
            {
                return 1f;
            }

            uint x = unchecked(_initialSeed ^ (uint)z.Id * 0x9e3779b9u ^ (uint)target * 0x85ebca6bu ^ (uint)TickIndex);
            x ^= x >> 16;
            x = unchecked(x * 0x7feb352du);
            x ^= x >> 15;
            x = unchecked(x * 0x846ca68bu);
            x ^= x >> 16;
            return x % 10000u < (def.SourcePhysicalAttack ? 1000u : 3150u) ? 2.1f : 1f;
        }

        static bool DarkSwordGuardActive(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleDarkTemplar || p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration)
            {
                return false;
            }

            var def = SkillBook.Get(p.ActiveSkill);
            return def.OwnerJob == p.Job && def.SourceListIndex == 4;
        }

        void UpdateDarkGuardHold(PlayerState p, PlayerCommand command)
        {
            if (!DarkSwordGuardActive(p))
            {
                p.RestoredDarkGuardHeld = false;
                return;
            }

            if (command != null && command.SkillHold)
            {
                p.RestoredDarkGuardHeld = true;
                p.ActionDuration = Math.Max(p.ActionDuration, p.ActionElapsed + 3f * FixedStep * p.ActionRate);
                p.AttackTime = Math.Max(p.AttackTime, 3f * FixedStep);
            }
            else if (p.RestoredDarkGuardHeld)
            {
                p.RestoredDarkGuardHeld = false;
                p.AttackTime = 0;
                CancelPlayerAction(p);
            }
        }

        bool ApplyDarkSwordGuard(AttackZone z, PlayerState p, ref float damage)
        {
            if (damage <= 0f || !DarkSwordGuardActive(p))
            {
                return false;
            }

            int school = z.RestoredDarkAttackSchool;

            if (school == 0 && (NabelP1GridZone(z) || NabelP1SpearZone(z)))
            {
                school = 1;
            }

            if (school != 1 && school != 2)
            {
                return false;
            }

            float x = z.Center.x - p.Position.x;

            if (Math.Abs(x) < .001f && z.RoomId == BossRoomId)
            {
                x = Boss.Position.x - p.Position.x;
            }

            if (x * p.ActionFacing <= 0f)
            {
                return false;
            }

            damage *= school == 1 ? .55f : .62f;
            p.LungeDelay = 0f;
            p.LungeTime = .12f;
            p.LungeDecel = 0f;
            p.LungeSpeed = -p.ActionFacing * 400f * SourceWorldX;
            Emit("GuardBlock", p.Position, school, p.Id);
            return true;
        }

        float BeginDarkDive(PlayerState player)
        {
            // The source gives downward speeds; Dawn integrates gravity every fixed tick.
            player.JumpVelocity = -500f / 65f;
            player.JumpSpeedGravity = false; // the dive (and the tick count below) uses the base gravity
            float height = player.JumpHeight, velocity = player.JumpVelocity;
            int ticks = 0;

            do
            {
                velocity -= JumpGravity * FixedStep;
                height += velocity * FixedStep;
                ticks++;
            } while (height > 0f);

            return ticks * FixedStep * player.ActionRate;
        }

        void BeginDarkSearch(PlayerState p, SkillDef skill, float damage, float rate)
        {
            AddZone(new AttackZone
            {
                OwnerId = p.Id,
                RoomId = p.RoomId,
                Skill = (int)skill.Id,
                SourceAction = p.ActionSequence,
                Center = p.Position,
                Facing = p.Facing,
                RestoredDarkMode = 1,
                HitIndex = -1,
                Age = -skill.DarkSearchAt,
                PlaybackRate = rate,
                Damage = damage,
                FromPlayer = true,
                Tag = skill.Name
            });
        }

        bool AdvanceDarkZone(AttackZone z)
        {
            if (z.RestoredDarkMode == 3)
            {
                if (z.Age >= 0f)
                {
                    RemoveZone(z);
                }

                return true;
            }

            if (z.RestoredDarkMode == 2 || z.RestoredDarkMode == 4)
            {
                if (z.TargetId == -1
                    && !NabelCorridor
                    && z.RoomId == BossRoomId
                    && Boss.Hp > 0f
                    && !BossUntargetable
                    && Boss.TransitionTime <= 0f)
                {
                    z.Center = CurrentBossHurtCentre;
                    return false;
                }

                foreach (var o in NabelObjectives)
                {
                    if (o.Active && o.Hp > 0f && o.RoomId == z.RoomId && z.TargetId == -1000 - o.Id)
                    {
                        z.Center = o.Position;
                        return false;
                    }
                }

                RemoveZone(z);
                return true;
            }

            if (z.Age < 0f)
            {
                return true;
            }

            var skill = SkillBook.Get((SkillId)z.Skill);
            var owner = Players.Find(x => x.Id == z.OwnerId);

            if (owner == null || owner.RoomId != z.RoomId || owner.Hp <= 0f ||
                (skill.SourceListIndex == 46 && owner.ActionSequence != z.SourceAction))
            {
                RemoveZone(z);
                return true;
            }

            skill = SkillBook.DarkEvolutionFor(owner, skill);
            bool allSwords = skill.SourceListIndex == 77 && RaidVpEffects.Choice(owner, skill.Id) == 1;
            bool hasMark = DarkMarkActive(owner);
            bool tracksMark = skill.SourceListIndex == 40
                || skill.SourceListIndex == 66
                || skill.SourceListIndex == 67
                || skill.SourceListIndex == 77;
            var targets = new System.Collections.Generic.List<(int id, RaidVector at, float distance)>();

            void Consider(int id, RaidVector at, float height)
            {
                var delta = at - z.Center;
                float x = delta.x * z.Facing;
                bool marked = tracksMark && hasMark && id == owner.RestoredDarkMarkTarget;

                if (!marked && (x < skill.DarkSearchLeft || x > skill.DarkSearchRight || Math.Abs(delta.y) > skill.DarkSearchDepth ||
                    skill.DarkSearchHeightPx > 0f && height > skill.DarkSearchHeightPx))
                {
                    return;
                }

                float sx = delta.x / SourceWorldX, sy = delta.y / SourceWorldY;
                targets.Add((id, at, marked ? -1f : sx * sx + sy * sy));
            }

            if (skill.SourceListIndex != 46
                && !NabelCorridor
                && z.RoomId == BossRoomId
                && Boss.Hp > 0f
                && !BossUntargetable
                && Boss.TransitionTime <= 0f)
            {
                Consider(-1, CurrentBossHurtCentre, 0f);
            }

            if (NabelCorridor)
            {
                foreach (var o in NabelObjectives)
                {
                    if (o.Active && o.Hp > 0f && o.Kind == NabelObjectiveKind.CorridorMob && z.RoomId == o.RoomId &&
                                        (skill.SourceListIndex != 46 || !NabelMobElite(o.Variant)))
                    {
                        Consider(-1000 - o.Id, o.Position, o.StartHeight);
                    }
                }
            }

            if ((skill.SourceListIndex == 77 && !allSwords || skill.SourceListIndex == 67) && targets.Count > 1)
            {
                targets.Sort((a, b) => a.distance != b.distance ? a.distance.CompareTo(b.distance) : a.id.CompareTo(b.id));
                targets.RemoveRange(1, targets.Count - 1);
            }

            if (skill.SourceListIndex == 46 && targets.Count > 0)
            {
                owner.RestoredDarkVariant = 1;
                owner.ActionDuration = SkillBook.DarkVariant(skill, 1).Duration;
                owner.AttackTime = Math.Max(0f, (owner.ActionDuration - owner.ActionElapsed) / owner.ActionRate);
            }

            foreach (var target in targets)
            {
                int index = 0;

                foreach (var h in skill.Hits)
                {
                    for (int n = 0; n < h.Repeat; n++)
                    {
                        var offset = new RaidVector(h.Offset.x * z.Facing, h.Offset.y);
                        AddZone(new AttackZone
                        {
                            OwnerId = z.OwnerId,
                            RoomId = z.RoomId,
                            Skill = z.Skill,
                            SourceAction = z.SourceAction,
                            Center = target.at + offset,
                            HalfSize = h.Half,
                            Shape = h.Shape,
                            Facing = z.Facing,
                            TargetId = target.id,
                            RestoredDarkMode = skill.SourceListIndex == 77 && !allSwords || skill.SourceListIndex == 67 ? 0 : 2,
                            HitIndex = index++,
                            FromPlayer = true,
                            Tag = skill.Name,
                            PlaybackRate = z.PlaybackRate,
                            Age = z.Age + skill.DarkSearchAt - h.Delay - n * h.Interval,
                            ActiveTime = h.Active,
                            Recovery = h.Recovery,
                            Damage = z.Damage * h.Damage
                        });
                    }
                }
            }

            if (skill.SourceListIndex == 67 && targets.Count != 0)
            {
                ArmLateScaffold(z, targets[0].id);
            }

            RemoveZone(z);
            return true;
        }

        // 2026-11-30: every way out of Shadow Hiding (re-input, Shadow Snatcher, the 1.5 s timer, leaving the room) emits BuffOff
        //  BottomEnd_00 at the caster then; the client keys those tracks on this event (trigger "buffOff").
        void EmitDarkHideEnd(PlayerState player, int skill)
        {
            Emit("BuffOff", player.Position, skill, player.Id);
            Events[Events.Count - 1].Facing = player.Facing < 0 ? -1 : 1;
            Events[Events.Count - 1].Skill = skill;
        }

        bool DarkTemplarHidden(PlayerState player) =>
            player.RestoredDarkHideUntil > TickIndex && player.RestoredDarkHideRoom == player.RoomId;

        bool ReleaseDarkTemplarSkill(PlayerState player, SkillDef def)
        {
            if (def.OwnerJob != CharacterJob.FemaleDarkTemplar)
            {
                return false;
            }

            if (def.SourceListIndex == 60 && DarkTemplarHidden(player))
            {
                player.RestoredDarkHideUntil = 0;
                player.Cooldowns[(int)def.Id] = def.Cooldown * RaidSetEffects.SkillCooldownRate(player, def);
                EmitDarkHideEnd(player, (int)def.Id);
                return true;
            }

            return false;
        }

        float DarkTemplarCastDamage(PlayerState player) =>
            player.Job == CharacterJob.FemaleDarkTemplar && player.RestoredDarkCongest ? 1.15f : 1f;

        void RestoreDarkTemplarCast(PlayerState player, SkillDef def)
        {
            if (def.OwnerJob != CharacterJob.FemaleDarkTemplar)
            {
                return;
            }

            BeginLateDarkCast(player, def);

            switch (def.SourceListIndex)
            {
                case 60:
                    player.RestoredDarkHideUntil = TickIndex + SourceBuffTicks(DarkEvolutionAsh(player) ? 3f : 1.5f);
                    player.RestoredDarkHideRoom = player.RoomId;
                    player.RestoredDarkHideSkill = (int)def.Id;
                    player.RestoredDarkHideX = player.Position.x;
                    player.RestoredDarkHideY = player.Position.y;
                    break;
                case 69:
                    player.DarkEvolutionMirrorChoice = RaidVpEffects.Choice(player, def.Id);
                    player.RestoredDarkMirrorAt = TickIndex + SourceBuffTicks(.360f / player.ActionRate);
                    player.RestoredDarkMirrorCast = player.ActionSequence;
                    player.RestoredDarkMirrorRoom = player.RoomId;
                    player.RestoredDarkMirrorX = player.Position.x + player.Facing * def.Hits[0].Offset.x;
                    player.RestoredDarkMirrorY = player.Position.y + def.Hits[0].Offset.y;
                    break;
                case 76:
                    player.RestoredDarkCongestAt = TickIndex + SourceBuffTicks(.5f / player.ActionRate);
                    player.RestoredDarkCongestCast = player.ActionSequence;
                    break;
            }
        }

        void AdvanceDarkTemplarState(PlayerState player)
        {
            if (player.Hp <= 0 || player.Departed || player.Disconnected)
            {
                player.RestoredDarkMirrorUntil = player.RestoredDarkMirrorCharges = player.RestoredDarkMirrorAt = 0;
                player.RestoredDarkHideUntil = player.RestoredDarkCongestAt = 0;
                player.RestoredDarkCongest = false;
                player.RestoredDarkMarkUntil = player.RestoredDarkMarkAction = 0;
                player.DarkEvolutionAshEnd = 0;
                return;
            }

            if (player.RestoredDarkMirrorUntil > 0 && TickIndex >= player.RestoredDarkMirrorUntil)
            {
                player.RestoredDarkMirrorUntil = player.RestoredDarkMirrorCharges = 0;
            }

            if (player.Job != CharacterJob.FemaleDarkTemplar)
            {
                return;
            }

            if (player.RestoredDarkHideUntil > 0)
            {
                if (!DarkTemplarHidden(player))
                {
                    player.RestoredDarkHideUntil = 0;
                    var skill = SkillBook.Get((SkillId)player.RestoredDarkHideSkill);

                    if (skill.SourceListIndex == 60 && skill.OwnerJob == player.Job)
                    {
                        player.Cooldowns[(int)skill.Id] = skill.Cooldown * RaidSetEffects.SkillCooldownRate(player, skill);
                        EmitDarkHideEnd(player, (int)skill.Id);
                    }
                }
                else
                {
                    float x = (player.Position.x - player.RestoredDarkHideX) / SourceWorldX;
                    float y = (player.Position.y - player.RestoredDarkHideY) / SourceWorldY;
                    float length = (float)Math.Sqrt(x * x + y * y);

                    if (length > 600f)
                    {
                        player.Position = new RaidVector(player.RestoredDarkHideX + x * 600f / length * SourceWorldX,
                                                                           player.RestoredDarkHideY + y * 600f / length * SourceWorldY);
                    }
                }
            }

            if (player.RestoredDarkCongestAt > 0 && TickIndex >= player.RestoredDarkCongestAt)
            {
                if (player.ActionSequence == player.RestoredDarkCongestCast && player.ActionDuration > 0f)
                {
                    player.RestoredDarkCongest = true;
                }

                player.RestoredDarkCongestAt = 0;
            }

            if (player.RestoredDarkMirrorAt <= 0 || TickIndex < player.RestoredDarkMirrorAt)
            {
                return;
            }

            player.RestoredDarkMirrorAt = 0;

            if (player.RoomId != player.RestoredDarkMirrorRoom || player.ActionSequence != player.RestoredDarkMirrorCast ||
                player.ActionDuration <= 0)
            {
                return;
            }

            foreach (var ally in Players)
            {
                if (ally.RoomId != player.RoomId || ally.Hp <= 0f || ally.Departed || ally.Disconnected)
                {
                    continue;
                }

                // The source supplies an occupied mirror area but no separate ally shape.
                // Check player centres against the creation ANI's 440 by 120 px rectangle.
                if (player.DarkEvolutionMirrorChoice != 2 && (Math.Abs(ally.Position.x - player.RestoredDarkMirrorX) > 220f * SourceWorldX ||
                    Math.Abs(ally.Position.y - player.RestoredDarkMirrorY) > 60f * SourceWorldY))
                {
                    continue;
                }

                ally.RestoredDarkMirrorCharges = MirrorRankOneCharges;
                ally.DarkEvolutionMirrorHaste = player.DarkEvolutionMirrorChoice == 1;
                float duration = MirrorDuration + (player.DarkEvolutionMirrorChoice == 1
                    ? 3f
                    : player.DarkEvolutionMirrorChoice == 2 ? -11f : 0f);
                ally.RestoredDarkMirrorUntil = TickIndex + SourceBuffTicks(duration);
            }
        }

        bool DarkMirrorArmorActive(PlayerState player) =>
            player.RestoredDarkMirrorUntil > TickIndex && player.RestoredDarkMirrorCharges > 0;

        void ApplyDarkMirrorProtection(AttackZone zone, PlayerState player, ref float damage)
        {
            if (zone.FromPlayer || damage <= 0f || !DarkMirrorArmorActive(player))
            {
                return;
            }

            damage *= 1f - MirrorReduction;

            if (--player.RestoredDarkMirrorCharges == 0)
            {
                player.RestoredDarkMirrorUntil = 0;
            }
        }
    }
}
