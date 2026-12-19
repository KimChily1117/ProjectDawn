using System;
using System.Collections.Generic;
using System.Linq;
using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class MuseMusicUi
        {
            public string effect;
            public int[] blueNotes, redNotes, goldNotes, purpleNotes;
        }
        MuseMusicUi museMusicUi;
        bool museMusicUiLoaded, museCancelPressed;
        int museKeysStart = -1;
        MusePerformanceMode museKeysMode;
        long museKeyEncounter = -1;
        readonly Queue<int> museMusicKeys = new Queue<int>();

        PlayerState MuseLocalPlayer => sim != null && net != null && net.LocalPlayerId >= 0 && net.LocalPlayerId < sim.Players.Count
            ? sim.Players[net.LocalPlayerId]
            : null;

        bool MuseManualPerformanceActive => MuseLocalPlayer != null
            && MuseRules.IsPlaying(MuseLocalPlayer)
            && MuseLocalPlayer.Hp > 0
            && !sim.NabelAnyQteActor(MuseLocalPlayer.Id);
        long MuseEncounterKey => net != null && net.IsDawn ? net.Dawn.Client.Start?.Encounter ?? 0 : (long)(startedAt * 1000);

        void ClearMuseMusicKeys()
        {
            museMusicKeys.Clear();
            museCancelPressed = false;
            museKeysStart = -1;
        }

        void SampleMuseMusicInput()
        {
            var p = MuseLocalPlayer;

            if (p == null)
            {
                return;
            }

            if (museKeyEncounter != MuseEncounterKey || museKeysStart != p.Muse.StartTick || museKeysMode != p.Muse.Mode)
            {
                ClearMuseMusicKeys();
                MuseResetEcho();
                museKeyEncounter = MuseEncounterKey;
                museKeysStart = p.Muse.StartTick;
                museKeysMode = p.Muse.Mode;
            }

            bool song = p.Muse.Mode == MusePerformanceMode.Power || p.Muse.Mode == MusePerformanceMode.Groove;

            if (song && Input.GetKeyDown(KeyCode.Space))
            {
                museMusicKeys.Clear();
                urCancelled = true;
                museCancelPressed = true;
                return;
            }

            if (sim.TickIndex < p.Muse.StartTick)
            {
                return;
            }

            // A frame sample cannot recover sub-frame key order; simultaneous keys use A/S/D order.
            if (Input.GetKeyDown(KeyCode.A) && museMusicKeys.Count < MuseNoteInputQueue.MaxPending)
            {
                museMusicKeys.Enqueue(1);
                MuseEcho(1);
            }

            if (Input.GetKeyDown(KeyCode.S) && museMusicKeys.Count < MuseNoteInputQueue.MaxPending)
            {
                museMusicKeys.Enqueue(2);
                MuseEcho(2);
            }

            if (Input.GetKeyDown(KeyCode.D) && museMusicKeys.Count < MuseNoteInputQueue.MaxPending)
            {
                museMusicKeys.Enqueue(3);
                MuseEcho(3);
            }
        }

        void ApplyMuseMusicInput(PlayerCommand command)
        {
            if (!MuseManualPerformanceActive)
            {
                ClearMuseMusicKeys();

                if (LocalJob == CharacterJob.Muse && Input.GetKeyDown(KeyCode.V))
                {
                    command.Skills |= PlayerCommand.Bit(SkillId.MuseEncore);
                }

                return;
            }

            command.Basic = false;
            command.Skills &= PlayerCommand.Bit(SkillId.MuseFinale) | PlayerCommand.Bit(SkillId.MuseOnTheStage) | PlayerCommand.Bit(SkillId.MuseIntro);
            command.CancelMusePerformance = museCancelPressed;
            command.MuseNote = !museCancelPressed && museMusicKeys.Count > 0 ? museMusicKeys.Dequeue() : 0;
            museCancelPressed = false;
        }

        void LoadMuseMusicUi()
        {
            if (museMusicUiLoaded)
            {
                return;
            }

            museMusicUiLoaded = true;
            var ui = Resources.Load<TextAsset>("MuseOriginal/ui");

            if (ui == null)
            {
                return;
            }

            museMusicUi = JsonUtility.FromJson<MuseMusicUi>(ui.text);
        }

        bool DrawMuseUiFrame(int frame, Rect rect, Color tint)
        {
            return DrawMuseOriginalUiFrame(frame, rect, tint);
        }

        void MuseNoteGlyph(int note, Rect rect, bool selected, bool completed, MusePerformanceMode mode)
        {
            LoadMuseMusicUi();
            var color = completed ? new Color(.5f, .8f, .7f, .65f) : Color.white;

            if (selected)
            {
                Fill(rect, new Color(.17f, .11f, .25f, .85f));
                Outline(rect, new Color(1, .81f, .42f), 2);
            }

            int[] frames = mode == MusePerformanceMode.Power
                ? museMusicUi?.redNotes
                : mode == MusePerformanceMode.Groove ? museMusicUi?.blueNotes : museMusicUi?.goldNotes;
            bool drawn = frames != null
                && note >= 1
                && note <= frames.Length
                && DrawMuseUiFrame(frames[note - 1], new Rect(rect.x + 5, rect.y + 3, rect.width - 10, rect.height - 17), color);

            if (!drawn)
            {
                Label(
                    new Rect(rect.x, rect.y, rect.width, rect.height - 14),
                    note == 1 ? "♩" : note == 2 ? "♪" : "♫",
                    23,
                    color,
                    true,
                    TextAnchor.MiddleCenter);
            }

            Label(
                new Rect(rect.x, rect.yMax - 16, rect.width, 16),
                note == 1 ? "A" : note == 2 ? "S" : "D",
                12,
                color,
                true,
                TextAnchor.MiddleCenter);
        }

        void DrawMuseGauge(Rect rect, int amount, string title, Color fill)
        {
            Label(new Rect(rect.x, rect.y - 19, rect.width, 18), title + "   " + amount + " / 10", 11, Color.white, true);
            Fill(rect, new Color(.025f, .025f, .045f, .95f));
            Outline(rect, new Color(.42f, .39f, .53f, .9f), 1);

            for (int i = 0; i < 10; i++)
            {
                Fill(
                    new Rect(rect.x + 3 + i * (rect.width - 6) / 10, rect.y + 3, (rect.width - 6) / 10 - 2, rect.height - 6),
                    i < amount ? fill : new Color(.13f, .13f, .19f));
            }
        }

        void DrawMusePerformanceHud()
        {
            var p = MuseLocalPlayer;

            if (p == null || p.Job != CharacterJob.Muse || p.Hp <= 0 || sim.CinematicActive || RaidRewardsVisible)
            {
                return;
            }

            if (UrReady)
            {
                StampUrMuse();
                return;
            }
            var state = p.Muse;
            bool active = MuseRules.IsPlaying(p);
            float top = active ? 430 : 601;
            // v152 (user 2026-11-12: "원작은 hud 바로 위에 나와 좌측에"): the playing panel sits just above the HUD on the left, clear of the character
            Matrix4x4 museHudSaved = GUI.matrix;

            if (active)
            {
                GUI.matrix = GUI.matrix * Matrix4x4.Translate(new Vector3(
                    20f,
                    645f,
                    0f)) * Matrix4x4.Scale(new Vector3(.8f, .8f, 1f)) * Matrix4x4.Translate(new Vector3(
                    -345f,
                    -635f,
                    0f)); // bottom-left corner at (20, 645), 80 % size
            }

            if (active)
            {
                var panel = new Rect(345, top, 590, 205);
                Fill(panel, new Color(.025f, .018f, .055f, .94f));
                Outline(panel, new Color(.62f, .42f, .77f, .9f), 1);
            }

            DrawMuseGauge(new Rect(375, top + 24, 208, 15), state.Power, "POWER", new Color(.95f, .3f, .52f));
            DrawMuseGauge(new Rect(697, top + 24, 208, 15), state.Groove, "GROOVE", new Color(.22f, .62f, 1));

            if (active)
            {
                string title = state.Mode == MusePerformanceMode.Power
                    ? "이펙터 온 : 파워"
                    : state.Mode == MusePerformanceMode.Groove
                        ? "이펙터 온 : 그루브"
                        : state.Mode == MusePerformanceMode.Finale
                            ? "FINALE"
                            : state.Mode == MusePerformanceMode.OnTheStage ? "ON THE STAGE" : "앵콜";
                Label(new Rect(572, top + 7, 136, 28), title, 14, new Color(1, .85f, .55f), true, TextAnchor.MiddleCenter);
                bool song = state.Mode == MusePerformanceMode.Power || state.Mode == MusePerformanceMode.Groove;

                if (song && state.PrefixCount == 0 && state.PendingScore < 0)
                {
                    int row = 0;

                    foreach (var score in MuseMusicRules.Scores.Where(s => s.Mode == state.Mode))
                    {
                        float y = top + 48 + row++ * 40;
                        Label(new Rect(367, y + 8, 206, 24), score.Name + " · " + score.Cost + "칸", 12, Color.white);

                        for (int n = 0; n < score.Notes.Length; n++)
                        {
                            MuseNoteGlyph(score.Notes[n], new Rect(604 + n * 44, y, 37, 37), n == 0, false, state.Mode);
                        }
                    }
                }
                else
                {
                    bool random = song && state.PendingScore >= 0;
                    var notes = random ? new[] { state.RandomNote } : state.Notes;
                    int cursor = random ? 0 : state.Cursor;
                    float start = 640 - notes.Length * 30;

                    for (int n = 0; n < notes.Length; n++)
                    {
                        MuseNoteGlyph(notes[n], new Rect(start + n * 60, top + 66, 50, 58), n == cursor, n < cursor, state.Mode);
                    }

                    Label(
                        new Rect(370, top + 131, 540, 24),
                        random
                            ? "추가 음표를 맞추면 연주 효과 강화"
                            : song ? "악보의 순서대로 입력하세요" : "음표 성공 " + state.Correct + " / " + notes.Length + "  ·  3개 이상 성공하면 앵콜",
                        13,
                        new Color(.93f, .82f, 1),
                        true,
                        TextAnchor.MiddleCenter);
                }

                float remaining = Mathf.Max(0, state.UntilTick - sim.TickIndex) * RaidSimulation.FixedStep;
                Fill(new Rect(365, top + 174, 550, 4), new Color(.15f, .1f, .22f));
                Fill(
                    new Rect(
                        365,
                        top + 174,
                        550 * Mathf.Clamp01((state.UntilTick - sim.TickIndex) / (float)Mathf.Max(1, state.UntilTick - state.StartTick)),
                        4),
                    new Color(.9f, .58f, 1));
                string hint = sim.TickIndex < state.StartTick
                    ? "연주 준비 · " + ((state.StartTick - sim.TickIndex) * RaidSimulation.FixedStep).ToString("F1") + "초 뒤 입력"
                    : "A · S · D 음표   |   " + (song ? "Space 연주 취소" : "각성 연주") + "   |   " + remaining.ToString("F1") + "초";
                Label(new Rect(365, top + 181, 550, 18), hint, 11, new Color(.8f, .75f, .87f), false, TextAnchor.MiddleCenter);
            }
            else
            {
                Label(new Rect(584, top + 9, 112, 34), "Q 파워 / W 그루브", 10, new Color(.82f, .75f, .95f), true, TextAnchor.MiddleCenter);
            }

            GUI.matrix = museHudSaved;

            if (state.EncoreAvailable && state.EncoreUntilTick > sim.TickIndex)
            {
                var r = new Rect(954, 578, 213, 48);
                Fill(r, new Color(.18f, .08f, .25f, .94f));
                Outline(r, new Color(1, .77f, .3f), 2);
                Label(
                    r,
                    "앵콜 [V] · " + Mathf.CeilToInt((state.EncoreUntilTick - sim.TickIndex) * RaidSimulation.FixedStep) + "초",
                    15,
                    new Color(1, .85f, .4f),
                    true,
                    TextAnchor.MiddleCenter);

                if (!pauseMenu && !AnyWindow && !ChatBlocksInput && GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    pressedSkills |= PlayerCommand.Bit(SkillId.MuseEncore);
                }
            }
        }
    }
}
