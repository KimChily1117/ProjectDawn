#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 2페이즈 stage 1 -- the action timelines (p2/sec-A2-ai-normals.md §2, p2/sec-D2 §1): the flow actions E156 /
    //  E121 / E30 / E31, Neutralize and the moon AI attacks A9, A10 -> A13, A11, A12. Frame times are the BASE ANI DELAY sums
    //  (ErgonP2Rules.Acts); "POS x y" = boss-relative map px with x mirrored by the boss direction (the phase-1 convention).
    //  Boss-body hits (APPEND HIT of the boss .atk ATTACK_n, P2-SPEC §1 / sec-A2 §0-2) go through DragonHit like every Ergon hit. Each listed
    //  [FRAME] is one evaluation (A10 T21 f18 / f19 / f25 / f26, A12 T3 f4 / f5); an [IS IN FRAME] window (A13 T3 f12-f15) hits a player once
    //  per window (PROJECT RULE = the phase-1 "APPEND HIT once per player per object" reading; sec-A2 §0-3 reads re-hits every evaluation, 미확인).
    //  The .atk reactions (down / bleed / push / lift) are not modelled (the phase-1 sim limit). Not drawn by the sim: SUB ANI / body effects,
    //  SHAKING, sounds (client).
    public partial class RaidSimulation
    {
        // ON SET ACTION + frame 0 of a phase-2 action (ErgonActEnter routes ids >= 1000 here)
        void ErgonP2ActEnter(int id)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;

            if (ErgonP2IsMainAct(id))
            {
                ErgonP2MainEnter(id); // 2026-12-12 stage 3 mains (RaidSimulation.ErgonP2Mains.cs)
                return;
            }

            switch (id)
            {
                case ErgonP2Rules.ActE156:
                    ErgonP2PhaseEnter(0); // moon energy 0, o:phase_timer = now, current_phase 0, moon middle picks; CHANGE AI EX Action1.lua
                    break;
                case ErgonP2Rules.ActE30:
                    ErgonP2PhaseEnter(0);
                    break;
                case ErgonP2Rules.ActE31:
                    ErgonP2PhaseEnter(1); // CHANGE AI EX Action2.lua
                    break;
                case ErgonP2Rules.ActA10:
                    break;
                case ErgonP2Rules.ActA11:
                { // T0 f0: WHICH PLAYER GET TARGET RANDOM 1 -> atk11_targetdummy 109119113 at the player; none -> MAP (rr(map_x_3, map_x_7), rr(map_y_3, map_y_7))
                    var p = ErgonRandomPlayer();
                    var at = p != null ? ErgonPx(p.Position) : new Vector2(ErRr(479, 963), ErRr(254, 394));
                    v[ErgonRules.VC] = (int)Math.Round(at.x);
                    v[ErgonRules.VD] = (int)Math.Round(at.y);
                    break;
                }
                case ErgonP2Rules.ActA12:
                    v[ErgonRules.VFacing] = s.x > ErgonP2Rules.MapCenterX ? -1 : 1; // T0 ON SET: x > mapCenterX() -> LEFT, else RIGHT
                    ErgonP2WarnBox(s.x, s.y, 700, 100, 0, 1400, 500, false); // T1 f0 BOX PARENT (0, 0) 700 x 100 TIME 1400 POST 500
                    break;
                default:
                    ErgonP2SunEnter(id); // 2026-12-12 stage 2: the sun AI attacks (RaidSimulation.ErgonP2Sun.cs)
                    break;
            }
        }

        // true = the action chained / ended inside
        bool ErgonP2ActStep(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var s = ErgonBossPx;

            if (ErgonP2IsMainAct(id))
            {
                return ErgonP2MainStep(id, d, e, pe); // 2026-12-12 stage 3 mains (RaidSimulation.ErgonP2Mains.cs)
            }

            switch (id)
            {
                case ErgonP2Rules.ActE156:
                    if (q[ErgonP2Rules.PIncoming] == 0 && e >= ErgonP2Rules.D2DWaitMs)
                    {
                        q[ErgonP2Rules.PIncoming] = 1; // T4 incoming_state = 1 -> B5 SET CUSTOM ACTION 121
                        ErgonChain(ErgonP2Rules.ActE121);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE121:
                    if (ErFrame(d, 18, e, pe))
                    {
                        q[ErgonP2Rules.PCur] = 3; // f18 current_phase 3, look left, CINEMA SCOPE START (key lock f18-f57: RaidSimulation.ErgonCinematic.cs)
                        v[ErgonRules.VFacing] = -1;
                    }

                    if (ErFrame(d, 57, e, pe))
                    {
                        q[ErgonP2Rules.PCur] = 0; // f57: current_phase 0, o:phase_timer = now -> the fight clock starts
                        q[ErgonP2Rules.PPhaseTimer] = TickIndex;
                    }

                    return false;
                case ErgonP2Rules.ActNeutralize:
                    if (e >= ErgonP2Rules.NeutralizeMs)
                    {
                        EndErgonAct(); // PROJECT RULE: the 400 ms loop ends with its 15000 ms TARGET CASTING
                        return true;
                    }

                    return false;

                // ---- A9 (sec-A2 §2-1): atk9_generator f1 (1240) / f17 (1260); T4 f14 REVERSE + 500 forward (original direction), y rr(-200, 200) ----
                case ErgonP2Rules.ActA9:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonP2Tails(s.x, s.y, 1240);
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // SET DIRECTION REVERSE
                        ErgonMoveTo(d, 14, 16, new Vector2(s.x - 500 * ErDir, s.y + ErRr(-200, 200)), 1); // OFFSET (-500, rr) in the new direction, ACCEL
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        ErgonP2Tails(s.x, s.y, 1260);
                    }

                    return false;

                // ---- A10 (sec-A2 §2-2): two stamps (atk10_generator -45 / +45) + body hits, f28 +300, f33 REVERSE, f34 breath box, f35 -> A13 ----
                case ErgonP2Rules.ActA10:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonP2WarnArc(s.x, s.y, 2000, 120, 300, 1740, 200, -45, true); // ARC RING 2000, 120 / 300 ROTATE -45 FOLLOWING TARGET
                        ErgonWarn(s.x, s.y, 300, 3380, 200, false, false, noGauge: true, noClip: true); // CIRCLE 300 TIME 3380 POST 200 NO GAUGE
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        ErgonP2WarnArc(s.x, s.y, 2000, 120, 300, 2120, 200, 45, true); // T1 ARC RING ROTATE +45 TIME 2120
                    }

                    if (ErFrame(d, 18, e, pe) || ErFrame(d, 25, e, pe))
                    {
                        ErgonSpawn(ErgonP2ObjRules.Band, s.x, s.y, ErDir, ErFrame(d, 18, e, pe) ? -45 : 45); // T4 / T5 atk10_generator ARG -45 / 45
                    }

                    if (ErFrame(d, 18, e, pe) || ErFrame(d, 19, e, pe) || ErFrame(d, 25, e, pe) || ErFrame(d, 26, e, pe))
                    {
                        ErgonP2BodyCircle(150, 180, ErgonP2ObjRules.BonusAttack10); // T21 DISTANCE < 150, ZPOS < 180, APPEND HIT (ATTACK_10)
                    }

                    if (ErFrame(d, 28, e, pe))
                    {
                        ErgonMoveTo(d, 28, 32, new Vector2(s.x + 300 * ErDir, s.y), 1); // T2 INTERP f28-32 OFFSET +300 ACCEL
                    }

                    if (ErFrame(d, 33, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // T3 SET DIRECTION REVERSE (the breath goes the other way)
                    }

                    if (ErFrame(d, 34, e, pe))
                    {
                        ErgonP2WarnBox(s.x - 50 * ErDir, s.y, 5000, 100, 0, 1300, 1100, false); // T10 BOX PARENT (-50, 0) 5000 x 100, kept on action change
                    }

                    if (ErFrame(d, 35, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActA13); // T29 SET ATTACK ACTION 13 (the f36+ triggers are dead)
                        return true;
                    }

                    return false;

                // ---- A13 (sec-A2 §2-2): f12 OFFSET -25, f12-f15 breath RECT 3000 x 100 at PARENT OFFSET 100 ----
                case ErgonP2Rules.ActA13:
                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonMoveTo(d, 12, 15, new Vector2(s.x - 25 * ErDir, s.y), 1);
                    }

                    if (e >= d.Start[12] && e < d.Start[16])
                    {
                        ErgonP2BodyRect(100, 3100, 100, -1, ErgonP2ObjRules.BonusAttack10, true); // ATTACK_10, once per player in the window
                    }

                    return false;

                // ---- A11 (sec-A2 §2-3) ----
                case ErgonP2Rules.ActA11:
                {
                    float tx = v[ErgonRules.VC], ty = v[ErgonRules.VD];

                    if (ErFrame(d, 1, e, pe))
                    {
                        if (Math.Abs(tx - s.x) > .5f)
                        {
                            v[ErgonRules.VFacing] = tx > s.x ? 1 : -1; // SET DIRECTION TO CHECKUP (the dummy)
                        }

                        ErgonMoveTo(d, 1, 6, new Vector2(tx, ty), 0); // INTERP f1-6 to the dummy, PARABOLA top 350 (height not modelled)
                    }

                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonP2WarnBox(tx, ty - 50, 2000, 100, 0, 1060, 700, false); // T2 BOX POS TARGET (0, -50) 2000 x 100 TIME 1060 POST 700
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonP2WarnBox(s.x, s.y + 100, 2000, 100, 0, 1010, 700, false); // T3 BOX PARENT (0, 100)
                    }

                    if (ErFrame(d, 12, e, pe))
                    { // T7 moonslash x3: (-50, -30) 0.7 display, (0, -50) range 170, (-50, -80) 0.7 display
                        ErgonP2Slash(-50, -30, -1, .7f);
                        ErgonP2Slash(0, -50, 170, 1f);
                        ErgonP2Slash(-50, -80, -1, .7f);
                    }

                    if (ErFrame(d, 16, e, pe))
                    { // no ARG: animation_dummy 0, attack_range 100 -> all three hit
                        ErgonP2Slash(-50, 80, 100, .7f);
                        ErgonP2Slash(0, 100, 100, 1f);
                        ErgonP2Slash(-50, 120, 100, .7f);
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        var p = ErgonRandomPlayer(); // T5 GET TARGET RANDOM 1: x < boss x -> LEFT, else RIGHT

                        if (p != null)
                        {
                            v[ErgonRules.VFacing] = ErgonPx(p.Position).x < s.x ? -1 : 1;
                        }
                    }

                    if (ErFrame(d, 23, e, pe))
                    {
                        ErgonMoveTo(d, 23, 24, new Vector2(s.x - 450 * ErDir, s.y), 0); // T8 OFFSET -450 UNIFORM
                    }

                    if (ErFrame(d, 25, e, pe))
                    {
                        for (int r = 0; r < 3; r++)
                        {
                            ErgonP2WarnBox(s.x, s.y, 2000, 100, r == 0 ? 0 : r == 1 ? 15 : -15, 1240, 300, false); // T6 BOX x3 ROTATE 0 / +15 / -15
                        }
                    }

                    if (ErFrame(d, 33, e, pe))
                    {
                        ErgonP2BottomColumn(100, 33, 1f, true);
                        ErgonP2BottomColumn(300, 80, 1.2f, false);
                        ErgonP2BottomColumn(500, 130, 1.3f, false);
                        ErgonP2BottomColumn(700, 180, 1.3f, false);
                    }

                    if (ErFrame(d, 35, e, pe))
                    {
                        ErgonP2BottomColumn(900, 230, 1.3f, false);
                    }

                    if (ErFrame(d, 36, e, pe))
                    {
                        ErgonP2BottomColumn(1100, 280, 1.3f, false);
                    }

                    if (ErFrame(d, 37, e, pe))
                    {
                        ErgonP2BottomColumn(1300, 330, 1.3f, false);
                    }

                    return false;
                }

                // ---- A12 (sec-A2 §2-4): f1 moonexpgenerator x4 from the wall, f4 / f5 kick RECT 700 x 100 ----
                case ErgonP2Rules.ActA12:
                    if (ErFrame(d, 1, e, pe))
                    {
                        float x0 = ErDir > 0 ? -34 : 1580; // c:map_x_0 - 150 (FIX RIGHT) / c:map_x_10 + 150 (LEFT)
                        int[] dy = { -100, 100, -175, 175 };

                        for (int r = 0; r < dy.Length; r++)
                        {
                            ErgonSpawn(ErgonP2ObjRules.ExpGen, x0, s.y + dy[r], ErDir, 2000, 80, 10, 750);
                        }
                    }

                    if (ErFrame(d, 4, e, pe) || ErFrame(d, 5, e, pe))
                    {
                        ErgonP2BodyRect(0, 700, 100, 180, ErgonP2ObjRules.BonusAttack12, false); // T3 IS IN RECT AREA 700 x 100, ZPOS < 180 (ATTACK_12)
                    }

                    return false;
            }

            return ErgonP2SunStep(id, d, e, pe); // 2026-12-12 stage 2 (RaidSimulation.ErgonP2Sun.cs)
        }

        // ---------------- helpers ----------------
        PlayerState ErgonRandomPlayer()
        {
            int n = ErgonAliveCount();

            if (n == 0)
            {
                return null;
            }

            int pick = (int)(NextRandom() % (uint)n);

            foreach (var p in Players)
            {
                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId && pick-- == 0)
                {
                    return p;
                }
            }

            return null;
        }

        // boss-body APPEND HIT: DISTANCE < r (engine distance), ZPOS < zMax
        void ErgonP2BodyCircle(float r, float zMax, float bonus)
        {
            var s = ErgonBossPx;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= zMax)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - s.x, q.y - s.y) < r)
                {
                    DragonHit(p, bonus, "ErgonP2Body", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        // boss-body APPEND HIT: IS IN RECT AREA x in [x0, x1] forward, |dy| <= h / 2 (map px), ZPOS < zMax (zMax < 0 = no z test);
        //  once = one hit per player for the whole action (ErgonAiVar VA mask)
        void ErgonP2BodyRect(float x0, float x1, float h, float zMax, float bonus, bool once)
        {
            var s = ErgonBossPx;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || zMax >= 0 && ErgonPz(p) >= zMax)
                {
                    continue;
                }

                int bit = 1 << (p.Id & 31);

                if (once && (ErgonAiVar[ErgonRules.VA] & bit) != 0)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                float fx = (q.x - s.x) * ErDir, dy = q.y - s.y;

                if (fx >= x0 && fx <= x1 && Math.Abs(dy) <= h * .5f)
                {
                    if (once)
                    {
                        ErgonAiVar[ErgonRules.VA] |= bit;
                    }

                    DragonHit(p, bonus, "ErgonP2Body", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        // atk9_generator 109119125 -> six atk9_tailattack 109119132 (o:time, outer, inner, rotate, ani_scale, create_count)
        void ErgonP2Tails(float x, float y, float time)
        {
            float[,] t =
            {
                { 1500, 1000, 20, 1.7f, 4 }, { 1000, 600, 40, 1.3f, 3 }, { 600, 300, 60, .9f, 2 },
                { 1500, 1000, -110, 1.7f, 4 }, { 1000, 600, -130, 1.3f, 3 }, { 600, 300, -150, .9f, 2 }
            };

            for (int i = 0; i < 6; i++)
            {
                ErgonSpawn(ErgonP2ObjRules.Tail, x, y, ErDir, time, t[i, 0], t[i, 1], t[i, 2], t[i, 3], t[i, 4]);
            }
        }

        // moonslash 109119138 at POS (ox, oy) USE MY DIRECTION; range < 0 = animation_dummy 1 (no hit)
        void ErgonP2Slash(float ox, float oy, float range, float scale)
        {
            var at = ErRel(ox, oy);
            ErgonSpawn(ErgonP2ObjRules.Slash, at.x, at.y, ErDir, range, scale);
        }

        // moonbottomexp 109119184 x3 at forward x: middle y rr(-15, 15), the outer two at +-off (x 100: +-33 fixed, else rr(-15, 15) +- off)
        void ErgonP2BottomColumn(float fx, float off, float scale, bool fixedOuter)
        {
            var s = ErgonBossPx;
            float x = s.x + fx * ErDir;
            ErgonP2BottomExp(x, s.y + ErRr(-15, 15), scale);
            ErgonP2BottomExp(x, s.y + (fixedOuter ? 0 : ErRr(-15, 15)) - off, scale);
            ErgonP2BottomExp(x, s.y + (fixedOuter ? 0 : ErRr(-15, 15)) + off, scale);
        }

        void ErgonP2BottomExp(float x, float y, float scale)
        {
            // Basic ON SET map-out test: x < map_x_0 - 200, x > map_x_10 + 200, y < map_y_0 - 70, y > map_y_10 + 70 -> DESTROY
            if (x < -84 || x > 1630 || y < 79 || y > 569)
            {
                return;
            }

            ErgonSpawn(ErgonP2ObjRules.BottomExp, x, y, ErDir, scale);
        }

        // SIMPLE WARNING BOX: anchor (x, y) map px, w forward along the boss direction (+ rot deg), h across, TIME / POST ms
        void ErgonP2WarnBox(float x, float y, float w, float h, float rot, float time, float post, bool actionBound)
        {
            int i = ErgonSpawn(ErgonP2ObjRules.WarnBox, x, y, ErDir, w, h, rot, time, post);

            if (i >= 0 && actionBound)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Flags] = ErgonObjRules.FlagActionBound;
            }
        }

        // SIMPLE WARNING ARC RING SIZE outer, angle / inner, ROTATE rot (follow = FOLLOWING TARGET on the boss; removed with the action)
        void ErgonP2WarnArc(float x, float y, float outer, float angle, float inner, float time, float post, float rot, bool follow)
        {
            int i = ErgonSpawn(ErgonP2ObjRules.WarnArc, x, y, ErDir, outer, angle, inner, time, post, rot);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Flags] = ErgonObjRules.FlagActionBound | (follow ? ErgonObjRules.FlagFollowBoss : 0);
            }
        }
    }
}
