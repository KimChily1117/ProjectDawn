#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-06 12-player alliance, part A: Bakal HP share (design Docs/architecture/alliance-12p-20261206.md).
    //  ORIGINAL (Research/BAKAL-ORIGINAL-MAP-SKASA-20261120.md 1-1): shared dungeons Bakal 24, Spirazzi 12, Skasa 26, Hismar 40 have
    //   [hp share monster group] 3 (the three parties chip one HP; bakal.etc keeps HP in 1/10000) and [PARTY MAX] 1 (one party at a time).
    //  PROJECT MAPPING: each battle party keeps its own room / simulation. The server alliance adds every party's OWN damage on a shared
    //   monster (in parts per million of that party's own max HP, so the per-party HP tables stay as calibrated) and schedules the other
    //   parties' total into this simulation through the encounter's replay timeline (EncounterEngine.ScheduleAllianceShare), exactly like a
    //   presence change: a finalized tick is never rewritten, every client gets the values in the confirmed snapshot.
    //  Monster index m: 0 Skasa, 1 Hismar, 2 Spirazzi (DragonRules order), 3 Bakal.
    //  AllianceShare layout: [0] on, [1] busy mask (bit m = another party is in / moving to m's dungeon), [2..5] others' ppm per m,
    //   [6..9] ppm of [2..5] already applied here. Everything is 0 for a one-party raid: nothing changes for 1-4 players.
    public partial class RaidSimulation
    {
        public const int AllianceShareLen = 10, AllianceMonsters = 4, AllianceBakal = 3, AlliancePpm = 1000000;
        public int[] AllianceShare = new int[AllianceShareLen];
        public bool AllianceShareOn => AllianceShare != null && AllianceShare.Length == AllianceShareLen && AllianceShare[0] != 0;
        public int AllianceBusyMask => AllianceShareOn ? AllianceShare[1] : 0;

        public int AllianceOthersPpm(int m) => AllianceShareOn ? AllianceShare[2 + m] : 0;

        public int AllianceAppliedPpm(int m) => AllianceShareOn ? AllianceShare[6 + m] : 0;

        // engine-scheduled update (replay timeline): on, busy mask, others' ppm [4]. Applied ppm stays the simulation's own.
        public void SetAllianceShare(int on, int busyMask, int[] othersPpm)
        {
            if (AllianceShare == null || AllianceShare.Length != AllianceShareLen)
            {
                AllianceShare = new int[AllianceShareLen];
            }

            AllianceShare[0] = on != 0 ? 1 : 0;
            AllianceShare[1] = busyMask & 15;

            for (int m = 0; m < AllianceMonsters; m++)
            {
                int v = othersPpm != null && m < othersPpm.Length ? othersPpm[m] : 0;
                AllianceShare[2 + m] = Math.Max(AllianceShare[2 + m], Math.Max(0, Math.Min(AlliancePpm, v)));
            } // monotone
        }

        public static int AllianceMonsterOfDest(int dest) => dest == BakalRouteRules.DestBakal
            ? AllianceBakal
            : dest >= BakalRouteRules.DestSkasa && dest < BakalRouteRules.DestSkasa + DragonRules.Count
                ? BakalRouteRules.DragonOfDest(dest)
                : -1;

        public bool AllianceDestBusy(int dest)
        {
            int m = AllianceMonsterOfDest(dest);
            return m >= 0 && (AllianceBusyMask & (1 << m)) != 0;
        }

        // the shared dungeon this party is in or moving to (bit m), reported to the alliance from the finalized state
        public int AllianceClaimMask
        {
            get
            {
                if (IsNabel || !BakalRouteEnabled)
                {
                    return 0;
                }

                bool anyone = false;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Departed)
                    {
                        anyone = true;
                        break;
                    }
                }

                if (!anyone || Mode != EncounterMode.Fighting)
                {
                    return 0;
                }

                int mask = 0;

                if (BakalLocation == BakalRouteRules.LocBakal)
                {
                    mask |= 1 << AllianceBakal;
                }
                else if (BakalLocation == BakalRouteRules.LocDragon && BakalDragon >= 0 && BakalDragon < DragonRules.Count)
                {
                    mask |= 1 << BakalDragon;
                }

                int md = AllianceMonsterOfDest(BakalMoveDest);

                if (md >= 0)
                {
                    mask |= 1 << md;
                }

                return mask;
            }
        }

        // the live HP object of monster m here, null when it does not exist yet (a dragon never entered) or is dead
        BossState AllianceMonsterState(int m)
        {
            if (m == AllianceBakal)
            {
                return BakalBossState;
            }

            if (m < 0 || m >= DragonRules.Count || DragonIsDead(m))
            {
                return null;
            }

            if (InDragonBossRoom && BakalDragon == m)
            {
                return Boss;
            }

            return (DragonStashedMask & (1 << m)) != 0 ? DragonStash(m) : null;
        }

        // HP left in ppm of this party's own max (the dead = 0, a dragon not met yet = full)
        public int AllianceHpPpm(int m)
        {
            if (m >= 0 && m < DragonRules.Count && DragonIsDead(m))
            {
                return 0;
            }

            if (m == AllianceBakal && Mode == EncounterMode.Victory)
            {
                return 0;
            }

            var b = AllianceMonsterState(m);

            if (b == null || b.MaxHp <= 0f)
            {
                return AlliancePpm;
            }

            return RaidHp.CeilPpm(b.Hp, b.MaxHp, AlliancePpm); // 2026-12-11 exact integer ppm (integer HP)
        }

        // this party's own damage on m (ppm), what the server adds up; the share applied here is not counted
        public int AllianceOwnPpm(int m) => Math.Max(0, AlliancePpm - AllianceHpPpm(m) - AllianceAppliedPpm(m));

        // one tick: apply the part of the others' damage not applied yet, above this simulation's own HP floors (Bakal p1 50 %, lock 55/30/10)
        void UpdateAllianceShare()
        {
            if (!AllianceShareOn || IsNabel || !BakalRouteEnabled || Mode != EncounterMode.Fighting)
            {
                return;
            }

            for (int m = 0; m < AllianceMonsters; m++)
            {
                int pending = AllianceShare[2 + m] - AllianceShare[6 + m];

                if (pending <= 0)
                {
                    continue;
                }

                if (m < DragonRules.Count && DragonIsDead(m))
                {
                    AllianceShare[6 + m] += pending;
                    continue;
                }

                int hp = AllianceHpPpm(m);

                if (hp - pending <= 0)
                {
                    AllianceSharedKill(m, pending);

                    if (Mode != EncounterMode.Fighting)
                    {
                        return;
                    }

                    continue;
                }

                var b = AllianceMonsterState(m);

                if (b == null || b.MaxHp <= 0f)
                {
                    continue; // a dragon not met yet: the share waits for its creation
                }

                int floor = 0;

                if (m == AllianceBakal)
                {
                    if (IntroEnabled && b.Phase == 1)
                    {
                        floor = AlliancePpm / 2;
                    }

                    if (BakalLockGrade > 0)
                    {
                        floor = Math.Max(floor, BakalLockPercent * (AlliancePpm / 100)); // 2026-12-11 exact integer lock line (was a float product)
                    }
                }

                int apply = Math.Min(pending, Math.Max(0, hp - floor));

                if (apply <= 0)
                {
                    continue;
                }

                b.Hp = Math.Max(0L, b.Hp - RaidHp.ShareCeil(b.MaxHp, apply, AlliancePpm)); // 2026-12-11 integer HP: the ceiling share, so AllianceHpPpm drops by exactly apply
                AllianceShare[6 + m] += apply;
            }
        }

        // the shared HP ran out through the other parties' damage
        void AllianceSharedKill(int m, int pending)
        {
            AllianceShare[6 + m] += pending;

            if (m == AllianceBakal)
            {
                var b = BakalBossState;

                if (b != null)
                {
                    b.Hp = 0;
                }

                Emit("AllianceSharedKill", Boss.Position, m, -1);

                if (!BakalBossHere || Boss.Phase == 1)
                {
                    End(EncounterMode.Victory); // here in phase 2 CheckEnd sees Hp 0 the same tick
                }

                return;
            }

            if (InDragonBossRoom && BakalDragon == m)
            {
                Boss.Hp = 0;
                return;
            } // the dragon's own death frame (UpdateDragonStep -> BeginDragonDeath)
            var s = DragonStash(m);

            if (s != null)
            {
                s.Hp = 0;
            }

            DragonDeadMask |= 1 << m;
            Emit("AllianceSharedKill", Boss.Position, m, -1);
            GrantBakalDragonBuffs(); // PROJECT READING: each party's board gets the kill roll (the original's per-party grant is not recovered)
        }

        // [PARTY MAX] 1: refuse a board travel / walk into a dungeon another party holds
        void AllianceBusyNotice(int dest)
        {
            int m = AllianceMonsterOfDest(dest);
            Boss.PatternName = (m == AllianceBakal
                ? "폭룡왕 바칼"
                : DragonRules.Names[Math.Max(
                    0,
                    Math.Min(DragonRules.Count - 1, m))]) + "의 던전에 다른 파티가 입장해 있습니다"; // PROJECT TEXT (original message not recovered)
            Emit("AllianceDungeonBusy", Vector2.zero, dest, -1);
        }
    }
}
