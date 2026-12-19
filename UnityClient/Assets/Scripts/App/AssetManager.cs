using System;
using DnfRaidDemo;
using ProjectDawn.View;
using UnityEngine;

namespace ProjectDawn.App
{
    // Client skeleton phase 2: owns the atlas pool lifecycle (worker threads start, usage save on exit).
    // TODO phase 4+: the pool state and the pump/preload code are still static / instance members of RaidDemoApp
    // (RaidDemoApp.AtlasPool.cs, RaidDemoApp.AtlasPrewarm.cs: they read RaidDemoApp's sheets / textures / sim / the flow state).
    // They move here once the raid state owns those; decode / upload behaviour and budgets are unchanged.
    [DefaultExecutionOrder(-200)]
    public sealed class AssetManager : ManagerBase
    {
        Action saveUsage;
        bool usageSaved;

        public override void Init(AppContext ctx)
        {
            RaidDemoApp.StartAtlasPool(); // worker decode threads (no-op with --no-atlas-pool); used to start lazily on the first pump
        }

        // RaidDemoApp registers its instance-bound save (SaveAtlasUsage) here; the manager decides when the exit save runs.
        public void RegisterUsageSave(Action save)
        {
            saveUsage = save;
        }

        // Exit save, once: called by RaidDemoApp.OnDestroy and by Shutdown, whichever comes first.
        public void SaveUsageOnExit()
        {
            if (usageSaved)
            {
                return;
            }

            usageSaved = true;

            if (saveUsage != null)
            {
                saveUsage();
            }
        }

        // Phase 4.5: backdrop pictures and DungeonMapAssets (the raid world view reads nothing else). Static like the atlas pool, so the
        // edit-mode preview and editor checks without an AppRoot use the same functions. Platform bundles replace MapAssets later.
        public static Texture2D LoadMapTexture(MapLayerSpec layer)
        {
            return MapAssets.LoadLayerTexture(layer);
        }

        public static DungeonMapAsset LoadDungeonMap(string key)
        {
            return MapAssets.LoadDungeonMap(key);
        }

        // Phase 4.6: the plain alpha shader of the world draw passes (Resources/Shaders/WorldAlpha)
        public static Shader LoadWorldShader(string name)
        {
            return Resources.Load<Shader>("Shaders/" + name);
        }

        // 2026-12-05 uGUI windows: an original UI atlas page and its piece index (e.g. WarpPortal/warpportal_atlas, Tools/ImportWarpPortal.py)
        public static Texture2D LoadUiTexture(string key)
        {
            return DnfRaidDemo.RaidDemoApp.LoadContentTexture(key);
        }

        public static TextAsset LoadUiText(string key)
        {
            return Resources.Load<TextAsset>(key);
        }

        // Phase 4.7: the character prefab of a job (Resources/Characters/Character_<job>.prefab, Editor/CharacterPrefabBuilder.cs); null = none
        public static GameObject LoadCharacterPrefab(string jobKey)
        {
            if (string.IsNullOrEmpty(jobKey))
            {
                return null;
            }

            GameObject found;

            if (characterPrefabs.TryGetValue(jobKey, out found) && (found != null || Application.isPlaying))
            {
                return found;
            }

            found = Resources.Load<GameObject>(CharacterFolder + "Character_" + jobKey);
            characterPrefabs[jobKey] = found;
            return found;
        }
        public const string CharacterFolder = "Characters/", CharacterPreviewFolder = "CharacterPreviews/";
        static readonly System.Collections.Generic.Dictionary<string, GameObject> characterPrefabs = new System.Collections.Generic.Dictionary<string, GameObject>();

        // Phase 4.7: the edit-mode preview of a character prefab: its snapshot (Resources/CharacterPreviews/Character_<job>.json) and the original
        // atlases it names, decoded like the raid decodes them (RaidDemoApp.LoadAtlasForPreview). Editor / preview use only.
        public static CharacterSnapshot LoadCharacterSnapshot(string jobKey)
        {
            var text = Resources.Load<TextAsset>(CharacterPreviewFolder + "Character_" + jobKey);

            if (text == null)
            {
                return null;
            }

            var shot = JsonUtility.FromJson<CharacterSnapshot>(text.text);
            Resources.UnloadAsset(text);
            return shot;
        }

        public static Texture2D LoadAvatarPreviewTexture(string resource)
        {
            var t = RaidDemoApp.LoadAtlasForPreview(resource);
            RaidDemoApp.TakePreviewAtlasRows(resource); // the preview places quads from the snapshot; the atlas rows are not needed
            return t;
        }

        public override void Shutdown()
        {
            SaveUsageOnExit();
            saveUsage = null;
        }
    }
}
