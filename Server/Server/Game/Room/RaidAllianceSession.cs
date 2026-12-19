using System;
using System.Linq;
using Google.Protobuf.Protocol;

namespace Server.Game.Room
{
    // Shared read-only progress projection. It never mutates any party's combat simulation.
    // No client ingress method accepts this state. Each room publishes finalized state only.
    internal sealed partial class RaidAllianceSession
    {
        readonly object gate = new object();
        readonly RaidAlliance state;
        internal bool SingleParty => state.TotalPlayers <= 4;

        public RaidAllianceSession(long id, int content, int size)
        {
            if (id <= 0 || size < 1 || size > 12)
            {
                throw new ArgumentOutOfRangeException(nameof(size));
            }

            state = new RaidAlliance { Id = id, ContentId = content, TotalPlayers = size, Revision = 1 };

            for (int i = 0; i < 3; i++)
            {
                state.Parties.Add(new RaidAllianceParty
                {
                    Index = i,
                    Size = Math.Max(0, Math.Min(4, size - i * 4)),
                    Status = size > i * 4 ? "Preparing" : "Empty",
                    BossHpPermille = 1000
                });
            }
        }

        public void Reserve(int party, int room, int size)
        {
            lock (gate)
            {
                var p = state.Parties[party];

                if (p.RoomId != 0 || p.Size != size || size == 0 || room <= 0)
                {
                    throw new InvalidOperationException("Invalid alliance reservation");
                }

                p.RoomId = room;
                state.Revision++;
            }
        }

        public void Bind(int party, int room, long encounter)
        {
            lock (gate)
            {
                var p = state.Parties[party];

                if (p.RoomId != room || p.Status != "Preparing" || encounter <= 0)
                {
                    throw new InvalidOperationException("Invalid alliance encounter");
                }

                p.Encounter = encounter;
                p.Status = "Fighting";
                state.Revision++;
            }
        }

        // boardCell / boardBattle (2026-12-06 12p Nabel interfere entry UI): the party's battlefield-board cell + 1 (0 camp / none) and
        //  whether it is fighting there, from its home room's finalized simulation (the original board's per-slot party marks)
        public void Progress(int party, int room, long encounter, int hp, int phase, int boardCell = 0, bool boardBattle = false)
        {
            lock (gate)
            {
                var p = state.Parties[party];

                if (p.RoomId != room || p.Encounter != encounter || p.Status != "Fighting")
                {
                    return;
                }

                hp = Math.Clamp(hp, 0, 1000);
                boardCell = Math.Clamp(boardCell, 0, 49);

                if (p.BossHpPermille == hp && p.Phase == phase && p.BoardCell == boardCell && p.BoardBattle == boardBattle)
                {
                    return;
                }

                p.BossHpPermille = hp;
                p.Phase = phase;
                p.BoardCell = boardCell;
                p.BoardBattle = boardBattle;
                state.Revision++;
            }
        }

        public void Finish(int party, int room, bool clear)
        {
            lock (gate)
            {
                var p = state.Parties[party];

                if (p.RoomId != room || p.Status == "Cleared" || p.Status == "Failed" || p.Status == "Empty")
                {
                    return;
                }

                if (clear && p.Encounter <= 0)
                {
                    return;
                }

                p.Status = clear ? "Cleared" : "Failed";

                if (clear)
                {
                    p.BossHpPermille = 0;
                }

                claim[party] = 0;

                for (int m = 0; m < ShareMonsters; m++)
                {
                    if (holder[m] == party)
                    {
                        holder[m] = -1; // 2026-12-06 a finished party holds no dungeon
                    }
                }

                ReleaseFields(party); // 2026-12-06 Nabel: nor a battlefield
                if (ShareEnabled)
                {
                    UpdateSharedView();
                }

                state.Complete = state.Parties.All(x => x.Status == "Empty" || x.Status == "Cleared");
                state.Revision++;
            }
        }

        // 2026-12-06 (coordinator, board round item b): what a party reports as its boss HP. The finalized simulation keeps the LAST boss
        //  (a dead Anima reads 0 while the party walks on; before any fight the boss may not be loaded), so the raw ratio showed 0 % for
        //  parties that had not fought. Rule: 1000 until a live boss is engaged (Nabel: the party stands in a boss battlefield and the
        //  boss has HP); the real value while it lives (at least 1 per mille); 0 only when that engaged boss is killed; otherwise the last
        //  real value stays. seen / last are the reporting room's own state. A clear is Finish(clear: true) -> 0.
        public static int BossHpReport(ref bool seen, ref int last, bool engaged, double hp, double maxHp)
        {
            if (engaged && maxHp > 0 && hp > 0)
            {
                seen = true;
                last = Math.Clamp((int)(1000 * hp / maxHp), 1, 1000);
            }
            else if (seen && engaged && maxHp > 0 && hp <= 0)
            {
                seen = false;
                last = 0;
            } // the engaged boss died: an actual kill
            return last;
        }

        // 2026-12-07 board start point: the board cell (+1) a Nabel party reports; 0 = the start point (악몽 slot on the board: the base camp
        //  and the nightmare room both stand there -- original board, every raid member starts on 악몽) or not Nabel. battle = fighting on that cell.
        public static int BoardCellReport(bool isNabel, bool inCamp, bool inNightmare, int cell, bool canTravel, out bool battle)
        {
            bool field = isNabel && !inCamp && !inNightmare && cell >= 0;
            battle = field && !canTravel;
            return field ? cell + 1 : 0;
        }

        public RaidAlliance Snapshot()
        {
            lock (gate)
            {
                return state.Clone();
            }
        }

        // ---- 2026-12-06 part A: Bakal HP share (Docs/architecture/alliance-12p-20261206.md, RaidSimulation.AllianceShare.cs) ----
        //  ORIGINAL: Bakal 24 / dragons 12, 26, 40 have [hp share monster group] 3 and [PARTY MAX] 1. Each party reports its OWN damage per
        //  shared monster in ppm of its own max HP (from its finalized simulation) and the dungeon it is in / moving to; the reply is the
        //  other parties' summed ppm and the dungeons another party holds (first claim wins). Values only grow (a report never lowers them).
        public const int ShareMonsters = 4;
        readonly int[,] own = new int[3, ShareMonsters];
        readonly int[] claim = new int[3];
        readonly int[] holder = { -1, -1, -1, -1 };
        public bool ShareEnabled => state.ContentId == ProjectDawn.Combat.RaidCatalog.Bakal && state.Parties.Count(p => p.Size > 0) > 1;

        public (int On, int Busy, int[] Others) ShareReport(int party, int room, long encounter, int[] ownPpm, int claimMask)
        {
            lock (gate)
            {
                var none = (0, 0, new int[ShareMonsters]);

                if (!ShareEnabled || party < 0 || party >= 3 || ownPpm == null || ownPpm.Length != ShareMonsters)
                {
                    return none;
                }

                var p = state.Parties[party];

                if (p.RoomId != room || p.Encounter != encounter)
                {
                    return none;
                }

                bool fighting = p.Status == "Fighting";
                bool changed = false;

                for (int m = 0; m < ShareMonsters; m++)
                {
                    int v = Math.Clamp(ownPpm[m], 0, 1000000);

                    if (v > own[party, m])
                    {
                        own[party, m] = v;
                        changed = true;
                    }
                }

                int mask = fighting ? claimMask & 15 : 0;

                if (claim[party] != mask)
                {
                    claim[party] = mask;
                    changed = true;
                }

                for (int m = 0; m < ShareMonsters; m++)
                {
                    if (holder[m] >= 0 && (claim[holder[m]] & (1 << m)) == 0)
                    {
                        holder[m] = -1;
                        changed = true;
                    }

                    if (holder[m] < 0)
                    {
                        for (int q = 0; q < 3; q++)
                        {
                            if ((claim[q] & (1 << m)) != 0)
                            {
                                holder[m] = q;
                                changed = true;
                                break;
                            } // lowest index on a same-report tie
                        }
                    }
                }

                if (changed)
                {
                    UpdateSharedView();
                    state.Revision++;
                }

                return (1, BusyFor(party), OthersFor(party));
            }
        }

        int[] OthersFor(int party)
        {
            var o = new int[ShareMonsters];

            for (int m = 0; m < ShareMonsters; m++)
            {
                long s = 0;

                for (int q = 0; q < 3; q++)
                {
                    if (q != party)
                    {
                        s += own[q, m];
                    }
                }

                o[m] = (int)Math.Min(1000000, s);
            }

            return o;
        }

        int BusyFor(int party)
        {
            int b = 0;

            for (int m = 0; m < ShareMonsters; m++)
            {
                if (holder[m] >= 0 && holder[m] != party)
                {
                    b |= 1 << m;
                }
            }

            return b;
        }

        void UpdateSharedView()
        {
            state.SharedHpPermille.Clear();
            state.SharedHolder.Clear();

            for (int m = 0; m < ShareMonsters; m++)
            {
                long s = 0;

                for (int q = 0; q < 3; q++)
                {
                    s += own[q, m];
                }

                state.SharedHpPermille.Add((int)Math.Max(0, (1000000 - Math.Min(1000000, s)) / 1000));
                state.SharedHolder.Add(holder[m]);
            }
        }

        public int SharedHpPpmLeft(int m)
        {
            lock (gate)
            {
                long s = 0;

                for (int q = 0; q < 3; q++)
                {
                    s += own[q, m];
                }

                return (int)Math.Max(0, 1000000 - Math.Min(1000000, s));
            }
        }
    }
}
