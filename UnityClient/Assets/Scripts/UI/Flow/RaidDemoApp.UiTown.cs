using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // Phase 4.9: town notices on the Top UI layer, from the original data (Tools/ImportXuiUi.py group "town" -> Resources/UiTown):
    //  - area title: town/selecttown/town_title.xui (MainTitle deco 40 / SubTitle deco 16, white, outline) + DungeonTitleLine.img #0
    //    ([IMAGE POS] -227 40 at the TitleAnimation point 400,300). Names from the .twn: artificialgodraid.twn <14::The_Primeval_Boundary>
    //    "태초의 경계" / <14::The_Primeval_Boundary_sub> "ThePrimevalBoundary"; bakal_raid.twn <14::name_Bakal_Raid_GeonHwa_Mun> "건화문"
    //    (no sub name). The private Seria room is not a town of its own in the data: no title there.
    //  - loading illustration on a district arrival: the .twn [cutscene images] Map/CutScene/ArtificialGodRaid_Town.img #0 /
    //    GeonHwaMunGate.img #0 (1600 x 900, cover-fitted).
    //  - centre notice: ui/noticetext/noticetextwindow.xui -- no box, white outlined body (the hyperlink label at -400,-100 of the screen
    //    centre, 800 x 200) + the yellow sub line (255,221,105, deco 14). flowStatus sentences that have no original string are shown in
    //    this style unchanged (listed as NOT FOUND in the 4.9 doc); arrival / channel / district sentences become the area title.
    //  Fade / hold times are NOT FOUND (engine): 0.25 s in, 2.5 s hold, 0.6 s out (estimate, the arrival keeps its old 2.2 s timing).
    public sealed partial class RaidDemoApp
    {
        UiAtlas utAtlas;
        UiFactory utF;
        RectTransform utRoot, utTitle, utNotice;
        RawImage utLoading;
        CanvasGroup utTitleGroup, utNoticeGroup;
        Text utMain, utSub, utBody, utNoticeSub;
        float utTitleAt = -100, utNoticeAt = -100;
        string utStatusSeen;
        bool utTitlePending, utWasInTown;
        const float UtIn = .25f, UtHold = 2.5f, UtOut = .6f;
        static readonly float[] UtArrivalShots = { .1f, .4f, 1.2f, 1.85f, 2.05f };
        int utArrivalShot;

        bool EnsureUiTown()
        {
            if (utRoot != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (utAtlas == null)
            {
                utAtlas = UiAtlas.Load("UiTown/uitown");
            }

            if (utAtlas == null)
            {
                return false;
            }

            utF = new UiFactory(ui, utAtlas);
            utRoot = utF.Node(ui.Root(UiLayer.Top), "Town notices (phase 4.9)", 0, 0, 0, 0);
            UhStretch(utRoot);
            // loading illustration, cover-fitted (1600 x 900)
            utLoading = utF.Node(utRoot, "loading", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            utLoading.raycastTarget = false;
            utLoading.material = ui.GraphicMaterial;
            var lr = utLoading.rectTransform;
            lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(.5f, .5f);
            lr.anchoredPosition = Vector2.zero;
            var fit = utLoading.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1600f / 900f;
            UhShow(utLoading, false);
            // area title (town_title.xui in the 800 x 600 UI, centred)
            utTitle = utF.Node(utRoot, "town_title.xui", 0, 0, 800, 600);
            utTitle.anchorMin = utTitle.anchorMax = utTitle.pivot = new Vector2(.5f, .5f);
            utTitle.anchoredPosition = Vector2.zero;
            utTitleGroup = utTitle.gameObject.AddComponent<CanvasGroup>();
            utTitleGroup.blocksRaycasts = false;
            var title = XuiBuilder.Build(utF, utAtlas.Layout("town/selecttown/town_title.xui"), utTitle);
            utMain = title.Text("MainTitle");
            utSub = title.Text("SubTitle");
            var line = utAtlas.Piece("interface2/title/dungeontitle/dungeontitleline.img#0");

            if (line != null)
            {
                utF.Stretch(utTitle, "DungeonTitleLine", line.name, 400 - 227, 300 + 40, line.w, line.h);
            }

            UhShow(utTitle, false);
            // centre notice (noticetextwindow.xui: body label 800 x 200 at -400,-100 of the centre, sub at 100,30 of it)
            var layout = utAtlas.Layout("ui/noticetext/noticetextwindow.xui");
            utNotice = utF.Node(utRoot, "noticetextwindow.xui", 0, 0, 800, 200);
            utNotice.anchorMin = utNotice.anchorMax = new Vector2(.5f, .5f);
            utNotice.pivot = new Vector2(.5f, 1);
            utNotice.anchoredPosition = new Vector2(0, 100);
            utNoticeGroup = utNotice.gameObject.AddComponent<CanvasGroup>();
            utNoticeGroup.blocksRaycasts = false;
            int lineHeight = layout != null ? Mathf.RoundToInt(layout.AttrFloat(layout.Find("2"), "lineHeight", 24)) : 24;
            utBody = utF.Text(
                utNotice,
                "body",
                0,
                0,
                800,
                lineHeight,
                16,
                Color.white,
                true,
                1); // body font size: engine (NOT FOUND), 16 estimate
            int subAt = layout != null ? layout.Find("sub") : -1;
            utNoticeSub = utF.Text(utNotice, "sub", subAt >= 0
                ? layout.Nodes[subAt].x
                : 100, subAt >= 0 ? layout.Nodes[subAt].y : 30, 600, 20,
                14, subAt >= 0
                    ? layout.AttrColor(subAt, "TextColor", new Color32(255, 221, 105, 255))
                    : (Color)new Color32(255, 221, 105, 255), true, 1);
            UhShow(utNotice, false);
            ui.Adopt(utRoot.gameObject, UiLayer.Top);
            UhShow(utRoot, false);
            return true;
        }

        static float UtEnvelope(float t, float hold) => t < 0
            ? 0
            : t < UtIn ? t / UtIn : t < UtIn + hold ? 1 : Mathf.Clamp01(1 - (t - UtIn - hold) / UtOut);

        // The district title of the current town area (null = no original area name: the private Seria room).
        void TownTitleNames(out string main, out string sub)
        {
            main = sub = null;

            if (!flowPublic)
            {
                return;
            }

            if (flowVillage)
            {
                main = "아름골"; // 2026-12-11 <14::ForestOfAwakening_town> / <14::sub_ForestOfAwakening_Town> (Resources/VillageOfLight/villageoflight.json)
                sub = "Ahreum Valley";
            }
            else if (flowHendon)
            {
                main = "헨돈마이어"; // 2026-12-08 town/new_hendonmyre.twn name / sub name (Resources/HendonMyre/hendonmyre.json)
                sub = "HendonMyre";
            }
            else if (flowNabelDistrict)
            {
                main = "태초의 경계";
                sub = "ThePrimevalBoundary";
            } // <14::The_Primeval_Boundary> / _sub
            else
            {
                main = "건화문";                                                       // <14::name_Bakal_Raid_GeonHwa_Mun>
            }
        }

        void ShowTownTitle()
        {
            if (!EnsureUiTown())
            {
                return;
            }

            TownTitleNames(out var main, out var sub);

            if (main == null)
            {
                return;
            }

            utMain.text = main;
            utSub.text = sub ?? "";
            utTitleAt = Time.unscaledTime;
        }

        void ShowFlowNotice(string body, string sub = null)
        {
            if (!EnsureUiTown())
            {
                return;
            }

            utBody.text = body;
            utNoticeSub.text = sub ?? "";
            utNoticeAt = Time.unscaledTime;
        }

        // flowStatus sentences that the original shows as the area title instead of a sentence (arrival, channel move, district change),
        //  and the matching roster lines (the matching window already lists the members)
        static bool FlowStatusIsTitle(string s) =>
            s == "레이드를 마치고 마을로 돌아왔습니다." || s == "세리아방에 도착했습니다." || s == "던전 입구 · 1~12인 공격대 매칭" || s == "세리아방" ||
            s.StartsWith("채널 ") && s.EndsWith("로 이동했습니다.") || s.StartsWith("태초의 경계 · ") || s.StartsWith("기계혁명 전초기지 · ");

        static bool FlowStatusIsSilent(string s) => s.Length == 0 || s.StartsWith("공격대 ") && s.Contains("파티") || s.StartsWith("레이드 참가자 ");

        void UpdateUiNotice()
        {
            if (UiLayers == null)
            {
                return;
            }

            // flowStatus -> notice / title (town and matching screens; login / character select keep their own status lines)
            //  (the matching window shows its own status line: no centre notice over it)
            bool inTown = flowMode && (AtTown || AtMatching);

            if (inTown && !utWasInTown && !FlowStatusIsTitle(flowStatus ?? ""))
            {
                utStatusSeen = flowStatus; // a sentence left over from login /
            }

            utWasInTown = inTown;                                                                             //  character select is not news
            if (inTown && flowStatus != utStatusSeen)
            {
                utStatusSeen = flowStatus;
                var s = flowStatus ?? "";

                if (FlowStatusIsTitle(s))
                {
                    if (!TownArrivalActive)
                    {
                        ShowTownTitle();
                    }
                } // during an arrival the title rides on the illustration
                else if (!AtMatching && !FlowStatusIsSilent(s))
                {
                    ShowFlowNotice(s);
                }
            }

            if (utRoot == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            // district arrival: the original loading illustration over the old 2.2 s arrival timing, then the area title
            bool arrival = TownArrivalActive;
            float arrivalAlpha = 0;

            if (arrival)
            {
                var tex = flowVillage
                    ? VillageArrivalPicture() // 2026-12-11 the town's own .twn [cutscene images] (RaidDemoApp.VillageOfLight.cs)
                    : utAtlas.Big(townArrivalNabel ? "loading_nabel" : "loading_bakal");

                if (utLoading.texture != tex)
                {
                    utLoading.texture = tex;
                }

                float t = now - townArrivalAt;
                arrivalAlpha = Mathf.Clamp01(Mathf.Min(t / .25f, (2.2f - t) / .45f));
                utLoading.color = new Color(1, 1, 1, arrivalAlpha);
                // 2026-12-06 (user): the area title fades in and out TOGETHER with the illustration, over it (the title's own fade timing
                //  is engine-side, not in town_title.xui: NOT FOUND -> the illustration's 0.25 s in / 0.45 s out over the 2.2 s arrival)
                TownTitleNames(out var main, out var sub);

                if (main != null)
                {
                    if (utMain.text != main)
                    {
                        utMain.text = main;
                    }

                    if (utSub.text != (sub ?? ""))
                    {
                        utSub.text = sub ?? "";
                    }
                }
                else
                {
                    arrivalAlpha = -1; // no area name (Seria room): no title
                }

                utTitlePending = false;
                utTitleAt = -100;

                // QA (--flow-auto): a capture sequence across the fade (in / hold / out)
                if (flowAuto && utArrivalShot < UtArrivalShots.Length && t >= UtArrivalShots[utArrivalShot])
                {
                    Capture("town-arrival-" + (utArrivalShot++) + ".png");
                }
            }
            else if (!arrival && utArrivalShot > 0 && utArrivalShot < UtArrivalShots.Length)
            {
                utArrivalShot = UtArrivalShots.Length;
            }
            else if (utTitlePending)
            {
                utTitlePending = false;

                if (flowMode && AtTown)
                {
                    ShowTownTitle();
                }
            }

            UhShow(utLoading, arrival && utLoading.texture != null);
            float ta = arrival ? Mathf.Max(0, arrivalAlpha) : flowMode && (AtTown || AtMatching) ? UtEnvelope(now - utTitleAt, UtHold) : 0;
            utTitleGroup.alpha = ta;
            UhShow(utTitle, ta > 0);
            float na = flowMode && AtTown && !(farmShopOpen && boxItem != null) ? UtEnvelope(now - utNoticeAt, UtHold) : 0;
            utNoticeGroup.alpha = na;
            UhShow(utNotice, na > 0);
            UhShow(utRoot, arrival || ta > 0 || na > 0);
        }
    }
}
