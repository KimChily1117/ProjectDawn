using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-02 Squad mode: two modes for the bots, switched with L (or a click on the label above the party list).
    //  공격 모드 (default) = the bots go to targets and attack; 이동 모드 = they run onto the player's position, overlap him and do not attack
    //  (the Muse bot still keeps her buffs up). The mode is sent as a PlayerCommand.SquadMode (Buttons bits 28..29, absolute set), the server
    //  sim applies it to every bot (RaidContentState.SquadFollow, RaidSquadBots.cs). The label shows the local choice; it is re-sent every 2 s
    //  so a lost packet or a reconnect cannot leave the server on the other mode.
    public sealed partial class RaidDemoApp
    {
        bool squadRaid;            // the current raid was entered through the squad button
        bool squadFollow;          // local choice: true = 이동 모드
        int squadModeLatch;        // 0 nothing to send, 1 attack, 2 follow
        float squadResendAt;

        void ToggleSquadMode()
        {
            squadFollow = !squadFollow;
            squadModeLatch = squadFollow ? 2 : 1;
            squadResendAt = Time.unscaledTime + 2f;
        }

        void LatchSquadModeKey()
        {
            if (squadRaid && Input.GetKeyDown(KeyCode.L))
            {
                ToggleSquadMode();
            }
        }

        PlayerCommand ApplySquadModeCommand(PlayerCommand cmd)
        {
            if (!squadRaid)
            {
                return cmd;
            }

            if (squadModeLatch == 0 && Time.unscaledTime >= squadResendAt)
            {
                squadModeLatch = squadFollow ? 2 : 1;
                squadResendAt = Time.unscaledTime + 2f;
            }

            if (squadModeLatch != 0)
            {
                cmd.SquadMode = squadModeLatch;
                squadModeLatch = 0;
            }

            return cmd;
        }

        void DrawSquadMode()
        {
            if (!squadRaid)
            {
                return;
            }

            var r = new Rect(980, 729, 275, 16);
            Label(r, "스쿼드 · " + (squadFollow ? "이동 모드 (따라오기)" : "공격 모드") + "  [L] 전환", 12, squadFollow ? gold : cyan);

            if (!ChatBlocksInput && !pauseMenu && !showHelp && !AnyWindow && GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                ToggleSquadMode();
            }
        }
    }
}
