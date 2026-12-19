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
        [Serializable]
        sealed class TreeFile
        {
            public TreePage[] pages;
        }

        [Serializable]
        sealed class TreePage
        {
            public string job;
            public TreeNode[] rows;
        }

        [Serializable]
        sealed class TreeNode
        {
            public int id, x, y, icon, rank, level;
            public string name, path;
            public int[] to;
            [NonSerialized] public SkillDef skill;
            public string Title => skill != null ? skill.Name : !string.IsNullOrEmpty(name) ? name : Path.GetFileNameWithoutExtension(path);
        }

        readonly Dictionary<string, Texture2D> treeTextures = new Dictionary<string, Texture2D>();
        TreeFile treeFile;
        CharacterJob treeJob = (CharacterJob)(-1);
        readonly Dictionary<int, TreeNode> visibleNodes = new Dictionary<int, TreeNode>();
        readonly Dictionary<SkillId, TreeNode> cooldownTreeNodes = new Dictionary<SkillId, TreeNode>();
        readonly List<TreeNode> treeNodes = new List<TreeNode>();
        int treeLastRow;

        static string TreePath(string file) => Path.Combine(Application.streamingAssetsPath, "SkillTree", file);

        Texture2D TreeTexture(string key)
        {
            if (treeTextures.TryGetValue(key, out var tex))
            {
                return tex;
            }

            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

            if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref tex, File.ReadAllBytes(TreePath(key + ".png"))))
            {
                throw new InvalidDataException(key);
            }

            treeTextures[key] = tex;
            return tex;
        }

        void DrawSkillGlyph(SkillDef skill, Rect box)
        {
            var icon = SkillIcon(skill);

            if (icon != null)
            {
                WorldDraw.DrawTexture(box, icon, ScaleMode.ScaleToFit);
            }
        }

        void TreeIcon(TreeNode node, Rect box)
        {
            if (node.icon < 0)
            {
                if (node.skill != null)
                {
                    DrawSkillGlyph(node.skill, box);
                }

                return;
            }

            var atlas = TreeTexture("icons");
            int x = node.icon % 16 * 32, y = atlas.height - (1 + node.icon / 16) * 32;
            WorldDraw.DrawTextureWithTexCoords(
                box,
                atlas,
                new Rect((float)x / atlas.width, (float)y / atlas.height, 32f / atlas.width, 32f / atlas.height));
        }

        int TreeSkillIndex(SkillDef skill)
        {
            if (skill.SourceListIndex >= 0)
            {
                return skill.SourceListIndex;
            }

            if (PcSkillIconPath.TryGetValue(skill.Key, out string path)
                || (skill.Icon != null && PcSkillIconPath.TryGetValue(skill.Icon, out path)))
            {
                if (int.TryParse(Path.GetFileName(path), out int id))
                {
                    return id;
                }
            }

            var entry = SameNamedSkillSource(skill);
            return entry != null && int.TryParse(Path.GetFileName(entry.iconResource), out int matched) ? matched : -1;
        }

        void PrepareTree()
        {
            if (treeJob == LocalJob)
            {
                return;
            }

            if (treeFile == null)
            {
                treeFile = JsonUtility.FromJson<TreeFile>(File.ReadAllText(TreePath("layout.json")));
            }

            var page = treeFile.pages.First(p => p.job == JobKey(LocalJob));
            var skills = SkillBook.SkillsForJob(LocalJob).Where(s => SelectableRuntimeSkill((int)s.Id)).ToList();
            var byIndex = skills.GroupBy(TreeSkillIndex).ToDictionary(g => g.Key, g => g.First());
            visibleNodes.Clear();
            treeNodes.Clear();

            foreach (var n in page.rows)
            {
                byIndex.TryGetValue(n.id, out n.skill);
            }

            foreach (var cell in page.rows.GroupBy(n => new Vector2Int(n.x, n.y)))
            {
                // Awakening revisions share cells. The playable version takes precedence.
                var n = cell.FirstOrDefault(v => v.skill != null) ?? cell.Last();
                visibleNodes[n.id] = n;
                treeNodes.Add(n);

                if (n.skill != null)
                {
                    skills.Remove(n.skill);
                }
            }

            treeLastRow = treeNodes.Max(n => n.y);
            int extra = 0, firstExtra = treeLastRow + 1;

            foreach (var skill in skills)
            {
                var n = new TreeNode
                {
                    id = -1,
                    x = extra % 11,
                    y = firstExtra + extra / 11,
                    icon = -1,
                    skill = skill,
                    to = Array.Empty<int>()
                };
                treeNodes.Add(n);
                treeLastRow = n.y;
                extra++;
            }

            cooldownTreeNodes.Clear();

            foreach (var node in treeNodes)
            {
                if (node.skill != null)
                {
                    cooldownTreeNodes[node.skill.Id] = node;
                }
            }

            treeRowLevels.Clear();

            foreach (var row in treeNodes.Where(n => n.id >= 0 && n.y > 0).GroupBy(n => n.y))
            {
                var levels = row.Where(n => n.level > 0).Select(n => n.level).Distinct().OrderBy(v => v).ToArray();

                if (levels.Length > 0)
                {
                    treeRowLevels[row.Key] = levels[0].ToString();
                }
            }

            treeJob = LocalJob;
        }
        readonly Dictionary<int, string> treeRowLevels = new Dictionary<int, string>();
    }
}

