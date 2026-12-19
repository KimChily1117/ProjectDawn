#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v134 (user 2026-11-11: "엘디르 스케줄러부터"): Eldir phase 1 picks its main patterns by the source rule.
    // Source: contents/2025/artificialgodraid/monster/named/engravedeldirh/action/proc.act (normal difficulty), attack_7_terminal_pulse_1,
    // attack_8_scan_survival_1 / _4, groggy.act, stack_groggy.act (dump: Research/eldir-ai-20261111/eldir-actions-dump.txt).
    //   * start: Eldirh_Main_Count = 0, Eldirh_Main = rr(0,1); the incoming's Normal_Start turns PROC 1 (build drones) and PROC 2 on.
    //   * PROC 2: CHECK TIME EX 45000 (ABSOLUTE) while Main_Count < 2 -> trigger 3: as soon as Eldir is idle (states -1/-2/0, not
    //     recovering from a neutralize) -> trigger 4: Main 1 -> Scan_Survival 0, Main 0 -> T_Pulse 0.
    //   * the main's first action counts it: Scan_Survival_1 Main_Count + 1, Main = 0; T_Pulse_1 Main_Count + 1, Main = 1.
    //   * when a main ends -- Stack_Groggy / groggy (T_Pulse success) 100 ms before Pattern_Groggy_Time, or the failed Scan's SuperGun f23 --
    //     PROC 2 is reset and on again if Main_Count < 2 (another 45 s), else off: at most two mains (Only_Twice).
    //   * Get_Out: remaining phase-1 time <= 6 s -> Warp_Cannon (not built yet: the moment is only marked, EldirGetOutTick).
    // Between mains the boss keeps the existing Dawn patterns (0 / 1, alternating) as stand-ins until the source normal attacks
    // (Action.lua / cooldown table) and Build_Up are rebuilt; Scan_Survival (3) only comes from this schedule.
    // Not built yet (marked): T_Pulse -- when its turn comes only T_Pulse_1's bookkeeping runs (Main_Count + 1, Main = 1) and the next
    // 45 s timer starts; PROC 1 build drones (the structure system is the next step).
    public partial class RaidSimulation
    {
        public const int EldirMainTimerTicks = 2700, EldirGetOutSeconds = 6;
        public const int EldirScanPattern = 3; // NabelPatternRules: Eldir's pattern 3 = Scan_Survival (RaidSimulation.EldirNumbers.cs)
        public int EldirMain,
            EldirMainCount,
            EldirMainReadyTick,
            EldirMainArmed,
            EldirMainRearmTick = -1,
            EldirAiPick = -1,
            EldirGetOutTick = -1,
            EldirTPulseSkips;

        bool EldirAiActive => IsNabel
            && NabelStage == 1
            && NabelBossPhase == 1
            && !NabelCorridor
            && !NabelInCamp
            && Mode == EncounterMode.Fighting;

        public int EldirAiScheduled => EldirAiActive
            ? EldirAiPick
            : ProtoAiScheduled; // v193: in Eldir phase 2 the prototype's scheduled main (ctx.eldir_pick)
                                // The value Select() / the host's Lua receive as the scheduled pattern (Anima phase 1 or Eldir phase 1).
        public int NabelAiScheduled => AnimaAiScheduled >= 0 ? AnimaAiScheduled : EldirAiScheduled;

        void ResetEldirAi()
        {
            EldirMain = EldirMainCount = EldirMainReadyTick = EldirMainArmed = 0;
            EldirMainRearmTick = -1;
            EldirAiPick = -1;
            EldirGetOutTick = -1;
            EldirTPulseSkips = 0;
            EldirBuildTick = -1;
            EldirDroneCall = EldirDataGauge = EldirSecLevel = EldirStructureSkips = 0;
            EldirNextId = 10000;
            EldirObjects.Clear();
            ResetEldirNormal();
            ResetProtoAi();
        } // v193 the prototype's AI (RaidSimulation.ProtoAi.cs) // v135 PROC 1 / Pulse_Stack_Gauge / Sec_Level
          // Scan_Survival_1: Main_Count + 1, Main = 0 (called when the mechanic starts).
        void EldirScanStarted()
        {
            if (!EldirAiActive)
            {
                return;
            }

            EldirMainCount++;
            EldirMain = 0;
            EldirAiPick = -1;
            EldirMainArmed = 0;
            EldirMainReadyTick = -1;
        }

        // a main ended: PROC 2 RESET + ON if Main_Count < 2 (at tick 'at'), else off
        void EldirMainEnded(int at)
        {
            if (IsNabel && NabelStage == 1 && NabelBossPhase == 1)
            {
                EldirMainRearmTick = at;
            }
        }

        void UpdateEldirAi()
        {
            if (!EldirAiActive)
            {
                return;
            }

            if (EldirMainReadyTick == 0)
            { // the incoming is over: Eldirh_Main = rr(0,1), PROC 2 on
                EldirMain = (int)(NextRandom() % 2);
                EldirMainCount = 0;
                EldirMainReadyTick = TickIndex + (SourceFirstMainWait
                    ? EldirMainTimerTicks
                    : NabelCalmTicks); // 2026-11-20 decision C: first main wait = the calm (source 45 s afterwards)
                ArmEldirNormal(); // v183 [init cooltime]
            }

            if (EldirMainRearmTick >= 0 && TickIndex >= EldirMainRearmTick)
            {
                EldirMainRearmTick = -1;
                EldirMainReadyTick = EldirMainCount < 2 ? TickIndex + EldirMainTimerTicks : -1;
            }

            // Get_Out: 6 s or less of the phase left (Warp_Cannon is not built: the moment is kept for it)
            if (EldirGetOutTick < 0 && TimeLimit - Elapsed <= EldirGetOutSeconds && TimeLimit - Elapsed > 0)
            {
                EldirGetOutTick = TickIndex;
            }

            bool busy = NabelMechanicKind >= 0 || NabelMechanicVulnerable || ProgramPattern >= 0 || PendingPattern >= 0;

            if (EldirMainReadyTick > 0 && TickIndex >= EldirMainReadyTick && EldirMainCount < 2)
            {
                EldirMainReadyTick = -1;
                EldirMainArmed = 1;
            } // trigger 2 -> 3
            if (EldirMainArmed == 1)
            {
                // trigger 3: waits for the boss to be idle; no stand-in pattern starts meanwhile
                if (busy || EldirNormalRunning || Boss.StaggerTime > 0)
                {
                    _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                    return;
                } // v184: a running normal attack is not idle either (proc.act trigger 3: states -1 / -2 / 0)
                EldirMainArmed = 0;

                if (EldirMain == 1)
                {
                    EldirAiPick = EldirScanPattern;
                    _patternRemaining = 0f;
                    return;
                } // trigger 4 -> Scan_Survival 0
                  // Main 0 -> T_Pulse 0: not built yet -- T_Pulse_1's bookkeeping only, then PROC 2 again (marked)
                EldirMainCount++;
                EldirMain = 1;
                EldirTPulseSkips++;
                Emit("EldirTPulsePending", Boss.Position, EldirMainCount, -1);
                EldirMainReadyTick = EldirMainCount < 2 ? TickIndex + EldirMainTimerTicks : -1;
            }

            // v183: between the mains the source's own normal attacks (Ai/Action.lua, RaidSimulation.EldirNormal.cs) -- the stand-in patterns
            //  0 / 1 no longer start in Eldir phase 1 (the pattern gap is held, like Anima phase 1's scheduler does)
            if (EldirAiPick < 0)
            {
                if (!busy && !EldirNormalRunning && Boss.StaggerTime <= 0 && EldirMainArmed == 0 && EldirMainReadyTick != 0)
                {
                    ThinkEldirNormal();
                }

                _patternRemaining = Mathf.Max(_patternRemaining, 1f);
            }
        }
    }
}
