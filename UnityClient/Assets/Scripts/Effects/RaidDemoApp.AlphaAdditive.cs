using ProjectDawn.View;
using System;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Alpha-weighted additive blend for original DodgeFront / linear-dodge layers (Anima slash, Muse original,
        // Nabel rewards, simple warning). The shader lives in Resources/Shaders (moved out of the removed mobile folder).
        Material museAlphaAdditive;

        bool DrawAlphaAdditiveFrame(BkEffect effect, Sheet sheet, int row, Vector2 point, float scale, int facing, Color color)
        {
            if (!ProjectDawn.View.WorldDraw.Painting)
            {
                return true;
            }

            if (museAlphaAdditive == null)
            {
                var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                if (shader != null)
                {
                    museAlphaAdditive = new Material(shader);
                }
            }

            if (museAlphaAdditive == null)
            {
                return false;
            }

            var saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), point);
            }

            var r = sheet.Rows;
            var screen = new Rect(
                point.x + (r[row + 5] - effect.anchor[0]) * scale,
                point.y + (r[row + 6] - effect.anchor[1]) * scale,
                r[row + 3] * scale,
                r[row + 4] * scale);
            var uv = new Rect(
                r[row + 1] / (float)sheet.Width,
                1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                r[row + 3] / (float)sheet.Width,
                r[row + 4] / (float)sheet.Height);
            // Source DodgeFront retains very low alpha on brightly colored pixels.
            // Dawn additive presentation must weight RGB by that alpha, not erase it.
            WorldDraw.DrawTexture(screen, sheet.Texture, uv, 0, 0, 0, 0, color, museAlphaAdditive);
            GUI.matrix = saved;
            return true;
        }

        // 2026-12-01 avatar layer row: an "add" layer (weapon glow outline, Tools/ApplyJobWeaponDepth.py) is drawn additively (black adds
        //  nothing), every other layer with DrawRow. Same rect / uv as DrawRow; GUI.matrix (facing flip, scale) applies to both.
        void DrawLayerRow(BkLayer layer, Sheet sheet, int row, Vector2 at, float originX, float originY, float scale, Color color)
        {
            if (layer == null || !layer.add)
            {
                if (nenHslActive && sheet.Texture != null)
                { // 환영폭쇄 illusion body: HSLCOLOURIZE (RaidDemoApp.NenIllusionBody.cs)
                    int[] q = sheet.Rows;
                    float qw = q[row + 3], qh = q[row + 4];
                    var qs = new Rect(at.x + (q[row + 5] - originX) * scale, at.y + (q[row + 6] - originY) * scale, qw * scale, qh * scale);
                    var qu = new Rect(
                        q[row + 1] / (float)sheet.Width,
                        1f - (q[row + 2] + qh) / sheet.Height,
                        qw / sheet.Width,
                        qh / sheet.Height);

                    if (DrawHslSprite(qs, sheet.Texture, qu, color))
                    {
                        return;
                    }
                }

                DrawRow(sheet, row, at, originX, originY, scale, color);
                return;
            }

            if (sheet.Texture == null || !ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            if (museAlphaAdditive == null)
            {
                var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                if (shader != null)
                {
                    museAlphaAdditive = new Material(shader);
                }
            }

            if (museAlphaAdditive == null)
            {
                return; // never fall back to normal alpha: that is the black border
            }

            int[] r = sheet.Rows;
            float w = r[row + 3], h = r[row + 4];
            var screen = new Rect(at.x + (r[row + 5] - originX) * scale, at.y + (r[row + 6] - originY) * scale, w * scale, h * scale);
            var uv = new Rect(r[row + 1] / (float)sheet.Width, 1f - (r[row + 2] + h) / sheet.Height, w / sheet.Width, h / sheet.Height);
            color.a *= drawAlphaScale;
            WorldDraw.DrawTexture(screen, sheet.Texture, uv, 0, 0, 0, 0, color, museAlphaAdditive);
        }

        // Muse skill tracks are drawn only from the PC original stages (MuseOriginal). There is no mobile fallback any more.
        bool DrawMuseTrack(SkillTrack track, float age, Vector2 foot, bool behind)
        {
            return DrawMuseOriginalTrack(track, age, foot, behind);
        }
    }
}
