using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using DnfRaidDemo;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using ProjectDawn.Combat;

// MCP 도구 모음. 측정 방식은 Tests/BalanceTests/JobDps.cs(job-dps 모드)와 같다:
//  나벨 레이드의 보스 형태 하나에 1인으로 서서, 보스 패턴을 멈춘 채(순수 딜 시간) 정해진 초 동안 공격한다.
//  시드가 고정(42)이라 같은 입력이면 같은 결과가 나오므로, what_if의 전후 차이는 바꾼 값 때문에 생긴 차이다.
[McpServerToolType]
public static partial class BalanceTools
{
    static readonly object Gate = new(); // 스킬 정의(SkillBook)는 전역 static이라 측정은 한 번에 하나씩
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static readonly (int stage, int phase, string name, string place)[] Forms =
    {
        (0, 1, "Anima p1", "PlaceAnimaRoom"), (0, 2, "Anima p2", "PlaceAnima2Room"),
        (1, 1, "Eldir", "PlaceEldirRoom"), (1, 2, "prototype", "PlaceEldirRoom"),
        (2, 1, "Nabel p1", "PlaceNabelPhase1"), (2, 2, "Nabel p2", "")
    };

    static readonly FieldInfo PatternRemaining = typeof(RaidSimulation).GetField("_patternRemaining", BindingFlags.NonPublic | BindingFlags.Instance)!;
    const long MeasureHp = 100000000;

    static readonly Dictionary<string, CharacterJob> Jobs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["berserker"] = CharacterJob.Berserker, ["버서커"] = CharacterJob.Berserker,
        ["muse"] = CharacterJob.Muse, ["뮤즈"] = CharacterJob.Muse,
        ["darktemplar"] = CharacterJob.FemaleDarkTemplar, ["다크템플러"] = CharacterJob.FemaleDarkTemplar,
        ["elementalist"] = CharacterJob.FemaleElementalist, ["엘레멘탈마스터"] = CharacterJob.FemaleElementalist,
        ["nenmaster"] = CharacterJob.FemaleNenMaster, ["넨마스터"] = CharacterJob.FemaleNenMaster
    };

    static CharacterJob ParseJob(string job) =>
        Jobs.TryGetValue(job.Replace(" ", "").Replace("_", ""), out var j) || Enum.TryParse(job, true, out j)
            ? j
            : throw new McpException($"모르는 직업: {job}. 가능: berserker, muse, darktemplar, elementalist, nenmaster");

    static double TotalDamage(SkillDef d) => d.Hits?.Sum(h => (double)h.Damage * Math.Max(1, h.Repeat)) ?? 0;
    static bool DealsDamage(SkillDef d) => d.Hits != null && d.Hits.Any(h => h.Damage > 0);

    [McpServerTool(Name = "list_jobs"), Description("측정할 수 있는 직업과 보스 형태(form) 목록을 돌려준다.")]
    public static string ListJobs() => JsonSerializer.Serialize(new
    {
        jobs = new[] { "berserker", "muse", "darktemplar", "elementalist", "nenmaster" },
        forms = Forms.Select((f, i) => new { index = i, f.name })
    }, Json);

    [McpServerTool(Name = "list_skills"), Description("직업의 스킬 표: key, 이름, 쿨타임(초), MP, 타수, 타격 계수 합. 밸런스 질문 전에 현재 값을 볼 때 쓴다.")]
    public static string ListSkills([Description("직업 이름 (berserker, muse, darktemplar, elementalist, nenmaster)")] string job)
    {
        var j = ParseJob(job);
        lock (Gate)
        {
            var rows = SkillBook.SkillsForJob(j)
                .Where(d => d != null && d.Id != SkillId.Dash)
                .Select(d => new
                {
                    key = d.Key ?? d.Id.ToString(), name = d.Name, cooldown = Math.Round(d.Cooldown, 2), mp = Math.Round(d.Mp, 1),
                    hits = d.Hits?.Sum(h => Math.Max(1, h.Repeat)) ?? 0, damageTotal = Math.Round(TotalDamage(d), 3),
                    kind = d.Kind.ToString()
                });
            return JsonSerializer.Serialize(new { job = j.ToString(), skills = rows }, Json);
        }
    }

    [McpServerTool(Name = "measure_job_dps"), Description("1인 DPS 측정(헤드리스 시뮬레이션). 보스 공격 패턴은 멈추지만 날씨 같은 환경 효과는 계속 돈다. 도중에 죽으면 diedAt·warning으로 알려 준다. 쿨이 가장 긴 사용 가능 스킬부터 누르는 규칙으로 공격한다. 스킬별 시전 횟수와 피해 합도 돌려준다.")]
    public static string MeasureJobDps(
        [Description("직업 이름")] string job,
        [Description("보스 형태 번호 (list_jobs 참고, 기본 4 = Nabel p1)")] int form = 4,
        [Description("측정 시간(초), 10~300")] int seconds = 120,
        [Description("측정 봇 규칙: longest_cd(기본, 기존 측정과 같음) 또는 skip_blocked(동작이 없는데 0.5초 눌러도 안 나가는 스킬은 3초 건너뜀), no_equip_key(장비 스킬 키를 누르지 않음). +로 이어 쓸 수 있음")] string rotation = "longest_cd")
    {
        var j = ParseJob(job);
        lock (Gate)
        {
            return JsonSerializer.Serialize(WithRotation(rotation, () => Measure(j, form, seconds)), Json);
        }
    }

    [McpServerTool(Name = "compare_jobs"), Description("다섯 직업의 1인 DPS를 같은 조건으로 측정해 순위표로 돌려준다.")]
    public static string CompareJobs(
        [Description("보스 형태 번호 (기본 4 = Nabel p1)")] int form = 4,
        [Description("측정 시간(초)")] int seconds = 120,
        [Description("측정 봇 규칙: longest_cd(기본, 기존 측정과 같음) 또는 skip_blocked(동작이 없는데 0.5초 눌러도 안 나가는 스킬은 3초 건너뜀), no_equip_key(장비 스킬 키를 누르지 않음). +로 이어 쓸 수 있음")] string rotation = "longest_cd")
    {
        lock (Gate)
        {
            var list = WithRotation(rotation, () => Jobs.Values.Distinct().Select(j => Measure(j, form, seconds)).ToList()).OrderByDescending(r => r.dps).ToList();
            double top = list[0].dps;
            return JsonSerializer.Serialize(list.Select(r => new { r.job, r.dps, percentOfTop = Math.Round(r.dps / top * 100, 1), r.rotation, r.skippedBlocked, r.diedAt, r.cannotActSeconds, r.warning, r.elapsedMs }), Json);
        }
    }

    [McpServerTool(Name = "what_if"), Description("스킬 값을 메모리에서만 바꿔 DPS를 다시 재고, 바꾸기 전과 비교한다. 소스 파일은 고치지 않으며 측정 뒤 원래 값으로 되돌린다.")]
    public static string WhatIf(
        [Description("직업 이름")] string job,
        [Description("바꿀 값 목록. 형식: \"스킬key 또는 이름:필드=값\"을 쉼표로 구분. 필드: cooldown(초), mp, damage_scale(타격 계수 배율). 예: \"darktemplar_66:cooldown=10, 데스 핸드:damage_scale=1.2\"")] string changes,
        [Description("보스 형태 번호 (기본 4)")] int form = 4,
        [Description("측정 시간(초)")] int seconds = 120,
        [Description("0보다 크면 이 길이(초)의 구간별 DPS·쉰 비율을 전후 모두 함께 돌려준다 (5~60)")] int window = 0,
        [Description("측정 봇 규칙: longest_cd(기본, 기존 측정과 같음) 또는 skip_blocked(동작이 없는데 0.5초 눌러도 안 나가는 스킬은 3초 건너뜀), no_equip_key(장비 스킬 키를 누르지 않음). +로 이어 쓸 수 있음")] string rotation = "longest_cd")
    {
        var j = ParseJob(job);
        lock (Gate)
        {
            bool oldSkip = SkipBlocked;
            bool oldEquipKey = NoEquipKey;
            (SkipBlocked, NoEquipKey) = RotationParts(rotation);
            try
            {
            var seriesBefore = window > 0 ? new List<object>() : null;
            var before = Measure(j, form, seconds, Series(seriesBefore, window));
            var undo = new List<Action>();
            var applied = new List<object>();
            try
            {
                foreach (var raw in changes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    int colon = raw.LastIndexOf(':'), eq = raw.IndexOf('=', colon + 1);
                    if (colon <= 0 || eq < 0)
                    {
                        throw new McpException($"형식 오류: {raw} (\"스킬:필드=값\")");
                    }

                    string skill = raw[..colon].Trim(), field = raw[(colon + 1)..eq].Trim().ToLowerInvariant();
                    float value = float.Parse(raw[(eq + 1)..].Trim(), System.Globalization.CultureInfo.InvariantCulture);
                    var d = SkillBook.SkillsForJob(j).FirstOrDefault(x => x != null && (string.Equals(x.Key, skill, StringComparison.OrdinalIgnoreCase) || x.Name == skill))
                            ?? throw new McpException($"{j}에 '{skill}' 스킬이 없습니다. list_skills로 key를 확인하세요.");
                    switch (field)
                    {
                        case "cooldown":
                            { float old = d.Cooldown; d.Cooldown = value; undo.Add(() => d.Cooldown = old); applied.Add(new { skill = d.Name, field, from = old, to = value }); break; }
                        case "mp":
                            { float old = d.Mp; d.Mp = value; undo.Add(() => d.Mp = old); applied.Add(new { skill = d.Name, field, from = old, to = value }); break; }
                        case "damage_scale":
                            {
                                var olds = d.Hits.Select(h => h.Damage).ToArray();
                                foreach (var h in d.Hits) h.Damage *= value;
                                undo.Add(() => { for (int i = 0; i < olds.Length; i++) d.Hits[i].Damage = olds[i]; });
                                applied.Add(new { skill = d.Name, field, from = 1.0, to = value });
                                break;
                            }
                        default:
                            throw new McpException($"모르는 필드: {field} (cooldown, mp, damage_scale)");
                    }
                }

                var seriesAfter = window > 0 ? new List<object>() : null;
                var after = Measure(j, form, seconds, Series(seriesAfter, window));
                var perSkill = before.skills.Select(b => b.name).Union(after.skills.Select(a => a.name)).Select(n =>
                {
                    var b = before.skills.FirstOrDefault(x => x.name == n);
                    var a = after.skills.FirstOrDefault(x => x.name == n);
                    return new { name = n, castsBefore = b?.casts ?? 0, castsAfter = a?.casts ?? 0, damageBefore = b?.damage ?? 0, damageAfter = a?.damage ?? 0 };
                }).Where(x => x.castsBefore != x.castsAfter || x.damageBefore != x.damageAfter).OrderByDescending(x => Math.Abs(x.damageAfter - x.damageBefore)).Take(10);
                return JsonSerializer.Serialize(new
                {
                    job = j.ToString(), form = Forms[form].name, seconds, rotation = RotationName(rotation), applied,
                    dpsBefore = before.dps, dpsAfter = after.dps, diedAtBefore = before.diedAt, diedAtAfter = after.diedAt, warningBefore = before.warning, warningAfter = after.warning,
                    changePercent = Math.Round((after.dps / before.dps - 1) * 100, 2),
                    changedSkills = perSkill,
                    timelineBefore = seriesBefore, timelineAfter = seriesAfter,
                    note = "결정적 시뮬레이션(시드 42): 차이는 바꾼 값에서만 생깁니다. 값은 측정 뒤 되돌렸습니다."
                }, Json);
            }
            finally
            {
                for (int i = undo.Count - 1; i >= 0; i--) undo[i]();
            }
            }
            finally
            {
                SkipBlocked = oldSkip; NoEquipKey = oldEquipKey;
            }
        }
    }

    public sealed record SkillRow(string name, int casts, double damage);
    public sealed record Result(string job, string form, int seconds, double dps, string weapon, string set, IReadOnlyList<SkillRow> skills, long elapsedMs, string rotation = "longest_cd", IReadOnlyDictionary<string, int>? skippedBlocked = null, double? diedAt = null, double cannotActSeconds = 0, string? warning = null, double unattributedDamage = 0, IReadOnlyDictionary<string, double>? otherDamage = null);

    // 측정 봇 규칙. longest_cd = 기존 JobDps와 같음(기본). skip_blocked = 동작이 없는데 같은 스킬을 30틱(0.5초) 눌러도 시전되지 않으면 그 스킬을 3초 동안 후보에서 뺀다.
    const int BlockedPressTicks = 30, BlockedSkipTicks = 180;
    static bool SkipBlocked;
    static readonly int[] BlockedUntil = new int[SkillBook.Count];
    static int CurTick, PressedTicks;

    // rotation은 '+'로 이어 쓸 수 있다: longest_cd(기본) / skip_blocked, 그리고 no_equip_key(장비 스킬 키를 누르지 않음).
    static bool NoEquipKey;
    static (bool skip, bool noEquip) RotationParts(string rotation)
    {
        bool skip = false, noEquip = false;
        foreach (var part in rotation.ToLowerInvariant().Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part)
            {
                case "longest_cd" or "default": break;
                case "skip_blocked" or "skip": skip = true; break;
                case "no_equip_key": noEquip = true; break;
                default: throw new McpException($"모르는 rotation: {part} (longest_cd, skip_blocked, no_equip_key. '+'로 이어 쓸 수 있음)");
            }
        }
        return (skip, noEquip);
    }

    static string RotationName(bool skip, bool noEquip) => (skip ? "skip_blocked" : "longest_cd") + (noEquip ? "+no_equip_key" : "");
    static string RotationName(string rotation) { var (k, n) = RotationParts(rotation); return RotationName(k, n); }

    // 측정을 지정한 봇 규칙으로 돌리고 원래대로 되돌린다. 호출자는 Gate를 잡고 있어야 한다.
    static T WithRotation<T>(string rotation, Func<T> run)
    {
        bool old = SkipBlocked, oldEquip = NoEquipKey;
        (SkipBlocked, NoEquipKey) = RotationParts(rotation);
        try { return run(); }
        finally { SkipBlocked = old; NoEquipKey = oldEquip; }
    }

    public sealed record TickInfo(int tick, RaidSimulation sim, PlayerCommand command, double damage, List<string> cast, Dictionary<string, double> dealt);

    static Result Measure(CharacterJob job, int form, int seconds, Action<TickInfo>? onTick = null)
    {
        if (form < 0 || form >= Forms.Length) throw new McpException($"form은 0~{Forms.Length - 1}");
        seconds = Math.Clamp(seconds, 10, 300);
        var watch = Stopwatch.StartNew();
        var f = Forms[form];
        var s = new RaidSimulation(1, 42) { ContentId = RaidCatalog.Nabel, AutoBuffs = true, NetworkPatternGate = true, PracticeInvulnerable = true, PcLoadout = true };
        s.Start();
        s.ConfigureJobs(new[] { job });
        s.ConfigureLoadouts(new[] { 0 }, new[] { 0 });
        s.NabelStage = f.stage;
        s.NabelBossPhase = f.phase;
        s.Boss.Phase = f.stage + 1;
        if (f.place != "")
        {
            typeof(RaidSimulation).GetMethod(f.place, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(s, null);
        }

        s.Boss.Hp = s.Boss.MaxHp = MeasureHp;
        double damage = 0;
        Array.Clear(BlockedUntil);
        PressedTicks = 0;
        var skipped = new Dictionary<string, int>();
        double? diedAt = null; int stunTicks = 0;
        var other = new Dictionary<string, double>();
        var casts = new Dictionary<string, int>();
        var dealt = new Dictionary<string, double>();
        for (int t = 0; t < seconds * 60; t++)
        {
            Neutralise(s);
            CurTick = t;
            var c = PlayerLike(s);
            s.Boss.Hp = s.Boss.MaxHp;
            s.Tick(RaidSimulation.FixedStep, c);
            double before = s.Boss.Hp;
            damage += s.Boss.MaxHp - s.Boss.Hp;
            s.Boss.Hp = s.Boss.MaxHp;
            var tickCast = onTick != null ? new List<string>() : null;
            var tickDealt = onTick != null ? new Dictionary<string, double>() : null;
            bool castThisTick = false;
            foreach (var e in s.Events)
            {
                if (e.Age > 0) continue;
                if (e.Kind == "Skill")
                {
                    castThisTick = true;
                    var k = SkillBook.Get((SkillId)(int)Math.Round(e.Value), job).Name;
                    casts[k] = casts.TryGetValue(k, out var n) ? n + 1 : 1;
                    tickCast?.Add(k);
                }

                if (e.Kind == "Damage" && e.TargetId < 0 && !(e.Skill >= 0 && e.Skill < SkillBook.Count))
                {
                    other["skill#" + e.Skill] = other.GetValueOrDefault("skill#" + e.Skill) + e.Value;
                }

                if (e.Kind == "Damage" && e.TargetId < 0 && e.Skill >= 0 && e.Skill < SkillBook.Count)
                {
                    var k = SkillBook.Get((SkillId)e.Skill, job).Name;
                    dealt[k] = (dealt.TryGetValue(k, out var v) ? v : 0) + e.Value;
                    if (tickDealt != null) tickDealt[k] = tickDealt.GetValueOrDefault(k) + e.Value;
                }
            }

            if (SkipBlocked)
            {
                var pl = s.Players[0];
                if (c[0].Skills != 0 && !castThisTick && !Busy(pl))
                {
                    if (++PressedTicks >= BlockedPressTicks)
                    {
                        var d = SkillBook.SkillsForJob(job).FirstOrDefault(x => x != null && PlayerCommand.Bit(x.Id) == c[0].Skills);
                        if (d != null)
                        {
                            BlockedUntil[(int)d.Id] = t + BlockedSkipTicks;
                            skipped[d.Name] = skipped.GetValueOrDefault(d.Name) + 1;
                        }

                        PressedTicks = 0;
                    }
                }
                else
                {
                    PressedTicks = 0;
                }
            }

            // 2026-12-19 도중 사망·행동 불가 표시: 죽은 뒤의 시간이 DPS 분모에 그대로 들어가 "약한 직업"으로 오해하지 않게 한다.
            if (s.Players[0].Hp <= 0) diedAt ??= Math.Round(t / 60.0, 2);
            else if (s.Players[0].StunTime > 0) stunTicks++;
            onTick?.Invoke(new TickInfo(t, s, c[0], s.Boss.MaxHp - before, tickCast!, tickDealt!));
        }

        var p = s.Players[0];
        var rows = casts.Keys.Union(dealt.Keys)
            .Select(k => new SkillRow(k, casts.GetValueOrDefault(k), Math.Round(dealt.GetValueOrDefault(k))))
            .OrderByDescending(r => r.damage).ToList();
        return new Result(job.ToString(), f.name, seconds, Math.Round(damage / seconds, 1), p.PcWeaponId.ToString(), p.PcSetId.ToString(), rows, watch.ElapsedMilliseconds,
            RotationName(SkipBlocked, NoEquipKey), SkipBlocked ? skipped : null, diedAt, Math.Round(stunTicks / 60.0, 2),
            diedAt != null ? $"측정 도중 {diedAt}초에 캐릭터가 사망했습니다. 그 뒤 {Math.Round(seconds - diedAt.Value, 1)}초는 피해 0으로 DPS에 포함됐습니다. 직업 성능이 아니라 측정 조건의 문제일 수 있습니다."
            : stunTicks >= 60 ? $"측정 중 {Math.Round(stunTicks / 60.0, 1)}초 동안 행동 불가(경직) 상태였습니다." : null,
            Math.Round(damage - dealt.Values.Sum()), other.Count > 0 ? other.ToDictionary(k => k.Key, k => Math.Round(k.Value)) : null);
    }

    // 기본(longest_cd)은 Tests/BalanceTests/JobDps.cs PlayerLike와 같은 규칙: 보스 왼쪽에 서서, 동작이 없을 때 MP가 되는 사용 가능 스킬 중 쿨이 가장 긴 것을 누르고, 없으면 기본 공격.
    // 2026-12-19 정해 둔 입력만 넣는 실험용(cast_probe). null이면 평소 봇.
    static Func<int, long>? Script;
    static float StandDistance = 1f; // 보스 왼쪽으로 떨어져 서는 거리(기본 1 = 기존 측정과 같음)

    static PlayerCommand[] PlayerLike(RaidSimulation s) => s.Players.Select(p =>
    {
        p.Position = new RaidVector(s.Boss.Position.x - StandDistance, s.Boss.Position.y);
        p.Facing = 1;
        SkillDef? best = null;
        foreach (var d in SkillBook.SkillsForJob(p.Job))
        {
            if (d == null || d.Id == SkillId.Basic || d.Id == SkillId.Dash || d.Kind == SkillKind.Dodge || !SkillBook.CanUse(p.Job, d.Id)) continue;
            if (!DealsDamage(d) && !(d.BuffSeconds > 0)) continue;
            if (d.OwnerJob == CharacterJob.FemaleDarkTemplar && d.SourceListIndex == 46) continue; // 처단: 보스 대상 아님
            if (p.Cooldowns[(int)d.Id] > 0 || p.Mp < d.Mp) continue;
            if (SkipBlocked && BlockedUntil[(int)d.Id] > CurTick) continue;
            if (best == null || d.Cooldown > best.Cooldown) best = d;
        }

        long mask = best != null ? PlayerCommand.Bit(best.Id) : 0;
        if (Script != null) mask = Script(CurTick);
        var a = p.ActionDuration > 0 && p.ActionElapsed < p.ActionDuration ? SkillBook.For(p, p.ActiveSkill) : null;
        bool tap = a != null && a.OwnerJob == CharacterJob.FemaleElementalist && (a.SourceListIndex == 55 || a.SourceListIndex == 59);
        bool astral = a != null && a.OwnerJob == CharacterJob.FemaleElementalist && a.SourceListIndex == 74;
        return new PlayerCommand
        {
            PlayerId = p.Id,
            Basic = Script != null ? false : astral ? false : tap ? (s.TickIndex & 1) == 0 : mask == 0,
            Skills = tap || astral ? 0 : mask,
            EquipmentCommand = !NoEquipKey
        };
    }).ToArray();

    // Tests/BalanceTests/NabelHpMeasure.cs Neutralise와 같다: 보스 AI 타이머를 밀어 패턴을 멈추고, 보스 공격 영역과 그로기 게이지를 지운다.
    static void Neutralise(RaidSimulation s)
    {
        const int Far = int.MaxValue / 2;
        s.AnimaMidReadyTick = s.AnimaHighReadyTick = Far;
        s.EldirMainReadyTick = -1;
        s.EldirMainArmed = 0;
        s.ProtoMainReadyTick = Far;
        for (int i = 0; i < s.EldirNormalReady.Length; i++) s.EldirNormalReady[i] = Far;
        for (int i = 0; i < s.ProtoNormalReady.Length; i++) s.ProtoNormalReady[i] = Far;
        for (int i = 0; i < s.NabelNormalReadyTick.Length; i++) s.NabelNormalReadyTick[i] = Far;
        s.NabelNextNormalTick = Far;
        s.NabelNextThinkTick = Far;
        PatternRemaining.SetValue(s, 1e6f);
        s.Zones.RemoveAll(z => !z.FromPlayer);
        s.Boss.Stagger = 0;
        s.Boss.StaggerTime = 0;
    }
}
