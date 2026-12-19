using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-30 (user: "바칼을 원본 애니메이션으로 다시 만들어줘 ... 공격 패턴들이랑 메테오에 들어가는 디자인들 원본으로"):
    //  * Bakal body: the clip / frame the simulation reports (sim.MonsterBodyPose(-1), RaidSimulation.BakalBody.cs -- original action ANIs
    //    with their own DELAYs), drawn from Resources/BakalOriginal (Tools/ImportBakalOriginal.py): SUB ANI / ALS layers behind (depth < 0),
    //    the BASE ANI frame, layers in front (depth > 0). Native map scale (1 source px = 1 screen px, as the dragons and the room maps).
    //    Reads only Boss / Zones / MonsterPoseState (all copied by DawnRaidTransport).
    //  * Meteors (DawnMeteorImpact, RoomMeteorImpact, phase-2 "메테오 낙인"): CastMeteo's summonmeteotarget mark (Base -> Loop, End after the hit)
    //    + TargetCircleBottom, then summonmeteo Base.act (BakalMeteor_35 + 37 layers) shifted so its frame 4 (1480 ms, the [ATTACK BOX]) meets
    //    the zone's hit, and BakalMeteor_00 (BOTTOM, created at frame 4).
    //  * Dragon incoming cameras (Skasa incomingcam 109086918, Hismar cameraobject 109107760, Spirazzi incommingcam 109085207): see DragonIncomingCamera.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            bool bakalOriginalLoaded, bakalOriginalOk;

            [System.Serializable]
            class BkoDoc
            {
                public BkEffect[] effects;
            }

            void LoadBakalOriginal()
            {
                if (bakalOriginalLoaded)
                {
                    return;
                }

                bakalOriginalLoaded = true;
                var doc = Resources.Load<TextAsset>("BakalOriginal/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<BkoDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                }

                bakalOriginalOk = true;
            }
            // art keys by MonsterPoseTables.Bakal1 / Bakal2 slot
            static readonly string[] BkoP1 =
            {
                "p1_stay",
                "p1_move",
                "p1_neutralize",
                "p1_die",
                "p1_head",
                "p1_warstomp",
                "p1_castmeteo",
                "p1_tackle",
                null,
                null
            };
            static readonly string[] BkoP2 =
            {
                "p2_stay",
                "p2_move",
                "p2_neutralize",
                "p2_die",
                "p2_normal1",
                "p2_firestomp",
                "p2_meteor",
                "p2_tackle",
                "p2_jump",
                "p2_jumpland"
            };

            // true = Bakal handled here (drawn, or deliberately not drawn while airborne)
            bool DrawBakalOriginalBody(Vector2 foot)
            {
                if (A.sim == null || A.sim.IsNabel || A.sim.InDragonBossRoom)
                {
                    return false;
                }

                LoadBakalOriginal();

                if (!bakalOriginalOk)
                {
                    return false;
                }

                int kind = A.sim.BakalPoseKind;

                if (kind < 0)
                {
                    return false;
                }

                if (!A.sim.MonsterBodyPose(-1, A.PresentationExtrapolation(), out var pose))
                {
                    return kind == BakalBodyRules.Flight; // in the air: no body
                }

                foot.y -= pose.HeightPx * A.MapFitY; // 2026-11-30 stage 2: Bakal's z (TackleBreath / WildCannon / Jump)
                int phase = A.sim.Boss.Phase == 2 ? 2 : 1;
                string key = null;

                for (int i = 0; i < MonsterPoseTables.Bakal1.Length && key == null; i++)
                {
                    if (phase == 1 && MonsterPoseTables.Bakal1[i] == pose.ClipHandle)
                    {
                        key = BkoP1[i];
                    }

                    if (MonsterPoseTables.Bakal2[i] == pose.ClipHandle && (phase == 2 || i >= 8))
                    {
                        key = BkoP2[i];
                    }
                }

                {
                    var ad = A.sim.BakalAiDef;

                    if (ad != null && ad.Handle == pose.ClipHandle && ad.Art != null)
                    {
                        key = ad.Art;
                    }
                } // 2026-11-30 original AI action (RaidSimulation.BakalAi.cs)
                if (key == null || !A.fx.ContainsKey("bko_" + key))
                {
                    return false;
                }

                int f = pose.Flip;
                var c = pose.Clip;
                bool loop = c.Loop;
                float layerT = pose.ClipMs / 1000f;
                float frameT = c.StartMs[Mathf.Clamp(pose.Frame, 0, c.Frames - 1)] / 1000f + .0005f;
                var tint = A.BossContactTint();

                // objects the actions create at their frame 0 / 9 (WarStomp: BakalWarStomp_00 at Bakal; FireStomp_1_2: StompHand _18 (y-1) / _80 (y+1) at f0, _00 at f9)
                if (key == "p1_warstomp")
                {
                    A.NfDraw("bko_warstomp_fx", layerT, foot, 1, f, false);
                }

                DrawBakalActionObjects(key, layerT, c, foot, f); // 2026-11-30 stage 2 (RaidDemoApp.BakalObjects.cs)
                if (key == "p2_firestomp")
                {
                    A.NfDraw("bko_stomphand_18", layerT, foot, 1, f, false);
                    float t9 = layerT - c.StartMs[9] / 1000f;

                    if (t9 >= 0)
                    {
                        A.NfDraw("bko_stomphand_00", t9, foot, 1, f, false);
                    }
                }

                A.NfDraw("bko_" + key + "_back", layerT, foot, 1, f, loop);
                A.DrawEffect("bko_" + key, frameT, foot, A.NfK("bko_" + key), f, tint, false);
                A.NfDraw("bko_" + key + "_front", layerT, foot, 1, f, loop);

                if (key == "p2_firestomp")
                {
                    A.NfDraw("bko_stomphand_80", layerT, foot, 1, f, false);
                }

                return true;
            }
            // summonmeteo Base.act frame 4 = 1480 ms (the [ATTACK BOX] frame); summonmeteotarget Base.ani 800 ms then Loop
            const float BkoMeteorHit = 1.48f, BkoMarkBase = .8f;

            bool DrawBakalOriginalMeteor(AttackZone zone, Vector2 point)
            {
                LoadBakalOriginal();

                if (!bakalOriginalOk)
                {
                    return false;
                }

                float age = zone.Age, tel = zone.Telegraph;

                if (age < tel)
                {
                    A.NfDraw("bko_mark_circle", age, point, 1, 1, true);

                    if (age < BkoMarkBase)
                    {
                        A.NfDraw("bko_mark_base", age, point, 1, 1, false);
                    }
                    else
                    {
                        A.NfDraw("bko_mark_loop", age - BkoMarkBase, point, 1, 1, true);
                    }
                }
                else
                {
                    A.NfDraw("bko_meteor_bottom", age - tel, point, 1, 1, false);
                    A.NfDraw("bko_mark_end", age - tel, point, 1, 1, false);
                }

                float m = age - tel + BkoMeteorHit;

                if (m >= 0)
                {
                    A.NfDraw("bko_meteor", m, point, 1, 1, false);
                }

                return true;
            }

            // ---------------- dragon incoming cameras ----------------
            // Original camera objects ([passive object type] [camera object], vars enable_camera / init_zoom / start_time / restore_time; engine
            //  6-3). Readings (미확인 in the engine, flagged in Research/HANDOFF-bakal-original.md): the screen moves to the object over start_time and
            //  back over restore_time linearly; [CAMERA ZOOM] RATE / TIME changes the zoom linearly from the current value; init_zoom is the zoom when
            //  the camera turns on; ACCEL moves = u^2; a chained trigger's [CHECK TIME] counts from the moment it is enabled (Hismar's chain then
            //  ends at 5.41 s + 500 ms restore = 5.91 s, the incoming's [CINEMA SCOPE] END at 5.90 s); object y moves shift the view vertically
            //  (this client has no vertical dragon camera, so only the object's relative y moves are shown).
            struct CamKey
            {
                public float At, Len, Zoom, Dx, Dy;
                public bool Accel, IsZoom;
            }

            static CamKey Z(float at, float len, float zoom) => new CamKey { At = at, Len = len, Zoom = zoom, IsZoom = true };

            static CamKey M(
                float at,
                float len,
                float dx,
                float dy,
                bool accel = false) => new CamKey { At = at, Len = len, Dx = dx, Dy = dy, Accel = accel };
            // Skasa incomingcam: created at incoming frame 0 at PARENT 500 0 (in front of Skasa); start_action 1 = Sequence_1 after start_time 100 ms;
            //  Sequence_1.ani DELAYs 1380 840 120 50 50 50 50 250 300 70 70 70 70 1000 80; frame 13 (3370 ms) CAMERA_OFF, restore 800
            static readonly CamKey[] SkasaCam ={Z(.1f,1.38f,.75f),M(.1f,1.38f,0,100),M(
                1.48f,
                .84f,
                0,
                -300,
                true),M(2.32f,.12f,0,200,true),M(2.44f,.05f,0,-10),M(2.49f,.05f,0,10),
   M(2.54f,.05f,0,-10),M(2.59f,.05f,0,10),M(
       2.89f,
       .3f,
       0,
       -100,
       true),M(3.19f,.07f,0,20),M(3.26f,.07f,0,-20),M(3.33f,.07f,0,10),M(3.40f,.07f,0,-10)};
            // Hismar cameraobject: at incoming frame 0, MAP 820 295; CameraOn -> Ready; CHECK TIME chain 100 / 500 / 1810 / 580 / 200 / 360 / 1860
            static readonly CamKey[] HismarCam =
            {
                Z(.6f, .7f, 1f),
                Z(2.41f, .58f, .9f),
                Z(2.99f, .2f, 1.3f),
                M(3.19f, .33f, -200, 100),
                Z(3.55f, .4f, .9f),
                M(3.55f, .32f, -100, -100)
            };
            // Spirazzi incommingcam: follows Spirazzi at PARENT -50; Sequence_1 zoom 1 / 1000; incoming frame 10 (3220 ms) Sequence_2 zoom 1.2 / 500,
            //  500 ms later Sequence_3 zoom 1 / 300, 300 ms later Sequence_4: CHECK TIME 1000 -> CAMERA_OFF
            static readonly CamKey[] SpirazziCam = { Z(0f, 1f, 1f), Z(3.22f, .5f, 1.2f), Z(3.72f, .3f, 1f) };
            static readonly float[] CamInitZoom = { 1f, 1.2f, 1f },
                CamStart = { .1f, .5f, .5f },
                CamOff =
            {
                3.47f,
                5.41f,
                5.02f
            },
                CamRestore = { .8f, .5f, .5f };

            // weight of the camera object (0 = normal camera), its map x, the view zoom and the vertical shift (screen px)
            internal bool DragonIncomingCamera(out float weight, out float camX, out float zoom, out float dy)
            {
                weight = 0;
                camX = 0;
                zoom = 1;
                dy = 0;

                if (A.sim == null || !A.sim.InDragonBossRoom || A.sim.DragonEntryTick < 0 || A.dgIncomingEntry != A.sim.DragonEntryTick)
                {
                    return false;
                }

                float t = (A.PresentationVisualTick - A.sim.DragonEntryTick) / 60f;
                int d = Mathf.Clamp(A.sim.BakalDragon, 0, 2);
                float off = CamOff[d], rest = CamRestore[d];

                if (t < 0 || t > off + rest)
                {
                    return false;
                }

                var keys = d == 0 ? SkasaCam : d == 1 ? HismarCam : SpirazziCam;
                weight = t < CamStart[d] ? t / CamStart[d] : t < off ? 1 : 1 - (t - off) / rest;
                float z = CamInitZoom[d], dx = 0, yy = 0;
                int f = A.sim.DragonFacing < 0 ? -1 : 1;

                foreach (var k in keys)
                {
                    if (t < k.At)
                    {
                        continue;
                    }

                    float u = k.Len > 0 ? Mathf.Clamp01((t - k.At) / k.Len) : 1;

                    if (k.Accel)
                    {
                        u *= u;
                    }

                    if (k.IsZoom)
                    {
                        z = Mathf.Lerp(z, k.Zoom, u);
                    }
                    else
                    {
                        dx += k.Dx * f * u;
                        yy += k.Dy * u;
                    }
                }

                var g = A.sim.CurrentDragonGeo;
                float bossX = A.sim.Boss.Position.x * DragonRules.PxX + g.CentreX;
                camX = (d == 0 ? bossX + 500 * f : d == 1 ? 820f : bossX - 50 * f) + dx;
                zoom = Mathf.Lerp(1, z, weight);
                dy = yy * weight;
                return true;
            }
        }
    }
}
