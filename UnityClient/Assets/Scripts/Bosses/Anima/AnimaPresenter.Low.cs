using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v122: Anima phase 1 low attack ATTACK 11 Width_laser, drawn with its source effects (Tools/ImportAnimaLow.py ->
    // Resources/NabelAnimaLow) and the source [CREATE SIMPLE WARNING] layers (RaidDemoApp.SimpleWarning.cs).
    // Server rules and every source reference: RaidSimulation.AnimaLow.cs. Map px are shown at this screen's scale
    // (56 px per world x unit / 85 map px, WorldScreenY per world y unit / 70 map px).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            bool animaLowLoaded;

            void LoadAnimaLowArt()
            {
                if (animaLowLoaded)
                {
                    return;
                }

                animaLowLoaded = true;
                var doc = Resources.Load<TextAsset>("NabelAnimaLow/manifest");

                if (doc != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                    {
                        A.fx[e.id] = e;
                    }
                }
            }
            float AlFitX => 56f / RaidSimulation.AnimaLowPxX;
            float AlFitY => A.WorldScreenY / RaidSimulation.AnimaLowPxY;

            // map px offset -> screen offset (map y grows downward like the screen's)
            Vector2 AlScreen(float px, float py) => new Vector2(px * AlFitX, py * AlFitY);

            void AlDraw(string id, float age, Vector2 at, float scale, bool loop)
            {
                if (age >= 0)
                {
                    A.DrawEffect(id, age, at, scale * AlFitX, 1, Color.white, loop);
                }
            }

            void AlCircle(Vector2 at, float radiusPx, float age, float time, float post, int tone)
            {
                A.DrawSimpleWarningCircle(
                    at,
                    radiusPx * 2 * AlFitX,
                    age,
                    time,
                    post,
                    tone); // v128: the source CIRCLE warning (0.29-deep ellipse), as on Nabel's 1:1 maps
            }

            // [SIMPLE WARNING AREA GENERATOR] ... [MOVABLE POS ONLY]: an explosion is made only on a walkable map position
            static bool AlMovable(float px, float py) => px >= 10f && px <= 1520f && py >= 200f && py <= 580f;

            void AlBoomAt(float px, float py, float age, float scale)
            {
                if (AlMovable(px, py))
                {
                    AlDraw("al_boom", age, AlPoint(px, py), scale, false);
                }
            }

            // v128: a BOX warning from 'from' along screen direction 'deg' (degrees), 'len' long and 'width' wide. It is drawn around its
            //  midpoint with RotateLocal: the Unity pivot rotation takes its pivot in screen space, so under the follow camera every line
            //  turned about a displaced point (bent / missing lines), and a box laid out from a far-off start could be culled before rotating.
            void AlLineBox(
                Vector2 from,
                float deg,
                float len,
                float width,
                float age,
                float time,
                float post,
                int tone,
                bool noGauge = false)
            {
                float r = deg * Mathf.Deg2Rad;
                var mid = from + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * len * .5f;
                var save = GUI.matrix;
                RotateLocal(deg, mid);
                A.DrawSimpleWarningBox(mid, len, width, age, time, post, tone, noGauge);
                GUI.matrix = save;
            }

            void AlBoom(Vector2 at, float age, float scale)
            {
                AlDraw("al_boom_bottom", age, at, scale, false);
                AlDraw("al_boom", age, at, scale, false);
            }

            // v131 (user: "큐브 색 -- 원작의 분홍 발광"): the white-pink glow round the cubes in the reference is not the cube art but the
            //  AnimaEnergeCube_Change_00 flash ("al_change") every cube object creates when it changes action, and Anima's recall burst
            //  (EnergyRecall01_04, "al_recall") when cubes come back to her. Times / places / scales from the object actions
            //  (Research/nabel-ai-20261111/*objects-dump.txt): see each use below. A one-shot effect with the source
            //  [CREATE FADE IN] / [DELETE FADE OUT] (s).
            void AlFlash(string id, float age, Vector2 at, float scale, float fadeIn = 0, float fadeOut = 0)
            {
                BkEffect e;

                if (age < 0 || !A.fx.TryGetValue(id, out e))
                {
                    return;
                }

                float len = EffectLength(e);

                if (age >= len)
                {
                    return;
                }

                float a = 1;

                if (fadeIn > 0)
                {
                    a = Mathf.Min(a, age / fadeIn);
                }

                if (fadeOut > 0)
                {
                    a = Mathf.Min(a, (len - age) / fadeOut);
                }

                A.DrawEffect(id, age, at, scale * AlFitX, 1, new Color(1, 1, 1, Mathf.Clamp01(a)), false);
            }

            static Vector2 AlMapPx(Vector2 world) => new Vector2(
                world.x * RaidSimulation.AnimaLowPxX + 760f,
                390f - world.y * RaidSimulation.AnimaLowPxY);

            Vector2 AnimaRecallPoint => A.ScreenPoint(A.sim.Boss.Position) - new Vector2(
                0,
                70 * AlFitY); // [POS] TARGET 0 TARGET 0 TARGET 70 on Anima
                              // A flash that starts when its zone has only a moment left (a flight start or a return): kept here and drawn to its end.
            struct AlLinger
            {
                public string id;
                public float px, py, up, scale, start;
            }
            readonly System.Collections.Generic.Dictionary<long, AlLinger> alLinger = new System.Collections.Generic.Dictionary<long, AlLinger>();
            readonly System.Collections.Generic.List<long> alLingerDone = new System.Collections.Generic.List<long>();

            void AlOnce(long key, string id, Vector2 mapPx, float up, float scale, float since)
            {
                if (since < 0 || since > .5f || alLinger.ContainsKey(key))
                {
                    return;
                }

                alLinger[key] = new AlLinger
                {
                    id = id,
                    px = mapPx.x,
                    py = mapPx.y,
                    up = up,
                    scale = scale,
                    start = A.PresentationVisualTick / 60f - since
                };
            }

            void DrawAnimaLowLinger()
            {
                if (alLinger.Count == 0)
                {
                    return;
                }

                float now = A.PresentationVisualTick / 60f;
                alLingerDone.Clear();

                foreach (var kv in alLinger)
                {
                    var l = kv.Value;
                    BkEffect e;
                    float t = now - l.start;

                    if (!A.fx.TryGetValue(l.id, out e) || t < -1f || t >= EffectLength(e))
                    {
                        alLingerDone.Add(kv.Key);
                        continue;
                    }

                    AlFlash(l.id, t, AlPoint(l.px, l.py) - new Vector2(0, l.up * AlFitY), l.scale);
                }

                foreach (var k in alLingerDone)
                {
                    alLinger.Remove(k);
                }
            }

            // v123 ATTACK 17 Front_Throw (RaidSimulation.AnimaLow.cs): warning box, the thirty cubes behind her, the thrown balls,
            //  the explosions drawn over the box, the following double circle with its falling cube and the floor it leaves.
            static float AlHash(int a, int b, int c)
            {
                unchecked
                {
                    uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791);
                    h ^= h >> 13;
                    h *= 0x5bd1e995;
                    h ^= h >> 15;
                    return (h & 0xffffff) / 16777216f;
                }
            }

            Vector2 AlPoint(float px, float py) => A.ScreenPoint(new Vector2(
                (px - 760f) / RaidSimulation.AnimaLowPxX,
                (390f - py) / RaidSimulation.AnimaLowPxY));

            bool DrawAnimaFrontThrowZone(AttackZone z, float age, float tell, Vector2 at)
            {
                if (z.Tag == RaidSimulation.AnimaFtWarn)
                {
                    A.DrawSimpleWarningBox(at, 1300 * AlFitX, 400 * AlFitY, age, 4.05f, .5f, 0);
                    return true; // BOX 1300 x 400, 4050 ms (+500)
                }

                if (z.Tag == RaidSimulation.AnimaFtClock)
                {
                    var dest = (Vector2)z.Offset;
                    int dir = z.Facing;

                    // thirty cubes: one every 20 ms from 1660 ms, 150-250 px behind her, rising 250 px in 600 ms; destroyed at 7020 ms
                    if (age < 7.02f)
                    {
                        for (int i = 0; i < 30; i++)
                        {
                            float born = 1.66f + .02f * i, a = age - born;

                            if (a < 0)
                            {
                                continue;
                            }

                            var p = AlPoint(
                                dest.x - dir * (150f + 100f * AlHash(z.Id, i, 1)),
                                dest.y + (AlHash(z.Id, i, 2) * 20f - 10f) * i);
                            float rise = Mathf.Clamp01(a / .6f);

                            if (a < .6f)
                            {
                                AlDraw("al_cube_in", a, p - new Vector2(0, 250 * AlFitY * rise), .9f, true);
                            }
                            else
                            {
                                AlDraw("al_cube", a - .6f, p - new Vector2(0, 250 * AlFitY), .9f, true);
                                AlFlash("al_change", a - .6f, p - new Vector2(0, 250 * AlFitY), .9f);
                            } // v131 attack_7 anti_custom_00 [FRAME] 0
                        }
                    }

                    // from 4920 ms: every 200 ms explosions over the two generator boxes (centres +100 / +600 px in front, 750 x 400, scale 0.7-0.8)
                    for (int tick = 0; tick < 12; tick++)
                    {
                        float a = age - (4.92f + .2f * tick);

                        if (a < 0 || a > 1.13f)
                        {
                            continue;
                        }

                        for (int g = 0; g < 2; g++)
                        {
                            for (int k = 0; k < 13; k++)
                            {
                                int seed = tick * 100 + g * 20 + k;
                                float fx = (g == 0
                                    ? 100f
                                    : 600f) + (AlHash(z.Id, seed, 3) - .5f) * 750f,
                                    fy = (AlHash(z.Id, seed, 4) - .5f) * 400f;
                                AlDraw("al_boom", a, AlPoint(dest.x + dir * fx, dest.y + fy), .7f + .1f * AlHash(z.Id, seed, 5), false);
                            }
                        }
                    }

                    A.NabelCue("ft" + z.Id, "ENGRAVED_ANIMA_VO_SKILL_03", age, .72f, .6f);
                    A.NabelCue("ft" + z.Id, "R_ENGRAVED_ANIMA_MINI_CUBE_APPEAR", age, 1.66f, .35f);
                    A.NabelCue("ft" + z.Id, "R_ENGRAVED_ANIMA_EXP_S", age, 4.92f, .4f);
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaFtBall)
                {
                    // the ball flies 600 ms from its cube (250 px up) to the landing, then Boom_00 + BoomBottom_02
                    if (age >= 0 && age < tell)
                    {
                        float t = age / tell;
                        var from = A.ScreenPoint(z.Center + z.Offset) - new Vector2(0, 250 * AlFitY);
                        AlDraw("al_cube", age, Vector2.Lerp(from, at, t), .6f, true);
                    }
                    else if (age >= tell)
                    {
                        AlDraw("al_ball_boom_bottom", age - tell, at, 1f, false);
                        AlDraw("al_ball_boom", age - tell, at, 1f, false);
                    }

                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaFtBack)
                {
                    return true; // [IS BACKPOS] hit: nothing of its own is drawn
                }

                if (z.Tag == RaidSimulation.AnimaFtDrop)
                {
                    // CIRCLE 600 + CIRCLE 400 for 3000 ms (+200); the cube falls from 1000 px in the last 500 ms; boom at scale 2
                    if (age >= 0 && age < tell)
                    {
                        AlCircle(at, 300, age, 3f, .2f, 0);
                        AlCircle(at, 200, age, 3f, .2f, 0);

                        if (age >= 3f)
                        {
                            AlDraw("al_cube", age - 3f, at - new Vector2(0, 1000 * AlFitY * (1 - (age - 3f) / .5f)), 1f, true);
                        }
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, 2f);
                    }

                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaFtPoison)
                {
                    // the floor: Flooring1Phase_00 at scale 0.7, laid 180 x 90 px apart inside the 600 px circle, for 4000 ms (drawn once, by the last tick's zone)
                    if (z.SourceAction == 6)
                    {
                        for (int i = -2; i <= 2; i++)
                        {
                            for (int j = -3; j <= 3; j++)
                            {
                                float ox = i * 180f + (j % 2 != 0 ? 90f : 0f), oy = j * 90f;

                                if (ox * ox + oy * oy > 300f * 300f)
                                {
                                    continue;
                                }

                                AlDraw("al_poison_floor", age, at + AlScreen(ox, oy), .7f, true);
                            }
                        }
                    }

                    return true;
                }

                return false;
            }

            // v124 ATTACK 3 Big_Cube (RaidSimulation.AnimaLow.cs): the big cube over the centre, the ring warnings and their waves,
            //  and the floor cubes returning to Anima (the hops reuse the Width_laser hop drawing).
            bool DrawAnimaBigCubeZone(AttackZone z, float age, float tell, Vector2 at)
            {
                // v131 Anima's recall burst when the floor cubes are back: big_cube_3.act [FRAME] 28 (7030 + 2670 ms), cube_spear_3.act
                //  [FRAME] 23 (9790 + 2160 ms)
                if (z.Tag == RaidSimulation.AnimaBcClock || z.Tag == RaidSimulation.AnimaCsClock)
                {
                    AlFlash("al_recall", age - (z.Tag == RaidSimulation.AnimaBcClock ? 9.7f : 11.95f), AnimaRecallPoint, 1);
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaBcDrop)
                {
                    // CIRCLE 1000 for 2500 ms (+200); the cube hangs 400 px up, grows to 1.5 in 3000 ms and drops in the last 300 ms; boom at 150 %
                    if (age >= 0 && age < tell)
                    {
                        AlCircle(at, 500, age, tell, .2f, 0);
                        float h = age < 2.2f ? 400f : 400f * (1 - (age - 2.2f) / .3f);
                        AlDraw("al_big_cube", age, at - new Vector2(0, h * AlFitY), Mathf.Lerp(1f, 1.5f, Mathf.Clamp01(age / 3f)), true);
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, 1.5f);
                    }

                    A.NabelCue("bc" + z.Id, "R_ENGRAVED_ANIMA_CUBE_EXP_L", age, tell, .5f);
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaBcRing)
                {
                    float min = z.HalfSize.x * RaidSimulation.AnimaLowPxX,
                        stepPx = z.HalfSize.y > 0
                        ? z.HalfSize.y * RaidSimulation.AnimaLowPxX
                        : 125f;

                    if (tell > .01f && z.SourceAction != RaidSimulation.AnimaRingNoWarning && age >= 0 && age < tell + .2f)
                    {
                        A.DrawSimpleWarningRing(
                            at,
                            3000 * AlFitX,
                            2 * min * AlFitX,
                            age,
                            tell,
                            .2f,
                            0); // RING 3000 / (1000 | 450), 1500 ms (+200)
                    }

                    if (age >= tell)
                    {
                        for (int wave = 0; wave < 8; wave++)
                        { // eight waves 100 ms apart: explosions along the band's middle
                            float a = age - tell - .1f * wave;

                            if (a < 0 || a > 1.13f)
                            {
                                continue;
                            }

                            float r = min + stepPx * (wave + 1) - stepPx;

                            if (r > 1500f)
                            {
                                continue;
                            }

                            int n = Mathf.Max(6, Mathf.RoundToInt(2 * Mathf.PI * r / 300f));
                            float rcx = z.Center.x * RaidSimulation.AnimaLowPxX + 760f, rcy = 390f - z.Center.y * RaidSimulation.AnimaLowPxY;

                            for (int k = 0; k < n; k++)
                            {
                                float th = 2 * Mathf.PI * k / n + wave * .37f;
                                AlBoomAt(rcx + r * Mathf.Cos(th), rcy + r * .29f * Mathf.Sin(th), a, .7f + .1f * AlHash(z.Id, wave, k));
                            }
                        }
                    }

                    A.NabelCue("bc" + z.Id, "R_ENGRAVED_ANIMA_EXP_S", age, tell, .4f);
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaBcReturn || z.Tag == RaidSimulation.AnimaBcReturnParry)
                {
                    // the floor cube rises 80 px, BOX warning from the cube to Anima (40 px wide; VIOLET for the parry cube), then it flies to her in 350 ms
                    bool violet = z.Tag == RaidSimulation.AnimaBcReturnParry;
                    float r = z.RotationDegrees * Mathf.Deg2Rad;
                    var dirScreen = AlScreen(Mathf.Cos(r), Mathf.Sin(r));
                    float len = z.HalfSize.x * RaidSimulation.AnimaLowPxX * dirScreen.magnitude,
                        deg = Mathf.Atan2(
                        dirScreen.y,
                        dirScreen.x) * Mathf.Rad2Deg;
                    var unit = dirScreen.normalized;

                    if (age >= 0 && age < tell)
                    {
                        AlLineBox(at, deg, len, 40 * AlFitY, age, violet ? 1f : .6f, .2f, violet ? 1 : 5, !violet); // Asrahan_Black
                        AlDraw("al_cube", age, at - new Vector2(0, 80 * AlFitY * Mathf.Clamp01(age / .2f)), .8f, true);
                    }
                    else if (age >= tell && age < tell + .35f)
                    {
                        AlDraw(
                            "al_cube_shoot",
                            age - tell,
                            at + unit * len * ((age - tell) / .35f) - new Vector2(0, 80 * AlFitY),
                            .8f,
                            true);
                    }

                    if (age >= tell)
                    {
                        AlOnce(
                            ((long)z.Id << 4) | 1,
                            "al_recall",
                            AlMapPx(z.Center),
                            80,
                            .3f,
                            age - tell); // v131 attack_2 custom_00 / 01 (antimatter_bottom): recall 30 % on the cube as it leaves
                    }

                    return true;
                }

                return false;
            }

            internal bool DrawAnimaLowZone(AttackZone z)
            {
                if (z.Tag == null || !z.Tag.StartsWith("AnimaWl", StringComparison.Ordinal))
                {
                    return false;
                }

                LoadAnimaLowArt();
                float age = z.Age, tell = z.Telegraph;
                var at = A.ScreenPoint(z.Center);
                float saved = A.partySkillOpacity;
                A.partySkillOpacity = 1;

                if (DrawAnimaFrontThrowZone(z, age, tell, at))
                {
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (DrawAnimaBigCubeZone(z, age, tell, at))
                {
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaOcClock)
                { // v131 out_corn_2 / out_corn_3.act [FRAME] 31 (2770 ms into actions 2 and 3): Anima's recall burst
                    AlFlash("al_recall", age - 8.7f, AnimaRecallPoint, 1);
                    AlFlash("al_recall", age - 14.63f, AnimaRecallPoint, 1);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaClClock || z.Tag == RaidSimulation.AnimaA10Clock)
                {
                    A.partySkillOpacity = saved;
                    return true;
                } // clocks only (A10: v171, the body animation)
                  // v129 ATTACK 21 Attack_11 (RaidSimulation.AnimaLow.cs): held member's red circle, clones (copies of the held member), safe cubes and
                  //  shields, antiboom cubes, the bigcube circle and the anti cubes with their violet lines.
                if (z.Tag == RaidSimulation.AnimaA11Clock)
                {
                    if (age >= RaidSimulation.AnimaA11Hold + RaidSimulation.AnimaA11HoldMove && age < RaidSimulation.AnimaA11Release)
                    {
                        var h = A.sim.AnimaA11HeldPx(z);
                        A.DrawSimpleWarningCircleAt(AlPoint(h.x, h.y), 100 * AlFitX, 0, 1, 1, 0);
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA11Clone)
                {
                    var held = A.sim.Players.Find(p => p.Id == z.TargetId);
                    float k = Mathf.Clamp01(age / .5f);
                    var pos = Vector2.Lerp(z.Center + z.Offset, z.Center, k * k);

                    if (held != null && age >= 0)
                    {
                        var copy = held.Clone();
                        copy.Position = pos;
                        Vector2 real;
                        bool had = A.displayPositions.TryGetValue(held.Id, out real);
                        A.displayPositions[held.Id] = pos;
                        var col = GUI.color;
                        GUI.color = new Color(.75f, .6f, 1f, .7f);
                        A.DrawPlayer(copy);
                        GUI.color = col; // player_clone: [ANIMATION COPY AND DRAW] with a glitch
                        if (had)
                        {
                            A.displayPositions[held.Id] = real;
                        }
                        else
                        {
                            A.displayPositions.Remove(held.Id);
                        }

                        if (age >= .5f)
                        {
                            A.DrawSimpleWarningCircleAt(A.ScreenPoint(pos), 100 * AlFitX, 0, 1, 1, 0);
                        }
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA11Safe)
                {
                    if (z.TargetId >= 0)
                    {
                    } // v133c the shield is drawn around the body (DrawAnimaBodyShields)
                    else if (age >= 0 && age < .54f)
                    {
                        float t = age / .54f;
                        var from = A.ScreenPoint(z.Center + z.Offset);
                        AlDraw("al_cube_in", age, Vector2.Lerp(from, at, t) - new Vector2(0, (150 * 4 * t * (1 - t)) * AlFitY), 1, true);
                    }
                    else if (age >= .54f)
                    {
                        A.DrawSimpleWarningCircleAt(at, 100 * AlFitX, 0, 1, 1, 3);
                        AlDraw("al_cube_in", age, at - new Vector2(0, 50 * AlFitY), 1, true);
                    } // GREEN CIRCLE 100, floating 50
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA11Bomb)
                {
                    if (age >= 0 && age < .96f)
                    {
                        float t = age / .96f;
                        var from = A.ScreenPoint(z.Center + z.Offset);
                        AlDraw("al_cube", age, Vector2.Lerp(from, at, t) - new Vector2(0, (175 * 4 * t * (1 - t)) * AlFitY), .8f, true);
                    }
                    else if (age >= .96f && age < tell)
                    {
                        AlDraw("al_floor_loop", age - .96f, at, .8f, true);
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, .8f);
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA11Big)
                { // bigcubeland bigcube: CIRCLE 800 for 4500 ms (+200), then the explosion
                    if (age >= 0 && age < tell)
                    {
                        AlCircle(at, 400, age, tell, .2f, 0);
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, 2f);
                    }

                    A.NabelCue("a11b" + z.Id, "R_ENGRAVED_ANIMA_CUBE_EXP_L", age, tell, .5f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA11Line)
                { // anti cube: rises 70 px (540 ms), VIOLET BOX 50 wide to its target for 4500 ms (+500), then flies there
                    float r = z.RotationDegrees * Mathf.Deg2Rad;
                    var d = AlScreen(Mathf.Cos(r), Mathf.Sin(r));
                    float len = z.HalfSize.x * RaidSimulation.AnimaLowPxX * d.magnitude, deg = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    bool stopped = (z.SourceAction & 16) != 0;

                    if (age < 0 && age >= -RaidSimulation.AnimaA11Rise)
                    {
                        float t = (age + RaidSimulation.AnimaA11Rise) / RaidSimulation.AnimaA11Rise;
                        AlDraw("al_cube_in", age + RaidSimulation.AnimaA11Rise, at - new Vector2(0, 70 * AlFitY * t), 1, true);
                    }
                    else if (age >= 0 && age < tell)
                    {
                        AlLineBox(at, deg, len, 50 * AlFitY, age, tell, .5f, 1);
                        AlDraw("al_cube", age, at - new Vector2(0, 70 * AlFitY), 1, true);
                        AlFlash("al_change", age, at - new Vector2(0, 70 * AlFitY), 1);
                    } // v131 attack_11 anti_custom_00 on set
                    else if (age >= tell && age < tell + z.ActiveTime && !stopped)
                    {
                        AlDraw(
                            "al_cube_shoot",
                            age - tell,
                            A.ScreenPoint(RaidSimulation.AnimaA11CubeAt(z)) - new Vector2(0, 70 * AlFitY),
                            1,
                            true);
                    }

                    A.NabelCue("a11l" + z.Id, "R_ENGRAVED_ANIMA_CUBE_SHOT_M_01", age, tell, .2f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA9Clock)
                { // v127 Attack_9: the rising cubes of the three revolving points, the hanging cube, the floor cubes
                    if (age >= 3.2f && age < 13.3f)
                    {
                        for (int k = 1; k <= 63; k++)
                        {
                            float a9 = age - (3.12f + .15f * k);

                            if (a9 < 0 || a9 >= .54f)
                            {
                                continue;
                            }

                            for (int pt = 0; pt < 3; pt++)
                            {
                                var c9 = RaidSimulation.AnimaAttack9Cube(pt, k);
                                AlDraw("al_cube_in", a9, AlPoint(c9.x, c9.y) - new Vector2(0, 75 * AlFitY * (a9 / .54f)), 1f, true);
                            }
                        }
                    }

                    float b9 = age - RaidSimulation.AnimaAttack9Act2;

                    if (age >= RaidSimulation.AnimaAttack9Act1 && b9 < 3.7f)
                    {
                        AlDraw("al_cube", age, AlPoint(760f, 390f) - new Vector2(0, 70 * AlFitY), 1f, true);
                    }

                    if (b9 >= 4.3f && b9 < 6.95f)
                    {
                        for (int b = 0; b < 24; b++)
                        {
                            float landed = b9 - (b % 2 == 0 ? 4.3f : 5.7f);

                            if (landed < 0)
                            {
                                continue;
                            }

                            var f9 = RaidSimulation.AnimaAttack9Floor(b, 2);
                            AlDraw("al_floor_loop", landed, AlPoint(f9.x, f9.y), .8f, true);
                        }
                    }

                    // v131 change flashes: rev_anti anti_custom_01 flashes on set (the cube becomes an energy cube as its line appears) and at
                    //  [FRAME] 29 where it reaches Anima (80 %, fade in / out 100 ms); the hanging cube (anti) flashes 200 % on each kick
                    //  (custom_00 / custom_01 on set) and 100 % as it goes (custom_02 [FRAME] 0); attack_9_2.act [FRAME] 43 (8730 ms) recall on Anima.
                    if (age >= 3.7f && age < 15.6f)
                    {
                        for (int k = 1; k <= 63; k++)
                        {
                            float ls = 3.12f + .15f * k + .54f, t0 = age - ls, t1 = age - ls - 1.74f;

                            if (t0 < 0 || t1 > 1.2f)
                            {
                                continue;
                            }

                            for (int pt = 0; pt < 3; pt++)
                            {
                                var c9 = RaidSimulation.AnimaAttack9Cube(pt, k);
                                AlFlash("al_change", t0, AlPoint(c9.x, c9.y) - new Vector2(0, 75 * AlFitY), 1);
                            }

                            if (t1 >= 0)
                            {
                                AlFlash(
                                    "al_change",
                                    t1,
                                    AlPoint(760f, 390f) - new Vector2(0, 75 * AlFitY),
                                    .8f,
                                    .1f,
                                    .1f); // the three cubes of one volley arrive together
                            }
                        }
                    }

                    var hang9 = AlPoint(760f, 390f) - new Vector2(0, 70 * AlFitY);
                    AlFlash("al_change", b9 - 2.3f, hang9, 2f);
                    AlFlash("al_change", b9 - 3.7f, hang9, 2f);
                    AlFlash("al_change", b9 - 3.7f, hang9, 1f);
                    AlFlash("al_recall", b9 - 8.73f, AnimaRecallPoint, 1);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA9Kick)
                { // CIRCLE 300 on the hanging cube, explosion on the kick
                    if (age >= 0 && age < tell)
                    {
                        AlCircle(at, 150, age, tell, .1f, 0);
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, 1f);
                    }

                    A.NabelCue("a9k" + z.Id, "R_ENGRAVED_ANIMA_CUBE_EXP_L", age, tell, .5f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA9Line
                    || z.Tag == RaidSimulation.AnimaA9Return
                    || z.Tag == RaidSimulation.AnimaA9ReturnParry)
                {
                    // rev_anti: BOX from the cube to Anima -- 30 px, 1200 ms, red, flight 540 ms (type 0) / 10 px, 1800 ms, black or VIOLET, flight 350 ms (the return)
                    bool line9 = z.Tag == RaidSimulation.AnimaA9Line, vio9 = z.Tag == RaidSimulation.AnimaA9ReturnParry;
                    float r9 = z.RotationDegrees * Mathf.Deg2Rad;
                    var d9 = AlScreen(Mathf.Cos(r9), Mathf.Sin(r9));
                    float l9 = z.HalfSize.x * RaidSimulation.AnimaLowPxX * d9.magnitude,
                        g9 = Mathf.Atan2(d9.y, d9.x) * Mathf.Rad2Deg,
                        fly = line9
                        ? .54f
                        : .35f,
                        up = (line9 ? 75f : 80f) * AlFitY;
                    var u9 = d9.normalized;

                    if (age >= 0 && age < tell)
                    {
                        AlLineBox(at, g9, l9, (line9 ? 30 : 10) * AlFitY, age, tell, .2f, vio9 ? 1 : line9 ? 0 : 5, !line9 && !vio9);
                        AlDraw("al_cube", age, at - new Vector2(0, line9 ? up : up * Mathf.Clamp01(age)), line9 ? 1f : .8f, true);
                    }
                    else if (age >= tell && age < tell + fly)
                    {
                        AlDraw(
                            "al_cube_shoot",
                            age - tell,
                            at + u9 * l9 * ((age - tell) / fly) - new Vector2(0, up),
                            line9 ? 1f : .8f,
                            true);
                    }

                    if (!line9 && age >= tell)
                    {
                        AlOnce(
                            ((long)z.Id << 4) | 3,
                            "al_recall",
                            AlMapPx(z.Center),
                            80,
                            .3f,
                            age - tell); // v131 attack_9 anti_custom_04 RECALL_EFFECT (30 %) as the floor cube leaves
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaDsClock)
                { // v126 Diagonal_Spear: the field tint (BOX 2100 x 500, no gauge) and the big cube of the third action
                    float t1 = age - .4f, t2 = age - RaidSimulation.AnimaDiagonalAct2 - .1f, t3 = age - RaidSimulation.AnimaDiagonalAct3;
                    var mid = AlPoint(850f, 390f);

                    if (t1 >= 0 && t1 < 1.9f)
                    {
                        A.DrawSimpleWarningBox(mid, 2100 * AlFitX, 500 * AlFitY, t1, 1.9f, 0, 0, true);
                    }

                    if (t2 >= 0 && t2 < 1.5f)
                    {
                        A.DrawSimpleWarningBox(mid, 2100 * AlFitX, 500 * AlFitY, t2, 1.5f, 0, 0, true);
                    }

                    if (z.SourceAction != 9 && t3 >= 0 && t3 < 1.46f)
                    {
                        AlDraw(
                            "al_big_cube",
                            t3,
                            AlPoint(760f, 390f) - new Vector2(0, (500f - 350f * Mathf.Clamp01(t3 / .5f)) * AlFitY),
                            .5f,
                            true); // attack_2 bigcube: the same frames at [IMAGE RATE] 0.5
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaDsBand)
                { // two warned areas round the safe strip; they recede 50 / 100 px in 1000 ms, gauge from 1000 ms for 900 ms
                    var o = (Vector2)z.Offset;
                    int type = z.SourceAction / 2;
                    float sg = z.SourceAction % 2 == 0 ? -1f : 1f, k = Mathf.Clamp01(age);
                    k *= k;

                    if (age >= 0 && age < 2f)
                    {
                        if (type == 0)
                        {
                            float cy = o.y + sg * (150f + 50f * k), top = Mathf.Max(200f, cy - 150f), bot = cy + 150f;

                            if (bot > top)
                            {
                                var c = AlPoint(760f, (top + bot) * .5f);
                                float w = 5000 * AlFitX, h = (bot - top) * AlFitY;

                                if (age < 1f)
                                {
                                    A.DrawSimpleWarningBox(c, w, h, age, 2f, 0, 0, true);
                                }
                                else
                                {
                                    A.DrawSimpleWarningBox(c, w, h, age - 1f, .9f, 0, 0);
                                }
                            }
                        }
                        else
                        {
                            float cx = o.x + sg * (1000f + 100f * k);
                            var c = AlPoint(cx, 500f);
                            float w = 2000 * AlFitX, h = 600 * AlFitY;

                            if (age < 1f)
                            {
                                A.DrawSimpleWarningBox(c, w, h, age, 2f, 0, 0, true);
                            }
                            else
                            {
                                A.DrawSimpleWarningBox(c, w, h, age - 1f, .9f, 0, 0);
                            }
                        }
                    }

                    if (age >= tell && age < tell + 1.7f)
                    { // the explosions march outward: 10 columns every 50 ms (400 x 40, ten each) / 5 rows every 50 ms (1600 x 40, fifteen each)
                        if (type == 1)
                        {
                            for (int n = 0; n < 10; n++)
                            {
                                float a = age - tell - .05f * (n + 1);

                                if (a < 0 || a > 1.13f)
                                {
                                    continue;
                                }

                                float cx = o.x + sg * (150f + 100f * n);

                                for (int m = 0; m < 10; m++)
                                {
                                    AlBoomAt(cx, 240f + 40f * m + 20f, a, .7f + .1f * AlHash(z.Id, n, m));
                                }
                            }
                        }
                        else
                        {
                            for (int n = 0; n < 5; n++)
                            {
                                float a = age - tell - .05f * (n + 1);

                                if (a < 0 || a > 1.13f)
                                {
                                    continue;
                                }

                                float cy = o.y + sg * (75f + 75f * n);

                                for (int m = 0; m < 15; m++)
                                {
                                    AlBoomAt(1600f * (m + .5f) / 15f, cy, a, .7f + .1f * AlHash(z.Id, n, m));
                                }
                            }
                        }
                    }

                    A.NabelCue("ds" + z.Id, "R_ENGRAVED_ANIMA_EXP_S", age, tell, .4f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaDsSlash)
                { // CIRCLE 1000 at the centre, VIOLET, 740 ms (+200)
                    if (age >= 0 && age < tell + .2f)
                    {
                        AlCircle(at, 500, age, tell, .2f, 1);
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaClLine || z.Tag == RaidSimulation.AnimaClLineParry)
                { // v126 Cube_laser cube: BOX to its aim point, 50 px wide, 1900 | 1400 ms (+200), then it flies there in 500 ms
                    bool vio = z.Tag == RaidSimulation.AnimaClLineParry;
                    float ra = z.RotationDegrees * Mathf.Deg2Rad;
                    var ds = AlScreen(Mathf.Cos(ra), Mathf.Sin(ra));
                    float ln = z.HalfSize.x * RaidSimulation.AnimaLowPxX * ds.magnitude, dg = Mathf.Atan2(ds.y, ds.x) * Mathf.Rad2Deg;
                    var un = ds.normalized;

                    // v131 attack_3 anti_custom_00 (energy cube) and anti_custom_01 (AttackCube, the flight) each flash on set
                    if (age >= 0 && age < tell)
                    {
                        AlLineBox(at, dg, ln, 50 * AlFitY, age, z.SourceAction >= 10 ? 1.4f : 1.9f, .2f, vio ? 1 : 0);
                        AlDraw("al_cube", age, at - new Vector2(0, 55 * AlFitY), 1f, true);
                        AlFlash("al_change", age, at - new Vector2(0, 55 * AlFitY), 1);
                    }

                    if (age >= tell)
                    {
                        AlOnce(((long)z.Id << 4) | 2, "al_change", AlMapPx(z.Center), 55, 1, age - tell);
                    }

                    // 2026-12-01 hit-sync: since v131 the flight sat in the 'else' of the line above and was never drawn -- the cube hit (a moving
                    //  [ATTACK BOX], up to 500 ms after the warning ended) with nothing on screen. The flying cube is at the server's box (LowCubeFlight).
                    float fly;

                    if (ProjectDawn.Network.AnimaSourceVisualRules.LowCubeFlight(z, age, out fly))
                    {
                        AlDraw("al_cube_shoot", age - tell, at + un * ln * fly - new Vector2(0, 55 * AlFitY), 1f, true);
                    }
                    else if (age < 0 && z.SourceAction < 10 && age >= -.95f)
                    {
                        AlDraw("al_cube_in", age + .95f, at - new Vector2(0, 55 * AlFitY * Mathf.Clamp01((age + .95f) / .6f)), 1f, true);
                    }

                    A.NabelCue("cl" + z.Id, "R_ENGRAVED_ANIMA_CUBE_SHOT_M_01", age, tell, .2f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaOcBurst)
                { // v126 out_corn: CIRCLE 800 for 2190 ms (+200); ArcRing generators (Boom_11_01, scale 0.7-0.8, 150 / 90) on the hit
                    if (age >= 0 && age < tell)
                    {
                        AlCircle(at, 400, age, tell, .2f, 0);
                    }
                    else if (age >= tell && age < tell + 1.13f)
                    {
                        AlBoom(at, age - tell, .8f);

                        for (int ring = 1; ring <= 2; ring++)
                        {
                            float rr = 150f * ring;
                            int n = Mathf.RoundToInt(2 * Mathf.PI * rr / 90f);
                            float bcx = z.Center.x * RaidSimulation.AnimaLowPxX + 760f, bcy = 390f - z.Center.y * RaidSimulation.AnimaLowPxY;

                            for (int k = 0; k < n; k++)
                            {
                                float th = 2 * Mathf.PI * k / n;
                                AlBoomAt(
                                    bcx + rr * Mathf.Cos(th),
                                    bcy + rr * .29f * Mathf.Sin(th),
                                    age - tell,
                                    .7f + .1f * AlHash(z.Id, ring, k));
                            }
                        }
                    }

                    A.NabelCue("oc" + z.Id, "R_ENGRAVED_ANIMA_CUBE_EXP_L", age, tell, .5f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaOcHop)
                { // v126 out_corn anti cube: flies from Anima in o:Time under a following CIRCLE 200, boom scale 0.8
                    if (age >= 0 && age < tell)
                    {
                        float t = age / tell;
                        var from = A.ScreenPoint(z.Center + z.Offset);
                        var under = Vector2.Lerp(from, at, t);
                        AlCircle(under, 100, age, tell, .2f, 0);
                        AlDraw("al_cube", age, under - new Vector2(0, (40 + 4 * 125 * t * (1 - t)) * AlFitY), 1, true);
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, .8f);
                    }

                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaA10Line)
                { // v125 Attack_10 cube: BOX 1800 x 50 for 2000 ms (+200), then 1800 px in 500 ms
                    float ra = z.RotationDegrees * Mathf.Deg2Rad;
                    var ds = AlScreen(Mathf.Cos(ra), Mathf.Sin(ra));
                    float ln = 1800f * ds.magnitude, dg = Mathf.Atan2(ds.y, ds.x) * Mathf.Rad2Deg;
                    var un = ds.normalized;

                    if (age >= 0 && age < tell)
                    {
                        AlLineBox(at, dg, ln, 50 * AlFitY, age, 2f, .2f, 0);
                        AlDraw("al_cube", age, at - new Vector2(0, 55 * AlFitY), 1f, true);
                    }
                    else if (age >= tell && age < tell + .5f)
                    {
                        AlDraw("al_cube_shoot", age - tell, at + un * ln * ((age - tell) / .5f) - new Vector2(0, 55 * AlFitY), 1f, true);
                    }

                    A.NabelCue("a10" + z.Id, "R_ENGRAVED_ANIMA_CUBE_SHOT_M_01", age, tell, .2f);
                    A.partySkillOpacity = saved;
                    return true;
                }

                if (z.Tag == RaidSimulation.AnimaWlCore)
                {
                    // -0.69 s: the cube appears and rises 50 px (Anti_basic); 0: energy cube + CIRCLE 600 warning; tell: explosion (boom scale 2)
                    var body = at - new Vector2(0, 50 * AlFitY);

                    if (age < 0)
                    {
                        float t = Mathf.Clamp01((age + .69f) / .6f);
                        AlDraw("al_cube_in", age + .69f, at - new Vector2(0, 50 * AlFitY * t), 1, true);
                    }
                    else if (age < tell)
                    {
                        AlCircle(at, 300, age, tell, .3f, 0);
                        AlDraw("al_cube", age, body, 1, true);
                        AlFlash("al_change", age, body, 1);
                    } // v131 attack_4 anti_custom_00 on set
                    else
                    {
                        AlBoom(at, age - tell, 2f);
                    }

                    A.NabelCue("wl" + z.Id, "R_ENGRAVED_ANIMA_MINI_CUBE_APPEAR", age + .77f, .08f, .4f);
                    A.NabelCue("wl" + z.Id, "R_ENGRAVED_ANIMA_CUBE_EXP_L", age, tell, .5f);
                }
                else if (z.Tag == RaidSimulation.AnimaWlHop)
                {
                    // 800 ms parabola (height 100 px) from the previous point to the landing, CIRCLE 300 warning, boom on landing
                    if (age >= 0 && age < tell)
                    {
                        AlCircle(at, 150, age, tell, .2f, 0);
                        float t = age / tell;
                        var from = A.ScreenPoint(z.Center + z.Offset);
                        AlDraw("al_cube", age, Vector2.Lerp(from, at, t) - new Vector2(0, (50 + 4 * 100 * t * (1 - t)) * AlFitY), 1, true);

                        if (z.SourceAction >= 200 && z.SourceAction < 210 && z.SourceAction % 2 == 0)
                        { // v131 Cube_Spear first hop: attack_0 custom_00 flashes as the cube fires (250 ms before landing)
                            float f = tell - .25f, tf = f / tell;
                            AlFlash(
                                "al_change",
                                age - f,
                                Vector2.Lerp(from, at, tf) - new Vector2(0, (50 + 4 * 100 * tf * (1 - tf)) * AlFitY),
                                1);
                        }
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, 1f);
                    }
                }
                else if (z.Tag == RaidSimulation.AnimaWlClock)
                {
                    // the floor cubes left by the landings wait until the clock's moment (6630 ms)
                    var cube = (Vector2)z.Offset;
                    int dir = z.Facing;

                    for (int line = 0; line < RaidSimulation.AnimaWlAngles.Length; line++)
                    {
                        float a = RaidSimulation.AnimaWlAngles[line] * Mathf.Deg2Rad;

                        for (int hop = 1; hop <= 3; hop++)
                        {
                            float landed = age - (3.33f + .8f * hop);

                            if (landed < 0 || age >= tell)
                            {
                                continue;
                            }

                            var px = new Vector2(cube.x + dir * 300f * hop * Mathf.Cos(a), cube.y + 300f * hop * Mathf.Sin(a) * .3f);
                            var p = A.ScreenPoint(new Vector2(
                                (px.x - 760f) / RaidSimulation.AnimaLowPxX,
                                (390f - px.y) / RaidSimulation.AnimaLowPxY));

                            if (landed < 1.13f)
                            {
                                AlDraw("al_floor_start", landed, p, .8f, false);
                            }
                            else
                            {
                                AlDraw("al_floor_loop", landed - 1.13f, p, .8f, true);
                            }
                        }
                    }
                }
                else if (z.Tag == RaidSimulation.AnimaWlLine)
                {
                    // the floor cube rises 50 px (300 ms), BOX warning 2000 x 40 along its aim for 1150 ms (+200), then flies 2000 px in 300 ms
                    float r = z.RotationDegrees * Mathf.Deg2Rad;
                    var dirScreen = AlScreen(Mathf.Cos(r), Mathf.Sin(r));
                    float len = 2000f * dirScreen.magnitude, deg = Mathf.Atan2(dirScreen.y, dirScreen.x) * Mathf.Rad2Deg;
                    var unit = dirScreen.normalized;

                    if (age >= 0 && age < tell)
                    {
                        AlLineBox(at, deg, len, 40 * AlFitY, age, 1.15f, .2f, 0);
                        AlDraw("al_cube", age, at - new Vector2(0, 50 * AlFitY * Mathf.Clamp01(age / .3f)), .8f, true);
                    }
                    else if (age >= tell && age < tell + .3f)
                    {
                        float t = (age - tell) / .3f;
                        AlDraw("al_cube_shoot", age - tell, at + unit * len * t - new Vector2(0, 50 * AlFitY), .8f, true);
                    }

                    A.NabelCue("wl" + z.Id, "R_ENGRAVED_ANIMA_CUBE_SHOT_M", age, tell, .25f);
                }
                else if (z.Tag == RaidSimulation.AnimaWlRow || z.Tag == RaidSimulation.AnimaWlRowParry)
                {
                    // BOX warning 2000 x 80 from the map edge (red, or VIOLET for the row that can be parried) for 2000 ms (+950); the cube runs from 1800 ms
                    int dir = z.Facing;
                    bool violet = z.Tag == RaidSimulation.AnimaWlRowParry;
                    float len = 2000 * AlFitX;

                    if (age >= 0 && age < tell + 1.15f)
                    {
                        var start = age < tell
                            ? at
                            : A.ScreenPoint(z.Center) - new Vector2(
                                dir * (age - tell) * 1700f * AlFitX,
                                0); // the warning stays where the cube started
                        A.DrawSimpleWarningBox(start + new Vector2(dir * len * .5f, 0), len, 80 * AlFitY, age, 2f, .95f, violet ? 1 : 0);
                    }

                    if (age >= tell && age < tell + z.ActiveTime)
                    {
                        AlDraw("al_row_cube", age - tell, at, 1f, true);
                    }

                    A.NabelCue("wl" + z.Id, "ENGRAVED_ANIMA_CUBE_KICK", age, tell, .4f);
                }
                else if (z.Tag == RaidSimulation.AnimaWlFloor)
                {
                    // a floor charge: Boom_floor start (1080 ms) + loop (100 ms), then the boom at scale 0.8
                    if (age >= 0 && age < tell)
                    {
                        if (age < 1.08f)
                        {
                            AlDraw("al_floor_start", age, at, 1f, false);
                        }
                        else
                        {
                            AlDraw("al_floor_loop", age - 1.08f, at, 1f, true);
                        }
                    }
                    else if (age >= tell)
                    {
                        AlBoom(at, age - tell, .8f);
                    }
                }

                A.partySkillOpacity = saved;
                return true;
            }
        }
    }
}
