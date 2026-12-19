#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-01 Squad mode (user: "뮤즈로 플레이하고 2인 이상 매칭하면 컴퓨터 3명이랑 ... 버프 돌리는 시연 연습", "스쿼드 모드: 내가 딜러면 버퍼 조합
    //  넣어서"). A solo entrant is filled to a party of four with three server-controlled members. The brain below is a PURE function of the
    //  simulation state (no hidden state, no random numbers), so the server's replay of a tick always produces the same commands. It is only
    //  called by the server's RaidContentStep for the slots in RaidContentState.BotMask; clients show the bots as ordinary remote players.
    public static class SquadBots
    {
        public const int IdBase = 1900000000;           // fighter ids of bots (never a character id)
        public static int BotId(int index) => IdBase + index;
        static readonly CharacterJob[] DealerPool =
        {
            CharacterJob.Berserker,
            CharacterJob.FemaleDarkTemplar,
            CharacterJob.FemaleElementalist,
            CharacterJob.FemaleNenMaster
        };

        // Composition rule: a dealer gets one Muse (buffer) + two dealers that are not his own job (pool order Berserker, Dark Templar,
        //  Elementalist, Nen Master); a Muse gets three dealers (Berserker, Dark Templar, Elementalist, or Nen Master when one of those is missing).
        public static CharacterJob[] Composition(CharacterJob player)
        {
            if (player == CharacterJob.Muse)
            {
                return new[] { DealerPool[0], DealerPool[1], DealerPool[2] };
            }

            var dealers = DealerPool.Where(j => j != player).Take(2).ToArray();
            return new[] { CharacterJob.Muse, dealers[0], dealers[1] };
        }

        public static string BotName(CharacterJob job) => "[봇] " + (job == CharacterJob.Muse
            ? "뮤즈"
            : job == CharacterJob.Berserker
                ? "버서커"
                : job == CharacterJob.FemaleDarkTemplar ? "다크템플러" : job == CharacterJob.FemaleElementalist ? "엘리멘탈리스트" : "넨마스터");

        // ---- skill masks per job (computed once; the skill book is static) ----
        sealed class JobMasks
        {
            public long Attack, Berserk;
            public SkillId[] Pressable;
        }
        static readonly Dictionary<CharacterJob, JobMasks> masks = new Dictionary<CharacterJob, JobMasks>();

        static JobMasks Masks(CharacterJob job)
        {
            lock (masks)
            {
                if (masks.TryGetValue(job, out var m))
                {
                    return m;
                }

                m = new JobMasks();
                var list = new List<SkillId>();

                foreach (var d in SkillBook.All)
                {
                    if (d == null
                        || !SkillBook.CanUse(job, d.Id)
                        || d.Id == SkillId.Basic
                        || d.Id == SkillId.Dash
                        || d.Id == SkillId.Frenzy
                        || d.Kind == SkillKind.Dodge)
                    {
                        continue;
                    }

                    if (job == CharacterJob.Muse)
                    { // the Muse's own damage skills only; her buffs / awakenings / scores are chosen by the rotation
                        if (d.Kind != SkillKind.Active || d.Hits == null || !d.Hits.Any(h => h.Damage > 0))
                        {
                            continue;
                        }
                    }

                    if (d.Id == SkillId.Berserk)
                    {
                        continue;
                    }

                    m.Attack |= PlayerCommand.Bit(d.Id);
                    list.Add(d.Id);
                }

                m.Berserk = PlayerCommand.Bit(SkillId.Berserk);
                m.Pressable = list.ToArray();
                masks[job] = m;
                return m;
            }
        }

        // The server calls this before each tick for every bot slot: bots take no damage (they have no dodge) so a wipe never ends the practice.
        public static void Prepare(RaidSimulation s, int slot, int botMask = 0, bool follow = false)
        {
            var p = s.Players[slot];

            if (p.Hp > 0 && !p.Departed)
            {
                p.Invulnerable = Math.Max(p.Invulnerable, .2f);
            }

            // 2026-12-02 follow mode: a bot that has caught up with the human stands exactly on his position (overlapping him)
            if (follow && Alive(p) && p.ActionDuration <= 0f)
            {
                var leader = Leader(s, botMask);

                if (leader != null && leader.RoomId == p.RoomId && (leader.Position - p.Position).sqrMagnitude <= FollowSnap * FollowSnap)
                {
                    p.Position = leader.Position;
                }
            }
        }
        public const float FollowSnap = .4f; // follow mode: closer than this to the human = on top of him
                                             // leader = the first living human; bots follow him between fights and through rooms
        static PlayerState Leader(RaidSimulation s, int botMask)
        {
            for (int i = 0; i < s.Players.Count; i++)
            {
                if ((botMask >> i & 1) == 0 && Alive(s.Players[i]))
                {
                    return s.Players[i];
                }
            }

            return null;
        }

        static bool Alive(PlayerState p) => p.Hp > 0 && !p.Departed && !p.Disconnected;

        static bool Ready(PlayerState p, SkillId id) => p.Cooldowns[(int)id] <= 0f && p.Mp >= SkillBook.Get(id, p.Job).Mp;

        public static PlayerCommand Command(RaidSimulation s, int slot, int botMask, bool follow = false)
        {
            var p = s.Players[slot];
            var cmd = new PlayerCommand { PlayerId = slot, EquipmentCommand = true };

            if (!Alive(p) || s.CinematicActive || s.DragonCinematic || s.Mode != EncounterMode.Fighting)
            {
                return new PlayerCommand { PlayerId = slot };
            }

            // leader = the first living human; bots follow him between fights and through rooms
            PlayerState leader = Leader(s, botMask);
            bool roomsOn = s.RoomsEnabled || s.NabelCoopRooms;

            // ---- the Muse's buffs first ----
            if (p.Job == CharacterJob.Muse && p.Muse.Mode == MusePerformanceMode.None)
            {
                var allies = s.Players.Where(t => Alive(t) && t.RoomId == p.RoomId).ToArray();
                long tick = s.TickIndex;
                long pick = 0;
                bool fighting = s.Boss.Hp > 0 && !s.BossUntargetable && (!roomsOn || p.RoomId == s.BossRoomId);

                if (allies.Any(t => t.MuseBuffs.TempoUntil <= tick + 60) && Ready(p, SkillId.MuseLovelyTempo))
                {
                    pick = PlayerCommand.Bit(SkillId.MuseLovelyTempo);
                }
                else if (allies.Any(t => t.MuseBuffs.MainStarUntil <= tick + 60) && Ready(p, SkillId.MuseMainStar))
                {
                    pick = PlayerCommand.Bit(SkillId.MuseMainStar);
                }
                else if (fighting && Ready(p, SkillId.MuseFinale))
                {
                    pick = PlayerCommand.Bit(SkillId.MuseFinale);
                }
                else if (fighting && Ready(p, SkillId.MuseOnTheStage))
                {
                    pick = PlayerCommand.Bit(SkillId.MuseOnTheStage);
                }
                else if (allies.Any(t => t.Hp < t.MaxHp * .6f) && Ready(p, SkillId.MuseNightDream))
                {
                    pick = PlayerCommand.Bit(SkillId.MuseNightDream);
                }
                else if (s.ReviveCharges > 0
                    && s.Players.Any(t => t.Id != p.Id && t.Hp <= 0 && !t.Departed && !t.Disconnected && t.RoomId == p.RoomId)
                    && Ready(p, SkillId.MuseFanService))
                {
                    pick = PlayerCommand.Bit(SkillId.MuseFanService);
                }

                if (pick != 0)
                {
                    cmd.Skills = pick;
                    return cmd;
                }
            }

            // ---- 2026-12-02 follow mode: no attacking; run onto the human's position (door walk when he is in another room) ----
            if (follow)
            {
                if (leader == null)
                {
                    return new PlayerCommand { PlayerId = slot, EquipmentCommand = true };
                }

                if (roomsOn && leader.RoomId != p.RoomId)
                {
                    int st = NextRoomStep(p.RoomId, leader.RoomId);

                    if (st >= 0)
                    {
                        int dx = st == 0 ? -1 : st == 1 ? 1 : 0, dy = st == 2 ? -1 : st == 3 ? 1 : 0;

                        // 2026-12-07: a door the bot may not pass (Bakal GATE ENABLE / the path gate without a mark) -> wait here instead of pushing into it
                        if (!s.IsNabel && !s.BakalDoorPassable(p.Id, p.RoomId, dx, dy))
                        {
                            return new PlayerCommand { PlayerId = slot, EquipmentCommand = true };
                        }

                        return Walk(cmd, p.Position, dx != 0 ? new Vector2(dx * 9.4f, 0) : new Vector2(0, -dy * 3.4f), true);
                    }

                    return new PlayerCommand { PlayerId = slot, EquipmentCommand = true };
                }

                var fd = leader.Position - p.Position;

                if (fd.sqrMagnitude > FollowSnap * FollowSnap * .04f)
                {
                    return Walk(cmd, p.Position, leader.Position, fd.sqrMagnitude > 1f);
                }

                return new PlayerCommand { PlayerId = slot, EquipmentCommand = true };
            }

            // ---- where to stand / what to hit ----
            bool haveTarget = false;
            Vector2 tp = default;
            float reach = 1.25f;
            var drone = s.EldirObjects.FirstOrDefault(o => o.Active && o.Kind == NabelObjectiveKind.ReliefDrone);
            bool bossHere = s.Boss.Hp > 0
                && !s.BossUntargetable
                && (!roomsOn || p.RoomId == s.BossRoomId)
                && !s.NabelCorridor
                && !s.NabelInCamp;

            if (drone != null && bossHere)
            {
                tp = drone.Position;
                haveTarget = true;
            }
            else if (bossHere)
            {
                tp = s.CurrentBossHurtCentre;
                haveTarget = true;
            }
            else if (s.NabelCorridor || s.BakalPrelude)
            {
                float best = 1e9f;

                foreach (var o in s.NabelObjectives)
                {
                    if (o.Active && o.Kind == NabelObjectiveKind.CorridorMob)
                    {
                        float d = (o.Position - p.Position).sqrMagnitude;

                        if (d < best)
                        {
                            best = d;
                            tp = o.Position;
                            haveTarget = true;
                        }
                    }
                }
            }

            if (p.Job == CharacterJob.Muse)
            {
                reach = 1.9f;
            }

            // a different room than the leader (Bakal 3x3 room grid): walk through the door of the next room on the way
            if (roomsOn && leader != null && leader.RoomId != p.RoomId && !haveTarget)
            {
                int step = NextRoomStep(p.RoomId, leader.RoomId);

                if (step >= 0)
                {
                    int dx = step == 0 ? -1 : step == 1 ? 1 : 0, dy = step == 2 ? -1 : step == 3 ? 1 : 0;
                    var goal = dx != 0 ? new Vector2(dx * 9.4f, 0) : new Vector2(0, -dy * 3.4f);

                    if (s.IsNabel || s.BakalDoorPassable(p.Id, p.RoomId, dx, dy))
                    {
                        return Walk(cmd, p.Position, goal, true);
                    }
                } // 2026-12-07: a closed door -> fall through
            }

            if (haveTarget)
            {
                float side = p.Position.x >= tp.x ? 1f : -1f;
                float yoff = ((slot % 3) - 1) * .3f;
                var stand = new Vector2(tp.x + side * reach, tp.y + yoff);
                var diff = stand - p.Position;

                if (Math.Abs(p.Position.x - tp.x) <= reach + .9f && Math.Abs(p.Position.y - tp.y) <= 1.1f)
                {
                    // in reach: face the target and attack
                    cmd.Move = new Vector2(-side * .03f, 0);
                    cmd.Basic = true;
                    cmd.Skills = AttackMask(s, p);
                    return cmd;
                }

                return Walk(cmd, p.Position, stand, diff.sqrMagnitude > 9f);
            }

            // nothing to hit: stay with the leader
            if (leader != null && leader.RoomId == p.RoomId)
            {
                var goal = new Vector2(
                    leader.Position.x - (slot % 2 == 0 ? 1f : -1f) * (.8f + .4f * slot),
                    leader.Position.y + ((slot % 3) - 1) * .4f);
                var d = goal - p.Position;

                if (d.sqrMagnitude > 1.2f * 1.2f)
                {
                    return Walk(cmd, p.Position, goal, d.sqrMagnitude > 16f);
                }
            }

            return new PlayerCommand { PlayerId = slot, EquipmentCommand = true };
        }

        static PlayerCommand Walk(PlayerCommand cmd, Vector2 from, Vector2 to, bool run)
        {
            var d = to - from;
            float m = (float)Math.Sqrt(d.sqrMagnitude);

            if (m > .05f)
            {
                cmd.Move = new Vector2(d.x / m, d.y / m);
                cmd.Run = run;
            }

            return cmd;
        }

        static long AttackMask(RaidSimulation s, PlayerState p)
        {
            var m = Masks(p.Job);

            // a Berserker whose Berserk has run out presses only Berserk (as a player would)
            if (p.Job == CharacterJob.Berserker && p.BerserkTime <= 1)
            {
                return m.Berserk;
            }

            return m.Attack;
        }

        // first door of a shortest path on the row-major 3x3 room grid: 0 left, 1 right, 2 up, 3 down; -1 = none
        static int NextRoomStep(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from > 8 || to > 8)
            {
                return -1;
            }

            var prev = new int[9];
            var dir = new int[9];

            for (int i = 0; i < 9; i++)
            {
                prev[i] = -2;
            }

            prev[from] = -1;
            var q = new Queue<int>();
            q.Enqueue(from);
            int[] ddx = { -1, 1, 0, 0 }, ddy = { 0, 0, -1, 1 };

            while (q.Count > 0)
            {
                int c = q.Dequeue();

                if (c == to)
                {
                    break;
                }

                for (int d = 0; d < 4; d++)
                {
                    int n = RaidSimulation.NeighborRoom(c, ddx[d], ddy[d]);

                    if (n < 0 || prev[n] != -2)
                    {
                        continue;
                    }

                    prev[n] = c;
                    dir[n] = d;
                    q.Enqueue(n);
                }
            }

            if (prev[to] == -2)
            {
                return -1;
            }

            int x = to;

            while (prev[x] != from)
            {
                x = prev[x];
            }

            return dir[x];
        }
    }
}
