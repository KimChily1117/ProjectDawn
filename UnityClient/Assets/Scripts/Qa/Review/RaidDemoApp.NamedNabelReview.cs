using System;
using System.IO;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool nabelP1SpearReview, mobCellReview;
        bool eldirNumbersReview, corridorReview, nabelCycleFast, nabelClearQteReview, nabelMain2Review, nabelMain0Review;
        int nabelReviewNormal = -1;
        float reviewSeconds = 15.2f;
        bool namedNabelReview;
        float namedNabelReviewAt;
        int namedNabelCapture, namedNabelWarmup, namedReviewTickBase;
        string[] eldirReviewHigh = new string[0];
        int anima2Force = -2;
        bool anima2Forced;

        // v133c fixture only: --anima2 N starts Anima phase-2 pattern N (0 [12] cube defense, 1 [13] find, 2 [10] survive) as soon as
        //  phase 2 is idle; --anima2 11 keeps the source opener ([7] screen quadra) that phase 2 starts with.
        void Anima2ReviewForce()
        {
            if (anima2Force < -1
                || anima2Forced
                || sim.NabelStage != 0
                || sim.NabelBossPhase != 2
                || sim.NabelPhaseTransitionActive
                || sim.NabelTransition)
            {
                return;
            }

            if (anima2Force != 11)
            {
                sim.AnimaScreenOpenerTick = -1;
            }

            if (anima2Force == 11)
            {
                anima2Forced = sim.NabelMechanicKind == 11;
                return;
            }

            if (sim.NabelMechanicKind >= 0 || sim.NabelMechanicVulnerable)
            {
                return;
            }

            anima2Forced = true;
            typeof(RaidSimulation).GetMethod(
                "BeginNabelPattern",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(sim, new object[] { anima2Force, sim.Players[0] });
        }

        void EldirReviewHigh()
        {
            if (sim.NabelMechanicKind != 10)
            {
                return;
            }

            int a = sim.TickIndex - sim.NabelMechanicStartTick;

            if (a < EldirNumberRules.LoopEndTicks - 3 || a >= EldirNumberRules.LoopEndTicks)
            {
                return;
            }

            foreach (var o in sim.NabelObjectives)
            {
                if (o.Kind == NabelObjectiveKind.EldirNumber && Array.IndexOf(eldirReviewHigh, o.OwnerId.ToString()) >= 0)
                {
                    o.Progress = EldirNumberRules.Threshold;
                }
            }
        }

        bool StartNamedNabelReview(string[] args)
        {
            if (Array.IndexOf(args, "--named-nabel-review") < 0)
            {
                return false;
            }

            // Explicit offline visual fixture: never opens a Dawn connection or modifies live HP.
            namedNabelReview = true;
            Begin(NetworkRole.Offline);
            eldirNumbersReview = Array.IndexOf(args, "--eldir-numbers-review") >= 0;
            corridorReview = Array.IndexOf(args, "--corridor-review") >= 0;
            nabelCycleFast = Array.IndexOf(args, "--nabel-cycle-fast") >= 0;
            nabelClearQteReview = Array.IndexOf(args, "--nabel-clear-qte") >= 0;
            nabelMain2Review = Array.IndexOf(args, "--nabel-main2") >= 0;
            nabelMain0Review = Array.IndexOf(args, "--nabel-main0") >= 0;
            nabelBanishReview = Array.IndexOf(args, "--nabel-banish") >= 0;
            nabelClearSphereReview = Array.IndexOf(args, "--nabel-clear-sphere") >= 0;
            nabelReviewNormal = int.Parse(Arg("--nabel-normal", "-1"));

            if (nabelReviewNormal >= 0)
            {
                nabelClearQteReview = true;
            }

            reviewSeconds = float.Parse(Arg("--review-seconds", "15.2"), System.Globalization.CultureInfo.InvariantCulture);
            nabelP1SpearReview = Array.IndexOf(args, "--nabel-p1-spears") >= 0
                || Array.IndexOf(args, "--nabel-p1-grid") >= 0
                || Array.IndexOf(args, "--nabel-p1-incoming") >= 0; // v107 offline check of the phase-1 falling spears
            bool eldirStructures = Array.IndexOf(args, "--eldir-structures") >= 0;
            sim = new RaidSimulation(eldirNumbersReview
                || corridorReview
                || nabelP1SpearReview
                || eldirStructures
                || Array.IndexOf(args, "--anima-four") >= 0
                ? 4
                : 1)
            {
                ContentId = 2,
                NetworkPatternGate = eldirNumbersReview
            };
            sim.Start();
            var namedBoss = Arg("--named-boss", "anima");
            sim.NabelStage = namedBoss == "nabel" ? 2 : namedBoss == "eldir" ? 1 : 0;

            if (eldirNumbersReview)
            {
                sim.Players[0].Position = new ProjectDawn.Combat.RaidVector(-3, 0);
                sim.Players[1].Position = new ProjectDawn.Combat.RaidVector(-1, -2);
                sim.Players[2].Position = new ProjectDawn.Combat.RaidVector(-5, 1);
                sim.Players[3].Position = new ProjectDawn.Combat.RaidVector(2, 1.6f);
                sim.NabelStage = 1;
                typeof(RaidSimulation).GetMethod(
                    "BeginNabelPattern",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(sim, new object[] { 3, sim.Players[0] });
                // v133b fixture only: --eldir-skip N runs the pattern to age N at once; --eldir-high 0,2 puts those players at 200 just before the
                //  loop ends (shows special_barrier on them and hold_barrier on the rest)
                int eldirSkip = int.Parse(Arg("--eldir-skip", "0"));
                eldirReviewHigh = Arg("--eldir-high", "").Split(',');

                while (sim.NabelMechanicKind == 10 && sim.TickIndex - sim.NabelMechanicStartTick < eldirSkip)
                {
                    EldirReviewHigh();
                    sim.Tick(RaidSimulation.FixedStep, Array.Empty<PlayerCommand>());
                }

                if (eldirSkip > 0)
                {
                    namedReviewTickBase = sim.TickIndex - 1;
                }
            }
            else if (nabelP1SpearReview)
            {
                sim.NabelStage = 2;
                sim.Boss.Phase = 3;
                sim.Players[0].Position = new ProjectDawn.Combat.RaidVector(-4, 0);
                sim.Players[1].Position = new ProjectDawn.Combat.RaidVector(-1, -1.6f);
                sim.Players[2].Position = new ProjectDawn.Combat.RaidVector(1.5f, 1.4f);
                sim.Players[3].Position = new ProjectDawn.Combat.RaidVector(4.5f, -.4f);
                typeof(RaidSimulation).GetMethod(
                    "PlaceNabelPhase1",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(sim, null);

                if (Array.IndexOf(args, "--nabel-p1-incoming") >= 0)
                { // v110: the room entry with its incoming, then nothing else
                    sim.NabelCorridorNext = 2;
                    typeof(RaidSimulation).GetMethod(
                        "EnterNextNabelEncounter",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .Invoke(sim, new object[] { default(ProjectDawn.Combat.RaidVector) });
                }
                else
                {
                    sim.Players[0].Position = NabelArena.ToWorld(520, 420);
                    sim.Players[1].Position = NabelArena.ToWorld(430, 372);
                    sim.Players[2].Position = NabelArena.ToWorld(600, 470);
                    sim.Players[3].Position = NabelArena.ToWorld(700, 330);
                    typeof(RaidSimulation).GetMethod(
                        "BeginNabelPattern",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .Invoke(sim, new object[] { Array.IndexOf(args, "--nabel-p1-grid") >= 0 ? 5 : 0, sim.Players[0] });
                }
            }
            else if (corridorReview)
            {
                // Mob-room fixture: phase-2 death opens the corridor; the local Berserker keeps casting Extreme Overkill.
                sim.NabelBossPhase = 2;
                sim.Boss.Hp = 0;
                sim.Tick(RaidSimulation.FixedStep, Array.Empty<PlayerCommand>());
            }
            else if (Array.IndexOf(args, "--mob-cell") >= 0)
            { // v130 offline check of the mobs' source ANIs: the party stands in a field cell with its mobs
                mobCellReview = true;
                sim.NabelStage = 0;
                typeof(RaidSimulation).GetMethod(
                    "BeginNabelCellRoom",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(sim, new object[] { int.Parse(Arg("--mob-cell", "1")), default(ProjectDawn.Combat.RaidVector) });
            }
            else if (eldirStructures)
            { // v135 offline check of the phase-1 structures: a drone, a build_up and one tower of each type, already placed
                sim.NabelStage = 1;
                sim.NabelBossPhase = 1;
                sim.NetworkPatternGate = true;
                typeof(RaidSimulation).GetMethod(
                    "PlaceEldirRoom",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(sim, null);
                sim.EldirMainReadyTick = sim.TickIndex + 100000;

                void Add(NabelObjectiveKind k, float x, float y, int variant, int counter, int required)
                {
                    var at = RaidSimulation.EldirMap(x, y);
                    sim.EldirObjects.Add(new NabelObjective
                    {
                        Id = 20000 + sim.EldirObjects.Count,
                        Kind = k,
                        Position = at,
                        Anchor = at,
                        Destination = at,
                        OwnerId = -1,
                        Variant = variant,
                        Counter = counter,
                        Required = required,
                        State = 0,
                        StateStartTick = sim.TickIndex,
                        SpawnTick = sim.TickIndex,
                        RoomId = RaidSimulation.BossRoom,
                        Active = true
                    });
                }

                Add(NabelObjectiveKind.EldirDrone, 320, 300, 0, 0, 0);
                Add(NabelObjectiveKind.EldirBuildUp, 1250, 420, 1, 0, EldirBuildRules.BuildUpMs);
                Add(NabelObjectiveKind.EldirTower, 480, 320, 0, EldirBuildRules.ArcAmmo, 0);
                Add(NabelObjectiveKind.EldirTower, 820, 430, 2, EldirBuildRules.HammerAmmo, 0);
                Add(NabelObjectiveKind.EldirTower, 1080, 290, 1, EldirBuildRules.RadialAmmo, 0);
                sim.Players[0].Position = RaidSimulation.EldirMap(600, 360);
                sim.Players[1].Position = RaidSimulation.EldirMap(1100, 460);
                sim.Players[2].Position = RaidSimulation.EldirMap(1180, 330);
                sim.Players[3].Position = RaidSimulation.EldirMap(250, 450);
            }
            else if (Array.IndexOf(args, "--anima-low") >= 0)
            { // v126 offline check of one Anima phase-1 low attack: it comes first in the shuffled order
                int lowSlot = int.Parse(Arg("--anima-low", "0")), lowOrder = lowSlot, lowShift = 3;

                for (int i = 0; i < 8; i++)
                {
                    if (i != lowSlot)
                    {
                        lowOrder |= i << lowShift;
                        lowShift += 3;
                    }
                }

                sim.AnimaLowOrder = lowOrder | 1 << 24;
                sim.AnimaLowIndex = 0;
                sim.Players[0].Position = new ProjectDawn.Combat.RaidVector(-2.5f, -.6f);
            }
            else if (Array.IndexOf(args, "--anima-high") >= 0)
            { // v133c offline check of one high attack (1 Attack_8 split, 2 Attack_12 path): it is due at once
                int highSlot = int.Parse(Arg("--anima-high", "2"));
                sim.AnimaHighOrder = highSlot == 1 ? 0 : 1;
                sim.AnimaHighCount = 0;
                sim.AnimaHighReadyTick = 1;
                sim.AnimaMidReadyTick = sim.TickIndex + 100000;
                sim.Players[0].Position = new ProjectDawn.Combat.RaidVector(-2.5f, -.6f);

                for (int i = 1; i < sim.Players.Count; i++)
                {
                    sim.Players[i].Position = new ProjectDawn.Combat.RaidVector(-4.5f + 2.2f * i, 1.2f - .9f * i);
                }

                if (Array.IndexOf(args, "--anima-shield-preview") >= 0) // fixture only: every player already holds the attack_12 end shield
                {
                    foreach (var p in sim.Players)
                    {
                        sim.NabelObjectives.Add(new NabelObjective
                        {
                            Id = 900 + p.Id,
                            Kind = NabelObjectiveKind.AnimaPathShield,
                            OwnerId = p.Id,
                            Active = true,
                            State = 1,
                            StateStartTick = sim.TickIndex,
                            SpawnTick = sim.TickIndex,
                            Position = p.Position,
                            Anchor = p.Position,
                            Destination = p.Position,
                            RoomId = p.RoomId
                        });
                    }
                }
            }
            else if (Array.IndexOf(args, "--anima-mid") >= 0)
            { // v127 offline check of one mid attack (0 Attack_6, 1 Attack_9, 2 Attack_11): it is first in the order and due at once
                int midSlot = int.Parse(Arg("--anima-mid", "1"));
                sim.AnimaMidOrder = midSlot | ((midSlot + 1) % 3) << 2 | ((midSlot + 2) % 3) << 4 | 1 << 8;
                sim.AnimaMidIndex = 0;
                sim.AnimaMidReadyTick = 1;
                sim.AnimaHighReadyTick = sim.TickIndex + 100000;
                sim.Players[0].Position = new ProjectDawn.Combat.RaidVector(-2.5f, -.6f);

                for (int i = 1; i < sim.Players.Count; i++)
                {
                    sim.Players[i].Position = new ProjectDawn.Combat.RaidVector(
                        -4.5f + 2.2f * i,
                        1.2f - .9f * i); // --anima-four: a party of four
                }
            }
            else if (Array.IndexOf(args, "--anima-state") >= 0)
            { // v173 offline check of a body state: neutralize (the server's 3.5 s stagger) or groggy (a 1500-tick groggy window)
                sim.AnimaMidReadyTick = sim.AnimaHighReadyTick = sim.TickIndex + 100000;

                if (Arg("--anima-state", "neutralize") == "groggy")
                {
                    sim.NabelVulnerableUntilTick = sim.TickIndex + RaidSimulation.NabelGroggyTicks;
                }
                else
                {
                    sim.Boss.StaggerTime = 3.5f;
                }
            }
            else
            {
                sim.Boss.Hp = 0;
                sim.Tick(RaidSimulation.FixedStep, Array.Empty<PlayerCommand>());
            }

            anima2Force = int.Parse(Arg("--anima2", "-2"));
            sim.PracticeInvulnerable = true;
            LoadNabelArt();
            namedNabelReviewAt = Time.unscaledTime;
            encounterReviewAt = namedNabelReviewAt;
            return true;
        }

        void UpdateNamedNabelReview()
        {
            // Finish initial resource decoding before starting the review clock. Unity's
            // unscaledTime is the frame-start value and includes synchronous load stalls.
            if (namedNabelWarmup++ < 3)
            {
                namedNabelReviewAt = Time.unscaledTime;
                encounterReviewAt = namedNabelReviewAt;
                return;
            }

            float age = Time.unscaledTime - namedNabelReviewAt;
            int target = namedReviewTickBase + 1 + Mathf.FloorToInt(age * 60);

            while (sim.TickIndex < target)
            {
                PlayerCommand[] cmds = Array.Empty<PlayerCommand>();

                if (corridorReview)
                { // v97: Anima down -> banner -> back in her field room -> board -> Eldir's field room -> sweep -> gate -> confirm -> Eldir
                    var p0 = sim.Players[0];
                    p0.Mp = p0.MaxMp;
                    var mob = sim.NabelObjectives.Find(o => RaidSimulation.NabelMobFightable(o));
                    var c = new PlayerCommand { PlayerId = 0, Basic = mob != null };

                    if (!corridorTravelSent && sim.NabelCanTravel && sim.TickIndex > 330)
                    {
                        corridorTravelSent = true;
                        c.NabelTravel = RaidSimulation.NabelBossField(1);
                    }

                    if (mob != null && corridorTravelSent && sim.TickIndex > 330 + 300)
                    {
                        foreach (var o in sim.NabelObjectives)
                        {
                            if (RaidSimulation.NabelMobFightable(o))
                            {
                                o.Hp = 0;
                                o.Active = false;
                                o.State = 9;
                                o.StateStartTick = sim.TickIndex;
                            } // fixture only: the bot cannot finish the room, so it is emptied after 5 s to show the gate
                        }
                    }

                    if (mob != null)
                    {
                        if (sim.TickIndex % 240 == 120)
                        {
                            c.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
                        }

                        // stand to the left of the pack and keep facing it (v96 recordings: the bot stopped facing away and its swings missed)
                        var to = (Vector2)mob.Position + new Vector2(-.9f, 0) - (Vector2)p0.Position;

                        // an attack locks movement: walk / turn first, swing only in place and facing the pack
                        if (to.magnitude > .3f)
                        {
                            c.Move = to.normalized;
                            c.Basic = false;
                            c.Skills = 0;
                        }
                        else if (p0.Facing < 0)
                        {
                            c.Move = new Vector2(1, 0);
                            c.Basic = false;
                            c.Skills = 0;
                        }
                    }
                    else
                    {
                        NabelGateAutoCommand(ref c, 1.5f, ref corridorGateSince);
                    }

                    cmds = new[] { c };
                }

                if (nabelClearQteReview)
                {
                    cmds = new[] { NabelClearQaCommand() };
                    sim.NabelReviewForceNormal = nabelReviewNormal;
                    sim.PracticeInvulnerable = !((sim.NabelModeStage == 2 && sim.NabelClearBranchTick >= 0)
                        || sim.Zones.Exists(z => z.Tag != null && z.Tag.EndsWith("DomeWhite") && z.Age > z.Telegraph - .5f));
                } // the parry needs the hit
                if (mobCellReview)
                {
                    cmds = new[] { new PlayerCommand
                    {
                        PlayerId = 0,
                        Basic = sim.TickIndex % 150 < 12
                    } }; // v130: a basic swing now and then, so struck mobs show their damage clip
                }

                if (nabelCycleFast)
                {
                    sim.NabelCycleTimeScale = .2f; // review: 5/10/20 s milestones
                }

                if (nabelMain0Review)
                {
                    sim.NabelReviewForceMain = 0;
                    sim.NabelCycleTimeScale = .02f;
                    cmds = new[] { NabelM0QaCommand() };
                    sim.PracticeInvulnerable = true;
                } // v91: straight to Fire_Main_0 with the review bot
                if (nabelMain2Review)
                {
                    sim.NabelReviewForceMain = 2;
                    sim.NabelCycleTimeScale = .02f;
                    cmds = new[] { NabelM2QaCommand() };
                    sim.PracticeInvulnerable = true;
                } // v90: straight to Fire_Main_2 with the review bot
                if (nabelBanishReview)
                {
                    sim.NabelReviewForceNormal = 3;
                    cmds = new[] { NabelBanQaCommand() };
                    sim.PracticeInvulnerable = !NabelBanQaVulnerable();
                } // v94: unguarded white attack -> banish room
                if (nabelClearSphereReview)
                { // v95: spheres -> guard two of four -> shield -> clear (parry + QTE) -> clearend
                    sim.NabelCycleTimeScale = .2f;

                    if (sim.NabelModeStage == 0 && sim.NabelModeStartTick > 0)
                    {
                        sim.NabelModeStage = 1; // review only: no middle pattern
                    }

                    cmds = new[] { NabelSphereQaCommand() };
                    sim.PracticeInvulnerable = !(NabelSphereQaVulnerable() || (sim.NabelModeStage == 2 && sim.NabelClearBranchTick >= 0));
                }

                if (nabelCycleFast && sim.NabelModeStage == 3 && sim.TickIndex % 30 == 0)
                {
                    sim.Boss.Hp -= RaidHp.Round((double)sim.Boss.MaxHp * RaidSimulation.NabelMainBarrier / 12d); // review: the party breaks the barrier in ~6 s
                }

                if (eldirNumbersReview)
                {
                    EldirReviewHigh();
                }

                Anima2ReviewForce();
                sim.Tick(RaidSimulation.FixedStep, cmds);
            }

            foreach (var p in sim.Players)
            {
                displayPositions[p.Id] = p.Position;
                displayHeights[p.Id] = p.JumpHeight;
            }

            encounterReviewTime = age;
            nabelBoardOpen = corridorReview && age > 4.3f && age < 5.45f; // the board (grid) just before the travel at 5.5 s
            if (age < reviewSeconds - .2f && Time.unscaledTime >= encounterNextCapture && !encounterCaptureBusy)
            {
                encounterNextCapture = Time.unscaledTime + 1f / 12;
                StartCoroutine(CaptureEncounterFrame());
            }

            float[] times = { 1f, 3.5f, 4.6f, 7.2f, 9.7f, 11f };

            if (namedNabelCapture < times.Length && age >= times[namedNabelCapture])
            {
                Capture("named-" + namedNabelCapture + ".png");
                namedNabelCapture++;
            }

            if (corridorReview && age >= reviewSeconds && !encounterCaptureBusy)
            {
                Application.Quit(0);
                return;
            }

            if (age >= reviewSeconds && !encounterCaptureBusy)
            {
                Directory.CreateDirectory(smokeDirectory);
                File.WriteAllText(Path.Combine(smokeDirectory, "frames.json"), JsonUtility.ToJson(encounterFrames, true));
                File.WriteAllText(
                    Path.Combine(smokeDirectory, "review.json"),
                    "{\"offlineVisualFixture\":true,\"stage\":" + sim.NabelStage + ",\"phase\":" + sim.NabelBossPhase + ",\"hp\":" + sim.Boss.Hp.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"errors\":" + errors + ",\"captures\":" + namedNabelCapture + "}");
                Application.Quit(errors == 0
                    && (eldirNumbersReview ? sim.NabelMechanicKind == 10 : sim.NabelBossPhase == 2)
                    && namedNabelCapture == times.Length
                    && encounterFrames.frames.Count >= 24
                    ? 0
                    : 1);
            }
        }
    }
}
