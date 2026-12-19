using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 p3 -- ANI inner loops of the composed phase-3 clips (Resources/Ergon/p3_index.json "clips"[id].innerLoops, written by
        //  Tools/ImportErgonP3Layers.py): the clip holds the [LOOP START] .. [LOOP END] section once at [fromMs, toMs); the original plays
        //  it N + 1 = plays times ([LOOP END] N, memory ani-inner-loop-rule). P3ClipMs maps an action / object clock to the clip clock.
        //  PROJECT RULE (layers whose loop sections start at different times, 25 clips): the latest-starting section is used (all of them
        //  have the same period, so after that point every layer repeats with it).
        internal sealed partial class ErgonPresenter
        {
            // p3_index.json → AuditErgonP3Bindings.py --write. Only resolved onset/frame cues
            // on a unique parent motion. No extra simulation, damage events or network fields.
            [System.Serializable]
            sealed class P3Attachment
            {
                public string parent = null, clip = null;
                public float ms = 0;
                public int y = 0, z = 0;
            }

            [System.Serializable]
            sealed class P3AttachmentData { public P3Attachment[] rows = null; }

            Dictionary<string, List<P3Attachment>> p3Attachments;

            void P3LoadAttachments()
            {
                p3Attachments = new Dictionary<string, List<P3Attachment>>();
                var file = Resources.Load<TextAsset>("Ergon/p3_attachments");
                var rows = file == null ? null : JsonUtility.FromJson<P3AttachmentData>(file.text)?.rows;
                if (rows == null)
                {
                    Debug.LogWarning("[ERGON] p3_attachments missing");
                    return;
                }
                foreach (var row in rows)
                {
                    if (!p3Attachments.TryGetValue(row.parent, out var group))
                        p3Attachments.Add(row.parent, group = new List<P3Attachment>());
                    group.Add(row);
                }
                Debug.Log("[ERGON] phase-3 object bindings: " + rows.Length);
            }

            // PROJECT RULE: only the object's replicated pose is available, so an attachment
            // uses the displayed parent anchor while its motion is active. Never invent a
            // free-standing position after a despawn. Draw negative Y behind the parent.
            bool P3Composite(string id, float ms, Vector2 at, int facing, bool loop, float scale)
            {
                if (ms < 0f || !A.fx.ContainsKey(id)) return false;
                if (p3Attachments == null) P3LoadAttachments();
                p3Attachments.TryGetValue(id, out var group);
                if (group != null) P3Attached(group, ms, at, facing, true);
                bool drawn = A.DrawEffect(id, P3ClipMs(id, ms) / 1000f, at, A.NfK(id) * scale, facing, Color.white, loop);
                if (group != null) P3Attached(group, ms, at, facing, false);
                return drawn;
            }

            void P3Attached(List<P3Attachment> group, float ms, Vector2 at, int facing, bool behind)
            {
                foreach (var row in group)
                {
                    float age = ms - row.ms;
                    if (age < 0 || (row.y < 0) != behind || !A.fx.ContainsKey(row.clip)) continue;
                    var offset = P3At(0, row.y, row.z) - P3At(0, 0);
                    ErFull(row.clip, P3ClipMs(row.clip, age) / 1000f, at + offset, facing, false);
                }
            }

            struct P3Loop
            {
                public float From, Span;
                public int Plays;
            }

            Dictionary<string, P3Loop> p3Loops;

            internal void PreparePhase3Metadata()
            {
                if (p3Attachments == null) P3LoadAttachments();
                if (p3Loops == null) P3LoadLoops();
                // P3Crystal is the first renderer to query the body tables. Build their
                // lazy lookup during loading as well, before the first crystal appears.
                long start = FrameCosts ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                int clips = RaidDamageBoxes.ClipCount;
                if (FrameCosts)
                {
                    double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    Debug.Log(System.FormattableString.Invariant($"[P3_TABLES] clips={clips} prepareMs={ms:F2}"));
                }
            }

            void P3LoadLoops()
            {
                p3Loops = new Dictionary<string, P3Loop>();
                var doc = Resources.Load<TextAsset>("Ergon/p3_index");

                if (doc == null)
                {
                    Debug.LogWarning("[ERGON] Resources/Ergon/p3_index missing (Tools/ImportErgonP3Layers.py): phase-3 inner loops play once");
                    return;
                }

                string text = doc.text;
                int clips = text.IndexOf("\"clips\"", System.StringComparison.Ordinal);
                int end = text.IndexOf("\"createdAnimations\"", System.StringComparison.Ordinal);

                if (clips < 0)
                {
                    return;
                }

                if (end < clips)
                {
                    end = text.Length;
                }

                var keys = new Regex("\"(ergon3_[a-z0-9_]+)\"\\s*:\\s*\\{");
                var loop = new Regex("\"plays\"\\s*:\\s*(\\d+)\\s*,\\s*\"fromMs\"\\s*:\\s*(-?[0-9.]+)\\s*,\\s*\"toMs\"\\s*:\\s*(-?[0-9.]+)");
                var found = new List<Match>();

                for (var m = keys.Match(text, clips); m.Success && m.Index < end; m = m.NextMatch())
                {
                    found.Add(m);
                }

                for (int n = 0; n < found.Count; n++)
                {
                    int from = found[n].Index, to = n + 1 < found.Count ? found[n + 1].Index : end;
                    var best = new P3Loop { From = -1f };

                    for (var l = loop.Match(text, from, LegacyFrameGui ? text.Length - from : to - from); l.Success && l.Index < to; l = l.NextMatch())
                    {
                        float f = float.Parse(l.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                        float t = float.Parse(l.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                        int plays = int.Parse(l.Groups[1].Value);

                        if (t > f && plays > 1 && f > best.From)
                        {
                            best = new P3Loop { From = f, Span = t - f, Plays = plays };
                        }
                    }

                    if (best.From >= 0f)
                    {
                        p3Loops[found[n].Groups[1].Value] = best;
                    }
                }

                Debug.Log("[ERGON] phase-3 inner loops: " + p3Loops.Count + " clips");
            }

            // clip ms for `ms` on the original clock (identity for clips without an inner loop)
            float P3ClipMs(string id, float ms)
            {
                if (p3Loops == null)
                {
                    P3LoadLoops();
                }

                if (ms <= 0f || !p3Loops.TryGetValue(id, out var l) || ms < l.From + l.Span)
                {
                    return ms;
                }

                float looped = l.Span * l.Plays;

                if (ms < l.From + looped)
                {
                    return l.From + (ms - l.From) % l.Span;
                }

                return ms - looped + l.Span; // after the last play: the rest of the clip
            }
        }
    }
}
