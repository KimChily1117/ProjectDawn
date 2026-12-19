#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 2페이즈 stage 2 -- the sun-phase normal attacks (ai/Action2.lua picks 17 / 18 / 19 / 20 / 21; Attack_16 = A18's
    //  chain) and their etc chains, from Research/ergon-extreme-20261211/p2/sec-A2-ai-normals.md §3 (frame times = BASE ANI DELAY sums,
    //  ErgonP2Rules.Acts). "POS x y" = boss-relative map px, x mirrored by the boss direction (the phase-1 / stage-1 convention).
    //   A17 -> (≈700, the INTERP end) E79 -> E80 -> E81 -> E82        jump to the atk23_des_dummy point near the centre + four tail rings
    //   A18 -> (f8) A16 -> (1500) E75 -> E76 -> E77 -> E78             jump onto a random player + three backward tail rings + a big circle
    //   A19                                                            target circle, jump + landing, circleexpgenerator (six sun rings)
    //   A20                                                            two stamps 300 ahead (IS IN FRAME windows) + two circleexpgenerators
    //   A21 -> (f33) E92                                               5 + 5 sunslash, step back, somersault kick RECT
    //  Damage: every hit goes through DragonHit with the .atk [damage bonus] (the common rule, user decision: Ergon damage is never lowered):
    //  ATTACK_16 / 17 / 19 500, ATTACK_20 / 21 600 (sec-A2 §0-2), SunExp.atk 300, MoonSlashAttackObject.atk 100 (the 109119140 a sunslash makes).
    //  Hit frequency (the stage-1 PROJECT RULEs): a [FRAME] / [FRAME SET] trigger = one evaluation per listed frame (E79 f16 + f17 = up to two);
    //  an [IS IN FRAME] window (A20 f11, f19) hits a player once per window; a passive object hits a player once (sunexp: once per sun ring row,
    //  every sunexp of the ring in range counts -- PROJECT RULE below; sunslash: once per slash).
    //  Not modelled (as stage 1): the .atk reactions, the PARABOLA heights of the jumps (A17 300, A18 / A19 350: the boss slides on the floor),
    //  SHAKING (client), E79 T6 (moonfoxball 109119173 present -> custom 2: a main-pattern object).
    //  2026-12-12 stage 4: the main-pattern returns A19 f20 / E78 f19 / E82 f16 -> E142 (o:atk_28_pattern_state == 1 and c:mainduring == 1, the
    //  sun main 1 of RaidSimulation.ErgonP2Mains2.cs).
    public partial class RaidSimulation
    {
        bool ErgonP2Return28(ErgonRules.Act d, int f, double e, double pe)
        {
            if (ErFrame(d, f, e, pe) && ErgonP2Var[ErgonP2Rules.PAtk28State] == 1 && ErgonP2Var[ErgonP2Rules.PMainDuring] == 1)
            {
                ErgonChain(ErgonP2Rules.ActE142);
                return true;
            }

            return false;
        }

        // ---------------- ON SET ACTION + frame 0 ----------------
        void ErgonP2SunEnter(int id)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            switch (id)
            {
                case ErgonP2Rules.ActA16:
                    // ON SET: x <= mapCenterX() -> LEFT, else RIGHT (looks at the near wall; E75 / E76 walk back towards the centre);
                    //  RING PARENT (0, 0) 1200 / 600 TIME 1940 POST 200 (-> E75 f4)
                    v[ErgonRules.VFacing] = s.x <= ErgonP2Rules.MapCenterX ? -1 : 1;
                    ErgonWarnRing(s.x, s.y, 1200, 600, 1940, 200);
                    break;
                case ErgonP2Rules.ActA17:
                    // T0 atk23_des_dummy 109122711: boss x < mapCenterX() -> MAP (rr(map_x_5, map_x_6), rr(map_y_2, map_y_7)), else (rr(map_x_4, map_x_5), ...)
                    v[ErgonRules.VC] = s.x < ErgonP2Rules.MapCenterX ? ErRr(721, 842) : ErRr(600, 721);
                    v[ErgonRules.VD] = ErRr(219, 394);
                    break;
                case ErgonP2Rules.ActA18:
                    ErgonP2SunDummy(false);
                    break;
                case ErgonP2Rules.ActA19:
                    ErgonP2SunDummy(true);
                    break;
                case ErgonP2Rules.ActA20:
                {
                    var p = ErRel(300, 0);
                    ErgonWarn(p.x, p.y, 700, 1460, 200, false, false); // f0 CIRCLE PARENT (300, 0) 700 TIME 1460 POST 200
                    break;
                }
                case ErgonP2Rules.ActA21:
                {
                    var p = ErRel(-150, 110);
                    ErgonP2WarnBox(p.x, p.y, 2000, 150, 0, 2060, 400, false); // f0 BOX PARENT (-150, +110) 2000 x 150 TIME 2060 POST 400
                    break;
                }
                case ErgonP2Rules.ActE75:
                    ErgonP2DesWarning(-300, 1100, 500, 1380); // deswarning 109123112 POS (-300, rr(-75, 75)) ARG (1100, 500, 1380)
                    break;
                case ErgonP2Rules.ActE76:
                    ErgonP2DesWarning(-200, 1000, 400, 1280);
                    break;
                case ErgonP2Rules.ActE77:
                    ErgonWarn(s.x, s.y, 1400, 2300, 200, false, true); // CIRCLE (ID WARNING) PARENT (0, 0) 1400 TIME 2300 POST 200
                    break;
                case ErgonP2Rules.ActE79:
                    ErgonWarnRing(s.x, s.y, 1600, 1200, 1880, 200); // T1 RING 1600 / 1200 + CIRCLE 800, TIME 1880, POST 200
                    ErgonWarn(s.x, s.y, 800, 1880, 200, false, true);
                    break;
            }
        }

        // A18 / A19 T0: WHICH PLAYER GET TARGET RANDOM 1 -> SET DIRECTION TO CHECKUP, desdummy 109119128 at the player (A19 also CIRCLE 720
        //  TIME 1700 POST 200 at the player); none -> desdummy at MAP (rr(map_x_2, map_x_8), mapCenterY()) (A19: the CIRCLE at the boss).
        //  PROJECT RULE: A18's dummies are never destroyed in the original and f1 moves to every count-18 dummy (several = 미확인): the newest is used.
        void ErgonP2SunDummy(bool circle)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            var p = ErgonRandomPlayer();

            if (p != null)
            {
                var q = ErgonPx(p.Position);

                if (Math.Abs(q.x - s.x) > .5f)
                {
                    v[ErgonRules.VFacing] = q.x > s.x ? 1 : -1;
                }

                v[ErgonRules.VC] = (int)Math.Round(q.x);
                v[ErgonRules.VD] = (int)Math.Round(q.y);

                if (circle)
                {
                    ErgonWarn(q.x, q.y, 720, 1700, 200, false, false);
                }
            }
            else
            {
                v[ErgonRules.VC] = ErRr(358, 1084);
                v[ErgonRules.VD] = ErgonP2Rules.MapCenterY;

                if (circle)
                {
                    ErgonWarn(s.x, s.y, 720, 1700, 200, false, false);
                }
            }
        }

        // deswarning 109123112 (size_0, size_1, warning_time): RING PARENT (0, 0) TIME warning_time POST 400 (FOA_RED), DESTROY at time + 1000
        //  (the display row ends with its POST); the point = where the boss walks to (E75 / E76 interpolation target, ErgonAiVar VC / VD).
        //  [MOVE MOVABLE ROUGH POS BETWEEN PARENT] (the engine's correction, 미확인): PROJECT RULE = clamped into the walkable rectangle.
        void ErgonP2DesWarning(float back, float outer, float inner, float time)
        {
            var v = ErgonAiVar;
            var p = ErRel(back, ErRr(-75, 75));
            var g = ErgonRoomGeo;
            float x = Math.Max(g.MinX, Math.Min(g.MaxX, p.x)), y = Math.Max(g.MinY, Math.Min(g.MaxY, p.y));
            v[ErgonRules.VC] = (int)Math.Round(x);
            v[ErgonRules.VD] = (int)Math.Round(y);
            ErgonSpawn(ErgonObjRules.WarnRing, x, y, 1, outer, inner, time, 400); // no FOLLOW: it marks a map point
        }

        // ---------------- per tick ----------------
        bool ErgonP2SunStep(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            switch (id)
            {
                // ---- A16 (960 ms loop): CHECK TIME EX 1500 REPEAT 1 -> E75 ----
                case ErgonP2Rules.ActA16:
                    if (e >= 1500)
                    {
                        ErgonChain(ErgonP2Rules.ActE75);
                        return true;
                    }

                    return false;

                // ---- A17: f1 face the dummy + INTERP f1-6 PARABOLA (top 300) -> at its end (f7 start, 700) SET CUSTOM ACTION 79 ----
                case ErgonP2Rules.ActA17:
                {
                    float tx = v[ErgonRules.VC], ty = v[ErgonRules.VD];

                    if (ErFrame(d, 1, e, pe))
                    {
                        if (Math.Abs(tx - s.x) > .5f)
                        {
                            v[ErgonRules.VFacing] = tx > s.x ? 1 : -1;
                        }

                        ErgonMoveTo(d, 1, 6, new Vector2(tx, ty), 0);
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE79); // B3 "[NEXT BEHAVIOR] 3" read as the end of the interpolation (engine 미확인)
                        return true;
                    }

                    return false;
                }

                // ---- A18: f1 INTERP f1-5 (320 -> 820) to the dummy, f8 (1020) SET ATTACK ACTION 16 ----
                case ErgonP2Rules.ActA18:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonMoveTo(d, 1, 5, new Vector2(v[ErgonRules.VC], v[ErgonRules.VD]), 0);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActA16);
                        return true;
                    }

                    return false;

                // ---- A19: f13 INTERP f13-17 to the dummy, f18 (1700) landing d < 360 (no z test) + circleexpgenerator at the boss ----
                case ErgonP2Rules.ActA19:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonP2Fx(ErgonP2SunFx.Jump01, s.x, s.y, 0, 1f, false);
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx(ErgonP2SunFx.Jump04, s.x, s.y, 0, 1f, false);
                    }

                    if (ErFrame(d, 13, e, pe))
                    {
                        ErgonP2Fx(ErgonP2SunFx.Jump01, s.x, s.y, 0, 1f, false);
                        ErgonMoveTo(d, 13, 17, new Vector2(v[ErgonRules.VC], v[ErgonRules.VD]), 0);
                    }

                    if (ErFrame(d, 18, e, pe))
                    {
                        ErgonP2Fx(ErgonP2SunFx.Jump04, s.x, s.y, 0, 1f, false);
                        ErgonP2Fx(ErgonP2SunFx.Stamp25, s.x, s.y, 0, 1f, false);
                        ErgonP2Fx(ErgonP2SunFx.Stamp01, s.x, s.y, 0, 1f, false);
                        ErgonP2BodyCircle(360, float.MaxValue, ErgonP2ObjRules.BonusAttack19); // T3 DISTANCE < 360, no ZPOS (ATTACK_19)
                        ErgonSpawn(ErgonP2ObjRules.SunGen, s.x, s.y, ErDir, 400, 0, 0); // T4 circleexpgenerator 109123162, default args
                    }

                    return ErgonP2Return28(d, 20, e, pe); // f20: count-19 dummy DESTROY; the main return (-> E142, stage 4)

                // ---- A20: stamp at (300, 0) f11 (1460) and f19 (4360) ----
                case ErgonP2Rules.ActA20:
                {
                    var p = ErRel(300, 0);

                    if (ErFrame(d, 9, e, pe) || ErFrame(d, 17, e, pe))
                    {
                        ErgonP2Fx(ErgonP2SunFx.CastLoop, s.x, s.y, 0, 1f, true); // T5 AttackCast01SunLoop_00 (CASTING)
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonKillKind(ErgonP2ObjRules.SunFx, ErgonP2SunFx.CastLoop); // T6 f11 delete
                        ErgonP2Fx(ErgonP2SunFx.Stamp25, p.x, p.y, 0, 1.1f, false);
                        ErgonP2Fx(ErgonP2SunFx.Stamp01, p.x, p.y, 0, 1.1f, false);
                        ErgonWarn(p.x, p.y, 1000, 2900, 200, false, false); // CIRCLE (300, 0) 1000 TIME 2900 POST 200 (-> f19)
                        ErgonSpawn(ErgonP2ObjRules.SunGen, p.x, p.y, ErDir, 400, 0, 0);
                    }

                    if (e >= d.Start[11] && e < d.Start[12])
                    {
                        ErgonP2Stamp(p, 350, ErgonRules.VA); // T3 IS IN FRAME 11 11: distanceEllipse <= 350, ZPOS < 300 (ATTACK_20)
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        ErgonKillKind(ErgonP2ObjRules.SunFx, ErgonP2SunFx.CastLoop);
                        ErgonP2Fx(ErgonP2SunFx.Stamp25, p.x, p.y, 0, 1.6f, false);
                        ErgonP2Fx(ErgonP2SunFx.Stamp01, p.x, p.y, 0, 1.6f, false);
                        ErgonSpawn(ErgonP2ObjRules.SunGen, p.x, p.y, ErDir, 450, 7, 0); // B2 circleexpgenerator ARG (450, 7)
                    }

                    if (e >= d.Start[19] && e < d.Start[20])
                    {
                        ErgonP2Stamp(p, 500, ErgonRules.VB); // T4 <= 500
                    }

                    return false;
                }

                // ---- A21: 5 + 5 sunslash, step back, kick box, f33 -> E92 ----
                case ErgonP2Rules.ActA21:
                    if (ErFrame(d, 8, e, pe))
                    {
                        var p = ErRel(-150, -110);
                        ErgonP2WarnBox(p.x, p.y, 2000, 150, 0, 2320, 400, false); // f8 BOX PARENT (-150, -110) TIME 2320 POST 400
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonP2Fx(ErgonP2SunFx.CastLoop, s.x, s.y, 0, 1f, true);
                    }

                    if (ErFrame(d, 11, e, pe) || ErFrame(d, 19, e, pe))
                    {
                        float sy = ErFrame(d, 11, e, pe) ? 1 : -1;
                        ErgonKillKind(ErgonP2ObjRules.SunFx, ErgonP2SunFx.CastLoop);
                        float[,] at = { { -50, 65 }, { -25, 90 }, { 0, 115 }, { -25, 135 }, { -50, 160 } };

                        for (int n = 0; n < 5; n++)
                        {
                            var q = ErRel(at[n, 0], sy * at[n, 1]);
                            ErgonSpawn(ErgonP2ObjRules.SunSlash, q.x, q.y, ErDir, 100); // sunslash 109122722, no ARG: attack_range 100
                        }
                    }

                    if (ErFrame(d, 24, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // SET DIRECTION REVERSE + INTERP f24-25 OFFSET -500 UNIFORM (500 the original way)
                        ErgonMoveTo(d, 24, 25, new Vector2(s.x - 500 * ErDir, s.y), 0);
                    }

                    if (ErFrame(d, 26, e, pe))
                    {
                        ErgonMoveTo(d, 28, 30, new Vector2(s.x - 100 * ErDir, s.y), 0); // trigger f26, interpolation f28-30 OFFSET -100
                    }

                    if (ErFrame(d, 31, e, pe))
                    {
                        var p = ErRel(100, 0);
                        ErgonP2WarnBox(p.x, p.y, 700, 100, 0, 1400, 300, false); // f31 BOX PARENT (100, 0) 700 x 100 TIME 1400 POST 300
                    }

                    if (ErFrame(d, 33, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE92);
                        return true;
                    }

                    return false;

                case ErgonP2Rules.ActE92:
                    if (ErFrame(d, 3, e, pe))
                    {
                        var p = ErRel(350, 0);
                        ErgonP2Fx(ErgonP2SunFx.KickFront, p.x, p.y, 0, 1f, false);
                        ErgonP2Fx(ErgonP2SunFx.Kick00, p.x, p.y, 0, 1f, false);
                        ErgonP2BodyRect(0, 700, 100, 180, ErgonP2ObjRules.BonusAttack21, true); // RECT 700 x 100, ZPOS < 180, once (ATTACK_21)
                    }

                    return false;

                // ---- E75 / E76 / E77 / E78 (ATTACK_16): tail ring then walk to the deswarning point ----
                case ErgonP2Rules.ActE75:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonP2Tail(300, 600, 0, 170, ErgonP2ObjRules.BonusAttack16, .9f, -50);
                    }

                    if (ErFrame(d, 5, e, pe))
                    {
                        ErgonMoveTo(d, 5, 7, new Vector2(v[ErgonRules.VC] + 50 * ErDir, v[ErgonRules.VD]), 0);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonMoveTo(d, 8, 11, new Vector2(v[ErgonRules.VC], v[ErgonRules.VD]), 1);
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE76);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE76:
                    if (ErFrame(d, 3, e, pe))
                    {
                        ErgonP2Tail(250, 550, 0, 170, ErgonP2ObjRules.BonusAttack16, .85f, -50);
                    }

                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonMoveTo(d, 4, 6, new Vector2(v[ErgonRules.VC] + 50 * ErDir, v[ErgonRules.VD]), 0);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonMoveTo(d, 8, 10, new Vector2(v[ErgonRules.VC], v[ErgonRules.VD]), 1);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE77);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE77:
                    if (ErFrame(d, 3, e, pe))
                    {
                        ErgonP2Tail(200, 500, 0, 170, ErgonP2ObjRules.BonusAttack16, .8f, -50);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE78);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE78:
                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonP2Tail(-1, -1, 700, 170, ErgonP2ObjRules.BonusAttack16, 1.1f, -50); // d < 700
                    }

                    return ErgonP2Return28(d, 19, e, pe); // f19: the main return (stage 4); ends at 2000

                // ---- E79 / E80 / E81 / E82 (ATTACK_17): four tail rings in place ----
                case ErgonP2Rules.ActE79:
                    if (ErFrame(d, 16, e, pe) || ErFrame(d, 17, e, pe))
                    {
                        ErgonP2Tail(600, 800, 400, 220, ErgonP2ObjRules.BonusAttack17, ErFrame(d, 16, e, pe) ? 1.4f : 0, -70); // T2 / T3
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        ErgonWarnRing(s.x, s.y, 1400, 800, 1040, 200); // T5 RING 1400 / 800 + CIRCLE 400, TIME 1040 (-> E80 f4)
                        ErgonWarn(s.x, s.y, 400, 1040, 200, false, true);
                    }

                    if (ErFrame(d, 24, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE80);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE80:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonP2Tail(400, 700, 200, 220, ErgonP2ObjRules.BonusAttack17, 1.15f, -50);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonWarnRing(s.x, s.y, 1600, 600, 920, 200); // RING 1600 / 600 TIME 920 (-> E81 f4)
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE81);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE81:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonP2Tail(300, 800, 0, 220, ErgonP2ObjRules.BonusAttack17, 1.4f, -70);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonWarn(s.x, s.y, 1500, 1680, 200, false, true); // CIRCLE 1500 TIME 1680 (-> E82 f12)
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE82);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE82:
                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonP2Tail(-1, -1, 750, 220, ErgonP2ObjRules.BonusAttack17, 1.4f, -70); // + every atk23_des_dummy DESTROY (A17's mark)
                    }

                    return ErgonP2Return28(d, 16, e, pe); // f16: the main return (stage 4); ends at 1900
            }

            return false;
        }

        // one tail-swing frame: APPEND HIT (lo < d < hi) or d < inner, ZPOS < zMax (lo < 0 = no ring) + TailSwingSun_Front / _Back (z) / _Bottom
        //  at the boss (scale 0 = no effect: the second frame of the same swing)
        void ErgonP2Tail(float lo, float hi, float inner, float zMax, float bonus, float scale, float backZ)
        {
            var s = ErgonBossPx;

            if (scale > 0)
            {
                ErgonP2Fx(ErgonP2SunFx.TailBottom, s.x, s.y, 0, scale, false);
                ErgonP2Fx(ErgonP2SunFx.TailBack, s.x, s.y, backZ, scale, false);
                ErgonP2Fx(ErgonP2SunFx.TailFront, s.x, s.y, 0, scale, false);
            }

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= zMax)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                int dd = ErgonEngineDistance(q.x - s.x, q.y - s.y);

                if (lo >= 0 && dd > lo && dd < hi || dd < inner)
                {
                    DragonHit(p, bonus, "ErgonP2Body", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        // A20 stamp window: distanceEllipse(at, t) <= r, ZPOS < 300, once per player per window (mask slot).
        //  PROJECT RULE: distanceEllipse = the engine DISTANCE (y / 0.29) -- the engine formula is 미확인 (anima-p2 CR10).
        void ErgonP2Stamp(Vector2 at, float r, int maskSlot)
        {
            foreach (var p in Players)
            {
                int bit = 1 << (p.Id & 31);

                if (!ErgonCanHit(p) || ErgonPz(p) >= 300 || (ErgonAiVar[maskSlot] & bit) != 0)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - at.x, q.y - at.y) <= r)
                {
                    ErgonAiVar[maskSlot] |= bit;
                    DragonHit(p, ErgonP2ObjRules.BonusAttack20, "ErgonP2Body", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        // a [CREATE ANIMATION OBJECT] of the sun acts as a display row (kind 51): clip, scale, z (map px), lifetime = the clip's length
        void ErgonP2Fx(int clip, float x, float y, float z, float scale, bool actionBound)
        {
            int i = ErgonSpawn(ErgonP2ObjRules.SunFx, x, y, ErDir, clip, scale, z, ErgonP2SunFx.LifeMs[clip]);

            if (i >= 0 && actionBound)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Flags] = ErgonObjRules.FlagActionBound;
            }
        }

        void ErgonKillKind(int kind, int clip)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind && (int)Math.Round(ErgonObjP(i, 0)) == clip)
                {
                    ErgonKill(i);
                }
            }
        }

        // ---------------- objects (kinds 48-51) ----------------
        bool ErgonP2SunObjStep(int i, int k, double ms, double pms, float x, float y)
        {
            switch (k)
            {
                case ErgonP2ObjRules.SunGen:
                {
                    // circleexpgenerator 109123162 (value, add_count, sound): CREATE PASSIVEOBJECT CIRCLE 109123163 at 0 / 100 / 200 / 300 / 400 / 600 ms,
                    //  COUNT 10 / 16 / 24 / 30 / 35 / 35 + add_count, DISTANCE value + 0 / 200 / 400 / 600 / 800 / 1000; one row per ring (kind 49)
                    float value = ErgonObjP(i, 0), add = ErgonObjP(i, 1), sound = ErgonObjP(i, 2);

                    for (int r = 0; r < 6; r++)
                    {
                        double at = ErgonP2SunRules.GenMs[r];

                        if (pms < at && ms >= at)
                        {
                            ErgonSpawn(ErgonP2ObjRules.SunRing, x, y, ErgonObjDir(i), ErgonP2SunRules.GenCount[r] + add, value + 200 * r, sound);
                        }
                    }

                    if (ms >= ErgonP2SunRules.GenMs[5])
                    {
                        ErgonKill(i); // the generator has no DESTROY in the original (an invisible 80 ms Basic.ani); its rings carry on
                    }

                    return true;
                }
                case ErgonP2ObjRules.SunRing:
                    ErgonP2SunRingStep(i, ms, pms, x, y);
                    return true;
                case ErgonP2ObjRules.SunSlash:
                {
                    // sunslash 109122722 Move: SET X SPEED 2000 (the boss direction -- the object's own direction is 미확인), every 24 ms d < range,
                    //  ZPOS < 180 x scale -> 109119140 moonslashattackobject (MoonSlashAttackObject.atk bonus 100) on the player. PROJECT RULE: one hit per
                    //  player per slash (the original makes a new 109119140 every 24 ms with no filter; read like stage 1's moonslash).
                    float range = ErgonObjP(i, 0);
                    float scale = ErgonObjP(i, 1) > 0 ? ErgonObjP(i, 1) : 1f; // 2026-12-12 stage 4: OBJECT SCALE (A27 fox 0.6, E100 0.7); range <= 0 = animation_dummy

                    if (Math.Floor(ms / ErgonP2SunRules.SlashHitMs) > Math.Floor(Math.Max(0, pms) / ErgonP2SunRules.SlashHitMs) || pms < 0)
                    {
                        float cx = ErgonP2MoverX(i, ms);

                        foreach (var p in Players)
                        {
                            if (!ErgonCanHit(p) || ErgonPz(p) >= 180 * scale)
                            {
                                continue;
                            }

                            var q = ErgonPx(p.Position);

                            if (range > 0 && ErgonEngineDistance(q.x - cx, q.y - y) < range)
                            {
                                ErgonObjHit(i, p, ErgonP2ObjRules.BonusSunSlash, "ErgonP2SunSlash");
                            }
                        }
                    }

                    if (ms >= ErgonP2SunRules.SlashMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
                }
                case ErgonP2ObjRules.SunFx:
                    if (ErgonObjP(i, 3) > 0 && ms >= ErgonObjP(i, 3))
                    {
                        ErgonKill(i);
                    }

                    return true;
            }

            return ErgonP2MainObjStep(i, k, ms, pms, x, y) || ErgonP2Main2ObjStep(i, k, ms, pms, x, y); // 2026-12-12 stage 3 kinds 52-62 (RaidSimulation.ErgonP2Mains.cs), stage 4 63-78 (ErgonP2Mains2.cs)
        }

        // one ring of sunexp 109123163 (sunexp2.obj, exp_wait_time 1000, scale 1): Basic 0..420 (f5 -> ExpReady2), CHECK TIME EX 1000 -> Exp2 at
        //  1420: [FRAME SET] 0-4 (1420 / 1480 / 1540 / 1600 / 1660) d < 120, ZPOS < 180, [IS LAST ATTACKSUCCESS] 0 -> APPEND HIT (SunExp.atk 300);
        //  f19 (2580) DESTROY. PROJECT RULE: the ring is one row; a player is hit once per ring row ([IS LAST ATTACKSUCCESS] 0 read as "not hit
        //  by this object yet"), by as many of its sunexps as are in range at that evaluation.
        void ErgonP2SunRingStep(int i, double ms, double pms, float x, float y)
        {
            int n = (int)Math.Round(ErgonObjP(i, 0));

            for (int f = 0; f < 5; f++)
            {
                double at = ErgonP2SunRules.ExpMs + ErgonP2SunRules.ExpFrameMs * f;

                if (!(pms < at && ms >= at))
                {
                    continue;
                }

                int b = i * ErgonObjRules.Stride;

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) >= 180 || (ErgonObj[b + ErgonObjRules.Hit] & (1 << (p.Id & 31))) != 0)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    int hits = 0;

                    for (int j = 0; j < n; j++)
                    {
                        if (ErgonSunExpAt(i, j, out float ex, out float ey) && ErgonEngineDistance(q.x - ex, q.y - ey) < ErgonP2SunRules.ExpRange)
                        {
                            hits++;
                        }
                    }

                    for (int h = 0; h < hits; h++)
                    {
                        if (h == 0)
                        {
                            ErgonObjHit(i, p, ErgonP2ObjRules.BonusSunExp, "ErgonP2SunExp");
                        }
                        else
                        {
                            DragonHit(p, ErgonP2ObjRules.BonusSunExp, "ErgonP2SunExp", ErgonObj[b + ErgonObjRules.Act]);
                        }
                    }
                }
            }

            if (ms >= ErgonP2SunRules.ExpEndMs)
            {
                ErgonKill(i);
            }
        }

        // sunexp j of ring row i (also the client's draw point): [CREATE PASSIVEOBJECT CIRCLE] angle trunc(j / count x 360), x + trunc(cos x D),
        //  y + trunc(sin x D x 0.29) (Y AXIS RATE 0.29). [MOVABLE POS ONLY] (engine meaning 미확인): PROJECT RULE = a point outside the walkable
        //  rectangle of the current map is not created (false).
        public bool ErgonSunExpAt(int i, int j, out float x, out float y)
        {
            int n = Math.Max(1, (int)Math.Round(ErgonObjP(i, 0)));
            float dist = ErgonObjP(i, 1);
            double a = Math.Truncate(j * 360.0 / n) * Math.PI / 180.0;
            x = ErgonObjX(i) + (float)Math.Truncate(Math.Cos(a) * dist);
            y = ErgonObjY(i) + (float)Math.Truncate(Math.Sin(a) * dist * ErgonRules.Rate);
            var g = ErgonRoomGeo;
            return x >= g.MinX && x <= g.MaxX && y >= g.MinY && y <= g.MaxY;
        }

        // ---------------- tests ----------------
        public int ErgonP2TestCountKind(int kind)
        {
            int c = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind)
                {
                    c++;
                }
            }

            return c;
        }
    }

    // sun objects' timing (p2/sec-A2 §3-3 / §3-5, sunexp Exp2 frames from exp2/sunboom_front.ani 60 ms steps)
    public static class ErgonP2SunRules
    {
        public static readonly int[] GenMs = { 0, 100, 200, 300, 400, 600 };
        public static readonly int[] GenCount = { 10, 16, 24, 30, 35, 35 };
        public const int ExpMs = 1420, ExpFrameMs = 60, ExpEndMs = 2580, ReadyMs = 420, ExpRange = 120;
        public const int SlashMs = 2000, SlashHitMs = 24, CrackMs = 25, CrackCount = 60;
    }

    // SunFx clip ids (kind 51 P0) = the [CREATE ANIMATION OBJECT] .anis of the sun acts (Tools/ImportErgonP2Art.py ergon2_<name>);
    //  LifeMs = each .ani's length (p2s2 frame sums)
    public static class ErgonP2SunFx
    {
        public const int TailFront = 0, TailBack = 1, TailBottom = 2, Stamp25 = 3, Stamp01 = 4, KickFront = 5, Kick00 = 6, CastLoop = 7, Jump01 = 8, Jump04 = 9;
        public static readonly string[] Clip =
        {
            "ergon2_tailswingsun_front", "ergon2_tailswingsun_back", "ergon2_tailswingsun_bottom", "ergon2_stampbomb01sun_25", "ergon2_stampbomb01sun_01",
            "ergon2_sunsomersaultkick_front", "ergon2_sunsomersaultkick_00", "ergon2_attackcast01sunloop_00", "ergon2_jump_01", "ergon2_jump_04"
        };
        public static readonly bool[] Bottom = { false, false, true, false, true, false, true, false, false, false };
        public static readonly float[] LifeMs = { 1810, 1810, 1860, 1500, 1320, 1340, 1420, 0 /* CASTING loop: removed by its trigger */, 720, 1100 };
    }
}
