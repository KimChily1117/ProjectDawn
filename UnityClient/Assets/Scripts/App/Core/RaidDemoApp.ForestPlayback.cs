using System;
using System.IO;
using System.Security.Cryptography;
using ProjectDawn.Combat;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ProjectDawn.UI;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Playback never joins a room, sends input or steps gameplay locally.
        BinaryReader forestReader;
        int forestFirst, forestEnd, forestNext, forestFrame;
        double forestCursor;
        bool forestPaused, forestDone, forestCheck, forestShot;
        string forestError;

        bool BeginForestReplay(string[] args)
        {
            int pos=Array.IndexOf(args,"--forest-replay");
            if (pos<0) return false;
            forestCheck=Array.IndexOf(args,"--qa-forest-check")>=0;
            try
            {
                string id=args[pos+1];
                if (id.Length!=64 || !System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[0-9A-F]{64}\z"))
                    throw new InvalidDataException();
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ProjectDawn","Replays",id+".pdr");
                forestReader=new BinaryReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete));
                var file=forestReader.BaseStream;
                if (file.Length<32 || file.Length>96L<<20) throw new InvalidDataException();
                using (var sha=SHA256.Create())
                    if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=id) throw new InvalidDataException();
                forestIndex = new ForestReplayIndex(forestReader, RaidSnapshotCodec.Version);
                forestFirst = forestIndex.First;
                forestEnd = forestIndex.Last;
                // The open handle is sufficient for restart. Drop the local copy on close.
                File.Delete(path);
                ergonFilm=true;
                try { Begin(NetworkRole.Offline); } finally { ergonFilm=false; }
                if (!inGame || net.Role!=NetworkRole.Offline) throw new InvalidOperationException();
                trialPaused=true;
                // Replay bypasses the normal dungeon loading screen. Start the shared
                // warning textures here, before the first circle or line is drawn.
                if (!swLoaded)
                    foreach (string key in WarningKeys) RequestAtlas(key, null, true);
                RestartForest();
                Debug.Log($"[FOREST_PLAY] first={forestFirst} last={forestEnd} players={sim.Players.Count}");
            }
            catch (Exception e) { FailForest(e); }
            return true;
        }

        ForestReplayIndex forestIndex;
        int forestLoopStart, forestLoopEnd, forestDragStart, forestHover;
        bool forestDragging, forestSelecting, forestRangeArmed, forestSkipDelta;
        bool ForestLoop => forestLoopEnd > forestLoopStart;
        const int ForestMinRange = 30;

        void RestartForest()
        {
            forestPaused = forestDragging = forestRangeArmed = false;
            forestLoopStart = forestLoopEnd = 0;
            SeekForest(forestFirst);
        }

        void SeekForest(int tick)
        {
            int target = Math.Max(forestFirst, Math.Min(tick, forestEnd));
            forestFrame = forestIndex.AtOrBefore(target);
            forestNext = forestIndex.Tick(forestFrame);
            forestCursor = target;
            forestDone = false;
            // Ignore the cost of the first draw after a jump. Keep loaded art
            // but never carry a hit, transform or cast across unrelated snapshots.
            forestSkipDelta = true;
            ResetHitFeedback();
            ResetFeedbackRecords();
            dawnFeedback.Clear();
            predictedHits.Clear();
            predictedMobHitAt.Clear();
            predictedMobHitSkill.Clear();
            playedEvents.Clear();
            animations.Clear();
            walkingUntil.Clear();
            displayPositions.Clear();
            displayHeights.Clear();
            priorPositions.Clear();
            importedLastSim = null;
            lastPresentationTick = -1;
            ReadForestFrame(true);
        }

        void ReadForestFrame(bool seeking = false)
        {
            var state=RaidSnapshotCodec.Decode(forestIndex.Read(forestFrame));
            if(!state.IsErgon || state.TickIndex!=forestNext || state.Players.Count<1 || state.Players.Count>4)
                throw new InvalidDataException();
            int next=++forestFrame<forestIndex.Count ? forestIndex.Tick(forestFrame) : -1;
            if(next==-1)
            {
                if (state.Mode!=EncounterMode.Victory || state.TickIndex!=forestEnd) throw new InvalidDataException();
                forestDone=true;
                Debug.Log($"[FOREST_END] tick={forestEnd} victory=True");
            }
            // Old v126 clears froze the finishing pose at the lethal hit. Use
            // recorded ticks (including gaps), never wall time or a gameplay tick.
            if (seeking && state.ErgonP3InLast && state.Mode == EncounterMode.Fighting)
            {
                // A direct jump may skip the lethal hit. Compare with the first
                // exit snapshot before repairing a frozen v126 pose.
                int firstExit = forestIndex.AtOrBefore(state.ErgonP2Var[ErgonP3Rules.PLastTick]);
                if (forestIndex.Tick(firstExit) < state.ErgonP2Var[ErgonP3Rules.PLastTick]) firstExit++;
                if (forestIndex.Tick(firstExit) < state.TickIndex)
                {
                    sim = RaidSnapshotCodec.Decode(forestIndex.Read(firstExit));
                    seeking = false;
                }
            }
            if (!seeking && state.ErgonP3InLast && state.Mode == EncounterMode.Fighting && sim != null &&
                sim.ErgonP3InLast && sim.TickIndex < state.TickIndex && sim.Players.Count == state.Players.Count)
            {
                float step = (state.TickIndex - sim.TickIndex) * RaidSimulation.FixedStep;
                for (int i = 0; i < state.Players.Count; i++)
                {
                    var p = state.Players[i];
                    var prev = sim.Players[i];
                    if (p.Id == prev.Id && p.ActionSequence == prev.ActionSequence && !p.Departed && p.Hp > 0 &&
                        p.ActionDuration > 0 && p.ActionDuration == prev.ActionDuration && p.ActionElapsed <= prev.ActionElapsed)
                        p.ActionElapsed = Mathf.Min(p.ActionDuration, prev.ActionElapsed + step * p.ActionRate);
                }
            }
            sim=state;
            forestNext=next;
        }

        void FailForest(Exception e)
        {
            Debug.LogWarning("[FOREST_INVALID] "+e.GetType().Name);
            forestError="다시보기를 열 수 없습니다. 런처에서 패치를 확인해 주세요.";
            forestReader?.Dispose();
            forestReader=null;
            if (forestCheck) Application.Quit(2);
        }

        int forestRequested = -1;
        bool forestRestartRequested;

        void UpdateForest()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { Application.Quit(); return; }
            if (forestError != null) return;
            try
            {
                if (!Application.isFocused) forestDragging = false;
                if (forestRestartRequested || Input.GetKeyDown(KeyCode.R))
                {
                    forestRequested = -1;
                    forestRestartRequested = false;
                    RestartForest();
                }
                if (forestRequested >= 0)
                {
                    int target = forestRequested;
                    forestRequested = -1;
                    SeekForest(target);
                }
                if (Input.GetKeyDown(KeyCode.Space) && !forestDragging) ToggleForest();
                if (!forestPaused && !forestDragging && !forestDone && !forestSkipDelta)
                {
                    forestCursor = Math.Min(forestEnd, forestCursor + Math.Min(.10f, Time.unscaledDeltaTime) * 60);
                    if (ForestLoop && forestCursor >= forestLoopEnd)
                        SeekForest(forestLoopStart);
                    else
                        for (int n = 0; n < 4 && !forestDone && forestNext <= forestCursor; n++) ReadForestFrame();
                }
                forestSkipDelta = false;
                frameCount++;
                SampleFrameRate();
                RaidFrameSim();
                if (forestCheck && !forestShot && sim.TickIndex >= forestFirst + 690)
                {
                    forestShot = true;
                    Directory.CreateDirectory(smokeDirectory);
                    ScreenCapture.CaptureScreenshot(Path.Combine(smokeDirectory, "playback.png"));
                }
                if (forestCheck && forestDone) Application.Quit(0);
            }
            catch (Exception e) { FailForest(e); }
        }

        string ForestClock(int tick)
        {
            int seconds = (tick - forestFirst) / 60;
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        const float ForestLeft = 20f, ForestWidth = 652f;
        RectTransform forestPanel, forestFill, forestThumb, forestBand, forestA, forestB, forestMarker;
        Text forestTime, forestHint;
        UiButton forestPlayButton, forestRangeButton, forestResetButton;
        EventTrigger forestTrack;
        int forestTimeShown = -1, forestHintA = -1, forestHintB = -1, forestHintMode = -1;

        int ForestTickAt(float x) => forestFirst + Mathf.RoundToInt(
            Mathf.Clamp01((x - ForestLeft) / ForestWidth) * (forestEnd - forestFirst));

        float ForestX(int tick) => ForestLeft + ForestWidth *
            ((tick - forestFirst) / (float)(forestEnd - forestFirst));

        void ToggleForest()
        {
            if (forestDone) forestRestartRequested = true;
            else forestPaused = !forestPaused;
        }

        void ToggleForestRange()
        {
            forestRangeArmed = !ForestLoop && !forestRangeArmed;
            forestLoopStart = forestLoopEnd = 0;
        }

        void ForestPointer(PointerEventData e, EventTriggerType type)
        {
            if (e.button != PointerEventData.InputButton.Left || forestError != null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                forestPanel, e.position, UiLayers.LayerCamera(UiLayer.Top), out var local)) return;
            forestHover = ForestTickAt(local.x + forestPanel.rect.width * .5f);
            if (type == EventTriggerType.PointerDown)
            {
                forestDragging = true;
                forestSelecting = forestRangeArmed || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                forestDragStart = forestHover;
            }
            if (!forestDragging || type != EventTriggerType.PointerUp) return;

            // Preview only a timestamp while dragging. Commit one seek on release,
            // even when dragging the pointer beyond the end of the rail.
            forestDragging = forestRangeArmed = false;
            int target = forestHover;
            if (forestSelecting && Math.Abs(forestDragStart - forestHover) >= ForestMinRange)
            {
                target = forestLoopStart = Math.Min(forestDragStart, forestHover);
                forestLoopEnd = Math.Max(forestDragStart, forestHover);
                forestPaused = false;
            }
            else if (target < forestLoopStart || target >= forestLoopEnd)
                forestLoopStart = forestLoopEnd = 0;
            if (forestDone) forestPaused = !ForestLoop;
            forestRequested = target;
        }

        void BuildForestBar(UiManager ui)
        {
            if (!GtEnsureAtlas()) return;
            if (goAtlas == null) goAtlas = UiAtlas.Load("UiOpt/uiopt");
            if (goAtlas == null) return;
            var rail = new UiFactory(ui, goAtlas);
            ui.EnsureEventSystem();
            forestPanel = gtF.Node(ui.Root(UiLayer.Top), "Forest replay", 0, 8, 692, 60);
            forestPanel.anchorMin = forestPanel.anchorMax = forestPanel.pivot = new Vector2(.5f, 1);
            GtFrame(forestPanel, 692, 60, "Window");
            gtF.Stretch(forestPanel, "Time panel", GtNine + 83, 78, 9, 408, 22, new Vector4(3,3,3,3));
            forestTime = gtF.Text(forestPanel, "Elapsed", 85, 8, 130, 24, 14, new Color32(255,216,146,255), true, 1);
            forestHint = gtF.Text(forestPanel, "Selection", 210, 8, 270, 24, 12, Color.white, true, 1);
            forestTime.alignment = forestHint.alignment = TextAnchor.MiddleCenter;
            forestPlayButton = GtCommonButton(forestPanel, "Play", 14, 8, "일시정지");
            forestRangeButton = GtCommonButton(forestPanel, "Loop", 494, 8, "구간 반복");
            forestResetButton = GtCommonButton(forestPanel, "Restart", 557, 8, "처음부터");
            var exit = GtCommonButton(forestPanel, "Exit", 620, 8, "종료");
            forestPlayButton.Clicked = ToggleForest;
            forestRangeButton.Clicked = ToggleForestRange;
            forestResetButton.Clicked = () => forestRestartRequested = true;
            exit.Clicked = () => Application.Quit();

            rail.Stretch(forestPanel, "Timeline", GoOpt + 4, ForestLeft, 42, ForestWidth, 4);
            forestFill = rail.Stretch(forestPanel, "Elapsed track", GoOpt + 5, ForestLeft, 42, ForestWidth, 4).rectTransform;
            var band = rail.Stretch(forestPanel, "Loop range", GoOpt + 5, ForestLeft, 41, 0, 6);
            band.color = new Color32(112,255,218,255);
            forestBand = band.rectTransform;
            RectTransform Knob(string name, Color color)
            {
                var handle = rail.Frame(forestPanel, name, GoOpt + 6, 0, 36);
                handle.color = color;
                return handle.rectTransform;
            }
            forestA = Knob("Loop start", new Color32(90,255,220,255));
            forestB = Knob("Loop end", new Color32(90,255,220,255));
            forestMarker = Knob("Preview", new Color(1,1,1,.48f));
            forestThumb = Knob("Playhead", Color.white);

            // The hit area extends beyond both end caps, including the final pixel.
            var target = GtRaw(forestPanel, "Scrub", ForestLeft - 8, 32, ForestWidth + 16, 24);
            forestTrack = target.gameObject.AddComponent<EventTrigger>();
            foreach (var type in new[] { EventTriggerType.PointerDown, EventTriggerType.Drag, EventTriggerType.PointerUp })
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(data => ForestPointer((PointerEventData)data, type));
                forestTrack.triggers.Add(entry);
            }
            ui.Adopt(forestPanel.gameObject, UiLayer.Top);
        }

        void UpdateForestBar()
        {
            if (forestReader == null && forestError == null) return;
            var ui = UiLayers;
            if (ui == null) return;
            if (forestPanel == null) BuildForestBar(ui);
            if (forestPanel == null) return;
            var bounds = ui.Root(UiLayer.Top).rect;
            float fit = Mathf.Min(bounds.width / 714f, bounds.height / 600f);
            forestPanel.localScale = new Vector3(fit,fit,1);
            if (forestError != null)
            {
                forestPlayButton.Interactable = forestRangeButton.Interactable = forestResetButton.Interactable = false;
                forestTime.text = "다시보기 오류";
                forestHint.text = forestError;
                return;
            }

            forestPlayButton.Label.text = forestDone ? "다시 재생" : forestPaused ? "재생" : "일시정지";
            forestRangeButton.Label.text = ForestLoop ? "반복 해제" : forestRangeArmed ? "선택 취소" : "구간 반복";
            var mouse = Input.mousePosition;
            bool hover = !forestDragging && RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)forestTrack.transform, mouse, ui.LayerCamera(UiLayer.Top));
            if (hover && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                forestPanel, mouse, ui.LayerCamera(UiLayer.Top), out var local))
                forestHover = ForestTickAt(local.x + forestPanel.rect.width * .5f);
            int now = forestDragging ? forestHover : (int)forestCursor;
            if (forestTimeShown != (now - forestFirst) / 60)
            {
                forestTimeShown = (now - forestFirst) / 60;
                forestTime.text = ForestClock(now) + "  /  " + ForestClock(forestEnd);
            }
            bool selecting = forestDragging && forestSelecting;
            int a = selecting ? Math.Min(forestDragStart, forestHover) : forestLoopStart;
            int b = selecting ? Math.Max(forestDragStart, forestHover) : forestLoopEnd;
            bool range = selecting || ForestLoop;
            int mode = range ? 3 : forestRangeArmed ? 2 : hover || forestDragging ? 1 : 0;
            int hintA = mode == 1 ? forestHover : a;
            if (mode != forestHintMode || hintA != forestHintA || b != forestHintB)
            {
                forestHintMode = mode;
                forestHintA = hintA;
                forestHintB = b;
                forestHint.color = range ? new Color32(119,244,218,255) : Color.white;
                forestHint.text = range ? "구간 반복   " + ForestClock(a) + "  –  " + ForestClock(b)
                    : forestRangeArmed ? "반복할 구간을 드래그하세요"
                    : mode == 1 ? "이동  " + ForestClock(forestHover) + "     Shift + 드래그  반복"
                    : "SPACE  재생·정지     R  처음부터     ESC  종료";
            }
            void Move(RectTransform rt, int tick, bool visible)
            {
                if (rt.gameObject.activeSelf != visible) rt.gameObject.SetActive(visible);
                if (visible) rt.anchoredPosition = new Vector2(ForestX(tick) - 5, -36);
            }
            forestFill.sizeDelta = new Vector2(ForestX(now) - ForestLeft, 4);
            forestBand.anchoredPosition = new Vector2(ForestX(a), -41);
            forestBand.sizeDelta = new Vector2(range ? ForestX(b) - ForestX(a) : 0, 6);
            Move(forestA, a, range);
            Move(forestB, b, range);
            Move(forestMarker, forestHover, hover);
            Move(forestThumb, now, true);
        }
    }
}
