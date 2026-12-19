#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-06 12-player Nabel raid, part B "꿈의 간섭" (Docs/architecture/alliance-12p-20261206.md section 3).
    // MODES (user decision 2026-12-06 night): the ORIGINAL mode is the default -- own seats only, own pattern timeline, boss HP shared
    //  (ConfigureAllianceParty + RaidSimulation.NabelShare.cs). The 12-seat roster / seat moves below are the non-original JOINT mode,
    //  on only with server env PROJECT_DAWN_INTERFERE_JOINT=1 (RaidAllianceSession.JointInterfere).
    // ORIGINAL: Nabel [RAID MEMBER MAX] 12 / [RAID PARTY MAX] 3, dungeons [PARTY MAX] 3 -- up to three parties fight the same monsters in
    //  one dungeon while 꿈의 간섭 (raid buff 1, 60 s) runs or after the last monster of the area (matching mode). Raid buff charges are
    //  raid-wide (artificialgodbuff.cos, no party argument).
    // PROJECT STRUCTURE: every Nabel room of a 5..12-player alliance holds the whole alliance roster (12 seats at most). Its own party's
    //  seats start Present, every other seat Away. An Away seat is a Departed seat that may come back (all 310 Departed checks already
    //  skip it: targeting, hit checks, early finalization, pattern seats). A seat move (interfere entry / return) enters the replay
    //  timeline at the next unreplayed tick (EncounterEngine.ScheduleSeat), like a presence change: finalized ticks are never rewritten.
    // USER DECISIONS 2026-12-06 (not original rules):
    //  1. the original 4-seat patterns run PER PARTY: every present party gets its own seat set (SeatInParty / PartySeats below);
    //  2. the boss HP stays the owner party's (BattlePartySize = the owner party's entry roster), no extra multiplier.
    // 1..4 players (one party): Interfere[0] stays 0 and every helper below answers exactly as before (BattlePartySize == Players.Count).
    // Interfere layout (snapshot v95): [0] on, [1] owner party, [2] away mask (bit = slot), [3] others' raid-buff uses (packed 4 bits per
    //  buff, server sum), [4] others' uses applied here, [5] others' raid-buff grants (packed), [6] applied grants, [7] own grants (packed),
    //  [8..19] party of slot 0..11, [20] battlefields another party holds (bit f, HeldFields), [21..23] spare, [24..55] water main W1 circles 4..11 (RaidSimulation.NabelWaterMain.cs),
    //  [56..] the per-party copies of user decisions 2026-12-06 (2) -- RaidSimulation.InterfereParties.cs; the owner party always keeps the
    //  original fields, so 1..4 players never read these.
    public static class InterfereRules
    {
        public const int MaxSeats = 12, MaxParties = 3, PartySeats = 4, SeatBase = 8, HeldFields = 20, W1Extra = 24; // [24..55] water main W1 circles 4..11 (seat, x, y, hit)
        public const int TcSeat = 56,
            SdSeat = 59,
            M2Success = 62,
            M2Spears = 65 /* 3 x 4 */,
            AsProgress = 77,
            AsWave = 80,
            H2Bar = 83 /* slots 4..11 x 4 */,
         H2Def = 115 /* slots 4..11 */,
            H2Mask = 123 /* Ml 6, Le 5, Ln 2, Rush 3 */,
            S2Block = 139 /* 3 x 80 (party index) */,
            Len = 380;
    }

    public partial class RaidSimulation
    {
        public int[] Interfere = new int[InterfereRules.Len];
        public bool InterfereRoster => Interfere != null && Interfere.Length == InterfereRules.Len && Interfere[0] != 0;
        public int InterfereOwnerParty => InterfereRoster ? Interfere[1] : 0;
        public int SeatAwayMask => InterfereRoster ? Interfere[2] : 0;

        public bool SeatAway(int slot) => (SeatAwayMask >> slot & 1) != 0;

        public int PartyOfSlot(int slot) => InterfereRoster && slot >= 0 && slot < InterfereRules.MaxSeats
            ? Interfere[InterfereRules.SeatBase + slot]
            : 0;

        public int PartyOf(PlayerState p) => p == null ? -1 : PartyOfSlot(p.Id);

        // the owner party's entry roster: boss HP, Single difficulty, buffer check (user decision 2); == Players.Count for one party
        public int BattlePartySize
        {
            get
            {
                if (!InterfereRoster)
                {
                    return Math.Min(InterfereRules.PartySeats, Players.Count); /* a 12-seat sim before ConfigureInterfereRoster: 4 */
                }

                int n = 0, o = InterfereOwnerParty;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (PartyOfSlot(i) == o)
                    {
                        n++;
                    }
                }

                return Math.Max(1, n);
            }
        }

        public CharacterJob[] BattlePartyJobs
        {
            get
            {
                if (!InterfereRoster || Jobs == null)
                {
                    return Jobs;
                }

                var l = new List<CharacterJob>();
                int o = InterfereOwnerParty;

                for (int i = 0; i < Jobs.Length && i < Players.Count; i++)
                {
                    if (PartyOfSlot(i) == o)
                    {
                        l.Add(Jobs[i]);
                    }
                }

                return l.ToArray();
            }
        }

        // seat rank inside the player's own party (slot order), 0..3: the "seat" of the original 4-seat patterns (user decision 1)
        public int SeatInParty(PlayerState p)
        {
            if (p == null)
            {
                return -1;
            }

            if (!InterfereRoster)
            {
                return p.Id;
            }

            int party = PartyOf(p), k = 0;

            for (int i = 0; i < p.Id && i < Players.Count; i++)
            {
                if (PartyOfSlot(i) == party)
                {
                    k++;
                }
            }

            return k;
        }

        // the slots of one party (slot order) and the parties with a present seat (ascending); one party = {0} with every slot
        public List<int> PartySlots(int party)
        {
            var l = new List<int>();

            for (int i = 0; i < Players.Count; i++)
            {
                if (PartyOfSlot(i) == party)
                {
                    l.Add(i);
                }
            }

            return l;
        }

        public List<int> PresentParties
        {
            get
            {
                var l = new List<int>();

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Departed)
                    {
                        continue;
                    }

                    int party = PartyOfSlot(i);

                    if (!l.Contains(party))
                    {
                        l.Add(party);
                    }
                }

                l.Sort();
                return l;
            }
        }

        // every seat away (the whole party fights in another party's dungeon): this simulation waits -- no wipe, no defeat
        // present (not departed) seats per present party, ascending party: one party = {ActivePartyCount}
        public List<int> PresentPerParty()
        {
            var l = new List<int>();

            foreach (int party in PresentParties)
            {
                int n = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Departed && PartyOfSlot(i) == party)
                    {
                        n++;
                    }
                }

                l.Add(n);
            }

            if (l.Count == 0)
            {
                l.Add(0);
            }

            return l;
        }

        public int PresentSeatMask
        {
            get
            {
                int m = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Departed && Players[i].Hp > 0)
                    {
                        m |= 1 << i;
                    }
                }

                return m;
            }
        }

        public bool InterfereAllAway
        {
            get
            {
                if (!InterfereRoster)
                {
                    return false;
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Departed)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        // Builds the 12-seat roster once, right after construction (RaidContentState): seatParty[slot] = party index (0..2), owner = this room's party.
        public void ConfigureInterfereRoster(int[] seatParty, int ownerParty)
        {
            if (seatParty == null || seatParty.Length != Players.Count || Players.Count > InterfereRules.MaxSeats)
            {
                throw new ArgumentException("Invalid interfere roster", nameof(seatParty));
            }

            bool multi = false, owned = true;

            for (int i = 0; i < seatParty.Length; i++)
            {
                if (seatParty[i] < 0 || seatParty[i] >= InterfereRules.MaxParties)
                {
                    throw new ArgumentException("Invalid party", nameof(seatParty));
                }

                if (seatParty[i] != ownerParty)
                {
                    multi = true;
                }
                else if (!owned)
                {
                    throw new ArgumentException("The owner party's seats come first", nameof(seatParty));
                }

                if (seatParty[i] != ownerParty)
                {
                    owned = false;
                }
            }

            // OWNER FIRST: the owner party holds slots 0..n-1 in its own room, so every seat-indexed original pattern (p.Id = seat) runs for it
            //  exactly as in a 4-player room; guest parties sit at slots n.. (per-party seat sets: SeatInParty, Research/alliance-12p-20261206/seat-audit.md).
            Interfere = new int[InterfereRules.Len];

            if (!multi)
            {
                return; // one party: nothing changes
            }

            Interfere[0] = 1;
            Interfere[1] = ownerParty;

            for (int i = 0; i < seatParty.Length; i++)
            {
                Interfere[InterfereRules.SeatBase + i] = seatParty[i];
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (seatParty[i] != ownerParty)
                {
                    SetSeatAway(i, true, 0, 0);
                }
            }

            SelectionAliveMask = RoomSelectionAliveMask = PresentSeatMask; // 12-bit selection masks: present seats only
            Boss.Hp = Boss.MaxHp = IsNabel ? NabelStageHp() : EntryBakalBossHp();
        }

        // One seat move at this tick (replay timeline). present: the seat enters this simulation at the room of the first present seat
        //  (else the boss room), with the HP / MP it carried out of the other dungeon (permille of max, carried by the server).
        public void ApplySeatMove(int slot, bool present, int hpPermille, int mpPermille)
        {
            if (!InterfereRoster || slot < 0 || slot >= Players.Count)
            {
                return;
            }

            SetSeatAway(slot, !present, hpPermille, mpPermille);
            Emit(present ? "InterfereSeatIn" : "InterfereSeatOut", Players[slot].Position, PartyOfSlot(slot), slot);
        }

        void SetSeatAway(int slot, bool away, int hpPermille, int mpPermille)
        {
            var p = Players[slot];

            if (away)
            {
                Interfere[2] |= 1 << slot;
                p.Departed = true;
                p.Hp = 0;
                p.AttackTime = p.ActionDuration = p.DashTime = 0;
                CancelPlayerAction(p);
                Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == p.Id);
                return;
            }

            Interfere[2] &= ~(1 << slot);
            p.Departed = false;
            p.Disconnected = false;
            p.Hp = Math.Max(1f, p.MaxHp * Mathf.Clamp(hpPermille, 1, 1000) / 1000f);
            p.Mp = p.MaxMp * Mathf.Clamp(mpPermille, 0, 1000) / 1000f;
            PlayerState anchor = null;

            for (int i = 0; i < Players.Count; i++)
            {
                if (i != slot && !Players[i].Departed && Players[i].Hp > 0)
                {
                    anchor = Players[i];
                    break;
                }
            }

            p.RoomId = anchor != null ? anchor.RoomId : BossRoom;
            p.RoomChangedTick = TickIndex;
            p.Position = anchor != null ? anchor.Position : new Vector2(-4f, 0f);
            p.Invulnerable = Math.Max(p.Invulnerable, 1f); // entry cover (project value)
        }

        // 2026-12-06 ORIGINAL interfere mode (default; RaidSimulation.NabelShare.cs): every room keeps only its own party's seats. The roster flag
        //  still turns on the alliance-wide parts that both modes share (raid-buff charges, battlefields held by others) and the boss HP share.
        //  BattlePartySize / SeatInParty / PartySlots answer exactly as for one party (every slot is the owner's).
        public void ConfigureAllianceParty(int ownerParty)
        {
            if (ownerParty < 0 || ownerParty >= InterfereRules.MaxParties || Players.Count > InterfereRules.PartySeats)
            {
                throw new ArgumentException("Invalid alliance party", nameof(ownerParty));
            }

            Interfere = new int[InterfereRules.Len];
            Interfere[0] = 1;
            Interfere[1] = ownerParty;

            for (int i = 0; i < Players.Count; i++)
            {
                Interfere[InterfereRules.SeatBase + i] = ownerParty;
            }

            EnableNabelShare();
        }

        public bool InterfereJointRoster => InterfereRoster
            && RosterGuestMask != 0; // the non-original joint mode (12 seats, guests move in)
                                     // HP / MP a leaving seat carries (permille of max): what the server hands to the destination's ScheduleSeat
                                     // ORIGINAL unlock of entering another party's dungeon: 꿈의 간섭 running, or (matching mode) the area's last monster killed
                                     //  (AG_System_Noti_Msg_Matching_0 "나벨 HP 잠금이 해제 되며, 다른 파티 지역으로 이동할 수 있습니다."). The area = the battlefield or
                                     //  corridor cell the party stands in (cleared flag of that cell); the camp is no area. Read by the server from FINALIZED state.
        public bool NabelAreaLastMonsterCleared => IsNabel
            && !NabelInCamp
            && ((NabelLocation >= 0 && NabelFieldCleared(NabelLocation)) || (NabelLocation == NabelPlainCell && NabelCorridorClearTick >= 0));

        // 2026-12-06 user decision 5: entry is unlocked ONLY while 꿈의 간섭 runs -- the matching-mode area-last-kill unlock above is not used
        //  (the parameter stays for the server call; NabelAreaLastMonsterCleared is kept as the documented original rule)
        public bool InterfereUnlocked(bool matchingMode) => InterfereRoster && RaidBuffInterfereActive;

        public int SeatHpPermille(int slot) => slot < 0 || slot >= Players.Count || Players[slot].MaxHp <= 0
            ? 0
            : (int)Math.Ceiling(Players[slot].Hp / Players[slot].MaxHp * 1000f);

        public int SeatMpPermille(int slot) => slot < 0 || slot >= Players.Count || Players[slot].MaxMp <= 0
            ? 0
            : (int)Math.Floor(Players[slot].Mp / Players[slot].MaxMp * 1000f);

        // ---- raid-wide raid-buff charges (ORIGINAL: charges have no party argument) ----
        // Each room reports its own uses / grants (RaidBuffUses, Interfere[7]); the server alliance sums the other parties' and schedules the
        //  sums (EncounterEngine.ScheduleRaidBuffShare); here the not yet applied part comes off / onto this simulation's stacks every tick.
        //  Two parties pressing the last charge in the same report window both get it (documented risk; the stack floors at 0).
        public int RaidBuffOwnGrants => InterfereRoster ? Interfere[7] : 0;
        // 2026-12-06 user decision (option 1 = the original rule; AG_System_Noti_Msg_Matching_0 / AG_Raid_Buff_Interfere_Explain): a battlefield where
        //  another party's dungeon is running cannot be entered by board travel or by a portal; the only way in is 꿈의 간섭 (the interfere flow:
        //  confirm window, seats join the host instance). The server alliance decides who holds a field (first claim wins,
        //  RaidAllianceSession.FieldReport) and schedules the others' fields here ([20], EncounterEngine.ScheduleHeldFields); a party that stands
        //  in a field it does not hold (both entered within one report) goes back to the base camp without a retreat penalty. Refusals are
        //  log-only events (no original string found). One party / no roster: [20] stays 0, nothing changes for 1..4 players.
        public int NabelFieldsHeldByOthers => InterfereRoster ? Interfere[InterfereRules.HeldFields] : 0;

        public bool NabelFieldHeldByOther(int field) => field >= 0
            && field < 31
            && (NabelFieldsHeldByOthers >> field & 1) != 0
            && field != NabelJoinedField; // 2026-12-06 original mode: the field joined by 꿈의 간섭 is open to this party (RaidSimulation.NabelShare.cs)
        public bool NabelCellHeldByOther(int cell) => cell >= 0 && NabelFieldHeldByOther(NabelFieldAtCell(cell));

        public void SetHeldFields(int mask)
        {
            if (!InterfereRoster)
            {
                return;
            }

            Interfere[InterfereRules.HeldFields] = mask & 0x7fffffff;
        }

        // the battlefield this party's dungeon holds now (-1: camp / plain cell / nightmare / not fighting) -- what the room reports
        public int NabelHeldField => IsNabel && Mode == EncounterMode.Fighting && NabelLocation >= 0 && NabelLocation < NabelFieldCount
            ? NabelLocation
            : -1;

        void NabelLeaveFieldHeldByOther()
        {
            if (!InterfereRoster || NabelTransition || NabelPhaseTransitionActive)
            {
                return;
            }

            int f = NabelHeldField;

            if (f < 0 || !NabelFieldHeldByOther(f))
            {
                return;
            }

            BeginNabelCamp();
            Emit("NabelFieldHeldByOther", Vector2.zero, f, 1);
        }

        public void SetRaidBuffShare(int othersUses, int othersGrants)
        {
            if (!InterfereRoster)
            {
                return;
            }

            Interfere[3] = MaxPacked(Interfere[3], othersUses);
            Interfere[5] = MaxPacked(Interfere[5], othersGrants);
        }

        static int MaxPacked(int a, int b)
        {
            int r = 0;

            for (int i = 0; i < RaidBuffRules.Count; i++)
            {
                r = RaidBuffRules.WithStack(r, i, Math.Max(RaidBuffRules.Stack(a, i), RaidBuffRules.Stack(b, i)));
            }

            return r;
        }

        void UpdateRaidBuffShare()
        {
            if (!InterfereRoster || !IsNabel)
            {
                return;
            }

            for (int i = 0; i < RaidBuffRules.Count; i++)
            {
                int used = RaidBuffRules.Stack(Interfere[3], i) - RaidBuffRules.Stack(Interfere[4], i);

                if (used > 0)
                {
                    RaidBuffStacks = RaidBuffRules.WithStack(RaidBuffStacks, i, Math.Max(0, RaidBuffStack(i) - used));
                    Interfere[4] = RaidBuffRules.WithStack(Interfere[4], i, RaidBuffRules.Stack(Interfere[4], i) + used);
                    Emit("RaidBuffSharedUse", Vector2.zero, i, -1);
                }

                int granted = RaidBuffRules.Stack(Interfere[5], i) - RaidBuffRules.Stack(Interfere[6], i);

                if (granted > 0)
                {
                    RaidBuffStacks = RaidBuffRules.WithStack(
                        RaidBuffStacks,
                        i,
                        Math.Min(RaidBuffRules.MaxStack[i], RaidBuffStack(i) + granted));
                    Interfere[6] = RaidBuffRules.WithStack(Interfere[6], i, RaidBuffRules.Stack(Interfere[6], i) + granted);
                    Emit("RaidBuffSharedGrant", Vector2.zero, i, -1);
                }
            }
        }

        void CountOwnRaidBuffGrant(int pick)
        {
            if (InterfereRoster && pick >= 0 && pick < RaidBuffRules.Count)
            {
                Interfere[7] = RaidBuffRules.WithStack(Interfere[7], pick, RaidBuffRules.Stack(Interfere[7], pick) + 1);
            }
        }
    }
}
