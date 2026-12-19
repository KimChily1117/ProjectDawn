using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 4.7 (Docs/architecture/client-skeleton-20261204.md, section 4.7): layer 3 of DrawGame -- the actor pass: players, the boss (and the banished
    //  room's Nabel), job summons / world objects and Eldir structures, y-sorted together, with each actor's own back / front effects -- is drawn by
    //  GameObjects. ActorBandBegin ... ActorBandEnd records it with the actor pass (View/ActorPass.cs): the drawing code is unchanged except for the
    //  scopes it opens (ActorPass.Character / Actor around an actor, ActorPass.Group / JobState around a part of it), so each picture lands on a
    //  PartView of that actor's view (CharacterView from the job's prefab, ActorView for the rest). The pass draws in call order the moment the band
    //  ends, so the y-sort interleaving is exactly the old one and everything above (covers, front fx, overlays, HUD: 4.8 / 4.9) stays on top.
    //  Text labels ("1P YOU") stay IMGUI in their call-order place (WorldDraw.BeginImgui), as in 4.6.
    //  Switches (QA only, default OFF): --qa-actor-imgui = the band is painted by IMGUI like before phase 4.7 (A/B captures, FPS "before");
    //  --qa-actor-compare <dir> = same-frame A/B (below); --qa-actor-snapshot <dir> = the local character's preview snapshot (below).
    public sealed partial class RaidDemoApp
    {
        static bool actorOffParsed, actorOff;

        static bool ActorPassOff
        {
            get
            {
                if (!actorOffParsed)
                {
                    actorOffParsed = true;
                    actorOff = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-actor-imgui") >= 0;
                }

                return actorOff;
            }
        }

        // the player's character view scope (the local player gets a MyCharacterView)
        ActorPass.Scope ActorCharacter(PlayerState p)
        {
            if (ActorPass.Active == null)
            {
                return default(ActorPass.Scope);
            }

            return ActorPass.Character(p.Id, JobKey(p.Job), net != null && p.Id == net.LocalPlayerId);
        }

        // the boss and what belongs to it in the band (Bakal's damage-up particles)
        void DrawBossActor()
        {
            using (ActorPass.Actor(ActorKind.Boss, 0))
            {
                if (ActorPass.Active != null)
                {
                    ActorPass.Foot(ScreenPoint(sim.Boss.Position));
                }

                DrawBoss();
                using (ActorPass.Group(PartGroup.Status))
                {
                    BossViews.BossStatus(); // phase 5 boss slot (Bakal: break-window particles)
                }
            }
        }
        // job states named on the character's JobVisual (constants: no allocation)
        const string JobStateNenIllusion = "환영폭쇄 illusion",
            JobStateDarkHide = "shadow hiding",
            JobStateDarkShelter = "mirror shelter",
            JobStateElemental = "element states / marks",
            JobStateGuard = "nabel guard stance";

        void ActorBandBegin()
        {
            if (ActorPassOff || worldView == null || worldView.ActorPass == null)
            {
                return; // no shader / QA imgui: the band is IMGUI, exactly the old picture
            }

            WorldDraw.Begin(worldView.ActorPass);

            if (WorldDraw.Active)
            {
                ActorCompareBegin();
            }
        }

        void ActorBandEnd()
        {
            if (actorCmp)
            {
                ActorCompareEnd();
            }
            else if (WorldDraw.Active && ReferenceEquals(WorldDraw.Current, worldView != null ? worldView.ActorPass : null))
            {
                WorldDraw.End();
            }

            if (ActorSnapshotOn)
            {
                ActorSnapshotStep();
            }
        }

        // ---------------- --qa-actor-compare <dir> ----------------
        //  On sampled live frames the band is laid TWICE from one execution: the back buffer under the band (backdrop + ground band, already drawn) is read
        //  first and copied into two textures; every WorldDraw call of the band is recorded for the pass AND painted by IMGUI into texture A. At the end the
        //  pass is drawn onto the screen as usual (C = the back buffer read right after: the real path) and again into texture B. [ACTOR_AB] logs the
        //  channel differences A-B and A-C; the first samples of every floor are saved as <dir>/<kind>-<key>-<n>-{imgui,view,real,diff}.png.
        //  Text labels are not painted in a sampled frame (they would go to A only). Nothing else changes.
        static string actorCompareDir;
        static bool actorCompareParsed;
        RenderTexture actorRtA, actorRtB, actorRtD;
        Texture2D actorBase, actorReadA, actorReadB, actorReadC, actorReadD;
        float actorCompareNext;
        int actorCompareN;
        bool actorCmp;
        RenderTexture actorCmpPrevious;
        readonly Dictionary<string, int> actorCompareSaved = new Dictionary<string, int>(), actorCompareWorst = new Dictionary<string, int>();

        static bool ActorCompareOn
        {
            get
            {
                if (!actorCompareParsed)
                {
                    actorCompareParsed = true;
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "--qa-actor-compare");

                    if (i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        actorCompareDir = Path.GetFullPath(a[i + 1]);
                        Directory.CreateDirectory(actorCompareDir);
                    }
                }

                return actorCompareDir != null;
            }
        }

        void ActorCompareBegin()
        {
            actorCmp = false;

            if (!ActorCompareOn)
            {
                return;
            }

            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;

            if (Time.unscaledTime < actorCompareNext && !(shaking && actorCompareN % 3 == 0))
            {
                return;
            }

            actorCompareNext = Time.unscaledTime + .75f;
            actorCompareN++;
            int w = Screen.width, h = Screen.height;

            if (actorRtA == null || actorRtA.width != w || actorRtA.height != h)
            {
                if (actorRtA != null)
                {
                    actorRtA.Release();
                    Destroy(actorRtA);
                    actorRtB.Release();
                    Destroy(actorRtB);
                    actorRtD.Release();
                    Destroy(actorRtD);
                    Destroy(actorBase);
                    Destroy(actorReadA);
                    Destroy(actorReadB);
                    Destroy(actorReadC);
                    Destroy(actorReadD);
                }

                actorRtA = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                actorRtB = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                actorRtD = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                actorReadD = new Texture2D(w, h, TextureFormat.RGBA32, false);
                actorBase = new Texture2D(w, h, TextureFormat.RGBA32, false);
                actorReadA = new Texture2D(w, h, TextureFormat.RGBA32, false);
                actorReadB = new Texture2D(w, h, TextureFormat.RGBA32, false);
                actorReadC = new Texture2D(w, h, TextureFormat.RGBA32, false);
            }

            actorCmpPrevious = RenderTexture.active;
            RenderTexture.active = null;
            actorBase.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            actorBase.Apply(false); // what is under the band
            Graphics.Blit(actorBase, actorRtA);
            RenderTexture.active = actorRtA;
            worldView.ActorPass.Mirror = true;
            actorCmp = true;
        }

        void ActorCompareEnd()
        {
            actorCmp = false;
            var pass = worldView.ActorPass;
            RenderTexture.active = actorCmpPrevious;
            int quads = pass.QuadCount, parts = pass.PartsThisFrame, actors = pass.ActorCount;
            WorldDraw.End(); // the real draw onto the back buffer; the parts stay pending for the second render
            int w = Screen.width, h = Screen.height;
            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;
            var previous = RenderTexture.active;

            try
            {
                RenderTexture.active = null;
                actorReadC.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                Graphics.Blit(actorBase, actorRtB);
                pass.Render(actorRtB);
                Graphics.Blit(actorBase, actorRtD);
                pass.RenderCamera(actorRtD); // Phase 4.7e: the SpriteRenderers rendered by Unity itself (SortingGroup + sortingOrder), against the same IMGUI frame
                RenderTexture.active = actorRtA;
                actorReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = actorRtB;
                actorReadB.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = actorRtD;
                actorReadD.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
                pass.Mirror = false;
                pass.Reset();
            }

            var a = actorReadA.GetPixels32();
            var b = actorReadB.GetPixels32();
            var c = actorReadC.GetPixels32();
            var dd = actorReadD.GetPixels32();
            int maxB, overB, maxC, overC, maxD, overD;
            double meanB = GroundDiff(a, b, w, 0, out maxB, out overB),
                meanC = GroundDiff(a, c, w, 0, out maxC, out overC),
                meanD = GroundDiff(
                a,
                dd,
                w,
                0,
                out maxD,
                out overD);
            var pick = FloorPickNow();
            string stem0 = pick.Kind + "-" + (pick.Key ?? "none");
            Debug.Log("[ACTOR_AB] key=" + (pick.Key
                ?? "none") + " kind=" + pick.Kind + " frame=" + Time.frameCount + " size=" + w + "x" + h + " quads=" + quads + " parts=" + parts + " actors=" + actors
             + " view: max=" + maxB + " mean=" + meanB.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overB
             + " real: max=" + maxC + " mean=" + meanC.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overC
             + " camera: max=" + maxD + " mean=" + meanD.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overD
             + " shake=" + shake.x.ToString(
                 "F1",
                 CultureInfo.InvariantCulture) + "," + shake.y.ToString(
                     "F1",
                     CultureInfo.InvariantCulture) + " players=" + sim.Players.Count + " scene=" + (sim.IsNabel
                         ? "nabel"
                         : "bakal") + " room=" + ViewedRoom + " jobs=" + ActorJobsLine());
            int saved;
            actorCompareSaved.TryGetValue(stem0, out saved);
            int worst;
            actorCompareWorst.TryGetValue(stem0, out worst);
            bool worse = overB > Mathf.Max(2000, worst * 3 / 2)
                && saved < 14; // a frame clearly worse than any saved one of the floor is kept too
            if (overB > worst)
            {
                actorCompareWorst[stem0] = overB;
            }

            if (saved < 2 || worse)
            {
                Debug.Log("[ACTOR_PARTS] key=" + (pick.Key ?? "none") + " frame=" + Time.frameCount + pass.DescribeFrame());
            }

            if (saved < 2 || shaking && saved < 4 || (maxB > 8 || maxC > 8) && saved < 6 || worse)
            {
                actorCompareSaved[stem0] = saved + 1;
                var diff = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var d32 = new Color32[w * h];

                for (int i = 0; i < d32.Length; i++)
                {
                    int d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b)));
                    byte v = (byte)Mathf.Min(255, d * 16);
                    d32[i] = new Color32(v, v, v, 255);
                }

                diff.SetPixels32(d32);
                diff.Apply(false);
                string stem = Path.Combine(
                    actorCompareDir,
                    stem0 + "-p" + (net != null
                        ? net.LocalPlayerId + 1
                        : 0) + "-" + saved + "-f" + Time.frameCount + (shaking ? "-shake" : ""));

                try
                {
                    File.WriteAllBytes(stem + "-imgui.png", actorReadA.EncodeToPNG());
                    File.WriteAllBytes(stem + "-view.png", actorReadB.EncodeToPNG());
                    File.WriteAllBytes(stem + "-real.png", actorReadC.EncodeToPNG());
                    File.WriteAllBytes(stem + "-camera.png", actorReadD.EncodeToPNG());
                    File.WriteAllBytes(stem + "-diff.png", diff.EncodeToPNG());
                }
                catch (IOException) { } // four clients of one run share the directory
                Destroy(diff);
            }
        }

        string ActorJobsLine()
        {
            var sb = new System.Text.StringBuilder();

            foreach (var p in sim.Players)
            {
                if (p.Departed || p.RoomId != ViewedRoom)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(',');
                }

                sb.Append(JobKey(p.Job));
            }

            return sb.ToString();
        }

        // ---------------- --qa-actor-snapshot <dir> ----------------
        //  The character prefabs' edit-mode preview (View/Actors/CharacterPreview.cs) shows a snapshot of what the game drew: once the local player has stood
        //  idle for 1.5 s in a raid room, its CharacterView's parts (original atlas keys, quads, colours) are written to <dir>/Character_<job>.json.
        static string actorSnapshotDir;
        static bool actorSnapshotParsed;
        float actorIdleSince = -1f;
        bool actorSnapshotDone;

        static bool ActorSnapshotOn
        {
            get
            {
                if (!actorSnapshotParsed)
                {
                    actorSnapshotParsed = true;
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "--qa-actor-snapshot");

                    if (i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        actorSnapshotDir = Path.GetFullPath(a[i + 1]);
                        Directory.CreateDirectory(actorSnapshotDir);
                    }
                }

                return actorSnapshotDir != null;
            }
        }

        void ActorSnapshotStep()
        {
            if (actorSnapshotDone
                || worldView == null
                || worldView.ActorPass == null
                || net == null
                || Event.current.type != EventType.Repaint)
            {
                return;
            }

            var view = worldView.ActorPass.FindCharacter(net.LocalPlayerId);

            if (view == null || view.Avatar == null || view.Avatar.Look == null || net.LocalPlayerId >= sim.Players.Count)
            {
                actorIdleSince = -1f;
                return;
            }

            var p = sim.Players[net.LocalPlayerId];
            bool idle = p.Hp > 0
                && p.ActionDuration <= 0
                && p.JumpHeight <= .001f
                && (view.Animator.Clip == "idle" || view.Animator.Clip == "muse_idle")
                && view.PartsDrawn > 0;

            if (!idle)
            {
                actorIdleSince = -1f;
                return;
            }

            if (actorIdleSince < 0)
            {
                actorIdleSince = Time.unscaledTime;
                return;
            }

            if (Time.unscaledTime - actorIdleSince < 1.5f)
            {
                return;
            }

            actorSnapshotDone = true;
            var parts = new List<PartView>();
            view.CollectDrawn(parts);
            var shot = new CharacterSnapshot
            {
                job = view.Job,
                look = view.Avatar.Look.Look,
                clip = view.Animator.Clip,
                frame = view.Animator.Frame,
                source = "--qa-actor-snapshot " + DateTime.Now.ToString(
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture) + " room=" + ViewedRoom + " " + (sim.IsNabel ? "nabel" : "bakal")
            };
            var list = new List<PartSnapshot>();
            float k = view.PixelScale > 0 ? 1f / view.PixelScale : 1f;
            var foot = view.Foot;

            foreach (var part in parts)
            {
                // Phase 4.7e: a part is one quad; its corners and the uv on the ORIGINAL atlas (not the shared page) are what the preview needs
                var v = new[] { part.c0, part.c1, part.c2, part.c3 };
                var uv = new[] { part.s0, part.s1, part.s2, part.s3 };
                var ps = new PartSnapshot
                {
                    group = PartGroups.Name(ActorView.GroupOf(part)),
                    label = part.Picture,
                    resource = TextureKeys.KeyOf(part.Texture),
                    shader = part.MaterialName,
                    xy = new float[8],
                    uv = new float[8],
                    colors = new Color32[] { part.col }
                };

                for (int i = 0; i < 4; i++)
                {
                    ps.xy[i * 2] = (v[i].x - foot.x) * k;
                    ps.xy[i * 2 + 1] = (-v[i].y - foot.y) * k;
                    ps.uv[i * 2] = uv[i].x;
                    ps.uv[i * 2 + 1] = uv[i].y;
                }

                list.Add(ps);
            }

            shot.parts = list.ToArray();
            string file = Path.Combine(actorSnapshotDir, "Character_" + view.Job + ".json");

            try
            {
                File.WriteAllText(file, JsonUtility.ToJson(shot, true));
                Debug.Log("[ACTOR_SNAPSHOT] " + file + " parts=" + list.Count + " look=" + shot.look + " clip=" + shot.clip + " frame=" + shot.frame);
            }
            catch (IOException e)
            {
                Debug.LogWarning("[ACTOR_SNAPSHOT] " + e.Message);
            }
        }
    }
}
