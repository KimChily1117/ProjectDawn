using System.Collections.Generic;

namespace ProjectDawn.View
{
    // Phase 4.5: the keys of the DungeonMapAssets (Resources/DungeonMaps/<key>.asset) and the picture names behind them. The raid picks a key
    // from the sim state; DungeonMapAssetBuilder (editor) creates the asset of every key listed here. Keys are built once (no per-frame strings).
    public static class FloorKeys
    {
        public const string Arena = "arena", Corridor = "corridor", BakalPhaseTwo = "bakal-phase2";
        public const string NabelArena = "nabel-arena",
            NabelSide = "nabel-side",
            NabelAnima = "nabel-anima",
            NabelAnima2 = "nabel-anima2",
            NabelNightmare = "nabel-nightmare";
        public const string CampMap = "camp1";
        public const string Training = "training"; // 2026-12-08 수련의 방 (map 36250, TrainingRoom/36250)
        public const string Ergon = "ergon"; // 2026-12-11 깨어난 숲 (극) phase 1 boss room (map 100011750, Ergon/100011750)
        // 2026-12-12 은자 에르곤 2페이즈: the moon map 100011751, the sun map 100012217 ([PHASE SHIFT MAP] after a giant), the phase-shift
        //  map 100012655 (Last_PhaseShift f36 .. f41). Pictures by Tools/ImportErgonP2Art.py.
        public const string Ergon2 = "ergon2", Ergon2Light = "ergon2-light", ErgonShift = "ergon-shift";
        public const string Ergon3 = "ergon3"; // 2026-12-12 p3: 은자 에르곤 3페이즈 map 100011752 (Ergon/100011752, p3/tools/compose_p3_room.py)
        // 2026-12-09 던전 설정: one key a map of RaidSimulation.TrainingGeos (TrainingRoom/<map id>)
        public static readonly string[] TrainingMapKeys = { Training, "training-100015073", "training-100010116" };
        // decision 18: Bakal's 3 x 3 rooms on the original maps ((x, y) -> 430 + 3y + x; phase 2 759 + 3y + x via 931), plus room (2,3) = 931
        public static readonly string[] BakalP1Rooms =
        {
            "100007430",
            "100007431",
            "100007432",
            "100007433",
            "100007434",
            "100007435",
            "100007436",
            "100007437",
            "100007438"
        };
        public static readonly string[] BakalP2Rooms =
        {
            "100007759",
            "100007760",
            "100007761",
            "100007762",
            "100007763",
            "100007764",
            "100007765",
            "100007766",
            "100007767"
        };
        public const string BakalExtraRoom = "100007931";
        // the dragon dungeon's rooms (BakalMapKey) and the road's four maps (BakalPreludeMaps)
        public static readonly string[] DragonRoomMaps =
        {
            "100007445",
            "100007439",
            "100007459",
            "100007446",
            "100007497",
            "100007498",
            "100007499",
            "100007500"
        };
        public static readonly string[] DragonWideMaps =
        {
            "100007440_wide",
            "100007456_wide",
            "100007451_wide"
        }; // Skasa, Hismar, Spirazzi
        public const string HismarSecondWide = "100007457_wide";
        public const string HismarPhaseWide = "100007458_wide";
        // 2026-12-09 restore round 8: Spirazzi's eight side maps 100007447..455 by map index m = x + (y - 1) * 3 (m 4 = the boss map 451: null)
        public static readonly string[] SpirazziSideWide =
        {
            "100007447_wide", "100007448_wide", "100007449_wide", "100007450_wide", null, "100007452_wide", "100007453_wide", "100007454_wide",
            "100007455_wide"
        };
        public static readonly string[] SkasaMazeWide = { "100007439_wide", "100007441_wide" }; // 2026-12-09 restore round 7: Skasa's maze side maps // 2026-12-09 restore round 6: Hismar's phase-2 floor (PhaseShift frame 15)
        public static readonly string[] EldirFrenzyRooms = { "100012616", "100012618", "100012622", "100012624" };
        public static readonly string[] EldirEdgeRooms = { "100012617", "100012619", "100012621", "100012623" };
        public const string EldirPhaseOne = "100012615", EldirPhaseTwo = "100012620";
        public static readonly string[] StageNames = { "anima_stage", "eldir_stage", "nabel_floor" };   // NabelExpansion/<name> (PNG text)
        public const string NamedAnima2Stage = "NabelExpansionExtra/anima2_stage",
            NamedEldir2Stage = "NabelExpansionExtra/eldir2_stage",
            PhaseTwoBackground = "NabelCinematic/phase2_background";

        static readonly Dictionary<string, string> bakalKeys = new Dictionary<string, string>();
        static readonly Dictionary<string, string> eldirKeys = new Dictionary<string, string>();
        static readonly string[] fieldKeys = new string[49];

        static FloorKeys()
        {
            foreach (var list in new[] { BakalP1Rooms, BakalP2Rooms, DragonRoomMaps, DragonWideMaps })
            {
                foreach (var name in list)
                {
                    bakalKeys[name] = "bakal-" + name;
                }
            }

            foreach (var list in new[] { EldirFrenzyRooms, EldirEdgeRooms, new[] { EldirPhaseOne, EldirPhaseTwo } })
            {
                foreach (var id in list)
                {
                    eldirKeys[id] = "nabel-eldir-" + id;
                }
            }

            bakalKeys[BakalExtraRoom] = "bakal-" + BakalExtraRoom;
            bakalKeys[HismarSecondWide] = "bakal-" + HismarSecondWide;
            bakalKeys[HismarPhaseWide] = "bakal-" + HismarPhaseWide;

            foreach (var name in SkasaMazeWide)
            {
                bakalKeys[name] = "bakal-" + name;
            }

            foreach (var name in SpirazziSideWide)
            {
                if (name != null)
                {
                    bakalKeys[name] = "bakal-" + name; // 2026-12-09 restore round 8
                }
            }
            bakalKeys[CampMap] = "bakal-" + CampMap;
        }

        // key of a BakalRaidMaps picture by its file name, null when the name is not one the raid uses
        public static string Bakal(string name)
        {
            string key;
            return name != null && bakalKeys.TryGetValue(name, out key) ? key : null;
        }

        public static IEnumerable<string> BakalNames()
        {
            return bakalKeys.Keys;
        }

        // key of an Eldir room map by its picture id (NabelArena/<id>), null when the id is not one the raid uses
        public static string Eldir(string mapId)
        {
            string key;
            return mapId != null && eldirKeys.TryGetValue(mapId, out key) ? key : null;
        }

        public static IEnumerable<string> EldirIds()
        {
            return eldirKeys.Keys;
        }

        public static string NabelField(int cell, string cellName)
        {
            if (cell < 0 || cell >= fieldKeys.Length)
            {
                return null;
            }

            return fieldKeys[cell] ?? (fieldKeys[cell] = "nabel-field-" + cellName.ToLowerInvariant());
        }

        public static string NabelStage(int stage, bool phaseTwo)
        {
            return "nabel-stage-" + stage + (phaseTwo ? "-p2" : "");
        }
        static readonly string[] stageKeys =
        {
            "nabel-stage-0",
            "nabel-stage-1",
            "nabel-stage-2",
            "nabel-stage-0-p2",
            "nabel-stage-1-p2",
            "nabel-stage-2-p2"
        };

        public static string StageKey(int stage, bool phaseTwo)
        {
            return stageKeys[(phaseTwo ? 3 : 0) + stage];
        }
    }
}
