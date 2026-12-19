#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v137 (user 2026-11-12: "버서커 스킬도 전부 다 원작 리소스 원작 연출"; "원작 판정 박스를 캐릭터 표시 배율 1.15배에 맞출지 -- OK"):
    //   * length (Duration) = the chain of the skill's original body ANIs; Lock = the start of its final frame (the recovery hold);
    //   * hits = the [ATTACK BOX] runs of those ANIs (box union, x / y source px x 1.15 / 56 / 32 px per world unit), a run longer than
    //     0.3 s hitting again at its later attack frames >= 0.1 s apart (the engine's multi-hit reset is not in the data: assumption);
    //   * v138: the passive objects the engine spawns (passiveobject/character/swordman/*.obj) hit with their own [ATTACK BOX] frames,
    //     from the moment / point the importer places them (a body marker; README "소환 오브젝트") -- they are ordinary runs here;
    //   * Extra >= 0 (v137 rule, no longer generated): the main blow lands at a data-marked moment with the largest old hit's area;
    //   * v138 Berserker: one hit per [damage info] attack x [multi hit] count with its [base attack] share (Run.Weight); other skills split
    //     evenly; the cast's total damage is unchanged (the original damage formula is a later step);
    //   * push / lift / reaction: the object's .atk, else the old hit of the same attack (Run.Src) / index.
    public static class RaidRagingFury
    {
        // The PC cast enters its shooting phase at 150 ms. The spawned 10-09 objects then run independently.
        public const float Shoot = .15f, Launch = Shoot + .10f, Eruption = Shoot + 1.00f, Core = Shoot + 1.12f;
        // The existing PC pillar atlas first shows ink at frame 18 (30 fps).
        public const float PillarAtlasStart = Eruption - 18f / 30f;

        public static float WorldTime(float castTime, float rate) =>
         Math.Min(castTime, Shoot) / rate + Math.Max(0f, castTime - Shoot);

        public static float EffectAge(float elapsed, float rate) =>
         Math.Min(elapsed * rate, Shoot) + Math.Max(0f, elapsed - Shoot / rate);

        //  Research/berserker-speed-scale-20261210/AUDIT.md. Edges rounded to whole px like the importer's placed().
        public const float ObjectScale = 1.2f;

        static float Px(float sourcePx) => (float)Math.Round(sourcePx * ObjectScale);

        public static RaidPcSkills.Entry Timeline()
        {
            var runs = new List<RaidPcSkills.Run> {
    new RaidPcSkills.Run(Launch, .25f, Px(-129), Px(127), Px(-26), Px(24), 0, 400, HitReaction.Down, .2078f, 0)
   };

            // BloodBlast.skl: four surrounding hits, eight at the centre. Keep Dawn's outer field span.
            // BlastBlood1 has four consecutive 100 ms attack frames. BlastBloodSub's overlapping central
            // boxes start 120 ms later and stay active for 240 ms. The native reset cadence is unknown;
            // four central pulses 70 ms apart approximate the two-frame steps in the 29.97 fps preview.
            for (int i = 0; i < 4; i++)
            {
                runs.Add(new RaidPcSkills.Run(Eruption + .10f * i, .10f, Px(-245), Px(245), Px(-51), Px(47), 0, 0, HitReaction.Down, .7922f / 8f, 1));
                runs.Add(new RaidPcSkills.Run(Core + .07f * i, .03f, Px(-110), Px(110), Px(-50), Px(50), 0, 0, HitReaction.Down, .7922f / 8f, 1));
            }

            runs.Sort((a, b) => a.Time.CompareTo(b.Time));
            return new RaidPcSkills.Entry("ragingfury", .75f, .45f, -1f, runs.ToArray());
        }
    }

    // 2026-12-10 "원본대로" (Research/berserker-speed-scale-20261210/AUDIT.md): a skill's own forward move as the original sets it --
    //  The character slows by the acceleration until it stops (distance v^2 / 2a in v / a seconds).
    //   * At / Until: the stage's start / forced stop on the cast's source clock (a body ANI's start, a later state's stop-move).
    public sealed class RaidLungeStage
    {
        public const int Always = 0, KeyHeld = 1, Chained = 2;
        // 2026-12-11 round 4 (AUDIT.md section D) key gates with a second (speed, acceleration) pair, as the original picks them:
        //   ByKey       forward key -> the main pair, no sideways key -> the Alt pair, back key -> no move (Moonlight Slash, Thrust)
        //   ForwardElse forward key -> the main pair, anything else -> the Alt pair (Upper Slash, Fatal Blood)
        //   BackElse    back key -> the Alt pair, anything else -> the main pair (Blood Riven's jump)
        //   NotBack     back key -> no move, anything else -> the main pair (Blood Sword)
        //  Latched: the key is the one a Latch stage read (PlayerState.LungeKey; the cast's own key before any), not the one held when
        //  the stage starts.
        //  Latch (no move): the stage only reads the key at At (a body ANI's key-check event).
        public const int ByKey = 3, ForwardElse = 4, BackElse = 5, NotBack = 6, Latch = 7;
        public readonly float At, SpeedPx, DecelPx, Until;
        public readonly bool RateScaled;
        public readonly int Gate;
        public float AltSpeedPx, AltDecelPx;
        public bool Latched;

        public RaidLungeStage(float at, float speedPx, float decelPx, bool rateScaled, int gate, float until = -1f)
        {
            At = at;
            SpeedPx = speedPx;
            DecelPx = decelPx;
            RateScaled = rateScaled;
            Gate = gate;
            Until = until;
        }

        // key: 1 forward, 0 none, -1 back (relative to the facing). False = the stage does not move with this key.
        public bool Pick(int key, out float speedPx, out float decelPx)
        {
            speedPx = SpeedPx;
            decelPx = DecelPx;
            bool alt = Gate == ByKey && key == 0 || Gate == ForwardElse && key <= 0 || Gate == BackElse && key < 0;

            if (alt)
            {
                speedPx = AltSpeedPx;
                decelPx = AltDecelPx;
            }

            return !(Gate == KeyHeld && key <= 0 || Gate == ByKey && key < 0 || Gate == NotBack && key < 0);
        }

        // seconds of real time the stage moves at action rate `rate` (its own stop or the forced one, whichever is first)
        public float Seconds(float rate) => Seconds(rate, SpeedPx, DecelPx);

        public float Seconds(float rate, float speedPx, float decelPx)
        {
            float k = RateScaled ? rate : 1f;
            float own = decelPx > 0f ? speedPx / decelPx / k : float.PositiveInfinity;
            float cut = Until > At ? (Until - At) / Math.Max(.01f, rate) : float.PositiveInfinity;
            return Math.Min(own, cut);
        }

        // source px travelled `seconds` of real time after the stage's start
        public float TravelPx(float seconds, float rate)
        {
            float k = RateScaled ? rate : 1f, t = Math.Max(0f, Math.Min(seconds, Seconds(rate)));
            return SpeedPx * k * t - .5f * DecelPx * k * k * t * t;
        }
    }

    public static class RaidFatalBloodMoves
    {
        static RaidLungeStage Move(float at, float until) =>
            new RaidLungeStage(at, 400f, 100f, false, RaidLungeStage.ForwardElse, until) { AltSpeedPx = 150f, AltDecelPx = 50f, Latched = true };

        static RaidLungeStage Check(float at) => new RaidLungeStage(at, 0f, 0f, false, RaidLungeStage.Latch);

        // fatalblood1hit_body (keyDownCheck 399 ms), fatalblood2hit_body from .551 s, fatalblood3hit_body from .952 s
        public static readonly RaidLungeStage[] Base = { Check(.399f), Move(.589f, .665f), Move(.952f, 1.266f) };

        // VP1 bodies: fatalblood1hitvp_body (keyDownCheck + move 399 ms, no stop), fatalblood2hit_body from .551 s (move 38, stop 114 ms),
        //  fatalblood3hitvp_body from .952 s (keyDownCheck 0, move 38, stop 114 ms), fatalblood2hit_body from 1.236 s.
        public static readonly RaidLungeStage[] Vp1 =
        {
            Check(.399f), Move(.399f, .589f), Move(.589f, .665f), Check(.952f), Move(.990f, 1.066f), Move(1.274f, 1.350f)
        };

        // VP2 bodies (fatalbloodvpbodystart / hit) carry no 'move' event: null
        public static RaidLungeStage[] For(int vp) => vp == 1 ? Vp1 : vp == 2 ? null : Base;
    }

    public static class RaidPcLunge
    {
        public const float KeyThreshold = .1f;

        // the sideways key relative to the facing: 1 forward, 0 none, -1 back
        public static int Key(PlayerState p, float moveX)
        {
            float f = moveX * p.Facing;
            return f > KeyThreshold ? 1 : f < -KeyThreshold ? -1 : 0;
        }

        public static bool Start(PlayerState p, RaidLungeStage s, float moveX)
        {
            if (!s.Pick(s.Latched ? p.LungeKey : Key(p, moveX), out float speedPx, out float decelPx))
            {
                return false;
            }

            float unit = RaidPcSkills.HitScale / RaidPcSkills.PxX, k = s.RateScaled ? p.ActionRate : 1f; // source px -> world units
            p.LungeDelay = 0f;
            p.LungeSpeed = speedPx * unit * k * p.Facing;
            p.LungeDecel = decelPx * unit * k * k * p.Facing;
            p.LungeTime = s.Seconds(p.ActionRate, speedPx, decelPx);

            if (speedPx <= 0f)
            {
                p.LungeSpeed = p.LungeDecel = p.LungeTime = 0f; // a (0, 0) pair of the original = stop
            }

            return true;
        }

        // the stages that begin with the cast (At <= 0)
        public static void Begin(PlayerState p, SkillDef def, float moveX)
        {
            if (def?.Lunges == null)
            {
                return;
            }

            p.LungeKey = Key(p, moveX);

            foreach (var s in def.Lunges)
            {
                if (s.At <= 0f && s.Gate != RaidLungeStage.Latch)
                {
                    Start(p, s, moveX);
                }
            }
        }

        // later stages: the tick whose source clock reaches At (`step` = source seconds this tick advanced)
        public static void Tick(PlayerState p, SkillDef def, float moveX, float step)
        {
            if (def?.Lunges == null || p.ActionDuration <= 0f)
            {
                return;
            }

            foreach (var s in def.Lunges)
            {
                if (s.Gate == RaidLungeStage.Latch)
                {
                    if (p.ActionElapsed >= s.At && p.ActionElapsed - step < s.At)
                    {
                        p.LungeKey = Key(p, moveX); // the body ANI's key-check event (Fatal Blood 'keyDownCheck')
                    }
                }
                else if (s.Gate == RaidLungeStage.Chained)
                {
                    // takes over when the stage before it (a constant-speed one that did start) has used its whole time: the distance of
                    //  both stages is kept whatever the tick the clock crosses At on
                    if (p.LungeTime <= 0f && p.LungeDecel == 0f && p.LungeSpeed * p.Facing > 0f && p.ActionElapsed >= s.At - step)
                    {
                        Start(p, s, moveX);
                    }
                }
                else if (s.At > 0f && p.ActionElapsed >= s.At && p.ActionElapsed - step < s.At)
                {
                    Start(p, s, moveX);
                }
            }
        }

        // a following zone whose hit is HitSpec.FollowToStart (found by the zone's skill and hit ordinal in the caster's definition)
        public static bool StaysFromStart(System.Collections.Generic.List<PlayerState> players, AttackZone zone)
        {
            if (zone.Skill < 0 || !SkillBook.Valid((SkillId)zone.Skill))
            {
                return false;
            }

            foreach (var p in players)
            {
                if (p.Id != zone.OwnerId)
                {
                    continue;
                }

                var def = SkillBook.For(p, (SkillId)zone.Skill);
                int i = zone.HitIndex - (def?.HitIndexBase ?? 0);
                return def?.Lunges != null && i >= 0 && i < def.Hits.Length && def.Hits[i].FollowToStart;
            }

            return false;
        }

        // 2026-12-10 one tick of a staged move, exact for a constant acceleration: the part of the tick the move still lasts, at the
        //  mean speed of that part (sum over the move = v^2 / 2a, not the per-tick v x dt sum that overshoots by v x dt / 2)
        public static float StepDistance(PlayerState p, float fixedStep)
        {
            float dt = Math.Min(fixedStep, p.LungeTime);

            if (p.LungeDecel != 0f)
            {
                dt = Math.Min(dt, p.LungeSpeed / p.LungeDecel);
            }

            return dt <= 0f ? 0f : p.LungeSpeed * dt - .5f * p.LungeDecel * dt * dt;
        }
    }

    public static partial class RaidPcSkills
    {
        public const float HitScale = 1.15f, PxX = 56f, PxY = 32f;
        // v141 Blood Sword's thrust: bloodswordexplosion.ani [ATTACK BOX] frames 0-6, x 82..220 px, depth -21..24 px (their union)
        public static readonly Vector2 BloodSwordThrustOffset = new Vector2(151f * HitScale / PxX, 0f),
            BloodSwordThrustHalf = new Vector2(
            69f * HitScale / PxX,
            22.5f * HitScale / PxY);
        //  'Start Attraction' event (220 ms): range = BloodyRave.skl [static data] 8 = 450 px (x [static data] 6 = 100 %), targets are drawn to
        //  a point [static data] 2 = 100 px in front of the caster at [static data] 0 = 600 px/s sideways and [static data] 1 = 500 px/s in
        //  depth (both x the cast's speed rate). Assumptions: it ends with 'Create Slash' (1120 ms; the stop is not in the body ANI), the
        //  range is a radius around the caster, and elites (super armor here) stay put like the boss.
        public const float RaveAttractStart = .22f,
            RaveAttractEnd = 1.12f,
            RaveAttractRange = 450f,
            RaveAttractKeep = 100f,
            RaveAttractSpeedX = 600f,
            RaveAttractSpeedY = 500f;
        // 2026-12-10 round 2 Gathering Rave (VP1, entry "bloodyrave_vp1"; Research/berserker-vp-visuals-20261210/SPEC.md section 7):
        //  bloodyravevpstartbody_body.ani (13 frames, 935 ms) [OFFSET] 'Start Attraction' 0 ms, 'Stop Attraction' 485 ms,
        //  switches to the finish body (sub 1 -> 2) whose frame 0 carries 'Create Slash' (935 ms).
        public const float RaveVp1AttractStart = 0f,
            RaveVp1AttractEnd = .485f,
            RaveVp1PreInput = .495f,
            RaveVp1Slash = .935f;

        public static float RaveAttractFrom(int vp) => vp == 1 ? RaveVp1AttractStart : RaveAttractStart;

        public static float RaveAttractUntil(int vp) => vp == 1 ? RaveVp1AttractEnd : RaveAttractEnd;

        public sealed class Run
        {
            public readonly float Time, Length, X0, X1, Y0, Y1, Push, Lift, Weight;
            public readonly int Reaction, Src;
            // 2026-12-10 >= 0: the hit belongs to a passive object whose ANI plays at 100 % whatever the caster's speed (HitSpec.Detach):
            //  the source time the object was created at. -1 = on the cast's clock.
            public readonly float Spawn;

            // push / lift / reaction: the spawned object's .atk ([push aside], [lift up], [damage reaction]); -1 = a body run (keeps the old hit's)
            // weight: this hit's share of the cast ([damage info] share / multi-hit count; -1 = equal split); src: its attack's index (old hit to copy)
            public Run(
                float time,
                float length,
                float x0,
                float x1,
                float y0,
                float y1,
                float push = -1,
                float lift = -1,
                int reaction = -1,
                float weight = -1,
                int src = -1,
                float spawn = -1)
            {
                Spawn = spawn;
                Time = time;
                Length = length;
                X0 = x0;
                X1 = x1;
                Y0 = y0;
                Y1 = y1;
                Push = push;
                Lift = lift;
                Reaction = reaction;
                Weight = weight;
                Src = src;
            }
        }

        public sealed class Entry
        {
            public readonly string Key;
            public readonly float Length, Lock, Extra;
            public readonly Run[] Runs;

            public Entry(string key, float length, float lockTime, float extra, Run[] runs)
            {
                Key = key;
                Length = length;
                Lock = lockTime;
                Extra = extra;
                Runs = runs;
            }
        }

        public static Entry Find(string key)
        {
            foreach (var e in Generated)
            {
                if (e.Key == key)
                {
                    return e;
                }
            }

            return null;
        }

        public static bool Has(string key) => Find(key) != null;

        static HitSpec Copy(HitSpec h) => new HitSpec
        {
            Delay = h.Delay,
            Telegraph = h.Telegraph,
            Active = h.Active,
            Recovery = h.Recovery,
            Damage = h.Damage,
            Radius = h.Radius,
            Shape = h.Shape,
            Offset = h.Offset,
            Half = h.Half,
            Velocity = h.Velocity,
            Follow = h.Follow,
            Repeat = h.Repeat,
            Interval = h.Interval,
            Push = h.Push,
            Lift = h.Lift,
            Reaction = h.Reaction,
            Detach = h.Detach,
            FollowToStart = h.FollowToStart
        };
        // v142 (user 2026-11-12: "VP 패턴 먼저"): a VP whose pattern differs has its own entry "<skill key>_vp<n>" (the skill's VP body ANIs /
        //  objects, shares from the .skl [damage group] vp<n>); the cast then uses this copy of the definition -- same total damage as the base
        static readonly Dictionary<string, SkillDef> variants = new Dictionary<string, SkillDef>();

        public static float BerserkerSpawnTime(SkillId skill, int vp, float sourceTime)
        {
            if (vp == 1 && skill == SkillId.OutrageBreak && sourceTime >= 1.719f)
            {
                return sourceTime - .728f;
            }

            if (vp == 1 && skill == SkillId.BloodSword && Math.Abs(sourceTime - .658f) < .001f)
            {
                return .376f;
            }

            return sourceTime;
        }

        // 2026-12-10 (Research/berserker-vp-visuals-20261210/SPEC.md): VP looks whose combat stays the base skill's. The client plays the
        //  original VP bodies / effects of the manifest key "<key>_vp<n>" (Tools/ImportBerserkerPcSkills.py PRESENTATION_ONLY), while the
        //  SkillDef keeps its key -- the 3D attack boxes (RaidPlayerAttackBoxes.Bind), the hurt-box clips (RaidDamageBoxes) and the timing
        //  edits are looked up by SkillDef.Key, so a new key there would change combat.
        //   * Bloody Rave VP1 (sub 1-2, VPStartBody -> VPFinishBody): round 2 = a real variant entry "bloodyrave_vp1" (Variant), so the
        //     definition already carries that key; a base definition passed here still maps to it;
        //   * Brutal Crusher VP1: the AttackBack / AttackBottom pair and the two extra objects' talisman B pairs (141b0cb60, 141b12920).
        public static string PresentationKey(SkillDef def, int vp)
        {
            if (def == null || string.IsNullOrEmpty(def.Key) || vp <= 0 || def.Key.EndsWith("_vp" + vp, StringComparison.Ordinal))
            {
                return def?.Key;
            }

            if (def.Id == SkillId.BloodyRave && (vp == 1 || vp == 2) || def.Id == SkillId.BrutalCrusher && vp == 1)
            {
                return def.Key + "_vp" + vp;
            }

            return def.Key;
        }

        // BrutalCrusher.skl static 5 / 14 (VP1 +1), 8 = 2 extra objects, 9 = 100 ms timer, 10 = 350 px, 11 = 50 px; [multi hit] VP1 9 x 70 ms.
        //  after the main object's first frame, 350 x .5 x n px further ahead, y + 25 / - 25 px (depth, + = toward the camera).
        //  미확인 (SPEC section 5): how the 9 hits split over the 3 objects (3 each here, 70 ms apart from each object's start), whether the
        //  attack box takes the effects' 0.9 (the box keeps the earlier .9), and the group's shared hit list (141b11d70: a target already hit
        //  by the group is refused) -- its reset rule is not read, so the zones here hit independently.
        //  scale the ANI's ATTACK BOXes (141e774b0 -> 1473c0d70). Still 미확인: per-object hit count / the list reset, and that the
        //  141b120d0; at 9 the target is put in the object's hit record 141b12670), not 3 per object -- a target inside the main
        //  explosion only takes all 9 in the original but 3 here. Not changed yet: the 70 ms record reset (its clock per object) is
        //  unread, and the fix needs a per-target group counter (new snapshot state).
        public const float BrutalVpPeriod = .07f, BrutalVpScale = .9f, BrutalVpObjectDelay = .10f;

        public static float BrutalVpOffset(int group) => group * 175f;

        public static float BrutalVpDepth(int group) => group == 1 ? 25f : group == 2 ? -25f : 0f;

        static SkillDef BrutalBursts(SkillDef baseSkill)
        {
            var result = baseSkill.Copy();
            var first = baseSkill.Hits[0];
            float total = 0f;

            foreach (var h in baseSkill.Hits)
            {
                total += h.Damage * Math.Max(1, h.Repeat);
            }

            result.Hits = new HitSpec[9];

            for (int i = 0; i < result.Hits.Length; i++)
            {
                int group = i / 3;
                var h = first.Copy();
                h.Delay = first.Delay + group * BrutalVpObjectDelay + i % 3 * BrutalVpPeriod;
                h.Half = h.Half * BrutalVpScale;
                h.Offset.x += BrutalVpOffset(group) * HitScale / PxX;
                h.Offset.y -= BrutalVpDepth(group) * HitScale / PxY; // world y grows away from the camera
                h.Damage = total / result.Hits.Length;
                result.Hits[i] = h;
            }

            Array.Sort(result.Hits, (a, b) => a.Delay.CompareTo(b.Delay));
            return result;
        }

        public static SkillDef Variant(SkillDef def, int vp)
        {
            if (def == null || vp <= 0 || string.IsNullOrEmpty(def.Key))
            {
                return def;
            }

            string key = def.Key + "_vp" + vp;
            lock (variants)
            {
                SkillDef v;

                if (variants.TryGetValue(key, out v))
                {
                    return v ?? def;
                }

                if (def.Id == SkillId.OutrageBreak && vp == 1)
                {
                    var quake = def.Copy();
                    quake.Hits = Array.ConvertAll(def.Hits, h => h.Copy());

                    foreach (var hit in quake.Hits)
                    {
                        if (hit.Source == 2)
                        {
                            hit.Delay -= .728f;
                        }
                    }

                    return variants[key] = quake;
                }

                if (def.Id == SkillId.BrutalCrusher && vp == 1)
                {
                    return variants[key] = BrutalBursts(def);
                }

                var e = Find(key);

                if (e == null)
                {
                    variants[key] = null;
                    return def;
                }

                v = def.Copy();
                v.Key = key;

                if (def.Id == SkillId.FatalBlood)
                {
                    v.Lunges = RaidFatalBloodMoves.For(vp); // 2026-12-11 the variant's own bodies carry their own move events
                }

                Build(v, e);
                variants[key] = v;
                return v;
            }
        }

        internal static void Apply(SkillDef[] all)
        {
            foreach (var e in Generated)
            {
                SkillDef def = null;

                foreach (var d in all)
                {
                    if (d != null && d.Key == e.Key)
                    {
                        def = d;
                        break;
                    }
                }

                if (def == null)
                {
                    continue;
                }

                Build(def, e);
            }
        }

        static void Build(SkillDef def, Entry e)
        {
            {
                def.Duration = e.Length;
                def.Lock = e.Lock; // Lock: the start of the final body frame (the recovery hold) -- the rest is visual recovery
                // 2026-12-08: not the 1st awakening -- hellbenter.skl / overkillfinale.skl have no "무적" (user: "익스트림 오버킬 무적 원본대로")
                if (def.Tier > 0 && def.Id != SkillId.ExtremeOverkill)
                {
                    def.Invulnerable = Math.Max(
                        def.Invulnerable,
                        e.Lock); // v138 awakenings stay protected through their committed motion (assumption)
                }

                if (def.Hits == null || def.Hits.Length == 0 || (e.Runs.Length == 0 && e.Extra < 0))
                {
                    return;
                }

                float total = 0;
                HitSpec main = def.Hits[0];

                foreach (var h in def.Hits)
                {
                    float v = h.Damage * Math.Max(1, h.Repeat);
                    total += v;

                    if (v > main.Damage * Math.Max(1, main.Repeat))
                    {
                        main = h;
                    }
                }

                float extraShare = e.Extra >= 0 ? (e.Runs.Length == 0 ? total : main.Damage * Math.Max(1, main.Repeat)) : 0f;
                float per = e.Runs.Length > 0 ? (total - extraShare) / e.Runs.Length : 0f;
                // 2026-11-20 "스킬 값을 원작 %로 재구성": a run's damage = its attack's original cast total (RaidSkillRates, Run.Src = the attack
                //  index) over the runs of that attack; an entry without attack indices (Thrust) splits the cast total evenly. Triple Slash boxes
                //  carry attack1 / 8 (RaidSkillRates.TripleSlashBox). Entries without original rates keep the old rule (none in the game today).
                var rates = RaidSkillRates.AttackTotals(e.Key.StartsWith("tripleslash") ? null : e.Key);
                int[] perSrc = new int[16];

                foreach (var r0 in e.Runs)
                {
                    if (r0.Src >= 0 && r0.Src < perSrc.Length)
                    {
                        perSrc[r0.Src]++;
                    }
                }

                float rateTotal = 0f;

                if (rates != null)
                {
                    foreach (var v in rates)
                    {
                        rateTotal += v;
                    }
                }

                var hits = new List<HitSpec>();

                for (int i = 0; i < e.Runs.Length; i++)
                {
                    var r = e.Runs[i];
                    var src = def.Hits[Math.Min(r.Src >= 0 ? r.Src : i, def.Hits.Length - 1)];
                    float damage = r.Weight >= 0 ? total * r.Weight : per;

                    if (e.Key.StartsWith("tripleslash"))
                    {
                        damage = RaidSkillRates.TripleSlashBox;
                    }
                    else if (rates != null)
                    {
                        damage = r.Src >= 0 && r.Src < rates.Length && perSrc[r.Src] > 0
                            ? rates[r.Src] / perSrc[r.Src]
                            : rateTotal / e.Runs.Length;
                    }

                    hits.Add(new HitSpec
                    {
                        Delay = r.Time,
                        Active = Math.Max(1f / 60f, r.Length),
                        Recovery = .02f,
                        Shape = ZoneShape.Box,
                        Offset = new Vector2((r.X0 + r.X1) * .5f * HitScale / PxX, 0f),
                        Half = new Vector2((r.X1 - r.X0) * .5f * HitScale / PxX, (r.Y1 - r.Y0) * .5f * HitScale / PxY),
                        Follow = r.Reaction < 0 && (def.Advance > 0f || def.Lunges != null),
                        Source = r.Src, // v138 a body box of a moving skill travels with the caster
                        Detach = r.Spawn,
                        FollowToStart = r.Reaction >= 0 && def.Lunges != null,
                        Damage = damage,
                        Push = r.Reaction >= 0 ? r.Push : src.Push,
                        Lift = r.Reaction >= 0 ? r.Lift : src.Lift,
                        Reaction = r.Reaction >= 0 ? r.Reaction : src.Reaction
                    });
                }

                if (e.Extra >= 0)
                {
                    var x = Copy(main);
                    x.Delay = e.Extra;
                    x.Telegraph = 0;
                    x.Repeat = 1;
                    x.Interval = 0;
                    x.Damage = extraShare;
                    hits.Add(x);
                }

                def.Hits = hits.ToArray();
            }
        }
    }
}
