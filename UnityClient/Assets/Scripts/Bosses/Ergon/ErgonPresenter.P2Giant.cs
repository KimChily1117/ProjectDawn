using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 p2 giant -- 극 에르곤 2페이즈 거대화 (E20 .. E21, RaidSimulation.ErgonGiant.cs) on the presenter slots. Replaces the Codex draft
        //  (ErgonPresenter.Late.cs GiantBody + the procedural giant warnings). Every picture is an original composed clip of
        //  Resources/Ergon/manifest_layers.json (Research/ergon-extreme-20261211/p2s4/GIANT-ART.md: "ergon2_g_*", "ergon2_giantscratch_*",
        //  "ergon2_etc_20_full" / "_21_full" / "_155_full", "ergon2_jump_01" / "_04"), drawn with Color.white and A.NfK(id); rotations by
        //  RotateLocal (degrees of the data, positive = screen counter-clockwise; mirrored by the object's direction).
        //  Slots and layers (the .obj [layer] / [CHANGE LAYER] / [DRAW LAYER (LEVEL)] of dump-giant-obj.txt):
        //   - BossBody (actor order): the boss E20 etc_20 / E21 etc_21 (E22 .. E29 draw nothing: etc_22.ani has no image) and the
        //     magatamaobject (NORMAL, at the boss, floating height 50);
        //   - GroundObjects (ground band): moon / sunboom (middleback), production Loop (BOTTOM), Attack_T FLASH LAYER BOTTOM, magatama
        //     shadows, giantmist ExpReady smoke + sign, the falling cracks 01_00 / 01_05 (BOTTOM), then the giantergon while it is on the
        //     NORMAL layer (Stay, and the actions that keep it: map y 100 is behind every player);
        //   - CoverEffects (cover band, in DRAW LAYER LEVEL order): the giantergon on COVER -2 (Attack_00 / 06 and the Return after 06),
        //     production Start / End + giant01*_0x (0), wallside_00 (0), screen_attack loops (2) / cracks (3 moon, 8 sun) / Start / End
        //     motions, giantergon Basic (COVER 10), moonline / suncircle (cover objects; WolfMoonLineStart 99), scratches (100), the NORMAL
        //     objects without a body to sort with (mist Start / Exp, falling ErgonFalling + 01_18 / 01_06, MagatamaFog) -- the existing
        //     PROJECT RULE of this presenter (NORMAL-layer object pictures in the cover band), then the black FLASHes (COVER);
        //   - Warnings: gianttargetwarning Trace's two SIMPLE WARNING CIRCLEs;
        //   - CameraOverride: giantcamera2 / giantcamera (CAMZOOM-SPEC.md + reference video, see GiantCamera);
        //   - sounds: the sim's "ErgonGiantSnd" events (ErgonGiantObj.Snd* index -> GiantSoundTags), BGM through ErgonMusic,
        //     AMB_POLLUTED_HERMITAGE_FOREST_02 on its own looping source (GiantSoundTick).
        //  Not drawn (미확인 / no data): SHAKING (no shake on the Ergon room camera yet), the mapanimationobject's animated layers (the room
        //   picture is the static frame 0, GIANT-ART.md), Proc T30 OrkHit (origin 미확인), the boss E20 PARABOLA z (E152 precedent).
        internal sealed partial class ErgonPresenter
        {
            const float GiantCx = ErgonP2Rules.MapCenterX, GiantCy = ErgonP2Rules.MapCenterY;

            float GiantNow(RaidSimulation sim) => sim.ErgonGiantMs + A.PresentationExtrapolation() * 1000f;

            float GiantStateMs(RaidSimulation sim, int i) => (sim.TickIndex - sim.ErgonObjField(i, ErgonObjRules.Aux2)) * 1000f / 60f
                + A.PresentationExtrapolation() * 1000f;

            // one composed clip; t in ms; turned by deg (screen counter-clockwise for dir 1, mirrored for dir -1)
            void GiantClip(string id, float ms, Vector2 at, float scale, int dir, bool loop, float deg = 0f, float alpha = 1f)
            {
                if (ms < 0f)
                {
                    return;
                }

                // The start art extends upward, the loop extends right. Apply the
                // mirror in sprite space, before rotating either into the hit plane.
                var keep = GUI.matrix;
                try
                {
                    if (deg != 0f) RotateLocal(-deg * dir, at);
                    if (dir < 0) ScaleLocal(new Vector2(-1f, 1f), at);
                    A.DrawEffect(id, ms / 1000f, at, scale * A.NfK(id), 1, new Color(1, 1, 1, alpha), loop);
                }
                finally { GUI.matrix = keep; }
            }

            static void GiantFlash(float t, float start, float fadeIn, float hold, float fadeOut)
            {
                float e = t - start, a = e < 0 ? 0 : e < fadeIn ? e / fadeIn : e < fadeIn + hold ? 1 : 1 - (e - fadeIn - hold) / fadeOut;

                if (a > 0f)
                {
                    Fill(new Rect(-20000f, -20000f, 40000f, 40000f), new Color(0f, 0f, 0f, Mathf.Clamp01(a)));
                }
            }

            // ---------------- BossBody ----------------
            void GiantBossBody(RaidSimulation sim, Vector2 at)
            {
                float t = GiantNow(sim);

                if (t < 5370f)
                { // E20 etc_20.act (5470 ms, f27 5370 -> E22); f1 Jump_01 / f6 Jump_04 [CREATE ANIMATION OBJECT] TARGET 0 (not following)
                    ErFull("ergon2_etc_20_full", t / 1000f, at, sim.ErgonFacing, false);
                    GiantClip("ergon2_jump_01", t - 100f, ErScreen(sim.ErgonP2Var[ErgonField.StartX] / 16f, sim.ErgonP2Var[ErgonField.StartY] / 16f), 1f,
                        sim.ErgonFacing, false);
                    GiantClip("ergon2_jump_04", t - 600f, ErScreen(GiantCx, GiantCy - 100f), 1f, 1, false);
                    return;
                }

                if (t >= 89580f)
                { // E21 etc_21.act (4280 ms loop) until E30 / E31 at 91380
                    ErFull("ergon2_etc_21_full", (t - 89580f) / 1000f, at, sim.ErgonFacing, true);
                    return;
                }

                GiantMagatama(sim, t, false);
            }

            // magatamaobject 109123154 (E22 ON SET at the boss (map_x_5, map_y_5), [floating height] 50): next 1 (moon) Start -> Loop, next 0
            //  RStart -> RLoop; f0..f2 (0..810) INTERPOLATION z +50 ACCEL, f3 (1510) SET FLOATING WAVE 5 2000 (PROJECT RULE: a sine of
            //  amplitude 5 px, period 2000 ms -- the engine curve is 미확인), f4 (2210) -> Loop; E29 T5 (88580) End (f3 1440 -> Wait, empty).
            //  Shadows (BOTTOM): INCOMING_MAGATAMA first/shadow_00 0 .. 1920, then shadow_00.
            void GiantMagatama(RaidSimulation sim, float t, bool shadow)
            {
                float e = t - 5370f;

                if (e < 0f || t >= 88580f + 1440f)
                {
                    return;
                }

                bool sun = sim.ErgonGiantSun;
                float x = ErgonP2Rules.MapX[5], y = ErgonP2Rules.MapY[5];

                if (shadow)
                {
                    if (t < 88580f)
                    {
                        GiantClip(e < 1920f ? "ergon2_g_magatama_shadow_first" : "ergon2_g_magatama_shadow", e < 1920f ? e : e - 1920f, ErScreen(x, y), 1f, 1, true);
                    }

                    return;
                }

                float u = Mathf.Clamp01(e / 810f);
                float z = 50f + 50f * u * u + (e >= 1510f ? 5f * Mathf.Sin((e - 1510f) / 2000f * 2f * Mathf.PI) : 0f);
                var p = A.ScreenAt(RaidSimulation.ErgonAt(x, y), z);

                if (t >= 88580f)
                {
                    GiantClip("ergon2_g_magatama_end", t - 88580f, p, 1f, 1, false);
                }
                else if (e < 2210f)
                {
                    GiantClip(sun ? "ergon2_g_magatama_rstart" : "ergon2_g_magatama_start", e, p, 1f, 1, false);
                }
                else
                {
                    GiantClip(sun ? "ergon2_g_magatama_rloop" : "ergon2_g_magatama_loop", e - 2210f, p, 1f, 1, true);
                }
            }

            // ---------------- the giantergon 109119150 ----------------
            static readonly string[] GiantBodyClips =
            {
                null, "ergon2_g_body_stay", "ergon2_g_body_attack_00", "ergon2_g_body_attack_01", "ergon2_g_body_attack_02", "ergon2_g_body_hide",
                "ergon2_g_body_return", null, "ergon2_g_body_attack_06", "ergon2_g_body_attack_07", "ergon2_g_body_attack_08", "ergon2_g_body_attack_t",
                "ergon2_g_body_basic",
            };

            // .obj [layer] cover; Basic CHANGE LAYER COVER 10, Stay NORMAL, Attack_00 / 06 COVER -2, the rest keep the layer they find
            //  (Return after Attack_06 stays COVER -2): 1 = cover band level 10, 2 = cover band level -2, 0 = NORMAL (ground band)
            int GiantBodyLayer(RaidSimulation sim, int action)
            {
                if (action == ErgonGiantObj.BodyBasic) return 1;
                if (action == ErgonGiantObj.BodyA00 || action == ErgonGiantObj.BodyA06) return 2;
                if (action == ErgonGiantObj.BodyReturn && sim.ErgonGiantAction == 37) return 2;
                return 0;
            }

            void GiantErgon(RaidSimulation sim, int layer)
            {
                sim.ErgonGiantBody(out int action, out int ms);

                if (action == ErgonGiantObj.BodyNone || GiantBodyLayer(sim, action) != layer)
                {
                    return;
                }

                float t = ms + A.PresentationExtrapolation() * 1000f;
                var p = ErScreen(GiantCx, 100f); // created at MAP (mapCenterX, 100) FIX RIGHT; Hide's two ON SET TELEPORTs end at x = mapCenterX
                string clip = action >= 0 && action < GiantBodyClips.Length ? GiantBodyClips[action] : null;

                if (clip != null)
                {
                    GiantClip(clip, t, p, 1f, 1, action == ErgonGiantObj.BodyStay);
                }

                // [CREATE ANIMATION OBJECT] GiantAttack0x_0y TARGET 0 MY DIRECTION FOLLOW PARENT SCALE at the action frames (attack_0x.act starts;
                //  Attack_00 / 06 leave at f21 / f23 before their f24 / f25 ones)
                switch (action)
                {
                    case ErgonGiantObj.BodyA00:
                    case ErgonGiantObj.BodyA06:
                        GiantClip("ergon2_g_giantattack01_03", t - 1820f, p, 1f, 1, false);
                        GiantClip("ergon2_g_giantattack01_04", t - 2100f, p, 1f, 1, false);
                        break;
                    case ErgonGiantObj.BodyA01:
                        GiantClip("ergon2_g_giantattack02_03", t - 1820f, p, 1f, 1, false);
                        GiantClip("ergon2_g_giantattack02_04", t - 1960f, p, 1f, 1, false);
                        break;
                    case ErgonGiantObj.BodyA07:
                        GiantClip("ergon2_g_giantattack02_03", t - 1547f, p, 1f, 1, false);
                        GiantClip("ergon2_g_giantattack02_04", t - 1666f, p, 1f, 1, false);
                        break;
                    case ErgonGiantObj.BodyA02:
                        GiantClip("ergon2_g_giantattack03_03", t - 1680f, p, 1f, 1, false);
                        GiantClip("ergon2_g_giantattack03_04", t - 1960f, p, 1f, 1, false);
                        break;
                    case ErgonGiantObj.BodyA08:
                        GiantClip("ergon2_g_giantattack03_03", t - 1344f, p, 1f, 1, false);
                        GiantClip("ergon2_g_giantattack03_04", t - 1568f, p, 1f, 1, false);
                        break;
                }
            }

            // ---------------- ground band ----------------
            void GiantGround(RaidSimulation sim)
            {
                if (!sim.ErgonGiant)
                {
                    return;
                }

                float t = GiantNow(sim);
                bool sun = sim.ErgonGiantSun;
                // moon / sunobject End 2200: MoonBoom_00 / SunBoom_00 (1500) TARGET 0 at MAP (762, -100); [layer] middleback
                GiantClip(sun ? "ergon2_g_sunboom_00" : "ergon2_g_moonboom_00", t - 2200f, ErScreen(762f, -100f), 1f, 1, false);

                // giantproduction Loop (LAYER BOTTOM) at (mapCenterX, 200) from Start f2 (2900 + 1100) until E21
                if (t >= 4000f && t < 89580f)
                {
                    GiantClip("ergon2_g_prod_loop", t - 4000f, ErScreen(GiantCx, 200f), 1f, 1, true);
                }

                // Attack_T ON SET (E29 81580): FLASH SCREEN 1000 6780 800 RGBA 0 0 0 255 LAYER BOTTOM
                GiantFlash(t, 81580f, 1000f, 6780f, 800f);
                GiantMagatama(sim, t, true);

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);

                    if (k == ErgonGiantObj.Mist && sim.ErgonObjField(i, ErgonObjRules.Cur) == 2)
                    { // ExpReady ON SET GogokSmoke01_01 (BOTTOM, loop), exp_wait_time - 2100 = 4400: GogokSmoke01Sign (BOTTOM, 2100)
                        float e = GiantStateMs(sim, i);
                        var p = ErScreen(sim.ErgonObjX(i), sim.ErgonObjY(i));
                        GiantClip("ergon2_g_gogoksmoke01_01", e, p, 1f, 1, true);
                        GiantClip("ergon2_g_gogoksmoke01sign", e - 4400f, p, 1f, 1, false);
                    }
                    else if (k == ErgonGiantObj.Fall && sim.ErgonObjField(i, ErgonObjRules.Cur) == 1)
                    { // Exp 200 ms: GiantCrack01_00 (BOTTOM -1) / 01_05 (BOTTOM), SCALE PERCENT 140
                        float e = GiantStateMs(sim, i) - 200f;
                        var p = ErScreen(sim.ErgonObjX(i), sim.ErgonObjY(i));
                        GiantClip("ergon2_g_giantcrack01_00", e, p, 1.4f, 1, false);
                        GiantClip("ergon2_g_giantcrack01_05", e, p, 1.4f, 1, false);
                    }
                }

                GiantErgon(sim, 0); // NORMAL layer at map y 100: behind every actor
            }

            // ---------------- cover band ----------------
            // Each row has a separate random delay. Show only the imminent
            // contacts over the existing art; the sun ring's middle is clear.
            // Match ScreenRectHits: local +X points into the damaging half.
            void GiantScreenEdge(RaidSimulation s, int i)
            {
                int state = s.ErgonObjField(i, ErgonObjRules.Cur);
                if (state == ErgonGiantObj.ScrEnd) return;
                bool paired = s.ErgonObjP(i, 2) == 1;
                if (paired && state != ErgonGiantObj.ScrCrack) return;
                var pivot = ErScreen(s.ErgonObjX(i), s.ErgonObjY(i));
                int dir = s.ErgonObjDir(i);
                float angle = s.ErgonObjP(i, 1);
                var saved = A.MapSpace(pivot);
                try
                {
                    RotateLocal((dir < 0 ? 180f : 0f) - dir * angle, pivot);
                    float edge = pivot.x + ErgonGiantObj.ScreenOffset;
                    Fill(new Rect(edge, pivot.y - 1000f, 22f, 2000f), Alpha(HazardEdge, .48f));
                    Fill(new Rect(edge - 1f, pivot.y - 1000f, 2f, 2000f), Alpha(HazardClock, .95f));
                }
                finally { GUI.matrix = saved; }
            }

            void GiantContactCues(RaidSimulation s,float exMs)
            {
                if (Event.current.type!=EventType.Repaint) return;
                for(int i=0;i<ErgonObjRules.Cap;i++)
                {
                    int k=s.ErgonObjKind(i);
                    if (k == ErgonGiantObj.Screen)
                    {
                        GiantScreenEdge(s, i);
                        continue;
                    }
                    bool line=k==ErgonGiantObj.Line;
                    if(!line && k!=ErgonGiantObj.Ring) continue;
                    float due=s.ErgonObjP(i,1)+(line?ErgonGiantObj.LineDelayMs:ErgonGiantObj.RingDelayMs);
                    float left=Mathf.Ceil(due*60f/1000f)*(1000f/60f)-s.ErgonObjMs(i)-exMs;
                    if(left>680f || left < -75f) continue;
                    float a=Mathf.Clamp01((680f-left)/150f)*Mathf.Clamp01(1f+left/75f);
                    float intensity=1f-Mathf.Clamp01(Mathf.Max(0,left)/160f);
                    var at=ErScreen(s.ErgonObjX(i),s.ErgonObjY(i));
                    var color=Alpha(Color.Lerp(line?new Color(1f,.36f,.77f):HazardClock,Color.white,intensity),a*(.38f+intensity*.62f));
                    if(line)
                    {
                        var m=A.MapSpace(at);
                        try
                        {
                            RotateLocal(-s.ErgonObjP(i,0)*s.ErgonObjDir(i),at);
                            const float len=ErgonGiantObj.LineLength;
                            CueLine(at.x-len*.5f,at.y,len,ErgonGiantObj.LineWidth,color);
                        }
                        finally { GUI.matrix=m; }
                    }
                    else
                    {
                        PrepareCueStrokes();
                        float scale=s.ErgonObjP(i,0);
                        float radius=(ErgonGiantObj.RingInner+ErgonGiantObj.RingOuter)*.5f*scale;
                        EntryStroke(at,radius,color);
                        if(left>65f) EntryStroke(at,radius+left*.065f,Alpha(color,a*.29f));
                    }
                }
            }

            readonly int[] screenLayers = new int[ErgonObjRules.Cap];

            void GiantCover(RaidSimulation sim)
            {
                if (!sim.ErgonGiant)
                {
                    return;
                }

                float t = GiantNow(sim);
                bool sun = sim.ErgonGiantSun;
                GiantErgon(sim, 2); // COVER -2

                // giantproduction 109123132 at (mapCenterX, 200): Start / StartSun 2900 .. 4000 (f2 1100 -> Loop) + giant01back_06 / screen_06 /
                //  floor_02 at TARGET (0, -440, 0) COVER 0; End / EndSun at E21 (TELEPORT (mapCenterX, mapCenterY)), f10 1000 DESTROY
                float ps = t - 2900f;

                if (ps >= 0f && ps < 1100f)
                {
                    GiantClip(sun ? "ergon2_g_prod_startsun" : "ergon2_g_prod_start", ps, ErScreen(GiantCx, 200f), 1f, 1, false);
                }

                var up = ErScreen(GiantCx, 200f - 440f);
                GiantClip("ergon2_g_giant01back_06", ps, up, 1f, 1, false);
                GiantClip("ergon2_g_giant01screen_06", ps, up, 1f, 1, false);
                GiantClip("ergon2_g_giant01floor_02", ps, up, 1f, 1, false);
                float pe = t - 89580f;

                if (pe >= 0f && pe < 1000f)
                {
                    GiantClip(sun ? "ergon2_g_prod_endsun" : "ergon2_g_prod_end", pe, ErScreen(GiantCx, GiantCy), 1f, 1, false);
                }

                // giantfireline (giantergon f3 = 3230): WallSide_00 at (mapCenterX, map_y_0) COVER, CREATE FADE IN 500, until E21 T4
                if (t >= 3230f && t < 89580f)
                {
                    GiantClip("ergon2_g_wallside_00", t - 3230f, ErScreen(GiantCx, ErgonP2Rules.MapY[0]), 1f, 1, true, 0f, Mathf.Clamp01((t - 3230f) / 500f));
                }

                float ex = A.PresentationExtrapolation() * 1000f;

                // screen_attack 109123108 (cover): loops (2), cracks (moon 3 / sun 8), Start / End motions
                int screenCount = ErgonGiantLayers.Collect(sim, screenLayers);
                for (int pass = 0; pass < 2; pass++)
                    for (int n = 0; n < screenCount; n++)
                        GiantScreen(sim, screenLayers[n], sun, pass);

                GiantErgon(sim, 1); // Basic COVER 10

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);

                    if (k == 0 || k < ErgonGiantObj.First || k > ErgonGiantObj.Last || k == ErgonGiantObj.Screen)
                    {
                        continue;
                    }

                    float ms = sim.ErgonObjMs(i) + ex, x = sim.ErgonObjX(i), y = sim.ErgonObjY(i);
                    int dir = sim.ErgonObjDir(i);
                    var p = ErScreen(x, y);

                    switch (k)
                    {
                        case ErgonGiantObj.Line:
                        { // Basic rr(100,300) -> Start (WolfMoonLineStart_00 ROTATE BY DEGREE angle, COVER 99) -> 100 Loop -> 1500 End (750)
                            float a = sim.ErgonObjP(i, 0), w = sim.ErgonObjP(i, 1);
                            GiantClip("ergon2_g_wolfmoonlinestart_00", ms - w, p, 1f, dir, false, a);

                            if (ms >= w + 100f && ms < w + ErgonGiantObj.LineDelayMs)
                            {
                                GiantClip("ergon2_g_moonline_loop", ms - w - 100f, p, 1f, dir, true, a, .67f);
                            }

                            GiantClip("ergon2_g_moonline_end", ms - w - ErgonGiantObj.LineDelayMs, p, 1f, dir, false, a);
                            break;
                        }
                        case ErgonGiantObj.Ring:
                        { // Start f0 WolfSunCircleStart_00 (FOLLOW PARENT SCALE) -> 100 Loop (OBJECT SCALE o:scale) -> 1750 End (830)
                            float s = sim.ErgonObjP(i, 0), w = sim.ErgonObjP(i, 1);
                            GiantClip("ergon2_g_wolfsuncirclestart_00", ms - w, p, s, dir, false);

                            if (ms >= w + 100f && ms < w + ErgonGiantObj.RingDelayMs)
                            {
                                GiantClip("ergon2_g_suncircle_loop", ms - w - 100f, p, s, dir, true, 0f, .58f);
                            }

                            GiantClip("ergon2_g_suncircle_end", ms - w - ErgonGiantObj.RingDelayMs, p, s, dir, false);
                            break;
                        }
                        case ErgonGiantObj.Mist:
                        {
                            int st = sim.ErgonObjField(i, ErgonObjRules.Cur);
                            float e = GiantStateMs(sim, i);

                            if (st == 1)
                            {
                                GiantClip("ergon2_g_mist_start", e, p, 1f, 1, true); // Start (2000 loop; f39 1950 -> ExpReady)
                            }
                            else if (st == 3)
                            {
                                GiantClip("ergon2_g_giantbomb01_06", e, p, sim.ErgonObjP(i, 1) / 100f, 1, false); // Exp f0 SCALE PERCENT rr(80,110)
                            }

                            break;
                        }
                        case ErgonGiantObj.Fall:
                            if (sim.ErgonObjField(i, ErgonObjRules.Cur) == 1)
                            { // Exp ON SET ErgonFalling (384) DIRECTION by rand_direction (1 RIGHT / 2 LEFT, PROJECT RULE: the value order), SCALE 180;
                              //  200: GiantCrack01_18 / 01_06 (NORMAL) SCALE 140
                                float e = GiantStateMs(sim, i);
                                GiantClip("ergon2_g_ergonfalling", e, p, 1.8f, sim.ErgonObjP(i, 2) >= 2f ? -1 : 1, false);
                                GiantClip("ergon2_g_giantcrack01_18", e - 200f, p, 1.4f, 1, false);
                                GiantClip("ergon2_g_giantcrack01_06", e - 200f, p, 1.4f, 1, false);
                            }

                            break;
                        case ErgonGiantObj.ExpGen:
                            if ((int)sim.ErgonObjP(i, 0) == 0)
                            {
                                GiantClip("ergon2_g_magatamafog_00", ms, p, 1f, 1, false); // Create_CS ON SET MagatamaFog_00 (1370) at the generator
                            }

                            break;
                    }
                }

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (sim.ErgonObjKind(i) == ErgonGiantObj.Scratch)
                    {
                        GiantScratch(sim, i, sim.ErgonObjMs(i) + ex - 1f);
                    }
                }

                GiantContactCues(sim, ex);
                // FLASH (COVER): moon / sunobject End 2200 500 / 200 / 300; production End f8 (E21 + 800) 400 / 200 / 400
                GiantFlash(t, 2200f, 500f, 200f, 300f);
                GiantFlash(t, 89580f + 800f, 400f, 200f, 400f);
            }

            // giantscratch Left (A1 (0, 0) / A2 (0, -100) / A3 (0, 100)), Top (B1 200 / B2 300 / B3 100 / B4 400 along x), Right (rotate/B1 (0, 50) /
            //  B2 (0, 120) / B3 (0, -20) / B4 (0, 190)); COVER 100, MY DIRECTION; from Basic CHECK TIME EX 1 + time
            void GiantScratch(RaidSimulation sim, int i, float ms)
            {
                if (ms < 0f)
                {
                    return;
                }

                float x = sim.ErgonObjX(i), y = sim.ErgonObjY(i);
                int dir = sim.ErgonObjDir(i), v = (int)sim.ErgonObjP(i, 0);

                if (v == 0)
                {
                    DrawErgonScratch("a1", ms, x, y, dir);
                    DrawErgonScratch("a2", ms, x, y - 100f, dir);
                    DrawErgonScratch("a3", ms, x, y + 100f, dir);
                }
                else if (v == 1)
                {
                    DrawErgonScratch("b1", ms, x + 200f * dir, y, dir);
                    DrawErgonScratch("b2", ms, x + 300f * dir, y, dir);
                    DrawErgonScratch("b3", ms, x + 100f * dir, y, dir);
                    DrawErgonScratch("b4", ms, x + 400f * dir, y, dir);
                }
                else
                {
                    GiantClip("ergon2_g_scratch_rb1", ms, ErScreen(x, y + 50f), 1f, dir, false);
                    GiantClip("ergon2_g_scratch_rb2", ms, ErScreen(x, y + 120f), 1f, dir, false);
                    GiantClip("ergon2_g_scratch_rb3", ms, ErScreen(x, y - 20f), 1f, dir, false);
                    GiantClip("ergon2_g_scratch_rb4", ms, ErScreen(x, y + 190f), 1f, dir, false);
                }
            }

            // screen_attack: pass 0 = the loops (COVER 2) + moon cracks (3), pass 1 = sun cracks (8) + the Start / End motions (object level)
            //  Start: (Player)Moon/SunStart ROTATE angle - 90, f3 1000 -> Loop. Loop: mode 1 MoonScreenLoop_01, mode 0 MoonScreenCrackLoop_00
            //  (ROTATE angle). LoopCrack: LOOP (MoonScreenLoop_01) + crack object; mode 1 after the 100 ms move DELETE LOOP + CRACKLOOP. End:
            //  Moon/SunEnd (ROTATE angle - 90), f2 1000 DESTROY (its crack is destroyed). Crack object (109123098): Moon/SunCrackStart_00 0 .. 800,
            //  then Moon/SunCrackChange_00 (3000), ROTATE angle - 90; created by Player*Start ON SET and by every LoopCrack.
            void GiantScreen(RaidSimulation sim, int i, bool sun, int pass)
            {
                int st = sim.ErgonObjField(i, ErgonObjRules.Cur), dir = sim.ErgonObjDir(i), mode = (int)sim.ErgonObjP(i, 2);
                float a = sim.ErgonObjP(i, 1), ms = sim.ErgonObjMs(i) + A.PresentationExtrapolation() * 1000f;
                float e = st == ErgonGiantObj.ScrStart ? ms : GiantStateMs(sim, i);
                var p = ErScreen(sim.ErgonObjX(i), sim.ErgonObjY(i));
                string sky = sun ? "sun" : "moon";

                if (st == ErgonGiantObj.ScrEnd)
                {
                    if (pass == 1 && e < 1000f)
                    {
                        GiantClip("ergon2_g_screen_" + sky + "end", e, p, 1f, dir, false, a - 90f);
                    }

                    return;
                }

                bool crackPass = sun ? pass == 1 : pass == 0;

                if (crackPass)
                {
                    if (mode == 0)
                    {
                        GiantCrack(sky, ms, p, dir, a);
                    }

                    if (st == ErgonGiantObj.ScrCrack)
                    {
                        GiantCrack(sky, e, p, dir, a);
                    }
                }

                if (st == ErgonGiantObj.ScrStart)
                {
                    if (pass == 1)
                    {
                        GiantClip("ergon2_g_screen_" + (mode == 0 ? "player" : "") + sky + "start", e, p, 1f, dir, false, a - 90f);
                    }

                    return;
                }

                if (pass != 0)
                {
                    return;
                }

                // The display tick may lead the confirmed Screen coordinates. Do not
                // switch to the opened band until both offsets have actually landed.
                bool crackLoop = st == ErgonGiantObj.ScrLoop ? mode == 0 :
                    mode == 1 && e >= 100f && ErgonGiantLayers.AtDestination(sim, i);
                float le = st == ErgonGiantObj.ScrCrack && crackLoop ? e - 100f : e;
                GiantClip(crackLoop ? "ergon2_g_" + sky + "screencrackloop_00" : "ergon2_g_" + sky + "screenloop_01", le, p, 1f, dir, !(sun && crackLoop), a);
            }

            void GiantCrack(string sky, float e, Vector2 p, int dir, float a)
            {
                if (e < 800f)
                {
                    GiantClip("ergon2_g_" + sky + "crackstart_00", e, p, 1f, dir, false, a - 90f);
                }
                else
                {
                    GiantClip("ergon2_g_" + sky + "crackchange_00", e - 800f, p, 1f, dir, false, a - 90f);
                }
            }

            // ---------------- warnings ----------------
            // gianttargetwarning Trace: CIRCLE SIZE 1000 x stop / warn TIME stop NO GAUGE Borderline_Red + CIRCLE SIZE 1000 TIME warn FOA_RED
            //  (no POST TIME), FOLLOWING the object; SIZE = diameter (PROJECT RULE, reference video 22:58.567 frame 82714, GIANT-VIDEO.md)
            void GiantWarning(RaidSimulation sim, int i, int k, Vector2 at, float age)
            {
                int state = sim.ErgonObjField(i, ErgonObjRules.Cur);
                if (k == ErgonGiantObj.Mist && state == 2)
                {
                    // Mark the actual radius in the same final 2100 ms as the smoke sign.
                    const float signMs = 2100f;
                    float t = GiantStateMs(sim, i) - (RaidSimulation.GiantMistReadyMs - signMs);
                    if (t >= 0f)
                        A.DrawSimpleWarningCircle(at, 2f * RaidSimulation.GiantMistRadius, t * .001f, signMs * .001f, 0f, 0, true);
                    return;
                }
                if (k != ErgonGiantObj.Fall) return;
                float warn = sim.ErgonObjP(i, 0) / 1000f, stop = sim.ErgonObjP(i, 1) / 1000f;
                const float diameter = 2f * RaidSimulation.GiantFallRadius;
                const float wait = RaidSimulation.GiantFallImpactMs * .001f;
                if (state == 0)
                    A.DrawSimpleWarningCircle(at, diameter * stop / Mathf.Max(.001f, warn), age, stop, 0f, 0, true);
                // The falling body appears when tracking ends. The hit comes 200 ms later.
                float clock = state == 0 ? age : warn + GiantStateMs(sim, i) * .001f;
                if (clock <= warn + wait + .08f)
                    A.DrawSimpleWarningCircleAlpha(at, diameter, clock, warn + wait, .08f, 0, .55f, .60f);
            }

            // ---------------- camera (CAMZOOM-SPEC.md; GIANT-VIDEO.md zoom table) ----------------
            //  giantcamera2 109119151 (moon / sunobject End ON SET; TELEPORT (TARGET x 762, map_y_0 - 200)): ZoomIn ZOOM 1 / 1000 after the
            //  start_time 500, CHECK TIME EX 500 ZOOM 1.7 / 1000; giantergon Basic f0 (2900) -> ZoomOut ZOOM 0.7 / 1000, 3500 DESTROY, restore
            //  1000. PROJECT RULE (reference video t=16:35.950 frame 59757 x1.7, t=16:40.150 frame 60009 x0.7, t=16:41.550 frame 60093 back to
            //  x1.0): 500 .. 1000 the camera moves to the object at x1, 1000 .. 2000 x1 -> x1.7, 2900 .. 3900 -> x0.7, 6400 .. 7400 back.
            //  giantcamera 109119099 (production End, POS (0, -400) of (mapCenterX, mapCenterY)): ZOOM 1.2 / 1100, 1600 DESTROY, restore 500
            //  (E21 T6 1800 would destroy it later). PROJECT RULE (reference video t=23:50.000 frame 85860 ~x1.14 at E21 + 4.8 s is inside a
            //  cross-fade: the window is 미확인 in the footage) -- the data times.
            bool GiantCamera(RaidSimulation sim, out Vector2 focus, out float weight, out float zoom)
            {
                focus = Vector2.zero;
                weight = 0f;
                zoom = 1f;
                float ex = A.PresentationExtrapolation() * 1000f;
                float t;

                if (!sim.ErgonGiant)
                {
                    int act = sim.ErgonAction;

                    if (act != ErgonP2Rules.ActE30 && act != ErgonP2Rules.ActE31)
                    {
                        return false;
                    }

                    t = 91380f + sim.ErgonActionSeconds * 1000f + ex;
                }
                else
                {
                    t = sim.ErgonGiantMs + ex;
                }

                if (t >= 89580f)
                {
                    focus = new Vector2(GiantCx, GiantCy - 400f);
                    zoom = 1.2f;
                    weight = t < 90680f ? (t - 89580f) / 1100f : t < 91180f ? 1f : 1f - (t - 91180f) / 500f;
                    weight = Mathf.Clamp01(weight);
                    return weight > 0f;
                }

                if (!sim.ErgonGiant || t < 500f || t >= 7400f)
                {
                    return false;
                }

                focus = new Vector2(762f, ErgonP2Rules.MapY[0] - 200f);
                weight = 1f;

                if (t < 1000f)
                {
                    weight = (t - 500f) / 500f;
                }
                else if (t < 2000f)
                {
                    zoom = Mathf.Lerp(1f, 1.7f, (t - 1000f) / 1000f);
                }
                else if (t < 2900f)
                {
                    zoom = 1.7f;
                }
                else if (t < 3900f)
                {
                    zoom = Mathf.Lerp(1.7f, .7f, (t - 2900f) / 1000f);
                }
                else
                {
                    zoom = .7f;

                    if (t >= 6400f)
                    {
                        weight = 1f - (t - 6400f) / 1000f;
                    }
                }

                return weight > 0f;
            }

            // ---------------- sounds ----------------
            // index = ErgonGiantObj.Snd* (RaidSimulation.ErgonGiant.cs); null = the slot is not used. Tags of Resources/Ergon/sound_cues.json.
            static readonly string[] GiantSoundTags =
            {
                "ERGON_2ND_GIANT_START_ST_01", "ERGON_2ND_VO_SKILL_01_1", "ERGON_2ND_VO_SKILL_01_2", "ERGON_2ND_VO_SKILL_01_3", null,
                "ERGON_2ND_VO_SKILL_03_1", "ERGON_2ND_VO_SKILL_03_2", "ERGON_2ND_VO_SKILL_03_3", "ERGON_2ND_WOLF_JUMP", "ERGON_2ND_WOLF_LAND_S",
                "ERGON_2ND_GIANT_MOON_SPHERE_ST", "ERGON_2ND_GIANT_SUN_SPHERE_ST", "ERGON_2ND_GIANT_START_ST_02", "ERGON_2ND_GIANT_START_ST_03",
                "ERGON_2ND_GIANT_LOOP_ST", "ERGON_2ND_VO_SKILL_07_3", "ERGON_2ND_VO_SKILL_21_1", "ERGON_2ND_VO_SKILL_21_2", "ERGON_2ND_VO_SKILL_08_3",
                "ERGON_2ND_VO_SKILL_20_5", "ERGON_2ND_VO_SKILL_20_3", "ERGON_2ND_VO_SKILL_20_7", "ERGON_2ND_VO_SKILL_20_2", "R_ERGON_2ND_CLAW_L_ST",
                "R_ERGON_2ND_GIANT_MOON_SLASH", "R_ERGON_2ND_GIANT_SUN_SLASH", "R_ERGON_2ND_GIANT_SLASH_CRACK", "R_ERGON_2ND_GIANT_SLASH_EXP",
                "ERGON_2ND_GIANT_GROUND_IMPACT_ST", "R_ERGON_2ND_GIANT_EXP", "R_ERGON_2ND_GIANT_LINE_APPEAR", "R_ERGON_2ND_GIANT_LINE_DISAPPEAR",
                "R_ERGON_2ND_GIANT_SPHERE_LOOP_START", "R_ERGON_2ND_GIANT_SPHERE_LOOP", "R_ERGON_2ND_GIANT_SPHERE_EXP", "ERGON_2ND_OBJECT_APPEAR",
                "ERGON_2ND_OBJECT_DISAPPEAR", "ERGON_2ND_GIANT_END_ST", "ERGON_2ND_VO_SKILL_04_1", "ERGON_2ND_VO_SKILL_04_2", "ERGON_2ND_VO_SKILL_02_1",
                "ERGON_2ND_VO_SKILL_02_2", "ERGON_2ND_VO_SKILL_02_3",
            };

            void GiantSound(CombatEvent ev)
            {
                int v = (int)ev.Value;
                string tag = v >= 0 && v < GiantSoundTags.Length ? GiantSoundTags[v] : null;

                if (tag == null)
                {
                    return;
                }

                // VO / [IS GLOBAL] cues at full level; the many small objects (lines / spheres / mists) quieter (PROJECT RULE: volumes)
                bool small = v >= ErgonGiantObj.SndMistExp && v <= ErgonGiantObj.SndSphereExp;
                ErPlay(tag, small ? .35f : .6f);
            }

            // moon / sunobject End 2200: [SET BGM] M_ERGON_HERMIT_2PHASE_EFFECT_FADE AMB_POLLUTED_HERMITAGE_FOREST_02 (ErgonMusic: the track);
            //  E21 [SET BGM] M_ERGON_HERMIT_2PHASE AMB_POLLUTED_HERMITAGE_FOREST_02 keeps the ambience for the rest of phase 2.
            //  PROJECT RULE: a client that joins after the giant hears no ambience until the next giant (the sim keeps no flag for it).
            AudioSource giantAmbSrc;
            bool giantAmbOn;

            AudioClip GiantAmbienceClip()
            {
                if (A.audioManager == null) return null;
                LoadCues();
                if (!erTags.TryGetValue("AMB_POLLUTED_HERMITAGE_FOREST_02", out var tag)
                    || tag.files == null || tag.files.Length == 0) return null;
                return A.audioManager.LoadSound(tag.files[0]);
            }

            // PROJECT RULE: populate the existing audio cache during loading. The
            // GiantSoundTick gate alone owns the source and the actual playback clock.
            internal void PrepareGiantAmbience()
            {
                long start = FrameCosts ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                var clip = GiantAmbienceClip();
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                if (FrameCosts)
                {
                    double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    Debug.Log(System.FormattableString.Invariant($"[GIANT_CACHE] present={clip != null} prepareMs={ms:F2}"));
                }
            }

            void GiantSoundTick(RaidSimulation sim)
            {
                bool want = sim.ErgonPhase2 && sim.Mode == EncounterMode.Fighting && (giantAmbOn || sim.ErgonGiant && sim.ErgonGiantMs >= 2200);

                if (want == giantAmbOn && (giantAmbSrc == null || giantAmbSrc.isPlaying == want))
                {
                    return;
                }

                giantAmbOn = want;

                if (!want)
                {
                    if (giantAmbSrc != null)
                    {
                        giantAmbSrc.Stop();
                    }

                    return;
                }

                if (giantAmbSrc == null)
                {
                    if (A.audioManager == null)
                    {
                        return;
                    }

                    giantAmbSrc = A.audioManager.CreateSource();
                    giantAmbSrc.playOnAwake = false;
                    giantAmbSrc.loop = true;
                    giantAmbSrc.volume = MapAmbienceVolume;
                }

                var clip = GiantAmbienceClip();

                if (clip != null)
                {
                    giantAmbSrc.clip = clip;
                    giantAmbSrc.Play();
                    Debug.Log("[ERGON_GIANT_AMB] start tick=" + sim.TickIndex);
                }
            }
        }
    }
}
