using System;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the original ANI player (DNF Mobile: DNFAnimator, plain C#, no Unity Animator). The frame rule is the one every body / effect
    // clip of the raid already used (RaidMotion.Frame, v130): each atlas frame is held for its own DELAY, a clip without DELAYs runs at a fixed fps,
    // a one-shot clip holds its last frame, a looping one wraps. FrameAt is that rule; an instance remembers what an
    // actor's body showed this frame so the inspector can show clip / time / frame.
    [Serializable]
    public sealed class DnfAnimator
    {
        [SerializeField] string clip;
        [SerializeField] float time;
        [SerializeField] bool once;
        [SerializeField] int frame = -1;   // atlas frame of the body (-1 = the body is not a plain ANI frame this frame: job art, skill body)

        public string Clip
        {
            get
            {
                return clip;
            }
        }

        public float Time
        {
            get
            {
                return time;
            }
        }

        public bool Once
        {
            get
            {
                return once;
            }
        }

        public int Frame
        {
            get
            {
                return frame;
            }
        }

        public void Show(string clipName, float clipTime, bool oneShot, int atlasFrame)
        {
            clip = clipName;
            time = clipTime;
            once = oneShot;
            frame = atlasFrame;
        }

        // frames[i] is held for durations[i] seconds (original ANI DELAY); without durations every frame lasts 1 / fps. The rule itself stays in
        // RaidMotion.Frame (also compiled by the dotnet test mirrors, which have no view classes).
        public static int FrameAt(int[] frames, float fps, float[] durations, float time, bool once)
        {
            return DnfRaidDemo.RaidMotion.Frame(frames, fps, durations, time, once);
        }
    }
}
