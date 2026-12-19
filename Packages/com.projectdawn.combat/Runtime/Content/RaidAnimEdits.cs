#nullable disable
using System;
using System.Collections.Generic;

namespace DnfRaidDemo
{
    // 2026-12-08 (user: "애니메이션 속도 ... 우리도 에딧할수있음좋을텐데" -> "같이 가야지 할거면 제대로"): the project's edits of a skill's timing, applied
    //  to the picture and the judgement together. Data: Data/AnimOverrides/skills.json -> Tools/GenerateAnimEdits.py -> RaidAnimEdits.Generated.cs
    //  (editor window ProjectDawn > 스킬 타이밍 편집). Every PC job goes through the same three points of the sim:
    //   * the action clock (PlayerState.ActionElapsed) stays in the skill's ORIGINAL time -- the body frames, effects, sounds, hurtboxes and
    //     every original constant compared with it keep their meaning -- but advances slower / faster inside an edited span (Warp segments:
    //     original from..to plays scale times as long), so the picture follows the edit on its own;
    //   * the attack zones, which run on their own clock, start / last at the warped times of their hits;
    //   * the recovery lock (AttackTime) ends at the warped lock.
    //  Hit / lock / length edits (events) are in original time too. Without edits (the shipped state) nothing here runs.
    //  Keys: SkillDef.Key ("outrage", a VP variant "outrage_vp1"), else "id<n>". Not covered: boss / mob actions (their own clocks).
    public static partial class RaidAnimEdits
    {
        public sealed class Edit
        {
            public string Key;
            public float[] Warp = Array.Empty<float>(); // from, to, scale per segment (original seconds; sorted, not overlapping)
            public float Lock = -1f, Duration = -1f;
            public int[] HitIndex = Array.Empty<int>();
            public float[] HitDelay = Array.Empty<float>(), HitActive = Array.Empty<float>(); // < 0 = unchanged
        }

        static Dictionary<string, Edit> byKey;
        static Edit[] active;

        static Edit[] Active => active ?? Generated;

        public static bool Any => Active.Length > 0;

        // tests only: run with these edits instead of the generated table (null = back to the table)
        public static void SetForTests(Edit[] edits)
        {
            active = edits;
            byKey = null;
        }

        public static string KeyOf(SkillDef d) => d == null ? "" : !string.IsNullOrEmpty(d.Key) ? d.Key : "id" + (int)d.Id;

        public static Edit Find(SkillDef d)
        {
            if (d == null || Active.Length == 0)
            {
                return null;
            }

            if (byKey == null)
            {
                var map = new Dictionary<string, Edit>(StringComparer.Ordinal);

                foreach (var e in Active)
                {
                    map[e.Key] = e;
                }

                byKey = map;
            }

            return byKey.TryGetValue(KeyOf(d), out var found) ? found : null;
        }

        // original time -> edited time (both from the action start, in the cast's rate units)
        public static float Warp(Edit e, float s)
        {
            if (e == null)
            {
                return s;
            }

            float t = s;
            var w = e.Warp;

            for (int i = 0; i + 2 < w.Length; i += 3)
            {
                float over = Math.Min(s, w[i + 1]) - w[i];

                if (over > 0f)
                {
                    t += over * (w[i + 2] - 1f);
                }
            }

            return t;
        }

        // the original-time clock after spending `budget` edited seconds from `s`
        public static float Advance(Edit e, float s, float budget)
        {
            var w = e.Warp;
            int guard = 0;

            while (budget > 0f && guard++ < 64)
            {
                float scale = 1f, next = float.MaxValue;

                for (int i = 0; i + 2 < w.Length; i += 3)
                {
                    if (s >= w[i] && s < w[i + 1])
                    {
                        scale = w[i + 2];
                        next = w[i + 1];
                        break;
                    }

                    if (w[i] > s && w[i] < next)
                    {
                        next = w[i];
                    }
                }

                if (next == float.MaxValue)
                {
                    return s + budget / scale;
                }

                float cost = (next - s) * scale;

                if (budget < cost)
                {
                    return s + budget / scale;
                }

                budget -= cost;
                s = next;
            }

            return s;
        }

        // every definition a player action can play: the catalog, each job's basic combo steps, dash attack, frenzy basics and the VP
        //  pattern variants ("<key>_vp<n>") -- the editor's list (one entry per key)
        public static List<SkillDef> EditableDefs()
        {
            var list = new List<SkillDef>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void Add(SkillDef d)
            {
                if (d != null && d.Duration > 0f && seen.Add(KeyOf(d)))
                {
                    list.Add(d);
                }
            }

            foreach (var d in SkillBook.All)
            {
                Add(d);
            }

            foreach (CharacterJob job in Enum.GetValues(typeof(CharacterJob)))
            {
                for (int step = 1; step <= 30; step++)
                {
                    Add(SkillBook.BasicForStep(job, step));
                }
            }

            Add(RaidDashAttack.Attack);

            for (int step = 0; step < 4; step++)
            {
                Add(RaidFrenzy.Attack(step));
            }

            foreach (var d in SkillBook.All)
            {
                if (d == null || string.IsNullOrEmpty(d.Key))
                {
                    continue;
                }

                for (int vp = 1; vp <= 3; vp++)
                {
                    var v = RaidPcSkills.Variant(d, vp);

                    if (v != null && v != d)
                    {
                        Add(v);
                    }
                }
            }

            return list;
        }

        public static float DurationOf(SkillDef d)
        {
            var e = Find(d);
            return e != null && e.Duration >= 0f ? e.Duration : d.Duration;
        }

        public static float LockOf(SkillDef d)
        {
            var e = Find(d);
            return e != null && e.Lock >= 0f ? e.Lock : d.Lock;
        }

        // the recovery lock in edited time (callers divide by the cast rate as before)
        public static float WarpedLock(SkillDef d)
        {
            var e = Find(d);
            return e == null ? d.Lock : Warp(e, e.Lock >= 0f ? e.Lock : d.Lock);
        }

        public static float HitDelay(Edit e, int index, float original)
        {
            int i = e == null ? -1 : Array.IndexOf(e.HitIndex, index);
            return i >= 0 && e.HitDelay[i] >= 0f ? e.HitDelay[i] : original;
        }

        public static float HitActive(Edit e, int index, float original)
        {
            int i = e == null ? -1 : Array.IndexOf(e.HitIndex, index);
            return i >= 0 && e.HitActive[i] >= 0f ? e.HitActive[i] : original;
        }
    }
}
