using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class MuseOriginalTimeline
        {
            public MuseOriginalStage[] stages;
        }

        [Serializable]
        sealed class MuseOriginalStage
        {
            public string id;
            public MuseOriginalLayer[] layers;
            [NonSerialized] public float Length;
        }

        [Serializable]
        sealed class MuseOriginalLayer
        {
            public string effect, source, sourceTag;
            public bool loop, maskOnly, noGlobalAlpha, createDrawOnly;
            public float durationMs, delayMs, parentCycleMs;
            public int sourceLayer;
            public AnimaSlashFrame[] frames;
        }
        readonly Dictionary<string, MuseOriginalStage> museOriginalStages = new Dictionary<string, MuseOriginalStage>();
        readonly HashSet<int> museOriginalLogged = new HashSet<int>();
        bool museOriginalLoaded;

        void LoadMuseOriginalArt()
        {
            if (museOriginalLoaded)
            {
                return;
            }

            museOriginalLoaded = true;
            var manifest = Resources.Load<TextAsset>("MuseOriginal/manifest");

            if (manifest != null)
            {
                var doc = JsonUtility.FromJson<BkDoc>(manifest.text);

                foreach (var e in doc.effects ?? Array.Empty<BkEffect>())
                {
                    fx[e.id] = e;
                }
            }

            var timeline = Resources.Load<TextAsset>("MuseOriginal/timeline");

            if (timeline != null)
            {
                var doc = JsonUtility.FromJson<MuseOriginalTimeline>(timeline.text);

                foreach (var stage in doc.stages ?? Array.Empty<MuseOriginalStage>())
                {
                    foreach (var layer in stage.layers ?? Array.Empty<MuseOriginalLayer>())
                    {
                        stage.Length = Mathf.Max(stage.Length, (layer.delayMs + layer.durationMs) * .001f);
                    }

                    museOriginalStages[stage.id] = stage;
                }
            }

            // Register metadata only. The bounded awakening warmup is separate; other textures stay lazy.
            LoadMuseOriginalAudio();
            Debug.Log("[MUSE_PC_SOURCE] stages=" + museOriginalStages.Count + " lazy_atlases=true body=pc-archer(MusePc)");
        }

        bool DrawMuseOriginalStage(
            string id,
            float age,
            Vector2 at,
            float scale = 1f,
            int facing = 1,
            float opacity = 1f,
            bool? behind = null,
            bool loop = false)
        {
            if (age < 0)
            {
                return false;
            }

            age *= fxRate; // 2026-12-03 effect playback rate (RaidDemoApp.EffectPlayback.cs): 1 for the cut-in stages, slowed for the skill effects
            LoadMuseOriginalArt();

            if (!museOriginalStages.TryGetValue(id, out var stage) || stage.Length <= 0)
            {
                return false;
            }

            if (loop)
            {
                age %= stage.Length;
            }
            else if (age >= stage.Length)
            {
                return false;
            }

            var saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), at);
            }

            foreach (var layer in stage.layers ?? Array.Empty<MuseOriginalLayer>())
            {
                // Masks are inputs for timer/UI composition, not black sprites over the world.
                if (layer.maskOnly || behind.HasValue && (layer.sourceLayer < 0) != behind.Value)
                {
                    continue;
                }

                DrawMuseOriginalLayer(layer, age, at, scale, opacity);
            }

            GUI.matrix = saved;
            return true;
        }

        void DrawMuseOriginalLayer(MuseOriginalLayer layer, float age, Vector2 point, float fit, float opacity)
        {
            if (!ProjectDawn.View.WorldDraw.Painting || layer.frames == null || layer.frames.Length == 0)
            {
                return;
            }

            float ms = age * 1000;

            if (layer.parentCycleMs > 0)
            {
                ms %= layer.parentCycleMs;
            }

            if (ms < layer.delayMs)
            {
                return;
            }

            ms -= layer.delayMs;

            if (layer.loop && layer.durationMs > 0)
            {
                ms %= layer.durationMs;
            }
            else if (ms >= layer.durationMs)
            {
                return;
            }

            int index = 0;

            for (int i = 1; i < layer.frames.Length && layer.frames[i].startMs <= ms + .01f; i++)
            {
                index = i;
            }

            var f = layer.frames[index];

            if (f.skip || f.image < 0 || !fx.TryGetValue(string.IsNullOrEmpty(f.effect) ? layer.effect : f.effect, out var effect))
            {
                return;
            }

            var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);

            if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(f.image, out var row))
            {
                return;
            }

            var tint = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);
            float sx = f.scaleX, sy = f.scaleY, x = f.x, y = f.y;

            if (f.interpolate && (index + 1 < layer.frames.Length || layer.loop))
            {
                var next = layer.frames[(index + 1) % layer.frames.Length];
                float t = Mathf.Clamp01((ms - f.startMs) / Mathf.Max(1, f.durationMs));
                tint = Color.Lerp(tint, new Color(next.r / 255f, next.g / 255f, next.b / 255f, next.a / 255f), t);
                sx = Mathf.Lerp(sx, next.scaleX, t);
                sy = Mathf.Lerp(sy, next.scaleY, t);
                x = Mathf.Lerp(x, next.x, t);
                y = Mathf.Lerp(y, next.y, t);
            }

            // Party transparency is an explicit Dawn policy even for original noGlobalAlpha layers.
            tint.a *= Mathf.Clamp01(opacity);
            var r = sheet.Rows;
            float cx = f.canvasWidth * .5f, cy = f.canvasHeight * .5f;
            var rect = new Rect(
                point.x + (x + cx + (r[row + 5] - cx) * sx) * fit,
                point.y + (y + cy + (r[row + 6] - cy) * sy) * fit,
                r[row + 3] * sx * fit,
                r[row + 4] * sy * fit);
            var uv = new Rect(
                r[row + 1] / (float)sheet.Width,
                1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                r[row + 3] / (float)sheet.Width,
                r[row + 4] / (float)sheet.Height);

            if (rect.width < 0)
            {
                rect.x += rect.width;
                rect.width = -rect.width;
                uv.x += uv.width;
                uv.width = -uv.width;
            }

            if (rect.height < 0)
            {
                rect.y += rect.height;
                rect.height = -rect.height;
                uv.y += uv.height;
                uv.height = -uv.height;
            }

            if (rect.width < .01f || rect.height < .01f || tint.a <= 0)
            {
                return;
            }

            if (f.flipX)
            {
                uv.x += uv.width;
                uv.width = -uv.width;
            }

            if (f.flipY)
            {
                uv.y += uv.height;
                uv.height = -uv.height;
            }

            if (f.clip)
            {
                var clip = new Rect(point.x + f.clipX * fit, point.y + f.clipY * fit, f.clipWidth * fit, f.clipHeight * fit);
                float l = Mathf.Max(
                    rect.xMin,
                    clip.xMin),
                    rr = Mathf.Min(rect.xMax, clip.xMax),
                    top = Mathf.Max(rect.yMin, clip.yMin),
                    b = Mathf.Min(rect.yMax, clip.yMax);

                if (rr <= l || b <= top)
                {
                    return;
                }

                uv = new Rect(
                    uv.x + (l - rect.x) / rect.width * uv.width,
                    uv.y + (rect.yMax - b) / rect.height * uv.height,
                    (rr - l) / rect.width * uv.width,
                    (b - top) / rect.height * uv.height);
                rect = new Rect(l, top, rr - l, b - top);
            }

            var matrix = GUI.matrix;
            var color = GUI.color;

            if (Mathf.Abs(f.rotation) > .001f)
            {
                RotateLocal(-f.rotation, point);
            }

            if (f.colorize || f.monochrome)
            {
                if (animaColorize == null)
                {
                    var shader = Resources.Load<Shader>("AnimaOriginalMechanics/Colorize");

                    if (shader != null)
                    {
                        animaColorize = new Material(shader);
                    }
                }

                if (animaColorize != null)
                {
                    animaColorize.SetVector("_Hsl", new Vector4(f.hue / 360f, f.saturation / 100f, f.lightness / 100f, 0));
                    animaColorize.SetVector("_Mono", new Vector4(f.monoR / 255f, f.monoG / 255f, f.monoB / 255f, f.monochrome ? 1 : 0));
                    animaColorize.SetFloat("_Additive", f.additive ? 1 : 0);
                    WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, animaColorize);
                }
            }
            else if (f.additive)
            {
                if (museAlphaAdditive == null)
                {
                    var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                    if (shader != null)
                    {
                        museAlphaAdditive = new Material(shader);
                    }
                }

                if (museAlphaAdditive != null)
                {
                    WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, museAlphaAdditive);
                }
            }
            else
            {
                GUI.color = tint;
                WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
            }

            GUI.color = color;
            GUI.matrix = matrix;
        }

        void MusePart(
            string id,
            float age,
            Vector2 foot,
            SkillTrack track,
            bool behind,
            bool floor = false,
            float scale = 1f,
            float forward = 0,
            bool splitLayers = false,
            bool loop = false)
        {
            if (!splitLayers && behind != floor)
            {
                return;
            }

            DrawMuseOriginalStage(
                id,
                age,
                foot + new Vector2(forward * track.Facing, 0),
                scale,
                track.Facing,
                partySkillOpacity,
                splitLayers ? (bool?)behind : null,
                loop);
        }

        bool DrawMuseOriginalTrack(SkillTrack t, float age, Vector2 foot, bool behind)
        {
            int id = (int)t.Def.Id;

            if (id < 24 || id > 48)
            {
                return id >= 21 && id <= 23; // Retired simplified kit draws nothing here.
            }

            if (t.CancelAt < t.Def.Lock - .025f && age >= t.CancelAt)
            {
                return true;
            }

            if (!behind && museOriginalLogged.Add(id))
            {
                Debug.Log("[MUSE_PC_SKILL_DRAW] skill=" + t.Def.Id + " actor=" + t.Actor + " source=PC_ANI_ALS body=pc-archer(MusePc)");
            }

            switch (t.Def.Id)
            {
                case SkillId.MuseHandRelax:
                    MusePart("muse_warmingup", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_warmingup_hit", age - .12f, foot, t, behind, forward: 65);
                    break;
                case SkillId.MuseEqualizer:
                    MusePart("muse_equalizer_cast", age, foot, t, behind, forward: 55);
                    break;
                case SkillId.MuseNightDream:
                    MusePart("muse_nightdream_back", age, foot, t, behind, true);
                    MusePart("muse_nightdream_front", age, foot, t, behind);
                    break;
                case SkillId.MuseHotDebut:
                    MusePart("muse_hotdebut_floor", age - .2f, foot, t, behind, true);
                    MusePart("muse_hotdebut_front", age - .2f, foot, t, behind);
                    MusePart("muse_hotdebut_smoke", age, foot, t, behind);
                    break;
                case SkillId.MuseEffectorPower:
                case SkillId.MuseEffectorGroove:
                    MusePart("muse_ui_music_on_icon", age, foot - new Vector2(0, 125), t, behind, scale: 1.2f);
                    break;
                case SkillId.MuseCultureShock:
                    for (int n = 0; n < 3; n++)
                    {
                        float at = .48f + .29f * n;
                        MusePart("muse_cultureshock_hand", age - at, foot, t, behind);
                        MusePart("muse_cultureshock_wave", age - at, foot, t, behind, forward: 90 + n * 16, scale: .8f);
                    }
                    break;
                case SkillId.MuseStreetPerformance:
                    MusePart("muse_busking_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_busking_start", age - .1f, foot, t, behind, forward: 65);
                    MusePart("muse_busking_end", age - .75f, foot, t, behind, forward: 65);
                    break;
                case SkillId.MuseVivid:
                    MusePart("muse_vivid_shoot", age, foot, t, behind);
                    MusePart("muse_vivid_wing", age, foot, t, behind, true, scale: .8f);
                    break;
                case SkillId.MuseLovelyTempo:
                    MusePart("muse_lovely_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_lovely_firework", age - .25f, foot, t, behind);
                    break;
                case SkillId.MusePoppingSpectrum:
                    MusePart("muse_poppingspectrum_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_poppingspectrum_floor", age - .44f, foot, t, behind, true, scale: .72f, forward: 300);
                    MusePart("muse_poppingspectrum_back", age - .44f, foot, t, behind, true, scale: .72f, forward: 300);
                    MusePart("muse_poppingspectrum_front", age - .44f, foot, t, behind, scale: .72f, forward: 300);
                    break;
                case SkillId.MuseDaCapo:
                    MusePart("muse_dacapo_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_dacapo_wave", age - .15f, foot, t, behind, scale: .9f, forward: 85);
                    MusePart("muse_dacapo_finish", age - .8f, foot, t, behind, splitLayers: true);
                    break;
                case SkillId.MusePowerForte:
                    MusePart("muse_powerforte_charge", age, foot - new Vector2(0, 55), t, behind, scale: .8f, forward: 45);
                    break;
                case SkillId.MuseSoundOfMuse:
                    MusePart("muse_sound", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_sound_floor", age, foot, t, behind, true);
                    break;
                case SkillId.MuseOnTheStage:
                    MusePart("muse_stage_body_party", age - .42f, foot, t, behind, splitLayers: true);
                    MusePart("muse_stage_floor", age - .42f, foot, t, behind, true, scale: .75f);
                    MusePart("muse_stage_finish", age - 4f, foot, t, behind, splitLayers: true);
                    break;
                case SkillId.MuseDropTheBeat:
                    MusePart("muse_dropthebeat_cast", age, foot, t, behind);
                    MusePart("muse_dropthebeat_drop", age - .4f, foot, t, behind, scale: .85f, forward: 168);
                    MusePart("muse_dropthebeat_floor", age - .68f, foot, t, behind, true, scale: .85f, forward: 168);
                    MusePart("muse_dropthebeat_explosion", age - .68f, foot, t, behind, scale: .85f, forward: 168);
                    break;
                case SkillId.MuseFanService:
                    MusePart("muse_fanservice_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_fanservice_revive", age - .45f, foot, t, behind, scale: .85f);
                    break;
                case SkillId.MuseDazzlingScene:
                    MusePart("muse_dazzlingscene_cast_back", age - .028f, foot, t, behind, true);
                    MusePart("muse_dazzlingscene_cast", age - .114f, foot, t, behind);
                    MusePart("muse_dazzlingscene_butterfly", age - .586f, foot, t, behind, forward: 112);
                    break;
                case SkillId.MuseSpecialOpening:
                    MusePart("muse_specialopening_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_specialopening_flash", age - .45f, foot, t, behind, scale: .75f, forward: 84);
                    break;
                case SkillId.MuseVariationOfLight:
                    MusePart("muse_variation_cast", age, foot, t, behind);
                    MusePart("muse_variation_back", age - .3f, foot, t, behind, true, scale: .8f, forward: 112);
                    MusePart("muse_variation_front", age - .3f, foot, t, behind, scale: .8f, forward: 112);
                    break;
                case SkillId.MuseIntro:
                    MusePart("muse_introshineonme_party_back", age, foot, t, behind, true, scale: .8f);
                    MusePart("muse_introshineonme_party_front", age, foot, t, behind, scale: .8f);
                    break;
                case SkillId.MuseDreamingTrilogy:
                    MusePart("muse_dreamingtrilogy_cast", age, foot, t, behind, splitLayers: true);
                    MusePart("muse_dreamingtrilogy_drum_start", age, foot, t, behind, scale: .55f, forward: -120);
                    MusePart("muse_dreamingtrilogy_guitar_start", age, foot, t, behind, scale: .55f, forward: 100);
                    MusePart("muse_dreamingtrilogy_keyboard_start", age, foot, t, behind, true, scale: .55f, forward: 0);
                    break;
                case SkillId.MuseFinale:
                    MusePart("muse_finale_body_party", age - 1.44f, foot, t, behind, splitLayers: true, scale: .75f);
                    MusePart("muse_finale_floor", age - 1.44f, foot, t, behind, true, scale: .6f);
                    MusePart("muse_finale_end", age - 7.02f, foot, t, behind, scale: .75f);
                    break;
                case SkillId.MuseEncore:
                    MusePart("muse_finale_encore", age, foot, t, behind, splitLayers: true);
                    break;
                case SkillId.MuseMainStar:
                    MusePart("muse_mainstar_cast", age, foot, t, behind);
                    MusePart("muse_mainstar_shot", age - .5f, foot, t, behind);
                    break;
            }

            return true;
        }

        bool DrawMuseOriginalProjectile(AttackZone zone, Vector2 point)
        {
            if (zone.Skill < 24 || zone.Skill > 48)
            {
                return false;
            }

            float age = zone.Age - zone.Telegraph;

            if (age < 0 || age > zone.ActiveTime)
            {
                return true;
            }

            string stage = null;
            float height = 0, scale = .85f;

            switch ((SkillId)zone.Skill)
            {
                case SkillId.MuseEqualizer:
                    stage = "muse_equalizer_wave";
                    break;
                case SkillId.MuseVivid:
                    stage = "muse_vivid_note";
                    height = 48;
                    break;
                case SkillId.MusePowerForte:
                    stage = "muse_powerforte_projectile";
                    height = 45;
                    break;
                case SkillId.MuseDazzlingScene:
                    stage = "muse_dazzlingscene_hit";
                    height = 35;
                    break;
            }

            if (stage != null)
            {
                DrawMuseOriginalStage(stage, age, point - new Vector2(0, height), scale, zone.Facing, partySkillOpacity);
            }

            // Grounded cast composites own the rest; never replace them with the old generic music missile.
            return true;
        }

        void DrawMuseOriginalCompleted(PlayerState p, Vector2 foot, bool behind)
        {
            if (p.Job != CharacterJob.Muse || p.Muse == null || p.Muse.CompletedScoreTick <= 0)
            {
                return;
            }

            float age = (sim.TickIndex - p.Muse.CompletedScoreTick) * RaidSimulation.FixedStep + PresentationExtrapolation();

            if (age < 0 || age > 2)
            {
                return;
            }

            string[] stages =
            {
                null,
                "muse_refresh_cast",
                "muse_rubato_cast",
                "muse_cantabile_cast",
                "muse_happy_cast",
                "muse_rhapsody_cast",
                "muse_crescendo_cast"
            };
            int score = p.Muse.CompletedScore;

            if (score <= 0 || score >= stages.Length)
            {
                return;
            }

            float opacity = FxAlphaFor(p.Id); // 2026-12-06 option window effect opacity
            DrawMuseOriginalStage(stages[score], age, foot, 1, p.Facing, opacity, behind);
        }

        bool DrawMuseOriginalUiFrame(int frame, Rect rect, Color color)
        {
            LoadMuseOriginalArt();

            if (!fx.TryGetValue("muse_src_museui_d1320e07", out var e))
            {
                return false;
            }

            var sheet = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(frame, out var row))
            {
                return false;
            }

            var r = sheet.Rows;
            var uv = new Rect(
                r[row + 1] / (float)sheet.Width,
                1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                r[row + 3] / (float)sheet.Width,
                r[row + 4] / (float)sheet.Height);
            var old = GUI.color;
            GUI.color = color;
            WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
            GUI.color = old;
            return true;
        }
    }
}
