using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.6: a reusable "world pass" -- the GameObject side of a band of the raid's draw order (DrawGame). While the pass records
    // (WorldDraw.Begin ... End), the low-level draw funnels (WorldDraw.DrawTexture / DrawTextureWithTexCoords / the Graphics.DrawTexture-with-material form)
    // do not paint with IMGUI: each call becomes one quad of a pooled batch (a MeshRenderer on a pooled GameObject) that carries the full current GUI.matrix
    // (rotation, flips, scale), the colour and the material. Consecutive quads with the same picture / material / material values share a batch, so a band
    // costs a handful of draw calls, and the batches get increasing sorting orders in call order, so the order inside the band is exactly the call order.
    //
    // WHEN IT SHOWS. DrawGame runs inside OnGUI, which Unity runs AFTER all cameras. A GameObject a band places in OnGUI would be drawn a frame later than the
    // IMGUI that is drawn above it (actors, HUD), which on a shaking or fast-moving camera shows as a one-frame slip of the ground against the actors
    // (the screen shake changes by many pixels from frame to frame). So the band is rendered the moment it ends: Render() draws the pass camera (an
    // orthographic camera of the same world as WorldCamera, clear flags Nothing) straight onto the back buffer, right where the IMGUI of the band used to be.
    // Everything IMGUI drew before stays under it, everything IMGUI draws afterwards lands on top. Nothing is drawn by this pass's camera at any other time.
    // The 4.7 / 4.8 passes (actors, covers) will be the same class with another sorting base.
    [DisallowMultipleComponent]
    public sealed class WorldDrawPass : WorldDrawSink
    {
        public const int Layer = 31;           // only this pass's batches live on it; WorldCamera does not render it
        const int QuadCap = 2048;              // quads per batch mesh (8192 vertices, 16 bit indices)
        const int MaxProps = 8;
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int[] Indices = BuildIndices();
        static readonly Bounds BigBounds = new Bounds(new Vector3(1000f, -1000f, 0f), new Vector3(40000f, 40000f, 10f));

        sealed class Batch
        {
            public GameObject go;
            public Mesh mesh;
            public MeshRenderer renderer;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        }

        readonly List<Batch> batches = new List<Batch>();
        readonly Vector3[] pos = new Vector3[QuadCap * 4];
        readonly Vector2[] uvs = new Vector2[QuadCap * 4];
        readonly Color32[] cols = new Color32[QuadCap * 4];
        // the open batch
        int quads;
        Texture curTex;
        Material curMat;
        MaterialProps.Info[] curProps;
        readonly Vector4[] curVals = new Vector4[MaxProps];
        readonly Texture[] curTexs = new Texture[MaxProps];
        readonly Vector4[] newVals = new Vector4[MaxProps];
        readonly Texture[] newTexs = new Texture[MaxProps];
        int used;
        Camera cam;
        Material alpha;
        int sortingBase;
        bool recording;

        int quadCount, renderCount;

        public override int BatchCount
        {
            get
            {
                return used;
            }
        }

        public override int QuadCount
        {
            get
            {
                return quadCount;
            }
        }     // quads recorded since Begin
        public override int RenderCount
        {
            get
            {
                return renderCount;
            }
        } // Render() calls since Begin
        public bool Recording
        {
            get
            {
                return recording;
            }
        }

        public Camera Camera
        {
            get
            {
                return cam;
            }
        }

        static int[] BuildIndices()
        {
            var ix = new int[QuadCap * 6];

            for (int i = 0; i < QuadCap; i++)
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

        // The plain alpha shader comes from the caller (AssetManager) so the view layer does not load assets itself.
        public static WorldDrawPass Create(Transform parent, string name, Shader alphaShader, int sortingBase)
        {
            if (alphaShader == null || !alphaShader.isSupported)
            {
                return null;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var pass = go.AddComponent<WorldDrawPass>();
            pass.sortingBase = sortingBase;
            pass.alpha = new Material(alphaShader) { name = "WorldAlpha (" + name + ")", hideFlags = HideFlags.HideAndDontSave };
            var camObject = new GameObject("Pass camera");
            camObject.transform.SetParent(go.transform, false);
            var c = camObject.AddComponent<Camera>();
            c.orthographic = true;
            c.clearFlags = CameraClearFlags.Nothing;
            c.depth = WorldCamera.Depth + 5f;
            c.nearClipPlane = .1f;
            c.farClipPlane = 100f;
            c.allowMSAA = false;
            c.allowHDR = false;
            c.useOcclusionCulling = false;
            c.cullingMask = 1 << Layer;
            c.enabled = false; // rendered by hand (Render), never by Unity's own camera loop
            pass.cam = c;
            return pass;
        }

        void SyncCamera(int w, int h)
        {
            cam.orthographicSize = h * .5f;
            cam.transform.position = new Vector3(w * .5f, -h * .5f, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        // ---------------- recording ----------------
        public override void BeginRecording()
        {
            recording = true;
            quads = 0;
            used = 0;
            curTex = null;
            curMat = null;
            curProps = null;
            quadCount = 0;
            renderCount = 0;
            SyncCamera(Screen.width, Screen.height);
        }

        // One textured quad. rect is in the space GUI.matrix maps to screen px (y down). snapMode places the corners of an axis-aligned quad on
        // whole screen pixels the way the IMGUI draw does (measured by the A/B probe, RaidDemoApp.GroundPass.cs): 0 none, 1 round every corner,
        // 2 floor the near corner and ceil the far one, 3 round the origin and the size.
        public override void AddQuad(Texture tex, in Rect rect, in Rect uv, Color color, Material mat, int snapMode)
        {
            if (!recording || tex == null || color.a <= 0f)
            {
                return;
            }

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

            // batch decision: same picture, same material and the same material values continue the open batch
            MaterialProps.Info[] props = null;
            int propCount = 0;
            bool same = quads > 0 && ReferenceEquals(tex, curTex) && ReferenceEquals(mat, curMat) && quads < QuadCap;

            if (mat != null)
            {
                props = MaterialProps.Of(mat);
                propCount = props.Length;
                MaterialProps.Read(mat, props, newVals, newTexs);

                if (same)
                {
                    for (int i = 0; i < propCount && same; i++)
                    {
                        if (newVals[i] != curVals[i] || !ReferenceEquals(newTexs[i], curTexs[i]))
                        {
                            same = false;
                        }
                    }
                }
            }

            if (!same)
            {
                FinishBatch();
                curTex = tex;
                curMat = mat;
                curProps = props;

                for (int i = 0; i < propCount; i++)
                {
                    curVals[i] = newVals[i];
                    curTexs[i] = newTexs[i];
                }
            }

            int v = quads * 4;
            pos[v] = new Vector3(tlx, -tly, 0f);
            pos[v + 1] = new Vector3(trx, -try_, 0f);
            pos[v + 2] = new Vector3(brx, -bry, 0f);
            pos[v + 3] = new Vector3(blx, -bly, 0f);
            float v1 = uv.y + uv.height, u1 = uv.x + uv.width;
            uvs[v] = new Vector2(uv.x, v1);
            uvs[v + 1] = new Vector2(u1, v1);
            uvs[v + 2] = new Vector2(u1, uv.y);
            uvs[v + 3] = new Vector2(uv.x, uv.y);
            Color32 c32 = color;
            cols[v] = c32;
            cols[v + 1] = c32;
            cols[v + 2] = c32;
            cols[v + 3] = c32;
            quads++;
            quadCount++;
        }

        void FinishBatch()
        {
            if (quads == 0)
            {
                return;
            }

            var batch = GetBatch(used);
            int vc = quads * 4;
            var mesh = batch.mesh;
            mesh.Clear();
            mesh.SetVertices(pos, 0, vc);
            mesh.SetUVs(0, uvs, 0, vc);
            mesh.SetColors(cols, 0, vc);
            mesh.SetTriangles(Indices, 0, quads * 6, 0, false);
            mesh.bounds = BigBounds;
            batch.renderer.sharedMaterial = curMat != null ? curMat : alpha;
            var block = batch.block;
            block.Clear();
            block.SetTexture(MainTex, curTex);

            if (curMat != null)
            {
                MaterialProps.Apply(block, curProps, curVals, curTexs);
            }

            batch.renderer.SetPropertyBlock(block);
            batch.renderer.sortingOrder = sortingBase + used;
            used++;
            quads = 0;
            curTex = null;
            curMat = null;
            curProps = null;
        }

        Batch GetBatch(int index)
        {
            while (batches.Count <= index)
            {
                var go = new GameObject("Batch " + batches.Count, typeof(MeshFilter), typeof(MeshRenderer));
                go.hideFlags = HideFlags.DontSave;
                go.layer = Layer;
                go.transform.SetParent(transform, false);
                var mesh = new Mesh { name = "WorldPass batch" };
                mesh.MarkDynamic();
                mesh.hideFlags = HideFlags.HideAndDontSave;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                r.allowOcclusionWhenDynamic = false;
                r.enabled = false;
                batches.Add(new Batch { go = go, mesh = mesh, renderer = r });
            }

            return batches[index];
        }

        // ---------------- drawing ----------------
        // Draws the batches recorded so far with the pass camera into target (null = the screen / back buffer). Keeps them for another Render.
        public override void Render(RenderTexture target)
        {
            FinishBatch();

            if (used == 0)
            {
                return;
            }

            SyncCamera(target != null ? target.width : Screen.width, target != null ? target.height : Screen.height);

            for (int i = 0; i < used; i++)
            {
                batches[i].renderer.enabled = true;
            }

            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = null;

            for (int i = 0; i < used; i++)
            {
                batches[i].renderer.enabled = false;
            }

            renderCount++;
        }

        // Forget the recorded batches (their objects stay pooled for the next band).
        public override void Reset()
        {
            quads = 0;
            used = 0;
            curTex = null;
            curMat = null;
            curProps = null;
        }

        public override void EndRecording()
        {
            recording = false;
        }

        void OnDestroy()
        {
            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].mesh != null)
                {
                    Destroy(batches[i].mesh);
                }
            }

            batches.Clear();

            if (alpha != null)
            {
                Destroy(alpha);
            }
        }
    }

    // The values of a material that change from draw to draw (the IMGUI path set them on the material right before each Graphics.DrawTexture). The
    // pass reads them at the call and keeps them per batch as a MaterialPropertyBlock. The lists name the shaders of the raid; an unknown shader
    // falls back to its declared properties (and says so once).
    static class MaterialProps
    {
        public enum Kind : byte
        {
            Float, Vector, Texture
        }

        public struct Info
        {
            public int id;
            public Kind kind;
        }
        static readonly Dictionary<Shader, Info[]> cache = new Dictionary<Shader, Info[]>();
        static readonly Info[] None = new Info[0];
        static readonly HashSet<string> warned = new HashSet<string>();

        static Info F(string n)
        {
            return new Info { id = Shader.PropertyToID(n), kind = Kind.Float };
        }

        static Info V(string n)
        {
            return new Info { id = Shader.PropertyToID(n), kind = Kind.Vector };
        }

        static Info T(string n)
        {
            return new Info { id = Shader.PropertyToID(n), kind = Kind.Texture };
        }

        public static Info[] Of(Material m)
        {
            var shader = m.shader;
            Info[] list;

            if (cache.TryGetValue(shader, out list))
            {
                return list;
            }

            switch (shader.name)
            {
                case "ProjectDawn/AlphaAdditive":
                case "ProjectDawn/Premultiplied":
                    list = None;
                    break;
                case "ProjectDawn/AnimaSourceColorize":
                    list = new[] { V("_Hsl"), V("_Mono"), F("_Additive") };
                    break; // _Mono is a plain uniform of the shader
                case "ProjectDawn/EldirMaskedPremultiplied":
                    list = new[] { T("_MaskTex"), V("_UvRect"), V("_MaskST") };
                    break;
                case "ProjectDawn/NabelMaskOutPremultiplied":
                    list = new[] { T("_MaskTex"), V("_UvRect"), V("_MaskST"), V("_MaskBounds") };
                    break;
                case "ProjectDawn/PhaseDescent":
                    list = new[] { V("_Motion"), V("_Top"), V("_Middle"), V("_End") };
                    break;
                case "ProjectDawn/SimpleWarningArc":
                    list = new[] { V("_UvRect"), V("_QuadRect"), V("_Center"), V("_Radii"), V("_Arc"), V("_Clip"), F("_Additive") }; // refvideo: + _Clip (MAP EDGE CLIPPING)
                    break;
                case "ProjectDawn/BerserkerDenseCover":
                    list = new[] { F("_SourceMode") };
                    break;
                case "ProjectDawn/HslColourize":
                    list = new[] { V("_Hsl"), V("_Haze"), V("_Geo"), V("_Uv"), V("_TexSize") };
                    break;
                default:
                    var found = new List<Info>();
                    int n = shader.GetPropertyCount();
                    for (int i = 0; i < n && found.Count < MaxPropsOf; i++)
                    {
                        string name = shader.GetPropertyName(i);

                        if (name == "_MainTex")
                        {
                            continue;
                        }

                        var type = shader.GetPropertyType(i);
                        var kind = type == UnityEngine.Rendering.ShaderPropertyType.Texture ? Kind.Texture
                            : type == UnityEngine.Rendering.ShaderPropertyType.Vector
                                || type == UnityEngine.Rendering.ShaderPropertyType.Color
                                ? Kind.Vector
                                : Kind.Float;
                        found.Add(new Info { id = shader.GetPropertyNameId(i), kind = kind });
                    }
                    list = found.ToArray();
                    if (warned.Add(shader.name))
                    {
                        Debug.LogWarning("[WORLDPASS] material values of shader '" + shader.name + "' read from its declared properties only");
                    }

                    break;
            }

            cache[shader] = list;
            return list;
        }
        const int MaxPropsOf = 8;

        public static void Read(Material m, Info[] props, Vector4[] vals, Texture[] texs)
        {
            for (int i = 0; i < props.Length; i++)
            {
                switch (props[i].kind)
                {
                    case Kind.Float:
                        vals[i] = new Vector4(m.GetFloat(props[i].id), 0, 0, 0);
                        texs[i] = null;
                        break;
                    case Kind.Vector:
                        vals[i] = m.GetVector(props[i].id);
                        texs[i] = null;
                        break;
                    default:
                        vals[i] = Vector4.zero;
                        texs[i] = m.GetTexture(props[i].id);
                        break;
                }
            }
        }

        public static void Apply(MaterialPropertyBlock block, Info[] props, Vector4[] vals, Texture[] texs)
        {
            for (int i = 0; i < props.Length; i++)
            {
                switch (props[i].kind)
                {
                    case Kind.Float:
                        block.SetFloat(props[i].id, vals[i].x);
                        break;
                    case Kind.Vector:
                        block.SetVector(props[i].id, vals[i]);
                        break;
                    default:
                        if (texs[i] != null)
                        {
                            block.SetTexture(props[i].id, texs[i]);
                        }

                        break;
                }
            }
        }
    }
}
