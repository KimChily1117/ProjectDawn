#nullable disable
using System;
namespace DnfRaidDemo
{
    // 2026-12-11 (user decision): every job wears a fixed "reference loadout" on top of its equipment -- what the user's own live characters
    //  wear: 칭호, 크리쳐 + 아티팩트 3, 오라 아바타 + 오라 스킨, the avatar parts' chosen options and their emblems ("전부 넣자": every option,
    //  not only the speeds; only what is actually worn). Data: Tools/BuildReferenceLoadout.py -> RaidReferenceLoadout.Generated.cs (one Line
    //  per option with its source item; Applied = used below).
    //  Applied with the rule the same equipment option kind already has (no new scaling):
    //   * 공격 / 이동 / 캐스트 속도 %, 힘 / 지능 / 정신력, 물리 / 마법 / 독립 공격력, MP MAX      -> RaidPcLoadout.Compute sums (as worn pieces)
    //   * MP MAX %                 -> x (1 + N / 100) on the summed pool (growtype MP + [MP MAX] sums: the pool the project models;
    //                                 기본값 (미확인): what the engine's % multiplies exactly)
    //   * 최종 데미지 증가 %        -> x (1 + N / 100) per source in PcFinalDamage / DamageFactor (the rule of RaidPcLoadout.FinalRate)
    //   * 스킬 MP 소모량 -N %       -> RaidPieceEffects.MpCost (x (1 + N / 100), the rule of the piece options)
    //   * 속성 강화 (모든 / 개별)   -> RaidElementRules.EquipStrength (engine multiplier (105 - 0.45 x (resist - strength)) / 100)
    //   * 공격속성 (artifact)      -> RaidSimulation.ElementGrantMask (the attack carries that element, as the other weapon grants)
    //   * 스킬 쿨타임 감소 %  -> RaidCooldownOptions.Factor x PROD(1 - N / 100), non-awakening skills (the 서약 lines that used it were removed 2026-12-11)
    //   * 마을 이동 속도 %          -> the server's town movement scale only (Server Player.RefreshAdditionalStat; added to 이동 속도 %,
    //                                 기본값 (미확인): the engine's combine rule)
    //  Summed for the info window only (no combat effect, as for the equipment): 체력, HP MAX, 물리 방어력.
    //  Not applied: see ReasonOf in the generated file.
    //  Switch: PROJECT_DAWN_REFERENCE_LOADOUT=0 turns it off (=1 forces it on); PROJECT_DAWN_REFERENCE_ELEMENT=0 leaves only its element part out. The test projects under Tests/ turn it off through the
    //  runtime switch "ProjectDawn.ReferenceLoadout" (Tests/Directory.Build.props) so the legacy exact-number asserts keep the equipment-only
    //  totals; ContentTests "refload" turns it on. A server and its clients must run with the same setting (clients predict hits with it).
    public enum RefKind
    {
        Other,
        AttackSpeed,
        MoveSpeed,
        CastSpeed,
        Str,
        Int,
        Vit,
        Spr,
        PhysicalAttack,
        MagicalAttack,
        IndependentAttack,
        MpMax,
        MpMaxPercent,
        HpMax,
        FinalDamage,
        MpCostPercent,
        ElementAll,
        ElementFire,
        ElementWater,
        ElementDark,
        ElementLight,
        AttackElement,
        TownMoveSpeed,
        CooldownReduce,
        PhysicalDefense,
        MagicalDefense,
        AttackAmplify,
        BuffAmplify,
        PhysicalCrit,
        MagicalCrit,
        HitRate,
        Evasion,
        ElementResistAll,
        ElementResistFire,
        ElementResistWater,
        ElementResistDark,
        ElementResistLight,
        StatusResist,
        SkillLevel,
        LevelSkillAttack,
        RecoverOnAttack,
        ItemPickup,
        InventoryWeight,
        Fame
    }

    public static partial class RaidReferenceLoadout
    {
        public sealed class Line
        {
            public string Source, ItemId, ItemName, Text;
            public RefKind Kind;
            public float Value;
            public bool Applied;
            public string Reason => Applied ? null : ReasonOf(Kind);
        }

        // the sums of one job's lines. Speeds / MpMaxPercent / TownMoveSpeed in %, FinalRate / MpCostRate = products, Element = strength per
        //  engine element (fire 0, water 1, dark 2, light 3; 모든 속성 강화 included), AttackElementMask = bit per granted attack element.
        public sealed class Totals
        {
            public float AttackSpeed, MoveSpeed, CastSpeed, Str, Int, Vit, Spr, PhysicalAttack, MagicalAttack, IndependentAttack, MpMax,
                MpMaxPercent, HpMax, PhysicalDefense, TownMoveSpeed;
            public float FinalRate = 1f, MpCostRate = 1f;
            // 2026-12-11 서약 스킬 쿨타임 감소 lines: PROD(1 - r / 100) (the live status rule, RaidCooldownOptions.Factor multiplies it in)
            public float CooldownRate = 1f;
            public readonly int[] Element = new int[4];
            public int AttackElementMask;
        }

        public const string SwitchName = "ProjectDawn.ReferenceLoadout";
        public static volatile bool Enabled = ReadEnabled();
        static readonly Totals None = new Totals();
        static volatile Totals[] byJob; // built on first use: the generated tables live in the other partial file (initialiser order)

        static bool ReadEnabled()
        {
            try
            {
                string v = Environment.GetEnvironmentVariable("PROJECT_DAWN_REFERENCE_LOADOUT");

                if (v == "0")
                {
                    return false;
                }

                if (v == "1")
                {
                    return true;
                }

                bool on;
                return !AppContext.TryGetSwitch(SwitchName, out on) || on;
            }
            catch
            {
                return true;
            }
        }

        public static Line[] Lines(CharacterJob job)
        {
            switch (job)
            {
                case CharacterJob.Berserker:
                    return Berserker;
                case CharacterJob.Muse:
                    return Muse;
                case CharacterJob.FemaleDarkTemplar:
                    return FemaleDarkTemplar;
                case CharacterJob.FemaleElementalist:
                    return FemaleElementalist;
                case CharacterJob.FemaleNenMaster:
                    return FemaleNenMaster;
                default:
                    return new Line[0];
            }
        }

        static Totals[] BuildAll()
        {
            var all = new Totals[(int)CharacterJob.FemaleNenMaster + 1];

            for (int i = 0; i < all.Length; i++)
            {
                all[i] = Sum(Lines((CharacterJob)i));
            }

            return all;
        }

        static Totals Sum(Line[] lines)
        {
            var t = new Totals();

            foreach (var l in lines)
            {
                switch (l.Kind)
                {
                    // info-window sums without a combat effect (Applied = false in the table)
                    case RefKind.Vit:
                        t.Vit += l.Value;
                        continue;
                    case RefKind.HpMax:
                        t.HpMax += l.Value;
                        continue;
                    case RefKind.PhysicalDefense:
                        t.PhysicalDefense += l.Value;
                        continue;
                }

                if (!l.Applied)
                {
                    continue;
                }

                switch (l.Kind)
                {
                    case RefKind.AttackSpeed:
                        t.AttackSpeed += l.Value;
                        break;
                    case RefKind.MoveSpeed:
                        t.MoveSpeed += l.Value;
                        break;
                    case RefKind.CastSpeed:
                        t.CastSpeed += l.Value;
                        break;
                    case RefKind.Str:
                        t.Str += l.Value;
                        break;
                    case RefKind.Int:
                        t.Int += l.Value;
                        break;
                    case RefKind.Spr:
                        t.Spr += l.Value;
                        break;
                    case RefKind.PhysicalAttack:
                        t.PhysicalAttack += l.Value;
                        break;
                    case RefKind.MagicalAttack:
                        t.MagicalAttack += l.Value;
                        break;
                    case RefKind.IndependentAttack:
                        t.IndependentAttack += l.Value;
                        break;
                    case RefKind.MpMax:
                        t.MpMax += l.Value;
                        break;
                    case RefKind.MpMaxPercent:
                        t.MpMaxPercent += l.Value;
                        break;
                    case RefKind.TownMoveSpeed:
                        t.TownMoveSpeed += l.Value;
                        break;
                    case RefKind.FinalDamage:
                        t.FinalRate *= 1f + l.Value / 100f;
                        break;
                    case RefKind.MpCostPercent:
                        t.MpCostRate *= 1f + l.Value / 100f;
                        break;
                    case RefKind.CooldownReduce:
                        t.CooldownRate *= 1f - l.Value / 100f;
                        break;
                    case RefKind.ElementAll:
                        for (int k = 0; k < t.Element.Length; k++)
                        {
                            t.Element[k] += (int)l.Value;
                        }

                        break;
                    case RefKind.ElementFire:
                        t.Element[RaidElementRules.Fire] += (int)l.Value;
                        break;
                    case RefKind.ElementWater:
                        t.Element[RaidElementRules.Water] += (int)l.Value;
                        break;
                    case RefKind.ElementDark:
                        t.Element[RaidElementRules.Dark] += (int)l.Value;
                        break;
                    case RefKind.ElementLight:
                        t.Element[RaidElementRules.Light] += (int)l.Value;
                        break;
                    case RefKind.AttackElement:
                        t.AttackElementMask |= 1 << (int)l.Value;
                        break;
                }
            }

            return t;
        }

        // QA sub-switch (default ON): PROJECT_DAWN_REFERENCE_ELEMENT=0 keeps the reference loadout but leaves its 속성 강화 / 공격속성 out
        //  (to measure the element part alone: the artifact's 공격속성 makes every hit of the job elemental).
        public static volatile bool ElementEnabled = Environment.GetEnvironmentVariable("PROJECT_DAWN_REFERENCE_ELEMENT") != "0";

        public static int ElementStrength(CharacterJob job, int k) => ElementEnabled ? Of(job).Element[k] : 0;

        public static int AttackElements(CharacterJob job) => ElementEnabled ? Of(job).AttackElementMask : 0;

        // the job's reference totals; the neutral totals when the switch is off or the job has none
        public static Totals Of(CharacterJob job)
        {
            if (!Enabled)
            {
                return None;
            }

            var all = byJob ?? (byJob = BuildAll());
            return (uint)job < (uint)all.Length ? all[(int)job] : None;
        }
    }
}
