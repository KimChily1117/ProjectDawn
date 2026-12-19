using System;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-12 QA only (--qa-town-sound with --flow-auto, default OFF; run with --sound-on to hear it): the auto flow takes the warp portal
    //  to Hendon Myre (warp content HendonTown.WarpFirst = area 0, map x 2770), then walks back and forth over map x 2600..3400 (키리 2815,
    //  장비 가공 시스템 2688, 445 3022, 칸나 3344 in earshot) for TownSoundQaSeconds while RaidDemoApp.TownSound.cs logs [TOWN_SOUND] enter / roll / play,
    //  then quits. Movement goes through the normal town step rules; no gameplay change.
    public sealed partial class RaidDemoApp
    {
        static readonly bool TownSoundQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-town-sound") >= 0;
        const float TownSoundQaSeconds = 150f;
        float townSoundQaAt = -1f;
        int townSoundQaDir = -1, townSoundQaLogged = -1;

        int TownSoundQaWarp(int content) => TownSoundQa ? HendonTown.WarpFirst : content;

        bool TownSoundQaHold => TownSoundQa && flowPublic && flowHendon;

        Vector2 TownSoundQaDelta(Vector2 delta)
        {
            if (!TownSoundQaHold || flowMe?.PosInfo == null || TownArrivalActive)
            {
                return delta;
            }

            float now = Time.realtimeSinceStartup;

            if (townSoundQaAt < 0f)
            {
                townSoundQaAt = now;
                Debug.Log("[TOWN_SOUND_QA] start area=" + HendonTown.AreaOf(flowMe.PosInfo.PosX));
            }

            if (now - townSoundQaAt > TownSoundQaSeconds)
            {
                Debug.Log("[TOWN_SOUND_QA] done seconds=" + TownSoundQaSeconds + " plays=" + tsPlays + " rolls=" + tsRolls);
                QuitWithEvidence(0);
                return Vector2.zero;
            }

            float mapX = HendonTown.MapX(HendonTown.AreaOf(flowMe.PosInfo.PosX), flowMe.PosInfo.PosX);

            if ((int)(now - townSoundQaAt) % 15 == 0 && (int)(now - townSoundQaAt) != townSoundQaLogged)
            {
                townSoundQaLogged = (int)(now - townSoundQaAt);
                Debug.Log("[TOWN_SOUND_QA] t=" + townSoundQaLogged + " mapX=" + Mathf.RoundToInt(mapX) + " mapY="
                          + Mathf.RoundToInt(HendonTown.MapY(flowMe.PosInfo.PosY)));
            }

            if (mapX < 2600f)
            {
                townSoundQaDir = 1;
            }
            else if (mapX > 3400f)
            {
                townSoundQaDir = -1;
            }

            // a slow stroll: walk 1 s, stand 1 s
            return ((int)(now - townSoundQaAt) & 1) == 0 ? new Vector2(townSoundQaDir, 0) : Vector2.zero;
        }
    }
}
