using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 stage 3: the boss [NUMBERSET IMAGE DRAW START] count (the moon-stone pillars still needed by MainPattern_1 / 3 / 4,
    //  RaidSimulation.ErgonMainCountShown) on the uGUI raid-screen layer (no new IMGUI). Data (boss-acts-annotated.txt B21 / B23 / B27):
    //  [POS] 334 459 (the engine's 800 x 600 UI space), [BACKGROUND ANIMATION] ../Animation/UI/background.ani, [FONT COLOR] 241 219 133,
    //  [FONT TYPE] freesize gasinamu, [FONT SIZE] 16, [OUT LINE] 0 0 0 0 1, [GRADATION COLOR] 205 147 18, [SHADOW], [FONT OFFSET] 66 1,
    //  [DRAW BEFORE CASTING UI].
    // Fix 1 (2026-12-11, Research/ergon-extreme-20261211/fix1/FIX1.md) -- the stage-3 stand-ins replaced by the original parts:
    //  - background.ani ([COORD] 1, one frame): Contents/System/MonsterPatternUI/CountGauge/CountGauge.img #0 at [IMAGE POS] -9 -15 (+ the frame's
    //    canvas offset 16 11, 131 x 42: a round number socket above a bar slot) -- imported into Resources/UiNRaid (Tools/xui_groups_nraid.py);
    //    outline + shadow, centred on POS + FONT OFFSET = (400, 460), its top there (the Eldir NUMBERSET rule, checked on its reference);
    //  - placement: the same 800 x 600 UI space as the [TARGET CASTING] screen gauge, which sits bottom-centre at UI (400, 503) (the shared
    //    gauge position measured on the reference footage; RaidDemoApp.EldirShared.cs DnfUi). One canvas unit = one UI px (the Hud canvas is
    //    600 high like the engine's UI), so the plate / value keep the gauge's scale (the stage-3 version scaled the 800 x 600 point to the
    //    1280 x 800 frame, which put the value away from its socket, left of the bar). The plate is drawn under the gauge (DRAW BEFORE CASTING UI).
    //  PROJECT RULE: [OUT LINE] 0 0 0 0 1 drawn as a 1 px black outline (the meaning of its 4th / 5th values is 미확인).
    public sealed partial class RaidDemoApp
    {
        RectTransform urCount;
        Text urCountText;
        int urCountStamp = -100, urCountValue = -1;
        const string UrCountPlate = "contents/system/monsterpatternui/countgauge/countgauge.img#0";
        static readonly Vector2 UrUiGaugeBottom = new Vector2(400, 503); // UI point of the screen gauge's bottom centre (canvas: centre, 135 up)

        void BuildUrCount()
        {
            // a zero-size origin at the gauge's bottom centre; children are placed in UI px relative to UI (400, 503), y down
            urCount = urF.Node(urRoot, "boss count (NUMBERSET)", 0, 0, 0, 0);
            urCount.anchorMin = urCount.anchorMax = new Vector2(.5f, 0);
            urCount.pivot = new Vector2(0, 1);
            urCount.anchoredPosition = new Vector2(0, 135);
            urCount.SetSiblingIndex(0); // DRAW BEFORE CASTING UI: under the screen gauges (built before it)
            urF.Frame(urCount, "background.ani (CountGauge.img #0)", UrCountPlate, 334 - 9 - UrUiGaugeBottom.x, 459 - 15 - UrUiGaugeBottom.y);
            urCountText = urF.Text(urCount, "value", 334 + 66 - UrUiGaugeBottom.x - 30, 459 + 1 - UrUiGaugeBottom.y, 60, 20, 16, Color.white, false, 1);
            var font = Resources.Load<Font>("Fonts/Gasinamu");

            if (font != null)
            {
                urCountText.font = font;
            }

            var grad = urCountText.gameObject.AddComponent<UiTextGradient>();
            grad.Top = new Color32(241, 219, 133, 255);
            grad.Bottom = new Color32(205, 147, 18, 255);
            var outline = urCountText.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1, -1);
            var shadow = urCountText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Color.black;
            shadow.effectDistance = new Vector2(1, -1);
            urCountText.text = "";
            UhShow(urCount, false);
        }

        void StampUrCount(int n)
        {
            if (!UrReady || urCount == null || !UhRepaint || n < 0)
            {
                return;
            }

            urCountStamp = Time.frameCount;
            urCountValue = n;
        }

        bool UpdateUrCount()
        {
            if (urCount == null)
            {
                return false;
            }

            bool on = UhFresh(urCountStamp);
            UhShow(urCount, on);

            if (!on)
            {
                return false;
            }

            string s = urCountValue.ToString();

            if (urCountText.text != s)
            {
                urCountText.text = s;
            }

            return true;
        }
    }
}
