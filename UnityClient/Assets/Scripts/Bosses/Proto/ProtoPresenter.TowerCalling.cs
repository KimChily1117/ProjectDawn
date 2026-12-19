using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v205: presentation of the prototype's (선각자 엘디르, Eldir phase 2) main pattern Tower_Calling "보안 시스템 구축" and Map_Out (server
    //  RaidSimulation.ProtoTowerCalling.cs; spec Research/prototype-ai-20261115/TOWER-CALLING-SPEC.md). Draws only what the server syncs: the
    //  clock zone ProtoNsClock (SourceAction 140 + action 0..18; Facing; Offset = (boss z px, NUMBERSET on/off); InnerRadius = NUMBERSET value
    //  clamp(c:Tower_Num, 0, 8); RotationDegrees = the boss TARGET CASTING's remaining ms; AngleDegrees = its state 0 none / 1 red 45000 / 2 grey
    //  paused / 3 green 15000 / 4 red 4000 (_1); TargetId = the action's saved player) and the EldirObjects kinds ProtoTc* of the room this
    //  client looks at (ViewedRoom; towers in rooms 0 / 2 / 6 / 8 = maps 100012616 / 618 / 622 / 624, send rooms 1 / 3 / 7 / 5 = 100012617 /
    //  619 / 623 / 621, RaidDemoApp.Nabel.cs). Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-tower-20261116/
    //  engine's N + 1 rule: towerattack_3_0 f9-f12 x 18 -> 8670 ms, towerattack_5_success f14-f19 x 17 -> 16960 ms, 1000-repeat sections capped
    //  at 60 s). Every placement is the act script's own [SUB ANI] / [CREATE ANIMATION OBJECT] / [CREATE SIMPLE WARNING] (action/464704-464720,
    //  464659, pobj/469910-469936, tower_mob/599434-600153).
    //   body     the action's BASE ANI (Attack_On / Off = the shared pns_body_on / off); Last_2 + SUB TowerAttack_5_Fail_1_0 ("4 1": from body
    //            frame 4 = 1000 ms, layer 1). Not drawn in the other rooms (the boss stays in room 4).
    //   boss fx  PtcTable below (ms from the action's start; BOTTOM 0 / TARGET y < 0 1 / NORMAL 2 / COVER 3; FOLLOW AXIS = rides the body;
    //            DESTROY WHEN ACTION CHANGE / DELETE ANIMATION OBJECT = an end time). Loop_Electric (_0 f13 -> _2 f13) and Loop_Front / Back
    //            (_1 ON SET -> _2 f9) run across the action change, as their deletes say.
    //   warnings _0 CIRCLE 800 MAP (785, 340) 2180 + 200; _2_0 f5 CIRCLE 700 PARENT 50 0 700 + 200, f7 RING 1100 / 600 1200 + 200 (following);
    //            _2_1 CIRCLE 700 1440 + 200 (following); _2_2 BOX 1600 x 80 from the boss toward the saved target (angle follows it for TIME,
    //            then fixed) 540 / 1980 / 2820, and the six NO GAUGE BOXes 1000 x 60 ROTATE 0 / 20 / -20 / 180 / 200 / 160 at 4350; _3_1 RING
    //            1400 / 600 4520 + 1860 + 200; _3_2 BOX 2000 x 250 from MAP x 0 DIRECTION RIGHT at the boss y + 60 (Random 0) / - 60 (Random 1),
    //            1260 + 1000; mega_warning CIRCLE 800 VIOLET NO GAUGE 4120 + 200; tower attack 1 CIRCLE 2000 NO GAUGE 1900 + 600; des_boom
    //            CIRCLE 3000 MAP (780, 350) 5000 + 200; lastboom (fail) CIRCLE 2300 2720 + 2000.
    //   objects  tower: each action's BASE + SUB ANIs and its animation objects; ringwave TowerRing_00 (BOTTOM, FOLLOW PARENT SCALE = Ring_Scale
    //            100 + 30 per 30 ms [IMMEDIATE]); des_boom End_Cover_0 (COVER) + End_Cover_40 x 5 (200 ms apart, 120..200 %); des_background
    //            Loop_Effect_Light (MAP 784 145, BOTTOM, fade in 500) while a des_boom of the room warns; start_teleporter DomeExp_02 /
    //            Teleport_Start_Front_00 / _Bottom_00, Teleport_End_13 / _00; target / nontarget / last_teleporter ArcSphereChain Start / Loop /
    //            Last, Change_Effect_00, HologramTeleport_00; mega_warning Popup2Start_00 / NormalLoop_00 / End_00 (TARGET 0 -60 0, COVER, turned by
    //            Target_Angle); towerattack_attack_4_assist Assist_0..3 + Boost_Dodge + Boost_00 (turned by o:Angle); towerattacker Counter_Effect_00
    //            / _Cover_00 on the tower (z 180); lastboom Bottom_Effect every 600 ms (SCALE PERCENT Distnace x 0.45). pulse_bullet of the tower
    //            rooms: the NS drawing (RoomId filter added in RaidDemoApp.ProtoNormalSlash.cs).
    //   HUD      proc B12 NUMBERSET (UI/background.ani plate, the v204 PfzNumber font settings -- same tokens) + TARGET CASTING 45000 red / B22 grey
    //            paused / Last_Groggy 15000 green / _1's 4000 red -- the v204 PfzGauge layout.
    // Approximations / readings (reported): the 45 s gauge [NAME] 0x36e103d is unresolved -> "보안 시스템 구축" (the reference video's chapter
    //  caption, user caption-fallback rule, as v204's "악몽 구현화"); 0x299701d = "오류 복구" (v204); _1's 0x5a61503 has no caption -> no name
    //  text; non-following effects that are deleted later (Overload_Start, casting loops, Groggy loops) are drawn at the boss's current
    //  position (the boss does not move while they live); _2_2's box angle is taken from the boss to the saved target's current floor point;
    //  _3_2's Random is read back from the boss's y (210 vs 450).
    // Not drawn (reported): Boost_00 / BoostBack_00 turned by o:Dash_Angle (not synced, as NS); Boost_Start (ROTATE rr); the SCREEN-mode
    //  animations (ScreenWarningPopup_00 / EdgeGlow_00), FLASH SCREEN, SHAKING, GLITCH, RADIAL BLUR, sounds; NOTICE banners (strings unresolved);
    //  minimap icons; [CIRCLE JUMP MARK]; the tower's own MY CASTING GAUGE (face 2532, in-world layout unread) and the penalty manager's
    //  TARGET CASTING 7000 (face 2543, screen position unread); lastboom's SIMPLE WARNING AREA GENERATOR (placement rule unread, spec 18);
    //  des_background's Popup2Start_00 (rr positions) and des_background_outline (its room rule needs the des_boom set of the room above);
    //  (the tower .mob is NAME HIDE ON and its monster-gauge face is not imported -- no HP bar is drawn).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            const int PtcBase = ProtoTowerRules.SrcBase;
            static readonly string[] PtcBodyIds ={"pns_body_on","ptc_body_0","ptc_body_1","ptc_body_2","ptc_body_2_loop","pns_body_off","ptc_body_2_0","ptc_body_2_1","ptc_body_2_2",
   "ptc_body_3_0","ptc_body_3_1","ptc_body_3_2","ptc_body_4","ptc_body_4_parry","ptc_body_5_fail","ptc_body_5_fail_0","ptc_body_5_fail_1","ptc_body_5_success","ptc_body_mapout"};
            static readonly string[] PtcInAppear = PtcSeq("ptc_tw_in_appear", 8, 22), PtcEndAppear = PtcSeq("ptc_tw_end_appear", 9, 22);

            static string[] PtcSeq(string p, int a, int b)
            {
                var t = new string[b - a + 1];

                for (int i = a; i <= b; i++)
                {
                    t[i - a] = p + i.ToString("00");
                }

                return t;
            }

            bool PtcClock(AttackZone c) => c != null && c.SourceAction >= PtcBase && c.SourceAction <= PtcBase + 18;

            // ---------------- boss effects: A action, Ms start, End (0 = a one-shot that stays where it was made; int.MaxValue = until the action
            //  changes; else the delete time), Layer, Follow, Dz (TARGET z), MapZ (MAP z: absolute), Dx (TARGET x), Scale, Dt (clip time carried
            //  over from an earlier action), Opp (MY OPPOSITE DIRECTION)
            struct PtcFx
            {
                public int A, Ms, End, Layer;
                public string Id;
                public bool Follow, MapZ, Opp;
                public float Dz, Dx, Scale, Dt;
            }

            static PtcFx Pt(
                int a,
                int ms,
                string id,
                int layer,
                bool follow = false,
                int end = 0,
                float dz = 0,
                bool mapZ = false,
                float dx = 0,
                float scale = 1,
                float dt = 0,
                bool opp = false) =>
             new PtcFx
             {
                 A = a,
                 Ms = ms,
                 Id = id,
                 Layer = layer,
                 Follow = follow,
                 End = end,
                 Dz = dz,
                 MapZ = mapZ,
                 Dx = dx,
                 Scale = scale,
                 Dt = dt,
                 Opp = opp
             };
            const int Forever = int.MaxValue;
            static readonly PtcFx[] PtcTable = PtcBuild();

            static PtcFx[] PtcBuild()
            {
                var t = new System.Collections.Generic.List<PtcFx>();
                const string dodge = "ptc_dash_boost_dodge",
                    bdodge = "ptc_dash_boostback_dodge",
                    ss = "ptc_dash_booststartsmoke_00",
                    es = "ptc_dash_boostendsmoke_00";
                // _0 (1): f0 B0/B1, f2 B3, f13 B6 (Loop_Electric deleted at _2 f13)
                t.Add(Pt(1, 0, dodge, 2, true));
                t.Add(Pt(1, 0, ss, 0, mapZ: true));
                t.Add(Pt(1, 340, es, 0, mapZ: true));
                t.Add(Pt(1, 2180, "ptc_fx_cast_start_front", 2));
                t.Add(Pt(1, 2180, "ptc_fx_cast_start_back", 1));
                t.Add(Pt(1, 2180, "ptc_fx_start_elec", 2, end: Forever));
                t.Add(Pt(2, 0, "ptc_fx_start_elec", 2, end: Forever, dt: 180));
                t.Add(Pt(3, 0, "ptc_fx_start_elec", 2, end: 1260, dt: 4180));
                // _1 (2): ON SET Loop_Front / Loop_Back (FOLLOW, deleted at _2 f9)
                t.Add(Pt(2, 0, "ptc_fx_cast_loop_front", 2, true, Forever));
                t.Add(Pt(2, 0, "ptc_fx_cast_loop_back", 1, true, Forever));
                t.Add(Pt(3, 0, "ptc_fx_cast_loop_front", 2, true, 700, dt: 4000));
                t.Add(Pt(3, 0, "ptc_fx_cast_loop_back", 1, true, 700, dt: 4000));
                // _2 (3): f9 B8, f13 B6 End_ElectricEffect (FOLLOW)
                t.Add(Pt(3, 700, "ptc_fx_cast_last_front", 2));
                t.Add(Pt(3, 700, "ptc_fx_cast_last_back", 1));
                t.Add(Pt(3, 1260, "ptc_fx_end_elec", 2, true));
                // _2_0 (6): f3 B3, f7 B5, f12 B6
                t.Add(Pt(6, 1440, dodge, 2, true));
                t.Add(Pt(6, 1440, ss, 0, mapZ: true));
                t.Add(Pt(6, 2480, "ptc_ns_slash_0_00", 2, true));
                t.Add(Pt(6, 2480, "ptc_ns_slash_0_bottom_00", 0));
                t.Add(Pt(6, 3680, "ptc_ns_ring_slash_effect_02", 2, true, scale: 1.2f));
                t.Add(Pt(6, 3680, "ptc_ns_spincracka_00", 0, scale: 1.2f));
                // _2_1 (7): f0 B1, f3 B2, f14 B6
                t.Add(Pt(7, 0, bdodge, 2, true));
                t.Add(Pt(7, 0, ss, 0, mapZ: true, opp: true));
                t.Add(Pt(7, 1440, "ptc_ns_back_slash_0_00", 2));
                t.Add(Pt(7, 1440, "ptc_ns_back_slash_0_bottom_00", 2, mapZ: true));
                t.Add(Pt(7, 3460, "ptc_dash_boostback_00", 2, true, dz: 100));
                t.Add(Pt(7, 3460, bdodge, 2, true));
                t.Add(Pt(7, 3460, ss, 0, mapZ: true, opp: true));
                // _2_2 (8): f0 B0/B1, f2 B2, f5 B4, f10 B13, f15 B15, f20 B6, f28 B16 / B17
                t.Add(Pt(8, 0, bdodge, 2, true));
                t.Add(Pt(8, 0, ss, 0, mapZ: true, opp: true));
                t.Add(Pt(8, 300, es, 0, mapZ: true, opp: true));
                t.Add(Pt(8, 1740, "ptc_ns_slash_1_00", 2));
                t.Add(Pt(8, 1740, "ptc_ns_slash_1_bottom_00", 0, mapZ: true));
                t.Add(Pt(8, 2580, "ptc_ns_slash_2_00", 2));
                t.Add(Pt(8, 2580, "ptc_ns_slash_2_bottom_00", 0, mapZ: true));
                t.Add(Pt(8, 3420, "ptc_ns_slash_3_00", 2));
                t.Add(Pt(8, 3420, "ptc_ns_slash_3_bottom_00", 0, mapZ: true));
                t.Add(Pt(8, 4060, dodge, 2, true));
                t.Add(Pt(8, 4060, ss, 0, mapZ: true));
                t.Add(Pt(8, 5350, "ptc_sdh_cloakspinbhit_slash", 2, true, dz: 100, mapZ: true));
                t.Add(Pt(8, 5350, "ptc_sdh_cloakspinbhit_15", 2, mapZ: true, dx: 0));
                t.Add(Pt(8, 5350, "ptc_sdh_cloakspinbhit_00", 0, mapZ: true));
                // _3_0 (9): f0, f2, f5 B3 (Overload_Loop, deleted at f13), f13 B8
                t.Add(Pt(9, 0, dodge, 2, true));
                t.Add(Pt(9, 0, ss, 0, mapZ: true));
                t.Add(Pt(9, 250, es, 0, mapZ: true));
                t.Add(Pt(9, 1010, "ptc_ol_overload_start_00", 2, end: 7190));
                t.Add(Pt(9, 1010, "ptc_ol_overload_start_back_00", 1, end: 7190));
                t.Add(Pt(9, 1010, "ptc_ol_overload_start_bottom_00", 0, end: 7190));
                t.Add(Pt(9, 7190, "ptc_ol_overload_end_00", 2));
                t.Add(Pt(9, 7190, "ptc_ol_overload_end_back_00", 1));
                t.Add(Pt(9, 7190, "ptc_ol_overload_last_bottom_00", 0));
                // _3_1 (10): f0 B11/B12, f7 B2, f9 / f18 / f27 B5, f38 B7
                t.Add(Pt(10, 0, dodge, 2, true));
                t.Add(Pt(10, 0, ss, 0, mapZ: true));
                t.Add(Pt(10, 1740, dodge, 2, true));
                t.Add(Pt(10, 1740, ss, 0, mapZ: true));
                int[] spin = { 2040, 3100, 4160 };

                for (int k = 0; k < 3; k++)
                {
                    t.Add(Pt(10, spin[k], "ptc_fx_spin_loop", 2));
                    t.Add(Pt(10, spin[k], "ptc_fx_spin_dust", 2));
                    t.Add(Pt(10, spin[k], "ptc_fx_spin_cracka", 0));
                    t.Add(Pt(10, spin[k], "ptc_fx_spin_crackb", 0));
                }

                t.Add(Pt(10, 6380, "ptc_sp_cloakspina_11", 2));
                t.Add(Pt(10, 6380, "ptc_sp_cloakspina_00", 0));
                // _3_2 (11): f0 B2, T4 B7 x 4, f16 B8/B9, f24 B17 (Drop_Effect deleted at f28), f28 B14, f40 B18
                t.Add(Pt(11, 0, bdodge, 2, true));
                t.Add(Pt(11, 0, ss, 0, mapZ: true, opp: true));

                for (int k = 0; k < 4; k++)
                {
                    t.Add(Pt(11, 1820 + 240 * k, "ptc_da_cloakb_slash", 2, true, dz: 50));
                }

                t.Add(Pt(11, 2740, "ptc_dash_boostupsmoke_00", 2, dz: 1, mapZ: true));
                t.Add(Pt(11, 5220, "ptc_fx_drill_a01", 2));
                t.Add(Pt(11, 5220, "ptc_fx_drill_b01", 2, true, 5460));
                t.Add(Pt(11, 5460, "ptc_fx_drill_c31", 2));
                t.Add(Pt(11, 5460, "ptc_fx_drill_c26", 1));
                t.Add(Pt(11, 5460, "ptc_fx_drill_cbottom", 0));
                t.Add(Pt(11, 6380, "ptc_fx_drill_d01", 2));

                // _4 (12): T12 every 50 ms from f3 (760) until f5 (940): TowerAttack_4_Dash_0; f11 B16; f18 B14
                for (int ms = 810; ms < 940; ms += 50)
                {
                    t.Add(Pt(12, ms, "ptc_att4_dash", 2));
                }

                t.Add(Pt(12, 4200, "ptc_fx_last_cloak11", 2));
                t.Add(Pt(12, 4200, "ptc_fx_last_cloak00", 2, mapZ: true));
                t.Add(Pt(12, 6220, "ptc_ns_slash_last_00", 2));
                t.Add(Pt(12, 6220, "ptc_ns_slash_last_bottom_00", 0));
                // _4_Parry (13): f0 B2; T3 [CHECK TIME] 150 while on (f0 .. f5 820)
                t.Add(Pt(13, 0, "ptc_jf_counter_effect_00", 2, dz: 70, dx: 30));
                t.Add(Pt(13, 0, "ptc_jf_counter_effect_cover_00", 3, dz: 70, dx: 30));

                for (int ms = 150; ms < 820; ms += 150)
                {
                    t.Add(Pt(13, ms, "ptc_jf_boostendsmoke_00", 0));
                }

                // Last_0 (14): f8 B7/B8, f9 B9, f12 B3 + B15, f15 B4
                t.Add(Pt(14, 1160, dodge, 2, true));
                t.Add(Pt(14, 1160, ss, 0, mapZ: true));
                t.Add(Pt(14, 1460, es, 0, mapZ: true));
                t.Add(Pt(14, 2000, "ptc_dash_boostupsmoke_00", 0, mapZ: true));
                t.Add(Pt(14, 2000, "ptc_fc_castingfront_start_00", 2, true));
                t.Add(Pt(14, 2000, "ptc_fc_castingback_start_00", 1, true));
                t.Add(Pt(14, 2460, "ptc_dash_boostup_00", 2, true));
                t.Add(Pt(14, 2460, "ptc_dash_boostup_dodge", 2, true));
                // Last_1 (15): ON SET B2 (DESTROY WHEN ACTION CHANGE)
                t.Add(Pt(15, 0, "ptc_fc_castingfront_loop_00", 2, end: Forever));
                t.Add(Pt(15, 0, "ptc_fc_castingback_loop_00", 1, end: Forever));
                // Last_2 (16): f0 B0, f6 B2 (Overload_Loop deleted at f27), f27 B5
                t.Add(Pt(16, 0, "ptc_fc_castingfront_end_00", 2, end: Forever));
                t.Add(Pt(16, 0, "ptc_fc_castingback_end_00", 1, end: Forever));
                t.Add(Pt(16, 1180, "ptc_fx_lb_down22", 2));
                t.Add(Pt(16, 1180, "ptc_ol_overload_loop_02", 2, end: 3280));
                t.Add(Pt(16, 1180, "ptc_ol_overload_start_back_00", 1, end: 3280));
                t.Add(Pt(16, 1180, "ptc_ol_overload_loop_bottom_01", 0, end: 3280));
                t.Add(Pt(16, 3280, "ptc_fx_last_loop", 2, end: Forever));
                t.Add(Pt(16, 3280, "ptc_ol_overload_end_00", 2, end: Forever));
                t.Add(Pt(16, 3280, "ptc_ol_overload_end_back_00", 1, end: Forever));
                t.Add(Pt(16, 3280, "ptc_ol_overload_last_bottom_00", 0, end: Forever));
                // Last_Groggy (17): f0 B0 (Last_Loop deleted at f13), f13 B1 (Groggy_Loop deleted at f21), f21 B2
                t.Add(Pt(17, 0, "ptc_fx_last_loop", 2, end: 680));
                t.Add(Pt(17, 0, "ptc_fx_lb_fall", 2));
                t.Add(Pt(17, 0, "ptc_fx_lb_dome", 2));
                t.Add(Pt(17, 680, "ptc_nz_change_effect_00", 2, end: Forever));
                t.Add(Pt(17, 680, "ptc_nz_groggy_loop_front_00", 2, end: 16580));
                t.Add(Pt(17, 680, "ptc_nz_groggy_loop_bottom_00", 0, end: 16580));
                t.Add(Pt(17, 680, "ptc_nz_groggy_loop_back_00", 1, end: 16580));
                t.Add(Pt(17, 16580, "ptc_nz_groggy_end_front_00", 2, end: Forever));
                t.Add(Pt(17, 16580, "ptc_nz_groggy_end_bottom_00", 0, end: Forever));
                t.Add(Pt(17, 16580, "ptc_nz_groggy_end_back_00", 1, end: Forever));
                t.Add(Pt(18, 1000, dodge, 2, true));
                t.Add(Pt(18, 1000, ss, 0, mapZ: true));
                t.Add(Pt(18, 1290, es, 0));
                t.Add(Pt(18, 3540, "ptc_fx_cast_start_front", 2));
                t.Add(Pt(18, 3540, "ptc_fx_cast_start_back", 1));
                t.Add(Pt(18, 3540, "ptc_fx_start_elec", 2, end: Forever));
                t.Add(Pt(18, 3540, "ptc_le_kick04", 3, mapZ: true));
                t.Add(Pt(18, 3540, "ptc_le_kick_bottom", 3, mapZ: true));
                t.Add(Pt(18, 3900, "ptc_fx_cast_loop_front", 2, end: Forever));
                return t.ToArray();
            }

            // effects that ride the body or live until a delete: drawn every frame; one-shots that stay: PnsAdd (the shared NS effect list)
            void PtcBossFx(AttackZone clock, int fromLayer, int toLayer, bool add)
            {
                if (A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                int a = clock.SourceAction - PtcBase;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                var tab = PtcTable;

                for (int i = 0; i < tab.Length; i++)
                {
                    var e = tab[i];

                    if (e.A != a)
                    {
                        continue;
                    }

                    float t = age - e.Ms / 1000f;

                    if (t < 0)
                    {
                        continue;
                    }

                    int f = e.Opp ? -face : face;

                    if (e.End == 0 && !e.Follow)
                    { // stays where it was made
                        if (!add || t >= A.PnsLen(e.Id))
                        {
                            continue;
                        }

                        var world = e.Dx != 0 ? PnsOff(A.sim.Boss.Position, face * e.Dx, 0) : (Vector2)A.sim.Boss.Position;
                        PnsAdd(
                            ((long)startTick * 32 + a) * 512 + i + (3L << 56),
                            e.Id,
                            world,
                            e.MapZ ? e.Dz : z + e.Dz,
                            startTick + e.Ms * .06f,
                            f,
                            e.Layer,
                            e.Scale);
                        continue;
                    }

                    if (add || e.Layer < fromLayer || e.Layer > toLayer)
                    {
                        continue;
                    }

                    if (e.End != Forever && e.End != 0 && age * 1000f >= e.End)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(
                        e.Dx != 0 ? PnsOff(A.sim.Boss.Position, face * e.Dx, 0) : (Vector2)A.sim.Boss.Position,
                        e.MapZ ? e.Dz : z + e.Dz);

                    if (e.End == 0)
                    {
                        A.PnsOnce(e.Id, t, at, f * e.Scale, e.Scale);
                    }
                    else
                    {
                        A.AnimaClip(e.Id, t + e.Dt / 1000f, at, f * e.Scale, e.Scale);
                    }
                }
            }
            // ---------------- the body (actor pass; called from DrawProtoNsBody for SourceAction 140..158) ----------------
            int ptcCapKey = -1, ptcCapSlot = -1;

            bool DrawProtoTcBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 18)
                {
                    return false;
                }

                if (A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    PtcCapture(clock);
                    return true;
                } // the boss is in room 4: nothing of him in the other rooms
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                const float s = 1.05f;
                PtcBossFx(clock, 1, 1, false);
                A.AnimaClip(PtcBodyIds[a], age, body, s * face, s);

                if (a == 16)
                {
                    A.PnsOnce("ptc_body_5_fail_1_0", age - 1f, body, s * face, s); // [SUB ANI] TowerAttack_5_Fail_1_0.ani 4 1
                }

                PtcCapture(clock);
                return true;
            }

            // --capture-anima-states: a screenshot every 500 ms of each action (1500 ms in _2_Loop / Last_1 / Last_Groggy), on every client, in every room
            void PtcCapture(AttackZone clock)
            {
                if (!Qa.StateCaptures || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                int phase = clock.SourceAction, a = phase - PtcBase;
                float step = a == 4 || a == 15 || a == 17 ? 1.5f : .5f;
                int slot = (int)(clock.Age / step);
                int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 32 + a;

                if (key != ptcCapKey)
                {
                    ptcCapKey = key;
                    ptcCapSlot = -1;
                }

                if (slot != ptcCapSlot)
                {
                    ptcCapSlot = slot;
                    Qa.Capture("proto-tc-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("000") + "-" + ((int)(slot * step * 1000)).ToString("00000") + "-r" + A.ViewedRoom + ".png");
                }
            }

            // ---------------- per-object records: what an object leaves when it goes; fixed size, no per-frame allocation ----------------
            struct PtcRec
            {
                public int Id, State, RoomId;
                public NabelObjectiveKind Kind;
                public Vector2 World;
                public float Z, Age, Angle;
                public int Face;
                public bool Seen;
            }
            readonly PtcRec[] ptcRec = new PtcRec[64];
            int ptcRecN;

            void PtcObjectFx()
            {
                for (int i = 0; i < ptcRecN; i++)
                {
                    ptcRec[i].Seen = false;
                }

                var list = A.sim.EldirObjects;
                int room = A.ViewedRoom;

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
                        case NabelObjectiveKind.ProtoTcTower:
                            {
                                PtcMark(o, o.State, 0);
                                float t = A.PnsAge(o);

                                if (o.State == 0)
                                {
                                    PnsAdd(
                                        PnsObjKey(o, 0, 0) ^ o.StateStartTick,
                                        "ptc_tw_in_appear00",
                                        PnsOff(o.Position, 0, 1),
                                        0,
                                        o.StateStartTick,
                                        face,
                                        0); // f0 TowerAppear_00 TARGET 0 1 MAP 0 BOTTOM
                                    if (t >= 1.25f)
                                    {
                                        PnsAdd(
                                            PnsObjKey(o, 0, 1) ^ o.StateStartTick,
                                            "ptc_tw_in_pulsehit",
                                            PnsOff(o.Position, 0, 1),
                                            o.StartHeight + 190,
                                            o.StateStartTick + 75,
                                            face,
                                            2);
                                    }
                                } // f4 PulseHit_00 TARGET 0 1 190
                                else if (o.State == 2)
                                {
                                    PnsAdd(
                                        PnsObjKey(o, 2, 0) ^ o.StateStartTick,
                                        "ptc_tw_a0_start_front",
                                        PnsOff(o.Position, 0, 1),
                                        o.StartHeight,
                                        o.StateStartTick,
                                        face,
                                        2);
                                    PnsAdd(
                                        PnsObjKey(o, 2, 1) ^ o.StateStartTick,
                                        "ptc_tw_a0_start_back",
                                        PnsOff(o.Position, 0, -1),
                                        o.StartHeight,
                                        o.StateStartTick,
                                        face,
                                        1);
                                    PnsAdd(
                                        PnsObjKey(o, 2, 2) ^ o.StateStartTick,
                                        "ptc_tw_a0_start_bottom",
                                        o.Position,
                                        0,
                                        o.StateStartTick,
                                        face,
                                        0);
                                }
                                else if (o.State == 3)
                                {
                                    if (t >= .3f)
                                    {
                                        PnsAdd(
                                            PnsObjKey(o, 3, 0) ^ o.StateStartTick,
                                            "ptc_tw_a0_loop05",
                                            PnsOff(o.Position, 0, 1),
                                            o.StartHeight,
                                            o.StateStartTick + 18,
                                            face,
                                            2); // f3 TowerLoop_05
                                    }

                                    if (t >= 1.9f)
                                    {
                                        PnsAdd(
                                            PnsObjKey(o, 3, 1) ^ o.StateStartTick,
                                            "ptc_tw_a0_loop_front",
                                            PnsOff(o.Position, 0, 1),
                                            o.StartHeight,
                                            o.StateStartTick + 114,
                                            face,
                                            2); // f5 TowerLoop_Front / _Bottom
                                        PnsAdd(
                                            PnsObjKey(o, 3, 2) ^ o.StateStartTick,
                                            "ptc_tw_a0_loop_bottom",
                                            o.Position,
                                            0,
                                            o.StateStartTick + 114,
                                            face,
                                            0);
                                    }
                                }
                                else if (o.State == 5)
                                {
                                    if (t >= .54f)
                                    {
                                        PnsAdd(
                                            PnsObjKey(o, 5, 0) ^ o.StateStartTick,
                                            "ptc_tw_a1_hex",
                                            PnsOff(o.Position, 0, 1),
                                            o.StartHeight + 180,
                                            o.StateStartTick + 32.4f,
                                            face,
                                            2);
                                    }
                                } // f4 HexagonStartBack_00 TARGET 0 1 180
                                else if (o.State == 7)
                                {
                                    PnsAdd(
                                        PnsObjKey(o, 7, 0) ^ o.StateStartTick,
                                        "ptc_tw_a1_hex",
                                        PnsOff(o.Position, 0, 1),
                                        o.StartHeight + 180,
                                        o.StateStartTick,
                                        face,
                                        2); // f0
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoTcTeleporter:
                            if (o.State == 0)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 0, 0),
                                    "ptc_po_dome",
                                    PnsOff(o.Position, 0, 1),
                                    0,
                                    o.SpawnTick,
                                    face,
                                    2); // DomeExp_02 TARGET 0 1 MAP 0
                            }
                            else
                            {
                                PnsAdd(
                                    PnsObjKey(o, 1, 0),
                                    "ptc_po_tp_end13",
                                    PnsOff(o.Position, 0, 1),
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    2);
                                PnsAdd(
                                    PnsObjKey(o, 1, 1),
                                    "ptc_po_tp_end00",
                                    PnsOff(o.Position, 0, 1),
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    0);
                            }
                            break;
                        case NabelObjectiveKind.ProtoTcTarget:
                        case NabelObjectiveKind.ProtoTcNonTarget:
                        case NabelObjectiveKind.ProtoTcLastTele:
                            PtcMark(o, o.State, 0);
                            if (o.State == 2 && o.Kind != NabelObjectiveKind.ProtoTcTarget)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 2, 0),
                                    "ptc_po_tp_holo",
                                    PnsOff(o.Position, 0, 1),
                                    0,
                                    o.StateStartTick,
                                    face,
                                    2); // Move_Out / Move_In HologramTeleport_00 TARGET 0 1 MAP 0
                            }

                            if (o.State == 3 && o.Kind == NabelObjectiveKind.ProtoTcTarget)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 3, 0),
                                    "ptc_po_chain_last",
                                    PnsOff(o.Position, 0, 1),
                                    o.StartHeight + 60,
                                    o.StateStartTick,
                                    face,
                                    2); // GrabOff
                                PnsAdd(
                                    PnsObjKey(o, 3, 1),
                                    "ptc_po_grab_change",
                                    PnsOff(o.Position, 0, 2),
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    2);
                            }
                            break;
                        case NabelObjectiveKind.ProtoTcMega:
                            PtcMark(o, o.State, o.ArcHeight);
                            break;
                        case NabelObjectiveKind.ProtoTcAssist:
                            PnsAdd(PnsObjKey(o, 0, 0), "ptc_po_assist_dodge", PnsOff(o.Position, 0, 1), 0, o.SpawnTick, face, 2);
                            break; // f0 Boost_Dodge TARGET 0 1 0
                        case NabelObjectiveKind.ProtoTcAttacker:
                            { // B0 on the tower of the room: Counter_Effect_00 / _Cover_00 TARGET 0 1 180
                                var tw = PtcTower(room);

                                if (tw == null)
                                {
                                    break;
                                }

                                PnsAdd(
                                    PnsObjKey(o, 0, 0),
                                    "ptc_po_attacker_counter",
                                    PnsOff(tw.Position, 0, 1),
                                    tw.StartHeight + 180,
                                    o.SpawnTick,
                                    1,
                                    2);
                                PnsAdd(
                                    PnsObjKey(o, 0, 1),
                                    "ptc_po_attacker_cover",
                                    PnsOff(tw.Position, 0, 1),
                                    tw.StartHeight + 180,
                                    o.SpawnTick,
                                    1,
                                    3);
                                break;
                            }
                        case NabelObjectiveKind.ProtoTcDesBoom:
                            if (o.State == 1)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 1, 0),
                                    "ptc_db_cover0",
                                    RaidSimulation.EldirMap(780, 350),
                                    0,
                                    o.StateStartTick,
                                    face,
                                    3); // End_Cover_0 MAP 780 350 COVER
                                float t = A.PnsAge(o);

                                for (int k = 0; k < 5; k++)
                                {
                                    if (t >= k * .2f)
                                    {
                                        PnsAdd(
                                            PnsObjKey(o, 1, 1 + k),
                                            "ptc_db_cover40",
                                            RaidSimulation.EldirMap(780, 200),
                                            0,
                                            o.StateStartTick + 12 * k,
                                            face,
                                            2,
                                            (120 + 20 * k) / 100f);
                                    }
                                }
                            } // T4 x 5, Scale_Boom 100 + 20 per step
                            break;
                        case NabelObjectiveKind.ProtoTcLastBoom:
                            if (o.State == 1)
                            {
                                float t = A.PnsAge(o);

                                for (int k = 0; k < 3; k++)
                                {
                                    if (t >= k * .6f)
                                    {
                                        PnsAdd(
                                            PnsObjKey(o, 1, k),
                                            "ptc_po_lb_bottom",
                                            o.Position,
                                            0,
                                            o.StateStartTick + 36 * k,
                                            face,
                                            0,
                                            o.Hp * .45f / 100f);
                                    }
                                }
                            } // [CHECK TIME EX] 600 [IMMEDIATE]
                            break;
                    }
                }

                // gone since the last frame: the last tower's at-once destroy (Destroy_Effect_00 / BoomDome082_10 / _00), ArcSphereChain_Last_00 of a
                //  nontarget / last_teleporter, mega_warning's Popup2End_00
                for (int i = ptcRecN - 1; i >= 0; i--)
                {
                    var r = ptcRec[i];

                    if (r.Seen)
                    {
                        continue;
                    }

                    long key = -((long)r.Id * 16 + 14) * 64 - 1;

                    if (r.RoomId == room)
                    {
                        if (r.Kind == NabelObjectiveKind.ProtoTcTower && (r.State >= 0 && r.State < 9 || r.State == 9 && r.Age < .2f))
                        {
                            PnsAdd(key, "ptc_tw_de_effect", r.World, r.Z, A.sim.TickIndex, r.Face, 2);
                            PnsAdd(key - 1, "ptc_tw_de_dome10", PnsOff(r.World, 0, 1), r.Z, A.sim.TickIndex, r.Face, 2);
                            PnsAdd(key - 2, "ptc_tw_de_dome00", r.World, 0, A.sim.TickIndex, r.Face, 0);
                        }
                        else if ((r.Kind == NabelObjectiveKind.ProtoTcNonTarget || r.Kind == NabelObjectiveKind.ProtoTcLastTele)
                            && r.State == 3)
                        {
                            PnsAdd(key, "ptc_po_chain_last", PnsOff(r.World, 0, 1), r.Z + 60, A.sim.TickIndex, r.Face, 2);
                        }
                        else if (r.Kind == NabelObjectiveKind.ProtoTcMega)
                        {
                            PnsAdd(key, "ptc_po_mega_end", PnsOff(r.World, 0, -60), 0, A.sim.TickIndex, 1, 3, 1, r.Angle);
                        }
                    }

                    ptcRec[i] = ptcRec[--ptcRecN];
                }
            }

            void PtcMark(NabelObjective o, int state, float angle)
            {
                var r = new PtcRec
                {
                    Id = o.Id,
                    Kind = o.Kind,
                    State = state,
                    RoomId = o.RoomId,
                    World = o.Position,
                    Z = o.StartHeight,
                    Age = A.PnsAge(o),
                    Angle = angle,
                    Face = o.Direction < 0 ? -1 : 1,
                    Seen = true
                };

                for (int i = 0; i < ptcRecN; i++)
                {
                    if (ptcRec[i].Id == o.Id)
                    {
                        ptcRec[i] = r;
                        return;
                    }
                }

                if (ptcRecN < ptcRec.Length)
                {
                    ptcRec[ptcRecN++] = r;
                }
            }

            NabelObjective PtcTower(int room)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcTower && o.RoomId == room)
                    {
                        return o;
                    }
                }

                return null;
            }

            // ---------------- floor pass (called from DrawProtoNsGround after PnsDrawFx(0, 1)) ----------------
            void DrawProtoTcGround(AttackZone clock)
            {
                if (PtcClock(clock) && clock.Age >= 0)
                {
                    PtcBossFx(clock, 0, 0, false);

                    if (A.ViewedRoom == RaidSimulation.BossRoom)
                    {
                        PtcBossWarnings(clock);
                    }
                }

                var list = A.sim.EldirObjects;
                int room = A.ViewedRoom;
                bool bgLight = false;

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
                        case NabelObjectiveKind.ProtoTcRing:
                            {
                                float life = A.PnsLife(o), sc = (100f + 30f * (Mathf.Floor(life / .03f) + 1f)) / 100f; // OBJECT SCALE UPDATE Ring_Scale x 0.01 every 30 ms [IMMEDIATE]
                                A.PnsOnce("ptc_ring", life, A.ScreenAt(o.Position, o.StartHeight), face * sc, sc);
                                break;
                            }
                        case NabelObjectiveKind.ProtoTcTeleporter:
                            if (o.State == 0)
                            {
                                A.AnimaClip("ptc_po_tp_bottom", A.PnsLife(o), A.ScreenAt(PnsOff(o.Position, 0, 1), o.StartHeight), face, 1);
                            }

                            break; // Teleport_Start_Bottom_00 BOTTOM (Teleporter_Loop)
                        case NabelObjectiveKind.ProtoTcTower:
                            if (o.State == 3)
                            {
                                A.DrawSimpleWarningCircleAlpha(
                                    A.ScreenAt(o.Position, 0),
                                    2000,
                                    A.PnsAge(o),
                                    1.9f,
                                    .6f,
                                    0,
                                    0f,
                                    1f); // attack 1 f0: CIRCLE 2000 1900 + 600 NO GAUGE
                            }

                            break;
                        case NabelObjectiveKind.ProtoTcDesBoom:
                            if (o.State == 0)
                            {
                                A.DrawSimpleWarningCircle(
                                    A.ScreenAt(RaidSimulation.EldirMap(780, 350), 0),
                                    3000,
                                    A.PnsAge(o),
                                    ProtoTowerRules.DesWarnMs / 1000f,
                                    .2f,
                                    0); // Des_Warning MAP 780 350 3000, 5000 + 200
                                if (!bgLight)
                                {
                                    bgLight = true;
                                    float t = A.PnsLife(o);
                                    PfzFade(
                                        "ptc_db_bg_light",
                                        t,
                                        A.ScreenAt(RaidSimulation.EldirMap(784, 145), 0),
                                        1,
                                        Mathf.Clamp01(t / .5f));
                                }
                            } // des_background Loop_Effect_Light (one per room, fade in 500)
                            break;
                        case NabelObjectiveKind.ProtoTcLastBoom:
                            if (o.Variant == 1)
                            {
                                float life = A.PnsLife(o);

                                if (life < (ProtoTowerRules.LastWarnMs + 2000) / 1000f)
                                {
                                    A.DrawSimpleWarningCircle(
                                        A.ScreenAt(o.Position, 0),
                                        o.Hp,
                                        life,
                                        ProtoTowerRules.LastWarnMs / 1000f,
                                        2f,
                                        0);
                                }
                            } // Warning_Last 2300, 2720 + 2000
                            break;
                        case NabelObjectiveKind.ProtoTcMega:
                            A.DrawSimpleWarningCircleAlpha(A.ScreenAt(o.Position, 0), 800, A.PnsLife(o), 4.12f, .2f, 1, 0f, 1f);
                            break; // VIOLET NO GAUGE 4120 + 200
                    }
                }
            }

            void PtcTowerBody(NabelObjective o, bool front)
            {
                int face = o.Direction < 0 ? -1 : 1;
                var at = A.ScreenAt(o.Position, o.StartHeight);
                float t = A.PnsAge(o);

                switch (o.State)
                {
                    case 0:
                        if (!front)
                        {
                            for (int k = 0; k < PtcInAppear.Length; k++)
                            {
                                A.PnsOnce(PtcInAppear[k], t, at, face, 1);
                            }

                            A.PnsOnce("ptc_tw_in_core", t, at, face, 1);
                        }
                        else
                        {
                            A.PnsOnce("ptc_tw_in_light", t, at, face, 1);
                        }

                        break;
                    case 1:
                    case 8:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_cannon", t, at, face, 1);
                            A.AnimaClip("ptc_tw_stay", t, at, face, 1);
                        }
                        else
                        {
                            float fade = o.State == 8 ? Mathf.Clamp01(t / .2f) : 1f;
                            PfzFade("ptc_tw_cannon_light", A.PresentationVisualTick / 60f, at, face, fade);
                        }
                        break; // Loop_Light (Incomming f7 / Att_Wait ON SET fade in 200)
                    case 2:
                        if (!front)
                        {
                            A.PnsOnce("ptc_tw_a0_start", t, at, face, 1);
                        }
                        else
                        {
                            A.PnsOnce("ptc_tw_a0_start_core", t, at, face, 1);
                        }

                        break;
                    case 3:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_a0_loop", t, at, face, 1);
                        }

                        break;
                    case 4:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_a0_end", t, at, face, 1);
                        }
                        else
                        {
                            A.PnsOnce("ptc_tw_a0_end_core", t - .5f, at, face, 1);
                            A.PnsOnce("ptc_tw_a0_end01", t - .6f, at, face, 1);
                            A.PnsOnce("ptc_tw_a0_end02", t - .6f, at, face, 1);
                            A.PnsOnce("ptc_tw_a0_end03", t - .6f, at, face, 1);
                            A.PnsOnce("ptc_tw_a0_end_front", t - .6f, at, face, 1);
                        }
                        break; // SUB "5 5" / "6 1..4"
                    case 5:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_a1_start", t, at, face, 1);
                        }
                        else
                        {
                            A.PnsOnce("ptc_tw_a1_start_core", t, at, face, 1);
                        }

                        break;
                    case 6:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_a1_loop", t, at, face, 1);
                        }
                        else
                        {
                            A.AnimaClip("ptc_tw_a1_loop_core", t, at, face, 1);
                        }

                        break;
                    case 7:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_a1_end", t, at, face, 1);
                        }
                        else
                        {
                            A.PnsOnce("ptc_tw_a1_end_core", t, at, face, 1);
                        }

                        break;
                    case 9:
                        if (!front)
                        {
                            A.PnsOnce("ptc_tw_de_cannon1", t, at, face, 1);
                            A.PnsOnce("ptc_tw_de_cannon", t, at, face, 1);
                            A.PnsOnce("ptc_tw_de_body", t, at, face, 1);
                        }
                        else
                        {
                            A.PnsOnce("ptc_tw_de_0", t, at, face, 1);
                            A.PnsOnce("ptc_tw_de_light", t, at, face, 1);
                            A.PnsOnce("ptc_tw_de_light1", t, at, face, 1);
                        }
                        break;
                    case 10:
                        if (!front)
                        {
                            A.AnimaClip("ptc_tw_end_base", t, at, face, 1);
                            A.AnimaClip("ptc_tw_end_core", t, at, face, 1);
                        }
                        else
                        {
                            A.AnimaClip("ptc_tw_end_light", t, at, face, 1);

                            for (int k = 0; k < PtcEndAppear.Length; k++)
                            {
                                A.AnimaClip(PtcEndAppear[k], t, at, face, 1);
                            }
                        }
                        break;
                }
            }

            // ---------------- cover pass: towers (they stand in the corner rooms with no other actor than players), front boss effects, objects ----------------
            void DrawProtoTcCover()
            {
                var clock = PnsClock();

                if (PtcClock(clock) && clock.Age >= 0)
                {
                    PtcBossFx(clock, 2, 3, false);

                    if (A.ViewedRoom != RaidSimulation.BossRoom)
                    {
                        PtcCapture(clock);
                    }
                } // the body pass does not run in the other rooms
                var list = A.sim.EldirObjects;
                int room = A.ViewedRoom;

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
                        case NabelObjectiveKind.ProtoTcTower:
                            PtcTowerBody(o, false);
                            PtcTowerBody(o, true);
                            break;
                        case NabelObjectiveKind.ProtoTcTeleporter:
                            if (o.State == 0)
                            {
                                A.AnimaClip("ptc_po_tp_front", A.PnsLife(o), A.ScreenAt(PnsOff(o.Position, 0, 1), o.StartHeight), face, 1);
                            }

                            break; // Teleport_Start_Front_00 (Teleporter_Loop)
                        case NabelObjectiveKind.ProtoTcTarget:
                        case NabelObjectiveKind.ProtoTcNonTarget:
                        case NabelObjectiveKind.ProtoTcLastTele:
                            {
                                var at = A.ScreenAt(PnsOff(o.Position, 0, 1), o.StartHeight + 60); // Grab_Loop TARGET 0 1 60, FOLLOW
                                if (o.State == 1)
                                {
                                    A.AnimaClip("ptc_po_chain_start", A.PnsAge(o), at, face, 1);
                                }
                                else if (o.State == 2 || o.State == 3 && o.Kind != NabelObjectiveKind.ProtoTcTarget)
                                {
                                    A.AnimaClip("ptc_po_chain_loop", A.PnsAge(o), at, face, 1);
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoTcMega:
                            {
                                float life = A.PnsLife(o);
                                var at = A.ScreenAt(
                                    PnsOff(o.Position, 0, -60),
                                    0); // TARGET 0 -60 0, COVER, FOLLOW PARENT ROTATE (SET CUSTOM ROTATE o:Target_Angle)
                                if (life >= 1f)
                                {
                                    A.PnsTurned("ptc_po_mega_start", life - 1f, at, 1, o.ArcHeight);
                                }

                                if (life >= 1.6f)
                                {
                                    AnimaClip2Turned("ptc_po_mega_loop", life - 1.6f, at, o.ArcHeight);
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoTcAssist:
                            {
                                float life = A.PnsLife(o);
                                var at = A.ScreenAt(o.Position, o.StartHeight);
                                string id = o.Variant == 1
                                    ? "ptc_po_assist_1"
                                    : o.Variant == 2 ? "ptc_po_assist_2" : o.Variant == 3 ? "ptc_po_assist_3" : "ptc_po_assist_0";
                                A.PnsOnce(id, life, at, face, 1);
                                A.PnsTurned(
                                    "ptc_po_assist_boost",
                                    life,
                                    A.ScreenAt(PnsOff(o.Position, 0, 1), o.StartHeight + 100),
                                    face,
                                    o.ArcHeight);
                                break;
                            } // Boost_00 TARGET 0 1 100, FOLLOW, ROTATE o:Angle
                    }
                }
            }

            void AnimaClip2Turned(string id, float t, Vector2 at, float deg)
            {
                var saved = A.MapSpace(at);

                if (deg != 0)
                {
                    RotateLocal(-deg, at);
                }

                A.AnimaClip(id, t, at, 1, 1);
                GUI.matrix = saved;
            }
            // ---------------- boss warnings (boss room) ----------------
            float ptcBoxDeg;
            int ptcBoxKey = int.MinValue;

            void PtcBossWarnings(AttackZone clock)
            {
                int a = clock.SourceAction - PtcBase;
                float age = clock.Age + A.PresentationExtrapolation();
                int face = clock.Facing < 0 ? -1 : 1;
                var boss = A.ScreenAt(A.sim.Boss.Position, 0);

                switch (a)
                {
                    case 1:
                        A.DrawSimpleWarningCircle(
                            A.ScreenAt(RaidSimulation.EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY), 0),
                            800,
                            age,
                            2.18f,
                            .2f,
                            0);
                        break; // _0 B2
                    case 6:
                        if (age < 2.48f + .2f)
                        {
                            A.DrawSimpleWarningCircle(
                                A.ScreenAt(PnsOff(A.sim.Boss.Position, face * 50f, 0), 0),
                                700,
                                age - 1.78f,
                                .7f,
                                .2f,
                                0); // f5 B4 PARENT 50 0, following
                        }

                        A.DrawSimpleWarningRing(boss, 1100, 600, age - 2.48f, 1.2f, .2f, 0);
                        break; // f7 B5 RING 1100 / 600, following
                    case 7:
                        A.DrawSimpleWarningCircle(boss, 700, age, 1.44f, .2f, 0);
                        break; // f0 B1, following
                    case 8:
                        { // f4 / f9 / f14 BOX 1600 x 80 PARENT 0 0, TIME FOR BOX ANGLE TO FOLLOW TARGET = TIME; f22 six NO GAUGE boxes
                            float st = age < 1.98f
                                ? .54f
                                : age < 2.82f ? 1.98f : 2.82f,
                                time = st == .54f ? 1.2f : .6f,
                                post = .3f,
                                t = age - st;

                            if (t >= 0 && t < time + post)
                            {
                                int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 8 + (st == .54f ? 0 : st == 1.98f ? 1 : 2);

                                if (t < time || key != ptcBoxKey)
                                {
                                    var tp = PtcTargetPx(clock.TargetId);

                                    if (tp.HasValue)
                                    {
                                        var b = RaidSimulation.EldirPx(A.sim.Boss.Position);
                                        ptcBoxDeg = Mathf.Atan2(-(tp.Value.y - b.y), tp.Value.x - b.x) * Mathf.Rad2Deg;
                                        ptcBoxKey = key;
                                    }
                                }

                                if (ptcBoxKey == key)
                                {
                                    PtcBox(A.sim.Boss.Position, 1600, 80, ptcBoxDeg, t, time, post, false);
                                }
                            }

                            if (age >= 4.35f)
                            {
                                float t2 = age - 4.35f;
                                PtcBox(A.sim.Boss.Position, 1000, 60, 0, t2, 1f, .2f, true);
                                PtcBox(A.sim.Boss.Position, 1000, 60, 20, t2, 1f, .2f, true);
                                PtcBox(A.sim.Boss.Position, 1000, 60, -20, t2, 1f, .2f, true);
                                PtcBox(A.sim.Boss.Position, 1000, 60, 180, t2, 1f, .2f, true);
                                PtcBox(A.sim.Boss.Position, 1000, 60, 200, t2, 1f, .2f, true);
                                PtcBox(A.sim.Boss.Position, 1000, 60, 160, t2, 1f, .2f, true);
                            }

                            break;
                        }
                    case 10:
                        A.DrawSimpleWarningRing(boss, 1400, 600, age - 4.52f, 1.86f, .2f, 0);
                        break; // f33 B6
                    case 11:
                        if (age >= .44f)
                        {
                            var b = RaidSimulation.EldirPx(A.sim.Boss.Position);
                            float y = b.y + (b.y < 330f ? 60f : -60f); // f3 B3 / B4: MAP 0 PARENT +-60, RIGHT, 2000 x 250
                            PtcBox(RaidSimulation.EldirMap(0, y), 2000, 250, 0, age - .44f, 1.26f, 1f, false);
                        }
                        break;
                }
            }

            // a SIMPLE WARNING BOX: from its POS forward w along deg (positive = up on screen), h wide
            void PtcBox(Vector2 world, float w, float h, float deg, float t, float time, float post, bool noGauge)
            {
                if (t < 0 || t >= time + post)
                {
                    return;
                }

                var at = A.ScreenAt(world, 0);
                var saved = A.MapSpace(at);

                if (deg != 0)
                {
                    RotateLocal(-deg, at);
                }

                A.DrawSimpleWarningBox(at + new Vector2(w * .5f, 0), w, h, t, time, post, 0, noGauge);
                GUI.matrix = saved;
            }

            Vector2? PtcTargetPx(int id)
            {
                var ps = A.sim.Players;

                for (int i = 0; i < ps.Count; i++)
                {
                    if (ps[i].Id == id && !ps[i].Departed)
                    {
                        Vector2 shown;
                        var w = A.displayPositions.TryGetValue(id, out shown) ? shown : (Vector2)ps[i].Position;
                        return RaidSimulation.EldirPx(w);
                    }
                }

                return null;
            }

            // ---------------- HUD: NUMBERSET + TARGET CASTING (called from DrawNabelElementHud) ----------------
            internal void DrawProtoTcHud()
            {
                if (!PnsPhase)
                {
                    return;
                }

                var clock = PnsClock();

                if (!PtcClock(clock))
                {
                    return;
                }

                int state = Mathf.RoundToInt(clock.AngleDegrees);
                float left = clock.RotationDegrees;
                const float k = 1280f / 1067f;
                float w = 118 * k, gx = 640 - w * .5f, gtop = 620 - 21 * k;

                if (clock.Offset.y >= 1)
                { // proc B12 [NUMBERSET IMAGE DRAW START] ... [DRAW BEFORE CASTING UI] (the v204 Frenzy tokens)
                    var p = new Vector2(gx + 4.4f * k, gtop + 24.3f * k);
                    A.AnimaClip("pfz_ui_background", A.PresentationVisualTick / 60f, p, k, k);
                    int v = Mathf.Clamp(Mathf.RoundToInt(clock.InnerRadius), 0, ProtoTowerRules.TowerNumMax);
                    PfzNumber(PfzCountText[v], p + new Vector2(60 * k, -35 * k), Mathf.RoundToInt(14 * k));
                }

                if (left < 0)
                {
                    return;
                }

                if (state == 1)
                {
                    PfzGauge(left / ProtoTowerRules.PatternTimerMs, new Color32(255, 0, 0, 255), Color.white, "보안 시스템 구축", Color.white);
                }
                else if (state == 2)
                {
                    PfzGauge(
                        left / ProtoTowerRules.PatternTimerMs,
                        new Color32(75, 75, 75, 255),
                        new Color32(150, 150, 150, 255),
                        "보안 시스템 구축",
                        new Color32(75, 75, 75, 255)); // B22 NEXT BEHAVIOR WHEN STAND colours
                }
                else if (state == 3)
                {
                    PfzGauge(left / ProtoTowerRules.GroggyCastMs, new Color32(0, 255, 0, 255), Color.white, "오류 복구", Color.white);
                }
                else if (state == 4)
                {
                    PfzGauge(
                        left / ProtoTowerRules.Cast1Ms,
                        new Color32(255, 0, 0, 255),
                        Color.white,
                        "",
                        Color.white); // _1 [NAME] 0x5a61503 unresolved, no caption
                }
            }
            int ptcFxRoom = -1;

            // the shared effect list holds world points of one room: cleared when this client's viewed room changes (sends / returns / Map_Out)
            void PtcRoomGuard()
            {
                if (A.ViewedRoom != ptcFxRoom)
                {
                    ptcFxRoom = A.ViewedRoom;

                    if (pnsFxN > 0)
                    {
                        pnsFxN = 0;
                        pnsFxKeys.Clear();
                    }

                    ptcRecN = 0;
                }
            }

            void ResetProtoTcClient()
            {
                ptcRecN = 0;
                ptcBoxKey = int.MinValue;
                ptcFxRoom = -1;
            }
        }
    }
}
