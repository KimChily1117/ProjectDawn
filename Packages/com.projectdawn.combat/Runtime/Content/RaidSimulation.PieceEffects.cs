#nullable disable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-11 (user: "다 원작 분석 데이터대로 수정해", after the equipment-option audit): the conditional speed / cool time / MP options of
    //  the Lv85 / Lv90 group-set pieces that RaidPcGroupSets.Generated.cs lists under PieceOptionDef.Unapplied.
    //  index Research/equip-options-20261211/INDEX.md). Units as in the item texts: [stat] speeds 0.1 %, [cooltime] /
    //  ("공격 시 = 타격당", a proc's [cooltime] starts when it fires) and each item's [basic explain] / [detail explain] text.
    //  Not applied here (reported): the element / critical / 힘·지능 parts of the same blocks, 테일백 러너 부츠, [equipment damage].
    public static class RaidPieceEffects
    {
        public static volatile bool Enabled = ReadEnabled();
        public static volatile bool ForceProc; // tests only: every % roll of this file succeeds (cool times still apply)

        static bool ReadEnabled()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_PIECE_EFFECTS") != "0";
            }
            catch
            {
                return true;
            }
        }

        // ---- pieces (ids = the project's group-set pieces; "<-" = the [import ability script] source file the block is read from)
        //  소울 번 슈즈 shoes/cloth/100250109.equ: [if] [set my state] 1 [my state] dash [cooltime] 60000 [then] myself [probability] 100
        //   [equipment duration] 60000 [stat] move speed + 100 [stat] cast speed + 250 ([stat] fire/light/water/dark attack + 20 미적용)
        //   [restore] mp % -1 0 -- "대쉬 시 MP 1%를 소모하여 60초동안 이동속도 10%, 캐스팅속도 25% ... (쿨타임 60초)"
        public const int SoulBurnShoes = 100250109, SoulBurnCoolMs = 60000, SoulBurnMs = 60000;
        public const float SoulBurnMove = .10f, SoulBurnCast = .25f, SoulBurnMp = .01f;
        //  피의 맹약 상의 <- jacket/harmor/100080138.equ: [if] [time] 500 1 500 [stat change] hp = % 100 [then] [restore] hp % -15 0;
        //   [if] [time] 500 1 500 [stat change] hp <= % 100 [then] [apply status in range] hp 100 80 attack speed + 7 140 /
        //   cast speed + 11 220 (physical / magical attack + 10 200 = 힘·지능 미적용) -- "HP 100% 일때 HP 15% 감소, HP 100%에서 1% 감소할 때마다
        //   ... 공격속도 0.7%, 캐스팅속도 1.1% 증가 (최대 ... 공격속도 14%, 캐스팅속도 22%)"
        public const int BloodPactCoat = 100050958, BloodPactEveryMs = 500, BloodPactMaxSteps = 20;
        public const float BloodPactHpLoss = .15f, BloodPactAttackPerStep = .007f, BloodPactCastPerStep = .011f;
        //  어둠의 칼날 어깨 <- shoulder/leather/100160086.equ: [if] [attack success] 1 [cooltime] 10000 [then] myself
        //   [equipment duration] 10000 [stat] attack speed + 150. The text says "30초동안 ... (쿨타임 10초)"; the data duration is 10000 ms
        //   -> the data value is used (both keep the buff up while attacking; they differ only after the last hit).
        public const int DarkBladeShoulder = 100150797, DarkBladeCoolMs = 10000, DarkBladeMs = 10000;
        public const float DarkBladeAttack = .15f;
        //  플레이트 윙아머 부츠 <- shoes/plate/100290065.equ: [if] [set my state] 1 [my state] dash|jump [cooltime] 5000 [then] myself
        //   [equipment duration] 5000 [appendage] 251 (80lv_epic_plate.apd [type] super armor); [if] [my appendage] 251 [time] 500 1 500
        //   [cooltime] 5000 [stat change] hp > % 0 [then] [equipment duration] 5000 [stat] attack / cast / move speed + 300 --
        //   "대쉬, 점프 상태일 때 5초동안 슈퍼아머 버프 발생 (쿨타임 5초), 해당 장비의 슈퍼아머 상태일 때 모든 속도 30% 증가"
        public const int WingArmorBoots = 100250801, WingArmorCoolMs = 5000, WingArmorMs = 5000, WingArmorEveryMs = 500;
        public const float WingArmorSpeed = .30f;
        //  정제된 망각의 마석 반지 ring/100320595.equ: [if] [event use skill] common -1 [cooltime] 90000 [then] [probability] 2 [duration] 500
        //   [specified remain skill cooltime change] [target case] all skill [level condition] > 0 [cooltime condition] > 0 [change value] % -100
        //   [appendage] 285 (dummy); [if] [event use skill] common -1 [cooltime] 20000 [not my appendage] 285 [then] [probability] 15 ...
        //   [target case] random skill ... % -100 -- "스킬 사용 시 15% 확률로 사용한 스킬 중 랜덤하게 1개 초기화(쿨타임 20초), 2% 확률로 사용한
        //   모든 스킬 초기화(쿨타임 90초)". PROJECT RULE (user 2026-12-02 "각성기 제외 유지"): awakenings are never reset (the data has no such
        //   exclusion -- reported). Basic attack / the dodge are not skills ([level condition] > 0).
        public const int OblivionRing = 100320595, OblivionAllCoolMs = 90000, OblivionAllPct = 2, OblivionBlockMs = 500, OblivionOneCoolMs = 20000, OblivionOnePct = 15;
        //  샛별의 숨소리 wrist/100312425.equ: [if] [time] 500 1 0 [equipment upgrade] upgrade = 0 ... [then] [unique stat by condition] 1
        //   move speed % 3 (+1 per 강화/증폭 up to 12 -> 15) -- "이동 속도 3% 증가". Group-set tokens carry no reinforcement -> 3 %.
        //   `%` = a percentage of the stat (as 로크 "equipment physical attack % 15" -> x1.15): move speed x1.03 (applied in RaidPcLoadout.Apply).
        public const int MorningStarBracelet = 100312425;
        public const float MorningStarMove = 1.03f;
        //  마나의 소용돌이 <- belt/plate/100240061.equ: [if] [time] 500 1 500 [stat change] mp >= % 70 [then] [appendage] 2512
        //   (skill data up `[all]` -1 `[all]` `[cooltime]` 0 % -10, [int data] 1 100 1), removed below 70 % --
        //   "MP 70% 이상일 때 스킬 쿨타임 10% 감소 (각성기 제외)"
        public const int ManaVortexBelt = 100200777, ManaVortexEveryMs = 500;
        public const float ManaVortexMp = .70f, ManaVortexCooldown = .90f;
        //  황천의 바람 신발 <- shoes/leather/100260110.equ: [if] [attack success] 1 [cooltime] 10000 [then] myself [equipment duration] 30000
        //   [appendage] 1006 (change status attack speed 150, move speed 150, 30000 ms, max overlap 1) -- "공격 시 30초동안 공격속도 15%,
        //   이동속도 15% 증가 (쿨타임 10초, 최대 1중첩)" (the 5 % element proc ap 1007 미적용)
        public const int UnderworldShoes = 100250794, UnderworldCoolMs = 10000, UnderworldMs = 30000;
        public const float UnderworldAttack = .15f, UnderworldMove = .15f;
        //  스펠 번 숄더 패드 shoulder/cloth/100150124.equ: [if] [attack success] 1 [cooltime] 100 [then] myself [probability] 100
        //   [equipment duration] 60000 [appendage] 250 (change status cast speed 20, move speed 20, 60000 ms, max overlap 6) and the same on
        //   [casting] 1; [if] [time] 10000 1 500 [cooltime] 10000 [then] [restore] mp % -1 0 -- "10초마다 MP 1% 감소, 공격 및 캐스팅 시
        //   60초동안 캐스팅 속도, 이동 속도 2% 증가 (최대 12% 증가. 쿨타임 0.1초)". Only the [attack success] trigger is used: which casts
        //   raise the [casting] event is 미확인. Each new stack renews the 60 s (per-stack expiry 미확인).
        public const int SpellBurnShoulder = 100150124, SpellBurnCoolMs = 100, SpellBurnMs = 60000, SpellBurnMaxStacks = 6, SpellBurnDrainEveryMs = 10000;
        public const float SpellBurnPerStack = .02f, SpellBurnDrain = .01f;
        //  마나 번 로브 jacket/cloth/100050203.equ: [if] [attack success] 1 [cooltime] 60000 [then] myself [probability] 100
        //   [equipment duration] 60000 [restore] mp % -1 0 [appendage] 276 (change status cast speed 150, magical critical hit 25, 60000 ms)
        //   -- "공격 및 캐스팅 시 MP 1%를 소모하여 60초동안 ... 캐스팅 속도 15% 증가 (쿨타임 60초)" (critical 미적용, [casting] trigger as above)
        public const int ManaBurnRobe = 100050203, ManaBurnCoolMs = 60000, ManaBurnMs = 60000;
        public const float ManaBurnCast = .15f, ManaBurnMp = .01f;
        //  스킬 MP 소모량: 마력의 계약 숄더 <- shoulder/harmor/100180124.equ and 마력의 폭풍우 <- jacket/plate/100090074.equ:
        //   [if] [time] 500 1 500 [then] myself [stat by condition] skill mp cost rate % 15 -- "스킬 MP 소모량 15% 증가"
        //   (PieceOptionDef.MpCost; every skill, awakenings too -- the text has no exclusion)

        // bits of Mask(): which of the pieces above the packed set wears
        public const int BitSoulBurn = 1, BitBloodPact = 2, BitDarkBlade = 4, BitWingArmor = 8, BitOblivion = 16, BitMorningStar = 32,
            BitManaVortex = 64, BitUnderworld = 128, BitSpellBurn = 256, BitManaBurn = 512;
        static readonly int[] MaskPieces =
        {
            SoulBurnShoes, BloodPactCoat, DarkBladeShoulder, WingArmorBoots, OblivionRing, MorningStarBracelet, ManaVortexBelt, UnderworldShoes,
            SpellBurnShoulder, ManaBurnRobe
        };

        // PlayerState.PieceFx slots (ticks unless noted)
        public const int SoulBurnReady = 0, SoulBurnUntil = 1, BloodPactSteps = 2 /* whole % of HP lost, 0..20 */, DarkBladeReady = 3, DarkBladeUntil = 4,
            WingArmorReady = 5, WingArmorUntil = 6, WingSpeedReady = 7, WingSpeedUntil = 8, OblivionAllReady = 9, OblivionOneReady = 10,
            OblivionBlockUntil = 11, ManaVortexOn = 12 /* 0 / 1 */, UnderworldReady = 13, UnderworldUntil = 14, SpellBurnReady = 15,
            SpellBurnUntil = 16, SpellBurnStacks = 17 /* count */, ManaBurnReady = 18, ManaBurnUntil = 19, SkillUsePending = 20 /* count */,
            OblivionCount = 21 /* resets so far (logs / tests) */, Slots = 22;

        static readonly ConcurrentDictionary<(int, RaidPcLoadout.EquippedParts), int> MaskCache = new ConcurrentDictionary<(int, RaidPcLoadout.EquippedParts), int>();
        static readonly ConcurrentDictionary<(int, RaidPcLoadout.EquippedParts), float> MpCostCache = new ConcurrentDictionary<(int, RaidPcLoadout.EquippedParts), float>();

        public static int Mask(int packedSet, RaidPcLoadout.EquippedParts parts = default)
        {
            if (!Enabled || packedSet == 0)
            {
                return 0;
            }

            int m;

            if (MaskCache.TryGetValue((packedSet, parts), out m))
            {
                return m;
            }

            var worn = RaidPcLoadout.WornPieces(packedSet, parts);

            for (int i = 0; i < MaskPieces.Length; i++)
            {
                if (worn.Contains(MaskPieces[i]))
                {
                    m |= 1 << i;
                }
            }

            MaskCache[(packedSet, parts)] = m;
            return m;
        }

        public static int Mask(PlayerState p) => p == null ? 0 : Mask(p.PcSetId, p.FarmGear.Parts);

        public static bool Has(PlayerState p, int bit) => (Mask(p) & bit) != 0;

        public static int[] Fx(PlayerState p)
        {
            if (p.PieceFx == null || p.PieceFx.Length != Slots)
            {
                p.PieceFx = new int[Slots];
            }

            return p.PieceFx;
        }

        // "스킬 MP 소모량 N % 증가" of the worn pieces: x PROD(1 + N / 100) (one such piece per armour group set in the data)
        public static float MpCostRate(int packedSet, RaidPcLoadout.EquippedParts parts = default)
        {
            if (!Enabled || packedSet == 0)
            {
                return 1f;
            }

            float r;

            if (MpCostCache.TryGetValue((packedSet, parts), out r))
            {
                return r;
            }

            r = 1f;

            foreach (int id in RaidPcLoadout.WornPieces(packedSet, parts))
            {
                var po = RaidPcLoadout.PieceOption(id);

                if (po?.MpCost != null)
                {
                    foreach (float v in po.MpCost)
                    {
                        r *= 1f + v / 100f;
                    }
                }
            }

            MpCostCache[(packedSet, parts)] = r;
            return r;
        }

        public static float MpCost(PlayerState p, float mp) => p == null
            ? mp
            : mp * MpCostRate(p.PcSetId, p.FarmGear.Parts) * (p.PcSetId != 0 ? RaidReferenceLoadout.Of(p.Job).MpCostRate : 1f); // 2026-12-11 x the reference loadout's "스킬 사용 시 MP 소모량 N % 감소" (creature artifact)

        // 마나의 소용돌이: the cool time a skill starts with while MP >= 70 % (the flag follows the 500 ms check); awakenings excluded (text)
        public static float CooldownRate(PlayerState p, SkillDef d)
        {
            if (p == null || d == null || d.Id == SkillId.Basic || !RaidCooldownOptions.Enabled || !Has(p, BitManaVortex))
            {
                return 1f;
            }

            if (d.Kind == SkillKind.Awakening || RaidAwakeningLink.TierOf(d) > 0)
            {
                return 1f;
            }

            return Fx(p)[ManaVortexOn] != 0 ? ManaVortexCooldown : 1f;
        }

        public static bool Awakening(SkillDef d) => d != null && (d.Kind == SkillKind.Awakening || RaidAwakeningLink.TierOf(d) > 0);
    }

    public partial class PlayerState
    {
        // 2026-12-11 group-set piece effects (RaidPieceEffects slots), deep-copied in Clone().
        //  `internal` on purpose: RaidSnapshotCodec serialises every PUBLIC field by reflection, and a new public field without a version
        //  gate breaks decoding of older snapshots (Fixtures v70-v74 throw "Raid collection limit"). To put it in the snapshot: make it
        //  public, bump RaidSnapshotCodec.Version and skip PlayerState.PieceFx below that version (the codec is another worker's file).
        //  Until then the buff timers live on the simulating process only (a restored snapshot starts them at 0).
        public int[] PieceFx = new int[RaidPieceEffects.Slots]; // snapshot v114 (RaidSnapshotCodec)
    }

    public partial class RaidSimulation
    {
        public float PieceAttackSpeedBonus(PlayerState p)
        {
            int m = RaidPieceEffects.Mask(p);

            if (m == 0)
            {
                return 0f;
            }

            var fx = RaidPieceEffects.Fx(p);
            float v = 0f;

            if ((m & RaidPieceEffects.BitBloodPact) != 0)
            {
                v += RaidPieceEffects.BloodPactAttackPerStep * fx[RaidPieceEffects.BloodPactSteps];
            }

            if ((m & RaidPieceEffects.BitDarkBlade) != 0 && TickIndex < fx[RaidPieceEffects.DarkBladeUntil])
            {
                v += RaidPieceEffects.DarkBladeAttack;
            }

            if ((m & RaidPieceEffects.BitWingArmor) != 0 && TickIndex < fx[RaidPieceEffects.WingSpeedUntil])
            {
                v += RaidPieceEffects.WingArmorSpeed;
            }

            if ((m & RaidPieceEffects.BitUnderworld) != 0 && TickIndex < fx[RaidPieceEffects.UnderworldUntil])
            {
                v += RaidPieceEffects.UnderworldAttack;
            }

            return v;
        }

        public float PieceCastSpeedBonus(PlayerState p)
        {
            int m = RaidPieceEffects.Mask(p);

            if (m == 0)
            {
                return 0f;
            }

            var fx = RaidPieceEffects.Fx(p);
            float v = 0f;

            if ((m & RaidPieceEffects.BitSoulBurn) != 0 && TickIndex < fx[RaidPieceEffects.SoulBurnUntil])
            {
                v += RaidPieceEffects.SoulBurnCast;
            }

            if ((m & RaidPieceEffects.BitBloodPact) != 0)
            {
                v += RaidPieceEffects.BloodPactCastPerStep * fx[RaidPieceEffects.BloodPactSteps];
            }

            if ((m & RaidPieceEffects.BitWingArmor) != 0 && TickIndex < fx[RaidPieceEffects.WingSpeedUntil])
            {
                v += RaidPieceEffects.WingArmorSpeed;
            }

            if ((m & RaidPieceEffects.BitSpellBurn) != 0 && TickIndex < fx[RaidPieceEffects.SpellBurnUntil])
            {
                v += RaidPieceEffects.SpellBurnPerStack * fx[RaidPieceEffects.SpellBurnStacks];
            }

            if ((m & RaidPieceEffects.BitManaBurn) != 0 && TickIndex < fx[RaidPieceEffects.ManaBurnUntil])
            {
                v += RaidPieceEffects.ManaBurnCast;
            }

            return v;
        }

        public float PieceMoveSpeedBonus(PlayerState p)
        {
            int m = RaidPieceEffects.Mask(p);

            if (m == 0)
            {
                return 0f;
            }

            var fx = RaidPieceEffects.Fx(p);
            float v = 0f;

            if ((m & RaidPieceEffects.BitSoulBurn) != 0 && TickIndex < fx[RaidPieceEffects.SoulBurnUntil])
            {
                v += RaidPieceEffects.SoulBurnMove;
            }

            if ((m & RaidPieceEffects.BitWingArmor) != 0 && TickIndex < fx[RaidPieceEffects.WingSpeedUntil])
            {
                v += RaidPieceEffects.WingArmorSpeed;
            }

            if ((m & RaidPieceEffects.BitUnderworld) != 0 && TickIndex < fx[RaidPieceEffects.UnderworldUntil])
            {
                v += RaidPieceEffects.UnderworldMove;
            }

            if ((m & RaidPieceEffects.BitSpellBurn) != 0 && TickIndex < fx[RaidPieceEffects.SpellBurnUntil])
            {
                v += RaidPieceEffects.SpellBurnPerStack * fx[RaidPieceEffects.SpellBurnStacks];
            }

            return v;
        }

        public bool PieceSuperArmor(PlayerState p) => p != null
            && RaidPieceEffects.Has(p, RaidPieceEffects.BitWingArmor)
            && TickIndex < RaidPieceEffects.Fx(p)[RaidPieceEffects.WingArmorUntil];

        // a skill's MP cost is paid (= the [event use skill] of the worn pieces; the basic attack and the dodge are not skills)
        void PieceSpendMp(PlayerState p, SkillDef def)
        {
            p.Mp -= RaidPieceEffects.MpCost(p, def.Mp);
            RaidCubes.Spend(p, def); // 2026-12-11 무색 큐브 조각 ([consume item] 3037), spent with the MP
            SetSkillsCast(p, def); // 2026-12-11 set equipment skills (RaidSimulation.SetSkills.cs)

            if (def.Id != SkillId.Basic && def.Id != SkillId.Dash && RaidPieceEffects.Has(p, RaidPieceEffects.BitOblivion))
            {
                RaidPieceEffects.Fx(p)[RaidPieceEffects.SkillUsePending]++;
            }
        }

        static void PieceDrainMp(PlayerState p, float fraction)
        {
            p.Mp = Mathf.Max(0f, p.Mp - p.MaxMp * fraction);
        }

        // per tick (ApplySetEffects): the state / time triggers
        void ApplyPieceEffects(PlayerState p)
        {
            int m = RaidPieceEffects.Mask(p);

            if (m == 0 || p.Hp <= 0f || p.Departed)
            {
                return;
            }

            var fx = RaidPieceEffects.Fx(p);
            bool jumping = p.JumpHeight > 0f || p.JumpVelocity > 0f;

            if ((m & RaidPieceEffects.BitSoulBurn) != 0 && p.Running && TickIndex >= fx[RaidPieceEffects.SoulBurnReady])
            {
                fx[RaidPieceEffects.SoulBurnReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.SoulBurnCoolMs);
                fx[RaidPieceEffects.SoulBurnUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.SoulBurnMs);
                PieceDrainMp(p, RaidPieceEffects.SoulBurnMp);
                Emit("PieceSoulBurn", p.Position, RaidPieceEffects.SoulBurnMs / 1000f, p.Id);
            }

            if ((m & RaidPieceEffects.BitBloodPact) != 0 && TickIndex % RaidSetEffects.Ticks(RaidPieceEffects.BloodPactEveryMs) == 0)
            {
                if (p.MaxHp > 0f && p.Hp >= p.MaxHp)
                {
                    p.Hp = p.MaxHp * (1f - RaidPieceEffects.BloodPactHpLoss); // [restore] hp % -15 at hp = 100 %
                }

                float lost = p.MaxHp > 0f ? (1f - p.Hp / p.MaxHp) * 100f : 0f;
                fx[RaidPieceEffects.BloodPactSteps] = Math.Max(0, Math.Min(RaidPieceEffects.BloodPactMaxSteps, (int)Math.Floor(lost + 1e-3f)));
            }

            if ((m & RaidPieceEffects.BitWingArmor) != 0)
            {
                if ((p.Running || jumping) && TickIndex >= fx[RaidPieceEffects.WingArmorReady])
                {
                    fx[RaidPieceEffects.WingArmorReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.WingArmorCoolMs);
                    fx[RaidPieceEffects.WingArmorUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.WingArmorMs);
                    Emit("PieceWingArmor", p.Position, RaidPieceEffects.WingArmorMs / 1000f, p.Id);
                }

                if (TickIndex % RaidSetEffects.Ticks(RaidPieceEffects.WingArmorEveryMs) == 0
                    && TickIndex < fx[RaidPieceEffects.WingArmorUntil]
                    && TickIndex >= fx[RaidPieceEffects.WingSpeedReady])
                {
                    fx[RaidPieceEffects.WingSpeedReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.WingArmorCoolMs);
                    fx[RaidPieceEffects.WingSpeedUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.WingArmorMs);
                }
            }

            if ((m & RaidPieceEffects.BitManaVortex) != 0 && TickIndex % RaidSetEffects.Ticks(RaidPieceEffects.ManaVortexEveryMs) == 0)
            {
                fx[RaidPieceEffects.ManaVortexOn] = p.MaxMp > 0f && p.Mp >= p.MaxMp * RaidPieceEffects.ManaVortexMp ? 1 : 0;
            }

            if ((m & RaidPieceEffects.BitSpellBurn) != 0)
            {
                if (fx[RaidPieceEffects.SpellBurnStacks] > 0 && TickIndex >= fx[RaidPieceEffects.SpellBurnUntil])
                {
                    fx[RaidPieceEffects.SpellBurnStacks] = 0;
                }

                // [if] [time] 10000 1 500 [cooltime] 10000: every 10 s, first after 10 s
                int every = RaidSetEffects.Ticks(RaidPieceEffects.SpellBurnDrainEveryMs);

                if (TickIndex > 0 && TickIndex % every == 0)
                {
                    PieceDrainMp(p, RaidPieceEffects.SpellBurnDrain);
                }
            }

            if ((m & RaidPieceEffects.BitOblivion) != 0 && fx[RaidPieceEffects.SkillUsePending] > 0)
            {
                fx[RaidPieceEffects.SkillUsePending] = 0;
                PieceOblivion(p, fx);
            }
        }

        // 정제된 망각의 마석 반지: the blocks in file order (2 % all, then 15 % one unless the 500 ms dummy 285 of the first is on)
        void PieceOblivion(PlayerState p, int[] fx)
        {
            if (TickIndex >= fx[RaidPieceEffects.OblivionAllReady]
                && (QaSetProcAlways || RaidPieceEffects.ForceProc || SetRoll(p, 40, 1) < RaidPieceEffects.OblivionAllPct))
            {
                fx[RaidPieceEffects.OblivionAllReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.OblivionAllCoolMs);
                fx[RaidPieceEffects.OblivionBlockUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.OblivionBlockMs);
                int n = 0;

                for (int i = 0; i < p.Cooldowns.Length; i++)
                {
                    if (PieceResettable(p, i))
                    {
                        p.Cooldowns[i] = 0f;
                        n++;
                    }
                }

                fx[RaidPieceEffects.OblivionCount] += n;
                Emit("PieceOblivionAll", p.Position, n, p.Id);
            }

            if (TickIndex >= fx[RaidPieceEffects.OblivionOneReady]
                && TickIndex >= fx[RaidPieceEffects.OblivionBlockUntil]
                && (QaSetProcAlways || RaidPieceEffects.ForceProc || SetRoll(p, 41, 2) < RaidPieceEffects.OblivionOnePct))
            {
                int n = 0;

                for (int i = 0; i < p.Cooldowns.Length; i++)
                {
                    if (PieceResettable(p, i))
                    {
                        n++;
                    }
                }

                if (n == 0)
                {
                    return; // nothing on cool time: the block changes nothing (its cool time is not spent -- 미확인, kept unspent)
                }

                fx[RaidPieceEffects.OblivionOneReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.OblivionOneCoolMs);
                int pick = SetRoll(p, 42, 3) * n / 100, k = 0;

                for (int i = 0; i < p.Cooldowns.Length; i++)
                {
                    if (!PieceResettable(p, i))
                    {
                        continue;
                    }

                    if (k++ == pick)
                    {
                        p.Cooldowns[i] = 0f;
                        fx[RaidPieceEffects.OblivionCount]++;
                        Emit("PieceOblivionOne", p.Position, i, p.Id);
                        break;
                    }
                }
            }
        }

        static bool PieceResettable(PlayerState p, int index)
        {
            if (index == (int)SkillId.Basic || index == (int)SkillId.Dash || p.Cooldowns[index] <= 0f || index >= SkillBook.Count)
            {
                return false;
            }

            var d = SkillBook.Get((SkillId)index, p.Job);
            return d != null && !RaidPieceEffects.Awakening(d);
        }

        // a hit of the wearer landed ([attack success] 1, per hit -- user 2026-11-20)
        public void PieceOnAttackSuccess(PlayerState p)
        {
            int m = RaidPieceEffects.Mask(p);

            if (m == 0)
            {
                return;
            }

            var fx = RaidPieceEffects.Fx(p);

            if ((m & RaidPieceEffects.BitDarkBlade) != 0 && TickIndex >= fx[RaidPieceEffects.DarkBladeReady])
            {
                fx[RaidPieceEffects.DarkBladeReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.DarkBladeCoolMs);
                fx[RaidPieceEffects.DarkBladeUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.DarkBladeMs);
            }

            if ((m & RaidPieceEffects.BitUnderworld) != 0 && TickIndex >= fx[RaidPieceEffects.UnderworldReady])
            {
                fx[RaidPieceEffects.UnderworldReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.UnderworldCoolMs);
                fx[RaidPieceEffects.UnderworldUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.UnderworldMs);
            }

            if ((m & RaidPieceEffects.BitSpellBurn) != 0 && TickIndex >= fx[RaidPieceEffects.SpellBurnReady])
            {
                fx[RaidPieceEffects.SpellBurnReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.SpellBurnCoolMs);
                fx[RaidPieceEffects.SpellBurnUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.SpellBurnMs);
                fx[RaidPieceEffects.SpellBurnStacks] = Math.Min(RaidPieceEffects.SpellBurnMaxStacks, fx[RaidPieceEffects.SpellBurnStacks] + 1);
            }

            if ((m & RaidPieceEffects.BitManaBurn) != 0 && TickIndex >= fx[RaidPieceEffects.ManaBurnReady])
            {
                fx[RaidPieceEffects.ManaBurnReady] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.ManaBurnCoolMs);
                fx[RaidPieceEffects.ManaBurnUntil] = TickIndex + RaidSetEffects.Ticks(RaidPieceEffects.ManaBurnMs);
                PieceDrainMp(p, RaidPieceEffects.ManaBurnMp);
            }
        }
    }
}
