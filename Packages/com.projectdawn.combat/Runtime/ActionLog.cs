#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectDawn.Combat
{
    // Everything that moved one encounter forward: the opening state, and per finalized tick the applied inputs and connection
    // changes. Running it again on the same build gives the same fight, so a replay can be made after the result is known.
    // Boss patterns are not stored: the Forest boss runs its own AI inside the simulation and takes no host proposal.
    // Written on the room thread only. After EncounterEngine.DetachLog nobody writes and any one thread may run it.
    public sealed class ActionLog
    {
        const int MaxBytes = 8 << 20;

        struct Last
        {
            public int X, Y, Buttons;
            public long Value;
        }

        readonly CombatState start;
        readonly int[] players;
        readonly Last[] last;
        byte[] data = new byte[1024];
        int size;
        long tick;

        public int Size => size;

        // Set when something happened that this format does not carry. Such a log must not be used.
        public string? Broken { get; private set; }

        internal ActionLog(CombatState opening)
        {
            start = opening.Clone();
            tick = opening.Tick;
            players = opening.Content?.PlayerIds.ToArray() ?? Array.Empty<int>();
            last = new Last[players.Length];
            if (opening.Content == null || opening.Content.ContentId != RaidCatalog.Ergon || players.Length > 8) Broken = "content";
        }

        internal void Fail(string reason)
        {
            Broken ??= reason;
            data = Array.Empty<byte>();
            size = 0;
        }

        internal void Add(long at, Dictionary<int, (bool Connected, bool Departed)>? presence,
            IReadOnlyList<InputReceipt>? inputs, IReadOnlyList<HostProposal>? proposals)
        {
            if (Broken != null || (presence == null && (inputs == null || inputs.Count == 0))) return;
            if (size > MaxBytes) { Fail("size"); return; }

            Put((ulong)(at - tick));
            tick = at;
            Put((ulong)((inputs?.Count ?? 0) << 4 | (presence?.Count ?? 0)));

            if (presence != null)
                foreach (var p in presence)
                    Byte(Slot(p.Key) | (p.Value.Connected ? 8 : 0) | (p.Value.Departed ? 16 : 0));

            if (inputs == null) return;
            // The step orders inputs by key. Keep that order so new keys can be numbered from it.
            foreach (var receipt in inputs.OrderBy(x => x.Input.Key))
            {
                var i = receipt.Input;
                int slot = Slot(i.Key.Player);
                if (i.Kind != InputKind.Controls || slot < 0) { Fail("input"); return; }
                bool approved = false;
                if (proposals != null)
                    foreach (var p in proposals)
                        approved |= p.Definition == RaidContentRules.ControlsDefinition && p.Actor == i.Key.Player
                            && p.Origin.HasValue && p.Origin.Value.Equals(i.Key);
                ref var old = ref last[slot];
                bool same = old.X == i.MoveX && old.Y == i.MoveY && old.Buttons == i.Buttons && old.Value == i.Value;
                Byte(slot | (approved ? 8 : 0) | (same ? 16 : 0));
                if (same) continue;
                Put(Zig(i.MoveX));
                Put(Zig(i.MoveY));
                Put((uint)i.Buttons);
                Put((ulong)i.Value);
                old = new Last { X = i.MoveX, Y = i.MoveY, Buttons = i.Buttons, Value = i.Value };
            }
        }

        // Runs the fight from the start through the given tick. The state belongs to the caller only during the callback.
        // The callback returns false to stop.
        public void Run(long through, Func<CombatState, bool> each)
        {
            if (Broken != null) throw new InvalidOperationException("Incomplete action log: " + Broken);
            var state = start.Clone();
            var rules = RaidContentRules.Create();
            var now = new Last[players.Length];
            int at = 0;
            long next = size > 0 ? start.Tick + (long)Get(ref at) : long.MaxValue, sequence = 0;
            var none = Array.Empty<InputReceipt>();
            var noProposals = Array.Empty<HostProposal>();
            if (!each(state)) return;

            for (long t = start.Tick + 1; t <= through; t++)
            {
                IReadOnlyList<InputReceipt> inputs = none;
                IReadOnlyList<HostProposal> proposals = noProposals;

                if (t == next)
                {
                    int head = (int)Get(ref at), changes = head & 15, count = head >> 4;

                    if (changes > 0)
                    {
                        var presence = new Dictionary<int, (bool, bool)>();
                        for (int i = 0; i < changes; i++)
                        {
                            int b = data[at++];
                            presence[players[b & 7]] = ((b & 8) != 0, (b & 16) != 0);
                        }
                        EncounterEngine.ApplyPresence(state, presence);
                    }

                    if (count > 0)
                    {
                        var list = new List<InputReceipt>(count);
                        var approvals = new List<HostProposal>(count);
                        for (int i = 0; i < count; i++)
                        {
                            int b = data[at++], slot = b & 7;
                            if ((b & 16) == 0)
                                now[slot] = new Last
                                {
                                    X = Zag(Get(ref at)),
                                    Y = Zag(Get(ref at)),
                                    Buttons = (int)(uint)Get(ref at),
                                    Value = (long)Get(ref at)
                                };
                            var v = now[slot];
                            var key = new InputKey(1, players[slot], 1, ++sequence);
                            list.Add(new InputReceipt(new PlayerInput(key, 0, 1, InputKind.Controls, v.Value, v.X, v.Y, v.Buttons),
                                Admission.Admitted, 0, t));
                            if ((b & 8) != 0)
                                approvals.Add(new HostProposal(1, 1, -sequence, t, key.Player, RaidContentRules.ControlsDefinition, key));
                        }
                        inputs = list;
                        proposals = approvals;
                    }

                    next = at < size ? t + (long)Get(ref at) : long.MaxValue;
                }

                CombatStep.Run(state, t, inputs, proposals, rules);
                if (!each(state)) return;
            }
        }

        int Slot(int player) => Array.IndexOf(players, player);

        static ulong Zig(int v) => (uint)(v << 1 ^ v >> 31);

        static int Zag(ulong v) => (int)((uint)v >> 1) ^ -(int)(v & 1);

        void Byte(int v)
        {
            if (size == data.Length) Array.Resize(ref data, size * 2);
            data[size++] = (byte)v;
        }

        void Put(ulong v)
        {
            for (; v > 127; v >>= 7) Byte((int)(v & 127) | 128);
            Byte((int)v);
        }

        ulong Get(ref int at)
        {
            ulong v = 0;
            for (int shift = 0; ; shift += 7)
            {
                byte b = data[at++];
                v |= (ulong)(b & 127) << shift;
                if (b < 128) return v;
            }
        }
    }
}
