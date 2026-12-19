#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v193 (user 2026-11-15: "선택 규칙이랑 스케줄러 구현 진행"): the prototype (Eldir phase 2, theprototype.mob) picks its normal attacks and
    // its main patterns by the source rule. Research/RAID-AI-ANALYSIS-20261114.md section 14; copies Research/prototype-ai-20261115/.
    //
    // Selection -- theprototype.mob: [think term] 500, [ai pattern lua ex] AI/Action_Hard.lua (no other Lua is named; action_normal.lua is
    // not referenced). Every 500 ms while a target is in the attack area (3000, 3000, 1000, 1000):
    //   if attack 89 (SwordDance_Pre) is not on cooltime -> 89;
    //   else bundle = math.random(0, 4), then 50 % each of  0: 6 | 13   1: 23 | 27   2: 32 | 37   3: 42 | 47   4: 52 | 68
    //   an attack on cooltime is NOT replaced: that think does nothing.
    // Cooltimes: the two numbers after each [attack action definition] entry = ([init cooltime], [cooltime]) -- engine-confirmed
    // Reading (not engine-confirmed): no prototype action has [RESTART COOLTIME], so the cooltime is taken to start with the attack
    //   (the same reading the Eldir phase-1 attacks without a RESTART use). v194: attacks 37 / 42 / 47 (Normal_Slash_0 / 1 / 2) are built
    //   (RaidSimulation.ProtoNormalSlash.cs) and run as the source groups; the other picks are still counted (ProtoNormalUnbuilt), their
    //   cooltime starts, and the boss stays idle -- so the rotation itself follows the source.
    //   v195: attack 27 (Dash_Attack_Pre) is built too (RaidSimulation.ProtoDashAttack.cs); the selection rule and probabilities are unchanged.
    //   v196: attack 32 (Spinning_Pre) is built too (RaidSimulation.ProtoSpinning.cs); the selection rule and probabilities are unchanged.
    //   v198: attack 68 (Crack_Field_Pre) is built too (RaidSimulation.ProtoCrackField.cs); the selection rule and probabilities are unchanged.
    //     Crack_Field has no parrying checker, so the QA forced parry ('68p') does nothing in it.
    //   v199: attack 6 (Dril_Drop_Pre) is built too (RaidSimulation.ProtoDrilDrop.cs); the selection rule and probabilities are unchanged.
    //     '6p' forces the parry at Dril_Drop_2's checker (CHECK FRAME 19 = 2860 ms) when Parrying_Attack == 1.
    //   v200: attack 13 (Laser_Surge_Pre) is built too (RaidSimulation.ProtoLaserSurge.cs); the selection rule and probabilities are unchanged.
    //     Laser_Surge has no parrying checker, so '13p' behaves as '13'.
    //   v201: attack 23 (Inifinity_Slash_Pre) is built too (RaidSimulation.ProtoInfinitySlash.cs); the selection rule and probabilities are
    //     unchanged. '23p' forces the parry at Inifinity_Slash_2's checker (CHECK FRAME 12 = 5080 ms) when Parrying_Attack == 1.
    //   v202: attack 52 (OverLoad_Pre) is built too (RaidSimulation.ProtoOverload.cs); the selection rule and probabilities are unchanged.
    //     '52' makes the think pick Overload when it is off cooltime; '52p' also forces the parry at Overload_2_End's checker (CHECK FRAME 8 =
    //     3520 ms) when Parrying_Attack == 1 (Parry_Enable 1 at End's start). The cast end (TARGET CASTING 12000 -> PROC T1) and the End
    //     request run in the proc framework (UpdateProtoOlProc, called from RaidSimulation.ProtoNormalSlash.cs).
    //   v203: attack 89 (SwordDance_Pre, the priority pick) is built too (RaidSimulation.ProtoSwordDance.cs); the selection rule and
    //     probabilities are unchanged. '89' makes the think pick it when off cooltime (it already is the first pick); '89p' also forces the
    //     perfect parry at each of its four checkers (_1_1 1300, _2_1 2150, _3_1 1120, _4 4620 ms; always created, no Parry_Enable), so three
    //     of them reach SwordDance_Groggy at _3_Parry f5.
    //   QA only (default OFF): PROJECT_DAWN_QA_PROTO_ATTACK=<n>[p] on the process that runs the simulation (the LOCAL SERVER ONLY,
    //   Run-Nabel4Trace.ps1 -ProtoAttack n [-ProtoParry]) makes a think pick attack n whenever n is off cooltime (otherwise the Lua pick as
    //   usual); a trailing 'p' also makes a player parry the violet hit at the source's parrying-checker moment (CHECK FRAME n start) of
    //   every built parry point when Parrying_Attack == 1 -- v197: Normal_Slash_0_1 / 1_1 / 2_1 (1970 / 1961 / 3940 ms), Dash_Attack_3 (7720),
    //   Spinning_3 (2530; was its first ring moment 2300) -- after that tick's pass, so the earlier hits of the data's order still happen
    //   (RaidSimulation.ProtoNormalSlash.cs ProtoQaForcedParry). The selection rule and probabilities are unchanged.
    //
    // Main patterns -- action/proc.act (normal difficulty):
    //   start: o:Main_Pattern_Num = rs(0,1). incomming.act turns PROC 5 (CHECK TIME o:Main_Pattern_Time 45000), 14 (parry cooltime),
    //   18 (kick time <= 60 s) and 19 (kick time <= 6 s) on.
    //   PROC 5 after 45 s -> PROC 6: as soon as the boss is idle (states -1 / 0 / 1) and a living player is in the map:
    //     Main_Pattern_Num 0 -> Frenzy group, 1 -> Tower_Calling group.
    //   the main's last action (frenzy_last_success / frenzy_last_fail_1 / tower_attack_last_2): Main_Pattern_Num =
    //     randomSelectExcept(0, 1 except the current) = the other one, PROC 5 on again (another 45 s). No count limit.
    //   PROC 18: remaining kick time <= 60 s turns PROC 5 / 6 off (no more mains). PROC 19: <= 6 s -> custom action 5 (Map_Out).
    // Not built yet (marked): Tower_Calling itself -- the existing Dawn mechanic with the same video caption stands in (kind 4 "보안 시스템
    //   구축"); its end counts as the main's last action (ProtoMainRunning 1).
    // v204 (2026-11-16): Frenzy (Main_Pattern_Num 0) is the source group now (RaidSimulation.ProtoFrenzy.cs, ProtoNs group 11): PROC 6 -> B7
    //   SET GROUP ACTION Frenzy 0 starts it directly (no Lua pick, no stand-in kind 3; ProtoMainRunning 2 while it runs). Main_Pattern_Num
    //   switches at f0 of Frenzy_Last_Success / Frenzy_Last_Fail_1 (Update_Num) and PROC 5 is re-armed at Success f11 (16340) / Fail_1 f8 (1840)
    //   (FRENZY-SPEC 3-5 / 3-6) -- not at once when the main ends.
    //   QA only (default OFF): PROJECT_DAWN_QA_PROTO_MAIN=0|1 on the process that runs the simulation (the LOCAL SERVER ONLY,
    //   Run-Nabel4Trace.ps1 -ProtoMain n) makes Init_Main pick that Main_Pattern_Num and shortens only the FIRST 45 s main wait to 5 s
    //   (ProtoQaMainFirstMs); every later main follows the data (the other one, 45 s). The selection rule and probabilities are unchanged.
    //   Map_Out (only the moment is kept, ProtoMapOutTick); the normal attacks other than 37 / 42 / 47.
    // v205 (2026-11-16): Tower_Calling (Main_Pattern_Num 1) is the source group now (RaidSimulation.ProtoTowerCalling.cs, ProtoNs group 12):
    //   PROC 6 -> B8 SET GROUP ACTION Tower_Calling 0 starts it directly (no Lua pick, no stand-in kind 4; ProtoMainRunning 3). Main_Pattern_Num
    //   switches at Tower_Attack_Last_2 f0 and PROC 5 is re-armed at Last_2 f45 (fail) / Last_Groggy f22 (TOWER-CALLING-SPEC 11-1). The stand-in
    //   mechanic code (BeginNabelNamedMechanic kind 4) stays for the other fixtures but is no longer scheduled in the prototype phase.
    //   PROC 19 now runs Map_Out (custom action 5) at kick time <= 6 s (ProtoTcMapOutBegin), whatever the boss does.
    //   QA only (default OFF): PROJECT_DAWN_QA_PROTO_MAIN=1p = "1" + the perfect parry forced at Tower_Attack_4's checker (4320 ms);
    //   PROJECT_DAWN_QA_PROTO_ATTACK=<n>p (any listed attack) also forces it (every built checker). (v194: the parry cooltime system,
    //   PROC 14-16, is built in RaidSimulation.ProtoNormalSlash.cs and armed here with the main timer.)
    public partial class RaidSimulation
    {
        public static readonly int[] ProtoNormalIds = { 89, 6, 13, 23, 27, 32, 37, 42, 47, 52, 68 };
        public static readonly int[] ProtoNormalInitMs = { 30000, 30000, 15000, 25000, 10000, 25000, 0, 0, 1000, 40000, 6000 };
        public static readonly int[] ProtoNormalCoolMs = { 150000, 60000, 50000, 60000, 80000, 80000, 25000, 25000, 25000, 80000, 30000 };
        public static readonly int[] ProtoNormalBundles = { 6, 13, 23, 27, 32, 37, 42, 47, 52, 68 };
        public const int ProtoSwordDance = 89, ProtoMainTimerTicks = 2700, ProtoKickStopSeconds = 60, ProtoMapOutSeconds = 6;
        public const int ProtoMainFrenzy = 0, ProtoMainTower = 1; // Main_Pattern_Num; the stand-in mechanic = BeginNabelNamedMechanic(this)
                                                                  // state (checkpointed)
        public int ProtoMain,
            ProtoMainReadyTick,
            ProtoMainArmed,
            ProtoAiPick = -1,
            ProtoMainRunning /* 1 the stand-in (no longer started since v205), 2 Frenzy (v204), 3 Tower_Calling (v205) */,
            ProtoMainStopTick = -1,
            ProtoMapOutTick = -1,
            ProtoMainStarts;
        public int[] ProtoNormalReady = new int[11], ProtoNormalStarts = new int[11];
        public int ProtoNormalThinks, ProtoNormalCooltimeWaits, ProtoNormalUnbuilt;

        bool ProtoAiActive => IsNabel
            && NabelStage == 1
            && NabelBossPhase == 2
            && !NabelCorridor
            && !NabelInCamp
            && Mode == EncounterMode.Fighting;
        public int ProtoAiScheduled => ProtoAiActive ? ProtoAiPick : -1;
        public bool ProtoNormalRunning => ProtoNsGroup >= 0; // v194: a Normal_Slash group is running (RaidSimulation.ProtoNormalSlash.cs); v195: Dash_Attack runs as group 3 of the same state; v196: Spinning as group 4; v198: Crack_Field as group 5; v199: Dril_Drop as group 6; v200: Laser_Surge as group 7; v201: Infinity_Slash as group 8; v202: Overload as group 9
        void ResetProtoAi()
        {
            ProtoMain = ProtoMainReadyTick = ProtoMainArmed = ProtoMainRunning = ProtoMainStarts = 0;
            ProtoAiPick = -1;
            ProtoMainStopTick = ProtoMapOutTick = -1;
            ProtoNormalReady = new int[11];
            ProtoNormalStarts = new int[11];
            ProtoNormalThinks = ProtoNormalCooltimeWaits = ProtoNormalUnbuilt = 0;
            ResetProtoNs();
        }

        void ArmProtoNormal()
        {
            for (int i = 0; i < ProtoNormalIds.Length; i++)
            {
                ProtoNormalReady[i] = TickIndex + MsTicks(ProtoNormalInitMs[i]);
            }
        } // [init cooltime]
          // the stand-in mechanic of the scheduled main started (called from BeginNabelNamedMechanic)
        void ProtoMainStarted()
        {
            if (!ProtoAiActive || ProtoAiPick < 0)
            {
                return;
            }

            ProtoAiPick = -1;
            ProtoMainRunning = 1;
            ProtoMainStarts++;
            Emit("ProtoMainStart", Boss.Position, ProtoMain, -1);
        }

        bool ProtoTargetInArea => Players.Any(p => p.Hp > 0
            && !p.Departed
            && p.RoomId == BossRoom); // isTargetAttackArea(3000, 3000, 1000, 1000): the whole room
        void UpdateProtoAi()
        {
            if (!ProtoAiActive)
            {
                return;
            }

            if (ProtoMainReadyTick == 0)
            { // the incoming is over (Init_Main at the proc's start, PROC 5 on by incomming.act)
                ProtoMain = (int)(NextRandom() % 2);
                ProtoMainReadyTick = TickIndex + (SourceFirstMainWait ? ProtoMainTimerTicks : NabelCalmTicks);
                ArmProtoNormal();
                ArmProtoNs(); // 2026-11-20 decision C: first PROC 5 wait = the calm (source 45 s afterwards); // v194 incomming.act also turns PROC 14 on
                if (ProtoQaMain >= 0)
                {
                    ProtoMain = ProtoQaMain;
                    ProtoMainReadyTick = TickIndex + MsTicks(ProtoQaMainFirstMs);
                } // v204 QA only (default OFF, see the header)
            }

            // the main's last action: Main_Pattern_Num -> the other one, PROC 5 on again unless PROC 18 stopped the mains
            if (ProtoMainRunning == 1 && NabelMechanicKind < 0 && !NabelMechanicVulnerable)
            { // the stand-in (Tower_Calling) only; v204 Frenzy switches / re-arms by itself (ProtoFzMainSwitch / ProtoFzRearm)
                ProtoMainRunning = 0;
                ProtoMain = 1 - ProtoMain;

                if (ProtoMainStopTick < 0)
                {
                    ProtoMainReadyTick = TickIndex + ProtoMainTimerTicks;
                }

                Emit("ProtoMainEnd", Boss.Position, ProtoMain, -1);
            }

            float left = TimeLimit - Elapsed;

            if (ProtoMainStopTick < 0 && left <= ProtoKickStopSeconds && left > 0)
            {
                ProtoMainStopTick = TickIndex;
                ProtoMainArmed = 0;

                if (ProtoMainRunning == 0)
                {
                    ProtoMainReadyTick = -1;
                }
            } // PROC 18
            if (ProtoMapOutTick < 0 && left <= ProtoMapOutSeconds && left > 0)
            {
                ProtoMapOutTick = TickIndex;
                Emit("ProtoMapOutPending", Boss.Position, 0, -1);
                ProtoTcMapOutBegin();
            } // PROC 19 -> B25 SET CUSTOM ACTION 5 (v205 Map_Out, RaidSimulation.ProtoTowerCalling.cs)
            bool busy = NabelMechanicKind >= 0 || NabelMechanicVulnerable || ProgramPattern >= 0 || PendingPattern >= 0;

            if (ProtoMainStopTick < 0 && ProtoMainReadyTick > 0 && TickIndex >= ProtoMainReadyTick)
            {
                ProtoMainReadyTick = -1;
                ProtoMainArmed = 1;
            } // PROC 5 -> 6
            if (ProtoMainArmed == 1)
            {
                // PROC 6: waits for the boss to be idle with a living player in the map; nothing else starts meanwhile
                if (busy || ProtoNormalRunning || Boss.StaggerTime > 0 || !ProtoTargetInArea)
                {
                    _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                    return;
                }

                ProtoMainArmed = 0;

                if (ProtoMain == ProtoMainFrenzy)
                {
                    ProtoMainRunning = 2;
                    ProtoMainStarts++;
                    Emit("ProtoMainStart", Boss.Position, ProtoMain, -1);
                    ProtoFzBegin();
                    _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                    return;
                } // v204 B7 SET GROUP ACTION Frenzy 0
                  // v205 B8 SET GROUP ACTION Tower_Calling 0 (the source group; replaces the stand-in kind 4 -- ProtoAiPick is no longer set)
                ProtoMainRunning = 3;
                ProtoMainStarts++;
                Emit("ProtoMainStart", Boss.Position, ProtoMain, -1);
                ProtoTcBegin();
                _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                return;
            }

            // between the mains: Action_Hard.lua (the generic stand-in picks no longer start in the prototype phase)
            if (ProtoAiPick < 0)
            {
                if (!busy && !ProtoNormalRunning && Boss.StaggerTime <= 0 && ProtoMainReadyTick != 0)
                {
                    ThinkProtoNormal();
                }

                _patternRemaining = Mathf.Max(_patternRemaining, 1f);
            }
        }
        // v196 QA switch, read once (like PROJECT_DAWN_QA_ELDIR_PARRY): "32" -> attack 32, "32p" -> also the forced parry (v197: every built group)
        public static readonly int ProtoQaAttack = ReadProtoQa(out ProtoQaParryRead);
        // v204 QA switch, read once: PROJECT_DAWN_QA_PROTO_MAIN=0|1 (server only, default OFF)
        public static int ProtoQaMain = ReadProtoQaMain();
        public const int ProtoQaMainFirstMs = 5000;

        static int ReadProtoQaMain()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_PROTO_MAIN");

                if (string.IsNullOrWhiteSpace(v))
                {
                    return -1;
                }

                v = v.Trim();

                if (v.EndsWith("p") || v.EndsWith("P"))
                {
                    v = v.Substring(0, v.Length - 1);
                }

                return int.TryParse(v, out int n) && (n == 0 || n == 1) ? n : -1;
            }
            catch
            {
                return -1;
            }
        }
        // v205 QA switch, read once: PROJECT_DAWN_QA_PROTO_MAIN=1p -> as "1", and the perfect parry is forced at Tower_Attack_4's checker moment
        //  (CHECK FRAME 13 = 4320 ms, ProtoQaForcedParry) every time _4 runs -> Tower_Attack_4_Parry (server only, default OFF). "0p" = "0".
        public static readonly bool ProtoQaMainParry = ReadProtoQaMainParry();

        static bool ReadProtoQaMainParry()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_PROTO_MAIN");

                if (string.IsNullOrWhiteSpace(v))
                {
                    return false;
                }

                v = v.Trim();
                return v == "1p" || v == "1P";
            }
            catch
            {
                return false;
            }
        }
        static bool ProtoQaParryRead;
        public static bool ProtoQaParry => ProtoQaParryRead;

        static int ReadProtoQa(out bool parry)
        {
            parry = false;

            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_PROTO_ATTACK");

                if (string.IsNullOrWhiteSpace(v))
                {
                    return -1;
                }

                v = v.Trim();

                if (v.EndsWith("p") || v.EndsWith("P"))
                {
                    parry = true;
                    v = v.Substring(0, v.Length - 1);
                }

                if (int.TryParse(v, out int n) && Array.IndexOf(ProtoNormalIds, n) >= 0)
                {
                    return n;
                }

                parry = false;
                return -1;
            }
            catch
            {
                parry = false;
                return -1;
            }
        }

        void ThinkProtoNormal()
        {
            if (TickIndex % EldirThinkTicks != 0)
            {
                return; // [think term] 500
            }

            if (!ProtoTargetInArea)
            {
                return;
            }

            ProtoNormalThinks++;
            int attack, qa = ProtoQaAttack >= 0 ? Array.IndexOf(ProtoNormalIds, ProtoQaAttack) : -1;

            if (qa >= 0 && TickIndex >= ProtoNormalReady[qa])
            {
                attack = ProtoQaAttack; // v196 QA only (default OFF, see the header)
            }
            else if (TickIndex >= ProtoNormalReady[0])
            {
                attack = ProtoSwordDance; // isSkillCooltime(89) == false -> setAction(89)
            }
            else
            {
                int bundle = (int)(NextRandom() % 5u);
                bool first = NextRandom() % 2u == 0;
                attack = ProtoNormalBundles[bundle * 2 + (first ? 0 : 1)];
            } // math.random(0, 4), getrandomIsPercent(50)
            int slot = Array.IndexOf(ProtoNormalIds, attack);

            if (TickIndex < ProtoNormalReady[slot])
            {
                ProtoNormalCooltimeWaits++;
                return;
            } // on cooltime: that think does nothing
            ProtoNormalStarts[slot]++;
            ProtoNormalReady[slot] = TickIndex + MsTicks(ProtoNormalCoolMs[slot]); // reading: the cooltime starts with the attack (no [RESTART COOLTIME])
            if (attack == 37 || attack == 42 || attack == 47)
            {
                ProtoNsBegin((attack - 37) / 5);
                return;
            } // v194 Normal_Slash_0 / 1 / 2: Pre -> the group
            if (attack == 27)
            {
                ProtoDaBegin();
                return;
            } // v195 Dash_Attack_Pre -> the Dash_Attack group (RaidSimulation.ProtoDashAttack.cs)
            if (attack == 32)
            {
                ProtoSpBegin();
                return;
            } // v196 Spinning_Pre -> the Spinning group (RaidSimulation.ProtoSpinning.cs)
            if (attack == 68)
            {
                ProtoCfBegin();
                return;
            } // v198 Crack_Field_Pre -> the Crack_Field group (RaidSimulation.ProtoCrackField.cs)
            if (attack == 6)
            {
                ProtoDdBegin();
                return;
            } // v199 Dril_Drop_Pre -> the Dril_Drop group (RaidSimulation.ProtoDrilDrop.cs)
            if (attack == 13)
            {
                ProtoLsBegin();
                return;
            } // v200 Laser_Surge_Pre -> the Laser_Surge group (RaidSimulation.ProtoLaserSurge.cs)
            if (attack == 23)
            {
                ProtoIsBegin();
                return;
            } // v201 Inifinity_Slash_Pre -> the Infinity_Slash group (RaidSimulation.ProtoInfinitySlash.cs)
            if (attack == 52)
            {
                ProtoOlBegin();
                return;
            } // v202 OverLoad_Pre -> the Overload group (RaidSimulation.ProtoOverload.cs)
            if (attack == 89)
            {
                ProtoSdBegin();
                return;
            } // v203 SwordDance_Pre -> the Sword_Dance group (RaidSimulation.ProtoSwordDance.cs)
            ProtoNormalUnbuilt++;
            Emit("ProtoNormalUnbuilt", Boss.Position, attack, -1); // the other attacks are not built yet
        }
    }
}
