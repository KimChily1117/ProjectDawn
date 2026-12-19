using ProjectDawn.Combat;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 p3 -- 은자 에르곤 극 3페이즈, client side of stage B1 (Research/ergon-extreme-20261211/p3/P3-SPEC.md §2, sec-C3 §1).
        //  Read from the sim only (RaidSimulation.ErgonP3.cs: arrival clock, the boss action + its clock, the crack rows). Drawn through the
        //  ErgonPresenter slots: MainBody (P3Body), GroundObjects (P3Ground: BOTTOM / behind-the-actors pictures), CoverEffects (P3Cover: NORMAL /
        //  COVER pictures), PatternHud (P3Hud: the retry-0 notices), CinemaScopeOpen (P3Scope), CameraOverride (P3Camera), ErgonMusic (P3Music).
        //  All pictures are the composed original clips of Tools/ImportErgonLayers.py --group p3 ('ergon3_*', drawn with 1 / entry.scale).
        //  Placement (data, sec-C3 §1-2 .. 1-4): 3pchangeobject TELEPORT MAP (763, 600) COVER -2, BackGround 5940 ms from 550; 3pchangecamera2
        //   CameraOn 2PhaseShift_52 COVER at its own spot (mapCenterX - 25, -220) from 550; TeleportVerticle_00 on the seat-0 player at 5890;
        //   E21 f2 TeleportEnd_00 (0, +1, z 200) NORMAL; f6 IncomingStart_03 BOTTOM + incomming_smoke (Smoke_Start f11 -> Smoke_Loop) until
        //   E22 f31; T4 from f12 every 1000 ms IncomingSpatialWave_00 (0, -80) COVER; E22 f5 Incoming_11 (0, +1) NORMAL + Incoming_Bottom
        //   BOTTOM; f7 incomming_staff (-50, +1): Staff_Start f3 -> Staff_Loop; f9 custom 2 Staff_Dummy (nothing) + the boss's
        //   Attack_0_Effect_02 (0, -1, z 80) BOTTOM; f11 custom 1 Staff_Rotate at TARGET (60, 1, z 100), destroyed at its f19; f8
        //   timebomb_incomming (0, -150): Start f9 -> Loop, f1 IncomingTimeBulletWave_00 CONTACT; f31 Boom + IncomingFinishWave_00 CONTACT;
        //   f19 Incoming_Grab_Effect (0, +1) NORMAL; the cracks (rows) Crack_Start 1480 -> Crack_Loop, Delete_Effect_00 when the Boom destroys
        //   them. Notices: E21 f2 First_0, E22 f5 First_1 (red 255 0 51), 3000 ms (notice.ani), legion_retry_count 0 (PROJECT RULE C3-6).
        //  Camera objects (CAMZOOM-SPEC reading: start_time / restore_time = linear blends from / back to the room camera, ZOOM x / t linear):
        //   3pchangecamera2 (759, -220) init_zoom 0.8, start 50, restore 100, on 0 .. 5890 (destroyed at 3pchangeobject f49);
        //   incomming_camera (773, 429) init 1.0, start 800, restore 1000, on from E21 f1 (10000); custom_01 at E21 f12 ZOOM 0.85 / 3000;
        //   custom_02 at E22 f4 moves to the boss in 500 ms + ZOOM 1.25 / 500; custom_03 at E22 f18 ZOOM 0.8 / 400, +500 ZOOM 0.76 / 1500,
        //   +2000 enable 0 + DESTROY (-> restore 1000).
        //  Not built in B1 (listed in the report): the TILT GROUND / D2D render-target transition (engine 미확인), INOUT RADIAL BLUR, SHAKING,
        //   the HSBC shader of the Boom, the hold's COLOR CHANGE darkening and TimeHold_Start_01, Staff_Rotate's f5 move (USE FIRST POS, 미확인).
        internal sealed partial class ErgonPresenter
        {
            const string P3Notice0 = "아직 끝나지 않았네.", P3Notice1 = "할 말이 많지만, 먼저..."; // <7::Ergon_phase_3_Incoming_1_First_0 / _1>
            int p3NoticeSeq = -1;

            static float P3Frame(int act, int frame) => ErgonRules.Get(act) is ErgonRules.Act d && frame < d.Start.Length ? d.Start[frame] : 0f;

            Vector2 P3At(float mapX, float mapY, float z = 0f) => A.ScreenAt(RaidSimulation.ErgonAt(mapX, mapY), z);

            // ms on the current E21 / E22 clock, -1 when that action is not running
            float P3ActMs(RaidSimulation sim, int act) => sim.ErgonAction == act ? (sim.ErgonActionSeconds + A.PresentationExtrapolation()) * 1000f : -1f;

            bool P3Fx(string id, float ms, Vector2 at, int facing, bool loop = false)
            {
                return P3Composite(id, ms, at, facing, loop, 1f); // inner loops (ErgonPresenter.P3Loops.cs)
            }

            // ---------------- body ----------------
            bool P3Body(RaidSimulation sim, Vector2 at)
            {
                int act = sim.ErgonAction;
                var def = ErgonRules.Get(act);
                string clip = (def != null ? def.Clip : "ergon3_stay") + "_full";
                float t = sim.ErgonActionSeconds + A.PresentationExtrapolation();
                var body = at;

                if (act == ErgonP3Rules.ActE21)
                {
                    // f2 TELEPORT z 200, INTERPOLATION f2 .. f6 z -> 0 ACCEL (2u - u^2)
                    float f2 = P3Frame(act, 2), f6 = P3Frame(act, 6), ms = t * 1000f;
                    float u = Mathf.Clamp01((ms - f2) / Mathf.Max(1f, f6 - f2));
                    float z = ErgonP3Rules.RevealZ * (1f - (2f * u - u * u));
                    body = A.ScreenAt(sim.Boss.Position, z);
                }

                if (!A.fx.ContainsKey(clip))
                {
                    clip = "ergon3_stay_full"; // the neutralize / attack bodies come with their stages (B2 .. B4)
                }

                A.DrawEffect(clip, P3ClipMs(clip, t * 1000f) / 1000f, body, A.NfK(clip), sim.ErgonFacing, A.BossContactTint(), def == null || def.Loop); // inner loops: 2026-12-12 p3 B2
                return true;
            }

            // ---------------- ground band ----------------
            void P3Ground(RaidSimulation sim, float ex)
            {
                var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                int dir = sim.ErgonFacing;
                float e21 = P3ActMs(sim, ErgonP3Rules.ActE21), e22 = P3ActMs(sim, ErgonP3Rules.ActE22);

                // the cracks (incomming_crack 109119010 rows): far behind the walk band (map y up to -540) -> under every actor
                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);

                    if (k != ErgonP3Obj.Crack && k != ErgonP3Obj.CrackGone)
                    {
                        continue;
                    }

                    float ms = sim.ErgonObjMs(i) + ex * 1000f;
                    var at = P3At(sim.ErgonObjX(i), sim.ErgonObjY(i));

                    if (k == ErgonP3Obj.CrackGone)
                    {
                        P3Fx(sim.ErgonAction == ErgonP3Rules.ActEnd01
                            ? "ergon3_a_end_effect_delete_effect_00" : "ergon3_bomb_delete_00", ms, at, sim.ErgonObjDir(i));
                        continue;
                    }

                    float scale = sim.ErgonObjP(i, 0) / 100f, rot = sim.ErgonObjP(i, 1);
                    string id = ms < 1480f ? "ergon3_crack_start" : "ergon3_crack_loop";

                    if (!A.fx.ContainsKey(id))
                    {
                        continue;
                    }

                    var keep = GUI.matrix;
                    RotateLocal(-rot, at); // [SET CUSTOM ROTATE RANGE] 0 180 (reading: a random draw angle)
                    A.DrawEffect(id, (ms < 1480f ? ms : ms - 1480f) / 1000f, at, A.NfK(id) * scale, sim.ErgonObjDir(i), Color.white, ms >= 1480f);
                    GUI.matrix = keep;
                }

                // incomming_smoke 109120521 (E21 f6 .. E22 f31): Smoke_Start f11 (858 ms) -> Smoke_Loop
                float smoke = e21 >= 0f ? e21 - P3Frame(ErgonP3Rules.ActE21, 6)
                    : e22 >= 0f && e22 < P3Frame(ErgonP3Rules.ActE22, 31) ? P3Frame(ErgonP3Rules.ActE21, 15) - P3Frame(ErgonP3Rules.ActE21, 6) + e22 : -1f;

                if (smoke >= 0f)
                {
                    if (smoke < 858f) P3Fx("ergon3_smoke_start", smoke, P3At(b.x, b.y), dir);
                    else P3Fx("ergon3_smoke_loop", smoke - 858f, P3At(b.x, b.y), dir, true);
                }

                if (e21 >= 0f)
                {
                    P3Fx("ergon3_incomingstart_03", e21 - P3Frame(ErgonP3Rules.ActE21, 6), P3At(b.x, b.y + 1), dir); // f6 BOTTOM
                }

                if (e22 >= 0f)
                {
                    P3Fx("ergon3_incoming_bottom", e22 - P3Frame(ErgonP3Rules.ActE22, 5), P3At(b.x, b.y), dir); // f5 BOTTOM
                    P3Fx("ergon3_attack_0_effect_02", e22 - P3Frame(ErgonP3Rules.ActE22, 9), P3At(b.x, b.y - 1, 80), dir); // f9 BOTTOM level 1
                    // timebomb_incomming 109119014 (0, -150), FIX RIGHT (Start f0 SET DIRECTION RIGHT)
                    float bomb = e22 - P3Frame(ErgonP3Rules.ActE22, 8), boom = e22 - P3Frame(ErgonP3Rules.ActE22, 31);
                    var bp = P3At(b.x, b.y - 150);

                    if (boom >= 0f)
                    {
                        P3Fx("ergon3_timebomb_boom", boom, bp, 1);
                        P3Fx("ergon3_finishwave_00", boom, bp, 1);
                    }
                    else if (bomb >= 0f)
                    {
                        if (bomb < 1800f) P3Fx("ergon3_timebomb_start", bomb, bp, 1); // Start f9 = 1800 ms -> custom 0 (Loop)
                        else P3Fx("ergon3_timebomb_loop", bomb - 1800f, bp, 1, true);
                        P3Fx("ergon3_timebulletwave_00", bomb - 960f, bp, 1); // Start f1 (960 ms) CONTACT
                    }
                }

                P3NormalGround(sim, ex); // 2026-12-12 p3 B2: normal attacks 0..12, BOTTOM band (ErgonPresenter.P3Normals.cs)
                P3ExGround(sim, ex);
                if (sim.ErgonAction == ErgonP3Rules.ActEnd00)
                    P3Fx("ergon3_a_end_effect_diregieeye_00", P3ActMs(sim, sim.ErgonAction) - P3Frame(sim.ErgonAction, 3),
                        P3At(775, 300), 1, true);
            }

            // ---------------- cover band ----------------
            void P3Cover(RaidSimulation sim, float ex)
            {
                float arrive = sim.ErgonFinalMs + ex * 1000f;
                var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                int dir = sim.ErgonFacing;

                // 3pchangeobject 109122715 BackGround (TELEPORT MAP 763 600, COVER -2) and 3pchangecamera2's 2PhaseShift_52 COVER, from 550
                // A seek into battle must not load the three expired arrival sheets.
                if (sim.ErgonFinalIntro)
                {
                    P3Fx("ergon3_change_background", arrive - RaidSimulation.ErgonFinalWalkMs, P3At(763, 600), 1);
                    P3Fx("ergon3_2phaseshift_52", arrive - RaidSimulation.ErgonFinalWalkMs, P3At(RaidSimulation.ErgonGeo3.CentreX - 25, -220), 1);
                }

                // TeleportVerticle_00 on the seat-0 player (3pchangeobject f49 B1, TARGET 0 0 0)
                int seat0 = sim.ErgonFinalSeat0;

                if (sim.ErgonFinalIntro && seat0 >= 0 && sim.ErgonFinalSeatTick > 0)
                {
                    float ms = (sim.TickIndex - sim.ErgonFinalSeatTick) * 1000f / 60f + ex * 1000f;

                    foreach (var p in sim.Players)
                    {
                        if (p.Id == seat0)
                        {
                            P3Fx("ergon3_teleportverticle_00", ms, A.ScreenAt(p.Position, 0), 1);
                        }
                    }
                }

                float e21 = P3ActMs(sim, ErgonP3Rules.ActE21), e22 = P3ActMs(sim, ErgonP3Rules.ActE22);

                if (e21 >= 0f)
                {
                    P3Fx("ergon3_teleportend_00", e21 - P3Frame(ErgonP3Rules.ActE21, 2), P3At(b.x, b.y + 1, ErgonP3Rules.RevealZ), dir); // f2 NORMAL
                    // T4 (on at f12): CHECK TIME EX 1000 IMMEDIATE -> IncomingSpatialWave_00 (0, -80) COVER every 1000 ms until the action ends
                    float from = P3Frame(ErgonP3Rules.ActE21, 12);

                    for (float s = from; s <= e21; s += 1000f)
                    {
                        P3Fx("ergon3_incomingspatialwave_00", e21 - s, P3At(b.x, b.y - 80), dir);
                    }
                }

                if (e22 >= 0f)
                {
                    P3Fx("ergon3_incoming_11", e22 - P3Frame(ErgonP3Rules.ActE22, 5), P3At(b.x, b.y + 1), dir); // f5 NORMAL
                    P3Fx("ergon3_incoming_grab_effect", e22 - P3Frame(ErgonP3Rules.ActE22, 19), P3At(b.x, b.y + 1), dir); // f19 NORMAL
                    // incomming_staff 109119011 at (-50, +1): Start (f3 = 400 ms -> Loop) from f7, Dummy at f9, Rotate at f11 for 1050 ms
                    float st = e22 - P3Frame(ErgonP3Rules.ActE22, 7), dummy = e22 - P3Frame(ErgonP3Rules.ActE22, 9),
                        rot = e22 - P3Frame(ErgonP3Rules.ActE22, 11);
                    var sp = P3At(b.x - 50 * dir, b.y + 1);

                    if (rot >= 0f)
                    {
                        if (rot < 1050f) P3Fx("ergon3_staff_rotate", rot, P3At(b.x + 60 * dir, b.y + 1, 100), dir);
                    }
                    else if (dummy < 0f && st >= 0f)
                    {
                        P3Fx("ergon3_staff_effect", st, sp, dir); // Start f0 Incoming_Staff_Effect
                        if (st < 400f) P3Fx("ergon3_staff_start", st, sp, dir);
                        else P3Fx("ergon3_staff_loop", st - 400f, sp, dir, true);
                    }
                }

                if (sim.ErgonAction != ErgonP3Rules.X6E17) p3RetiringBullets.Clear();
                meteorFlights.Clear();
                P3NormalCover(sim, ex); // 2026-12-12 p3 B2: normal attacks 0..12, NORMAL / COVER band (ErgonPresenter.P3Normals2.cs)
                P3ExCover(sim, ex);
                foreach (int row in meteorFlights) DrawP3MeteorFlight(sim, row, ex);
                if (sim.ErgonAction == ErgonP3Rules.X6E17 && p3RetiringBullets.Count != 0)
                {
                    float age = P3ActMs(sim, ErgonP3Rules.X6E17);
                    if (age >= 1260f) p3RetiringBullets.Clear();
                    foreach (var v in p3RetiringBullets)
                        P3Fx("ergon3_a_attack_ex_6_effect_2dbullet_02", age, P3At(v.x, v.y, v.z), 1);
                }
                P3FinishCover(sim);
                P3DangerCues(sim, ex);
                P3EntryOrder(sim, ex);
                // The local hit point stays legible over projectiles and warning lines.
                P3Crystal(sim, ex);
                P3CutIn(sim, ex);
            }

            static readonly Color HazardEdge = new Color(1f,.32f,.22f);
            static readonly Color HazardClock = new Color(1f,.83f,.45f);

            static void PrepareCueStrokes()
            {
                if (entryInkStroke == null) entryInkStroke = Radial(256,.938f,false);
                if (entryColorStroke == null) entryColorStroke = Radial(256,.970f,false);
            }

            // The stroke centre stays on the hit boundary. The moving guide
            // approaches it from outside. No text or opaque centre over actors.
            void DangerCircle(Vector2 at, float radius, float remaining, float span, float travel, float depth = 1f)
            {
                if (remaining < -100f || remaining > span || radius <= 0f) return;
                PrepareCueStrokes();
                float fade = Mathf.Clamp01((span - remaining) / 120f) * Mathf.Clamp01(1f + remaining / 100f);
                float t = Mathf.Clamp01(remaining / span);
                if (remaining > 0f)
                    EntryStroke(at, radius + travel*t, Alpha(HazardClock, fade), depth);
                EntryStroke(at, radius, Alpha(Color.Lerp(Color.white, HazardEdge, Mathf.Clamp01(remaining / 110f)), fade), depth);
            }

            static void CueLine(float x, float y, float width, float thickness, Color ink)
            {
                if (ink.a <= .001f) return;
                Fill(new Rect(x, y - thickness*.5f - 1.6f, width, thickness + 3.2f), Alpha(EntryInk, ink.a*.84f));
                Fill(new Rect(x, y - thickness*.5f, width, thickness), ink);
            }

            // Draw in map space so the hit rectangle and overlay share the same
            // rotation pivot and facing, including the mirrored rain line.
            void TimeStrip(Vector2 at, float angle, float half, float remaining)
            {
                if (remaining > 1350f || remaining < -90f) return;
                float a = Mathf.Clamp01((1350f-remaining)/150f) * Mathf.Clamp01(1f+remaining/90f);
                var m = A.MapSpace(at);
                try
                {
                    RotateLocal(-angle, at);
                    float x = at.x-2000f;
                    Fill(new Rect(x, at.y-half, 4000f, 2f*half), new Color(.86f,.06f,.11f,.16f*a));
                    for (int j = -1; j <= 1; j+=2)
                    {
                        float y = at.y + j*half;
                        CueLine(x,y,4000f,3.5f,Alpha(HazardEdge,a));
                        // On very wide strips, converge from the hazardous side so
                        // the moving line remains visible near the player's camera.
                        float travel = half > 250f ? -half*.64f : 88f;
                        if (remaining > 0f)
                            CueLine(x,y+j*remaining/1350f*travel,4000f,2.5f,Alpha(HazardClock,a));
                    }
                }
                finally { GUI.matrix = m; }
            }

            void P3SwordWarning(Vector2 at, bool second, float age, float clip)
            {
                int tick = ErgonP3Rules.X23DueTick(ErgonP3Rules.X23SwordHitMs(second));
                P3WarnCircle(at, 2 * ErgonP3Rules.X23SwordRadius, age, tick / 60f, .12f, false, clip);
            }

            void P3ThrustWarning(float origin, float y, int dir, float age, float clip)
            {
                int first = ErgonP3Rules.X23DueTick(ErgonP3Rules.X23ThrustStartMs);
                int last = ErgonP3Rules.X23DueTick(ErgonP3Rules.X23ThrustEndMs) - 1;
                if (age >= (last + 1) / 60f) return;
                // Show the full path before impact, then remove the part already swept.
                int tick = Mathf.Clamp(Mathf.FloorToInt(age * 60f), first, last);
                float tail = ErgonP3Rules.X23ThrustTravel(tick * 1000.0 / 60) + ErgonP3Rules.X23ThrustOffset;
                float front = ErgonP3Rules.X23ThrustTravel(last * 1000.0 / 60) +
                    ErgonP3Rules.X23ThrustOffset + ErgonP3Rules.X23ThrustWidth;
                P3WarnBox(P3At(origin + dir * tail, y), 0, dir, front - tail, ErgonP3Rules.X23ThrustDepth,
                    age, first / 60f, 2 * (last + 1 - first) / 60f, false, clip);
            }

            void P3SlashWarning(RaidSimulation s, int act, float clip)
            {
                bool second = act == ErgonP3Rules.X23E56;
                int start = ErgonP3Rules.X23DueTick((int)P3Frame(act, second ? 8 : 6));
                float age = P3ActMs(s, act) * .001f - start / 60f;
                if (age < 0f) return;
                // SlashE23 tests the ground target at (player.x, player.y + 1).
                var boss = RaidSimulation.ErgonPx(s.Boss.Position);
                var at = P3At(boss.x, boss.y - 1f);
                void Sweep(int frame, bool ring)
                {
                    int first = ErgonP3Rules.X23DueTick((int)P3Frame(act, frame));
                    int last = ErgonP3Rules.X23DueTick((int)P3Frame(act, frame + 2));
                    float warn = (first - start) / 60f;
                    // The first half of the warning's post time is fully opaque.
                    float post = 2 * (last + 1 - first) / 60f;
                    if (ring) P3WarnRing(at, 1600, 700, age, warn, post, clip);
                    else P3WarnCircle(at, 700, age, warn, post, false, clip);
                }
                Sweep(second ? 12 : 11, false);
                if (second) Sweep(17, true);
            }

            void RainBoundary(RaidSimulation s, int i, Vector2 at, int state, float elapsedTicks)
            {
                if (state > 1) return;
                const float w = RaidSimulation.ErgonRainWidth, h = RaidSimulation.ErgonRainDepth;
                const float edge = RaidSimulation.ErgonRainOffset - h*.5f;
                var saved = A.MapSpace(at);
                try
                {
                    RotateLocal(-ErgonLaneClock.MirroredAngle(s.ErgonObjP(i,0),s.ErgonObjDir(i)),at);
                    float x = at.x-w*.5f;
                    // The moving edge stops at tick 130. The first damage check
                    // follows one full 250 ms pulse later, on tick 145.
                    const int travelTicks = (RaidSimulation.ErgonRainMoveMs * 60 + 999) / 1000;
                    const int pulseTicks = RaidSimulation.ErgonRainPulseMs * 60 / 1000;
                    float travel = state == 0 ? Mathf.Clamp01(1f - elapsedTicks * 1000f / (60 * RaidSimulation.ErgonRainMoveMs)) : 0f;
                    float y = at.y + edge - RaidSimulation.ErgonRainTravel * travel * travel;
                    float remaining = Mathf.Clamp01(1f - (elapsedTicks + (state == 0 ? 0 : travelTicks)) / (travelTicks + pulseTicks));
                    bool live = state == 1 && s.TickIndex - s.ErgonObjField(i, ErgonObjRules.Cnt) >= pulseTicks;
                    float flash = live ? 1f - Mathf.Clamp01((elapsedTicks % pulseTicks) * 1000f / (60 * 115f)) : 0f;
                    float alpha = live ? .17f + .055f * flash : .07f;
                    Fill(new Rect(x,y,w,h),new Color(.90f,.045f,.13f,alpha));
                    var color = live ? Color.Lerp(HazardEdge,Color.white,flash*.68f) : HazardClock;
                    CueLine(x,y,w,4f,color);
                    CueLine(x,y+h,w,4f,color);
                    Fill(new Rect(x,y,3,h),color);
                    Fill(new Rect(x+w-3,y,3,h),color);
                    if (!live) CueLine(x,y+remaining*95f,w,2.5f,Alpha(HazardClock,.86f));
                }
                finally { GUI.matrix = saved; }
            }

            void P3DangerCues(RaidSimulation s, float ex)
            {
                if (Event.current.type!=EventType.Repaint || s.ErgonObj==null) return;
                float fraction = Mathf.Clamp(ex*60f,0f,1f);
                int sphereCount=0, held=0, falling=meteorRows.Length;
                for(int i=0;i<ErgonObjRules.Cap;i++)
                {
                    int k=s.ErgonObjKind(i);
                    if (k==ErgonP3Obj.Ex5Meteor || k==ErgonP3Obj.MeteorWarn)
                    {
                        int phase = s.ErgonObjField(i,ErgonObjRules.Cur);
                        if (phase==0) meteorRows[--falling]=i;
                        else if (phase==1 && k==ErgonP3Obj.Ex5Meteor) meteorRows[held++]=i;
                        continue;
                    }
                    if (k==ErgonP3Obj.StackSphere)
                    {
                        if(s.ErgonObjField(i,ErgonObjRules.Cur)==ErgonP3SphereRules.SphShot)
                            sphereCueRows[sphereCount++]=i;
                        continue;
                    }
                    if (k == ErgonP3Obj.X6Hole)
                    {
                        if (RaidSimulation.X6HoleDamagePercent(s.ErgonObjField(i, ErgonObjRules.Cur)) > 0)
                        {
                            PrepareCueStrokes();
                            EntryStroke(P3At(s.ErgonObjX(i), s.ErgonObjY(i)), ErgonP3Rules.X6HoleRadius, HazardEdge);
                        }
                        continue;
                    }
                    // The meteor-slowing line is removed before the generic time-bomb explosion.
                    // Keep its own field animation, without the red detonation countdown.
                    if (k == ErgonP3Obj.TbLine && s.IsEx5SlowLine(i)) continue;
                    if (k!=ErgonP3Obj.NaTeleport4 && k!=ErgonP3Obj.TbCircle && k!=ErgonP3Obj.TbLine &&
                        k!=ErgonP3Obj.X6TbRing && k!=ErgonP3Obj.Ex0Ring && k!=ErgonP3Obj.Ex1RainLine) continue;
                    int state=s.ErgonObjField(i,ErgonObjRules.Cur);
                    if (k==ErgonP3Obj.NaTeleport4)
                    {
                        float left=(RaidSimulation.ErgonDropWarningTicks() - (s.TickIndex-s.ErgonObjField(i,ErgonObjRules.Born))-fraction)*1000f/60f;
                        // Drop uses ground distance (dy / Rate); crystal and sphere hits
                        // use damage boxes in screen space and must remain circular.
                        DangerCircle(A.ScreenAt(s.ErgonDropCenter(i),0),300f,left,1700f,105f,ErgonRules.Rate);
                        continue;
                    }
                    var at=P3At(s.ErgonObjX(i),s.ErgonObjY(i));
                    float elapsed=s.TickIndex-s.ErgonObjField(i,ErgonObjRules.Cnt)+fraction;
                    if(k==ErgonP3Obj.Ex1RainLine)
                    {
                        RainBoundary(s,i,at,state,elapsed);
                        continue;
                    }
                    if(state!=1 && state!=2) continue;
                    if(state==2 && elapsed>6f) continue;
                    float deadline=Mathf.Ceil(s.ErgonObjP(i,0)*60f/1000f);
                    if(k==ErgonP3Obj.X6TbRing) deadline=Mathf.Ceil(deadline/6f)*6f;
                    float remaining=((state==2?0f:deadline)-elapsed)*1000f/60f;
                    float r=s.ErgonObjP(i,1);
                    if(k==ErgonP3Obj.TbLine) TimeStrip(at,s.ErgonObjP(i,2),r,remaining);
                    else
                    {
                        bool ring=k!=ErgonP3Obj.TbCircle;
                        if(ring && remaining<=1350f)
                        {
                            PrepareCueStrokes();
                            EntryStroke(at,r,Alpha(HazardEdge,Mathf.Clamp01((1350f-remaining)/150f)));
                        }
                        DangerCircle(at,ring?r*1.5f:r,remaining,1350f,76f);
                    }
                }
                // Render after all floor effects so row reuse cannot hide the next impact.
                if (held>0 || falling<meteorRows.Length)
                {
                    PrepareCueStrokes();
                    float aheadMs = fraction * (1000f / 60f);
                    for (int j=0;j<held;j++) MeteorClock(s,meteorRows[j],true,aheadMs);
                    for (int j=falling;j<meteorRows.Length;j++) MeteorClock(s,meteorRows[j],false,aheadMs);
                }
                // Moving lethal spheres stay above the overlapping area effects.
                for(int j=0;j<sphereCount;j++)
                {
                    int i=sphereCueRows[j];
                    var at=P3At(s.ErgonObjX(i),s.ErgonObjY(i));
                    float age=s.TickIndex-s.ErgonObjField(i,ErgonObjRules.Cnt)+fraction;
                    float hit=Mathf.Ceil(ErgonP3SphereRules.ShotHitMs*60f/1000f);
                    DangerCircle(at,ErgonP3SphereRules.ShotRadius,(hit-age)*1000f/60f,800f,74f);
                }
            }
            readonly int[] meteorRows = new int[ErgonObjRules.Cap];
            readonly int[] sphereCueRows = new int[ErgonObjRules.Cap];

            static Texture2D entryInkStroke, entryColorStroke;
            readonly ErgonRingClock[] entryClocks = new ErgonRingClock[ErgonObjRules.Cap];
            static readonly Color EntryInk = new Color(.015f, .025f, .085f);
            static readonly Color EntryNext = new Color(.2f, 1f, .88f);
            static readonly Color EntryLater = new Color(.7f, .8f, 1f, .42f);

            void EntryStroke(Vector2 at, float radius, Color color, float depth = 1f)
            {
                // Centre both outlines on the projected gameplay radius.
                float diameter = radius * 2f;
                Oval(entryInkStroke, at, diameter / .969f, diameter * depth * A.MapFitY / .969f, Alpha(EntryInk, color.a * .76f));
                Oval(entryColorStroke, at, diameter / .985f, diameter * depth * A.MapFitY / .985f, color);
            }

            void P3EntryOrder(RaidSimulation s, float ex)
            {
                if (Event.current.type != EventType.Repaint) return;
                int count = ErgonRingClock.Collect(s, entryClocks);
                if (count == 0) return;
                PrepareCueStrokes();
                float now = s.TickIndex + Mathf.Clamp(ex * 60f, 0, 1);
                // No prompts or numbers. Paint the nearest deadline last and
                // give the next circle a faint lead-in before it takes over.
                for (int j = count - 1; j >= 0; j--)
                {
                    var r = entryClocks[j];
                    var at = P3At(s.ErgonObjX(r.Row), s.ErgonObjY(r.Row));
                    if (r.Active)
                    {
                        EntryStroke(at, r.Radius, new Color(1f, 1f, 1f, .86f), r.Depth);
                        continue;
                    }
                    bool next = r.Rank == 1;
                    float ticks = Mathf.Max(0, r.Due - now);
                    float remaining = Mathf.Clamp01(ticks / Mathf.Max(1, Mathf.Min(144, r.Duration)));
                    float extra = Mathf.Min(110f, r.Radius * .75f) * remaining;
                    if (next || (r.Rank == 2 && ticks < 108))
                    {
                        float opacity = next ? 1f : .44f * Mathf.Clamp01((108f - ticks) / 30f);
                        EntryStroke(at, r.Radius + extra, new Color(1f, .86f, .36f, opacity), r.Depth);
                    }
                    EntryStroke(at, r.Radius, next ? EntryNext : EntryLater, r.Depth);
                }
            }

            // The common states have no attack table entry. The replicated action clock also works
            // after a correction or a late join, independently of sound playback and local frame rate.
            void P3FinishCover(RaidSimulation sim)
            {
                int act = sim.ErgonAction, dir = sim.ErgonFacing;
                var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                float ms = P3ActMs(sim, act);
                var front = P3At(b.x, b.y + 1);
                var back = P3At(b.x, b.y - 1);
                switch (act)
                {
                    case ErgonP3Rules.ActNeutralize:
                        P3Fx("ergon3_a_neutralize_effect_neutralizeergon3p_00", ms, P3At(b.x, b.y + 1, 60), dir);
                        bool ending = ms >= P3Frame(act, ErgonP3Rules.NeutralLastFrame);
                        float age = ms - P3Frame(act, ending ? ErgonP3Rules.NeutralLastFrame : 2);
                        P3Fx(ending ? "ergon3_a_neutralize_effect_groggy_end_00" : "ergon3_a_neutralize_effect_groggy_00", age, back, dir, !ending);
                        P3Fx(ending ? "ergon3_a_neutralize_effect_groggy_end_05" : "ergon3_a_neutralize_effect_groggy_05", age, front, dir, !ending);
                        break;
                    case ErgonP3Rules.ActLast:
                        P3Fx("ergon3_a_last_effect_castingforceendinwave_00", ms, P3At(b.x, b.y + 1, 80), dir);
                        break;
                    case ErgonP3Rules.ActEnd00:
                        P3Fx("ergon3_a_end_effect_delezie01_01", ms, front, dir);
                        ms -= P3Frame(act, 3);
                        P3Fx("ergon3_a_end_effect_castingauraout_00", ms, back, dir, true);
                        P3Fx("ergon3_a_end_effect_aura", ms, front, dir, true);
                        break;
                    case ErgonP3Rules.ActEnd01:
                        ms -= P3Frame(act, 3);
                        P3Fx("ergon3_a_end_effect_castingauraout_end_00", ms, back, dir);
                        P3Fx("ergon3_a_end_effect_incoming_11", ms, front, dir);
                        P3Fx("ergon3_a_end_effect_deepenend_11", ms, P3At(b.x, b.y - 1, 40), dir);
                        break;
                    case ErgonP3Rules.X6E16:
                        foreach (var ev in sim.Events)
                            if (ev.Kind == "ErgonP3Ex6ShotFx")
                                P3Fx("ergon3_a_attack_ex_6_effect_blackhole_shot_00", ev.Age * 1000f, A.ScreenAt(ev.Position, 0), dir);
                        break;
                }
            }

            // ---------------- HUD: the retry-0 notices ----------------
            void P3Hud(RaidSimulation sim)
            {
                int seq = sim.Boss.ActionSequence;
                float e21 = P3ActMs(sim, ErgonP3Rules.ActE21), e22 = P3ActMs(sim, ErgonP3Rules.ActE22);

                if (e21 >= P3Frame(ErgonP3Rules.ActE21, 2) && p3NoticeSeq != seq * 2)
                {
                    p3NoticeSeq = seq * 2;
                    ErShowNotice(P3Notice0, 3000); // E21 f2 T10 B11 (notice.ani 3000 ms)
                }

                if (e22 >= P3Frame(ErgonP3Rules.ActE22, 5) && p3NoticeSeq != seq * 2 + 1)
                {
                    p3NoticeSeq = seq * 2 + 1;
                    ErShowNotice(P3Notice1, 3000); // E22 f5 T13 B14 (RGB 255 0 51)
                }

                ErgonNoticeStamp();
                P3ExHud(sim);
            }

            // ---------------- cinema scope: 550 .. 5890 and 10000 .. 12000 ----------------
            float P3Scope(RaidSimulation sim)
            {
                // Match the interpolated arrival camera and background clock between network updates.
                float t = sim.ErgonFinalMs * .001f + A.PresentationExtrapolation();
                float a = Scope(t, RaidSimulation.ErgonFinalWalkMs * .001f, RaidSimulation.ErgonFinalSeatsMs * .001f);
                float c = Scope(t, RaidSimulation.ErgonFinalLock2From * .001f, RaidSimulation.ErgonFinalLock2To * .001f);
                return Mathf.Max(a, c);
            }

            // ---------------- camera objects ----------------
            bool P3Camera(RaidSimulation sim, out Vector2 focus, out float weight, out float zoom)
            {
                focus = Vector2.zero;
                weight = 0f;
                zoom = 1f;
                float ms = sim.ErgonFinalMs + A.PresentationExtrapolation() * 1000f;

                // 3pchangecamera2: start_time 50, on until 5890, restore 100
                if (ms < RaidSimulation.ErgonFinalSeatsMs + 100f)
                {
                    focus = new Vector2(RaidSimulation.ErgonGeo3.CentreX - 25f, -220f);
                    zoom = .8f;
                    weight = ms < 50f ? ms / 50f : ms < RaidSimulation.ErgonFinalSeatsMs ? 1f : 1f - (ms - RaidSimulation.ErgonFinalSeatsMs) / 100f;
                    weight = Mathf.Clamp01(weight);
                    return weight > 0f;
                }

                // incomming_camera 109119016: from E21 f1 (10000)
                const float on = RaidSimulation.ErgonFinalLock2From;

                if (ms < on)
                {
                    return false;
                }

                if (P3Ex6Camera(sim, out focus, out weight, out zoom)) return true;

                float e21Start = RaidSimulation.ErgonFinalE21Ms, z12 = e21Start + P3Frame(ErgonP3Rules.ActE21, 12);
                float e22Start = e21Start + P3Frame(ErgonP3Rules.ActE21, 15);
                float c2 = e22Start + P3Frame(ErgonP3Rules.ActE22, 4), c3 = e22Start + P3Frame(ErgonP3Rules.ActE22, 18);
                float off = c3 + 2000f;
                var spawn = new Vector2(ErgonP3Rules.RevealX, 429f);
                var boss = new Vector2(ErgonP3Rules.RevealX, ErgonP3Rules.RevealY);
                zoom = 1f;
                focus = spawn;

                if (ms >= z12)
                {
                    zoom = Mathf.Lerp(1f, .85f, Mathf.Clamp01((ms - z12) / 3000f)); // custom_01 ZOOM 0.85 / 3000
                }

                if (ms >= c2)
                {
                    float u = IncomingEase((ms - c2) / 500f);
                    float z0 = Mathf.Lerp(1f, .85f, Mathf.Clamp01((c2 - z12) / 3000f));
                    focus = Vector2.Lerp(spawn, boss, u); // custom_02 move to the boss 500 ms
                    zoom = Mathf.Lerp(z0, 1.25f, u); // + ZOOM 1.25 / 500
                }

                if (ms >= c3)
                {
                    focus = boss;
                    zoom = ms < c3 + 500f ? Mathf.Lerp(1.25f, .8f, Mathf.Clamp01((ms - c3) / 400f)) // custom_03 ZOOM 0.8 / 400
                        : Mathf.Lerp(.8f, .76f, Mathf.Clamp01((ms - c3 - 500f) / 1500f)); // f1 ZOOM 0.76 / 1500
                }

                weight = ms < on + 800f ? (ms - on) / 800f : ms < off ? 1f : 1f - (ms - off) / 1000f; // start 800, restore 1000
                weight = Mathf.Clamp01(weight);
                return weight > 0f;
            }

            internal static string P3Music(RaidSimulation sim)
            {
                // the map [sound] M_AMBIENT_MUSIC_03 until E21 f1 `SET BGM M_ERGON_HERMIT_3PHASE` (arrival + 10000 ms)
                return sim.ErgonFinalMs < RaidSimulation.ErgonFinalLock2From ? "bgm_ambient_music_03" : "ergon/bgm_ergon_hermit_3phase";
            }
        }
    }
}
