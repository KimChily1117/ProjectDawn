#nullable disable
using System;
using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 (user: "깨어난 숲 극 난이도만" -- 은자 에르곤 극, phases in the original order 1 -> 2 -> 3): content skeleton of phase 1 =
    //  raid content 4 (RaidCatalog.Ergon). Original data (Research/ergon-extreme-20261211/, skeleton/ notes):
    //   - Hermitage_Extreme_1.dgn 100004079: [maze info] 3x1 `boss` 0 0 100011749 (hermitage_start), `map` 1 0 100011750 (hermitage_phase_1),
    //     `map` 2 0 100012655 (hermitage_phase_1_shift); [start map] 1 0; [dungeon timeout] 3600 0; [limit party count] 4.
    //   - the fight room = 100011750_hermitage_phase_1.map: [monster] 109016918 1 0 927 307 0 1 1 `[fixed]` `[boss]`, [dungeon start area]
    //     472 311 200 150, [sound] M_AMBIENT_MUSIC_01 / AMB_HERMITAGE_FOREST_01, [map tile] compression 70 rows x 98 cols: rows 15..47 all
    //     walkable (map y 180..576, x 0..1568). 100012655 is its [phase shift map] (phase 1 -> 100012655, ALPHA 800 ms, hide pathgate) --
    //     not built; 100011749 holds only pathgates (the room the dgn calls `boss`). DungeonRooms.ErgonPhase1 (Tools/GenerateDungeonRooms.py).
    //   - monster 109016918 = contents/2024/forestofawakening/monster/extreme/ergon_phase_1/ergon_phase_1.mob: [name] <7::Ergon_Phase_1_Name_
    //     109016916> "은자 에르곤", [level] 135, [face image] Monster/monsterFace.img 2415, [waiting action] Action/Stay_Nobox.act,
    //     [init visible hide], [neutralize info] hp percent gauge 150 (not built: the gauge is held at 0 below).
    //   - Stay.act [BASE ANI] Stay.ani: 12 frames x 120 ms (HermitErgon_01_chara.img 0..5 twice), [DAMAGE BOX] -50 -30 0 100 50 179 on every
    //     frame; Stay_Nobox.ani = the same frames with [RGBA] alpha 0 and no [DAMAGE BOX] (the hidden boss before Incoming_Extreme.act).
    //  2026-12-11 stage 1 of the AI (Research/ergon-extreme-20261211/stage1/STAGE1.md): ergon_idle.lua + proc.act + the 7 AI normal attacks
    //   (RaidSimulation.ErgonAi.cs / ErgonActs.cs / ErgonObjects.cs). The skeleton rules below still hold where the AI does not replace them.
    //  PROJECT RULES (skeleton, until the AI from Research/ergon-extreme-20261211/P1-SPEC.md is built):
    //   - the boss stands at the map's [monster] point and is visible and hittable from the first tick: the sim uses the Stay.ani box as a
    //     2D ground box (half 50 x 25 px; the box's -5 px depth offset is not applied) and the client draws Stay.ani -- the original
    //     [init visible hide] + Stay_Nobox + Incoming_Extreme opening is not built;
    //   - the boss HP: the party-size rule (ErgonBossHp below, user decision 2026-12-11; was the Bakal entry HP);
    //   - no neutralize gauge, no stagger, damage taken 100 %; Victory at 0 HP (the original 1 -> 2 -> 3 phase chain is not built; stage 2 adds the neutralize gauge, ErgonNeutralize.cs);
    //   - world origin = map (784, 365): x = the middle column (a follow camera covers the 1568 px map), y = the map's bottom row 600
    //     (30 pass rows x 12 + 2 extended rows x 120) on the frame's bottom row 800, as the original 600-row view ends at the map bottom;
    //   - players start in [dungeon start area] at its middle (572, 386), 10 px apart (the engine's spawn inside the area: 미확인);
    //   - the time limit = [dungeon timeout] 3600 s (original data; the HUD hides the Bakal timer).
    public partial class RaidSimulation
    {
        public bool IsErgon => ContentId == RaidCatalog.Ergon;

        // The Bakal-by-default content gates: plain Bakal = neither Nabel nor one of the later contents (training room, 깨어난 숲)
        public bool IsBakalContent => !IsNabel && !IsTraining && !IsErgon;

        public const int ErgonMapId = 100011750, ErgonDungeonId = 100004079, ErgonMonsterId = 109016918;
        public const float ErgonTimeLimit = 3600f; // Hermitage_Extreme_1.dgn [dungeon timeout] 3600 0
        public const string ErgonName = "은자 에르곤"; // string/monster.kor.str Ergon_Phase_1_Name_109016916
        public const int ErgonLevel = 135, ErgonFaceIndex = 2415; // ergon_phase_1.mob [level] 135 135, [face image] Monster/monsterFace.img 2415

        // Stay.ani [DAMAGE BOX] -50 -30 0 100 50 179 (x forward, y depth, z up; px from the feet) -> the 2D ground box half size
        public static readonly Vector2 ErgonHurtHalf = new Vector2(50f / DragonRules.PxX, 25f / DragonRules.PxY);

        public static readonly DragonGeo ErgonGeo = new DragonGeo
        {
            MapW = 1568f, CentreX = 784f, CentreY = 365f,
            MinX = DungeonRooms.ErgonPhase1.MinX, MaxX = DungeonRooms.ErgonPhase1.MaxX,
            MinY = DungeonRooms.ErgonPhase1.MinY, MaxY = DungeonRooms.ErgonPhase1.MaxY,
            StartX = DungeonRooms.ErgonPhase1.PointX("start"), StartY = DungeonRooms.ErgonPhase1.PointY("start"),
            SpawnX = DungeonRooms.ErgonPhase1.PointX("boss"), SpawnY = DungeonRooms.ErgonPhase1.PointY("boss"),
            Room = DungeonRooms.ErgonPhase1
        };

        // world <-> map 100011750 px
        public static Vector2 ErgonAt(float mapX, float mapY) => DragonRules.World(ErgonGeo, mapX, mapY);

        public static Vector2 ErgonPx(Vector2 w) => DragonRules.Px(ErgonGeo, w);

        Vector2 ErgonMove(Vector2 from, Vector2 to) => DragonRules.Move(ErgonRoomGeo, from, to); // 2026-12-12 the current map (phase 2: RaidSimulation.ErgonP2.cs)

        // Start(): the room's placement (ResetState put everyone at the Bakal defaults)
        void PlaceErgonRoom()
        {
            var g = ErgonGeo;
            Boss.Position = ErgonAt(g.SpawnX, g.SpawnY);
            Boss.PatternName = ErgonName;
            Boss.Stagger = 0f;
            TimeLimit = ErgonTimeLimit;
            ResetErgonAi(); // stage 1 AI / objects (RaidSimulation.ErgonAi.cs)

            foreach (var p in Players)
            {
                p.Position = ErgonAt(g.StartX + 10f * p.Id, g.StartY);
                p.Facing = 1;
            }
        }

        // 2026-12-11 USER DECISION (boss HP by the entry party size, "1인 입장 가능, 4인 매칭 ... 4인 전용 피통 / 1인 전용 피통 규칙"): the Bakal
        //  party-size rule set (RaidBalance.BossHp(battlePartySize, hasBuffer)) x RaidBalance.ErgonSoloHpFactor x ErgonHpScale x the original phase
        //  ratio (.mob [HP MAX] 27800 / 37800 / 55400) x the QA scale, rounded once (RaidHp.FromTable) like EntryBakalBossHp.
        public const int ErgonPhase = 1; // the content starts in phase 1 (ergon_phase_1.mob); 2026-12-12 phase 2 = ErgonPhaseNow 2 (RaidSimulation.ErgonP2.cs), phase 3 via Last (RaidSimulation.ErgonP3.cs)
        long ErgonBossHp() => RaidHp.FromTable(RaidBalance.ErgonBossHp(BattlePartySize, PartyHasBuffer, ErgonPhaseNow) * QaBossHpScale);

        // the original party / solo split of the patterns (Incoming_Extreme.act ON SET: partyMemberCount() > 1) uses the same entry party size
        public bool ErgonPartyMode => BattlePartySize > 1;

        // ---------------- hook points read by the client (ErgonPresenter) ----------------
        // The body state is the AI's (RaidSimulation.ErgonAi.cs): ErgonAction = the current .act id (ErgonRules.Act*), ErgonActionSeconds = that
        //  action's own clock (the stand / walk loops run on the encounter clock).
        public const int ErgonActStay = ErgonRules.ActStay;
        // 2026-12-12 p2 giant: during E20 .. E21 the act id is 1200 + ErgonGiantAction (ErgonActionSeconds = ErgonGiantMs); E155 = 1355
        public int ErgonAction => ErgonPhase3 ? ErgonFinalAction : ErgonGiant ? 1200 + ErgonGiantAction : ErgonGiantLast ? 1355 :
            ErgonAiVar[ErgonRules.VAct] >= 0 ? ErgonAiVar[ErgonRules.VAct]
            : ErgonAiVar[ErgonRules.VWalking] != 0 ? (ErgonPhaseNow >= 2 ? ErgonP2Rules.ActMove : ErgonRules.ActMove)
            : ErgonPhaseNow >= 2 ? ErgonP2Rules.ActStay : ErgonRules.ActStay;
        public float ErgonActionSeconds => ErgonPhase3 ? ErgonFinalSeconds : ErgonGiant ? ErgonGiantMs * .001f : ErgonAiVar[ErgonRules.VAct] >= 0 ? (TickIndex - ErgonAiVar[ErgonRules.VTick]) * FixedStep : TickIndex * FixedStep;
        public int ErgonFacing => ErgonAiVar[ErgonRules.VFacing] < 0 ? -1 : 1;
    }
}
