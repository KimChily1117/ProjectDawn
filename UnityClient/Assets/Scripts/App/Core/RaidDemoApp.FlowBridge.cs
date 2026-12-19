using ProjectDawn.View;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.App;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // Client skeleton phase 3 / 4: the narrow internal surface the flow states / FlowManager (ProjectDawn.App) use to reach the
    // legacy screen code that has not moved yet (drawing bodies, the raid frame bodies in RaidDemoApp.RaidFrame.cs; they leave with phases 4.5 - 5).
    // Nothing here decides a transition.
    public sealed partial class RaidDemoApp
    {
        ProjectDawn.App.FlowManager flow
        {
            get
            {
                return Context != null ? Context.Flow : null;
            }
        }

        // Where the flow is (the old string stage "flowStage" is gone). The helpers keep the old stage groupings exactly: "Login" also
        // covered Boot and the sign-up form (not while waiting), "Connecting" / "Registering" / "Creating" were the waiting parts of
        // Login (or Disconnected) / Register / CharacterCreate, "Characters" the list and the creation screens, "Loading" the loading screen.
        bool FlowIs(FlowStateId id)
        {
            var f = flow;
            return f != null && f.Is(id);
        }

        bool AtTown
        {
            get
            {
                return FlowIs(FlowStateId.Town);
            }
        }

        bool AtRaid
        {
            get
            {
                return FlowIs(FlowStateId.Raid);
            }
        }

        bool AtMatching
        {
            get
            {
                return FlowIs(FlowStateId.Matching);
            }
        }

        bool AtDisconnected
        {
            get
            {
                return FlowIs(FlowStateId.Disconnected);
            }
        }

        bool AtLoading
        {
            get
            {
                var f = flow;
                return f != null && f.Current == null;
            }
        }

        bool AtLoginScreen
        {
            get
            {
                var f = flow;
                return f == null || ((f.Is(FlowStateId.Boot) || f.Is(FlowStateId.Login) || f.Is(FlowStateId.Register)) && !f.Busy);
            }
        }

        bool AtConnecting
        {
            get
            {
                var f = flow;
                return f != null && f.Busy && (f.Is(FlowStateId.Login) || f.Is(FlowStateId.Disconnected));
            }
        }

        bool AtRegistering
        {
            get
            {
                var f = flow;
                return f != null && f.Busy && f.Is(FlowStateId.Register);
            }
        }

        bool AtCreating
        {
            get
            {
                var f = flow;
                return f != null && f.Busy && f.Is(FlowStateId.CharacterCreate);
            }
        }

        bool AtCharacters
        {
            get
            {
                var f = flow;
                return f != null && (f.Is(FlowStateId.CharacterSelect) || (f.Is(FlowStateId.CharacterCreate) && !f.Busy));
            }
        }

        // Logs and flow-audit only ("Login", "Connecting", "Characters", "Loading", "Town", ...).
        string FlowStageName
        {
            get
            {
                var f = flow;
                return f != null ? f.StageName : "Login";
            }
        }

        internal bool FlowMatchingCountdownActive
        {
            get
            {
                return MatchingCountdownActive;
            }
        }

        internal void FlowReplayPacket(IMessage message)
        {
            FlowPacket(message);
        }

        internal bool FlowBusy
        {
            get
            {
                return flowBusy;
            }
            set
            {
                flowBusy = value;
            }
        }

        internal string FlowTarget
        {
            set
            {
                flowTarget = value;
            }
        }

        internal float FlowProgress
        {
            set
            {
                flowProgress = value;
            }
        }

        internal float FlowFade
        {
            set
            {
                flowFade = value;
            }
        }

        internal void FlowCapture(string name)
        {
            Capture(name);
        }

        internal void FlowWorldViewExit()
        {
            DisposeFloorView();
        } // phase 4.5: the raid's GameObject world ends with the raid state
          // The old FlowState(value) minus the assignment of the string stage: farm shop closed, timestamp, flow-audit line.
        internal void FlowSetStage(string name)
        {
            if (name != "Town")
            {
                farmShopOpen = false;
            }

            flowAt = Time.realtimeSinceStartup;
            FlowRecord(name);
        }

        // First part of the old FlowTransition after the record: what a leaving screen drops.
        internal void FlowTransitionCleanup()
        {
            SaveAtlasUsage();
            if (ergonSegment != ErgonAtlasPlan.Segment.Outside) ChangeErgonSegment(ErgonAtlasPlan.Segment.Outside, -1);
            inGame = false;
            UpdateBakalMusic();
            ResetHitFeedback();

            if (dawnHud != null)
            {
                Destroy(dawnHud.gameObject);
                dawnHud = null;
            }

            if (flowParty != null)
            {
                Destroy(flowParty);
            }
        }

        // Town destination (old FlowTransition, state == "Town").
        internal void FlowTownPrepare()
        {
            ApplyOriginalTownArt();
            BindFarmMerchant();
            dawnHud = new GameObject("Project Dawn original town HUD").AddComponent<DawnHudView>();
            dawnHud.Initialize(
                () => ToggleOriginalInventory(false),
                () =>
            {
                skillWindow = !skillWindow;
                inventoryWindow = false;
            },
                null,
                null);
        }

        // Raid loading destination (old FlowTransition, scene == "Demo" && state == "RaidLoading"): the sequence lives in RaidLoadingState.Prepare,
        // these are the legacy pieces it calls (atlas pool, Muse warm-up, Anima music), unchanged.
        // v162: what this raid draws is decoded on worker threads before C_SceneReady (the party waits for it), the rest during the raid.
        // 2026-11-21: only the critical part is waited for (RaidDemoApp.AtlasPool.cs), the wait ends by RaidLoadingDeadline (20 s after
        //  S_SceneMove, server limit 30 s), and it runs before the Muse warm-up so that one takes decoded atlases instead of decoding each.
        internal float FlowRaidLoadingDeadline()
        {
            return RaidLoadingDeadline(18f);
        }

        internal IEnumerator FlowPreloadRaidAtlases(float deadline)
        {
            return PreloadRaidAtlases("raid" + FlowTownContentId, deadline);
        }

        internal IEnumerator FlowMuseWarm()
        {
            return WarmMuseOriginalBeforeAdmission();
        }

        internal int FlowMuseWarmLeft
        {
            get
            {
                return museWarmQueue.Count;
            }
        }

        internal bool FlowRaidIsNabel
        {
            get
            {
                return FlowTownContentId == ProjectDawn.Combat.RaidCatalog.Nabel;
            }
        }

        // moved from FlowMatch: the two Anima tracks are decompressed on load (import setting), a blocking call -- on this screen now
        internal void FlowPreloadAnimaMusic()
        {
            PreloadAnimaMusic();
        }

        // Ready action of a raid S_SceneMove: blocking asset/decode work before the all-ready server barrier (otherwise the shared countdown can pass its first digit while loading).
        // 2026-12-06 no-loading entry: the three parts are timed separately (440-480 ms together in every measured entry; which part costs
        //  what is a Phase B number, Docs/architecture/no-loading-entry-20261206.md).
        internal void FlowRaidReadyPrepare()
        {
            // 2026-12-07 polish: the result music (bakal_result, decompress-on-load) is now read in the background (import setting loadInBackground,
            //  and asked for from town: UpdateAtlasPrewarm) -- timed on its own so the next measurement shows what is left of clearCinematic.
            var w = System.Diagnostics.Stopwatch.StartNew();
            PreloadRewardMusic();
            double m = w.Elapsed.TotalMilliseconds;
            PrepareClearCinematic();
            double a = w.Elapsed.TotalMilliseconds;
            PreloadCutscenes();
            double b = w.Elapsed.TotalMilliseconds;
            PrepareDawnHud();
            double c = w.Elapsed.TotalMilliseconds;
            Debug.Log(FormattableString.Invariant($"[SEAMLESS_ENTRY] readyParts rewardMusicMs={m:F0} clearCinematicMs={a - m:F0} cutscenesMs={b - a:F0} hudMs={c - b:F0} seamless={SeamlessEntry}"));
        }
        // ---- 2026-12-06 no-loading entry (user: "진입할 때 로딩이 없는 해결방식도 가져가면 좋겠어"), switch SeamlessEntry ----
        //  2026-12-07 (user decision after the Phase B measurement: "polish it and turn it ON by default"): ON by default;
        //  --no-seamless-entry or PROJECT_DAWN_SEAMLESS_ENTRY=0 turns it off (the old loading screen). On: a raid / town transfer skips the DawnLoading scene and its 1.2 s minimum, waits only for the entry set (looks, the
        //  first-frame art and the party skill cache) for up to SeamlessEntryWaitSeconds, keeps the screen black (no loading art, no cards) and fades in
        //  as soon as the raid started (S_RaidStart) / the town answered (S_EnterGame); a member slower than SeamlessRevealSeconds makes the
        //  party loading cards appear. The rest of the raid's art streams in the camp (both raids open in a non-combat camp).
        internal static readonly bool SeamlessEntry = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-seamless-entry") < 0
            && Environment.GetEnvironmentVariable("PROJECT_DAWN_SEAMLESS_ENTRY") != "0"; // --seamless-entry is still accepted (no effect)
        internal const float SeamlessEntryWaitSeconds = 8f, SeamlessRevealSeconds = 1.5f;

        internal bool FlowSeamlessEntry
        {
            get
            {
                return SeamlessEntry && flowMode;
            }
        }

        internal float FlowSeamlessDeadline()
        {
            return RaidLoadingDeadline(SeamlessEntryWaitSeconds);
        }

        internal IEnumerator FlowPreloadRaidEntry(float deadline)
        {
            return PreloadRaidAtlases("raid" + FlowTownContentId, deadline, true);
        }

        internal bool FlowHasMe
        {
            get
            {
                return flowMe != null;
            }
        }

        // 2026-12-07 polish round 2: main-thread atlas work paused while the seamless fade-out runs (RaidDemoApp.AtlasPool.cs atlasFadePause)
        internal bool FlowFadePause
        {
            get
            {
                return atlasFadePause;
            }
            set
            {
                atlasFadePause = value;
            }
        }

        // the black hold ended without an arrival: the RaidLoading screen shows the party loading cards (RaidLoadingState.OnGUI, SyncUiFlow)
        internal bool FlowSeamlessCards
        {
            get; set;
        }

        internal void FlowSendSceneReady(S_SceneMove move)
        {
            net.Dawn.SendFlow(new C_SceneReady
            {
                TargetRoomId = move.TargetRoomId,
                TransferId = move.TransferId,
                TargetRoomType = move.TargetRoomType,
                SceneType = move.SceneType
            });
            FlowRecord("SceneReady " + move.TargetRoomType + " transfer=" + move.TransferId);
        }

        // S_RaidStart, first part (before the snapshot is decoded): the round counter and the per-round flags.
        internal int FlowRaidStartBegin(S_RaidStart start)
        {
            if (clearVideo == null)
            {
                PrepareClearCinematic();
            }

            raidEntryStage = -1;
            flowRound++;
            FlowRecord("EncounterStart round=" + flowRound + " encounter=" + start.Encounter);
            flowReviveAt = 0;
            flowReturned = flowReturnSent = flowAuditWritten = flowTownWalkReturned = false;
            flowCutSeen.Clear();
            return flowRound;
        }

        internal string FlowFirstRaidLook
        {
            set
            {
                flowFirstRaidLook = value;
            }
        }

        // S_RaidStart, last part: the raid view starts (just before the RaidStart event).
        internal void FlowRaidStartApply()
        {
            inGame = true;
            PreloadCutscenes();
            PrepareDawnHud();
            playedEvents.Clear();
            dawnFeedback.Clear();
            ResetHitFeedback();
            displayPositions.Clear();
            displayHeights.Clear();
            animations.Clear();
            accumulator = 0;
            dash = jump = false;
            reviveKey.Cancel();
            nabelMountKey.Cancel();
            pressedSkills = 0;
            dawnStartAt = -1;
            flowRaidAt = Time.realtimeSinceStartup;
        }

        internal void FlowRaidReadyLog(float milliseconds)
        {
            Debug.Log("[ATLAS_POOL] sceneReady readyMs=" + milliseconds.ToString(
                "F0",
                System.Globalization.CultureInfo.InvariantCulture) + " sinceSceneMoveS=" + (raidSceneMoveAt > 0
                ? (Time.realtimeSinceStartup - raidSceneMoveAt).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                : "-"));
        }

        // Row 16c: the reserved after-town action never came (FlowManager.PollAfterTownTimeout): a quit still quits, the others give up with a message.
        internal void FlowAfterTownTimeout(ProjectDawn.App.FlowManager.AfterTown action)
        {
            FlowRecord("EscAfterTownTimeout " + action);

            if (action == ProjectDawn.App.FlowManager.AfterTown.Quit)
            {
                EscQuit();
            }
            else
            {
                flowStatus = "레이드에서 나가지 못했습니다. 잠시 후 다시 시도하세요.";
            }
        }

        internal void FlowRaidLoadingEntered()
        {
            raidSceneMoveAt = -1;
        }

        internal void FlowPresentationCameraEnabled(bool on)
        {
            GetComponentInChildren<Camera>().enabled = on;
        }

        // Right after a destination scene was activated (old FlowTransition, before the music).
        internal void FlowSceneActivated(string scene)
        {
            flowCamera = Camera.allCameras.FirstOrDefault(c => c.transform.parent != transform);

            if (scene == "Demo")
            {
                GetComponentInChildren<Camera>().enabled = true;
            }

            // The original title's Enter shortcut is replaced by real account/character selection.
            if (scene == "DawnLogin")
            {
                foreach (var text in FindObjectsOfType<Text>())
                {
                    if (text.text.Contains("Enter") || text.text.Contains("ENTER") || text.text.Contains("Press Any"))
                    {
                        text.enabled = false;
                    }
                }
            }

            FlowTownCamera();
        }

        // ---- per-frame parts of the screens (called by the flow states; moved verbatim out of UpdateFlow) ----
        internal float FlowAge
        {
            get
            {
                return Time.realtimeSinceStartup - flowAt;
            }
        }

        internal bool FlowAutoGate
        {
            get
            {
                return flowAuto && !flowBusy && (!pauseMenu || UmqActive) && !EscQaHold();
            }
        } // UmqActive: --qa-ui-menus opens the Esc menu itself and must keep stepping // EscQaHold: --esc-qa (RaidDemoApp.QolQa.cs)
        internal void FlowRaidUpdate()
        {
            if (offlineMusePlayer)
            {
                flowAuto = false;
            }

            if (flowAuto && Time.realtimeSinceStartup - flowRaidAt > 2 && Time.realtimeSinceStartup - flowRaidAt < 2.1f)
            {
                Capture("raid.png");
            }

            if (flowAuto
                && !portfolioDemo
                && !(flowReentryAuto && flowRound == 1)
                && !flowReturnSent
                && Time.realtimeSinceStartup - flowRaidAt > flowReturnAfter
                && net.Dawn.Client.IsHost)
            {
                flowReturnSent = true;
                net.Dawn.SendFlow(new C_RaidLeave { Encounter = net.Dawn.Client.Start.Encounter });
                FlowRecord("PartyReturnRequested");
            }
        }

        internal void FlowTownUpdate()
        {
            if (!farmShopOpen
                && !flowBusy
                && !TownArrivalActive
                && !pauseMenu
                && !townDestinationOpen
                && AtTown
                && !ChatBlocksInput
                && !CommandsBlockGameplay)
            {
                if (Input.GetKeyDown(KeyCode.I))
                {
                    ToggleOriginalInventory(false);
                }

                if (Input.GetKeyDown(KeyCode.U))
                {
                    ToggleOriginalInventory(true);
                }

                if (Input.GetKeyDown(KeyCode.M))
                {
                    ToggleOriginalInfo(); // 2026-11-20 original character info (RaidDemoApp.OriginalInfo.cs)
                }

                if (Input.GetKeyDown(KeyCode.K))
                {
                    skillWindow = !skillWindow;
                    inventoryWindow = false;
                }

                if (!inventoryWindow && !skillWindow && !channelOpen && flowMe != null && Time.unscaledTime >= flowNextMove)
                {
                    var delta = new Vector2(
                        (Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                        (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0));

                    if (flowAuto
                        && !flowPublic
                        && (flowTownWalkRoundTrip && flowReturned && !flowTownWalkReturned)
                        && Time.realtimeSinceStartup - flowAt > 4)
                    {
                        delta = Mathf.Abs(flowMe.PosInfo.PosY - TownTravelRules.PrivateExitY) > .1f
                            ? new Vector2(0, Mathf.Sign(TownTravelRules.PrivateExitY - flowMe.PosInfo.PosY))
                            : Vector2.right;
                    }

                    if (flowTownWalkRoundTrip
                        && flowReturned
                        && flowPublic
                        && !flowTownWalkReturned
                        && Time.realtimeSinceStartup - flowAt > 1)
                    {
                        delta = Mathf.Abs(flowMe.PosInfo.PosY - TownTravelRules.ExitY) > .1f
                            ? new Vector2(0, Mathf.Sign(TownTravelRules.ExitY - flowMe.PosInfo.PosY))
                            : Vector2.left;
                    }

                    if (flowAuto
                        && !flowPublic
                        && !flowReturned
                        && warpPortalAutoWalk) // 2026-12-05 auto flow walks into the right-door portal (RaidDemoApp.WarpPortal.cs)
                    {
                        delta = Mathf.Abs(flowMe.PosInfo.PosY - TownTravelRules.PrivateExitY) > .1f
                            ? new Vector2(0, Mathf.Sign(TownTravelRules.PrivateExitY - flowMe.PosInfo.PosY))
                            : Vector2.right;
                    }

                    delta = WalkQaTownDelta(delta, flowMe.PosInfo.PosX); // 2026-11-20 --walk-qa (RaidDemoApp.SetEffects.cs)
                    if (flowAuto)
                    {
                        delta = ErgonRouteTownDelta(delta); // 2026-12-11 --qa-ergon-route (RaidDemoApp.ErgonRouteQa.cs)
                        delta = TownSoundQaDelta(delta); // 2026-12-12 --qa-town-sound (RaidDemoApp.TownSoundQa.cs)
                        if (TrainingStreamQa && !flowReturned && flowPublic && flowHendon) delta = TrainingStreamWalk();
                        delta = SeriaGateQaDelta(delta); // 2026-12-12 --qa-seria-gate (RaidDemoApp.SeriaGate.cs)
                    }

                    if (delta.sqrMagnitude > 1)
                    {
                        delta.Normalize();
                    }

                    var p = flowMe.PosInfo;
                    float stepFromX = p.PosX, stepFromY = p.PosY;

                    if (delta.sqrMagnitude > 0)
                    {
                        if (flowPublic && flowHendon)
                        {
                            HendonTown.Step(
                                p.PosX,
                                p.PosY,
                                p.PosX + delta.x * .18f * flowEquipmentStats.MoveSpeedScale,
                                p.PosY + delta.y * .12f * flowEquipmentStats.MoveSpeedScale,
                                out float stepX,
                                out float stepY);
                            p.PosX = stepX;
                            p.PosY = stepY;
                        } // 2026-12-08 the original Hendon Myre movable areas (HendonTown.cs)
                        else if (flowPublic && flowVillage)
                        {
                            VillageOfLightTown.Step(
                                p.PosX,
                                p.PosY,
                                p.PosX + delta.x * .18f * flowEquipmentStats.MoveSpeedScale,
                                p.PosY + delta.y * .12f * flowEquipmentStats.MoveSpeedScale,
                                out float stepX,
                                out float stepY);
                            p.PosX = stepX;
                            p.PosY = stepY;
                        } // 2026-12-11 the original 아름골 movable areas (VillageOfLightTown.cs)
                        else if (flowPublic)
                        {
                            p.PosX = Mathf.Clamp(
                                p.PosX + delta.x * .18f * flowEquipmentStats.MoveSpeedScale,
                                flowNabelDistrict ? TownTravelRules.NabelBoundaryX : 18,
                                flowNabelDistrict ? TownTravelRules.PublicMaxX : 33);
                            p.PosY = Mathf.Clamp(p.PosY + delta.y * .12f * flowEquipmentStats.MoveSpeedScale, -1.5f, 0);
                        }
                        else
                        {
                            TownTravelRules.PrivateStep(
                                p.PosX,
                                p.PosY,
                                p.PosX + delta.x * .18f * flowEquipmentStats.MoveSpeedScale,
                                p.PosY + delta.y * .12f * flowEquipmentStats.MoveSpeedScale,
                                out float stepX,
                                out float stepY);
                            p.PosX = stepX;
                            p.PosY = stepY;
                        } // 2026-12-05 original Seria room movable area
                        p.State = Google.Protobuf.Protocol.PlayerState.Moving;

                        if (Mathf.Abs(delta.x) > .01f)
                        {
                            p.MoveDir = delta.x < 0 ? MoveDir.Left : MoveDir.Right;
                        }
                    }
                    else
                    {
                        p.State = Google.Protobuf.Protocol.PlayerState.Idle;
                    }

                    net.Dawn.SendFlow(new C_Move { PosInfo = p.Clone() });
                    flowNextMove = Time.unscaledTime + .05f;

                    if (Mathf.Abs(delta.x) > .5f && !flowHendon && !flowVillage)
                    {
                        FlowGate(!flowPublic);
                    }

                    // 2026-12-08 Hendon Myre: walking into an original door ([town movable area]) changes area; the Seria gate leads to the Seria room
                    if (flowPublic && flowHendon && delta.sqrMagnitude > 0
                        && HendonTown.DoorAt(p.PosX, p.PosY, out int hendonDoor) && !HendonTown.DoorAt(stepFromX, stepFromY, out _))
                    {
                        if (hendonDoor < 0)
                        {
                            FlowGate(false);
                        }
                        else
                        {
                            SelectTownDestination(HendonTown.AreaContentBase + hendonDoor);
                        }
                    }

                    // 2026-12-11 아름골: the same for its original doors (-1 = a Seria door -> the Seria room)
                    if (flowPublic && flowVillage && delta.sqrMagnitude > 0
                        && VillageOfLightTown.DoorAt(p.PosX, p.PosY, out int villageDoor) && !VillageOfLightTown.DoorAt(stepFromX, stepFromY, out _))
                    {
                        if (villageDoor < 0)
                        {
                            FlowGate(false);
                        }
                        else
                        {
                            SelectTownDestination(VillageOfLightTown.AreaContentBase + villageDoor);
                        }
                    }
                }
            }

            if (AtTown && (!flowPublic || flowHendon || flowVillage) && !flowBusy)
            {
                FlowTownCamera(); // 2026-12-05 the zoomed Seria room camera follows the local player
            }
        }

        internal void FlowAutoLogin()
        {
            if (FlowAge > 1)
            {
                FlowLogin();
            }
        }

        internal void FlowAutoCharacters()
        {
            float age = FlowAge;

            if (age > 1
                && VaultQaHold()
                && flowCharacters.Count > 0
                && flowCharacters.Count < 4
                && !flowCharacters.Any(c => c.Name == flowCharacter))
            {
                net.Dawn.SendFlow(new C_CreatePlayer { Name = flowCharacter, Job = (int)creationJob });
                flowAt = Time.realtimeSinceStartup + 10;
                return;
            } // 2026-12-06 vault QA: a second character on the same account (account vault check)
            if (age > 1)
            {
                if (flowCharacters.Count > 0)
                {
                    FlowEnter((VaultQaHold() ? flowCharacters.FirstOrDefault(c => c.Name == flowCharacter) : null)?.Name
                        ?? flowCharacters[0].Name);
                }
                else
                {
                    net.Dawn.SendFlow(new C_CreatePlayer { Name = flowCharacter, Job = (int)creationJob });
                    flowAt = Time.realtimeSinceStartup + 10;
                }
            }
        }

        // true = UpdateFlow returns at once (a collection validation step ran)
        internal bool FlowAutoTown()
        {
            float age = FlowAge;

            if (flowMe == null)
            {
                return false;
            }

            if (TrainingStreamQa && !flowReturned && flowPublic && flowHendon)
            {
                inventoryWindow = skillWindow = false;
                if (flowMe.PosInfo != null && Time.unscaledTime >= trainingWalkLogAt)
                {
                    trainingWalkLogAt = Time.unscaledTime + 2;
                    Debug.Log("[TRAIN_WALK] x=" + HendonTown.MapX(0, flowMe.PosInfo.PosX)
                        + " y=" + HendonTown.MapY(flowMe.PosInfo.PosY) + " popup=" + trainingAskOpen);
                }
                if (trainingAskOpen && !flowBusy && !TownArrivalActive && !flowAppearancePending) TrainingEnter();
                return true;
            }

            if (!flowReturned && RunCollectionValidationTown())
            {
                return true;
            }

            if (!flowReturned && flowEquipped && !flowPublic && VaultQaHold())
            {
                return true; // 2026-12-06 PROJECT_DAWN_QA_VAULT (RaidDemoApp.VaultMail.cs) stays in the town room
            }

            if (!flowReturned && flowEquipped && !flowPublic && GoldQaHold())
            {
                return true; // 2026-12-06 PROJECT_DAWN_QA_GOLD (RaidDemoApp.GoldTrade.cs): the shop steps run in Seria's room
            }

            if (!flowReturned && flowEquipped && flowPublic && !string.IsNullOrEmpty(QaGoldSteps) && QaGoldPublic)
            {
                return true; // ... the trade steps run in the public area (PROJECT_DAWN_QA_GOLD_PUBLIC=1)
            }

            if (!flowReturned && flowEquipped && !flowPublic && (UiWindowsQa() || UiMenusQa()))
            {
                return true; // 2026-12-06 --qa-ui-windows (RaidDemoApp.UiWindowsQa.cs), --qa-ui-menus (RaidDemoApp.UiInfo.cs)
            }

            if (flowTownWalkRoundTrip && flowReturned && !flowTownWalkReturned)
            {
                inventoryWindow = skillWindow = false;
            }
            else if (portfolioDemo && flowReturned)
            {
                PortfolioReturned();
            }
            else if (flowReturned && age > 3 && !flowAuditWritten)
            {
                FlowRecord("RoundTripComplete");
                WriteFlowAudit();
                Capture("returned-town.png");
                flowAuditWritten = true;
            }
            else if (flowReturned && age > 5 && flowAuditWritten)
            {
                if (flowReentryAuto && flowRound == 1)
                {
                    flowReturned = flowAuditWritten = flowReturnSent = false;
                    FlowRecord("ReentryRequested");
                    flowAt = Time.realtimeSinceStartup;
                }
                else
                {
                    QuitWithEvidence(errors == 0 ? 0 : 1);
                }
            }
            else if (!flowReturned && !flowEquipped && age > 2 && Array.IndexOf(Environment.GetCommandLineArgs(), "--keep-equipment") >= 0)
            {
                flowEquipped = true;
            } // 2026-12-02: auto-play on a real account must not change its equipment
            else if (!flowReturned && !flowEquipped && age > 2)
            {
                var item = flowItems.FirstOrDefault(i => i.TemplateId == RaidPcLoadout.DefaultWeapon(LocalJob)); /* round 2: the job's default PC weapon */
                if (item != null)
                {
                    net.Dawn.SendFlow(new C_EquipItem { ItemDbId = item.ItemDbId, Equipped = true });
                }

                flowEquipped = true;
                inventoryWindow = true;
                Capture("inventory.png");
            }
            else if (!flowReturned && !flowPublic && age > 4)
            {
                inventoryWindow = skillWindow = false;
                WarpPortalAutoStep(Time.realtimeSinceStartup);
            } // 2026-12-05 through the warp portal window
            else if (!flowReturned && ErgonRouteHold)
            {
            } // 2026-12-11 --qa-ergon-route: walking from 아름골 Wait1 to the 극 waiting area (RaidDemoApp.ErgonRouteQa.cs)
            else if (!flowReturned && TownSoundQaHold)
            {
                inventoryWindow = skillWindow = false; // the stroll needs the town movement (no window open)
            } // 2026-12-12 --qa-town-sound: strolling in Hendon Myre area 0 (RaidDemoApp.TownSoundQa.cs)
            else if (!flowReturned && flowPublic && (!FlowWantsNabel || flowNabelDistrict) && !portfolioDemo && !rmAutoCaptured)
            {
                if (RmAutoCapture())
                {
                    rmAutoCaptured = true;
                }
                else if (age > (RmQaOn ? 40 : 14))
                {
                    rmAutoCaptured = true;
                }
            } // 2026-12-06 the 공격대 생성 window
            else if (!flowReturned
                && flowPublic
                && (!FlowWantsNabel || flowNabelDistrict)
                && (portfolioDemo ? PortfolioAge > 60 + (portfolioSlot - 1) * 3 : age > 7))
            {
                if (DemoQa.Squad)
                {
                    FlowMatchSquad();
                }
                else
                {
                    FlowMatch();
                }
            }

            return false;
        }

        internal void FlowDrawLoading()
        {
            // 4.9 follow-up 5 (flow): the loading screen is the original dungeonloading.xui banner + notice-style lines + DungeonLoading.img card and
            //  gauge on the Window UI layer (RaidDemoApp.UiFlow.cs); the self-made strip, labels and bars are removed. This only stamps the frame.
            if (Event.current.type == EventType.Repaint)
            {
                ufLoadStamp = Time.frameCount;
            }

            // 2026-12-08 IMGUI 제거 A단계: 카드 얼굴은 OnGUI 밖에서 그린다 (RaidDemoApp.UiFlow.cs UfFacesLayerRendered)
        }

        internal void FlowDrawLogin()
        {
            var bg = DnfRaidDemo.RaidDemoApp.LoadContentTexture("DawnOriginal/FlowDependencies/c95d4737a68c56047936e6a7cd332dc0");

            if (bg)
            {
                WorldDraw.DrawTexture(new Rect(0, 0, 1280, 800), bg, ScaleMode.ScaleAndCrop);
            }

            OriginalChrome(new Rect(360, 220, 560, 410), "", false);
            Label(new Rect(400, 244, 480, 45), "PROJECT DAWN", 32, gold, true, TextAnchor.MiddleCenter);

            // 4.9 follow-up 5 (flow): flowStatus shows as the original notice style / the original 알림 box on the Window UI layer (RaidDemoApp.UiFlow.cs)
            if (Event.current.type == EventType.Repaint)
            {
                ufLoginStamp = Time.frameCount;
            }

            if (!UiFlowReady)
            {
                Label(
                    new Rect(400, 300, 480, 30),
                    flowStatus,
                    16,
                    Color.white,
                    false,
                    TextAnchor.MiddleCenter); // editor checks without the UI layers
            }

            if (flowMemberMode)
            {
                DrawMemberLogin();
            }
            else if (flowFriendMode)
            {
                DrawFriendLogin();
            }
            else
            {
                if (ufAlertOpen)
                {
                    GUI.enabled = false; // the 알림 box is modal
                }

                Label(new Rect(420, 352, 100, 30), "계정 ID", 18, Color.white);
                flowAccount = GUI.TextField(new Rect(530, 350, 330, 36), flowAccount, 64);
                Label(new Rect(420, 410, 100, 30), "서버", 18, Color.white);
                hostAddress = GUI.TextField(new Rect(530, 406, 230, 36), hostAddress, 64);
                portText = GUI.TextField(new Rect(770, 406, 90, 36), portText, 5);
                Label(new Rect(420, 452, 100, 28), "초대 키", 16, Color.white);
                flowInvite = GUI.PasswordField(new Rect(530, 450, 330, 30), flowInvite, '*', 256);
                GUI.enabled = !AtConnecting && !flowBusy && !ufAlertOpen;

                if (GUI.Button(new Rect(420, 485, 440, 48), "접속하기"))
                {
                    FlowLogin();
                }

                GUI.enabled = true;
                Label(new Rect(410, 555, 460, 42), "로컬: 계정 ID · 외부: tls:// 서버와 초대 키", 14, Color.gray, false, TextAnchor.MiddleCenter);
            }
        }

        // IMGUI 제거 A단계 (2026-12-08): 캐릭터 선택 / 생성 화면은 더 이상 OnGUI에서 그리지 않는다.
        //  uGUI(Hud / Window 레이어) + ActorPass 캐릭터로 Update / LateUpdate에서 그린다 (RaidDemoApp.UiCharacters.cs).
        internal void FlowDrawCharacters()
        {
        }

        // Town / matching window / raid loading screen: the old else branch of DrawFlow. DoneNoFade = the farm shop returned before the fade fill.
        internal GuiResult FlowDrawTown()
        {
            bool backgroundEnabled = GUI.enabled;

            if (SkillWindowBlocksPointer || farmShopOpen)
            {
                GUI.enabled = false;
            }

            // IMGUI 제거 B단계 (2026-12-08): 배경 / 출구 포털 / 사람 몸은 마을 카메라 렌더 직후, 이름과 세리아방 상인은 uGUI로
            //  (RaidDemoApp.UiTownWorld.cs). UI 레이어가 없는 에디터 검사에서만 예전 IMGUI 경로.
            bool townUi = UiLayers != null;

            if (townUi)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    twStamp = Time.frameCount;
                }
            }
            else
            {
                DrawNabelTownBackdrop();
                DrawTownWalkExit();
                DrawFlowPeople();
            }

            DrawTownDistrictSignposts();
            DrawSkillHud(new PlayerState { Id = 0, Hp = 100, MaxHp = 100, Mp = 100, MaxMp = 100 });

            // phase 4.9 (user 2026-12-06): the town top bar (title, status line) and the key-help line are removed. Area names show as the original
            //  town title, flowStatus as the original centre notice (RaidDemoApp.UiTown.cs); channel select opens from the Esc menu (채널선택),
            //  equipment through the HUD menu button / I key.
            if (UiLayers == null)
            {
                Label(new Rect(30, 43, 800, 22), flowStatus, 14, Color.white);
            } // editor checks without the UI layers
            if (AtTown && !flowBusy)
            {
                if (!flowPublic)
                {
                    if (!townUi)
                    {
                        DrawFarmMerchant();
                    }
                }
                else
                {
                    farmShopOpen = false;
                }
                // 2026-12-05: the self-made "레이드 출발지 선택" button is gone; the right-door portal opens the warp portal window (RaidDemoApp.WarpPortal.cs)
                // phase 4.9: "채널 선택" / "장비 / 가방" / "최근 보상" buttons and the right-top caption are removed (see above).
                // 2026-12-06: the public area's IMGUI "세리아방으로 돌아가기" button and party-size panel are replaced by the original 공격대 생성 window
                //  and nine-patch town buttons on the Window UI layer (RaidDemoApp.RaidModeSelect.cs).
            }

            GUI.enabled = backgroundEnabled;

            if (farmShopOpen && AtTown && !flowBusy && !flowPublic)
            {
                DrawFarmShop();
                return GuiResult.DoneNoFade;
            }

            if (infoWindow)
            {
                DrawOriginalInfoWindow();
            }

            if (inventoryWindow)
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

            if (skillWindow)
            {
                DrawSkillWindow();
            }

            DrawChannels();
            return GuiResult.Done;
        }
    }
}
