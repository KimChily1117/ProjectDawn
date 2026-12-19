using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 Nabel phase-1 weather (server: RaidSimulation.NabelWeather.cs, art: Tools/ImportNabelP1WeatherArt.py -> Resources/NabelP1Weather).
    //  Everything is read from sim.NabelP1Wx (copied to the live display by DawnRaidTransport) and the boss position.
    //  etc_44 effects ([CREATE ANIMATION OBJECT], FOLLOW AXIS TO TARGET 1 1 1):
    //    f5  (310 ms)  ready  POS 0 -185 (rain) / 0 -200 (snow, heat), z 20, COVER      -> front pass
    //                  body   POS 0 -1, z 10, NORMAL layer level -1 (just behind the boss) -> floor pass end
    //    f21 (2360 ms) active POS 0 15 (rain) / 0 0, z 20, COVER                         -> front pass
    //  Snow area: the ice floor (snowareabottom icebttom_00 at map 804, 470 = background 734, 420 + POS 70 50) drawn OUT of the
    //   mask of the current mask action (snowareamaskarea at map 784, 420) with Resources/NabelMaskOut.shader.
    //  Not drawn yet: the weather backgrounds (background.obj 1Phase_Rain / Ice / Heat) and their mask transitions, the INOUT
    //   RADIAL BLUR at f24, the screen flash, the [ADD PATTERN UI] weather slot and the [HP PATTERN INDICATOR] marks (engine UI art
    //   not identified; the weather and level are in the boss pattern caption), the rain / heat level objects, sounds.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            bool nabelWxLoaded;
            Material nabelMaskOutMat;
            bool nabelMaskOutTried;
            static readonly string[] WxReadyId =
            {
                "wx_ready_rain",
                "wx_ready_ice",
                "wx_ready_fire"
            },
                WxBodyId = { "wx_body_rain", "wx_body_ice", "wx_body_fire" },
             WxActiveId = { "wx_active_rain", "wx_active_ice", "wx_active_fire" };
            static readonly float[] WxReadyDy = { -185, -200, -200 }, WxActiveDy = { 15, 0, 0 };
            static readonly string[] SnowMaskId =
            {
                "wx_snow_mask_start",
                "wx_snow_mask_lv1",
                "wx_snow_mask_lv1to2",
                "wx_snow_mask_lv2",
                "wx_snow_mask_lv2to3",
                "wx_snow_mask_lv3",
                "wx_snow_mask_lv1to3"
            };

            void LoadNabelWeatherArt()
            {
                if (nabelWxLoaded)
                {
                    return;
                }

                nabelWxLoaded = true;
                var doc = Resources.Load<TextAsset>("NabelP1Weather/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                }
            }

            bool NabelWxActive(out int[] w)
            {
                w = A.sim != null && A.sim.NabelPhase1Active ? A.sim.NabelP1Wx : null;
                return w != null && w.Length >= RaidSimulation.WxLen && w[RaidSimulation.WxStart] >= 0 && w[RaidSimulation.WxWeather] >= 0;
            }

            // An etc_44 effect position: boss floor point + (x * facing, y) and height boss z + z (FOLLOW AXIS TO TARGET 1 1 1).
            Vector2 NabelWxAt(float x, float y, float z)
            {
                var b = A.sim.Boss.Position;
                return A.ScreenAt(b, A.sim.NabelBossZ + z) + new Vector2(x * A.sim.NabelBossFacing, y);
            }

            // floor pass, after the arena map: the snow area, then the body effect (behind the boss)
            void DrawNabelWeatherFloor()
            {
                int[] w;

                if (!NabelWxActive(out w))
                {
                    return;
                }

                LoadNabelWeatherArt();
                DrawNabelSnowArea(w);
                DrawNabelRainFloor(w);
                DrawNabelSm1Floor(w); // round 4: 혹한의 회랑 (RaidDemoApp.NabelSnowMain1.cs)
                DrawNabelSm2Floor(w); // round 6: 서리 태풍 (RaidDemoApp.NabelSnowMain2.cs)
                DrawNabelH1Floor(w);  // round 10: 작열 1 (RaidDemoApp.NabelHeatMain1.cs)
                DrawNabelH2Floor(w);  // round 11: 작열 2 (RaidDemoApp.NabelHeatMain2.cs)
                DrawNabelWaterFloor(w); // round 13: 전류 폭우 / 내려치는 빛 (RaidDemoApp.NabelWaterMain.cs)
                float age = A.sim.NabelP1WeatherAge(A.PresentationVisualTick), f5 = RaidSimulation.Etc44FrameMs[5] / 1000f;
                int k = Mathf.Clamp(w[RaidSimulation.WxWeather], 0, 2);

                if (age >= f5 && age < RaidSimulation.Etc44TotalMs / 1000f + 1f)
                {
                    A.NfDraw(WxBodyId[k], age - f5, NabelWxAt(0, -1, 10), 1f, A.sim.NabelBossFacing, false);
                }
            }

            // front pass (COVER layer)
            void DrawNabelWeatherFront()
            {
                int[] w;

                if (!NabelWxActive(out w))
                {
                    return;
                }

                LoadNabelWeatherArt();
                DrawNabelHeatWalls(w);
                DrawNabelThunders();
                DrawNabelZombies();
                DrawNabelSm1Front(w);
                DrawNabelSm2Front(w);
                DrawNabelH1Front(w);
                DrawNabelH2Front(w);
                float age = A.sim.NabelP1WeatherAge(A.PresentationVisualTick);
                int k = Mathf.Clamp(w[RaidSimulation.WxWeather], 0, 2);
                float f5 = RaidSimulation.Etc44FrameMs[5] / 1000f, f21 = RaidSimulation.Etc44FrameMs[21] / 1000f;

                if (age < 0 || age > RaidSimulation.Etc44TotalMs / 1000f + 3f)
                {
                    return;
                }

                if (age >= f5)
                {
                    A.NfDraw(WxReadyId[k], age - f5, NabelWxAt(0, WxReadyDy[k], 20), 1f, A.sim.NabelBossFacing, false);
                }

                if (age >= f21)
                {
                    A.NfDraw(WxActiveId[k], age - f21, NabelWxAt(0, WxActiveDy[k], 20), 1f, A.sim.NabelBossFacing, false);
                }
            }

            // round 2: heat walls (heatarea, [layer] cover) at map (784 -+ offset, 0); the right one at angle 0, the left one turned 180 degrees
            //  ([SET ROTATE BY RADIAN] degreeToRadian(o:angle)). Start.act until its frame 20 (1070 ms), then Loop / Move (same Loop stack).
            void DrawNabelHeatWalls(int[] w)
            {
                if (w[RaidSimulation.WxHeatTick] < 0)
                {
                    return;
                }

                float off = A.sim.NabelP1HeatOffset(A.PresentationVisualTick),
                    age = (A.PresentationVisualTick - w[RaidSimulation.WxHeatTick]) / 60f;
                DrawNabelHeatWall(
                    RaidSimulation.NabelP1MapCenterX + off,
                    age - RaidSimulation.HeatRightDelayMs / 1000f,
                    false); // right: Start.act frame 1 (100 ms)
                DrawNabelHeatWall(RaidSimulation.NabelP1MapCenterX - off, age, true);                                       // left: frame 0
            }

            void DrawNabelHeatWall(float x, float age, bool left)
            {
                if (age < 0)
                {
                    return;
                }

                var at = A.ScreenPoint(NabelArena.ToWorld(x, 0));
                float s2l = RaidSimulation.HeatStartToLoopMs / 1000f;
                bool loop = age >= s2l;
                string id = loop ? "wx_heat_loop" : "wx_heat_start";
                float t = loop ? age - s2l : age;

                if (!left)
                {
                    A.NfDraw(id, t, at, 1f, 1, loop);
                    return;
                }

                var m = GUI.matrix;
                RotateLocal(180f, at);
                A.NfDraw(id, t, at, 1f, 1, loop);
                GUI.matrix = m;
            }
            // round 2 (user: 원본 아이콘, 위치는 영상 실측): the [ADD PATTERN UI] Weather slot -- icon Monster/MonsterFace.img 2530 rain /
            //  2532 snow / 2531 heat (Tools/ImportNabelP1WeatherIcons.py) + "<weather> : <n>단계" ([NAME ARG] %d c:current_lv; the name string is
            //  an unresolved id, the wording is the reference caption). POSITION MEASURED FROM THE REFERENCE VIDEO (y5wM7MB6TSA 29:20, 1920 x 1080:
            //  icon box x 5..40 / y 227..262, text x 40..165 / y 233..253, just under the boss HP bar's left end) scaled to the 1280 x 720 GUI.
            //  Not drawn: the slot's dark frame and the HP bar's 70 / 30 % indicator marks (engine UI art not identified).
            static readonly int[] WxIconFrame = { 2530, 2532, 2531 };
            readonly string[] nabelWxSlotText = new string[9];

            internal void DrawNabelWeatherSlot()
            {
                int[] w;

                if (!NabelWxActive(out w) || (w[RaidSimulation.WxArmed] & RaidSimulation.WxDone34) == 0)
                {
                    return; // SetWeather at etc_44 f34
                }

                LoadNabelWeatherArt();
                int k = Mathf.Clamp(w[RaidSimulation.WxWeather], 0, 2), lv = Mathf.Clamp(w[RaidSimulation.WxLv], 1, 3);
                BkEffect e;

                if (A.fx.TryGetValue("wx_icons", out e))
                {
                    var sh = A.GetSheet(e.resource, e.width, e.height, e.frames);
                    int row;

                    if (sh.Texture != null && sh.ByFrame.TryGetValue(WxIconFrame[k], out row))
                    {
                        DrawRow(sh, row, new Vector2(5f / 1.5f + 5, 227f / 1.5f + 4), 0, 0, 1f, Color.white);
                    }
                }

                int key = k * 3 + lv - 1;

                if (nabelWxSlotText[key] == null)
                {
                    nabelWxSlotText[key] = RaidSimulation.NabelWeatherName(k) + " : " + lv + "단계";
                }

                A.Label(
                    new Rect(40f / 1.5f, 233f / 1.5f, 125f / 1.5f, 20f / 1.5f + 2),
                    nabelWxSlotText[key],
                    12,
                    Color.white,
                    true,
                    TextAnchor.MiddleCenter);
                DrawNabelSm1Count(w);
                DrawNabelSm2Count(w);
                DrawNabelSm2PickGauge(w);
            }

            // round 3: rain plates (waterfloor WetLoop / DryLoop, Me while electrified) at their map points, thunder warnings (SIMPLE WARNING
            //  circle 300 yellow with gauge + 250 without, following the target until 5000 ms) and the stroke at 6000 ms, ice zombies
            //  (ridablesnowman Stay_Tall_Male over the player) with the green help circle 140 (HelpGreen).
            void DrawNabelRainFloor(int[] w)
            {
                if (w[RaidSimulation.WxRainOn] == 0
                    || w[RaidSimulation.WxRainMake] < 0
                    || A.PresentationVisualTick < w[RaidSimulation.WxRainMake])
                {
                    return;
                }

                float t = Time.unscaledTime;

                for (int i = 0; i < 15; i++)
                {
                    var at = A.ScreenPoint(NabelArena.ToWorld(RaidSimulation.RainTilePx(i).x, RaidSimulation.RainTilePx(i).y));
                    bool wet = (w[RaidSimulation.WxRainWet] & (1 << i)) != 0;
                    int e = w[RaidSimulation.WxTileE0 + i];

                    if (wet
                        && e >= 0
                        && A.PresentationVisualTick >= e
                        && A.PresentationVisualTick < e + RaidSimulation.MsTicksI(RaidSimulation.TileMeMs))
                    {
                        A.NfDraw("wx_rain_me", (A.PresentationVisualTick - e) / 60f, at, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw(wet ? "wx_rain_wet" : "wx_rain_dry", t, at, 1f, 1, true);
                    }
                }
            }

            void DrawNabelThunders()
            {
                for (int k = 0; k < 2; k++)
                {
                    ProjectDawn.Combat.RaidVector px;
                    float age;

                    if (!A.sim.NabelP1ThunderAt(k, A.PresentationVisualTick, out px, out age))
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(NabelArena.ToWorld(px.x, px.y));
                    float strike = RaidSimulation.ThunderStrikeMs / 1000f;

                    if (age < strike)
                    {
                        float g = Mathf.Clamp01(age / strike);
                        A.DrawSimpleWarningCircleAt(at, 300, g, Mathf.Clamp01(age / .2f), 1, 4);
                        A.DrawSimpleWarningCircleAt(at, 250, 0, Mathf.Clamp01(age / .2f), 1, 4, true);
                    }
                    else
                    {
                        A.NfDraw("wx_thunder_stroke", age - strike, at, 1f, 1, false);
                    }
                }
            }

            void DrawNabelZombies()
            {
                for (int i = 0; i < A.sim.Players.Count; i++)
                {
                    var p = A.sim.Players[i];

                    if (A.sim.NabelP1ZombieOf(p.Id) < 0)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(p.Position);
                    A.DrawSimpleWarningCircleAt(at, 140, 0, 1, 1, 3, true);
                    A.NfDraw("wx_zombie", Time.unscaledTime, at, 1f, 1, true);
                }
            }

            static int NabelWxFrame(BkEffect e, float age, bool loop)
            {
                int n = Mathf.Max(1, e.frameCount), i = Mathf.FloorToInt(Mathf.Max(0, age) * Mathf.Max(.01f, e.fps));
                return loop ? i % n : Mathf.Min(i, n - 1);
            }

            void DrawNabelSnowArea(int[] w)
            {
                int state = w[RaidSimulation.WxSnow];

                if (state < 0 || state >= SnowMaskId.Length || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                BkEffect ie, me;

                if (!A.fx.TryGetValue("wx_snow_ice", out ie) || !A.fx.TryGetValue(SnowMaskId[state], out me))
                {
                    return;
                }

                var isht = A.GetSheet(ie.resource, ie.width, ie.height, ie.frames);
                var msht = A.GetSheet(me.resource, me.width, me.height, me.frames);

                if (isht.Texture == null || msht.Texture == null)
                {
                    return;
                }

                if (!nabelMaskOutTried)
                {
                    nabelMaskOutTried = true;
                    var sh = Resources.Load<Shader>("NabelMaskOut");

                    if (sh != null)
                    {
                        nabelMaskOutMat = new Material(sh);
                    }
                }

                int f34 = w[RaidSimulation.WxStart] + RaidSimulation.MsTicksI(RaidSimulation.Etc44FrameMs[34]);
                float iceAge = (A.PresentationVisualTick - f34) / 60f,
                    maskAge = (A.PresentationVisualTick - w[RaidSimulation.WxSnowTick]) / 60f;
                bool still = state == RaidSimulation.SnowLv1 || state == RaidSimulation.SnowLv2 || state == RaidSimulation.SnowLv3;
                int irow, mrow;

                if (!isht.ByFrame.TryGetValue(NabelWxFrame(ie, iceAge, false), out irow)
                    || !msht.ByFrame.TryGetValue(NabelWxFrame(me, maskAge, still), out mrow))
                {
                    return;
                }

                var ir = isht.Rows;
                var mr = msht.Rows;
                float ik = ie.scale > 0 ? 1f / ie.scale : 1f, mk = me.scale > 0 ? 1f / me.scale : 1f;
                Vector2 io = A.ScreenPoint(NabelArena.ToWorld(804, 470)),
                    mo = A.ScreenPoint(NabelArena.ToWorld(
                    RaidSimulation.NabelP1MapCenterX,
                    RaidSimulation.NabelP1CenterY));
                var rect = new Rect(io.x + ir[irow + 5] * ik, io.y + ir[irow + 6] * ik, ir[irow + 3] * ik, ir[irow + 4] * ik);
                var uv = new Rect(
                    ir[irow + 1] / (float)isht.Width,
                    1f - (ir[irow + 2] + ir[irow + 4]) / (float)isht.Height,
                    ir[irow + 3] / (float)isht.Width,
                    ir[irow + 4] / (float)isht.Height);

                if (nabelMaskOutMat == null)
                {
                    A.DrawPremulFrame(ie, isht, irow, io, ik, 1, Color.white);
                    return;
                } // no shader: the ice alone (never expected)
                  // mask atlas: screen position of its u = 0 / top row, size of the whole atlas on screen
                float texW = msht.Width * mk,
                    vH = msht.Height * mk,
                    atlasX0 = mo.x + mr[mrow + 5] * mk - mr[mrow + 1] * mk,
                    atlasTop = mo.y + mr[mrow + 6] * mk - mr[mrow + 2] * mk;
                nabelMaskOutMat.SetTexture("_MaskTex", msht.Texture);
                nabelMaskOutMat.SetVector("_UvRect", new Vector4(uv.x, uv.y, uv.width, uv.height));
                nabelMaskOutMat.SetVector(
                    "_MaskST",
                    new Vector4(rect.width / texW, rect.height / vH, (rect.x - atlasX0) / texW, 1f - (rect.yMax - atlasTop) / vH));
                nabelMaskOutMat.SetVector(
                    "_MaskBounds",
                    new Vector4(
                        mr[mrow + 1] / (float)msht.Width,
                        1f - (mr[mrow + 2] + mr[mrow + 4]) / (float)msht.Height,
                        (mr[mrow + 1] + mr[mrow + 3]) / (float)msht.Width,
                        1f - mr[mrow + 2] / (float)msht.Height));
                WorldDraw.DrawTexture(rect, isht.Texture, uv, 0, 0, 0, 0, Color.white, nabelMaskOutMat);
            }
        }
    }
}
