#nullable disable
using System;
using System.Collections.Generic;
using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-10 Muse VP2 patterns (Research/muse-vp-patterns-20261210/SPEC.md, CONFUSION-BUSKING.md, vp-ani-dump.txt). Snapshot v112.
    //  드랍 더 비트 VP2 "무대를 뒤집어 놓으셨다": Start -> End (no Loop), a stage at the caster from the End body, 10 x 300 ms stage_attack hits
    //   that pull to the centre and confuse (status 15, static 12 / 13), party speed buff inside static 14, explosion on the last hit or the
    //   skill key re-pressed, 300 ms fade.
    //  사운드 오브 뮤즈 VP2 "오프닝 게스트": SummonSession body, a session (drum / guitar / keyboard) at 360 ms, its wave attack1 .3 + attack2
    //   7 x 320 ms .7; static 8 = 거리 공연 through the ordinary skill-use checks (MP, cool time), without the Busking body.
    //  스페셜 오프닝 VP2 "포토 타임": the camera flash at 450 ms, attack2 15 x 330 ms, no hold / blind; it follows the caster (round 2).
    //  [attraction] = CNAttractionForce (appendage type 0x50, id 0x425) put on the hit target by the hit handler 140792e60: it walks the target
    //   toward the attacking object at 120 px/s (x) / 30 px/s (depth), x 0.8 while both axes still move, until the object's state changes;
    //  the stage buff 0x955 is granted / removed on a 300 ms timer and is one appendage per stage object (two stages add up);
    //  the flash is given the caster as its target object (145b207c0, mode 3 145b20940) and the skill text says it follows the Muse.
    public partial class PlayerState
    {
        // the stage of 드랍 더 비트 VP2 (0 = none); UntilTick = end of the 300 ms fade; ExplodeTick 0 = not exploded yet
        public int MuseVpStageBornTick, MuseVpStageUntilTick, MuseVpStageExplodeTick, MuseVpStageHits, MuseVpStageRoom, MuseVpStageFacing,
            MuseVpStageSeq;
        public RaidVector MuseVpStagePos;
        public float MuseVpStageHitDamage, MuseVpStageFinishDamage, MuseVpStageSize;
        // the stage buff this player stands in (static 15 / 1000 = +10 % all speeds; 0 = outside every stage)
        public float MuseVpStageSpeed;
        // the session of 사운드 오브 뮤즈 VP2 (kind 0 drum / 1 guitar / 2 keyboard), drawn by the client
        public int MuseVpSessionKind, MuseVpSessionBornTick, MuseVpSessionUntilTick, MuseVpSessionRoom, MuseVpSessionFacing;
        public RaidVector MuseVpSessionPos;
        // the camera flash of 스페셜 오프닝 VP2 (drawn by the client; the hits are the cast's zones)
        public int MuseVpFlashBornTick, MuseVpFlashUntilTick, MuseVpFlashRoom, MuseVpFlashFacing;
        public RaidVector MuseVpFlashPos;
        // round 3 다 카포 VP2 "뮤직테라피": the equalizer zone object 0x681312f (0 = none), drawn by the client
        public int MuseVpEqBornTick, MuseVpEqUntilTick, MuseVpEqRoom, MuseVpEqFacing;
        public RaidVector MuseVpEqPos;
        // round 2: the players that hold this stage's buff appendage 0x955 (bit = index in Players) and the next 300 ms check
        public int MuseVpStageBuffMask, MuseVpStageBuffTick;
    }

    public sealed partial class NabelObjective
    {
        // CONFUSE (active status 15): shown and timed only -- no AI change (no monster AI reader found, CONFUSION-BUSKING.md Q1-3)
        public int MuseVpConfuseStartTick, MuseVpConfuseUntilTick;
        // round 2: CNAttractionForce from a stage hit -- the stage owner's player id + 1 (0 = none) and the stage state (2 start / 3 loop)
        public int MuseVpPullOwner, MuseVpPullState;
    }

    public partial class BossState
    {
        public int MuseVpConfuseStartTick, MuseVpConfuseUntilTick;
    }

    public static partial class MuseRules
    {
        // hit ordinals of the VP objects (beyond the cast's own hits): stage 100..109, explosion 110..113, camera flash 120..134
        public const int VpStageHit = 100, VpStageHits = 10, VpExplosionHit = 110, VpExplosionHits = 4, VpFlashHit = 120, VpFlashHits = 15;

        // dropthebeat body ANIs: start 60+60+120 = 240 ms, end 150+60+60+160 = 430 ms
        public const float DropTheBeatVp2Start = .24f, DropTheBeatVp2Length = .67f;
        // ampstart_00.ani 'StartMultiHit' f5 = 300 ms; stage_attack default 10 x 300 ms; ampstart length 840 ms (state 2: no re-input check)
        public const int StageFirstHitMs = 300, StageHitMs = 300, StageStartMs = 840, StageFadeMs = 300, StageExplosionMs = 1500;
        // finish default 4 x 100 ms (dropthebeat.skl, same as the base skill)
        public const int ExplosionHitMs = 100;
        // dropthebeat.skl static 12 (VP2 +5000 ms) / 13 (100) / 14 (VP2 +350 px) / 15 (100, read in 0.1 % units)
        public const int StageConfuseMs = 5000, StageConfuseChance = 100;
        public const float StageRadiusPx = 350f, StageSpeedBonus = 100f / 1000f;
        //  flag 1 = CNAttractionForce on the target unless it already has appendage 0x425; 145c3b870 stores 120 / 30 as the x / depth
        //  speeds, step 145c3a970 moves dt(ms) x speed x 0.001 px toward the attacker object + offset (0, 0), each axis x 0.8 while
        public const float StagePullXPxPerSec = 120f, StagePullYPxPerSec = 30f, StagePullBothAxes = .8f;
        public const int StageBuffCheckMs = 300;
        // ampstart / amploop / stageexplosion [ATTACK BOX] -375 -70 -50 750 140 250
        public const float StageHalfXPx = 375f, StageHalfYPx = 70f;

        // soundofmusesummonsession_body: 'SummonSession' f6 = 360 ms (0,0,50), 13 frames 900 ms; session at const 3 / 4 = (0, 40)
        public const float SoundOfMuseVp2Length = .9f, SessionAt = .36f, SessionDepthPx = 40f;
        // session bodies (all 'CreateSessionSoundWave' at f0): drum 3272 / guitar 3200 / keyboard 3212 ms
        public static readonly int[] SessionMs = { 3272, 3200, 3212 };
        // soundofmuseeffect_25.ani: first [ATTACK BOX] frame 60 ms, 'SetDefaultAttackInfo' 540 ms; the wave is created at session + (0, 1, 50)
        public const float WaveFirstBox = .06f, WaveSecondInfo = .54f, WaveDepthPx = 1f;
        // [ATTACK BOX] -375 -90 -100 750 180 300
        public const float WaveHalfXPx = 375f, WaveHalfYPx = 90f;

        // specialopeningsolobody_04 'create Special Opening Light Effect' f7 = 450 ms; flash attack2 default 15 x 330 ms;
        //  specialopeningcameraflash_00.ani [ATTACK BOX] -360 -100 -150 720 200 500 on every frame; the flash is created at caster + (0, 1)
        public const float FlashAt = .45f, FlashInterval = .33f, FlashDepthPx = 1f, FlashHalfXPx = 360f, FlashHalfYPx = 100f;

        const float K = RaidPcSkills.HitScale;

        // .atk reactions of the VP objects
        static readonly HitSpec StageReaction = new HitSpec { Reaction = HitReaction.Damage, Push = 80f, Lift = 100f };     // dropthebeatstagemultihit.atk
        static readonly HitSpec ExplosionReaction = new HitSpec { Reaction = HitReaction.Down, Push = 110f, Lift = 280f };  // dropthebeatstageexplosion.atk
        static readonly HitSpec FlashReaction = new HitSpec { Reaction = HitReaction.Damage, Push = 90f, Lift = 150f };     // specialopeningcameraflash.atk

        public static HitSpec VpHitReaction(int skill, int hitIndex)
        {
            if (skill == (int)SkillId.MuseDropTheBeat && hitIndex >= VpStageHit && hitIndex < VpStageHit + VpStageHits)
            {
                return StageReaction;
            }

            if (skill == (int)SkillId.MuseDropTheBeat && hitIndex >= VpExplosionHit && hitIndex < VpExplosionHit + VpExplosionHits)
            {
                return ExplosionReaction;
            }

            return skill == (int)SkillId.MuseSpecialOpening && hitIndex >= VpFlashHit && hitIndex < VpFlashHit + VpFlashHits ? FlashReaction : null;
        }

        public static bool IsStageHit(AttackZone z) =>
            z != null && z.FromPlayer && z.Skill == (int)SkillId.MuseDropTheBeat && z.HitIndex >= VpStageHit && z.HitIndex < VpStageHit + VpStageHits;

        static readonly Dictionary<int, SkillDef> VpVariants = new Dictionary<int, SkillDef>();

        // 2026-12-10 round 2 빛의 변주 (variationoflight.skl, skl-brief-others.txt): static 2 = the light's time, 5000 ms = the base
        //  [multi hit] attack2 default 13 x 384 ms, the finish (explosion) when it ends.
        //  VP1 시즌 그리팅: [damage group] vp1 attack1 0.3 / attack2 0.2 / finish 0.5, [multi hit] attack2 default 26 384, static 2 +5000
        //   ("빛 지속 시간 5초 증가, 다단히트 수 2배, 총합 공격력은 동일") -> 26 hits of half the damage, the finish 13 x 384 ms later.
        //  VP2 간주 점프: [damage group] vp2 attack1 0.3 / finish 0.7, no multi hit, static 2 -4400 = 600 ms ("빛이 굴절된 직후 폭발함")
        //   -> the finish 600 ms after the light starts.
        //  Not built (SPEC chapter 9): VP1 hold 5 s ([hold chain data] 5000, static 9), the 빛무리 party buff (static 7 / 6 / 8: super
        //  armor + 회피율 20 % for 10 s), the prism leaving at once (static 4 5000 -> 0), the base's key re-press explosion (static 3).
        public const float VariationVp2LightMs = 600f, VariationVp1MoreLightMs = 5000f, VariationAttack2AtMs = 100f;

        // 2026-12-10 round 3 다 카포 VP1 기분파 (dacapo.skl [damage group] vp1: attack1 1, [multi hit] attack1 code 5 80; "이퀄라이저 전진
        //  공격 후 스킬이 종료됨, 총합 공격력은 동일"): the whole cast total on attack1, no attack2. Engine: use 1413dfd3a sends static 6
        //  const 2 = 70 ms, 1413e8d50) -- the base cast here is one area, not the original's row of equalizer objects.
        static SkillDef daCapoVp1;

        static SkillDef DaCapoVp1Variant(SkillDef def)
        {
            lock (VpVariants)
            {
                if (daCapoVp1 == null)
                {
                    var d = def.Copy();
                    var a1 = def.Hits[0].Copy();
                    float total = 0f;

                    foreach (var h in def.Hits)
                    {
                        total += h.Damage * Math.Max(1, h.Repeat);
                    }

                    a1.Damage = total / Math.Max(1, a1.Repeat);
                    d.Hits = new[] { a1 };
                    daCapoVp1 = d;
                }

                return daCapoVp1;
            }
        }

        //  use 1413dfbe0: static 7 -> state 2 = body ANI 0x6b DacapoEquipEqualizer_Body (19 x 60 ms; f0 AR_VO_DA_CAPO_VP2_01),
        //  marker 'equip equalizer' f3 = 180 ms at (300, 10, 0) -> 1413e8d78 creates DaCapoEquippedEqualizer 0x681312f there with no
        //  AttackBox.ani f0 [-260, -60, -51, 520, 120, 251]; vp2 [damage group] attack1 1, [multi hit] default 10 x 300 ms
        //  ("3초 동안 다단히트 10회, 총합 공격력은 동일"); proc: Front_29 / Back_29 every const 17 = 500 ms, first at once (1413f2efd).
        //  The first hit at the object's creation: the same reading as the camera flash. Not built: the hold (static 8 -> the byte
        public const float DaCapoVp2Length = 1.14f, EqAt = .18f, EqInterval = .3f, EqForwardPx = 300f, EqDepthPx = 10f, EqHalfXPx = 260f,
            EqHalfYPx = 60f, EqEffectEveryMs = 500f;
        public const int VpEqHits = 10;
        static readonly SkillDef[] VariationVariants = new SkillDef[3];

        static SkillDef VariationVariant(SkillDef def, int vp)
        {
            lock (VpVariants)
            {
                if (VariationVariants[vp] != null)
                {
                    return VariationVariants[vp];
                }

                var d = def.Copy();
                HitSpec a1 = def.Hits[0].Copy(), a2 = def.Hits[1].Copy(), fin = def.Hits[2].Copy();

                if (vp == 1)
                {
                    a2.Damage *= .5f;
                    fin.Delay += VariationVp1MoreLightMs / 1000f; // state 4 lasts static 2 (144ef67d5), VP1 static 2 +5000
                    a2.Repeat *= 2;
                    d.Hits = new[] { a1, a2, fin };
                }
                else
                {
                    float total = a1.Damage * Math.Max(1, a1.Repeat) + a2.Damage * Math.Max(1, a2.Repeat) + fin.Damage * Math.Max(1, fin.Repeat);
                    a1.Damage = total * .3f / Math.Max(1, a1.Repeat);
                    fin.Damage = total * .7f / Math.Max(1, fin.Repeat);
                    // state 4 starts const 6 = 100 ms before attack2 would be enabled (144ef672d) and lasts static 2 (144ef67d5)
                    fin.Delay = a2.Delay - VariationAttack2AtMs / 1000f + VariationVp2LightMs / 1000f;
                    d.Hits = new[] { a1, fin };
                }

                return VariationVariants[vp] = d;
            }
        }

        // the VP2 pattern variant of a Muse skill (SkillBook.For); other skills / VPs return the base definition
        internal static SkillDef VpVariant(SkillDef def, int vp)
        {
            if (def != null && def.Id == SkillId.MuseVariationOfLight && (vp == 1 || vp == 2) && def.Hits != null && def.Hits.Length == 3)
            {
                return VariationVariant(def, vp);
            }

            if (def != null && def.Id == SkillId.MuseDaCapo && vp == 1 && def.Hits != null && def.Hits.Length == 2)
            {
                return DaCapoVp1Variant(def);
            }

            if (def == null || vp != 2
                || def.Id != SkillId.MuseDropTheBeat && def.Id != SkillId.MuseSoundOfMuse && def.Id != SkillId.MuseSpecialOpening
                && def.Id != SkillId.MuseDaCapo)
            {
                return def;
            }

            lock (VpVariants)
            {
                if (VpVariants.TryGetValue((int)def.Id, out var cached))
                {
                    return cached;
                }

                var d = def.Copy();
                d.Key = def.Key + "_vp2";
                float total = 0f;

                foreach (var h in def.Hits)
                {
                    total += h.Damage * Math.Max(1, h.Repeat);
                }

                if (def.Id == SkillId.MuseDropTheBeat)
                {
                    d.Duration = d.Lock = DropTheBeatVp2Length;
                    d.Hits = new HitSpec[0]; // the stage and its explosion hit (RaidSimulation.StartMuseStage)
                }
                else if (def.Id == SkillId.MuseDaCapo)
                {
                    d.Duration = d.Lock = DaCapoVp2Length;
                    var h = def.Hits[0].Copy();
                    h.Delay = EqAt;
                    h.Repeat = VpEqHits;
                    h.Interval = EqInterval;
                    h.Follow = false;
                    h.Offset = new RaidVector(EqForwardPx * K / RaidPcSkills.PxX, -EqDepthPx * K / RaidPcSkills.PxY);
                    h.Half = new RaidVector(EqHalfXPx * K / RaidPcSkills.PxX, EqHalfYPx * K / RaidPcSkills.PxY);
                    h.Damage = total / VpEqHits; // vp2 [damage group] attack1 1 over [multi hit] default 10
                    d.Hits = new[] { h };
                }
                else if (def.Id == SkillId.MuseSoundOfMuse)
                {
                    d.Duration = d.Lock = SoundOfMuseVp2Length;
                    var offset = new RaidVector(0f, -(SessionDepthPx + WaveDepthPx) * K / RaidPcSkills.PxY);
                    var half = new RaidVector(WaveHalfXPx * K / RaidPcSkills.PxX, WaveHalfYPx * K / RaidPcSkills.PxY);
                    var h0 = def.Hits[0].Copy();
                    h0.Delay = SessionAt + WaveFirstBox;
                    h0.Repeat = 1;
                    h0.Interval = 0f;
                    h0.Offset = offset;
                    h0.Half = half;
                    h0.Damage = total * .3f; // vp2 [damage group] attack1 0.3
                    var h1 = def.Hits[def.Hits.Length - 1].Copy();
                    h1.Delay = SessionAt + WaveSecondInfo;
                    h1.Repeat = 7;
                    h1.Interval = .32f;
                    h1.Offset = offset;
                    h1.Half = half;
                    h1.Damage = total * .7f / 7f; // attack2 0.7, multi hit default 7 x 320 ms
                    d.Hits = new[] { h0, h1 };
                }
                else
                {
                    var h = def.Hits[0].Copy();
                    h.Delay = FlashAt;
                    h.Repeat = VpFlashHits;
                    h.Interval = FlashInterval;
                    h.Offset = new RaidVector(0f, -FlashDepthPx * K / RaidPcSkills.PxY);
                    h.Half = new RaidVector(FlashHalfXPx * K / RaidPcSkills.PxX, FlashHalfYPx * K / RaidPcSkills.PxY);
                    //  the skill text: "플래시는 5초 동안 유지되며 뮤즈를 따라다님" -> the hits stay on the caster
                    h.Follow = true;
                    h.Damage = total / VpFlashHits; // vp2 [damage group] base attack attack2 1, multi hit 15: the cast total over 15 hits
                    d.Hits = new[] { h };
                    d.HitIndexBase = VpFlashHit;
                }

                if (def.Fx != null && def.Fx.Length > 0)
                {
                    var c = def.Fx[0];
                    d.Fx = (FxCue[])def.Fx.Clone();
                    d.Fx[0] = new FxCue
                    {
                        Effect = c.Effect,
                        Delay = c.Delay,
                        Scale = c.Scale,
                        Alpha = c.Alpha,
                        Loop = c.Loop,
                        Duration = d.Duration,
                        Offset = c.Offset,
                        Behind = c.Behind,
                        Grounded = c.Grounded
                    };
                }

                VpVariants[(int)def.Id] = d;
                return d;
            }
        }
    }

    public partial class RaidSimulation
    {
        const float MuseK = RaidPcSkills.HitScale;

        static int MuseMs(float ms) => RaidSetEffects.Ticks((int)Math.Round(ms));

        public bool MuseStageAlive(PlayerState p) => p.MuseVpStageUntilTick > TickIndex && TickIndex >= p.MuseVpStageBornTick;

        public bool MuseStageActive(PlayerState p) => MuseStageAlive(p) && p.MuseVpStageExplodeTick == 0;

        public int MuseStageState(PlayerState p) => !MuseStageAlive(p) ? 0 : p.MuseVpStageExplodeTick != 0 ? 4
            : TickIndex < p.MuseVpStageBornTick + MuseMs(MuseRules.StageStartMs) ? 2 : 3;

        public bool MuseConfused(NabelObjective o) => o != null && o.MuseVpConfuseUntilTick > TickIndex;

        public bool MuseConfused(BossState b) => b != null && b.MuseVpConfuseUntilTick > TickIndex;

        // the tick of stage hit n (0..9) on the stage's own clock
        public static int MuseStageHitTick(PlayerState p, int n) => p.MuseVpStageBornTick + MuseMs(MuseRules.StageFirstHitMs + MuseRules.StageHitMs * n);

        // after the cast's zones (TrySkill): the VP2 objects that come from the cast
        void StartMuseVp(PlayerState p, SkillId skill, SkillDef def, VpEffect vp, float multiplier)
        {
            if (p.Job != CharacterJob.Muse || RaidVpEffects.Choice(p, skill) != 2)
            {
                return;
            }

            float rate = Math.Max(.01f, p.ActionRate);

            if (skill == SkillId.MuseDropTheBeat)
            {
                var baseDef = SkillBook.Get(SkillId.MuseDropTheBeat);
                float stageTotal = baseDef.Hits[0].Damage * Math.Max(1, baseDef.Hits[0].Repeat);
                var finish = baseDef.Hits[baseDef.Hits.Length - 1];
                p.MuseVpStageBornTick = TickIndex + MuseMs(MuseRules.DropTheBeatVp2Start * 1000f / rate);
                p.MuseVpStageUntilTick = MuseStageHitTick(p, MuseRules.VpStageHits - 1) + MuseMs(MuseRules.StageFadeMs);
                p.MuseVpStageExplodeTick = 0;
                p.MuseVpStageHits = 0;
                p.MuseVpStageRoom = p.RoomId;
                p.MuseVpStageFacing = p.Facing < 0 ? -1 : 1;
                p.MuseVpStagePos = p.Position;
                p.MuseVpStageSeq = p.ActionSequence;
                // vp2 [damage group] stage_attack 0.15 ([multi hit] default 10 x 300) + finish 0.85 (4 x 100) = the base attack1 / finish
                //  shares. The tooltip's 'damage 2' / 'multihit count 2' are indices into [attack list] attack1 finish stage_attack, not
                //  a level-info column (SPEC 9.2). A multi hit shares its attack's weight: the project's standing damage rule.
                p.MuseVpStageHitDamage = stageTotal / MuseRules.VpStageHits * multiplier;
                p.MuseVpStageFinishDamage = finish.Damage * multiplier;
                p.MuseVpStageSize = MuseRules.RangeMultiplier(p, TickIndex) * vp.Range * SetRange(p);
                p.MuseVpStageBuffMask = 0;
                p.MuseVpStageBuffTick = p.MuseVpStageBornTick;
                return;
            }

            if (skill == SkillId.MuseSoundOfMuse)
            {
                // EpisodeOfHarmony session pick (140e0df70): the project has no session state cells -> one of the three, uniform; deterministic
                uint r = (uint)(TickIndex + 7) * 2654435761u ^ (uint)(p.Id + 3) * 40503u ^ (uint)p.ActionSequence * 2246822519u;
                int kind = (int)((r >> 7) % 3u);
                p.MuseVpSessionKind = kind;
                p.MuseVpSessionBornTick = TickIndex + MuseMs(MuseRules.SessionAt * 1000f / rate);
                p.MuseVpSessionUntilTick = p.MuseVpSessionBornTick + MuseMs(MuseRules.SessionMs[kind]);
                p.MuseVpSessionRoom = p.RoomId;
                p.MuseVpSessionFacing = p.Facing < 0 ? -1 : 1;
                p.MuseVpSessionPos = p.Position + new Vector2(0f, -MuseRules.SessionDepthPx * MuseK / RaidPcSkills.PxY);
                MuseAutoBusking(p, skill);
                return;
            }

            if (skill == SkillId.MuseDaCapo)
            {
                int face = p.Facing < 0 ? -1 : 1;
                p.MuseVpEqBornTick = TickIndex + MuseMs(MuseRules.EqAt * 1000f / rate);
                p.MuseVpEqUntilTick = p.MuseVpEqBornTick + MuseMs(MuseRules.VpEqHits * MuseRules.EqInterval * 1000f / rate);
                p.MuseVpEqRoom = p.RoomId;
                p.MuseVpEqFacing = face;
                p.MuseVpEqPos = p.Position + new Vector2(face * MuseRules.EqForwardPx * MuseK / RaidPcSkills.PxX,
                    -MuseRules.EqDepthPx * MuseK / RaidPcSkills.PxY);
                return;
            }

            if (skill == SkillId.MuseSpecialOpening)
            {
                p.MuseVpFlashBornTick = TickIndex + MuseMs(MuseRules.FlashAt * 1000f / rate);
                p.MuseVpFlashUntilTick = p.MuseVpFlashBornTick + MuseMs((MuseRules.VpFlashHits - 1) * MuseRules.FlashInterval * 1000f / rate) + 1;
                p.MuseVpFlashRoom = p.RoomId;
                p.MuseVpFlashFacing = p.Facing < 0 ? -1 : 1;
                p.MuseVpFlashPos = p.Position + new Vector2(0f, -MuseRules.FlashDepthPx * MuseK / RaidPcSkills.PxY);
            }
        }

        //  minus the key-input check; the Muse body does not change to the Busking motion. The hits it creates (1413e35a0) are 미확인:
        //  the manual Busking hits at the caster stand for them.
        bool MuseAutoBusking(PlayerState p, SkillId from)
        {
            const SkillId busking = SkillId.MuseStreetPerformance;
            int index = (int)busking;

            if (!SkillBook.CanUse(p.Job, busking))
            {
                return false;
            }

            var def = SkillBook.ForUnscaled(p, busking);
            var vp = RaidVpEffects.Of(p, busking);

            if (!VpCanCast(p, index, vp) || p.Mp < RaidPieceEffects.MpCost(p, def.Mp))
            {
                return false;
            }

            VpSpendCooldown(p, index, vp, def.Cooldown * RaidBerserkerBuffs.CooldownMul(p, busking) * RaidSetEffects.SkillCooldownRate(p, def));
            PieceSpendMp(p, def);
            float multiplier = CastDamageMultiplier(p, busking, def, vp);
            int hitIndex = 0;
            int seq = -1 - TickIndex;

            foreach (var hit in def.Hits)
            {
                for (int n = 0; n < Math.Max(1, hit.Repeat); n++)
                {
                    var offset = new Vector2(hit.Offset.x * p.Facing, hit.Offset.y);
                    AddZone(new AttackZone
                    {
                        FromPlayer = true,
                        RoomId = p.RoomId,
                        OwnerId = p.Id,
                        Skill = index,
                        SourceAction = seq,
                        HitIndex = hitIndex++,
                        Tag = def.Name,
                        Center = p.Position + offset,
                        Offset = offset,
                        Facing = p.Facing,
                        HalfSize = hit.Half * MuseRules.RangeMultiplier(p, TickIndex) * vp.Range * SetRange(p),
                        Radius = hit.Radius * MuseRules.RangeMultiplier(p, TickIndex) * vp.Range * SetRange(p),
                        Shape = hit.Shape,
                        Telegraph = hit.Telegraph,
                        ActiveTime = hit.Active,
                        Recovery = hit.Recovery,
                        Damage = hit.Damage * multiplier,
                        PlaybackRate = 1f,
                        Age = -(hit.Delay + n * hit.Interval),
                        BoxEntry = -1
                    });
                }
            }

            Emit("MuseAutoBusking", p.Position, (int)from, p.Id);
            Events[Events.Count - 1].Facing = p.Facing;
            return true;
        }

        // re-press of the skill key while the stage loops (state 3: after ampstart_00, 840 ms) -> state 4 at once
        bool TryMuseStageRepress(PlayerState p, SkillId skill)
        {
            if (p.Job != CharacterJob.Muse || skill != SkillId.MuseDropTheBeat || !MuseStageActive(p)
                || TickIndex < p.MuseVpStageBornTick + MuseMs(MuseRules.StageStartMs))
            {
                return false;
            }

            ExplodeMuseStage(p, 1);
            return true;
        }

        // once per tick (before the zones resolve): stage hits / explosion / party buff for every Muse stage
        void UpdateMuseVp()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                Players[i].MuseVpStageSpeed = 0f;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                TickMuseStage(Players[i]);
                TickMuseFlash(Players[i]);
            }

            TickMuseStagePulls();
        }

        // the camera flash keeps the caster as its target object: its point follows the caster while both are in the flash's room
        void TickMuseFlash(PlayerState p)
        {
            if (p.MuseVpFlashUntilTick > TickIndex && TickIndex >= p.MuseVpFlashBornTick && p.RoomId == p.MuseVpFlashRoom && p.Hp > 0
                && !p.Departed)
            {
                p.MuseVpFlashPos = p.Position + new Vector2(0f, -MuseRules.FlashDepthPx * MuseK / RaidPcSkills.PxY);
            }
        }

        // CNAttractionForce step 145c3a970 for every mob a stage hit attached it to
        void TickMuseStagePulls()
        {
            float sx = MuseRules.StagePullXPxPerSec * MuseK / RaidPcSkills.PxX * FixedStep,
                sy = MuseRules.StagePullYPxPerSec * MuseK / RaidPcSkills.PxY * FixedStep;

            foreach (var o in NabelObjectives)
            {
                if (o.MuseVpPullOwner == 0)
                {
                    continue;
                }

                PlayerState p = null;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Id == o.MuseVpPullOwner - 1)
                    {
                        p = Players[i];
                    }
                }

                // 145c37740: the source object's state is no longer the stored one (or the object is gone) -> the appendage ends
                if (p == null || !o.Active || o.Hp <= 0f || o.RoomId != p.MuseVpStageRoom || MuseStageState(p) != o.MuseVpPullState)
                {
                    o.MuseVpPullOwner = 0;
                    o.MuseVpPullState = 0;
                    continue;
                }

                var d = p.MuseVpStagePos - o.Position;
                bool mx = Math.Abs(d.x) > 1e-5f, my = Math.Abs(d.y) > 1e-5f;
                float k = mx && my ? MuseRules.StagePullBothAxes : 1f;
                o.Position += new Vector2(mx ? Mathf.Clamp(d.x, -sx * k, sx * k) : 0f, my ? Mathf.Clamp(d.y, -sy * k, sy * k) : 0f);
            }
        }

        void TickMuseStage(PlayerState p)
        {
            if (p.MuseVpStageUntilTick == 0)
            {
                return;
            }

            if (p.Hp <= 0 || p.Departed || TickIndex >= p.MuseVpStageUntilTick)
            {
                p.MuseVpStageUntilTick = 0;
                p.MuseVpStageBuffMask = 0;
                return;
            }

            if (TickIndex < p.MuseVpStageBornTick || p.MuseVpStageExplodeTick != 0)
            {
                return;
            }

            while (p.MuseVpStageHits < MuseRules.VpStageHits && TickIndex >= MuseStageHitTick(p, p.MuseVpStageHits))
            {
                AddMuseStageZone(p, MuseRules.VpStageHit + p.MuseVpStageHits, 0f, p.MuseVpStageHitDamage, .1f);
                p.MuseVpStageHits++;
            }

            if (p.MuseVpStageHits >= MuseRules.VpStageHits)
            {
                ExplodeMuseStage(p, 0);
                return;
            }

            // 1413df0d0 (states 2 / 3) on the record timer (300 ms, first check at once): a party member farther than static 14 px that
            if (TickIndex >= p.MuseVpStageBuffTick)
            {
                p.MuseVpStageBuffTick += MuseMs(MuseRules.StageBuffCheckMs);

                for (int i = 0; i < Players.Count && i < 31; i++)
                {
                    var t = Players[i];
                    bool here = t.Hp > 0 && !t.Departed && t.RoomId == p.MuseVpStageRoom;
                    float dx = (t.Position.x - p.MuseVpStagePos.x) * RaidPcSkills.PxX / MuseK;
                    float dy = (t.Position.y - p.MuseVpStagePos.y) * RaidPcSkills.PxY / MuseK;
                    bool inside = here && dx * dx + dy * dy <= MuseRules.StageRadiusPx * MuseRules.StageRadiusPx;

                    if (inside)
                    {
                        p.MuseVpStageBuffMask |= 1 << i;
                    }
                    else
                    {
                        p.MuseVpStageBuffMask &= ~(1 << i); // another room / dead: 프로젝트 규칙 (the original only tests the distance)
                    }
                }
            }

            // one appendage per stage object: stat 0xa / 0xb / 0xc += static 15 each, so two Muses' stages add up
            for (int i = 0; i < Players.Count && i < 31; i++)
            {
                if ((p.MuseVpStageBuffMask & 1 << i) != 0)
                {
                    Players[i].MuseVpStageSpeed += MuseRules.StageSpeedBonus;
                }
            }
        }

        void AddMuseStageZone(PlayerState p, int hitIndex, float delay, float damage, float active)
        {
            var half = new Vector2(MuseRules.StageHalfXPx * MuseK / RaidPcSkills.PxX, MuseRules.StageHalfYPx * MuseK / RaidPcSkills.PxY)
                * p.MuseVpStageSize;
            AddZone(new AttackZone
            {
                FromPlayer = true,
                RoomId = p.MuseVpStageRoom,
                OwnerId = p.Id,
                Skill = (int)SkillId.MuseDropTheBeat,
                SourceAction = p.MuseVpStageSeq,
                HitIndex = hitIndex,
                Tag = "드랍 더 비트",
                Center = p.MuseVpStagePos,
                Offset = Vector2.zero,
                Facing = p.MuseVpStageFacing,
                HalfSize = half,
                Shape = ZoneShape.Box,
                Age = -delay,
                ActiveTime = active,
                Recovery = 0f,
                Damage = damage,
                PlaybackRate = 1f,
                BoxEntry = -1
            });
        }

        // state 4: StageExplosion (0x6813105) at the stage, finish 4 x 100 ms; the stage fades over 300 ms (0x12c)
        void ExplodeMuseStage(PlayerState p, int reason)
        {
            if (p.MuseVpStageExplodeTick != 0)
            {
                return;
            }

            p.MuseVpStageExplodeTick = TickIndex;
            p.MuseVpStageUntilTick = TickIndex + MuseMs(MuseRules.StageFadeMs);
            p.MuseVpStageBuffMask = 0; // "무대 위 파티원": no stage, no buff (the engine's removal at the object's end is 미확인)

            for (int n = 0; n < MuseRules.VpExplosionHits; n++)
            {
                AddMuseStageZone(p, MuseRules.VpExplosionHit + n, n * MuseRules.ExplosionHitMs / 1000f, p.MuseVpStageFinishDamage, .1f);
            }

            Emit("MuseStageExplode", p.MuseVpStagePos, reason, p.Id);
            var ev = Events[Events.Count - 1];
            ev.Facing = p.MuseVpStageFacing;
            ev.RoomId = p.MuseVpStageRoom;
        }

        //  the walk itself is TickMuseStagePulls. Elite mobs are not pulled: 프로젝트 규칙 (user 2026-11-12, pulls move ordinary mobs only).
        void MuseStagePull(NabelObjective o, AttackZone zone)
        {
            if (o.MuseVpPullOwner != 0 || NabelMobElite(o.Variant))
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int state = p.Id == zone.OwnerId ? MuseStageState(p) : 0;

                if (state == 2 || state == 3)
                {
                    o.MuseVpPullOwner = p.Id + 1;
                    o.MuseVpPullState = state;
                }
            }
        }

        // 1413f8aa0: stage_attack carries CONFUSE (type 15) with probability static 13 (100) for static 12 ms. The monster-side probability
        //  formula is 미확인, so only the proven 100 applies (every hit). An active confusion is refreshed (144b7d3d0), not stacked.
        void ApplyMuseConfuse(AttackZone zone, NabelObjective o)
        {
            if (!MuseRules.IsStageHit(zone) || MuseRules.StageConfuseChance < 100)
            {
                return;
            }

            bool fresh = o != null ? !MuseConfused(o) : !MuseConfused(Boss);
            int until = TickIndex + MuseMs(MuseRules.StageConfuseMs);

            if (o != null)
            {
                if (fresh)
                {
                    o.MuseVpConfuseStartTick = TickIndex;
                }

                o.MuseVpConfuseUntilTick = until;
            }
            else
            {
                if (fresh)
                {
                    Boss.MuseVpConfuseStartTick = TickIndex;
                }

                Boss.MuseVpConfuseUntilTick = until;
            }

            if (fresh)
            {
                var e = Emit2("StatusConfuse", o != null ? o.Position : Boss.Position, o != null ? o.Id : -1, -1);
                e.SourceId = zone.OwnerId;
                e.Skill = zone.Skill;
                e.RoomId = o != null ? o.RoomId : zone.RoomId;
            } // client: R_CONDITION_CONFUSE + Confuse_00.ani at head height
        }
    }
}
