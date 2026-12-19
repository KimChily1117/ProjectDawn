using UnityEngine;
namespace DnfRaidDemo
{
    // v72 (user): DNF-style damage presentation. Numbers use the shared display scale (DnfStats.NumberScale: HP and
    // damage both x10000, so a shown hit drains the bar by exactly what it says). Critical rolls use the character
    // sheet's crit chance (orange glyphs). Big hits (>= MaxEffectAt) play the original MAX DAMAGE art
    // (damagefontskin/maxdamage.img nebula + class emblem) behind an enlarged number. Glyphs: damagefont00.img.
    public static class DnfDamageFormula
    {
        public const long MaxEffectAt = 9999999L; // original max plate value
        public static uint Roll(CombatEvent e)
        {
            unchecked
            {
                uint h = 2166136261;
                string k = string.IsNullOrEmpty(e.FeedbackKey)
                    ? (e.SourceId + "/" + e.Value.ToString("R") + "/" + e.Position.x.ToString("R"))
                    : e.FeedbackKey;

                foreach (char c in k)
                {
                    h ^= c;
                    h *= 16777619;
                }

                return h;
            }
        }

        public static long Display(float simDamage, CharacterJob job, uint roll, out bool crit)
        {
            crit = roll % 1000 < DnfStats.CritChance(DnfStats.For(job)) * 10;
            return System.Math.Max(1, DnfStats.ScaledDamage(simDamage)); // 2026-11-20 original damage points
        }
    }

    public sealed partial class RaidDemoApp
    {
        Sheet dmgFont, dmgMax;
        bool dmgLoaded;

        void LoadDamageFont()
        {
            if (dmgLoaded)
            {
                return;
            }

            dmgLoaded = true;
            var doc = Resources.Load<TextAsset>("DamageFont/manifest");

            if (doc == null)
            {
                return;
            }

            foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
            {
                var s = GetSheet(e.resource, e.width, e.height, e.frames);

                if (e.id == "dmg_font")
                {
                    dmgFont = s;
                }
                else if (e.id == "dmg_max")
                {
                    dmgMax = s;
                }
            }
        }

        float GlyphWidth(Sheet s, int frame, float scale)
        {
            int row;
            return s.ByFrame.TryGetValue(frame, out row) ? (s.Rows[row + 3] - 3) * scale : 0;
        }

        void Glyph(Sheet s, int frame, Vector2 at, float scale, Color tint)
        {
            int row;

            if (s.ByFrame.TryGetValue(frame, out row))
            {
                DrawRow(s, row, at, 0, 0, scale, tint);
            }
        }

        void GlyphCentered(Sheet s, int frame, Vector2 centre, float scale, Color tint)
        {
            int row;

            if (!s.ByFrame.TryGetValue(frame, out row))
            {
                return;
            }

            DrawRow(s, row, centre - new Vector2(s.Rows[row + 3], s.Rows[row + 4]) * scale * .5f, 0, 0, scale, tint);
        }

        bool DrawInflatedDamage(CombatEvent e, Vector2 point)
        {
            LoadDamageFont();

            if (dmgFont == null || dmgFont.Texture == null)
            {
                return false;
            }

            bool taken = e.TargetId >= 0;
            bool personal = e.SourceId == net.LocalPlayerId && !taken;
            var src = PlayerById(taken ? e.TargetId : e.SourceId);
            var job = src != null ? src.Job : CharacterJob.Berserker;
            uint roll = DnfDamageFormula.Roll(e);
            bool crit = false;
            long shown = taken ? System.Math.Max(1, DnfStats.Scaled(e.Value)) : DnfDamageFormula.Display(e.Value, job, roll, out crit);

            if (taken)
            {
                crit = false;
            }

            bool max = !taken && shown >= DnfDamageFormula.MaxEffectAt;

            if (max)
            {
                shown = DnfDamageFormula.MaxEffectAt;
            }

            if (!taken)
            {
                point = ScreenPoint(ContactWorld(e));
            }

            float life = max ? 1.5f : 1.15f;

            if (e.Age > life)
            {
                return true;
            }

            float pop = 1 + (max ? .7f : .45f) * Mathf.Clamp01(1 - e.Age / .14f);
            float baseScale = taken ? 1.7f : max ? (personal ? 3.6f : 2.6f) : personal ? (crit ? 2.7f : 2.3f) : (crit ? 1.85f : 1.6f);
            float scale = baseScale * pop;
            // Spread simultaneous numbers over lanes so a burst of hits fills the screen instead of stacking.
            float laneX = ((int)(roll % 7) - 3) * 38, laneY = ((int)((roll >> 4) % 5)) * -34;
            float rise = e.Age * (max ? 40 : 70);
            float alpha = Mathf.Clamp01((life - e.Age) / .35f) * (personal || taken ? 1 : .85f);
            var tint = new Color(1, 1, 1, alpha);

            if (max)
            {
                // damagefont00.img max plates: 71/73 burst behind 70/72 "9999999" (own hits orange, party hits yellow).
                var c = point + new Vector2(laneX, -165 + laneY - rise);
                float ms = (personal ? 1.55f : 1.05f) * pop;
                GlyphCentered(dmgFont, personal ? 71 : 73, c, ms, tint);
                GlyphCentered(dmgFont, personal ? 70 : 72, c, ms * 1.12f, tint);
                return true;
            }

            string number = shown.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int first = taken ? 40 : crit ? 10 : 0;
            float width = 0;

            foreach (char ch in number)
            {
                width += GlyphWidth(dmgFont, first + ch - '0', scale);
            }

            var at = new Vector2(point.x - width * .5f + laneX, point.y - 170 + laneY - rise);

            // Critical hits keep the original orange glyphs with a soft dark rim for legibility on bright VFX.
            foreach (char ch in number)
            {
                int f = first + ch - '0';
                Glyph(dmgFont, f, at, scale, tint);
                at.x += GlyphWidth(dmgFont, f, scale);
            }

            return true;
        }
    }
}
