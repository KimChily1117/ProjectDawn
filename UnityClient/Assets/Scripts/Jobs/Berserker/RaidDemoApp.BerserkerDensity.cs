using ProjectDawn.View;
using System;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // User-directed visual cover. Never changes hit boxes, damage or Muse rendering.
        static bool DenseBerserkerFx(string id) => id != null && id.StartsWith("bk_", StringComparison.Ordinal)
            && !id.EndsWith("_body", StringComparison.Ordinal) && id != "bk_outrage_sword";

        static float BerserkerFxSize(string id) => DenseBerserkerFx(id) ? 1.2f : 1f;

        static float ExistingForegroundSize(SkillId id) => id == SkillId.Rage || id == SkillId.BloodSnatch || id == SkillId.GoreCross
            ? 1.55f
            : 1f;
        // Scoped to skill/zone draws, never actor bodies, HUD, boss hazards or hit rules.
        float partySkillOpacity = 1f;
        bool renderingRemoteSkill;
        Material berserkerDensity;

        void DrawBerserkerDensity(string id, Texture texture, Rect screen, Rect uv, Color color, int sourceMode)
        {
            if (renderingRemoteSkill || !DenseBerserkerFx(id) || !ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            if (berserkerDensity == null)
            {
                var shader = Resources.Load<Shader>("Shaders/DenseCover");

                if (shader != null)
                {
                    berserkerDensity = new Material(shader);
                }
            }

            if (berserkerDensity == null)
            {
                return;
            }

            berserkerDensity.SetFloat("_SourceMode", sourceMode);
            WorldDraw.DrawTexture(screen, texture, uv, 0, 0, 0, 0, color, berserkerDensity);
        }

        void DrawDenseBerserkerRow(string id, Sheet sheet, int row, Vector2 point, float ox, float oy, float scale, Color color)
        {
            var r = sheet.Rows;
            float w = r[row + 3], h = r[row + 4];
            DrawBerserkerDensity(id, sheet.Texture, new Rect(
                point.x + (r[row + 5] - ox) * scale,
                point.y + (r[row + 6] - oy) * scale,
                w * scale,
                h * scale),
                new Rect(
                    r[row + 1] / (float)sheet.Width,
                    1f - (r[row + 2] + h) / sheet.Height,
                    w / sheet.Width,
                    h / sheet.Height), color, 0);
        }
    }
}
