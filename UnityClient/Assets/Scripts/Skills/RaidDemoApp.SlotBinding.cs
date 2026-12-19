using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        KeyCode[] customSlotKeys;
        CharacterJob bindingsJob = (CharacterJob)(-1);
        int bindingSlot = -1;
        bool bindingMode;
        readonly Dictionary<CharacterJob, List<SkillId>> trackedCooldowns = new Dictionary<CharacterJob, List<SkillId>>();
        Vector2 cooldownScroll;

        static bool ValidSlotKey(KeyCode key)
        {
            // Keep common movement, attack, menu and interaction keys available.
            return key == KeyCode.Alpha0 || key >= KeyCode.Alpha6 && key <= KeyCode.Alpha9 ||
                Array.IndexOf(SkillBook.SlotKeyCodes, key) >= 0 ||
                key == KeyCode.B ||
                // 2026-11-30 user: modifier keys may hold skills too (unused elsewhere; Alt+click pin stays a mouse gesture).
                key == KeyCode.LeftShift || key == KeyCode.RightShift ||
                key == KeyCode.LeftControl || key == KeyCode.RightControl ||
                key == KeyCode.LeftAlt || key == KeyCode.CapsLock;
        }

        void LoadSlotBindings()
        {
            if (customSlotKeys != null && LocalJob == bindingsJob)
            {
                return;
            }

            bindingsJob = LocalJob;
            customSlotKeys = (KeyCode[])SkillBook.SlotKeyCodes.Clone();
            customEquipmentKey = LoadEquipmentKey(); // 2026-12-11 [장비 옵션 조작키] (RaidDemoApp.SetEffects.cs)
            string[] saved = AccountPrefs.GetString(JobSlotPref + "/keys").Split(',');
            var candidate = new KeyCode[customSlotKeys.Length];
            var seen = new HashSet<KeyCode>();

            if (saved.Length == candidate.Length)
            {
                for (int i = 0; i < saved.Length; i++)
                {
                    if (!Enum.TryParse(saved[i], out candidate[i]) || !ValidSlotKey(candidate[i]) || !seen.Add(candidate[i]))
                    {
                        return;
                    }
                }

                customSlotKeys = candidate;
            }
        }

        KeyCode SlotKey(int slot)
        {
            LoadSlotBindings();
            return customSlotKeys[slot];
        }

        string SlotLabel(int slot)
        {
            var key = SlotKey(slot);

            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
            {
                return ((int)key - (int)KeyCode.Alpha0).ToString();
            }

            switch (key)
            {
                case KeyCode.LeftShift:
                    return "LShift";
                case KeyCode.RightShift:
                    return "RShift";
                case KeyCode.LeftControl:
                    return "LCtrl";
                case KeyCode.RightControl:
                    return "RCtrl";
                case KeyCode.LeftAlt:
                    return "Alt";
                case KeyCode.CapsLock:
                    return "Caps";
                default:
                    return key.ToString();
            }
        }

        void HandleSlotBinding(Event evt, bool save = true)
        {
            if (!bindingMode || bindingSlot < 0 || evt.type != EventType.KeyDown)
            {
                return;
            }

            if (evt.keyCode == KeyCode.Escape)
            {
                bindingSlot = -1;
                evt.Use();
                return;
            }

            if (!ValidSlotKey(evt.keyCode))
            {
                return;
            }

            LoadSlotBindings();
            int previous = Array.IndexOf(customSlotKeys, evt.keyCode);

            if (previous >= 0)
            {
                customSlotKeys[previous] = customSlotKeys[bindingSlot];
            }

            customSlotKeys[bindingSlot] = evt.keyCode;

            if (save)
            {
                AccountPrefs.SetString(JobSlotPref + "/keys", string.Join(",", customSlotKeys));
                AccountPrefs.Save();
            }

            bindingSlot = -1;
            evt.Use();
        }

        bool HandleCooldownPin(SkillDef skill, Rect box)
        {
            var input = Event.current;

            if (!GUI.enabled || input.type != EventType.MouseDown || input.button != 0 || !input.alt ||
                !box.Contains(input.mousePosition) || skill == null || !SelectableRuntimeSkill((int)skill.Id))
            {
                return false;
            }

            ToggleCooldownTrack(skill.Id); // 2026-12-03: quickslot skills can be pinned as well (drawn in the row above the quickslots)
            input.Use();
            return true;
        }

        static string CooldownPinPref(CharacterJob job) => SlotPref + "/" + (int)job + "/cooldown-pins-v1";

        List<SkillId> CooldownPins(CharacterJob job)
        {
            if (trackedCooldowns.TryGetValue(job, out var list))
                return list;

            list = new List<SkillId>();
            trackedCooldowns.Add(job, list);
            string saved = AccountPrefs.GetString(CooldownPinPref(job), "");
            if (saved.Length == 0)
                return list;

            // Skill ids can move between builds. Keep the ordered, job-specific skill keys.
            var skills = SkillBook.SkillsForJob(job);
            foreach (string key in saved.Split(','))
            {
                if (key.Length == 0) continue;
                foreach (var skill in skills)
                {
                    if (skill.Key != key || skill.Kind == SkillKind.Basic || skill.Kind == SkillKind.Dodge) continue;
                    if (!list.Contains(skill.Id)) list.Add(skill.Id);
                    break;
                }
            }
            return list;
        }

        void ToggleCooldownTrack(SkillId id)
        {
            if (!SelectableRuntimeSkill((int)id)) return;
            var job = LocalJob;
            var list = CooldownPins(job);

            if (!list.Remove(id))
            {
                list.Add(id);
            }

            string pref = CooldownPinPref(job);
            if (list.Count == 0) AccountPrefs.DeleteKey(pref);
            else AccountPrefs.SetString(pref, string.Join(",", list.ConvertAll(s => SkillBook.Get(s, job).Key)));
            AccountPrefs.Save();
        }

        // 2026-12-07 (user: "스택 남아도 게이지 표시", "익오킬 쿨 시작 시점"): the icon shows the running timer itself -- a stacked VP's recharge while a
        //  charge is still left (the count says it is usable), and Extreme Overkill's cool time from the summon on (the sim starts it there), not hidden
        //  until the finisher. Display only: whether the skill can be cast is decided by the simulation.
        static float SkillUseCooldown(PlayerState player, SkillId skill)
        {
            return RaidAwakeningLink.WaitLeft(
                player,
                SkillBook.Get(skill, player.Job)); // 2026-12-02 r2: a 3rd awakening shows the linked 1st awakening wait
        }

        readonly List<SkillId> visibleCooldowns = new List<SkillId>();
        readonly float[] cooldownRemaining = new float[SkillBook.Count];
        readonly float[] cooldownDuration = new float[SkillBook.Count];
        CharacterJob cooldownJob = (CharacterJob)(-1);
        RaidSimulation cooldownEncounter;
        SkillDef[] cooldownSkills;

        void UpdateVisibleCooldowns(PlayerState player, List<SkillId> pinned)
        {
            bool reset = cooldownEncounter != sim || cooldownJob != player.Job;

            if (reset)
            {
                cooldownEncounter = sim;
                cooldownJob = player.Job;
                cooldownSkills = SkillBook.SkillsForJob(player.Job);
                Array.Clear(cooldownRemaining, 0, cooldownRemaining.Length);
                Array.Clear(cooldownDuration, 0, cooldownDuration.Length);
                cooldownScroll = Vector2.zero;
            }

            visibleCooldowns.Clear();

            if (pinned != null)
            {
                foreach (var id in pinned)
                {
                    visibleCooldowns.Add(id);
                }
            }

            foreach (var def in cooldownSkills)
            {
                if (def.Kind == SkillKind.Basic || def.Kind == SkillKind.Dodge)
                {
                    continue;
                }

                int i = (int)def.Id;
                float left = RaidAwakeningLink.WaitLeft(player, def);

                if (def.BackstepArc != null && sim != null)
                {
                    left = Math.Max(left, (player.EnhancedBackstepUntil - sim.TickIndex) * RaidSimulation.FixedStep);
                }

                // Observe the actual timer so equipment, buffs and the two backstep durations fill at the right rate.
                if (left > cooldownRemaining[i])
                {
                    cooldownDuration[i] = left;

                    if (reset)
                    {
                        var vp = RaidVpEffects.Of(player, def.Id);
                        float nominal = def.BackstepArc != null ? (left > 30 ? 40 : 30) :
                            vp.Charges > 0 ? vp.ChargeSeconds : def.Cooldown * vp.Cool;
                        cooldownDuration[i] = Math.Max(left, nominal);
                    }
                }

                cooldownRemaining[i] = left;
            }
        }

        void DrawTrackedCooldowns(PlayerState player)
        {
            UpdateVisibleCooldowns(player, CooldownPins(player.Job));

            if (visibleCooldowns.Count == 0)
            {
                return;
            }

            PrepareTree();
            // 2026-12-03 PC HUD: one row directly above the quickslot grid. Start pos = center.xui skillCoolTimeDrawStartPos (88,-1)
            // at the HUD's 2x scale (x 432, y 610); icons 40 px, pitch 44; a full row wraps to a second row above it.
            bool pc = originalHud.ContainsKey("pcSlot");
            const float pitch = 44, size = 40;
            float x0 = pc ? 432 : 428, y0 = pc ? 610 : 662, right = pc ? 866 : 856;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((right - x0 + (pitch - size)) / pitch));

            string hovered = null;
            Rect hoveredBox = default(Rect);

            for (int i = 0; i < visibleCooldowns.Count; i++)
            {
                var id = visibleCooldowns[i];
                var def = SkillBook.Get(id, player.Job);
                var box = new Rect(x0 + i % perRow * pitch, y0 - i / perRow * pitch, size, size);
                var icon = new Rect(box.x + 3, box.y + 3, size - 6, size - 6);

                if (pc)
                {
                    OriginalHud("pcSlot", box);
                }
                else if (!OriginalHud("slotSmall", box))
                {
                    UiDraw("hud", 33, box, Color.white);
                }

                HandleCooldownPin(def, box); // alt+click on the pinned icon unpins it
                TreeNode node;

                if (def.BackstepArc != null && visibleNodes.TryGetValue(170, out node))
                {
                    TreeIcon(node, icon);
                }
                else if (cooldownTreeNodes.TryGetValue(id, out node))
                {
                    TreeIcon(node, icon);
                }
                else
                {
                    DrawSkillGlyph(def, icon);
                }

                float left = cooldownRemaining[(int)id], total = cooldownDuration[(int)id];
                var vp = RaidVpEffects.Of(player, id);
                int charges = vp.Charges - player.ChargesUsed[(int)id];

                if (left > 0 && (def.BackstepArc != null || SkillUseCooldown(player, id) > 0))
                {
                    DrawCooldownCover(icon, left, total);
                }
                else if (left > 0 && charges > 0)
                {
                    Fill(new Rect(icon.x, icon.yMax - 3, icon.width * Mathf.Clamp01(1 - left / total), 3), gold);
                }

                if (vp.Charges > 0)
                {
                    Label(icon, charges.ToString(), 11, Color.white, true, TextAnchor.UpperLeft);
                }

                if (id == SkillId.ExtremeOverkill && player.OverkillTime > 0)
                {
                    Label(icon, "재입력", 10, Color.white, true, TextAnchor.MiddleCenter);
                }

                Fill(new Rect(box.xMax - 5, box.y + 2, 3, 3), gold);

                if (box.Contains(Event.current.mousePosition))
                {
                    hovered = def.BackstepArc != null ? "백스텝 강화" : def.Name;
                    hoveredBox = box;
                }
            }

            if (hovered != null)
            {
                var tip = new Rect(hoveredBox.x, hoveredBox.y - 24, Math.Max(86, hovered.Length * 14 + 12), 22);
                Fill(tip, new Color(.04f, .06f, .09f, .94f));
                Label(tip, hovered, 12, Color.white, true, TextAnchor.MiddleCenter);
            }
        }
    }
}
