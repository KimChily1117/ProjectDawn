using System;
using System.Runtime.CompilerServices;
using ProjectDawn.Combat;
using Source = DnfRaidDemo.AirLanternSource;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public bool RestoredAirLanternUnlearned;
        public int RestoredAirLanternPhase, RestoredAirLanternRoom;
        public float RestoredAirLanternRecoil;
        public V RestoredAirLanternOrigin;
    }

    public static partial class SkillBook
    {
        static class AirLanternCache
        {
            internal static readonly ConditionalWeakTable<SkillDef, SkillDef> Forms = new ConditionalWeakTable<SkillDef, SkillDef>();
        }

        static SkillDef AirLanternFor(PlayerState player, SkillDef timed)
        {
            bool casting = player.ActiveSkill == timed.Id && player.ActionDuration > 0 && player.ActionElapsed < player.ActionDuration;
            bool airborne = casting ? player.ActionAirborne : player.JumpHeight > 0 || player.JumpVelocity > 0;

            if (player.RestoredAirLanternUnlearned || !airborne)
            {
                return timed;
            }

            return AirLanternCache.Forms.GetValue(timed, AirLanternForm);
        }

        static SkillDef AirLanternForm(SkillDef timed)
        {
            var form = timed.Copy();
            form.AirLantern = true;
            float ordinary = Memorize(Get(timed.Id)).ReleaseAt;
            // 2026-12-11 Memorize's +45 % cast moved from the def (cast / 1.45, cancelled by the ratio below) to the cast-speed stat, which
            //  RaidCastSpeed.cs applies to this release too: the replay-observed 280 ms is kept as the release at Memorize alone
            //  (280 x 1.45 here, / 1.45 by the stat), so it is not shortened twice. 프로젝트 해석: the replay's own cast speed is 미확인.
            form.ReleaseAt = Source.ReleaseMs * .001f * (1f + RaidJobPassiveSpeed.ElementMemorizeCast) * timed.ReleaseAt / ordinary;
            form.Duration = form.Lock = form.ReleaseAt + Source.RecoveryMs * .001f;
            form.BodyStarts = new[] { 0f, form.ReleaseAt };
            form.ChargeFullAt = 0;
            form.FullChargeScale = form.FullChargeLifetimeScale = 1;
            var shot = timed.Hits[0].Copy();
            shot.Delay = form.ReleaseAt;
            shot.Offset = new V(Source.OriginX * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0);
            var boom = timed.Hits[1].Copy();
            boom.Delay = shot.Delay + shot.Active + 1f; // armed only by contact with the outgoing spell
            boom.Offset = shot.Offset;
            form.Hits = new[] { shot, boom };
            return form;
        }
    }

    public partial class RaidSimulation
    {
        void BeginAirLantern(PlayerState player, SkillDef def)
        {
            player.RestoredAirLanternPhase = def.AirLantern ? 1 : 0;

            if (!def.AirLantern)
            {
                return;
            }

            player.RestoredAirLanternOrigin = player.Position;
            player.RestoredAirLanternRoom = player.RoomId;
            player.RestoredAirLanternRecoil = 0;
            player.JumpVelocity = 0;
        }

        bool AdvanceAirLanternJump(PlayerState player)
        {
            if (player.RestoredAirLanternPhase == 0)
            {
                return false;
            }

            if (player.ActionDuration <= 0 || player.RoomId != player.RestoredAirLanternRoom || player.StunTime > 0 || player.Hp <= 0)
            {
                player.RestoredAirLanternPhase = 0;
                return false;
            }

            var action = SkillBook.For(player, player.ActiveSkill);

            if (!action.AirLantern)
            {
                player.RestoredAirLanternPhase = 0;
                return false;
            }

            float after = player.ActionElapsed - action.ReleaseAt;

            if (after < 0)
            {
                player.Position = player.RestoredAirLanternOrigin;
                player.JumpVelocity = 0;
                return true;
            }

            if (player.RestoredAirLanternPhase == 1)
            {
                player.RestoredAirLanternPhase = 2;
                player.JumpVelocity = Source.VelocityUp / 65f;
                player.JumpSpeedGravity = false; // not an input jump: base gravity (RaidSimulation.JumpGravity)
            }

            float offset = Math.Min(1f, after / (Source.RecoilMs * .001f)) * Source.RecoilPixels;
            float delta = (offset - player.RestoredAirLanternRecoil) * ElementPixelX;

            if (delta > 0)
            {
                player.Position = ArenaMoveFor(player, player.Position, player.Position - new V(player.ActionFacing * delta, 0));
            }

            player.RestoredAirLanternRecoil = offset;
            return false;
        }

        static void MoveAirLantern(AttackZone zone, float dt)
        {
            float flight = Math.Min(dt, zone.RestoredLanternHeightPx / Source.DescentPxSec);
            zone.Center.x += zone.Facing * Source.ForwardPxSec * ElementPixelX * flight;
            zone.RestoredLanternHeightPx = Math.Max(0f, zone.RestoredLanternHeightPx - Source.DescentPxSec * flight);
        }
    }
}
