using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 phase 4.9 follow-up 4 (task 2): the chat balloon over a speaking character in uGUI on the Hud layer, from the original PC
    //  Docs/architecture/client-skeleton-20261204.md "4.9 후속 4". Replaces the self-made IMGUI bubble (cream box + outline) of RaidDemoApp.Chat.cs.
    //  - pieces: the .img holds 6 balloon sets of 10 frames (#0..#8 nine-slice: corners 9x9, edges 12 wide / 13 tall, middle 12x13; #9 the
    //    tail 12x25 whose top 9 rows are the bottom edge with the opening). Set 0 (green) is used: which set the engine picks for normal
    //    chat is not in the data we read (판독, listed as unfound).
    //  - text: white, size 11 in the 600 px UI space, wrapped at 186 UI px (판독: the engine's limit was not found); 5 s display and the
    //    0.6 s fade stay as before (chatBubbles Until).
    //  - anchor: DrawChatBubbles (OnGUI Repaint) still finds the point above the head (raid: the frame anchor through GUI.matrix, so the 16:9
    //    view frame is honoured; town: the flow camera point) and stores it in screen pixels here; UpdateUiBalloon (LateUpdate, the frame
    //    after) maps it into the Hud canvas through the canvas's own screen rect, places the box with its tail tip on the point, stacks
    //    overlapping balloons upwards (as before) and keeps them under the top 49 UI px.
    public sealed partial class RaidDemoApp
    {
        const float UbMaxText = 186, UbPadX = 9, UbPadY = 6, UbTailW = 12, UbTailH = 25, UbEdge = 9, UbTop = 49, UbGap = 4;
        const string UbImg = "interface/messageballoon.img#";

        sealed class UbView
        {
            public RectTransform Root, Tail;
            public RectTransform[] Parts = new RectTransform[9];
            public Text Text;
            public CanvasGroup Group;
            public string Shown;
        }
        readonly Dictionary<int, Vector2> ubAnchors = new Dictionary<int, Vector2>();
        readonly Dictionary<int, UbView> ubViews = new Dictionary<int, UbView>();
        readonly List<int> ubDrop = new List<int>();
        int ubStamp = -10;
        UiAtlas ubAtlas;
        UiFactory ubF;
        RectTransform ubRoot;

        // OnGUI Repaint (DrawChatBubbles): the screen point (GUI pixels, y down) above the speaker's head
        void StampUiBalloon()
        {
            ubAnchors.Clear();
            ubStamp = Time.frameCount;
        }

        void UiBalloonAnchor(int key, Vector2 screen)
        {
            ubAnchors[key] = screen;
        }

        bool EnsureUiBalloon()
        {
            if (ubRoot != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (ubAtlas == null)
            {
                ubAtlas = UiAtlas.Load("UiBalloon/uiballoon");
            }

            if (ubAtlas == null)
            {
                return false;
            }

            ubF = new UiFactory(ui, ubAtlas);
            ubRoot = ubF.Node(ui.Root(UiLayer.Hud), "Chat balloons (Interface/MessageBalloon.img)", 0, 0, 0, 0);
            UhStretch(ubRoot);
            ubRoot.SetAsFirstSibling(); // over the world, under the chat window and the HUD parts
            ui.Adopt(ubRoot.gameObject, UiLayer.Hud);
            return true;
        }

        UbView UbBuild(int key)
        {
            var v = new UbView();
            v.Root = ubF.Node(ubRoot, "balloon " + key, 0, 0, 0, 0);
            v.Group = v.Root.gameObject.AddComponent<CanvasGroup>();
            v.Group.blocksRaycasts = false;
            v.Group.interactable = false;

            for (int k = 0; k < 9; k++)
            {
                v.Parts[k] = ubF.Stretch(v.Root, "#" + k, UbImg + k, 0, 0, 0, 0).rectTransform;
            }

            v.Tail = ubF.Frame(v.Root, "#9 tail", UbImg + "9", 0, 0).rectTransform;
            v.Text = ubF.Text(v.Root, "text", UbPadX, UbPadY, UbMaxText, 14, 11, Color.white, false, 0);
            UiManager.SetLayerRecursive(v.Root.gameObject, UiLayer.Hud);
            return v;
        }

        // nine-slice laid out by hand: the pieces are separate frames of the .img, not one sliced texture
        static void UbLayout(UbView v, float w, float h)
        {
            float e = UbEdge, mw = w - 2 * e, mh = h - 2 * e;
            UiFactory.TopLeft(v.Parts[0], 0, 0, e, e);
            UiFactory.TopLeft(v.Parts[1], e, 0, mw, e);
            UiFactory.TopLeft(v.Parts[2], e + mw, 0, e, e);
            UiFactory.TopLeft(v.Parts[3], 0, e, e, mh);
            UiFactory.TopLeft(v.Parts[4], e, e, mw, mh);
            UiFactory.TopLeft(v.Parts[5], e + mw, e, e, mh);
            UiFactory.TopLeft(v.Parts[6], 0, e + mh, e, e);
            UiFactory.TopLeft(v.Parts[7], e, e + mh, mw, e);
            UiFactory.TopLeft(v.Parts[8], e + mw, e + mh, e, e);
        }

        void UpdateUiBalloon()
        {
            bool want = UhFresh(ubStamp) && ubAnchors.Count > 0 && chatContext != null;

            if (!want)
            {
                if (ubRoot != null && ubRoot.gameObject.activeSelf)
                {
                    ubRoot.gameObject.SetActive(false);
                }

                return;
            }

            if (!EnsureUiBalloon())
            {
                return;
            }

            if (!ubRoot.gameObject.activeSelf)
            {
                ubRoot.gameObject.SetActive(true);
            }

            var ui = UiLayers;
            var screen = ui.ScreenRect(ubRoot);
            var size = ubRoot.rect.size;

            if (screen.width <= 0 || screen.height <= 0)
            {
                return;
            }

            float kx = size.x / screen.width, ky = size.y / screen.height;
            // balloons whose speaker left / stopped talking
            ubDrop.Clear();

            foreach (var pair in ubViews)
            {
                if (!ubAnchors.ContainsKey(pair.Key))
                {
                    ubDrop.Add(pair.Key);
                }
            }

            foreach (int key in ubDrop)
            {
                var gone = ubViews[key];

                if (gone.Root.gameObject.activeSelf)
                {
                    gone.Root.gameObject.SetActive(false);
                }
            }

            var placed = chatPlaced;
            placed.Clear();
            chatBubbleOrder.Clear();

            foreach (var key in ubAnchors.Keys)
            {
                chatBubbleOrder.Add(key);
            }

            chatBubbleOrder.Sort();

            foreach (int key in chatBubbleOrder)
            {
                ChatBubble bubble;

                if (!chatBubbles.TryGetValue(key, out bubble))
                {
                    continue;
                }

                UbView v;

                if (!ubViews.TryGetValue(key, out v))
                {
                    ubViews[key] = v = UbBuild(key);
                }

                if (!v.Root.gameObject.activeSelf)
                {
                    v.Root.gameObject.SetActive(true);
                }

                if (!ReferenceEquals(v.Shown, bubble.Text))
                {
                    // measured once per message: one line up to UbMaxText, then wrapped
                    v.Shown = bubble.Text;
                    var t = v.Text;
                    t.text = bubble.Text;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    float tw = Mathf.Min(Mathf.Ceil(t.preferredWidth), UbMaxText);
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    UiFactory.TopLeft(t.rectTransform, UbPadX, UbPadY, tw, 14);
                    float th = Mathf.Ceil(t.preferredHeight);
                    UiFactory.TopLeft(t.rectTransform, UbPadX, UbPadY, tw, th);
                    float w = Mathf.Max(tw + 2 * UbPadX, 2 * UbEdge + UbTailW), h = Mathf.Max(th + 2 * UbPadY, 2 * UbEdge + 1);
                    v.Root.sizeDelta = new Vector2(w, h);
                    UbLayout(v, w, h);
                }

                float bw = v.Root.sizeDelta.x, bh = v.Root.sizeDelta.y;
                var g = ubAnchors[key];
                float ax = (g.x - screen.x) * kx, ay = (g.y - screen.y) * ky; // canvas units, y down
                float tailBelow = UbTailH - UbEdge;
                var rect = new Rect(Mathf.Clamp(ax - bw * .5f, 4, size.x - 4 - bw), Mathf.Max(UbTop, ay - tailBelow - bh), bw, bh);

                for (int attempt = 0; attempt < placed.Count + 1; attempt++)
                {
                    Rect overlap = default;

                    for (int q = 0; q < placed.Count; q++)
                    {
                        if (placed[q].Overlaps(rect))
                        {
                            overlap = placed[q];
                            break;
                        }
                    }

                    if (overlap.width == 0)
                    {
                        break;
                    }

                    rect.y = overlap.y - bh - UbGap;
                }

                rect.y = Mathf.Max(UbTop, rect.y);
                placed.Add(rect);
                UiFactory.TopLeft(v.Root, rect.x, rect.y, bw, bh);
                float tailX = Mathf.Clamp(ax - rect.x - UbTailW * .5f, UbEdge, bw - UbEdge - UbTailW);
                UiFactory.TopLeft(v.Tail, tailX, bh - UbEdge, UbTailW, UbTailH);
                float alpha = Mathf.Clamp01((bubble.Until - Time.unscaledTime) / .6f);

                if (v.Group.alpha != alpha)
                {
                    v.Group.alpha = alpha;
                }

                if (flowAuto && !bubble.Audited)
                {
                    bubble.Audited = true;
                    FlowRecord("ChatBubbleShown " + chatContext.Scope + " sender=" + key);
                }
            }
        }
    }
}
