using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class SkillSourceEntry
        {
            public string key, jobFamily, classification, name, description, levelText, iconResource;
            public string sourcePath, sourceSha256, sourceLabel, numericStatus;
            public bool hasUnresolvedValues;
            public int[] command;
        }

        [Serializable]
        sealed class SkillSourceDocument
        {
            public int schema, sourceRecordCount;
            public string sourceLabel;
            public SkillSourceEntry[] skills;
        }
        SkillSourceDocument skillSources;
        readonly Dictionary<string, Texture2D> skillSourceIcons = new Dictionary<string, Texture2D>();

        readonly Dictionary<string, SkillSourceEntry> importedSkillSources = new Dictionary<string, SkillSourceEntry>();
        Texture2D importedSkillIcons;

        Texture2D ImportedSkillIcon(string resource)
        {
            if (!int.TryParse(resource.Substring("PlayableJobs/".Length), out int icon) || icon < 0)
            {
                return null;
            }

            if (importedSkillIcons == null)
            {
                string path = ImportedJobPath("skill-icons.png");

                if (!System.IO.File.Exists(path))
                {
                    return null;
                }

                importedSkillIcons = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                if (!importedSkillIcons.LoadImage(System.IO.File.ReadAllBytes(path)))
                {
                    return null;
                }
            }

            const int cell = 32;
            int x = icon % 16 * cell, y = importedSkillIcons.height - (icon / 16 + 1) * cell;

            if (y < 0 || x + cell > importedSkillIcons.width)
            {
                return null;
            }

            var texture = new Texture2D(cell, cell, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture.SetPixels(importedSkillIcons.GetPixels(x, y, cell, cell));
            texture.Apply(false, true);
            return texture;
        }

        void LoadSkillSourceCatalog()
        {
            if (skillSources != null)
            {
                return;
            }

            var text = Resources.Load<TextAsset>("SkillSources/catalog");
            skillSources = text == null ? new SkillSourceDocument { skills = new SkillSourceEntry[0] }
                : JsonUtility.FromJson<SkillSourceDocument>(text.text);

            if (skillSources.skills == null)
            {
                skillSources.skills = new SkillSourceEntry[0];
            }

            string file = ImportedJobPath("skills.json");

            if (System.IO.File.Exists(file))
            {
                var added = JsonUtility.FromJson<SkillSourceDocument>(System.IO.File.ReadAllText(file));

                if (added != null && added.skills != null)
                {
                    foreach (var entry in added.skills)
                    {
                        importedSkillSources[entry.key] = entry;
                    }

                    skillSources.skills = skillSources.skills.Concat(added.skills).ToArray();
                }
            }
        }

        SkillSourceEntry SameNamedSkillSource(SkillDef skill)
        {
            LoadSkillSourceCatalog();

            if (importedSkillSources.TryGetValue(skill.Key, out var entry))
            {
                return entry;
            }

            string family = MuseRules.IsPlayable(skill.Id) ? "archer" : "swordman";

            if (family == "archer")
            {
                string key = skill.Key.Substring("muse_".Length);

                if (key == "effectorpower")
                {
                    key = "effectoronpower";
                }

                if (key == "effectorgroove")
                {
                    key = "effectorongroove";
                }

                if (key == "encore")
                {
                    key = "onthestage";
                }

                var exact = skillSources.skills.FirstOrDefault(s => s.jobFamily == family
                    && (s.sourcePath ?? "").EndsWith("/" + key + ".skl", StringComparison.OrdinalIgnoreCase));

                if (exact != null)
                {
                    return exact;
                }
            }

            return skillSources.skills.FirstOrDefault(s => s.jobFamily == family && s.name == skill.Name);
        }

        // 2026-11-19: every row is a PC .skl (Tools/ImportPcSkillTexts.py); iconResource = PcSkillIcons/<job>/<list index> from its [icon]
        Texture2D SourceSkillIcon(SkillSourceEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.iconResource))
            {
                return null;
            }

            Texture2D texture;

            if (!skillSourceIcons.TryGetValue(entry.iconResource, out texture))
            {
                skillSourceIcons[entry.iconResource] = texture = entry.iconResource.StartsWith("PlayableJobs/", StringComparison.Ordinal)
                    ? ImportedSkillIcon(entry.iconResource)
                    : DnfRaidDemo.RaidDemoApp.LoadContentTexture(entry.iconResource);
            }

            return texture;
        }

        bool SelectableRuntimeSkill(int id) => id >= 0 && id < SkillBook.Count && SkillBook.CanUse(LocalJob, (SkillId)id)
            && SkillBook.Get((SkillId)id, LocalJob).Kind != SkillKind.Basic && SkillBook.Get((SkillId)id, LocalJob).Kind != SkillKind.Dodge;
        bool skillHudDrawn;
        // 2026-12-06 follow-up 4: the skill window and the key setting window are uGUI (RaidDemoApp.UiSkill.cs / UiHotkey.cs); the IMGUI behind them
        //  ignores the mouse while the pointer is over one of them or a skill is being dragged onto a quick slot.
        bool SkillWindowBlocksPointer => (skillWindow || hotkeyWindow) && Event.current.isMouse && (draggingSkill >= 0 || UskPointerOver());
        string ElementPotentialPref => JobSlotPref + "/upper-elements";
        bool UpperMagicPreferred => AccountPrefs.GetInt(ElementPotentialPref, 1) != 0;

        void ToggleUpperMagic()
        {
            AccountPrefs.SetInt(ElementPotentialPref, UpperMagicPreferred ? 0 : 1);
            AccountPrefs.Save();
        }
    }
}
