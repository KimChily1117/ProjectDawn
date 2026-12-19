#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectDawn.Combat
{
    // Server-owned presentation barrier. It never grants rewards or changes combat outcomes.
    public sealed class RaidClearCinematic
    {
        public const int FadeMs = 2000, VideoMs = 40720, NabelVideoMs = 103800;

        // Each raid plays its own clear video (StreamingAssets/Cinematics); Bakal keeps bakal-clear.mp4.
        // 2026-12-11 깨어난 숲 (극): no clear video exists for it (PROJECT RULE: 0 ms, only the fade; the client skips the player)
        public static int VideoMsFor(int raid) => RaidCatalog.Normalize(raid) == RaidCatalog.Nabel ? NabelVideoMs : raid == RaidCatalog.Ergon ? 0 : VideoMs;

        public static string? VideoFileFor(int raid) => RaidCatalog.Normalize(raid) == RaidCatalog.Nabel
            ? "Cinematics/nabel-clear.mp4"
            : raid == RaidCatalog.Ergon ? null : "Cinematics/bakal-clear.mp4";

        public long Encounter
        {
            get;
        }

        public long StartMs
        {
            get;
        }

        public int PresentationMs
        {
            get;
        }
        public long EndMs => StartMs + FadeMs + PresentationMs;
        readonly HashSet<int> original, active, votes = new HashSet<int>();
        public int Viewers => active.Count;
        public int Required => Viewers / 2 + 1;
        public int Votes => votes.Count(s => active.Contains(s));
        public int[] VotedSlots => votes.Where(s => active.Contains(s)).OrderBy(s => s).ToArray();

        public bool Complete
        {
            get; private set;
        }
        public string Reason { get; private set; } = "";
        public int Revision { get; private set; } = 1;

        public RaidClearCinematic(long encounter, IEnumerable<int> slots, long startMs, int presentationMs = VideoMs)
        {
            if (presentationMs < 0 || presentationMs > 300000)
            {
                throw new ArgumentOutOfRangeException(nameof(presentationMs));
            }

            PresentationMs = presentationMs;
            Encounter = encounter;
            StartMs = startMs;
            original = new HashSet<int>(slots);
            active = new HashSet<int>(original);
        }

        public bool Advance(long now, IEnumerable<int> connected)
        {
            if (Complete)
            {
                return false;
            }

            int prior = Revision;
            var next = new HashSet<int>(connected.Where(original.Contains));

            if (!active.SetEquals(next))
            {
                active.Clear();
                active.UnionWith(next);
                Revision++;
            }

            if (active.Count == 0)
            {
                Finish("NoViewers");
            }
            else if (now >= EndMs)
            {
                Finish("Finished");
            }
            else if (now >= StartMs + FadeMs && Votes >= Required)
            {
                Finish("MajoritySkip");
            }

            return Revision != prior;
        }

        public bool Vote(long encounter, int slot, long now)
        {
            if (Complete || encounter != Encounter || !active.Contains(slot) || now < StartMs + FadeMs || now >= EndMs || !votes.Add(slot))
            {
                return false;
            }

            Revision++;

            if (Votes >= Required)
            {
                Finish("MajoritySkip");
            }

            return true;
        }

        void Finish(string reason)
        {
            Complete = true;
            Reason = reason;
            Revision++;
        }
    }
}
