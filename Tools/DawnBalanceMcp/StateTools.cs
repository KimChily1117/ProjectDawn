using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using DnfRaidDemo;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using ProjectDawn.Combat;

// 2026-12-19 state_diff: 두 시각의 캐릭터 내부 상태(공개·비공개 필드 전부)를 비교해 달라진 것만 돌려준다.
// "쿨도 MP도 되는데 왜 안 나가지"처럼 보이는 조건으로 설명이 안 될 때, 어떤 상태가 남아 있는지 찾는 용도.
public static partial class BalanceTools
{
    static string Show(object? v)
    {
        switch (v)
        {
            case null: return "null";
            case float f: return f.ToString("0.###");
            case double d: return d.ToString("0.###");
            case string s: return s;
            case Enum e: return e.ToString();
            case Array a when a.Length <= 8: return "[" + string.Join(",", a.Cast<object?>().Select(Show)) + "]";
            case Array a: return $"[{a.Length}개: 0 아닌 칸 " + string.Join(",", a.Cast<object?>().Select((x, i) => (x, i)).Where(t => Show(t.x) is not ("0" or "null" or "False")).Take(12).Select(t => $"{t.i}={Show(t.x)}")) + "]";
            case IEnumerable en and not string: return "(" + en.Cast<object?>().Count() + "개)";
            default:
                var t = v.GetType();
                return t.IsPrimitive ? v.ToString()! : t.IsValueType ? v.ToString()! : t.Name;
        }
    }

    static Dictionary<string, string> Capture(object o, string prefix = "")
    {
        var r = new Dictionary<string, string>();
        foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            r[prefix + f.Name] = Show(f.GetValue(o));
        return r;
    }

    [McpServerTool(Name = "state_diff"), Description("두 시각(초)의 플레이어 내부 상태를 비교해 달라진 필드만 돌려준다(공개·비공개 필드 전부, 쿨타임 배열 등은 0 아닌 칸만). 계속 변하는 값(위치·MP·쿨타임)도 섞여 나오므로, 정상인 두 시각의 차이를 noise로 함께 받아 빼고 볼 수 있다.")]
    public static string StateDiff(
        [Description("직업 이름")] string job,
        [Description("정상으로 보이는 시각(초)")] double a,
        [Description("이상한 시각(초)")] double b,
        [Description("보스 형태 번호 (기본 4)")] int form = 4,
        [Description("0보다 크면, 정상인 또 다른 시각(초). a와 이 시각 사이에도 달라진 필드는 noise로 표시한다")] double baseline = 0,
        [Description("측정 봇 규칙")] string rotation = "longest_cd",
        [Description("비우면 평소 봇. 주면 cast_probe와 같은 형식의 입력 순서만 넣는다")] string script = "")
    {
        var j = ParseJob(job);
        var times = new[] { a, b, baseline }.Where(t => t > 0).ToArray();
        if (times.Max() > 300) throw new McpException("시각은 300초 이하여야 합니다.");
        lock (Gate)
        {
            var snaps = new Dictionary<double, Dictionary<string, string>>();
            if (script != "") Script = ParseScript(j, script);
            try
            {
            WithRotation(rotation, () => Measure(j, form, (int)Math.Ceiling(times.Max()) + 1, ti =>
            {
                foreach (var t in times)
                    if (ti.tick == (int)(t * 60))
                    {
                        var c = Capture(ti.sim.Players[0]);
                        foreach (var kv in Capture(ti.sim.Boss, "boss.")) c[kv.Key] = kv.Value;
                        c["sim.NabelP1ZombieOf(상태이상 시작 틱, -1=아님)"] = ti.sim.NabelP1ZombieOf(0).ToString();
                        c["sim.NabelP1SnowGauge(동상 게이지)"] = ti.sim.NabelP1SnowGauge(0).ToString();
                        c["Hp%"] = (100 * ti.sim.Players[0].Hp / Math.Max(1f, ti.sim.Players[0].MaxHp)).ToString("0.#");
                        snaps[t] = c;
                    }
            }));
            }
            finally { Script = null; }
            var sa = snaps[a]; var sb = snaps[b];
            var noise = baseline > 0 ? sa.Where(k => snaps[baseline][k.Key] != k.Value).Select(k => k.Key).ToHashSet() : new HashSet<string>();
            var rows = sa.Where(k => sb[k.Key] != k.Value)
                .Select(k => new { field = k.Key, atA = k.Value, atB = sb[k.Key], noise = noise.Contains(k.Key) })
                .OrderBy(x => x.noise).ThenBy(x => x.field).ToList();
            return JsonSerializer.Serialize(new { job = j.ToString(), form = Forms[form].name, a, b, baseline, changed = rows.Count, fields = rows,
                note = "noise=true는 정상인 두 시각 사이에도 달라지는 값입니다. noise=false부터 보세요." }, Json);
        }
    }

    [McpServerTool(Name = "status_what_if"), Description("보스전 환경의 상태이상을 끄고 다시 재서 전후를 비교한다. 지금은 disable=nabel_snow_gauge(나벨 1페이즈 눈 날씨의 동상 게이지를 매 틱 0으로) 하나를 지원한다. 기본 측정에서 게이지가 오른 시각과 그때 캐릭터가 동작 중이었는지도 함께 돌려준다. 소스는 건드리지 않고 메모리의 값만 바꾼다.")]
    public static string StatusWhatIf(
        [Description("직업 이름")] string job,
        [Description("끌 상태이상: nabel_snow_gauge")] string disable = "nabel_snow_gauge",
        [Description("측정 시간(초)")] int seconds = 300,
        [Description("측정 봇 규칙")] string rotation = "longest_cd")
    {
        if (disable != "nabel_snow_gauge") throw new McpException("disable은 nabel_snow_gauge만 지원합니다.");
        var j = ParseJob(job);
        const int form = 4, gaugeSlot = 77;
        lock (Gate)
        {
            var gains = new List<object>(); int last = 0; double? stunFrom = null, deadAt = null;
            var before = WithRotation(rotation, () => Measure(j, form, seconds, ti =>
            {
                var p = ti.sim.Players[0]; int g = ti.sim.NabelP1SnowGauge(0);
                if (g > last) gains.Add(new { t = Math.Round(ti.tick / 60.0, 2), gauge = g, busy = Busy(p), pressed = Pressed(ti.command, j), pos = Math.Round(p.Position.x, 1) });
                last = g;
                if (stunFrom == null && ti.sim.NabelP1ZombieOf(0) >= 0) stunFrom = Math.Round(ti.tick / 60.0, 2);
                if (deadAt == null && p.Hp <= 0) deadAt = Math.Round(ti.tick / 60.0, 2);
            }));
            var after = WithRotation(rotation, () => Measure(j, form, seconds, ti => ti.sim.NabelP1Wx[gaugeSlot] = 0));
            return JsonSerializer.Serialize(new
            {
                job = j.ToString(), form = Forms[form].name, seconds, rotation = RotationName(rotation), disable,
                before = new { before.dps, casts = before.skills.Sum(x => x.casts), gaugeGains = gains, cannotActFrom = stunFrom, deadAt },
                after = new { after.dps, casts = after.skills.Sum(x => x.casts) },
                changePercent = before.dps > 0 ? Math.Round((after.dps / before.dps - 1) * 100, 1) : 0
            }, Json);
        }
    }

    static Func<int, long> ParseScript(CharacterJob j, string script)
    {
        var steps = new List<(long bit, int from, int to)>();
        foreach (var part in script.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('@');
            if (kv.Length != 2) throw new McpException($"'{part}': '스킬 이름@시작틱' 형식이어야 합니다.");
            var d = SkillBook.SkillsForJob(j).FirstOrDefault(x => x != null && x.Name == kv[0].Trim()) ?? throw new McpException($"'{kv[0]}' 스킬이 없습니다. list_skills로 이름을 확인하세요.");
            var r = kv[1].Split('-');
            if (!int.TryParse(r[0], out int from) || (r.Length > 1 && !int.TryParse(r[1], out _))) throw new McpException($"'{part}': 틱은 숫자여야 합니다.");
            steps.Add((PlayerCommand.Bit(d.Id), from, r.Length > 1 ? int.Parse(r[1]) : from + 2));
        }
        if (steps.Count == 0) throw new McpException("script가 비었습니다.");
        return t => { foreach (var s in steps) if (t >= s.from && t <= s.to) return s.bit; return 0; };
    }

    [McpServerTool(Name = "cast_probe"), Description("정해 둔 입력만 넣어 스킬의 결과를 본다(다른 입력 없음, 기본 공격도 안 함). script는 '스킬 이름@시작틱-끝틱'을 쉼표로 이은 것(1틱 = 1/60초, 끝틱 생략 시 3틱 동안 누름). 예: '브루탈 크러셔@30' 또는 '폭주@30, 브루탈 크러셔@33-120, 페이탈 블러드@121-200'. 스킬별 시전 수와 피해, 시전된 시각을 돌려준다. '혼자 쓰면 피해가 나오는가', '어떤 입력 순서에서 피해가 사라지는가', '서는 거리에 따라 맞는가'를 가르는 용도.")]
    public static string CastProbe(
        [Description("직업 이름")] string job,
        [Description("입력 순서: '스킬 이름@시작틱-끝틱, ...'")] string script,
        [Description("보스 형태 번호 (기본 4)")] int form = 4,
        [Description("보스에서 떨어져 서는 거리 (기본 1 = 평소 측정과 같음)")] double distance = 1,
        [Description("측정 시간(초, 기본 10)")] int seconds = 10,
        [Description("장비 스킬 키를 계속 누를지 (기본 false. 평소 측정 봇은 누른다)")] bool equipKey = false)
    {
        var j = ParseJob(job);
        var run = ParseScript(j, script);
        if (distance < 0 || distance > 20) throw new McpException("distance는 0~20");
        lock (Gate)
        {
            try
            {
                Script = run;
                StandDistance = (float)distance;
                NoEquipKey = !equipKey;
                var castAt = new List<string>();
                var r = Measure(j, form, seconds, ti => { foreach (var c in ti.cast) castAt.Add($"{c}@{ti.tick}"); });
                return JsonSerializer.Serialize(new { job = j.ToString(), form = Forms[form].name, script, distance, equipKey, castAt, skills = r.skills, r.unattributedDamage, r.otherDamage, r.diedAt,
                    note = "목록에 없는 스킬은 시전도 피해도 없었던 것입니다." }, Json);
            }
            finally { Script = null; StandDistance = 1f; NoEquipKey = false; }
        }
    }
}
