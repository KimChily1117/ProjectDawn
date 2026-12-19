using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectDawn.View
{
    public enum ActorKind : byte
    {
        World, Player, Boss, Summon, Structure, Cover
    }

    // Phase 4.8: the sections of the cover pass (layer 4 of DrawGame, after the actors, before the HUD), in the order DrawGame draws them (except
    //  Cut-ins: drawn last since 2026-12-07, after the Nabel sections, so cut-ins sit above every world picture).
    //  Each is one ActorView of the cover pass (ActorKind.Cover, slot = the section): its parts are that section's pictures in call order.
    public static class CoverSections
    {
        public const int Covers = 0,
            SkillEffects = 1,
            PatternEffects = 2,
            Monsters = 3,
            NabelEffects = 4,
            Warnings = 5,
            Contacts = 6,
            RoomDanger = 7,
            HitEffects = 8,
            CutIns = 9,
            NabelWorld = 10,
            Overlays = 11,
            Count = 12;
        static readonly string[] names = { "Covers", "Skill effects", "Boss pattern effects", "Monsters", "Nabel pattern effects", "Warnings",
            "Contact effects", "Room danger", "Hit effects", "Cut-ins", "Nabel world overlay", "Screen overlays" };

        public static string Name(int slot)
        {
            return slot >= 0 && slot < Count ? names[slot] : "Cover " + slot;
        }
    }

    // Phase 4.7: one actor of the y-sorted actor pass (DNF Mobile: DNFObjectView) -- a player, the boss, a summon / job world object, an Eldir
    // structure. Its pictures are PartViews grouped under child GameObjects named after PartGroup ("Avatar", "Weapon", "Back effects", ...).
    // The raid's drawing code (RaidDemoApp) still decides every picture each frame (the per-boss / per-job frame calculation is the data); the
    // ActorPass hands each draw call of this actor to its next PartView. "World" is the catch-all for draw calls of the band made outside any actor.
    public class ActorView : MonoBehaviour
    {
        [SerializeField] ActorKind kind;
        [SerializeField] int slot;
        [SerializeField] Vector2 foot;          // screen px (y down) of the actor's foot this frame
        [SerializeField] float pixelScale = 1f; // screen px per virtual px at the foot (letterbox x camera zoom)
        [SerializeField] int partsDrawn;        // PartViews used this frame

        sealed class Group
        {
            public Transform root;
            public readonly List<PartView> parts = new List<PartView>();
            public int used;
        }
        readonly Group[] groups = new Group[PartGroups.Count];
        internal int frameUsed = -1;
        bool bound;
        // Phase 4.7e: ordering as DNF Mobile -- a SortingGroup per actor (its sortingOrder = the actor's first picture in the frame's call order)
        // and the parts' own sortingOrder inside it. An actor whose pictures were not drawn in one run this frame (another actor's picture came in
        // between) has its group switched off for that frame, so every part sorts by its own call-order position (no SortingGroup for "World").
        SortingGroup sortingGroup;
        internal int firstSequence = -1, lastSequence = -1;
        internal bool contiguous = true;

        public ActorKind Kind
        {
            get
            {
                return kind;
            }
        }

        public int Slot
        {
            get
            {
                return slot;
            }
        }

        public Vector2 Foot
        {
            get
            {
                return foot;
            }
        }

        public float PixelScale
        {
            get
            {
                return pixelScale;
            }
        }

        public int PartsDrawn
        {
            get
            {
                return partsDrawn;
            }
        }

        internal void Init(ActorKind actorKind, int actorSlot)
        {
            kind = actorKind;
            slot = actorSlot;
            Bind();

            if (kind != ActorKind.World)
            {
                sortingGroup = GetComponent<SortingGroup>();

                if (sortingGroup == null)
                {
                    sortingGroup = gameObject.AddComponent<SortingGroup>();
                }
            }
        }

        public SortingGroup SortingGroup
        {
            get
            {
                return sortingGroup;
            }
        }

        // after the frame's recording: the group's place in the order (see sortingGroup)
        internal void ApplySorting(int frame)
        {
            if (sortingGroup == null || frameUsed != frame)
            {
                return;
            }

            bool on = contiguous && firstSequence >= 0;

            if (sortingGroup.enabled != on)
            {
                sortingGroup.enabled = on;
            }

            int order = firstSequence < 32767 ? firstSequence : 32767;

            if (on && sortingGroup.sortingOrder != order)
            {
                sortingGroup.sortingOrder = order;
            }
        }

        // finds the group children (a prefab brings them, a plain actor makes them on first use)
        protected virtual void Bind()
        {
            if (bound)
            {
                return;
            }

            bound = true;

            for (int i = 0; i < PartGroups.Count; i++)
            {
                var child = transform.Find(PartGroups.Name((PartGroup)i));

                if (child != null)
                {
                    groups[i] = new Group { root = child };
                }
            }

            OnBound();
        }

        protected virtual void OnBound()
        {
        }

        public Transform GroupRoot(PartGroup group)
        {
            Bind();
            var g = groups[(int)group];

            if (g == null)
            {
                var go = new GameObject(PartGroups.Name(group));
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(
                    -foot.x,
                    foot.y,
                    0f); // a group made after SetFoot this frame sits where SetFoot puts the others
                g = groups[(int)group] = new Group { root = go.transform };
            }

            return g.root;
        }

        // first draw of the actor in a frame
        internal void BeginFrame(int frame)
        {
            frameUsed = frame;
            partsDrawn = 0;
            firstSequence = lastSequence = -1;
            contiguous = true;
            Bind();

            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null)
                {
                    groups[i].used = 0;
                }
            }

            OnBeginFrame();
        }

        protected virtual void OnBeginFrame()
        {
        }

        // The actor's foot this frame (screen px). The actor object sits there; the group objects sit at minus that, so the PartView quads keep the
        // absolute screen positions the IMGUI call had (nothing is re-rounded) while the actor can be found at its feet in the scene view.
        internal void SetFoot(Vector2 screenFoot, float scale)
        {
            foot = screenFoot;
            pixelScale = scale;
            transform.localPosition = new Vector3(screenFoot.x, -screenFoot.y, 0f);

            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null)
                {
                    groups[i].root.localPosition = new Vector3(-screenFoot.x, screenFoot.y, 0f);
                }
            }
        }

        internal PartView NextPart(PartGroup group, int layer)
        {
            var root = GroupRoot(group);
            var g = groups[(int)group];

            if (g.used == g.parts.Count)
            {
                var created = PartView.Create(root, g.parts.Count, layer);
                created.transform.localPosition = Vector3.zero;
                g.parts.Add(created);
            }

            var part = g.parts[g.used++];
            partsDrawn++;
            return part;
        }

        // after the frame: pictures this actor did not draw this frame are switched off (a stale picture never shows, not even in the scene view)
        internal void HideUnused(int frame)
        {
            bool drawn = frameUsed == frame;

            for (int i = 0; i < groups.Length; i++)
            {
                var g = groups[i];

                if (g == null)
                {
                    continue;
                }

                int keep = drawn ? g.used : 0;

                for (int k = keep; k < g.parts.Count; k++)
                {
                    g.parts[k].Hide();
                }
            }

            if (!drawn)
            {
                partsDrawn = 0;
            }
        }

        // QA / preview: the parts drawn this frame, in group order
        public void CollectDrawn(List<PartView> into)
        {
            for (int i = 0; i < groups.Length; i++)
            {
                var g = groups[i];

                if (g == null)
                {
                    continue;
                }

                for (int k = 0; k < g.used && k < g.parts.Count; k++)
                {
                    into.Add(g.parts[k]);
                }
            }
        }

        public static PartGroup GroupOf(PartView part)
        {
            var parent = part.transform.parent;

            if (parent != null)
            {
                for (int i = 0; i < PartGroups.Count; i++)
                {
                    if (parent.name == PartGroups.Name((PartGroup)i))
                    {
                        return (PartGroup)i;
                    }
                }
            }

            return PartGroup.Body;
        }
    }
}
