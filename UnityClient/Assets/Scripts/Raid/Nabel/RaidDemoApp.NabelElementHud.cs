using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // v86 [TARGET CASTING] screen gauge (EX GAUGE MODE) from original parts (Resources/BossPatternGauge, Tools/ImportBossPatternGauge.py):
    //  face = Monster/MonsterFace.img 2528, bar = Interface2/Dungeon/BossPatternGauge.img frame 1 (background) + frame 2 (fill tinted by
    //  the ACT's [COLOR]); the bar fills left -> right over [TIME]. Layout measured on the original footage (nabel.mp4 5:58 / 6:17,
    //  1.78x): face box 23 x 21 at the left, bar from x 23 to 118 along the bottom, name centred above the bar; the gauge sits
    //  bottom-centre just above the skill HUD. The thin face border is an engine line (colour sampled from the footage).
    //  Replaces the self-drawn mode box / pattern caption (user: 자작 그림 금지).
    public sealed partial class RaidDemoApp
    {
        bool castGaugeLoaded;

        // 2: Fire_Main_2 sequence gauge. Its [NAME] string (type-8 id 16670955) is not resolved; "재해" is the pattern name shown by
        //  the reference video caption (user rule 2026-11-09: caption fallback when the original text cannot be read).
        // 3: Fire_Main_0 gauge ([NAME] id 33695395, unresolved) -> "죽음의 안식" by the same caption rule.
        static string NabelCastNameText(int id) => id == 1 ? "예정된 멸망" : id == 2 ? "재해" : id == 3 ? "죽음의 안식" : "";

        void DrawNabelElementHud()
        {
            NabelView.DrawNabelWeatherSlot(); // 2026-11-21 Nabel phase-1 weather slot (RaidDemoApp.NabelWeather.cs)
            if (sim != null && sim.IsNabel)
            {
                ProtoView.DrawProtoOlCastGauge();
                ProtoView.DrawProtoSdGroggyGauge();
                ProtoView.DrawProtoFzHud();
                ProtoView.DrawProtoTcHud();
            } // v205 Tower_Calling NUMBERSET + TARGET CASTING (RaidDemoApp.ProtoTowerCalling.cs) // v204 Frenzy NUMBERSET + TARGET CASTING (RaidDemoApp.ProtoFrenzy.cs) // v202 the prototype's Overload TARGET CASTING gauge (RaidDemoApp.ProtoOverload.cs); v203 Sword_Dance Groggy's 10 s gauge (RaidDemoApp.ProtoSwordDance.cs)
            if (sim == null || !sim.IsNabel || sim.NabelCastStartTick < 0)
            {
                return;
            }

            float t = (sim.TickIndex - sim.NabelCastStartTick) / (float)Mathf.Max(1, sim.NabelCastTicks);

            if (t < 0 || t > 1)
            {
                return;
            }

            if (!castGaugeLoaded)
            {
                castGaugeLoaded = true;
                var doc = Resources.Load<TextAsset>("BossPatternGauge/manifest");

                if (doc != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                    {
                        fx[e.id] = e;
                    }
                }
            }

            var col = new Color32((byte)(sim.NabelCastColor >> 16), (byte)(sim.NabelCastColor >> 8), (byte)sim.NabelCastColor, 255);

            if ((sim.NabelCastColor >> 24 & 1) != 0)
            {
                t = 1 - t; // [REVERSE GAUGE]
            }

            DrawSourceScreenGauge(3528, t, col, NabelCastNameText(sim.NabelCastName));
        }

        // The [TARGET CASTING] [SCREEN GAUGE] 1 [EX GAUGE MODE] gauge: face (MonsterFace.img frame, stored as 1000 + frame),
        //  bar background / fill of bosspatterngauge.img, the fill tinted by the ACT's [COLOR]. Returns the gauge's top-left.
        Vector2 DrawSourceScreenGauge(int faceFrame, float t, Color32 col, string name)
        {
            if (!castGaugeLoaded)
            {
                castGaugeLoaded = true;
                var doc = Resources.Load<TextAsset>("BossPatternGauge/manifest");

                if (doc != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                    {
                        fx[e.id] = e;
                    }
                }
            }

            const float k = 1280f / 1067f;
            float w = 118 * k, x = 640 - w * .5f, bottom = 620, faceH = 21 * k, faceW = 23 * k, top = bottom - faceH;
            var origin = new Vector2(x, top);

            if (UrReady)
            {
                StampUrGauge(faceFrame, t, col, name);
                return origin;
            } // 4.9 follow-up 5: uGUI (RaidDemoApp.UiRaidHud.cs); the IMGUI below is the pre-uGUI fallback
            BkEffect fxe;

            if (!fx.TryGetValue("bpg_parts", out fxe))
            {
                return origin;
            }

            var s = GetSheet(fxe.resource, fxe.width, fxe.height, fxe.frames);

            if (s.Texture == null)
            {
                return origin;
            }

            int face, bg, fill;

            if (!s.ByFrame.TryGetValue(faceFrame, out face) || !s.ByFrame.TryGetValue(1, out bg) || !s.ByFrame.TryGetValue(2, out fill))
            {
                return origin;
            }

            // face (24 x 24 source drawn inside the 23 x 21 box) with the 1 px line seen in the footage
            Fill(new Rect(x, top, faceW, faceH), Color.black);
            var r = s.Rows;
            WorldDraw.DrawTextureWithTexCoords(
                new Rect(x + k, top + k, faceW - 2 * k, faceH - 2 * k),
                s.Texture,
                new Rect(
                    r[face + 1] / (float)s.Width,
                    1f - (r[face + 2] + r[face + 4] - 1.5f) / s.Height,
                    r[face + 3] / (float)s.Width,
                    (r[face + 4] - 3f) / s.Height));
            Outline(new Rect(x, top, faceW, faceH), new Color32(104, 96, 62, 255), 1);
            float barX = x + faceW, barW = w - faceW, barH = 10 * k * (barW / (88 * k)), barY = bottom - barH;
            float bk = barW / 88f;
            DrawRow(s, bg, new Vector2(barX, barY), 0, 0, bk, Color.white);
            WorldDraw.BeginGroup(new Rect(barX + bk, barY + bk, 86 * bk * Mathf.Clamp01(t), 8 * bk));
            DrawRow(s, fill, new Vector2(-bk, -bk), 0, 0, bk, col);
            WorldDraw.EndGroup();

            if (!string.IsNullOrEmpty(name))
            {
                Label(new Rect(barX, top - 4, barW, barY - top + 4), name, 13, Color.white, true, TextAnchor.MiddleCenter);
            }

            return origin;
        }
    }
}
