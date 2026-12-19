using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v194: presentation of the prototype's (선각자 엘디르, Eldir phase 2) normal attack groups Normal_Slash_0 / 1 / 2 (server
    //  RaidSimulation.ProtoNormalSlash.cs; spec Research/prototype-ai-20261115/NORMAL-SLASH-SPEC.md). Draws only what the server syncs:
    //  the clock zone ProtoNsClock (SourceAction = group x 10 + action, Facing, Offset = (boss z px, Parrying_Attack), Age) and the
    //  EldirObjects Proto* kinds. Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-normalslash-20261115/
    //  stages.json, 113 stages, ids pns_*); every placement below is the act script's own [CREATE ANIMATION OBJECT] / [CREATE SIMPLE
    //  WARNING] (Research/prototype-ai-20261115/action/4646xx, pobj/59xxxx).
    //   body    Attack_On / Attack_Off / Normal_Slash_g_00 / _01 / _02_NonParry / _02_Parry on the clock's age (Pre has no length), at the
    //           boss's floor point lifted by the synced z, facing the clock's Facing.
    //   boss effects (per action, ms from its start): FOLLOW AXIS effects ride the body (Slash_0..3_00 of _0_0 / _1_0, Boost_Dodge,
    //           BoostBack_00 / Boost_00 with ROTATE 0, Ring_Slash_Effect_02 x 1.2, CloakSpinBHit_Slash); the others stay where the boss was
    //           (Slash_k_Bottom_00, BoostStart / EndSmoke, Slash_1_00 of _0_1, SpinCrackA_00 x 1.2, Slash_Last_0_00, PileBunkerStart_00 / 03 /
    //           06, PileBunkerEnd_00 / 03, Jump_Slash_0_00, CloakSpinA_11 / _00, BoostUpSmoke_00, the 10 Normal_Slash_illustion afterimages
    //           of _1_1 every 80 ms from 1120, the parry's Counter_Effect_00 / _Cover_00 at TARGET 30 / z 70 and JustFrameEffect
    //           BoostEndSmoke_00 every 150 ms while its T3 / T4 runs).
    //   warnings (original SIMPLE WARNING renderer): _0_0 f5 CIRCLE 600 at 100 px in front 2000 + 200; _0_2 / _1_2 RING 1000 / 500 and
    //           1400 / 500 from 300 ms, 1120 + 200, following; _2_0 RING 1400 / 500 from 400, 960 + 200; _2_1 f17 BOX 600 x 100 forward of
    //           the boss 200 + 200 NO GAUGE (VIOLET while Parrying_Attack == 1); _2_2 f15 RING 2000 / 600 1120 + 1000; target_warning CIRCLE
    //           Warning_Distance / Warning_Time + In_Warning_Distance / Follow_Time NO GAUGE BG ALPHA 0 (VIOLET when Parrying_Object 1);
    //           normal_slash_target CIRCLE 600 200 + 200 NO GAUGE; pulse_bullet CIRCLE 300 1500 + 200 BG ALPHA 30 (Loop) / 1150 + 200 NO
    //           GAUGE (Changing); slash_line BOX 3000 x 80 from 1000 px behind the line along angle A, 1860 + 100.
    //   objects  ring_slash: Bottom_RingAttack_Shadow (fade in 300 / out 500 at Ring_End) at the synced Ring_Scale, Glow every 30 ms of
    //           the expansion, Last_Warning 500 ms into Ring_Loop, ring_slash_effect's RingAttack_Up / Down Start / Loop / End halves at
    //           POS y -/+ 125 x S / 100 (the halves' own init_Ring: Ring_Scale S -> 400 in 20 steps of 30 ms, Expension_Speed_Y -/+ 600);
    //           pulse_bullet: Start (PulseBullet_02 + SUB 00 / 01 below, 03..09 above), BulletStart_Effect_00, Loop / Chase (PulseBullet_Loop
    //           _00 + _01), Target_CrssHair_Bottom_00 / _00, Boom (PulseExpSphere_00 above z 50, else PulseExpHalfSphere_Front + _00),
    //           PulseHit_00 when converted, ArchArrowCrack_00 / _04 at the arrow's end; converter: Casting_Front_00 / Casting_Back on the
    //           boss, then Change_Effect_00 / DownAttack_10 / DownAttack_00; normal_slash_target: ScanField_00 (65 %), ScanField_End_00 when
    //           it goes; scrren_slash_thin: PusleLine_Front00 + PusleLine_01 turned by Rotate, PusleLine_End_00; slash_line: CloakSpinBHit
    //           _Slash + SlashD, CloakSpinBHit_00 / _15 at the boss + Shot_Ani (Interval_Base 200); slash_line_disc: DiscSide / Up / Down_00
    //           turned by Animation_Angle, DiscCast_00 + DiscCrack*_00 every 100 ms, DiscUp_Last_00 when it goes; slash_line_bottom:
    //           HitCrack_Start / Loop / End stacks (BASE + SUB ANIs) and HitCrack_06.
    // Readings (not engine-confirmed): [FOLLOW PARENT SCALE] = the clip takes the parent's object scale (Ring_Scale / 100); the halves'
    //  SET SPEED Y is px / s (the server's reading for the disc, spec [미확인 13]); an effect that does not follow is placed where the boss
    //  (object) is on the frame this client first sees it; draw layers: BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER
    //  parts in the cover pass (the upper ring half in the floor pass, the lower one over the actors).
    //  converted bullet's ArchArrowLoopA_00 (Arrow_Chase_0, follows) and ArchArrowEnd_00 (Arrow_End f0, TARGET 0 -1 MAP 0) are drawn turned by
    //  o:Animation_Angle = getAngle(x, y - z, Dest_X, Dest_Y - Dest_Z (30), getDir()) from the synced Changing point / z (Anchor / Hp of the
    //  arrow's move record), Destination and Direction.
    // Not drawn: Boost_00 / BoostBack_00 turned by o:Dash_Angle (_0_1, _1_0, _2_0, _2_1): the angle's inputs (the target / warning at that frame)
    //  are not synced and the server does not send the angle for Normal_Slash (it does for Dash_Attack); ArchArrowStart_00 / PulseBullet_Change_00
    //  (Changing): also [SCALE PERCENT] o:Animation_Size = distance(...) / 250 from the Loop, and distance() is not engine-confirmed; BoostStartSmoke_End_00 (_2_1 f2: not in the current
    //  [MAP EDGE CLIPPING Y POS]; the Loop warning of a bullet converted while warned (spec [미확인 20]); slash_line_bottom SET DIRECTION
    //  RANDOM (the server keeps facing 1); slash_line_clipping (shader mask), background_object, the converter's TARGET CASTING gauge,
    //  sounds, SHAKING, FLASH SCREEN; layers whose image is missing from this install (common light076_etc / wave056, bakal ember,
    //  hermitergon shine01) stay empty; eldirh_2phase.img frame 174 is malformed in the game's pack (unused by these clips).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PnsBodyIds ={
   "pns_body_on","pns_body_0_0","pns_body_0_1","pns_body_0_2","pns_body_0_p","pns_body_off",
   "pns_body_on","pns_body_1_0","pns_body_1_1","pns_body_1_2","pns_body_1_p","pns_body_off",
   "pns_body_on","pns_body_2_0","pns_body_2_1","pns_body_2_2","pns_body_2_p","pns_body_off"};
            static readonly string[] PnsBulletLow = { "pns_pb_pulsebullet_00", "pns_pb_pulsebullet_01" },
             PnsBulletHigh =
             {
                 "pns_pb_pulsebullet_03",
                 "pns_pb_pulsebullet_04",
                 "pns_pb_pulsebullet_05",
                 "pns_pb_pulsebullet_06",
                 "pns_pb_pulsebullet_07",
                 "pns_pb_pulsebullet_08",
                 "pns_pb_pulsebullet_09"
             },
             PnsCrackStart =
             {
                 "pns_sl_hitcrack_start_00",
                 "pns_sl_hitcrack_start_01",
                 "pns_sl_hitcrack_start_02",
                 "pns_sl_hitcrack_start_03"
             },
             PnsCrackLoop = { "pns_sl_hitcrack_loop_00", "pns_sl_hitcrack_loop_01", "pns_sl_hitcrack_loop_02" },
             PnsCrackEnd = { "pns_sl_hitcrack_00", "pns_sl_hitcrack_01", "pns_sl_hitcrack_02", "pns_sl_hitcrack_03" };

            // ---------------- boss effects of each action (phase = SourceAction, ms from the action's start) ----------------
            // Layer 0 BOTTOM, 1 behind the body (TARGET y < 0), 2 NORMAL, 3 COVER. Follow = [FOLLOW AXIS TO TARGET] 1 1 1 (rides the body).
            struct PnsBfx
            {
                public int Phase, Ms, Layer;
                public string Id;
                public float Dx, Dz, Scale;
                public bool Follow, MapZero;
            }

            static PnsBfx Pb(
                int phase,
                int ms,
                string id,
                int layer,
                bool follow = false,
                float dz = 0,
                float scale = 1,
                bool mapZero = false,
                float dx = 0) =>
             new PnsBfx
             {
                 Phase = phase,
                 Ms = ms,
                 Id = id,
                 Layer = layer,
                 Follow = follow,
                 Dz = dz,
                 Scale = scale,
                 MapZero = mapZero,
                 Dx = dx
             };
            static readonly PnsBfx[] PnsBossTable = PnsBuildTable();

            static PnsBfx[] PnsBuildTable()
            {
                var t = new List<PnsBfx>();
                const string start = "pns_dash_booststartsmoke_00",
                    end = "pns_dash_boostendsmoke_00",
                    dodge = "pns_dash_boost_dodge",
                    back = "pns_dash_boostback_dodge";
                // Normal_Slash_0
                t.Add(Pb(1, 2720, "pns_fx_slash3", 2, true));
                t.Add(Pb(1, 2720, "pns_fx_slash3_b", 0));                                  // _0_0 T1 B1
                t.Add(Pb(2, 1600, dodge, 2, true));
                t.Add(Pb(2, 1600, start, 0, mapZero: true));
                t.Add(Pb(2, 1800, end, 0));                    // _0_1 B2 / B3
                t.Add(Pb(2, 1850, "pns_fx_slash1", 2));
                t.Add(Pb(2, 1850, "pns_fx_slash1_b", 0));                                        // _0_1 B4
                t.Add(Pb(3, 0, "pns_dash_boostback_00", 2, true, dz: 100));
                t.Add(Pb(3, 0, back, 2, true));
                t.Add(Pb(3, 0, start, 0, mapZero: true));// _0_2 B0 (ROTATE 0)
                t.Add(Pb(
                    3,
                    300,
                    end,
                    0,
                    mapZero: true));                                                                               // _0_2 B1
                t.Add(Pb(3, 1420, "pns_fx_ring02", 2, true, scale: 1.2f));
                t.Add(Pb(3, 1420, "pns_fx_spincrack", 0, scale: 1.2f));          // _0_2 B7
                                                                                 // Normal_Slash_1
                int[] dash = { 1640, 2660, 3660 }, hit = { 1980, 3000, 4000 };

                for (int k = 0; k < 3; k++)
                {
                    t.Add(Pb(11, dash[k], dodge, 2, true));
                    t.Add(Pb(11, dash[k], start, 0, mapZero: true));                                    // _1_0 B2 / B6 / B10
                    t.Add(Pb(11, hit[k], end, 0, mapZero: true));
                    t.Add(Pb(11, hit[k], "pns_fx_slash" + k, 2, true));
                    t.Add(Pb(11, hit[k], "pns_fx_slash" + k + "_b", 0)); // B3 / B7 / B11
                }

                t.Add(Pb(
                    12,
                    1120,
                    "pns_dash_boostupsmoke_00",
                    0));                                                                   // _1_1 B2
                for (int k = 0; k < 10; k++)
                {
                    t.Add(Pb(
                        12,
                        1120 + 80 * k,
                        "pns_illusion",
                        1));                                                     // _1_1 T2 CHECK TIME EX 80 REPEAT 10 IMMEDIATE
                }

                t.Add(Pb(
                    12,
                    1841,
                    "pns_fx_cloakb",
                    2,
                    true));                                                                         // _1_1 B5
                t.Add(Pb(13, 0, "pns_dash_boostback_00", 2, true, dz: 100));
                t.Add(Pb(13, 0, back, 2, true));
                t.Add(Pb(13, 0, start, 0, mapZero: true));
                t.Add(Pb(13, 300, end, 0, mapZero: true));
                t.Add(Pb(13, 1420, "pns_fx_last0", 2));                                       // _1_2 B1 / B7
                                                                                              // Normal_Slash_2
                t.Add(Pb(21, 0, back, 2, true));
                t.Add(Pb(21, 0, start, 0, mapZero: true));
                t.Add(Pb(21, 400, end, 0, mapZero: true));
                t.Add(Pb(21, 1360, "pns_fx_last0", 2)); // _2_0 B3 / B4 / B10
                t.Add(Pb(22, 0, dodge, 2, true));
                t.Add(Pb(22, 0, start, 0, mapZero: true));
                t.Add(Pb(22, 2420, dodge, 2, true));
                t.Add(Pb(22, 2420, start, 0, mapZero: true)); // _2_1 B1 / B8
                t.Add(Pb(22, 3720, "pns_pilebunkerstart_06", 2));
                t.Add(Pb(22, 3720, "pns_pilebunkerstart_03", 2));
                t.Add(Pb(22, 3720, "pns_pilebunkerstart_00", 1)); // B16
                t.Add(Pb(22, 3820, "pns_pilebunkerend_03", 2));
                t.Add(Pb(22, 3820, "pns_pilebunkerend_00", 1));                         // B12
                t.Add(Pb(23, 0, "pns_dash_boost_00", 2, true, dz: 100));
                t.Add(Pb(23, 0, dodge, 2, true));
                t.Add(Pb(23, 0, start, 0, mapZero: true));// _2_2 B0 / B1 (ROTATE 0)
                t.Add(Pb(23, 400, end, 0, mapZero: true));
                t.Add(Pb(23, 2800, "pns_fx_jump", 2));                                         // B2 / B5
                t.Add(Pb(23, 4160, "pns_fx_cloaka11", 2));
                t.Add(Pb(23, 4160, "pns_fx_cloaka00", 0, mapZero: true));                      // B8
                                                                                               // _k_Parry: Counter_Effect TARGET 30 1 70; JustFrameEffect/BoostEndSmoke_00 on T3 / T4 [CHECK TIME] 150 while it is on
                for (int g = 0; g < 3; g++)
                {
                    int ph = g * 10 + 4;
                    t.Add(Pb(ph, 0, "pns_jf_counter_effect_00", 2, dz: 70, dx: 30));
                    t.Add(Pb(ph, 0, "pns_jf_counter_effect_cover_00", 3, dz: 70, dx: 30));
                }

                for (int ms = 150; ms < 1260; ms += 150)
                {
                    t.Add(Pb(4, ms, "pns_jf_boostendsmoke_00", 0));   // T3 on at 0, off at f5 (1260)
                }

                for (int ms = 700; ms < 1350; ms += 150)
                {
                    t.Add(Pb(14, ms, "pns_jf_boostendsmoke_00", 0));  // T4 on at f4 (550), off at f7 (1350)
                }

                for (int ms = 150; ms < 1020; ms += 150)
                {
                    t.Add(Pb(24, ms, "pns_jf_boostendsmoke_00", 0));  // T3 on at 0, off at f6 (1020)
                }

                return t.ToArray();
            }

            // phase 5j: 18 lines moved to RaidDemoApp.ProtoShared.cs
            // a world point moved by (dx, dy) map px
            static Vector2 PnsOff(Vector2 world, float dx, float dy)
            {
                var p = RaidSimulation.EldirPx(world);
                return RaidSimulation.EldirMap(p.x + dx, p.y + dy);
            }

            AttackZone PnsClock()
            {
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.ProtoNsClock)
                    {
                        return zones[i];
                    }
                }

                return null;
            }
            bool PnsPhase => A.sim != null && A.sim.IsNabel && A.sim.NabelStage == 1 && A.sim.NabelBossPhase == 2;

            bool ProtoNsZone(AttackZone z) => z.Tag != null
                && (z.Tag.StartsWith(
                    "ProtoNs",
                    StringComparison.Ordinal) || z.Tag.StartsWith(
                        "ProtoDa",
                        StringComparison.Ordinal) || z.Tag.StartsWith(
                            "ProtoSp",
                            StringComparison.Ordinal) || z.Tag.StartsWith(
                                "ProtoCf",
                                StringComparison.Ordinal) || z.Tag.StartsWith(
                                    "ProtoDd",
                                    StringComparison.Ordinal) || z.Tag.StartsWith(
                                        "ProtoLs",
                                        StringComparison.Ordinal) || z.Tag.StartsWith(
                                            "ProtoIs",
                                            StringComparison.Ordinal) || z.Tag.StartsWith(
                                                "ProtoOl",
                                                StringComparison.Ordinal) || z.Tag.StartsWith(
                                                    "ProtoSd",
                                                    StringComparison.Ordinal) || z.Tag.StartsWith(
                                                        "ProtoFz",
                                                        StringComparison.Ordinal) || z.Tag.StartsWith(
                                                            "ProtoTc",
                                                            StringComparison.Ordinal)); // v205 + Tower_Calling hits; v204 + Frenzy hits; v203 + Sword_Dance hits; v195 + Dash_Attack hits, v196 + Spinning hits, v198 + Crack_Field area hits, v199 + Dril_Drop hits, v200 + Laser_Surge hits, v201 + Infinity_Slash ring hits, v202 + Overload hits
                                                                                        // phase 5j: 2 lines moved to RaidDemoApp.ProtoShared.cs
                                                                                        // ---------------- effects that stay where they were made ----------------
            struct PnsFx
            {
                public long Key;
                public string Id;
                public Vector2 World;
                public float Z, Start, Scale, Deg, FadeIn;
                public int Face, Layer;
            }
            readonly PnsFx[] pnsFx = new PnsFx[512];
            int pnsFxN;
            readonly HashSet<long> pnsFxKeys = new HashSet<long>(); // v195 512 (Dash_Attack drones / Drill_Term effects)
                                                                    // start in sim ticks; added once per key, and only while the clip has not finished
            void PnsAdd(
                long key,
                string id,
                Vector2 world,
                float z,
                float start,
                int face,
                int layer,
                float scale = 1,
                float deg = 0,
                float fadeInMs = 0)
            {
                if (pnsFxN >= pnsFx.Length || pnsFxKeys.Contains(key) || (A.PresentationVisualTick - start) / 60f >= A.PnsLen(id))
                {
                    return;
                }

                pnsFxKeys.Add(key);
                pnsFx[pnsFxN++] = new PnsFx
                {
                    Key = key,
                    Id = id,
                    World = world,
                    Z = z,
                    Start = start,
                    Scale = scale,
                    Deg = deg,
                    FadeIn = fadeInMs / 1000f,
                    Face = face < 0 ? -1 : 1,
                    Layer = layer
                };
            }

            void PnsExpire()
            {
                int n = 0;

                for (int i = 0; i < pnsFxN; i++)
                {
                    var e = pnsFx[i];

                    if ((A.PresentationVisualTick - e.Start) / 60f >= A.PnsLen(e.Id))
                    {
                        pnsFxKeys.Remove(e.Key);
                        continue;
                    }

                    pnsFx[n++] = e;
                }

                for (int i = n; i < pnsFxN; i++)
                {
                    pnsFx[i] = default(PnsFx);
                }

                pnsFxN = n;
            }

            void PnsDrawFx(int fromLayer, int toLayer)
            {
                for (int i = 0; i < pnsFxN; i++)
                {
                    var e = pnsFx[i];

                    if (e.Layer < fromLayer || e.Layer > toLayer)
                    {
                        continue;
                    }

                    float t = (A.PresentationVisualTick - e.Start) / 60f;

                    if (t < 0)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(e.World, e.Z);
                    var keep = A.animaClipTint;

                    if (e.FadeIn > 0)
                    {
                        A.animaClipTint = new Color(1, 1, 1, Mathf.Clamp01(t / e.FadeIn)); // v195 [CREATE FADE IN]
                    }

                    if (e.Deg != 0)
                    {
                        A.PnsTurned(e.Id, t, at, e.Face, e.Deg, e.Scale);
                    }
                    else
                    {
                        A.PnsOnce(e.Id, t, at, e.Face * e.Scale, e.Scale);
                    }

                    A.animaClipTint = keep;
                }
            }

            static long PnsObjKey(NabelObjective o, int state, int idx) => -(((long)o.Id * 16 + state) * 64 + idx) - 1;
            // ---------------- the body (actor pass; called from DrawNabelBoss) ----------------
            int pnsCapKey = -1, pnsCapSlot = -1;

            internal bool DrawProtoNsBody(Vector2 at)
            {
                if (!PnsPhase || A.sim.Boss.StaggerTime > 0)
                {
                    return false;
                }

                var clock = PnsClock();

                if (clock == null || clock.Age < 0)
                {
                    return false;
                }

                int phase = clock.SourceAction;

                if (phase >= ProtoTowerRules.SrcBase)
                {
                    return DrawProtoTcBody(
                        clock,
                        phase - ProtoTowerRules.SrcBase); // v205: 140.. = Tower_Calling + Map_Out (group 12, action = SourceAction - 140; RaidDemoApp.ProtoTowerCalling.cs)
                }

                if (phase >= ProtoFrenzyRules.SrcBase)
                {
                    return DrawProtoFzBody(
                        clock,
                        phase - ProtoFrenzyRules.SrcBase); // v204: 130.. = Frenzy (group 11, action = SourceAction - 130; RaidDemoApp.ProtoFrenzy.cs)
                }

                int g = phase >= 110
                    ? ProtoSdGroupClient
                    : phase == 100 ? 9 : phase / 10,
                    a = phase >= 110
                        ? phase - 110
                        : phase == 100
                            ? 10
                            : phase % 10; // v202: 100 = Overload_2_End is group 9 (action 10); v203: 110..125 = Sword_Dance (group 10, action = SourceAction - 110)
                if (g == ProtoSdGroupClient)
                {
                    return DrawProtoSdBody(clock, a); // v203 Sword_Dance (RaidDemoApp.ProtoSwordDance.cs)
                }

                if (g == ProtoOlGroupClient)
                {
                    return DrawProtoOlBody(clock, phase - 90); // v202 Overload (RaidDemoApp.ProtoOverload.cs)
                }

                if (g == ProtoDaGroupClient)
                {
                    return DrawProtoDaBody(clock, a); // v195 Dash_Attack (RaidDemoApp.ProtoDashAttack.cs)
                }

                if (g == ProtoSpGroupClient)
                {
                    return DrawProtoSpBody(clock, a); // v196 Spinning (RaidDemoApp.ProtoSpinning.cs)
                }

                if (g == ProtoCfGroupClient)
                {
                    return DrawProtoCfBody(clock, a); // v198 Crack_Field (RaidDemoApp.ProtoCrackField.cs)
                }

                if (g == ProtoDdGroupClient)
                {
                    return DrawProtoDdBody(clock, a); // v199 Dril_Drop (RaidDemoApp.ProtoDrilDrop.cs)
                }

                if (g == ProtoLsGroupClient)
                {
                    return DrawProtoLsBody(clock, a); // v200 Laser_Surge (RaidDemoApp.ProtoLaserSurge.cs)
                }

                if (g == ProtoIsGroupClient)
                {
                    return DrawProtoIsBody(clock, a); // v201 Infinity_Slash (RaidDemoApp.ProtoInfinitySlash.cs)
                }

                if (g < 0 || g > 2 || a < 0 || a > 5)
                {
                    return false;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                PnsConverterCast(body, face, false);
                bool drawn = A.AnimaClip(PnsBodyIds[g * 6 + a], age, body, 1.05f * face, 1.05f);
                var table = PnsBossTable;

                for (int i = 0; i < table.Length; i++)
                {
                    var e = table[i];

                    if (!e.Follow || e.Phase != phase)
                    {
                        continue;
                    }

                    float s = e.Scale;
                    A.PnsOnce(e.Id, age - e.Ms / 1000f, A.ScreenAt(A.sim.Boss.Position, z + e.Dz), face * s, s);
                }

                PnsConverterCast(body, face, true);

                // --capture-anima-states: a screenshot every 500 ms of each action (QA only)
                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 32 + phase;

                    if (key != pnsCapKey)
                    {
                        pnsCapKey = key;
                        pnsCapSlot = -1;
                    }

                    if (slot != pnsCapSlot)
                    {
                        pnsCapSlot = slot;
                        Qa.Capture("proto-ns-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // pulse_bullet_converter Pulse_Bullet_Casting: Casting_Back (TARGET y -1) / Casting_Front_00 (y 1) on the boss, FOLLOWING TARGET FLIP
            void PnsConverterCast(Vector2 body, int face, bool front)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoBulletConverter || o.State != 0)
                    {
                        continue;
                    }

                    A.PnsOnce(front ? "pns_cv_casting_front_00" : "pns_cv_casting_back", A.PnsAge(o), body, face, 1);
                }
            }

            // ---------------- floor pass: BOTTOM parts, effects behind the body, warnings ----------------
            void DrawProtoNsGround()
            {
                if (!PnsPhase)
                {
                    if (pnsFxN > 0 || pnsSeen.Count > 0)
                    {
                        pnsFxN = 0;
                        pnsFxKeys.Clear();
                        pnsSeen.Clear();
                    }

                    pcfSeenN = pcfEndN = 0;
                    ResetProtoIsClient();
                    ResetProtoOlClient();
                    ResetProtoSdClient();
                    ResetProtoFzClient();
                    ResetProtoTcClient();
                    return;
                } // v205 + Tower_Calling records // v204 + Frenzy records; v203 + Sword_Dance records // v198 + Crack_Field warnings, v201 + Infinity_Slash marks, v202 + Overload records
                PtcRoomGuard(); // v205: the effect list is per viewed room (RaidDemoApp.ProtoTowerCalling.cs)
                PnsExpire();
                var clock = PnsClock();
                bool bossRoom = A.ViewedRoom == RaidSimulation.BossRoom; // v205: the boss-room patterns' parts are not drawn in the other rooms (players sent out by Tower_Calling / Frenzy)
                if (PtcClock(clock) && clock.Age >= 0)
                {
                    PtcBossFx(clock, 0, 3, true); // v205 Tower_Calling one-shot boss effects (boss room only)
                }

                if (bossRoom && clock != null && clock.Age >= 0)
                {
                    PnsBossFx(clock);
                    PdaAddFx(clock);
                    PspAddFx(clock);
                    PcfAddFx(clock);
                    PddAddFx(clock);
                    PlsAddFx(clock);
                    PisAddFx(clock);
                    PolAddFx(clock);
                    PsdAddFx(clock);
                } // v203 + Sword_Dance; v195 + Dash_Attack, v196 + Spinning, v198 + Crack_Field, v199 + Dril_Drop, v200 + Laser_Surge, v201 + Infinity_Slash, v202 + Overload
                PnsObjectFx();

                if (bossRoom)
                {
                    PdaObjectFx();
                    PspObjectFx();
                    PcfObjectFx();
                    PddObjectFx();
                    PlsObjectFx();
                    PolObjectFx();
                    PsdObjectFx();
                }

                PtcObjectFx(); // v205 + Tower_Calling object effects of the viewed room; // v203 + Sword_Dance object ends; v199 + Dril_Drop cracks, v200 + Laser_Surge circle ends, v202 + Overload object parts
                DrawProtoFzDark(); // v204 Frenzy: the rooms' darkness ([layer level] -1) with the sight cut out, BG_Red, sights, room floor parts (RaidDemoApp.ProtoFrenzy.cs)
                PnsDrawFx(0, 1);
                DrawProtoFzGround(clock); // v204 Frenzy boss BOTTOM effects
                DrawProtoTcGround(clock); // v205 Tower_Calling BOTTOM parts and SIMPLE WARNINGs of the viewed room
                if (bossRoom)
                {
                    DrawProtoOlGroundParts(); // v202 Overload sphere marks, the field mask ring (RaidDemoApp.ProtoOverload.cs)
                    DrawProtoSdGroundParts(clock);
                } // v203 Sword_Dance target / laser floor parts, Groggy bottoms (RaidDemoApp.ProtoSwordDance.cs)
                var list = A.sim.EldirObjects;
                int viewed = A.ViewedRoom;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != viewed)
                    {
                        continue; // v205 RoomId filter: the towers' pulse_bullets live in rooms 0 / 2 / 6 / 8
                    }

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoRingSlash:
                            PnsRingGround(o);
                            break;
                        case NabelObjectiveKind.ProtoSlashBottom:
                            {
                                var at = A.ScreenAt(o.Position, 0);
                                float t = A.PnsAge(o);

                                if (o.State == 0)
                                {
                                    for (int k = 0; k < PnsCrackStart.Length; k++)
                                    {
                                        A.PnsOnce(PnsCrackStart[k], t, at);
                                    }
                                }
                                else if (o.State == 1)
                                {
                                    for (int k = 0; k < PnsCrackLoop.Length; k++)
                                    {
                                        A.AnimaClip(PnsCrackLoop[k], t, at);
                                    }
                                }
                                else if (o.State == 2)
                                {
                                    for (int k = 0; k < PnsCrackEnd.Length; k++)
                                    {
                                        A.PnsOnce(PnsCrackEnd[k], t, at);
                                    }
                                }
                                else
                                {
                                    for (int k = 0; k < PdaCrackLast.Length; k++)
                                    {
                                        A.PnsOnce(PdaCrackLast[k], t, at); // v195 Bottom_End_Destroy: HitCrack_Last_01 + SUB _02 / _03
                                    }
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoSlashTarget:
                            if (o.State == 1)
                            {
                                A.PnsOnce(
                                    "pns_nt_scanfield_00",
                                    A.PnsAge(o),
                                    A.ScreenAt(o.Position, 0),
                                    .65f * (o.Direction < 0 ? -1 : 1),
                                    .65f);
                            }

                            break;
                        case NabelObjectiveKind.ProtoPulseBullet:
                            PnsBulletGround(o, true);
                            break;
                    }
                }

                if (bossRoom)
                {
                    DrawProtoLsGroundParts(); // v200 Laser_Surge cracks, laser circles and chains (RaidDemoApp.ProtoLaserSurge.cs)
                }

                // warnings last, over the floor parts
                if (bossRoom && clock != null && clock.Age >= 0)
                {
                    PnsBossWarnings(clock);
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != viewed)
                    {
                        continue;
                    }

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoTargetWarning:
                            { // target_warning_circle.act B1 / B3
                                var c = A.ScreenAt(o.Position, 0);
                                float life = A.PnsLife(o);
                                int tone = o.Progress == 1 ? 1 : 0;
                                float time = o.Required / 1000f, follow = o.Hp / 1000f;
                                A.DrawSimpleWarningCircle(c, o.MaxHp, life, time, .2f, tone);

                                if (o.Required > 0)
                                {
                                    A.DrawSimpleWarningCircleAlpha(
                                        c,
                                        o.MaxHp * o.Hp / o.Required,
                                        life,
                                        follow,
                                        .2f,
                                        tone,
                                        0f,
                                        0f); // In_Warning_Distance, NO GAUGE, BG ALPHA 0
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoSlashTarget:
                            if (o.State == 1)
                            {
                                A.DrawSimpleWarningCircleAlpha(
                                    A.ScreenAt(o.Position, 0),
                                    600,
                                    A.PnsAge(o),
                                    .2f,
                                    .2f,
                                    0,
                                    0f,
                                    1f); // NO GAUGE
                            }

                            break;
                        case NabelObjectiveKind.ProtoPulseBullet:
                            PnsBulletGround(o, false);
                            break;
                        case NabelObjectiveKind.ProtoSlashLine:
                            if (o.State == 0 || o.State == 2)
                            { // Warning_Line: BOX 3000 x 80 from Start (1000 px behind along A, the line's direction), forward w, width +-h/2,
                              //  ROTATE ANGLE A; TIME Warning_Time (red) -- v195: Slash_Change_Violet (State 2) remakes it VIOLET with TIME 4360 from its start
                                int dir = o.Direction < 0 ? -1 : 1;
                                float a = o.Variant * Mathf.Deg2Rad;
                                var centre = PnsOff(o.Position, dir * 500f * Mathf.Cos(a), -500f * Mathf.Sin(a));
                                var at = A.ScreenAt(centre, 0);
                                float time = o.State == 2
                                    ? PdaVioletLineMs / 1000f
                                    : (o.Required > 0 ? o.Required : ProtoSlashRules.LineWarnMs) / 1000f;
                                var saved = A.MapSpace(at);
                                RotateLocal(-dir * o.Variant, at);
                                A.DrawSimpleWarningBox(at, 3000, 80, A.PnsAge(o), time, .1f, o.State == 2 ? 1 : 0);
                                GUI.matrix = saved;
                            }
                            break;
                    }
                }

                if (!bossRoom)
                {
                    return; // v205: the rest belongs to the boss room
                }

                DrawProtoDaGround(clock); // v195 Dash_Attack floor parts and warnings (RaidDemoApp.ProtoDashAttack.cs)
                DrawProtoSpGround(clock); // v196 Spinning_3's warnings (RaidDemoApp.ProtoSpinning.cs)
                DrawProtoCfGround(); // v198 Crack_Field warning circles (RaidDemoApp.ProtoCrackField.cs)
                DrawProtoDdGround(); // v199 Dril_Drop cracks and warnings (RaidDemoApp.ProtoDrilDrop.cs)
                DrawProtoLsGround(); // v200 Laser_Surge laser warnings (RaidDemoApp.ProtoLaserSurge.cs)
                DrawProtoIsGround(); // v201 Infinity_Slash last_attack_warning circles (RaidDemoApp.ProtoInfinitySlash.cs)
                DrawProtoOlGround(clock); // v202 Overload SIMPLE WARNINGs (RaidDemoApp.ProtoOverload.cs)
                DrawProtoSdGround(clock); // v203 Sword_Dance SIMPLE WARNINGs (RaidDemoApp.ProtoSwordDance.cs)
            }

            // boss effects that stay where they were made: added when the clock passes their moment
            void PnsBossFx(AttackZone clock)
            {
                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                var table = PnsBossTable;

                for (int i = 0; i < table.Length; i++)
                {
                    var e = table[i];

                    if (e.Follow || e.Phase != phase)
                    {
                        continue;
                    }

                    float at = e.Ms / 1000f;

                    if (age < at || age >= at + A.PnsLen(e.Id))
                    {
                        continue;
                    }

                    var world = e.Dx != 0 ? PnsOff(A.sim.Boss.Position, face * e.Dx, 0) : (Vector2)A.sim.Boss.Position;
                    PnsAdd(
                        ((long)startTick * 64 + phase) * 256 + i,
                        e.Id,
                        world,
                        e.MapZero ? 0 : z + e.Dz,
                        startTick + e.Ms * .06f,
                        face,
                        e.Layer,
                        e.Scale);
                }
            }

            void PnsBossWarnings(AttackZone clock)
            {
                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation();
                int face = clock.Facing < 0 ? -1 : 1;
                var boss = A.ScreenAt(A.sim.Boss.Position, 0);

                switch (phase)
                {
                    case 1:
                        A.DrawSimpleWarningCircle(A.ScreenAt(PnsOff(A.sim.Boss.Position, face * 100f, 0), 0), 600, age - .72f, 2f, .2f, 0);
                        break; // _0_0 f5 POS XY PARENT 100 0
                    case 3:
                        A.DrawSimpleWarningRing(boss, 1000, 500, age - .3f, 1.12f, .2f, 0);
                        break;     // _0_2 f2, FOLLOWING TARGET
                    case 13:
                        A.DrawSimpleWarningRing(boss, 1400, 500, age - .3f, 1.12f, .2f, 0);
                        break;    // _1_2 f2
                    case 21:
                        A.DrawSimpleWarningRing(boss, 1400, 500, age - .4f, .96f, .2f, 0);
                        break;     // _2_0 f2
                    case 22:
                        if (age >= 2.92f && age < 3.32f)
                        { // _2_1 f17 BOX 600 x 100, forward from the boss, NO GAUGE; VIOLET (B10) / Clositer_Red (B22)
                            var c = A.ScreenAt(PnsOff(A.sim.Boss.Position, face * 300f, 0), 0);
                            var saved = A.MapSpace(c);
                            A.DrawSimpleWarningBox(c, 600, 100, age - 2.92f, .2f, .2f, clock.Offset.y >= 1 ? 1 : 0, true);
                            GUI.matrix = saved;
                        }
                        break;
                    case 23:
                        A.DrawSimpleWarningRing(boss, 2000, 600, age - 3.04f, 1.12f, 1f, 0);
                        break;   // _2_2 f15, POST 1000
                }
            }

            // ---------------- per object: effects made on a state's entry, and what an object leaves when it goes ----------------
            struct PnsSeen
            {
                public int Id;
                public NabelObjectiveKind Kind;
                public Vector2 World;
                public float Z;
                public int Dir, Variant;
                public bool Mark;
            }
            readonly List<PnsSeen> pnsSeen = new List<PnsSeen>();

            void PnsObjectFx()
            {
                for (int i = 0; i < pnsSeen.Count; i++)
                {
                    var s = pnsSeen[i];
                    s.Mark = false;
                    pnsSeen[i] = s;
                }

                var list = A.sim.EldirObjects;
                int viewed = A.ViewedRoom;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != viewed)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1; // v205 RoomId filter
                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoPulseBullet:
                            if (o.State == 0)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 0, 0),
                                    "pns_pb_bulletstart_effect_00",
                                    o.Anchor,
                                    o.Hp,
                                    o.SpawnTick,
                                    face,
                                    2); // Start ON SET ACTION, TARGET y -1
                            }
                            else if (o.State == 4)
                            { // Boom f0: z > 50 PulseExpSphere_00, else (TELEPORT to the floor) PulseExpHalfSphere_Front + _00 (BOTTOM)
                                if (o.StartHeight > 50f)
                                {
                                    PnsAdd(
                                        PnsObjKey(o, 4, 0),
                                        "pns_pb_pulseexpsphere_00",
                                        o.Position,
                                        o.StartHeight,
                                        o.StateStartTick,
                                        face,
                                        2);
                                }
                                else
                                {
                                    PnsAdd(PnsObjKey(o, 4, 1), "pns_pb_pulseexphalfsphere_front", o.Position, 0, o.StateStartTick, face, 2);
                                    PnsAdd(PnsObjKey(o, 4, 2), "pns_pb_pulseexphalfsphere_00", o.Position, 0, o.StateStartTick, face, 0);
                                }
                            }
                            else if (o.State == 5)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 5, 0),
                                    "pns_cv_pulsehit_00",
                                    o.Position,
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    2); // converter CK B1 on the bullet
                            }
                            else if (o.State == 7)
                            {
                                PnsAdd(PnsObjKey(o, 7, 0), "pns_pb_archarrowcrack_00", o.Position, 0, o.StateStartTick, face, 0);
                                PnsAdd(PnsObjKey(o, 7, 1), "pns_pb_archarrowcrack_04", o.Position, 0, o.StateStartTick, face, 2);
                                PnsAdd(
                                    PnsObjKey(o, 7, 2),
                                    "pns_pb_archarrowend_00",
                                    PnsOff(o.Position, 0, -1),
                                    0,
                                    o.StateStartTick,
                                    face,
                                    1,
                                    1,
                                    PnsArrowDeg(o));
                            } // v195 ArchArrowEnd_00 TARGET 0 -1 MAP 0, ROTATE o:Animation_Angle
                            break;
                        case NabelObjectiveKind.ProtoBulletConverter:
                            if (o.State == 1)
                            {
                                int f = PnsBossFacing();
                                PnsAdd(PnsObjKey(o, 1, 0), "pns_cv_change_effect_00", o.Position, o.StartHeight, o.StateStartTick, f, 2);
                                PnsAdd(PnsObjKey(o, 1, 1), "pns_cv_downattack_10", o.Position, o.StartHeight, o.StateStartTick, f, 2);
                                PnsAdd(PnsObjKey(o, 1, 2), "pns_cv_downattack_00", o.Position, o.StartHeight, o.StateStartTick, f, 0);
                            }
                            break;
                        case NabelObjectiveKind.ProtoRingSlash:
                            if (o.State == 1)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 1, 0),
                                    "pns_ring_last_warning",
                                    o.Position,
                                    o.StartHeight + 1,
                                    o.StateStartTick + 31,
                                    face,
                                    2,
                                    o.Variant / 100f); // Ring_Loop T2 [CHECK TIME] 500
                            }

                            break;
                        case NabelObjectiveKind.ProtoScreenSlash:
                            if (o.State == 1)
                            {
                                PnsAdd(
                                    PnsObjKey(o, 1, 0),
                                    "pns_ss_pusleline_end_00",
                                    o.Position,
                                    0,
                                    o.StateStartTick,
                                    face,
                                    3,
                                    1,
                                    o.Variant);
                            }

                            break;
                        case NabelObjectiveKind.ProtoSlashLine:
                            if (o.State == 1)
                            { // Slash_Shot CK B1 on the boss: TARGET Shot_Ani (Interval_Base 200: -100 cos A, 100 sin A), MAP 0, ROTATE A
                                float a = o.Variant * Mathf.Deg2Rad;
                                var w = PnsOff(A.sim.Boss.Position, -100f * Mathf.Cos(a), 100f * Mathf.Sin(a));
                                PnsAdd(PnsObjKey(o, 1, 0), "pns_sl_cloakspinbhit_00", w, 0, o.StateStartTick, 1, 0, 1, o.Variant);
                                PnsAdd(PnsObjKey(o, 1, 1), "pns_sl_cloakspinbhit_15", w, 0, o.StateStartTick, 1, 2, 1, o.Variant);
                            }
                            break;
                        case NabelObjectiveKind.ProtoSlashDisc:
                            { // every 100 ms ([CHECK TIME] 100): DiscCast_00 (NORMAL, TARGET y 1) + DiscCrack*_00 (BOTTOM, turned)
                                string crack;
                                float deg;
                                PnsDiscKind(o.Variant, out crack, out deg, true);
                                int now = A.sim.TickIndex - o.StateStartTick;
                                var p = RaidSimulation.EldirPx(o.Position);

                                for (int k = 1; k <= 7; k++)
                                {
                                    int m = 6 * k + 1;

                                    if (m > now)
                                    {
                                        break;
                                    }

                                    var w = RaidSimulation.EldirMap(
                                        p.x - o.TrackingOffset.x * (now - m),
                                        p.y - o.TrackingOffset.y * (now - m));
                                    PnsAdd(PnsObjKey(o, 0, k), "pns_sl_disccast_00", w, o.StartHeight, o.StateStartTick + m, face, 2);
                                    PnsAdd(PnsObjKey(o, 0, 16 + k), crack, w, o.StartHeight, o.StateStartTick + m, face, 0, 1, deg);
                                }

                                PnsMark(o);
                                break;
                            }
                        case NabelObjectiveKind.ProtoSlashTarget:
                            PnsMark(o);
                            break;
                    }
                }

                // gone since the last frame: normal_slash_target End (ScanField_End_00, 65 %), slash_line_disc DiscUp_Last_00
                for (int i = pnsSeen.Count - 1; i >= 0; i--)
                {
                    var s = pnsSeen[i];

                    if (s.Mark)
                    {
                        continue;
                    }

                    long key = -((long)s.Id * 16 + 15) * 64 - 1;

                    if (s.Kind == NabelObjectiveKind.ProtoSlashTarget)
                    {
                        PnsAdd(key, "pns_nt_scanfield_end_00", s.World, 0, A.sim.TickIndex, s.Dir, 0, .65f);
                    }
                    else
                    {
                        string disc;
                        float deg;
                        PnsDiscKind(s.Variant, out disc, out deg, false);
                        PnsAdd(key, "pns_sl_discup_last_00", s.World, s.Z, A.sim.TickIndex, s.Dir, 2, 1, deg);
                    }

                    pnsSeen.RemoveAt(i);
                }
            }

            void PnsMark(NabelObjective o)
            {
                var s = new PnsSeen
                {
                    Id = o.Id,
                    Kind = o.Kind,
                    World = o.Position,
                    Z = o.StartHeight,
                    Dir = o.Direction < 0 ? -1 : 1,
                    Variant = o.Variant,
                    Mark = true
                };

                for (int i = 0; i < pnsSeen.Count; i++)
                {
                    if (pnsSeen[i].Id == o.Id)
                    {
                        pnsSeen[i] = s;
                        return;
                    }
                }

                pnsSeen.Add(s);
            }

            // slash_disc.act: Move_Angle > 20 -> Up (Animation_Angle = A - 20), < -20 -> Down (A + 20), else Side (A)
            static void PnsDiscKind(int angle, out string id, out float deg, bool crack)
            {
                if (angle > 20)
                {
                    id = crack ? "pns_sl_disccrackup_00" : "pns_sl_discup_00";
                    deg = angle - 20;
                }
                else if (angle < -20)
                {
                    id = crack ? "pns_sl_disccrackdown_00" : "pns_sl_discdown_00";
                    deg = angle + 20;
                }
                else
                {
                    id = crack ? "pns_sl_disccrackside_00" : "pns_sl_discside_00";
                    deg = angle;
                }
            }

            // v195 pulse_bullet_changing Check_Target: o:Animation_Angle = getAngle(o:getX(), o:getY() - o:getZ(), o:Dest_X, o:Dest_Y - o:Dest_Z, o:getDir()),
            //  Dest_Z 30, at the Changing point (State 5: Position / StartHeight; 6 / 7: the arrow move's Anchor / start z Hp)
            static float PnsArrowDeg(NabelObjective o)
            {
                bool changing = o.State == 5;
                var a = RaidSimulation.EldirPx(changing ? o.Position : o.Anchor);
                float z = changing ? o.StartHeight : o.Hp;
                var d = RaidSimulation.EldirPx(o.Destination);
                return (float)ProtoDashRules.GetAngle(a.x, a.y - z, d.x, d.y - 30f, o.Direction < 0 ? -1 : 1);
            }

            int PnsBossFacing()
            {
                var c = PnsClock();
                return c != null && c.Facing < 0 ? -1 : 1;
            }

            // ring_slash floor parts and the upper ring_slash_effect half
            void PnsRingGround(NabelObjective o)
            {
                float age = A.PnsAge(o), life = A.PnsLife(o), S = o.Variant;
                int face = o.Direction < 0 ? -1 : 1;
                // Bottom_RingAttack_Shadow: SCALE Ring_Scale, FOLLOW PARENT SCALE, CREATE FADE IN 300, deleted at Ring_End with DELETE FADE OUT 500
                float alpha = o.State < 3 ? Mathf.Clamp01(life / .3f) : 1f - Mathf.Clamp01(age / .5f);

                if (alpha > 0)
                {
                    var keep = A.animaClipTint;
                    A.animaClipTint = new Color(1, 1, 1, alpha);
                    float s = o.MaxHp / 100f;
                    A.PnsOnce("pns_ring_bottom_ringattack_shadow", life, A.ScreenAt(o.Position, 0), face * s, s);
                    A.animaClipTint = keep;
                }

                // Ring_Expension: Glow.ani (BOTTOM, TARGET z) on every Update_Ring ([CHECK TIME EX] 30 IMMEDIATE), at that step's Ring_Scale
                if (o.State >= 2)
                {
                    float exp = o.State == 2 ? age : 37f / 60f + age;
                    var at = A.ScreenAt(o.Position, o.StartHeight);

                    for (int k = 0; k <= 20; k++)
                    {
                        float t = exp - k * .03f;

                        if (t < 0)
                        {
                            break;
                        }

                        float s = (S + (k + 1) * (400f - S) / 30f) / 100f;
                        A.PnsOnce("pns_ring_glow", t, at, face * s, s);
                    }
                }

                PnsRingHalf(o, -1);
            }

            // ring_slash_effect (UpDown -1 upper / 1 lower): POS y UpDown x 125 x S / 100, Start (580 ms) -> Loop -> Exp (scale S -> 400 in 20 steps
            //  of 30 ms, speed y UpDown x 600 for 600 ms) -> End (destroyed at 580 ms)
            void PnsRingHalf(NabelObjective o, int upDown)
            {
                float age = A.PnsAge(o), life = A.PnsLife(o), S = o.Variant;
                int face = o.Direction < 0 ? -1 : 1;
                float exp = o.State == 2
                    ? age
                    : o.State == 3 ? 37f / 60f + age : 0f,
                    dy = upDown * 125f * S / 100f + upDown * 600f * Mathf.Min(exp, .6f);
                float scale = o.State < 2
                    ? S / 100f
                    : o.State == 2 ? (S + Mathf.Min(20, (int)(exp / .03f) + 1) * (400f - S) / 20f) / 100f : 4f;
                var at = A.ScreenAt(PnsOff(o.Position, 0, dy), o.StartHeight);

                if (o.State == 0)
                {
                    A.PnsOnce(
                        upDown < 0 ? "pns_ring_ringattack_up_start_00" : "pns_ring_ringattack_down_start_00",
                        life,
                        at,
                        face * scale,
                        scale);
                }
                else if (o.State < 3)
                {
                    A.AnimaClip(
                        upDown < 0 ? "pns_ring_ringattack_up_loop_00" : "pns_ring_ringattack_down_loop_00",
                        Mathf.Max(0, life - .58f),
                        at,
                        face * scale,
                        scale);
                }
                else if (age < .58f)
                {
                    A.PnsOnce(
                        upDown < 0 ? "pns_ring_ringattack_up_end_00" : "pns_ring_ringattack_down_end_00",
                        age,
                        at,
                        face * scale,
                        scale);
                }
            }

            // pulse_bullet floor parts: Target_CrssHair_Bottom_00 at Dest (BOTTOM, while the bullet lives) and its warning circle
            void PnsBulletGround(NabelObjective o, bool parts)
            {
                float age = A.PnsAge(o), warn;
                bool changing;

                switch (o.State)
                {
                    case 2:
                        warn = age;
                        changing = false;
                        break;
                    case 3:
                        warn = 61f / 60f + age;
                        changing = false;
                        break;
                    case 4:
                        warn = 92f / 60f + age;
                        changing = false;
                        break;
                    case 5:
                        warn = age;
                        changing = true;
                        break;
                    case 6:
                        warn = 33f / 60f + age;
                        changing = true;
                        break;
                    case 7:
                        warn = 58f / 60f + age;
                        changing = true;
                        break;
                    default:
                        return;
                }

                var c = A.ScreenAt(o.Destination, 0);

                if (parts)
                {
                    A.PnsOnce("pns_pb_target_crsshair_bottom_00", warn, c, o.Direction < 0 ? -1 : 1, 1);
                    return;
                }

                if (changing)
                {
                    A.DrawSimpleWarningCircleAlpha(c, 300, warn, 1.15f, .2f, 0, 0f, 1f);     // Changing: TIME 1150, NO GAUGE
                }
                else
                {
                    A.DrawSimpleWarningCircleAlpha(c, 300, warn, 1.5f, .2f, 0, 1f, .3f);            // Loop: TIME 1500, BG ALPHA 30
                }
            }

            // ---------------- cover pass: NORMAL / COVER parts over the actors ----------------
            void DrawProtoNsCover()
            {
                if (!PnsPhase)
                {
                    return;
                }

                PnsDrawFx(2, 2);
                var list = A.sim.EldirObjects;
                int viewed = A.ViewedRoom;
                bool bossRoom = viewed == RaidSimulation.BossRoom;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != viewed)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;
                    float age = A.PnsAge(o); // v205 RoomId filter
                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoRingSlash:
                            PnsRingHalf(o, 1);
                            break;
                        case NabelObjectiveKind.ProtoPulseBullet:
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);

                                if (o.State == 0)
                                {
                                    for (int k = 0; k < PnsBulletLow.Length; k++)
                                    {
                                        A.PnsOnce(PnsBulletLow[k], age, at, face, 1);
                                    }

                                    A.PnsOnce("pns_pb_pulsebullet_02", age, at, face, 1);

                                    for (int k = 0; k < PnsBulletHigh.Length; k++)
                                    {
                                        A.PnsOnce(PnsBulletHigh[k], age, at, face, 1);
                                    }
                                }
                                else if (o.State >= 1 && o.State <= 3)
                                {
                                    float loop = Mathf.Max(0, A.PnsLife(o) - ProtoSlashRules.BulletStartMs / 1000f);
                                    A.AnimaClip("pns_pb_pulsebullet_loop_00", loop, at, face, 1);
                                    A.AnimaClip("pns_pb_pulsebullet_loop_01", loop, at, face, 1);
                                }

                                if (o.State == 6)
                                {
                                    A.PnsTurned(
                                        "pns_pb_archarrowloopa_00",
                                        age,
                                        at,
                                        face,
                                        PnsArrowDeg(o)); // v195 Arrow_Chase_0 [LIMIT] 1: ArchArrowLoopA_00 ROTATE o:Animation_Angle, follows
                                }

                                if (o.State == 2 || o.State == 3)
                                {
                                    A.PnsOnce(
                                        "pns_pb_target_crsshair_00",
                                        o.State == 2 ? age : 61f / 60f + age,
                                        A.ScreenAt(o.Destination, 30),
                                        face,
                                        1); // MAP Dest_Z 30
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoSlashBottom:
                            if (o.State == 2)
                            {
                                A.PnsOnce("pns_sl_hitcrack_06", age, A.ScreenAt(o.Position, 0));
                            }

                            break;
                        case NabelObjectiveKind.ProtoSlashLine:
                            if (o.State == 1)
                            {
                                var at = A.ScreenAt(o.Position, 0);
                                A.PnsOnce("pns_sl_cloakspinbhit_slash", age, at);
                                A.PnsOnce("pns_sl_cloakspinbhit_slashd", age, at);
                            }
                            break;
                        case NabelObjectiveKind.ProtoSlashDisc:
                            {
                                string id;
                                float deg;
                                PnsDiscKind(o.Variant, out id, out deg, false);
                                A.PnsTurned(id, A.PnsLife(o), A.ScreenAt(o.Position, o.StartHeight), face, deg);
                                break;
                            }
                        case NabelObjectiveKind.ProtoScreenSlash:
                            if (o.State == 0)
                            {
                                var at = A.ScreenAt(o.Position, 0);
                                A.PnsTurned("pns_ss_pusleline_01", age, at, face, o.Variant);
                                A.PnsTurned("pns_ss_pusleline_front00", age, at, face, o.Variant);
                            }
                            break;
                    }
                }

                if (bossRoom)
                { // v205: boss-room parts only in the boss room
                    DrawProtoDaCover(); // v195 Dash_Attack
                    DrawProtoSpCover(); // v196 Spinning: screen_slash_ex
                    DrawProtoCfCover(); // v198 Crack_Field: warning popups, scrren_slash_area
                    DrawProtoOlCover(); // v202 Overload: overload_attack, electricshock, arcsphere, PulseHit
                    DrawProtoSdCover();
                } // v203 Sword_Dance: target marks, laser targets, drones
                DrawProtoFzCover(); // v204 Frenzy: front boss effects, nightmares, catch circles, spheres, researchers
                DrawProtoTcCover(); // v205 Tower_Calling: towers, front boss effects, teleporters, chains, mega_warning, assists
                PnsDrawFx(3, 3);
            }
        }
    }
}
