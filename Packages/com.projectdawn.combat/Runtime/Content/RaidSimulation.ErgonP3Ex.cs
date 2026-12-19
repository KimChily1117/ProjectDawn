#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈: the EX system core (Research/ergon-extreme-20261211/p3/sec-B3-ex.md §1-§2).
    //  Proc.act scheduler (§1-1 / §1-3): E22 f31 turns T3 / T6 / T11 on, f32 Gauge_Start (grade 1, Saved_Num 1, appendage 0 = taken +15 %);
    //   T3 (CHECK TIME 100 after it is turned on) -> Init_Ex_Time (End = now + 30000, interval 300) -> T4 every 300 ms gauge + 1 (clamp 100),
    //   at End -> T5: boss idle (IS TARGET STATE 0, reading) and a living player -> SET ATTACK ACTION 20 (Attack_Ex_Pre, 5880 ms) ->
    //   f0 Next = Save[Saved_Num], f21 Attack_Ex_On = 1, f27 SET ATTACK ACTION Next (slots 13..19).
    //   Reset_Action_Num: Save 0,1,2,4,5,6 = a permutation of 13..18, Save 3 = Save 7 = 19 (EX6); T6 reshuffles when Saved_Num >= 8.
    //  EX end (each EX file calls ErgonP3ExEnd at its Update_Action_Num frame): Saved_Num + 1, Ex_On 0, the judge object 109123368
    //   (row Judge: +10 ms gauge < 1 = fail / else success k: gauge 0, appendage k (15 / 25 / 40 / 60), grade + 1; HP_Loss_Grade + 1 clamp 3;
    //   success: 3 purple beads per living player fly to the boss; +500 ms notice + destroy), Proc T7 -> T3 -> T4 (the next 30 s charge).
    //  EX6 end (E18 f11): Proc T12 = 10 s DamageBonus window -> T13 removes every appendage and grade = 0.
    //  Gauge decrease while Ex_On (§2-1): ErgonP3HurtExtra (per hit player: a for party < 4, b for party == 4 = a x n / b x n).
    //  Taken damage: appendage k adds (PROJECT RULE B3-1, additive) to ErgonFinalTakenRate.
    //  PROJECT RULES: B3-2 the judge's unconditional T2 runs once on a failure too (the repeated reading is 미확인); B3-3 IS TARGET STATE 0
    //   = the boss is idle (VAct < 0 or Stay); B3-4 ErgonAiHold (tests / QA) also holds T5 (the clock keeps counting).
    //  미확인 (kept out): HP LOSS APPENDAGE meaning (HP_Loss_Grade is stored, no player effect), c:Attack_Rate_Up (not defined -> + 0),
    //   ex_pre_camera 109122920 (never created), Pre f0-2 z +60 float (client), UI CUSTOM VALUE INFO 1 1 vs 0 1.
    //  State: ErgonP2Var 100-135 (core), 136-143 (stack sphere / void, ErgonP3Sphere.cs), 144-191 (EX scratch, cleared when an EX starts);
    //   obj kinds 300-301 (core), 302-319 (sphere / void), 320-359 EX0 / EX1, 360-399 EX2 / EX3, 400-439 EX4 / EX5, 440-479 EX6.
    public static partial class ErgonP3Rules
    {
        public const int ActPre = 3120; // slot 20 Attack_Ex_Pre
        public const int ExSlotFirst = 13, ExSlotLast = 19, ExSix = 19;
        public const int PExGauge = 100, PExOn = 101, PExGrade = 102, PHpLossGrade = 103, PSaved = 104, PSave0 = 105; // 105..112 = Save 0..7
        public const int PNext = 113, PExEnd = 114, PProc = 115, PProcAt = 116, PExRemain = 117, PBonusEnd = 118, PAppMask = 119,
            PExSlot = 120, PExStart = 121, PExCount = 122, PJudgeLast = 123, PGaugeUi = 124;
        public const int PExScratch0 = 144, PExScratchEnd = 191; // EX-local state, cleared when an EX action starts (Pre f27)
        // Proc states (PProc): which of T3 / T4 / T5 is on
        public const int ProcOff = 0, ProcT3 = 1, ProcT4 = 2, ProcT5 = 3;
        public const int ExTimeMs = 30000, ExGaugeMax = 100, ExIntervalMs = 300, ProcCheckMs = 100; // o:Attack_Ex_Time, c:Attack_Ex_Gauge_Max
        public const int SavedMax = 8, GradeMax = 4, HpLossGradeMax = 3, BonusWindowMs = 10000; // o:BonusDamage_Time
        public static readonly int[] Appendage = { 15, 25, 40, 60 }; // c:Attack_Ex_Appendage_0..3
        public const int JudgeMs = 10, JudgeNoticeMs = 500, JudgeLifeMs = 1000; // gauge_object.obj T1 CHECK TIME 10, B5 +500, T5 1000
        public const int PurpleFlyMs = 1000, PurpleEndMs = 920; // gauge_purple.act / gauge_purple_end.act

        public static readonly ErgonRules.Act[] ActsEx =
        {
            // attack_pre_00_body.ani 28 fr 5980 (LOOP 0), [IGNORE HIT STUN] [UNINTERRUPTIBLE]; f5 @1360, f21 @3280, f27 @5880 -> next EX
            ErgonRules.NewAct(ActPre, "ergon3_attack_ex_pre", "조화를 이룬 자", "100x3 1000 60 120x16 200 100x4 2000 100", hold: true),
        };
    }

    public static partial class ErgonP3Obj
    {
        public const int Judge = 300, PurpleBead = 301; // gauge_object 109123368 (no picture) / gauge_object_purple 109123539
    }

    public partial class RaidSimulation
    {
        // ---------------- public reads (client HUD) ----------------
        public int ErgonP3ExGauge => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PExGauge] : 0;
        public bool ErgonP3ExOn => ErgonPhase3 && ErgonP2Var[ErgonP3Rules.PExOn] != 0;
        public int ErgonP3ExGrade => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PExGrade] : 0;
        public int ErgonP3HpLossGrade => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PHpLossGrade] : 0;
        public bool ErgonP3GaugeUi => ErgonPhase3 && ErgonP2Var[ErgonP3Rules.PGaugeUi] != 0; // Ergon_Pattern_UI attached (Proc T11 / T7)
        public int ErgonP3BonusEndTick => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PBonusEnd] : 0; // DamageBonus_UI (reverse gauge) until this tick
        public int ErgonP3AppendageMask => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PAppMask] : 0;
        public int ErgonP3TakenAppendage
        {
            get
            {
                int sum = 0, m = ErgonP3AppendageMask;

                for (int k = 0; k < ErgonP3Rules.Appendage.Length; k++)
                {
                    if ((m & 1 << k) != 0) sum += ErgonP3Rules.Appendage[k];
                }

                return sum;
            }
        }

        public bool ErgonP3ProcHold; // tests: freeze the whole Proc (no charge, no EX)

        int ErgonP3Ms(int ticks) => (int)(ticks * 1000L / 60);
        int ErgonP3Ticks(int ms) => (ms * 60 + 999) / 1000;

        // ---------------- E22 hooks ----------------
        // E22 f31 T12 B13: Proc T3 / T6 / T11 on (T6 is a level check, always evaluated here)
        void ErgonP3ProcStart()
        {
            var q = ErgonP2Var;
            q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT3;
            q[ErgonP3Rules.PProcAt] = TickIndex + ErgonP3Ticks(ErgonP3Rules.ProcCheckMs);
            q[ErgonP3Rules.PGaugeUi] = 1; // ADD PATTERN UI Ergon_Pattern_UI (+ Ergon_Pattern_UI2 grade / 4)
        }

        // E22 f32 T16 B25 Gauge_Start: grade 1, Saved_Num 1, appendage 0 on the boss
        void ErgonP3GaugeStart()
        {
            var q = ErgonP2Var;
            q[ErgonP3Rules.PExGrade] = 1;
            ErgonP3ResetActionNum(); // Proc T0 (LIMIT 1, at Proc start) already shuffled; Saved_Num is then set to 1
            q[ErgonP3Rules.PSaved] = 1;
            q[ErgonP3Rules.PAppMask] |= 1;
        }

        // Reset_Action_Num (Proc 13090): Save 0,1,2,4,5,6 = 13..18 all different, Save 3 = Save 7 = 19
        void ErgonP3ResetActionNum()
        {
            var q = ErgonP2Var;
            q[ErgonP3Rules.PSaved] = 0;
            int[] pos = { 0, 1, 2, 4, 5, 6 };

            for (int n = 0; n < pos.Length; n++)
            {
                // randomRangeExcept(13, 18, n, previous...): the n-th pick among the values not taken yet
                int left = 6 - n, pick = ErRr(0, left - 1), seen = -1;

                for (int v = 13; v <= 18; v++)
                {
                    bool taken = false;

                    for (int m = 0; m < n; m++)
                    {
                        if (q[ErgonP3Rules.PSave0 + pos[m]] == v) taken = true;
                    }

                    if (!taken && ++seen == pick)
                    {
                        q[ErgonP3Rules.PSave0 + pos[n]] = v;
                        break;
                    }
                }
            }

            q[ErgonP3Rules.PSave0 + 3] = ErgonP3Rules.ExSix;
            q[ErgonP3Rules.PSave0 + 7] = ErgonP3Rules.ExSix;
        }

        // ---------------- Proc (every update) ----------------
        void StepErgonP3Proc()
        {
            var q = ErgonP2Var;

            if (q[ErgonP3Rules.PBattle] == 0 || ErgonP3ProcHold || q[ErgonP3Rules.PLastTick] != 0 /* B4 Last.act */)
            {
                return;
            }

            // T6: Saved_Num >= 8 -> Reset_Action_Num
            if (q[ErgonP3Rules.PSaved] >= ErgonP3Rules.SavedMax)
            {
                ErgonP3ResetActionNum();
            }

            switch (q[ErgonP3Rules.PProc])
            {
                case ErgonP3Rules.ProcT3:
                    if (TickIndex >= q[ErgonP3Rules.PProcAt])
                    {
                        // Init_Ex_Time: End = now + 30000, interval 300 -> T4
                        q[ErgonP3Rules.PExEnd] = TickIndex + ErgonP3Ticks(ErgonP3Rules.ExTimeMs);
                        q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT4;
                        q[ErgonP3Rules.PProcAt] = TickIndex + ErgonP3Ticks(ErgonP3Rules.ExIntervalMs);
                    }

                    break;
                case ErgonP3Rules.ProcT4:
                    if (TickIndex >= q[ErgonP3Rules.PProcAt])
                    {
                        // Update_Ex_Time: gauge + 1 (clamp 0..100); Current >= End -> T5
                        q[ErgonP3Rules.PExGauge] = Math.Min(ErgonP3Rules.ExGaugeMax, q[ErgonP3Rules.PExGauge] + 1);
                        q[ErgonP3Rules.PProcAt] += ErgonP3Ticks(ErgonP3Rules.ExIntervalMs);

                        if (TickIndex >= q[ErgonP3Rules.PExEnd])
                        {
                            q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT5;
                        }
                    }

                    break;
                case ErgonP3Rules.ProcT5:
                    int act = ErgonAiVar[ErgonRules.VAct];

                    if (!ErgonAiHold && (act < 0 || act == ErgonP3Rules.ActStay) && !ErgonNeutralized && Boss.Hp > 0 && ErgonAliveCount() > 0)
                    {
                        q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcOff; // B5: T5 OFF, SET ATTACK ACTION 20
                        BeginErgonAct(ErgonP3Rules.ActPre, false);
                    }

                    break;
            }

            if (q[ErgonP3Rules.PBonusEnd] != 0 && TickIndex >= q[ErgonP3Rules.PBonusEnd])
            {
                // T13 DamageBonus_Reset: grade 0, REMOVE PATTERN UI DamageBonus_UI, DELETE APPENDAGE 15 / 25 / 40 / 60
                q[ErgonP3Rules.PBonusEnd] = 0;
                q[ErgonP3Rules.PExGrade] = 0;
                q[ErgonP3Rules.PAppMask] = 0;
            }
        }

        // ---------------- Attack_Ex_Pre ----------------
        void ErgonP3PreEnter()
        {
            var q = ErgonP2Var;
            int saved = q[ErgonP3Rules.PSaved];

            if (saved >= 0 && saved < ErgonP3Rules.SavedMax)
            {
                q[ErgonP3Rules.PNext] = q[ErgonP3Rules.PSave0 + saved]; // Check_Next_Action_n
            }

            if (saved == 7)
            {
                q[ErgonP3Rules.PGaugeUi] = 0; // B7: PROC T11 OFF (the UI stays until the next re-attach)
            }

            Emit("ErgonP3Pre", Boss.Position, q[ErgonP3Rules.PNext], -1);
        }

        void StepErgonP3Pre(ErgonRules.Act d, double e, double pe)
        {
            var q = ErgonP2Var;

            if (ErFrame(d, 5, e, pe))
            {
                Emit("ErgonP3PreCast", Boss.Position, 0, -1); // R_ERGON_3RD_VO_PREATK, ERGON_3RD_TIME_BULLET_CAST_ST, CastingForceStart
            }

            if (ErFrame(d, 21, e, pe))
            {
                q[ErgonP3Rules.PExOn] = 1; // Update_Ex
                q[ErgonP3Rules.PGaugeUi] = 1; // ADD PATTERN UI (INFO 1 1)
                Emit("ErgonP3ExOn", Boss.Position, 0, -1); // ERGON_3RD_TIME_BULLET_CAST_EXP_ST
            }

            if (ErFrame(d, 27, e, pe))
            {
                int next = q[ErgonP3Rules.PNext];

                if (next < ErgonP3Rules.ExSlotFirst || next > ErgonP3Rules.ExSlotLast)
                {
                    EndErgonAct();
                    return;
                }

                Array.Clear(q, ErgonP3Rules.PExScratch0, ErgonP3Rules.PExScratchEnd - ErgonP3Rules.PExScratch0 + 1);
                q[ErgonP3Rules.PExSlot] = next;
                q[ErgonP3Rules.PExStart] = TickIndex;
                q[ErgonP3Rules.PExCount]++;
                BeginErgonAct(ErgonP3Rules.SlotAct(next), false); // T4 SET ATTACK ACTION o:Next_Action
            }
        }

        // ---------------- EX end / judge (called by the EX files) ----------------
        // Update_Action_Num (+ the judge object 109123368 when judge) + Proc T7 (-> T3 -> T4) + HP LOSS APPENDAGE OFF
        void ErgonP3ExEnd(bool judge = true)
        {
            var q = ErgonP2Var;
            q[ErgonP3Rules.PSaved]++;
            q[ErgonP3Rules.PExOn] = 0;
            q[ErgonP3Rules.PExSlot] = 0;

            if (judge)
            {
                ErgonP3SpawnJudge();
            }

            // T7 (no condition): T3 ON, T11 ON -> Init_Ex_Time 100 ms later
            q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT3;
            q[ErgonP3Rules.PProcAt] = TickIndex + ErgonP3Ticks(ErgonP3Rules.ProcCheckMs);
        }

        // EX6 splits the two: E17 f5 makes the judge object, E18 f11 does Update_Action_Num + T7 + T12
        void ErgonP3SpawnJudge()
        {
            ErgonSpawn(ErgonP3Obj.Judge, ErgonBossPx.x, ErgonBossPx.y, 1, Array.Empty<float>());
            ErgonP2Var[ErgonP3Rules.PGaugeUi] = 0; // T11 re-attaches the UI after the judge object is gone
        }

        void ErgonP3BonusWindow()
        {
            ErgonP2Var[ErgonP3Rules.PBonusEnd] = TickIndex + ErgonP3Ticks(ErgonP3Rules.BonusWindowMs); // Proc T12 DamageTime_Init
            Emit("ErgonP3BonusWindow", Boss.Position, ErgonP3Rules.BonusWindowMs, -1); // NOTICE <7::Ergon_3Phase_Custom>, DamageBonus_UI
        }

        // gauge decrease (§2-1): Minus_Gauge_1 for party < 4 (a), Minus_Gauge_4 for party == 4 (b); n = hit count already folded in by the caller
        public void ErgonP3ExGaugeMinus(int solo, int four, bool needExOn = true)
        {
            var q = ErgonP2Var;

            if (needExOn && q[ErgonP3Rules.PExOn] == 0)
            {
                return;
            }

            int minus = PartyCountForErgon() < 4 ? solo : four;
            q[ErgonP3Rules.PExGauge] = Math.Max(0, Math.Min(ErgonP3Rules.ExGaugeMax, q[ErgonP3Rules.PExGauge] - minus));
        }

        partial void ErgonP3HurtExtra(PlayerState p, int lossK, int gaugeSolo, int gaugeFour)
        {
            if (gaugeSolo != 0 || gaugeFour != 0)
            {
                ErgonP3ExGaugeMinus(gaugeSolo, gaugeFour); // per hit player = a x n / b x n
            }

            // lossK: HP LOSS APPENDAGE k x HP_Loss_Grade (meaning 미확인, not applied)
        }

        // judge object rows: Cur 0 = waiting the 10 ms check, 1 = judged success, 2 = judged fail; destroyed at +500 ms (B5)
        int ErgonP3JudgeStep(int i)
        {
            int b = i * ErgonObjRules.Stride;
            var q = ErgonP2Var;
            float ms = ErgonObjMs(i);

            if (ErgonAliveCount() <= 0)
            {
                return 0; // T4: no living player -> DESTROY
            }

            if (ErgonObj[b + ErgonObjRules.Cur] == 0 && ms >= ErgonP3Rules.JudgeMs)
            {
                int gauge = q[ErgonP3Rules.PExGauge], grade = q[ErgonP3Rules.PExGrade], increase = 0;
                bool success = gauge >= 1;

                if (!success)
                {
                    q[ErgonP3Rules.PExGauge] = 0; // Gauge_Zero
                }
                else if (grade < ErgonP3Rules.GradeMax)
                {
                    q[ErgonP3Rules.PExGauge] = 0; // Gauge_Success_k
                    increase = ErgonP3Rules.Appendage[grade];
                    q[ErgonP3Rules.PExGrade] = grade + 1;
                }

                // T2 Gauge_End: HP_Loss_Grade + 1 (clamp 3); success with an increase -> the boss appendage k (PROJECT RULE B3-2: once)
                q[ErgonP3Rules.PHpLossGrade] = Math.Min(ErgonP3Rules.HpLossGradeMax, q[ErgonP3Rules.PHpLossGrade] + 1);

                if (increase > 0)
                {
                    q[ErgonP3Rules.PAppMask] |= 1 << grade;
                    Emit("ErgonP3Gauge", Boss.Position, increase, -1); // MOMENT MESSAGE <7::Ergon_3Phase_Gauge> "받는 데미지 %d% 증가"
                }

                q[ErgonP3Rules.PJudgeLast] = success ? 1 : 2;
                ErgonObj[b + ErgonObjRules.Cur] = success ? 1 : 2;
                ErgonObj[b + ErgonObjRules.Aux] = increase;
                Emit("ErgonP3Judge", Boss.Position, success ? 1 : 0, -1);

                if (success)
                {
                    // T3 B6: 3 purple beads per living player (POS 0 TARGET 1 TARGET 60) flying to the boss
                    foreach (var p in Players)
                    {
                        if (!ErgonCanHit(p)) continue;
                        var at = ErgonPx(p.Position);

                        for (int n = 0; n < 3; n++)
                        {
                            // P0 / P1 = OFFSET rr(-20, 20) 0 rr(40, 80), P2 / P3 = SPLINE GUIDE rs(-300, 300) 0 rs(-200, 200)
                            float ox = ErRr(-20, 20), oz = ErRr(40, 80), gx = ErHalf() ? -300 : 300, gz = ErHalf() ? -200 : 200;
                            ErgonSpawn(ErgonP3Obj.PurpleBead, at.x, at.y + 1, 1, new[] { ox, oz, gx, gz });
                        }
                    }
                }
            }

            if (ms >= ErgonP3Rules.JudgeMs + ErgonP3Rules.JudgeNoticeMs && ErgonObj[b + ErgonObjRules.Hit] == 0)
            {
                ErgonObj[b + ErgonObjRules.Hit] = 1;
                Emit("ErgonP3JudgeNotice", Boss.Position, 0, -1); // NOTICE <7::Ergon_3Phase_UI> "에르곤의 마력이 더 강력해집니다", then DESTROY
                return 0;
            }

            return 1;
        }

        // ---------------- dispatch (ErgonP3.cs default case / ErgonP3ActEnter / ErgonP3ObjStep) ----------------
        bool ErgonP3ExStep(int id, ErgonRules.Act d, double e, double pe)
        {
            if (id == ErgonP3Rules.ActPre)
            {
                StepErgonP3Pre(d, e, pe);
                return true;
            }

            if (ErgonP3EndStep(id, d, e, pe))
            {
                return true; // B4 End_00 / End_01 / Last (ErgonP3End.cs)
            }

            return ErgonP3Ex01Step(id, d, e, pe) || ErgonP3Ex23Step(id, d, e, pe) || ErgonP3Ex45Step(id, d, e, pe) || ErgonP3Ex6Step(id, d, e, pe);
        }

        void ErgonP3ExEnter(int id)
        {
            if (id == ErgonP3Rules.ActPre)
            {
                ErgonP3PreEnter();
            }

            ErgonP3EndEnter(id); // B4 Neutralize / End_00 / End_01 (ErgonP3End.cs)

            ErgonP3Ex01Enter(id);
            ErgonP3Ex23Enter(id);
            ErgonP3Ex45Enter(id);
            ErgonP3Ex6Enter(id);
        }

        int ErgonP3ExObjStep(int i, int k)
        {
            switch (k)
            {
                case ErgonP3Obj.Judge:
                    return ErgonP3JudgeStep(i);
                case ErgonP3Obj.PurpleBead:
                    return ErgonObjMs(i) < ErgonP3Rules.PurpleFlyMs + ErgonP3Rules.PurpleEndMs ? 1 : 0;
            }

            int r = ErgonP3SphereObjStep(i, k);
            if (r < 0) r = ErgonP3Ex01ObjStep(i, k);
            if (r < 0) r = ErgonP3Ex23ObjStep(i, k);
            if (r < 0) r = ErgonP3Ex45ObjStep(i, k);
            if (r < 0) r = ErgonP3Ex6ObjStep(i, k);
            return r;
        }

        // the shared bullet's Slow self check (ErgonP3Common.cs ErgonP3InAnyTimeBullet) for the EX time zones: timebomb_ring 109119283
        //  (EX0 kind 326 / EX6 kind 450, Loop: Circle_In_Scale <= d <= In x 1.5) and timebomb_ex_0 109122907 (EX0 kind 329, d <= Circle_Scale)
        bool ErgonP3ExInTimeZone(float x, float y, float z)
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                int k = ErgonObjKind(r);

                if (k == ErgonP3Obj.Ex0Ring || k == ErgonP3Obj.Ex0Bomb)
                {
                    if (Ex0SrcArea(r, x, y)) return true;
                }
                else if (k == ErgonP3Obj.X6TbRing && ErgonObjField(r, ErgonObjRules.Cur) == 1)
                {
                    float dx = x - ErgonObjX(r), dy = y - z - ErgonObjY(r), d2 = dx * dx + dy * dy, inner = ErgonObjP(r, 1), outer = inner * 1.5f;
                    if (d2 >= inner * inner && d2 <= outer * outer) return true;
                }
            }

            return false;
        }

        // tests / QA
        public void ForceErgonP3Ex(int slot)
        {
            var q = ErgonP2Var;
            Array.Clear(q, ErgonP3Rules.PExScratch0, ErgonP3Rules.PExScratchEnd - ErgonP3Rules.PExScratch0 + 1);
            q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcOff;
            q[ErgonP3Rules.PExOn] = 1;
            q[ErgonP3Rules.PExGauge] = ErgonP3Rules.ExGaugeMax;
            q[ErgonP3Rules.PExSlot] = slot;
            q[ErgonP3Rules.PExStart] = TickIndex;
            BeginErgonAct(ErgonP3Rules.SlotAct(slot), false);
        }

        public int ErgonP3ExSave(int n) => ErgonP2Var[ErgonP3Rules.PSave0 + n];
        public int ErgonP3Saved => ErgonP2Var[ErgonP3Rules.PSaved];
        public int ErgonP3ProcState => ErgonP2Var[ErgonP3Rules.PProc];
        public int ErgonP3ExSlot => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PExSlot] : 0;
        public void TestErgonP3ExEnd(bool judge = true) => ErgonP3ExEnd(judge);
    }
}
