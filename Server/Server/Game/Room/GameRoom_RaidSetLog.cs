using System;
using System.Collections.Generic;
using DnfRaidDemo;

namespace Server.Game.Room
{
    // 2026-11-20 set options (Research/SET-OPTIONS-20261120.md): QA switches and one server log line per set-option event of the
    //  authoritative (final) simulation.
    //  PROJECT_DAWN_QA_SETS=<sets, comma separated>: each slot takes the first unused set its job can wear (else its equipped one), e.g. 11469,85000,16208,11599
    //  PROJECT_DAWN_QA_SET_PROC=1   every proc roll succeeds (cool times unchanged). Both QA only, default OFF, read once.
    public static class SetQa
    {
        static int[] _sets;
        static bool _read;
        static readonly object Gate = new object(); // fights start on several threads
        public static readonly bool ProcAlways = Read("PROJECT_DAWN_QA_SET_PROC") == "1";

        static string Read(string k)
        {
            try
            {
                return Environment.GetEnvironmentVariable(k);
            }
            catch
            {
                return null;
            }
        }

        // each roster slot takes the first unused listed set its job can wear (roster order is the join order, not the account number)
        public static int[] Assign(DnfRaidDemo.CharacterJob[] jobs)
        {
            var list = Sets(4);

            if (list == null)
            {
                return null;
            }

            var used = new bool[list.Length];
            var r = new int[jobs.Length];

            for (int i = 0; i < jobs.Length; i++)
            {
                for (int k = 0; k < list.Length; k++)
                {
                    if (!used[k] && list[k] != 0 && DnfRaidDemo.RaidPcLoadout.SetAllowed(jobs[i], list[k]))
                    {
                        used[k] = true;
                        r[i] = list[k];
                        break;
                    }
                }
            }

            return r;
        }

        public static int[] Sets(int n)
        {
            lock (Gate) if (!_read)
            {
                _read = true;
                var v = Read("PROJECT_DAWN_QA_SETS");

                if (!string.IsNullOrWhiteSpace(v))
                {
                    var parts = v.Split(',');
                    _sets = new int[4];

                    for (int i = 0; i < parts.Length && i < 4; i++)
                    {
                        int.TryParse(parts[i].Trim(), out _sets[i]);
                    }
                }
            }

            if (_sets == null)
            {
                return null;
            }

            var r = new int[n];

            for (int i = 0; i < n && i < _sets.Length; i++)
            {
                r[i] = _sets[i];
            }

            return r;
        }
    }

    public sealed class SetEffectLog
    {
        readonly HashSet<string> _seen = new HashSet<string>();
        int _lastTick = -1;
        int[] _gauge = new int[4];

        static bool SetSource(int sourceAction, out int po)
        {
            po = -1 - sourceAction;

            if (sourceAction == -2)
            {
                return true;
            }

            foreach (var h in RaidSetEffects.Spells)
            {
                if (h.Po == po)
                {
                    return true;
                }
            }

            return false;
        }

        public void Log(RaidSimulation s)
        {
            if (s == null)
            {
                return;
            }

            if (s.TickIndex < _lastTick)
            {
                _seen.Clear();
                _gauge = new int[4];
            }

            _lastTick = s.TickIndex;

            foreach (var e in s.Events)
            {
                if (e.Kind == null)
                {
                    continue;
                }

                // 2026-11-20 FrameCapacityExceeded fix: the simulation no longer emits a duplicate "SetDamage" event per set hit (it doubled
                //  the snapshot's event window); a set hit is the boss "Damage" / mob "NabelMobHit" contact whose SourceAction is a set zone's
                //  (-1 - po for a 자연의 수호자 spell, -2 for the 구원의 이기 release). Same log line as before.
                bool setHit = (e.Kind == "Damage" && e.TargetId < 0 || e.Kind == "NabelMobHit")
                    && e.SourceId >= 0
                    && SetSource(e.SourceAction, out _);

                if (!setHit && !e.Kind.StartsWith("Set", StringComparison.Ordinal))
                {
                    continue;
                }

                string kind = setHit ? "SetDamage" : e.Kind;
                int slot = setHit ? (e.SourceAction == -2 ? 1 : 0) : e.Skill;
                int tick = s.TickIndex - (int)Math.Round(e.Age / RaidSimulation.FixedStep);
                string key = kind + "/" + tick + "/" + e.TargetId + "/" + e.SourceId + "/" + slot + "/" + e.Value + "/" + e.FeedbackKey;

                if (!_seen.Add(key))
                {
                    continue;
                }

                if (_seen.Count > 4096)
                {
                    _seen.Clear();
                }

                Console.WriteLine("[SET_EVENT] tick=" + tick + " kind=" + kind + " value=" + e.Value + " target=" + (setHit
                    ? -1
                    : e.TargetId) + " source=" + e.SourceId
                                    + " slot=" + slot + " x=" + e.Position.x.ToString("0.00") + " y=" + e.Position.y.ToString("0.00"));
            }

            for (int i = 0; i < s.Players.Count && i < 4; i++)
            {
                var p = s.Players[i];
                int step = p.IkiGauge / 20;

                if (RaidSetEffects.IkiActive(p) && step != _gauge[i])
                {
                    _gauge[i] = step;
                    Console.WriteLine("[SET_IKI_GAUGE] tick=" + s.TickIndex + " slot=" + i + " gauge=" + p.IkiGauge + " open=" + (p.IkiOpenUntil > 0) + " opens=" + p.IkiOpenCount);
                }
            }
        }
    }

    public partial class GameRoom
    {
        readonly SetEffectLog _setLog = new SetEffectLog();
    }
}
