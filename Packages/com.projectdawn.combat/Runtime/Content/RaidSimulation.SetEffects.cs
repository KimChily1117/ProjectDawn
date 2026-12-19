#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 set options (user: "이제 세트옵션들 넣어보자"; report Research/SET-OPTIONS-20261120.md). Only parts whose original data AND
    //  meaning are known are switched on; every part that still needs an engine rule the user has not confirmed is kept OFF here
    //  (flags below, "미확인") -- no numbers are made up for them.
    //  Sources: equipment/character/partset2/set_item_11599.equ, set_item_11469.equ + the five 자연의 수호자 pieces,
    //  equipment/character/swordman/weapon/hsword/101030517.equ, archer/weapon/sbow/117000093.equ, appendage/equipment/anton/*.apd
    //  (dumps: Research/equipment-sets-20261119/explained/).
    public static class RaidSetEffects
    {
        public const int Wesley = 11599, NatureGuardian = 11469, IkiHelpers = 85000;
        // ---- 웨슬리의 전술 5-set: [if] [attack success] 1 [cooltime] 30000 [then] [target] party 500 [probability] 5
        //       [equipment duration] 20000 [buff] superarmor [stat] attack speed + 200 / move speed + 200 / cast speed + 200 (0.1 % units)
        //       text: "공격 시 5% 확률로 20초동안 500px 범위 내에 있는 파티원에게 슈퍼아머 버프 ... (쿨타임 30초)"
        public const int WesleyChancePct = 5, WesleyCooltimeMs = 30000, WesleyDurationMs = 20000;
        public const float WesleyRangePx = 500f, WesleyAttackSpeed = .20f, WesleyMoveSpeed = .20f, WesleyCastSpeed = .20f; // [stat] cast speed + 200
                                                                                                                           // ---- 자연의 수호자 pieces: each [if] [attack success] 1 [cooltime] 500 [then] enemy -1 [probability] 5 [passive object] po and
                                                                                                                           //       [if] [attack success] 1 [cooltime] 15000 [then] all enemy 400 [probability] 5 [passive object] po (texts: "공격 시 5% 확률로 ...
                                                                                                                           //       (쿨타임 0.5초)", "공격 시 5% 확률로 400px 범위내에 있는 모든 적에게 ... (쿨타임 15초)")
        public struct Proc
        {
            public int Piece, Po;
            public string Name;
            public int CooltimeMs;
            public bool AllEnemies;
        }
        public static readonly Proc[] NatureProcs = {
   new Proc { Piece = 100070158, Po = 48610, Name = "콜 라이트닝", CooltimeMs = 500 }, new Proc
   {
       Piece = 100070158,
       Po = 48610,
       Name = "콜 라이트닝",
       CooltimeMs = 15000,
       AllEnemies = true
   },
   new Proc { Piece = 100220137, Po = 48614, Name = "아이스 블라스터", CooltimeMs = 500 }, new Proc
   {
       Piece = 100220137,
       Po = 48614,
       Name = "아이스 블라스터",
       CooltimeMs = 15000,
       AllEnemies = true
   },
   new Proc { Piece = 100120151, Po = 48620, Name = "볼케이노", CooltimeMs = 500 }, new Proc
   {
       Piece = 100120151,
       Po = 48620,
       Name = "볼케이노",
       CooltimeMs = 15000,
       AllEnemies = true
   },
   new Proc { Piece = 100170142, Po = 48602, Name = "블랙 스웜", CooltimeMs = 500 }, new Proc
   {
       Piece = 100170142,
       Po = 48602,
       Name = "블랙 스웜",
       CooltimeMs = 15000,
       AllEnemies = true
   },
   new Proc { Piece = 100270134, Po = 48612, Name = "허리케인", CooltimeMs = 500 }, new Proc
   {
       Piece = 100270134,
       Po = 48612,
       Name = "허리케인",
       CooltimeMs = 15000,
       AllEnemies = true
   },
  };
        public const int NatureChancePct = 5;
        public const float NatureAllRangePx = 400f;
        // proc trigger slots on PlayerState.SetProcReady: 0..9 = NatureProcs, 10 = 웨슬리
        public const int ProcSlots = 11, WesleySlot = 10;
        // 미확인 (OFF): the summoned spells' placement ([passive object] args, ENGINE-Q8 Q5), their damage in this project's units
        //  ([absolute damage] 43,000~300,000 is a fixed number in the original's damage units, ENGINE-Q8 Q1; the conversion to the
        //  simulation's balance units is a user decision) and so the 5-set "시전 시 10초" bonuses (they test the spell object within 500 px).
        // round 2 (user 2026-11-20 "공격 시 = 타격당, 소환 위치 = 맞은 적 위치"): the spell objects are sim objects at the hit enemy. Their
        //  damage stays OFF: the user's conversion rule ("원작 스킬 비율로 맞춤") was measured and the ratios disagree by x10 (report round 2)
        // 2026-11-20 "스킬 값을 원작 %로 재구성": the simulation's damage unit is now the original damage number, so [absolute damage] enters
        //  [damage] 0 -> the stat part = weapon attack x (1 + 0.01 x [damage bonus]) x (1 + stat / 250) = (1 + bonus / 100) x AttackTerm,
        //  미확인 (0 here). Hit times / boxes: the objects' .act [ATTACKRECT] RESET frames on their BASE ANI [ATTACK BOX] frames (Spells below).
        public static bool NatureSpellObjects = true, NatureSpellDamage = true;

        // one damaging object of a spell: po, absolute damage, damage bonus, hit times (ms from the spell's spawn), box (source px: x0 x1 y0 y1),
        //  x speed px/s from a time (windstrike_last [SET SPEED] 400 from its frame 1 = 80 ms after its own spawn at 880 ms)
        public struct SpellHit
        {
            public int Po;
            public float Absolute, Bonus;
            public int[] Ms;
            public float X0, X1, Y0, Y1, SpeedPx, MoveFromMs;
        }
        public static readonly SpellHit[] Spells = {
   // 48610 power_beam2 -> 48611 echeverralightning2 at 240 + 650 ms: DarkSteelLightning.ani attack frames 0-4 (no reset) -> one hit
   //  (EcheverraLightning2.atk [absolute damage] 300000 [damage bonus] 100); box = union of its [ATTACK BOX]es
   new SpellHit { Po = 48610, Absolute = 300000f, Bonus = 100f, Ms = new[] { 890 }, X0 = -81f, X1 = 74f, Y0 = -55f, Y1 = 45f },
   // 48614 aquajello_ice: aquajello_skill2_bottom.ani (300, then 60 ms frames) attack frames 4-28, [ATTACKRECT] RESET at 4/8/../28 ->
   //  7 hits at 480 .. 1920 ms (aquajello_ice.atk 43000 / 100). The child 10575 (ice pillar) has no attack info here (not hit).
   new SpellHit
   {
       Po = 48614,
       Absolute = 43000f,
       Bonus = 100f,
       Ms = new[] { 480, 720, 960, 1200, 1440, 1680, 1920 },
       X0 = -75f,
       X1 = 83f,
       Y0 = -20f,
       Y1 = 19f
   },
   // 48620 Fire_Exp_item -> 48621 fire_gisellefloor_item at 1200 ms: explode_D.ani attack frames 1-4 (frame 1 starts at 1 ms, no reset)
   //  -> one hit (Fire_Exp_attack_item.atk 300000 / 100)
   new SpellHit { Po = 48620, Absolute = 300000f, Bonus = 100f, Ms = new[] { 1201 }, X0 = -84f, X1 = 83f, Y0 = -25f, Y1 = 25f },
   // 48602 darkness: Darkness.ani (300, 600, 300 ..) attack frames 1-9, RESET at 2/4/6/8 -> hits at 300 / 900 / 1500 / 2100 / 2700 ms
   //  (Darkness.atk 60000 / 100)
   new SpellHit
   {
       Po = 48602,
       Absolute = 60000f,
       Bonus = 100f,
       Ms = new[] { 300, 900, 1500, 2100, 2700 },
       X0 = -79f,
       X1 = 81f,
       Y0 = -10f,
       Y1 = 70f
   },
   // 48612 windstrike_start (windstrike_start.atk: [damage] 0, no absolute -> no damage) -> 48613 windstrike_last at 880 ms:
   //  windstrike_last.ani (80 ms frames) attack frames 0-11, RESET at 0/3/6/9 -> 880 / 1120 / 1360 / 1600 ms (windstrike_last.atk 75000 / 100)
   new SpellHit
   {
       Po = 48612,
       Absolute = 75000f,
       Bonus = 100f,
       Ms = new[] { 880, 1120, 1360, 1600 },
       X0 = -85f,
       X1 = 73f,
       Y0 = -16f,
       Y1 = 16f,
       SpeedPx = 400f,
       MoveFromMs = 960f
   },
  };

        // object chains (ms, from the .act triggers / ANI DELAYs, dump Research/equipment-sets-20261119/dumps/*larmor__action*):
        //  48610 power_beam2: frame 3 (240) + [DELAY DO BEHAVIOR] 650 -> 48611 DarkSteelLightning (DESTROY at its frame 6 = 600) => 1490
        //  48614 aquajello_ice: child 10575 at frame 0 (pos 0 5 0, destroyed at its frame 14 = 2310), self DESTROY at frame 44 = 2880
        //  48620 Fire_Exp_item: frame 4 (1200) [SHAKING] 5 300 + 48621 (destroyed at its frame 13 = 1201), self DESTROY at frame 10 = 3600
        //  48602 darkness: [time limite] 6000 (Darkness.ani has no image; the look is three .ptl particles -- not imported)
        //  48612 windstrike_start: ends with its ANI (1150), frame 11 (880) -> 48613 windstrike_last (ends with its ANI 1150, [SET SPEED] x 400,
        //   y legacyRandom(-25, 25) px/s from frame 1 = 80)
        public static int ObjectLifeMs(int po) => po == 48610
            ? 1490
            : po == 48614 ? 2880 : po == 48620 ? 3600 : po == 48602 ? 6000 : po == 48612 ? 2030 : 0;
        public const int HurricaneStartMs = 1150, ObjectSlots = 12, ObjectStride = 7; // per fighter ring: po, x, y, room, start tick, facing, y speed
                                                                                      // 11469 5-set: [if] [time] 100 1 100 [not my appendage] 337 [cooltime] 10000 [check area in object] summon passive object 48612 500 < self
                                                                                      //  [then] 10 s [stat] attack speed + 200 / move speed + 200 / cast speed + 250 (허리케인). The other four spells give element grant +
                                                                                      //  element strength 50 -- OFF (user 2026-11-20: element system "나중에").
        public const float HurricaneRangePx = 500f, HurricaneAttackSpeed = .20f, HurricaneMoveSpeed = .20f, HurricaneCastSpeed = .25f;
        public const int HurricaneMs = 10000, HurricaneCooltimeMs = 10000;
        // ---- 구원의 이기 (101030517 / 117000093) + 이기의 조력자 5 parts (project set 85000; the weapon checks [any body equipped]):
        //  gauge ap 402: [appendage control] gauge int 6 402 <max 100> <gain> 0 <loss> 5000 -- with 쿠로 (100300213) gain 6 (else 3), with
        //  마테카 (100312096) loss 0 (else 10; text "5초동안 게이지 흡수가 없을 경우 에너지 10 감소"); [string data] ... `attack success` = the
        //  absorb event; [float data] 1 20 40 60 80 100 = the six particle effect steps (Anton_Epic/1..6).
        //  open: [if] [cooltime] 30000 ... [gauge appendage state] 402 = 100 [use command] 1 [then] [equipment duration] 20000 (30000 with 쿠로)
        //  remove 402, appendage 403 (accumulate) + 407 (ani set appendage: swordman lswd -> variation 45 0) + with 쿠로 408 (super armor).
        public const int IkiGaugeMax = 100,
            IkiGainBase = 3,
            IkiGainKuro = 6,
            IkiLossBase = 10,
            IkiLossMs = 5000,
            IkiCooltimeMs = 30000,
            IkiOpenMs = 20000,
            IkiOpenKuroMs = 30000;
        public const int Kuro = 100300213, Mateka = 100312096, Nerbe = 100321955, Rok = 100343176, Agnes = 100352107;
        public static readonly float[] IkiParticleSteps = { 1, 20, 40, 60, 80, 100 };
        //  로크: [stat by parameter] equipment physical attack % 15 / equipment magical attack % 15 (the weapon's own attack, RaidPcLoadout)
        public const float IkiRokWeaponAttack = .15f;
        //  미확인 (OFF): the open's "최종 데미지" (the weapon replaces its 35 / 55 % option by 62 / 86 / 82.25 / 109.25 % = x1.2 / x1.35 of it;
        //  how that combines with the other final-damage options is not confirmed -- ENGINE-Q8 Q3) and the end release (ap 403: 10 % of the
        //  accumulated damage, cap 3,000,000 in original damage units, po 120566 ExplosionObject -- given / taken and the object's damage use
        //  are not confirmed).
        // round 2 (coordinator default 2026-11-20): the open's x1.35 multiplies the current damage; how it stacks with other final-damage options
        //  (only 11126 1.5 % is applied, not on this set) stays 미확인. The release stays OFF (needs the damage unit conversion).
        // 2026-11-20 (damage unit = original): release ON. ap 403 accumulate damage: d0 1000 x .0001 = 10 %, d1 cap 3,000,000 (engine
        //  [ATTACK BOX] -390 -130 . 780 260 at frame 4 = 320 ms; ExplosionObject.atk has no damage number -- the native create argument is the
        //  accumulated value). Which damage accumulates and how the object uses it are engine-미확인; the weapon text decides here:
        //  "개방시간이 끝나면 개방시간동안 적에게 준 총 데미지의 10% 만큼의 방출데미지" -> 10 % of the damage the wearer dealt during the open,
        //  as a fixed number (no attack term), at the wearer's position when the open ends (placement 미확인).
        public static bool IkiOpenDamage = true, IkiRelease = true;
        public const float IkiAccumRate = .10f, IkiAccumCap = 3000000f / RaidSkillRates.OriginalPerSim;
        public const int IkiReleaseMs = 320; // cap 3,000,000 points (the weapon text says "최대 3000": thousands)
        public const float IkiReleaseX = 390f, IkiReleaseY = 130f;
        public const float IkiOpenDamageRate = 2.0925f / 1.55f; // all five helpers worn: 109.25 % / 55 % (only used when IkiOpenDamage)
                                                                // Berserker look while open: ap 407 [swordman] `45` `0` (lswd) -- the archer has no row, so the Muse keeps her bow
        public const string IkiOpenWeaponLook = "lswd:4500";

        public static bool Worn(PlayerState p, int piece) => p != null
            && (p.FarmGear.Parts.Contains(piece) || RaidPcLoadout.WornPieces(p.PcSetId, p.FarmGear.Parts).Contains(piece)); // 2026-11-30 group sets replace pieces
        public static bool IkiActive(PlayerState p) => p != null
            && RaidPcLoadout.TierWorn(p, IkiHelpers, 0);

        // any 자연의 수호자 armour piece: its two procs are the piece's own options, not a set tier
        public static bool NatureWorn(PlayerState p)
        {
            if (p == null) return false;
            if (RaidPcLoadout.EffectSet(p) == NatureGuardian) return true;
            foreach (var proc in NatureProcs)
                if (p.FarmGear.Parts.Contains(proc.Piece)) return true;
            return false;
        }

        public static int IkiGain(PlayerState p) => Worn(p, Kuro) ? IkiGainKuro : IkiGainBase;

        public static int IkiLoss(PlayerState p) => Worn(p, Mateka) ? 0 : IkiLossBase;

        public static int IkiOpenTicks(PlayerState p) => (int)Math.Round((Worn(p, Kuro)
            ? IkiOpenKuroMs
            : IkiOpenMs) / 1000f / RaidSimulation.FixedStep);

        public static bool IkiOpen(PlayerState p, int tick) => p != null && tick < p.IkiOpenUntil;

        public static bool IkiSuperArmor(PlayerState p, int tick) => IkiOpen(p, tick) && Worn(p, Kuro);

        public static int IkiParticleStep(int gauge)
        {
            int k = -1;

            for (int i = 0; i < IkiParticleSteps.Length; i++)
            {
                if (gauge >= IkiParticleSteps[i])
                {
                    k = i;
                }
            }

            return k;
        }

        public static int Ticks(int ms) => (int)Math.Round(ms / 1000f / RaidSimulation.FixedStep);
        // ---- 115 set-point tier effects (16201 모든 속도 +15 %, 16208 모든 속도 +5 % / 범위 +5 % / 낙뢰, 16211 [무리의 조력자] 파티 모든 속도
        //  +10 %): the tier text is etc/115lvability/equipmentsetpointtable/<set>/15.etc (2100..2440 points, "set2200"); how many points
        //  eleven epic pieces give needs the item -> setpointinfo.cos [group] mapping, which is not in the item data (미확인, OFF).
        // round 2 (user 2026-11-20 "에픽 11부위 = 에픽 단계(15.etc)"): ON
        public static bool SetPointTiers = true;

        //  16201/epic.etc: [stat by condition] attack / cast / move speed + 150; 16208/epic.etc: + 50 each and [skill data up] all [skill scale data] 0 % 5
        //  (text "모든 스킬 범위 +5%"); 16211/epic.etc [buff option] (buffer, party > 1): appendage 42514 Buff_All_Speed_Epic.apd = change status
        //  attack / move / cast speed + 100.0 to the party ("[무리의 조력자] 모든 속도 +10%", max 1 overlap)
        //  2026-12-01: + 16204/epic.etc [unique stat by condition] attack / cast / move speed + 100 while ap 41864 (용왕의 불꽃, i.e. outside the
        //  여의주 command, which is not implemented) -> 모든 속도 +10 %
        public static float TierAllSpeedPercent(int set) => !SetPointTiers
            ? 0f
            : set == 16201 ? 15f : set == 16208 ? 5f : set == 16204 ? 10f : set == 16202 ? 15f : 0f; // 2026-12-11 + 16202 실키 ap 41596 (Set16202.cs)

        public static float TierRange(int set) => SetPointTiers && set == 16208 ? 1.05f : 1f;
        public const float PackHelperSpeed = .10f;
        // ---- 2026-12-01 set options round 3 (user: "셋트의 옵션들 구현", "나무위키 대조하면서 적용", "셋트마다 딜 상승량"; report
        //  [skill bonus rate] = "최종 데미지 %" (Namuwiki 던전앤파이터/데미지 계산 공식 4.8: 스킬 공격력 % 증가 was renamed 최종 데미지 % 증가 in
        //  2024; rate = product of (1 + x)). USER DECISION 2026-12-01 "그대로 곱하고 HP는 유지": applied ABSOLUTE,
        //  rate = (100 + x) / 100 (16201 x4.942, 16205 x3.585); boss HP tables unchanged (raids get shorter; playtimes re-measured later). The per-piece [skill bonus rate] (coat 56.1 / shoulder 71.7 / ... / magic stone 35.3) is the same
        //  on every 115 set and cancels in this ratio. Not applied: [equipment damage] 76670 (= 공격력 증가 +7667.0 %, Namuwiki 4.3; the same on
        //  every set, formula unpublished), [combat specific info] (every set 394.2 / 7667 -- a uniform copy) and [combat info] (simulator /
        //  equipment-score inputs, e.g. 16211 14.4 = ap 41574's solo value, 16210 30, 16206 element 33 / level-range rates).
        //  (before the decision it was relative to 16201 = 1). Lv85 / Lv90 sets have no set points (x1). The per-piece values are NOT multiplied in
        //  (they would add another ~x90 for every 115 set; kept out, reported).
        public static bool SetPointDamage = true;
        public const float SetPointReference = 394.2f;

        public static float SetPointSkillBonus(int set)
        {
            switch (set)
            {
                case 16201:
                    return 394.2f;
                case 16202:
                    return 326.3f;
                case 16203:
                    return 336.8f;
                case 16204:
                    return 379.2f;
                case 16205:
                    return 258.5f;
                case 16206:
                    return 302.0f;
                case 16207:
                    return 301.0f;
                case 16208:
                    return 369.6f;
                case 16209:
                    return 369.6f;
                case 16210:
                    return 306.7f;
                case 16211:
                    return 323.7f;
                case 16212:
                    return 313.5f;
                default:
                    return 0f;
            }
        }

        //  USER DECISION 2026-12-01 "부위별 최종 데미지도 넣기": every 115 piece's own [skill bonus rate] (live .equ; the same on all twelve sets:
        //  coat / pants / belt / wrist 56.1, shoulder 71.7, shoes 66.5, amulet / ring / support / earring 45.7, magic stone 35.3) multiplies too
        //  (Namuwiki 4.8 product) -> the 11 slots together x103.498. The 115 weapon's own option is not included (weapon options not imported).
        public static float PieceFinalRate(string slot)
        {
            switch (slot)
            {
                case "coat":
                case "pants":
                case "belt":
                case "wrist":
                    return 1.561f;
                case "shoulder":
                    return 1.717f;
                case "shoes":
                    return 1.665f;
                case "amulet":
                case "ring":
                case "support":
                case "earring":
                    return 1.457f;
                case "magicstone":
                    return 1.353f;
                default:
                    return 1f;
            }
        }
        public static readonly string[] AllSlots =
        {
            "coat",
            "shoulder",
            "pants",
            "belt",
            "shoes",
            "amulet",
            "wrist",
            "ring",
            "support",
            "magicstone",
            "earring"
        };
        public static readonly float AllPiecesRate = AllPiecesProduct();

        static float AllPiecesProduct()
        {
            float r = 1f;

            foreach (var sl in AllSlots)
            {
                r *= PieceFinalRate(sl);
            }

            return r;
        }
        //  PROJECT RULE -- USER DECISION 2026-12-01 "115제를 기준으로 다른 에픽들도 맞춰주면 될 것 같아. 원작 값을 기반으로 밸런스는 우리 프로젝트에
        //  맞춰야 함": the Lv85 / Lv90 epics keep every original option (their own final damage %, procs, 로크 x1.15 ...) and their order, plus ONE
        //  normalization per tier anchored on the 115 band (not original data):
        //   * slot rule (Lv85 group, Lv90 group, and the slots of a Lv85 full token): every one of the 11 slots counts the 115 piece value of
        //     that slot, whatever piece fills it (a group set replaces 115 pieces slot for slot) -> all outfits x AllPiecesRate;
        //   * Lv85 full epic tokens (11469 + 11126, 85000 이기, 11599 웨슬리; no set points): x (1 + mean 115 epic set point / 100) =
        //     (100 + 331.76) / 100 (the twelve 15.etc values averaged), so their average sits on the 115 average;
        //   * a group set worn on a 115 base keeps that base's set point (decision 3).
        public const float Lv85FullSetPointAnchor = 331.758f; // (394.2+326.3+336.8+379.2+258.5+302.0+301.0+369.6+369.6+306.7+323.7+313.5) / 12
                                                              //  USER DECISION 2026-12-01 (later): the anchor is instead chosen so the STRONGEST Lv85 full set (11469 + 11126) equals the default
                                                              //  16201 under the default rotation (BalanceTests set-dps, solo Berserker, mean of Nabel p1 / Bakal p1): with the mean-set-point anchor
                                                              //  11469 measured 1.5667 / 1.6753 x 16201 -> divide by their mean 1.6210. The same factor scales 85000 / 11599, so the Lv85 order and
                                                              //  differences stay original. Re-derive when the default rotation or 11469's options change.
        public const float Lv85StrongestOverDefault = 1.6210f;

        public static float TierAnchorRate(RaidPcLoadout.SetDef baseSet) => baseSet != null
            && baseSet.Level < 115
            && SetPointSkillBonus(baseSet.Id) <= 0f
            ? (100f + Lv85FullSetPointAnchor) / 100f / Lv85StrongestOverDefault
            : 1f;

        public static float SetPointRate(int baseSet)
        {
            float v = SetPointSkillBonus(baseSet);
            return SetPointDamage && v > 0f ? (100f + v) / 100f : 1f;
        }
        //  16206/epic.etc: [if] [time] 500 1 0 [stat change] hp > 0 [then] [stat by condition] `skill attack bonus rate` `%` 3 -> 최종 데미지 +3 %
        //  (its [special object damage rate] 13.5 has no object of ours to act on)
        public const int Serendipity = 16206, Charge = 16207, PackGuide = 16211, CorruptSeven = 12592, ThunderTaerin = 12630;
        public const float SerendipityFinal = 1.03f;

        public static float TierFinalRate(int effectSet) => SetPointTiers && effectSet == Serendipity ? SerendipityFinal : 1f;
        //  16211 solo (party count = 1): ap 41574 single_skill_bonus_rate_1.apd `skill attack bonus rate` 14.4 and ap 41608 all_speed_5.apd attack /
        //  move / cast speed + 200 (0.1 %), physical / magical damage reduce percent 10 (Namuwiki: "싱글 플레이 시 ... 추가적인 최종 데미지 효과")
        public const float PackSoloFinal = 1.144f, PackSoloSpeed = .20f, PackSoloTaken = .90f;

        public static bool PackSolo(RaidSimulation s, PlayerState p) => SetPointTiers
            && s != null
            && p != null
            && s.Players.Count == 1
            && RaidPcLoadout.EffectSet(p) == PackGuide;

        //  16207 [리미터 해제]: ap 41532 awaken_skill_damage_eqic.apd `skill attack bonus rate` Lv50 / 85 / 100 = 10 / 50 / 60 %, ap 42521 / 42519 /
        //  42522 `skill data up` cooltime % -70 / -50 / -60 (a buffer in a party gets no cool time cut -- no buffer can wear 16207 here).
        //  Awakening level = SkillDef.Tier 1 / 2 / 3 (Kind Awakening); a skill without a tier gets nothing (미확인 for those).
        //  Not applied: the awakening link release (no link in this project), [한계에 다다른 에너지] 452,250 % object and [에너지 충전] shields.
        static int AwakeningTier(SkillDef d) => RaidAwakeningLink.TierOf(d); // 2026-12-02 r2: the generated Dark Templar / Elementalist / Nen Master awakenings (Kind Active, Tier 0) get their tier from the job list ([awakening] n)
        public static float SkillDamageRate(PlayerState p, SkillDef d)
        {
            if (!SetPointTiers || RaidPcLoadout.EffectSet(p) != Charge)
            {
                return 1f;
            }

            int t = AwakeningTier(d);
            return t == 1 ? 1.10f : t == 2 ? 1.50f : t == 3 ? 1.60f : 1f;
        }
        // 2026-12-02 QA only (--qa-muse-awakening-test, Run-Nabel4Trace.ps1 -QaMuseAwakening): PROJECT_DAWN_QA_AWK_CD_SCALE=<0<x<=1> multiplies every awakening's own cool time (server AND client sim read it); unset = 1, no effect
        public static readonly float QaAwkCdScale = ReadQaAwkCdScale();

        static float ReadQaAwkCdScale()
        {
            try
            {
                string v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_AWK_CD_SCALE");
                float f;
                return !string.IsNullOrWhiteSpace(v)
                    && float.TryParse(
                        v.Trim(),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out f)
                    && f > 0f
                    && f <= 1f
                    ? f
                    : 1f;
            }
            catch
            {
                return 1f;
            }
        }

        public static float SkillCooldownRate(PlayerState p, SkillDef d)
        {
            //  their product (item options, set tiers, piece options, 16205 정화 / 타락 / 서약), not on each one
            float equipment = Math.Max(
                RaidCooldownOptions.AwakeningCap,
                RaidCooldownOptions.Factor(p, d) * SetCooldownRate(p, d) * RaidPieceEffects.CooldownRate(p, d) * RaidHolyUnholy.CooldownRate(p, d) * RaidSetSkills.Cooldown(p, d));
            return equipment * (QaAwkCdScale != 1f
                && d != null
                && (d.Kind == SkillKind.Awakening || AwakeningTier(d) > 0)
                ? QaAwkCdScale
                : 1f) * HismarBerserkRules.CooldownRate(p); // RaidPieceEffects.CooldownRate (2026-12-11 마나의 소용돌이 belt) is in `equipment`
        }

        public static float SetCooldownRate(PlayerState p, SkillDef d)
        {
            if (!SetPointTiers || RaidPcLoadout.EffectSet(p) != Charge)
            {
                return 1f;
            }

            int t = AwakeningTier(d);
            return t == 1 ? .30f : t == 2 ? .50f : t == 3 ? .40f : 1f;
        }

        //  Lv90 group set options the importer leaves out (Tools/ImportGroupSets.py reads only top-level speeds):
        //  set_item_12630.equ 3-set [if] [time] 500 1 500 [then] [stat by condition] attack speed + 70 / move speed + 70 / cast speed + 100
        //  ("장착 시 이동속도 +7%, 공격속도 +7%, 캐스팅속도 +10% 증가"); set_item_12592.equ 5-set [if] hp > 0 [cooltime] 10000 [then] appendage 908
        //  ("상시 슈퍼아머 발생"). Not applied: 12592's party [restore] hp -7 every 60 s (unit 미확인).
        public static void GroupExtraSpeed(int groupSet, ref float attack, ref float move, ref float cast)
        {
            if (groupSet == ThunderTaerin)
            {
                attack += 7f;
                move += 7f;
                cast += 10f;
            }
        }
        //  16204 [용왕의 승천]: RaidSimulation.Elements.cs BlueDragon (the strike fields of 16208 are reused: one set, never both)
        public const int DragonKing = 16204, BlueDragonCoolMs = 10000, BlueDragonHits = 4, BlueDragonEveryMs = 200, BlueDragonLifeMs = 1000;
        public const float BlueDragonRate = 49275f / 1000f, BlueDragonRangePx = 200f;
        public const string BlueDragonTag = "SetBlueDragon";

        public static bool GroupSuperArmor(PlayerState p) => p != null && RaidPcLoadout.GroupPart(p.PcSetId, 1)?.Id == CorruptSeven;
    }

    public partial class RaidSimulation
    {
        // QA only (default off): PROJECT_DAWN_QA_SET_PROC=1 -- every proc roll succeeds (cool times still apply), so a short live run shows them
        //  (read once on the process that runs the simulation -- the local server; clients predict normal rolls and take the server's result)
        public static readonly bool QaSetProcAlways = ReadSetProcQa();

        static bool ReadSetProcQa()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_SET_PROC") == "1";
            }
            catch
            {
                return false;
            }
        }

        // deterministic roll from the initial seed (no shared stream: pattern selection keeps its own sequence), percent in [0, 100)
        int SetRoll(PlayerState p, int slot, int salt)
        {
            unchecked
            {
                uint h = _initialSeed * 2654435761u ^ (uint)TickIndex * 2246822519u ^ (uint)(p.Id + 1) * 3266489917u ^ (uint)(slot + 1) * 668265263u ^ (uint)salt * 374761393u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                h *= 3266489917u;
                h ^= h >> 16;
                return (int)(h % 100u);
            }
        }

        float SetDistancePx(PlayerState a, Vector2 b)
        {
            float dx = (a.Position.x - b.x) * RaidPcSkills.PxX / RaidPcSkills.HitScale,
                dy = (a.Position.y - b.y) * RaidPcSkills.PxY / RaidPcSkills.HitScale;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public float SetAttackSpeedBonus(PlayerState p) => (TickIndex < p.SetBuffUntil
            ? p.SetAttackSpeed
            : 0f) + (TickIndex < p.SetHurricaneUntil
            ? RaidSetEffects.HurricaneAttackSpeed
            : 0f) + PackHelper(p) + PieceAttackSpeedBonus(p) + DragonKingSpeedBonus(p) + GoldenLandSpeed(p); // 2026-12-11 + 16204 여의주 / 16203 특수장비 단계 (Set16204.cs / Set16203.cs); 2026-12-11 group-set piece options (RaidSimulation.PieceEffects.cs)

        // 2026-11-30 the cast speed parts of the same procs (Wesley [stat] cast speed + 200, 허리케인 + 250, 16211 helper all speeds)
        public float SetCastSpeedBonus(PlayerState p) => (TickIndex < p.SetBuffUntil
            ? RaidSetEffects.WesleyCastSpeed
            : 0f) + (TickIndex < p.SetHurricaneUntil
            ? RaidSetEffects.HurricaneCastSpeed
            : 0f) + PackHelper(p) + PieceCastSpeedBonus(p) + DragonKingSpeedBonus(p) + GoldenLandSpeed(p);

        public float SetMoveSpeedBonus(PlayerState p) => (TickIndex < p.SetBuffUntil
            ? p.SetMoveSpeed
            : 0f) + (TickIndex < p.SetHurricaneUntil
            ? RaidSetEffects.HurricaneMoveSpeed
            : 0f) + PackHelper(p) + PieceMoveSpeedBonus(p) + DragonKingSpeedBonus(p) + GoldenLandSpeed(p) + MagicRealmMoveBonus(p); // 2026-12-11 + 16212 일반모드 +25 % (Set16212.cs)

        // 16211 buffer aura: a living Muse wearing 16211 in a party of more than one gives every party member +10 % (one overlap)
        float PackHelper(PlayerState p)
        {
            if (RaidSetEffects.PackSolo(this, p))
            {
                return RaidSetEffects.PackSoloSpeed; // 2026-12-01 16211 solo ap 41608
            }

            if (!RaidSetEffects.SetPointTiers || Players.Count < 2)
            {
                return 0f;
            }

            if (PackPowerParty())
            {
                return PackPowerSpeed(p); // 2026-12-11 16211 [무리의 힘] ap 41608 (Set16211.cs)
            }

            foreach (var q in Players)
            {
                if (RaidPcLoadout.EffectSet(q) == 16211 && q.Job == CharacterJob.Muse && q.Hp > 0f && !q.Departed)
                {
                    return RaidSetEffects.PackHelperSpeed;
                }
            }

            return 0f;
        }

        public static float SetRange(PlayerState p) => p == null ? 1f : RaidSetEffects.TierRange(RaidPcLoadout.EffectSet(p))
            * (RaidPcLoadout.EffectSet(p) == 16203 ? 1f + RaidGoldenLand.RangePercent(RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.All)) / 100f : 1f); // 2026-12-11 16203 (0 until upgrades exist)

        static float GoldenLandSpeed(PlayerState p) => RaidPcLoadout.EffectSet(p) == 16203
            ? RaidGoldenLand.SpeedPercent(RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.Special)) / 100f
            : 0f;

        // the fighter's live spell objects (ring on PlayerState.SetObjects)
        void SetSpawnObject(PlayerState p, int po, Vector2 at, bool emit = true)
        {
            if (p.SetObjects == null || p.SetObjects.Length != RaidSetEffects.ObjectSlots * RaidSetEffects.ObjectStride)
            {
                p.SetObjects = new float[RaidSetEffects.ObjectSlots * RaidSetEffects.ObjectStride];
            }

            int slot = p.SetObjectNext % RaidSetEffects.ObjectSlots;
            p.SetObjectNext = (p.SetObjectNext + 1) % RaidSetEffects.ObjectSlots;
            int k = slot * RaidSetEffects.ObjectStride;
            p.SetObjects[k] = po;
            p.SetObjects[k + 1] = at.x;
            p.SetObjects[k + 2] = at.y;
            p.SetObjects[k + 3] = p.RoomId;
            p.SetObjects[k + 4] = TickIndex;
            p.SetObjects[k + 5] = p.Facing;
            p.SetObjects[k + 6] = po == 48612
                ? SetRoll(p, 20 + slot, 7) / 99f * 50f - 25f
                : 0f; // windstrike_last y speed legacyRandom(-25, 25) px/s (deterministic roll)
            if (!emit)
            {
                return;
            }

            var e = Emit2("SetNatureObject", at, po, -1);
            e.SourceId = p.Id;
            e.Skill = slot;
        }
        // the spell's damaging hits as player zones (Tag SetSpellTag): made from the object ring at each hit time (age 0 = its tick), alive
        //  one tick -- so the snapshot never carries waiting zones (QA proc-always would pile up dozens of them)
        public const string SetSpellTag = "SetSpell", SetReleaseTag = "SetIkiRelease";

        void SetSpellHits(PlayerState p, int po, Vector2 at, int facing, float ySpeedPx, int ageTicks, int roomId)
        {
            foreach (var h in RaidSetEffects.Spells)
            {
                if (h.Po != po)
                {
                    continue;
                }

                float hitValue = (1f + h.Bonus / 100f) * (h.Absolute / RaidSkillRates.OriginalPerSim + RaidPcLoadout.AttackTerm(
                    this,
                    p)); // sim units
                for (int i = 0; i < h.Ms.Length; i++)
                {
                    if (RaidSetEffects.Ticks(h.Ms[i]) != ageTicks)
                    {
                        continue;
                    }

                    float moved = h.SpeedPx > 0f ? Math.Max(0f, h.Ms[i] - h.MoveFromMs) / 1000f : 0f;
                    float ox = (h.X0 + h.X1) * .5f * facing + facing * h.SpeedPx * moved, oy = (h.Y0 + h.Y1) * .5f + ySpeedPx * moved;
                    AddZone(new AttackZone
                    {
                        Center = at + new Vector2(
                            ox * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                            oy * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                        HalfSize = new Vector2(
                            (h.X1 - h.X0) * .5f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                            (h.Y1 - h.Y0) * .5f * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                        Shape = ZoneShape.Box,
                        Telegraph = 0f,
                        ActiveTime = FixedStep,
                        Recovery = 0f,
                        Damage = hitValue,
                        Tag = SetSpellTag,
                        FromPlayer = true,
                        RoomId = roomId,
                        OwnerId = p.Id,
                        SourceAction = -1 - po,
                        HitIndex = i,
                        Skill = -1,
                        Facing = facing,
                        Age = 0f
                    });
                }
            }
        }

        public static bool SetZone(AttackZone z) => z != null
            && (z.Tag == SetSpellTag || z.Tag == SetReleaseTag || z.Tag == SetLightningTag || z.Tag == RaidSetEffects.BlueDragonTag || z.Tag == RaidSetSkills.HowlTag
                || (z.Tag != null && z.Tag.StartsWith("SetSkill", StringComparison.Ordinal))); // 2026-11-21 + 16208 낙뢰, 2026-12-01 + 16204 청룡, 2026-12-11 set equipment skill objects
                                                                                                                                      // 구원의 이기 open: 10 % of the damage the wearer deals, capped (ap 403)
        void SetOnDamageDealt(AttackZone zone, float amount)
        {
            if (!RaidSetEffects.IkiRelease || zone == null || !zone.FromPlayer || amount <= 0f)
            {
                return;
            }

            foreach (var p in Players)
            {
                if (p.Id == zone.OwnerId && RaidSetEffects.IkiOpen(p, TickIndex) && RaidSetEffects.IkiActive(p))
                {
                    p.IkiAccum = Math.Min(RaidSetEffects.IkiAccumCap, p.IkiAccum + amount * RaidSetEffects.IkiAccumRate);
                }
            }
        }

        void UpdateSetObjects(PlayerState p)
        {
            if (p.SetObjects == null)
            {
                return;
            }

            for (int s = 0; s < RaidSetEffects.ObjectSlots; s++)
            {
                int k = s * RaidSetEffects.ObjectStride;
                int po = (int)p.SetObjects[k];

                if (po == 0)
                {
                    continue;
                }

                if (TickIndex - (int)p.SetObjects[k + 4] >= RaidSetEffects.Ticks(RaidSetEffects.ObjectLifeMs(po)))
                {
                    p.SetObjects[k] = 0;
                    continue;
                }

                if (RaidSetEffects.NatureSpellDamage)
                {
                    SetSpellHits(
                        p,
                        po,
                        new Vector2(p.SetObjects[k + 1], p.SetObjects[k + 2]),
                        (int)p.SetObjects[k + 5],
                        p.SetObjects[k + 6],
                        TickIndex - (int)p.SetObjects[k + 4],
                        (int)p.SetObjects[k + 3]);
                }

                // 5-set 허리케인: my windstrike_start (alive for 1150 ms) within 500 px, checked every 100 ms, cool time 10 s
                if (po == 48612 && RaidPcLoadout.TierWorn(p, RaidSetEffects.NatureGuardian, 0) && (TickIndex % 6) == 0 && TickIndex >= p.SetHurricaneReady
                    && TickIndex - (int)p.SetObjects[k + 4] < RaidSetEffects.Ticks(RaidSetEffects.HurricaneStartMs) && (int)p.SetObjects[k + 3] == p.RoomId
                    && SetDistancePx(p, new Vector2(p.SetObjects[k + 1], p.SetObjects[k + 2])) < RaidSetEffects.HurricaneRangePx)
                {
                    p.SetHurricaneUntil = TickIndex + RaidSetEffects.Ticks(RaidSetEffects.HurricaneMs);
                    p.SetHurricaneReady = TickIndex + RaidSetEffects.Ticks(RaidSetEffects.HurricaneCooltimeMs);
                    Emit("SetHurricaneBuff", p.Position, RaidSetEffects.HurricaneMs / 1000f, p.Id);

                    if (p.ElSpellUntil > TickIndex)
                    {
                        p.ElSpellUntil = TickIndex; // 2026-11-21 [remove appendage] 335 / 336 / 338 / 339: the element grant ends
                    }
                }
            }
        }

        public bool SetSuperArmor(PlayerState p) => p != null
            && (TickIndex < p.SetSuperArmorUntil || SetSkillsSuperArmor(p) || RaidSetEffects.IkiSuperArmor(p, TickIndex) || RaidSetEffects.GroupSuperArmor(p)
                || PieceSuperArmor(p) || RaidHolyUnholy.SuperArmor(p));

        // 2026-12-01 incoming damage of the worn set (16211 solo: physical / magical damage reduce 10 %)
        public float SetDamageTaken(PlayerState p) => RaidSetEffects.PackSolo(this, p) ? RaidSetEffects.PackSoloTaken : PackPowerTaken(p); // 2026-12-11 + 16211 무리의 힘

        // per tick (after the potions): the 구원의 이기 command key, gauge loss and the open's end
        void ApplySetEffects(IReadOnlyList<PlayerCommand> commands)
        {
            foreach (var p in Players)
            {
                UpdateSetObjects(p);
                ApplyPieceEffects(p); // 2026-12-11 group-set piece options
                ApplyHolyUnholy(p, commands); // 2026-12-11 16205 칠흑의 정화 (RaidSimulation.HolyUnholy.cs)
                SetSkillsTick(p, commands); // 2026-12-11 the other sets' equipment skills (RaidSimulation.SetSkills.cs)

                if (!RaidSetEffects.IkiActive(p))
                {
                    p.IkiGauge = 0;
                    continue;
                }

                if (p.IkiOpenUntil > 0 && TickIndex >= p.IkiOpenUntil)
                { // the open ended: ap 403 / 407 / 408 go away, the gauge comes back empty
                    p.IkiOpenUntil = 0;
                    p.IkiGauge = 0;
                    p.IkiLastAbsorbTick = TickIndex;
                    Emit("SetIkiClose", p.Position, p.IkiOpenCount, p.Id);

                    if (RaidSetEffects.IkiRelease && p.IkiAccum > 0f)
                    { // ExplosionObject: one hit at Boom_Back.ani frame 4 (320 ms), box 780 x 260 px
                        AddZone(new AttackZone
                        {
                            Center = p.Position,
                            HalfSize = new Vector2(
                                RaidSetEffects.IkiReleaseX * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                                RaidSetEffects.IkiReleaseY * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                            Shape = ZoneShape.Box,
                            Telegraph = 0f,
                            ActiveTime = FixedStep,
                            Recovery = 0f,
                            Damage = p.IkiAccum,
                            Tag = SetReleaseTag,
                            FromPlayer = true,
                            RoomId = p.RoomId,
                            OwnerId = p.Id,
                            SourceAction = -2,
                            HitIndex = 0,
                            Skill = -1,
                            Facing = p.Facing,
                            Age = -RaidSetEffects.IkiReleaseMs / 1000f
                        });
                        Emit("SetIkiRelease", p.Position, p.IkiAccum, p.Id);
                        p.IkiAccum = 0f;
                    }
                }

                bool pressed = false;

                foreach (var c in commands)
                {
                    if (c.PlayerId == p.Id && c.EquipmentCommand)
                    {
                        pressed = true;
                    }
                }

                if (pressed
                    && p.Hp > 0f
                    && !p.Departed
                    && p.IkiOpenUntil == 0
                    && p.IkiGauge >= RaidSetEffects.IkiGaugeMax
                    && TickIndex >= p.IkiReadyTick)
                {
                    p.IkiAccum = 0f;
                    p.IkiOpenUntil = TickIndex + RaidSetEffects.IkiOpenTicks(p);
                    p.IkiReadyTick = TickIndex + RaidSetEffects.Ticks(RaidSetEffects.IkiCooltimeMs);
                    p.IkiGauge = 0;
                    p.IkiOpenCount++;
                    Emit("SetIkiOpen", p.Position, RaidSetEffects.IkiOpenTicks(p) * FixedStep, p.Id);
                }

                // ap 402: no absorption for 5000 ms -> lose 10 (0 with 마테카)
                int loss = RaidSetEffects.IkiLoss(p);

                if (p.IkiOpenUntil == 0
                    && loss > 0
                    && p.IkiGauge > 0
                    && TickIndex - p.IkiLastAbsorbTick >= RaidSetEffects.Ticks(RaidSetEffects.IkiLossMs))
                {
                    p.IkiGauge = Math.Max(0, p.IkiGauge - loss);
                    p.IkiLastAbsorbTick = TickIndex;
                }
            }

            UpdateElementStatus(); // 2026-11-21 element grants, 11126 aura, 16208 낙뢰, freeze ends (RaidSimulation.Elements.cs)
        }

        // a player's hit landed on an enemy (boss / mob / tower): the [attack success] triggers of the worn set
        void SetOnAttackSuccess(AttackZone zone, Vector2 target)
        {
            if (zone == null || !zone.FromPlayer || SetZone(zone))
            {
                return; // the set's own objects do not trigger [attack success] (미확인: no recursion)
            }

            PlayerState p = null;

            foreach (var q in Players)
            {
                if (q.Id == zone.OwnerId)
                {
                    p = q;
                }
            }

            if (p == null || p.Hp <= 0f || p.Departed)
            {
                return;
            }

            PieceOnAttackSuccess(p); // 2026-12-11 group-set piece options
            SetSkillsHit(p, zone, target); // 2026-12-11 set equipment skills (RaidSimulation.SetSkills.cs)
            ElementOnAttackSuccess(p, zone, target); // 2026-11-21 얼음 공주 bracelet / ring, 16208 낙뢰 (RaidSimulation.Elements.cs)
            if (RaidSetEffects.IkiActive(p) && p.IkiOpenUntil == 0)
            {
                int before = p.IkiGauge;
                p.IkiGauge = Math.Min(RaidSetEffects.IkiGaugeMax, p.IkiGauge + RaidSetEffects.IkiGain(p));
                p.IkiLastAbsorbTick = TickIndex;

                if (before < RaidSetEffects.IkiGaugeMax && p.IkiGauge >= RaidSetEffects.IkiGaugeMax)
                {
                    Emit("SetIkiFull", p.Position, p.IkiGauge, p.Id);
                }
            }

            if (RaidPcLoadout.TierWorn(p, RaidSetEffects.Wesley, 0)
                && TickIndex >= p.SetProcReady[RaidSetEffects.WesleySlot])
            {
                if (QaSetProcAlways || SetRoll(p, RaidSetEffects.WesleySlot, zone.HitIndex) < RaidSetEffects.WesleyChancePct)
                {
                    p.SetProcReady[RaidSetEffects.WesleySlot] = TickIndex + RaidSetEffects.Ticks(RaidSetEffects.WesleyCooltimeMs);
                    p.SetProcCount++;
                    int until = TickIndex + RaidSetEffects.Ticks(RaidSetEffects.WesleyDurationMs);

                    foreach (var q in Players)
                    {
                        if (q.Hp <= 0f || q.Departed || q.RoomId != p.RoomId || SetDistancePx(q, p.Position) > RaidSetEffects.WesleyRangePx)
                        {
                            continue;
                        }

                        q.SetSuperArmorUntil = Math.Max(q.SetSuperArmorUntil, until);
                        q.SetBuffUntil = Math.Max(q.SetBuffUntil, until);
                        q.SetAttackSpeed = RaidSetEffects.WesleyAttackSpeed;
                        q.SetMoveSpeed = RaidSetEffects.WesleyMoveSpeed;
                        Emit("SetWesleyBuff", q.Position, RaidSetEffects.WesleyDurationMs / 1000f, q.Id);
                    }
                }
            }

            if (RaidSetEffects.NatureWorn(p))
            { // piece options (not a set tier)
                for (int i = 0; i < RaidSetEffects.NatureProcs.Length; i++)
                {
                    var proc = RaidSetEffects.NatureProcs[i];

                    if (!RaidSetEffects.Worn(p, proc.Piece) || TickIndex < p.SetProcReady[i])
                    {
                        continue;
                    }

                    if (!(QaSetProcAlways || SetRoll(p, i, zone.HitIndex) < RaidSetEffects.NatureChancePct))
                    {
                        continue;
                    }

                    p.SetProcReady[i] = TickIndex + RaidSetEffects.Ticks(proc.CooltimeMs);
                    p.SetProcCount++;
                    // the roll and cool time are the original's; the spell object itself is 미확인 (RaidSetEffects.NatureSpellObjects): the event
                    //  names the po for the logs, at the hit point, and deals nothing
                    var e = Emit2("SetNatureProc", target, proc.Po, -1);
                    e.SourceId = p.Id;
                    e.Skill = i;

                    if (!RaidSetEffects.NatureSpellObjects)
                    {
                        continue;
                    }

                    // [target] enemy -1 -> the hit enemy; all enemy 400 -> every enemy within 400 px of the caster (boss + corridor mobs of the room)
                    if (!proc.AllEnemies)
                    {
                        SetSpawnObject(p, proc.Po, target);
                    }
                    else
                    { // 미확인 (ENGINE-Q8 Q5): whether "all enemy 400" makes one object per enemy or one object for all of them -- kept as one per enemy.
                      //  2026-11-20 FrameCapacityExceeded fix: the ring holds ObjectSlots objects, so in a burst only the last ObjectSlots spawns survive the
                      //  same tick; the overwritten ones get no "SetNatureObject" event (state unchanged; a 40-mob Nabel field gave 400+ events in one tick).
                        var near = SetEnemiesNear(p, RaidSetEffects.NatureAllRangePx);

                        for (int n = 0; n < near.Count; n++)
                        {
                            SetSpawnObject(p, proc.Po, near[n], n >= near.Count - RaidSetEffects.ObjectSlots);
                        }
                    }
                }
            }
        }

        List<Vector2> SetEnemiesNear(PlayerState p, float px)
        {
            var list = new List<Vector2>();

            if (p.RoomId == BossRoomId
                && Boss.Hp > 0f
                && !BossUntargetable
                && Boss.TransitionTime <= 0f
                && SetDistancePx(p, Boss.Position) <= px)
            {
                list.Add(Boss.Position);
            }

            foreach (var o in NabelObjectives)
            {
                if (o.Active && o.RoomId == p.RoomId && o.Kind == NabelObjectiveKind.CorridorMob && SetDistancePx(p, o.Position) <= px)
                {
                    list.Add(o.Position);
                }
            }

            return list;
        }

        CombatEvent Emit2(string kind, Vector2 position, float value, int targetId)
        {
            Emit(kind, position, value, targetId);
            return Events[Events.Count - 1];
        }
    }
}
