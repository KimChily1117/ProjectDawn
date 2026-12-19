using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 은자 에르곤 극 1페이즈 stage 3 -- the main patterns' HUD on the PatternHud slot (uGUI through the common stamps, no new IMGUI):
        //  - the boss TARGET CASTING SCREEN GAUGE (RaidSimulation.ErgonCastName / ErgonCastElapsedMs / ErgonCastPaused) -> DrawSourceScreenGauge
        //    -> StampUrGauge. [IMG] Monster/MonsterFace.img 2415 (= face id 3415), names from string/monster.kor.str
        //    (Research/ergon-extreme-20261211/stage3/ergon_strings.txt):
        //      MainPattern_1_casting "지킬 수 있겠나" (countdown - 5000), MainPattern_3_casting "내면 그 너머" (countdown),
        //      MainPattern_4_casting "불변의 본질" (44500; NEXT BEHAVIOR WHEN STAND: IMG COLOR 150 150 150, NAME / GAUGE COLOR 75 75 75 while
        //      paused), Groggy "음... 버티기가 힘들군." (MP1_5 16240, COLOR 0 216 9 REVERSE), MainPattern_4_7_Casing "주저말고 몰아치게"
        //      (15800, COLOR 0 216 9 REVERSE).
        //  - the NUMBERSET count (RaidSimulation.ErgonMainCountShown) -> StampUrCount (UI/Hud/RaidDemoApp.UiRaidCount.cs: fix 1 -- the original
        //    CountGauge.img plate + Gasinamu value in the gauge's 800 x 600 UI space). Fix 1: the face MonsterFace.img 2415 was not in the
        //    UiNRaid atlas (the gauge showed no face); added by Tools/xui_groups_nraid.py.
        //  USER DECISION 2026-12-12 (was PROJECT RULE red 255 0 0): the MP1 / 3 / 4 casting has no [COLOR] line; the reference video draws its bar
        //  blue (8:52 r_532 bar fill RGB 9 97 234; refvideo/REFCOMPARE.md R3b). interface2/dungeon/bosspatterngauge.img has no blue bar frame
        //  (71 frames: #1 back, #2 the one grey fill, #42 a 31 x 8 orange strip, the rest 23 x 23 icons), so the original grey fill #2 is tinted
        //  with the reference's hue at full intensity, ErgonCastBlue = 10 105 255 (= 9 97 234 / 234 x 255). Ergon only; the other bosses keep red.
        internal sealed partial class ErgonPresenter
        {
            static readonly Color32 ErgonCastBlue = new Color32(10, 105, 255, 255);

            static string ErgonCastText(int name)
            {
                switch (name)
                {
                    case ErgonRules.CastMp1: return "지킬 수 있겠나";
                    case ErgonRules.CastMp3: return "내면 그 너머";
                    case ErgonRules.CastMp4: return "불변의 본질";
                    case ErgonRules.CastGroggy: return "음... 버티기가 힘들군.";
                    case ErgonRules.CastGroggy4: return "주저말고 몰아치게";
                    // 2026-12-12 p2 stage 3 (p2s3/ergon_p2_strings.txt): <7::Ergon_Phase_2_Extreme_MainPattern_0>, E151 <7::Ergon_Phase_2_Extreme_Groggy>
                    case ErgonP2Rules.CastMoon0: return "어둠의 의지";
                    case ErgonP2Rules.CastGroggy2: return "...망설이지 말게.";
                    case ErgonP2Rules.CastMoon1: return "무리 분열"; // 2026-12-12 stage 4: B15 MainPattern_1_0
                    case ErgonP2Rules.CastSun0: // A27 f35 TARGET CASTING MainPattern_3
                    case ErgonP2Rules.CastSun1: return "빛의 의지"; // B17 MainPattern_3
                    default: return "";
                }
            }

            // Use the replicated middle round and per-player eligibility. The
            // opposite element is the reward aura; it vanishes on the first hit.
            void DrawMiddleAuras(RaidSimulation sim, float ex)
            {
                if (sim.ErgonMiddleSlot == 0) return;
                bool moon = sim.ErgonMiddleSlot < 20;
                float t = (sim.TickIndex - sim.ErgonP2Var[ErgonP2Rules.PMidStarted]) * RaidSimulation.FixedStep + ex;
                foreach (var p in sim.Players)
                {
                    if (!sim.ErgonMiddleEligible(p)) continue;
                    var foot = A.ScreenAt(p.Position, 0);
                    var aura = A.ScreenAt(p.Position, 30);
                    var tint = new Color(1, 1, 1, p.Id == A.net.LocalPlayerId ? .85f : .42f);
                    A.DrawEffect(moon ? "ergon2_sunaura_bottom_loop" : "ergon2_moonaura_bottom_loop", t, foot, 1f, 1, tint, true);
                    float intro = moon ? 1.05f : 1f;
                    if (t < intro)
                        A.DrawEffect(moon ? "ergon2_aura_start" : "ergon2_moonaura_start", t, aura, 1f, 1, tint, false);
                    else
                        A.DrawEffect(moon ? "ergon2_aura_loop" : "ergon2_moonaura_loop", t - intro, aura, 1f, 1, tint, true);
                }
            }

            void DrawMiddleGauge(RaidSimulation sim)
            {
                int slot = sim.ErgonMiddleSlot, round = sim.ErgonP2Var[ErgonP2Rules.PMidRound];
                bool moon = slot < 20;
                var col = moon ? new Color32(153, 113, 255, 255) : new Color32(255, 170, 44, 255);
                string label;
                float left;
                if (sim.ErgonGazeMs > 0)
                {
                    if (sim.ErgonGazeTicksLeft == 0) return;
                    left = sim.ErgonGazeTicksLeft * (1000f / 60f) / sim.ErgonGazeMs;
                    label = moon ? (round == 1 ? "마주보기 1/2" : "마주보기 2/2")
                        : (round == 1 ? "등 돌리기 1/3" : round == 2 ? "등 돌리기 2/3" : "등 돌리기 3/3");
                    foreach (var p in sim.Players)
                        if (p.Id == A.net.LocalPlayerId)
                            col = sim.ErgonGazeCorrect(p) ? new Color32(48, 210, 157, 255) : new Color32(235, 52, 58, 255);
                }
                else
                {
                    var act = sim.ErgonActDef;
                    if (act == null || act.TotalMs <= 0) return;
                    float duration = act.TotalMs, elapsed = sim.ErgonActionSeconds * 1000;
                    switch (slot)
                    {
                        case 2: label = "달 · 연쇄 폭발"; break;
                        case 3: label = "달 · 세 갈래"; break;
                        case 23:
                            label = "해 · 할퀴기";
                            // A21 chains into E92 on frame 33.
                            int chain = ErgonRules.Get(ErgonP2Rules.ActA21).Start[33];
                            duration = chain + ErgonRules.Get(ErgonP2Rules.ActE92).TotalMs;
                            if (sim.ErgonAction == ErgonP2Rules.ActE92) elapsed += chain;
                            break;
                        case 24: label = round == 1 ? "해 · 착지 1/3" : round == 2 ? "해 · 착지 2/3" : "해 · 착지 3/3"; break;
                        default: return;
                    }
                    left = 1 - elapsed / duration;
                }
                A.DrawSourceScreenGauge(1000 + sim.ErgonFaceNow, Mathf.Clamp01(left), col, label);
            }

            public override void PatternHud()
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon || sim.Boss.Hp <= 0)
                {
                    return;
                }

                // The phase 3 HUD returns early, but action and object audio
                // must still advance on its simulation clock.
                ErgonSoundTick(sim);
                if (sim.ErgonPhase3)
                {
                    P3Hud(sim);
                    return;
                }
                GiantSoundTick(sim); // 2026-12-12 p2 giant: AMB_POLLUTED_HERMITAGE_FOREST_02 (ErgonPresenter.P2Giant.cs)
                ErgonNoticeStamp();
                int name = sim.ErgonCastName;

                if (sim.ErgonMiddleSlot != 0)
                {
                    DrawMiddleGauge(sim);
                }
                else if (name != 0 && sim.ErgonCastTotalMs > 0)
                {
                    float t = Mathf.Clamp01(sim.ErgonCastElapsedMs / sim.ErgonCastTotalMs);
                    bool reverse = name == ErgonRules.CastGroggy || name == ErgonRules.CastGroggy4 || name == ErgonP2Rules.CastGroggy2; // E151: COLOR 0 216 9 REVERSE
                    var col = reverse ? new Color32(0, 216, 9, 255) : ErgonCastBlue;

                    int face = 1000 + sim.ErgonFaceNow; // 2026-12-12 phase 2: [TARGET CASTING] [IMG] MonsterFace.img 2416 (UiNRaid, Tools/xui_groups_nraid.py)

                    if (sim.ErgonCastPaused)
                    {
                        A.StampUrGauge(face, t, new Color32(75, 75, 75, 255), ErgonCastText(name), new Color32(150, 150, 150, 255), new Color32(75, 75, 75, 255));
                    }
                    else
                    {
                        A.DrawSourceScreenGauge(face, reverse ? 1f - t : t, col, ErgonCastText(name));
                    }
                }

                A.StampUrCount(sim.ErgonMainCountShown);
            }
        }
    }
}
