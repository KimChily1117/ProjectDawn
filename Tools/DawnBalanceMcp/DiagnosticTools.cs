using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using DnfRaidDemo;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using ProjectDawn.Combat;

// 2026-12-19 확장: 숫자 하나(DPS)만 보던 도구에 "왜 그런지"를 파고드는 도구를 더한다.
//  dps_timeline  - 구간별 딜·쉬는 시간·"눌렀는데 안 나간" 횟수
//  trace_player  - 지정 구간의 틱 단위 행동 기록(누른 스킬, 실제 시전, 동작 진행, MP)
//  run_tests     - 저장소의 테스트 프로젝트를 실행해 PASS/FAIL 요약
public static partial class BalanceTools
{
    static bool Busy(PlayerState p) => p.ActionDuration > 0 && p.ActionElapsed < p.ActionDuration;

    static string Pressed(PlayerCommand c, CharacterJob job)
    {
        if (c.Skills != 0)
        {
            var d = SkillBook.SkillsForJob(job).FirstOrDefault(x => x != null && PlayerCommand.Bit(x.Id) == c.Skills);
            return d?.Name ?? "?";
        }

        return c.Basic ? "기본 공격" : "";
    }

    // what_if용 구간 요약: [시작초, DPS, 쉰 비율%]
    static Action<TickInfo>? Series(List<object>? sink, int window)
    {
        if (sink == null) return null;
        window = Math.Clamp(window, 5, 60);
        double dmg = 0; int idle = 0, n = 0;
        return ti =>
        {
            dmg += ti.damage; n++;
            if (!Busy(ti.sim.Players[0])) idle++;
            if (n == window * 60)
            {
                sink.Add(new { from = (ti.tick + 1 - n) / 60, dps = Math.Round(dmg / window), idlePercent = Math.Round(idle * 100.0 / n, 1) });
                dmg = 0; idle = 0; n = 0;
            }
        };
    }

    // 스킬이 눌렸는데 나가지 않은 틱에서, 시뮬레이션 상태로 확인할 수 있는 조건만 나열한다. 비어 있으면 "보이는 조건으로는 설명 안 됨".
    static string[] BlockedBy(PlayerState p, PlayerCommand c, CharacterJob job)
    {
        var d = SkillBook.SkillsForJob(job).FirstOrDefault(x => x != null && c.Skills != 0 && PlayerCommand.Bit(x.Id) == c.Skills);
        if (d == null) return Array.Empty<string>();
        var r = new List<string>();
        if (!SkillBook.CanUse(job, d.Id)) r.Add("직업이 쓸 수 없는 스킬");
        if (p.Cooldowns[(int)d.Id] > 0) r.Add($"쿨타임 {p.Cooldowns[(int)d.Id]:F2}초 남음");
        if (p.Mp < d.Mp) r.Add($"MP 부족 {p.Mp:F0}/{d.Mp:F0}");
        if (p.JumpHeight > 0) r.Add($"공중 (높이 {p.JumpHeight:F1})");
        if (p.StunTime > 0) r.Add($"경직 {p.StunTime:F2}초");
        if (p.AttackTime > 0) r.Add($"공격 후딜 {p.AttackTime:F2}초");
        if (p.Hp <= 0) r.Add("쓰러짐");
        return r.ToArray();
    }

    [McpServerTool(Name = "dps_timeline"), Description("구간별 DPS 타임라인. 각 구간의 피해, 시전 수, 동작 없이 쉰 비율, '스킬을 눌렀는데 시전되지 않은' 틱 수와 그 스킬을 돌려준다. DPS가 특정 시점부터 떨어지는 원인을 찾을 때 쓴다.")]
    public static string DpsTimeline(
        [Description("직업 이름")] string job,
        [Description("보스 형태 번호 (기본 4 = Nabel p1)")] int form = 4,
        [Description("측정 시간(초), 10~300")] int seconds = 180,
        [Description("구간 길이(초), 5~60")] int window = 15,
        [Description("측정 봇 규칙: longest_cd(기본, 기존 측정과 같음) 또는 skip_blocked(동작이 없는데 0.5초 눌러도 안 나가는 스킬은 3초 건너뜀), no_equip_key(장비 스킬 키를 누르지 않음). +로 이어 쓸 수 있음")] string rotation = "longest_cd")
    {
        var j = ParseJob(job);
        window = Math.Clamp(window, 5, 60);
        lock (Gate)
        {
            return WithRotation(rotation, () =>
            {
            var rows = new List<Dictionary<string, object>>();
            double dmg = 0; int castN = 0, idle = 0, stuck = 0, ticks = 0;
            var stuckBy = new Dictionary<string, int>();
            var lastCasts = new List<string>();
            void Flush(int endTick)
            {
                double sec = ticks / 60.0;
                rows.Add(new()
                {
                    ["from"] = Math.Round((endTick - ticks) / 60.0, 1), ["to"] = Math.Round(endTick / 60.0, 1),
                    ["dps"] = Math.Round(dmg / Math.Max(sec, 1e-6)), ["casts"] = castN,
                    ["idlePercent"] = Math.Round(idle * 100.0 / Math.Max(ticks, 1), 1),
                    ["pressedNotCastTicks"] = stuck,
                    ["stuckOn"] = stuckBy.OrderByDescending(x => x.Value).Take(2).Select(x => $"{x.Key} x{x.Value}").ToArray(),
                    ["lastCasts"] = lastCasts.TakeLast(3).ToArray()
                });
                dmg = 0; castN = 0; idle = 0; stuck = 0; ticks = 0; stuckBy.Clear(); lastCasts.Clear();
            }

            var r = Measure(j, form, seconds, ti =>
            {
                var p = ti.sim.Players[0];
                dmg += ti.damage; ticks++;
                castN += ti.cast.Count; lastCasts.AddRange(ti.cast);
                if (!Busy(p)) idle++;
                if (ti.command.Skills != 0 && ti.cast.Count == 0 && !Busy(p))
                {
                    stuck++;
                    var k = Pressed(ti.command, j);
                    stuckBy[k] = stuckBy.GetValueOrDefault(k) + 1;
                }

                if ((ti.tick + 1) % (window * 60) == 0) Flush(ti.tick + 1);
            });
            if (ticks > 0) Flush(r.seconds * 60);
            return JsonSerializer.Serialize(new { job = r.job, form = r.form, r.seconds, r.dps, window, timeline = rows,
                note = "idlePercent = 동작이 없던 틱 비율, pressedNotCastTicks = 스킬 입력이 있었지만 그 틱에 시전되지 않고 동작도 없던 틱 수", r.rotation, r.skippedBlocked, r.diedAt, r.cannotActSeconds, r.warning }, Json);
            });
        }
    }

    [McpServerTool(Name = "trace_player"), Description("지정한 시간 구간의 틱 단위 행동 기록. 누른 입력, 실제 시전된 스킬, 진행 중인 동작과 진행도, MP, 위치, 보스와의 거리, 그 틱의 피해. 눌렀는데 시전되지 않은 줄에는 blockedBy(쿨·MP·공중·경직·후딜 중 해당하는 조건)를 붙인다. 같은 상태가 이어지는 틱은 한 줄로 묶는다(최대 120줄).")]
    public static string TracePlayer(
        [Description("직업 이름")] string job,
        [Description("시작 시각(초)")] double from,
        [Description("끝 시각(초), 시작 후 최대 30초")] double to,
        [Description("보스 형태 번호 (기본 4)")] int form = 4,
        [Description("측정 봇 규칙: longest_cd(기본, 기존 측정과 같음) 또는 skip_blocked(동작이 없는데 0.5초 눌러도 안 나가는 스킬은 3초 건너뜀), no_equip_key(장비 스킬 키를 누르지 않음). +로 이어 쓸 수 있음")] string rotation = "longest_cd")
    {
        var j = ParseJob(job);
        if (to <= from) throw new McpException("to는 from보다 커야 합니다.");
        to = Math.Min(to, from + 30);
        int a = (int)(from * 60), b = (int)(to * 60);
        lock (Gate)
        {
            var lines = new List<Dictionary<string, object>>();
            string? lastKey = null; Dictionary<string, object>? cur = null;
            WithRotation(rotation, () => Measure(j, form, (int)Math.Ceiling(to) + 1, ti =>
            {
                if (ti.tick < a || ti.tick >= b || lines.Count >= 120) return;
                var p = ti.sim.Players[0];
                bool busy = Busy(p);
                string active = busy ? SkillBook.Get(p.ActiveSkill, j).Name : "";
                string pressed = Pressed(ti.command, j);
                string cast = string.Join("+", ti.cast);
                string key = $"{pressed}|{active}|{cast}|{ti.damage > 0}";
                if (key == lastKey && cast == "" && cur != null)
                {
                    cur["toSec"] = Math.Round((ti.tick + 1) / 60.0, 3);
                    cur["ticks"] = (int)cur["ticks"] + 1;
                    cur["damage"] = Math.Round((double)cur["damage"] + ti.damage);
                    cur["mp"] = Math.Round(p.Mp);
                    return;
                }

                lastKey = key;
                cur = new()
                {
                    ["sec"] = Math.Round(ti.tick / 60.0, 3), ["toSec"] = Math.Round((ti.tick + 1) / 60.0, 3), ["ticks"] = 1,
                    ["pressed"] = pressed, ["cast"] = cast, ["action"] = active,
                    ["actionProgress"] = busy ? $"{p.ActionElapsed:F2}/{p.ActionDuration:F2}s" : "",
                    ["mp"] = Math.Round(p.Mp), ["damage"] = Math.Round(ti.damage),
                    ["pos"] = $"{p.Position.x:F2},{p.Position.y:F2}", ["bossDistance"] = Math.Round(Math.Abs(ti.sim.Boss.Position.x - p.Position.x), 2)
                };
                if (ti.command.Skills != 0 && cast == "" && !busy)
                {
                    var why = BlockedBy(p, ti.command, j);
                    cur["blockedBy"] = why.Length > 0 ? why : new[] { "보이는 조건(쿨·MP·공중·경직·후딜)으로는 설명 안 됨" };
                }
                lines.Add(cur);
            }));
            return JsonSerializer.Serialize(new { job = j.ToString(), form = Forms[form].name, from, to, rotation = RotationName(rotation), rows = lines,
                note = lines.Count >= 120 ? "120줄에서 잘렸습니다. 구간을 좁혀 다시 부르세요." : "" }, Json);
        }
    }

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(Directory.Exists(Path.Combine(dir.FullName, "Tests")) && Directory.Exists(Path.Combine(dir.FullName, "Packages"))))
            dir = dir.Parent;
        return dir?.FullName ?? throw new McpException("저장소 루트를 찾지 못했습니다.");
    }

    [McpServerTool(Name = "run_tests"), Description("저장소 Tests 폴더의 테스트 프로젝트 하나를 Release로 실행하고 PASS/FAIL 개수와 마지막 출력, 실패 줄을 돌려준다. 이름 없이 부르면 실행 가능한 프로젝트 목록을 돌려준다. 오래 걸릴 수 있다(최대 5분).")]
    public static async Task<string> RunTests(
        [Description("테스트 프로젝트 폴더 이름 (예: CombatTests, BalanceTests). 비우면 목록")] string project = "",
        [Description("프로그램 인자 (예: BalanceTests의 job-dps). 영문·숫자·하이픈만")] string args = "")
    {
        var root = RepoRoot();
        var all = Directory.GetDirectories(Path.Combine(root, "Tests"))
            .Where(d => Directory.GetFiles(d, "*.csproj").Length > 0).Select(Path.GetFileName).OrderBy(x => x).ToList();
        if (project == "") return JsonSerializer.Serialize(new { projects = all }, Json);
        if (!all.Contains(project)) throw new McpException($"'{project}' 테스트 프로젝트가 없습니다. 인자 없이 불러 목록을 보세요.");
        if (!Regex.IsMatch(args, "^[A-Za-z0-9 \\-]*$")) throw new McpException("args에는 영문·숫자·하이픈·공백만 쓸 수 있습니다.");

        // 테스트 프로젝트마다 대상 .NET이 다르다(net8 / net10). net10은 별도 설치본, 나머지는 시스템 dotnet으로 실행한다.
        var csproj = File.ReadAllText(Directory.GetFiles(Path.Combine(root, "Tests", project), "*.csproj")[0]);
        var dotnet = csproj.Contains("net10")
            ? Environment.GetEnvironmentVariable("DAWN_DOTNET10") ?? @"E:\task\ProjectDawnTools\dotnet10\dotnet.exe"
            : @"C:\Program Files\dotnet\dotnet.exe";
        if (!File.Exists(dotnet)) dotnet = "dotnet";
        var psi = new ProcessStartInfo(dotnet) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = Path.Combine(root, "Tests", project) };
        foreach (var x in new[] { "run", "-c", "Release", "--" }) psi.ArgumentList.Add(x);
        foreach (var x in args.Split(' ', StringSplitOptions.RemoveEmptyEntries)) psi.ArgumentList.Add(x);
        var watch = Stopwatch.StartNew();
        using var proc = Process.Start(psi)!;
        var outTask = proc.StandardOutput.ReadToEndAsync();
        var errTask = proc.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try { await proc.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { proc.Kill(true); throw new McpException($"{project}: 5분 안에 끝나지 않아 중단했습니다."); }
        var lines = ((await outTask) + "\n" + (await errTask)).Split('\n').Select(l => l.TrimEnd()).Where(l => l != "").ToList();
        var failures = lines.Where(l => l.StartsWith("FAIL") || l.StartsWith("System.") && l.Contains("Exception") || l.Contains(" error ")).ToList();
        return JsonSerializer.Serialize(new
        {
            project, args, ok = proc.ExitCode == 0 && failures.Count == 0, exitCode = proc.ExitCode, seconds = Math.Round(watch.Elapsed.TotalSeconds, 1),
            pass = lines.Count(l => l.StartsWith("PASS")), fail = failures.Count,
            failures = failures.Take(15),
            tail = lines.TakeLast(12)
        }, Json);
    }
}
