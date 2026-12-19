using ProjectDawn.View;
using System;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v133 / v133b (user: "이 부분도 원본으로 다 바꾸지"): Eldir Scan_Survival drawn only with original parts (Tools/ImportEldirScan.py).
    //  walls: body (EldirNumbers timeline) + sign To<Right|Left>_Calc/Calc_<k> + digits To<Right|Left>_Count_<Plus|Minus>_<0|1>/Main_Count_<d>_0
    //         at the wall, z 90 ([POS] TARGET 0 TARGET 0 MAP 90, DIRECTION TYPE RIGHT, digits CREATE FADE IN / DELETE FADE OUT 500);
    //  floor: shockfield FloorElectric (start / loop / end [MOTION]) with the fieldmask (Ring_Mask.ani 1000pxMask.img) cut out
    //         ([ADD TARGET SHADER MASK OBJECT] OUT), and FloorElectricRing_01 at the edge -- drawn on the ground, under the actors;
    //  value: [NUMBERSET IMAGE DRAW START] (Scan_Survival_2 .. Scan_Survival_3 ON SET ACTION) under the [TARGET CASTING] screen gauge;
    //  wall check: wall_check [TARGET CASTING] o:Check_Delay [MY CASTING GAUGE] MonsterFace 2555, [COLOR] 232 176 32, REVERSE GAUGE;
    //  barriers: special_barrier Ark_Start / Loop / End sphere, hold_barrier ArcChain_Start / Loop / End, at z 50 on the player.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            AnimaSlashTimeline eldirNumberTimeline;
            bool eldirNumberLoaded;

            [Serializable]
            class EsMask
            {
                public string resource;
                public int x, y, width, height;
            }

            [Serializable]
            class EsMaskDoc
            {
                public EsMask mask;
            }
            EsMask esMask;
            Texture2D esMaskTex;
            Material esMaskMat;
            int esShownValue = int.MinValue, esShownStart = -1;
            float esIncreaseAt = -99f;

            void LoadEldirNumberArt()
            {
                if (eldirNumberLoaded)
                {
                    return;
                }

                eldirNumberLoaded = true;
                var manifest = Resources.Load<TextAsset>("EldirNumbers/manifest");

                if (manifest != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(manifest.text).effects)
                    {
                        A.fx[e.id] = e;
                        A.SheetSoon(e);
                    }
                }

                var timeline = Resources.Load<TextAsset>("EldirNumbers/timeline");

                if (timeline != null)
                {
                    eldirNumberTimeline = JsonUtility.FromJson<AnimaSlashTimeline>(timeline.text);
                }

                var scan = Resources.Load<TextAsset>("EldirScan/manifest"); // crosshair, mark, field, digits, signs, barriers, UI (Tools/ImportEldirScan.py)
                if (scan != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(scan.text).effects)
                    {
                        A.fx[e.id] = e;
                        A.SheetSoon(e);
                    }

                    esMask = JsonUtility.FromJson<EsMaskDoc>(scan.text).mask;

                    if (esMask != null && !string.IsNullOrEmpty(esMask.resource))
                    {
                        esMaskTex = DnfRaidDemo.RaidDemoApp.LoadContentTexture(esMask.resource);
                    }
                }

                var sh = Resources.Load<Shader>("EldirScan/MaskedPremul");

                if (sh != null)
                {
                    esMaskMat = new Material(sh);
                }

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
            }

            // Ground layer (called right after the room floor): the electric floor outside the ring, and the ring.
            void DrawEldirScanFloor()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelMechanicKind != 10 || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                LoadEldirNumberArt();
                DrawEldirSuperGun(false);
                float age = (A.PresentationVisualTick - A.sim.NabelMechanicStartTick) / 60f,
                    on = (EldirNumberRules.FieldTicks + EldirNumberRules.FieldWarnTicks) / 60f,
                    off = EldirNumberRules.LoopEndTicks / 60f;

                if (age < on)
                {
                    return;
                }

                var at = A.ScreenPoint(RaidSimulation.EldirMap(EldirNumberRules.FieldCentreX, EldirNumberRules.FieldCentreY));

                // shockfield_start plays until its frame 2 (2 x 60 ms), then shockfield loops; shockfield_end after the loop
                if (age < on + .12f)
                {
                    DrawEldirMaskedFloor("es_floor_start", age - on, at, false);
                }
                else if (age < off)
                {
                    DrawEldirMaskedFloor("es_floor_loop", age - on - .12f, at, true);
                }
                else
                {
                    DrawEldirMaskedFloor("es_floor_end", age - off, at, false);
                }

                // field_mask's FloorElectricRing_01: CREATE FADE IN 420 / DELETE FADE OUT 480
                float ringAlpha = age < off ? Mathf.Clamp01((age - on) / .42f) : 1 - Mathf.Clamp01((age - off) / .48f);

                if (ringAlpha > 0)
                {
                    A.DrawEffect("es_field_ring", age - on, at, 1f, 1, new Color(1, 1, 1, ringAlpha), true);
                }
            }

            // Scan_Survival_4 (SuperGun.ani) effects at Eldir: TwoHandCastingBlue start (ON SET ACTION), loop (CHECK TIME EX 1050) and end (f17),
            //  _00 on the ground (BOTTOM), _03 over the actors (NORMAL); FrontGunCasting_01 at f15. FOLLOW PARENT DIRECTION.
            void DrawEldirSuperGun(bool normal)
            {
                if (A.sim.NabelMechanicKind != 10)
                {
                    return;
                }

                float g = (A.PresentationVisualTick - A.sim.NabelMechanicStartTick - EldirNumberRules.GunStartTicks) / 60f;

                if (g < 0)
                {
                    return;
                }

                var at = A.ScreenPoint(A.sim.Boss.Position);
                int facing = A.sim.NabelBossFacing < 0 ? -1 : 1;
                string l = normal ? "_n" : "_b";
                float loopAt = 1.05f, endAt = EldirNumberRules.GunKillTicks / 60f;

                if (g < loopAt)
                {
                    A.DrawEffect("es_gun_start" + l, g, at, 1f, facing, Color.white, false);
                }
                else if (g < endAt)
                {
                    A.DrawEffect("es_gun_loop" + l, g - loopAt, at, 1f, facing, Color.white, true);
                }
                else
                {
                    A.DrawEffect("es_gun_end" + l, g - endAt, at, 1f, facing, Color.white, false);
                }

                float front = EldirNumberRules.GunScreenTicks / 60f;

                if (normal && g >= front)
                {
                    A.DrawEffect("es_gun_front", g - front, at, A.EsK("es_gun_front"), facing, Color.white, false);
                }
            }

            // A premultiplied flipbook frame with the fieldmask cut out: alpha x (1 - mask alpha), mask placed at its own offset from the field.
            void DrawEldirMaskedFloor(string id, float time, Vector2 point, bool loop)
            {
                if (Event.current.type != EventType.Repaint)
                {
                    return;
                }

                time *= A.fxRate; // 2026-12-03 effect playback rate (RaidDemoApp.EffectPlayback.cs)
                BkEffect e;

                if (time < 0 || !A.fx.TryGetValue(id, out e))
                {
                    return;
                }

                float scale = A.EsK(id);

                if (esMaskMat == null || esMaskTex == null || esMask == null)
                {
                    A.DrawEffect(id, time, point, scale, 1, Color.white, loop);
                    return;
                }

                var sheet = A.GetSheet(e.resource, e.width, e.height, e.frames);

                if (sheet.Texture == null || sheet.Order.Length == 0)
                {
                    return;
                }

                int count = e.frameCount > 0 ? e.frameCount : sheet.Order[sheet.Order.Length - 1] + 1;
                int frame = EffectFrameAt(e, count, time, loop, 0f);
                int row;

                if (frame < 0 || !sheet.ByFrame.TryGetValue(frame, out row))
                {
                    return;
                }

                var r = sheet.Rows;
                var screen = new Rect(
                    point.x + (r[row + 5] - e.anchor[0]) * scale,
                    point.y + (r[row + 6] - e.anchor[1]) * scale,
                    r[row + 3] * scale,
                    r[row + 4] * scale);
                var uv = new Rect(
                    r[row + 1] / (float)sheet.Width,
                    1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                    r[row + 3] / (float)sheet.Width,
                    r[row + 4] / (float)sheet.Height);
                var m = new Rect(point.x + esMask.x, point.y + esMask.y, esMask.width, esMask.height);
                esMaskMat.SetTexture("_MaskTex", esMaskTex);
                esMaskMat.SetVector("_UvRect", new Vector4(uv.x, uv.y, uv.width, uv.height));
                esMaskMat.SetVector(
                    "_MaskST",
                    new Vector4(
                        screen.width / m.width,
                        screen.height / m.height,
                        (screen.x - m.x) / m.width,
                        1f - (screen.yMax - m.y) / m.height));
                WorldDraw.DrawTexture(screen, sheet.Texture, uv, 0, 0, 0, 0, Color.white, esMaskMat);
            }

            bool DrawEldirNumberObjective(NabelObjective o)
            {
                if (o.Kind != NabelObjectiveKind.EldirNumber
                    && o.Kind != NabelObjectiveKind.EldirNumberPanel
                    && o.Kind != NabelObjectiveKind.EldirSnipe)
                {
                    return false;
                }

                LoadEldirNumberArt();
                using var fxScope = A.FxSlow(); // 2026-12-03 effect playback rate: the barrier / chain / crosshair / number-panel effects
                if (o.Kind == NabelObjectiveKind.EldirNumber)
                {
                    if (A.sim.NabelObjectives.FirstOrDefault(v => v.Kind == NabelObjectiveKind.EldirNumber) == o)
                    {
                        DrawEldirSuperGun(true);
                    }

                    var p = A.sim.Players.FirstOrDefault(v => v.Id == o.OwnerId);

                    if (p == null || p.Departed)
                    {
                        return true;
                    }

                    Vector2 shown;
                    var foot = A.ScreenPoint(A.displayPositions.TryGetValue(p.Id, out shown) ? shown : (Vector2)p.Position);
                    float height;

                    if (!A.displayHeights.TryGetValue(p.Id, out height))
                    {
                        height = p.JumpHeight;
                    }

                    // wall_check: the 2000 ms MY CASTING GAUGE while no other wall counts for this player
                    if (A.sim.NabelMechanicKind == 10 && o.State == 0 && o.NextActionTick > A.sim.TickIndex)
                    {
                        DrawEldirCheckGauge(
                            foot - new Vector2(0, height * EldirNumberRules.HeightPx),
                            (o.NextActionTick - A.PresentationVisualTick) / (float)EldirNumberRules.ContactCooldownTicks);
                    }

                    if (o.State > 0)
                    {
                        int gun = A.sim.NabelMechanicStartTick + EldirNumberRules.GunStartTicks;
                        float since = (A.PresentationVisualTick - o.StateStartTick) / 60f;
                        var at = foot - new Vector2(0, 50 + height * EldirNumberRules.HeightPx); // [POS] 0 0 50, USE OBJECT ZPOS
                        if (o.State == 1)
                        { // special_barrier until SuperGun f22 (failure) / stack_groggy 1000 ms (success; the server keeps it in NextActionTick), then Ark_End
                            int end = A.sim.NabelMechanicKind == 10
                                ? gun + EldirNumberRules.GunBarrierEndTicks
                                : o.NextActionTick - EldirNumberRules.BarrierEndTicks;

                            if (A.PresentationVisualTick < end)
                            {
                                if (!A.DrawEffect("es_ark_start", since, at, 1f, 1, Color.white, false))
                                {
                                    A.DrawEffect("es_ark_loop", since - .72f, at, 1f, 1, Color.white, true);
                                }
                            }
                            else
                            {
                                A.DrawEffect("es_ark_end", (A.PresentationVisualTick - end) / 60f, at, 1f, 1, Color.white, false);
                            }
                        }
                        else
                        { // hold_barrier until the SuperGun's END GRAB (f17), then ArcChain_End
                            int end = gun + EldirNumberRules.GunKillTicks;

                            if (A.PresentationVisualTick < end)
                            {
                                if (!A.DrawEffect("es_chain_start", since, at, 1f, 1, Color.white, false))
                                {
                                    A.DrawEffect("es_chain_loop", since - .6f, at, 1f, 1, Color.white, true);
                                }
                            }
                            else
                            {
                                A.DrawEffect("es_chain_end", (A.PresentationVisualTick - end) / 60f, at, 1f, 1, Color.white, false);
                            }
                        }
                    }
                }
                else if (o.Kind == NabelObjectiveKind.EldirSnipe)
                {
                    // pop_up_aim: the crosshair homes on its target (Start 14 frames, then Loop), then Shot; pop_up_target: the mark over the target
                    var at = A.ScreenAt(o.Position, 50);
                    float since = (A.PresentationVisualTick - o.SpawnTick) / 60f;

                    if (o.State == 0)
                    {
                        if (!A.DrawEffect("es_aim_start", since, at, 1f, 1, Color.white, false))
                        {
                            A.DrawEffect("es_aim_loop", since, at, 1f, 1, Color.white, true);
                        }
                    }
                    else
                    {
                        A.DrawEffect("es_aim_shot", (A.PresentationVisualTick - o.StateStartTick) / 60f, at, 1f, 1, Color.white, false);
                    }

                    var target = A.sim.Players.FirstOrDefault(v => v.Id == o.OwnerId);

                    if (target != null && o.State == 0)
                    {
                        Vector2 shown;
                        var tp = A.ScreenPoint(A.displayPositions.TryGetValue(target.Id, out shown)
                            ? shown
                            : (Vector2)target.Position) - new Vector2(0, 50);

                        if (!A.DrawEffect("es_mark_start", since, tp, 1f, 1, Color.white, false))
                        {
                            A.DrawEffect("es_mark_loop", since, tp, 1f, 1, Color.white, true);
                        }
                    }
                }
                else
                {
                    var at = A.ScreenPoint(EldirNumberRules.PanelPosition(o, A.PresentationVisualTick));
                    bool blue = o.Direction < 2;
                    var stage = eldirNumberTimeline?.stages.FirstOrDefault(s => s.id == (blue ? "blue" : "red"));
                    float facing = o.Destination.x >= o.Anchor.x ? 1 : -1;

                    if (stage != null)
                    {
                        foreach (var layer in stage.layers)
                        {
                            A.DrawAnimaSlashLayer(
                                layer,
                                (A.PresentationVisualTick - o.SpawnTick) / 60f,
                                at,
                                EldirNumberRules.ArtFit * facing,
                                EldirNumberRules.ArtFit);
                        }
                    }

                    float age = (A.PresentationVisualTick - o.SpawnTick) / 60f,
                        left = (o.NextActionTick - A.PresentationVisualTick) / 60f,
                        fade = Mathf.Clamp01(left / .5f);
                    var num = at - new Vector2(0, EldirNumberRules.NumberZ);
                    string side = facing > 0 ? "r" : "l", sign = blue ? "p" : "m";
                    A.DrawEffect("es_c_" + side + "_" + o.Direction, age, num, 1f, 1, new Color(1, 1, 1, fade), true);
                    var dc = new Color(1, 1, 1, Mathf.Clamp01(age / .5f) * fade);
                    A.DrawEffect("es_n_" + side + sign + "0_" + (o.Variant / 10 % 10), age, num, 1f, 1, dc, true);
                    A.DrawEffect("es_n_" + side + sign + "1_" + (o.Variant % 10), age, num, 1f, 1, dc, true);
                }

                return true;
            }

            // [MY CASTING GAUGE] over a player (layout of DrawNabelBanGauge): face MonsterFace 2555, fill [COLOR] 232 176 32, REVERSE GAUGE.
            //  The [NAME] is None in the data; "동기화 대기" is the text the reference shows over the gauge (19:25).
            void DrawEldirCheckGauge(Vector2 foot, float share)
            {
                if (A.UrReady)
                {
                    A.StampUrWorldGauge(foot, 3555, share, new Color32(232, 176, 32, 255), "동기화 대기");
                    return;
                } // 4.9 follow-up 5: uGUI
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

                int face, bg, fill;

                if (!s.ByFrame.TryGetValue(3555, out face) || !s.ByFrame.TryGetValue(1, out bg) || !s.ByFrame.TryGetValue(2, out fill))
                {
                    return;
                }

                const float faceW = 28, faceH = 26, barW = 126;
                float w = faceW + barW,
                    x = foot.x - w * .5f,
                    bottom = foot.y - 170,
                    top = bottom - faceH,
                    bk = barW / 88f,
                    barH = 10 * bk,
                    barY = bottom - barH;
                Fill(new Rect(x, top, faceW, faceH), Color.black);
                var r = s.Rows;
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(x + 1, top + 1, faceW - 2, faceH - 2),
                    s.Texture,
                    new Rect(
                        r[face + 1] / (float)s.Width,
                        1f - (r[face + 2] + r[face + 4] - 1.5f) / s.Height,
                        r[face + 3] / (float)s.Width,
                        (r[face + 4] - 3f) / s.Height));
                Outline(new Rect(x, top, faceW, faceH), new Color32(104, 96, 62, 255), 1);
                DrawRow(s, bg, new Vector2(x + faceW, barY), 0, 0, bk, Color.white);
                WorldDraw.BeginGroup(new Rect(x + faceW + bk, barY + bk, 86 * bk * Mathf.Clamp01(share), 8 * bk));
                DrawRow(s, fill, new Vector2(-bk, -bk), 0, 0, bk, new Color32(232, 176, 32, 255));
                WorldDraw.EndGroup();
                A.Label(new Rect(x + faceW, top - 6, barW, barY - top + 6), "동기화 대기", 13, Color.white, true, TextAnchor.MiddleCenter);
            }

            void DrawEldirNumberHud()
            {
                if (A.sim.NabelMechanicKind != 10)
                {
                    esShownValue = int.MinValue;
                    return;
                }

                LoadEldirNumberArt();
                int age = A.sim.TickIndex - A.sim.NabelMechanicStartTick;
                // SuperGun f15: [DRAW UI LAYER ANIMATION] [TIME] 2200 ScreenWarningPopup_00 [POS] 0 0 [CENTER POS] (the [SCREEN EFFECT GLITCH] is not reproduced)
                float warn = (A.PresentationVisualTick - A.sim.NabelMechanicStartTick - EldirNumberRules.GunStartTicks - EldirNumberRules.GunScreenTicks) / 60f;

                if (warn >= 0 && warn < 2.2f)
                {
                    A.DrawEffect("es_screen_warn", warn, DnfUi(400, 300), 1280f / 1067f * A.EsK("es_screen_warn"), 1, Color.white, false);
                }

                if (age < EldirNumberRules.LoopStartTicks || age >= EldirNumberRules.LoopEndTicks)
                {
                    esShownValue = int.MinValue;
                    return;
                }

                var state = A.sim.NabelObjectives.FirstOrDefault(o => o.Kind == NabelObjectiveKind.EldirNumber
                    && o.OwnerId == A.net.LocalPlayerId);

                // [NUMBERSET IMAGE DRAW START] ... [DRAW BEFORE CASTING UI]: the value first, the gauge over it
                if (state != null)
                {
                    DrawEldirNumberSet(state.Progress);
                }

                float t = (age - EldirNumberRules.LoopStartTicks) / (float)EldirNumberRules.LoopTicks;
                A.DrawSourceScreenGauge(
                    2053,
                    1 - t,
                    new Color32(255, 0, 0, 255),
                    "안전 기준치 200"); // Scan_Survival_2 [TARGET CASTING] 30000, REVERSE GAUGE, BossPatternGauge.img 53
            }

            // [NUMBERSET IMAGE DRAW START] [TARGET CLIENT ONLY] [VALUE] c:pN_Overload_Data [POS] 340 498 [BACKGROUND ANIMATION] UI/background.ani
            //  [INCREASING EFFECT] UI/shake.ani [FONT INFO] [FONT COLOR] 255 251 180 [FONT TYPE] font_deco_1_medium [FONT SIZE] 14
            //  [OUT LINE] 0 0 0 [GRADATION COLOR] 255 188 8 [SHADOW] [FONT OFFSET] 60 -36.
            void DrawEldirNumberSet(int value)
            {
                const float k = 1280f / 1067f;
                var pos = DnfUi(340, 498);
                float now = A.PresentationVisualTick / 60f;
                int start = A.sim.NabelMechanicStartTick;

                if (esShownStart != start)
                {
                    esShownStart = start;
                    esShownValue = int.MinValue;
                }

                if (esShownValue != int.MinValue && value > esShownValue)
                {
                    esIncreaseAt = now;
                }

                esShownValue = value;
                A.DrawEffect("es_ui_bg", now, pos, k, 1, Color.white, true);
                A.DrawEffect("es_ui_shake", now - esIncreaseAt, pos, k, 1, Color.white, false);
                var c = DnfUi(400, 462);
                var rect = new Rect(c.x - 60, c.y, 120, 22);
                string text = value.ToString();
                int size = Mathf.RoundToInt(14 * k);
                A.Label(
                    new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height),
                    text,
                    size,
                    Color.black,
                    false,
                    TextAnchor.UpperCenter); // [SHADOW]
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
                                TextAnchor.UpperCenter); // [OUT LINE] 0 0 0
                        }
                    }
                }

                const int strips = 6;
                float h = size + 4; // [FONT COLOR] at the top -> [GRADATION COLOR] at the bottom
                for (int i = 0; i < strips; i++)
                {
                    var col = Color.Lerp(new Color32(255, 251, 180, 255), new Color32(255, 188, 8, 255), (i + .5f) / strips);
                    WorldDraw.BeginGroup(new Rect(rect.x, rect.y + i * h / strips, rect.width, h / strips + .5f));
                    A.Label(new Rect(0, -i * h / strips, rect.width, rect.height), text, size, col, false, TextAnchor.UpperCenter);
                    WorldDraw.EndGroup();
                }
            }
        }
    }
}
