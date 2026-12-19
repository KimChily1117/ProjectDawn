using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the edit-mode preview of a character prefab (design doc section 6 step 5). In the editor (not playing) it shows the job's character
    // as the game drew it -- the snapshot Resources/CharacterPreviews/Character_<job>.json made with --qa-actor-snapshot (RaidDemoApp.ActorPass.cs):
    // every part under its group object (Avatar layers by their original resource, Weapon, Shadow, ...), the original atlases decoded the way the
    // raid decodes them. Unity units = virtual screen px, the root = the foot. The preview objects are not saved (HideFlags.DontSave) and the
    // runtime removes this component from its instances (ActorPass.GetCharacter).
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CharacterPreview : MonoBehaviour
    {
        [SerializeField] string jobKey;
        [SerializeField] bool show = true;
        [SerializeField, TextArea(1, 4)] string status;

        readonly List<GameObject> made = new List<GameObject>();
        readonly List<Material> materials = new List<Material>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly int MainTex = Shader.PropertyToID("_MainTex");

        public string JobKey
        {
            get
            {
                return jobKey;
            }
            set
            {
                jobKey = value;
            }
        }

        public string Status
        {
            get
            {
                return status;
            }
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
            {
                Rebuild();
            }
        }

        void OnDisable()
        {
            Clear();
        }

        // an inspector change rebuilds right after the validation (objects may not be destroyed inside OnValidate)
        void OnValidate()
        {
#if UNITY_EDITOR
            if (Application.isPlaying)
            {
                return;
            }

            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null
                && isActiveAndEnabled
                && !Application.isPlaying)
                {
                    Rebuild();
                }
            };
#endif
        }

        public void Rebuild()
        {
            Clear();

            if (Application.isPlaying || !show || string.IsNullOrEmpty(jobKey))
            {
                status = show ? "" : "hidden";
                return;
            }

            var shot = App.AssetManager.LoadCharacterSnapshot(jobKey);

            if (shot == null || shot.parts == null)
            {
                status = "no snapshot Resources/" + App.AssetManager.CharacterPreviewFolder + "Character_" + jobKey + ".json (run the game with --qa-actor-snapshot <dir>)";
                return;
            }

            var alphaShader = App.AssetManager.LoadWorldShader("WorldAlpha");
            int shown = 0, skipped = 0;

            for (int i = 0; i < shot.parts.Length; i++)
            {
                var part = shot.parts[i];

                if (part == null || part.xy == null || part.xy.Length < 8)
                {
                    continue;
                }

                var tex = PreviewTexture(part.resource);

                if (tex == null)
                {
                    skipped++;
                    continue;
                }

                Shader shader = part.shader == "alpha" || string.IsNullOrEmpty(part.shader) ? alphaShader : Shader.Find(part.shader);

                if (shader == null)
                {
                    skipped++;
                    continue;
                }

                var group = Group(part.group);
                // Phase 4.7e: every quad is a PartView with a SpriteRenderer, placed exactly as the actor pass places it (PartView.Show)
                var mat = Shared(shader);
                int q = part.xy.Length / 8;

                for (int k = 0; k < q; k++)
                {
                    var pv = PartView.Create(group, k, gameObject.layer);
                    pv.gameObject.name = part.label ?? part.resource;
                    pv.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
                    Vector3 p0 = P(part, k, 0), p1 = P(part, k, 1), p2 = P(part, k, 2), p3 = P(part, k, 3);
                    Vector2 q0 = U(part, k, 0), q1 = U(part, k, 1), q2 = U(part, k, 2), q3 = U(part, k, 3);

                    // corner 0 must show the sprite's top-left texel (a flipped uv rect: relabel, as ActorPass.AddQuad does)
                    if (q0.x > q1.x)
                    {
                        Swap(ref p0, ref p1);
                        Swap(ref p3, ref p2);
                        Swap(ref q0, ref q1);
                        Swap(ref q3, ref q2);
                    }

                    if (q0.y < q3.y)
                    {
                        Swap(ref p0, ref p3);
                        Swap(ref p1, ref p2);
                        Swap(ref q0, ref q3);
                        Swap(ref q1, ref q2);
                    }

                    pv.c0 = p0;
                    pv.c1 = p1;
                    pv.c2 = p2;
                    pv.c3 = p3;
                    pv.u0 = q0;
                    pv.u1 = q1;
                    pv.u2 = q2;
                    pv.u3 = q3;
                    pv.col = part.colors != null && k < part.colors.Length ? part.colors[k] : (Color32)Color.white;
                    float uMin = Mathf.Min(
                        q0.x,
                        q1.x),
                        uMax = Mathf.Max(q0.x, q1.x),
                        vMin = Mathf.Min(q0.y, q3.y),
                        vMax = Mathf.Max(q0.y, q3.y);
                    pv.Show(
                        tex,
                        uMin * tex.width,
                        vMin * tex.height,
                        (uMax - uMin) * tex.width,
                        (vMax - vMin) * tex.height,
                        tex,
                        mat,
                        i,
                        gameObject.layer,
                        0);
                    pv.Describe(tex, part.label, shader == alphaShader ? null : mat, i, pv.col, false);
                    made.Add(pv.gameObject);
                }

                shown++;
            }

            status = "snapshot " + shot.source + "\nlook " + shot.look + "\nclip " + shot.clip + " frame " + shot.frame + ": " + shown + " parts" + (skipped > 0
                ? ", " + skipped + " not shown (code-made texture / shader missing)"
                : "");
        }

        static Vector3 P(PartSnapshot part, int quad, int corner)
        {
            int i = (quad * 4 + corner) * 2;
            return new Vector3(part.xy[i], -part.xy[i + 1], 0f);
        }

        static Vector2 U(PartSnapshot part, int quad, int corner)
        {
            int i = (quad * 4 + corner) * 2;
            return new Vector2(part.uv[i], part.uv[i + 1]);
        }

        static void Swap<T>(ref T a, ref T b)
        {
            var t = a;
            a = b;
            b = t;
        }

        Material Shared(Shader shader)
        {
            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i] != null && materials[i].shader == shader)
                {
                    return materials[i];
                }
            }

            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            materials.Add(m);
            return m;
        }

        Transform Group(string name)
        {
            var t = transform.Find(name ?? "Body");

            if (t != null)
            {
                return t;
            }

            var go = new GameObject(name ?? "Body");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            made.Add(go);
            return go.transform;
        }

        static Texture2D PreviewTexture(string resource)
        {
            if (string.IsNullOrEmpty(resource))
            {
                return null;
            }

            Texture2D t;

            if (textures.TryGetValue(resource, out t) && t != null)
            {
                return t;
            }

            t = App.AssetManager.LoadAvatarPreviewTexture(resource);
            textures[resource] = t;
            return t;
        }

        void Clear()
        {
            for (int i = made.Count - 1; i >= 0; i--)
            {
                var go = made[i];

                if (go == null)
                {
                    continue;
                }

                DestroyImmediate(go);
            }

            made.Clear();

            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i] != null)
                {
                    DestroyImmediate(materials[i]);
                }
            }

            materials.Clear();
        }
    }
}
