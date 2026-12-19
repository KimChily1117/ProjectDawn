using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: which part of an actor a picture belongs to (DNF Mobile: IsBaseParts / IsWeaponParts / the avatar parts children). Every group is
    // a child GameObject of the ActorView with that name; the pictures of the group are PartViews under it.
    public enum PartGroup : byte
    {
        Body, Shadow, BackFx, Avatar, Weapon, Equipment, FrontFx, JobState, Status
    }

    public static class PartGroups
    {
        public const int Count = 9;
        static readonly string[] names =
        {
            "Body",
            "Shadow",
            "Back effects",
            "Avatar",
            "Weapon",
            "Equipment effects",
            "Front effects",
            "Job visual",
            "Status"
        };

        public static string Name(PartGroup group)
        {
            return names[(int)group];
        }
    }

    // Phase 4.7 / 4.7e: one picture of an actor (DNF Mobile: DNFAnimationView / DNFAnimationChildView + DNFSprite): one quad the raid drew for the
    // actor -- an avatar layer, a weapon sprite, an effect frame or one particle of it -- shown by a SpriteRenderer (4.7 used a MeshRenderer per run).
    //
    // PLACE. The quad's corners are the exact screen pixels the IMGUI call would have covered (QuadGeometry, the IMGUI corner snapping included).
    // The sprite is the quad's rect of its atlas (pivot top-left, 1 px = 1 unit), and the transform maps the sprite's corners onto those pixels:
    //  * no shear (every flip, scale and rotation the raid uses): this object's own position / rotation / scale, and its own SpriteRenderer;
    //  * shear (the imported jobs' lean, GUI.matrix m01): the 2x2 map is split as R(phi) * diag(s1, s2) * R(theta) -- this object carries R(phi) and
    //    the non-uniform scale, the child "Skew" carries R(theta) and the SpriteRenderer, so the child's rotation under the stretched parent shears.
    //  * a picture a Sprite cannot hold (not a Texture2D: video / render textures; a rect outside its texture): the child "Mesh" (MeshRenderer quad).
    // The actor pass draws the parts itself, in call order and batched (ActorPass.Render), from the same values it gave the renderers here.
    [DisallowMultipleComponent]
    public sealed class PartView : MonoBehaviour
    {
        [SerializeField] string picture;      // the avatar layer / atlas / texture this part shows
        [SerializeField] string material;     // "alpha" = plain alpha blend, else the shader of the original blend mode
        [SerializeField] int sortingOrder;    // position in the frame's call order (the y-sort of the actor pass)
        [SerializeField] bool onPage;         // the sprite sits on a shared atlas page (SpritePages), so it batches with its neighbours
        [SerializeField] Color color = Color.white;

        internal SpriteRenderer spriteRenderer;   // on this object (no shear)
        internal SpriteRenderer skewRenderer;     // on the "Skew" child (shear), made when first needed
        internal MeshRenderer meshRenderer;       // on the "Mesh" child (not a sprite), made when first needed
        Mesh mesh;
        Transform skew;
        Transform meshChild;
        internal int mode;                        // 0 sprite, 1 skewed sprite, 2 mesh
        MaterialPropertyBlock blockField;         // made on first use (a MonoBehaviour field initializer may not create it: edit-mode error)
        MaterialPropertyBlock block
        {
            get
            {
                return blockField ?? (blockField = new MaterialPropertyBlock());
            }
        }
        internal Texture shownTexture;
        internal string shownLabel;
        internal Material shownMaterial;
        internal int frameUsed = -1;
        Sprite shownSprite;
        bool blockOnSprite, blockOnSkew;          // that renderer once got material values (a block from then on, holding the sprite texture)

        // what the pass draws (screen px corners TL TR BR BL as world points, y up; uv of the drawn texture; colour) and where it came from
        internal Vector3 c0, c1, c2, c3;
        internal Vector2 u0, u1, u2, u3;
        internal Vector4 pageBounds; // source texel centres on the BC7 page (merged mesh only)
        internal Color32 col;
        internal Texture drawTexture;             // the page, or the original texture
        internal Material drawMaterial;           // null = plain alpha
        internal MaterialProps.Info[] props;
        internal Vector4[] vals;
        internal Texture[] texs;
        internal int propCount;
        internal Texture sourceTexture;
        internal Rect sourceUv; // the original picture (snapshot / QA)
        internal Vector2 s0, s1, s2, s3;          // the uv of the corners on the original texture (= u0..u3 unless on a page)

        public string Picture
        {
            get
            {
                return picture;
            }
        }

        public string MaterialName
        {
            get
            {
                return material;
            }
        }

        public int SortingOrder
        {
            get
            {
                return sortingOrder;
            }
        }

        public Color Color
        {
            get
            {
                return color;
            }
        }

        public Texture Texture
        {
            get
            {
                return shownTexture;
            }
        }

        public bool OnPage
        {
            get
            {
                return onPage;
            }
        }

        public Renderer ActiveRenderer
        {
            get
            {
                return mode == 0 ? (Renderer)spriteRenderer : mode == 1 ? skewRenderer : meshRenderer;
            }
        }

        internal static PartView Create(Transform parent, int index, int layer)
        {
            var go = new GameObject("Part " + index, typeof(SpriteRenderer));
            go.hideFlags = HideFlags.DontSave;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            var part = go.AddComponent<PartView>();
            part.spriteRenderer = go.GetComponent<SpriteRenderer>();
            Quiet(part.spriteRenderer);
            return part;
        }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
        }

        // Places the renderer for one quad. tex / pixel rect: the sprite (null tex = not a sprite: the Mesh child shows the quad's own uv).
        // Corners are world points (screen px, y up). Returns false when nothing could be shown.
        internal void Show(
            Texture2D tex,
            float px,
            float py,
            float pw,
            float ph,
            Texture meshTexture,
            Material mat,
            int order,
            int layer,
            int frame)
        {
            Sprite sprite = tex != null ? SpriteCache.Get(tex, px, py, pw, ph, frame) : null;
            Vector3 e1 = c1 - c0, e2 = c3 - c0; // TL->TR, TL->BL
            int want;
            float k00 = 0, k01 = 0, k10 = 0, k11 = 0;

            if (sprite == null)
            {
                want = 2;
            }
            else
            {
                // the sprite's local corners: TL (0,0), TR (w,0), BL (0,-h); K maps them onto e1 / e2
                k00 = e1.x / pw;
                k10 = e1.y / pw;
                k01 = -e2.x / ph;
                k11 = -e2.y / ph;
                float dot = k00 * k01 + k10 * k11, n = (k00 * k00 + k10 * k10) * (k01 * k01 + k11 * k11);
                want = dot * dot <= 1e-10f * n ? 0 : 1;
            }

            if (want != mode)
            {
                SwitchMode(want);
            }

            var t = transform;

            if (want == 0)
            {
                Vector3 scale;
                Quaternion rot;

                if (k10 == 0f && k01 == 0f)
                {
                    rot = Quaternion.identity;
                    scale = new Vector3(k00, k11, 1f);
                }
                else
                {
                    float a = Mathf.Atan2(k10, k00), ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    rot = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                    scale = new Vector3(Mathf.Sqrt(k00 * k00 + k10 * k10), -k01 * sa + k11 * ca, 1f);
                }

                SetLocal(t, c0, rot, scale);
                var r = spriteRenderer;

                if (!ReferenceEquals(sprite, shownSprite) || r.sprite == null)
                {
                    r.sprite = sprite;
                    shownSprite = sprite;
                }

                Finish(r, mat, order, layer);
            }
            else if (want == 1)
            {
                // K = R(phi) diag(s1, s2) R(theta) (2x2 SVD, closed form)
                float e = (k00 + k11) * .5f, f = (k00 - k11) * .5f, g = (k10 + k01) * .5f, h = (k10 - k01) * .5f;
                float q = Mathf.Sqrt(e * e + h * h), rr = Mathf.Sqrt(f * f + g * g);
                float a1 = Mathf.Atan2(g, f), a2 = Mathf.Atan2(h, e);
                float theta = (a2 - a1) * .5f, phi = (a2 + a1) * .5f;
                SetLocal(t, c0, Quaternion.Euler(0f, 0f, phi * Mathf.Rad2Deg), new Vector3(q + rr, q - rr, 1f));
                SetLocal(skew, Vector3.zero, Quaternion.Euler(0f, 0f, theta * Mathf.Rad2Deg), Vector3.one);
                var r = skewRenderer;

                if (!ReferenceEquals(sprite, shownSprite) || r.sprite == null)
                {
                    r.sprite = sprite;
                    shownSprite = sprite;
                }

                Finish(r, mat, order, layer);
            }
            else
            {
                // the quad as a mesh in this object's space (the object sits at TL, unrotated)
                SetLocal(t, c0, Quaternion.identity, Vector3.one);
                mesh.Clear();
                Scratch[0] = Vector3.zero;
                Scratch[1] = c1 - c0;
                Scratch[2] = c2 - c0;
                Scratch[3] = c3 - c0;
                mesh.SetVertices(Scratch);
                bool original = ReferenceEquals(meshTexture, sourceTexture);
                ScratchUv[0] = original ? s0 : u0;
                ScratchUv[1] = original ? s1 : u1;
                ScratchUv[2] = original ? s2 : u2;
                ScratchUv[3] = original ? s3 : u3;
                mesh.SetUVs(0, ScratchUv);
                ScratchCol[0] = ScratchCol[1] = ScratchCol[2] = ScratchCol[3] = col;
                mesh.SetColors(ScratchCol);
                mesh.SetTriangles(QuadIndices, 0, false);
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(40000f, 40000f, 10f));
                var r = meshRenderer;

                if (meshChild.gameObject.layer != layer)
                {
                    meshChild.gameObject.layer = layer;
                }

                r.sharedMaterial = mat;
                block.Clear();
                block.SetTexture(MainTex, meshTexture);

                if (propCount > 0)
                {
                    MaterialProps.Apply(block, props, vals, texs);
                }

                r.SetPropertyBlock(block);
                r.sortingOrder = order;

                if (!r.enabled)
                {
                    r.enabled = true;
                }

                shownSprite = null;
            }
        }
        static readonly Vector3[] Scratch = new Vector3[4];
        static readonly Vector2[] ScratchUv = new Vector2[4];
        static readonly Color32[] ScratchCol = new Color32[4];
        static readonly int[] QuadIndices = { 0, 1, 2, 0, 2, 3 };
        static readonly int MainTex = Shader.PropertyToID("_MainTex");

        static void SetLocal(Transform t, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (t.localPosition != pos)
            {
                t.localPosition = pos;
            }

            if (t.localRotation != rot)
            {
                t.localRotation = rot;
            }

            if (t.localScale != scale)
            {
                t.localScale = scale;
            }
        }

        void Finish(SpriteRenderer r, Material mat, int order, int layer)
        {
            if (r.gameObject.layer != layer)
            {
                r.gameObject.layer = layer;
            }

            if (!ReferenceEquals(r.sharedMaterial, mat))
            {
                r.sharedMaterial = mat;
            }

            Color c = col;

            if (r.color != c)
            {
                r.color = c;
            }

            if (r.sortingOrder != order)
            {
                r.sortingOrder = order;
            }

            // material values (HSL, mono, ...) go in a property block; the plain case keeps none, so Unity batches the sprites natively.
            // (Renderer.HasPropertyBlock is always true on a SpriteRenderer -- its sprite texture -- and clearing that block left the sprite white.)
            if (propCount > 0)
            {
                block.Clear();
                block.SetTexture(MainTex, r.sprite.texture);
                MaterialProps.Apply(block, props, vals, texs);
                r.SetPropertyBlock(block);

                if (r == spriteRenderer)
                {
                    blockOnSprite = true;
                }
                else
                {
                    blockOnSkew = true;
                }
            }
            else if (r == spriteRenderer ? blockOnSprite : blockOnSkew)
            {
                block.Clear();
                block.SetTexture(MainTex, r.sprite.texture);
                r.SetPropertyBlock(block);
            }

            if (!r.enabled)
            {
                r.enabled = true;
            }
        }

        void SwitchMode(int want)
        {
            if (want == 1 && skew == null)
            {
                var go = new GameObject("Skew", typeof(SpriteRenderer));
                go.hideFlags = HideFlags.DontSave;
                go.layer = gameObject.layer;
                skew = go.transform;
                skew.SetParent(transform, false);
                skewRenderer = go.GetComponent<SpriteRenderer>();
                Quiet(skewRenderer);
            }

            if (want == 2 && meshChild == null)
            {
                var go = new GameObject("Mesh", typeof(MeshFilter), typeof(MeshRenderer));
                go.hideFlags = HideFlags.DontSave;
                go.layer = gameObject.layer;
                meshChild = go.transform;
                meshChild.SetParent(transform, false);
                mesh = new Mesh { name = "PartView quad" };
                mesh.MarkDynamic();
                mesh.hideFlags = HideFlags.HideAndDontSave;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                meshRenderer = go.GetComponent<MeshRenderer>();
                Quiet(meshRenderer);
            }

            spriteRenderer.enabled = false;

            if (skewRenderer != null)
            {
                skewRenderer.enabled = false;
            }

            if (meshRenderer != null)
            {
                meshRenderer.enabled = false;
            }

            if (want != 1 && skew != null)
            {
                skew.localRotation = Quaternion.identity;
            }

            mode = want;
            shownSprite = null;
        }

        internal void Hide()
        {
            if (spriteRenderer != null && spriteRenderer.enabled)
            {
                spriteRenderer.enabled = false;
            }

            if (skewRenderer != null && skewRenderer.enabled)
            {
                skewRenderer.enabled = false;
            }

            if (meshRenderer != null && meshRenderer.enabled)
            {
                meshRenderer.enabled = false;
            }
        }

        internal void SetLayer(int layer)
        {
            var r = ActiveRenderer;

            if (r != null && r.gameObject.layer != layer)
            {
                r.gameObject.layer = layer;
            }
        }

        // the inspector fields (strings only change with the picture: no per-frame allocation)
        internal void Describe(Texture texture, string label, Material mat, int order, Color first, bool page)
        {
            sortingOrder = order;
            color = first;
            onPage = page;

            if (!ReferenceEquals(texture, shownTexture) || !ReferenceEquals(label, shownLabel))
            {
                shownTexture = texture;
                shownLabel = label;
                picture = label ?? TextureKeys.NameOf(texture);
                gameObject.name = picture ?? "Part";
            }

            if (!ReferenceEquals(mat, shownMaterial) || material == null)
            {
                shownMaterial = mat;
                material = mat != null ? mat.shader.name : "alpha";
            }
        }

        // QA: the screen corners the renderer actually covers (transform x sprite corners), to check them against the drawn quad
        internal float RendererCornerError()
        {
            if (mode == 2)
            {
                return 0f;
            }

            var r = mode == 0 ? spriteRenderer : skewRenderer;
            var s = r.sprite;

            if (s == null)
            {
                return -1f;
            }

            var m = r.transform.localToWorldMatrix;
            var size = s.rect.size;
            var root = transform.parent != null
                ? transform.parent.localToWorldMatrix
                : Matrix4x4.identity; // the group: back to the part's own space
            var inv = root.inverse;
            float err = 0f;
            err = Mathf.Max(err, ((Vector2)(inv.MultiplyPoint3x4(m.MultiplyPoint3x4(new Vector3(0f, 0f, 0f))) - c0)).magnitude);
            err = Mathf.Max(err, ((Vector2)(inv.MultiplyPoint3x4(m.MultiplyPoint3x4(new Vector3(size.x, 0f, 0f))) - c1)).magnitude);
            err = Mathf.Max(err, ((Vector2)(inv.MultiplyPoint3x4(m.MultiplyPoint3x4(new Vector3(size.x, -size.y, 0f))) - c2)).magnitude);
            err = Mathf.Max(err, ((Vector2)(inv.MultiplyPoint3x4(m.MultiplyPoint3x4(new Vector3(0f, -size.y, 0f))) - c3)).magnitude);
            return err;
        }

        void OnDestroy()
        {
            if (mesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(mesh);
                }
                else
                {
                    DestroyImmediate(mesh);
                }
            }
        }
    }
}
