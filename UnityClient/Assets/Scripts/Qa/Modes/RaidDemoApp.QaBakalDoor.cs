using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-07 QA only (PROJECT_DAWN_QA_BAKAL_DOOR=1, default OFF): live check of the Bakal 3 x 3 door rule (RaidSimulation.BakalDoorPassable,
    //  master 60bea8fb). In Bakal's fight the auto bot walks into the right side door of Bakal's room and, once outside, back in; it attacks
    //  nothing there (elsewhere the ordinary auto bot plays). Every second and on every room change it logs [QA_BAKAL_DOOR] room / path gate colour / pathgate appendage (mark) / the shared
    //  door rule for the right door, so the log shows whether a player without a mark stays in and one with a mark leaves (RoomEnter is the
    //  server's own room travel, UpdateRoomTravel). The server alone decides the travel.
    public sealed partial class RaidDemoApp
    {
        static readonly bool QaBakalDoor = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_BAKAL_DOOR") == "1";
        int qaBdLastRoom = -1, qaBdLastLog = -1000;

        PlayerCommand QaBakalDoorCommand()
        {
            int id = net.LocalPlayerId;
            var p = sim.Players[id];
            var c = new PlayerCommand { PlayerId = id };
            int boss = sim.BossRoomId;
            bool inBoss = p.RoomId == boss;
            bool mark = sim.BakalHasPathgateAppendage(p.Id), pass = sim.BakalDoorPassable(p.Id, boss, 1, 0);

            if (p.RoomId != qaBdLastRoom || sim.TickIndex - qaBdLastLog >= 60)
            {
                Debug.Log(FormattableString.Invariant($"[QA_BAKAL_DOOR] tick={sim.TickIndex} room={p.RoomId} bossRoom={boss} gate={sim.BakalPathGate} mark={(mark ? 1 : 0)} rightDoorPassable={(pass ? 1 : 0)} x={p.Position.x:F2} y={p.Position.y:F2} hp={p.Hp}{(p.RoomId != qaBdLastRoom ? " CHANGED" : "")}"));
                qaBdLastRoom = p.RoomId;
                qaBdLastLog = sim.TickIndex;
            }

            if (p.Hp <= 0)
            {
                return c;
            }

            bool right = p.RoomId == RaidSimulation.NeighborRoom(boss, 1, 0);

            if (!inBoss && !right)
            {
                return null; // elsewhere (the road, the board, other rooms): the ordinary auto bot
            }

            c.Run = true;
            c.Move = inBoss ? new Vector2(1, 0) : new Vector2(-1, 0);
            return c;
        }
    }
}
