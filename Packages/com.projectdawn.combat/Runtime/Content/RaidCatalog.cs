using System;
namespace ProjectDawn.Combat
{
    // Wire IDs are stable and independent of scene/room IDs. Never load client-supplied paths.
    public static class RaidCatalog
    {
        public const int Bakal = 1, Nabel = 2, Training = 3, Ergon = 4; // 3 = 수련의 방 (2026-12-08, RaidSimulation.Training.cs); 4 = 깨어난 숲 (극) (2026-12-11, RaidSimulation.Ergon.cs)

        public static int Normalize(int id) => id == 0 ? Bakal : id;

        public static bool Known(int id) => Normalize(id) == Bakal || id == Nabel || id == Training || id == Ergon;

        public static bool Playable(int id) => Known(id);

        public static string Name(int id) => Normalize(id) == Bakal ? "바칼" : id == Nabel ? "나벨" : id == Training ? "수련의 방" : id == Ergon ? "깨어난 숲 (극)" : "알 수 없는 레이드";

        public static string EntryArea(int id) => Normalize(id) == Bakal ? "기계혁명 전초기지" : id == Nabel ? "태초의 경계" : id == Training ? "헨돈마이어" : id == Ergon ? "아름골" : ""; // Ergon: town 198 <14::ForestOfAwakening_town>, its 극 waiting area (VillageOfLightTown.ErgonDepartureAt, MatchManager)

        public static int RequirePlayable(int id)
        {
            id = Normalize(id);

            if (!Known(id))
            {
                throw new ArgumentOutOfRangeException(nameof(id), "Unknown raid content");
            }

            if (!Playable(id))
            {
                throw new InvalidOperationException("Raid content is not ready");
            }

            return id;
        }
    }
}
