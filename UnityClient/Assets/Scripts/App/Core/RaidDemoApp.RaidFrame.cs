using ProjectDawn.View;
using System;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.App;
using ProjectDawn.Combat;
using UnityEngine;

namespace DnfRaidDemo
{
    // Phase 4b: the per-frame raid code moved verbatim out of Update / DrawAppGui. RaidState (ProjectDawn.App) decides what runs each frame in the
    // raid and calls these in this order; the modes without a flow state (offline, direct dawn, QA) call RaidFrame / DrawRaidLayers directly.
    // The bodies (input latches, fixed ticks, presentation, drawing) stay here until the job / boss presenters take them (phases 4.5 - 5).
    public sealed partial class RaidDemoApp
    {
        // What UpdateFlow tells Update: Return = a non-raid screen ran (finish with the Muse warm-up), RaidDone = RaidState already ran the raid frame.
        enum FlowFrame
        {
            Return, RaidDone
        }

        ErgonLocalMotion p3LocalMotion;
        readonly Dictionary<int, ErgonBodyPivot> p3BodyPivots = new Dictionary<int, ErgonBodyPivot>(4);
        Vector2 p3DodgeTap;

        // The whole raid frame in its old order: HUD + window keys, input latches / fixed ticks / presentation, sounds and verification.
        void RaidFrame()
        {
            RaidFrameKeys();
            RaidFrameSim();
            RaidFrameEnd();
        }

        // HUD display and the window / help / box keys (was Update, after the flow part).
        internal void RaidFrameKeys()
        {
            if (dawnHud != null)
            {
                dawnHud.Display(
                    sim != null && sim.Players.Count > net.LocalPlayerId ? sim.Players[net.LocalPlayerId] : null,
                    !RaidRewardsVisible && inGame && net != null && net.IsDawn && sim != null && !sim.CinematicActive);
                dawnHud.DisplayBoss(
                    sim?.Boss,
                    !RaidRewardsVisible
                        && inGame
                        && net != null
                        && net.IsDawn
                        && sim != null
                        && !sim.CinematicActive
                        && !HideAnimaTransitionBossHud);
            }

            // 2026-12-06 follow-up 5: the self-made F1 help panel (DrawHelp) is gone -- the original PC client has no such window; showHelp stays false
            if (!ChatBlocksInput && !CommandsBlockGameplay && Input.GetKeyDown(KeyCode.F2))
            {
                showBoxes = !showBoxes;
            }

            if (!ChatBlocksInput && !CommandsBlockGameplay && !pauseMenu && !showHelp && Input.GetKeyDown(KeyCode.K))
            {
                skillWindow = !skillWindow;
                inventoryWindow = false;
            }

            if (!ChatBlocksInput && !CommandsBlockGameplay && !pauseMenu && !showHelp && Input.GetKeyDown(KeyCode.I))
            {
                ToggleOriginalInventory(false);
            }

            if (!ChatBlocksInput && !CommandsBlockGameplay && !pauseMenu && !showHelp && Input.GetKeyDown(KeyCode.M))
            {
                ToggleOriginalInfo();
            }

            if (!TrainingLeaveKey() && Input.GetKeyDown(KeyCode.F12)) // 수련의 방: F12 = 마을로
            {
                Capture("manual-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
            }
        }

        // Net poll, input latches, fixed-step simulation ticks and the presentation of the new state (was the "inGame && sim != null" block of Update).
        internal void RaidFrameSim()
        {
            if (inGame && sim != null)
            {
                net.Poll(sim);
                UpdateHitSync(); // 2026-12-01 hit-sync diagnostic, off unless F2 / --trace-hit-sync (RaidDemoApp.HitSync.cs)
                NabelView.UpdateNabelPreload(); // v110: Nabel atlases are read ahead, one per frame
                PumpNabelPhase2Hd(); // 2026-12-07: phase-2 transition picture at source size (RaidDemoApp.NabelCinematicHd.cs)
                ErgonReadAhead();
                ErgonHdLookAhead(); // 2026-12-12 transition: stream the source-size phase-change pages ahead of use (Bosses/Ergon/RaidDemoApp.ErgonHdLookAhead.cs)
                PumpHdClips(); // 2026-12-12 transition (Effects/RaidDemoApp.HdClipPages.cs)
                SyncLooks();

                if (net.Role == NetworkRole.Host && net.Connected && sim.Mode == EncounterMode.Ready)
                {
                    sim.Start();
                }

                if (!trialPaused && !ChatBlocksInput
                    && !CommandsBlockGameplay
                    && !sim.CinematicActive
                    && !AnimaPhaseAwaiting
                    && !pauseMenu
                    && !showHelp
                    && !AnyWindow)
                {
                    runInput.SampleKeys(Input.GetKey(KeyCode.LeftArrow), Input.GetKey(KeyCode.RightArrow),
                        Input.GetKeyDown(KeyCode.LeftArrow), Input.GetKeyDown(KeyCode.RightArrow), Time.unscaledTime);
                    ReadSlotKeys();
                    reviveKey.Press(Input.GetKeyDown(KeyCode.F5)
                        || UhReviveWanted && Input.GetKeyDown(KeyCode.X)
                        || ReviveQaPressFrame()); // 2026-11-20 latch survives frames without a tick (RaidOneShotLatch); phase 4.9: X while the original coin window shows
                    if (!(sim.IsNabel && RaidBuffModifierHeld))
                    {
                        potionPressed |= Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
                    }

                    LatchRaidBuffKeys();
                    LatchBakalBuffKeys(); // 2026-11-20 backtick + 1..5 raid buffs (RaidDemoApp.RaidBuff.cs)
                    LatchSquadModeKey(); // 2026-12-02 L = squad mode switch (RaidDemoApp.SquadMode.cs)
                    LatchTrainingKeys(); // 2026-12-08 수련의 방 BackSpace = 쿨타임 초기화
                    LatchEquipmentCommandKey(); // 2026-11-20 [장비 옵션 조작키] B, rebindable 2026-12-11 (RaidDemoApp.SetEffects.cs)
                    if (sim.IsNabel)
                    {
                        nabelGuardPressed |= Input.GetKeyDown(KeyCode.Tab);
                    }
                    else
                    {
                        if (Input.GetKeyDown(KeyCode.Tab))
                        {
                            dash = true;
                            if (sim.ErgonPhase3) p3DodgeTap = ReadRaidArrows();
                        }
                    }

                    if (sim.IsNabel)
                    {
                        LatchNabelQteKeys(); // 2026-11-21: always latched in Nabel, the server decides (RaidDemoApp.ClearQteKeysQa.cs)
                    }

                    jump |= Input.GetKeyDown(KeyCode.C)
                        && !CommandKeyConsumed(KeyCode.C); // 2026-12-01: a C that completes a (JUMP) command (↓ & C 백스텝, ← ↓ → C 질풍각) does not also jump
                }
                else
                {
                    runInput.Reset();
                    ClearMuseMusicKeys();

                    if (AnimaPhaseAwaiting)
                    {
                        ResetSkillCommandInput();
                        pressedSkills = 0;
                        dash = jump = false;
                        reviveKey.Cancel();
                        nabelMountKey.Cancel();
                        potionPressed = nabelGuardPressed = false;
                        nabelSpecialPressed = nabelTimingPressed = false;
                    }
                }

                bool running = net.Role == NetworkRole.Offline ? !trialPaused && !pauseMenu && !showHelp && !AnyWindow : net.Connected;

                if (running)
                {
                    accumulator += ergonFilm ? 1f / 120f : skillGallery && galleryFixedStep ? 1f / galleryFps : Mathf.Min(Time.unscaledDeltaTime, .12f);

                    while (accumulator >= RaidSimulation.FixedStep)
                    {
                        accumulator -= RaidSimulation.FixedStep;
                        PlayerCommand command = ReadCommand();
                        roomTravelIntent = command.Move;

                        if (net.Role == NetworkRole.Client)
                        {
                            net.SendInput(command);
                        }
                        else
                        {
                            var commands = new List<PlayerCommand> { command };

                            if (net.Role == NetworkRole.Host)
                            {
                                commands.Add(net.ConsumeRemoteInput());
                            }

                            sim.Tick(RaidSimulation.FixedStep, commands);

                            // Stop the offline profile at its exact input boundary even if
                            // a slow render frame has enough accumulated time for two ticks.
                            if (trialFrames != null && net.Role == NetworkRole.Offline && trialExStart >= 0 &&
                                sim.TickIndex - trialExStart >= trialInputs.Length) break;

                            if (net.Role == NetworkRole.Host)
                            {
                                net.SendSnapshot(sim);
                            }
                        }
                    }
                }

                // v108 render interpolation: the simulation steps 60 times a second; above 60 fps every frame between two
                // steps shows the actors (and the camera that follows the local one) part-way between the last two steps.
                bool tickChanged = lastPresentationTick != sim.TickIndex;

                if (tickChanged)
                {
                    lastPresentationTick = sim.TickIndex;
                    snapshotSeenAt = Time.unscaledTime;
                }

                float tickAlpha = Mathf.Clamp01((Time.unscaledTime - snapshotSeenAt) / RaidSimulation.FixedStep);
                if (displayPositions.Count == 0)
                {
                    p3LocalMotion = default;
                    p3BodyPivots.Clear();
                    tickFromPos.Clear();
                    tickToPos.Clear();
                    tickFromHeight.Clear();
                    tickToHeight.Clear();
                }
                float localAlpha = p3LocalMotion.Blend(sim.TickIndex, Time.unscaledDeltaTime);

                foreach (PlayerState player in sim.Players)
                {
                    maximumJumpHeight = Mathf.Max(maximumJumpHeight, player.JumpHeight);
                    Vector2 last;

                    if (priorPositions.TryGetValue(player.Id, out last) && (last - player.Position).sqrMagnitude > .00001f)
                    {
                        walkingUntil[player.Id] = WalkClock + .12f;
                    }

                    priorPositions[player.Id] = player.Position;
                    Vector2 previousDisplay;

                    if (net.Role == NetworkRole.Client
                        && !RaidSimulation.InputMovementLocked(player)
                        && !(net.IsDawn && player.Id == net.LocalPlayerId)
                        && displayPositions.TryGetValue(player.Id, out previousDisplay)
                        && (previousDisplay - player.Position).sqrMagnitude < 9)
                    {
                        float blend = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 28);
                        displayPositions[player.Id] = Vector2.Lerp(previousDisplay, player.Position, blend);
                        displayHeights[player.Id] = Mathf.Lerp(displayHeights[player.Id], player.JumpHeight, blend);
                    }
                    else if (tickInterpolation && net.IsDawn && TickInterpolate(player, tickChanged,
                        player.Id == net.LocalPlayerId ? localAlpha : tickAlpha))
                    {
                    }
                    else
                    {
                        displayPositions[player.Id] = player.Position;
                        displayHeights[player.Id] = player.JumpHeight;
                    }

                    foreach (AttackZone zone in sim.Zones)
                    {
                        if (!zone.FromPlayer && zone.GroundOnly && zone.Age >= zone.Telegraph && zone.Age < zone.Telegraph + zone.ActiveTime
                                                && Mathf.Max(
                                                    player.JumpHeight,
                                                    RaidSimulation.SkillElevation(player)) >= RaidSimulation.JumpDodgeHeight && player.Invulnerable <= 0
                                                && RaidSimulation.Intersects(zone, player.Position, RaidSimulation.PlayerHurtboxHalfSize))
                        {
                            recordedJumpAvoids.Add(zone.Id + ":" + player.Id);
                        }
                    }
                }

                PlayEvents();
                UpdateCombatHud();
            }
        }

        // Sounds, network verification / smoke, review updates and the Muse warm-up (the end of Update).
        internal void RaidFrameEnd()
        {
            UpdateSounds();

            if (net != null && net.IsDawn)
            {
                UpdateDawnVerification();
            }
            else if (smoke)
            {
                UpdateSmoke();
            }

            if (uiReview)
            {
                UpdateUiReview();
            }

            if (frenzyReview)
            {
                UpdateFrenzyReview();
            }

            if (thrustReview)
            {
                UpdateThrustReview();
            }

            UpdateMuseOriginalWarmup();
        }

        // The raid layers of DrawAppGui in their old order: background, DrawGame, windows, help, chat, revive, leave button, skill commands.
        // RaidState.OnGUI calls it (GuiResult.Complete); the modes without a flow state reach it from DrawAppGui.
        internal void DrawRaidLayers()
        {
            if (!inGame || net == null || !net.IsDawn)
            {
                if (FloorViewShowing)
                {
                    if (floorStripWanted)
                    {
                        WorldDraw.DrawTextureWithTexCoords(new Rect(0, 720, 1280, 80), vignette, new Rect(0, 0, 1, .1f));
                    }
                } // phase 4.5: the backdrop GameObjects are the picture under the first 720 rows; only the strip below them is IMGUI
                else
                {
                    if (arena != null)
                    {
                        WorldDraw.DrawTexture(new Rect(0, 0, 1280, 720), arena);
                    }

                    WorldDraw.DrawTexture(new Rect(0, 0, 1280, 800), vignette);
                }
            }

            bool backgroundEnabled = GUI.enabled;

            if (SkillWindowBlocksPointer)
            {
                GUI.enabled = false;
            }

            if (inGame && sim != null)
            {
                frameBarsPending = true;
                DrawGame();
                DrawFrameBars();
                frameBarsPending = false;
            }
            else
            {
                DrawMenu(); // 4.9 fix: UiSkillHud draws the bars first when the HUD composites inside DrawGame
            }

            GUI.enabled = backgroundEnabled;

            if (skillWindow)
            {
                DrawSkillWindow();
            }

            if (infoWindow)
            {
                DrawOriginalInfoWindow();
            }

            if (inventoryWindow)
            {
                if (flowMode)
                {
                    if (flowWardrobe)
                    {
                        DrawInventoryWindow();
                    }
                    else
                    {
                        DrawFlowInventory();
                    }
                }
                else
                {
                    DrawInventoryWindow();
                }
            }

            DrawChat();
            DrawRaidRevive();

            // phase 4.9: the self-made leave button is gone with the uGUI HUD; the raid is left through the original Esc menu entry 마을로가기 (GO_TO_TOWN)
            if (!UiHudReady
                && flowMode
                && AtRaid
                && !flowBusy
                && net.Dawn.Client.Start != null
                && GUI.Button(new Rect(1090, 345, 165, 30), net.Dawn.Client.IsHost ? "파티 마을 귀환" : "레이드 나가기"))
            {
                net.Dawn.SendFlow(new Google.Protobuf.Protocol.C_RaidLeave { Encounter = net.Dawn.Client.Start.Encounter });
            }

            DrawSkillCommands();
        }
    }
}
