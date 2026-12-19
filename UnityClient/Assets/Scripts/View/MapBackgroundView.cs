using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: builds and updates the backdrop GameObjects of the map on screen (DNF Mobile: ViewObjectManager.CreateMapTile / CreateMapBackground).
    // One DnfSprite child per layer, in virtual screen px, y flipped. The transform of this object carries the camera (follow, zoom, letterbox) --
    // RaidWorldView sets it from the same matrix the IMGUI draw used. [ExecuteAlways]: the DungeonMap inspector shows the same component in the Scene view.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MapBackgroundView : MonoBehaviour
    {
        readonly List<DnfSprite> sprites = new List<DnfSprite>();
        int shown;

        public int LayerCount
        {
            get
            {
                return shown;
            }
        }

        // Places the layers for this frame. Fill layers marked onlyIfPreviousMissing show only when the layer before them found no picture.
        public void Show(MapLayerSpec[] layers, in MapSpaceContext ctx)
        {
            int count = 0;
            bool previousMissing = false;

            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];

                if (layer.onlyIfPreviousMissing && !previousMissing)
                {
                    continue;
                }

                Texture2D texture = null;

                if (layer.kind == MapLayerKind.Texture)
                {
                    texture = ctx.LoadTexture(layer);
                    previousMissing = texture == null;

                    if (texture == null)
                    {
                        continue;
                    }
                }
                else
                {
                    previousMissing = false;
                }

                Rect rect = MapLayerMath.ResolveRect(layer, ctx);
                RectInt? crop = null;

                if (texture != null)
                {
                    Vector2Int size = DnfRaidDemo.RaidDemoApp.ContentSize(texture);
                    int bottom = texture.height - size.y;
                    if (layer.fit == MapLayerFit.ScaleAndCrop)
                    {
                        Rect uv = MapLayerMath.CropUv(size.x, size.y, rect);
                        crop = new RectInt(Mathf.RoundToInt(uv.x * size.x), bottom + Mathf.RoundToInt(uv.y * size.y),
                            Mathf.Max(1, Mathf.RoundToInt(uv.width * size.x)),
                            Mathf.Max(1, Mathf.RoundToInt(uv.height * size.y)));
                    }
                    else if (size.x != texture.width || bottom != 0)
                        crop = new RectInt(0, bottom, size.x, size.y);
                }

                GetSprite(count).Set(texture, crop, ToScreen(rect), layer.color, count);
                count++;
            }

            for (int i = count; i < sprites.Count; i++)
            {
                if (sprites[i] != null)
                {
                    sprites[i].gameObject.SetActive(false);
                }
            }

            shown = count;
        }

        public void Hide()
        {
            for (int i = 0; i < sprites.Count; i++)
            {
                if (sprites[i] != null)
                {
                    sprites[i].gameObject.SetActive(false);
                }
            }

            shown = 0;
        }

        // The IMGUI matrix (virtual screen -> screen px, y down) of this frame, as this object's transform in a world where 1 unit = 1 screen px, y up.
        // The sprites are placed in screen px directly (this transform stays at the origin): IMGUI snaps the corners of a texture quad to whole
        // screen pixels, so the matrix is applied to each rect here and the corners are rounded the same way (measured: FLOOR_SHIFT in the A/B check).
        Matrix4x4 view = Matrix4x4.identity;

        public void SetViewMatrix(Matrix4x4 gui)
        {
            view = gui;
            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.one;
        }

        Rect ToScreen(Rect rect)
        {
            float x0 = view.m00 * rect.xMin + view.m03, y0 = view.m11 * rect.yMin + view.m13;
            float x1 = view.m00 * rect.xMax + view.m03, y1 = view.m11 * rect.yMax + view.m13;
            float sx0 = Mathf.Round(x0), sy0 = Mathf.Round(y0);
            float sx1 = Mathf.Round(x1), sy1 = Mathf.Round(y1);
            return Rect.MinMaxRect(sx0, sy0, Mathf.Max(sx1, sx0 + (x1 > x0 ? 1 : 0)), Mathf.Max(sy1, sy0 + (y1 > y0 ? 1 : 0)));
        }

        DnfSprite GetSprite(int index)
        {
            while (sprites.Count <= index)
            {
                var go = new GameObject("Layer " + sprites.Count, typeof(SpriteRenderer), typeof(DnfSprite));
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(transform, false);
                sprites.Add(go.GetComponent<DnfSprite>());
            }

            if (sprites[index] == null)
            {
                var go = new GameObject("Layer " + index, typeof(SpriteRenderer), typeof(DnfSprite));
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(transform, false);
                sprites[index] = go.GetComponent<DnfSprite>();
            }

            var sprite = sprites[index];
            sprite.gameObject.SetActive(true);
            return sprite;
        }

        void OnDestroy()
        {
            for (int i = 0; i < sprites.Count; i++)
            {
                if (sprites[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(sprites[i].gameObject);
                    }
                    else
                    {
                        DestroyImmediate(sprites[i].gameObject);
                    }
                }
            }

            sprites.Clear();
        }
    }
}
