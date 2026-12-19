using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-06 Hismar 광기 gauge, world side (user 2026-12-06: "게이지가 차지않아. 노란 영역에 들어가면 차면서 뎀증이 들어가야하는데. 그리고 캐릭터 옆에
    //  따라다녀야함"). Rules: RaidSimulation.HismarBerserk.cs. Sources: Research/bakal-balance-20261203/evidence/hismar-gauge-ui-20261206.txt.
    //  * The yellow floor areas = GaugePlusArea (gaugeplusarea.obj, layer bottom): GaugePlus_Area.act MOTION Area_Warning_00 + SUB _01 / _02 / _03
    //    (Contents/System/SystemSimpleWarning/WarningFloor_Thin_Circle200.img, RGBA 255 251 73) and its frame-0 animation object SmokeBlack_00.
    //    The sim's store (sim.HismarGp: spawn tick, boss-map px x, y) is copied into the display state by DawnRaidTransport; before 2026-12-06 it
    //    was server-only and never drawn, so the only yellow rings on the floor were the FlyCatch / RoarCenter WarningCircleThin1000 warnings,
    //    which never fed the gauge. Art: Tools/ImportDragonGimmicks21.py hm_g_gp_area / hm_g_gp_smoke / hm_g_bz_buff.
    //    creates BerserkEffect/Buff01_00 at the owner + (rand % 40 - 20, y + 1, z = rand % H). Art: Tools/ImportHismarBerserkGauge.py bakal (hm_bz_*).
    //   positions from a hash, not the engine's random); no stage text (removed 2026-12-06, 4.9 rule: no visible UI without an original counterpart; the [HISMAR_BERSERK] log stays); the smoke
    //   animation object is cut when its area leaves the store (1500 ms, its own ANI is 2000 ms).
    public sealed partial class RaidDemoApp
    {
        const float BzH = 100f, BzDx = 40f, BzDy = 5f; // (x + 40, y - H + 5)
        const int BzSlots = 8, BzBuffs = 6;
        readonly float[] bzLast = new float[BzSlots];
        readonly int[] bzGainTick = new int[BzSlots],
            bzLastStage = new int[BzSlots],
            bzBuffTick = new int[BzSlots * BzBuffs],
            bzBuffSeed = new int[BzSlots * BzBuffs];
        int bzBuffNext;
        bool bzInit;

        // ---- the yellow floor areas (DrawHismarGround, under the actors, boss's map only) ----
        void DrawHismarGaugeAreas()
        {
            if (sim == null || sim.BakalDragon != DragonRules.Hismar || sim.HismarGp == null)
            {
                return;
            }

            int n = Mathf.Min(sim.HismarGpN, sim.HismarGp.Length / 3);

            if (n <= 0)
            {
                return;
            }

            var g = sim.CurrentDragonGeo;
            float now = PresentationVisualTick;

            for (int i = 0; i < n; i++)
            {
                int b = i * 3;
                float age = (now - sim.HismarGp[b]) / 60f;

                if (age < 0f || age >= HismarBerserkRules.AreaLifeMs / 1000f)
                {
                    continue;
                }

                var at = ScreenPoint(DragonRules.World(g, sim.HismarGp[b + 1], sim.HismarGp[b + 2]));
                NfDraw("hm_g_gp_area", age, at, 1, 1, false);
                NfDraw("hm_g_gp_smoke", age, at, 1, 1, false);
            }
        }

        // ---- the gauge beside the character (actor pass, after the body; foot = the character's draw point) ----
        void DrawHismarBerserkGauge(PlayerState p, Vector2 foot)
        {
            if (p == null || sim == null || !p.HismarBerserkOn || p.Id < 0 || p.Id >= BzSlots)
            {
                return;
            }

            if (!bzInit)
            {
                bzInit = true;

                for (int i = 0; i < bzGainTick.Length; i++)
                {
                    bzGainTick[i] = int.MinValue;
                    bzLastStage[i] = -1;
                }

                for (int i = 0; i < bzBuffTick.Length; i++)
                {
                    bzBuffTick[i] = int.MinValue;
                }
            }

            int now = Mathf.FloorToInt(PresentationVisualTick);
            int st = p.HismarBerserkState;
            float gauge = p.HismarBerserkGauge;

            if (Event.current.type == EventType.Repaint)
            {
                if (gauge > bzLast[p.Id] + .5f && st < HismarBerserkRules.StateInfect && p.HismarBerserkResetTick < 0)
                { // one INCREASE GAUGE seen: dodge flash + Buff01_00
                    bzGainTick[p.Id] = now;
                    int k = p.Id * BzBuffs + bzBuffNext % BzBuffs;
                    bzBuffNext++;
                    bzBuffTick[k] = now;
                    bzBuffSeed[k] = (int)((uint)(now * 73856093) ^ (uint)(p.Id * 19349663) ^ (uint)gauge);
                }

                bzLast[p.Id] = gauge;
                int stage = sim.HismarBerserkStageOf(p);
                int key = st * 8 + stage;

                if (key != bzLastStage[p.Id])
                {
                    bzLastStage[p.Id] = key;
                    UnityEngine.Debug.Log("[HISMAR_BERSERK] player=" + p.Id + " tick=" + sim.TickIndex + " state=" + st + " stage=" + stage + " gauge=" + Mathf.RoundToInt(gauge) + " dealt=" + sim.HismarBerserkDealt(p)
                        .ToString("0.00"));
                }
            }

            // Buff01_00 at the owner + (rand % 40 - 20, +1, z = rand % H)
            for (int j = 0; j < BzBuffs; j++)
            {
                int k = p.Id * BzBuffs + j;

                if (bzBuffTick[k] == int.MinValue)
                {
                    continue;
                }

                float age = (PresentationVisualTick - bzBuffTick[k]) / 60f;

                if (age < 0f || age > .65f)
                {
                    continue;
                }

                int s = bzBuffSeed[k] & 0x7fffffff;
                NfDraw("hm_g_bz_buff", age, foot + new Vector2(s % 40 - 20, (1 - (s / 40) % (int)BzH) * MapFitY), 1, 1, false);
            }

            var at = foot + new Vector2(BzDx, -(BzH - BzDy) * MapFitY);
            float loopT = PresentationVisualTick / 60f;
            bool reset = p.HismarBerserkResetTick >= 0;
            NfDraw("hm_bz_bg", loopT, at, 1, 1, true);

            if (!reset && st == HismarBerserkRules.StateBerserk)
            {
                NfDraw("hm_bz_bgdodge", loopT, at, 1, 1, true);
            }

            NfDraw(!reset && st == HismarBerserkRules.StateBurnout ? "hm_bz_icon2" : "hm_bz_icon1", 0f, at, 1, 1, false);
            NfDraw("hm_bz_gbg", 0f, at, 1, 1, false);

            if (reset || st < HismarBerserkRules.StateInfect)
            {
                BzFill("hm_bz_fill1", at, gauge, HismarBerserkRules.InfectFrom);

                if (!reset && (PresentationVisualTick - bzGainTick[p.Id]) / 60f <= .3f)
                {
                    NfDraw("hm_bz_gdodge", loopT, at, 1, 1, true);
                }
            }
            else if (st == HismarBerserkRules.StateInfect)
            {
                BzFill("hm_bz_fill1", at, 1f, 1f);
                BzFill("hm_bz_fill2", at, gauge - HismarBerserkRules.InfectFrom, HismarBerserkRules.Max - HismarBerserkRules.InfectFrom);
            }
            else if (st == HismarBerserkRules.StateBerserk)
            {
                BzFill("hm_bz_fill2", at, gauge - HismarBerserkRules.InfectFrom, HismarBerserkRules.Max - HismarBerserkRules.InfectFrom);
            }
        }
        // QA only (--dawn-auto clients, Hismar): captures of the yellow areas, each stage reached and the first gauge gain while the local player
        //  stands in a yellow area ([HISMAR_GP_FEED] log); the [HISMAR_BERSERK] log has the stage / dealt factor
        int bzQaShots, bzQaStage = -1;
        float bzQaLast = -1f;

        void HismarGaugeQaCaptures()
        {
            if (!dawnAuto
                || net == null
                || sim == null
                || sim.BakalDragon != DragonRules.Hismar
                || !sim.InDragonBossRoom
                || Event.current.type != EventType.Repaint)
            {
                return;
            }

            var me = PlayerById(net.LocalPlayerId);

            if (me == null || !me.HismarBerserkOn)
            {
                return;
            }

            void S(int bit, string n)
            {
                if ((bzQaShots & bit) != 0)
                {
                    return;
                }

                bzQaShots |= bit;
                Capture(n);
                Debug.Log("[HISMAR_QA_CAPTURE] " + n + " tick=" + sim.TickIndex + " state=" + me.HismarBerserkState + " gauge=" + Mathf.RoundToInt(me.HismarBerserkGauge) + " dealt=" + sim.HismarBerserkDealt(me)
                    .ToString("0.00"));
            }

            int n = sim.HismarGp != null ? Mathf.Min(sim.HismarGpN, sim.HismarGp.Length / 3) : 0, live = 0;
            bool inArea = false;
            var g = sim.CurrentDragonGeo;
            var mp = DragonRules.Px(g, me.Position);

            for (int i = 0; i < n; i++)
            {
                float age = (PresentationVisualTick - sim.HismarGp[i * 3]) / 60f;

                if (age < 0f || age >= HismarBerserkRules.AreaLifeMs / 1000f)
                {
                    continue;
                }

                live++;

                if (SkasaRules.Distance(mp, new Vector2(sim.HismarGp[i * 3 + 1], sim.HismarGp[i * 3 + 2])) <= HismarBerserkRules.AreaRange)
                {
                    inArea = true;
                }
            }

            if (live >= 3)
            {
                S(1, "hismar-gp-areas.png");
            }

            float gauge = me.HismarBerserkGauge;

            if (inArea && bzQaLast >= 0f && gauge > bzQaLast + .5f)
            {
                Debug.Log("[HISMAR_GP_FEED] tick=" + sim.TickIndex + " gauge=" + Mathf.RoundToInt(bzQaLast) + "->" + Mathf.RoundToInt(gauge) + " live=" + live);
                S(2, "hismar-gp-feed.png");
            }

            bzQaLast = gauge;
            int stage = sim.HismarBerserkStageOf(me);

            if (stage != bzQaStage)
            {
                if (bzQaStage >= 0)
                {
                    S(4 << Mathf.Clamp(stage, 0, 6), "hismar-bz-stage" + stage + ".png");
                }

                bzQaStage = stage;
            }

            if (me.HismarBerserkState == HismarBerserkRules.StateBerserk)
            {
                S(1 << 12, "hismar-bz-berserk.png");
            }
        }

        // fill frame = value x (frames - 1) / max (READING), the clip is 50 ms per frame
        void BzFill(string id, Vector2 at, float value, float max)
        {
            BkEffect e;

            if (!fx.TryGetValue(id, out e) || e.frameCount <= 0 || max <= 0f)
            {
                return;
            }

            int idx = Mathf.Clamp((int)(Mathf.Clamp(value, 0f, max) * (e.frameCount - 1) / max), 0, e.frameCount - 1);
            NfDraw(id, (idx + .5f) / Mathf.Max(1f, e.fps), at, 1, 1, false);
        }
    }
}
