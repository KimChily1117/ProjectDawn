using System;
using System.Collections.Generic;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 4.7 (Docs/architecture/phase45-character-view-design-20261205.md, sections 3 / 6 step 2): one AvatarLook per (job, look string). The three
    //  per-catalog builders stay as they were -- LayersFor (swordman: Art/berserker + AvatarImport + AvatarPc), MuseLayersFor (archer, PC import),
    //  JobLayers (the imported jobs' StreamingAssets catalogs) -- each applying the original [hide equipment] / [hide layer] / [expand ani] rules
    //  (RaidDemoApp.AvatarHide.cs). AvatarLookFor resolves a look through the right one ONCE and keeps the layer list together with what the rules did
    //  (hidden parts, weapon replaced, expand layers) in a ProjectDawn.View.AvatarLook; the body drawing (DrawAvatar, DrawMusePcFrame, ImportedSprite)
    //  and the character's AvatarRenderer read that same object. The look string itself already carries the wardrobe choice and the equipment's
    //  weapon look (LookOf: 구원의 이기 open). Cache miss only; a hit is one dictionary lookup (no allocation).
    public sealed partial class RaidDemoApp
    {
        sealed class AvatarLookData
        {
            public AvatarLook Look;
            public List<BkLayer> Layers;
            public BkLayer[] Array;
        }
        readonly Dictionary<string, AvatarLookData>[] avatarLooks = new Dictionary<string, AvatarLookData>[5];

        AvatarLookData AvatarLookFor(CharacterJob job, string look)
        {
            int j = (int)job;

            if (j < 0 || j >= avatarLooks.Length)
            {
                j = 0;
            }

            var map = avatarLooks[j];

            if (map == null)
            {
                map = avatarLooks[j] = new Dictionary<string, AvatarLookData>();
            }

            string key = look ?? "";
            AvatarLookData data;

            if (map.TryGetValue(key, out data))
            {
                return data;
            }

            data = BuildAvatarLook(job, look);

            if (map.Count >= 64)
            {
                map.Clear();
            }

            map[key] = data;
            return data;
        }

        void ClearAvatarLooks()
        {
            for (int i = 0; i < avatarLooks.Length; i++)
            {
                if (avatarLooks[i] != null)
                {
                    avatarLooks[i].Clear();
                }
            }
        }

        AvatarLookData BuildAvatarLook(CharacterJob job, string look)
        {
            var data = new AvatarLookData();
            AvatarHidden hidden = null;
            string weapon = "";
            bool baked = false;

            if (job == CharacterJob.Berserker)
            {
                string drawn = string.IsNullOrEmpty(look) ? (bk != null ? bk.defaultLook ?? "" : "") : look;
                data.Layers = bk != null ? LayersFor(look) : null;
                var map = ParseLook(drawn);
                hidden = AvatarHiddenFor("swordman", map);
                map.TryGetValue("weapon", out weapon);
            }
            else if (job == CharacterJob.Muse)
            {
                data.Layers = MuseLayersFor(look);
                bool plain = string.IsNullOrEmpty(look)
                    || look == AppearanceMuseDefault
                    || look.StartsWith(AppearanceMuseDefault + "|weapon:", StringComparison.Ordinal);

                if (!plain && museAvatarCatalog != null)
                {
                    hidden = AvatarHiddenFor("archer", MuseLookParts(look));
                }

                ParseLook(look).TryGetValue("weapon", out weapon);
            }
            else
            {
                var array = JobLayers(job, look);

                if (array != null)
                {
                    data.Array = array;
                    data.Layers = new List<BkLayer>(array);
                    hidden = ImportedHidden(job, look);
                }
                else
                {
                    baked = true; // the job's baked default body (PlayableJobs/<job>.png) is drawn
                }

                ParseLook(look).TryGetValue("weapon", out weapon);
            }

            var names = new List<string>();
            var z = new List<int>();

            if (data.Layers != null)
            {
                foreach (var layer in data.Layers)
                {
                    names.Add(layer.resource);
                    z.Add(layer.z);
                }
            }

            var hiddenNames = new List<string>();

            if (hidden != null)
            {
                foreach (var part in hidden.Parts)
                {
                    hiddenNames.Add(part);
                }

                foreach (var kv in hidden.Values)
                {
                    hiddenNames.Add("value " + kv.Key + " (" + kv.Value + ")");
                }
            }

            data.Look = new AvatarLook(
                JobKey(job),
                look,
                names,
                z,
                hiddenNames,
                weapon,
                hidden != null && hidden.WeaponReplaced,
                hidden != null ? hidden.Expand.Count : 0,
                baked);
            return data;
        }

        // the imported jobs' worn parts (catalog defaults included), as JobLayers resolves them -- only for the AvatarLook record
        AvatarHidden ImportedHidden(CharacterJob job, string look)
        {
            var catalog = JobAvatars(job);

            if (catalog == null || string.IsNullOrEmpty(look))
            {
                return null;
            }

            var selected = ParseLook(look);
            var worn = new Dictionary<string, string>();

            foreach (var part in catalog.parts)
            {
                string code = selected.TryGetValue(part.part, out var value) && !(part.part == "skin" && value == "default")
                    ? value
                    : part.defaultCode;
                worn[part.part] = code;
            }

            return AvatarHiddenFor(JobKey(job), worn);
        }

        // ---------------- character preview textures (edit mode, AssetManager.LoadAvatarPreviewTexture) ----------------
        // The same decode the raid uses for avatar atlases (Resources PNG / DRW1 header / the imported jobs' packs), without the pool or the
        //  instance caches, so the prefab preview can run in the editor without a raid.
        internal static Texture2D LoadAtlasForPreview(string resource)
        {
            if (string.IsNullOrEmpty(resource))
            {
                return null;
            }

            try
            {
                var t = LoadAtlasNow(resource);

                if (t != null)
                {
                    t.hideFlags = HideFlags.HideAndDontSave;
                    TextureKeys.Register(t, resource);
                }

                return t;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CHARACTER_PREVIEW] " + resource + ": " + e.Message);
                return null;
            }
        }

        // the rows of an atlas loaded for the preview (DRW1 header atlases keep their rows out of the PNG)
        internal static int[] TakePreviewAtlasRows(string resource)
        {
            int[] rows;
            return atlasHeaderRows.TryRemove(resource, out rows) ? rows : null;
        }
    }
}
