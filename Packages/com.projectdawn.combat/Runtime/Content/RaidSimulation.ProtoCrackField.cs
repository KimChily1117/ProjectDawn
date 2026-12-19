#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v198 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) Crack_Field group -- attack 68 (Crack_Field_Pre) -> 69 / 70 / 71
    // (Crack_Field_0 / 1 / 2). Server simulation only. Source: Research/prototype-ai-20261115/CRACK-FIELD-SPEC.md (numbers below are its
    // tables; token offsets there, act dumps action/464635-464639, pobj/580388, 592678-592681), NORMAL-SLASH-SPEC.md ("NS") for the shared
    // ENGINE-Q-TRIGGER / ENGINE-Q2-*-20261115.md. No [CHECK RAID SYMBOL] in any of the five actions: one pattern for every difficulty.
    // Crack_Field_Parry (attack 0, group member 4) is NOT built: nothing sets Crack_Field 4 and there is no parrying checker (spec 0-1,
    //   [미확인 5]) -- this group has no parry at all (no Parrying_On / Off, no violet hit, Parry_Enable untouched).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 5 (ProtoCfGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, request-at-end-of-pass action changes (v197).
    // Actions (ProtoNsAction; clock SourceAction = 50 + action): 0 Attack_On (440), 1 Crack_Field_0 (f10 5140 -> next), 2 Crack_Field_1
    //   (f24 5820 -> next), 3 Crack_Field_2 (f29 8600 -> Attack_Off), 5 Attack_Off (980). Pre: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 69,
    //   f5 SET ATTACK ACTION), else Crack_Field 1 = _0 at once. Whole length with Attack_On: 440 + 5140 + 5820 + 8600 + 980 = 20980 ms.
    // _0 (spec 2): f0 crack_field_warning on the CLOSEST player (ARG 2700 1700 700 185 2, USE MY DIRECTION); f3 (2200) the warning ->
    //   Dash_Angle (event ProtoDashAngle, effect only), SET DIRECTION TO CHECKUP, move to the warning - 150 (USE MY DIRECTION BASE) ACCEL
    //   [FRAME] 3 4 (-> 2700) STOP MOVE UNABLE POS; f5 (2700) forward 50 ACCEL [FRAME] 5 6 (-> 2860), scrren_slash_thin at (boss x, 500) ARG 70 1
    //   2000 and DELAY DO BEHAVIOR 100 / 200 / 300: thins ARG 50 / 30 / 10 at (boss x then, 500) and (300) scrren_slash_area at (boss x, boss y -
    //   60) ARG 185 1 2500; ANI f5-f7 (2700-2940) ATTACK BOX -127 -75 2 450 150 200 (Attack_Slash 90, once); f9 (3140) crack_field_warning on the
    //   FARTHEST player (ARG 2560 1560 600 90); f10 (5140) -> _1.
    // _1 (spec 3): f0 the warning -> face it, move to it - 50 ACCEL [FRAME] 0 5 (-> 480); f7 (560) forward 50 [FRAME] 7 8 (-> 680), 4 thins at
    //   (-10, boss y - 60) FIX RIGHT ARG -10 / -20 / -30 / -40 1 2000, area at (785, boss y - 60) FIX RIGHT ARG 90 1 2500; f10 (780) warning on
    //   the FARTHEST player (ARG 2640 1640 600 -90); f12 (2880) [BEGIN IF] (no condition, ENGINE-Q-TRIGGER 7: both behaviours run) face + move
    //   to the warning - 50 [FRAME] 12 17 (-> 3360), [ATTACKRECT] RESET; f19 (3420) forward 50 [FRAME] 19 20 (-> 3620), 4 thins at (1580, boss
    //   y - 60) FIX LEFT ARG 10 / 20 / 30 / 40 1 2000, area at (785, boss y - 60) FIX RIGHT ARG -90 1 2500; ANI f7-f8 (560-680) and f19-f20
    //   (3420-3620) the same ATTACK BOX (90), once each (RESET between); f24 (5820) -> _2.
    // _2 (spec 4): f0 boss x >= 785 -> SET DIRECTION LEFT (Dash_Angle with -1) else RIGHT (+1), move to [DEST POS] (785, 340, 0) ACCEL [FRAME] 0 1
    //   (-> 280); f3 (1280) 3 thins (-10, 40 / 340 / 640) FIX RIGHT rr(-10,10) 3200; f5 (1400) 3 thins (185 / 785 / 1385, 500) rr(80,100) 2920;
    //   f9 (1720) 3 thins (1580, -60 / 240 / 540) FIX LEFT rr(-10,10) 2700; f12 (1940) 3 thins (385 / 985 / 1585, -100) rr(-100,-80) 2480;
    //   f18 (3820) 2 areas (boss x, boss y - 150) ARG 70 1.1 2000 / (boss x, boss y) ARG -70 1.1 2000; f23 (5820) 2 areas (boss x, boss y) 110 1.1
    //   2500 / (boss x, boss y - 150) -110 1.1 2500, thin (boss x + 150 fwd, -200) -60 2500 and DELAY DO BEHAVIOR 200 / 400 / 600: thins (boss x +
    //   300 / 450 / 600 fwd, 530 / -200 / 530) ARG 60 2300 / -60 2100 / 60 1900 (all cut at 8320); f29 (8600) -> Attack_Off. No ANI attack shape.
    // Engine-confirmed and used here (2026-11-15 files) -- these settle spec [미확인 1, 2, 3, 4, 6] and NS[미확인 3]:
    //   * CREATE PASSIVEOBJECT without FIX DIRECTION / USE MY DIRECTION: direction = its TARGET's (ENGINE-Q-PASSIVE-TARGET 4); in a ME behaviour
    //     the target list is [self] (ENGINE-Q-TRIGGER 6, PASSIVE-TARGET 7-7) -> the boss's facing. Priority FIX > USE MY DIRECTION > default.
    //     The CK-created warnings without USE MY DIRECTION take the found player's facing (display only). ([미확인 1] settled)
    //   * [POS] per axis: PARENT x = owner x +- value by the CREATED object's direction, TARGET x = target x +- (same), y = base y + value, MAP =
    //     the value; z MAP 0 here (USE OBJECT ZPOS only changes an unspecified z) -> PARENT 150 = 150 px in front of the boss; `PARENT 0 TARGET
    //     -150` in a ME behaviour = (boss x, boss y - 150) (ENGINE-Q-PASSIVE-TARGET 3, 7-7). ([미확인 2] settled)
    //   * [DELAY DO BEHAVIOR] ME n d: a timer registered on the trigger's tick, fired on the first tick whose summed whole-ms elapsed >= d, NOT
    //     cancelled by an action change (only when its owner / ctx disappears); the same key is not registered twice (ENGINE-Q-TRIGGER 5).
    //     ([미확인 3] settled) -> ProtoCfDelays, processed even outside the group; cleared when the boss leaves the simulation (death / AI off).
    //   * CHECK RECT INTERSECTION TO DAMAGEBOX: pivot = the object, centre = P + R(a)(w/2 + POS OFFSET x, POS OFFSET y), a = -ANGLE (positive up),
    //     a left-facing object flips offset x and the angle; the target's boxes projected on the screen, height included (ENGINE-Q-MOVE-HIT 3)
    //     -> the rect runs Width px from the object along Rotate, +-Height/2 wide (ProtoSlashRules.ScreenRectHits). ([미확인 4] settled)
    //   * [BEGIN IF] without a condition / END IF: both DO BEHAVIORs run (ENGINE-Q-TRIGGER 7). ([미확인 6] settled)
    //   * INTERPOLATION MOVE TARGET: [FRAME] a b = a start .. b end; ACCEL = 2u - u^2; USE MY DIRECTION BASE flips OFFSET x for a left-facing
    //     mover; arrival z = target z + oz (warning z 0, ME: own z), [DEST POS] replaces the target; STOP MOVE UNABLE POS ends the move in place;
    //     a second move while the action's record exists is ignored (NOTES INTERPOLATION, corrected v197).
    //   * GET TARGET 1 DISTANCE LOW / HIGH = the [DISTANCE] metric from the boss, stable (ProtoNsPick); APPEND HIT has no already-hit record but
    //     the area / thin End trigger is [FRAME] 0 (once per object); [IS DAMAGE ENABLE] 1 = ProtoNsCanTouch.
    //   * REMOVE MOVE PARENT: the warning stops where it is (ENGINE-Q2-MOVE-GEOM 9); [CHECK TIME] strictly past; SET TRIGGER ENABLE OFF (T3).
    // Reading (not engine-confirmed) -- the most direct reading of the data, needed for the attack to work at all:
    //   * the framework's update order (NS header): the boss's running move advances first (a frame move whose last frame has passed snaps to
    //     its end and its record is deleted), then the triggers. Back-to-back INTERPOLATION in this group: _0 [FRAME] 3 4 (ends 2700) and the
    //     f5 move [FRAME] 5 6 (starts 2700, frame b + 1). With this order the f5 move is accepted (as every existing group). In the engine the
    //     frame pass runs before the interpolation update (ENGINE-Q-TRIGGER 0), so the f5 move could be ignored while the 3-4 record still
    //     exists -- open engine question (being checked); kept as the framework does. _1 (f0-5 / f7-8, f12-17 / f19-20) has a gap frame, no case.
    //   * the delayed behaviours run after the boss's pass of their tick (the global timer manager's place in the tick is unread);
    //   * a warning's [CHECK TIME] clock starts at its spawn tick (as target_warning in NS); T3 [CHECK TIME EX] 100 [IMMEDIATE] (On 2 only) fires
    //     on its first update and every 100 ms until T1 turns it off; SET DIRECTION TO CHECKUP: target x >= own x -> right (as ProtoNsFace);
    //   * the boss's facing at Pre is the one it already had (NS[미확인 16]); Attack_Off ends with its ANI (NS[미확인 10]);
    //   * rr(a, b) inclusive integers (NS[미확인 18], as every built group);
    //   * a player's facing for a CK-created warning: PlayerState.Facing < 0 -> left, else right.
    // Unconfirmed, kept as the data says (spec 6): [미확인 5] Crack_Field_Parry (not built, unreachable); [미확인 7] [FOLLOWING TARGET FLIP] 1 of
    //   the On 2 popup (display only -- the client); [미확인 8] SIMPLE WARNING CIRCLE SIZE = diameter / MAP EDGE CLIPPING Y POS drawing (client);
    //   [미확인 9] [COUNTER DAMAGE] 1 ANI frame tag (_0 f0-f8, _1 f0-f22, _2 f2-f27) -- tag 3000 found, its effect unread (ENGINE-Q-MOVE-HIT 7,
    //   Q2-ACTION-HIT 3-3): no effect modelled; NS[미확인 6] (.mob attack info -> boss ANI hit: Attack_Slash 90 used), NS[미확인 9]
    //   getCurrentActionIndex, NS[미확인 11] Chasing_Distance division (double, ENGINE-Q-TRIGGER 8 -- display only), NS[미확인 24] background
    //   Attack_Loop not reverted.
    // Not built: background_object (109130043) Attack_Loop (Pre T1); bleeding / light / push / lift of slash.atk / slash_area.atk and the
    //   [down] / [damage] reactions as statuses (the framework carries the damage bonus per hit tag, as NS); sounds, SHAKING, animation objects
    //   (Boost / Slash / Popup / PusleLine*), SIMPLE WARNING circles (the client draws them from the state below).
    // Synced state for the client (zones + EldirObjects):
    //   * the clock zone ProtoNsClock: SourceAction 50 + action, Facing, Offset = (boss z, 0), TargetId = the player of the latest warning.
    //   * hit zones: ProtoNsSlashHit (Attack_Slash 90, boss ATTACK BOX; zone SourceAction 51 / 52), ProtoNsScreenHit (scrren_slash_thin,
    //     slash.atk 108), ProtoCfAreaHit (scrren_slash_area, slash_area.atk 264, [down]).
    //   * events: ProtoCrackField (start, value 5), ProtoNsAction (value 50 + action), ProtoCrackWarning (value = Screen_Warning_On, target =
    //     player), ProtoDashAngle (value = Dash_Angle deg, positive up; _0 f3 and _2 f0), ProtoScreenSlash (value = Rotate), ProtoScreenSlashArea
    //     (value = Rotate), ProtoNormalSlashEnd (value 5).
    //   * objects: crack_field_warning = Kind ProtoCrackWarning, scrren_slash_area = Kind ProtoScreenSlashArea (fields below), scrren_slash_thin =
    //     Kind ProtoScreenSlash (NS: Variant = Rotate, Required = Loop_Time, Direction, State 0 Start / 1 End).
    public static class ProtoCrackRules
    {
        public const int Step0Ms = 5140, Step1Ms = 5820, Step2Ms = 8600;
        public static readonly float[] Box = { -127, -75, 2, 450, 150, 200 }; // crackfield_0 f5-f7 / crackfield_1 f7-f8, f19-f20 ATTACK BOX
        public const float SlashBonus = 90, AreaBonus = 264;
        // .mob create var (spec 0-5)
        public const float MapL = 0, MapR = 1570, MapU = 200, MapD = 480, MapCX = 785, MapCY = 340;
        // scrren_slash_area create var
        public const float AreaWidth = 4000, AreaHeight = 2000;
        public const int AreaEndMs = 80;
        // crack_field_warning: Warning_Time + POST 200 -> DESTROY; T3 [CHECK TIME EX] 100
        public const int WarnPostMs = 200, WarnFaceMs = 100;
        // the delayed behaviours: _0 T4 (B6 / B7 / B8 at 100 / 200 / 300), _2 T7 (B10 / B11 / B12 at 200 / 400 / 600)
        public static readonly int[] Delay0Ms = { 100, 200, 300 }, Delay0Rotate = { 50, 30, 10 };
        public static readonly int[] Delay2Ms = { 200, 400, 600 },
            Delay2X = { 300, 450, 600 },
            Delay2Rotate = { 60, -60, 60 },
            Delay2Loop =
        {
            2300,
            2100,
            1900
        };
        public static readonly float[] Delay2Y = { MapD + 50, MapU - 400, MapD + 50 };
    }

    public partial class RaidSimulation
    {
        public const int ProtoCfGroup = 5, ProtoCf0 = 1, ProtoCf1 = 2, ProtoCf2 = 3;
        public const string ProtoCfAreaHit = "ProtoCfAreaHit";
        // state (checkpointed): the [DELAY DO BEHAVIOR] timers -- registration tick of _0's T4 set / _2's T7 set (-1 = none pending) and the
        //  fired ones (bits 0-2 = B6 / B7 / B8, bits 3-5 = B10 / B11 / B12). They outlive the action (engine), not the boss.
        public int ProtoCfDelay0 = -1, ProtoCfDelay2 = -1, ProtoCfDelayDone;

        void ResetProtoCf()
        {
            ProtoCfDelay0 = ProtoCfDelay2 = -1;
            ProtoCfDelayDone = 0;
        }

        int ProtoCfLengthMs(int action) => action == ProtoCf0
            ? ProtoCrackRules.Step0Ms
            : action == ProtoCf1 ? ProtoCrackRules.Step1Ms : ProtoCrackRules.Step2Ms;

        void ProtoCfBegin()
        {
            ProtoNsGroup = ProtoCfGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 크랙 필드";
            Emit("ProtoCrackField", Boss.Position, ProtoCfGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoCf0); // Pre T0: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 69), else Crack_Field 1 = _0
        }

        // the group's triggers between (from, now] (1/3 ms); action changes are requests applied after the pass (v197)
        bool ProtoCfEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            int a = ProtoNsAction;

            if (a == ProtoCf0)
            {
                if (F(0))
                {
                    var t = ProtoNsPick(false);

                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoCfWarning(t, 2700, 1700, 700, 185, 2, ProtoNsFacing);
                    }
                } // T0 -> CK B0 (USE MY DIRECTION)
                if (F(2200))
                {
                    ProtoCfDash(150, 2200, 500, true); // T1 -> CK B1 (+ ME B2 effects)
                }

                if (F(2700))
                {
                    ProtoMoveSelf(50, 0, 1, MvStopUnable | MvFrame, false, 2700, 160); // T2 -> ME B3 [FRAME] 5 6 OFFSET 50 ACCEL
                    ProtoCfThin(
                        EldirPx(Boss.Position).x,
                        ProtoCrackRules.MapD + 20,
                        ProtoNsFacing,
                        70,
                        2000); // T4 -> ME B5 POS PARENT 0 MAP 500
                    ProtoCfDelayStart(0); // T4 DELAY DO BEHAVIOR ME 6 / 7 / 8 (100 / 200 / 300)
                }

                if (F(3140))
                {
                    var t = ProtoNsPick(true);

                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoCfWarning(t, 2560, 1560, 600, 90, 1, t.Facing < 0 ? -1 : 1);
                    }
                } // T5 -> CK B9
                if (F(ProtoCrackRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoCf1); // T3 f10 SET GROUP ACTION Crack_Field 2
                }

                return false;
            }

            if (a == ProtoCf1)
            {
                if (F(0))
                {
                    ProtoCfDash(50, 0, 480, false); // T0 -> CK B0 (+ ME B1 sound); T9 f0 voice (client)
                }

                if (F(560))
                {
                    ProtoMoveSelf(50, 0, 1, MvStopUnable | MvFrame, false, 560, 120); // T1 -> ME B2 [FRAME] 7 8
                    float y = EldirPx(Boss.Position).y - 60; // T2 -> ME B3: POS MAP -10 PARENT -60, FIX RIGHT
                    for (int k = 1; k <= 4; k++)
                    {
                        ProtoCfThin(ProtoCrackRules.MapL - 10, y, 1, -10 * k, 2000);
                    }

                    ProtoCfArea(ProtoCrackRules.MapCX, y, 1, 90, 1, 2500);
                }

                if (F(780))
                {
                    var t = ProtoNsPick(true);

                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoCfWarning(t, 2640, 1640, 600, -90, 1, t.Facing < 0 ? -1 : 1);
                    }
                } // T3 -> CK B4
                if (F(2880))
                {
                    ProtoCfDash(50, 2880, 480, false);
                    ProtoNsHits = 0;
                } // T4 [BEGIN IF] -> CK B5 + ME B6; T8 -> B10 [ATTACKRECT] RESET
                if (F(3420))
                {
                    ProtoMoveSelf(50, 0, 1, MvStopUnable | MvFrame, false, 3420, 200); // T5 -> ME B7 [FRAME] 19 20
                    float y = EldirPx(Boss.Position).y - 60; // T6 -> ME B8: POS MAP 1580 PARENT -60, FIX LEFT (area FIX RIGHT)
                    for (int k = 1; k <= 4; k++)
                    {
                        ProtoCfThin(ProtoCrackRules.MapR + 10, y, -1, 10 * k, 2000);
                    }

                    ProtoCfArea(ProtoCrackRules.MapCX, y, 1, -90, 1, 2500);
                }

                if (F(ProtoCrackRules.Step1Ms))
                {
                    ProtoNsRequest(ProtoCf2); // T7 f24 SET GROUP ACTION Crack_Field 3
                }

                return false;
            }

            if (a == ProtoCf2)
            {
                if (F(0))
                { // T0: o:getX() >= c:Map_Center_X -> Update_Angle_Left + ME B0 (SET DIRECTION LEFT), else _Right + ME B1 (RIGHT); ME B2 effects
                    var b = EldirPx(Boss.Position);
                    bool left = b.x >= ProtoCrackRules.MapCX;
                    Emit(
                        "ProtoDashAngle",
                        Boss.Position,
                        (float)ProtoDashRules.GetAngle(b.x, b.y, ProtoCrackRules.MapCX, ProtoCrackRules.MapCY, left ? -1 : 1),
                        -1);
                    ProtoNsFacing = left ? -1 : 1;
                    ProtoMoveTo(
                        new Vector2(ProtoCrackRules.MapCX, ProtoCrackRules.MapCY),
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        ProtoNsTick * 50,
                        280 * 3,
                        -1); // [FRAME] 0 1 [DEST POS] 785 340 0 ACCEL
                }

                if (F(1280))
                {
                    float[] ys = { ProtoCrackRules.MapCY - 300, ProtoCrackRules.MapCY, ProtoCrackRules.MapCY + 300 };

                    foreach (float y in ys)
                    {
                        ProtoCfThin(ProtoCrackRules.MapL - 10, y, 1, ProtoNsRr(-10, 10), 3200);
                    }
                } // T1 -> B3
                if (F(1400))
                {
                    float[] xs = { ProtoCrackRules.MapCX - 600, ProtoCrackRules.MapCX, ProtoCrackRules.MapCX + 600 };

                    foreach (float x in xs)
                    {
                        ProtoCfThin(x, ProtoCrackRules.MapD + 20, ProtoNsFacing, ProtoNsRr(80, 100), 2920);
                    }
                } // T2 -> B4
                if (F(1720))
                {
                    float[] ys = { ProtoCrackRules.MapCY - 400, ProtoCrackRules.MapCY - 100, ProtoCrackRules.MapCY + 200 };

                    foreach (float y in ys)
                    {
                        ProtoCfThin(ProtoCrackRules.MapR + 10, y, -1, ProtoNsRr(-10, 10), 2700);
                    }
                } // T3 -> B5
                if (F(1940))
                {
                    float[] xs = { ProtoCrackRules.MapCX - 400, ProtoCrackRules.MapCX + 200, ProtoCrackRules.MapCX + 800 };

                    foreach (float x in xs)
                    {
                        ProtoCfThin(x, ProtoCrackRules.MapU - 300, ProtoNsFacing, ProtoNsRr(-100, -80), 2480);
                    }
                } // T4 -> B6
                if (F(ProtoCrackRules.Step2Ms))
                {
                    ProtoNsRequest(ProtoNsOff); // T5 f29 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                if (F(3820))
                {
                    var b = EldirPx(Boss.Position); // T6 -> ME B8 (SHAKING 5 400)
                    ProtoCfArea(b.x, b.y - 150, ProtoNsFacing, 70, 1.1, 2000);
                    ProtoCfArea(b.x, b.y, ProtoNsFacing, -70, 1.1, 2000);
                }

                if (F(5820))
                {
                    var b = EldirPx(Boss.Position); // T7 -> ME B9 + DELAY DO BEHAVIOR ME 10 / 11 / 12 (200 / 400 / 600)
                    ProtoCfArea(b.x, b.y, ProtoNsFacing, 110, 1.1, 2500);
                    ProtoCfArea(b.x, b.y - 150, ProtoNsFacing, -110, 1.1, 2500);
                    ProtoCfThin(b.x + (ProtoNsFacing > 0 ? 150 : -150), ProtoCrackRules.MapU - 400, ProtoNsFacing, -60, 2500);
                    ProtoCfDelayStart(2);
                }

                return false;
            }

            return false;
        }

        // the ANI attack shapes of the current frame (no RESET in _0; _1's RESET at f12 is in ProtoCfEvents)
        void ProtoCfShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            int a = ProtoNsAction;

            if (a == ProtoCf0 && In(2700, 2940) || a == ProtoCf1 && (In(560, 680) || In(3420, 3620)))
            {
                ProtoNsBossShape(0, ProtoCrackRules.Box, ProtoCrackRules.SlashBonus, ProtoNsSlashHit, 0);
            }
        }

        // CK on the (last) living crack_field_warning: SET DIRECTION TO CHECKUP + INTERPOLATION MOVE TARGET [FRAME] .. [OFFSET] -off 0 0 ACCEL
        //  [USE MY DIRECTION BASE] [STOP MOVE UNABLE POS]; arrival z = the warning's z (0) + 0. No warning: the trigger fails (nothing happens).
        void ProtoCfDash(int off, int startMs, int lenMs, bool dashAngle)
        {
            NabelObjective w = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoCrackWarning)
                {
                    w = o;
                }
            }

            if (w == null)
            {
                return;
            }

            var b = EldirPx(Boss.Position);
            var p = EldirPx(w.Position);

            if (dashAngle)
            {
                Emit(
                    "ProtoDashAngle",
                    Boss.Position,
                    (float)ProtoDashRules.GetAngle(b.x, b.y, p.x, p.y, p.x >= b.x ? 1 : -1),
                    -1); // UPDATE VAR Update_Angle_Right / _Left
            }

            ProtoNsFace(w.Position);
            ProtoMoveTo(
                new Vector2(p.x + (ProtoNsFacing > 0 ? -off : off), p.y),
                w.StartHeight,
                1,
                MvStopUnable | MvFrame,
                ProtoNsTick * 50 + startMs * 3,
                lenMs * 3,
                -1);
        }

        // ---------------- [DELAY DO BEHAVIOR] (ENGINE-Q-TRIGGER 5) ----------------
        void ProtoCfDelayStart(int set)
        {
            if (set == 0)
            {
                if (ProtoCfDelay0 >= 0)
                {
                    return;
                }

                ProtoCfDelay0 = TickIndex;
                ProtoCfDelayDone &= ~7;
            } // the same key is not registered twice
            else
            {
                if (ProtoCfDelay2 >= 0)
                {
                    return;
                }

                ProtoCfDelay2 = TickIndex;
                ProtoCfDelayDone &= ~(7 << 3);
            }
        }

        static int ProtoCfElapsedMs(
            int fromTick,
            int tick) => tick * 50 / 3 - fromTick * 50 / 3; // the summed whole ms of the ticks since registration
        void ProtoCfDelays()
        {
            if (ProtoCfDelay0 >= 0)
            {
                int el = ProtoCfElapsedMs(ProtoCfDelay0, TickIndex);

                for (int k = 0; k < 3; k++)
                {
                    if ((ProtoCfDelayDone & (1 << k)) == 0 && el >= ProtoCrackRules.Delay0Ms[k])
                    {
                        ProtoCfDelayDone |= 1 << k;
                        var b = EldirPx(Boss.Position); // _0 B6 / B7 / B8: POS PARENT 0 MAP 500 (the boss's x and facing at that moment)
                        ProtoCfThin(b.x, ProtoCrackRules.MapD + 20, ProtoNsFacing, ProtoCrackRules.Delay0Rotate[k], 2000);

                        if (k == 2)
                        {
                            ProtoCfArea(b.x, b.y - 60, ProtoNsFacing, 185, 1, 2500);
                        }
                    } // B8: + scrren_slash_area POS PARENT 0 PARENT -60
                }

                if ((ProtoCfDelayDone & 7) == 7)
                {
                    ProtoCfDelay0 = -1;
                    ProtoCfDelayDone &= ~7;
                }
            }

            if (ProtoCfDelay2 >= 0)
            {
                int el = ProtoCfElapsedMs(ProtoCfDelay2, TickIndex);

                for (int k = 0; k < 3; k++)
                {
                    if ((ProtoCfDelayDone & (8 << k)) == 0 && el >= ProtoCrackRules.Delay2Ms[k])
                    {
                        ProtoCfDelayDone |= 8 << k;
                        var b = EldirPx(Boss.Position);
                        int dx = ProtoCrackRules.Delay2X[k]; // _2 B10 / B11 / B12: POS PARENT 300 / 450 / 600 (in front), MAP y
                        ProtoCfThin(
                            b.x + (ProtoNsFacing > 0 ? dx : -dx),
                            ProtoCrackRules.Delay2Y[k],
                            ProtoNsFacing,
                            ProtoCrackRules.Delay2Rotate[k],
                            ProtoCrackRules.Delay2Loop[k]);
                    }
                }

                if ((ProtoCfDelayDone & (7 << 3)) == (7 << 3))
                {
                    ProtoCfDelay2 = -1;
                    ProtoCfDelayDone &= ~(7 << 3);
                }
            }
        }

        // ---------------- scrren_slash_thin (Kind ProtoScreenSlash, NS 4-6; judged by ProtoScreenJudge) ----------------
        // ARG Rotate, Scale (unused by thin), Loop_Time, 0; dir = FIX DIRECTION (1 RIGHT / -1 LEFT) or the target's (the boss's) facing
        void ProtoCfThin(float x, float y, int dir, int rotate, int loopMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlash, EldirMap(x, y), -1);
            o.Variant = rotate;
            o.Required = loopMs;
            o.Direction = dir > 0 ? 1 : -1;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoScreenSlash", o.Position, rotate, -1);
        }

        // ---------------- scrren_slash_area (Kind ProtoScreenSlashArea, 109129168) ----------------
        // Variant = Rotate (deg); Hp = Scale; TrackingOffset = (Width, Height) = (4000, 2000) x Scale (Start's Init); Required = Loop_Time (ms);
        //  Direction (FIX or the boss's facing); StartHeight 0 (POS z MAP 0); State 0 Screen_Slash_Area_Start, 1 Screen_Slash_Area_End (judges on
        //  entry = its [FRAME] 0, DESTROY at [FRAME] 1 = 80 ms).
        void ProtoCfArea(float x, float y, int dir, int rotate, double scale, int loopMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlashArea, EldirMap(x, y), -1);
            o.Variant = rotate;
            o.Hp = (float)scale;
            o.TrackingOffset = new Vector2((float)(ProtoCrackRules.AreaWidth * scale), (float)(ProtoCrackRules.AreaHeight * scale));
            o.Required = loopMs;
            o.Direction = dir > 0 ? 1 : -1;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoScreenSlashArea", o.Position, rotate, -1);
        }

        void UpdateProtoScreenSlashArea(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a > o.Required * 3)
                {
                    EldirState(o, 1);
                    ProtoCfAreaJudge(o);
                }

                return;
            } // T1 [CHECK TIME] Loop_Time -> SET CUSTOM ACTION 0
            if (a >= ProtoCrackRules.AreaEndMs * 3)
            {
                o.Active = false; // End [FRAME] 1 -> DESTROY
            }
        }

        // End T0 [FRAME] 0: [WHICH] [ALL ENEMY] [CHECK RECT INTERSECTION TO DAMAGEBOX] [RECT INFO] o:Width o:Height [ANGLE] o:Rotate [POS OFFSET] 0 0
        //  [IS DAMAGE ENABLE] 1 -> APPEND HIT AT DAMAGER POS (slash_area.atk 264), once per player
        void ProtoCfAreaJudge(NabelObjective o)
        {
            var c = EldirPx(o.Position);
            float oy = c.y - o.StartHeight, W = o.TrackingOffset.x, H = o.TrackingOffset.y;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                var q = EldirPx(p.Position);
                float pz = p.JumpHeight * ProtoSlashRules.HeightPx;

                if (nsBoxes == null)
                {
                    nsBoxes = new RaidDamageBoxes.Box[8];
                }

                int n = PlayerDamageBoxes(p, nsBoxes);

                for (int k = 0; k < n; k++)
                {
                    var b = nsBoxes[k];

                    if (!ProtoSlashRules.ScreenRectHits(
                        c.x,
                        oy,
                        o.Variant,
                        o.Direction,
                        W,
                        H,
                        q.x + b.X + b.W * .5f,
                        q.y - pz - b.Z - b.H * .5f,
                        b.W * .5f,
                        b.H * .5f))
                    {
                        continue;
                    }

                    ProtoNsHit(p, ProtoCrackRules.AreaBonus, ProtoCfAreaHit, 0);
                    break;
                }
            }
        }

        // ---------------- crack_field_warning (Kind ProtoCrackWarning, 109129161; no judgement) ----------------
        // OwnerId = the player it follows (FOLLOWING TARGET 1 1 0); Required = Warning_Time; Hp = Chasing_Time; MaxHp = Distance (outer circle
        //  diameter); TrackingOffset = (Chasing_Distance = Distance x Chasing_Time / Warning_Time (inner circle, NO GAUGE), Screen_Warning_Angle);
        //  Variant = Screen_Warning_On (1 popup at the angle, 2 popup -1 x (angle + 180) + FLIP and T3 facing the boss); Direction; NextActionTick
        //  = T3's base (1/3 ms of life); State 0 following, 1 stopped (T1 REMOVE MOVE PARENT at Chasing_Time). DESTROY past Warning_Time + 200.
        void ProtoCfWarning(PlayerState t, int warnMs, int chaseMs, int distance, int angle, int on, int dir)
        {
            var o = EldirSpawn(
                NabelObjectiveKind.ProtoCrackWarning,
                t.Position,
                t.Id); // POS 0 0 MAP 0 on the CK target: the player's x / y, z 0
            o.Required = warnMs;
            o.Hp = chaseMs;
            o.MaxHp = distance;
            o.TrackingOffset = new Vector2((float)(distance * ((double)chaseMs / warnMs)), angle);
            o.Variant = on;
            o.Direction = dir > 0 ? 1 : -1;
            o.State = 0;
            o.StartHeight = 0;
            o.NextActionTick = -ProtoCrackRules.WarnFaceMs * 3;
            Emit("ProtoCrackWarning", o.Position, on, t.Id);
        }

        void UpdateProtoCrackWarning(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;

            if (o.State == 0)
            {
                var p = ProtoNsPlayerById(o.OwnerId);

                if (p != null)
                {
                    o.Position = p.Position;
                }

                if (life > (int)o.Hp * 3)
                {
                    EldirState(o, 1); // T1 [CHECK TIME] Chasing_Time: REMOVE MOVE PARENT, T3 off
                }
                else if (o.Variant == 2 && life - o.NextActionTick >= ProtoCrackRules.WarnFaceMs * 3)
                {
                    o.NextActionTick += ProtoCrackRules.WarnFaceMs * 3; // T3 -> CK B8 SET DIRECTION TO CHECKUP (the boss)
                    o.Direction = EldirPx(Boss.Position).x >= EldirPx(o.Position).x ? 1 : -1;
                }
            }

            if (life > (o.Required + ProtoCrackRules.WarnPostMs) * 3)
            {
                o.Active = false; // T2 [CHECK TIME] Warning_Time + 200 -> Popup2End + DESTROY
            }
        }
    }
}
