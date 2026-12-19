using System;
namespace DnfRaidDemo
{
    // ProjectDawn tuning, not recovered PC DNF coefficients.
    public static class RaidBalance
    {
        // USER DECISION 2026-11-21: 1200 s (20 min), the same as Nabel (was 600; 900 for one round). The Bakal limit starts at the first
        //  dungeon entry (RaidSimulation.BakalRoute.cs).
        public const float TimeLimitSeconds = 1200f;
        // PROJECT BALANCE RULE 2026-12-03 (user: "넨마 엘마 닼템 밸런싱 ... 솔플로 바칼 클리어 불가능 ... 버서커 수준들로"), NOT original data:
        //  a per-job multiplier on every damage the job deals (applied once, in RaidPcLoadout.AttackTerm, so skills, objects, set procs and
        //  elements all follow). The Berserker and the Muse stay 1. Basis (BalanceTests job-dps, Nabel p1 solo 120 s, default loadout,
        //  evidence in Artifacts/job-balance-20261203): the boss HP tables are calibrated with the Berserker's press-everything rotation
        //  (377k DPS); the new jobs lose that rotation (pressing everything swallows their casts, Elementalist 10k) and fight with the
        //  player-like rule (longest-cooldown ready skill first: Dark Templar 237k, Elementalist 209k, Nen Master 114k). The factors bring
        //  each job's player-like DPS to the Berserker's press-everything DPS, so a solo Bakal run is clearable like the Berserker's even
        //  with the time a real player loses to dodging. Nen Master is lowest because its passives are only partly imported (미확인 data).
        // PROJECT BALANCE RULE 2026-12-03 (user: "패턴 없는 시간에는 딜 받는 수치를 조금 줄이고 ... 패턴 파훼 후에 완벽하게",
        //  answers: "75프로 받고 파훼 성공 딜 증가율 더 파격적으로", window "무력화/그로기 동안만", scope "바칼 레이드만"), NOT original data:
        //  in the Bakal raid a boss (Bakal or a named dragon) takes x0.75 outside its break window and x2.0 on top of the original rates
        //  inside it (dragon neutralize 20 s: x1.3 -> x2.6; Bakal groggy appendage 60 s: x1.9 -> x3.8). Field mobs are unchanged.
        //  PROJECT_DAWN_BAKAL_BREAK_RULE=0 turns it off (server and client must agree).
        public static bool BakalBreakRule = Environment.GetEnvironmentVariable("PROJECT_DAWN_BAKAL_BREAK_RULE") != "0";
        public const float BakalOutsideBreakRate = .75f, BakalBreakBonusRate = 2.0f;
        public const float DarkTemplarDamageFactor = 1.60f, ElementalistDamageFactor = 1.80f, NenMasterDamageFactor = 3.30f;

        public static float JobDamageFactor(CharacterJob job) =>
            job == CharacterJob.FemaleDarkTemplar ? DarkTemplarDamageFactor :
            job == CharacterJob.FemaleElementalist ? ElementalistDamageFactor :
            job == CharacterJob.FemaleNenMaster ? NenMasterDamageFactor : 1f;
        // v207 Bakal boss HP (project tuning, not original data). User decisions 2026-11-19: "바칼 , 나벨 전부를 다 수정해줘" with the
        //  Nabel rule below ("단계당 약 2분"; "버퍼가없는경우 1인입장일때만 솔로플레이가 가능하도록"): 1-player entry = a solo Berserker
        //  without a buffer, 2..4 players = (N-1) Berserkers + 1 Muse. Bakal has ONE HP bar; phase 2 starts at half of it (BeginPhaseTwo /
        //  the IntroEnabled 50 % floor in DamageBoss), so "a stage" = one phase = half the bar, and the bar = 2 x 120 s of pure damage.
        //  Measured (BalanceTests `dotnet run -c Release -- bakal-party`): server raid-start loadout (AutoBuffs + PcLoadout), the BalanceTests
        //  rotation at the boss, patterns / zones neutralised, room-meteor phases off (mechanic time), the stagger gauge LEFT ON -- Bakal's
        //  fixed gauge steps (4 / 18 / 22 / 45 per hit) break it from ordinary hits about every 3.8 s (142 breaks in 540 s, +30 % each), so
        //  that is normal play there (with the gauge held at 0 the DPS is ~21 % lower); sustained average over 540 s, phase 1 = phase 2:
        //   1 Berserker solo 14,343 DPS | 1 B + Muse 16,251 | 2 B + Muse 32,828 | 3 B + Muse 49,289 (four Berserkers without a buffer 50,284)
        //   -> bar = DPS x 240 s, rounded to 1,000. Replaces 300,000 x entrants (sized for the pre-v139 damage scale).
        //  v208 (user decisions 2026-11-19 "원본 값 그대로 (1.28배)" / "원작대로 160초"): re-measured after the Muse awakening fix -- the
        //   Dawn x24 awakening scale is removed (Finale x8.68 -> x1.32 of no buff, x1.28 of Tempo only; On the Stage x1.26 of Tempo only), the
        //   Finale -> On the Stage link is 160 s, and the harness Muse now keeps Lovely Tempo up (before v208 her song swallowed the Tempo key,
        //   so the Muse parties ran without Tempo). v207 Muse-party values were 6,542,000 / 13,196,000 / 19,889,000; the solo value is unchanged.
        //  Largest value 11,829,000 < 2^24: exact in float, far below int.MaxValue.
        //  v215 PC equipment round 2 (2026-11-19): the Muse fights with her PC loadout (archer.chr growtype 2 + 16201 + 서사시의 영웅담 -
        //   선현궁: attack speed +5 %, move +4 %, 카잔 지능 term) instead of the Dawn bow numbers; default sets give damage factor 1.
        //   Re-measured (same harness): 1 B + Muse 16,293.0 | 2 B + Muse 32,735.3 | 3 B + Muse 49,174.9 DPS (solo unchanged 14,342.7);
        //   v208 values were 3,900,000 / 7,879,000 / 11,829,000.
        //  2026-11-20 set options round 2 (user: 115 epic 11 pieces = epic tier -> 16201 모든 속도 +15 %; "기본 보스 HP 표 갱신"): re-measured
        //   (bakal-party, staggerAllowed, x 240 s): solo 16,103.0 | 1 B + Muse 17,901.2 | 2 B + Muse 36,025.6 | 3 B + Muse 54,127.6 DPS
        //   (Logs/set-options/r2-bakal-party.log). v215 values were 3,442,000 / 3,910,000 / 7,856,000 / 11,802,000. 12,991,000 < 2^24.
        // USER DECISION 2026-11-20 (verbatim): "보스 hp들 전체적으로 25프로정도 하향해도될거같아. 너무 플탐이 길어 이거 어짜피 포트폴리오라서.."
        //  -> every boss HP (Bakal + every Nabel form, every party size, buffer and no-buffer rule) = the MEASURED 120 s table x PlaytimeScale
        //  (about 90 s of pure damage per stage). The tables below stay the raw measurements so a re-measure keeps the scale; towers follow
        //  the boss max HP (x 110 / 7500), phase gates are percentages, the QA HP scale multiplies on top.
        // USER DECISION 2026-12-01 "보스 HP를 목표 시간에 맞춤" (+ per-piece 115 final damage, Lv85/90 tier anchors): the sim unit moved to
        //  500,000 original points (RaidSkillRates.OriginalPerSim), so the default loadout's sim damage is x1.023 of the measured tables;
        //  full-run 1-4p (Nabel 237-295 s, Bakal p1+p2 274-300 s / solo 288 s, dragons 141-207 s with 1-2 breaks) sits on the targets ->
        //  raw tables and factors kept. The note below (absolute x4.942 with HP kept) is the intermediate step of the same day.
        // USER DECISION 2026-12-01 "그대로 곱하고 HP는 유지": the 115 set-point 최종 데미지 multiplies player damage x(1 + rate / 100) (16201 x4.942,
        //  RaidSetEffects.SetPointRate) and these boss HP tables stay as measured before it -- raids are shorter; playtimes to be re-measured.
        public const float PlaytimeScale = .75f; // Bakal (BossHp); Nabel has its own scale since 2026-11-20 (NabelPlaytimeScale)
        // USER DECISION 2026-11-20 (verbatim): "그리고 체력이 너무 많다.. 너무 오래패야해. 몬스터당 보다 레이드 전체를 즐기는데 4~5분정도로 단축"
        //  -> a whole raid, start to clear, ~4.5 min (target 270 s) on the BalanceTests basis (`full-run` mode: the live raid from its first
        //  tick, mechanics ON, invulnerable autopilot party doing the harness rotation; Logs/playtime/full-run-*.log,
        //  Research/FRAME-CAPACITY-FIX-20261120.md "레이드 플레이 시간"). Measured at the old .75 scale:
        //   Nabel total 590..631 s = boss 522..555 s + field / room mobs 18..32 s + fixed 49.5 s (entry locks, transitions 8 / 16.4 / 11.1 s,
        //   returns) -> boss budget 270 - ~75 = ~195 s of ~534 s -> x .27 of the raw 120 s tables (per form ~32 s instead of ~90 s).
        //  Bakal: total 221..227 s at .75 (boss 175..181 s, prelude mobs 15..21 s, fixed 29.6 s: gate, intro 14 s, phase change 12 s) -- already
        //   under 4.5 min on this basis, so its .75 stays (raising HP would contradict "체력이 너무 많다"); see the report for the live check.
        //  Raw measured tables stay untouched; towers follow the boss max HP; room mob HP is its own rule (1-2 main skills) and unchanged.
        // USER DECISION 2026-12-09 (verbatim): "체력배율 패턴 보면서 사냥할만하게 조정하는걸 목표로 ... 나벨도 체력배율 조정해줘 솔플이 너무 강해"
        //  -> PROJECT RULE: a form lasts long enough for 2..3 main patterns (calm 10 s + 30 s gaps = ~60..70 s a form in the harness
        //  full-run); at .27 a form lasted 25..47 s (solo boss 206.8 s, 2p 186.3 s, 4p 185.2 s; scratch fr-nabel.txt 2026-12-09).
        public const float NabelPlaytimeScale = .54f;
        // USER DECISION 2026-11-20 (verbatim): "바칼 HP는 일단 조금만 낮춰줘" -> Bakal only, x .85 on top of PlaytimeScale (.75 x .85 =
        //  .6375 of the raw measured 120 s table). Raw tables untouched; towers / stagger gauge / phase gates follow the boss max HP as before.
        // USER DECISION 2026-11-20 round 8 (verbatim): "그리고 너무 체력이 적어. 저정도 되면 플레이 시간 최소 7~9분은 되어야함." -> with the new
        //  route (주둔지 -> 왕의 길 -> 상황판 -> 스카사 -> 바칼) the whole Bakal raid targets ~8 min in the harness `full-run` for every party
        //  size. Replaces the .85 above; Skasa follows as the original 0.287 x Bakal (SkasaRules.HpRatio). Raw tables untouched.
        // ROUND 10 / 13 (2026-11-20, the three dragons, task "≈ 8 min (7..9) for 1..4 players"): the dragons stay at the original 0.287 x
        //  Bakal each (DragonRules / SkasaRules.HpRatio); the factor is re-measured with the harness full-run (Logs/bakal-dragons/fullrun-*.log).
        //  1.64 (Skasa only) gave 687 s and a time-limit defeat with three dragons; 1.10 -> 531..547 s; .96 -> 1p 472.2 / 2p 462.8 / 3p 463.0 /
        //  4p 464.1 s, all Victory (boss 371..381 s: Bakal p1 85..91, p2 94..99, Skasa 64..68, Hismar 63..68, Spirazzi 55..63; fixed 68 s,
        //  road mobs 23 s) -- Logs/bakal-dragons/fullrun-r13b.log.
        // USER DECISION 2026-11-21 (verbatim): "용 한마리당 전투 2분~2분 30초 정도 바칼 도합 3분 30초 해서 총 레이드를 10분으로 늘려도 될듯.
        //  너무 짧다 지금 용마다 전투는" -> Bakal combat (both phases) ~210 s: .96 -> 1.08 (BakalPlaytimeFactor); each dragon's combat ~120..150 s
        //  through its own DragonPlaytimeFactor (below), which REPLACES the original 0.287 x Bakal ratio as the project rule. Measured with the
        //  harness full-run (Logs/bakal-dragons/fullrun-r17*.log, Research/BAKAL-SKASA-IMPL-20261120.md round 17). Raw tables untouched.
        // USER ANSWERS 2026-11-21 round 18: dragons ~3:00 each WITH their 1-2 neutralizes (DragonRules.GaugeDepletionRate; "무력화가 생기는거면
        //  체력을 늘려봄직함"), Bakal scaled in proportion ("용을 3분으로 늘리고 바칼 그에 맞춰 늘리기": 3:30 x 3 / 2.25 = 280 s) -> 1.48 / 2.9
        //  (round 17 was 1.08 / 1.9). Full-run r18c: dragons 176..189 s, Bakal 262..291 s, total 910..922 s.
        // 2026-11-30 (item [add *] stats + [add * speed]; raw table re-measured): the raw re-measure alone left Bakal / the dragons off the
        //  round-18 playtime (full-run with 1.48 / 2.9: Bakal both phases 253..258 s, dragons 67..104 s with 1 break each), because these
        //  fights are mechanic-bound, not proportional to the harness DPS. Re-tuned by the same full-run method as round 18 to the same
        //  targets (dragons ~3:00 with their neutralizes, Bakal ~280 s): 1.48 -> 1.85, 2.9 -> 5.0 (trials 1.62 / 6.6: dragons 205..291 s;
        //  1.48 / 5.0: Bakal 197..252 s). Final full-run: Bakal p1+p2 1p 299.1 / 2p 268.6 / 3p 275.8 / 4p 278.9 s; dragons 115.7..206.6 s,
        //  2 breaks each; totals 906..1011 s, all Victory.
        // 2026-11-30 original 3D hits (RaidPlayerAttackBoxes; raw table re-measured, phase-1 harness DPS -10 %): full-run with 1.85 / 5.0 gave
        //  Bakal p1+p2 1p 280.6 / 2p 251.6 / 3p 231.1 / 4p 272.2 s and dragons 112.7..175.0 s (avg 147 vs 166 before) -> 1.85 -> 2.0,
        //  5.0 -> 5.6 (Logs/hit3d-20261130/retable-fullrun-*.log, bakal-fullrun-*.log).
        // 2026-11-30 original Bakal normal-attack AI stage 1 (RaidSimulation.BakalAi.cs; the project patterns with their untargetable flight /
        //  protected volleys are gone): full-run at 2.0 gave Bakal p1+p2 1p 318.8 / 2p 232.2 / 3p 244.3 / 4p 245.8 s -> 2.0 -> 2.25
        //  (Logs/bakal-patterns-20261130/fullrun-*.log at 2.0, fullrun2-*.log at 2.25).
        public const float BakalPlaytimeFactor = 1.125f; // 2026-12-01 user: Bakal phases halved too (2.25 -> 1.125); dragons keep their own factor
        // 2026-11-21 (same user decision): the dragons' playtime factor on the raw measured 120 s Bakal table x PlaytimeScale x the .mob ratio
        //  42893 / 149454 (SkasaRules.HpRatio, kept only as the base the factor multiplies) -- independent of BakalPlaytimeFactor.
        // 2026-12-09 (user: "체력배율 패턴 보면서 사냥할만하게"): after the original phase 2 + restored patterns (Research/bakal-dragons-restore-20261209
        //  R1..R6) the harness full-run at 2.8 gives solo Skasa 107 / Hismar 186 / Spirazzi 116 s, 4p 99 / 195 / 92 s, every dragon reaching
        //  phase 2 with its mains -> kept (the original 50 % HP lock + transitions now make the length, not the HP).
        public const float DragonPlaytimeFactor = 2.8f; // 2026-12-01 user "용마다 3~4분 -> 절반": 5.6 -> 2.8. 2026-11-30: was 2.9 -> 5.0 (add-stats) -> 5.6 (3D hits; see BakalPlaytimeFactor)
        // dragon max HP per Bakal phase max HP (DragonMaxHpFor): undo Bakal's own factor, apply the dragons'
        public const double DragonHpPerBakalHp = SkasaRules.HpRatio * DragonPlaytimeFactor / BakalPlaytimeFactor;
        public const float BakalHpScale = PlaytimeScale * BakalPlaytimeFactor;
        // PROJECT RULE -- USER DECISION 2026-12-01 (after playtesting: solo Bakal too hard): a 1-player entry gets Bakal's HP x .7 (target ~240 s
        //  for both phases solo instead of ~347 s); 2..4 players unchanged. The dragons / Skasa keep their own HP (DragonMaxHpFor undoes it).
        //  The other half of the decision (fire floors / meteors x .5 while one player is alive) is RaidSimulation.BakalSolo.cs.
        // USER DECISION 2026-12-01 (later): .7 -> .58 (full-run solo 288 s at .7; target ~240 s)
        public const float BakalSoloHpScale = .58f;

        public static float BakalSoloHpFactor(int battlePartySize) => battlePartySize == 1 ? BakalSoloHpScale : 1f;

        // 2026-12-11 USER DECISION (깨어난 숲 극 boss HP: "1인 입장 가능, 4인 매칭 돌리면 4인 전용 피통 / 1인 전용 피통 규칙 ... 그 기반으로 설계"):
        //  은자 에르곤 uses the same party-size rule set as Bakal: BossHp(battlePartySize, hasBuffer) (per-size table 1..4 + the no-buffer rule,
        //  which already carries BakalHpScale) x ErgonSoloHpFactor x ErgonHpScale x the phase ratio, rounded once by RaidHp.FromTable
        //  (RaidSimulation.ErgonBossHp). PROJECT RULES: ErgonHpScale = 1 (re-measure like boss-hp-calibration once the patterns exist),
        //  ErgonSoloHpScale = BakalSoloHpScale. The phase ratio is ORIGINAL data: the .mob [HP MAX] multipliers ergon_phase_1 27800 /
        //  phase 2 37800 / phase 3 55400 relative to phase 1 (phases 2 / 3 are not built; the ratio is here so they plug in).
        public const float ErgonHpScale = 1f; // PROJECT RULE, re-measure like boss-hp-calibration
        public const float ErgonSoloHpScale = BakalSoloHpScale; // PROJECT RULE (start value = Bakal's solo scale)
        public static readonly int[] ErgonMobHpMax = { 27800, 37800, 55400 }; // ergon_phase_1 / _2 / _3 .mob [HP MAX] x n

        public static float ErgonSoloHpFactor(int battlePartySize) => battlePartySize == 1 ? ErgonSoloHpScale : 1f;

        public static float ErgonPhaseRatio(int phase) => ErgonMobHpMax[Math.Max(1, Math.Min(3, phase)) - 1] / (float)ErgonMobHpMax[0];

        public static float ErgonBossHp(int battlePartySize, bool hasBuffer, int phase)
            => BossHp(battlePartySize, hasBuffer) * ErgonSoloHpFactor(battlePartySize) * ErgonHpScale * ErgonPhaseRatio(phase);
        // 2026-11-20 "스킬 값을 원작 %로 재구성": player damage moved from the Dawn balance unit to original damage points / 1000
        //  (RaidSkillRates.OriginalPerSim). Content that holds an ABSOLUTE amount of player damage written for the Dawn unit keeps its
        //  behaviour by this ratio -- still used for Bakal's per-hit stagger steps (a per-hit size class calibrated on the old unit; with it
        //  the solo break count stays 123 vs 142 in 540 s) and the Nabel security towers (a timed mechanic objective, not a trash mob).
        //  Room mob HP has its own rule since the user's answer "주력 스킬 1~2개로 죽게" (RaidSimulation.RoomMobHp). The ratio: the BalanceTests solo Berserker
        //  rotation on Nabel p1, sustained DPS after / before = 187,174.8 / 12,819.0 (Logs/skill-damage/nabel-party.log,
        //  Logs/set-options/r2-nabel-party.log). A conversion of the project's own Dawn numbers, not original data.
        public const float DawnDamageToSim = 187174.8f / 12819.0f;
        // 2026-11-20 "스킬 값을 원작 %로 재구성" (original skill % x original attack term, sim unit = 1,000 points): re-measured
        //  (bakal-party, staggerAllowed, x 240 s; Logs/skill-damage/bakal-party.log): solo 234,462.0 | 1 B + Muse 256,453.7 |
        //  2 B + Muse 518,533.6 | 3 B + Muse 777,778.5 per s. Previous (Dawn unit) table: 3,865,000 / 4,296,000 / 8,646,000 / 12,991,000.
        //  Largest lookup: no buffer 4 x 56,271,000 x .75 = 168,813,000 < 2^31 (int mirrors); above 2^24 a float holds it to 16 units.
        // 2026-11-30 (user: "장비의 추가 힘·지능·공격력도 원본처럼 넣어줘" + re-tune boss HP afterwards): re-measured with the item [add *]
        //  stats (base + add, RaidPcLoadout) and the same day's [add * speed] fix (bakal-party, staggerAllowed, x 240 s): solo 326,945.5 |
        //  1 B + Muse 309,160.8 | 2 B + Muse 613,284.9 | 3 B + Muse 916,536.2 per s (before the stat change, with the speed fix: 204,520.5 /
        //  197,275.7 / 391,079.5 / 587,775.6). Previous table: 56,271,000 / 61,549,000 / 124,448,000 / 186,667,000. Playtime factors unchanged.
        //  Largest lookup: no buffer 4 x 78,467,000 x BakalHpScale 1.3875 = 435,491,850 < 2^31.
        // 2026-11-30 original 3D hits (user "원본 방식으로 모든 스킬 판정 바꿔줘"; RaidPlayerAttackBoxes): re-measured (bakal-party live,
        //  staggerAllowed, phase 1, x 240 s; Logs/hit3d-20261130/after-bakal-party.log): solo 295,377.8 | 1 B + Muse 265,610.2 |
        //  2 B + Muse 527,278.8 | 3 B + Muse 789,808.1 per s (phase 2 unchanged: 327,043.2 / 309,930.1 / 615,172.1 / 918,920.8).
        //  Previous table: 78,467,000 / 74,199,000 / 147,188,000 / 219,969,000.
        // 2026-12-11 reference loadout (칭호 / 크리쳐 / 아티팩트 / 오라 / 아바타 옵션 / 엠블렘, RaidReferenceLoadout*.cs, default ON in live) +
        //  the passive speeds (RaidJobPassiveSpeed.cs); user: "보스 HP를 새 캐릭터 세기에 맞춰 다시 측정". Re-measured (bakal-party live,
        //  staggerAllowed, phase 1, x 240 s; harness MeasureHp 1e7 -> 1e8 because one 4-player tick now exceeds 5e6): solo 788,424.4 |
        //  1 B + Muse 985,668.4 | 2 B + Muse 1,915,671.7 | 3 B + Muse 2,876,908.3 per s (phase 2: 747,626.4 / 913,455.4 / 1,776,588.0 /
        //  2,662,021.8). The same harness with the loadout OFF (PROJECT_DAWN_REFERENCE_LOADOUT=0): 215,465.4 / 268,771.4 / 530,071.2 /
        //  780,164.8. Previous table: 70,891,000 / 63,746,000 / 126,547,000 / 189,554,000.
        //  Largest lookup: 690,458,000 x BakalHpScale .84375 = 582,573,938; no buffer 4 x 189,222,000 x .84375 = 638,624,250 < 2^31.
        public static readonly float[] BossHpByPartySize = { 189222000f, 236560000f, 459761000f, 690458000f };

        public static float BossHp(int battlePartySize)
        {
            if (battlePartySize < 1 || battlePartySize > 4)
            {
                throw new ArgumentOutOfRangeException(nameof(battlePartySize));
            }

            return BossHpByPartySize[battlePartySize - 1] * BakalHpScale;
        }
        // v207 Nabel boss HP (project tuning, not original data -- the original Nabel HP is not used). User decisions 2026-11-19:
        //  "보스 HP부터 재조정", target "단계당 약 2분" (every Nabel boss form -- Anima p1/p2, Eldir, the prototype, Nabel p1/p2, each
        //  phase refills to this -- holds about 120 s of pure damage, mechanics time excluded), and "버퍼가없는경우 1인입장일때만
        //  솔로플레이가 가능하도록" (buff values are not tuned yet): a 1-player entry is sized for a solo Berserker without a buffer,
        //  a 2..4-player entry for (N-1) Berserkers + 1 Muse -- a party without a buffer is not meant to clear. Not linear per entrant.
        //  Measured (BalanceTests `dotnet run -c Release -- nabel-party`, BalanceTests/NabelHpMeasure.cs): the server's raid-start loadout
        //  (AutoBuffs + PcLoadout: Berserker PhysicalAttack 100, attack speed 0.92), the BalanceTests rotation at the boss (every usable
        //  skill each tick; v208: the Muse keeps Lovely Tempo up, then Finale / On the Stage on the original link: Finale 270 s + Stage 160 s,
        //  Stage blocks Finale while it cools down), boss AI / zones / stagger neutralised, no battlefield stacks, NabelBossDamageTakenRate 1;
        //  HP = the sustained average over 540 s x 120 s, every form alike (Nabel p2 within 0.03 %):
        //   1 Berserker solo 11,506 DPS -> 1,380,688 | 1 B + Muse 12,964 -> 1,555,685 | 2 B + Muse 25,764 -> 3,091,709 |
        //   3 B + Muse 38,564 -> 4,627,732 (four Berserkers without a buffer: 39,179 DPS = 118 s on that HP). Rounded to 1,000.
        //  v208 (user decisions 2026-11-19 "원본 값 그대로 (1.28배)" / "원작대로 160초"): re-measured after removing the Dawn x24 Muse
        //   awakening scale (v207 measured the Muse at Finale x8.68 for 35 s every 270 s, which made one form last 26..238 s) and with the
        //   harness Muse keeping Tempo up (before v208 she never cast it). v207 values were 2,594,000 / 5,171,000 / 7,749,000; solo unchanged.
        //  The battlefield weaken stacks (-5 % each, floor 50 %) apply on top in RaidSimulation.NabelStageHp; the prototype towers follow
        //  (ProtoTowerRules.TowerMaxHp = boss max HP x 110 / 7500). Replaces the old .18 / .20 / .22 x BossHp stage factors.
        //  Largest value 4,628,000 < 2^24: exact in float, far below int.MaxValue (RaidContentState / GameRoom_Raid int casts).
        //  v215 PC equipment round 2 (2026-11-19): re-measured with the Muse PC loadout (see BossHpByPartySize): 1 B + Muse 12,947.2 ->
        //   1,553,660 | 2 B + Muse 25,727.5 -> 3,087,300 | 3 B + Muse 38,507.8 -> 4,620,940 (solo unchanged 11,505.7). v208 values were
        //   1,556,000 / 3,092,000 / 4,628,000.
        //  2026-11-20 set options round 2 (16201 모든 속도 +15 %): re-measured (nabel-party, Nabel p1, x 120 s): solo 12,819.0 | 1 B + Muse
        //   14,194.3 | 2 B + Muse 28,218.0 | 3 B + Muse 42,241.7 DPS (Logs/set-options/r2-nabel-party.log). v215 values were 1,381,000 /
        //   1,554,000 / 3,087,000 / 4,621,000.
        //  2026-11-20 "스킬 값을 원작 %로 재구성": re-measured (nabel-party, Nabel p1, x 120 s; Logs/skill-damage/nabel-party.log):
        //   solo 187,174.8 | 1 B + Muse 204,410.2 | 2 B + Muse 407,387.5 | 3 B + Muse 610,364.8 per s (sim units = 1,000 points).
        //   Previous (Dawn unit) table: 1,538,000 / 1,703,000 / 3,386,000 / 5,069,000.
        //  2026-11-30 item [add *] stats + [add * speed] (user "장비의 추가 힘·지능·공격력도 원본처럼 넣어줘"): re-measured (nabel-party,
        //   Nabel p1, x 120 s): solo 323,882.5 | 1 B + Muse 287,203.5 | 2 B + Muse 567,698.9 | 3 B + Muse 852,640.2 per s (speed fix only:
        //   202,968.4 / 183,488.3 / 363,156.0 / 545,450.1). Previous table: 22,461,000 / 24,529,000 / 48,886,000 / 73,244,000.
        //  2026-11-30 original 3D hits (RaidPlayerAttackBoxes): re-measured (nabel-party live, Nabel p1, x 120 s;
        //   Logs/hit3d-20261130/after-nabel-party.log): solo 299,861.1 | 1 B + Muse 277,290.6 | 2 B + Muse 556,740.3 | 3 B + Muse 792,034.6
        //   per s. Previous table: 38,866,000 / 34,464,000 / 68,124,000 / 102,317,000.
        //  2026-12-11 reference loadout + passive speeds (see BossHpByPartySize): re-measured (nabel-party live, Nabel p1, x 120 s):
        //   solo 1,059,549.8 | 1 B + Muse 1,373,893.9 | 2 B + Muse 2,755,231.0 | 3 B + Muse 3,912,943.7 per s (loadout OFF, same harness:
        //   292,429.3 / 374,433.0 / 747,834.6 / 1,062,987.9). Previous table: 35,983,000 / 33,275,000 / 66,809,000 / 95,044,000.
        public static readonly float[] NabelFormHpByPartySize = { 127146000f, 164867000f, 330628000f, 469553000f };

        public static float NabelFormHp(int battlePartySize)
        {
            if (battlePartySize < 1 || battlePartySize > 4)
            {
                throw new ArgumentOutOfRangeException(nameof(battlePartySize));
            }

            return NabelFormHpByPartySize[battlePartySize - 1] * NabelPlaytimeScale;
        }

        // v209 no-buffer rule. USER DECISION 2026-11-19: "버퍼없이 들어가면 솔플만 가능. (1인 비율로 조장)", clarified by the choice
        //  "HP를 인원 × 1인 HP로": a battle party of N players with NO buffer gets N x the 1-player HP (each player faces a solo share), a
        //  party WITH a buffer keeps the v208 tables above ((N-1) Berserkers + 1 Muse reference). Bakal and Nabel alike; the prototype towers
        //  follow the boss max HP (ProtoTowerRules.TowerMaxHp). The roster is the one fixed at encounter entry (RaidSimulation.Jobs): a
        //  disconnect does not change it and never rescales the HP. N = 1 is the same either way (1 x the 1-player value).
        //  Values exceed 2^24 since the 11-30 re-measure (float rounding ~2): compute as N * table[0] * scale in this order everywhere.
        public static bool IsBuffer(CharacterJob job) => job == CharacterJob.Muse; // the only buffer job today; add new buffer jobs here
        public static bool HasBuffer(CharacterJob[] jobs, int battlePartySize)
        {
            if (jobs == null)
            {
                return false;
            }

            int n = Math.Min(jobs.Length, battlePartySize);

            for (int i = 0; i < n; i++)
            {
                if (IsBuffer(jobs[i]))
                {
                    return true;
                }
            }

            return false;
        }

        public static float BossHp(int battlePartySize, bool hasBuffer)
        {
            float table = BossHp(battlePartySize); // range check 1..4
            return hasBuffer ? table : battlePartySize * BossHpByPartySize[0] * BakalHpScale;
        }

        public static float NabelFormHp(int battlePartySize, bool hasBuffer)
        {
            float table = NabelFormHp(battlePartySize); // range check 1..4
            return hasBuffer ? table : battlePartySize * NabelFormHpByPartySize[0] * NabelPlaytimeScale;
        }
    }
}
