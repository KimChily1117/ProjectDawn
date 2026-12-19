#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-11-30 Bakal ORIGINAL patterns, stage 2: the proc.act scheduler (Research/bakal-patterns-20261130/MAIN-PATTERNS-INVENTORY.md 1.6 / 2.1.4).
    //  * Phase 1: CastMeteo (attack 5) every 15000 ms while Bakal stands (T13 / T14); a main pattern 65000 ms after the previous one ended
    //    (T15 / T16 / T17), drawn from a shuffled deck of attacks 9 / 10 / 14 / 15 / 16 without repeats until the deck is used up.
    //  * Phase 2: TimeBomb_1 (etc 2) every 15000 ms while Bakal stands (P-T4 / P-T5); mains from a shuffled deck Colosseum / MainPattern_2 /
    //    FarBreath / Pump / Fever (P-T11 / P-T12) every 65000 ms, and WildCannonMap (atk 16) 40000 ms after every second main (pattern_count >= 2).
    //  * Meteor_1 (attack 5) of phase 2 is an AI pick (BakalAi2.cs), not scheduled here.
    //  Readings: "while Bakal stands" = the timer is due and no action runs, no stagger / phase transition; a due timer waits for that state.
    //  The 65 s / 40 s gaps count from the end of the previous main (data). Main patterns NOT BUILT yet are skipped when drawn (counted in
    //  VMain0 + MSkipped, event BakalMainSkip) -- the stage-1 convention for unbuilt picks; their timers restart from the skip.
    //  SOLO RULES (user 2026-11-30, alive party count == 1, BakalSoloRule): PROJECT RULES, wired when each main is built --
    //   P1 Pattern2 (colosseum duel, attack 10): nobody is sent into the duel; the solo player does the OUTSIDE role (stopping the soul makers /
    //     keeping Pattern2_SoulCount < 100) for the original 60 s cast; success / fail by the original counter rule.
    //   P1 Pattern4 (fire beads, attack 15): the carrier is never imprisoned; collecting proceeds without the prison step; success = the original
    //     condition minus the release requirement.
    //   P2 WildCannonMap (atk 16): a dummy that looks exactly like the player's own character is the grabbed target; the player frees it by
    //     attacking (the original release-by-damage rule on the player's damage); the real player is not grabbed.
    //   P2 PumpPattern (atk 11): only the time limit per note changes, 4 s -> 8 s (room order and everything else original).
    public static class BakalMainRules
    {
        public const int CastMeteoMs = 15000, MainGapMs = 65000, WildCannonMapGapMs = 40000;
        public const int MNext = 0, MUsed = 1, MCount = 2, MActive = 3, MDeck = 4 /* ..8 */, MSkipped = 9, MCasts = 10, MWcmNext = 11, MLen = 24;
        // phase-1 mains (attack slots) and phase-2 mains (attack slots; 16 = WildCannonMap)
        public static readonly int[] Deck1 = { 9, 10, 14, 15, 16 }, Deck2 = { 8, 9, 10, 11, 12 };
        public const int WildCannonMap = 16;

        public static string Name(int phase, int atk) => phase == 1 ? (atk == 9
            ? "MainPattern1"
            : atk == 10 ? "MainPattern2" : atk == 14 ? "MainPattern3" : atk == 15 ? "MainPattern4" : atk == 16 ? "MainPattern5" : "?")
         : (atk == 8
             ? "Colosseum"
             : atk == 9
                 ? "MainPattern_2"
                 : atk == 10 ? "FarBreath" : atk == 11 ? "PumpPattern" : atk == 12 ? "FeverTime" : atk == 16 ? "WildCannonMap" : "?");

        // which mains are built (2026-12-01 stage 3: phase 1 all five; phase 2 Colosseum / MainPattern_2 / Pump / WildCannonMap -- FarBreath and
        //  FeverTime are skipped as before, RaidSimulation.BakalMainsP2.cs header)
        public static bool Built(int phase, int atk) => phase == 1
            ? (atk == 9 || atk == 10 || atk == 14 || atk == 15 || atk == 16)
            : (atk == 8 || atk == 9 || atk == 10 || atk == 11 || atk == 12 || atk == 16); // stage 4: FarBreath / FeverTime built
        public const int SoloPumpNoteMs = 8000, PumpNoteMs = 4000; // PROJECT RULE (solo pump)
    }

    public partial class RaidSimulation
    {
        // alive party count == 1 (the user's solo rules for the party-only mains; header)
        public bool BakalSoloRule
        {
            get
            {
                int n = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Hp > 0 && !Players[i].Departed)
                    {
                        n++;
                    }
                }

                return n == 1;
            }
        }

        int BkM(int k) => BakalAiVar[BakalAiRules.VMain0 + k];

        void BkMSet(int k, int v) => BakalAiVar[BakalAiRules.VMain0 + k] = v;

        void ResetBakalMains()
        {
            for (int k = 0; k < BakalMainRules.MLen; k++)
            {
                BakalAiVar[BakalAiRules.VMain0 + k] = 0;
            }

            BkMSet(BakalMainRules.MActive, -1);
            ClearBakalMainVar();
        }

        // 2026-12-07 path gate at the phase start: proc.act B0 [BAKAL PATHGATE] RED MAP MODE (p1 bakal_action_proc.act.txt 511 / p2-actions-full.txt
        //  12877), then the incoming's YELLOW MAP MODE in the same behaviour that turns the 15 s scheduler on (p1 etc_incoming_1_2 f8 with T13 / T15
        //  ON, p1-actions-full.txt 5861; p2 etc_incoming_2 f19 with P-T4 / P-T11 ON, p2-actions-full.txt 11419) -- this call stands for that
        //  moment (the incoming actions are not run by the sim), so the colour left is YELLOW.
        void BakalMainsPhaseStart()
        {
            ResetBakalMains();
            BmPathGate(BakalMainRules2.PgRed);
            BmPathGate(BakalMainRules2.PgYellow);
            BakalBossRoom = BossRoom; /* 2026-12-01 stage 4: each phase starts with Bakal in its arena */
            BkMSet(BakalMainRules.MNext, TickIndex + BakalMsTicks(BakalMainRules.MainGapMs));
            BkShuffleDeck();
        }

        void BkShuffleDeck()
        {
            var deck = Boss.Phase == 2 ? BakalMainRules.Deck2 : BakalMainRules.Deck1;
            int[] a = (int[])deck.Clone();

            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = (int)(NextRandom() % (uint)(i + 1));
                int t = a[i];
                a[i] = a[j];
                a[j] = t;
            }

            for (int i = 0; i < 5; i++)
            {
                BkMSet(BakalMainRules.MDeck + i, a[i]);
            }

            BkMSet(BakalMainRules.MUsed, 0);
        }
        public int BakalMainsSkipped => BkM(BakalMainRules.MSkipped);
        public int BakalMeteorCasts => BkM(BakalMainRules.MCasts);

        // called when Bakal stands (UpdateBakalAi, no action running); true = something started this tick
        bool UpdateBakalMainScheduler()
        {
            if (!BakalAiActive || BakalAiVar[BakalAiRules.VAct] >= 0)
            {
                return false;
            }

            var v = BakalAiVar;
            int ph = Boss.Phase == 2 ? 2 : 1;

            // 2026-12-01 stage 3: a running main owns the proc (T14 / P-T5 OFF, the select timer stopped); its own state-0 triggers run here
            if (BkM(BakalMainRules.MActive) >= 0)
            {
                return UpdateBakalMainIdle();
            }

            // main pattern due
            if (TickIndex >= BkM(BakalMainRules.MNext) && BkM(BakalMainRules.MNext) > 0)
            {
                int atk;

                if (ph == 2 && BkM(BakalMainRules.MCount) >= 2)
                {
                    atk = BakalMainRules.WildCannonMap;
                    BkMSet(BakalMainRules.MCount, 0);
                }
                else
                {
                    int used = BkM(BakalMainRules.MUsed);

                    if (used >= 5)
                    {
                        BkShuffleDeck();
                        used = 0;
                    }

                    atk = BkM(BakalMainRules.MDeck + used);
                    BkMSet(BakalMainRules.MUsed, used + 1);

                    if (ph == 2)
                    {
                        BkMSet(BakalMainRules.MCount, BkM(BakalMainRules.MCount) + 1);
                    }
                }

                bool wcmNext = ph == 2 && BkM(BakalMainRules.MCount) >= 2;
                int gap = wcmNext ? BakalMainRules.WildCannonMapGapMs : BakalMainRules.MainGapMs;

                if (!BakalMainRules.Built(ph, atk))
                {
                    BkMSet(BakalMainRules.MSkipped, BkM(BakalMainRules.MSkipped) + 1);
                    Emit("BakalMainSkip", Boss.Position, ph * 100 + atk, -1);
                    BkMSet(BakalMainRules.MNext, TickIndex + BakalMsTicks(gap));
                }
                else
                {
                    BmStart(ph, atk);
                    return true;
                } // 2026-12-01 stage 3 (RaidSimulation.BakalMainCore.cs)
            }

            // CastMeteo (phase 1) / TimeBomb_1 (phase 2) every 15 s
            if (TickIndex >= v[BakalAiRules.VCastNext] && v[BakalAiRules.VCastNext] > 0)
            {
                var d = ph == 2 ? BakalAiRules.Def(2102) : BakalAiRules.SlotDef(1, 5);
                v[BakalAiRules.VCastNext] = TickIndex + BakalMsTicks(BakalMainRules.CastMeteoMs);

                if (d != null)
                {
                    BkMSet(BakalMainRules.MCasts, BkM(BakalMainRules.MCasts) + 1);
                    BeginBakalAct(d, BakalTarget());
                    return true;
                }
            }

            return false;
        }
    }
}
