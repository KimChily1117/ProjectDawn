#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v189: which body motion each player is in and since when (RaidDamageBoxes.cs). Derived every tick from state the server
    //  already has -- inputs and combat state only, nothing from a client's display -- so a replay gives the same frames.
    //  PlayerState.Motion / MotionSeq / MotionStartTick / Walking are snapshot fields (reflective codec, version 37).
    public partial class RaidSimulation
    {
        void UpdatePlayerMotion(PlayerState p)
        {
            int kind, seq = 0;

            if (p.Hp <= 0f || p.RestoredDownUntil > TickIndex && p.JumpHeight <= 0 && p.JumpVelocity <= 0)
            {
                kind = (int)PlayerMotionKind.Down;
            }
            else if (p.StunTime > 0f)
            {
                kind = (int)PlayerMotionKind.Damage;
            }
            else if (p.ActionDuration > 0f && p.ActionElapsed < p.ActionDuration)
            {
                kind = (int)PlayerMotionKind.Skill;
                seq = p.ActionSequence;
            }
            else if (TickIndex < p.Guard.StanceUntil)
            {
                kind = (int)PlayerMotionKind.Guard;
            }
            else if (p.JumpHeight > 0f || p.JumpVelocity > 0f)
            {
                kind = (int)PlayerMotionKind.Jump;
                seq = p.JumpVelocity > 0f ? 0 : 1;
            } // v191: rising / falling part of jump.ani
            else if (TickIndex < p.MotionLandUntil)
            {
                kind = (int)PlayerMotionKind.Jump;
                seq = 2;
            } // landing frame C (2026-11-30: the authoritative landing window, not LandingTime)
            else if (p.DashTime > 0f || p.Running)
            {
                kind = (int)PlayerMotionKind.Dash;
            }
            else if (p.Walking)
            {
                kind = (int)PlayerMotionKind.Move;
            }
            else
            {
                kind = (int)PlayerMotionKind.Stay;
            }

            if (kind != p.Motion || seq != p.MotionSeq)
            {
                p.Motion = kind;
                p.MotionSeq = seq;
                p.MotionStartTick = TickIndex;
            }
        }

        // the boxes of the player's current frame on the map: x mirrored for a player facing left; px, y down the floor, z up
        public int PlayerDamageBoxes(PlayerState p, RaidDamageBoxes.Box[] into)
        {
            var r = RaidDamageBoxes.Lookup(p, TickIndex);
            int n = Math.Min(r.Count, into.Length);

            for (int i = 0; i < n; i++)
            {
                var b = RaidDamageBoxes.Get(r, i);

                if (p.Facing < 0)
                {
                    b.X = -(b.X + b.W);
                }

                into[i] = b;
            }

            return n;
        }
    }
}
