using System;
using System.Linq;

namespace Server.Game.Room
{
    // 2026-12-06 12-player alliance part B: Nabel 꿈의 간섭 (Docs/architecture/alliance-12p-20261206.md section 3, RaidSimulation.Interfere.cs).
    // ORIGINAL: dungeons [PARTY MAX] 3; a party may enter a dungeon another party is in while 꿈의 간섭 (60 s) runs, or in matching mode
    //  after the area's last monster (AG_System_Noti_Msg_Matching_0); the confirm window ArtificialGod_Interfere_Confirm shows the
    //  remaining battle time. Raid-buff charges are raid-wide. 2026-12-06 user decision 5: here ONLY while 꿈의 간섭 runs (no matching unlock).
    // Server side, pure bookkeeping under the alliance gate (no room state is touched here): where each party's seats are (home or a
    //  guest in another party's room), the pending confirm per party, and the raid-buff use / grant sums.
    internal sealed partial class RaidAllianceSession
    {
        public const int InterfereMaxParties = 3;
        readonly int[] seatsAt = { 0, 1, 2 };            // party -> the party whose room its seats are in (itself = home)
        readonly int[] pendingTarget = { -1, -1, -1 };   // party -> target of an offered confirm window, -1 none
        readonly long[] pendingUntil = new long[3];
        readonly int[] buffUses = new int[3], buffGrants = new int[3];
        public const long ConfirmTimeoutMs = 10000;  // project value: an unanswered confirm window lapses after 10 s
        public enum InterfereResult
        {
            Ok, NotNabel, SameParty, NoParty, NotActive, TargetNotFighting, TargetAway, Busy, Full, NoPending, Expired
        }
        public bool InterfereEnabled => state.ContentId == ProjectDawn.Combat.RaidCatalog.Nabel && state.Parties.Count(p => p.Size > 0) > 1;
        // 2026-12-06 user decision: two interfere modes (Docs/architecture/alliance-12p-20261206.md section 3-2).
        //  ORIGINAL (default): each party keeps its own instance and pattern timeline; a 꿈의 간섭 entry moves the party's OWN simulation to the
        //   held battlefield and only the boss HP is shared (NabelShareReport, RaidSimulation.NabelShare.cs).
        //  JOINT (non-original extension, portfolio): the guest party's seats move into the host instance and fight the host's patterns
        //   together (seat moves below). Server env PROJECT_DAWN_INTERFERE_JOINT=1 (default OFF), read once per alliance at creation.
        public static bool JointInterfereDefault => Environment.GetEnvironmentVariable("PROJECT_DAWN_INTERFERE_JOINT") == "1";
        public bool JointInterfere = JointInterfereDefault;
        public bool NabelShareEnabled => InterfereEnabled && !JointInterfere;

        public int SeatsAt(int party)
        {
            lock (gate)
            {
                return party >= 0 && party < InterfereMaxParties ? seatsAt[party] : -1;
            }
        }

        // seats present in a party's room: its own (when home) + guests
        int PresentIn(int room)
        {
            int n = 0;

            for (int q = 0; q < InterfereMaxParties; q++)
            {
                if (seatsAt[q] == room)
                {
                    n += state.Parties[q].Size;
                }
            }

            return n;
        }

        // Step 1: the leader of `from` asks to enter `to`'s dungeon. canInterfere = 꿈의 간섭 active (user decision 5; the matching-mode
        //  area-last-kill unlock is not used), read from `from`'s finalized simulation by its room. On Ok the confirm window is offered (S_RaidInterfere).
        public InterfereResult RequestInterfere(int from, int to, bool canInterfere, long nowMs)
        {
            lock (gate)
            {
                if (!InterfereEnabled)
                {
                    return InterfereResult.NotNabel;
                }

                if (from == to)
                {
                    return InterfereResult.SameParty;
                }

                if (from < 0
                    || to < 0
                    || from >= InterfereMaxParties
                    || to >= InterfereMaxParties
                    || state.Parties[from].Size == 0
                    || state.Parties[to].Size == 0)
                {
                    return InterfereResult.NoParty;
                }

                if (!canInterfere)
                {
                    return InterfereResult.NotActive;
                }

                if (state.Parties[to].Status != "Fighting")
                {
                    return InterfereResult.TargetNotFighting;
                }

                if (!JointInterfere && FieldOf(to) < 0)
                {
                    return InterfereResult.TargetNotFighting; // original mode: the target's dungeon = the battlefield it holds
                }

                if (seatsAt[to] != to)
                {
                    return InterfereResult.TargetAway; // the target party itself is a guest elsewhere: its room holds nobody of its own
                }

                if (seatsAt[from] != from)
                {
                    return InterfereResult.Busy;     // already a guest: return first
                }

                if (PresentIn(to) + state.Parties[from].Size > 12)
                {
                    return InterfereResult.Full;
                }

                pendingTarget[from] = to;
                pendingUntil[from] = nowMs + ConfirmTimeoutMs;
                return InterfereResult.Ok;
            }
        }

        // Step 2: the leader answers the window. Ok + accept -> the caller moves the seats (away at home, present at the target, the session
        //  binding with them); the bookkeeping changes here first so a second request cannot race it.
        public InterfereResult AnswerInterfere(int from, bool accept, long nowMs, out int to)
        {
            lock (gate)
            {
                to = from >= 0 && from < InterfereMaxParties ? pendingTarget[from] : -1;

                if (to < 0)
                {
                    return InterfereResult.NoPending;
                }

                pendingTarget[from] = -1;

                if (nowMs > pendingUntil[from])
                {
                    return InterfereResult.Expired;
                }

                if (!accept)
                {
                    return InterfereResult.NoPending;
                }

                if (state.Parties[to].Status != "Fighting" || seatsAt[to] != to)
                {
                    return InterfereResult.TargetNotFighting;
                }

                if (!JointInterfere)
                {
                    return FieldOf(to) >= 0
                        ? InterfereResult.Ok
                        : InterfereResult.TargetNotFighting; // original mode: no seat moves, the caller travels its own simulation
                }

                if (PresentIn(to) + state.Parties[from].Size > 12)
                {
                    return InterfereResult.Full;
                }

                seatsAt[from] = to;
                state.Revision++;
                return InterfereResult.Ok;
            }
        }

        // The guest party goes home (the target's dungeon ended, or it left): its seats are present at home again.
        public bool ReturnHome(int party)
        {
            lock (gate)
            {
                if (party < 0 || party >= InterfereMaxParties || seatsAt[party] == party)
                {
                    return false;
                }

                seatsAt[party] = party;
                state.Revision++;
                return true;
            }
        }

        // parties whose seats are guests in `host`'s room (to send home when that room's dungeon ends)
        public int[] GuestsOf(int host)
        {
            lock (gate)
            {
                return Enumerable.Range(0, InterfereMaxParties).Where(q => q != host && seatsAt[q] == host).ToArray();
            }
        }

        // Raid-wide raid-buff charges: own packed uses / grants (4 bits per buff, monotone) -> the other parties' sums (saturating at 15)
        public (int Uses, int Grants) RaidBuffReport(int party, int ownUses, int ownGrants)
        {
            lock (gate)
            {
                if (party < 0 || party >= InterfereMaxParties)
                {
                    return (0, 0);
                }

                buffUses[party] = MaxPacked(buffUses[party], ownUses);
                buffGrants[party] = MaxPacked(buffGrants[party], ownGrants);
                int u = 0, g = 0;

                for (int q = 0; q < InterfereMaxParties; q++)
                {
                    if (q == party)
                    {
                        continue;
                    }

                    u = SumPacked(u, buffUses[q]);
                    g = SumPacked(g, buffGrants[q]);
                }

                return (u, g);
            }
        }
        // 2026-12-06 user decision (option 1 = original rule): one party's dungeon per Nabel battlefield. Each room reports the battlefield its
        //  finalized simulation stands in (-1 none); the first party to report a field holds it until it reports another / none or finishes.
        //  The reply is the bit mask of the fields OTHER parties hold (RaidSimulation.SetHeldFields): board travel / portals into them are
        //  refused, a party standing in one it does not hold goes back to the camp. Joining is only through 꿈의 간섭.
        readonly int[] fieldHolder = Enumerable.Repeat(-1, 31).ToArray();

        public int FieldReport(int party, int field)
        {
            lock (gate)
            {
                if (party < 0 || party >= InterfereMaxParties)
                {
                    return 0;
                }

                for (int f = 0; f < fieldHolder.Length; f++)
                {
                    if (fieldHolder[f] == party && f != field)
                    {
                        fieldHolder[f] = -1;
                    }
                }

                if (field >= 0 && field < fieldHolder.Length && fieldHolder[field] < 0 && state.Parties[party].Status == "Fighting")
                {
                    fieldHolder[field] = party;
                }

                return HeldByOthers(party);
            }
        }

        int HeldByOthers(int party)
        {
            int m = 0;

            for (int f = 0; f < fieldHolder.Length; f++)
            {
                if (fieldHolder[f] >= 0 && fieldHolder[f] != party)
                {
                    m |= 1 << f;
                }
            }

            return m;
        }

        public int FieldHolder(int field)
        {
            lock (gate)
            {
                return field >= 0 && field < fieldHolder.Length ? fieldHolder[field] : -1;
            }
        }

        int FieldOf(int party)
        {
            for (int f = 0; f < fieldHolder.Length; f++)
            {
                if (fieldHolder[f] == party)
                {
                    return f;
                }
            }

            return -1;
        } // under gate
        // original mode: the battlefield `party` holds (-1 none) = where a 꿈의 간섭 entry into its dungeon goes (the gate there -> own boss room)
        public int InterfereTargetField(int party)
        {
            lock (gate)
            {
                return party >= 0 && party < InterfereMaxParties ? FieldOf(party) : -1;
            }
        }
        // ---- original mode: Nabel boss HP share ([hp share monster group] 5 on every Nabel raid boss; RaidSimulation.NabelShare.cs) ----
        //  Each room reports its OWN damage per boss form (ppm of its own max HP, monotone); the reply is the other parties' sum per form.
        public const int NabelShareMonsters = 6;
        readonly int[,] nabelOwn = new int[3, NabelShareMonsters];

        public int[] NabelShareReport(int party, int room, long encounter, int[] ownPpm)
        {
            lock (gate)
            {
                var o = new int[NabelShareMonsters];

                if (!NabelShareEnabled || party < 0 || party >= 3 || ownPpm == null || ownPpm.Length != NabelShareMonsters)
                {
                    return o;
                }

                var p = state.Parties[party];

                if (p.RoomId != room || p.Encounter != encounter)
                {
                    return o;
                }

                for (int m = 0; m < NabelShareMonsters; m++)
                {
                    nabelOwn[party, m] = Math.Max(nabelOwn[party, m], Math.Clamp(ownPpm[m], 0, 1000000));
                }

                for (int m = 0; m < NabelShareMonsters; m++)
                {
                    long s = 0;

                    for (int q = 0; q < 3; q++)
                    {
                        if (q != party)
                        {
                            s += nabelOwn[q, m];
                        }
                    }

                    o[m] = (int)Math.Min(1000000, s);
                }

                return o;
            }
        }

        public int NabelSharedLeftPpm(int m)
        {
            lock (gate)
            {
                long s = 0;

                for (int q = 0; q < 3; q++)
                {
                    s += nabelOwn[q, m];
                }

                return (int)Math.Max(0, 1000000 - Math.Min(1000000, s));
            }
        }

        void ReleaseFields(int party)
        {
            for (int f = 0; f < fieldHolder.Length; f++)
            {
                if (fieldHolder[f] == party)
                {
                    fieldHolder[f] = -1;
                }
            }
        } // under gate
        static int Nib(int p, int i) => (p >> (i * 4)) & 15;

        static int WithNib(int p, int i, int v) => (p & ~(15 << (i * 4))) | (Math.Clamp(v, 0, 15) << (i * 4));

        static int MaxPacked(int a, int b)
        {
            int r = 0;

            for (int i = 0; i < 5; i++)
            {
                r = WithNib(r, i, Math.Max(Nib(a, i), Nib(b, i)));
            }

            return r;
        }

        static int SumPacked(int a, int b)
        {
            int r = 0;

            for (int i = 0; i < 5; i++)
            {
                r = WithNib(r, i, Nib(a, i) + Nib(b, i));
            }

            return r;
        }
    }
}
