using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 23 (Research/BAKAL-SKASA-IMPL-20261120.md "23라운드"), client side of RaidSimulation.HismarRound23.cs: 광룡 히스마's stone area
    //  (109093365 warning -> falling stones -> 109093363) and Roar (attack 8). Art: Tools/ImportHismarRound23.py -> Resources/BakalDragons/hismar23.json
    //  (body hm_rr_*, effects hm_rr_* / hm_sa_*); sounds: Tools/ImportBakalDragonAudio.py cues rr_* / sa_start. Reads only fields DawnRaidTransport
    //  copies (EldirObjects, Dragon*, HismarRoars). No LINQ / no allocation in the draw paths.
    //  * warning (HismarStoneAreaWarning.act): SIMPLE WARNING 200 (TIME 4000, POST 80, GAUGE ALPHA 70, follows) + Targetting_01 / _00; frame 1 (4000 ms)
    //    SIMPLE WARNING 200 (TIME 1000); frame 2 (5000 ms): createType 0..2 -> A / B / C at +75 ms (z 800 -> 100 / 50, REVERSE ACCEL u^2, FallStone_00
    //    once z <= 450) and two decoration stones D / E at +100 / +125 ms (z 800 -> 10) at PARENT legacyRandom(-50, 30) / (30, 50), (-40, 40).
    //    PROJECT RULE (visual only, labelled): createType, the A / C / D / E sub-types and the decoration offsets come from a hash of the object id
    //    (the sim has no random draw for them; they never change where the area lands).
    //  * area (HismarStoneArea.obj, layer bottom): Start FallStoneGroundStart_00 + StoneCrashBottom_00 (BOTTOM) / StoneCrash_10; Loop
    //    FallStoneGroundLoop_00; Explosion / DestroyExplosion FallStoneGroundExplosion_00 + GroundExplosionBottom_01 (BOTTOM) / GroundExplosion_08
    //    (from the explosion tick the sim keeps in NextActionTick). WarningCircleThin200_00 at each Loop area from FlyCatchWait frame 7 (980 ms) and
    //    from the 4th WideExplosionStart frame 14 (1580 ms).
    //  * Roar: RoarReady / Start / Loop / End bodies + their SUB ANIs; RoarReady frame 0 SIMPLE WARNING 1200 (YELLOW) at Hismar and 780 at PARENT 450,
    //    TIME 1500, POST 2100, GAUGE ALPHA 70; HismarRoar = RoarEffect_26 at z 130; HismarRoarGround = BlackSmokeWaveBottom_00 (BOTTOM) +
    //    BlackSmokeWaveFront_00 (45); SHAKING 3 700 per roar; RoarStart frame 3 주베닐 dialog <8::Bakal_JuvenilHismaHint> (5500 ms, LIMIT 1,
    //    INIT START DUNGEON -> READING: once per boss-room entry) + JUVENIL_APC_DX_36.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            int r23HintEntry = -1, r23HintTick = -1, r23AreaHeard = -1, r23ShakeTick = -1;
            const float R23Gauge70 = 70f / 255f;
            static readonly DgDialog R23Hint = new DgDialog
            {
                Dragon = 1,
                Life = 5.5f,
                Title = "주베닐",
                Msg = "놈의 포효는 듣는 이들 마저 광기로 물들이는 것 같군.\n당장 전투에 도움이 될진 몰라도, 결말이 파국임은 틀림없겠지."
            }; // 8::Bakal_JuvenilHismaHint
            static readonly string[] R23Bodies = { "hm_rr_ready", "hm_rr_start", "hm_rr_loop", "hm_rr_end" },
                R23Subs =
            {
                "hm_rr_ready_s",
                "hm_rr_start_s",
                "hm_rr_loop_s",
                "hm_rr_end_s"
            };
            static readonly string[] R23Falls = BuildR23Falls();

            static string[] BuildR23Falls()
            {
                var a = new string[14];

                for (int i = 0; i < 14; i++)
                {
                    a[i] = "hm_sa_f" + i;
                }

                return a;
            }

            static uint R23Hash(int id, int salt)
            {
                uint h = (uint)id * 2654435761u ^ (uint)salt * 2246822519u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }
            bool HismarR23Room => A.sim != null && A.sim.InDragonBossRoom && A.sim.BakalDragon == DragonRules.Hismar;

            // ================= body (DrawHismarBody hook; true when it drew Hismar) =================
            bool DrawHismarRoarBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a != RaidSimulation.DragonActRoar)
                {
                    return false;
                }

                int sub = Mathf.Clamp(A.sim.DragonSub, 0, 3);
                float st = A.DragonSubAge;
                bool loop = sub == HismarR23Rules.SubLoop;
                A.DrawEffect(R23Bodies[sub], st, p, A.NfK(R23Bodies[sub]), f, tint, loop);
                A.NfDraw(R23Subs[sub], st, p, 1, f, loop); // [SUB ANI] start 0, depth 1 / 2 (over the body)
                return true;
            }

            // ================= under the actors (DrawHismarGround hook, every viewed room) =================
            void DrawHismarR23Ground(int f)
            {
                if (!HismarR23Room)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;
                float warnAge = R23AreaWarnAge();

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(o.Position);

                    if (o.Kind == NabelObjectiveKind.HismarStoneWarn)
                    {
                        float age = (now - o.SpawnTick) / 60f;
                        A.DrawSimpleWarningCircleAlpha(
                            at,
                            HismarR23Rules.WarnSize,
                            age,
                            HismarR23Rules.WarnFollowMs / 1000f,
                            HismarR23Rules.WarnPostMs / 1000f,
                            0,
                            R23Gauge70,
                            1f);
                        A.DrawSimpleWarningCircleAlpha(
                            at,
                            HismarR23Rules.WarnSize,
                            age - HismarR23Rules.WarnFollowMs / 1000f,
                            1f,
                            HismarR23Rules.WarnPostMs / 1000f,
                            0,
                            R23Gauge70,
                            1f);
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarStoneArea)
                    {
                        float sa = (now - o.StateStartTick) / 60f;

                        if (o.State == HismarR23Rules.AreaStart)
                        {
                            A.NfDraw("hm_sa_crashb", sa, at, 1, 1, false);
                            A.NfDraw("hm_sa_start", sa, at, 1, 1, false);
                        }
                        else if (o.State == HismarR23Rules.AreaLoop)
                        {
                            A.NfDraw("hm_sa_loop", sa, at, 1, 1, true);
                        }
                        else
                        {
                            A.NfDraw("hm_sa_exp", sa, at, 1, 1, false);
                        }

                        if (o.NextActionTick > 0)
                        {
                            float ea = (now - o.NextActionTick) / 60f;

                            if (ea >= 0f && ea < .6f)
                            {
                                A.NfDraw("hm_sa_expb", ea, at, 1, 1, false);
                            }
                        }

                        if (warnAge >= 0f && warnAge < 1.5f && o.State == HismarR23Rules.AreaLoop)
                        {
                            A.NfDraw("hm_sa_warn", warnAge, at, 1, 1, false);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarRoar && o.Variant == 1)
                    {
                        A.NfDraw("hm_rr_gb", (now - o.SpawnTick) / 60f, at, 1, o.Direction, false);
                    }
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActRoar && A.ViewedRoom == RaidSimulation.BossRoom)
                { // RoarReady frame 0 warnings (fixed at Hismar)
                    float age = (now - A.sim.DragonActionTick) / 60f,
                        post = HismarR23Rules.WarnPostRoarMs / 1000f,
                        time = HismarR23Rules.WarnTimeMs / 1000f;
                    var b = A.sim.Boss.Position;
                    A.DrawSimpleWarningCircleAlpha(
                        A.ScreenPoint(b),
                        HismarR23Rules.WarnBig,
                        age,
                        time,
                        post,
                        4,
                        R23Gauge70,
                        1f); // COLOR YELLOW
                    A.DrawSimpleWarningCircleAlpha(
                        A.ScreenPoint(b + new Vector2(A.sim.DragonFacing * HismarR23Rules.WarnFrontX / DragonRules.PxX, 0f)),
                        HismarR23Rules.WarnFront,
                        age,
                        time,
                        post,
                        0,
                        R23Gauge70,
                        1f);
                }
            }

            // seconds since the boss frame that puts WarningCircleThin200_00 on the Loop areas (FlyCatchWait frame 7 / the 4th WideExplosionStart frame 14); -1 = none
            float R23AreaWarnAge()
            {
                if (A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return -1f;
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActFlyCatch && sub >= RaidSimulation.HismarFcRules.SubWait)
                {
                    return (A.PresentationVisualTick - A.sim.DragonActionTick - DragonRules.Ticks(RaidSimulation.HismarFcRules.StartMs)) / 60f - HismarR23Rules.FcWaitWarnMs / 1000f;
                }

                if (a == RaidSimulation.DragonActWideExp && A.sim.HismarWeCount >= RaidSimulation.HismarWeRules.Slams)
                {
                    if (sub == RaidSimulation.HismarWeRules.SubStart)
                    {
                        return A.DragonSubAge - HismarR23Rules.WeStartWarnMs / 1000f;
                    }

                    if (sub == RaidSimulation.HismarWeRules.SubDown)
                    {
                        return A.DragonSubAge + (RaidSimulation.HismarWeRules.StartToDownMs - HismarR23Rules.WeStartWarnMs) / 1000f;
                    }
                }

                return -1f;
            }

            // ================= over the actors (DrawSkasaOver hook, every viewed room) =================
            void DrawHismarR23Over()
            {
                if (!HismarR23Room)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(o.Position);

                    if (o.Kind == NabelObjectiveKind.HismarStoneWarn)
                    {
                        float age = (now - o.SpawnTick) / 60f;

                        if (age < 5.3f)
                        {
                            A.NfDraw("hm_sa_t1", age, at, 1, 1, false);
                            A.NfDraw("hm_sa_t0", age, at, 1, 1, false);
                        }

                        R23Falls_(o, at, age);
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarStoneArea)
                    {
                        float ca = (now - o.SpawnTick) / 60f;

                        if (ca < 1.1f)
                        {
                            A.NfDraw("hm_sa_crash", ca, at, 1, 1, false);
                        }

                        if (o.NextActionTick > 0)
                        {
                            float ea = (now - o.NextActionTick) / 60f;

                            if (ea >= 0f && ea < 1.2f)
                            {
                                A.NfDraw("hm_sa_expfx", ea, at, 1, 1, false);
                            }
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarRoar)
                    {
                        float age = (now - o.SpawnTick) / 60f;

                        if (o.Variant == 0)
                        {
                            A.NfDraw("hm_rr_fx", age, at - new Vector2(0, HismarR23Rules.RoarZ), 1.1f, o.Direction, false); // SCALE 1.1
                        }
                        else
                        {
                            A.NfDraw("hm_rr_gf", age, at, 1, o.Direction, false);
                        }
                    }
                }

                R23Shake();
            }

            // the falling stones of a warning (art only; see the header's PROJECT RULE)
            void R23Falls_(NabelObjective o, Vector2 at, float age)
            {
                float t0 = (HismarR23Rules.WarnFallMs) / 1000f;

                if (age < t0)
                {
                    return;
                }

                uint h = R23Hash(o.Id, 1);
                int type = (int)(h % 3u);
                int main = type == 0
                    ? (int)(R23Hash(o.Id, 2) % 2u)
                    : type == 1 ? 2 : 3 + (int)(R23Hash(o.Id, 2) % 4u);   // A: Fall_0 / 1, B: Fall_2, C: Fall_3..6
                                                                          // decorations: type 0 -> E(-50..30) / E(30..50); 1 -> E(-50..30) / D(30..50); 2 -> D(-50..30) / D(30..50)
                bool d1E = type != 2, d2E = type == 0;
                int n1 = d1E
                    ? 11 + (int)(R23Hash(o.Id, 3) % 3u)
                    : 7 + (int)(R23Hash(o.Id, 3) % 4u),
                    n2 = d2E ? 11 + (int)(R23Hash(o.Id, 4) % 3u) : 7 + (int)(R23Hash(o.Id, 4) % 4u);
                float x1 = -50f + R23Hash(
                    o.Id,
                    5) % 81u,
                    y1 = -40f + R23Hash(o.Id, 6) % 81u,
                    x2 = 30f + R23Hash(o.Id, 7) % 21u,
                    y2 = -40f + R23Hash(o.Id, 8) % 81u;
                R23Stone(R23Falls[main], at, age - t0 - HismarR23Rules.FallDelayMs / 1000f, main < 3 ? 100f : 50f, true);
                R23Stone(R23Falls[n1], at + new Vector2(x1, y1), age - t0 - .1f, 10f, false);
                R23Stone(R23Falls[n2], at + new Vector2(x2, y2), age - t0 - .125f, 10f, false);
            }

            // one stone: z 800 -> z1 over DropStoneHorn frame 0 (500 ms, REVERSE ACCEL u^2); FallStone_00 from z <= 450 (A / B / C)
            void R23Stone(string id, Vector2 at, float t, float z1, bool fx)
            {
                if (t < 0f)
                {
                    return;
                }

                float fall = HismarR23Rules.FallMs / 1000f;

                if (t < fall)
                {
                    float u = t / fall;
                    float z = 800f - (800f - z1) * u * u;
                    A.NfDraw(id, t, at - new Vector2(0, z), 1, 1, true);
                }

                if (fx)
                {
                    float t450 = fall * Mathf.Sqrt((800f - 450f) / (800f - z1));

                    if (t >= t450 && t < t450 + .3f)
                    {
                        float u = Mathf.Min(1f, t / fall);
                        A.NfDraw("hm_sa_fx", t - t450, at - new Vector2(0, 800f - (800f - z1) * u * u), 1, 1, false);
                    }
                }
            }

            // RoarLoop ME 1: SHAKING 3 700 per roar
            void R23Shake()
            {
                if (A.sim.DragonAction != RaidSimulation.DragonActRoar
                    || A.sim.DragonSub != HismarR23Rules.SubLoop
                    || A.ViewedRoom != RaidSimulation.BossRoom
                    || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                int n = Mathf.FloorToInt(A.DragonSubAge * 1000f / HismarR23Rules.LoopEveryMs);

                if (n > HismarR23Rules.RoarMax)
                {
                    return;
                }

                int key = A.sim.DragonSubTick * 4 + n;

                if (key == r23ShakeTick)
                {
                    return;
                }

                r23ShakeTick = key;
                bool running = Time.unscaledTime < A.dawnShakeUntil;
                float until = Time.unscaledTime + .7f;
                A.dawnShakePower = running ? Mathf.Max(3f, A.dawnShakePower) : 3f;
                A.dawnShakeUntil = running ? Mathf.Max(until, A.dawnShakeUntil) : until;
            }

            // ================= HUD (DrawBakalRouteNotices hook) =================
            internal void DrawHismarR23Hud()
            {
                if (!HismarR23Room)
                {
                    r23HintTick = -1;
                    return;
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActRoar
                    && A.sim.DragonSub == HismarR23Rules.SubStart
                    && r23HintEntry != A.sim.DragonEntryTick)
                {
                    r23HintEntry = A.sim.DragonEntryTick;
                    r23HintTick = A.sim.DragonSubTick;
                    r23HintVoiced = false;
                }

                if (r23HintTick >= 0)
                {
                    A.DrawDragonDialog(R23Hint, (A.PresentationVisualTick - r23HintTick) / 60f - HismarR23Rules.StartHintMs / 1000f);
                }
            }
            bool r23HintVoiced;

            // ================= sounds =================
            // UpdateDragonCues hook: the act names of bakal_dragon_sounds.json rr_* (start tick = the sub-action's)
            internal string DragonCueActR23(int d, int a)
            {
                if (d != DragonRules.Hismar || a != RaidSimulation.DragonActRoar || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;
                return sub == HismarR23Rules.SubReady
                    ? "rr_ready"
                    : sub == HismarR23Rules.SubStart ? "rr_start" : sub == HismarR23Rules.SubLoop ? "rr_loop" : null;
            }

            // object sounds: each new area's FallStoneGroundStart_00 R_HISMAR_ROCK_DROP_02 (once per frame); the hint dialog's voice JUVENIL_APC_DX_36
            internal void UpdateHismarR23Sounds()
            {
                if (!A.inGame || !HismarR23Room)
                {
                    return;
                }

                A.LoadDragonCues();

                if (A.dgCues == null)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                bool drop = false;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.Kind != NabelObjectiveKind.HismarStoneArea || o.RoomId != A.ViewedRoom || o.Id <= r23AreaHeard)
                    {
                        continue;
                    }

                    r23AreaHeard = o.Id;

                    if (A.sim.TickIndex - o.SpawnTick < 12)
                    {
                        drop = true;
                    }
                }

                if (drop)
                {
                    G21Cue(DragonRules.Hismar, "sa_start");
                }

                if (r23HintTick >= 0 && !r23HintVoiced && A.sim.TickIndex - r23HintTick >= DragonRules.Ticks(HismarR23Rules.StartHintMs))
                {
                    r23HintVoiced = true;

                    if (A.sim.TickIndex - r23HintTick < DragonRules.Ticks(HismarR23Rules.StartHintMs) + 30)
                    {
                        G21Cue(DragonRules.Hismar, "rr_hint");
                    }
                }
            }
        }
    }
}
