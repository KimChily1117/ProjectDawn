using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-11 깨어난 숲 (극) client side outside the boss presenter (as Raid/Bakal/RaidDemoApp.BakalSkasa.cs keeps the dragon camera):
    //  the follow camera of the Ergon maps. Floor = FloorView.PickFloor (FloorKeys.Ergon -> Resources/DungeonMaps/ergon.asset),
    //  boss body = Bosses/Ergon/ErgonPresenter.cs, HUD = the common uGUI boss bar (UiHud: name / face 2415), music = Sound.cs.
    public sealed partial class RaidDemoApp
    {
        // ---------------- the room camera ----------------
        // 2026-12-12 the original follow camera (user: "원본처럼 가자 컨텐츠마다 다른거니깐"; spec Research/ergon-extreme-20261211/p2s2/CAMERA-SPEC.md
        //  100012217 sun, 100012655 / 100012656 shift) have no camera tags, [extended fullview], 1568 x 600 with a 2-row extension (picture map y
        //  -240 .. 600), so they share one rule:
        //   - the original 800 x 600 screen (wide 1067 x 600) fills the 800-row frame: s = 800 / 600, the view is W = WindowViewW / s map px wide
        //     (1067 at 16:9, 960 at 16:10). This overrides, for Ergon, the 12-06 rule "fixed-camera rooms are not zoomed" (user decision 12-12).
        //     how far the local player is outside it, at once (no smoothing -- the old exp(-8 dt) x smoothing was not original and is gone).
        //   - frame x = left of window + (map x - L) s, frame y = (map y + 240 - T) s. The +240 is read from the data and one video frame (미확인 in
        //  PROJECT RULE (미확인 in the engine): the first frame of a map (entry, the phase-1 -> phase-2 move, moon <-> sun) places the player at the
        //   dead zone's centre (screen x W / 2, y 440) and then clamps; a boss camera move (BossViews.CameraOverride) puts its focus at that same
        //   point, mixed with the follow position by its weight, then clamped by the same L / T limits.
        //  2026-12-12 stage 4 (p2s4/CAMZOOM-SPEC.md 1-1 / 1-2 / 4): the camera object's zoom z (mixed 1 -> z by the same weight) is applied on top
        //   limits widen by P (1 - 1/z) on the low side and (W - P) (1 - 1/z) on the high side (narrow for z < 1; high < low -> high = low).
        //   Whether the original's manager tree product plays the 4/3 role is 미확인 (spec 5).
        //  The world draws (GUI band, floor / actor GameObjects via BattleViewMatrix) all go through this matrix; the HUD is drawn after DrawGame
        //  restores battleView, so it stays in screen px.
        internal const float ErgonCamScale = 800f / 600f;
        const float ErgonCamPictureTop = 240f, // map y of the screen's top when T = 0 is -240 (2 extension rows x [img pos] 120)
            ErgonCamTMax = 240f,
            ErgonCamDzX0 = 350f, ErgonCamDzX1 = 450f, ErgonCamDzY0 = 160f, ErgonCamDzY1 = 240f;

        float ergonCamL, ergonCamT; // the follow state (map px), without a boss camera move
        float ergonCamOutL, ergonCamOutT; // what this frame shows
        float ergonCamOutZ = 1f, ergonCamPivotX, ergonCamPivotY; // 2026-12-12 stage 4: the camera object zoom and its unzoomed-screen pivot
        int ergonCamFrame = -1;
        DragonGeo ergonCamGeo; // the map the follow state belongs to: another map -> the first frame again
        RaidSimulation ergonCamSim;

        // the view width in map px (the original screen width: 800, wide 1067)
        static float ErgonCamViewW => WindowViewW / ErgonCamScale;

        void ErgonCamClamp(DragonGeo g, float w, ref float l, ref float t)
        {
            l = g.MapW >= w ? Mathf.Clamp(l, 0f, g.MapW - w) : (g.MapW - w) * .5f;
            t = Mathf.Clamp(t, 0f, ErgonCamTMax);
        }

        void ErgonCamUpdate()
        {
            var g = sim.ErgonRoomGeo;
            float w = ErgonCamViewW, wide = (w - 800f) * .5f;
            var me = sim.Players.Count > 0 ? sim.Players[Mathf.Clamp(net != null ? net.LocalPlayerId : 0, 0, sim.Players.Count - 1)] : null;
            var p = me != null ? (Vector2)DragonRules.Px(g, me.Position) : new Vector2(g.MapW * .5f, (g.MinY + g.MaxY) * .5f);

            if (ergonCamGeo != g || ergonCamSim != sim)
            {
                ergonCamGeo = g;
                ergonCamSim = sim;
                ergonCamL = p.x - w * .5f;
                ergonCamT = p.y - (ErgonCamDzY0 + ErgonCamDzY1) * .5f;
            }

            float sx = p.x - ergonCamL, sy = p.y - ergonCamT;

            if (sx < ErgonCamDzX0 + wide)
            {
                ergonCamL += sx - (ErgonCamDzX0 + wide);
            }
            else if (sx > ErgonCamDzX1 + wide)
            {
                ergonCamL += sx - (ErgonCamDzX1 + wide);
            }

            if (sy < ErgonCamDzY0)
            {
                ergonCamT += sy - ErgonCamDzY0;
            }
            else if (sy > ErgonCamDzY1)
            {
                ergonCamT += sy - ErgonCamDzY1;
            }

            ErgonCamClamp(g, w, ref ergonCamL, ref ergonCamT);
            ergonCamOutL = ergonCamL;
            ergonCamOutT = ergonCamT;
            ergonCamOutZ = 1f;

            // a boss camera move (BossPresenterBase.CameraOverride; Ergon Incoming_Extreme [ZOOM IT PLUS], ErgonPresenter.Cinematic.cs)
            Vector2 focus;
            float weight, zoom;

            if (BossViews.CameraOverride(out focus, out weight, out zoom) && weight > 0f)
            {
                float k = Mathf.Clamp01(weight),
                    fl = focus.x - w * .5f,
                    ft = focus.y - (ErgonCamDzY0 + ErgonCamDzY1) * .5f;
                float z = Mathf.Lerp(1f, Mathf.Clamp(zoom, .7f, 30f), k);
                ErgonCamClamp(g, w, ref fl, ref ft);
                ergonCamOutL = Mathf.Lerp(ergonCamL, fl, k);
                ergonCamOutT = Mathf.Lerp(ergonCamT, ft, k);

                if (Mathf.Abs(z - 1f) > .0001f)
                {
                    ergonCamOutZ = z;
                    ergonCamPivotX = focus.x - ergonCamOutL;
                    ergonCamPivotY = focus.y - ergonCamOutT;
                    ErgonCamClampZoom(g, w, z, ergonCamPivotX, ergonCamPivotY, ref ergonCamOutL, ref ergonCamOutT);
                    ergonCamPivotX = focus.x - ergonCamOutL;
                    ergonCamPivotY = focus.y - ergonCamOutT;
                }
            }
        }

        void ErgonCamClampZoom(DragonGeo g, float w, float z, float px, float py, ref float l, ref float t)
        {
            float m = 1f - 1f / z;
            float lMin = -px * m, lMax = Mathf.Max(0f, g.MapW - w) + (w - px) * m;
            float tMin = -py * m, tMax = ErgonCamTMax + (600f - py) * m;
            l = Mathf.Clamp(l, lMin, Mathf.Max(lMin, lMax));
            t = Mathf.Clamp(t, tMin, Mathf.Max(tMin, tMax));
        }

        Matrix4x4 ErgonCameraMatrix(Matrix4x4 current)
        {
            var g = sim.ErgonRoomGeo;

            if (ergonCamFrame != Time.frameCount)
            {
                ergonCamFrame = Time.frameCount;
                ErgonCamUpdate();
            }

            // the world is drawn at ScreenPoint: frame u = map x + 640 - CentreX, v = map y + 565 - CentreY (Ergon: 1:1, no path projection).
            //  Wanted: frame x = (640 - ViewHalfW) + s (map x - L), frame y = s (map y + 240 - T).
            //  2026-12-12 stage 4: with the object zoom z around the pivot P (unzoomed screen px): unzoomed u -> P + (u - P) z.
            float s = ErgonCamScale, z = ergonCamOutZ, pu = ergonCamPivotX, pv = ergonCamPivotY;
            return current * Matrix4x4.TRS(
                new Vector3(
                    640f - ViewHalfW + s * (pu * (1f - z) + z * (g.CentreX - 640f - ergonCamOutL)),
                    s * (pv * (1f - z) + z * (g.CentreY - 565f + ErgonCamPictureTop - ergonCamOutT)),
                    0),
                Quaternion.identity,
                new Vector3(s * z, s * z, 1));
        }
    }
}
