using UnityEngine;
namespace DnfRaidDemo
{
    // v206 --qa-tower-attack (QA bots only, default OFF): the prototype's Tower_Calling (server RaidSimulation.ProtoTowerCalling.cs) with bots.
    //  Rule: while a living tower (EldirObjects ProtoTcTower, not Destroy 9 / Tower_End 10) exists, a bot OUTSIDE the boss room
    //   * picks the nearest room (room hops through the doors the towerattack_managers keep open -- sim.ProtoTcDoorOpen, the server's own
    //     GATE rule) that holds a living tower and is not under a des_boom (ProtoTcDesBoom, warning or blast); when its own room is under a
    //     des_boom and no such tower room is reachable (also after the last tower is gone) it walks to the nearest room without one; a room
    //     whose des_boom is blasting is never entered on the way;
    //   * walks there with ordinary move / run input (door = the room edge, the same UpdateRoomTravel the players use), stands beside the tower
    //     facing it and uses the ordinary QA attack choice (skills off cooldown with MP, else the basic attack) -- the server alone decides hits
    //     (DamageProtoTowers) and damage;
    //   * jumps over the tower's ringwave (hit only below z 5) when the ring is about to reach it;
    //   * a Muse bot: its later MuseOriginalQaCommand pass only cancels a running song (Space) while travelling; beside the tower that pass
    //     keeps choosing the Muse's music / skills as before.
    //  --qa-hold-fire keeps its meaning "do not attack the BOSS": a bot in tower mode attacks only the tower of its room (the boss stays in room 4
    //   and cannot be hit from there), so tower mode ignores the hold. A bot in the boss room (the remaining player) is unchanged and still holds.
    //  Only PlayerCommand input is produced (the same path as a player's keys); nothing is written to the simulation. No per-frame allocation:
    //  fixed BFS arrays, static skill lists; the [QA_TOWER] log line is written only when the bot's room / target / mode changes.
    public sealed partial class RaidDemoApp
    {
        static readonly bool qaTowerAttack = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-tower-attack") >= 0;
        static readonly SkillId[] qaTwMuseSkills = { SkillId.MuseLovelyTempo, SkillId.MuseNightDream, SkillId.MuseCultureShock };
        static readonly SkillId[] qaTwBerserkerSkills =
        {
            SkillId.BloodSword,
            SkillId.Rage,
            SkillId.ExtremeOverkill,
            SkillId.BloodBoom,
            SkillId.BloodSnatch,
            SkillId.OutrageBreak,
            SkillId.GoreCross,
            SkillId.BloodRiven
        };
        readonly int[] qaTwParent = new int[RaidSimulation.RoomCount], qaTwQueue = new int[RaidSimulation.RoomCount];
        int qaTwLogRoom = -2, qaTwLogTarget = -2, qaTwLogMode = -2, qaTwAttacks, qaTwDiagTick = -1000;
        NabelObjective qaTwTower;
        int qaTwFace;
        bool qaTwInRange;
        int qaTwActiveTick = -1;

        // v206 run 4: the Muse bot's commands pass through MuseOriginalQaCommand afterwards, which plays songs (every input of a Power /
        //  Groove song is consumed by the performance -- the bot never walked). While travelling in tower mode it only cancels a song.
        bool QaTowerTravelling(PlayerState p) => qaTowerAttack
            && qaTwActiveTick == sim.TickIndex
            && !qaTwInRange
            && net != null
            && p.Id == net.LocalPlayerId;

        static bool QaTwLiving(NabelObjective o) => o.Active && o.Kind == NabelObjectiveKind.ProtoTcTower && o.State != 9 && o.State != 10;

        NabelObjective QaTwTowerIn(int room)
        {
            var list = sim.EldirObjects;

            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];

                if (o.RoomId == room && QaTwLiving(o))
                {
                    return o;
                }
            }

            return null;
        }
        int qaTwBlast; // rooms whose des_boom is blasting (State 1): never entered on the way
        int QaTwDangerMask()
        {
            int m = 0;
            qaTwBlast = 0;
            var list = sim.EldirObjects;

            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcDesBoom && o.RoomId >= 0 && o.RoomId < RaidSimulation.RoomCount)
                {
                    m |= 1 << o.RoomId;

                    if (o.State == 1)
                    {
                        qaTwBlast |= 1 << o.RoomId;
                    }
                }
            }

            return m;
        }

        // breadth-first over the open doors; want 0 = a safe room with a living tower, 1 = any safe room
        int QaTwSearch(int from, int danger, int want)
        {
            for (int i = 0; i < qaTwParent.Length; i++)
            {
                qaTwParent[i] = -2;
            }

            int head = 0, tail = 0;
            qaTwQueue[tail++] = from;
            qaTwParent[from] = -1;

            while (head < tail)
            {
                int r = qaTwQueue[head++];
                bool safe = (danger & (1 << r)) == 0;

                if (safe && (want == 1 ? r != from : QaTwTowerIn(r) != null))
                {
                    return r;
                }

                for (int d = 0; d < 4; d++)
                {
                    int n = RaidSimulation.NeighborRoom(r, d == 0 ? -1 : d == 1 ? 1 : 0, d == 2 ? -1 : d == 3 ? 1 : 0);

                    if (n < 0
                        || qaTwParent[n] != -2
                        || n == RaidSimulation.BossRoom
                        || (qaTwBlast & (1 << n)) != 0
                        || !sim.ProtoTcDoorOpen(r, n))
                    {
                        continue;
                    }

                    qaTwParent[n] = r;
                    qaTwQueue[tail++] = n;
                }
            }

            return -1;
        }

        // the edge point of the first door on the way to `room` (two steps so the door band |y| < .75 / |x| < .85 is entered straight)
        Vector2 QaTwDoorGoal(PlayerState p, int room)
        {
            int step = room;

            while (qaTwParent[step] != p.RoomId && qaTwParent[step] >= 0)
            {
                step = qaTwParent[step];
            }

            int dx = step % 3 - p.RoomId % 3, dy = step / 3 - p.RoomId / 3;
            Vector2 at = (Vector2)p.Position;

            // the final point lies beyond the room's movable edge (x +-14, y +-4.4), so the move input never drops to zero short of the
            //  door line (v206 run 2: a goal at x -9.2 was "reached" at -9.14 -> no input -> UpdateRoomTravel never fired)
            if (dx != 0)
            {
                return Mathf.Abs(at.y) > .45f && Mathf.Abs(at.x) < 7.4f ? new Vector2(dx * 7.6f, 0) : new Vector2(dx * 16f, 0);
            }

            return Mathf.Abs(at.x) > .45f ? new Vector2(0, -dy * 1.8f) : new Vector2(0, -dy * 6f);
        }

        // true = tower mode for this bot this tick (goal replaced; QaTowerCommand then decides the input)
        bool QaTowerGoal(PlayerState p, ref Vector2 goal)
        {
            qaTwTower = null;
            qaTwInRange = false;

            if (!qaTowerAttack || p.Hp <= 0 || p.RoomId == RaidSimulation.BossRoom || p.RoomId < 0 || p.RoomId >= RaidSimulation.RoomCount)
            {
                return false;
            }

            bool any = false;
            var list = sim.EldirObjects;

            for (int i = 0; i < list.Count; i++)
            {
                if (QaTwLiving(list[i]))
                {
                    any = true;
                    break;
                }
            }

            int danger = QaTwDangerMask();

            // v206 run 3: after the last tower broke, the bots stood still in rooms whose des_boom was still warning and took the blasts
            //  -> while a des_boom of the own room is pending, keep evading even with no tower left
            if (!any && (danger & (1 << p.RoomId)) == 0)
            {
                return false;
            }

            int target = QaTwSearch(p.RoomId, danger, 0);
            int mode = 0;

            if (target < 0 && (danger & (1 << p.RoomId)) != 0)
            {
                target = QaTwSearch(p.RoomId, danger, 1);
                mode = 1;
            }

            if (target < 0)
            {
                goal = (Vector2)p.Position;
                mode = 2;
            }
            else if (target != p.RoomId)
            {
                goal = QaTwDoorGoal(p, target);
            }
            else
            {
                var t = QaTwTowerIn(target);
                qaTwTower = t;
                float side = p.Position.x < t.Position.x - .25f
                    ? -1f
                    : p.Position.x > t.Position.x + .25f ? 1f : (qaTwFace != 0 ? -qaTwFace : -1f);
                qaTwFace = side < 0 ? 1 : -1; // face the tower
                goal = (Vector2)t.Position + new Vector2(side * 1.7f, (p.Id - 1.5f) * .15f);
                qaTwInRange = Mathf.Abs(p.Position.x - goal.x) < .55f && Mathf.Abs(p.Position.y - goal.y) < .6f;
            }

            if (p.RoomId != qaTwLogRoom || target != qaTwLogTarget || mode != qaTwLogMode)
            {
                qaTwLogRoom = p.RoomId;
                qaTwLogTarget = target;
                qaTwLogMode = mode;
                Debug.Log("[QA_TOWER] tick=" + sim.TickIndex + " slot=" + p.Id + " room=" + p.RoomId + " target=" + target + " mode=" + (mode == 0
                    ? "tower"
                    : mode == 1 ? "evade" : "idle") + " danger=" + danger + " attacks=" + qaTwAttacks);
            }

            // diagnostics while travelling (every 90 ticks): position, goal, the server's own travel rule for the next room, movement locks
            if (target >= 0 && target != p.RoomId && sim.TickIndex - qaTwDiagTick >= 90)
            {
                qaTwDiagTick = sim.TickIndex;
                int step = target;

                while (qaTwParent[step] != p.RoomId && qaTwParent[step] >= 0)
                {
                    step = qaTwParent[step];
                }

                Debug.Log("[QA_TOWER_DIAG] tick=" + sim.TickIndex + " slot=" + p.Id + " room=" + p.RoomId + " next=" + step + " pos=" + p.Position.x.ToString("F2") + "," + p.Position.y.ToString("F2") + " goal=" + goal.x.ToString("F2") + "," + goal.y.ToString("F2")
                     + " kind=" + sim.NabelMechanicKind + " coopRooms=" + (sim.NabelCoopRooms
                         ? 1
                         : 0) + " canTravel=" + (sim.CanNabelTravel(p.Id, step)
                         ? 1
                         : 0) + " door=" + (sim.ProtoTcDoorOpen(p.RoomId, step)
                         ? 1
                         : 0) + " stun=" + p.StunTime.ToString("F2") + " atk=" + p.AttackTime.ToString("F2")
                     + " act=" + p.ActionElapsed.ToString("F2") + "/" + p.ActionDuration.ToString("F2") + " jump=" + p.JumpHeight.ToString("F2") + " dash=" + p.DashTime.ToString("F2") + " held=" + sim.ProtoTcHeld + " roomTick=" + p.RoomChangedTick);
            }

            qaTwActiveTick = sim.TickIndex;
            return true;
        }

        PlayerCommand QaTowerCommand(PlayerState p, PlayerCommand c)
        {
            c.Run = true;
            // ringwave: r grows 150 -> 1500 px over 2000 ms (0.675 px/ms), 66 px thick, hits below z 5 once per player of its target list
            var list = sim.EldirObjects;

            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.ProtoTcRing || o.RoomId != p.RoomId || p.Id < 0 || p.Id > 30)
                {
                    continue;
                }

                if ((o.Progress & (1 << p.Id)) == 0 || (o.Counter & (1 << p.Id)) != 0)
                {
                    continue;
                }

                int r = ProtoTowerRules.RingRadius((sim.TickIndex - o.SpawnTick) * 50 / 3);
                int d = EldirSprayRules.Distance(RaidSimulation.EldirPx(o.Position), RaidSimulation.EldirPx(p.Position));

                if (d - r >= 0 && d - r < 110 && p.JumpHeight <= 0 && p.AttackTime <= 0)
                {
                    c.Jump = true;
                    c.Move = Vector2.zero;
                    return c;
                }
            }

            if (qaTwTower == null || !qaTwInRange)
            {
                return c;
            }

            if (p.AttackTime > 0 || p.JumpHeight > 0 || NabelGuard.InStance(p.Guard, sim.TickIndex))
            {
                return c;
            }

            int towerState = qaTwTower.State;

            if (towerState < 0
                || towerState == 7
                || towerState == 0 && (sim.TickIndex - qaTwTower.StateStartTick) * 50 < ProtoTowerRules.IncomHitFromMs * 3)
            {
                return c; // not hittable now (server TcTowerHittable)
            }

            if (p.Facing != qaTwFace)
            {
                c.Move = new Vector2(qaTwFace, 0);
                return c;
            }

            c.Move = Vector2.zero;
            c.Run = false;
            qaTwAttacks++;

            if (p.OverkillTime > 0 && p.OverkillAge > 1.2f)
            {
                c.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
                return c;
            }

            var skills = p.Job == CharacterJob.Muse ? qaTwMuseSkills : qaTwBerserkerSkills;

            for (int i = 0; i < skills.Length; i++)
            {
                var k = skills[i];

                if (k == SkillId.MuseNightDream)
                {
                    bool hurt = false;

                    for (int j = 0; j < sim.Players.Count; j++)
                    {
                        var q = sim.Players[j];

                        if (q.Hp < q.MaxHp * .8f)
                        {
                            hurt = true;
                            break;
                        }
                    }

                    if (!hurt)
                    {
                        continue;
                    }
                }

                if (p.Cooldowns[(int)k] <= 0 && p.Mp >= SkillBook.Get(k, p.Job).Mp)
                {
                    c.Skills = PlayerCommand.Bit(k);
                    return c;
                }
            }

            c.Basic = true;
            return c;
        }
    }
}
