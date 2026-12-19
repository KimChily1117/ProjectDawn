#nullable disable
using System;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "캐스트 속도는 모든 직업 다 적용 (아이템 옵션 적용해서)", "다 원작 분석 데이터대로 수정해"): the Berserker / Muse /
    //  Dark Templar skills whose ORIGINAL skill class sets the body ANI rate from the cast speed stat.
    //
    //  Muse (skill/archer)
    //   cast speed x 1.0, every state: 액티브 이퀄라이저 (144efbb8f), 핫 데뷔 (14593164c), 거리 공연 (1413f8bed), 비비드 (146ba14fd),
    //    파핑파핑 스펙트럼 (1466d3daa), 파워 포르테 (144589d89), 드랍 더 비트 (1413f97ec), 눈부신 광경 (140e12fd2), 빛의 변주 (144efd291)
    //   100 % x (1 + static x 0.01 x cast bonus), helper 141fb5090(skill, 4, static x 0.01) = trunc((max(0, cast permille - 1000)
    //    (1466d3a26), 컬쳐 쇼크 static[2] = 70 (1413f93a9), 다 카포 static[3] = 70 (1413f9547), 사운드 오브 뮤즈 static[1] = 70
    //    (14458b77b, before the state switch = every state), 스페셜 오프닝 static[2] = 70 (14458bba2)
    //   the same written inline, trunc((cast permille - 1000) x static[7] x 0.01 + 1000), no floor: 꿈꾸는 트릴로지 static[7] = 30
    //    (140e131c6..140e1320d)
    //   fixed 100 % (already so here, nothing to do): 이펙터 온 (140e136f7), 팬 서비스 (1413f9b02), the three awakenings
    //   열파참 state 0 is cast speed (14460060c, motion 0x42) and state 1 fixed 100 % (14460037a, motion 0x43), but this game plays one
    //   vaneslash.ani for the whole action and the motion-id -> ANI table is not read: 미확인, left on attack speed.
    //   76 컨제스트 (144ddcad2: cast speed x ANI length / [casting time]) already runs on the cast rate (the buff-cast rule).
    //   Every other Dark Templar class sets attack speed (type 2, or 100 % x (1 + static x attack bonus)) or a fixed 100 %:
    //   the .skl [casting time] of those skills is not read by their classes (1422d78c0 callers), so no cast phase there.
    //  The partial factors (0.3 / 0.7 of the cast bonus) are the original's; SourceCastPartialFactors = false gives them the whole
    //  cast speed like the Nen Master project rule (NenFixedRatesUseCastSpeed) -- default: the original.
    //  castRate = RaidSimulation.CastRateBase (1 = no bonus). The result is the source ANI rate (1 = 100 %); BeginPlayerAction multiplies
    //  the player tempo, like the Nen Master rates. Awakenings are not listed (their schedule stays).
    public partial class RaidSimulation
    {
        public static bool SourceCastPartialFactors = true;

        // helper 141fb5090: trunc((max(0, permille - 1000) x 0.001 x f + 1) x 1000)
        static float SourceCastHelperRate(int permille, float f) =>
            (int)((Math.Max(0, permille - 1000) * .001f * (SourceCastPartialFactors ? f : 1f) + 1f) * 1000f) / 1000f;

        public static bool SourceCastBodyRate(CharacterJob job, SkillDef d, float castRate, out float rate)
        {
            rate = 0f;

            if (d == null || d.Tier > 0 || d.OwnerJob.HasValue && d.OwnerJob.Value != job)
            {
                return false;
            }

            int permille = (int)(castRate * 1000f + .5f);
            float cast = permille / 1000f;

            if (job == CharacterJob.Muse)
            {
                switch (d.Id)
                {
                    case SkillId.MuseEqualizer:
                    case SkillId.MuseHotDebut:
                    case SkillId.MuseStreetPerformance:
                    case SkillId.MuseVivid:
                    case SkillId.MusePoppingSpectrum:
                    case SkillId.MusePowerForte:
                    case SkillId.MuseDropTheBeat:
                    case SkillId.MuseDazzlingScene:
                    case SkillId.MuseVariationOfLight:
                        rate = cast;
                        return true;
                    case SkillId.MuseHandRelax:
                        rate = SourceCastHelperRate(permille, 1f);
                        return true;
                    case SkillId.MuseCultureShock:
                    case SkillId.MuseDaCapo:
                    case SkillId.MuseSoundOfMuse:
                    case SkillId.MuseSpecialOpening:
                        rate = SourceCastHelperRate(permille, .7f);
                        return true;
                    case SkillId.MuseNightDream:
                        rate = SourceCastHelperRate(permille, .3f);
                        return true;
                    case SkillId.MuseDreamingTrilogy:
                        rate = (int)((permille - 1000) * (SourceCastPartialFactors ? .3f : 1f) + 1000f) / 1000f;
                        return true;
                }

                return false;
            }

            if (job == CharacterJob.Berserker)
            {
                if (d.Id == SkillId.Khazan)
                {
                    rate = cast;
                    return true;
                }

                return false;
            }

            if (job == CharacterJob.FemaleDarkTemplar && d.OwnerJob == job && d.SourceListIndex == 105)
            {
                rate = cast;
                return true;
            }

            return false;
        }
    }
}
