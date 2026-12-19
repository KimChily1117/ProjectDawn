#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v185: Eldir phase 1's source normal attack 24 (group Pop_Up, .mob cooltime 22000 ms, Action.lua bundle 4 first half).
    // Source (Research/eldir-ai-20261111/eldir-actions-dump.txt, eldir-objects-dump.txt; reference 1IS47DG3Rcg 11:33-11:46):
    //   Attack_6_Pop_Up_0  Normal_Casting_0.ani; [SET DIRECTION] TO TARGET. Frame 10 (1200 ms):
    //       c:Pattern_Order != 6 -> Pattern_Order = 6, [SET GROUP ACTION] Hook_Air 0   (Hook_Air_Start 930 ms -> Hook_Air_Move behaviour 6:
    //         500 px/s to (rs(mapCenterX, +300, -300), Map_End_U_Y) at height 120 -> Hook_Air_End frame 6 (730 ms) -> Pop_Up 0 again)
    //       c:Pattern_Order == 6 -> Pop_Up 1
    //   Attack_6_Pop_Up_1  SuperGun_Casting_0.ani (frame 5 -> frame 2, loop); Pop_Up_Type = rr(0,3); makers (109121966 pop_up_maker):
    //       type 0 (Straight, 12): at 150 ms  (Map_End_L_X, Map_End_D_Y - 250) facing right, (Map_End_R_X, -240 + 150) facing left
    //       type 1 (Up, 10):       at 0 and 150 ms  (L_X + 420 k, -240) right, (R_X - 420 k, -240) left
    //       type 2 (Lean, 12):     at 0, 150, 300 ms  (L_X + 420 k, D_Y) right angle -45, (R_X - 420 k, -240) left angle 45
    //       type 3 (Circle, 5):    at 150 ms  (centre + 400, centreY + rr(100,300)), (centre - 400, centreY - rr(100,300)), angle rr(0,360)
    //       every maker gets Red_Change_Enable 1; Popup_End [CHECK TIME] 3000 -> Pop_Up 2
    //   pop_up_maker: a blue wide popup (109121967) at its own place, then every 150 ms one step while Pop_Up_Create > 0:
    //       Straight  x += rr(240,250) -> blue wide (red arg) at (x, rr(-50,50)), rs: switch to / stay off the other step;
    //                 x += rr(140,150) -> blue high (109121968) at (x, rr(-50,50)), rs: switch back / stay
    //       Up        y += rr(70,80) -> blue wide at (rr(-120,120), y);  y += rr(140,150) -> blue high   (its first popup has no red arg)
    //       Lean      (x, y) += 1.5 (Width cos a, Height sin a) -> blue wide;  (x, y) += 1.5 (Height cos a, Width sin a) -> blue high
    //       Circle    Width += rr(140,150) -> four popups on a circle of that radius ([Y AXIS RATE] 0.8, from the angle): rs high / wide
    //       gone when the count is used up or after 5000 ms.
    //   blue wide (N_0): 100 ms, Popup1Start (frame 11 = 550 ms) -> loop; with the red arg gacha(60): Popup1GlitchLoop 550 ms -> a red popup
    //       (109121964) at the same place, itself Popup1End.   blue high (N_1): Popup3Start -> loop (nothing else).
    //   red: Popup2Start -> loop: [CHECK TIME] 150 a player's damage box in [RECT INFO] 280 x 160 [POS OFFSET] -140 0 -> Popup2GlitchLoop
    //       550 ms -> Popup2Exp: frames 0-4 (250 ms) hit in that rect (Normal_Damage.atk), gone at the animation's end (680 ms).
    //   Attack_6_Pop_Up_2  SuperGun_Casting_2.ani, frame 6 (1100 ms) -> Pop_Up 3
    //   Attack_6_Pop_Up_3  SuperGun_Aim.ani: pop_up_aim (109121965) at Eldir (-10, 0, 96); one random player gets the 4000 ms TARGET CASTING
    //       and the pop_up_target mark; [CHECK TIME] 4000 -> Pop_Up 4
    //   pop_up_aim: Start (frame 14 = 700 ms) -> Loop: homing on the marked player ([HOMING VELOCITY] 300 50, [HOMING TIME] 4000) ->
    //       Shot (set by Pop_Up_4 frame 2): frames 9-13 (470-750 ms) RECT 100 x 100 hit (Normal_Damage.atk) and popups in it -> their Exp;
    //       frame 9: radial_pulse (109121956; scale 1, radius 160, 1000 ms, loop on) and four screen_slash (109127647; 2060 x 20, 2000 ms):
    //       two along x (100 px in front, facing right / left), two turned 90 degrees; at their end they hit (Slash.atk) and every popup
    //       whose damage box they cross goes to its Exp. Frame 13 -> End.
    //   Attack_6_Pop_Up_4  SuperGun_Shot.ani: frame 2 (300 ms) the aim's Shot; frame 5 (750 ms) -> Pop_Up 5
    //   Attack_6_Pop_Up_5  SuperGun_Reload.ani (3280 ms): frame 1 (100 ms) makers destroyed, frame 16 (3080 ms) every popup -> its End,
    //       frame 17 (3180 ms) [RESTART COOLTIME] 24.
    //   popup damage boxes (ANI [DAMAGE BOX] x y z w d h): wide / red -131 -5 -72 262 10 145, high -73 -5 -132 143 10 261.
    //   v186 correction: neutralize.act / groggy.act / lesser_groggy.act / stack_groggy.act create object_remover (490018032), whose
    //   list holds the makers, the three popups, the crosshair, the radial pulse and the screen slashes: all destroyed at once (v185
    //   wrongly kept them). Scan_Survival's own scripts also end every crosshair (Scan_Survival_3) and send the blue popups to their
    //   Exp (Scan_Survival_4 frame 17).
    // c:Pattern_Order: 6 from this attack and never reset by it; neutralize.act and the ends of D_L / D_A / T_Pulse / Scan_Survival
    //   write 0, D_M's start writes 4. The attacks that are not built still leave their value here when they are picked (8, 19, 20 -> 0,
    //   14 -> 4), so that this attack's first pass happens as often as the scripts say.
    //   NOT applied (it would change Build_Up, which this round keeps as it is): Hook_Air_Move / Hook_Air_End branch on c:Pattern_Order,
    //   so a Build_Up that takes its Hook_Air path while the order is 6 flies to the top and goes on into Pop_Up 0.
    // Readings that are not certain (marked in the evidence table):
    //   * [CHECK TIME] N without [REPEAT] = every N ms (the project's reading since the Anima work; the reference shows the popups
    //     arriving one after another over about a second, not at once);
    //   * cos(radianToDegree(a)) taken as cos of a degrees; "o:R_PopUp_Y -250" / "o:L_PopUp_Y +150" taken as one y expression;
    //   * the rect of [CHECK RECT INTERSECTION TO DAMAGEBOX] starts at [POS OFFSET] and is centred across (280 x 160 at -140 = the popup's
    //     own outline); a player is taken as its floor point;
    //   * the crosshair's homing = straight at 300 px/s on the map (the reading Scan_Survival already uses; in the reference it stays on
    //     a running player);
    //   * the radial pulse ends 1000 + 1000 ms after the shot (its second [CHECK TIME] counted from being switched on; the reference
    //     shows the ring for at least 1.7 s);
    //   * the cooltime also starts when the attack is chosen (as Build_Up); Eldir's facing = towards the closest player;
    //   * popups that can neither be seen nor touch the floor (outside x -200..1770, y -160..760) are not created.
    // Not built: the TARGET CASTING screen gauge, sounds, hard-difficulty burst shots (normal difficulty only).
    public static class EldirPopRules
    {
        public const int CastMs = 1200,
            HookStartMs = 930,
            HookEndMs = 730,
            DeployMs = 3000,
            Cast2Ms = 1100,
            AimMs = 4000,
            ShotMs = 750,
            AimShotMs = 300,
            ReloadMs = 3280,
            ReloadMakerMs = 100,
            ReloadPopEndMs = 3080,
            ReloadCoolMs = 3180;
        public const float FlySpeed = 500f, HookHeight = 120f, SideX = 300f, NextX = 420f;
        public const int StepTicks = 9, MakerLifeTicks = 300;
        //  first evaluated), fires on the first frame whose elapsed time is MORE than 150 ms and then adds 150 ms to the base; the base is
        //  not reset while the trigger is switched off, so a trigger switched on again fires frame after frame until it has caught up.
        //  Units of 1/3 ms: one 60 Hz tick = 50, 150 ms = 450.
        public const int TickUnits = 50, CheckUnits = 450;

        //  getX / getY point. Map px.
        public static bool AimRect(Vector2 aimPx, Vector2 pointPx)
        {
            float ux = -aimPx.x, uy = -aimPx.y, l = (float)Math.Sqrt(ux * ux + uy * uy);

            if (l < .001f)
            {
                return false;
            }

            ux /= l;
            uy /= l;
            float dx = pointPx.x - aimPx.x, dy = pointPx.y - aimPx.y, along = dx * ux + dy * uy, across = -dx * uy + dy * ux;
            return along >= -.5f
                && along <= AimHalf * 2 + .5f
                && Math.Abs(across) <= AimHalf + .5f; // half a px of slack: the engine works on whole px (a crosshair standing on its target counts)
        }
        public const int BaseTicks = 6,
            StartTicks = 33,
            GlitchTicks = 33,
            ExpHitTicks = 15,
            ExpTicks = 41,
            EndTicks = 32,
            RedCheckTicks = 9,
            RedPercent = 60;
        public const float Width = 140f, Height = 80f, BoxWideX = 131f, BoxHighX = 73f, BoxY = 5f;
        public const int AimStartTicks = 42,
            AimHomeTicks = 240,
            AimShotTick = 28,
            AimShotEndTick = 44,
            AimHitToTick = 45,
            AimEndTicks = 51,
            PulseTicks = 120;
        public const float AimSpeed = 300f,
            AimHalf = 50f,
            AimZ = 96f,
            AimOffsetX = -10f,
            SlashLength = 2060f,
            SlashWidth = 20f,
            SlashOffset = 100f,
            RadialRadius = 160f;
        public const float PopBonus = 250f, ShotBonus = 250f, SlashBonus = 105f;
        public const float ViewMinX = -200f, ViewMaxX = 1770f, ViewMinY = -160f, ViewMaxY = 760f;

        // popup kinds: 0 red, 1 blue wide, 2 blue high; half extents of the player / hit rect in map px
        public static float RectHalfX(int kind) => kind == 2 ? Height : Width;

        public static float RectHalfY(int kind) => kind == 2 ? Width : Height;

        public static float BoxHalfX(int kind) => kind == 2 ? BoxHighX : BoxWideX;
    }

    public partial class RaidSimulation
    {
        public const string EldirPuClock = "EldirPuClock",
            EldirPopExp = "EldirPopExp",
            EldirPopShot = "EldirPopShot",
            EldirPopSlash = "EldirPopSlash",
            EldirPopRadial = "EldirPopRadial";
        // boss action of the running Pop_Up: 1 Pop_Up_0 (first pass), 2 Hook_Air_Start, 3 Hook_Air_Move, 4 Hook_Air_End, 5 Pop_Up_0,
        //  6 Pop_Up_1, 7 Pop_Up_2, 8 Pop_Up_3, 9 Pop_Up_4, 10 Pop_Up_5 (0 = none). Checkpointed with the type and c:Pattern_Order.
        public int EldirPuPhase, EldirPuPhaseTick, EldirPuType, EldirPuFacing = 1, EldirPatternOrder;
        public Vector2 EldirPuDest;

        static bool EldirPopKind(NabelObjectiveKind k) => k == NabelObjectiveKind.EldirPopMaker
            || k == NabelObjectiveKind.EldirPopScreen
            || k == NabelObjectiveKind.EldirPopAim;

        void EldirPuSetPhase(int phase, float seconds)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirPuClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirPuPhase = phase;
            EldirPuPhaseTick = TickIndex;

            if (phase == 0)
            {
                return;
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, seconds, .02f, .02f, 0, EldirPuClock);
            clock.SourceAction = phase;
            clock.Facing = EldirPuFacing;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
        }

        void BeginEldirPopUp()
        {
            EldirNormalAttack = 24;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[8] = TickIndex + MsTicks(EldirNormalCooltimeMs[8]); // the cooltime starts with the attack (reading, as Build_Up)
            var target = ClosestAlivePlayer();
            EldirPuFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirPopRules.CastMs / 1000f;
            Boss.PatternName = "연구소장 엘디르 · 팝업 (붉은 창을 밟지 말고 조준 사격과 십자 선을 피하기)";
            EldirPuSetPhase(EldirPatternOrder == 6 ? 5 : 1, EldirPopRules.CastMs / 1000f);
            Emit("EldirPopUpAttack", Boss.Position, EldirPuPhase, -1);
        }

        void EldirPuEnd()
        {
            EldirPuSetPhase(0, 0);
            EldirNormalAttack = -1;
            EldirNormalUntil = TickIndex;
        }

        void UpdateEldirPopUpAttack()
        {
            if (!IsNabel)
            {
                return;
            }

            bool here = NabelStage == 1 && NabelBossPhase == 1 && Boss.Hp > 0 && Mode == EncounterMode.Fighting;

            if (!here)
            {
                if (EldirNormalAttack == 24)
                {
                    EldirPuEnd();
                }

                EldirRemovePop();
                return;
            } // [destroy condition] parent dead
            if (Boss.StaggerTime > 0 || NabelMechanicKind >= 0 || NabelMechanicVulnerable)
            {
                EldirPatternOrder = 0; // neutralize.act, the mains' ends
            }

            if (Boss.StaggerTime > 0 || NabelMechanicVulnerable)
            {
                if (EldirNormalAttack == 24)
                {
                    EldirPuEnd();
                }

                EldirRemovePop();
                return;
            } // object_remover
            if (NabelMechanicKind == 10)
            { // leftovers of a cut Pop_Up, as Scan_Survival's own scripts treat them
                int scan = TickIndex - NabelMechanicStartTick;

                // attack_8_scan_survival_3 [ON SET ACTION]: every pop_up_aim -> its End (Sniper_Clear)
                if (scan == EldirNumberRules.LoopEndTicks)
                {
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.EldirPopAim && o.State <= 1)
                        {
                            EldirState(o, 3);
                        }
                    }
                }

                // attack_8_scan_survival_4 [FRAME] 17: the blue popups (109121967 / 109121968) -> their Exp
                if (scan == EldirNumberRules.GunStartTicks + EldirNumberRules.GunKillTicks)
                {
                    foreach (var o in EldirObjects.Where(o => o.Active && o.Kind == NabelObjectiveKind.EldirPopScreen && o.Variant != 0)
                        .ToArray())
                    {
                        EldirPopExplode(o);
                    }
                }
            }

            UpdateEldirPopObjects();

            if (EldirNormalAttack != 24)
            {
                return;
            }

            if (Boss.StaggerTime > 0 || NabelMechanicVulnerable || NabelMechanicKind >= 0)
            {
                EldirPuEnd();
                return;
            } // a main cut the action
            int age = TickIndex - EldirPuPhaseTick;

            switch (EldirPuPhase)
            {
                case 1:
                    if (age >= MsTicks(EldirPopRules.CastMs))
                    {
                        EldirPatternOrder = 6;
                        EldirPuSetPhase(2, EldirPopRules.HookStartMs / 1000f);
                    }
                    return;
                case 2:
                    if (age >= MsTicks(EldirPopRules.HookStartMs))
                    {
                        int pick = (int)(NextRandom() % 3u); // rs(mapCenterX(), mapCenterX() + 300, mapCenterX() - 300)
                        EldirPuDest = EldirMap(
                            EldirCentreX + (pick == 0 ? 0 : pick == 1 ? EldirPopRules.SideX : -EldirPopRules.SideX),
                            EldirRoomMinY);
                        EldirPuSetPhase(3, 60f);
                    }
                    return;
                case 3:
                    {
                        var a = EldirPx(Boss.Position);
                        var b = EldirPx(EldirPuDest);
                        float dx = b.x - a.x,
                            dy = b.y - a.y,
                            len = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirPopRules.FlySpeed * FixedStep;

                        if (len > step)
                        {
                            Boss.Position = EldirMap(a.x + dx / len * step, a.y + dy / len * step);
                            return;
                        }

                        Boss.Position = EldirPuDest;
                        EldirPuSetPhase(4, EldirPopRules.HookEndMs / 1000f);
                        return;
                    }
                case 4:
                    if (age >= MsTicks(EldirPopRules.HookEndMs))
                    {
                        var target = ClosestAlivePlayer();
                        EldirPuFacing = target != null && target.Position.x < Boss.Position.x
                            ? -1
                            : 1; // Pop_Up_0 again: [SET DIRECTION] TO TARGET
                        EldirPuSetPhase(5, EldirPopRules.CastMs / 1000f);
                    }
                    return;
                case 5:
                    if (age >= MsTicks(EldirPopRules.CastMs))
                    {
                        EldirPuType = EldirRrF(0, 3);
                        EldirPuSetPhase(6, EldirPopRules.DeployMs / 1000f);
                        EldirPuDeploy(0);
                        Emit("EldirPopUpType", Boss.Position, EldirPuType, -1);
                    }
                    return;
                case 6:
                    if (age > 0)
                    {
                        EldirPuDeploy(age);
                    }

                    if (age >= MsTicks(EldirPopRules.DeployMs))
                    {
                        EldirPuSetPhase(7, EldirPopRules.Cast2Ms / 1000f);
                    }

                    return;
                case 7:
                    if (age >= MsTicks(EldirPopRules.Cast2Ms))
                    {
                        EldirPuSetPhase(8, EldirPopRules.AimMs / 1000f);
                        var who = EldirRandomPlayer(); // [GET TARGET RANDOM] 1
                        var b = EldirPx(Boss.Position);
                        var aim = EldirSpawn(
                            NabelObjectiveKind.EldirPopAim,
                            EldirMap(b.x + EldirPopRules.AimOffsetX * EldirPuFacing, b.y),
                            who != null ? who.Id : -1);
                        aim.State = 0;
                        aim.NextActionTick = -1;
                        Emit("EldirPopUpAim", aim.Position, aim.OwnerId, aim.OwnerId);
                    }
                    return;
                case 8:
                    if (age >= MsTicks(EldirPopRules.AimMs))
                    {
                        EldirPuSetPhase(9, EldirPopRules.ShotMs / 1000f);
                    }

                    return;
                case 9:
                    if (age == MsTicks(EldirPopRules.AimShotMs))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.EldirPopAim && o.State < 2)
                            {
                                EldirPopAimShot(o);
                            }
                        }
                    }

                    if (age >= MsTicks(EldirPopRules.ShotMs))
                    {
                        EldirPuSetPhase(10, EldirPopRules.ReloadMs / 1000f);
                    }

                    return;
                case 10:
                    if (age == MsTicks(EldirPopRules.ReloadMakerMs))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Kind == NabelObjectiveKind.EldirPopMaker)
                            {
                                o.Active = false;
                            }
                        }
                    }

                    if (age == MsTicks(EldirPopRules.ReloadPopEndMs))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.EldirPopScreen && o.State < 4)
                            {
                                EldirState(o, 5);
                            }
                        }
                    }

                    if (age == MsTicks(EldirPopRules.ReloadCoolMs))
                    {
                        EldirNormalReady[8] = TickIndex + MsTicks(EldirNormalCooltimeMs[8]);
                    }

                    if (age >= MsTicks(EldirPopRules.ReloadMs))
                    {
                        EldirPuEnd();
                    }

                    return;
            }
        }

        // Pop_Up_1's maker triggers ([CHECK TIME EX] 150): ticks from the action's start
        void EldirPuDeploy(int age)
        {
            int s = EldirPopRules.StepTicks;
            float l = EldirRoomMinX, r = EldirRoomMaxX, d = EldirRoomMaxY, top = -240f;

            switch (EldirPuType)
            {
                case 0:
                    if (age == s)
                    {
                        EldirPopMaker(l, d - 250f, 1, 0, 0, 12);
                        EldirPopMaker(r, top + 150f, -1, 0, 0, 12);
                    }
                    return;
                case 1:
                    if (age == 0 || age == s)
                    {
                        float k = age == 0 ? 0 : EldirPopRules.NextX;
                        EldirPopMaker(l + k, top, 1, 1, 0, 10);
                        EldirPopMaker(r - k, top, -1, 1, 0, 10);
                    }
                    return;
                case 2:
                    if (age == 0 || age == s || age == 2 * s)
                    {
                        float k = age / s * EldirPopRules.NextX;
                        EldirPopMaker(l + k, d, 1, 2, -45, 12);
                        EldirPopMaker(r - k, top, -1, 2, 45, 12);
                    }
                    return;
                default:
                    if (age == s)
                    {
                        EldirPopMaker(EldirCentreX + 400f, EldirCentreY + EldirRrF(100, 300), 1, 3, EldirRrF(0, 360), 5);
                        EldirPopMaker(EldirCentreX - 400f, EldirCentreY - EldirRrF(100, 300), -1, 3, EldirRrF(0, 360), 5);
                    }
                    return;
            }
        }

        // maker: Variant type (0 Straight, 1 Up, 2 Lean, 3 Circle), Direction, Progress angle, Counter popups left, TrackingOffset the running
        //  (Pop_Up_X, Pop_Up_Y) in map px, Required 0 / 1 = which of its two steps is switched on, StartHeight the circle's radius.
        //  v187: NextActionTick = step 1's [CHECK TIME] base, StateStartTick = step 2's, both in 1/3 ms from SpawnTick; State 1 = step 2 has
        //  been evaluated (its base is set).
        void EldirPopMaker(float x, float y, int dir, int type, int angle, int count)
        {
            var m = EldirSpawn(NabelObjectiveKind.EldirPopMaker, EldirMap(x, y), -1);
            m.Variant = type;
            m.Direction = dir;
            m.Progress = angle;
            m.Counter = count;
            m.Required = 0;
            m.TrackingOffset = default(Vector2);
            m.StartHeight = EldirPopRules.Width;
            m.NextActionTick = 0;
            m.StateStartTick = 0;
            m.State = 0;
            EldirPopScreen(x, y, 1, type == 1 ? 0 : 1);
        }

        NabelObjective EldirPopScreen(float x, float y, int kind, int red)
        {
            if (x < EldirPopRules.ViewMinX || x > EldirPopRules.ViewMaxX || y < EldirPopRules.ViewMinY || y > EldirPopRules.ViewMaxY)
            {
                return null;
            }

            var s = EldirSpawn(NabelObjectiveKind.EldirPopScreen, EldirMap(x, y), -1);
            s.Variant = kind;
            s.Progress = red;
            s.State = 0;
            return s;
        }

        void UpdateEldirPopMaker(NabelObjective m)
        {
            if (TickIndex - m.SpawnTick >= EldirPopRules.MakerLifeTicks)
            {
                m.Active = false;
                return;
            }

            int now = (TickIndex - m.SpawnTick) * EldirPopRules.TickUnits;

            if (m.Counter < 1)
            {
                if (now % EldirPopRules.CheckUnits == EldirPopRules.TickUnits)
                {
                    m.Active = false;
                }

                return;
            } // [CHECK TIME] 150, Pop_Up_Create < 1: DESTROY
              // the triggers in the script's order; a step switched on by the other one is looked at in the same pass (assumed: the engine's
              //  order of a same-frame switch is not confirmed -- one tick either way)
            if (m.Required == 0 || m.Variant == 3)
            {
                if (now - m.NextActionTick > EldirPopRules.CheckUnits)
                {
                    m.NextActionTick += EldirPopRules.CheckUnits;
                    EldirPopMakerStep(m);
                }

                if (m.Required == 0 || m.Variant == 3 || m.Counter < 1)
                {
                    return;
                }
            }

            if (m.State == 0)
            {
                m.State = 1;
                m.StateStartTick = now;
                return;
            } // step 2's first evaluation: its base
            if (now - m.StateStartTick > EldirPopRules.CheckUnits)
            {
                m.StateStartTick += EldirPopRules.CheckUnits;
                EldirPopMakerStep(m);
            }
        }

        void EldirPopMakerStep(NabelObjective m)
        {
            var o = EldirPx(m.Anchor);
            float x = m.TrackingOffset.x, y = m.TrackingOffset.y;
            bool first = m.Required == 0, toggle = NextRandom() % 2u == 0; // rs(1,2) / rs(3,4)
            m.Counter--;

            switch (m.Variant)
            {
                case 0:
                    x += first ? EldirRrF(240, 250) : EldirRrF(140, 150);
                    EldirPopScreen(o.x + m.Direction * x, o.y + EldirRrF(-50, 50), first ? 1 : 2, first ? 1 : 0);
                    break;
                case 1:
                    y += first ? EldirRrF(70, 80) : EldirRrF(140, 150);
                    EldirPopScreen(o.x + m.Direction * EldirRrF(-120, 120), o.y + y, first ? 1 : 2, first ? 1 : 0);
                    break;
                case 2:
                    {
                        double a = m.Progress * Math.PI / 180;
                        float w = EldirPopRules.Width * 1.5f, h = EldirPopRules.Height * 1.5f;
                        x += (float)((first ? w : h) * Math.Cos(a));
                        y += (float)((first ? h : w) * Math.Sin(a));
                        EldirPopScreen(o.x + m.Direction * x, o.y + y, first ? 1 : 2, 1);
                        break;
                    }
                default:
                    {
                        m.StartHeight += EldirRrF(140, 150);

                        for (int k = 0; k < 4; k++)
                        {
                            double a = (m.Progress + 90 * k) * Math.PI / 180;
                            EldirPopScreen(
                                o.x + m.Direction * (float)(m.StartHeight * Math.Cos(a)),
                                o.y + (float)(m.StartHeight * .8 * Math.Sin(a)),
                                toggle ? 2 : 1,
                                1);
                        }

                        m.TrackingOffset = new Vector2(x, y);
                        return;
                    } // one trigger only: nothing to switch
            }

            m.TrackingOffset = new Vector2(x, y);

            if (toggle)
            {
                m.Required = first ? 1 : 0;
            }
        }

        bool EldirPopPlayerIn(NabelObjective s)
        {
            var c = EldirPx(s.Position);
            float hx = EldirPopRules.RectHalfX(s.Variant), hy = EldirPopRules.RectHalfY(s.Variant);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                var q = EldirPx(p.Position);

                if (Math.Abs(q.x - c.x) <= hx && Math.Abs(q.y - c.y) <= hy)
                {
                    return true;
                }
            }

            return false;
        }

        // [SET CUSTOM ACTION] 3: Popup*Exp (frames 0-4 hit in the popup's rect)
        void EldirPopExplode(NabelObjective s)
        {
            if (!s.Active || s.State >= 4)
            {
                return;
            }

            EldirState(s, 4);
            float end = 0;
            var z = Box(
                s.Position,
                new Vector2(EldirPopRules.RectHalfX(s.Variant) / EldirPxX, EldirPopRules.RectHalfY(s.Variant) / EldirPxY),
                0,
                EldirPopRules.ExpHitTicks * FixedStep,
                (EldirPopRules.ExpTicks - EldirPopRules.ExpHitTicks) * FixedStep,
                Bonus(EldirPopRules.PopBonus),
                EldirPopExp);
            z.SourceAction = s.Variant;
            AddEnemy(z, 0, ref end);
            z.RoomId = BossRoom;
        }

        // popup states: 0 base, 1 start, 2 loop, 3 glitch, 4 exp, 5 end
        void UpdateEldirPopScreen(NabelObjective s)
        {
            int age = EldirAge(s);

            switch (s.State)
            {
                case 0:
                    if (s.Variant != 1 || age >= EldirPopRules.BaseTicks)
                    {
                        EldirState(s, 1);
                    }

                    return;
                case 1:
                    if (age < EldirPopRules.StartTicks)
                    {
                        return;
                    }

                    EldirState(s, 2);
                    if (s.Variant == 1 && s.Progress == 1 && NextRandom() % 100u < EldirPopRules.RedPercent)
                    {
                        EldirState(s, 3); // gacha(0,60,1,40)
                    }

                    return;
                case 2:
                    if (s.Variant == 0 && age > 0 && age % EldirPopRules.RedCheckTicks == 0 && EldirPopPlayerIn(s))
                    {
                        EldirState(s, 3);
                    }

                    return;
                case 3:
                    if (age < EldirPopRules.GlitchTicks)
                    {
                        return;
                    }

                    if (s.Variant == 1)
                    {
                        var c = EldirPx(s.Position);
                        EldirPopScreen(c.x, c.y, 0, 0);
                        EldirState(s, 5);
                    }
                    else
                    {
                        EldirPopExplode(s);
                    }

                    return;
                case 4:
                    if (age >= EldirPopRules.ExpTicks)
                    {
                        s.Active = false;
                    }

                    return;
                default:
                    if (age >= EldirPopRules.EndTicks)
                    {
                        s.Active = false;
                    }

                    return;
            }
        }

        void EldirPopAimShot(NabelObjective aim)
        {
            EldirState(aim, 2);
            float end = 0;
            // v187: the hit area is EldirPopRules.AimRect from shot.Offset (toward the map point (0, 0)); see Intersects
            var shot = Box(
                aim.Position,
                new Vector2(EldirPopRules.AimHalf / EldirPxX, EldirPopRules.AimHalf / EldirPxY),
                EldirPopRules.AimShotTick * FixedStep,
                (EldirPopRules.AimHitToTick - EldirPopRules.AimShotTick) * FixedStep,
                .1f,
                Bonus(EldirPopRules.ShotBonus),
                EldirPopShot);
            shot.Offset = aim.Position;
            AddEnemy(shot, 0, ref end);
            shot.RoomId = BossRoom;
            Emit("EldirPopUpShot", aim.Position, aim.OwnerId, -1);
        }

        // crosshair states: 0 Start, 1 Loop (homing), 2 Shot, 3 End, 4 gone but waiting for its pulses' end (NextActionTick)
        void UpdateEldirPopAim(NabelObjective aim)
        {
            int age = EldirAge(aim);

            if (aim.NextActionTick >= 0 && TickIndex == aim.NextActionTick)
            {
                EldirPopPulseEnd(aim);
            }

            switch (aim.State)
            {
                case 0:
                    if (age >= EldirPopRules.AimStartTicks)
                    {
                        EldirState(aim, 1);
                    }

                    return;
                case 1:
                    {
                        if (age >= EldirPopRules.AimHomeTicks)
                        {
                            return;
                        }

                        PlayerState p = null;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            if (Players[i].Id == aim.OwnerId && Players[i].Hp > 0 && !Players[i].Departed)
                            {
                                p = Players[i];
                                break;
                            }
                        }

                        if (p == null)
                        {
                            return;
                        }

                        float dx = (p.Position.x - aim.Position.x) * EldirPxX,
                            dy = (p.Position.y - aim.Position.y) * EldirPxY,
                            dist = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirPopRules.AimSpeed * FixedStep;

                        if (dist > .001f)
                        {
                            float k = Math.Min(1f, step / dist);
                            aim.Position += new Vector2(dx * k / EldirPxX, dy * k / EldirPxY);
                        }

                        return;
                    }
                case 2:
                    if (age == EldirPopRules.AimShotTick)
                    { // frame 9: the pulses (Pattern_Order != 8), and the popups under the crosshair
                        float end = 0;
                        var c = EldirPx(aim.Position);
                        var ring = Ellipse(
                            aim.Position,
                            new Vector2(
                                EldirPopRules.RadialRadius / EldirPxX,
                                EldirPopRules.RadialRadius * EldirBuildRules.Depth / EldirPxY),
                            EldirPopRules.PulseTicks * FixedStep,
                            FixedStep * 3,
                            .72f,
                            Bonus(EldirPopRules.SlashBonus),
                            EldirPopRadial);
                        ring.SourceAction = EldirRrF(0, 360);
                        AddEnemy(ring, 0, ref end);
                        ring.RoomId = BossRoom;

                        for (int k = 0; k < 4; k++)
                        {
                            bool along = k < 2;
                            float side = k % 2 == 0 ? 1 : -1;
                            var z = Box(along ? EldirMap(c.x + side * EldirPopRules.SlashOffset, c.y) : aim.Position,
                             along
                                 ? new Vector2(EldirPopRules.SlashLength * .5f / EldirPxX, EldirPopRules.SlashWidth * .5f / EldirPxY)
                                 : new Vector2(EldirPopRules.SlashWidth * .5f / EldirPxX, EldirPopRules.SlashLength * .5f / EldirPxY),
                             EldirPopRules.PulseTicks * FixedStep, FixedStep * 3, .54f, Bonus(EldirPopRules.SlashBonus), EldirPopSlash);
                            z.SourceAction = along ? 0 : 1;
                            z.Facing = side > 0 ? 1 : -1;
                            z.Offset = aim.Position;
                            AddEnemy(z, 0, ref end);
                            z.RoomId = BossRoom;
                        }

                        aim.NextActionTick = TickIndex + EldirPopRules.PulseTicks;
                    }
                    if (age == EldirPopRules.AimShotTick || age == EldirPopRules.AimShotEndTick)
                    { // [FRAME] 9 13: popups in RECT 100 x 100
                        var c = EldirPx(aim.Position);

                        foreach (var s in EldirObjects.Where(o => o.Active && o.Kind == NabelObjectiveKind.EldirPopScreen).ToArray())
                        {
                            var q = EldirPx(s.Position);

                            if (EldirPopRules.AimRect(c, q))
                            {
                                EldirPopExplode(s);
                            }
                        } // v187
                    }
                    if (age >= EldirPopRules.AimShotEndTick)
                    {
                        EldirState(aim, 3);
                    }

                    return;
                case 3:
                    if (age >= EldirPopRules.AimEndTicks)
                    {
                        if (aim.NextActionTick > TickIndex)
                        {
                            EldirState(aim, 4);
                        }
                        else
                        {
                            aim.Active = false;
                        }
                    }
                    return;
                default:
                    if (TickIndex >= aim.NextActionTick)
                    {
                        aim.Active = false;
                    }

                    return;
            }
        }

        // Radial_Pulse_End / Screen_Slash_End: every popup whose damage box they cross -> its Exp (the players are hit by the zones)
        void EldirPopPulseEnd(NabelObjective aim)
        {
            var c = EldirPx(aim.Position);
            float half = EldirPopRules.SlashLength * .5f, w = EldirPopRules.SlashWidth * .5f;

            foreach (var s in EldirObjects.Where(o => o.Active && o.Kind == NabelObjectiveKind.EldirPopScreen).ToArray())
            {
                var q = EldirPx(s.Position);
                float bx = EldirPopRules.BoxHalfX(s.Variant), by = EldirPopRules.BoxY, dx = Math.Abs(q.x - c.x), dy = Math.Abs(q.y - c.y);
                bool along = dy <= w + by
                    && (Math.Abs(q.x - (c.x + EldirPopRules.SlashOffset)) <= half + bx || Math.Abs(q.x - (c.x - EldirPopRules.SlashOffset)) <= half + bx);
                bool across = dx <= w + bx && dy <= half + by;
                float ex = Math.Max(0, dx - bx), ey = Math.Max(0, dy - by);
                bool ring = ex * ex + ey * ey <= EldirPopRules.RadialRadius * EldirPopRules.RadialRadius;

                if (along || across || ring)
                {
                    EldirPopExplode(s);
                }
            }

            Emit("EldirPopUpPulse", aim.Position, 0, -1);
        }

        void UpdateEldirPopObjects()
        {
            int n = EldirObjects.Count;
            bool dead = false;

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!EldirPopKind(o.Kind))
                {
                    continue;
                }

                if (o.Active)
                {
                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.EldirPopMaker:
                            UpdateEldirPopMaker(o);
                            break;
                        case NabelObjectiveKind.EldirPopScreen:
                            UpdateEldirPopScreen(o);
                            break;
                        default:
                            UpdateEldirPopAim(o);
                            break;
                    }
                }

                if (!o.Active)
                {
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && EldirPopKind(o.Kind));
            }
        }

        void EldirRemovePop()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (EldirPopKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => EldirPopKind(o.Kind));
            }

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var t = Zones[i].Tag;

                if (t == EldirPopExp || t == EldirPopShot || t == EldirPopSlash || t == EldirPopRadial || t == EldirPuClock)
                {
                    RemoveZone(Zones[i]);
                }
            }
        }
    }
}
