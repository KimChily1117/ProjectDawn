using ProjectDawn.View;
using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v204: presentation of the prototype's (선각자 엘디르, Eldir phase 2) main pattern Frenzy "[3]. 최종 전투 모드, 가동 (악몽 구현화)" (server
    //  RaidSimulation.ProtoFrenzy.cs; spec Research/prototype-ai-20261115/FRENZY-SPEC.md 3-6 and 9-3). Draws only what the server syncs:
    //  the clock zone ProtoNsClock (SourceAction 130 + action: 131 Pre, 132 Start_1, 133 Loop, 134 Success, 135 Attack_Off, 136 Fail_0, 137 Fail_1;
    //  Facing; Offset = (boss z px, NUMBERSET on 1 / off 0); InnerRadius = the NUMBERSET value clamp(c:Frenzy_Count, 0, 20); RotationDegrees = the
    //  TARGET CASTING's remaining ms (-1 none); AngleDegrees = its state 0 none / 1 red 45000 / 2 paused grey / 3 green 15000; Age) and the
    //  EldirObjects kinds ProtoFz* of the room this client looks at (ViewedRoom; the four corner rooms 0 / 2 / 6 / 8 = maps 100012616 / 618 /
    //  622 / 624, drawn by DrawNabelFloor, RaidDemoApp.Nabel.cs). Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py
    //  Artifacts/proto-frenzy-20261116/stages.json, 81 stages, ids pfz_*; the groggy loop / end front + bottom are the v203 psd_gr_* stages of the
    //  (frenzy_last_0_00 f3-f10 x 13 -> 17040 ms, f11 at 16340; frenzyendcast_body / _bodyred f29-f49 x 3 -> 4600 ms, f50 at 4560; screen020;
    //  [LOOP END] 100 / 1000 sections of FrenzyEndCast_06 / _00, Hit_Stack and ArcSphere_Start_00 played only up to 10 s / 70 s -- their owners
    //  delete them earlier). Every placement is the act script's own [CREATE ANIMATION OBJECT] / [SUB ANI] (action/464620 / 464621 / 464648-464651,
    //  pobj/468432-468481).
    //   body     Pre frenzy_start_0 (1200 LOOP); Start_1 frenzystart_body + SUB _bodyred (layer 1); Loop frenzy_loop (no image: the boss is
    //            not drawn while the party is in the rooms); Success frenzy_last_0_00 + SUB _01 ("1 1": from body frame 1 = 200 ms, layer 1);
    //            Attack_Off the shared pns_body_off; Fail_0 frenzyendcast_body + SUB _bodyred; Fail_1 frenzyendlast_body + 13 SUB ANIs (layers -6..-1
    //            behind, 1..8 in front).
    //   boss fx  Start_1 f0 Glow005_00 (TARGET 0 1 60), f5 (1440) FrenzyStart_17 (0 1 0), f10 (2160) FrenzyStart_24 (0 1 0) / _04 (0 -1 0) /
    //            _Bottom (BOTTOM), T9 Wave024 (BOTTOM; no image in this install) at 2160 + 400 k; Success f0 IncomingEnd_04 (0 1 0) / _Bottom (BOTTOM),
    //            f2 (700) Groggy_Loop_Front_00 / _Bottom_00 until f11 (16340), then Groggy_End_Front_00 / _Bottom_00; Fail_0 f25 (1360)
    //            FrenzyEndCast_06 (0 1 0) / _00 (0 -1 0) until the action changes; Fail_1 f0 LastHitFront_00 (0 1 60) / LastHitBack_00 (0 -1 0,
    //            BOTTOM) / LastHitBack_08 (0 -1 0). Effects that do not follow stay where the boss was when the action began (Start_1 / Success /
    //            Fail_1 move nothing after their f0 except Success's 100 px back step, 0-700 ms).
    //   rooms    frenzy_manager (all its actions: BASE ANI Frenzy_BG = Black.img x 3, alpha 216, [layer level] -1) = the room's darkness, drawn
    //            first in the floor pass, with the usersight_shader's ScanMask (Scan_Shader.ani, POS -600 -200, following the player, FOLLOWING
    //            TARGET FLIP) cut out of it ([SET TARGET SHADER MASK DRAW OBJECT] OUT -> the manager) through EldirScan/MaskedPremul;
    //            BG_Red Frenzy_BG_1 at MAP (785, 200); frenzy_manager_grab (a finished room) Frenzy_BG + BG_Red, no mask (only the manager has one).
    //            usersight VerticalScan_00 + SUB _01 at the player (POS 0 0 MAP 0), the player's facing. nightmare: Chase -- nothing but
    //            ScanFootPrint_00 (BOTTOM, MAP 0) each time the synced FootPrint_Time_Current counter wraps to 0; Stay -- the pose Loop_Effect
    //            (Stay_0_00 / _02 / _04, Stay_1_00 / _02 / _04, Frenzy_Stay_0 near; TARGET 0 1 0, FOLLOW, FLIP, CREATE FADE IN / DELETE FADE OUT 200)
    //            + Glow_Effect (0 2 0) when Frenzy_Stay_0 starts; Attack_0 -- Frenzy_Attack_0 + SUB _0_0 at the nightmare (its dash is the server's
    //            position), f2 (580) PileBunkerStay_18 (0 1 0); Catch -- BoomRadial015_00 (0 2 0, COVER). catchtarget (CONTACT, z = its synced
    //            height): Catch_Loop TargetCircle_Start_00 (0..900), TargetCircle_Loop_00 + _StartWarning (900..2860), TargetCircle_Change_00
    //            (2860..), Catch_Attack TargetCircle_01. userstack: User_Grab ArcSphere_Start_00 (TARGET 0 1 60, follows, IS MOVE MAP: kept after the
    //            return) + Glow_Bottom_00 (BOTTOM, until the action changes). stayobject_grab: Glow_Bottom (BOTTOM) + Stay_{0|1}_D_00 / _02 / _04.
    //   HUD      proc B2 [NUMBERSET IMAGE DRAW START] (UI/background.ani = CountGauge.img plate + Dodge sub; value font_deco_1_medium 14 ->
    //            DNFForgedBlade-Medium as v133, RGB 255 81 77 -> gradation 255 122 81, outline, shadow) and [TARGET CASTING] 45000 (MonsterFace.img
    //            2544, red, REVERSE; B4 CHANGE TARGET CASTING INFO grey 150 / 75 / 75 paused) / Success f2 15000 green -- the v86 screen gauge parts.
    // Readings (not engine-confirmed, reported): the mask composition -- the darkness keeps alpha x (1 - ScanMask alpha) (ENGINE-Q6-GEOM 6a: the
    //  mask is registered on the manager in mode 2 = OUT and drawn before it; the stencil comparison direction and a soft vs. thresholded mask
    //  are unread -- the mask's own shape is the 525 px / +-60 deg sight cone, so "darkness outside the cone" is the only reading the data's
    //  geometry supports); the NUMBERSET plate / value position relative to the gauge is measured on the reference video (y5wM 20:42 / 20:48:
    //  the value's circle centre 64 x 7 DNF px right / above the gauge's top-left), not read from [POS] 20 0 / [GAUGE COORD] -20 -30 (their
    //  placement rule is unread, SD[미확인 5]); the plate's [SHADER EFFECT] HS 240 100 is not reproduced by the clip renderer (its ring keeps the
    //  image's own colour); the gauge [NAME]s 0x36e0fe7 / 0x299701d are unresolved -> "악몽 구현화" / "오류 복구" as the reference video shows
    //  (user caption-fallback rule 2026-11-09); NORMAL-layer passive objects (nightmares, researchers) in the cover pass, as v194-v203.
    // Not drawn (reported): FLASH SCREEN (Start_1 / Loop 40 s / Fail_0 / Reset / User_Grab), SCREEN EFFECT GLITCH, INOUT RADIAL BLUR, SHAKING,
    //  sounds, BGM; the SCREEN MODE animations (ScreenWarningPopup_07, Screen020_00, ScreenWarningEdgeGlow_00 at POS 500 300 SCREEN: the screen
    //  coordinate space is unread); the NOTICE banners (MonsterCutscene_*: their SPEECH strings are unresolved); the Attack_0 afterimages
    //  (Frenzy_Attack_0_Spectrum_0 / _1 every 50 ms: rs(1, 2) picks are not synced), Attack_Fail / Catch's Frenzy_Attack_Fail_{0|1|2}_0 (rs(0, 1, 2),
    //  not synced), Hit_Stack (z rr(40, 80), ROTATE rr(0, 360): not synced); frenzy_hitstack's "../Animation" ([미확인 14]); the cameras; the
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            const int PfzBase = ProtoFrenzyRules.SrcBase;
            static readonly string[] PfzFail1Back =
            {
                "pfz_body_fail1_00",
                "pfz_body_fail1_01",
                "pfz_body_fail1_02",
                "pfz_body_fail1_03",
                "pfz_body_fail1_04",
                "pfz_body_fail1_glow"
            },
             PfzFail1Front =
             {
                 "pfz_body_fail1_red",
                 "pfz_body_fail1_08",
                 "pfz_body_fail1_09",
                 "pfz_body_fail1_10",
                 "pfz_body_fail1_11",
                 "pfz_body_fail1_12",
                 "pfz_body_fail1_13",
                 "pfz_body_fail1_14"
             },
             PfzStayPose =
             {
                 "pfz_stay_0_00",
                 "pfz_stay_0_02",
                 "pfz_stay_0_04",
                 "pfz_stay_1_00",
                 "pfz_stay_1_02",
                 "pfz_stay_1_04",
                 "pfz_stay_near"
             },
             PfzGrabPose = { "pfz_sg_0_00", "pfz_sg_0_02", "pfz_sg_0_04", "pfz_sg_1_00", "pfz_sg_1_02", "pfz_sg_1_04" };
            static readonly string[] PfzCountText = PfzBuildCountText();

            static string[] PfzBuildCountText()
            {
                var t = new string[ProtoFrenzyRules.CountMax + 1];

                for (int i = 0; i < t.Length; i++)
                {
                    t[i] = i.ToString();
                }

                return t;
            }

            bool PfzClock(AttackZone c) => c != null && c.SourceAction > PfzBase && c.SourceAction <= PfzBase + 7;

            // ---------------- boss effects that stay where they were made: a = action, ms from its start; layer 0 BOTTOM, 1 behind (TARGET y < 0), 2 front
            struct PfzFx
            {
                public int A, Ms, Layer;
                public string Id;
                public float Z;
            }

            static PfzFx Pz(
                int a,
                int ms,
                string id,
                int layer,
                float z = 0) => new PfzFx { A = a, Ms = ms, Id = id, Layer = layer, Z = z };
            static readonly PfzFx[] PfzTable ={
   Pz(2,0,"pfz_fx_glow005",2,60),Pz(2,1440,"pfz_fx_start17",2),Pz(2,2160,"pfz_fx_start24",2),Pz(2,2160,"pfz_fx_start04",1),Pz(
       2,
       2160,
       "pfz_fx_startbottom",
       0),
   Pz(
       2,
       2160,
       "pfz_fx_wave024",
       0),Pz(2,2560,"pfz_fx_wave024",0),Pz(2,2960,"pfz_fx_wave024",0),Pz(2,3360,"pfz_fx_wave024",0),Pz(2,3760,"pfz_fx_wave024",0),
   Pz(4,0,"pfz_fx_incoming04",2),Pz(4,0,"pfz_fx_incomingbottom",0),
   Pz(7,0,"pfz_fx_lasthitfront",2,60),Pz(7,0,"pfz_fx_lasthitback00",0),Pz(7,0,"pfz_fx_lasthitback08",1)};
            int pfzActKey = int.MinValue;
            Vector2 pfzActPos;

            // where the boss stood when the running action began (first seen on this client)
            Vector2 PfzActionPos(AttackZone clock)
            {
                int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 8 + (clock.SourceAction - PfzBase);

                if (key != pfzActKey)
                {
                    pfzActKey = key;
                    pfzActPos = A.sim.Boss.Position;
                }

                return pfzActPos;
            }

            void PfzBossFx(AttackZone clock, int fromLayer, int toLayer)
            {
                if (A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                int a = clock.SourceAction - PfzBase;
                float age = clock.Age + A.PresentationExtrapolation();
                int face = clock.Facing < 0 ? -1 : 1;
                var at = PfzActionPos(clock);

                for (int i = 0; i < PfzTable.Length; i++)
                {
                    var e = PfzTable[i];

                    if (e.A != a || e.Layer < fromLayer || e.Layer > toLayer)
                    {
                        continue;
                    }

                    A.PnsOnce(e.Id, age - e.Ms / 1000f, A.ScreenAt(at, e.Z), face, 1);
                }

                if (a == 4)
                { // Success f2 Groggy_Loop (ID Groggy_Loop, deleted at f11), f11 Groggy_End -- the boss stands still from 700 ms
                    if (fromLayer <= 2 && toLayer >= 2)
                    {
                        PsdFollow(
                            "psd_gr_groggy_loop_front_00",
                            age,
                            ProtoFrenzyRules.SuccessGroggyAtMs,
                            ProtoFrenzyRules.SuccessEndMs,
                            0,
                            face);
                        PsdFollow("psd_gr_groggy_end_front_00", age, ProtoFrenzyRules.SuccessEndMs, int.MaxValue, 0, face);
                    }

                    if (fromLayer <= 0)
                    {
                        PsdFollow2(
                            "psd_gr_groggy_loop_bottom_00",
                            age,
                            ProtoFrenzyRules.SuccessGroggyAtMs,
                            ProtoFrenzyRules.SuccessEndMs,
                            face);
                        PsdFollow2("psd_gr_groggy_end_bottom_00", age, ProtoFrenzyRules.SuccessEndMs, int.MaxValue, face);
                    }
                }
                else if (a == 6)
                { // Fail_0 f25 FrenzyEnd_Cast (DESTROY WHEN ACTION CHANGE); the boss was teleported to the centre at f1
                    if (fromLayer <= 1 && toLayer >= 1)
                    {
                        PsdFollow("pfz_fx_endcast00", age, 1360, int.MaxValue, 0, face);
                    }

                    if (fromLayer <= 2 && toLayer >= 2)
                    {
                        PsdFollow("pfz_fx_endcast06", age, 1360, int.MaxValue, 0, face);
                    }
                }
            }
            // ---------------- the body (actor pass; called from DrawProtoNsBody for SourceAction 131..137) ----------------
            int pfzCapKey = -1, pfzCapSlot = -1;

            bool DrawProtoFzBody(AttackZone clock, int a)
            {
                if (a < 1 || a > 7)
                {
                    return false;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                float s = 1.05f;
                PfzBossFx(clock, 1, 1);

                switch (a)
                {
                    case 1:
                        A.AnimaClip("pfz_body_pre", age, body, s * face, s);
                        break;
                    case 2:
                        A.AnimaClip("pfz_body_start", age, body, s * face, s);
                        A.AnimaClip("pfz_body_start_red", age, body, s * face, s);
                        break;
                    case 3:
                        break; // frenzy_loop.ani: one frame without an image
                    case 4:
                        A.AnimaClip("pfz_body_success", age, body, s * face, s);
                        A.PnsOnce("pfz_body_success_1", age - .2f, body, s * face, s);
                        break;
                    case 5:
                        A.AnimaClip("pns_body_off", age, body, s * face, s);
                        break;
                    case 6:
                        A.AnimaClip("pfz_body_fail0", age, body, s * face, s);
                        A.AnimaClip("pfz_body_fail0_red", age, body, s * face, s);
                        break;
                    case 7:
                        for (int i = 0; i < PfzFail1Back.Length; i++)
                        {
                            A.PnsOnce(PfzFail1Back[i], age, body, s * face, s);
                        }

                        A.AnimaClip("pfz_body_fail1", age, body, s * face, s);
                        for (int i = 0; i < PfzFail1Front.Length; i++)
                        {
                            A.PnsOnce(PfzFail1Front[i], age, body, s * face, s);
                        }

                        break;
                }

                PfzCapture(clock);
                return true;
            }

            // --capture-anima-states: a screenshot every 500 ms of each action (1500 ms during the 45 s Loop), on every client, in every room
            void PfzCapture(AttackZone clock)
            {
                if (!Qa.StateCaptures || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                int phase = clock.SourceAction;
                float step = phase == PfzBase + 3 ? 1.5f : .5f;
                int slot = (int)(clock.Age / step);
                int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 16 + (phase - PfzBase);

                if (key != pfzCapKey)
                {
                    pfzCapKey = key;
                    pfzCapSlot = -1;
                }

                if (slot != pfzCapSlot)
                {
                    pfzCapSlot = slot;
                    Qa.Capture("proto-fz-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("000") + "-" + ((int)(slot * step * 1000)).ToString("00000") + "-r" + A.ViewedRoom + ".png");
                }
            }

            // ---------------- per-object client records (pose fades, footprints, sphere start); fixed size, no per-frame allocation ----------------
            struct PfzRec
            {
                public int Id, Pose, PoseTick, Prev, PrevTick, Counter, Prints, SphereTick;
                public bool Seen;
            }
            readonly PfzRec[] pfzRec = new PfzRec[64];
            int pfzRecN;

            int PfzRecIndex(int id)
            {
                for (int i = 0; i < pfzRecN; i++)
                {
                    if (pfzRec[i].Id == id)
                    {
                        return i;
                    }
                }

                if (pfzRecN >= pfzRec.Length)
                {
                    int n = 0;

                    for (int i = 0; i < pfzRecN; i++)
                    {
                        if (pfzRec[i].Seen)
                        {
                            pfzRec[n++] = pfzRec[i];
                        }
                    }

                    pfzRecN = n;

                    if (pfzRecN >= pfzRec.Length)
                    {
                        pfzRecN = 0;
                    }
                }

                pfzRec[pfzRecN] = new PfzRec
                {
                    Id = id,
                    Pose = 0,
                    PoseTick = -100000,
                    Prev = 0,
                    PrevTick = -100000,
                    Counter = -1,
                    SphereTick = int.MinValue
                };
                return pfzRecN++;
            }

            // the room's objects: pose changes, footprints and one-shot effects (called from the floor pass, before PnsDrawFx)
            void PfzObjectFx()
            {
                for (int i = 0; i < pfzRecN; i++)
                {
                    pfzRec[i].Seen = false;
                }

                var list = A.sim.EldirObjects;
                int room = A.ViewedRoom, now = Mathf.RoundToInt(A.PresentationVisualTick);

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != room)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    if (o.Kind == NabelObjectiveKind.ProtoFzNightmare)
                    {
                        int r = PfzRecIndex(o.Id);
                        pfzRec[r].Seen = true;
                        int pose = o.State == 2 ? o.NextActionTick : 0;

                        if (pose != pfzRec[r].Pose)
                        {
                            pfzRec[r].Prev = pfzRec[r].Pose;
                            pfzRec[r].PrevTick = now;
                            pfzRec[r].Pose = pose;
                            pfzRec[r].PoseTick = now;

                            if (pose == 10)
                            {
                                PnsAdd(
                                    (1L << 60) + ((long)o.Id << 20) + (1 << 19) + (now & 0x7ffff),
                                    "pfz_glow_effect",
                                    PnsOff(o.Position, 0, 2),
                                    0,
                                    now,
                                    face,
                                    2);
                            }
                        } // Stay T2 B10 Glow_Effect TARGET 0 2 0
                          // Chase T5: FootPrint_Time_Current is reset to 0 together with ScanFootPrint_00 (TARGET 0 0 MAP 0, BOTTOM)
                        if (o.State == 1)
                        {
                            if (pfzRec[r].Counter > 0 && o.Counter < pfzRec[r].Counter)
                            {
                                pfzRec[r].Prints++;
                                PnsAdd(
                                    (1L << 60) + ((long)o.Id << 20) + (pfzRec[r].Prints & 0x7ffff),
                                    "pfz_footprint",
                                    o.Position,
                                    0,
                                    now,
                                    face,
                                    0);
                            }

                            pfzRec[r].Counter = o.Counter;
                        }
                        else
                        {
                            pfzRec[r].Counter = -1;
                        }

                        if (o.State == 3 && A.PnsAge(o) >= ProtoFrenzyRules.AttackHitMs / 1000f)
                        {
                            PnsAdd(
                                PnsObjKey(o, 3, 0),
                                "pfz_pilebunker18",
                                PnsOff(o.Position, 0, 1),
                                0,
                                o.StateStartTick + ProtoFrenzyRules.AttackHitMs * .06f,
                                face,
                                2); // f2 PileBunkerStay_18 TARGET 0 1 0
                        }

                        if (o.State == 5)
                        {
                            PnsAdd(
                                PnsObjKey(o, 5, 0),
                                "pfz_boomradial",
                                PnsOff(o.Position, 0, 2),
                                0,
                                o.StateStartTick,
                                face,
                                3); // Catch f0 BoomRadial015_00 TARGET 0 2 0 COVER
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoFzUserStack)
                    {
                        int r = PfzRecIndex(o.Id);
                        pfzRec[r].Seen = true;

                        if ((o.Progress & 2) != 0 && pfzRec[r].SphereTick == int.MinValue)
                        {
                            pfzRec[r].SphereTick = o.State == 1 && (o.Progress & 4) == 0
                                ? o.StateStartTick + 1
                                : now; // User_Grab T0 (the tick after the action's entry)
                        }
                    }
                }
            }
            // ---------------- floor pass: the darkness first (called from DrawProtoNsGround before PnsDrawFx(0, 1)) ----------------
            Material pfzMaskMat;

            void DrawProtoFzDark()
            {
                int room = A.ViewedRoom;

                if (room == RaidSimulation.BossRoom && !PfzAnyIn(room))
                {
                    return;
                }

                PfzObjectFx();
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != room)
                    {
                        continue;
                    }

                    bool mgr = o.Kind == NabelObjectiveKind.ProtoFzManager;

                    if (!mgr && o.Kind != NabelObjectiveKind.ProtoFzManagerGrab)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(o.Position, 0);
                    NabelObjective sight = mgr ? PfzFirst(NabelObjectiveKind.ProtoFzSight, room) : null;
                    PfzDrawDarkness(at, sight);

                    if (!mgr || o.State > 0)
                    {
                        A.AnimaClip(
                            "pfz_bg1",
                            A.PnsLife(o),
                            A.ScreenAt(RaidSimulation.EldirMap(ProtoFrenzyRules.CentreX, 200), 0),
                            1,
                            1); // BG_Red MAP c:Map_Center_X MAP 200 (NORMAL, behind everyone at y 200)
                    }
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != room)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoFzSight:
                            {
                                Vector2 w;
                                float pz;

                                if (!PfzPlayerAt(o.OwnerId, out w, out pz))
                                {
                                    break;
                                }

                                var at = A.ScreenAt(w, 0); // usersight POS 0 0 MAP 0 (bottom), the player's facing
                                float t = A.PnsLife(o);
                                A.AnimaClip("pfz_vscan_00", t, at, face, 1);
                                A.AnimaClip("pfz_vscan_01", t, at, face, 1);
                                break;
                            }
                        case NabelObjectiveKind.ProtoFzUserStack:
                            { // User_Grab Grab_Loop_BOTTOM Glow_Bottom_00 (TARGET 0 1 MAP 0, follows, DESTROY WHEN ACTION CHANGE): the first User_Grab only
                                if (o.State != 1 || (o.Progress & 2) == 0 || (o.Progress & 4) != 0)
                                {
                                    break;
                                }

                                Vector2 w;
                                float pz;

                                if (!PfzPlayerAt(o.OwnerId, out w, out pz))
                                {
                                    break;
                                }

                                A.AnimaClip("pfz_glow_bottom_00", A.PnsAge(o), A.ScreenAt(PnsOff(w, 0, 1), 0), 1, 1);
                                break;
                            }
                        case NabelObjectiveKind.ProtoFzStayGrab: // Frenzy_Stay_Grab ON SET ACTION Glow_Bottom (TARGET 0 1 MAP 0, BOTTOM, CREATE FADE IN 200)
                            if (o.State == 1)
                            {
                                PfzFade(
                                    "pfz_glow_bottom",
                                    A.PnsAge(o),
                                    A.ScreenAt(PnsOff(o.Position, 0, 1), 0),
                                    face,
                                    Mathf.Clamp01(A.PnsAge(o) / .2f));
                            }

                            break;
                    }
                }
            }

            bool PfzAnyIn(int room)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active
                        && o.RoomId == room
                        && o.Kind >= NabelObjectiveKind.ProtoFzManager
                        && o.Kind <= NabelObjectiveKind.ProtoFzStayGrab)
                    {
                        return true;
                    }
                }

                return false;
            }

            NabelObjective PfzFirst(NabelObjectiveKind k, int room)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Kind == k && o.RoomId == room)
                    {
                        return o;
                    }
                }

                return null;
            }

            // the player's drawn floor point and height (the client's smoothed position when it has one)
            bool PfzPlayerAt(int id, out Vector2 world, out float z)
            {
                world = Vector2.zero;
                z = 0;
                var ps = A.sim.Players;
                PlayerState p = null;

                for (int i = 0; i < ps.Count; i++)
                {
                    if (ps[i].Id == id)
                    {
                        p = ps[i];
                        break;
                    }
                }

                if (p == null || p.Departed)
                {
                    return false;
                }

                Vector2 shown;
                world = A.displayPositions.TryGetValue(p.Id, out shown) ? shown : (Vector2)p.Position;
                float h;

                if (!A.displayHeights.TryGetValue(p.Id, out h))
                {
                    h = p.JumpHeight;
                }

                z = Mathf.Max(0, h) * ProtoSlashRules.HeightPx;
                return true;
            }

            void PfzFade(string id, float t, Vector2 at, int face, float alpha)
            {
                if (alpha <= 0)
                {
                    return;
                }

                var keep = A.animaClipTint;
                A.animaClipTint = new Color(keep.r, keep.g, keep.b, keep.a * alpha);
                A.AnimaClip(id, t, at, face, 1);
                A.animaClipTint = keep;
            }

            // Frenzy_BG.ani (Black.img frame 0, IMAGE POS -275 -175, IMAGE RATE 3 3, RGBA 255 255 255 216) at the manager; with a sight, the ScanMask
            //  (Scan_Shader.ani: ScanMask.img frame 0, IMAGE POS -600 -200) at the player, mirrored when he faces left, cut out (header)
            void PfzDrawDarkness(Vector2 at, NabelObjective sight)
            {
                if (Event.current.type != EventType.Repaint)
                {
                    return;
                }

                AnimaSlashStage bg, mk;
                A.LoadAnimaMechanicArt();

                if (!A.animaSourceClips.TryGetValue("pfz_bg", out bg) || bg.layers == null || bg.layers.Length == 0)
                {
                    return;
                }

                var f = bg.layers[0].frames[0];
                BkEffect e;

                if (!A.fx.TryGetValue(f.effect, out e))
                {
                    return;
                }

                var sheet = A.GetSheet(e.resource, e.width, e.height, e.frames);
                int row;

                if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(f.image, out row))
                {
                    return;
                }

                var r = sheet.Rows;
                float cx = f.canvasWidth * .5f, cy = f.canvasHeight * .5f;
                var rect = new Rect(
                    at.x + f.x + cx + (r[row + 5] - cx) * f.scaleX,
                    at.y + f.y + cy + (r[row + 6] - cy) * f.scaleY,
                    r[row + 3] * f.scaleX,
                    r[row + 4] * f.scaleY);
                var uv = new Rect(
                    r[row + 1] / (float)sheet.Width,
                    1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                    r[row + 3] / (float)sheet.Width,
                    r[row + 4] / (float)sheet.Height);
                var tint = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);
                Vector2 pw;
                float pz;

                if (sight == null
                    || !PfzPlayerAt(sight.OwnerId, out pw, out pz)
                    || !A.animaSourceClips.TryGetValue("pfz_scan_shader", out mk)
                    || mk.layers == null
                    || mk.layers.Length == 0)
                {
                    GUI.color = tint;
                    WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
                    GUI.color = Color.white;
                    return;
                }

                if (pfzMaskMat == null)
                {
                    var sh = Resources.Load<Shader>("EldirScan/MaskedPremul");

                    if (sh != null)
                    {
                        pfzMaskMat = new Material(sh);
                    }
                }

                var m = mk.layers[0].frames[0];
                BkEffect me;

                if (pfzMaskMat == null || !A.fx.TryGetValue(m.effect, out me))
                {
                    GUI.color = tint;
                    WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
                    GUI.color = Color.white;
                    return;
                }

                var ms = A.GetSheet(me.resource, me.width, me.height, me.frames);
                int mrow;

                if (ms.Texture == null || !ms.ByFrame.TryGetValue(m.image, out mrow))
                {
                    return;
                }

                var mr = ms.Rows;
                float mcx = m.canvasWidth * .5f, mcy = m.canvasHeight * .5f;
                bool left = sight.Direction < 0;
                var anchor = A.ScreenAt(pw, pz); // shader: POS 0 0 TARGET 0, FOLLOWING TARGET 1 1 1, FLIP 1
                float fx0 = m.x + mcx + (mr[mrow + 5] - mcx) * m.scaleX, fy0 = m.y + mcy + (mr[mrow + 6] - mcy) * m.scaleY; // the frame's top-left from the anchor (map px)
                float texW = ms.Width * m.scaleX, top = anchor.y + fy0, texH = mr[mrow + 4] * m.scaleY; // the whole atlas row is the mask texture (outside the frame: alpha 0)
                float atlasX0 = left
                    ? anchor.x - fx0 + mr[mrow + 1] * m.scaleX
                    : anchor.x + fx0 - mr[mrow + 1] * m.scaleX; // screen x of atlas x 0
                pfzMaskMat.SetTexture("_MaskTex", ms.Texture);
                pfzMaskMat.SetVector("_UvRect", new Vector4(uv.x, uv.y, uv.width, uv.height));
                float stx = left ? -rect.width / texW : rect.width / texW,
                    stz = left
                    ? (atlasX0 - rect.x) / texW
                    : (rect.x - atlasX0) / texW;
                // mask v: the atlas row spans the full texture height (ScanMask is the only image of its atlas)
                float vH = ms.Height * m.scaleY, vTop = top - (mr[mrow + 2]) * m.scaleY;
                pfzMaskMat.SetVector("_MaskST", new Vector4(stx, rect.height / vH, stz, 1f - (rect.yMax - vTop) / vH));
                WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, pfzMaskMat);
            }

            // ---------------- floor pass: BOTTOM / behind-the-boss boss effects (called from DrawProtoNsGround after PnsDrawFx(0, 1)) ----------------
            void DrawProtoFzGround(AttackZone clock)
            {
                if (PfzClock(clock) && clock.Age >= 0)
                {
                    PfzBossFx(clock, 0, 0);
                }
            }

            // ---------------- cover pass: front boss effects, NORMAL / CONTACT room objects ----------------
            void DrawProtoFzCover()
            {
                var clock = PnsClock();

                if (PfzClock(clock) && clock.Age >= 0)
                {
                    PfzBossFx(clock, 2, 2);

                    if (A.ViewedRoom != RaidSimulation.BossRoom)
                    {
                        PfzCapture(clock);
                    }
                }

                var list = A.sim.EldirObjects;
                int room = A.ViewedRoom, now = Mathf.RoundToInt(A.PresentationVisualTick);

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != room)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoFzNightmare:
                            {
                                int r = PfzRecIndex(o.Id);
                                var at = A.ScreenAt(PnsOff(o.Position, 0, 1), 0);
                                // Stay Loop_Effect (FOLLOW, FLIP, CREATE FADE IN / DELETE FADE OUT 200): the running pose and the one fading out
                                var rec = pfzRec[r];
                                float inA = Mathf.Clamp01((now - rec.PoseTick) / 12f), outA = 1f - Mathf.Clamp01((now - rec.PrevTick) / 12f);

                                if (rec.Prev >= 4 && rec.Prev <= 10 && outA > 0)
                                {
                                    PfzFade(PfzStayPose[rec.Prev - 4], (now - rec.PoseTick) / 60f, at, face, outA);
                                }

                                if (rec.Pose >= 4 && rec.Pose <= 10)
                                {
                                    PfzFade(PfzStayPose[rec.Pose - 4], (now - rec.PoseTick) / 60f, at, face, inA);
                                }

                                if (o.State == 3)
                                {
                                    var body = A.ScreenAt(o.Position, 0);
                                    float t = A.PnsAge(o);
                                    A.PnsOnce("pfz_attack0", t, body, face, 1);
                                    A.AnimaClip("pfz_attack0_0", t, body, face, 1);
                                } // Attack_0 BASE + SUB _0_0 (layer 1)
                                break;
                            }
                        case NabelObjectiveKind.ProtoFzCatch:
                            {
                                var at = A.ScreenAt(PnsOff(o.Position, 0, 1), o.StartHeight);
                                float t = A.PnsAge(o), sc = o.Variant > 0 ? o.Variant / 100f : 1f; // CONTACT, SCALE PERCENT o:Scale
                                if (o.State == 0)
                                {
                                    if (t < .9f)
                                    {
                                        A.PnsOnce("pfz_tc_start", t, at, face * sc, sc); // Start_Effect (DESTROY WHEN ACTION CHANGE)
                                    }
                                    else if (t < ProtoFrenzyRules.CatchChaseMs / 1000f)
                                    {
                                        A.AnimaClip("pfz_tc_loop", t - .9f, at, face * sc, sc);
                                        A.PnsOnce("pfz_tc_startwarning", t - .9f, A.ScreenAt(o.Position, o.StartHeight), face * sc, sc);
                                    } // DELAY 900: Loop_Effect x 2
                                    else
                                    {
                                        A.PnsOnce(
                                            "pfz_tc_change",
                                            t - ProtoFrenzyRules.CatchChaseMs / 1000f,
                                            A.ScreenAt(o.Position, o.StartHeight),
                                            face * sc,
                                            sc); // Warning_Time - 1140: Warning_Effect
                                    }
                                }
                                else
                                {
                                    A.PnsOnce(
                                        "pfz_tc_01",
                                        t,
                                        A.ScreenAt(o.Position, o.StartHeight),
                                        face * sc,
                                        sc); // Catch_Attack f0 TargetCircle_01 (TARGET 0 0 0)
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoFzUserStack:
                            { // ArcSphere_Start_00 TARGET 0 1 60, FOLLOW AXIS 1 1 1, IS MOVE MAP, DESTROY WHEN PARENT DIE
                                if ((o.Progress & 2) == 0)
                                {
                                    break;
                                }

                                int r = PfzRecIndex(o.Id);
                                Vector2 w;
                                float pz;

                                if (!PfzPlayerAt(o.OwnerId, out w, out pz))
                                {
                                    break;
                                }

                                int st = pfzRec[r].SphereTick == int.MinValue ? o.StateStartTick : pfzRec[r].SphereTick;
                                A.PnsOnce(
                                    "pfz_arcsphere",
                                    (A.PresentationVisualTick - st) / 60f,
                                    A.ScreenAt(PnsOff(w, 0, 1), pz + 60f),
                                    face,
                                    1);
                                break;
                            }
                        case NabelObjectiveKind.ProtoFzStayGrab: // Frenzy_Stay_Grab Loop_Effect Stay_{0|1}_D_00 / _02 / _04 (TARGET 0 1 0, FLIP, CREATE FADE IN 200)
                            if (o.State == 1 && o.NextActionTick >= 1 && o.NextActionTick <= 6)
                            {
                                PfzFade(
                                    PfzGrabPose[o.NextActionTick - 1],
                                    A.PnsAge(o),
                                    A.ScreenAt(PnsOff(o.Position, 0, 1), 0),
                                    face,
                                    Mathf.Clamp01(A.PnsAge(o) / .2f));
                            }

                            break;
                    }
                }
            }

            // ---------------- HUD: NUMBERSET + TARGET CASTING (called from DrawNabelElementHud) ----------------
            internal void DrawProtoFzHud()
            {
                if (!PnsPhase)
                {
                    return;
                }

                var clock = PnsClock();

                if (!PfzClock(clock))
                {
                    return;
                }

                int state = Mathf.RoundToInt(clock.AngleDegrees);
                float left = clock.RotationDegrees;
                const float k = 1280f / 1067f;
                float w = 118 * k, gx = 640 - w * .5f, gtop = 620 - 21 * k; // the v86 gauge's top-left (DrawSourceScreenGauge)
                if (clock.Offset.y >= 1)
                { // [NUMBERSET IMAGE DRAW START] ... [DRAW BEFORE CASTING UI]: the plate and value first
                    var a = new Vector2(gx + 4.4f * k, gtop + 24.3f * k); // measured (header): the value circle centre = a + (60, -31) x k
                    A.AnimaClip("pfz_ui_background", A.PresentationVisualTick / 60f, a, k, k);
                    int v = Mathf.Clamp(Mathf.RoundToInt(clock.InnerRadius), 0, ProtoFrenzyRules.CountMax);
                    PfzNumber(PfzCountText[v], a + new Vector2(60 * k, -35 * k), Mathf.RoundToInt(14 * k));
                }

                if (state == 1 && left >= 0)
                {
                    PfzGauge(left / ProtoFrenzyRules.PatternTimerMs, new Color32(255, 0, 0, 255), Color.white, "악몽 구현화", Color.white);
                }
                else if (state == 2 && left >= 0)
                {
                    PfzGauge(
                        left / ProtoFrenzyRules.PatternTimerMs,
                        new Color32(75, 75, 75, 255),
                        new Color32(150, 150, 150, 255),
                        "악몽 구현화",
                        new Color32(75, 75, 75, 255)); // B4 CHANGE TARGET CASTING INFO
                }
                else if (state == 3 && left >= 0)
                {
                    PfzGauge(left / ProtoFrenzyRules.SuccessGroggyMs, new Color32(0, 255, 0, 255), Color.white, "오류 복구", Color.white);
                }
            }

            // [FONT COLOR] 255 81 77 -> [GRADATION COLOR] 255 122 81, [OUT LINE] 0 0 0, [SHADOW]; text centred on the offset, its top at the offset (v133)
            void PfzNumber(string text, Vector2 c, int size)
            {
                var rect = new Rect(c.x - 60, c.y, 120, size + 8);
                A.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, size, Color.black, false, TextAnchor.UpperCenter);

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx != 0 || dy != 0)
                        {
                            A.Label(
                                new Rect(rect.x + dx, rect.y + dy, rect.width, rect.height),
                                text,
                                size,
                                Color.black,
                                false,
                                TextAnchor.UpperCenter);
                        }
                    }
                }

                const int strips = 6;
                float h = size + 4;

                for (int i = 0; i < strips; i++)
                {
                    var col = Color.Lerp(new Color32(255, 81, 77, 255), new Color32(255, 122, 81, 255), (i + .5f) / strips);
                    WorldDraw.BeginGroup(new Rect(rect.x, rect.y + i * h / strips, rect.width, h / strips + .5f));
                    A.Label(new Rect(0, -i * h / strips, rect.width, rect.height), text, size, col, false, TextAnchor.UpperCenter);
                    WorldDraw.EndGroup();
                }
            }

            // DrawSourceScreenGauge's layout with the CHANGE TARGET CASTING INFO colours (face tint, name colour); [REVERSE GAUGE]: fill = the share left
            void PfzGauge(float fill, Color32 col, Color faceTint, string name, Color nameCol)
            {
                if (A.UrReady)
                {
                    A.StampUrGauge(3544, fill, col, name, faceTint, nameCol);
                    return;
                } // 4.9 follow-up 5: uGUI
                if (!A.castGaugeLoaded)
                {
                    A.castGaugeLoaded = true;
                    var doc = Resources.Load<TextAsset>("BossPatternGauge/manifest");

                    if (doc != null)
                    {
                        foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                        {
                            A.fx[e.id] = e;
                        }
                    }
                }

                const float k = 1280f / 1067f;
                float w = 118 * k, x = 640 - w * .5f, bottom = 620, faceH = 21 * k, faceW = 23 * k, top = bottom - faceH;
                BkEffect fxe;

                if (!A.fx.TryGetValue("bpg_parts", out fxe))
                {
                    return;
                }

                var s = A.GetSheet(fxe.resource, fxe.width, fxe.height, fxe.frames);

                if (s.Texture == null)
                {
                    return;
                }

                int face, bg, fl;

                if (!s.ByFrame.TryGetValue(3544, out face) || !s.ByFrame.TryGetValue(1, out bg) || !s.ByFrame.TryGetValue(2, out fl))
                {
                    return; // MonsterFace.img 2544
                }

                Fill(new Rect(x, top, faceW, faceH), Color.black);
                var r = s.Rows;
                GUI.color = faceTint;
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(x + k, top + k, faceW - 2 * k, faceH - 2 * k),
                    s.Texture,
                    new Rect(
                        r[face + 1] / (float)s.Width,
                        1f - (r[face + 2] + r[face + 4] - 1.5f) / s.Height,
                        r[face + 3] / (float)s.Width,
                        (r[face + 4] - 3f) / s.Height));
                GUI.color = Color.white;
                Outline(new Rect(x, top, faceW, faceH), new Color32(104, 96, 62, 255), 1);
                float barX = x + faceW, barW = w - faceW, barH = 10 * k * (barW / (88 * k)), barY = bottom - barH;
                float bk = barW / 88f;
                DrawRow(s, bg, new Vector2(barX, barY), 0, 0, bk, Color.white);
                WorldDraw.BeginGroup(new Rect(barX + bk, barY + bk, 86 * bk * Mathf.Clamp01(fill), 8 * bk));
                DrawRow(s, fl, new Vector2(-bk, -bk), 0, 0, bk, col);
                WorldDraw.EndGroup();
                A.Label(new Rect(barX, top - 4, barW, barY - top + 4), name, 13, nameCol, true, TextAnchor.MiddleCenter);
            }

            void ResetProtoFzClient()
            {
                pfzRecN = 0;
                pfzActKey = int.MinValue;
            }
        }
    }
}
