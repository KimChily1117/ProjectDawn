#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B4 -- 은자 에르곤 극 3페이즈: neutralize / wipe wait / Last (sec-B3-ex.md §2-5, sec-C3-flow-map-resources.md §1-9 .. §1-12).
    //  Neutralize.act (ErgonP3.cs ActNeutralize, 15000 ms): f0 Init_Neutralize = the remaining EX time is kept, PROC T4 / T5 OFF (the gauge stops),
    //   T1 / T2 DESTROY the listed passive objects (P3DestroyNeutralize below, by original index), T3 the chasing seat sphere -> custom 4 (End);
    //   ON SET T6: Attack_Ex_On == 1 -> Update_Action_Num without the judge object (no grade / gauge change) + PROC T7;
    //   f74 @14800 Last_Neutralize: End = kept + now, PROC T4 ON.
    //  PROJECT RULE B4-1: the T0 / T6 order is 미확인 (the kept time differs); an EX cut by the neutralize restarts the full 30 s charge when the
    //   neutralize ends (sec-C3 §1-9 reading), the gauge is frozen during the 15 s. PROC T15 (recovery state ends early -> T4 ON) never differs
    //   here: the act always runs its 15000 ms.
    //  End_00 (etc 66, Proc T14 CHECK TIME 50: no living player): Init_End keeps the remaining EX time, PROC T4 OFF; f1 end_camera +
    //   ERGON_3RD_EGO_APPEAR_01; f3 @540 incomming_crack_manager 109119012, the notice by c:legion_retry_count (End_First / Second / Third /
    //   rs(End_0..2)) + voice; inner loop f5-f8 x 1001; T3 CHECK TIME 100: a living player -> End_01.
    //  End_01 (etc 67, 1900 ms): f0 Last_End (End = kept + now), PROC T4 / T14 ON, crack manager off; f3 @500 cracks 109119010 removed.
    //  PROJECT RULE B4-2: c:legion_retry_count = the End_00 count of this fight (the engine's counter is 미확인). B4-3: the raid's own wipe rule
    //   (revive window / Defeat) still decides the failure (the data has no defeat command, engine question 5). B4-4: Proc T14 is on from the
    //   battle start (its first enabler is 미확인, sec-C3 §1-13).
    //  Last.act (HP 0, 3500 ms): f0 T1 / T2 DESTROY the listed passive objects, sphere / void off; PROJECT RULE B4-5: the clear (Victory) comes at
    //   the end of Last.act (HP 0 moment vs Last end = engine question 7), the boss takes no further action meanwhile.
    public static partial class ErgonP3Rules
    {
        public const int ActEnd00 = 3266, ActEnd01 = 3267; // etc 66 / 67
        public const int PProcPaused = 125, PLastTick = 126, PEndRetry = 127, PNeutralCut = 128; // core slots (ErgonP3Ex.cs header 100-135)
        public const int NeutralLastFrame = 74, LastMs = 3500;
        public const int ProcT14Ms = 50, End00ReviveMs = 100;

        public static readonly ErgonRules.Act[] ActsEnd =
        {
            // end_00_body.ani 9 fr 120 120 300 100 100 200 200 200 200, inner loop f5-f8 x 1001 (the step never ends it), [UNINTERRUPTIBLE]
            ErgonRules.NewAct(ActEnd00, "ergon3_end_00", "조화를 이룬 자", "120 120 300 100 100 200x4", hold: true),
            ErgonRules.NewAct(ActEnd01, "ergon3_end_01", "조화를 이룬 자", "100 100 300 100 100 1000 100 100", hold: true), // 1900
        };

        // Neutralize.act T1 + T2 [IS INDEX] lists (boss-acts-annotated.txt 12968-12985) mapped to the project kinds by their original index
        //  (generated 2026-12-12 from the kind comments; 109119010 crack = Crack; objects without a listed index stay, e.g. the EX avatars)
        static readonly int[] DestroyKinds =
        {
            200, 202, 203, 204, 205, 206, 207, 209, 221, 222, 223, 224, 225, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238,
            260, 261, 263, 264, 265, 266, 267, 268, 269, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279, 280, 282, 283,
            305, 306, 320, 322, 323, 325, 326, 343, 345, 364, 410, 421, 443, 444, 450,
        };

        // Last.act's list is the same without 109123558 (attack_4_teleport_object, kind 232)
        public static bool DestroyedBy(int kind, bool last) => (!last || kind != 232) && Array.IndexOf(DestroyKinds, kind) >= 0;
    }

    public partial class RaidSimulation
    {
        public bool ErgonP3InLast => ErgonPhase3 && ErgonP2Var[ErgonP3Rules.PLastTick] != 0;
        public int ErgonP3EndRetry => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PEndRetry] : 0;

        void ErgonP3DestroyListed(bool last)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int k = ErgonObjKind(i);

                if (k != 0 && ErgonP3Rules.DestroyedBy(k, last))
                {
                    ErgonKill(i);
                }
            }
        }

        // PROC T4 OFF with the remaining EX time kept (Init_Neutralize / Init_End); a pending T3 is folded in (its Init_Ex_Time comes later)
        void ErgonP3ProcPause()
        {
            var q = ErgonP2Var;

            if (q[ErgonP3Rules.PProcPaused] != 0)
            {
                return;
            }

            switch (q[ErgonP3Rules.PProc])
            {
                case ErgonP3Rules.ProcT4:
                    q[ErgonP3Rules.PExRemain] = Math.Max(0, q[ErgonP3Rules.PExEnd] - TickIndex);
                    break;
                case ErgonP3Rules.ProcT3:
                    q[ErgonP3Rules.PExRemain] = ErgonP3Ticks(ErgonP3Rules.ExTimeMs);
                    break;
                case ErgonP3Rules.ProcT5:
                    q[ErgonP3Rules.PExRemain] = 0;
                    break;
                default:
                    // no charge running = Attack_Ex_Pre or an EX (Proc T5 already OFF): the kept End - Current is <= 0, so after the resume
                    //  T4 reaches End at once and T5 waits for the next idle (a wipe or a neutralize has set T3 before: no repeat)
                    if (q[ErgonP3Rules.PBattle] == 0) return;
                    q[ErgonP3Rules.PExRemain] = 0;
                    break;
            }

            q[ErgonP3Rules.PProcPaused] = 1;
            q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcOff;
        }

        // Last_Neutralize / Last_End: End = kept + now, PROC T4 ON
        void ErgonP3ProcResume()
        {
            var q = ErgonP2Var;

            if (q[ErgonP3Rules.PProcPaused] == 0)
            {
                return;
            }

            q[ErgonP3Rules.PProcPaused] = 0;
            q[ErgonP3Rules.PExEnd] = TickIndex + q[ErgonP3Rules.PExRemain];
            q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT4;
            q[ErgonP3Rules.PProcAt] = TickIndex + ErgonP3Ticks(ErgonP3Rules.ExIntervalMs);
        }

        // ---------------- Neutralize.act ----------------
        void ErgonP3NeutralizeEnter()
        {
            var q = ErgonP2Var;

            if (q[ErgonP3Rules.PExOn] != 0 || q[ErgonP3Rules.PExSlot] != 0)
            {
                // T6: Update_Action_Num without the judge, PROC T7 (B4-1: the 30 s charge restarts when the neutralize ends)
                q[ErgonP3Rules.PSaved]++;
                q[ErgonP3Rules.PExOn] = 0;
                q[ErgonP3Rules.PExSlot] = 0;
                q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT3;
                q[ErgonP3Rules.PNeutralCut] = 1;
                Emit("ErgonP3ExCut", Boss.Position, 0, -1);
            }

            ErgonP3ProcPause();
            ErgonP3DestroyListed(false);
            ErgonP3SphereEndAll(); // T3
            Emit("ErgonP3Neutralize", Boss.Position, ErgonP3Rules.NeutralizeMs, -1); // AWAKEN_FOREST_GROGGY_EXP_ST / LOOP_ST, SHAKING 4 200, TARGET CASTING
        }

        void ErgonP3NeutralizeStep(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 2, e, pe))
            {
                Emit("ErgonP3Groggy", Boss.Position, 0, -1); // Groggy_05 / Groggy_00 + R_ERGON_3RD_VO_GROGGY
            }

            if (ErFrame(d, ErgonP3Rules.NeutralLastFrame, e, pe))
            {
                ErgonP2Var[ErgonP3Rules.PNeutralCut] = 0;
                ErgonP3ProcResume();
                Emit("ErgonP3GroggyEnd", Boss.Position, 0, -1); // Groggy_End_05 / 00
            }
        }

        // ---------------- Proc T14 + End_00 / End_01 ----------------
        void StepErgonP3Wipe()
        {
            var q = ErgonP2Var;
            int act = ErgonAiVar[ErgonRules.VAct];

            if (q[ErgonP3Rules.PBattle] == 0 || Boss.Hp <= 0 || act == ErgonP3Rules.ActEnd00 || act == ErgonP3Rules.ActEnd01
                || ErgonP3InLast || (TickIndex - q[ErgonP3Rules.PBattle]) % 3 != 0 /* CHECK TIME 50 */ || ErgonAliveCount() > 0)
            {
                return;
            }

            BeginErgonAct(ErgonP3Rules.ActEnd00, false); // SET CUSTOM ACTION 66
        }

        // USER DECISION 2026-12-17 ("코인을 쓰면 패턴을 반복하거나 패턴이 중첩"): the pattern that the wipe cuts is over. Its EX counts as used
        //  (the neutralize rule T6) and the 30 s charge starts again after the revive, so the same EX cannot run twice in a row; its
        //  hazards go with it, so they cannot overlap the next pattern. The spheres and the void bullets are no pattern of the boss: they stay.
        void ErgonP3WipeCut()
        {
            var q = ErgonP2Var;
            bool slot = q[ErgonP3Rules.PExSlot] != 0;

            if (slot || q[ErgonP3Rules.PExOn] != 0 || q[ErgonP3Rules.PProc] == ErgonP3Rules.ProcOff && q[ErgonP3Rules.PProcPaused] == 0)
            {
                if (slot) q[ErgonP3Rules.PSaved]++;
                q[ErgonP3Rules.PExOn] = 0;
                q[ErgonP3Rules.PExSlot] = 0;
                q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcT3;
                Array.Clear(q, ErgonP3Rules.PExScratch0, ErgonP3Rules.PExScratchEnd - ErgonP3Rules.PExScratch0 + 1);
                Emit("ErgonP3ExCut", Boss.Position, 0, -1);
            }

            ErgonCastCancel();
            Zones.Clear();

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int k = ErgonObjKind(i);
                if (k != 0 && (k < ErgonP3Obj.StackSphere || k >= ErgonP3Obj.Ex0Storm)) ErgonKill(i);
            }

            ErgonP3SphereEndAll();
        }

        void ErgonP3End00Enter()
        {
            ErgonP3WipeCut();
            ErgonP3ProcPause(); // Init_End + PROC T4 OFF
            Emit("ErgonP3End", Boss.Position, 0, -1); // Delezie01_01
        }

        void StepErgonP3End00(ErgonRules.Act d, double e, double pe)
        {
            var q = ErgonP2Var;

            if (ErFrame(d, 1, e, pe))
            {
                Emit("ErgonP3EndCamera", Boss.Position, 0, -1); // end_camera 109123545 + ERGON_3RD_EGO_APPEAR_01
            }

            if (ErFrame(d, 3, e, pe))
            {
                int retry = q[ErgonP3Rules.PEndRetry]++;
                int line = retry < 3 ? retry : 3 + ErRr(0, 2); // End_First / Second / Third / rs(End_0, End_1, End_2)
                ErgonCrackManagerStart(); // 109119012 (0, -100)
                Emit("ErgonP3EndNotice", Boss.Position, line, -1); // ERGON_3RD_WAVE_ST_04, DELEZIE_EYE_ST_03, SHAKING 5 500, VO_SKILL_01..03 / 04_1..3
            }

            // T3 CHECK TIME 100 (after f3): a living player -> SET CUSTOM ACTION 67
            int age = TickIndex - ErgonAiVar[ErgonRules.VTick];

            if (e >= 540 && age % ErgonP3Ticks(ErgonP3Rules.End00ReviveMs) == 0 && ErgonAliveCount() > 0)
            {
                BeginErgonAct(ErgonP3Rules.ActEnd01, false);
            }
        }

        void ErgonP3End01Enter()
        {
            ErgonP2Var[ErgonP3Rules.PCrackOn] = 0; // 109119012 DESTROY
            ErgonP3ProcResume(); // Last_End + PROC T4 / T14 ON
            Emit("ErgonP3EndBack", Boss.Position, 0, -1); // ERGON_3RD_FLY_01, end_camera custom 1
        }

        void StepErgonP3End01(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 3, e, pe))
            {
                ErgonCracksGone(); // 109119010 + Delete_Effect_00
                Emit("ErgonP3EndIncoming", Boss.Position, 0, -1); // ERGON_3RD_INCOMING_ST_02, SHAKING 5 400
            }

            if (e >= d.TotalMs)
            {
                EndErgonAct();
                Boss.PatternName = ErgonP3Name;
            }
        }

        // ---------------- Last.act (RaidSimulation.cs CheckEnd) ----------------
        // true = hold the Victory (Last.act running); false = the clear now
        bool ErgonFinalLastHold()
        {
            if (!ErgonPhase3)
            {
                return false;
            }

            var q = ErgonP2Var;

            if (q[ErgonP3Rules.PLastTick] == 0)
            {
                q[ErgonP3Rules.PLastTick] = TickIndex;
                q[ErgonP3Rules.PProc] = ErgonP3Rules.ProcOff;
                q[ErgonP3Rules.PProcPaused] = 0;
                q[ErgonP3Rules.PExOn] = 0;
                q[ErgonP3Rules.PBonusEnd] = 0;
                Zones.Clear();
                _hitTargets.Clear();
                BeginErgonAct(ErgonP3Rules.ActLast, false);
                ErgonP3DestroyListed(true);
                ErgonP3SphereEndAll();
                ErgonP3VoidManagerOff();
                Emit("ErgonP3Last", Boss.Position, ErgonP3Rules.LastMs, -1); // ERGON_3RD_GROGGY_EXP_ST f0, R_ERGON_3RD_VO_DIE f3, SHAKING 4 200
                return true;
            }

            // CheckEnd bypasses the normal player tick throughout Last. Finish only
            // the visible poses. Never process extra hits, movement or cast callbacks.
            foreach (var player in Players)
                if (!player.Departed && player.Hp > 0 && player.ActionElapsed < player.ActionDuration)
                    player.ActionElapsed = AdvanceAction(player.ActionElapsed, player.ActionDuration, player.ActionRate);

            return TickIndex - q[ErgonP3Rules.PLastTick] < ErgonP3Ticks(ErgonP3Rules.LastMs);
        }

        // 2026-12-12 p3 B5: the phase-3 .atk [hit wav] (Research/ergon-extreme-20261211/p3/res/ergon-p3-sounds.json hitWav) per sim hit tag;
        //  5 = R_MON_LIGHT_HIT, 6 = R_MON_WATER_HIT, 7 = R_MON_SWORD_HIT, 8 = R_ENERGIE_HIT, 0 = R_MON_STONE_HIT (meteor.atk). Only tags whose .atk is certain from the
        //  calling code's comment; the rest (boss body atks Attack_Ex_0_2 / Attack_Ex_3_Thrust / attack_11 / drop, expring_0 / 1,
        //  thrust avatar, split_staff, chase / normal laser, exp_bullet, attack_9 ring, boom_out) carry an empty [hit wav] or an unmatched .atk
        //  -> no sound (미확인 list in CLIENT-HANDOFF.md)
        public static bool ErgonP3HitWav(string tag, out int wav)
        {
            switch (tag)
            {
                case "ergon3_bullet": // bullet_boom/attackinfo/bullet.atk
                case "ergon3_boom": // attack_1/attackinfo/boom.atk
                case "ergon3_boom_out": // attack_1_boom_out hits with boom.atk (ErgonP3Ex45.cs 109120185 copy comment)
                case "ergon3_biglaser": // attack_7 biglaser.atk
                case "ergon3_staff_8": // attack_8 staff.atk
                case "ergon3_exp_ring": // attack_9 ring_exp.atk
                case "ergon3_ex0_avatar": // attack_ex_0 avatar.atk
                case "ergon3_ex3_shoot": // attack_ex_3 shoot_staff.atk
                case "ergon3_ex4_boom": // attack_ex_4 boom.atk
                case "ergon3_ex4_boom_out": // the EX4 copy of boom_out hits with boom.atk (ErgonP3Ex45.cs)
                case "ergon3_ex5_floor": // attack_ex_5 att_5_attack.atk
                case "ergon3_stack_boom": // stackobject stack_boom.atk
                case "ergon3_rune_laser": // water_laser laser.atk
                    wav = 5;
                    return true;
                case "ergon3_rain_line": // attack_ex_1 rainline.atk
                case "ergon3_ex4_laser": // attack_ex_4 biglaser.atk
                    wav = 6;
                    return true;
                case "ergon3_ex3_cut": // attack_ex_3 attack_3_sword.atk
                case "ergon3_ex3_ring_cut":
                case "ergon3_ex3_avatar": // attack_ex_3 avatar_blade.atk
                    wav = 7;
                    return true;
                case "ergon3_attack_12": // A12 ergon_3.atk (ErgonP3NormalsB.cs header) = R_ENERGIE_HIT
                    wav = 8;
                    return true;
                case "ergon3_meteor": // meteor/attackinfo/meteor.atk
                case "ergon3_ex5_meteor":
                    wav = 0;
                    return true;
            }

            wav = 0;
            return false;
        }

        // tests / QA: the neutralize break as the gauge would do it (ErgonNeutralize.cs ErgonBreak -> FinalNeutralize)
        public void ForceErgonP3Neutralize() => ErgonBreak();

        // ---------------- dispatch (ErgonP3Ex.cs) ----------------
        bool ErgonP3EndStep(int id, ErgonRules.Act d, double e, double pe)
        {
            switch (id)
            {
                case ErgonP3Rules.ActEnd00:
                    StepErgonP3End00(d, e, pe);
                    return true;
                case ErgonP3Rules.ActEnd01:
                    StepErgonP3End01(d, e, pe);
                    return true;
                case ErgonP3Rules.ActLast:
                    return true; // held at its last frame until the Victory
            }

            return false;
        }

        void ErgonP3EndEnter(int id)
        {
            switch (id)
            {
                case ErgonP3Rules.ActNeutralize:
                    ErgonP3NeutralizeEnter();
                    break;
                case ErgonP3Rules.ActEnd00:
                    ErgonP3End00Enter();
                    break;
                case ErgonP3Rules.ActEnd01:
                    ErgonP3End01Enter();
                    break;
            }
        }
    }
}
