#nullable disable
namespace DnfRaidDemo
{
    // PROJECT RULE -- USER DECISION 2026-12-01 (after playtesting: "solo Bakal is too hard"): in a raid entered by ONE player (user 2026-12-01 follow-up;
    //  was 'one player alive'), Bakal's fire floors and meteors deal x .5; together with the solo Bakal HP x .7 (RaidBalance.BakalSoloHpScale)
    //  it targets ~240 s for both phases solo (was ~347 s). Parties with two or more living players are unchanged. Project tuning, not source data.
    //  Halved (by BakalObj kind; the hit's src = 9000 + kind in BakalBoxHits / BmHitPlayer / the target meteor):
    //   meteors   -- summonmeteo 1/2/3 (CastMeteo / TimeBomb: Meteor 19), phase-2 Meteor_1 targetmeteor (20), main-pattern small meteors (28),
    //                supermeteo (41), FarBreath meteor (50), Fever meteor (58);
    //   fire floors -- normal_fire (1 / 2, also laid by the fire makers), p1 / p2 firepillar (4 / 5), firebottomsmall (6), bottomstonefire
    //                (14 / 21), dash bottom fire (15).
    //  Not halved: Bakal's body attacks, bottomstone (13), breath explosions (17), FarBreath balls / spreads / land crash, Fever waves /
    //  fields / area, soldiers, reflect, colosseum penalty, grab explosion -- not fire floors or meteors by name.
    public static class BakalSoloRules
    {
        public const float HazardDamageScale = .5f;

        public static bool Halved(int kind)
        {
            switch (kind)
            {
                case BakalObjRules.Meteor:
                case BakalObjRules.TargetMeteor:
                case BakalMainRules3.SmallMeteor:
                case BakalMainRules3.SuperMeteor:
                case BakalMainRules4.FbMeteor:
                case BakalMainRules4.FvMeteor:
                case BakalObjRules.Fire1:
                case BakalObjRules.Fire2:
                case BakalObjRules.Pillar1:
                case BakalObjRules.Pillar2:
                case BakalObjRules.FireSmall:
                case BakalObjRules.StoneFire1:
                case BakalObjRules.StoneFire2:
                case BakalObjRules.DashBottom:
                    return true;
            }

            return false;
        }
    }

    public partial class RaidSimulation
    {
        public int AlivePartySize()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0f && !p.Departed && !p.Disconnected)
                {
                    n++;
                }
            }

            return n;
        }

        // x .5 for a halved Bakal hazard in a raid ENTERED by one player (user 2026-12-01: "1인 입장일 때만"; a party's last survivor is not
        //  halved -- same basis as the solo HP x .7, RaidBalance.BakalSoloHpFactor(battlePartySize)), else 1
        float BakalSoloHazardScale(int src) =>
         !IsNabel && src >= 9000 && BakalSoloRules.Halved(src - 9000) && Players.Count == 1 ? BakalSoloRules.HazardDamageScale : 1f;
    }
}
