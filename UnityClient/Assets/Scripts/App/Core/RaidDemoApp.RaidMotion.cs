using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly RaidRenderMotion raidMotion = new RaidRenderMotion();

        // Only fill the fraction of the current warning tick. In particular, do not
        // enter the hit or recovery branch a frame ahead of the simulation.
        float WarningFrameAge(AttackZone zone)
        {
            if (!tickInterpolation || raidMotion.Disabled || zone.FromPlayer || zone.Age < 0 ||
                zone.Age >= zone.Telegraph || showBoxes || skillGallery || idleReview ||
                encounterReview || sim.CinematicActive || pauseMenu)
                return zone.Age;
            return Mathf.Min(zone.Telegraph, zone.Age + Mathf.Min(RaidSimulation.FixedStep, PresentationExtrapolation()));
        }

        // Only the repaint sees the view. Input, prediction, hit tests and the next Update
        // retain the original objects, including if a presenter exits via ExitGUIException.
        void DrawGame()
        {
            var source = sim;
            try
            {
                if (tickInterpolation && !raidMotion.Disabled && !skillGallery && !encounterReview &&
                    !idleReview && !showBoxes && Event.current.type == EventType.Repaint &&
                    source != null && source.Mode == EncounterMode.Fighting && !source.CinematicActive)
                    sim = raidMotion.Prepare(source, ViewedRoom, ergonFilm ? Time.frameCount / 120f : Time.unscaledTime, Time.frameCount);
                else if (Event.current.type == EventType.Repaint)
                    raidMotion.Reset();

                DrawGameFrame();
            }
            finally
            {
                sim = source;
            }
        }

        sealed class RaidRenderMotion
        {
            internal readonly bool Disabled = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-raid-interp") >= 0;
            readonly bool trace = Array.IndexOf(Environment.GetCommandLineArgs(), "--raid-motion-probe") >= 0;

            enum Group { Boss, Zone, Objective, Eldir, Bakal, Ergon, Sphere, Repair, Fire }
            struct Sample
            {
                internal Vector3 start, end;
                internal float changed, duration;
                internal int tick;

                internal Vector3 At(float now)
                {
                    if (duration <= 0 || now >= changed + duration) return end;
                    return Vector3.Lerp(start, end, (now - changed) / duration);
                }
            }

            // Double buffering drops despawned entities, including slots reused on the next frame.
            Dictionary<(Group, int, int, int), Sample> previous = new Dictionary<(Group, int, int, int), Sample>(128);
            Dictionary<(Group, int, int, int), Sample> current = new Dictionary<(Group, int, int, int), Sample>(128);
            readonly List<AttackZone> zones = new List<AttackZone>();
            readonly List<NabelObjective> objectives = new List<NabelObjective>(), eldir = new List<NabelObjective>();
            readonly List<float> spheres = new List<float>(), repairs = new List<float>(), fire = new List<float>();
            int[] bakal, ergon;
            RaidSimulation raw, view;
            int lastFrame = -1, tick;
            float time;
            (int room, int stage, int phase, bool corridor, bool hidden) scene;
            readonly int[] blends = new int[9];
            int frames, resets;
            float logAt;

            internal void Reset()
            {
                lastFrame = -1;
                current.Clear();
                previous.Clear();
                raw = view = null;
            }

            internal RaidSimulation Prepare(RaidSimulation source, int room, float now, int frame)
            {
                if (frame == lastFrame && ReferenceEquals(raw, source)) return view;
                var key = (room, source.IsErgon ? -2 : source.IsNabel ? source.NabelStage : -1,
                    source.IsErgon ? source.ErgonPhaseNow : source.IsNabel ? source.NabelBossPhase : source.Boss.Phase,
                    source.NabelCorridor, source.IsErgon && source.ErgonHidden);
                if (lastFrame < 0 || frame != lastFrame + 1 || !scene.Equals(key) ||
                    source.TickIndex < tick || source.TickIndex > tick + 4 || now - time > .075f)
                    Reset();

                scene = key;
                lastFrame = frame;
                tick = source.TickIndex;
                time = now;
                raw = view = source;
                (current, previous) = (previous, current);
                current.Clear();

                if (source.Boss.Hp > 0)
                {
                    Vector2 pos = source.Boss.Position;
                    if (Blend(Group.Boss, 0, source.BossRoomId, 0, pos, 1.5f, out var shown))
                    {
                        var copy = source.Boss.Clone();
                        copy.Position = new Vector2(shown.x, shown.y);
                        Writable().Boss = copy;
                    }
                }

                SmoothZones();
                SmoothObjectives(source.NabelObjectives, objectives, Group.Objective);
                SmoothObjectives(source.EldirObjects, eldir, Group.Eldir);

                if (source.IsErgon)
                    SmoothPacked(source.ErgonObj, ref ergon, true);
                else if (!source.IsNabel)
                    SmoothPacked(source.BakalObj, ref bakal, false);
                else
                {
                    SmoothNabel(source.NabelSpheres, spheres, Group.Sphere, RaidSimulation.SphereN);
                    SmoothNabel(source.NabelM0Obj, repairs, Group.Repair, RaidSimulation.NabelM0Rec);
                    SmoothNabel(source.NabelM2Obj, fire, Group.Fire, RaidSimulation.NabelM2Rec);
                }
                if (trace) Report();
                return view;
            }

            // Lazy copy-on-write. No deep copy of the whole encounter for a render frame.
            RaidSimulation Writable()
            {
                if (ReferenceEquals(raw, view)) view = raw.CreateRenderView();
                return view;
            }

            bool Blend(Group group, int id, int kind, int born, Vector3 value, float limit, out Vector3 shown, bool heading = false)
            {
                var key = (group, id, kind, born);
                shown = value;
                if (!previous.TryGetValue(key, out var s))
                {
                    current[key] = new Sample { start = value, end = value, tick = tick };
                    return false;
                }

                var delta = value - s.end;
                if (heading) delta.z = Mathf.DeltaAngle(s.end.z, value.z);
                if (delta.sqrMagnitude > 1e-10f)
                {
                    var start = s.At(time);
                    // Never chase a teleport, a correction larger than one body, or an abrupt turn.
                    float dx = value.x - start.x, dy = value.y - start.y;
                    bool snap = dx * dx + dy * dy > limit * limit ||
                        (heading ? Mathf.Abs(Mathf.DeltaAngle(start.z, value.z)) > 55 : Mathf.Abs(value.z - start.z) > limit);
                    if (heading) start.z = value.z - Mathf.DeltaAngle(start.z, value.z);
                    s.start = start;
                    s.end = value;
                    s.changed = time;
                    // Only bridge a pair of real samples. Stop on the last known position
                    // after at most two ticks, even if the next network update stalls.
                    s.duration = snap ? 0 : (tick - s.tick == 2 ? 2 : 1) * RaidSimulation.FixedStep;
                    s.tick = tick;
                    if (snap && trace) resets++;
                }

                current[key] = s;
                shown = s.At(time);
                if (shown == value) return false;
                if (trace) blends[(int)group]++;
                return true;
            }

            void SmoothZones()
            {
                bool copied = false;
                for (int i = 0; i < raw.Zones.Count; i++)
                {
                    var z = raw.Zones[i];
                    if (z.FromPlayer || z.Age < 0 || z.Age >= z.Telegraph + z.ActiveTime) continue;
                    // A warning must reach its final location at activation, even after tracking.
                    int stage = (int)z.Shape * 2 + (z.Age >= z.Telegraph ? 1 : 0);
                    var p = new Vector3(z.Center.x, z.Center.y, z.RotationDegrees);
                    if (!Blend(Group.Zone, z.Id, stage, z.RoomId, p, 1.5f, out var shown, true)) continue;
                    if (!copied)
                    {
                        zones.Clear();
                        zones.AddRange(raw.Zones);
                        Writable().Zones = zones;
                        copied = true;
                    }
                    var copy = z.Clone();
                    copy.Center = new Vector2(shown.x, shown.y);
                    copy.RotationDegrees = shown.z;
                    zones[i] = copy;
                }
            }

            void SmoothObjectives(List<NabelObjective> src, List<NabelObjective> dst, Group group)
            {
                bool copied = false;
                for (int i = 0; i < src.Count; ++i)
                {
                    var o = src[i];
                    if (!o.Active) continue;
                    Vector2 pos = o.Position;
                    if (!Blend(group, o.Id, (int)o.Kind, o.SpawnTick, pos, 1.5f, out var shown)) continue;
                    if (!copied)
                    {
                        dst.Clear();
                        dst.AddRange(src);
                        if (group == Group.Eldir) Writable().EldirObjects = dst;
                        else Writable().NabelObjectives = dst;
                        copied = true;
                    }
                    var copy = o.Clone();
                    copy.Position = new Vector2(shown.x, shown.y);
                    dst[i] = copy;
                }
            }

            void SmoothPacked(int[] src, ref int[] dst, bool forest)
            {
                int stride = forest ? ErgonObjRules.Stride : BakalObjRules.Stride;
                int born = forest ? ErgonObjRules.Born : BakalObjRules.OBorn;
                int x = forest ? ErgonObjRules.X8 : BakalObjRules.OX, y = forest ? ErgonObjRules.Y8 : BakalObjRules.OY;
                float scale = forest ? 8 : BakalObjRules.Fx;
                bool copied = false;
                for (int b = 0; b + stride <= src.Length; b += stride)
                {
                    int kind = src[b];
                    if (kind == 0) continue;
                    var p = new Vector3(src[b + x], src[b + y], forest ? 0 : src[b + BakalObjRules.OZ]);
                    if (!Blend(forest ? Group.Ergon : Group.Bakal, b, kind, src[b + born], p, 84 * scale, out var shown)) continue;
                    if (!copied)
                    {
                        if (dst == null || dst.Length != src.Length) dst = new int[src.Length];
                        Array.Copy(src, dst, src.Length);
                        if (forest) Writable().ErgonObj = dst;
                        else Writable().BakalObj = dst;
                        copied = true;
                    }
                    dst[b + x] = Mathf.RoundToInt(shown.x);
                    dst[b + y] = Mathf.RoundToInt(shown.y);
                    if (!forest) dst[b + BakalObjRules.OZ] = Mathf.RoundToInt(shown.z);
                }
            }

            void SmoothNabel(List<float> src, List<float> dst, Group group, int stride)
            {
                bool copied = false;
                bool sphere = group == Group.Sphere;
                for (int b = 0; b + stride <= src.Count; b += stride)
                {
                    // M0 bullets store a target and a landing tick in the kit's X/Y slots.
                    if (group == Group.Repair && src[b] != 2) continue;
                    int x = b + (sphere ? 3 : 2), id = (int)src[b + (sphere ? 0 : 1)];
                    int state = (int)src[b + (sphere ? 1 : 4)];
                    int born = (int)src[b + (sphere ? 2 : 5)];
                    var p = new Vector3(src[x], src[x + 1], sphere ? src[x + 2] : 0);
                    if (!Blend(group, id, state, born, p, 84, out var shown)) continue;
                    if (!copied)
                    {
                        dst.Clear();
                        dst.AddRange(src);
                        if (sphere) Writable().NabelSpheres = dst;
                        else if (group == Group.Repair) Writable().NabelM0Obj = dst;
                        else Writable().NabelM2Obj = dst;
                        copied = true;
                    }
                    dst[x] = shown.x;
                    dst[x + 1] = shown.y;
                    if (sphere) dst[x + 2] = shown.z;
                }
            }

            void Report()
            {
                frames++;
                if (time < logAt) return;
                Debug.Log($"[RAID_MOTION] tick={tick} frames={frames} blends boss={blends[0]} zone={blends[1]} objective={blends[2]} eldir={blends[3]} bakal={blends[4]} ergon={blends[5]} sphere={blends[6]} repair={blends[7]} fire={blends[8]} snaps={resets}");
                Array.Clear(blends, 0, blends.Length);
                frames = resets = 0;
                logAt = time + 5;
            }
        }
    }
}
