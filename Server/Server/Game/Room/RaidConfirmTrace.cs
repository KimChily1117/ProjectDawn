using System;
using System.Globalization;
using System.IO;

namespace Server.Game
{
    // v159 measurement only (user 2026-11-12: "입력 생성, 서버 수신, 1P 승인, 서버 실행, 확정, 화면 반영까지의 시각을 계측"):
    // with PROJECT_DAWN_CONFIRM_TRACE=<folder> the raid room appends what the engine already reports -- nothing is decided here.
    //   I,player,seq,skill(0/1),clientUs,receivedUs,result,effectiveTick,pumpUs,usedReceiveTime
    //   P,player,seq,receivedUs,result,pumpUs            (1P's answer to that input)
    //   B,startTick,definition,receivedUs,result,pumpUs  (boss / room proposal)
    //   F,finalTick,pumpUs,earlyTicks,currentTick,selectionOrdinal,serverPatterns   (a final frame went out)
    //   E,sequence,tick,kind,target,damage,hpAfter       (v161: a final content event; clients log the same line for what they received)
    internal static class RaidConfirmTrace
    {
        static readonly object Gate = new object();
        static readonly string Folder = Read();
        static StreamWriter _writer;
        static long _encounter;
        public static bool Enabled => Folder != null;

        static string Read()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_CONFIRM_TRACE");
                return string.IsNullOrWhiteSpace(v) ? null : v;
            }
            catch
            {
                return null;
            }
        }

        public static void Line(long encounter, FormattableString line)
        {
            if (Folder == null)
            {
                return;
            }

            lock (Gate)
            {
                try
                {
                    if (_writer == null || _encounter != encounter)
                    {
                        _writer?.Dispose();
                        Directory.CreateDirectory(Folder);
                        _encounter = encounter;
                        _writer = new StreamWriter(Path.Combine(Folder, "server-confirm-" + encounter + ".csv"), true) { AutoFlush = true };
                    }

                    _writer.WriteLine(line.ToString(CultureInfo.InvariantCulture));
                }
                catch (IOException) { }
            }
        }
    }
}
