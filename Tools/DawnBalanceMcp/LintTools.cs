using System.ComponentModel;
using System.Text.Json;
using DnfRaidDemo;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using ProjectDawn.Combat;

// 2026-12-19 스킬 데이터 검수. 표에서 바로 보이는 문제(static)와, 실제로 돌려 봐야 보이는 문제(measured)를 한 목록으로 돌려준다.
// 규칙은 "틀렸다"가 아니라 "사람이 봐야 한다"는 표시다. 의도된 값일 수 있으므로 판단은 사람이 한다.
public static partial class BalanceTools
{
    sealed record Finding(string severity, string rule, string job, string skill, string key, string detail);

    static double Median(List<double> v)
    {
        if (v.Count == 0) return 0;
        v.Sort();
        return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
    }

    // 다른 입력 없이, 장비 스킬 키도 누르지 않고 스킬 하나만 써서 나온 피해.
    static double Alone(CharacterJob j, SkillDef d, int form, float distance)
    {
        bool oldEquip = NoEquipKey;
        try
        {
            long bit = PlayerCommand.Bit(d.Id);
            Script = t => t >= 30 && t <= 32 ? bit : 0;
            StandDistance = distance; NoEquipKey = true;
            return Measure(j, form, 12).skills.FirstOrDefault(x => x.name == d.Name)?.damage ?? 0;
        }
        finally { Script = null; StandDistance = 1f; NoEquipKey = oldEquip; }
    }

    [McpServerTool(Name = "lint_skills"), Description("스킬 데이터 검수. 표만 봐도 보이는 이상(피해 0, 쿨타임·MP 0, 판정 범위 없음, 이름 중복, 쿨당 피해가 직업 중앙값과 크게 다름)과, 시뮬레이션을 돌려야 보이는 이상(한 번도 시전되지 않음, 눌러도 나가지 않음, 시전했는데 피해 0)을 심각도와 함께 돌려준다. 결과는 사람이 확인할 후보 목록이다.")]
    public static string LintSkills(
        [Description("직업 이름. 비우거나 all이면 다섯 직업 모두")] string job = "all",
        [Description("measured 규칙을 돌릴 보스 형태 번호 (기본 4)")] int form = 4,
        [Description("measured 규칙의 측정 시간(초). 0이면 표 검사만 한다")] int seconds = 120,
        [Description("쿨당 피해가 직업 중앙값의 몇 배(또는 몇 분의 1)를 넘으면 표시할지 (기본 4)")] double outlier = 4)
    {
        var jobs = job is "" or "all" ? Jobs.Values.Distinct().ToList() : new List<CharacterJob> { ParseJob(job) };
        if (outlier < 1.5) throw new McpException("outlier는 1.5 이상이어야 합니다.");
        lock (Gate)
        {
            var found = new List<Finding>();
            foreach (var j in jobs)
            {
                var skills = SkillBook.SkillsForJob(j)
                    .Where(d => d != null && d.Id != SkillId.Dash && d.Id != SkillId.Basic && d.Kind != SkillKind.Dodge && SkillBook.CanUse(j, d.Id)).ToList();
                void Add(string sev, string rule, SkillDef d, string detail) => found.Add(new Finding(sev, rule, j.ToString(), d.Name, d.Key ?? d.Id.ToString(), detail));

                // ---- 표 검사 ----
                foreach (var g in skills.GroupBy(d => d.Name).Where(g => g.Count() > 1))
                    Add("warn", "duplicate_name", g.First(), $"같은 이름의 스킬이 {g.Count()}개: {string.Join(", ", g.Select(d => d.Key ?? d.Id.ToString()))}");

                var attack = skills.Where(d => d.Kind is SkillKind.Active or SkillKind.Awakening).ToList();
                foreach (var d in attack)
                {
                    bool hasHits = d.Hits != null && d.Hits.Length > 0;
                    if (!DealsDamage(d) && !(d.BuffSeconds > 0))
                        Add(hasHits ? "error" : "info", "no_damage", d, hasHits ? $"타격 {d.Hits!.Length}개가 모두 피해 0이고 버프 시간도 없음" : "타격도 버프 시간도 없는 액티브 스킬 (이동·유틸일 수 있음)");
                    if (d.Cooldown <= 0) Add("warn", "no_cooldown", d, "쿨타임 0");
                    if (d.Mp <= 0 && DealsDamage(d)) Add("info", "no_mp_cost", d, "피해를 주는데 MP 소모 0");
                    if (hasHits)
                    {
                        int noArea = d.Hits!.Count(h => h.Damage > 0 && h.Radius <= 0 && h.Half.x <= 0 && h.Half.y <= 0);
                        if (noArea > 0) Add("warn", "hit_no_area", d, $"피해가 있는 타격 {noArea}개에 판정 범위(반지름·박스)가 없음");
                        int neg = d.Hits.Count(h => h.Damage < 0 || h.Delay < 0 || h.Repeat < 1);
                        if (neg > 0) Add("error", "hit_bad_value", d, $"타격 {neg}개에 음수 피해·음수 지연·반복 0 이하 값");
                    }
                }

                var perCd = attack.Where(d => DealsDamage(d) && d.Cooldown > 0).Select(d => (d, v: TotalDamage(d) / d.Cooldown)).ToList();
                double med = Median(perCd.Select(x => x.v).ToList());
                if (med > 0)
                {
                    foreach (var (d, v) in perCd)
                    {
                        if (v > med * outlier) Add("warn", "damage_per_cooldown_high", d, $"쿨당 피해 {v:F3} = 직업 중앙값 {med:F3}의 {v / med:F1}배");
                        else if (v < med / outlier) Add("info", "damage_per_cooldown_low", d, $"쿨당 피해 {v:F3} = 직업 중앙값 {med:F3}의 1/{med / v:F1}");
                    }
                }

                // ---- 돌려 봐야 보이는 것 ----
                if (seconds > 0)
                {
                    var r = WithRotation("skip_blocked", () => Measure(j, form, seconds));
                    var clean = WithRotation("skip_blocked+no_equip_key", () => Measure(j, form, seconds));
                    foreach (var d in attack)
                    {
                        var row = r.skills.FirstOrDefault(x => x.name == d.Name);
                        int skipped = r.skippedBlocked != null && r.skippedBlocked.TryGetValue(d.Name, out var n) ? n : 0;
                        int casts = row?.casts ?? 0;
                        if (casts == 0 && skipped >= 3)
                            Add("warn", "never_fires", d, $"쿨·MP가 되는데 {skipped}번 0.5초씩 눌러도 지상·평상시에는 한 번도 시전되지 않음. 공중·피격 중·연계 전용 같은 조건부 스킬이면 정상이고, 측정 봇은 이 스킬을 쓰지 못한다");
                        else if (casts > 0 && skipped >= 3)
                            Add("warn", "often_blocked", d, $"시전 {casts}번, 눌러도 나가지 않아 건너뛴 횟수 {skipped}번");
                        else if (casts == 0 && (DealsDamage(d) || d.BuffSeconds > 0) && d.Cooldown < r.seconds)
                            Add("info", "never_chosen", d, $"{r.seconds}초 동안 측정 봇이 한 번도 고르지 않음 (쿨 {d.Cooldown:F1}초: 더 긴 쿨 스킬에 밀림)");
                        if (casts > 0 && DealsDamage(d) && (row?.damage ?? 0) <= 0)
                        {
                            // 2026-12-19 8건 확인 뒤 추가: 바로 오류로 올리지 않고, 측정 조건을 바꿔 다시 쳐 본다.
                            var cleanRow = clean.skills.FirstOrDefault(x => x.name == d.Name);
                            string? why = cleanRow != null && cleanRow.damage > 0
                                ? $"장비 스킬 키를 누르지 않으면 {cleanRow.casts}번 시전에 피해 {cleanRow.damage:N0}: 세트 장비 스킬이 시전 직후 행동을 끊고 있음(측정 봇 입력 문제)" : null;
                            for (int dist = 1; why == null && dist <= 4; dist++)
                            {
                                double alone = Alone(j, d, form, dist);
                                if (alone > 0) why = dist == 1 ? $"혼자 쓰면 피해 {alone:N0}: 앞뒤 스킬과의 순서에서만 사라짐" : $"거리 1에서는 빗나가고 거리 {dist}에서 피해 {alone:N0}: 측정 봇이 너무 붙어 서 있음";
                            }
                            if (why != null) Add("warn", "cast_but_no_damage_in_rotation", d, $"측정에서는 {casts}번 시전해 피해 0이지만 스킬 자체는 맞음. {why}");
                            else Add("error", "cast_but_no_damage", d, $"표에는 피해가 있는데 {casts}번 시전해 실제 피해 0이고, 혼자 써도 거리 1~4에서 피해 0 (잡기처럼 보스에게 안 통하는 스킬이거나 피해 연결 누락)");
                        }
                    }
                }
            }

            var order = new Dictionary<string, int> { ["error"] = 0, ["warn"] = 1, ["info"] = 2 };
            var sorted = found.OrderBy(f => order[f.severity]).ThenBy(f => f.job).ThenBy(f => f.rule).ToList();
            return JsonSerializer.Serialize(new
            {
                jobs = jobs.Select(x => x.ToString()), form = Forms[Math.Clamp(form, 0, Forms.Length - 1)].name, seconds,
                summary = new
                {
                    error = sorted.Count(f => f.severity == "error"), warn = sorted.Count(f => f.severity == "warn"), info = sorted.Count(f => f.severity == "info"),
                    byRule = sorted.GroupBy(f => f.rule).ToDictionary(g => g.Key, g => g.Count())
                },
                findings = sorted,
                note = "후보 목록입니다. 의도된 값일 수 있으니 사람이 확인하세요. measured 규칙은 1인·보스 공격 패턴 정지(환경 효과는 유지)·skip_blocked 봇 기준입니다."
            }, Json);
        }
    }
}
