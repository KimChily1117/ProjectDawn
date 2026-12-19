using System;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: what a character looked like in one frame of the game, for the prefab's edit-mode preview (CharacterPreview). Written by the QA
    // switch --qa-actor-snapshot <dir> (RaidDemoApp.ActorPass.cs) from the local player's CharacterView while it stands idle, and kept in
    // Resources/CharacterPreviews/Character_<job>.json. It names the original pictures (atlas resource keys) and the quads the game drew with them;
    // no pixels are copied. Positions are virtual px relative to the foot, y down.
    [Serializable]
    public sealed class CharacterSnapshot
    {
        public string job, look, clip, source;
        public int frame;
        public PartSnapshot[] parts;
    }

    [Serializable]
    public sealed class PartSnapshot
    {
        public string group, label, resource, shader;  // resource null = a texture made in code (not shown by the preview)
        public float[] xy;     // 4 corners per quad (TL TR BR BL), x then y
        public float[] uv;     // 4 corners per quad, u then v
        public Color32[] colors; // one per quad
    }
}
