using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        float townArrivalAt = -10;
        bool townArrivalNabel;
        Texture2D[] townArrivalArt = new Texture2D[2];
        bool[] townArrivalLoaded = new bool[2];
        bool TownArrivalActive => flowMode && AtTown && Time.unscaledTime - townArrivalAt < 2.2f;

        void BeginTownArrival(bool nabel)
        {
            townArrivalNabel = nabel;
            townArrivalAt = Time.unscaledTime;
            int i = nabel ? 1 : 0;

            if (!townArrivalLoaded[i])
            {
                townArrivalLoaded[i] = true;
                townArrivalArt[i] = LoadAtlas("TownArrival/" + (nabel ? "nabel" : "bakal"));
            }
        }

        void DrawTownArrival()
        {
            if (!TownArrivalActive)
            {
                return;
            }

            // phase 4.9: the original loading illustration + area title on the Top UI layer (RaidDemoApp.UiTown.cs) replace this self-made card
            //  (dark fill, "기계혁명 전초기지" / "인공신 나벨 · 아니마 · 엘디르" / "기계 혁명 : 바칼 레이드" captions, half-transparent band)
            if (EnsureUiTown())
            {
                return;
            }

            float t = Time.unscaledTime - townArrivalAt;
            float alpha = Mathf.Clamp01(Mathf.Min(t / .25f, (2.2f - t) / .45f));
            Fill(new Rect(0, 0, 1280, 800), new Color(.015f, .025f, .06f, .97f * alpha));
            var art = townArrivalArt[townArrivalNabel ? 1 : 0];

            if (art != null)
            {
                GUI.color = new Color(1, 1, 1, alpha);
                WorldDraw.DrawTexture(new Rect(0, 0, 1280, 800), art, ScaleMode.ScaleAndCrop);
                GUI.color = Color.white;
            }

            Fill(new Rect(0, 525, 1280, 180), new Color(0, 0, 0, .62f * alpha));
            Label(
                new Rect(160, 553, 960, 64),
                townArrivalNabel ? "태초의 경계" : "기계혁명 전초기지",
                44,
                WithAlpha(gold, alpha),
                true,
                TextAnchor.MiddleCenter);
            Label(
                new Rect(160, 630, 960, 30),
                townArrivalNabel ? "인공신 나벨 · 아니마 · 엘디르" : "기계 혁명 : 바칼 레이드",
                19,
                WithAlpha(Color.white, alpha),
                false,
                TextAnchor.MiddleCenter);
        }
    }
}
