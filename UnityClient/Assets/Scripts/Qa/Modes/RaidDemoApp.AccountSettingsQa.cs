using System;
using System.Globalization;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // QA only (--qa-account-settings set|check with --flow --flow-auto): "set" changes one of each personal setting through its own
        //  window's code and leaves; "check" logs in (on a PC without local settings) and captures the skill, key and option windows.
        static readonly int AccountSettingsQaArg = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-account-settings");
        int asqStep;
        float asqAt;

        void UpdateAccountSettingsQa()
        {
            if (AccountSettingsQaArg < 0 || !AtTown || flowMe == null || Time.realtimeSinceStartup < asqAt) return;
            bool set = Environment.GetCommandLineArgs()[AccountSettingsQaArg + 1] == "set";
            int skill = (int)SkillId.Berserk;

            switch (asqStep++)
            {
                case 0:
                    break;
                case 1:
                    AccountSettingsQaRecord("before");
                    if (!set) { skillWindow = true; break; }
                    options.SetVolume(.35f);
                    GoLoad();
                    goShakePower = 40;
                    GoSave();
                    ToggleCommandSeal(skill);
                    ToggleCooldownTrack((SkillId)skill);
                    SaveVpChoice(SkillId.HardAttack, 1);
                    Assign(0, slots[1]);
                    LoadSlotBindings();
                    uhkKeys = UhkKeysWithEquipment(customSlotKeys, KeyCode.LeftShift);
                    (uhkKeys[0], uhkKeys[1]) = (uhkKeys[1], uhkKeys[0]);
                    UhkApply();
                    AccountSettingsQaRecord("set");
                    break;
                case 2:
                    if (!set) Capture("skill.png");
                    break;
                case 3:
                    if (!set) { skillWindow = false; optionWindow = true; }
                    break;
                case 4:
                    if (!set) Capture("option.png");
                    break;
                case 5:
                    QuitWithEvidence(errors == 0 ? 0 : 1);
                    break;
                default:
                    return;
            }

            asqAt = Time.realtimeSinceStartup + 1.5f;
        }

        void AccountSettingsQaRecord(string name)
        {
            LoadSkillCommands();
            LoadSlotBindings();
            GoLoad();
            FlowRecord("AccountSettingsQa " + name + " volume=" + options.MasterVolume.ToString("0.##", CultureInfo.InvariantCulture) + " shake=" + goShakePower
                + " sealed=" + string.Join(",", commandSealed) + " commands=" + commandBindings.Count + " alerts=" + string.Join(",", CooldownPins(LocalJob))
                + " vp=" + LoadVpChoices()[(int)SkillId.HardAttack] + " slots=" + string.Join(",", slots) + " keys=" + string.Join(",", customSlotKeys)
                + " equip=" + customEquipmentKey);
        }
    }
}
