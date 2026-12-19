using System;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        RaidOptionsManager options;
        RaidAudioManager audioManager;
        bool ownsAudio;
        float masterVolume => options.MasterVolume;
        bool audioMuted => options.Muted;
        bool testMuted => options.TestMuted;

        void LoadAudioOptions()
        {
            if (Context != null && Context.Audio != null)
            {
                options = Context.Audio.Options;
                audioManager = Context.Audio.Core;
            } // phase 2: owned by AudioManager (Boot.unity)
            else
            {
                options = RaidOptionsManager.Load(Environment.GetCommandLineArgs());
                audioManager = new RaidAudioManager(gameObject, options);
                ownsAudio = true;
            } // editor checks without AppRoot
            Debug.Log("[AUDIO_OPTIONS] volume=" + options.EffectiveVolume + " testMuted=" + testMuted);
        }

        void UpdateOptions()
        {
            if (ClearCinematicActive || ChatBlocksInput || commandWindow || CommandEscapeHandled)
            {
                return;
            }

            if (!Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }

            if (flowMode && AtCharacters && (pcScreen != 0 || pcNamePopup))
            {
                return; // the creation screens use Esc themselves
            }

            if (nabelBoardOpen)
            {
                return; // the board closes itself on Esc (RaidDemoApp.NabelBoard.cs)
            }

            if (farmShopOpen)
            {
                if (boxItem != null) CloseSupplyBox();
                else farmShopOpen = false;
                return;
            }

            if (townDestinationOpen && AtTown && !flowPublic)
            {
                townDestinationOpen = false;
                return;
            } // 2026-12-05 Esc closes the warp portal window (RaidDemoApp.WarpPortal.cs)
            if (HotkeyEscape())
            {
                return; // 2026-12-06 follow-up 4: the key setting window (RaidDemoApp.UiHotkey.cs)
            }

            if (inGame && (InTrainingRoom && tdResult != 0 || tdReport))
            {
                // 2026-12-09 수련의 방: the result window, then the 전투 리포트 close first
                if (tdResult != 0)
                {
                    tdResult = 0;
                }
                else
                {
                    tdReport = false;
                }

                return;
            }

            if (optionWindow)
            {
                optionWindow = false;
                return;
            } // 2026-12-06 the option window closes first (RaidDemoApp.UiOption.cs)
            if (GoldTradeEscape())
            {
                return; // 2026-12-06 shop / trade windows (RaidDemoApp.GoldTrade.cs)
            }

            if (VaultMailEscape())
            {
                return; // 2026-12-06 vault / mailbox windows close one per Esc, top first (RaidDemoApp.VaultMail.cs)
            }

            if (InterfereEscape() || ForestAskEscape() || SystemMenuEscape())
            {
                return; // 2026-11-20 confirm / settings close first (RaidDemoApp.SystemMenu.cs)
            }

            if (AnyWindow)
            {
                skillWindow = inventoryWindow = infoWindow = false;
                return;
            }

            if (showHelp)
            {
                showHelp = false;
                return;
            }

            pauseMenu = !pauseMenu;
            smConfirm = SmAction.None;
            runInput.Reset();
            ResetSkillCommandInput();

            if (pauseMenu && flowAuto)
            {
                FlowRecord("EscMenuOpened stage=" + FlowStageName);
            }
        }
    }
}
