#nullable disable
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace DnfRaidDemo
{
    public enum SkillKind
    {
        Basic, Dodge, Active, Buff, Awakening
    }

    // One damage window. Delay counts from the cast; Offset/Velocity x follow the caster's facing.
    public sealed class HitSpec
    {
        public float Delay, Telegraph, Active = .12f, Recovery = .12f, Damage, Radius;
        public ZoneShape Shape = ZoneShape.Box;
        public Vector2 Offset, Half, Velocity;
        public bool Follow;
        public int Repeat = 1;

        public HitSpec Copy() => (HitSpec)MemberwiseClone();
        public int Source = -1; // v138 the .skl [damage info] attack this hit stands for (RaidPcSkills Run.Src)
        public int SourceContactGroup;
        public float Interval;
        // 2026-12-01 round 3: with SkillDef.CastClockEnd, this hit keeps the plain casting-phase clock (an object created at the
        //  release whose own timeline does not wait for the caster's cast-speed-corrected timer, e.g. the Arctic Fist field appear).
        public bool CastClockRelease;
        // v101 hit reaction of the source attack info (.atk): [push aside], [lift up] and [damage reaction]
        //  (HitReaction.Damage = flinch, Down = launched / knocked down, None = no reaction). Set by SkillBook.Reactions.
        public float Push, Lift;
        public int Reaction;
        // 2026-12-10 >= 0: the hit of a passive object whose ANI the original plays at 100 % whatever the caster's speed (no rate copy in
        //  its creation callback; Research/berserker-speed-scale-20261210/AUDIT.md "공통 원인 C") -- the source time the object is
        //  created at. The cast clock runs to that moment, real time after it (RaidPcSkills Run.Spawn). -1 = on the cast's clock.
        public float Detach = -1f;
        // 2026-12-10 an object's hit of a skill whose caster moves by its own stages (SkillDef.Lunges): the object is created where the
        //  caster stands at that moment -- the zone follows the caster until its start, then stays.
        public bool FollowToStart;
    }

    public static class HitReaction
    {
        public const int Damage = 0, Down = 1, None = 2;
    }

    // One visual cue. Presentation only: it never feeds combat.
    public sealed class FxCue
    {
        public string Effect;
        public float Delay, Scale = 1f, Alpha = 1f, Loop;
        // Optional one-shot playback length. Zero uses the atlas' authored playback rate.
        public float Duration;
        public Vector2 Offset;
        // Retain the world position sampled at cue activation, including after the body recovers.
        public bool Behind, Grounded;
    }

    public sealed class SkillDef
    {
        public SkillDef Copy() => (SkillDef)MemberwiseClone(); // v142 VP pattern variants (RaidPcSkills.Variant)
        // 2026-12-10 the cast zones' first HitIndex (Muse VP2 camera flash 120.., MuseRules.VpHitReaction); 0 = the def's own ordinals
        public int HitIndexBase;
        public SkillId Id;
        // Source-imported skills have a persistent catalog ID and a separate, job-local Controls bit.
        public CharacterJob? OwnerJob;
        public int InputIndex = -1, ReservedInputIndex = -1;
        public int SourceListIndex = -1;
        public int SourceCombatLevel; // explicit source-backed skill rank when only the base damage is known
        public string SourcePath;
        public string ReleaseClip, FinishClip;
        public string[] BodySequence;
        public float[] BodyStarts;
        public float FinishAt;
        public float ReleaseAt, ChargeFullAt, FullChargeScale = 1f, FullChargeLifetimeScale = 1f;
        // 2026-12-01 round 3 (RaidCastSpeed.cs): > ReleaseAt = the cast-speed clock also covers [ReleaseAt, CastClockEnd) -- a source
        public float CastClockEnd;
        // 2026-12-01 round 3: the hold charge also scales the hit object's distance from the caster (the object is created at
        //  static distance x the same lerp as its size, e.g. Elemental Quake 350 x lerp(900, 1080) / 1000 px).
        public bool ChargeScalesOffset;
        // JumpPowerBonus: the tooltip's 20 % (.2) marks a 도약 buff; the engine effect is a flat +200 jump power (RaidLeap.JumpPowerPoints)
        public float JumpPowerBonus,ShowtimeCooldownReduction, ShowtimeCastSpeed, ShowtimeChargeReduction, SourceCastSeconds;
        public bool ShowtimeEligible;
        public float PoseSeconds = -1f;
        public short[] BackstepArc;
        // 2026-12-01 source caster lift during the action (RaidSimulation.CasterLift.cs): {ms, z source px, ...} on the action clock,
        //  linear between points, held after the last; CasterLiftFalls = the action's end drops the caster from that height through
        //  the ordinary jump fall; CasterLiftObjectZ = source px above the caster at which the skill's hit object is created
        public short[] CasterLift;
        public bool CasterLiftFalls;
        public float CasterLiftObjectZ;
        public int SourceElementMask;
        public bool SourcePhysicalAttack;
        public float DarkSearchAt, DarkSearchLeft, DarkSearchRight, DarkSearchDepth, DarkSearchHeightPx;
        public int AssimilateMode;
        public bool LearnedThunderStrike, AirLantern;
        public int ContactLimit;
        public float ContactInterval;
        public string Key, Name, Group, Clip, Icon, Slot, Description, ZoneFx;
        public SkillKind Kind;
        public int Tier;
        public float Cooldown, Lock, Duration, Mp, Invulnerable, BuffSeconds;
        // Forward lunge (world units/s) for AdvanceUntil seconds, starting AdvanceDelay after the cast.
        public float Advance, AdvanceUntil, AdvanceDelay;
        // 2026-12-10 the original's own move stages (speed / acceleration pairs of the .skl [static data]; RaidPcSkills.cs RaidLungeStage)
        public RaidLungeStage[] Lunges;
        // Transformation art drawn instead of the avatar between BodyFrom and BodyUntil.
        public string BodyFx;
        public float BodyFrom, BodyUntil;
        public HitSpec[] Hits = new HitSpec[0];
        public FxCue[] Fx = new FxCue[0];
    }

    // Berserker kit for this demo. Skill names, groups (전직/헬벤터/블러드 이블/진 버서커) and roles follow
    // the 나무위키 버서커 skill article; effect packs follow the local client's file names
    // (e.g. extreamblood = 혈귀극도 : 파멸). Numbers, timings, hit shapes and body-frame sequences are
    // demo design. Muse's later PC SKL/ANI source bindings are documented in MuseSkillBook. The 2026-10-18 reference
    // pass separates observed windup/strike/aftermath phases while preserving each cast's total damage.
    public static partial class SkillBook
    {
        // Mature mobile cross is 77px wide; retain requested presentation size
        // and use the same 56 screen-pixels/world-unit conversion for its hit width.
        public const float GoreCrossVisualScale = 1.45f * 1.5f * 1.55f;
        public const float GoreCrossHalfWidth = 77f * GoreCrossVisualScale / 112f;
        // User tuning: widen only Extreme Overkill's horizontal effect and footprint.
        public const float OverkillHorizontalScale = 1.5f;
        public const float OverkillImpactForward = 300f / 56f;
        public const float BloodBoomRangeScale = 1.75f;
        public const int LegacySkillCount = 60;
        static readonly System.Collections.Generic.Dictionary<CharacterJob, SkillDef[]> JobBasic = new System.Collections.Generic.Dictionary<CharacterJob, SkillDef[]>();
        public static readonly SkillDef[] All = Build();
        internal static readonly SkillDef DarkTracer = System.Array.Find(All, s => s.Key == "darktemplar_66");
        public static readonly int InputBitCount = CountInputBits();

        static int CountInputBits()
        {
            int width = LegacySkillCount;

            foreach (var def in All)
            {
                if (def != null && def.InputIndex >= width)
                {
                    width = def.InputIndex + 1;
                }
            }

            return width;
        }

        public static long InputBit(SkillId skill)
        {
            int id = (int)skill;

            if (id < 0 || id >= All.Length)
            {
                return 0;
            }

            int bit = id < LegacySkillCount ? id : All[id].InputIndex;
            return bit >= 0 && bit < ProjectDawn.Combat.RaidInputValues.MaxSkillCount ? 1L << bit : 0;
        }

        static partial void AddJobSkills(System.Collections.Generic.List<SkillDef> skills);

        static partial void ApplyExtraTestJobSkills(System.Collections.Generic.List<SkillDef> skills);

        static partial void ApplyRestoredDarkTemplarSkills(System.Collections.Generic.List<SkillDef> skills);

        static partial void ApplyRestoredElementalistSkills(System.Collections.Generic.List<SkillDef> skills);

        static partial void ApplyLateJobSkills(System.Collections.Generic.List<SkillDef> skills);

        static partial void ApplyRestoredNenMasterSkills(System.Collections.Generic.List<SkillDef> skills);

        // Source-clipped two-phase actions keep the charge/release body on the same action clock.
        public static string BodyClip(SkillDef def, float elapsed, out float localSeconds, float actionDuration = 0f)
        {
            localSeconds = Mathf.Max(0f, elapsed);

            if (def == null)
            {
                return null;
            }

            if (def.BodySequence != null && def.BodyStarts != null && def.BodySequence.Length == def.BodyStarts.Length)
            {
                for (int phase = def.BodyStarts.Length - 1; phase >= 0; phase--)
                {
                    float begins = def.BodyStarts[phase];

                    if (actionDuration > 0 && phase == 2 && def.OwnerJob == CharacterJob.FemaleDarkTemplar && def.SourceListIndex == 105)
                    {
                        begins += actionDuration - def.Duration;
                    }

                    if (phase > 0 && begins >= def.ReleaseAt && def.ChargeFullAt > 0f)
                    {
                        begins += Mathf.Max(0f, actionDuration - def.Duration);
                    }

                    if (localSeconds < begins)
                    {
                        continue;
                    }

                    localSeconds -= begins;

                    // 2026-12-10 다크 크루얼 VP2 fail branch (RaidSimulation.DarkCruelVp2Branch cut the action at 480 + 420 ms)
                    if (phase == 1 && actionDuration > 0f && actionDuration < def.Duration - .001f
                        && def.OwnerJob == CharacterJob.FemaleDarkTemplar && def.SourceListIndex == 71
                        && def.BodySequence[0] == RaidSimulation.DarkCruelVp2First)
                    {
                        return RaidSimulation.DarkCruelVp2Fail;
                    }

                    return def.BodySequence[phase];
                }
            }

            if (def.PoseSeconds >= 0f)
            {
                localSeconds = def.PoseSeconds;
                return def.Clip;
            }

            if (!string.IsNullOrEmpty(def.FinishClip) && localSeconds >= def.FinishAt)
            {
                localSeconds -= def.FinishAt;
                return def.FinishClip;
            }

            float releaseAt = def.ReleaseAt + Mathf.Max(0f, actionDuration - def.Duration);

            if (string.IsNullOrEmpty(def.ReleaseClip) || localSeconds < releaseAt)
            {
                return def.Clip;
            }

            localSeconds -= releaseAt;
            return def.ReleaseClip;
        }

        public static int GroundComboCount(CharacterJob job) => JobBasic.TryGetValue(job, out var combo) ? combo.Length : 3;

        public static int Count
        {
            get
            {
                return All.Length;
            }
        }

        public static SkillDef Get(SkillId id)
        {
            return All[(int)id];
        }

        // v142: the definition this player casts -- the skill's VP pattern variant when its chosen VP has one (RaidPcSkills "<key>_vp<n>")
        // 2026-11-30: the current action's source casting phase follows cast speed (RaidCastSpeed.cs)
        public static SkillDef For(PlayerState p, SkillId id) => CastScaled(p, id, ForCore(p, id));

        // the def before the cast-speed phase (a new cast re-scales it after BeginPlayerAction latches the factor)
        public static SkillDef ForUnscaled(PlayerState p, SkillId id) => ForCore(p, id);

        static SkillDef ForCore(PlayerState p, SkillId id)
        {
            if (id == SkillId.Basic && p.Job == CharacterJob.FemaleDarkTemplar && p.ActiveSkill == id &&
               (p.ActionAirborne || p.RestoredDarkDashBasic))
            {
                return DarkNoctisBasic(p.ActionAirborne ? 4 : 3);
            }

            if (id == SkillId.Basic && RaidNenTiger.Active(p))
            {
                return RaidNenTiger.Attack(p);
            }

            if (id == SkillId.Basic && p.Job == CharacterJob.FemaleNenMaster)
            {
                if (p.ActionAirborne)
                {
                    return AirBasic;
                }

                if (p.RestoredNenDashBasic)
                {
                    return GroundDash;
                }
            }

            if (id == SkillId.Basic && JobBasic.TryGetValue(p.Job, out var combo))
            {
                return combo[p.BasicHitStep % combo.Length];
            }

            var def = Get(id, p.Job);

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && p.ActiveSkill == id && p.RestoredNenChainStep > 1)
            {
                return NenChainVariant(def, p.RestoredNenChainStep);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster)
            {
                return NenEvolutionFor(p, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar)
            {
                return DarkEvolutionFor(p, p.ActiveSkill == id ? DarkVariant(def, p.RestoredDarkVariant) : def);
            }

            if (p.ActionShowtime && p.ActiveSkill == id && ShowtimeVariants.TryGetValue(id, out var faster))
            {
                return ElementSpellFor(p, Memorize(faster));
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist)
            {
                return ElementSpellFor(p, Memorize(def));
            }

            if (p.Job == CharacterJob.Muse && Valid(id) && p.SkillVp != null && (int)id < p.SkillVp.Length)
            {
                return MuseRules.VpVariant(def, p.SkillVp[(int)id]); // 2026-12-10 Muse VP2 patterns (RaidSimulation.MuseVp.cs)
            }

            return p.Job == CharacterJob.Berserker && Valid(id) && p.SkillVp != null && (int)id < p.SkillVp.Length
                ? RaidPcSkills.Variant(def, p.SkillVp[(int)id])
                : def;
        }

        public static SkillDef Get(SkillId id, CharacterJob job)
        {
            if (id != SkillId.Basic)
            {
                return Get(id);
            }

            if (job == CharacterJob.Muse)
            {
                return MuseRules.Basic;
            }

            if (JobBasic.TryGetValue(job, out var combo))
            {
                return combo[0];
            }

            return Get(id);
        }

        // Existing PC skills remain playable alongside mobile-converted presentations.
        public static bool Available(SkillId id) => Valid(id) && ((int)id < 21 || (int)id > 23)
            && ((int)id < LegacySkillCount || All[(int)id].InputIndex >= 0);

        public static bool CanUse(CharacterJob job, SkillId id)
        {
            if (!Available(id) || !MuseRules.ValidJob(job))
            {
                return false;
            }

            if (id == SkillId.Dash)
            {
                return true;
            }

            if (id == SkillId.Basic)
            {
                return job == CharacterJob.Berserker || job == CharacterJob.Muse || JobBasic.ContainsKey(job);
            }

            if ((int)id >= LegacySkillCount)
            {
                return All[(int)id].OwnerJob == job;
            }

            return job == CharacterJob.Muse ? MuseRules.IsPlayable(id)
                            : job == CharacterJob.Berserker && ((int)id < 21 || IsSwordmanCommon(id));
        }

        public static SkillDef[] SkillsForJob(CharacterJob job) => System.Array.ConvertAll(
            System.Array.FindAll(All, s => CanUse(job, s.Id)),
            s => Get(s.Id, job));

        public static bool Valid(SkillId id)
        {
            return (int)id >= 0 && (int)id < All.Length;
        }

        public static readonly string[] SlotKeys = { "Q", "W", "E", "R", "T", "Y", "U", "A", "S", "D", "F", "G", "H", "J" };
#if UNITY_5_3_OR_NEWER
        public static readonly KeyCode[] SlotKeyCodes = { KeyCode.Q, KeyCode.W, KeyCode.E, KeyCode.R, KeyCode.T, KeyCode.Y, KeyCode.U,
            KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.F, KeyCode.G, KeyCode.H, KeyCode.J };
#endif

        // v101 (user 2026-11-10: 잡몹이 띄워지고 넘어지고 밀려나야 한다). Per hit spec: push aside, lift up, reaction -- read from the
        //  PC client's attack info files (Research/bakal-source-20261110/berserker-atk-dump*.txt). The demo kit has fewer
        //  hits than the source skills, so each demo hit takes the source hit it stands for:
        //   Basic attack1 | GoreCross atgorecross_finish | Bloodlust grabblastblood (object) | BloodScratch attack1, attack2
        //   RagingFury blastbloodsub | CruelEngage attack, attack, finish | Rage rage_atk1, rageloop, ragelooplast
        //   BloodyRave bloodyrave (hold: none), bloodyrave (object) | BloodSword bloodswordexplosion
        //   OutrageBreak outragebreak, outragebreakfloor | ExtremeOverkill terriblekilling1, terriblekillingfinish
        //   BloodSnatch bloodsnatchfinsh (no push), bloodsnatch (object) | BrutalCrusher brutalcrusherattack
        //   BloodBoom bloodboomfinish | FatalBlood 1hit, 2hit, 4hit | BloodRiven chargehit, explosion
        //   RampantMadness 1, 2 | Destruction extreambloodattack1, extreambloodhit2, extreambloodihit3
        //  A missing source value ("-") counts as 0.
        static void React(SkillDef[] all, SkillId id, params float[] v)
        {
            var hits = all[(int)id].Hits;

            if (v.Length != hits.Length * 3)
            {
                throw new System.InvalidOperationException("hit reaction table does not match the hits of " + id);
            }

            for (int i = 0; i < hits.Length; i++)
            {
                hits[i].Push = v[i * 3];
                hits[i].Lift = v[i * 3 + 1];
                hits[i].Reaction = (int)v[i * 3 + 2];
            }
        }

        static void Reactions(SkillDef[] all)
        {
            const float D = HitReaction.Damage, K = HitReaction.Down, N = HitReaction.None;
            React(all, SkillId.Basic, 30, 75, D);
            React(all, SkillId.GoreCross, 300, 250, K);
            React(all, SkillId.Bloodlust, 500, 100, K);
            React(all, SkillId.BloodScratch, 30, 100, D, 200, 300, K);
            React(all, SkillId.RagingFury, 0, 400, K, 0, 0, K);
            React(all, SkillId.CruelEngage, 0, 100, D, 0, 100, D, 250, 450, K);
            React(all, SkillId.Rage, 0, 80, K, 0, 2, D, 0, 20, D);
            React(all, SkillId.BloodyRave, 0, 0, N, 450, 400, K);
            React(all, SkillId.BloodSword, 100, 50, K);
            React(all, SkillId.OutrageBreak, 0, 100, K, 0, 200, K);
            React(all, SkillId.ExtremeOverkill, 150, 300, K, 150, 300, K);
            React(all, SkillId.BloodSnatch, 0, 0, D, 200, 400, K);
            React(all, SkillId.BrutalCrusher, 0, 100, K);
            React(all, SkillId.BloodBoom, 0, 200, K);
            React(all, SkillId.FatalBlood, 250, 150, D, 250, 150, D, 150, 350, K);
            React(all, SkillId.BloodRiven, 50, 0, D, 200, 150, K);
            React(all, SkillId.RampantMadness, 100, 70, K, 150, 100, K);
            React(all, SkillId.Destruction, 50, 135, D, 0, 15, K, 50, 100, D);
        }
        // Ground swordman basic reactions from attack2.atk and attack3.atk. Step 1 uses the Basic hit above.
        static readonly HitSpec BasicSecondReaction = new HitSpec { Push = 30, Lift = 90, Reaction = HitReaction.Damage };
        static readonly HitSpec BasicThirdReaction = new HitSpec { Push = 40, Lift = 300, Reaction = HitReaction.Down };

        internal static SkillDef BasicForStep(CharacterJob job, int step)
        {
            if (job == CharacterJob.FemaleDarkTemplar && (step == 4 || step == 5))
            {
                return DarkNoctisBasic(step - 1);
            }

            if (job == CharacterJob.FemaleNenMaster)
            {
                if (step >= 20 && step < 27)
                {
                    return RaidNenTiger.Attacks[step - 20];
                }

                if (step == 28 || step == 29)
                {
                    return step == 28 ? GroundDash : AirBasic;
                }
            }

            if (JobBasic.TryGetValue(job, out var combo) && step > 0 && step <= combo.Length)
            {
                return combo[step - 1];
            }

            return Get(SkillId.Basic, job);
        }

        // The hit spec a player's attack zone came from (AttackZone.Skill / HitIndex count every repeat).
        public static HitSpec HitFor(
            int skill,
            int hitIndex,
            int plainBasicStep = 0,
            CharacterJob job = CharacterJob.Berserker,
            int darkVariant = 0)
        {
            if (skill == (int)SkillId.Basic && job == CharacterJob.Berserker && hitIndex == 0)
            {
                if (plainBasicStep == 2)
                {
                    return BasicSecondReaction;
                }

                if (plainBasicStep == 3)
                {
                    return BasicThirdReaction;
                }
            }

            if (skill < 0 || skill >= All.Length || All[skill] == null)
            {
                return null;
            }

            var museVp = MuseRules.VpHitReaction(skill, hitIndex); // 2026-12-10 Muse VP2 stage / explosion / camera flash .atk

            if (museVp != null)
            {
                return museVp;
            }

            if (job == CharacterJob.FemaleNenMaster && All[skill].SourceListIndex == 40 && hitIndex == 2)
            {
                return NenOrbitShotReaction;
            }

            if (job == CharacterJob.FemaleNenMaster && All[skill].SourceListIndex == 8 && hitIndex == RaidSimulation.NenIllusionBombHit)
            {
                return NenIllusionBombReaction; // 2026-12-03 illusionbomb.atk
            }

            int n = 0;
            var def = darkVariant == 0 ? All[skill] : DarkVariant(All[skill], darkVariant);

            if (skill == (int)SkillId.Basic && plainBasicStep > 0)
            {
                def = BasicForStep(job, plainBasicStep);
            }

            if (job == CharacterJob.FemaleNenMaster && skill != (int)SkillId.Basic && plainBasicStep > 1)
            {
                def = NenChainVariant(def, plainBasicStep);
            }

            foreach (var h in def.Hits)
            {
                n += System.Math.Max(1, h.Repeat);

                if (hitIndex < n)
                {
                    return h;
                }
            }

            return null;
        }

        // v137 (user 2026-11-12: "귀검사 공통 스킬 ... 실제로 쓸 수 있는 스킬로 추가 -- OK"): swordman common actives from the PC data.
        //  Name / cool time / MP (level 1) are the .skl values (Research/pc-skills-20261112); length and hits come from the body ANIs
        //  (RaidPcSkills.Apply). The damage total max(220, 80 x cool time s) is a placeholder until the original damage formula -- chosen to keep
        //  the user's room-mob rule (v99: every damage skill kills a 400 HP mob in at most two casts, most in one).
        public static bool IsSwordmanCommon(SkillId id) => (int)id >= (int)SkillId.UpperSlash && (int)id <= (int)SkillId.Khazan;

        static void CommonSkills(SkillDef[] all)
        {
            SkillDef C(
                SkillId id,
                string key,
                string name,
                float cool,
                float mp,
                string desc,
                int reaction,
                SkillKind kind = SkillKind.Active)
            {
                var d = new SkillDef
                {
                    Id = id,
                    Key = key,
                    Name = name,
                    Group = "귀검사 공통",
                    Clip = "sk_" + key,
                    Icon = key,
                    Kind = kind,
                    Cooldown = cool,
                    Lock = .5f,
                    Duration = .5f,
                    Mp = mp,
                    Description = desc
                };

                if (kind == SkillKind.Active)
                {
                    d.Hits = new[] { new HitSpec
                    {
                        Delay = .2f,
                        Offset = new Vector2(1.6f, 0f),
                        Half = new Vector2(1.6f, .7f),
                        Damage = System.Math.Max(220f, 80f * cool),
                        Reaction = reaction,
                        Push = reaction == HitReaction.Down ? 150 : 30,
                        Lift = reaction == HitReaction.Down ? 250 : 60
                    } };
                }

                return all[(int)id] = d;
            }

            const int D = HitReaction.Damage, K = HitReaction.Down;
            //  100 / -250 (20 px).
            C(SkillId.UpperSlash, "upperslash", "어퍼 슬래쉬", 2f, 0f, "적을 베어 올려 공중에 띄웁니다.", K).Lunges = new[]
            {
                new RaidLungeStage(0f, 200f, 300f, false, RaidLungeStage.ForwardElse) { AltSpeedPx = 100f, AltDecelPx = 250f }
            };
            C(SkillId.TripleSlash, "tripleslash", "단공참", 6f, 12f, "빠르게 앞으로 나아가며 세 번 벱니다.", D);
            C(SkillId.HopSmash, "hopsmash", "붕산격", 4f, 17f, "뛰어올라 검으로 지면을 내려쳐 충격파를 일으킵니다.", K);
            C(SkillId.VaneSlash, "vaneslash", "열파참", 8f, 20f, "검을 내려쳐 전방으로 충격파를 보냅니다.", K);
            //  (MoonlightSlash2; .62 s = moonlightslash1.ani's length): MoonlightSlash.skl [static data] 0..3 = 200 -500 100 -50 -> no key
            //  200 / -500 (40 px), forward key +100 / -50 = 300 / -550 (81.8 px), back key 0 / 0. (Sub 3, the Soul Bender body, reads 5..8.)
            C(SkillId.MoonlightSlash, "moonlightslash", "달빛 베기", 4f, 17f, "달빛처럼 두 번 베어 냅니다.", D).Lunges = new[]
            {
                new RaidLungeStage(0f, 300f, 550f, false, RaidLungeStage.ByKey) { AltSpeedPx = 200f, AltDecelPx = 500f },
                new RaidLungeStage(.62f, 300f, 550f, false, RaidLungeStage.ByKey) { AltSpeedPx = 200f, AltDecelPx = 500f }
            };
            //  no key 300 / -1000 (45 px), forward key 500 / -1000 (125 px), back key 0 / 0.
            C(SkillId.Thrust, "thrust", "쓰러스트", 1f, 8f, "전방을 빠르게 연속으로 찌릅니다.", D).Lunges = new[]
            {
                new RaidLungeStage(0f, 500f, 1000f, false, RaidLungeStage.ByKey) { AltSpeedPx = 300f, AltDecelPx = 1000f }
            };
            C(SkillId.AshenFork, "ashenfork", "에쉔 포크", 4f, 10f, "검을 땅에 꽂아 주변의 적을 넘어뜨립니다.", K);
            C(SkillId.HardAttack, "hardattack", "귀참", 6f, 17f, "귀신의 힘을 담아 크게 내려벱니다.", K);
            // v138: the 2nd / 3rd slash of the Triple Slash chain (pressing Triple Slash again during a slash; RaidTripleSlash) -- not slottable
            C(SkillId.TripleSlash2, "tripleslash2", "단공참", 6f, 12f, "단공참 연속 베기(2·5번째).", D);
            C(SkillId.TripleSlash3, "tripleslash3", "단공참", 6f, 12f, "단공참 연속 베기(3번째).", D);
            C(
                SkillId.Khazan,
                "khazan",
                "카잔",
                6f,
                10f,
                "일정 시간동안 카잔을 소환하여 소환 영역 안 아군의 힘과 지능을 올린다. (Lv10: 힘·지능 +131, 12초, 영역 250px — 원작 Khazan.skl)",
                D,
                SkillKind.Buff); // v140 RaidPcLoadout
        }

        static HitSpec Box(float delay, float x, Vector2 half, float damage, float active = .12f)
        {
            return new HitSpec { Delay = delay, Offset = new Vector2(x, 0f), Half = half, Damage = damage, Active = active };
        }

        static HitSpec Circle(float delay, float x, float radius, float damage, float active = .14f)
        {
            return new HitSpec
            {
                Delay = delay,
                Shape = ZoneShape.Circle,
                Offset = new Vector2(x, 0f),
                Radius = radius,
                Damage = damage,
                Active = active
            };
        }

        static HitSpec Multi(HitSpec hit, int repeat, float interval)
        {
            hit.Repeat = repeat;
            hit.Interval = interval;
            hit.Recovery = .02f;
            return hit;
        }

        static FxCue Fx(
            string effect,
            float delay,
            float x = 0f,
            float scale = 1f,
            bool behind = false,
            float loop = 0f,
            bool grounded = false,
            float duration = 0f)
        {
            return new FxCue
            {
                Effect = effect,
                Delay = delay,
                Offset = new Vector2(x, 0f),
                Scale = scale,
                Behind = behind,
                Loop = loop,
                Grounded = grounded,
                Duration = duration
            };
        }

        static SkillDef[] Build()
        {
            var all = new SkillDef[LegacySkillCount];
            all[(int)SkillId.Basic] = new SkillDef
            {
                Id = SkillId.Basic,
                Key = "basic",
                Name = "기본 공격",
                Kind = SkillKind.Basic,
                Cooldown = .33f,
                Lock = .23f,
                Duration = .33f,
                Hits = new[] { new HitSpec
                {
                    Telegraph = .06f,
                    Offset = new Vector2(.9f, 0f),
                    Half = new Vector2(.85f, .48f),
                    Active = .12f,
                    Recovery = .12f,
                    Damage = RaidSkillRates.PlainBasic[0] /* 2026-11-20 attack1.atk 181 % (step: RaidSkillRates.BasicHit) */ } }
            };
            all[(int)SkillId.Dash] = new SkillDef
            {
                Id = SkillId.Dash,
                Key = "dodge",
                Name = "회피",
                Kind = SkillKind.Dodge,
                Cooldown = 1.6f
            };

            // ----- 전직 전 (귀검사 공용) -----
            all[(int)SkillId.GoreCross] = new SkillDef
            {
                Id = SkillId.GoreCross,
                Key = "gorecross",
                Name = "고어 크로스",
                Group = "전직 전",
                Slot = "A",
                Clip = "sk_gorecross",
                Icon = "gorecross",
                Kind = SkillKind.Active,
                Cooldown = 5.5f,
                Lock = .44f,
                Duration = .55f,
                Mp = 12f,
                ZoneFx = "bk_gorecross",
                Description = "교차베기로 붉은 십자 검기를 전방으로 날려 보냅니다.",
                Hits = new[] { new HitSpec
                {
                    Telegraph = RaidSkillMotionTiming.Gore,
                    Offset = new Vector2(1.15f, 0f),
                    Half = new Vector2(GoreCrossHalfWidth, .55f),
                    Active = .72f,
                    Recovery = .12f,
                    Damage = 350f,
                    Velocity = new Vector2(2.1f, 0f)
                } }
            };
            all[(int)SkillId.Bloodlust] = new SkillDef
            {
                Id = SkillId.Bloodlust,
                Key = "bloodlust",
                Name = "블러드러스트",
                Group = "전직 전",
                Clip = "sk_bloodlust",
                Icon = "bloodlust",
                Kind = SkillKind.Active,
                Cooldown = 6f,
                Lock = .55f,
                Duration = .7f,
                Mp = 16f,
                Description = "귀수로 적을 움켜쥐고 혈기를 터뜨립니다.",
                Hits = new[] { Box(RaidSkillMotionTiming.Bloodlust, .9f, new Vector2(.8f, .6f), 300f) },
                Fx = new[] { Fx("bk_bloodlust", RaidSkillMotionTiming.Bloodlust - .03f, 1.05f, 1f) }
            };

            // ----- 전직 : 보조 -----
            all[(int)SkillId.Frenzy] = new SkillDef
            {
                Id = SkillId.Frenzy,
                Key = "frenzy",
                Name = "프렌지",
                Group = "전직 · 보조",
                Clip = "sk_frenzy",
                Icon = "frenzy",
                Kind = SkillKind.Buff,
                Cooldown = .6f,
                Lock = .4f,
                Duration = .5f,
                Mp = 0f,
                BuffSeconds = 600f,
                Description = "혈검을 꺼내 기본 공격을 이도류 4단 연격으로 바꿉니다. 다시 사용하면 혈검을 거두고 기본 한손검 공격으로 돌아갑니다.",
                Fx = new[] { Fx("bk_frenzy_start", .02f, 0f, 1.1f) }
            };
            all[(int)SkillId.Berserk] = new SkillDef
            {
                Id = SkillId.Berserk,
                Key = "berserk",
                Name = "폭주",
                Group = "전직 · 보조",
                Clip = "sk_berserk",
                Icon = "berserk",
                Kind = SkillKind.Buff,
                Cooldown = 5f,
                Lock = .4f,
                Duration = .5f,
                Mp = 0f,
                BuffSeconds = 600f,
                Description = "기합과 함께 폭주 상태에 돌입합니다. 공격력과 공격·이동 속도가 오르고 물리 방어력이 감소합니다. 다시 사용하면 폭주가 풀립니다.",
                Fx = new[] { Fx("bk_berserk", .02f, 0f, 1.2f) }
            };

            // ----- 전직 : 전투 -----
            all[(int)SkillId.BloodScratch] = new SkillDef
            {
                Id = SkillId.BloodScratch,
                Key = "scratch",
                Name = "블러드 스크래치",
                Group = "전직 · 전투",
                Clip = "sk_scratch",
                Icon = "scratch",
                Kind = SkillKind.Active,
                Cooldown = 4f,
                Lock = .55f,
                Duration = .65f,
                Mp = 10f,
                //  .6 s = bloodscratcha_body.ani's length (the second body starts there in this project; the original starts it on the
                //  re-press after 'Start Input' 240 ms).
                Lunges = new[]
                {
                    new RaidLungeStage(0f, 1200f, 4500f, false, RaidLungeStage.KeyHeld),
                    new RaidLungeStage(.6f, 1200f, 3200f, true, RaidLungeStage.KeyHeld)
                },
                Description = "양손의 검으로 미끄러지듯 전진하며 적을 두 번 벱니다.",
                Hits = new[]
                {
                    Box(RaidSkillMotionTiming.ScratchFirst, 1.2f, new Vector2(1f, .7f), 180f),
                    Box(RaidSkillMotionTiming.ScratchSecond, 1.75f, new Vector2(1f, .7f), 180f)
                },
                Fx = new[]
                {
                    Fx("bk_scratch", RaidSkillMotionTiming.ScratchFirst - .04f, .9f, 1.1f, duration: .22f),
                    Fx("bk_scratch_b", RaidSkillMotionTiming.ScratchSecond - .04f, 1f, 1.1f, duration: .24f)
                }
            };
            all[(int)SkillId.RagingFury] = new SkillDef
            {
                Id = SkillId.RagingFury,
                Key = "ragingfury",
                Name = "레이징 퓨리",
                Group = "전직 · 전투",
                Slot = "W",
                Clip = "sk_ragingfury",
                Icon = "ragingfury",
                Kind = SkillKind.Active,
                Cooldown = 7f,
                Lock = .6f,
                Duration = 1.1f,
                Mp = 18f,
                Description = "바닥에 원형 진을 그린 뒤 분노를 폭발시켜 충격파와 피기둥으로 주변을 연속 타격합니다. (옛 이름: 피폭발)",
                Hits = new[] { Circle(RaidRagingFury.Launch, 0f, 1.6f, 125f, .1f), Circle(RaidRagingFury.Eruption, 0f, 2f, 475f, .1f) },
                Fx = new[]
                {
                    Fx("bk_rf_ring", 0f, 0f, 1.2f, true, grounded: true, duration: RaidRagingFury.Launch),
                    Fx("bk_rf_pillar", RaidRagingFury.Eruption, 0f, 1.25f, grounded: true, duration: .8f),
                    Fx("bk_rf_front", RaidRagingFury.Eruption, 0f, 1.2f, grounded: true, duration: .8f)
                }
            };
            all[(int)SkillId.CruelEngage] = new SkillDef
            {
                Id = SkillId.CruelEngage,
                Key = "cruel",
                Name = "크루얼 인게이지",
                Group = "전직 · 전투",
                Clip = "sk_cruel",
                Icon = "cruel",
                Kind = SkillKind.Active,
                Cooldown = 8f,
                Lock = .8f,
                Duration = .85f,
                Mp = 18f,
                Description = "검을 휘둘러 양옆의 적을 앞으로 모은 뒤 회전하며 올려베어 날려버립니다.",
                Hits = new[]
                {
                    Box(RaidSkillMotionTiming.CruelFirst, 0f, new Vector2(2.2f, .9f), 160f),
                    Box(RaidSkillMotionTiming.CruelSecond, 0f, new Vector2(2.2f, .9f), 160f),
                    Box(RaidSkillMotionTiming.CruelFinish, 1f, new Vector2(1.2f, .8f), 260f)
                },
                Fx = new[]
                {
                    Fx("bk_cruel_a", RaidSkillMotionTiming.CruelFirst - .04f, .5f, 1.2f, duration: .2f),
                    Fx("bk_cruel_b", RaidSkillMotionTiming.CruelSecond - .04f, -.3f, 1.2f, duration: .2f),
                    Fx("bk_cruel_c", RaidSkillMotionTiming.CruelFinish - .05f, 1f, 1.2f, duration: .25f)
                }
            };
            all[(int)SkillId.Rage] = new SkillDef
            {
                Id = SkillId.Rage,
                Key = "rage",
                Name = "격노",
                Group = "전직 · 전투",
                Slot = "E",
                Clip = "sk_rage",
                Icon = "rage",
                Kind = SkillKind.Active,
                Cooldown = 12f,
                Lock = 1.55f,
                Duration = 1.65f,
                Mp = 25f,
                Description = "무기를 내려쳐 적을 띄운 뒤 이도류로 난도질하고, 남겨진 검흔과 함께 적을 찢어발깁니다.",
                Hits = new[]
                {
                    Box(RaidSkillMotionTiming.RageDown, 1f, new Vector2(1.2f, .8f), 150f),
                    Multi(Box(RaidSkillMotionTiming.RageSlash, 1f, new Vector2(1.2f, .8f), 110f), 4, RaidSkillMotionTiming.RageInterval),
                    Box(RaidSkillMotionTiming.RageFinish, 1.1f, new Vector2(1.4f, .9f), 380f)
                },
                Fx = new[]
                {
                    Fx("bk_rage_down", RaidSkillMotionTiming.RageDown - .09f, 1f, 1.1f, duration: .25f),
                    Fx("bk_rage_slash", RaidSkillMotionTiming.RageSlash - .04f, 1f, 1.1f, duration: .94f),
                    Fx("bk_rage", RaidSkillMotionTiming.RageFinish, 1.2f, 1.25f, duration: .35f)
                }
            };
            all[(int)SkillId.BloodyRave] = new SkillDef
            {
                Id = SkillId.BloodyRave,
                Key = "bloodyrave",
                Name = "블러디 레이브",
                Group = "전직 · 전투",
                Slot = "R",
                Clip = "sk_bloodyrave",
                Icon = "bloodyrave",
                Kind = SkillKind.Active,
                Cooldown = 9f,
                Lock = 1.2f,
                Duration = 1.35f,
                Mp = 22f,
                Description = "귀수에서 혈기의 회오리를 일으켜 전방의 적을 끌어온 뒤 혈기검으로 강하게 후려칩니다.",
                Hits = new[]
                {
                    Multi(Circle(.12f, 2f, 1.8f, 40f, .08f), 6, .12f),
                    Box(RaidSkillMotionTiming.RaveFinish, 1.2f, new Vector2(1.3f, .9f), 420f)
                },
                Fx = new[]
                {
                    new FxCue { Effect = "bk_rave_loop", Delay = .08f, Offset = new Vector2(2.8f, 2.5f), Scale = 1.25f, Loop = .68f },
                    Fx("bk_rave_finish", RaidSkillMotionTiming.RaveFinish, 1f, 1.15f, duration: .38f)
                }
            };
            all[(int)SkillId.BloodSword] = new SkillDef
            {
                Id = SkillId.BloodSword,
                Key = "bloodsword",
                Name = "블러드 소드",
                Group = "전직 · 전투",
                Slot = "Q",
                Clip = "sk_bloodsword",
                Icon = "bloodsword",
                Kind = SkillKind.Active,
                Cooldown = 3f,
                Lock = .42f,
                Duration = .52f,
                Mp = 8f,
                Description = "전방에 혈기를 내뿜어 검을 생성한 뒤 강하게 찔러 폭발시킵니다.",
                Hits = new[] { new HitSpec
                {
                    Telegraph = RaidSkillMotionTiming.BloodSwordImpact,
                    Offset = new Vector2(1.15f, 0f),
                    Half = new Vector2(1.2f, .95f),
                    Active = .08f,
                    Recovery = .04f,
                    Damage = 220f
                } },
                Fx = new[] { new FxCue
                {
                    Effect = "bk_bloodsword_exp",
                    Delay = RaidSkillMotionTiming.BloodSwordImpact,
                    Offset = new Vector2(1.15f, 2.5f),
                    Scale = 1.1f
                } }
            };
            all[(int)SkillId.OutrageBreak] = new SkillDef
            {
                Id = SkillId.OutrageBreak,
                Key = "outrage",
                Name = "아웃레이지 브레이크",
                Group = "전직 · 전투",
                Slot = "T",
                Clip = "sk_outrage",
                Icon = "outrage",
                Kind = SkillKind.Active,
                Cooldown = 8f,
                Lock = 1.5f,
                Duration = 1.6f,
                Mp = 20f,
                Description = "혈기의 검을 소환해 뛰어오른 뒤 땅을 내리쳐 넓은 충격파와 솟구치는 파편으로 공격합니다.",
                Hits = new[]
                {
                    Circle(RaidSkillMotionTiming.OutrageSlam, 1.62f, 1.6f, 280f),
                    Multi(Circle(RaidSkillMotionTiming.OutrageEruption, 1.62f, 1.6f, 50f, .08f), 4, .18f)
                },
                Fx = new[]
                {
                    Fx("bk_outrage_sword", .18f, 0f, 1f, duration: .4f),
                    Fx("bk_outrage_ground", RaidSkillMotionTiming.OutrageSlam, 0f, 1.3f, true, grounded: true, duration: 1.3f),
                    Fx("bk_outrage_exp", RaidSkillMotionTiming.OutrageSlam, 0f, 1.3f, grounded: true, duration: .35f),
                    Fx("bk_outrage_pillar", RaidSkillMotionTiming.OutrageEruption, 0f, 1.3f, grounded: true, duration: .8f)
                }
            };

            // ----- 1차 각성 : 헬벤터 -----
            all[(int)SkillId.ExtremeOverkill] = new SkillDef
            {
                Id = SkillId.ExtremeOverkill,
                Key = "awaken1",
                Name = "익스트림 오버킬",
                Group = "헬벤터 (1차 각성)",
                Slot = "U",
                Clip = "sk_awaken1",
                Icon = "awaken1",
                Kind = SkillKind.Awakening,
                Tier = 1,
                Cooldown = 50f, /* 2026-12-01 original Hellbenter.skl [cool time] 50000 (was 18) */
                Lock = .80f,
                Duration = RaidOverkillTiming.Duration,
                Mp = 40f,
                // 2026-12-08 (user: "익스트림 오버킬 무적 원본대로"): no invincibility. hellbenter.skl / overkillfinale.skl [special feature] carry
                //  "적 홀드, 제압" only and no [tool Invincible] (Research/closing-20261208/skills-original.md C). Was .65 s
                Description = "1차 각성기. 첫 입력으로 등 뒤에 혈검을 65초간 유지합니다. 다시 입력하거나 시간이 끝나면 검을 내려쳐 지속 혈기 폭풍을 일으킵니다.",
                // This definition is the finisher. The authoritative simulation handles arming separately.
                Hits = new[]
                {
                    Circle(RaidOverkillTiming.Impact, OverkillImpactForward, 1.7f, 110f, .08f),
                    Multi(Circle(RaidOverkillTiming.Pillar, OverkillImpactForward, 1.7f, 110f, .16f), 9, .3f)
                },
                Fx = new[]
                {
                    Fx("bk_eo_ring", RaidOverkillTiming.Impact, OverkillImpactForward, .65f, true, grounded: true, duration: .6f),
                    Fx("bk_eo_main_red", RaidOverkillTiming.Pillar, OverkillImpactForward, .5f, loop: 2.56f, grounded: true),
                    Fx("bk_eo_main_light", RaidOverkillTiming.Pillar, OverkillImpactForward, .5f, loop: 2.56f, grounded: true),
                    Fx("bk_eo_pillar", RaidOverkillTiming.Pillar, OverkillImpactForward, .5f, grounded: true, duration: 3f),
                    Fx("bk_eo_burst", RaidOverkillTiming.Flash, OverkillImpactForward, .65f, grounded: true, duration: .65f),
                    Fx("bk_eo_smoke", RaidOverkillTiming.Pillar + .2f, OverkillImpactForward, .65f, grounded: true, duration: 3f)
                }
            };
            all[(int)SkillId.BloodSnatch] = new SkillDef
            {
                Id = SkillId.BloodSnatch,
                Key = "bloodsnatch",
                Name = "블러드 스내치",
                Group = "헬벤터 (1차 각성)",
                Slot = "Y",
                Clip = "sk_bloodsnatch",
                Icon = "bloodsnatch",
                Kind = SkillKind.Active,
                Cooldown = 10f,
                Lock = 1.3f,
                Duration = 1.4f,
                Mp = 28f,
                //  Neither is scaled by the attack speed. Without the key the original plays BloodSnatchCatch_body and does not move
                //  (that body is not built here: the dash bodies play in place).
                Lunges = new[]
                {
                    new RaidLungeStage(.08f, 1000f, 0f, false, RaidLungeStage.KeyHeld, .168f),
                    new RaidLungeStage(.168f, 1000f, 3000f, false, RaidLungeStage.Chained, .444f)
                },
                Description = "전방의 적을 잡아챈 뒤 살짝 뛰어올라 바닥에 패대기쳐 강력한 혈기 폭발을 일으킵니다.",
                Hits = new[]
                {
                    Box(RaidSkillMotionTiming.SnatchGrab, 1.4f, new Vector2(.9f, .7f), 100f),
                    Circle(RaidSkillMotionTiming.SnatchSlam, 1.5f, 1.8f, 750f)
                },
                Fx = new[]
                {
                    Fx("bk_snatch_boom", RaidSkillMotionTiming.SnatchSlam, 1f, 1.3f, grounded: true, duration: .65f),
                    Fx("bk_snatch_burst", RaidSkillMotionTiming.SnatchSlam, 1f, 1.3f, grounded: true, duration: .8f)
                }
            };
            all[(int)SkillId.BrutalCrusher] = new SkillDef
            {
                Id = SkillId.BrutalCrusher,
                Key = "brutal",
                Name = "브루탈 크러셔",
                Group = "헬벤터 (1차 각성)",
                Slot = "S",
                Clip = "sk_brutal",
                Icon = "brutal",
                Kind = SkillKind.Active,
                Cooldown = 12f,
                Lock = 1.12f,
                Duration = 1.25f,
                Mp = 28f,
                Description = "검으로 손을 베어 뿜어진 혈기로 혈검을 만든 뒤, 크게 들어 올려 지면을 내려쳐 거대한 폭발을 일으킵니다.",
                Hits = new[] { Circle(RaidSkillMotionTiming.BrutalSlam, 1.5f, 1.8f, 700f) },
                Fx = new[] { Fx("bk_brutal_swing", RaidSkillMotionTiming.BrutalSlam - .03f, 1f, 1.2f, duration: .35f),
                    Fx("bk_brutal_ground", RaidSkillMotionTiming.BrutalSlam, 1.5f, 1.1f, true, grounded: true, duration: 1f),
                    Fx("bk_brutal_shock", RaidSkillMotionTiming.BrutalSlam, 1.5f, 1.1f, grounded: true, duration: .6f),
                    Fx("bk_brutal", RaidSkillMotionTiming.BrutalSlam, 1.5f, 1.3f, grounded: true, duration: .9f) }
            };

            // ----- 2차 각성 : 블러드 이블 -----
            all[(int)SkillId.BloodBoom] = new SkillDef
            {
                Id = SkillId.BloodBoom,
                Key = "bloodboom",
                Name = "블러드 붐",
                Group = "블러드 이블 (2차 각성)",
                Slot = "D",
                Clip = "sk_bloodboom",
                Icon = "bloodboom",
                Kind = SkillKind.Active,
                Cooldown = 14f,
                Lock = .8f,
                Duration = 1.1f,
                Mp = 32f,
                Description = "피의 분노를 일으켜 자신의 몸을 기점으로 대규모 피 폭발을 일으킵니다.",
                Hits = new[] { Circle(RaidSkillMotionTiming.BloodBoom, 0f, 2.4f * BloodBoomRangeScale, 800f, .16f) },
                Fx = new[]
                {
                    Fx("bk_bloodboom_cast", 0f, 0f, 1.1f, true, duration: RaidSkillMotionTiming.BloodBoom),
                    Fx("bk_bloodboom", RaidSkillMotionTiming.BloodBoom, 0f, 1.8f, grounded: true, duration: .95f)
                }
            };
            all[(int)SkillId.FatalBlood] = new SkillDef
            {
                Id = SkillId.FatalBlood,
                Key = "fatalblood",
                Name = "페이탈 블러드",
                Group = "블러드 이블 (2차 각성)",
                Slot = "F",
                Clip = "sk_fatalblood",
                Icon = "fatalblood",
                Kind = SkillKind.Active,
                Cooldown = 12f,
                Lock = 1.15f,
                Duration = 1.3f,
                Mp = 30f,
                //  body is not played here.) Not scaled by the attack speed; the event times follow the body ANI.
                //  fatalblood2hit_body starts at .551 s (move 38 ms, stop 114 ms), fatalblood3hit_body at .952 s (move 0, stop 314 ms).
                //  (Was the Dawn value Advance 2.5 x .3 s = 36.5 px from the cast.)
                Lunges = RaidFatalBloodMoves.Base,
                Description = "혈기로 검을 만들어 적을 빠르게 두 번 베어낸 뒤 강력한 교차베기로 치명적인 피해를 입힙니다.",
                Hits = new[]
                {
                    Box(RaidSkillMotionTiming.FatalFirst, 1.75f, new Vector2(1.3f, .8f), 300f),
                    Box(RaidSkillMotionTiming.FatalSecond, 1.75f, new Vector2(1.3f, .8f), 300f),
                    Box(RaidSkillMotionTiming.FatalFinish, 1.95f, new Vector2(1.6f, 1f), 700f)
                },
                Fx = new[]
                {
                    Fx("bk_fatal_slash1", RaidSkillMotionTiming.FatalFirst - .05f, 1f, 1.1f, duration: .22f),
                    Fx("bk_fatal_slash2", RaidSkillMotionTiming.FatalSecond - .05f, 1f, 1.1f, duration: .25f),
                    Fx("bk_fatal_cross", RaidSkillMotionTiming.FatalFinish - .05f, 1.2f, 1.35f, duration: .4f),
                    Fx("bk_fatal_hit", RaidSkillMotionTiming.FatalFinish - .05f, 1.2f, 1.35f, duration: .4f)
                }
            };
            all[(int)SkillId.BloodRiven] = new SkillDef
            {
                Id = SkillId.BloodRiven,
                Key = "awaken2",
                Name = "블러드 리븐",
                Group = "블러드 이블 (2차 각성)",
                Slot = "H",
                Clip = "sk_awaken2",
                Icon = "awaken2",
                Kind = SkillKind.Awakening,
                Tier = 2,
                Cooldown = 170f, /* original BloodRiven.skl 170000 (was 30) */
                Lock = 1.8f,
                Duration = 2.25f,
                Mp = 60f,
                Invulnerable = 1.9f,
                //  bloodrivenjump.ani starts at 1.69 s, its frame 5 at 190 ms: 300 px over [1.69, 1.88] of the body clock.
                //  (Was the Dawn value 2 units = 97 px over .55 s.)
                Lunges = new[]
                {
                    new RaidLungeStage(1.69f, 300f / .19f, 0f, true, RaidLungeStage.BackElse, 1.88f) { AltSpeedPx = 150f / .19f }
                },
                BodyFx = "bk_riven_body",
                BodyFrom = .4f,
                BodyUntil = 1.15f, // v138 dash = the PC jump ANI (1.69 s, 0.55 s); distance 2 units = the Dawn value (the engine moves it: assumption)
                Description = "2차 각성기. 피구름에 휩싸여 혈마인으로 변신한 뒤 전방으로 돌격해 피의 폭발로 적을 초토화합니다.",
                Hits = new[] { new HitSpec
                {
                    Delay = .95f,
                    Shape = ZoneShape.Circle,
                    Radius = 1.3f,
                    Active = .1f,
                    Recovery = .02f,
                    Damage = 300f,
                    Follow = true,
                    Repeat = 2,
                    Interval = .15f
                },
                    Circle(1.15f, 2.6f, 3f, 1800f, .18f) },
                Fx = new[]
                {
                    Fx("bk_riven_cast", 0f, 0f, 1.35f, duration: .9f),
                    Fx("bk_riven_bottom", 1.15f, .8f, 1.7f, true, grounded: true, duration: 1.3f),
                    Fx("bk_riven", 1.15f, .8f, 1.8f, grounded: true, duration: 1f)
                }
            };

            // ----- 3차 각성 : 진(眞) 버서커 -----
            all[(int)SkillId.RampantMadness] = new SkillDef
            {
                Id = SkillId.RampantMadness,
                Key = "rampant",
                Name = "램펀트 매드니스",
                Group = "진(眞) 버서커 (3차 각성)",
                Slot = "G",
                Clip = "sk_rampant",
                Icon = "rampant",
                Kind = SkillKind.Active,
                Cooldown = 16f,
                Lock = 1.3f,
                Duration = 1.5f,
                Mp = 40f,
                //  attack speed. rampantmadnessattackc_body starts at .46 s: move 242 ms, stop 292 ms, move 472 ms, stop 532 ms.
                Lunges = new[]
                {
                    new RaidLungeStage(.702f, 400f, 1000f, false, RaidLungeStage.Always, .752f),
                    new RaidLungeStage(.932f, 400f, 1000f, false, RaidLungeStage.Always, .992f)
                },
                Description = "거대한 혈기 덩어리를 바닥에 내려쳐 부순 뒤, 부서진 덩어리를 전방으로 후려쳐 혈기 파편을 흩뿌립니다.",
                Hits = new[]
                {
                    Circle(RaidSkillMotionTiming.RampantSlam, 1.2f, 2f, 600f),
                    Box(RaidSkillMotionTiming.RampantSlash, 3f, new Vector2(3.5f, 1.4f), 900f)
                },
                Fx = new[]
                {
                    Fx("bk_rampant_swing", RaidSkillMotionTiming.RampantSlam - .18f, 1.2f, 1.4f, duration: .35f),
                    Fx("bk_rampant_stone", RaidSkillMotionTiming.RampantSlam, 1.2f, 1.4f, grounded: true, duration: .45f),
                    Fx("bk_rampant_end", RaidSkillMotionTiming.RampantSlash, 3f, 1.5f, grounded: true, duration: .9f)
                }
            };
            all[(int)SkillId.Destruction] = new SkillDef
            {
                Id = SkillId.Destruction,
                Key = "awaken3",
                Name = "혈귀극도 : 파멸",
                Group = "진(眞) 버서커 (3차 각성)",
                Slot = "J",
                Clip = "sk_awaken3",
                Icon = "awaken3",
                Kind = SkillKind.Awakening,
                Tier = 3,
                Cooldown = 270f, /* original ExtreamBlood.skl 270000 (was 45) */
                Lock = 6.6f,
                Duration = 6.7f,
                Mp = 80f,
                Invulnerable = 6.6f,
                BodyFx = "bk_destroy_body",
                BodyFrom = 0f,
                BodyUntil = 6.6f,
                Description = "3차(진) 각성기. 혈마인이 되어 적을 연속으로 베고 바닥에 처박은 뒤, 혈검을 뽑아 가르며 지면의 혈기를 폭발시켜 주위의 적을 파멸시킵니다.",
                Hits = new[]
                {
                    Multi(Box(.3f, 1.4f, new Vector2(1.8f, 1.1f), 400f, .08f), 4, .35f),
                    Circle(2f, 1.4f, 2f, 800f),
                    Circle(5.3f, 1f, 4.2f, 3000f, .2f)
                },
                Fx = new[] { Fx(
                    "bk_destroy_line",
                    .25f,
                    1.4f,
                    1.1f,
                    duration: .3f), Fx("bk_destroy_line", .6f, 1.4f, 1.1f, duration: .3f), Fx(
                        "bk_destroy_line",
                        .95f,
                        1.4f,
                        1.1f,
                        duration: .3f), Fx("bk_destroy_line", 1.3f, 1.4f, 1.1f, duration: .3f),
                    Fx(
                        "bk_destroy_dash",
                        .25f,
                        0f,
                        1.2f,
                        duration: .3f), Fx("bk_destroy_dash", .6f, 0f, 1.2f, duration: .3f), Fx(
                            "bk_destroy_dash",
                            .95f,
                            0f,
                            1.2f,
                            duration: .3f), Fx("bk_destroy_dash", 1.3f, 0f, 1.2f, duration: .3f),
                    Fx(
                        "bk_destroy_ground",
                        2f,
                        1f,
                        .7f,
                        true,
                        loop: 2.6f,
                        grounded: true), Fx("bk_destroy_trace", 4.1f, 1.4f, 1.3f, duration: 1.1f),
                    Fx(
                        "bk_extreme_pole",
                        5.2f,
                        -1.2f,
                        1.3f,
                        grounded: true,
                        duration: 1.1f), Fx(
                            "bk_extreme_pole",
                            5.25f,
                            1.2f,
                            1.3f,
                            grounded: true,
                            duration: 1.1f), Fx(
                                "bk_extreme_pole",
                                5.3f,
                                0f,
                                1.5f,
                                grounded: true,
                                duration: 1.1f), Fx("bk_extreme_wave", 5.3f, 1f, 2.3f, grounded: true, duration: 1.4f) }
            };
            MuseRules.FillSkills(all);
            CommonSkills(all);
            Reactions(all);
            RaidPcSkills.Apply(all); // v137 PC original lengths / attack boxes (RaidPcSkills.cs)
            var catalog = new System.Collections.Generic.List<SkillDef>(all);
            AddJobSkills(catalog);
            ApplyExtraTestJobSkills(catalog);
            ApplyRestoredDarkTemplarSkills(catalog);
            ApplyRestoredElementalistSkills(catalog);
            ApplyRestoredNenMasterSkills(catalog);
            ApplyNenDragonSourcePath(catalog); // 2026-12-10 광룡십삼장 caster path (RaidSimulation.NenEvolution.cs)
            ApplySourceRecovery(catalog);
            RaidNormalWave.Register(catalog);
            ApplyLateJobSkills(catalog); // 2026-12-01 ids appended after NormalWave (Elementalist Blink)
            RaidLeap.Register(catalog); // 2026-12-10 Berserker / Muse 도약 (ids 179 / 180, RaidLeap.cs)
            var jobBits = new System.Collections.Generic.Dictionary<CharacterJob, long>();

            for (int i = LegacySkillCount; i < catalog.Count; i++)
            {
                var skill = catalog[i];

                if (skill == null || (int)skill.Id != i || !skill.OwnerJob.HasValue || !MuseRules.ValidJob(skill.OwnerJob.Value))
                {
                    throw new System.InvalidOperationException("Invalid imported skill identity at " + i);
                }

                if (skill.InputIndex < 0)
                {
                    continue; // Source-only record or internal follow-up.
                }

                if (skill.InputIndex == (int)SkillId.Basic
                    || skill.InputIndex == (int)SkillId.Dash
                    || skill.InputIndex >= ProjectDawn.Combat.RaidInputValues.MaxSkillCount)
                {
                    throw new System.InvalidOperationException("Invalid Controls bit for " + skill.Key);
                }

                long bit = 1L << skill.InputIndex;
                jobBits.TryGetValue(skill.OwnerJob.Value, out long used);

                if ((used & bit) != 0)
                {
                    throw new System.InvalidOperationException("Duplicate Controls bit for " + skill.Key);
                }

                jobBits[skill.OwnerJob.Value] = used | bit;
            }

            return catalog.ToArray();
        }
    }
}

