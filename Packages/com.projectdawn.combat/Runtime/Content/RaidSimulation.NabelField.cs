#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v97 (user: 원작 싱글 모드 영상 -- 잡몹을 잡고 나서 그리드에서 이동하고 입장하는 흐름을 참고).
    // Source: Research/nabel-source-20261109/ (field_0.dgn, raidfield/*.map, etcpassiveobject/raidobjectgate, map_gate).
    //  * The raid field is a 7x7 grid of rooms (field_0.dgn, one map per cell, 1120 px wide). A room either has a fixed
    //    monster list (6..10 of TeanaEngineerBot 109017374, EngravedGenesisSeeker 109017375 / _1 109017376) or none.
    //  * Every room has the RaidObjectGate (109123228) at its centre (562,294 = the dungeon start area). While a monster
    //    is alive it is closed (etc_close_gate); with none left it opens for the raid object of that cell
    //    (etc_<boss>: picture through a stencil mask, a green circle of check_distance 90 px). The gate itself is a
    //    hard-coded confirm ("입장하시겠습니까?") that loads the boss dungeon.
    //  * A cleared boss dungeon returns the party to the field room (banner "<boss> 처치!", then a scene transition).
    // Dawn: a battlefield of the board is such a room. Travelling to a boss battlefield no longer drops the party on the
    //  boss: its room mobs come first, then the gate, then the confirm. After the kill the party is back in the room.
    public partial class RaidSimulation
    {
        public const int MobSeekerB = 3; // EngravedGenesisSeeker_1 (109017376)
        public const float NabelGateRadiusPx = 90f;
        // 1.9 s between the kill banner and the transition back to the field room (reference video, both kills: 106.4 -> 108.3 s, 266.5 -> 268.2 s)
        public const int NabelReturnDelayTicks = 114;

        // Field room map px -> world (the room centre 560,300 is the world origin; 56 px / 32 px per unit like the arena).
        public static Vector2 NabelFieldToWorld(float px, float py) => new Vector2((px - 560f) / 56f, -(py - 300f) / 32f);
        public static readonly Vector2 NabelGatePoint = NabelFieldToWorld(562, 294);
        // v102 (user 2026-11-10: 상황판에서 왼쪽·오른쪽으로 포탈을 타고 이동하면 잡몹이 있는 식으로). Every cell of the 7x7 board
        //  is its source room (NabelCellMobs, RaidSimulation.NabelCells.cs); the party walks to a neighbouring cell through the
        //  room's pathgate. Source: field_0.dgn [pathgate object] (the Seon pathgates), each map's [pathgate pos] left (0,300),
        //  right (1119,300), up (x varies,~150), down (560,459); the door object (map_gate) opens when no monster is left.
        //  Dawn: the room does not scroll, so the portals stand at the edge of the walkable box instead of the map edge; the
        //  move rule is the one the user set for the Bakal road (everyone alive in the portal, or 3+ for 5 s).
        //  A cell whose mobs are down stays empty (NabelCellClearedMask). The corner warps (jumping_gate) are not built.
        public const int NabelCampCell = -1, NabelPlainCell = -2, NabelNightmareRoom = -3; // -3: 2026-11-20 the retreat's nightmare room (RaidSimulation.RaidBuffs.cs) // NabelLocation of a cell that is not one of the nine battlefields
        public const int NabelGridSize = 7, NabelPortalLeft = 0, NabelPortalRight = 1, NabelPortalUp = 2, NabelPortalDown = 3;
        public long NabelCellClearedMask;

        // The cell the party stands in (not in the camp). Replicated in the old dungeon-step slot.
        public int NabelCell
        {
            get => NabelDungeonStep; private set => NabelDungeonStep = value;
        }

        public static int NabelCellOfField(int field) => NabelFieldColumn(field) + NabelGridSize * NabelFieldRow(field);

        public static int NabelFieldAtCell(int cell)
        {
            for (int f = 0; f < NabelFieldCount; f++)
            {
                if (NabelCellOfField(f) == cell)
                {
                    return f;
                }
            }

            return -1;
        }

        public static string NabelCellName(int cell) => cell < 0 || cell >= NabelGridSize * NabelGridSize
            ? ""
            : ((char)('A' + cell / NabelGridSize)).ToString() + (cell % NabelGridSize + 1);

        public bool NabelCellCleared(int cell) => cell >= 0 && (NabelCellClearedMask & (1L << cell)) != 0;

        // Neighbour through a portal, -1 at the edge of the grid. Rows grow downward on the board: "up" is the row above.
        public static int NabelNeighbourCell(int cell, int portal)
        {
            int col = cell % NabelGridSize, row = cell / NabelGridSize;

            if (portal == NabelPortalLeft)
            {
                col--;
            }
            else if (portal == NabelPortalRight)
            {
                col++;
            }
            else if (portal == NabelPortalUp)
            {
                row--;
            }
            else
            {
                row++;
            }

            return col < 0 || col >= NabelGridSize || row < 0 || row >= NabelGridSize ? -1 : col + NabelGridSize * row;
        }

        // A point inside each portal's strip (world; QA bots walk to it, events carry it) and the direction (world, y up) the party
        //  travels through it. The door art stands at the map's [pathgate pos] (NabelCellGatePx), beyond the walkable box.
        public static Vector2 NabelPortalPoint(
            int cell,
            int portal) => portal == NabelPortalLeft ? new Vector2(-8.4f, 0) : portal == NabelPortalRight ? new Vector2(8.4f, 0) :
         portal == NabelPortalUp
             ? new Vector2(Mathf.Clamp((NabelCellUpGateX[Math.Max(0, Math.Min(48, cell))] - 560f) / 56f, -6f, 6f), 2.7f)
             : new Vector2(0, -2.7f);

        public static Vector2 NabelPortalDirection(int portal) => portal == NabelPortalLeft
            ? new Vector2(-1, 0)
            : portal == NabelPortalRight ? new Vector2(1, 0) : portal == NabelPortalUp ? new Vector2(0, 1) : new Vector2(0, -1);
        // 2026-11-21 (user: "포탈 범위 화면 전범위로"): a portal is the WHOLE side of the room, not a spot. The source rooms recognise a
        //  door over a span of the side ([pathgate recognize range] 0 250 0 250 350 0 350 0: left / right 250 px of depth, up / down
        //  350 px of width); the user asked for the full side, so the cross extent is the whole walkable side and only the depth of
        //  the strip is kept from v102 (x within 1.1 of the |9| wall = the old -8.4 +- .5 band, y within .7 of the |3| wall = the
        //  old +-2.7 +- .4 band). A player in a corner counts for the one open side he is deeper in (never for two doors at once).
        //  The client draws its door art and arrow from the same side (RaidDemoApp.NabelField.DrawNabelPortals).
        public const float NabelPortalDepthX = 1.1f, NabelPortalDepthY = .7f, NabelFieldHalfX = 9f, NabelFieldHalfY = 3f;

        // How deep (0..1) a floor point stands in a side's strip; negative = outside it.
        public static float NabelPortalDepth(
            int portal,
            Vector2 at) => portal == NabelPortalLeft ? (at.x + NabelFieldHalfX - NabelPortalDepthX) / -NabelPortalDepthX
         : portal == NabelPortalRight ? (at.x - (NabelFieldHalfX - NabelPortalDepthX)) / NabelPortalDepthX
         : portal == NabelPortalUp
             ? (at.y - (NabelFieldHalfY - NabelPortalDepthY)) / NabelPortalDepthY
             : (at.y + NabelFieldHalfY - NabelPortalDepthY) / -NabelPortalDepthY;

        // The open door (a neighbour exists) whose strip the player stands in, -1 if none.
        public static int NabelPortalOf(int cell, PlayerState p)
        {
            if (p == null || p.Hp <= 0 || p.Departed || p.Disconnected || p.RoomId != BossRoom)
            {
                return -1;
            }

            int best = -1;
            float most = -1;

            for (int d = 0; d < 4; d++)
            {
                if (NabelNeighbourCell(cell, d) < 0)
                {
                    continue;
                }

                float depth = NabelPortalDepth(d, p.Position);

                if (depth >= 0 && depth > most)
                {
                    most = depth;
                    best = d;
                }
            }

            return best;
        }

        public static bool NabelInPortal(int cell, int portal, PlayerState p) => NabelPortalOf(cell, p) == portal;

        // Portals work in an empty field room (not in the camp, not while a boss gate dialog or a return is running).
        public bool NabelPortalsOpen => IsNabel && NabelCorridor && !BakalPrelude && !NabelInCamp && !NabelInNightmare && !NabelReturning && NabelCorridorClearTick >= 0 && Mode == EncounterMode.Fighting
         && !NabelTransition && !NabelPhaseTransitionActive && NabelCell >= 0;

        public bool NabelPortalOpen(int portal) => NabelPortalsOpen
            && NabelNeighbourCell(NabelCell, portal) >= 0
            && !NabelCellHeldByOther(NabelNeighbourCell(NabelCell, portal)); // 2026-12-06 not into another party's dungeon
                                                                             // (plain loops: the client asks these every drawn frame)
        public int NabelPortalInside(int portal)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (NabelInPortal(NabelCell, portal, Players[i]))
                {
                    n++;
                }
            }

            return n;
        }

        public int NabelPortalNeeded
        {
            get
            {
                int n = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp > 0 && !p.Departed && !p.Disconnected)
                    {
                        n++;
                    }
                }

                return n;
            }
        }
        // The portal whose 5 s countdown is running (-1: none), and the seconds left.
        public int NabelPortalCounting => NabelPortalsOpen && BakalDoorCountdownStartTick >= 0 ? NabelCorridorNext : -1;

        public int NabelPortalSecondsLeft => NabelPortalCounting < 0
            ? -1
            : Math.Max(0, (BakalDoorCountdownStartTick + BakalDoorCountdownTicks - TickIndex + 59) / 60);

        void UpdateNabelPortals()
        {
            if (!NabelPortalsOpen)
            {
                if (IsNabel && !BakalPrelude)
                {
                    BakalDoorCountdownStartTick = -1;
                }

                return;
            }

            int needed = NabelPortalNeeded, best = -1, most = 0;

            for (int d = 0; d < 4; d++)
            {
                if (NabelNeighbourCell(NabelCell, d) < 0 || NabelCellHeldByOther(NabelNeighbourCell(NabelCell, d)))
                {
                    continue;
                }

                int n = NabelPortalInside(d);

                if (n > most)
                {
                    most = n;
                    best = d;
                }
            }

            if (best >= 0 && needed > 0 && most >= needed)
            {
                MoveNabelCell(best);
                return;
            }

            if (best >= 0 && most >= Math.Min(BakalDoorQuorum, needed) && needed > BakalDoorQuorum - 1)
            {
                if (BakalDoorCountdownStartTick < 0 || NabelCorridorNext != best)
                {
                    BakalDoorCountdownStartTick = TickIndex;
                    NabelCorridorNext = best;
                    Emit("NabelPortalCountdown", NabelPortalPoint(NabelCell, best), best, -1);
                }
                else if (TickIndex >= BakalDoorCountdownStartTick + BakalDoorCountdownTicks)
                {
                    MoveNabelCell(best);
                }
            }
            else if (BakalDoorCountdownStartTick >= 0)
            {
                BakalDoorCountdownStartTick = -1;
                Emit("NabelPortalCountdownCancel", Vector2.zero, most, -1);
            }
        }

        void MoveNabelCell(int portal)
        {
            int to = NabelNeighbourCell(NabelCell, portal);

            if (to < 0)
            {
                return;
            }

            if (NabelCellHeldByOther(to))
            {
                Emit("NabelFieldHeldByOther", Vector2.zero, NabelFieldAtCell(to), 2);
                return;
            } // 2026-12-06 another party's dungeon
            BakalDoorCountdownStartTick = -1;

            foreach (var p in Players)
            {
                CancelPlayerAction(p);
                p.AttackTime = p.DashTime = p.LungeTime = p.LungeDelay = 0;
                p.Running = false;
            }

            BeginNabelCellRoom(to, NabelPortalDirection(portal));
            Emit("NabelCellMove", Vector2.zero, to, -1);
        }
        // Per battlefield (order of NabelFieldCell): the source [monster] list of that battlefield's cell.
        //  (built on first use: static initialisers of a partial class have no defined order across files)
        static int[][] _nabelFieldMobs;

        public static int[][] NabelFieldMobs => _nabelFieldMobs
            ?? (_nabelFieldMobs = Enumerable.Range(0, NabelFieldCell.Length).Select(f => NabelCellMobs[NabelCellOfField(f)]).ToArray());

        public static int NabelFieldMobKind(int source) => source == 374 ? MobBot : source == 375 ? MobSeeker : MobSeekerB;

        public static int NabelFieldMobCount(int field) => NabelFieldMobs[field].Length / 3 * RoomMobCopies; // v99: every source mob RoomMobCopies times
                                                                                                             // The boss of this battlefield is alive and its room is empty: the gate at the room centre is open.
        public bool NabelGateOpen => IsNabel && NabelCorridor && !BakalPrelude && NabelLocation >= 0 && NabelFieldIsBoss(NabelLocation) && !NabelFieldCleared(NabelLocation)
         && !NabelBossRoomCleared && NabelCorridorClearTick >= 0 && Mode == EncounterMode.Fighting;

        // The gate exists (closed) while the room's mobs are alive.
        public bool NabelGateClosed => IsNabel && NabelCorridor && !BakalPrelude && NabelLocation >= 0 && NabelFieldIsBoss(NabelLocation) && !NabelFieldCleared(NabelLocation)
         && !NabelBossRoomCleared && NabelCorridorClearTick < 0;
        // Boss down, the party still stands in the boss room until the return transition (NabelCorridorStartTick = return tick).
        public bool NabelReturning => IsNabel && NabelCorridor && NabelBossRoomCleared && TickIndex < NabelCorridorStartTick;

        // Inside the gate circle: DISTANCE 90 px on the floor (depth metric 0.29 like every source circle).
        public bool NabelNearGate(PlayerState p)
        {
            if (p == null || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
            {
                return false;
            }

            float dx = (p.Position.x - NabelGatePoint.x) * 56f, dy = (p.Position.y - NabelGatePoint.y) * 32f / .29f;
            return dx * dx + dy * dy < NabelGateRadiusPx * NabelGateRadiusPx;
        }

        static Vector2 NabelFieldStart(int id) => NabelGatePoint + new Vector2((id - 1.5f) * .6f, 0);

        // Confirming the gate dialog: the player must stand in the circle.
        public bool NabelEnterGate(int playerId)
        {
            if (!NabelGateOpen || NabelTransition || NabelPhaseTransitionActive)
            {
                return false;
            }

            if (NabelLocation == NabelJoinedField)
            {
                return false; // 2026-12-06 꿈의 간섭 gate: only through the interfere confirm (ApplyInterfereEntry, server-scheduled)
            }

            var p = Players.Find(q => q.Id == playerId);

            if (!NabelNearGate(p))
            {
                return false;
            }

            NabelCorridorNext = NabelFieldBossStage(NabelLocation);
            EnterNextNabelEncounter(new Vector2(1, 0));
            Emit("NabelGateEnter", NabelGatePoint, NabelStage, playerId);
            return true;
        }

        void BeginNabelFieldRoom(int field) => BeginNabelCellRoom(NabelCellOfField(field), Vector2.zero);

        // Enters a cell's room. came = the direction the party walked (zero: board teleport, which lands on the room's start area).
        void BeginNabelCellRoom(int cell, Vector2 came)
        {
            ClearNabelMechanic();
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            // v165 (user 2026-11-12: "스킬이 사용된 상태에서 방을 옮기면 이펙트가 남아있는데 ... 고치고 가야"): a cast does not carry over into the next room
            FreezePartyForMove();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1e6f;
            AnimaScreenOpenerTick = -1;
            int field = NabelFieldAtCell(cell);
            bool boss = field >= 0 && NabelFieldIsBoss(field);
            bool teleport = came.x == 0 && came.y == 0;
            NabelLocation = field >= 0 ? field : NabelPlainCell;
            NabelCell = cell;
            NabelCorridor = true;
            NabelBossRoomCleared = false;
            NabelCorridorStartTick = TickIndex;
            NabelCorridorClearTick = -1;
            NabelCorridorNext = boss ? NabelFieldBossStage(field) : 0;
            Boss.Position = new Vector2(40, 0);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = 0;

            foreach (var p in Players)
            {
                p.Position = teleport ? NabelFieldStart(p.Id) : NabelArrival(came, p.Id);
                p.RoomId = BossRoom;
                p.JumpHeight = p.JumpVelocity = 0;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);

                if (teleport && p.Hp > 0)
                {
                    p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * .2f);
                }
            }

            var m = NabelCellMobs[cell];

            if (field >= 0 && field == NabelJoinedField)
            { // 2026-12-06 꿈의 간섭 approach (RaidSimulation.NabelShare.cs): no mobs, the RaidObjectGate stands open
                NabelCorridorClearTick = TickIndex;
                Boss.PatternName = "꿈의 간섭 · 게이트에서 입장";
                Emit("NabelGateOpen", NabelGatePoint, NabelFieldBossStage(field), -1);
                Emit("NabelCorridorStart", Vector2.zero, NabelStage, -1);
                return;
            }

            if (!NabelCellCleared(cell) && !(field >= 0 && NabelFieldCleared(field)))
            {
                for (int i = 0; i + 2 < m.Length; i += 3)
                {
                    var at = NabelFieldToWorld(m[i + 1], m[i + 2]);
                    SpawnRoomMobs(NabelFieldMobKind(m[i]), at, i / 3, at.x > NabelGatePoint.x ? -1 : 1);
                }
            }

            Boss.PatternName = NabelCellName(cell) + " · 잔당 처치";
            Emit("NabelCorridorStart", Vector2.zero, NabelStage, -1);
        }

        // Called every corridor tick: the delayed return of the party to the field room after a boss kill.
        void UpdateNabelFieldReturn()
        {
            if (!NabelBossRoomCleared || TickIndex != NabelCorridorStartTick)
            {
                return;
            }

            foreach (var p in Players)
            {
                p.Position = NabelFieldStart(p.Id);
                p.RoomId = BossRoom;
                p.JumpHeight = p.JumpVelocity = 0;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }

            Zones.Clear();
            _hitTargets.Clear();
            FreezePartyForMove(); // v165: as above
            Emit("NabelFieldReturn", NabelGatePoint, NabelStage, -1);
        }
    }
}
