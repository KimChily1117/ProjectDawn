using System;
using Google.Protobuf.Protocol;

namespace Server.Game.Room
{
    public partial class GameRoom
    {
        RaidAllianceSession _alliance;
        int _allianceParty;
        long _allianceSentRevision = -1, _allianceNextUpdate;
        bool _allianceBossSeen;
        int _allianceBossHp = 1000; // 2026-12-06 RaidAllianceSession.BossHpReport
        internal void AttachAlliance(RaidAllianceSession alliance, int party, int size)
        {
            lock (_updateGate)
            {
                alliance.Reserve(party, RoomId, size);
                _alliance = alliance;
                _allianceParty = party;
                _allianceBossSeen = false;
                _allianceBossHp = 1000;
            }
        }

        internal void CancelPreparedRaid()
        {
            lock (_updateGate)
            {
                if (!IsEmpty)
                {
                    throw new InvalidOperationException("Cannot cancel an occupied preparation");
                }

                _raidEnded = true;
                UsesRaidCore = false;

                if (_raidPlayers != null)
                {
                    foreach (var player in _raidPlayers)
                    {
                        RaidResumeRegistry.Remove(player.PlayerDbId, this);
                    }
                }

                RoomManager.Instance.TryRemoveEmptyDungeonRoom(this, "AlliancePreparationRollback", true);
            }
        }
        // 2026-12-06 part A: Bakal HP share (RaidAllianceSession.ShareReport, RaidSimulation.AllianceShare.cs). Reads the FINALIZED state only;
        //  the reply enters this encounter's replay timeline at its next unreplayed tick (EncounterEngine.ScheduleAllianceShare).
        int[] _allianceShareSent;

        void ExchangeAllianceShare(DnfRaidDemo.RaidSimulation sim)
        {
            if (!_alliance.ShareEnabled || sim.IsNabel)
            {
                return;
            }

            var own = new int[RaidAllianceSession.ShareMonsters];

            for (int m = 0; m < own.Length; m++)
            {
                own[m] = sim.AllianceOwnPpm(m);
            }

            var reply = _alliance.ShareReport(_allianceParty, RoomId, _raid.Engine.EncounterId, own, sim.AllianceClaimMask);

            if (reply.On == 0)
            {
                return;
            }

            var next = new[] { reply.On, reply.Busy, reply.Others[0], reply.Others[1], reply.Others[2], reply.Others[3] };

            if (_allianceShareSent != null && next.AsSpan().SequenceEqual(_allianceShareSent))
            {
                return;
            }

            _allianceShareSent = next;
            _raid.Engine.ScheduleAllianceShare(reply.On, reply.Busy, reply.Others);

            if (_allianceShareLogs++ < 64)
            {
                Console.WriteLine($"[ALLIANCE_SHARE] room={RoomId} party={_allianceParty} busy={reply.Busy} others={string.Join(",", reply.Others)} own={string.Join(",", own)}");
            }
        }
        int _allianceShareLogs;

        void PublishAllianceProgress()
        {
            if (_alliance == null || _raid == null || Environment.TickCount64 < _allianceNextUpdate)
            {
                return;
            }

            _allianceNextUpdate = Environment.TickCount64 + 100;
            var final = _raid.Engine.DirectControls ? _raid.Engine.OwnerFinal : _raid.Engine.FinalSnapshot;

            if (final.Content != null)
            {
                var fsim = final.Content.Simulation;
                var boss = fsim.Boss;
                _alliance.Progress(_allianceParty, RoomId, _raid.Engine.EncounterId,
                    RaidAllianceSession.BossHpReport(
                        ref _allianceBossSeen,
                        ref _allianceBossHp,
                        !fsim.IsNabel || fsim.NabelLocation >= 0 && DnfRaidDemo.RaidSimulation.NabelFieldIsBoss(fsim.NabelLocation),
                        boss.Hp,
                        boss.MaxHp), boss.Phase,
                    RaidAllianceSession.BoardCellReport(
                        fsim.IsNabel,
                        fsim.NabelInCamp,
                        fsim.NabelInNightmare,
                        fsim.NabelCell,
                        fsim.NabelCanTravel,
                        out bool boardBattle), boardBattle); // 12p interfere board marks; 0 = the start point (base camp / nightmare room, 악몽 slot) -- the nightmare room no longer reports its stale field cell (2026-12-07)
                ExchangeAllianceShare(final.Content.Simulation);
                ExchangeInterfere(final.Content.Simulation);
            }

            var snapshot = _alliance.Snapshot();

            if (snapshot.Revision == _allianceSentRevision)
            {
                return;
            }

            _allianceSentRevision = snapshot.Revision;
            Broadcast(new S_RaidFrame
            {
                Encounter = _raid.Engine.EncounterId,
                FinalizedTick = final.Tick,
                ServerTimeUs = _raid.NowUs,
                Alliance = snapshot
            });
        }
    }
}
