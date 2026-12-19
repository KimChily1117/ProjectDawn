using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-12 (user: "세리아 게이트 표시되는 애니메이션 있는데 그거 넣어야할듯 안보여"): the original Seria gate of a town map.
    //  Data: the map's [town movable area with animation] block -- [basic] / [open] / [loop] / [close animation] of
    //  Map/Town/SeriaGate/Animation/<Town>/Seria_*.ani with their .ani.als layers, [animation change area], [draw layer] [bottom].
    //  Composed by Tools/ImportSeriaGate.py into Resources/<Town>/seria_gate (premultiplied sheet, 40 ms a frame; notes in
    //  Research/seria-gate-20261212/NOTES.md). Towns: Hendon Myre area 0 (new_hendon_main.map) and 아름골 local area 0 (Wait1).
    //  State switching (names from the data, exact engine rule 미확인 -- PROJECT RULE): local player inside [animation change area]
    //   -> open, then loop; outside -> close, then basic. A switch restarts the new state from its first frame.
    //   screenshot: the first try used y = [area] y and stood 120 px too low, on the orange tiles (Research/seria-gate-20261212/NOTES.md).
    //  View: one SpriteRenderer (ProjectDawn/Premultiplied) as a child of the area panorama, over it and under the people
    //   ([draw layer] [bottom]); sprite units = map px / 100 like the training gate. No IMGUI.
    public sealed partial class RaidDemoApp
    {
        [System.Serializable]
        sealed class SeriaGateSheet
        {
            public int stepMs;
            public int[] areaRect, changeArea, states, frames;
        }

        sealed class SeriaGateView
        {
            public SeriaGateSheet Sheet;
            public UnityEngine.Sprite[] Sprites;
            public SpriteRenderer Renderer;
            public bool Tried;
            public int State = -1; // 0 basic, 1 open, 2 loop, 3 close
            public float Clock;
            public int Shown = -1;
            public float Life;      // seconds since the view was made (QA)
            public int QaShots;     // QA captures taken: open, loop, close, basic
            public bool QaNear;     // QA: Hendon closed-gate shot taken on the way
        }

        // QA (--qa-seria-gate): the gate is forced open from 0.1 s after the view is made until the loop shot, then released;
        //  captures seria-gate-<folder>-open / -loop / -close / -basic.png once each (clock paused while the town-arrival picture shows).
        static readonly bool SeriaGateQa = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-seria-gate") >= 0;

        const int SeriaGateDrawOffsetY = -120;

        readonly SeriaGateView hendonSeriaGate = new SeriaGateView();
        readonly SeriaGateView villageSeriaGate = new SeriaGateView();
        Shader seriaGateShader;

        // panorama = the area's panorama GameObject (null / inactive: nothing to draw); mapX / mapY = the local player in original map px
        void SyncSeriaGate(SeriaGateView view, string folder, GameObject panorama, int panoramaTop, float mapX, float mapY)
        {
            if (panorama == null || !panorama.activeSelf)
            {
                return;
            }

            if (view.Sprites == null)
            {
                if (view.Tried)
                {
                    return;
                }

                view.Tried = true;
                var text = Resources.Load<TextAsset>(folder + "/seria_gate");
                var texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture(folder + "/seria_gate");

                if (seriaGateShader == null)
                {
                    seriaGateShader = Shader.Find("ProjectDawn/Premultiplied");
                }

                if (text == null || texture == null || seriaGateShader == null)
                {
                    Debug.LogWarning("[SERIA GATE] missing art " + folder + "/seria_gate");
                    return;
                }

                view.Sheet = JsonUtility.FromJson<SeriaGateSheet>(text.text);
                var f = view.Sheet.frames;
                int count = f.Length / 6;
                view.Sprites = new UnityEngine.Sprite[count];

                for (int i = 0; i < count; i++)
                {
                    int o = i * 6;
                    var rect = new Rect(f[o], texture.height - f[o + 1] - f[o + 3], f[o + 2], f[o + 3]);
                    view.Sprites[i] = UnityEngine.Sprite.Create(texture, rect, new Vector2(0, 1), 100f, 0, SpriteMeshType.FullRect);
                }

                Debug.Log("[SERIA GATE] " + folder + " frames " + count);
            }

            // the panorama is rebuilt on every return to the town: the view is made again then
            if (view.Renderer == null)
            {
                var go = new GameObject("seria gate (Seria_Basic/Open/Loop/Close.ani)");
                go.transform.SetParent(panorama.transform, false);
                view.Renderer = go.AddComponent<SpriteRenderer>();
                view.Renderer.sharedMaterial = new Material(seriaGateShader);
                view.Renderer.sortingOrder = -999;
                view.State = 0;
                view.Clock = 0;
                view.Shown = -1;
                view.Life = 0;
                view.QaShots = 0;
                view.QaNear = false;
            }

            var s = view.Sheet;
            var c = s.changeArea;
            bool inside = c != null && c.Length >= 4 && mapX >= c[0] && mapX <= c[0] + c[2] && mapY >= c[1] && mapY <= c[1] + c[3];
            view.Clock += Time.unscaledDeltaTime * 1000f;
            view.Life += TownArrivalActive ? 0 : Time.unscaledDeltaTime; // QA clock: after the town-arrival picture

            if (SeriaGateQa)
            {
                bool hendon = view == hendonSeriaGate; // Hendon: real trigger by the QA walk (SeriaGateQaDelta); 아름골: forced (the ergon route walks past)

                if (!hendon)
                {
                    inside = view.Life > .1f && view.QaShots < 2;
                }
                else if (!view.QaNear && view.State == 0 && mapX < 1150 && !inside)
                {
                    view.QaNear = true;
                    Capture("seria-gate-" + folder + "-basic-near.png");
                }

                string[] shots = { "open", "loop", "close", "basic" };
                int[] states = { 1, 2, 3, 0 };
                float[] at = { 900, 200, 300, 100 }; // short: the QA walk (--qa-ergon-route) leaves the area about 3 s after arrival

                if (view.QaShots < 4 && view.State == states[view.QaShots] && view.Clock >= at[view.QaShots] && view.Life > .1f)
                {
                    Capture("seria-gate-" + folder + "-" + shots[view.QaShots] + ".png");
                    view.QaShots++;
                }
            }
            int step = Mathf.Max(1, s.stepMs);

            if (inside && (view.State == 0 || view.State == 3))
            {
                view.State = 1;
                view.Clock = 0;
            }
            else if (!inside && (view.State == 1 || view.State == 2))
            {
                view.State = 3;
                view.Clock = 0;
            }

            int first = s.states[view.State * 3], length = Mathf.Max(1, s.states[view.State * 3 + 1]);
            bool loop = s.states[view.State * 3 + 2] != 0;
            int index = (int)(view.Clock / step);

            if (!loop && index >= length)
            {
                view.State = view.State == 1 ? 2 : 0; // open -> loop, close -> basic
                view.Clock = 0;
                index = 0;
                first = s.states[view.State * 3];
                length = Mathf.Max(1, s.states[view.State * 3 + 1]);
            }

            int frame = Mathf.Clamp(first + index % length, 0, view.Sprites.Length - 1);

            if (frame == view.Shown)
            {
                return;
            }

            view.Shown = frame;
            view.Renderer.sprite = view.Sprites[frame];
            view.Renderer.transform.localPosition = new Vector3(
                (s.areaRect[0] + s.frames[frame * 6 + 4]) / 100f,
                -(s.areaRect[1] + SeriaGateDrawOffsetY + s.frames[frame * 6 + 5] - panoramaTop) / 100f,
                -.01f);
        }

        // QA (--qa-seria-gate with --flow-auto, in Hendon Myre e.g. with --qa-town-sound): walk on the white walkway (map y kept) to the
        //  Seria gate (map x 700) until the open + loop shots are taken, then back out to map x 1200 for the close / basic shots.
        Vector2 SeriaGateQaDelta(Vector2 delta)
        {
            if (!SeriaGateQa || !flowPublic || !flowHendon || flowMe?.PosInfo == null || TownArrivalActive || hendonSeriaGate.Renderer == null)
            {
                return delta;
            }

            float mapX = HendonTown.MapX(HendonTown.AreaOf(flowMe.PosInfo.PosX), flowMe.PosInfo.PosX);
            float target = hendonSeriaGate.QaShots < 2 ? 700f : 1200f;
            return Mathf.Abs(mapX - target) < 20f ? Vector2.zero : new Vector2(mapX < target ? 1 : -1, 0);
        }
    }
}
