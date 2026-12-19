using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // 2026-12-12 clear reward windows (Docs/architecture/reward-window-20261212): one original .ani played in uGUI from an xui atlas.
    //  The frame list is the original ANI data written by Research/reward-20261212/export_reward_ani_resource.py into
    //  Resources/UiReward/reward_ani.json: per frame the IMG frame (an atlas piece, or a big picture beside the atlas), IMAGE POS, DELAY,
    //  LINEARDODGE, RGBA, IMAGE RATE, IMAGE ROTATE and the sound tag. The component sits on the xui CNUIControlAnimationForRDAR node
    //  (its Pos = the ANI origin) and moves one Image (or RawImage for a big picture) to frame pos + the frame's canvas offset each
    //  LateUpdate, the same placement as Research/reward-20261212/render_preview.py.
    //  PROJECT RULE (no source found): IMAGE RATE scales the frame from its top-left corner and IMAGE ROTATE turns it about that corner;
    //  a non-loop ANI holds its last frame after the end (HoldLast, the background / card ANIs) unless the caller turns that off.
    [DefaultExecutionOrder(900)]
    public sealed class UiAtlasAni : MonoBehaviour
    {
        [Serializable]
        public sealed class Frame
        {
            public string piece, big, sound;
            public float x, y, sx = 1, sy = 1, rot;
            public int delay, r = 255, g = 255, b = 255, a = 255;
            public bool add;
        }

        [Serializable]
        public sealed class Clip
        {
            public string path;
            public bool loop;
            public Frame[] frames;

            [NonSerialized]
            public int Length;

            public int LengthMs
            {
                get
                {
                    if (Length == 0 && frames != null)
                    {
                        foreach (var f in frames)
                        {
                            Length += Mathf.Max(0, f.delay);
                        }
                    }

                    return Length;
                }
            }
        }

        [Serializable]
        sealed class Doc
        {
            public Clip[] anis;
        }

        static Dictionary<string, Clip> clips;

        // Original ANI by its path as the xui writes it (case and slashes ignored). Null when the ANI is not in the export.
        public static Clip Find(string path)
        {
            if (clips == null)
            {
                clips = new Dictionary<string, Clip>();
                var text = ProjectDawn.App.AssetManager.LoadUiText("UiReward/reward_ani");

                if (text != null)
                {
                    var doc = JsonUtility.FromJson<Doc>(text.text);

                    if (doc != null && doc.anis != null)
                    {
                        foreach (var c in doc.anis)
                        {
                            clips[Key(c.path)] = c;
                        }
                    }
                }
                else
                {
                    Debug.LogError("[REWARD_UI] UiReward/reward_ani missing (Research/reward-20261212/export_reward_ani_resource.py)");
                }
            }

            Clip clip;
            return path != null && clips.TryGetValue(Key(path), out clip) ? clip : null;
        }

        static string Key(string path)
        {
            return path.Replace('\\', '/').ToLowerInvariant();
        }

        public Clip Data;
        public bool HoldLast = true;
        public Action<string> Sound;   // sound tag of a frame, called once when the frame starts
        UiFactory factory;
        Image image;
        RawImage picture;
        // History can seek further back than the application's current uptime.
        float start;
        int shown = -2, sounded = -1, loops;

        public static UiAtlasAni Create(UiFactory f, RectTransform node, Clip clip, Action<string> sound)
        {
            var ani = node.gameObject.AddComponent<UiAtlasAni>();
            ani.factory = f;
            ani.Data = clip;
            ani.Sound = sound;
            var rt = f.Node(node, "frame", 0, 0, 0, 0);
            ani.image = rt.gameObject.AddComponent<Image>();
            ani.image.raycastTarget = false;
            ani.image.enabled = false;
            var big = f.Node(node, "picture", 0, 0, 0, 0);
            ani.picture = big.gameObject.AddComponent<RawImage>();
            ani.picture.raycastTarget = false;
            ani.picture.material = f.Ui.GraphicMaterial;
            ani.picture.enabled = false;
            return ani;
        }

        public bool Playing { get; private set; }

        // Starts at a clock time (Time.realtimeSinceStartup); a start in the past skips ahead without the skipped frames' sounds.
        public void Play(float at)
        {
            Playing = true;
            start = at;
            shown = -2;
            loops = 0;
            sounded = Time.realtimeSinceStartup > at + .05f ? int.MaxValue : -1;
        }

        public void Stop()
        {
            Playing = false;
            Show(-1);
        }

        // Ms since the start (negative before it).
        public float Elapsed
        {
            get
            {
                return !Playing ? -1 : (Time.realtimeSinceStartup - start) * 1000f;
            }
        }

        public bool Finished
        {
            get
            {
                return Data != null && !Data.loop && Playing && Elapsed >= Data.LengthMs;
            }
        }

        void LateUpdate()
        {
            if (!Playing || Data == null || Data.frames == null || Data.frames.Length == 0)
            {
                return;
            }

            float ms = Elapsed;

            if (ms < 0)
            {
                Show(-1);
                return;
            }

            int total = Mathf.Max(1, Data.LengthMs), index;

            if (Data.loop)
            {
                int lap = (int)(ms / total);

                if (lap != loops)
                {
                    loops = lap;
                    sounded = -1;
                }

                ms %= total;
            }
            else if (ms >= total)
            {
                Show(HoldLast ? Data.frames.Length - 1 : -1);
                return;
            }

            index = 0;

            for (float t = Data.frames[0].delay; index < Data.frames.Length - 1 && ms >= t; t += Data.frames[index].delay)
            {
                index++;
            }

            for (int i = sounded + 1; i <= index && sounded != int.MaxValue; i++)
            {
                if (!string.IsNullOrEmpty(Data.frames[i].sound) && Sound != null)
                {
                    Sound(Data.frames[i].sound);
                }

                sounded = i;
            }

            Show(index);
        }

        void Show(int index)
        {
            if (index == shown)
            {
                return;
            }

            shown = index;
            var f = index >= 0 ? Data.frames[index] : null;

            if (f == null || (string.IsNullOrEmpty(f.piece) && string.IsNullOrEmpty(f.big)))
            {
                image.enabled = false;
                picture.enabled = false;
                return;
            }

            var color = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);
            float sx = f.sx == 0 ? 1 : f.sx, sy = f.sy == 0 ? 1 : f.sy;

            if (!string.IsNullOrEmpty(f.big))
            {
                var tex = factory.Atlas.Big(f.big);
                image.enabled = false;
                picture.enabled = tex != null;

                if (tex != null)
                {
                    picture.texture = tex;
                    picture.color = color;
                    picture.material = f.add ? factory.Ui.AdditiveMaterial : factory.Ui.GraphicMaterial;
                    UiFactory.TopLeft(picture.rectTransform, f.x, f.y, tex.width * sx, tex.height * sy);
                    picture.rectTransform.localEulerAngles = new Vector3(0, 0, -f.rot);
                }

                return;
            }

            var p = factory.Atlas.Piece(f.piece);
            var sprite = factory.Atlas.Sprite(f.piece);
            picture.enabled = false;
            image.enabled = sprite != null && p != null;

            if (!image.enabled)
            {
                return;
            }

            image.sprite = sprite;
            image.color = color;
            image.material = f.add ? factory.Ui.AdditiveMaterial : factory.Ui.GraphicMaterial;
            UiFactory.TopLeft(image.rectTransform, f.x + p.ox, f.y + p.oy, p.w * sx, p.h * sy);
            image.rectTransform.localEulerAngles = new Vector3(0, 0, -f.rot);
        }
    }
}
