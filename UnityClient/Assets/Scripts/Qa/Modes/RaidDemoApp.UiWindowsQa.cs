using System;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-06 phase 4.9 follow-up 3: --qa-ui-windows (auto flow client, private town after equipping): opens each uGUI window of this
    //  round through the same state the keys / buttons set, captures it, then lets the flow go on (warp portal -> raid).
    //  ui-chat-typing.png (input open, text typed through the real IMGUI TextField events), ui-chat-sent.png, ui-inventory.png,
    //  ui-inventory-tip.png (tooltip of the first bag item / worn cell), ui-skill.png, ui-skill-select.png (first usable skill selected: info +
    //  replay), ui-skill-tab2.png (VP tab), ui-option.png (화면), ui-option-tab2.png (이펙트), ui-option-sound.png, ui-option-combo.png
    //  (화면 해상도 list open), ui-hotkey.png (단축키 설정 opened from the option window; follow-up 4),
    //  ui-command.png (the skill command window opened from the skill window menu 커맨드 변경).
    public sealed partial class RaidDemoApp
    {
        int uwqStep = -1;
        float uwqAt;
        static readonly bool UwqOn = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-ui-windows") >= 0;

        bool UiWindowsQa()
        {
            if (!UwqOn || uwqStep >= 100)
            {
                return false;
            }

            float now = Time.realtimeSinceStartup;

            if (uwqStep < 0)
            {
                if (TownArrivalActive || chatContext == null)
                {
                    return true;
                }

                uwqStep = 0;
                uwqAt = now + 1f;
                inventoryWindow = skillWindow = false;
            }

            if (now < uwqAt)
            {
                return true;
            }

            FlowRecord("UiWindowsQa step=" + uwqStep);

            switch (uwqStep)
            {
                case 0:
                    chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
                    chatQaKeys.Enqueue(new Event { type = EventType.KeyUp, keyCode = KeyCode.Return });
                    foreach (char c in "원본 채팅창 확인")
                    {
                        chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, character = c });
                    }

                    UwqNext(1.5f);
                    break;
                case 1:
                    Capture("ui-chat-typing.png");
                    UwqNext(.4f);
                    break;
                case 2:
                    chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
                    chatQaKeys.Enqueue(new Event { type = EventType.KeyUp, keyCode = KeyCode.Return });
                    UwqNext(1.5f);
                    break;
                case 3:
                    Capture("ui-chat-sent.png");
                    inventoryWindow = true;
                    UwqNext(1.2f);
                    break;
                case 4:
                    Capture("ui-inventory.png");
                    uiInvTipKey = piBag.Count > 0 ? PiItemKey(piBag[0]) : piSlotTip[PiWeaponSlot];
                    UwqNext(.5f);
                    break;
                case 5:
                    uiInvTipKey = piBag.Count > 0 ? PiItemKey(piBag[0]) : piSlotTip[PiWeaponSlot];
                    Capture("ui-inventory-tip.png");
                    UwqNext(.4f);
                    break;
                case 6:
                    uiInvTipKey = 0;
                    inventoryWindow = false;
                    UwqSkill(true);
                    UwqNext(1.2f);
                    break;
                case 7:
                    Capture("ui-skill.png");
                    UwqNext(.4f);
                    break;
                case 8:
                    UskQaSelect();
                    UwqNext(.8f);
                    break;
                case 9:
                    Capture("ui-skill-select.png");
                    UwqNext(.4f);
                    break;
                case 10:
                    UwqSkill2();
                    UwqNext(.8f);
                    break;
                case 11:
                    Capture("ui-skill-tab2.png");
                    UwqNext(.4f);
                    break;
                case 12:
                    UwqSkill(false);
                    UwqOption(true);
                    UwqNext(1.2f);
                    break;
                case 13:
                    Capture("ui-option.png");
                    UwqNext(.4f);
                    break;
                case 14:
                    UwqOption2();
                    UwqNext(.8f);
                    break;
                case 15:
                    Capture("ui-option-tab2.png");
                    UwqNext(.4f);
                    break;
                case 16:
                    goTab = 2;
                    UwqNext(.8f);
                    break;
                case 17:
                    Capture("ui-option-sound.png");
                    UwqNext(.4f);
                    break;
                case 18:
                    goTab = 0;
                    UwqNext(.5f);
                    break;
                case 19:
                    if (goComboList != null)
                    {
                        goComboList.gameObject.SetActive(true);
                    }

                    UwqNext(.6f);
                    break;
                case 20:
                    Capture("ui-option-combo.png");
                    UwqNext(.4f);
                    break;
                case 21:
                    if (goComboList != null)
                    {
                        goComboList.gameObject.SetActive(false);
                    }

                    UwqNext(.4f);
                    break;
                case 22:
                    optionWindow = false;
                    GoOpenHotkeys();
                    UwqNext(1.2f);
                    break; // = the option window's 단축키 설정 button
                case 23:
                    Capture("ui-hotkey.png");
                    UwqNext(.4f);
                    break;
                case 24:
                    uhkSlot = 7;
                    UwqNext(.6f);
                    break; // 스킬 슬롯 단축키 1 waits for a key: focus box on its cap
                case 25:
                    Capture("ui-hotkey-wait.png");
                    UwqNext(.4f);
                    break;
                case 26:
                    uhkSlot = -1;
                    hotkeyWindow = false;
                    UwqSkill(true);
                    UwqNext(1.2f);
                    break;
                case 27:
                    UskQaSelect();
                    UwqNext(.5f);
                    break;
                case 28:
                    {
                        var cmd = uskView != null ? uskView.Button("4003") : null;

                        if (cmd != null && cmd.Clicked != null)
                        {
                            cmd.Clicked();
                        }
                        else
                        {
                            OpenSkillCommands();
                        }
                    }
                    UwqNext(1f);
                    break; // 메뉴 -> 커맨드 변경
                case 29:
                    Capture("ui-command.png");
                    UwqNext(.4f);
                    break;
                case 30:
                    CloseSkillCommands();
                    UwqNext(.5f);
                    break;
                default:
                    uwqStep = 100;
                    flowAt = Time.realtimeSinceStartup - 4.5f;
                    FlowRecord("UiWindowsQaDone");
                    return false;
            }

            return true;
        }

        void UwqNext(float wait)
        {
            uwqStep++;
            uwqAt = Time.realtimeSinceStartup + wait;
        }

        void UwqSkill(bool on)
        {
            skillWindow = on;
        }

        void UwqSkill2()
        {
            uskTab = 1;
        } // follow-up 4: the VP tab (skilltab2)
        void UwqOption(bool on)
        {
            optionWindow = on;
            goTab = 0;
        }

        void UwqOption2()
        {
            goTab = 1;
        }
    }
}
