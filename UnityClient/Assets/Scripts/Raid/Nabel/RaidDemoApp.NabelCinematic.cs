using ProjectDawn.View;
using System;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool nabelCinematicLoaded;
        Texture2D nabelPhaseTwoFloor;
        bool AnimaPhaseAwaiting => net != null && net.IsDawn && net.Dawn.AwaitingAnimaPhase;

        bool HideAnimaTransitionBossHud => sim != null
            && sim.IsNabel
            && sim.NabelStage == 0
            && sim.NabelBossPhase == 1
            && (sim.NabelPhaseTransitionActive || AnimaPhaseAwaiting);

        void LoadNabelCinematic()
        {
            if (nabelCinematicLoaded)
            {
                return;
            }

            nabelCinematicLoaded = true;
            var data = Resources.Load<TextAsset>("NabelCinematic/manifest");

            if (data != null)
            {
                var doc = JsonUtility.FromJson<BkDoc>(data.text);

                foreach (var e in doc.effects)
                {
                    fx[e.id] = e;

                    // Decode before the server transition begins, not on its first displayed frame.
                    if (e.id == "nabel_phase2_transition" && !NabelPhase2HdAvailable)
                    {
                        GetSheet(e.resource, e.width, e.height, e.frames);
                    }
                }
            }

            nabelPhaseTwoFloor = LoadAtlas("NabelCinematic/phase2_background");
        }

        bool DrawNabelCinematic()
        {
            if (sim == null || (!sim.NabelPhaseTransitionActive && !AnimaPhaseAwaiting))
            {
                return false;
            }

            float previousOpacity = partySkillOpacity;
            partySkillOpacity = 1;
            LoadNabelArt();
            LoadNabelCinematic();
            float seconds = (sim.TickIndex - sim.NabelPhaseTransitionStartTick) * RaidSimulation.FixedStep;

            if (AnimaPhaseAwaiting)
            {
                seconds = Mathf.Max(0, (sim.NabelPhaseTransitionUntil - sim.NabelPhaseTransitionStartTick - 1) * RaidSimulation.FixedStep);
            }

            // Authored 20 fps timing; the authoritative tick also supports late snapshots/reconnects.
            float age = Mathf.Max(0, seconds - 2f);
            Fill(new Rect(0, 0, 1280, 800), Color.black);

            if (sim.NabelStage == 2)
            {
                NabelView.DrawNabelPhase2Source(seconds);
                partySkillOpacity = previousOpacity;
                return true;
            } // v73 source timeline
            BkEffect effect;

            if (sim.NabelStage == 2 && seconds < 2f)
            {
                TransitionFloor(nabelFloors[2]);
                TransitionParty();
                DrawEffect("nabel_cast", seconds, ScreenPoint(sim.Boss.Position), 1.25f, -1, Color.white, true);
                DrawHud();
            }

            if (sim.NabelStage == 2 && seconds >= 2f && fx.TryGetValue("nabel_phase2_transition", out effect))
            {
                var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                int frame = Mathf.Clamp(Mathf.FloorToInt(age * effect.fps), 0, effect.frameCount - 1), row;

                if (sheet.Texture != null && sheet.ByFrame.TryGetValue(frame, out row))
                {
                    var cm = GUI.matrix;
                    GUI.matrix = cm * CinemaCoverMatrix(40);
                    DrawRow(sheet, row, new Vector2(0, 40), 0, 0, 2, Color.white);
                    GUI.matrix = cm;
                } // 16:9 round 2: the 1280 x 720 sheet covers a wider window (RaidDemoApp.ViewFrame.cs)
            }

            if (sim.NabelStage < 2)
            {
                DrawNamedNabelTransition(seconds);
            }

            float duration = (sim.NabelPhaseTransitionUntil - sim.NabelPhaseTransitionStartTick) * RaidSimulation.FixedStep;
            float fade = Mathf.Max(Mathf.Clamp01(1 - seconds / .25f), Mathf.Clamp01((seconds - (duration - .4f)) / .4f));

            if (sim.NabelStage == 2 && fade > 0)
            {
                Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, fade));
            }

            if (sim.NabelStage == 2 && seconds > 6.55f)
            {
                Fill(new Rect(0, 0, 1280, 800), Color.black);

                if (seconds > 7.4f)
                {
                    TransitionFloor(nabelPhaseTwoFloor);
                    TransitionParty();
                    DrawHud();
                    Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, 1 - Mathf.Clamp01((seconds - 7.4f) / .6f)));
                }
            }

            partySkillOpacity = previousOpacity;
            return true;
        }

        void TransitionEffect(string id, float age, float span, Vector2 at, float scale = 1f, int facing = 1)
        {
            if (age >= 0 && age < span)
            {
                DrawEffect(id, age, at, scale, facing, Color.white, false, span);
            }
        }
        // Path (kind 9): reference 07:32 shows the tile floor filling the view edge to edge
        // (~240px cells). Dawn's fixed camera fits the whole grid at ~115px cells, so zoom 1.3
        // during the path pattern (grid spans the width and reaches the HUD). Presentation only.
        // v82 original camera: footage (nabel.mp4, 1920 px) shows the map at 1.78x (platform template match, 1.74-1.80) = the DNF
        //  1067 x 600 game view scaled to 1920. Dawn shows the same 1067 px map width in its 1280 px window and follows the local player,
        //  clamped to the map image (x 0..1568, y -240..665 map px: the painted part of NabelArena/100012638).
        public const float NabelSourceViewWidth = 1067f;

        bool NabelSourceArena => sim != null
            && (sim.NabelArenaActive || sim.NabelPhase1Active || sim.AnimaRoomActive || sim.Anima2RoomActive || sim.EldirRoomActive); // v132 Anima phase 2 on map 100012614, Eldir on 100012615 / 100012620 // v128: Anima phase 1 on map 100012613 // v109: phase 1 fights on its source map too
        float NabelCombatZoom => sim.NabelMechanicKind == 9 && !sim.AnimaRoomActive
            ? 1.3f
            : NabelSourceArena
                ? 1280f / NabelSourceViewWidth * NabelView.NabelP1IncomingZoom * NabelView.NabelSecondIncomingZoom
                : 1.15f; // 2026-12-07 x incoming_second's camera object // v110: x the incoming camera's zoom rate
        Vector2 NabelCameraFocus(float zoom)
        {
            Vector2 shown;
            var lp = sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)];
            var p = ScreenPoint(displayPositions.TryGetValue(lp.Id, out shown) ? shown : (Vector2)lp.Position);
            var o = ScreenPoint(RaidArenaOrigin());
            float hw = ViewHalfW / zoom, hh = 400f / zoom; // 2026-12-06 16:9: the window's half width (RaidDemoApp.ViewFrame.cs), not the 1280 frame's
            Vector2 incFocus;
            float incWeight;

            if (NabelView.NabelP1IncomingFocus(out incFocus, out incWeight))
            {
                p = Vector2.Lerp(p, incFocus, incWeight); // v110 incomingfocuscamera
            }

            bool sideArt = NabelView.NabelBanViewing || sim.NabelPhase1Active; // v109: map 100012634 uses the same picture as the side maps
            float topY = sideArt ? -177f : -240f, bottomY = sideArt ? 663f : 665f; // v94: painted part of the side map 100012635
            if (sim.AnimaRoomActive)
            {
                topY = -240f;
                bottomY = 662f;
            } // v128: painted part of NabelArena/100012613 (Tools/ComposeAnimaMap.py)
            if (sim.Anima2RoomActive)
            {
                topY = -256f;
                bottomY = 662f;
            } // v132: painted part of NabelArena/100012614
            if (sim.EldirRoomActive)
            {
                topY = -176f;
                bottomY = 542f;
            } // v132: painted part of NabelArena/100012615 and 100012620
            return new Vector2(
                hw * 2f >= 1568f ? o.x + 784f : Mathf.Clamp(p.x, o.x + hw, o.x + 1568 - hw),
                Mathf.Clamp(p.y, o.y + topY + hh, o.y + bottomY - hh)); // a view wider than the map: centred (the rest is barred)
        }

        // World position of source map pixel (0,0) on map 100012638.
        ProjectDawn.Combat.RaidVector RaidArenaOrigin() => sim != null && sim.AnimaRoomActive
            ? RaidSimulation.AnimaLowMap(0, 0)
            : sim != null && sim.Anima2RoomActive
                ? RaidSimulation.AnimaFindPixelToWorld(0, 0)
                : sim != null && sim.EldirRoomActive
                    ? RaidSimulation.EldirMap(0, 0)
                    : NabelArena.ToWorld(0, 0); // v132: phase 2's map centre is (778, 412) // v128: Anima's map centre is (760, 390)
        void ApplyNabelCamera(float zoom)
        {
            if (NabelSourceArena && (sim.NabelMechanicKind != 9 || sim.AnimaRoomActive))
            {
                GUI.matrix = NabelFollowCameraMatrix(GUI.matrix, zoom);
                return;
            }

            GUIUtility.ScaleAroundPivot(new Vector2(zoom, zoom), new Vector2(640, 400));
        }

        // follow camera: centre the (clamped) focus, then scale like ScaleAroundPivot
        // v141 (user 2026-11-12, fullscreen: the view sat top-left and did not follow upward): the camera is composed inside the
        //  1280 x 800 frame (after the letterbox matrix), not in raw screen pixels -- the old form was only right at scale 1
        Matrix4x4 NabelFollowCameraMatrix(Matrix4x4 current, float zoom)
        {
            var f = NabelCameraFocus(zoom);
            return current * Matrix4x4.TRS(
                new Vector3(640, 400, 0),
                Quaternion.identity,
                new Vector3(zoom, zoom, 1)) * Matrix4x4.TRS(new Vector3(-f.x, -f.y, 0), Quaternion.identity, Vector3.one);
        }

        // Phase 4.5: the matrix ApplyNabelCamera leaves in GUI.matrix, computed without touching GUI (the world camera needs it in LateUpdate).
        //  The zoom-only branch is GUIUtility.ScaleAroundPivot: measured by [FLOOR_MATRIX] (960 x 600: the first guess, pivot in screen px in front of the
        //  current matrix, was off by exactly 160 x (zoom - 1) px), the pivot (640, 400) lives in the 1280 x 800 frame, so it is current * scale-about-pivot.
        //  [FLOOR_MATRIX] still checks it against the real GUI.matrix every frame it differs.
        Matrix4x4 NabelCameraMatrix(Matrix4x4 current, float zoom)
        {
            if (NabelSourceArena && (sim.NabelMechanicKind != 9 || sim.AnimaRoomActive))
            {
                return NabelFollowCameraMatrix(current, zoom);
            }

            var pivot = new Vector3(640, 400, 0);
            return current * Matrix4x4.TRS(
                pivot,
                Quaternion.identity,
                new Vector3(zoom, zoom, 1)) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        }

        void TransitionFloor(Texture2D floor, float zoom = 1, float lift = 0)
        {
            if (floor == null)
            {
                return;
            }

            GUI.color = Color.white;
            // 2026-12-06 16:9 (RaidDemoApp.ViewFrame.cs): the picture is grown to cover the whole window as well -- under the Nabel follow camera the old
            //  1280 x 720 rect left the window's left / bottom edges black (capture cam169-c169-4p1080 muse-combat-040); ScaleAndCrop keeps its aspect
            WorldDraw.DrawTexture(CoverWindow(new Rect(640 - 640 * zoom, -lift, 1280 * zoom, 720 * zoom)), floor, ScaleMode.ScaleAndCrop);

            if (WindowViewW > 1280.5f)
            {
                cinemaCoverFrame = Time.frameCount; // round 2: the picture covers the window, so DrawFrameBars leaves the sides open
            }
        }

        void TransitionParty()
        {
            foreach (var p in sim.Players)
            {
                if (!p.Departed)
                {
                    DrawPlayer(p);
                }
            }
        }

        void DrawAnimaPhaseOneFace(float t, Vector2 at)
        {
            TransitionFloor(nabelFloors[0]);
            TransitionParty();
            const float s = 1.05f;

            if (t >= 1.8f && t < 3.1f)
            {
                AnimaClip("anima_cast_loop", t - 1.8f, at + new Vector2(50, -165), s, s);
            }

            AnimaView.AbState(
                "die",
                sim.NabelPhaseTransitionStartTick,
                t); // v173 trace only: last.act on die.ani, clock = the start tick of the transition
            AnimaClip("anima_die_body", t, at, s, s);

            if (t >= .7f)
            {
                AnimaClip("anima_teleport_out", t - .7f, at + new Vector2(5, -85), s, s);
            }

            if (t >= 1.4f)
            {
                AnimaClip("anima_teleport_in", t - 1.4f, at + new Vector2(-5, -85), s, s);
            }

            if (t >= 1.7f && t < 1.8f + .2f)
            {
                AnimaClip("anima_cast_start", t - 1.7f, at + new Vector2(50, -165), s, s);
            }

            if (t >= 3.1f)
            {
                AnimaClip("anima_cast_end", t - 3.1f, at + new Vector2(50, -165), s, s);
            }
        }

        void DrawAnimaPhaseTwoFace(float t, Vector2 at)
        {
            TransitionFloor(namedPhaseTwoFloors[0]);
            TransitionParty();
            // v214: no boss here any more. The server now plays Incoming_0 itself right after this transition (RaidSimulation.Anima2Ai.cs, clock
            //  SourceAction 1: incoming.ani from frame 0 + back_00_01 / front_16_01 from f1), drawn by RaidDemoApp.Anima2Low.cs. Until v213 this face
            //  played the same incoming.ani and effects from 3.6 s, so the appearance ran twice (here, then again on the server clock).
        }
        // v112 original scene transition CUBE ROTATION (Resources/SceneCubeRotation.shader, translated from the game's pixel
        //  shader). Both scenes are drawn into screen-sized render textures with the current GUI matrix, then one full-screen
        //  quad runs the shader. FLOAT DATA of Anima's die.act: 0.4 1 1 0.6 1.
        Material sceneCubeMaterial;
        RenderTexture sceneCubeOld, sceneCubeNew;

        bool DrawSceneCubeRotation(float progress, Action drawOld, Action drawNew)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return true;
            }

            if (sceneCubeMaterial == null)
            {
                var sh = Resources.Load<Shader>("SceneCubeRotation");

                if (sh == null)
                {
                    return false;
                }

                sceneCubeMaterial = new Material(sh);
            }

            int w = Screen.width, h = Screen.height;

            if (sceneCubeOld == null || sceneCubeOld.width != w || sceneCubeOld.height != h)
            {
                if (sceneCubeOld != null)
                {
                    sceneCubeOld.Release();
                    sceneCubeNew.Release();
                }

                sceneCubeOld = new RenderTexture(w, h, 0);
                sceneCubeNew = new RenderTexture(w, h, 0);
            }

            var target = RenderTexture.active;
            RenderTexture.active = sceneCubeOld;
            GL.Clear(true, true, Color.black);
            drawOld();
            RenderTexture.active = sceneCubeNew;
            GL.Clear(true, true, Color.black);
            drawNew();
            RenderTexture.active = target;
            var m = sceneCubeMaterial;
            m.SetTexture("_SubTex", sceneCubeOld);
            m.SetFloat("_Progress", progress);
            m.SetFloat("_Centre", .4f);
            m.SetFloat("_Flash", 1f);
            m.SetFloat("_Radius", 1f);
            m.SetFloat("_W", .6f);
            m.SetFloat("_H", 1f);
            m.SetFloat("_FlipY", sceneCubeFlip ? 1 : 0);
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Graphics.DrawTexture(new Rect(0, 0, w, h), sceneCubeNew, m);
            GUI.matrix = saved;
            return true;
        }
        bool sceneCubeFlip = Array.IndexOf(
            Environment.GetCommandLineArgs(),
            "--cube-flip") >= 0; // check switch for the render-texture orientation
                                 // v113 Eldir's second form (the prototype) arrives: theprototype/action/incomming.act on ComeIn.ani (32 frames, 8042 ms)
                                 //  with the stack ComeIn_0..2 / Comein_ElctricEffect_00..05 / Dash_Effect_Body(_0); art in Resources/NabelEldir2.
                                 //   0 ms     teleport to map 780,30 (above the room), [CINEMA SCOPE] START, keys locked, background Background_Screen_1 (5 s)
                                 //   3380 ms  (f4)  red [FLASH SCREEN] 200 / 0 / 500, RGBA 255 10 10 100 + alert; camera zoom 0.85 in 200 ms, 0.82 in 800 ms
                                 //   4460 ms  (f13) [SHAKING] 7 2000; flies to 780,300 height 220 over frames 13-17 (982 ms, REVERSE ACCEL); dust DustA / DustB
                                 //            every 80 ms x10 (scale +10 %, y +5 px each); camera zoom 1.1 in 100 ms, then 0.9 in 1000 ms
                                 //   5522 ms  (f19) Incomming_Casting_03; rises 80 px over frames 19-21 (560 ms, ACCEL)
                                 //   6082 ms  (f22) drops to the floor over frames 22-23 (120 ms); camera zoom 0.85 in 500 ms
                                 //   6202 ms  (f24) landing: IncomingEnd_04 + IncomingEnd_Bottom, red flash 300 / 0 / 500
                                 //   6922 ms  (f30) [CINEMA SCOPE] END, keys released, camera returned (500 ms)
                                 //  The camera object starts with zoom 1.2 over 2000 ms (IncommingCamera_0).
                                 //  Not drawn: INOUT RADIAL BLUR (1000 ms at f13, 200 ms at f24), cinema scope bars, the speech notices, sounds.
                                 //  Assumed: the room is not the source map, so the 270 px of map depth between 780,30 and 780,300 is drawn as screen height.
        bool nabelEldir2Loaded;

        void LoadNabelEldir2()
        {
            if (nabelEldir2Loaded)
            {
                return;
            }

            nabelEldir2Loaded = true;
            var doc = Resources.Load<TextAsset>("NabelEldir2/manifest");

            if (doc == null)
            {
                return;
            }

            foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
            {
                fx[e.id] = e;
                SheetSoon(e);
            } // 2026-11-20 queued, not decoded in one frame
        }

        static float CinStep(float from, float to, float t, float at, float len)
        {
            return t < at ? from : Mathf.Lerp(from, to, Mathf.Clamp01((t - at) / len));
        }

        static float EldirIncomingZoom(float t)
        {
            float z = CinStep(1f, 1.2f, t, 0, 2f);
            z = CinStep(z, .85f, t, 3.38f, .2f);
            z = CinStep(z, .82f, t, 3.58f, .8f);
            z = CinStep(z, 1.1f, t, 4.46f, .1f);
            z = CinStep(z, .9f, t, 4.56f, 1f);
            z = CinStep(z, .85f, t, 6.082f, .5f);
            z = CinStep(z, 1f, t, 6.922f, .5f);
            return z;
        }

        void DrawEldirPrototypeIncoming(float t, Vector2 at)
        {
            TransitionFloor(namedPhaseTwoFloors[1]);

            if (t < 0)
            {
                return;
            }

            LoadNabelEldir2();
            {
                string sc = "eldinc" + sim.NabelPhaseTransitionStartTick; // incomming.act sound cues
                NabelCue(sc, "ENGRAVED_ELDIRH_2ND_VO_MEET_01", t, 0, .8f);
                NabelCue(sc, "ENGRAVED_ELDIRH_SCREEN_OPEN_ST", t, 1.22f);
                NabelCue(sc, "ENGRAVED_ELDIRH_WARNING_ALERT_ST", t, 3.38f);
                NabelCue(sc, "ENGRAVED_ELDIRH_DASH_FLY", t, 4.46f);
                NabelCue(sc, "ENGRAVED_ELDIRH_PROTOTYPE_JUMP", t, 5.522f);
                NabelCue(sc, "ENGRAVED_ELDIRH_PROTOTYPE_LANDING", t, 6.202f);
                NabelCue(sc, "ENGRAVED_ELDIRH_2ND_OP_VO_MEET_01_2", t, 6.682f, .8f);
            }

            if (t < 5f)
            {
                NfDraw("nf_eld2x_bg", t, new Vector2(640, 400), 1f, 1, false);
            }

            // height above the landing point: waits 270 px up-stage, flies down to height 220, rises 80, drops
            float up = 270f * WorldScreenY / 32f, h;

            if (t < 4.46f)
            {
                h = up;
            }
            else if (t < 5.442f)
            {
                float k = (t - 4.46f) / .982f;
                k = 1 - (1 - k) * (1 - k);
                h = Mathf.Lerp(up, 220f, k);
            }
            else if (t < 5.522f)
            {
                h = 220f;
            }
            else if (t < 6.082f)
            {
                float k = (t - 5.522f) / .56f;
                h = 220f + 80f * k * k;
            }
            else if (t < 6.202f)
            {
                h = Mathf.Lerp(300f, 0f, (t - 6.082f) / .12f);
            }
            else
            {
                h = 0;
            }

            if (t >= 4.46f && t < 5.522f)
            {
                for (int i = 0; i < 10; i++)
                { // dust under the flying body
                    float born = 4.46f + .08f * i;

                    if (t < born || t - born > .84f)
                    {
                        continue;
                    }

                    NfDraw(
                        i % 2 == 0 ? "nf_eld2x_dusta" : "nf_eld2x_dustb",
                        t - born,
                        at + new Vector2(0, 5 * (i + 1)),
                        1f + .1f * (i + 1),
                        1,
                        false);
                }
            }

            if (t >= 6.202f)
            {
                TransitionParty();
            }

            NfDraw("nf_eld2x_comein", t, at - new Vector2(0, h), 1f, -1, false); // [SET DIRECTION] LEFT
            NabelCinemaScope(t, 0, 6.922f); // [CINEMA SCOPE] START at frame 0, END at frame 30
            NabelRadialBlur(
                t,
                4.46f,
                1f,
                10f,
                20f,
                at - new Vector2(0, h + 100f * WorldScreenY / 32f),
                .5f); // frame 13: 1000 ms, PARAM 10 20 x y-100 z 0.5
            NabelRadialBlur(t, 6.202f, .2f, 5f, 20f, at - new Vector2(0, h), .5f); // frame 24: 200 ms, PARAM 5 20 x y z 0.5
            if (t >= 5.522f && t < 6.9f)
            {
                NfDraw("nf_eld2x_cast", t - 5.522f, at - new Vector2(0, h), 1f, -1, false);
            }

            if (t >= 6.202f && t < 7.152f)
            {
                NfDraw("nf_eld2x_land", t - 6.202f, at, 1f, -1, false);
            }

            if (t >= 4.46f && t < 6.46f)
            {
                dawnShakeUntil = Mathf.Max(dawnShakeUntil, Time.unscaledTime + .1f);
                dawnShakePower = 7;
            }
        }

        // 2026-12-07 꿈의 간섭 short entry: theprototype Incomming_Repeat.act (proc First_IncomeCheck = 1 -> behavior 16 -> custom action 4):
        //  [MOTION] ComeIn_Repeat.ani (1100 / 600 / 400 / 800 / 100 ms) + ComeIn_Repeat_1 / _0 (art: nf_eld2x_comeinrep, act: import);
        //  f0 WARNING_ALERT_ST, red FLASH 200/0/500 (255,0,0,150), CINEMA SCOPE START, black FLASH 500/1600/200 (0,0,0,225) BOTTOM, teleport
        //  to (780, centre y); f3 (2100 ms) SHAKING 6 500, POPUP_CLEAR_ST, IncomingEnd_04 + _Bottom, CINEMA SCOPE END + keys, 2ND_OP_VO_MEET_01_1
        //  -- the sim's transition ends there (RaidSimulation.NabelEldirRepeatPhaseTicks).
        void DrawEldirPrototypeRepeat(float t, Vector2 at)
        {
            TransitionFloor(namedPhaseTwoFloors[1]);

            if (t < 0)
            {
                return;
            }

            LoadNabelEldir2();
            {
                string sc = "eldrep" + sim.NabelPhaseTransitionStartTick;
                NabelCue(sc, "ENGRAVED_ELDIRH_WARNING_ALERT_ST", t, 0);
                NabelCue(sc, "ENGRAVED_ELDIRH_POPUP_CLEAR_ST", t, 2.1f);
                NabelCue(sc, "ENGRAVED_ELDIRH_2ND_OP_VO_MEET_01_1", t, 2.1f, .8f);
            }
            float black = t < .5f ? t / .5f : t < 2.1f ? 1 : 1 - Mathf.Clamp01((t - 2.1f) / .2f);

            if (black > 0)
            {
                Fill(new Rect(-400, -300, 2080, 1400), new Color(0, 0, 0, black * 225f / 255f)); // [LAYER] BOTTOM: under the body
            }

            TransitionParty();
            NfDraw("nf_eld2x_comeinrep", t, at, 1f, -1, false); // [SET DIRECTION] LEFT
            NabelCinemaScope(t, 0, RaidSimulation.NabelEldirRepeatKeysSeconds);
            float red = t < .2f ? t / .2f : 1 - Mathf.Clamp01((t - .2f) / .5f);

            if (red > 0)
            {
                Fill(new Rect(-400, -300, 2080, 1400), new Color(1f, 0, 0, red * 150f / 255f));
            }
        }

        void DrawEldirIncomingFlash(float t)
        {
            float a = 0;

            if (t >= 3.38f)
            {
                a = Mathf.Max(a, t < 3.58f ? (t - 3.38f) / .2f : 1 - (t - 3.58f) / .5f);
            }

            if (t >= 6.202f)
            {
                a = Mathf.Max(a, t < 6.502f ? (t - 6.202f) / .3f : 1 - (t - 6.502f) / .5f);
            }

            if (a > 0)
            {
                Fill(new Rect(-400, -300, 2080, 1400), new Color(1f, 10 / 255f, 10 / 255f, Mathf.Clamp01(a) * 100f / 255f));
            }
        }

        void DrawNamedNabelTransition(float seconds)
        {
            // Reference-video staging, not a recovered original ANI timeline.
            // Absolute authoritative age keeps every view and reconnect on the same shot.
            int stage = sim.NabelStage;
            var at = ScreenPoint(sim.Boss.Position);
            var view = GUI.matrix;
            float duration = sim.NabelPhaseDurationTicks / 60f;
            float pull = Mathf.SmoothStep(0, 1, Mathf.Clamp01(seconds / 1.8f));
            // Eldir: return to combat zoom on the same clock as the phase-2 body rush toward the camera
            // (p 9.2..10.3 = seconds 10.4..11.5 below), so the zoom-in "arrival" and the camera settle land together.
            float settleStart = duration - 1.5f, settleSpan = 1.5f;
            float settle = Mathf.SmoothStep(0, 1, Mathf.Clamp01((seconds - settleStart) / settleSpan));
            float eldirInc = seconds - RaidSimulation.NabelEldirIncomingStartSeconds;

            if (stage == 1 && eldirInc >= 0 && !sim.NabelEnteredWithInterfere)
            {
                ApplyNabelCamera(NabelCombatZoom * EldirIncomingZoom(eldirInc)); // v113 incomming_camera zoom schedule
            }
            else
            {
                ApplyNabelCamera(Mathf.Lerp(NabelCombatZoom, 1, pull) + (NabelCombatZoom - 1) * settle);
            }

            if (stage == 0)
            {
                // Two distinct rooms: retain the old room while pulling out, cover the swap,
                // then reveal the new plane. Never stack an opaque preview sheet over the arena.
                // Source timeline (v58): 1phase die.act on last/die.ani (36 frames, 5900ms; the ACT's
                //  f7 0.7s teleport out (5,0,85) | f9 0.9s to map centre | f10 1.4s teleport in (-5,0,85)
                //  f13 1.7s cast start, f14 1.8s loop, f27 3.1s cast end (50,0,165)
                //  f29 3.3s SCENE TRANSITION SCREEN EFFECT CUBE ROTATION 1200ms | f32 3.6s MOVE MAP
                //  2phase Incoming.ani from 3.6s (frame0 held 2000ms); f1 back/front effects (2,-+1,74).
                // The cube is drawn as two foreshortened room faces; FLOAT DATA (.4,1,1,.6,1) semantics are
                // unrecovered, so the face shading is a Dawn approximation.
                float cube = Mathf.Clamp01((seconds - 3.3f) / 1.2f);

                if (cube <= 0)
                {
                    DrawAnimaPhaseOneFace(seconds, at);
                }
                else if (cube >= 1
                    || !DrawSceneCubeRotation(
                        cube,
                        () => DrawAnimaPhaseOneFace(seconds, at),
                        () => DrawAnimaPhaseTwoFace(seconds - 3.6f, at)))
                {
                    DrawAnimaPhaseTwoFace(seconds - 3.6f, at);
                }
            }
            else
            {
                // Source last.act on Last.ani (56 frames, 11580ms), v58:
                //  f0 SmallLastFront/Back/Floor (TARGET 25,0,MAP0; 3360ms) | f32 6.63s TelStart Drone2Appear
                //  f38 7.53s TelStart_Loop | f40 7.83s back_screen GO_PHASE_2 -> phase_2_start:
                //  [FLASH SCREEN] black 300/1300/500ms (APPLY ALL MAP), then phase_2_loop MOVE MAP.
                // The phase-2 entrance after the black is the earlier Dawn staging (no source yet).
                const float s = 1.05f;

                if (seconds < 8.4f)
                {
                    var foot = at + new Vector2(25, 0);
                    TransitionFloor(nabelFloors[1]);

                    if (seconds < 3.36f)
                    {
                        AnimaClip("eldir_last_floor", seconds, foot, s, s);
                        AnimaClip("eldir_last_back", seconds, foot, s, s);
                    }

                    if (seconds >= 6.63f)
                    {
                        AnimaClip(
                            seconds < 7.53f ? "eldir_tel_start_bottom" : "eldir_tel_loop_bottom",
                            seconds - (seconds < 7.53f ? 6.63f : 7.53f),
                            at,
                            s,
                            s);
                    }

                    TransitionParty();
                    AnimaClip("eldir_last_body", seconds, at, s, s);

                    if (seconds < 3.36f)
                    {
                        AnimaClip("eldir_last_front", seconds, foot, s, s);
                    }

                    if (seconds >= 6.63f)
                    {
                        AnimaClip(
                            seconds < 7.53f ? "eldir_tel_start_drone" : "eldir_tel_loop_drone",
                            seconds - (seconds < 7.53f ? 6.63f : 7.53f),
                            at,
                            s,
                            s);
                    }
                }
                else
                {
                    if (sim.NabelEnteredWithInterfere)
                    {
                        DrawEldirPrototypeRepeat(
                            seconds - RaidSimulation.NabelEldirIncomingStartSeconds,
                            at); // 2026-12-07 incomming_repeat.act
                    }
                    else
                    {
                        DrawEldirPrototypeIncoming(
                            seconds - RaidSimulation.NabelEldirIncomingStartSeconds,
                            at); // v113 source incomming.act
                    }
                }

                if (!sim.NabelEnteredWithInterfere)
                {
                    DrawEldirIncomingFlash(seconds - RaidSimulation.NabelEldirIncomingStartSeconds);
                }

                float flash = seconds - 7.83f;
                float black = flash < 0 ? 0 : flash < .3f ? flash / .3f : flash < 1.6f ? 1 : 1 - Mathf.Clamp01((flash - 1.6f) / .5f);

                if (black > 0)
                {
                    Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, black));
                }
            }

            DrawNabelScreenBlur();
            GUI.matrix = view;
            DrawHud();
            DrawNabelCinemaScope();
            DrawNabelPhaseKillBanner(); // v111: original kill banner over the first seconds
        }
    }
}
