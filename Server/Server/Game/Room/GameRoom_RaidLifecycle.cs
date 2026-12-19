using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using Server.DB;
using Server.Game.Object;
using Server.Game.Storage;

namespace Server.Game.Room
{
    public partial class GameRoom
    {
        private RaidParticipation _participation;
        private Player[] _raidPlayers;
        private ClientSession[] _raidResuming = Array.Empty<ClientSession>();
        private bool[] _raidResultsReturned = Array.Empty<bool>();
        private bool _raidClearWaiting, _raidRewardSaved;
        private long _raidResultsUntil;
        private RaidRewardRecord _raidReward;
        private static int _resumeTransfer;

        private bool InitializeParticipation()
        {
            _participation = new RaidParticipation(_raidRoster.Length);
            _raidPlayers = _raidRoster.Select(s => s.MyPlayer).ToArray();
            _raidResuming = new ClientSession[_raidRoster.Length];
            _raidResultsReturned = new bool[_raidRoster.Length];
            return RaidResumeRegistry.RegisterParty(_raidPlayers.Select(player => player.PlayerDbId), this);
        }

        private bool UpdateRaidLifecycle()
        {
            long now = Environment.TickCount64;

            if (_raidClearWaiting)
            {
                UpdateClearCinematic(now);

                if (_raidRewardSaved && _clearCinemaReleased && now >= _raidResultsUntil)
                {
                    EndRaid("Clear");
                }

                return true;
            }

            foreach (var session in _raidRoster)
            {
                if (InterfereRoute(session) && _raid.NowUs - session.RaidRoute.LastActivityUs > 15000000)
                {
                    session.Disconnect();
                }
            }

            foreach (var guest in _interfereGuests.Values.ToArray())
            {
                if (InterfereRoute(guest.Session) && _raid.NowUs - guest.Session.RaidRoute.LastActivityUs > 15000000)
                {
                    guest.Session.Disconnect();
                }
            }

            // A socket close is visible immediately, even if its room-queue notification was delayed.
            for (int i = 0; i < _raidRoster.Length; i++)
            {
                if (_raidRoster[i].ConnectionClosed
                    && _participation.Members[i].State == RaidParticipation.Status.Connected
                    && !InterfereAway(i))
                {
                    OnRaidDisconnected(_raidRoster[i]);
                }
            }

            if (_raidEnded)
            {
                return true;
            }

            foreach (int slot in _participation.Expire(now))
            {
                RemoveRaidParticipant(slot);
            }

            return false;
        }

        private void RemoveRaidParticipant(int slot)
        {
            var session = _raidRoster[slot];
            SettleRaidCubes(slot);
            session.RaidRoute = null;
            _raid?.Engine.Revoke(_raidPlayers[slot].Id);
            _raid?.Engine.SetPresence(_raidPlayers[slot].Id, false, true);
            RaidResumeRegistry.Remove(_raidPlayers[slot].PlayerDbId, this);

            if (_raidResuming[slot] != null)
            {
                var pending = _raidResuming[slot];
                _raidResuming[slot] = null;
                pending.RaidResumePending = false;
                pending.ClearPendingTransfer();
                pending.Send(new S_RaidResume { Status = "Expired" });
            }

            // Voluntary departure uses the original transfer path. Expired offline actors have no scene to load.
            if (_participation.Members[slot].State == RaidParticipation.Status.Expired)
            {
                LeaveRoom(_raidPlayers[slot].Id, false);
                ObjectManager.Instance.Remove(_raidPlayers[slot].Id);
            }
        }

        public void BeginRaidResume(ClientSession session, int character)
        {
            int slot = Array.FindIndex(_raidPlayers, p => p.PlayerDbId == character);
            Action<string> reject = reason =>
            {
                session.RaidResumePending = false;
                session.Send(new S_RaidResume { Status = reason });
            };

            if (session.ConnectionClosed)
            {
                reject("Disconnected");
                return;
            }

            if (slot < 0
                || _raidRoster[slot].AccountDbId != session.AccountDbId
                || session.RaidProtocolVersion != _raidRoster[slot].RaidProtocolVersion)
            {
                reject("NotOriginalParticipant");
                return;
            }

            if (_raidRoster[slot].ConnectionClosed && _participation.Members[slot].State == RaidParticipation.Status.Connected)
            {
                OnRaidDisconnected(_raidRoster[slot]);
            }

            if (_raidEnded || _raidClearWaiting)
            {
                reject("EncounterEnded");
                return;
            }

            if (!_participation.CanResume(slot, Environment.TickCount64) || _raidResuming[slot] != null)
            {
                reject(_participation.Members[slot].State == RaidParticipation.Status.Connected ? "AlreadyConnected" : "ExpiredOrResuming");
                return;
            }

            _raidResuming[slot] = session;
            session.MyPlayer = _raidPlayers[slot];
            session.IsTransferring = true;
            session.PendingRoomId = RoomId;
            session.PendingRoomType = RoomType;
            session.PendingTransferId = System.Threading.Interlocked.Increment(ref _resumeTransfer);
            session.PendingSceneType = SceneType.SceneBakal;
            session.Send(new S_RaidResume
            {
                Status = "Loading",
                RemainingSeconds = (int)Math.Max(0, (_participation.Members[slot].Deadline - Environment.TickCount64) / 1000)
            });
            _raidPlayers[slot].Inven.SendTo(session);
            session.Send(new S_SceneMove
            {
                TargetRoomId = RoomId,
                TargetRoomType = RoomType,
                TransferId = session.PendingTransferId,
                SceneType = session.PendingSceneType
            });
        }

        internal void CompleteRaidResume(ClientSession session)
        {
            int slot = Array.IndexOf(_raidResuming, session);

            if (slot < 0 || !session.RaidResumePending)
            {
                return;
            }

            if (session.ConnectionClosed)
            {
                _raidResuming[slot] = null;
                return;
            }

            if (_raidEnded || _raidClearWaiting || !_participation.Resume(slot, Environment.TickCount64))
            {
                _raidResuming[slot] = null;
                session.RaidResumePending = false;
                session.ClearPendingTransfer();
                session.Send(new S_RaidResume { Status = "Expired" });
                return;
            }

            _raidResuming[slot] = null;
            _delta127.Reset();
            _raidRoster[slot] = session;
            _raidPlayers[slot].Session = session;
            session.RaidResumePending = false;
            session.ClearPendingTransfer();
            session.ResumeIngame();
            session.BindChat(this);
            int player = _raidPlayers[slot].Id;
            var binding = new SessionBinding(player, _raidBindings[player].Epoch + 1, 1, 0, false);
            _raidBindings[player] = binding;
            _raid.BindAuthenticatedParticipant(binding);
            _raid.Engine.SetPresence(player, true, false);
            var state = _raid.Engine.FinalSnapshot;
            var timing = state.Content != null ? RaidContentRules.Timing() : IntegrationRules.Timing();
            var start = new S_RaidStart
            {
                Alliance = _alliance?.Snapshot(),
                PartyIndex = _allianceParty,
                RaidContentId = RaidDefinitionId,
                Version = session.RaidProtocolVersion,
                Encounter = _raid.Engine.EncounterId,
                Self = player,
                Host = _raid.Engine.HostPlayer,
                HostEpoch = _raid.Engine.HostEpoch,
                ClockVersion = 1,
                ReceiveTimeOnly = true,
                ClockSync = session.RaidClockSync, ServerControls = _raid.Engine.DirectControls,
                TickUs = timing.TickUs,
                InputGraceUs = timing.InputGraceUs,
                ProposalGraceUs = timing.ProposalGraceUs,
                FinalizationDelayUs = timing.FinalizationDelayUs,
                Ruleset = state.Content != null ? RaidContentRules.Id : IntegrationRules.Id,
                EventSequence = _raid.Engine.EventSequence,
                ServerTimeUs = _raid.NowUs,
                Resumed = true
            };
            start.Fighters.AddRange(state.Fighters.Values.OrderBy(f => f.Id).Select(ToWire));

            if (state.Content != null)
            {
                start.Content = ByteString.CopyFrom(RaidSnapshotCodec.Encode(state.Content.Simulation));
                start.PlayerSlots.AddRange(state.Content.PlayerIds);
            }

            session.Send(new S_EnterGame { Player = _raidPlayers[slot].Info.Clone() });
            session.Send(start);
            session.RaidRoute = new RaidIngress(this, _raid, binding, session.RaidClockSync);
            Console.WriteLine("[RAID_RESUMED] encounter=" + start.Encounter + " slot=" + slot + " epoch=" + binding.Epoch);
        }

        private void BeginRaidClear()
        {
            if (_raidClearWaiting || _raidEnded)
            {
                return;
            }

            InterfereHostEnding("Clear");
            _alliance?.Finish(_allianceParty, RoomId, true);
            var eligible = _participation.Finish(Environment.TickCount64);

            // 2026-12-12 clear reward (user decisions 2026-12-12): Nabel / Bakal (raid) and Ergon (legion) pay every clear; the training room
            //  never does. Squad mode now pays its HUMAN player (the only roster seat); the bots are not in the roster, so nothing is paid or
            //  redirected for them (user correction 2026-12-12).
            bool practice = !RaidRewardRules.Rewarded(RaidDefinitionId);

            if (practice)
            {
                eligible = new bool[eligible.Length];
            }

            _raidClearWaiting = true;
            State = "RaidRewardPending";
            _raidReward = new RaidRewardRecord
            {
                Encounter = _raid.Engine.EncounterId,
                CompletedUtc = DateTime.UtcNow,
                SummaryJson = FinalRaidSummaryJson(),
                Content = RaidDefinitionId // 2026-12-12: the gold amount is checked against it (RaidRewardRules.GoldFor)
            };

            for (int i = 0; i < _raidRoster.Length; i++)
            {
                if (!InterfereAway(i))
                {
                    _raidRoster[i].RaidRoute = null; // an away seat's route belongs to the host room (GameRoom_Interfere.cs)
                }

                int equipment = eligible[i] ? RaidRewardStore.RollEquipment() : 0; // 2026-12-12: any job, tradeable only (job 1/5, then uniform)
                var equipmentData = equipment == 0 ? null : Server.Data.DataManager.ItemDict[equipment];
                _raidReward.Recipients.Add(new RaidRewardRecipient
                {
                    Slot = i,
                    AccountId = _raidRoster[i].AccountDbId,
                    CharacterId = _raidPlayers[i].PlayerDbId,
                    Name = _raidPlayers[i].Info.Name,
                    Eligible = eligible[i],
                    Amount = eligible[i] ? RaidRewardStore.ClearTokens : 0, // the 폭룡왕의 인장 stay (supply shop armour, user 2026-12-12)
                    Gold = eligible[i] ? RaidRewardRules.GoldFor(RaidDefinitionId) : 0,
                    EquipmentTemplate = equipment,
                    EquipmentName = equipmentData?.name,
                    EquipmentIcon = equipmentData?.iconPath,
                    Reason = eligible[i] ? "Clear" : practice ? "Practice" : _participation.Members[i].State.ToString()
                });
            }

            BeginClearCinematic();
            Broadcast(RaidRewardStore.Packet(_raidReward, "Pending"));
            QueueRaidReward();
        }

        private void ReturnClearedParticipant(int slot)
        {
            if (_raidResultsReturned[slot])
            {
                return;
            }

            _raidResultsReturned[slot] = true;
            SettleRaidCubes(slot);
            var session = _raidRoster[slot];
            RaidResumeRegistry.Remove(_raidPlayers[slot].PlayerDbId, this);
            session.Send(new S_RaidEnded { Encounter = _raid.Engine.EncounterId, Reason = "Clear" });
            RoomTransferService.Instance.StartRaidReturnToTownTransfer(this, new[] { session });
        }

        // What the result window needs, read from SQL before the room thread gets it.
        private sealed class SavedRaidRewards
        {
            public InventoryChange[] Cubes;
            public List<ItemDb>[] Items;
            public S_RaidRewards[] Receipts;
            public S_Gold[] Gold;
        }

        private void QueueRaidReward()
        {
            var record = _raidReward;
            // The fight is frozen, so the used cubes are final. They are taken before anyone can return to town.
            var cubes = Enumerable.Range(0, _raidRoster.Length).Select(TakeRaidCubes).ToArray();
            var loaded = new SavedRaidRewards { Cubes = new InventoryChange[cubes.Length] };
            RaidRewardOutbox.Enqueue(record, () =>
            {
                for (int i = 0; i < cubes.Length; i++)
                {
                    var use = cubes[i];
                    cubes[i] = null; // a retry must not take them again

                    if (use != null)
                    {
                        loaded.Cubes[i] = SaveRaidCubes(use);
                    }
                }

                LoadRaidRewards(record, loaded);
                Push(() => CompleteRaidRewards(loaded));
            });
        }

        // Reward thread: SQL only, no room state. Every read must succeed before completion is published; the outbox retries.
        private static void LoadRaidRewards(RaidRewardRecord record, SavedRaidRewards loaded)
        {
            var ids = record.Recipients.Select(r => r.CharacterId).ToArray();
            using (var db = new AppDbContext())
            {
                loaded.Items = ids.Select(id => db.Items.Where(item => item.OwnerDbId == id).ToList()).ToArray();
            }
            loaded.Receipts = record.Recipients.Select(r => RaidRewardStore.History(r.AccountId, r.CharacterId, record.Encounter)
                ?? throw new InvalidOperationException("Saved reward receipt missing")).ToArray();
            loaded.Gold = record.Recipients.Select(r =>
            {
                try
                {
                    return GoldShopService.Gold(r.AccountId, r.CharacterId);
                }
                catch (Exception e)
                {
                    Console.WriteLine("[GOLD][UNAVAILABLE] " + e.GetType().Name);
                    return null;
                }
            }).ToArray();
        }

        private void CompleteRaidRewards(SavedRaidRewards loaded)
        {
            if (_raidEnded || _raidRewardSaved)
            {
                return;
            }

            for (int i = 0; i < _raidPlayers.Length; i++)
            {
                var player = _raidPlayers[i];
                loaded.Cubes[i]?.Apply(player);

                // SQL-confirmed rewards into the existing character, including offline participants.
                foreach (var row in loaded.Items[i])
                {
                    if (player.Inven.Get(row.ItemDbId) == null)
                    {
                        var item = Server.Game.Item.MakeItem(row);

                        if (item != null)
                        {
                            player.Inven.Add(item);
                        }
                    }
                }
            }

            for (int i = 0; i < _raidRoster.Length; i++)
            {
                if (_participation.Members[i].State == RaidParticipation.Status.Left
                    || _participation.Members[i].State == RaidParticipation.Status.Expired)
                {
                    continue;
                }

                var session = _raidRoster[i];
                session.MyPlayer.Inven.SendTo(session);
                loaded.Receipts[i].Status = "Saved";
                session.Send(loaded.Receipts[i]);

                if (loaded.Gold[i] != null)
                {
                    session.Send(loaded.Gold[i]); // 2026-12-12 clear reward gold (S_Gold for the inventory window)
                }
            }

            _raidRewardSaved = true;
            if (_raidReward.Recipients.Any(r => r.Eligible)) _forestRecording?.Commit(_raidReward.CompletedUtc);
            else _forestRecording?.Abort();
            State = _clearCinemaReleased ? "RaidCleared" : "RaidCinematic";
            _raidResultsUntil = _clearCinemaReleased
                ? Environment.TickCount64 + RaidRewardPresentation.ResultMs(_raidReward.Recipients.Count, RaidDefinitionId)
                : long.MaxValue;
        }
    }
}
