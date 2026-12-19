using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-02 (user: "파티원들도 ... 버프 각성기들은 ... 번쩍이는 이펙트같은걸로 스킬 아이콘이 줄어드는 형식으로 남은 버프시간을 볼수있도록"):
    //  the buff awakening (Muse On the Stage / Finale; Apocalypse-type) buff in the buff row, drawn from ORIGINAL assets only:
    //   - the skill's own icon (SkillIcon.img, the [icon] of its .skl) at the status icon size 19 x 19 (status_icon.img frames are 20 x 20 at offset 2,2),
    //   - [buff icon ani] UI/Skill/Animation/status_icon_line.ani = Interface/status_icon_line.img frames 0..29, 70 ms each, LINEARDODGE, IMAGE POS 0 0
    //     (imported by Tools/ImportAwakeningBuffLine.py); its 49 x 49 frame has an 18 x 18 black hole at x 16..33, y 15..32, so the icon sits in the hole,
    //   - the remaining time with the raid buff window's own parts (RaidDemoApp.RaidBuff.cs): the xui's cool_time_gauge cover (Navigation.img Over 60)
    //     cut to the share still to go, and the TimeSmall digits (seconds) over the icon.
    //  MuseBuffs.AwakeningUntil (copied for every party member by DawnRaidTransport.ConfirmedMuseBuffs).
    public sealed partial class RaidDemoApp
    {
        bool awBuffArtLoaded;
        int awBuffTotalTicks = 1500, awBuffUntilSeen;

        void LoadAwakeningBuffArt()
        {
            if (awBuffArtLoaded)
            {
                return;
            }

            awBuffArtLoaded = true;
            LoadRaidBuffArt();
            var doc = Resources.Load<TextAsset>("AwakeningBuffLine/manifest");

            if (doc != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }
        }

        // x = left edge of the 30 px cell; the row advances by the cell width
        void DrawAwakeningBuffIcon(ref float x, int untilTick)
        {
            DrawAwakeningBuffIconAt(ref x, untilTick, 549);
        }

        // phase 4.9: at the uGUI buff row's free cell (RaidDemoApp.UiHud.cs UhAwakeningCellFrame), scaled to the row's 19 px cell
        void DrawAwakeningBuffIconAt(ref float x, int untilTick, float y, float k)
        {
            var saved = GUI.matrix;
            var pivot = new Vector3(x + 15, y, 0);
            GUI.matrix = saved * Matrix4x4.Translate(pivot) * Matrix4x4.Scale(new Vector3(k, k, 1)) * Matrix4x4.Translate(-pivot);

            try
            {
                DrawAwakeningBuffIconAt(ref x, untilTick, y, false);
            }
            finally
            {
                GUI.matrix = saved;
            }
        }

        // digits: the TimeSmall seconds over the icon. 2026-12-06 (user: the red "3" / "28" badge on the 4th buff icon): off in the HUD buff row --
        //  the original row draws status icons only (left.xui buffCoolTimeDrawStartPos has no number control; the original HUD picture
        //  TutorialHUDSettings.img #3 shows four buff icons without digits); the digits belonged to the raid buff window (num_count).
        void DrawAwakeningBuffIconAt(ref float x, int untilTick, float y, bool digits = true)
        {
            int now = MuseBuffClock, left = untilTick - now;

            if (left <= 0)
            {
                awBuffUntilSeen = 0;
                return;
            }

            LoadAwakeningBuffArt();

            // total of this application = the length first seen (On the Stage 1500 ticks = 25 s, Finale 2100 = 35 s: MuseRules.StageTicks / FinaleTicks); an encore re-arms it
            if (untilTick > awBuffUntilSeen + 60 || awBuffUntilSeen == 0)
            {
                awBuffTotalTicks = Mathf.Max(left, 1);
            }

            awBuffUntilSeen = untilTick;
            var skill = awBuffTotalTicks >= (MuseRules.StageTicks + MuseRules.FinaleTicks) / 2
                ? SkillId.MuseFinale
                : SkillId.MuseOnTheStage;
            var icon = SkillIcon(SkillBook.Get(skill));
            var iconAt = new Vector2(x + 15, y);
            var rect = new Rect(iconAt.x, iconAt.y, 19, 19);

            if (icon != null)
            {
                WorldDraw.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
            }

            BkEffect e;

            if (fx.TryGetValue("abl_line", out e))
            {
                var sh = GetSheet(e.resource, e.width, e.height, e.frames);
                int row;

                if (sh.Texture != null && sh.ByFrame.TryGetValue((int)(Time.unscaledTime / .07f) % 30, out row))
                {
                    DrawAlphaAdditiveFrame(
                        e,
                        sh,
                        row,
                        new Vector2(iconAt.x + .5f - 24.5f + .5f, iconAt.y + .5f - 23.5f + .5f),
                        1,
                        1,
                        Color.white);
                }
            }

            RbGauge(iconAt, left / (float)awBuffTotalTicks);

            if (digits)
            {
                RbDigitsCentre(Mathf.CeilToInt(left / (float)60), iconAt + new Vector2(10, 6), RbTitle);
            }

            x += 36;
        }
    }
}
