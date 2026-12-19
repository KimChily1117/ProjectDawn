using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // 2026-12-06 Nabel board (Docs/architecture/nabel-board-ui-20261206.md): an original .ani played in uGUI from a composed sheet (the
    //  importers' atlas rows: groups of 7 ints = frame id, atlas x, atlas y, w, h, canvas x, canvas y; RaidDemoApp's Sheet / BkEffect).
    //  The component sits on the xui CNUIControlAnimationForRDAR node (its Pos = the ANI's origin) and moves one RawImage child to the
    //  current frame's canvas offset every LateUpdate (before UiManager renders the layers, execution order 1000). The frame for a clock
    //  time comes from the owner (FrameAt: the same timing the IMGUI DrawEffect used, original DELAY sequence or the sheet's fps).
    //  Premultiplied sheets use the "ProjectDawn/Premultiplied" material (Blend One OneMinusSrcAlpha, also right for the layer alpha).
    [DefaultExecutionOrder(900)]
    public sealed class UiSheetAni : MonoBehaviour
    {
        public RawImage Image;
        public Func<float, int> FrameAt;   // clock seconds -> frame id (-1 = nothing)
        public float StartTime;            // Time.unscaledTime at frame 0
        Texture2D texture;
        int sheetW, sheetH;
        int[] rows;
        Dictionary<int, int> byFrame;
        Vector2 anchor;
        int shownRow = -2;

        public static UiSheetAni Create(Transform parent, string name, Material material)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            UiFactory.TopLeft(rt, 0, 0, 0, 0);
            var ani = go.AddComponent<UiSheetAni>();
            var img = new GameObject("frame", typeof(RectTransform));
            img.layer = go.layer;
            var irt = (RectTransform)img.transform;
            irt.SetParent(rt, false);
            UiFactory.TopLeft(irt, 0, 0, 0, 0);
            ani.Image = img.AddComponent<RawImage>();
            ani.Image.raycastTarget = false;
            ani.Image.material = material;
            ani.Image.enabled = false;
            return ani;
        }

        // rows / byFrame: the sheet's frame rows; anchor: the effect's canvas origin (manifest "anchor").
        public void Bind(
            Texture2D tex,
            int width,
            int height,
            int[] sheetRows,
            Dictionary<int, int> rowOfFrame,
            Vector2 origin,
            Func<float, int> frameAt)
        {
            texture = tex;
            sheetW = Mathf.Max(1, width);
            sheetH = Mathf.Max(1, height);
            rows = sheetRows;
            byFrame = rowOfFrame;
            anchor = origin;
            FrameAt = frameAt;
            Image.texture = tex;
            shownRow = -2;
        }

        public void Restart()
        {
            StartTime = Time.unscaledTime;
        }

        void LateUpdate()
        {
            if (FrameAt == null || texture == null || rows == null)
            {
                if (Image.enabled)
                {
                    Image.enabled = false;
                }

                return;
            }

            int frame = FrameAt(Time.unscaledTime - StartTime);
            int row;

            if (frame < 0 || !byFrame.TryGetValue(frame, out row))
            {
                row = -1;
            }

            if (row == shownRow)
            {
                return;
            }

            shownRow = row;

            if (row < 0)
            {
                Image.enabled = false;
                return;
            }

            float w = rows[row + 3], h = rows[row + 4];
            var rt = Image.rectTransform;
            rt.anchoredPosition = new Vector2(rows[row + 5] - anchor.x, -(rows[row + 6] - anchor.y));
            rt.sizeDelta = new Vector2(w, h);
            Image.uvRect = new Rect(rows[row + 1] / (float)sheetW, 1f - (rows[row + 2] + h) / sheetH, w / sheetW, h / sheetH);
            Image.enabled = true;
        }
    }
}
