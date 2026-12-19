using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-11 QA only (--qa-ergon-route with --flow-auto, default OFF): the auto flow takes the 깨어난 숲 (극) way like a player --
    //  Seria room -> warp portal banner "깨어난 숲" (content 13) -> 아름골 Wait1 -> walks into Wait1's left door -> the 극 waiting area, where the
    //  ordinary auto flow captures the 공격대 생성 window (town-public.png) and asks for the match (content 4 through FlowTownContentId).
    //  Captures: village-wait1.png once in Wait1 after the arrival picture. Movement goes through the normal town step / door rules and the
    //  server confirms every area change; no gameplay change.
    public sealed partial class RaidDemoApp
    {
        static readonly bool ErgonRouteQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-ergon-route") >= 0;
        float ergonRouteWait1At = -1;
        bool ergonRouteWait1Shot;

        // the warp portal entry the auto flow hovers / picks (RaidDemoApp.WarpPortal.cs WarpPortalAutoStep)
        int QaWarpContent => ErgonRouteQa ? VillageOfLightTown.WarpContent : FlowWantsNabel ? 2 : 1;

        // FlowAutoTown waits (no raid window capture / match) until the walk reached the 극 waiting area and its NPC shot is taken
        bool ErgonRouteHold => ErgonRouteQa && flowPublic && flowVillage && (!FlowVillageDeparture || !ergonRouteExDone);
        bool ergonRouteExDone;
        float ergonRouteExAt = -1;

        // FlowTownUpdate: in Wait1, after a short look, down to the lower walk band, then left into the door to the 극 waiting area;
        //  there, with the raid window closed, left to the NPCs (map x 800), village-exwait.png, then the window reopens and the auto flow goes on.
        Vector2 ErgonRouteTownDelta(Vector2 delta)
        {
            if (!ErgonRouteHold || flowMe?.PosInfo == null || TownArrivalActive)
            {
                return delta;
            }

            float now = Time.realtimeSinceStartup;

            if (FlowVillageDeparture)
            {
                rmOpen = false;

                if (VillageOfLightTown.MapX(VillageOfLightTown.WaitingArea, flowMe.PosInfo.PosX) > 800)
                {
                    return Vector2.left;
                }

                if (ergonRouteExAt < 0)
                {
                    ergonRouteExAt = now;
                }

                if (now - ergonRouteExAt > 1.2f)
                {
                    Capture("village-exwait.png");
                    ergonRouteExDone = true;
                    rmOpen = true;
                    flowAt = now; // the ordinary auto flow's raid window capture / match timers start here
                }

                return Vector2.zero;
            }

            if (ergonRouteWait1At < 0)
            {
                ergonRouteWait1At = now;
            }

            if (!ergonRouteWait1Shot)
            {
                if (now - ergonRouteWait1At < 1.5f)
                {
                    return Vector2.zero;
                }

                ergonRouteWait1Shot = true;
                Capture("village-wait1.png");
                return Vector2.zero;
            }

            float mapY = VillageOfLightTown.MapY(flowMe.PosInfo.PosY);
            return mapY < 330 ? new Vector2(0, -1) : Vector2.left;
        }
    }
}
