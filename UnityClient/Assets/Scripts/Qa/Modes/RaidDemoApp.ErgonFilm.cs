using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // QA only, standalone offline client. The simulation runs at its normal 60 Hz.
        // Capture 2 real Unity paints per tick, even if encoding is slower than playback.
        bool ergonFilm, filmDodge;
        PlayerCommand filmMove;
        int filmNextMove;
        int filmBaitCount = 15, filmSide = 1;
        RaidSimulation.ProjectionBuffer filmProjection;

        // Isolated EX5 recording. Only movement inputs reach the live offline fight.
        PlayerCommand ErgonFilmCommand()
        {
            if (!filmDodge || !sim.ErgonPhase3 || !sim.ErgonP3ExOn)
                return new PlayerCommand { PlayerId = 0 };
            if (filmMove != null && sim.TickIndex < filmNextMove) return filmMove;
            filmNextMove = sim.TickIndex + 12;
            filmProjection ??= new RaidSimulation.ProjectionBuffer();
            float aimX = 775, aimY = 380;
            for (int i = 0; i < ErgonObjRules.Cap; ++i)
            {
                if (sim.ErgonObjKind(i) != ErgonP3Obj.Ex5Floor) continue;
                float half = sim.ErgonObjP(i, 4) / 2;
                if (sim.ErgonObjP(i, 0) == 0)
                    aimX = sim.ErgonObjX(i) + (sim.ErgonObjX(i) < 775 ? 1 : -1) * (half + 250);
                else
                    aimY = sim.ErgonObjY(i) + (sim.ErgonObjY(i) < 320 ? 1 : -1) * (half + 150);
            }

            // Bait the volley on one side, cross to the other side once it locks.
            bool wave = false, cross = false;
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (sim.ErgonObjKind(i) != ErgonP3Obj.Ex5Field || sim.ErgonObjField(i, ErgonObjRules.Cur) != 2) continue;
                wave = true;
                cross = sim.ErgonObjP(i, 0) >= filmBaitCount;
            }
            if (wave)
            {
                if (sim.ErgonAction == ErgonP3Rules.Ex5E63) aimX += filmSide * (cross ? 320 : -235);
                else aimY += filmSide * (cross ? 135 : -110);
            }
            float best = float.NegativeInfinity;
            var cmd = new PlayerCommand[1];
            var stop = new PlayerCommand { PlayerId = 0 };
            var lastMove = filmMove;
            for (int direction = 0; direction < 9; ++direction)
            {
                var move = new Vector2(direction % 3 - 1, direction / 3 - 1);
                var trial = new PlayerCommand { PlayerId = 0, Move = move, Run = move.x != 0 };
                var future = filmProjection.CopyOf(sim);
                cmd[0] = trial;
                float score = 0;
                for (int t = 0; t < 36 && future.ErgonP3ExOn; t++)
                {
                    if (t == 24) cmd[0] = stop;
                    future.Tick(RaidSimulation.FixedStep, cmd);
                    var pos = RaidSimulation.ErgonPx(future.Players[0].Position);
                    score += (future.Players[0].Hp * 100 + future.ErgonP3ExGauge * 50
                        - (wave ? .02f : .004f) * (Math.Abs(pos.x - aimX) + 2 * Math.Abs(pos.y - aimY)));
                }
                if (lastMove != null && lastMove.Move.x == move.x && lastMove.Move.y == move.y) score += 4;
                if (score > best) { best = score; filmMove = trial; }
            }
            return filmMove;
        }
        // Offline-only review. Seek twice so the warning and impact come from the
        // same first contact, even when a QA save has a different random sequence.
        static void AuditAdvance(RaidSimulation s)
        {
            foreach (var p in s.Players) p.Hp = p.MaxHp;
            int before = s.TickIndex;
            s.Tick(RaidSimulation.FixedStep, Array.Empty<PlayerCommand>());
            if (s.TickIndex != before + 1) throw new InvalidOperationException("Audit seek stopped");
        }

        static RaidSimulation AuditStart(RaidSimulation seed, int phase, string kind, int slot)
        {
            var s = seed.Clone();
            s.ErgonAiHold = kind == "normal" || phase == 3;
            if (phase == 1)
            {
                s.ErgonAiVar[ErgonRules.VProcOn] &= ~(ErgonRules.T3 | ErgonRules.T6 | ErgonRules.T7 | ErgonRules.T10);
                if (!s.ForceErgonAttack(slot)) throw new InvalidOperationException("Invalid phase 1 attack");
            }
            else if (phase == 2)
            {
                s.ForceErgonP2Cur(slot >= 17 ? 1 : 0);
                var q = s.ErgonP2Var;
                if (kind == "middle")
                {
                    q[slot < 20 ? ErgonP2Rules.PMoonMid : ErgonP2Rules.PSunMid] = slot;
                    q[ErgonP2Rules.PPhaseTimer] = s.TickIndex - 600;
                }
                else if (kind == "main")
                {
                    q[ErgonP2Rules.PProcOn] &= ~(ErgonP2Rules.B8 | ErgonP2Rules.B10);
                    s.ForceErgonP2Main(slot);
                }
                else if (kind == "giant") s.ForceErgonGiant(slot == 1);
                else s.ForceErgonP2Attack(slot);
            }
            else if (kind == "ex") s.ForceErgonP3Ex(slot + 13);
            else s.ForceErgonP3Slot(slot);
            return s;
        }

        IEnumerator CaptureErgonAudit(string dir, string schedule)
        {
            var wait = new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var seed = sim.Clone();
            seed.PracticeInvulnerable = false;
            seed.ErgonP2EnergyHold = true;
            AuditAdvance(seed);
            int phase = int.Parse(File.ReadAllLines(schedule)[0].Split(',')[0]);
            if (phase > 1)
            {
                seed.ForceErgonPhaseShift();
                for (int i = 0; i < 1800 && (seed.ErgonShifting || !seed.ErgonPhase2 || !seed.ErgonIdle || seed.ErgonFlowMs < 0); ++i)
                    AuditAdvance(seed);
                if (phase == 3) seed.ForceErgonP3Battle();
            }
            if (seed.ErgonPhaseNow != phase) throw new InvalidOperationException("Phase mismatch");
            tickInterpolation = false;
            Time.captureFramerate = 120;
            int captured = 0;
            using (var csv = new StreamWriter(Path.Combine(dir, "shots.csv")))
            {
                csv.WriteLine("pattern,shot,tick,action,contact,tag,frame");
                foreach (string line in File.ReadLines(schedule))
                {
                    string[] fields = line.Split(',');
                    if (int.Parse(fields[0]) != phase) throw new InvalidOperationException("Mixed schedule");
                    int slot = int.Parse(fields[2]), limit = Mathf.Clamp(int.Parse(fields[3]), 1, 7200);
                    string key = fields[0] + "-" + fields[1] + "-" + fields[2];
                    var start = AuditStart(seed, phase, fields[1], slot);
                    var probe = start.Clone();
                    int first = -1, high = 0, peak = -1;
                    string tag = "";
                    for (int i = 1; i <= limit; i++)
                    {
                        AuditAdvance(probe);
                        int active = 0;
                        for (int j = 0; j < ErgonObjRules.Cap; j++)
                            if (probe.ErgonObjKind(j) != 0) active++;
                        if (active > peak) { peak = active; high = i; }
                        if (first >= 0) continue;
                        foreach (var zone in probe.Zones)
                            if (zone.Age <= RaidSimulation.FixedStep * 1.1f && zone.Tag != null && zone.Tag.StartsWith("ergon", StringComparison.OrdinalIgnoreCase))
                            { first = i; tag = zone.Tag; break; }
                    }
                    int target = first < 0 ? limit / 2 : first;
                    int[] samples = { Math.Max(0, target - 15), target, high };
                    // Optional columns after the original phase, kind, slot and length
                    // select exact VFX checkpoints, including effects with no contact event.
                    if (fields.Length > 4)
                    {
                        samples = new int[fields.Length - 4];
                        for (int n = 0; n < samples.Length; ++n)
                            if (!int.TryParse(fields[4+n], out samples[n]) || samples[n] < 0 || samples[n] > limit)
                                throw new InvalidDataException("Invalid capture tick in " + key);
                    }
                    for (int j = 0; j < samples.Length; j++)
                    {
                        var frame = start.Clone();
                        for (int i = 0; i < samples[j]; i++) AuditAdvance(frame);
                        sim = frame;
                        // Suppress the next fixed step during the three paint passes.
                        for (int paint = 0; paint < 3; paint++)
                        {
                            accumulator = -1f / 120f;
                            yield return wait;
                        }
                        if (sim.TickIndex != start.TickIndex + samples[j]) throw new InvalidOperationException("Shifted review frame");
                        tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                        File.WriteAllBytes(Path.Combine(dir, key + "-" + j + ".jpg"), tex.EncodeToJPG(91));
                        csv.WriteLine($"{key},{j},{samples[j]},{sim.ErgonAction},{first},{tag},{Time.frameCount}");
                        csv.Flush();
                        captured++;
                    }
                }
            }
            Destroy(tex);
            Debug.Log($"[ERGON_AUDIT] phase={phase} captured={captured}");
            Application.Quit();
        }

        bool BeginErgonFilm(string[] args)
        {
            int i = Array.IndexOf(args, "--qa-ergon-film");
            if (i < 0) return false;
            if (i + 3 >= args.Length || !int.TryParse(args[i+2], out int tick) ||
                !int.TryParse(args[i+3], out int frames) || tick < 1 || tick > 36000 ||
                frames < 1 || frames > 2400 || Directory.Exists(args[i+1]))
                throw new ArgumentException("--qa-ergon-film <new folder> <start tick> <frames>");
            string dir = args[i+1];
            Directory.CreateDirectory(dir);
            ergonFilm = true;
            Begin(NetworkRole.Offline);
            if (!inGame || !sim.IsErgon) throw new InvalidOperationException("Ergon film entry");
            string clear = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_REPLAY");
            if (!string.IsNullOrEmpty(clear))
            {
                StartCoroutine(ReplayErgonClear(dir, clear));
                return true;
            }
            string schedule = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_AUDIT");
            if (!string.IsNullOrEmpty(schedule))
            {
                StartCoroutine(CaptureErgonAudit(dir, schedule));
                return true;
            }
            filmDodge = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_EX") == "5"
                && Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_DODGE") == "1";
            if (filmDodge && int.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_BAIT"), out int bait)
                && bait != 0 && bait >= -20 && bait <= 20)
            {
                filmBaitCount = Math.Abs(bait);
                filmSide = Math.Sign(bait);
            }
            sim.PracticeInvulnerable = !filmDodge;
            if (filmDodge && tick < 646) throw new ArgumentException("EX5 film starts at tick 646 or later");
            bool holdForSeek = false;
            var input = new[] { new PlayerCommand { PlayerId = 0 } };
            while (sim.TickIndex < tick - 45 && sim.Mode == EncounterMode.Fighting)
            {
                // The hole removes a fraction of maximum HP even in practice mode.
                // Refill only during the requested offline seek, never on recorded ticks.
                if (holdForSeek) sim.Players[0].Hp = sim.Players[0].MaxHp;
                int before = sim.TickIndex;
                if (filmDodge) input[0] = ErgonFilmCommand();
                sim.Tick(RaidSimulation.FixedStep, input);
                if (before == sim.TickIndex) break;
                // Opt-in offline capture at the same tick for blocker regressions.
                if (sim.TickIndex == 600 && int.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_LASER"), out int laser)
                    && (laser == 5 || laser == 7))
                {
                    sim.ForceErgonP3Battle();
                    sim.ErgonAiHold = true;
                    sim.Players[0].Position = RaidSimulation.ErgonAt(780, 400);
                    sim.ForceErgonP3Slot(laser);
                    continue;
                }
                if (sim.TickIndex == 600 && sim.ErgonPhase2)
                {
                    // Offline capture only. EX index 0..6 maps to combat slots 13..19.
                    if (int.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_EX"), out int pattern)
                        && pattern >= 0 && pattern <= 6)
                    {
                        sim.ForceErgonP3Battle();
                        // Match the EX6 trace test during optional long seeks. Otherwise
                        // the stationary QA character dies to the stack sphere before E17.
                        holdForSeek = pattern == 6 && !sim.ErgonAiHold &&
                            Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_EX_HOLD") == "1";
                        if (holdForSeek) sim.ErgonAiHold = true;
                        sim.ForceErgonP3Ex(13 + pattern);
                        continue;
                    }
                    if (Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_MARK") == "1")
                    {
                        sim.ForceErgonP2Cur(0);
                        sim.ForceErgonP2Main(1);
                        continue;
                    }
                    string sky = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_GIANT");
                    if (sky == "moon" || sky == "sun") sim.ForceErgonGiant(sky == "sun");
                }
                if (sim.TickIndex == 1500 && sim.ErgonPhase2 &&
                    Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_FORK") == "1")
                {
                    sim.ErgonAiHold = true;
                    sim.ForceErgonP2Attack(11);
                }
            }
            if (holdForSeek) sim.ErgonAiHold = false;
            Time.captureFramerate = 120;
            StartCoroutine(CaptureErgonFilm(dir, tick, frames));
            return true;
        }

        IEnumerator CaptureErgonFilm(string dir, int tick, int frames)
        {
            var wait = new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            int n = 0, limit = frames * (filmDodge ? 4 : 1) + 360;
            int recordedTick = -1;
            using (var csv = new StreamWriter(Path.Combine(dir, "ticks.csv")))
            {
                csv.WriteLine("frame,tick,phase,act,bossX,bossY" + (filmDodge ? ",hp,ex,grade,judge,x,y,moveX,moveY,invulnerable,slow,active,locked" : ""));
                while (n < frames && limit-- > 0)
                {
                    yield return wait;
                    if (sim.TickIndex < tick) continue;
                    string extra = "";
                    if (filmDodge)
                    {
                        if (sim.TickIndex == recordedTick || (sim.TickIndex - tick) % 2 != 0) continue;
                        recordedTick = sim.TickIndex;
                        var player = sim.Players[0];
                        var pos = RaidSimulation.ErgonPx(player.Position);
                        var move = filmMove == null || !sim.ErgonP3ExOn ? Vector2.zero : new Vector2(filmMove.Move.x, filmMove.Move.y);
                        int slow = 0, active = 0, locked = 0;
                        for (int row = 0; row < ErgonObjRules.Cap; ++row)
                        {
                            int k = sim.ErgonObjKind(row);
                            if (k == ErgonP3Obj.Ex5Meteor && sim.ErgonObjField(row, ErgonObjRules.Cur) == 1) slow++;
                            if (k == ErgonP3Obj.TbLine && sim.ErgonObjField(row, ErgonObjRules.Cur) == 1) active++;
                            if (k == ErgonP3Obj.Ex5TimeBullet && sim.ErgonObjField(row, ErgonObjRules.Aux) == 0) locked++;
                        }
                        extra = FormattableString.Invariant($",{player.Hp},{sim.ErgonP3ExGauge},{sim.ErgonP3ExGrade},{sim.ErgonP2Var[ErgonP3Rules.PJudgeLast]},{pos.x:F1},{pos.y:F1},{move.x},{move.y},{sim.PracticeInvulnerable},{slow},{active},{locked}");
                    }
                    var b = RaidSimulation.ErgonPx(sim.Boss.Position);
                    csv.WriteLine(FormattableString.Invariant($"{n},{sim.TickIndex},{sim.ErgonPhaseNow},{sim.ErgonAction},{b.x},{b.y}") + extra);
                    tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                    File.WriteAllBytes(Path.Combine(dir, $"{n:D5}.jpg"), tex.EncodeToJPG(95));
                    n++;
                }
            }
            Destroy(tex);
            Debug.Log($"[ERGON_FILM] frames={n} tick={sim.TickIndex} phase={sim.ErgonPhaseNow}");
            Application.Quit(n == frames ? 0 : 1);
        }
    }
}
