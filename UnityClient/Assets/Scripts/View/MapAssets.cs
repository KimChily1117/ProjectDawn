using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: how backdrop pictures and DungeonMapAssets are read. Raid code reaches this through AssetManager (LoadTexture / LoadDungeonMap);
    // the same functions serve the edit-mode preview (Resources works in the editor too). Platform bundles replace this one place later.
    public static class MapAssets
    {
        public const string MapFolder = "DungeonMaps/";
        static readonly Dictionary<string, Texture2D> resourceTextures = new Dictionary<string, Texture2D>(),
            pngTextures = new Dictionary<string, Texture2D>(); // no key concatenation: read every frame
        static readonly Dictionary<string, DungeonMapAsset> maps = new Dictionary<string, DungeonMapAsset>();

        public static Texture2D LoadTexture(string resource, MapTextureSource source)
        {
            if (string.IsNullOrEmpty(resource))
            {
                return null;
            }

            var textures = source == MapTextureSource.PngText ? pngTextures : resourceTextures;
            Texture2D found;

            if (textures.TryGetValue(resource, out found) && (found != null || Application.isPlaying))
            {
                return found; // a miss is remembered while playing
            }

            if (source == MapTextureSource.Resource)
            {
                found = DnfRaidDemo.RaidDemoApp.LoadContentTexture(resource, true);
            }
            else
            {
                TextAsset data = Resources.Load<TextAsset>(resource);

                if (data != null)
                {
                    // the same decode settings LoadAtlas uses for stored PNG atlases
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };

                    if (DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, data.bytes, false))
                    {
                        found = texture;
                    }
                    else
                    {
                        Object.Destroy(texture);
                    }

                    Resources.UnloadAsset(data);
                }
            }

            textures[resource] = found;
            return found;
        }

        public static Texture2D LoadLayerTexture(MapLayerSpec layer)
        {
            Texture2D found = LoadTexture(layer.resource, layer.source);

            if (found == null && !string.IsNullOrEmpty(layer.fallbackResource))
            {
                found = LoadTexture(layer.fallbackResource, layer.source);
            }

            return found;
        }

        public static DungeonMapAsset LoadDungeonMap(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            DungeonMapAsset found;

            if (maps.TryGetValue(key, out found) && (found != null || Application.isPlaying))
            {
                return found;
            }

            found = Resources.Load<DungeonMapAsset>(MapFolder + key);
            maps[key] = found;
            return found;
        }

        public static void Clear()
        {
            resourceTextures.Clear();
            pngTextures.Clear();
            maps.Clear();
        }
    }
}
