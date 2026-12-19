using System;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: one backdrop layer of a dungeon map (a picture or a flat colour), in the 1280 x 800 virtual screen the raid is laid out in.
    // Positions are virtual screen px, y down (the same numbers the IMGUI draw used); the view flips y into the Unity world.
    public enum MapLayerKind
    {
        Fill, Texture
    }

    // Screen: the rect sits in the camera space of the frame (offset + size). World: its top-left is the projection of anchorWorld (a sim world point) plus offset.
    public enum MapLayerAnchor
    {
        Screen, World
    }

    public enum MapLayerFit
    {
        Stretch, ScaleAndCrop
    }

    // Where a texture layer's picture comes from. Resource: a Texture2D under Resources. PngText: a PNG stored as a TextAsset (decoded on first use).
    public enum MapTextureSource
    {
        Resource, PngText
    }

    [Serializable]
    public struct MapLayerSpec
    {
        public string name;
        public MapLayerKind kind;
        public string resource;
        public string fallbackResource;      // used when resource is missing (the phase-two battlefield)
        public MapTextureSource source;
        public Color color;                  // Fill colour, or the tint of a texture layer
        public MapLayerAnchor anchor;
        public Vector2 anchorWorld;          // sim world units (anchor == World)
        public Vector2 offset;               // virtual px
        public Vector2 size;                 // virtual px
        public MapLayerFit fit;
        public bool shakeKick;               // the screen shake moves the rect (Screen anchor; World anchors already include it)
        public bool shakeCover;              // the rect grows by the shake size on every side so its edge never shows (the old full-screen backdrop)
        public bool onlyIfPreviousMissing;   // a Fill that only shows when the layer before it found no picture

        public static MapLayerSpec NewFill(string name, Rect rect, Color color)
        {
            return new MapLayerSpec
            {
                name = name,
                kind = MapLayerKind.Fill,
                color = color,
                anchor = MapLayerAnchor.Screen,
                offset = rect.position,
                size = rect.size
            };
        }

        public static MapLayerSpec NewTexture(string name, string resource, Rect rect)
        {
            return new MapLayerSpec
            {
                name = name,
                kind = MapLayerKind.Texture,
                resource = resource,
                color = Color.white,
                anchor = MapLayerAnchor.Screen,
                offset = rect.position,
                size = rect.size
            };
        }
    }

    // How the view reaches the live game: the world projection and the screen shake (both change every frame), and the picture loader.
    public struct MapSpaceContext
    {
        public Func<Vector2, Vector2> Project;   // sim world -> virtual screen px (RaidDemoApp.ScreenPoint, shake included)
        public Vector2 Kick;                     // DawnShake()
        public Func<MapLayerSpec, Texture2D> LoadTexture;

        // Edit mode: the default projection (1 world unit = 56 x 32 map px, origin (640, 565)), no shake.
        public static MapSpaceContext Preview
        {
            get
            {
                return new MapSpaceContext
                {
                    Project = w => new Vector2(640 + w.x * 56f, 565 - w.y * 32f),
                    Kick = Vector2.zero,
                    LoadTexture = MapAssets.LoadLayerTexture
                };
            }
        }
    }

    public static class MapLayerMath
    {
        // The rect of a layer in virtual px (y down) for this frame.
        public static Rect ResolveRect(in MapLayerSpec layer, in MapSpaceContext ctx)
        {
            if (layer.anchor == MapLayerAnchor.World)
            {
                Vector2 p = ctx.Project(layer.anchorWorld) + layer.offset;
                return new Rect(p.x, p.y, layer.size.x, layer.size.y);
            }

            float x = layer.offset.x, y = layer.offset.y, w = layer.size.x, h = layer.size.y;

            if (layer.shakeKick)
            {
                float cover = layer.shakeCover ? Mathf.Max(Mathf.Abs(ctx.Kick.x), Mathf.Abs(ctx.Kick.y)) : 0f;
                return new Rect(x + ctx.Kick.x - cover, y + ctx.Kick.y - cover, w + cover * 2, h + cover * 2);
            }

            return new Rect(x, y, w, h);
        }

        // ScaleAndCrop: the picture covers the rect, the overflow is cut evenly (UnityEngine.ScaleMode.ScaleAndCrop). Returns the uv rect (0..1).
        public static Rect CropUv(float texWidth, float texHeight, Rect dest)
        {
            float imageAspect = texWidth / texHeight, destAspect = dest.width / dest.height;

            if (imageAspect > destAspect)
            {
                float w = destAspect / imageAspect;
                return new Rect((1 - w) * .5f, 0, w, 1);
            }

            float h = imageAspect / destAspect;
            return new Rect(0, (1 - h) * .5f, 1, h);
        }
    }
}
