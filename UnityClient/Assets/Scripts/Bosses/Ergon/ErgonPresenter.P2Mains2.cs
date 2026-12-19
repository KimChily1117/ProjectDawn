using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 은자 에르곤 극 2페이즈 stage 4 -- the moon main 1 / sun main 0 / sun main 1 / punishment objects (RaidSimulation.ErgonP2Mains2.cs
        //  kinds 63-78) on the stage-3 presenter slots (DrawErgonWarningP2Main / DrawErgonCoverP2Main chain here; map space through ErScreen /
        //  A.ScreenAt, no allocation per frame). Clips: Tools/ImportErgonP2Art.py (BASE ANIs) + Tools/ImportErgonLayers.py --group p2 (the act
        //  stacks, P2_MOTION / P2_ANI). Warnings (p2/dump/objects-annotated.txt):
        //   - atk1_targeting: two chase circles, then two delayed annuli on the moon mark only.
        //   - atk_27_targetdummy Basic: SIMPLE WARNING RING SIZE 1500 / 800 TIME 4160 POST 200 FOA_YELLOW (tone 4: the project's yellow tint)
        //   - atk_27_breath_des Basic: BOX 3000 x 125 TIME 4500 POST 200 FOA_YELLOW (the row follows the player's y until 2000)
        //   - atk28_tornado: CIRCLE 280 YELLOW, NO GAUGE (loop action only)
        //   - atk_27_attackfox_0 / E100 / E147 boxes and the E96 / E103 arc are the WarnBox / WarnArc rows (ErgonPresenter.P2.cs).
        //  Covers: the atk1 moon balls (z 80 = [floating height]), the mark (atk1_targeting Basic, the stamps are MainFx rows), the moon-phase sun
        //  foxes, the atk1 aura (stage 3's SunAura kind, own clips by P2 = 1), the sun balls (Loop0..3 scale 1 / 1.2 / 2 / 2.5, z 150), the attack
        //  foxes, the tail-exp rings (ArcRing booms), the atk28 sun sphere (z 200, scale 1.5 - 0.05 per absorb), the tornadoes, the atk28 moon
        //  foxes + moon aura, and the [CREATE ANIMATION OBJECT]s (ErgonP2Main2Fx, MainFx P0 >= 100).
        //  Not drawn (미확인 / not imported): giantscratch's attack .anis (the scratch rows), drop_object's SPLINE throw.
        internal sealed partial class ErgonPresenter
        {
            static readonly float[] ErSunBallScale = { 1f, 1f, 1.2f, 2f, 2.5f, 2.5f, 2.5f, 2.5f };

            static float ErP2MainStateMs(RaidSimulation sim, int i) =>
                (sim.TickIndex - sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2]) * 1000f / 60f;

            static int ErCur(RaidSimulation sim, int i) => sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];

            bool DrawErgonWarningP2Main2(RaidSimulation sim, int i, int k, Vector2 at, float age)
            {
                switch (k)
                {
                    case ErgonP2ObjRules.M1Ball:
                    {
                        int state = ErCur(sim, i);
                        if (state == ErgonP2ObjRules.M1Start || state == ErgonP2ObjRules.M1Loop || state == ErgonP2ObjRules.M1Split)
                            A.DrawSimpleWarningCircle(at, 100, age, 90f, .2f, 1, true);
                        return true;
                    }
                    case ErgonP2ObjRules.M1Mark:
                    {
                        // atk1_targeting MoonChase / SunChase. Anchor follows the simulation row,
                        // including its stop at 1920 ms. Use the simulation radius for the
                        // initial burst; the two later annuli retain their own inner edges.
                        bool sun = sim.ErgonObjP(i, 1) >= 1;
                        int tone = sun ? 4 : 1;
                        const float follow = ErgonP2ObjRules.MarkFollowMs * .001f, impact = ErgonP2ObjRules.MarkExpMs * .001f;
                        A.DrawSimpleWarningCircleAlpha(at, 2f * ErgonP2ObjRules.MarkR, age, impact, .08f, tone, .55f, (sun ? 120f : 125f) / 255f);
                        if (age < follow)
                            A.DrawSimpleWarningCircle(at, 392, age, follow, 0f, tone, true);
                        else if (!sun)
                        {
                            A.DrawSimpleWarningRing(at, 900, 600, age - follow, 1.96f, .2f, 0);
                            A.DrawSimpleWarningRing(at, 1700, 1300, age - follow, 2.96f, .2f, 0);
                        }
                        return true;
                    }
                    case ErgonP2ObjRules.TargetDummy:
                        // Basic has two rings. Both share the 800 inner edge. Only the extra 1125 edge dies on StopFollowing.
                        A.DrawSimpleWarningRing(at, 1500, 800, age, ErgonP2ObjRules.DummyCheckMs / 1000f, .2f, 4);
                        if (sim.ErgonObjMs(i) < ErgonP2ObjRules.DummyFollowMs)
                            A.DrawSimpleWarningCircle(at, 1125, age, ErgonP2ObjRules.DummyCheckMs / 1000f, .2f, 4, true);
                        return true;
                    case ErgonP2ObjRules.BreathDes:
                    {
                        int dir = sim.ErgonObjDir(i);
                        ErgonBoxTone(at, 3000 * dir, 0, 3000, 125, age, 4.5f, .2f, 4);
                        if (sim.ErgonObjMs(i) < ErgonP2ObjRules.DesFollowMs)
                            ErgonBoxTone(at, 3000 * dir, 0, 3000, 50, age, 4.5f, .2f, 4, true);
                        return true;
                    }
                    // Start creates these ground guides with DESTROY WHEN PARENT DIE.
                    case ErgonP2ObjRules.SunBall0:
                    case ErgonP2ObjRules.SunSphere1:
                        A.DrawSimpleWarningCircle(at, k == ErgonP2ObjRules.SunBall0 ? 100 : 200, age, 999.999f, .2f, 4, true);
                        return true;
                    case ErgonP2ObjRules.Tornado:
                        if (ErCur(sim, i) == 2)
                        {
                            A.DrawSimpleWarningCircle(at, 280, ErP2MainStateMs(sim, i) * .001f, 50f, 0f, 4, true);
                        }

                        return true;
                }

                return true;
            }

            // ErgonBox with a tone (the stage-1 helper draws FOA_RED only)
            void ErgonBoxTone(Vector2 at, float sx, float sy, float len, float wide, float age, float time, float post, int tone, bool noGauge = false)
            {
                var c = at + new Vector2(sx * .5f, sy * .5f);
                float deg = Mathf.Atan2(sy, sx) * Mathf.Rad2Deg;
                var keep = GUI.matrix;
                RotateLocal(deg, c);
                A.DrawSimpleWarningBox(c, len, wide, age, time, post, tone, noGauge);
                GUI.matrix = keep;
            }

            void DrawErgonP2Main2Fx(int c, float t, float x, float y, float z, float scale, int dir)
            {
                if (c < 0 || c >= ErgonP2Main2Fx.Clip.Length)
                {
                    return;
                }

                var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), z);
                A.DrawEffect(ErgonP2Main2Fx.Clip[c], t, p, scale, dir, Color.white, ErgonP2Main2Fx.Loop[c]);
            }

            bool DrawErgonCoverP2Main2(RaidSimulation sim, int i, int k, float ms, float x, float y, int dir)
            {
                float P(int n) => sim.ErgonObjP(i, n);
                float t = ms / 1000f;

                switch (k)
                {
                    case ErgonP2ObjRules.M1Ball:
                    {
                        int st = ErCur(sim, i);
                        float sms = (sim.TickIndex - sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux]) * 1000f / 60f;
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), ErgonP2ObjRules.M1Float);

                        switch (st)
                        {
                            case ErgonP2ObjRules.M1Start:
                                A.DrawEffect("ergon2_m1ball_start", sms / 1000f, p, 1f, dir, Color.white, false);
                                break;
                            case ErgonP2ObjRules.M1Loop:
                            case ErgonP2ObjRules.M1EndWait:
                                A.DrawEffect("ergon2_m1ball_loop", sms / 1000f, p, 1f, dir, Color.white, true);
                                break;
                            case ErgonP2ObjRules.M1Split:
                                A.DrawEffect("ergon2_m1ball_split", sms / 1000f, p, 1f, dir, Color.white, true);
                                break;
                            default:
                                A.DrawEffect("ergon2_m1ball_exp", sms / 1000f, p, 1f, dir, Color.white, false);
                                break;
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.M1Mark:
                        if (ms < ErgonP2ObjRules.MarkExpMs)
                        {
                            A.DrawEffect("ergon2_m1mark", t, ErScreen(x, y), 1f, 1, Color.white, true);
                        }
                        else if (P(1) < 1 && ms < ErgonP2ObjRules.MarkExpMs + 1600)
                        {
                            // MoonExp AREA GENERATOR (NORMAL PATH MoonBoom_Back / BOTTOM PATH MoonBoom_00) at 500 (300-450) and 1500 (650-850)
                            float e = ms - ErgonP2ObjRules.MarkExpMs;

                            if (e >= 500)
                            {
                                ErgonP2Booms(x, y, (300 + 450) * .25f, 0, 360, 8, .9f, (e - 500) / 1000f, dir);
                            }

                            if (e >= 1500)
                            {
                                ErgonP2Booms(x, y, (650 + 850) * .25f, 0, 360, 14, .9f, (e - 1500) / 1000f, dir);
                            }
                        }

                        return true;
                    case ErgonP2ObjRules.M1SunFox:
                        if (ms < ErgonP2ObjRules.M1FoxIncomingMs)
                        {
                            A.DrawEffect("ergon2_m1sunfox_incoming", t, ErScreen(x, y), 1f, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_m1sunfox_dash", (ms - ErgonP2ObjRules.M1FoxIncomingMs) / 1000f, ErScreen(x, y), 1f, dir, Color.white, true);
                        }

                        return true;
                    case ErgonP2ObjRules.SunBall0:
                    {
                        int st = ErCur(sim, i);
                        float sms = ErP2MainStateMs(sim, i);
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), ErgonP2ObjRules.SbFloat);
                        float sc = ErSunBallScale[Mathf.Clamp(st, 0, ErSunBallScale.Length - 1)];

                        if (st == ErgonP2ObjRules.SbStart)
                        {
                            A.DrawEffect("ergon2_sunball_start", sms / 1000f, p, 1f, dir, Color.white, false);
                        }
                        else if (st == ErgonP2ObjRules.SbEnd)
                        {
                            A.DrawEffect("ergon2_sunball_end", sms / 1000f, p, sc, dir, Color.white, false);
                        }
                        else
                        {
                            // Exp: z +200 ACCEL 1000 then -100 REVERSE 300 (PROJECT RULE: t^2 / linear), the loop clip until the explosion row
                            float z = st == ErgonP2ObjRules.SbExp ? (sms < 1000 ? 200f * (sms / 1000f) * (sms / 1000f) : 200f - 100f * Mathf.Clamp01((sms - 1000) / 300f)) : 0f;
                            A.DrawEffect("ergon2_sunball_loop", sms / 1000f, A.ScreenAt(RaidSimulation.ErgonAt(x, y), ErgonP2ObjRules.SbFloat + z), sc, dir,
                                Color.white, true);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.AtkFox:
                    {
                        var p = ErScreen(x, y);
                        int face = dir;

                        if (ms < ErgonP2ObjRules.FoxLoopMs)
                        {
                            A.DrawEffect("ergon2_atkfox_incoming", t, p, 1f, face, Color.white, false);
                        }
                        else if (ms < ErgonP2ObjRules.FoxLoopMs + ErgonP2ObjRules.FoxEndMs)
                        {
                            A.DrawEffect("ergon2_atkfox_attack", (ms - ErgonP2ObjRules.FoxLoopMs) / 1000f, p, 1f, face, Color.white, false);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.TailExp:
                    {
                        // atk_27_tailexpgenerator: ArcRing (SunBoom_Front / SunBoom_Bottom) bands 325-1200 at the E97 angle, 160 degrees, 0..500 ms
                        float ang = P(0), span = P(1) > 0 ? P(1) : 160;

                        for (int b = 0; b < 4; b++)
                        {
                            float start = 125 * b;

                            if (ms >= start)
                            {
                                float r = (325 + (1200 - 325) * (b + .5f) / 4f) * .5f;
                                ErgonP2Booms(x, y, r, ang, span, 4 + 2 * b, 1f, (ms - start) / 1000f, dir);
                            }
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.SunSphere1:
                    {
                        int st = ErCur(sim, i);
                        float sms = ErP2MainStateMs(sim, i);
                        float sc = Mathf.Max(.1f, 1.5f - .05f * sim.ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt]);
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), ErgonP2ObjRules.S1Float);

                        if (st == 0)
                        {
                            A.DrawEffect("ergon2_s1ball_start", t, p, sc, dir, Color.white, false);
                        }
                        else if (st == 3)
                        {
                            A.DrawEffect("ergon2_s1ball_end", sms / 1000f, p, sc, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_s1ball_loop", sms / 1000f, p, sc, dir, Color.white, true);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.Tornado:
                    {
                        int st = ErCur(sim, i);
                        float sms = ErP2MainStateMs(sim, i);
                        var p = ErScreen(x, y);

                        if (st == 1)
                        {
                            A.DrawEffect("ergon2_tornado_start", sms / 1000f, p, 1f, dir, Color.white, false);
                        }
                        else if (st == 2)
                        {
                            A.DrawEffect("ergon2_tornado_loop", sms / 1000f, p, 1f, dir, Color.white, true);
                        }
                        else if (st == 3)
                        {
                            A.DrawEffect("ergon2_tornado_end", sms / 1000f, p, 1f, dir, Color.white, false);
                        }

                        return true;
                    }
                    case ErgonP2ObjRules.MoonFox28:
                        if (ms < ErgonP2ObjRules.MoonFox28IncomingMs)
                        {
                            A.DrawEffect("ergon2_moonfox28_incoming", t, ErScreen(x, y), 1f, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon2_moonfox28_dash", (ms - ErgonP2ObjRules.MoonFox28IncomingMs) / 1000f, ErScreen(x, y), 1f, dir, Color.white, true);
                        }

                        return true;
                    case ErgonP2ObjRules.MoonAura28:
                    {
                        int st = ErCur(sim, i);
                        float sms = ErP2MainStateMs(sim, i);
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y + 1), 30);

                        if (st == 2)
                        {
                            A.DrawEffect("ergon2_moonaura_start", sms / 1000f, p, 1f, 1, Color.white, false);
                        }
                        else if (st == 3)
                        {
                            A.DrawEffect("ergon2_moonaura_loop", sms / 1000f, p, 1f, 1, Color.white, true);
                        }

                        return true;
                    }
                }

                if (k == ErgonP2ObjRules.Scratch)
                { // FAILSCREEN-SPEC 6-2 / 6-4: CHECK TIME EX 1 + o:time -> Left (A1 0 0, A2 0 -100, A3 0 +100) / Top (B1 200, B2 300, B3 100,
                    //  B4 400; POS TARGET x by MY DIRECTION), COVER 100, destroyed 600 ms later (the pictures with it)
                    float st = ms - 1f - P(1);

                    if (st >= 0f && st < ErgonP2ObjRules.ScratchShowMs)
                    {
                        if ((int)P(0) == 1)
                        {
                            DrawErgonScratch("b1", st, x + 200 * dir, y, dir);
                            DrawErgonScratch("b2", st, x + 300 * dir, y, dir);
                            DrawErgonScratch("b3", st, x + 100 * dir, y, dir);
                            DrawErgonScratch("b4", st, x + 400 * dir, y, dir);
                        }
                        else
                        {
                            DrawErgonScratch("a1", st, x, y, dir);
                            DrawErgonScratch("a2", st, x, y - 100, dir);
                            DrawErgonScratch("a3", st, x, y + 100, dir);
                        }
                    }
                }

                return true; // TargetDummy / BreathDes / FailGrab / Grab: warning or logic only
            }

            void DrawErgonScratch(string n, float ms, float x, float y, int dir)
            {
                A.DrawEffect("ergon2_giantscratch_" + n, ms / 1000f, A.ScreenAt(RaidSimulation.ErgonAt(x, y), 0f), 1f, dir, Color.white, false);
            }

            // ---------------- the energy-punishment black screen (p2s4/FAILSCREEN-SPEC.md; reference video 11:20-11:22) ----------------
            //  linear in 200 ms, 255 for 3000 ms, 255 -> 0 in 100 ms, then gone; every client, the owner's map) + CHANGE LAYER COVER 3 (the boss
            //  body over the black) until E154 ON SET CHANGE LAYER NORMAL. Over it, in this order: the body (level 3), HermitErgonBig_BodyFront
            //  (4), GiantScratch / TheEndOfTheTimeCover_74 (100), MoonSphereExp_14 (101) -- all MainFx / Scratch rows drawn by the cover loop
            //  after this. The NORMAL / BOTTOM layers (players, floor, other objects) are under the black; the HUD stays over it.
            //  PROJECT RULE (미확인 in the engine): the flash level is below 3 (the video shows the silhouette and the slashes over the black);
            //  the black is a solid fill of FlashScreen.ani's MonoLayer.img colour (the .ani is not in this cache; its 4-frame alpha curve is
            //  the engine's TIME VALUE override, 3-1). Not built: SHAKING 5 / 7 600 of the scratches (no Ergon screen shake yet).
            Vector2 ergonFailBodyAt;
            int ergonFailBodyFrame = -1;

            static bool ErIsFailCover(int act) => act == ErgonP2Rules.ActE33 || act == ErgonP2Rules.ActE34;

            // 0..1 black, -1 = no flash
            static float ErgonFailFlash(RaidSimulation sim, float ex)
            {
                int act = sim.ErgonAction;
                float t;

                if (ErIsFailCover(act))
                {
                    t = sim.ErgonActionSeconds + ex;
                }
                else if (act == ErgonP2Rules.ActE154) // only E33 / E34 f20 enter E154
                {
                    t = ErgonRules.Get(ErgonP2Rules.ActE33).Start[20] / 1000f + sim.ErgonActionSeconds + ex;
                }
                else
                {
                    return -1f;
                }

                if (t < .2f)
                {
                    return Mathf.Clamp01(t / .2f);
                }

                if (t < 3.2f)
                {
                    return 1f;
                }

                return t < 3.3f ? 1f - (t - 3.2f) / .1f : -1f;
            }

            // CoverEffects: while the black is up, only the COVER-layer rows are drawn over it (HermitErgonBig_BodyFront, TheEndOfTheTimeCover_74,
            //  MoonSphereExp_14, GiantScratch); the rest (NORMAL layer) are under the black, i.e. not visible
            bool ErgonFailHides(RaidSimulation sim, int i, int k, float ex)
            {
                if (ErgonFailFlash(sim, ex) < 1f)
                {
                    return false;
                }

                if (k == ErgonP2ObjRules.Scratch)
                {
                    return false;
                }

                if (k == ErgonP2ObjRules.MainFx)
                {
                    int c = (int)sim.ErgonObjP(i, 0) - 100;
                    return c != ErgonP2Main2Fx.HermitBig && c != ErgonP2Main2Fx.EndOfTime && c != ErgonP2Main2Fx.MoonSphereExp14;
                }

                return true;
            }

            // MainBody: E33 / E34 draw the body in the cover pass instead
            bool ErgonFailBodyDeferred(RaidSimulation sim, Vector2 at)
            {
                if (!ErIsFailCover(sim.ErgonAction))
                {
                    return false;
                }

                ergonFailBodyAt = at;
                ergonFailBodyFrame = Time.frameCount;
                return true;
            }

            // E96 / E103 keep Mark_01 on the chosen player. The act switches after
            // 2240 ms, but the mark is only removed at the strike's frame 3.
            void DrawSunArcTarget(RaidSimulation sim, float ex)
            {
                if (!sim.ErgonPhase2) return;
                int act = sim.ErgonAction;
                bool strike = act == ErgonP2Rules.ActE97 || act == ErgonP2Rules.ActE104;
                if (!strike && act != ErgonP2Rules.ActE96 && act != ErgonP2Rules.ActE103) return;

                float seconds = sim.ErgonActionSeconds + ex;
                if (strike && seconds * 1000f >= ErgonRules.Get(act).Start[3]) return;

                int targetId = sim.ErgonP2Var[ErgonP2Rules.PSun0Target] - 1;
                foreach (var player in sim.Players)
                {
                    if (player.Id != targetId || player.Departed || player.Hp <= 0) continue;
                    var at = RaidSimulation.ErgonPx(player.Position);
                    A.DrawEffect("ergon2_mark_01", seconds + (strike ? 2.24f : 0f), ErScreen(at.x, at.y - 1f),
                        1f, sim.ErgonFacing, Color.white, true);
                    break;
                }
            }

            // CoverEffects, before the object rows
            void DrawErgonFailScreen(RaidSimulation sim, float ex)
            {
                DrawSunArcTarget(sim, ex);
                float k = ErgonFailFlash(sim, ex);

                if (k > 0f)
                {
                    Fill(new Rect(-20000f, -20000f, 40000f, 40000f), new Color(0f, 0f, 0f, k)); // under the world camera matrix: the whole view
                }

                if (ErIsFailCover(sim.ErgonAction) && ergonFailBodyFrame == Time.frameCount)
                {
                    int act = sim.ErgonAction;
                    string clip = ErgonClip(act), full = clip + "_full";
                    float t = sim.ErgonActionSeconds + ex;

                    if (!(A.fx.ContainsKey(full) && A.DrawEffect(full, t, ergonFailBodyAt, A.NfK(full), sim.ErgonFacing, Color.white, false)))
                    {
                        A.DrawEffect(clip, t, ergonFailBodyAt, 1f, sim.ErgonFacing, Color.white, false);
                    }
                }
            }

            // ---------------- the camera objects (p2s4/CAMZOOM-SPEC.md; all linear, z >= 0.7; the room camera applies focus + zoom) ----------------
            //  - A26 atk_0_camera: as A0 (zoom 1.0, start 200 ms), destroyed at A27 f25 -> restore 500 ms.
            //  - atk1_camera (A1 f6 ARG 15 1000): at the boss (= the map centre after A1's parabola), start 200 ms, [CAMERA ZOOM] 1.5 / 1000 ms
            //    from its creation; E135 ON SET ZoomOut 1.0 / 200 ms, DESTROY 3000 ms later -> restore 500 ms; the cleaner destroys it too.
            //  - failmanagecamera (E33 / E34 f0): at the boss, start 1500 ms (zoom 1.0), then CameraOn TELEPORT (mapCenterX(), map_y_0);
            //    destroyed at E154 f1 -> restore 1000 ms.
            //  - mapchangecamera (proc T26 when the map was entered by the dungeon-to-dungeon render effect -- PROJECT RULE: true for the
            //    phase 1 -> 2 shift, the only way into these maps here): init_zoom 0.8 at MAP (720, 370), start 50 ms; drawn here only inside
            //    E121 (its life before E121 depends on when proc T26 runs: 미확인 in this sim), destroyed at E121 f57 -> restore 1000 ms. With it
            //    present the incomingcamera (1.3) is not created (E121 f2 B10).
            bool ErgonMain2Camera(RaidSimulation sim, out Vector2 focus, out float weight, out float zoom)
            {
                var centre = new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY);
                focus = centre;
                weight = 0f;
                zoom = 1f;
                int act = sim.ErgonAction;
                float x = A.PresentationExtrapolation(), s = sim.ErgonActionSeconds + x;
                var q = sim.ErgonP2Var;

                switch (act)
                {
                    case ErgonP2Rules.ActA26:
                        weight = Mathf.Clamp01(s / .2f);
                        return true;
                    case ErgonP2Rules.ActA27:
                    {
                        float end = ErgonRules.Get(ErgonP2Rules.ActA27).Start[25] / 1000f;
                        weight = s < end ? 1f : 1f - Mathf.Clamp01((s - end) / .5f);
                        return weight > 0f;
                    }
                    case ErgonP2Rules.ActE33:
                    case ErgonP2Rules.ActE34:
                        weight = Mathf.Clamp01(s / 1.5f);
                        focus = s < 1.5f ? centre : new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapY[0]);
                        return true;
                    case ErgonP2Rules.ActE154:
                        focus = new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapY[0]);
                        weight = s < 3.55f ? 1f : 1f - Mathf.Clamp01((s - 3.55f) / 1f);
                        return weight > 0f;
                    // E121 and the following release are handled together in CameraOverride.
                }

                int cam = q[ErgonP2Rules.PCamAct];

                if (cam == 0 || q[ErgonP2Rules.PCamTick] <= 0)
                {
                    return false;
                }

                float tc = (sim.TickIndex - q[ErgonP2Rules.PCamTick]) / 60f + x;

                switch (cam)
                {
                    case 1: // ZoomIn
                        weight = Mathf.Clamp01(tc / .2f);
                        zoom = 1f + .5f * Mathf.Clamp01(tc / 1f);
                        return true;
                    case 2: // ZoomOut, DESTROY at 3000
                        zoom = Mathf.Lerp(1.5f, 1f, Mathf.Clamp01(tc / .2f));
                        weight = tc < 3f ? 1f : 1f - Mathf.Clamp01((tc - 3f) / .5f);
                        return weight > 0f;
                    case 3: // destroyed by the cleaner
                        zoom = 1.5f;
                        weight = 1f - Mathf.Clamp01(tc / .5f);
                        return weight > 0f;
                }

                return false;
            }

            // the atk1 aura (stage 3's SunAura kind, P1 = its life, P2 = 1): its own atk1_aura clips + sunaura_bottom (atk1_aura AuraStart creates
            //  it; atk28_aura creates no moonaura_bottom -- that one belongs to the giant-phase aura object, not built)
            internal static bool ErIsAtk1Aura(RaidSimulation sim, int i) => sim.ErgonObjP(i, 2) >= 1;
        }
    }
}
