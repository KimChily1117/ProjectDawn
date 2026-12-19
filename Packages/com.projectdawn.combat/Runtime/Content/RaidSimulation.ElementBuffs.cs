using System;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public bool RestoredElementBurn, RestoredMightyRune, RestoredAuraShield;
        public int RestoredLastElement, RestoredRuneMarks;
        public int[] RestoredElementMarkUntil = new int[4];
        public int RestoredDownUntil, RestoredQuickStart, RestoredQuickRise;
    }

    public partial class RaidSimulation
    {
        static int SpellElement(SkillDef s)
        {
            int m = s.SourceElementMask;

            if (m == 0 && s.OwnerJob == CharacterJob.FemaleElementalist)
            {
                m = s.SourceListIndex == 26 ? 4 : s.SourceListIndex == 31 ? 8 : s.SourceListIndex == 57 ? 1 : 0;
            }

            return m == 1 || m == 2 || m == 4 || m == 8 ? m : 0;
        }

        float ElementMagicCritical(AttackZone zone, int victim)
        {
            if (!zone.FromPlayer || zone.Skill < SkillBook.LegacySkillCount)
            {
                return 1f;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);

            if (def.OwnerJob != CharacterJob.FemaleElementalist || def.SourcePhysicalAttack)
            {
                return 1f;
            }

            // Elemental Weak 23: +42% magical attack, +19 percentage points to magical critical chance.
            uint bits = unchecked(_initialSeed ^ (uint)zone.Id * 0x9e3779b9u ^ (uint)victim * 0x85ebca6bu ^ (uint)TickIndex);
            bits ^= bits >> 16;
            bits = unchecked(bits * 0x7feb352du);
            bits ^= bits >> 15;
            bits = unchecked(bits * 0x846ca68bu);
            bits ^= bits >> 16;
            // Mighty Rune Lv1 increases the chance supplied by Elemental Weak by 30%.
            var owner = Players.Find(p => p.Id == zone.OwnerId);
            uint chance = owner != null && owner.RestoredMightyRune ? 2470u : 1900u;
            return bits % 10000 < chance ? 1.5f : 1f;
        }

        float ElementBurnBonus(PlayerState player)
        {
            if (!player.RestoredElementBurn)
            {
                return 1f;
            }

            if (player.RestoredMightyRune)
            {
                return 1.30f;
            }

            int n = 0;

            foreach (var deadline in player.RestoredElementMarkUntil)
            {
                if (deadline > TickIndex)
                {
                    n++;
                }
            }

            return 1f + n * .075f;
        }

        void FinishElementCast(PlayerState p, float before, float after)
        {
            if (p.Job != CharacterJob.FemaleElementalist || p.ActionDuration <= 0 || p.Hp <= 0 || p.Departed || p.Disconnected)
            {
                return;
            }

            var def = SkillBook.For(p, p.ActiveSkill);

            if (def.OwnerJob != p.Job)
            {
                return;
            }

            int id = def.SourceListIndex;

            if (id == 28 && before < def.ReleaseAt && after >= def.ReleaseAt)
            {
                DisenchantTargets(p);
            }

            if (id == 29 || id == 33 || id == 37)
            {
                float commit = BuffRelease(p.Job, def);

                if (before >= commit || after < commit)
                {
                    return;
                }

                if (id == 37)
                {
                    p.RestoredAuraShield = true;
                }
                else
                {
                    p.RestoredElementBurn = true;

                    if (id == 33)
                    {
                        p.RestoredMightyRune = true;
                        p.RestoredRuneMarks = 0;
                        p.ShowtimeUntilTick = TickIndex + SourceBuffTicks(SkillBook.Showtime.BuffSeconds);
                    }
                }

                return;
            }

            int m = SpellElement(def);
            float release = def.ReleaseAt + Math.Max(0, p.ActionDuration - def.Duration);

            if (!p.RestoredElementBurn || m == 0 || (release > 0 ? before >= release || after < release : before > 0))
            {
                return;
            }

            if (p.RestoredMightyRune)
            {
                p.RestoredRuneMarks |= m;

                if (p.RestoredRuneMarks == 15)
                {
                    p.RestoredRuneMarks = 0;
                    p.ShowtimeUntilTick = TickIndex + SourceBuffTicks(SkillBook.Showtime.BuffSeconds);
                }
            }
            else if (p.RestoredLastElement != m)
            {
                int slot = m == 1 ? 0 : m == 2 ? 1 : m == 4 ? 2 : 3;
                // Lv115 Assimilate prevents a lit elemental mark from expiring.
                p.RestoredElementMarkUntil[slot] = int.MaxValue;
            }

            p.RestoredLastElement = m;
        }

        float WithAuraShield(PlayerState p, float ordinaryDamage)
        {
            int defense = (p.RestoredAuraShield ? 19337 : 0) + (InNenTigerAura(p) ? 11590 : 0);

            if (defense == 0)
            {
                return ordinaryDamage;
            }

            const int sourceLevel = 115;
            float baseArmor = RaidPcLoadout.PhysicalDefense(p.Job);
            return ordinaryDamage * (1f - DnfStats.DefenseRate(
                baseArmor + defense,
                sourceLevel)) / (1f - DnfStats.DefenseRate(baseArmor, sourceLevel));
        }

        bool TryEnhancedBackstep(PlayerState p, PlayerCommand cmd, float[] pending)
        {
            if (cmd == null || cmd.Skills == 0 || p.Hp <= 0 || p.Departed || p.Disconnected || p.RestoredQuickStart > 0 ||
                p.EnhancedBackstepUntil > TickIndex)
            {
                return false;
            }

            var step = SkillBook.BackstepFor(p.Job);

            if (step == null || !cmd.Pressed(step.Id) || p.ActiveSkill == step.Id && p.AttackTime > 0)
            {
                return false;
            }

            bool hit = p.StunTime > 0 || p.RestoredDownUntil > TickIndex;

            if (!hit && p.AttackTime <= 0)
            {
                return false;
            }

            if (p.Mp < RaidPieceEffects.MpCost(p, step.Mp) || p.Cooldowns[(int)step.Id] > 0 || !CanBeginMuseSkill(p, step.Id) || DarkTemplarHidden(p))
            {
                return false;
            }

            if (!hit && (p.JumpHeight > 0 || p.JumpVelocity > 0))
            {
                return false;
            }

            // 2026-12-08 {EscapeBackStep_explain}: "스킬 캔슬은 각성기와, 일정 이상 높이로 뛰어오르는 스킬의 경우 시전 불가능하다."
            //  Awakenings are refused here; which skills count as "높이 뛰어오르는" is not in the data (미확인), so only an airborne caster is refused (above).
            if (!hit && IsAwakeningSkill(SkillBook.Get(p.ActiveSkill)))
            {
                return false;
            }

            // Committed projectiles persist. Unreleased hits of the interrupted motion do not.
            Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == p.Id && z.SourceAction == p.ActionSequence && z.Follow && z.Age < 0);
            CancelPlayerAction(p);
            p.AttackTime = p.LungeTime = p.LungeDelay = p.StunTime = p.JumpHeight = p.JumpVelocity = 0;
            p.RestoredDownUntil = 0;

            if (!TrySkill(p, step.Id))
            {
                return false;
            }

            pending[(int)step.Id] = 0;
            ProtectEnhancedBackstep(p, step, hit);
            Emit("BackstepCancel", p.Position, hit ? 1 : 0, p.Id); // 2026-12-08 the client shows the original cancel effect on this
            return true;
        }

        static bool IsAwakeningSkill(SkillDef d) => d != null
            && (d.Kind == SkillKind.Awakening || RaidAwakeningLink.TierOf(d) > 0 || MuseRules.IsAwakening(d.Id));

        void ProtectEnhancedBackstep(PlayerState p, SkillDef step, bool hit)
        {
            p.EnhancedBackstepUntil = TickIndex + SourceBuffTicks(hit ? 30f : 40f); // escapebackstep.skl static 1 = 40000 (skill cancel), static 2 = 30000 (hit / down)
            //  RefreshSkillInvincible (RaidSimulation.SkillInvincible.cs). Was the whole step length up front.
            p.Invulnerable = Math.Max(p.Invulnerable, 2 * FixedStep);
        }

        bool BeginOrMaintainRecovery(PlayerState p, PlayerCommand cmd, float[] pending)
        {
            if (p.Hp <= 0)
            {
                return false;
            }

            if (p.RestoredQuickStart > 0)
            {
                if (p.RestoredQuickRise == 0)
                {
                    bool held = cmd != null && cmd.SkillHold;

                    if (TickIndex - p.RestoredQuickStart >= SourceBuffTicks(.3f)
                        && (!held || TickIndex - p.RestoredQuickStart >= SourceBuffTicks(3f)))
                    {
                        p.RestoredQuickRise = TickIndex;
                        p.ActionDuration = p.ActionElapsed + .3f;
                        p.AttackTime = .3f;
                    }
                }
                else if (TickIndex - p.RestoredQuickRise >= SourceBuffTicks(.3f))
                {
                    p.RestoredQuickStart = p.RestoredQuickRise = 0;
                    return false;
                }

                p.Invulnerable = Math.Max(p.Invulnerable, 2 * FixedStep);
                return true;
            }

            if (p.RestoredDownUntil <= TickIndex)
            {
                return false;
            }

            if (cmd != null && p.JumpHeight <= 0 && p.JumpVelocity <= 0)
            {
                var id = SkillBook.RecoveryFor(p.Job);

                if (id != null && (cmd.Pressed(id.Id) || cmd.Jump) && TrySkill(p, id.Id))
                {
                    pending[(int)id.Id] = 0;
                    pending[JumpBufferSlot] = 0;
                    return true;
                }
            }

            return true;
        }
    }

    public static partial class SkillBook
    {

        public static bool HasUpperElementOption(SkillDef def) =>
            def.OwnerJob == CharacterJob.FemaleElementalist
                && (def.SourceListIndex == 27 || def.SourceListIndex == 55 || def.SourceListIndex == 58 || def.SourceListIndex == 59);

        public static SkillDef BackstepFor(CharacterJob job) => Array.Find(All, d => d.OwnerJob == job && d.SourceListIndex == 169);

        public static SkillDef RecoveryFor(CharacterJob job) => Array.Find(All, d => d.OwnerJob == job && d.SourceListIndex == 190);

        static void ApplySourceRecovery(System.Collections.Generic.List<SkillDef> defs)
        {
            var template = defs.Find(s => s.SourceListIndex == 169 && s.OwnerJob == CharacterJob.FemaleDarkTemplar);

            foreach (var job in new[] { CharacterJob.Berserker, CharacterJob.Muse })
            {
                string prefix = job == CharacterJob.Berserker ? "berserker" : "muse";
                var step = template.Copy();
                step.OwnerJob = job;
                step.Key = prefix + "_backstep";
                step.Id = (SkillId)defs.Count;
                step.InputIndex = step.ReservedInputIndex = 60;
                step.Group = "공통 스킬";
                step.SourcePath = null;
                step.Clip = job == CharacterJob.Muse ? "muse_jump_rise" : "jump_fall";
                defs.Add(step);
                defs.Add(new SkillDef
                {
                    OwnerJob = job,
                    Key = prefix + "_quickstanding",
                    Name = "퀵 스탠딩",
                    Group = "공통 스킬",
                    Id = (SkillId)defs.Count,
                    SourceListIndex = 190,
                    ReservedInputIndex = 61,
                    Kind = SkillKind.Active,
                    Cooldown = 5f,
                    Mp = 1f
                });
            }

            foreach (var s in defs)
            {
                if (s.OwnerJob.HasValue && s.SourceListIndex == 190)
                {
                    s.InputIndex = s.ReservedInputIndex;
                    s.Clip = s.OwnerJob == CharacterJob.Muse ? "muse_jump_land" : s.OwnerJob == CharacterJob.Berserker ? "land" : "sit.ani";
                    s.Duration = s.Lock = 3.3f;
                    s.Invulnerable = 0f;
                    s.Hits = Array.Empty<HitSpec>();
                }
            }
        }
    }
}
