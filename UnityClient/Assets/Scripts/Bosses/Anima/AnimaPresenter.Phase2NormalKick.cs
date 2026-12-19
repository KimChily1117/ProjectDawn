using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-01 hit-sync round 2: Anima phase 2 low groups -- Cube_Normal (attack 7 / etc 6) and Cube_Kick (attack 15): the ORIGINAL bodies (cubes, lines, booms, floors,
    //  boss body ANIs, casting cubes, flashes) drawn from the server objects of RaidSimulation.Anima2LowB.cs, on the v214 helpers of
    //  RaidDemoApp.Anima2Low.cs. Hooks (called from RaidDemoApp.Anima2Low.cs): the floor pass, the cover pass, the boss-attached effects of the
    //  clock code, the boss body clip of the clock code and its [SUB ANI], and (new) the COVER pass after the NORMAL flash.
    //  Research/hit-sync-20261201/ANIMA2-NORMAL-KICK-CLIENT.md. Clips: Tools/ImportAnimaNeutralizeArt.py
    //  / a2l_r_change (attack_0 Basic/AnimaCube02_00, AnimaCubeStart02_03, Change/02Cube_Change_00), a2_cube_loop (attack_0
    //  Basic/EnergeCube02_Loop_00), a2_anti_boom / a2_anti_bottom (attack_0 Boom/EnergeCube02Boom_00 / _Bottom_00), a2l_tp_start / a2l_tp_end,
    //  a2l_ck_front / a2l_ck_back, a2l_cc_* (castingcube), s7_start_* / s7_loop_* / s7_end_* (ScreenAttack 109129109 Start_00 / Loop_00 / End_00 +
    //  their [SUB ANI] lists), s7_g_* (ScreenGuided 109129110).
    // Timing: every clip runs on the object's State / StateStartTick / SpawnTick / move record (SlashReadyTick, NextActionTick) or on the boss
    //  clock's age, at the display tick (PresentationVisualTick) -- the same ticks the server's hit uses. No private client clock.
    // Layers: BOTTOM parts in the floor pass, NORMAL objects after the actors (v214: no per-object depth sort), COVER objects (the golden lines
    //  [layer] [cover] level -1, ScreenKick_Front COVER level 0, ScreenGuided [cover] level 100 / its loops 101 / its chain) after the NORMAL flash.
    // Readings (not engine-confirmed; listed in the notes): the golden lines' layers are placed with IMAGE RATE about the animation origin
    //  (Tools/AlsCompose.py rule; every line ANI has [OPERATION] 1 = rate, then IMAGE ROTATE about the origin) -- with it the purple half glow
    //  (base_boxglow RATE 10 x -2 / 5 x -2) and the strike flash (RATE 10 x -16) lie on the side the server strikes (o:angle side); the other
    //  clips keep the v214 drawing (AnimaClip). [SUB ANI] order = its third value (negative behind the base ANI, positive in front).
    //  SET ROTATE BY RADIAN o:angle = the whole object turned counter-clockwise (positive = up the screen), mirrored for a left-facing object
    //  (the same geometry as the server's strike rect). [ROTATION] 0 getDir() x 360 of the mini cubes = linear over the hop.
    //  ADD CHAIN LINE ANI as v62 (RaidDemoApp.AnimaScreen.cs): from the cube to its seat player's foot point, x scale = length / 500.
    // Not drawn: SCREEN EFFECT HSBC / INOUT RADIAL BLUR (no engine shader, as v214), SHADER DISTORT layers (the lines' *_back_* [SUB ANI]s),
    //  sounds, SET CUSTOM ROTATE of the cubeboom (argument 0), OBJECT SCALE o:scale 0 -1 0 1 of boom 109129113 (meaning unread; its animation
    //  objects carry SCALE PERCENT o:scale x 100, which is drawn), the bigcube's unused Parrying_success / End.act.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
          // ---------------- keys of this file's animation objects (own range: never an A2ObjKey / A2ClockKey value) ----------------
            static long A2nKey(
                NabelObjective o,
                int chan,
                int idx) => -(1L << 56) - ((((long)o.Id * 64 + chan) * 4096 + (o.StateStartTick & 4095)) * 256 + idx);

            static long A2nEventKey(int id, int chan) => -(1L << 60) - ((long)id * 16 + chan);

            // ---------------- the golden lines' [MOTION] stacks: [SUB ANI] order ascending, the BASE ANI at 0 ----------------
            static string[] A2nStack(string p, int back, int front)
            {
                var r = new string[back + 1 + front];
                int n = 0;

                for (int i = back - 1; i >= 0; i--)
                {
                    r[n++] = p + "back_" + i.ToString("00");
                }

                for (int i = 0; i <= front; i++)
                {
                    r[n++] = p + i.ToString("00");
                }

                return r;
            }

            static string[] A2nPre(string p, params string[] s)
            {
                var r = new string[s.Length];

                for (int i = 0; i < s.Length; i++)
                {
                    r[i] = p + s[i];
                }

                return r;
            }
            // ScreenAttack 109129109 custom_00 Start_00 (+ Start_Back_08..00 -9..-1, Start_01..45), custom_01 Loop_00 (+ Loop_Back_08..00, Loop_01..36),
            //  custom_02 End_00 (+ End_Back_08..00, End_01..90)
            static readonly string[][] A2nNormalLine =
            {
                A2nStack("s7_start_", 9, 45),
                A2nStack("s7_loop_", 9, 36),
                A2nStack("s7_end_", 9, 90)
            };
            // attack_4 screenattack 109128890 custom_00 Start_09_01 (30 SUB ANI, -8..22), custom_01 Loop_05_03 (25, -5..20), custom_02 End_00_01 (59, -5..54)
            static readonly string[][] A2nKickLine ={
   A2nPre(
       "a2n_k_",
       "start_back_04_01",
       "start_back_03_01",
       "start_back_02_01",
       "start_back_01_01",
       "start_back_00_01",
       "start_05_01",
       "start_06_01",
       "start_08_01",
       "start_09_01",
       "start_11_01",
       "start_14_01",
       "start_15_01",
       "start_17_01",
       "start_18_01",
       "start_20_01",
       "start_23_01",
       "start_24_01",
       "start_26_01",
       "start_27_01",
       "start_29_01",
       "start_32_01",
       "start_33_01",
       "start_35_01",
       "start_36_01",
       "start_38_01",
       "start_41_01",
       "start_42_01",
       "start_44_01",
       "start_45_01",
       "start_47_01",
       "start_48_01"),
   A2nPre(
       "a2n_k_",
       "loop_back_04_02",
       "loop_back_03_02",
       "loop_back_02_02",
       "loop_back_01_02",
       "loop_back_00_02",
       "loop_05_03",
       "loop_06_03",
       "loop_08_03",
       "loop_09_03",
       "loop_14_03",
       "loop_15_03",
       "loop_17_03",
       "loop_18_03",
       "loop_23_03",
       "loop_24_03",
       "loop_26_03",
       "loop_27_03",
       "loop_32_03",
       "loop_33_03",
       "loop_35_03",
       "loop_36_03",
       "loop_41_03",
       "loop_42_03",
       "loop_44_03",
       "loop_45_03",
       "loop_48_03"),
   A2nPre(
       "a2n_k_",
       "end_back_04_01",
       "end_back_03_01",
       "end_back_02_01",
       "end_back_01_01",
       "end_back_00_01",
       "end_00_01",
       "end_01_01",
       "end_02_01",
       "end_03_01",
       "end_04_01",
       "end_05_01",
       "end_06_01",
       "end_07_01",
       "end_08_01",
       "end_09_01",
       "end_10_01",
       "end_11_01",
       "end_12_01",
       "end_13_01",
       "end_14_01",
       "end_15_01",
       "end_16_01",
       "end_17_01",
       "end_18_01",
       "end_19_01",
       "end_20_01",
       "end_21_01",
       "end_22_01",
       "end_23_01",
       "end_24_01",
       "end_25_01",
       "end_26_01",
       "end_27_01",
       "end_28_01",
       "end_29_01",
       "end_30_01",
       "end_31_01",
       "end_32_01",
       "end_33_01",
       "end_34_01",
       "end_35_01",
       "end_36_01",
       "end_37_01",
       "end_38_01",
       "end_39_01",
       "end_40_01",
       "end_41_01",
       "end_42_01",
       "end_43_01",
       "end_44_01",
       "end_45_01",
       "end_46_01",
       "end_47_01",
       "end_48_01",
       "end_49_01",
       "end_50_01",
       "end_51_01",
       "end_52_01",
       "end_53_01",
       "end_54_01")};
            // the drawable layers of a stack, resolved once (a layer whose every frame is SHADER DISTORT / empty draws nothing: left out)
            readonly Dictionary<string[], AnimaSlashLayer[]> a2nStacks = new Dictionary<string[], AnimaSlashLayer[]>();

            AnimaSlashLayer[] A2nLayers(string[] ids)
            {
                AnimaSlashLayer[] r;

                if (a2nStacks.TryGetValue(ids, out r))
                {
                    return r;
                }

                A.LoadAnimaMechanicArt();
                var list = new List<AnimaSlashLayer>();

                for (int i = 0; i < ids.Length; i++)
                {
                    AnimaSlashStage s;

                    if (!A.animaSourceClips.TryGetValue(ids[i], out s) || s.layers == null)
                    {
                        continue;
                    }

                    foreach (var l in s.layers)
                    {
                        if (l.frames == null)
                        {
                            continue;
                        }

                        bool any = false;

                        for (int k = 0; k < l.frames.Length; k++)
                        {
                            if (!l.frames[k].skip && l.frames[k].image >= 0)
                            {
                                any = true;
                                break;
                            }
                        }

                        if (any)
                        {
                            list.Add(l);
                        }
                    }
                }

                r = list.ToArray();

                if (r.Length > 0)
                {
                    a2nStacks[ids] = r;
                }

                return r;
            }

            // one source layer with IMAGE RATE about the animation origin: the frame's image rect (IMAGE POS + its trim offset) x RATE, then IMAGE ROTATE
            //  about the origin ([OPERATION] 1). Frame pick / interpolation / tint / blend are DrawAnimaSlashLayer's (RaidDemoApp.AnimaOriginalSlash.cs).
            void A2nLayerOrigin(AnimaSlashLayer layer, float seconds, Vector2 point)
            {
                if (Event.current.type != EventType.Repaint || layer.frames == null || layer.frames.Length == 0)
                {
                    return;
                }

                float ms = Mathf.Max(0, seconds) * 1000f;

                if (layer.parentCycleMs > 0)
                {
                    ms %= layer.parentCycleMs;
                }

                if (ms < layer.delayMs)
                {
                    return;
                }

                ms -= layer.delayMs;

                if (layer.loop && layer.durationMs > 0)
                {
                    ms %= layer.durationMs;
                }

                int index = 0;

                for (int i = 1; i < layer.frames.Length && layer.frames[i].startMs <= ms + .01f; i++)
                {
                    index = i;
                }

                var f = layer.frames[index];

                if (f.skip || f.image < 0 || !A.fx.TryGetValue(string.IsNullOrEmpty(f.effect) ? layer.effect : f.effect, out var effect))
                {
                    return;
                }

                var sheet = A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);

                if (sheet.Texture == null)
                {
                    return;
                }

                if (!sheet.ByFrame.TryGetValue(f.image, out var row))
                {
                    return;
                }

                var tint = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);
                float sx = f.scaleX, sy = f.scaleY, x = f.x, y = f.y, rotation = f.rotation;

                if (f.interpolate && (index + 1 < layer.frames.Length || layer.loop))
                {
                    var next = layer.frames[(index + 1) % layer.frames.Length];
                    float t = Mathf.Clamp01((ms - f.startMs) / Mathf.Max(1, f.durationMs));
                    tint = Color.Lerp(tint, new Color(next.r / 255f, next.g / 255f, next.b / 255f, next.a / 255f), t);
                    sx = Mathf.Lerp(sx, next.scaleX, t);
                    sy = Mathf.Lerp(sy, next.scaleY, t);
                    x = Mathf.Lerp(x, next.x, t);
                    y = Mathf.Lerp(y, next.y, t);
                    rotation = Mathf.Lerp(rotation, next.rotation, t);
                }

                tint *= A.animaClipTint;

                if (tint.a <= 0)
                {
                    return;
                }

                var r = sheet.Rows;
                var rect = new Rect(point.x + (x + r[row + 5]) * sx, point.y + (y + r[row + 6]) * sy, r[row + 3] * sx, r[row + 4] * sy);
                var uv = new Rect(
                    r[row + 1] / (float)sheet.Width,
                    1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                    r[row + 3] / (float)sheet.Width,
                    r[row + 4] / (float)sheet.Height);

                if (rect.width < 0)
                {
                    rect.x += rect.width;
                    rect.width = -rect.width;
                    uv.x += uv.width;
                    uv.width = -uv.width;
                }

                if (rect.height < 0)
                {
                    rect.y += rect.height;
                    rect.height = -rect.height;
                    uv.y += uv.height;
                    uv.height = -uv.height;
                }

                if (f.flipX)
                {
                    uv.x += uv.width;
                    uv.width = -uv.width;
                }

                if (f.flipY)
                {
                    uv.y += uv.height;
                    uv.height = -uv.height;
                }

                if (rect.width <= 0 || rect.height <= 0)
                {
                    return;
                }

                var savedMatrix = GUI.matrix;

                if (Mathf.Abs(rotation) > .00001f)
                {
                    RotateLocal(-ProjectDawn.Network.AnimaSourceVisualRules.RotationDegrees(rotation), point);
                }

                if (f.colorize || f.monochrome)
                {
                    if (A.animaColorize == null)
                    {
                        var shader = Resources.Load<Shader>("AnimaOriginalMechanics/Colorize");

                        if (shader != null)
                        {
                            A.animaColorize = new Material(shader);
                        }
                    }

                    if (A.animaColorize != null)
                    {
                        A.animaColorize.SetVector("_Hsl", new Vector4(f.hue / 360f, f.saturation / 100f, f.lightness / 100f, 0));
                        A.animaColorize.SetVector(
                            "_Mono",
                            new Vector4(f.monoR / 255f, f.monoG / 255f, f.monoB / 255f, f.monochrome ? 1 : 0));
                        A.animaColorize.SetFloat("_Additive", f.additive ? 1 : 0);
                        WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, A.animaColorize);
                    }
                }
                else if (f.additive)
                {
                    if (A.museAlphaAdditive == null)
                    {
                        var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                        if (shader != null)
                        {
                            A.museAlphaAdditive = new Material(shader);
                        }
                    }

                    if (A.museAlphaAdditive != null)
                    {
                        WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, A.museAlphaAdditive);
                    }
                }
                else
                {
                    GUI.color = tint;
                    WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
                    GUI.color = Color.white;
                }

                GUI.matrix = savedMatrix;
            }

            // a golden line: State 1 Start / 2 Loop / 3 End, the whole [MOTION] stack turned by o:angle (Variant) about the object's point, in map px
            void A2nLine(string[][] stacks, NabelObjective l, Vector2 world)
            {
                if (l.State < 1 || l.State > 3)
                {
                    return;
                }

                var layers = A2nLayers(stacks[l.State - 1]);

                if (layers.Length == 0)
                {
                    return;
                }

                float t = A.PnsAge(l);
                var at = A.ScreenAt(world, l.StartHeight);
                var saved = A.MapSpace(at);

                if (l.Direction < 0)
                {
                    GUI.matrix = GUI.matrix * Matrix4x4.TRS(
                        at,
                        Quaternion.identity,
                        Vector3.one) * Matrix4x4.Scale(new Vector3(-1, 1, 1)) * Matrix4x4.TRS(
                        -(Vector3)at,
                        Quaternion.identity,
                        Vector3.one);
                }

                if (l.Variant != 0)
                {
                    RotateLocal(-l.Variant, at);
                }

                for (int i = 0; i < layers.Length; i++)
                {
                    A2nLayerOrigin(layers[i], t, at);
                }

                GUI.matrix = saved;
            }

            // ScreenAttack type 1 [FOLLOWING TARGET]: on its player (the shown position) until it is fixed (ArcHeight 1) -- the server's line is at that player
            Vector2 A2nLineWorld(NabelObjective l)
            {
                Vector2 w = l.Position;

                if (l.ArcHeight == 0 && l.OwnerId >= 0)
                {
                    Vector2 shown;

                    if (A.displayPositions.TryGetValue(l.OwnerId, out shown))
                    {
                        w = shown;
                    }
                }

                return w;
            }

            // the position an object's move record gives at a sim tick (server A2ObjMoveStep: ACCEL 2u - u^2 / UNIFORM, map px truncated)
            static Vector2 A2nMoveAt(NabelObjective o, float tick)
            {
                if ((o.Progress & 1) == 0 || o.NextActionTick <= 0)
                {
                    return o.Position;
                }

                float len = o.NextActionTick * .06f,
                    u = Mathf.Clamp01((tick - o.SlashReadyTick) / len),
                    c = (o.Progress & 2) != 0
                    ? 2 * u - u * u
                    : u;
                var from = RaidSimulation.Anima2Px(o.Anchor);
                var to = RaidSimulation.Anima2Px(o.Destination);
                return RaidSimulation.AnimaFindPixelToWorld(
                    from.x + (float)Math.Truncate((to.x - from.x) * c),
                    from.y + (float)Math.Truncate((to.y - from.y) * c));
            }
            // ---------------- clock-driven boss effects ----------------
            static readonly A2Cast[] A2nCasts ={
   new A2Cast
   {
       Code=107,
       Ms=120,
       Ct=120,
       X=20,
       Z=118
   },    // Cube_Normal_0 f1: castingcube POS 20 0 118, ARG getCurrentBaseAniFrameDelay(2,2) = 120
   new A2Cast{Code=107,Ms=2980,Ct=3750,X=55,Z=118},  // Cube_Normal_0 f27: POS 55 0 118, ARG (28,52) = 3750
   new A2Cast{Code=156,Ms=1390,Ct=3000,X=0,Z=50},    // Cube_Normal_1 f14: POS TARGET 0 TARGET 0 TARGET 50, ARG 3000
   new A2Cast{Code=115,Ms=4250,Ct=2500,X=30,Z=70},   // Cube_Kick_0 f37: POS 30 0 70, ARG (38,39) - 500 = 2500
  };

            void A2NormalKickBoss(AttackZone clock, int code, float age, float z, int face, int st, Vector2 boss)
            {
                if (code != 107 && code != 156 && code != 115)
                {
                    return;
                }

                for (int i = 0; i < A2nCasts.Length; i++)
                {
                    var c = A2nCasts[i];

                    if (c.Code == code && A2Due(age, c.Ms, .6f + c.Ct / 1000f + .72f))
                    {
                        A2Casting(A2ClockKey(st, code, 8 + i * 8), boss, face, c.X, z + c.Z, st + c.Ms * .06f, c.Ct);
                    }
                }

                if (code == 156)
                {
                    if (A2Artifact)
                    {
                        // Cube_Normal_0 f58 (7630 = this action's start; T10 runs before T11's SET CUSTOM ACTION 6): Teleport/Start/Start_00_01 POS TARGET 5 TARGET 1 TARGET 85,
                        //  MY DIRECTION (the boss is still at its corner until f1); f1 (400): TELEPORT MAP 760 390 0 + Teleport/End/End_14_01 POS TARGET 5 TARGET 0 TARGET 85
                        if (age < .4f)
                        {
                            A2Add(A2ClockKey(st, code, 1), "a2l_tp_start", A2Off(boss, 5 * face, 0), z + 85, st, face, 2);
                        }

                        if (A2Due(age, 400, A.PnsLen("a2l_tp_end")))
                        {
                            A2Add(A2ClockKey(st, code, 2), "a2l_tp_end", A2Off(boss, 5 * face, 0), z + 85, st + 24, face, 2);
                        }
                    }

                    if (A2Due(age, 5070, 2f))
                    { // f16: ScreenKick_Front_00 (COVER level 0, TARGET 0 0 50, 70 %, BATCH RELATIVE DELAY 0.8, ROTATE 120) / _Back_00 (NORMAL level -1, 70 %, 0.8)
                        A2Add(A2ClockKey(st, code, 3), "a2l_ck_front", boss, z + 50, st + 304.2f, face, 4, .7f, 120, 1f / .8f);
                        A2Add(A2ClockKey(st, code, 4), "a2l_ck_back", boss, z + 50, st + 304.2f, face, 1, .7f, 0, 1f / .8f);
                    }

                    if (age >= 5.07f && age < 5.47f)
                    {
                        A2Shake(A2ClockKey(st, code, 5), 9, 100);
                        A2Shake(A2ClockKey(st, code, 6), 15, 400);
                    } // f16 ME SHAKING 9 100; every player SHAKING 15 400
                }
                else if (code == 115)
                {
                    if (A2Artifact)
                    { // f7 (700): Teleport/Start/Start_00_01 POS TARGET 5 0 85; f10 (1200): TELEPORT MAP 760 390 0 + End_14_01 POS TARGET 5 0 85 (at the new place)
                        if (A2Due(age, 700, .5f))
                        {
                            A2Add(A2ClockKey(st, code, 1), "a2l_tp_start", A2Off(boss, 5 * face, 0), z + 85, st + 42, face, 2);
                        }

                        if (A2Due(age, 1200, A.PnsLen("a2l_tp_end")))
                        {
                            A2Add(A2ClockKey(st, code, 2), "a2l_tp_end", A2Off(boss, 5 * face, 0), z + 85, st + 72, face, 2);
                        }
                    }

                    if (age >= 3.59f && age < 4.09f)
                    {
                        A2Shake(A2ClockKey(st, code, 5), 3, 500); // f30 SHAKE POWER 3 TIME 500
                    }

                    if (A2Due(age, 7400, 2f))
                    { // f40: ScreenKick_Front_00 / _Back_00 (the same tags as Cube_Normal_1 f16)
                        A2Add(A2ClockKey(st, code, 3), "a2l_ck_front", boss, z + 50, st + 444, face, 4, .7f, 120, 1f / .8f);
                        A2Add(A2ClockKey(st, code, 4), "a2l_ck_back", boss, z + 50, st + 444, face, 1, .7f, 0, 1f / .8f);
                    }

                    if (age >= 7.4f && age < 7.9f)
                    {
                        A2Shake(A2ClockKey(st, code, 6), 5, 500);
                        A2Shake(A2ClockKey(st, code, 7), 5, 150);
                    } // f40 SHAKING 5 500; every player SHAKING 5 150
                }
            }

            // Cube_Normal_0 Attack_3_0.ani (59 f, 7780 ms; f58 RGBA alpha 0), Cube_Normal_1 Attack_3_1.ani (21 f, 6260; f0 alpha 0), Cube_Kick_0 Attack_4_0.ani (43 f, 8500; f9 alpha 0)
            static string A2NormalKickBodyId(int code)
            {
                switch (code)
                {
                    case 107:
                        return "a2n_b_a3_0";
                    case 156:
                        return "a2n_b_a3_1";
                    case 115:
                        return "a2n_b_a4_0";
                }

                return null;
            }

            void A2NormalKickBodySub(int code, float age, Vector2 pos, float s, int face)
            {
            } // the three acts' [MOTION] has a BASE ANI only (no [SUB ANI], no .ani.als)
              // ---------------- floor pass: BOTTOM parts, and every animation object these objects leave behind ----------------
            void DrawAnima2NormalKickGround()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2NormalBoom:
                            { // cubeboom 109129080: custom_00 / custom_02 ON SET CHANGE LAYER BOTTOM
                                float t = A.PnsAge(o);
                                var floor = A.ScreenAt(o.Position, 0);

                                if (o.State == 1)
                                {
                                    A.PnsOnce(
                                        "a2n_f_start",
                                        t,
                                        floor,
                                        face,
                                        1);        // custom_00 BASE Boom_floor/Start/02BoomFloor_Start_00 (1200 ms; f17 1020 -> custom_01)
                                }
                                else if (o.State == 2)
                                {
                                    A.AnimaClip(
                                        "a2n_f_loop",
                                        t,
                                        floor,
                                        face,
                                        1);   // custom_01 BASE Boom_floor/Loop/02BoomFloor_Loop_00 (LOOP; EX 3600 -> custom_02)
                                }
                                else if (o.State == 3)
                                {
                                    A.PnsOnce(
                                        "a2n_f_boom_bottom",
                                        t,
                                        floor,
                                        face,
                                        1); // custom_02 BASE Boom/EnergeCube02Boom_Bottom_00 (3300 ms; f5 3240 DESTROY)
                                    A2Add(A2nKey(o, 1, 0), "a2n_f_boom", o.Position, 0, o.StateStartTick, face, 2);
                                } // ON SET: Boom/EnergeCube02Boom_00 POS TARGET 0 0 MAP 0, MY DIRECTION, FOLLOW PARENT SCALE
                                break;
                            }
                        case NabelObjectiveKind.Anima2NormalBigCube:
                            { // bigcube_parring 109129081 Loop (State 1): the animation objects of its repeating triggers
                                if (o.State != 1 || (o.Progress & 1) == 0 || o.NextActionTick <= 0)
                                {
                                    break;
                                }

                                int b = o.StateStartTick + 1;
                                float now = A.PresentationVisualTick, end = o.SlashReadyTick + o.NextActionTick * .06f; // the move's end runs [NEXT BEHAVIOR] 3 (End + DESTROY)
                                float rad = o.Hp * Mathf.Deg2Rad, tx = -10f * Mathf.Cos(rad), ty = 10f * Mathf.Sin(rad);

                                // T1 [CHECK TIME EX] 100 [IMMEDIATE] -> behavior 2 (000505): Floor/Trail_front_08_01 (NORMAL level 1), Trail_back_05_01 (NORMAL level -1),
                                //  Trail_bottom_00_01 (BOTTOM), each POS PARENT -10 cos(plusangle) PARENT 10 sin(plusangle) MAP 0, MY DIRECTION
                                for (int k = 0; k < 16; k++)
                                {
                                    float tick = b + 6 * k;

                                    if (tick > now || tick >= end)
                                    {
                                        break;
                                    }

                                    var w = A2Off(A2nMoveAt(o, tick), tx * face, ty);
                                    A2Add(A2nKey(o, 1, k), "a2n_c_tr_bottom", w, 0, tick, face, 0);
                                    A2Add(A2nKey(o, 2, k), "a2n_c_tr_back", w, 0, tick, face, 1);
                                    A2Add(A2nKey(o, 3, k), "a2n_c_tr_front", w, 0, tick, face, 2);
                                }

                                // T6 [CHECK TIME EX] 85 [REPEAT] 15 -> Loop/AnimaParryngCube02Dust_00 POS TARGET 0 TARGET 0 MAP 0, MY DIRECTION
                                for (int n = 1; n <= 15; n++)
                                {
                                    float tick = b + A2Ex(85 * n);

                                    if (tick > now || tick >= end)
                                    {
                                        break;
                                    }

                                    A2Add(A2nKey(o, 4, n), "a2n_c_dust", A2nMoveAt(o, tick), 0, tick, face, 2);
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2KickAnti:
                            { // attack_4 antimatter 109129111
                                if (o.State == 0)
                                {
                                    A2Add(
                                        A2nKey(o, 1, 0),
                                        "a2l_r_start_bottom",
                                        o.Position,
                                        0,
                                        o.SpawnTick,
                                        face,
                                        0);        // basic ON SET: attack_0 Basic/AnimaCubeStart02_03, LAYER BOTTOM, POS TARGET 0 0 MAP 0
                                }
                                else if (o.State == 1)
                                {
                                    A2Add(
                                        A2nKey(o, 2, 0),
                                        "a2l_r_change",
                                        o.Position,
                                        o.StartHeight,
                                        o.StateStartTick,
                                        face,
                                        0); // custom_00 ON SET: attack_0 Change/02Cube_Change_00, DRAW LAYER BOTTOM, POS TARGET 0 0 0
                                }
                                else if (o.State == 2)
                                {
                                    float sc = o.Hp > 0
                                        ? o.Hp
                                        : 1; // custom_01 ON SET: attack_0 Boom/EnergeCube02Boom_00 (POS TARGET 0 0 MAP 0) + _Bottom_00 (BOTTOM), SCALE PERCENT o:scale x 100; SHAKE 3 500
                                    A2Add(A2nKey(o, 3, 0), "a2_anti_bottom", o.Position, 0, o.StateStartTick, face, 0, sc);
                                    A2Add(A2nKey(o, 4, 0), "a2_anti_boom", o.Position, 0, o.StateStartTick, face, 2, sc);

                                    if (A.PnsAge(o) < .5f)
                                    {
                                        A2Shake(A2nKey(o, 5, 0), 3, 500);
                                    }
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2CubeBoom:
                            { // cubeboom/boom 109129113 (Cube_Kick and Cube_Attack): T1 / T2 on its first update (SpawnTick + 1) -> B3 / B4
                                float start = o.SpawnTick + 1, sc = o.Hp > 0 ? o.Hp : 1;
                                bool alpha = o.Variant == 1;
                                // B3: attack_0 Boom/EnergeCube02Boom_00 + _Bottom_00 (BOTTOM); B4 (o:alpha 1): Boom/Alpha_00_01_01 + Alpha_Bottom_00_01 (BOTTOM); POS TARGET 0 0 MAP 0, SCALE PERCENT o:scale x 100
                                A2Add(A2nKey(o, 1, 0), alpha ? "a2n_cb_alpha_bottom" : "a2_anti_bottom", o.Position, 0, start, face, 0, sc);
                                A2Add(A2nKey(o, 2, 0), alpha ? "a2n_cb_alpha" : "a2_anti_boom", o.Position, 0, start, face, 2, sc);
                                float since = (A.PresentationVisualTick - start) / 60f;

                                if (since >= 0 && since < .3f)
                                {
                                    A2Shake(A2nKey(o, 3, 0), 2, 100);

                                    if (!alpha)
                                    {
                                        A2Shake(A2nKey(o, 3, 1), 2, 300);
                                    }
                                } // B3 SHAKING 2 100 + SHAKE 2 300; B4 SHAKING 2 100
                                break;
                            }
                    }
                }

                // bigcube Loop behavior 3 (the move's [NEXT BEHAVIOR] / T2 / T3): End/End_04_02 POS TARGET 0 0 MAP 0, MY DIRECTION, then DESTROY (server event, value = the cube)
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind != "Anima2NormalCubeEnd")
                    {
                        continue;
                    }

                    A2Add(A2nEventKey(Mathf.RoundToInt(e.Value), 1), "a2n_c_end", e.Position, 0, A.sim.TickIndex - e.Age * 60f, 1, 2);
                }
            }

            // ---------------- after the actors: the NORMAL-layer object bodies ----------------
            void DrawAnima2NormalKickCover()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2NormalBigCube: // Loop.act BASE BigCube/Loop/Loop_00_01 (2 f x 960 LOOP + .als); basic.act is a DUMMY ANI (only its warning box)
                            if (o.State == 1)
                            {
                                A.AnimaClip("a2n_c_loop", A.PnsAge(o), A.ScreenAt(o.Position, o.StartHeight), face, 1);
                            }

                            break;
                        case NabelObjectiveKind.Anima2KickAnti:
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);

                                if (o.State == 0)
                                {
                                    A.AnimaClip(
                                        "a2l_r_cube",
                                        A.PnsAge(o),
                                        at,
                                        face,
                                        1);          // Antimatter_basic BASE attack_0 Basic/AnimaCube02_00 (LOOP), rising 0 -> 70 (server move)
                                }
                                else if (o.State == 1)
                                {
                                    A.AnimaClip(
                                        "a2_cube_loop",
                                        A.PnsAge(o),
                                        at,
                                        face,
                                        1);   // Antimatter_custom_00 BASE attack_0 Basic/EnergeCube02_Loop_00 (LOOP)
                                }

                                break;
                            }                                                             // Antimatter_custom_01: DUMMY ANI (its boom is drawn by the floor pass)
                        case NabelObjectiveKind.Anima2KickMini:
                            { // AntiCube_basic BASE attack_0 Basic/EnergeCube02_Loop_00; INTERPOLATION ... PARABOLA [ROTATION] 0 getDir() x 360
                                float deg = 0;

                                if ((o.Progress & 1) != 0 && o.NextActionTick > 0)
                                {
                                    deg = face * 360f * Mathf.Clamp01((A.PresentationVisualTick - o.SlashReadyTick) / (o.NextActionTick * .06f));
                                }

                                A.PnsTurned("a2_cube_loop", A.PnsLife(o), A.ScreenAt(o.Position, o.StartHeight), face, deg, 1);
                                break;
                            }
                    }
                }
            }

            // ---------------- COVER layer (called after the NORMAL flash of DrawAnima2Cover) ----------------
            void DrawAnima2NormalKickTop()
            {
                var list = A.sim.EldirObjects;
                int local = A.net != null ? A.net.LocalPlayerId : -1;

                // the golden lines: [layer] [cover], [layer level] -1
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    bool normal = o.Kind == NabelObjectiveKind.Anima2NormalLine;

                    if (!normal && o.Kind != NabelObjectiveKind.Anima2KickLine)
                    {
                        continue;
                    }

                    A2nLine(normal ? A2nNormalLine : A2nKickLine, o, normal ? A2nLineWorld(o) : (Vector2)o.Position);
                    float t = A.PnsAge(o);

                    if (o.State == 1 && t < .2f)
                    {
                        A2Shake(A2nKey(o, 1, 0), 5, 200);                                  // custom_00 ON SET SHAKE 5 200
                    }
                    else if (o.State == 3 && t >= 1.2f && t < 1.5f)
                    {
                        A2Shake(
                            A2nKey(o, 2, 0),
                            5,
                            normal ? 300 : 200);        // custom_02 f1 (the strike) SHAKE 5 300 (109129109) / 5 200 (109128890)
                    }
                }

                A2DrawFx(4, 4); // COVER level 0 animation objects of these two groups (ScreenKick_Front_00)
                                // ScreenGuided 109129110: [layer] [cover] level 100, SCALE 0.7; its loops COVER level 101, SCALE PERCENT 70; its chain LAYER COVER
                for (int i = 0; i < list.Count; i++)
                {
                    var g = list[i];

                    if (!g.Active || g.Kind != NabelObjectiveKind.Anima2NormalGuide)
                    {
                        continue;
                    }

                    const float s = .7f;
                    float t = A.PnsAge(g);
                    var at = A.ScreenAt(g.Position, g.StartHeight);

                    switch (g.State)
                    {
                        case 0:
                            A.PnsOnce("s7_g_start", t, at, s, s);
                            break; // basic BASE Start/Start_00_01 (240 ms; f0..f2 the move, f3 180 -> custom_00)
                        case 1:
                            { // custom_00 (DUMMY): Loop/Target_Loop_00_02_01 for its seat's client, Loop/Loop_00_02 for the others ([ONLY TARGET CLIENT])
                                bool mine = g.OwnerId >= 0 && g.OwnerId == local;

                                if (mine && t < 20f && g.OwnerId < A.sim.Players.Count)
                                { // ADD CHAIN LINE ANI AnimaGimmickChainline_00, TIME 20000, LENGTH RATE 500 1.0, PARENT / TARGET OFFSET 0 0 0, JUST CREATE FOR THIS SEAT INDEX
                                    var p = A.sim.Players[g.OwnerId];

                                    if (p.Hp > 0)
                                    {
                                        Vector2 shown;

                                        if (!A.displayPositions.TryGetValue(p.Id, out shown))
                                        {
                                            shown = p.Position;
                                        }

                                        float deg, len = MapLen(shown, 0, (Vector2)g.Position, g.StartHeight, out deg);

                                        if (len > 8)
                                        {
                                            var mid = (A.ScreenAt(shown, 0) + at) * .5f;
                                            var saved = A.MapSpace(mid);
                                            RotateLocal(deg, mid);
                                            A.AnimaClip("s7_g_chain", t, mid, len / 500f, 1f);
                                            GUI.matrix = saved;
                                        }
                                    }
                                }

                                A.AnimaClip(mine ? "s7_g_target" : "s7_g_loop", t, at, s, s);
                                break;
                            }
                        case 2:
                            A.PnsOnce("s7_g_change", t, at, s, s);
                            break;      // custom_01 BASE Change_Start/Change_Start_03_01 (660 ms; f10 600 -> custom_02)
                        case 3:
                            A.AnimaClip("s7_g_change_loop", t, at, s, s);
                            break; // custom_02 BASE Change_Loop/Change_Loop_10_02 (LOOP)
                        case 4:
                            A.PnsOnce("s7_g_end", t, at, s, s);
                            break;         // custom_03 BASE End/End_29_01 (1440 ms; f23 1380 DESTROY)
                    }
                }
            }
        }
    }
}
