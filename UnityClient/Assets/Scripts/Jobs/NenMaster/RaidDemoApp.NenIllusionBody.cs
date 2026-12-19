using ProjectDawn.View;
using System;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-03 환영폭쇄 (#69) illusion body. The original illusion does not move (fixture mob, no move ANI; the skill text says an enemy
        //  "bumps into" it; the rush belongs to 의지를 담은 넨 #119) -- it stands. Its body is the caster's own avatar (kensin.skl: "넨마스터로
        //  전직 시 분신은 시전자의 모습을 반영한다"): the imported Nen Master body clips kensinbodystart (2 frames, 180 ms) -> kensinbodyloop
        //  (400 / 1000 / 600 ms, looping) -> kensinbodyend (120 + 60 ms) with the caster's wardrobe layers (same renderer as the player).
        //  Every frame of the three ANIs carries [SHADER EFFECT] HSLCOLOURIZE HAZE 210 70 90 0.5 5 0.6 0.4 -40, drawn with the port of
        //  shimmer speed 0.5, amplitude 5 px, vertical frequency 0.6, bottom-fade slope 0.4 from the foot y - 40 px; flag 1 (the engine
        //  drops it to 0 only while its owner object is in state 2, not reproduced). The RGBA alpha (127..233) is applied by ImportedSprite.
        const float NenIllusionHue = 210f, NenIllusionSat = 70f, NenIllusionLight = 90f;
        static readonly Vector4 NenIllusionHaze = new Vector4(.5f, 5f, .6f, .4f);
        const float NenIllusionHazeYOffset = -40f;
        float nenHslFootY, nenHslLight = NenIllusionLight, nenHslYOffset = NenIllusionHazeYOffset; // per-frame values for the VP clones
        Vector4 nenHslHaze = NenIllusionHaze;
        static readonly int NenHazeId = Shader.PropertyToID("_Haze"),
            NenGeoId = Shader.PropertyToID("_Geo"),
            NenUvId = Shader.PropertyToID("_Uv"),
            NenTexSizeId = Shader.PropertyToID("_TexSize");

        struct NenIllusionView
        {
            public bool Seen, Ending;
            public Vector2 Pos;
            public int Facing, Room;
            public float EndClock;
        }
        NenIllusionView[] nenIllusionViews = new NenIllusionView[8];
        Material nenHslMaterial;
        bool nenHslActive;
        static readonly int NenHslId = Shader.PropertyToID("_Hsl");

        // GUI.matrix (facing flip) applies like the other Graphics.DrawTexture sprites; false = no shader, the caller draws the plain sprite.
        bool DrawHslSprite(Rect screen, Texture texture, Rect uv, Color color)
        {
            if (!nenHslActive)
            {
                return false;
            }

            if (nenHslMaterial == null)
            {
                var shader = Resources.Load<Shader>("Shaders/HslColourize");

                if (shader != null)
                {
                    nenHslMaterial = new Material(shader);
                }
            }

            if (nenHslMaterial == null)
            {
                return false;
            }

            if (!ProjectDawn.View.WorldDraw.Painting)
            {
                return true;
            }

            color.a *= drawAlphaScale;
            float scale = screen.height / Mathf.Max(1e-3f, uv.height * texture.height); // GUI px per sprite px
            nenHslMaterial.SetVector(NenHslId, new Vector4(NenIllusionHue, NenIllusionSat, nenHslLight, 1f));
            nenHslMaterial.SetVector(NenHazeId, nenHslHaze);
            nenHslMaterial.SetVector(NenGeoId, new Vector4(screen.y, screen.height, nenHslFootY / scale + nenHslYOffset, scale));
            nenHslMaterial.SetVector(NenUvId, new Vector4(uv.x, uv.y, uv.width, uv.height));
            nenHslMaterial.SetVector(NenTexSizeId, new Vector4(texture.width, texture.height, 0, 0));
            WorldDraw.DrawTexture(screen, texture, uv, 0, 0, 0, 0, color, nenHslMaterial);
            return true;
        }

        static float NenClipSeconds(ImportedClip clip)
        {
            float t = 0f;

            foreach (int ms in clip.ms)
            {
                t += Mathf.Max(1, ms) * .001f;
            }

            return t;
        }

        void DrawNenIllusion(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleNenMaster
                || sim == null
                || p.Id < 0
                || p.Id >= sim.Players.Count
                || !ReferenceEquals(sim.Players[p.Id], p))
            {
                return;
            }

            var actor = ImportedAppearance(p.Job);
            ImportedClip start, loop, end;

            if (actor == null || !actor.motions.TryGetValue(
                "kensinbodystart_body.ani",
                out start) || !actor.motions.TryGetValue("kensinbodyloop_body.ani", out loop)
                || !actor.motions.TryGetValue("kensinbodyend_body.ani", out end))
            {
                return;
            }

            if (p.Id >= nenIllusionViews.Length)
            {
                Array.Resize(ref nenIllusionViews, p.Id + 4);
            }

            int id = p.Id;
            bool alive = p.NenStandingIllusion && p.NenIllusionUntilTick > sim.TickIndex && !p.Departed && p.Hp > 0;
            ImportedClip clip = null;
            float t = 0f;

            if (alive)
            {
                float age = (sim.TickIndex - p.NenIllusionBornTick) * RaidSimulation.FixedStep + PresentationExtrapolation();

                if (age < 0f)
                {
                    return; // still in the 0.2 s casting phase
                }

                nenIllusionViews[id].Seen = true;
                nenIllusionViews[id].Ending = false;
                nenIllusionViews[id].Pos = p.NenIllusionPos;
                nenIllusionViews[id].Facing = p.NenIllusionFacing;
                nenIllusionViews[id].Room = p.NenIllusionRoom;
                float startLength = NenClipSeconds(start);

                if (age < startLength)
                {
                    clip = start;
                    t = age;
                }
                else
                {
                    clip = loop;
                    t = age - startLength;
                }
            }
            else if (nenIllusionViews[id].Seen)
            {
                // exploded / expired / replaced-away: the end ANI (fade out) plays once at the last position
                nenIllusionViews[id].Seen = false;
                nenIllusionViews[id].Ending = true;
                nenIllusionViews[id].EndClock = Time.unscaledTime;
            }

            if (clip == null && nenIllusionViews[id].Ending)
            {
                t = Time.unscaledTime - nenIllusionViews[id].EndClock;

                if (t >= NenClipSeconds(end))
                {
                    nenIllusionViews[id].Ending = false;
                    return;
                }

                clip = end;
            }

            if (clip == null || nenIllusionViews[id].Room != ViewedRoom)
            {
                return;
            }

            var view = nenIllusionViews[id];
            Vector2 foot = ScreenPoint(view.Pos);
            string look = string.IsNullOrEmpty(p.Look) ? BasicJobLook(p.Job) : p.Look;
            nenHslActive = true;
            nenHslFootY = foot.y;

            try
            {
                ImportedSprite(actor, clip, t, foot, 1.15f, view.Facing, Color.white, -1, null, 1f, 0f, 0f, JobLayers(p.Job, look));
            }
            finally
            {
                nenHslActive = false;
            }
        }

        const string JobStateNenVpClone = "넨마 VP 분신";

        // 2026-12-10 VP clones (Research/nen-vp-clones-20261210/SPEC.md §1-4, §9): the caster's avatar layers drawn with the clone body clip
        //  at the sim's clone spot (no owner attach in the original). Alpha comes from the clip's frame RGBA (ImportedSprite applies it); the
        //  generated from the dumps: Research/nen-vp-clones-20261210/hsl-table.txt), drawn with the same shader port as 환영폭쇄.
        //  Not applied: [GRAPHIC EFFECT] LINEARDODGE of the 광룡 clips and the ghost mode byte 2 (the HSL material blends normally).
        //  섬광환격 VP2: saintillusioncast_illusion (450 ms at the caster's ANI rate), at the cast spot.
        //  광룡십삼장 VP2: state 2 rise (50 ms, 200 px) -> nenhitillusion (2400 ms) -> moveillusion (220 ms forward 209 px, down to the floor).
        //  흡기공탄 VP1: Back / Front clones 50 px behind at y -/+ 50, ANI 210 % while the ball casts (541 ms) then 100 %.
        //  사자후 VP2: roarstun_illusion 170 px in front on the floor (3150 ms).
        static readonly System.Collections.Generic.Dictionary<string, float[]> NenCloneHsl = new System.Collections.Generic.Dictionary<string, float[]>
        {
            { "saintillusioncast_illusion.ani", new[] { // 18 frames
                90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,
                90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,
                90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,
                90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
            { "lightdragonthirteenstartjumpillusion_body.ani", new[] { // 4 frames
                90f, 1f, 0.04f, 5f, 0.4f, -40f,  90f, 1f, 0.04f, 5f, 0.4f, -40f,  90f, 1f, 0.04f, 5f, 0.4f, -40f,
                90f, 1f, 0.04f, 5f, 0.4f, -40f,
            } },
            { "lightdragonthirteennenhitillusion_body.ani", new[] { // 31 frames
                120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,
                120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 0.1f, 4f, 0.9f, 0.4f, -45f,
                120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,
                120f, 0.1f, 4f, 0.7f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,
                120f, 0.1f, 4f, 0.9f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,
                120f, 0.04f, 1f, 0.4f, 0.4f, -45f,  120f, 0.04f, 4f, 0.9f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,
                120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,
                120f, 1f, 6f, 0.5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 6f, 0.5f, 0.4f, -45f,
                120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 0.01f, 6f, 0.9f, 0.4f, -45f,
                120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 1f, 0.04f, 5f, 0.4f, -45f,  120f, 0.01f, 6f, 0.9f, 0.4f, -45f,
                120f, 1f, 0.04f, 5f, 0.4f, -45f,
            } },
            { "lightdragonthirteenmoveillusion_body.ani", new[] { // 1 frames
                120f, 0.5f, 6f, 0.9f, 0f, 0f,
            } },
            { "inhaledenergytalismanillusionback_body.ani", new[] { // 17 frames
                90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 6f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 0.9f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.5f, 5f, 1f, 0.4f, -40f,  90f, 0.5f, 12f, 0.6f, 0.4f, -40f,
                90f, 0.5f, 12f, 0.6f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
            { "inhaledenergytalismanillusionfront_body.ani", new[] { // 17 frames
                90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.5f, 6f, 0.9f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 5f, 1f, 0.4f, -40f,  90f, 0.04f, 6f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 0.9f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.5f, 5f, 1f, 0.4f, -40f,  90f, 0.5f, 12f, 0.6f, 0.4f, -40f,
                90f, 0.5f, 12f, 0.6f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
            { "saintillusion01_body.ani", new[] { // 5 frames
                90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,
                90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
            { "saintillusion02_body.ani", new[] { // 5 frames
                90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,
                90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
            { "saintillusion03_body.ani", new[] { // 7 frames
                90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,
                90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,  90f, 0.03f, 3.5f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
            { "roarstun_illusion.ani", new[] { // 14 frames
                90f, 0.5f, 5f, 0.6f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 6f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 0.9f, 0.4f, -40f,  90f, 0f, 0f, 0f, 0.4f, -40f,
                90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,  90f, 0.5f, 5f, 1f, 0.4f, -40f,
                90f, 0.5f, 12f, 0.6f, 0.4f, -40f,  90f, 0.04f, 4f, 1f, 0.4f, -40f,
            } },
        };

        void DrawNenClone(ImportedActor actor, ImportedClip clip, float seconds, Vector2 foot, int facing, BkLayer[] layers, float scale = 1.15f)
        {
            int frame = 0;

            if (!clip.loop)
            {
                float ms = Mathf.Max(0f, seconds) * 1000f;

                while (frame < clip.frames.Length - 1 && ms >= Mathf.Max(1, clip.ms[frame]))
                {
                    ms -= Mathf.Max(1, clip.ms[frame]);
                    frame++;
                }
            }

            float[] rows = null;
            bool hsl = clip.name != null && NenCloneHsl.TryGetValue(clip.name, out rows) && frame * 6 + 5 < rows.Length && rows[frame * 6] >= 0f;

            if (hsl)
            {
                nenHslActive = true;
                nenHslFootY = foot.y;
                nenHslLight = rows[frame * 6];
                nenHslHaze = new Vector4(rows[frame * 6 + 1], rows[frame * 6 + 2], rows[frame * 6 + 3], rows[frame * 6 + 4]);
                nenHslYOffset = rows[frame * 6 + 5];
            }

            try
            {
                ImportedSprite(actor, clip, seconds, foot, scale, facing, Color.white, -1, null, 1f, 0f, 0f, layers);
            }
            finally
            {
                nenHslActive = false;
                nenHslLight = NenIllusionLight;
                nenHslHaze = NenIllusionHaze;
                nenHslYOffset = NenIllusionHazeYOffset;
            }
        }

        // the time inside `clip` (its own frame table) that shows `part` of frame `frame`
        static float NenClipTimeAt(ImportedClip clip, int frame, float part)
        {
            float ms = 0f;
            frame = Mathf.Clamp(frame, 0, clip.ms.Length - 1);

            for (int i = 0; i < frame; i++)
            {
                ms += Mathf.Max(1, clip.ms[i]);
            }

            return (ms + Mathf.Clamp01(part) * Mathf.Max(1, clip.ms[frame]) * .999f) * .001f;
        }

        void DrawNenVpClones(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleNenMaster
                || sim == null
                || p.Id < 0
                || p.Id >= sim.Players.Count
                || !ReferenceEquals(sim.Players[p.Id], p)
                || p.Departed)
            {
                return;
            }

            var actor = ImportedAppearance(p.Job);

            if (actor == null)
            {
                return;
            }

            string look = string.IsNullOrEmpty(p.Look) ? BasicJobLook(p.Job) : p.Look;
            var layers = JobLayers(p.Job, look);
            float extra = PresentationExtrapolation();

            if (p.NenSaintCloneUntilTick > sim.TickIndex && p.NenSaintCloneRoom == ViewedRoom
                && actor.motions.TryGetValue(RaidSimulation.NenSaintCloneClip, out var saint))
            {
                float age = (sim.TickIndex - p.NenSaintCloneBornTick) * RaidSimulation.FixedStep + extra;
                float t = age * p.NenSaintCloneRate;

                if (age >= 0f && t < RaidSimulation.NenSaintCloneSeconds)
                {
                    DrawNenClone(actor, saint, t, ScreenPoint(p.NenSaintClonePos), p.NenSaintCloneFacing, layers);
                }
            }

            if (p.NenDragonCloneRoom == ViewedRoom && sim.NenDragonCloneAlive(p))
            {
                float age = (sim.TickIndex - p.NenDragonCloneBornTick) * RaidSimulation.FixedStep + extra;
                string key = RaidSimulation.NenDragonCloneAt(p, age, out float t, out float forward, out float height);

                if (age >= 0f && key != null && actor.motions.TryGetValue(key, out var dragon))
                {
                    Vector2 at = p.NenDragonClonePos;
                    at.x += p.NenDragonCloneFacing * forward;
                    DrawNenClone(actor, dragon, t, ScreenAt(at, Mathf.Max(0f, height) * 65f), p.NenDragonCloneFacing, layers);
                }
            }

            if (p.NenAbsorbCloneUntilTick > sim.TickIndex && p.NenAbsorbCloneRoom == ViewedRoom)
            {
                float age = (sim.TickIndex - p.NenAbsorbCloneBornTick) * RaidSimulation.FixedStep + extra;
                float part = 0f;
                int frame = age >= 0f ? RaidSimulation.NenAbsorbCloneFrameAt((int)(age * 1000f), out part) : -1;

                if (frame >= 0)
                {
                    // Back (source y - 50, farther from the camera) first, Front over it
                    if (actor.motions.TryGetValue(RaidSimulation.NenAbsorbBackClip, out var back))
                    {
                        DrawNenClone(actor, back, NenClipTimeAt(back, frame, part), ScreenPoint(RaidSimulation.NenAbsorbCloneSpot(p, false)),
                            p.NenAbsorbCloneFacing, layers);
                    }

                    if (actor.motions.TryGetValue(RaidSimulation.NenAbsorbFrontClip, out var front))
                    {
                        DrawNenClone(actor, front, NenClipTimeAt(front, frame, part), ScreenPoint(RaidSimulation.NenAbsorbCloneSpot(p, true)),
                            p.NenAbsorbCloneFacing, layers);
                    }
                }
            }

            //  ANI level[4] = 136 %, illusions 1..3 slide 200 px ease-out; place and clock come from the explosion zone of the same hit
            //  (RaidSimulation.NenSaintIllusionAt). The live frame is mapped onto the json clip's frame (its times are the First server's).
            foreach (var zone in sim.Zones)
            {
                if (zone.OwnerId != p.Id || zone.RoomId != ViewedRoom
                    || !RaidSimulation.NenSaintIllusionAt(zone, extra, out int saintIndex, out float saintMs, out var saintAt)
                    || !actor.motions.TryGetValue(RaidNenSaint.IllusionClip[saintIndex], out var moving))
                {
                    continue;
                }

                int saintFrame = RaidSimulation.NenSaintIllusionFrame(saintIndex, saintMs, out float saintPart);

                if (saintFrame >= moving.frames.Length)
                {
                    continue;
                }

                DrawNenClone(actor, moving, NenClipTimeAt(moving, saintFrame, saintPart), ScreenPoint(saintAt), zone.Facing < 0 ? -1 : 1, layers,
                    1.15f * RaidNenSaint.IllusionScale);
            }

            if (p.NenRoarCloneUntilTick > sim.TickIndex && p.NenRoarCloneRoom == ViewedRoom
                && actor.motions.TryGetValue(RaidSimulation.NenRoarCloneClip, out var roar))
            {
                float age = (sim.TickIndex - p.NenRoarCloneBornTick) * RaidSimulation.FixedStep + extra;
                float t = age * p.NenRoarCloneRate;

                if (age >= 0f && t < RaidSimulation.NenRoarCloneSeconds)
                {
                    DrawNenClone(actor, roar, t, ScreenPoint(p.NenRoarClonePos), p.NenRoarCloneFacing, layers);
                }
            }
        }
    }
}
