using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 22 (Research/BAKAL-SKASA-IMPL-20261120.md "22라운드 (히스마 RoarCenter)"), client side of RaidSimulation.HismarRoarCenter.cs:
    //  광룡 히스마's RoarCenter (광룡의 외침), the second arena map 100007457 and the Bakal path gate. Art: Tools/ImportHismarRoarCenter.py ->
    //  Resources/BakalDragons/roarcenter.json (bodies hm_rc_*, effects hm_rc_* / bk_gate_*), BakalRaidMaps/100007457_wide.png
    //  (Tools/ComposeBakalRoute.py), BossPatternGauge parts 3009 (Monsterface.img 2009) / 2018 (BossPatternGauge.img 18); sounds:
    //  Tools/ImportBakalDragonAudio.py cues rc_*. Reads only fields DawnRaidTransport copies. No LINQ / no allocation in the draw paths.
    //  * the viewed room's original map: room 4 = HismarBossMap, room 5 (HismarSideRoom) = the other one -> backdrop 100007456_wide /
    //    100007457_wide; the boss and its own layers are drawn only in the boss's map (players / zones / events / objects already filter by
    //    room id).
    //  * the gate: bakal_pathgate.obj actions at the map's [pathgate pos] (456 right (1564, 313), 457 left (0, 339)): GreenClose.act while the
    //    cell's gate is disabled, GreenOpen.act once RoarCenterStart sets GREEN + GATE ENABLE ON, RedClose.act after RED + DUNGEON MODE.
    //  * RoarCenter: Ready / Move / Start / Loop / End / Fly / Land body clips (Rotate = hm_turn); BerserkReadyEffect (proc ME 10, FADE IN 1000,
    //    deleted at Start frame 8); Move frame 0 SIMPLE WARNING 700 (TIME 860, POST 100, GAUGE ALPHA 70) + WarningCircleThin1000_00, frame 4
    //    MoveBack bottom / dust; Loop RoarCenterLoop_00 (FADE IN 300, deleted 770 ms after count 26), RoarCenterEffectLite_22 at z 250 on
    //    frame 0 and every 770 ms check, RoarCenterCover_00 at count 26 (ONLY THIS MAP); Fly z (f3..6 ACCEL 900, f7..10 to 1200, f11..14 ZPOS
    //    ZERO); Land SUB ANI RoarCenterLand_Shadow (start 1), frame 0 IncommingtStartBack_11 / Behind_02 at MAP 400 / 1000 (y 51 / 62, z 60)
    //    and the SIMPLE WARNING BOX (750, 500) ROTATE 90, 350 x 700, TIME 2000, POST 100, GAUGE ALPHA 15, frame 14 WideExplosionDown front /
    //    back / bottom (round-21 hm_g_we_d*); the kill drop stones (warning 200 / 1000 ms, DropStone_5/6/7 falling from z 600, Stone_00).
    //  * HUD: proc ADD PATTERN UI hismarShoutReady ("광룡의 외침 준비", count / 27 %, BossPatternGauge.img 18, GAUGE COLOR CUSTOM 0 255 240 ->
    //    124 255 179 drawn as a blend by the fill); RoarCenterLoop TARGET CASTING 20000 ms ("광룡의 외침", Monsterface.img 2009, MAINTAIN MOVE MAP:
    //    shown in both maps); NOTICE "이곳이 너희의 무덤이 되리라!" (rotating branch), 주베닐 dialogs (Ready frame 3 / Loop 12 s).
    //  READINGS (미확인, labelled): the pattern UI and casting gauge share the [TARGET CASTING] screen slot (the engine's pattern UI position was
    //  not found); RoarCenterCover is drawn at the view centre (SCREEN MODE MAIN LAYER anchor unknown); Land frame 14's "POS TARGET 0" layers
    //  at the boss; the Move z PARABOLA (offset 80) and Land's MIDDLEBACK layer change are not drawn; the casting gauge keeps the bar's grey
    //  fill (no [COLOR] in the act).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            int rcShakeKey = -1, rcStoneTickSeen = -1;
            long rcShakeDone;
            int rcNoticeTick = -1, rcDlgReadyTick = -1, rcDlgLoopTick = -1, rcLoopTick = -1, rcMoveTick = -1;
            bool rcRoaring;
            AudioSource rcRoarSrc;
            const float RcGauge70 = 70f / 255f, RcGauge15 = 15f / 255f;

            bool HismarRcRoom => A.sim != null && A.sim.InDragonBossRoom && A.sim.BakalDragon == DragonRules.Hismar;
            int HismarViewedMap => HismarRcRoom ? A.sim.HismarMapOfRoom(A.ViewedRoom) : 0;

            // backdrop of the dragon boss room (round 22: Hismar's second arena when the viewed room is that map)
            internal string DragonBossMapKey() => SpzMainMapKey() != null
                ? SpzMainMapKey() // 2026-12-09 restore round 8: the viewed side map of Spirazzi (100007447..455)
                : SkasaMazeMapKey() != null
                ? SkasaMazeMapKey() // 2026-12-09 restore round 7: the viewed side map of Skasa's maze (100007439 / 100007441)
                : HismarRcRoom && A.sim.HismarPhaseMap
                ? FloorKeys.HismarPhaseWide // 2026-12-09 restore round 6: both 456 and 457 name 100007458 as [phase shift map] phase 1
                : HismarRcRoom && HismarViewedMap == 1
                ? "100007457_wide"
                : DragonWideMaps[Mathf.Clamp(A.sim.BakalDragon, 0, 2)];

            bool HismarRcBossHidden() => HismarRcRoom && A.ViewedRoom != RaidSimulation.BossRoom;

            Vector2 RcMap(int map, float x, float y) => A.ScreenPoint(DragonRules.World(HismarRcRules.MapGeo(map), x, y));

            float RcAge(int tick) => (A.PresentationVisualTick - tick) / 60f;

            void RcTrack()
            {
                if (!HismarRcRoom)
                {
                    return;
                }

                if (A.sim.DragonAction != RaidSimulation.DragonActRoarCenter)
                {
                    return;
                }

                int sub = A.sim.DragonSub;

                if (sub == HismarRcRules.SubRotate && rcNoticeTick != A.sim.DragonActionTick)
                {
                    rcNoticeTick = A.sim.DragonActionTick;           // ME 0 NOTICE (rotating branch)
                }

                if (sub == HismarRcRules.SubReady && rcDlgReadyTick < A.sim.DragonSubTick)
                {
                    rcDlgReadyTick = A.sim.DragonSubTick;              // frame 3 dialog (420 ms)
                }

                if (sub == HismarRcRules.SubMove)
                {
                    rcMoveTick = A.sim.DragonSubTick;
                }

                if (sub == HismarRcRules.SubLoop && rcLoopTick != A.sim.DragonSubTick)
                {
                    rcLoopTick = A.sim.DragonSubTick;
                    rcDlgLoopTick = A.sim.DragonSubTick;
                }
            }

            // Fly: the boss's z (map px up) and x drift come from the sim (x); z per Fly.act INTERPOLATION MOVE TARGETs
            float RcFlyZ(float ms)
            {
                if (ms < 420f)
                {
                    return 0f;
                }

                if (ms < 980f)
                {
                    float u = (ms - 420f) / 560f;
                    return 900f * (2f * u - u * u);
                }

                if (ms < 1540f)
                {
                    float u = (ms - 980f) / 560f;
                    return 900f + 300f * (2f * u - u * u);
                }

                if (ms < 2100f)
                {
                    float u = (ms - 1540f) / 560f;
                    return 1200f * (1f - (2f * u - u * u));
                }

                return 0f;
            }

            // ================= body (DrawHismarBody hook; true when it drew Hismar) =================
            bool DrawHismarRoarCenterBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a != RaidSimulation.DragonActRoarCenter)
                {
                    return false;
                }

                RcTrack();
                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge;
                string body = sub == HismarRcRules.SubReady ? "hm_rc_ready" : sub == HismarRcRules.SubRotate ? "hm_turn" : sub == HismarRcRules.SubMove ? "hm_rc_move" : sub == HismarRcRules.SubStart ? "hm_rc_start"
                 : sub == HismarRcRules.SubLoop
                     ? "hm_rc_loop"
                     : sub == HismarRcRules.SubEnd ? "hm_rc_end" : sub == HismarRcRules.SubFly ? "hm_rc_fly" : "hm_rc_land";
                var at = sub == HismarRcRules.SubFly ? p - new Vector2(0, RcFlyZ(st * 1000f)) : p;

                if (sub == HismarRcRules.SubLoop)
                {
                    float fade = Mathf.Clamp01(st / .3f);

                    if (st < HismarRcRules.LoopEveryMs * (HismarRcRules.LoopMax + 1) / 1000f)
                    {
                        A.DrawEffect("hm_rc_loopfx", st, p, A.NfK("hm_rc_loopfx"), f, new Color(1, 1, 1, fade), true);
                    }
                } // RoarCenterLoop_00 (DRAW LAYER LEVEL 1, FADE IN 300; deleted 770 ms after count 26); drawn under the body (layer order 미확인)
                A.DrawEffect(body, st, at, A.NfK(body), f, tint, sub == HismarRcRules.SubLoop);

                if (sub == HismarRcRules.SubLand && st >= .5f)
                {
                    A.NfDraw("hm_rc_land_shadow", st - .5f, at, 1, f, false); // SUB ANI start 1 depth 1
                }

                return true;
            }

            // ================= under the actors (DrawHismarGround hook; true = the boss is in another map, skip its ground layers) =================
            bool DrawHismarRcGround(int f)
            {
                if (!HismarRcRoom)
                {
                    return false;
                }

                RcTrack();
                int view = HismarViewedMap;
                // the path gate of the viewed map
                int gs = A.sim.HismarGateState(view);
                string gate = gs == HismarRcRules.GateOpen
                    ? "bk_gate_gopen"
                    : gs == HismarRcRules.GateRed ? "bk_gate_rclose" : "bk_gate_gclose";
                A.NfDraw(
                    gate,
                    A.PresentationVisualTick / 60f,
                    RcMap(view, HismarRcRules.GateX(view), HismarRcRules.GateY(view)),
                    1,
                    1,
                    true);
                DrawRcStones(true);

                if (HismarRcBossHidden())
                {
                    return true;
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActRoarCenter)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge;
                    var c = RcMap(view, HismarRcRules.CentreX, HismarRcRules.CentreY);

                    if (sub == HismarRcRules.SubMove)
                    {
                        A.DrawSimpleWarningCircleAlpha(c, 700, st, HismarRcRules.MoveWarnMs / 1000f, .1f, 0, RcGauge70, 1f);
                        A.NfDraw("hm_g_fc_warn", st, c, 1, 1, false);

                        if (st >= 1.44f)
                        {
                            A.NfDraw("hm_rc_mb_bottom", st - 1.44f, c, 1, f, false);
                            A.NfDraw("hm_rc_mb_dustb", st - 1.44f, c, 1, f, false);
                        }
                    }

                    if (sub == HismarRcRules.SubStart && rcMoveTick >= 0)
                    {
                        float mt = RcAge(rcMoveTick);

                        if (mt >= 1.44f && mt < 4f)
                        {
                            A.NfDraw("hm_rc_mb_bottom", mt - 1.44f, c, 1, f, false);
                        }
                    }

                    if (sub == HismarRcRules.SubLand)
                    {
                        bool toRight = f > 0;
                        float ix = toRight ? 400f : 1000f;
                        A.NfDraw("hm_rc_inc_behind", st, RcMap(view, ix, 62f) + new Vector2(0, -60f), 1, 1, false);
                        A.NfDraw("hm_rc_inc_back", st, RcMap(view, ix, 51f) + new Vector2(0, -60f), 1, 1, false);
                        RcBox(view, 750f, 500f, 90, 350f, 700f, st, HismarRcRules.LandWarnMs / 1000f, .1f);

                        if (st >= 1.86f)
                        {
                            var p = A.ScreenPoint(A.sim.Boss.Position);
                            A.NfDraw("hm_g_we_dbottom", st - 1.86f, p, 1, f, false);
                            A.NfDraw("hm_g_we_dback", st - 1.86f, p + new Vector2(0, -1), 1, f, false);
                        }
                    }
                }

                return false;
            }

            // a SIMPLE WARNING BOX from (ax, ay) along deg (0 right, 90 up, 180 left, 270 down), length len, width w (map px) -- the round-21 reading
            void RcBox(int map, float ax, float ay, int deg, float len, float w, float age, float time, float post)
            {
                float ex = ax + (deg == 0 ? len : deg == 180 ? -len : 0f), ey = ay + (deg == 90 ? -len : deg == 270 ? len : 0f);
                var c = RcMap(map, (ax + ex) * .5f, (ay + ey) * .5f);

                if (deg == 0 || deg == 180)
                {
                    A.DrawSimpleWarningBox(c, len, w, age, time, post, 0, false, RcGauge15);
                    return;
                }

                var saved = GUI.matrix;
                RotateLocal(90f, c);
                A.DrawSimpleWarningBox(c, len, w, age, time, post, 0, false, RcGauge15);
                GUI.matrix = saved;
            }

            // the kill drop stones of the generators in the viewed room (derived exactly as the sim does): warnings + impacts under the actors, the falling stones over them
            void DrawRcStones(bool ground)
            {
                var list = A.sim.EldirObjects;
                int six = DragonRules.Ticks(HismarRcRules.GenEveryMs),
                    warn = DragonRules.Ticks(HismarRcRules.StoneWarnMs),
                    fall = DragonRules.Ticks(HismarRcRules.StoneFallMs);

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.HismarKillStoneGen || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    int map = A.sim.HismarMapOfRoom(o.RoomId);
                    float age = A.PresentationVisualTick - o.SpawnTick;
                    int lastWave = o.State == 0 ? int.MaxValue : (o.StateStartTick - o.SpawnTick) / six;
                    int w1 = Mathf.Min(lastWave, Mathf.FloorToInt(age / six)),
                        w0 = Mathf.Max(
                        1,
                        Mathf.FloorToInt((age - warn - fall - 60) / six));

                    for (int w = w0; w <= w1; w++)
                    {
                        for (int k = 0; k < HismarRcRules.GenPerWave; k++)
                        {
                            float sx, sy;
                            int type;
                            HismarRcRules.Stone(o.Id, w, k, out sx, out sy, out type);
                            float sa = age - six * w;
                            var at = RcMap(map, sx, sy);
                            int kill = HismarRcRules.StoneKillTicks[type];

                            if (ground)
                            {
                                if (sa < warn)
                                {
                                    A.DrawSimpleWarningCircleAlpha(
                                        at,
                                        200,
                                        sa / 60f,
                                        HismarRcRules.StoneWarnMs / 1000f,
                                        .1f,
                                        0,
                                        RcGauge70,
                                        1f);
                                }
                                else if (sa >= warn + kill && sa < warn + kill + 56)
                                {
                                    A.NfDraw("hm_rc_stonehit", (sa - warn - kill) / 60f, at, 1, 1, false);
                                }
                            }
                            else if (sa >= warn && sa < warn + kill)
                            {
                                float ft = sa - warn;
                                string id = type == 0 ? "hm_rc_stone5" : type == 1 ? "hm_rc_stone6" : "hm_rc_stone7";
                                A.NfDraw(id, ft / 60f, at - new Vector2(0, HismarRcRules.StoneZ(Mathf.FloorToInt(ft))), 1, 1, false);
                            }
                        }
                    }
                }
            }

            // ================= over the actors (DrawSkasaOver hook; true = the boss is in another map) =================
            bool DrawHismarRcOver()
            {
                if (!HismarRcRoom)
                {
                    return false;
                }

                DrawRcStones(false);

                if (HismarRcBossHidden())
                {
                    return true;
                }

                var b = A.sim.Boss;
                var p = A.ScreenPoint(b.Position);
                int f = A.sim.DragonFacing;
                // BerserkReadyEffect: from trigger 8 to RoarCenterStart frame 8
                bool side = (A.sim.HismarRcProc & (HismarRcRules.P9 | HismarRcRules.P10)) != 0
                    || A.sim.DragonAction == RaidSimulation.DragonActRoarCenter && A.sim.DragonSub <= HismarRcRules.SubStart;

                if (side && A.sim.HismarRcWaitTick >= 0)
                {
                    float age = RcAge(A.sim.HismarRcWaitTick);
                    A.DrawEffect("hm_rc_side", age, p, A.NfK("hm_rc_side"), f, new Color(1, 1, 1, Mathf.Clamp01(age / 1f)), true);
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActRoarCenter)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge;
                    var c = A.ScreenPoint(DragonRules.World(A.sim.CurrentDragonGeo, HismarRcRules.CentreX, HismarRcRules.CentreY));

                    if (sub == HismarRcRules.SubMove && st >= 1.44f)
                    {
                        A.NfDraw("hm_rc_mb_dustf", st - 1.44f, c, 1, f, false);
                    }

                    if (sub == HismarRcRules.SubLoop)
                    {
                        int n = Mathf.FloorToInt(st * 1000f / HismarRcRules.LoopEveryMs);
                        int last = Mathf.Min(n, HismarRcRules.LoopMax); // ME 1 at frame 0 and at checks 1 .. 26
                        for (int k = Mathf.Max(0, last - 2); k <= last; k++)
                        {
                            float la = st - k * HismarRcRules.LoopEveryMs / 1000f;

                            if (la >= 0f && la < 1.7f)
                            {
                                A.NfDraw("hm_rc_lite", la, p + new Vector2(0, -250f), 1, f, false);
                            }
                        }

                        float cov = st - HismarRcRules.LoopEveryMs * HismarRcRules.LoopMax / 1000f;

                        if (cov >= 0f && cov < 2.2f)
                        {
                            A.NfDraw("hm_rc_cover", cov, new Vector2(640, 360), 1, 1, false);
                        }
                    }

                    if (sub == HismarRcRules.SubLand && st >= 1.86f)
                    {
                        A.NfDraw("hm_g_we_dfront", st - 1.86f, p + new Vector2(0, 1), 1, f, false);
                    }
                }

                RcShakes();
                return false; // the boss is in this map: the shared over pass continues
            }

            // [SHAKING] power ms: Move f5 3 100, Loop ME 1 2 770 (frame 0 + every check), Fly f3 6 100, Land f5 6 400 / f14 6 600
            void RcShakes()
            {
                if (A.sim.DragonAction != RaidSimulation.DragonActRoarCenter || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge;
                int key = A.sim.DragonSubTick * 8 + sub;

                if (key != rcShakeKey)
                {
                    rcShakeKey = key;
                    rcShakeDone = 0;
                }

                if (sub == HismarRcRules.SubMove)
                {
                    RcShake(0, st, 1.58f, 3, 100);
                }
                else if (sub == HismarRcRules.SubFly)
                {
                    RcShake(0, st, .42f, 6, 100);
                }
                else if (sub == HismarRcRules.SubLand)
                {
                    RcShake(0, st, .88f, 6, 400);
                    RcShake(1, st, 1.86f, 6, 600);
                }
                else if (sub == HismarRcRules.SubLoop)
                {
                    int n = Mathf.Min(HismarRcRules.LoopMax, Mathf.FloorToInt(st * 1000f / HismarRcRules.LoopEveryMs));
                    RcShake(n % 60, st, n * HismarRcRules.LoopEveryMs / 1000f, 2, 770);
                }
            }

            void RcShake(int bit, float st, float at, float power, float ms)
            {
                if ((rcShakeDone & (1L << bit)) != 0 || st < at || st > at + .5f)
                {
                    return;
                }

                rcShakeDone |= 1L << bit;
                bool running = Time.unscaledTime < A.dawnShakeUntil;
                float until = Time.unscaledTime + ms / 1000f;
                A.dawnShakePower = running ? Mathf.Max(power, A.dawnShakePower) : power;
                A.dawnShakeUntil = running ? Mathf.Max(until, A.dawnShakeUntil) : until;
            }

            // ================= HUD (DrawBakalRouteNotices hook) =================
            static readonly DgNotice RcNotice = new DgNotice
            {
                Dragon = 1,
                Frame = 3,
                At = 0f,
                Time = 2.0f,
                Fade = .5f,
                Speech = "이곳이 너희의 무덤이 되리라!"
            }; // 7::Bakal_HismarMain1, notice.ani
            static readonly DgDialog RcDlgReady = new DgDialog
            {
                Dragon = 1,
                Life = 5.5f,
                Title = "주베닐",
                Msg = "광룡의 외침은 듣는 것만으로도 이성의 끈을 놓아버리는 경우도 있지.\n미치지 않도록 긴장의 끈을 놓지 마라."
            }; // 8::Bakal_JuvenilMeetCombat
            static readonly DgDialog RcDlgLoop = new DgDialog
            {
                Dragon = 1,
                Life = 5.5f,
                Title = "주베닐",
                Msg = "놈이 심상치 않다! 일대가 초토화될거다! 대피해라!"
            }; // 8::Bakal_JuvenilHismaMain
            internal void DrawHismarRcHud()
            {
                if (!HismarRcRoom)
                {
                    rcNoticeTick = rcDlgReadyTick = rcDlgLoopTick = -1;
                    return;
                }

                RcTrack();

                if (rcNoticeTick >= 0)
                {
                    A.DrawDragonNotice(RcNotice, RcAge(rcNoticeTick));
                }

                if (rcDlgReadyTick >= 0)
                {
                    A.DrawDragonDialog(RcDlgReady, RcAge(rcDlgReadyTick) - HismarRcRules.ReadyDialogMs / 1000f);
                }

                if (rcDlgLoopTick >= 0)
                {
                    A.DrawDragonDialog(RcDlgLoop, RcAge(rcDlgLoopTick) - HismarRcRules.LoopDialogMs / 1000f);
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActRoarCenter && A.sim.DragonSub == HismarRcRules.SubLoop)
                { // TARGET CASTING 20000 (MAINTAIN MOVE MAP)
                    float t = Mathf.Clamp01(A.DragonSubAge * 1000f / HismarRcRules.LoopCastMs);

                    if (t < 1f)
                    {
                        A.DrawSourceScreenGauge(3009, t, new Color32(255, 255, 255, 255), "광룡의 외침");
                    }
                }
                else if (A.sim.HismarRcPatternUi)
                { // ADD PATTERN UI hismarShoutReady (count / max, PERCENT)
                    float t = Mathf.Clamp01(A.sim.HismarRcCount / (float)HismarRcRules.StoneMax);
                    var col = Color32.Lerp(new Color32(0, 255, 240, 255), new Color32(124, 255, 179, 255), t);
                    A.DrawSourceScreenGauge(2018, t, col, "광룡의 외침 준비 " + RcPercent(A.sim.HismarRcCount));
                }
            }
            // 2026-12-06: the 광기 gauge moved from this HUD spot to beside the character, with the Bakal raid's own UI ANIs (RaidDemoApp.HismarBerserkGauge.cs)
            static readonly string[] RcPercents = BuildRcPercents();

            static string[] BuildRcPercents()
            {
                var a = new string[HismarRcRules.StoneMax + 1];

                for (int i = 0; i < a.Length; i++)
                {
                    a[i] = (i * 100 / HismarRcRules.StoneMax) + "%";
                }

                return a;
            }

            static string RcPercent(int n) => RcPercents[Mathf.Clamp(n, 0, HismarRcRules.StoneMax)];

            // ================= sounds =================
            // UpdateDragonCues hook: the act names of bakal_dragon_sounds.json rc_* (start tick = the sub-action's)
            internal string DragonCueActRc(int d, int a)
            {
                if (d != DragonRules.Hismar || a != RaidSimulation.DragonActRoarCenter || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;
                return sub == HismarRcRules.SubRotate ? "rc_rotate" : sub == HismarRcRules.SubReady ? "rc_ready" : sub == HismarRcRules.SubMove ? "rc_move" : sub == HismarRcRules.SubLoop ? "rc_loop"
                 : sub == HismarRcRules.SubEnd ? "rc_end" : sub == HismarRcRules.SubLand ? "rc_land" : null;
            }

            // RoarCenterLoop ON SET ACTION PLAY SOUND 0 R_HISMAR_VIOLENT_ROAR_LOOP TRUE .. End STOP SOUND 0; the stones' R_HISMAR_ROCK_DROP_02 (one per 100 ms wave)
            internal void UpdateHismarRcSounds()
            {
                bool want = A.inGame
                    && HismarRcRoom
                    && A.sim.Mode == EncounterMode.Fighting
                    && A.ViewedRoom == RaidSimulation.BossRoom
                    && A.sim.DragonAction == RaidSimulation.DragonActRoarCenter
                    && A.sim.DragonSub == HismarRcRules.SubLoop;

                if (want != rcRoaring)
                {
                    rcRoaring = want;

                    if (!want)
                    {
                        if (rcRoarSrc != null)
                        {
                            rcRoarSrc.Stop();
                        }
                    }
                    else if (A.audioManager != null)
                    {
                        if (rcRoarSrc == null)
                        {
                            rcRoarSrc = A.audioManager.CreateSource();
                            rcRoarSrc.playOnAwake = false;
                            rcRoarSrc.loop = true;
                            rcRoarSrc.volume = .7f;
                        }

                        A.LoadDragonCues();
                        var n = A.DgPick("R_HISMAR_VIOLENT_ROAR_LOOP");
                        var clip = n == null ? null : A.audioManager.LoadSound(n);

                        if (clip != null)
                        {
                            rcRoarSrc.clip = clip;
                            rcRoarSrc.Play();
                        }
                    }
                }

                if (!A.inGame || !HismarRcRoom)
                {
                    rcStoneTickSeen = -1;
                    return;
                }

                int now = A.sim.TickIndex;

                if (rcStoneTickSeen < 0 || now < rcStoneTickSeen || now - rcStoneTickSeen > 30)
                {
                    rcStoneTickSeen = now;
                    return;
                }

                int six = DragonRules.Ticks(HismarRcRules.GenEveryMs), warn = DragonRules.Ticks(HismarRcRules.StoneWarnMs);
                bool play = false;
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count && !play; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.HismarKillStoneGen || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    for (int t = rcStoneTickSeen + 1; t <= now && !play; t++)
                    {
                        int age = t - o.SpawnTick;

                        for (int type = 0; type < 3; type++)
                        {
                            int rel = age - warn - HismarRcRules.StoneKillTicks[type];

                            if (rel >= six && rel % six == 0)
                            {
                                play = true;
                                break;
                            }
                        }
                    }
                }

                rcStoneTickSeen = now;

                if (play)
                {
                    A.LoadDragonCues();

                    if (A.dgCues != null)
                    {
                        var n = A.DgPick("R_HISMAR_ROCK_DROP_02");

                        if (n != null)
                        {
                            A.PlaySound(n, .5f);
                        }
                    }
                }
            }
        }
    }
}
