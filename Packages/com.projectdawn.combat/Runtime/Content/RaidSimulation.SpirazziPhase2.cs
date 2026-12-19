#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 4: 사룡 스피라찌 phase 2 (the frame: RaidSimulation.DragonPhase.cs). Report
    //  Research/bakal-dragons-restore-20261209/R4-PHASE2-SPIRAZZI.md; dumps r4/acts.txt (acts), r4/lua.txt (Sparazzi_2Phase.lua), r4/mob.txt
    //  (sparazzi.mob), r4/objs.txt (damage_pos.obj), r4/objs2.txt (bigpoisonswamp, pressurecrack, tailputtarget), r4/summary.txt.
    //  Server-authoritative, 60 Hz, deterministic (server RNG only). State: DragonVar slots 64..95 (BakalVarietyRules.VLen 64 -> 96) and
    //  BossState.DragonPhase* (the frame).
    //  * raid/shiftto2phase.act (00_Raid/ShiftTo2Phase.ani 46 frames 8920 ms, IGNORE HIT STUN, [UNINTERRUPTIBLE]):
    //    frame 0  cur_phase 2, proc T1 RESET / ON (turn check), T11 OFF, NOTICE <7::Sparazzi_Raid_Shift_phase> (TIME 2000, FADE OUT 700),
    //             CHANGE ACTION FILE LAST Raid/Last_2Phase.act, CHANGE AI EX Ai/Raid/Sparazzi_2Phase.lua, CINEMA SCOPE START, players USABLE
    //             KEY SET ARROW KEY, every bigpoisonswamp 109085183 / 184 / 185 -> SET CUSTOM ACTION 2 (End); FRAME SET 0 5 .. 40 HP LIMIT OFF +
    //             IMPROVED INVINCIBLE REMOVE 'SOURCE'.
    //    frame 8  (1440) SET DIRECTION TO MAP XPOS map_center_x; INTERPOLATION MOVE TARGET frames 8..9 (1440 .. 2100) to (map_center_x,
    //             map_center_y) ACCEL; NAME HIDE ON; NEXT BEHAVIOR 2 at the move's end (2100): BASE ANIMATION IMG PATH CHANGE
    //             sparazzi_2p.img + LINK IMAGE INDEX ID 99 (sparazzi_2p_dodge.img, proc T0), SIMPLE WARNING MAP centre SIZE 800 TIME 1200 POST 100.
    //    frame 13 (3360) INTERPOLATION frames 13..15 (3360 .. 3480) x to map_center_x REVERSE ACCEL; NAME HIDE OFF; every player: SUPER DAMAGE
    //             PUSH VELOCITY 2000, PUSH VELOCITY Y legacyRandom(-50, 50), PUSH TIME 300 (push only, no damage); NEXT BEHAVIOR 6 at the
    //             move's end (3480): PressureShockWave_00 (BOTTOM) at the map centre + pressurecrack 109085177 ARG 800 -> damage_pos (800 / 2 =
    //             400, 6) at the dragon = one hit on every damageable player at [DISTANCE] < 400, z < 150, damage_pos Normal_Att_0 +70 (the
    //             BAKAL-VARIETY pressurecrack reading).
    //    frame 21 (4600) CINEMA SCOPE END, players' keys released. Frame 13 body [ATTACK BOX]es 13..15: etc 3 has no [etc attack info ex]
    //             and the .mob no default -> no body hit (미확인, as round 3).
    //  * Sparazzi_2Phase.lua: area 400 200 200 200 -> 20 25, 20 8, 25 12, 25 27, 20 28, 25 17, 25 22, 25 14, 30 4, 30 2, 30 0; then area 1000
    //    1000 100 100 = the phase-1 far block. Not built here: 25 SpawnZombie, 26 SpawnFrenzy (as phase 1). Sparazzi_2Phase_main.lua drives
    //    only the 독기 PoisonFume main cycle (not built) -> not used.
    //  * sparazzi.mob [attack action] 0 0_Left, 2 1_Right, 4 2_Double, 8 4_Pressure, 14 TailPut_Start; [cooltime] / [init cooltime] 5000 / 2500,
    //    5000 / 2500, 7000 / 3500, 55000 / 5000, 55000 / 7500; vars Damage_Area_Size_left / right 350, _double 400, _Pressure 600,
    //    att_4_thorn_time 5000, map_center (885, 230).
    //  * the four claws (0_Left / 1_Right / 2_Double / 4_Pressure.act): frame 0 SIMPLE WARNING PARENT (610, 0) / (610, 100) / (650, 0) /
    //    (0, 0) FOLLOWING TARGET, SIZE 2 x size, TIME 2000, POST 0; CHECK TIME 2000 -> damage_pos 109107644 at PARENT (610, 0) / (610, 100) /
    //    (580, 0) / (0, 0) ARG (size, 0 / 0 / 5 / 6). damage_pos.obj [etc attack info ex] 0 / 5 / 6 = Normal_Att_0 (+70); its hit = IS IN
    //    FRAME 0, [DISTANCE] < size (the ARG itself), z < 150, one hit per player (the round-3 reading). 2_Double frame 3 (1920) SET SPEED X
    //    1000 .. frame 4 (2000) X 0 = 80 px forward; frame 9 (3000) three 109085181 + random(2) drops from PARENT (550, 0) to
    //    (x -+ 550 - random(400) + 200, y - (random(300) - 150)) forward (IS DIRECTION LEFT -, RIGHT +) -- the round-21 SpirazziDrop.
    //    4_Pressure frame 6 (2000) SET SPEED X 50 .. frame 7 (2040) 0 = 2 px. No body [ATTACK BOX] in the four ANIs.
    //  * TailPut (raid/tailput_start / _loop / _end.act, all [UNINTERRUPTIBLE]): Start (TailPut_Start.ani) frame 5 (720) SET CUSTOM ACTION 14;
    //    Loop (320 ms loop) ON SET ACTION: GET TARGET RANDOM 2 -> a tailputtarget 109085205 each; trigger 2 CHECK TIME 120 -> a bigpoisonswamp
    //    109085185 at PARENT (-550 + random(100), random(50)) MOVABLE POS ONLY, ARG 1 (TrySpawnSwamp variant 1), off at CHECK TIME 4500;
    //    CHECK TIME 5000 (att_4_thorn_time) -> the targets go, SET CUSTOM ACTION 15; End (TailPut_End.ani 440 ms, no attack box) -> stand.
    //    tailputtarget: LIMIT 1 TELEPORT to Spirazzi (-500, 20), HOMING to its player at 450; CHECK TIME 300 -> a BigTailThorn 109085174 +
    //    random(3) at PARENT (legacyRandom(-30, 30), legacyRandom(-10, 10)) MOVABLE POS ONLY (the round-21 SpirazziThorn big: warning 1200,
    //    box 620, +100); CHECK TIME 100 Spirazzi not in etc 14 -> DESTROY.
    // PROJECT RULES (labelled): MOVE MAP grid (1, 2) of the players on another map = no-op (the whole party is in the boss room here); the
    //  tailputtarget TELEPORT x is mirrored by Spirazzi's facing (behind it, where the swamps go); HOMING VELOCITY 450 = a straight line at
    //  450 map px / s on both axes ([HOMING VELOCITY] second value 20, [STRAIGHT HOMING Y AXIS REVISION] 30 not modelled, 미확인); the SUPER
    //  DAMAGE push moves the player away from the dragon's x (2000 px / s x, the random y px / s) for 300 ms, its SIT motion is not modelled;
    //  random(n) = 0 .. n - 1, legacyRandom ends included (rounds 1-3). Not built (labelled): the 독기 appendage on / off, lifepowermanager
    //  109085215, the beads 109085170 / 199, the zombies' -110 % HP, att_7 cooltime vars, the energy balls of frame 45.
    public static class SpirazziPhase2Rules
    {
        // DragonVar slots (BakalVarietyRules.VLen = 96)
        public const int VLeftReady = 64,
            VRightReady = 65,
            VDoubleReady = 66,
            VPressReady = 67,
            VTailReady = 68,
            VLefts = 69,
            VRights = 70,
            VDoubles = 71,
            VPresses = 72,
            VTails = 73,
            VShifts = 74,
            VSeg = 75, // window counter of the current sub-act
            VDone = 76, // one-shot flags of the current sub-act
            VFromX = 77, // move start (map px)
            VFromY = 78,
            VPushMask = 79, // bit per player id: pushed toward -x
            VPushVy0 = 80; // 80 .. 91: the push y speed of player id 0 .. 11
        public const int PushSlots = 12;
        // dragon actions
        public const int ActLeft = 40, ActRight = 41, ActDouble = 42, ActPress = 43, ActTailPut = 44;
        public const int SubStart = 0, SubLoop = 1, SubEnd = 2;
        // ---- AI (Sparazzi_2Phase.lua) ----
        public const float AFront = 400, ABack = 200, AUp = 200, ADown = 200;
        public static readonly int[] AreaALines = { 20, 25, 20, 8, 25, 12, 25, 27, 20, 28, 25, 17, 25, 22, 25, 14, 30, 4, 30, 2, 30, 0 };
        // ---- cooltimes (sparazzi.mob) ----
        public const int LeftCoolMs = 5000, LeftInitMs = 2500, RightCoolMs = 5000, RightInitMs = 2500, DoubleCoolMs = 7000, DoubleInitMs = 3500;
        public const int PressCoolMs = 55000, PressInitMs = 5000, TailCoolMs = 55000, TailInitMs = 7500;
        // ---- the claws ----
        public const int HitCheckMs = 2000, WarnMs = 2000;
        public const float HitZ = 150f, HitBonus = 70f; // damage_pos Normal_Att_0
        public const int LeftMs = 5260, RightMs = 5240, DoubleMs = 3480, PressMs = 2840;
        public const float LeftX = 610f, LeftY = 0f, RightX = 610f, RightY = 100f, ClawRange = 350f; // Damage_Area_Size_left / _right
        public const float DoubleX = 580f, DoubleWarnX = 650f, DoubleRange = 400f; // Damage_Area_Size_double
        public const float PressRange = 600f; // Damage_Area_Size_Pressure
        public const int DoubleLunge0 = 1920, DoubleLunge1 = 2000, PressLunge0 = 2000, PressLunge1 = 2040;
        public const float DoubleLungeSpeed = 1000f, PressLungeSpeed = 50f;
        public const int DoubleDropMs = 3000, DoubleDrops = 3;
        public const float DropFromX = 550f, DropX = 550f, DropSpreadX = 400f, DropSpreadY = 300f;
        // ---- TailPut ----
        public const int TailStartMs = 720, TailLoopMs = 5000, TailSwampEveryMs = 120, TailSwampOffMs = 4500, TailEndMs = 440, TailTargets = 2;
        public const float SwampX = -550f, SwampRandX = 100f, SwampRandY = 50f;
        public const float TargetX = -500f, TargetY = 20f, TargetSpeed = 450f;
        public const int TargetThornEveryMs = 300, TargetCheckMs = 100, ThornJitterX = 30, ThornJitterY = 10;
        // ---- ShiftTo2Phase ----
        public const int ShiftMove0 = 1440, ShiftMove1 = 2100, ShiftImageMs = 2100, ShiftWarnMs = 2100, ShiftWarnSize = 800, ShiftWarnTimeMs = 1200, ShiftWarnPostMs = 100;
        public const int ShiftNameHide0 = 1440, ShiftNameHide1 = 3360;
        public const int ShiftPushMs = 3360, ShiftPushTimeMs = 300, ShiftMove2 = 3360, ShiftMove3 = 3480, ShiftCrackMs = 3480;
        public const float PushSpeed = 2000f, PushVyMax = 50f, ShiftCrackRange = 400f, ShiftCrackZ = 150f, ShiftCrackBonus = 70f;
        public const int ScopeEndMs = 4600;
        public const string ShiftNotice = "죽음을 자초하는구나! 이제 곱게 죽여주지 않겠다!"; // <7::Sparazzi_Raid_Shift_phase> (r10/dragon-strings.txt)
    }

    public partial class RaidSimulation
    {
        public const int DragonActSpzLeft = SpirazziPhase2Rules.ActLeft,
            DragonActSpzRight = SpirazziPhase2Rules.ActRight,
            DragonActSpzDouble = SpirazziPhase2Rules.ActDouble,
            DragonActSpzPress2 = SpirazziPhase2Rules.ActPress,
            DragonActSpzTailPut = SpirazziPhase2Rules.ActTailPut;
        public const string SpirazziHitLeft = "SpirazziLeftHit",
            SpirazziHitRight = "SpirazziRightHit",
            SpirazziHitDouble = "SpirazziDoubleHit",
            SpirazziHitPress2 = "SpirazziPressure2Hit",
            SpirazziHitShift = "SpirazziShiftCrackHit";

        public static bool SpirazziPhase2Kind(NabelObjectiveKind k) => k == NabelObjectiveKind.SpirazziTailTarget;

        bool SpirazziPhase2Uninterruptible => DragonAction == DragonActSpzTailPut;

        // name hidden (frames 8 .. 13 of the transition)
        public bool SpirazziNameHidden
        {
            get
            {
                if (!InDragonBossRoom || BakalDragon != DragonRules.Spirazzi || DragonAction != DragonActPhaseShift)
                {
                    return false;
                }

                int ms = DragonRules.Ms(TickIndex - DragonActionTick);
                return ms >= SpirazziPhase2Rules.ShiftNameHide0 && ms < SpirazziPhase2Rules.ShiftNameHide1;
            }
        }

        // [init cooltime]s (counted from Spirazzi's spawn = the incoming, as the phase-1 attacks; PROJECT RULE)
        void SpirazziPhase2InitCooltimes()
        {
            DvCool(SpirazziPhase2Rules.VLeftReady, SpirazziPhase2Rules.LeftInitMs);
            DvCool(SpirazziPhase2Rules.VRightReady, SpirazziPhase2Rules.RightInitMs);
            DvCool(SpirazziPhase2Rules.VDoubleReady, SpirazziPhase2Rules.DoubleInitMs);
            DvCool(SpirazziPhase2Rules.VPressReady, SpirazziPhase2Rules.PressInitMs);
            DvCool(SpirazziPhase2Rules.VTailReady, SpirazziPhase2Rules.TailInitMs);
        }

        // Sparazzi_2Phase.lua lines of this round: true = started (in cooltime -> false = the next line)
        bool TryStartSpirazziPhase2(int pick)
        {
            switch (pick)
            {
                case 0:
                    if (!DvReady(SpirazziPhase2Rules.VLeftReady)) return false;
                    SpzpBegin(DragonActSpzLeft, SpirazziPhase2Rules.VLeftReady, SpirazziPhase2Rules.LeftCoolMs, SpirazziPhase2Rules.VLefts, "SpirazziLeftStart");
                    return true;
                case 2:
                    if (!DvReady(SpirazziPhase2Rules.VRightReady)) return false;
                    SpzpBegin(DragonActSpzRight, SpirazziPhase2Rules.VRightReady, SpirazziPhase2Rules.RightCoolMs, SpirazziPhase2Rules.VRights, "SpirazziRightStart");
                    return true;
                case 4:
                    if (!DvReady(SpirazziPhase2Rules.VDoubleReady)) return false;
                    SpzpBegin(DragonActSpzDouble, SpirazziPhase2Rules.VDoubleReady, SpirazziPhase2Rules.DoubleCoolMs, SpirazziPhase2Rules.VDoubles, "SpirazziDoubleStart");
                    return true;
                case 8:
                    if (!DvReady(SpirazziPhase2Rules.VPressReady)) return false;
                    SpzpBegin(DragonActSpzPress2, SpirazziPhase2Rules.VPressReady, SpirazziPhase2Rules.PressCoolMs, SpirazziPhase2Rules.VPresses, "SpirazziPressure2Start");
                    return true;
                case 14:
                    if (!DvReady(SpirazziPhase2Rules.VTailReady)) return false;
                    SpzpBegin(DragonActSpzTailPut, SpirazziPhase2Rules.VTailReady, SpirazziPhase2Rules.TailCoolMs, SpirazziPhase2Rules.VTails, "SpirazziTailPutStart");
                    return true;
            }

            return false;
        }

        void SpzpBegin(int action, int readySlot, int coolMs, int countSlot, string emit)
        {
            SetDragonAction(action);
            DvCool(readySlot, coolMs);
            DragonVar[countSlot]++;
            SpzpSub(SpirazziPhase2Rules.SubStart);
            var b = HrPx();
            DragonVar[SpirazziPhase2Rules.VFromX] = (int)Math.Round(b.x);
            DragonVar[SpirazziPhase2Rules.VFromY] = (int)Math.Round(b.y);
            Emit(emit, Boss.Position, DragonFacing, -1);
        }

        void SpzpSub(int sub)
        {
            SetDragonSub(sub);
            DragonVar[SpirazziPhase2Rules.VSeg] = 0;
            DragonVar[SpirazziPhase2Rules.VDone] = 0;
        }

        bool SpzpOnce(int bit)
        {
            if ((DragonVar[SpirazziPhase2Rules.VDone] & bit) != 0)
            {
                return false;
            }

            DragonVar[SpirazziPhase2Rules.VDone] |= bit;
            return true;
        }

        // the dragon's steps of this round; true = handled
        bool StepSpirazziPhase2(int ms)
        {
            switch (DragonAction)
            {
                case DragonActSpzLeft:
                    StepSpzClaw(SpirazziPhase2Rules.LeftX, SpirazziPhase2Rules.LeftY, SpirazziPhase2Rules.ClawRange, SpirazziPhase2Rules.LeftMs, SpirazziHitLeft, "SpirazziLeftHit");
                    return true;
                case DragonActSpzRight:
                    StepSpzClaw(SpirazziPhase2Rules.RightX, SpirazziPhase2Rules.RightY, SpirazziPhase2Rules.ClawRange, SpirazziPhase2Rules.RightMs, SpirazziHitRight, "SpirazziRightHit");
                    return true;
                case DragonActSpzDouble:
                    StepSpzDouble();
                    return true;
                case DragonActSpzPress2:
                    StepSpzPress2();
                    return true;
                case DragonActSpzTailPut:
                    StepSpzTailPut();
                    return true;
            }

            return false;
        }

        // SET SPEED X `speed` from t0 to t1 (forward by facing) from the act's start point
        void SpzpLunge(int t, int t0, int t1, float speed)
        {
            if (t < t0)
            {
                return;
            }

            float dx = (Math.Min(t, t1) - t0) * speed / 1000f;
            HrSetPx(DragonVar[SpirazziPhase2Rules.VFromX] + DragonFacing * dx, DragonVar[SpirazziPhase2Rules.VFromY], true);
        }

        // =========================== 0 0_Left / 2 1_Right ===========================
        void StepSpzClaw(float hx, float hy, float range, int endMs, string tag, string emit)
        {
            int t = DragonSubMs;

            if (t > SpirazziPhase2Rules.HitCheckMs && SpzpOnce(1))
            {
                var b = HrPx();
                SpzrAreaHit(new Vector2(b.x + DragonFacing * hx, b.y + hy), range, SpirazziPhase2Rules.HitZ, SpirazziPhase2Rules.HitBonus, tag, DragonAction);
                Emit(emit, Boss.Position, DragonFacing, -1);
            }

            if (t >= endMs)
            {
                HrEnd();
            }
        }

        // =========================== 4 2_Double ===========================
        void StepSpzDouble()
        {
            int t = DragonSubMs;
            SpzpLunge(t, SpirazziPhase2Rules.DoubleLunge0, SpirazziPhase2Rules.DoubleLunge1, SpirazziPhase2Rules.DoubleLungeSpeed);

            if (t > SpirazziPhase2Rules.HitCheckMs && SpzpOnce(1))
            {
                var b = HrPx();
                SpzrAreaHit(new Vector2(b.x + DragonFacing * SpirazziPhase2Rules.DoubleX, b.y), SpirazziPhase2Rules.DoubleRange, SpirazziPhase2Rules.HitZ, SpirazziPhase2Rules.HitBonus, SpirazziHitDouble, DragonActSpzDouble);
                Emit("SpirazziDoubleHit", Boss.Position, DragonFacing, -1);
            }

            if (t >= SpirazziPhase2Rules.DoubleDropMs && SpzpOnce(2))
            {
                SpzpDoubleDrops();
            }

            if (t >= SpirazziPhase2Rules.DoubleMs)
            {
                HrEnd();
            }
        }

        // frame 9: three drops (109085181 + random(2)) from PARENT (550, 0) to (x -+ 550 - random(400) + 200, y - (random(300) - 150)) forward;
        //  ARG random(100) + 150 (the arc height) is drawn only
        void SpzpDoubleDrops()
        {
            var g = CurrentDragonGeo;
            var a = HrPx();

            for (int k = 0; k < SpirazziPhase2Rules.DoubleDrops; k++)
            {
                uint big = NextRandom() % 2;
                float x = a.x + DragonFacing * SpirazziPhase2Rules.DropX - (NextRandom() % (uint)SpirazziPhase2Rules.DropSpreadX) + SpirazziPhase2Rules.DropSpreadX / 2,
                    y = a.y - ((NextRandom() % (uint)SpirazziPhase2Rules.DropSpreadY) - SpirazziPhase2Rules.DropSpreadY / 2);
                NextRandom(); // random(100) + 150 (height)
                var o = SpawnDragonObject(NabelObjectiveKind.SpirazziDrop, DragonRules.World(g, x, y), DragonFacing);
                o.Variant = (int)big;
                o.Anchor = DragonRules.World(g, a.x + DragonFacing * SpirazziPhase2Rules.DropFromX, a.y);
                o.Counter = 0;
            }

            Emit("SpirazziPoisonDrops", Boss.Position, DragonFacing, -1);
        }

        // =========================== 8 4_Pressure ===========================
        void StepSpzPress2()
        {
            int t = DragonSubMs;
            SpzpLunge(t, SpirazziPhase2Rules.PressLunge0, SpirazziPhase2Rules.PressLunge1, SpirazziPhase2Rules.PressLungeSpeed);

            if (t > SpirazziPhase2Rules.HitCheckMs && SpzpOnce(1))
            {
                SpzrAreaHit(HrPx(), SpirazziPhase2Rules.PressRange, SpirazziPhase2Rules.HitZ, SpirazziPhase2Rules.HitBonus, SpirazziHitPress2, DragonActSpzPress2);
                Emit("SpirazziPressure2Hit", Boss.Position, DragonFacing, -1);
            }

            if (t >= SpirazziPhase2Rules.PressMs)
            {
                HrEnd();
            }
        }

        // =========================== 14 TailPut ===========================
        void StepSpzTailPut()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case SpirazziPhase2Rules.SubStart:
                    if (t >= SpirazziPhase2Rules.TailStartMs)
                    {
                        SpzpSub(SpirazziPhase2Rules.SubLoop);
                        SpzpTailTargets();
                        Emit("SpirazziTailPutLoop", Boss.Position, DragonFacing, -1);
                    }

                    return;
                case SpirazziPhase2Rules.SubLoop:
                    {
                        int w = Math.Min(SpzrWindows(t, SpirazziPhase2Rules.TailSwampEveryMs), SpirazziPhase2Rules.TailSwampOffMs / SpirazziPhase2Rules.TailSwampEveryMs);
                        var g = CurrentDragonGeo;

                        while (DragonVar[SpirazziPhase2Rules.VSeg] < w)
                        {
                            DragonVar[SpirazziPhase2Rules.VSeg]++;
                            var b = HrPx();
                            float x = b.x + DragonFacing * (SpirazziPhase2Rules.SwampX + NextRandom() % (uint)SpirazziPhase2Rules.SwampRandX),
                                y = b.y + NextRandom() % (uint)SpirazziPhase2Rules.SwampRandY;
                            var at = DragonRules.World(g, x, y);

                            if (DragonRules.Walkable(g, at))
                            {
                                TrySpawnSwamp(at, 1); // MOVABLE POS ONLY, ARG 1
                            }
                        }

                        if (t > SpirazziPhase2Rules.TailLoopMs)
                        {
                            SpzpTailTargetsOff();
                            SpzpSub(SpirazziPhase2Rules.SubEnd);
                            Emit("SpirazziTailPutEnd", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                default:
                    if (t >= SpirazziPhase2Rules.TailEndMs)
                    {
                        HrEnd();
                    }

                    return;
            }
        }

        // ON SET ACTION: GET TARGET RANDOM 2 -> a tailputtarget at each (selection sampling over the living players of the room)
        void SpzpTailTargets()
        {
            int alive = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    alive++;
                }
            }

            int want = Math.Min(SpirazziPhase2Rules.TailTargets, alive), picked = 0, left = alive;
            var g = CurrentDragonGeo;
            var b = HrPx();

            for (int i = 0; i < Players.Count && picked < want; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                if (NextRandom() % (uint)left < (uint)(want - picked))
                {
                    // LIMIT 1 TELEPORT to Spirazzi (-500, 20)
                    var at = DragonRules.Clamp(g, DragonRules.World(g, b.x + DragonFacing * SpirazziPhase2Rules.TargetX, b.y + SpirazziPhase2Rules.TargetY));
                    var o = SpawnDragonObject(NabelObjectiveKind.SpirazziTailTarget, at, DragonFacing);
                    o.OwnerId = p.Id;
                    o.Progress = 0; // CHECK TIME 300 windows made
                    o.Counter = 0;
                    picked++;
                }

                left--;
            }
        }

        void SpzpTailTargetsOff()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.SpirazziTailTarget)
                {
                    o.Active = false;
                }
            }

            EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.SpirazziTailTarget);
        }

        void UpdateSpirazziPhase2Objects()
        {
            var g = CurrentDragonGeo;
            bool dead = false;
            int count = EldirObjects.Count;

            for (int i = 0; i < count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.SpirazziTailTarget)
                {
                    continue;
                }

                // CHECK TIME 100: Spirazzi not in etc 14 (the TailPut loop) -> DESTROY
                if (DragonWindowCrossed(o.SpawnTick, SpirazziPhase2Rules.TargetCheckMs)
                    && (DragonAction != DragonActSpzTailPut || DragonSub != SpirazziPhase2Rules.SubLoop))
                {
                    o.Active = false;
                    dead = true;
                    continue;
                }

                // HOMING to its player at 450 map px / s (STOP IF LOST TARGET)
                var p = Players.Find(q => q.Id == o.OwnerId);
                var c = DragonRules.Px(g, o.Position);

                if (p != null && p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    var to = DragonRules.Px(g, p.Position);
                    float dx = to.x - c.x, dy = to.y - c.y, len = (float)Math.Sqrt(dx * dx + dy * dy), step = SpirazziPhase2Rules.TargetSpeed * FixedStep;

                    if (len > 0f)
                    {
                        float k = Math.Min(1f, step / len);
                        c = new Vector2(c.x + dx * k, c.y + dy * k);
                        o.Position = DragonRules.Clamp(g, DragonRules.World(g, c.x, c.y));
                        c = DragonRules.Px(g, o.Position);
                    }
                }

                // CHECK TIME 300: a BigTailThorn at (legacyRandom(-30, 30), legacyRandom(-10, 10)), MOVABLE POS ONLY
                int w = SpzrWindows(DragonRules.Ms(TickIndex - o.SpawnTick), SpirazziPhase2Rules.TargetThornEveryMs);

                while (o.Progress < w)
                {
                    o.Progress++;
                    var at = DragonRules.World(
                        g,
                        c.x + SrRange(-SpirazziPhase2Rules.ThornJitterX, SpirazziPhase2Rules.ThornJitterX),
                        c.y + SrRange(-SpirazziPhase2Rules.ThornJitterY, SpirazziPhase2Rules.ThornJitterY));

                    if (!DragonRules.Walkable(g, at))
                    {
                        continue;
                    }

                    var th = SpawnDragonObject(NabelObjectiveKind.SpirazziThorn, at, 0);
                    th.Variant = 0; // 109085174 + random(3): the big thorn
                    th.Counter = 0;
                    o.Counter++;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.SpirazziTailTarget);
            }
        }

        // =========================== ShiftTo2Phase ===========================
        void BeginSpzShift()
        {
            EnterDragonPhaseTwo(DragonRules.Spirazzi, true); // frame 0: cur_phase 2, LAST / AI changes
            Boss.DragonInvincibleUntil = 0; // FRAME SET 0: IMPROVED INVINCIBLE REMOVE 'SOURCE'
            DragonTurnReady = TickIndex + DragonRules.Ticks(SpirazziRules.TurnCheckMs); // proc T1 RESET / ON
            DragonVar[SpirazziPhase2Rules.VShifts]++;
            SpzpSub(SpirazziPhase2Rules.SubStart);
            DragonVar[SpirazziPhase2Rules.VPushMask] = 0;

            // every bigpoisonswamp -> SET CUSTOM ACTION 2 (End)
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.SpirazziSwamp && o.State != 2 && o.State != 3)
                {
                    o.State = 2;
                    o.StateStartTick = TickIndex;
                }
            }

            Emit("SpirazziShiftStart", Boss.Position, DragonFacing, -1);
        }

        void StepSpzShift(int ms)
        {
            const float cx = SpirazziRestoreRules.MapCenterX, cy = SpirazziRestoreRules.MapCenterY;

            if (ms >= SpirazziPhase2Rules.ShiftMove0 && SpzpOnce(1))
            {
                var b = HrPx();
                DragonVar[SpirazziPhase2Rules.VFromX] = (int)Math.Round(b.x);
                DragonVar[SpirazziPhase2Rules.VFromY] = (int)Math.Round(b.y);

                if (Math.Abs(cx - b.x) > .5f)
                {
                    DragonFacing = cx > b.x ? 1 : -1; // SET DIRECTION TO MAP XPOS map_center_x
                }

                Emit("SpirazziShiftRise", Boss.Position, DragonFacing, -1);
            }

            if (ms >= SpirazziPhase2Rules.ShiftMove0 && ms <= SpirazziPhase2Rules.ShiftMove1 + 20)
            {
                float u = HrAccel(SrFrac(ms, SpirazziPhase2Rules.ShiftMove0, SpirazziPhase2Rules.ShiftMove1));
                float x0 = DragonVar[SpirazziPhase2Rules.VFromX], y0 = DragonVar[SpirazziPhase2Rules.VFromY];
                HrSetPx(x0 + (cx - x0) * u, y0 + (cy - y0) * u, true);
            }

            if (ms >= SpirazziPhase2Rules.ShiftPushMs && SpzpOnce(2))
            {
                // frame 13: the push of every player + the x move to map_center_x (from here, REVERSE ACCEL)
                var b = HrPx();
                DragonVar[SpirazziPhase2Rules.VFromX] = (int)Math.Round(b.x);
                var g = CurrentDragonGeo;
                int mask = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Id < 0 || p.Id >= SpirazziPhase2Rules.PushSlots || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                    {
                        continue;
                    }

                    float px = DragonRules.Px(g, p.Position).x;
                    bool left = px < b.x || (px == b.x && DragonFacing > 0);

                    if (left)
                    {
                        mask |= 1 << p.Id;
                    }

                    DragonVar[SpirazziPhase2Rules.VPushVy0 + p.Id] = SrRange(-(int)SpirazziPhase2Rules.PushVyMax, (int)SpirazziPhase2Rules.PushVyMax);
                    mask |= 1 << (p.Id + 16); // pushed
                }

                DragonVar[SpirazziPhase2Rules.VPushMask] = mask;
                Emit("SpirazziShiftLand", Boss.Position, DragonFacing, -1);
            }

            if (ms >= SpirazziPhase2Rules.ShiftMove2 && ms <= SpirazziPhase2Rules.ShiftMove3 + 20)
            {
                float x0 = DragonVar[SpirazziPhase2Rules.VFromX];
                float u = HrRevAccel(SrFrac(ms, SpirazziPhase2Rules.ShiftMove2, SpirazziPhase2Rules.ShiftMove3));
                HrSetPx(x0 + (cx - x0) * u, HrPx().y, true);
            }

            if (ms >= SpirazziPhase2Rules.ShiftPushMs && ms < SpirazziPhase2Rules.ShiftPushMs + SpirazziPhase2Rules.ShiftPushTimeMs)
            {
                SpzpPush();
            }

            if (ms >= SpirazziPhase2Rules.ShiftCrackMs && SpzpOnce(4))
            {
                SpzrAreaHit(HrPx(), SpirazziPhase2Rules.ShiftCrackRange, SpirazziPhase2Rules.ShiftCrackZ, SpirazziPhase2Rules.ShiftCrackBonus, SpirazziHitShift, DragonActPhaseShift);
                Emit("SpirazziShiftCrack", Boss.Position, DragonFacing, -1);
            }

            if (ms >= DragonPhaseRules.ShiftMs[DragonRules.Spirazzi])
            {
                HrEnd();
            }
        }

        // SUPER DAMAGE PUSH VELOCITY 2000 (away from the dragon's x), PUSH VELOCITY Y legacyRandom(-50, 50), PUSH TIME 300
        void SpzpPush()
        {
            var g = CurrentDragonGeo;
            int mask = DragonVar[SpirazziPhase2Rules.VPushMask];

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id >= SpirazziPhase2Rules.PushSlots || (mask & (1 << (p.Id + 16))) == 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                float dir = (mask & (1 << p.Id)) != 0 ? -1f : 1f;
                var q = DragonRules.Px(g, p.Position);
                p.Position = DragonRules.Clamp(
                    g,
                    DragonRules.World(g, q.x + dir * SpirazziPhase2Rules.PushSpeed * FixedStep, q.y + DragonVar[SpirazziPhase2Rules.VPushVy0 + p.Id] * FixedStep));
            }
        }
    }
}
