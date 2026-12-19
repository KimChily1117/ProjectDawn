using System;
using System.Collections.Generic;
using ProjectDawn.Network;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 5h: Anima pieces that stay in RaidDemoApp when the Anima code moved to Scripts/Bosses/Anima (AnimaPresenter).
    public sealed partial class RaidDemoApp
    {
        // v174 --capture-anima-states: the QA switch behind IBossQaHooks.StateCaptures (LegacyBossQa); every boss presenter reads it as Qa.StateCaptures
        // v133c Anima shield height stand-in for t:objectHeight() (AnimaPresenter.First.cs; also ProtoDashAttack)
        public const float PlayerObjectHeightPx = 125f; // the Berserker drawn at 1.15: ~150 screen px at the 1280 / 1067 camera = 125 map px
                                                        // AnimaOriginalSlash/timeline.json types (AnimaPresenter.OriginalSlash.cs; also Eldir numbers, Muse original)
        [Serializable]
        sealed class AnimaSlashTimeline
        {
            public AnimaSlashStage[] stages;
        }

        [Serializable]
        sealed class AnimaSlashStage
        {
            public string id;
            public AnimaSlashLayer[] layers;
        }

        [Serializable]
        sealed class AnimaSlashLayer
        {
            public string effect;
            public bool loop;
            public float durationMs, delayMs, parentCycleMs;
            public AnimaSlashFrame[] frames;
        }

        [Serializable]
        sealed class AnimaSlashFrame
        {
            public string effect;
            public int image;
            public float startMs, durationMs, x, y, scaleX, scaleY, r, g, b, a, canvasWidth, canvasHeight;
            public bool interpolate, additive;
            public float rotation, hue, saturation, lightness, clipX, clipY, clipWidth, clipHeight;
            public bool colorize, clip, flipX, flipY;
            public bool skip, monochrome;
            public float monoR, monoG, monoB;
        }
        static readonly bool abCapture = Array.IndexOf(Environment.GetCommandLineArgs(), "--capture-anima-states") >= 0;
        // from AnimaPresenter.OriginalSlash.cs (phase 5h: shared, stays in RaidDemoApp)
        Material animaColorize;

        // Rotate about a point in the current logical GUI space. GUIUtility.RotateAroundPivot
        // resolves its pivot in screen space, so under the Nabel camera zoom or a window
        // smaller than 1280x800 the sprite orbited a displaced point (the "circling" cube).
        static void RotateLocal(float degrees, Vector2 pivot)
        {
            GUI.matrix = GUI.matrix * Matrix4x4.TRS(new Vector3(pivot.x, pivot.y, 0), Quaternion.Euler(0, 0, degrees), Vector3.one)
                * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0));
        }

        // Scale / mirror about a point in the current logical GUI space (same composition rule as RotateLocal:
        // the call made last acts on the sprite first).
        static void ScaleLocal(Vector2 rate, Vector2 pivot)
        {
            GUI.matrix = GUI.matrix * Matrix4x4.TRS(new Vector3(pivot.x, pivot.y, 0), Quaternion.identity, new Vector3(rate.x, rate.y, 1))
                * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0));
        }

        void DrawAnimaSlashLayer(AnimaSlashLayer layer, float seconds, Vector2 point, float fitX = 1, float fitY = 1)
        {
            if (Event.current.type != EventType.Repaint || layer.frames == null || layer.frames.Length == 0)
            {
                return;
            }

            float ms = Mathf.Max(0, seconds) * fxRate * 1000f; // 2026-12-03 effect playback rate (RaidDemoApp.EffectPlayback.cs)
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

            if (sheet.Texture == null)
            {
                return;
            }

            if (!sheet.ByFrame.TryGetValue(f.image, out var row))
            {
                return;
            }

            var tint = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);
            float sx = f.scaleX, sy = f.scaleY, x = f.x, y = f.y, rotation = f.rotation;

            if (f.interpolate && (index + 1 < layer.frames.Length || layer.loop))
            {
                var next = layer.frames[(index + 1) % layer.frames.Length];
                float t = Mathf.Clamp01((ms - f.startMs) / Mathf.Max(1, f.durationMs));
                tint = Color.Lerp(tint, new Color(next.r / 255f, next.g / 255f, next.b / 255f, next.a / 255f), t);
                sx = Mathf.Lerp(sx, next.scaleX, t);
                sy = Mathf.Lerp(sy, next.scaleY, t);
                x = Mathf.Lerp(x, next.x, t);
                y = Mathf.Lerp(y, next.y, t);
                // Preserve authored winding (e.g. 0 -> 2pi); LerpAngle would
                // collapse a complete source rotation to no rotation at all.
                rotation = Mathf.Lerp(rotation, next.rotation, t);
            }

            tint *= animaClipTint;
            var r = sheet.Rows;
            // IMAGE RATE's canvas-centre pivot is inferred from the adjoining source tiles;
            // native pivot semantics remain unverified. Trim offsets and ANI IMAGE POS are preserved.
            float cx = f.canvasWidth * .5f, cy = f.canvasHeight * .5f;
            var rect = new Rect(point.x + (x + cx + (r[row + 5] - cx) * sx) * fitX,
                point.y + (y + cy + (r[row + 6] - cy) * sy) * fitY, r[row + 3] * sx * fitX, r[row + 4] * sy * fitY);
            var uv = new Rect(r[row + 1] / (float)sheet.Width, 1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                r[row + 3] / (float)sheet.Width, r[row + 4] / (float)sheet.Height);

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
                var mask = new Rect(point.x + f.clipX * fitX, point.y + f.clipY * fitY, f.clipWidth * fitX, f.clipHeight * fitY);
                float left = Mathf.Max(
                    rect.xMin,
                    mask.xMin),
                    right = Mathf.Min(rect.xMax, mask.xMax),
                    top = Mathf.Max(rect.yMin, mask.yMin),
                    bottom = Mathf.Min(rect.yMax, mask.yMax);

                if (right <= left || bottom <= top)
                {
                    return;
                }

                uv = new Rect(uv.x + (left - rect.x) / rect.width * uv.width, uv.y + (rect.yMax - bottom) / rect.height * uv.height,
                                    (right - left) / rect.width * uv.width, (bottom - top) / rect.height * uv.height);
                rect = new Rect(left, top, right - left, bottom - top);
            }

            var savedMatrix = GUI.matrix;

            if (Mathf.Abs(rotation) > .00001f)
            {
                RotateLocal(-ProjectDawn.Network.AnimaSourceVisualRules.RotationDegrees(rotation), point);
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
                GUI.color = Color.white;
            }

            GUI.matrix = savedMatrix;
        }
        // from AnimaPresenter.Find.cs (phase 5h: shared, stays in RaidDemoApp)
        Color animaClipTint = Color.white; // multiplies every source clip layer (DrawAnimaSlashLayer)
                                           // from AnimaPresenter.First.cs (phase 5h: shared, stays in RaidDemoApp)
        readonly Dictionary<string, AnimaSlashStage> animaSourceClips = new Dictionary<string, AnimaSlashStage>();
        readonly HashSet<string> animaSourceSeen = new HashSet<string>();
        bool animaSourceLoaded;
        int animaSourceCaptureFrame = -1, animaSourceCaptureCount;

        // PROJECT RULE: a common heal must not load a boss's 50 MB timeline or request all
        // its attack sheets. This single uniform layer uses the existing hp_heal frame table.
        AnimaSlashLayer commonHeal;
        const string HealKey = "anima_src_heal_132fd223";
        void PrepareCommonHeal()
        {
            if (commonHeal != null) return;
            if (!fx.ContainsKey(HealKey))
            {
                var manifest = Resources.Load<TextAsset>("AnimaOriginalMechanics/manifest");
                if (manifest == null) return;
                foreach (var e in JsonUtility.FromJson<BkDoc>(manifest.text).effects)
                    if (e.id == HealKey) { fx[e.id] = e; break; }
            }
            if (!fx.ContainsKey(HealKey)) return;
            var frames = new AnimaSlashFrame[12];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = new AnimaSlashFrame
                {
                    image = i, startMs = i * 35, durationMs = 35, x = -131, y = -186,
                    scaleX = 1, scaleY = 1, r = 255, g = 255, b = 255, a = 255,
                    canvasWidth = 300, canvasHeight = 300, additive = true
                };
            commonHeal = new AnimaSlashLayer { effect = HealKey, durationMs = 420, frames = frames };
        }

        void LoadAnimaMechanicArt()
        {
            if (animaSourceLoaded)
            {
                return;
            }

            animaSourceLoaded = true;
            var manifest = Resources.Load<TextAsset>("AnimaOriginalMechanics/manifest");

            if (manifest != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(manifest.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }

            var timeline = Resources.Load<TextAsset>("AnimaOriginalMechanics/timeline");

            if (timeline != null)
            {
                foreach (var s in JsonUtility.FromJson<AnimaSlashTimeline>(timeline.text).stages)
                {
                    animaSourceClips[s.id] = s;
                }
            }

            // v133c: stages recomposed from the original layer stacks (Tools/ImportAnimaComposed.py) win over the old per-layer timeline
            var composed = Resources.Load<TextAsset>("AnimaComposed/manifest");

            if (composed != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(composed.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }
        }
        // v200: the "ac_" + id keys are built once per id (AnimaClip runs hundreds of times a frame in Laser_Surge; no per-call string)
        readonly System.Collections.Generic.Dictionary<string, string> animaComposedKeys = new System.Collections.Generic.Dictionary<string, string>();

        bool AnimaClip(string id, float seconds, Vector2 at, float sx = 1, float sy = 1)
        {
            LoadAnimaMechanicArt();
            string acKey;

            if (!animaComposedKeys.TryGetValue(id, out acKey))
            {
                acKey = "ac_" + id;
                animaComposedKeys[id] = acKey;
            }

            if (Mathf.Abs(Mathf.Abs(sx) - Mathf.Abs(sy)) <= .01f * Mathf.Max(Mathf.Abs(sx), Mathf.Abs(sy))
                && fx.TryGetValue(acKey, out var composed))
            { // premultiplied, stored at manifest "scale" (uniform scale only)
                DrawEffect(
                    acKey,
                    Mathf.Max(0, seconds),
                    at,
                    Mathf.Abs(sx) / (composed.scale > 0 ? composed.scale : 1f),
                    sx < 0 ? -1 : 1,
                    Color.white,
                    composed.loop);
                return true;
            }

            if (!animaSourceClips.TryGetValue(id, out var clip) || clip.layers.Length == 0)
            {
                return false;
            }

            foreach (var layer in clip.layers)
            {
                DrawAnimaSlashLayer(layer, seconds, at, sx, sy);
            }

            return true;
        }

        // from AnimaPresenter.First.cs (phase 5h: shared, stays in RaidDemoApp)
        float AnimaGrabLiftPixels(int playerId)
        {
            if (sim == null || !sim.IsNabel)
            {
                return 0;
            }

            foreach (var o in sim.NabelObjectives)
            {
                if (o.Active && o.Kind == NabelObjectiveKind.AnimaGrab && o.OwnerId == playerId)
                {
                    return RaidSimulation.AnimaGrabLift(o, PresentationVisualTick) * AnimaSourceVisualRules.SphereHeightFit;
                }
            }

            return 0;
        }

        // from AnimaPresenter.2Low.cs (phase 5h: shared, stays in RaidDemoApp)
        static bool Anima2ZoneTag(string t) => t != null && t.StartsWith("Anima2", StringComparison.Ordinal);
    }
}
