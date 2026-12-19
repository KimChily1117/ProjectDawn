using System;
using System.Globalization;
using ProjectDawn.Combat;
using R = DnfRaidDemo.ErgonRules;
using M = DnfRaidDemo.ErgonP2Rules;
using E = DnfRaidDemo.ErgonP3Rules;

namespace DnfRaidDemo
{
    // Shared by the console runner and the offline Unity replay. The only
    // scripted changes happen before the first player input, to select a case.
    internal static class ErgonClearTrial
    {
        public const int MaxTicks = 60 * 125;
        public static RaidSimulation Start(int phase, string kind, int slot, bool prepareEx = false)
        {
            if (Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_HPFLOOR") == "1" ||
                Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_P2SOLVE") == "1" ||
                Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_NOENERGY") == "1" ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_START")))
                throw new InvalidOperationException("Clear inherited QA overrides before testing.");
            var s = new RaidSimulation(1) { ContentId = RaidCatalog.Ergon, IntroEnabled = false, PcLoadout = true, AutoBuffs = true };
            s.Start();
            s.ConfigureJobs(new[] { CharacterJob.Berserker });
            var empty = Array.Empty<PlayerCommand>();
            s.Tick(RaidSimulation.FixedStep, empty);
            if (phase > 1)
            {
                s.ForceErgonPhaseShift();
                for (int i = 0; i < 1800 && (s.ErgonShifting || !s.ErgonPhase2 || !s.ErgonIdle || s.ErgonFlowMs < 0); i++)
                    s.Tick(RaidSimulation.FixedStep, empty);
                if (!s.ErgonPhase2 || !s.ErgonIdle) throw new InvalidOperationException("P2 entry");
            }
            var q = s.ErgonP2Var;
            if (phase == 1)
            {
                s.ErgonAiVar[R.VProcOn] &= ~(R.T3 | R.T6 | R.T7 | R.T10);
                if (!s.ForceErgonAttack(slot)) throw new InvalidOperationException("Unknown phase 1 slot");
            }
            else if (phase == 2)
            {
                s.ForceErgonP2Cur(slot >= 17 ? 1 : 0);
                if (kind == "middle")
                {
                    q[slot < 20 ? M.PMoonMid : M.PSunMid] = slot;
                    q[M.PPhaseTimer] = s.TickIndex - 600;
                }
                else if (kind == "main")
                {
                    q[M.PProcOn] &= ~(M.B8 | M.B10);
                    s.ForceErgonP2Main(slot);
                }
                else if (kind == "giant") s.ForceErgonGiant(slot == 1);
                else s.ForceErgonP2Attack(slot);
            }
            else
            {
                s.ForceErgonP3Battle();
                // Keep stack, sphere, void and EX judges live. Only the next
                // random normal attack must not replace the final Stay tick.
                s.ErgonP2Var[E.PThink] = s.TickIndex + MaxTicks + 1;
                if (prepareEx)
                {
                    // Seed only the selection. The usual Pre action publishes PNext and starts the EX.
                    if (kind!="ex" || slot<0 || slot>E.ExSlotLast-E.ExSlotFirst)
                        throw new ArgumentException("Invalid pre-cast");
                    q[E.PSave0 + q[E.PSaved]]=slot+E.ExSlotFirst;
                    q[E.PExGauge]=E.ExGaugeMax;
                    q[E.PProc]=E.ProcT5;
                }
                else if (kind == "ex") s.ForceErgonP3Ex(slot + 13);
                else s.ForceErgonP3Slot(slot);
            }
            if (s.ErgonPhaseNow != phase || s.PracticeInvulnerable || s.ErgonAiHold ||
                s.ErgonP2EnergyHold || s.Players[0].Hp <= 0 || s.Mode != EncounterMode.Fighting)
                throw new InvalidOperationException("Invalid clear test initial state");
            return s;
        }

        // 0..8 are the eight directions plus idle. Upper bits are single
        // press edges, never continuous jump or dash requests.
        public static PlayerCommand Input(int code)
        {
            int d = code & 15;
            if (d > 8 || code < 0 || code > 47) throw new ArgumentOutOfRangeException(nameof(code));
            return new PlayerCommand { PlayerId = 0, Move = new RaidVector(d % 3 - 1, d / 3 - 1),
                Run = d % 3 != 1, Jump = (code & 16) != 0, Dash = (code & 32) != 0 };
        }

        public static string Sample(RaidSimulation s, int code)
        {
            var p = s.Players[0];
            var xy = RaidSimulation.ErgonPx(p.Position);
            return FormattableString.Invariant($"{code},{s.TickIndex},{s.ErgonAction},{p.Hp:F3},{xy.x:F2},{xy.y:F2},{s.ErgonP3ExGauge},{s.ErgonP2Var[E.PJudgeLast]},{s.ErgonRewardTicks(p.Id)},{s.ErgonObjLiveCount()}");
        }
    }
}
