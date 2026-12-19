using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-05 Seria room: one original .ani placement drawn by a SpriteRenderer (no IMGUI). The editor builder
    // (Assets/Editor/SeriaRoomBuilder.cs) fills the arrays from Resources/SeriaRoom/seria_room.json (Tools/ImportOriginalSeriaRoom.py):
    // per frame the decoded original picture, its top-left offset from the placement point in original pixels ([IMAGE POS] + the IMG
    // frame offset), [DELAY] ms, [RGBA] alpha, [INTERPOLATION] (alpha eased toward the next frame) and [IMAGE RATE] (negative x = mirrored).
    // The GameObject sits on the placement point; the child "Sprite" holds the renderer and is moved per frame.
    // HoldFrame >= 0 shows that one frame only (e.g. the vault grade picture of Npc/Storage.npc).
    [ExecuteAlways]
    public sealed class OriginalAniSprite : MonoBehaviour
    {
        public string SourceAni;
        public bool Loop = true;
        public int HoldFrame = -1;
        public Sprite[] Frames = new Sprite[0];
        public Vector2[] Offsets = new Vector2[0];   // original px, x right / y down
        public int[] Delays = new int[0];            // ms
        public float[] Alphas = new float[0];        // 0..1
        public bool[] Interpolate = new bool[0];
        public Vector2[] Rates = new Vector2[0];
        public SpriteRenderer Target;

        float clock;
        int shown = -2;

        void OnEnable()
        {
            clock = 0;
            shown = -2;
            Apply(HoldFrame >= 0 ? HoldFrame : 0, 0);
        }

        void Update()
        {
            if (Frames == null || Frames.Length == 0 || Target == null)
            {
                return;
            }

            if (HoldFrame >= 0 || !Application.isPlaying)
            {
                Apply(Mathf.Clamp(HoldFrame >= 0 ? HoldFrame : 0, 0, Frames.Length - 1), 0);
                return;
            }

            clock += Time.deltaTime * 1000f;
            int total = 0;

            for (int i = 0; i < Delays.Length; i++)
            {
                total += Mathf.Max(1, Delays[i]);
            }

            if (total <= 0)
            {
                Apply(0, 0);
                return;
            }

            float t = Loop ? clock % total : Mathf.Min(clock, total - 1);
            int frame = 0;

            while (frame < Delays.Length - 1 && t >= Mathf.Max(1, Delays[frame]))
            {
                t -= Mathf.Max(1, Delays[frame]);
                frame++;
            }

            Apply(frame, t / Mathf.Max(1, Delays[frame]));
        }

        void Apply(int frame, float progress)
        {
            if (Frames == null || frame < 0 || frame >= Frames.Length || Target == null)
            {
                return;
            }

            if (shown != frame)
            {
                shown = frame;
                Target.sprite = Frames[frame];
                var rate = frame < Rates.Length ? Rates[frame] : Vector2.one;
                var offset = frame < Offsets.Length ? Offsets[frame] : Vector2.zero;
                Target.transform.localPosition = new Vector3(offset.x * rate.x * .01f, -offset.y * rate.y * .01f, 0);
                Target.transform.localScale = new Vector3(rate.x, rate.y, 1);
            }

            float alpha = frame < Alphas.Length ? Alphas[frame] : 1;

            if (frame < Interpolate.Length && Interpolate[frame] && Alphas.Length > 1)
            {
                int next = frame + 1 < Alphas.Length ? frame + 1 : (Loop ? 0 : frame);
                alpha = Mathf.Lerp(alpha, Alphas[next], progress);
            }

            var c = Target.color;

            if (!Mathf.Approximately(c.a, alpha))
            {
                Target.color = new Color(c.r, c.g, c.b, alpha);
            }
        }
    }
}
