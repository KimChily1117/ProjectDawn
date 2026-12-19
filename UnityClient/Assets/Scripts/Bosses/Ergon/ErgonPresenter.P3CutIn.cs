using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-17 은자 에르곤 극 3페이즈 EX6 (Attack_Ex_6): the two camera objects, the full-screen cut-in and its screen flashes.
        //  Data: passiveobject/extreme/ergon_phase_3 attack_ex_6 (Research/ergon-extreme-20261211/p3), camera rules: p2s4/CAMZOOM-SPEC.md.
        //   - 109120513 (opening): made at E9 f0 at the boss, zoom .9, start 500, restore 500; +500 zoom .85 / 150; E9 f12 custom_01: y -800 in
        //     600 ms ACCEL, +1000 zoom .8 / 1500, +3000 off.
        //   - 109122909 (cut-in): made at E17 f14 at MAP (775, 0), zoom 1, start 500, restore 1000; f15 custom_01: zoom 1.1 / 400, +450 white
        //     FLASH 100 300 100, +960 TELEPORT MAP (775, 200) with zoom 1, +1060 zoom .9 / 1000; f20 custom_02: off.
        //   The picture (cutin_base, anchored at MAP (775, 150)) spans map y -300 .. 540: without this camera its upper part is off the screen.
        //  미확인: whether start_action's custom_00 (+500) cuts custom_01; the custom_01 timeline is used. FOCUS RADIAL BLUR is not built.
        internal sealed partial class ErgonPresenter
        {
            const int X6Tail = ErgonP3Rules.X6E17Loop; // E17 frames >= 14
            const float X6CamX = 775f;

            bool P3Ex6Camera(RaidSimulation sim, out Vector2 focus, out float weight, out float zoom)
            {
                focus = Vector2.zero;
                weight = 0f;
                zoom = 1f;

                float e17 = P3ActMs(sim, ErgonP3Rules.X6E17);

                if (e17 >= 0f)
                {
                    float made = P3Frame(ErgonP3Rules.X6E17, 14 + X6Tail), c = e17 - P3Frame(ErgonP3Rules.X6E17, 15 + X6Tail),
                        off = P3Frame(ErgonP3Rules.X6E17, 20 + X6Tail);

                    if (e17 < made) return false;
                    focus = new Vector2(X6CamX, c < 960f ? 0f : 200f);
                    zoom = c < 960f ? Mathf.Lerp(1f, 1.1f, c / 400f) : Mathf.Lerp(1f, .9f, (c - 1060f) / 1000f);
                    weight = Mathf.Clamp01((e17 - made) / 500f) * Mathf.Clamp01(1f - (e17 - off) / 1000f);
                    return weight > 0f;
                }

                float e9 = P3ActMs(sim, ErgonP3Rules.X6E9), e10 = P3ActMs(sim, ErgonP3Rules.X6E10);
                var opening = ErgonRules.Get(ErgonP3Rules.X6E9);
                float t = e9 >= 0f ? e9 : e10 >= 0f ? opening.TotalMs + e10 : -1f;

                if (t < 0f) return false;
                float rise = P3Frame(ErgonP3Rules.X6E9, 12), u = Mathf.Clamp01((t - rise) / 600f);
                // A19 has dashed to its move target MAP (775, 400) before E9
                focus = new Vector2(X6CamX, 400f - 800f * (2f * u - u * u));
                zoom = t < rise + 1000f ? Mathf.Lerp(.9f, .85f, (t - 500f) / 150f) : Mathf.Lerp(.85f, .8f, (t - rise - 1000f) / 1500f);
                weight = Mathf.Clamp01(t / 500f) * Mathf.Clamp01(1f - (t - rise - 3000f) / 500f);
                return weight > 0f;
            }

            // FLASH SCREEN TIME VALUE in / hold / out, 0 outside
            static float FlashAlpha(float ms, float fadeIn, float hold, float fadeOut)
            {
                if (ms < 0f || ms >= fadeIn + hold + fadeOut) return 0f;
                return ms < fadeIn ? ms / fadeIn : ms < fadeIn + hold ? 1f : 1f - (ms - fadeIn - hold) / fadeOut;
            }

            // The last world layer. Order of the original layers: black FLASH (NORMAL), white FLASH (CONTACT), then the picture (COVER 100),
            //  so neither the crystal nor a cue may lie over the picture.
            void P3CutIn(RaidSimulation sim, float ex)
            {
                float e17 = P3ActMs(sim, ErgonP3Rules.X6E17), black = 0f;
                float white = e17 < 0f ? 0f : FlashAlpha(e17 - P3Frame(ErgonP3Rules.X6E17, 15 + X6Tail) - 450f, 100f, 300f, 100f);

                foreach (var ev in sim.Events) // E17 f19: FLASH SCREEN 100 600 200, only on the screen of a player outside the safe zones
                {
                    if (ev.Kind == "ErgonP3Ex6Flash" && A.net != null && ev.TargetId == A.net.LocalPlayerId)
                        black = Mathf.Max(black, FlashAlpha((ev.Age + ex) * 1000f, 100f, 600f, 200f));
                }

                if (black > 0f) P3Screen(new Color(0f, 0f, 0f, black));
                if (white > 0f) P3Screen(new Color(1f, 1f, 1f, white));

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (sim.ErgonObjKind(i) == ErgonP3Obj.X6CutIn)
                        P3Fx("ergon3_po_attack_ex_6_cutin_base", sim.ErgonObjMs(i) + ex * 1000f, P3At(sim.ErgonObjX(i), sim.ErgonObjY(i)), 1);
                }
            }

            // under the world camera matrix: the whole view, the HUD stays over it
            static void P3Screen(Color c) => Fill(new Rect(-20000f, -20000f, 40000f, 40000f), c);
        }
    }
}
