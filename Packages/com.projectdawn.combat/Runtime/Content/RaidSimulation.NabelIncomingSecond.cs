#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    //  Research/nabel-interfere-gate-20261207/short-entry-dump.txt incoming_second.act, Research/nabel-patterns-20261109/proc-pretty.txt,
    //  Research/nabel-p1-20261121/p1-core-dump.txt, Research/nabel-raid-mode-20261206/raw/dgn/nabel_0.dgn.txt, map-100012638.txt):
    //  * nabel_0.dgn [create var] c:phase_1_clear 0 -- a dungeon variable, 0 whenever the dungeon instance starts; nabel_1phase's death action
    //    (last.act UPDATE_CLEAR) sets it to 1 and moves the party to grid (1,1) = the phase-2 map 100012638. The dungeon also lists (1,1) as a
    //    [start map] (0 0 / 1 0 / 1 1): an instance can START on the phase-2 map without its own phase-1 kill.
    //  * nabel_2phase proc.act: c:phase_1_clear == 1 -> SET CUSTOM ACTION 0 (incoming.act, the landing after the phase-1 death), == 0 ->
    //    SET CUSTOM ACTION 53 = Action/Incoming_Second.act.
    // PROJECT CONDITION (the only path of this build where a party meets Nabel's second form without its own phase-1 death in that room):
    //  12-player original 꿈의 간섭 mode (NabelShareOn), the party enters Nabel's boss room (EnterNextNabelEncounter, stage 2: the gate
    //  confirm or the interfere confirm) while Nabel's FIRST form is already dead in the shared HP (NabelSharedLeftPpm(4) == 0: another
    //  party killed it, or this party killed it before it left the room) and the second form is not. The room then starts as the phase-2
    //  map: incoming_second instead of the phase-1 appearance + the long phase-1 death transition. Not covered (asked, see the report):
    //  1..4 players retreating from Nabel's second form -- this build restarts the first form at full HP there (no shared HP), so the
    //  phase-2 map is never entered without the phase-1 death.
    // incoming_second.act on IncomingSecond/Landing_07.ani (37 frames, 8420 ms: 1500, 3500, 100 x 23, 60, 60, 100 x 10; frame 3 = 5100 ms,
    //  frame 36 = 8320 ms), [UNINTERRUPTIBLE], body frames [DAMAGE TYPE] SUPERARMOR (hittable, no stun):
    //  ON SET ACTION TELEPORT (mapCenterX() - 50, c:map_center_y_plus 446) = (734, 446); [SET DIRECTION] LEFT; frame 36 SET TRIGGER ENABLE
    //  PROC 2 ON (the fight AI) -> the element cycle starts when the action ends (8420 ms = 505 ticks). The players start on the map's
    //  [dungeon start area] 800 400 (100012638.map). Nothing in the action locks the players' keys or holds them (no playerhold object,
    //  no CINEMA SCOPE / key lock) -> they act freely; the boss does not attack before the end.
    //  Notice pick: UPDATE_RANDOM_INCOMING o:incoming_random_value rr(1,2) -> [21] (1: Nabel_Incoming_Second_2_1 / _2_2,
    //  2: Nabel_Incoming_Second_4_1 / _4_2; client RaidDemoApp.NabelIncomingSecond.cs).
    //  Not reproduced in the sim: CUSTOM TIME CONTROL speed 50 for 700 ms at frame 3 (BG / CHARACTER / MONSTER / NEUTRAL; the project does not
    //  model engine time control anywhere, cf. NabelFireNormal3), FallingMapNabel_0 in the banish maps (created by the banish system itself).
    public partial class RaidSimulation
    {
        public const float NabelInc2CentreX = 734f, NabelInc2CentreY = 446f, NabelInc2StartX = 800f, NabelInc2StartY = 400f;
        public const int NabelInc2Ms = 8420, NabelInc2Frame3Ms = 5100, NabelInc2Frame36Ms = 8320;
        public static int NabelInc2Ticks => MsTicksI(NabelInc2Ms); // 505
        bool NabelShareSized => NabelShare != null && NabelShare.Length == NabelShareLen;
        // the room about to be entered is Nabel's and its first form is dead in the shared HP, the second is not
        bool NabelSecondIncomingDue => NabelShareOn && NabelSharedLeftPpm(NabelShareMonster(2, 1)) <= 0 && !NabelStageKilled(2);

        public int NabelSecondIncomingStartTick => NabelShareSized && NabelShare[NabelShareInc2Tick] > 0
            ? NabelShare[NabelShareInc2Tick] - 1
            : -1;
        public int NabelSecondIncomingPick => NabelShareSized ? NabelShare[NabelShareInc2Pick] : 0;

        // this room started with incoming_second (display: the whole action; the clock is TickIndex - start)
        public bool NabelSecondIncomingRoom => IsNabel
            && NabelSecondIncomingStartTick >= 0
            && NabelStage == 2
            && NabelBossPhase == 2
            && !NabelCorridor;
        public bool NabelSecondIncomingActive => NabelSecondIncomingRoom && TickIndex < NabelSecondIncomingStartTick + NabelInc2Ticks;

        void ClearNabelSecondIncoming()
        {
            if (NabelShareSized)
            {
                NabelShare[NabelShareInc2Tick] = NabelShare[NabelShareInc2Pick] = 0;
            }
        }

        void BeginNabelSecondIncoming()
        {
            NabelBossPhase = 2;
            NabelPhaseTransitionStartTick = -1;
            NabelPhaseTransitionUntil = 0;
            NabelTransitionUntil = TickIndex; // no key lock in the action
            Boss.Hp = Boss.MaxHp = NabelStageHp(); // the second form's own table HP; UpdateNabelShare brings it to the shared HP left next tick
            Boss.Position = NabelArena.ToWorld(NabelInc2CentreX, NabelInc2CentreY);
            NabelBossZ = 0;
            NabelBossFacing = -1; // TELEPORT MAP x y 0, SET DIRECTION LEFT
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelBodyClip = -1;
            NabelBodyClipTick = TickIndex;
            ResetNabelP1Weather();

            foreach (var p in Players)
            {
                p.Position = NabelArena.ToWorld(NabelInc2StartX, NabelInc2StartY); // 100012638.map [dungeon start area] 800 400 5 5
            }

            _patternRemaining = 1e6f; // the element cycle owns the phase-2 schedule once the action ends (NabelElementCycleActive)
            NabelShare[NabelShareInc2Tick] = TickIndex + 1;
            NabelShare[NabelShareInc2Pick] = (int)(NextRandom() % 2) + 1; // rr(1,2)
            Boss.PatternName = NabelPatternRules.Name(2, 2) + " · 재등장";
            Emit("NabelBossRoomEnter", Boss.Position, NabelStage, -1);
            Emit("NabelSecondIncoming", Boss.Position, NabelSecondIncomingPick, -1);
        }

        // StepNabelBossPhase: the action's end (frame 36 enables PROC 2 at 8320 ms; the action ends at 8420 ms)
        void StepNabelSecondIncoming()
        {
            if (NabelSecondIncomingRoom && TickIndex == NabelSecondIncomingStartTick + NabelInc2Ticks)
            {
                Boss.PatternName = NabelPatternRules.Name(2, 2) + " · 2페이즈";
                Emit("NabelPhaseReady", Boss.Position, 2, -1);
            }
        }
    }
}
