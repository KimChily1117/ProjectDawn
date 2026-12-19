using System;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using Server.Game.Room;

namespace Server
{
    public partial class ClientSession
    {
        public bool BlockDelta { get; private set; }
        public bool RaidDelta127 { get; private set; }
        public bool RaidClockSync
        {
            get; private set;
        }

        public int RaidProtocolVersion
        {
            get; private set;
        }
        // Immutable route published only after every binding has been installed on the room thread.
        internal volatile RaidIngress RaidRoute;
        internal bool RaidMatchRequested;
        internal int ForestStartPhase = 1; // the phase of the queued 깨어난 숲 run (MatchQueueKey.StartPhase)
        internal bool SquadMode; // 2026-12-01 Squad mode: the pending solo request is filled to four with server bots (no rewards)

        public void HandleRaidHello(C_RaidHello hello)
        {
            if (RaidMatchRequested || IsTransferring || MyPlayer?.Room?.UsesRaidCore == true)
            {
                Send(new S_RaidHello { Version = RaidProtocolVersion, Reason = "NegotiationLocked" });
                return;
            }

            RaidProtocolVersion = hello.Version == 1 || hello.Version == 3 ? hello.Version : 0;
            RaidClockSync = hello.ClockSync;
            RaidDelta127 = RaidProtocolVersion == 3 && hello.Delta127;
            BlockDelta = RaidDelta127 && hello.BlockDelta;
            Send(new S_RaidHello { Version = RaidProtocolVersion, Reason = RaidProtocolVersion > 0 ? "Ready" : "UnsupportedVersion" });
        }

        public void HandleRaidClockResponse(C_RaidClockResponse packet)
        {
            var route = RaidRoute;

            if (route == null || IsTransferring || MyPlayer?.Room != route.Room)
            {
                return;
            }

            if (!route.Allow(0))
            {
                Disconnect();
                return;
            }

            route.ClockResponse(packet, this);
        }

        public void HandleRaidInput(C_RaidInput packet)
        {
            var route = RaidRoute;

            if (route == null || IsTransferring || MyPlayer?.Room != route.Room || packet.Key == null)
            {
                return;
            }

            if (!route.Allow(1))
            {
                Disconnect();
                return;
            }

            var key = packet.Key;
            route.Combat.ReceiveInput(route.Binding, new PlayerInput(
                new InputKey(key.Encounter, key.Player, key.Epoch, key.Sequence),
                packet.ClientTimeUs, packet.ClockVersion, (InputKind)packet.Kind, packet.Value, packet.MoveX, packet.MoveY, packet.Buttons));
            route.Room.TryProcessForestIngress(route.Combat);
        }

        public void HandleRaidProposal(C_RaidProposal packet)
        {
            if (packet.Program.Length > 512)
            {
                Disconnect();
                return;
            }

            var route = RaidRoute;

            if (route == null || IsTransferring || MyPlayer?.Room != route.Room)
            {
                return;
            }

            if (!route.Allow(packet.Origin == null ? 3 : 2))
            {
                Disconnect();
                return;
            }

            InputKey? origin = packet.Origin == null ? (InputKey?)null : new InputKey(packet.Origin.Encounter,
                packet.Origin.Player, packet.Origin.Epoch, packet.Origin.Sequence);
            route.Combat.ReceiveHostProposal(route.Binding, new HostProposal(packet.Encounter, packet.HostEpoch,
                packet.Sequence, packet.StartTick, packet.Actor, packet.Definition, origin, packet.Program));
        }
    }

    internal sealed class RaidIngress
    {
        public readonly GameRoom Room;
        public readonly Server.Game.RaidCombatSession Combat;
        public readonly SessionBinding Binding;
        private long _window = Environment.TickCount64;
        private int _count;
        private long _lastActivityUs;
        public long LastActivityUs => System.Threading.Interlocked.Read(ref _lastActivityUs);
        private readonly ClockSynchronizer clock;

        public RaidIngress(GameRoom room, Server.Game.RaidCombatSession combat, SessionBinding binding, bool clockSync = false)
        {
            Room = room;
            Combat = combat;
            Binding = binding;
            _lastActivityUs = combat.NowUs;

            if (clockSync)
            {
                clock = new ClockSynchronizer(combat.InputGraceUs);
            }
        }

        public void PollClock(ClientSession session)
        {
            if (clock == null)
            {
                return;
            }

            lock (clock)
            {
                var token = clock.Challenge(Combat.NowUs);

                if (token != null)
                {
                    session.Send(new S_RaidClockChallenge { Encounter = Combat.Engine.EncounterId, Epoch = Binding.Epoch, Token = token });
                }
            }
        }

        public void ClockResponse(C_RaidClockResponse packet, ClientSession session)
        {
            if (clock == null || packet.Encounter != Combat.Engine.EncounterId || packet.Epoch != Binding.Epoch)
            {
                return;
            }

            lock (clock)
            {
                var mapping = clock.Respond(packet.Token, packet.ClientReceivedUs, packet.ClientSentUs, Combat.NowUs);

                if (mapping == null)
                {
                    return;
                }

                PublishClock(session, mapping);
            }
        }

        public void ObserveInput(ClientSession session, InputReceipt receipt)
        {
            if (clock == null) return;
            lock (clock)
            {
                var mapping = clock.ObserveAdmission(receipt.Input.ClockVersion, receipt.Result, Combat.NowUs);
                if (mapping != null) PublishClock(session, mapping);
            }
        }

        private void PublishClock(ClientSession session, ClockMapping mapping)
        {
                if (!mapping.Trusted)
                {
                    Console.WriteLine($"[RAID_CLOCK_FALLBACK] encounter={Combat.Engine.EncounterId} player={Binding.Player} version={mapping.Version} measuredRttUs={clock.RoundTripUs} rejectedSamples={clock.RejectedSamples}");
                }

                Binding.InstallClock(mapping);
                session.Send(new S_RaidClockState
                {
                    Encounter = Combat.Engine.EncounterId,
                    Version = mapping.Version,
                    OffsetUs = mapping.OffsetUs,
                    Trusted = mapping.Trusted,
                    ExpiresUs = mapping.ExpiresUs,
                    MaxBackdateUs = mapping.MaxBackdateUs,
                    UncertaintyUs = mapping.UncertaintyUs,
                    RoundTripUs = clock.RoundTripUs
                });
        }
        // v136 diagnostics: per-kind counts of the current window (0 clock, 1 input, 2 input proposal, 3 boss / room proposal)
        private readonly int[] _kinds = new int[4];
        private int _hostAnswers;
        public int HostRosterSize = 4;

        public bool Allow(int kind = 1)
        {
            lock (this)
            {
                long now = Environment.TickCount64;

                if (now - _window >= 1000)
                {
                    _window = now;
                    _count = 0;
                    _hostAnswers = 0;
                    System.Array.Clear(_kinds, 0, _kinds.Length);
                }

                if (kind >= 0 && kind < _kinds.Length)
                {
                    _kinds[kind]++;
                }

                System.Threading.Interlocked.Exchange(ref _lastActivityUs, Combat.NowUs);

                // v136: the host answers every participant's input, so its input answers get their own budget of 240 per participant
                //  (four players sending every frame = 240 answers / s on top of its own traffic) -- found by the four-client measurement.
                if (kind == 2 && Binding.Player == Combat.Engine.HostPlayer)
                {
                    bool fits = ++_hostAnswers <= 240 * HostRosterSize;

                    if (!fits)
                    {
                        Console.WriteLine("[RAID_INGRESS_LIMIT] hostAnswers=" + _hostAnswers + " windowMs=" + (now - _window));
                    }

                    return fits;
                }

                bool allowed = ++_count <= 240; // Per authenticated connection (the host's input answers are counted above).
                if (!allowed)
                {
                    Console.WriteLine("[RAID_INGRESS_LIMIT] count=" + _count + " windowMs=" + (now - _window) + " clock=" + _kinds[0] + " input=" + _kinds[1] + " inputProposal=" + _kinds[2] + " bossProposal=" + _kinds[3]);
                }

                return allowed;
            }
        }
    }
}
