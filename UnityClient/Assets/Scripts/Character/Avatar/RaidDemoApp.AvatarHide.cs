using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-11-21 special (tong) avatars (user: "피부 아바타 중에. 세이버 키리토 같은 아바타들은 ... 스페셜아바타라서 아예 전체 아바타로 입혀지거든?
    //  레이어를 맨위로 해야하는건가싶기도해"). The original .equ does not move the skin up; it hides the other parts:
    //   [hide equipment] [hat avatar] [hair avatar] [face avatar] [breast avatar] [coat avatar] [waist avatar] [pants avatar] [shoes avatar]
    //   [hide layer] <every avatar layer-variation value>        (Saber 101580425, Kirito 101580477/478, imperial set skins, ...)
    //  and the same two tags are how ordinary caps hide hair (365 swordman caps), coats hide pants, etc. Rules per (part, code) come from
    //  AvatarPc/<job>/hide.json (Tools/ImportAvatarHideRules.py): a worn part's [hide equipment] slots are not drawn, and no layer of another
    //  worn part whose [layer variation] value is in its [hide layer] list is drawn. The weapon stays ([tooltip only hide equipment] = tooltip).
    //  Applied where a look's layers are built (LayersFor / MuseLayersFor, cached per look string): nothing extra per frame.
    //  2026-12-01: the three new jobs too (JobLayers; rules in StreamingAssets/PlayableJobs/Avatars/<job>/hide.json, layer values stored in
    //  their catalog.json by Tools/ImportJobAvatarHideRules.py). Their [expand ani] blocks are not imported (no expand section).
    //  Not handled (미확인, listed in each rule's notes): [expand ani] extra coat/weapon layers, [spectrum avatar], [partial hide layer],
    //  [character hide layer set|nonset], [virtual character hide layer], [hide avatar in town], [hide grow avatar].
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class AvatarHideRule
        {
            public string part, code, name;
            public int id;
            public string[] hide, notes, otherSlots;
            public int[] hideValues;
            public bool tong;
        }

        [Serializable]
        class AvatarHideDefault
        {
            public string part, letter;
            public int value;
        }

        [Serializable]
        class AvatarHideValue
        {
            public string part, code;
            public string[] letters;
            public int[] values;
        }

        // 2026-11-21 round 2: [expand ani] of the tong skins (Tools/ImportSpecialAvatarExpand.py) and the 2025 Kirito options
        [Serializable]
        class AvatarExpandLayer
        {
            public string resource, script;
            public int width, height, z, value;
            public bool zGuess;
        }

        [Serializable]
        class AvatarExpand
        {
            public string part, code, name, type, kind;
            public int id, order;
            public AvatarExpandLayer[] layers;
            public string[] emptyImages;
            [NonSerialized] public BkLayer[] Drawn;
        }

        [Serializable]
        class AvatarExtraOption
        {
            public string part, code, @base, name, tier;
            public int id, grade, rarity, icon;
            public BkLayer[] layers;
        }

        [Serializable]
        class AvatarHideDoc
        {
            public string job;
            public AvatarHideRule[] rules;
            public AvatarHideDefault[] defaults;
            public AvatarHideValue[] values;
            public AvatarExpand[] expand;
            public AvatarExtraOption[] extraOptions;
        }

        sealed class AvatarHideTable
        {
            public readonly Dictionary<string, AvatarHideRule> Rules = new Dictionary<string, AvatarHideRule>();
            public readonly Dictionary<string, int> Defaults = new Dictionary<string, int>();   // "part:letter" -> value
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();     // "part:code:letter" -> value (exceptions)
            public readonly Dictionary<string, AvatarExpand> Expand = new Dictionary<string, AvatarExpand>(); // "part:code" -> [expand ani]
            public AvatarExtraOption[] Extra = new AvatarExtraOption[0];
        }
        static readonly Dictionary<string, AvatarHideTable> avatarHideTables = new Dictionary<string, AvatarHideTable>();
        static readonly bool avatarHideOn = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-avatar-hide") < 0;
        static readonly bool expandWeaponAdds = Array.IndexOf(Environment.GetCommandLineArgs(), "--expand-weapon-add") >= 0;

        static AvatarHideTable AvatarHide(string job)
        {
            AvatarHideTable table;

            if (avatarHideTables.TryGetValue(job, out table))
            {
                return table;
            }

            table = new AvatarHideTable();
            avatarHideTables[job] = table;
            var text = Resources.Load<TextAsset>("AvatarPc/" + job + "/hide");
            AvatarHideDoc doc;

            if (text != null)
            {
                doc = JsonUtility.FromJson<AvatarHideDoc>(text.text);
                Resources.UnloadAsset(text);
            }
            else
            {
                // 2026-12-01 the three new jobs: StreamingAssets/PlayableJobs/Avatars/<job>/hide.json next to their catalog
                //  (Tools/ImportJobAvatarHideRules.py; their layer values are stored per layer in catalog.json, BkLayer.value)
                string path = Path.Combine(Application.streamingAssetsPath, JobAvatarPrefix + job + "/hide.json");

                try
                {
                    doc = File.Exists(path) ? JsonUtility.FromJson<AvatarHideDoc>(File.ReadAllText(path)) : null;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[AVATAR_HIDE] job=" + job + " " + e.Message);
                    doc = null;
                }

                if (doc == null)
                {
                    Debug.Log("[AVATAR_HIDE] job=" + job + " table=missing");
                    return table;
                }
            }

            int tong = 0;

            foreach (var r in doc.rules ?? new AvatarHideRule[0])
            {
                table.Rules[r.part + ":" + r.code] = r;

                if (r.tong)
                {
                    tong++;
                }
            }

            foreach (var d in doc.defaults ?? new AvatarHideDefault[0])
            {
                table.Defaults[d.part + ":" + d.letter] = d.value;
            }

            foreach (var v in doc.values ?? new AvatarHideValue[0])
            {
                for (int i = 0; v.letters != null && v.values != null && i < v.letters.Length && i < v.values.Length; i++)
                {
                    table.Values[v.part + ":" + v.code + ":" + v.letters[i]] = v.values[i];
                }
            }

            foreach (var e in doc.expand ?? new AvatarExpand[0])
            {
                var drawn = new List<BkLayer>();

                foreach (var l in e.layers ?? new AvatarExpandLayer[0])
                {
                    drawn.Add(new BkLayer { resource = l.resource, width = l.width, height = l.height, z = l.z, zGuess = l.zGuess });
                }

                e.Drawn = drawn.ToArray();
                table.Expand[e.part + ":" + e.code] = e;
            }

            table.Extra = doc.extraOptions ?? new AvatarExtraOption[0];
            Debug.Log("[AVATAR_HIDE] job=" + job + " rules=" + table.Rules.Count + " tong=" + tong + " expand=" + table.Expand.Count + " extraOptions=" + table.Extra.Length + " enabled=" + avatarHideOn);
            return table;
        }

        // The rule of a worn (part, code), or null. Used by the wardrobe text too.
        static AvatarHideRule AvatarHideRuleOf(string job, string part, string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return null;
            }

            AvatarHideRule rule;
            return AvatarHide(job).Rules.TryGetValue(part + ":" + code, out rule) ? rule : null;
        }

        // What the worn parts hide: slots (part names) and layer values (value -> the part that hides it). Both empty for most looks.
        // Expand = layers the worn skin's [expand ani] adds; WeaponReplaced = an [ani equiped type] weapon block takes the weapon's place
        sealed class AvatarHidden
        {
            public readonly HashSet<string> Parts = new HashSet<string>();
            public readonly Dictionary<int, string> Values = new Dictionary<int, string>();
            public string Job;
            public readonly List<BkLayer> Expand = new List<BkLayer>();
            public bool WeaponReplaced;
        }

        static AvatarHidden AvatarHiddenFor(string job, Dictionary<string, string> worn)
        {
            var hidden = new AvatarHidden { Job = job };

            if (!avatarHideOn || worn == null)
            {
                return hidden;
            }

            var table = AvatarHide(job);

            // [expand ani] of a worn part (only tong skins carry one in the imported data). Weapon type: the block is drawn in the weapon's
            //  place -- Saber's own sword is part of her body image (sm_body80000) and her lswd9000c/b expand images are blank in all 242
            //  frames, so adding would show two swords; with the replacement the equipped greatsword is not drawn (Research/
            //  LOADING-SPECIAL-AVATAR-20261121.md 11장; engine code not read = 미확인, --expand-weapon-add draws the equipped weapon too).
            foreach (var kv in worn)
            {
                AvatarExpand e;

                if (string.IsNullOrEmpty(kv.Value) || !table.Expand.TryGetValue(kv.Key + ":" + kv.Value, out e))
                {
                    continue;
                }

                if (e.Drawn != null)
                {
                    hidden.Expand.AddRange(e.Drawn);
                }

                if (e.type == "weapon" && !expandWeaponAdds)
                {
                    hidden.WeaponReplaced = true;
                }
            }

            if (table.Rules.Count == 0)
            {
                return hidden;
            }

            // slots first, then the values of the parts that are still drawn (a hidden part's own list does not apply -- 미확인 in the
            //  engine, makes no difference for the imported data: only tong skins hide caps/coats, and they hide everything themselves)
            foreach (var kv in worn)
            {
                AvatarHideRule rule;

                if (string.IsNullOrEmpty(kv.Value) || !table.Rules.TryGetValue(kv.Key + ":" + kv.Value, out rule) || rule.hide == null)
                {
                    continue;
                }

                foreach (var slot in rule.hide)
                {
                    if (slot != kv.Key)
                    {
                        hidden.Parts.Add(slot);
                    }
                }
            }

            foreach (var kv in worn)
            {
                if (hidden.Parts.Contains(kv.Key))
                {
                    continue;
                }

                AvatarHideRule rule;

                if (string.IsNullOrEmpty(kv.Value)
                    || !table.Rules.TryGetValue(kv.Key + ":" + kv.Value, out rule)
                    || rule.hideValues == null)
                {
                    continue;
                }

                foreach (int v in rule.hideValues)
                {
                    if (!hidden.Values.ContainsKey(v))
                    {
                        hidden.Values[v] = kv.Key;
                    }
                }
            }

            return hidden;
        }

        // Adds an option's layers unless its part is hidden; layers whose [layer variation] value another worn part hides are left out.
        static void AddVisibleLayers(AvatarHidden hidden, string part, BkOption option, List<BkLayer> into)
        {
            if (option != null)
            {
                AddVisibleLayers(hidden, part, option.code, option.layers, into);
            }
        }

        static void AddVisibleLayers(AvatarHidden hidden, string part, string code, BkLayer[] layers, List<BkLayer> into)
        {
            if (layers == null)
            {
                return;
            }

            if (hidden == null || hidden.Parts.Count == 0 && hidden.Values.Count == 0)
            {
                into.AddRange(layers);
                return;
            }

            if (hidden.Parts.Contains(part))
            {
                return;
            }

            if (hidden.Values.Count == 0)
            {
                into.AddRange(layers);
                return;
            }

            var table = AvatarHide(hidden.Job);

            foreach (var layer in layers)
            {
                int value;
                string by;

                if (LayerValue(table, part, code, layer, out value) && hidden.Values.TryGetValue(value, out by) && by != part)
                {
                    continue;
                }

                into.Add(layer);
            }
        }

        // the layer's stored value (new jobs), else "AvatarPc/swordman/hair/2101d" (also Art/avatar/..., AvatarImport/avatar/...) -> letter "d"
        //  -> its [layer variation] value
        static bool LayerValue(AvatarHideTable table, string part, string code, BkLayer layer, out int value)
        {
            value = layer.value;

            if (value != 0)
            {
                return true;
            }

            string resource = layer.resource;

            if (string.IsNullOrEmpty(resource) || string.IsNullOrEmpty(code))
            {
                return false;
            }

            int slash = resource.LastIndexOf('/');
            string name = slash >= 0 ? resource.Substring(slash + 1) : resource;

            if (!name.StartsWith(code, StringComparison.Ordinal) || name.Length <= code.Length)
            {
                return false;
            }

            string letter = name.Substring(code.Length);
            return table.Values.TryGetValue(part + ":" + code + ":" + letter, out value)
                || table.Defaults.TryGetValue(part + ":" + letter, out value);
        }

        // The options a doc's catalog lacks: the 2025 Kirito .equ share codes 80200 / 80300 with the plain Kirito (first .equ = no expand),
        static void AddAvatarExtraOptions(BkDoc doc, string job)
        {
            if (doc == null || doc.parts == null)
            {
                return;
            }

            foreach (var x in AvatarHide(job).Extra)
            {
                BkPart part = null;

                foreach (var p in doc.parts)
                {
                    if (p.part == x.part)
                    {
                        part = p;
                        break;
                    }
                }

                if (part == null)
                {
                    continue;
                }

                bool known = false;

                foreach (var o in part.options)
                {
                    if (o.code == x.code)
                    {
                        known = true;
                        break;
                    }
                }

                if (known)
                {
                    continue;
                }

                var list = new List<BkOption>(part.options);
                list.Add(new BkOption
                {
                    code = x.code,
                    name = x.name,
                    tier = x.tier,
                    grade = x.grade,
                    rarity = x.rarity,
                    id = x.id,
                    ids = 1,
                    icon = x.icon,
                    layers = x.layers ?? new BkLayer[0]
                });
                part.options = list.ToArray();
            }
        }

        // Wardrobe hover text: what the original says this option hides ("" when nothing).
        static string AvatarHideText(string job, string part, string code)
        {
            var rule = AvatarHideRuleOf(job, part, code);

            if (rule == null || (rule.hide == null || rule.hide.Length == 0) && !rule.tong)
            {
                return "";
            }

            var names = new List<string>();

            if (rule.hide != null)
            {
                foreach (var slot in rule.hide)
                {
                    names.Add(AvatarSlotName(slot));
                }
            }

            AvatarExpand e;
            string expand = AvatarHide(job).Expand.TryGetValue(part + ":" + code, out e)
                ? (e.type == "weapon" ? "  ·  무기 자리 대체(확장 애니, 이미지 없음)" : "  ·  확장 레이어 " + (e.Drawn != null ? e.Drawn.Length : 0) + "장")
                : "";
            return (rule.tong ? "통 아바타 · " : "") + (names.Count > 0 ? "원본 숨김: " + string.Join("·", names.ToArray()) : "") + expand;
        }

        static string AvatarSlotName(string slot)
        {
            switch (slot)
            {
                case "cap":
                    return "모자";
                case "hair":
                    return "머리";
                case "face":
                    return "얼굴";
                case "neck":
                    return "목가슴";
                case "coat":
                    return "상의";
                case "belt":
                    return "허리";
                case "pants":
                    return "하의";
                case "shoes":
                    return "신발";
                case "skin":
                    return "피부";
                default:
                    return slot;
            }
        }
    }
}
