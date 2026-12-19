using Google.Protobuf.Protocol;
using Server.Game.Map;
using Server.Game.Object;
using System;

namespace Server.Game.Room
{
    public static class TownSpawnService
    {
        private const float LobbySpawnCenterX = 25.79f;
        private const float LobbySpawnCenterY = 0f;
        private const float LobbySpawnScatterX = 6f;
        private const float LobbySpawnScatterY = 1.5f;
        private const int WalkableLobbyAttempts = 12;
        // 2026-12-05: the Seria room start = the carpet centre of the original room (TownTravelRules.PrivateArrivalX / Y).
        private static float MyRoomSpawnX => DnfRaidDemo.TownTravelRules.PrivateArrivalX;
        private static float MyRoomSpawnY => DnfRaidDemo.TownTravelRules.PrivateArrivalY;
        private const float PublicLobbyMinX = 18f;

        private static readonly object Lock = new object();
        private static readonly Random Random = new Random();

        public static void ApplyMyRoomSpawn(Player player, GameRoom room, string reason)
        {
            if (player?.Info?.PosInfo == null)
            {
                return;
            }

            player.IsInPublicTownArea = false;
            player.Info.PosInfo.PosX = MyRoomSpawnX;
            player.Info.PosInfo.PosY = MyRoomSpawnY;
            player.Info.PosInfo.State = PlayerState.Idle;
            player.Info.PosInfo.MoveDir = MoveDir.Right;
            player.UpdateFacing(MoveDir.Right);

            Console.WriteLine($"[TOWN_SPAWN] MyRoom spawn assigned. Reason={reason}, RoomId={room?.RoomId ?? 0}, Player={player.Info.Name}, PlayerId={player.Id}, Pos=({MyRoomSpawnX:0.00},{MyRoomSpawnY:0.00}), Public=False");
        }

        public static void ApplyLobbySpawn(Player player, GameRoom room, string reason)
        {
            if (player?.Info?.PosInfo == null)
            {
                return;
            }

            float x;
            float y;
            string source;

            lock (Lock)
            {
                ResolveLobbySpawn(out x, out y, out source);
            }

            player.IsInPublicTownArea = true;
            player.Info.PosInfo.PosX = x;
            player.Info.PosInfo.PosY = y;
            player.Info.PosInfo.State = PlayerState.Idle;
            player.Info.PosInfo.MoveDir = MoveDir.Right;
            player.UpdateFacing(MoveDir.Right);

            Console.WriteLine($"[TOWN_SPAWN] Lobby spawn assigned. Reason={reason}, RoomId={room?.RoomId ?? 0}, Player={player.Info.Name}, PlayerId={player.Id}, Pos=({x:0.00},{y:0.00}), Source={source}, Public=True");
        }

        public static bool IsPublicLobbyPosition(float x, float y)
        {
            return x >= PublicLobbyMinX &&
                MovementBoundsProvider.TryGet(RoomType.Town, out MovementBoundsMap map) &&
                map.IsWalkable(x, y);
        }

        public static void ApplyGateArrival(Player player, bool publicArea, int contentId = 0)
        {
            player.IsInPublicTownArea = publicArea;
            var position = player.Info.PosInfo;
            // 2026-12-08 Hendon Myre warp / door contents land in their area (TownTravelRules.PublicArrival)
            DnfRaidDemo.TownTravelRules.PublicArrival(contentId, position.PosX, out float publicX, out float publicY);
            position.PosX = publicArea ? publicX : DnfRaidDemo.TownTravelRules.PrivateArrivalX;
            position.PosY = publicArea ? publicY : DnfRaidDemo.TownTravelRules.PrivateArrivalY;
            position.State = PlayerState.Idle;
            position.MoveDir = publicArea ? MoveDir.Right : MoveDir.Left;
            player.UpdateFacing(position.MoveDir);
        }

        private static void ResolveLobbySpawn(out float x, out float y, out string source)
        {
            if (MovementBoundsProvider.TryGet(RoomType.Town, out MovementBoundsMap map))
            {
                for (int i = 0; i < WalkableLobbyAttempts; i++)
                {
                    float candidateX = RandomRange(LobbySpawnCenterX - LobbySpawnScatterX, LobbySpawnCenterX + LobbySpawnScatterX);
                    float candidateY = RandomRange(LobbySpawnCenterY - LobbySpawnScatterY, LobbySpawnCenterY + LobbySpawnScatterY);

                    if (map.IsWalkable(candidateX, candidateY))
                    {
                        x = candidateX;
                        y = candidateY;
                        source = "LobbyScatterWithinMovementBounds";
                        return;
                    }
                }

                if (map.IsWalkable(LobbySpawnCenterX, DnfRaidDemo.TownTravelRules.ExitY))
                {
                    x = LobbySpawnCenterX;
                    y = DnfRaidDemo.TownTravelRules.ExitY;
                    source = "PublicLobbyCentreFallback";
                    return;
                }
            }

            x = RandomRange(LobbySpawnCenterX - LobbySpawnScatterX, LobbySpawnCenterX + LobbySpawnScatterX);
            y = DnfRaidDemo.TownTravelRules.ExitY;
            source = "LobbyScatterFallback";
        }

        private static float RandomRange(float min, float max)
        {
            return min + (float)Random.NextDouble() * (max - min);
        }
    }
}
