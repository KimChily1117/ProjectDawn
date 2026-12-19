#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // Dawn reconstruction: original named-monster motifs, explicitly authored timings/geometry.
    public static class NabelPatternRules
    {
        public static int Select(uint roll, int stage, int previous, int ordinal, int phase = 1, int scheduled = -1)
        {
            // v121: Anima phase 1 -- the pattern is the one the source selection rule scheduled (RaidSimulation.UpdateAnimaAi);
            //  the host's Lua receives the same value as ctx.anima_pick. Mirrored by Lua/nabel_patterns.lua.
            // v211: Anima phase 2 the same way -- proc.act's SET GROUP ACTION picked a built group (RaidSimulation.UpdateAnima2Ai: 0 Cube_Defense,
            //  1 Find_Cube, 2 Cube_Big_Survive). The v66 pool / v68 first-pick rule below stays only as the unscheduled fallback, which the live raid
            //  no longer reaches in Anima phase 2 (the scheduler keeps the pattern clock from running out without a pick).
            if (stage == 0 && scheduled >= 0 && scheduled <= 2)
            {
                return scheduled;
            }

            // v134: Eldir phase 1 -- the main (3 = Scan_Survival) only when proc.act scheduled it (RaidSimulation.UpdateEldirAi); in between
            //  the Dawn stand-ins 0 / 1 alternate until the source normal attacks are rebuilt. Mirrored by Lua/nabel_patterns.lua (ctx.eldir_pick).
            if (stage == 1 && phase == 1)
            {
                if (scheduled == 3)
                {
                    return 3;
                }

                return previous == 0 ? 1 : previous == 1 ? 0 : (roll % 2 == 0 ? 0 : 1);
            }

            // v193: the prototype -- the main proc.act scheduled (0 = Frenzy, 1 = Tower_Calling; RaidSimulation.UpdateProtoAi). Mirrored by
            //  Lua/nabel_patterns.lua (ctx.eldir_pick).
            if (stage == 1 && phase == 2 && scheduled >= 0 && scheduled <= 1)
            {
                return scheduled;
            }

            // v109: Nabel phase 1 plays its two source normal patterns in turn (0 = attack_28 spears, 5 = attack_36 grid);
            //  proc.act SELECT_NORMAL_PATTERN draws with randomSelectExcept(old index). Mirrored by Lua/nabel_patterns.lua.
            if (stage == 2 && phase == 1)
            {
                return previous == 0 ? 5 : previous == 5 ? 0 : (roll % 2 == 0 ? 0 : 5);
            }

            var pool = Pool(stage, phase);

            // v68 (user): Anima phase 2's first pick after the opener is always the fan pattern (cube_defense, 0).
            if (stage == 0 && phase == 2 && ordinal == 0)
            {
                return 0;
            }

            // v66 (user): random pick, never the same pattern twice in a row. Mirrored exactly by Lua/nabel_patterns.lua.
            int index = (int)(roll % 3);

            if (pool[index] == previous)
            {
                index = (index + 1 + (int)((roll / 3) % 2)) % 3;
            }

            return pool[index];
        }

        public static int[] Pool(int stage, int phase)
        {
            int[][] pools = { new[] { 0, 1, 2 }, new[] { 3, 0, 1 }, new[] { 4, 5, 2 } };
            var pool = phase == 2 && stage < 2 ? new[] { 0, 1, 2 } : pools[Math.Max(0, Math.Min(2, stage))];

            // The normal-raid guide places the clash in Nabel's second form only.
            if (stage == 2 && phase == 1)
            {
                pool = new[] { 0, 5, 2 };
            }

            return pool;
        }

        public static string Program(
            int pattern,
            int ordinal,
            int count,
            int stage,
            int phase = 1) => "0,0," + (ordinal % count) + ";" + (5 + stage + (phase - 1) * 3) + ",36," + (ordinal % count);

        public static bool Valid(string text, int pattern, int ordinal, int count, int stage, int phase = 1) => pattern >= 0
            && pattern <= 5
            && ordinal >= 0
            && count >= 1
            && count <= 4
            && stage >= 0
            && stage <= 2
            && phase >= 1
            && phase <= 2
            && text == Program(pattern, ordinal, count, stage, phase);

        public static string Name(int stage) => Name(stage, 1);

        public static string Name(int stage, int phase) => stage == 0
            ? (phase == 2 ? "오만의 악 아니마" : "인공신 아니마")
            : stage == 1 ? (phase == 2 ? "선각자 엘디르" : "연구소장 엘디르") : (phase == 2 ? "무지의 악 나벨" : "만들어진 신 나벨");
    }

    public partial class RaidSimulation
    {
        // User pacing (v66): no named pattern in the first 30 s of an encounter/phase, 30 s between patterns (after the
        // groggy on a solve), random pick from the pool; a solve grants a 25 s groggy.
        public const float NabelPatternGap = 30f, AnimaOpenerFollowGap = 45f;
        // 2026-11-20 USER DECISION C ("평온 구간 줄여 패턴 보이게"; project tempo rule, supersedes the v66 30 s opening calm): since
        //  NabelPlaytimeScale .27 a form lasts ~21-37 s (BalanceTests full-run with the server's pattern approval, Logs/solo-buff/), so the calm
        //  from a form's start to its first main pattern is 10 s -- the first main starts at ~10.5 s, inside even the shortest measured form.
        //  The same 10 s replaces the FIRST wait of the source-scheduled mains (Anima phase-1 high timer 45 s, Eldir main timer 45 s, the
        //  prototype's PROC 5 45 s); every later wait keeps the source timer, and the 30 s gap between later patterns stays.
        public const float NabelCalmSeconds = 10f;
        public const int NabelCalmTicks = 600;
        public bool SourceFirstMainWait; // tests / offline review only (live: always false; checkpointed so test replays stay exact): the source's first waits (45 s) to exercise the source schedulers
        public const int NabelGroggyTicks = 1500;
        public int AnimaScreenOpenerTick = -1;
        public int ContentId = 1, NabelStage, NabelTransitionUntil;
        // Dawn cinematic schedule: recovered scene frames plus fade, not an original damage rule.
        public const int NabelPhaseTransitionTicks = 663; // v73: source last.act (6.85 s to black + 1 s hold) + incoming.act landing (3.2 s)
                                                          // Kept wire name: subphase of whichever named encounter is active.
                                                          // v113 Eldir -> prototype: last.act until GO_PHASE_2 (7.83 s) + black FLASH SCREEN in 300 / hold 1300 ms (MOVE MAP) =
                                                          //  9.43 s, then theprototype incomming.act until its frame 30 (6922 ms: cinema scope end, keys released) = 16.35 s.
        public const float NabelEldirIncomingStartSeconds = 9.43f;
        public const int NabelEldirPhaseTicks = 981;
        // 2026-12-07 12p 꿈의 간섭 short entry: theprototype proc.act First_IncomeCheck = isMyPartyDungeonEnterWithInterfere() -> behavior 16 =
        //  SET CUSTOM ACTION 4 = Incomming_Repeat.act (ComeIn_Repeat.ani 1100/600/400/800/100 ms; frame 3 = 2100 ms: CINEMA SCOPE END + keys
        //  released) instead of behavior 0 = Incomming.act (frame 30 = 6922 ms). 9.43 s + 2.1 s = 11.53 s (Research/nabel-interfere-gate-20261207).
        public const float NabelEldirRepeatKeysSeconds = 2.1f;
        public const int NabelEldirRepeatPhaseTicks = 692;

        public int NabelPhaseDurationTicks => NabelStage == 2
            ? NabelPhaseTransitionTicks
            : NabelStage == 1 ? (NabelEnteredWithInterfere ? NabelEldirRepeatPhaseTicks : NabelEldirPhaseTicks) : 480;
        public int NabelBossPhase = 1, NabelPhaseTransitionStartTick = -1, NabelPhaseTransitionUntil;
        public bool IsNabel => ContentId == 2;
        public bool NabelTransition => IsNabel && TickIndex < NabelTransitionUntil;
        public bool NabelPhaseTransitionActive => IsNabel && NabelPhaseTransitionStartTick >= 0 && TickIndex < NabelPhaseTransitionUntil;

        void ResetNabel()
        {
            ResetNabelElementCycle();
            ClearNabelMechanic();
            NabelCorridor = false;
            NabelBossRoomCleared = false;
            NabelCorridorClearTick = -1;
            NabelFieldClearedMask = NabelRaidDamageStacks = NabelBossWeakenStacks = 0;
            NabelRetreatCount = NabelRetreatLockUntil = 0;
            ResetAnimaAi();
            ResetEldirAi();
            NabelNeutralizeCount = 0;
            NabelLocation = NabelBossField(0);
            NabelCellClearedMask = 0;
            NabelDungeonStep = NabelCellOfField(NabelLocation);
            NabelStage = 0;
            NabelTransitionUntil = 0;
            NabelBossPhase = 1;
            NabelPhaseTransitionStartTick = -1;
            NabelPhaseTransitionUntil = 0;
            ResetRaidBuffs(); // 2026-11-20
            if (!IsNabel)
            {
                return;
            }

            RoomsEnabled = false;
            IntroEnabled = false;
            TimeLimit = 1200;
            _patternRemaining = NabelCalmSeconds;
            AnimaScreenOpenerTick = -1;
            Boss.Hp = Boss.MaxHp = NabelStageHp();
            Boss.Position = new Vector2(3, 0);
            PlaceAnimaRoom(); // v128 source map 100012613
            foreach (var p in Players)
            {
                p.Guard = new NabelGuardState();
            }

            if (NabelEntryCorridor)
            {
                BeginNabelCamp(); // v71: the live raid opens in the base camp; the board picks battlefields
            }
        }

        // v207 (user 2026-11-19 "단계당 약 2분", solo only without a buffer): every form ~120 s of pure damage of the entry size's reference party
        //  (RaidBalance.NabelFormHp: solo Berserker / (N-1) Berserkers + Muse); the weaken stacks stay.
        //  v209 (user 2026-11-19 "버퍼없이 들어가면 솔플만 가능. (1인 비율로 조장)" -> "HP를 인원 × 1인 HP로"): a roster without a buffer
        //  gets N x the 1-player form HP (RaidBalance.NabelFormHp(n, hasBuffer)); with a buffer the table stays.
        long NabelStageHp() => RaidHp.FromTable(RaidBalance.NabelFormHp(BattlePartySize, PartyHasBuffer) * Mathf.Max(
            .5f,
            1f - .05f * NabelBossWeakenStacks) * QaBossHpScale); // 2026-12-11 integer HP: the float product, rounded once // v214q QaBossHpScale: QA only, 1 unless PROJECT_DAWN_QA_BOSS_HP_SCALE
        bool StepNabelTransition()
        {
            if (!NabelTransition)
            {
                return false;
            }

            Elapsed += FixedStep;

            foreach (var p in Players)
            {
                p.Guard.ActiveUntil = 0;
                p.AttackTime = 0;
                CancelPlayerAction(p);
            }

            if (TickIndex == NabelTransitionUntil - 1)
            {
                Emit("NabelEncounter", Boss.Position, NabelStage, -1);
            }

            return true;
        }

        bool AdvanceNabelEncounter()
        {
            if (!IsNabel || NabelStage >= 2 || NabelBossPhase != 2 || NabelPhaseTransitionActive)
            {
                return false;
            }

            if (!NabelCorridor)
            {
                BeginNabelBossRoomCleared(); // v70: the cleared boss room opens its door toward the next mob room
            }

            return true;
        }

        void EnterNextNabelEncounter(Vector2 came = default)
        {
            ClearNabelMechanic();
            NabelCorridor = false;
            NabelBossRoomCleared = false;
            NabelCorridorClearTick = -1;
            NabelStage = NabelCorridorNext;
            Boss.Phase = NabelStage + 1;
            Boss.Position = new Vector2(3, 0);
            NabelBossPhase = 1;
            NabelPhaseTransitionStartTick = -1;
            NabelPhaseTransitionUntil = 0;
            Boss.Hp = Boss.MaxHp = NabelStageHp();
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0;
            CancelBossAction();
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = NabelCalmSeconds;
            AnimaScreenOpenerTick = -1;
            ResetAnimaAi();
            ResetEldirAi();
            NabelNeutralizeCount = 0;
            SelectionOrdinal = -1;
            _lastPattern = -1;
            NabelTransitionUntil = TickIndex + 180;

            if (came.x == 0 && came.y == 0)
            {
                came = new Vector2(1, 0);
            }

            foreach (var p in Players)
            {
                p.Position = NabelArrival(came, p.Id) * .6f;
                p.RoomId = BossRoom;
                p.Guard = new NabelGuardState();
                p.JumpHeight = p.JumpVelocity = 0;

                if (p.Hp > 0)
                {
                    p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * .2f);
                }

                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }

            if (NabelStage == 0)
            {
                PlaceAnimaRoom(); // v128 source map 100012613
            }

            if (NabelStage == 1)
            {
                PlaceEldirRoom(); // v132 source map eldirh/100012615
            }

            ClearNabelSecondIncoming(); // 2026-12-07 RaidSimulation.NabelIncomingSecond.cs
            if (NabelStage == 2 && NabelSecondIncomingDue)
            {
                BeginNabelSecondIncoming();
                return;
            } // 2026-12-07 nabel_2phase proc.act c:phase_1_clear == 0 -> incoming_second.act
            if (NabelStage == 2)
            {
                PlaceNabelPhase1();
                NabelTransitionUntil = TickIndex + NabelP1IncomingLockTicks;
            } // v109 source map 100012634; v110 incoming: keys stay locked until etc_91 frame 25
            Boss.PatternName = NabelPatternRules.Name(NabelStage) + " · 보스 방 진입";
            Emit("NabelBossRoomEnter", Boss.Position, NabelStage, -1);
        }

        bool BeginNabelPhaseTransition()
        {
            if (!IsNabel || NabelCorridor || NabelBossPhase != 1 || NabelTransition || NabelPhaseTransitionStartTick >= 0 || Boss.Hp > 0)
            {
                return false;
            }

            Boss.Hp = 0;
            ClearNabelMechanic();
            NabelPhaseTransitionStartTick = TickIndex;
            NabelPhaseTransitionUntil = TickIndex + NabelPhaseDurationTicks;
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1.2f;
            BossMoveUntil = 0;
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0;
            FreezeNabelPhasePlayers();
            Boss.PatternName = NabelPatternRules.Name(NabelStage, 2) + " · 두 번째 형상";
            Emit("NabelPhaseTransition", Boss.Position, 2, -1);
            return true;
        }

        void FreezeNabelPhasePlayers()
        {
            foreach (var p in Players)
            {
                p.Guard.ActiveUntil = p.Guard.PerfectUntil = -1;
                p.AttackTime = p.DashTime = p.LungeTime = 0;
                p.Running = false;
                p.JumpHeight = p.JumpVelocity = 0;
                p.SkillLeapAge = -1;
                p.LandingTime = 0;
                CancelPlayerAction(p);
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }
        }
        // v114 nabel_2phase incoming.act CREATE_HOLD_OBJECT: playerhold.obj grabs seat 0..3, holds it 1000 px above
        //  (mapCenterX -300, 360) / (+300, 360) / (-150, 480) / (+150, 480), and after 1800 / 2000 / 2200 / 2400 ms drops it at
        //  4000 px/s (250 ms) -> [SHAKING] 7 300, BoomDome067 burst, END GRAB. The incoming starts 7.85 s into the transition.
        public const int NabelHoldStartTicks = 471;
        public const float NabelHoldHeightPx = 1000f, NabelHoldFallSeconds = .25f;
        public static readonly float[] NabelHoldWaitSeconds = { 1.8f, 2f, 2.2f, 2.4f };

        public static Vector2 NabelHoldPoint(int seat)
        {
            int s = ((seat % 4) + 4) % 4;
            return NabelArena.ToWorld(784f + (s == 0 ? -300 : s == 1 ? 300 : s == 2 ? -150 : 150), s < 2 ? 360f : 480f);
        }

        // Height (px) of a held player at "seconds" after the incoming started; 0 once landed.
        public static float NabelHoldHeight(int seat, float seconds)
        {
            float wait = NabelHoldWaitSeconds[((seat % 4) + 4) % 4];

            if (seconds < wait)
            {
                return NabelHoldHeightPx;
            }

            return Math.Max(0f, NabelHoldHeightPx * (1f - (seconds - wait) / NabelHoldFallSeconds));
        }

        void PlaceNabelPhase2Holds()
        {
            foreach (var p in Players)
            {
                p.Position = NabelHoldPoint(p.Id);
            }
        }

        bool StepNabelBossPhase()
        {
            if (!IsNabel)
            {
                return false;
            }

            StepNabelSecondIncoming(); // 2026-12-07 incoming_second end (RaidSimulation.NabelIncomingSecond.cs)
            if (NabelStage == 2 && NabelPhaseTransitionStartTick >= 0 && TickIndex == NabelPhaseTransitionStartTick + NabelHoldStartTicks)
            {
                PlaceNabelPhase2Holds();
            }

            if (BeginNabelPhaseTransition() || NabelPhaseTransitionActive)
            {
                Elapsed += FixedStep;
                FreezeNabelPhasePlayers();
                return true;
            }

            if (NabelBossPhase == 1 && NabelPhaseTransitionStartTick >= 0 && TickIndex >= NabelPhaseTransitionUntil)
            {
                NabelBossPhase = 2;
                Boss.Hp = Boss.MaxHp = NabelStageHp();

                if (NabelStage == 0)
                {
                    PlaceAnima2Room(); // v132 source map anima/100012614 at 1:1
                }

                if (NabelStage == 1)
                {
                    PlaceEldirRoom(); // v132 the prototype's map eldirh/100012620
                }

                if (NabelStage == 2)
                { // source: last.act MOVE_MAP spawn 757,444 (width 200 x 100); the boss is the map's monster at 757,444
                    Boss.Position = NabelArena.ToWorld(757, 444);
                    PlaceNabelPhase2Holds(); // v114: playerhold.obj drop points (the party was dropped there during the incoming)
                }

                SelectionOrdinal = -1;
                _lastPattern = -1;
                NabelNeutralizeCount = 0;
                Boss.PatternName = NabelPatternRules.Name(NabelStage, 2) + " · 2페이즈";
                Emit("NabelPhaseReady", Boss.Position, 2, -1);
                // v211: Anima phase 2 opens with the source Incoming_0 -> Custom_00 and picks by proc.act (RaidSimulation.Anima2Ai.cs) -- replaces the
                //  v68 stand-in (screen_quadra at once, the fan pattern 45 s after it, then random picks 30 s apart). Other bosses keep the 30 s calm.
                _patternRemaining = NabelStage == 0 ? 1f : NabelCalmSeconds;
                AnimaScreenOpenerTick = -1; // 2026-11-20 decision C
            }

            return false;
        }

        bool UpdateNabelGuard(PlayerState p, PlayerCommand command)
        {
            if (!IsNabel)
            {
                return false;
            }

            bool jump = command != null && command.Jump;
            NabelGuard.Tick(p.Guard, TickIndex, jump);

            if (command != null && !jump && command.Guard && NabelGuard.Begin(p.Guard, TickIndex, p.Hp > 0
                && !p.Departed
                && !p.Disconnected, p.JumpHeight <= .001f
                && p.JumpVelocity <= 0,
               p.ActionElapsed < p.ActionDuration
                   && SkillBook.Valid(p.ActiveSkill)
                   && SkillBook.Get(p.ActiveSkill, p.Job).Tier > 0, p.StunTime > 0))
            {
                // v136: the pose (0.3 s) cancels the current action; a press in the air / in hit stun only arms the guard (1.15 s)
                if (NabelGuard.InStance(p.Guard, TickIndex))
                {
                    p.AttackTime = p.LungeTime = p.DashTime = 0;
                    CancelPlayerAction(p);
                    Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
                }

                Emit("Guard", p.Position, 1, p.Id);
            }

            return NabelGuard.InStance(p.Guard, TickIndex) && !jump;
        }

        void BeginNabelProgram(int pattern, string program)
        {
            if (NabelMechanicVulnerable)
            {
                Emit("PatternMissing", Boss.Position, pattern, -1);
                return;
            }

            if (!NabelPatternRules.Valid(program, pattern, SelectionOrdinal, BattlePartySize, NabelStage, NabelBossPhase))
            {
                Emit("PatternMissing", Boss.Position, pattern, -1);
                return;
            }

            ProgramPattern = pattern;
            ProgramSteps = BossPatternProgram.Parse(program);
            ProgramIndex = 0;
            ProgramStart = TickIndex;
            _lastPattern = pattern;
            _patternRemaining = 8;
            Boss.PatternName = NabelPatternRules.Name(NabelStage) + " · 준비";
            Emit("Pattern", Boss.Position, pattern, -1);
        }

        void UpdateNabelProgram()
        {
            if (ProgramPattern < 0 || Boss.StaggerTime > 0 || Boss.Hp <= 0)
            {
                return;
            }

            while (ProgramIndex < ProgramSteps.Length && TickIndex - ProgramStart >= ProgramSteps[ProgramIndex].Tick)
            {
                var step = ProgramSteps[ProgramIndex++];
                var target = Players.FirstOrDefault(p => p.Id == step.Target && p.Hp > 0) ?? ClosestAlivePlayer();

                if (step.Kind == 0)
                {
                    BossMoveUntil = ProgramStart + 36;

                    if (target != null)
                    {
                        BossMoveTarget = new Vector2(Mathf.Clamp(target.Position.x + 2, -5, 5), target.Position.y);
                    }
                }
                else
                {
                    BossMoveUntil = 0;
                    BeginNabelPattern(ProgramPattern, target);
                }

                Emit("PatternAction", Boss.Position, step.Kind, -1);
            }

            if (TickIndex < BossMoveUntil)
            {
                var delta = BossMoveTarget - Boss.Position;

                if (delta.magnitude > .01f)
                {
                    Boss.Position += delta.normalized * Mathf.Min(delta.magnitude, FixedStep * 3);
                }
            }

            if (ProgramIndex >= ProgramSteps.Length)
            {
                ProgramPattern = -1;
                ProgramSteps = Array.Empty<BossPatternStep>();
            }
        }

        void BeginNabelPattern(int pattern, PlayerState target)
        {
            if (NabelStage == 1 && NabelBossPhase == 1 && pattern == 3)
            {
                BeginEldirNumbers();
                return;
            }

            if (NabelBossPhase == 1 && NabelStage == 0)
            {
                AnimaAiStarted(pattern);

                if (pattern == 0)
                {
                    BeginAnimaFirstTracker();
                }
                else if (pattern == 1)
                {
                    BeginAnimaSplit();
                }
                else
                {
                    BeginAnimaPath();
                }

                return;
            }

            if (NabelBossPhase == 2 && NabelStage < 2)
            {
                if (NabelStage == 0)
                {
                    Anima2GroupStarted(pattern);
                }

                BeginNabelNamedMechanic(pattern, target);
                return;
            } // v211 the phase-2 scheduler's group began
            if (NabelStage == 2 && NabelBossPhase == 1 && pattern == 0)
            {
                _patternRemaining = BeginNabelP1Spears() + 1.2f;
                return;
            } // v107 source attack_28
            if (NabelStage == 2 && NabelBossPhase == 1 && pattern == 5)
            {
                _patternRemaining = BeginNabelP1Grid() + 1.2f;
                return;
            }   // v109 source attack_36
            float end = 0;
            float damage = 18 + NabelStage * 3;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 1;

            if (pattern == 0)
            {
                Boss.PatternName = NabelStage == 0 ? "구체 분해 · 흰 빛에 Tab 가드" : "데이터 반격 · 연속 가드";

                for (int i = 0; i < 3; i++)
                {
                    var at = target?.Position ?? Vector2.zero;
                    var z = Circle(at, 2.2f, .85f, .10f, .35f, damage, "NabelOrb");
                    z.GuardCue = 2;
                    AddEnemy(z, i * 1.05f, ref end);
                }
            }
            else if (pattern == 1)
            {
                Boss.PatternName = "교차 절단 · 붉은 영역에서 이동";

                for (int i = 0; i < 3; i++)
                {
                    var z = Box(
                        new Vector2(NabelRoomBoxCentre.x, (i - 1) * 1.8f),
                        new Vector2(NabelRoomBoxHalf.x, .6f),
                        .95f,
                        .18f,
                        .3f,
                        damage,
                        "NabelSweep");
                    AddEnemy(z, i * .65f, ref end);
                }
            }
            else if (pattern == 2)
            {
                Boss.PatternName = "구체 붕괴 · 파동은 점프로 회피";

                for (int i = 0; i < 3; i++)
                {
                    var z = Box(NabelRoomBoxCentre, NabelRoomBoxHalf, .95f, .12f, .35f, damage, "NabelJumpWave");
                    z.GroundOnly = true;
                    AddEnemy(z, i * 1.1f, ref end);
                }
            }
            else if (pattern == 3)
            {
                Boss.PatternName = "엘디르 연산 · 레이저 가드 / 안전열 이동";
                int safe = (int)(SelectionRoll % 4);

                for (int i = 0; i < 4; i++)
                {
                    if (i == safe)
                    {
                        continue;
                    }

                    var z = Box(new Vector2(-6 + i * 4, 0), new Vector2(1.45f, 3), 1.25f, .18f, .5f, damage + 3, "NabelLaser");
                    z.GuardCue = 2;
                    AddEnemy(z, 0, ref end);
                }
            }
            else if (pattern == 4)
            {
                BeginNabelDoom();
                return;
            }
            else
            {
                Boss.PatternName = "나벨 심판 · 흰 빛에 3연속 가드";

                for (int i = 0; i < 3; i++)
                {
                    var z = Box(NabelRoomBoxCentre, NabelRoomBoxHalf, 1.1f, .1f, .3f, damage, "NabelJudgment");
                    z.GuardCue = 2;
                    AddEnemy(z, i * 1.2f, ref end);
                }
            }

            _patternRemaining = end + 1.2f;
        }
    }
}

