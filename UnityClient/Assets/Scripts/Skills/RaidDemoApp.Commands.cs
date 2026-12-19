using System;
using System.Collections.Generic;
using System.Linq;
using ProjectDawn.Network;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        const string SkillCommandsPref = "dawn_skill_commands_v3"; // v153: v2 = the original .skl commands as defaults; 2026-12-01 v3 = with the original '&' (Held) and (JUMP)
        [Serializable]
        sealed class SavedSkillCommand
        {
            public int skill;
            public int[] tokens;
        }

        [Serializable]
        sealed class SavedSkillCommands
        {
            public int version = 1;
            public SavedSkillCommand[] bindings;
            // 2026-12-08 스킬 커맨드 봉인 (user: "스킬커맨드 봉인도 만들어주고"): skills whose command stays saved but is not recognized
            //  (the quick-slot key still casts them). Missing in older saves = nothing sealed.
            public int[] sealedSkills;
        }
        readonly HashSet<int> commandSealed = new HashSet<int>();

        bool CommandSealed(int skill) => commandSealed.Contains(skill);

        // right click in the skill window / the command list: flips the seal of a skill that has a command; false = nothing to seal
        bool ToggleCommandSeal(int skill)
        {
            if (!commandSettingsLoaded || loadedCommandPreference != CommandPreference)
            {
                LoadSkillCommands();
            }

            if (!CommandableSkill(skill) || !CommandSealed(skill) && !commandBindings.Exists(b => b.Skill == skill))
            {
                return false;
            }

            SetCommandSealed(skill, !CommandSealed(skill));
            return true;
        }

        void SetCommandSealed(int skill, bool on)
        {
            if (on ? commandSealed.Add(skill) : commandSealed.Remove(skill))
            {
                SaveSkillCommands();
            }
        }
        readonly SkillCommandRecognizer skillCommands = new SkillCommandRecognizer();
        SkillCommandKeys raveCommandTerminal;
        readonly List<SkillCommandBinding> commandBindings = new List<SkillCommandBinding>();
        readonly List<SkillCommandToken> commandDraft = new List<SkillCommandToken>();
        bool commandWindow, commandSettingsLoaded;
        string loadedCommandPreference;
        string CommandPreference => IsImportedJob(LocalJob) ? SkillCommandsPref + "/" + (int)LocalJob : SkillCommandsPref;
        int commandSelected = (int)SkillId.Berserk, commandBlockedFrame = -1, commandEscapeFrame = -1;
        SkillCommandKeys commandConsumed;
        string commandNotice = "", commandContext = "";
        RaidSimulation commandSimulation;
        Vector2 commandScroll;

        bool CommandEscapeHandled
        {
            get
            {
                return commandEscapeFrame == Time.frameCount;
            }
        }

        bool CommandsBlockGameplay
        {
            get
            {
                return commandWindow || commandBlockedFrame == Time.frameCount || CommandTextFocused();
            }
        }
        readonly RaidOneShotLatch nabelMountKey = new RaidOneShotLatch(); // round 15: survives frames without a tick (300 fps)
        static readonly string[] CommandLabels = { "앞 →", "뒤 ←", "위 ↑", "아래 ↓", "Z", "X", "Space", "& 누른 채", "C 점프" };

        static bool CommandTextFocused()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return Input.imeCompositionMode == IMECompositionMode.On || !string.IsNullOrEmpty(Input.compositionString)
                || (selected != null && (selected.GetComponent<UnityEngine.UI.InputField>() != null || selected.GetComponent<TMPro.TMP_InputField>() != null));
        }

        static SkillCommandKeys CommandHeldKeys()
        {
            SkillCommandKeys keys = SkillCommandKeys.None;

            if (Input.GetKey(KeyCode.LeftArrow))
            {
                keys |= SkillCommandKeys.Left;
            }

            if (Input.GetKey(KeyCode.RightArrow))
            {
                keys |= SkillCommandKeys.Right;
            }

            if (Input.GetKey(KeyCode.UpArrow))
            {
                keys |= SkillCommandKeys.Up;
            }

            if (Input.GetKey(KeyCode.DownArrow))
            {
                keys |= SkillCommandKeys.Down;
            }

            if (Input.GetKey(KeyCode.Z))
            {
                keys |= SkillCommandKeys.Z;
            }

            if (Input.GetKey(KeyCode.X))
            {
                keys |= SkillCommandKeys.X;
            }

            if (Input.GetKey(KeyCode.Space))
            {
                keys |= SkillCommandKeys.Space;
            }

            if (Input.GetKey(KeyCode.C))
            {
                keys |= SkillCommandKeys.C;
            }

            return keys;
        }

        static SkillCommandKeys CommandDownEdges()
        {
            SkillCommandKeys down = SkillCommandKeys.None;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) down |= SkillCommandKeys.Left;
            if (Input.GetKeyDown(KeyCode.RightArrow)) down |= SkillCommandKeys.Right;
            if (Input.GetKeyDown(KeyCode.UpArrow)) down |= SkillCommandKeys.Up;
            if (Input.GetKeyDown(KeyCode.DownArrow)) down |= SkillCommandKeys.Down;
            if (Input.GetKeyDown(KeyCode.Z)) down |= SkillCommandKeys.Z;
            if (Input.GetKeyDown(KeyCode.X)) down |= SkillCommandKeys.X;
            if (Input.GetKeyDown(KeyCode.Space)) down |= SkillCommandKeys.Space;
            if (Input.GetKeyDown(KeyCode.C)) down |= SkillCommandKeys.C;
            return down;
        }

        bool CommandKeyConsumed(KeyCode key)
        {
            var mask = key == KeyCode.X
                ? SkillCommandKeys.X
                : key == KeyCode.Z
                    ? SkillCommandKeys.Z
                    : key == KeyCode.Space ? SkillCommandKeys.Space : key == KeyCode.C ? SkillCommandKeys.C : SkillCommandKeys.None;
            return (commandConsumed & mask) != 0;
        }

        static int CommandGroup(int skill) => SkillBook.CanUse(CharacterJob.Muse, (SkillId)skill)
            && !SkillBook.CanUse(CharacterJob.Berserker, (SkillId)skill)
            ? 1
            : 0;

        bool CommandableSkill(int id)
        {
            return id > 0
                && id < SkillBook.Count
                && SkillBook.Available((SkillId)id)
                && SkillBook.All[id].Kind != SkillKind.Basic
                && SkillBook.All[id].Kind != SkillKind.Dodge;
        }

        void LoadSkillCommands()
        {
            if (commandSettingsLoaded && loadedCommandPreference == CommandPreference)
            {
                return;
            }

            commandSettingsLoaded = true;
            loadedCommandPreference = CommandPreference;
            commandBindings.Clear();
            commandSealed.Clear();

            try
            {
                string json = AccountPrefs.GetString(CommandPreference, "");

                if (json != "")
                {
                    var saved = JsonUtility.FromJson<SavedSkillCommands>(json);

                    if (saved == null || saved.version != 1 || saved.bindings == null)
                    {
                        throw new FormatException();
                    }

                    foreach (var b in saved.bindings)
                    {
                        if (b == null || b.tokens == null || !CommandableSkill(b.skill))
                        {
                            throw new FormatException();
                        }

                        commandBindings.Add(new SkillCommandBinding(
                            b.skill,
                            b.tokens.Select(t => (SkillCommandToken)t).ToArray())
                        {
                            Group = CommandGroup(b.skill)
                        });
                    }

                    if (SkillCommandRecognizer.Validate(commandBindings) != null)
                    {
                        throw new FormatException();
                    }

                    if (saved.sealedSkills != null)
                    {
                        foreach (int id in saved.sealedSkills)
                        {
                            if (CommandableSkill(id))
                            {
                                commandSealed.Add(id);
                            }
                        }
                    }

                    LoadCommandDraft();
                    return;
                }
            }
            catch (Exception)
            {
                commandNotice = "저장된 커맨드를 읽을 수 없어 기본값을 사용합니다.";
            }

            DefaultSkillCommands(false);
        }

        void DefaultSkillCommands(bool save)
        {
            // v153 (user 2026-11-12: "커맨드 사용가능하도록"): every skill starts with its original command (.skl [command],
            //  RaidDemoApp.Commands.Generated.cs); (SKILL) = Z, (ATTACK) = X, (BUFF) = Space, (JUMP) = C, '&' = Held.
            commandBindings.Clear();
            var jobs = IsImportedJob(LocalJob) ? new[] { LocalJob } : new[] { CharacterJob.Berserker, CharacterJob.Muse };

            foreach (var job in jobs)
            {
                foreach (var def in SkillBook.SkillsForJob(job))
                {
                    var pc = Array.Find(PcSkillCommands, c => c.Key == def.Key);

                    if (pc == null && IsImportedJob(job))
                    {
                        LoadSkillSourceCatalog();

                        if (importedSkillSources.TryGetValue(def.Key, out var source)
                            && source.command != null
                            && source.command.Length > 0)
                        {
                            pc = new PcSkillCommand(def.Key, Array.ConvertAll(source.command, n => (SkillCommandToken)n));
                        }
                    }

                    if (pc == null || !CommandableSkill((int)def.Id) || commandBindings.Exists(b => b.Skill == (int)def.Id))
                    {
                        continue;
                    }

                    commandBindings.Add(new SkillCommandBinding((int)def.Id, pc.Tokens) { Group = CommandGroup((int)def.Id) });

                    if (IsImportedJob(job) && SkillCommandRecognizer.Validate(commandBindings) != null)
                    {
                        commandBindings.RemoveAt(commandBindings.Count - 1);
                    }
                }
            }

            if (SkillCommandRecognizer.Validate(commandBindings) != null)
            {
                commandBindings.Clear();
                commandBindings.Add(new SkillCommandBinding(
                    (int)SkillId.Berserk,
                    SkillCommandToken.Forward,
                    SkillCommandToken.Forward,
                    SkillCommandToken.Space));
                commandBindings.Add(new SkillCommandBinding(
                    (int)SkillId.Frenzy,
                    SkillCommandToken.Down,
                    SkillCommandToken.Down,
                    SkillCommandToken.Space));
            }

            LoadCommandDraft();

            if (save)
            {
                SaveSkillCommands();
            }
        }

        void SaveSkillCommands()
        {
            var saved = new SavedSkillCommands
            {
                bindings = commandBindings.Select(b => new SavedSkillCommand
                {
                    skill = b.Skill,
                    tokens = b.Tokens.Select(t => (int)t).ToArray()
                })
                .ToArray(),
                sealedSkills = commandSealed.OrderBy(id => id).ToArray()
            };
            AccountPrefs.SetString(CommandPreference, JsonUtility.ToJson(saved));
            AccountPrefs.Save();
            ResetSkillCommandInput();
        }

        void ResetSkillCommandInput()
        {
            var keys = CommandHeldKeys();
            skillCommands.Reset(keys);
            commandConsumed = keys;
            commandBlockedFrame = Time.frameCount;
            dash = jump = false;
            pressedSkills = 0;
            runInput.Reset();
        }

        void LoadCommandDraft()
        {
            commandDraft.Clear();
            var binding = commandBindings.Find(b => b.Skill == commandSelected);

            if (binding != null)
            {
                commandDraft.AddRange(binding.Tokens);
            }
        }
        static readonly KeyCode[] CatalogCommandKeys = {
            KeyCode.RightArrow, KeyCode.LeftArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.Z, KeyCode.X, KeyCode.Space, KeyCode.None, KeyCode.C
        };
        static readonly string[] CompactCommandLabels = { "→", "←", "↑", "↓", "Z", "X", "Space", "&", "C" };

        // 2026-12-01: the original notation of String/Skill.kor.str command_key_explain_* -- directions written together, then
        //  CommandPlus (" + ") and the action key ("↑↓→ + Z"); a held direction ('&') carries CommandHeldWord ("↑(누른상태에서) + Z")
        static string CompactCommand(IEnumerable<SkillCommandToken> tokens)
        {
            var text = new System.Text.StringBuilder();
            bool previousAction = false, any = false;

            foreach (var t in tokens)
            {
                if (t == SkillCommandToken.Held)
                {
                    text.Append(CommandHeldWord);
                    continue;
                }

                bool action = !DirectionToken(t);

                if (any && (action || previousAction))
                {
                    text.Append(CommandPlus);
                }

                text.Append(CompactCommandLabels[(int)t]);
                previousAction = action;
                any = true;
            }

            return text.ToString();
        }

        static bool DirectionToken(SkillCommandToken t) => t == SkillCommandToken.Forward
            || t == SkillCommandToken.Back
            || t == SkillCommandToken.Up
            || t == SkillCommandToken.Down;

        // the original editor rule (command_customzing_explain): "방향키를 누르고 있으면 &가 적용됩니다." -- a key pressed while the
        //  last entered direction is still held is joined to it with '&'
        static bool DraftDirectionHeld(List<SkillCommandToken> draft)
        {
            if (draft.Count == 0 || !DirectionToken(draft[draft.Count - 1]))
            {
                return false;
            }

            return Input.GetKey(CatalogCommandKeys[(int)draft[draft.Count - 1]]);
        }

        static void AddDraftToken(List<SkillCommandToken> draft, SkillCommandToken token)
        {
            if (token == SkillCommandToken.Held)
            {
                if (draft.Count > 0 && DirectionToken(draft[draft.Count - 1]))
                {
                    draft.Add(token);
                }

                return;
            }

            draft.Add(token);
        }

        static void RemoveDraftToken(List<SkillCommandToken> draft)
        {
            if (draft.Count == 0)
            {
                return;
            }

            draft.RemoveAt(draft.Count - 1);

            if (draft.Count > 0 && draft[draft.Count - 1] == SkillCommandToken.Held)
            {
                draft.RemoveAt(draft.Count - 1);
            }
        }

        // original [command key add explain] of the skill's .skl, e.g. "(점프상태에서)"
        string SkillCommandAddExplain(int skill)
        {
            if (skill <= 0 || skill >= SkillBook.Count)
            {
                return null;
            }

            var pc = Array.Find(PcSkillCommands, c => c.Key == SkillBook.All[skill].Key);
            return pc == null ? null : pc.AddExplain;
        }

        string SavedCommandText(int skill)
        {
            var binding = commandBindings.Find(b => b.Skill == skill);
            return binding == null ? "미지정" : CompactCommand(binding.Tokens) + (CommandSealed(skill) ? "  (잠금)" : "");
        }

        string SaveCommandDraft()
        {
            var proposed = commandBindings.Where(b => b.Skill != commandSelected).ToList();
            proposed.Add(new SkillCommandBinding(commandSelected, commandDraft.ToArray()) { Group = CommandGroup(commandSelected) });
            string error = SkillCommandRecognizer.Validate(proposed);

            if (error != null)
            {
                return error;
            }

            commandBindings.Clear();
            commandBindings.AddRange(proposed);
            SaveSkillCommands();
            return null;
        }

        void OpenSkillCommands()
        {
            if (skillWindow && SelectableRuntimeSkill(selectedSkill))
            {
                commandSelected = selectedSkill;
            }

            LoadSkillCommands();

            if (!SkillBook.CanUse(LocalJob, (SkillId)commandSelected))
            {
                commandSelected = (int)FirstJobSkill(LocalJob);
            }

            commandWindow = true;
            skillWindow = inventoryWindow = false;
            commandNotice = "";
            LoadCommandDraft();
            GUI.FocusControl(null);
            ResetSkillCommandInput();
        }

        void CloseSkillCommands()
        {
            commandWindow = false;
            GUI.FocusControl(null);
            ResetSkillCommandInput();
        }

        void UpdateSkillCommands()
        {
            LoadSkillCommands();
            var keys = CommandHeldKeys();
            commandConsumed &= keys;
            bool location = inGame && (!flowMode || AtRaid) || flowMode && AtTown;

            if (!location || flowBusy || RaidRewardsVisible)
            {
                if (commandWindow)
                {
                    CloseSkillCommands();
                }
            }

            if (location
                && !flowBusy
                && !ChatBlocksInput
                && !showHelp
                && !pauseMenu
                && !channelOpen
                && !RaidRewardsVisible
                && !CommandTextFocused()
                && Input.GetKeyDown(KeyCode.F6))
            {
                if (commandWindow)
                {
                    CloseSkillCommands();
                }
                else
                {
                    OpenSkillCommands();
                }
            }

            if (commandWindow && Input.GetKeyDown(KeyCode.Escape))
            {
                commandEscapeFrame = Time.frameCount;
                CloseSkillCommands();
            }

            PlayerState player = sim != null && net != null && net.LocalPlayerId >= 0 && net.LocalPlayerId < sim.Players.Count
                ? sim.Players[net.LocalPlayerId]
                : null;
            string context = (flowMode ? FlowStageName : "Local") + ":" + (inGame ? "1" : "0") + ":" + (player != null
                ? player.RoomId.ToString()
                : "-") + ":" + (sim != null && sim.CinematicActive
                ? "Intro"
                : "Play");

            if (commandSimulation != sim || commandContext != context)
            {
                commandSimulation = sim;
                commandContext = context;
                ResetSkillCommandInput();
            }

            bool enabled = inGame && player != null && player.Hp > 0 && sim.Mode == EncounterMode.Fighting && !sim.CinematicActive
                && (!flowMode || AtRaid && !flowBusy) && !ChatBlocksInput && !pauseMenu && !showHelp && !AnyWindow
                && !channelOpen && !RaidRewardsVisible && !CommandsBlockGameplay && Application.isFocused && !sim.NabelAnyQteActor(player.Id) && !MuseManualPerformanceActive;

            if (!enabled)
            {
                pressedSkills = 0;
                dash = jump = false;
                potionPressed = false;
            } // 2026-11-20: not the revive latch -- this runs every frame while dead (RaidOneShotLatch)
            bool dirPending = skillCommands.DirectionPending(Time.unscaledTime); // 2026-11-21 round 15 (사용자: "탈것 옆에서만 Z")
            var matches = skillCommands.Sample(
                keys,
                player != null ? player.Facing : 1,
                Time.unscaledTime,
                commandBindings.Where(b => !commandSealed.Contains(b.Skill) && SkillBook.CanUse(LocalJob, (SkillId)b.Skill)).ToArray(),
                enabled, CommandDownEdges());
            // 프로젝트 해석: a Z that completes a skill command (e.g. down down Z) or follows a buffered direction stays a skill command; a lone Z next to
            //  a mountable 전류 폭우 ridable mounts it (the server checks the range again: RaidSimulation.NabelW1TryMount)
            //  2026-12-01: a Z that only completes a held-direction '&' command (one key press, e.g. walking → & Z) does not block the
            //  mount; mounting then drops that command (프로젝트 해석)
            bool zSkill = false;

            foreach (var m in matches)
            {
                if (m.Terminal == SkillCommandKeys.Z && m.Presses > 1)
                {
                    zSkill = true;
                }
            }

            if (enabled && Input.GetKeyDown(KeyCode.Z) && !dirPending && !zSkill && sim != null && sim.NabelW1MountInRange(player.Id))
            {
                nabelMountKey.Press(true);
                commandConsumed |= SkillCommandKeys.Z;
                matches.RemoveAll(m => m.Terminal == SkillCommandKeys.Z);
            }

            ApplySkillCommandMatches(matches);
        }

        void ApplySkillCommandMatches(IEnumerable<SkillCommandMatch> matches)
        {
            foreach (var match in matches)
            {
                pressedSkills |= PlayerCommand.Bit((SkillId)match.Skill);
                commandConsumed |= match.Terminal;

                if (match.Skill == (int)SkillId.BloodyRave)
                {
                    raveCommandTerminal = match.Terminal;
                }
            }
        }

        string CommandText(IEnumerable<SkillCommandToken> tokens)
        {
            return CompactCommand(tokens);
        }

        void DrawSkillCommands()
        {
            if (!commandWindow)
            {
                return;
            }

            GUI.enabled = true;
            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .65f));
            var window = new Rect(120, 70, 1040, 660);
            Fill(window, new Color(.055f, .04f, .045f, .99f));

            if (OriginalChrome(window, "스킬 커맨드 설정 · F6"))
            {
                CloseSkillCommands();
                return;
            }

            GUI.Label(
                new Rect(145, 108, 990, 64),
                CommandCustomizingExplain.Replace(
                    "\n",
                    "  ") + "\n앞/뒤는 캐릭터가 바라보는 방향 기준 · 같은 방향은 떼었다가 다시 누르세요 · & 앞의 방향키는 누르고 있는 동안 계속 유효합니다.\n키 사이 0.55초 · 전체 1.7초 이내 · 방향 전환 시 약 67ms까지 겹쳐도 됩니다 · 기존 스킬 단축키도 그대로 사용합니다.",
                Style(14, Color.white, false, TextAnchor.UpperLeft));
            var skills = SkillBook.SkillsForJob(LocalJob).Where(s => CommandableSkill((int)s.Id)).ToArray();
            commandScroll = GUI.BeginScrollView(new Rect(145, 178, 290, 415), commandScroll, new Rect(0, 0, 264, skills.Length * 43));

            for (int i = 0; i < skills.Length; i++)
            {
                var skill = skills[i];
                var bound = commandBindings.Exists(b => b.Skill == (int)skill.Id);
                var old = GUI.color;
                GUI.color = (int)skill.Id == commandSelected ? gold : Color.white;

                var row = new Rect(0, i * 43, 260, 38);

                if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                {
                    Event.current.Use();
                    commandSelected = (int)skill.Id;
                    LoadCommandDraft();
                    commandNotice = ToggleCommandSeal((int)skill.Id)
                        ? CommandSealed((int)skill.Id) ? "커맨드를 잠갔습니다 (오른쪽 클릭)." : "커맨드 잠금을 풀었습니다 (오른쪽 클릭)."
                        : "커맨드가 없는 스킬은 잠글 수 없습니다.";
                }

                if (GUI.Button(row, DisplaySkillName(skill) + (bound ? CommandSealed((int)skill.Id) ? "  ✕ 잠금" : "  ●" : "")))
                {
                    commandSelected = (int)skill.Id;
                    LoadCommandDraft();
                    commandNotice = "";
                }

                GUI.color = old;
            }

            GUI.EndScrollView();
            var chosen = SkillBook.All[commandSelected];
            GUI.Label(new Rect(460, 180, 650, 36), DisplaySkillName(chosen), Style(25, gold, true, TextAnchor.MiddleLeft));
            string addExplain = SkillCommandAddExplain(commandSelected);
            GUI.Label(
                new Rect(460, 224, 650, 68),
                commandDraft.Count == 0
                    ? "미지정 · 아래 키를 순서대로 클릭하세요."
                    : CommandColonLabel + " " + (addExplain != null ? addExplain + " " : "") + CommandText(commandDraft),
                Style(20, Color.white, true, TextAnchor.UpperLeft, true));

            for (int i = 0; i < CommandLabels.Length; i++)
            {
                var token = (SkillCommandToken)i;
                GUI.enabled = SkillCommandRecognizer.KeyCount(commandDraft.ToArray()) < SkillCommandRecognizer.MaximumLength
                    && (token != SkillCommandToken.Held || commandDraft.Count > 0 && DirectionToken(commandDraft[commandDraft.Count - 1]));

                if (GUI.Button(new Rect(460 + (i % 5) * 127, 306 + (i / 5) * 48, 119, 39), CommandLabels[i]))
                {
                    AddDraftToken(commandDraft, token);
                    commandNotice = "";
                }
            }

            GUI.enabled = true;

            if (GUI.Button(new Rect(460, 410, 180, 38), "마지막 키 삭제"))
            {
                RemoveDraftToken(commandDraft);
            }

            if (GUI.Button(new Rect(655, 410, 180, 38), "비우기"))
            {
                commandDraft.Clear();
            }

            if (GUI.Button(new Rect(850, 410, 234, 38), "이 스킬 커맨드 해제"))
            {
                commandBindings.RemoveAll(b => b.Skill == commandSelected);
                SaveSkillCommands();
                LoadCommandDraft();
                commandNotice = "커맨드를 해제했습니다. 기존 단축키는 유지됩니다.";
            }

            if (GUI.Button(new Rect(460, 462, 250, 44), "현재 조합 저장"))
            {
                commandNotice = SaveCommandDraft() ?? "이 PC에 저장했습니다.";
            }

            if (GUI.Button(new Rect(730, 462, 354, 44), "전체 기본값 복원"))
            {
                commandSealed.Clear();
                DefaultSkillCommands(true);
                commandNotice = "기본 커맨드를 복원했습니다. 잠금도 모두 풀렸습니다.";
            }

            // 커맨드 봉인: the command stays saved and shown, but entering it does nothing until the seal is lifted
            bool hasCommand = commandBindings.Exists(b => b.Skill == commandSelected), isSealed = CommandSealed(commandSelected);
            GUI.enabled = hasCommand || isSealed;

            if (GUI.Button(new Rect(460, 514, 250, 38), isSealed ? "커맨드 잠금 해제" : "이 스킬 커맨드 잠금"))
            {
                SetCommandSealed(commandSelected, !isSealed);
                commandNotice = isSealed
                    ? "잠금을 풀었습니다. 커맨드 입력으로 다시 발동합니다."
                    : "잠갔습니다. 커맨드를 입력해도 발동하지 않고, 단축키로는 그대로 씁니다.";
            }

            GUI.enabled = commandSealed.Count > 0;

            if (GUI.Button(new Rect(730, 514, 354, 38), "커맨드 키 일괄 해제 (" + commandSealed.Count + "개)"))
            {
                commandSealed.Clear();
                SaveSkillCommands();
                commandNotice = "모든 커맨드 잠금을 풀었습니다.";
            }

            GUI.enabled = true;
            GUI.Label(new Rect(460, 558, 635, 44), commandNotice, Style(17, gold, false, TextAnchor.UpperLeft, true));

            if (LocalJob == CharacterJob.Berserker)
            {
                string state = "폭주와 프렌지는 같은 커맨드를 다시 입력하면 해제됩니다.";

                if (sim != null && net != null && net.LocalPlayerId >= 0 && net.LocalPlayerId < sim.Players.Count)
                {
                    var player = sim.Players[net.LocalPlayerId];
                    state = "폭주 " + (RaidBerserkerBuffs.IsActive(player, SkillId.Berserk) ? "ON" : "OFF")
                          + "    프렌지 " + (RaidBerserkerBuffs.IsActive(player, SkillId.Frenzy) ? "ON · 이도류" : "OFF · 한손검")
                          + "    같은 커맨드를 다시 입력하면 전환됩니다.";
                }

                GUI.Label(new Rect(145, 610, 990, 30), state, Style(17, gold, false, TextAnchor.MiddleLeft));
            }

            GUI.Label(
                new Rect(145, 648, 800, 45),
                "목록·스킬 창에서 오른쪽 클릭 = 커맨드 잠금/해제 · Space는 커맨드 전용 · Tab은 긴급회피입니다. 완성된 Z/X/C 커맨드는 평타·점프로 중복 실행되지 않습니다.\n명중·버프 적용은 기존 전투 서버의 검증 결과를 따릅니다.",
                Style(14, Color.white, false, TextAnchor.UpperLeft));

            if (GUI.Button(new Rect(970, 663, 164, 38), "닫기 · Esc"))
            {
                CloseSkillCommands();
            }
        }
    }
}
