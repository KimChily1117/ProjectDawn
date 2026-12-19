#nullable disable
using System;
using System.Globalization;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v214q QA only (default OFF): fast 4-client verification runs (user 2026-11-19 "QA 방안도 물색해보자. 너무 테스트가 오래 걸리긴해").
    // Switches: environment variables of the process that runs the simulation, read once. They are meant for the LOCAL SERVER ONLY
    //  (Tools/Research/Run-Nabel4Trace.ps1 -QaStart / -QaHpScale): clients do not set them, so everything below reaches them through
    //  confirmed state exactly like a normal board travel / gate entry / phase change would.
    //
    // PROJECT_DAWN_QA_START=<stage>:<phase>   stage 0 Anima, 1 Eldir (phase 2 = the prototype), 2 Nabel; phase 1 or 2.
    //  The live Nabel raid (NabelEntryCorridor) skips the camp walk, the board choice, the field mobs and the earlier bosses: on the first
    //  simulated tick it runs the same entry the party would run by hand --
    //   1. the boss battlefields of the earlier stages count as cleared (Nabel's own battlefield opens only after Anima and Eldir);
    //   2. NabelTravel(field)        the board travel from the base camp to that boss's battlefield (its cell is taken as already emptied);
    //   3. UpdateNabelCorridor()     the empty room opens the gate (NabelGateOpen), exactly as after the last mob;
    //   4. NabelEnterGate(player)    the gate confirm -> EnterNextNabelEncounter: boss room, HP from the real tables, AI reset, entry lock;
    //   5. phase 2 only: the boss HP is 0 when the entry lock ends, so the ordinary BeginNabelPhaseTransition runs the real transition
    //      (last.act / incoming cinematics, NabelPhaseReady, map change, phase-2 HP, the Anima-phase-2 / prototype schedulers).
    //  Time to the target: entry lock (3 s; Nabel phase 1 3.93 s) [+ the phase transition: Anima 8 s, Eldir->prototype 16.35 s, Nabel 11.05 s].
    // PROJECT_DAWN_QA_START=2:3   (2026-12-07) 12-player original 꿈의 간섭 mode only: Nabel's first form is counted as already killed by this
    //  party (its own share ppm of monster 4 = full) before the gate confirm, so the entry runs nabel_2phase incoming_second.act
    //  (RaidSimulation.NabelIncomingSecond.cs). One to four players: QaStartFailed (no shared HP there).
    // PROJECT_DAWN_QA_START=1:3   (2026-12-07, same mode only) Eldir's room counts as joined with 꿈의 간섭 (NabelShare[19] = the field) and
    //  the boss HP is 0 at the end of the entry lock (as 1:2): the transition is the short Incomming_Repeat (Prototype_Msg_1 at its frame 3).
    // PROJECT_DAWN_QA_START=4:2   (2026-12-12) 깨어난 숲 (극) only: the phase-1 boss HP is 0 on the first tick, so the real Last_PhaseShift
    //  (8.78 s) runs into phase 2 (RaidSimulation.ErgonP2.cs ApplyErgonQaStart). Other x:y with x = 4 are off.
    // PROJECT_DAWN_QA_BOSS_HP_SCALE=<float>   (0 < x <= 100) multiplies the boss max HP at every HP set point (entry, ConfigureJobs, each
    //  form); everything that follows the boss max HP (prototype towers ...) follows it. Unset / invalid = 1.
    // Without the variables nothing here runs (NabelContentTests: QaStartChecks).
    public partial class RaidSimulation
    {
        public static int QaStartStage = ReadQaStart(out QaStartPhaseRead), QaStartPhase = QaStartPhaseRead;
        static int QaStartPhaseRead;
        public static float QaBossHpScale = ReadQaBossHpScale();

        // "<stage>:<phase>" -> stage (0..2) and phase (1..2); anything else -> -1 (off)
        public static int ParseQaStart(string v, out int phase)
        {
            phase = -1;

            if (string.IsNullOrWhiteSpace(v))
            {
                return -1;
            }

            var parts = v.Trim().Split(':');

            if (parts.Length != 2)
            {
                return -1;
            }

            if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int stage)
                || !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int p))
            {
                return -1;
            }

            if (stage == ProjectDawn.Combat.RaidCatalog.Ergon && (p == 2 || p == 3))
            {
                phase = p;
                return stage; // 2026-12-12 "4:2" = 은자 에르곤 phase 2 through the real Last_PhaseShift (RaidSimulation.ErgonP2.cs ApplyErgonQaStart)
            }

            if (stage < 0 || stage > 2 || p < 1 || p > (stage == 0 ? 2 : 3))
            {
                return -1; // 2026-12-07 "2:3" = Nabel's second form through incoming_second, "1:3" = the prototype through Incomming_Repeat (12p share only)
            }

            phase = p;
            return stage;
        }

        static int ReadQaStart(out int phase)
        {
            phase = -1;

            try
            {
                return ParseQaStart(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_START"), out phase);
            }
            catch
            {
                phase = -1;
                return -1;
            }
        }

        public static float ParseQaBossHpScale(string v)
        {
            if (string.IsNullOrWhiteSpace(v))
            {
                return 1f;
            }

            return float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f)
                && f > 0f
                && f <= 100f
                && !float.IsNaN(f)
                ? f
                : 1f;
        }

        static float ReadQaBossHpScale()
        {
            try
            {
                return ParseQaBossHpScale(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_BOSS_HP_SCALE"));
            }
            catch
            {
                return 1f;
            }
        }

        // Called once per Step right after TickIndex++ (before the transition locks). Runs only on the first tick of the live Nabel raid, from
        //  the base camp; no extra state: a checkpoint restored to tick 0 replays it the same way.
        void ApplyNabelQaStart()
        {
            if (QaStartStage < 0 || QaStartStage > 2 /* 2026-12-12 4 = Ergon (RaidSimulation.ErgonP2.cs) */ || TickIndex != 1 || !IsNabel || !NabelEntryCorridor || !NabelInCamp || Mode != EncounterMode.Fighting)
            {
                return;
            }

            if (QaStartPhase == 3 && NabelShareOn && InterfereOwnerParty != 0)
            {
                return; // 2026-12-07 x:3 -- alliance party 0 only (Run-Nabel4Trace -RealSeats: the real seat's party); original mode lets one party hold a boss field, the others would be refused at the gate
            }

            int stage = QaStartStage, phase = QaStartPhase == 2 ? 2 : 1, field = NabelBossField(stage);

            for (int s = 0; s < stage; s++)
            {
                NabelFieldClearedMask |= 1 << NabelBossField(s);
            }

            NabelCellClearedMask |= 1L << NabelCellOfField(field);

            if (!NabelTravel(field))
            {
                Emit("QaStartFailed", Vector2.zero, stage, -1);
                return;
            }

            UpdateNabelCorridor();
            var p = Players.FirstOrDefault(q => q.Hp > 0 && !q.Departed && NabelNearGate(q));

            if (QaStartPhase == 3)
            { // 2026-12-07 incoming_second QA: Nabel's first form counts as killed by this party before (12p original mode only)
                if (!NabelShareOn)
                {
                    Emit("QaStartFailed", Vector2.zero, stage, -1);
                    return;
                }

                if (stage == 2)
                {
                    NabelShare[13 + NabelShareMonster(2, 1)] = AlliancePpm;
                }
                else
                {
                    phase = 2;
                }
            }

            if (p == null || !NabelEnterGate(p.Id))
            {
                if (QaStartPhase == 3 && stage == 2 && NabelShareOn)
                {
                    NabelShare[13 + NabelShareMonster(2, 1)] = 0;
                }

                Emit("QaStartFailed", Vector2.zero, stage, -1);
                return;
            }

            if (QaStartPhase == 3 && stage == 1)
            {
                NabelShare[NabelShareJoined] = field + 1; // 1:3 -- after the gate (the joined field's gate only opens to the interfere confirm): the room counts as entered with 꿈의 간섭 (NabelEnteredWithInterfere), Eldir's death runs Incomming_Repeat
            }

            if (phase == 2)
            {
                Boss.Hp = 0; // BeginNabelPhaseTransition (StepNabelBossPhase) starts the real transition when the entry lock ends
            }
        }
    }
}
