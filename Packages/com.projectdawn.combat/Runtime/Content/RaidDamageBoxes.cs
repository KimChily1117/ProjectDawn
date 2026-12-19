#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v189 (user 2026-11-14: "피격 상자 먼저"): the original [DAMAGE BOX] of the player's current body frame, for the judgements the
    //  Design: Research/DAMAGE-BOX-SERVER-DESIGN-20261114.md. Data: RaidDamageBoxes.Generated.cs (Tools/GenerateDamageBoxes.py).
    //  STEP 1 = this file + RaidSimulation.PlayerMotion.cs: the server knows the motion and can look the boxes up. NO judgement reads
    //  them yet.
    // Source facts:
    //   * a frame holds zero or more boxes x y z w d h (px from the feet: x forward, y depth, z up); a frame without one cannot be
    //     hit by those judgements (awakening bodies have none);
    //   * frame times are the ANI's own [DELAY] ms; a looping ANI wraps, the others stay on their last frame.
    // Mapping of this game's own player states to the .chr motions (the states themselves are this project's, not the original's):
    //   idle -> [waiting motion], walking -> [move motion], running -> [dash motion], a hit (StunTime) -> [damage motion 1],
    //   dead -> [down motion]'s last frame, a skill -> its body ANI chain at the cast's own clock (ActionElapsed).
    //   This project's jump has no take-off frames (frames 0 .. a - 1): rising starts at a. MotionSeq 0 rising, 1 falling, 2 landing.
    // NOT settled (marked Assumed in Lookup's result):
    //   * the dodge (SkillId.Dash, this game's own move) and the guard pose have no original state to copy: dash.ani / guard.ani;
    //   * which of [damage motion 1 / 2] a hit takes; whether hit-stop holds the frame; a skill without a body chain -> idle box.
    public enum PlayerMotionKind
    {
        Stay = 0, Move = 1, Dash = 2, Jump = 3, Damage = 4, Down = 5, Guard = 6, Skill = 7
    }

    public static partial class RaidDamageBoxes
    {
        public sealed class Clip
        {
            public readonly string Id;
            public readonly bool Loop;
            public readonly int TotalMs;
            public readonly int[] StartMs;
            // the boxes in use (RaidBoxEdits applied) and the generated originals
            public int[] BoxStart { get; private set; }
            public short[] Boxes { get; private set; }
            public readonly int[] OriginalBoxStart;
            public readonly short[] OriginalBoxes;

            public Clip(string id, bool loop, int totalMs, int[] startMs, int[] boxStart, short[] boxes)
            {
                Id = id;
                Loop = loop;
                TotalMs = totalMs;
                StartMs = startMs;
                BoxStart = OriginalBoxStart = boxStart;
                Boxes = OriginalBoxes = boxes;
            }

            internal void ApplyEdits()
            {
                var edits = RaidBoxEdits.For(RaidBoxEdits.Damage, Id);

                if (edits == null)
                {
                    BoxStart = OriginalBoxStart;
                    Boxes = OriginalBoxes;
                    return;
                }

                RaidBoxEdits.Build(OriginalBoxes, OriginalBoxStart, edits, out var b, out var s);

                // never leave a reader with a long start table over a short box array: the longer box array goes in first
                if (b.Length >= Boxes.Length)
                {
                    Boxes = b;
                    BoxStart = s;
                }
                else
                {
                    BoxStart = s;
                    Boxes = b;
                }
            }
            public int Frames => StartMs.Length;

            // the frame shown at `ms`: a loop wraps, a one-shot ANI holds its last frame
            public int FrameAt(int ms)
            {
                if (StartMs.Length == 0)
                {
                    return -1;
                }

                if (ms < 0)
                {
                    ms = 0;
                }

                if (Loop && TotalMs > 0)
                {
                    ms %= TotalMs;
                }
                else if (ms >= TotalMs)
                {
                    return StartMs.Length - 1;
                }

                int f = 0;

                while (f + 1 < StartMs.Length && StartMs[f + 1] <= ms)
                {
                    f++;
                }

                return f;
            }

            public int BoxCount(int frame) => frame < 0 ? 0 : BoxStart[frame + 1] - BoxStart[frame];
        }

        public struct Box
        {
            public int X, Y, Z, W, D, H;
        }

        public struct Result
        {
            public Clip Clip;
            public int Frame, Count;
            public bool Assumed;
        }
        static Dictionary<string, Clip> byId;

        // RaidBoxEdits: the monster clips are patched when the tables are first touched (static constructor: after every generated
        //  field of the partial class), the player clips when Find builds its dictionary (the job clips are added there)
        static RaidDamageBoxes()
        {
            if (RaidBoxEdits.Any)
            {
                foreach (var c in MonsterGenerated)
                {
                    c.ApplyEdits();
                }
            }
        }

        internal static void ApplyEdits()
        {
            foreach (var c in MonsterGenerated)
            {
                c.ApplyEdits();
            }

            foreach (var c in All)
            {
                c.ApplyEdits();
            }
        }

        static partial void AddJobClips(Dictionary<string, Clip> clips);

        public static Clip Find(string id)
        {
            if (byId == null)
            {
                var d = new Dictionary<string, Clip>(StringComparer.Ordinal);

                foreach (var c in Generated)
                {
                    d[c.Id] = c;
                }

                AddJobClips(d);

                if (RaidBoxEdits.Any)
                {
                    foreach (var c in d.Values)
                    {
                        c.ApplyEdits();
                    }
                }

                byId = d;
            }

            Clip clip;
            return id != null && byId.TryGetValue(id, out clip) ? clip : null;
        }

        public static int ClipCount
        {
            get
            {
                Find(null);
                return byId.Count;
            }
        }

        public static IEnumerable<Clip> All
        {
            get
            {
                Find(null);
                return byId.Values;
            }
        }

        static string JobName(CharacterJob job)
        {
            switch (job)
            {
                case CharacterJob.Berserker:
                    return "swordman";
                case CharacterJob.Muse:
                    return "archer";
                case CharacterJob.FemaleDarkTemplar:
                    return "darktemplar";
                case CharacterJob.FemaleElementalist:
                    return "elementalist";
                case CharacterJob.FemaleNenMaster:
                    return "nenmaster";
                default:
                    return "";
            }
        }
        static readonly string[] MotionClip = { "stay", "move", "dash", "jump", "damage1", "down", "guard", null };

        public static void JumpSections(CharacterJob job, out int a, out int b, out int c)
        {
            if (job == CharacterJob.Muse)
            {
                a = 1;
                b = 4;
                c = 6;
            }
            else
            {
                a = 1;
                b = 8;
                c = 15;
            }
        }

        // the frame reached `ms` after the section began at `from`; a falling part loops back to B when it reaches C - 1
        static int JumpFrame(Clip clip, int seq, int ms, int a, int b, int c)
        {
            int f = seq == 0 ? a : seq == 1 ? b : c, last = clip.Frames - 1;

            if (f > last)
            {
                return last;
            }

            for (int guard = 0; guard < 10000; guard++)
            {
                int d = (f + 1 < clip.Frames ? clip.StartMs[f + 1] : clip.TotalMs) - clip.StartMs[f];

                if (seq == 0 && f >= b - 1 || seq == 2 && f >= last || ms < d)
                {
                    return f;
                }

                ms -= d;
                f++;

                if (seq == 1 && f >= c - 1)
                {
                    f = b;
                }
            }

            return f;
        }

        // the body chain of a cast: the VP variant's own chain when it has one, the Muse keys without their "muse_" prefix
        public static Clip SkillClip(PlayerState p) => SkillClip(p, out _);

        static Clip SkillClip(PlayerState p, out float elapsed)
        {
            elapsed = p.ActionElapsed;
            var def = SkillBook.For(p, p.MotionSkill);

            if (def == null || string.IsNullOrEmpty(def.Key))
            {
                return null;
            }

            string job = JobName(p.Job), key = def.Key.StartsWith("muse_", StringComparison.Ordinal) ? def.Key.Substring(5) : def.Key;

            if ((int)p.Job >= 2)
            {
                return Find(job + "/body/" + SkillBook.BodyClip(def, p.ActionElapsed, out elapsed, p.ActionDuration));
            }

            int vp = p.SkillVp != null && (int)p.MotionSkill < p.SkillVp.Length ? p.SkillVp[(int)p.MotionSkill] : 0;
            return (vp > 0 ? Find(job + "/skill/" + key + "_vp" + vp) : null) ?? Find(job + "/skill/" + key);
        }

        // the clip and frame the player's body is in at `tick`
        public static Result Lookup(PlayerState p, int tick)
        {
            var r = new Result();
            var kind = (PlayerMotionKind)p.Motion;
            string job = JobName(p.Job);
            int ms = (int)Math.Round((tick - p.MotionStartTick) * 1000.0 / 60.0);

            if (kind == PlayerMotionKind.Skill)
            {
                r.Clip = SkillClip(p, out var local);

                if (r.Clip != null)
                {
                    ms = (int)Math.Round(local * 1000.0); // the cast's own clock (ActionRate applied)
                }
                else
                {
                    r.Clip = Find(job + "/stay");
                    r.Assumed = true;
                }
            }
            else
            {
                r.Clip = Find(job + "/" + MotionClip[(int)kind]) ?? Find(job + "/stay");
                r.Assumed = kind == PlayerMotionKind.Guard
                    || kind == PlayerMotionKind.Damage
                    || kind == PlayerMotionKind.Dash && p.DashTime > 0f;

                if (kind == PlayerMotionKind.Down && r.Clip != null)
                {
                    ms = r.Clip.TotalMs; // lying: the last frame
                }

                if (kind == PlayerMotionKind.Jump && (int)p.Job >= 2)
                {
                    r.Assumed = true; // Native jump-phase split is unverified for these families; use their own authored timeline.
                }

                if (kind == PlayerMotionKind.Jump && (int)p.Job < 2 && r.Clip != null)
                {
                    JumpSections(p.Job, out int a, out int b, out int c);
                    r.Frame = JumpFrame(r.Clip, p.MotionSeq, ms, a, b, c);
                    r.Count = r.Clip.BoxCount(r.Frame);
                    return r;
                }
            }

            if (r.Clip == null)
            {
                r.Frame = -1;
                return r;
            }

            r.Frame = r.Clip.FrameAt(ms);
            r.Count = r.Clip.BoxCount(r.Frame);
            return r;
        }

        public static Box Get(Result r, int index)
        {
            int o = (r.Clip.BoxStart[r.Frame] + index) * 6;
            var b = r.Clip.Boxes;
            return new Box { X = b[o], Y = b[o + 1], Z = b[o + 2], W = b[o + 3], D = b[o + 4], H = b[o + 5] };
        }
    }
}
