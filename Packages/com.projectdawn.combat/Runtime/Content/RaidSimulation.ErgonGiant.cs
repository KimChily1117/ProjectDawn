#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p2 giant -- 극 에르곤 2페이즈 거대화 (Proc T11 -> E20 .. E21, 89580 ms) rebuilt from the original act / obj / atk data
    //  (Research/ergon-extreme-20261211/p2s4/GIANT-SPEC.md, dump-giant-boss.txt, dump-giant-obj.txt). Replaces the 2026-12-12 Codex draft
    //  (its kinds Claw / Split / Thread / Fog / Falling and the procedural geometry are no longer spawned; Halo / Star / Orbit / Ray and
    //  Field() / FieldStep() stay for phase 3, RaidSimulation.ErgonP3.cs).
    //  Clock: abs ms from E20 ON SET (ErgonGiantMs). Every original passive object of the chain that judges or shows something is one
    //  ErgonObj row (kinds ErgonGiantObj 120-128, snapshot v125); the boss / giantergon / production / magatama / camera follow the fixed
    //  timeline and are derived from ErgonGiantMs + the branch slots by the client (ErgonGiantBody).
    //  Judgements (all once per object per player = the hit mask; IS DAMAGE ENABLE 3 = ErgonCanHit, DamagePlayer applies invulnerability):
    //   - giantattackergenerator Attack: CHECK RECT INTERSECTION TO DAMAGEBOX w x h, ANGLE, POS OFFSET (screen rect vs the player's damage
    //   - screen_attack *End: RECT 2000 x 2000 ANGLE o:angle OFFSET 20 0, 2500 (Screen_Attack.atk);
    //   - moonlinenormalattack End: RECT 2000 x 4 OFFSET -1000 0, 900 (MoonLineAddAttack.atk);
    //   - suncirclenormalattack End: CHECK CIRCLE INTERSECTION R 150 s and NOT IS DAMAGEBOX IN CIRCLE R 145 s (all four corners < R,
    //   - gianttargetwarning Exp f1 DISTANCE < 500 and giantmist Exp DISTANCE < 150 -> 109119142 MoonSlashAttackObject.atk 800.
    //  PROJECT RULES (flagged):
    //   - mode-1 crack move (screen_attack LoopCrack OFFSET move_x move_y, USE MY DIRECTION BASE: x by the direction, y = map y): the two
    //     lines move apart and the band between them is safe -- reference video 23:31.067 F84664 (E38 band ~300 map px; GIANT-VIDEO.md (1));
    //   - E29 first pair (crack 85367 vs its Loop CHECK TIME 2800 at 85380, 13 ms): the crack wins (the timeline runs before the rows in a
    //     tick) -- reference video F85318 / F85334 / F85346 cracks before the explosion at F85494 (GIANT-VIDEO.md (2));
    //   - [ENABLE] OFF trigger time base (punish MoonPhase T1 CHECK TIME EX 50 after the 400 ms enable): fires at 400 ms (미확인 400-450);
    //   - the display windows: rows stay after their original DESTROY only while their [CREATE ANIMATION OBJECT] clips still play (no judgement);
    //   - the boss's E20 PARABOLA f1 .. f6: ground track linear (the E152 precedent), z not modelled.
    //  미확인 (not built): Proc T30 OrkHit (OnDamageWithoutActiveStatus target), the .atk bleeding (sim has no bleed state), the reactions of
    //   MoonLineAddAttack / SunCircleAttack.atk (no down applied), the passivecleaner's UI deletes, R_ERGON_2ND_GIANT_LINE_START /
    //   ERGON_2ND_MOON_GIANT_START_ST (no file in audio.xml).
    public static class ErgonField
    {
        public const int Claw = 79, Split = 80, Thread = 81, Halo = 82, Fog = 83, Falling = 84,
            Star = 85, Orbit = 86, Ray = 87, Last = Ray; // 79-84: Codex draft kinds, no longer spawned (Halo / 85-87 used by phase 3)
        public const int GiantTick = 115, Sky = 116, Bonus = 117, Branch = 118, HideBranch = 119,
            Target = 120, GiantDeath = 121, QaGiant = 122, StartX = 123, StartY = 124; // ErgonP2Var slots (snapshot v125)
    }

    // the giant chain's passive objects (ErgonObj rows; P = the ARG values x100). Cur = state, Aux2 = state start tick, Aux = target id.
    public static class ErgonGiantObj
    {
        public const int LineDelayMs = 1600, RingDelayMs = 1850;
        public const float LineLength = 2000, LineWidth = 4, RingOuter = 150, RingInner = 145;
        public const int Scratch = 120, // giantscratch 109123138 (P0 value 0 Left / 1 Top / 2 Right), 600 ms, no damage
            Gen = 121, // giantattackergenerator 109122713 (P0 value); Cur 0 pattern, 1 Attack (+1000 DESTROY)
            Screen = 122, // screen_attack 109123108 (P0 parent_id, P1 angle, P2 mode, P3 move_x, P4 move_y, P5 is_final, P6 / P7 x / y before the move)
            Punish = 123, // punishattackgenerator 109122714 (P0 1 = sun)
            Line = 124, // moonlinenormalattack 109122705 (P0 angle, P1 Basic wait)
            Ring = 125, // suncirclenormalattack 109123136 (P0 scale, P1 Basic wait)
            Fall = 126, // gianttargetwarning 109119106 (P0 warning_time, P1 stop_trace_time, P2 rand_direction 1 / 2); Cur 0 Trace, 1 Exp
            ExpGen = 127, // giantexpgenerator 109123099 (P0 value 0 Create_CS / 1 Create_RL)
            Mist = 128, // giantmist 109119155 (P0 Basic wait rr(0,450), P1 GiantBomb scale %); Cur 0 Basic, 1 Start, 2 ExpReady, 3 Exp
            First = 120, Last = 128;
        public const float ScreenOffset = 20f;
        public const int ScrStart = 0, ScrLoop = 1, ScrCrack = 2, ScrEnd = 3;
        public const float BonusClaw = 1200, BonusScreen = 2500, BonusLine = 900, BonusRing = 900, BonusMist = 800;
        // giantergon etc actions (the client draws ergon2_g_body_*): -1 none, 0 End, 1 Stay, 2 Attack_00 .. 11 Attack_T, 12 Basic
        public const int BodyNone = -1, BodyEnd = 0, BodyStay = 1, BodyA00 = 2, BodyA01 = 3, BodyA02 = 4, BodyHide = 5, BodyReturn = 6,
            BodyA06 = 8, BodyA07 = 9, BodyA08 = 10, BodyAT = 11, BodyBasic = 12;
        // sound events ("ErgonGiantSnd" value -> ErgonPresenter.P2Giant.cs GiantSoundTags)
        public const int SndStart1 = 0, SndVo011 = 1, SndVo012 = 2, SndVo013 = 3, SndVo031 = 5, SndVo032 = 6, SndVo033 = 7, SndJump = 8, SndLand = 9,
            SndMoonSphere = 10, SndSunSphere = 11, SndStart2 = 12, SndStart3 = 13, SndLoop = 14, SndVo073 = 15, SndVo211 = 16, SndVo212 = 17,
            SndVo083 = 18, SndVo205 = 19, SndVo203 = 20, SndVo207 = 21, SndVo202 = 22, SndClaw = 23, SndMoonSlash = 24, SndSunSlash = 25,
            SndSlashCrack = 26, SndSlashExp = 27, SndImpact = 28, SndMistExp = 29, SndLineAppear = 30, SndLineGone = 31, SndSphereStart = 32,
            SndSphereLoop = 33, SndSphereExp = 34, SndAppear = 35, SndDisappear = 36, SndEnd = 37, SndVo041 = 38, SndVo042 = 39, SndVo021 = 40,
            SndVo022 = 41, SndVo023 = 42;
    }

    public partial class RaidSimulation
    {
        public bool ErgonGiant => ErgonPhase2 && ErgonP2Var[ErgonField.GiantTick] != 0;
        public int ErgonGiantMs => ErgonGiant ? (int)((TickIndex - ErgonP2Var[ErgonField.GiantTick]) * 1000L / 60) : -1;
        public bool ErgonGiantSun => ErgonP2Var[ErgonField.Sky] == 1; // sky 0 = c:next_phase 1 (moon art), 1 = next 0 (sun art)
        // E22 ON SET APPENDAGE DAMAGE REDUCE PERCENT RATE -c:bonus_damage_value (read as taken +value %) .. E21 T11 DELETE APPENDAGE
        public float ErgonGiantBonus => ErgonGiantMs >= 5370 && ErgonGiantMs < 89580 ? ErgonP2Var[ErgonField.Bonus] * .001f : 0f;
        public bool ErgonGiantLast => ErgonToFinal && ErgonP2Var[ErgonField.GiantDeath] != 0;

        // the boss act of the chain (E20 0, E22 5370, E23 7580 (f4 of E22), E24 / 25 19580, E26 31580, E27 / 28 41580, E37 / 38 / 39
        //  51580 / 61580 / 71580, E29 81580, E21 89580; E23 / E24 / E25 T0 12000, E26 .. E39 T0 10000, E29 T4 8000)
        public int ErgonGiantAction
        {
            get
            {
                int t = ErgonGiantMs;
                if (t < 0) return -1;
                if (t < 5370) return 20;
                if (t < 7580) return 22;
                if (t < 19580) return 23;
                if (t < 31580) return ErgonP2Var[ErgonField.Branch];
                if (t < 41580) return 26;
                if (t < 51580) return ErgonP2Var[ErgonField.HideBranch];
                if (t < 61580) return 37;
                if (t < 71580) return 38;
                if (t < 81580) return 39;
                return t < 89580 ? 29 : 21;
            }
        }

        public static int ErgonGiantActStart(int act) => act == 20 ? 0 : act == 22 ? 5370 : act == 23 ? 7580 : act == 24 || act == 25 ? 19580
            : act == 26 ? 31580 : act == 27 || act == 28 ? 41580 : act >= 37 && act <= 39 ? 51580 + (act - 37) * 10000 : act == 29 ? 81580
            : act == 21 ? 89580 : -1;

        // giantergon 109119150: created at 2900 (moon/sunobject End T3), Basic (Giant01_Body01 f16 1630 -> Stay); each boss act's T4
        //  SET CUSTOM ACTION; the attack ANIs' last trigger frame -> Stay (2) / Return (6, f5 700 -> Stay); E21 T1 End -> DESTROY (production
        //  exists). ms = time in that action.
        public void ErgonGiantBody(out int action, out int ms)
        {
            int t = ErgonGiantMs;
            action = ErgonGiantObj.BodyNone;
            ms = 0;

            if (t < 2900 || t >= 89580)
            {
                return;
            }

            int act = ErgonGiantAction, s = ErgonGiantActStart(act), e = t - s;

            if (act < 23)
            {
                e = t - 2900;
                action = e < 1630 ? ErgonGiantObj.BodyBasic : ErgonGiantObj.BodyStay;
                ms = e < 1630 ? e : e - 1630;
                return;
            }

            int a, stay;

            switch (act)
            {
                case 23: a = ErgonGiantObj.BodyA00; stay = 2940; break; // f21
                case 24: a = ErgonGiantObj.BodyA01; stay = 2940; break; // f21
                case 25: a = ErgonGiantObj.BodyA02; stay = 3080; break; // f22
                case 37: a = ErgonGiantObj.BodyA06; stay = 6080; break; // f23 -> Return
                case 38: a = ErgonGiantObj.BodyA07; stay = 5863; break; // f24 -> Return
                case 39: a = ErgonGiantObj.BodyA08; stay = 5856; break; // f25 -> Return
                case 29: a = ErgonGiantObj.BodyAT; stay = 5582; break; // f20
                default: a = ErgonGiantObj.BodyHide; stay = 5000; break; // E26 / 27 / 28 T4 Hide, T6 5000 Return
            }

            bool ret = act >= 37 && act <= 39 || act >= 26 && act <= 28;

            if (e < stay)
            {
                action = a;
                ms = e;
            }
            else if (ret && e < stay + 700)
            {
                action = ErgonGiantObj.BodyReturn;
                ms = e - stay;
            }
            else
            {
                action = ErgonGiantObj.BodyStay;
                ms = e - stay - (ret ? 700 : 0);
            }
        }

        // QA: PROJECT_DAWN_QA_ERGON_GIANT = moon | sun (default off): the first phase-2 idle tick after the arrival starts the giant at once
        static readonly string ErgonQaGiantSky = ErgonQaEnv("PROJECT_DAWN_QA_ERGON_GIANT");

        void ErgonQaGiantStart()
        {
            if ((ErgonQaGiantSky != "moon" && ErgonQaGiantSky != "sun") || ErgonP2Var[ErgonField.QaGiant] != 0 || ErgonP2Var[ErgonP2Rules.PIncoming] == 0
                || !ErgonIdle || Boss.Hp <= 0)
            {
                return;
            }

            // as Proc T11 would in that sky (the AI / proc state is kept; the sky slots say which phase the giant leaves)
            int sky = ErgonQaGiantSky == "sun" ? 1 : 0;
            ErgonP2Var[ErgonField.QaGiant] = 1;
            ErgonP2Var[ErgonP2Rules.PCur] = ErgonP2Var[ErgonP2Rules.PLight] = sky;
            ErgonStartGiant(sky);
        }

        public void ForceErgonGiant(bool sun)
        {
            if (!ErgonPhase2 || ErgonGiant || Boss.Hp <= 0) return;
            ErgonAiVar = NewErgonAiVar();
            ErgonAiVar[ErgonRules.VInit] = 1;
            ErgonP2Var[ErgonP2Rules.PIncoming] = 1;
            ErgonP2Var[ErgonP2Rules.PCur] = ErgonP2Var[ErgonP2Rules.PLight] = sun ? 1 : 0;
            ErgonStartGiant(sun ? 1 : 0);
        }

        // E20 T12 bonus ladder: UPDATE_0 .. 9 = 40, 36, 32.5, 28, 24, 20, 16, 12, 8, 4 (% x 10 here)
        static readonly int[] GiantBonusScale = { 400, 360, 325, 280, 240, 200, 160, 120, 80, 40 };

        // Proc T11 B13 (SET TRIGGER ENABLE 11 / 13 / 14 / 15 / 16 OFF, SET CUSTOM ACTION 20) + E20 ON SET
        void ErgonStartGiant(int sky)
        {
            var q = ErgonP2Var;
            ClearErgonObjects(); // passivecleaner 109123157 (its 200 ms DESTROY list holds every phase-2 object kind in this table)
            ErgonCastCancel();
            q[ErgonP2Rules.PProcOn] &= ~(ErgonP2Rules.B11 | 1 << 13 | 1 << 14 | 1 << 15 | 1 << 16);
            q[ErgonP2Rules.PMiddle] = q[ErgonP2Rules.PMain] = 0; // E20 [UPDATE VAR] INIT middle_pattern / main_pattern 0
            q[ErgonField.GiantTick] = TickIndex;
            q[ErgonField.Sky] = sky;
            q[ErgonField.Target] = -1;
            var b = ErgonBossPx;
            q[ErgonField.StartX] = (int)Math.Round(b.x * 16);
            q[ErgonField.StartY] = (int)Math.Round(b.y * 16);
            // T12: next_phase 1 (moon) reads current_moon_energy; next_phase 0 (sun) reads current_sun_energy <= 10 (k + 1) AND (the original's
            //  second comparison) current_moon_energy > 10 k; no branch true = no UPDATE (the previous c:bonus_damage_value stays)
            int moon = q[ErgonP2Rules.PEnergyMoon], sunE = q[ErgonP2Rules.PEnergySun];
            int rank = -1;

            if (sky == 0)
            {
                for (int k = 0; k < 10 && rank < 0; k++)
                    if (moon <= 10 * (k + 1) && (k == 0 || moon > 10 * k)) rank = k;
            }
            else
            {
                for (int k = 0; k < 10 && rank < 0; k++)
                    if (sunE <= 10 * (k + 1) && (k == 0 || moon > 10 * k)) rank = k;
            }

            if (rank >= 0)
            {
                q[ErgonField.Bonus] = GiantBonusScale[rank];
            }

            ErgonAiVar[ErgonRules.VWalking] = 0;
            ErgonAiVar[ErgonRules.VFacing] = b.x <= ErgonP2Rules.MapCenterX ? 1 : -1; // T2
            Boss.PatternName = "거대화";
            Emit("ErgonGiant", Boss.Position, 20, -1);
            GiantSnd(ErgonGiantObj.SndStart1, b.x, b.y); // [MOTION] SOUND EX ERGON_2ND_GIANT_START_ST_01
            GiantSnd(sky == 0 ? ErgonGiantObj.SndVo011 : ErgonGiantObj.SndVo031, b.x, b.y); // T6 B7 / B8 (the DELAY ones on the timeline)
        }

        void GiantSnd(int index, float x, float y) => Emit("ErgonGiantSnd", ErgonAt(x, y), index, -1);

        // ---------------- the timeline (UpdateErgonP2Ai while ErgonGiant; runs before the rows so a same-tick crack beats a Loop end) ----------------
        void StepErgonGiant()
        {
            var q = ErgonP2Var;
            int t = ErgonGiantMs, prev = (int)((TickIndex - q[ErgonField.GiantTick] - 1) * 1000L / 60);
            bool At(int ms) => prev < ms && ms <= t; // CHECK TIME EX / FRAME start reached on this tick
            bool sun = ErgonGiantSun;
            float cx = ErgonP2Rules.MapCenterX, cy = ErgonP2Rules.MapCenterY;

            // E20: T7 f1 WOLF_JUMP, f1 .. f6 PARABOLA to (mapCenterX, mapCenterY - 100) (z 350 not modelled), T8 f6 WOLF_LAND_S, f5 RIGHT
            if (t > 100 && prev < 600)
            {
                float u = Math.Min(1f, (t - 100) / 500f);
                float fx = q[ErgonField.StartX] / 16f, fy = q[ErgonField.StartY] / 16f;
                Boss.Position = ErgonAt(fx + (cx - fx) * u, fy + (cy - 100 - fy) * u);
            }

            if (At(100)) GiantSnd(ErgonGiantObj.SndJump, cx, cy);
            if (At(500)) ErgonAiVar[ErgonRules.VFacing] = 1; // T4 f5 SET DIRECTION RIGHT
            if (At(600)) GiantSnd(ErgonGiantObj.SndLand, cx, cy - 100);
            if (At(sun ? 1000 : 1300)) GiantSnd(sun ? ErgonGiantObj.SndVo032 : ErgonGiantObj.SndVo012, cx, cy);
            if (At(4200)) GiantSnd(sun ? ErgonGiantObj.SndVo033 : ErgonGiantObj.SndVo013, cx, cy);
            // moon / sunobject End (109119149 / 109119153 at MAP 762, -100): 2200 boom + BGM + SPHERE_ST + FLASH, 2700 players to map_y_10, 2900 giantergon
            if (At(2200)) GiantSnd(sun ? ErgonGiantObj.SndSunSphere : ErgonGiantObj.SndMoonSphere, 762, -100);

            if (At(2700))
            {
                foreach (var p in Players)
                {
                    if (ErgonCanHit(p))
                    {
                        p.Position = ErgonAt(ErgonPx(p.Position).x, ErgonP2Rules.MapY[10]); // T4 TELEPORT TARGET 0, MAP c:map_y_10
                    }
                }
            }

            if (At(2900)) q[ErgonP2Rules.PCur] = 2; // giantergon Basic ON SET UPDATE current_phase 2
            if (At(3330)) GiantSnd(ErgonGiantObj.SndStart2, cx, 100); // giantergon Basic f4 / f10 [SOUND EX]
            if (At(3930)) GiantSnd(ErgonGiantObj.SndStart3, cx, 100);
            if (At(3230)) GiantSnd(ErgonGiantObj.SndLoop, cx, ErgonP2Rules.MapY[0]); // giantfireline Basic ON SET ERGON_2ND_GIANT_LOOP_ST

            if (At(5370))
            { // E22 ON SET: TELEPORT (map_x_5, map_y_5), magatama, APPENDAGE
                Boss.Position = ErgonAt(ErgonP2Rules.MapX[5], ErgonP2Rules.MapY[5]);
                Boss.PatternName = "거대화";
                GiantSnd(ErgonGiantObj.SndAppear, ErgonP2Rules.MapX[5], ErgonP2Rules.MapY[5]); // magatama Start OBJECT_APPEAR
            }

            if (At(19580)) q[ErgonField.Branch] = ErRr(24, 25); // E23 T0 rr(24,25)
            if (At(41580)) q[ErgonField.HideBranch] = ErRr(27, 28); // E26 T0 rr(27,28)
            int act = ErgonGiantAction, s = ErgonGiantActStart(act);

            if (act >= 23 && act != 29 && act != 21 && At(s))
            {
                GiantActEnter(act);
            }

            if (act >= 23 && act <= 39 && act != 29)
            {
                GiantActStep(act, s, prev, t);
            }

            if (At(81580))
            { // E29 T0 IMMEDIATE, T3 giantergon -> Attack_T (ON SET VO_SKILL_20_2), T6 NOTICE Ergon_Phase_2_Giant_End
                GiantScreen(cx - 50, cy - 100, 1, 1, -107, 1, 0, 150, 1);
                GiantScreen(cx - 50, cy - 100, 1, 1, 73, 1, 0, -150, 1);
                GiantSnd(ErgonGiantObj.SndVo202, cx, 100);
                Emit("ErgonNotice", Boss.Position, 401, -1);
                Boss.PatternName = "거대화";
            }

            if (At(82580))
            { // T1 1000: FIX LEFT
                GiantScreen(cx - 50, cy - 100, -1, 2, -107, 1, 0, 150, 2);
                GiantScreen(cx - 50, cy - 100, -1, 2, 73, 1, 0, -150, 2);
            }

            if (At(83580))
            { // T2 2000: FIX RIGHT, move x +-200
                GiantScreen(cx - 50, cy, 1, 3, 0, 1, 200, 0, 3);
                GiantScreen(cx - 50, cy, 1, 3, 180, 1, -200, 0, 3);
            }

            // Attack_T (giantergon at 81580): 3787 / 3992 / 4196 cracks of parent 1 / 2 / 3 + the immediate generators; scratch 3787 / 3997 / 4196
            if (At(81580 + 3787))
            {
                GiantScratch(cx - 50, cy - 100, 1, 0);
                GiantCrack(1);
                GiantGen(cx - 50, cy - 150, 1, 7, true);
            }

            if (At(81580 + 3992))
            {
                GiantCrack(2);
                GiantGen(cx - 50, cy - 150, -1, 7, true);
            }

            if (At(81580 + 3997)) GiantScratch(cx - 50, cy - 100, -1, 0);

            if (At(81580 + 4196))
            {
                GiantScratch(cx - 300, cy, 1, 1);
                GiantCrack(3);
                GiantGen(cx - 50, cy, 1, 4, true);
            }

            if (At(88580)) GiantSnd(ErgonGiantObj.SndDisappear, ErgonP2Rules.MapX[5], ErgonP2Rules.MapY[5]); // T5 7000 magatama End

            if (At(89580))
            { // E21 ON SET: cleanup, BGM back, T7 next / current swap + VO, T5 f0 PHASE SHIFT MAP, T11 DELETE APPENDAGE, T18 PROC T8 ON
                ClearErgonObjects();
                q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B8;
                q[ErgonP2Rules.PLight] = 1 - q[ErgonField.Sky];
                q[ErgonP2Rules.PFlips]++;
                Boss.Position = ErgonAt(cx, cy); // T0 TELEPORT (mapCenterX, mapCenterY)
                Emit("ErgonPhaseShiftMap", Boss.Position, ErgonP2Light ? ErgonP2Rules.LightMapId : ErgonP2Rules.MapId, -1);
                GiantSnd(ErgonGiantObj.SndEnd, cx, cy);
                GiantSnd(sun ? ErgonGiantObj.SndVo041 : ErgonGiantObj.SndVo021, cx, cy); // T7: next 0 (sun giant) B8 04_x, next 1 B9 02_x
            }

            if (At(89580 + 1800) && !sun) GiantSnd(ErgonGiantObj.SndVo022, cx, cy);
            if (At(89580 + 2000) && sun) GiantSnd(ErgonGiantObj.SndVo042, cx, cy);

            if (At(91380))
            { // T8 1800: E30 / E31 (CHANGE LAYER NORMAL)
                q[ErgonField.GiantTick] = 0;
                BeginErgonAct(ErgonP2Light ? ErgonP2Rules.ActE31 : ErgonP2Rules.ActE30, false);
                return;
            }

            UpdateErgonObjects();
        }

        // E23 / 24 / 25 / 37 / 38 / 39 (generator + expgenerator ON SET, T5 target) and E26 / 27 / 28 (expgenerator RL, fixed screens, Hide)
        void GiantActEnter(int act)
        {
            var q = ErgonP2Var;
            var b = ErgonBossPx;
            bool hide = act >= 26 && act <= 28;
            Boss.PatternName = "거대화";

            if (hide)
            {
                ErgonSpawn(ErgonGiantObj.ExpGen, b.x, b.y, 1, 1); // T1 109123099 ARG 1
                // T2: screen (mode 0, no FIX = the boss's RIGHT); giantergon -> Hide (T4): falling on a random player 4000 / 2000
                if (act == 26) GiantScreen(400, 323, 1, 1, -40, 0, 0, 0, 0);
                if (act == 27) GiantScreen(400, 350, 1, 1, 80, 0, 0, 0, 0);
                if (act == 28) GiantScreen(500, 350, 1, 1, 100, 0, 0, 0, 0);
                var r = ErgonRandomPlayer();

                if (r != null)
                {
                    var a = ErgonPx(r.Position);
                    GiantFall(a.x, a.y, r.Id, 4000, 2000);
                }
                else
                {
                    GiantFall(ErRr(ErgonP2Rules.MapX[2], ErgonP2Rules.MapX[6]), ErRr(ErgonP2Rules.MapY[3], ErgonP2Rules.MapY[7]), -1, 4000, 2000);
                }

                GiantSnd(ErgonGiantObj.SndVo083, ErgonP2Rules.MapCenterX, 100); // Hide T3 LIMIT 1
                return;
            }

            int type = act >= 37 ? act - 37 : act - 23; // 0 LTRB at (392, 250), 1 TB at (1300, 321), 2 RL at (800, 400)
            ErgonSpawn(ErgonGiantObj.ExpGen, b.x, b.y, 1, act >= 37 ? 1 : 0);
            GiantGen(type == 0 ? 392 : type == 1 ? 1300 : 800, type == 0 ? 250 : type == 1 ? 321 : 400, 1, type == 0 ? 0 : type == 1 ? 4 : 2, false);
            var t = ErgonRandomPlayer(); // T5 GET TARGET RANDOM -> c:giant_target
            q[ErgonField.Target] = t == null ? -1 : t.Id;
            GiantSnd(act == 23 ? ErgonGiantObj.SndVo073 : act == 24 ? ErgonGiantObj.SndVo211 : act == 25 ? ErgonGiantObj.SndVo212
                : act == 37 ? ErgonGiantObj.SndVo205 : act == 38 ? ErgonGiantObj.SndVo203 : ErgonGiantObj.SndVo207, ErgonP2Rules.MapCenterX, 100);
        }

        void GiantActStep(int act, int s, int prev, int t)
        {
            bool At(int ms) => prev < s + ms && s + ms <= t;
            bool hide = act >= 26 && act <= 28;

            if (hide)
            {
                if (At(3000))
                { // T3
                    if (act == 26) GiantScreen(1000, 450, 1, 2, 195, 0, 0, 0, 0);
                    if (act == 27) GiantScreen(800, 250, 1, 2, -70, 0, 0, 0, 0);
                    if (act == 28) GiantScreen(900, 255, 1, 2, -95, 0, 0, 0, 0);
                }

                if (At(5000)) ErgonSpawn(ErgonGiantObj.Punish, ErgonBossPx.x, ErgonBossPx.y, 1, ErgonGiantSun ? 1 : 0); // T5

                return;
            }

            // giantergon frames: scratch + screen crack, generator Attack, falling warning (Attack_06 / 07 / 08)
            int body = act >= 37 ? act - 37 : act - 23;
            bool late = act >= 37;
            int scr = body == 0 ? 2100 : body == 1 ? (late ? 1666 : 1960) : (late ? 1568 : 1960);
            int crack = body == 0 ? 2100 : body == 1 ? (late ? 1666 : 1960) : (late ? 1680 : 2100);
            int gen = body == 0 ? 2240 : body == 1 ? (late ? 1666 : 1960) : (late ? 1568 : 1960);

            if (At(scr))
            {
                GiantScratch(body == 0 ? 644 : body == 1 ? 1050 : 900, body == 0 ? 317 : body == 1 ? 209 : 340, 1, body);
            }

            if (At(crack)) GiantCrack(-1);

            if (At(gen))
            {
                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonGiantObj.Gen && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == 0)
                    {
                        GiantGenAttack(i);
                    }
                }
            }

            int warn = !late ? -1 : body == 0 ? 2100 : body == 1 ? 2023 : 1904;

            if (warn > 0 && At(warn))
            {
                var p = ErgonP2PlayerById(ErgonP2Var[ErgonField.Target]);

                if (p != null && ErgonCanHit(p))
                {
                    var a = ErgonPx(p.Position);
                    GiantFall(a.x, a.y, p.Id, 3000, 1500); // FOLLOWING TARGET 1 1 0, ARG 3000 1500
                }
            }

            if (At(3000))
            { // T2: the giant_target player, one of B2 / B3 (rr(2,3)), POS TARGET (0, -25), FIX DIRECTION RANDOM, ARG 1, angle, 0, 0
                var p = ErgonP2PlayerById(ErgonP2Var[ErgonField.Target]);

                if (p != null && ErgonCanHit(p))
                {
                    var a = ErgonPx(p.Position);
                    bool second = ErRr(2, 3) == 3;
                    int angle = body == 1 ? ErRr(88, 92) : ErRr(175, 185);
                    int dir = ErHalf() ? 1 : -1;
                    GiantScreen(a.x, a.y - 25, dir, 1, angle + (second ? 180 : 0), 0, 0, 0, 0);
                }
            }

            if (At(5000)) ErgonSpawn(ErgonGiantObj.Punish, ErgonBossPx.x, ErgonBossPx.y, 1, ErgonGiantSun ? 1 : 0); // T3
        }

        // ---------------- spawners ----------------
        void GiantScratch(float x, float y, int dir, int value)
        {
            ErgonSpawn(ErgonGiantObj.Scratch, x, y, dir, value);
            GiantSnd(ErgonGiantObj.SndClaw, x, y); // R_ERGON_2ND_CLAW_L_ST (IS GLOBAL)
        }

        void GiantScreen(float x, float y, int dir, int parent, float angle, int mode, float moveX, float moveY, int isFinal)
        {
            ErgonSpawn(ErgonGiantObj.Screen, x, y, dir, parent, angle, mode, moveX, moveY, isFinal, x, y);
            GiantSnd(ErgonGiantSun ? ErgonGiantObj.SndSunSlash : ErgonGiantObj.SndMoonSlash, x, y); // (Player)Moon/SunStart ON SET
        }

        // giantattackergenerator: immediate 0 -> the value's pattern (two mode-1 screens at its place), immediate 1 -> Attack at once
        void GiantGen(float x, float y, int dir, int value, bool immediate)
        {
            int i = ErgonSpawn(ErgonGiantObj.Gen, x, y, dir, value);

            if (i < 0)
            {
                return;
            }

            if (immediate)
            {
                GiantGenAttack(i);
                return;
            }

            switch (value)
            {
                case 0: // LTRB: the generator's direction
                    GiantScreen(x, y, dir, 1, -107, 1, 0, 150, 0);
                    GiantScreen(x, y, dir, 2, 73, 1, 0, -150, 0);
                    break;
                case 1: // RTLB: FIX LEFT
                    GiantScreen(x, y, -1, 1, -107, 1, 0, 150, 0);
                    GiantScreen(x, y, -1, 2, 73, 1, 0, -150, 0);
                    break;
                case 2:
                case 3: // RL / LR: FIX RIGHT
                    GiantScreen(x, y, 1, 1, -90, 1, 0, 150, 0);
                    GiantScreen(x, y, 1, 2, 90, 1, 0, -150, 0);
                    break;
                default: // TB / TB2: FIX RIGHT
                    GiantScreen(x, y, 1, 1, 0, 1, 150, 0, 0);
                    GiantScreen(x, y, 1, 2, 180, 1, -150, 0, 0);
                    break;
            }
        }

        // Attack (etc 6) ON SET: CHECK RECT INTERSECTION TO DAMAGEBOX by value (w x h, ANGLE, POS OFFSET x), +1000 DESTROY
        static readonly float[][] GiantGenRect =
        {
            new float[] { 255, 3000, 73, -125 }, new float[] { 255, 3000, 253, -125 }, new float[] { 180, 3000, 90, -150 },
            new float[] { 180, 3000, 90, -150 }, new float[] { 180, 3000, 0, -100 }, new float[] { 255, 3000, 0, 125 },
            null, new float[] { 150, 3000, 73, -125 },
        };

        void GiantGenAttack(int i)
        {
            int b = i * ErgonObjRules.Stride, value = (int)ErgonObjP(i, 0);
            ErgonObj[b + ErgonObjRules.Cur] = 1;
            ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
            var r = value >= 0 && value < GiantGenRect.Length ? GiantGenRect[value] : null;

            if (r == null)
            {
                return;
            }

            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && GiantRectHits(p, ErgonObjX(i), ErgonObjY(i), r[2], ErgonObjDir(i), r[0], r[1], r[3]))
                {
                    ErgonObjHit(i, p, ErgonGiantObj.BonusClaw, "ErgonGiantClaw");
                }
            }
        }

        // the giantergon's SET CUSTOM ACTION 6 / 7 to every screen_attack (Attack_T: those of one parent_id)
        void GiantCrack(int parent)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) != ErgonGiantObj.Screen || (parent >= 0 && (int)ErgonObjP(i, 0) != parent))
                {
                    continue;
                }

                int b = i * ErgonObjRules.Stride;
                ErgonObj[b + ErgonObjRules.Cur] = ErgonGiantObj.ScrCrack;
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
                ErgonObj[b + ErgonObjRules.P0 + 6] = ErgonObj[b + ErgonObjRules.X8] * 100 / 8;
                ErgonObj[b + ErgonObjRules.P0 + 7] = ErgonObj[b + ErgonObjRules.Y8] * 100 / 8;
                GiantSnd(ErgonGiantObj.SndSlashCrack, ErgonObjX(i), ErgonObjY(i)); // MoonLoopCrack B3 / SunLoopCrack B2
            }
        }

        void GiantFall(float x, float y, int target, int warn, int stop)
        {
            int i = ErgonSpawn(ErgonGiantObj.Fall, x, y, 1, warn, stop, ErRr(1, 2)); // Basic UPDATE_RAND_DIRECTION rr(1,2)

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = target;
            }
        }

        void GiantMist(float x, float y) => ErgonSpawn(ErgonGiantObj.Mist, x, y, 1, ErRr(0, 450), 100);

        // ---------------- per tick (UpdateErgonObjects) ----------------
        bool GiantObjStep(int i, int k, double ms, double pms)
        {
            int b = i * ErgonObjRules.Stride;
            float x = ErgonObjX(i), y = ErgonObjY(i);
            bool Hit(double at) => pms < at && ms >= at;

            switch (k)
            {
                case ErgonGiantObj.Scratch:
                    if (ms >= 1 + 600) ErgonKill(i); // Basic CHECK TIME EX 1 + o:time -> Left / Top / Right, 600 DESTROY
                    return true;
                case ErgonGiantObj.Gen:
                    if (ErgonObj[b + ErgonObjRules.Cur] == 1 && (TickIndex - ErgonObj[b + ErgonObjRules.Aux2]) * 1000.0 / 60 >= 1000) ErgonKill(i);
                    return true;
                case ErgonGiantObj.Screen:
                    GiantScreenStep(i, b, ms, x, y);
                    return true;
                case ErgonGiantObj.Punish:
                    GiantPunishStep(i, b, ms, pms);
                    return true;
                case ErgonGiantObj.Line:
                {
                    double end = ErgonObjP(i, 1) + ErgonGiantObj.LineDelayMs; // Basic rr(100,300) -> Start (100 -> Loop) -> Loop 1500 -> End

                    if (Hit(ErgonObjP(i, 1))) GiantSnd(ErgonGiantObj.SndLineAppear, x, y);

                    if (Hit(end))
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && GiantRectHits(p, x, y, ErgonObjP(i, 0), ErgonObjDir(i), ErgonGiantObj.LineLength, ErgonGiantObj.LineWidth, -ErgonGiantObj.LineLength * .5f))
                            {
                                ErgonObjHit(i, p, ErgonGiantObj.BonusLine, "ErgonGiantLine");
                            }
                        }

                        GiantSnd(ErgonGiantObj.SndLineGone, x, y);
                    }

                    if (ms >= end + 750) ErgonKill(i); // End f8 460 DESTROY; display window = MoonLine_End 750
                    return true;
                }
                case ErgonGiantObj.Ring:
                {
                    double w = ErgonObjP(i, 1), end = w + ErgonGiantObj.RingDelayMs;
                    float r = ErgonGiantObj.RingOuter * ErgonObjP(i, 0), inner = ErgonGiantObj.RingInner * ErgonObjP(i, 0);

                    if (Hit(w)) GiantSnd(ErgonGiantObj.SndSphereStart, x, y);
                    if (Hit(w + 100)) GiantSnd(ErgonGiantObj.SndSphereLoop, x, y);

                    if (Hit(end))
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && GiantRingHits(p, x, y, r, inner))
                            {
                                ErgonObjHit(i, p, ErgonGiantObj.BonusRing, "ErgonGiantRing");
                            }
                        }

                        GiantSnd(ErgonGiantObj.SndSphereExp, x, y);
                    }

                    if (ms >= end + 830) ErgonKill(i); // End f3 300 DESTROY; display window = SunCircle_End 830
                    return true;
                }
                case ErgonGiantObj.Fall:
                    GiantFallStep(i, b, ms, pms);
                    return true;
                case ErgonGiantObj.ExpGen:
                    GiantExpGenStep(i, ms, pms, x, y);
                    return true;
                case ErgonGiantObj.Mist:
                    GiantMistStep(i, b, ms, pms, x, y);
                    return true;
            }

            return false;
        }

        void GiantScreenStep(int i, int b, double ms, float x, float y)
        {
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = st == ErgonGiantObj.ScrStart ? ms : (TickIndex - ErgonObj[b + ErgonObjRules.Aux2]) * 1000.0 / 60;

            switch (st)
            {
                case ErgonGiantObj.ScrStart: // (Player)Moon/SunStart f3 1000 -> Loop
                    if (ms >= 1000) GiantScreenState(b, ErgonGiantObj.ScrLoop);
                    break;
                case ErgonGiantObj.ScrLoop:
                case ErgonGiantObj.ScrCrack: // CHECK TIME 2800 -> End (the crack restarts it)
                    if (st == ErgonGiantObj.ScrCrack && (int)ErgonObjP(i, 2) == 1)
                    { // T4 mode 1: INTERPOLATION MOVE TARGET TIME 100 OFFSET (move_x, move_y) UNIFORM, USE MY DIRECTION BASE
                        float u = (float)Math.Min(1.0, sms / 100.0);
                        ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round((ErgonObjP(i, 6) + ErgonObjDir(i) * ErgonObjP(i, 3) * u) * 8);
                        ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round((ErgonObjP(i, 7) + ErgonObjP(i, 4) * u) * 8);
                    }

                    if (sms > 2800)
                    {
                        GiantScreenState(b, ErgonGiantObj.ScrEnd);
                        x = ErgonObjX(i);
                        y = ErgonObjY(i);

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && GiantRectHits(p, x, y, ErgonObjP(i, 1), ErgonObjDir(i), 2000, 2000, ErgonGiantObj.ScreenOffset))
                            {
                                ErgonObjHit(i, p, ErgonGiantObj.BonusScreen, "ErgonGiantScreen");
                            }
                        }

                        GiantSnd(ErgonGiantObj.SndSlashExp, x, y);
                    }

                    break;
                default: // End f2 1000 DESTROY
                    if (sms >= 1000) ErgonKill(i);
                    break;
            }
        }

        void GiantScreenState(int b, int st)
        {
            ErgonObj[b + ErgonObjRules.Cur] = st;
            ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
        }

        // MoonPhase: 400 T1 ON (+ CHECK TIME EX 50, PROJECT RULE 400) -> 11 moonlines around c:giant_target, 5000 DESTROY;
        //  SunPhase: 400 T3 (2 at a random player) + T0 ON (REPEAT 7 IMMEDIATE, count 1 .. 7: two suncircles per column), 3300 DESTROY
        void GiantPunishStep(int i, int b, double ms, double pms)
        {
            bool sun = ErgonObjP(i, 0) >= 1;

            if (pms < 400 && ms >= 400)
            {
                if (!sun)
                {
                    var p = ErgonP2PlayerById(ErgonP2Var[ErgonField.Target]);

                    if (p != null && ErgonCanHit(p))
                    {
                        var a = ErgonPx(p.Position);
                        // B1 (count = 1): (x, y, angle) per object, POS relative to the player, the generator's RIGHT
                        for (int j = 0; j < 11; j++)
                        {
                            int dx, dy, angle;

                            if (j < 2) { dx = ErRr(20, 30); dy = ErRr(-20, 20); angle = ErRr(20, 60) + 20; }
                            else if (j < 4) { dx = -ErRr(20, 30); dy = ErRr(-20, 20); angle = ErRr(60, 100) + 20; }
                            else if (j < 6 || j == 8) { dx = ErRr(50, 100); dy = ErRr(-20, 20); angle = ErRr(100, 140) + 20; }
                            else { dx = -ErRr(50, 100); dy = ErRr(-20, 20); angle = ErRr(140, 180) + 20; }

                            ErgonSpawn(ErgonGiantObj.Line, a.x + dx, a.y + dy, 1, angle, ErRr(100, 300));
                        }
                    }
                }
                else
                {
                    var r = ErgonRandomPlayer();

                    if (r != null)
                    {
                        var a = ErgonPx(r.Position);
                        float x1 = a.x - ErRr(100, 200), y1 = a.y + ErRr(100, 150);
                        ErgonSpawn(ErgonGiantObj.Ring, x1, y1, 1, ErRr(7, 12) / 10f, ErRr(100, 300));
                        float x2 = a.x + ErRr(100, 200), y2 = a.y - ErRr(100, 150);
                        ErgonSpawn(ErgonGiantObj.Ring, x2, y2, 1, ErRr(7, 12) / 10f, ErRr(100, 300));
                    }

                    for (int c = 1; c <= 7; c++)
                    {
                        float x = ErgonP2Rules.MapX[0] + c * 300 - 200;
                        float y1 = ErRr(ErgonP2Rules.MapY[0] - 200, ErgonP2Rules.MapY[2]);
                        ErgonSpawn(ErgonGiantObj.Ring, x, y1, 1, ErRr(10, 17) / 10f, ErRr(100, 300));
                        float y2 = ErRr(ErgonP2Rules.MapY[5], ErgonP2Rules.MapY[9]);
                        ErgonSpawn(ErgonGiantObj.Ring, x, y2, 1, ErRr(10, 17) / 10f, ErRr(100, 300));
                    }
                }
            }

            if (ms >= (sun ? 3300 : 5000))
            {
                ErgonKill(i);
            }
        }

        // Trace: follows the target until stop_trace_time (REMOVE MOVE PARENT), warning_time -> Exp; Exp: 200 SHAKING + crack art, mists
        //  within DISTANCE < 500 DESTROY, f1 (200) DISTANCE < 500 -> 109119142 (800); 1000 DESTROY (display window GiantCrack01_00 1570)
        public const int GiantFallRadius = 500, GiantFallImpactMs = 200, GiantMistRadius = 150, GiantMistReadyMs = 6500;

        void GiantFallStep(int i, int b, double ms, double pms)
        {
            float warn = ErgonObjP(i, 0), stop = ErgonObjP(i, 1);

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                if (ms < stop)
                {
                    var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);

                    if (p != null && ErgonCanHit(p))
                    {
                        var a = ErgonPx(p.Position);
                        ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(a.x * 8);
                        ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(a.y * 8);
                    }
                }

                if (ms >= warn)
                {
                    ErgonObj[b + ErgonObjRules.Cur] = 1;
                    ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
                    GiantSnd(ErgonGiantObj.SndImpact, ErgonObjX(i), ErgonObjY(i));
                }

                return;
            }

            double e = (TickIndex - ErgonObj[b + ErgonObjRules.Aux2]) * 1000.0 / 60, pe = e - 1000.0 / 60;
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (pe < GiantFallImpactMs && e >= GiantFallImpactMs)
            {
                for (int j = 0; j < ErgonObjRules.Cap; j++)
                {
                    if (ErgonObjKind(j) == ErgonGiantObj.Mist && ErgonEngineDistance(ErgonObjX(j) - x, ErgonObjY(j) - y) < 500)
                    {
                        ErgonKill(j);
                    }
                }

                var boxes = GiantBoxes;

                foreach (var p in Players)
                {
                    var a = ErgonPx(p.Position);

                    if (ErgonCanHit(p) && PlayerDamageBoxes(p, boxes) > 0 && ErgonEngineDistance(a.x - x, a.y - y) < GiantFallRadius)
                    {
                        ErgonObjHit(i, p, ErgonGiantObj.BonusMist, "ErgonGiantMist");
                    }
                }
            }

            if (e >= 1570)
            {
                ErgonKill(i);
            }
        }

        // Create_CS (value 0): T1 .. T5 at 200 / 400 / 600 / 800 / 1000 CIRCLE 10 / 15 / 18 / 21 / 24 at 350 / 550 / 750 / 950 / 1150
        //  (Y AXIS RATE 0.29, START 0, MOVABLE POS ONLY), 7000 DESTROY; Create_RL (value 1): ON SET x = map_x_5, CHECK TIME EX 300 REPEAT 3
        //  IMMEDIATE (0 / 300 / 600) x = map_x_5 +- 225 count; rows map_y_0 / 2 / 4 / 6 / 8 / 10
        static readonly int[] GiantCsCount = { 10, 15, 18, 21, 24 }, GiantCsDist = { 350, 550, 750, 950, 1150 };

        void GiantExpGenStep(int i, double ms, double pms, float x, float y)
        {
            if ((int)ErgonObjP(i, 0) == 0)
            {
                for (int r = 0; r < 5; r++)
                {
                    double at = 200 * (r + 1);

                    if (pms < at && ms >= at)
                    {
                        ErgonCircle(x, y, GiantCsCount[r], GiantCsDist[r], 0, GiantMist);
                    }
                }

                if (ms >= 7000) ErgonKill(i);
                return;
            }

            int cb = i * ErgonObjRules.Stride + ErgonObjRules.Cnt;

            for (int c = 0; c <= 3; c++)
            {
                // c 0 = T1 ON SET centre column; c 1 / 2 / 3 = T0 at 0 / 300 / 600 (create_count after its UPDATE), B0 + / B1 -
                bool now = c <= 1 ? ErgonObj[cb] == 0 : pms < 300 * (c - 1) && ms >= 300 * (c - 1);

                if (!now)
                {
                    continue;
                }

                for (int side = c == 0 ? 1 : -1; side <= 1; side += 2)
                {
                    for (int row = 0; row <= 10; row += 2)
                    {
                        GiantMist(ErgonP2Rules.MapX[5] + side * 225 * c, ErgonP2Rules.MapY[row]);
                    }
                }
            }

            ErgonObj[cb] = 1;
            if (ms >= 600) ErgonKill(i); // no DESTROY trigger (parent die); nothing left to do after the last column
        }

        // Basic rr(0,450) -> TELEPORT y + rr(-3,3) -> Start (f39 1950) -> ExpReady (6500 -> Exp; Sign at 4400) -> Exp f0 DISTANCE < 150
        //  (IS DAMAGEBOX ENABLE, LAST ATTACKSUCCESS 0) -> 109119142 (800), R_ERGON_2ND_GIANT_EXP, f1 80 DESTROY (display: GiantBomb01_06 1210)
        void GiantMistStep(int i, int b, double ms, double pms, float x, float y)
        {
            float w = ErgonObjP(i, 0);
            int st = ErgonObj[b + ErgonObjRules.Cur];

            if (st == 0 && ms >= w)
            {
                ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round((y + ErRr(-3, 3)) * 8);
                ErgonObj[b + ErgonObjRules.Cur] = 1;
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
                return;
            }

            if (st == 0)
            {
                return;
            }

            double e = (TickIndex - ErgonObj[b + ErgonObjRules.Aux2]) * 1000.0 / 60;

            if (st == 1 && e >= 1950)
            {
                ErgonObj[b + ErgonObjRules.Cur] = 2;
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
            }
            else if (st == 2 && e >= GiantMistReadyMs)
            {
                ErgonObj[b + ErgonObjRules.Cur] = 3;
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
                ErgonObj[b + ErgonObjRules.P0 + 1] = ErRr(80, 110) * 100; // Exp f0 GiantBomb01_06 SCALE PERCENT rr(80,110)
                var boxes = GiantBoxes;

                foreach (var p in Players)
                {
                    var a = ErgonPx(p.Position);

                    if (ErgonCanHit(p) && PlayerDamageBoxes(p, boxes) > 0 && ErgonEngineDistance(a.x - x, a.y - y) < GiantMistRadius)
                    {
                        ErgonObjHit(i, p, ErgonGiantObj.BonusMist, "ErgonGiantMist");
                    }
                }

                GiantSnd(ErgonGiantObj.SndMistExp, x, y);
            }
            else if (st == 3 && e >= 1210)
            {
                ErgonKill(i);
            }
        }

        // ---------------- geometry against the player's damage boxes (screen px: x = map x, y = map y - z) ----------------
        RaidDamageBoxes.Box[] giantBoxes;
        RaidDamageBoxes.Box[] GiantBoxes => giantBoxes ?? (giantBoxes = new RaidDamageBoxes.Box[8]);

        // CHECK RECT INTERSECTION TO DAMAGEBOX [RECT INFO] len wid [ANGLE] a [POS OFFSET] off 0 (centre = P + R(a) (len / 2 + off, 0), dir mirrors)
        public bool GiantRectHits(PlayerState p, float x, float y, float angle, int dir, float len, float wid, float off)
        {
            var boxes = GiantBoxes;
            int n = PlayerDamageBoxes(p, boxes);
            var q = ErgonPx(p.Position);
            float pz = ErgonPz(p);
            double a = angle * Math.PI / 180;
            float ox = x + (float)(dir * Math.Cos(a)) * off, oy = y - (float)Math.Sin(a) * off;

            for (int k = 0; k < n; k++)
            {
                var bx = boxes[k];

                if (ProtoSlashRules.ScreenRectHits(ox, oy, angle, dir, len, wid, q.x + bx.X + bx.W * .5f, q.y - pz - bx.Z - bx.H * .5f, bx.W * .5f, bx.H * .5f))
                {
                    return true;
                }
            }

            return false;
        }

        // CHECK CIRCLE INTERSECTION R (nearest point of a box within R) and NOT IS DAMAGEBOX IN CIRCLE R2 (all four corners closer than R2)
        public bool GiantRingHits(PlayerState p, float x, float y, float r, float inner)
        {
            var boxes = GiantBoxes;
            int n = PlayerDamageBoxes(p, boxes);
            var q = ErgonPx(p.Position);
            float pz = ErgonPz(p);
            return ErgonRingTouches(boxes, n, q.x - x, q.y - pz - y, r, inner);
        }

        // A single fully sheltered box protects the character. Keep the inner
        // boundary strict so an exact tangent still counts as a ring contact.
        public static bool ErgonRingTouches(RaidDamageBoxes.Box[] boxes, int n, float dx, float dy, float r, float inner)
        {
            bool touch = false;

            for (int k = 0; k < n; k++)
            {
                var bx = boxes[k];
                float x0 = dx + bx.X, x1 = x0 + bx.W, y1 = dy - bx.Z, y0 = y1 - bx.H;
                float nx = Math.Max(x0, Math.Min(0, x1)), ny = Math.Max(y0, Math.Min(0, y1));
                touch |= nx * nx + ny * ny <= r * r;
                float fx = Math.Max(Math.Abs(x0), Math.Abs(x1)), fy = Math.Max(Math.Abs(y0), Math.Abs(y1));
                if (fx * fx + fy * fy < inner * inner) return false;
            }

            return touch;
        }

        // ---------------- phase 3 (RaidSimulation.ErgonP3.cs): the shared field rows (Codex draft, kept as it was) ----------------
        void Field(int kind, float x, float y, int hit, float angle, float size, float depth, int bonus, int follow = 0, int target = -1, int delay = 0, int family = 0)
        {
            int i = ErgonSpawn(kind, x, y, 1, hit, angle, size, depth, bonus, follow, delay, family);
            if (i >= 0) ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = target;
        }

        void FieldStep(int i, int k, int b, double age)
        {
            float hit = ErgonObjP(i, 0), width = ErgonObjP(i, 2), depth = ErgonObjP(i, 3);
            if (age >= hit + (k == ErgonField.Split ? 1000 : k == ErgonField.Halo ? 300 : k == ErgonField.Fog ? 1210 : 600))
            {
                ErgonKill(i);
                return;
            }
            if (age < ErgonObjP(i, 5))
            {
                var target = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);
                if (target != null && ErgonCanHit(target))
                {
                    var at = ErgonPx(target.Position);
                    ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(at.x * 8);
                    ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(at.y * 8);
                }
            }
            if (age < hit || ErgonObj[b + ErgonObjRules.Hit] != 0) return;
            ErgonObj[b + ErgonObjRules.Hit] = 1;
            double a = ErgonObjP(i, 1) * Math.PI / 180;
            double cs = Math.Cos(a), sn = Math.Sin(a);
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p)) continue;
                var pos = ErgonPx(p.Position);
                float dx = pos.x - ErgonObjX(i), dy = pos.y - ErgonObjY(i);
                if (k == ErgonField.Split) { dx -= width; dy -= depth; }
                double along = dx * cs - dy * sn, across = dx * sn + dy * cs;
                int dist = ErgonEngineDistance(dx, dy);
                bool inside;
                switch (k)
                {
                    case ErgonField.Claw: inside = along >= -(width == 180 ? (ErgonObjP(i, 1) == 0 ? 100 : 150) : 125) &&
                        along < width - (width == 180 ? (ErgonObjP(i, 1) == 0 ? 100 : 150) : 125) && Math.Abs(across) < 1500; break;
                    case ErgonField.Split: inside = along >= 20 && along < 2020 && Math.Abs(across) < 1000; break;
                    case ErgonField.Ray:
                    case ErgonField.Thread: inside = Math.Abs(across) <= depth * .5 + 14 && Math.Abs(along) <= width * .5; break;
                    case ErgonField.Halo: inside = dist <= width + 18 && dist >= width * 145 / 150 - 18; break;
                    default: inside = dist < width; break;
                }
                if (inside) DragonHit(p, (int)ErgonObjP(i, 4), ErgonPhase3 ? "ErgonFinal" : "ErgonGiant", k);
            }
        }
    }
}
