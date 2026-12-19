using System;
using System.Collections.Generic;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public static partial class SkillBook
    {
        static class DarkEvolutionTable
        {
            internal static readonly Dictionary<(SkillDef, int), SkillDef> Variants = new Dictionary<(SkillDef, int), SkillDef>();
            internal static readonly SkillDef Hide = Array.Find(All, s => s.Key == "darktemplar_60");
            internal static readonly SkillDef Death = Array.Find(All, s => s.Key == "darktemplar_77");
            internal static readonly SkillDef Ray = Array.Find(All, s => s.Key == "darktemplar_106");
            internal static readonly SkillDef Split = Array.Find(All, s => s.Key == "darktemplar_70");
        }

        internal static SkillDef DarkHide => DarkEvolutionTable.Hide;
        internal static SkillDef DarkDeath => DarkEvolutionTable.Death;
        internal static SkillDef DarkRay => DarkEvolutionTable.Ray;
        internal static SkillDef DarkSplit => DarkEvolutionTable.Split;

        internal static SkillDef DarkEvolutionFor(PlayerState p, SkillDef source)
        {
            int v = RaidVpEffects.Choice(p, source.Id);

            if (v < 1 || v > 2 || source.Hits.Length == 0)
            {
                return source;
            }

            var key = (source, v);
            lock (DarkEvolutionTable.Variants)
            {
                if (DarkEvolutionTable.Variants.TryGetValue(key, out var prior))
                {
                    return prior;
                }

                var d = source.Copy();
                d.Hits = Array.ConvertAll(source.Hits, h => h.Copy());
                var h = d.Hits[0];

                switch (d.SourceListIndex)
                {
                    case 43 when v == 2:
                        // The chain can leave as soon as the orb is released; the detached blast keeps its original clock.
                        // Recovery may only be cancelled into the Noctis skill family.
                        break;
                    case 69 when v == 2:
                        var blast = d.Hits[1];
                        blast.Damage += h.Damage;
                        blast.Delay = h.Delay;
                        blast.Offset = RaidVector.zero;
                        blast.Half = new RaidVector(16f, 6f);
                        d.Hits = new[] { blast };
                        d.Lock = d.Duration = blast.Delay;
                        break;
                    case 70 when v == 1:
                        float skip = d.BodyStarts[2] - d.BodyStarts[1];
                        d.BodySequence = new[] { d.BodySequence[0], d.BodySequence[2], d.BodySequence[3] };
                        d.BodyStarts = new[] { 0f, d.BodyStarts[1], d.BodyStarts[3] - skip };
                        var fin = d.Hits[2];
                        fin.Delay -= skip;
                        fin.Damage += d.Hits[1].Damage * d.Hits[1].Repeat;
                        d.Hits = new[] { h, fin };
                        d.Duration -= skip;
                        d.Lock -= skip;
                        break;
                    case 71 when v == 1:
                        d.Duration = d.Lock = h.Delay + h.Active + (h.Repeat - 1) * h.Interval;
                        break;
                    case 71 when v == 2:
                        //  ATDarkCruelVP2Attack1st_Body (480 ms, CreateSwordObject at 0) and, when it ends, Attack2nd_Body (1140 ms, AEffect at
                        //  480 = 960 ms of the cast, the base body's own time) if the first slash hit a target, else AttackFail_Body (420 ms,
                        //  no attack marker): DarkCruelVp2Branch
                        d.BodySequence = new[] { RaidSimulation.DarkCruelVp2First, RaidSimulation.DarkCruelVp2Second };
                        d.BodyStarts = new[] { 0f, RaidSimulation.DarkCruelVp2FirstSeconds };
                        break;
                    case 77 when v == 1:
                        // 2026-12-10 VP 점검: immaculatedeath.skl VP1 options "static 0 % 500, static 1 % 500" = static 0 (700, search
                        //  forward) and static 1 (150, search depth) +500 % -> x6, the same "% N = +N %" reading as every other VP option
                        //  ("static 3 % 30" = "크기 30% 증가"); was x1.5 (no source)
                        d.DarkSearchRight *= 6f;
                        d.DarkSearchDepth *= 6f;
                        break;
                    case 77 when v == 2:
                        d.DarkSearchRight *= .5f;
                        d.DarkSearchLeft = -d.DarkSearchRight;
                        foreach (var hit in d.Hits)
                        {
                            hit.Delay -= d.DarkSearchAt;
                        }

                        d.DarkSearchAt = 0;
                        break;
                    case 78 when v == 1:
                        d.Duration = d.Lock = h.Delay + h.Active;
                        d.BodySequence = null;
                        d.BodyStarts = null;
                        break;
                    case 105:
                        float cursor = d.BodyStarts[2] - d.BodyStarts[1];
                        d.BodySequence = new[] { d.BodySequence[0], d.BodySequence[2] };
                        d.BodyStarts = new[] { 0f, d.BodyStarts[1] };
                        d.Lock -= cursor;
                        d.Duration -= cursor;
                        h.Delay -= cursor;
                        if (v == 2)
                        {
                            // Dawn models the forward multi-hit using successive regions on the sword's travel path.
                            const int contacts = 4;
                            d.Hits = new HitSpec[contacts];

                            for (int i = 0; i < contacts; i++)
                            {
                                var part = h.Copy();
                                part.Damage /= contacts;
                                part.Delay = d.BodyStarts[1] + i * h.Active;
                                part.Offset = new RaidVector(h.Half.x * (.75f + i * .35f), 0);
                                d.Hits[i] = part;
                            }
                        }
                        break;
                    case 106 when v == 1:
                        float faster = d.BodyStarts[1] / 1.2f;
                        d.BodyStarts = new[] { 0f, faster };
                        d.Duration -= h.Delay - faster;
                        d.Lock = d.Duration;
                        h.Delay = faster;
                        h.Damage *= .5f;
                        d.Hits = new HitSpec[5];
                        d.Hits[0] = h;
                        for (int i = 0; i < 4; i++)
                        {
                            var gun = h.Copy();
                            gun.Damage *= .25f;
                            gun.Half = new RaidVector(h.Half.x, h.Half.y * .7f);
                            gun.Offset = new RaidVector(h.Offset.x, h.Offset.y + h.Half.y * (i - 1.5f) / 3f);
                            d.Hits[i + 1] = gun;
                        }
                        break;
                    default:
                        d = source;
                        break;
                }

                DarkEvolutionTable.Variants[key] = d;
                return d;
            }
        }
    }

    public partial class PlayerState
    {
        public bool DarkEvolutionMirrorHaste;
        public int DarkEvolutionMirrorChoice, DarkEvolutionAshStart, DarkEvolutionAshEnd, DarkEvolutionAshRoom;
        public RaidVector DarkEvolutionAshPosition, DarkEvolutionAshHalf;
    }

    public partial class RaidSimulation
    {
        bool DarkEvolutionAsh(PlayerState p) => p.DarkEvolutionAshStart <= TickIndex && p.DarkEvolutionAshEnd > TickIndex &&
            p.DarkEvolutionAshRoom == p.RoomId && Math.Abs(p.Position.x - p.DarkEvolutionAshPosition.x) <= p.DarkEvolutionAshHalf.x &&
            Math.Abs(p.Position.y - p.DarkEvolutionAshPosition.y) <= p.DarkEvolutionAshHalf.y;

        static bool CanLeaveDarkHide(PlayerState p, SkillDef d) =>
            d.OwnerJob == CharacterJob.FemaleDarkTemplar && (d.SourceListIndex == 61 ||
                (d.SourceListIndex == 70 || d.SourceListIndex == 106) && RaidVpEffects.Choice(p, d.Id) == 2);

        static bool DarkEvolutionCanLink(PlayerState p, SkillDef dest)
        {
            if (p.Job != CharacterJob.FemaleDarkTemplar || p.ActionDuration <= p.ActionElapsed)
            {
                return false;
            }

            var from = SkillBook.For(p, p.ActiveSkill);

            if (from.OwnerJob != p.Job)
            {
                return false;
            }

            int a = from.SourceListIndex, b = dest.SourceListIndex;
            int av = RaidVpEffects.Choice(p, from.Id), bv = RaidVpEffects.Choice(p, dest.Id);

            if (a == 78 && av == 2 && b == 60)
            {
                return p.ActionElapsed >= from.Hits[0].Delay;
            }

            if (RaidVpEffects.Choice(p, SkillBook.DarkSplit.Id) == 1 && (a == 78 && b == 70 || a == 70 && b == 78))
            {
                return p.ActionElapsed >= from.Hits[from.Hits.Length - 1].Delay;
            }

            bool sourceReady = DarkCanLink(p) || a == 43 && av == 2 && p.ActionElapsed >= from.ReleaseAt ||
                            a == 105 && av == 2 && p.ActionElapsed >= from.BodyStarts[1];
            return sourceReady && (DarkLinkSkill(b) || (b == 43 || b == 105) && bv == 2);
        }

        bool DarkStrongest(PlayerState p, out int id, out RaidVector at)
        {
            id = 0;
            at = RaidVector.zero;

            bool InRange(RaidVector where) => Math.Abs(where.x - p.Position.x) <= 1200f * SourceWorldX &&
                Math.Abs(where.y - p.Position.y) <= 500f * SourceWorldY;

            if (!NabelCorridor && p.RoomId == BossRoomId && Boss.Hp > 0 && !BossUntargetable &&
               Boss.TransitionTime <= 0 && InRange(CurrentBossHurtCentre))
            {
                id = -1;
                at = CurrentBossHurtCentre;
                return true;
            }

            if (!NabelCorridor)
            {
                return false;
            }

            NabelObjective? best = null;

            foreach (var o in NabelObjectives)
            {
                if (!o.Active || o.Hp <= 0 || o.RoomId != p.RoomId || o.Kind != NabelObjectiveKind.CorridorMob || !InRange(o.Position))
                {
                    continue;
                }

                if (best == null || NabelMobElite(o.Variant) && !NabelMobElite(best.Variant) ||
                                   NabelMobElite(o.Variant) == NabelMobElite(best.Variant) && (o.MaxHp > best.MaxHp || o.MaxHp == best.MaxHp && o.Id < best.Id))
                {
                    best = o;
                }
            }

            if (best == null)
            {
                return false;
            }

            id = -1000 - best.Id;
            at = best.Position;
            return true;
        }

        public const string DarkCruelVp2First = "atdarkcruelvp2attack1st_body.ani", DarkCruelVp2Second = "atdarkcruelvp2attack2nd_body.ani",
            DarkCruelVp2Fail = "atdarkcruelvp2attackfail_body.ani";
        public const float DarkCruelVp2FirstSeconds = .48f, DarkCruelVp2FailSeconds = .42f;

        // true while `p` is in a VP2 다크 크루얼 cast
        public static bool DarkCruelVp2Cast(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleDarkTemplar || p.ActionDuration <= 0f || p.VpMissSeq != p.ActionSequence || p.VpMissSkill <= 0
                || (int)p.ActiveSkill != p.VpMissSkill)
            {
                return false;
            }

            var d = SkillBook.For(p, p.ActiveSkill);
            return d.SourceListIndex == 71 && d.OwnerJob == CharacterJob.FemaleDarkTemplar && RaidVpEffects.Choice(p, d.Id) == 2;
        }

        // 0 = the first body still plays / not this cast, 1 = success (first slash hit before the first body ended), 2 = fail.
        //  Here the cast's own hit count (VpHits, the 실패 시 쿨타임 보정 counter): only hit 0 exists before 480 ms.
        public static int DarkCruelVp2State(PlayerState p)
        {
            return !DarkCruelVp2Cast(p) || p.ActionElapsed < DarkCruelVp2FirstSeconds ? 0 : p.VpHits > 0 ? 1 : 2;
        }

        // fail branch: the fail body (420 ms) replaces the second body, whose AEffect explosion (the hits after the first slash) is never created
        void DarkCruelVp2Branch(PlayerState p)
        {
            float end = DarkCruelVp2FirstSeconds + DarkCruelVp2FailSeconds;

            if (!DarkCruelVp2Cast(p) || p.ActionElapsed < DarkCruelVp2FirstSeconds || p.VpHits > 0 || p.ActionDuration <= end)
            {
                return;
            }

            var d = SkillBook.For(p, p.ActiveSkill);
            p.ActionDuration = end;
            p.AttackTime = Math.Min(p.AttackTime, Math.Max(0f, end - p.ActionElapsed) / Math.Max(.0001f, p.ActionRate));
            int slashes = Math.Max(1, d.Hits[0].Repeat); // zone hit indices count every repeat: 0 .. Repeat - 1 = the first slash

            Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == p.Id && z.RoomId == p.RoomId && z.Skill == (int)d.Id
                && z.SourceAction == p.ActionSequence && z.HitIndex >= slashes);
        }

        void FinishDarkEvolutionCast(PlayerState p, SkillDef d)
        {
            int choice = RaidVpEffects.Choice(p, d.Id);

            if (choice == 0)
            {
                return;
            }

            int skill = d.SourceListIndex;

            if (skill == 78 && choice == 2)
            {
                p.Cooldowns[(int)SkillBook.DarkHide.Id] = 0;
            }

            if (skill == 43 && choice == 2)
            {
                var hit = d.Hits[0];
                p.DarkEvolutionAshStart = TickIndex + SourceBuffTicks(hit.Delay / p.ActionRate);
                p.DarkEvolutionAshEnd = p.DarkEvolutionAshStart + SourceBuffTicks(5f);
                p.DarkEvolutionAshRoom = p.RoomId;
                p.DarkEvolutionAshPosition = p.Position + new RaidVector(hit.Offset.x * p.Facing, hit.Offset.y);
                p.DarkEvolutionAshHalf = hit.Half;
            }

            int target = 0;
            RaidVector point = RaidVector.zero;

            if (skill == 105 && choice == 1)
            {
                DarkStrongest(p, out target, out point);
            }

            foreach (var z in Zones)
            {
                if (!z.FromPlayer
                    || z.OwnerId != p.Id
                    || z.Skill != (int)d.Id
                    || z.SourceAction != p.ActionSequence
                    || z.RoomId != p.RoomId)
                {
                    continue;
                }

                if (skill == 69 && choice == 2 || skill == 70 && choice == 1 && z.HitIndex == 1 ||
                                   skill == 105 || skill == 106 && choice == 1)
                {
                    z.BoxEntry = -1;
                }

                if (skill == 105 && choice == 1)
                {
                    z.TargetId = target;
                    z.Center = point;
                    z.Follow = false;
                    z.RestoredDarkMode = 4;
                }

                if (skill == 71 && choice == 1 && z.HitIndex >= 2)
                {
                    z.RestoredDarkMode = 3;
                }
            }
        }

        void DarkCruelContact(AttackZone z, int target, SkillDef skill)
        {
            var owner = Players.Find(p => p.Id == z.OwnerId && p.RoomId == z.RoomId);

            if (owner == null)
            {
                return;
            }

            int choice = RaidVpEffects.Choice(owner, skill.Id);

            if (choice == 1 && z.HitIndex < 2 && DarkStrongest(owner, out var id, out var center))
            {
                foreach (var cut in Zones)
                {
                    if (cut.OwnerId == z.OwnerId && cut.RoomId == z.RoomId && cut.Skill == z.Skill &&
                    cut.SourceAction == z.SourceAction && cut.RestoredDarkMode == 3)
                    {
                        cut.RestoredDarkMode = 2;
                        cut.BoxEntry = -1;
                        cut.TargetId = id;
                        cut.Center = center;
                    }
                }
            }
            else if (choice == 2 && target <= -1000)
            {
                var mob = NabelObjectives.Find(o => o.Id == -1000 - target
                    && o.Active
                    && o.RoomId == z.RoomId
                    && o.Kind == NabelObjectiveKind.CorridorMob);

                if (mob != null && !NabelMobElite(mob.Variant))
                {
                    mob.Position = z.Center;
                    mob.RestoredLateDarkHoldUntil = Math.Max(mob.RestoredLateDarkHoldUntil, TickIndex + SourceBuffTicks(5f));
                }
            }
        }
    }
}
