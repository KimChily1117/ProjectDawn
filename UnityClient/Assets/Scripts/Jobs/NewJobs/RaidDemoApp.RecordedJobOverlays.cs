using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class RecordedOverlayFrame
        {
            public int ms, body;
            public int[] draws;
        }

        [Serializable]
        sealed class RecordedOverlaySkill
        {
            public string key, clock;
            public string[] images;
            public int duration;
            public RecordedOverlayFrame[] frames;
        }

        [Serializable]
        sealed class RecordedOverlayBank
        {
            public RecordedOverlaySkill[] skills;
            public int[] patches;
        }
        RecordedOverlayBank recordedOverlayBank;
        bool recordedOverlayRead;
        readonly Dictionary<string, RecordedOverlaySkill> recordedOverlays = new Dictionary<string, RecordedOverlaySkill>();
        readonly Dictionary<int, Texture2D> recordedOverlayPages = new Dictionary<int, Texture2D>();

        RecordedOverlaySkill FindRecordedOverlay(string key)
        {
            if (!recordedOverlayRead)
            {
                recordedOverlayRead = true;
                string path = ImportedJobPath("recorded-overlays.json");

                if (File.Exists(path))
                {
                    try
                    {
                        recordedOverlayBank = JsonUtility.FromJson<RecordedOverlayBank>(File.ReadAllText(path));

                        foreach (var item in recordedOverlayBank.skills)
                        {
                            recordedOverlays.Add(item.key, item);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError("Playable source overlay: " + ex.Message);
                    }
                }
            }

            RecordedOverlaySkill row;

            if (key == null || !recordedOverlays.TryGetValue(key, out row))
            {
                return null;
            }

            // 2026-11-29: the first time a skill's overlay is looked up, its pages are decoded on the atlas pool's worker threads.
            if (recordedOverlayAsked.Add(key))
            {
                int[] patch = recordedOverlayBank.patches;

                foreach (var frame in row.frames)
                {
                    for (int j = 0; j + 8 < frame.draws.Length; j += 9)
                    {
                        int page = patch[5 * frame.draws[j]];

                        if (!recordedOverlayPages.ContainsKey(page))
                        {
                            RequestAtlasFile(RecordedPageKey(page), ImportedJobPath("recorded-fx-" + page + ".png"));
                        }
                    }
                }
            }

            return row;
        }

        static string RecordedPageKey(int page) => "file:PlayableJobs/recorded-fx-" + page;
        readonly HashSet<string> recordedOverlayAsked = new HashSet<string>();

        Texture2D RecordedOverlayPage(int page)
        {
            Texture2D texture;

            if (recordedOverlayPages.TryGetValue(page, out texture))
            {
                return texture;
            }

            if (TakePooledAtlas(RecordedPageKey(page), out texture))
            {
                recordedOverlayPages[page] = texture;
                return texture;
            }

            Debug.Log("[JOB_FX] sync recorded page=" + page);
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, File.ReadAllBytes(ImportedJobPath("recorded-fx-" + page + ".png")), true))
            {
                Destroy(texture);
                texture = null;
            }

            if (texture != null)
            {
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
            }

            recordedOverlayPages[page] = texture;
            return texture;
        }

        // Match the recorded caster's IMG pose to the live PC ANI clock. Never schedule a hit from a recording.
        static RecordedOverlayFrame RecordedOverlayAt(RecordedOverlaySkill row, int pose, float fraction)
        {
            int a = -1, b = -1;

            for (int i = 0; i < row.frames.Length; i++)
            {
                if (row.frames[i].body == pose)
                {
                    if (b >= 0)
                    {
                        return null; // A repeated pose after a different pose is ambiguous.
                    }

                    if (a < 0)
                    {
                        a = i;
                    }
                }
                else if (a >= 0 && b < 0)
                {
                    b = i;
                }
            }

            if (a < 0)
            {
                return null;
            }

            int end = b < 0 ? row.duration : row.frames[b].ms;
            float ms = Mathf.Lerp(row.frames[a].ms, end, Mathf.Clamp01(fraction));
            int next = a + 1;

            while (next < row.frames.Length && row.frames[next].ms <= ms && row.frames[next].ms < end)
            {
                next++;
            }

            return row.frames[next - 1];
        }

        static RecordedOverlayFrame RecordedAtTime(RecordedOverlaySkill row, float seconds)
        {
            if (row == null || row.frames.Length == 0 || seconds < 0 || seconds * 1000 >= row.duration)
            {
                return null;
            }

            int lo = 0, hi = row.frames.Length;

            while (lo < hi)
            {
                int m = (lo + hi) / 2;

                if (row.frames[m].ms <= seconds * 1000)
                {
                    lo = m + 1;
                }
                else
                {
                    hi = m;
                }
            }

            return lo > 0 ? row.frames[lo - 1] : null;
        }

        void DrawElementalStates(PlayerState p, Vector2 at, bool front)
        {
            if (p.Job != CharacterJob.FemaleElementalist || p.Hp <= 0)
            {
                return;
            }

            if (p.RestoredAuraShield)
            {
                DrawRecordedPlayerState("elementalist_37@shield", sim.Elapsed, at, p, front);
            }

            // 2026-12-01 r3: the original mark / rune ANIs (DrawElementStateTracks) retire the 2024 replay loops they replace; the Assimilate sphere
            ReadJobEffects();

            if (p.RestoredMightyRune)
            {
                if (!(importedStateRunes && p.RestoredPreAssimilateProfile) && !(importedStateSpheres && !p.RestoredPreAssimilateProfile))
                {
                    DrawRecordedPlayerState("elementalist_33@runes", sim.Elapsed, at, p, front);
                }
            }
            else if (p.RestoredElementBurn && !importedStateMarks)
            {
                DrawRecordedPlayerState("elementalist_29@marks", sim.Elapsed, at, p, front);
            }
        }

        void DrawRecordedPlayerState(string binding, float authoritativeAge, Vector2 foot, PlayerState p, bool front)
        {
            var row = FindRecordedOverlay(binding);

            if (row == null || row.duration <= 0)
            {
                return;
            }

            var sample = RecordedAtTime(row, Mathf.Repeat(Mathf.Max(0, authoritativeAge), row.duration * .001f));
            DrawRecordedOverlay(row, sample, foot, 1.15f, p.Facing, new Color(1, 1, 1, ImportedPartyEffectAlpha(p.Id)), front);
        }

        void DrawRecordedOverlay(
            RecordedOverlaySkill row,
            RecordedOverlayFrame sample,
            Vector2 foot,
            float scale,
            int facing,
            Color tint,
            bool front)
        {
            if (sample == null || !ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            int[] d = sample.draws, patch = recordedOverlayBank.patches;
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;

            try
            {
                if (facing < 0)
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), foot);
                }

                for (int j = 0; j + 8 < d.Length; j += 9)
                {
                    if ((d[j + 3] != 0) != front)
                    {
                        continue;
                    }

                    int k = 5 * d[j];
                    var page = RecordedOverlayPage(patch[k]);

                    if (page == null)
                    {
                        continue;
                    }

                    var rect = new Rect(foot.x + d[j + 1] * scale, foot.y + d[j + 2] * scale, patch[k + 3] * scale, patch[k + 4] * scale);
                    var uv = new Rect(patch[k + 1] / (float)page.width, 1 - (patch[k + 2] + patch[k + 4]) / (float)page.height,
                        patch[k + 3] / (float)page.width, patch[k + 4] / (float)page.height);

                    if (galleryOriginalDraws)
                    {
                        CaptureOriginalSkillDraw(row.images[d[j + 5]], d[j + 6], row.key, foot, scale, facing, d[j + 7], d[j + 8], true);
                    }

                    if (d[j + 4] != 0)
                    {
                        if (jobAdditive == null)
                        {
                            var sh = Resources.Load<Shader>("Shaders/AlphaAdditive");

                            if (sh != null)
                            {
                                jobAdditive = new Material(sh);
                            }
                        }

                        if (jobAdditive != null)
                        {
                            WorldDraw.DrawTexture(rect, page, uv, 0, 0, 0, 0, tint, jobAdditive);
                        }
                    }
                    else
                    {
                        GUI.color = tint;
                        WorldDraw.DrawTextureWithTexCoords(rect, page, uv, true);
                    }
                }
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
            }
        }
    }
}

