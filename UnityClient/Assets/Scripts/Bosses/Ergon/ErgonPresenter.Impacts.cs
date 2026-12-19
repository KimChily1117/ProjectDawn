using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ErgonPresenter
        {
            // Phase 1. The dummy BASE ANI of a shape attacker contains no pixels. Its
            // AREA GENERATOR / CREATE ANIMATION OBJECT layers are separate _full clips.
            // See Research/ergon-extreme-20261211/sec-A-normal.md P1-P4, P9-P11 and
            // dump/objects-annotated.txt (MoveStraight, XRing B2/B3, Straight B1).
            const string Stone = "ergon_a_anim_common_stoneattack_stoneattack";
            const string QuakePath = "ergon_a_quakeshape_";
            const string ChasePath = "ergon_a_chasingmolequake_";
            const string RelayBase = "relayexplosion_00_full", RelayFront = "relayexplosion_04_full";
            const string Crack = "relayexplosionloop_02_full";
            const string BigSignal = "ergon_a_bigenergyexplosion_warning_riseexplosionbigsignal_00_full";
            const string BigBlast = "ergon_a_bigenergyexplosion_explosion_riseexplosionbig_00_full";
            const string RainBase = "ergon_a_anim_common_throwstone_throwstoneexplosionsmall_00_full";
            const string RainFront = "ergon_a_anim_common_throwstone_throwstonesmalltail_00_full";

            // Phase 1 attachments with fixed onset or frame triggers in the local p1done layer table.
            const string MoonStart = "ergon_a_emblempillar_basic_moonstonestart_00_full";
            const string MoonLight = "ergon_a_emblempillar_basic_moonstonestartlight_00_full";
            const string MoonDirect = "ergon_a_emblempillar_direct_moonstonestart_00_full";
            const string MoonEnd = "ergon_a_emblempillar_end_moonstoneend_00_full";
            const string MoonBurst = "ergon_a_emblempillar_explosion_moonstoneexplbig_00_full";
            const string MoonExplosion = "ergon_pillar_explosion_full";
            const string MoonFinderStart = "ergon_a_emblemfinder_extreme_mark_start_sakuramark_00_full";
            const string MoonFinderLoop = "ergon_a_emblemfinder_extreme_mark_loop_sakuramark_06_full";
            const string MoonFinderEnd = "ergon_a_emblemfinder_extreme_mark_end_sakuramark_10_full";
            const string EnergyAlert = "ergon_a_energyexplosion_warning_riseexplosionsignal_00_full";
            const string EnergyBurst = "ergon_a_energyexplosion_explosion_riseexplosion_00_full";
            const string CrashBurst = "ergon_a_crashrock_crashrock_explosion_bigstoneexplosion_00_full";
            // Ground, falling, targeted and cannon rocks use byte-identical copies of these pages.
            const string RockSignal = "ergon_a_crashrock_groundcrashrock_basic_throwstonesignalmiddle_00_full";
            const string RockRiseBottom = "ergon_a_crashrock_groundcrashrock_common_bigstonestart_00_full";
            const string RockRiseFront = "ergon_a_crashrock_groundcrashrock_common_bigstonestart_04_full";
            const string RockMask = "ergon_a_crashrock_groundcrashrock_common_bigstonemask_00_full";
            static readonly string[] RockBurst =
            {
                "ergon_a_rockexplosion_small_throwstoneexplosionsmall_00_full",
                "ergon_a_rockexplosion_middle_throwstoneexplosionmiddle_00_full",
                "ergon_a_rockexplosion_big_bigstoneexplosion_00_full"
            };

            // These layered sheets are absent from Ergon/manifest (the usual entry preload).
            // Decode a bounded set on the atlas workers during the intro, before the first hit.
            void QueueImpactArt()
            {
                void Queue(string clip)
                {
                    if (A.fx.TryGetValue(clip, out var e)) A.RequestAtlas(e.resource, null, true);
                }

                foreach (string side in new[] { "sidea", "sideup", "sidedown" })
                {
                    Queue(Stone + side + "_00_full");
                    Queue(Stone + side + "_02_full");
                }
                foreach (string prefix in new[] { ChasePath, QuakePath + "700_all_", QuakePath + "xring_all_", QuakePath + "triplering_" })
                {
                    Queue(prefix + RelayBase);
                    Queue(prefix + RelayFront);
                }
                Queue(ChasePath + "relayexplosionloop_00_full");
                Queue(ChasePath + Crack);
                Queue(QuakePath + "xring_" + Crack);
                Queue(QuakePath + "triplering_" + Crack);
                Queue("ergon_pillar_direct_full");
                Queue(MoonStart);
                Queue(MoonLight);
                Queue(MoonDirect);
                Queue(MoonEnd);
                Queue(MoonBurst);
                Queue(MoonExplosion);
                Queue(MoonFinderStart);
                Queue(MoonFinderLoop);
                Queue(MoonFinderEnd);
                Queue(EnergyAlert);
                Queue(EnergyBurst);
                Queue(CrashBurst);
                Queue(RockSignal);
                Queue(RockRiseBottom);
                Queue(RockRiseFront);
                Queue(RockMask);
                foreach (string clip in RockBurst) Queue(clip);
                Queue("ergon_attack_mainpattern_4_1_full");
                Queue("ergon_attack_mainpattern_4_2_full");
            }

            // FOA red warnings stack across simultaneous lines. Keep the moving burst visible
            // above those fills, while the larger crack decals stay underneath the actors.
            public override void WarningsOver()
            {
                var sim = A.sim;
                if (sim == null || !sim.IsErgon || sim.ErgonObj == null) return;
                using (A.FxSlow())
                {
                    DrawErgonImpactLayer(sim, false);
                }
            }

            // GroundObjects and WarningsOver share the same map coordinates and simulation clock.
            // Reconstruct short trails from the row instead of accumulating particles per frame.
            void DrawErgonImpactLayer(RaidSimulation sim, bool ground)
            {
                if (sim.ErgonPhaseNow != 1 || sim.ErgonShifting) return;
                float extraMs = A.PresentationExtrapolation() * 1000f;
                for (int i = 0; i < ErgonObjRules.Cap; ++i)
                {
                    int kind = sim.ErgonObjKind(i);
                    if (kind == 0) continue;
                    if (ImpactQa) impactKind = ground ? -1 : kind == ErgonObjRules.Quake ? 100 + (int)sim.ErgonObjP(i, 0) : kind;
                    float ms = sim.ErgonObjMs(i);
                    float x = sim.ErgonObjX(i), y = sim.ErgonObjY(i);
                    int dir = sim.ErgonObjDir(i);
                    float P(int n) => sim.ErgonObjP(i, n);
                    switch (kind)
                    {
                        case ErgonObjRules.Pillar:
                        case ErgonObjRules.PillarDirect:
                        {
                            if (!ground) break;
                            int state = sim.ErgonObjField(i, ErgonObjRules.Cur);
                            float seconds = ErStateMs(sim, i) * .001f;
                            if (state == ErgonObjRules.PBasic)
                                ErFull(kind == ErgonObjRules.PillarDirect ? MoonDirect : MoonStart, seconds, ErScreen(x, y), dir, false);
                            else if (state == ErgonObjRules.PExplosion)
                                ErFull(MoonBurst, seconds, ErScreen(x, y), dir, false);
                            break;
                        }
                        case ErgonObjRules.EnergyExp:
                        {
                            float t = ms + extraMs;
                            if (ground && t >= 1200f)
                            {
                                bool live = t >= 2650f;
                                ErFull(live ? EnergyBurst : EnergyAlert, (t - (live ? 2650f : 1200f)) * .001f,
                                    ErScreen(P(0), P(1)), dir, false);
                            }
                            break;
                        }
                        case ErgonObjRules.GroundCrash:
                        case ErgonObjRules.FallingCrash:
                        case ErgonObjRules.TargetCrash:
                        case ErgonObjRules.CrashRock:
                        case ErgonObjRules.CannonCrash:
                        case ErgonObjRules.StraightCrash:
                        {
                            if (!ground) break;
                            bool cannon = kind == ErgonObjRules.CannonCrash, straight = kind == ErgonObjRules.StraightCrash;
                            if ((cannon || straight || kind == ErgonObjRules.CrashRock) &&
                                sim.ErgonObjField(i, ErgonObjRules.Aux2) == ErgonObjRules.CExplosion)
                            {
                                ErFull(CrashBurst, ErStateMs(sim, i) * .001f, ErScreen(x, y), dir, false);
                                break;
                            }
                            if (kind == ErgonObjRules.CrashRock) break;
                            float age = ms + extraMs;
                            if (cannon && age >= RaidSimulation.ErgonWildThrowAt(P(5))) break;
                            bool target = kind == ErgonObjRules.TargetCrash;
                            if (!target && !straight) ErFull(RockSignal, age * .001f, ErScreen(x, y), dir, false);
                            float rise = age - (target ? 2450f : straight ? 2150f : 1200f);
                            if (rise >= 0)
                            {
                                if (!straight && rise < 900f)
                                    ErFull(RockRiseBottom, rise * .001f, ErScreen(x, y), dir, false);
                                ErFull(RockMask, rise * .001f, ErScreen(x, y + 1), dir, true);
                            }
                            break;
                        }
                        case ErgonObjRules.RockBoom:
                            if (ground)
                                Impact(RockBurst[Mathf.Clamp((int)P(0), 0, 2)], x, y, ms + extraMs, P(1) > 0 ? P(1) : 1, dir);
                            break;
                        case ErgonObjRules.Mole:
                            // Straight follows the boss. Its X/Y are updated before the hit check.
                            Impact(ground ? ChasePath + "relayexplosionloop_00_full" : ChasePath + Crack,
                                x, y, ms, 1, dir, true);
                            Impact(ground ? ChasePath + RelayBase : ChasePath + RelayFront,
                                x, y, ms % 250, 1, dir);
                            break;
                        case ErgonObjRules.BigEnergy:
                            if (ground)
                            {
                                float age = ms - RaidSimulation.ErgonEnergyWarnMs;
                                Impact(age < 0 ? BigSignal : BigBlast, x, y, age < 0 ? ms : age,
                                    P(0) > 0 ? P(0) : 1f, dir);
                            }
                            break;
                        case ErgonObjRules.Quake:
                            DrawQuakeFront(sim, i, ground, ms, x, y, extraMs);
                            break;
                        case ErgonObjRules.Line:
                        {
                            float elapsed = ms - (P(3) - 200);
                            if (elapsed < 0 || P(5) <= 0) break;
                            float angle = RaidSimulation.ErgonWorldAngle(P(2), dir);
                            float interval = Mathf.Max(1, P(4));
                            int last = Mathf.CeilToInt(P(0) / P(5));
                            int step = Mathf.Min(last, Mathf.FloorToInt(elapsed / interval) + 1);
                            // The attack rect begins at count * delta and ends one delta farther.
                            for (int n = step; n > 0 && n > step - 4; --n)
                            {
                                float age = elapsed - (n - 1) * interval;
                                StoneAt(ground, x, y, (n + .5f) * P(5), angle, age, P(6) > 0 ? P(6) : 1);
                            }
                            break;
                        }
                        case ErgonObjRules.Ring:
                        {
                            float age = ms - P(2) - 200;
                            if (age >= 0) ImpactBand(ground, x, y, P(1) * .5f, P(0) * .5f, age, false);
                            break;
                        }
                        case ErgonObjRules.FloorZone:
                        {
                            float elapsed = ms - P(2);
                            if (elapsed < 0 || elapsed >= P(3)) break;
                            var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                            ImpactBand(ground, b.x, b.y, Mathf.Max(0, P(0)), P(1), elapsed % Mathf.Max(1, P(4)), false);
                            break;
                        }
                        case ErgonObjRules.Arc:
                        case ErgonObjRules.ArcTarget:
                        {
                            bool target = kind == ErgonObjRules.ArcTarget;
                            float delay = target ? P(3) : P(4);
                            if (ms < delay || ms >= delay + 480) break;
                            float rotation = target ? sim.ErgonObjField(i, ErgonObjRules.Aux) * .01f : RaidSimulation.ErgonWorldAngle(P(2), dir);
                            float width = target ? P(2) : P(3);
                            // RiseExplosionOther is absent from this manifest. Use the existing
                            // RiseExplosion pair at the same 60 ms radial steps as ErgonArcStep.
                            for (int j = 0; j < 5; ++j)
                            {
                                float age = ms - delay - 60 * j;
                                if (age < 0) break;
                                float r = RaidSimulation.ErgonArcRadius(delay + 60 * j, delay, P(1), P(0)) * .5f;
                                int count = Mathf.Clamp(Mathf.CeilToInt(r * width * Mathf.Deg2Rad / 150), 1, 8);
                                for (int a = 0; a < count; a++)
                                {
                                    float rad = (rotation + width * ((a + .5f) / count - .5f)) * Mathf.Deg2Rad;
                                    Impact(ground ? EnergyBurst : "ergon_energy_expl",
                                        x + r * Mathf.Cos(rad), y - r * ErgonRules.Rate * Mathf.Sin(rad), age, .75f, dir);
                                }
                                if (r >= P(0) * .5f) break;
                            }
                            break;
                        }
                        case ErgonObjRules.ArcRing:
                        {
                            if (ms < P(4) + 100) break;
                            float angle = RaidSimulation.ErgonWorldAngle(sim.ErgonObjField(i, ErgonObjRules.Cur) * .01f, dir);
                            float lo = P(7) >= 1 ? 0 : P(0) * .5f, hi = P(1) * .5f;
                            int n = Mathf.Clamp(Mathf.CeilToInt((hi - lo) / 140), 1, 9);
                            for (int j = 0; j < n; j++)
                                StoneAt(ground, x, y, Mathf.Lerp(lo, hi, (j + .5f) / n), angle,
                                    (ms - P(4) - 100) % Mathf.Max(1, P(5)), .8f);
                            break;
                        }
                        case ErgonObjRules.Shower:
                            for (int j = 0; j < 4; j++)
                            {
                                float t = ms - P(2);
                                int band = RaidSimulation.ErgonShowerBand(t, P(5) >= 1, j);
                                if (band < 0) continue;
                                ImpactBand(ground, x, y, Mathf.Lerp(P(1), P(0), band / 4f) * .5f,
                                    Mathf.Lerp(P(1), P(0), (band + 1) / 4f) * .5f, t - 140 * j, true);
                            }
                            break;
                    }
                }
            }

            void DrawQuakeFront(RaidSimulation sim, int i, bool ground, float ms, float x, float y, float extraMs)
            {
                float P(int n) => sim.ErgonObjP(i, n);
                int type = (int)P(0);
                if (type == 0)
                {
                    if (ms < P(6)) return;
                    RaidSimulation.ErgonQuakeLine(x, y, P(5), out float sx, out float sy, out float len);
                    float a = P(5) * Mathf.Deg2Rad;
                    for (int j = 0; j < 4; j++)
                    {
                        float t = ms - j * 25;
                        float d = RaidSimulation.ErgonQuakeLineDistance(t, P(6));
                        if (d < 0 || d > len) continue;
                        // Stay within the current 50 px collision cell, including on a skipped tick.
                        float phase = Mathf.Clamp01(((t - P(6)) % 25 + extraMs) / 25);
                        if (A.tickInterpolation && !A.raidMotion.Disabled) d += 50 * (phase - .5f);
                        Impact(ground ? QuakePath + "700_all_" + RelayBase : QuakePath + "700_all_" + RelayFront,
                            sx + Mathf.Cos(a) * d, sy - Mathf.Sin(a) * d, j * 25 + (ms - P(6)) % 25, .8f, 1);
                    }
                    return;
                }

                bool shrinking = type == 6;
                if (shrinking && ms < P(6)) return;
                float radius = shrinking ? sim.ErgonObjField(i, ErgonObjRules.Cur) * .01f : P(1);
                if (radius <= 0) return;
                int arms = type == 13 ? 4 : type == 3 ? 2 : 3;
                float step = P(2) * P(4);
                bool warning = !shrinking && ms < 1000;
                if (warning && !ground) return;
                float timer = Mathf.Max(1, P(3));
                // ErgonObj.Cur comes from the last confirmed snapshot, but ErgonObjMs uses
                // the display tick. Compute both the step and its fraction on that same clock
                // so the burst cannot jump backwards when the next snapshot is late.
                float elapsed = ms - (shrinking ? P(6) : 0);
                float age = elapsed % timer;
                float angle = ((1 + Mathf.Floor(elapsed / timer)) * step) % 360f;
                // The simulation advances in 50-300 ms steps. Sweep only inside the active
                // sector. X / triple are centred half a step back, quad and shrinking on Cur.
                if (type != 13 && !shrinking) angle -= step * .5f;
                float sweep = shrinking ? Mathf.Clamp(step, -15, 15) : step;
                if (A.tickInterpolation && !A.raidMotion.Disabled) angle += sweep * (Mathf.Clamp01((age + extraMs) / timer) - .5f);
                string clip = type == 3
                    ? (warning ? QuakePath + "xring_" + Crack : ground ? QuakePath + "xring_all_" + RelayBase : QuakePath + "xring_all_" + RelayFront)
                    : (warning ? QuakePath + "triplering_" + Crack : ground ? QuakePath + "triplering_" + RelayBase : QuakePath + "triplering_" + RelayFront);
                for (int arm = 0; arm < arms; arm++)
                {
                    float rad = (angle + arm * 360f / arms) * Mathf.Deg2Rad;
                    Impact(clip, x + radius * Mathf.Cos(rad), y - radius * ErgonRules.Rate * Mathf.Sin(rad),
                        warning ? ms : age, type == 3 ? .55f : 1, 1, warning);
                }
            }

            void ImpactBand(bool ground, float x, float y, float lo, float hi, float age, bool rain)
            {
                // Stable spacing instead of random samples each frame. Distances are map radii.
                int rows = Mathf.Clamp(Mathf.CeilToInt((hi - lo) / 240), 1, 3);
                for (int r = 0; r < rows; ++r)
                {
                    float radius = Mathf.Lerp(lo, hi, (r + .5f) / rows);
                    int count = Mathf.Clamp(Mathf.CeilToInt(2 * Mathf.PI * radius / 180), 4, 32);
                    for (int j = 0; j < count; j++)
                    {
                        float a = (j + .5f * r) * 360f / count;
                        if (!rain) StoneAt(ground, x, y, radius, a, age, .5f);
                        else
                        {
                            float rad = a * Mathf.Deg2Rad;
                            Impact(ground ? RainBase : RainFront, x + radius * Mathf.Cos(rad),
                                y - radius * ErgonRules.Rate * Mathf.Sin(rad), age, .8f, (j & 1) == 0 ? 1 : -1);
                        }
                    }
                }
            }

            void StoneAt(bool ground, float x, float y, float radius, float angle, float age, float scale)
            {
                float rad = angle * Mathf.Deg2Rad, dx = Mathf.Cos(rad), dy = Mathf.Sin(rad);
                string clip = Mathf.Abs(dy) < .38f
                    ? (ground ? Stone + "sidea_00_full" : Stone + "sidea_02_full")
                    : dy > 0 ? (ground ? Stone + "sideup_00_full" : Stone + "sideup_02_full")
                    : (ground ? Stone + "sidedown_00_full" : Stone + "sidedown_02_full");
                Impact(clip, x + radius * dx, y - radius * ErgonRules.Rate * dy, age, scale, dx < 0 ? -1 : 1);
            }

            static readonly bool ImpactQa = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_IMPACTS") == "1";
            readonly System.Collections.Generic.HashSet<int> impactShots = new System.Collections.Generic.HashSet<int>();
            int impactKind, impactFrame = -1;

            void Impact(string clip, float x, float y, float age, float scale, int dir, bool loop = false)
            {
                var point = ErScreen(x, y);
                var view = GUI.matrix.MultiplyPoint3x4(point);
                if (view.x < -.5f * Screen.width || view.x > 1.5f * Screen.width ||
                    view.y < -.5f * Screen.height || view.y > 1.8f * Screen.height) return;
                bool drawn = A.DrawEffect(clip, age * .001f, point, scale * A.NfK(clip), dir, Color.white, loop);
                if (ImpactQa && impactKind >= 0 && drawn && impactFrame != Time.frameCount && !impactShots.Contains(impactKind)
                    && view.x > Screen.width * .22f && view.x < Screen.width * .78f
                    && view.y > Screen.height * .36f && view.y < Screen.height * .78f && age >= 14 && !loop)
                {
                    impactShots.Add(impactKind);
                    impactFrame = Time.frameCount;
                    Debug.Log($"[ERGON_IMPACT] tick={A.sim.TickIndex} kind={impactKind} act={A.sim.ErgonAction} clip={clip} px={x:F0},{y:F0}");
                    Qa.Capture($"ergon-impact-{impactKind}-t{A.sim.TickIndex}.png");
                }
            }
        }
    }
}
