#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // A shared deterministic schedule is checked against the host's future proposal.
        public bool NetworkPatternGate;
        public int PendingPattern = -1, PendingPatternTick;
        public int SelectionAliveMask = 15, SelectionPreviousMarkMask;
        public uint SelectionRoll;
        public int SelectionPhase, SelectionPrevious, SelectionOrdinal = -1;
        private int _approvedPattern = -1;

        public void NetworkTick(IReadOnlyList<PlayerCommand> commands, int approvedPattern, string program = "", string roomProgram = "")
        {
            _approvedPattern = approvedPattern;
            _approvedProgram = program;
            _approvedRoomProgram = roomProgram;

            // v119: during the retreat penalty the party could not act (every command replaced by an empty one).
            // 2026-11-20 (user: "원작에선 후퇴이후에 악몽 몬스터를 잡으면 패널티를 줄일수있음"): the original stay is a place the party fights in --
            //  the nightmare monster cuts it (RaidSimulation.RaidBuffs.cs) -- so during the penalty the party moves and attacks in the camp; the
            //  board travel stays shut (NabelBoardTravelOpen) and no other battlefield / gate input is taken.
            if ((NabelRetreatLocked || BakalRetreatLocked) && commands != null)
            {
                var held = new PlayerCommand[commands.Count];

                for (int i = 0; i < held.Length; i++)
                {
                    var c = commands[i];

                    if (c != null && (c.NabelTravel >= 0 || c.NabelRetreat || c.BakalEnter))
                    {
                        c = c.ShallowCopy();
                        c.NabelTravel = -1;
                        c.NabelRetreat = false;
                        c.BakalEnter = false;
                    }

                    held[i] = c;
                }

                commands = held;
            }

            Tick(FixedStep, commands);
            _approvedPattern = -1;
            _approvedProgram = null;
            _approvedRoomProgram = null;
        }

        private void UpdateNetworkPattern()
        {
            if (IsTraining || IsErgon)
            {
                return; // 수련의 방: the sandbag has no patterns (Sandbag.ai Action -1); 2026-12-11 Ergon: its own AI (UpdateErgonAi), never the Dawn patterns
            }

            if (NabelMechanicVulnerable)
            {
                PendingPattern = -1;
                PendingPatternTick = 0;
                return;
            }

            if (ProgramPattern < 0 && PendingPattern < 0 && _patternRemaining <= 0f)
            {
                SelectionAliveMask = Players.Where(p => p.Hp > 0).Aggregate(0, (mask, p) => mask | (1 << p.Id));
                SelectionPreviousMarkMask = PreviousMarkMask;
                SelectionRoll = NextRandom();
                SelectionPhase = Boss.Phase;
                SelectionPrevious = _lastPattern;
                SelectionOrdinal++;
                PendingPattern = IsNabel
                    ? NabelPatternRules.Select(
                        SelectionRoll,
                        NabelStage,
                        SelectionPrevious,
                        SelectionOrdinal,
                        NabelBossPhase,
                        NabelAiScheduled)
                    : DawnPatternRules.Select(SelectionRoll, SelectionPhase, SelectionPrevious, SelectionOrdinal);
                PendingPatternTick = TickIndex + 30; // Lead time for host proposal / server validation.
            }

            if (PendingPattern >= 0 && TickIndex == PendingPatternTick)
            {
                if (_approvedPattern == PendingPattern)
                {
                    BeginBossProgram(PendingPattern, _approvedProgram);
                }
                else
                {
                    Emit("PatternMissing", Boss.Position, PendingPattern, -1);
                }

                PendingPattern = -1;
                PendingPatternTick = 0;
            }
        }

        // Render-only shell. Everything is shared until the caller replaces a field.
        // Never tick, restore or mutate a shared collection through this view.
        public RaidSimulation CreateRenderView() => (RaidSimulation)MemberwiseClone();

        // PROJECT RULE: only transient client projection owns these buffers. Copy every
        // element on each use, including inactive slots. Never reuse a checkpoint's storage.
        public sealed class ProjectionBuffer
        {
            internal int[] ErgonObj, ErgonOcc, BakalObj, ErgonAiVar, ErgonP2Var, BakalMainVar, BakalAiVar, MonsterPoseState;

            internal static int[] Copy(int[] source, ref int[] buffer)
            {
                if (buffer == null || buffer.Length != source.Length || ReferenceEquals(source, buffer))
                    buffer = new int[source.Length];
                Array.Copy(source, buffer, source.Length);
                return buffer;
            }

            // The result is valid only until this buffer is used again.
            public RaidSimulation CopyOf(RaidSimulation source) => source.CloneCore(this);
        }

        public RaidSimulation Clone() => CloneCore(null);

        RaidSimulation CloneCore(ProjectionBuffer reuse)
        {
            var c = (RaidSimulation)MemberwiseClone();
            c.Players = Players.Select(p => p.Clone()).ToList();
            c.Boss = Boss.Clone();
            c.NabelObjectives = NabelObjectives.Select(o => o.Clone()).ToList();
            c.EldirObjects = EldirObjects.Select(o => o.Clone()).ToList();
            c.NabelCoop = NabelCoop.Clone();
            c.MonsterPoseState = reuse == null ? (int[])MonsterPoseState.Clone() : ProjectionBuffer.Copy(MonsterPoseState, ref reuse.MonsterPoseState); // 2026-11-30 monster pose state (RaidMonsterPose.cs)
            c.BakalAiVar = reuse == null ? (int[])BakalAiVar.Clone() : ProjectionBuffer.Copy(BakalAiVar, ref reuse.BakalAiVar); // 2026-11-30 snapshot v82 (RaidSimulation.BakalAi.cs)
            c.ErgonAiVar = reuse == null ? (int[])ErgonAiVar.Clone() : ProjectionBuffer.Copy(ErgonAiVar, ref reuse.ErgonAiVar); // 2026-12-11 snapshot v118 (RaidSimulation.ErgonAi.cs)
            c.ErgonObj = reuse == null ? (int[])ErgonObj.Clone() : ProjectionBuffer.Copy(ErgonObj, ref reuse.ErgonObj); // 2026-12-11 snapshot v118 (RaidSimulation.ErgonObjects.cs)
            c.ErgonOcc = reuse == null ? (int[])ErgonOcc.Clone() : ProjectionBuffer.Copy(ErgonOcc, ref reuse.ErgonOcc); // 2026-12-11 snapshot v121: MP4 quakeoccupation rows (RaidSimulation.ErgonField.cs)
            c.ErgonP2Var = reuse == null ? (int[])ErgonP2Var.Clone() : ProjectionBuffer.Copy(ErgonP2Var, ref reuse.ErgonP2Var); // 2026-12-12 snapshot v122: phase-2 state (RaidSimulation.ErgonP2.cs)
            c.BakalObj = reuse == null ? (int[])BakalObj.Clone() : ProjectionBuffer.Copy(BakalObj, ref reuse.BakalObj); // 2026-11-30 snapshot v83 (RaidSimulation.BakalObjects.cs)
            c.BakalMainVar = reuse == null ? (int[])BakalMainVar.Clone() : ProjectionBuffer.Copy(BakalMainVar, ref reuse.BakalMainVar); // 2026-12-01 snapshot v84 (RaidSimulation.BakalMainCore.cs)
            c.AllianceShare = (int[])(AllianceShare
                ?? new int[AllianceShareLen]).Clone(); // 2026-12-06 snapshot v94 (RaidSimulation.AllianceShare.cs)
            c.Interfere = (int[])(Interfere
                ?? new int[InterfereRules.Len]).Clone(); // 2026-12-06 snapshot v95 (RaidSimulation.Interfere.cs)
            c.NabelShare = (int[])(NabelShare ?? new int[NabelShareLen]).Clone(); // 2026-12-06 snapshot v96 (RaidSimulation.NabelShare.cs)
            c.Training = (int[])(Training ?? new int[TrainingLen]).Clone(); // 2026-12-09 snapshot v98 (RaidSimulation.Training.cs)
            c.DragonVar = (int[])DragonVar.Clone(); // 2026-11-22 BAKAL-VARIETY round 1: MemberwiseClone shares arrays
            c.HismarGp = (float[])HismarGp.Clone(); // 2026-12-03 Hismar GaugePlusArea store (RaidSimulation.HismarBerserk.cs): shared otherwise
            c.Zones = Zones.Select(z => z.Clone()).ToList();
            c.Events = Events.Select(e => e.Clone()).ToList();
            c.ProgramSteps = ProgramSteps.Select(p => new BossPatternStep { Kind = p.Kind, Tick = p.Tick, Target = p.Target }).ToArray();
            c.Anima2LowI = (int[])Anima2LowI.Clone();
            c.Anima2LowF = (float[])Anima2LowF.Clone(); /* v212 */
            c.MarkTargets = (int[])MarkTargets.Clone();
            c.EldirNormalReady = (int[])EldirNormalReady.Clone();
            c.EldirNormalStarts = (int[])EldirNormalStarts.Clone();
            c.ProtoNormalReady = (int[])ProtoNormalReady.Clone();
            c.ProtoNormalStarts = (int[])ProtoNormalStarts.Clone(); // v184: arrays written in place must not be shared with a clone (a scratch copy started the attack and the real run then saw its cooltime)
            // v80: phase-2 cycle state mutated in place must not be shared between clones
            c.NabelBuildings = new List<float>(NabelBuildings);
            c.NabelM2 = (int[])NabelM2.Clone();
            c.NabelM0 = (int[])NabelM0.Clone();
            c.NabelM0Pillar = (int[])NabelM0Pillar.Clone();
            c.NabelM0Obj = new List<float>(NabelM0Obj);
            c.NabelSpheres = new List<float>(NabelSpheres);
            c.NabelSphereQ = (int[])NabelSphereQ.Clone();
            c.NabelSphereNext = (int[])NabelSphereNext.Clone();
            c.NabelM0Safe = (int[])NabelM0Safe.Clone();
            c.NabelBan = (int[])NabelBan.Clone();
            c.NabelBanF = (float[])NabelBanF.Clone();
            c.NabelBanBoss = (int[])NabelBanBoss.Clone();
            c.NabelBanBossF = (float[])NabelBanBossF.Clone();
            c.NabelM2Obj = new List<float>(NabelM2Obj);
            c.NabelM2Carry = (int[])NabelM2Carry.Clone();
            c.NabelN3 = (int[])NabelN3.Clone();
            c.NabelSafeSince = (int[])NabelSafeSince.Clone();
            c.NabelMid = (int[])NabelMid.Clone();
            c.NabelHeat = (int[])NabelHeat.Clone();
            c.NabelClearQ = (int[])NabelClearQ.Clone();
            c.NabelP1Wx = (int[])NabelP1Wx.Clone();
            c.NabelMovePlan = (float[])NabelMovePlan.Clone();
            c.NabelNormalReadyTick = (int[])NabelNormalReadyTick.Clone();
            c.NabelPendingCores = new List<float>(NabelPendingCores);
            c.RoomFires = RoomFires.Select(f => f.Clone()).ToList();
            c.BakalStash = BakalStash.Clone();
            c.SkasaStash = SkasaStash.Clone();
            c.HismarStash = HismarStash.Clone();
            c.SpirazziStash = SpirazziStash.Clone(); // 2026-11-20: the stashed bosses are mutated objects (round 10: + Hismar / Spirazzi)
            c.Looks = (string[])Looks.Clone();
            c.Jobs = (CharacterJob[])Jobs.Clone();
            c.PcSets = (int[])PcSets.Clone();
            c.PcWeapons = (int[])PcWeapons.Clone();
            c._hitTargets = _hitTargets.ToDictionary(p => p.Key, p => new HashSet<int>(p.Value));
            c._inputBuffers = _inputBuffers.ToDictionary(p => p.Key, p => (float[])p.Value.Clone());
            c._lastBasicTimes = new Dictionary<int, float>(_lastBasicTimes);
            c._lastBasicFrenzy = new Dictionary<int, bool>(_lastBasicFrenzy);
            c._runBlocked = new Dictionary<int, bool>(_runBlocked);
            return c;
        }

        public RaidCheckpoint Checkpoint() => new RaidCheckpoint
        {
            ContentId = ContentId,
            NabelStage = NabelStage,
            NabelTransitionUntil = NabelTransitionUntil,
            NabelCoop = NabelCoop.Clone(),
            NabelBossPhase = NabelBossPhase,
            NabelPhaseTransitionStartTick = NabelPhaseTransitionStartTick,
            NabelPhaseTransitionUntil = NabelPhaseTransitionUntil,
            NabelObjectives = NabelObjectives.ToArray(),
            EldirObjects = EldirObjects.ToArray(),
            NabelMechanicKind = NabelMechanicKind,
            NabelMechanicStartTick = NabelMechanicStartTick,
            NabelMechanicEndTick = NabelMechanicEndTick,
            NabelMechanicNextPulse = NabelMechanicNextPulse,
            NabelMechanicProgress = NabelMechanicProgress,
            NabelMechanicRequired = NabelMechanicRequired,
            NabelMechanicTargetId = NabelMechanicTargetId,
            NabelMechanicPulse = NabelMechanicPulse,
            NabelVulnerableUntilTick = NabelVulnerableUntilTick,
            AnimaScreenOpenerTick = AnimaScreenOpenerTick,
            AnimaScreenAngle = AnimaScreenAngle,
            AnimaScreenBossFrom = AnimaScreenBossFrom,
            AnimaScreenBossTo = AnimaScreenBossTo,
            Anima2Proc = Anima2Proc,
            Anima2Base6 = Anima2Base6,
            Anima2Base7 = Anima2Base7,
            Anima2Base8 = Anima2Base8,
            Anima2Base9 = Anima2Base9,
            Anima2Base12 = Anima2Base12,
            Anima2Base15 = Anima2Base15,
            Anima2Base17 = Anima2Base17,
            Anima2MidReady = Anima2MidReady,
            Anima2HighReady = Anima2HighReady,
            Anima2AttackCnt = Anima2AttackCnt,
            Anima2MidCnt = Anima2MidCnt,
            Anima2HighCnt = Anima2HighCnt,
            Anima2LowArray = Anima2LowArray,
            Anima2MidArray = Anima2MidArray,
            Anima2HighArray = Anima2HighArray,
            Anima2Run = Anima2Run,
            Anima2RunTick = Anima2RunTick,
            Anima2RunSeen = Anima2RunSeen,
            Anima2Pick = Anima2Pick,
            Anima2GroggyBonus = Anima2GroggyBonus,
            Anima2GroggyLoopTick = Anima2GroggyLoopTick,
            Anima2RemainMs = Anima2RemainMs,
            Anima2Cus00Count = Anima2Cus00Count,
            Anima2LowPicks = Anima2LowPicks,
            Anima2MidPicks = Anima2MidPicks,
            Anima2HighPicks = Anima2HighPicks,
            Anima2Unbuilt = Anima2Unbuilt,
            Anima2LastAttack = Anima2LastAttack,
            Anima2LowI = (int[])Anima2LowI.Clone(),
            Anima2LowF = (float[])Anima2LowF.Clone(), // v211 Anima phase-2 scheduler; v212 low groups
            NabelCorridor = NabelCorridor,
            NabelCorridorStartTick = NabelCorridorStartTick,
            NabelCorridorClearTick = NabelCorridorClearTick,
            NabelCorridorNext = NabelCorridorNext,
            NabelEntryCorridor = NabelEntryCorridor,
            NabelDungeonStep = NabelDungeonStep,
            NabelCellClearedMask = NabelCellClearedMask,
            NabelBossRoomCleared = NabelBossRoomCleared,
            NabelLocation = NabelLocation,
            NabelFieldClearedMask = NabelFieldClearedMask,
            NabelRaidDamageStacks = NabelRaidDamageStacks,
            NabelRetreatCount = NabelRetreatCount,
            AnimaMidReadyTick = AnimaMidReadyTick,
            AnimaHighReadyTick = AnimaHighReadyTick,
            AnimaHighCount = AnimaHighCount,
            AnimaMidOrder = AnimaMidOrder,
            AnimaMidIndex = AnimaMidIndex,
            AnimaAtt2GroggyUntil = AnimaAtt2GroggyUntil,
            EldirGroggyUntil = EldirGroggyUntil,
            EldirGroggyRatePct = EldirGroggyRatePct,
            ProtoMain = ProtoMain,
            ProtoMainReadyTick = ProtoMainReadyTick,
            ProtoMainArmed = ProtoMainArmed,
            ProtoAiPick = ProtoAiPick,
            ProtoMainRunning = ProtoMainRunning,
            ProtoMainStopTick = ProtoMainStopTick,
            ProtoMapOutTick = ProtoMapOutTick,
            ProtoMainStarts = ProtoMainStarts,
            ProtoNormalReady = (int[])ProtoNormalReady.Clone(),
            ProtoNormalStarts = (int[])ProtoNormalStarts.Clone(),
            ProtoNormalThinks = ProtoNormalThinks,
            ProtoNormalCooltimeWaits = ProtoNormalCooltimeWaits,
            ProtoNormalUnbuilt = ProtoNormalUnbuilt,
            ProtoNsGroup = ProtoNsGroup,
            ProtoNsAction = ProtoNsAction,
            ProtoNsTick = ProtoNsTick,
            ProtoNsDone = ProtoNsDone,
            ProtoNsFacing = ProtoNsFacing,
            ProtoAttMode = ProtoAttMode,
            ProtoNsHits = ProtoNsHits,
            ProtoNsRepOn = ProtoNsRepOn,
            ProtoNsCount = ProtoNsCount,
            ProtoNsBase = ProtoNsBase,
            ProtoNsTarget = ProtoNsTarget,
            ProtoNsParries = ProtoNsParries,
            ProtoParryEnable = ProtoParryEnable,
            ProtoParryCoolEnd = ProtoParryCoolEnd,
            ProtoParryProc = ProtoParryProc,
            ProtoParryBase14 = ProtoParryBase14,
            ProtoParryBase15 = ProtoParryBase15,
            ProtoParrying = ProtoParrying,
            ProtoMvOn = ProtoMvOn,
            ProtoMvType = ProtoMvType,
            ProtoMvFlags = ProtoMvFlags,
            ProtoMvStart = ProtoMvStart,
            ProtoMvLen = ProtoMvLen,
            ProtoMvTrace = ProtoMvTrace,
            ProtoNsZ = ProtoNsZ,
            ProtoMvFromZ = ProtoMvFromZ,
            ProtoMvToZ = ProtoMvToZ,
            ProtoMvPeak = ProtoMvPeak,
            ProtoMvFrom = ProtoMvFrom,
            ProtoMvTo = ProtoMvTo,
            ProtoDaSeats = ProtoDaSeats,
            ProtoDaB19 = ProtoDaB19,
            ProtoDaN19 = ProtoDaN19,
            ProtoSpSaved = ProtoSpSaved,
            ProtoSpCase = ProtoSpCase,
            ProtoSpIn = ProtoSpIn,
            ProtoSpTrig = ProtoSpTrig,
            ProtoSpB6 = ProtoSpB6,
            ProtoSpB7 = ProtoSpB7,
            ProtoSpB8 = ProtoSpB8,
            ProtoSpHomOn = ProtoSpHomOn,
            ProtoSpHomTarget = ProtoSpHomTarget,
            ProtoSpHomStart = ProtoSpHomStart,
            ProtoSpHomNext = ProtoSpHomNext,
            ProtoSpHomSpeed = ProtoSpHomSpeed,
            ProtoSpHomAccel = ProtoSpHomAccel,
            ProtoSpHomD2 = ProtoSpHomD2,
            ProtoSpVx = ProtoSpVx,
            ProtoSpVy = ProtoSpVy,
            ProtoCfDelay0 = ProtoCfDelay0,
            ProtoCfDelay2 = ProtoCfDelay2,
            ProtoCfDelayDone = ProtoCfDelayDone,
            ProtoDdCount = ProtoDdCount,
            ProtoDdOnce = ProtoDdOnce,
            ProtoDdInterval = ProtoDdInterval,
            ProtoDdAngle = ProtoDdAngle,
            ProtoDdX = ProtoDdX,
            ProtoDdY = ProtoDdY,
            ProtoDdTerm = ProtoDdTerm,
            ProtoIsSeats = ProtoIsSeats,
            ProtoOlCastEnd = ProtoOlCastEnd,
            ProtoOlProcT1 = ProtoOlProcT1,
            ProtoOlAngle = ProtoOlAngle,
            ProtoSdNum = ProtoSdNum,
            ProtoSdSeat = ProtoSdSeat,
            ProtoSdDir = ProtoSdDir,
            ProtoSdAngle = ProtoSdAngle,
            ProtoSdDistX = ProtoSdDistX,
            ProtoSdDistY = ProtoSdDistY,
            ProtoFzCount = ProtoFzCount,
            ProtoFzProc = ProtoFzProc,
            ProtoFzT4Base = ProtoFzT4Base,
            ProtoFzDelay29 = ProtoFzDelay29,
            ProtoFzCastEnd = ProtoFzCastEnd,
            ProtoFzCastState = ProtoFzCastState,
            ProtoFzCastLeft = ProtoFzCastLeft,
            ProtoFzUi = ProtoFzUi,
            ProtoFzNeutLimit = ProtoFzNeutLimit,
            ProtoFzSkillOff = ProtoFzSkillOff,
            ProtoFzHeld = ProtoFzHeld,
            ProtoFzSuccesses = ProtoFzSuccesses,
            ProtoFzFails = ProtoFzFails,
            ProtoFzCaught = ProtoFzCaught,
            ProtoFzStrikes = ProtoFzStrikes,
            ProtoTcNum = ProtoTcNum,
            ProtoTcSeat = ProtoTcSeat,
            ProtoTcNext = ProtoTcNext,
            ProtoTcTimerEnd = ProtoTcTimerEnd,
            ProtoTcProc = ProtoTcProc,
            ProtoTcB7 = ProtoTcB7,
            ProtoTcB8 = ProtoTcB8,
            ProtoTcB11 = ProtoTcB11,
            ProtoTcCastState = ProtoTcCastState,
            ProtoTcCastEnd = ProtoTcCastEnd,
            ProtoTcCastLeft = ProtoTcCastLeft,
            ProtoTcUi = ProtoTcUi,
            ProtoTcPenalty = ProtoTcPenalty,
            ProtoTcRandom = ProtoTcRandom,
            ProtoTcDir = ProtoTcDir,
            ProtoTcLaserAngle = ProtoTcLaserAngle,
            ProtoTcRep = ProtoTcRep,
            ProtoTcB1 = ProtoTcB1,
            ProtoTcN1 = ProtoTcN1,
            ProtoTcB2 = ProtoTcB2,
            ProtoTcN2 = ProtoTcN2,
            ProtoTcAtkMask = ProtoTcAtkMask,
            ProtoTcAtkEnd = ProtoTcAtkEnd,
            ProtoTcMoveMask = ProtoTcMoveMask,
            ProtoTcMoveEnd = ProtoTcMoveEnd,
            ProtoTcAlive = ProtoTcAlive,
            ProtoTcHeld = ProtoTcHeld,
            ProtoTcSuccesses = ProtoTcSuccesses,
            ProtoTcFails = ProtoTcFails,
            ProtoTcBroken = ProtoTcBroken,
            ProtoTcParries = ProtoTcParries,
            ProtoTcPenaltyFires = ProtoTcPenaltyFires,
            ProtoTcMapOuts = ProtoTcMapOuts,
            ProtoTcAngle = ProtoTcAngle,
            EldirMain = EldirMain,
            EldirMainCount = EldirMainCount,
            EldirMainReadyTick = EldirMainReadyTick,
            EldirMainArmed = EldirMainArmed,
            EldirMainRearmTick = EldirMainRearmTick,
            EldirAiPick = EldirAiPick,
            EldirGetOutTick = EldirGetOutTick,
            EldirTPulseSkips = EldirTPulseSkips,
            EldirNormalReady = (int[])EldirNormalReady.Clone(),
            EldirNormalUntil = EldirNormalUntil,
            EldirNormalThinks = EldirNormalThinks,
            EldirNormalCooltimeWaits = EldirNormalCooltimeWaits,
            EldirNormalStarts = (int[])EldirNormalStarts.Clone(),
            EldirNormalAttack = EldirNormalAttack,
            EldirBuPhase = EldirBuPhase,
            EldirBuPhaseTick = EldirBuPhaseTick,
            EldirBuildOrder = EldirBuildOrder,
            EldirBuildCount = EldirBuildCount,
            EldirBuFacing = EldirBuFacing,
            EldirBuDest = EldirBuDest,
            EldirPuPhase = EldirPuPhase,
            EldirPuPhaseTick = EldirPuPhaseTick,
            EldirPuType = EldirPuType,
            EldirPuFacing = EldirPuFacing,
            EldirPatternOrder = EldirPatternOrder,
            EldirPuDest = EldirPuDest,
            EldirDlPhase = EldirDlPhase,
            EldirDlPhaseTick = EldirDlPhaseTick,
            EldirDlFacing = EldirDlFacing,
            EldirDlSignalUntil = EldirDlSignalUntil,
            EldirDlDest = EldirDlDest,
            EldirSpStartTick = EldirSpStartTick,
            EldirDmPhase = EldirDmPhase,
            EldirDmPhaseTick = EldirDmPhaseTick,
            EldirDmFacing = EldirDmFacing,
            EldirDmDest = EldirDmDest,
            EldirDaPhase = EldirDaPhase,
            EldirDaPhaseTick = EldirDaPhaseTick,
            EldirDaFacing = EldirDaFacing,
            EldirDaLoopTick = EldirDaLoopTick,
            EldirDaNext = EldirDaNext,
            EldirDaCount = EldirDaCount,
            EldirDaDest = EldirDaDest,
            EldirDaCentre = EldirDaCentre,
            EldirSpBranch = EldirSpBranch,
            EldirSpType = EldirSpType,
            EldirSpX = EldirSpX,
            EldirSpY = EldirSpY,
            EldirNormalUnbuilt = EldirNormalUnbuilt,
            EldirBuildTick = EldirBuildTick,
            EldirDroneCall = EldirDroneCall,
            EldirDataGauge = EldirDataGauge,
            EldirSecLevel = EldirSecLevel,
            EldirStructureSkips = EldirStructureSkips,
            EldirNextId = EldirNextId,
            AnimaHighOrder = AnimaHighOrder,
            AnimaAiPick = AnimaAiPick,
            AnimaAiRun = AnimaAiRun,
            AnimaLowOrder = AnimaLowOrder,
            AnimaLowIndex = AnimaLowIndex,
            AnimaLowUntil = AnimaLowUntil,
            NabelNeutralizeCount = NabelNeutralizeCount,
            NabelRetreatLockUntil = NabelRetreatLockUntil,
            NabelBossWeakenStacks = NabelBossWeakenStacks,
            BakalPreludeEnabled = BakalPreludeEnabled,
            BakalPrelude = BakalPrelude,
            BakalGateOpen = BakalGateOpen,
            BakalPreludeRoom = BakalPreludeRoom,
            BakalDungeonMoveTick = BakalDungeonMoveTick,
            EncounterIntroStartTick = EncounterIntroStartTick,
            BakalDoorCountdownStartTick = BakalDoorCountdownStartTick,
            BakalRoomMoveTick = BakalRoomMoveTick,
            BakalRoomArrivedTick = BakalRoomArrivedTick,
            NabelMode = NabelMode,
            NabelModeCount = NabelModeCount,
            NabelModeStartTick = NabelModeStartTick,
            NabelModeChangeUntil = NabelModeChangeUntil,
            NabelModeStage = NabelModeStage,
            NabelNextNormalTick = NabelNextNormalTick,
            NabelMainStartTick = NabelMainStartTick,
            NabelLastNormal = NabelLastNormal,
            NabelMainStartHp = NabelMainStartHp,
            NabelMovePlan = (float[])NabelMovePlan.Clone(),
            BossMoveSpeed = BossMoveSpeed,
            NabelBodyClip = NabelBodyClip,
            NabelBodyClipTick = NabelBodyClipTick,
            NabelNormalReadyTick = (int[])NabelNormalReadyTick.Clone(),
            NabelBossZ = NabelBossZ,
            NabelBossFacing = NabelBossFacing,
            NmF = new[] { nmFromX, nmFromY, nmFromZ, nmToX, nmToY, nmToZ },
            NmI = new[] { nmStart, nmEnd, nmAccel },
            NabelPendingCores = NabelPendingCores.ToArray(),
            NabelActionEndTick = NabelActionEndTick,
            NabelNextThinkTick = NabelNextThinkTick,
            NabelClearBranchTick = NabelClearBranchTick,
            NabelClearParrier = NabelClearParrier,
            NabelCast = new[] { NabelCastStartTick, NabelCastTicks, NabelCastColor, NabelCastName },
            NabelBuildings = NabelBuildings.ToArray(),
            NabelM2 = (int[])NabelM2.Clone(),
            NabelM0 = (int[])NabelM0.Clone(),
            NabelM0Pillar = (int[])NabelM0Pillar.Clone(),
            NabelM0Obj = NabelM0Obj.ToArray(),
            NabelSpheres = NabelSpheres.ToArray(),
            NabelSphereQ = (int[])NabelSphereQ.Clone(),
            NabelSphereNext = (int[])NabelSphereNext.Clone(),
            NabelM0Safe = (int[])NabelM0Safe.Clone(),
            NabelBan = (int[])NabelBan.Clone(),
            NabelBanF = (float[])NabelBanF.Clone(),
            NabelBanBoss = (int[])NabelBanBoss.Clone(),
            NabelBanBossF = (float[])NabelBanBossF.Clone(),
            NabelM2Obj = NabelM2Obj.ToArray(),
            NabelM2Carry = (int[])NabelM2Carry.Clone(),
            NabelN3 = (int[])NabelN3.Clone(),
            NabelSafeSince = (int[])NabelSafeSince.Clone(),
            NabelBossWeakUntilTick = NabelBossWeakUntilTick,
            NabelMid = (int[])NabelMid.Clone(),
            NabelHeat = (int[])NabelHeat.Clone(),
            NabelClearQ = (int[])NabelClearQ.Clone(),
            NabelP1Wx = (int[])NabelP1Wx.Clone(),
            NextRoomMarkTick = NextRoomMarkTick,
            PendingRoomMarkTick = PendingRoomMarkTick,
            RoomSelectionRoll = RoomSelectionRoll,
            RoomSelectionAliveMask = RoomSelectionAliveMask,
            RoomSelectionPreviousMarkMask = RoomSelectionPreviousMarkMask,
            RoomsEnabled = RoomsEnabled,
            MarkTargets = (int[])MarkTargets.Clone(),
            PreviousMarkMask = PreviousMarkMask,
            SelectionAliveMask = SelectionAliveMask,
            SelectionPreviousMarkMask = SelectionPreviousMarkMask,
            MarkTarget = MarkTarget,
            MarkDeadline = MarkDeadline,
            RoomFires = RoomFires.ToArray(),
            ProgramPattern = ProgramPattern,
            ProgramStart = ProgramStart,
            ProgramIndex = ProgramIndex,
            ProgramSteps = ProgramSteps,
            BossMoveTarget = BossMoveTarget,
            BossMoveUntil = BossMoveUntil,
            SelectionRoll = SelectionRoll,
            SelectionPhase = SelectionPhase,
            SelectionPrevious = SelectionPrevious,
            SelectionOrdinal = SelectionOrdinal,
            Players = Players.ToArray(),
            Boss = Boss,
            Zones = Zones.ToArray(),
            Events = Events.ToArray(),
            Mode = Mode,
            Elapsed = Elapsed,
            TimeLimit = TimeLimit,
            Tick = TickIndex,
            ReviveCharges = ReviveCharges,
            WipeDeadlineTick = WipeDeadlineTick,
            ReliefFormKey = ReliefFormKey,
            ReliefFormTicks = ReliefFormTicks,
            ReliefSpawns = ReliefSpawns,
            ReliefNextSpawnTick = ReliefNextSpawnTick,
            ReliefBuffUntilTick = ReliefBuffUntilTick,
            ReliefKills = ReliefKills,
            ReliefTotalSpawns = ReliefTotalSpawns,
            RaidBuffStacks = RaidBuffStacks,
            RaidBuffRecharged = RaidBuffRecharged,
            RaidBuffStartTick = RaidBuffStartTick,
            RaidBuffDamageUntilTick = RaidBuffDamageUntilTick,
            RaidBuffInvincibleUntilTick = RaidBuffInvincibleUntilTick,
            RaidBuffUses = RaidBuffUses,
            RaidBuffInterfereUntilTick = RaidBuffInterfereUntilTick,
            RaidBuffGrants = RaidBuffGrants,
            RaidBuffLastGrant = RaidBuffLastGrant,
            SourceFirstMainWait = SourceFirstMainWait, // 2026-11-20 relief drone / raid buffs; the test-only first-wait switch
            BakalLocation = BakalLocation,
            BakalSubRoom = BakalSubRoom,
            DragonFromLoc = DragonFromLoc,
            DragonMoveDoor = DragonMoveDoor,
            BakalMoveDest = BakalMoveDest,
            BakalArrivedTick = BakalArrivedTick,
            BakalLockNoticeTick = BakalLockNoticeTick,
            BakalBuffTickets = BakalBuffTickets,
            BakalBuffShared = BakalBuffShared,
            BakalBuffReady0 = BakalBuffReady0,
            BakalBuffReady1 = BakalBuffReady1,
            BakalBuffReady2 = BakalBuffReady2,
            BakalBuffReady3 = BakalBuffReady3,
            BakalBuffReady4 = BakalBuffReady4,
            BakalImmuneUntil = BakalImmuneUntil,
            BakalDamageUntil = BakalDamageUntil,
            BakalInvincibleUntil = BakalInvincibleUntil,
            BakalBuffGrantA = BakalBuffGrantA,
            BakalBuffGrantB = BakalBuffGrantB,
            BakalBuffGrantTick = BakalBuffGrantTick,
            BakalBuffLastUse = BakalBuffLastUse,
            BakalBuffLastUseTick = BakalBuffLastUseTick,
            BakalBuffUses = BakalBuffUses,
            DragonAction = DragonAction,
            DragonActionTick = DragonActionTick,
            DragonFacing = DragonFacing,
            DragonReady0 = DragonReady0,
            DragonReady1 = DragonReady1,
            DragonNextThink = DragonNextThink,
            DragonTurnReady = DragonTurnReady,
            DragonGaugeLockUntil = DragonGaugeLockUntil,
            DragonBreaks = DragonBreaks,
            DragonVulnUntil = DragonVulnUntil,
            DragonBodyHits = DragonBodyHits,
            SkasaBoomsMade = SkasaBoomsMade,
            SkasaCrackMade = SkasaCrackMade,
            DragonEntryTick = DragonEntryTick,
            DragonDeathTick = DragonDeathTick,
            DragonThinks = DragonThinks,
            SkasaNormals = SkasaNormals,
            SkasaTails = SkasaTails,
            DragonTurns = DragonTurns,
            BakalRoadCleared = BakalRoadCleared,
            BakalEnteredOnce = BakalEnteredOnce,
            BakalTimerStarted = BakalTimerStarted,
            BakalStashed = BakalStashed,
            SkasaLungeFromX = SkasaLungeFromX,
            BakalStash = BakalStash.Clone(),
            SkasaStash = SkasaStash.Clone(), // 2026-11-20 Bakal route / Skasa
            BakalDragon = BakalDragon,
            DragonDeadMask = DragonDeadMask,
            DragonEnteredMask = DragonEnteredMask,
            DragonStashedMask = DragonStashedMask,
            DragonBreaksPacked = DragonBreaksPacked,
            DragonSub = DragonSub,
            DragonSubTick = DragonSubTick,
            DragonSubCount = DragonSubCount,
            DragonAttack0s = DragonAttack0s,
            DragonAttack1s = DragonAttack1s,
            DragonLungeFromX = DragonLungeFromX,
            HismarStash = HismarStash.Clone(),
            SpirazziStash = SpirazziStash.Clone(),
            BakalRetreatCount = BakalRetreatCount,
            BakalRetreatLockUntil = BakalRetreatLockUntil, // round 10 dragons / round 15 retreat
            BakalAccelUntil = BakalAccelUntil,
            BakalAccelStartTick = BakalAccelStartTick,
            BakalAccelCount = BakalAccelCount,
            BakalAccelLastKind = BakalAccelLastKind,
            BakalRoadDoorCode = BakalRoadDoorCode,
            BakalRoadRoomMask = BakalRoadRoomMask,
            SkasaDives = SkasaDives,
            SkasaMarkTarget = SkasaMarkTarget,
            SkasaMarkEvades = SkasaMarkEvades,
            SkasaMarkHits = SkasaMarkHits,
            SkasaMarkX = SkasaMarkX,
            SkasaMarkY = SkasaMarkY,
            SkasaDiveFromX = SkasaDiveFromX,
            SkasaDiveFromY = SkasaDiveFromY, // round 19 공략 가속 / walking routes / Skasa dive
            SpzFbReady = SpzFbReady,
            SpzSsReady = SpzSsReady,
            SpzFbWin = SpzFbWin,
            SpzFbWinMask = SpzFbWinMask,
            SpzFbs = SpzFbs,
            SpzSss = SpzSss,
            SpzSsSpout = SpzSsSpout,
            SpzFbFromY = SpzFbFromY,
            SpzSsFromX = SpzSsFromX,
            SpzSsFromY = SpzSsFromY,
            SpzSsToX = SpzSsToX,
            SpzSsToY = SpzSsToY,
            SpzSsMgrX = SpzSsMgrX,
            SpzSsMgrY = SpzSsMgrY,
            SpzSsPullMask = SpzSsPullMask, // round 22 Spirazzi FBreath / SwampSock (+ round 23 pull mask)
            HismarBossMap = HismarBossMap,
            HismarGate0 = HismarGate0,
            HismarGate1 = HismarGate1,
            HismarRcProc = HismarRcProc,
            HismarRcProcTick = HismarRcProcTick,
            HismarRcStoneTime = HismarRcStoneTime,
            HismarRcCount = HismarRcCount,
            HismarRcWaitTick = HismarRcWaitTick,
            HismarRcAllTick = HismarRcAllTick,
            HismarRcWin = HismarRcWin,
            HismarRcWinMask = HismarRcWinMask,
            HismarRcAllMask = HismarRcAllMask,
            HismarRcRevive = HismarRcRevive,
            HismarRcs = HismarRcs,
            HismarRcEscapes = HismarRcEscapes,
            HismarRcAllHits = HismarRcAllHits,
            HismarRcFromX = HismarRcFromX,
            HismarRcFromY = HismarRcFromY, // round 22 Hismar RoarCenter / second arena (RaidSimulation.HismarRoarCenter.cs)
            MonsterPose = (int[])MonsterPoseState.Clone(), // 2026-11-30 snapshot v80 (RaidMonsterPose.cs)
            BakalAiVar = (int[])BakalAiVar.Clone(), // 2026-11-30 snapshot v82 (v83: 128 ints)
            BakalObjLive = BakalObjPacked(), // 2026-11-30 snapshot v83: live Bakal objects (slot + Stride ints each)
            ErgonAiVar = (int[])ErgonAiVar.Clone(), // 2026-12-11 snapshot v118: 은자 에르곤 AI / proc state
            ErgonP2Var = (int[])ErgonP2Var.Clone(), // 2026-12-12 snapshot v122: 은자 에르곤 phase 2 (RaidSimulation.ErgonP2.cs)
            ErgonObjLive = ErgonObjPacked(), // 2026-12-11 snapshot v118: live Ergon objects (slot + Stride ints each)
            ErgonOccLive = ErgonOccPacked(), // 2026-12-11 snapshot v121: live quakeoccupation rows (slot + Stride ints each, RaidSimulation.ErgonField.cs)
            BakalMainVar = (int[])BakalMainVar.Clone(), // 2026-12-01 snapshot v84: Bakal main-pattern state
            AllianceShare = (int[])(AllianceShare
                ?? new int[AllianceShareLen]).Clone(), // 2026-12-06 snapshot v94: alliance HP share (RaidSimulation.AllianceShare.cs)
            Interfere = (int[])(Interfere
                ?? new int[InterfereRules.Len]).Clone(), // 2026-12-06 snapshot v95: 12-seat interfere roster (RaidSimulation.Interfere.cs)
            NabelShare = (int[])(NabelShare
                ?? new int[NabelShareLen]).Clone(), // 2026-12-06 snapshot v96: Nabel boss HP share (RaidSimulation.NabelShare.cs)
            Training = (int[])(Training ?? new int[TrainingLen]).Clone(), // 2026-12-09 snapshot v98: 수련의 방 summon / clock state (RaidSimulation.Training.cs)
            BakalBossRoom = BakalBossRoom, // 2026-12-01 snapshot v85: the room Bakal is in (RaidSimulation.Rooms.cs)
            DragonVar = (int[])DragonVar.Clone(), // 2026-11-22 BAKAL-VARIETY round 1 (RaidSimulation.BakalVariety.cs)
            HismarGp = (float[])HismarGp.Clone(),
            HismarGpN = HismarGpN, // 2026-12-03 Hismar GaugePlusArea store (RaidSimulation.HismarBerserk.cs)
            HismarRoarTime = HismarRoarTime,
            HismarRoars = HismarRoars,
            HismarStoneWarns = HismarStoneWarns,
            HismarStoneExps = HismarStoneExps,
            HismarR23Touches = HismarR23Touches, // round 23 Hismar stone area / Roar (RaidSimulation.HismarRound23.cs)
            DragonGrabMask = DragonGrabMask,
            DragonGrabStage = DragonGrabStage,
            DragonGrabTick = DragonGrabTick,
            DragonGrabDir = DragonGrabDir,
            DragonGrabs = DragonGrabs,
            HismarKoRotate = HismarKoRotate,
            HismarWeReady = HismarWeReady,
            HismarWeCount = HismarWeCount,
            HismarFcReady = HismarFcReady,
            HismarFcTarget = HismarFcTarget,
            HismarFcHit = HismarFcHit,
            HismarWes = HismarWes,
            HismarFcs = HismarFcs,
            SpzLrReady = SpzLrReady,
            SpzBbReady = SpzBbReady,
            SpzGmArmed = SpzGmArmed,
            SpzGmHitMask = SpzGmHitMask,
            SpzBbArmed = SpzBbArmed,
            SpzBbHitMask = SpzBbHitMask,
            SpzGmWin = SpzGmWin,
            SpzGmWinMask = SpzGmWinMask,
            SpzGmRings = SpzGmRings,
            SpzBbPending = SpzBbPending,
            SpzLrs = SpzLrs,
            SpzBbs = SpzBbs,
            SpzGmEvades = SpzGmEvades,
            DragonGrabX = DragonGrabX,
            DragonGrabY = DragonGrabY,
            DragonGrabZ = DragonGrabZ,
            HismarGmX = HismarGmX,
            HismarGmY = HismarGmY,
            HismarFcDummyX = HismarFcDummyX,
            HismarFcFromX = HismarFcFromX,
            HismarFcFromY = HismarFcFromY,
            SpzSafeX0 = SpzSafeX0,
            SpzSafeY0 = SpzSafeY0,
            SpzSafeX1 = SpzSafeX1,
            SpzSafeY1 = SpzSafeY1,
            SpzGmR = SpzGmR,
            SpzGmX = SpzGmX,
            SpzGmY = SpzGmY, // round 21 dragon gimmicks (RaidSimulation.DragonGimmicks21.cs)
            SkasaDiveReady = SkasaDiveReady,
            HismarKoReady = HismarKoReady,
            HismarKoTarget = HismarKoTarget,
            HismarKoCaught = HismarKoCaught,
            HismarKoSucceeded = HismarKoSucceeded,
            HismarKoFails = HismarKoFails,
            HismarKoNextCatch = HismarKoNextCatch,
            SpirazziBreathReady = SpirazziBreathReady,
            SpirazziBreathArmed = SpirazziBreathArmed,
            SpirazziBreathHitMask = SpirazziBreathHitMask,
            SpirazziBreathExtra = SpirazziBreathExtra,
            SpirazziBreathEvades = SpirazziBreathEvades,
            SpirazziBreaths = SpirazziBreaths,
            SpirazziBreathNextExtra = SpirazziBreathNextExtra,
            SpirazziBreathExtraLeft = SpirazziBreathExtraLeft,
            HismarKoTx = HismarKoTx,
            HismarKoTy = HismarKoTy,
            HismarKoUx = HismarKoUx,
            HismarKoUy = HismarKoUy,
            HismarKoFromX = HismarKoFromX,
            HismarKoFromY = HismarKoFromY,
            SpirazziBreathX = SpirazziBreathX,
            SpirazziBreathY = SpirazziBreathY, // round 20 dragon gimmicks / Skasa dive cooltime
            PhaseTransitionStartTick = PhaseTransitionStartTick,
            AutoBuffs = AutoBuffs,
            IntroEnabled = IntroEnabled,
            NetworkPatternGate = NetworkPatternGate,
            PendingPattern = PendingPattern,
            PendingPatternTick = PendingPatternTick,
            InitialSeed = _initialSeed,
            Random = _random,
            Accumulator = _accumulator,
            PatternRemaining = _patternRemaining,
            NextZoneId = _nextZoneId,
            LastPattern = _lastPattern,
            HitRecords = _hitTargets.OrderBy(p => p.Key)
                .Select(p => new RaidHitRecord { Zone = p.Key, Targets = p.Value.OrderBy(i => i).ToArray() })
                .ToArray(),
            Buffers = Players.Select(p => (float[])_inputBuffers[p.Id].Clone()).ToArray(),
            LastBasic = Players.Select(p => _lastBasicTimes[p.Id]).ToArray(),
            LastFrenzy = Players.Select(p => _lastBasicFrenzy[p.Id]).ToArray(),
            RunBlocked = Players.Select(p => _runBlocked[p.Id]).ToArray()
        };

        public static RaidSimulation Restore(RaidCheckpoint c)
        {
            var s = new RaidSimulation(c.Players.Length, unchecked((int)c.InitialSeed));
            s.ContentId = c.ContentId;
            s.NabelStage = c.NabelStage;
            s.NabelTransitionUntil = c.NabelTransitionUntil;
            s.NabelCoop = c.NabelCoop.Clone();
            s.NabelBossPhase = c.NabelBossPhase;
            s.NabelPhaseTransitionStartTick = c.NabelPhaseTransitionStartTick;
            s.NabelPhaseTransitionUntil = c.NabelPhaseTransitionUntil;
            s.NabelObjectives = c.NabelObjectives.ToList();
            s.EldirObjects = c.EldirObjects.ToList();
            s.NabelMechanicKind = c.NabelMechanicKind;
            s.NabelMechanicStartTick = c.NabelMechanicStartTick;
            s.NabelMechanicEndTick = c.NabelMechanicEndTick;
            s.NabelMechanicNextPulse = c.NabelMechanicNextPulse;
            s.NabelMechanicProgress = c.NabelMechanicProgress;
            s.NabelMechanicRequired = c.NabelMechanicRequired;
            s.NabelMechanicTargetId = c.NabelMechanicTargetId;
            s.NabelMechanicPulse = c.NabelMechanicPulse;
            s.NabelVulnerableUntilTick = c.NabelVulnerableUntilTick;
            s.AnimaScreenOpenerTick = c.AnimaScreenOpenerTick;
            s.AnimaScreenAngle = c.AnimaScreenAngle;
            s.AnimaScreenBossFrom = c.AnimaScreenBossFrom;
            s.AnimaScreenBossTo = c.AnimaScreenBossTo;
            s.Anima2Proc = c.Anima2Proc;
            s.Anima2Base6 = c.Anima2Base6;
            s.Anima2Base7 = c.Anima2Base7;
            s.Anima2Base8 = c.Anima2Base8;
            s.Anima2Base9 = c.Anima2Base9;
            s.Anima2Base12 = c.Anima2Base12;
            s.Anima2Base15 = c.Anima2Base15;
            s.Anima2Base17 = c.Anima2Base17;
            s.Anima2MidReady = c.Anima2MidReady;
            s.Anima2HighReady = c.Anima2HighReady;
            s.Anima2AttackCnt = c.Anima2AttackCnt;
            s.Anima2MidCnt = c.Anima2MidCnt;
            s.Anima2HighCnt = c.Anima2HighCnt;
            s.Anima2LowArray = c.Anima2LowArray;
            s.Anima2MidArray = c.Anima2MidArray;
            s.Anima2HighArray = c.Anima2HighArray;
            s.Anima2Run = c.Anima2Run;
            s.Anima2RunTick = c.Anima2RunTick;
            s.Anima2RunSeen = c.Anima2RunSeen;
            s.Anima2Pick = c.Anima2Pick;
            s.Anima2GroggyBonus = c.Anima2GroggyBonus;
            s.Anima2GroggyLoopTick = c.Anima2GroggyLoopTick;
            s.Anima2RemainMs = c.Anima2RemainMs;
            s.Anima2Cus00Count = c.Anima2Cus00Count;
            s.Anima2LowPicks = c.Anima2LowPicks;
            s.Anima2MidPicks = c.Anima2MidPicks;
            s.Anima2HighPicks = c.Anima2HighPicks;
            s.Anima2Unbuilt = c.Anima2Unbuilt;
            s.Anima2LastAttack = c.Anima2LastAttack;
            s.Anima2LowI = c.Anima2LowI != null && c.Anima2LowI.Length == RaidSimulation.A2ICount
                ? (int[])c.Anima2LowI.Clone()
                : RaidSimulation.NewAnima2LowI();
            s.Anima2LowF = c.Anima2LowF != null && c.Anima2LowF.Length == RaidSimulation.A2FCount
                ? (float[])c.Anima2LowF.Clone()
                : new float[RaidSimulation.A2FCount]; // v211; v212
            s.NabelCorridor = c.NabelCorridor;
            s.NabelCorridorStartTick = c.NabelCorridorStartTick;
            s.NabelCorridorClearTick = c.NabelCorridorClearTick;
            s.NabelCorridorNext = c.NabelCorridorNext;
            s.NabelEntryCorridor = c.NabelEntryCorridor;
            s.NabelDungeonStep = c.NabelDungeonStep;
            s.NabelCellClearedMask = c.NabelCellClearedMask;
            s.NabelBossRoomCleared = c.NabelBossRoomCleared;
            s.NabelLocation = c.NabelLocation;
            s.NabelFieldClearedMask = c.NabelFieldClearedMask;
            s.NabelRaidDamageStacks = c.NabelRaidDamageStacks;
            s.NabelRetreatCount = c.NabelRetreatCount;
            s.AnimaMidReadyTick = c.AnimaMidReadyTick;
            s.AnimaHighReadyTick = c.AnimaHighReadyTick;
            s.AnimaHighCount = c.AnimaHighCount;
            s.AnimaMidOrder = c.AnimaMidOrder;
            s.AnimaMidIndex = c.AnimaMidIndex;
            s.AnimaAtt2GroggyUntil = c.AnimaAtt2GroggyUntil;
            s.EldirGroggyUntil = c.EldirGroggyUntil;
            s.EldirGroggyRatePct = c.EldirGroggyRatePct;
            s.ProtoMain = c.ProtoMain;
            s.ProtoMainReadyTick = c.ProtoMainReadyTick;
            s.ProtoMainArmed = c.ProtoMainArmed;
            s.ProtoAiPick = c.ProtoAiPick;
            s.ProtoMainRunning = c.ProtoMainRunning;
            s.ProtoMainStopTick = c.ProtoMainStopTick;
            s.ProtoMapOutTick = c.ProtoMapOutTick;
            s.ProtoMainStarts = c.ProtoMainStarts;
            s.ProtoNormalReady = (int[])c.ProtoNormalReady.Clone();
            s.ProtoNormalStarts = (int[])c.ProtoNormalStarts.Clone();
            s.ProtoNormalThinks = c.ProtoNormalThinks;
            s.ProtoNormalCooltimeWaits = c.ProtoNormalCooltimeWaits;
            s.ProtoNormalUnbuilt = c.ProtoNormalUnbuilt;
            s.ProtoNsGroup = c.ProtoNsGroup;
            s.ProtoNsAction = c.ProtoNsAction;
            s.ProtoNsTick = c.ProtoNsTick;
            s.ProtoNsDone = c.ProtoNsDone;
            s.ProtoNsFacing = c.ProtoNsFacing;
            s.ProtoAttMode = c.ProtoAttMode;
            s.ProtoNsHits = c.ProtoNsHits;
            s.ProtoNsRepOn = c.ProtoNsRepOn;
            s.ProtoNsCount = c.ProtoNsCount;
            s.ProtoNsBase = c.ProtoNsBase;
            s.ProtoNsTarget = c.ProtoNsTarget;
            s.ProtoNsParries = c.ProtoNsParries;
            s.ProtoParryEnable = c.ProtoParryEnable;
            s.ProtoParryCoolEnd = c.ProtoParryCoolEnd;
            s.ProtoParryProc = c.ProtoParryProc;
            s.ProtoParryBase14 = c.ProtoParryBase14;
            s.ProtoParryBase15 = c.ProtoParryBase15;
            s.ProtoParrying = c.ProtoParrying;
            s.ProtoMvOn = c.ProtoMvOn;
            s.ProtoMvType = c.ProtoMvType;
            s.ProtoMvFlags = c.ProtoMvFlags;
            s.ProtoMvStart = c.ProtoMvStart;
            s.ProtoMvLen = c.ProtoMvLen;
            s.ProtoMvTrace = c.ProtoMvTrace;
            s.ProtoNsZ = c.ProtoNsZ;
            s.ProtoMvFromZ = c.ProtoMvFromZ;
            s.ProtoMvToZ = c.ProtoMvToZ;
            s.ProtoMvPeak = c.ProtoMvPeak;
            s.ProtoMvFrom = c.ProtoMvFrom;
            s.ProtoMvTo = c.ProtoMvTo;
            s.ProtoDaSeats = c.ProtoDaSeats;
            s.ProtoDaB19 = c.ProtoDaB19;
            s.ProtoDaN19 = c.ProtoDaN19;
            s.ProtoSpSaved = c.ProtoSpSaved;
            s.ProtoSpCase = c.ProtoSpCase;
            s.ProtoSpIn = c.ProtoSpIn;
            s.ProtoSpTrig = c.ProtoSpTrig;
            s.ProtoSpB6 = c.ProtoSpB6;
            s.ProtoSpB7 = c.ProtoSpB7;
            s.ProtoSpB8 = c.ProtoSpB8;
            s.ProtoSpHomOn = c.ProtoSpHomOn;
            s.ProtoSpHomTarget = c.ProtoSpHomTarget;
            s.ProtoSpHomStart = c.ProtoSpHomStart;
            s.ProtoSpHomNext = c.ProtoSpHomNext;
            s.ProtoSpHomSpeed = c.ProtoSpHomSpeed;
            s.ProtoSpHomAccel = c.ProtoSpHomAccel;
            s.ProtoSpHomD2 = c.ProtoSpHomD2;
            s.ProtoSpVx = c.ProtoSpVx;
            s.ProtoSpVy = c.ProtoSpVy;
            s.ProtoCfDelay0 = c.ProtoCfDelay0;
            s.ProtoCfDelay2 = c.ProtoCfDelay2;
            s.ProtoCfDelayDone = c.ProtoCfDelayDone;
            s.ProtoDdCount = c.ProtoDdCount;
            s.ProtoDdOnce = c.ProtoDdOnce;
            s.ProtoDdInterval = c.ProtoDdInterval;
            s.ProtoDdAngle = c.ProtoDdAngle;
            s.ProtoDdX = c.ProtoDdX;
            s.ProtoDdY = c.ProtoDdY;
            s.ProtoDdTerm = c.ProtoDdTerm;
            s.ProtoIsSeats = c.ProtoIsSeats;
            s.ProtoOlCastEnd = c.ProtoOlCastEnd;
            s.ProtoOlProcT1 = c.ProtoOlProcT1;
            s.ProtoOlAngle = c.ProtoOlAngle;
            s.ProtoSdNum = c.ProtoSdNum;
            s.ProtoSdSeat = c.ProtoSdSeat;
            s.ProtoSdDir = c.ProtoSdDir;
            s.ProtoSdAngle = c.ProtoSdAngle;
            s.ProtoSdDistX = c.ProtoSdDistX;
            s.ProtoSdDistY = c.ProtoSdDistY;
            s.ProtoFzCount = c.ProtoFzCount;
            s.ProtoFzProc = c.ProtoFzProc;
            s.ProtoFzT4Base = c.ProtoFzT4Base;
            s.ProtoFzDelay29 = c.ProtoFzDelay29;
            s.ProtoFzCastEnd = c.ProtoFzCastEnd;
            s.ProtoFzCastState = c.ProtoFzCastState;
            s.ProtoFzCastLeft = c.ProtoFzCastLeft;
            s.ProtoFzUi = c.ProtoFzUi;
            s.ProtoFzNeutLimit = c.ProtoFzNeutLimit;
            s.ProtoFzSkillOff = c.ProtoFzSkillOff;
            s.ProtoFzHeld = c.ProtoFzHeld;
            s.ProtoFzSuccesses = c.ProtoFzSuccesses;
            s.ProtoFzFails = c.ProtoFzFails;
            s.ProtoFzCaught = c.ProtoFzCaught;
            s.ProtoFzStrikes = c.ProtoFzStrikes;
            s.ProtoTcNum = c.ProtoTcNum;
            s.ProtoTcSeat = c.ProtoTcSeat;
            s.ProtoTcNext = c.ProtoTcNext;
            s.ProtoTcTimerEnd = c.ProtoTcTimerEnd;
            s.ProtoTcProc = c.ProtoTcProc;
            s.ProtoTcB7 = c.ProtoTcB7;
            s.ProtoTcB8 = c.ProtoTcB8;
            s.ProtoTcB11 = c.ProtoTcB11;
            s.ProtoTcCastState = c.ProtoTcCastState;
            s.ProtoTcCastEnd = c.ProtoTcCastEnd;
            s.ProtoTcCastLeft = c.ProtoTcCastLeft;
            s.ProtoTcUi = c.ProtoTcUi;
            s.ProtoTcPenalty = c.ProtoTcPenalty;
            s.ProtoTcRandom = c.ProtoTcRandom;
            s.ProtoTcDir = c.ProtoTcDir;
            s.ProtoTcLaserAngle = c.ProtoTcLaserAngle;
            s.ProtoTcRep = c.ProtoTcRep;
            s.ProtoTcB1 = c.ProtoTcB1;
            s.ProtoTcN1 = c.ProtoTcN1;
            s.ProtoTcB2 = c.ProtoTcB2;
            s.ProtoTcN2 = c.ProtoTcN2;
            s.ProtoTcAtkMask = c.ProtoTcAtkMask;
            s.ProtoTcAtkEnd = c.ProtoTcAtkEnd;
            s.ProtoTcMoveMask = c.ProtoTcMoveMask;
            s.ProtoTcMoveEnd = c.ProtoTcMoveEnd;
            s.ProtoTcAlive = c.ProtoTcAlive;
            s.ProtoTcHeld = c.ProtoTcHeld;
            s.ProtoTcSuccesses = c.ProtoTcSuccesses;
            s.ProtoTcFails = c.ProtoTcFails;
            s.ProtoTcBroken = c.ProtoTcBroken;
            s.ProtoTcParries = c.ProtoTcParries;
            s.ProtoTcPenaltyFires = c.ProtoTcPenaltyFires;
            s.ProtoTcMapOuts = c.ProtoTcMapOuts;
            s.ProtoTcAngle = c.ProtoTcAngle;
            s.EldirMain = c.EldirMain;
            s.EldirMainCount = c.EldirMainCount;
            s.EldirMainReadyTick = c.EldirMainReadyTick;
            s.EldirMainArmed = c.EldirMainArmed;
            s.EldirMainRearmTick = c.EldirMainRearmTick;
            s.EldirAiPick = c.EldirAiPick;
            s.EldirGetOutTick = c.EldirGetOutTick;
            s.EldirTPulseSkips = c.EldirTPulseSkips;
            s.EldirNormalReady = c.EldirNormalReady != null && c.EldirNormalReady.Length == 9
                ? (int[])c.EldirNormalReady.Clone()
                : new int[9];
            s.EldirNormalUntil = c.EldirNormalUntil;
            s.EldirNormalThinks = c.EldirNormalThinks;
            s.EldirNormalCooltimeWaits = c.EldirNormalCooltimeWaits;
            s.EldirNormalStarts = c.EldirNormalStarts != null && c.EldirNormalStarts.Length == 9
                ? (int[])c.EldirNormalStarts.Clone()
                : new int[9];
            s.EldirNormalAttack = c.EldirNormalAttack;
            s.EldirBuPhase = c.EldirBuPhase;
            s.EldirBuPhaseTick = c.EldirBuPhaseTick;
            s.EldirBuildOrder = c.EldirBuildOrder;
            s.EldirBuildCount = c.EldirBuildCount;
            s.EldirBuFacing = c.EldirBuFacing;
            s.EldirBuDest = c.EldirBuDest;
            s.EldirPuPhase = c.EldirPuPhase;
            s.EldirPuPhaseTick = c.EldirPuPhaseTick;
            s.EldirPuType = c.EldirPuType;
            s.EldirPuFacing = c.EldirPuFacing;
            s.EldirPatternOrder = c.EldirPatternOrder;
            s.EldirPuDest = c.EldirPuDest;
            s.EldirDlPhase = c.EldirDlPhase;
            s.EldirDlPhaseTick = c.EldirDlPhaseTick;
            s.EldirDlFacing = c.EldirDlFacing;
            s.EldirDlSignalUntil = c.EldirDlSignalUntil;
            s.EldirDlDest = c.EldirDlDest;
            s.EldirSpStartTick = c.EldirSpStartTick;
            s.EldirDmPhase = c.EldirDmPhase;
            s.EldirDmPhaseTick = c.EldirDmPhaseTick;
            s.EldirDmFacing = c.EldirDmFacing;
            s.EldirDmDest = c.EldirDmDest;
            s.EldirDaPhase = c.EldirDaPhase;
            s.EldirDaPhaseTick = c.EldirDaPhaseTick;
            s.EldirDaFacing = c.EldirDaFacing;
            s.EldirDaLoopTick = c.EldirDaLoopTick;
            s.EldirDaNext = c.EldirDaNext;
            s.EldirDaCount = c.EldirDaCount;
            s.EldirDaDest = c.EldirDaDest;
            s.EldirDaCentre = c.EldirDaCentre;
            s.EldirSpBranch = c.EldirSpBranch;
            s.EldirSpType = c.EldirSpType;
            s.EldirSpX = c.EldirSpX;
            s.EldirSpY = c.EldirSpY;
            s.EldirNormalUnbuilt = c.EldirNormalUnbuilt;
            s.EldirBuildTick = c.EldirBuildTick;
            s.EldirDroneCall = c.EldirDroneCall;
            s.EldirDataGauge = c.EldirDataGauge;
            s.EldirSecLevel = c.EldirSecLevel;
            s.EldirStructureSkips = c.EldirStructureSkips;
            s.EldirNextId = c.EldirNextId;
            s.AnimaHighOrder = c.AnimaHighOrder;
            s.AnimaAiPick = c.AnimaAiPick;
            s.AnimaAiRun = c.AnimaAiRun;
            s.AnimaLowOrder = c.AnimaLowOrder;
            s.AnimaLowIndex = c.AnimaLowIndex;
            s.AnimaLowUntil = c.AnimaLowUntil;
            s.NabelNeutralizeCount = c.NabelNeutralizeCount;
            s.NabelRetreatLockUntil = c.NabelRetreatLockUntil;
            s.NabelBossWeakenStacks = c.NabelBossWeakenStacks;
            s.BakalPreludeEnabled = c.BakalPreludeEnabled;
            s.BakalPrelude = c.BakalPrelude;
            s.BakalGateOpen = c.BakalGateOpen;
            s.BakalPreludeRoom = c.BakalPreludeRoom;
            s.BakalDungeonMoveTick = c.BakalDungeonMoveTick;
            s.EncounterIntroStartTick = c.EncounterIntroStartTick;
            s.BakalDoorCountdownStartTick = c.BakalDoorCountdownStartTick;
            s.BakalRoomMoveTick = c.BakalRoomMoveTick;
            s.BakalRoomArrivedTick = c.BakalRoomArrivedTick;
            s.NabelMode = c.NabelMode;
            s.NabelModeCount = c.NabelModeCount;
            s.NabelModeStartTick = c.NabelModeStartTick;
            s.NabelModeChangeUntil = c.NabelModeChangeUntil;
            s.NabelModeStage = c.NabelModeStage;
            s.NabelNextNormalTick = c.NabelNextNormalTick;
            s.NabelMainStartTick = c.NabelMainStartTick;
            s.NabelLastNormal = c.NabelLastNormal;
            s.NabelMainStartHp = c.NabelMainStartHp;
            s.NabelMovePlan = (float[])(c.NabelMovePlan ?? Array.Empty<float>()).Clone();
            s.BossMoveSpeed = c.BossMoveSpeed;
            s.NabelBodyClip = c.NabelBodyClip;
            s.NabelBodyClipTick = c.NabelBodyClipTick;
            s.NabelNormalReadyTick = (int[])(c.NabelNormalReadyTick ?? new int[4]).Clone();
            s.NabelBossZ = c.NabelBossZ;
            s.NabelBossFacing = c.NabelBossFacing;

            if (c.NmF != null && c.NmF.Length == 6)
            {
                s.nmFromX = c.NmF[0];
                s.nmFromY = c.NmF[1];
                s.nmFromZ = c.NmF[2];
                s.nmToX = c.NmF[3];
                s.nmToY = c.NmF[4];
                s.nmToZ = c.NmF[5];
            }

            if (c.NmI != null && c.NmI.Length == 3)
            {
                s.nmStart = c.NmI[0];
                s.nmEnd = c.NmI[1];
                s.nmAccel = c.NmI[2];
            }

            s.NabelPendingCores = new System.Collections.Generic.List<float>(c.NabelPendingCores ?? Array.Empty<float>());
            s.NabelActionEndTick = c.NabelActionEndTick;
            s.NabelNextThinkTick = c.NabelNextThinkTick;
            s.NabelClearBranchTick = c.NabelClearBranchTick;
            s.NabelClearParrier = c.NabelClearParrier;

            if (c.NabelCast != null && c.NabelCast.Length == 4)
            {
                s.NabelCastStartTick = c.NabelCast[0];
                s.NabelCastTicks = c.NabelCast[1];
                s.NabelCastColor = c.NabelCast[2];
                s.NabelCastName = c.NabelCast[3];
            }

            s.NabelBuildings = new List<float>(c.NabelBuildings ?? Array.Empty<float>());
            s.NabelM2 = c.NabelM2 != null && c.NabelM2.Length == 11 ? (int[])c.NabelM2.Clone() : NewM2();
            s.NabelM0 = c.NabelM0 != null && c.NabelM0.Length == 14 ? (int[])c.NabelM0.Clone() : NewM0();
            s.NabelM0Pillar = c.NabelM0Pillar != null && c.NabelM0Pillar.Length == 12 ? (int[])c.NabelM0Pillar.Clone() : new int[12];
            s.NabelM0Obj = new List<float>(c.NabelM0Obj ?? Array.Empty<float>());
            s.NabelSpheres = new List<float>(c.NabelSpheres ?? Array.Empty<float>());

            if (c.NabelSphereQ != null && c.NabelSphereQ.Length == s.NabelSphereQ.Length)
            {
                s.NabelSphereQ = (int[])c.NabelSphereQ.Clone();
            }

            s.NabelSphereNext = c.NabelSphereNext != null ? (int[])c.NabelSphereNext.Clone() : new int[0];
            s.NabelM0Safe = c.NabelM0Safe != null ? (int[])c.NabelM0Safe.Clone() : new int[0];
            s.NabelBan = c.NabelBan != null ? (int[])c.NabelBan.Clone() : new int[0];
            s.NabelBanF = c.NabelBanF != null ? (float[])c.NabelBanF.Clone() : new float[0];
            s.NabelBanBoss = c.NabelBanBoss != null && c.NabelBanBoss.Length == 2 * RaidSimulation.BanBossN
                ? (int[])c.NabelBanBoss.Clone()
                : s.NabelBanBoss;
            s.NabelBanBossF = c.NabelBanBossF != null && c.NabelBanBossF.Length == 2 * RaidSimulation.BanBossFN
                ? (float[])c.NabelBanBossF.Clone()
                : s.NabelBanBossF;
            s.NabelM2Obj = new List<float>(c.NabelM2Obj ?? Array.Empty<float>());
            s.NabelM2Carry = c.NabelM2Carry != null ? (int[])c.NabelM2Carry.Clone() : new int[0];
            s.NabelN3 = c.NabelN3 != null && c.NabelN3.Length == 3 ? (int[])c.NabelN3.Clone() : new[] { -1, 0, 0 };
            s.NabelSafeSince = (int[])(c.NabelSafeSince ?? new int[0]).Clone();
            s.NabelBossWeakUntilTick = c.NabelBossWeakUntilTick;
            s.NabelMid = c.NabelMid != null && c.NabelMid.Length == 6 ? (int[])c.NabelMid.Clone() : NewMid();
            s.NabelHeat = c.NabelHeat != null && c.NabelHeat.Length == 3 ? (int[])c.NabelHeat.Clone() : new[] { -1, 0, 0 };
            s.NabelClearQ = c.NabelClearQ != null && c.NabelClearQ.Length == 13 ? (int[])c.NabelClearQ.Clone() : NewClearQ();
            s.NabelP1Wx = c.NabelP1Wx != null && c.NabelP1Wx.Length == WxLen ? (int[])c.NabelP1Wx.Clone() : NewP1Wx();
            s.Players = c.Players.ToList();
            s.Boss = c.Boss;
            s.Zones = c.Zones.ToList();
            s.Events = c.Events.ToList();
            s.NextRoomMarkTick = c.NextRoomMarkTick;
            s.PendingRoomMarkTick = c.PendingRoomMarkTick;
            s.RoomSelectionRoll = c.RoomSelectionRoll;
            s.RoomSelectionAliveMask = c.RoomSelectionAliveMask;
            s.RoomSelectionPreviousMarkMask = c.RoomSelectionPreviousMarkMask;
            s.MarkTargets = c.MarkTargets;
            s.PreviousMarkMask = c.PreviousMarkMask;
            s.SelectionAliveMask = c.SelectionAliveMask;
            s.SelectionPreviousMarkMask = c.SelectionPreviousMarkMask;
            s.RoomsEnabled = c.RoomsEnabled;
            s.MarkTarget = c.MarkTarget;
            s.MarkDeadline = c.MarkDeadline;
            s.RoomFires = c.RoomFires.ToList();
            s.ProgramPattern = c.ProgramPattern;
            s.ProgramStart = c.ProgramStart;
            s.ProgramIndex = c.ProgramIndex;
            s.ProgramSteps = c.ProgramSteps;
            s.BossMoveTarget = c.BossMoveTarget;
            s.BossMoveUntil = c.BossMoveUntil;
            s.Mode = c.Mode;
            s.Elapsed = c.Elapsed;
            s.TimeLimit = c.TimeLimit;
            s.TickIndex = c.Tick;
            s.AutoBuffs = c.AutoBuffs;
            s.IntroEnabled = c.IntroEnabled;
            s.PhaseTransitionStartTick = c.PhaseTransitionStartTick;
            s.ReviveCharges = c.ReviveCharges;
            s.WipeDeadlineTick = c.WipeDeadlineTick;
            s.ReliefFormKey = c.ReliefFormKey;
            s.ReliefFormTicks = c.ReliefFormTicks;
            s.ReliefSpawns = c.ReliefSpawns;
            s.ReliefNextSpawnTick = c.ReliefNextSpawnTick;
            s.ReliefBuffUntilTick = c.ReliefBuffUntilTick;
            s.ReliefKills = c.ReliefKills;
            s.ReliefTotalSpawns = c.ReliefTotalSpawns;
            s.RaidBuffStacks = c.RaidBuffStacks;
            s.RaidBuffRecharged = c.RaidBuffRecharged;
            s.RaidBuffStartTick = c.RaidBuffStartTick;
            s.RaidBuffDamageUntilTick = c.RaidBuffDamageUntilTick;
            s.RaidBuffInvincibleUntilTick = c.RaidBuffInvincibleUntilTick;
            s.RaidBuffUses = c.RaidBuffUses;
            s.RaidBuffInterfereUntilTick = c.RaidBuffInterfereUntilTick;
            s.RaidBuffGrants = c.RaidBuffGrants;
            s.RaidBuffLastGrant = c.RaidBuffLastGrant;
            s.SourceFirstMainWait = c.SourceFirstMainWait; // 2026-11-20 relief drone / raid buffs
            s.BakalLocation = c.BakalLocation;
            s.BakalSubRoom = c.BakalSubRoom;
            s.DragonFromLoc = c.DragonFromLoc;
            s.DragonMoveDoor = c.DragonMoveDoor;
            s.BakalMoveDest = c.BakalMoveDest;
            s.BakalArrivedTick = c.BakalArrivedTick;
            s.BakalLockNoticeTick = c.BakalLockNoticeTick;
            s.BakalBuffTickets = c.BakalBuffTickets;
            s.BakalBuffShared = c.BakalBuffShared;
            s.BakalBuffReady0 = c.BakalBuffReady0;
            s.BakalBuffReady1 = c.BakalBuffReady1;
            s.BakalBuffReady2 = c.BakalBuffReady2;
            s.BakalBuffReady3 = c.BakalBuffReady3;
            s.BakalBuffReady4 = c.BakalBuffReady4;
            s.BakalImmuneUntil = c.BakalImmuneUntil;
            s.BakalDamageUntil = c.BakalDamageUntil;
            s.BakalInvincibleUntil = c.BakalInvincibleUntil;
            s.BakalBuffGrantA = c.BakalBuffGrantA;
            s.BakalBuffGrantB = c.BakalBuffGrantB;
            s.BakalBuffGrantTick = c.BakalBuffGrantTick;
            s.BakalBuffLastUse = c.BakalBuffLastUse;
            s.BakalBuffLastUseTick = c.BakalBuffLastUseTick;
            s.BakalBuffUses = c.BakalBuffUses;
            s.DragonAction = c.DragonAction;
            s.DragonActionTick = c.DragonActionTick;
            s.DragonFacing = c.DragonFacing;
            s.DragonReady0 = c.DragonReady0;
            s.DragonReady1 = c.DragonReady1;
            s.DragonNextThink = c.DragonNextThink;
            s.DragonTurnReady = c.DragonTurnReady;
            s.DragonGaugeLockUntil = c.DragonGaugeLockUntil;
            s.DragonBreaks = c.DragonBreaks;
            s.DragonVulnUntil = c.DragonVulnUntil;
            s.DragonBodyHits = c.DragonBodyHits;
            s.SkasaBoomsMade = c.SkasaBoomsMade;
            s.SkasaCrackMade = c.SkasaCrackMade;
            s.DragonEntryTick = c.DragonEntryTick;
            s.DragonDeathTick = c.DragonDeathTick;
            s.DragonThinks = c.DragonThinks;
            s.SkasaNormals = c.SkasaNormals;
            s.SkasaTails = c.SkasaTails;
            s.DragonTurns = c.DragonTurns;
            s.BakalRoadCleared = c.BakalRoadCleared;
            s.BakalEnteredOnce = c.BakalEnteredOnce;
            s.BakalTimerStarted = c.BakalTimerStarted;
            s.BakalStashed = c.BakalStashed;
            s.SkasaLungeFromX = c.SkasaLungeFromX;
            s.BakalStash = c.BakalStash.Clone();
            s.SkasaStash = c.SkasaStash.Clone(); // 2026-11-20 Bakal route / Skasa
            s.BakalDragon = c.BakalDragon;
            s.DragonDeadMask = c.DragonDeadMask;
            s.DragonEnteredMask = c.DragonEnteredMask;
            s.DragonStashedMask = c.DragonStashedMask;
            s.DragonBreaksPacked = c.DragonBreaksPacked;
            s.DragonSub = c.DragonSub;
            s.DragonSubTick = c.DragonSubTick;
            s.DragonSubCount = c.DragonSubCount;
            s.DragonAttack0s = c.DragonAttack0s;
            s.DragonAttack1s = c.DragonAttack1s;
            s.DragonLungeFromX = c.DragonLungeFromX;
            s.HismarStash = c.HismarStash.Clone();
            s.SpirazziStash = c.SpirazziStash.Clone();
            s.BakalRetreatCount = c.BakalRetreatCount;
            s.BakalRetreatLockUntil = c.BakalRetreatLockUntil; // round 10 dragons / round 15 retreat
            s.BakalAccelUntil = c.BakalAccelUntil;
            s.BakalAccelStartTick = c.BakalAccelStartTick;
            s.BakalAccelCount = c.BakalAccelCount;
            s.BakalAccelLastKind = c.BakalAccelLastKind;
            s.BakalRoadDoorCode = c.BakalRoadDoorCode;
            s.BakalRoadRoomMask = c.BakalRoadRoomMask;
            s.SkasaDives = c.SkasaDives;
            s.SkasaMarkTarget = c.SkasaMarkTarget;
            s.SkasaMarkEvades = c.SkasaMarkEvades;
            s.SkasaMarkHits = c.SkasaMarkHits;
            s.SkasaMarkX = c.SkasaMarkX;
            s.SkasaMarkY = c.SkasaMarkY;
            s.SkasaDiveFromX = c.SkasaDiveFromX;
            s.SkasaDiveFromY = c.SkasaDiveFromY; // round 19
            s.SpzFbReady = c.SpzFbReady;
            s.SpzSsReady = c.SpzSsReady;
            s.SpzFbWin = c.SpzFbWin;
            s.SpzFbWinMask = c.SpzFbWinMask;
            s.SpzFbs = c.SpzFbs;
            s.SpzSss = c.SpzSss;
            s.SpzSsSpout = c.SpzSsSpout;
            s.SpzFbFromY = c.SpzFbFromY;
            s.SpzSsFromX = c.SpzSsFromX;
            s.SpzSsFromY = c.SpzSsFromY;
            s.SpzSsToX = c.SpzSsToX;
            s.SpzSsToY = c.SpzSsToY;
            s.SpzSsMgrX = c.SpzSsMgrX;
            s.SpzSsMgrY = c.SpzSsMgrY;
            s.SpzSsPullMask = c.SpzSsPullMask; // round 22 (+ round 23 pull mask)
            s.HismarBossMap = c.HismarBossMap;
            s.HismarGate0 = c.HismarGate0;
            s.HismarGate1 = c.HismarGate1;
            s.HismarRcProc = c.HismarRcProc;
            s.HismarRcProcTick = c.HismarRcProcTick;
            s.HismarRcStoneTime = c.HismarRcStoneTime;
            s.HismarRcCount = c.HismarRcCount;
            s.HismarRcWaitTick = c.HismarRcWaitTick;
            s.HismarRcAllTick = c.HismarRcAllTick;
            s.HismarRcWin = c.HismarRcWin;
            s.HismarRcWinMask = c.HismarRcWinMask;
            s.HismarRcAllMask = c.HismarRcAllMask;
            s.HismarRcRevive = c.HismarRcRevive;
            s.HismarRcs = c.HismarRcs;
            s.HismarRcEscapes = c.HismarRcEscapes;
            s.HismarRcAllHits = c.HismarRcAllHits;
            s.HismarRcFromX = c.HismarRcFromX;
            s.HismarRcFromY = c.HismarRcFromY; // round 22 Hismar RoarCenter / second arena
            s.MonsterPoseState = c.MonsterPose != null && c.MonsterPose.Length == PoseStateLength
                ? (int[])c.MonsterPose.Clone()
                : NewMonsterPoseState(); // 2026-11-30 v80
            s.BakalAiVar = c.BakalAiVar != null && c.BakalAiVar.Length == BakalAiRules.VLen
                ? (int[])c.BakalAiVar.Clone()
                : NewBakalAiVar(); // 2026-11-30 v82 / v83
            s.BakalObj = BakalObjUnpack(c.BakalObjLive); // 2026-11-30 v83
            s.ErgonAiVar = NewErgonAiVar(); // 2026-12-11 v118; v119 (stage 2) 104 -> 112 slots: an older (shorter) array restores into the first slots

            if (c.ErgonAiVar != null)
            {
                Array.Copy(c.ErgonAiVar, s.ErgonAiVar, Math.Min(c.ErgonAiVar.Length, s.ErgonAiVar.Length));
            }
            s.ErgonObj = ErgonObjUnpack(c.ErgonObjLive); // 2026-12-11 v118
            s.ErgonOcc = ErgonOccUnpack(c.ErgonOccLive); // 2026-12-11 v121 (an older snapshot has none: empty table)
            s.ErgonP2Var = NewErgonP2Var(); // 2026-12-12 v122 (an older snapshot has none: phase 1)

            if (c.ErgonP2Var != null)
            {
                Array.Copy(c.ErgonP2Var, s.ErgonP2Var, Math.Min(c.ErgonP2Var.Length, s.ErgonP2Var.Length));
            }
            s.BakalMainVar = c.BakalMainVar != null && c.BakalMainVar.Length == BakalMainRules2.VarLen
                ? (int[])c.BakalMainVar.Clone()
                : new int[BakalMainRules2.VarLen]; // 2026-12-01 v84
            s.AllianceShare = c.AllianceShare != null && c.AllianceShare.Length == AllianceShareLen
                ? (int[])c.AllianceShare.Clone()
                : new int[AllianceShareLen]; // 2026-12-06 v94
            s.Interfere = c.Interfere != null && c.Interfere.Length == InterfereRules.Len
                ? (int[])c.Interfere.Clone()
                : new int[InterfereRules.Len]; // 2026-12-06 v95
            s.Training = new int[TrainingLen]; // 2026-12-09 v98; v99 int[11] ([10] = the map, RaidSimulation.Training.cs TrMap)
            if (c.Training != null)
            {
                Array.Copy(c.Training, s.Training, Math.Min(c.Training.Length, TrainingLen));
            }
            s.NabelShare = new int[NabelShareLen];

            if (c.NabelShare != null && (c.NabelShare.Length == NabelShareLen || c.NabelShare.Length == NabelShareLenV96))
            {
                Array.Copy(
                    c.NabelShare,
                    s.NabelShare,
                    c.NabelShare.Length); // 2026-12-06 v96 (20 ints); 2026-12-07 v97 22 (+ incoming_second, RaidSimulation.NabelIncomingSecond.cs)
            }

            s.BakalBossRoom = c.BakalBossRoom >= 0 && c.BakalBossRoom <= RaidSimulation.BakalExtraRoom
                ? c.BakalBossRoom
                : RaidSimulation.BossRoom; // 2026-12-01 v85
            s.DragonVar = new int[BakalVarietyRules.VLen]; // 2026-11-22 BAKAL-VARIETY round 1; 2026-12-09 v100: an older (shorter) array restores into the first slots
            if (c.DragonVar != null)
            {
                Array.Copy(c.DragonVar, s.DragonVar, Math.Min(c.DragonVar.Length, s.DragonVar.Length));
            }
            s.HismarGp = c.HismarGp != null ? (float[])c.HismarGp.Clone() : new float[0];
            s.HismarGpN = s.HismarGp.Length >= c.HismarGpN * 3 ? c.HismarGpN : 0; // 2026-12-03 Hismar GaugePlusArea store
            s.HismarRoarTime = c.HismarRoarTime;
            s.HismarRoars = c.HismarRoars;
            s.HismarStoneWarns = c.HismarStoneWarns;
            s.HismarStoneExps = c.HismarStoneExps;
            s.HismarR23Touches = c.HismarR23Touches; // round 23
            s.DragonGrabMask = c.DragonGrabMask;
            s.DragonGrabStage = c.DragonGrabStage;
            s.DragonGrabTick = c.DragonGrabTick;
            s.DragonGrabDir = c.DragonGrabDir;
            s.DragonGrabs = c.DragonGrabs;
            s.HismarKoRotate = c.HismarKoRotate;
            s.HismarWeReady = c.HismarWeReady;
            s.HismarWeCount = c.HismarWeCount;
            s.HismarFcReady = c.HismarFcReady;
            s.HismarFcTarget = c.HismarFcTarget;
            s.HismarFcHit = c.HismarFcHit;
            s.HismarWes = c.HismarWes;
            s.HismarFcs = c.HismarFcs;
            s.SpzLrReady = c.SpzLrReady;
            s.SpzBbReady = c.SpzBbReady;
            s.SpzGmArmed = c.SpzGmArmed;
            s.SpzGmHitMask = c.SpzGmHitMask;
            s.SpzBbArmed = c.SpzBbArmed;
            s.SpzBbHitMask = c.SpzBbHitMask;
            s.SpzGmWin = c.SpzGmWin;
            s.SpzGmWinMask = c.SpzGmWinMask;
            s.SpzGmRings = c.SpzGmRings;
            s.SpzBbPending = c.SpzBbPending;
            s.SpzLrs = c.SpzLrs;
            s.SpzBbs = c.SpzBbs;
            s.SpzGmEvades = c.SpzGmEvades;
            s.DragonGrabX = c.DragonGrabX;
            s.DragonGrabY = c.DragonGrabY;
            s.DragonGrabZ = c.DragonGrabZ;
            s.HismarGmX = c.HismarGmX;
            s.HismarGmY = c.HismarGmY;
            s.HismarFcDummyX = c.HismarFcDummyX;
            s.HismarFcFromX = c.HismarFcFromX;
            s.HismarFcFromY = c.HismarFcFromY;
            s.SpzSafeX0 = c.SpzSafeX0;
            s.SpzSafeY0 = c.SpzSafeY0;
            s.SpzSafeX1 = c.SpzSafeX1;
            s.SpzSafeY1 = c.SpzSafeY1;
            s.SpzGmR = c.SpzGmR;
            s.SpzGmX = c.SpzGmX;
            s.SpzGmY = c.SpzGmY; // round 21
            s.SkasaDiveReady = c.SkasaDiveReady;
            s.HismarKoReady = c.HismarKoReady;
            s.HismarKoTarget = c.HismarKoTarget;
            s.HismarKoCaught = c.HismarKoCaught;
            s.HismarKoSucceeded = c.HismarKoSucceeded;
            s.HismarKoFails = c.HismarKoFails;
            s.HismarKoNextCatch = c.HismarKoNextCatch;
            s.SpirazziBreathReady = c.SpirazziBreathReady;
            s.SpirazziBreathArmed = c.SpirazziBreathArmed;
            s.SpirazziBreathHitMask = c.SpirazziBreathHitMask;
            s.SpirazziBreathExtra = c.SpirazziBreathExtra;
            s.SpirazziBreathEvades = c.SpirazziBreathEvades;
            s.SpirazziBreaths = c.SpirazziBreaths;
            s.SpirazziBreathNextExtra = c.SpirazziBreathNextExtra;
            s.SpirazziBreathExtraLeft = c.SpirazziBreathExtraLeft;
            s.HismarKoTx = c.HismarKoTx;
            s.HismarKoTy = c.HismarKoTy;
            s.HismarKoUx = c.HismarKoUx;
            s.HismarKoUy = c.HismarKoUy;
            s.HismarKoFromX = c.HismarKoFromX;
            s.HismarKoFromY = c.HismarKoFromY;
            s.SpirazziBreathX = c.SpirazziBreathX;
            s.SpirazziBreathY = c.SpirazziBreathY; // round 20
            s.NetworkPatternGate = c.NetworkPatternGate;
            s.PendingPattern = c.PendingPattern;
            s.PendingPatternTick = c.PendingPatternTick;
            s.SelectionRoll = c.SelectionRoll;
            s.SelectionPhase = c.SelectionPhase;
            s.SelectionPrevious = c.SelectionPrevious;
            s.SelectionOrdinal = c.SelectionOrdinal;
            s._random = c.Random;
            s._accumulator = c.Accumulator;
            s._patternRemaining = c.PatternRemaining;
            s._nextZoneId = c.NextZoneId;
            s._lastPattern = c.LastPattern;
            s._hitTargets = c.HitRecords.ToDictionary(p => p.Zone, p => new HashSet<int>(p.Targets));

            for (int i = 0; i < s.Players.Count; i++)
            {
                s._inputBuffers[i] = c.Buffers[i];
                s._lastBasicTimes[i] = c.LastBasic[i];
                s._lastBasicFrenzy[i] = c.LastFrenzy[i];
                s._runBlocked[i] = c.RunBlocked[i];
                s.Looks[i] = c.Players[i].Look;
                s.Jobs[i] = c.Players[i].Job;
                s.PcSets[i] = c.Players[i].PcSetId;
                s.PcWeapons[i] = c.Players[i].PcWeaponId;
            }

            return s;
        }
    }

    [Serializable]
    public sealed class RaidHitRecord
    {
        public int Zone;
        public int[] Targets = Array.Empty<int>();
    }

    [Serializable]
    public sealed class RaidCheckpoint
    {
        public int ContentId = 1, NabelStage, NabelTransitionUntil;
        public int NabelBossPhase = 1, NabelPhaseTransitionStartTick = -1, NabelPhaseTransitionUntil;
        public long NabelCellClearedMask;
        public int AnimaScreenOpenerTick = -1,
            AnimaScreenAngle,
            NabelCorridorStartTick,
            NabelCorridorClearTick = -1,
            NabelCorridorNext,
            NabelDungeonStep,
            NabelLocation = -1,
            NabelFieldClearedMask,
            NabelRaidDamageStacks,
            NabelBossWeakenStacks,
            NabelRetreatCount,
            NabelRetreatLockUntil,
            AnimaMidReadyTick,
            AnimaHighReadyTick,
            AnimaHighCount,
            AnimaMidOrder,
            AnimaMidIndex,
            AnimaAtt2GroggyUntil,
            EldirGroggyUntil,
            EldirGroggyRatePct = 100,
            EldirMain,
            EldirMainCount,
            EldirMainReadyTick,
            EldirMainArmed,
            EldirMainRearmTick = -1,
            EldirAiPick = -1,
            EldirGetOutTick = -1,
            EldirTPulseSkips,
            EldirNormalUntil,
            EldirNormalUnbuilt,
            EldirNormalThinks,
            EldirNormalCooltimeWaits,
            EldirNormalAttack = -1,
            EldirBuPhase,
            EldirBuPhaseTick,
            EldirBuildOrder,
            EldirBuildCount,
            EldirBuFacing = 1,
            EldirBuildTick = -1,
            EldirDroneCall,
            EldirDataGauge,
            EldirSecLevel,
            EldirStructureSkips,
            EldirNextId = 10000,
            AnimaHighOrder,
            AnimaAiPick = -1,
            AnimaAiRun = -1,
            NabelNeutralizeCount,
            AnimaLowOrder,
            AnimaLowIndex,
            AnimaLowUntil;
        public bool NabelCorridor, NabelEntryCorridor, NabelBossRoomCleared;
        public bool BakalPreludeEnabled, BakalPrelude, BakalGateOpen;
        public int BakalPreludeRoom,
            BakalDungeonMoveTick = -1,
            EncounterIntroStartTick,
            BakalDoorCountdownStartTick = -1,
            BakalRoomMoveTick = -1,
            BakalRoomArrivedTick = -1;
        public int NabelMode,
            NabelModeCount,
            NabelModeStartTick = -1,
            NabelModeChangeUntil,
            NabelModeStage,
            NabelNextNormalTick,
            NabelMainStartTick = -1,
            NabelLastNormal = -1;
        public long NabelMainStartHp; // 2026-12-11 integer enemy HP (snapshot v115)
        public float BossMoveSpeed = 14f;
        public float[] NabelMovePlan = Array.Empty<float>();
        public int NabelBodyClip = -1, NabelBodyClipTick, NabelActionEndTick, NabelNextThinkTick;
        public int[] NabelNormalReadyTick = new int[4];
        public int NabelClearBranchTick = -1, NabelClearParrier = -1;
        public int[] NabelClearQ, NabelCast, NabelN3, NabelSafeSince, NabelMid, NabelHeat, NabelP1Wx; /* NabelP1Wx: 2026-11-21 Nabel phase-1 weather (RaidSimulation.NabelWeather.cs) */public float[] NabelBuildings, NabelM2Obj, NabelM0Obj, NabelSpheres;
        public int[] NabelSphereQ, NabelSphereNext;
        public int[] NabelM2, NabelM2Carry, NabelM0, NabelM0Pillar, NabelM0Safe, NabelBan, NabelBanBoss;
        public float[] NabelBanF, NabelBanBossF;
        public int NabelBossWeakUntilTick;
        public float NabelBossZ;
        public int NabelBossFacing = -1;
        public float[] NmF, NabelPendingCores;
        public int[] NmI;
        public ProjectDawn.Combat.RaidVector AnimaScreenBossFrom, AnimaScreenBossTo;
        public int Anima2Proc,
            Anima2Base6 = -1,
            Anima2Base7 = -1,
            Anima2Base8 = -1,
            Anima2Base9 = -1,
            Anima2Base12 = -1,
            Anima2Base15 = -1,
            Anima2Base17 = -1,
            Anima2MidReady,
            Anima2HighReady,
            Anima2AttackCnt,
            Anima2MidCnt,
            Anima2HighCnt,
            Anima2LowArray,
            Anima2MidArray,
            Anima2HighArray,
            Anima2Run = -1,
            Anima2RunTick,
            Anima2RunSeen,
            Anima2Pick = -1,
            Anima2GroggyBonus,
            Anima2GroggyLoopTick = -1,
            Anima2RemainMs = 99999000,
            Anima2Cus00Count,
            Anima2LowPicks,
            Anima2MidPicks,
            Anima2HighPicks,
            Anima2Unbuilt,
            Anima2LastAttack = -1; // v211 Anima phase-2 scheduler (scalars; packed orders)
        public int[] Anima2LowI = RaidSimulation.NewAnima2LowI();
        public float[] Anima2LowF = new float[RaidSimulation.A2FCount]; // v212 Anima phase-2 low groups (RaidSimulation.Anima2Low.cs)
        public NabelObjective[] NabelObjectives = Array.Empty<NabelObjective>(), EldirObjects = Array.Empty<NabelObjective>();
        public NabelCoopState NabelCoop = new NabelCoopState();
        public int[] EldirNormalReady = new int[9]; // v183
        public int ProtoMain,
            ProtoMainReadyTick,
            ProtoMainArmed,
            ProtoAiPick = -1,
            ProtoMainRunning,
            ProtoMainStopTick = -1,
            ProtoMapOutTick = -1,
            ProtoMainStarts,
            ProtoNormalThinks,
            ProtoNormalCooltimeWaits,
            ProtoNormalUnbuilt;
        public int[] ProtoNormalReady = new int[11], ProtoNormalStarts = new int[11]; // v193
        public int ProtoNsGroup = -1,
            ProtoNsAction,
            ProtoNsTick,
            ProtoNsDone = -1,
            ProtoNsFacing = 1,
            ProtoAttMode,
            ProtoNsHits,
            ProtoNsRepOn,
            ProtoNsCount,
            ProtoNsBase,
            ProtoNsTarget = -1,
            ProtoNsParries,
            ProtoParryEnable,
            ProtoParryCoolEnd,
            ProtoParryProc,
            ProtoParryBase14 = -1,
            ProtoParryBase15 = -1,
            ProtoParrying,
            ProtoMvOn,
            ProtoMvType,
            ProtoMvFlags,
            ProtoMvStart,
            ProtoMvLen,
            ProtoMvTrace = -1;
        public float ProtoNsZ, ProtoMvFromZ, ProtoMvToZ, ProtoMvPeak;
        public ProjectDawn.Combat.RaidVector ProtoMvFrom, ProtoMvTo; // v194 Proto Normal_Slash
        public int ProtoDaSeats, ProtoDaB19, ProtoDaN19; // v195 Proto Dash_Attack
        public int ProtoSpSaved = -1,
            ProtoSpCase = 1,
            ProtoSpIn,
            ProtoSpTrig,
            ProtoSpB6 = -1,
            ProtoSpB7 = -1,
            ProtoSpB8 = -1,
            ProtoSpHomOn,
            ProtoSpHomTarget = -1,
            ProtoSpHomStart,
            ProtoSpHomNext;
        public float ProtoSpHomSpeed, ProtoSpHomAccel, ProtoSpHomD2, ProtoSpVx, ProtoSpVy; // v196 Proto Spinning
        public int ProtoCfDelay0 = -1, ProtoCfDelay2 = -1, ProtoCfDelayDone; // v198 Proto Crack_Field [DELAY DO BEHAVIOR] timers
        public int ProtoDdCount, ProtoDdOnce, ProtoDdInterval;
        public float ProtoDdAngle;
        public long ProtoDdX, ProtoDdY, ProtoDdTerm = 0x404E000000000000L; // v199 Proto Dril_Drop (Dash_Distance_X / _Y / Drill_Term as double bits; Drill_Term .mob 60)
        public int ProtoIsSeats; // v201 Proto Infinity_Slash (o:InfSlash_Target_0..3, 4 bits each)
        public int ProtoOlCastEnd = -1, ProtoOlProcT1;
        public float ProtoOlAngle; // v202 Proto Overload (TARGET CASTING end, PROC T1, o:Overload_TargetAngle)
        public int ProtoSdNum, ProtoSdSeat = -1, ProtoSdDir = 1;
        public float ProtoSdAngle;
        public long ProtoSdDistX, ProtoSdDistY; // v203 Proto Sword_Dance (c:SwordDance_JustParry_Num, Targetseat, _2 Dir, Dash_Angle, Dash_Distance_X / _Y as double bits); scalars only -- Clone() needs no deep copy
        public int ProtoFzCount,
            ProtoFzProc,
            ProtoFzT4Base = -1,
            ProtoFzDelay29 = -1,
            ProtoFzCastEnd = -1,
            ProtoFzCastState,
            ProtoFzCastLeft,
            ProtoFzUi,
            ProtoFzNeutLimit,
            ProtoFzSkillOff,
            ProtoFzHeld,
            ProtoFzSuccesses,
            ProtoFzFails,
            ProtoFzCaught,
            ProtoFzStrikes; // v204 Proto Frenzy (c:Frenzy_Count, proc T2-T4 / B29, casts, NUMBERSET, SET NEUTRALIZE LIMIT, skill-off / held player bits, counters); scalars only -- Clone() needs no deep copy (the room state lives in EldirObjects, cloned per object)
        public int ProtoTcNum,
            ProtoTcSeat,
            ProtoTcNext,
            ProtoTcTimerEnd = -1,
            ProtoTcProc,
            ProtoTcB7 = -1,
            ProtoTcB8 = -1,
            ProtoTcB11 = -1,
            ProtoTcCastState,
            ProtoTcCastEnd = -1,
            ProtoTcCastLeft,
            ProtoTcUi,
            ProtoTcPenalty,
            ProtoTcRandom,
            ProtoTcDir = 1,
            ProtoTcLaserAngle,
            ProtoTcRep,
            ProtoTcB1,
            ProtoTcN1,
            ProtoTcB2,
            ProtoTcN2,
            ProtoTcAtkMask,
            ProtoTcAtkEnd = -1,
            ProtoTcMoveMask,
            ProtoTcMoveEnd = -1,
            ProtoTcAlive,
            ProtoTcHeld,
            ProtoTcSuccesses,
            ProtoTcFails,
            ProtoTcBroken,
            ProtoTcParries,
            ProtoTcPenaltyFires,
            ProtoTcMapOuts;
        public float ProtoTcAngle; // v205 Proto Tower_Calling (c:Tower_Num / Tower_TargetSeat / Penalty_Damage, Next_Action, Timer_End, proc T7-T21 bits + bases, casts, NUMBERSET, _3_2 Random, _2_2 Dir, LaserAngle, repeating triggers, T20 / T21 appendages, alive / held bits, counters, Tower_Slash_Angle); scalars only -- Clone() needs no deep copy (towers / passives live in EldirObjects, cloned per object)
        public int[] EldirNormalStarts = new int[9];
        public ProjectDawn.Combat.RaidVector EldirBuDest; // v184
        public int EldirPuPhase, EldirPuPhaseTick, EldirPuType, EldirPuFacing = 1, EldirPatternOrder;
        public ProjectDawn.Combat.RaidVector EldirPuDest; // v185
        public int EldirSpStartTick, EldirSpBranch = 1, EldirSpType;
        public float EldirSpX, EldirSpY; // v188
        public int EldirDmPhase, EldirDmPhaseTick, EldirDmFacing = 1;
        public ProjectDawn.Combat.RaidVector EldirDmDest; // v190
        public int EldirDaPhase, EldirDaPhaseTick, EldirDaFacing = 1, EldirDaLoopTick, EldirDaNext, EldirDaCount;
        public ProjectDawn.Combat.RaidVector EldirDaDest, EldirDaCentre; // v192
        public int EldirDlPhase, EldirDlPhaseTick, EldirDlFacing = 1, EldirDlSignalUntil;
        public ProjectDawn.Combat.RaidVector EldirDlDest; // v186
        public int NabelMechanicKind = -1,
            NabelMechanicStartTick,
            NabelMechanicEndTick,
            NabelMechanicNextPulse,
            NabelMechanicProgress,
            NabelMechanicRequired,
            NabelMechanicTargetId = -1,
            NabelMechanicPulse,
            NabelVulnerableUntilTick;
        public int NextRoomMarkTick, PendingRoomMarkTick, RoomSelectionAliveMask, RoomSelectionPreviousMarkMask;
        public uint RoomSelectionRoll;
        public int[] MarkTargets = Array.Empty<int>();
        public int PreviousMarkMask, SelectionAliveMask = 15, SelectionPreviousMarkMask;
        public bool RoomsEnabled;
        public int MarkTarget = -1, MarkDeadline;
        public RoomFire[] RoomFires = Array.Empty<RoomFire>();
        public PlayerState[] Players = Array.Empty<PlayerState>();
        public BossState Boss = new BossState();
        public AttackZone[] Zones = Array.Empty<AttackZone>();
        public CombatEvent[] Events = Array.Empty<CombatEvent>();
        public EncounterMode Mode;
        public float Elapsed, TimeLimit, Accumulator, PatternRemaining;
        public int ProgramPattern, ProgramStart, ProgramIndex, BossMoveUntil;
        public BossPatternStep[] ProgramSteps = Array.Empty<BossPatternStep>();
        public ProjectDawn.Combat.RaidVector BossMoveTarget;
        public int PhaseTransitionStartTick = -1;
        public int Tick, PendingPattern, PendingPatternTick, NextZoneId, LastPattern, ReviveCharges, WipeDeadlineTick;
        public int ReliefFormKey = -1,
            ReliefFormTicks,
            ReliefSpawns,
            ReliefNextSpawnTick,
            ReliefBuffUntilTick,
            ReliefKills,
            ReliefTotalSpawns,
            RaidBuffStacks = RaidBuffRules.StartPacked(),
            RaidBuffRecharged,
            RaidBuffStartTick = -1,
            RaidBuffDamageUntilTick,
            RaidBuffInvincibleUntilTick,
            RaidBuffUses,
            RaidBuffInterfereUntilTick,
            RaidBuffGrants,
            RaidBuffLastGrant = -1;
        public bool SourceFirstMainWait; // 2026-11-20 relief drone / raid buffs (scalars; Clone() needs no deep copy); SourceFirstMainWait: tests only
        public int DragonFromLoc = 2, DragonMoveDoor; // round 8 Skasa walk-out
        public int BakalLocation = 2,
            BakalSubRoom,
            BakalMoveDest = -1,
            BakalArrivedTick = -1,
            BakalLockNoticeTick = -1,
            BakalBuffTickets = BakalBuffRules.StartPacked(),
            BakalBuffShared,
            BakalBuffReady0,
            BakalBuffReady1,
            BakalBuffReady2,
            BakalBuffReady3,
            BakalBuffReady4,
            BakalImmuneUntil,
            BakalDamageUntil,
            BakalInvincibleUntil,
            BakalBuffGrantA = -1,
            BakalBuffGrantB = -1,
            BakalBuffGrantTick = -1,
            BakalBuffLastUse = -1,
            BakalBuffLastUseTick = -1,
            BakalBuffUses,
            DragonAction,
            DragonActionTick,
            DragonFacing = -1,
            DragonReady0,
            DragonReady1,
            DragonNextThink,
            DragonTurnReady,
            DragonGaugeLockUntil,
            DragonBreaks,
            DragonVulnUntil,
            DragonBodyHits,
            SkasaBoomsMade,
            SkasaCrackMade,
            DragonEntryTick = -1,
            DragonDeathTick = -1,
            DragonThinks,
            SkasaNormals,
            SkasaTails,
            DragonTurns;
        public bool BakalRoadCleared, BakalEnteredOnce, BakalTimerStarted, BakalStashed;
        public float SkasaLungeFromX;
        public BossState BakalStash = new BossState(), SkasaStash = new BossState(); // 2026-11-20 Bakal route / Skasa (RaidSimulation.BakalRoute.cs, .Skasa.cs)
        public int BakalDragon,
            DragonDeadMask,
            DragonEnteredMask,
            DragonStashedMask,
            DragonBreaksPacked,
            DragonSub,
            DragonSubTick,
            DragonSubCount,
            DragonAttack0s,
            DragonAttack1s;
        public float DragonLungeFromX;
        public BossState HismarStash = new BossState(), SpirazziStash = new BossState();
        public int BakalRetreatCount, BakalRetreatLockUntil; // round 10 dragons (RaidSimulation.Dragons.cs), round 15 retreat
        public int BakalAccelUntil,
            BakalAccelStartTick,
            BakalAccelCount,
            BakalAccelLastKind,
            BakalRoadDoorCode,
            BakalRoadRoomMask,
            SkasaDives,
            SkasaMarkTarget,
            SkasaMarkEvades,
            SkasaMarkHits;
        public float SkasaMarkX, SkasaMarkY, SkasaDiveFromX, SkasaDiveFromY; // round 19 공략 가속 / walking routes / Skasa dive
        public int SpzFbReady, SpzSsReady, SpzFbWin, SpzFbWinMask, SpzFbs, SpzSss, SpzSsSpout;
        public float SpzFbFromY, SpzSsFromX, SpzSsFromY, SpzSsToX, SpzSsToY, SpzSsMgrX, SpzSsMgrY;
        public int SpzSsPullMask; // round 22 (+ round 23 pull mask)
        public int HismarBossMap,
            HismarGate0,
            HismarGate1,
            HismarRcProc,
            HismarRcProcTick,
            HismarRcStoneTime = -1,
            HismarRcCount,
            HismarRcWaitTick = -1,
            HismarRcAllTick = -1,
            HismarRcWin = -1,
            HismarRcWinMask,
            HismarRcAllMask,
            HismarRcRevive = -1,
            HismarRcs,
            HismarRcEscapes,
            HismarRcAllHits;
        public float HismarRcFromX, HismarRcFromY; // round 22 Hismar RoarCenter / second arena
        public int[] MonsterPose = RaidSimulation.NewMonsterPoseState(); // 2026-11-30 snapshot v80: fallback pose kind / start / actor, Anima facing + groggy kind (RaidMonsterPose.cs)
        public int[] BakalAiVar = RaidSimulation.NewBakalAiVar(); // 2026-11-30 snapshot v82: original Bakal AI / action state (RaidSimulation.BakalAi.cs)
        public int[] BakalMainVar = new int[BakalMainRules2.VarLen]; // 2026-12-01 snapshot v84: Bakal main patterns (RaidSimulation.BakalMainCore.cs)
        public int[] AllianceShare = new int[RaidSimulation.AllianceShareLen]; // 2026-12-06 snapshot v94: alliance HP share (RaidSimulation.AllianceShare.cs)
        public int[] Interfere = new int[InterfereRules.Len]; // 2026-12-06 snapshot v95: 12-seat interfere roster (RaidSimulation.Interfere.cs)
        public int[] NabelShare = new int[RaidSimulation.NabelShareLen]; // 2026-12-06 snapshot v96: Nabel boss HP share (RaidSimulation.NabelShare.cs)
        public int BakalBossRoom = RaidSimulation.BossRoom; // 2026-12-01 snapshot v85: the room Bakal is in (RaidSimulation.Rooms.cs BossRoomId)
        public int[] ErgonAiVar = RaidSimulation.NewErgonAiVar(); // 2026-12-11 snapshot v118: 은자 에르곤 AI / proc state (RaidSimulation.ErgonAi.cs)
        public int[] ErgonObjLive = Array.Empty<int>(); // 2026-12-11 snapshot v118: live Ergon passive objects (RaidSimulation.ErgonObjects.cs, packed)
        public int[] ErgonOccLive = Array.Empty<int>(); // 2026-12-11 snapshot v121: live MP4 quakeoccupation rows (RaidSimulation.ErgonField.cs, packed)
        public int[] ErgonP2Var = RaidSimulation.NewErgonP2Var(); // 2026-12-12 snapshot v122: 은자 에르곤 phase 2 (RaidSimulation.ErgonP2.cs)
        public int[] BakalObjLive = Array.Empty<int>(); // 2026-11-30 snapshot v83: live Bakal passive objects (RaidSimulation.BakalObjects.cs, packed)
        public int[] DragonVar; // 2026-11-22 BAKAL-VARIETY round 1 (RaidSimulation.BakalVariety.cs)
        public int[] Training = new int[RaidSimulation.TrainingLen]; // 2026-12-09 snapshot v98: 수련의 방 summon / clock state (RaidSimulation.Training.cs)
        public float[] HismarGp;
        public int HismarGpN; // 2026-12-03 Hismar GaugePlusArea store (RaidSimulation.HismarBerserk.cs); 2026-12-06 snapshot v94: public so the codec sends it, the client draws the yellow areas (RaidDemoApp.HismarBerserkGauge.cs)
        public int HismarRoarTime = -1, HismarRoars, HismarStoneWarns, HismarStoneExps, HismarR23Touches; // round 23 Hismar stone area / Roar
        public int DragonGrabMask,
            DragonGrabStage,
            DragonGrabTick,
            DragonGrabDir,
            DragonGrabs,
            HismarKoRotate,
            HismarWeReady,
            HismarWeCount,
            HismarFcReady,
            HismarFcTarget,
            HismarFcHit,
            HismarWes,
            HismarFcs,
            SpzLrReady,
            SpzBbReady,
            SpzGmArmed,
            SpzGmHitMask,
            SpzBbArmed,
            SpzBbHitMask,
            SpzGmWin,
            SpzGmWinMask,
            SpzGmRings,
            SpzBbPending,
            SpzLrs,
            SpzBbs,
            SpzGmEvades;
        public float DragonGrabX,
            DragonGrabY,
            DragonGrabZ,
            HismarGmX,
            HismarGmY,
            HismarFcDummyX,
            HismarFcFromX,
            HismarFcFromY,
            SpzSafeX0,
            SpzSafeY0,
            SpzSafeX1,
            SpzSafeY1,
            SpzGmR,
            SpzGmX,
            SpzGmY; // round 21 dragon gimmicks
        public int SkasaDiveReady,
            HismarKoReady,
            HismarKoTarget,
            HismarKoCaught,
            HismarKoSucceeded,
            HismarKoFails,
            HismarKoNextCatch,
            SpirazziBreathReady,
            SpirazziBreathArmed,
            SpirazziBreathHitMask,
            SpirazziBreathExtra,
            SpirazziBreathEvades,
            SpirazziBreaths,
            SpirazziBreathNextExtra,
            SpirazziBreathExtraLeft;
        public float HismarKoTx, HismarKoTy, HismarKoUx, HismarKoUy, HismarKoFromX, HismarKoFromY, SpirazziBreathX, SpirazziBreathY; // round 20 dragon gimmicks (RaidSimulation.DragonGimmicks.cs), Skasa dive cooltime
        public uint SelectionRoll;
        public int SelectionPhase, SelectionPrevious, SelectionOrdinal;
        public uint InitialSeed, Random;
        public bool AutoBuffs, IntroEnabled, NetworkPatternGate;
        public RaidHitRecord[] HitRecords = Array.Empty<RaidHitRecord>();
        public float[][] Buffers = Array.Empty<float[]>();
        public float[] LastBasic = Array.Empty<float>();
        public bool[] LastFrenzy = Array.Empty<bool>(), RunBlocked = Array.Empty<bool>();
    }
}

