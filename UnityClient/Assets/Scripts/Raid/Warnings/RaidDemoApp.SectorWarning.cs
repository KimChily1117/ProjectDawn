using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly System.Collections.Generic.Queue<string> sectorMasks = new System.Collections.Generic.Queue<string>();

        Texture2D SectorMask(float degrees, float rotation = 0)
        {
            string key = "sector-mask-" + degrees.ToString(
                "R",
                System.Globalization.CultureInfo.InvariantCulture) + "-" + rotation.ToString(
                    "R",
                    System.Globalization.CultureInfo.InvariantCulture);

            if (textures.TryGetValue(key, out var found))
            {
                return found;
            }

            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color[n * n];
            float half = degrees * Mathf.Deg2Rad * .5f, cs = Mathf.Cos(rotation * Mathf.Deg2Rad), sn = Mathf.Sin(rotation * Mathf.Deg2Rad);

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float forward = dx * cs + dy * sn, side = -dx * sn + dy * cs;
                    float edge = forward * Mathf.Sin(half) - Mathf.Abs(side) * Mathf.Cos(half);
                    pixels[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01((1 - r) * n * .5f) * Mathf.Clamp01(edge * n * .5f));
                }
            }

            t.SetPixels(pixels);
            t.Apply();
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            textures[key] = t;
            sectorMasks.Enqueue(key);

            if (sectorMasks.Count > 32)
            {
                string old = sectorMasks.Dequeue();
                Destroy(textures[old]);
                textures.Remove(old);
            }

            return t;
        }

        void SectorLine(Vector2 a, Vector2 b, Color color, float width)
        {
            Vector2 delta = b - a;
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(
                new Vector3(a.x, a.y, 0),
                Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg),
                Vector3.one);
            Fill(new Rect(0, -width * .5f, delta.magnitude, width), color);
            GUI.matrix = saved;
        }

        void ClippedSectorLine(Vector2 a, Vector2 b, Rect clip, Color color, float width)
        {
            Vector2 d = b - a;
            float lo = 0, hi = 1;

            if (!SectorClip(-d.x, a.x - clip.xMin, ref lo, ref hi) || !SectorClip(d.x, clip.xMax - a.x, ref lo, ref hi) ||
               !SectorClip(-d.y, a.y - clip.yMin, ref lo, ref hi) || !SectorClip(d.y, clip.yMax - a.y, ref lo, ref hi))
            {
                return;
            }

            SectorLine(a + d * lo, a + d * hi, color, width);
        }

        static bool SectorClip(float p, float q, ref float lo, ref float hi)
        {
            if (Mathf.Abs(p) < .00001f)
            {
                return q >= 0;
            }

            float r = q / p;

            if (p < 0)
            {
                if (r > hi)
                {
                    return false;
                }

                lo = Mathf.Max(lo, r);
            }
            else
            {
                if (r < lo)
                {
                    return false;
                }

                hi = Mathf.Min(hi, r);
            }

            return true;
        }

        void SectorFill(Texture2D mask, Rect rect, Rect clip, Color color)
        {
            float x = Mathf.Max(
                rect.xMin,
                clip.xMin),
                y = Mathf.Max(rect.yMin, clip.yMin),
                right = Mathf.Min(rect.xMax, clip.xMax),
                bottom = Mathf.Min(rect.yMax, clip.yMax);

            if (right <= x || bottom <= y || rect.width <= 0 || rect.height <= 0)
            {
                return;
            }

            GUI.color = color;
            WorldDraw.DrawTextureWithTexCoords(new Rect(x, y, right - x, bottom - y), mask,
                new Rect(
                    (x - rect.x) / rect.width,
                    1 - (bottom - rect.y) / rect.height,
                    (right - x) / rect.width,
                    (bottom - y) / rect.height));
            GUI.color = Color.white;
        }

        void DrawSectorWarning(AttackZone z)
        {
            float age = z.Age + PresentationExtrapolation();

            if (age < 0 || age > z.Telegraph + z.ActiveTime + z.Recovery)
            {
                return;
            }

            bool active = age >= z.Telegraph && age < z.Telegraph + z.ActiveTime;
            float progress = Mathf.Clamp01(age / Mathf.Max(.01f, z.Telegraph));
            float fade = age <= z.Telegraph + z.ActiveTime
                ? 1
                : Mathf.Clamp01(1 - (age - z.Telegraph - z.ActiveTime) / Mathf.Max(.01f, z.Recovery));
            // The warning is masked to the walkable arena and uses the exact world-space sector.
            Vector2 top = ScreenPoint(new Vector2(-9, 3)), bottom = ScreenPoint(new Vector2(9, -3));
            var clip = new Rect(top.x, top.y, bottom.x - top.x, bottom.y - top.y);
            Vector2 at = ScreenPoint(z.Center);
            var mask = SectorMask(z.AngleDegrees, z.RotationDegrees);
            // Draw in the same design coordinate plane as all other warnings. A nested
            // GUI group plus a negative-Y matrix clips/flips the texture on Unity IMGUI.
            SectorFill(
                mask,
                new Rect(at.x - z.Radius * 56, at.y - z.Radius * 32, z.Radius * 112, z.Radius * 64),
                clip,
                new Color(1, .04f, .035f, .08f * fade));
            float radius = z.Radius * progress;
            SectorFill(
                mask,
                new Rect(at.x - radius * 56, at.y - radius * 32, radius * 112, radius * 64),
                clip,
                new Color(1, active ? .35f : .08f, active ? .18f : .05f, (active ? .6f : .27f) * fade));
            Color edge = new Color(1, active ? .6f : .12f, active ? .3f : .08f, .95f * fade);
            Vector2 previous = Vector2.zero;

            for (int i = 0; i <= 48; i++)
            {
                float angle = (z.RotationDegrees - z.AngleDegrees * .5f + z.AngleDegrees * i / 48) * Mathf.Deg2Rad;
                Vector2 point = ScreenPoint(z.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * z.Radius);

                if (i == 0 || i == 48)
                {
                    ClippedSectorLine(at, point, clip, edge, active ? 3 : 2);
                }

                if (i > 0)
                {
                    ClippedSectorLine(previous, point, clip, edge, active ? 3 : 2);
                }

                previous = point;
            }
        }
    }
}
