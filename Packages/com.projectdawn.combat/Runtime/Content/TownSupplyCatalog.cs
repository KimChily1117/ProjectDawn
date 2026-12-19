using System;
using System.Collections.Generic;

namespace DnfRaidDemo
{
    public sealed class TownSupplyProduct
    {
        public readonly int Template, Price, Set;
        public readonly string Name;

        internal TownSupplyProduct(int template, int price, string name, int set = 0)
        {
            Template = template;
            Price = price;
            Name = name;
            Set = set;
        }

        public bool Supports(CharacterJob job) => RaidPcLoadout.Has(job)
            && (Set == 0 || RaidPcLoadout.SetAllowed(job, Set) || RaidPcLoadout.GroupSetById(Set) != null);

        public IEnumerable<int> SetContents(CharacterJob job)
        {
            if (Set == 0 || !Supports(job))
            {
                yield break;
            }

            var group = RaidPcLoadout.GroupSetById(Set);

            if (group != null)
            {
                foreach (int id in group.Pieces)
                {
                    yield return id;
                }

                yield break;
            } // 2026-11-30 Lv85/90 group sets: no weapon
            var set = RaidPcLoadout.SetById(Set);

            foreach (int id in set.Pieces)
            {
                yield return id;
            }

            yield return RaidPcLoadout.SetWeapon(job, set);
        }
    }

    public static class TownSupplyCatalog
    {
        // The first three protocol indices and inventory IDs are already present in saved characters.
        public static readonly TownSupplyProduct[] Products = {
            new TownSupplyProduct(909190001, 100, "개척자 에픽 세트 상자"),
            new TownSupplyProduct(909190002, 80, "직업 무기 상자"),
            new TownSupplyProduct(909190003, 40, "무기 강화권"),
            new TownSupplyProduct(909190021, 100, "자연의 수호자 보급 상자", RaidSetEffects.NatureGuardian),
            new TownSupplyProduct(909190022, 100, "웨슬리의 전술 보급 상자", RaidSetEffects.Wesley),
            new TownSupplyProduct(909190023, 100, "이기의 조력자 보급 상자", RaidSetEffects.IkiHelpers),
            new TownSupplyProduct(909190024, 100, "짙은 그림자 보급 상자", RaidPcLoadout.DefaultSet),
            new TownSupplyProduct(909190025, 100, "압도적인 자연 보급 상자", 16208),
            new TownSupplyProduct(909190026, 100, "무리 사냥의 길잡이 보급 상자", 16211),
            // 2026-11-29 (user): more set boxes -- the other level-115 epic 11-part sets (dealer sets, Tools/ImportPcEquipment.py)
            new TownSupplyProduct(909190027, 100, "노블 페어리 보급 상자", 16202),
            new TownSupplyProduct(909190028, 100, "찬란한 황금향 보급 상자", 16203),
            new TownSupplyProduct(909190029, 100, "용왕 보급 상자", 16204),
            new TownSupplyProduct(909190030, 100, "칠흑의 정화 보급 상자", 16205),
            new TownSupplyProduct(909190031, 100, "확고한 행운 보급 상자", 16206),
            new TownSupplyProduct(909190032, 100, "충전 보급 상자", 16207),
            new TownSupplyProduct(909190033, 100, "불멸의 발키리 보급 상자", 16209),
            new TownSupplyProduct(909190034, 100, "고위 여우 보급 상자", 16210),
            new TownSupplyProduct(909190035, 100, "가득찬 마력의 영역 보급 상자", 16212),
            // 2026-11-30 (user: "85제 에픽들이랑 90제 셋트까지 악세서리 셋트, 방어구 셋트, 특수장비 복각"): Lv85 / Lv90 group sets
            //  (Tools/ImportGroupSets.py; product templates 909190036+ in the RaidPcLoadout.GroupSets order)
            new TownSupplyProduct(909190036, 100, "불타오르는 마력 (Lv85 방어구) 보급 상자", 11198),
            new TownSupplyProduct(909190037, 100, "엘리멘탈 드롭퍼 (Lv85 방어구) 보급 상자", 11199),
            new TownSupplyProduct(909190038, 100, "금지된 계약 (Lv85 방어구) 보급 상자", 11349),
            new TownSupplyProduct(909190039, 100, "거미 여왕의 숨결 (Lv85 방어구) 보급 상자", 11350),
            new TownSupplyProduct(909190040, 100, "아이실드 러데이니언 (Lv85 방어구) 보급 상자", 11470),
            new TownSupplyProduct(909190041, 100, "암살자의 마음가짐 (Lv85 방어구) 보급 상자", 11598),
            new TownSupplyProduct(909190042, 100, "마력의 소용돌이 (Lv85 방어구) 보급 상자", 11731),
            new TownSupplyProduct(909190043, 100, "풀 플레이트 아머 (Lv85 방어구) 보급 상자", 11732),
            new TownSupplyProduct(909190044, 100, "오기일의 꽃 (Lv90 방어구) 보급 상자", 12583),
            new TownSupplyProduct(909190045, 100, "마계의 정중한 신사 (Lv90 방어구) 보급 상자", 12584),
            new TownSupplyProduct(909190046, 100, "찬란한 명예의 상징 (Lv90 방어구) 보급 상자", 12585),
            new TownSupplyProduct(909190047, 100, "고대전쟁의 여신 (Lv90 방어구) 보급 상자", 12586),
            new TownSupplyProduct(909190048, 100, "센츄리온 히어로 (Lv90 방어구) 보급 상자", 12587),
            new TownSupplyProduct(909190049, 100, "게슈펜스트의 환각 (Lv90 방어구) 보급 상자", 12588),
            new TownSupplyProduct(909190050, 100, "핀드 베나토르 (Lv90 방어구) 보급 상자", 12589),
            new TownSupplyProduct(909190051, 100, "초대륙의 붕괴 (Lv90 방어구) 보급 상자", 12590),
            new TownSupplyProduct(909190052, 100, "나가라자의 탐식 (Lv90 방어구) 보급 상자", 12591),
            new TownSupplyProduct(909190053, 100, "타락의 칠죄종 (Lv90 방어구) 보급 상자", 12592),
            new TownSupplyProduct(909190054, 100, "진 : 무신의 기운이 담긴 가죽 세트 (Lv90 방어구) 보급 상자", 12626),
            new TownSupplyProduct(909190055, 100, "진 : 무신의 기운이 담긴 경갑 세트 (Lv90 방어구) 보급 상자", 12627),
            new TownSupplyProduct(909190056, 100, "진 : 무신의 기운이 담긴 중갑 세트 (Lv90 방어구) 보급 상자", 12628),
            new TownSupplyProduct(909190057, 100, "진 : 무신의 기운이 담긴 판금 세트 (Lv90 방어구) 보급 상자", 12629),
            new TownSupplyProduct(909190058, 100, "정제된 이계의 마석 (Lv85 악세서리) 보급 상자", 11127),
            new TownSupplyProduct(909190059, 100, "하늘의 이정표 : 루크바 세트 (세트 이름 미확인) (Lv90 악세서리) 보급 상자", 12593),
            new TownSupplyProduct(909190060, 100, "반짝임의 향기 세트 (세트 이름 미확인) (Lv90 악세서리) 보급 상자", 12594),
            new TownSupplyProduct(909190061, 100, "우레를 삼킨 태린 세트 (세트 이름 미확인) (Lv90 악세서리) 보급 상자", 12630),
            new TownSupplyProduct(909190062, 100, "사자궁 : 고정적인 긍지 세트 (세트 이름 미확인) (Lv90 악세서리) 보급 상자", 12631),
            new TownSupplyProduct(909190063, 100, "루멘 바실리움 세트 (세트 이름 미확인) (Lv90 특수장비) 보급 상자", 12605)
        };

        // 2026-11-29 (user: "보급상자는 구매 1번가능하게"): every set box (the "보급 상자" products and the 개척자 epic set box)
        //  can be bought once per character; the weapon box and the reinforcement ticket stay repeatable.
        public static bool OncePerCharacter(int product) =>
            product >= 0 && product < Products.Length && (Products[product].Set != 0 || product == 0);

        public static int SetForPiece(int template)
        {
            foreach (var product in Products)
            {
                if (product.Set != 0 && Array.IndexOf(RaidPcLoadout.PiecesOf(product.Set), template) >= 0)
                {
                    return product.Set;
                }
            }

            return 0;
        }
    }
}
