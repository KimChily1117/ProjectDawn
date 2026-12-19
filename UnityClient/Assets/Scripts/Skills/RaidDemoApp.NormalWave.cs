using ProjectDawn.View;
using System;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class NormalWaveFrame
        {
            public int x, y, w, h, ox, oy, ms;
            public float angle;
        }

        [Serializable]
        sealed class NormalWaveSheet
        {
            public NormalWaveFrame[] wave, slash;
        }
        NormalWaveSheet normalWaveSheet;
        Texture2D normalWaveTexture;
        bool normalWaveRead;

        void DrawNormalWaves()
        {
            if (!ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            foreach (var zone in sim.Zones)
            {
                if (!zone.FromPlayer || zone.Skill != (int)SkillId.NormalWave || zone.RoomId != ViewedRoom)
                {
                    continue;
                }

                if (!normalWaveRead)
                {
                    normalWaveRead = true;
                    var dir = Path.Combine(Application.streamingAssetsPath, "SkillTree");

                    try
                    {
                        normalWaveSheet = JsonUtility.FromJson<NormalWaveSheet>(File.ReadAllText(Path.Combine(dir, "NormalWave.json")));
                        normalWaveTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                        if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref normalWaveTexture, File.ReadAllBytes(Path.Combine(dir, "NormalWave.png"))))
                        {
                            throw new InvalidDataException("Invalid Normal Wave image");
                        }

                        normalWaveTexture.filterMode = FilterMode.Bilinear;
                        normalWaveTexture.wrapMode = TextureWrapMode.Clamp;
                    }
                    catch (Exception ex)
                    {
                        normalWaveSheet = null;
                        Debug.LogError("Normal Wave art: " + ex.Message);
                    }
                }

                if (normalWaveSheet == null)
                {
                    return;
                }

                Vector2 origin = RaidNormalWave.Origin(zone);
                Vector2 foot = origin - new Vector2(RaidNormalWave.SpawnX * zone.Facing, 0);
                DrawNormalWaveTrack(zone, normalWaveSheet.slash, zone.Age + RaidNormalWave.Release, foot, 1.15f, "normalwaveslash.ani");
                DrawNormalWaveTrack(zone, normalWaveSheet.wave, zone.Age, origin, 1.15f * RaidNormalWave.Scale, "normalwavefire.ani");
            }
        }

        void DrawNormalWaveTrack(AttackZone zone, NormalWaveFrame[] frames, float age, Vector2 at, float scale, string name)
        {
            if (age < 0f)
            {
                return;
            }

            float ms = age * 1000f;
            int index = 0;

            while (index < frames.Length && ms >= frames[index].ms)
            {
                ms -= frames[index].ms;
                index++;
            }

            if (index == frames.Length)
            {
                return;
            }

            var row = frames[index];
            var point = ScreenPoint(at);
            var rect = new Rect(point.x + row.ox * scale, point.y + row.oy * scale, row.w * scale, row.h * scale);
            float w = normalWaveTexture.width, h = normalWaveTexture.height;
            var uv = new Rect(row.x / w, 1f - (row.y + row.h) / h, row.w / w, row.h / h);
            var restore = GUI.matrix;

            try
            {
                if (zone.Facing < 0)
                {
                    ScaleLocal(new Vector2(-1, 1), point);
                }

                if (row.angle != 0)
                {
                    RotateLocal(row.angle, point);
                }

                if (jobAdditive == null)
                {
                    var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                    if (shader != null)
                    {
                        jobAdditive = new Material(shader);
                    }
                }

                WorldDraw.DrawTexture(
                    rect,
                    normalWaveTexture,
                    uv,
                    0,
                    0,
                    0,
                    0,
                    new Color(1, 1, 1, ImportedPartyEffectAlpha(zone.OwnerId)),
                    jobAdditive);

                if (galleryOriginalDraws)
                {
                    CaptureOriginalSkillDraw(name, index, name, point, scale, zone.Facing, row.ox, row.oy);
                }
            }
            finally
            {
                GUI.matrix = restore;
            }
        }
    }
}
