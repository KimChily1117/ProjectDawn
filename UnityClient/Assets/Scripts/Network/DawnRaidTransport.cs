using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using ProjectDawn.Network;

namespace DnfRaidDemo
{
    // Existing Unity renderer consumes this adapter's confirmed state plus personal visual prediction.
    public sealed class DawnRaidTransport : IDisposable
    {
        public readonly RaidNetworkClient Client = new RaidNetworkClient();

        public RaidAlliance Alliance
        {
            get
            {
                lock (networkGate)
                {
                    return Client.Alliance?.Clone();
                }
            }
        }

        public int AllianceParty
        {
            get
            {
                lock (networkGate)
                {
                    return Client.Start?.PartyIndex ?? -1;
                }
            }
        }
        private TcpClient tcp;
        private Stream stream;
        private readonly object networkGate = new object();
        private readonly ConcurrentQueue<Action> dispatch = new ConcurrentQueue<Action>();
        private Thread worker;
        private volatile bool stopped;
        private bool started;
        public string EndReason { get; private set; } = "";
        private readonly List<byte> bytes = new List<byte>();
        private RaidPresentationTimeline timeline;
        static readonly bool reuseProjection = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-frame-reuse") < 0;
        long projectionBytes;
        int projectionSamples;
        private long tickUs, selfId, lastFrameServerUs, lastFrameLocalUs;
        private readonly List<string> presentationAudit = new List<string>();
        public int TimelineSamples, TimelineMaxLeadTicks;
        public long TimelineLeadSum;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private RaidSimulation confirmed;
        private double lastSend;
        // v159 measurement only: PROJECT_DAWN_CONFIRM_TRACE=<folder> -> client-confirm-<slot>-<pid>.csv
        //  S,seq,clientUs,stampTick,skill(0/1),clockOffsetUs,trusted | R,finalTick,serverTimeUs,receivedLocalUs | A,finalTick,appliedLocalUs | X,kind,result (rejections)
        private static readonly string traceFolder = Environment.GetEnvironmentVariable("PROJECT_DAWN_CONFIRM_TRACE");
        private StreamWriter trace;
        private readonly object traceGate = new object();

        private void Trace(string line)
        {
            if (string.IsNullOrEmpty(traceFolder))
            {
                return;
            }

            lock (traceGate)
            {
                try
                {
                    if (trace == null)
                    {
                        Directory.CreateDirectory(traceFolder);
                        trace = new StreamWriter(
                            Path.Combine(traceFolder, "client-confirm-" + LocalSlot + "-" + Process.GetCurrentProcess().Id + ".csv"),
                            true)
                        {
                            AutoFlush = true
                        };
                    }

                    trace.WriteLine(line);
                }
                catch (IOException) { }
            }
        }
        private long pendingSkills;
        // v136: the edges of the last packet -- the same keys again within 45 ms wait for the next send instead of a packet per frame
        //  (a held / auto-pressed skill that cannot fire, e.g. in a cinematic, sent 60 packets / s and every one needs the host's answer)
        private long lastSentSkills;
        private int lastSentButtons;
        private bool lastSentHold;
        private int lastSentLevels;
        private float lastSentMoveX, lastSentMoveY;
        public int LevelChangeSends; // 2026-12-01: see Input
        private static readonly bool moveSendThrottle = Array.IndexOf(Environment.GetCommandLineArgs(), "--move-send-throttle") >= 0;
        private int pendingButtons;
        private readonly Queue<int> pendingMuseNotes = new Queue<int>();
        private string coopAuditKey = "";

        public int LocalSlot
        {
            get; private set;
        }
        public int ConfirmedTick => confirmed?.TickIndex ?? 0;

        public bool AwaitingAnimaPhase
        {
            get; private set;
        }

        public RaidSimulation ConfirmedAuditSnapshot() => confirmed?.Clone();

        internal bool? OutrageFloorStatus(int slot, int sequence, out RaidVector landing)
        {
            var player = confirmed != null && slot >= 0 && slot < confirmed.Players.Count ? confirmed.Players[slot] : null;
            landing = player == null ? RaidVector.zero : player.OutrageLanding;
            return RaidPartyPresentationPolicy.OutrageFloorStatus(player, sequence);
        }

        public int ConfirmedLocalRoom => confirmed != null && LocalSlot >= 0 && LocalSlot < confirmed.Players.Count
            ? confirmed.Players[LocalSlot].RoomId
            : -1;

        public MusePartyBuffState ConfirmedMuseBuffs(int slot)
        {
            if (confirmed == null || slot < 0 || slot >= confirmed.Players.Count)
            {
                return new MusePartyBuffState();
            }

            var player = confirmed.Players[slot];
            return player.Hp <= 0 || player.Departed ? new MusePartyBuffState() : player.MuseBuffs.Clone();
        }

        public int ConfirmedMuseBuffUntil(int slot, bool speed)
        {
            if (confirmed == null || slot < 0 || slot >= confirmed.Players.Count)
            {
                return 0;
            }

            var player = confirmed.Players[slot];

            if (player.Hp <= 0 || player.Departed)
            {
                return 0;
            }

            return speed ? player.MuseSpeedUntilTick : player.MusePowerUntilTick;
        }
        public bool Connected => started && !stopped;
        public string Status { get; private set; } = "서버 연결 중";

        public int Frames
        {
            get; private set;
        }

        public int SentInputs
        {
            get; private set;
        }

        public int Rejections
        {
            get; private set;
        }

        public long LastEvent
        {
            get; private set;
        }
        public readonly HashSet<int> Skills = new HashSet<int>();
        public readonly HashSet<int> Patterns = new HashSet<int>();
        public readonly HashSet<string> FinalHashes = new HashSet<string>();
        public event Action<CombatEvent> PersonalFeedback;
        public event Action<RaidEvent> FinalEvent;
        public int ClockMappedInputs, ClockFallbackInputs;
        public long ClockRttUs, ClockVersion;
        public bool ClockTrusted;

        public int MeteorAvoids
        {
            get; private set;
        }

        public int GroundAvoids
        {
            get; private set;
        }

        public float MaximumJump
        {
            get; private set;
        }
        private readonly List<string> audit = new List<string>();
        private readonly HashSet<string> confirmedOverkillContacts = new HashSet<string>();
        public event Action<IMessage> FlowMessage;
        // 2026-12-01 hit-sync diagnostic (RaidDemoApp.HitSync.cs): every final frame in order -- the previous and the new confirmed state. Read only.
        public event Action<RaidSimulation, RaidSimulation> ConfirmedStep;
        internal static readonly bool OutragePairQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--outrage-pair-qa") >= 0;
        readonly HashSet<string> confirmedPairHits = new HashSet<string>();
        readonly bool automatic;
        readonly LobbyIdleProbe idleProbe = new LobbyIdleProbe();
        readonly Timer idleTimer;
        volatile bool loggedIn;
        // 2026-12-17: the log has no clock, so a lost connection and a client that closed itself could not be told apart from the server side.
        long lastReceiveMs;
        string CloseStamp() => $"utc={DateTime.UtcNow:O} silenceMs={clock.ElapsedMilliseconds - Interlocked.Read(ref lastReceiveMs)}";

        void CheckLobbyConnection(object state)
        {
            if (stopped || !loggedIn || !idleProbe.Take(clock.ElapsedMilliseconds)) return;
            try
            {
                // Repeating the same protocol hello is idempotent. It receives
                // a reply even while a match has locked the negotiated version.
                // Never do this for automatic QA, where a hello creates a room.
                Client.Negotiate(3);
            }
            catch (Exception e) when (e is IOException || e is SocketException ||
                e is ObjectDisposedException || e is InvalidOperationException)
            {
                // Unblock the reader and let NetworkLoop own the disconnect.
                tcp?.Close();
            }
        }

        public void SendFlow(IMessage message) => Send(message);

        public DawnRaidTransport(
            string host,
            int port,
            bool automatic = true,
            string account = "",
            string invite = "",
            string password = null,
            string launchTicket = null)
        {
            this.automatic = automatic;
            stream = launchTicket != null
                ? CloudTransport.ConnectTicket(host, port, account, launchTicket, out tcp)
                : password == null
                ? CloudTransport.Connect(host, port, account, invite, out tcp)
                : CloudTransport.ConnectMember(host, port, account, password, out tcp);
            Client.PatternPlanner = new LuaPatternPlanner(UnityEngine.Resources.Load<UnityEngine.TextAsset>("DawnLua/bakal_patterns").text + "\n" + UnityEngine.Resources.Load<UnityEngine.TextAsset>("DawnLua/nabel_patterns").text);
            Client.Send = Send;
            Client.Started += s => Enqueue(() =>
            {
                EndReason = "";
                AwaitingAnimaPhase = false;
                pendingSkills = pendingButtons = 0;
                pendingMuseNotes.Clear();
                lastSend = 0;
                lastSentSkills = 0;
                lastSentButtons = 0;
                TimelineLeadSum = 0;
                Frames = SentInputs = Rejections = ClockMappedInputs = ClockFallbackInputs = TimelineSamples = TimelineMaxLeadTicks = MeteorAvoids = GroundAvoids = 0;
                LastEvent = s.EventSequence;
                MaximumJump = 0;
                ClockRttUs = ClockVersion = 0;
                ClockTrusted = false;
                Skills.Clear();
                Patterns.Clear();
                FinalHashes.Clear();
                audit.Clear();
                presentationAudit.Clear();
                confirmedOverkillContacts.Clear();
                confirmedPairHits.Clear();
                started = true;
                lastFrameServerUs = s.ServerTimeUs;
                lastFrameLocalUs = Client.NowUs;
                LocalSlot = s.PlayerSlots.IndexOf(s.Self);
                confirmed = RaidSnapshotCodec.Decode(s.Content.ToByteArray());
                tickUs = s.TickUs;
                selfId = s.Self;
                timeline = new RaidPresentationTimeline(LocalSlot)
                {
                    PredictPatterns = predictPatterns,
                    PredictLowAttacks = predictLowAttacks,
                    PredictSoloMobs = predictSoloMobs
                };
                patSelect = patPredicted = patConfirmed = patAttack = patArea = -1;
                patOffLogged = false;
                UnityEngine.Debug.Log("[PATTERN_PRED] start enabled=" + predictPatterns + " lowAttacks=" + predictLowAttacks);
                timeline.Feedback += e => PersonalFeedback?.Invoke(e);
                timeline.FeedbackRetracted += k => FeedbackRetracted?.Invoke(k);
                LocalVpPacked = RaidNetwork.LocalVpPacked(confirmed.Players[LocalSlot].Job);

                if (LocalVpPacked != 0)
                {
                    SendVpLoadout(); // v137 the player's skill VP choices, once per encounter
                }

                timeline.Activated += (z, activation, observed, p) =>
                {
                    if (z.Tag == "DawnMeteorImpact" || z.Tag == "DawnMeteorShockwave")
                    {
                        presentationAudit.Add("zone " + z.Id + " " + z.Tag + " " + activation + " " + observed + " " + p.JumpHeight.ToString(
                            "R",
                            System.Globalization.CultureInfo.InvariantCulture));
                    }

                    if (z.Tag == "DawnMeteorShockwave" && z.RoomId == p.RoomId && p.Hp > 0)
                    {
                        if (p.Invulnerable > 0)
                        {
                            presentationAudit.Add("invulnerable " + z.Id + " " + activation);
                        }
                        else if (System.Math.Max(p.JumpHeight, RaidSimulation.SkillElevation(p)) >= RaidSimulation.JumpDodgeHeight)
                        {
                            presentationAudit.Add("safe " + z.Id + " " + activation);
                        }
                    }
                };
                Status = confirmed.Players.Count + "인 협동 · " + (Client.IsHost ? "방장" : "참가자") + " · 서버 검증";
                UnityEngine.Debug.Log("[DAWN_UNITY_STARTED] slot=" + LocalSlot + " host=" + Client.IsHost + " encounter=" + s.Encounter);
            });
            Client.Frame += f =>
            {
                long received = Client.NowUs;

                if (f.Content.Length > 0)
                {
                    Trace(FormattableString.Invariant($"R,{f.FinalizedTick},{f.ServerTimeUs},{received}"));
                }

                // v161 measurement: the content events this client was given (compared with the server's E lines)
                if (!string.IsNullOrEmpty(traceFolder))
                {
                    foreach (var e in f.Events)
                    {
                        if (e.Kind.StartsWith("Content", StringComparison.Ordinal))
                        {
                            Trace(FormattableString.Invariant($"E,{e.Sequence},{e.EvaluatedTick},{e.Kind},{e.Target},{e.Damage},{e.HpAfter}"));
                        }
                    }
                }

                Enqueue(() =>
                {
                    lastFrameServerUs = f.ServerTimeUs;
                    lastFrameLocalUs = received;

                    if (f.Content.Length == 0)
                    {
                        return;
                    }

                    Trace(FormattableString.Invariant($"A,{f.FinalizedTick},{Client.NowUs},{(Client.ClockState != null ? Client.ClockState.OffsetUs : 0)},{(Client.ClockTrusted ? 1 : 0)}"));
                    var hitSyncBefore = confirmed;
                    confirmed = RaidSnapshotCodec.Decode(f.Content.ToByteArray());
                    Frames++;

                    if (ConfirmedStep != null && hitSyncBefore != null)
                    {
                        ConfirmedStep(
                            hitSyncBefore,
                            confirmed); // 2026-12-01 hit-sync diagnostic: no subscriber unless F2 / --trace-hit-sync
                    }

                    if (Array.IndexOf(Environment.GetCommandLineArgs(), "--phase-two-validation") >= 0)
                    {
                        var cp = confirmed.Players[LocalSlot];

                        foreach (var z in confirmed.Zones.Where(z => z.Age >= 0
                            && z.Age <= z.Telegraph + z.ActiveTime
                            && (z.Tag == DawnPatternRules.FlameBreath || RaidSimulation.IsStompZone(z))))
                        {
                            audit.Add(FormattableString.Invariant($"phase-zone {f.FinalizedTick} {z.Id} {(z.Tag == DawnPatternRules.FlameBreath ? "flame" : "stomp")} {z.Age:R} {z.Telegraph:R} {cp.Hp:R} {cp.JumpHeight:R} {cp.Invulnerable:R} {cp.RoomId} {cp.Position.x:R} {cp.Position.y:R} {RaidSimulation.Intersects(z, cp.Position, RaidSimulation.PlayerHurtboxHalfSize)}"));
                        }
                    }

                    if (OutragePairQa)
                    {
                        foreach (var hit in confirmed.Events.Where(e => e.Kind == "NabelMobHit"
                            && e.Skill == (int)SkillId.OutrageBreak
                            && e.SourceId == 0
                            && e.Value > 0))
                        {
                            if (confirmedPairHits.Add(hit.FeedbackKey))
                            {
                                audit.Add(FormattableString.Invariant($"outrage-hit {f.FinalizedTick} {hit.FeedbackKey} {hit.Value:R}"));
                            }
                        }
                    }

                    // Evidence from finalized server snapshots, distinct from immediate predicted feedback.
                    foreach (var hit in confirmed.Events.Where(e => e.Kind == "Damage"
                        && e.Skill == (int)SkillId.ExtremeOverkill
                        && e.TargetId < 0
                        && e.Value > 0))
                    {
                        if (!string.IsNullOrEmpty(hit.FeedbackKey) && confirmedOverkillContacts.Add(hit.FeedbackKey))
                        {
                            audit.Add("confirmed-overkill " + f.FinalizedTick + " " + hit.SourceId + " " + hit.SourceAction + " " + hit.HitIndex + " " + hit.Value.ToString(
                                "R",
                                System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }

                    // Audit confirmed bytes, never predicted HP. Shared tick/hash comparisons work across four processes.
                    if (f.FinalizedTick % 30 == 0)
                    {
                        using (var sha = System.Security.Cryptography.SHA256.Create())
                        {
                            string hash = BitConverter.ToString(sha.ComputeHash(f.Content.ToByteArray())).Replace("-", "");
                            audit.Add(f.FinalizedTick + " " + hash);
                            FinalHashes.Add(f.FinalizedTick + " " + hash);
                        }
                    }

                    foreach (var p in confirmed.Players)
                    {
                        MaximumJump = Math.Max(MaximumJump, p.JumpHeight);
                    }
                });
            };
            Client.Committed += e =>
            {
                int originSlot = e.Origin == null ? -1 : Client.Start.PlayerSlots.IndexOf(e.Origin.Player);
                Enqueue(() =>
                {
                    LastEvent = e.Sequence;

                    if (e.Kind == "ContentSkill")
                    {
                        Skills.Add(e.Damage);
                    }

                    if (e.Kind == "ContentPattern")
                    {
                        Patterns.Add(e.Damage);
                    }

                    if (e.Kind == "ContentDodge")
                    {
                        Skills.Add(3);
                    }

                    if (e.Kind == "ContentJumpAvoid")
                    {
                        GroundAvoids++;
                    }

                    if (e.Kind == "ContentMeteorJumpAvoid")
                    {
                        GroundAvoids++;
                        MeteorAvoids++;
                    }

                    if (e.Origin != null && (e.Kind == "ActionRejected" || e.Kind == "InputRejected"))
                    {
                        if (e.Origin.Player == selfId)
                        {
                            timeline?.Reject(e.Origin.Sequence);
                        }
                        else if (originSlot >= 0)
                        {
                            timeline?.RejectRemoteGuard(originSlot, e.Origin.Epoch, e.Origin.Sequence);
                        }
                    }

                    if (e.Kind == "ContentMeteorJumpAvoid" && e.Target == selfId)
                    {
                        presentationAudit.Add("avoid " + e.Damage + " " + e.EvaluatedTick);
                    }

                    if (e.Kind == "ContentMeteorShockwave")
                    {
                        presentationAudit.Add("shock " + e.Damage + " " + e.EvaluatedTick);
                    }

                    if (e.Kind == "ContentMeteorImpact")
                    {
                        presentationAudit.Add("impact " + e.Damage + " " + e.EvaluatedTick);
                    }

                    FinalEvent?.Invoke(e);

                    if (e.Kind.StartsWith("Content"))
                    {
                        audit.Add("event " + e.Sequence + " " + e.EvaluatedTick + " " + e.Kind + " " + e.Target + " " + e.Damage);
                    }
                });
            };
            Client.Ended += e => Enqueue(() =>
            {
                started = false;
                AwaitingAnimaPhase = false;
                pendingSkills = pendingButtons = 0;
                pendingMuseNotes.Clear();
                EndReason = e.Reason;
                Status = "전투 종료: " + e.Reason;
                UnityEngine.Debug.Log("[DAWN_UNITY_ENDED] " + e.Reason);
            });
            Client.ClockChanged += c => Enqueue(() =>
            {
                ClockRttUs = c.RoundTripUs;
                ClockVersion = c.Version;
                ClockTrusted = c.Trusted;
                UnityEngine.Debug.Log($"[DAWN_CLOCK] version={c.Version} trusted={c.Trusted} rttUs={c.RoundTripUs} offsetUs={c.OffsetUs} uncertaintyUs={c.UncertaintyUs} backdateUs={c.MaxBackdateUs}");
            });
            Client.InputReceived += r =>
            {
                int actor = Client.Start.PlayerSlots.IndexOf(r.Input.Key.Player);

                if (r.Input.Key.Player == Client.Start.Self)
                {
                    Enqueue(() =>
                    {
                        bool accepted = r.Result == (int)Admission.Admitted
                            || r.Result == (int)Admission.Duplicate && r.OriginalResult == (int)Admission.Admitted;

                        // v164 measurement: the tick this client predicted the input at against the tick the server applied it at
                        if (timeline != null && !string.IsNullOrEmpty(traceFolder))
                        {
                            Trace(FormattableString.Invariant($"K,{r.Input.Key.Sequence},{timeline.TrackedTick(r.Input.Key.Sequence)},{r.EffectiveTick},{r.Result},{(r.UsedReceiveTime ? 1 : 0)},{(r.Input.Value != 0 || (r.Input.Buttons & ~515) != 0 ? 1 : 0)},{Client.NowUs}"));
                        }

                        timeline?.Acknowledge(r.Input.Key.Sequence, r.EffectiveTick, accepted);

                        if (r.Result == (int)Admission.Admitted)
                        {
                            if (r.UsedReceiveTime)
                            {
                                ClockFallbackInputs++;
                            }
                            else
                            {
                                ClockMappedInputs++;
                            }
                        }
                    });
                }
                else if (actor >= 0 && r.Input.Kind == (int)InputKind.Controls && (r.Input.Buttons & 64) != 0)
                {
                    Enqueue(() =>
                    {
                        bool accepted = r.Result == (int)Admission.Admitted
                            || r.Result == (int)Admission.Duplicate && r.OriginalResult == (int)Admission.Admitted;

                        if (accepted)
                        {
                            timeline?.TrackRemoteGuard(actor, r.Input.Key.Epoch, r.Input.Key.Sequence, r.EffectiveTick);
                        }
                        else
                        {
                            timeline?.RejectRemoteGuard(actor, r.Input.Key.Epoch, r.Input.Key.Sequence);
                        }
                    });
                }
            };
            Client.Negotiate(3);
            if (!automatic)
                idleTimer = new Timer(CheckLobbyConnection, null, LobbyIdleProbe.CheckMs, LobbyIdleProbe.CheckMs);
            worker = new Thread(NetworkLoop) { IsBackground = true, Name = "Dawn raid transport and host proposals" };
            worker.Start();
        }

        private void Enqueue(Action action)
        {
            if (dispatch.Count >= 4096)
            {
                throw new IOException("Presentation queue exceeded bound");
            }

            dispatch.Enqueue(action);
        }

        private void NetworkLoop()
        {
            try
            {
                while (!stopped)
                {
                    ReceivePackets();
                }
            }
            catch (Exception e)
            {
                if (!stopped)
                {
                    string stamp = CloseStamp();
                    dispatch.Enqueue(() =>
                    {
                        EndReason = "TransportFailure";
                        Status = e.Message;
                        started = false;
                        AwaitingAnimaPhase = false;
                        UnityEngine.Debug.LogWarning("[DAWN_DISCONNECTED] " + stamp + " " + e.GetType().Name + " | " + e);
                    });
                }
            }
            finally
            {
                loggedIn = false;
                idleTimer?.Dispose();
                tcp?.Close();
            } // the stack names the frame or message that broke the transport
        }

        private void ReceivePackets()
        {
            if (tcp == null)
            {
                return;
            }

            if (bytes.Count < 4 || bytes.Count < (bytes[0] | bytes[1] << 8))
            {
                var incoming = new byte[65536];
                int n = stream.Read(incoming, 0, incoming.Length);

                if (n == 0)
                {
                    throw new IOException("서버 연결이 종료되었습니다.");
                }

                Interlocked.Exchange(ref lastReceiveMs, clock.ElapsedMilliseconds);
                if (!automatic) idleProbe.Received(clock.ElapsedMilliseconds);
                bytes.AddRange(incoming.Take(n));
            }

            int processed = 0;

            while (bytes.Count >= 4 && processed++ < 256)
            {
                int size = bytes[0] | (bytes[1] << 8);

                if (size < 4)
                {
                    throw new InvalidDataException("Invalid Dawn frame");
                }

                if (bytes.Count < size)
                {
                    break;
                }

                var id = (MsgId)(bytes[2] | (bytes[3] << 8));
                var body = bytes.GetRange(4, size - 4).ToArray();
                bytes.RemoveRange(0, size);
                IMessage message = Parse(id, body);

                if (message == null)
                {
                    continue;
                }

                if (!automatic && message is S_Login login)
                    loggedIn = login.LoginOK == 1;

                if (automatic && message is S_RaidHello hello && hello.Version == 3)
                {
                    Enqueue(() => Status = "4인 매칭 대기");
                    Send(new C_CreateRoom { PartySize = OutragePairQa ? 2 : 0 });
                }

                if (automatic && message is S_SceneMove move)
                {
                    Enqueue(() => Status = move.TargetRoomType == RoomType.Town ? "마을 복귀 완료" : "네 명 입장 준비 중");
                    Send(new C_SceneReady
                    {
                        TargetRoomId = move.TargetRoomId,
                        TransferId = move.TransferId,
                        TargetRoomType = move.TargetRoomType,
                        SceneType = move.SceneType
                    });
                }

                if (message is S_RaidCinematic)
                {
                    Enqueue(() =>
                    {
                        started = false;
                        Status = "레이드 클리어 · 시네마틱";
                    });
                }

                if (message is S_RaidRewards rewards && rewards.Status != "History")
                {
                    Enqueue(() =>
                    {
                        started = false;
                        Status = rewards.Status == "Saved" ? "레이드 클리어 · 보상 저장 완료" : "레이드 클리어 · 보상 저장 중";
                    });
                }

                if (message is S_RaidInput receipt
                    && receipt.Result != (int)Admission.Admitted
                    && receipt.Result != (int)Admission.Duplicate)
                {
                    Enqueue(() =>
                    {
                        Rejections++;
                        var input = receipt.Input;
                        var sync = Client.ClockState;
                        string age = sync != null && sync.Version == input.ClockVersion && !receipt.UsedReceiveTime
                            ? (receipt.ReceivedUs - input.ClientTimeUs - sync.OffsetUs).ToString() : "na";
                        UnityEngine.Debug.Log($"[DAWN_ADMISSION] input={(Admission)receipt.Result} player={input.Key.Player} seq={input.Key.Sequence} clock={input.ClockVersion} receivedUs={receipt.ReceivedUs} tick={receipt.EffectiveTick} fallback={receipt.UsedReceiveTime} mappedAgeUs={age} move={input.MoveX},{input.MoveY}");
                    });
                }

                if (message is S_RaidProposalResult proposal
                    && proposal.Result != (int)Admission.Admitted
                    && proposal.Result != (int)Admission.Duplicate)
                {
                    Enqueue(() =>
                    {
                        Rejections++;
                        UnityEngine.Debug.Log("[DAWN_ADMISSION] proposal=" + (Admission)proposal.Result);
                    });
                }

                if (!automatic)
                {
                    Enqueue(() => FlowMessage?.Invoke(message));
                }

                lock (networkGate)
                {
                    Client.Handle(message);
                }
            }
        }
        // 2026-12-02 --trace-awakening-cd (default OFF): once per second the local Muse's On the Stage / FINALE cool times as the server confirmed them, as the
        //  client displays them (prediction) and the wait the skill bar shows (RaidAwakeningLink.WaitLeft). Log line [AWK_CD].
        // 2026-12-02: ON by default until the user's "1각 쿨이 안 돌던데" case is caught in a real play log; --no-trace-awakening-cd turns it off.
        static readonly bool traceAwakeningCd = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-trace-awakening-cd") < 0;
        float awkCdNext;

        void TraceAwakeningCd(RaidSimulation conf, RaidSimulation shown)
        {
            if (UnityEngine.Time.unscaledTime < awkCdNext
                || LocalSlot < 0
                || LocalSlot >= conf.Players.Count
                || LocalSlot >= shown.Players.Count)
            {
                return;
            }

            var c = conf.Players[LocalSlot];
            var d = shown.Players[LocalSlot];

            if (c.Job != CharacterJob.Muse)
            {
                return;
            }

            awkCdNext = UnityEngine.Time.unscaledTime + 1f;
            int st = (int)SkillId.MuseOnTheStage, fin = (int)SkillId.MuseFinale;
            UnityEngine.Debug.Log(FormattableString.Invariant($"[AWK_CD] confirmedTick={conf.TickIndex} shownTick={shown.TickIndex} stage conf={c.Cooldowns[st]:F1} shown={d.Cooldowns[st]:F1} bar={RaidAwakeningLink.WaitLeft(d, SkillBook.Get(SkillId.MuseOnTheStage, d.Job)):F1} | finale conf={c.Cooldowns[fin]:F1} shown={d.Cooldowns[fin]:F1} bar={RaidAwakeningLink.WaitLeft(d, SkillBook.Get(SkillId.MuseFinale, d.Job)):F1} | mode={d.Muse.Mode} encore={d.Muse.EncoreAvailable} active={d.ActiveSkill}"));
        }

        public void Poll(RaidSimulation display)
        {
            int count = 0;

            while (count++ < 4096 && dispatch.TryDequeue(out var action))
            {
                action();
            }

            long now;
            lock (networkGate)
            {
                ClockTrusted = Client.ClockTrusted;
                now = ClockTrusted
                    ? Client.NowUs + Client.ClockState.OffsetUs
                    : lastFrameServerUs + Math.Max(0, Client.NowUs - lastFrameLocalUs);
            }

            if (confirmed == null)
            {
                return;
            }

            long projectStamp = Stopwatch.GetTimestamp();
            long at = started ? now / tickUs : confirmed.TickIndex;
            bool measure = RaidDemoApp.FrameCosts && started && confirmed.Mode == EncounterMode.Fighting;
            long before = measure ? GC.GetAllocatedBytesForCurrentThread() : 0;
            var projected = reuseProjection ? timeline.ProjectFrame(confirmed, at) : timeline.Project(confirmed, at);
            if (measure)
            {
                projectionBytes += GC.GetAllocatedBytesForCurrentThread() - before;
                projectionSamples++;
            }

            if (started)
            {
                TracePatterns(projected);
            }

            if (traceAwakeningCd && started)
            {
                TraceAwakeningCd(confirmed, projected);
            }

            // v164 measurement: what the per-frame re-simulation costs in the real client (5 s windows)
            {
                double ms = (Stopwatch.GetTimestamp() - projectStamp) * 1000.0 / Stopwatch.Frequency;
                predictFrames++;
                predictMs += ms;

                if (ms > predictMaxMs)
                {
                    predictMaxMs = ms;
                }

                predictTicks += timeline.ReplayTicks;

                if (timeline.ReplayTicks > predictMaxTicks)
                {
                    predictMaxTicks = timeline.ReplayTicks;
                }

                if (timeline.PendingInputs > predictMaxInputs)
                {
                    predictMaxInputs = timeline.PendingInputs;
                }

                if (timeline.Clamped)
                {
                    predictClamped++;
                }

                if (started && UnityEngine.Time.unscaledTime - predictWindow >= 5f)
                {
                    if (predictWindow > 0)
                    {
                        UnityEngine.Debug.Log(FormattableString.Invariant($"[PREDICT_COST] frames={predictFrames} meanMs={predictMs / Math.Max(1, predictFrames):F3} maxMs={predictMaxMs:F2} meanReplayTicks={predictTicks / (double)Math.Max(1, predictFrames):F1} maxReplayTicks={predictMaxTicks} maxInputHistory={predictMaxInputs} clampedFrames={predictClamped} patterns: {PatternPredictionStats}"));
                    }

                    if (projectionSamples > 0)
                    {
                        // Some release Mono players expose the API but return zero for all calls.
                        string measured = projectionBytes > 0 ? projectionBytes.ToString() : "unavailable";
                        UnityEngine.Debug.Log($"[PROJECTION_ALLOC] reuse={reuseProjection} calls={projectionSamples} bytes={measured}");
                        projectionBytes = 0;
                        projectionSamples = 0;
                    }
                    predictWindow = UnityEngine.Time.unscaledTime;
                    predictFrames = predictClamped = 0;
                    predictMs = predictMaxMs = 0;
                    predictTicks = 0;
                    predictMaxTicks = predictMaxInputs = 0;
                }
            }
            // v164 measurement: position corrections of the local character (see RaidPresentationTimeline.CorrectionDistance)
            CorrectionFrame = UnityEngine.Time.frameCount;
            CorrectionDistance = timeline.CorrectionDistance;
            CorrectionReason = timeline.CorrectionReason;
            ConfirmError = timeline.ConfirmError;

            if (started && (timeline.CorrectionDistance > .05f || timeline.ConfirmError > .05f))
            {
                Corrections++;

                if (Corrections <= 400)
                {
                    UnityEngine.Debug.Log(FormattableString.Invariant($"[POS_CORRECT] dist={timeline.CorrectionDistance:F2} reason={(timeline.CorrectionReason == "" ? "-" : timeline.CorrectionReason)} confirmError={timeline.ConfirmError:F2} tick={timeline.CorrectionTick} confirmedTick={confirmed.TickIndex} lead={projected.TickIndex - confirmed.TickIndex}"));
                }
            }

            AwaitingAnimaPhase = AnimaPhaseReadyGate.Awaiting(confirmed, projected.TickIndex, Connected);

            if (AwaitingAnimaPhase && AnimaPhaseReadyGate.SnapshotTimedOut(Client.NowUs, lastFrameLocalUs))
            {
                // Same upper bound as the authenticated transport's read timeout;
                // route to the existing reconnect flow instead of an endless hold.
                AwaitingAnimaPhase = false;
                started = false;
                EndReason = "TransportFailure";
                Status = "전투 상태 수신 시간 초과";
                tcp?.Close();
                return;
            }

            if (ClockTrusted && started)
            {
                TimelineSamples++;
                TimelineMaxLeadTicks = Math.Max(TimelineMaxLeadTicks, projected.TickIndex - confirmed.TickIndex);
                TimelineLeadSum += projected.TickIndex - confirmed.TickIndex;
            } // v136 mean lead = how old the confirmed state is
            display.Players = projected.Players;
            display.Boss = projected.Boss;
            display.Zones = projected.Zones;
            display.Events = projected.Events;
            // Content identity and cinematic boundaries are authoritative presentation state,
            // not the default Bakal values of the display-only simulation instance.
            display.ContentId = confirmed.ContentId;
            display.NabelStage = confirmed.NabelStage;
            display.NabelTransitionUntil = confirmed.NabelTransitionUntil;
            display.NabelBossPhase = confirmed.NabelBossPhase;
            display.NabelPhaseTransitionStartTick = confirmed.NabelPhaseTransitionStartTick;
            display.NabelPhaseTransitionUntil = confirmed.NabelPhaseTransitionUntil;
            // The timeline already preserves confirmed HP/progress/creation/destruction
            // while advancing timer-only ball motion. Do not replace it with old clocks.
            display.NabelObjectives = projected.NabelObjectives;
            display.EldirObjects = projected.EldirObjects;
            display.EldirDataGauge = confirmed.EldirDataGauge;
            display.EldirSecLevel = confirmed.EldirSecLevel; // v135 Eldir structures
            // 2026-11-20 relief drone / raid buffs (RaidSimulation.RaidBuffs.cs): scalars only; the damage-rate ones also feed the replay through the confirmed state
            display.ReliefFormKey = confirmed.ReliefFormKey;
            display.ReliefFormTicks = confirmed.ReliefFormTicks;
            display.ReliefSpawns = confirmed.ReliefSpawns;
            display.ReliefNextSpawnTick = confirmed.ReliefNextSpawnTick;
            display.ReliefBuffUntilTick = confirmed.ReliefBuffUntilTick;
            display.ReliefKills = confirmed.ReliefKills;
            display.ReliefTotalSpawns = confirmed.ReliefTotalSpawns;
            display.RaidBuffStacks = confirmed.RaidBuffStacks;
            display.RaidBuffRecharged = confirmed.RaidBuffRecharged;
            display.RaidBuffStartTick = confirmed.RaidBuffStartTick;
            display.RaidBuffDamageUntilTick = confirmed.RaidBuffDamageUntilTick;
            display.RaidBuffInvincibleUntilTick = confirmed.RaidBuffInvincibleUntilTick;
            display.RaidBuffUses = confirmed.RaidBuffUses;
            display.RaidBuffInterfereUntilTick = confirmed.RaidBuffInterfereUntilTick;
            display.RaidBuffGrants = confirmed.RaidBuffGrants;
            display.RaidBuffLastGrant = confirmed.RaidBuffLastGrant;
            display.NabelCoop = confirmed.NabelCoop.Clone();
            string coopKey = confirmed.NabelStage + ":" + confirmed.NabelBossPhase + ":" + confirmed.NabelMechanicKind + ":" + confirmed.NabelCoop.QtePhase + ":" + confirmed.NabelCoop.QteActor;

            if (coopKey != coopAuditKey)
            {
                coopAuditKey = coopKey;
                UnityEngine.Debug.Log("[NABEL_COOP_STATE] tick=" + confirmed.TickIndex + " key=" + coopKey + " progress=" + confirmed.NabelCoop.QteProgress + " shield=" + confirmed.NabelCoop.Shield);
            }

            display.NabelMechanicKind = confirmed.NabelMechanicKind;
            display.NabelMechanicStartTick = confirmed.NabelMechanicStartTick;
            display.NabelMechanicEndTick = confirmed.NabelMechanicEndTick;
            display.NabelMechanicProgress = confirmed.NabelMechanicProgress;
            display.NabelMechanicRequired = confirmed.NabelMechanicRequired;
            display.NabelMechanicPulse = confirmed.NabelMechanicPulse;
            display.NabelMechanicNextPulse = confirmed.NabelMechanicNextPulse;
            display.NabelMechanicTargetId = confirmed.NabelMechanicTargetId;
            display.NabelVulnerableUntilTick = confirmed.NabelVulnerableUntilTick;
            display.AnimaAtt2GroggyUntil = confirmed.AnimaAtt2GroggyUntil;
            display.EldirGroggyUntil = confirmed.EldirGroggyUntil;
            display.EldirGroggyRatePct = confirmed.EldirGroggyRatePct; // v192e the banner's NabelVulnerableRate
            // v204 Proto Frenzy scalars (c:Frenzy_Count, NUMBERSET, TARGET CASTING, skill-off / held bits): the drawing reads the clock zone, these keep the display sim complete
            display.ProtoFzCount = confirmed.ProtoFzCount;
            display.ProtoFzUi = confirmed.ProtoFzUi;
            display.ProtoFzCastEnd = confirmed.ProtoFzCastEnd;
            display.ProtoFzCastState = confirmed.ProtoFzCastState;
            display.ProtoFzCastLeft = confirmed.ProtoFzCastLeft;
            display.ProtoFzSkillOff = projected.ProtoFzSkillOff;
            display.ProtoFzHeld = projected.ProtoFzHeld;
            // v205 Proto Tower_Calling scalars (c:Tower_Num, seat, NUMBERSET, TARGET CASTING, penalty, held bits, the T20 +30 % attack / T21 move appendages, proc bits)
            //  and the running-main flag: ProtoTcAtkMask / AtkEnd feed ProtoTcAttackRate (NabelClashDamageMultiplier), so the display sim needs them too
            display.ProtoTcNum = confirmed.ProtoTcNum;
            display.ProtoTcSeat = confirmed.ProtoTcSeat;
            display.ProtoTcUi = confirmed.ProtoTcUi;
            display.ProtoTcCastState = confirmed.ProtoTcCastState;
            display.ProtoTcCastEnd = confirmed.ProtoTcCastEnd;
            display.ProtoTcCastLeft = confirmed.ProtoTcCastLeft;
            display.ProtoTcPenalty = confirmed.ProtoTcPenalty;
            display.ProtoTcHeld = projected.ProtoTcHeld;
            display.ProtoTcAtkMask = confirmed.ProtoTcAtkMask;
            display.ProtoTcAtkEnd = confirmed.ProtoTcAtkEnd;
            display.ProtoTcMoveMask = confirmed.ProtoTcMoveMask;
            display.ProtoTcMoveEnd = confirmed.ProtoTcMoveEnd;
            display.ProtoTcProc = confirmed.ProtoTcProc;
            display.ProtoMainRunning = confirmed.ProtoMainRunning;
            display.NextRoomMarkTick = projected.NextRoomMarkTick;
            display.PendingRoomMarkTick = projected.PendingRoomMarkTick;
            display.MarkTargets = projected.MarkTargets;
            display.PreviousMarkMask = projected.PreviousMarkMask;
            display.RoomsEnabled = projected.RoomsEnabled;
            display.MarkTarget = projected.MarkTarget;
            display.MarkDeadline = projected.MarkDeadline;
            display.RoomFires = projected.RoomFires;
            display.BossMoveUntil = projected.BossMoveUntil;
            display.Mode = confirmed.Mode;
            display.Elapsed = projected.Elapsed;
            display.TickIndex = projected.TickIndex;
            display.TimeLimit = confirmed.TimeLimit;
            display.IntroEnabled = confirmed.IntroEnabled;
            display.PhaseTransitionStartTick = confirmed.PhaseTransitionStartTick;
            display.ReviveCharges = confirmed.ReviveCharges;
            display.WipeDeadlineTick = confirmed.WipeDeadlineTick;
            // v66-v71 authoritative raid-progress state (mob rooms, base camp, battlefield board, rewards).
            display.NabelCorridor = confirmed.NabelCorridor;
            display.NabelCorridorStartTick = confirmed.NabelCorridorStartTick;
            display.NabelCorridorClearTick = confirmed.NabelCorridorClearTick;
            display.NabelCorridorNext = confirmed.NabelCorridorNext;
            display.NabelEntryCorridor = confirmed.NabelEntryCorridor;
            display.NabelDungeonStep = confirmed.NabelDungeonStep;
            display.NabelCellClearedMask = confirmed.NabelCellClearedMask;
            display.NabelBossRoomCleared = confirmed.NabelBossRoomCleared;
            display.NabelLocation = confirmed.NabelLocation;
            display.NabelFieldClearedMask = confirmed.NabelFieldClearedMask;
            display.NabelRaidDamageStacks = confirmed.NabelRaidDamageStacks;
            display.NabelRetreatCount = confirmed.NabelRetreatCount;
            display.NabelRetreatLockUntil = confirmed.NabelRetreatLockUntil;
            display.NabelBossWeakenStacks = confirmed.NabelBossWeakenStacks;
            display.BakalPreludeEnabled = confirmed.BakalPreludeEnabled;
            display.BakalPrelude = confirmed.BakalPrelude;
            display.BakalGateOpen = confirmed.BakalGateOpen;
            display.BakalPreludeRoom = confirmed.BakalPreludeRoom;
            display.BakalDungeonMoveTick = confirmed.BakalDungeonMoveTick;
            display.EncounterIntroStartTick = confirmed.EncounterIntroStartTick;
            display.BakalDoorCountdownStartTick = confirmed.BakalDoorCountdownStartTick;
            display.BakalRoomMoveTick = confirmed.BakalRoomMoveTick;
            display.BakalRoomArrivedTick = confirmed.BakalRoomArrivedTick;
            // 2026-11-20 Bakal route / Skasa / commander buffs (RaidSimulation.BakalRoute.cs, .Skasa.cs): scalars; the two stashed bosses are copied in place (no allocation)
            display.BakalLocation = confirmed.BakalLocation;
            display.BakalSubRoom = confirmed.BakalSubRoom;
            display.BakalMoveDest = confirmed.BakalMoveDest;
            display.BakalArrivedTick = confirmed.BakalArrivedTick;
            display.BakalLockNoticeTick = confirmed.BakalLockNoticeTick;
            display.BakalBuffTickets = confirmed.BakalBuffTickets;
            display.BakalBuffShared = confirmed.BakalBuffShared;
            display.BakalBuffReady0 = confirmed.BakalBuffReady0;
            display.BakalBuffReady1 = confirmed.BakalBuffReady1;
            display.BakalBuffReady2 = confirmed.BakalBuffReady2;
            display.BakalBuffReady3 = confirmed.BakalBuffReady3;
            display.BakalBuffReady4 = confirmed.BakalBuffReady4;
            display.BakalImmuneUntil = confirmed.BakalImmuneUntil;
            display.BakalDamageUntil = confirmed.BakalDamageUntil;
            display.BakalInvincibleUntil = confirmed.BakalInvincibleUntil;
            display.BakalBuffGrantA = confirmed.BakalBuffGrantA;
            display.BakalBuffGrantB = confirmed.BakalBuffGrantB;
            display.BakalBuffGrantTick = confirmed.BakalBuffGrantTick;
            display.BakalBuffLastUse = confirmed.BakalBuffLastUse;
            display.BakalBuffLastUseTick = confirmed.BakalBuffLastUseTick;
            display.BakalBuffUses = confirmed.BakalBuffUses;
            display.DragonAction = confirmed.DragonAction;
            display.DragonActionTick = confirmed.DragonActionTick;
            display.DragonFacing = confirmed.DragonFacing;
            display.DragonReady0 = confirmed.DragonReady0;
            display.DragonReady1 = confirmed.DragonReady1;
            display.DragonNextThink = confirmed.DragonNextThink;
            display.DragonTurnReady = confirmed.DragonTurnReady;
            display.DragonGaugeLockUntil = confirmed.DragonGaugeLockUntil;
            display.DragonBreaks = confirmed.DragonBreaks;
            display.DragonVulnUntil = confirmed.DragonVulnUntil;
            display.DragonBodyHits = confirmed.DragonBodyHits;
            display.SkasaBoomsMade = confirmed.SkasaBoomsMade;
            display.SkasaCrackMade = confirmed.SkasaCrackMade;
            display.DragonEntryTick = confirmed.DragonEntryTick;
            display.DragonDeathTick = confirmed.DragonDeathTick;
            display.DragonThinks = confirmed.DragonThinks;
            display.SkasaNormals = confirmed.SkasaNormals;
            display.SkasaTails = confirmed.SkasaTails;
            display.DragonTurns = confirmed.DragonTurns;
            display.BakalRoadCleared = confirmed.BakalRoadCleared;
            display.BakalEnteredOnce = confirmed.BakalEnteredOnce;
            display.BakalTimerStarted = confirmed.BakalTimerStarted;
            display.BakalStashed = confirmed.BakalStashed;
            display.SkasaLungeFromX = confirmed.SkasaLungeFromX;
            CopyBoss(display.BakalStash, confirmed.BakalStash);
            CopyBoss(display.SkasaStash, confirmed.SkasaStash);
            // round 10 dragons (RaidSimulation.Dragons.cs): scalars + the two new stashes copied in place (SkasaDead / SkasaStashed / SkasaEnteredOnce are bits of the masks)
            display.BakalDragon = confirmed.BakalDragon;
            display.DragonDeadMask = confirmed.DragonDeadMask;
            display.DragonEnteredMask = confirmed.DragonEnteredMask;
            display.DragonStashedMask = confirmed.DragonStashedMask;
            display.DragonBreaksPacked = confirmed.DragonBreaksPacked;
            display.DragonSub = confirmed.DragonSub;
            display.DragonSubTick = confirmed.DragonSubTick;
            display.DragonSubCount = confirmed.DragonSubCount;
            display.DragonAttack0s = confirmed.DragonAttack0s;
            display.DragonAttack1s = confirmed.DragonAttack1s;
            display.DragonLungeFromX = confirmed.DragonLungeFromX;
            CopyBoss(display.HismarStash, confirmed.HismarStash);
            CopyBoss(display.SpirazziStash, confirmed.SpirazziStash);
            display.BakalRetreatCount = confirmed.BakalRetreatCount;
            display.BakalRetreatLockUntil = confirmed.BakalRetreatLockUntil; // round 15 retreat
            // round 19 (RaidSimulation.BakalRoute.cs 공략 가속 / walking routes, RaidSimulation.SkasaDive.cs): scalars only
            display.BakalAccelUntil = confirmed.BakalAccelUntil;
            display.BakalAccelStartTick = confirmed.BakalAccelStartTick;
            display.BakalAccelCount = confirmed.BakalAccelCount;
            display.BakalAccelLastKind = confirmed.BakalAccelLastKind;
            display.BakalRoadDoorCode = confirmed.BakalRoadDoorCode;
            display.BakalRoadRoomMask = confirmed.BakalRoadRoomMask;
            display.SkasaDives = confirmed.SkasaDives;
            display.SkasaMarkTarget = confirmed.SkasaMarkTarget;
            display.SkasaMarkEvades = confirmed.SkasaMarkEvades;
            display.SkasaMarkHits = confirmed.SkasaMarkHits;
            display.SkasaMarkX = confirmed.SkasaMarkX;
            display.SkasaMarkY = confirmed.SkasaMarkY;
            display.SkasaDiveFromX = confirmed.SkasaDiveFromX;
            display.SkasaDiveFromY = confirmed.SkasaDiveFromY;
            display.SpzFbReady = confirmed.SpzFbReady;
            display.SpzSsReady = confirmed.SpzSsReady;
            display.SpzFbWin = confirmed.SpzFbWin;
            display.SpzFbWinMask = confirmed.SpzFbWinMask;
            display.SpzFbs = confirmed.SpzFbs;
            display.SpzSss = confirmed.SpzSss;
            display.SpzSsSpout = confirmed.SpzSsSpout;
            display.SpzFbFromY = confirmed.SpzFbFromY;
            display.SpzSsFromX = confirmed.SpzSsFromX;
            display.SpzSsFromY = confirmed.SpzSsFromY;
            display.SpzSsToX = confirmed.SpzSsToX;
            display.SpzSsToY = confirmed.SpzSsToY;
            display.SpzSsMgrX = confirmed.SpzSsMgrX;
            display.SpzSsMgrY = confirmed.SpzSsMgrY;
            display.SpzSsPullMask = confirmed.SpzSsPullMask; // round 22 Spirazzi FBreath / SwampSock (+ round 23 pull mask)
            display.HismarBossMap = confirmed.HismarBossMap;
            display.HismarGate0 = confirmed.HismarGate0;
            display.HismarGate1 = confirmed.HismarGate1;
            display.HismarRcProc = confirmed.HismarRcProc;
            display.HismarRcProcTick = confirmed.HismarRcProcTick;
            display.HismarRcStoneTime = confirmed.HismarRcStoneTime;
            display.HismarRcCount = confirmed.HismarRcCount;
            display.HismarRcWaitTick = confirmed.HismarRcWaitTick;
            display.HismarRcAllTick = confirmed.HismarRcAllTick;
            display.HismarRcWin = confirmed.HismarRcWin;
            display.HismarRcWinMask = confirmed.HismarRcWinMask;
            display.HismarRcAllMask = confirmed.HismarRcAllMask;
            display.HismarRcRevive = confirmed.HismarRcRevive;
            display.HismarRcs = confirmed.HismarRcs;
            display.HismarRcEscapes = confirmed.HismarRcEscapes;
            display.HismarRcAllHits = confirmed.HismarRcAllHits;
            display.HismarRcFromX = confirmed.HismarRcFromX;
            display.HismarRcFromY = confirmed.HismarRcFromY; // round 22 Hismar RoarCenter / second arena (gates, boss map, counter)
            {
                int gpn = confirmed.HismarGp != null ? System.Math.Min(confirmed.HismarGpN, confirmed.HismarGp.Length / 3) : 0;

                if (display.HismarGp == null || display.HismarGp.Length < gpn * 3)
                {
                    display.HismarGp = new float[System.Math.Max(48, gpn * 3)];
                }

                if (gpn > 0)
                {
                    System.Array.Copy(confirmed.HismarGp, display.HismarGp, gpn * 3);
                }

                display.HismarGpN = gpn;
            } // 2026-12-06 Hismar GaugePlusArea store (spawn tick, boss-map px): the client draws the yellow rings (RaidDemoApp.HismarBerserkGauge.cs)
            display.HismarRoarTime = confirmed.HismarRoarTime;
            display.HismarRoars = confirmed.HismarRoars;
            display.HismarStoneWarns = confirmed.HismarStoneWarns;
            display.HismarStoneExps = confirmed.HismarStoneExps;
            display.HismarR23Touches = confirmed.HismarR23Touches; // round 23 Hismar stone area / Roar
            if (confirmed.MonsterPoseState != null)
            {
                display.MonsterPoseState = (int[])confirmed.MonsterPoseState.Clone(); // 2026-11-30 monster body pose state (RaidMonsterPose.cs: fallback pose clock, Anima facing / groggy kind)
            }

            if (confirmed.BakalAiVar != null && display.BakalAiVar != null && display.BakalAiVar.Length == confirmed.BakalAiVar.Length)
            {
                System.Array.Copy(
                    confirmed.BakalAiVar,
                    display.BakalAiVar,
                    confirmed.BakalAiVar.Length); // 2026-11-30 original Bakal AI (RaidSimulation.BakalAi.cs)
            }

            if (confirmed.ErgonAiVar != null && display.ErgonAiVar != null && display.ErgonAiVar.Length == confirmed.ErgonAiVar.Length)
            {
                System.Array.Copy(confirmed.ErgonAiVar, display.ErgonAiVar, confirmed.ErgonAiVar.Length); // 2026-12-11 은자 에르곤 AI (RaidSimulation.ErgonAi.cs); stage 3 (v120, 128 slots): main states / count / casting gauge ride in the same array
            }

            if (confirmed.ErgonObj != null && display.ErgonObj != null && display.ErgonObj.Length == confirmed.ErgonObj.Length)
            {
                System.Array.Copy(confirmed.ErgonObj, display.ErgonObj, confirmed.ErgonObj.Length); // 2026-12-11 Ergon passive objects (RaidSimulation.ErgonObjects.cs); stage 3 pillar / hidden monster / finder rows too (ErgonPillars.cs)
            }

            if (confirmed.ErgonOcc != null && display.ErgonOcc != null && display.ErgonOcc.Length == confirmed.ErgonOcc.Length)
            {
                System.Array.Copy(confirmed.ErgonOcc, display.ErgonOcc, confirmed.ErgonOcc.Length); // 2026-12-11 p1done MP4 quakeoccupation rows (RaidSimulation.ErgonField.cs, snapshot v121)
            }

            if (confirmed.ErgonP2Var != null && display.ErgonP2Var != null && display.ErgonP2Var.Length == confirmed.ErgonP2Var.Length)
            {
                System.Array.Copy(confirmed.ErgonP2Var, display.ErgonP2Var, confirmed.ErgonP2Var.Length); // 2026-12-12 은자 에르곤 phase 2 (RaidSimulation.ErgonP2.cs, snapshot v122)
            }

            if (confirmed.BakalObj != null && display.BakalObj != null && display.BakalObj.Length == confirmed.BakalObj.Length)
            {
                System.Array.Copy(confirmed.BakalObj, display.BakalObj, confirmed.BakalObj.Length);
            }

            if (confirmed.BakalMainVar != null
                && display.BakalMainVar != null
                && display.BakalMainVar.Length == confirmed.BakalMainVar.Length)
            {
                System.Array.Copy(
                    confirmed.BakalMainVar,
                    display.BakalMainVar,
                    confirmed.BakalMainVar.Length); // 2026-12-01 Bakal main patterns (RaidSimulation.BakalMainCore.cs) // 2026-11-30 original Bakal passive objects (RaidSimulation.BakalObjects.cs)
            }

            display.BakalBossRoom = confirmed.BakalBossRoom; // 2026-12-01 stage 4: the room Bakal is in (RaidSimulation.Rooms.cs BossRoomId)
            if (confirmed.DragonVar != null && display.DragonVar != null && display.DragonVar.Length == confirmed.DragonVar.Length)
            {
                System.Array.Copy(
                    confirmed.DragonVar,
                    display.DragonVar,
                    confirmed.DragonVar.Length); // 2026-11-22 BAKAL-VARIETY round 1 (in place, no allocation)
            }

            display.DragonGrabMask = confirmed.DragonGrabMask;
            display.DragonGrabStage = confirmed.DragonGrabStage;
            display.DragonGrabTick = confirmed.DragonGrabTick;
            display.DragonGrabDir = confirmed.DragonGrabDir;
            display.DragonGrabs = confirmed.DragonGrabs;
            display.HismarKoRotate = confirmed.HismarKoRotate;
            display.HismarWeReady = confirmed.HismarWeReady;
            display.HismarWeCount = confirmed.HismarWeCount;
            display.HismarFcReady = confirmed.HismarFcReady;
            display.HismarFcTarget = confirmed.HismarFcTarget;
            display.HismarFcHit = confirmed.HismarFcHit;
            display.HismarWes = confirmed.HismarWes;
            display.HismarFcs = confirmed.HismarFcs;
            display.SpzLrReady = confirmed.SpzLrReady;
            display.SpzBbReady = confirmed.SpzBbReady;
            display.SpzGmArmed = confirmed.SpzGmArmed;
            display.SpzGmHitMask = confirmed.SpzGmHitMask;
            display.SpzBbArmed = confirmed.SpzBbArmed;
            display.SpzBbHitMask = confirmed.SpzBbHitMask;
            display.SpzGmWin = confirmed.SpzGmWin;
            display.SpzGmWinMask = confirmed.SpzGmWinMask;
            display.SpzGmRings = confirmed.SpzGmRings;
            display.SpzBbPending = confirmed.SpzBbPending;
            display.SpzLrs = confirmed.SpzLrs;
            display.SpzBbs = confirmed.SpzBbs;
            display.SpzGmEvades = confirmed.SpzGmEvades;
            display.DragonGrabX = confirmed.DragonGrabX;
            display.DragonGrabY = confirmed.DragonGrabY;
            display.DragonGrabZ = confirmed.DragonGrabZ;
            display.HismarGmX = confirmed.HismarGmX;
            display.HismarGmY = confirmed.HismarGmY;
            display.HismarFcDummyX = confirmed.HismarFcDummyX;
            display.HismarFcFromX = confirmed.HismarFcFromX;
            display.HismarFcFromY = confirmed.HismarFcFromY;
            display.SpzSafeX0 = confirmed.SpzSafeX0;
            display.SpzSafeY0 = confirmed.SpzSafeY0;
            display.SpzSafeX1 = confirmed.SpzSafeX1;
            display.SpzSafeY1 = confirmed.SpzSafeY1;
            display.SpzGmR = confirmed.SpzGmR;
            display.SpzGmX = confirmed.SpzGmX;
            display.SpzGmY = confirmed.SpzGmY; // round 21 dragon gimmicks (grab / WideExplosion / FlyCatch / LRBreath / BottomBreath)
            display.SkasaDiveReady = confirmed.SkasaDiveReady;
            display.HismarKoReady = confirmed.HismarKoReady;
            display.HismarKoTarget = confirmed.HismarKoTarget;
            display.HismarKoCaught = confirmed.HismarKoCaught;
            display.HismarKoSucceeded = confirmed.HismarKoSucceeded;
            display.HismarKoFails = confirmed.HismarKoFails;
            display.HismarKoNextCatch = confirmed.HismarKoNextCatch;
            display.SpirazziBreathReady = confirmed.SpirazziBreathReady;
            display.SpirazziBreathArmed = confirmed.SpirazziBreathArmed;
            display.SpirazziBreathHitMask = confirmed.SpirazziBreathHitMask;
            display.SpirazziBreathExtra = confirmed.SpirazziBreathExtra;
            display.SpirazziBreathEvades = confirmed.SpirazziBreathEvades;
            display.SpirazziBreaths = confirmed.SpirazziBreaths;
            display.SpirazziBreathNextExtra = confirmed.SpirazziBreathNextExtra;
            display.SpirazziBreathExtraLeft = confirmed.SpirazziBreathExtraLeft;
            display.HismarKoTx = confirmed.HismarKoTx;
            display.HismarKoTy = confirmed.HismarKoTy;
            display.HismarKoUx = confirmed.HismarKoUx;
            display.HismarKoUy = confirmed.HismarKoUy;
            display.HismarKoFromX = confirmed.HismarKoFromX;
            display.HismarKoFromY = confirmed.HismarKoFromY;
            display.SpirazziBreathX = confirmed.SpirazziBreathX;
            display.SpirazziBreathY = confirmed.SpirazziBreathY; // round 20 dragon gimmicks
            display.NabelMode = confirmed.NabelMode;
            display.NabelModeCount = confirmed.NabelModeCount;
            display.NabelModeStartTick = confirmed.NabelModeStartTick;
            display.NabelModeChangeUntil = confirmed.NabelModeChangeUntil;
            display.NabelModeStage = confirmed.NabelModeStage;
            display.NabelMainStartTick = confirmed.NabelMainStartTick;
            display.NabelMainStartHp = confirmed.NabelMainStartHp;
            display.NabelBodyClip = confirmed.NabelBodyClip;
            display.NabelBossZ = confirmed.NabelBossZ;
            display.NabelClearQ = (int[])confirmed.NabelClearQ.Clone();
            display.NabelClearBranchTick = confirmed.NabelClearBranchTick;
            display.NabelClearParrier = confirmed.NabelClearParrier;
            display.NabelBuildings = new System.Collections.Generic.List<float>(confirmed.NabelBuildings);
            display.NabelM2 = (int[])confirmed.NabelM2.Clone();
            display.NabelM0 = (int[])confirmed.NabelM0.Clone();
            display.NabelM0Pillar = (int[])confirmed.NabelM0Pillar.Clone();
            display.NabelM0Obj = new System.Collections.Generic.List<float>(confirmed.NabelM0Obj);
            display.NabelSpheres = new System.Collections.Generic.List<float>(confirmed.NabelSpheres);
            display.NabelSphereQ = (int[])confirmed.NabelSphereQ.Clone();
            display.NabelSphereNext = (int[])confirmed.NabelSphereNext.Clone();
            display.NabelM0Safe = (int[])confirmed.NabelM0Safe.Clone();
            display.NabelBan = (int[])confirmed.NabelBan.Clone();
            display.NabelBanF = (float[])confirmed.NabelBanF.Clone();
            display.NabelBanBoss = (int[])confirmed.NabelBanBoss.Clone();
            display.NabelBanBossF = (float[])confirmed.NabelBanBossF.Clone();
            display.NabelM2Obj = new System.Collections.Generic.List<float>(confirmed.NabelM2Obj);
            display.NabelM2Carry = (int[])confirmed.NabelM2Carry.Clone();
            display.NabelN3 = (int[])confirmed.NabelN3.Clone();
            display.NabelMid = (int[])confirmed.NabelMid.Clone();
            display.NabelHeat = (int[])confirmed.NabelHeat.Clone();
            display.NabelP1Wx = (int[])confirmed.NabelP1Wx.Clone(); /* 2026-11-21 Nabel phase-1 weather / level / snow area */
            display.NabelBossWeakUntilTick = confirmed.NabelBossWeakUntilTick;
            display.NabelCastStartTick = confirmed.NabelCastStartTick;
            display.NabelCastTicks = confirmed.NabelCastTicks;
            display.NabelCastColor = confirmed.NabelCastColor;
            display.NabelCastName = confirmed.NabelCastName;
            display.NabelBossFacing = confirmed.NabelBossFacing;
            display.NabelBodyClipTick = confirmed.NabelBodyClipTick;

            if (confirmed.Interfere != null && display.Interfere != null && display.Interfere.Length == confirmed.Interfere.Length)
            {
                System.Array.Copy(
                    confirmed.Interfere,
                    display.Interfere,
                    confirmed.Interfere.Length); // 2026-12-06 Nabel 꿈의 간섭 roster / away mask (in place)
            }

            if (confirmed.Training != null && display.Training != null && display.Training.Length == confirmed.Training.Length)
            {
                Array.Copy(confirmed.Training, display.Training, confirmed.Training.Length); // 2026-12-09 수련의 방: summoned monster, clock
            }

            if (confirmed.NabelShare != null && display.NabelShare != null && display.NabelShare.Length == confirmed.NabelShare.Length)
            {
                System.Array.Copy(
                    confirmed.NabelShare,
                    display.NabelShare,
                    confirmed.NabelShare.Length); // 2026-12-07 original-mode 꿈의 간섭: HP share + joined field (approach gate, short entry, glitch)
            }

            display.AnimaScreenOpenerTick = confirmed.AnimaScreenOpenerTick;
            display.AnimaScreenAngle = confirmed.AnimaScreenAngle;
            // v214 Anima phase 2 (RaidSimulation.Anima2Ai.cs): the artifactcube bit (Anima2Proc), the scheduler run and Groogy_Loop's start tick
            //  (NabelVulnerableRate is 100 % during Groogy's 600 ms, then 100 + bonus %) -- scalars only, no allocation
            display.Anima2Proc = confirmed.Anima2Proc;
            display.Anima2Run = confirmed.Anima2Run;
            display.Anima2GroggyLoopTick = confirmed.Anima2GroggyLoopTick;
            display.Anima2GroggyBonus = confirmed.Anima2GroggyBonus;
        }

        static void CopyBoss(BossState to, BossState from)
        {
            if (to == null || from == null)
            {
                return;
            }

            to.Position = from.Position;
            to.Hp = from.Hp;
            to.MaxHp = from.MaxHp;
            to.Stagger = from.Stagger;
            to.StaggerTime = from.StaggerTime;
            to.AttackTime = from.AttackTime;
            to.Phase = from.Phase;
            to.PatternName = from.PatternName;
            to.TransitionTime = from.TransitionTime;
            to.ActionSequence = from.ActionSequence;
            to.ActionElapsed = from.ActionElapsed;
            to.ActionDuration = from.ActionDuration;
            to.DragonPhaseFlags = from.DragonPhaseFlags; // 2026-12-09 restore round 4: dragon phase 2 (RaidSimulation.DragonPhase.cs)
            to.DragonInvincibleUntil = from.DragonInvincibleUntil;
            to.DragonProcTick = from.DragonProcTick;
        }
        // v137 skill VP (RaidVp): the local choices, packed; sent once when an encounter starts (an old server rejects it -> base skills)
        public long LocalVpPacked;
        // v170: --predict-patterns (off by default) -- the replay starts the boss pattern the confirmed state has selected (RaidPresentationTimeline)
        static readonly bool predictPatterns = Array.IndexOf(Environment.GetCommandLineArgs(), "--predict-patterns") >= 0;
        static readonly bool predictLowAttacks = Array.IndexOf(
            Environment.GetCommandLineArgs(),
            "--predict-low-attacks") >= 0; // v176, default off
        // 2026-12-01 nabel-stutter, both default off / unchanged (the user decides; Research/nabel-stutter-20261201):
        //  --predict-solo-mobs   one-player raid: mob room monsters drawn from the projection on the display tick (RaidPresentationTimeline.PredictSoloMobs)
        //  --idle-send-ms N      the unchanged-input send interval. Not given: 45 ms, and one packet a tick (12 ms) on a LOCAL server
        //                        (trusted clock, round trip under 3 ms: Play-Local, LAN). The server finalizes a tick once a later input of
        //                        every player is in (EncounterEngine.EarlyReady), so with the 45 ms rule a solo player's confirmed state
        //                        came 20 times a second in 3-tick jumps; one packet a tick gives 50 a second in single ticks and halves the
        //                        confirm delay (ConfirmLatencyLab --cadence: 27 -> 11 ms). Online play keeps 45 ms until the user decides.
        static readonly bool predictSoloMobs = Array.IndexOf(Environment.GetCommandLineArgs(), "--predict-solo-mobs") >= 0;
        static readonly double idleSendFixed = IdleSendSeconds();

        static double IdleSendSeconds()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "--idle-send-ms");
            int n;
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out n) && n >= 1 && n <= 200 ? n / 1000.0 : 0;
        }

        double idleSendSeconds => idleSendFixed > 0
            ? idleSendFixed
            : ClockTrusted && ClockRttUs > 0 && ClockRttUs < 3000
                ? .012
                : .045; // .012: every 60 Hz input step passes (they are 15-18 ms apart), a second step of the same frame does not
        public double IdleSendMs => idleSendSeconds * 1000;
        int patSelect = -1, patPredicted = -1, patConfirmed = -1, patAttack = -1, patArea = -1;
        bool patOffLogged;

        // measurement (trace Q lines + log): when the selection of a pattern reached this client, when its start was first shown from
        //  the prediction and from the confirmed state, and the tick its first attack area became active
        void TracePatterns(RaidSimulation projected)
        {
            long offset = Client.ClockState != null ? Client.ClockState.OffsetUs : 0;
            int trusted = Client.ClockTrusted ? 1 : 0;
            long nowUs = Client.NowUs;

            if (confirmed.PendingPattern >= 0 && confirmed.PendingPatternTick != patSelect)
            {
                patSelect = confirmed.PendingPatternTick;
                Trace(FormattableString.Invariant($"Q,select,{patSelect},{nowUs},{offset},{trusted},{confirmed.TickIndex},{projected.TickIndex},{confirmed.PendingPattern}"));
            }

            if (timeline.ShownPredictedPatternTick >= 0 && timeline.ShownPredictedPatternTick != patPredicted)
            {
                patPredicted = timeline.ShownPredictedPatternTick;
                Trace(FormattableString.Invariant($"Q,predicted,{patPredicted},{nowUs},{offset},{trusted},{confirmed.TickIndex},{projected.TickIndex},{timeline.ShownPredictedPattern},{timeline.ShownPredictedZones}"));
                UnityEngine.Debug.Log(FormattableString.Invariant($"[PATTERN_SHOWN] src=predicted patternTick={patPredicted} pattern={timeline.ShownPredictedPattern} displayTick={projected.TickIndex} confirmedTick={confirmed.TickIndex}"));
            }

            if (confirmed.ProgramPattern >= 0 && confirmed.ProgramStart != patConfirmed)
            {
                patConfirmed = confirmed.ProgramStart;
                Trace(FormattableString.Invariant($"Q,confirmed,{patConfirmed},{nowUs},{offset},{trusted},{confirmed.TickIndex},{projected.TickIndex},{confirmed.ProgramPattern}"));
                UnityEngine.Debug.Log(FormattableString.Invariant($"[PATTERN_SHOWN] src=confirmed patternTick={patConfirmed} pattern={confirmed.ProgramPattern} displayTick={projected.TickIndex} confirmedTick={confirmed.TickIndex} predictedFirst={(patPredicted == patConfirmed ? 1 : 0)}"));
            }

            int running = projected.ProgramPattern >= 0 ? projected.ProgramStart : -1;

            if (running >= 0 && running != patAttack)
            {
                foreach (var z in projected.Zones)
                {
                    if (z.FromPlayer || z.Age < z.Telegraph || z.Tag == "RoomBurn" || z.Tag == "RoomMeteorImpact" || z.Tag == "ChargeTrail")
                    {
                        continue;
                    }

                    int active = projected.TickIndex - (int)Math.Floor((z.Age - z.Telegraph) / RaidSimulation.FixedStep);

                    if (active < running)
                    {
                        continue;
                    }

                    patAttack = running;
                    Trace(FormattableString.Invariant($"Q,attack,{running},{nowUs},{offset},{trusted},{confirmed.TickIndex},{projected.TickIndex},{active}"));
                    break;
                }
            }

            // the first warning area of the running pattern: when it was first on screen, the tick it was created and the tick it becomes active
            if (running >= 0 && running != patArea)
            {
                foreach (var z in projected.Zones)
                {
                    if (z.FromPlayer || z.Tag == "RoomBurn" || z.Tag == "RoomMeteorImpact" || z.Tag == "ChargeTrail")
                    {
                        continue;
                    }

                    int created = projected.TickIndex - (int)Math.Round(z.Age / RaidSimulation.FixedStep);

                    if (created < running)
                    {
                        continue;
                    }

                    bool ahead = true;

                    foreach (var c in confirmed.Zones)
                    {
                        if (c.Id == z.Id)
                        {
                            ahead = false;
                            break;
                        }
                    }

                    patArea = running;
                    Trace(FormattableString.Invariant($"Q,area,{running},{nowUs},{offset},{trusted},{confirmed.TickIndex},{projected.TickIndex},{created},{(int)Math.Round(z.Telegraph / RaidSimulation.FixedStep)},{(ahead ? 1 : 0)}"));
                    break;
                }
            }

            if (timeline.PatternPredictionOff && !patOffLogged)
            {
                patOffLogged = true;
                UnityEngine.Debug.Log("[PATTERN_PRED_OFF] " + timeline.PatternPredictionOffReason);
            }
        }

        public string PatternPredictionStats => timeline == null
            ? ""
            : FormattableString.Invariant($"enabled={(timeline.PredictPatterns ? 1 : 0)} off={(timeline.PatternPredictionOff ? 1 : 0)} predictedStarts={timeline.PredictedPatternStarts} confirmedEqual={timeline.PatternsConfirmedEqual} mismatched={timeline.PatternsMismatched} notStarted={timeline.PatternsNotStarted} roomRounds={timeline.PredictedRoomRounds} low: enabled={(timeline.PredictLowAttacks ? 1 : 0)} starts={timeline.PredictedLowStarts} equal={timeline.LowConfirmedEqual} mismatched={timeline.LowMismatched} notStarted={timeline.LowNotStarted}");
        static readonly int testLosePress = TestLosePress();
        int testPresses;
        long testLost;
        double testLoseUntil;

        static int TestLosePress()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "--test-lose-press");
            int n;
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out n) && n > 0 ? n : 0;
        }

        public bool TestLosing => testLosePress > 0
            && clock.Elapsed.TotalSeconds < testLoseUntil;
        public int TimelineRetracted => timeline != null ? timeline.RetractedFeedback : 0;
        public string RetractReason => timeline != null ? timeline.LastRetractReason : "";

        public int RetractPredictedTick => timeline != null
            ? timeline.LastRetractPredictedTick
            : 0;
        public int RetractConfirmedTick => timeline != null ? timeline.LastRetractConfirmedTick : 0;
        public long RetractOwner => timeline != null ? timeline.LastRetractOwner : 0;
        public event Action<string> FeedbackRetracted; // v167: an effect shown for a prediction the server did not confirm
        public int FeedbackJournalSize => timeline != null ? timeline.FeedbackJournalSize : 0;

        public int FeedbackUnconfirmedSize => timeline != null
            ? timeline.FeedbackUnconfirmedSize
            : 0;
        int predictFrames, predictClamped, predictMaxTicks, predictMaxInputs;
        long predictTicks;
        double predictMs, predictMaxMs;
        float predictWindow;
        public int CorrectionFrame, Corrections;
        public float CorrectionDistance, ConfirmError;
        public string CorrectionReason = "";

        void SendVpLoadout()
        {
            lock (networkGate)
            {
                if (Client.Start == null)
                {
                    return;
                }

                var command = new PlayerCommand { PlayerId = LocalSlot, Skills = LocalVpPacked, VpLoadout = true };
                var packet = Client.Controls(command);
                long stamp = Client.ClockTrusted
                    ? packet.ClientTimeUs + Client.ClockState.OffsetUs
                    : lastFrameServerUs + Math.Max(0, Client.NowUs - lastFrameLocalUs);
                timeline.Track(packet.Key.Sequence, Math.Max(1, stamp / tickUs + 1), command);
                SentInputs++;
            }
        }

        // 2026-12-10: a VP choice changed inside the raid / training room goes to the server at once (it re-applies every loadout input)
        public void ResendVpLoadout(long packed)
        {
            LocalVpPacked = packed;
            SendVpLoadout();
        }

        // 2026-12-09 수련의 방: 소환 / 제거 / 쿨타임초기화 go as their own input (button bit 30 + RaidSimulation.TrainingOp value), like the VP loadout
        public void SendTrainingOp(long op)
        {
            lock (networkGate)
            {
                if (Client.Start == null || !RaidSimulation.TrainingOpValid(op))
                {
                    return;
                }

                var command = new PlayerCommand { PlayerId = LocalSlot, TrainingOp = op };
                var packet = Client.Controls(command);
                long stamp = Client.ClockTrusted
                    ? packet.ClientTimeUs + Client.ClockState.OffsetUs
                    : lastFrameServerUs + Math.Max(0, Client.NowUs - lastFrameLocalUs);
                timeline.Track(packet.Key.Sequence, Math.Max(1, stamp / tickUs + 1), command);
                SentInputs++;
            }
        }

        public void Input(PlayerCommand command)
        {
            if (!Connected)
            {
                return;
            }

            command.PlayerId = LocalSlot;
            pendingSkills |= command.Skills;
            pendingButtons |= RaidContentState.Buttons(command) & ~3 & ~512 & ~(3 << 10); // basic / run / v138 skill hold are levels
            if (command.CancelMusePerformance)
            {
                pendingMuseNotes.Clear();
            }
            else if (command.MuseNote >= 1 && command.MuseNote <= 3 && pendingMuseNotes.Count < MuseNoteInputQueue.MaxPending)
            {
                pendingMuseNotes.Enqueue(command.MuseNote);
            }

            bool repeat = pendingSkills == lastSentSkills && pendingButtons == lastSentButtons && command.SkillHold == lastSentHold;
            // 2026-12-01 nabel-stutter (input delay): a changed direction / basic attack (X) / run level used to wait for the 45 ms idle
            //  send like an unchanged one -- the local prediction only knows an input once it is sent (timeline.Track below), so
            //  starting, stopping, turning and the first basic attack showed 0-45 ms late (22 ms on average) while skills went out
            //  at once. A changed level is sent at once now; an unchanged one keeps the 45 ms rule. --move-send-throttle: old rule.
            int sentLevels = RaidContentState.Buttons(command) & (3 | 512);
            bool levelChange = !moveSendThrottle
                && (sentLevels != lastSentLevels || command.Move.x != lastSentMoveX || command.Move.y != lastSentMoveY);

            if (clock.Elapsed.TotalSeconds - lastSend < idleSendSeconds
                && pendingMuseNotes.Count == 0
                && !levelChange
                && (repeat || pendingSkills == 0 && pendingButtons == 0))
            {
                return;
            }

            if (levelChange && clock.Elapsed.TotalSeconds - lastSend < idleSendSeconds)
            {
                LevelChangeSends++;
            }

            lastSentLevels = sentLevels;
            lastSentMoveX = command.Move.x;
            lastSentMoveY = command.Move.y;
            lastSentSkills = pendingSkills;
            lastSentButtons = pendingButtons;
            lastSentHold = command.SkillHold;
            lastSend = clock.Elapsed.TotalSeconds;
            int note = pendingMuseNotes.Count > 0 ? pendingMuseNotes.Dequeue() : 0;
            var send = RaidContentState.CommandButtons(
                LocalSlot,
                command.Move,
                pendingSkills,
                pendingButtons | (RaidContentState.Buttons(command) & (3 | 512)) | (note << 10));

            // v167 test hook (--test-lose-press N, off by default): every N-th skill press is predicted but never sent, as if the
            //  packet were lost for good. Used to check that the effects shown for it are taken back.
            // every N-th skill press opens a 1.5 s window in which no skill press gets through
            if (testLosePress > 0 && send.Skills != 0 && clock.Elapsed.TotalSeconds >= testLoseUntil && ++testPresses % testLosePress == 0)
            {
                testLoseUntil = clock.Elapsed.TotalSeconds + 1.5;
            }

            if (testLosePress > 0 && send.Skills != 0 && clock.Elapsed.TotalSeconds < testLoseUntil)
            {
                pendingSkills = pendingButtons = 0;
                long guess = Client.ClockTrusted
                    ? Client.NowUs + Client.ClockState.OffsetUs
                    : lastFrameServerUs + Math.Max(0, Client.NowUs - lastFrameLocalUs);
                timeline.Track(-(++testLost), Math.Max(1, guess / tickUs + 1), send);
                UnityEngine.Debug.Log("[TEST_LOST_PRESS] n=" + testLost + " skills=" + send.Skills);
                return;
            }

            pendingSkills = pendingButtons = 0;
            lock (networkGate)
            {
                if (Client.Start != null)
                {
                    var packet = Client.Controls(send);
                    long stamp = Client.ClockTrusted
                        ? packet.ClientTimeUs + Client.ClockState.OffsetUs
                        : lastFrameServerUs + Math.Max(0, Client.NowUs - lastFrameLocalUs);
                    timeline.Track(packet.Key.Sequence, Math.Max(1, stamp / tickUs + 1), send);
                    SentInputs++;
                    Trace(FormattableString.Invariant($"S,{packet.Key.Sequence},{packet.ClientTimeUs},{Math.Max(1, stamp / tickUs + 1)},{(send.Skills != 0 ? 1 : 0)},{(Client.ClockState != null ? Client.ClockState.OffsetUs : 0)},{(Client.ClockTrusted ? 1 : 0)}"));
                }
            }
        }

        public void WriteAudit(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "presentation-audit.txt"), presentationAudit);
            File.WriteAllLines(Path.Combine(folder, "confirmed-audit.txt"), audit);
            File.WriteAllText(Path.Combine(folder, "network-result.json"), UnityEngine.JsonUtility.ToJson(new Result
            {
                slot = LocalSlot,
                frames = Frames,
                inputs = SentInputs,
                rejections = Rejections,
                events = LastEvent,
                skills = Skills.OrderBy(i => i).ToArray(),
                patterns = Patterns.OrderBy(i => i).ToArray(),
                timelineSamples = TimelineSamples,
                timelineMaxLeadTicks = TimelineMaxLeadTicks,
                timelineMeanLeadTicks = TimelineSamples > 0 ? (float)TimelineLeadSum / TimelineSamples : 0,
                clockMappedInputs = ClockMappedInputs,
                clockFallbackInputs = ClockFallbackInputs,
                clockRttUs = ClockRttUs,
                clockVersion = ClockVersion,
                players = confirmed?.Players.Count ?? 0,
                bossHp = confirmed?.Boss.Hp ?? 0,
                jump = MaximumJump,
                groundAvoids = GroundAvoids,
                meteorAvoids = MeteorAvoids,
                luaRequests = Client.PatternPlanner.Requests,
                luaConfirmed = Client.PatternPlanner.Confirmations,
                status = Status,
                endReason = EndReason
            }, true));
        }

        [Serializable]
        private sealed class Result
        {
            public float timelineMeanLeadTicks;
            public int timelineSamples, timelineMaxLeadTicks, clockMappedInputs, clockFallbackInputs;
            public long clockRttUs, clockVersion;
            public int slot, frames, inputs, rejections, players, groundAvoids, meteorAvoids, luaRequests, luaConfirmed;
            public long events;
            public int[] skills, patterns;
            public float bossHp, jump;
            public string status, endReason;
        }

        private void Send(IMessage message)
        {
            if (tcp == null)
            {
                return;
            }

            byte[] body = message.ToByteArray();

            if (body.Length > 65531)
            {
                throw new InvalidDataException("Outbound frame too large");
            }

            var packet = new byte[body.Length + 4];
            ushort id = (ushort)(MsgId)Enum.Parse(typeof(MsgId), message.Descriptor.Name.Replace("_", ""));
            Array.Copy(BitConverter.GetBytes((ushort)packet.Length), packet, 2);
            Array.Copy(BitConverter.GetBytes(id), 0, packet, 2, 2);
            Array.Copy(body, 0, packet, 4, body.Length);
            lock (networkGate)
            {
                if (!stopped)
                {
                    stream.Write(packet, 0, packet.Length);
                }
            }
        }

        private static IMessage Parse(MsgId id, byte[] b)
        {
            switch (id)
            {
                case MsgId.SChat:
                    return S_Chat.Parser.ParseFrom(b);
                case MsgId.SChatContext:
                    return S_ChatContext.Parser.ParseFrom(b);
                case MsgId.SEquipmentStats:
                    return S_EquipmentStats.Parser.ParseFrom(b);
                case MsgId.SRaidResume:
                    return S_RaidResume.Parser.ParseFrom(b);
                case MsgId.SLoadingProgress:
                    return S_LoadingProgress.Parser.ParseFrom(b); // 2026-12-06 party loading cards (RaidDemoApp.UiFlow.cs)
                case MsgId.SRaidInterfere:
                    return S_RaidInterfere.Parser.ParseFrom(b); // 2026-12-06 Nabel 꿈의 간섭 (RaidDemoApp.Interfere.cs)
                case MsgId.SRaidRewards:
                    return S_RaidRewards.Parser.ParseFrom(b);
                case MsgId.SRaidCinematic:
                    return S_RaidCinematic.Parser.ParseFrom(b);
                case MsgId.SChannelList:
                    return S_ChannelList.Parser.ParseFrom(b);
                case MsgId.SAppearance:
                    return S_Appearance.Parser.ParseFrom(b);
                case MsgId.SChannelMove:
                    return S_ChannelMove.Parser.ParseFrom(b);
                case MsgId.SConnected:
                    return S_Connected.Parser.ParseFrom(b);
                case MsgId.SLogin:
                    return S_Login.Parser.ParseFrom(b);
                case MsgId.SCreatePlayer:
                    return S_CreatePlayer.Parser.ParseFrom(b);
                case MsgId.SEnterGame:
                    return S_EnterGame.Parser.ParseFrom(b);
                case MsgId.SSpawn:
                    return S_Spawn.Parser.ParseFrom(b);
                case MsgId.SDespawn:
                    return S_Despawn.Parser.ParseFrom(b);
                case MsgId.SMove:
                    return S_Move.Parser.ParseFrom(b);
                case MsgId.SItemList:
                    return S_ItemList.Parser.ParseFrom(b);
                case MsgId.SAddItem:
                    return S_AddItem.Parser.ParseFrom(b);
                case MsgId.SFarmShop:
                    return S_FarmShop.Parser.ParseFrom(b);
                case MsgId.SAccountSettings:
                    return S_AccountSettings.Parser.ParseFrom(b);
                case MsgId.SStorage:
                    return S_Storage.Parser.ParseFrom(b);
                case MsgId.SMail:
                    return S_Mail.Parser.ParseFrom(b);
                case MsgId.SMailNotice:
                    return S_MailNotice.Parser.ParseFrom(b); // 2026-12-06 vault / mailbox
                case MsgId.SNpcShop:
                    return S_NpcShop.Parser.ParseFrom(b);
                case MsgId.SAuction:
                    return S_Auction.Parser.ParseFrom(b);
                case MsgId.STrade:
                    return S_Trade.Parser.ParseFrom(b);
                case MsgId.SGold:
                    return S_Gold.Parser.ParseFrom(b); // 2026-12-06 gold / shop / trade
                case MsgId.SClaimWeapon:
                    return S_ClaimWeapon.Parser.ParseFrom(b);
                case MsgId.SLiveCharacterLookup:
                    return S_LiveCharacterLookup.Parser.ParseFrom(b);
                case MsgId.SEquipItem:
                    return S_EquipItem.Parser.ParseFrom(b);
                case MsgId.SCreateRoom:
                    return S_CreateRoom.Parser.ParseFrom(b);
                case MsgId.SEnterParty:
                    return S_EnterParty.Parser.ParseFrom(b);
                case MsgId.SRaidClockChallenge:
                    return S_RaidClockChallenge.Parser.ParseFrom(b);
                case MsgId.SRaidClockState:
                    return S_RaidClockState.Parser.ParseFrom(b);
                case MsgId.SRaidHello:
                    return S_RaidHello.Parser.ParseFrom(b);
                case MsgId.SRaidStart:
                    return S_RaidStart.Parser.ParseFrom(b);
                case MsgId.SRaidInput:
                    return S_RaidInput.Parser.ParseFrom(b);
                case MsgId.SRaidFrame:
                    return S_RaidFrame.Parser.ParseFrom(b);
                case MsgId.SRaidProposalResult:
                    return S_RaidProposalResult.Parser.ParseFrom(b);
                case MsgId.SRaidEnded:
                    return S_RaidEnded.Parser.ParseFrom(b);
                case MsgId.SSceneMove:
                    return S_SceneMove.Parser.ParseFrom(b);
                default:
                    return null;
            }
        }

        public void Dispose()
        {
            if (!stopped && loggedIn)
            {
                UnityEngine.Debug.Log("[DAWN_CLOSED_BY_CLIENT] " + CloseStamp() + " started=" + started);
            }

            stopped = true;
            idleTimer?.Dispose();
            tcp?.Close();
            worker?.Join(500);
            stream?.Dispose();
            tcp = null;
        }
    }
}
