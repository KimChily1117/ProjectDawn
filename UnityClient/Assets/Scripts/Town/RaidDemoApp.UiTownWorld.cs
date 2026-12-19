using System.Collections.Generic;
using ProjectDawn.UI;
using ProjectDawn.View;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // IMGUI 제거 B단계 (2026-12-08, 사용자: "IMGUI 다 제거해줬으면해.." → "B단계 바로 진행"): 마을 화면.
    //  마을 맵 자체는 원래부터 씬 카메라(flowCamera)가 그린다. 그 위에 OnGUI(FlowDrawTown)로 얹던 것을 옮긴다.
    //   - 나벨 구역 배경, 공용 구역 출구 포털 효과, 사람들 몸 → flowCamera가 다 그린 직후(Camera.onPostRender) 같은 화면에 ActorPass로.
    //   - 사람 이름 → Hud 레이어 맨 아래 uGUI Text (HUD·창 아래, 몸 위).
    //   - 세리아방 상인 이름 / 클릭 / 메뉴 / 대화 말풍선 → Window 레이어 uGUI (A단계의 UiHitArea 클릭).
    //  좌표는 예전 마을 IMGUI 그대로 1280 x 800 레터박스 공간(LetterboxMatrix)을 쓴다: 그 공간 크기의 틀을 화면 가운데 놓고 맞춰 줄인다.
    //  상점 창(DrawFarmShop)·장비/스킬 창·채널 창은 C단계(창), 스킬 HUD는 D단계라 아직 OnGUI.
    public sealed partial class RaidDemoApp
    {
        const float TwW = 1280, TwH = 800;
        RectTransform twBackRoot, twBackFrame, twFrontRoot, twFrontFrame, twHitLayer;
        readonly UcPool twBack = new UcPool(), twFront = new UcPool();
        readonly List<UiHitArea> twHits = new List<UiHitArea>();
        int twHitUsed, twStamp = -10;
        bool twBuilt, twShown, twHooked;
        GameObject twPassRoot;
        ActorPass twPass;

        // FlowDrawTown(OnGUI Repaint)이 찍는다. 다음 프레임의 카메라 렌더 / Update가 그걸 보고 그린다 (HUD uhStamp와 같은 방식).
        bool TwFresh => Time.frameCount - twStamp <= 2;

        bool EnsureUiTownWorld()
        {
            if (twBuilt)
            {
                return twBackRoot != null;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            twBuilt = true;
            ui.EnsureEventSystem();
            twBackRoot = UcRoot(ui.Root(UiLayer.Hud), "Town names (IMGUI 제거 B)");
            twBackFrame = TwFrameNode(twBackRoot);
            twBack.parent = UcStretchNode(twBackFrame, "pictures");
            twFrontRoot = UcRoot(ui.Root(UiLayer.Window), "Town NPC menu (IMGUI 제거 B)");
            twFrontFrame = TwFrameNode(twFrontRoot);
            twFront.parent = UcStretchNode(twFrontFrame, "pictures");
            twHitLayer = UcStretchNode(twFrontFrame, "click areas");
            ui.Adopt(twBackRoot.gameObject, UiLayer.Hud);
            ui.Adopt(twFrontRoot.gameObject, UiLayer.Window);
            twBackRoot.SetAsFirstSibling(); // HUD 아래
            twFrontRoot.SetAsFirstSibling(); // 다른 uGUI 창 아래
            UhShow(twBackRoot, false);
            UhShow(twFrontRoot, false);
            return true;
        }

        static RectTransform TwFrameNode(RectTransform parent)
        {
            var go = new GameObject("letterbox 1280x800", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(TwW, TwH);
            return rt;
        }

        // LetterboxMatrix와 같은 맞춤: 캔버스 크기 안에 1280 x 800을 비율 유지로 (늘리기도 함)
        static void TwFit(RectTransform root, RectTransform frame)
        {
            float w = root.rect.width, h = root.rect.height;
            float s = w > 0 && h > 0 ? Mathf.Min(w / TwW, h / TwH) : 1f;

            if (Mathf.Abs(frame.localScale.x - s) > .0001f)
            {
                frame.localScale = new Vector3(s, s, 1);
            }
        }

        // 마우스 위치 → 레터박스 좌표 (예전 IMGUI Event.mousePosition과 같은 공간)
        static Vector2 TwMouse()
        {
            float scale = Mathf.Min(Screen.width / TwW, Screen.height / TwH);
            float ox = (Screen.width - TwW * scale) * .5f, oy = (Screen.height - TwH * scale) * .5f;
            var m = Input.mousePosition;
            return new Vector2((m.x - ox) / scale, (Screen.height - m.y - oy) / scale);
        }

        // ---- Update: 이름표 / 상인 메뉴 ----
        void SyncUiTown()
        {
            bool visible = flowMode && TwFresh && flowCamera != null && !ClearCinematicActive;

            if (!visible)
            {
                if (twShown)
                {
                    twShown = false;
                    UhShow(twBackRoot, false);
                    UhShow(twFrontRoot, false);
                }

                return;
            }

            if (!EnsureUiTownWorld())
            {
                return;
            }

            if (!twHooked)
            {
                twHooked = true;
                Camera.onPostRender += TwPostRender;
            }

            if (!twShown)
            {
                twShown = true;
                UhShow(twBackRoot, true);
                UhShow(twFrontRoot, true);
            }

            TwFit(twBackRoot, twBackFrame);
            TwFit(twFrontRoot, twFrontFrame);
            twBack.used = twFront.used = 0;
            twHitUsed = 0;
            ucCur = twBack;
            TwPeopleNames();
            ucCur = twFront;
            TwFarmMerchant();
            UcHideRest(twBack);
            UcHideRest(twFront);

            for (int i = twHitUsed; i < twHits.Count; i++)
            {
                UhShow(twHits[i], false);
            }
        }

        void TwPeopleNames()
        {
            foreach (var p in flowPeople.Values)
            {
                Vector2 point;

                if (!TownPersonPoint(p, out point))
                {
                    continue;
                }

                UcText(
                    new Rect(point.x - 110, point.y - 155 * FlowTownZoom, 220, 24),
                    p.Name,
                    14,
                    p.ObjectId == flowMe?.ObjectId ? cyan : Color.white,
                    TextAnchor.MiddleCenter,
                    true);
            }
        }

        // 예전 DrawFlowPeople의 화면 위치 (레터박스 좌표). 세리아방에서는 자기만.
        bool TownPersonPoint(Google.Protobuf.Protocol.ObjectInfo p, out Vector2 point)
        {
            point = default(Vector2);

            if (flowCamera == null || p.PosInfo == null || (!flowPublic && p.ObjectId != flowMe?.ObjectId))
            {
                return false;
            }

            float scale = Mathf.Min(Screen.width / TwW, Screen.height / TwH);
            float ox = (Screen.width - TwW * scale) * .5f, oy = (Screen.height - TwH * scale) * .5f;
            var world = flowCamera.WorldToScreenPoint(new Vector3(p.PosInfo.PosX, p.PosInfo.PosY, 0));
            point = new Vector2((world.x - ox) / scale, (Screen.height - world.y - oy) / scale);
            return true;
        }

        // 예전 DrawFarmMerchant + DrawFarmNpcMenu (세리아방 상인 칠리맛초콜릿)
        void TwFarmMerchant()
        {
            if (!AtTown || flowBusy || flowPublic)
            {
                farmMenuOpen = false;
                farmTalk = null;
                return;
            }

            if (!farmMerchant
                || flowMe == null
                || !flowCamera
                || farmShopOpen
                || AnyWindow
                || channelOpen
                || townDestinationOpen
                || pauseMenu)
            {
                return;
            }

            bool enabled = !TownArrivalActive && !((skillWindow || hotkeyWindow) && UskPointerOver());
            bool down = Input.GetMouseButtonDown(0);
            var mouse = TwMouse();
            var bounds = farmMerchant.bounds;
            Vector2 top = FarmScreenPoint(bounds.max), bottom = FarmScreenPoint(bounds.min);
            var body = Rect.MinMaxRect(bottom.x, top.y, top.x, bottom.y);
            var nameTag = new Rect(body.center.x - 60, body.yMin + body.height * .22f - 24, 120, 20);
            UcText(nameTag, FarmNpcName, 13, Color.white, TextAnchor.MiddleCenter, true);

            if (farmTalk != null)
            {
                var talk = new Rect(body.center.x - 150, nameTag.y - 64, 300, 58);
                TwFill(talk, new Color(.03f, .04f, .06f, .92f));
                TwWrapText(new Rect(talk.x + 10, talk.y + 4, 280, 50), farmTalk, 12, Color.white);
                var talkHit = TwHit(talk, enabled);

                if (talkHit.TakeClick() > 0 || down && !talk.Contains(mouse))
                {
                    farmTalk = null;
                }
            }

            bool menuWasOpen = farmMenuOpen;

            if (farmMenuOpen)
            {
                TwFarmNpcMenu(enabled, down, mouse);
            }

            var bodyHit = TwHit(body, enabled && !menuWasOpen);
            var nameHit = TwHit(nameTag, enabled && !menuWasOpen);

            if (bodyHit.TakeClick() > 0 || nameHit.TakeClick() > 0)
            {
                farmMenuOpen = true;
                farmMenuAt = new Vector2(Mathf.Min(body.xMax + 4, TwW - 112), Mathf.Max(8, body.center.y - 40));
            }
        }

        void TwFarmNpcMenu(bool enabled, bool down, Vector2 mouse)
        {
            var head = new Rect(farmMenuAt.x, farmMenuAt.y, 100, 21);
            string[] rows = { "대화 신청", "상점", "세리아 상점" };
            string[] icons = { "popup_icon_npc_4", "popup_icon_npc_3", "popup_icon_npc_3" };
            var menu = new Rect(head.x, head.y, 100, 21 * (rows.Length + 1));

            if (down && !menu.Contains(mouse))
            {
                farmMenuOpen = false;
                return;
            }

            TwTex(head, NpcUi("popup_back_13"));
            UcText(new Rect(head.x + 4, head.y, 92, 21), FarmNpcName, 12, Color.white, TextAnchor.MiddleCenter, true);

            for (int i = 0; i < rows.Length; i++)
            {
                var r = new Rect(head.x, head.y + 21 * (i + 1), 100, 21);
                var hit = TwHit(r, enabled);
                bool hover = enabled && hit.Over;
                TwTex(r, NpcUi(hover ? "popup_back_14" : "popup_back_0"));
                var icon = NpcUi(icons[i]);

                if (icon)
                {
                    TwTex(new Rect(r.x + 3, r.y + 1, icon.width, icon.height), icon);
                }

                UcText(new Rect(r.x + 24, r.y, 74, 21), rows[i], 12, hover ? Color.white : originalText, TextAnchor.MiddleLeft);

                if (hit.TakeClick() > 0)
                {
                    farmMenuOpen = false;

                    if (i == 0)
                    {
                        farmTalk = "레이드를 클리어해서 모은 토큰으로 보급품을 살 수 있어요. 필요한 게 있으면 [상점]을 눌러요.";
                    }
                    else if (i == 2)
                    {
                        OpenShop();
                    }
                    else
                    {
                        OpenFarmShop(0);
                    }
                }
            }
        }

        void TwTex(Rect r, Texture2D t)
        {
            if (!t)
            {
                return;
            }

            var raw = UcNode<RawImage>();

            if (raw.texture != t)
            {
                raw.texture = t;
            }

            if (raw.uvRect != new Rect(0, 0, 1, 1))
            {
                raw.uvRect = new Rect(0, 0, 1, 1);
            }

            if (raw.color != Color.white)
            {
                raw.color = Color.white;
            }

            UcPlace(raw.rectTransform, r.x, r.y, r.width, r.height);
        }

        void TwFill(Rect r, Color c)
        {
            var raw = UcNode<RawImage>();

            if (raw.texture != Texture2D.whiteTexture)
            {
                raw.texture = Texture2D.whiteTexture;
            }

            if (raw.color != c)
            {
                raw.color = c;
            }

            UcPlace(raw.rectTransform, r.x, r.y, r.width, r.height);
        }

        void TwWrapText(Rect r, string text, int size, Color c)
        {
            UcText(r, text, size, c, TextAnchor.UpperLeft);
            var t = (Text)ucCur.nodes[ucCur.used - 1];

            if (t.horizontalOverflow != HorizontalWrapMode.Wrap)
            {
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }

        // A단계 UcHit과 같은 투명 클릭 영역 (마을 전용 풀)
        UiHitArea TwHit(Rect r, bool enabled)
        {
            UiHitArea h;

            if (twHitUsed < twHits.Count)
            {
                h = twHits[twHitUsed];
            }
            else
            {
                var go = new GameObject("click area", typeof(RectTransform));
                go.layer = twHitLayer.gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(twHitLayer, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                var img = go.AddComponent<Image>();
                img.color = Color.clear;
                img.material = UiLayers.GraphicMaterial;
                h = go.AddComponent<UiHitArea>();
                twHits.Add(h);
            }

            twHitUsed++;
            UhShow(h, true);
            UcPlace((RectTransform)h.transform, r.x, r.y, r.width, r.height);
            var graphic = h.GetComponent<Image>();

            if (graphic.raycastTarget != enabled)
            {
                graphic.raycastTarget = enabled;
            }

            if (!enabled)
            {
                h.Over = false;
                h.TakeClick();
            }

            return h;
        }

        // ---- flowCamera 렌더 직후: 배경 / 포털 / 몸 ----
        void TwPostRender(Camera cam)
        {
            if (this == null || cam == null || cam != flowCamera || !TwFresh || !flowMode)
            {
                return;
            }

            if (twPass == null)
            {
                if (twPassRoot != null)
                {
                    return; // 셰이더가 없어 만들지 못했음
                }

                twPassRoot = new GameObject("Town world pass (IMGUI 제거 B)");
                twPassRoot.transform.SetParent(transform, false);
                twPass = ActorPass.Create(
                    twPassRoot.transform,
                    ProjectDawn.App.AssetManager.LoadWorldShader("WorldAlpha"),
                    ProjectDawn.App.AssetManager.LoadCharacterPrefab,
                    "Town world pass",
                    "TOWN_BATCH");

                if (twPass == null)
                {
                    return;
                }
            }

            var savedMatrix = GUI.matrix;
            var savedColor = GUI.color;
            GUI.matrix = LetterboxMatrix();
            GUI.color = Color.white;
            WorldDraw.BeginOffGui(twPass);

            try
            {
                DrawNabelTownBackdrop();
                DrawTownWalkExit();
                DrawFlowPeople(true);
            }
            finally
            {
                WorldDraw.End(cam.targetTexture);
                GUI.matrix = savedMatrix;
                GUI.color = savedColor;
            }
        }

        void ReleaseUiTown()
        {
            if (twHooked)
            {
                twHooked = false;
                Camera.onPostRender -= TwPostRender;
            }
        }
    }
}
