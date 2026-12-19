using UnityEngine;
namespace DnfRaidDemo
{
    // v192h: world geometry is measured in map px (game coordinates), never as the difference of two screen points.
    //  Every room maps one world unit to 56 map px across and 32 map px deep (EldirPx / Anima2Px / NabelArena.ToWorld), and
    //  ScreenPoint draws map x 1:1 and map y with WorldScreenY / 32 (1 in every room today; 2 in the old path projection).
    //  Rules: lengths, angles and heights (z) are computed here; the projection is applied once, by ScreenAt for points and by
    //  MapSpace for anything drawn along a direction. UI (text, chat, HUD numbers) stays in screen px.
    public sealed partial class RaidDemoApp
    {
        // screen px per map px down the screen (ScreenPoint's projection)
        float MapFitY => WorldScreenY / 32f;

        // a world point lifted by z map px, projected
        Vector2 ScreenAt(Vector2 world, float z) => ScreenPoint(world) - new Vector2(0, z * MapFitY);

        // map px relative to the world origin, screen orientation (y down), z lifting up: the engine's screen position
        static Vector2 MapPx(Vector2 world, float z) => new Vector2(world.x * 56f, -world.y * 32f - z);

        // distance and direction (screen degrees, y down) between two lifted world points, in map px
        static float MapLen(Vector2 from, float fromZ, Vector2 to, float toZ, out float deg)
        {
            var d = MapPx(to, toZ) - MapPx(from, fromZ);
            deg = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            return d.magnitude;
        }

        static float MapDeg(Vector2 mapDelta) => Mathf.Atan2(mapDelta.y, mapDelta.x) * Mathf.Rad2Deg;

        // draw in map px around a projected anchor: until the returned matrix is restored, offsets from 'anchor' are map px
        Matrix4x4 MapSpace(Vector2 anchor)
        {
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(
                anchor,
                Quaternion.identity,
                Vector3.one) * Matrix4x4.Scale(new Vector3(1, MapFitY, 1)) * Matrix4x4.TRS(
                -(Vector3)anchor,
                Quaternion.identity,
                Vector3.one);
            return saved;
        }
    }
}
