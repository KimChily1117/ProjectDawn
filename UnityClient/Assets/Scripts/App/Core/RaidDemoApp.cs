using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ProjectDawn.Network;

namespace DnfRaidDemo
{
    // Presentation and input adapter. All combat decisions live in RaidSimulation.
    public sealed partial class RaidDemoApp : MonoBehaviour
    {
        [Serializable]
        class Clip
        {
            public string name;
            public float fps;
            public int[] frames;
            public float[] durations;
        }

        [Serializable]
        class Art
        {
            public string id, resourcePrefix;
            public int canvasWidth, canvasHeight;
            public float footX, footY;
            public Clip[] clips;
        }

        [Serializable]
        class Manifest
        {
            public Art[] actors, effects;
        }

        [Serializable]
        class SmokeResult
        {
            public string mode, role, networkStatus;
            public bool connected, phaseTwoExercised;
            public int ticks, players, errors, frames, guiRepaints, width, height;
            public float bossHp, elapsed, maximumJumpHeight;
            public Vector2 player0, player1;
            public float player0Hp, player1Hp;
            public bool practiceInvulnerable, showcase;
            public int showcasePatterns, player0Actions, player1Actions, groundJumpAvoids;
        }
        readonly Dictionary<string, Art> art = new Dictionary<string, Art>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
        readonly Dictionary<int, Vector2> priorPositions = new Dictionary<int, Vector2>();
        readonly Dictionary<int, float> walkingUntil = new Dictionary<int, float>();
        readonly Dictionary<int, Vector2> displayPositions = new Dictionary<int, Vector2>();
        readonly Dictionary<int, float> displayHeights = new Dictionary<int, float>();
        readonly HashSet<string> recordedJumpAvoids = new HashSet<string>();
        readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();
        readonly HashSet<string> playedEvents = new HashSet<string>();

        sealed class ActorAnimation
        {
            public string Clip;
            public float Started, ActionTime;
        }
        readonly Dictionary<int, ActorAnimation> animations = new Dictionary<int, ActorAnimation>();
        RaidSimulation sim;
        // Phase 2: the network is owned by ProjectDawn.App.NetManager (netManager); `net` reads its current instance.
        ProjectDawn.App.NetManager netManager;
        ProjectDawn.App.DawnSceneManager sceneLoader; // phase 2: scene-loading mechanics (flow decisions stay in RaidDemoApp.Flow.cs)
        RaidNetwork net
        {
            get
            {
                return netManager == null ? null : netManager.Current;
            }
        }
        Texture2D arena, disc, ring, glow, vignette;
        Font font;
        AudioSource audioSource;
        bool inGame, showHelp, showBoxes, pauseMenu, practice;
        bool dash, jump;
        bool smoke, idleReview, showcase, smokePhase, smokeJump, capturedFirst, capturedSecond, capturedJump, smokeDone;
        int showcaseStage, lastPresentationTick = -1, bossFacing = -1;
        float snapshotSeenAt;

        public RaidSimulation Simulation
        {
            get
            {
                return sim;
            }
        }

        public string CaptureRole
        {
            get
            {
                return net == null ? "none" : net.Role.ToString();
            }
        }
        int errors, frameCount, guiRepaints;
        float accumulator, startedAt, smokeDuration = 16, finishAt;
        float maximumJumpHeight;
        string hostAddress = "127.0.0.1", portText = "28180", message = "";
        string smokeDirectory;
        Color gold = new Color(1f, .69f, .33f);
        Color cyan = new Color(.34f, .87f, 1f);
        Color ink = new Color(.035f, .045f, .065f, .94f);

        // 2026-12-04 skeleton phase 1: created by ProjectDawn.App.AppRoot in Boot.unity (was a RuntimeInitializeOnLoad Bootstrap).

        // Set by ProjectDawn.App.AppRoot before Awake; null in editor checks that add the component directly (fallback paths create their own objects).
        public ProjectDawn.App.AppContext Context;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            useGUILayout = false; // v108: no GUILayout call exists in the client, so the extra Layout pass of OnGUI (the whole draw code a second time) is dropped
            // v108 (user 2026-11-10: "인게임 프레임이 300이상 방어될수있도록 ... PC던파는 디게 부드러워"): no frame cap and no
            // vsync for a played game. Unattended QA clients (--flow-auto / --dawn-auto, four on one PC) keep 60;
            // "--fps N" forces a cap (0 = none).
            {
                string[] fpsArgs = Environment.GetCommandLineArgs();
                int cap = 0, fi = Array.IndexOf(fpsArgs, "--fps");

                if (fi >= 0 && fi + 1 < fpsArgs.Length)
                {
                    int.TryParse(fpsArgs[fi + 1], out cap);
                }
                else if (Array.IndexOf(fpsArgs, "--flow-auto") >= 0 || Array.IndexOf(fpsArgs, "--dawn-auto") >= 0)
                {
                    cap = 60;
                }

                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = cap > 0 ? cap : -1;
            }
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            var cameraObject = new GameObject("Presentation camera");
            cameraObject.transform.SetParent(transform);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = ~((1 << WorldDrawPass.Layer) | ActorPass.CameraMask); // Phase 4.7: the actor parts are drawn by the actor pass only (View/ActorPass.cs)
            // Register the DSP callback before creating the listener (Unity 2022 graph order).
            var captureArgs = Environment.GetCommandLineArgs();

            if (Array.IndexOf(captureArgs, "--record-four") >= 0 || Array.IndexOf(captureArgs, "--record-audio") >= 0)
            {
                fourAudio = cameraObject.AddComponent<RaidAudioRecorder>();
            }

            cameraObject.AddComponent<AudioListener>();
            netManager = Context != null && Context.Net != null
                ? Context.Net
                : gameObject.AddComponent<ProjectDawn.App.NetManager>(); // editor checks without AppRoot get their own
            sceneLoader = Context != null && Context.Scene != null
                ? Context.Scene
                : gameObject.AddComponent<ProjectDawn.App.DawnSceneManager>();
            LoadAudioOptions();

            if (Context != null && Context.Asset != null)
            {
                Context.Asset.RegisterUsageSave(SaveAtlasUsage);
            }

            audioSource = audioManager.CreateSource();
            audioSource.volume = .8f;
            font = Resources.Load<Font>("Fonts/DNFForgedBlade-Medium");

            if (font == null)
            {
                throw new InvalidOperationException("DNF Blade font missing");
            }

            gameObject.AddComponent<DnfUiFont>().Font = font;
            Manifest manifest = JsonUtility.FromJson<Manifest>(Resources.Load<TextAsset>("Art/manifest").text);

            foreach (Art entry in manifest.actors)
            {
                art[entry.id] = entry;
            }

            foreach (Art entry in manifest.effects)
            {
                art[entry.id] = entry;
            }

            LoadBerserker();
            LoadMuse();
            LoadSkillCommands();
            LoadHitArt();
            LoadOriginalCombatArt();
            LoadBakalEncounter();
            LoadBakalPhaseTwo();
            LoadBakalStomp();
            LoadSounds();
            arena = DnfRaidDemo.RaidDemoApp.LoadContentTexture("Art/arena/bakal_hall");
            disc = Radial(128, 0, false);
            ring = Radial(128, .88f, false);
            glow = Radial(128, 0, true);
            vignette = MakeVignette();
            sounds["Skill"] = Tone(160, .08f, .1f);
            sounds["Damage"] = Tone(90, .1f, .55f);
            sounds["Dodge"] = Tone(420, .10f, .02f);
            sounds["Jump"] = Tone(520, .12f, .05f);
            sounds["Phase"] = Tone(56, .8f, .2f);
            sounds["Stagger"] = Tone(330, .4f, .08f);

            if (BeginRaidRewardsPreview())
            {
                return;
            }

            if (BeginOriginalWindowsPreview())
            {
                return;
            }

            string[] args = Environment.GetCommandLineArgs();
            idleReview = Array.IndexOf(args, "--idle-review") >= 0;
            showcase = Array.IndexOf(args, "--showcase") >= 0;
            smoke = Array.IndexOf(args, "--smoke") >= 0 || idleReview || showcase;
            uiReview = Array.IndexOf(args, "--ui-review") >= 0;
            frenzyReview = Array.IndexOf(args, "--frenzy-review") >= 0;
            thrustReview = Array.IndexOf(args, "--thrust-review") >= 0;
            smokeDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Logs"));

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--output")
                {
                    smokeDirectory = Path.GetFullPath(args[i + 1]);
                }

                if (args[i] == "--port")
                {
                    portText = args[i + 1];
                }

                if (args[i] == "--smoke-seconds")
                {
                    float.TryParse(args[i + 1], out smokeDuration);
                }
            }

            startedAt = Time.realtimeSinceStartup;
            StartFourRecording(args);

            if (StartMatchingPreview(args))
            {
                return;
            }

            if (StartWorldArtReview(args))
            {
                return;
            }

            if (StartEncounterReview(args))
            {
                return;
            }

            if (BeginStageReview(args)) return;
            if (StartPhaseTwoReview(args))
            {
                return;
            }

            if (StartNamedNabelReview(args))
            {
                return;
            }

            if (StartNabelParryReview(args))
            {
                return;
            }

            if (StartStompReview(args))
            {
                return;
            }

            if (StartBakalPatternReview(args))
            {
                return;
            }

            if (StartMeteorWarningReview(args))
            {
                return;
            }

            if (BeginForestReplay(args)) return;
            if (BeginErgonPlay(args)) return;
            if (BeginErgonFilm(args)) return;

            if (StartCommandsReview(args))
            {
                return;
            }

            if (StartCombatHudReview(args))
            {
                return;
            }

            if (StartSkillGallery(args))
            {
                return;
            }

            if (Array.IndexOf(args, "--flow") >= 0 || args.Length == 1 || ProjectDawn.App.EditorPlayStart.UseLoginFlow)
            {
                BeginFlow();
                return;
            }

            if (Array.IndexOf(args, "--dawn") >= 0)
            {
                BeginDawn();
                return;
            }

            int joinIndex = Array.IndexOf(args, "--join");

            if (joinIndex >= 0 && joinIndex + 1 < args.Length)
            {
                hostAddress = args[joinIndex + 1];
                Begin(NetworkRole.Client);
            }
            else if (Array.IndexOf(args, "--host") >= 0)
            {
                Begin(NetworkRole.Host);
            }
            else if ((smoke || frenzyReview || thrustReview) && Array.IndexOf(args, "--menu-preview") < 0)
            {
                Begin(NetworkRole.Offline);
            }

            if (frenzyReview && sim != null)
            {
                sim.PracticeInvulnerable = true;
                sim.Boss.AttackTime = 1000f;
                sim.Players[0].Position = sim.Boss.Position + new Vector2(-2f, .8f);
            }

            if (thrustReview && sim != null)
            {
                sim.PracticeInvulnerable = true;
                sim.Boss.StaggerTime = 1000f;
                sim.Players[0].Position = new Vector2(-3f, .8f);
            }

            if (idleReview && sim != null)
            {
                sim.Mode = EncounterMode.Ready;
                sim.Boss.PatternName = "대기 모션 검토";
            }
        }

        void OnLog(string condition, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            {
                errors++;
            }
        }

        void Begin(NetworkRole role)
        {
            try
            {
                int port;

                if (!int.TryParse(portText, out port) || port < 1024 || port > 65535)
                {
                    message = "포트는 1024~65535 사이의 숫자로 입력하세요.";
                    return;
                }

                netManager.Release();
                netManager.Create();
                ResetHitFeedback();
                dawnFeedback.Clear();
                sim = new RaidSimulation(role == NetworkRole.Offline ? 1 : 2);
                if (ergonFilm) sim.ContentId = ProjectDawn.Combat.RaidCatalog.Ergon;
                sim.IntroEnabled = !ergonFilm && !smoke && !frenzyReview && !thrustReview && !combatHudReview && !worldArtReview && !skillGallery;
                sim.Looks[0] = localLook;
                sim.AutoBuffs = !frenzyReview && !thrustReview;
                sim.PcLoadout = true; // v140 the original PC equipment's speeds (RaidPcLoadout)
                PreloadCutscenes();
                PreloadRewardMusic();
                PreloadCountdownArt();
                raidEntryStage = -1;

                if (role == NetworkRole.Host)
                {
                    net.StartHost(port);
                }
                else if (role == NetworkRole.Client)
                {
                    net.StartClient(hostAddress.Trim(), port);
                }
                else
                {
                    sim.Start();
                    sim.ConfigureJobs(new[] { LocalJob });
                    RaidVp.Apply(RaidNetwork.LocalVpPacked(LocalJob), sim.Players[0]);
                }

                if (role != NetworkRole.Offline && net.Role != role)
                {
                    message = net.Status;
                    netManager.Release();
                    inGame = false;
                    return;
                }

                sim.PracticeInvulnerable = !showcase && ((practice && role == NetworkRole.Offline) || smoke);
                inGame = true;
                pauseMenu = false;
                showHelp = false;
                accumulator = 0;
                dash = jump = false;
                pressedSkills = 0;
                runInput.Reset();
                skillWindow = inventoryWindow = false;
                playedEvents.Clear();
                priorPositions.Clear();
                walkingUntil.Clear();
                animations.Clear();
                displayPositions.Clear();
                displayHeights.Clear();
                recordedJumpAvoids.Clear();
                showcaseStage = 0;
                message = "";
                UpdateBakalMusic();
            }
            catch (Exception ex)
            {
                message = "접속을 시작할 수 없습니다: " + ex.Message;
                netManager.Release();
                inGame = false;
            }
        }

        readonly RaidRunInput runInput = new RaidRunInput();

        void OnApplicationFocus(bool focus)
        {
            if (!focus)
            {
                draggingSkill = -1;
                runInput.Reset();
                ResetSkillCommandInput();
            }
        }

        void Update()
        {
            if (forestReader != null || forestError != null) { UpdateForest(); return; }
            UpdateErgonPlay();
            TickTestReplay();
            Rewards.Update();
            UpdateMatchingPresentation();
            UpdateCharacterSelection();
            SyncUiTown(); // IMGUI 제거 B단계: 마을 이름 / 상인 메뉴 (RaidDemoApp.UiTownWorld.cs)
            UpdateTownSound(); // 2026-12-12 towns' original ambience + NPC voices (RaidDemoApp.TownSound.cs)
            WardrobeTick(); // PC avatar import: avatar atlases of browsed looks are released when the wardrobe closes
            if (rewardUiPreview || originalWindowsPreview || matchingPreview)
            {
                return;
            }

            frameCount++;
            SampleFrameRate();
            fpsUpdateStamp = System.Diagnostics.Stopwatch.GetTimestamp();

            if (ClearCinematicActive)
            {
                net.Poll(sim);

                if (net.Dawn.EndReason == "TransportFailure")
                {
                    ResetClearCinematic();
                }
                else if (UpdateClearCinematic())
                {
                    return;
                }
            }

            UpdateOptions();
            AccountPrefs.Tick();
            SyncRaidModeSelect(); // 2026-12-06 public town: original 공격대 생성 window + 세리아방 순간이동 button (RaidDemoApp.RaidModeSelect.cs)
            SyncWarpPortal(); // 2026-12-05 uGUI warp portal window opened by the Seria room portal (RaidDemoApp.WarpPortal.cs)
            UpdateSystemMenuAfterTown(); // 2026-11-20 raid leave -> character select / logout / quit
            UpdateChat();
            UpdateSkillCommands();

            if (worldArtReview)
            {
                UpdateWorldArtReview();
                return;
            }

            if (encounterReview)
            {
                UpdateEncounterReview();
                return;
            }

            if (stageReview != null) { UpdateStageReview(); return; }
            if (phaseTwoReview)
            {
                UpdatePhaseTwoReview();
                return;
            }

            if (namedNabelReview)
            {
                UpdateNamedNabelReview();
                return;
            }

            if (nabelParryReview)
            {
                UpdateNabelParryReview();
                return;
            }

            if (stompReview)
            {
                UpdateStompReview();
                return;
            }

            if (bakalPatternReview)
            {
                UpdateBakalPatternReview();
                return;
            }

            if (meteorReview)
            {
                UpdateMeteorWarningReview();
                return;
            }

            if (combatHudReview)
            {
                UpdateCombatHudReview();
            }

            if (flowMode)
            {
                var flowFrame = UpdateFlow();

                if (flowFrame == FlowFrame.Return)
                {
                    UpdateMuseOriginalWarmup();
                    return;
                }

                if (flowFrame == FlowFrame.RaidDone)
                {
                    return; // RaidState.Update ran the raid frame (RaidFrame below)
                }
            }
            else
            {
                RaidFrame(); // offline / direct dawn / QA modes have no flow state: the same three parts in the same order
            }
        }

        static Vector2 ReadRaidArrows() =>
            new Vector2((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0));

        PlayerCommand ReadCommand()
        {
            if (trialFrames != null && net.Role==NetworkRole.Offline) return ErgonProfileCommand();
            if (ergonFilm) return ErgonFilmCommand();
            var cmd = new PlayerCommand { PlayerId = net.LocalPlayerId };
            lastLatchRevive = false;

            if (!ChatBlocksInput
                && !CommandsBlockGameplay
                && !sim.CinematicActive
                && !AnimaPhaseAwaiting
                && !pauseMenu
                && !showHelp
                && !AnyWindow)
            {
                // DNF layout: arrows move, X attacks, C jumps; letter keys are skill slots.
                var arrows = ReadRaidArrows();
                cmd.Move = dash && sim.ErgonPhase3 && arrows.sqrMagnitude == 0 ? p3DodgeTap : arrows;
                cmd.Basic = Input.GetKey(KeyCode.X) && !CommandKeyConsumed(KeyCode.X);
                cmd.Skills = pressedSkills;
                cmd.SkillHold = HoldSkillKeyDown();
                cmd.Dash = dash;
                cmd.Jump = jump;
                cmd.Run = runInput.Running;
                cmd.Revive = lastLatchRevive = reviveKey.Take();
                cmd.NabelMount = nabelMountKey.Take();
                cmd.Potion = potionPressed;
                cmd.EquipmentCommand = equipmentCommandPressed;
                cmd.Guard = nabelGuardPressed;
                cmd.SpecialTap = nabelSpecialPressed;
                cmd.TimingTap = nabelTimingPressed;

                if (sim.NabelAnyQteActor(cmd.PlayerId))
                {
                    cmd.Move = Vector2.zero;
                    cmd.Basic = false;
                    cmd.Skills = 0;
                    cmd.Jump = cmd.Dash = false;
                }

                ApplyMuseMusicInput(cmd);
            }

            if (commandsReview)
            {
                cmd = CommandsReviewCommand(cmd.PlayerId);
            }
            else if (combatHudReview)
            {
                cmd = CombatHudReviewCommand(cmd.PlayerId);
            }
            else if (skillGallery && galleryHudKey == KeyCode.None)
            {
                cmd = SkillGalleryCommand(cmd.PlayerId);
            }
            else if (thrustReview)
            {
                cmd = ThrustReviewCommand(cmd.PlayerId);
            }
            else if (frenzyReview)
            {
                cmd = FrenzyReviewCommand(cmd.PlayerId);
            }
            else if (net.IsDawn && dawnAuto)
            {
                cmd = portfolioDemo ? PortfolioCommand() : RecordingCommand(DawnAutoCommand());
            }
            else if (showcase)
            {
                cmd = RaidShowcase.Command(sim, cmd.PlayerId);
            }
            else if (smoke && sim.Mode == EncounterMode.Fighting)
            {
                PlayerState p = sim.Players[Mathf.Min(cmd.PlayerId, sim.Players.Count - 1)];
                Vector2 goal = sim.Boss.Position + new Vector2(cmd.PlayerId == 0 ? -1.5f : -2.4f, cmd.PlayerId == 0 ? -.55f : .55f);
                cmd.Move = (goal - p.Position).magnitude > .15f ? (goal - p.Position).normalized : Vector2.zero;
                cmd.Basic = true;

                foreach (SkillId skill in new[]
                {
                    SkillId.BloodSword,
                    SkillId.GoreCross,
                    SkillId.ExtremeOverkill,
                    SkillId.RagingFury,
                    SkillId.Rage,
                    SkillId.BloodRiven
                })
                {
                    if (p.Cooldowns[(int)skill] <= 0)
                    {
                        cmd.Skills |= PlayerCommand.Bit(skill);
                    }
                }

                if (Time.realtimeSinceStartup - startedAt > 12.5f)
                {
                    cmd.Basic = false;
                    cmd.Skills = 0;
                }

                foreach (AttackZone z in sim.Zones)
                {
                    if (z.GroundOnly && z.Age > z.Telegraph - .32f && z.Age < z.Telegraph && p.JumpHeight <= .001f)
                    {
                        cmd.Jump = true;
                    }
                }
            }

            if ((net.IsDawn && dawnAuto) || museOriginalQa)
            {
                cmd = MuseOriginalQaCommand(cmd);
            }

            if (MuseAwkQa.On && net.IsDawn && dawnAuto)
            {
                cmd = MuseAwakeningQaCommand(cmd); // 2026-12-02 --qa-muse-awakening-test (RaidDemoApp.MuseAwakeningQa.cs), QA only
            }

            if (DemoQa.On && net.IsDawn && dawnAuto)
            {
                cmd = DemoCommand(cmd); // 2026-12-03 --qa-nen-illusion-demo (RaidDemoApp.NenIllusionQa.cs), QA only
            }

            cmd = SetQaCommand(cmd); // 2026-11-20 --set-qa (RaidDemoApp.SetEffects.cs)
            cmd = WalkQaRaid(cmd); // round 2 --walk-qa
            if (offlineDealerBot)
            {
                cmd = OfflineDealerCommand(cmd);
            }

            if (flowReentryAuto && flowRound == 1)
            {
                // QA only: allow ordinary enemy damage to exhaust the shared pool,
                // then rematch over the same connection through the real UI flow.
                cmd = new PlayerCommand { PlayerId = net.LocalPlayerId };
            }

            // Automated play uses the same limited revival input as a human F5.
            // No health, damage or server authority is changed for verification.
            cmd = ReviveQaCommand(cmd); // 2026-11-20 --revive-qa: stand still, revive only through the F5 latch (RaidDemoApp.QolQa.cs)
            if (!reviveQa
                && net.IsDawn
                && dawnAuto
                && sim.Players[cmd.PlayerId].Hp <= 0
                && sim.ReviveCharges > 0
                && Time.unscaledTime >= flowReviveAt)
            {
                cmd.Revive = true;
                flowReviveAt = Time.unscaledTime + 1;
                FlowRecord("ReviveRequested remaining=" + sim.ReviveCharges);
                Capture("revive.png");
            }

            if (net.IsDawn
                && dawnAuto
                && !flowReentryAuto
                && sim.Players[cmd.PlayerId].Hp > 0
                && sim.Players[cmd.PlayerId].Hp < 65
                && sim.Players[cmd.PlayerId].PotionCharges > 0
                && sim.Players[cmd.PlayerId].NextPotionTick <= net.Dawn.ConfirmedTick)
            {
                cmd.Potion = true;
            }

            if (qaRemyRaid) QaRemyCommand(ref cmd);
            cmd = ApplyNabelBoardCommand(cmd);
            cmd = ApplyRaidBuffCommand(cmd); // 2026-11-20 raid buffs
            cmd = ApplySquadModeCommand(cmd); // 2026-12-02 squad bots: attack / follow mode
            cmd = ApplyBakalGateCommand(cmd);
            cmd = ApplyBakalBoardCommand(cmd);
            cmd = ApplyBakalBuffCommand(cmd); // 2026-11-20 Bakal board travel / commander buffs (RaidDemoApp.BakalSkasa.cs)
            cmd = ApplyClearQteKeysQa(cmd); // 2026-11-21 --clear-qte-keys-qa: the auto bot's command keeps the latched QTE keys
            dash = jump = false;
            pressedSkills = 0;
            reviveKey.Cancel();
            nabelMountKey.Cancel();
            potionPressed = false;
            equipmentCommandPressed = false;
            nabelGuardPressed = false;
            nabelSpecialPressed = nabelTimingPressed = false;

            if (sim.CinematicActive || AnimaPhaseAwaiting)
            {
                cmd = new PlayerCommand { PlayerId = net.LocalPlayerId };
            }

            if (LocalJob == CharacterJob.FemaleElementalist && AccountPrefs.HasKey(ElementPotentialPref) && cmd.PlayerId >= 0 && cmd.PlayerId < sim.Players.Count &&
                           sim.Players[cmd.PlayerId].RestoredElementPotentialOff == UpperMagicPreferred)
            {
                cmd.ElementPotentialSetting = UpperMagicPreferred ? 1 : 2;
            }

            return cmd;
        }

        static bool Queued(Queue<KeyValuePair<string, float>> order, string key)
        {
            order.Enqueue(new KeyValuePair<string, float>(key, Time.unscaledTime));
            return true;
        }

        void PlayEvents()
        {
            foreach (CombatEvent ev in sim.Events)
            {
                // Event's originating tick stays stable in repeated snapshots.
                string id = ev.Kind + ":" + ev.TargetId + ":" + ((net.IsDawn
                    ? net.Dawn.ConfirmedTick
                    : sim.TickIndex) - Mathf.RoundToInt(ev.Age * 60)) + ":" + ev.Position;
                string record = string.IsNullOrEmpty(ev.FeedbackKey) ? id : ev.FeedbackKey;

                // v170: a pattern start the prediction already showed (same start tick) is not played a second time when it is confirmed
                if (net.IsDawn && RaidPartyPresentationPolicy.PatternStart(ev))
                {
                    record = RaidPartyPresentationPolicy.PatternKey(ev.Kind, (int)net.Dawn.ConfirmedTick - Mathf.RoundToInt(ev.Age * 60));

                    if (dawnFeedback.Contains(record))
                    {
                        if (playedEvents.Add(record))
                        {
                            Queued(playedOrder, record);
                        }

                        continue;
                    }
                }

                // v169: the local player's own confirmed hit that no prediction showed is judged by its age (LateOwnHit): full feedback
                //  only while it is fresh, the number alone when older -- never a hit stop for a moment that has passed
                bool own = net.IsDawn && OwnContact(ev, net.LocalPlayerId) && !string.IsNullOrEmpty(ev.FeedbackKey);

                if (playedEvents.Add(record)
                    && Queued(playedOrder, record)
                    && (own
                        ? PreShown(ev) || dawnFeedback.Contains(ev.FeedbackKey) || LateOwnHit(ev)
                        : ev.Age < (ev.Kind == "Damage" ? RaidPartyPresentationPolicy.DamageFreshness : .13f))
                    && AcceptFeedback(ev)
                    && !PlayOriginal(ev)
                    && sounds.ContainsKey(ev.Kind))
                {
                    audioSource.PlayOneShot(sounds[ev.Kind], .28f);
                }

                NoteConfirmedEvent(ev); // v167 audit: after the confirmed path had its chance to show it
            }

            if (playedEvents.Count > 20000)
            {
                playedEvents.Clear();
                playedOrder.Clear();
            } // v167: normally trimmed by age (TrimFeedbackRecords)
        }

        void UpdateSmoke()
        {
            float age = Time.realtimeSinceStartup - startedAt;

            if (showcase && sim != null && net.Role != NetworkRole.Client && sim.Mode == EncounterMode.Fighting)
            {
                if (!smokePhase && sim.Elapsed >= 23)
                {
                    smokePhase = true;
                    sim.Boss.Hp = Math.Min(sim.Boss.Hp, RaidHp.PercentOf(sim.Boss.MaxHp, 49));
                }

                if (showcaseStage < RaidShowcase.PatternTimes.Length && sim.Elapsed >= RaidShowcase.PatternTimes[showcaseStage])
                {
                    sim.ForcePattern(RaidShowcase.PatternIds[showcaseStage]);
                    showcaseStage++;
                }
            }

            if (idleReview && sim != null)
            {
                sim.Boss.Phase = age >= 5 ? 2 : 1;

                if (age > 8 && !capturedSecond)
                {
                    capturedSecond = true;
                    Capture("idle-phase-2.png");
                }
            }

            if (age > 4 && !capturedFirst)
            {
                capturedFirst = true;
                Capture("phase-1.png");
            }

            if (!showcase && age > 8 && !smokePhase && sim != null && net.Role != NetworkRole.Client && sim.Mode == EncounterMode.Fighting)
            {
                smokePhase = true;
                sim.Boss.Hp = RaidHp.PercentOf(sim.Boss.MaxHp, 49);
            }

            if (age > 12 && !capturedSecond)
            {
                capturedSecond = true;
                Capture("phase-2.png");
            }

            if (!showcase
                && age > 12.6f
                && !smokeJump
                && sim != null
                && net.Role != NetworkRole.Client
                && sim.Mode == EncounterMode.Fighting)
            {
                smokeJump = true;
                sim.ForcePattern(5);
            }

            if (age > 13.56f && !capturedJump)
            {
                capturedJump = true;
                Capture("jump-pattern.png");
            }

            if (age > smokeDuration && !smokeDone)
            {
                smokeDone = true;
                Directory.CreateDirectory(smokeDirectory);
                var result = new SmokeResult
                {
                    mode = sim == null ? "menu" : sim.Mode.ToString(),
                    role = net == null ? "none" : net.Role.ToString(),
                    networkStatus = net == null ? "" : net.Status,
                    connected = net != null && net.Connected,
                    ticks = sim == null ? 0 : sim.TickIndex,
                    players = sim == null ? 0 : sim.Players.Count,
                    bossHp = sim == null ? 0 : sim.Boss.Hp,
                    elapsed = sim == null ? 0 : sim.Elapsed,
                    errors = errors,
                    frames = frameCount,
                    guiRepaints = guiRepaints,
                    width = Screen.width,
                    height = Screen.height,
                    phaseTwoExercised = sim != null && sim.Boss.Phase == 2,
                    maximumJumpHeight = maximumJumpHeight,
                    player0 = sim == null ? Vector2.zero : sim.Players[0].Position,
                    player1 = sim != null && sim.Players.Count > 1 ? sim.Players[1].Position : Vector2.zero,
                    player0Hp = sim == null ? 0 : sim.Players[0].Hp,
                    player1Hp = sim != null && sim.Players.Count > 1 ? sim.Players[1].Hp : 0,
                    practiceInvulnerable = sim != null && sim.PracticeInvulnerable,
                    showcase = showcase,
                    showcasePatterns = showcaseStage,
                    groundJumpAvoids = recordedJumpAvoids.Count,
                    player0Actions = sim == null ? 0 : sim.Players[0].ActionSequence,
                    player1Actions = sim != null && sim.Players.Count > 1 ? sim.Players[1].ActionSequence : 0
                };
                File.WriteAllText(Path.Combine(smokeDirectory, "runtime-smoke.json"), JsonUtility.ToJson(result, true));
                Debug.Log("[RAID_RUNTIME_SMOKE] " + JsonUtility.ToJson(result));
                finishAt = age + 1;
            }

            if (smokeDone && age > finishAt)
            {
                QuitWithEvidence(errors == 0 ? 0 : 1);
            }
        }

        void Capture(string name)
        {
            if (offlineDealerBot)
            {
                return;
            }

            // Continuous frames already contain the battle evidence. Encoding a
            // second PNG on all four clients introduces avoidable capture stalls.
            if (recordFour && AtRaid)
            {
                return;
            }

            Directory.CreateDirectory(smokeDirectory);

            if (!abCapture)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(smokeDirectory, name));
                return;
            }

            // v204 (--capture-anima-states): ScreenCapture.CaptureScreenshot only queues a request; Unity 2022.3 reads the back
            //  buffer later in its own end-of-frame step. The 4-client runs since v196 saved pure (0,0,0) PNGs from it, and a
            //  second end-of-frame ReadPixels next to it left ~60 % of its PNGs at 0 bytes (v204b) -- the request is not tied to
            //  the frame we drew. Read the finished frame ourselves after WaitForEndOfFrame (the documented point for screen
            //  reads), once per frame for every file requested in it; encode on the main thread, write the file off it.
            if (captureFrameNames.Count == 0)
            {
                StartCoroutine(CaptureEndOfFrame());
            }

            captureFrameNames.Add(name);
        }
        readonly List<string> captureFrameNames = new List<string>();
        Texture2D captureFrameTexture;
        int capturePending, captureWritten, captureBlack;

        System.Collections.IEnumerator CaptureEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            int w = Screen.width, h = Screen.height;

            if (captureFrameTexture == null || captureFrameTexture.width != w || captureFrameTexture.height != h)
            {
                if (captureFrameTexture != null)
                {
                    Destroy(captureFrameTexture);
                }

                captureFrameTexture = new Texture2D(w, h, TextureFormat.RGB24, false);
            }

            captureFrameTexture.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            byte[] raw = captureFrameTexture.GetRawTextureData();
            var names = captureFrameNames.ToArray();
            captureFrameNames.Clear();
            // Self-check on the bytes already read (middle row + middle column): a black frame is reported, not hidden.
            int max = 0;

            for (int x = 0; x < w; x++)
            {
                int i = ((h / 2) * w + x) * 3;
                max = Mathf.Max(max, Mathf.Max(raw[i], Mathf.Max(raw[i + 1], raw[i + 2])));
            }

            for (int y = 0; y < h; y++)
            {
                int i = (y * w + w / 2) * 3;
                max = Mathf.Max(max, Mathf.Max(raw[i], Mathf.Max(raw[i + 1], raw[i + 2])));
            }

            if (max <= 8)
            {
                captureBlack += names.Length;
                Debug.Log("[CAPTURE_BLACK] files=" + string.Join(
                    ",",
                    names) + " frame=" + Time.frameCount + " max=" + max + " flow=" + FlowStageName + " tick=" + (sim != null
                    ? sim.TickIndex
                    : -1));
            }

            // Encode on the main thread (as CaptureScreenshot does); only the file write leaves it.
            string folder = smokeDirectory;
            byte[] png = captureFrameTexture.EncodeToPNG();
            System.Threading.Interlocked.Increment(ref capturePending);
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    foreach (var n in names)
                    {
                        File.WriteAllBytes(Path.Combine(folder, n), png);
                    }

                    System.Threading.Interlocked.Add(ref captureWritten, names.Length);
                }
                catch (Exception e)
                {
                    Debug.LogError("[CAPTURE_WRITE] " + string.Join(",", names) + " " + e.Message);
                }
                finally
                {
                    System.Threading.Interlocked.Decrement(ref capturePending);
                }
            });
        }

        // Give queued PNG writes a bounded moment before the process exits.
        void FlushCaptureWrites()
        {
            var until = DateTime.UtcNow.AddSeconds(3);

            while (System.Threading.Volatile.Read(ref capturePending) > 0 && DateTime.UtcNow < until)
            {
                System.Threading.Thread.Sleep(10);
            }

            if (abCapture)
            {
                Debug.Log("[CAPTURE_SUMMARY] written=" + captureWritten + " black=" + captureBlack + " pending=" + capturePending);
            }
        }

        // v108: shown position of a player between two simulation steps. A new step (or a corrected one) starts from what is on
        // screen, so nothing pops; a jump of more than 1.5 world units (teleport, arrival, room change) is shown at once.
        readonly Dictionary<int, Vector2> tickFromPos = new Dictionary<int, Vector2>(), tickToPos = new Dictionary<int, Vector2>();
        readonly Dictionary<int, float> tickFromHeight = new Dictionary<int, float>(), tickToHeight = new Dictionary<int, float>();
        bool tickInterpolation = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-interp") < 0;
        Vector2 posJumpLast;
        bool posJumpSeen;
        int posJumpLogs;

        bool TickInterpolate(PlayerState p, bool changed, float alpha)
        {
            Vector2 to, pos = p.Position;

            if (!tickToPos.TryGetValue(p.Id, out to))
            {
                tickFromPos[p.Id] = tickToPos[p.Id] = pos;
                tickFromHeight[p.Id] = tickToHeight[p.Id] = p.JumpHeight;
                return false;
            }

            if (changed || (to - pos).sqrMagnitude > 1e-10f || Mathf.Abs(tickToHeight[p.Id] - p.JumpHeight) > 1e-5f)
            {
                Vector2 shown;
                float shownHeight;
                tickFromPos[p.Id] = displayPositions.TryGetValue(p.Id, out shown) ? shown : to;
                tickFromHeight[p.Id] = displayHeights.TryGetValue(p.Id, out shownHeight) ? shownHeight : tickToHeight[p.Id];
                tickToPos[p.Id] = to = pos;
                tickToHeight[p.Id] = p.JumpHeight;
            }

            Vector2 from = tickFromPos[p.Id];

            if ((to - from).sqrMagnitude > 2.25f)
            {
                tickFromPos[p.Id] = to;
                tickFromHeight[p.Id] = tickToHeight[p.Id];
                displayPositions[p.Id] = to;
                displayHeights[p.Id] = tickToHeight[p.Id];
                return true;
            }

            displayPositions[p.Id] = Vector2.Lerp(from, to, alpha);
            displayHeights[p.Id] = Mathf.Lerp(tickFromHeight[p.Id], tickToHeight[p.Id], alpha);

            // v162 evidence for "my own character seems to teleport": the local character's shown position moved more in one frame
            //  than running allows -- logged with that frame's length, so a long frame (hitch) and a prediction correction can be told apart.
            if (net != null && net.IsDawn && p.Id == net.LocalPlayerId)
            {
                float step = (displayPositions[p.Id] - posJumpLast).magnitude, frame = Time.unscaledDeltaTime;

                if (posJumpSeen && step > .35f + 12f * Mathf.Min(frame, .034f) && step <= 1.5f && posJumpLogs < 200)
                {
                    posJumpLogs++;
                    Debug.Log("[POS_JUMP] step=" + step.ToString(
                        "F2",
                        System.Globalization.CultureInfo.InvariantCulture) + " frameMs=" + (frame * 1000f).ToString(
                            "F0",
                            System.Globalization.CultureInfo.InvariantCulture) + " tick=" + sim.TickIndex
                    // v164: what the character was doing, and whether this frame's projection moved its predicted position
                    + " lunge=" + (p.LungeTime > 0 ? 1 : 0) + " attack=" + (p.AttackTime > 0
                        ? 1
                        : 0) + " stun=" + (p.StunTime > 0 ? 1 : 0) + " dash=" + (p.DashTime > 0 ? 1 : 0)
                    + " correction=" + (net.Dawn != null && net.Dawn.CorrectionFrame == Time.frameCount
                        ? net.Dawn.CorrectionDistance.ToString(
                            "F2",
                            System.Globalization.CultureInfo.InvariantCulture) + "/" + (net.Dawn.CorrectionReason == ""
                            ? "-"
                            : net.Dawn.CorrectionReason)
                        : "none"));
                }

                posJumpLast = displayPositions[p.Id];
                posJumpSeen = true;
            }

            return true;
        }

        // v108: frame-rate evidence in the player log every 5 s -- average fps, the slowest frame and the share of frames
        // slower than 1/300 s, with what was on screen (so a slow scene can be named).
        float fpsWindowStart = -1, fpsWorstMs;
        int fpsFrames, fpsSlowFrames, fpsGuiCalls;
        long fpsUpdateStamp, fpsUpdateTicks, fpsGuiTicks;

        void SampleFrameRate()
        {
            float now = Time.unscaledTime, ms = Time.unscaledDeltaTime * 1000f;
            ProbeFrame();
            TrimFeedbackRecords();
            atlasLoadCombat = inGame && sim != null && !flowBusy;

            // v162: finished background decodes are uploaded here -- little per frame in a fight (and nothing above 16 MB), freely otherwise
            // 2026-11-21: uploads are cost-predicted (RaidDemoApp.AtlasPool.cs): a fight takes one short upload a frame (a bigger one waits
            //  for a quiet moment or its first draw), town / matching one upload of at most ~4 ms (bigger ones go up on the loading screen), the Nabel
            //  base camp and scene transitions more. Town / matching also feed the read-ahead (RaidDemoApp.AtlasPrewarm.cs).
            if (atlasPoolOn && atlasRecording && atlasRaidStartAt < 0 && inGame)
            {
                atlasRaidStartAt = Time.realtimeSinceStartup;
            }

            RetireErgonSheets(now);
            TrackAtlasStage(); // 2026-12-01 nabel-stutter: the raid stage atlases are learned and read ahead by (RaidDemoApp.AtlasPool.cs)
            if (!atlasFadePause)
            {
                PumpImportedDxt(atlasLoadCombat
                    ? 2f
                    : 8f); // 2026-11-30 job effect pages read on a worker thread (RaidDemoApp.PlayableJobEffects.cs)
            }

            if (!atlasPreloadShown && !atlasFadePause) // 2026-12-07: nothing during the seamless fade-out (FlowManager.RunSeamless)
            {
                UpdateAtlasPrewarm();
                // 2026-12-07 no-loading polish (Phase B, Bakal: 42-55 sync decodes in the fight, 23 of them Bakal boss art): the Bakal
                //  prelude (camp + king's road) ran on the fight pump, so every decoded atlas above ~5 ms of upload stayed in RAM, the
                //  read-ahead stopped at the 768 MB in-flight cap and the boss art was decoded on its first draw. Now the non-combat start
                //  area of both raids (Nabel base camp, Bakal prelude) has its own pump: 4 ms of short uploads a frame (the frame stays
                //  inside 144 fps) plus one long upload every 0.25 s (camp) / bounded 8 ms every 0.5 s (approach) -- the art the entry no
                //  longer waits for goes up here instead of in the fight. (It was 8 ms + any size every frame in the Nabel camp.)
                bool campPump = atlasLoadCombat && (sim.NabelInCamp || sim.BakalPrelude);

                if (atlasLoadCombat && !campPump)
                {
                    PumpAtlasPool(
                        2f,
                        StreamUploadLimit(now),
                        1,
                        768L << 20); // 2026-12-01 nabel-stutter: 3 -> 5 ms (one upload a frame, the frame stays above 144 fps): fewer prepared atlases wait decoded for their first draw
                }
                else if (campPump)
                {
                    bool longTurn = now >= atlasCampLongAt;

                    if (longTurn)
                    {
                        atlasCampLongAt = now + (sim.NabelInCamp || sim.InBakalCamp ? .25f : .5f);
                    }

                    // In the approach room mobs are active. Leave large decoded pages in
                    // RAM there instead of forcing unbounded GPU uploads during combat.
                    bool camp = sim.NabelInCamp || sim.InBakalCamp;
                    float limit = !longTurn ? 4f : camp ? float.MaxValue : 8f;
                    if (streamActive) PumpAtlasPool(3f, StreamUploadLimit(now), 1, camp ? 768L << 20 : 1024L << 20);
                    else PumpAtlasPool(4f, limit, 4, camp ? 768L << 20 : 1024L << 20);
                    UpdateAtlasPrelude(); // 2026-12-07: Bakal prelude -> the Bakal stage's opening art first (RaidDemoApp.AtlasPool.cs)
                }
                else if (AtLoading)
                {
                    PumpAtlasPool(8f, float.MaxValue, 8);
                }
                else
                {
                    PumpAtlasPool(4.5f, 4f, 1, AtlasTownInflightCap);
                }
            }

            if (fpsWindowStart < 0)
            {
                fpsWindowStart = now;
                fpsFrames = fpsSlowFrames = 0;
                fpsWorstMs = 0;
                return;
            }

            fpsFrames++;

            if (ms > fpsWorstMs)
            {
                fpsWorstMs = ms;
            }

            if (ms > 1000f / 300f)
            {
                fpsSlowFrames++;
            }

            if (now - fpsWindowStart < 5f)
            {
                return;
            }

            string scene = !inGame || sim == null ? "menu" : sim.NabelCorridor ? "mobroom" : "boss";
            int mobs = sim == null ? 0 : sim.NabelObjectives.Count, zones = sim == null ? 0 : sim.Zones.Count;
            Debug.Log("[FPS] avg=" + (fpsFrames / (now - fpsWindowStart)).ToString(
                "F0",
                System.Globalization.CultureInfo.InvariantCulture) + " worstMs=" + fpsWorstMs.ToString(
                    "F1",
                    System.Globalization.CultureInfo.InvariantCulture)
                + " under300=" + (100f * fpsSlowFrames / Mathf.Max(1, fpsFrames)).ToString(
                    "F0",
                    System.Globalization.CultureInfo.InvariantCulture) + "% scene=" + scene + (flowMode
                        ? " stage=" + FlowStageName
                        : "") + " objectives=" + mobs + " zones=" + zones + " cap=" + Application.targetFrameRate + " " + Screen.width + "x" + Screen.height
                + " updateMs=" + (fpsUpdateTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Mathf.Max(1, fpsFrames)).ToString(
                    "F2",
                    System.Globalization.CultureInfo.InvariantCulture)
                + " guiMs=" + (fpsGuiTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Mathf.Max(1, fpsFrames)).ToString(
                    "F2",
                    System.Globalization.CultureInfo.InvariantCulture)
                + " guiCalls=" + (fpsGuiCalls / (float)Mathf.Max(1, fpsFrames)).ToString(
                    "F1",
                    System.Globalization.CultureInfo.InvariantCulture)
                + " pass=" + (GroundPassOff
                    ? "imgui"
                    : "ground") // phase 4.6: per-frame averages of the world draw passes (quads recorded / batches drawn / camera renders)
                + " passQuads=" + (WorldDraw.FrameQuads / (float)Mathf.Max(1, fpsFrames)).ToString(
                    "F0",
                    System.Globalization.CultureInfo.InvariantCulture)
                + " passBatches=" + (WorldDraw.FrameBatches / (float)Mathf.Max(1, fpsFrames)).ToString(
                    "F1",
                    System.Globalization.CultureInfo.InvariantCulture)
                + " passRenders=" + (WorldDraw.FrameRenders / (float)Mathf.Max(1, fpsFrames)).ToString(
                    "F2",
                    System.Globalization.CultureInfo.InvariantCulture));
            WorldDraw.FrameQuads = WorldDraw.FrameBatches = WorldDraw.FrameRenders = WorldDraw.FramePasses = 0;
            fpsWindowStart = now;
            fpsFrames = fpsSlowFrames = 0;
            fpsWorstMs = 0;
            fpsUpdateTicks = fpsGuiTicks = 0;
            fpsGuiCalls = 0;
        }

        void OnGUI()
        {
            // PROJECT RULE: the overlay captures the whole last frame. The legacy pass runs later
            // and would draw live actors over the frozen scene. Update and networking stay live.
            if (D2DStill.CoversScreen) return;

            // Test mode drives the real IMGUI input path, not ChatKey/SendChat directly.
            if (Event.current.type == EventType.Repaint && chatQaKeys.Count > 0 && chatQaPaint)
            {
                chatQaPaint = false;
                var original = Event.current;

                try
                {
                    Event.current = chatQaKeys.Dequeue();
                    DrawAppGui();
                }
                finally
                {
                    Event.current = original;
                }

                return;
            }

            if (Event.current.type == EventType.Repaint)
            {
                chatQaPaint = true;
            }

            long guiStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            fpsGuiCalls++;

            if (Event.current.type == EventType.Repaint && (originalWindowsPreview || skillGallery && IsImportedJob(galleryJob)))
            {
                if (jobPreviewTarget == null || jobPreviewTarget.width != Screen.width || jobPreviewTarget.height != Screen.height)
                {
                    if (jobPreviewTarget != null)
                    {
                        jobPreviewTarget.Release();
                        Destroy(jobPreviewTarget);
                    }

                    jobPreviewTarget = new RenderTexture(Screen.width, Screen.height, 16, RenderTextureFormat.ARGB32);
                }

                var previous = RenderTexture.active;

                try
                {
                    RenderTexture.active = jobPreviewTarget;
                    GL.Clear(true, true, Color.black);
                    DrawAppGui();
                }
                finally
                {
                    RenderTexture.active = previous;
                }

                Graphics.Blit(jobPreviewTarget, previous);
            }
            else
            {
                DrawAppGui();
            }

            UiComposite(ProjectDawn.UI.UiLayer.Hud); // phase 4.9: no-op when DrawSkillHud already placed it this frame
            DrawErgonPlay();
            UiComposite(ProjectDawn.UI.UiLayer.Window); // phase 4.9 uGUI windows (warp portal ...) over the HUD and the IMGUI windows
            if (Event.current.type == EventType.Repaint)
            {
                uiHudWanted = skillHudDrawn; // the uGUI HUD shows on the frames the legacy HUD pass ran
            }

            DrawPortfolioEvidence();
            DrawRoomTravelFade();
            DrawTownArrival();
            UiComposite(ProjectDawn.UI.UiLayer.Top); // phase 4.9 notices / area titles, under the original Esc menu only
            // Move the existing fade to the end of the composite. RaidState returns Complete
            // (not Done), and the window and notice layers used to paint over the fade.
            if (flowMode && flowFade > 0)
            {
                Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, flowFade));
            }
            if (pauseMenu && !ClearCinematicActive)
            {
                DrawSystemMenu(); // 2026-11-20 original Esc menu row (+ 게임설정 = the old 환경 설정 panel)
            }

            {
                long spent = System.Diagnostics.Stopwatch.GetTimestamp() - guiStamp;
                fpsGuiTicks += spent;
                probeGuiTicks += spent;
            }
        }

        void LateUpdate()
        {
            if (fpsUpdateStamp != 0)
            {
                long spent = System.Diagnostics.Stopwatch.GetTimestamp() - fpsUpdateStamp;
                fpsUpdateTicks += spent;
                probeUpdateTicks += spent;
                fpsUpdateStamp = 0;
            }

            UpdateFloorView();
            UpdateUiViews();
        }

        void DrawAppGui()
        {
            skillHudDrawn = false;

            if (!skillWindow || commandWindow || pauseMenu || showHelp)
            {
                draggingSkill = -1;
            }

            if (Event.current.type == EventType.Repaint)
            {
                guiRepaints++;
            }

            GUI.matrix = LetterboxMatrix();
            GUI.color = Color.white;
            ConfigureOriginalSkin();
            // 2026-11-20: the screen stays drawn (inputs disabled) under the original menu dim instead of a flat fill
            GUI.enabled = !pauseMenu && !TownArrivalActive;

            if (AtMatching && flowParty != null)
            {
                DrawMatchingParty();
                DrawMatchingCountdown();
                return;
            }

            if (ClearCinematicActive)
            {
                DrawClearCinematic();
                return;
            }

            if (inGame)
            {
                var hudMatrix = GUI.matrix;

                if (DrawNabelCinematic())
                {
                    GUI.matrix = hudMatrix;
                    DrawMonsterNotices();
                    return;
                }
            } // r9: notices over the phase cinematic
            if (commandWindow)
            {
                if (arena != null)
                {
                    WorldDraw.DrawTexture(new Rect(0, 0, 1280, 800), arena);
                }

                DrawSkillCommands();
                return;
            }

            GUI.enabled = !commandWindow && !pauseMenu && !TownArrivalActive;

            if (Rewards.Draw())
            {
                return;
            }

            if (DrawOriginalWindowsPreview())
            {
                return;
            }

            if (flowMode)
            {
                var flowGui = DrawFlow();

                if (flowGui == ProjectDawn.App.GuiResult.Complete)
                {
                    return; // RaidState drew the raid layers itself (DrawRaidLayers)
                }

                if (flowGui != ProjectDawn.App.GuiResult.Pass)
                {
                    DrawChat();
                    DrawSkillCommands();
                    return;
                }
            }

            DrawRaidLayers(); // raid / offline / direct modes (RaidDemoApp.RaidFrame.cs)
        }

        // v140 (user 2026-11-12, fullscreen 16:9: "그림이 화면 밖으로 삐져나감", "나벨 컨텐츠 전체적으로"): the battle view is laid out in the
        //  1280 x 800 frame (DrawAppGui letterboxes it); what the world draws past that frame -- 2500 px laser warnings, far cubes, the zoomed
        //  Nabel field -- is covered by black pillar / letter bars instead of spilling into the screen margins. 16:10 windows have no margin.
        // Phase 4.9 fix (user 2026-12-06, fullscreen 2560x1440: the party frame was cut at the left edge of the game image): the uGUI layers
        //  are screen-sized and anchor to the screen edges, so the bars must lie UNDER them. The HUD layer composites inside DrawGame
        //  (DrawSkillHud -> UiSkillHud), which draws the bars just before it (frameBarsPending); the call after DrawGame is then a no-op.
        //  The world itself stays in the 1280 x 800 frame (v140: what it draws past the frame is hidden by the bars).
        // 2026-12-06 16:9 camera (RaidDemoApp.ViewFrame.cs, Research/camera-169-20261206/design.md): the world now fills a wider window
        //  (more map left and right, cameras clamped to the map), so the pillar bars only cover what lies outside the floor's map pictures
        //  this frame -- nothing at 16:9; an ultra-wide window past a map's width keeps them there. A frame without a floor (cinematic paths
        //  inside DrawGame) keeps the old 1280 x 800 frame bars. Windows narrower than 16:10 keep the top / bottom bars.
        bool frameBarsPending;
        int frameBarsFrame = -1;

        void DrawFrameBars()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (frameBarsFrame == Time.frameCount)
            {
                return;
            }

            frameBarsFrame = Time.frameCount;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * scale) * .5f, oy = (Screen.height - 800 * scale) * .5f;
            float x0 = ox, x1 = Screen.width - ox, m0, m1;

            if (FloorSpanOnScreen(out m0, out m1))
            {
                x0 = m0;
                x1 = m1;
            }

            if (CinemaCoverThisFrame)
            {
                x0 = 0;
                x1 = Screen.width;
            } // a full-screen cinematic picture scaled to the window (RaidDemoApp.ViewFrame.cs CinemaCoverMatrix)
            float left = x0, right = Screen.width - x1;

            if (left < .5f && right < .5f && oy < .5f)
            {
                return;
            }

            Matrix4x4 saved = GUI.matrix;
            Color tint = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;

            if (left >= .5f)
            {
                Fill(new Rect(0, 0, left, Screen.height), Color.black);
            }

            if (right >= .5f)
            {
                Fill(new Rect(x1, 0, right, Screen.height), Color.black);
            }

            if (oy >= .5f)
            {
                Fill(new Rect(0, 0, Screen.width, oy), Color.black);
                Fill(new Rect(0, Screen.height - oy, Screen.width, oy), Color.black);
            }

            GUI.matrix = saved;
            GUI.color = tint;
        }

        void DrawMenu()
        {
            Fill(new Rect(0, 0, 1280, 800), new Color(0, .015f, .035f, .22f));
            Sprite("boss1", "idle", new Vector2(945, 620), 1.38f, -1, Time.unscaledTime, Color.white);
            TintTexture(disc, new Rect(662, 620, 100, 20), new Color(0, 0, 0, .55f));
            Art menuPlayer;
            Clip menuIdle = null;

            if (art.TryGetValue("player", out menuPlayer))
            {
                foreach (Clip clip in menuPlayer.clips)
                {
                    if (clip.name == "idle")
                    {
                        menuIdle = clip;
                    }
                }
            }

            DrawAvatar(
                localLook,
                menuIdle != null ? RaidMotion.Frame(menuIdle.frames, menuIdle.fps, menuIdle.durations, Time.unscaledTime, false) : 39,
                new Vector2(712, 630),
                1.6f,
                1,
                Color.white);
            Label(new Rect(76, 95, 700, 30), "DNF  /  RAID RECONSTRUCTION", 17, gold);
            Label(new Rect(70, 139, 740, 90), "폭룡왕 바칼", 64, Color.white, true);
            Label(new Rect(77, 236, 700, 42), "성전에서 함께하는 네 명의 도전자", 24, new Color(.8f, .83f, .86f));
            Fill(new Rect(78, 307, 55, 3), gold);
            Label(
                new Rect(77, 332, 560, 68),
                "버서커로 도전하세요. 나무위키 기준 스킬 19종과 1·2·3차 각성기.\n6가지 패턴 · 2단계 전투 · 스킬창(K) · 인벤토리(I)",
                18,
                new Color(.75f, .79f, .84f));

            if (Button(new Rect(78, 438, 246, 56), "혼자 도전", true))
            {
                Begin(NetworkRole.Offline);
            }

            if (Button(new Rect(336, 438, 246, 56), "4인 서버 매칭"))
            {
                BeginDawn();
            }

            Label(new Rect(80, 514, 60, 32), "주소", 16, Color.white);
            hostAddress = GUI.TextField(
                new Rect(136, 510, 195, 38),
                hostAddress,
                80,
                Style(17, Color.white, false, TextAnchor.MiddleLeft, true));
            Label(new Rect(348, 514, 55, 32), "포트", 16, Color.white);
            portText = GUI.TextField(new Rect(400, 510, 92, 38), portText, 5, Style(17, Color.white, false, TextAnchor.MiddleLeft, true));

            if (Button(new Rect(78, 565, 504, 49), "서버에 접속하고 4인 매칭"))
            {
                BeginDawn();
            }

            if (Button(new Rect(78, 630, 350, 36), (practice ? "[ON]  " : "[OFF]  ") + "혼자 연습 무적", practice))
            {
                practice = !practice;
            }

            if (Button(new Rect(78, 698, 180, 38), "조작 안내  F1"))
            {
                showHelp = true;
            }

            if (Button(new Rect(270, 698, 180, 38), "종료"))
            {
                QuitWithEvidence();
            }

            if (Button(new Rect(462, 698, 160, 38), "인벤토리  I"))
            {
                inventoryWindow = true;
                skillWindow = false;
            }

            if (Button(new Rect(634, 698, 140, 38), "스킬  K"))
            {
                skillWindow = true;
                inventoryWindow = false;
            }

            Label(
                new Rect(80, 753, 1070, 28),
                string.IsNullOrEmpty(message) ? "PROJECT DAWN × BERSERKER     |     4인 협동 · 방장 계산 · 서버 확정" : message,
                13,
                string.IsNullOrEmpty(message) ? Color.gray : gold);
        }

        float pathScreenY = 32, pathScreenOffset;
        int pathProjectionFrame = -1;

        // The source path floor occupies much more vertical depth than the normal
        // arena view. One shared projection keeps actors, markers and hit warnings
        // aligned; only presentation changes, never simulation positions or areas.
        float WorldScreenY
        {
            get
            {
                if (pathProjectionFrame != Time.frameCount)
                {
                    pathProjectionFrame = Time.frameCount;
                    bool path = sim != null
                        && sim.IsNabel
                        && sim.NabelMechanicKind == 9
                        && !sim.AnimaRoomActive; // v128: the 1:1 room keeps the normal projection
                    pathScreenY = Mathf.MoveTowards(pathScreenY, path ? 64 : 32, 160 * Time.unscaledDeltaTime);
                    pathScreenOffset = Mathf.MoveTowards(pathScreenOffset, path ? 105 : 0, 525 * Time.unscaledDeltaTime);
                }

                return pathScreenY;
            }
        }

        Vector2 ScreenPoint(Vector2 position)
        {
            return new Vector2(640 + position.x * 56, 565 - position.y * WorldScreenY - pathScreenOffset) + DawnShake();
        }

        readonly List<PlayerState> drawOrder = new List<PlayerState>(4);
        static readonly Comparison<PlayerState> depthOrder = (a, b) => b.Position.y.CompareTo(a.Position.y);

        void DrawGameFrame()
        {
            if (galleryOriginalDraws && Event.current.type == EventType.Repaint)
            {
                galleryDraws.Clear();
            }

            if (recordFour && Event.current.type == EventType.Repaint)
            {
                recordCutActor = recordCutSkill = -1;
                recordCutAge = 0;
            }

            QaPeriodicCapture(); // 2026-12-06 16:9 round 2 QA only (PROJECT_DAWN_QA_SHOT_EVERY, default off; RaidDemoApp.ViewFrame.cs)
            if ((encounterReview || sim.IntroActive) && DrawBakalEncounter(BakalIntroSeconds))
            {
                DrawBakalFade(); // v72: the Bakal dungeon fades in from the dungeon move
                DrawSkillHud(sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)]);
                return;
            }

            if (DrawBakalPhaseTwo())
            {
                DrawSkillHud(sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)]);
                return;
            }

            var battleView = GUI.matrix;
            ultimateBattleView = battleView; // buff cut-ins are placed in this screen space (RaidDemoApp.UltimateCutscene.cs)
            ApplyRoomPan(); // 2026-12-06 16:9 round 2: a fixed-camera room pans inside its map picture's original-art extent, no zoom (RaidDemoApp.ViewFrame.cs)
            if (sim.IsNabel)
            {
                ApplyNabelCamera(NabelCombatZoom);
            }
            else if (sim.InDragonBossRoom)
            {
                ApplySkasaCamera(); // 2026-11-20 Skasa's 3136 px map (RaidDemoApp.BakalSkasa.cs)
            }
            else if (sim.IsTraining)
            {
                GUI.matrix = TrainingCameraMatrix(GUI.matrix); // 2026-12-08 수련의 방: the 680 px picture fills the frame (RaidDemoApp.TrainingRoom.cs)
            }
            else if (sim.IsErgon)
            {
                GUI.matrix = ErgonCameraMatrix(GUI.matrix); // 2026-12-11 깨어난 숲 (극): follow camera (Bosses/Ergon/ErgonPresenter.cs)
            }

            // Phase 4.6: the ground band (everything between the backdrop and the actors) is recorded by the world draw pass and drawn by GameObjects
            //  the moment it ends (RaidDemoApp.GroundPass.cs); every picture call in it goes through WorldDraw. finally: a throw must not leave the funnels redirected.
            long bandStart = FrameCosts ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            BeginWarningLayers();
            GroundBandBegin();

            try
            {
                DrawRoomFloor();
                DrawHismarDropWall(battleView);
                BossViews.RoomGround(); // phase 5 boss slot (Bakal: 2026-11-20 the dragons' ground parts)
                DrawImportedWorldObjects(false);
                BossViews.GroundFloor(); // phase 5 boss slot (Eldir: v133b shockfield floor + ring, under the actors)
                using (FxSlow())
                {
                    BossViews.GroundEffects();
                } // phase 5 boss slot: Eldir, the prototype (5j), Anima phase 2 (5h) -- the legacy order // 2026-12-03 effect passes play at EffectPlaybackRate (RaidDemoApp.EffectPlayback.cs) // v135 Eldir structures: BOTTOM parts and SIMPLE WARNINGs (v194 the prototype's Normal_Slash)
                using (FxSlow())
                {
                    BossViews.GroundObjects(); // phase 5 boss slot (Bakal) // 2026-12-07 Bakal BOTTOM-layer objects (fire sea / fire floors / fever fields) under the actors (RaidDemoApp.BakalObjects.cs)
                }

                // Ground telegraphs are drawn before actors; depth order follows arena Y.
                foreach (AttackZone zone in sim.Zones)
                {
                    if (zone.Age >= 0 && zone.RoomId == ViewedRoom && !(!zone.FromPlayer && zone.Age < zone.Telegraph))
                    {
                        using (FxSlow())
                        {
                            DrawZone(zone); // 2026-12-03 zone effects at EffectPlaybackRate (warning gauges are not drawn through DrawEffect)
                        }
                    }
                }
            }
            finally
            {
                GroundBandEnd();
            }
            if (sim.IsErgon) RenderErgonFields();

            if (FrameCosts) FinishBand(ref bandStart, ref groundTicks);
            var order = drawOrder;
            if (LegacyFrameGui)
                order = sim.Players.FindAll(p => !p.Departed && p.RoomId == ViewedRoom && !sim.HismarPitHidden(p));
            else
            {
                order.Clear();
                foreach (var player in sim.Players)
                    if (!player.Departed && player.RoomId == ViewedRoom && !sim.HismarPitHidden(player))
                        order.Add(player);
            }
            order.Sort(depthOrder);
            // Phase 4.7: the actor band (players, bosses, summons, Eldir structures, y-sorted, with their own effects) is recorded by the actor pass:
            //  every picture becomes a PartView of the ActorView drawing it, drawn the moment the band ends (RaidDemoApp.ActorPass.cs). finally: as 4.6.
            ActorBandBegin();

            try
            {
                bool bossDrawn = ViewedRoom != sim.BossRoomId;
                bool banBossDrawn = !NabelView.NabelBanViewing;
                float banBossY = banBossDrawn ? 0f : NabelView.NabelBanBossWorldY(); // v94 side-map Nabel, sorted like the boss
                foregroundSkillFeet.Clear();
                BeginJobSummons();
                BossViews.BeginActors(); // phase 5 boss slot (Eldir: v135 structure bodies sorted with the actors)
                foreach (PlayerState p in order)
                {
                    if (!bossDrawn && sim.Boss.Position.y >= p.Position.y)
                    {
                        BossViews.ActorsTo(sim.Boss.Position.y);
                        DrawJobSummonsTo(sim.Boss.Position.y);
                        DrawBossActor();
                        bossDrawn = true;
                    }

                    if (!banBossDrawn && banBossY >= p.Position.y)
                    {
                        using (ActorPass.Actor(ActorKind.Boss, 1))
                        {
                            NabelView.DrawNabelBanBoss();
                        }

                        banBossDrawn = true;
                    }

                    BossViews.ActorsTo(p.Position.y);
                    DrawJobSummonsTo(p.Position.y);
                    using (ActorCharacter(p))
                    using (ActorPass.Group(PartGroup.Status))
                    {
                        BossViews.PlayerShields(
                            p,
                            false); // phase 5 boss slot (Anima) // v133c shields wrap the body: back layer behind the player
                    }

                    NabelView.DrawNabelBanPlayer(p);
                    using (ActorCharacter(p))
                    using (ActorPass.Group(PartGroup.Status))
                    {
                        BossViews.PlayerShields(p, true);
                    }
                }

                if (!bossDrawn)
                {
                    BossViews.ActorsTo(sim.Boss.Position.y);
                    DrawJobSummonsTo(sim.Boss.Position.y);
                    DrawBossActor();
                }

                if (!banBossDrawn)
                {
                    using (ActorPass.Actor(ActorKind.Boss, 1))
                    {
                        NabelView.DrawNabelBanBoss();
                    }
                }

                DrawJobSummonsTo(float.MinValue);
                BossViews.ActorsTo(float.MinValue);
            }
            finally
            {
                ActorBandEnd();
                if (FrameCosts) FinishBand(ref bandStart, ref actorTicks);
            }

            // Phase 4.8: the cover band (layer 4: covers, front / pattern effects, warnings, hit effects, cut-ins, world and screen overlays, up to the
            //  HUD) is recorded by the cover pass, each stretch under its section (CoverSections), and drawn the moment it ends (RaidDemoApp.CoverPass.cs).
            //  finally: as 4.6.
            CoverBandBegin();

            try
            {
                using (Cover(CoverSections.Covers))
                {
                    using (FxSlow())
                    {
                        BossViews.CoverEffects();
                    } // phase 5 boss slot: Eldir, the prototype (5j), Anima phase 2 (5h) -- the legacy order // v214 Anima phase 2 opening / low 0-2 (RaidDemoApp.Anima2Low.cs)
                      // (above) v135 the rest of the bodies, then COVER parts (v194 Normal_Slash)
                    DrawImportedWorldObjects(true);
                }
                using (Cover(CoverSections.SkillEffects))
                {
                    DrawNormalWaves();

                    // Berserker skill effects cover world actors; Muse keeps its existing passes.
                    foreach (var actor in order)
                    {
                        Vector2 effectFoot;

                        if (foregroundSkillFeet.TryGetValue(actor.Id, out effectFoot))
                        {
                            DrawSkillTracks(actor, effectFoot, false, true);
                        }
                    }

                    // 2026-12-10 Muse VP2 stage / session / camera flash and the boss's CONFUSE (RaidDemoApp.MuseVp.cs)
                    foreach (var mp in sim.Players)
                    {
                        DrawMuseVpFront(mp);
                    }

                    DrawBossConfuse();

                    foreach (var zone in sim.Zones)
                    {
                        if (zone.FromPlayer && zone.RoomId == ViewedRoom && zone.Skill == (int)SkillId.GoreCross && zone.Age >= zone.Telegraph && zone.Age <= zone.Telegraph + zone.ActiveTime
                                        && !PcScripted(
                                            PlayerById(zone.OwnerId),
                                            SkillId.GoreCross)) // v138 the PC cast draws its original gorecross.obj instead
                        {
                            DrawPlayerZoneEffect(zone, ScreenPoint(zone.Center), true);
                        }
                    }
                }
                using (Cover(CoverSections.PatternEffects))
                {
                    foreach (var zone in sim.Zones)
                    {
                        if (zone.RoomId == ViewedRoom
                            && zone.Age >= 0
                            && (zone.Tag == "DawnMeteorImpact" || zone.Tag == "RoomMeteorImpact" || zone.Tag == BakalBodyRules.Brand1Tag))
                        {
                            using (FxSlow())
                            {
                                DrawDawnMeteor(zone, ScreenPoint(zone.Center));
                            }
                        }
                    }

                    foreach (AttackZone zone in sim.Zones)
                    {
                        if (zone.Tag != null
                            && (zone.Tag.StartsWith("Skasa", StringComparison.Ordinal) || zone.Tag.StartsWith(
                                "Hismar",
                                StringComparison.Ordinal) || zone.Tag.StartsWith(
                                "Spirazzi",
                                StringComparison.Ordinal)))
                        {
                            continue; // 2026-11-20 the dragons (round 10: + Hismar / Spirazzi)
                        }

                        if ((sim.IsNabel && zone.Tag != null && (zone.Tag.StartsWith("Nabel") || zone.Tag.StartsWith(
                            "AnimaWl",
                            StringComparison.Ordinal) || Anima2ZoneTag(zone.Tag)))
                            || zone.RoomId != ViewedRoom
                            || zone.Tag == "DawnMeteorImpact"
                            || zone.Tag == "RoomMeteorImpact"
                            || zone.Tag == "RoomBurn")
                        {
                            continue;
                        }

                        bool patternFxDone;
                        using (FxSlow())
                        {
                            patternFxDone = BossViews.PatternZone(zone); // phase 5 boss slot (Bakal: vfx details, then pattern effects)
                        }

                        if (patternFxDone)
                        {
                            continue;
                        }

                        if (zone.FromPlayer
                            || zone.GroundOnly
                            || zone.Age < zone.Telegraph
                            || zone.Age > zone.Telegraph + zone.ActiveTime + .25f)
                        {
                            continue;
                        }

                        Vector2 point = ScreenPoint(zone.Center);

                        if (zone.Shape == ZoneShape.Circle)
                        {
                            Sprite(
                                "boss_firepole",
                                "play",
                                point,
                                Mathf.Min(.8f, zone.Radius * .32f),
                                1,
                                zone.Age - zone.Telegraph,
                                new Color(1, 1, 1, .85f));
                        }
                        else if (zone.Shape == ZoneShape.Box)
                        {
                            for (int i = -2; i <= 2; i++)
                            {
                                Sprite(
                                    "boss_breath",
                                    "play",
                                    point + new Vector2(i * zone.HalfSize.x * 24, -30),
                                    .8f,
                                    1,
                                    zone.Age - zone.Telegraph + i * .04f,
                                    new Color(1, 1, 1, .8f));
                            }
                        }
                    }

                    using (FxSlow())
                    {
                        BossViews.PatternOver(); // phase 5 boss slot (Bakal: 2026-11-20 Skasa's explosions)
                    }
                }
                using (Cover(CoverSections.Monsters))
                {
                    DrawBakalPreludeWorld(); // v72: mob dungeon monsters stay visible above skill VFX (user)
                    using (FxSlow())
                    {
                        DrawMobDeathBursts(); // v96 swarm: killed mobs burst
                    }
                }
                using (Cover(CoverSections.NabelEffects))
                {
                    BossViews.RaidEffects(); // phase 5 boss slot (Nabel: v75 phase-2 fire, incoming_second COVER, phase-1 spears, the fire mains, the parrying checker, banish rooms, clear spheres)
                }
                using (Cover(CoverSections.Warnings))
                {
                    // Draw pending danger warnings once, above skill VFX; timing/geometry stay authoritative.
                    BossViews.Warnings(); // phase 5 boss slot (Bakal: 2026-11-30 original action SIMPLE WARNINGs, then the passive objects at the effect rate; their BOTTOM-layer pictures are in the ground band)
                    foreach (var zone in sim.Zones)
                    {
                        if (!zone.FromPlayer && zone.RoomId == ViewedRoom && zone.Age >= 0 && zone.Age < zone.Telegraph)
                        {
                            using (FxSlow())
                            {
                                DrawZone(zone);
                            }
                        }
                    }

                    BossViews.WarningsOver();
                    FinishWarningLayers(); // phase 5 boss slot (Anima: v131 cube change flashes / recall bursts that outlive their zones, then the source slashes)
                }
                using (Cover(CoverSections.Contacts))
                {
                    DrawPersonalContacts();
                }

                using (Cover(CoverSections.RoomDanger))
                {
                    DrawMeteorRoomDanger();
                }

                using (Cover(CoverSections.HitEffects))
                {
                    foreach (CombatEvent ev in sim.Events)
                    {
                        if (ev.RoomId == ViewedRoom)
                        {
                            using (FxSlow())
                            {
                                DrawEvent(ev); // 2026-12-03 hit / heal / parry effects
                            }
                        }
                    }

                    using (FxSlow())
                    {
                        DrawPredictedHits(); // v73 own hits pre-shown
                    }

                    DrawHitSyncOverlay(); // 2026-12-01 debug only (F2 / --trace-hit-sync): names the enemy area that hit the local player
                }
                GUI.matrix = battleView;
                NabelView.DrawNabelOverlay(); // sections inside (RaidDemoApp.Nabel.cs): its HUD parts stay IMGUI in their place (WorldDraw.Imgui)
                                              // 2026-12-07: skill cut-ins and raid-buff illustrations last in the band, above every world picture (the Nabel corridor mobs of
                                              //  NabelView.DrawNabelOverlay were drawn over them); the original draws them in the UI layer over the field. The HUD still comes after.
                GUI.matrix = battleView;
                using (Cover(CoverSections.CutIns))
                {
                    DrawAwakeningCut();
                }
            }
            finally
            {
                CoverBandEnd();
                if (FrameCosts) FinishBand(ref bandStart, ref coverTicks);
            }

            DrawNabelScreenBlur(); // v115 source radial blur over the map, under the HUD (GrabPass of what is drawn: after the cover band, old path)
            DrawHud();
            DrawNabelCinemaScope();
            DrawAllianceProgressHud();
            DrawRoomOverlay();
            BakalView.DrawBakalFlightHint();
            DrawMusePerformanceHud();
            DrawBakalPreludeHud();
            DrawBakalFade();
            NabelView.DrawNabelP1IncomingScreen();
            DrawMonsterNotices();
            DrawNabelStageBanner();
            DrawInterfereGlitch();
            DrawNabelGateDialog();
            DrawRaidBuffHud();
            DrawBakalBuffHud();
            // PROJECT RULE: the route HUD lazily registers every dragon texture.
            if (!streamActive || !sim.IsTraining) DrawBakalRouteNotices();
            BossViews.PatternHud();
            DrawBakalBoardHud();
            DrawNabelBoardHud(); // v71 battlefield board sits above every HUD layer
            if (FrameCosts) FinishBand(ref bandStart, ref hudTicks);
            if (ClearCinematicActive)
            {
                return;
            }

            if (showcase)
            {
                Label(new Rect(24, 135, 1100, 25), "자동 회피 시연 · 연습 무적 OFF · 패턴/2페이즈 시연 호출", 13, Color.white);
            }

            if (net.Role != NetworkRole.Offline && !net.Connected)
            {
                Panel(new Rect(365, 250, 550, 190));
                Label(
                    new Rect(380, 273, 520, 36),
                    net.IsDawn ? "4인 협동 매칭" : net.Role == NetworkRole.Host ? "함께할 도전자를 기다립니다" : "호스트에 연결 중",
                    25,
                    Color.white,
                    true,
                    TextAnchor.MiddleCenter);
                Label(
                    new Rect(390, 320, 500, 54),
                    net.Status + (net.IsDawn ? "\n네 명 모두 준비되면 시작합니다" : "\nUDP " + portText),
                    15,
                    cyan,
                    false,
                    TextAnchor.MiddleCenter);

                if (Button(new Rect(520, 385, 240, 38), "로비로 돌아가기"))
                {
                    ReturnMenu();
                }
            }
            else if (sim.Mode == EncounterMode.Victory || sim.Mode == EncounterMode.Defeat)
            {
                DrawEnd();
            }

            DrawSkillGallery();
        }

        void DrawBoss()
        {
            if (NabelView.DrawNabelBoss() || sim.BakalPrelude || BossViews.BossActor())
            {
                return; // phase 5 boss slot (Bakal: a dragon in its boss room)
            }

            if (!sim.IsNabel && sim.BakalRouteEnabled && !sim.BakalBossHere)
            {
                return; // 2026-11-20: Bakal waits off-screen while the party is elsewhere
            }

            if (!sim.IsNabel && sim.BakalMainHidden)
            {
                return; // 2026-12-01: Bakal off the map (PumpPattern_2 / FeverTime_1_5_Wait: MAP 5000)
            }

            BossState b = sim.Boss;
            Vector2 p = ScreenPoint(b.Position);
            OriginalWorld("world_actor_shadow", p, 1.5f, 0, Color.white);

            if (BossViews.MainBody(p))
            {
                if (showBoxes && !sim.BossUntargetable)
                {
                    DrawHurtbox(p, sim.CurrentBossHurtboxHalfSize, gold);
                }

                return;
            } // phase 5 boss slot (Bakal: 2026-11-30 original action ANIs, then the pattern bodies)
            if (DrawStompBoss(p))
            {
                if (showBoxes)
                {
                    DrawHurtbox(p, sim.CurrentBossHurtboxHalfSize, gold);
                }

                return;
            }

            bool attacking = b.ActionDuration > 0 && b.ActionElapsed < b.ActionDuration;
            string clip = b.Hp <= 0
                ? "death"
                : b.StaggerTime > 0
                    ? "hurt"
                    : b.TransitionTime > 0 ? "cast" : attacking ? "attack" : sim.TickIndex < sim.BossMoveUntil ? "walk" : "idle";
            PlayerState target = null;

            foreach (PlayerState candidate in sim.Players)
            {
                if (candidate.RoomId == sim.BossRoomId
                    && candidate.Hp > 0
                    && (target == null || (candidate.Position - b.Position).sqrMagnitude < (target.Position - b.Position).sqrMagnitude))
                {
                    target = candidate;
                }
            }

            // Hysteresis: turn only once the target is clearly on the other side, so a player standing
            // on the boss's x line does not flip the sprite every frame.
            if (target != null && Mathf.Abs(target.Position.x - b.Position.x) > .35f)
            {
                bossFacing = target.Position.x > b.Position.x ? 1 : -1;
            }

            var charge = sim.Zones.Find(z => z.Tag == "BossCharge");

            if (charge != null && Mathf.Abs(charge.Velocity.x) > .01f)
            {
                bossFacing = charge.Velocity.x > 0 ? 1 : -1;
            }

            int facing = bossFacing;
            string actor = b.Phase == 2 ? "boss2" : "boss1";
            float time = clip == "attack" ? Mathf.Min(
                1,
                (b.ActionElapsed + PresentationExtrapolation()) / b.ActionDuration) * ClipDuration(actor, clip)
                : clip == "cast" ? (1.2f - b.TransitionTime) / 1.2f * ClipDuration(actor, clip) : AnimationTime(-1, clip + b.Phase, 0);
            Sprite(
                actor,
                clip,
                p,
                b.Phase == 2 ? .66f * 2f : 1.04f * 1.45f,
                facing,
                time,
                BossContactTint(),
                clip == "death" || clip == "attack" || clip == "cast" || clip == "hurt");

            if (showBoxes)
            {
                DrawHurtbox(p, sim.CurrentBossHurtboxHalfSize, gold);
            }
        }

        // Phase 4.7: inside the actor band every picture of a player goes to its CharacterView (ActorPass.Character), each part to its group
        //  (avatar, weapon, back / front effects, job state, ...): RaidDemoApp.ActorPass.cs. Outside the band (town, cut-ins) the scopes do nothing.
        void DrawPlayer(PlayerState p)
        {
            using (ActorCharacter(p))
            {
                DrawPlayerActor(p);
            }
        }

        void DrawPlayerActor(PlayerState p)
        {
            using (ActorPass.JobState(JobStateNenIllusion))
            {
                DrawNenIllusion(p); // 2026-12-03 환영폭쇄 standing illusion (the caster's avatar, kensinbody ANIs)
            }

            using (ActorPass.JobState(JobStateNenVpClone))
            {
                DrawNenVpClones(p); // 2026-12-10 섬광환격 VP2 / 광룡십삼장 VP2 clones (RaidDemoApp.NenIllusionBody.cs)
            }

            using (ActorPass.JobState(JobStateMuseVp))
            {
                DrawMuseVpBack(p); // 2026-12-10 드랍 더 비트 VP2 stage back layers (RaidDemoApp.MuseVp.cs)
            }

            PlayerState physical = p;
            p = PartyHurtPose(PersonalVisualPose(p));
            Vector2 displayed;

            if (!displayPositions.TryGetValue(p.Id, out displayed))
            {
                displayed = p.Position;
            }

            Vector2 pos = ScreenPoint(displayed) + PartyHurtOffset(p.Id);
            ActorPass.Foot(pos);
            var my = ActorPass.CurrentCharacter as MyCharacterView;

            if (my != null)
            {
                my.ShowPrediction(physical.ActionElapsed, p.ActionElapsed);
            }

            Color color = new[] { cyan, new Color(.72f, .59f, 1), new Color(.5f, 1, .65f), new Color(1, .65f, .45f) }[p.Id % 4];
            bool darkHidden = p.Job == CharacterJob.FemaleDarkTemplar && p.RestoredDarkHideUntil > sim.TickIndex &&
                p.RestoredDarkHideRoom == p.RoomId &&
                ((int)p.ActiveSkill != p.RestoredDarkHideSkill || p.ActionDuration <= 0 || p.ActionElapsed >= .240f);

            if (darkHidden)
            {
                using var hideScope = ActorPass.JobState(JobStateDarkHide);
                float hideAge = 1.5f - (p.RestoredDarkHideUntil - sim.TickIndex) * RaidSimulation.FixedStep - .24f;

                // 2026-12-01: the live hiding loop (body motion 0xba ATShadowHidingBottomLoop_00.ani + .als, "@hide/loop") replaces the
                //  2024 replay capture whenever the effect data holds it (RaidDemoApp.PlayableJobEffects.DrawDarkHideLoop)
                if (!DrawDarkHideLoop(p, hideAge, pos))
                {
                    DrawRecordedPlayerState("darktemplar_60@hidden", hideAge, pos, p, false);
                    DrawRecordedPlayerState("darktemplar_60@hidden", hideAge, pos, p, true);
                }

                return;
            }

            using (ActorPass.JobState(JobStateElemental))
            {
                DrawElementalStates(p, pos, false);
            }

            bool sheltered = p.RestoredDarkMirrorCharges > 0 && p.RestoredDarkMirrorUntil > sim.TickIndex;
            float shelterAge = 12f - (p.RestoredDarkMirrorUntil - sim.TickIndex) * RaidSimulation.FixedStep;

            if (sheltered)
            {
                using (ActorPass.JobState(JobStateDarkShelter))
                {
                    DrawRecordedPlayerState("darktemplar_69@shelter", shelterAge, pos, p, false);
                }
            }

            using (ActorPass.Group(PartGroup.Shadow))
            {
                OriginalWorld("world_actor_shadow", pos, .4f, 0, Color.white);
                TintTexture(ring, new Rect(pos.x - 25, pos.y - 8, 50, 16), color);
            }
            using (ActorPass.Group(PartGroup.BackFx))
            {
                DrawUltimateBuffVideo(p, pos); // 2026-11-30 original buff cut-in video, behind the caster
            }

            float until;
            bool walking = walkingUntil.TryGetValue(p.Id, out until) && until > WalkClock;
            RaidMotion.Pose pose = RaidMotion.Player(p, walking, 0, PresentationExtrapolation());

            if (p.Job == CharacterJob.Berserker && p.Hp > 0 && NabelGuard.InStance(p.Guard, sim.TickIndex))
            {
                pose = new RaidMotion.Pose("nabel_guard", 0, true, p.Facing);
            }

            if (pose.Clip == "idle"
                || pose.Clip == "walk"
                || pose.Clip == "run"
                || pose.Clip == "hurt"
                || pose.Clip == "death"
                || pose.Clip == "muse_idle"
                || pose.Clip == "muse_walk"
                || pose.Clip == "muse_run"
                || pose.Clip == "muse_hurt"
                || pose.Clip == "muse_death")
            {
                pose.Time = AnimationTime(p.Id, pose.Clip, 0);
            }

            // Walk / run body clips play their source cadence (Move.ani / Dash.ani DELAY 100 ms), scaled only by the move-speed stat.
            if (pose.Clip == "walk" || pose.Clip == "run" || pose.Clip == "muse_walk" || pose.Clip == "muse_run")
            {
                pose.Time *= p.MoveSpeedScale;
            }

            // No strobe for invulnerability (it read as flicker during dodges and awakenings); only the dodge
            // itself gets a steady light tint.
            Color tint = p.DashTime > 0 ? new Color(.8f, .93f, 1f, .85f) : Color.white;
            tint = PartyHurtTint(p.Id, tint);

            if (p.Hp <= 0)
            {
                tint = new Color(.5f, .5f, .55f, .65f);
            }

            float height;

            if (!displayHeights.TryGetValue(p.Id, out height))
            {
                height = p.JumpHeight;
            }

            Vector2 foot = pos - new Vector2(
                0,
                Mathf.Max(
                    height,
                    RaidSimulation.SkillElevation(
                        physical,
                        PresentationExtrapolation() + physical.ActionPresentationLead)) * 65 + AnimaGrabLiftPixels(p.Id));
            // Register the torso at the fixed crystal X. Flipping the asymmetric
            // sprite must not move the server hit point across a thin beam.
            if (sim.ErgonP3HasCrystal(physical) && p.Job == CharacterJob.Berserker)
            {
                float pivot = pose.Clip == "run" ? -2f : pose.Clip == "walk" ? 20f :
                    pose.Clip == "idle" || pose.Clip.StartsWith("jump_", StringComparison.Ordinal) ? 16f : 0f;
                p3BodyPivots.TryGetValue(p.Id, out var correction);
                foot.x += correction.Step(Time.frameCount, Time.unscaledDeltaTime, pivot * pose.Facing);
                p3BodyPivots[p.Id] = correction;
            }
            if (p.Hp > 0 && HismarDescent(out float elapsedDrop, out float sinceLand))
            {
                float duration = (HismarP2Rules.ShiftLandMs - HismarP2Rules.ShiftMapMs) * .001f;
                foot = pos - Vector2.up * DropOffset(elapsedDrop / duration, Mathf.Clamp(pos.y - 255f, 80f, 258f));
                pose = DescentPose(p, elapsedDrop, sinceLand);
            }
            Matrix4x4 grabKeep = GUI.matrix;
            BossViews.PlayerPose(
                p.Id,
                foot); // phase 5 boss slot (Bakal) // round 22: dragon grab [ROTATE] tilt (RaidDemoApp.BakalRound22.cs)
            using (ActorPass.JobState(JobStateElemental))
            {
                DrawElementStateTracks(p, foot, false); // 2026-12-01 Elemental Chain marks / Mighty Rune ANIs behind the body
            }

            using (ActorPass.Group(PartGroup.Weapon))
            {
                DrawOverkillSword(p, foot, tint);
            }

            using (ActorPass.Group(PartGroup.BackFx))
            {
                DrawActionEffects(p, foot, true);
            }

            using (ActorPass.Group(PartGroup.BackFx))
            {
                // 2026-12-11 aura / title: town and inventory only (user), not drawn in the raid (RaidDemoApp.ReferenceLook.cs)
                Matrix4x4 petKeep = GUI.matrix;
                GUI.matrix = grabKeep; // the creature stands on the ground beside the owner: not inside the owner's grab tilt
                DrawReferenceCreature(p, displayed, pose.Facing, false); // 2026-12-11 worn creature behind / level with the owner
                GUI.matrix = petKeep;
            }

            var character = ActorPass.CurrentCharacter;
            int bodyFrame = -1;
            using (ActorPass.Group(PartGroup.Avatar))
            {
                if (IsImportedJob(p.Job))
                {
                    DrawImportedPlayer(p, pose, foot, tint);
                }
                else if (p.Job == CharacterJob.Muse)
                {
                    DrawMuse(p, pose, foot, 1.15f, tint);
                }
                else if (!DrawTransformation(p, foot, tint)
                    && !DrawBerserkerPcSkill(p, foot, tint, pose.Facing)) // v137 PC original skills first
                {
                    // PC avatar with the Art (PC) body frame of the pose; Blood Sword replaces the avatar weapon with the Art bk.bloodSword layer.
                    float weaponAge = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;
                    bool bloodSword = HasBloodSword(p, weaponAge);
                    bodyFrame = PlayerFrame(pose);
                    DrawFrenzyTrail(p, foot, pose.Facing, true);
                    DrawAvatar(
                        LookOf(p),
                        bodyFrame,
                        foot + new Vector2(RaidMotion.BodyClipOffsetX(pose.Clip) * 1.15f * pose.Facing, 0f),
                        1.15f,
                        pose.Facing,
                        tint,
                        !bloodSword && RaidFrenzy.SwordVisible(p),
                        bloodSword);
                    DrawFrenzyTrail(p, foot, pose.Facing, false);
                    using (ActorPass.Group(PartGroup.Weapon))
                    {
                        DrawBloodSword(p, foot, tint, weaponAge);
                    }

                    if (bloodSword && character != null && character.Weapon != null)
                    {
                        character.Weapon.Show(WeaponBloodSword);
                    }
                }
            }

            if (character != null)
            {
                character.Animator.Show(pose.Clip, pose.Time, pose.Once, bodyFrame);

                if (pose.Clip == "nabel_guard" && character.JobVisual != null)
                {
                    character.JobVisual.Show(JobStateGuard);
                }
            }

            using (ActorPass.Group(PartGroup.FrontFx))
            {
                DrawActionEffects(p, foot, false);
            }

            if (net != null && p.Id == net.LocalPlayerId)
            {
                using (ActorPass.Group(PartGroup.Status))
                {
                    DrawHismarBerserkGauge(p, foot); // 2026-12-06 Hismar 광기 gauge beside the character (RaidDemoApp.HismarBerserkGauge.cs)
                }
            }

            GUI.matrix = grabKeep;
            using (ActorPass.Group(PartGroup.FrontFx))
            {
                DrawReferenceCreature(p, displayed, pose.Facing, true); // 2026-12-11 worn creature in front of the owner
            }

            using (ActorPass.Group(PartGroup.Equipment))
            {
                using (FxSlow())
                {
                    DrawSetEffects(p, foot, pose.Facing); // 2026-11-20 구원의 이기 gauge particle
                }

                using (FxSlow())
                {
                    DrawSetObjects(physical); // round 2: 자연의 수호자 spell objects
                }
            }

            if (sheltered)
            {
                using (ActorPass.JobState(JobStateDarkShelter))
                {
                    DrawRecordedPlayerState("darktemplar_69@shelter", shelterAge, pos, p, true);
                }
            }

            using (ActorPass.JobState(JobStateElemental))
            {
                DrawElementalStates(p, pos, true);
                DrawElementStateTracks(p, foot, true);
            }
            foregroundSkillFeet[p.Id] = foot;
            Label(
                new Rect(pos.x - 42, pos.y + 10, 84, 23),
                (p.Id + 1) + "P" + (p.Id == net.LocalPlayerId ? "  YOU" : ""),
                12,
                color,
                true,
                TextAnchor.MiddleCenter);

            if (showBoxes)
            {
                using (ActorPass.Group(PartGroup.Status))
                {
                    DrawHurtbox(pos, RaidSimulation.PlayerHurtboxHalfSize, color);
                }
            }
        }

        void DrawHurtbox(Vector2 foot, Vector2 half, Color color)
        {
            Outline(new Rect(foot.x - half.x * 56, foot.y - half.y * 32, half.x * 112, half.y * 64), color, 2);
        }

        void DrawZone(AttackZone zone)
        {
            if (NabelView.DrawNabelWarning(zone))
            {
                return;
            }

            if (zone.Tag == DawnPatternRules.Flight)
            {
                return;
            }

            if (zone.Tag != null
                && (zone.Tag.StartsWith("Skasa", System.StringComparison.Ordinal) || zone.Tag.StartsWith(
                    "Hismar",
                    System.StringComparison.Ordinal) || zone.Tag.StartsWith(
                    "Spirazzi",
                    System.StringComparison.Ordinal)))
            {
                return; // 2026-11-20 the dragons' per-player hit zones: the art is drawn from its own state (RaidDemoApp.BakalSkasa.cs)
            }

            if (RaidSimulation.IsStompZone(zone))
            {
                DrawStompWarning(zone);
                return;
            }

            if (zone.Tag == "DawnMeteorImpact" || zone.Tag == "RoomMeteorImpact" || zone.Tag == "DawnMeteorShockwave")
            {
                DrawMeteorWarning(zone);
                return;
            }

            if (zone.Tag == "ChargeTrail")
            {
                DrawChargeTrail(zone);
                return;
            }

            if (zone.Tag == "BossCharge")
            {
                DrawChargeLane(zone);
                return;
            }

            // round 8 (user 2026-11-20 screenshot: two orange-outlined bands across the Bakal room = the FlameBreath lanes' self-drawn
            //  gold box): Bakal's enemy box telegraphs use the original [CREATE SIMPLE WARNING] BOX art (warningfloor_thin_line, red tone)
            //  for the telegraph time; the active part stays the pattern's own original effect (DrawBakalPatternEffect).
            if (!sim.IsNabel && !zone.FromPlayer && zone.Shape == ZoneShape.Box && zone.Telegraph > 0)
            {
                if (zone.Age < zone.Telegraph)
                {
                    DrawSimpleWarningBox(
                        ScreenPoint(zone.Center),
                        zone.HalfSize.x * 112,
                        zone.HalfSize.y * 64,
                        WarningFrameAge(zone),
                        zone.Telegraph,
                        0,
                        0);
                }

                return;
            }

            Vector2 p = ScreenPoint(zone.Center);
            bool active = zone.Age >= zone.Telegraph && zone.Age <= zone.Telegraph + zone.ActiveTime;
            bool recovery = zone.Age > zone.Telegraph + zone.ActiveTime;

            if (zone.FromPlayer && !showBoxes)
            {
                if (active)
                {
                    DrawPlayerZoneEffect(zone, p);
                }

                return;
            }

            Color color = zone.FromPlayer ? cyan : active ? new Color(1, .23f, .08f) : gold;

            if (zone.GroundOnly)
            {
                color = active ? new Color(.9f, .55f, 1) : new Color(.65f, .5f, 1);
            }

            float alpha = recovery ? .09f : active ? .5f : .12f + .07f * Mathf.Sin(Time.unscaledTime * 7);

            if (zone.Shape == ZoneShape.Box)
            {
                Rect r = new Rect(p.x - zone.HalfSize.x * 56, p.y - zone.HalfSize.y * 32, zone.HalfSize.x * 112, zone.HalfSize.y * 64);
                Fill(r, WithAlpha(color, alpha));
                Outline(r, WithAlpha(color, recovery ? .2f : .9f), active ? 3 : 2);

                if (!active && !recovery && zone.Telegraph > 0)
                {
                    Fill(new Rect(r.x, r.yMax - 3, r.width * Mathf.Clamp01(zone.Age / zone.Telegraph), 3), color);
                }
            }
            else
            {
                float horizontalScale = RaidSimulation.ZoneHorizontalScale(zone);
                Rect r = new Rect(
                    p.x - zone.Radius * 56 * horizontalScale,
                    p.y - zone.Radius * 32,
                    zone.Radius * 112 * horizontalScale,
                    zone.Radius * 64);

                if (zone.Shape == ZoneShape.Donut)
                {
                    string key = "donut-" + zone.InnerRadius + "-" + zone.Radius;
                    Texture2D tex;

                    if (!textures.TryGetValue(key, out tex))
                    {
                        tex = Radial(256, zone.InnerRadius / zone.Radius, false);
                        textures[key] = tex;
                    }

                    TintTexture(tex, r, WithAlpha(color, alpha));
                    Rect safe = new Rect(
                        p.x - zone.InnerRadius * 56,
                        p.y - zone.InnerRadius * 32,
                        zone.InnerRadius * 112,
                        zone.InnerRadius * 64);
                    TintTexture(ring, safe, cyan);
                    Label(new Rect(p.x - 50, p.y - 14, 100, 28), "안전 지대", 14, cyan, true, TextAnchor.MiddleCenter);
                }
                else
                {
                    TintTexture(disc, r, WithAlpha(color, alpha));
                }

                TintTexture(ring, r, WithAlpha(color, recovery ? .2f : .95f));

                if (!active && !recovery && zone.Telegraph > 0)
                {
                    float ratio = Mathf.Clamp01(zone.Age / zone.Telegraph);
                    TintTexture(
                        ring,
                        new Rect(p.x - r.width * ratio * .5f, p.y - r.height * ratio * .5f, r.width * ratio, r.height * ratio),
                        WithAlpha(color, .65f));
                }
            }

            if (zone.FromPlayer && active)
            {
                DrawPlayerZoneEffect(zone, p);
            }
        }

        void DrawEvent(CombatEvent ev)
        {
            // v180: HP recovery = Common/CommonEffect/Animation/Heal.ani on the healed character (the engine's HP-recovery routine creates it:
            //  12 frames x 35 ms, LINEARDODGE, IMAGE POS -131 -186). The attach height was not read from the engine: the character's position is used.
            if (ev.Kind == "Heal" && ev.Age < .42f)
            {
                var hp = ev.TargetId >= 0 && ev.TargetId < sim.Players.Count
                    ? ScreenAt(sim.Players[ev.TargetId].Position, Mathf.Max(sim.Players[ev.TargetId].JumpHeight, 0) * 65)
                    : ScreenPoint(ev.Position);
                PrepareCommonHeal();
                if (commonHeal != null) DrawAnimaSlashLayer(commonHeal, ev.Age, hp);
                else AnimaClip("hp_heal", ev.Age, hp, 1f, 1f);
            }

            if (ev.Kind == "Heal" && ev.Value > 0 && ev.Age < 1.2f)
            {
                var at = ScreenPoint(ev.Position);
                Label(
                    new Rect(at.x - 150, at.y - 150 - ev.Age * 45, 300, 45),
                    "+" + DnfStats.Scaled(ev.Value).ToString("N0"),
                    30,
                    new Color(.4f, 1, .55f, Mathf.Clamp01(1.2f - ev.Age)),
                    true,
                    TextAnchor.MiddleCenter);
                return;
            }

            // 2026-12-08 백스텝 강화 발동 (user: "캔슬 이펙트도 보여야함"): character/common/animation/escapebackstep EmergencyAvoidYellow_00
            //  (skill cancel) / EmergencyAvoidBlue_00 (hit / down escape), 12 frames x 30 ms + ALS layer, Tools/ImportEscapeBackstepEffect.py.
            //  Object heights known: Fighter 106, Mage 85, AT Swordman 108; Swordman / Archer not recovered (106 used). The z at the start of the
            //  step is not in the event (ground height used).
            if (ev.Kind == "BackstepCancel")
            {
                if (ev.Age < .36f)
                {
                    var job = ev.TargetId >= 0 && ev.TargetId < sim.Players.Count ? sim.Players[ev.TargetId].Job : CharacterJob.Berserker;
                    float half = job == CharacterJob.FemaleElementalist ? 42.5f : job == CharacterJob.FemaleDarkTemplar ? 54f : 53f;
                    DrawEffect(ev.Value > 0 ? "world_backstep_escape" : "world_backstep_cancel", ev.Age, ScreenAt(ev.Position, half), MapFitY, 1, Color.white, false);
                }

                return;
            }

            if (DrawMuseVpEvent(ev))
            {
                return; // 2026-12-10 Muse VP2 CONFUSE sound / stage explosion / auto Busking (RaidDemoApp.MuseVp.cs)
            }

            if (DrawElementEvent(ev))
            {
                return; // 2026-11-21 16208 낙뢰 / freeze sounds (RaidDemoApp.ElementStatus.cs)
            }

            bool towerHit = ev.Kind == "ProtoTcTowerHit"; // v205 the prototype's towers: drawn as a mob contact
            if ((ev.Kind == "NabelMobHit" || towerHit || ev.Kind == "Damage") && PreShown(ev))
            {
                return;
            }

            if (LateOmitted(ev))
            {
                return; // v169: first seen too old to show anything
            }

            // v73 (user): party members' hits show no damage numbers (their contact effects still play).
            if (net != null
                && net.IsDawn
                && (ev.Kind == "NabelMobHit" || towerHit || ev.Kind == "Damage" && ev.TargetId < 0)
                && ev.SourceId != net.LocalPlayerId)
            {
                return;
            }

            if ((ev.Kind == "NabelMobHit" || towerHit) && ev.Age <= 1.5f)
            {
                DrawMobDamage(ev);
                return;
            }

            if (ev.Kind != "Damage" || ev.Age > 1.5f)
            {
                return;
            }

            Vector2 p = ScreenPoint(ev.Position);

            // Events here are server-confirmed in Dawn; personal prediction never adds HP numbers.
            if (DrawOriginalDamage(ev, p))
            {
                return;
            }

            Color color = ev.TargetId == -1 ? new Color(1, .9f, .57f) : new Color(1, .36f, .33f);
            color.a = 1 - ev.Age;
            Label(
                new Rect(p.x - 65 + Mathf.Sin(ev.Value) * 22, p.y - 145 - ev.Age * 52, 130, 42),
                Mathf.RoundToInt(ev.Value).ToString(),
                ev.Value >= 500 ? 30 : 23,
                color,
                true,
                TextAnchor.MiddleCenter);
        }

        void DrawHud()
        {
            DrawPersonalCombo();

            if (!UiHudReady)
            {
                DrawPotionSlot(sim.Players[Mathf.Min(
                    net.LocalPlayerId,
                    sim.Players.Count - 1)]); // phase 4.9: the potion is item slot 0 of the uGUI HUD
            }

            if (net.IsDawn)
            {
                DrawDawnHud(sim.Players[Mathf.Min(net.LocalPlayerId, sim.Players.Count - 1)]);
                DrawOfflinePartyHint();
                return;
            }

            // 2026-12-06 follow-up 5: the old direct (non-Dawn) mode keeps its element gauges and skill slots; the self-made top band, boss bar,
            //  timer, "F1 도움말 · F2 범위" hint, player / party bars and status texts are removed (no original counterpart)
            DrawNabelElementHud();
            DrawSkillHud(sim.Players[Mathf.Min(net.LocalPlayerId, sim.Players.Count - 1)]);
        }

        static string PatternHint(string name)
        {
            if (name == null)
            {
                return "";
            }

            if (name == RaidSimulation.StompTag)
            {
                return "원이 차오르고 날개가 흰색이 되면 C로 점프하세요";
            }

            if (name.Contains("충격파"))
            {
                return "메테오 착지에 맞춰 C로 점프해서 충격파를 피하세요";
            }

            if (name.Contains("문양") || name.Contains("룬"))
            {
                return "푸른 원 안으로 이동하세요";
            }

            if (name.Contains("운석") || name.Contains("낙인"))
            {
                return "발밑의 표식에서 벗어나세요";
            }

            if (name.Contains("투기장"))
            {
                return "세 번의 공격을 피하고 반격하세요";
            }

            if (name.Contains("맞이"))
            {
                return "화염이 없는 길을 찾으세요";
            }

            return "황금색은 공격 예고, 붉은색은 피격 구간입니다";
        }

        void DrawEnd()
        {
            Panel(new Rect(380, 260, 520, 218));
            bool won = sim.Mode == EncounterMode.Victory;
            Label(new Rect(400, 284, 480, 55), won ? "성전의 승리" : "도전 종료", 38, won ? gold : Color.white, true, TextAnchor.MiddleCenter);
            Label(
                new Rect(400, 350, 480, 28),
                "전투 시간 " + sim.Elapsed.ToString("0.0") + "초",
                17,
                Color.gray,
                false,
                TextAnchor.MiddleCenter);

            if (net.Role != NetworkRole.Client)
            {
                if (Button(new Rect(430, 409, 200, 43), "다시 도전", true))
                {
                    sim.Start();
                    ResetHitFeedback();
                    playedEvents.Clear();
                    animations.Clear();
                    priorPositions.Clear();
                    walkingUntil.Clear();
                    displayPositions.Clear();
                    displayHeights.Clear();
                }
            }
            else
            {
                Label(new Rect(410, 409, 240, 43), "호스트의 재도전을 기다립니다", 14, cyan);
            }

            if (Button(new Rect(650, 409, 200, 43), "로비로"))
            {
                ReturnMenu();
            }
        }

        void DrawPause()
        {
            Panel(new Rect(420, 240, 440, 260));
            Label(new Rect(440, 260, 400, 48), "전투 메뉴", 30, Color.white, true, TextAnchor.MiddleCenter);
            Label(
                new Rect(440, 310, 400, 30),
                net.Role == NetworkRole.Offline ? "일시 정지" : "협동 전투는 계속 진행됩니다",
                15,
                gold,
                false,
                TextAnchor.MiddleCenter);

            if (Button(new Rect(480, 355, 320, 45), "계속하기", true))
            {
                pauseMenu = false;
            }

            if (Button(new Rect(480, 419, 320, 45), "로비로 돌아가기"))
            {
                ReturnMenu();
            }
        }

        void ReturnMenu()
        {
            netManager.Release();
            sim = null;
            inGame = false;
            pauseMenu = false;
            showHelp = false;
        }

        void OnDestroy()
        {
            forestReader?.Dispose();
            if (ergonFieldMaterial != null) Destroy(ergonFieldMaterial);
            if (descentMaterial != null) Destroy(descentMaterial);
            StopTestReplay();
            ReleaseUiTown();

            if (Context != null && Context.Asset != null)
            {
                Context.Asset.SaveUsageOnExit();
            }
            else
            {
                SaveAtlasUsage();
            }

            if (ownsAudio)
            {
                audioManager?.Dispose();
            }

            Application.logMessageReceived -= OnLog;

            AccountPrefs.Flush(); // a setting changed in the last second

            if (netManager != null)
            {
                netManager.Release();
            }
        }

        float AnimationTime(int id, string clip, float actionTime)
        {
            float clock = sim != null && !idleReview && sim.Mode == EncounterMode.Fighting ? sim.Elapsed : Time.unscaledTime;
            ActorAnimation state;

            if (!animations.TryGetValue(id, out state))
            {
                state = new ActorAnimation();
                animations[id] = state;
            }

            if (state.Clip != clip || actionTime > state.ActionTime + .03f)
            {
                state.Started = clock;
                state.Clip = clip;
            }

            state.ActionTime = actionTime;
            return clock - state.Started;
        }

        float WalkClock
        {
            get
            {
                return sim != null && !idleReview ? sim.Elapsed : Time.unscaledTime;
            }
        }

        float PresentationExtrapolation()
        {
            if (ergonFilm) return accumulator;
            if (skillGallery && galleryFixedStep)
            {
                return 0;
            }

            if (net == null)
            {
                return 0;
            }

            float cap = !net.IsDawn && net.Role == NetworkRole.Client ? .05f : RaidSimulation.FixedStep;
            return Mathf.Clamp(Time.unscaledTime - snapshotSeenAt, 0, cap);
        }

        float ClipDuration(string actor, string name)
        {
            Art entry;

            if (!art.TryGetValue(actor, out entry))
            {
                return 1;
            }

            foreach (Clip clip in entry.clips)
            {
                if (clip.name == name)
                {
                    if (clip.durations != null && clip.durations.Length == clip.frames.Length)
                    {
                        float sum = 0;

                        foreach (float duration in clip.durations)
                        {
                            sum += duration;
                        }

                        return sum;
                    }

                    return clip.frames.Length / clip.fps;
                }
            }

            return 1;
        }

        void Sprite(string id, string clipName, Vector2 foot, float scale, int facing, float time, Color color, bool oneShot = false)
        {
            Art entry;

            if (!art.TryGetValue(id, out entry))
            {
                return;
            }

            Clip clip = entry.clips[0];

            foreach (Clip candidate in entry.clips)
            {
                if (candidate.name == clipName)
                {
                    clip = candidate;
                    break;
                }
            }

            int index = RaidMotion.Frame(clip.frames, clip.fps, clip.durations, time, oneShot);
            string key = entry.resourcePrefix + index.ToString("D4");
            Texture2D texture;

            if (!textures.TryGetValue(key, out texture))
            {
                texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture(key);
                textures[key] = texture;
            }

            if (texture == null)
            {
                return;
            }

            Matrix4x4 saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), foot);
            }

            TintTexture(
                texture,
                new Rect(foot.x - entry.footX * scale, foot.y - entry.footY * scale, entry.canvasWidth * scale, entry.canvasHeight * scale),
                color);
            GUI.matrix = saved;
        }

        GUIStyle Style(int size, Color color, bool bold = false, TextAnchor align = TextAnchor.UpperLeft, bool input = false)
        {
            string key = size + ":" + bold + ":" + align + ":" + input;
            GUIStyle style;

            if (!styles.TryGetValue(key, out style))
            {
                style = new GUIStyle(input ? GUI.skin.textField : GUI.skin.label)
                {
                    font = font,
                    fontSize = size,
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = align,
                    wordWrap = false,
                    padding = input ? new RectOffset(10, 7, 3, 3) : new RectOffset(0, 0, 0, 0)
                };
                styles[key] = style;
            }

            style.normal.textColor = color;
            style.hover.textColor = color;
            style.focused.textColor = color;
            return style;
        }

        // Phase 4.6: text is UI, not world art -- it stays IMGUI. Inside a recording world band, BeginImgui first paints the band so far so the label keeps its place in the order.
        void Label(Rect rect, string text, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.UpperLeft)
        {
            if (!WorldDraw.BeginImgui())
            {
                return;
            }

            GUI.Label(rect, text, Style(size, color, bold, align));
        }

        bool Button(Rect rect, string text, bool accent = false)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            OriginalPiece("chrome", hover ? 67 : 66, rect);

            if (accent)
            {
                Outline(rect, gold, 1);
            }

            return GUI.Button(rect, text, Style(17, Color.white, true, TextAnchor.MiddleCenter));
        }

        void Panel(Rect rect)
        {
            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .6f));
            OriginalChrome(rect, "", false);
        }

        static Color WithAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        static void TintTexture(Texture2D tex, Rect rect, Color c)
        {
            GUI.color = c;
            WorldDraw.DrawTexture(WideRect(rect), tex);
            GUI.color = Color.white;
        } // 2026-12-06: a Rect(0, y, 1280, h) overlay reaches the window's edges (RaidDemoApp.ViewFrame.cs)
        static void Fill(Rect rect, Color c)
        {
            TintTexture(Texture2D.whiteTexture, rect, c);
        }

        static void Outline(Rect r, Color c, float width)
        {
            Fill(new Rect(r.x, r.y, r.width, width), c);
            Fill(new Rect(r.x, r.yMax - width, r.width, width), c);
            Fill(new Rect(r.x, r.y, width, r.height), c);
            Fill(new Rect(r.xMax - width, r.y, width, r.height), c);
        }

        static void Bar(Rect rect, float fraction, Color color)
        {
            Fill(rect, new Color(.12f, .12f, .15f));
            Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), color);
        }

        static Texture2D Radial(int size, float inner, bool soft)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1).magnitude;
                    float alpha = Mathf.Clamp01((1 - d) * size * .35f) * (inner <= 0 ? 1 : Mathf.Clamp01((d - inner) * size * .35f));

                    if (soft)
                    {
                        alpha *= Mathf.Pow(Mathf.Clamp01(1 - d), 2);
                    }

                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static Texture2D MakeVignette()
        {
            var texture = new Texture2D(128, 80, TextureFormat.RGBA32, false);
            var pixels = new Color[128 * 80];

            for (int y = 0; y < 80; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x - 63.5f) / 64, dy = (y - 39.5f) / 40;
                    pixels[y * 128 + x] = new Color(.01f, .015f, .025f, Mathf.Clamp01((dx * dx + dy * dy) * .42f));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static AudioClip Tone(float frequency, float length, float noise)
        {
            int rate = 22050;
            float[] data = new float[(int)(rate * length)];
            var random = new System.Random(42);

            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                data[i] = ((float)Math.Sin(t * frequency * (1 - t / length * .4f) * Math.PI * 2) * (1 - noise) + ((float)random.NextDouble() * 2 - 1) * noise) * Mathf.Pow(
                    1 - t / length,
                    2) * .6f;
            }

            AudioClip clip = AudioClip.Create("Demo synthesized cue", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
