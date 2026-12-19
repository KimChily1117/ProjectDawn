using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-06 16:9 camera (user: "좌우 검은 띠도 없애게 카메라 배치 다시 짜줘"; design Research/camera-169-20261206/design.md).
    //  The battle view keeps its vertical scale: the 1280 x 800 frame is fitted to the window height (LetterboxMatrix, unchanged), and a window
    //  wider than 16:10 shows MORE of the map left and right instead of black pillar bars -- the original client's wide mode also keeps its
    //  600 rows and widens the view (800 x 600 -> 1067 x 600). Windows narrower than 16:10 keep the width fit (top / bottom bars).
    //  The camera never shows past a map's edge (the original private room stops at the map's right edge: TownTravelRules, user-reference/12.webp):
    //   - follow cameras (Nabel source arenas, the dragons' wide maps) clamp with the window's half width (ViewHalfW) instead of 640, and
    //     centre when the map is narrower than the view;
    //   - fixed-camera rooms keep their scale (round 2, user 2026-12-06: "조금 더 넓게 보는게 좋아보여" -- no zoom). Their map pictures are
    //     composed wider from the original .map data (Tools/ComposeBakalRaidMap.py PAD: the map's own placements outside its tile width and its
    //     tile columns continued with their own period), cut to the extent the original art covers, and the camera pans sideways inside that
    //     extent (RoomPan, like the original camera stopping at a map edge) when the window is wider than the old 1280 frame;
    //   - whatever the original art still cannot cover keeps the black bars, now only outside the map (DrawFrameBars).
    //   - full-screen cinematic pictures authored for the 1280 x 720 band (16:9) are scaled to the window (CinemaCoverMatrix): a 16:9 picture on
    //     a 16:9 window, as the original's 16:9 mode fills its 1067 x 600 screen.
    public sealed partial class RaidDemoApp
    {
        // the window's width in frame px at the frame's scale (800 rows): 1280 at 16:10 or narrower, 1422 at 16:9, 1896 at 21:9
        internal static float WindowViewW
        {
            get
            {
                int h = Mathf.Max(1, Screen.height);
                return Mathf.Max(1280f, 800f * Screen.width / h);
            }
        }
        internal static float ViewHalfW => WindowViewW * .5f;

        // the camera follows the local player (and clamps itself to the map): no pan there
        bool FollowCameraRoom => sim != null
            && (sim.IsNabel ? NabelSourceArena && (sim.NabelMechanicKind != 9 || sim.AnimaRoomActive)
                : sim.InDragonBossRoom || sim.IsTraining && sim.TrainingMapIndex != 0 || sim.IsErgon); // 2026-12-09 the raid training maps follow the player; 2026-12-11 깨어난 숲 (극) too

        float roomPan;
        int roomPanFrame = -1;

        // once per frame (first asked in LateUpdate by BattleViewMatrix, then by DrawGame in OnGUI): both use the same value
        float RoomPan
        {
            get
            {
                if (roomPanFrame != Time.frameCount)
                {
                    roomPanFrame = Time.frameCount;
                    roomPan = ComputeRoomPan();
                }

                return roomPan;
            }
        }

        // Horizontal frame-px shift of a fixed-camera room so the window shows only the map picture's extent: centred on the old frame (x 640) when
        //  the picture allows, otherwise moved toward the side that has original art; a picture narrower than the window is centred (bars outside).
        //  The Nabel rooms' zoom about (640, 400) comes after the pan (screen x = 640 + pan + zoom (x - 640)). The old 1280 frame stays in view.
        float ComputeRoomPan()
        {
            if (sim == null || FollowCameraRoom)
            {
                return 0f;
            }

            float hv = ViewHalfW;

            if (hv <= 640.5f)
            {
                return 0f;
            }

            float l, r;

            if (!FloorSpanAtRest(FloorPickNow(), out l, out r))
            {
                return 0f;
            }

            float z = sim.IsNabel ? NabelCombatZoom : 1f; // the zoom about (640, 400) the Nabel stage / field rooms already have
            float hw = hv / z, centre = r - l >= hw * 2f ? Mathf.Clamp(640f, l + hw, r - hw) : (l + r) * .5f;
            return Mathf.Clamp((640f - centre) * z, 640f - hv, hv - 640f);
        }

        static Matrix4x4 RoomPanMatrix(float pan) => Matrix4x4.Translate(new Vector3(pan, 0, 0));

        // DrawGame: the battle view's world matrix starts with the pan (then the Nabel / dragon camera)
        void ApplyRoomPan()
        {
            float pan = RoomPan;

            if (Mathf.Abs(pan) > .01f)
            {
                GUI.matrix = GUI.matrix * RoomPanMatrix(pan);
            }
        }

        // A full-screen cinematic picture authored for the 1280 x 720 band with its top at pictureTop (frame px), scaled about the window's middle so
        //  it covers a window wider than 16:10 (16:9: x 1.111, the picture exactly fills the 1422 x 800 window; 21:9 crops top and bottom).
        //  16:10 and narrower: identity. Marks the frame so DrawFrameBars leaves the window's sides open.
        int cinemaCoverFrame = -1;

        Matrix4x4 CinemaCoverMatrix(float pictureTop)
        {
            float s = WindowViewW / 1280f;

            if (s <= 1.0001f)
            {
                return Matrix4x4.identity;
            }

            cinemaCoverFrame = Time.frameCount;
            float c = pictureTop + 360f, py = (400f - s * c) / (1f - s); // the picture's middle row lands on the frame's middle row 400
            var pivot = new Vector3(640f, py, 0);
            return Matrix4x4.TRS(
                pivot,
                Quaternion.identity,
                new Vector3(s, s, 1)) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        }
        bool CinemaCoverThisFrame => cinemaCoverFrame == Time.frameCount;

        // x span (frame px, no camera, no shake) of the floor's map pictures: Screen layers by their rect, World layers through the default projection
        bool FloorSpanAtRest(FloorPick pick, out float l, out float r)
        {
            l = float.MaxValue;
            r = float.MinValue;
            var layers = FloorLayers(pick.Key);

            if (layers == null)
            {
                return false;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];

                if (layer.kind != MapLayerKind.Texture || layer.onlyIfPreviousMissing)
                {
                    continue;
                }

                float x = layer.anchor == MapLayerAnchor.World ? 640f + layer.anchorWorld.x * 56f + layer.offset.x : layer.offset.x;
                l = Mathf.Min(l, x);
                r = Mathf.Max(r, x + layer.size.x);
            }

            return r > l;
        }

        // screen px span of the floor's map pictures this frame (camera, fit and shake included); false = no floor drawn this frame
        bool FloorSpanOnScreen(out float x0, out float x1)
        {
            x0 = 0;
            x1 = Screen.width;

            if (!inGame || sim == null || floorLastDrawFrame != Time.frameCount)
            {
                return false;
            }

            var layers = FloorLayers(FloorPickNow().Key);

            if (layers == null)
            {
                return false;
            }

            var m = BattleViewMatrix();
            var ctx = FloorContext();
            float a = float.MaxValue, b = float.MinValue;

            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];

                if (layer.kind != MapLayerKind.Texture || layer.onlyIfPreviousMissing)
                {
                    continue;
                }

                var rect = MapLayerMath.ResolveRect(layer, ctx);
                float p = m.MultiplyPoint3x4(new Vector3(
                    rect.xMin,
                    rect.center.y,
                    0)).x,
                    q = m.MultiplyPoint3x4(new Vector3(rect.xMax, rect.center.y, 0)).x;
                a = Mathf.Min(a, Mathf.Min(p, q));
                b = Mathf.Max(b, Mathf.Max(p, q));
            }

            if (b <= a)
            {
                return false;
            }

            x0 = Mathf.Clamp(a, 0, Screen.width);
            x1 = Mathf.Clamp(b, 0, Screen.width);
            return true;
        }

        // a BakalRaidMaps centre view (Tools/ComposeBakalRoute.py FULL_VIEW: the whole composed width, map centre = x 640) as the floor asset places it
        static Rect CentredMapRect(Texture2D t)
        {
            float w = t != null ? Mathf.Max(1280f, t.width) : 1280f;
            return new Rect(640f - w * .5f, 0, w, 720);
        }

        // r grown to also cover the whole window, in the space of the current GUI.matrix (scale + translate only; otherwise r)
        internal static Rect CoverWindow(Rect r)
        {
            var m = GUI.matrix;
            float sx = m.m00, sy = m.m11;

            if (sx <= 1e-6f || sy <= 1e-6f || Mathf.Abs(m.m01) > 1e-6f || Mathf.Abs(m.m10) > 1e-6f)
            {
                return r;
            }

            float x0 = (0f - m.m03) / sx - 1f,
                x1 = (Screen.width - m.m03) / sx + 1f,
                y0 = (0f - m.m13) / sy - 1f,
                y1 = (Screen.height - m.m13) / sy + 1f;
            return Rect.MinMaxRect(Mathf.Min(r.xMin, x0), Mathf.Min(r.yMin, y0), Mathf.Max(r.xMax, x1), Mathf.Max(r.yMax, y1));
        }

        // Full-width overlays (fades, flashes, dims) were written as Rect(0, y, 1280, h): such a rect is widened to the window's edges in the space of
        //  the current GUI.matrix (camera / fit included). Other rects are returned unchanged. Matrices with rotation or shear are left alone.
        internal static Rect WideRect(Rect r)
        {
            if (r.xMin > .5f || r.xMax < 1279.5f)
            {
                return r;
            }

            var m = GUI.matrix;
            float sx = m.m00;

            if (sx <= 1e-6f || Mathf.Abs(m.m01) > 1e-6f || Mathf.Abs(m.m10) > 1e-6f)
            {
                return r;
            }

            float a = (0f - m.m03) / sx - 1f, b = (Screen.width - m.m03) / sx + 1f;
            return Rect.MinMaxRect(Mathf.Min(r.xMin, a), r.yMin, Mathf.Max(r.xMax, b), r.yMax);
        }
        // ---------------- QA only: periodic raid captures (2026-12-06 16:9 round 2) ----------------
        //  PROJECT_DAWN_QA_SHOT_EVERY=<seconds> (client env, default off): one capture every N real seconds in the raid -> qa-every-NNN-tTICK.png, with a
        //  [QA_SHOT] line naming the state on screen (intro / phase transition / boss phase / floor key), so the scenes the per-state QA captures do not
        //  cover (Bakal intro, phase-1 3 x 3 rooms, phase transitions, field rooms) can be checked at every window size.
        static readonly float QaShotEvery = ReadQaShotEvery();

        static float ReadQaShotEvery()
        {
            float v;
            return float.TryParse(
                System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_SHOT_EVERY"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out v)
                && v >= .5f
                ? v
                : 0f;
        }
        float qaShotNext = -1;
        int qaShotCount;

        string QaFloorName()
        {
            var p = FloorPickNow();
            return p.Kind + "-" + (p.Key ?? "none");
        }

        void QaPeriodicCapture()
        {
            if (QaShotEvery <= 0 || sim == null || !AtRaid || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float now = Time.unscaledTime;

            if (qaShotNext < 0)
            {
                qaShotNext = now + QaShotEvery;
                return;
            }

            if (now < qaShotNext)
            {
                return;
            }

            qaShotNext = now + QaShotEvery;
            string name = "qa-every-" + (qaShotCount++).ToString("000") + "-t" + sim.TickIndex + ".png";
            Capture(name);
            Debug.Log("[QA_SHOT] " + name + " nabel=" + sim.IsNabel + " intro=" + sim.IntroActive + " transition=" + sim.PhaseTransitionActive + " phase=" + sim.Boss.Phase + " floor=" + QaFloorName() + " pan=" + RoomPan.ToString("0.0") + " viewW=" + WindowViewW.ToString("0"));
        }
    }
}
