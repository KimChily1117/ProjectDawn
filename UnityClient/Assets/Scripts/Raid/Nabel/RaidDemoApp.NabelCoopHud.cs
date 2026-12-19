using ProjectDawn.View;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool coopHudLoaded;

        void CoopPart(string id, Rect rect, float fill = 1)
        {
            if (!coopHudLoaded)
            {
                coopHudLoaded = true;
                var text = Resources.Load<TextAsset>("NabelCoopHud/manifest");

                if (text != null)
                {
                    foreach (var asset in JsonUtility.FromJson<BkDoc>(text.text).effects)
                    {
                        fx[asset.id] = asset;
                    }
                }
            }

            if (!fx.TryGetValue(id, out var e) || e.blendHint != "alpha")
            {
                return;
            }

            var s = GetSheet(e.resource, e.width, e.height, e.frames);

            if (s.Texture == null || s.Order.Length == 0)
            {
                return;
            }

            // Several UI parts share one texture. The cached sheet's rows belong to the
            // first loaded part; use this part's own atlas rectangle for the UVs.
            int r = 0;
            var f = e.frames;
            fill = Mathf.Clamp01(fill);

            if (fill <= 0 || f == null || f.Length < 7)
            {
                return;
            }

            GUI.color = Color.white;
            WorldDraw.DrawTextureWithTexCoords(
                new Rect(rect.x, rect.y, rect.width * fill, rect.height),
                s.Texture,
                new Rect(
                    (float)f[r + 1] / s.Width,
                    1f - (float)(f[r + 2] + f[r + 4]) / s.Height,
                    (float)f[r + 3] / s.Width * fill,
                    (float)f[r + 4] / s.Height));
        }

        void DrawNabelCoopHud()
        {
            // v133c (user: 아니마 비주얼 자체 제작): the Dawn room map and the arrow / ring cue are not drawn in Anima's patterns
            // 4.9 follow-up 5: the self-made room map box ("개인 조사실" / "보안 구역", 3 x 3 cells with player digits) is removed: the original raid
            //  minimap (minimapdungeon.xui, RaidDemoApp.UiMinimap.cs) shows the room and its party marks.
            bool anima = sim.NabelStage == 0;

            if (sim.NabelMechanicKind == 0)
            {
                var o = sim.NabelObjectives.FirstOrDefault(v => v.RoomId == ViewedRoom);

                if (o != null)
                {
                    CoopPart("animaui_four_sockets", new Rect(556, 240, 168, 60));

                    for (int i = 0; i < o.Progress; i++)
                    {
                        CoopPart("animaui_gold_dot", new Rect(572 + i * 36, 262, 24, 24));
                    }
                }
            }

            if (sim.NabelMechanicKind == 1 && !anima)
            {
                var o = sim.NabelObjectives.FirstOrDefault(v => v.Active && v.Id == sim.NabelMechanicProgress + 1);

                if (o != null)
                { // 4.9 follow-up 5: the self-made arrow glyph caption is removed (no original); the ring under the target stays
                    var p = sim.Players[net.LocalPlayerId];

                    if (p.Id == sim.NabelMechanicTargetId)
                    {
                        var view = GUI.matrix;
                        ApplyNabelCamera(NabelCombatZoom);
                        var at = ScreenPoint(o.Position);
                        bool correct = (p.Position - o.Position).magnitude < .8f;
                        TintTexture(ring, new Rect(at.x - 48, at.y - 24, 96, 48), correct ? Color.green : gold);
                        GUI.matrix = view;
                    }
                }
            }

            if (sim.NabelMechanicKind != 6)
            {
                return;
            }

            var q = sim.NabelCoop;
            bool self = q.QteActor == net.LocalPlayerId;

            // 4.9 follow-up 5: the QTE is the original customparryingui.xui over the actor (RaidDemoApp.UiRaidHud.cs, same view as the clear QTE).
            //  Removed (self-made, no original): the dark box, the instruction lines ("중앙에서 보라색 공격을 Tab 가드", "Space 연타!" ...) and the
            //  "보호막 n · n초" line.
            if (q.QtePhase != 1 && q.QtePhase != 2)
            {
                return;
            }

            PlayerState actor = null;

            for (int i = 0; i < sim.Players.Count; i++)
            {
                if (sim.Players[i].Id == q.QteActor)
                {
                    actor = sim.Players[i];
                    break;
                }
            }

            if (actor == null)
            {
                return;
            }

            var qview = GUI.matrix;
            ApplyNabelCamera(NabelCombatZoom);
            var qworld = ScreenPoint(actor.Position);
            var qat = (qview.inverse * GUI.matrix).MultiplyPoint3x4(new Vector3(qworld.x, qworld.y, 0));
            GUI.matrix = qview;

            if (UrReady)
            {
                StampUrQte(
                    qat,
                    q.QtePhase,
                    sim.NabelQteWindow / 100f,
                    RaidSimulation.NabelClearWindowWidth / 100f,
                    sim.NabelTimingCursor,
                    q.QtePhase == 2 ? q.QteProgress / (float)RaidSimulation.NabelClearGaugeMax : 1f,
                    self);
                return;
            }

            if (q.QtePhase == 1)
            {
                CoopPart("nabelui_bar_dark", new Rect(410, 260, 459, 15));
                float qw = RaidSimulation.NabelClearWindowWidth / 100f;
                WorldDraw.BeginGroup(new Rect(410 + 459 * sim.NabelQteWindow / 100f, 260, 459 * qw, 15));
                CoopPart("nabelui_bar_green", new Rect(0, 0, 459 * qw, 15));
                WorldDraw.EndGroup(); // v179: rr(30,60) % start, 30 % wide
                CoopPart("nabelui_cursor", new Rect(410 + 459 * sim.NabelTimingCursor - 16, 245, 33, 45));
            }
            else
            {
                CoopPart("nabelui_bar_small_dark", new Rect(410, 260, 459, 18));
                CoopPart("nabelui_bar_small_cyan", new Rect(410, 260, 459, 18), q.QteProgress / (float)RaidSimulation.NabelClearGaugeMax);
            }
        }
    }
}
