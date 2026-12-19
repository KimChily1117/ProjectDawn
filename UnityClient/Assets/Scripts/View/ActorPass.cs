using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectDawn.View
{
    // Phase 4.7: the actor pass -- layer 3 of DrawGame (players, bosses, summons, Eldir structures, y-sorted together, with the per-actor back / front
    // effects) drawn by GameObjects. Same recording rules as the 4.6 ground band (WorldDrawPass): while it records (WorldDraw.Begin ... End, Repaint
    // only) every WorldDraw call becomes a quad; nothing is painted by IMGUI. The raid's drawing code opens an actor scope around each actor it draws
    // (ActorPass.Character / Actor) and a group scope around each part of it (ActorPass.Group: avatar, weapon, effects, job state, ...).
    //
    // PHASE 4.7e (user 2026-12-05, "4.8 전에 전환"): every quad is a PartView with a SpriteRenderer (4.7: a MeshRenderer + MaterialPropertyBlock per
    // run of quads). The sprite is made on a shared atlas page (SpritePages: the small runtime-decoded atlases are copied once onto 4096 x 2048 pages) when
    // the material does not depend on the texture's own coordinates, so the parts of a character share a texture.
    //
    // ORDER. The drawing code already walks the actors in y order (and draws each actor's back effects, body, front effects in order), so the call
    // order IS the depth order: every part's sortingOrder = its position in the frame's call order, and each actor's SortingGroup sits at its first
    // part (ActorView.ApplySorting) -- the IMGUI order, interleaving between actors included. Text labels stay IMGUI (WorldDraw.BeginImgui draws the
    // pass so far first, so a label lands between the pictures before and after it).
    //
    // DRAWING. Render() draws the pending parts onto the current target the moment the band ends (or right before a label), from inside OnGUI, so
    // every IMGUI layer above still lands on top and nothing lags a frame. It does what Unity's sprite batching does, without a camera render per
    // label split (4.7a: 6 renders a frame, -22 fps): parts in call order, consecutive parts with the same texture, material and material values
    // merged into one mesh, one CommandBuffer.DrawMesh per merged run -- from the values the part gave its SpriteRenderer (corners, uv, colour).
    // --qa-actor-camera instead renders the SpriteRenderers themselves with the pass camera (Unity's own sorting + batching), for A/B.
    // Pending parts are on PendingLayer (only the pass camera renders it); drawn ones move to ShownLayer, which no game camera renders but the
    // scene view shows, so the actors can be looked at in the editor while the game runs. Parts an actor did not draw this frame are switched off.
    //
    // PHASE 4.8: a second instance is the COVER pass -- layer 4 of DrawGame (covers, front effects, boss pattern effects, warnings, hit effects,
    // screen overlays: everything after the actor band and before the HUD). Same parts, same batcher, the atlas pages of the actor pass shared
    // (one set of pages, Time.frameCount for page / sprite bookkeeping). Its "actors" are the layer's sections (ActorKind.Cover + CoverSection).
    [DisallowMultipleComponent]
    public sealed class ActorPass : WorldDrawSink
    {
        public const int PendingLayer = 29;    // only this pass's camera renders it
        public const int ShownLayer = 30;      // drawn this frame: no game camera renders it (the scene view does)
        public const int CameraMask = (1 << PendingLayer) | (1 << ShownLayer); // excluded from WorldCamera and the presentation camera
        const int BatchCap = 2048;             // quads per merged mesh (8192 vertices, 16 bit indices)
        const int MaxProps = 8;
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int[] Indices = BuildIndices();
        static readonly Bounds BigBounds = new Bounds(new Vector3(1000f, -1000f, 0f), new Vector3(40000f, 40000f, 10f));

        static ActorPass active;

        public static ActorPass Active
        {
            get
            {
                return active;
            }
        }

        Camera cam;
        CommandBuffer commands;
        // QA (--qa-actor-camera): draw the pending parts with the pass camera (Camera.Render: Unity renders the SpriteRenderers) instead of the batcher
        static int useCamera = -1;

        static bool UseCamera
        {
            get
            {
                if (useCamera < 0)
                {
                    useCamera = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-actor-camera") >= 0 ? 1 : 0;
                }

                return useCamera == 1;
            }
        }
        // QA (--qa-actor-no-pages): sprites stay on their original textures (A/B of the page copies)
        static int noPages = -1;

        static bool NoPages
        {
            get
            {
                if (noPages < 0)
                {
                    noPages = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-actor-no-pages") >= 0 ? 1 : 0;
                }

                return noPages == 1;
            }
        }
        // QA (--qa-actor-no-views): the batcher draws from the recorded part data alone; the PartView GameObjects (SpriteRenderer, transform,
        //  sorting) are not updated -- FPS A/B of what keeping the GameObjects in step costs. The picture is the same; the scene view is not.
        static int noViews = -1;

        static bool NoViews
        {
            get
            {
                if (noViews < 0)
                {
                    noViews = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-actor-no-views") >= 0 ? 1 : 0;
                }

                return noViews == 1;
            }
        }
        Material alpha, clampedAlpha;
        Vector4[] pageBounds;
        Func<string, GameObject> characterPrefab;
        readonly Dictionary<long, ActorView> actors = new Dictionary<long, ActorView>();
        readonly List<ActorView> actorList = new List<ActorView>();
        readonly List<PartView> pending = new List<PartView>();
        SpritePages pages;
        bool ownsPages = true;
        ActorView world;
        string statTag = "ACTOR_BATCH";

        public SpritePages Pages
        {
            get
            {
                return pages;
            }
        }

        // the scope the next quads go to
        ActorView current;
        PartGroup currentGroup;
        string currentLabel;
        // the previous quad (the 4.7 run count: what 4.7 drew as one MeshRenderer)
        ActorView lastActor;
        PartGroup lastGroup;
        string lastLabel;
        Texture lastTex;
        Material lastMat;
        ActorView lastSeqActor;
        readonly Vector4[] newVals = new Vector4[MaxProps];
        readonly Texture[] newTexs = new Texture[MaxProps];
        readonly Vector4[] lastVals = new Vector4[MaxProps];
        readonly Texture[] lastTexs = new Texture[MaxProps];
        // the merged-mesh scratch and pools (no per-frame allocation)
        readonly Vector3[] pos = new Vector3[BatchCap * 4];
        readonly Vector2[] uvs = new Vector2[BatchCap * 4];
        readonly Color32[] cols = new Color32[BatchCap * 4];
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<MaterialPropertyBlock> blocks = new List<MaterialPropertyBlock>();
        readonly Dictionary<Shader, bool> pageSafe = new Dictionary<Shader, bool>();
        int meshUsed;

        bool recording;
        int frame, sequence, quadCount, renderCount, drawCalls;

        public override int QuadCount
        {
            get
            {
                return quadCount;
            }
        }

        public override int BatchCount
        {
            get
            {
                return drawCalls;
            }
        }

        public override int RenderCount
        {
            get
            {
                return renderCount;
            }
        }

        public int PartsThisFrame
        {
            get
            {
                return sequence;
            }
        }

        public int ActorCount
        {
            get
            {
                return actorList.Count;
            }
        }

        public Camera Camera
        {
            get
            {
                return cam;
            }
        }

        // IMGUI 제거 A단계 (2026-12-08): IMGUI의 GUI.BeginGroup 클리핑 대신. true면 Render가 ScissorRect 안에만 그린다.
        //  ScissorRect: 대상(렌더 텍스처 / 화면) 픽셀, 왼쪽 아래 원점 (CommandBuffer.EnableScissorRect 규칙). 배치 경로에만 적용(QA 카메라 경로 제외).
        public bool UseScissor;
        public Rect ScissorRect;

        static int[] BuildIndices()
        {
            var ix = new int[BatchCap * 6];

            for (int i = 0; i < BatchCap; i++)
            {
                int v = i * 4, k = i * 6;
                ix[k] = v;
                ix[k + 1] = v + 1;
                ix[k + 2] = v + 2;
                ix[k + 3] = v;
                ix[k + 4] = v + 2;
                ix[k + 5] = v + 3; // TL TR BR / TL BR BL
            }

            return ix;
        }

        // alphaShader and the character prefabs come from the caller (AssetManager): the view layer loads no assets itself.
        // Phase 4.8: name / statTag / sharedPages make the cover pass (null sharedPages = this pass makes its own pages).
        public static ActorPass Create(
            Transform parent,
            Shader alphaShader,
            Func<string, GameObject> characterPrefab,
            string name = "Actor pass",
            string statTag = "ACTOR_BATCH",
            ActorPass sharePagesOf = null)
        {
            if (alphaShader == null || !alphaShader.isSupported)
            {
                return null;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var pass = go.AddComponent<ActorPass>();
            pass.characterPrefab = characterPrefab;
            pass.statTag = statTag;
            pass.alpha = new Material(alphaShader) { name = "WorldAlpha (" + name + ")", hideFlags = HideFlags.HideAndDontSave };

            if (sharePagesOf != null)
            {
                pass.pages = sharePagesOf.pages;
                pass.ownsPages = false;
            }
            else if (SpritePages.Supported && !NoPages)
            {
                pass.pages = new SpritePages();
            }

            if (pass.pages != null && pass.pages.Bc7Enabled && !UseCamera && alphaShader.name == "ProjectDawn/WorldAlpha")
            {
                pass.clampedAlpha = new Material(pass.alpha) { hideFlags = HideFlags.HideAndDontSave };
                pass.clampedAlpha.EnableKeyword("DAWN_ATLAS_CLAMP");
                pass.pageBounds = new Vector4[BatchCap * 4];
            }

            var camObject = new GameObject("Pass camera");
            camObject.transform.SetParent(go.transform, false);
            var c = camObject.AddComponent<Camera>();
            c.orthographic = true;
            c.clearFlags = CameraClearFlags.Nothing;
            c.depth = WorldCamera.Depth + 6f;
            c.nearClipPlane = .1f;
            c.farClipPlane = 100f;
            c.allowMSAA = false;
            c.allowHDR = false;
            c.useOcclusionCulling = false;
            c.cullingMask = 1 << PendingLayer;
            c.enabled = false; // rendered by hand (Render), never by Unity's own camera loop
            pass.cam = c;
            return pass;
        }

        void Start()
        {
            if (pages != null && ownsPages)
            {
                SpritePages.Probe();
            }
        } // outside OnGUI (it renders a 4 px texture)

        void SyncCamera(int w, int h)
        {
            cam.orthographicSize = h * .5f;
            cam.transform.position = new Vector3(w * .5f, -h * .5f, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        // ---------------- scopes (called by the raid's drawing code; no-ops while the pass does not record) ----------------
        public struct Scope : IDisposable
        {
            internal ActorPass pass;
            internal ActorView actor;
            internal PartGroup group;
            internal string label;

            public void Dispose()
            {
                if (pass != null)
                {
                    pass.current = actor;
                    pass.currentGroup = group;
                    pass.currentLabel = label;
                }
            }
        }

        Scope Save()
        {
            return new Scope { pass = this, actor = current, group = currentGroup, label = currentLabel };
        }

        void Enter(ActorView actor)
        {
            if (actor.frameUsed != frame)
            {
                actor.BeginFrame(frame);
            }

            current = actor;
            currentGroup = PartGroup.Body;
            currentLabel = null;
        }

        // a non-player actor: kind + slot name it (the boss = Boss 0, the banished-room Nabel = Boss 1, summons / structures by their draw slot)
        public static Scope Actor(ActorKind kind, int slot)
        {
            var p = active;

            if (p == null)
            {
                return default(Scope);
            }

            var s = p.Save();
            p.Enter(p.Get(kind, slot));
            return s;
        }

        // a player: the view comes from the job's prefab; the local player's is a MyCharacterView
        public static Scope Character(int playerId, string jobKey, bool local)
        {
            var p = active;

            if (p == null)
            {
                return default(Scope);
            }

            var s = p.Save();
            p.Enter(p.GetCharacter(playerId, jobKey, local));
            return s;
        }

        public static Scope Group(PartGroup group)
        {
            var p = active;

            if (p == null)
            {
                return default(Scope);
            }

            var s = p.Save();
            p.currentGroup = group;
            return s;
        }

        // the job state the next pictures belong to (JobState group + the name shown on the character's JobVisual)
        public static Scope JobState(string state)
        {
            var p = active;

            if (p == null)
            {
                return default(Scope);
            }

            var s = p.Save();
            p.currentGroup = PartGroup.JobState;
            var ch = p.current as CharacterView;

            if (ch != null && ch.JobVisual != null)
            {
                ch.JobVisual.Show(state);
            }

            return s;
        }

        // the name of the next pictures (an avatar layer's original resource); null = the picture's own name. Restored by the enclosing scope.
        public static void SetLabel(string label)
        {
            var p = active;

            if (p != null)
            {
                p.currentLabel = label;
            }
        }

        // the current actor's foot, a point of the drawing code's GUI space (the current GUI.matrix maps it to the screen)
        public static void Foot(Vector2 guiPoint)
        {
            var p = active;

            if (p == null || p.current == null)
            {
                return;
            }

            var m = GUI.matrix;
            p.current.SetFoot(m.MultiplyPoint3x4(new Vector3(guiPoint.x, guiPoint.y, 0f)), Mathf.Sqrt(m.m00 * m.m00 + m.m10 * m.m10));
        }

        public static CharacterView CurrentCharacter
        {
            get
            {
                var p = active;
                return p != null ? p.current as CharacterView : null;
            }
        }

        public static int Frame
        {
            get
            {
                var p = active;
                return p != null ? p.frame : -1;
            }
        }

        ActorView Get(ActorKind kind, int slot)
        {
            long key = ((long)kind << 32) | (uint)slot;
            ActorView view;

            if (actors.TryGetValue(key, out view) && view != null)
            {
                return view;
            }

            var go = new GameObject(kind == ActorKind.Cover ? CoverSections.Name(slot) : kind + " " + slot);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            view = go.AddComponent<ActorView>();
            view.Init(kind, slot);
            actors[key] = view;
            actorList.Add(view);
            return view;
        }

        CharacterView GetCharacter(int id, string jobKey, bool local)
        {
            long key = ((long)ActorKind.Player << 32) | (uint)id;
            ActorView found;

            if (actors.TryGetValue(key, out found) && found != null)
            {
                var ch = found as CharacterView;

                if (ch != null && ch.Job == jobKey && (ch is MyCharacterView) == local)
                {
                    return ch;
                }

                actorList.Remove(found);
                actors.Remove(key);
                Destroy(found.gameObject); // the player changed job / seat
            }

            GameObject go = null;
            var prefab = characterPrefab != null ? characterPrefab(jobKey) : null;

            if (prefab != null)
            {
                go = Instantiate(prefab, transform, false);
                go.transform.localPosition = Vector3.zero;
            }
            else
            {
                go = new GameObject();
            }

            go.name = "Player " + (id + 1) + " (" + jobKey + ")";
            go.hideFlags = HideFlags.DontSave;

            if (go.transform.parent != transform)
            {
                go.transform.SetParent(transform, false);
            }

            var preview = go.GetComponent<CharacterPreview>();

            if (preview != null)
            {
                DestroyImmediate(preview);
            }

            var plain = go.GetComponent<CharacterView>();

            if (plain != null && (plain is MyCharacterView) != local)
            {
                DestroyImmediate(plain);
                plain = null;
            }

            CharacterView view = plain != null ? plain : local ? go.AddComponent<MyCharacterView>() : go.AddComponent<CharacterView>();
            view.Init(ActorKind.Player, id);
            view.SetPlayer(id, jobKey);
            actors[key] = view;
            actorList.Add(view);
            return view;
        }

        // ---------------- recording ----------------
        public override void BeginRecording()
        {
            recording = true;
            frame++;
            sequence = 0;
            quadCount = 0;
            renderCount = 0;
            drawCalls = 0;
            meshUsed = 0;
            current = null;
            currentGroup = PartGroup.Body;
            currentLabel = null;
            lastActor = null;
            lastSeqActor = null;
            lastTex = null;
            lastMat = null;
            pending.Clear();
            active = this;

            if (pages != null)
            {
                pages.BeginFrame(Time.frameCount); // Phase 4.8: the pages may be shared by two passes: one frame clock for both
            }

            SampleFrameCounters();
            SyncCamera(Screen.width, Screen.height);
        }

        // materials whose shader samples _MainTex at the vertex uv only (no atlas-relative values such as _Uv / _TexSize / mask rects): their
        // sprites may move onto a shared page. The others keep their original texture (and their own material values).
        bool PageSafe(Material mat)
        {
            if (mat == null)
            {
                return true;
            }

            var shader = mat.shader;
            bool safe;

            if (pageSafe.TryGetValue(shader, out safe))
            {
                return safe;
            }

            switch (shader.name)
            {
                case "ProjectDawn/WorldAlpha":
                case "ProjectDawn/AlphaAdditive":
                case "ProjectDawn/Premultiplied":
                case "ProjectDawn/AnimaSourceColorize":
                    safe = true;
                    break;
                default:
                    safe = false;
                    break;
            }

            pageSafe[shader] = safe;
            return safe;
        }

        public override void AddQuad(Texture tex, in Rect rect, in Rect uv, Color color, Material mat, int snapMode)
        {
            if (!recording || tex == null || color.a <= 0f)
            {
                return;
            }

            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            float tlx, tly, trx, try_, brx, bry, blx, bly;

            if (!QuadGeometry.Corners(
                GUI.matrix,
                rect,
                snapMode,
                Screen.width,
                Screen.height,
                out tlx,
                out tly,
                out trx,
                out try_,
                out brx,
                out bry,
                out blx,
                out bly))
            {
                return; // fully off screen
            }

            var actor = current;

            if (actor == null)
            {
                if (world == null)
                {
                    world = Get(ActorKind.World, 0);
                }

                if (world.frameUsed != frame)
                {
                    world.BeginFrame(frame);
                }

                actor = world;
            }

            var group = current == null ? PartGroup.Body : currentGroup;

            MaterialProps.Info[] props = null;
            int propCount = 0;

            if (mat != null)
            {
                props = MaterialProps.Of(mat);
                propCount = props.Length;
                MaterialProps.Read(mat, props, newVals, newTexs);
            }

            // what 4.7 would have drawn as one MeshRenderer (a run of the same scope / picture / material values): the "before" draw-call count
            bool sameRun = lastActor != null && ReferenceEquals(actor, lastActor) && group == lastGroup && ReferenceEquals(
                currentLabel,
                lastLabel)
                && ReferenceEquals(tex, lastTex) && ReferenceEquals(mat, lastMat);

            for (int i = 0; i < propCount && sameRun; i++)
            {
                if (newVals[i] != lastVals[i] || !ReferenceEquals(newTexs[i], lastTexs[i]))
                {
                    sameRun = false;
                }
            }

            if (!sameRun)
            {
                statRuns++;
                lastActor = actor;
                lastGroup = group;
                lastLabel = currentLabel;
                lastTex = tex;
                lastMat = mat;

                for (int i = 0; i < propCount; i++)
                {
                    lastVals[i] = newVals[i];
                    lastTexs[i] = newTexs[i];
                }
            }

            // call-order runs per actor (the SortingGroup holds only when the actor's parts are one run of the order)
            if (actor.firstSequence < 0)
            {
                actor.firstSequence = sequence;
            }
            else if (!ReferenceEquals(lastSeqActor, actor) && actor.contiguous)
            {
                actor.contiguous = false;
                statNoncontig++;
            }

            actor.lastSequence = sequence;
            lastSeqActor = actor;

            var part = actor.NextPart(group, PendingLayer);
            // corners TL TR BR BL (world: screen px, y up) and the uv the IMGUI call had at each
            Vector3 p0 = new Vector3(tlx, -tly, 0f),
                p1 = new Vector3(
                trx,
                -try_,
                0f),
                p2 = new Vector3(brx, -bry, 0f),
                p3 = new Vector3(blx, -bly, 0f);
            float ux0 = uv.x, ux1 = uv.x + uv.width, vy0 = uv.y, vy1 = uv.y + uv.height;
            Vector2 q0 = new Vector2(ux0, vy1), q1 = new Vector2(ux1, vy1), q2 = new Vector2(ux1, vy0), q3 = new Vector2(ux0, vy0);

            // a flipped uv rect: relabel the corners so corner 0 shows the sprite's top-left texel (same quad, same pixels)
            if (uv.width < 0f)
            {
                Swap(ref p0, ref p1);
                Swap(ref p3, ref p2);
                Swap(ref q0, ref q1);
                Swap(ref q3, ref q2);
            }

            if (uv.height < 0f)
            {
                Swap(ref p0, ref p3);
                Swap(ref p1, ref p2);
                Swap(ref q0, ref q3);
                Swap(ref q1, ref q2);
            }

            float uMin = Mathf.Min(ux0, ux1), vMin = Mathf.Min(vy0, vy1), uW = Mathf.Abs(uv.width), vH = Mathf.Abs(uv.height);

            part.s0 = q0;
            part.s1 = q1;
            part.s2 = q2;
            part.s3 = q3;
            Texture drawTex = tex;
            Texture2D spriteTex = null;
            bool onPage = false, clamped = false;
            float sx = 0f, sy = 0f, sw = 0f, sh = 0f;
            var t2 = tex as Texture2D;

            if (t2 == null)
            {
                statNotTex2D++;
            }
            else if (!(uMin >= -1e-4f && vMin >= -1e-4f && uMin + uW <= 1.0001f && vMin + vH <= 1.0001f && uW > 0f && vH > 0f))
            {
                statUvRange++;
            }
            else if (!PageSafe(mat))
            {
                statMatUnsafe++;
            }

            if (t2 != null && uMin >= -1e-4f && vMin >= -1e-4f && uMin + uW <= 1.0001f && vMin + vH <= 1.0001f && uW > 0f && vH > 0f)
            {
                int w = t2.width, h = t2.height;
                spriteTex = t2;
                sx = uMin * w;
                sy = vMin * h;
                sw = uW * w;
                sh = vH * h;
                Texture2D page = null;
                int ox = 0, oy = 0;
                long tm = System.Diagnostics.Stopwatch.GetTimestamp();
                bool clampInShader = mat == null && clampedAlpha != null && t2.format == TextureFormat.BC7
                    && t2.wrapModeU == TextureWrapMode.Clamp && t2.wrapModeV == TextureWrapMode.Clamp;
                bool mapped = pages != null && PageSafe(mat)
                    && pages.TryMap(t2, sx, sy, sw, sh, clampInShader, out page, out ox, out oy);
                tMap += System.Diagnostics.Stopwatch.GetTimestamp() - tm;

                if (mapped)
                {
                    drawTex = page;
                    onPage = true;
                    float k = 1f / SpritePages.PageWidth, kv = 1f / SpritePages.PageHeight;
                    // PROJECT RULE: duplicate the original Clamp sampler at texel centres. Keep
                    // SpriteRenderer / camera QA on the original because it has no bounds stream.
                    clamped = clampInShader;
                    if (clamped)
                    {
                        part.pageBounds = new Vector4((ox + .5f) * k, (oy + .5f) * kv,
                            (ox + w - .5f) * k, (oy + h - .5f) * kv);
                    }
                    else
                    {
                        spriteTex = page;
                        sx += ox;
                        sy += oy;
                    }
                    q0 = new Vector2((ox + q0.x * w) * k, (oy + q0.y * h) * kv);
                    q1 = new Vector2((ox + q1.x * w) * k, (oy + q1.y * h) * kv);
                    q2 = new Vector2((ox + q2.x * w) * k, (oy + q2.y * h) * kv);
                    q3 = new Vector2((ox + q3.x * w) * k, (oy + q3.y * h) * kv);
                }
            }

            part.c0 = p0;
            part.c1 = p1;
            part.c2 = p2;
            part.c3 = p3;
            part.u0 = q0;
            part.u1 = q1;
            part.u2 = q2;
            part.u3 = q3;
            part.col = color;
            part.drawTexture = drawTex;
            part.drawMaterial = clamped ? clampedAlpha : mat;
            part.sourceTexture = tex;
            part.sourceUv = uv;
            part.props = props;
            part.propCount = propCount;

            if (propCount > 0)
            {
                if (part.vals == null)
                {
                    part.vals = new Vector4[MaxProps];
                    part.texs = new Texture[MaxProps];
                }

                for (int i = 0; i < propCount; i++)
                {
                    part.vals[i] = newVals[i];
                    part.texs[i] = newTexs[i];
                }
            }

            int order = sequence < 32767 ? sequence : 32767;
            long ts = System.Diagnostics.Stopwatch.GetTimestamp();

            if (!NoViews)
            {
                part.Show(spriteTex, sx, sy, sw, sh, clamped ? tex : drawTex, mat != null ? mat : alpha, order, PendingLayer, Time.frameCount);
            }

            tShow += System.Diagnostics.Stopwatch.GetTimestamp() - ts;
            part.frameUsed = frame;
            part.Describe(tex, currentLabel, mat, order, color, onPage);

            if (onPage)
            {
                statPaged++;
            }

            if (part.mode == 1)
            {
                statSkew++;
            }
            else if (part.mode == 2)
            {
                statMesh++;
            }

            pending.Add(part);
            sequence++;
            quadCount++;
            tAdd += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }

        static void Swap<T>(ref T a, ref T b)
        {
            var t = a;
            a = b;
            b = t;
        }

        // ---------------- drawing ----------------
        static bool SameBatch(PartView a, PartView b)
        {
            if (!ReferenceEquals(a.drawTexture, b.drawTexture)
                || !ReferenceEquals(a.drawMaterial, b.drawMaterial)
                || a.propCount != b.propCount)
            {
                return false;
            }

            for (int i = 0; i < a.propCount; i++)
            {
                if (a.vals[i] != b.vals[i] || !ReferenceEquals(a.texs[i], b.texs[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override void Render(RenderTexture target)
        {
            if (pending.Count == 0)
            {
                return;
            }

            if (UseCamera)
            {
                RenderCamera(target);
                return;
            }

            long tr = System.Diagnostics.Stopwatch.GetTimestamp();
            int w = target != null ? target.width : Screen.width, h = target != null ? target.height : Screen.height;

            if (commands == null)
            {
                commands = new CommandBuffer { name = "Actor pass" };
            }

            commands.Clear();
            commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, w, -h, 0f, -100f, 100f));

            if (UseScissor)
            {
                commands.EnableScissorRect(ScissorRect);
            }
            var toWorld = transform.localToWorldMatrix;
            int start = 0;

            for (int i = 1; i <= pending.Count; i++)
            {
                if (i < pending.Count && i - start < BatchCap && SameBatch(pending[start], pending[i]))
                {
                    continue;
                }

                if (i < pending.Count)
                {
                    var a = pending[start];
                    var b = pending[i];

                    if (!ReferenceEquals(a.drawTexture, b.drawTexture))
                    {
                        statBreakTex++;
                    }
                    else if (!ReferenceEquals(a.drawMaterial, b.drawMaterial))
                    {
                        statBreakMat++;
                    }
                    else
                    {
                        statBreakProps++;
                    }
                }

                Flush(start, i, toWorld);
                start = i;
            }

            if (UseScissor)
            {
                commands.DisableScissorRect();
            }

            if (frame % 120 == 0 && !NoViews)
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    float e = pending[i].RendererCornerError();

                    if (e > statCornerErr)
                    {
                        statCornerErr = e;
                    }
                }
            }

            var previous = RenderTexture.active;

            if (target != null)
            {
                RenderTexture.active = target;
            }

            GL.PushMatrix(); // IMGUI keeps drawing after this (labels, upper layers): its matrices come back as they were
            Graphics.ExecuteCommandBuffer(commands);
            GL.PopMatrix();

            if (target != null)
            {
                RenderTexture.active = previous;
            }

            renderCount++;
            tRender += System.Diagnostics.Stopwatch.GetTimestamp() - tr;
        }

        // one merged mesh for pending[start, end): the parts' corners / uv / colours, one draw
        void Flush(int start, int end, in Matrix4x4 toWorld)
        {
            int n = end - start;
            bool useBounds = pageBounds != null && ReferenceEquals(pending[start].drawMaterial, clampedAlpha);

            for (int k = 0; k < n; k++)
            {
                var p = pending[start + k];
                int v = k * 4;
                pos[v] = p.c0;
                pos[v + 1] = p.c1;
                pos[v + 2] = p.c2;
                pos[v + 3] = p.c3;
                uvs[v] = p.u0;
                uvs[v + 1] = p.u1;
                uvs[v + 2] = p.u2;
                uvs[v + 3] = p.u3;
                if (useBounds)
                {
                    pageBounds[v] = pageBounds[v + 1] = pageBounds[v + 2] = pageBounds[v + 3] = p.pageBounds;
                }
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = p.col;
            }

            while (meshes.Count <= meshUsed)
            {
                var m = new Mesh { name = "Actor pass batch" };
                m.MarkDynamic();
                m.hideFlags = HideFlags.HideAndDontSave;
                meshes.Add(m);
                blocks.Add(new MaterialPropertyBlock());
            }

            var mesh = meshes[meshUsed];
            var block = blocks[meshUsed];
            meshUsed++;
            mesh.Clear();
            mesh.SetVertices(pos, 0, n * 4);
            mesh.SetUVs(0, uvs, 0, n * 4);
            if (useBounds) mesh.SetUVs(1, pageBounds, 0, n * 4);
            mesh.SetColors(cols, 0, n * 4);
            mesh.SetTriangles(Indices, 0, n * 6, 0, false);
            mesh.bounds = BigBounds;
            var first = pending[start];
            block.Clear();
            block.SetTexture(MainTex, first.drawTexture);

            if (first.propCount > 0)
            {
                MaterialProps.Apply(block, first.props, first.vals, first.texs);
            }

            commands.DrawMesh(mesh, toWorld, first.drawMaterial != null ? first.drawMaterial : alpha, 0, 0, block);
            drawCalls++;
        }

        // the SpriteRenderers themselves, rendered by Unity (pass camera: SortingGroup per actor + sortingOrder, Unity's batching). QA / A-B.
        public void RenderCamera(RenderTexture target)
        {
            if (pending.Count == 0)
            {
                return;
            }

            for (int i = 0; i < actorList.Count; i++)
            {
                if (actorList[i] != null)
                {
                    actorList[i].ApplySorting(frame);
                }
            }

            SyncCamera(target != null ? target.width : Screen.width, target != null ? target.height : Screen.height);
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = null;
            renderCount++;
        }

        public override void Reset()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                pending[i].SetLayer(ShownLayer);
            }

            pending.Clear();
        }

        public override void EndRecording()
        {
            recording = false;

            if (active == this)
            {
                active = null;
            }

            current = null;
            long te = System.Diagnostics.Stopwatch.GetTimestamp();

            for (int i = 0; i < actorList.Count; i++)
            {
                if (actorList[i] != null)
                {
                    if (!NoViews)
                    {
                        actorList[i].ApplySorting(frame);
                    }

                    actorList[i].HideUnused(frame);
                }
            }

            SpriteCache.Sweep(Time.frameCount);
            tEnd += System.Diagnostics.Stopwatch.GetTimestamp() - te;
            statFrames++;
            statParts += sequence;
            statDrawCalls += drawCalls;
            statRenders += renderCount;
            LogStats();
        }

        // ---------------- [ACTOR_BATCH]: what the pass drew, every 5 s (per-frame averages) ----------------
        long statNotTex2D, statUvRange, statMatUnsafe;
        long statParts,
            statRuns,
            statDrawCalls,
            statRenders,
            statPaged,
            statSkew,
            statMesh,
            statNoncontig,
            statBreakTex,
            statBreakMat,
            statBreakProps;
        int statFrames;
        float statCornerErr, statSince = -1f;
        long tAdd, tMap, tShow, tRender, tEnd; // Stopwatch ticks: AddQuad total (page map + PartView.Show inside it), Render (batch + execute), EndRecording
        ProfilerRecorder recDraw, recBatches, recSetPass;
        bool recStarted;
        long frameDraw, frameBatches, frameSetPass;
        int frameSamples;

        void SampleFrameCounters()
        {
            if (!recStarted)
            {
                recStarted = true;
                recDraw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                recBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                recSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                return;
            }

            frameDraw += recDraw.Valid ? recDraw.LastValue : 0;
            frameBatches += recBatches.Valid ? recBatches.LastValue : 0;
            frameSetPass += recSetPass.Valid ? recSetPass.LastValue : 0;
            frameSamples++;
        }

        static double Ms(long ticks, float frames)
        {
            return ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / frames;
        }

        void LogStats()
        {
            float now = Time.unscaledTime;

            if (statSince < 0f)
            {
                statSince = now;
                return;
            }

            if (now - statSince < 5f || statFrames == 0)
            {
                return;
            }

            float f = statFrames, s = Mathf.Max(1, frameSamples);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log("[" + statTag + "] mode=" + (UseCamera ? "camera" : "batch") + (pages == null
                ? " pages=off"
                : "") + " frames=" + statFrames
                + " parts=" + (statParts / f).ToString(
                    "F1",
                    ci) + " runs47=" + (statRuns / f).ToString("F1", ci) + " drawCalls=" + (statDrawCalls / f).ToString("F1", ci)
                + " renders=" + (statRenders / f).ToString("F2", ci) + " paged=" + (statParts > 0
                    ? 100.0 * statPaged / statParts
                    : 0).ToString("F0", ci) + "%"
                + " skew=" + (statSkew / f).ToString(
                    "F2",
                    ci) + " mesh=" + (statMesh / f).ToString("F2", ci) + " noncontig=" + (statNoncontig / f).ToString("F2", ci)
                + " breaks tex/mat/props=" + (statBreakTex / f).ToString(
                    "F1",
                    ci) + "/" + (statBreakMat / f).ToString("F1", ci) + "/" + (statBreakProps / f).ToString("F1", ci)
                + " notPaged: notTex2D=" + (statNotTex2D / f).ToString(
                    "F1",
                    ci) + " uvRange=" + (statUvRange / f).ToString("F1", ci) + " material=" + (statMatUnsafe / f).ToString("F1", ci)
                + " refusedTex=" + (pages != null
                    ? pages.RefusedCount + " (" + string.Join(
                        ",",
                        pages.RefusedNotes) + ", sizeMpx=" + (pages.RefusedSizePx / 1e6).ToString("F1", ci) + ")"
                    : "-")
                + " atlasPages=" + (pages != null
                    ? pages.PageCount + " placedMpx=" + (pages.PlacedPixels / 1e6).ToString("F1", ci)
                    : "0") + " copies=" + (pages != null ? pages.Copies : 0) + " evictions=" + (pages != null ? pages.Evictions : 0)
                + " bc7Batch=" + (pages != null && pages.Bc7Enabled) + " bc7Copies=" + (pages?.Bc7Copies ?? 0)
                + " bc7EdgeSkips=" + (pages?.Bc7EdgeSkips ?? 0)
                + " sprites=" + SpriteCache.Count + " spritesMade=" + SpriteCache.Created + " cornerErr=" + statCornerErr.ToString("F4", ci)
                + " ms/frame: add=" + Ms(tAdd, f).ToString("F3", ci) + " map=" + Ms(tMap, f).ToString("F3", ci) + " show=" + Ms(tShow, f)
                    .ToString("F3", ci)
                + " render=" + Ms(tRender, f).ToString("F3", ci) + " end=" + Ms(tEnd, f).ToString("F3", ci) + (NoViews ? " views=off" : "")
                + " frame: drawCalls=" + (frameDraw / s).ToString(
                    "F1",
                    ci) + " batches=" + (frameBatches / s).ToString("F1", ci) + " setPass=" + (frameSetPass / s).ToString("F1", ci));
            statSince = now;
            statFrames = 0;
            statParts = statRuns = statDrawCalls = statRenders = statPaged = statSkew = statMesh = statNoncontig = statBreakTex = statBreakMat = statBreakProps = 0;
            statNotTex2D = statUvRange = statMatUnsafe = 0;
            tAdd = tMap = tShow = tRender = tEnd = 0;
            statCornerErr = 0f;
            frameDraw = frameBatches = frameSetPass = 0;
            frameSamples = 0;
        }

        // QA: the actor views (snapshot / compare)
        public CharacterView FindCharacter(int playerId)
        {
            ActorView found;
            return actors.TryGetValue(((long)ActorKind.Player << 32) | (uint)playerId, out found) ? found as CharacterView : null;
        }

        public int CurrentFrame
        {
            get
            {
                return frame;
            }
        }

        // QA (--qa-actor-compare): every actor's parts of this frame -- picture, shader, order, layer, page, first corner (allocates; QA only)
        public string DescribeFrame()
        {
            var sb = new System.Text.StringBuilder();
            var parts = new List<PartView>();

            for (int i = 0; i < actorList.Count; i++)
            {
                var a = actorList[i];

                if (a == null || a.frameUsed != frame)
                {
                    continue;
                }

                parts.Clear();
                a.CollectDrawn(parts);
                sb.Append(" | ").Append(a.name).Append(" foot=").Append(a.Foot.x.ToString("F0")).Append(',').Append(a.Foot.y.ToString("F0"))
                  .Append(a.SortingGroup != null
                      ? (a.SortingGroup.enabled ? " sg" + a.SortingGroup.sortingOrder : " sg-off")
                      : "").Append(':');

                for (int k = 0; k < parts.Count; k++)
                {
                    var pv = parts[k];
                    var r = pv.ActiveRenderer;
                    sb.Append(' ').Append(ActorView.GroupOf(pv)).Append('/').Append(pv.Picture).Append('[').Append(pv.MaterialName)
                      .Append(pv.mode == 0 ? " sprite" : pv.mode == 1 ? " skew" : " mesh").Append(pv.OnPage
                          ? " " + pv.drawTexture.name.Replace("Actor atlas page ", "page")
                          : "")
                      .Append(" o").Append(pv.SortingOrder).Append(" L").Append(r != null
                          ? r.gameObject.layer
                          : -1).Append(r != null && r.enabled
                          ? ""
                          : " off")
                      .Append(" @").Append(pv.c0.x.ToString("F0")).Append(',').Append((-pv.c0.y).ToString("F0")).Append(']');
                }
            }

            return sb.ToString();
        }

        void OnDestroy()
        {
            if (active == this)
            {
                active = null;
            }

            if (clampedAlpha != null) Destroy(clampedAlpha);
            if (alpha != null)
            {
                Destroy(alpha);
            }

            if (commands != null)
            {
                commands.Release();
            }

            for (int i = 0; i < meshes.Count; i++)
            {
                if (meshes[i] != null)
                {
                    Destroy(meshes[i]);
                }
            }

            meshes.Clear();

            if (pages != null && ownsPages)
            {
                pages.Dispose();
            }

            if (recStarted)
            {
                recDraw.Dispose();
                recBatches.Dispose();
                recSetPass.Dispose();
            }
        }
    }
}
