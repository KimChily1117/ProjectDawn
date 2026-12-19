#nullable disable
using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int NenRoarProtectionUntil, NenFlowerReadyTick;

        // 2026-12-10 VP clone presentation (Research/nen-vp-clones-20261210/SPEC.md). Scalars only: Clone() = MemberwiseClone copies them,
        //  RaidSnapshotCodec carries them (v111) and DawnRaidTransport hands the projected PlayerState list to the display sim as a whole.
        //  섬광환격 VP2: one CNOcularSpectrumObject at the cast spot (SaintIllusionCast_Illusion.ani, ANI speed = the caster's).
        public int NenSaintCloneRoom, NenSaintCloneFacing, NenSaintCloneBornTick, NenSaintCloneUntilTick;
        public float NenSaintCloneRate;
        public RaidVector NenSaintClonePos;
        //  광룡십삼장 VP2: LightDragonThirteenFighterIllusion.obj at caster x + facing x static[28] (550 px); z = 0 -> state 2 (jump move
        //  50 ms up 200 px) -> state 3 NenHitIllusion 2400 ms -> state 4 MoveIllusion (220 ms forward 209 px down to z 0, then destroyed);
        //  airborne -> state 3 at once; ANI speed = the caster's. NenDragonCloneAction = the caster action it belongs to (owner state != 0x5b
        //  destroys the object).
        public int NenDragonCloneRoom, NenDragonCloneFacing, NenDragonCloneBornTick, NenDragonCloneUntilTick, NenDragonCloneAction;
        public float NenDragonCloneRate, NenDragonCloneHeight;
        public bool NenDragonCloneGrounded;
        public RaidVector NenDragonClonePos;
        //  흡기공탄 VP1: two CNOcularSpectrumObjects 50 px behind the caster at y -/+ 50 (Back / Front body ANI). NenAbsorbClonePos = the
        //  point behind the caster (both clones share x); the ANI speed is the skill's own (210 % then 100 %), not the caster's.
        public int NenAbsorbCloneRoom, NenAbsorbCloneFacing, NenAbsorbCloneBornTick, NenAbsorbCloneUntilTick;
        public RaidVector NenAbsorbClonePos;
        //  사자후 VP2: one RoarStunIllusion.obj [const data][0] = 170 px in front of the caster on the floor (RoarStun_Illusion.ani 3150 ms).
        public int NenRoarCloneRoom, NenRoarCloneFacing, NenRoarCloneBornTick, NenRoarCloneUntilTick;
        public float NenRoarCloneRate;
        public RaidVector NenRoarClonePos;
    }

    public static partial class SkillBook
    {
        static readonly Dictionary<int, SkillDef> NenEvolutionVariants = new Dictionary<int, SkillDef>();

        internal static SkillDef NenEvolutionFor(PlayerState owner, SkillDef original)
        {
            int id = original.SourceListIndex;

            if (id == 8 && owner != null && owner.NenStandingIllusion && original.OwnerJob == CharacterJob.FemaleNenMaster)
            {
                return NenStandingIllusionDef(original); // 2026-12-03 환영폭쇄
            }

            if (id != 15 && id != 16 && id != 24 && id != 25 && id != 90 && id != 100 && id != 110)
            {
                return original;
            }

            int choice = RaidVpEffects.Choice(owner, original.Id);
            bool paired = id == 15 && RaidVpEffects.Choice(owner, NenChainBase(100).Id) == 2;

            if (choice == 0 && !paired)
            {
                return original;
            }

            int key = id * 8 + choice + (paired ? 4 : 0);
            lock (NenEvolutionVariants)
            {
                if (NenEvolutionVariants.TryGetValue(key, out var cached))
                {
                    return cached;
                }

                var d = original.Copy();
                d.Hits = Array.ConvertAll(original.Hits, h => h.Copy());

                if (d.BodyStarts != null)
                {
                    d.BodyStarts = (float[])d.BodyStarts.Clone();
                }

                if (paired || id == 100 && choice == 2)
                {
                    ShortenNenWindup(d, d.ReleaseAt * .8f);

                    if (paired)
                    {
                        foreach (var h in d.Hits)
                        {
                            h.Damage *= .67f;
                        }
                    }
                }

                if (choice > 0)
                {
                    switch (id)
                    {
                        case 16:
                            if (choice == 1)
                            {
                                float boxCenter = 29.5f * RaidSimulation.NenFieldScale * RaidVpEffects.Get(original.Id, choice).Range;
                                foreach (var h in d.Hits)
                                {
                                    // VP1 launches at the caster. Each 13 ms pulse samples the same flight once.
                                    // The base field's stationary +107 px spawn and a second tick of motion don't apply.
                                    float flight = h.Delay - d.ReleaseAt + h.Active * .5f;
                                    h.Offset.x = RaidSimulation.NenFieldTorsoX + RaidSimulation.NenFieldSpeed * flight
                                        + boxCenter * RaidPcSkills.HitScale / RaidPcSkills.PxX;
                                }
                            }
                            else
                            {
                                d.Hits = new[] { CombinedNenHit(d) };
                                d.Hits[0].Offset.x = 200f * RaidPcSkills.HitScale / RaidPcSkills.PxX;
                                d.Hits[0].Detach = -1f;
                            }
                            break;
                        case 24:
                            if (choice == 1)
                            {
                                var hits = new List<HitSpec>();

                                foreach (var h in d.Hits)
                                {
                                    h.Follow = false;
                                    h.Damage *= .5f;
                                    //  behind the caster (dir 0 -> x + 50, else x - 50) at y - 50 (Back) / y + 50 (Front); the shots leave
                                    //  from them. Source px at the player draw scale 1.15 like the attack boxes (was y +-20, x 0).
                                    h.Offset.x -= RaidSimulation.NenAbsorbClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxX;
                                    var other = h.Copy();
                                    h.Offset.y -= RaidSimulation.NenAbsorbClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxY;
                                    other.Offset.y += RaidSimulation.NenAbsorbClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxY;
                                    hits.Add(h);
                                    hits.Add(other);
                                }

                                d.Hits = hits.ToArray();
                            }
                            else
                            {
                                for (int i = 0; i < d.Hits.Length; i++)
                                {
                                    var h = d.Hits[i];
                                    h.Follow = false;
                                    h.Offset = RaidVector.zero;
                                    h.Delay = d.ReleaseAt + 3f * i / d.Hits.Length;
                                    h.Active = 3f / d.Hits.Length;
                                }
                            }
                            break;
                        case 25:
                            if (choice == 1)
                            {
                                // 2026-12-11 the proven part of option 1 (saintillusion.skl [variation point] [option1], NenSaintVp1Hit);
                                //  was hand-coded (whole offset x .8, hit times / .8)
                                for (int i = 0; i < d.Hits.Length && i < RaidNenSaint.ExplosionShiftPx.Length; i++)
                                {
                                    RaidSimulation.NenSaintVp1Hit(d.Hits[i], i);
                                }
                            }
                            else
                            {
                                d.Hits = new[] { CombinedNenHit(d) };
                                d.AdvanceUntil = d.Hits[0].Delay - d.ReleaseAt;
                                d.AdvanceDelay = d.ReleaseAt;
                                d.Advance = d.Hits[0].Half.x / Math.Max(.01f, d.AdvanceUntil);
                                d.Hits[0].Follow = true;
                            }
                            break;
                        case 90:
                            if (choice == 1)
                            {
                                ShortenNenWindup(d, 0f);
                                d.Clip = d.ReleaseClip;
                                d.BodySequence = new[] { d.ReleaseClip };
                                d.BodyStarts = new[] { 0f };
                                d.Duration /= 1.25f;
                                d.Lock /= 1.25f;

                                foreach (var h in d.Hits)
                                {
                                    h.Delay *= .75f;
                                    h.Active *= .75f;
                                }
                            }
                            break;
                        case 110:
                            if (choice == 1)
                            {
                                var hit = CombinedNenHit(d);
                                // Remove the five small-dragon emission cycles from the body sequence.
                                float flight = (d.FinishAt - d.BodyStarts[2]) * 4f;
                                d.BodySequence = new[] { d.BodySequence[0], d.BodySequence[2], d.FinishClip };
                                d.BodyStarts = new[] { 0f, d.ReleaseAt, d.ReleaseAt + flight };
                                d.Duration = d.Lock = d.BodyStarts[2] + (original.Duration - original.FinishAt);
                                d.FinishAt = hit.Delay = d.BodyStarts[2];
                                // VP1's combined strike and its dragon drawing (client, zone age -0.88 s) stay on the cast clock: the VP1
                                //  dragon / explosion path is not read from the exe yet (SPEED-SCALE-AUDIT.md §5)
                                hit.Detach = -1f;
                                d.Hits = new[] { hit };
                                SetNenDragonAdvance(d, d.ReleaseAt, flight, RaidSimulation.NenDragonCasterMovePx);
                            }
                            else
                            {
                                //  dragons carry no attack flag (14373f44e..45a) -- every strike is the caster's own object.
                                //  MiniExp (oncreate 143746cb7, static[27]) plays Floor_ExplosionVP.ani + MiniExpVp.atk: a wider ATTACK
                                //  (.skl vp2 [multi hit] attack1 code 10 over the five objects). LastExp: [multi hit] attack2 default 2 80.
                                //  Hits 6..10 / 11 = the second strikes (same object, same place; was: a copy standing at the clone).
                                var hits = new List<HitSpec>(d.Hits);

                                for (int i = 0; i < d.Hits.Length; i++)
                                {
                                    var h = d.Hits[i];
                                    bool mini = i < RaidSimulation.NenSmallDragonFlags;

                                    if (mini)
                                    {
                                        var box = RaidNenDragonVp.MiniVp;
                                        h.Offset = box.Offset;
                                        h.Half = box.Half;
                                        h.Reaction = box.Reaction;
                                        h.Push = box.Push;
                                        h.Lift = box.Lift;
                                        h.Active = RaidNenDragonVp.MiniVpRehit;
                                    }

                                    var again = h.Copy();
                                    again.Delay += mini ? RaidNenDragonVp.MiniVpRehit : RaidNenDragonVp.LastVp2Rehit;
                                    hits.Add(again);
                                }

                                d.Hits = hits.ToArray();
                                d.Cooldown = 60f;
                                SetNenDragonAdvance(d, d.AdvanceDelay, d.AdvanceUntil, RaidSimulation.NenDragonMovePx);
                            }
                            break;
                    }
                }

                return NenEvolutionVariants[key] = d;
            }
        }

        //  proc 143749720 substate 0 (StartJump_Body): z = 14731bb40(0, static[0] = 200, ANI time, static[5] = 50 x 100 / rate) (ease-out
        //   D(2u - u^2)), x + static[4] = 0; ANI time >= that duration -> substate 1, so StartJump shows 50 ms of its 320 ms;
        //  substate 1 (NenHit_Body, 2400 ms) holds the height (state setter 14374d59b: vertical speed 0); ANI end -> substate 2;
        //  substate 2 (Move_Body, setter 14374d35d..4d8): one move request, x forward static[7] = 220 (VP2 option 7 % -5 -> 209),
        //   y + static[8] = 0, z -> 0, static[14] = 220 ms x 100 / rate (VP1 option 14 % 300 -> 880), every axis linear (14731cd90).
        //  The generated def kept the whole StartJump ANI and no lift / advance.
        internal static void ApplyNenDragonSourcePath(List<SkillDef> skills)
        {
            var s = skills.Find(x => x.Key == "nenmaster_110");

            if (s == null || s.BodyStarts == null || s.BodyStarts.Length != 4 || s.ReleaseAt <= RaidSimulation.NenDragonJumpSeconds)
            {
                return;
            }

            s.BodyStarts = (float[])s.BodyStarts.Clone();
            ShortenNenWindup(s, RaidSimulation.NenDragonJumpSeconds);
            SetNenDragonAdvance(s, s.BodyStarts[2], RaidSimulation.NenDragonMoveSeconds, RaidSimulation.NenDragonCasterMovePx);
        }

        static void SetNenDragonAdvance(SkillDef d, float start, float seconds, float px)
        {
            d.AdvanceDelay = start;
            d.AdvanceUntil = seconds;
            d.Advance = px * RaidPcSkills.HitScale / RaidPcSkills.PxX / seconds;
        }

        static void ShortenNenWindup(SkillDef d, float newRelease)
        {
            float removed = d.ReleaseAt - newRelease;
            d.ReleaseAt = newRelease;
            d.Duration -= removed;
            d.Lock -= removed;

            if (d.FinishAt > 0)
            {
                d.FinishAt -= removed;
            }

            if (d.SourceCastSeconds > 0)
            {
                d.SourceCastSeconds = Math.Max(0f, d.SourceCastSeconds - removed);
            }

            if (d.BodyStarts != null)
            {
                for (int i = 1; i < d.BodyStarts.Length; i++)
                {
                    d.BodyStarts[i] = Math.Max(0f, d.BodyStarts[i] - removed);
                }
            }

            foreach (var h in d.Hits)
            {
                h.Delay = Math.Max(0f, h.Delay - removed);

                if (h.Detach >= 0f)
                {
                    h.Detach = Math.Max(0f, h.Detach - removed); // the object's creation moves with the body (HitSpec.Detach)
                }
            }
        }

        static HitSpec CombinedNenHit(SkillDef d)
        {
            var hit = d.Hits[d.Hits.Length - 1].Copy();
            hit.Damage = 0;
            hit.Repeat = 1;

            foreach (var h in d.Hits)
            {
                hit.Damage += h.Damage * Math.Max(1, h.Repeat);
            }

            return hit;
        }
    }

    public partial class RaidSimulation
    {
        // The original White Tiger Start Move ANI event occurs at 80/60/90/50/100 ms.
        // Fighter.chr's fast basic velocity and deceleration provide the Dawn movement envelope.
        static readonly float[] TigerStepStarts = { .08f, .06f, .09f, .05f, .10f };

        //  [attack x accel fast] -10000, fighter.chr) apply only when the horizontal input equals the facing; the opposite direction
        //  gives 0 / 0; neutral input uses the normal values ([attack x velocity] 0 / [attack x accel] 0) = no step. 미확인: the
        //  tiger (skill 79) neutral branch reads skill data (1422df6c0) that was not decoded -- kept at 0 (the chr normal value).
        public static bool NenBasicStepInput(RaidVector move, int facing) => move.x * facing > .0001f;

        static void StartNenBasicStep(PlayerState p, SkillDef def, RaidVector move, int facing)
        {
            if (p.ActionAirborne || p.RestoredNenTigerDash || p.RestoredNenDashBasic || def.Hits.Length == 0)
            {
                return;
            }

            if (!NenBasicStepInput(move, facing))
            {
                return;
            }

            bool tiger = RaidNenTiger.Active(p);
            float start = tiger ? TigerStepStarts[RaidNenTiger.Step(p)] : def.Hits[0].Delay;
            float rate = p.ActionRate;
            p.LungeDelay = start / rate;
            p.LungeSpeed = p.Facing * 1200f * SourceWorldX * rate;
            p.LungeDecel = p.Facing * 10000f * SourceWorldX * rate * rate;
            p.LungeTime = .12f / rate;
        }

        bool TryNenFlowerGuard(PlayerState p, AttackZone zone, float damage)
        {
            if (p.Job != CharacterJob.FemaleNenMaster || damage <= 0 || TickIndex < p.NenFlowerReadyTick ||
               zone.Tag == "RoomBurn" || zone.Tag == "ChargeTrail" || zone.Tag == "RoomMeteorImpact")
            {
                return false;
            }

            // nenshield.skl, dungeon level 1, first column: 60000 ms between defensive blooms.
            p.NenFlowerReadyTick = TickIndex + RaidSetEffects.Ticks(60000);
            Emit("NenFlowerGuard", p.Position, damage, p.Id);
            return true;
        }

        bool TryNenEvolutionInput(PlayerState p, float[] pending, RaidVector move, int facing)
        {
            if (!NenChainLive(p) || p.AttackTime <= 0 || ProtoFzSkillBlocked(p.Id))
            {
                return false;
            }

            var from = SkillBook.For(p, p.ActiveSkill);

            if (RaidAwakeningInvincible.Is(p.Job, from))
            {
                return false;
            }

            var roar = SkillBook.NenChainBase(15);

            if (from.Id != roar.Id && RaidVpEffects.Choice(p, roar.Id) == 2 && TryBufferedSkill(p, roar.Id, pending, move, facing))
            {
                return true;
            }

            if (from.OwnerJob != p.Job)
            {
                return false;
            }

            var dragon = SkillBook.NenChainBase(90);

            if (RaidVpEffects.Choice(p, dragon.Id) != 2)
            {
                return false;
            }

            if (from.Id == dragon.Id)
            {
                return p.ActionElapsed >= from.ReleaseAt && TryBufferedSkill(p, SkillBook.NenChainBase(110).Id, pending, move, facing);
            }

            if (from.Hits.Length == 0)
            {
                return false;
            }

            float last = 0;

            foreach (var h in from.Hits)
            {
                last = Math.Max(last, h.Delay + h.Telegraph + (Math.Max(1, h.Repeat) - 1) * h.Interval);
            }

            return p.ActionElapsed >= last && TryBufferedSkill(p, dragon.Id, pending, move, facing);
        }

        void CastNenCloneRoar(PlayerState p, SkillDef def, VpEffect vp)
        {
            p.Mp -= def.Mp;
            VpSpendCooldown(p, (int)def.Id, vp, def.Cooldown * RaidSetEffects.SkillCooldownRate(p, def));
            float power = CastDamageMultiplier(p, def.Id, def, vp);
            float size = vp.Range * SetRange(p) * MuseRules.RangeMultiplier(p, TickIndex);
            var h = def.Hits[0];
            var offset = new RaidVector(h.Offset.x * p.Facing, h.Offset.y);
            // 2026-12-10 the VP2 roar belongs to the clone (SPEC §9.2): RoarStun_Illusion.ani frame 5 carries [OFFSET] Create RoarStun 8 0 102,
            //  hook 145180ad0 -> 145179720 creates RoarStun.obj at the clone's x + facing x 8 px, the clone's y, z = 0, at the start of that
            //  frame = 520 ms of the clone ANI (at the clone's rate). The object's strike window starts at its creation (the base hit's
            //  Delay is the caster's 500 ms cast only), so only the place and the start time change here.
            StartNenRoarClone(p);
            var spot = p.NenRoarClonePos + new RaidVector(p.NenRoarCloneFacing * NenRoarSpawnPx * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
            offset = spot + offset - p.Position;
            float rate = Math.Max(.0001f, p.ActionRate);
            AddZone(new AttackZone
            {
                FromPlayer = true,
                RoomId = p.RoomId,
                OwnerId = p.Id,
                Skill = (int)def.Id,
                SourceAction = -1 - TickIndex,
                HitIndex = 0,
                Tag = def.Name,
                Center = p.Position + offset,
                Offset = offset,
                Facing = p.Facing,
                HalfSize = h.Half * size,
                Shape = h.Shape,
                Radius = h.Radius * size,
                Age = -NenRoarSpawnSeconds / p.NenRoarCloneRate * rate, // Age runs at PlaybackRate: starts 520 ms / clone rate from now
                ActiveTime = h.Active,
                Recovery = h.Recovery,
                Damage = h.Damage * power,
                PlaybackRate = rate,
                BoxEntry = RaidPlayerAttackBoxes.Bind(def.Key, 0, h)
            });
            Emit("Skill", p.Position, (int)def.Id, p.Id);
            var evt = Events[Events.Count - 1];
            evt.Facing = p.Facing;
            evt.SourceAction = -1 - TickIndex;
        }

        public const int NenDragonMiniVpBoxOrdinal = 6;

        //  creation 14517cc10 at caster x +/- the body marker's x ('Create Illusion' 37 / 58 / 37 / -3), y - 1, the caster's z;
        //  oncreate 145183460 SetScale = level[5] x 0.01 (1.40) and ANI rate = level[4] % (136); proc 1451820c2..145182179 slides
        //  illusions 1..3 to x +/- level[3] (200 px), ease-out D(2u - u^2) over the whole ANI (14731bb40 kind 1, whole px);
        //  proc 1451821a7 removes the object when its ANI ends. The explosion zone of the same hit already holds everything the
        //  drawing needs (creation spot = zone centre - offset, clock = zone age: detached, real time), so there is no sim state.
        //  Base and option 1 (slide 160 px, 163.2 %); the VP2 def changes the hits (its own illusions are not read from the exe).
        //  2.04 -> 2.652), [level] 3 % -20 (slide 200 -> 160 px), [level] 4 % 20 (cast and illusion ANI 136 -> 163.2 %).
        //  [static] 1 + 1 and [static] 2 % 30 are not read from the exe (미확인) and change nothing here.
        public const float NenSaintVp1Size = 1.3f, NenSaintVp1Rate = 1.2f, NenSaintVp1Slide = .8f;

        // turns a base 섬광환격 explosion hit (index i) into its option-1 form
        internal static void NenSaintVp1Hit(HitSpec h, int i)
        {
            float k = RaidPcSkills.HitScale / RaidPcSkills.PxX;
            float shift = RaidNenSaint.ExplosionShiftPx[i] * k;
            h.Offset.x = shift + RaidNenSaint.Vp1ShiftDeltaPx[i] * k + (h.Offset.x - shift) * NenSaintVp1Size;
            h.Offset.y *= NenSaintVp1Size;
            h.Half.x *= NenSaintVp1Size;
            h.Half.y *= NenSaintVp1Size;

            if (h.Detach >= 0f)
            {
                h.Delay = h.Detach + (h.Delay - h.Detach) / NenSaintVp1Rate; // the illusion's marker on its own, faster ANI
            }
        }

        public static bool NenSaintIllusionAt(AttackZone zone, float extraSeconds, out int index, out float clipMs, out RaidVector at)
        {
            index = -1;
            clipMs = 0f;
            at = default;

            if (zone == null || !zone.FromPlayer || zone.HitIndex < 0 || zone.HitIndex >= RaidNenSaint.IllusionClip.Length
                || !SkillBook.Valid((SkillId)zone.Skill))
            {
                return false;
            }

            var d = SkillBook.Get((SkillId)zone.Skill);

            if (d.OwnerJob != CharacterJob.FemaleNenMaster || d.SourceListIndex != 25 || d.Hits == null
                || d.Hits.Length != RaidNenSaint.IllusionClip.Length)
            {
                return false;
            }

            var h = d.Hits[zone.HitIndex];
            int facing = zone.Facing < 0 ? -1 : 1;
            bool vp1 = false;

            if (h.Detach < 0f)
            {
                return false;
            }

            if (Math.Abs(zone.Offset.x * facing - h.Offset.x) > .001f || Math.Abs(zone.Offset.y - h.Offset.y) > .001f)
            {
                h = h.Copy();
                NenSaintVp1Hit(h, zone.HitIndex);
                vp1 = true;

                if (Math.Abs(zone.Offset.x * facing - h.Offset.x) > .001f || Math.Abs(zone.Offset.y - h.Offset.y) > .001f)
                {
                    return false; // the VP2 def's hit
                }
            }

            index = zone.HitIndex;
            // the explosion is made RaidNenSaint.IllusionMarkerMs / rate after the illusion: Delay - Detach on the zone's own clock
            clipMs = (zone.Age + extraSeconds + (h.Delay - h.Detach)) * 1000f * RaidNenSaint.IllusionRate * (vp1 ? NenSaintVp1Rate : 1f);
            int total = RaidNenSaint.IllusionTotalMs[index];

            if (clipMs < 0f || clipMs >= total)
            {
                return false;
            }

            float u = clipMs / total;
            int slide = (int)(RaidNenSaint.IllusionSlidePx[index] * (vp1 ? NenSaintVp1Slide : 1f) * (2f * u - u * u));
            at = zone.Center - zone.Offset;
            at.x += facing * (RaidNenSaint.IllusionBornPx[index] + slide) * SourceWorldX;
            return true;
        }

        // the live frame (and the part of it played) of an illusion ANI at clipMs
        public static int NenSaintIllusionFrame(int index, float clipMs, out float part)
        {
            var delays = RaidNenSaint.IllusionDelays[index];
            int frame = 0;

            while (frame < delays.Length - 1 && clipMs >= delays[frame])
            {
                clipMs -= delays[frame];
                frame++;
            }

            part = Math.Min(1f, Math.Max(0f, clipMs / Math.Max(1, delays[frame])));
            return frame;
        }


        void PrepareNenEvolution(PlayerState p, SkillDef d)
        {
            int choice = RaidVpEffects.Choice(p, d.Id);

            if (d.SourceListIndex == 100 && choice == 2)
            {
                int roar = (int)SkillBook.NenChainBase(15).Id;
                p.Cooldowns[roar] = 0;
                p.ChargesUsed[roar] = 0;
            }

            if (d.SourceListIndex == 15 && choice == 1)
            {
                p.StunTime = 0;
            }

            if (choice == 0)
            {
                return;
            }

            if (d.SourceListIndex == 25 && choice == 2)
            {
                StartNenSaintClone(p);
            }

            if (d.SourceListIndex == 110 && choice == 2)
            {
                StartNenDragonClone(p);
            }

            if (d.SourceListIndex == 24 && choice == 1)
            {
                StartNenAbsorbClones(p);
            }

            if (d.SourceListIndex != 16
                && d.SourceListIndex != 24
                && d.SourceListIndex != 25
                && d.SourceListIndex != 90
                && d.SourceListIndex != 110)
            {
                return;
            }

            foreach (var z in Zones)
            {
                if (!z.FromPlayer || z.OwnerId != p.Id || z.Skill != (int)d.Id || z.SourceAction != p.ActionSequence)
                {
                    continue;
                }

                if (d.SourceListIndex == 110)
                {
                    int canonical = choice == 1 ? 5 : z.HitIndex % 6;
                    var baseHit = SkillBook.Get(d.Id).Hits[canonical];
                    // 2026-12-11 VP2 MiniExp = Floor_ExplosionVP.ani ATTACK BOX -190 -65 -65 432 130 144 (both 80 ms frames): the 3D
                    //  table row of ordinal NenDragonMiniVpBoxOrdinal (Tools/PlayerAttackBoxesManual.txt); the base row is the default box
                    z.BoxEntry = choice == 2 && canonical < NenSmallDragonFlags
                        ? RaidPlayerAttackBoxes.Bind(d.Key, NenDragonMiniVpBoxOrdinal, RaidNenDragonVp.MiniVp)
                        : RaidPlayerAttackBoxes.Bind(d.Key, canonical, baseHit);
                }
                else if (d.SourceListIndex == 24 && choice == 1)
                {
                    var baseHit = SkillBook.Get(d.Id).Hits[z.HitIndex / 2];
                    z.BoxEntry = RaidPlayerAttackBoxes.Bind(d.Key, z.HitIndex / 2, baseHit);
                }
            }
        }

        // 2026-12-10 VP clones (Research/nen-vp-clones-20261210/SPEC.md §1-4, §9). Presentation only: no clone carries a hit here
        //  except the 사자후 VP2 roar, which CastNenCloneRoar places at the clone (섬광 VP2's attack object belongs to the caster's
        //  substate 7; the 광룡 VP2 clone's [SET FLAG] attacks are recorded in SPEC §9 and not built).
        public const float NenAbsorbClonePx = 50f, NenDragonClonePx = 550f;

        // Energy Field VP1. Height is measured from the caster's feet in source pixels.
        public const float NenFieldHeightPx = 62f, NenFieldScale = 1.32f;
        // The shoot pose leans forward relative to the foot pivot (measured in the Unity gallery).
        public const float NenFieldTorsoX = 24f * RaidPcSkills.HitScale / RaidPcSkills.PxX;
        public const float NenFieldSpeed = 750f * RaidPcSkills.HitScale / RaidPcSkills.PxX;
        // saintillusioncast_illusion.ani 18 x 25 ms; lightdragonthirteennenhitillusion_body.ani 2400 ms; ...moveillusion_body.ani 1 x 220 ms.
        //  NenDragonJumpSeconds = the state-2 move time static[5] x 100 / rate % = 50 ms (the 320 ms StartJumpIllusion ANI is cut there:
        //  the move-finish functor 143740c50 sets state 3); NenDragonMoveSeconds = static[14] x 100 / rate % = 220 ms.
        public const float NenSaintCloneSeconds = .45f, NenDragonJumpSeconds = .05f, NenDragonHitSeconds = 2.4f, NenDragonMoveSeconds = .22f;
        // lightdragonthirteen.skl [static data] [0] = 200 (state-2 rise), [7] = 220 with the VP2 option "[static] 7 % -5" = 209 (state-4
        //  forward move); [4] = 0 (state-2 x move) and [8] = 0 (state-4 y move) move nothing.
        public const float NenDragonRisePx = 200f, NenDragonMovePx = 209f;
        public const float NenRoarClonePx = 170f, NenRoarCloneSeconds = 3.15f;
        // roarstun_illusion.ani frame 5 [OFFSET] Create RoarStun 8 0 102; frames 0-4 = 180 + 30 + 30 + 70 + 210 = 520 ms
        public const float NenRoarSpawnPx = 8f, NenRoarSpawnSeconds = .52f;
        public const string NenSaintCloneClip = "saintillusioncast_illusion.ani",
            NenDragonJumpClip = "lightdragonthirteenstartjumpillusion_body.ani",
            NenDragonHitClip = "lightdragonthirteennenhitillusion_body.ani",
            NenDragonMoveClip = "lightdragonthirteenmoveillusion_body.ani",
            NenAbsorbBackClip = "inhaledenergytalismanillusionback_body.ani",
            NenAbsorbFrontClip = "inhaledenergytalismanillusionfront_body.ani",
            NenRoarCloneClip = "roarstun_illusion.ani";

        static int NenCloneTicks(float sourceSeconds, float rate) =>
            Math.Max(1, (int)Math.Ceiling(sourceSeconds / Math.Max(.0001f, rate) / FixedStep - 1e-4f));

        void StartNenSaintClone(PlayerState p)
        {
            p.NenSaintClonePos = p.Position;
            p.NenSaintCloneFacing = p.Facing < 0 ? -1 : 1;
            p.NenSaintCloneRoom = p.RoomId;
            p.NenSaintCloneRate = Math.Max(.0001f, p.ActionRate);
            p.NenSaintCloneBornTick = TickIndex;
            p.NenSaintCloneUntilTick = TickIndex + NenCloneTicks(NenSaintCloneSeconds, p.NenSaintCloneRate);
        }

        //   state 2 (1437481bf..14374849b) body StartJumpIllusion + a move request (1469609b0 / 14696bbb0): z + static[0] over
        //    static[5] x 100 / rate ms, z interpolation type 1 (14731bc50: start + D(2u - u^2)); move finish (1469730d0 -> 143740c50) -> state 3;
        //   state 3 body NenHitIllusion; ANI end -> state 4 (proc 1437460c6..12c);
        //   state 4 (143747ef3..148078) body MoveIllusion + a move request: x forward static[7], y + static[8], z -> 0 over
        //    static[14] x 100 / rate ms, every axis type 2 (14731cd90 linear); the proc destroys the object at z <= 0 (14374609a..c4).
        //  The proc also destroys the object when the owner's state is no longer 0x5b (143746066..7a) = NenDragonCloneAction.
        // the 광룡십삼장 caster's height (JumpHeight units) on the action clock: rise to static[0] over the StartJump part (ease-out),
        //  held through NenHit, linear to the floor over the Move part (the def's advance window). SPEC §10.
        public const float NenDragonCasterMovePx = 220f;

        // 2026-12-10 (user: "원본대로") the skill's own ANI rate, state setter 14374d16c..23e (every substate):
        //  h = 141fb5090(skill, 4, static[21] = 70 x 0.01) = trunc((max(0, cast speed permille - 1000) x 0.001 x 0.7 + 1) x 1000),
        //  castRate = this game's cast speed factor (RaidSimulation.CastRateBase: 1 = no bonus). The move times (static ms x 100 / rate),
        //  the strike clock and the VP2 clone all run on PlayerState.ActionRate, which BeginPlayerAction sets from this.
        public static float NenDragonSourceRate(float castRate)
        {
            int permille = (int)(castRate * 1000f + .5f);
            int h = (int)((Math.Max(0, permille - 1000) * .001f * .7f + 1f) * 1000f);
            return (int)(150 * h * .01f) / 1000f;
        }

        //   cast speed, every state: 42 넨 가드 (142b5bf66), 100 태사자후 (140ba40df), 109 기옥탄 (14374d82e), 128 뇌전격 (1448f5061, 1448f5340)
        //   fixed: 25 섬광환격 level[4] = 136 % (14518a5ea; VP option 1 [level] 4 % 20 -> 163.2 %), 121 쌍뢰룡 100 % (1462fb8e6)
        //   100 % x (1 + static x cast bonus), helper 141fb5090(4, static x 0.01): 90 광룡승천파 static[4] = 70 (14159e6dc..744),
        //    120 천뢰분신보 static[1] = 20 (1462ff3df..431)
        //   by state (cast = true below, the others fixed 100 %): 16 기공장 Charge cast / Shoot fixed (142b5aa81, 142b59ed8, 142b5a389),
        //    24 흡기공탄 cast body cast / attack body fixed (14374bf89, 14374c3eb), 129 비룡나선파 Charge cast / 1St fixed / 2St cast
        //    (1448f4cc9, 1448f4ad7, 1448f49a1) -> rate = the fixed 100 %, the cast states are stretched by RaidCastSpeed (NenCastWindows).
        //  The result is the source ANI rate (1 = 100 %); BeginPlayerAction multiplies the player tempo like 광룡십삼장.
        public static readonly bool NenFixedRatesUseCastSpeed = true;

        public static bool NenSourceBodyRate(int sourceListIndex, int vpChoice, float castRate, out float rate, out float castPhaseRate)
        {
            int permille = (int)(castRate * 1000f + .5f);
            float cast = permille / 1000f;
            rate = castPhaseRate = 0f;

            // 2026-12-11 user after playing the original-rate build ("넨마스터 느리고 ... 캐속 적용시키고 해야할듯", "캐스트 속도는 모든 직업 다
            //  적용"): PROJECT RULE, not the original -- the phases the original leaves at a fixed rate, and the partial factors
            //  (0.7 / 0.2 of the cast bonus), take the whole cast speed: fixed permille x cast speed. With the default equipment
            //  (cast +57 %, passive +51 %) the fixed 100 % phases ran 2.1 times slower than the cast-speed skills beside them.
            if (NenFixedRatesUseCastSpeed)
            {
                switch (sourceListIndex)
                {
                    case 42:
                    case 100:
                    case 109:
                    case 128:
                    case 90:
                    case 120:
                    case 16:
                    case 24:
                    case 129:
                        rate = cast;
                        return true;
                    case 25:
                        rate = (vpChoice == 1 ? 1.632f : 1.36f) * cast;
                        return true;
                    case 121: // the awakening keeps the original's fixed 100 % (its cut-in / cinematic schedule)
                        rate = 1f;
                        return true;
                }

                return false;
            }

            switch (sourceListIndex)
            {
                case 42:
                case 100:
                case 109:
                case 128:
                    rate = cast;
                    return true;
                case 25:
                    rate = vpChoice == 1 ? 1.632f : 1.36f;
                    return true;
                case 121:
                    rate = 1f;
                    return true;
                case 90:
                    rate = (int)((Math.Max(0, permille - 1000) * .001f * .7f + 1f) * 1000f) / 1000f;
                    return true;
                case 120:
                    rate = (int)((Math.Max(0, permille - 1000) * .001f * .2f + 1f) * 1000f) / 1000f;
                    return true;
                case 16:
                case 24:
                case 129:
                    rate = 1f;
                    castPhaseRate = cast;
                    return true;
            }

            return false;
        }

        static readonly ConditionalWeakTable<SkillDef, float[]> NenCastWindowCache = new ConditionalWeakTable<SkillDef, float[]>();
        static readonly float[] NoNenCastWindows = new float[0];

        // the cast-speed states of a by-state skill as [from, to) pairs of the def's own timeline (null = not such a skill)
        internal static float[] NenCastWindows(SkillDef d)
        {
            if (d == null || d.OwnerJob != CharacterJob.FemaleNenMaster || d.SourceListIndex != 16 && d.SourceListIndex != 24 && d.SourceListIndex != 129)
            {
                return null;
            }

            var w = NenCastWindowCache.GetValue(
                d,
                def =>
            {
                if (def.SourceListIndex == 129)
                {
                    // Charge_Body | 1St_Body | 2St_Body
                    return def.BodyStarts != null && def.BodyStarts.Length == 3 && def.BodyStarts[1] > 0f
                        ? new[] { 0f, def.BodyStarts[1], def.BodyStarts[2], float.MaxValue }
                        : NoNenCastWindows;
                }

                // 16 EnergyFieldCharge | EnergyFieldShoot, 24 InhaledEnergyCast_Body | InhaledEnergyAttack_Body
                return def.ReleaseAt > 0f ? new[] { 0f, def.ReleaseAt } : NoNenCastWindows;
            });
            return w.Length == 0 ? null : w;
        }

        // 2026-12-10 the great dragon (object 26237), SPEC §10.3: NenHit_Body.ani frame 28 (2160 ms) [OFFSET] Create Dragon -> 14373eab0
        //  makes it at parent x +/- 52, z - 8 and oncreate 1437471e8 attaches it to the parent (it moves with the caster). proc 14374614c:
        //  state 2 DragonStart_00 (4 x 60 = 240 ms) -> state 3 DragonMove_00 ([LOOP]) -> the caster's substate 3 (End_Body, setter 14374d264)
        //  puts it in state 4 DragonEnd_00 (80 + 30 + 30 + 30 + 50 = 220 ms) -> removed. Setter 143748657: the state 2 / 4 ANI rate = the
        //  caster's, so all times here are on the action clock. Presentation only. VP1 (no NenHit part in Dawn's VP1 sequence) = false.
        public const float NenGreatDragonBornSeconds = 2.16f, NenGreatDragonStartSeconds = .24f, NenGreatDragonEndSeconds = .22f;
        public const float NenGreatDragonXPx = 52f, NenGreatDragonZPx = -8f, NenSmallDragonXPx = 51f, NenSmallDragonZPx = -3f;
        // 14374bcb0: the small dragon's move request ends 183 px x object scale short of its target along the flight angle
        public const float NenSmallDragonLengthPx = 183f;

        public static bool NenGreatDragonAt(PlayerState p, float extrapolation, out int state, out float clipSeconds)
        {
            state = 0;
            clipSeconds = 0f;

            if (!IsNenDragonCast(p) || p.Hp <= 0f || p.StunTime > 0f)
            {
                return false;
            }

            var def = SkillBook.NenEvolutionFor(p, SkillBook.Get(p.ActiveSkill));

            if (def.BodyStarts == null || def.BodyStarts.Length != 4 || def.FinishAt <= def.ReleaseAt)
            {
                return false;
            }

            float t = p.ActionElapsed + extrapolation * p.ActionRate;
            float born = def.ReleaseAt + NenGreatDragonBornSeconds;

            if (t < born)
            {
                return false;
            }

            if (t < def.FinishAt)
            {
                float a = t - born;
                state = a < NenGreatDragonStartSeconds ? 2 : 3;
                clipSeconds = state == 2 ? a : a - NenGreatDragonStartSeconds;
                return true;
            }

            clipSeconds = t - def.FinishAt;
            state = 4;
            return clipSeconds < NenGreatDragonEndSeconds;
        }

        static float NenDragonCasterElevation(PlayerState p, float extrapolation)
        {
            if (!IsNenDragonCast(p) || p.ActionElapsed >= p.ActionDuration || p.Hp <= 0f || p.StunTime > 0f)
            {
                return 0f;
            }

            var def = SkillBook.NenEvolutionFor(p, SkillBook.Get(p.ActiveSkill));
            float t = Math.Min(p.ActionDuration, p.ActionElapsed + extrapolation * p.ActionRate);
            float top = NenDragonRisePx * RaidPcSkills.HitScale / RaidPlayerAttackBoxes.JumpPx;

            if (def.AdvanceUntil <= 0f || def.ReleaseAt <= 0f)
            {
                return 0f;
            }

            if (t < def.ReleaseAt)
            {
                float u = t / def.ReleaseAt;
                return top * (2f * u - u * u);
            }

            if (t < def.AdvanceDelay)
            {
                return top;
            }

            float v = (t - def.AdvanceDelay) / def.AdvanceUntil;
            return v >= 1f ? 0f : top * (1f - v);
        }

        void StartNenDragonClone(PlayerState p)
        {
            int facing = p.Facing < 0 ? -1 : 1;
            p.NenDragonCloneFacing = facing;
            p.NenDragonClonePos = p.Position + new RaidVector(facing * NenDragonClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
            p.NenDragonCloneRoom = p.RoomId;
            p.NenDragonCloneHeight = Math.Max(p.JumpHeight, SkillElevation(p));
            p.NenDragonCloneGrounded = p.NenDragonCloneHeight <= .0001f;
            p.NenDragonCloneRate = Math.Max(.0001f, p.ActionRate);
            p.NenDragonCloneAction = p.ActionSequence;
            p.NenDragonCloneBornTick = TickIndex;
            float source = (p.NenDragonCloneGrounded ? NenDragonJumpSeconds : 0f) + NenDragonHitSeconds + NenDragonMoveSeconds;
            p.NenDragonCloneUntilTick = TickIndex + NenCloneTicks(source, p.NenDragonCloneRate);
        }

        // the clip the 광룡 VP2 clone shows after `ageSeconds` of world time, and the time inside that clip (source seconds); null = gone
        public static string NenDragonCloneClipAt(PlayerState p, float ageSeconds, out float clipSeconds) =>
            NenDragonCloneAt(p, ageSeconds, out clipSeconds, out _, out _);

        // + the clone's place: forward = sim x units it has moved along its facing (state 4), height = sim height units (x 65 px like
        //  PlayerState.JumpHeight) above the floor. Source px at the player draw scale 1.15 like the spawn offset.
        public static string NenDragonCloneAt(PlayerState p, float ageSeconds, out float clipSeconds, out float forward, out float height)
        {
            float t = Math.Max(0f, ageSeconds) * Math.Max(.0001f, p.NenDragonCloneRate);
            float rise = NenDragonRisePx * RaidPcSkills.HitScale / RaidPlayerAttackBoxes.JumpPx;
            float top = p.NenDragonCloneGrounded ? rise : Math.Max(0f, p.NenDragonCloneHeight);
            clipSeconds = 0f;
            forward = 0f;
            height = top;

            if (p.NenDragonCloneGrounded)
            {
                if (t < NenDragonJumpSeconds)
                {
                    float u = t / NenDragonJumpSeconds;
                    clipSeconds = t;
                    height = rise * (2f * u - u * u);
                    return NenDragonJumpClip;
                }

                t -= NenDragonJumpSeconds;
            }

            if (t < NenDragonHitSeconds)
            {
                clipSeconds = t;
                return NenDragonHitClip;
            }

            t -= NenDragonHitSeconds;

            if (t >= NenDragonMoveSeconds)
            {
                height = 0f;
                return null;
            }

            float v = t / NenDragonMoveSeconds;
            clipSeconds = t;
            forward = NenDragonMovePx * RaidPcSkills.HitScale / RaidPcSkills.PxX * v;
            height = top * (1f - v);
            return NenDragonMoveClip;
        }

        //  two clones and then (14373e500) the ball object 25641 AbsorbEnergyBall.obj. The clone ANI rate is skill static[4] = 210 (percent)
        //  while the ball object is in state 3 (its etc motion 1 InhaledEnergyTalismanCast_00.ani, also at 210 %); the object's state 4
        //  (hook 1437473a0) sets every clone ANI to 100 %. The clone is removed when its own ANI ends. ANI rule (141e52e7a): a frame lasts
        //  trunc(delay x 100 / rate) ms; a rate change rescales the time already spent in the frame by old / new (141e78410).
        public const int NenAbsorbCloneFastRate = 210;
        static readonly int[] NenAbsorbCloneDelays = { 70, 70, 270, 100, 270, 270, 50, 50, 50, 70, 70, 120, 130, 180, 50, 50, 200 };
        static readonly int[] NenAbsorbBallCastDelays = { 70, 70, 70, 50, 50, 50, 50, 50, 50, 500, 140, 0 }; // frame 11 has no [DELAY]

        // world ms the ball object spends in state 3 = its cast ANI at 210 % (541 ms)
        public static int NenAbsorbCloneFastMs()
        {
            int ms = 0;

            foreach (int d in NenAbsorbBallCastDelays)
            {
                ms += d * 100 / NenAbsorbCloneFastRate;
            }

            return ms;
        }

        // the clone ANI frame after `ageMs` of world time and the part of that frame already played (0..1); -1 = the ANI has ended
        public static int NenAbsorbCloneFrameAt(int ageMs, out float part)
        {
            int fast = NenAbsorbCloneFastMs();
            int age = Math.Max(0, ageMs);
            int t = Math.Min(age, fast);
            int f = 0, length = 0;
            part = 0f;

            for (; f < NenAbsorbCloneDelays.Length; f++)
            {
                length = NenAbsorbCloneDelays[f] * 100 / NenAbsorbCloneFastRate;

                if (t < length)
                {
                    break;
                }

                t -= length;
            }

            if (f >= NenAbsorbCloneDelays.Length)
            {
                return -1;
            }

            if (age < fast)
            {
                part = (float)t / length;
                return f;
            }

            int spent = t * NenAbsorbCloneFastRate / 100; // the rate change rescales the time spent in the current frame
            int left = age - fast;

            for (; f < NenAbsorbCloneDelays.Length; f++)
            {
                int d = NenAbsorbCloneDelays[f];

                if (left < d - spent)
                {
                    part = (float)(spent + left) / d;
                    return f;
                }

                left -= d - spent;
                spent = 0;
            }

            return -1;
        }

        // world ms from the clone's creation to the end of its ANI
        public static int NenAbsorbCloneLifeMs()
        {
            int lo = 0, hi = 4000;

            while (lo < hi)
            {
                int mid = (lo + hi) / 2;

                if (NenAbsorbCloneFrameAt(mid, out _) < 0)
                {
                    hi = mid;
                }
                else
                {
                    lo = mid + 1;
                }
            }

            return lo;
        }

        //  y + 50 (body 0x175); z = the caster's; dir = the caster's; not attached to the owner.
        void StartNenAbsorbClones(PlayerState p)
        {
            int facing = p.Facing < 0 ? -1 : 1;
            p.NenAbsorbCloneFacing = facing;
            p.NenAbsorbClonePos = p.Position - new RaidVector(facing * NenAbsorbClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
            p.NenAbsorbCloneRoom = p.RoomId;
            p.NenAbsorbCloneBornTick = TickIndex;
            p.NenAbsorbCloneUntilTick = TickIndex + Math.Max(1, (int)Math.Ceiling(NenAbsorbCloneLifeMs() * .001f / FixedStep - 1e-4f));
        }

        // the world y of the Back (front = false, source y - 50 = away from the camera) / Front clone
        public static RaidVector NenAbsorbCloneSpot(PlayerState p, bool front) =>
            p.NenAbsorbClonePos + new RaidVector(0f, (front ? -1f : 1f) * NenAbsorbClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxY);

        void StartNenRoarClone(PlayerState p)
        {
            int facing = p.Facing < 0 ? -1 : 1;
            p.NenRoarCloneFacing = facing;
            p.NenRoarClonePos = p.Position + new RaidVector(facing * NenRoarClonePx * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
            p.NenRoarCloneRoom = p.RoomId;
            p.NenRoarCloneRate = Math.Max(.0001f, CastRateBase(p) * RaidActionTempo.PlayerTempo);
            p.NenRoarCloneBornTick = TickIndex;
            p.NenRoarCloneUntilTick = TickIndex + NenCloneTicks(NenRoarCloneSeconds, p.NenRoarCloneRate);
        }

        public bool NenSaintCloneAlive(PlayerState p) => p.NenSaintCloneUntilTick > TickIndex && TickIndex >= p.NenSaintCloneBornTick;
        public bool NenDragonCloneAlive(PlayerState p) =>
            p.NenDragonCloneUntilTick > TickIndex && TickIndex >= p.NenDragonCloneBornTick
            && p.ActionSequence == p.NenDragonCloneAction && (p.ActionDuration > 0f || TickIndex == p.NenDragonCloneBornTick);
        public bool NenAbsorbCloneAlive(PlayerState p) => p.NenAbsorbCloneUntilTick > TickIndex && TickIndex >= p.NenAbsorbCloneBornTick;
        public bool NenRoarCloneAlive(PlayerState p) => p.NenRoarCloneUntilTick > TickIndex && TickIndex >= p.NenRoarCloneBornTick;

        void GatherNenEvolution(PlayerState p, AttackZone z, RaidVector anchor)
        {
            foreach (var m in NabelObjectives)
            {
                if (!m.Active || m.Kind != NabelObjectiveKind.CorridorMob || m.RoomId != p.RoomId ||
                    NabelMobElite(m.Variant) || m.State == MobAir || !Intersects(z, m.Position, NabelMobHalf(m.Variant)))
                {
                    continue;
                }

                var delta = anchor - m.Position;
                float step = FixedStep * 8f * z.PlaybackRate;
                m.Position = ArenaMoveFor(p, m.Position, m.Position + (delta.sqrMagnitude > step * step ? delta.normalized * step : delta));
            }
        }

        void TrackNenEvolutionObjects()
        {
            foreach (var z in Zones)
            {
                if (!z.FromPlayer || z.Skill < SkillBook.LegacySkillCount)
                {
                    continue;
                }

                var d = SkillBook.Get((SkillId)z.Skill);

                if (d.OwnerJob != CharacterJob.FemaleNenMaster)
                {
                    continue;
                }

                int id = d.SourceListIndex;

                if (id != 16 && id != 24 && id != 100 && id != 110)
                {
                    continue;
                }

                var p = Players.Find(owner => owner.Id == z.OwnerId && owner.RoomId == z.RoomId);

                if (p == null)
                {
                    continue;
                }

                int vp = RaidVpEffects.Choice(p, d.Id);

                if (id == 24 && vp == 2 && z.HitIndex == 0 && z.Age < 0f && z.Age + FixedStep * z.PlaybackRate >= 0f &&
                    p.NenFlowerReadyTick > TickIndex)
                {
                    p.NenFlowerReadyTick = TickIndex + (p.NenFlowerReadyTick - TickIndex + 1) / 2;
                }

                if (id == 24 && vp == 2 && z.Age >= -FixedStep * z.PlaybackRate && NenHighestTarget(p, out var target, 800f, true))
                {
                    z.Center = target;
                }

                if (z.Age < 0 && z.HitIndex == (id == 110 ? 5 : 0) && ((id == 16 && vp == 2) || ((id == 100 || id == 110) && vp == 1)))
                {
                    GatherNenEvolution(p, z, id == 100 ? p.Position : z.Center);
                }
            }
        }
    }
}
