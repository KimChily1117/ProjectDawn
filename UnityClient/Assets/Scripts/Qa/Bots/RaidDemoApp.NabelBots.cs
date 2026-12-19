using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
using ProjectDawn.View;
namespace DnfRaidDemo
{
    // Phase 5i: the Nabel raid's QA / offline-review bots (the solo / 4p auto command, --qa-hold-fire, --qa-nabel-ride, and the review
    //  bots of --nabel-banish / --nabel-clear-qte / --nabel-clear-sphere / the fire mains). QA stays in RaidDemoApp; moved here from the
    //  Nabel files that went to Scripts/Bosses/Nabel. Same code.
    public sealed partial class RaidDemoApp
    {
        // from NabelPresenter.FireMain2.cs (phase 5i: QA bot, stays in RaidDemoApp)
        // Review bot (offline review only): bring the spear circle to a fire orb, pick blue orbs, push the nearest wall.
        PlayerCommand NabelM2QaCommand()
        {
            var p = sim.Players[0];
            var c = new PlayerCommand { PlayerId = 0 };

            if (!sim.NabelM2Active || sim.NabelM2[1] != 1)
            {
                return c;
            }

            var o = sim.NabelM2Obj;
            float px = NabelArena.Px(p.Position.x), py = NabelArena.Py(p.Position.y);
            Vector2 goal = new Vector2(NabelArena.CenterX, NabelArena.CenterY - 20);
            bool has = false;
            float best = 1e9f;
            bool spear = false;

            for (int b = 0; b + NabelPresenter.M2R <= o.Count; b += NabelPresenter.M2R)
            {
                if ((int)o[b] == 4 && (int)o[b + 7] == 0 && (int)o[b + 4] == 0)
                {
                    spear = true;
                }
            }

            if (spear)
            {
                for (int b = 0; b + NabelPresenter.M2R <= o.Count; b += NabelPresenter.M2R)
                {
                    if ((int)o[b] == 2 && (int)o[b + 4] == 1)
                    {
                        float d = Mathf.Abs(o[b + 2] - px) + Mathf.Abs(o[b + 3] - py);

                        if (d < best)
                        {
                            best = d;
                            goal = new Vector2(o[b + 2], o[b + 3]);
                            has = true;
                        }
                    }
                }
            }

            if (!has && !sim.NabelM2Carrying(0))
            {
                for (int b = 0; b + NabelPresenter.M2R <= o.Count; b += NabelPresenter.M2R)
                {
                    if ((int)o[b] == 3 && (int)o[b + 4] <= 1)
                    {
                        float d = Mathf.Abs(o[b + 2] - px) + Mathf.Abs(o[b + 3] - py);

                        if (d < best)
                        {
                            best = d;
                            goal = new Vector2(o[b + 2], o[b + 3]);
                            has = true;
                        }
                    }
                }
            }

            if (!has && sim.NabelM2Carrying(0))
            {
                for (int b = 0; b + NabelPresenter.M2R <= o.Count; b += NabelPresenter.M2R)
                {
                    if ((int)o[b] == 1 && (int)o[b + 4] == 3)
                    {
                        float depth = RaidSimulation.NabelM2WallDepth(o, b, px, py);

                        if (depth == float.MinValue)
                        {
                            continue;
                        }

                        float d = -depth;

                        if (d < best)
                        {
                            best = d;
                            float fx2, fy2;
                            RaidSimulation.NabelM2WallForward(o[b + 7], o[b + 8], out fx2, out fy2);
                            goal = new Vector2(px + fx2 * (d + 10), py + fy2 * (d + 10));
                            has = true;
                        }
                    }
                }
            }

            var to = new Vector2((goal.x - px) / 56f, -(goal.y - py) / 32f);

            if (to.magnitude > .12f)
            {
                c.Move = to.normalized;
                c.Run = to.magnitude > 1.5f;
            }

            return c;
        }

        // from NabelPresenter.FireMain0.cs (phase 5i: QA bot, stays in RaidDemoApp)
        // Review bot (offline review only): shelter the bullets / the meteor in a pillar, carry repair kits, hide for the erase.
        PlayerCommand NabelM0QaCommand()
        {
            var p = sim.Players[0];
            var c = new PlayerCommand { PlayerId = 0 };

            if (!sim.NabelM0Active)
            {
                return c;
            }

            int ph = sim.NabelM0[1];
            float px = NabelArena.Px(p.Position.x), py = NabelArena.Py(p.Position.y);
            Vector2 goal = new Vector2(NabelArena.CenterX, NabelArena.CenterY);
            int best = -1, worst = -1;

            for (int k = 0; k < 4; k++)
            {
                if (sim.NabelM0Pillar[k * 3 + 1] != 2)
                {
                    continue;
                }

                if (best < 0 || sim.NabelM0Pillar[k * 3] > sim.NabelM0Pillar[best * 3])
                {
                    best = k;
                }

                if (worst < 0 || sim.NabelM0Pillar[k * 3] < sim.NabelM0Pillar[worst * 3])
                {
                    worst = k;
                }
            }

            bool bulletTarget = (sim.NabelM0[12] & 1) != 0
                && (sim.NabelM0[4] == 0 || sim.NabelM0[5] == 0),
                meteorTarget = (sim.NabelM0[12] & 2) != 0 && sim.NabelM0[6] == 0;
            int shelter = bulletTarget ? best : meteorTarget ? worst : (ph == 7 && NabelView.M0PhaseAge > 4f) || ph == 8 ? best : -1;
            var o = sim.NabelM0Obj;
            int carried = -1;

            for (int b = 0; b + NabelPresenter.M0R <= o.Count; b += NabelPresenter.M0R)
            {
                if ((int)o[b] == 2 && (int)o[b + 4] == 2 && (int)o[b + 6] == 0)
                {
                    carried = b;
                }
            }

            if (shelter >= 0)
            {
                goal = new Vector2(RaidSimulation.NabelM0PillarPos[shelter * 2], RaidSimulation.NabelM0PillarPos[shelter * 2 + 1] + 60);
            }
            else if (carried >= 0 && worst >= 0 && sim.NabelM0Pillar[worst * 3] < 100)
            {
                goal = new Vector2(RaidSimulation.NabelM0PillarPos[worst * 2], RaidSimulation.NabelM0PillarPos[worst * 2 + 1] + 20);
            }
            else
            {
                float bd = 1e9f;

                for (int b = 0; b + NabelPresenter.M0R <= o.Count; b += NabelPresenter.M0R)
                {
                    if ((int)o[b] == 2 && (int)o[b + 4] == 1 && carried < 0)
                    {
                        float d = Mathf.Abs(o[b + 2] - px) + Mathf.Abs(o[b + 3] - py);

                        if (d < bd)
                        {
                            bd = d;
                            goal = new Vector2(o[b + 2], o[b + 3]);
                        }
                    }
                }
            }

            var to = new Vector2((goal.x - px) / 56f, -(goal.y - py) / 32f);

            if (to.magnitude > .12f)
            {
                c.Move = to.normalized;
                c.Run = to.magnitude > 1.5f;
            }

            return c;
        }
        // from NabelPresenter.ClearSphere.cs (phase 5i: QA bot, stays in RaidDemoApp)
        // Offline review (--nabel-clear-sphere): four spheres as if players had been hit; the bot guards the first two guard
        //  circles and leaves the other two, so Nabel gets a shield, then it plays the clear (parry + QTE) and clearend follows.
        bool nabelClearSphereReview, csReviewSpawned;
        int csQaGuardAt = -1000;
        readonly List<int> csQaOrder = new List<int>();

        AttackZone NabelSphereQaZone()
        {
            AttackZone pick = null;

            foreach (var z in sim.Zones)
            {
                if (z.FromPlayer
                    || z.Tag == null
                    || !z.Tag.EndsWith("Sphere", StringComparison.Ordinal)
                    || z.Age < 0
                    || z.Age >= z.Telegraph)
                {
                    continue;
                }

                if (!csQaOrder.Contains(z.Id))
                {
                    csQaOrder.Add(z.Id);
                }

                if (csQaOrder.IndexOf(z.Id) < 2 && (pick == null || z.Telegraph - z.Age < pick.Telegraph - pick.Age))
                {
                    pick = z;
                }
            }

            return pick;
        }

        PlayerCommand NabelSphereQaCommand()
        {
            if (!csReviewSpawned && sim.NabelClearTime && sim.NabelModeElapsed > 90)
            {
                csReviewSpawned = true;
                sim.ResetForSphereTest(560, 400, 960, 480, 700, 520, 1050, 380);
            }

            var z = NabelSphereQaZone();

            if (z == null)
            {
                return NabelClearQaCommand();
            }

            var p = sim.Players[0];
            var c = new PlayerCommand { PlayerId = 0 };
            float left = z.Telegraph - z.Age;
            var to = (Vector2)z.Center - (Vector2)p.Position;

            if (to.magnitude > .15f)
            {
                c.Move = to.normalized;
                c.Run = to.magnitude > 1.5f;
            }

            if (to.magnitude < 1.2f && left < .14f && left > .025f && p.Guard.Charges > 0 && sim.TickIndex - csQaGuardAt > 20)
            {
                c.Guard = true;
                csQaGuardAt = sim.TickIndex;
                c.Move = Vector2.zero;
            }

            return c;
        }

        bool NabelSphereQaVulnerable()
        {
            var z = NabelSphereQaZone();
            return z != null && z.Telegraph - z.Age < .2f && sim.Players[0].Guard.ActiveUntil > sim.TickIndex;
        }
        // from NabelPresenter.ClearQte.cs (phase 5i: QA bot, stays in RaidDemoApp)
        // Offline review (--nabel-clear-qte): player 0 parries the violet circle and plays both QTE rounds.
        int clearQaGuardAt = -1000;

        PlayerCommand NabelClearQaCommand()
        {
            var p = sim.Players[0];
            var c = new PlayerCommand { PlayerId = 0 };

            if (sim.NabelClearGrabbed == 0)
            {
                if (sim.NabelClearQtePhase == 1)
                {
                    float cur = sim.NabelClearCursor * 100;
                    c.TimingTap = cur >= sim.NabelClearQteWindow + 8 && cur <= sim.NabelClearQteWindow + 22;
                }
                else if (sim.NabelClearQtePhase == 2)
                {
                    c.SpecialTap = sim.TickIndex % 6 == 0;
                }

                return c;
            }

            // v92 fire middle: hide in the strip behind the middle building until the white falling attack comes
            for (int i = 0; i + 4 < sim.NabelBuildings.Count; i += 5)
            {
                if (sim.NabelBuildings[i + 4] < 100 || sim.Zones.Exists(z => z.Tag != null && z.Tag.EndsWith("DomeWhite")))
                {
                    continue;
                }

                Vector2 hide = NabelArena.ToWorld(
                    sim.NabelBuildings[i] + 120 * RaidSimulation.NabelBuildingSafeDir(sim.NabelBuildings[i], sim.NabelBuildings[i + 4]),
                    sim.NabelBuildings[i + 1]);
                var th = hide - (Vector2)p.Position;

                if (th.magnitude > .15f)
                {
                    c.Move = th.normalized;
                    c.Run = true;
                }

                return c;
            }

            // fire_normal_3: stand in the nearest green box while the 1800 dome is pending, then parry the white falling attack at the centre
            bool bigDome = sim.Zones.Exists(z => z.Tag != null
                && z.Tag.EndsWith("DomeParry")
                && z.Radius > 10
                && z.Age < z.Telegraph + .2f);

            if (bigDome && sim.NabelBuildings.Count >= 5)
            {
                Vector2 best = p.Position;
                float bd = 1e9f;

                for (int i = 0; i + 4 < sim.NabelBuildings.Count; i += 5)
                {
                    Vector2 w = NabelArena.ToWorld(
                        sim.NabelBuildings[i] + 120 * RaidSimulation.NabelBuildingSafeDir(sim.NabelBuildings[i], sim.NabelBuildings[i + 4]),
                        sim.NabelBuildings[i + 1]);
                    float d = (w - (Vector2)p.Position).sqrMagnitude;

                    if (d < bd)
                    {
                        bd = d;
                        best = w;
                    }
                }

                var to = best - (Vector2)p.Position;

                if (to.magnitude > .15f)
                {
                    c.Move = to.normalized;
                    c.Run = true;
                }

                return c;
            }

            foreach (var z in sim.Zones)
            {
                if (z.Tag == null || !(z.Tag.EndsWith("ClearParry") || z.Tag.EndsWith("DomeWhite")))
                {
                    continue;
                }

                float left = z.Telegraph - z.Age;
                var to = (Vector2)z.Center - (Vector2)p.Position;

                if (to.magnitude > .15f)
                {
                    c.Move = to.normalized;
                }

                if (left < .14f && left > .025f && p.Guard.Charges > 0 && sim.TickIndex - clearQaGuardAt > 20)
                {
                    c.Guard = true;
                    clearQaGuardAt = sim.TickIndex;
                    c.Move = Vector2.zero;
                }
            }

            return c;
        }
        // from NabelPresenter.Banish.cs (phase 5i: QA bot, stays in RaidDemoApp)
        // Offline review (--nabel-banish): fire_normal_3 with the white falling attack left unguarded, then the bot guards
        //  every violet attack of the side map that reaches it.
        bool nabelBanishReview;
        int banQaGuardAt = -1000;

        bool NabelBanQaThreat(out AttackZone hit)
        {
            hit = null;
            var p = sim.Players[0];
            float best = 1e9f;

            foreach (var z in sim.Zones)
            {
                if (!NabelPresenter.NbTag(z) || z.RoomId != p.RoomId || z.GuardCue <= 0 || z.Age < 0 || z.Age >= z.Telegraph)
                {
                    continue;
                }

                float left = z.Telegraph - z.Age;

                if (left < best)
                {
                    best = left;
                    hit = z;
                }
            }

            return hit != null;
        }

        PlayerCommand NabelBanQaCommand()
        {
            var p = sim.Players[0];
            var c = new PlayerCommand { PlayerId = 0 };
            int stage = sim.NabelBanStage(0);

            if (stage == 0)
            { // before the banish: stand in the white circle and do not guard it
                var white = sim.Zones.Find(z => z.Tag != null && z.Tag.EndsWith("DomeWhite", StringComparison.Ordinal) && z.Age >= 0);

                if (white == null)
                {
                    return NabelClearQaCommand();
                }

                var to = (Vector2)white.Center + new Vector2(-2f, 0) - (Vector2)p.Position;

                if (to.magnitude > .15f)
                {
                    c.Move = to.normalized;
                    c.Run = true;
                }

                return c;
            }

            if (stage != RaidSimulation.BanWait)
            {
                return c;
            }

            AttackZone z;

            if (!NabelBanQaThreat(out z))
            { // idle: drift to the middle of the floor
                var home = (Vector2)NabelArena.ToWorld(784, 440) - (Vector2)p.Position;

                if (home.magnitude > 1.5f)
                {
                    c.Move = home.normalized;
                }

                return c;
            }

            float left = z.Telegraph - z.Age;
            bool inside = RaidSimulation.Intersects(z, p.Position, RaidSimulation.PlayerHurtboxHalfSize);

            if (!inside)
            {
                var to = (Vector2)z.Center - (Vector2)p.Position;

                if (z.Shape == ZoneShape.Box)
                {
                    to = new Vector2(0, to.y);
                }

                if (to.magnitude > .1f)
                {
                    c.Move = to.normalized;
                    c.Run = to.magnitude > 2f;
                }
            }

            if (inside && left < .14f && left > .025f && p.Guard.Charges > 0 && sim.TickIndex - banQaGuardAt > 20)
            {
                c.Guard = true;
                banQaGuardAt = sim.TickIndex;
                c.Move = Vector2.zero;
            }

            return c;
        }

        // The guard needs the hit: practice invulnerability is lifted for the white falling attack and for a violet attack about to land.
        bool NabelBanQaVulnerable()
        {
            if (sim.NabelBanStage(0) == 0)
            {
                return sim.Zones.Exists(z => z.Tag != null
                    && z.Tag.EndsWith("DomeWhite", StringComparison.Ordinal)
                    && z.Age > z.Telegraph - .3f);
            }

            AttackZone z;
            return sim.NabelBanStage(0) == RaidSimulation.BanWait
                && NabelBanQaThreat(out z)
                && z.Telegraph - z.Age < .2f
                && sim.Players[0].Guard.ActiveUntil > sim.TickIndex;
        }

        // from NabelPresenter.Raid.cs (phase 5i: QA bot, stays in RaidDemoApp)
        int nabelQaPhase = -1, nabelQaPhaseTick, nabelQaGuardAt = -10000, nabelQaPotionAt = -10000, nabelQaReviveAt = -10000;
        int nabelQaCaptureKey = -999;
        static readonly bool qaHoldFire = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-hold-fire") >= 0;
        static readonly int qaHoldStage = QaHoldStage();

        static int QaHoldStage()
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "--qa-hold-stage");
            int n;
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out n) ? n : -1;
        }
        // v195 --qa-hold-boss-phase N (QA only, with --qa-hold-fire): hold only while NabelBossPhase == N (e.g. stage 1 phase 2 = the prototype)
        static readonly int qaHoldBossPhase = QaHoldBossPhase();

        static int QaHoldBossPhase()
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "--qa-hold-boss-phase");
            int n;
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out n) ? n : -1;
        }
        // 2026-11-21 r15 build QA (default OFF) --qa-nabel-ride: during 전류 폭우 (WATER_MAIN_1) each bot walks to ridable (seat % 2) once it can be
        //  mounted, sends cmd.NabelMount (the same command bit the Z key latches; the server re-checks the range in NabelW1TryMount), then walks
        //  onto the nearest bead. Bots without a free ridable fall back to the normal bot. Only for live checks of the mount / bead / burble path.
        static readonly bool qaNabelRide = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-nabel-ride") >= 0;
        int qaRideMountAt = -1000;

        PlayerCommand QaNabelRideCommand(PlayerState p, PlayerCommand c)
        {
            int id = p.Id;
            Vector2 me = (Vector2)p.Position;
            Vector2? target = null;

            if (sim.NabelW1RiderOf(id) < 0)
            {
                if (sim.NabelW1MountInRange(id))
                {
                    if (sim.TickIndex - qaRideMountAt > 20)
                    {
                        c.NabelMount = true;
                        qaRideMountAt = sim.TickIndex;
                    }

                    c.Move = Vector2.zero;
                    return c;
                }

                int r = id % 2;

                if (sim.NabelW1RidableAt(r, out var px, out var st, out var stt, out var seat, out var eat)
                    && st == RaidSimulation.RdStay
                    && seat < 0)
                {
                    target = (Vector2)NabelArena.ToWorld(px.x, px.y);
                }
            }
            else
            {
                float best = 1e9f;

                for (int b = 0; b < RaidSimulation.BdN; b++)
                {
                    if (!sim.NabelW1BeadAt(b, out var px, out var st, out var stt) || st == RaidSimulation.BdEat)
                    {
                        continue;
                    }

                    Vector2 wp = (Vector2)NabelArena.ToWorld(px.x, px.y);
                    float d = (wp - me).sqrMagnitude;

                    if (d < best)
                    {
                        best = d;
                        target = wp;
                    }
                }

                if (target == null)
                {
                    return c; // riding, nothing to eat: stay
                }
            }

            if (target == null)
            {
                return null;
            }

            var delta = target.Value - me;
            c.Run = true;
            c.Move = delta.magnitude > .05f ? delta.normalized : Vector2.zero;
            return c;
        }

        PlayerCommand NabelAutoCommand()
        {
            if (AnimaFirstQa)
            {
                UpdateAnimaFirstQa();
            }

            int captureKey = sim.NabelStage * 100 + sim.NabelBossPhase * 10 + sim.NabelCoop.QtePhase;

            if (sim.NabelMechanicKind == 6 && nabelQaCaptureKey != captureKey)
            {
                nabelQaCaptureKey = captureKey;
                Capture("nabel-qte-" + captureKey + ".png");
            }

            int id = net.LocalPlayerId;
            var p = sim.Players[id];
            var c = new PlayerCommand { PlayerId = id };

            if (p.Hp <= 0)
            {
                if (sim.ReviveCharges > 0 && sim.TickIndex - nabelQaReviveAt > 60)
                {
                    c.Revive = true;
                    nabelQaReviveAt = sim.TickIndex;
                }

                return c;
            }

            if (sim.NabelQteActor(id))
            {
                {
                    float cur = sim.NabelTimingCursor * 100f;
                    c.TimingTap = sim.NabelCoop.QtePhase == 1 && cur >= sim.NabelQteWindow + 8 && cur <= sim.NabelQteWindow + 22;
                }
                c.SpecialTap = sim.NabelCoop.QtePhase == 2 && sim.TickIndex % 5 == 0;
                return c;
            }

            if (p.Hp < p.MaxHp * (museOriginalQa ? .68f : .55f)
                && p.PotionCharges > 0
                && sim.TickIndex >= p.NextPotionTick
                && sim.TickIndex - nabelQaPotionAt > 30)
            {
                c.Potion = true;
                nabelQaPotionAt = sim.TickIndex;
            }

            if (qaNabelRide && sim.NabelW1Running)
            {
                var rc = QaNabelRideCommand(p, c);

                if (rc != null)
                {
                    return rc;
                }
            } // r15 build QA (default OFF)
            if ((AnimaFirstQa || sim.Players.Count == 1) && sim.NabelMechanicKind == 8)
            {
                return AnimaSplitQaCommand(p, c); // 2026-11-20 round 2: the solo bot uses the split solver too
            }

            if (FrenzyQaActive(p))
            {
                return FrenzyQaCommand(p, c); // 2026-11-20 round 2: Frenzy rooms (RaidDemoApp.FrenzyQa.cs)
            }

            var goal = sim.Boss.Position + new Vector2(-1.45f, (id - 1.5f) * .22f);

            if (sim.NabelMajorMechanicActive && sim.NabelMechanicKind != 4)
            {
                // Keep moving during marked explosions, rather than returning to an unsafe boss point.
                var center = new Vector2(-4 + id * 2.5f, (id % 2 == 0 ? -1 : 1) * .65f);
                float angle = sim.Elapsed * 2.8f + id * 1.57f;
                goal = center + new Vector2(Mathf.Cos(angle) * 1.25f, Mathf.Sin(angle) * 1.3f);
            }

            goal = NabelQaCoopGoal(p, goal);
            bool qaTower = QaTowerGoal(
                p,
                ref goal); // v206 --qa-tower-attack (default off): Tower_Calling's tower rooms (RaidDemoApp.QaTowerAttack.cs)
            c.Run = sim.NabelMechanicKind == 9 || sim.NabelMechanicKind == 7 || qaTower;
            c.Move = (goal - p.Position).magnitude > (sim.NabelMechanicKind == 9 ? .06f : .18f)
                ? (goal - p.Position).normalized
                : Vector2.zero;

            foreach (var z in sim.Zones)
            {
                if (z.RoomId != p.RoomId
                    || z.FromPlayer
                    || z.Age < 0
                    || z.Age > z.Telegraph + z.ActiveTime
                    || !RaidSimulation.Intersects(z, p.Position, RaidSimulation.PlayerHurtboxHalfSize))
                {
                    continue;
                }

                float left = z.Telegraph - z.Age;

                if (z.Shape == ZoneShape.Sector && left < 1f)
                {
                    float turn = (z.AngleDegrees * .5f + 24) * Mathf.Deg2Rad, heading = z.RotationDegrees * Mathf.Deg2Rad;
                    float radius = Mathf.Clamp(((Vector2)p.Position - (Vector2)z.Center).magnitude, 1.6f, 2.4f);
                    var a = (Vector2)z.Center + new Vector2(Mathf.Cos(heading + turn), Mathf.Sin(heading + turn)) * radius;
                    var b = (Vector2)z.Center + new Vector2(Mathf.Cos(heading - turn), Mathf.Sin(heading - turn)) * radius;
                    c.Run = true;
                    c.Move = (((a - (Vector2)p.Position).sqrMagnitude < (b - (Vector2)p.Position).sqrMagnitude
                        ? a
                        : b) - (Vector2)p.Position).normalized;
                    return c;
                }

                if (z.GroundOnly && left < .3f && left > .12f)
                {
                    c.Jump = true;
                    c.Move = Vector2.zero;
                    return c;
                }

                // QA deliberately waits for purple on split cubes; reflecting every ordinary
                // bounce needlessly postpones the sixth landing and can miss the40s source deadline.
                bool guardThis = z.Tag != "NabelAnimaSplitLanding" || z.GuardCue == 2;

                if (guardThis
                    && z.GuardCue > 0
                    && left < .14f
                    && left > .025f
                    && p.Guard.Charges > 0
                    && sim.TickIndex >= p.Guard.ActiveUntil
                    && sim.TickIndex - nabelQaGuardAt > 20)
                {
                    c.Guard = true;
                    nabelQaGuardAt = sim.TickIndex;
                    c.Move = Vector2.zero;
                    return c;
                }

                if (z.GuardCue == 0 && !z.GroundOnly && z.Tag != "NabelTowerExplosion" && left < .6f)
                {
                    c.Move = new Vector2(0, p.Position.y > z.Center.y ? 1 : -1);
                    return c;
                }
            }

            int phaseKey = sim.NabelStage * 2 + sim.NabelBossPhase;

            if (nabelQaPhase != phaseKey)
            {
                nabelQaPhase = phaseKey;
                nabelQaPhaseTick = sim.TickIndex;
            }

            if (qaTower)
            {
                return QaTowerCommand(
                    p,
                    c); // v206: towers only (the boss cannot be hit from a tower room), so --qa-hold-fire does not apply here
            }

            // Recording choreography: observe ordinary boss inputs before attacking; no HP or phase mutation.
            if ((recordFour || AnimaFirstQa)
                && !sim.NabelCorridor
                && (sim.TickIndex - nabelQaPhaseTick < 1500 || ((sim.NabelMajorMechanicActive || sim.AnimaSurviveRunning || sim.AnimaScreenRunning) && sim.NabelMechanicKind != 4 && sim.NabelMechanicKind != 6)))
            {
                if (p.Job == CharacterJob.Muse
                    && p.AttackTime <= 0
                    && p.Cooldowns[(int)SkillId.MuseNightDream] <= 0
                    && sim.Players.Exists(other => other.Hp < other.MaxHp * .8f))
                {
                    c.Skills = PlayerCommand.Bit(SkillId.MuseNightDream);
                }

                return c;
            }

            if (qaHoldFire
                && (qaHoldStage < 0 || sim.NabelStage == qaHoldStage)
                && (qaHoldBossPhase < 0 || sim.NabelBossPhase == qaHoldBossPhase))
            {
                return c; // v174 --qa-hold-fire: the bots never attack (state observation runs); v183 --qa-hold-stage N: only in that stage
            }

            // QA recording: a flaky split/path solve must not loop phase 1 forever; stop holding after 150 s of the phase.
            if (AnimaFirstQa
                && !sim.NabelCorridor
                && sim.TickIndex - nabelQaPhaseTick < 9000
                && (museOriginalQa ? (animaQaSuccessMask & 2) == 0 : animaQaSuccessMask != 7))
            {
                return c;
            }

            if (p.AttackTime > 0 || p.JumpHeight > 0 || NabelGuard.InStance(p.Guard, sim.TickIndex))
            {
                return c;
            }

            if ((goal - p.Position).magnitude > 1)
            {
                return c;
            }

            if (p.OverkillTime > 0 && p.OverkillAge > 1.2f)
            {
                c.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
                return c;
            }

            var skills = p.Job == CharacterJob.Muse
                ? new[] { SkillId.MuseLovelyTempo, SkillId.MuseNightDream, SkillId.MuseCultureShock }
                : new[]
                {
                    SkillId.BloodSword,
                    SkillId.Rage,
                    SkillId.ExtremeOverkill,
                    SkillId.BloodBoom,
                    SkillId.BloodSnatch,
                    SkillId.OutrageBreak,
                    SkillId.GoreCross,
                    SkillId.BloodRiven
                };

            foreach (var k in skills)
            {
                if ((k != SkillId.MuseNightDream || sim.Players.Exists(other => other.Hp < other.MaxHp * .8f))
                    && p.Cooldowns[(int)k] <= 0
                    && p.Mp >= SkillBook.Get(k, p.Job).Mp)
                {
                    c.Skills = PlayerCommand.Bit(k);
                    return c;
                }
            }

            c.Basic = true;
            return c;
        }
    }
}
