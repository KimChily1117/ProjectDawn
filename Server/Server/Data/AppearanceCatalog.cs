using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
namespace Server.Data
{
    public static class AppearanceCatalog
    {
        static Dictionary<string, string[]> allowed;
        // Mobile removal round 1 (2026-11-19): only PC looks exist. The Berserker uses the PC avatar allow list (AppearanceAllowList.json,
        //  null / empty = bk.defaultLook); the Muse default is the PC token below (the client draws MusePc/bodies.json defaultLook for it).
        public const string MusePcDefault = "job:muse|skin:default";
        // PC equipment round 2 (2026-11-19): the Muse look may carry the equipped bow's archer avatar weapon ("|weapon:sbow:3501", allow-list
        //  key archerWeapon).
        // PC avatar import (2026-11-19): the Muse wears PC archer avatar parts too: "job:muse|skin:<code>|hair:<code>|...|weapon:<kind>:<code>",
        //  each part checked against the allow-list key "archer<Part>" (AvatarPc/archer catalog, Tools/SyncAvatarCatalog.py). "skin:default"
        //  (= MusePc/bodies.json defaultLook) stays valid, alone or with parts / a weapon.
        static readonly string[] ArcherParts = { "skin", "hair", "cap", "face", "neck", "coat", "belt", "pants", "shoes" };

        public static bool Valid(string look, int job)
        {
            if (job == 1)
            {
                return ValidMuse(look);
            }

            if (job == 0)
            {
                return Valid(look);
            }

            var preset = PcDefault(job);

            if (preset == null || look == null || look.Length > 512)
            {
                return false;
            }

            if (look == preset)
            {
                return true;
            }

            if (!look.StartsWith(preset + "|", StringComparison.Ordinal))
            {
                return false;
            }

            string key = preset.Substring(4, preset.IndexOf('|') - 4);

            if (!PlayableOptions.Value.TryGetValue(key, out var parts))
            {
                return false;
            }

            var seen = new HashSet<string>();

            foreach (string pair in look.Substring(preset.Length + 1).Split('|'))
            {
                int split = pair.IndexOf(':');

                if (split < 1)
                {
                    return false;
                }

                string part = pair.Substring(0, split);

                if (!seen.Add(part) || !parts.TryGetValue(part, out var options) || Array.IndexOf(options, pair.Substring(split + 1)) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        static bool PlayableAllowed(string preset, string part, string code)
        {
            string key = preset.Substring(4, preset.IndexOf('|') - 4);
            return PlayableOptions.Value.TryGetValue(key, out var parts)
                && parts.TryGetValue(part, out var options)
                && Array.IndexOf(options, code) >= 0;
        }
        static readonly Lazy<Dictionary<string, Dictionary<string, string[]>>> PlayableOptions =
         new Lazy<Dictionary<string, Dictionary<string, string[]>>>(() =>
         {
             using (var reader = new StreamReader(typeof(AppearanceCatalog).Assembly.GetManifestResourceStream("Server.PlayableAvatarOptions.json")))
             {
                 return JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, string[]>>>(reader.ReadToEnd());
             }
         });

        static bool ValidMuse(string look)
        {
            if (look == null || look.Length > 512 || !look.StartsWith("job:muse|", StringComparison.Ordinal))
            {
                return false;
            }

            var seen = new HashSet<string>();

            foreach (var entry in look.Substring(9).Split('|'))
            {
                int split = entry.IndexOf(':');

                if (split <= 0)
                {
                    return false;
                }

                string part = entry.Substring(0, split), code = entry.Substring(split + 1);

                if (!seen.Add(part))
                {
                    return false;
                }

                if (part == "weapon")
                {
                    if (!Allowed("archerWeapon", code))
                    {
                        return false;
                    }

                    continue;
                }

                if (Array.IndexOf(ArcherParts, part) < 0)
                {
                    return false;
                }

                if (part == "skin" && code == "default")
                {
                    continue;
                }

                if (!Allowed("archer" + char.ToUpperInvariant(part[0]) + part.Substring(1), code))
                {
                    return false;
                }
            }

            return seen.Contains("skin");
        }

        static bool Allowed(string key, string code)
        {
            Load();
            return allowed != null && allowed.TryGetValue(key, out var c) && Array.IndexOf(c, code) >= 0;
        }

        static void Load()
        {
            if (allowed == null)
            {
                try
                {
                    allowed = JsonConvert.DeserializeObject<Dictionary<string, string[]>>(File.ReadAllText(Path.Combine(
                        ConfigManager.Config.dataPath,
                        "AppearanceAllowList.json")));
                }
                catch { }
            }
        }

        // the Berserker PC default look (Art/berserker.json defaultLook, written by Tools/SyncAvatarCatalog.py)
        public static string BerserkerDefaultLook()
        {
            Load();
            return allowed != null && allowed.TryGetValue("_berserkerDefaultLook", out var d) && d.Length > 0 ? d[0] : null;
        }

        // the look with its weapon part set to an equipped PC weapon's avatar code (null when the code has no imported avatar weapon)
        public static string WithWeapon(int job, string look, string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return null;
            }

            if (job == 1)
            {
                if (!Allowed("archerWeapon", code))
                {
                    return null;
                }

                // keep the Muse's avatar parts, replace / add only the weapon part
                if (!ValidMuse(look))
                {
                    return MusePcDefault + "|weapon:" + code;
                }

                var muse = new List<string>();
                bool put = false;

                foreach (var entry in look.Split('|'))
                {
                    if (entry.StartsWith("weapon:", StringComparison.Ordinal))
                    {
                        muse.Add("weapon:" + code);
                        put = true;
                    }
                    else
                    {
                        muse.Add(entry);
                    }
                }

                if (!put)
                {
                    muse.Add("weapon:" + code);
                }

                var joined = string.Join("|", muse);
                return ValidMuse(joined) ? joined : MusePcDefault + "|weapon:" + code;
            }

            // 2026-12-01 the three new jobs: the look keeps its parts, the weapon part becomes the equipped weapon's own look of that job
            //  (RaidJobWeaponLooks, an option of the job's "weapon" part in Data/PlayableAvatarOptions.json)
            if (job >= 2)
            {
                var preset = PcDefault(job);

                if (preset == null || !PlayableAllowed(preset, "weapon", code))
                {
                    return null;
                }

                if (!Valid(look, job))
                {
                    look = preset;
                }

                var kept = new List<string>();
                bool swapped = false;

                foreach (var entry in look.Split('|'))
                {
                    if (entry.StartsWith("weapon:", StringComparison.Ordinal))
                    {
                        kept.Add("weapon:" + code);
                        swapped = true;
                    }
                    else
                    {
                        kept.Add(entry);
                    }
                }

                if (!swapped)
                {
                    kept.Add("weapon:" + code);
                }

                var worn = string.Join("|", kept);
                return Valid(worn, job) ? worn : null;
            }

            if (job != 0 || !Allowed("weapon", code))
            {
                return null;
            }

            if (string.IsNullOrEmpty(look))
            {
                look = BerserkerDefaultLook();
            }

            if (string.IsNullOrEmpty(look))
            {
                return null;
            }

            var parts = new List<string>();
            bool set = false;

            foreach (var entry in look.Split('|'))
            {
                if (entry.StartsWith("weapon:", StringComparison.Ordinal))
                {
                    parts.Add("weapon:" + code);
                    set = true;
                }
                else
                {
                    parts.Add(entry);
                }
            }

            if (!set)
            {
                parts.Add("weapon:" + code);
            }

            var result = string.Join("|", parts);
            return Valid(result) ? result : null;
        }

        public static string PcDefault(int job)
        {
            switch ((DnfRaidDemo.CharacterJob)job)
            {
                case DnfRaidDemo.CharacterJob.Muse:
                    return MusePcDefault;
                case DnfRaidDemo.CharacterJob.FemaleDarkTemplar:
                    return "job:darktemplar|skin:default";
                case DnfRaidDemo.CharacterJob.FemaleElementalist:
                    return "job:elementalist|skin:default";
                case DnfRaidDemo.CharacterJob.FemaleNenMaster:
                    return "job:nenmaster|skin:default";
                default:
                    return null;
            }
        }

        // A stored look from the deleted DNFM wardrobes (job:swordsmanmobile|..., any Muse look other than the PC default) is reset to the
        //  PC default of the job when the character is listed or loaded.
        public static bool IsRemovedMobileLook(int job, string look)
        {
            if (PcDefault(job) != null)
            {
                return !Valid(look, job);
            }

            return look != null
                && (look.StartsWith(
                    "job:swordsmanmobile|",
                    StringComparison.Ordinal) || look.StartsWith("job:muse|", StringComparison.Ordinal));
        }

        public static bool Valid(string look)
        {
            if (look == null || look.Length > 512)
            {
                return false;
            }

            Load();

            if (allowed == null)
            {
                return false;
            }

            var seen = new HashSet<string>();

            foreach (var entry in look.Split('|'))
            {
                int split = entry.IndexOf(':');

                if (split <= 0)
                {
                    return false;
                }

                string part = entry.Substring(0, split), code = entry.Substring(split + 1);

                if (part.StartsWith("archer", StringComparison.Ordinal) || part.StartsWith("_", StringComparison.Ordinal))
                {
                    return false; // allow-list keys that are not Berserker look parts
                }

                if (!seen.Add(part) || !allowed.TryGetValue(part, out var choices) || Array.IndexOf(choices, code) < 0)
                {
                    return false;
                }
            }

            return seen.Contains("skin");
        }
    }
}
