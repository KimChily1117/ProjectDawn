#nullable disable
using System.Collections.Generic;
namespace DnfRaidDemo
{
    // v139 (user 2026-11-12: "VP 효과" -- "vp라는 시스템이 있을텐데 그거에따라 스킬이 달라질거야"): what a chosen VP (스킬 특성) changes.
    //  Numbers: the .skl [variation point] intension1 / intension2 ([skill data up] <skill> [damage] -1 % N, [cooltime] 0 % N) read in 0.1 %
    //  (VP2's cooltime -150 can only be -15 %; damage 600 / 550 -> +60 / +55 %, 430 / 380 -> +43 / +38 % -- assumption on the unit);
    //  behaviour: the VP explain text of String/Skill.kor.str (<skill>_vp<n>_explain, Research/pc-skills-20261112/vp.md) and its option
    //  numbers ([static] N % X = "범위 X% 증가" etc.). Implemented here: damage, cool time, range, HP cost / heal on hit, damage taken during
    //  the cast, recovery cancel, 2-charge stacks, cast invulnerability, stagger instead of knock-down, miss cool time, the speed buff.
    //  Not yet (they need new motions / objects): pulls and tracking, hold-to-wait, fused casts with other skills, replaced attack patterns
    //  (Rage VP1, Fatal Blood VP1 / VP2, Brutal Crusher VP1 explosions, Blood Sword VP1 instant burst, Blood Boom VP2 hand burst).
    public sealed class VpEffect
    {
        public string Name;
        public float Damage = 1f,
            Cool = 1f,
            Range = 1f,
            HpCost,
            Heal,
            HealPerEnemy,
            Taken = 1f,
            ChargeSeconds,
            ChargeDamage = 1f,
            MissCooldown,
            SpeedBuffSeconds,
            SpeedBuff;
        public bool CancelAfterHits, Invulnerable, NoDown, AlwaysExplode;
        public float PinchSeconds;
        public int Charges;
    }

    public static partial class RaidVpEffects
    {
        static readonly VpEffect None = new VpEffect();
        static readonly Dictionary<SkillId, VpEffect[]> Table = new Dictionary<SkillId, VpEffect[]>();

        static VpEffect V1(string name = null) => new VpEffect { Name = name, Damage = name == null ? 1.60f : 1.55f };

        static VpEffect V2(string name = null) => new VpEffect { Name = name, Damage = name == null ? 1.43f : 1.38f, Cool = .85f };

        static void Add(SkillId id, VpEffect a, VpEffect b) => Table[id] = new[] { None, a, b };
        static readonly Dictionary<CharacterJob, List<SkillId>> jobEvolutions = new Dictionary<CharacterJob, List<SkillId>>();

        public static IReadOnlyList<SkillId> JobSkills(CharacterJob job) =>
         jobEvolutions.TryGetValue(job, out var skills) ? (IReadOnlyList<SkillId>)skills : System.Array.Empty<SkillId>();

        static void AddJobEvolution(string key, VpEffect first, VpEffect second)
        {
            var def = System.Array.Find(SkillBook.All, s => s.Key == key);

            if (def == null || !def.OwnerJob.HasValue || def.InputIndex < 0)
            {
                return;
            }

            var job = def.OwnerJob.Value;

            if (!jobEvolutions.TryGetValue(job, out var skills))
            {
                jobEvolutions.Add(job, skills = new List<SkillId>());
            }

            skills.Add(def.Id);
            Add(def.Id, first, second);
        }

        static RaidVpEffects()
        {
            AddJobEvolutions();
            ConfigureElementEvolution();

            foreach (var skill in SkillBook.All)
            {
                if (skill.Key == "nenmaster_15")
                {
                    var roar = Get(skill.Id, 1);
                    roar.Charges = 2;
                    roar.ChargeSeconds = 7.5f;
                    roar.ChargeDamage = .5f;
                }
                else if (skill.Key == "darktemplar_43")
                {
                    var harvest = Get(skill.Id, 1);
                    harvest.Damage *= 2f;
                    harvest.Cool *= 2f;
                }
                else if (skill.Key == "darktemplar_71")
                {
                    Get(skill.Id, 2).MissCooldown = 5f;
                }
            }

            // numbers only (no VP name in the data)
            foreach (var id in new[] { SkillId.TripleSlash, SkillId.NormalWave, SkillId.RagingFury, SkillId.Bloodlust, SkillId.GoreCross, SkillId.MoonlightSlash, SkillId.BloodScratch, SkillId.CruelEngage,
    SkillId.MuseStreetPerformance, SkillId.MuseVivid, SkillId.MusePoppingSpectrum, SkillId.MuseCultureShock })
            {
                Add(id, V1(), V2());
            }

            // Berserker VPs (explain text in brackets)
            var a = V1("게더링 레이브");
            a.Heal = .07f;                                                    // "끌어오는 적이 있을 경우 HP 7% 회복"
            var b = V2("끈질긴 기다림");
            b.Range = 1.3f;
            b.Taken = .2f;
            b.CancelAfterHits = true;          // "범위 30% 증가", "받는 피해 감소 80%", "후딜레이를 캔슬"
            Add(SkillId.BloodyRave, a, b);
            a = V1("블러드 퀘이크");
            a.Range = 1.4f;
            a.NoDown = true;                                       // "범위 40% 증가", "다운되지 않고 경직"
            b = V2("언스타퍼블");
            b.Charges = 2;
            b.ChargeSeconds = 20f;
            b.ChargeDamage = .5f;
            b.Invulnerable = true; // "2회 스택", "1회 공격력 50% 감소", "충전 20초", "시전 중 무적"
            Add(SkillId.OutrageBreak, a, b);
            a = V1("멈추지 않는 갈증");
            a.Range = 1.5f;
            a.MissCooldown = 3f;
            a.AlwaysExplode = true; /* v141 "적이 타격되지 않더라도 폭발 발생" */                              // "폭발 범위 50% 증가", "피격된 적이 없으면 남은 쿨타임 3초"
            b = V2("블러드 쉐이크");
            b.Range = 1.2f;
            b.HpCost = .03f;
            b.Heal = .10f;                      // "HP 3%를 소모", "폭발 범위 20% 증가", "HP 10% 회복"
            Add(SkillId.BloodSword, a, b);
            a = V1("끓어오르는 피의 욕망");
            a.Range = 1.3f;
            a.HealPerEnemy = .05f;
            a.PinchSeconds = 20f; /* v141 "혈기 흡수 시 20초 동안 혈십자 3단계로 고정" */                         // "1명당 HP 5% 회복 (최대 6명)", "범위 30% 증가"
            b = V2("사그라들지 않는 혈기");
            b.Charges = 2;
            b.ChargeSeconds = 20f;
            b.ChargeDamage = .5f;     // "2회 스택", "50% 감소", "20초"
            Add(SkillId.BloodBoom, a, b);
            a = V1("광전사의 분노");
            a.CancelAfterHits = true;
            a.Taken = .5f;                               // "후딜레이를 캔슬", "받는 피해 감소 50%"
            b = V2("응집된 분노");
            b.Range = 1.5f;
            b.HpCost = .03f;
            b.Heal = .05f;                          // "범위 50% 증가", "HP 3% 소모", "HP 5% 회복"
            Add(SkillId.Rage, a, b);
            a = V1("포스 오브 블러드");
            a.Range = 1.2f;                                                     // "폭발 범위 20% 증가" (the explosion always fires here)
            b = V2("무자비한 추격");
            b.CancelAfterHits = true;                                             // "후딜레이를 캔슬"
            Add(SkillId.BloodSnatch, a, b);
            a = V1("피의 축제");
            a.Taken = .2f;                                                            // "받는 피해 감소 80%"
            b = V2("잔인한 마무리");
            b.HpCost = .03f;
            b.Heal = .15f;                                        // "HP 3% 소모", "HP 15% 회복"
            Add(SkillId.FatalBlood, a, b);
            a = V1("인세인 브루탈리티");
            a.SpeedBuffSeconds = 10f;
            a.SpeedBuff = 1.1f;                      // "10초 동안 모든 속도 10% 증가"
            b = V2("응집되어 폭발하는 분노");
            b.Range = 1.15f;                                              // "폭발 범위 15% 증가"
            Add(SkillId.BrutalCrusher, a, b);
            // Muse: numbers now, behaviour with the Muse PC remake
            // 2026-12-10 (user: VP 누락 점검 "순서대로 진행"): the Muse VP range options of Research/pc-skills-20261112/vp.md
            //  ([static] N % 20 / 25 / 30 = "범위 N% 증가"); they scale every hit area of the cast (one VpEffect.Range per skill --
            //  Power Forte VP1's 25 % is the butterfly explosion only in the original, the light orb hits are scaled too: 미확인 split)
            a = V1("기분파");
            a.Range = 1.2f;                                                           // "이퀄라이저 ... 크기 20% 증가"
            Add(SkillId.MuseDaCapo, a, V2("뮤직테라피"));
            // 2026-12-08 (user: "그외 여러 스킬 스택화", "모든 캐릭터 무적기 분석"): the original [stack] blocks of the Muse skills
            //  (Research/closing-20261208/skills-original.md): powerforte.skl vp1 [max count] 2, [cool time rate] 50 of 20 s, "1회 공격력 50% 감소";
            //  dazzlingscene.skl vp2 [max count] 3, rate 33 of 40 s, "총합 공격력은 동일"; soundofmuse vp1 "시전 중 무적 상태가 됨".
            //  Recharge order / starting charges: 미확인 in the data -- the project rule of the other stack skills (one charge per timer, full at start).
            a = V1("포르티시모");
            a.Charges = 2;
            a.ChargeSeconds = 10f;
            a.ChargeDamage = .5f;
            a.Range = 1.25f;                                                          // "나비떼 폭발 범위 25% 증가"
            // VP2 스포르찬도: [cool time rate] 200 ("기본 쿨타임 40초로 변경"), option static 0 % 100 ("공격력 100% 증가"),
            //  "공격 실패 시 남은 쿨타임이 5초로 변경됨"; the VP's own [skill data up] damage 380 / cooltime -150 stay on top
            //  (project reading: every VP's data-up applies, the same as the other VP2s)
            b = V2("스포르찬도");
            b.Cool *= 2f;
            b.Damage *= 2f;
            b.MissCooldown = 5f;
            Add(SkillId.MusePowerForte, a, b);
            a = V1("최고의 무대");
            a.Invulnerable = true;
            a.Range = 1.2f;                                                           // "공격 범위 20% 증가"
            Add(SkillId.MuseSoundOfMuse, a, V2("오프닝 게스트"));
            a = V1("에너제틱 비트");
            a.Range = 1.2f;                                                           // "충격파 및 폭발 범위 20% 증가"
            Add(SkillId.MuseDropTheBeat, a, V2("무대를 뒤집어 놓으셨다"));
            b = V2("게릴라 콘서트");
            b.Range = 1.2f;                                                           // "공격 범위 20% 증가"
            b.Charges = 3;
            b.ChargeSeconds = 40f * .33f;
            b.ChargeDamage = 1f / 3f;
            Add(SkillId.MuseDazzlingScene, V1("쇼맨십"), b);
            a = V1("퍼펙트 오프닝");
            a.Range = 1.3f;                                                           // "공격 범위 30% 증가"
            Add(SkillId.MuseSpecialOpening, a, V2("포토 타임"));
            a = V1("시즌 그리팅");
            a.Range = 1.2f;                                                           // "빛 범위 20% 증가"
            Add(SkillId.MuseVariationOfLight, a, V2("간주 점프"));
            // Night and Dream: [skill data up] level % 20 / 5 (+ cooltime -100) -- a buff level, with the Muse buffs
            Add(SkillId.MuseNightDream, new VpEffect(), new VpEffect { Cool = .9f });
        }

        // the VP of a cast (Triple Slash's follow-up slashes use Triple Slash's choice)
        public static int Choice(PlayerState p, SkillId id)
        {
            if (id == SkillId.TripleSlash2 || id == SkillId.TripleSlash3)
            {
                id = SkillId.TripleSlash;
            }

            int i = (int)id;
            return p == null || p.SkillVp == null || i < 0 || i >= p.SkillVp.Length ? 0 : p.SkillVp[i];
        }

        public static VpEffect Of(PlayerState p, SkillId id)
        {
            if (id == SkillId.TripleSlash2 || id == SkillId.TripleSlash3)
            {
                id = SkillId.TripleSlash;
            }

            int c = Choice(p, id);
            VpEffect[] row;
            return c > 0 && Table.TryGetValue(id, out row) ? row[c] : None;
        }

        public static VpEffect Get(SkillId id, int choice)
        {
            VpEffect[] row;
            return choice > 0 && choice <= 2 && Table.TryGetValue(id, out row) ? row[choice] : None;
        }
    }
}
