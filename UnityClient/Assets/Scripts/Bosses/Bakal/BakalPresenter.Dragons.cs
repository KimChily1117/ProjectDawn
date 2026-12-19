using UnityEngine;
using ProjectDawn.View;
namespace DnfRaidDemo
{
    // Phase 5f: the dragons' bodies, ground parts and over parts, moved from RaidDemoApp.BakalSkasa.cs (2026-11-20 Bakal redesign, rounds 8-24;
    //  the route / board / commander-buff HUD, the dragon camera and the floor maps stay there). Same code; RaidDemoApp members are A.x.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
          // ---------------- dragon bodies / objects ----------------
            Vector2 SkasaOff(Vector2 world, int facing, float px, float py) => A.ScreenPoint(world + new Vector2(
                facing * px / DragonRules.PxX,
                -py / DragonRules.PxY));

            bool DrawSkasaBoss()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom)
                {
                    return false;
                }

                A.LoadBakalSkasaArt();

                if (HismarRcBossHidden())
                {
                    return true; // round 22: Hismar is in the other arena map
                }

                if (SkasaMazeBossHidden())
                {
                    return true; // 2026-12-09 restore round 7: Skasa is in another map of the maze (BakalPresenter.SkasaMaze.cs)
                }

                if (SpzMainBossHidden())
                {
                    return true; // 2026-12-09 restore round 8: the viewed map is one of Spirazzi's side maps (BakalPresenter.SpirazziMain.cs)
                }

                int a = A.sim.DragonAction;

                if (a == RaidSimulation.DragonActNone)
                {
                    return true;
                }

                var b = A.sim.Boss;
                Vector2 p = A.ScreenPoint(b.Position);
                int f = A.sim.DragonFacing;
                float t = A.SkasaAge;
                Color tint = A.BossContactTint();

                if (!A.sim.SkasaUnderground && !DragonGm21NoShadow())
                {
                    A.OriginalWorld(
                        "world_actor_shadow",
                        p,
                        2.4f,
                        0,
                        Color.white); // round 19: no shadow while Skasa is underground; round 21: Hismar's WideExplosion flight
                }

                if (A.sim.BakalDragon == DragonRules.Hismar)
                {
                    DrawHismarBody(a, p, f, t, tint);
                }
                else if (A.sim.BakalDragon == DragonRules.Spirazzi)
                {
                    DrawSpirazziBody(a, p, f, t, tint);
                }
                else if (DrawSkasaMazeBody(a, p, f, t, tint))
                {
                } // 2026-12-09 restore round 7: 2PhaseMain dive / MoveMap / Casting / Breath / Groggy_2 (BakalPresenter.SkasaMaze.cs)
                else if (DrawSkasaPhase2Body(a, p, f, t, tint))
                {
                } // 2026-12-09 restore round 5: phase-2 transition, 1PhaseMain, WeatherChange, Groggy (BakalPresenter.SkasaPhase2.cs)
                else if (DrawSkasaDiveBody(a, p, f, t, tint))
                {
                } // round 19 DiveAttack (RaidDemoApp.BakalRound19.cs)
                else if (DrawBakalVarietyBody(a, p, f, t, tint))
                {
                } // 2026-11-22 WingAttack / Skasa_Move (RaidDemoApp.BakalVariety.cs)
                else if (DrawSkasaRestoreBody(a, p, f, t, tint))
                {
                } // 2026-12-09 restore round 1: Breath / Roar / IceBoom / BreathExp (BakalPresenter.SkasaRestore.cs)
                else
                {
                    if (a == RaidSimulation.DragonActAttack0)
                    {
                        A.NfDraw("sk_a0_back", t, p, 1, f, false);
                    }
                    else if (a == RaidSimulation.DragonActAttack1)
                    {
                        A.NfDraw("sk_a1_back", t, p, 1, f, false);
                    }

                    string body = a == RaidSimulation.DragonActIncoming ? "sk_incoming" : a == RaidSimulation.DragonActAttack0 ? "sk_attack0" : a == RaidSimulation.DragonActAttack1 ? "sk_attack1" : a == RaidSimulation.DragonActTurn ? "sk_turn"
                         : a == RaidSimulation.DragonActNeutralize
                             ? "sk_neutralize"
                             : a == RaidSimulation.DragonActLast ? "sk_last" : "sk_stay";
                    bool loop = a == RaidSimulation.DragonActStay || a == RaidSimulation.DragonActNeutralize;
                    A.DrawEffect(body, t, p, A.NfK(body), f, tint, loop);

                    if (a == RaidSimulation.DragonActAttack0)
                    {
                        A.NfDraw("sk_a0_front", t, p, 1, f, false);
                    }
                    else if (a == RaidSimulation.DragonActAttack1)
                    {
                        A.NfDraw("sk_a1_front", t, p, 1, f, false);
                    }
                    else if (a == RaidSimulation.DragonActNeutralize && t < 1.6f)
                    {
                        A.NfDraw("sk_neutralize_fx", t, p, 1, f, false); // [neutralize info] [destroy animation]
                    }
                }

                if (A.showBoxes && !A.sim.BossUntargetable)
                {
                    A.DrawHurtbox(A.ScreenPoint(A.sim.CurrentBossHurtCentre), A.sim.CurrentBossHurtboxHalfSize, A.gold);
                }

                return true;
            }

            // 광룡 히스마 (RaidSimulation.Hismar.cs): body clip by action / SwingTail sub-action; ADD LAYER ANIMATION glows and SUB ANI layers with the body
            void DrawHismarBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (DrawHismarPhase2Body(a, p, f, t, tint))
                {
                    return; // 2026-12-09 restore round 6 PhaseShift / RoarFront / Groggy (BakalPresenter.HismarPhase2.cs)
                }

                if (DrawHismarRestoreBody(a, p, f, t, tint))
                {
                    return; // 2026-12-09 restore round 2 Slash / JumpAttack / WhipTail / WingAttack / Rush / FlyRush (BakalPresenter.HismarRestore.cs)
                }

                if (DrawHismarRoarCenterBody(a, p, f, t, tint))
                {
                    return; // round 22 RoarCenter (RaidDemoApp.BakalRound22Hismar.cs)
                }

                if (DrawBakalVarietyBody(a, p, f, t, tint))
                {
                    return; // 2026-11-22 RoarShoot (RaidDemoApp.BakalVariety.cs)
                }

                if (DrawHismarRoarBody(a, p, f, t, tint))
                {
                    return; // round 23 Roar (RaidDemoApp.BakalRound23Hismar.cs)
                }

                if (DrawHismarKnockOutBody(a, p, f, tint))
                {
                    return; // round 20 KnockOut (RaidDemoApp.BakalRound20.cs)
                }

                if (DrawHismarGimmick21Body(a, p, f, t, tint))
                {
                    return; // round 21 WideExplosion / FlyCatch (RaidDemoApp.BakalRound21.cs)
                }

                string body = "hm_stay";
                float bt = t;
                bool loop = false;
                string glow = null;

                if (a == RaidSimulation.DragonActIncoming)
                {
                    body = "hm_incoming";
                }
                else if (a == RaidSimulation.DragonActAttack0)
                {
                    int sub = A.sim.DragonSub;
                    bt = A.DragonSubAge;
                    body = sub == 0 ? "hm_ready" : sub == 2 ? "hm_ready2" : "hm_swing";
                    glow = sub == 0 ? "hm_ready_glow" : sub == 2 ? null : "hm_swing_glow";
                }
                else if (a == RaidSimulation.DragonActAttack1)
                {
                    body = "hm_chomp";
                }
                else if (a == RaidSimulation.DragonActTurn)
                {
                    body = "hm_turn";
                }
                else if (a == RaidSimulation.DragonActNeutralize)
                {
                    body = "hm_neutralize";
                    loop = true;
                }
                else if (a == RaidSimulation.DragonActLast)
                {
                    body = "hm_last";
                }
                else
                {
                    loop = true;
                }

                A.DrawEffect(body, bt, p, A.NfK(body), f, tint, loop);

                if (glow != null)
                {
                    A.NfDraw(glow, bt, p, 1, f, false);
                }

                if (a == RaidSimulation.DragonActIncoming)
                {
                    A.NfDraw("hm_inc_mono", t, p, 1, f, false);

                    if (t >= 3.98f)
                    {
                        A.NfDraw("hm_inc_landing", t - 3.98f, p, 1, f, false);
                    }
                } // SUB ANI depth 4 at 0 / depth 1..3 at frame 16
                else if (a == RaidSimulation.DragonActAttack1 && t >= 1.46f)
                {
                    A.NfDraw("hm_chomp_front", t - 1.46f, p, 1, f, false);                                       // SUB ANI start 9
                }
                else if (a == RaidSimulation.DragonActNeutralize && t < 1.6f)
                {
                    A.NfDraw("hm_neutralize_fx", t, p, 1, f, false);
                }
            }

            // 사룡 스피라찌 (RaidSimulation.Spirazzi.cs): 00_raid body clips + the attacks' CREATE ANIMATION OBJECT layers (layer level -1 behind, 0 in front)
            void DrawSpirazziBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (DrawSpzMainBody(a, p, f, t, tint))
                {
                    return; // 2026-12-09 restore round 8 PoisonFume / PoisonSock / Glider / SpawnZombie / ZombieFrenzy (BakalPresenter.SpirazziMain.cs)
                }

                if (DrawSpirazziPhase2Body(a, p, f, t, tint))
                {
                    return; // 2026-12-09 restore round 4 ShiftTo2Phase / 0_Left / 1_Right / 2_Double / 4_Pressure / TailPut (BakalPresenter.SpirazziPhase2.cs)
                }

                if (DrawSpirazziRestoreBody(a, p, f, tint))
                {
                    return; // 2026-12-09 restore round 3 PoisonBreath / ChaseDrop / PoisonRain / JumpDown (BakalPresenter.SpirazziRestore.cs)
                }

                if (DrawSpirazziBreathBody(a, p, f, t, tint))
                {
                    return; // round 20 NearAttBreath
                }

                if (DrawBakalVarietyBody(a, p, f, t, tint))
                {
                    return; // 2026-11-22 Normal_Att_1 / Bite / Pressure (RaidDemoApp.BakalVariety.cs)
                }

                if (DrawSpirazziGimmick22Body(a, p, f, t, tint))
                {
                    return; // round 22 FBreath / SwampSock (RaidDemoApp.BakalRound22.cs)
                }

                if (DrawSpirazziGimmick21Body(a, p, f, t, tint))
                {
                    return; // round 21 LRBreath / BottomBreath
                }

                if (a == RaidSimulation.DragonActAttack0)
                {
                    if (t >= 2.28f)
                    {
                        A.NfDraw("sp_att0_end_b", t - 2.28f, p, 1, f, false);
                    }
                }
                else if (a == RaidSimulation.DragonActAttack1)
                {
                    if (t >= 1.38f)
                    {
                        A.NfDraw("sp_att2_start_b", t - 1.38f, p, 1, f, false);
                    }

                    if (t >= 2.38f)
                    {
                        A.NfDraw("sp_att2_end_b", t - 2.38f, p, 1, f, false);
                    }
                }

                string body = a == RaidSimulation.DragonActIncoming ? "sp_incoming" : a == RaidSimulation.DragonActAttack0 ? "sp_att0" : a == RaidSimulation.DragonActAttack1 ? "sp_att2" : a == RaidSimulation.DragonActTurn ? "sp_turn"
                 : a == RaidSimulation.DragonActNeutralize ? "sp_neutralize" : a == RaidSimulation.DragonActLast ? "sp_last" : "sp_stay";
                A.DrawEffect(
                    body,
                    t,
                    p,
                    A.NfK(body),
                    f,
                    tint,
                    a == RaidSimulation.DragonActStay || a == RaidSimulation.DragonActNeutralize);

                if (a == RaidSimulation.DragonActIncoming)
                {
                    var up = p + new Vector2(0, -120);
                    A.NfDraw("sp_inc_start", t, up, 1, f, false);

                    if (t >= 2.0f)
                    {
                        A.NfDraw("sp_inc_s8", t - 2.0f, up, 1, f, false);
                    }

                    if (t >= 3.22f)
                    {
                        A.NfDraw("sp_inc_mid13", t - 3.22f, p, 1, f, false);
                    }

                    if (t >= 4.62f)
                    {
                        A.NfDraw("sp_inc_last8", t - 4.62f, p, 1, f, false);
                    }
                }
                else if (a == RaidSimulation.DragonActAttack0)
                {
                    if (t >= 1.52f)
                    {
                        A.NfDraw("sp_att0_dust", t - 1.52f, p, 1, f, false);
                    }

                    if (t >= 2.44f)
                    {
                        A.NfDraw("sp_att0_end_f", t - 2.44f, p, 1, f, false);
                    }
                }
                else if (a == RaidSimulation.DragonActAttack1)
                {
                    if (t >= 1.38f)
                    {
                        A.NfDraw("sp_att2_start_f", t - 1.38f, p, 1, f, false);
                    }

                    if (t >= 2.38f)
                    {
                        A.NfDraw("sp_att2_end_f", t - 2.38f, p, 1, f, false);
                    }
                }
            }

            // under the actors: the actions' SIMPLE WARNINGs and the BOTTOM objects
            void DrawSkasaGround()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom)
                {
                    return;
                }

                A.LoadBakalSkasaArt();
                A.LoadSimpleWarning();
                DrawSkasaMazeGround(); // 2026-12-09 restore round 7 (maze warnings, wall smoke, gates of the viewed map)
                DrawSpzMainGround(); // 2026-12-09 restore round 8 (gates of the viewed map, smokes, energy balls, zombie warnings)

                if (SpzMainBossHidden())
                {
                    return;
                }

                if (SkasaMazeBossHidden())
                {
                    return; // the viewed map is not the boss's
                }

                var b = A.sim.Boss;
                int f = A.sim.DragonFacing;
                float t = A.SkasaAge;
                int d = A.sim.BakalDragon;
                DrawBakalVarietyGround(f); // 2026-11-22 BAKAL-VARIETY round 1 (all three dragons)
                DrawSkasaRestoreGround(f); // 2026-12-09 restore round 1 (Skasa Breath / Roar / IceBoom / BreathExp)
                DrawSkasaPhase2Ground(f); // 2026-12-09 restore round 5 (Skasa main warnings, icefloor / icicle / icepillar BOTTOM)
                if (d == DragonRules.Hismar)
                {
                    DrawHismarGround(b, f, t);
                    return;
                }

                if (d == DragonRules.Spirazzi)
                {
                    DrawSpirazziGround(b, f, t);
                    return;
                }

                DrawSkasaDiveGround(f, t); // round 19
                if (A.sim.DragonAction == RaidSimulation.DragonActAttack0)
                {
                    // attack_00_normalattack.act: f0 circle (400, 45) 525 / 1250 + 50; f5 (1490 ms) circle (500, 10) 525; f13 (3090 ms) box (-50, 0) 1100 x 200
                    var from = new Vector2(A.sim.SkasaLungeFromX, b.Position.y);
                    A.DrawSimpleWarningCircle(SkasaOff(from, f, 400, 45), 525, t, 1.25f, .05f, 0);
                    A.DrawSimpleWarningCircle(SkasaOff(from, f, 500, 10), 525, t - 1.49f, 1.25f, .05f, 0);
                    A.DrawSimpleWarningBox(SkasaOff(from, f, -50 + 550, 0), 1100, 200, t - 3.09f, 1.25f, .05f, 0);
                }
                else if (A.sim.DragonAction == RaidSimulation.DragonActAttack1)
                {
                    A.DrawSimpleWarningCircle(SkasaOff(b.Position, f, -500, 30), 700, t, 1.45f, .05f, 0);
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    float age = (A.PresentationVisualTick - o.SpawnTick) / 60f;
                    var at = A.ScreenPoint(o.Position);

                    if (o.Kind == NabelObjectiveKind.SkasaIceBoom)
                    {
                        A.DrawSimpleWarningCircle(at, SkasaRules.BoomWarnSize, age, SkasaRules.BoomWarnMs / 1000f, .05f, 0);

                        if (age >= 1.3f)
                        {
                            A.NfDraw("sk_boom_b", age - 1.3f, at, 1, o.Direction, false);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.SkasaIceCrack)
                    {
                        A.NfDraw("sk_crack", age, at, 1, o.Direction, false);
                        A.DrawSimpleWarningCircle(
                            at,
                            SkasaRules.CrackWarnSize,
                            age - SkasaRules.CrackWarnAtMs / 1000f,
                            SkasaRules.CrackWarnMs / 1000f,
                            .05f,
                            0);
                    }
                }
            }

            // Hismar: SwingTailReady(Second).act frame 0 SIMPLE WARNING 1200 / 1500 (+100) + WarningCircleThin1000_00 (BOTTOM); SwingTail frame 3 SwingTailBottom_00
            //  (BOTTOM); the incoming's landing BOTTOM / back objects (MAP 1020 255); the chomp object's warning stage (SIMPLE WARNING 600 / 1000 + WarningCircleThinFirst_00)
            void DrawHismarGround(BossState b, int f, float t)
            {
                DrawHismarR23Ground(f); // round 23: stone-area warnings / areas, Roar ground + warnings (every viewed room; RaidDemoApp.BakalRound23Hismar.cs)
                if (DrawHismarRcGround(f))
                {
                    return; // round 22: the path gate, kill stones, RoarCenter warnings; true = Hismar is in the other map
                }

                DrawHismarRestoreGround(f); // 2026-12-09 restore round 2 (warnings, BOTTOM layers, fly-rush ground)
                DrawHismarPhase2Ground(f); // 2026-12-09 restore round 6 (roar-blast warnings / BOTTOM, pits)
                A.DrawHismarGaugeAreas(); // 2026-12-06 the yellow GaugePlusArea rings that feed the 광기 gauge (RaidDemoApp.HismarBerserkGauge.cs)
                var p = A.ScreenPoint(b.Position);
                var g = A.sim.CurrentDragonGeo;
                DrawHismarKnockOutGround(); // round 20
                DrawHismarGimmick21Ground(f); // round 21
                if (A.sim.DragonAction == RaidSimulation.DragonActAttack0)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge;

                    if (sub == 0 || sub == 2)
                    {
                        A.DrawSimpleWarningCircle(p, HismarRules.SwingWarnSize, st, HismarRules.SwingWarnMs / 1000f, .1f, 0);
                        A.NfDraw("hm_ready_warn", st, p, 1, f, false);
                    }
                    else if (st >= 1.0f)
                    {
                        A.NfDraw("hm_swing_bottom", st - 1.0f, p, 1, f, false);
                    }
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActIncoming)
                {
                    var land = A.ScreenPoint(DragonRules.World(g, 1020, 255));

                    if (t >= 3.34f)
                    {
                        A.NfDraw("hm_inc_back", t - 3.34f, land, 1, 1, false);
                    }

                    if (t >= 3.64f)
                    {
                        A.NfDraw("hm_inc_bottom", t - 3.64f, land, 1, 1, false);
                    }
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.Kind != NabelObjectiveKind.HismarCrash || o.RoomId != A.ViewedRoom || o.State != 0)
                    {
                        continue;
                    }

                    float age = (A.PresentationVisualTick - o.SpawnTick) / 60f;
                    var at = A.ScreenPoint(o.Position);
                    A.DrawSimpleWarningCircle(at, HismarRules.WarnSize, age, HismarRules.WarnMs / 1000f, .1f, 0);
                    A.NfDraw("hm_crash_warn", age, at, 1, o.Direction, false);
                }
            }

            // Spirazzi: Normal_Att_0 / _2 frame 1 SIMPLE WARNING (750, 120) / (750, 0) 600 / 1340 (+100); ShockWave (BOTTOM) where the hit object
            //  is made (after the 160 px lunge); Normal_Att_2 frame 8 NomalAttack03_08 (BOTTOM); the incoming's BOTTOM layers
            void DrawSpirazziGround(BossState b, int f, float t)
            {
                var p = A.ScreenPoint(b.Position);
                var from = new Vector2(A.sim.DragonLungeFromX, b.Position.y);
                var to = from + new Vector2(f * 160f / DragonRules.PxX, 0);
                DrawSpirazziBreathGround(p, f, t); // round 20
                DrawSpirazziGimmick21Ground(f); // round 21
                DrawSpirazziGimmick22Ground(f); // round 22
                DrawSpirazziRestoreGround(f); // 2026-12-09 restore round 3 (warnings, BOTTOM layers, targets / drops)
                DrawSpirazziPhase2Ground(f); // 2026-12-09 restore round 4 (phase-2 warnings, BOTTOM layers)
                if (A.sim.DragonAction == RaidSimulation.DragonActAttack0)
                {
                    A.DrawSimpleWarningCircle(
                        SkasaOff(from, f, 750, 120),
                        SpirazziRules.WarnSize,
                        t - .12f,
                        SpirazziRules.WarnMs / 1000f,
                        .1f,
                        0);

                    if (t >= 1.52f)
                    {
                        A.NfDraw("sp_att0_wave", t - 1.52f, SkasaOff(to, f, 600, 120), 1, f, false);
                    }
                }
                else if (A.sim.DragonAction == RaidSimulation.DragonActAttack1)
                {
                    A.DrawSimpleWarningCircle(
                        SkasaOff(from, f, 750, 0),
                        SpirazziRules.WarnSize,
                        t - .16f,
                        SpirazziRules.WarnMs / 1000f,
                        .1f,
                        0);

                    if (t >= 1.46f)
                    {
                        A.NfDraw("sp_att2_wave", t - 1.46f, SkasaOff(to, f, 620, 10), 1, f, false);
                    }

                    if (t >= 2.22f)
                    {
                        A.NfDraw("sp_att2_end_bb", t - 2.22f, p, 1, f, false);
                    }
                }
                else if (A.sim.DragonAction == RaidSimulation.DragonActIncoming)
                {
                    var up = p + new Vector2(0, -120);

                    if (t >= 2.0f)
                    {
                        A.NfDraw("sp_inc_s0", t - 2.0f, up, 1, f, false);
                    }

                    if (t >= 3.22f)
                    {
                        A.NfDraw("sp_inc_mid3", t - 3.22f, p, 1, f, false);
                    }

                    if (t >= 4.62f)
                    {
                        A.NfDraw("sp_inc_last4", t - 4.62f, p, 1, f, false);
                    }
                }
            }

            // above the actors: explosions
            void DrawSkasaOver()
            {
                DrawBakalAccelWorld(); // round 19 공략 가속 aura (every Bakal-route room)
                if (A.sim == null || !A.sim.InDragonBossRoom)
                {
                    return;
                }

                A.LoadBakalSkasaArt();
                DrawHismarR23Over(); // round 23: falling stones, area crash / explosion, roar art (every viewed room; RaidDemoApp.BakalRound23Hismar.cs)
                if (DrawHismarRcOver())
                {
                    return; // round 22: RoarCenter layers / falling stones; true = Hismar is in the other map
                }

                DrawSkasaMazeOver(); // 2026-12-09 restore round 7 (walls, maze blizzards, side-room breath)
                DrawSpzMainOver(); // 2026-12-09 restore round 8 (the zombies of the viewed map)

                if (SpzMainBossHidden())
                {
                    return;
                }

                if (SkasaMazeBossHidden())
                {
                    return; // the viewed map is not the boss's
                }

                var b = A.sim.Boss;
                int f = A.sim.DragonFacing;
                float t = A.SkasaAge;
                var g = A.sim.CurrentDragonGeo;

                if (A.sim.BakalDragon == DragonRules.Skasa)
                {
                    DrawSkasaDiveOver(f, t); // round 19
                }

                DrawDragonGimmick21Over(); // round 21
                DrawDragonGimmick22Over(); // round 22
                DrawBakalVarietyOver(); // 2026-11-22 BAKAL-VARIETY round 1
                DrawSkasaRestoreOver(); // 2026-12-09 restore round 1
                DrawSkasaPhase2Over(); // 2026-12-09 restore round 5 (Skasa icicle / icepillar / blizzard / snowfall / telephone)
                DrawHismarRestoreOver(); // 2026-12-09 restore round 2
                DrawHismarPhase2Over(); // 2026-12-09 restore round 6 (falling stones, stone blasts, pit end)
                DrawSpirazziRestoreOver(); // 2026-12-09 restore round 3
                DrawSpirazziPhase2Over(); // 2026-12-09 restore round 4
                if (A.sim.BakalDragon == DragonRules.Hismar)
                {
                    if (A.sim.DragonAction == RaidSimulation.DragonActAttack0
                        && (A.sim.DragonSub == 1 || A.sim.DragonSub == 3)
                        && A.DragonSubAge >= 1.0f)
                    {
                        A.NfDraw("hm_swing_front", A.DragonSubAge - 1.0f, SkasaOff(b.Position, f, 0, 45), 1, f, false);
                    }

                    if (A.sim.DragonAction == RaidSimulation.DragonActIncoming)
                    {
                        var land = A.ScreenPoint(DragonRules.World(g, 1020, 255));

                        if (t >= 3.34f)
                        {
                            A.NfDraw("hm_inc_front", t - 3.34f, land, 1, 1, false);
                        }

                        if (t >= 4.22f)
                        {
                            A.NfDraw("hm_inc_effect", t - 4.22f, SkasaOff(b.Position, 1, -340, 0) + new Vector2(0, -290), 1, 1, false);
                        }
                    } // PARENT -340 0 MAP 290 (facing right at that point; z 290 up)
                }

                if (A.sim.BakalDragon == DragonRules.Spirazzi && A.sim.DragonAction == RaidSimulation.DragonActIncoming)
                {
                    A.NfDraw(
                        "sp_inc_smoke",
                        t,
                        A.ScreenPoint(DragonRules.World(g, 1355, 230)) + new Vector2(0, -120),
                        1,
                        f,
                        false); // COVER
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    float age = (A.PresentationVisualTick - o.SpawnTick) / 60f;
                    var at = A.ScreenPoint(o.Position);

                    if (o.Kind == NabelObjectiveKind.SkasaIceBoom)
                    {
                        A.NfDraw("sk_boom", age, at, 1, o.Direction, false);
                    }
                    else if (o.Kind == NabelObjectiveKind.SkasaIceCrackExp)
                    {
                        A.NfDraw("sk_crackexp", age, at, 1, o.Direction, false);
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarCrash && o.State == 1)
                    {
                        float ca = (A.PresentationVisualTick - o.StateStartTick) / 60f;
                        A.NfDraw("hm_crash", ca, at, 1, o.Direction, false);
                        A.NfDraw("hm_crash_dust", ca, at, 1, o.Direction, false);
                    }
                }
            }
        }
    }
}
