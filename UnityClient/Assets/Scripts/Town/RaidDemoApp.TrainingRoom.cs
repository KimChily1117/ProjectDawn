using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.App;
using ProjectDawn.Combat;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-08 수련의 방 (user: "수련의방도 하나 만들어주라. 이참에 분석해서." / "체력바도 보여야함"): the client side of raid content 3.
    //  Original data: Research/training-room-20261208/REPORT.md.
    //   entry   Hendon Myre area 0 [popup window areas] 1758 125 100 30 -> "enter training room": standing in it opens the original
    //           confirm window ui/timetrainingroom/timetrainingconfirmwindow.xui (198 x 103, 확인 / 취소; Tools/xui_groups_training.py ->
    //           Resources/UiTraining). 확인 (or Enter) asks the server for a solo room of content 3 (C_CreateRoom); the server checks the
    //           door floor (HendonTown.TrainingDoorAt). The window opens again only after the character has left the area.
    //   room    map 36250 at 1:1 (FloorKeys.Training), BGM M_PVP_PRACTICE = Sound/bgm_pvp_practice, loading picture
    //           Map/CutScene/PVP_town.img 0 (UfLoadCutscene), the sandbag in the boss slot (Bosses/Training/TrainingPresenter.cs), its
    //           gauge in the boss bar (name "Lv120 샌드백" from sandbag.mob [level] 120 / [name], face Monster/MonsterFace.img 1452).
    //   keys    BackSpace = 쿨타임 초기화 (PlayerCommand.TrainingReset: cooldowns, HP / MP, the sandbag's gauge), F12 = 마을로 (C_RaidLeave);
    //           both are the original window's hotkeys. 2026-12-09: Insert = 소환, Delete = 제거, + / - = the 연습설정 window (RaidDemoApp.TrainingWindows.cs).
    //   meter   총합데미지 / DPS as plain text beside the boss bar. PROJECT PLACEMENT: the original's live counter and its formulas are
    //           미확인 (REPORT 6.12); the numbers are the shown damage numbers (DnfDamageFormula.Display) summed, DPS = total / the time
    //           from the first to the last hit (1 s at least). BackSpace clears it.
    public sealed partial class RaidDemoApp
    {
        // ---------------- flow ----------------
        bool flowTrainingPending, trainingAskOpen, trainingAskArmed = true;
        int trainingSavedPartySize = -1;
        // PROJECT RULE: opt-in local QA uses real town movement, confirmation,
        // cooldowns and combat commands. No state changes on the server.
        static readonly bool TrainingStreamQa = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-training-stream") >= 0;
        static readonly bool BakalStreamQa = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-bakal-stream") >= 0;
        static readonly SkillId[] trainingSequence = {
            SkillId.GoreCross, SkillId.BloodSword, SkillId.RagingFury, SkillId.Bloodlust,
            SkillId.ExtremeOverkill, SkillId.BrutalCrusher, SkillId.BloodRiven, SkillId.Destruction,
            SkillId.OutrageBreak, SkillId.BloodBoom, SkillId.BloodyRave, SkillId.Rage
        };
        int trainLastAction = -1, trainNext, trainLastTick;
        float trainingWalkLogAt;

        Vector2 TrainingStreamWalk()
        {
            var pos = flowMe.PosInfo;
            if (HendonTown.TrainingPopupAt(pos.PosX, pos.PosY)) return Vector2.zero;
            // Walkable floor starts at 147 and the popup ends at 155. Clamp
            // the last step to their intersection even with a speed bonus.
            float dx = 1808 - HendonTown.MapX(0, pos.PosX);
            float dy = HendonTown.MapY(pos.PosY) - 151;
            float speed = Mathf.Max(.01f, flowEquipmentStats.MoveSpeedScale);
            float x = Mathf.Clamp(dx * HendonTown.Pixel / (.18f * speed), -1f, 1f);
            float y = Mathf.Clamp(dy * HendonTown.Pixel / (.12f * speed), -1f, 1f);
            return Mathf.Abs(dx) > 14 ? new Vector2(x, 0) : new Vector2(0, y);
        }

        PlayerCommand TrainingStreamCommand()
        {
            int id = net.LocalPlayerId;
            var cmd = new PlayerCommand { PlayerId = id };
            var player = sim.Players[id];
            if (sim.Mode != EncounterMode.Fighting) return cmd;
            if (player.AttackTime > 0)
            {
                if (trainLastAction != player.ActionSequence)
                {
                    trainLastAction = player.ActionSequence;
                    trainLastTick = sim.TickIndex;
                    Debug.Log("[TRAIN_AUTO] tick=" + sim.TickIndex + " action=" + trainLastAction + " skill=" + player.ActiveSkill);
                    trainNext = (trainNext + 1) % trainingSequence.Length;
                }
                return cmd;
            }
            Vector2 delta = (Vector2)sim.Boss.Position - new Vector2(1.5f, 0) - (Vector2)player.Position;
            // A blocked skill or unreachable foot point must not leave the bot
            // walking into the sandbag forever after an awakening.
            int idle = sim.TickIndex - trainLastTick;
            if (idle > 120)
            {
                Debug.Log("[TRAIN_AUTO_RETRY] tick=" + sim.TickIndex + " delta=" + delta + " mp=" + player.Mp);
                trainNext = (trainNext + 1) % trainingSequence.Length;
                trainLastTick = sim.TickIndex;
                cmd.Basic = true;
                return cmd;
            }
            if (delta.sqrMagnitude > 1f && idle < 55) { cmd.Move = delta.normalized; return cmd; }
            int side = sim.Boss.Position.x >= player.Position.x ? 1 : -1;
            cmd.Move = new Vector2(side, 0);
            if (player.Facing != side) return cmd;
            if (player.OverkillTime > 0 && player.OverkillAge > 1.2f)
                cmd.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
            else
            {
                for (int i = 0; i < trainingSequence.Length; i++)
                {
                    var skill = trainingSequence[trainNext];
                    if (player.Cooldowns[(int)skill] <= 0 && player.Mp >= SkillBook.Get(skill).Mp)
                    {
                        cmd.Skills = PlayerCommand.Bit(skill);
                        return cmd;
                    }
                    trainNext = (trainNext + 1) % trainingSequence.Length;
                }
                cmd.Basic = true;
            }
            return cmd;
        }

        void TrainingTownTick()
        {
            if (flowTrainingPending && AtTown && !flowBusy)
            {
                // back in town (left the room, or the request was refused)
                flowTrainingPending = false;
                trainingAskArmed = false;
                if (trainingSavedPartySize > 0)
                {
                    flowPartySize = trainingSavedPartySize;
                    trainingSavedPartySize = -1;
                }
            }
            bool town = flowMode && AtTown && flowPublic && flowHendon && !flowBusy && flowMe != null && flowMe.PosInfo != null;
            if (!town)
            {
                trainingAskOpen = false;
                return;
            }
            if (!HendonTown.TrainingPopupAt(flowMe.PosInfo.PosX, flowMe.PosInfo.PosY))
            {
                trainingAskArmed = true;
                trainingAskOpen = false;
                return;
            }
            if (trainingAskArmed && !trainingAskOpen && !TownArrivalActive && !channelOpen && !pauseMenu)
            {
                trainingAskArmed = false;
                trainingAskOpen = true;
                FlowRecord("TrainingConfirmOpened");
            }
            if (trainingAskOpen && !ChatBlocksInput && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                TrainingEnter();
            }
        }
        // FlowMatch for the training room: solo, content 3, asked from Hendon Myre (FlowMatch itself refuses flowHendon)
        void TrainingEnter()
        {
            trainingAskOpen = false;
            if (TownArrivalActive || flowBusy || channelOpen || flowAppearancePending || flowMe == null || !flowPublic || !AtTown || !flowHendon)
            {
                return;
            }
            trainingSavedPartySize = flowPartySize;
            flowTrainingPending = true;
            flowMatchAt = Time.realtimeSinceStartup;
            flowPartySize = 1;
            flowBattleSize = 1;
            PreloadCountdownArt();
            matchingCountdownAt = -1;
            raidEntryStage = -1;
            flow.Fire(FlowEvent.MatchRequest);
            flowStatus = "수련의 방 입장 중";
            UpdateFlowParty(new[] { new LobbyPlayerInfo { Name = flowMe.Name, Appearance = flowMe.Appearance, Job = flowMe.Job } });
            flowSquad = false;
            squadRaid = false;
            squadFollow = false;
            squadModeLatch = 0;
            squadResendAt = 0;
            net.Dawn.SendFlow(new C_CreateRoom { PartySize = 1, RaidContentId = RaidCatalog.Training, SquadMode = false });
            FlowRecord("TrainingEnter content=" + RaidCatalog.Training);
        }
        // ---------------- the confirm window (uGUI, original layout) ----------------
        UiAtlas trAtlas;
        UiFactory trF;
        GameObject trRoot;
        bool trBuildFailed;
        void UpdateUiTraining()
        {
            TrainingTownTick();
            if (!trainingAskOpen)
            {
                if (trRoot != null && trRoot.activeSelf)
                {
                    trRoot.SetActive(false);
                }
            }
            else if (trRoot != null || !trBuildFailed && BuildUiTrainingConfirm())
            {
                if (!trRoot.activeSelf)
                {
                    trRoot.SetActive(true);
                    trRoot.transform.SetAsLastSibling();
                }
            }
            UpdateTrainingHud();
            UpdateUiTrainingRoom(); // 2026-12-09 연습설정 / 결과 / 전투 리포트 (RaidDemoApp.TrainingWindows.cs)
        }
        bool BuildUiTrainingConfirm()
        {
            var ui = UiLayers;
            if (ui == null)
            {
                return false;
            }
            trAtlas = UiAtlas.Load("UiTraining/uitraining");
            var C = trAtlas != null ? trAtlas.Layout("ui/timetrainingroom/timetrainingconfirmwindow.xui") : null;
            if (C == null)
            {
                trBuildFailed = true;
                Debug.LogError("[UI_LAYER] training confirm layout missing (Tools/ImportXuiUi.py training)");
                return false;
            }
            ui.EnsureEventSystem();
            trF = new UiFactory(ui, trAtlas);
            trRoot = new GameObject("training confirm (timetrainingroom/timetrainingconfirmwindow.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)trRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Top), false);
            UhStretch(rootRect);
            // POPUPWINDOW 198 x 103, HAlign CENTER / VAlign MIDDLE, inside the engine-drawn chrome (as the Esc menu's confirm popup: +12, +32)
            float w = C.Nodes[0].w, h = C.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = trF.Node(rootRect, "TimeTrainingConfirmWindow", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            win.anchoredPosition = Vector2.zero;
            UiChrome(trF, win, cw, ch, "알림", () => trainingAskOpen = false);
            var body = trF.Node(win, "body", 6, 26, w, h);
            var v = XuiBuilder.Build(trF, C, body, -1, new HashSet<string>());
            int ok = C.Find("btnConfirm"), no = C.Find("btnCancel");
            if (ok >= 0 && v.Buttons[ok] != null)
            {
                v.Buttons[ok].Clicked = TrainingEnter;
            }
            if (no >= 0 && v.Buttons[no] != null)
            {
                v.Buttons[no].Clicked = () => trainingAskOpen = false;
            }
            trRoot.SetActive(false);
            ui.Adopt(trRoot, UiLayer.Top);
            FlowRecord("UiTrainingConfirmBuilt nodes=" + C.Nodes.Length);
            return true;
        }
        // ---------------- the room camera ----------------
        // The original art of map 36250 reaches map y -200 .. 480 (680 px; the original client's window shows 600 of them). This client's
        //  frame is 800 px tall, so at 1:1 the top 110 px would be empty. PROJECT PLACEMENT: a fixed zoom 800 / 680 about the point that
        //  puts the picture's top on the frame's top and its bottom on the frame's bottom (x about the frame centre; the 16:9 room pan
        //  of RaidDemoApp.ViewFrame.cs applies before it). The whole [dungeon movable area] 205..1385 stays inside a 16:9 window.
        const float TrainingZoom = 800f / 680f;
        //  2026-12-09 던전 설정: the two raid maps (1568 px wide, 895 / 864 px tall) are wider than the frame and taller than it, so they stay
        //  1:1 and the camera follows the local player along x inside the map's width (PROJECT PLACEMENT; the engine's camera rule is 미확인).
        float trainingCamX = 784f;
        int trainingCamMap = -1, trainingCamFrame = -1;

        Matrix4x4 TrainingCameraMatrix(Matrix4x4 current)
        {
            int map = sim != null ? sim.TrainingMapIndex : 0;

            if (map != 0)
            {
                var g = sim.TrainingGeo;

                if (trainingCamFrame != Time.frameCount)
                {
                    trainingCamFrame = Time.frameCount;
                    var me = sim.Players.Count > 0 ? sim.Players[Mathf.Clamp(net != null ? net.LocalPlayerId : 0, 0, sim.Players.Count - 1)] : null;
                    float hv = ViewHalfW;
                    float want = me != null ? DragonRules.Px(g, me.Position).x : g.MapW * .5f;
                    want = g.MapW >= hv * 2f ? Mathf.Clamp(want, hv, g.MapW - hv) : g.MapW * .5f;
                    trainingCamX = trainingCamMap != map ? want : Mathf.Lerp(trainingCamX, want, 1 - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                    trainingCamMap = map;
                }

                return current * Matrix4x4.Translate(new Vector3(g.CentreX - trainingCamX, 0, 0));
            }

            trainingCamMap = 0;
            float top = 565f - (RaidSimulation.TrainingCentreY + 200f); // ScreenPoint y of map y -200
            var about = new Vector3(640f, top * TrainingZoom / (TrainingZoom - 1f), 0);
            return current * Matrix4x4.TRS(about, Quaternion.identity, new Vector3(TrainingZoom, TrainingZoom, 1)) * Matrix4x4.Translate(-about);
        }
        // ---------------- in the room: keys and the damage text ----------------
        readonly Dictionary<long, int> trainingSeen = new Dictionary<long, int>();
        readonly List<long> trainingSeenOld = new List<long>();
        double trainingTotal;
        int trainingFirstTick = -1, trainingLastTick = -1, trainingShownTick = -1;
        long trainingShownTotal = -1;
        GameObject trHudRoot;
        Text trHudText;
        bool InTrainingRoom => inGame && sim != null && sim.IsTraining;
        // RaidFrameSim key latches (with the other one-shot keys)
        void LatchTrainingKeys()
        {
            if (!InTrainingRoom)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Backspace))
            {
                TdReset();
            }
            // 2026-12-09 the original window's other hotkeys: Insert = 소환, Delete = 제거, + / - = the 연습설정 window
            if (Input.GetKeyDown(KeyCode.Insert))
            {
                TdSummon();
            }
            if (Input.GetKeyDown(KeyCode.Delete))
            {
                TdRemove();
            }
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus))
            {
                tdShown = true;
            }
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
            {
                tdShown = false;
            }
        }
        // F12 = 마을로 (the original window's hotkey); outside the room F12 stays the manual capture key
        bool TrainingLeaveKey()
        {
            if (!InTrainingRoom || !Input.GetKeyDown(KeyCode.F12))
            {
                return false;
            }
            if (!ChatBlocksInput)
            {
                TrainingLeave();
            }
            return true;
        }
        void TrainingLeave()
        {
            if (flowMode && AtRaid && !flowBusy && net.Dawn != null && net.Dawn.Client.Start != null)
            {
                net.Dawn.SendFlow(new C_RaidLeave { Encounter = net.Dawn.Client.Start.Encounter });
                FlowRecord("TrainingLeave");
            }
        }
        void TrainingMeterClear()
        {
            trainingTotal = 0;
            trainingFirstTick = trainingLastTick = -1;
            trainingShownTotal = -1;
        }
        void TrainingMeterRead()
        {
            int now = sim.TickIndex, local = net.LocalPlayerId;
            foreach (var e in sim.Events)
            {
                if (e.Kind == "Skill" && e.TargetId == local)
                {
                    // 전투 리포트 사용횟수: one "Skill" event a cast
                    int castTick = now - Mathf.RoundToInt(e.Age / RaidSimulation.FixedStep);
                    long castKey = ((long)castTick << 32) ^ 0x5CA57L ^ ((long)Mathf.RoundToInt(e.Value) << 8);
                    if (!trainingSeen.ContainsKey(castKey))
                    {
                        trainingSeen[castKey] = castTick;
                        TdReportCast(Mathf.RoundToInt(e.Value));
                    }
                    continue;
                }
                if (e.Kind != "Damage" || e.TargetId >= 0 || e.SourceId != local)
                {
                    continue;
                }
                int tick = now - Mathf.RoundToInt(e.Age / RaidSimulation.FixedStep);
                long key = ((long)tick << 32) ^ ((long)(e.FeedbackKey ?? "").GetHashCode() << 8) ^ (long)(e.Value * 16f);
                if (trainingSeen.ContainsKey(key))
                {
                    continue;
                }
                trainingSeen[key] = tick;
                var from = PlayerById(e.SourceId);
                double shown = DnfDamageFormula.Display(e.Value, from != null ? from.Job : CharacterJob.Berserker, DnfDamageFormula.Roll(e), out _);
                trainingTotal += shown;
                TdReportHit(e.Skill, shown);
                if (trainingFirstTick < 0)
                {
                    trainingFirstTick = tick;
                }
                trainingLastTick = Mathf.Max(trainingLastTick, tick);
            }
            if (trainingSeen.Count > 512)
            {
                // events live 1.6 s: forget the keys of older ticks (and of ticks ahead of a rolled-back clock)
                trainingSeenOld.Clear();
                foreach (var kv in trainingSeen)
                {
                    if (kv.Value < now - 240 || kv.Value > now + 240)
                    {
                        trainingSeenOld.Add(kv.Key);
                    }
                }
                foreach (long k in trainingSeenOld)
                {
                    trainingSeen.Remove(k);
                }
            }
        }
        void UpdateTrainingHud()
        {
            bool on = InTrainingRoom && UiHudReady; // 2026-12-09 shown without a monster too (the boss bar is hidden then)
            if (!on)
            {
                if (trHudRoot != null && trHudRoot.activeSelf)
                {
                    trHudRoot.SetActive(false);
                }
                if (!InTrainingRoom && trainingTotal > 0)
                {
                    TrainingMeterClear(); // the seen keys stay: the 전투 리포트 reads the events in every raid (cleared with a new raid)
                }
                return;
            }
            if (trHudRoot == null)
            {
                var ui = UiLayers;
                if (ui == null || uhF == null)
                {
                    return;
                }
                trHudRoot = new GameObject("training damage text", typeof(RectTransform));
                var r = (RectTransform)trHudRoot.transform;
                r.SetParent(ui.Root(UiLayer.Hud), false);
                // under the boss bar, right side of the canvas
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 1);
                r.sizeDelta = new Vector2(260, 60);
                r.anchoredPosition = new Vector2(-14, -66);
                trHudText = uhF.Text(r, "text", 0, 0, 260, 60, 12, new Color32(255, 255, 255, 255), true, 2);
                trHudText.lineSpacing = 1.15f;
                ui.Adopt(trHudRoot, UiLayer.Hud);
            }
            if (!trHudRoot.activeSelf)
            {
                trHudRoot.SetActive(true);
            }
            TrainingMeterRead();
            long total = (long)trainingTotal;
            if (total == trainingShownTotal && trainingLastTick == trainingShownTick)
            {
                return;
            }
            trainingShownTotal = total;
            trainingShownTick = trainingLastTick;
            float seconds = trainingFirstTick < 0 ? 0 : Mathf.Max(1f, (trainingLastTick - trainingFirstTick) * RaidSimulation.FixedStep);
            long dps = seconds > 0 ? (long)(trainingTotal / seconds) : 0;
            trHudText.text = "총합데미지  " + total.ToString("N0") + "\nDPS  " + dps.ToString("N0");
        }

        // 2026-12-08 (user: the entry portal / area was too hard to see): the original door marker of new_hendon_main.map,
        //  [quest animation] GateAll_02.ani [normal] 1793 165 (+ its ALS layers GateAll_00 / 01 / 03), composed by
        //  Tools/ImportHendonTrainingGate.py into Resources/HendonMyre/training_gate (premultiplied strip, 60 ms a frame, loop).
        //  The original shows it by quest 10100's state (meaning of the state value 미확인); here it is always shown.
        //  A child of the area 0 panorama (sprite units = map px / 100), drawn over the panorama and under the people.
        [System.Serializable]
        sealed class TrainingGateSheet
        {
            public int mapX, mapY, stepMs;
            public int[] frames;
        }

        TrainingGateSheet trainingGate;
        UnityEngine.Sprite[] trainingGateSprites;
        SpriteRenderer trainingGateView;
        bool trainingGateTried;
        Shader trainingGateShader;
        int trainingGateShown = -1;

        void SyncTrainingGate(GameObject panorama)
        {
            if (panorama == null || !panorama.activeSelf)
            {
                return;
            }

            if (trainingGateSprites == null)
            {
                if (trainingGateTried)
                {
                    return;
                }

                trainingGateTried = true;
                var text = Resources.Load<TextAsset>("HendonMyre/training_gate");
                var texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture("HendonMyre/training_gate");
                trainingGateShader = Shader.Find("ProjectDawn/Premultiplied");

                if (text == null || texture == null || trainingGateShader == null)
                {
                    Debug.LogWarning("[HENDON] missing training gate art");
                    return;
                }

                trainingGate = JsonUtility.FromJson<TrainingGateSheet>(text.text);
                int count = trainingGate.frames.Length / 6;
                var sprites = new UnityEngine.Sprite[count];

                for (int i = 0; i < count; i++)
                {
                    int o = i * 6;
                    var rect = new Rect(
                        trainingGate.frames[o],
                        texture.height - trainingGate.frames[o + 1] - trainingGate.frames[o + 3],
                        trainingGate.frames[o + 2],
                        trainingGate.frames[o + 3]);
                    sprites[i] = UnityEngine.Sprite.Create(texture, rect, new Vector2(0, 1), 100f, 0, SpriteMeshType.FullRect);
                }

                trainingGateSprites = sprites;
            }

            // the view is a child of the area 0 panorama: the town is rebuilt on every return (from the room, from a raid), so it is made again then
            if (trainingGateView == null)
            {
                var go = new GameObject("training room gate (GateAll_02.ani)");
                go.transform.SetParent(panorama.transform, false);
                trainingGateView = go.AddComponent<SpriteRenderer>();
                trainingGateView.sharedMaterial = new Material(trainingGateShader);
                trainingGateView.sortingOrder = -999;
                trainingGateShown = -1;
            }

            int frame = (int)(Time.unscaledTime * 1000f / Mathf.Max(1, trainingGate.stepMs)) % trainingGateSprites.Length;

            if (frame == trainingGateShown)
            {
                return;
            }

            trainingGateShown = frame;
            trainingGateView.sprite = trainingGateSprites[frame];
            trainingGateView.transform.localPosition = new Vector3(
                (trainingGate.mapX + trainingGate.frames[frame * 6 + 4]) / 100f,
                -(trainingGate.mapY + trainingGate.frames[frame * 6 + 5] - HendonTown.PanoramaTop[0]) / 100f,
                -.01f);
        }
    }
}
