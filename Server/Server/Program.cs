using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.Data;
using Server.DB;
using Server.Game.Room;
using Server.Monitoring;
using Server.Udp;
using ServerCore;


namespace Server
{
    // 원래 서버(E:\task\Server)의 진입점. 통합할 때 같이 복사해 온 것으로, 지금은 어떤 실행 스크립트도 이 Main 을 쓰지 않는다.
    // 실제로 띄우는 진입점은 FlowHost/Program.cs (로컬 Play-Local, AWS 배포 모두). FlowHost 는 이 프로젝트를 라이브러리로 참조한다.
    // 원본과 달라진 곳: 방 갱신 타이머 100 ms -> 20 ms, 시작 시 레이드 보상 대기열(RaidRewardOutbox) 처리 추가.
    //
    // FlowHost 와 다른 점
    //  - 0.0.0.0:8080 (외부 인터페이스 포함) TCP + 8081 UDP 를 연다. FlowHost 는 127.0.0.1:28182 TCP 만.
    //  - 방 갱신은 System.Timers 타이머(스레드 풀) 20 ms, 접속 수락은 ServerCore.Listener 가 따로 한다.
    //    FlowHost 는 접속 수락 / 방 갱신 / DB 반영을 한 스레드에서 5 ms 마다 순서대로 한다.
    //  - 마을 채널 1개 (FlowHost 는 2개), 우편 만료 작업 없음.
    //  - --initialize-database 는 설정 파일의 DB 에 바로 적용된다 (FlowHost 는 연결 문자열을 환경변수로 명시해야 함).
    class Program
    {
        static Listener _listener = new Listener();
        static UdpListener _udpListener = new UdpListener();
        static UdpGamePacketHandler _udpPacketHandler = new UdpGamePacketHandler();
        static MonitoringApiHost _monitoringApiHost;


        static List<System.Timers.Timer> _timers = new List<System.Timers.Timer>();

        static void TickRooms(int tick = 20)
        {
            var timer = new System.Timers.Timer();
            timer.Interval = tick;
            timer.Elapsed += ((s, e) =>
            {
                RoomManager.Instance.UpdateRooms();
            });
            timer.AutoReset = true;
            timer.Enabled = true;

            _timers.Add(timer);
        }

        static int Main(string[] args)
        {
            try
            {
                ConfigManager.LoadConfig();
                DataManager.LoadData();
                DatabaseStartup.Verify(args.Contains("--initialize-database"));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[STARTUP][ERROR] Server could not start. {ex.GetType().Name}: {ex.Message}");
                Console.Error.WriteLine("Check dataPath, DB connection and schema before accepting clients. Use --initialize-database only for a new demo database.");
                return 1;
            }

            if (args.Contains("--check-database"))
            {
                return 0;
            }

            RaidRewardOutbox.Start();
            RaidRewardOutbox.Flush();
            RoomManager.Instance.Add(RoomType.Town);


            // DNS (Domain Name System)
            string host = Dns.GetHostName();
            // TCP
            IPEndPoint endPoint = new IPEndPoint(IPAddress.Any, 8080);

            Console.WriteLine($"TCP Listening : {endPoint}");
            _listener.Init(endPoint, () =>
            {
                return SessionManager.Instance.Generate();
            });

            // UDP
            _udpPacketHandler.SetSender(_udpListener.SendTo);
            _udpListener.UdpDatagramHandler = _udpPacketHandler.HandleDatagram;
            _udpListener.Init(new IPEndPoint(IPAddress.Any, 8081));

            Console.WriteLine($"UDP Listening : 0.0.0.0:8081");

            try
            {
                _monitoringApiHost = new MonitoringApiHost(RoomManager.Instance, new MonitoringApiOptions());
                _monitoringApiHost.Start();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MONITOR_API][ERROR] Failed to start monitoring API. {ex}");
            }

            Console.CancelKeyPress += (sender, e) =>
            {
                _udpListener.Close();
                _monitoringApiHost?.Stop();
            };

            Console.WriteLine("Listening...");

            TickRooms(); // Integration rooms pump at 20ms; GameRoom prevents overlapping timer callbacks.

            //JobTimer.Instance.Push(FlushRoom);

            while (true)
            {
                Thread.Sleep(100);

                DbTransaction.Instance.Flush();
            }
        }
    }
}


