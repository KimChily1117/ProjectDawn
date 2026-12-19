using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-01 full avatar extraction (user: every avatar of the 5 playable jobs with its original item id and name, so a live-server
    //  character lookup can find the worn avatars in the wardrobe search and the player equips from there).
    //   Berserker  Resources/AvatarPc/swordman/items.txt   (Tools/BuildAvatarItemIndex.py)
    //   Muse       Resources/AvatarPc/archer/items.txt
    //   new jobs   StreamingAssets/PlayableJobs/Avatars/<job>/items.tsv   (Tools/ImportJobAvatarsFull.py)
    //  line: id \t part \t code \t grade \t rarity \t status \t name; status "ok" = the (part, code) is a wardrobe option of that job,
    //  anything else (clone / noimage / short / nocode / nofile / nolayers / weapon / aura) = known original item that this client cannot
    //  draw as a wardrobe part (the reason is reported, nothing is substituted).
    //  Loaded lazily on the first search / lookup (no per-frame work); a few MB per family.
    //  API for the live lookup (RaidDemoApp.LiveLookup.cs): WardrobeFindByItemId, WardrobeFindByName, WardrobeItemStatus, WardrobeSearchFor.
    //  number, so the lookup matches by itemName (clone avatars: the clone's itemName is the look).
    public sealed partial class RaidDemoApp
    {
        sealed class AvatarItemRow
        {
            public int Id, Grade, Rarity;
            public string Part, Code, Status, Name;
        }

        sealed class AvatarItemIndex
        {
            public readonly Dictionary<int, AvatarItemRow> ById = new Dictionary<int, AvatarItemRow>();
            public readonly Dictionary<string, List<AvatarItemRow>> ByName = new Dictionary<string, List<AvatarItemRow>>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> SearchExtra = new Dictionary<string, string>(StringComparer.Ordinal); // "part:code" -> tokens
        }
        const string AvatarIdToken = " i"; // id tokens in WardrobeEntry.Search: " i<id>" (numeric search = id prefix)
        readonly Dictionary<string, AvatarItemIndex> avatarIndexes = new Dictionary<string, AvatarItemIndex>(StringComparer.Ordinal);

        static string AvatarFamily(CharacterJob job) => job == CharacterJob.Berserker
            ? "swordman"
            : job == CharacterJob.Muse ? "archer" : IsImportedJob(job) ? JobKey(job) : "";

        static string AvatarNameKey(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }

            var b = new System.Text.StringBuilder(name.Length);

            foreach (char c in name)
            {
                if (!char.IsWhiteSpace(c))
                {
                    b.Append(char.ToLowerInvariant(c));
                }
            }

            return b.ToString();
        }

        AvatarItemIndex AvatarIndex(string family)
        {
            if (string.IsNullOrEmpty(family))
            {
                return null;
            }

            if (avatarIndexes.TryGetValue(family, out var index))
            {
                return index;
            }

            string text = null;

            try
            {
                if (family == "swordman" || family == "archer")
                {
                    var asset = Resources.Load<TextAsset>("AvatarPc/" + family + "/items");

                    if (asset != null)
                    {
                        text = asset.text;
                        Resources.UnloadAsset(asset);
                    }
                }
                else
                {
                    string path = Path.Combine(Application.streamingAssetsPath, JobAvatarPrefix + family + "/items.tsv");

                    if (File.Exists(path))
                    {
                        text = File.ReadAllText(path);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("아바타 아이템 목록 " + family + " " + e.Message);
            }

            index = new AvatarItemIndex();

            if (text != null)
            {
                var extra = new Dictionary<string, System.Text.StringBuilder>(StringComparer.Ordinal);
                int start = 0;

                while (start < text.Length)
                {
                    int end = text.IndexOf('\n', start);

                    if (end < 0)
                    {
                        end = text.Length;
                    }

                    string line = text.Substring(start, end - start).TrimEnd('\r');
                    start = end + 1;

                    if (line.Length == 0 || line[0] == '#')
                    {
                        continue;
                    }

                    var f = line.Split('\t');

                    if (f.Length < 7 || !int.TryParse(f[0], out int id))
                    {
                        continue;
                    }

                    var row = new AvatarItemRow { Id = id, Part = f[1], Code = f[2], Status = f[5], Name = f[6] };
                    int.TryParse(f[3], out row.Grade);
                    int.TryParse(f[4], out row.Rarity);
                    index.ById[id] = row;
                    string key = AvatarNameKey(row.Name);

                    if (key.Length > 0)
                    {
                        if (!index.ByName.TryGetValue(key, out var same))
                        {
                            index.ByName[key] = same = new List<AvatarItemRow>(1);
                        }

                        same.Add(row);
                    }

                    if (row.Status == "ok")
                    {
                        string pc = row.Part + ":" + row.Code;

                        if (!extra.TryGetValue(pc, out var sb))
                        {
                            extra[pc] = sb = new System.Text.StringBuilder();
                        }

                        sb.Append(AvatarIdToken).Append(id);

                        if (row.Name.Length > 0)
                        {
                            sb.Append(' ').Append(row.Name.ToLowerInvariant());
                        }
                    }
                }

                foreach (var kv in extra)
                {
                    index.SearchExtra[kv.Key] = kv.Value.ToString();
                }
            }

            Debug.Log("[AVATAR_INDEX] " + family + " items=" + index.ById.Count + " names=" + index.ByName.Count + " options=" + index.SearchExtra.Count);
            return avatarIndexes[family] = index;
        }

        // id tokens + every original name of the option (lowercase), appended to WardrobeEntry.Search when the list of a part is built
        string AvatarSearchExtra(string family, string part, string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return "";
            }

            var index = AvatarIndex(family);
            return index != null && index.SearchExtra.TryGetValue(part + ":" + code, out var s) ? s : "";
        }

        // ---------- API for the live-server lookup ----------
        bool WardrobeFindByItemId(CharacterJob job, int itemId, out string part, out string code)
        {
            part = code = null;
            var index = AvatarIndex(AvatarFamily(job));

            if (index == null || !index.ById.TryGetValue(itemId, out var row) || row.Status != "ok")
            {
                return false;
            }

            part = row.Part;
            code = row.Code;
            return true;
        }

        // original item name (spaces / case ignored) -> part + code; several items can share a name: the lowest id that is drawable wins
        bool WardrobeFindByName(CharacterJob job, string itemName, out string part, out string code)
        {
            part = code = null;
            var index = AvatarIndex(AvatarFamily(job));

            if (index == null || !index.ByName.TryGetValue(AvatarNameKey(itemName), out var rows))
            {
                return false;
            }

            AvatarItemRow best = null;

            foreach (var r in rows)
            {
                if (r.Status == "ok" && (best == null || r.Id < best.Id))
                {
                    best = r;
                }
            }

            if (best == null)
            {
                return false;
            }

            part = best.Part;
            code = best.Code;
            return true;
        }

        // "ok" / the index status of a known item that cannot be drawn (clone, noimage, short, weapon, aura, ...) / "unknown" (not an
        string WardrobeItemStatus(CharacterJob job, int itemId, string itemName)
        {
            var index = AvatarIndex(AvatarFamily(job));

            if (index == null)
            {
                return "unknown";
            }

            if (itemId > 0 && index.ById.TryGetValue(itemId, out var row))
            {
                return row.Status;
            }

            if (!string.IsNullOrEmpty(itemName) && index.ByName.TryGetValue(AvatarNameKey(itemName), out var rows) && rows.Count > 0)
            {
                foreach (var r in rows)
                {
                    if (r.Status == "ok")
                    {
                        return "ok";
                    }
                }

                return rows[0].Status;
            }

            return "unknown";
        }

        // opens the avatar wardrobe of the local job with this search text (name, part of a name, item id or code); jumps to the first
        //  part (wardrobe order) that has a match. Returns the number of matching options over all parts (0 = none).
        int WardrobeSearchFor(string text)
        {
            text = (text ?? "").Trim();
            inventoryWindow = true;

            if (flowMode)
            {
                flowWardrobe = true;
            }

            weaponCollectionOpen = false;
            wardrobeFilter = 0;
            wardrobeSearch = text;
            inventoryScroll = Vector2.zero;
            wardrobeShownJob = -1;

            if (text.Length == 0)
            {
                return 0;
            }

            // an exact name / id goes straight to its part
            string firstPart = null;

            if (int.TryParse(text, out int id) && WardrobeFindByItemId(LocalJob, id, out var idPart, out _))
            {
                firstPart = idPart;
            }
            else if (WardrobeFindByName(LocalJob, text, out var namePart, out _))
            {
                firstPart = namePart;
            }

            int total = 0;

            foreach (var part in WardrobeParts)
            {
                if (WardrobeMuse && part == "weapon")
                {
                    continue;
                }

                int n = WardrobeShown(part).Count;

                if (n > 0 && firstPart == null)
                {
                    firstPart = part;
                }

                total += n;
            }

            wardrobeShownJob = -1;

            if (firstPart != null)
            {
                inventoryTab = firstPart;
            }

            return total;
        }
    }
}
