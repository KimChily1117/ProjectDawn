using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: the smallest drawable of the GameObject world (DNF Mobile: DNFSprite + SpriteRenderer). A rect in virtual screen px
    // (y down) with a picture or a flat colour; the parent view carries the camera transform. The later PartView / ActorView family builds on it.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DnfSprite : MonoBehaviour
    {
        struct SpriteKey
        {
            public int texture, x, y, w, h;
        }
        static readonly Dictionary<SpriteKey, Sprite> sprites = new Dictionary<SpriteKey, Sprite>();
        SpriteRenderer renderer_;

        SpriteRenderer Renderer
        {
            get
            {
                if (renderer_ == null)
                {
                    renderer_ = GetComponent<SpriteRenderer>();
                }

                return renderer_;
            }
        }

        // texture null = flat colour (a white pixel). crop = the pixel rect of the texture to show (null = all of it).
        public void Set(Texture2D texture, RectInt? crop, Rect rect, Color color, int sortingOrder)
        {
            if (texture == null)
            {
                texture = Texture2D.whiteTexture;
            }

            RectInt part = crop ?? new RectInt(0, 0, texture.width, texture.height);
            var key = new SpriteKey { texture = texture.GetInstanceID(), x = part.x, y = part.y, w = part.width, h = part.height };
            Sprite sprite;

            if (!sprites.TryGetValue(key, out sprite) || sprite == null)
            {
                // pixelsPerUnit 1 and a top-left pivot: one pixel = one virtual px, the rect's corner sits on the transform
                sprite = Sprite.Create(
                    texture,
                    new Rect(part.x, part.y, part.width, part.height),
                    new Vector2(0, 1),
                    1f,
                    0,
                    SpriteMeshType.FullRect);
                sprite.hideFlags = HideFlags.HideAndDontSave;
                sprites[key] = sprite;
            }

            var r = Renderer;
            r.sprite = sprite;
            r.color = color;
            r.sortingOrder = sortingOrder;
            transform.localPosition = new Vector3(rect.x, -rect.y, 0);
            transform.localScale = new Vector3(rect.width / part.width, rect.height / part.height, 1);
        }

        public static void ClearSprites()
        {
            foreach (var sprite in sprites.Values)
            {
                if (sprite != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(sprite);
                    }
                    else
                    {
                        DestroyImmediate(sprite);
                    }
                }
            }

            sprites.Clear();
        }
    }
}
