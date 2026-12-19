#nullable disable
using System;
using System.Linq;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        public const int AnimaMarkFollowTicks = 90, AnimaMarkResolveTicks = 153;
        public const int AnimaPathBuildTicks = 3000, AnimaPathTravelTicks = 600, AnimaPathTransitionTicks = 138;
        public const int AnimaPathMarkCadenceTicks = 180, AnimaPathRiseTicks = 33, AnimaPathFallTicks = 30;
        public const int AnimaPathYellowStartTicks = 123, AnimaPathVioletStartTicks = 22;
        public const int AnimaPathStartCell = 0, AnimaPathEndCell = 40, AnimaPathCellCount = 41;
        // v128: the room is map 100012613 at 1:1 -- the cells sit on their source map px (until v127 a Dawn fit of 100 x 70 px a unit).
        public const float AnimaPathPixelsPerWorldX = AnimaLowPxX, AnimaPathPixelsPerWorldY = AnimaLowPxY;
        static readonly int[] AnimaPathRowStarts = { 0, 124, 48, -28, -104 };
        static readonly int[] AnimaPathRowCounts = { 8, 8, 8, 9, 9 };
        static readonly Vector2[] AnimaPathActivePolygon =
        {
            new Vector2(170, 135),
            new Vector2(-30, 135),
            new Vector2(-155, -110),
            new Vector2(45, -110)
        };
        static readonly Vector2[] AnimaPathArrivalPolygon =
        {
            new Vector2(155, 95),
            new Vector2(-45, 95),
            new Vector2(-155, -110),
            new Vector2(45, -110)
        };

        public static Vector2 AnimaPathSourcePosition(int cell)
        {
            int n = 0;

            for (int row = 0; row < 5; row++)
            {
                for (int col = 0; col < AnimaPathRowCounts[row]; col++)
                {
                    int x = AnimaPathRowStarts[row] + 200 * col;

                    // floor_custom_00 removes row5/col0 at -104; recursive spawning has already produced col1.
                    if (x < -100 || x > 1650)
                    {
                        continue;
                    }

                    if (n++ == cell)
                    {
                        return new Vector2(x, 270 + 70 * row);
                    }
                }
            }

            return new Vector2(0, 270);
        }

        public static Vector2 AnimaCellPosition(int cell)
        {
            var p = AnimaPathSourcePosition(cell);
            return AnimaLowMap(p.x, p.y);
        }

        static Vector2 AnimaPathSourcePoint(Vector2 p) => AnimaLowPx(p);

        // Exact scripted point-area vertices. Native point-area pivot/edge conventions remain unverified.
        static bool AnimaPathPolygonContains(Vector2 world, int cell, bool arrival = false)
        {
            var d = AnimaPathSourcePoint(world) - AnimaPathSourcePosition(cell);
            Vector2[] points = arrival ? AnimaPathArrivalPolygon : AnimaPathActivePolygon;
            bool positive = false, negative = false;

            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Length];
                float c = (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
                positive |= c > .001f;
                negative |= c < -.001f;
            }

            return !(positive && negative);
        }

        public static int AnimaCellAt(Vector2 p)
        {
            int best = -1;
            float distance = float.MaxValue;
            var source = AnimaPathSourcePoint(p);

            for (int i = 0; i < AnimaPathCellCount; i++)
            {
                if (AnimaPathPolygonContains(p, i))
                {
                    float d = (source - AnimaPathSourcePosition(i)).sqrMagnitude;

                    if (d < distance)
                    {
                        distance = d;
                        best = i;
                    }
                }
            }

            return best;
        }

        // Diagnostic route helper only. Authority checks continuous polygon membership, never BFS completion.
        public static bool AnimaCellsTouch(int a, int b)
        {
            var d = AnimaPathSourcePosition(a) - AnimaPathSourcePosition(b);
            return Math.Abs(d.y) <= 70.01f && Math.Abs(d.x) <= 200.01f;
        }

        void SetAnimaPathTile(NabelObjective tile, int state)
        {
            tile.State = state;
            tile.StateStartTick = TickIndex;
            tile.Progress = state == 2 || state == 3 ? 2 : state == 4 || state == 5 ? 1 : 0;
        }

        void BeginAnimaPath()
        {
            ClearNabelMechanic();
            NabelMechanicKind = 9;
            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + AnimaPathBuildTicks + AnimaPathTransitionTicks + AnimaPathTravelTicks + 420;
            // Normal attack_12_1 CHECK TIME 3000; first mark is not immediate.
            NabelMechanicNextPulse = TickIndex + AnimaPathMarkCadenceTicks;
            NabelMechanicRequired = Players.Count(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom);
            _patternRemaining = 75;
            Boss.PatternName = "길 연결 · 빨강 두 번, 노랑 한 번 · 50초 뒤 노란 길을 건너세요";

            for (int i = 0; i < AnimaPathCellCount; i++)
            {
                Objective(NabelObjectiveKind.AnimaPathTile, AnimaCellPosition(i), -1, 1, 0);
                var tile = NabelObjectives.Last();
                tile.Direction = i;
                tile.RoomId = BossRoom;
                SetAnimaPathTile(tile, i == AnimaPathStartCell || i == AnimaPathEndCell ? 2 : 4);
            }

            foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom))
            {
                Objective(NabelObjectiveKind.AnimaPathShield, p.Position, p.Id, 1, 0);
                var shield = NabelObjectives.Last();
                shield.Active = false;
                shield.State = 0;
                shield.Progress = -1;
                shield.RoomId = p.RoomId;
            }

            Emit("NabelMechanicStart", Boss.Position, 9, -1);
        }

        public int[] AnimaYellowRoute()
        {
            var yellow = new HashSet<int>(NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathTile && o.Progress == 2)
                .Select(o => o.Direction));

            if (!yellow.Contains(AnimaPathStartCell) || !yellow.Contains(AnimaPathEndCell))
            {
                return Array.Empty<int>();
            }

            var parents = new Dictionary<int, int> { { AnimaPathStartCell, -1 } };
            var queue = new Queue<int>();
            queue.Enqueue(AnimaPathStartCell);

            while (queue.Count > 0)
            {
                int c = queue.Dequeue();

                if (c == AnimaPathEndCell)
                {
                    break;
                }

                foreach (int next in yellow.OrderBy(i => i))
                {
                    if (!parents.ContainsKey(next) && AnimaCellsTouch(c, next))
                    {
                        parents[next] = c;
                        queue.Enqueue(next);
                    }
                }
            }

            if (!parents.ContainsKey(AnimaPathEndCell))
            {
                return Array.Empty<int>();
            }

            var route = new List<int>();

            for (int c = AnimaPathEndCell; c >= 0; c = parents[c])
            {
                route.Add(c);
            }

            route.Reverse();
            return route.ToArray();
        }

        public bool AnimaPathProtected(int player) => NabelMechanicKind == 9
            && NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaPathShield && o.OwnerId == player && o.Active);

        void UpdateAnimaPath()
        {
            foreach (var tile in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathTile))
            {
                if (tile.State == 2 && TickIndex - tile.StateStartTick >= AnimaPathYellowStartTicks)
                {
                    SetAnimaPathTile(tile, 3);
                }
                else if (tile.State == 4 && TickIndex - tile.StateStartTick >= AnimaPathVioletStartTicks)
                {
                    SetAnimaPathTile(tile, 5);
                }
            }

            foreach (var shield in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathShield && o.Active))
            {
                var p = Players.FirstOrDefault(x => x.Id == shield.OwnerId);

                if (p != null)
                {
                    shield.Position = p.Position;
                }

                if (shield.State == 1 && TickIndex - shield.StateStartTick >= 54)
                {
                    shield.State = 2;
                    shield.StateStartTick = TickIndex;
                }
            }

            if (NabelMechanicPulse == 0)
            {
                if (TickIndex - NabelMechanicStartTick >= AnimaPathBuildTicks)
                {
                    foreach (var marker in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathMarker))
                    {
                        marker.Active = false;
                    }

                    NabelMechanicPulse = 1;
                    NabelMechanicNextPulse = TickIndex + AnimaPathTransitionTicks;

                    foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom))
                    {
                        p.DashTime = p.LungeTime = 0;
                        p.StunTime = AnimaPathTransitionTicks * FixedStep;
                    }

                    Boss.PatternName = "길이 드러납니다 · 출발 지점으로 이동";
                    Emit("AnimaPathTransition", Boss.Position, AnimaPathTransitionTicks, -1);
                    return;
                }

                UpdateAnimaPathMarkers();

                if (TickIndex < NabelMechanicNextPulse)
                {
                    return;
                }

                int cycle = (NabelMechanicNextPulse - NabelMechanicStartTick) / AnimaPathMarkCadenceTicks - 1;
                NabelMechanicNextPulse += AnimaPathMarkCadenceTicks;
                var candidates = Players.Where(p => p.Hp > 0
                    && !p.Departed
                    && p.RoomId == BossRoom
                    && !NabelObjectives.Any(o => o.Active && o.Kind == NabelObjectiveKind.AnimaPathMarker && o.OwnerId == p.Id))
                    .OrderBy(p => p.Id)
                    .ToList();

                for (int count = 0; count < 2 && candidates.Count > 0; count++)
                {
                    int chosen = (int)(NextRandom() % (uint)candidates.Count);
                    var p = candidates[chosen];
                    candidates.RemoveAt(chosen);
                    Objective(NabelObjectiveKind.AnimaPathMarker, p.Position, p.Id, TickIndex + AnimaMarkResolveTicks, 0);
                    var marker = NabelObjectives.Last();
                    marker.Direction = cycle % 3 == 2 ? 1 : 0;
                    marker.Progress = TickIndex + AnimaMarkFollowTicks;
                    marker.Anchor = Boss.Position;
                    marker.RoomId = p.RoomId;
                    marker.NextActionTick = marker.Progress;
                    marker.State = 0;
                    Emit("AnimaPathMark", p.Position, marker.Direction, p.Id);
                }

                return;
            }

            if (NabelMechanicPulse == 1)
            {
                if (TickIndex < NabelMechanicNextPulse)
                {
                    return;
                }

                NabelMechanicPulse = 2;
                NabelMechanicNextPulse = TickIndex + AnimaPathTravelTicks;

                foreach (var tile in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathTile && o.State != 3))
                {
                    SetAnimaPathTile(tile, 0);
                }

                foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom))
                {
                    ResetAnimaPathPlayer(p);
                }

                Boss.PatternName = "노란 길을 따라 도착점으로 · 10초 · 벗어나면 출발점으로";
                Emit("AnimaPathConnected", Boss.Position, AnimaPathTravelTicks, -1);
                return;
            }

            if (NabelMechanicPulse == 2)
            {
                if ((TickIndex - NabelMechanicStartTick - AnimaPathBuildTicks - AnimaPathTransitionTicks) % 6 == 0)
                {
                    foreach (var shield in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathShield && !o.Active))
                    {
                        var p = Players.FirstOrDefault(x => x.Id == shield.OwnerId && x.Hp > 0 && !x.Departed && x.RoomId == shield.RoomId);

                        if (p == null)
                        {
                            continue;
                        }

                        shield.Position = p.Position;
                        bool onPath = NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaPathTile
                            && o.State == 3
                            && AnimaPathPolygonContains(p.Position, o.Direction));

                        if (!onPath)
                        {
                            ResetAnimaPathPlayer(p);
                            shield.Progress = -1;
                            continue;
                        }

                        shield.Progress = AnimaCellAt(p.Position);

                        if (AnimaPathPolygonContains(p.Position, AnimaPathEndCell, true))
                        {
                            shield.Active = true;
                            shield.State = 1;
                            shield.StateStartTick = TickIndex;
                            NabelMechanicProgress++;
                            Emit("AnimaPathBarrier", p.Position, 1, p.Id);
                        }
                    }
                }

                if (TickIndex < NabelMechanicNextPulse)
                {
                    return;
                }

                NabelMechanicPulse = 3;
                NabelMechanicNextPulse = TickIndex + 221;
                var unprotected = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom && !AnimaPathProtected(p.Id))
                    .ToArray();

                if (unprotected.Length == 0)
                {
                    FinishAnimaPath();
                    return;
                }

                foreach (var p in unprotected)
                {
                    p.DashTime = p.LungeTime = 0;
                    p.StunTime = 2.1f;
                    Emit("AnimaPathPunishGrab", p.Position, 0, p.Id);
                }

                float end = 0;
                AddEnemy(Box(Vector2.zero, new Vector2(9, 3), 2.1f, .12f, .3f, 90, "NabelAnimaPathFinal"), 0, ref end);
                Boss.PatternName = "보호막 없는 참가자에게 처벌";
                return;
            }

            if (TickIndex >= NabelMechanicNextPulse)
            {
                FinishAnimaPath();
            }
        }

        void UpdateAnimaPathMarkers()
        {
            foreach (var marker in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaPathMarker).ToArray())
            {
                var owner = Players.FirstOrDefault(p => p.Id == marker.OwnerId && p.Hp > 0 && !p.Departed && p.RoomId == marker.RoomId);

                if (marker.State == 0)
                {
                    if (owner != null)
                    {
                        marker.Position = owner.Position;
                    }

                    if (TickIndex < marker.Progress)
                    {
                        continue;
                    }

                    marker.Destination = marker.Position;
                    marker.State = 1;
                    marker.StateStartTick = TickIndex;
                    marker.NextActionTick = TickIndex + AnimaPathRiseTicks;
                    Emit("AnimaPathLock", marker.Position, marker.Direction, marker.OwnerId);
                }

                if (marker.State == 1 && TickIndex >= marker.NextActionTick)
                {
                    marker.State = 2;
                    marker.StateStartTick = TickIndex;
                    marker.NextActionTick = TickIndex + AnimaPathFallTicks;
                }

                if (marker.State == 2 && TickIndex >= marker.Required)
                {
                    marker.State = 3;
                    marker.StateStartTick = TickIndex;
                    marker.NextActionTick = TickIndex + 6;

                    foreach (var tile in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathTile
                        && AnimaPathPolygonContains(marker.Position, o.Direction)))
                    {
                        if (marker.Direction == 0)
                        {
                            if (tile.State == 5)
                            {
                                SetAnimaPathTile(tile, 1);
                            }
                            else if (tile.State == 3 && tile.Direction != AnimaPathStartCell && tile.Direction != AnimaPathEndCell)
                            {
                                SetAnimaPathTile(tile, 4);
                            }
                        }
                        else if (tile.State == 1)
                        {
                            SetAnimaPathTile(tile, 2);
                        }
                    }

                    Emit("AnimaPathDrop", marker.Position, marker.Direction, marker.OwnerId);
                    // Source area100px / damagebonus150. HP16 is Dawn balance until native formula recovery.
                    float end = 0;
                    AddEnemy(
                        Ellipse(
                            marker.Position,
                            new Vector2(100 / AnimaPathPixelsPerWorldX, 100 / AnimaPathPixelsPerWorldY),
                            0,
                            .1f,
                            .1f,
                            16,
                            "NabelAnimaPathDrop"),
                        0,
                        ref end);
                }

                if (marker.State == 3 && TickIndex >= marker.NextActionTick)
                {
                    marker.Active = false;
                }
            }
        }

        void ResetAnimaPathPlayer(PlayerState p)
        {
            p.Position = AnimaCellPosition(AnimaPathStartCell);
            p.DashTime = p.LungeTime = 0;
            p.JumpHeight = p.JumpVelocity = 0;
            p.StunTime = Mathf.Max(p.StunTime, .2f);
            Emit("AnimaPathReset", p.Position, 0, p.Id);
        }

        void FinishAnimaPath()
        {
            bool succeeded = NabelMechanicProgress > 0 || AnimaStateQa; // v174: the QA switch (default OFF) counts the path as connected
            if (succeeded)
            {
                CompleteNabelMechanic();
                NabelVulnerableUntilTick = TickIndex + NabelGroggyTicks;
                _patternRemaining = NabelPatternGap;
                // Source applies -groggy_bonus_rate to physical/magical damage reduction; native stacking remains unknown.
                Boss.PatternName = "길 연결 파훼 · 15초 그로기 (피해 배율은 Dawn 조정)";
            }
            else
            {
                ClearEnemyZones();
                CancelBossProgram();
                PendingPattern = -1;
                PendingPatternTick = 0;
                NabelMechanicKind = -1;
                _patternRemaining = NabelPatternGap;
                Emit("NabelMechanicFailed", Boss.Position, 0, -1);
            }

            foreach (var o in NabelObjectives)
            {
                o.Active = false;
            }
        }
    }
}
