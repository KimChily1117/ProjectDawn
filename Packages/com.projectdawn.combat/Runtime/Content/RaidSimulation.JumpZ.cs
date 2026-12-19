#nullable disable
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-10 (user: "아니마 고리 회피는 점프로 가능해야하는데 우리 프로젝트는 점프 활용도가 낮아"): the original height condition of
    //  A zone carries n in AttackZone.TargetMaxZPx (0 = the source has no [ZPOS] condition). Player height = max(JumpHeight, skill
    //  elevation) x 65 px -- the unit the client draws a player's height with (EldirNumbers.HeightPx) and the one Anima phase 2 already
    //  compares [ZPOS] with (A2Z).
    //  Bound in phase 1 (dumps Research/nabel-ai-20261111/anima-*-dump.txt):
    //   * every Anima ring (passiveobject/1phase/attack_2/spread_circle.obj, action circle_warning.act: [ZPOS] [<=] 150);
    //   * the hop explosions of Width_laser, Cube_Spear, out_corn and Attack_9 (attack_0/boom.obj 109122191, boom_basic.act [ZPOS] <= 100);
    //   * the row cubes' floor charges (bigcubeland/cubeboom.obj, cubeboom_custom_02.act [ZPOS] <= 100).
    //  Not bound: Big_Cube's hop explosions (attack_1/boom.obj 109122192 has no [ZPOS] condition: not jumpable in the source either);
    //   Front_Throw's falling cube (warning_dummy_custom_00 hits without [ZPOS]; only its scale-2 boom and the floor have <= 100).
    //   Plain apex: Berserker 155.5 px, Dark Templar 154.6, Nen Master 160.4 (above the ring's 150 for a short window), Muse 140.6 and
    //   Elementalist 177.9; the Muse needs 도약 (297 px) to clear a [ZPOS] <= 150 ring, as in the original.
    public partial class RaidSimulation
    {
        public const float AnimaRingZposPx = 150f, AnimaBoomZposPx = 100f;

        // player height px = PlayerHeightPx (RaidSimulation.Hit3D.cs: max(JumpHeight, skill elevation) x 65)
        public static bool AboveZposLimit(AttackZone zone, PlayerState player) =>
            zone != null && !zone.FromPlayer && zone.TargetMaxZPx > 0f && PlayerHeightPx(player) > zone.TargetMaxZPx;

        // .chr [jump power] / [jump speed] / [weight] of each playable job (Research/closing-20261208/dump; job -> .chr per
        //  (Dark Templar) 440 / 100, mage (Elementalist) 350 / 55, fighter (Nen Master) 470 / 110; every weight is 50000.
        public static int ChrJumpPower(CharacterJob job) => job switch
        {
            CharacterJob.Muse => 440, CharacterJob.FemaleDarkTemplar => 440, CharacterJob.FemaleElementalist => 350,
            CharacterJob.FemaleNenMaster => 470, _ => 430
        };

        public static int ChrJumpSpeed(CharacterJob job) => job switch
        {
            CharacterJob.Muse => 110, CharacterJob.FemaleDarkTemplar => 100, CharacterJob.FemaleElementalist => 55,
            CharacterJob.FemaleNenMaster => 110, _ => 95
        };

        public const int ChrWeight = 50000;

        public static float JumpLaunchVelocityFor(CharacterJob job, int bonusPower = 0) =>
            (ChrJumpPower(job) + bonusPower) * 4000f / ((ChrWeight * 100 / 100 - 10000) * .0121f + 2100f) / JumpEnginePx;

        public static float JumpGravityFor(CharacterJob job) => (int)JumpBaseGravityPx * ChrJumpSpeed(job) / 100 / JumpEnginePx;

        // the gravity UpdateJump applies to this player now (client poses read it too)
        public static float JumpGravityFor(PlayerState player) =>
            player != null && player.JumpSpeedGravity ? JumpGravityFor(player.Job) : JumpGravity;
    }
}
