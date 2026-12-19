using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int RestoredThunderIndex, RestoredThunderReady, RestoredThunderDeadline;
        public bool RestoredChannelButton;
        public int RestoredChargeMove; // Source body pose during Move on Cast: 0 stationary, 1 walk, 2 run.
        public V RestoredAim;
        // 2026-12-01 round 3 Arctic Fist engine rate: attack-key press edges of the last 64 ticks (bit 0 = this tick; the engine
        public long RestoredPressBits; // snapshot v86
        public bool RestoredPressHeld;
        public int RestoredArcticPhase, RestoredArcticRate;
    }

    public partial class RaidSimulation
    {
        bool SameSpell(AttackZone z, PlayerState p, int skill) => z.FromPlayer && z.RoomId == p.RoomId &&
            z.OwnerId == p.Id && z.Skill == skill && z.SourceAction == p.ActionSequence;

        void MoveDuringCharge(PlayerState p, V move, bool running)
        {
            if (p.Job != CharacterJob.FemaleElementalist || move.sqrMagnitude == 0 || p.ActionDuration <= 0)
            {
                return;
            }

            var d = SkillBook.For(p, p.ActiveSkill);

            if (d.SourceListIndex == 14
                || d.ChargeFullAt <= d.ReleaseAt
                || d.OwnerJob != p.Job
                || p.ActionElapsed > p.ActionDuration - d.Duration + d.ReleaseAt + .00001f)
            {
                return;
            }

            V old = p.Position;
            float speed = running ? RaidActionTempo.RunSpeed : RaidActionTempo.WalkSpeed;
            p.Position = ArenaMoveFor(p, old, old + move * (speed * p.MoveSpeedScale * FixedStep));
            V delta = p.Position - old;

            if (delta.sqrMagnitude > 0)
            {
                p.RestoredChargeMove = running ? 2 : 1;
            }

            // 2026-12-11 (user: "엘마 이동 캐스팅 할 때 방향 반대로 안 바뀌는 문제"): 이동 캐스팅 (skill/mage/moveoncast.skl, mage skill 38)
            //  sub-state -1) while the charge keeps counting; in that ordinary state a sideways key sets the direction like walking
            //  (here: the same rule as UpdatePlayer's free-movement facing). The skill objects are made at the release with the direction
            //  the caster has then (e.g. 141fb72c0 for TheGate.obj), so this cast's not-yet-started zones are mirrored around the caster.
            int turn = Math.Abs(move.x) > .01f ? (move.x < 0f ? -1 : 1) : p.Facing;
            bool turned = turn != p.Facing;
            p.Facing = turn;

            if (turned)
            {
                p.ActionFacing = turn; // the drawn body of the action (RaidMotion uses ActionFacing during an action)
            }

            foreach (var z in Zones)
            {
                if (SameSpell(z, p, (int)d.Id) && z.Age < 0)
                {
                    z.Center += delta;

                    if (turned)
                    {
                        z.Center = new V(2f * p.Position.x - z.Center.x, z.Center.y);
                        z.Offset = new V(-z.Offset.x, z.Offset.y);
                        z.Velocity = new V(-z.Velocity.x, z.Velocity.y);
                        z.Facing = turn;
                    }
                }
            }
        }

        void RestartThunderWindow(PlayerState p, SkillDef d)
        {
            p.RestoredThunderIndex = 0;
            p.RestoredThunderReady = TickIndex; // the first strike: as soon as the release is reached (the last-strike time starts at 0)
            p.RestoredThunderDeadline = 0;
            p.RestoredAim = new V(d.Hits[0].Offset.x * p.Facing, 0); // cursor at the caster x +- static[3] (0 px) + the strike box centre
            p.RestoredChannelButton = false;
        }

        void EndChannel(PlayerState p, int id, float[] pending)
        {
            foreach (var z in Zones.ToArray())
            {
                if (SameSpell(z, p, id) && z.Age < 0)
                {
                    RemoveZone(z);
                }
            }

            pending[id] = 0;
            pending[JumpBufferSlot] = 0;
            p.AttackTime = 0;
            p.ActionDuration = p.ActionElapsed;
            p.RestoredThunderReady = p.RestoredThunderDeadline = 0;
        }

        // 2026-12-01 round 3: presses in the last ArcticPressWindowMs (1000 ms = 60 ticks) -> lerp(100, static[8], n, static[7]) truncated
        static int ArcticRate(PlayerState p)
        {
            int window = Math.Min(64, (int)Math.Round(ElementalistEngineSource.ArcticPressWindowMs * .001f / FixedStep));
            ulong bits = window >= 64 ? (ulong)p.RestoredPressBits : (ulong)p.RestoredPressBits & ((1UL << window) - 1UL);
            int n = 0;

            while (bits != 0)
            {
                bits &= bits - 1UL;
                n++;
            }

            int max = ElementalistEngineSource.ArcticPressesForMax, top = ElementalistEngineSource.ArcticRateMax;

            if (n >= max)
            {
                return top;
            }

            if (n <= 0)
            {
                return 100;
            }

            return (int)(100f + (top - 100f) * n / max);
        }

        //  and sub-state 3 (release motion, then a timer max(70, static[2] x 100 / rate); it leaves when both are over). The def keeps
        //  the 100 % timeline (420 + 420 ms per hit); this warps the action clock and the pending hits inside each loop phase so the
        //  phase takes the engine's length at the rate sampled when it was entered. The release motion (320 ms) itself is not sped up.
        void AdvanceArcticLoop(PlayerState p, SkillDef def, int id)
        {
            float held = Math.Max(0f, p.ActionDuration - def.Duration), t = p.ActionElapsed, dt = FixedStep * p.ActionRate;
            float vpRate = RaidVpEffects.Choice(p, def.Id) == 1 ? .8f : 1f;
            float cast = ElementalistEngineSource.ArcticLoopCastMs * .001f * vpRate, wait = cast; // nominal loop phase lengths (100 %)
            int phase = -1;
            float start = 0, end = 0;

            for (int j = 0; j < def.Hits.Length; j++)
            {
                if (def.Hits[j].CastClockRelease)
                {
                    continue;
                }

                float hit = def.Hits[j].Delay + held;

                if (t >= hit - cast && t < hit)
                {
                    phase = 2 * j;
                    start = hit - cast;
                    end = hit;
                    break;
                }

                float after = j == def.Hits.Length - 1 ? def.Duration + held : hit + wait;

                if (t >= hit && t < after)
                {
                    phase = 2 * j + 1;
                    start = hit;
                    end = after;
                    break;
                }
            }

            if (phase < 0)
            {
                p.RestoredArcticPhase = -1;
                return;
            }

            if (phase != p.RestoredArcticPhase)
            {
                p.RestoredArcticPhase = phase;
                p.RestoredArcticRate = ArcticRate(p);
            }

            int rate = Math.Max(1, p.RestoredArcticRate);
            float extra;

            if ((phase & 1) == 0)
            {
                int actual = (int)(ElementalistEngineSource.ArcticLoopCastMs * vpRate * 100f / rate);
                extra = dt * (cast / Math.Max(.001f, actual * .001f) - 1f);
            }
            else
            {
                int timer = Math.Max(
                    ElementalistEngineSource.ArcticMinTimerMs,
                    (int)(ElementalistEngineSource.ArcticLoopTimerMs * vpRate * 100f / rate));
                float motion = ElementalistEngineSource.ArcticReleaseMs * .001f,
                    length = Math.Max(
                    motion,
                    timer * .001f),
                    u = t - start,
                    nominal = end - start;

                if (u + dt < motion - .00001f || length >= nominal - .00001f)
                {
                    extra = 0f;
                }
                else if (length <= motion + .00001f)
                {
                    extra = end - t - dt; // nothing left after the release motion: the phase ends with it
                }
                else
                {
                    extra = (u + dt - Math.Max(u, motion)) * ((nominal - motion) / (length - motion) - 1f);
                }
            }

            extra = Math.Min(extra, Math.Max(0f, end - t - dt));

            if (extra <= 0f)
            {
                return;
            }

            p.ActionElapsed += extra;
            p.AttackTime = Math.Max(0f, p.AttackTime - extra / Math.Max(.0001f, p.ActionRate));

            foreach (var z in Zones)
            {
                if (SameSpell(z, p, id) && z.Age < 0)
                {
                    z.Age += extra;
                }
            }
        }

        void SourceChannelInput(PlayerState p, PlayerCommand cmd, V move, float[] pending)
        {
            if (p.Job != CharacterJob.FemaleElementalist)
            {
                return;
            }

            {
                bool down = cmd != null && cmd.Basic;
                p.RestoredPressBits = (long)(((ulong)p.RestoredPressBits << 1) | (down && !p.RestoredPressHeld ? 1UL : 0UL));
                p.RestoredPressHeld = down;
            }

            if (cmd != null && cmd.Skills != 0)
            {
                foreach (var original in SkillBook.All)
                {
                    if (original.OwnerJob != p.Job || !cmd.Pressed(original.Id))
                    {
                        continue;
                    }

                    var d = SkillBook.For(p, original.Id);

                    if (TryDetonateElement(p, d, pending))
                    {
                        continue;
                    }

                    if (d.OwnerJob != p.Job || !cmd.Pressed(d.Id) || d.SourceListIndex != 58)
                    {
                        continue;
                    }

                    // The same key has priority over starting another cast once that summon has actually appeared.
                    var blast = Zones.Find(z => z.FromPlayer && z.RoomId == p.RoomId && z.OwnerId == p.Id && z.Skill == (int)d.Id &&
                        z.ElementEvolution != 2 && z.HitIndex == d.Hits.Length - 2 && z.Age < 0 && z.Age + d.Hits[z.HitIndex].Delay >=
                        d.Hits[0].Delay);

                    if (blast == null)
                    {
                        continue;
                    }

                    foreach (var z in Zones.ToArray())
                    {
                        if (z != blast && z.FromPlayer && z.RoomId == blast.RoomId && z.OwnerId == p.Id &&
                                       z.Skill == blast.Skill && z.SourceAction == blast.SourceAction)
                        {
                            RemoveZone(z);
                        }
                    }

                    blast.Age = -FixedStep * blast.PlaybackRate;
                    pending[(int)d.Id] = 0;
                }
            }

            if (p.ActionDuration <= 0 || p.ActionElapsed >= p.ActionDuration)
            {
                return;
            }

            var def = SkillBook.For(p, p.ActiveSkill);
            int n = def.SourceListIndex;

            if (def.OwnerJob != p.Job || (n != 55 && n != 59 && n != 74))
            {
                return;
            }

            int id = (int)def.Id;
            bool attack = cmd != null && cmd.Basic, begin = attack && !p.RestoredChannelButton;
            p.RestoredChannelButton = attack;

            if (n == 74)
            {
                AstralChannel(p, cmd!, move, pending, def, begin);
                return;
            } // 2026-12-01 round 4 RaidSimulation.AstralStorm.cs
            if ((n == 55 || n == 59) && RaidVpEffects.Choice(p, def.Id) == 2)
            {
                return;
            }

            if (n == 59)
            {
                var installed = Zones.Find(z => SameSpell(z, p, id) && z.RestoredElementPotential);

                // The skill creates an independent circle. Release the caster as the first pillar appears.
                if (installed != null && p.ActionElapsed >= def.Hits[0].Delay + Math.Max(0, p.ActionDuration - def.Duration))
                {
                    p.ActionDuration = p.ActionElapsed;
                    p.AttackTime = 0;
                    return;
                }
            }

            if (cmd != null && cmd.Jump)
            {
                EndChannel(p, id, pending);
                return;
            }

            if (n == 59)
            {
                AdvanceArcticLoop(p, def, id);
                return;
            }

            ThunderChannel(p, cmd!, move, pending, def, id, begin);
        }

        //  the latest-possible timeline (release, then each strike phase after a whole 20 s wait, which is the engine's own deadline
        //  strike). Strike k fires at the def's phase by itself, or earlier on an attack-key / skill-key press once the release is reached
        //  and (world time since the last strike) > static[2] (143e00240); firing jumps the action clock and the pending strikes to that
        //  phase (body Wink2 restarts there, then Wink1 while waiting). The cursor moves with the arrows; unfired strikes follow it.
        void ThunderChannel(PlayerState p, PlayerCommand cmd, V move, float[] pending, SkillDef def, int id, bool begin)
        {
            if (p.RestoredThunderIndex >= def.Hits.Length)
            {
                return;
            }

            float held = Math.Max(0, p.ActionDuration - def.Duration);
            float dt = FixedStep * p.ActionRate;

            if (p.ActionElapsed + dt < def.ReleaseAt + held - .00001f
                || cmd != null && cmd.SkillHold && p.RestoredThunderIndex == 0 && p.ActionElapsed <= def.ReleaseAt + held + FixedStep * p.ActionRate)
            {
                return; // casting / hold charge (UpdateObjectCharge): no cursor yet
            }

            var aim = p.RestoredAim;
            float aimScale = RaidVpEffects.Choice(p, def.Id) == 1 ? 1.5f : 1f;
            aim.x = RaidMath.Clamp(
                aim.x + move.x * 500 * ElementPixelX * dt * aimScale,
                -550 * ElementPixelX * aimScale,
                550 * ElementPixelX * aimScale);
            aim.y = RaidMath.Clamp(
                aim.y + move.y * 500 * ElementPixelY * dt * aimScale,
                -200 * ElementPixelY * aimScale,
                200 * ElementPixelY * aimScale);
            p.RestoredAim = aim;

            foreach (var z in Zones)
            {
                if (SameSpell(z, p, id) && z.HitIndex >= p.RestoredThunderIndex)
                {
                    z.Center = p.Position + aim;
                }
            }

            float phase = def.Hits[p.RestoredThunderIndex].Delay - ElementalistEngineSource.ThunderStrikeLeadMs * .001f - (aimScale > 1
                ? .5f
                : 0f) + held;
            bool input = begin || cmd != null && cmd.Pressed(def.Id);
            bool due = p.ActionElapsed + dt >= phase - .00001f; // the deadline strike: the def phase arrives by itself this tick
            if (!due && !(input && TickIndex >= p.RestoredThunderReady))
            {
                return;
            }

            if (!due)
            {
                float jump = phase - dt - p.ActionElapsed; // lands on the phase start with this tick's own clock advance
                p.ActionElapsed += jump;
                p.AttackTime = Math.Max(0f, p.AttackTime - jump / Math.Max(.0001f, p.ActionRate));

                foreach (var z in Zones)
                {
                    if (SameSpell(z, p, id) && z.Age < 0)
                    {
                        z.Age += jump;
                    }
                }
            }

            pending[id] = 0;
            p.RestoredThunderIndex++;
            // (now - last strike) > interval ms in world time: the first tick past it
            p.RestoredThunderReady = TickIndex + (int)Math.Floor(ThunderShotInterval(def) / FixedStep + .0001f) + 1;
        }
    }
}
