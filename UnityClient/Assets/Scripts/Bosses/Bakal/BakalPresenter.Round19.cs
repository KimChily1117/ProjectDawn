using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 19 (Research/BAKAL-SKASA-IMPL-20261120.md "19라운드"), client side:
    //  * 냉룡 스카사's DiveAttack body clips and layered effects (server: RaidSimulation.SkasaDive.cs; art: Tools/ImportSkasaDive.py ->
    //    Resources/BakalSkasa/dive.json). Positions / scales / BATCH RELATIVE DELAYs are the acts' (see the sim file's header).
    //  * the walking routes' side doors in the kings road (RaidSimulation.BakalRoute.cs "walking routes") and the dragon outer door label.
    //  * 공략 가속 (BakalAccel*): the original raid buff aura (rb_aura_*, NabelRaidBuff manifest) on the party + a HUD line + start sound.
    //  Reads only fields DawnRaidTransport copies. No LINQ / no allocation in the draw paths (constant strings, fixed tables).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
          // ---------------- Skasa dive ----------------
          // DNF parabola: z(f) = 4 h f (1 - f) over the INTERPOLATION MOVE TARGET frames (drawn as screen y up, 1 map px = 1 screen px)
            static float SkasaArcZ(float ms, float t0, float t1, float h)
            {
                float f = Mathf.Clamp01((ms - t0) / (t1 - t0));
                return ms < t0 || ms > t1 ? 0f : 4f * h * f * (1f - f);
            }

            Vector2 SkasaLanded(int f) => new Vector2(A.sim.SkasaDiveFromX, A.sim.SkasaDiveFromY) + new Vector2(
                f * SkasaDiveRules.JumpPx / DragonRules.PxX,
                0f);

            // body: returns true when it drew (or deliberately hid) Skasa
            bool DrawSkasaDiveBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a != RaidSimulation.DragonActDive && a != RaidSimulation.DragonActEmerge)
                {
                    return false;
                }

                float ms = t * 1000f;

                if (a == RaidSimulation.DragonActDive)
                {
                    var at = p - new Vector2(
                        0,
                        SkasaArcZ(ms, SkasaDiveRules.DiveJump0, SkasaDiveRules.DiveJump1, SkasaDiveRules.DiveJumpZ));

                    if (ms >= 2000f)
                    {
                        A.NfDraw(
                            "sk_dv_down_back",
                            t - 2f,
                            A.ScreenPoint(SkasaLanded(f) + new Vector2(0, 1f / DragonRules.PxY)),
                            1,
                            f,
                            false); // TARGET 0 TARGET -1 (behind)
                    }

                    A.DrawEffect("sk_dive", t, at, A.NfK("sk_dive"), f, tint, false);

                    if (ms >= 980f)
                    {
                        A.NfDraw(
                            "sk_dv_jump",
                            t - .98f,
                            A.ScreenPoint(new Vector2(A.sim.SkasaDiveFromX, A.sim.SkasaDiveFromY)),
                            1.1f,
                            f,
                            false); // f4 Attack06_24 x1.1
                    }

                    if (ms >= 2000f)
                    {
                        A.NfDraw("sk_dv_down_f", t - 2f, A.ScreenPoint(SkasaLanded(f)), 1, f, false);
                    }

                    return true;
                }

                if (ms < SkasaDiveRules.EmergeShowMs)
                {
                    return true; // frame 0: no image
                }

                var e = p - new Vector2(
                    0,
                    SkasaArcZ(ms, SkasaDiveRules.EmergeJump0, SkasaDiveRules.EmergeJump1, SkasaDiveRules.EmergeJumpZ));

                if (ms >= 2980f)
                {
                    A.NfDraw(
                        "sk_em_land_back",
                        t - 2.98f,
                        A.ScreenPoint(SkasaLanded(f) + new Vector2(0, 1f / DragonRules.PxY)),
                        .9f,
                        f,
                        false);
                }

                A.DrawEffect("sk_emerge", t, e, A.NfK("sk_emerge"), f, tint, false);
                A.NfDraw(
                    "sk_em_burst",
                    t - 1.5f,
                    A.ScreenPoint(new Vector2(A.sim.SkasaDiveFromX, A.sim.SkasaDiveFromY)),
                    1.1f,
                    f,
                    false); // f1 Attack06_24 x1.1
                if (ms >= 2980f)
                {
                    A.NfDraw(
                        "sk_em_land_f",
                        t - 2.98f,
                        A.ScreenPoint(SkasaLanded(f) + new Vector2(0, -1f / DragonRules.PxY)),
                        .8f,
                        f,
                        false);
                }

                return true;
            }

            // under the actors (BOTTOM layers): circles, dive-down / landing bottoms, the mark's warning + ripple, the ice-flower rings' floors
            void DrawSkasaDiveGround(int f, float t)
            {
                int a = A.sim.DragonAction;
                float ms = t * 1000f;

                if (a == RaidSimulation.DragonActDive)
                {
                    var from = new Vector2(A.sim.SkasaDiveFromX, A.sim.SkasaDiveFromY);
                    A.NfDraw(
                        "sk_dv_circle",
                        t / .8f,
                        SkasaOff(from, f, 200, 0),
                        1,
                        f,
                        false); // f0 Circle/Bottom_00 at PARENT 200, BATCH RELATIVE DELAY 0.8
                    if (ms >= 2000f)
                    {
                        A.NfDraw("sk_dv_down_b", t - 2f, A.ScreenPoint(SkasaLanded(f)), 1, f, false);
                    }

                    if (ms >= SkasaDiveRules.DiveResetMs)
                    {
                        DrawSkasaFlowerRings(SkasaLanded(f), t - SkasaDiveRules.DiveResetMs / 1000f, false, true);
                    }
                }
                else if (a == RaidSimulation.DragonActEmerge)
                {
                    if (ms < SkasaDiveRules.MarkLifeMs)
                    {
                        var mark = A.ScreenPoint(A.sim.SkasaMarkPosition);
                        A.NfDraw(
                            "sk_mark_warn",
                            t / 1.5f,
                            mark,
                            .6f,
                            1,
                            false); // WarningMark/Circle/Bottom_00 60 %, BATCH RELATIVE DELAY 1.5, follows the mark
                        if (ms >= 10f)
                        {
                            A.NfDraw("sk_mark_dive", t - .01f, mark, 1, 1, false);
                        }
                    }

                    if (ms >= 1500f)
                    {
                        A.NfDraw(
                            "sk_em_burst_b",
                            t - 1.5f,
                            A.ScreenPoint(new Vector2(A.sim.SkasaDiveFromX, A.sim.SkasaDiveFromY)),
                            1,
                            f,
                            false);
                    }

                    if (ms >= 1980f)
                    {
                        A.NfDraw(
                            "sk_em_circle3",
                            (t - 1.98f) / .4f,
                            SkasaOff(new Vector2(A.sim.SkasaDiveFromX, A.sim.SkasaDiveFromY), f, 200, 0),
                            1,
                            f,
                            false);
                    }

                    if (ms >= 2980f)
                    {
                        var land = A.ScreenPoint(SkasaLanded(f));
                        A.NfDraw("sk_em_land_b", t - 2.98f, land, .9f, f, false);
                        A.NfDraw("sk_em_circle2", (t - 2.98f) / .75f, land, 1, f, false);
                        DrawSkasaFlowerRings(SkasaLanded(f), t - 2.98f, true, true);
                    }

                    if (ms >= SkasaDiveRules.RoarResetMs)
                    {
                        DrawSkasaFlowerRings(SkasaLanded(f), t - SkasaDiveRules.RoarResetMs / 1000f, false, true);
                    }
                }

                // PROJECT RULE: use the landed boss centre and the two damage radii.
                // Do not suggest a hole during the preceding close-range hit.
                bool dive = a == RaidSimulation.DragonActDive;
                if (dive || a == RaidSimulation.DragonActEmerge)
                {
                    int start = dive ? SkasaDiveRules.DiveHit1 : SkasaDiveRules.LandHit1;
                    int hit = dive ? SkasaDiveRules.DiveRing0 : SkasaDiveRules.RoarHit0;
                    int end = dive ? SkasaDiveRules.DiveRing1 : SkasaDiveRules.RoarHit1;
                    if (ms >= start && ms < end)
                        A.DrawSkasaWarningBand(A.ScreenPoint(A.sim.Boss.Position), (ms - start) * .001f,
                            (hit - start) * .001f, (end - hit) * .001f);
                }
            }

            void DrawSkasaDiveOver(int f, float t)
            {
                int a = A.sim.DragonAction;
                float ms = t * 1000f;
                if (a == RaidSimulation.DragonActDive && ms >= SkasaDiveRules.DiveResetMs)
                {
                    DrawSkasaFlowerRings(SkasaLanded(f), t - SkasaDiveRules.DiveResetMs / 1000f, false, false);
                }
                else if (a == RaidSimulation.DragonActEmerge)
                {
                    if (ms >= 2980f)
                    {
                        DrawSkasaFlowerRings(SkasaLanded(f), t - 2.98f, true, false);
                    }

                    if (ms >= SkasaDiveRules.RoarResetMs)
                    {
                        DrawSkasaFlowerRings(SkasaLanded(f), t - SkasaDiveRules.RoarResetMs / 1000f, false, false);
                    }
                }
            }

            // wingslashexpcircle (small: 12 x 50 % on a 440 px ring, CHECK TIME EX 10 x 12) / wingslashexpcircle_fx (12 x 75 % on 800 every 10 ms,
            //  18 on 950 and 10 on 600 every 20 ms); angle = previous + 360 / n before each object, y = sin x distance x 0.28. bottom: BigIceCrack_Bottom
            //  (BATCH RELATIVE DELAY 0.3) + BigIceCrackExp_Bottom; front: BigIceCrackExp_28. Destroyed after 2000 / 3000 ms.
            void DrawSkasaFlowerRings(Vector2 centre, float age, bool small, bool bottom)
            {
                if (age < 0f || age > (small ? 2f : 3f))
                {
                    return;
                }

                var c = A.ScreenPoint(centre);

                if (small)
                {
                    DrawSkasaFlowerRing(c, age, 440f, 12, .01f, .5f, bottom);
                }
                else
                {
                    DrawSkasaFlowerRing(c, age, 800f, 12, .01f, .75f, bottom);
                    DrawSkasaFlowerRing(c, age, 950f, 18, .02f, .75f, bottom);
                    DrawSkasaFlowerRing(c, age, 600f, 10, .02f, .75f, bottom);
                }
            }

            void DrawSkasaFlowerRing(Vector2 c, float age, float r, int n, float step, float scale, bool bottom)
            {
                for (int i = 1; i <= n; i++)
                {
                    float born = step * i, fa = age - born;

                    if (fa < 0f)
                    {
                        break;
                    }

                    float ang = i * (360f / n) * Mathf.Deg2Rad;
                    var at = c + new Vector2(Mathf.Cos(ang) * r, -Mathf.Sin(ang) * r * .28f);
                    int dir = ((i * 7) & 1) == 0 ? 1 : -1; // DIRECTION TYPE RANDOM: a fixed per-object pick (cosmetic)
                    if (bottom)
                    {
                        A.NfDraw("sk_flower_b", fa / .3f, at, scale, dir, false);
                        A.NfDraw("sk_flower_eb", fa, at, scale, dir, false);
                    }
                    else
                    {
                        A.NfDraw("sk_flower", fa, at, scale, dir, false);
                    }
                }
            }

            // ---------------- 공략 가속 (party aura + HUD + sound) ----------------
            void DrawBakalAccelWorld()
            {
                if (A.sim == null || A.sim.IsNabel || A.sim.BakalAccelStartTick < 0)
                {
                    return;
                }

                A.LoadRaidBuffArt();
                bool on = A.sim.BakalAccelActive;
                float since = (A.PresentationVisualTick - A.sim.BakalAccelStartTick) / 60f,
                    sinceEnd = (A.PresentationVisualTick - A.sim.BakalAccelUntil) / 60f;

                for (int k = 0; k < A.sim.Players.Count; k++)
                {
                    var p = A.sim.Players[k];

                    if (p.Departed || p.Hp <= 0 || p.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    Vector2 shown;

                    if (!A.displayPositions.TryGetValue(p.Id, out shown))
                    {
                        shown = p.Position;
                    }

                    var at = A.ScreenPoint(shown) - new Vector2(0, Mathf.Max(0, p.JumpHeight) * 65);

                    if (on)
                    {
                        if (since < .8f)
                        {
                            A.DrawEffect("rb_aura_start", since, at, 1f, p.Facing, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("rb_aura_loop", since, at, 1f, p.Facing, Color.white, true);
                        }
                    }
                    else if (sinceEnd >= 0 && sinceEnd < .45f)
                    {
                        A.DrawEffect("rb_aura_end", sinceEnd, at, 1f, p.Facing, Color.white, false);
                    }
                }
            }
            static readonly string[] AccelSeconds = BuildSecondLabels();

            static string[] BuildSecondLabels()
            {
                var s = new string[31];

                for (int i = 0; i <= 30; i++)
                {
                    s[i] = "공략 가속  피해 ×2.25  " + i + "초";
                }

                return s;
            }
            static readonly string[] AccelKindText =
            {
                "용 무력화 성공 · 공략 가속 (30초간 피해 ×2.25)",
                "스카사 표식 회피 · 공략 가속 (30초간 피해 ×2.25)",
                "히스마 돌진 유도 성공 · 공략 가속 (30초간 피해 ×2.25)",
                "스피라찌 브레스 회피 · 공략 가속 (30초간 피해 ×2.25)",
                "스피라찌 좌우 브레스 회피 · 공략 가속 (30초간 피해 ×2.25)",
                "스피라찌 바닥 브레스 회피 · 공략 가속 (30초간 피해 ×2.25)"
            }; // round 20: + 2 / 3
               // one HUD line under the commander-buff window (DrawBakalBuffHud calls it with its next free y) + a banner for 2.5 s after a trigger
            float DrawBakalAccelHud(Vector2 w, float y, float k)
            {
                if (A.sim == null || !A.sim.BakalAccelActive)
                {
                    return y;
                }

                int left = Mathf.Clamp(Mathf.CeilToInt((A.sim.BakalAccelUntil - A.sim.TickIndex) / 60f), 0, 30);
                A.Label(new Rect(w.x, y, 209 * k, 16), AccelSeconds[left], 11, RbTitle, true, TextAnchor.MiddleRight);
                y += 16;
                float since = (A.PresentationVisualTick - A.sim.BakalAccelStartTick) / 60f;
                int kind = Mathf.Clamp(A.sim.BakalAccelLastKind, 0, AccelKindText.Length - 1);

                if (since >= 0f && since < 2.5f)
                {
                    A.Label(
                        new Rect(340, 150, 600, 26),
                        AccelKindText[kind],
                        18,
                        new Color(1f, .85f, .45f, Mathf.Clamp01(2.5f - since)),
                        true,
                        TextAnchor.MiddleCenter);
                }

                return y;
            }
            int bakalAccelSoundTick = -1;

            internal void UpdateBakalAccelSound()
            {
                if (A.sim == null || A.sim.IsNabel || A.sim.BakalAccelStartTick < 0 || A.sim.BakalAccelStartTick == bakalAccelSoundTick)
                {
                    return;
                }

                bakalAccelSoundTick = A.sim.BakalAccelStartTick;

                if (A.sim.TickIndex - A.sim.BakalAccelStartTick > 30)
                {
                    return;
                }

                if (A.audioSource != null)
                {
                    var clips = A.NabelCueClips("NABEL_BUFF_GUARDIAN_START");

                    if (clips.Length > 0)
                    {
                        A.audioSource.PlayOneShot(clips[0], .55f);
                    }
                } // raid_buff buff_add_damage start
            }
            // ---------------- walking routes: the road's side doors ----------------
            static readonly string[] RoadDoorName = { "", "폭룡왕 바칼", "냉룡 스카사", "", "광룡 히스마" };
            static readonly string[] RoadDoorNameRoom2 = { "", "", "사룡 스피라찌", "", "광룡 히스마" };
            static readonly string[] DoorCount = BuildDoorCounts();

            static string[] BuildDoorCounts()
            {
                var s = new string[25];

                for (int i = 0; i <= 4; i++)
                {
                    for (int j = 0; j <= 4; j++)
                    {
                        s[i * 5 + j] = i + " / " + j;
                    }
                }

                return s;
            }

            internal void DrawBakalRoadSideDoors()
            {
                if (A.sim == null || !A.sim.InBakalRoad || A.sim.BakalTravelBusy)
                {
                    return;
                }

                for (int code = 1; code <= 4; code++)
                {
                    if (code == 3 || !A.sim.BakalRoadSideDoorOpen(code))
                    {
                        continue;
                    }

                    var v = RaidSimulation.DragonDoorVector(code);
                    var at = A.ScreenPoint(new Vector2(v.x * 8.8f, v.y * 2.85f));
                    A.OriginalWorld("world_room_portal", at + new Vector2(0, 18), .38f, A.sim.TickIndex / 60f, Color.white);
                    A.Label(
                        new Rect(at.x - 28, at.y - 23, 56, 46),
                        code == 1 ? "▶" : code == 2 ? "▲" : "▼",
                        23,
                        Color.white,
                        true,
                        TextAnchor.MiddleCenter);
                    string name = A.sim.BakalPreludeRoom == 1 ? RoadDoorNameRoom2[code] : RoadDoorName[code];
                    A.Label(new Rect(at.x - 90, at.y + (code == 2 ? 24 : -46), 180, 20), name, 14, A.gold, true, TextAnchor.MiddleCenter);
                    int inside = 0, needed = 0;

                    for (int i = 0; i < A.sim.Players.Count; i++)
                    {
                        var p = A.sim.Players[i];

                        if (p.Hp <= 0 || p.Departed || p.Disconnected)
                        {
                            continue;
                        }

                        needed++;

                        if (RaidSimulation.AtRoomEdge(p, code))
                        {
                            inside++;
                        }
                    }

                    if (inside > 0)
                    {
                        A.Label(
                            new Rect(at.x - 60, at.y + (code == 2 ? 44 : -66), 120, 18),
                            DoorCount[Mathf.Clamp(inside, 0, 4) * 5 + Mathf.Clamp(needed, 0, 4)],
                            13,
                            Color.white,
                            true,
                            TextAnchor.MiddleCenter);
                    }
                }
            }
        }
    }
}
