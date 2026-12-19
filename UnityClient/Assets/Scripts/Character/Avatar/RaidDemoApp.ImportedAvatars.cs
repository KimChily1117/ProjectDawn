using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-01 full avatar extraction (Tools/ImportJobAvatarsFull.py): name / lowest .equ id / number of .equ ids / grade tier of the
        //  original items that use the code (empty / 0 / "legacy" when no .equ does), colour board, any provisional-depth layer
        [Serializable]
        sealed class JobAvatarOption
        {
            public string code;
            public int icon;
            public BkLayer[] layers;
            public string name, tier;
            public int id, ids, grade = -1, rarity = -1, palette;
            public bool zGuess;
        }

        [Serializable]
        sealed class JobAvatarPart
        {
            public string part, defaultCode;
            public int bulk;
            public JobAvatarOption[] options;
            [NonSerialized] public string iconPath;
        }

        [Serializable]
        sealed class JobAvatarCatalog
        {
            public JobAvatarPart[] parts;
            [NonSerialized] public Texture2D icons;
        }
        const string JobAvatarPrefix = "PlayableJobs/Avatars/";
        readonly Dictionary<CharacterJob, JobAvatarCatalog> jobAvatarCatalogs = new Dictionary<CharacterJob, JobAvatarCatalog>();
        readonly Dictionary<string, BkLayer[]> jobLookLayers = new Dictionary<string, BkLayer[]>();
        static readonly string[] JobAvatarParts = { "hair", "cap", "face", "neck", "coat", "belt", "pants", "shoes" };
        static readonly string[] JobAvatarLabels = { "머리", "모자", "얼굴", "목가슴", "상의", "허리", "하의", "신발" };

        int jobSlot, jobPage;
        string jobQuery = "", jobFilterKey;
        JobAvatarOption[] jobFiltered;
        Texture2D jobSlotIcons;
        string jobIconPath;

        JobAvatarCatalog JobAvatars(CharacterJob job)
        {
            if (jobAvatarCatalogs.TryGetValue(job, out var catalog))
            {
                return catalog;
            }

            string prefix = JobAvatarPrefix + JobKey(job) + "/";

            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, prefix);
                catalog = JsonUtility.FromJson<JobAvatarCatalog>(File.ReadAllText(Path.Combine(path, "catalog.json")));

                foreach (var part in catalog.parts)
                {
                    foreach (var option in part.options)
                    {
                        foreach (var layer in option.layers)
                        {
                            layer.resource = prefix + layer.resource;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("아바타 목록 " + JobKey(job) + " " + e.Message);
                catalog = null;
            }

            return jobAvatarCatalogs[job] = catalog;
        }

        static Texture2D ReadJobAvatarTexture(string resource)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            try
            {
                byte[] payload;
                int at = resource.LastIndexOf('@');

                if (at >= 0)
                {
                    int split = resource.IndexOf('_', at);
                    long offset = long.Parse(resource.Substring(at + 1, split - at - 1));
                    int count = int.Parse(resource.Substring(split + 1));
                    using (var input = new BinaryReader(File.OpenRead(Path.Combine(
                        Application.streamingAssetsPath,
                        resource.Substring(0, at) + ".pack"))))
                    {
                        if (offset < 0 || count <= 0 || offset > input.BaseStream.Length - count)
                        {
                            throw new InvalidDataException(resource);
                        }

                        input.BaseStream.Position = offset;
                        var encoded = input.ReadBytes(count);

                        if (encoded.Length != count)
                        {
                            throw new EndOfStreamException(resource);
                        }

                        payload = AvatarAtlasHeader(resource, encoded);
                    }
                }
                else
                {
                    payload = File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, resource + ".png"));
                }

                if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref tex, payload, true))
                {
                    throw new InvalidDataException(resource);
                }

                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                return tex;
            }
            catch
            {
                Destroy(tex);
                throw;
            }
        }

        // the untouched default look of a job (creation screen / HUD portrait pass no look); cached, no per-frame string building
        readonly Dictionary<CharacterJob, string> basicJobLooks = new Dictionary<CharacterJob, string>();

        string BasicJobLook(CharacterJob job)
        {
            if (!basicJobLooks.TryGetValue(job, out var s))
            {
                basicJobLooks[job] = s = "job:" + JobKey(job) + "|skin:default";
            }

            return s;
        }

        BkLayer[] JobLayers(CharacterJob job, string look)
        {
            // 2026-12-01 layer audit: the bare default look ("job:<key>|skin:default", nothing changed) is drawn from the catalog defaults too.
            //  The baked PlayableJobs/<job>.png composite (Tools/ImportPlayableJobBodies.py) has the same members but the old weapon depth
            //  (main weapon layer z 0 = behind the body), so every untouched character drew its weapon behind the body.
            if (string.IsNullOrEmpty(look))
            {
                return null;
            }

            string basic = BasicJobLook(job);   // cached string: no per-frame allocation
            if (!(look == basic
                || (look.Length > basic.Length && look[basic.Length] == '|' && look.StartsWith(basic, StringComparison.Ordinal))))
            {
                return null;
            }

            if (jobLookLayers.TryGetValue(look, out var cached))
            {
                return cached;
            }

            var catalog = JobAvatars(job);

            if (catalog == null)
            {
                return null;
            }

            var selected = ParseLook(look);
            var layers = new List<BkLayer>();
            // 2026-12-01 the original [hide equipment] / [hide layer] / [tong avatar] rules, as for the Berserker / Muse (RaidDemoApp.AvatarHide.cs,
            //  StreamingAssets/PlayableJobs/Avatars/<job>/hide.json): worn = every part's drawn code, defaults included. Cache miss only.
            var worn = new Dictionary<string, string>();
            var chosen = new JobAvatarOption[catalog.parts.Length];

            for (int i = 0; i < catalog.parts.Length; i++)
            {
                var part = catalog.parts[i];
                // skin: the "skin:default" of the look prefix = the default body; a later "skin:<code>" (2026-12-01 skin avatars) wins
                string code = selected.TryGetValue(part.part, out var value) && !(part.part == "skin" && value == "default")
                    ? value
                    : part.defaultCode;
                var option = Array.Find(part.options, o => o.code == code);

                if (option == null)
                {
                    return null;
                }

                chosen[i] = option;
                worn[part.part] = code;
            }

            var hidden = AvatarHiddenFor(JobKey(job), worn);

            for (int i = 0; i < catalog.parts.Length; i++)
            {
                AddVisibleLayers(hidden, catalog.parts[i].part, chosen[i].code, chosen[i].layers, layers);
            }

            layers.AddRange(hidden.Expand);

            if (jobLookLayers.Count >= 64)
            {
                jobLookLayers.Clear();
            }

            return jobLookLayers[look] = layers.OrderBy(l => l.z).ThenBy(l => l.resource, StringComparer.Ordinal).ToArray();
        }

        void ApplyJobAvatar(string look)
        {
            localLook = look;

            if (flowMode)
            {
                FlowSendAppearance();
            }
            else
            {
                PlayerPrefs.SetString(LookPref + "/" + JobKey(LocalJob), look);
                PlayerPrefs.Save();
            }
        }

        void DrawJobAvatarWindow()
        {
            var job = LocalJob;
            var panel = new Rect(335, 116, 610, 552);

            if (OriginalChrome(panel, JobName(job) + " · 아바타"))
            {
                inventoryWindow = false;
                return;
            }

            var catalog = JobAvatars(job);

            if (catalog == null)
            {
                Label(new Rect(370, 190, 510, 36), "아바타 리소스를 불러오지 못했습니다.", 16, originalText);
                return;
            }

            if (catalog.icons == null)
            {
                catalog.icons = ReadJobAvatarTexture(JobAvatarPrefix + JobKey(job) + "/icons");
            }

            string basic = "job:" + JobKey(job) + "|skin:default";
            string look = localLook != null && (localLook == basic || localLook.StartsWith(basic + "|", StringComparison.Ordinal))
                ? localLook
                : basic;
            var selection = ParseLook(look);

            if (flowMode && OriginalActionButton(new Rect(354, 155, 70, 26), "장비"))
            {
                flowWardrobe = false;
                return;
            }

            var stage = new Rect(354, 209, 204, 328);
            OriginalPiece("background", 1, stage);
            WorldDraw.BeginGroup(stage);
            DrawImportedPose(job, "idle", Time.unscaledTime, new Vector2(100, 263), 1.65f, 1, Color.white, look: look);
            WorldDraw.EndGroup();

            for (int i = 0; i < JobAvatarParts.Length; i++)
            {
                var tab = new Rect(568 + i % 4 * 88, 160 + i / 4 * 31, 85, 28);

                if (OriginalTab(tab, JobAvatarLabels[i], jobSlot == i))
                {
                    jobSlot = i;
                }
            }

            var part = Array.Find(catalog.parts, p => p.part == JobAvatarParts[jobSlot]);
            Label(new Rect(570, 228, 95, 26), "코드 검색", 14, originalText);
            jobQuery = GUI.TextField(new Rect(656, 227, 253, 26), jobQuery, 16);
            string filterKey = JobKey(job) + "/" + part.part + "/" + jobQuery;

            if (jobFilterKey != filterKey)
            {
                jobFilterKey = filterKey;
                jobFiltered = Array.FindAll(part.options, o => o.code.Contains(jobQuery.Trim()));
                jobPage = 0;
            }

            const int perPage = 30;
            int pages = Math.Max(1, (jobFiltered.Length + perPage - 1) / perPage);
            bool prior = GUI.enabled;
            GUI.enabled = prior && jobPage > 0;

            if (OriginalActionButton(new Rect(570, 570, 65, 28), "이전"))
            {
                jobPage--;
            }

            GUI.enabled = prior && jobPage + 1 < pages;

            if (OriginalActionButton(new Rect(846, 570, 65, 28), "다음"))
            {
                jobPage++;
            }

            GUI.enabled = prior;
            Label(
                new Rect(639, 570, 204, 28),
                (jobPage + 1) + " / " + pages + "  ·  " + jobFiltered.Length + "개",
                14,
                originalText,
                false,
                TextAnchor.MiddleCenter);
            string iconPath = JobAvatarPrefix + JobKey(job) + "/" + part.part + "-icons";

            if (part.bulk > 0 && jobIconPath != iconPath)
            {
                if (jobSlotIcons != null)
                {
                    Destroy(jobSlotIcons);
                }

                jobSlotIcons = ReadJobAvatarTexture(iconPath);
                jobIconPath = iconPath;
            }

            GUI.enabled = prior && (!flowMode || AtTown && !flowBusy && !flowAppearancePending && net?.Dawn != null);
            string current = selection.TryGetValue(part.part, out var selected) ? selected : part.defaultCode;

            for (int i = 0; i < perPage && i + jobPage * perPage < jobFiltered.Length; i++)
            {
                var option = jobFiltered[i + jobPage * perPage];
                var slot = new Rect(570 + i % 6 * 57, 263 + i / 6 * 60, 55, 58);
                bool worn = current == option.code, basicPart = option.code == part.defaultCode;
                OriginalItemSlot(slot, null, worn, false);

                if (option.icon >= 0)
                {
                    bool bulk = option.layers.Length > 0 && option.layers[0].resource.IndexOf('@') >= 0;
                    var tex = bulk ? jobSlotIcons : catalog.icons;
                    int columns = tex.width / 48, rows = tex.height / 48;
                    var uv = new Rect(
                        (option.icon % columns) / (float)columns,
                        1 - (option.icon / columns + 1) / (float)rows,
                        1f / columns,
                        1f / rows);
                    WorldDraw.DrawTextureWithTexCoords(new Rect(slot.x + 9, slot.y + 1, 37, 37), tex, uv);
                }

                string title = basicPart ? (option.code.Length == 0 ? "해제" : "기본") : option.code;
                Label(new Rect(slot.x, slot.y + 36, slot.width, 20), title, 12, worn ? gold : originalText, false, TextAnchor.MiddleCenter);

                if (GUI.Button(slot, GUIContent.none, GUIStyle.none) && !worn)
                {
                    if (basicPart)
                    {
                        selection.Remove(part.part);
                    }
                    else
                    {
                        selection[part.part] = option.code;
                    }

                    string next = basic;

                    foreach (var key in JobAvatarParts)
                    {
                        if (selection.TryGetValue(key, out var code))
                        {
                            next += "|" + key + ":" + code;
                        }
                    }

                    ApplyJobAvatar(next);

                    if (sheets.Count(kv => kv.Key.StartsWith(JobAvatarPrefix, StringComparison.Ordinal)) > 80)
                    {
                        ReleaseWardrobeAtlases();
                    }
                }
            }

            GUI.enabled = GUI.enabled && look != basic;

            if (OriginalActionButton(new Rect(374, 556, 166, 33), "기본 외형으로"))
            {
                ApplyJobAvatar(basic);
            }

            GUI.enabled = prior;
            Label(
                new Rect(355, 617, 558, 27),
                flowAppearancePending ? "외형 저장 중…" : flowMode && flowStatus.StartsWith("코디 저장 실패") ? flowStatus : "부위를 클릭하면 착용합니다.",
                13,
                originalText);
        }
    }
}
