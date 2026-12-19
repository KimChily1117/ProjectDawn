#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v140 (user 2026-11-12: "스텟 시스템이랑 장비까지 다 가지고오자. 장비는 임의로 가지고와줘", "원작 그대로 적용"): the character's PC stats and
    //  original equipment (Tools/ImportPcEquipment.py -> RaidPcLoadout.Generated.cs, Resources/PcEquipment/<job>.json).
    //   base: character/swordman/swordman.chr [initial value] + 114 x [growtype 4] (the Berserker block: its awakenings 85 / 238 / 340)
    //   equipment: the level-115 epic set "짙은 그림자" (16201, 11 parts) + epic greatsword "서사시의 영웅담 - 대검" (chosen: "장비는 임의로")
    //  2026-11-30 (user: "장비의 추가 힘·지능·공격력도 원본처럼 넣어줘"): the generated item numbers are base + [add *] totals for 힘 / 지능 /
    //   체력 / 정신력 / 물리·마법·독립 공격력 / 방어력 (the same ItemStatParser adds each [add *] to its base field, Tools/ImportPcEquipment.py);
    //   armour / accessory / special pieces' attack and the group sets' block stats add to the character totals (Compute).
    //  Applied to combat (same rule on the server and offline, by job, at encounter start -- Apply):
    //   * attack / move / cast speed: the items' [attack speed] / [move speed] / [cast speed] plus [add attack speed] / [add move speed] /
    //   * damage: the original 힘 term (1 + 힘 / 250) relative to the loadout's own 힘, so the set is the reference (factor 1) and a
    //     temporary 힘 gain (카잔 +131) raises damage by the original ratio. The absolute scale (weapon 물리 공격력 x 힘 x the skill %)
    //     waits for the boss HP step (user: boss HP later), as the PC buff multipliers do.
    //  Not applied (formula or condition not confirmed; listed in the window and Research/pc-equipment-20261112/README.md):
    //   [add * critical hit], [equipment damage] (피해 증가), [equipment buff], [skill bonus rate], [skill cooltime reduce], set-point effects,
    //   elemental attack, critical rate, defence (the server's armor value stays until the original defence-rate step), HP / MP pools.
    // PC equipment round 2 (user decisions 2026-11-19): the Muse has a PC loadout too (archer.chr [growtype 2]); each fighter chooses a
    //  selectable set (SetDef, Tools/ImportPcEquipment.py) and fights with the equipped weapon numbers (CollectionWeapons,
    //  Tools/RegisterPcWeapons.py). Damage = DamageFactor relative to the job default loadout (factor 1 = the measured boss HP tables).
    //  Lv85 set pieces / weapons are scaled by Lv85CorrectionScale (user-approved NON-ORIGINAL correction, see the generated table).
    public static partial class RaidPcLoadout
    {
        // Reserved low word: no complete base set. Group bits still describe
        // completed 3/5-piece groups. The actual item IDs travel in FarmGear.
        public const int Individual = 65535;
        public static string EquipmentSlot(int id)
        {
            if (id == 100 || id == FarmEquipment.CoatId) return "coat";
            if (id == 101 || id == FarmEquipment.BootsId) return "shoes";
            if (id >= FarmEquipment.FirstWeaponId && id < FarmEquipment.FirstWeaponId + 5) return "weapon";
            return ItemById(id)?.Slot;
        }

        // A value type keeps prediction, checkpoints and revivals independent.
        public struct EquippedParts : IEquatable<EquippedParts>
        {
            public int coat, shoulder, pants, belt, shoes, amulet, wrist, ring, support, magicstone, earring;

            public bool Equals(EquippedParts other) =>
                coat == other.coat &&
                shoulder == other.shoulder &&
                pants == other.pants &&
                belt == other.belt &&
                shoes == other.shoes &&
                amulet == other.amulet &&
                wrist == other.wrist &&
                ring == other.ring &&
                support == other.support &&
                magicstone == other.magicstone &&
                earring == other.earring;
            public override bool Equals(object other) => other is EquippedParts parts && Equals(parts);
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 31 + coat;
                    hash = hash * 31 + shoulder;
                    hash = hash * 31 + pants;
                    hash = hash * 31 + belt;
                    hash = hash * 31 + shoes;
                    hash = hash * 31 + amulet;
                    hash = hash * 31 + wrist;
                    hash = hash * 31 + ring;
                    hash = hash * 31 + support;
                    hash = hash * 31 + magicstone;
                    hash = hash * 31 + earring;
                    return hash;
                }
            }

            public void Put(int id)
            {
                switch (EquipmentSlot(id))
                {
                    case "coat": coat = id; break;
                    case "shoulder": shoulder = id; break;
                    case "pants": pants = id; break;
                    case "belt": belt = id; break;
                    case "shoes": shoes = id; break;
                    case "amulet": amulet = id; break;
                    case "wrist": wrist = id; break;
                    case "ring": ring = id; break;
                    case "support": support = id; break;
                    case "magicstone": magicstone = id; break;
                    case "earring": earring = id; break;
                }
            }

            public bool Contains(int id) => id != 0 && (
                coat == id ||
                shoulder == id ||
                pants == id ||
                belt == id ||
                shoes == id ||
                amulet == id ||
                wrist == id ||
                ring == id ||
                support == id ||
                magicstone == id ||
                earring == id);

            public List<int> Items()
            {
                var items = new List<int>(11);
                if (coat != 0) items.Add(coat);
                if (shoulder != 0) items.Add(shoulder);
                if (pants != 0) items.Add(pants);
                if (belt != 0) items.Add(belt);
                if (shoes != 0) items.Add(shoes);
                if (amulet != 0) items.Add(amulet);
                if (wrist != 0) items.Add(wrist);
                if (ring != 0) items.Add(ring);
                if (support != 0) items.Add(support);
                if (magicstone != 0) items.Add(magicstone);
                if (earring != 0) items.Add(earring);
                return items;
            }

            bool Complete(int[] pieces)
            {
                if (pieces.Length == 0) return false;
                foreach (int id in pieces) if (!Contains(id)) return false;
                return true;
            }

            public int SetId()
            {
                int full = Individual, armor = 0, accessory = 0, special = 0;
                foreach (var set in Sets)
                    if (Complete(set.Pieces)) { full = set.Id; break; }
                foreach (var g in GroupSets)
                    if (Complete(g.Pieces))
                    {
                        if (g.Group == 1) armor = g.Id;
                        if (g.Group == 2) accessory = g.Id;
                        if (g.Group == 3) special = g.Id;
                    }
                if ((armor | accessory | special) == 0) return full;
                return Pack(Individual, armor, accessory, special);
            }
        }

        public struct FarmEquipment
        {
            public const int CoatId = 909190004, BootsId = 909190005, FirstWeaponId = 909190010;
            public bool Coat, Boots, Weapon;
            public EquippedParts Parts;
            public int Reinforcement;

            public void Include(int templateId, int upgrade)
            {
                Parts.Put(templateId);
                Coat |= templateId == CoatId;
                Boots |= templateId == BootsId;
                Weapon |= templateId >= FirstWeaponId && templateId < FirstWeaponId + 5;
                Reinforcement = Math.Max(
                    Reinforcement,
                    Math.Min(RaidUpgradeTable.MaxStep, upgrade)); // 2026-11-30 probability reinforcement up to +20
            }
            public float FinalRate => Coat && Boots ? 1.06f : 1f;
        }

        public struct Stats
        {
            public float Hp, Mp, Str, Int, Vit, Spr;
        }

        public sealed class Item
        {
            public int Id;
            public string Slot;
            public int Level, JobMask;
            public float Str,
                Int,
                Vit,
                Spr,
                PhysicalAttack,
                MagicalAttack,
                IndependentAttack,
                PhysicalDefense,
                MagicalDefense,
                AttackSpeed,
                MoveSpeed,
                CastSpeed,
                HpMax,
                MpMax;
        }

        public sealed class SetDef
        {
            public int Id;
            public string Name;
            public int Level;
            public int[] Pieces;
            public int BerserkerWeapon, MuseWeapon;
            public float FinalDamagePercent;
            public int Element;
            public int[] TierSets, TierPieces, LinkedWeapons;
        }

        public sealed class Scale
        {
            public int Id;
            public float Str, Int, Spr, PhysicalAttack, MagicalAttack, IndependentAttack;
        }

        // 2026-11-30 Lv85 / Lv90 group sets (Tools/ImportGroupSets.py): Group 1 armour (5) / 2 accessory (3) / 3 special (3)
        //  2026-11-30: + the always-on stat tags of the set blocks (힘/지능/체력/정신력, 물리/마법/독립 공격력, HP/MP MAX, [add *] forms summed)
        public sealed class GroupSetDef
        {
            public int Id, Level, Group, Index;
            public string Name;
            public int[] Pieces;
            public float[] FinalDamage;
            public float AttackSpeed, MoveSpeed, CastSpeed, Str, Int, Vit, Spr, PhysicalAttack, MagicalAttack, IndependentAttack, HpMax, MpMax;
        }

        // 2026-12-10 (user "아이템 전체 옵션 활성화"): a group-set piece's own always-on options (Tools/ImportGroupSets.py + Tools/EquAbilityImport.py):
        //  the 30 Lv85 armour copies take them from their [import ability script] source (Source = that piece); the other group-set pieces'
        //  own options too (2026-12-10 user "다른 그룹 세트도 원작대로 다 켜"; Tools/ImportGroupSets.py OWN_PIECE_OPTIONS, Source = 0). FinalDamage multiplies in FinalRate; MpCost is data only (no skill MP-cost hook in the sim yet -- 미적용).
        public sealed class PieceOptionDef
        {
            public int Id, Source;
            public float[] FinalDamage, MpCost;
            public string[] Unapplied;
        }

        static Dictionary<int, PieceOptionDef> pieceOptionsById;

        public static PieceOptionDef PieceOption(int id)
        {
            if (pieceOptionsById == null)
            {
                var d = new Dictionary<int, PieceOptionDef>();

                foreach (var o in PieceOptions)
                {
                    d[o.Id] = o;
                }

                pieceOptionsById = d;
            }

            PieceOptionDef r;
            return pieceOptionsById.TryGetValue(id, out r) ? r : null;
        }

        // a fighter's resolved PC equipment numbers: base + set pieces (Lv85 correction applied) + weapon
        //  Weapon* = the character's 물리 / 마법 / 독립 공격력: the weapon's own + (2026-11-30) the other worn pieces' and set blocks' attack
        //  (Equip* = that non-weapon part, kept apart so a weapon-only multiplier -- farm reinforcement -- does not scale it)
        public struct Loadout
        {
            public Stats Stat;
            public float WeaponPhysical,
                WeaponMagical,
                WeaponIndependent,
                AttackSpeed,
                MoveSpeed,
                CastSpeed,
                PhysicalDefense,
                EquipPhysical,
                EquipMagical,
                EquipIndependent;
            public int Set, Weapon;
        }
        // 카잔 (Swordman/Khazan.skl) at the level a level-115 character can learn (req 5, range 3 -> 10): [level info] col 0 힘 +131 (col 1 지능 +131),
        //  [static data] 3 = 12000 ms x .001 duration, [static data] 1 = 250 px area; the circle appears at khazan.ani's SM_GHOST_KAZHAN (.32 s)
        public const float KazanStr = 131f, KazanSeconds = 12f, KazanRangePx = 250f, KazanSummonAt = .32f;
        static readonly Dictionary<int, Item> ItemsById = new Dictionary<int, Item>();
        static readonly Dictionary<int, SetDef> SetsById = new Dictionary<int, SetDef>();
        static readonly Dictionary<int, Scale> ScalesById = new Dictionary<int, Scale>();
        static readonly Dictionary<int, GroupSetDef> GroupSetsById = new Dictionary<int, GroupSetDef>();
        static readonly Dictionary<(int, int), GroupSetDef> GroupByIndex = new Dictionary<(int, int), GroupSetDef>();

        // PcSetId packing (2026-11-30): low 16 bits = the full (11-part) set; armour group index << 16 (5 bits), accessory << 21 (3 bits),
        //  special << 24 (2 bits); index 0 = that group comes from the full set. A packed id keeps every old id valid (no group = same number).
        static int Shift(int group) => group == 1 ? 16 : group == 2 ? 21 : 24;

        static int Mask(int group) => group == 1 ? 31 : group == 2 ? 7 : 3;

        //  2026-12-01 fix: the 구원의 이기 token 85000 (0x14C08) is above 16 bits, so the packing read it as base 19464 + armour group 1 (11198) and
        //  ResolveSet turned it into 16201 + 불타오르는 마력 (이기 options off since 2026-11-30). A plain set id is now never unpacked; 85000 with a
        //  group set cannot be packed (Pack keeps the group bits on 85000 & 0xFFFF, which resolves to the default set -- 미지원, reported).
        static bool PlainSet(int packed) => packed > 0xFFFF && SetsById.ContainsKey(packed);

        public static int BaseSet(int packed) => PlainSet(packed) ? packed : packed & 0xFFFF;

        public static bool HasGroups(int packed) => !PlainSet(packed) && (packed >> 16) != 0;

        public static GroupSetDef GroupSetById(int id)
        {
            GroupSetDef g;
            return GroupSetsById.TryGetValue(id, out g) ? g : null;
        }

        public static GroupSetDef GroupPart(int packed, int group)
        {
            if (PlainSet(packed))
            {
                return null;
            }

            GroupSetDef g;
            int i = (packed >> Shift(group)) & Mask(group);
            return i != 0 && GroupByIndex.TryGetValue((group, i), out g) ? g : null;
        }

        public static int Pack(int baseSet, int armor, int accessory, int special)
        {
            int v = baseSet & 0xFFFF;
            var parts = new[] { armor, accessory, special };

            for (int grp = 1; grp <= 3; grp++)
            {
                var g = GroupSetById(parts[grp - 1]);

                if (g != null && g.Group == grp)
                {
                    v |= g.Index << Shift(grp);
                }
            }

            return v;
        }

        // the set whose own set effects (procs, tiers, 115 set-point speed) are live: only a full set worn without group replacements
        public static int EffectSet(int packed) => HasGroups(packed) || BaseSet(packed) == Individual ? 0 : packed;

        public static int EffectSet(PlayerState p) => p == null ? 0 : EffectSet(p.PcSetId);

        // 2026-12-17 pieces are worn one by one: a Lv85 set (TierPieces 5 / 3 / 5) leaves room for another group's set, and completing that
        //  one turns PcSetId into Individual. Each tier is therefore read from the pieces, not from the packed id, so worn sets never
        //  switch each other off. A fighter without a piece list (set token, bots, old snapshots) keeps the packed id + PcSetTiers.
        static bool HasParts(PlayerState p) => !p.FarmGear.Parts.Equals(default(EquippedParts));

        public static bool TierWorn(PlayerState p, int set, int tier)
        {
            if (p == null) return false;
            if (!HasParts(p) || EffectSet(p) == set) return EffectSet(p) == set && SetTierActive(p, tier);
            var def = SetById(set);
            return def != null && TierComplete(def, p.FarmGear.Parts, tier)
                && (def.LinkedWeapons.Length == 0 || Array.IndexOf(def.LinkedWeapons, p.PcWeaponId) >= 0);
        }

        // Pieces lists the tiers one after the other (11469: five armour pieces, then the three 11126 accessories)
        static bool TierComplete(SetDef def, EquippedParts parts, int tier)
        {
            if (tier >= def.TierPieces.Length) return false;
            int first = 0;
            for (int i = 0; i < tier; i++) first += def.TierPieces[i];
            for (int i = first; i < first + def.TierPieces[tier]; i++)
                if (!parts.Contains(def.Pieces[i])) return false;
            return true;
        }

        // a Lv85 set whose every piece is worn next to another group's set (PcSetId = Individual); its final damage stays
        static SetDef CompleteLowSet(EquippedParts parts)
        {
            foreach (var set in Sets)
            {
                if (set.Level >= 115 || set.TierPieces.Length == 0) continue;
                bool all = true;
                foreach (int id in set.Pieces) all &= parts.Contains(id);
                if (all) return set;
            }
            return null;
        }

        // the pieces actually worn: the full set's pieces, those of a replaced slot group swapped for the group set's
        public static List<int> WornPieces(int packed, EquippedParts parts = default)
        {
            if (BaseSet(packed) == Individual || !parts.Equals(default(EquippedParts))) return parts.Items();
            var full = SetById(BaseSet(packed));
            var worn = new List<int>();

            if (full != null)
            {
                foreach (int id in full.Pieces)
                {
                    var it = ItemById(id);

                    if (it == null || GroupPart(packed, SlotGroup(it.Slot)) == null)
                    {
                        worn.Add(id);
                    }
                }
            }

            for (int grp = 1; grp <= 3; grp++)
            {
                var g = GroupPart(packed, grp);

                if (g != null)
                {
                    worn.AddRange(g.Pieces);
                }
            }

            return worn;
        }

        // a set id of either kind -> its pieces (full set: its own list; group set: its 3 / 5 pieces); null = unknown
        public static int[] PiecesOf(int id)
        {
            var s = SetById(id);

            if (s != null)
            {
                return s.Pieces;
            }

            var g = GroupSetById(id);
            return g?.Pieces;
        }

        // the default full set worn with only this group set (shop preview)
        public static int PackSingle(int groupSet)
        {
            var g = GroupSetById(groupSet);
            return g == null ? DefaultSet : Pack(DefaultSet, g.Group == 1 ? g.Id : 0, g.Group == 2 ? g.Id : 0, g.Group == 3 ? g.Id : 0);
        }

        public static int SlotGroup(string slot) => slot == "amulet" || slot == "wrist" || slot == "ring"
            ? 2
            : slot == "support" || slot == "magicstone" || slot == "earring" ? 3 : 1;

        // final damage of the worn sets: the full set's own (only when intact) x every always-on block of each group set.
        //  미확인: how several "final damage N%" sources stack in the engine (ENGINE-Q8 Q3) -- multiplied here.
        //  2026-12-01: x the 115 set's set-point 최종 데미지 x(1 + rate / 100), ABSOLUTE (user decision 2026-12-01 "그대로 곱하고 HP는 유지", later "보스 HP를 목표 시간에 맞춤" -- see RaidSkillRates.OriginalPerSim; RaidSetEffects.SetPointRate; Namuwiki 데미지 계산 공식 4.8: the
        //  최종 데미지 % sources multiply -- the product kept here) and the intact set's always-on tier final damage (16206 +3 %). The set-point
        //  rate follows the base 115 set even when a group set replaces some slots (기본값: a broken 115 set keeps its base set's rate, so mixing
        //  in a group set never raises it above the intact set; the original would drop to a lower point tier -- not modelled).
        public static float FinalRate(int packed, EquippedParts parts = default)
        {
            float r = 1f;
            var full = SetById(BaseSet(packed));

            if (full != null && !HasGroups(packed))
            {
                r *= 1f + full.FinalDamagePercent / 100f;
            }

            for (int grp = 1; grp <= 3; grp++)
            {
                var g = GroupPart(packed, grp);

                if (g != null)
                {
                    foreach (float f in g.FinalDamage)
                    {
                        r *= 1f + f / 100f;
                    }

                    // 2026-12-10: + each piece's own always-on 최종 데미지 from its [import ability script] source (original values,
                    //  multiplied like the other 최종 데미지 sources; project rule 2026-12-01: Lv85 epics keep every original option)
                    foreach (int id in g.Pieces)
                    {
                        var po = PieceOption(id);

                        if (po?.FinalDamage != null)
                        {
                            foreach (float f in po.FinalDamage)
                            {
                                r *= 1f + f / 100f;
                            }
                        }
                    }
                }
            }

            if (BaseSet(packed) == Individual)
            {
                foreach (int id in parts.Items())
                {
                    var piece = ItemById(id);
                    if (piece == null) continue;
                    r *= RaidSetEffects.PieceFinalRate(piece.Slot);
                    // Group piece options already applied above for complete groups.
                    if (GroupPart(packed, SlotGroup(piece.Slot)) != null) continue;
                    var bonuses = PieceOption(id)?.FinalDamage;
                    if (bonuses != null) foreach (float value in bonuses) r *= 1f + value / 100f;
                }
                var low = CompleteLowSet(parts);
                return low == null ? r : r * (1f + low.FinalDamagePercent / 100f) * RaidSetEffects.TierAnchorRate(low);
            }
            r *= RaidSetEffects.SetPointRate(BaseSet(packed)) * RaidSetEffects.TierFinalRate(EffectSet(packed));

            // 2026-12-01 user: + the 11 per-piece 115 values (x103.498) and the project tier anchor for Lv85 full tokens (RaidSetEffects.TierAnchorRate)
            if (full != null)
            {
                r *= RaidSetEffects.AllPiecesRate * RaidSetEffects.TierAnchorRate(full);
            }

            return r;
        }
        // the final rate of the job default loadout (16201): a fighter without an applied loadout (offline / tests with PcLoadout off, the
        //  room-mob HP reference) deals the default set's damage, as AttackStats already gives it the default weapon / stat
        public static float DefaultFinalRate { get; private set; } = 1f; // set at the end of the static constructor (after the set tables)
        static readonly Loadout[] Reference = new Loadout[(int)CharacterJob.FemaleNenMaster + 1];

        static RaidPcLoadout()
        {
            foreach (var i in CollectionWeapons)
            {
                ItemsById[i.Id] = i;
            }

            // 2026-11-30: the new jobs' level-115 original weapons (Tools/RegisterNewJobWeapons.py); an id the Berserker collection already has
            //  keeps its numbers and gains the new job's bit
            foreach (var i in NewJobWeapons)
            {
                Item have;

                if (ItemsById.TryGetValue(i.Id, out have))
                {
                    have.JobMask |= i.JobMask;
                }
                else
                {
                    ItemsById[i.Id] = i;
                }
            }

            foreach (var i in SetItems)
            {
                ItemsById[i.Id] = i;
            }

            foreach (var s in Sets)
            {
                SetsById[s.Id] = s;
            }

            foreach (var c in Lv85CorrectionScale)
            {
                ScalesById[c.Id] = c;
            }

            foreach (var i in GroupSetItems)
            {
                if (!ItemsById.ContainsKey(i.Id))
                {
                    ItemsById[i.Id] = i;
                }
            }

            foreach (var c in GroupSetScale)
            {
                ScalesById[c.Id] = c;
            }

            foreach (var g in GroupSets)
            {
                GroupSetsById[g.Id] = g;
                GroupByIndex[(g.Group, g.Index)] = g;
            }

            foreach (var kv in GroupItemNames)
            {
                if (!ItemNames.ContainsKey(kv.Key))
                {
                    ItemNames[kv.Key] = kv.Value;
                }
            }

            ItemsById[401000102] = new Item
            {
                Id = 401000102,
                Slot = "weapon",
                JobMask = 4,
                Level = 1,
                PhysicalAttack = 11f,
                MagicalAttack = 14f,
                IndependentAttack = 20f,
                AttackSpeed = 0f,
                CastSpeed = 2f
            };
            ItemsById[406030091] = new Item
            {
                Id = 406030091,
                Slot = "weapon",
                JobMask = 8,
                Level = 1,
                PhysicalAttack = 11f,
                MagicalAttack = 14f,
                IndependentAttack = 20f,
                AttackSpeed = -10f,
                CastSpeed = 0f
            };
            ItemsById[402000089] = new Item
            {
                Id = 402000089,
                Slot = "weapon",
                JobMask = 16,
                Level = 1,
                PhysicalAttack = 11f,
                MagicalAttack = 14f,
                IndependentAttack = 20f,
                AttackSpeed = 10f,
                CastSpeed = 2f
            };

            for (int i = 0; i < Reference.Length; ++i)
            {
                var job = (CharacterJob)i;
                Reference[i] = ComputeGear(job, DefaultSet, DefaultWeapon(job)); // equipment only: the reference loadout is measured against it
            }

            DefaultFinalRate = FinalRate(DefaultSet);
        }

        // round 2 (2026-11-19): both jobs fight with a PC loadout (the Muse = archer.chr [growtype 2] + the same 16201 parts + 서사시의 영웅담 - 선현궁)
        public static bool Has(CharacterJob job) => (uint)job < Reference.Length;

        public static Stats Base(CharacterJob job)
        {
            switch (job)
            {
                case CharacterJob.Berserker:
                    return BerserkerBase;
                case CharacterJob.Muse:
                    return MuseBase;
                case CharacterJob.FemaleDarkTemplar:
                    return new Stats { Hp = 6210f, Mp = 5050f, Str = 614f, Int = 840f, Vit = 614f, Spr = 840f };
                case CharacterJob.FemaleElementalist:
                    return new Stats { Hp = 5020f, Mp = 6240f, Str = 611.5f, Int = 842.5f, Vit = 611.5f, Spr = 842.5f };
                case CharacterJob.FemaleNenMaster:
                    return new Stats { Hp = 6240f, Mp = 5020f, Str = 614.5f, Int = 839.5f, Vit = 614.5f, Spr = 839.5f };
                default:
                    return new Stats();
            }
        }

        public static int DefaultWeapon(CharacterJob job)
        {
            switch (job)
            {
                case CharacterJob.Berserker:
                    return BerserkerDefaultWeapon;
                case CharacterJob.Muse:
                    return MuseDefaultWeapon;
                case CharacterJob.FemaleDarkTemplar:
                    return DarkTemplarEpicWeapon; // 2026-11-30 was the Lv1 creation weapon 401000102
                case CharacterJob.FemaleElementalist:
                    return ElementalistEpicWeapon; // was 406030091
                case CharacterJob.FemaleNenMaster:
                    return NenMasterEpicWeapon; // was 402000089
                default:
                    return 0;
            }
        }

        static int JobBit(CharacterJob job) => Has(job) ? 1 << (int)job : 0;

        public static Item ItemById(int id)
        {
            Item i;
            return ItemsById.TryGetValue(id, out i) ? i : null;
        }

        public static SetDef SetById(int id)
        {
            SetDef s;
            return SetsById.TryGetValue(id, out s) ? s : null;
        }

        // 2026-11-29: the three new jobs are dealers like the Berserker (user) -- every dealer set (one with a Berserker weapon) is
        //  theirs too, paired with their own default weapon (no original set weapon of their weapon type is imported).
        public static int SetWeapon(CharacterJob job, SetDef s) => s == null
            ? 0
            : job == CharacterJob.Muse
                ? s.MuseWeapon
                : job == CharacterJob.Berserker ? s.BerserkerWeapon : s.Id == DefaultSet || s.BerserkerWeapon != 0 ? DefaultWeapon(job) : 0;

        public static bool SetAllowed(CharacterJob job, int set) => SetWeapon(job, SetById(set)) != 0;

        public static bool WeaponAllowed(CharacterJob job, int weapon)
        {
            var i = ItemById(weapon);
            return i != null && i.Slot == "weapon" && (i.JobMask & JobBit(job)) != 0;
        }

        public static int ResolveSet(CharacterJob job, int set)
        {
            if (BaseSet(set) == Individual) return set;
            int v = SetAllowed(job, BaseSet(set)) ? BaseSet(set) : DefaultSet;

            for (int grp = 1; grp <= 3; grp++)
            {
                var g = GroupPart(set, grp);

                if (g != null)
                {
                    v |= g.Index << Shift(grp);
                }
            }

            return v;
        }

        // a weapon without original numbers (the Dawn 훈련용 items, nothing equipped) fights with the job default PC weapon
        public static int ResolveWeapon(CharacterJob job, int weapon) => WeaponAllowed(job, weapon) ? weapon : DefaultWeapon(job);

        static Scale ScaleOf(int id)
        {
            Scale c;
            return ScalesById.TryGetValue(id, out c) ? c : null;
        }

        static float Sc(float v, float f) => f > 0f ? v * f : v; // factor 0 = "not scaled" (the Lv85 side had none of that stat)
        // 2026-12-11 the worn equipment + the job's reference loadout (칭호 / 크리쳐 / 오라 / 아바타 옵션 / 엠블렘, RaidReferenceLoadout):
        //  its sums join the equipment's -- speeds in %, 힘 / 지능 / 체력 / 정신력, HP / MP MAX, the three attack kinds as non-weapon
        //  ([add equipment * attack]-like) attack; MP MAX % multiplies the summed pool. Off (PROJECT_DAWN_REFERENCE_LOADOUT=0) = ComputeGear.
        public static Loadout Compute(CharacterJob job, int set, int weapon)
        {
            return WithReference(job, ComputeGear(job, set, weapon));
        }

        static Loadout WithReference(CharacterJob job, Loadout t)
        {
            var r = RaidReferenceLoadout.Of(job);
            t.Stat.Str += r.Str;
            t.Stat.Int += r.Int;
            t.Stat.Vit += r.Vit;
            t.Stat.Spr += r.Spr;
            t.Stat.Hp += r.HpMax;
            t.Stat.Mp = (t.Stat.Mp + r.MpMax) * (1f + r.MpMaxPercent / 100f);
            t.AttackSpeed += r.AttackSpeed;
            t.MoveSpeed += r.MoveSpeed;
            t.CastSpeed += r.CastSpeed;
            t.PhysicalDefense += r.PhysicalDefense;
            t.EquipPhysical += r.PhysicalAttack;
            t.EquipMagical += r.MagicalAttack;
            t.EquipIndependent += r.IndependentAttack;
            t.WeaponPhysical += r.PhysicalAttack;
            t.WeaponMagical += r.MagicalAttack;
            t.WeaponIndependent += r.IndependentAttack;
            return t;
        }

        // the worn equipment alone (base + set pieces + group sets + weapon)
        public static Loadout ComputeGear(CharacterJob job, int set, int weapon, EquippedParts parts = default)
        {
            // real pieces of a set this job has no token for stay those pieces; only a bare id falls back to the default set
            bool foreign = BaseSet(set) != Individual && !HasGroups(set) && !parts.Equals(default(EquippedParts)) && !SetAllowed(job, BaseSet(set));
            set = foreign ? Individual : ResolveSet(job, set);
            weapon = ResolveWeapon(job, weapon);
            var t = new Loadout { Stat = Base(job), Set = set, Weapon = weapon };
            var def = SetById(BaseSet(set));

            foreach (int id in WornPieces(set, parts))
            {
                var i = ItemById(id);

                if (i == null)
                {
                    continue;
                }

                var grp = GroupPart(set, SlotGroup(i.Slot));
                // Lv85 / Lv90 correction of the piece's own set; a piece worn beside a complete set keeps its own, not that set's
                bool ofBase = def != null && Array.IndexOf(def.Pieces, id) >= 0;
                var setScale = ScaleOf(grp != null ? grp.Id : ofBase ? def.Id : i.Level < 115 ? TownSupplyCatalog.SetForPiece(id) : 0);
                t.Stat.Str += setScale != null ? Sc(i.Str, setScale.Str) : i.Str;
                t.Stat.Int += setScale != null ? Sc(i.Int, setScale.Int) : i.Int;
                t.Stat.Spr += setScale != null ? Sc(i.Spr, setScale.Spr) : i.Spr;
                t.Stat.Vit += i.Vit;
                t.Stat.Hp += i.HpMax;
                t.Stat.Mp += i.MpMax;
                t.AttackSpeed += i.AttackSpeed;
                t.MoveSpeed += i.MoveSpeed;
                t.CastSpeed += i.CastSpeed;
                t.PhysicalDefense += i.PhysicalDefense;
                t.EquipPhysical += i.PhysicalAttack;
                t.EquipMagical += i.MagicalAttack;
                t.EquipIndependent += i.IndependentAttack; // 2026-11-30 [add equipment * attack] of armour / accessories
            }

            // round 2: the 115 set-point epic tier "모든 속도" (attack / move / cast, RaidSetEffects.TierAllSpeedPercent)
            for (int grp = 1; grp <= 3; grp++)
            {
                var g = GroupPart(set, grp);

                if (g == null)
                {
                    continue; // 2026-11-30 group set options
                }

                t.AttackSpeed += g.AttackSpeed;
                t.MoveSpeed += g.MoveSpeed;
                t.CastSpeed += g.CastSpeed;
                t.Stat.Str += g.Str;
                t.Stat.Int += g.Int;
                t.Stat.Vit += g.Vit;
                t.Stat.Spr += g.Spr;
                t.Stat.Hp += g.HpMax;
                t.Stat.Mp += g.MpMax; // set-block stats (original, not Lv85-corrected)
                t.EquipPhysical += g.PhysicalAttack;
                t.EquipMagical += g.MagicalAttack;
                t.EquipIndependent += g.IndependentAttack;
                RaidSetEffects.GroupExtraSpeed(
                    g.Id,
                    ref t.AttackSpeed,
                    ref t.MoveSpeed,
                    ref t.CastSpeed); // 2026-12-01 12630 3-set [stat by condition] speeds
            }

            // PROJECT RULE -- USER DECISION 2026-12-01: a group set worn on a 115 base keeps the base set's full-set speed (16201 +15 %, 16204 +10 %,
            //  16208 +5 %) like its set point; other full-set effects (procs, range, 16206 +3 %) still need the intact set
            int speedSet = EffectSet(set) != 0 ? EffectSet(set) : RaidSetEffects.SetPointSkillBonus(BaseSet(set)) > 0f ? BaseSet(set) : 0;
            float tier = RaidSetEffects.TierAllSpeedPercent(speedSet);
            t.AttackSpeed += tier;
            t.MoveSpeed += tier;
            t.CastSpeed += tier;
            var w = ItemById(weapon);
            var ws = ScaleOf(weapon);

            if (w != null)
            {
                t.Stat.Str += ws != null ? Sc(w.Str, ws.Str) : w.Str;
                t.Stat.Int += ws != null ? Sc(w.Int, ws.Int) : w.Int;
                t.Stat.Spr += ws != null ? Sc(w.Spr, ws.Spr) : w.Spr;
                t.Stat.Vit += w.Vit;
                t.Stat.Hp += w.HpMax;
                t.Stat.Mp += w.MpMax;
                t.WeaponPhysical = ws != null ? Sc(w.PhysicalAttack, ws.PhysicalAttack) : w.PhysicalAttack;
                t.WeaponMagical = ws != null ? Sc(w.MagicalAttack, ws.MagicalAttack) : w.MagicalAttack;
                t.WeaponIndependent = ws != null ? Sc(w.IndependentAttack, ws.IndependentAttack) : w.IndependentAttack;
                t.AttackSpeed += w.AttackSpeed;
                t.MoveSpeed += w.MoveSpeed;
                t.CastSpeed += w.CastSpeed;

                // 2026-11-20 이기의 조력자 - 로크 with 구원의 이기 (weapon script [any body equipped] 100343176 -> [stat by parameter]
                //  equipment physical / magical attack % 15): the weapon's own attack +15 % (독립 공격력 +18 % is not a term here)
                if (Array.IndexOf(SetById(RaidSetEffects.IkiHelpers).LinkedWeapons, weapon) >= 0
                    && WornPieces(set, parts).Contains(RaidSetEffects.Rok))
                {
                    t.WeaponPhysical *= 1f + RaidSetEffects.IkiRokWeaponAttack;
                    t.WeaponMagical *= 1f + RaidSetEffects.IkiRokWeaponAttack;
                }
            }

            t.WeaponPhysical += t.EquipPhysical;
            t.WeaponMagical += t.EquipMagical;
            t.WeaponIndependent += t.EquipIndependent;
            return t;
        }

        public static Loadout Compute(CharacterJob job, int set, int weapon, FarmEquipment farm)
        {
            var t = WithReference(job, ComputeGear(job, set, weapon, farm.Parts));

            if (farm.Coat)
            {
                t.Stat.Str += 50;
                t.Stat.Int += 50;
                t.Stat.Spr += 80;
            }

            if (farm.Boots)
            {
                t.Stat.Str += 20;
                t.Stat.Int += 20;
                t.Stat.Spr += 40;
                t.MoveSpeed += 4;
            }

            if (farm.Coat && farm.Boots)
            {
                t.AttackSpeed += 4;
                t.CastSpeed += 4;
            }

            float rate = 1f + (farm.Weapon
                ? .12f
                : 0f) + .02f * farm.Reinforcement; // the weapon's own attack only (not the armour / set-block part)
            t.WeaponPhysical = (t.WeaponPhysical - t.EquipPhysical) * rate + t.EquipPhysical;
            t.WeaponMagical = (t.WeaponMagical - t.EquipMagical) * rate + t.EquipMagical;
            t.WeaponIndependent = (t.WeaponIndependent - t.EquipIndependent) * rate + t.EquipIndependent;
            return t;
        }

        // the job damage stat pair: 물리공격 (Berserker, charactercreatemode [character attack type] 0) = weapon 물리 공격력 + 힘;
        //  마법공격 (Muse, attack type 1) = weapon 마법 공격력 + 지능. The (1 + stat / 250) term is the project v140 original-stat term; that
        //  the weapon attack multiplies it is the v140 README plan ("무기 물리 공격력 x 힘 x 스킬 %") -- the engine formula itself is 미확인.
        public static float MainStat(CharacterJob job, Loadout t) => job == CharacterJob.Berserker ? t.Stat.Str : t.Stat.Int;

        public static float WeaponAttack(CharacterJob job, Loadout t) => job == CharacterJob.Berserker ? t.WeaponPhysical : t.WeaponMagical;

        // damage of this loadout relative to the job default loadout (16201 + default weapon = factor 1, so the measured boss HP tables hold);
        //  a set option "최종 데미지 N% 증가" multiplies once (the only such source applied, so no summation rule is needed)
        public static float DamageFactor(CharacterJob job, int set, int weapon) => DamageFactor(job, set, weapon, default);

        public static float DamageFactor(CharacterJob job, int set, int weapon, FarmEquipment farm)
        {
            if (!Has(job))
            {
                return 1f;
            }

            var t = Compute(job, set, weapon, farm);
            var r = Reference[(int)job];
            float rel = WeaponAttack(job, t) * (1f + MainStat(job, t) / 250f) / Math.Max(
                1f,
                WeaponAttack(job, r) * (1f + MainStat(job, r) / 250f));
            return rel * FinalRate(t.Set, farm.Parts) * farm.FinalRate * RaidReferenceLoadout.Of(job).FinalRate / DefaultFinalRate; // 2026-12-01: FinalRate is absolute now (x511.5 for 16201) -- the factor stays relative to the default loadout
        }

        // data plumbing for the triggered set effects (a later task): bit k = the set k-th original [piece set ability] tier is on. The pieces
        //  are always worn complete; the 구원의 이기 link needs its weapon. 115 sets have no decoded tier (setpointinfo.cos 미해석) -> 0.
        public static int TierMask(CharacterJob job, int set, int weapon)
        {
            if (HasGroups(set))
            {
                return 0; // 2026-11-30: a full set's tiers need all of its pieces
            }

            var s = SetById(ResolveSet(job, set));
            if (s == null) return 0;
            weapon = ResolveWeapon(job, weapon);
            int mask = 0;

            for (int k = 0; k < s.TierSets.Length; k++)
            {
                bool on = true; // every listed piece of the set is worn (the set is chosen whole)
                if (s.LinkedWeapons.Length > 0 && Array.IndexOf(s.LinkedWeapons, weapon) < 0)
                {
                    on = false;
                }

                if (on)
                {
                    mask |= 1 << k;
                }
            }

            return mask;
        }

        public static bool SetTierActive(PlayerState p, int tier) => p != null && (p.PcSetTiers & (1 << tier)) != 0;

        // default-loadout views (the character window before a set is known, tests)
        public static Stats Totals(CharacterJob job) => Compute(job, DefaultSet, DefaultWeapon(job)).Stat;

        public static float PhysicalAttack(CharacterJob job) => Compute(job, DefaultSet, DefaultWeapon(job)).WeaponPhysical;

        public static float PhysicalDefense(CharacterJob job) => Compute(job, DefaultSet, DefaultWeapon(job)).PhysicalDefense;

        public static float AttackSpeedPercent(CharacterJob job) => Compute(job, DefaultSet, DefaultWeapon(job)).AttackSpeed;

        public static float MoveSpeedPercent(CharacterJob job) => Compute(job, DefaultSet, DefaultWeapon(job)).MoveSpeed;

        public static float CastSpeedPercent(CharacterJob job) => Compute(job, DefaultSet, DefaultWeapon(job)).CastSpeed;

        // the loadout combat numbers on a fighter (the server raid start and the offline host); p.PcSetId / p.PcWeaponId choose the set and
        //  the weapon (0 = default). Resolved ids, the damage factor, the damage stat and the tier flags are kept on the fighter (snapshot state).
        public static float BaseMana(CharacterJob job) =>
         job >= CharacterJob.FemaleDarkTemplar && job <= CharacterJob.FemaleNenMaster ? Base(job).Mp : RaidSimulation.PlayerMaxMp;

        // 2026-12-11 [MP MAX] options on the Berserker / Muse 500 pool (PROJECT_DAWN_MP_MAX_OPTIONS=0 turns it off)
        public static volatile bool MpMaxOptions = Environment.GetEnvironmentVariable("PROJECT_DAWN_MP_MAX_OPTIONS") != "0";

        public static void SetManaCapacity(PlayerState player, float maximum)
        {
            if (player.MaxMp == maximum)
            {
                return;
            }

            float fraction = player.MaxMp > 0f ? Math.Min(1f, Math.Max(0f, player.Mp / player.MaxMp)) : 1f;
            player.MaxMp = maximum;
            player.Mp = maximum * fraction;
        }

        public static void Apply(PlayerState p)
        {
            if (p == null || !Has(p.Job))
            {
                return;
            }

            // encounter entry applies the set id before the pieces are known, which turns a set without a token for this job into the
            //  default one; with the pieces here, the worn ones decide
            if (HasParts(p) && BaseSet(p.PcSetId) == DefaultSet)
            {
                foreach (int id in PiecesOf(DefaultSet))
                {
                    if (!p.FarmGear.Parts.Contains(id))
                    {
                        p.PcSetId = p.FarmGear.Parts.SetId();
                        break;
                    }
                }
            }

            var t = Compute(p.Job, p.PcSetId, p.PcWeaponId, p.FarmGear);

            if (p.Job >= CharacterJob.FemaleDarkTemplar && p.Job <= CharacterJob.FemaleNenMaster)
            {
                SetManaCapacity(p, t.Stat.Mp);
            }
            else if (MpMaxOptions && Reference[(int)p.Job].Stat.Mp > 0f)
            {
                // 2026-12-11 Berserker / Muse keep the 500 pool; the worn [MP MAX] options move it by the same ratio they move the
                //  original pool (growtype MP + [MP MAX] sums, the rule the three new jobs already use): default loadout = 500 exactly
                SetManaCapacity(p, RaidSimulation.PlayerMaxMp * t.Stat.Mp / Reference[(int)p.Job].Stat.Mp);
            }

            p.PcSetId = t.Set;
            p.PcWeaponId = t.Weapon;
            p.AttackSpeedScale = 1f + t.AttackSpeed / 100f;
            p.MoveSpeedScale = (1f + t.MoveSpeed / 100f)
                * (RaidPieceEffects.Enabled && WornPieces(t.Set, p.FarmGear.Parts).Contains(RaidPieceEffects.MorningStarBracelet)
                    ? RaidPieceEffects.MorningStarMove
                    : 1f); // 2026-12-11 샛별의 숨소리 [unique stat by condition] move speed % 3
            p.CastSpeedScale = 1f + t.CastSpeed / 100f; // 2026-11-30 the source casting phases (SkillBook.CastScaled) and buff casts
            p.PhysicalAttack = 100f; // the old Dawn weapon number no longer scales damage (defence stays until the original defence formula step)
            p.PcMainStat = MainStat(p.Job, t);

            if (p.Job == CharacterJob.Muse)
            {
                p.Muse.Spirit = Math.Max(0f, MuseRules.DawnSpiritReference + t.Stat.Spr - Reference[(int)p.Job].Stat.Spr);
            }

            p.PcDamageFactor = DamageFactor(p.Job, t.Set, t.Weapon, p.FarmGear);
            p.PcWeaponAttack = WeaponAttack(p.Job, t);
            p.PcFinalDamage = FinalRate(t.Set, p.FarmGear.Parts) * p.FarmGear.FinalRate * RaidReferenceLoadout.Of(p.Job).FinalRate; // 2026-11-20 AttackTerm; 2026-12-11 x the reference loadout's 최종 데미지 % (칭호 / 크리쳐)
            p.PcSetTiers = TierMask(p.Job, t.Set, t.Weapon);
        }

        public static void Apply(RaidSimulation s)
        {
            if (s != null)
            {
                foreach (var p in s.Players)
                {
                    Apply(p);
                }
            }
        }

        // 카잔 area: one per caster (a recast moves it); a fighter inside any live area gets +131 힘 (the same buff does not stack)
        public static bool InKazan(RaidSimulation s, PlayerState q, PlayerState target)
        {
            if (q.KazanUntilTick <= s.TickIndex || q.KazanStartTick > s.TickIndex || q.RoomId != target.RoomId)
            {
                return false;
            }

            float dx = (target.Position.x - q.KazanPos.x) * RaidPcSkills.PxX / RaidPcSkills.HitScale,
                dy = (target.Position.y - q.KazanPos.y) * RaidPcSkills.PxY / RaidPcSkills.HitScale;
            return dx * dx + dy * dy <= KazanRangePx * KazanRangePx;
        }

        public static float StrBonus(RaidSimulation s, PlayerState p)
        {
            if (s == null || p == null)
            {
                return 0f;
            }

            foreach (var q in s.Players)
            {
                if (InKazan(s, q, p))
                {
                    return KazanStr;
                }
            }

            return 0f;
        }

        // damage factor of the equipment (DamageFactor, 1 for the default set) x the original 힘/지능 term of a temporary gain (카잔 gives
        //  힘 and 지능 +131: the Berserker 힘, the Muse 지능)
        // 2026-11-20 "스킬 값을 원작 %로 재구성": the absolute attack term of a hit in original damage units --
        //  weapon attack (physical: Berserker / magical: Muse) x (1 + (힘 or 지능 + 카잔) / 250) x the set's final damage x the 이기 open
        //  A fighter without an applied loadout (offline / tests with PcLoadout off) uses the job default loadout.
        public static void AttackStats(PlayerState p, bool physical, out float weapon, out float stat, bool independent = false)
        {
            var reference = Reference[(int)p.Job];

            if (independent)
            {
                var gear = p.PcSetId != 0 || p.PcWeaponId != 0 ? Compute(p.Job, p.PcSetId, p.PcWeaponId, p.FarmGear) : reference;
                weapon = gear.WeaponIndependent;
                stat = p.PcMainStat > 0 ? p.PcMainStat : MainStat(p.Job, gear);
                return;
            }

            if (physical && p.Job != CharacterJob.Berserker)
            {
                var gear = p.PcSetId != 0 || p.PcWeaponId != 0 ? Compute(p.Job, p.PcSetId, p.PcWeaponId, p.FarmGear) : reference;
                weapon = gear.WeaponPhysical;
                stat = gear.Stat.Str;
                return;
            }

            weapon = p.PcWeaponAttack > 0 ? p.PcWeaponAttack : WeaponAttack(p.Job, reference);
            stat = p.PcMainStat > 0 ? p.PcMainStat : MainStat(p.Job, reference);
        }

        public static float AttackTerm(RaidSimulation s, PlayerState p, bool sourcePhysical = false, bool independent = false)
        {
            if (p == null || !Has(p.Job))
            {
                return 1f;
            }

            AttackStats(p, sourcePhysical, out var weapon, out var stat, independent);
            float bonus = StrBonus(s, p);
            float final = p.PcWeaponAttack > 0f && p.PcFinalDamage > 0f
                ? p.PcFinalDamage
                : DefaultFinalRate; // 2026-12-01 unapplied -> the default set
            if (RaidSetEffects.IkiOpenDamage && s != null && RaidSetEffects.IkiOpen(p, s.TickIndex))
            {
                final *= RaidSetEffects.IkiOpenDamageRate; // x1.35 (stacking 미확인)
            }

            final *= RaidHolyUnholy.FinalRate(p) * RaidSetSkills.Final(p); // + 2026-12-11 set equipment skills (RaidSimulation.SetSkills.cs)
            // 2026-12-11 16205 정화 ap 41652 skill attack bonus rate 17.5 (multiplied, Namuwiki 4.8)

            if (RaidSetEffects.PackSolo(s, p))
            {
                final *= RaidSetEffects.PackSoloFinal; // 2026-12-01 16211 solo ap 41574 최종 데미지 +14.4 % (multiplied, Namuwiki 4.8)
            }

            return weapon * (1f + (stat + bonus) / 250f) * final * RaidBalance.JobDamageFactor(p.Job) / RaidSkillRates.OriginalPerSim; // in simulation units (x1000 = original points); JobDamageFactor = project balance rule 2026-12-03 (1 for Berserker / Muse)
        }

        public static float StrengthFactor(RaidSimulation s, PlayerState p)
        {
            if (p == null || !Has(p.Job))
            {
                return 1f;
            }

            float str = p.PcMainStat > 0f ? p.PcMainStat : MainStat(p.Job, Reference[(int)p.Job]), bonus = StrBonus(s, p);
            float equipment = p.PcDamageFactor > 0f ? p.PcDamageFactor : 1f;

            if (RaidSetEffects.IkiOpenDamage && s != null && RaidSetEffects.IkiOpen(p, s.TickIndex))
            {
                equipment *= RaidSetEffects.IkiOpenDamageRate; // round 2 coordinator default: x1.35 on the current damage (stacking 미확인)
            }

            return bonus <= 0f ? equipment : equipment * (1f + (str + bonus) / 250f) / (1f + str / 250f);
        }

        // the summon lives in real time once it is out: the cast's spawn clock (source time) up to the summon, then wall seconds
        public static float KazanSourceAge(float wallSeconds, float rate)
        {
            rate = Math.Max(.01f, rate);
            float summonWall = KazanSummonAt / rate;
            return wallSeconds <= summonWall ? wallSeconds * rate : KazanSummonAt + (wallSeconds - summonWall);
        }
    }
}
