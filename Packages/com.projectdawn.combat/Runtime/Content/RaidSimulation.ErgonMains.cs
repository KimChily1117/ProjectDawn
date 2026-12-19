#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 STAGE 3 -- the pillar pool (11 / 12 / 17), the mains MP1 (13) / MP3 (19) / MP4 (20), Escape (etc 43) and
    //  the Proc judges T11-T24 (Research/ergon-extreme-20261211/sec-B §1, sec-C, sec-D D4-D9, sec-E 2-4; notes stage3/STAGE3.md). The objects
    //  are RaidSimulation.ErgonPillars.cs. Action ids follow stage 1: attacks 100 + slot, [etc action]s 200 + custom index.
    //  Each act's frame times are its .act [BASE ANI] [DELAY]s (dump/boss-acts-all-anis.txt); the frame events below cite the .act triggers.
    //  PROJECT RULES / readings (flagged in STAGE3.md):
    //   - every main chain act is UNINTERRUPTIBLE for the neutralize gauge hold (MP1 / MP3 / MP4 / CBR have the flag; the chained etc acts'
    //     flags were not all read) except the two groggy acts;
    //   - the boss screen casting gauge is cancelled when the judge action decides (both branches); the cast end's NEXT BEHAVIOR 22 / 24 only
    //     fires while the judge triggers are still on (it would otherwise re-enter the judge action);
    //   - p1done: MP1_2 f9 quakeshape type 13 (QuadrupleRing), MP4's field / line hazards and Escape's kinesissmallrock are built in
    //     RaidSimulation.ErgonField.cs; staff 109119058 and the camera objects are client presentation only; straightcrashrock's Fall.atk
    //     has no [damage bonus] line (미확인, P1DONE.md) and deals no damage here;
    //   - MP3_1 f12-19 PARABOLA / MP4_4 f0-6 PARABOLA are drawn as a linear move on the map (the z arc is not modelled);
    //   - MP3_2 small-rock showers: process 2 picks 0 or 1 at random per wave (rs(7, 10) + zone); the zone order re-inits after two waves.
    public static partial class ErgonRules
    {
        public const int ActCBR1 = 111, ActCBR2 = 112, ActCBR4 = 117, ActCBR1_2 = 208, ActCBR2_2 = 224, ActCBR4_2 = 226,
            ActMP1 = 113, ActMP1_2 = 212, ActMP1_3 = 213, ActMP1_4 = 214, ActMP1_5 = 215, ActMP1_3End = 228,
            ActMP3 = 119, ActMP3_1 = 229, ActMP3_2 = 230, ActMP3_3 = 231, ActMP3_4 = 232, ActMP3_5 = 233,
            ActMP4 = 120, ActMP4_1 = 234, ActMP4_2 = 235, ActMP4_3 = 236, ActMP4_4 = 237, ActMP4_5 = 238, ActMP4_6 = 239, ActMP4_7 = 240,
            ActMP4Groggy = 241, ActEscape = 243;
        public const int Mp4Total = 4, Mp4CastMs = 44500, GroggyMs13 = 16240, GroggyMs4 = 15800;
        // VCastName: 1 / 3 / 4 = MainPattern_x_casting, 5 = Groggy (MP1_5), 6 = MainPattern_4_7_Casing (MP4 groggy)
        public const int CastMp1 = 1, CastMp3 = 3, CastMp4 = 4, CastGroggy = 5, CastGroggy4 = 6;

        const string CbrBody = "120x24 80", CbrEnd1 = "120x3 640 240x7 180 90x6 120x2 180x2 80", CbrEnd2 = "120x3 640 240x7 180 90x12 100x3 120 90 360 180 80";
        const string Mp14 = "120x7 800 120 60x12 480 80 60 1000 80", Mp32 = "130 120x3 130 120x3 130 120x3 130 120x2 110 120 110x3 120 110x3";

        public static readonly Act[] Acts3 =
        {
            A(ActCBR1, "ergon_attack_crush_bigrock_1", "은자 에르곤 · 월석 생성", CbrBody, hold: true), // 2960
            A(ActCBR2, "ergon_attack_crush_bigrock_1", "은자 에르곤 · 월석 생성", CbrBody, hold: true), // Crush_BigRock_2.act BASE = the 1 ANI
            A(ActCBR4, "ergon_attack_crush_bigrock_1", "은자 에르곤 · 월석 생성", CbrBody, hold: true),
            A(ActCBR1_2, "ergon_attack_crush_bigrock_1_2", "은자 에르곤 · 월석 생성", CbrEnd1, hold: true), // 4080
            A(ActCBR2_2, "ergon_attack_crush_bigrock_2_2", "은자 에르곤 · 월석 생성", CbrEnd2, hold: true), // 5070
            A(ActCBR4_2, "ergon_attack_crush_bigrock_2_2", "은자 에르곤 · 월석 생성", CbrEnd2, hold: true),
            A(ActMP1, "ergon_attack_mainpattern_1", "은자 에르곤 · 세계의 중심", "120x11 240 100 200 80", hold: true), // 1940
            A(ActMP1_2, "ergon_attack_mainpattern_1_2", "은자 에르곤 · 세계의 중심", "120 500 120x3 80x2 100 120x5", hold: true), // 1840
            A(ActMP1_3, "ergon_attack_mainpattern_1_3", "은자 에르곤 · 세계의 중심", "120x3", true, true), // 360 loop
            A(ActMP1_3End, "ergon_attack_mainpattern_1_3_end", "은자 에르곤 · 세계의 중심", "120x9", true, true), // 1080 loop
            A(ActMP1_4, "ergon_attack_mainpattern_1_4", "은자 에르곤 · 세계의 중심", Mp14, hold: true), // 4180
            A(ActMP1_5, "ergon_attack_mainpattern_1_5", "은자 에르곤 · 그로기", "120x4 80 120x5 2000x8 100 80"), // 17340
            A(ActMP3, "ergon_attack_mainpattern_3", "은자 에르곤 · 내면의 깊이", "120x11 80", hold: true), // 1400
            A(ActMP3_1, "ergon_attack_mainpattern_3_1", "은자 에르곤 · 내면의 깊이", "90 260 190 100x4 80x2 120x2 130 50 20 70 90x2 80 70x2 90 360 100 80", hold: true), // 2640
            A(ActMP3_2, "ergon_attack_mainpattern_3_2", "은자 에르곤 · 내면의 깊이", Mp32, true, true), // 2850 loop
            A(ActMP3_3, "ergon_attack_mainpattern_3_2", "은자 에르곤 · 내면의 깊이", Mp32, true, true), // MainPattern_3_3.act BASE = the 3_2 ANI
            A(ActMP3_4, "ergon_attack_mainpattern_3_4", "은자 에르곤 · 내면의 깊이", "120 160 180 160x2 170 100x2 90 80", hold: true), // 1320
            A(ActMP3_5, "ergon_attack_mainpattern_1_4", "은자 에르곤 · 내면의 깊이", Mp14, hold: true), // MainPattern_3_5.act BASE = the 1_4 ANI
            A(ActMP4, "ergon_attack_mainpattern_4", "은자 에르곤 · 불변의 본질", "120x8 560 80 1320 190 80", hold: true), // 3190
            A(ActMP4_1, "ergon_attack_mainpattern_4_1", "은자 에르곤 · 불변의 본질",
                "100 80 60x2 80 120 360 60 360 80x11 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80x16 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 60x21 100 120x5 80", hold: true), // 10560
            A(ActMP4_2, "ergon_attack_mainpattern_4_2", "은자 에르곤 · 불변의 본질", "480 120x38 360 480 100x5 2000 120x6 80", hold: true), // 9180
            A(ActMP4_3, "ergon_attack_mainpattern_4_3", "은자 에르곤 · 불변의 본질", "120x75 560 80 660x2 1500 80", hold: true), // 12540
            A(ActMP4_4, "ergon_attack_mainpattern_4_4", "은자 에르곤 · 불변의 본질", "100 60x5 120x26 80", hold: true), // 3600
            A(ActMP4_5, "ergon_attack_mainpattern_4_5", "은자 에르곤 · 불변의 본질", "120x126 80", hold: true), // 15200
            A(ActMP4_6, "ergon_attack_mainpattern_4_6", "은자 에르곤 · 불변의 본질", "120x7 800 120 60x45 480 80", hold: true), // 5020
            A(ActMP4_7, "ergon_attack_mainpattern_4_7", "은자 에르곤 · 불변의 본질", "120x2 60 100 120 80 60 80 120x2 60 100 60 80 120x2 500 80 60 2500 80", hold: true), // 4740
            A(ActMP4Groggy, "ergon_attack_mainpattern_4_7_groggy", "은자 에르곤 · 그로기", "120x5 15000 120 80"), // 15800
            A(ActEscape, "ergon_escape", "은자 에르곤 · 탈출", "120 80x3 120x2 80x2 100 120x14 90 120x2 110x2 120 2400x2 80x2", hold: true), // 8170
        };
    }

    public partial class RaidSimulation
    {
        // ---------------- QA (server-only env, default off; the PROJECT_DAWN_QA_* style) ----------------
        // PROJECT_DAWN_QA_ERGON_MAIN = 13 | 19 | 20 [:seconds]: the Proc main pick B4 uses that slot (20 = MP4 first) and the main timer is `seconds`
        // PROJECT_DAWN_QA_ERGON_PILLAR = 11 | 12 | 17 [:seconds]: the Proc pillar pick and the pillar timer
        // FlowHost captures immutable QA overrides once. Editor and standalone tests stay dynamic.
        private static System.Collections.Generic.Dictionary<string,string> frozenErgonQa;
        public static void FreezeErgonQa()
        {
            var settings = new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Collections.DictionaryEntry pair in Environment.GetEnvironmentVariables())
                if (pair.Key is string key && key.StartsWith("PROJECT_DAWN_QA_ERGON_", StringComparison.OrdinalIgnoreCase))
                    settings[key] = (string)pair.Value;
            frozenErgonQa = settings;
        }

        static string ErgonQaEnv(string name) => frozenErgonQa == null ? Environment.GetEnvironmentVariable(name)
            : frozenErgonQa.TryGetValue(name,out var value) ? value : null;

        static bool ErgonQaParse(string name, out int slot, out int ms)
        {
            slot = -1;
            ms = -1;
            var v = ErgonQaEnv(name);

            if (string.IsNullOrEmpty(v))
            {
                return false;
            }

            var parts = v.Split(':');
            int.TryParse(parts[0], out slot);

            if (parts.Length > 1 && double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double s))
            {
                ms = (int)(s * 1000);
            }

            return true;
        }

        // PROJECT_DAWN_QA_ERGON_ESCAPE = 1 (p1check, default off): after the first MP4 ends (MP4_7 f20 / 4_7_groggy f7) the boss runs Escape
        //  at once (the B31 path: VEscapeUsed = 1, once per fight) instead of Rest / Rest_Short, so a live run can capture Escape without a
        //  party wipe (the original's only trigger: Proc T26 / T27 partyAliveMemberCount() == 0 for 4500 ms). No new sim state.
        bool ErgonQaEscapeNow()
        {
            if (ErgonQaEnv("PROJECT_DAWN_QA_ERGON_ESCAPE") != "1" || ErgonAiVar[ErgonRules.VEscapeUsed] != 0)
            {
                return false;
            }

            ErgonAiVar[ErgonRules.VEscapeUsed] = 1;
            return true;
        }

        // PROJECT_DAWN_QA_ERGON_HPFLOOR = 1 (p1check, default off): in Ergon a player's HP stops at 1 (RaidSimulation.cs, the player damage
        //  step). The hits, their damage numbers and every .atk bonus stay as they are (the user's rule: Ergon damage is never lowered); only
        //  the bots' deaths are skipped so a live run can reach MP4_4..7, the groggy and Escape (the auto bots do not dodge the MP4 field).
        internal static readonly bool ErgonQaHpFloor = ErgonQaEnv("PROJECT_DAWN_QA_ERGON_HPFLOOR") == "1";

        int ErgonQaMainMs() => ErgonQaParse("PROJECT_DAWN_QA_ERGON_MAIN", out _, out int ms) && ms > 0 ? ms : ErgonRules.MainMs;

        int ErgonQaPillarMs() => ErgonQaParse("PROJECT_DAWN_QA_ERGON_PILLAR", out _, out int ms) && ms > 0 ? ms : ErgonRules.PillarMs;

        int ErgonQaMainPick(int pick) => ErgonQaParse("PROJECT_DAWN_QA_ERGON_MAIN", out int slot, out _) && (slot == 13 || slot == 19 || slot == 20) ? slot : pick;

        int ErgonQaPillarPick(int b) => ErgonQaParse("PROJECT_DAWN_QA_ERGON_PILLAR", out int slot, out _) && Array.IndexOf(ErgonRules.PillarPool, slot) >= 0
            ? 8 + Array.IndexOf(ErgonRules.PillarPool, slot) : b;

        // ---------------- the screen casting gauge (client: ErgonPresenter.Mains.cs) ----------------
        void ErgonCastStart(int name, int ms)
        {
            var v = ErgonAiVar;
            v[ErgonRules.VCastStart] = TickIndex;
            v[ErgonRules.VCastMs] = ms;
            v[ErgonRules.VCastName] = name;
            v[ErgonRules.VCastPausedAt] = 0;
        }

        void ErgonCastCancel()
        {
            ErgonAiVar[ErgonRules.VCastName] = 0;
            ErgonAiVar[ErgonRules.VCastPausedAt] = 0;
        }

        void ErgonCastPause()
        {
            if (ErgonAiVar[ErgonRules.VCastName] != 0 && ErgonAiVar[ErgonRules.VCastPausedAt] == 0)
            {
                ErgonAiVar[ErgonRules.VCastPausedAt] = TickIndex; // NEXT BEHAVIOR WHEN STAND grey (B28 / B33)
            }
        }

        public int ErgonCastName => IsErgon ? ErgonAiVar[ErgonRules.VCastName] : 0;
        public bool ErgonCastPaused => ErgonAiVar[ErgonRules.VCastPausedAt] != 0;
        public int ErgonCastTotalMs => ErgonAiVar[ErgonRules.VCastMs];

        // elapsed ms of the gauge (frozen while paused)
        public float ErgonCastElapsedMs
        {
            get
            {
                var v = ErgonAiVar;
                int end = v[ErgonRules.VCastPausedAt] != 0 ? v[ErgonRules.VCastPausedAt] : TickIndex;
                return Math.Min(v[ErgonRules.VCastMs], (end - v[ErgonRules.VCastStart]) * 1000f / 60f);
            }
        }

        bool ErgonCastEnded => ErgonAiVar[ErgonRules.VCastName] != 0 && ErgonAiVar[ErgonRules.VCastPausedAt] == 0
            && TickIndex - ErgonAiVar[ErgonRules.VCastStart] >= ErgonMsTicks(ErgonAiVar[ErgonRules.VCastMs]);

        // the NUMBERSET (POS 334 459): remaining pillars while a main pattern's count triggers run; -1 = hidden
        public int ErgonMainCountShown => !IsErgon ? -1 : ErgonPhase2 ? ErgonP2CountShown // 2026-12-12 phase 2 stage 4 T29 / sun values (RaidSimulation.ErgonP2Mains2.cs)
            : (ErgonAiVar[ErgonRules.VProcOn] & (ErgonRules.T14 | ErgonRules.T18 | ErgonRules.T24)) != 0 ? ErgonAiVar[ErgonRules.VMpCount] : -1;

        public int ErgonMainSlot => ErgonAiVar[ErgonRules.VMainSlot];

        // ---------------- Proc T11-T24 ----------------
        // T11 / T15 / T21 (one pass, from the acts): INIT the count, NUMBERSET, TARGET CASTING SCREEN GAUGE, the judge triggers ON
        void ErgonMainBegin(int kind)
        {
            var v = ErgonAiVar;

            if (kind == 4)
            {
                v[ErgonRules.VMp4State] = 1; // MAIN_PATTERN_4_START
                v[ErgonRules.VMpTotal] = ErgonRules.Mp4Total;
                ErgonCastStart(ErgonRules.CastMp4, ErgonRules.Mp4CastMs);
                ErgonProcSet(ErgonRules.T22 | ErgonRules.T23 | ErgonRules.T24, true);
            }
            else
            {
                if (kind == 3)
                {
                    v[ErgonRules.VMp3State] = 1; // MAIN_PATTERN_3_START
                }

                v[ErgonRules.VMpTotal] = v[ErgonRules.VTotalCount]; // INIT_MAIN_PATTERN_COUNT (party 6 / solo 4)
                ErgonCastStart(kind, kind == 1 ? v[ErgonRules.VCountdown] - 5000 : v[ErgonRules.VCountdown]);
                ErgonProcSet(kind == 1 ? ErgonRules.T12 | ErgonRules.T13 | ErgonRules.T14 : ErgonRules.T16 | ErgonRules.T17 | ErgonRules.T18, true);
            }

            v[ErgonRules.VMpCount] = v[ErgonRules.VMpTotal];
            Emit("ErgonMainBegin", Boss.Position, kind, -1);
        }

        void UpdateErgonMainJudge()
        {
            var v = ErgonAiVar;

            if ((v[ErgonRules.VProcOn] & ErgonRules.MainJudgeBits) == 0 && !ErgonCastEnded)
            {
                return;
            }

            int found = ErgonPillarCount(ErgonObjRules.PEnd) + ErgonPillarCount(ErgonObjRules.PWaitEnd), waiting = ErgonPillarCount(ErgonObjRules.PWaitEnd);
            int total = v[ErgonRules.VMpTotal];

            // MP1: T12 failed / T13 success / T14 count; B22 (also the cast's NEXT BEHAVIOR 22) -> custom 28
            if (ErgonProc(ErgonRules.T12))
            {
                bool done = false;

                if (v[ErgonRules.VMp1State] == 2)
                {
                    v[ErgonRules.VMp1State] = 4;
                    done = true;
                }
                else if (waiting >= total)
                {
                    v[ErgonRules.VMp1State] = 3;
                    done = true;
                }
                else
                {
                    v[ErgonRules.VMpCount] = Math.Max(0, total - found);
                }

                if (done || ErgonCastEnded)
                {
                    ErgonProcSet(ErgonRules.T12 | ErgonRules.T13 | ErgonRules.T14, false); // B22
                    BeginErgonAct(ErgonRules.ActMP1_3End, false);
                }
            }

            // MP3: T16 / T17 / T18; B24 -> custom 31
            if (ErgonProc(ErgonRules.T16))
            {
                bool done = false;

                if (v[ErgonRules.VMp3State] == 2)
                {
                    v[ErgonRules.VMp3State] = 4;
                    done = true;
                }
                else if (waiting >= total)
                {
                    v[ErgonRules.VMp3State] = 3;
                    done = true;
                }
                else
                {
                    v[ErgonRules.VMpCount] = Math.Max(0, total - found);
                }

                if (done || ErgonCastEnded)
                {
                    ErgonProcSet(ErgonRules.T16 | ErgonRules.T17 | ErgonRules.T18, false);
                    BeginErgonAct(ErgonRules.ActMP3_3, false);
                }
            }

            // MP4: T22 failed / T23 success (count 0) / T24 count; B28 -> grey pause, custom 39; B33 (cast end) -> grey, T22 / T24 OFF
            if (ErgonProc(ErgonRules.T22) && v[ErgonRules.VMp4State] == 2 || ErgonProc(ErgonRules.T23) && waiting >= ErgonRules.Mp4Total)
            {
                bool success = v[ErgonRules.VMp4State] != 2;
                v[ErgonRules.VMp4State] = success ? 3 : 4;

                if (success)
                {
                    v[ErgonRules.VMpCount] = 0;
                }

                ErgonCastPause();
                ErgonProcSet(ErgonRules.T22 | ErgonRules.T23 | ErgonRules.T24, false);
                BeginErgonAct(ErgonRules.ActMP4_6, false);
                return;
            }

            if (ErgonProc(ErgonRules.T24))
            {
                v[ErgonRules.VMpCount] = Math.Max(0, ErgonRules.Mp4Total - found);
            }

            if (v[ErgonRules.VCastName] == ErgonRules.CastMp4 && ErgonCastEnded)
            {
                ErgonCastPause(); // B33
                ErgonProcSet(ErgonRules.T22 | ErgonRules.T24, false); // T23 stays on until MP4_6 f9 (sec-D D4)
            }
        }

        // ---------------- acts: ON SET ACTION / frame 0 ----------------
        void ErgonActEnter3(int id)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            ErgonMp4Enter(id); // p1done: MP4 field / line hazards ON SET + f0 (RaidSimulation.ErgonField.cs)

            switch (id)
            {
                case ErgonRules.ActMP1:
                case ErgonRules.ActMP3:
                    ErgonClearMoonStones(true); // ON SET T2-T4: pillars -> Destroy, 109016955 / 075 / 043 / 061 DESTROY
                    v[ErgonRules.VMainSlot] = id - 100;
                    break;
                case ErgonRules.ActMP4:
                    ErgonClearMoonStones(true);
                    v[ErgonRules.VMainSlot] = 20;
                    ErgonMoveTo(ErgonRules.Get(id), 0, 8, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 1); // f0-8 ACCEL to the centre
                    break;
                case ErgonRules.ActMP1_3:
                    ErgonMainBegin(1); // B0: PROC T11 ON
                    ErgonMp13Stones(); // T21 ON SET: one left
                    break;
                case ErgonRules.ActMP1_3End:
                case ErgonRules.ActMP3_3:
                    v[id == ErgonRules.ActMP1_3End ? ErgonRules.VMp1State : ErgonRules.VMp3State] = 0; // RESET on entry (sec-C 3.4)
                    break;
                case ErgonRules.ActMP1_5:
                    ErgonGroggyClear(false);
                    break;
                case ErgonRules.ActMP4Groggy:
                    ErgonGroggyClear(true);
                    ErgonMainTimerStart(); // f0 PROC 2 ON
                    v[ErgonRules.VVulnUntil] = TickIndex + ErgonMsTicks(ErgonRules.GroggyMs4); // APPENDAGE 15800 ms, damage reduce -35 %
                    ErgonCastStart(ErgonRules.CastGroggy4, ErgonRules.GroggyMs4); // green reverse gauge MainPattern_4_7_Casing
                    break;
                case ErgonRules.ActMP3_2:
                    ErgonMainBegin(3); // PROC T15 ON
                    v[ErgonRules.VA] = ErLr(0, 3); // INIT_COUNT process_0 = randomRange(0, 2)
                    v[ErgonRules.VB] = ErgonExcept(v[ErgonRules.VA]); // process_1
                    ErgonMp3Order(); // T1: INIT_SHOWER_TIMER / INIT_CIRCLE_ORDER
                    ErgonMp3Stones(2); // T1: two stones (index + 2) + NOTICE _3_1
                    break;
                case ErgonRules.ActMP3_4:
                    ErgonCastCancel();
                    break;
                case ErgonRules.ActMP4_1:
                {
                    v[ErgonRules.VMsi]++; // c:moon_stone_index += 1
                    v[ErgonRules.VA] = 45; // attack_arc_angle
                    v[ErgonRules.VB] = 800; // distance
                    ErgonSpawnStraight(ErgonRules.MapXCenter - 300, ErgonRules.MapYCenter + 20, 1, 1, 1, v[ErgonRules.VMsi], 300, 0, 300, 0); // B0
                    break;
                }
                case ErgonRules.ActMP4_2:
                {
                    int sel = ErLr(0, 2); // randomSelect(0, 1) -> B0 / B2 (B1 / B3 unreachable)
                    v[ErgonRules.VC] = sel;
                    ErgonMoveTo(ErgonRules.Get(id), 0, 5, new Vector2(ErgonRules.MapXEnd - 200, sel == 0 ? ErgonRules.MapYEnd - 50 : ErgonRules.MapYStart + 50), 0);
                    break;
                }
                case ErgonRules.ActMP4_3:
                    ErgonMoveTo(ErgonRules.Get(id), 0, 3, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 0);
                    break;
                case ErgonRules.ActMP4_4:
                    ErgonMoveTo(ErgonRules.Get(id), 0, 6, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 0); // PARABOLA (linear here)
                    break;
                case ErgonRules.ActMP4_7:
                    for (int j = 0; j < ErgonObjRules.Cap; j++)
                    {
                        if (ErgonObjKind(j) == ErgonObjRules.Pillar && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PExplosion)
                        {
                            ErgonPillarExplode(j); // f0: every 109119044 -> custom 2
                        }
                    }

                    break;
                case ErgonRules.ActEscape:
                    ErgonProcSet(ErgonRules.MainJudgeBits, false); // B7: Proc T11-T18, T21-T24 OFF
                    v[ErgonRules.VEscapeTick] = TickIndex;
                    ErgonMoveTo(ErgonRules.Get(id), 0, 3, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 1); // f0-3 ACCEL to the centre
                    Emit("ErgonEscape", Boss.Position, 43, -1);
                    break;
            }
        }

        int ErgonExcept(int a)
        {
            int b = ErLr(0, 2);
            return b >= a ? b + 1 : b; // randomRangeExcept(0, 2, 1, a)
        }

        void ErgonPillarExplode(int j)
        {
            ErgonPillarSetState(j, ErgonObjRules.PExplosion);
            ErgonPillarExplodeStart((int)ErgonObjP(j, 0));
        }

        // MP1_5 / MP4_7_Groggy entry: Wait_End pillars DESTROY (B7), the rest -> End / Destroy, 109016955 / 075 / 043 / 061 / 057 DESTROY
        void ErgonGroggyClear(bool mp4)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                int k = ErgonObjKind(j);

                if (k == ErgonObjRules.Pillar)
                {
                    if (Ef(j, ErgonObjRules.Cur) == ErgonObjRules.PWaitEnd)
                    {
                        ErgonKill(j);
                    }
                    else if (Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PEnd && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PDestroy)
                    {
                        ErgonPillarSetState(j, mp4 ? ErgonObjRules.PDestroy : ErgonObjRules.PEnd);
                    }
                }
                else if (k == ErgonObjRules.Hidden || k == ErgonObjRules.Finder || k == ErgonObjRules.Quake || k == ErgonObjRules.Shower
                    || k == ErgonObjRules.PillarDirect)
                {
                    ErgonKill(j);
                }
            }
        }

        // MP1_3 T21 (ON SET): one stone left; T22-T24 in ErgonActStep3
        void ErgonMp13Stones()
        {
            ErgonAiVar[ErgonRules.VMsi]++;
            ErgonSpawnGroundCrash(ErLr(200, 700), ErLr(230, 500), 1, 1, ErgonAiVar[ErgonRules.VMsi], 0);
        }

        void ErgonStoneLeft(int msi) => ErgonSpawnGroundCrash(ErLr(200, 700), ErLr(230, 500), 1, 1, msi, 0);

        void ErgonStoneRight(int msi) => ErgonSpawnGroundCrash(ErLr(900, 1500), ErLr(230, 500), 1, 1, msi, 0);

        // MP3_2 T1 / T2 / T3: n stones (n 2 = UPDATE_MOON_STONE_INDEX_DOUBLE, index and index - 1) at (lr(200, 1500), lr(230, 500))
        void ErgonMp3Stones(int n)
        {
            var v = ErgonAiVar;
            v[ErgonRules.VMsi] += n;

            for (int k = 0; k < n; k++)
            {
                ErgonSpawnGroundCrash(ErLr(200, 1500), ErLr(230, 500), 1, 1, v[ErgonRules.VMsi] - k, 0);
            }

            v[ErgonRules.VD] = TickIndex; // INIT_SHOWER_TIMER
        }

        // INIT_CIRCLE_ORDER: zone_0 = randomRange(0, 2), zone_1 = another
        void ErgonMp3Order()
        {
            var v = ErgonAiVar;
            v[ErgonRules.VE] = ErLr(0, 3);
            v[ErgonRules.VF] = ErgonExcept(v[ErgonRules.VE]);
            v[ErgonRules.VD] = TickIndex;
        }

        // straightcrashrock (warning, type, index, distance, is_main, delay, angle); Cnt = the meetpoint Throw tick (0 = waiting)
        int ErgonSpawnStraight(float x, float y, int dir, int warning, int type, int msi, float distance, int isMain, float delay, float angle)
        {
            return ErgonSpawn(ErgonObjRules.StraightCrash, x, y, dir, warning, type, msi, distance, isMain, delay, angle, x, y);
        }

        // straightmeetpoint 109123392 (trigger 0 / 1, index): f1 picks the straightcrashrock with warning == trigger and the index, f10 960 Throw
        void ErgonStraightMeet(int msi)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.StraightCrash && (int)ErgonObjP(j, 2) == msi && Ef(j, ErgonObjRules.Cnt) == 0)
                {
                    EfSet(j, ErgonObjRules.Cnt, TickIndex + ErgonMsTicks(960));
                }
            }
        }

        public static Vector2 ErgonStraightOffset(float d, float angle, int dir, double t)
        {
            double u = Math.Min(1, Math.Max(0, t / 2500.0)), k = Math.Pow(u, 5), a = angle * Math.PI / 180.0;
            return new Vector2((float)(d * Math.Cos(a) * dir * k), (float)(-d * ErgonRules.Rate * Math.Sin(a) * k));
        }

        // ThrowStraight: 2500 ms QUINT IN by (d cos a, -d 0.29 sin a); warning 1 -> Explosion (SPHERE r400 WildCannonCrashRock.atk, energy x 7,
        //  emblempillar (type, index)), else DESTROY
        void ErgonStraightCrashStep(int i)
        {
            int at = Ef(i, ErgonObjRules.Cnt), state = Ef(i, ErgonObjRules.Aux2);

            if (state == ErgonObjRules.CExplosion)
            {
                double s = ErgonRowStateMs(i);

                if (s <= 150)
                {
                    ErgonSphereHits(i, ErgonObjX(i), ErgonObjY(i), 400, 116, 400, ErgonObjRules.BonusWildCrash, "ErgonStraightCrash");
                }

                if (s >= 850)
                {
                    ErgonKill(i);
                }

                return;
            }

            if (at == 0 || TickIndex < at)
            {
                if (ErgonObjMs(i) >= 60000)
                {
                    ErgonKill(i);
                }

                return;
            }

            double t = (TickIndex - at) * 1000.0 / 60.0;
            var o = ErgonStraightOffset(ErgonObjP(i, 3), ErgonObjP(i, 6), ErgonObjDir(i), t);
            float x = ErgonObjP(i, 7) + o.x, y = ErgonObjP(i, 8) + o.y;
            ErgonMoveRow(i, x, y);

            if (t >= 2500)
            {
                if ((int)ErgonObjP(i, 0) == 1)
                {
                    ErgonMoonStoneExplode(i, x, y, (int)ErgonObjP(i, 1), (int)ErgonObjP(i, 2), 0, (int)ErgonObjP(i, 4));
                }
                else
                {
                    ErgonKill(i);
                }
            }
        }

        // fallingcrashrock (warning 2800, type, index, is_main, is_center): f1 CIRCLE 900 TIME warning POST 200; warning - 1700 = 1100 crashrock
        //  at (rr(-300, 300), 0, z 450) from itself; DESTROY at the basic end (6480) unless its crashrock landed first
        void ErgonFallingCrashStep(int i, double ms, double pms)
        {
            double at = ErgonObjP(i, 0) - 1700;

            if (pms < at && ms >= at)
            {
                ErgonSpawnCrashRock(ErgonObjX(i) + ErRr(-300, 300), ErgonObjY(i), 0, (int)ErgonObjP(i, 1), (int)ErgonObjP(i, 2), (int)ErgonObjP(i, 3), (int)ErgonObjP(i, 4));
            }

            if (ms >= 6480)
            {
                ErgonKill(i);
            }
        }

        // MP1_3 floor rings (B2 / B3 / B4): P0 inner, P1 outer (DISTANCE from the boss), P2 window start, P3 window length, P4 RESET period
        void ErgonFloorZoneStep(int i, double ms)
        {
            float start = ErgonObjP(i, 2), len = ErgonObjP(i, 3), reset = ErgonObjP(i, 4);

            if (ms >= start && ms < start + len)
            {
                int period = (int)((ms - start) / reset);

                if (period != Ef(i, ErgonObjRules.Aux2))
                {
                    EfSet(i, ErgonObjRules.Aux2, period);
                    EfSet(i, ErgonObjRules.Hit, 0); // LAST ATTACKSUCCESSES RESET
                }

                var s = ErgonBossPx;

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    int d = ErgonEngineDistance(q.x - s.x, q.y - s.y);

                    if (d > ErgonObjP(i, 0) && d < ErgonObjP(i, 1))
                    {
                        ErgonObjHit(i, p, 0, "ErgonMp13Floor"); // Attack_MainPattern_1_3.atk [damage bonus] 0
                    }
                }
            }

            if (ms >= start + len)
            {
                ErgonKill(i);
            }
        }

        // ---------------- acts: frames ----------------
        bool ErgonActStep3(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            ErgonMp4Step(id, d, e, pe); // p1done: MP4 / Escape frame hazards (RaidSimulation.ErgonField.cs)

            switch (id)
            {
                // ---- pillar pool (sec-B §1) ----
                case ErgonRules.ActCBR1:
                    if (ErFrame(d, 4, e, pe))
                    {
                        v[ErgonRules.VMsi]++;
                        ErgonSpawnGroundCrash(ErRr(250, 600), ErRr(250, 400), 1, 1, v[ErgonRules.VMsi], 1); // is_main = c:current_phase - 1 = 1
                    }

                    if (ErFrame(d, 7, e, pe) && ErgonPartyMode)
                    {
                        v[ErgonRules.VMsi]++;
                        ErgonSpawnGroundCrash(ErRr(700, 1200), ErRr(250, 400), 1, 1, v[ErgonRules.VMsi], 0);
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        v[ErgonRules.VMsi]++;
                        ErgonSpawnGroundCrash(ErRr(700, 1200), ErRr(250, 400), 1, 1, v[ErgonRules.VMsi], 0);
                    }

                    return ErgonCbrNotice(d, e, pe) || ErgonChainAt(d, e, pe, 24, ErgonCustom(8));
                case ErgonRules.ActCBR2:
                    if (ErFrame(d, 3, e, pe) && ErgonPartyMode)
                    {
                        v[ErgonRules.VMsi]++; // GET_MOON_STONE_POSITION_CENTER
                        ErgonSpawnGroundCrash(ErLr(ErgonRules.MapXCenter - 200, ErgonRules.MapXCenter + 200), ErLr(225, 450), 1, 1, v[ErgonRules.VMsi], 0);
                    }

                    if (ErFrame(d, 4, e, pe) || ErFrame(d, 6, e, pe))
                    {
                        bool right = ErFrame(d, 6, e, pe);
                        v[ErgonRules.VMsi]++;
                        int tx = right ? ErLr(ErgonRules.MapXCenter + 300, 1100) : ErLr(400, ErgonRules.MapXCenter - 300), ty = ErLr(225, 450);
                        int main = right ? 1 : 0; // the right pair passes c:current_phase - 1
                        ErgonSpawnWildCrash(tx + 200, ty, -1, 1, 1, v[ErgonRules.VMsi], 200, main, 300);
                        ErgonSpawnWildCrash(tx - 200, ty, 1, 1, 1, v[ErgonRules.VMsi], 200, main, 300);
                    }

                    return ErgonCbrNotice(d, e, pe) || ErgonChainAt(d, e, pe, 24, ErgonCustom(24));
                case ErgonRules.ActCBR4:
                    if (ErFrame(d, 4, e, pe))
                    {
                        v[ErgonRules.VE] = ErgonCbr4Target(-1, -1);
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        v[ErgonRules.VF] = ErgonCbr4Target(v[ErgonRules.VE], -1);
                    }

                    if (ErFrame(d, 12, e, pe) && ErgonPartyMode)
                    {
                        ErgonCbr4Target(v[ErgonRules.VE], v[ErgonRules.VF]);
                    }

                    return ErgonCbrNotice(d, e, pe) || ErgonChainAt(d, e, pe, 24, ErgonCustom(26));
                case ErgonRules.ActCBR1_2:
                    if (ErFrame(d, 22, e, pe))
                    {
                        ErgonPillarTimerStart(); // PROC T5 ON
                        ErgonChain(ErgonRules.ActRest);
                        return true;
                    }

                    return false;
                case ErgonRules.ActCBR2_2:
                case ErgonRules.ActCBR4_2:
                    if (ErFrame(d, 31, e, pe))
                    {
                        ErgonPillarTimerStart(); // PROC T5 ON
                        ErgonChain(ErgonRules.ActRestShort);
                        return true;
                    }

                    return false;

                // ---- MP1 (sec-C §3) ----
                case ErgonRules.ActMP1:
                    if (ErFrame(d, 3, e, pe))
                    {
                        v[ErgonRules.VMp1State] = 1;
                    }

                    return ErgonChainAt(d, e, pe, 14, ErgonRules.ActMP1_2);
                case ErgonRules.ActMP1_2:
                    if (ErFrame(d, 1, e, pe))
                    {
                        Boss.Position = ErgonAt(ErgonRules.MapXCenter, ErgonRules.MapYCenter); // f1 TELEPORT (c:map_x_center, c:map_y_center)
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonSpawnQuake(s.x, s.y, 3, 250, -1, 200); // ARG 3 250 -1 200
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonSpawnQuake(s.x, s.y, 13, 700, 1, 300, 200); // ARG 13 700 1 300 200: type 13 QuadrupleRing (p1done)
                    }

                    return ErgonChainAt(d, e, pe, 12, ErgonRules.ActMP1_3);
                case ErgonRules.ActMP1_3:
                    ErgonMp13Step(d, e, pe);
                    return false;
                case ErgonRules.ActMP1_3End:
                case ErgonRules.ActMP3_3:
                    if (e >= 500 && pe < 500) // T0 CHECK TIME 500: judge
                    {
                        bool mp1 = id == ErgonRules.ActMP1_3End;
                        int found = ErgonPillarCount(ErgonObjRules.PEnd) + ErgonPillarCount(ErgonObjRules.PWaitEnd);
                        bool success = found >= v[ErgonRules.VMpTotal] || v[mp1 ? ErgonRules.VMp1State : ErgonRules.VMp3State] == 3;
                        ErgonCastCancel();
                        Emit(success ? "ErgonMainSuccess" : "ErgonMainFail", Boss.Position, mp1 ? 13 : 19, -1);
                        ErgonChain(success ? ErgonRules.ActMP1_5 : mp1 ? ErgonRules.ActMP1_4 : ErgonRules.ActMP3_4);
                        return true;
                    }

                    return false;
                case ErgonRules.ActMP1_4:
                case ErgonRules.ActMP3_5:
                    return ErgonMainFailStep(d, e, pe, id == ErgonRules.ActMP1_4 ? ErgonRules.ActRest : ErgonRules.ActRestShort);
                case ErgonRules.ActMP1_5:
                    if (ErFrame(d, 8, e, pe))
                    {
                        v[ErgonRules.VVulnUntil] = TickIndex + ErgonMsTicks(ErgonRules.GroggyMs13); // APPENDAGE 16240 ms, damage reduce -35 %
                        ErgonMainTimerStart(); // PROC T2 ON
                        ErgonCastStart(ErgonRules.CastGroggy, ErgonRules.GroggyMs13);
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        ErgonCastCancel();
                        ErgonExtendPillarTimer(); // PROC T25 ON
                        ErgonChain(ErgonRules.ActRestShort);
                        return true;
                    }

                    return false;

                // ---- MP3 (sec-C §4) ----
                case ErgonRules.ActMP3:
                    if (ErFrame(d, 3, e, pe))
                    {
                        ErgonMoveTo(d, 3, 6, new Vector2(830, 320), 5); // f3-6 QUINT OUT to (830, 320)
                    }

                    return ErgonChainAt(d, e, pe, 11, ErgonRules.ActMP3_1);
                case ErgonRules.ActMP3_1:
                    for (int f = 2; f <= 4; f++)
                    {
                        if (ErFrame(d, f, e, pe))
                        {
                            double a = (90 + 120 * (f - 2)) * Math.PI / 180.0; // 90 / 210 / 330
                            ErgonSpawnQuake(ErgonRules.MapXCenter + 250 * (float)Math.Cos(a), ErgonRules.MapYCenter - 250 * ErgonRules.Rate * (float)Math.Sin(a),
                                3, 500, f == 3 ? 1 : -1, 0, 300, 7); // ARG 3 500 -+1 0 300 7
                        }
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonMoveTo(d, 12, 19, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 0); // PARABOLA (linear here)
                    }

                    return ErgonChainAt(d, e, pe, 23, ErgonRules.ActMP3_2);
                case ErgonRules.ActMP3_2:
                    ErgonMp32Step(e, pe);
                    return false;
                case ErgonRules.ActMP3_4:
                    return ErgonChainAt(d, e, pe, 9, ErgonRules.ActMP3_5);

                // ---- MP4 (sec-D D5) ----
                case ErgonRules.ActMP4:
                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonClearMoonStones(true); // f12: the previous pattern's leftovers
                        ErgonChain(ErgonRules.ActMP4_1);
                        return true;
                    }

                    return false;
                case ErgonRules.ActMP4_1:
                    if (ErFrame(d, 10, e, pe))
                    {
                        ErgonSpawnStraight(ErgonRules.MapXCenter + 300, ErgonRules.MapYCenter + 20, -1, 0, 1, v[ErgonRules.VMsi], 300, 0, 300, 0); // warning 0
                    }

                    if (ErPeriodic(d, e, pe, d.Start[15], 50, true, 30) && v[ErgonRules.VB] >= 100) // T4: the inward spiral of MoveStraight lines
                    {
                        double a = v[ErgonRules.VA] * Math.PI / 180.0;
                        ErgonSpawnQuake(ErgonRules.MapXCenter + v[ErgonRules.VB] * (float)Math.Cos(a), ErgonRules.MapYCenter - v[ErgonRules.VB] * (float)Math.Sin(a),
                            0, 100, 1, 90 + v[ErgonRules.VA], 50, 15, 1400, 800);
                        v[ErgonRules.VA] += 90;
                        v[ErgonRules.VB] -= 25;
                    }

                    if (ErFrame(d, 45, e, pe))
                    {
                        ErgonStraightMeet(v[ErgonRules.VMsi]); // straightmeetpoint x 2
                        ErgonMainBegin(4); // PROC 21 ON: the 44.5 s casting
                    }

                    return ErgonChainAt(d, e, pe, 123, ErgonRules.ActMP4_2);
                case ErgonRules.ActMP4_2:
                    if (ErFrame(d, 25, e, pe))
                    {
                        v[ErgonRules.VMsi] += 2;
                        bool sel0 = v[ErgonRules.VC] == 0;
                        ErgonSpawnFalling(ErgonRules.MapXEnd - 200, sel0 ? ErgonRules.MapYStart + 50 : ErgonRules.MapYEnd - 50, v[ErgonRules.VMsi]);
                        ErgonSpawnFalling(ErgonRules.MapXStart + 200, sel0 ? ErgonRules.MapYEnd - 50 : ErgonRules.MapYStart + 50, v[ErgonRules.VMsi] - 1);
                    }

                    return ErgonChainAt(d, e, pe, 53, ErgonRules.ActMP4_3);
                case ErgonRules.ActMP4_3:
                    if (ErFrame(d, 45, e, pe))
                    {
                        v[ErgonRules.VMsi]++;
                        ErgonSpawnStraight(ErgonRules.MapXCenter, ErgonRules.MapYCenter + 50 + 116, 1, 1, 1, v[ErgonRules.VMsi], 400, 0, 300, 90);
                    }

                    if (ErFrame(d, 55, e, pe))
                    {
                        ErgonSpawnStraight(ErgonRules.MapXCenter, ErgonRules.MapYCenter + 50 - 116, -1, 0, 1, v[ErgonRules.VMsi], 400, 0, 300, -90);
                    }

                    if (ErFrame(d, 77, e, pe))
                    {
                        ErgonStraightMeet(v[ErgonRules.VMsi]);
                    }

                    return ErgonChainAt(d, e, pe, 80, ErgonRules.ActMP4_4);
                case ErgonRules.ActMP4_4:
                    return ErgonChainAt(d, e, pe, 31, ErgonRules.ActMP4_5);
                case ErgonRules.ActMP4_5:
                    return ErgonChainAt(d, e, pe, 109, ErgonRules.ActMP4_6);
                case ErgonRules.ActMP4_6:
                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonCastPause();
                        ErgonProcSet(ErgonRules.T22 | ErgonRules.T23 | ErgonRules.T24, false); // PROC 22-24 OFF

                        for (int j = 0; j < ErgonObjRules.Cap; j++)
                        {
                            int st = Ef(j, ErgonObjRules.Cur);

                            if (ErgonObjKind(j) == ErgonObjRules.Pillar && (st == ErgonObjRules.PLoop || st == ErgonObjRules.PDamage || st == ErgonObjRules.PDimmed))
                            {
                                ErgonPillarSetState(j, ErgonObjRules.PNoCast); // custom 8 Loop_NoCasting
                            }
                        }
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        ErgonMoveTo(d, 10, 17, new Vector2(ErgonRules.MapXCenter, ErgonRules.MapYCenter), 0);
                    }

                    if (ErFrame(d, 20, e, pe))
                    {
                        for (int j = 0; j < ErgonObjRules.Cap; j++)
                        {
                            if (ErgonObjKind(j) == ErgonObjRules.Pillar && Ef(j, ErgonObjRules.Cur) == ErgonObjRules.PWaitEnd)
                            {
                                ErgonKill(j); // f20: etc 5 pillars DESTROY
                            }
                        }
                    }

                    if (ErFrame(d, 55, e, pe))
                    {
                        bool success = v[ErgonRules.VMp4State] == 3;
                        v[ErgonRules.VMp4State] = 0; // RESET after the compare
                        ErgonCastCancel();
                        Emit(success ? "ErgonMainSuccess" : "ErgonMainFail", Boss.Position, 20, -1);
                        ErgonChain(success ? ErgonRules.ActMP4Groggy : ErgonRules.ActMP4_7);
                        return true;
                    }

                    return false;
                case ErgonRules.ActMP4_7:
                    if (ErFrame(d, 20, e, pe))
                    {
                        ErgonMainTimerStart(); // PROC 2
                        ErgonExtendPillarTimer(); // PROC 25
                        ErgonChain(ErgonQaEscapeNow() ? ErgonRules.ActEscape : ErgonRules.ActRest);
                        return true;
                    }

                    return false;
                case ErgonRules.ActMP4Groggy:
                    if (ErFrame(d, 7, e, pe))
                    {
                        ErgonCastCancel();
                        ErgonExtendPillarTimer(); // PROC 25 ON
                        ErgonChain(ErgonQaEscapeNow() ? ErgonRules.ActEscape : ErgonRules.ActRestShort);
                        return true;
                    }

                    return false;

                // ---- Escape (sec-E 2-4) ----
                case ErgonRules.ActEscape:
                    if (ErPeriodic(d, e, pe, d.Start[3], 100, true, 20)) // B9 / B10 groundmiddlerock
                    {
                        if (ErLr(9, 11) == 9)
                        {
                            ErgonSpawnMiddleRock(ErLr(100, 700), s.y + (ErHalf() ? -1 : 1) * ErLr(100, 500), 1, ErLr(300, 500), ErgonLrDown(-70, -310), -1, -1);
                        }
                        else
                        {
                            ErgonSpawnMiddleRock(ErLr(800, 1500), s.y + (ErHalf() ? -1 : 1) * ErLr(100, 500), -1, ErLr(300, 500), ErLr(70, 310), -1, -1);
                        }
                    }

                    return ErgonChainAt(d, e, pe, 32, ErgonRules.ActRestShort);
            }

            return false;
        }

        bool ErgonCbrNotice(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 15, e, pe))
            {
                Emit("ErgonNotice", Boss.Position, ErLr(2, 5) - 2, -1); // Make_MoonStone_0 / 1 / 2 (Hermitage_Notice, 5000 ms)
            }

            return false;
        }

        // Crush_BigRock_4: a random player (seat not in the exclusions) gets targetingcrashrock (1, 1, ++index); none -> groundcrashrock at the
        //  CENTER position. Returns the picked player id (-1 none).
        int ErgonCbr4Target(int ex0, int ex1)
        {
            var v = ErgonAiVar;
            int n = 0;

            foreach (var p in Players)
            {
                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId && p.Id != ex0 && p.Id != ex1)
                {
                    n++;
                }
            }

            v[ErgonRules.VMsi]++;

            if (n == 0)
            {
                ErgonSpawnGroundCrash(ErLr(ErgonRules.MapXCenter - 200, ErgonRules.MapXCenter + 200), ErLr(225, 450), 1, 1, v[ErgonRules.VMsi], 0);
                return -1;
            }

            int pick = (int)(NextRandom() % (uint)n);

            foreach (var p in Players)
            {
                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId && p.Id != ex0 && p.Id != ex1 && pick-- == 0)
                {
                    ErgonSpawnTargetCrash(p, 1, 1, v[ErgonRules.VMsi], 0);
                    return p.Id;
                }
            }

            return -1;
        }

        void ErgonSpawnFalling(float x, float y, int msi) => ErgonSpawn(ErgonObjRules.FallingCrash, x, y, 1, 2800, 1, msi, 0, 1);

        // MP1_3: T1 1200 -> T2 CHECK TIME EX 6000 IMMEDIATE legacyRandom(2, 5) floor rings; T22-T24 stones
        void ErgonMp13Step(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            int stage = v[ErgonRules.VA];

            // the stone schedule: T22 5000, T23 +5000, T24 +10000 (CHECK TIME from each enable)
            if (stage == 0 && e >= 5000)
            {
                v[ErgonRules.VA] = 1;
                v[ErgonRules.VMsi]++;
                ErgonStoneRight(v[ErgonRules.VMsi]);
                Emit("ErgonNotice", Boss.Position, 11, -1); // MainPattern_1_1
            }
            else if (stage == 1 && e >= 10000 || stage == 2 && e >= 20000)
            {
                v[ErgonRules.VA] = stage + 1;

                if (v[ErgonRules.VTotalCount] == 6)
                {
                    v[ErgonRules.VMsi] += 2; // UPDATE_MOON_STONE_INDEX_DOUBLE: right index - 1, left index
                    ErgonStoneRight(v[ErgonRules.VMsi] - 1);
                    ErgonStoneLeft(v[ErgonRules.VMsi]);
                }
                else
                {
                    v[ErgonRules.VMsi]++;
                    ErgonStoneLeft(v[ErgonRules.VMsi]);
                }

                if (stage == 2)
                {
                    Emit("ErgonNotice", Boss.Position, 12, -1); // MainPattern_1_2
                }
            }

            if (ErPeriodic(d, e, pe, 1200, 6000, true, int.MaxValue))
            {
                int pick = ErLr(2, 5);
                // FOA_RED warning TIME 2000 POST 1000 on the boss (destroyed on action change); the hit window by DISTANCE from the boss
                if (pick == 2)
                {
                    ErgonWarn(s.x, s.y, 500, 2000, 1000, true, true);
                    ErgonFloorZone(-1, 250, 2400, 1500, 200);
                }
                else if (pick == 3)
                {
                    ErgonWarnRingBound(s.x, s.y, 1400, 500);
                    ErgonFloorZone(250, 700, 2400, 1500, 300);
                }
                else
                {
                    ErgonWarnRingBound(s.x, s.y, 2000, 1400);
                    ErgonFloorZone(700, 1000, 2000, 1000, 300);
                }
            }
        }

        void ErgonWarnRingBound(float x, float y, float outer, float inner)
        {
            ErgonWarnRing(x, y, outer, inner, 2000, 1000);

            for (int j = ErgonObjRules.Cap - 1; j >= 0; j--)
            {
                if (ErgonObjKind(j) == ErgonObjRules.WarnRing && Ef(j, ErgonObjRules.Born) == TickIndex)
                {
                    EfSet(j, ErgonObjRules.Flags, Ef(j, ErgonObjRules.Flags) | ErgonObjRules.FlagActionBound);
                    break;
                }
            }
        }

        void ErgonFloorZone(float inner, float outer, float start, float len, float reset)
        {
            var s = ErgonBossPx;
            int i = ErgonSpawn(ErgonObjRules.FloorZone, s.x, s.y, 1, inner, outer, start, len, reset);

            if (i >= 0)
            {
                EfSet(i, ErgonObjRules.Flags, ErgonObjRules.FlagActionBound | ErgonObjRules.FlagFollowBoss);
                EfSet(i, ErgonObjRules.Aux2, -1);
            }
        }

        // MP3_2: stones T2 12000 / T3 +10000 (party 2 / solo 1); T4 small-rock showers every 6500 into zone_0 then zone_1
        void ErgonMp32Step(double e, double pe)
        {
            var v = ErgonAiVar;
            int stage = v[ErgonRules.VG];

            if (stage == 0 && e >= 12000 || stage == 1 && e >= 22000)
            {
                v[ErgonRules.VG] = stage + 1;
                ErgonMp3Stones(ErgonPartyMode ? 2 : 1);
                ErgonMp3Order(); // INIT_CIRCLE_ORDER

                if (stage == 1)
                {
                    Emit("ErgonNotice", Boss.Position, 32, -1); // MainPattern_3_2
                }
            }

            if (v[ErgonRules.VE] >= 0 && TickIndex > v[ErgonRules.VD] + ErgonMsTicks(6500))
            {
                int zone = v[ErgonRules.VE], process = v[ErgonRules.VA] == 2 ? ErLr(0, 2) : v[ErgonRules.VA];
                double a = (90 + 120 * zone) * Math.PI / 180.0;
                float zx = ErgonRules.MapXCenter + 250 * (float)Math.Cos(a), zy = ErgonRules.MapYCenter - 250 * ErgonRules.Rate * (float)Math.Sin(a);

                if (process == 0)
                {
                    ErgonSpawn(ErgonObjRules.Shower, zx, zy, 1, 2800, 1000, 2800, 1, 5, 0);
                }
                else
                {
                    ErgonSpawn(ErgonObjRules.Shower, zx, zy, 1, 1000, 0, 2800, 1, 18, 1);
                }

                v[ErgonRules.VD] = TickIndex; // the timer
                v[ErgonRules.VE] = v[ErgonRules.VF]; // NEXT_ORDER
                v[ErgonRules.VF] = -1;

                if (v[ErgonRules.VE] < 0)
                {
                    ErgonMp3Order();
                    v[ErgonRules.VA] = v[ErgonRules.VB] >= 0 ? v[ErgonRules.VB] : ErLr(0, 3); // NEXT_COUNT
                    v[ErgonRules.VB] = ErgonExcept(v[ErgonRules.VA]);
                }
            }
        }

        // MP1_4 / MP3_5: f6-8 emblempillardirect (right half every 80, left half every 60), f14 quakeshape DESTROY, f16 every pillar ->
        //  Explosion, f16-21 one random direct pillar every 60 -> Explosion_Direct, f23 the rest, f25 PROC T2 + T25 -> Rest / Rest_Short
        bool ErgonMainFailStep(ErgonRules.Act d, double e, double pe, int rest)
        {
            if (ErPeriodic(d, e, pe, d.Start[6], 80, false, 8))
            {
                ErgonSpawnPillarDirect(ErRr(ErgonRules.MapXCenter, ErgonRules.MapXEnd), ErRr(ErgonRules.MapYStart, ErgonRules.MapYEnd));
            }

            if (ErPeriodic(d, e, pe, d.Start[6], 60, false, 8))
            {
                ErgonSpawnPillarDirect(ErRr(ErgonRules.MapXStart, ErgonRules.MapXCenter), ErRr(ErgonRules.MapYStart, ErgonRules.MapYEnd));
            }

            if (ErFrame(d, 14, e, pe))
            {
                ErgonKillKind(ErgonObjRules.Quake);
            }

            if (ErFrame(d, 16, e, pe))
            {
                for (int j = 0; j < ErgonObjRules.Cap; j++)
                {
                    if (ErgonObjKind(j) == ErgonObjRules.Pillar && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PExplosion)
                    {
                        ErgonPillarExplode(j);
                    }
                }
            }

            if (ErPeriodic(d, e, pe, d.Start[16], 60, true, 21))
            {
                int n = 0;

                for (int j = 0; j < ErgonObjRules.Cap; j++)
                {
                    n += ErgonObjKind(j) == ErgonObjRules.PillarDirect && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PExplosion ? 1 : 0;
                }

                if (n > 0)
                {
                    int pick = (int)(NextRandom() % (uint)n);

                    for (int j = 0; j < ErgonObjRules.Cap; j++)
                    {
                        if (ErgonObjKind(j) == ErgonObjRules.PillarDirect && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PExplosion && pick-- == 0)
                        {
                            ErgonDirectExplode(j);
                        }
                    }
                }
            }

            if (ErFrame(d, 23, e, pe))
            {
                for (int j = 0; j < ErgonObjRules.Cap; j++)
                {
                    if (ErgonObjKind(j) == ErgonObjRules.PillarDirect && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PExplosion)
                    {
                        ErgonDirectExplode(j);
                    }
                }
            }

            if (ErFrame(d, 25, e, pe))
            {
                ErgonMainTimerStart();
                ErgonExtendPillarTimer();
                ErgonChain(rest);
                return true;
            }

            return false;
        }

        // ---------------- HP 0: the original Last_PhaseShift -> phase 2 (100004080) ----------------
        // PROJECT RULE (stage 3): phase 2 is not built; the Victory stays. This is the hook a phase-2 port replaces (begin Last_PhaseShift
        //  8859 ms, then load map / monster 100004080).
        void ErgonPhaseOneDefeated()
        {
            ErgonAiVar[ErgonRules.VPhaseShift] = 1;
            ErgonCastCancel();
            Emit("ErgonPhaseShiftPending", Boss.Position, 100004080, -1);
        }

        // ---------------- tests / QA ----------------
        // tests: the DamagePlayer path of a hit that landed (emblemfinder_extreme T6 mark loss)
        public void ErgonTestPlayerDamaged(PlayerState p) => ErgonPlayerDamaged(p);

        public int ErgonObjCountKind(int kind)
        {
            int n = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                n += ErgonObjKind(i) == kind ? 1 : 0;
            }

            return n;
        }
    }
}
