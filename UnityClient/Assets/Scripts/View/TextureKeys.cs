using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the resource key a runtime texture was loaded from (atlas loads register it), so a PartView can say which original picture it
    // shows and the character preview snapshot can name its pictures instead of copying pixels. Textures made in code have no key.
    public static class TextureKeys
    {
        static readonly Dictionary<int, string> keys = new Dictionary<int, string>();
        static readonly Dictionary<int, string> names = new Dictionary<int, string>();

        public static void Register(Texture texture, string resource)
        {
            if (texture == null || string.IsNullOrEmpty(resource))
            {
                return;
            }

            lock (keys)
            {
                keys[texture.GetInstanceID()] = resource;
            }
        }

        // null = not loaded from a resource (generated in code)
        public static string KeyOf(Texture texture)
        {
            if (texture == null)
            {
                return null;
            }

            string key;
            lock (keys)
            {
                return keys.TryGetValue(texture.GetInstanceID(), out key) ? key : null;
            }
        }

        // for the inspector: the key, else the texture's own name (cached: Texture.name allocates)
        public static string NameOf(Texture texture)
        {
            if (texture == null)
            {
                return null;
            }

            int id = texture.GetInstanceID();
            string name;
            lock (keys)
            {
                if (keys.TryGetValue(id, out name))
                {
                    return name;
                }
            }

            if (names.TryGetValue(id, out name))
            {
                return name;
            }

            if (names.Count > 4096)
            {
                names.Clear();
            }

            name = texture.name;

            if (string.IsNullOrEmpty(name))
            {
                name = "(generated " + texture.width + "x" + texture.height + ")";
            }

            names[id] = name;
            return name;
        }
    }
}
