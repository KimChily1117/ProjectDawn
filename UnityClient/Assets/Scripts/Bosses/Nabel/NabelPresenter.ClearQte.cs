using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
          // v83 예정된 멸망 QTE (fire_clear_1 custom parrying appendage) -- original parts only (user: 자작 그림 금지):
          //  ui/monsterpattern/nabelui.img: 8 hex title plate 166x28, 0 dark track 153x5, 4 green 153x3 (window / gauge fill),
          //  2 round marker 23x23 (cursor below the track, footage 6:01); personalcast/keyboard.img 8 'space' cap 42x22.
          //  Scale: footage track 202 px at 1920 = 153 native x 1.32 -> 135 px in the 1280 window. Title text = footage strings.
          //  No original 'X' cap found yet: none is drawn (see audit).
            readonly System.Collections.Generic.Dictionary<string, Sheet> qk = new System.Collections.Generic.Dictionary<string, Sheet>();
            bool qkLoaded;

            void QtePart(int frame, Rect rect, float fillX = 1)
            { // nabelui.img frame via the shared CoopPart ids
                string[] ids =
                {
                    "nabelui_bar_dark",
                    "nabelui_bar_gold",
                    "nabelui_medallion_gray",
                    "nabelui_medallion_gold",
                    "nabelui_bar_green",
                    "nabelui_cursor",
                    "nabelui_bracket_left",
                    "nabelui_bracket_right",
                    "nabelui_blue_frame"
                };

                if (frame < ids.Length)
                {
                    A.CoopPart(ids[frame], rect, fillX);
                }
            }

            void DrawQteKey(int frame, Vector2 centre, float k)
            {
                if (!qkLoaded)
                {
                    qkLoaded = true;
                    var doc = Resources.Load<TextAsset>("QteKeys/manifest");

                    if (doc != null)
                    {
                        foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                        {
                            qk[e.id] = A.GetSheet(e.resource, e.width, e.height, e.frames);
                        }
                    }
                }

                Sheet s;
                int row;

                if (!qk.TryGetValue("qk_keys", out s) || s.Texture == null || !s.ByFrame.TryGetValue(frame, out row))
                {
                    return;
                }

                float w = s.Rows[row + 3] * k, h = s.Rows[row + 4] * k;
                DrawRow(
                    s,
                    row,
                    new Vector2(centre.x - w * .5f - s.Rows[row + 5] * k, centre.y - h * .5f - s.Rows[row + 6] * k),
                    0,
                    0,
                    k,
                    Color.white);
            }

            void DrawNabelClearQte()
            {
                int grabbed = A.sim.NabelClearGrabbed;

                if (grabbed < 0 || grabbed >= A.sim.Players.Count)
                {
                    return;
                }

                int phase = A.sim.NabelClearQtePhase;

                if (phase != 1 && phase != 2)
                {
                    return;
                }

                var p = A.sim.Players[grabbed];
                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);
                var world = A.ScreenPoint(p.Position);
                var at = (view.inverse * GUI.matrix).MultiplyPoint3x4(new Vector3(world.x, world.y, 0));
                GUI.matrix = view; // v141 frame coordinates (not raw screen pixels)
                if (A.UrReady)
                {
                    A.StampUrQte(
                        at,
                        phase,
                        A.sim.NabelClearQteWindow / 100f,
                        RaidSimulation.NabelClearWindowWidth / 100f,
                        A.sim.NabelClearCursor,
                        A.NabelClearGaugeShown() / RaidSimulation.NabelClearGaugeMax,
                        grabbed == A.net.LocalPlayerId);
                    return;
                } // 4.9 follow-up 5: customparryingui.xui in uGUI
                const float k = 135f / 153f;
                float W = 153 * k, x = at.x - W * .5f, y = at.y - 150;
                QtePart(8, new Rect(at.x - 83 * k, y - 30 * k, 166 * k, 28 * k));
                A.Label(
                    new Rect(at.x - 83 * k, y - 30 * k, 166 * k, 28 * k),
                    phase == 1 ? "나벨..!!" : "외면하지마, 떠올려!!",
                    11,
                    Color.white,
                    true,
                    TextAnchor.MiddleCenter);
                QtePart(0, new Rect(x, y, W, 5 * k));

                if (phase == 1)
                {
                    float g0 = A.sim.NabelClearQteWindow / 100f, gw = RaidSimulation.NabelClearWindowWidth / 100f;
                    WorldDraw.BeginGroup(new Rect(x + W * g0, y + 1 * k, W * gw, 3 * k));
                    QtePart(4, new Rect(0, 0, W * gw, 3 * k));
                    WorldDraw.EndGroup();
                    QtePart(2, new Rect(x + W * A.sim.NabelClearCursor - 11.5f * k, y + 5 * k, 23 * k, 23 * k));
                }
                else
                {
                    QtePart(
                        4,
                        new Rect(x, y + 1 * k, W, 3 * k),
                        A.NabelClearGaugeShown() / RaidSimulation.NabelClearGaugeMax); // 2026-11-21 local prediction (RaidDemoApp.ClearQteKeysQa.cs)
                }

                if (grabbed == A.net.LocalPlayerId && phase == 2)
                {
                    DrawQteKey(8, new Vector2(at.x, y + 44 * k), k * 1.32f);
                }

                // 2026-11-21: no original 'X' cap exists in keyboard.img (frames 0-7 arrows, 8-9 space) -> the user's fallback (2026-11-09 "임의 캡션 허용"):
                //  a plain caption in the space cap's place
                if (grabbed == A.net.LocalPlayerId && phase == 1)
                {
                    A.Label(
                        new Rect(at.x - 21 * k * 1.32f, y + 44 * k - 11 * k * 1.32f, 42 * k * 1.32f, 22 * k * 1.32f),
                        "X",
                        15,
                        Color.white,
                        true,
                        TextAnchor.MiddleCenter);
                }
            }
            // phase 5i: 29 lines moved to RaidDemoApp.NabelBots.cs
        }
    }
}
