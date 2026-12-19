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
        static readonly CharacterJob[] SelectableJobs = {CharacterJob.Berserker, CharacterJob.Muse,
            CharacterJob.FemaleDarkTemplar, CharacterJob.FemaleElementalist, CharacterJob.FemaleNenMaster};
        static readonly string[] JobKeys = { "berserker", "muse", "darktemplar", "elementalist", "nenmaster" };
        static readonly string[] JobLabels = { "버서커", "뮤즈", "다크템플러", "엘레멘탈마스터", "넨마스터" };
        static readonly int[] PcCreationIndices = { 0, 16, 11, 3, 1 };

        static bool IsImportedJob(CharacterJob job) => job == CharacterJob.FemaleDarkTemplar
            || job == CharacterJob.FemaleElementalist
            || job == CharacterJob.FemaleNenMaster;

        static string JobName(CharacterJob job) => (uint)job < JobLabels.Length ? JobLabels[(int)job] : "미확인 직업";

        static string JobKey(CharacterJob job) => (uint)job < JobKeys.Length ? JobKeys[(int)job] : "";

        static CharacterJob JobFromArgument(string value)
        {
            foreach (var job in SelectableJobs)
            {
                if (string.Equals(JobKey(job), value, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(job.ToString(), value, StringComparison.OrdinalIgnoreCase)
                    || JobName(job) == value)
                {
                    return job;
                }
            }

            return CharacterJob.Berserker;
        }

        static int CreationIndex(CharacterJob job) => (uint)job < PcCreationIndices.Length ? PcCreationIndices[(int)job] : 0;

        static string CreationFamily(CharacterJob job)
        {
            switch (job)
            {
                case CharacterJob.FemaleDarkTemplar:
                    return "귀검사(여)";
                case CharacterJob.FemaleElementalist:
                    return "마법사(여)";
                case CharacterJob.FemaleNenMaster:
                    return "격투가(여)";
                case CharacterJob.Muse:
                    return "아처";
                default:
                    return "귀검사";
            }
        }

        static string DisplaySkillName(SkillDef skill) => skill.SourceCombatLevel > 0
            ? skill.Name + " · 스킬 Lv" + skill.SourceCombatLevel
            : skill.Name;

        static SkillId FirstJobSkill(CharacterJob job)
        {
            if (job == CharacterJob.Muse)
            {
                return SkillId.MuseEffectorPower;
            }

            if (job == CharacterJob.Berserker)
            {
                return SkillId.BloodSword;
            }

            var first = SkillBook.SkillsForJob(job).FirstOrDefault(s => s.Kind != SkillKind.Basic && s.Kind != SkillKind.Dodge);
            return first == null ? SkillId.Basic : first.Id;
        }

        [Serializable]
        sealed class ImportedBody
        {
            public int sourceFrames;
            public int[] rows;
        }

        [Serializable]
        sealed class ImportedClip
        {
            public string name;
            public bool loop;
            public int[] frames, ms, x, y, rgba;
            public float[] rotation, sx, sy;
            public bool[] interpolate;
            public string[] flip;
            public int operation;
        }

        [Serializable]
        sealed class ImportedBinding
        {
            public string key, clip;
        }

        [Serializable]
        sealed class ImportedMotions
        {
            public ImportedClip[] clips;
            public ImportedBinding[] bindings;
        }

        sealed class ImportedActor
        {
            public Texture2D atlas;
            public readonly Dictionary<int, int> indices = new Dictionary<int, int>();
            public int[] rows;
            public readonly Dictionary<string, ImportedClip> motions = new Dictionary<string, ImportedClip>(StringComparer.OrdinalIgnoreCase);
        }
        readonly Dictionary<CharacterJob, ImportedActor> importedActors = new Dictionary<CharacterJob, ImportedActor>();

        static string ImportedJobPath(string filename) => Path.Combine(Application.streamingAssetsPath, "PlayableJobs", filename);

        ImportedActor ImportedAppearance(CharacterJob job)
        {
            ImportedActor actor;

            if (importedActors.TryGetValue(job, out actor))
            {
                return actor;
            }

            importedActors[job] = null;
            string key = JobKey(job);

            try
            {
                var body = JsonUtility.FromJson<ImportedBody>(File.ReadAllText(ImportedJobPath(key + ".json")));
                var motions = JsonUtility.FromJson<ImportedMotions>(File.ReadAllText(ImportedJobPath(key + "-motions.json")));
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, File.ReadAllBytes(ImportedJobPath(key + ".png")), true))
                {
                    Destroy(texture);
                    throw new InvalidDataException(key + " atlas");
                }

                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.name = "PC " + key;
                actor = new ImportedActor { atlas = texture, rows = body.rows };

                for (int i = 0; i + 6 < body.rows.Length; i += 7)
                {
                    actor.indices.Add(body.rows[i], i);
                }

                foreach (var clip in motions.clips)
                {
                    actor.motions[clip.name] = clip;
                }

                foreach (var binding in motions.bindings)
                {
                    ImportedClip clip;

                    if (actor.motions.TryGetValue(binding.clip, out clip))
                    {
                        actor.motions[binding.key] = clip;
                    }
                }

                importedActors[job] = actor;
            }
            catch (Exception e)
            {
                Debug.LogError("Playable job assets " + key + " " + e.Message);
            }

            return importedActors[job];
        }

        [Serializable]
        sealed class ImportedCreationPiece
        {
            public string key;
            public int x, y, w, h;
        }

        [Serializable]
        sealed class ImportedCreationArt
        {
            public ImportedCreationPiece[] frames;
        }
        readonly Dictionary<string, ImportedCreationPiece> importedArt = new Dictionary<string, ImportedCreationPiece>();
        readonly Dictionary<string, Texture2D> importedArtTextures = new Dictionary<string, Texture2D>();
        bool creationArtRead;

        // 신규 직업 생성 화면 그림 한 장 (role: back / illust / mark, stage: 각성 단계). IMGUI 제거 A단계 (2026-12-08): 직접 그리지 않고
        //  텍스처와 자리(info: xui 좌표 기준 오프셋, 크기)를 돌려준다. 그리는 곳은 RaidDemoApp.UiCharacters.cs.
        bool ImportedCreationArtPiece(string role, int stage, out Texture2D texture, out ImportedCreationPiece piece)
        {
            texture = null;
            piece = null;

            if (!creationArtRead)
            {
                creationArtRead = true;

                try
                {
                    var doc = JsonUtility.FromJson<ImportedCreationArt>(File.ReadAllText(ImportedJobPath("creation-art.json")));

                    foreach (var row in doc.frames)
                    {
                        importedArt[row.key] = row;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("Playable creation atlas: " + e.Message);
                }
            }

            string key = JobKey(creationJob) + "-creation-" + role + stage;
            ImportedCreationPiece info;

            if (!importedArt.TryGetValue(key, out info))
            {
                return false;
            }

            Texture2D t;

            if (!importedArtTextures.TryGetValue(key, out t))
            {
                try
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                    if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref t, File.ReadAllBytes(ImportedJobPath(key + ".png")), true))
                    {
                        Destroy(t);
                        t = null;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("Playable creation art " + key + ": " + e.Message);

                    if (t != null)
                    {
                        Destroy(t);
                    }

                    t = null;
                }

                importedArtTextures[key] = t;
            }

            if (t == null)
            {
                return false;
            }

            texture = t;
            piece = info;
            return true;
        }

        void ImportedSprite(
            ImportedActor a,
            ImportedClip clip,
            float seconds,
            Vector2 foot,
            float scale,
            int facing,
            Color tint,
            int recordedFrame,
            RecordedOverlaySkill overlay,
            float effectAlpha,
            float actionElapsed,
            float actionDuration,
            BkLayer[] wardrobe)
        {
            if (clip.frames.Length == 0)
            {
                return;
            }

            float ms = Mathf.Max(0, seconds) * 1000;

            if (clip.loop)
            {
                int total = 0;

                foreach (int delay in clip.ms)
                {
                    total += Mathf.Max(1, delay);
                }

                ms %= Mathf.Max(1, total);
            }

            int frame = 0;

            while (frame < clip.frames.Length - 1 && ms >= Mathf.Max(1, clip.ms[frame]))
            {
                ms -= Mathf.Max(1, clip.ms[frame]);
                frame++;
            }

            int i;
            int imageFrame = recordedFrame >= 0 ? recordedFrame : clip.frames[frame];

            if (!a.indices.TryGetValue(imageFrame, out i))
            {
                return;
            }

            int[] r = a.rows;
            int next = Mathf.Min(frame + 1, clip.frames.Length - 1);
            float u = clip.interpolate != null && clip.interpolate[frame] ? Mathf.Clamp01(ms / Mathf.Max(1, clip.ms[frame])) : 0;
            var at = new Rect(
                foot.x + (Mathf.Lerp(clip.x[frame], clip.x[next], u) + r[i + 5]) * scale,
                foot.y + (Mathf.Lerp(clip.y[frame], clip.y[next], u) + r[i + 6]) * scale,
                r[i + 3] * scale,
                r[i + 4] * scale);
            var uv = new Rect(
                (float)r[i + 1] / a.atlas.width,
                1f - (float)(r[i + 2] + r[i + 4]) / a.atlas.height,
                (float)r[i + 3] / a.atlas.width,
                (float)r[i + 4] / a.atlas.height);
            var matrix = GUI.matrix;
            var previous = GUI.color;

            // Local-space composition (see DrawImportedLayers): the call made last acts on the sprite first.
            if (facing < 0)
            {
                ScaleLocal(new Vector2(-1, 1), foot);
            }

            if (clip.rotation != null)
            {
                float rot = -Mathf.Lerp(clip.rotation[frame], clip.rotation[next], u) * Mathf.Rad2Deg;

                if (clip.operation == 1 && rot != 0)
                {
                    RotateLocal(rot, foot);
                }

                ScaleLocal(new Vector2(Mathf.Lerp(clip.sx[frame], clip.sx[next], u), Mathf.Lerp(clip.sy[frame], clip.sy[next], u)), foot);

                if (clip.operation != 1 && rot != 0)
                {
                    RotateLocal(rot, foot);
                }

                var flip = clip.flip[frame];

                if (!string.IsNullOrEmpty(flip))
                {
                    ScaleLocal(
                        new Vector2(flip == "ALL" || flip == "HORIZON" ? -1 : 1, flip == "ALL" || flip == "VERTICAL" ? -1 : 1),
                        foot);
                }

                int j = frame * 4, k = next * 4;
                tint *= new Color(
                    Mathf.Lerp(clip.rgba[j], clip.rgba[k], u) / 255f,
                    Mathf.Lerp(clip.rgba[j + 1], clip.rgba[k + 1], u) / 255f,
                    Mathf.Lerp(clip.rgba[j + 2], clip.rgba[k + 2], u) / 255f,
                    Mathf.Lerp(clip.rgba[j + 3], clip.rgba[k + 3], u) / 255f);
            }

            var bodyMatrix = GUI.matrix;
            GUI.matrix = matrix;
            RecordedOverlayFrame overlayFrame = overlay == null
                ? null
                : RecordedOverlayAt(overlay, imageFrame, ms / Mathf.Max(1, clip.ms[frame]));

            if (overlay != null && overlay.clock == "action")
            {
                overlayFrame = overlayFrame == null ? null : RecordedAtTime(overlay, actionElapsed);
            }

            if (overlay != null && overlay.clock == "normalized" && actionDuration > 0)
            {
                overlayFrame = RecordedAtTime(overlay, actionElapsed / actionDuration * overlay.duration * .001f);
            }

            var fxTint = new Color(1, 1, 1, effectAlpha);

            if (overlayFrame != null)
            {
                DrawRecordedOverlay(overlay, overlayFrame, foot, scale, facing, fxTint, false);
            }

            if (galleryOriginalDraws && tint.a > 0)
            {
                CaptureOriginalSkillDraw(
                    "caster-body",
                    imageFrame,
                    clip.name,
                    foot,
                    scale,
                    facing,
                    Mathf.Lerp(clip.x[frame], clip.x[next], u),
                    Mathf.Lerp(clip.y[frame], clip.y[next], u));
            }

            GUI.matrix = bodyMatrix;

            if (wardrobe == null)
            {
                if (!DrawHslSprite(at, a.atlas, uv, tint))
                {
                    GUI.color = tint;
                    WorldDraw.DrawTextureWithTexCoords(at, a.atlas, uv, true);
                }
            }
            else
            {
                var anchor = foot + new Vector2(
                    Mathf.Lerp(clip.x[frame], clip.x[next], u),
                    Mathf.Lerp(clip.y[frame], clip.y[next], u)) * scale;

                foreach (var layer in wardrobe)
                {
                    var sheet = GetSheet(layer.resource, layer.width, layer.height, layer.frames);
                    ActorPass.SetLabel(layer.resource); // Phase 4.7: the PartView is named after the avatar layer
                    if (sheet.ByFrame.TryGetValue(imageFrame, out var row))
                    {
                        DrawLayerRow(layer, sheet, row, anchor, 0, 0, scale, tint);
                    }
                }

                ActorPass.SetLabel(null);
            }

            GUI.color = previous;
            GUI.matrix = matrix;

            if (overlayFrame != null)
            {
                DrawRecordedOverlay(overlay, overlayFrame, foot, scale, facing, fxTint, true);
            }
        }

        void DrawImportedPose(
            CharacterJob job,
            string pose,
            float seconds,
            Vector2 foot,
            float scale,
            int facing,
            Color tint,
            float effectAlpha = 1f,
            int recordedFrame = -1,
            string overlayKey = null,
            float actionElapsed = 0,
            float actionDuration = 0,
            float skinOpacity = 1f,
            float skinShade = 1f,
            string look = null)
        {
            var actor = ImportedAppearance(job);

            if (actor == null)
            {
                return;
            }

            ImportedClip clip;

            if (!actor.motions.TryGetValue(pose, out clip))
            {
                ReadJobEffects();
                string replacement = "@body/" + pose;

                if (importedStacks.ContainsKey(JobKey(job) + "/" + replacement))
                {
                    using (ActorPass.Group(PartGroup.Avatar))
                    { // Phase 4.7: a skill body stack in place of the avatar
                        DrawImportedLayers(job, replacement, seconds, foot, scale, facing, tint, false);
                        DrawImportedLayers(job, replacement, seconds, foot, scale, facing, tint, true);
                    }
                    return;
                }

                if (!actor.motions.TryGetValue("idle", out clip))
                {
                    return;
                }
            }

            var effectTint = tint;
            effectTint.a *= effectAlpha;
            using (ActorPass.Group(PartGroup.BackFx))
            {
                DrawImportedLayers(job, clip.name, seconds, foot, scale, facing, effectTint, false);
            }

            tint.a *= skinOpacity;
            tint.r *= skinShade;
            tint.g *= skinShade;
            tint.b *= skinShade;
            // Phase 4.7: the wardrobe layers come from the one AvatarLook of the look (RaidDemoApp.AvatarLook.cs; same JobLayers result)
            string drawnLook = look ?? BasicJobLook(job);
            var avatarLook = AvatarLookFor(job, drawnLook);
            var character = ActorPass.CurrentCharacter;

            if (character != null)
            {
                character.ShowLook(drawnLook, avatarLook.Look);
            }

            using (ActorPass.Group(PartGroup.Avatar))
            {
                ImportedSprite(
                    actor,
                    clip,
                    seconds,
                    foot,
                    scale,
                    facing,
                    tint,
                    recordedFrame,
                    overlayKey == null ? null : FindRecordedOverlay(overlayKey),
                    effectAlpha,
                    actionElapsed,
                    actionDuration,
                    avatarLook.Array);
            }

            using (ActorPass.Group(PartGroup.FrontFx))
            {
                DrawImportedLayers(job, clip.name, seconds, foot, scale, facing, effectTint, true);
            }
        }
        float importedCasterShear;

        void DrawImportedPlayer(PlayerState p, RaidMotion.Pose pose, Vector2 foot, Color tint)
        {
            string key = pose.Clip;
            float clipTime = pose.Time;
            int recordedFrame = -1;
            string overlayKey = null;
            float skinOpacity = 1f, skinShade = 1f;
            float elapsed = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;

            if (p.ActionDuration > 0 && elapsed < p.ActionDuration && p.Hp > 0 && p.StunTime <= 0)
            {
                var def = SkillBook.For(p, p.ActiveSkill);

                if (def.Key == "darktemplar_70"
                    && RaidVpEffects.Choice(p, def.Id) != 1
                    && p.RestoredLateSplitTarget != 0
                    && elapsed >= .38f
                    && elapsed < 1.58f)
                {
                    // The original StartB fades to a black silhouette, StartC brings the body back.
                    if (elapsed < 1.28f)
                    {
                        int frame = Mathf.FloorToInt((elapsed - .38f) / .06f);
                        skinShade = frame == 0 ? 50f / 255f : 0f;
                        skinOpacity = frame < 4 ? 1f - .2f * frame : 0f;
                    }
                    else
                    {
                        int frame = Mathf.FloorToInt((elapsed - 1.28f) / .06f);
                        skinShade = frame < 4 ? (frame + 1) * 50f / 255f : 1f;
                    }
                }

                if (def.AirLantern)
                {
                    importedCasterShear = -.6105556f * pose.Facing;
                }

                if (p.ActiveSkill == SkillId.Basic)
                {
                    key = p.ActionAirborne
                        ? "air_attack"
                        : p.ActionDashAttack ? "dash_attack" : "attack" + (p.BasicComboStep > 0 ? (p.BasicComboStep + 1).ToString() : "");

                    if (!string.IsNullOrEmpty(def.Clip) && def.Clip.EndsWith(".ani", StringComparison.OrdinalIgnoreCase))
                    {
                        key = def.Clip;
                    }

                    clipTime = elapsed;
                }
                else
                {
                    key = SkillBook.BodyClip(def, elapsed, out clipTime, p.ActionDuration);

                    if (string.IsNullOrEmpty(key))
                    {
                        key = "idle";
                    }

                    recordedFrame = ImportedRecordedBody(def.Key, elapsed);
                    overlayKey = def.Key;

                    if (p.RestoredChargeMove > 0)
                    {
                        key = p.RestoredChargeMove == 2 ? "run" : "walk";
                        clipTime = elapsed;
                        recordedFrame = -1;
                    }

                    if (def.Key == "darktemplar_64" && p.RestoredDarkVariant == 1)
                    {
                        overlayKey = null;
                    }

                    // 2026-12-01 (effects-complete elementalist): the Sunburst action overlay (sunburst3/4, sunburstfloor 2-4, magiconcharge / magicfullcharge .img) is now
                    //  drawn from the original ANIs (elementalist_31 sunburstcast1/2, sunburstfloor1, MagicOnCharge / MagicFullCharge tracks)
                    if (def.Key == "elementalist_31")
                    {
                        overlayKey = null;
                    }

                    // 2026-12-01 r3: IceFieldBlast.ani (character/mage/effect/icefield/player.img) is bound as the elementalist_59_eng_icefieldblast track
                    if (def.Key == "elementalist_59")
                    {
                        overlayKey = null;
                    }

                    if (DarkEvolutionBody(p, def))
                    {
                        recordedFrame = -1;
                        overlayKey = null;
                    }

                    if (def.Key == "elementalist_365" && p.RestoredKeepFailed && elapsed >= def.ReleaseAt)
                    {
                        // 2026-12-01 round 6: a non-grabbable target keeps the KeepOutfail object (hit 2) -> KeepOutSuccessBody; nothing hit -> KeepOutFail_Body
                        bool keepHit = false;

                        foreach (var kz in sim.Zones)
                        {
                            if (kz.FromPlayer
                                && kz.OwnerId == p.Id
                                && kz.SourceAction == p.ActionSequence
                                && kz.Skill == (int)def.Id
                                && kz.HitIndex == 2)
                            {
                                keepHit = true;
                                break;
                            }
                        }

                        key = keepHit ? "keepoutsuccessbody.ani" : "keepoutfail_body.ani";
                        clipTime = elapsed - def.ReleaseAt;
                        recordedFrame = -1;
                    }
                }
            }
            else if (key.StartsWith("jump_", StringComparison.Ordinal) || key == "land")
            {
                var appearance = ImportedAppearance(p.Job);

                if (appearance != null && appearance.motions.TryGetValue("jump", out var jumping))
                {
                    int last = jumping.frames.Length - 1;
                    int frame = key == "jump_takeoff"
                        ? 0
                        : key == "jump_rise" ? Math.Min(1, last) : key == "jump_fall" ? Math.Max(0, last - 1) : last;

                    if (frame >= 0)
                    {
                        clipTime = .001f;

                        for (int i = 0; i < frame; i++)
                        {
                            clipTime += jumping.ms[i] * .001f;
                        }

                        key = "jump";
                    }
                }
            }

            var previousMatrix = GUI.matrix;

            if (importedCasterShear != 0f)
            {
                // LaunchJOLOnJump.rep keeps the opaque avatar at unit scale and shears around its foot pivot.
                var lean = Matrix4x4.identity;
                lean.m01 = importedCasterShear;
                lean.m03 = -foot.y * importedCasterShear;
                GUI.matrix = previousMatrix * lean;
            }

            try
            {
                DrawImportedPose(
                    p.Job,
                    key,
                    clipTime,
                    foot,
                    1.15f,
                    pose.Facing,
                    tint,
                    ImportedPartyEffectAlpha(p.Id),
                    recordedFrame,
                    overlayKey,
                    elapsed,
                    p.ActionDuration,
                    skinOpacity,
                    skinShade,
                    p.Look);
            }
            finally
            {
                GUI.matrix = previousMatrix;
                importedCasterShear = 0f;
            }
        }
    }
}
