using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-20 QA switches for the revive / Esc menu / chat round (Research/QOL-ESC-CHAT-REVIVE-20261120.md). Both are OFF unless passed.
    //  --revive-qa : the flow-auto bot stands still (dies to the boss), does not auto-revive, and when dead presses F5 ONCE through the real
    //                key latch on a frame that runs no fixed tick (the frames the old per-frame reset lost); logs [REVIVE_QA] per press.
    //  --esc-qa    : flow-auto walks the Esc menu: town chat (new message / faded / typing) -> menu -> 게임설정 -> 캐릭터선택 -> menu on the
    //                character list -> 로그인 화면으로 -> login again -> raid -> menu -> 캐릭터선택 confirm -> character list -> 게임종료.
    public sealed partial class RaidDemoApp
    {
        readonly bool reviveQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--revive-qa") >= 0;
        readonly bool escQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--esc-qa") >= 0;
        bool rqWaiting;
        float rqDeadSince = -1, rqPressAt;
        int rqPresses, rqRevived, rqFailed;
        bool rqSummary;

        // called where F5 is read (inside the gameplay input gate, before this frame's fixed ticks run)
        bool ReviveQaPressFrame()
        {
            if (!reviveQa || sim == null || net?.Dawn == null || !AtRaid || net.LocalPlayerId < 0 || net.LocalPlayerId >= sim.Players.Count)
            {
                return false;
            }

            var p = sim.Players[net.LocalPlayerId];
            float now = Time.realtimeSinceStartup;

            if (p.Hp > 0)
            {
                if (rqWaiting)
                {
                    rqWaiting = false;
                    rqRevived++;
                    Debug.Log("[REVIVE_QA] revived n=" + rqPresses + " afterMs=" + Mathf.RoundToInt((now - rqPressAt) * 1000) + " hp=" + p.Hp + " charges=" + sim.ReviveCharges);
                    Capture("revive-qa-revived-" + rqPresses + ".png");
                }

                rqDeadSince = -1;
                return false;
            }

            if (rqWaiting)
            {
                if (now - rqPressAt > 3f)
                {
                    rqWaiting = false;
                    rqFailed++;
                    Debug.Log("[REVIVE_QA] NOT revived 3 s after press n=" + rqPresses + " charges=" + sim.ReviveCharges);
                }

                return false;
            }

            if (sim.ReviveCharges <= 0)
            {
                if (!rqSummary)
                {
                    rqSummary = true;
                    Debug.Log("[REVIVE_QA] summary presses=" + rqPresses + " revived=" + rqRevived + " failed=" + rqFailed);
                }

                return false;
            }

            if (rqDeadSince < 0)
            {
                rqDeadSince = now;
                Capture("revive-qa-dead-" + (rqPresses + 1) + ".png");
            }

            if (now - rqDeadSince < 1.5f)
            {
                return false;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, .12f);

            if (accumulator + dt >= RaidSimulation.FixedStep)
            {
                return false;   // only frames without a tick
            }

            rqWaiting = true;
            rqPressAt = now;
            rqPresses++;
            Debug.Log("[REVIVE_QA] press n=" + rqPresses + " frame=" + Time.frameCount + " tickThisFrame=False legacyWouldDrop=True accumulatorMs=" + (accumulator * 1000f).ToString("F2") + " frameMs=" + (dt * 1000f).ToString("F2") + " charges=" + sim.ReviveCharges + " tick=" + sim.TickIndex);
            return true;
        }
        // the bot only stands still; the revive bit comes from the latch
        bool lastLatchRevive;   // what the F5 latch gave this tick (the auto bot's command replaces the human one)
        PlayerCommand ReviveQaCommand(PlayerCommand cmd) => reviveQa && AtRaid
            ? new PlayerCommand { PlayerId = cmd.PlayerId, Revive = lastLatchRevive }
            : cmd;

        void ReviveQaSummaryOnLeave()
        {
            if (reviveQa && !rqSummary && rqPresses > 0)
            {
                rqSummary = true;
                Debug.Log("[REVIVE_QA] summary presses=" + rqPresses + " revived=" + rqRevived + " failed=" + rqFailed);
            }
        }

        // ---- --esc-qa ---------------------------------------------------------------------------------------------------------------------
        int eqStep;
        float eqAt;

        void EqNext(string capture = null)
        {
            if (capture != null)
            {
                Capture(capture);
            }

            eqStep++;
            eqAt = Time.realtimeSinceStartup;
            Debug.Log("[ESC_QA] step " + eqStep + (capture != null ? " " + capture : ""));
        }

        // true = hold flow-auto's own steps (pure check; the steps run in UpdateEscQa every frame, menu open or not)
        bool EscQaHold() => escQa && flowAuto && (eqStep == 0 ? AtTown : eqStep != 17);

        void UpdateEscQa()
        {
            if (!escQa || !flowAuto)
            {
                return;
            }

            float age = Time.realtimeSinceStartup - eqAt;

            // a capture is read at the end of the frame it is requested in, so every action runs a few frames after the capture before it
            switch (eqStep)
            {
                case 0:
                    if (AtTown && !flowBusy && flowMe != null && chatContext != null && Time.realtimeSinceStartup - flowAt > 3)
                    {
                        QueueChatQa("채팅 흐림 확인");
                        EqNext();
                    }
                    break;
                case 1:
                    if (age > 1.5f)
                    {
                        EqNext("chat-new-message.png");
                    }

                    break;
                case 2:
                    if (age > 8f)
                    {
                        EqNext("chat-faded.png");
                    }

                    break;
                case 3:
                    if (age > .3f)
                    {
                        chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
                        chatQaKeys.Enqueue(new Event { type = EventType.KeyUp, keyCode = KeyCode.Return });
                        EqNext();
                    }
                    break;
                case 4:
                    if (age > 1f)
                    {
                        EqNext("chat-typing.png");
                    }

                    break;
                case 5:
                    if (age > .3f)
                    {
                        CloseChat();
                        EqNext();
                    }
                    break;
                case 6:
                    if (age > 1f)
                    {
                        pauseMenu = true;
                        EqNext();
                    }
                    break;
                case 7:
                    if (age > 1f)
                    {
                        EqNext("esc-town.png");
                    }

                    break;
                case 8:
                    if (age > .3f)
                    {
                        SmRun(0);
                        EqNext();
                    }
                    break;
                case 9:
                    if (age > 1f)
                    {
                        EqNext("esc-settings.png");
                    }

                    break;
                case 10:
                    if (age > .3f)
                    {
                        optionWindow = false;
                        EqNext();
                    }
                    break;
                case 11:
                    if (age > .5f)
                    {
                        SmRun(3);
                        EqNext();
                    }
                    break;
                case 12:
                    if (AtCharacters && !flowBusy && flowCharacters.Count > 0 && age > 1.5f)
                    {
                        EqNext("esc-characters.png");
                    }

                    break;
                case 13:
                    if (age > .3f)
                    {
                        pauseMenu = true;
                        EqNext();
                    }
                    break;
                case 14:
                    if (age > 1f)
                    {
                        EqNext("esc-characters-menu.png");
                    }

                    break;
                case 15:
                    if (age > .3f)
                    {
                        EscLogout();
                        EqNext();
                    }
                    break;
                case 16:
                    if (AtLoginScreen && !flowBusy && age > 1.5f)
                    {
                        EqNext("esc-login.png");
                    }

                    break;
                case 17:
                    if (AtRaid && Time.realtimeSinceStartup - flowRaidAt > 12f)
                    {
                        pauseMenu = true;
                        EqNext();
                    }
                    break;
                case 18:
                    if (age > 1f)
                    {
                        EqNext("esc-raid.png");
                    }

                    break;
                case 19:
                    if (age > .3f)
                    {
                        SmRun(3);
                        EqNext();
                    }
                    break;
                case 20:
                    if (age > 1f)
                    {
                        EqNext("esc-raid-confirm.png");
                    }

                    break;
                case 21:
                    if (age > .3f)
                    {
                        SmConfirmAccept();
                        EqNext();
                    }
                    break;
                case 22:
                    if (AtCharacters && !flowBusy && flowCharacters.Count > 0 && age > 1.5f)
                    {
                        EqNext("esc-raid-to-characters.png");
                    }

                    break;
                case 23:
                    if (age > .3f)
                    {
                        pauseMenu = true;
                        EqNext();
                    }
                    break;
                case 24:
                    if (age > 1f)
                    {
                        EqNext("esc-quit-menu.png");
                    }

                    break;
                case 25:
                    if (age > .5f)
                    {
                        Debug.Log("[ESC_QA] done -> 게임종료");
                        EqNext();
                        SmRun(6);
                    }
                    break;
            }
        }
    }
}
