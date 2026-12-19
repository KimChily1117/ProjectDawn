#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 element / status system (design Research/ELEMENT-STATUS-DESIGN-20261121.md, report Research/ELEMENT-STATUS-IMPL-20261121.md).
    //  User decisions 2026-11-21 (design "사용자 결정"): element multiplier ON with the boss HP tables unchanged; freeze chance = the 5 % level
    //  formula; bosses never freeze (mobs only); 16208 압도적인 자연 낙뢰 ON (75,930 % per hit x attack term x fire multiplier, 5 s cool time,
    //  pulls mobs only). Defaults the user did not answer are marked "기본값 (미확인)" below.
    //  the largest m_k of its elements; an attack without an element takes 1.0; [absolute damage] is added after the multiplier (not scaled).
    //  Element index = engine order: fire 0, water 1, dark 2, light 3.
    public static class RaidElementRules
    {
        public const int Fire = 0, Water = 1, Dark = 2, Light = 3, Count = 4;
        public const float Base = 105f, Slope = .45f, DefenceCap = 100f; // [damage fomula constant] #12 / #13 (normal dungeon), [limit defence element] 100
                                                                         // QA switch (default ON): PROJECT_DAWN_ELEMENT_OFF=1 on the process that runs the simulation turns the multiplier off (a server-only switch:
                                                                         //  clients predict with it ON and take the server's result; for measurements run the harness with it).
        public static bool Enabled = ReadEnabled();

        static bool ReadEnabled()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_ELEMENT_OFF") != "1";
            }
            catch
            {
                return true;
            }
        }

        public static float Mult(int strength, int resist) => (Base - Slope * Math.Min(resist - strength, DefenceCap)) / 100f;
        public const bool DungeonElementBonus = false;

        // ---- resistances (.mob [fire/water/dark/light resistance], dumps Research/element-status-20261121/dumps/boss_mobs.txt + room_mobs.txt)
        static readonly int[] All20 =
        {
            20,
            20,
            20,
            20
        };            // nabel_1phase / nabel_2phase / engravedanima_1phase / _2phase / bakal 1-3
        static readonly int[] EldirRes = { 20, 20, 0, 20 };         // engravedeldirh (Lv145)
        static readonly int[] ProtoRes = { 20, 0, 20, 20 };         // theprototype (Lv140)
        static readonly int[] SkasaRes = { 0, 20, 0, 20 };          // skasa (Lv100)
        static readonly int[] HismarRes = { 20, 0, 20, 0 };         // hismar (Lv100)
        static readonly int[] SpirazziRes = { 0, 20, 20, 0 };       // sparazzi (Lv100)
                                                                    // room mobs (list/monster.lst ids): level, resistances, [immune contrition]
        static readonly int[] SeekerRes = { 0, 20, 0, 20 };         // 109017375 EngravedGenesisSeeker Lv135
        static readonly int[] SeekerBRes = { 0, 0, 20, 20 };        // 109017376 EngravedGenesisSeeker_1 Lv100
        static readonly int[] BotRes = { 20, 20, 20, 20 };          // 109017374 TeanaEngineerBot Lv145
        static readonly int[] DragonSoldierRes =
        {
            0,
            20,
            20,
            20
        }; // 109014525 bakalraid Dragon_Soldier Lv140 (also drake_soldier 109014491 Lv100)
        static readonly int[] DrakeRes = { 0, 20, 20, 0 };          // 109014490 Drake Lv140, 109014492 Drake_Rider Lv140
        static readonly int[] NightmareRes = { 20, 20, 0, 0 };      // 109017367 NightMare/Subconsciousness Lv135, [immune contrition]
        public static int[] MobResist(int variant)
        {
            switch (variant)
            {
                case RaidSimulation.MobSeeker:
                    return SeekerRes;
                case RaidSimulation.MobSeekerB:
                    return SeekerBRes;
                case RaidSimulation.MobBot:
                    return BotRes;
                case RaidSimulation.MobDragonSoldier:
                case RaidSimulation.MobDrakeSoldier:
                    return DragonSoldierRes;
                case RaidSimulation.MobDrake:
                case RaidSimulation.MobDrakeRider:
                    return DrakeRes;
                case RaidSimulation.MobNightmare:
                    return NightmareRes;
                default:
                    return null; // a variant without a dumped .mob (unused kinds): no element term (미확인)
            }
        }

        public static int MobLevel(int variant)
        {
            switch (variant)
            {
                case RaidSimulation.MobSeeker:
                case RaidSimulation.MobNightmare:
                    return 135;
                case RaidSimulation.MobBot:
                    return 145;
                case RaidSimulation.MobSeekerB:
                case RaidSimulation.MobDrakeSoldier:
                    return 100;
                case RaidSimulation.MobDragonSoldier:
                case RaidSimulation.MobDrake:
                case RaidSimulation.MobDrakeRider:
                    return 140;
                default:
                    return int.MaxValue; // unknown: never frozen
            }
        }

        // [immune contrition] (every boss and the nightmare mob). What the engine does with it is 미확인; the user rule "bosses never freeze" is
        //  applied by freezing corridor mobs only, and the nightmare mob (the only mob with the flag) is kept out as well.
        public static bool MobImmuneContrition(int variant) => variant == RaidSimulation.MobNightmare;

        public static int[] BossResist(RaidSimulation s)
        {
            if (s.IsNabel)
            {
                return s.NabelStage == 1
                    ? (s.NabelBossPhase == 2 ? ProtoRes : EldirRes)
                    : All20; // stage 0 Anima 1/2, 1 Eldir -> prototype, 2 Nabel 1/2
            }

            if (s.InDragonBossRoom)
            {
                return s.BakalDragon == DragonRules.Skasa
                    ? SkasaRes
                    : s.BakalDragon == DragonRules.Hismar ? HismarRes : s.BakalDragon == DragonRules.Spirazzi ? SpirazziRes : All20;
            }

            return All20;
        }

        // ---- strength (속강) of the worn pieces (item .equ top level, verified with the item files 2026-11-21)
        //  자연의 수호자: coat light 20, neck(shoulder) dark 20, pants fire 20, belt water 20, shoes all 12; 얼음 공주: necklace water 25, bracelet
        //  water 18, ring water 25; 115 accessories (16201 / 16208 / 16211): necklace 40, bracelet 50, ring 40 [all elemental attack].
        //  기본값 (미확인): the 115 accessories also carry the same value as [stat by condition] 'all elemental attack' -- counted once (130 in total).
        //  2026-12-11: every piece's and weapon's top-level tags = RaidElementStrengthData (generated; 40 armour pieces incl. the Lv85 / Lv90 group
        struct PieceElement
        {
            public int Id, All; // 2026-12-11 the single-element tags are all top-level (RaidElementStrengthData)
        }
        static readonly PieceElement[] Pieces = {
   // 2026-12-11: the top-level tags (자연의 수호자 / 얼음 공주 pieces before) come from RaidElementStrengthData (Tools/ImportElementStrength.py,
   //  every armour piece AND weapon); this hand table keeps only the 115 accessories' [stat by condition] 'all elemental attack'
   new PieceElement
   {
       Id = 100301815,
       All = 40
   }, new PieceElement { Id = 100313518, All = 50 }, new PieceElement { Id = 100323408, All = 40 }, // 16201
   new PieceElement
   {
       Id = 100301845,
       All = 40
   }, new PieceElement { Id = 100313548, All = 50 }, new PieceElement { Id = 100323438, All = 40 }, // 16208
   new PieceElement
   {
       Id = 100301858,
       All = 40
   }, new PieceElement { Id = 100313561, All = 50 }, new PieceElement { Id = 100323451, All = 40 }, // 16211
   // 2026-12-01: the other nine 115 sets' accessories carry the same values (live .equ [stat by condition] 'all elemental attack' 40 / 50 / 40;
   //  Namuwiki 115 세트 옵션 "공통 옵션": 팔찌 +50, 목걸이·반지 +40)
   new PieceElement
   {
       Id = 100301819,
       All = 40
   }, new PieceElement { Id = 100313522, All = 50 }, new PieceElement { Id = 100323412, All = 40 }, // 16202
   new PieceElement
   {
       Id = 100301825,
       All = 40
   }, new PieceElement { Id = 100313528, All = 50 }, new PieceElement { Id = 100323418, All = 40 }, // 16203
   new PieceElement
   {
       Id = 100301829,
       All = 40
   }, new PieceElement { Id = 100313532, All = 50 }, new PieceElement { Id = 100323422, All = 40 }, // 16204
   new PieceElement
   {
       Id = 100301833,
       All = 40
   }, new PieceElement { Id = 100313536, All = 50 }, new PieceElement { Id = 100323426, All = 40 }, // 16205
   new PieceElement
   {
       Id = 100301837,
       All = 40
   }, new PieceElement { Id = 100313540, All = 50 }, new PieceElement { Id = 100323430, All = 40 }, // 16206
   new PieceElement
   {
       Id = 100301841,
       All = 40
   }, new PieceElement { Id = 100313544, All = 50 }, new PieceElement { Id = 100323434, All = 40 }, // 16207
   new PieceElement
   {
       Id = 100301849,
       All = 40
   }, new PieceElement { Id = 100313552, All = 50 }, new PieceElement { Id = 100323442, All = 40 }, // 16209
   new PieceElement
   {
       Id = 100301854,
       All = 40
   }, new PieceElement { Id = 100313557, All = 50 }, new PieceElement { Id = 100323447, All = 40 }, // 16210
   new PieceElement
   {
       Id = 100301862,
       All = 40
   }, new PieceElement { Id = 100313565, All = 50 }, new PieceElement { Id = 100323455, All = 40 }, // 16212
  };

        // 2026-12-01 Lv85 / Lv90 group sets' always-on top-level [all elemental attack] (partset2/set_item_<id>.equ [piece set ability] blocks; a group
        //  set is always worn whole): 12583 3-set 20 + 5-set 40, 12585 25, 12586 15, 12589 35, 11127 18. Not counted: 12626~12629 (need 12625).
        static int GroupAllElement(int id) => id == 12583
            ? 60
            : id == 12585 ? 25 : id == 12586 ? 15 : id == 12589 ? 35 : id == 11127 ? 18 : 0;
        //  set_item_11126 (얼음 공주 3-set = tier 1 of the 11469 token): [water attack] 50
        public const int IcePrincessSetWater = 50;
        // 2026-12-01: the strength of the pieces actually worn (RaidPcLoadout.WornPieces: a group set replaces its slots) + the group sets' set
        //  blocks, per packed PcSetId. Before, a fighter with a group set counted no piece at all (EffectSet 0). Cached (fixed data; the lock
        //  covers server rooms ticking on several threads; the first lookup of an id allocates, later ones do not).
        static readonly Dictionary<(int, RaidPcLoadout.EquippedParts), int[]> SetStrength = new Dictionary<(int, RaidPcLoadout.EquippedParts), int[]>();

        static int[] StrengthOf(int packed, RaidPcLoadout.EquippedParts parts)
        {
            lock (SetStrength)
            {
                int[] v;

                if (SetStrength.TryGetValue((packed, parts), out v))
                {
                    return v;
                }

                v = new int[Count];

                foreach (int id in RaidPcLoadout.WornPieces(packed, parts))
                {
                    int[] g;

                    if (RaidElementStrengthData.ById.TryGetValue(id, out g))
                    {
                        for (int k = 0; k < Count; k++)
                        {
                            v[k] += g[k] + g[4];
                        }
                    }

                    foreach (var e in Pieces)
                    {
                        if (e.Id == id)
                        {
                            for (int k = 0; k < Count; k++)
                            {
                                v[k] += e.All;
                            }
                        }
                    }
                }

                for (int grp = 1; grp <= 3; grp++)
                {
                    var g = RaidPcLoadout.GroupPart(packed, grp);
                    int a = g == null ? 0 : GroupAllElement(g.Id);

                    for (int k = 0; k < Count; k++)
                    {
                        v[k] += a;
                    }
                }

                SetStrength[(packed, parts)] = v;
                return v;
            }
        }

        public static int EquipStrength(PlayerState p, int k)
        {
            if (p == null)
            {
                return 0;
            }

            int[] w;
            int s = StrengthOf(p.PcSetId, p.FarmGear.Parts)[k]
                + (p.PcWeaponId != 0 && RaidElementStrengthData.ById.TryGetValue(p.PcWeaponId, out w) ? w[k] + w[4] : 0) // 2026-12-11 the weapon's own tags
                + RaidSetSkills.ElementStrengthBonus(p) // 2026-12-11 16206 두 번째 행운 +33 (Set16206.cs)
                + (p.PcSetId != 0 ? RaidReferenceLoadout.ElementStrength(p.Job, k) : 0); // 2026-12-11 reference loadout 속성 강화 (칭호 / 크리쳐 / 아티팩트 / 오라); like the pieces, only on a fighter with an applied loadout

            if (k == Water && RaidPcLoadout.TierWorn(p, RaidSetEffects.NatureGuardian, 1))
            {
                s += IcePrincessSetWater;
            }

            return s;
        }

        // ---- attack elements (.atk [elemental property])
        //  Berserker: 귀참 hardattack.atk / hardattackchargeafter.atk [dark element], 달빛 베기 moonlightslash1 / 2 / full.atk [dark element] (file-name
        //  match, dumps/skill_elements.txt). 단공참 tripleslash1-5 are [no element]; triplestab*.atk (dark) belong to no skill of ours. Muse: none.
        public static int SkillMask(int skill) => skill == (int)SkillId.HardAttack || skill == (int)SkillId.MoonlightSlash ? 1 << Dark : 0;

        //  자연의 수호자 spells (their own .atk): echeverralightning2 light, aquajello_ice water, fire_exp_attack_item fire, darkness dark,
        //  windstrike_last no element. 미확인: whether the owner's [elemental weapon] grant reaches a passive object's attack -- not added here.
        public static int SpellMask(int po) => po == 48610
            ? 1 << Light
            : po == 48614 ? 1 << Water : po == 48620 ? 1 << Fire : po == 48602 ? 1 << Dark : 0;
        // 구원의 이기 (sword 101030517 / bow 117000093): always-on ap 9000 epic_only_strong_element.apd [type] 'only strong element' -> the element
        //  with the highest strength. 기본값 (미확인): a tie goes to the apd [string data] order fire, dark, water, light.
        public static readonly int[] StrongOrder = { Fire, Dark, Water, Light };

        public static bool IkiWeapon(int weapon) => weapon == 101030517 || weapon == 117000093;

        // ---- 얼음 공주 / 11469 triggers (item .equ [if]/[then], read 2026-11-21)
        public const int Necklace = 100310786, Bracelet = 100310528, Ring = 100320591;
        //  necklace: [casting] 1 [cooltime] 5000 -> 'all enemy by near enemy pos' 250 [probability] 5 [duration] 2000 [active status] 'freeze' 91
        public const int NecklaceCoolMs = 5000, NecklaceMs = 2000;
        public const float NecklaceRangePx = 250f, NecklaceProb = 5f;
        //  ring: [attack success] 1 [cooltime] 5000 -> 'all enemy by enemy pos' 250 [probability] 2 [duration] 2000 freeze 91
        public const int RingCoolMs = 5000, RingMs = 2000;
        public const float RingRangePx = 250f, RingProb = 2f;
        //  bracelet: [attack success] 1 [cooltime] 20000 -> myself [equipment duration] 20000 [elemental weapon] 'water';
        //            [hit] 1 [cooltime] 20000 -> 'all enemy' 500 [duration] 3000 freeze 91 (no [probability] line: 100 here, 미확인)
        public const int BraceletGrantMs = 20000, BraceletCoolMs = 20000, BraceletHitCoolMs = 20000, BraceletHitMs = 3000;
        public const float BraceletHitRangePx = 500f, BraceletHitProb = 100f;
        //  set_item_11126: [appendage aura] 'ice' 0 500 5000 3000 80 91 100 (text: 500px 안의 적에게 빙결 오라, 오라가 5초 지속되면 3초 빙결).
        //  기본값 (미확인): 80 = chance %, 100 unused; one aura clock per mob (any wearer in range), reset when it fires or the mob leaves.
        public const float AuraRangePx = 500f, AuraProb = 80f;
        public const int AuraHoldMs = 5000, AuraFreezeMs = 3000;
        //  11469 5-set: [time] 100 1 100 [not my appendage] <own> [cooltime] 10000 [check area in object] summon passive object <po> 500 < self ->
        //  10 s [elemental weapon] <k> + [stat] '<k> attack' + 50, removing the other grants and the 허리케인 buff (ap 335..339, one at a time).
        //  Data order: 48602 dark (335), 48610 light (339), 48614 water (336), 48620 fire (338), then 48612 허리케인 (337).
        public static readonly int[] SpellGrantPo = { 48602, 48610, 48614, 48620 };
        public static readonly int[] SpellGrantElement = { Dark, Light, Water, Fire };
        public const int SpellGrantMs = 10000, SpellGrantCoolMs = 10000, SpellGrantBonus = 50;
        public const float SpellGrantRangePx = 500f;
        //  ([weakness level rate for prob] 500 x 0.0001). No lower bound: <= 0 never freezes. [freeze resistance] is 0 on every mob here.
        public const int FreezeLevel = 91;
        public const float WeaknessLevelRate = .05f;

        public static float FreezeChance(
            float prob,
            int targetLevel,
            int statusLevel = FreezeLevel) => prob * (1f + (statusLevel - targetLevel) * WeaknessLevelRate);

        // ---- 16208 압도적인 자연 낙뢰 (epic.etc: [cooltime] 5000 [start cooltime on equip] 5000 [attack success] 1 -> 'enemy' -1 [passive object] 109127743;
        //  natureobject/3rd_lightning: lightning.atk [equipment object damage] 759300 = 75,930 % per hit (0.1 % unit, design 5-1), [fire element];
        //  EpicLightningFront_00.ani 16 x 60 ms, one [ATTACK BOX] x -300..300 y -150..150 from frame 0 (no reset) -> one hit at the spawn;
        //  lightning.act DESTROY at frame 15 (900 ms); every 100 ms enemies with |dx| <= 700, |dy| <= 400 get [ATTRACTION FORCE APPENDAGE]
        //  [POWER] 1000 500 [TIME] 100 toward the object (read here as px/s; user decision 4: ordinary mobs only, never a boss / elite).
        public const int Overwhelming = 16208, LightningCoolMs = 5000, LightningLifeMs = 900;
        public const float LightningRate = 759300f / 1000f, LightningHalfXPx = 300f, LightningHalfYPx = 150f;
        public const float LightningPullXPx = 700f, LightningPullYPx = 400f, LightningPullSpeedXPx = 1000f, LightningPullSpeedYPx = 500f;
    }

    public partial class RaidSimulation
    {
        public const string SetLightningTag = "SetLightning";

        // ---- the hit's element multiplier
        PlayerState ElOwner(int id)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    return Players[i];
                }
            }

            return null;
        }

        int RawElementStrength(PlayerState p, int k) => RaidElementRules.EquipStrength(p, k) + (p != null
            && p.ElSpellKind == k
            && TickIndex < p.ElSpellUntil
            ? RaidElementRules.SpellGrantBonus
            : 0);

        public int ElementStrength(PlayerState p, int k)
        {
            int strength = RawElementStrength(p, k);

            if (k == RaidElementRules.Dark && p != null && p.Job == CharacterJob.FemaleDarkTemplar)
            {
                for (int e = 0; e < RaidElementRules.Count; e++)
                {
                    strength = Math.Max(strength, RawElementStrength(p, e));
                }
            }

            return strength;
        }

        // the weapon's granted elements (bit k): 얼음 공주 bracelet water (20 s after an attack), the 11469 spell grant (10 s), 구원의 이기 strongest
        public int ElementGrantMask(PlayerState p)
        {
            if (p == null)
            {
                return 0;
            }

            int m = p.PcSetId != 0 ? RaidReferenceLoadout.AttackElements(p.Job) : 0; // 2026-12-11 reference loadout: the creature artifact's 공격속성 (applied loadout only)

            if (p.ElEnchant >= 0 && p.ElEnchant < RaidElementRules.Count)
            {
                m |= 1 << p.ElEnchant; // 2026-12-11 속성부여 weapon enchant ([enchant table] [elemental property])
            }

            if (TickIndex < p.ElWaterUntil && RaidSetEffects.Worn(p, RaidElementRules.Bracelet))
            {
                m |= 1 << RaidElementRules.Water;
            }

            if (p.ElSpellKind >= 0 && TickIndex < p.ElSpellUntil)
            {
                m |= 1 << p.ElSpellKind;
            }

            if (RaidElementRules.IkiWeapon(p.PcWeaponId))
            {
                int best = -1, bestValue = int.MinValue;

                foreach (int k in RaidElementRules.StrongOrder)
                {
                    int v = ElementStrength(p, k);

                    if (v > bestValue)
                    {
                        bestValue = v;
                        best = k;
                    }
                }

                if (best >= 0)
                {
                    m |= 1 << best;
                }
            }

            return m;
        }

        public int ZoneElementMask(AttackZone z, PlayerState owner)
        {
            if (z == null || z.Tag == SetReleaseTag)
            {
                return 0; // 이기 release: [absolute damage] only
            }

            if (z.Tag == SetSpellTag)
            {
                return RaidElementRules.SpellMask(-1 - z.SourceAction);
            }

            if (z.Tag == SetLightningTag)
            {
                return 1 << RaidElementRules.Fire;
            }

            if (z.Tag == RaidLimitEnergy.Tag)
            {
                return 1 << RaidElementRules.Fire; // 2026-12-11 16207 Battery_Explosion_epic.atk fire
            }

            if (z.Tag == RaidMagicRealm.WaveTag || z.Tag == RaidMagicRealm.BulletTag)
            {
                return 0; // 2026-12-11 16212 no-element .atk
            }

            if (z.Tag == RaidSetEffects.BlueDragonTag)
            {
                return 0; // 2026-12-01 Blue_normal.atk [elemental property] [no element]
            }

            int fusion = z.RestoredAssimilate == 1 ? (1 << RaidElementRules.Light) | (1 << RaidElementRules.Dark) :
                            z.RestoredAssimilate == 3 ? (1 << RaidElementRules.Fire) | (1 << RaidElementRules.Water) : 0;
            int nativeMask = z.RestoredGate || z.RestoredGateElementMask != 0
                ? GateElementMask(z)
                : (SkillBook.Valid((SkillId)z.Skill) ? SkillBook.Get((SkillId)z.Skill).SourceElementMask : 0);
            return (z.RestoredElementPotential
                ? 15
                : 0) | fusion | nativeMask | RaidElementRules.SkillMask(z.Skill) | RaidNenCastProfiles.ElementMask(
                    z,
                    owner) | ElementGrantMask(owner) | RaidNenPartyRules.WeaponElements(owner) | (owner != null
                && owner.Job == CharacterJob.FemaleDarkTemplar
                && z.Skill >= 0
                ? 1 << RaidElementRules.Dark
                : 0);
        }

        // the part of zone.Damage that is [absolute damage] (not scaled by the element): the 이기 release, the spells' (1 + bonus) x absolute
        float ZoneAbsolutePart(AttackZone z)
        {
            if (z.Tag == SetReleaseTag)
            {
                return z.Damage;
            }

            if (z.Tag == SetSpellTag)
            {
                int po = -1 - z.SourceAction;

                foreach (var h in RaidSetEffects.Spells)
                {
                    if (h.Po == po)
                    {
                        return Math.Min(z.Damage, (1f + h.Bonus / 100f) * h.Absolute / RaidSkillRates.OriginalPerSim);
                    }
                }
            }

            return 0f;
        }

        public float ElementMultiplier(AttackZone z, int[] resist)
        {
            if (!RaidElementRules.Enabled || z == null || !z.FromPlayer || resist == null)
            {
                return 1f;
            }

            var owner = ElOwner(z.OwnerId);
            int mask = ZoneElementMask(z, owner);

            if (mask == 0)
            {
                return 1f;
            }

            float best = 0f;
            bool any = false;

            for (int k = 0; k < RaidElementRules.Count; k++)
            {
                if ((mask & (1 << k)) != 0)
                {
                    float m = RaidElementRules.Mult(ElementStrength(owner, k), resist[k]);

                    if (!any || m > best)
                    {
                        best = m;
                        any = true;
                    }
                }
            }

            return any ? best * RaidNenPartyRules.ElementDamage(owner) : 1f;
        }

        // zone.Damage after the element term (the stat part x multiplier + the absolute part)
        public float ElementDamage(AttackZone z, int[] resist)
        {
            if (z == null)
            {
                return 0f;
            }

            float m = ElementMultiplier(z, resist);

            if (m == 1f)
            {
                return z.Damage;
            }

            float abs = ZoneAbsolutePart(z);
            return (z.Damage - abs) * m + abs;
        }

        public float ElementDamageBoss(AttackZone z) => ElementDamage(z, RaidElementRules.BossResist(this)) * (z != null
            && z.ElementEvolution == 2
            && SkillBook.Get((SkillId)z.Skill).SourceListIndex == 34
            ? 1.1f
            : 1f);

        public float ElementDamageMob(AttackZone z, NabelObjective o) => o == null
            ? (z == null ? 0f : z.Damage)
            : ElementDamage(z, RaidElementRules.MobResist(o.Variant));

        // ---- freeze (corridor / room mobs only; bosses never)
        public bool MobFrozen(NabelObjective o) => o != null && TickIndex < o.FrozenUntilTick;

        bool MobFreezable(NabelObjective o) => o != null
            && o.Active
            && o.Kind == NabelObjectiveKind.CorridorMob
            && !RaidElementRules.MobImmuneContrition(o.Variant);

        bool TryFreeze(PlayerState p, NabelObjective o, float prob, int ms, int slot, int statusLevel = RaidElementRules.FreezeLevel)
        {
            if (!MobFreezable(o))
            {
                return false;
            }

            float chance = RaidElementRules.FreezeChance(prob, RaidElementRules.MobLevel(o.Variant), statusLevel);

            if (chance <= 0f)
            {
                return false;
            }

            if (!(QaSetProcAlways || SetRoll(p, 60 + slot, o.Id + 1) < chance))
            {
                return false;
            }

            int until = TickIndex + RaidSetEffects.Ticks(ms);

            if (until <= o.FrozenUntilTick)
            {
                return true;
            }

            bool fresh = TickIndex >= o.FrozenUntilTick;
            o.FrozenUntilTick = until;

            if (o.State == 1 || o.State == 2)
            {
                o.State = 0;
                o.StateStartTick = TickIndex;
            } // a wind-up / hit stun stops; it resumes after the freeze
            if (fresh)
            {
                var e = Emit2("StatusFreeze", o.Position, o.Id, -1);
                e.SourceId = p.Id;
                e.Skill = slot;
                e.RoomId = o.RoomId;
            } // client: R_CONDITION_FREEZE + activestatus freeze ANIs
            p.ElFreezes++;
            return true;
        }

        float ElPx(Vector2 a, Vector2 b)
        {
            float dx = (a.x - b.x) * RaidPcSkills.PxX / RaidPcSkills.HitScale, dy = (a.y - b.y) * RaidPcSkills.PxY / RaidPcSkills.HitScale;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // every freezable mob of the room within px of the centre: cool time starts when at least one froze (same reading as the set procs, 미확인)
        bool FreezeAround(PlayerState p, Vector2 centre, int room, float px, float prob, int ms, int slot)
        {
            bool any = false;

            for (int i = 0; i < NabelObjectives.Count; i++)
            {
                var o = NabelObjectives[i];

                if (o.RoomId == room && MobFreezable(o) && ElPx(o.Position, centre) <= px && TryFreeze(p, o, prob, ms, slot))
                {
                    any = true;
                }
            }

            return any;
        }

        bool ElAlive(PlayerState p) => p != null && p.Hp > 0f && !p.Departed;

        // [casting] (a skill cast, not the basic attack / dash): 얼음 공주 necklace
        void ElementOnCast(PlayerState p, SkillId skill)
        {
            if (!ElAlive(p)
                || skill == SkillId.Basic
                || skill == SkillId.Dash
                || TickIndex < p.ElNecklaceReady
                || !RaidSetEffects.Worn(p, RaidElementRules.Necklace))
            {
                return;
            }

            // 'all enemy by near enemy pos' 250: the enemy nearest to the caster (the boss counts as the centre too), then every mob within 250 px of it
            Vector2 centre = default;
            float best = float.MaxValue;
            bool found = false;

            if (p.RoomId == BossRoomId && Boss.Hp > 0f && !BossUntargetable && Boss.TransitionTime <= 0f)
            {
                best = ElPx(p.Position, Boss.Position);
                centre = Boss.Position;
                found = true;
            }

            for (int i = 0; i < NabelObjectives.Count; i++)
            {
                var o = NabelObjectives[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.CorridorMob || o.RoomId != p.RoomId)
                {
                    continue;
                }

                float d = ElPx(p.Position, o.Position);

                if (d < best)
                {
                    best = d;
                    centre = o.Position;
                    found = true;
                }
            }

            if (found
                && FreezeAround(
                    p,
                    centre,
                    p.RoomId,
                    RaidElementRules.NecklaceRangePx,
                    RaidElementRules.NecklaceProb,
                    RaidElementRules.NecklaceMs,
                    0))
            {
                p.ElNecklaceReady = TickIndex + RaidSetEffects.Ticks(RaidElementRules.NecklaceCoolMs);
            }
        }

        // [attack success] (called from SetOnAttackSuccess for every player hit that is not a set object): bracelet water, ring freeze, 16208 낙뢰
        void ElementOnAttackSuccess(PlayerState p, AttackZone zone, Vector2 target)
        {
            if (!ElAlive(p) || zone == null || zone.Tag == SetLightningTag)
            {
                return;
            }

            if (RaidSetEffects.Worn(p, RaidElementRules.Bracelet) && TickIndex >= p.ElBraceletReady)
            {
                p.ElWaterUntil = TickIndex + RaidSetEffects.Ticks(RaidElementRules.BraceletGrantMs);
                p.ElBraceletReady = TickIndex + RaidSetEffects.Ticks(RaidElementRules.BraceletCoolMs);
                var e = Emit2("ElementGrant", p.Position, RaidElementRules.Water, -1);
                e.SourceId = p.Id;
                e.Skill = RaidElementRules.BraceletGrantMs;
                e.RoomId = p.RoomId;
            }

            if (RaidSetEffects.Worn(p, RaidElementRules.Ring) && TickIndex >= p.ElRingReady
                && FreezeAround(
                    p,
                    target,
                    zone.RoomId,
                    RaidElementRules.RingRangePx,
                    RaidElementRules.RingProb,
                    RaidElementRules.RingMs,
                    1))
            {
                p.ElRingReady = TickIndex + RaidSetEffects.Ticks(RaidElementRules.RingCoolMs);
            }

            int strikeSet = RaidPcLoadout.EffectSet(p); // 2026-12-01 16204 청룡 shares the strike fields with 16208 (two different sets, never both)
            if ((strikeSet == RaidElementRules.Overwhelming || strikeSet == RaidSetEffects.DragonKing)
                && RaidSetEffects.SetPointTiers
                && TickIndex >= p.ElLightningReady)
            {
                p.ElLightningReady = TickIndex + RaidSetEffects.Ticks(strikeSet == RaidSetEffects.DragonKing
                    ? RaidSetEffects.BlueDragonCoolMs
                    : RaidElementRules.LightningCoolMs);
                p.ElLightTick = TickIndex + 1;
                p.ElLightX = target.x;
                p.ElLightY = target.y;
                p.ElLightRoom = zone.RoomId; // spawned at the next set-effect step (zones are not added mid-loop)
            }
        }

        // [hit] (the wearer took damage): bracelet freeze around the wearer
        void ElementOnPlayerHit(PlayerState p)
        {
            if (!ElAlive(p) || TickIndex < p.ElBraceletHitReady || !RaidSetEffects.Worn(p, RaidElementRules.Bracelet))
            {
                return;
            }

            if (FreezeAround(
                p,
                p.Position,
                p.RoomId,
                RaidElementRules.BraceletHitRangePx,
                RaidElementRules.BraceletHitProb,
                RaidElementRules.BraceletHitMs,
                2))
            {
                p.ElBraceletHitReady = TickIndex + RaidSetEffects.Ticks(RaidElementRules.BraceletHitCoolMs);
            }
        }

        // per tick (end of ApplySetEffects): 11469 spell grants, the 11126 aura, 16208 낙뢰 spawn / pull, freeze ends
        void UpdateElementStatus()
        {
            bool aura = false;

            foreach (var p in Players)
            {
                if ((TickIndex % 6) == 0 && ElAlive(p) && RaidPcLoadout.TierWorn(p, RaidSetEffects.NatureGuardian, 0))
                {
                    ElSpellGrants(p);
                }

                if (ElAlive(p) && RaidPcLoadout.TierWorn(p, RaidSetEffects.NatureGuardian, 1))
                {
                    aura = true;
                }

                if (p.ElLightTick >= 0)
                {
                    ElLightning(p);
                }
            }

            for (int i = 0; i < NabelObjectives.Count; i++)
            {
                var o = NabelObjectives[i];

                if (o.Kind != NabelObjectiveKind.CorridorMob)
                {
                    continue;
                }

                if (o.FrozenUntilTick > 0 && o.FrozenUntilTick == TickIndex)
                {
                    if (o.Active)
                    {
                        Emit2("StatusFreezeBreak", o.Position, o.Id, -1).RoomId = o.RoomId;
                    }
                } // R_CONDITION_FREEZE_BREAK
                if (!aura)
                {
                    o.AuraTicks = 0;
                    continue;
                }

                ElAura(o);
            }
        }

        void ElSpellGrants(PlayerState p)
        {
            if (p.SetObjects == null)
            {
                return;
            }

            bool hurricaneNow = p.SetHurricaneUntil > TickIndex
                && p.SetHurricaneReady == TickIndex + RaidSetEffects.Ticks(RaidSetEffects.HurricaneCooltimeMs);

            for (int g = 0; g < RaidElementRules.SpellGrantPo.Length; g++)
            {
                int k = RaidElementRules.SpellGrantElement[g];

                if (TickIndex < ElSpellReady(p, g) || (p.ElSpellKind == k && TickIndex < p.ElSpellUntil))
                {
                    continue; // [cooltime] / [not my appendage]
                }

                if (!ElOwnObjectNear(p, RaidElementRules.SpellGrantPo[g]))
                {
                    continue;
                }

                SetElSpellReady(p, g, TickIndex + RaidSetEffects.Ticks(RaidElementRules.SpellGrantCoolMs));
                p.ElSpellKind = k;
                p.ElSpellUntil = TickIndex + RaidSetEffects.Ticks(RaidElementRules.SpellGrantMs);

                if (p.SetHurricaneUntil > TickIndex)
                {
                    p.SetHurricaneUntil = TickIndex; // [remove appendage] 337
                }

                if (hurricaneNow)
                {
                    p.ElSpellUntil = TickIndex; // the 허리케인 block comes later in the data and removes the grant again
                }

                var e = Emit2("ElementGrant", p.Position, k, -1);
                e.SourceId = p.Id;
                e.Skill = RaidElementRules.SpellGrantMs;
                e.RoomId = p.RoomId;
            }
        }

        static int ElSpellReady(PlayerState p, int g) => g == 0
            ? p.ElSpellReady0
            : g == 1 ? p.ElSpellReady1 : g == 2 ? p.ElSpellReady2 : p.ElSpellReady3;

        static void SetElSpellReady(PlayerState p, int g, int v)
        {
            if (g == 0)
            {
                p.ElSpellReady0 = v;
            }
            else if (g == 1)
            {
                p.ElSpellReady1 = v;
            }
            else if (g == 2)
            {
                p.ElSpellReady2 = v;
            }
            else
            {
                p.ElSpellReady3 = v;
            }
        }

        // my live spell object of that po within 500 px (the object ring; 미확인 for 48610: the ring entry covers power_beam2 and its child)
        bool ElOwnObjectNear(PlayerState p, int po)
        {
            for (int s = 0; s < RaidSetEffects.ObjectSlots; s++)
            {
                int k = s * RaidSetEffects.ObjectStride;

                if ((int)p.SetObjects[k] != po || (int)p.SetObjects[k + 3] != p.RoomId)
                {
                    continue;
                }

                if (TickIndex - (int)p.SetObjects[k + 4] >= RaidSetEffects.Ticks(RaidSetEffects.ObjectLifeMs(po)))
                {
                    continue;
                }

                if (ElPx(p.Position, new Vector2(p.SetObjects[k + 1], p.SetObjects[k + 2])) < RaidElementRules.SpellGrantRangePx)
                {
                    return true;
                }
            }

            return false;
        }

        void ElAura(NabelObjective o)
        {
            if (!MobFreezable(o)
                || MobFrozen(o)
                || RaidElementRules.FreezeChance(RaidElementRules.AuraProb, RaidElementRules.MobLevel(o.Variant)) <= 0f)
            {
                o.AuraTicks = 0;
                return;
            }

            PlayerState owner = null;
            float best = float.MaxValue;

            foreach (var p in Players)
            {
                if (!RaidPcLoadout.TierWorn(p, RaidSetEffects.NatureGuardian, 1)
                    || !ElAlive(p)
                    || p.RoomId != o.RoomId)
                {
                    continue;
                }

                float d = ElPx(p.Position, o.Position);

                if (d <= RaidElementRules.AuraRangePx && d < best)
                {
                    best = d;
                    owner = p;
                }
            }

            if (owner == null)
            {
                o.AuraTicks = 0;
                return;
            }

            if (++o.AuraTicks < RaidSetEffects.Ticks(RaidElementRules.AuraHoldMs))
            {
                return;
            }

            o.AuraTicks = 0;
            TryFreeze(owner, o, RaidElementRules.AuraProb, RaidElementRules.AuraFreezeMs, 3);
        }

        void ElLightning(PlayerState p)
        {
            int age = TickIndex - p.ElLightTick;
            var at = new Vector2(p.ElLightX, p.ElLightY);

            if (age < 0)
            {
                return;
            }

            if (RaidPcLoadout.EffectSet(p) == RaidSetEffects.DragonKing)
            {
                BlueDragon(p, age, at);
                return;
            }

            if (age >= RaidSetEffects.Ticks(RaidElementRules.LightningLifeMs))
            {
                p.ElLightTick = -1;
                return;
            }

            if (age == 0)
            {
                AddZone(new AttackZone
                {
                    Center = at,
                    HalfSize = new Vector2(
                        RaidElementRules.LightningHalfXPx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        RaidElementRules.LightningHalfYPx * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    Shape = ZoneShape.Box,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidElementRules.LightningRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = SetLightningTag,
                    FromPlayer = true,
                    RoomId = p.ElLightRoom,
                    OwnerId = p.Id,
                    SourceAction = -3,
                    HitIndex = 0,
                    Skill = -1,
                    Facing = p.Facing,
                    Age = 0f
                });
                var e = Emit2("SetLightning", at, RaidElementRules.Overwhelming, -1);
                e.SourceId = p.Id;
                e.RoomId = p.ElLightRoom;
                e.Facing = p.Facing; // client: epiclightningfront / bottom + R_MON_ELEC_MULTI_HIT
            }

            // attraction toward the strike: ordinary mobs only (no boss, no elite / nightmare, not while airborne or frozen)
            float sx = RaidElementRules.LightningPullSpeedXPx * RaidPcSkills.HitScale / RaidPcSkills.PxX * FixedStep,
                sy = RaidElementRules.LightningPullSpeedYPx * RaidPcSkills.HitScale / RaidPcSkills.PxY * FixedStep;

            for (int i = 0; i < NabelObjectives.Count; i++)
            {
                var o = NabelObjectives[i];

                if (!o.Active
                    || o.Kind != NabelObjectiveKind.CorridorMob
                    || o.RoomId != p.ElLightRoom
                    || NabelMobElite(o.Variant)
                    || o.State == MobAir
                    || MobFrozen(o))
                {
                    continue;
                }

                float dx = (o.Position.x - at.x) * RaidPcSkills.PxX / RaidPcSkills.HitScale,
                    dy = (o.Position.y - at.y) * RaidPcSkills.PxY / RaidPcSkills.HitScale;

                if (Math.Abs(dx) > RaidElementRules.LightningPullXPx || Math.Abs(dy) > RaidElementRules.LightningPullYPx)
                {
                    continue;
                }

                float nx = o.Position.x + Mathf.Clamp(
                    at.x - o.Position.x,
                    -sx,
                    sx),
                    ny = o.Position.y + Mathf.Clamp(at.y - o.Position.y, -sy, sy);
                o.Position = new Vector2(Mathf.Clamp(nx, -7.5f, 7.5f), Mathf.Clamp(ny, -2.6f, 2.6f));
            }
        }

        // 2026-12-01 16204 [용왕의 승천] (16204/epic.etc [if] [attack success] [cooltime] 10000 [then] enemy -1 [passive object] 109128185):
        //  rising_sun/blue_normal.obj -> Action/Blue_normal.act: [TRIGGER] [CHECK TIME EX] 200 [REPEAT] 4 [IMMEDIATE] -> every enemy within
        //  [DISTANCE] <= 200 px of the object [APPEND HIT AT DAMAGER POS]; Blue_normal.atk [equipment object damage] 49275 (0.1 % units per hit,
        //  Research/ELEMENT-STATUS-DESIGN 5-1) x 4 hits = 19,710 % (the set text "청룡 승천 피해량 : 19,710%"), no element. 기본값 (미확인): the four
        //  checks at 0 / 200 / 400 / 600 ms (IMMEDIATE = the first at once). Look: BlueDragonFront_10 + Back_01 + Bottom_00 (client "SetBlueDragon").
        void BlueDragon(PlayerState p, int age, Vector2 at)
        {
            if (age >= RaidSetEffects.Ticks(RaidSetEffects.BlueDragonLifeMs))
            {
                p.ElLightTick = -1;
                return;
            }

            if (age == 0)
            {
                var e = Emit2("SetBlueDragon", at, RaidSetEffects.DragonKing, -1);
                e.SourceId = p.Id;
                e.RoomId = p.ElLightRoom;
                e.Facing = p.Facing;
            }

            for (int h = 0; h < RaidSetEffects.BlueDragonHits; h++)
            {
                if (age != RaidSetEffects.Ticks(h * RaidSetEffects.BlueDragonEveryMs))
                {
                    continue;
                }

                AddZone(new AttackZone
                {
                    Center = at,
                    HalfSize = new Vector2(
                        RaidSetEffects.BlueDragonRangePx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        RaidSetEffects.BlueDragonRangePx * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    Shape = ZoneShape.Ellipse,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = RaidSetEffects.BlueDragonRate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = RaidSetEffects.BlueDragonTag,
                    FromPlayer = true,
                    RoomId = p.ElLightRoom,
                    OwnerId = p.Id,
                    SourceAction = -4,
                    HitIndex = h,
                    Skill = -1,
                    Facing = p.Facing,
                    Age = 0f
                });
            }
        }
    }
}
