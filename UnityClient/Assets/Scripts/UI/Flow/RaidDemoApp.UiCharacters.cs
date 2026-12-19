using System;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.App;
using ProjectDawn.UI;
using ProjectDawn.View;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // IMGUI 제거 A단계 (2026-12-08, 사용자 "IMGUI 다 제거해줬으면해", A = 캐릭터 선택부터):
    // 캐릭터 선택 / 생성 / 이름 입력 화면을 IMGUI(OnGUI) 대신 uGUI + GameObject로 그린다. 그림, 좌표, 버튼 규칙은 예전 IMGUI 코드
    // (RaidDemoApp.Characters.cs의 DrawPcSelect / DrawPcCreate / DrawPcNamePopup)와 같다. 원본 근거는 그 파일 머리 주석 참고.
    //
    // 화면 구성 (아래에서 위 순서)
    //  1. Hud 레이어 "뒤판": 검은 바탕 + 원본 배경, 슬롯 틀, 마법진, 생성 화면 배경 / 일러스트 / 영상
    //  2. 캐릭터: 전투와 같은 ActorPass(CharacterView GameObject)로 그린다. OnGUI 밖(LateUpdate), Hud 레이어가 그려진 직후
    //     그 레이어 텍스처 위에 얹는다(UiManager.LayerRendered). 그래서 뒤판 위, 앞판 아래에 온다.
    //  3. Window 레이어 "앞판": 이름, 직업명, 아래 막대, 버튼, 이름 입력 창
    //
    // 좌표: 원본 xui 공간 1067 x 600 (예전과 같은 숫자). 이 공간을 화면 가운데에 놓고, 캔버스 폭이 모자라면(16:9보다 좁은 화면) 줄인다.
    //  예전 IMGUI는 1280 x 800 틀 안에 넣어서 16:9 화면에서도 위아래 검은 띠가 있었는데, 이제는 16:9 화면을 꽉 채운다.
    //
    // 만드는 방식: 예전 IMGUI 코드를 거의 그대로 옮기려고, 매 프레임 "그림 / 글자 / 클릭 영역"을 호출 순서대로 노드 풀에서 꺼내 쓴다.
    //  같은 화면이면 같은 순서로 불리므로 노드가 그대로 재사용되고, 바뀐 값만 다시 설정된다. 이번 프레임에 안 쓴 노드는 숨긴다.
    public sealed partial class RaidDemoApp
    {
        // ---- 뼈대 ----
        RectTransform ucBackRoot, ucFrontRoot, ucBackFrame, ucFrontFrame, ucHitLayer, ucInputLayer;
        bool ucFailed, ucShown;
        Material ucAlphaOne;
        GameObject ucPassRoot;
        ActorPass ucPass;
        bool ucPassWarned;

        // 호출 순서대로 쓰는 노드 풀 (한 레이어에 하나)
        sealed class UcPool
        {
            public RectTransform parent;
            public readonly List<Graphic> nodes = new List<Graphic>();
            public int used;
        }

        readonly UcPool ucBack = new UcPool(), ucFront = new UcPool();
        UcPool ucCur;
        readonly List<UiHitArea> ucHits = new List<UiHitArea>();
        int ucHitUsed;
        InputField ucName;
        bool ucNameWasShown;
        readonly Dictionary<int, UnityEngine.Sprite> ucSprites = new Dictionary<int, UnityEngine.Sprite>();
        static readonly Vector3[] ucCorners = new Vector3[4];

        // 이번 프레임에 그릴 캐릭터 (Hud 레이어가 그려진 뒤 ActorPass로 그린다)
        struct UcActor
        {
            public CharacterJob job;
            public Vector2 foot;
            public float scale;
            public string look;
            public bool creation; // 생성 화면의 큰 캐릭터 (외형 없이 기본 모습)
        }

        readonly List<UcActor> ucActors = new List<UcActor>();

        bool UcTyping => ucName != null && ucName.isFocused;

        bool EnsureUiCharacters()
        {
            if (ucBackRoot != null)
            {
                return true;
            }

            if (ucFailed)
            {
                return false;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            PcUiLoad();
            ui.EnsureEventSystem();

            ucBackRoot = UcRoot(ui.Root(UiLayer.Hud), "Character select back (IMGUI 제거 A)");
            var black = UcStretchNode(ucBackRoot, "black backing").gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            ucBackFrame = UcFrameNode(ucBackRoot, "xui 1067x600");
            ucBack.parent = UcStretchNode(ucBackFrame, "pictures");

            ucFrontRoot = UcRoot(ui.Root(UiLayer.Window), "Character select front (IMGUI 제거 A)");
            ucFrontFrame = UcFrameNode(ucFrontRoot, "xui 1067x600");
            ucFront.parent = UcStretchNode(ucFrontFrame, "pictures");
            ucHitLayer = UcStretchNode(ucFrontFrame, "click areas");
            ucInputLayer = UcStretchNode(ucFrontFrame, "input");

            ui.Adopt(ucBackRoot.gameObject, UiLayer.Hud);
            ui.Adopt(ucFrontRoot.gameObject, UiLayer.Window);
            ucBackRoot.SetAsFirstSibling(); // 흐름 알림/경고(UiFlow)가 항상 위에 오도록 맨 아래에 둔다
            ucFrontRoot.SetAsFirstSibling();
            ui.LayerRendered += UcLayerRendered;

            var alphaOne = Resources.Load<Shader>("Shaders/LayerAlphaOne");

            if (alphaOne != null && alphaOne.isSupported)
            {
                ucAlphaOne = new Material(alphaOne) { hideFlags = HideFlags.HideAndDontSave };
            }

            UhShow(ucBackRoot, false);
            UhShow(ucFrontRoot, false);
            FlowRecord("UiCharactersBuilt");
            return true;
        }

        static RectTransform UcRoot(RectTransform layerRoot, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layerRoot.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(layerRoot, false);
            UhStretch(rt);
            return rt;
        }

        static RectTransform UcStretchNode(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            UhStretch(rt);
            return rt;
        }

        // 원본 xui 공간(1067 x 600)을 화면 가운데에 놓는 틀. 크기는 UcFit이 매 프레임 맞춘다.
        static RectTransform UcFrameNode(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(PcUiW, PcUiH);
            return rt;
        }

        // 캔버스(높이 600 고정)의 폭이 1067보다 좁으면 틀 전체를 줄여서 넣는다.
        static void UcFit(RectTransform root, RectTransform frame)
        {
            float w = root.rect.width, h = root.rect.height;
            float s = w > 0 && h > 0 ? Mathf.Min(1f, w / PcUiW, h / PcUiH) : 1f;

            if (Mathf.Abs(frame.localScale.x - s) > .0001f)
            {
                frame.localScale = new Vector3(s, s, 1);
            }
        }

        // ---- 매 프레임 (Update에서): 화면 상태를 노드에 옮긴다 ----
        void SyncUiCharacters(bool visible)
        {
            if (!visible)
            {
                if (ucShown)
                {
                    ucShown = false;
                    UhShow(ucBackRoot, false);
                    UhShow(ucFrontRoot, false);
                    ucActors.Clear();
                    UcReleasePass();
                }

                return;
            }

            if (!EnsureUiCharacters())
            {
                return;
            }

            if (!ucShown)
            {
                ucShown = true;
                UhShow(ucBackRoot, true);
                UhShow(ucFrontRoot, true);
            }

            UcFit(ucBackRoot, ucBackFrame);
            UcFit(ucFrontRoot, ucFrontFrame);
            ucBack.used = ucFront.used = 0;
            ucHitUsed = 0;
            ucActors.Clear();
            bool nameShown = false;

            if (pcScreen == 0)
            {
                UcSelect();
            }
            else
            {
                UcCreate();
            }

            if (pcNamePopup)
            {
                UcNamePopup();
                nameShown = true;
            }

            UcShowName(nameShown);
            UcHideRest(ucBack);
            UcHideRest(ucFront);

            for (int i = ucHitUsed; i < ucHits.Count; i++)
            {
                UhShow(ucHits[i], false);
            }

            UcKeys();
        }

        // ---- 노드 풀 ----
        T UcNode<T>() where T : Graphic
        {
            var pool = ucCur;
            Graphic g = pool.used < pool.nodes.Count ? pool.nodes[pool.used] : null;

            if (g != null && !(g is T))
            {
                Destroy(g.gameObject);
                g = null;
            }

            if (g == null)
            {
                var go = new GameObject(typeof(T).Name, typeof(RectTransform));
                go.layer = pool.parent.gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(pool.parent, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                g = go.AddComponent<T>();
                g.raycastTarget = false;
                g.material = UiLayers.GraphicMaterial;

                if (pool.used < pool.nodes.Count)
                {
                    pool.nodes[pool.used] = g;
                }
                else
                {
                    pool.nodes.Add(g);
                }
            }

            if (g.transform.GetSiblingIndex() != pool.used)
            {
                g.transform.SetSiblingIndex(pool.used);
            }

            if (!g.gameObject.activeSelf)
            {
                g.gameObject.SetActive(true);
            }

            pool.used++;
            return (T)g;
        }

        static void UcHideRest(UcPool pool)
        {
            for (int i = pool.used; i < pool.nodes.Count; i++)
            {
                if (pool.nodes[i] != null && pool.nodes[i].gameObject.activeSelf)
                {
                    pool.nodes[i].gameObject.SetActive(false);
                }
            }
        }

        // xui 좌표(왼쪽 위 원점, y 아래로) 그대로 놓는다
        static void UcPlace(RectTransform rt, float x, float y, float w, float h)
        {
            var pos = new Vector2(x, -y);
            var size = new Vector2(w, h);

            if (rt.anchoredPosition != pos)
            {
                rt.anchoredPosition = pos;
            }

            if (rt.sizeDelta != size)
            {
                rt.sizeDelta = size;
            }
        }

        // 원본 조각 한 장의 Sprite (border: 9분할 버튼용 6 px, 그 외 0)
        UnityEngine.Sprite UcSprite(int g, int i, bool nine)
        {
            int key = (g * 1000 + i) * 2 + (nine ? 1 : 0);
            UnityEngine.Sprite s;

            if (ucSprites.TryGetValue(key, out s))
            {
                return s;
            }

            var p = PcUiPieceOf(g, i);

            if (p != null)
            {
                var t = p.tex;
                s = UnityEngine.Sprite.Create(
                    t,
                    new Rect(0, 0, t.width, t.height),
                    new Vector2(.5f, .5f),
                    1,
                    0,
                    SpriteMeshType.FullRect,
                    nine ? pcUiNineBorder : Vector4.zero);
                s.name = pcUiGroups[g] + "/" + i.ToString("000");
            }

            ucSprites[key] = s;
            return s;
        }

        // 예전 PcUiDraw: 원본 조각을 xui Pos + IMG 캔버스 오프셋에, 원래 크기로
        void UcPic(int g, int i, float x, float y)
        {
            var p = PcUiPieceOf(g, i);

            if (p == null)
            {
                return;
            }

            var img = UcNode<Image>();
            var sprite = UcSprite(g, i, false);

            if (img.sprite != sprite)
            {
                img.sprite = sprite;
            }

            if (img.type != Image.Type.Simple)
            {
                img.type = Image.Type.Simple;
            }

            if (img.color != Color.white)
            {
                img.color = Color.white;
            }

            UcPlace(img.rectTransform, x + p.x, y + p.y, p.w, p.h);
        }

        // 예전 PcUiNine: NinePatch_Resource.img 조각을 r 크기로 9분할
        void UcNine(int i, Rect r)
        {
            if (PcUiPieceOf(pcgNine, i) == null)
            {
                return;
            }

            var img = UcNode<Image>();
            var sprite = UcSprite(pcgNine, i, true);

            if (img.sprite != sprite)
            {
                img.sprite = sprite;
            }

            if (img.type != Image.Type.Sliced)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 100; // Sprite 1 px = 1 단위, 캔버스 기준 100: 테두리 6 px이 그대로 6 px
            }

            if (img.color != Color.white)
            {
                img.color = Color.white;
            }

            UcPlace(img.rectTransform, r.x, r.y, r.width, r.height);
        }

        // 예전 PcUiClip: 임의 텍스처(영상, 신규 직업 생성 그림)를 r에, 1067 x 600 창 밖은 잘라서
        void UcRaw(Texture tex, Rect r)
        {
            if (tex == null || r.width <= 0 || r.height <= 0)
            {
                return;
            }

            var c = Rect.MinMaxRect(Mathf.Max(r.xMin, 0), Mathf.Max(r.yMin, 0), Mathf.Min(r.xMax, PcUiW), Mathf.Min(r.yMax, PcUiH));

            if (c.width <= 0 || c.height <= 0)
            {
                return;
            }

            var raw = UcNode<RawImage>();

            if (raw.texture != tex)
            {
                raw.texture = tex;
            }

            var uv = new Rect((c.xMin - r.xMin) / r.width, 1f - (c.yMax - r.yMin) / r.height, c.width / r.width, c.height / r.height);

            if (raw.uvRect != uv)
            {
                raw.uvRect = uv;
            }

            UcPlace(raw.rectTransform, c.x, c.y, c.width, c.height);
        }

        // 예전 PcUiText: r 안에 정렬해서 한 줄
        void UcText(Rect r, string text, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = UcNode<Text>();

            if (t.font == null)
            {
                t.font = font != null ? font : UiLayers.Font;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.supportRichText = false;
            }

            t.text = text ?? "";
            t.fontSize = size;
            t.alignment = a;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;

            if (t.color != c)
            {
                t.color = c;
            }

            UcPlace(t.rectTransform, r.x, r.y, r.width, r.height);
        }

        // 보이지 않는 클릭 영역. 돌려준 UiHitArea의 Over / TakeClick으로 hover와 클릭을 본다.
        UiHitArea UcHit(Rect r, bool enabled)
        {
            UiHitArea h;

            if (ucHitUsed < ucHits.Count)
            {
                h = ucHits[ucHitUsed];
            }
            else
            {
                var go = new GameObject("click area", typeof(RectTransform));
                go.layer = ucHitLayer.gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(ucHitLayer, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                var img = go.AddComponent<Image>();
                img.color = Color.clear;
                img.material = UiLayers.GraphicMaterial;
                h = go.AddComponent<UiHitArea>();
                ucHits.Add(h);
            }

            ucHitUsed++;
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

        bool UcHover(UiHitArea h) => h != null && h.Over;

        static bool UcPressed => Input.GetMouseButton(0);

        // CNButton on NinePatch_Resource.img: Up / Over / Down / Disable
        bool UcNineButton(Rect r, int up, int over, int down, int disable, bool enabled)
        {
            var h = UcHit(r, enabled);
            bool hover = enabled && UcHover(h);
            UcNine(!enabled ? disable : hover && UcPressed ? down : hover ? over : up, r);
            return enabled && h.TakeClick() > 0;
        }

        // CNButton on any other img at native size (page arrows)
        bool UcImageButton(int g, float x, float y, float w, float h, int up, int over, int down, int disable, bool enabled)
        {
            var hit = UcHit(new Rect(x, y, w, h), enabled);
            bool hover = enabled && UcHover(hit);
            UcPic(g, !enabled ? disable : hover && UcPressed ? down : hover ? over : up, x, y);
            return enabled && hit.TakeClick() > 0;
        }

        // 76 x 24 NinePatch_Resource.img 0..3 button with its Common/AddImg/AddImg.img icon
        bool UcSmallButton(float x, float y, int icon, string text, bool enabled)
        {
            var r = new Rect(x, y, 76, 24);
            bool click = UcNineButton(r, 0, 1, 2, 3, enabled);
            UcPic(pcgAddImg, icon == 24 && !enabled ? 25 : icon, x + 5, y + 4);
            UcText(new Rect(x + 21, y, 52, 24), text, 11, enabled ? pcUiText : pcUiDim, TextAnchor.MiddleLeft);
            return click;
        }

        void UcActorAt(CharacterJob job, Vector2 foot, float scale, string look, bool creation)
        {
            ucActors.Add(new UcActor { job = job, foot = foot, scale = scale, look = look, creation = creation });
        }

        // ---- 선택 화면 (selectcharacterver2) ----
        void UcSelect()
        {
            ucCur = ucBack;
            UcPic(pcgSelectBg, 0, 0, 0); // selectcharacterver2.etc background 0 = background_large.img #0
            int count = Mathf.Min(4, flowCharacters.Count);

            if (pcSelectedSlot >= count)
            {
                pcSelectedSlot = Mathf.Max(0, count - 1);
            }

            float ux = pcUnderX;

            for (int i = 0; i < 4; i++)
            {
                float x = ux + pcSelectSlotX[i], y = pcSelectSlotY;
                var r = new Rect(x, y, 130, 212);
                var hit = UcHit(r, !pcNamePopup && i <= count);
                bool hover = UcHover(hit) && !pcNamePopup;
                int clicks = hit.TakeClick();
                ucCur = ucBack;

                if (i >= count)
                {
                    UcPic(pcgSelect, 4, x, y); // empty slot

                    if (i == count)
                    {
                        UcPic(pcgSelect, 23, x, y);

                        if (hover)
                        {
                            UcPic(pcgSelect, 1, x, y);
                        }

                        if (!pcNamePopup && clicks > 0)
                        {
                            PcOpenCreate();
                        }
                    } // '+' new character

                    continue;
                }

                var c = flowCharacters[i];
                bool selected = i == pcSelectedSlot;

                if (selected)
                {
                    UcPic(pcgSelect, 2, x, y);
                }
                else if (hover)
                {
                    UcPic(pcgSelect, 1, x, y);
                }

                UcPic(pcgSelect, selected ? 11 : 10, x, y); // magic circle (MagicCircleOn_01.ani uses #11)
                var job = (CharacterJob)c.Job;
                UcActorAt(job, new Vector2(x + 65, y + 152), 1f, c.Appearance, false);
                ucCur = ucFront;
                UcText(new Rect(x, y + 180, 130, 14), c.Name, 12, selected ? pcUiGold : Color.white, TextAnchor.MiddleCenter, true);
                UcText(new Rect(x, y + 195, 130, 12), JobName(job), 11, pcUiText, TextAnchor.MiddleCenter);

                if (!pcNamePopup && clicks > 0)
                {
                    pcSelectedSlot = i;

                    if (clicks >= 2)
                    {
                        FlowEnter(c.Name);
                    }
                }
            }

            // selectcharacterunder.xui
            ucCur = ucFront;
            UcPic(pcgSelect, 22, ux - 94, 546);
            float px = ux + 344, py = 440; // BTN_Page: one page (4 characters at most)
            UcPic(pcgSelect, 31, px - 29, py - 12);
            UcImageButton(pcgSelect, px - 14, py + 6, 18, 18, 32, 33, 34, 35, false);
            UcImageButton(pcgSelect, px - 14 + 128, py + 6, 18, 18, 36, 37, 38, 39, false);
            UcPic(pcgSelect, 27, px + 38, py - 5);
            UcText(new Rect(px + 38, py - 5, 28, 28), "1", 11, Color.white, TextAnchor.MiddleCenter);
            bool popupOpen = pcNamePopup;
            // GameStart (no Pos in the xui: engine placed, 미확인) -- centred on the bottom bar
            var start = new Rect((PcUiW - 170) * .5f, 549, 170, 47);

            if (UcNineButton(start, 24, 25, 26, 27, count > 0 && !popupOpen))
            {
                FlowEnter(flowCharacters[pcSelectedSlot].Name);
            }

            UcText(new Rect(start.x, start.y + 4, 170, 24), "게임시작", 17, count > 0 ? pcUiGold : pcUiDim, TextAnchor.MiddleCenter, true);
            UcText(new Rect(start.x + 5, start.y + 29, 160, 11), "(Space)", 11, pcUiText, TextAnchor.MiddleCenter);
            UcSmallButton(ux + 15, 561, 72, "채널선택", false);

            var logout = new Rect(ux + 96, 561, 76, 24);
            bool canLogout = AtCharacters && !popupOpen && !flowBusy && !pauseMenu;
            if (UcNineButton(logout, 0, 1, 2, 3, canLogout))
            {
                EscLogout();
                return;
            }
            UcText(logout, "로그아웃", 11, canLogout ? pcUiText : pcUiDim, TextAnchor.MiddleCenter);

            if (UcSmallButton(ux + 547, 561, 24, "캐릭터 생성", count < 4 && !popupOpen))
            {
                PcOpenCreate();
            }

            UcSmallButton(ux + 628, 561, 50, "캐릭터 삭제", false);

            if (UcSmallButton(ux + 709, 561, 100, "게임종료", !popupOpen))
            {
                Application.Quit();
            }
        }

        // ---- 생성 화면 (charactercreatever2) ----
        void UcCreate()
        {
            const float root = 25f; // mainwindow.xui IControl root Pos 25,0
            bool muse = pcCreateJob == 16;
            bool imported = IsImportedJob(creationJob);
            ucCur = ucBack;

            if (imported)
            {
                UcCreationArt("back", 0, root - 25, 0);
            }
            else
            {
                UcPic(pcgBackground, muse ? 16 : 0, root - 25, 0); // CharacterBackground.img #job (미확인: job = frame)
            }

            UcPic(pcgDumi, 0, root + 494, 0); // charcterillust_back

            if (pcScreen == 1)
            {
                if (imported)
                {
                    UcActorAt(creationJob, new Vector2(root + 660, 420), 2.6f, null, true);
                }
                else if (pcIllustVideo != null && pcIllustVideo.clip != null && pcIllustVideo.isPlaying && pcIllustVideo.frame >= 0)
                {
                    UcRaw(pcIllustTexture, new Rect(root + 45, 0, 1067, 600));
                }

                ucCur = ucFront;
                UcPic(pcgMain, 0, root, 407);
                UcCreateJobs(root);
            }
            else
            {
                if (imported)
                {
                    UcCreationArt("illust", Mathf.Clamp(pcStage - 1, 0, 2), root - 266, 0);
                }
                else
                {
                    int frame = muse ? pcMuseIllust[pcStage - 1] : pcBerserkerIllust[pcStage - 1];
                    // Older content bundles only contain the first Muse illustration.
                    if (muse && PcUiPieceOf(pcgIllust, frame) == null) frame = pcMuseIllust[0];
                    UcPic(pcgIllust, frame, root - 266, 0);
                }

                ucCur = ucFront;
                UcPic(pcgMain, 0, root, 407);
                UcCreateClasses(root);
            }

            // mainwindow right / backStep (common_add.img 0 / 1 / 2) -- "이전으로"
            ucCur = ucFront;
            var back = new Rect(root + 1007 - 32, 20, 55, 13);
            var hit = UcHit(back, !pcNamePopup);
            bool hover = !pcNamePopup && UcHover(hit);
            UcPic(pcgCommon, hover && UcPressed ? 2 : hover ? 1 : 0, back.x, back.y);
            UcText(new Rect(back.x + 16, back.y - 1, 60, 14), "이전으로", 11, hover ? Color.white : pcUiText);

            if (!pcNamePopup && hit.TakeClick() > 0)
            {
                UcCreateBack();
            }
        }

        void UcCreateBack()
        {
            if (pcScreen == 2)
            {
                pcScreen = 1;
            }
            else
            {
                pcScreen = 0;
                flow.Fire(FlowEvent.Cancel);
            }
        }

        void UcCreationArt(string role, int stage, float x, float y)
        {
            Texture2D t;
            ImportedCreationPiece info;

            if (ImportedCreationArtPiece(role, stage, out t, out info))
            {
                UcRaw(t, new Rect(x + info.x, y + info.y, info.w, info.h));
            }
        }

        void UcCreateJobs(float root)
        {
            ucCur = ucFront;

            for (int k = 0; k < 18; k++)
            {
                int jobIndex = Array.IndexOf(PcCreationIndices, k);
                bool enabled = jobIndex >= 0;
                float x = root + pcJobSlotX[k], y = pcJobSlotY[k];
                var hit = UcHit(new Rect(x, y, 62, 62), enabled && !pcNamePopup);
                bool hover = enabled && !pcNamePopup && UcHover(hit), selected = k == pcCreateJob;
                // characterbtn.img: frame (0 normal / 1 over / 2 selected) behind the 62 x 62 face; job k colour 3+2k, grey 4+2k (판독)
                UcPic(pcgJobBtn, selected ? 2 : hover ? 1 : 0, x - 6, y - 6);
                UcPic(pcgJobBtn, enabled ? 3 + 2 * k : 4 + 2 * k, x - 6, y - 6);

                if (enabled && !pcNamePopup && hit.TakeClick() > 0)
                {
                    pcCreateJob = k;
                    creationJob = SelectableJobs[jobIndex];
                }
            }

            bool muse = pcCreateJob == 16;
            float mx = root + 107, my = 399; // CharacterMark group

            if (IsImportedJob(creationJob))
            {
                UcCreationArt("mark", 0, mx, my);
            }
            else
            {
                UcPic(pcgMark, pcCreateJob, mx, my);
            }

            UcText(new Rect(mx + 54, my + 8, 240, 36), CreationFamily(creationJob), 22, pcUiGold, TextAnchor.MiddleLeft, true);
            UcText(new Rect(mx + 4, my + 71, 60, 12), "■ 전직 :", 11, pcUiText);
            UcText(
                new Rect(mx + 51, my + 71, 288, 12),
                IsImportedJob(creationJob) ? JobName(creationJob) : muse ? pcArcherClassList : pcSlayerClassList,
                11,
                Color.white);
            var go = new Rect(root + 166, 534, 157, 37);

            if (UcNineButton(go, 28, 29, 30, 31, !pcNamePopup))
            {
                pcScreen = 2;
                pcStage = 1;
            }

            UcText(new Rect(go.x, go.y, go.width - 12, go.height), "전직 선택하기", 14, Color.white, TextAnchor.MiddleCenter, true);
            UcPic(pcgMain, 28, go.xMax - 22, go.y + 11); // addImageIndex 28 (arrow)
        }

        void UcCreateClasses(float root)
        {
            bool muse = pcCreateJob == 16;
            float gx = root + 1007 - 360; // right_control 1007 / moveGroup -360

            if (IsImportedJob(creationJob))
            {
                UcImportedCreation(root, gx);
                return;
            }

            ucCur = ucFront;
            string[] names = muse ? pcArcherClasses : pcSlayerClasses;
            int[] faces = muse ? pcArcherFaces : pcSlayerFaces;
            int enabledIndex = muse ? 0 : 2; // charactercreatemode: 뮤즈 16x6+1, 버서커 0x6+3

            // grow_04 (4 classes) Pos 16,35 slots 27/91/155/219; grow_05 slots -4/60/124/188/252
            for (int i = 0; i < names.Length; i++)
            {
                float x = gx + 16 + (names.Length == 5 ? -4 + 64 * i : 27 + 64 * i), y = 35;
                bool enabled = i == enabledIndex;
                var hit = UcHit(new Rect(x, y, 58, 82), enabled && !pcNamePopup);
                bool hover = enabled && !pcNamePopup && UcHover(hit);
                hit.TakeClick();
                UcPic(pcgClassBtn, 78, x, y); // img_bg

                if (enabled)
                {
                    UcPic(pcgClassBtn, 2, x, y - 1);
                }
                else if (hover)
                {
                    UcPic(pcgClassBtn, 1, x, y - 1);
                }

                UcPic(pcgClassBtn, faces[i], x, y);

                if (!enabled)
                {
                    UcPic(pcgClassBtn, 0, x, y); // img_disable
                }

                UcText(new Rect(x + 7, y + 51, 58, 11), names[i], 11, enabled ? Color.white : pcUiDim, TextAnchor.MiddleCenter);
            }

            float cx = gx - 4, cy = 123; // center panel CreateCharacter.img #2
            UcPic(pcgMain, 2, cx, cy);
            UcText(new Rect(cx + 122, cy + 16, 120, 16), names[enabledIndex], 14, pcUiGold, TextAnchor.MiddleCenter, true);
            UcPic(pcgMain, 3, cx + 122 - 49, cy + 16 + 5);
            UcPic(pcgMain, 4, cx + 122 + 123, cy + 16 + 5);
            UcText(
                new Rect(cx + 49, cy + 45, 260, 13),
                (muse ? pcMuseConcept : pcBerserkerConcept)[pcStage - 1],
                11,
                pcUiText,
                TextAnchor.MiddleCenter);
            UcPic(pcgMain, 5, cx + 72, cy + 84); // movie frame (the class replay video is not imported)
            UcNineButton(new Rect(cx + 71, cy + 211, 221, 24), 16, 17, 18, 19, false);
            UcText(new Rect(cx + 71, cy + 211, 221, 24), "전직 체험하기", 11, pcUiDim, TextAnchor.MiddleCenter);
            string[] stages = muse ? pcMuseStages : pcBerserkerStages;

            for (int n = 1; n <= 3; n++)
            {
                var r = new Rect(cx + 23 + 110 * (n - 1), cy + 262, 96, 60);
                var hit = UcHit(r, !pcNamePopup);
                bool hover = !pcNamePopup && UcHover(hit);
                UcNine(34, r);

                if (n == pcStage)
                {
                    UcNine(37, new Rect(r.x, r.y - 1, 96, 60));
                }
                else if (hover)
                {
                    UcNine(35, r);
                }

                UcText(new Rect(r.x + 3, r.y + 30, 90, 11), stages[n - 1], 11, n == pcStage ? pcUiGold : pcUiText, TextAnchor.MiddleCenter);

                if (!pcNamePopup && hit.TakeClick() > 0)
                {
                    pcStage = n;
                }
            }

            // weapon: weapon_bg #30, WeaponIcon.img #[character weapon type] (미확인 order) + name; damage type text (icon mapping 미확인)
            UcPic(pcgMain, 30, cx + 132, cy + 370);
            UcPic(pcgWeapon, muse ? 37 : 3, cx + 130, cy + 369);
            UcText(new Rect(cx + 159, cy + 378, 70, 11), muse ? "선현궁" : "대검", 11, pcUiText);
            UcPic(pcgMain, 8, cx + 128, cy + 377);
            UcPic(pcgMain, 8, cx + 233, cy + 377);
            UcText(new Rect(cx + 264, cy + 379, 70, 11), muse ? "마법공격" : "물리공격", 11, pcUiText);
            UcMakeButton(root);
        }

        // 신규 직업(다크템플러 등)의 전직 선택: 가운데 판 위에 캐릭터를 세운다 (예전 PlayableJobs.DrawImportedCreation)
        void UcImportedCreation(float root, float gx)
        {
            float cx = gx - 4, cy = 123;
            ucCur = ucBack;
            UcPic(pcgMain, 2, cx, cy);
            UcActorAt(creationJob, new Vector2(cx + 182, cy + 254), 1.45f, null, true);
            ucCur = ucFront;
            UcText(new Rect(cx + 42, cy + 14, 280, 22), JobName(creationJob), 17, pcUiGold, TextAnchor.MiddleCenter, true);
            UcText(new Rect(cx + 46, cy + 44, 270, 20), CreationFamily(creationJob), 13, pcUiText, TextAnchor.MiddleCenter);

            for (int n = 1; n <= 3; n++)
            {
                var rect = new Rect(cx + 27 + (n - 1) * 106, cy + 280, 96, 33);

                if (UcNineButton(rect, 28, 29, 30, 31, !pcNamePopup))
                {
                    pcStage = n;
                }

                UcText(rect, n == 3 ? "眞 각성" : n + "차 각성", 12, pcStage == n ? pcUiGold : pcUiText, TextAnchor.MiddleCenter, true);
            }

            UcMakeButton(root);
        }

        void UcMakeButton(float root)
        {
            var make = new Rect(root + 1007 - 364 + 101, 532, 156, 39);

            if (UcNineButton(make, 28, 29, 30, 31, !pcNamePopup))
            {
                pcNamePopup = true;
                flowStatus = "";
            }

            UcText(make, "캐릭터 생성하기", 14, Color.white, TextAnchor.MiddleCenter, true);
        }

        // ---- 이름 입력 창 (characternamecheckpopup.xui, 가운데) ----
        Rect ucNameRect;

        void UcNamePopup()
        {
            ucCur = ucFront;
            UcNine(83, new Rect(0, 0, PcUiW, PcUiH)); // board #83 (5000 x 5000 dim)
            UcHit(new Rect(0, 0, PcUiW, PcUiH), true).TakeClick(); // 아래 화면 클릭을 막는다
            float x = PcUiW * .5f - 127, y = PcUiH * .5f - 66;
            UcNine(32, new Rect(x, y, 247, 134));
            UcText(new Rect(x + 18, y + 9, 210, 20), "캐릭터 이름", 12, pcUiGold, TextAnchor.MiddleLeft, true);
            ucNameRect = new Rect(x + 24, y + 36, 196, 18);
            // explain (Pos 0,67, 247 x 15): flowStatus, else the xui default <20::event_464_jumping_1> (4.9 follow-up 5; engine text colour NOT FOUND)
            UcText(
                new Rect(x, y + 67, 247, 15),
                string.IsNullOrEmpty(flowStatus) ? "최대 한글 6자, 영문 12자까지 입력할 수 있습니다." : flowStatus,
                11,
                pcUiText,
                TextAnchor.MiddleCenter);
            UcText(new Rect(x, y + 85, 247, 15), JobName(creationJob), 11, Color.white, TextAnchor.MiddleCenter);
            bool canCreate = !string.IsNullOrWhiteSpace(flowCharacter) && flowCharacters.Count < 4;
            var ok = new Rect(x + 62, y + 103, 60, 24);
            var cancel = new Rect(x + 125, y + 103, 60, 24);
            bool confirm = UcNineButton(ok, 0, 1, 2, 3, canCreate);
            UcText(ok, "확인", 11, canCreate ? pcUiText : pcUiDim, TextAnchor.MiddleCenter);

            if (UcNineButton(cancel, 0, 1, 2, 3, true))
            {
                pcNamePopup = false;
                return;
            }

            UcText(cancel, "취소", 11, pcUiText, TextAnchor.MiddleCenter);

            if (confirm)
            {
                UcCreateCharacter();
            }
        }

        void UcCreateCharacter()
        {
            if (net == null || net.Dawn == null || string.IsNullOrWhiteSpace(flowCharacter) || flowCharacters.Count >= 4)
            {
                return;
            }

            net.Dawn.SendFlow(new C_CreatePlayer { Name = flowCharacter.Trim(), Job = (int)creationJob });
            flowStatus = "캐릭터 생성 중…";
        }

        // 이름 입력칸: 예전 GUI.TextField (Unity 기본 스킨, 원본 아님). 바탕은 어두운 사각형 -- 원본 입력칸 그림 미확인.
        void UcShowName(bool shown)
        {
            if (!shown)
            {
                if (ucName != null && ucName.gameObject.activeSelf)
                {
                    ucName.DeactivateInputField();
                    ucName.gameObject.SetActive(false);
                }

                ucNameWasShown = false;
                return;
            }

            if (ucName == null)
            {
                var go = new GameObject("character name (InputField)", typeof(RectTransform));
                go.layer = ucInputLayer.gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(ucInputLayer, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                var bg = go.AddComponent<Image>();
                bg.color = new Color(0, 0, 0, .75f);
                bg.material = UiLayers.GraphicMaterial;
                var textGo = new GameObject("text", typeof(RectTransform));
                textGo.layer = go.layer;
                var trt = (RectTransform)textGo.transform;
                trt.SetParent(rt, false);
                UhStretch(trt);
                trt.offsetMin = new Vector2(4, 0);
                trt.offsetMax = new Vector2(-4, 0);
                var text = textGo.AddComponent<Text>();
                text.font = font != null ? font : UiLayers.Font;
                text.fontSize = 12;
                text.color = Color.white;
                text.alignment = TextAnchor.MiddleLeft;
                text.supportRichText = false;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.material = UiLayers.GraphicMaterial;
                ucName = go.AddComponent<InputField>();
                ucName.textComponent = text;
                ucName.characterLimit = 40;
                ucName.lineType = InputField.LineType.SingleLine;
                ucName.targetGraphic = bg;
                ucName.onValueChanged.AddListener(v => flowCharacter = v);
            }

            if (!ucName.gameObject.activeSelf)
            {
                ucName.gameObject.SetActive(true);
            }

            UcPlace((RectTransform)ucName.transform, ucNameRect.x, ucNameRect.y, ucNameRect.width, ucNameRect.height);

            if (!ucName.isFocused && ucName.text != (flowCharacter ?? ""))
            {
                ucName.text = flowCharacter ?? "";
            }

            if (!ucNameWasShown)
            {
                ucNameWasShown = true;

                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(ucName.gameObject);
                }

                ucName.ActivateInputField();
            }
        }

        // ---- 키보드 (예전 OnGUI의 KeyDown 처리) ----
        void UcKeys()
        {
            if (pcNamePopup)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    pcNamePopup = false;
                }
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    UcCreateCharacter();
                }

                return;
            }

            if (pcScreen != 0)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    UcCreateBack();
                }

                return;
            }

            int count = Mathf.Min(4, flowCharacters.Count);

            if (count > 0 && !UcTyping && Input.GetKeyDown(KeyCode.Space))
            {
                FlowEnter(flowCharacters[Mathf.Clamp(pcSelectedSlot, 0, count - 1)].Name);
            }
        }

        // ---- 캐릭터: Hud 레이어가 그려진 직후 (UiManager.LateUpdate) ----
        void UcLayerRendered(UiLayer layer, RenderTexture target)
        {
            if (layer != UiLayer.Hud || target == null || !ucShown || ucBackRoot == null || !ucBackRoot.gameObject.activeInHierarchy)
            {
                return;
            }

            if (ucActors.Count > 0 && UcEnsurePass())
            {
                var savedMatrix = GUI.matrix;
                var savedColor = GUI.color;
                GUI.matrix = UcFrameMatrix();
                GUI.color = Color.white;
                WorldDraw.BeginOffGui(ucPass);

                try
                {
                    for (int i = 0; i < ucActors.Count; i++)
                    {
                        var a = ucActors[i];

                        using (ActorPass.Character(9000 + i, JobKey(a.job), false))
                        {
                            UcDrawActor(a);
                        }
                    }
                }
                finally
                {
                    WorldDraw.End(target);
                    GUI.matrix = savedMatrix;
                    GUI.color = savedColor;
                }
            }

            // 이 레이어는 검은 바탕으로 화면 전체가 불투명: 캐릭터를 얹으며 줄어든 알파를 1로 되돌린다 (LayerAlphaOne.shader 주석)
            if (ucAlphaOne != null)
            {
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                GL.PushMatrix();
                GL.LoadOrtho();
                ucAlphaOne.SetPass(0);
                GL.Begin(GL.QUADS);
                GL.Vertex3(0, 0, 0);
                GL.Vertex3(1, 0, 0);
                GL.Vertex3(1, 1, 0);
                GL.Vertex3(0, 1, 0);
                GL.End();
                GL.PopMatrix();
                RenderTexture.active = previous;
            }
        }

        void UcDrawActor(UcActor a)
        {
            if (IsImportedJob(a.job))
            {
                if (a.creation)
                {
                    DrawImportedPose(a.job, "idle", Time.unscaledTime, a.foot, a.scale, 1, Color.white);
                }
                else
                {
                    DrawImportedPose(a.job, "idle", Time.unscaledTime, a.foot, a.scale, 1, Color.white, look: a.look);
                }
            }
            else if (a.job == CharacterJob.Muse)
            {
                DrawMuseIdle(a.foot, a.scale, 1, Color.white, false, a.look);
            }
            else
            {
                DrawAvatar(
                    string.IsNullOrEmpty(a.look) ? bk.defaultLook : a.look,
                    PlayerFrame(new RaidMotion.Pose("idle", Time.unscaledTime, false, 1)),
                    a.foot,
                    a.scale,
                    1,
                    Color.white);
            }
        }

        // xui 공간(1067 x 600) -> 화면 픽셀 (y 아래로). 그리기 코드의 GUI.matrix로 쓴다.
        Matrix4x4 UcFrameMatrix()
        {
            var r = UiLayers.ScreenRect(ucBackFrame);
            return Matrix4x4.TRS(new Vector3(r.x, r.y, 0), Quaternion.identity, new Vector3(r.width / PcUiW, r.height / PcUiH, 1));
        }

        bool UcEnsurePass()
        {
            if (ucPass != null)
            {
                return true;
            }

            if (ucPassRoot != null)
            {
                return false;
            }

            ucPassRoot = new GameObject("Character select actors (IMGUI 제거 A)");
            ucPassRoot.transform.SetParent(transform, false);
            ucPass = ActorPass.Create(
                ucPassRoot.transform,
                ProjectDawn.App.AssetManager.LoadWorldShader("WorldAlpha"),
                ProjectDawn.App.AssetManager.LoadCharacterPrefab,
                "Character select pass",
                "SELECT_BATCH");

            if (ucPass == null && !ucPassWarned)
            {
                ucPassWarned = true;
                Debug.LogWarning("[UI_CHARACTERS] WorldAlpha shader missing: characters are not drawn on the select screen");
            }

            return ucPass != null;
        }

        void UcReleasePass()
        {
            if (ucPassRoot != null)
            {
                Destroy(ucPassRoot);
            }

            ucPassRoot = null;
            ucPass = null;
        }
    }
}
