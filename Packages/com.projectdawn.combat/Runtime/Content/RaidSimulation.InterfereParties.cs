#nullable disable
using System;
namespace DnfRaidDemo
{
    // 2026-12-06 12-player Nabel raid, USER DECISIONS (2) (not original rules; Docs/architecture/alliance-12p-20261206.md 3-1c):
    //  A. shared single objects -- Fire_Main_2 fire-orb success count, Snow main 2 cube, Heat main 2 barriers, Anima split pads -- one per party:
    //     each present party gets its own object / counter and runs the original 4-player rules on its own seat set;
    //  B. boss one-by-one actions -- Anima2 low B, Proto dash, Proto infinity slash -- pick from the owner party's seats only; their length stays
    //     original; guests are hit by area only;
    //  C. single-target patterns -- Proto tower calling, Proto sword dance -- one target per party (up to 3).
    // Storage: the owner party keeps the original fields; the other parties' copies live in Interfere[56..379] (InterfereRules, deep-copied and
    //  checkpointed with it). Without a roster (1..4 players) nothing here runs, so solo / squad / 4p stay identical.
    // A per-party object hits only its own party (AttackZone.OnlyParty, set by PartyZone below; -1 = everyone as before).
    public partial class RaidSimulation
    {
        // present parties other than the owner (bit = party index); 0 without a roster
        public int GuestPartyMask
        {
            get
            {
                if (!InterfereRoster)
                {
                    return 0;
                }

                int m = 0, o = InterfereOwnerParty;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Departed)
                    {
                        int q = PartyOfSlot(i);

                        if (q != o)
                        {
                            m |= 1 << q;
                        }
                    }
                }

                return m;
            }
        }

        // every party of the roster except the owner, present or not (bit = party index)
        public int RosterGuestMask
        {
            get
            {
                if (!InterfereRoster)
                {
                    return 0;
                }

                int m = 0, o = InterfereOwnerParty;

                for (int i = 0; i < Players.Count; i++)
                {
                    int q = PartyOfSlot(i);

                    if (q != o)
                    {
                        m |= 1 << q;
                    }
                }

                return m;
            }
        }

        public bool OwnerPartySeat(PlayerState p) => !InterfereRoster || PartyOf(p) == InterfereOwnerParty;

        public bool InParty(PlayerState p, int party) => !InterfereRoster || PartyOf(p) == party;

        // engine seatIndex() inside the player's own party (1P / 2P / 3P = 1 / 2 / 3, the 4th -1): ProtoDashSeat for the owner party
        public int PartyDashSeat(PlayerState p)
        {
            if (!InterfereRoster || p == null)
            {
                return ProtoDashSeat(p);
            }

            int k = SeatInParty(p);
            return k >= 0 && k <= 2 ? k + 1 : -1;
        }

        // the slot of seat k (0..3) of a party (-1 none)
        public int PartySeatSlot(int party, int k)
        {
            if (!InterfereRoster)
            {
                return k >= 0 && k < Players.Count ? k : -1;
            }

            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (PartyOfSlot(i) == party)
                {
                    if (n == k)
                    {
                        return i;
                    }

                    n++;
                }
            }

            return -1;
        }

        int PartyIx(int region, int party) => region + Math.Max(0, Math.Min(InterfereRules.MaxParties - 1, party));

        // a zone of a per-party object: only its party is hit (no roster: everyone)
        AttackZone PartyZone(AttackZone z, int party)
        {
            if (z != null && InterfereRoster)
            {
                z.OnlyParty = party;
            }

            return z;
        }

        // ---- C: per-party target values (owner: ProtoTcSeat / ProtoSdSeat) ----
        public int TcSeatOf(int party) => !InterfereRoster || party == InterfereOwnerParty
            ? ProtoTcSeat
            : Interfere[PartyIx(InterfereRules.TcSeat, party)];

        void SetTcSeat(int party, int seat)
        {
            if (!InterfereRoster || party == InterfereOwnerParty)
            {
                ProtoTcSeat = seat;
            }
            else
            {
                Interfere[PartyIx(InterfereRules.TcSeat, party)] = seat;
            }
        }

        public int SdSeatOf(int party) => !InterfereRoster || party == InterfereOwnerParty
            ? ProtoSdSeat
            : Interfere[PartyIx(InterfereRules.SdSeat, party)] - 1;

        void SetSdSeat(int party, int slot)
        {
            if (!InterfereRoster || party == InterfereOwnerParty)
            {
                ProtoSdSeat = slot;
            }
            else
            {
                Interfere[PartyIx(InterfereRules.SdSeat, party)] = slot + 1;
            }
        }

        void ClearGuestSdSeats()
        {
            if (!InterfereRoster)
            {
                return;
            }

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                Interfere[InterfereRules.SdSeat + q] = 0;
            }
        }

        // ---- A: Fire_Main_2 success count per party (owner: NabelM2[5]) ----
        public int M2SuccessOf(int party) => !InterfereRoster || party == InterfereOwnerParty
            ? NabelM2[5]
            : Interfere[PartyIx(InterfereRules.M2Success, party)];

        int M2AddSuccess(int party)
        {
            if (!InterfereRoster || party == InterfereOwnerParty)
            {
                return ++NabelM2[5];
            }

            return ++Interfere[PartyIx(InterfereRules.M2Success, party)];
        }

        void ClearGuestM2()
        {
            if (!InterfereRoster)
            {
                return;
            }

            for (int i = InterfereRules.M2Success; i < InterfereRules.M2Spears + 12; i++)
            {
                Interfere[i] = 0;
            }
        }

        // the spear order slot of position i (0..3) of a party (owner: NabelM2[7 + i] = seat = slot)
        int M2SpearSeat(int party, int i) => !InterfereRoster || party == InterfereOwnerParty
            ? NabelM2[7 + i]
            : Interfere[InterfereRules.M2Spears + party * 4 + i];

        // the boss's damage-taken rate of Fire_Main_2 for a hit of this attacker (per-party count; the owner's when unknown)
        public float NabelM2DamageRateFor(PlayerState attacker)
        {
            int party = attacker != null && InterfereRoster ? PartyOf(attacker) : InterfereOwnerParty;
            return M2SuccessOf(party) * NabelM2DamagePercent;
        }
    }
}
