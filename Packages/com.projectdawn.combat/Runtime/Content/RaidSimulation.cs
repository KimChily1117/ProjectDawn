#nullable disable

using System;

using System.Collections.Generic;

using System.Linq;

using Vector2 = ProjectDawn.Combat.RaidVector;

using Mathf = ProjectDawn.Combat.RaidMath;

#if UNITY_5_3_OR_NEWER

using UnityEngine;

#endif



namespace DnfRaidDemo

{

    // Indices into SkillBook.All. Basic and Dash keep their original slots 0 and 3.

    public enum SkillId

    {

        Basic, BloodSword, GoreCross, Dash, ExtremeOverkill, RagingFury, BloodyRave, OutrageBreak,

        BloodBoom, Bloodlust, Rage, BrutalCrusher, Frenzy, BloodRiven, BloodSnatch, RampantMadness,

        FatalBlood, Destruction, Berserk, CruelEngage, BloodScratch,

        // Retired prototype IDs stay reserved; old bindings cannot invoke a different skill.

        MusePerformance = 21, MusePowerSong = 22, MuseHealSong = 23,

        MuseHandRelax = 24, MuseEqualizer, MuseNightDream, MuseHotDebut,

        MuseEffectorPower, MuseCultureShock, MuseEffectorGroove, MuseStreetPerformance,

        MuseVivid, MuseLovelyTempo, MusePoppingSpectrum, MuseDaCapo, MusePowerForte,

        MuseSoundOfMuse, MuseOnTheStage, MuseDropTheBeat, MuseFanService, MuseDazzlingScene,

        MuseSpecialOpening, MuseVariationOfLight, MuseIntro, MuseDreamingTrilogy, MuseFinale, MuseEncore, MuseMainStar,

        // v137 swordman common skills from the PC data (RaidPcSkills / RaidSkills.CommonSkills)

        UpperSlash = 49, TripleSlash, HopSmash, VaneSlash, MoonlightSlash, Thrust, AshenFork, HardAttack, Khazan,

        TripleSlash2, TripleSlash3, // v138 the 2nd / 3rd slash of a Triple Slash chain (not slotted; cast by pressing Triple Slash again)
        NormalWave = 177, // Append after job-local skills and recovery actions; earlier save IDs stay stable.
        ElementalBlink = 178, // 2026-12-01 Elementalist Blink (live skill/mage/blink.skl, list index 423), added by ApplyLateJobSkills after NormalWave
        BerserkerLeap = 179, MuseLeap = 180 // 2026-12-10 도약 (skill/swordman|archer/jumppowerup.skl, list index 175), RaidLeap.cs

    }

    public enum EncounterMode
    {
        Ready, Fighting, Victory, Defeat
    }

    public enum ZoneShape
    {
        Circle, Box, Donut, Ellipse, Sector
    }



    [Serializable]

    public class PlayerCommand

    {

        public int PlayerId;

        public Vector2 Move;

        public bool Basic, Dash, Jump, Run, Revive, Potion, Guard, SpecialTap, TimingTap;
        public long TrainingOp; // 2026-12-09 수련의 방 소환 / 제거 / 초기화 with its settings (RaidSimulation.TrainingOp; button bit 30, the value rides in the skills field)
        public bool TrainingReset; // 2026-12-08 수련의 방: 쿨타임초기화 (RaidSimulation.Training.cs); button bit 30
        public int SquadMode; // 2026-12-02 squad bots: 0 keep, 1 attack mode, 2 follow mode (sets the party-wide mode; RaidSquadBots.cs, Buttons bits 28..29)
        public bool NabelMount; // 2026-11-21 round 15: Z next to a 전류 폭우 ridable (RaidSimulation.NabelWaterRide.cs)

        // One bit per SkillBook index for skills pressed this tick (Basic and Dash use their own fields).

        public long Skills;

        public int MuseNote;

        public bool CancelMusePerformance;

        // v71 Nabel battlefield board: teleport target (-1 none) and retreat-to-camp request.

        public int NabelTravel = -1;

        public bool NabelRetreat;

        public int RaidBuff; // 2026-11-20 raid buff window (backtick + 1..5): 0 none, 1..5 = buffBtn_0..4 (RaidSimulation.RaidBuffs.cs)

        public bool EquipmentCommand; // 2026-11-20 [장비 옵션 조작키] (구원의 이기 open, RaidSimulation.SetEffects.cs)

        public bool BakalEnter; // v72: party leader confirms entering the Bakal dungeon

        public bool SkillHold; // v138: the key of a hold skill (Hop Smash) is held this tick (level, not an edge)

        public int ElementPotentialSetting; // 0 preserves the setting, 1 enables upper magic, 2 disables it.
        public bool VpLoadout;
        public long VpPacked; // v137 skill VP choices, once per encounter (RaidVp)

        public PlayerCommand ShallowCopy() => (PlayerCommand)MemberwiseClone(); // 2026-11-20

        public static long Bit(SkillId skill)
        {
            return SkillBook.InputBit(skill);
        }

        public bool Pressed(SkillId skill)
        {
            return (Skills & Bit(skill)) != 0;
        }

    }



    [Serializable]

    public partial class PlayerState

    {

        public int Id;

        public CharacterJob Job;

        public int JumpPowerUntilTick, ShowtimeUntilTick;
        public bool ActionShowtime;
        public int MusePowerUntilTick, MuseSpeedUntilTick, MusePowerSource = -1, MuseSpeedSource = -1;

        public MusePerformanceState Muse = new MusePerformanceState();

        public MusePartyBuffState MuseBuffs = new MusePartyBuffState();

        public int[] MuseQueuedNotes = Array.Empty<int>();

        public int MuseQueuedNextTick;

        public int NabelClashDamageUntilTick;

        public string Name = "";

        public bool Disconnected, Departed;

        public int RoomId = 4, RoomChangedTick = -1000, NextChargeBurnTick;

        public float PhysicalAttack = 100f, EquipmentDefence;

        public float MoveSpeedScale = 1f, AttackSpeedScale = 1f, ActionRate = 1f;
        // 2026-11-30 cast speed: CastSpeedScale = 1 + equipment cast speed % (RaidPcLoadout.Apply); ActionCastScale = the latched factor
        //  on the current action's source casting phase (SkillBook.CastScaled), 1 = none
        public float CastSpeedScale = 1f, ActionCastScale = 1f;

        public Vector2 Position;

        public float Hp, MaxHp, Invulnerable, AttackTime, StunTime;

        // 2026-12-10 the part of Invulnerable that only comes from the project's .55 s after-hit immunity (DamagePlayer); the Anima
        //  ring's APPEND HITs ignore it (user "원작처럼": all three hits of a check land), every other source of Invulnerable still protects
        public float HitImmunity;

        public int PotionCharges = RaidSimulation.PotionStartCharges, NextPotionTick;

        public int Facing;

        public float[] Cooldowns = new float[SkillBook.Count];

        public float Mp, MaxMp, FrenzyTime, BerserkTime, LungeTime, LungeSpeed, LungeDelay;

        // v138: LungeDecel slows a lunge every tick (Triple Slash's decelerating step); TripleStep = slashes of the current Triple Slash chain

        public float LungeDecel;
        public int TripleStep;
        // 2026-12-11 the sideways key a staged move latched (1 forward, 0 none, -1 back; RaidPcSkills.cs RaidLungeStage.Latched)
        public int LungeKey;

        // v153 this tick's sideways input (-1 / 0 / 1), set before the skill presses are read: a chained slash may turn with it (not kept between ticks)

        public int InputTurn;

        // v138 Hop Smash (RaidSimulation.HopSmash.cs): 0 none / 1 ready (charging) / 2 jumping; charge 0..1; take-off x

        public int HopState;
        public float HopCharge, HopStartX;

        // v139 VP effects (RaidSimulation.Vp.cs): spent charges per skill, heal / miss watches, the speed buff's end tick

        public int VpBerserkerLink, VpBerserkerLinkSeq, VpBerserkerReplacedSeq, VpBerserkerHeldTicks;
        public int[] VpHealTargets = new int[6];
        public int[] ChargesUsed = new int[SkillBook.Count];
        public int VpHealSeq, VpHealCount, VpMissSeq, VpMissSkill, VpHits, VpSpeedUntil;

        // v140 카잔 (RaidPcLoadout): the caster's summon area -- live ticks [KazanStartTick, KazanUntilTick), centre KazanPos

        public int KazanStartTick, KazanUntilTick;
        public Vector2 KazanPos;

        // PC equipment round 2 (RaidPcLoadout): the chosen set (SetDef id) and weapon (PC .equ id) -- 0 = the job default; Apply stores the

        //  resolved ids, the equipment damage factor, the job damage stat (힘 / 지능) and the set tier flags (bit k = original [piece set

        //  ability] tier k on; the hook for the triggered set effects of a later task)

        public RaidPcLoadout.FarmEquipment FarmGear;
        public int EnhancedBackstepUntil;
        public int PcSetId, PcWeaponId, PcSetTiers;
        public float PcDamageFactor = 1f, PcMainStat;
        public float PcWeaponAttack, PcFinalDamage = 1f;
        public int BasicHitStep; // 2026-11-20 original-% damage: the loadout weapon attack / set final damage (RaidPcLoadout.AttackTerm)

        // 2026-11-20 set options (RaidSimulation.SetEffects.cs): proc trigger ready ticks (RaidSetEffects.ProcSlots), the 웨슬리 party buff

        //  (super armor / speed until), 구원의 이기 gauge / open / cool time, procs fired (logs)

        public int[] SetProcReady = new int[RaidSetEffects.ProcSlots];
        public int SetSuperArmorUntil, SetBuffUntil, SetProcCount;
        public float SetAttackSpeed, SetMoveSpeed;

        public int IkiGauge, IkiLastAbsorbTick, IkiOpenUntil, IkiReadyTick, IkiOpenCount;
        public float IkiAccum; // 2026-11-20 release accumulation (ap 403)

        // round 2: 자연의 수호자 spell objects (RaidSetEffects.ObjectSlots x ObjectStride ring), 11469 5-set 허리케인 buff / its cool time

        public float[] SetObjects = new float[RaidSetEffects.ObjectSlots * RaidSetEffects.ObjectStride];
        public int SetObjectNext, SetHurricaneUntil, SetHurricaneReady;
        // 2026-12-11 16205 칠흑의 정화 (RaidSimulation.HolyUnholy.cs): 0 정화 / 1 타락, command ready tick, next regen / shield tick, shield left
        public int HolyMode, HolyCmdReady, HolyRegenNext, HolyShieldNext;
        public float HolyShield;
        public int Cubes = -1; // 2026-12-11 무색 큐브 조각 carried (RaidSimulation.Cubes.cs; -1 = not tracked)
        public int ElEnchant = -1; // 2026-12-11 속성부여 weapon enchant element (0 fire .. 3 light, -1 none; server WeaponElementEnchant)
        public int SetSkillOwner; // 2026-12-11 the set whose skill state SetSkillI / SetSkillF hold (RaidSimulation.SetSkills.cs)
        public int[] SetSkillI = new int[RaidSetSkills.IntSlots];
        public float[] SetSkillF = new float[RaidSetSkills.FloatSlots];
        // 2026-11-21 element / status (RaidSimulation.Elements.cs; scalars only -- MemberwiseClone copies them, the codec serializes them): bracelet water grant / cool,
        //  11469 spell grant (element, end, per-element cool), freeze trigger cools, 16208 낙뢰 cool + live strike (tick -1 = none, position, room), freezes caused (logs)
        public int ElWaterUntil,
            ElBraceletReady,
            ElSpellKind = -1,
            ElSpellUntil,
            ElSpellReady0,
            ElSpellReady1,
            ElSpellReady2,
            ElSpellReady3,
            ElNecklaceReady,
            ElRingReady,
            ElBraceletHitReady,
            ElLightningReady,
            ElLightTick = -1,
            ElLightRoom,
            ElFreezes;
        public float ElLightX, ElLightY;

        // v141: FizzleSeq = the cast whose gated explosion did not happen (the client drops its effect); VpPinchTime = Blood Boom VP1's

        //  "20초 동안 혈십자 3단계로 고정" (seconds left)

        public int FizzleSeq;
        public float VpPinchTime;

        // Authoritative two-stage awakening state; included in checkpoints and server replay.

        public float OverkillTime, OverkillAge;

        public bool ActionOverkillFinish;

        // Physical skill leap clock is independent from presentation ActionElapsed/ActiveSkill.

        public float SkillLeapAge = -1f;
        public Vector2 OutrageOrigin, OutrageLanding;
        public int OutrageSequence;

        public SkillId SkillLeapKind;

        // Appearance code (see RaidLook). Presentation only; never read by combat.

        public string Look = "";

        public float DashTime;

        public Vector2 DashDirection;

        public float JumpHeight, JumpVelocity;

        public bool JumpSpeedGravity;

        // Action clocks are shared with v27 movement lock. Renderer-only pose holds must operate on clones.

        // Attack/cast admission still uses AttackTime; action recovery blocks ordinary movement.

        public SkillId ActiveSkill;

        public int ActionSequence, BasicComboStep, ActionFacing = 1;

        public bool ActionAirborne, ActionFrenzy, ActionDashAttack, Running;

        // v189 body motion for the original DAMAGE BOX lookup (RaidSimulation.PlayerMotion.cs): PlayerMotionKind, the cast it belongs to, its first tick

        public int Motion, MotionSeq, MotionStartTick;
        public bool Walking;
        // 2026-11-30 (snapshot v83) authoritative inputs of the 3D hurtbox: the cast skill and the landing frame window, set by the combat code
        //  itself so the presentation fields ActiveSkill / LandingTime never change a hit (SimulationChecks presentation_metadata_does_not_change_combat)
        public SkillId MotionSkill;
        public int MotionLandUntil;

        public float ActionElapsed, ActionDuration, LandingTime;

        // Display-only offset; excluded from authoritative snapshots and combat rules.

        public float ActionPresentationLead
        {
            get; set;
        }

        public NabelGuardState Guard = new NabelGuardState();

        // v137 skill VP (0 base, 1 / 2 intension1 / 2) by SkillId; set once per encounter from the player's loadout input (RaidVp)

        public int[] SkillVp = new int[SkillBook.Count];
        public bool VpLoaded;

        public PlayerState Clone()
        {
            var copy = (PlayerState)MemberwiseClone();
            copy.RestoredIceFenceHp = (float[])RestoredIceFenceHp.Clone();
            copy.RestoredHodorCooldowns = (int[])RestoredHodorCooldowns.Clone();
            copy.RestoredElementMarkUntil = (int[])RestoredElementMarkUntil.Clone();
            copy.Guard = Guard.Clone();
            copy.SkillVp = (int[])SkillVp.Clone();
            copy.Muse = Muse.Clone();
            copy.MuseBuffs = MuseBuffs.Clone();
            copy.MuseQueuedNotes = (int[])MuseQueuedNotes.Clone();
            copy.Cooldowns = (float[])Cooldowns.Clone();
            copy.ChargesUsed = (int[])ChargesUsed.Clone();
            copy.VpHealTargets = (int[])VpHealTargets.Clone();
            copy.SetProcReady = (int[])(SetProcReady ?? new int[RaidSetEffects.ProcSlots]).Clone();
            copy.PieceFx = (int[])(PieceFx ?? new int[RaidPieceEffects.Slots]).Clone(); // 2026-12-11
            copy.SetSkillI = (int[])(SetSkillI ?? new int[RaidSetSkills.IntSlots]).Clone();
            copy.SetSkillF = (float[])(SetSkillF ?? new float[RaidSetSkills.FloatSlots]).Clone();
            copy.SetObjects = (float[])(SetObjects ?? new float[RaidSetEffects.ObjectSlots * RaidSetEffects.ObjectStride]).Clone();
            return copy;
        }



    }



    [Serializable]

    public partial class BossState

    {

        public Vector2 Position;

        // 2026-12-11 enemy HP is an integer (snapshot v115, RaidHp): a hit's damage is rounded once where it is subtracted
        public long Hp, MaxHp;

        public float Stagger, StaggerTime, AttackTime;

        public int Phase;

        public string PatternName;

        public float TransitionTime;

        public int ActionSequence;

        public float ActionElapsed, ActionDuration;

        public BossState Clone()
        {
            var copy = (BossState)MemberwiseClone();
            return copy;
        }



    }



    [Serializable]

    public struct ZoneContact
    {
        public int Target, Count;
        public float NextAge;
    }

    public class AttackZone

    {

        public int Id, OwnerId, SourceAction, HitIndex;
        public bool IndependentAttack;
        public bool RestoredPalmLaunched;
        public int RestoredPalmVictim;
        public bool RestoredGate, RestoredLateScaffold;
        public int RestoredGateElementMask;
        public int ElementEvolution, ElementRuneMask;
        // 2026-11-30 round 7 The Gate: the cast made exactly one gate (engine gate index 0) -> crystal clock proven (snapshot v79)
        public bool RestoredSingleGate;
        // 2026-11-30 original 3D hit (RaidPlayerAttackBoxes): the generated [ATTACK BOX] entry of this hit (-1 = none: the 2D test stays) and
        //  the caster's height px at the cast (zones that do not follow the caster; snapshot v81)
        public int BoxEntry = -1;
        public float BoxHeightPx;
        // The Gate crystal (engine clock + fall, RaidSimulation.ElementGates.cs): gate index i in the packet order (-1 = not a crystal),
        //  start xy / start z px fixed at creation, current z px above the floor (presentation draws the fall from it)
        public int GateIndex = -1;
        public bool GateBorn;
        public Vector2 GateFrom;
        public float GateZ0, GateZ;
        public int RestoredAssimilate;
        public bool RestoredAirLantern;
        public float RestoredLanternHeightPx;
        public float RestoredAssimilatePower;
        public float RestoredChargeFraction;
        public bool RestoredElementPotential, RestoredThunderStrike;
        public bool RestoredSingleContact, RestoredProjectileSpent;
        public int RestoredDarkMode, RestoredDarkVariant, RestoredDarkAttackSchool;

        public float RestoredNenFlowerPower;
        public int RestoredNenFlowerBornTick, RestoredNenFlowerGradeTick;
        public int RestoredNenGrabVictim;
        public int PlainBasicStep; // 1..3 for ground swordman basic hits; 0 for other attacks.

        public int GuardCue;
        // 2026-12-06 12-player interfere (user decision 1): a per-party pattern object hits only its own party (-1 = everyone; snapshot v95)
        public int OnlyParty = -1;

        public int TargetId = -1;

        public int RoomId = 4;

        public Vector2 Center, HalfSize;

        public float Radius, InnerRadius, Age, Telegraph, ActiveTime, Recovery, Damage;

        // Heading in degrees. Anima cube_slash uses source-pixel space; Sector uses world XY.

        public float RotationDegrees;

        // Sector's full opening angle, independent of heading and radius.

        public float AngleDegrees;

        public float PlaybackRate = 1f;

        // v141 Blood Sword: the explosion only follows a thrust that reached an enemy (VP1 "적이 타격되지 않더라도 폭발" lifts it):

        //  checked once when the zone turns active, against the thrust box in front of its owner

        public bool Gate;
        public Vector2 GateOffset, GateHalf;

        public bool NoDown; // v139 VP "다운되지 않고 경직": a down reaction becomes a stagger

        public bool FromPlayer;

        public ZoneShape Shape;

        public string Tag;

        public Vector2 Velocity;

        public bool GroundOnly;

        //  with n > 0 skips a player whose height (JumpHeight / skill elevation x 65 px) is above n -- Anima's ring (spread_circle, 150)
        //  can be jumped over. 0 = no height condition (snapshot v108; RaidSimulation.JumpZ.cs)
        public float TargetMaxZPx;

        // Player skill zones: source skill, and owner-relative placement for zones that move with the caster.

        public int Skill = -1, Facing = 1;

        public bool Follow;

        public Vector2 Offset;

        public ZoneContact[] Contacts = Array.Empty<ZoneContact>();

        public AttackZone Clone()
        {
            var copy = (AttackZone)MemberwiseClone();

            if (Contacts.Length != 0)
            {
                copy.Contacts = (ZoneContact[])Contacts.Clone();
            }

            return copy;
        }



    }



    [Serializable]

    public class CombatEvent

    {

        public string Kind;

        public int RoomId = 4;

        public Vector2 Position;

        public float Value, Age;

        public int TargetId, SourceId = -1;

        public string FeedbackKey = "";

        // Immutable contact identity. Consumers must not infer a delayed hit from the actor's next action.

        public int Skill = -1, SourceAction, HitIndex, Facing = 1, Combo;

        public bool Frenzy;

        public float ActionTime;

        // Local renderer metadata only: the snapshot codec serializes fields,

        // not properties. An authoritative/deserialized event always starts false.

        public bool PresentationClock
        {
            get; set;
        }

        public CombatEvent Clone() => (CombatEvent)MemberwiseClone();



    }



    // Independent demo mechanics and tuning, not recovered DNF game source or protocol.

    // The host alone owns this state machine. Remote clients display its public snapshots.

    public partial class RaidSimulation

    {

        public const float FixedStep = 1f / 60f;

        public const float ParryGraceSeconds = .5f; // v131 user rule (2026-11-11): hit immunity after a successful parry

        public const float CollisionEpsilon = .0001f;

        public const float InputBufferSeconds = .35f;

        public const float JumpDodgeHeight = .35f;

        //  PROJECT RULE 11.01 / 23.05 fitted to y5wM7MB6TSA 22:55). Units: engine px (= the [ZPOS] / attack box height unit) / 65 per sim
        //  height unit (RaidPlayerAttackBoxes.JumpPx).
        //    damage / down states use is (미확인)), the same value as before within 0.1 %.
        //  Berserker (swordman.chr 430 / 95 / 50000): 665.6 px/s, 1425 px/s^2 -> apex 155.5 px, 0.934 s (57 ticks). The engine integrates
        //  exactly (trapezoid per ms, ENGINE-Q2): UpdateJump does the same for input jumps, so apex / air time match to the tick.
        public const float JumpEnginePx = 65f, JumpBaseGravityPx = 1500f;

        // Berserker plain jump (the default PlayerState job): editor checks and the client pose derive from these
        public const float JumpLaunchVelocity = 4000f * 430f / (2100f + .0121f * (50000f - 10000f)) / JumpEnginePx;

        public const float JumpGravity = JumpBaseGravityPx / JumpEnginePx;

        // v106 (user 2026-11-10: "mp가 너무 적어서 ... 스킬 쓸수있도록 올리자"): the pool holds one cast of every Berserker

        // skill (their costs add up to 487) and recovery keeps its old ratio to the pool (7 per 100 -> 35 per 500).

        public const float PlayerMaxMp = 500f;

        public const float MpRegen = 35f;

        // 2026-12-01 user ("최대 MP 비례 회복"): every job regenerates at the Berserker ratio, 35 per 500 = 7 % of max MP per second
        //  (project rule; the original per-minute regen + equipment MP / consumables are not modelled). Berserker / Muse (500) unchanged.
        public static float MpRegenFor(PlayerState p) => MpRegen * (p.MaxMp > 0f ? p.MaxMp / PlayerMaxMp : 1f);
        // 2026-12-01 user ("받는 피해 x0.67"): incoming damage rule 21/150 -> 14/150 of max HP per .atk %, applied once at the player hit
        public const float IncomingDamageScale = 14f / 21f;

        public const float FrenzyDamage = RaidBerserkerBuffs.Frenzy;   // v139 the PC values (RaidBerserkerBuffs)

        public const float BerserkDamage = RaidBerserkerBuffs.Reckless;

        public const float PlayerDamageScale = 1.5f;

        public const string StompTag = "지면 충격파 · 점프로 회피";

        public static bool IsStompZone(AttackZone zone) => zone != null && !zone.FromPlayer && zone.GroundOnly && zone.Tag == StompTag;

        // Ten temporary Remy charges per encounter. GameRoom adds inventory stock after the free supply.

        public const float PotionHealFraction = .3f, PotionManaFraction = .3f;

        public const int PotionStartCharges = 10;

        public const int PotionCooldownTicks = 600; // 레미의 반짝이는 손길 (item 2660671): [cool time] 10000

        // Demo client turns this on: 프렌지/폭주 start active like the in-game ON setting.

        public bool AutoBuffs;

        public bool PcLoadout; // v140 hosts (server raid start, offline client) put the job's original PC equipment numbers on every fighter (RaidPcLoadout)

        private static readonly int JumpBufferSlot = SkillBook.Count;

        public List<PlayerState> Players = new List<PlayerState>();

        public BossState Boss = new BossState();

        public List<AttackZone> Zones = new List<AttackZone>();

        public List<CombatEvent> Events = new List<CombatEvent>();

        public EncounterMode Mode;

        public float Elapsed, TimeLimit = RaidBalance.TimeLimitSeconds;

        public int TickIndex;

        public int ReviveCharges, WipeDeadlineTick;

        public bool PracticeInvulnerable;

        // Appearance per player id, copied into PlayerState.Look on every reset.

        public string[] Looks = new string[4];

        public CharacterJob[] Jobs = new CharacterJob[4];

        // PC equipment round 2: set / weapon per player id, copied into PlayerState.PcSetId / PcWeaponId on every reset (ConfigureLoadouts)

        public int[] PcSets = new int[4], PcWeapons = new int[4];



        public static readonly Vector2 PlayerHurtboxHalfSize = new Vector2(.24f, .17f);

        public static readonly Vector2 BossHurtboxHalfSize = RaidBossGeometry.Hurtbox(1);

        public Vector2 CurrentBossHurtboxHalfSize => IsTraining ? TrainingHurtHalf : IsErgon ? ErgonHurtHalf /* 2026-12-11 Stay.ani box (RaidSimulation.Ergon.cs) */ : IsNabel
            ? new Vector2(.85f, .7f)
            : InDragonBossRoom ? DragonHurtHalfSize : RaidBossGeometry.Hurtbox(Boss.Phase);

        private readonly int _playerCount;

        private readonly uint _initialSeed;

        private uint _random;

        private float _accumulator, _patternRemaining;

        private int _nextZoneId, _lastPattern = -1;

        private Dictionary<int, HashSet<int>> _hitTargets = new Dictionary<int, HashSet<int>>();

        private Dictionary<int, float[]> _inputBuffers = new Dictionary<int, float[]>();

        private Dictionary<int, float> _lastBasicTimes = new Dictionary<int, float>();

        private Dictionary<int, bool> _runBlocked = new Dictionary<int, bool>();

        private Dictionary<int, bool> _lastBasicFrenzy = new Dictionary<int, bool>();



        public RaidSimulation(int playerCount = 1, int seed = 42)

        {

            _playerCount = Mathf.Clamp(
                playerCount,
                1,
                InterfereRules.MaxSeats); // 2026-12-06 up to 12 seats only for an interfere roster (RaidSimulation.Interfere.cs); 1..4 unchanged
            if (_playerCount > 4)
            {
                Looks = new string[_playerCount];
                Jobs = new CharacterJob[_playerCount];
                PcSets = new int[_playerCount];
                PcWeapons = new int[_playerCount];
            }

            _initialSeed = seed == 0 ? 42u : unchecked((uint)seed);

            ResetState();

        }



        private void ResetState()

        {

            var worn = Players.ConvertAll(p => p.FarmGear);
            Players.Clear();

            _inputBuffers.Clear();

            _lastBasicTimes.Clear();

            _lastBasicFrenzy.Clear();

            _runBlocked.Clear();

            for (int i = 0; i < _playerCount; i++)

            {

                _inputBuffers[i] = new float[SkillBook.Count + 1];

                _lastBasicTimes[i] = float.NegativeInfinity;

                _lastBasicFrenzy[i] = false;

                _runBlocked[i] = false;

                var entryJob = Jobs != null && i < Jobs.Length ? Jobs[i] : CharacterJob.Berserker;
                float entryMana = RaidPcLoadout.BaseMana(entryJob);
                Players.Add(new PlayerState

                {

                    Id = i,
                    Job = entryJob,
                    Position = new Vector2(-4f, _playerCount == 1 ? 0f : (_playerCount == 2 ? (i == 0 ? -.8f : .8f) : (i - 1.5f) * .8f)),

                    Hp = 100f,
                    MaxHp = 100f,
                    Mp = entryMana,
                    MaxMp = entryMana,
                    Facing = 1,

                    Look = Looks != null && i < Looks.Length && Looks[i] != null ? Looks[i] : "",

                    FarmGear = i < worn.Count ? worn[i] : default,
                    PcSetId = PcSets != null && i < PcSets.Length ? PcSets[i] : 0,
                    PcWeaponId = PcWeapons != null && i < PcWeapons.Length ? PcWeapons[i] : 0

                });

            }

            Boss.Position = new Vector2(4f, 0f);

            Boss.Hp = Boss.MaxHp = EntryBakalBossHp(); // v209 roster-aware (no buffer -> N x 1-player HP); ConfigureJobs re-derives it

            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0f;
            NabelNeutralizeCount = 0; // 2026-11-22 Bakal's break count starts at 0
            ResetBakalAi();
            BakalBossRoom = BossRoom; // 2026-11-30 RaidSimulation.BakalAi.cs; 2026-12-01 stage 4 Bakal room (Rooms.cs)

            Boss.ActionSequence = 0;

            CancelBossAction();

            Boss.Phase = 1;

            Boss.PatternName = "대기";

            Zones.Clear();
            Events.Clear();
            _hitTargets.Clear();

            _random = _initialSeed;

            _accumulator = 0f;
            _patternRemaining = 1.1f;
            _nextZoneId = 1;
            _lastPattern = -1;

            SelectionAliveMask = (1 << _playerCount) - 1;
            SelectionPreviousMarkMask = 0;
            SelectionOrdinal = -1;
            SelectionRoll = 0;
            SelectionPhase = 0;
            SelectionPrevious = -1;
            PendingPattern = -1;
            PendingPatternTick = 0;

            CancelBossProgram();
            ResetRooms();

            Elapsed = 0f;
            TickIndex = 0;
            PhaseTransitionStartTick = -1;
            Mode = EncounterMode.Ready;

            ReviveCharges = 3;
            WipeDeadlineTick = 0;
            ResetNabel();

            BakalPrelude = BakalGateOpen = false;
            BakalPreludeRoom = 0;
            BakalDungeonMoveTick = -1;
            EncounterIntroStartTick = 0;
            BakalDoorCountdownStartTick = -1;
            BakalRoomMoveTick = BakalRoomArrivedTick = -1;

            ResetBakalRoute(); // 2026-11-20 board / HP lock / commander buffs / Skasa (RaidSimulation.BakalRoute.cs, RaidSimulation.Skasa.cs)

        }



        public void Start()

        {

            ResetState();

            if (PcLoadout)
            {
                RaidPcLoadout.Apply(this);
            }

            Mode = EncounterMode.Fighting;

            if (IntroEnabled)
            {
                NextRoomMarkTick += EncounterIntroTicks;
            }

            if (BakalPreludeEnabled && !IsNabel)
            {
                BeginBakalPrelude();
            }

            if (AutoBuffs)
            {
                foreach (PlayerState player in Players)

                {

                    if (player.Job != CharacterJob.Berserker)
                    {
                        continue;
                    }

                    player.FrenzyTime = SkillBook.Get(SkillId.Frenzy).BuffSeconds;

                    player.BerserkTime = SkillBook.Get(SkillId.Berserk).BuffSeconds;

                }
            }

            if (!BakalPrelude)
            {
                Boss.PatternName = IsNabel ? NabelPatternRules.Name(NabelStage) : IntroEnabled ? "폭룡왕 조우" : "전투 시작";
            }

            if (IsTraining)
            {
                PlaceTrainingRoom();
            }

            if (IsErgon)
            {
                PlaceErgonRoom(); // 2026-12-11 깨어난 숲 (극) 1페이즈 room 100011750 (RaidSimulation.Ergon.cs)
            }

            Emit("Start", Boss.Position, 0f, -1);

        }



        // Accept elapsed seconds, but advance only in fixed 60 Hz steps. The host normally

        // calls this once per fixed step; a bounded catch-up prevents unbounded stall work.

        public void Tick(float dt, IReadOnlyList<PlayerCommand> commands)

        {

            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
            {
                return;
            }

            _accumulator += Mathf.Min(dt, .25f);

            while (_accumulator + .000001f >= FixedStep)

            {

                _accumulator -= FixedStep;

                if (_accumulator < 0f)
                {
                    _accumulator = 0f;
                }

                AgeEvents();

                if (Mode == EncounterMode.Fighting)
                {
                    Step(commands);
                    UpdateMonsterPoseState();
                } // 2026-11-30 monster body pose state (RaidMonsterPose.cs)

            }

        }



        private void Step(IReadOnlyList<PlayerCommand> commands)

        {

            TickIndex++;
            if (ErgonRetryPending)
            {
                StepErgonRetry(commands);
                return;
            }

            UpdateRaidBuffShare(); // 2026-12-06 raid-wide raid-buff charges (RaidSimulation.Interfere.cs; no-op for one party)
            UpdateAllianceShare(); // 2026-12-06 Bakal HP share across the alliance (RaidSimulation.AllianceShare.cs; no-op for one party)
            UpdateNabelShare(); // 2026-12-06 Nabel boss HP share, original 꿈의 간섭 mode (RaidSimulation.NabelShare.cs; no-op for one party / joint mode)

            UpdateMuseBuffs();

            ApplyNabelQaStart(); // v214q QA only, default OFF (RaidSimulation.QaStart.cs)
            ApplyBakalQaMain(); // 2026-12-07 QA only, default OFF (RaidSimulation.BakalQaMain.cs)
            ApplyQaDragon(); // 2026-12-09 QA only, default OFF (RaidSimulation.QaDragon.cs)
            ApplyErgonQaStart(); // 2026-12-12 QA only, default OFF: PROJECT_DAWN_QA_START=4:2 (RaidSimulation.ErgonP2.cs)

            if (StepNabelTransition())
            {
                return;
            }

            if (StepNabelBossPhase())
            {
                return;
            }

            if (StepErgonPhaseShift())
            {
                return; // 2026-12-12 은자 에르곤 Last_PhaseShift (RaidSimulation.ErgonP2.cs)
            }

            if (StepBakalTravelMove()
                || StepBakalRoomMove()
                || StepDragonRoomMove()
                || StepBakalDungeonMove()
                || StepDragonIncoming()
                || StepEncounterIntro()
                || StepPhaseTransition())
            {
                return;
            }

            if (IntroEnabled && BakalHalfReached)

            {
                BeginPhaseTwo();
                return;
            }

            Elapsed += FixedStep;

            StepErgonCinema(); // 2026-12-12 Ergon SUSPEND APPENDAGE USE TIMER (RaidSimulation.ErgonCinematic.cs)

            ApplyRevives(commands);
            ApplyNabelMounts(commands); // round 15 전류 폭우 ridable mount (server re-checks the range)

            if (CheckEnd())
            {
                return;
            }

            ApplyTrainingCommands(commands); // 수련의 방 쿨타임초기화 (RaidSimulation.Training.cs)
            ApplyPotions(commands);

            ApplySetEffects(commands); // 2026-11-20 set options

            ApplyNabelTravelCommands(commands);

            ApplyRaidBuffCommands(commands);
            UpdateRaidBuffs(); // 2026-11-20 raid buffs, relief drone (RaidSimulation.RaidBuffs.cs)

            ApplyBakalEnterCommands(commands);

            ApplyBakalTravelCommands(commands);
            ApplyBakalBuffCommands(commands);
            UpdateBakalBuffs();
            UpdateBakalCampDoor();
            UpdateDragonDoor(); // 2026-11-20 Bakal board / commander buffs

            if (BakalTravelBusy)
            {
                return; // a board travel / room move that started this tick
            }

            Boss.AttackTime = Down(Boss.AttackTime);

            Boss.StaggerTime = Down(Boss.StaggerTime);

            Boss.TransitionTime = Down(Boss.TransitionTime);

            Boss.ActionElapsed = AdvanceAction(Boss.ActionElapsed, Boss.ActionDuration);

            foreach (PlayerState player in Players)

            {

                player.RestoredChargeMove = 0;
                player.Invulnerable = Down(player.Invulnerable);
                player.HitImmunity = Down(player.HitImmunity);

                player.AttackTime = Down(player.AttackTime);

                player.StunTime = Down(player.StunTime);

                float nextActionTime = AdvanceAction(player.ActionElapsed, player.ActionDuration, player.ActionRate);

                if (RaidAnimEdits.Any && player.ActionDuration > 0f)
                {
                    // 2026-12-08 edited spans: the original-time clock runs slower / faster there (RaidAnimEdits.cs)
                    var actionEdit = RaidAnimEdits.Find(CurrentActionDef(player));

                    if (actionEdit != null && actionEdit.Warp.Length > 0)
                    {
                        nextActionTime = Mathf.Min(player.ActionDuration, RaidAnimEdits.Advance(actionEdit, player.ActionElapsed, FixedStep * player.ActionRate));
                    }
                }
                FinishMaintenanceCast(player, nextActionTime);
                FinishNenPartyCast(player, player.ActionElapsed, nextActionTime);
                FinishElementCast(player, player.ActionElapsed, nextActionTime);
                UpdateDecoyPickup(player);
                TickNenIllusion(player);
                UpdateHodor(player);

                if (player.ActionDuration > 0f && player.Hp > 0f && nextActionTime > player.ActionElapsed)
                {
                    var backstep = SkillBook.Get(player.ActiveSkill).BackstepArc;

                    if (backstep != null)
                    {
                        float dx = (BackstepSample(backstep, nextActionTime, 1) - BackstepSample(
                            backstep,
                            player.ActionElapsed,
                            1)) / RaidPcSkills.PxX;
                        player.Position = ArenaMoveFor(player, player.Position, player.Position + new Vector2(dx * player.ActionFacing, 0));
                    }
                }

                FinishCasterLift(player, nextActionTime); // 2026-12-01 the lifted caster falls from the release height
                float actionBefore = player.ActionElapsed;
                player.ActionElapsed = nextActionTime;
                RefreshSkillInvincible(player, actionBefore); // 2026-12-08 traced windows (RaidSimulation.SkillInvincible.cs)
                RefreshAwakeningInvincible(player); // 2026-12-01 awakening cast invulnerability (RaidSimulation.AwakeningInvincible.cs)
                AdvanceDarkTemplarState(player);

                player.LandingTime = Down(player.LandingTime);

                if (player.SkillLeapAge >= 0f)
                {
                    player.SkillLeapAge += FixedStep * player.ActionRate;

                    if (player.SkillLeapAge > 1.1f)
                    {
                        player.SkillLeapAge = -1f;
                    }
                }

                // Frenzy is a stance toggle and remains active until switched off.

                // v210 (user 2026-11-19 "버프는 일단 무한지속이 맞고"): Berserk is a maintenance buff and no longer counts down (RaidMaintenanceBuffs).

                player.BerserkTime = RaidMaintenanceBuffs.Indefinite ? player.BerserkTime : Down(player.BerserkTime);

                player.VpPinchTime = Down(player.VpPinchTime);

                if (player.OverkillTime > 0f)
                {

                    player.OverkillAge += FixedStep;

                    // Keep the armed flag until the automatic finisher can legally begin.

                    player.OverkillTime = Mathf.Max(FixedStep, player.OverkillTime - FixedStep);

                }

                if (player.Hp > 0f)
                {
                    player.Mp = Mathf.Min(player.MaxMp, player.Mp + MpRegenFor(player) * FixedStep);
                }

                for (int i = 0; i < player.Cooldowns.Length; i++)
                {
                    player.Cooldowns[i] = Down(player.Cooldowns[i]);
                }

                VpRecharge(player);

                if (player.Job == CharacterJob.FemaleElementalist && !player.Departed && !player.Disconnected)
                {
                    int setting = FindCommand(commands, player.Id)?.ElementPotentialSetting ?? 0;

                    if (setting == 1 || setting == 2)
                    {
                        player.RestoredElementPotentialOff = setting == 2;
                    }
                }

                // 2026-12-10 (user: VP "적힌 캔슬" did not work): a loadout input is applied whenever it arrives, not only the first one --
                //  the client resends it when a VP is changed inside the raid / training room (RaidDemoApp.SaveVpChoice). Same value = no-op.
                if (!player.Departed && !player.Disconnected)
                {
                    var vp = FindCommand(commands, player.Id);

                    if (vp != null && vp.VpLoadout)
                    {
                        RaidVp.Apply(vp.VpPacked, player);
                        player.VpLoaded = true;
                    }
                }

                if (player.Hp <= 0f)

                {

                    player.DashTime = player.JumpHeight = player.JumpVelocity = player.LungeTime = 0f;

                    player.LandingTime = 0f;
                    player.MotionLandUntil = 0;
                    player.Running = false;

                    player.OverkillTime = player.OverkillAge = 0f;

                    CancelPlayerAction(player);

                    Array.Clear(_inputBuffers[player.Id], 0, _inputBuffers[player.Id].Length);

                    player.Walking = false;
                    UpdatePlayerMotion(player); // v189

                    continue;

                }

                PlayerCommand command = player.Departed || player.Disconnected ? null : ErgonCinemaKeyFilter(DragonPhaseKeyFilter(FindCommand(commands, player.Id))); // 2026-12-12 Ergon USABLE KEY SET ARROW KEY (RaidSimulation.ErgonCinematic.cs) // 2026-12-09 restore round 4: ShiftTo2Phase USABLE KEY SET ARROW KEY

                if (player.Departed || player.Disconnected)
                {
                    Array.Clear(_inputBuffers[player.Id], 0, _inputBuffers[player.Id].Length);
                }

                player.Walking = false;

                // 2026-11-21 PROJECT RULE (Research/NABEL-QTE-INPUT-20261121.md #3): a grab (scheduled-doom fire_clear_1 / coop QTE / banish BEGIN GRAB)

                //  ends the grabbed Muse's performance, as a DNF grab cancels the grabbed character's current action -- otherwise the performance

                //  input path returned first and the QTE never read the Muse's keys. No source line names performances specifically.

                if (player.Job == CharacterJob.Muse
                    && player.Muse.Mode != MusePerformanceMode.None
                    && IsNabel
                    && (NabelAnyQteActor(player.Id) || NabelBanHeld(player.Id)))
                {
                    CancelMuseMusic(player);
                }

                if (!ConsumeDragonGrab(player, command)/* round 21 Bakal dragon grab */&& !HandleMusePerformanceInput(player, command)
                    && !ConsumeNabelQte(player, command)
                    && !UpdateNabelGuard(player, command))
                {
                    UpdatePlayer(player, command);
                }

                UpdateJump(player);

                UpdateRoomTravel(player, command);

                UpdatePlayerMotion(player); // v189

            }



            if (BakalHalfReached)
            {
                BeginPhaseTwo();

                if (PhaseTransitionActive)
                {
                    return;
                }
            }

            UpdateDragon(); // 2026-11-20 the Bakal raid's dragons (RaidSimulation.Dragons.cs; round 10: 스카사 / 히스마 / 스피라찌)

            // v68: an ordinary stagger does not stretch the Nabel gap; only the groggy window pauses it.

            if (IsNabel && (Boss.StaggerTime > 0f || Boss.TransitionTime > 0f) && !NabelMechanicVulnerable)
            {
                _patternRemaining -= FixedStep;
            }

            if (Boss.StaggerTime <= 0f && Boss.TransitionTime <= 0f)

            {

                // v66: the gap to the next named pattern counts only after the groggy window ends (user).

                if (!(IsNabel && NabelMechanicVulnerable))
                {
                    _patternRemaining -= FixedStep;
                }

                UpdateAnimaStateQa(); // v174 QA only, default OFF (RaidSimulation.AnimaStateQa.cs)

                UpdateAnimaAi(); // v121: Anima phase 1 picks by the source rule instead of the fixed gap

                UpdateEldirAi(); // v134: Eldir phase 1 main patterns by proc.act (RaidSimulation.EldirAi.cs)

                UpdateBakalAi(); // 2026-11-30 original Bakal normal-attack AI (RaidSimulation.BakalAi.cs) replaces BeginPattern(ChoosePattern()) in the Bakal room
                UpdateErgonAi(); // 2026-12-11 깨어난 숲 (극) phase-1 AI hook, empty in the skeleton (RaidSimulation.Ergon.cs)
                UpdateProtoAi(); // v193: the prototype (Eldir phase 2) by Action_Hard.lua + proc.act (RaidSimulation.ProtoAi.cs)

                if (NetworkPatternGate)
                {
                    UpdateNetworkPattern();
                }
                else if (_patternRemaining <= 0f && !NabelMechanicVulnerable && !IsTraining && !IsErgon) // 2026-12-11 Ergon: no project patterns (UpdateErgonAi)
                {
                    if (IsNabel)
                    {
                        SelectionOrdinal++;
                        SelectionRoll = NextRandom();
                        BeginNabelPattern(
                            NabelPatternRules.Select(
                                SelectionRoll,
                                NabelStage,
                                _lastPattern,
                                SelectionOrdinal,
                                NabelBossPhase,
                                NabelAiScheduled),
                            ClosestAlivePlayer());
                    }
                    else
                    {
                        BeginPattern(ChoosePattern());
                    }
                }

            }
            else
            {
                StepBakalActFrozen(); // 2026-11-30 an [UNINTERRUPTIBLE] original Bakal action keeps running through a stagger (RaidSimulation.BakalAi.cs)
            }

            UpdateBossProgram();

            UpdateNabelMechanics();

            UpdateEldirDroneLaserAttack(); // v186 Eldir phase-1 normal attack 8 (RaidSimulation.EldirDroneLaser.cs)

            UpdateEldirDroneSprayAttack(); // v188 normal attack 13 (RaidSimulation.EldirDroneSpray.cs)

            UpdateEldirDroneMissileAttack(); // v190 normal attacks 14 / 17 (RaidSimulation.EldirDroneMissile.cs)

            UpdateEldirDroneArcAttack(); // v192 normal attacks 19 / 20 (RaidSimulation.EldirDroneArc.cs)

            UpdateProtoNormalSlash(); // v194 the prototype's Normal_Slash 0 / 1 / 2 (RaidSimulation.ProtoNormalSlash.cs)

            UpdateEldirPopUpAttack(); // v185 Eldir phase-1 normal attack 24 (RaidSimulation.EldirPopUp.cs)

            UpdateEldirBuildUpAttack(); // v184 Eldir phase-1 normal attack 4 (RaidSimulation.EldirBuildAttack.cs)

            UpdateEldirMissile(); // v183 Eldir phase-1 normal attack 0 (RaidSimulation.EldirNormal.cs)

            UpdateEldirBuild(); // v135 Eldir phase-1 structures (RaidSimulation.EldirBuild.cs)

            UpdateAnimaLow(); // v122

            UpdateAnimaTrackerWaves();

            UpdateAnima2Ai(); // v211: Anima phase 2 -- the opening and proc.act's scheduler, every tick after the action context (RaidSimulation.Anima2Ai.cs)

            UpdateRoomScheduler();

            UpdateRoomHazards();
            UpdateBakalObjects(); // 2026-11-30 original Bakal passive objects (RaidSimulation.BakalObjects.cs)
            UpdateBakalMain(); // 2026-12-01 original Bakal main patterns (RaidSimulation.BakalMainCore.cs)
            UpdateMuseVp(); // 2026-12-10 Muse VP2 stage hits / explosion / party buff (RaidSimulation.MuseVp.cs)

            UpdateZones();
            SettleNenShock();

            if (BeginNabelPhaseTransition())
            {
                return;
            }

            // PROJECT RULE: resolve the HP gate after the hit loop, before a
            // simultaneous stagger. BeginPhaseTwo removes zones and cannot run inside it.
            if (BakalHalfReached)
            {
                BeginPhaseTwo();
                return;
            }
            if (HismarHalfReached) UpdateHismarPhase();

            ProtoSdClampGauge(); // v203 E6 (see DamageBoss)

            if (Boss.Hp > 0f && Boss.Stagger >= 100f && !ProtectedVolleyActive && !InDragonBossRoom && !IsErgon)
            {
                BeginStagger();
            }

            UpdateBakalLockNotice();

            CheckEnd();
        }



        private static PlayerCommand FindCommand(IReadOnlyList<PlayerCommand> commands, int id)

        {

            if (commands == null)
            {
                return null;
            }

            for (int i = commands.Count - 1; i >= 0; i--)
            {
                if (commands[i] != null && commands[i].PlayerId == id)
                {
                    return commands[i];
                }
            }

            return null;

        }



        public static bool InputMovementLocked(PlayerState player) => player.AttackTime > 0f
            || player.ActionDuration > 0f && player.ActionElapsed < player.ActionDuration;



        private void UpdatePlayer(PlayerState player, PlayerCommand command)

        {

            // A one-tick Q/E/R press must survive the recovery of held basic attacks.

            // Expiry is host simulation time; snapshots need not contain this private queue.

            float[] pending = _inputBuffers[player.Id];

            if (command != null)

            {

                for (int i = 1; command.Skills != 0 && i < SkillBook.Count; i++)
                {
                    if (i != (int)SkillId.Dash && command.Pressed((SkillId)i) && SkillBook.CanUse(player.Job, (SkillId)i))
                    {
                        pending[i] = Elapsed + VpCancelBuffer(player);
                    }
                }

                if (command.Dash)
                {
                    pending[(int)SkillId.Dash] = Elapsed + InputBufferSeconds;
                }

                if (command.Jump && !StandFromCrouch(player)) // 2026-12-08 크라우치: the jump key ends the skill instead of jumping
                {
                    pending[JumpBufferSlot] = Elapsed + InputBufferSeconds;
                }
            }

            bool wantsRun = command != null && command.Run;

            if (!wantsRun)
            {
                _runBlocked[player.Id] = false;
            }

            player.Running = false;

            Vector2 move = command == null ? Vector2.zero : command.Move;

            if (float.IsNaN(move.x) || float.IsInfinity(move.x) || float.IsNaN(move.y) || float.IsInfinity(move.y))
            {
                move = Vector2.zero;
            }

            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            // A direction tapped with a queued dodge can be released before hit recovery.
            // DashDirection is already checkpointed. Never redirect a dash in progress.
            if (command != null && command.Dash && ErgonPhase3 && player.DashTime <= 0f)
                player.DashDirection = move;

            if (TryEnhancedBackstep(player, command, pending)
                || TryHitEscape(player, command, pending, move)
                || BeginOrMaintainRecovery(player, command, pending))
            {
                return;
            }

            int facingBeforeInput = player.Facing;

            // 2026-12-01 (user: 연환격 한 번 베기마다 다른 방향키): a sideways key tapped during a live 연환격 slash is kept for the next slash
            //  (the follow-up starts at .18 s at the earliest, a tap can be released before it); cleared when used or when the chain is not live
            if (Mathf.Abs(move.x) > .01f)
            {
                player.InputTurn = move.x < 0f ? -1 : 1;
            }
            else if (!DarkChainLive(player))
            {
                player.InputTurn = 0;
            }

            if (!InputMovementLocked(player) && Mathf.Abs(move.x) > .01f)
            {
                player.Facing = move.x < 0f ? -1 : 1;
            }

            if (!DarkTemplarHidden(player)
                && !InputMovementLocked(player)
                && pending[JumpBufferSlot] > 0f
                && pending[JumpBufferSlot] >= Elapsed
                && player.JumpHeight <= 0f
                && player.JumpVelocity <= 0f
                && player.StunTime <= 0f)

            {

                pending[JumpBufferSlot] = 0f;

                _runBlocked[player.Id] = wantsRun;

                player.JumpVelocity = JumpLaunchVelocityFor(player.Job, JumpPowerBonusPoints(player));
                player.JumpSpeedGravity = true;

                player.LandingTime = 0f;

                Emit("Jump", player.Position, JumpLaunchVelocity, player.Id);

            }



            if (!DarkTemplarHidden(player)
                && pending[(int)SkillId.Dash] > 0f
                && pending[(int)SkillId.Dash] >= Elapsed
                && player.Cooldowns[(int)SkillId.Dash] <= 0f
                && player.StunTime <= 0f)

            {

                pending[(int)SkillId.Dash] = 0f;

                var intent = ErgonPhase3 && move.sqrMagnitude <= .01f ? player.DashDirection : move;
                player.DashDirection = intent.sqrMagnitude > .01f ? intent.normalized : new Vector2(player.Facing, 0f);

                player.DashTime = .2f;

                _runBlocked[player.Id] = wantsRun;

                player.LungeTime = 0f;

                player.Invulnerable = Mathf.Max(player.Invulnerable, .32f);

                player.Cooldowns[(int)SkillId.Dash] = 1.6f;

                player.AttackTime = 0f;

                CancelPlayerAction(player);

                Emit("Dodge", player.Position, .32f, player.Id);

            }

            if (player.DashTime > 0f)

            {

                player.Position = ArenaMoveFor(player, player.Position, player.Position + player.DashDirection * (10f * FixedStep));

                player.DashTime = Down(player.DashTime);

                return;

            }

            UpdateDarkGuardHold(player, command);

            if (player.StunTime > 0f)
            {
                if (player.Job == CharacterJob.FemaleNenMaster)
                {
                    var roar = SkillBook.NenChainBase(15);

                    if (RaidVpEffects.Choice(player, roar.Id) == 1)
                    {
                        TryBufferedSkill(player, roar.Id, pending, move, facingBeforeInput);
                    }
                }

                if (player.Job == CharacterJob.FemaleDarkTemplar)
                {
                    foreach (var skill in SkillBook.All)
                    {
                        if (skill.OwnerJob == player.Job && skill.SourceListIndex == 6 &&
                                                TryBufferedSkill(player, skill.Id, pending, move, facingBeforeInput))
                        {
                            break;
                        }
                    }
                }

                _runBlocked[player.Id] = wantsRun;
                return;
            }

            player.Running = wantsRun && !_runBlocked[player.Id] && Mathf.Abs(move.x) > .01f

                && player.JumpHeight <= 0f && player.JumpVelocity <= 0f && !InputMovementLocked(player);

            float moveSpeed = player.Running ? RaidDashAttack.RunSpeed : RaidActionTempo.WalkSpeed;

            if (player.Job == CharacterJob.FemaleDarkTemplar && DarkMarkActive(player))
            {
                moveSpeed *= 1.15f;
            }

            if (player.DarkEvolutionMirrorHaste && DarkMirrorArmorActive(player))
            {
                moveSpeed *= 1.15f;
            }

            // Lunging skills carry the caster forward during their opening (combat state, not presentation).

            if (player.ActionDuration > 0f && player.Job == CharacterJob.Berserker)
            {
                // 2026-12-10 later move stages of the cast (Blood Scratch's second slash, Blood Snatch's dash): RaidPcSkills.cs RaidLungeStage
                TickBloodScratchSecond(player, pending, move.x, FixedStep * player.ActionRate); // the second slash's re-press (RaidSimulation.HopSmash.cs)
                RaidPcLunge.Tick(player, CurrentActionDef(player), move.x, FixedStep * player.ActionRate);
            }

            if (player.LungeDelay > 0f)
            {
                player.LungeDelay = Down(player.LungeDelay);
            }
            else if (player.LungeTime > 0f)

            {

                // 2026-12-10 a cast with the original's own move stages integrates exactly (RaidPcLunge.StepDistance); other lunges as before
                float lungeStep = player.Job == CharacterJob.Berserker && player.ActionDuration > 0f && CurrentActionDef(player)?.Lunges != null
                    ? RaidPcLunge.StepDistance(player, FixedStep)
                    // 2026-12-11 광룡십삼장: the last step covers only the time left, so the move is static[7] px exactly (was up to one tick more)
                    : player.LungeSpeed * (player.LungeDecel == 0f && IsNenDragonCast(player) ? Math.Min(FixedStep, player.LungeTime) : FixedStep);
                player.Position = ArenaMoveFor(player, player.Position, player.Position + new Vector2(lungeStep, 0f));

                player.LungeTime = Down(player.LungeTime);

                if (player.LungeDecel != 0f)
                {

                    float slowed = player.LungeSpeed - player.LungeDecel * FixedStep;

                    if (slowed * player.LungeSpeed <= 0f)
                    {
                        player.LungeSpeed = 0f;
                        player.LungeTime = 0f;
                        player.LungeDecel = 0f;
                    }
                    else
                    {
                        player.LungeSpeed = slowed;
                    }
                }

            }

            // v138 Triple Slash: the chain ends when its slash is over without a further press; its cool time starts then (.skl explain)

            if (player.TripleStep > 0
                && !(RaidTripleSlash.Is(player.ActiveSkill) && player.ActionDuration > 0f && player.ActionElapsed < player.ActionDuration))
            {
                RaidTripleSlash.EndChain(player);
            }

            if (UpdateBerserkerLink(player, command, pending, move))
            {
                return;
            }

            if (player.HopState != 0)
            {
                UpdateHopSmash(player, command);
            }

            if (player.ActionDuration > 0f && SkillBook.Get(player.ActiveSkill).ChargeFullAt > 0f)
            {
                UpdateObjectCharge(player, command);
            }

            MoveDuringCharge(player, move, wantsRun);
            SourceChannelInput(player, command, move, pending);
            AdvanceLateDarkInput(player, command, move, pending);
            AdvanceElementalistAim(player, move);
            SelectGateElement(player, move);
            AdvanceOutrage(player, move);

            DarkCruelVp2Branch(player); // before VpCheckMiss: the fail branch reads this cast's hit count
            VpCheckMiss(player);

            if (DarkTemplarHidden(player))
            {
                int hideSkill = player.RestoredDarkHideSkill;

                if (pending[hideSkill] > 0f && pending[hideSkill] >= Elapsed)
                {
                    pending[hideSkill] = 0f;
                    ReleaseDarkTemplarSkill(player, SkillBook.Get((SkillId)hideSkill));
                }
            }

            if (TryElementChain(player, pending, move, facingBeforeInput))
            {
                return;
            }

            if (ReleaseNenFlowers(player, command, pending))
            {
                return;
            }

            if (TryNenEvolutionInput(player, pending, move, facingBeforeInput))
            {
                return;
            }

            if (TryNenChainInput(player, command, pending, move, facingBeforeInput))
            {
                return;
            }

            if (player.Job == CharacterJob.FemaleDarkTemplar && player.AttackTime > 0f &&
                            TryBufferedSkill(player, SkillBook.DarkTracer.Id, pending, move, facingBeforeInput))
            {
                return;
            }

            if (player.Job == CharacterJob.FemaleDarkTemplar && player.AttackTime > 0f && RaidVpEffects.Choice(
                player,
                SkillBook.DarkDeath.Id) == 2 &&
                            TryBufferedSkill(player, SkillBook.DarkDeath.Id, pending, move, facingBeforeInput))
            {
                return;
            }

            if (player.Job == CharacterJob.FemaleDarkTemplar && player.AttackTime > 0f)
            {
                bool hidden = DarkTemplarHidden(player);

                foreach (var dest in SkillBook.All)
                {
                    if (dest.OwnerJob == player.Job && dest.Id != player.ActiveSkill && pending[(int)dest.Id] > 0f && pending[(int)dest.Id] >= Elapsed &&
                                       (hidden
                                           ? CanLeaveDarkHide(player, dest)
                                           : DarkEvolutionCanLink(player, dest)) && TryBufferedSkill(
                                               player,
                                               dest.Id,
                                               pending,
                                               move,
                                               facingBeforeInput))
                    {
                        return;
                    }
                }
            }

            if (player.AttackTime > 0f)
            {
                if (player.Job == CharacterJob.FemaleDarkTemplar && DarkFollowUp(player, SkillBook.Get(player.ActiveSkill)))
                {
                    TryBufferedSkill(player, player.ActiveSkill, pending, move, facingBeforeInput);
                }

                return;
            }

            if (player.OverkillTime > 0f && player.OverkillAge >= 65f)
            {

                pending[(int)SkillId.ExtremeOverkill] = 0f;

                TrySkill(player, SkillId.ExtremeOverkill);
                return;

            }

            // Awakenings first, then the remaining skills in book order.

            // v204: SET ALL SKILL ENABLE TARGET OFF (Frenzy) blocks the skills only -- READING, the blocked input range is unconfirmed

            //  (ENGINE-Q6-EFFECT 2); the basic attack, moving, jumping and the dodge stay (RaidSimulation.ProtoFrenzy.cs).

            if (!ProtoFzSkillBlocked(player.Id))
            {
                for (int tier = 3; tier >= 0; tier--)
                {
                    for (int i = 1; i < SkillBook.Count; i++)

                    {

                        SkillDef def = SkillBook.All[i];

                        if (def.Kind == SkillKind.Dodge || def.Tier != tier)
                        {
                            continue;
                        }

                        if (TryBufferedSkill(player, def.Id, pending, move, facingBeforeInput))
                        {
                            return;
                        }
                    }
                }
            }

            if (command != null
                && command.Basic
                && TrySkill(player, SkillId.Basic, player.Job == CharacterJob.FemaleNenMaster ? move : default(Vector2), facingBeforeInput))
            {
                return; // 2026-12-01 Nen basic step needs the held direction
            }

            // Resolve the cast first: a newly started attack must not slide for its first tick.

            // Authored lunges above and dodge cancellation remain physical skill movement.

            if (!InputMovementLocked(player))
            {
                player.Walking = move.sqrMagnitude > .0001f; // v189
            }

            if (!InputMovementLocked(player))
            {
                player.Position = ArenaMoveFor(
                    player,
                    player.Position,
                    player.Position + move * (moveSpeed * (player.MoveSpeedScale + (InNenTigerAura(player)
                        ? .15f
                        : 0f) + DecoySpeed(player) + RaidBerserkerBuffs.SpeedBonus(player) + PassiveMoveSpeed(player) + SetMoveSpeedBonus(player)) * MuseRules.SpeedMultiplier(
                            player,
                            TickIndex) * VpSpeed(player) * (TickIndex < player.ElementVeilUntil
                        ? 1.15f
                        : 1f) * NabelSm2SpeedRate(player) * BakalMainSpeed(player) * (1f - ErgonP3MoveCut(player)) * FixedStep)); // 2026-12-12 p3 time-bullet slow // 2026-12-01 pump note +30 % // 2026-11-21 서리 태풍 carrier slow
            }
        }



        private bool TryBufferedSkill(PlayerState player, SkillId skill, float[] pending, Vector2 move, int facingBeforeInput)

        {

            int index = (int)skill;

            if (pending[index] <= 0f || pending[index] < Elapsed || !TrySkill(player, skill, move, facingBeforeInput))
            {
                return false;
            }

            pending[index] = 0f;

            return true;

        }



        // These two authored skill leaps are shared by collision and presentation. They do not

        // grant invulnerability: direct impacts still hit, while ground waves use this same height.

        public static float SkillElevation(PlayerState player, float extrapolation = 0f)

        {

            float lift = CasterLiftElevation(player, extrapolation);

            if (lift > 0f)
            {
                return lift; // 2026-12-01 RaidSimulation.CasterLift.cs
            }

            float dragon = NenDragonCasterElevation(player, extrapolation); // 2026-12-10 광룡십삼장 (RaidSimulation.NenEvolution.cs)

            if (dragon > 0f)
            {
                return dragon;
            }

            if (player.ActionDuration > 0f && player.Hp > 0 && player.StunTime <= 0f)
            {
                var arc = SkillBook.Get(player.ActiveSkill).BackstepArc;

                if (arc != null)
                {
                    return BackstepSample(arc, player.ActionElapsed + extrapolation * player.ActionRate, 2) / 65f;
                }
            }

            if (player.HopState == 2
                && player.ActiveSkill == SkillId.HopSmash
                && player.Hp > 0f
                && player.StunTime <= 0f) // v138 the hop arc (source px -> 65 px units)
            {
                return RaidHopSmash.Height(
                    player.HopCharge,
                    player.ActionElapsed + extrapolation * player.ActionRate - RaidHopSmash.ReadyLength) * RaidPcSkills.HitScale / 65f;
            }

            if (player.SkillLeapAge < 0f || player.Hp <= 0f || player.StunTime > 0f)
            {
                return 0f;
            }

            float from, until, peak;

            if (player.SkillLeapKind == SkillId.OutrageBreak)
            {
                return RaidOutrage.Height(player.SkillLeapAge + extrapolation * player.ActionRate) * (RaidVpEffects.Choice(
                    player,
                    SkillId.OutrageBreak) == 2
                    ? 100f / 150f
                    : 1f);
            }
            else if (player.SkillLeapKind == SkillId.BloodSnatch)
            {
                from = .43f;
                until = 1.02f;
                peak = 56f / 65f;
            }

            else
            {
                return 0f;
            }

            float age = player.SkillLeapAge + extrapolation * player.ActionRate;

            if (age <= from || age >= until)
            {
                return 0f;
            }

            float progress = (age - from) / (until - from);

            return 4f * peak * progress * (1f - progress);

        }



        private void UpdateJump(PlayerState player)

        {

            if (AdvanceAirLanternJump(player))
            {
                return;
            }

            if (player.JumpHeight <= 0f && player.JumpVelocity <= 0f)
            {
                player.JumpSpeedGravity = false;
                return;
            }

            if (player.JumpSpeedGravity)
            {
                // input jump: [jump speed] gravity, exact step like the engine (see JumpLaunchVelocity)
                float before = player.JumpVelocity;
                player.JumpVelocity -= JumpGravityFor(player.Job) * FixedStep;
                player.JumpHeight += (before + player.JumpVelocity) * .5f * FixedStep;
            }
            else
            {
                player.JumpVelocity -= JumpGravity * FixedStep;

                player.JumpHeight += player.JumpVelocity * FixedStep;
            }

            if (player.JumpHeight <= 0f)

            {

                player.JumpHeight = 0f;
                player.JumpVelocity = 0f;
                player.JumpSpeedGravity = false;

                player.LandingTime = .10f;
                player.MotionLandUntil = TickIndex + 6;

                if (player.ActionAirborne && !IsNenDragonCast(player))
                {
                    CancelPlayerAction(player);
                }
            }

        }



        private bool TrySkill(PlayerState player, SkillId skill, Vector2 move = default, int facingBeforeInput = 0)

        {

            if (!SkillBook.CanUse(player.Job, skill) || player.Hp <= 0 || player.Departed || player.Disconnected)
            {
                return false;
            }

            if (player.Job == CharacterJob.Muse && (skill == SkillId.MuseFinale || skill == SkillId.MuseOnTheStage)

                && player.Muse.EncoreAvailable && TickIndex < player.Muse.EncoreUntilTick && player.Muse.Mode == MusePerformanceMode.None)
            {
                skill = SkillId.MuseEncore;
            }

            if (!CanBeginMuseSkill(player, skill))
            {
                return false;
            }

            int index = (int)skill;

            SkillDef def = SkillBook.ForUnscaled(
                player,
                skill); // v142 + the chosen VP's pattern variant (cast speed: after BeginPlayerAction)
            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 15 && player.RestoredAirLanternUnlearned &&
               (player.JumpHeight > 0 || player.JumpVelocity > 0))
            {
                return false;
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster
                && def.SourceListIndex == 8
                && !player.NenStandingIllusion
                && !NenHighestTarget(player, out _))
            {
                return false;
            }

            if (skill == SkillId.NormalWave && (player.JumpHeight > 0f || player.JumpVelocity > 0f))
            {
                return false;
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster
                && def.SourceListIndex == 2
                && (player.JumpHeight > 0f || player.JumpVelocity > 0f))
            {
                return false;
            }

            if (def.OwnerJob == player.Job
                && def.SourceListIndex == 190
                && (player.RestoredDownUntil <= TickIndex || player.JumpHeight > 0f || player.JumpVelocity > 0f))
            {
                return false;
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 37 && player.RestoredAuraShield)
            {
                player.RestoredAuraShield = false;
                Emit("BuffOff", player.Position, index, player.Id);
                return true;
            }

            if (player.RestoredMightyRune
                && def.OwnerJob == CharacterJob.FemaleElementalist
                && (def.SourceListIndex == 2 || def.SourceListIndex == 29))
            {
                return false;
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist
                && def.SourceListIndex == 3
                && player.StunTime <= 0
                && player.RestoredDownUntil <= TickIndex)
            {
                return false;
            }

            List<int> gates = null;

            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 34 && RaidVpEffects.Choice(player, skill) != 2)
            {
                gates = FindGateTargets(player);

                if (gates.Count == 0)
                {
                    return false;
                }
            }

            if (ReleaseDarkTemplarSkill(player, def))
            {
                return true;
            }

            bool hiddenSnatcher = DarkTemplarHidden(player) && CanLeaveDarkHide(player, def);

            if (DarkTemplarHidden(player) && !hiddenSnatcher)
            {
                return false;
            }

            int nenStep = 0;

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && (def.SourceListIndex == 17 || def.SourceListIndex == 84))
            {
                nenStep = NenNextChain(player, def);

                if (nenStep == 0)
                {
                    if (def.SourceListIndex == 84 || player.JumpHeight <= 0f && player.JumpVelocity <= 0f)
                    {
                        return false;
                    }

                    if (player.ActiveSkill == def.Id && NenChainLive(player))
                    {
                        return false;
                    }

                    nenStep = 1;
                }

                def = SkillBook.NenChainVariant(SkillBook.Get(skill), nenStep);
            }

            bool nenFollow = nenStep > 1;

            if (nenFollow && def.SourceListIndex == 84 && player.Mp < RaidPieceEffects.MpCost(player, def.Mp))
            {
                return false;
            }

            bool darkFollow = DarkFollowUp(player, def);
            int darkVariant = 0;

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar)
            {
                if (def.SourceListIndex == 6 && player.StunTime <= 0f)
                {
                    return false;
                }

                if (def.SourceListIndex == 7 && player.JumpHeight * 65f < 10f)
                {
                    return false;
                }

                if (darkFollow)
                {
                    darkVariant = player.RestoredDarkVariant + 1;
                }
                else if (def.SourceListIndex == 64 && player.JumpHeight > 0f)
                {
                    darkVariant = 1;
                }
                else if (def.SourceListIndex == 30)
                {
                    darkVariant = move.y > .1f ? 1 : move.y < -.1f ? 2 : 0;
                }

                def = SkillBook.DarkEvolutionFor(player, SkillBook.DarkVariant(SkillBook.Get(skill), darkVariant));

                if (def.SourceListIndex == 105 && RaidVpEffects.Choice(player, skill) == 1 && !DarkStrongest(player, out _, out _))
                {
                    return false;
                }
            }

            if (def.JumpPowerBonus > 0f && SourceBuffActive(player.JumpPowerUntilTick, def.BuffSeconds))
            {
                player.JumpPowerUntilTick = 0;
                Emit("BuffOff", player.Position, index, player.Id);
                return true;
            }

            if ((def.JumpPowerBonus > 0f || def.ShowtimeCastSpeed > 0f || def.BackstepArc != null)
                && (player.JumpHeight > 0f || player.JumpVelocity > 0f))
            {
                return false;
            }

            bool finishOverkill = skill == SkillId.ExtremeOverkill && player.OverkillTime > 0f;

            // v138 Triple Slash: a press during a live slash of the chain casts the next slash (no cool time / MP check)

            bool tripleNext = skill == SkillId.TripleSlash && RaidTripleSlash.CanContinue(player);

            if (tripleNext)
            {
                skill = RaidTripleSlash.Next(player);
                index = (int)skill;
                def = SkillBook.For(player, skill);
            }

            // v153 (user 2026-11-12: "단공참은 5회 각기 다른방향으로 좌우 이동가능하도록"): each slash of the chain goes the way that is held

            if ((tripleNext || (darkFollow && def.SourceListIndex == 2)) && player.InputTurn != 0)
            {
                player.Facing = player.InputTurn;
            }

            if (darkFollow && def.SourceListIndex == 2)
            {
                player.InputTurn = 0;
            }

            var vp = RaidVpEffects.Of(player, skill); // v139 the chosen VP of this skill
            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 8 && TryNenIllusionRepress(player, def))
            {
                return true; // 2026-12-03 환영폭쇄: key re-input explodes the standing illusion
            }

            if (TryMuseStageRepress(player, skill))
            {
                return true; // 2026-12-10 드랍 더 비트 VP2: key re-input explodes the looping stage (RaidSimulation.MuseVp.cs)
            }

            if (!finishOverkill && !tripleNext && !darkFollow && !nenFollow && (!VpCanCast(player, index, vp) || player.Mp < RaidPieceEffects.MpCost(player, def.Mp) || !RaidCubes.Ready(player, def)))
            {
                return false;
            }

            if (!finishOverkill && AwakeningLinkBlocked(player, def))
            {
                return false; // 2026-12-02 3rd awakening cannot be cast while its linked 1st awakening cools down
            }

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar
                && (def.SourceListIndex == 66 || def.SourceListIndex == 77 && RaidVpEffects.Choice(player, skill) == 2))
            {
                PieceSpendMp(player, def);
                VpSpendCooldown(player, index, vp, def.Cooldown * RaidSetEffects.SkillCooldownRate(player, def));
                VpOnCast(player, skill, def, vp);
                ElementOnCast(player, skill);
                BeginDarkSearch(player, def, CastDamageMultiplier(player, skill, def, vp), 1f);
                Emit("Skill", player.Position, index, player.Id);
                Events[Events.Count - 1].Facing = player.Facing;
                return true;
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 15 && RaidVpEffects.Choice(player, skill) == 2 &&
                NenChainLive(player) && player.ActiveSkill != skill && !RaidAwakeningInvincible.Is(
                    player.Job,
                    SkillBook.Get(player.ActiveSkill)))
            {
                CastNenCloneRoar(player, def, vp);
                return true;
            }

            if (RaidBerserkerBuffs.IsActive(player, skill))

            {

                if (skill == SkillId.Frenzy)
                {
                    player.FrenzyTime = 0f;
                    _lastBasicTimes[player.Id] = float.NegativeInfinity;
                    _lastBasicFrenzy[player.Id] = false;
                }
                else
                {
                    player.BerserkTime = 0f;
                }

                player.Cooldowns[index] = def.Cooldown * RaidSetEffects.SkillCooldownRate(player, def); // 2026-12-02 equipment cool time

                CancelPlayerAction(player);

                player.AttackTime = .1f;

                Emit("BuffOff", player.Position, index, player.Id);

                return true;

            }

            if (skill == SkillId.BloodSnatch && RaidVpEffects.Choice(player, skill) == 2 && !TrySnatchTarget(player))
            {
                return false;
            }

            player.RestoredPalmArmored = false;
            player.RestoredPalmBraced = skill == Palm.Id && facingBeforeInput != 0 && move.x * facingBeforeInput < -.01f;

            if (player.RestoredPalmBraced)
            {
                player.Facing = facingBeforeInput;
            }

            if (skill == SkillId.OutrageBreak && facingBeforeInput != 0)
            {
                player.Facing = facingBeforeInput;
            }

            player.SkillLeapKind = skill;

            player.SkillLeapAge = skill == SkillId.OutrageBreak || skill == SkillId.BloodSnatch ? 0f : -1f;

            player.RestoredNenChainStep = nenStep;
            player.RestoredNenStompContact = false;

            if (hiddenSnatcher)
            {
                ReleaseDarkTemplarSkill(player, SkillBook.Get((SkillId)player.RestoredDarkHideSkill));
            }

            player.RestoredDarkVariant = darkVariant;

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar && def.SourceListIndex == 6)
            {
                player.StunTime = 0f;
            }

            BeginPlayerAction(player, skill);
            def = SkillBook.CastScaled(player, skill, def); // 2026-11-30 the latched cast-speed phase (RaidCastSpeed.cs)
            RestoreDarkTemplarCast(player, def);

            if (hiddenSnatcher && def.SourceListIndex == 106)
            {
                player.Invulnerable = Math.Max(player.Invulnerable, def.Duration / player.ActionRate);
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 3)
            {
                WarpFromHit(player, move);
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == ElementalistEngineSource.BlinkSkillIndex)
            {
                BlinkMove(player, move);
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 365)
            {
                player.RestoredKeepFailed = false;
            }

            if (def.OwnerJob == player.Job && def.SourceListIndex == 190)
            {
                player.RestoredDownUntil = 0;
                player.StunTime = 0;
                player.RestoredQuickStart = TickIndex;
                player.RestoredQuickRise = 0;
                player.ActionRate = 1f;
                player.Invulnerable = Math.Max(player.Invulnerable, 2 * FixedStep);
            }

            if (def.ShowtimeEligible)
            {
                def = SkillBook.For(player, skill);
            }

            BeginAirLantern(player, def);

            if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 55)
            {
                RestartThunderWindow(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist && (def.SourceListIndex == 59 || def.SourceListIndex == 74))
            {
                player.RestoredChannelButton = false;
                player.RestoredAim = Vector2.zero;
                player.RestoredArcticPhase = -1;
                player.RestoredArcticRate = 100;

                if (def.SourceListIndex == 74)
                {
                    BeginAstralStorm(player);
                }
            }

            if (def.JumpPowerBonus > 0f || def.ShowtimeCastSpeed > 0f)
            {
                int until = TickIndex + SourceBuffTicks((RaidAnimEdits.Any ? RaidAnimEdits.WarpedLock(def) : def.Lock) / player.ActionRate) + SourceBuffTicks(def.BuffSeconds);

                if (def.JumpPowerBonus > 0f)
                {
                    player.JumpPowerUntilTick = until;
                }
                else
                {
                    player.ShowtimeUntilTick = until;
                }
            }

            if (skill == SkillId.OutrageBreak)
            {
                player.OutrageSequence = player.ActionSequence;
                player.OutrageOrigin = player.Position;
                player.OutrageLanding = FindOutrageLanding(player, move);
            }

            player.ActionOverkillFinish = finishOverkill;

            if (skill == SkillId.ExtremeOverkill && !finishOverkill)
            {

                player.Cooldowns[index] = def.Cooldown * RaidSetEffects.SkillCooldownRate(player, def); // 2026-12-01 16207

                PieceSpendMp(player, def);
                ApplyAwakeningLink(player, def);

                player.OverkillTime = 65f;
                player.OverkillAge = 0f;

                // v138: the summon plays the PC cast chain hellbentercast1 + 2 (RaidPcSkills "awaken1arm"): its length and held-pose lock

                var arm = RaidPcSkills.Find("awaken1arm");

                player.ActionDuration = arm != null ? arm.Length : .45f;
                player.AttackTime = (arm != null ? arm.Lock : .4f) / player.ActionRate;

                player.LungeTime = 0f;

                Emit("Skill", player.Position, index, player.Id);

                return true;

            }

            if (finishOverkill)
            {
                player.OverkillTime = player.OverkillAge = 0f;
            }

            if (player.ActionDashAttack)
            {
                def = RaidDashAttack.Attack;
            }
            else if (player.ActionFrenzy)
            {
                def = RaidFrenzy.Attack(player.BasicComboStep);
            }
            else if (skill == SkillId.Basic && (int)player.Job >= 2)
            {
                def = SkillBook.For(player, skill);
            }

            bool triple = RaidTripleSlash.Is(skill);

            if (!finishOverkill && !triple && !darkFollow && !nenFollow)
            {
                VpSpendCooldown(
                    player,
                    index,
                    vp,
                    def.Cooldown / (skill == SkillId.Basic
                        ? player.ActionRate
                        : 1f) * RaidBerserkerBuffs.CooldownMul(
                            player,
                            skill) * RaidSetEffects.SkillCooldownRate(player, def)); // 2026-12-01 16207 awakening cool times
            }

            if (!finishOverkill && !triple && !darkFollow && !nenFollow)
            {
                ApplyAwakeningLink(player, def); // 2026-12-02 awakening cool time link
            }

            player.AttackTime = Math.Max(RaidAnimEdits.Any ? RaidAnimEdits.WarpedLock(def) : def.Lock, ManualBuffCast(skill)) / player.ActionRate;

            if (!finishOverkill && !tripleNext && !darkFollow && (!nenFollow || def.SourceListIndex == 84))
            {
                PieceSpendMp(player, def);
            }

            bool tripleFifth = triple && RaidTripleSlash.Begin(player, tripleNext);

            if (!tripleNext && !darkFollow)
            {
                VpOnCast(player, skill, def, vp);
            }

            if (!tripleNext && !darkFollow)
            {
                ElementOnCast(player, skill); // 2026-11-21 얼음 공주 necklace [casting] (RaidSimulation.Elements.cs)
            }

            if (def.Invulnerable > 0f)
            {
                player.Invulnerable = Mathf.Max(player.Invulnerable, def.Invulnerable / player.ActionRate);
            }

            CastSkillInvincible(player, def); // 2026-12-08 code-set times from the cast (RaidSimulation.SkillInvincible.cs)
            HoldAwakeningInvincible(
                player,
                def); // 2026-12-01 awakenings are invulnerable while cast (RaidSimulation.AwakeningInvincible.cs)

            // 2026-11-20 "스킬 값을 원작 %로 재구성": hit.Damage is the original % / 100 (RaidSkillRates); AttackTerm is the original attack x

            //  stat term in original damage units. The Dawn PlayerDamageScale (1.5) is gone; PhysicalAttack / 100 stays only as a fixture

            //  knob (RaidPcLoadout.Apply and the default set it to 100 = x1 in every live raid).

            bool frenzyThrust = player.Job == CharacterJob.Berserker && skill == SkillId.Thrust && player.FrenzyTime > 0f;
            float multiplier = CastDamageMultiplier(player, skill, def, vp, frenzyThrust);

            float basicRate = RaidSkillRates.BasicHit(player); // the basic attack's original % by combo step / Frenzy / dash

            if (skill == SkillId.Khazan)
            { // v140 the summon appears at khazan.ani's SM_GHOST_KAZHAN frame and stays 12 s (RaidPcLoadout)

                player.KazanStartTick = TickIndex + (int)Math.Ceiling(RaidPcLoadout.KazanSummonAt / Mathf.Max(
                    .01f,
                    player.ActionRate) / FixedStep - .0001f);

                player.KazanUntilTick = player.KazanStartTick + (int)Math.Round(RaidPcLoadout.KazanSeconds / FixedStep);
                player.KazanPos = player.Position;

            }

            if (ManualBuffCast(skill) == 0f)
            {
                ApplyMuseSong(player, skill);
            }

            player.LungeTime = def.AdvanceUntil / player.ActionRate;
            player.LungeSpeed = def.Advance * player.Facing * player.ActionRate;
            player.LungeDelay = def.AdvanceDelay / player.ActionRate;

            player.LungeDecel = 0f;
            RaidPcLunge.Begin(player, def, move.x); // 2026-12-10 the original's own move stages (RaidPcSkills.cs RaidLungeStage)

            if (skill == SkillId.Basic && player.Job == CharacterJob.FemaleNenMaster)
            {
                StartNenBasicStep(player, def, move, facingBeforeInput != 0 ? facingBeforeInput : player.Facing);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 84 && nenStep < 4)
            {
                float rate = player.ActionRate;
                float sourceSpeed = nenStep == 3 ? 600f : 1200f;
                player.LungeSpeed = player.Facing * sourceSpeed * SourceWorldX * rate;
                player.LungeDecel = player.Facing * 10000f * SourceWorldX * rate * rate;
                player.LungeTime = sourceSpeed / 10000f / rate;
            }

            if (skill == SkillId.FatalBlood && RaidVpEffects.Choice(player, skill) == 1 && move.x * player.Facing > .1f)
            {
                player.LungeDelay = 0f;
                player.LungeTime = .20f / player.ActionRate;
                player.LungeSpeed = player.Facing * 750f * SourceWorldX * player.ActionRate;
            }

            if (triple)
            {
                RaidTripleSlash.Step(player);
            }

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar && def.SourceListIndex == 2)
            {
                float rate = player.ActionRate;
                player.LungeDelay = (darkVariant == 0 ? .06f : 0f) / rate;
                player.LungeTime = System.Math.Min(def.Duration, 800f / 1400f) / rate;
                player.LungeSpeed = player.Facing * 800f * SourceWorldX * rate;
                player.LungeDecel = player.Facing * 1400f * SourceWorldX * rate * rate;
            }

            int hitIndex = 0;
            int plainBasicStep = skill == SkillId.Basic && player.Job != CharacterJob.Muse
                && !player.ActionFrenzy && !player.ActionDashAttack && !player.ActionAirborne ? player.BasicHitStep + 1 : 0;

            if (skill == SkillId.Basic && player.Job == CharacterJob.FemaleDarkTemplar &&
               (player.ActionAirborne || player.RestoredDarkDashBasic))
            {
                plainBasicStep = player.ActionAirborne ? 5 : 4;
            }

            if (skill == SkillId.Basic && RaidNenTiger.Active(player))
            {
                plainBasicStep = 20 + RaidNenTiger.Step(player);
            }
            else if (skill == SkillId.Basic
                && player.Job == CharacterJob.FemaleNenMaster
                && (player.ActionAirborne || player.RestoredNenDashBasic))
            {
                plainBasicStep = player.ActionAirborne ? 29 : 28;
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && player.RestoredNenChainStep > 1)
            {
                plainBasicStep = player.RestoredNenChainStep;
            }

            float diveLanding = 0f;

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar && def.SourceListIndex == 7)
            {
                diveLanding = BeginDarkDive(player);
            }

            if (def.DarkSearchDepth > 0f)
            {
                BeginDarkSearch(player, def, multiplier, player.ActionRate);
            }
            else if (def.AssimilateMode == 2)
            {
                BeginAssimilateFlame(player, def, multiplier, MuseRules.RangeMultiplier(player, TickIndex) * vp.Range * SetRange(player));
            }
            else if (def.OwnerJob == CharacterJob.FemaleElementalist && def.SourceListIndex == 25)
            {
                PrepareHodorContract(player, multiplier);
            }
            else if (skill == SkillId.HopSmash)
            {
                player.HopState = 1;
                player.HopCharge = 0f;
            } // v138 its hits start with the jump (StartHopJump)

            else
            {
                var animEdit = RaidAnimEdits.Any ? RaidAnimEdits.Find(def) : null; // 2026-12-08 edited timing (RaidAnimEdits.cs)

                foreach (HitSpec hit in def.Hits)
                {
                    for (int n = 0; n < Mathf.Max(1, hit.Repeat); n++)

                    {

                        if (tripleFifth && hitIndex > 0)
                        {
                            break; // the 5th slash is one hit ([damage info] attack2), not attack1's two
                        }

                        Vector2 offset = new Vector2(hit.Offset.x * player.Facing, hit.Offset.y);
                        float zoneRate = player.ActionRate;
                        int hitSpecIndex = animEdit == null ? -1 : System.Array.IndexOf(def.Hits, hit);
                        float hitDelay = (animEdit == null ? hit.Delay : RaidAnimEdits.HitDelay(animEdit, hitSpecIndex, hit.Delay)) + n * hit.Interval;
                        float hitActive = animEdit == null ? hit.Active : RaidAnimEdits.HitActive(animEdit, hitSpecIndex, hit.Active);

                        if (skill == SkillId.BloodSword)
                        {
                            hitDelay = RaidPcSkills.BerserkerSpawnTime(skill, RaidVpEffects.Choice(player, skill), hitDelay);
                        }

                        if (diveLanding > 0f)
                        {
                            if (hit == def.Hits[0] && hitDelay >= diveLanding)
                            {
                                continue;
                            }

                            if (hit == def.Hits[1])
                            {
                                hitDelay = diveLanding;
                                hitIndex = def.Hits[0].Repeat;
                            }
                        }

                        if (skill == SkillId.RagingFury)
                        {
                            hitDelay = RaidRagingFury.WorldTime(hitDelay, player.ActionRate);
                            zoneRate = 1f;
                        }
                        else if (hit.Detach >= 0f)
                        {
                            // 2026-12-10 a passive object the original plays at 100 % (HitSpec.Detach): the cast clock up to its creation,
                            //  real time after it -- the zone runs on the real clock like Raging Fury's objects
                            //  (Blood Sword VP1 creates the explosion at the earlier event: the creation time moves with the hit)
                            float detachAt = skill == SkillId.BloodSword
                                ? RaidPcSkills.BerserkerSpawnTime(skill, RaidVpEffects.Choice(player, skill), hit.Detach)
                                : hit.Detach;
                            float made = animEdit != null && animEdit.Warp.Length > 0 ? RaidAnimEdits.Warp(animEdit, detachAt) : detachAt;
                            hitDelay = made / player.ActionRate + System.Math.Max(0f, hitDelay - detachAt);
                            zoneRate = 1f;
                        }

                        // the zone runs on its own clock: start / last at the edited (warped) times; hitDelay stays in original time
                        float zoneDelay = hitDelay, zoneActive = hitActive;

                        if (animEdit != null && animEdit.Warp.Length > 0 && skill != SkillId.RagingFury && hit.Detach < 0f)
                        {
                            zoneDelay = RaidAnimEdits.Warp(animEdit, hitDelay);
                            zoneActive = RaidAnimEdits.Warp(animEdit, hitDelay + hitActive) - zoneDelay;
                        }

                        int elementChoice = player.Job == CharacterJob.FemaleElementalist && def.OwnerJob == player.Job
                            ? RaidVpEffects.Choice(player, skill)
                            : 0;
                        bool upperMagic = player.Job == CharacterJob.FemaleElementalist
                            && !player.RestoredElementPotentialOff
                            && SkillBook.HasUpperElementOption(def);
                        float upperArea = upperMagic && def.SourceListIndex == 27 && elementChoice != 2 ? 1.10f : 1f;
                        AddCastZone(new AttackZone

                        {

                            Center = (skill == SkillId.OutrageBreak ? player.OutrageLanding : player.Position) + offset,
                            HalfSize = hit.Half * upperArea * MuseRules.RangeMultiplier(player, TickIndex) * vp.Range * SetRange(player),
                            Radius = hit.Radius * upperArea * MuseRules.RangeMultiplier(player, TickIndex) * vp.Range * SetRange(player),
                            Shape = hit.Shape,
                            NoDown = vp.NoDown,

                            Telegraph = hit.Telegraph,
                            ActiveTime = zoneActive,
                            Recovery = hit.Recovery,
                            Damage = (basicRate > 0f ? basicRate : hit.Damage) * multiplier * (tripleFifth
                                ? RaidTripleSlash.FifthScale
                                : 1f),

                            IndependentAttack = frenzyThrust,
                            Tag = def.Name,
                            Velocity = new Vector2(hit.Velocity.x * player.Facing, hit.Velocity.y),

                            FromPlayer = true,
                            RoomId = player.RoomId,
                            OwnerId = player.Id,
                            SourceAction = player.ActionSequence,
                            RestoredDarkVariant = darkVariant,
                            RestoredElementPotential = upperMagic,
                            ElementEvolution = elementChoice,
                            RestoredGateElementMask = elementChoice == 2 && def.SourceListIndex == 34 ? 15 : 0,
                            RestoredAirLantern = def.AirLantern,
                            RestoredLanternHeightPx = def.AirLantern ? player.JumpHeight * 65f + AirLanternSource.OriginHeight : 0f,
                            RestoredAssimilate = def.AssimilateMode,
                            RestoredThunderStrike = def.LearnedThunderStrike,
                            HitIndex = def.HitIndexBase + hitIndex++,
                            PlainBasicStep = plainBasicStep,
                            Skill = index,
                            Facing = player.Facing,
                            Follow = skill != SkillId.OutrageBreak && (hit.Follow || hit.FollowToStart),
                            Offset = offset,

                            PlaybackRate = zoneRate,
                            Age = -zoneDelay - (skill == SkillId.OutrageBreak ? FixedStep * player.ActionRate : 0f),
                            BoxEntry = skill == SkillId.BrutalCrusher && RaidVpEffects.Choice(player, skill) == 1
                                ? -1
                                : elementChoice > 0 && ElementChangesFootprint(def.SourceListIndex, elementChoice)
                                    ? -1
                                    : RaidPlayerAttackBoxes.Bind(def.Key, System.Array.IndexOf(def.Hits, hit), hit),
                            BoxHeightPx = CasterLiftHitHeightPx(player, def, hitDelay)

                        }, gates);

                    }
                }
            }

            if (def.OwnerJob == CharacterJob.FemaleDarkTemplar)
            {
                FinishDarkEvolutionCast(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster)
            {
                PrepareNenEvolution(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleElementalist)
            {
                FinishElementEvolutionCast(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 67)
            {
                StartNenFlowers(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 9)
            {
                PrepareNenSuplexThunder(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 8)
            {
                AimNenClone(player, def);
                StartNenIllusion(player, def);
            }

            if (player.Job == CharacterJob.Muse)
            {
                StartMuseVp(player, skill, def, vp, multiplier); // 2026-12-10 Muse VP2 stage / session (+ auto Busking) / camera flash
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster)
            {
                TryShootNenOrbit(player, def);
            }

            if (def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 110)
            {
                AimNenDragons(player, def);
            }

            if (skill == SkillId.BloodSword && !vp.AlwaysExplode && RaidPcSkills.Has(def.Key)) // v141 the thrust must reach an enemy
            {
                foreach (var z in Zones)
                {
                    if (z.FromPlayer && z.OwnerId == player.Id && z.SourceAction == player.ActionSequence && z.Skill == index)

                    {
                        z.Gate = true;
                        z.GateOffset = RaidPcSkills.BloodSwordThrustOffset;
                        z.GateHalf = RaidPcSkills.BloodSwordThrustHalf;
                    }
                }
            }

            Emit("Skill", player.Position, index, player.Id);

            return true;

        }



        float CastDamageMultiplier(PlayerState p, SkillId id, SkillDef def, VpEffect vp, bool frenzyThrust = false)
        {
            float jobRate = RaidTestJobPassives.DamageMultiplier(p.Job, def, p.RestoredMightyRune);

            switch (p.Job)
            {
                case CharacterJob.Berserker:
                    jobRate *= RaidBerserkerBuffs.DamageMul(p, id);
                    break;
                case CharacterJob.Muse:
                    jobRate *= MuseRules.PassiveDamage(id) * SoloMuseDamageMul(p);
                    break;
                case CharacterJob.FemaleDarkTemplar:
                    jobRate *= DarkTemplarCastDamage(p);
                    break;
                case CharacterJob.FemaleElementalist:
                    jobRate *= ElementBurnBonus(p);
                    if (!def.SourcePhysicalAttack && id != SkillId.Basic)
                    {
                        jobRate *= 1.42f;
                    }

                    break;
                case CharacterJob.FemaleNenMaster:
                    if (RaidNenTiger.Active(p))
                    {
                        jobRate *= 1.24f;
                    }

                    break;
            }

            if (frenzyThrust)
            {
                jobRate *= RaidSkillRates.FrenzyThrustRate;
            }

            jobRate *= RaidSetEffects.SkillDamageRate(p, def); // 2026-12-01 16207 리미터 해제 (awakening Lv50 / 85 / 100 +10 / 50 / 60 %)
            return RaidPcLoadout.AttackTerm(this, p, def.SourcePhysicalAttack, frenzyThrust) * (p.PhysicalAttack / 100f)
                * jobRate * RaidNenPartyRules.Damage(p) * vp.Damage * (vp.Charges > 0 ? vp.ChargeDamage : 1f)
                * NabelRaidDamageMultiplier * NabelClashDamageMultiplier(p);
        }

        float PartyAdjustedDamage(float damage, PlayerState owner, AttackZone zone)
        {
            if (owner == null || !zone.FromPlayer || damage <= 0)
            {
                return damage;
            }

            if (owner.MuseBuffs.TempoUntil <= TickIndex && owner.MuseBuffs.AwakeningUntil <= TickIndex)
            {
                return damage;
            }

            float absolute = ZoneAbsolutePart(zone);

            if (absolute >= damage)
            {
                return damage;
            }

            bool physical = false;

            if (zone.Skill >= 0 && zone.Skill < SkillBook.Count)
            {
                var def = zone.Skill == (int)SkillId.Basic
                    ? SkillBook.BasicForStep(owner.Job, zone.PlainBasicStep)
                    : SkillBook.Get((SkillId)zone.Skill, owner.Job);
                // Thunder following Nen Suplex uses the magical attack term.
                physical = def.SourcePhysicalAttack
                    && !(owner.Job == CharacterJob.FemaleNenMaster && def.SourceListIndex == 9 && zone.HitIndex >= 3);
            }

            float rate = MuseRules.DamageMultiplier(
                owner,
                TickIndex,
                physical,
                RaidPcLoadout.StrBonus(this, owner),
                zone.IndependentAttack);
            return absolute + (damage - absolute) * rate;
        }

        static float ManualBuffCast(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Berserk:
                case SkillId.Frenzy:
                    return .5f;
                case SkillId.MuseMainStar:
                case SkillId.MuseLovelyTempo:
                    return .3f;
                default:
                    return 0f;
            }
        }

        void FinishMaintenanceCast(PlayerState p, float next)
        {
            float release = ManualBuffCast(p.ActiveSkill);

            if (release <= 0 || p.ActionDuration <= 0 || p.ActionElapsed >= release || next < release ||
                p.Hp <= 0 || p.Departed || p.Disconnected || p.StunTime > 0)
            {
                return;
            }

            var def = SkillBook.Get(p.ActiveSkill);

            if (p.ActiveSkill == SkillId.Berserk)
            {
                p.BerserkTime = def.BuffSeconds;
            }
            else if (p.ActiveSkill == SkillId.Frenzy)
            {
                p.FrenzyTime = def.BuffSeconds;
            }
            else
            {
                ApplyMuseSong(p, p.ActiveSkill);
            }
        }

        static float BuffRelease(CharacterJob job, SkillDef d)
        {
            float release = ManualBuffCast(d.Id);

            if (release > 0 || d.OwnerJob != job)
            {
                return release;
            }

            if (d.JumpPowerBonus > 0 || d.ShowtimeCastSpeed > 0)
            {
                return d.Lock;
            }

            if (job == CharacterJob.FemaleDarkTemplar && d.SourceListIndex == 76)
            {
                return .5f;
            }

            if (job == CharacterJob.FemaleElementalist && (d.SourceListIndex == 29 || d.SourceListIndex == 33 || d.SourceListIndex == 37))
            {
                return d.ReleaseAt > 0 ? d.ReleaseAt : d.Duration;
            }

            if (job == CharacterJob.FemaleNenMaster && (d.SourceListIndex == 30 || d.SourceListIndex == 36 || d.SourceListIndex == 79))
            {
                return d.Duration;
            }

            return 0f;
        }

        // equipment cast speed (RaidPcLoadout.Apply -> CastSpeedScale) + the all-speed terms the buff casts used + the set procs' cast speed
        // attack speed of a new action (BeginPlayerAction latches RaidActionTempo.Rate of it): equipment + 다크 마크 (Dark Ray VP 2) + decoy +
        //  the party / Berserker buffs + passives + set procs, x Muse 해피한 기분 x VP speed
        float AttackRateBase(PlayerState player)
        {
            float darkMarkSpeed = player.Job == CharacterJob.FemaleDarkTemplar
                && RaidVpEffects.Choice(player, SkillBook.DarkRay.Id) == 2
                && DarkMarkActive(player)
                ? .15f
                : 0f;
            return (player.AttackSpeedScale + darkMarkSpeed + DecoySpeed(player) + RaidNenPartyRules.SpeedBonus(player) + RaidBerserkerBuffs.SpeedBonus(player) + PassiveAttackSpeed(player) + SetAttackSpeedBonus(player)) * MuseRules.SpeedMultiplier(
                player,
                TickIndex) * VpSpeed(player);
        }

        // 2026-12-11 캐릭터 정보 창 (user: "인던전에서 오른걸로 ... 가산수치 들어가면 초록"): the speeds a player has right now, as the multiplier
        //  the simulation uses (1 = 100 %). Display only: attack / cast are the same expressions BeginPlayerAction / CastRateBase use; move
        //  repeats the walk step's factor (that step is left untouched so its float order stays the same).
        public float LiveAttackRate(PlayerState player) => AttackRateBase(player);

        public float LiveCastRate(PlayerState player) => CastRateBase(player);

        public float LiveMoveRate(PlayerState player) =>
            (player.MoveSpeedScale + (InNenTigerAura(player) ? .15f : 0f) + DecoySpeed(player) + RaidBerserkerBuffs.SpeedBonus(player) + PassiveMoveSpeed(player) + SetMoveSpeedBonus(player))
            * MuseRules.SpeedMultiplier(player, TickIndex) * VpSpeed(player) * (TickIndex < player.ElementVeilUntil ? 1.15f : 1f) * NabelSm2SpeedRate(player) * BakalMainSpeed(player) * (1f - ErgonP3MoveCut(player)); // 2026-12-12 p3 time-bullet slow

        float CastRateBase(PlayerState player) =>
            Math.Max(
                .1f,
                player.CastSpeedScale + RaidNenPartyRules.SpeedBonus(player) + PassiveCastSpeed(player) + SetCastSpeedBonus(player)) * MuseRules.SpeedMultiplier(
                    player,
                    TickIndex) * VpSpeed(player);

        public static float BuffCastProgress(PlayerState p)
        {
            if (p == null || p.Hp <= 0 || p.Departed || p.Disconnected || p.ActionDuration <= 0 || p.StunTime > 0)
            {
                return -1f;
            }

            float release = BuffRelease(p.Job, SkillBook.For(p, p.ActiveSkill));
            return release > 0 && p.ActionElapsed < release ? p.ActionElapsed / release : -1f;
        }

        private void BeginPlayerAction(PlayerState player, SkillId skill)

        {

            // Latch the stance for this attack so buff expiry cannot swap its motion halfway through.

            player.RestoredNenDashBasic = player.Job == CharacterJob.FemaleNenMaster && skill == SkillId.Basic && player.Running;
            player.RestoredDarkDashBasic = skill == SkillId.Basic && player.Job == CharacterJob.FemaleDarkTemplar && player.Running;
            player.RestoredNenTigerDash = skill == SkillId.Basic && RaidNenTiger.Active(player) && player.Running;
            player.ActionDashAttack = player.Job == CharacterJob.Berserker && skill == SkillId.Basic && player.Running;

            if (player.Running)
            {
                _runBlocked[player.Id] = true;
            }

            player.Running = false;

            player.ActionFrenzy = player.Job == CharacterJob.Berserker
                && skill == SkillId.Basic
                && !player.ActionDashAttack
                && RaidFrenzy.GroundCombo(player);

            if (skill == SkillId.Basic)

            {

                bool reset = player.ActionDashAttack
                    || Elapsed - _lastBasicTimes[player.Id] > .8f
                    || _lastBasicFrenzy[player.Id] != player.ActionFrenzy;

                player.BasicComboStep = reset
                    ? 0
                    : (player.BasicComboStep + 1) % (player.ActionFrenzy
                        ? RaidFrenzy.ComboCount
                        : (RaidNenTiger.Active(player) ? 5 : SkillBook.GroundComboCount(player.Job)));

                // 2026-11-20 original %: the combo step now chooses the hit's % (RaidSkillRates.BasicHit). BasicComboStep is presentation

                //  metadata (SimulationChecks.PresentationIsolation alters it), so the damage step keeps its own counter with the same rule.

                player.BasicHitStep = reset
                    ? 0
                    : (player.BasicHitStep + 1) % (player.ActionFrenzy
                        ? RaidFrenzy.ComboCount
                        : (RaidNenTiger.Active(player) ? 5 : SkillBook.GroundComboCount(player.Job)));

                _lastBasicTimes[player.Id] = player.ActionDashAttack ? float.NegativeInfinity : Elapsed;

                _lastBasicFrenzy[player.Id] = player.ActionFrenzy;

            }

            // Awakening cinematics use their authored real-time schedule; other attacks share one latched rate.

            player.ActionRate = RaidActionTempo.Rate(skill, AttackRateBase(player)); // v139 + Reckless / Pinch attack speed

            // 2026-11-30 cast speed (user: "이동 공격 캐스팅 속도들 방어구 스텟 영향받도록"): a buff cast runs wholly on the cast rate; a skill
            //  with a source casting phase (SkillBook.HasCastPhase) keeps ActionRate and latches the cast-phase factor (RaidCastSpeed.cs).
            player.ActionCastScale = 1f;

            if (BuffRelease(player.Job, SkillBook.For(player, skill)) > 0f)
            {
                player.ActionRate = CastRateBase(player) * RaidActionTempo.PlayerTempo; // 2026-12-03 player tempo x0.75 (RaidActionTempo.cs)
            }
            else if (SkillBook.HasCastPhase(player.Job, skill))
            {
                float cast = RaidActionTempo.Rate(skill, CastRateBase(player));
                player.ActionCastScale = SkillBook.QuantizeCastScale(player.ActionRate / Math.Max(.01f, cast));
            }

            if (player.Job == CharacterJob.FemaleNenMaster && SkillBook.Get(skill).OwnerJob == player.Job && SkillBook.Get(skill).SourceListIndex == 110)
            {
                player.ActionRate = NenDragonSourceRate(CastRateBase(player)) * RaidActionTempo.PlayerTempo;
                player.ActionCastScale = 1f;
            }
            else if (player.Job == CharacterJob.FemaleNenMaster
                && skill != SkillId.Basic
                && SkillBook.Get(skill).OwnerJob == player.Job
                && SkillBook.Get(skill).Tier == 0
                && NenSourceBodyRate(SkillBook.Get(skill).SourceListIndex, RaidVpEffects.Choice(player, skill), CastRateBase(player), out float nenRate, out float nenCastRate))
            {
                // 2026-12-10 the other Nen Master skills whose class sets its own body ANI rate (RaidSimulation.NenEvolution.cs):
                //  cast speed / a fixed rate / by state (the cast-speed states stretched by RaidCastSpeed.NenCastWindows)
                player.ActionRate = nenRate * RaidActionTempo.PlayerTempo;
                player.ActionCastScale = nenCastRate > 0f ? SkillBook.QuantizeCastScale(nenRate / nenCastRate) : 1f;
            }
            else if (skill != SkillId.Basic
                && SourceCastBodyRate(player.Job, SkillBook.Get(skill, player.Job), CastRateBase(player), out float sourceCastRate))
            {
                // 2026-12-11 Berserker / Muse / Dark Templar skills whose original class sets the body ANI rate from the cast speed stat
                //  (RaidSimulation.SourceCastRate.cs, Research/cast-speed-all-jobs-20261211): source rate x the player tempo
                player.ActionRate = sourceCastRate * RaidActionTempo.PlayerTempo;
                player.ActionCastScale = 1f;
            }

            player.ActionShowtime = SkillBook.IsShowtimeAction(skill)
                && SourceBuffActive(player.ShowtimeUntilTick, SkillBook.Showtime.BuffSeconds);
            player.ActiveSkill = skill;
            player.MotionSkill = skill;

            player.ActionSequence++;
            player.VpBerserkerHeldTicks = 0;

            player.ActionFacing = player.Facing;

            // Jump launch precedes the first height integration in this tick.

            player.ActionAirborne = player.JumpHeight > 0f || player.JumpVelocity > 0f;

            player.ActionElapsed = 0f;

            player.ActionDuration = RaidAnimEdits.DurationOf(CurrentActionDef(player, skill)); // v142 VP variant length; 2026-12-08 edited length

        }



        private void UpdateObjectCharge(PlayerState player, PlayerCommand command)
        {
            if (command == null || !command.SkillHold)
            {
                return;
            }

            var def = SkillBook.For(player, player.ActiveSkill);

            if (def.ChargeFullAt <= def.ReleaseAt)
            {
                return;
            }

            float dt = FixedStep * player.ActionRate;
            float held = Mathf.Max(0f, player.ActionDuration - def.Duration);
            float release = def.ReleaseAt + held;

            // Both clocks start on the cast tick. Once this edge passes, another key press cannot re-arm the spell.
            if (player.ActionElapsed + dt < release - .00001f || player.ActionElapsed > release + .00001f)
            {
                return;
            }

            float chargeTime = Mathf.Max(.0001f, def.ChargeFullAt - def.ReleaseAt);
            float oldPhase = Mathf.Clamp(held / chargeTime, 0f, 1f), newPhase = Mathf.Clamp((held + dt) / chargeTime, 0f, 1f);
            bool nenBall = def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 12;

            if (nenBall && oldPhase < .9999f && newPhase >= .9999f)
            {
                // The full projectile uses the separate rank-1 passive's MP/cooldown entry.
                const float extraMp = 40f - 15f;

                if (player.Mp < extraMp)
                {
                    return;
                }

                player.Mp -= extraMp;
                player.Cooldowns[(int)def.Id] += 3f - 1f;
            }

            float range = (1f + (def.FullChargeScale - 1f) * newPhase) / (1f + (def.FullChargeScale - 1f) * oldPhase);
            float lifetime = (1f + (def.FullChargeLifetimeScale - 1f) * newPhase) / (1f + (def.FullChargeLifetimeScale - 1f) * oldPhase);

            foreach (var zone in Zones)
            {
                if (!zone.FromPlayer
                    || zone.OwnerId != player.Id
                    || zone.SourceAction != player.ActionSequence
                    || zone.Skill != (int)def.Id)
                {
                    continue;
                }

                var h = zone.RestoredAssimilate == 1 || zone.ElementEvolution > 0
                    ? SkillBook.AssimilateHit(def, zone.HitIndex)
                    : SkillBook.HitFor(zone.Skill, zone.HitIndex);

                if (h == null || h.Delay + .00001f < def.ReleaseAt || zone.Age >= 0f)
                {
                    continue;
                }

                if (nenBall && newPhase > oldPhase)
                {
                    zone.Damage *= (1f + 1.31f * newPhase) / (1f + 1.31f * oldPhase);
                    //  at full charge only (charge >= 100); a partial charge keeps static[1] (only the life grows, linearly)
                    zone.Velocity *= (newPhase >= .9999f ? 1.70f : 1f) / (oldPhase >= .9999f ? 1.70f : 1f);
                }

                zone.RestoredChargeFraction = newPhase;
                zone.HalfSize *= range;
                zone.Radius *= range;

                if (def.ChargeScalesOffset)
                {
                    zone.Center = player.Position + (zone.Center - player.Position) * range; // 2026-12-01 Elemental Quake distance x size
                }

                if (def.FullChargeLifetimeScale != 1f && !(def.SourceListIndex == 15 && zone.HitIndex == 1))
                {
                    float previousLife = zone.ActiveTime;
                    zone.ActiveTime *= lifetime;

                    if (def.SourceListIndex == 18 && zone.HitIndex == 1)
                    {
                        float extra = zone.ActiveTime - previousLife;
                        zone.Age -= extra;
                        zone.Center.x -= zone.Velocity.x * extra;
                    }
                }

                // hold the zone for this tick on the zone's own clock (2026-12-10: a detached object zone runs at 1, HitSpec.Detach;
                //  the other zones run at the caster's rate, where this is dt as before)
                zone.Age -= zone.PlaybackRate == 1f && h.Detach >= 0f ? FixedStep : dt;
            }

            player.ActionDuration += dt;
            player.AttackTime += FixedStep;
        }

        private void CancelPlayerAction(PlayerState player)

        {
            if (player.JumpPowerUntilTick > 0 && !SourceBuffActive(player.JumpPowerUntilTick, 20f) && player.JumpPowerUntilTick > TickIndex)
            {
                player.JumpPowerUntilTick = 0;
            }

            if (player.ShowtimeUntilTick > 0
                && !SourceBuffActive(player.ShowtimeUntilTick, SkillBook.Showtime.BuffSeconds)
                && player.ShowtimeUntilTick > TickIndex)
            {
                player.ShowtimeUntilTick = 0;
            }

            if (player.OutrageSequence > 0 && player.OutrageSequence == player.ActionSequence &&
                            player.SkillLeapKind == SkillId.OutrageBreak && player.SkillLeapAge >= 0f && player.SkillLeapAge < RaidOutrage.Impact)
            {
                int seq = player.OutrageSequence;
                Zones.RemoveAll(z => z.FromPlayer
                    && z.OwnerId == player.Id
                    && z.SourceAction == seq
                    && z.Skill == (int)SkillId.OutrageBreak);
                player.OutrageSequence = 0;
            }

            CancelNenWindup(player);

            if (player.RestoredHodorSpawnTick > 0
                && player.RestoredHodorOriginSequence == player.ActionSequence
                && player.ActionElapsed < Hodor.ReleaseAt)
            {
                player.RestoredHodorSpawnTick = 0;
            }

            CancelElementalistWindup(player);

            if (player.ActionDuration > 0f && SkillBook.Get(player.ActiveSkill).ChargeFullAt > 0f)
            {
                Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == player.Id && z.SourceAction == player.ActionSequence &&
                                z.Skill == (int)player.ActiveSkill && z.Age < 0f && !(z.RestoredAirLantern
                                    && player.RestoredAirLanternPhase == 2));
            }

            if (player.ActiveSkill == SkillId.BrutalCrusher || player.ActiveSkill == SkillId.BloodyRave)
            {
                Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == player.Id && z.Skill == (int)player.ActiveSkill &&
                                z.SourceAction == player.ActionSequence && z.Age < 0f &&
                                (player.ActiveSkill == SkillId.BloodyRave || player.ActionElapsed < SkillBook.Get(SkillId.BrutalCrusher).Hits[0].Delay));
            }

            player.ActionElapsed = player.ActionDuration = 0f;

            player.ActionOverkillFinish = false;

            player.SkillLeapAge = -1f;

        }



        private void CancelBossAction()

        {

            Boss.ActionElapsed = Boss.ActionDuration = 0f;

        }



        // v141: an enemy (boss, corridor mob) inside the gate box in front of the zone's owner right now

        private bool GateReached(AttackZone zone)

        {

            var owner = Players.Find(q => q.Id == zone.OwnerId);

            if (owner == null)
            {
                return true;
            }

            var box = new AttackZone
            {
                Shape = ZoneShape.Box,
                Center = owner.Position + new Vector2(zone.GateOffset.x * zone.Facing, zone.GateOffset.y),
                HalfSize = zone.GateHalf,
                RoomId = zone.RoomId
            };

            if (zone.RoomId == BossRoomId
                && Boss.TransitionTime <= 0f
                && !BossUntargetable
                && Boss.Hp > 0f
                && Intersects(box, CurrentBossHurtCentre, CurrentBossHurtboxHalfSize))
            {
                return true;
            }

            foreach (var o in NabelObjectives)
            {
                if (o.Active && o.RoomId == zone.RoomId && (o.Kind == NabelObjectiveKind.CorridorMob || o.Kind == NabelObjectiveKind.SecurityTower)

                && Intersects(box, o.Position, o.Kind == NabelObjectiveKind.CorridorMob ? NabelMobHalf(o.Variant) : new Vector2(.65f, .5f)))
                {
                    return true;
                }
            }

            if (ProtoTcGateReached(box))
            {
                return true;
            }

            if (ReliefDroneReached(box))
            {
                return true; // 2026-11-20 relief drone // v205 the prototype's Tower_Calling towers (monsters in their rooms)
            }

            return false;

        }



        private void UpdateZones()

        {

            // Damage may clear enemy zones through stagger, so iterate a stable ID list.

            UpdateNenGuards();
            TrackNenEvolutionObjects();
            AttackZone[] current = Zones.ToArray();

            bool bossActionStarted = false;

            // 300 fps: "is this zone still in the list" without a scan per zone. The snapshot keeps the list's order, so the

            // zone normally sits at the cursor; only after a removal or an insertion is it looked up (same result as Contains).

            int cursor = 0;
            AttackZone previousZone = null;

            foreach (AttackZone zone in current)

            {

                if (previousZone != null && cursor < Zones.Count && ReferenceEquals(Zones[cursor], previousZone))
                {
                    cursor++;
                }

                previousZone = zone;

                if (!(cursor < Zones.Count && ReferenceEquals(Zones[cursor], zone)))
                {
                    int at = Zones.IndexOf(zone);

                    if (at < 0)
                    {
                        continue;
                    }

                    cursor = at;
                }

                if (zone.RestoredGate && !LocateGate(zone))
                {
                    RemoveZone(zone);
                    continue;
                }

                if (zone.RestoredProjectileSpent)
                {
                    RemoveZone(zone);
                    continue;
                }

                float previousAge = zone.Age;

                zone.Age += FixedStep * zone.PlaybackRate;

                // A 68-tick landing can miss its exact floating-point boundary

                // by a few ulps. Snap only this cue's contact boundary, never

                // its end boundary or another skill's clock.

                if (zone.Tag == "NabelAnimaSplitLanding" && previousAge < zone.Telegraph && zone.Age < zone.Telegraph &&

                   zone.Telegraph - zone.Age <= CollisionEpsilon)
                {
                    zone.Age = zone.Telegraph;
                }

                if (zone.FromPlayer && zone.Skill == (int)SkillId.NormalWave)
                {
                    RaidNormalWave.UpdateBox(zone);
                }

                if (zone.RestoredDarkMode != 0 && AdvanceDarkZone(zone))
                {
                    continue;
                }

                ApplyLateScaffoldPull(zone, previousAge);

                if (zone.FromPlayer && zone.Skill == (int)SkillId.BrutalCrusher && zone.HitIndex == 0 &&
                    previousAge < zone.Telegraph && zone.Age >= zone.Telegraph)
                {
                    var owner = Players.Find(q => q.Id == zone.OwnerId);

                    if (owner != null && RaidVpEffects.Choice(owner, SkillId.BrutalCrusher) == 1)
                    {
                        int until = TickIndex + (int)Math.Round(RaidVpEffects.Of(
                            owner,
                            SkillId.BrutalCrusher).SpeedBuffSeconds / FixedStep);
                        owner.VpSpeedUntil = until;
                        owner.SetSuperArmorUntil = Math.Max(owner.SetSuperArmorUntil, until);
                    }
                }

                bool crossedActive = zone.FromPlayer && previousAge < zone.Telegraph + zone.ActiveTime && zone.Age >= zone.Telegraph;

                if (zone.Gate && previousAge < zone.Telegraph && zone.Age >= zone.Telegraph && !GateReached(zone))
                {

                    var gateOwner = Players.Find(q => q.Id == zone.OwnerId);

                    if (gateOwner != null)
                    {
                        gateOwner.FizzleSeq = zone.SourceAction;
                    }

                    RemoveZone(zone);
                    continue;

                }

                if (zone.FromPlayer && zone.Skill == (int)SkillId.BloodSword && previousAge < zone.Telegraph && zone.Age >= zone.Telegraph)
                {
                    var caster = Players.Find(q => q.Id == zone.OwnerId);

                    if (caster != null && RaidVpEffects.Choice(caster, SkillId.BloodSword) == 2)
                    {
                        foreach (var mob in NabelObjectives)
                        {
                            if (!mob.Active
                                || mob.Hp <= 0
                                || mob.RoomId != zone.RoomId
                                || mob.Kind != NabelObjectiveKind.CorridorMob
                                || NabelMobElite(mob.Variant))
                            {
                                continue;
                            }

                            var delta = mob.Position - zone.Center;
                            float dx = delta.x * RaidPcSkills.PxX / RaidPcSkills.HitScale,
                                dy = delta.y * RaidPcSkills.PxY / RaidPcSkills.HitScale;

                            if (dx * dx + dy * dy <= 300f * 300f)
                            {
                                mob.Position = zone.Center;
                            }
                        }
                    }
                }

                if (!crossedActive && zone.Age >= zone.Telegraph + zone.ActiveTime + zone.Recovery)

                {

                    RemoveZone(zone);
                    continue;

                }

                bool active = crossedActive || zone.Age >= zone.Telegraph && zone.Age < zone.Telegraph + zone.ActiveTime;

                if (!active || zone.Tag == DawnPatternRules.Flight)
                {
                    continue;
                }

                // Source cube_slash_end checks sphere intersections throughout frames 2..4,

                // including a sphere entering the line after the first activation tick.

                if (zone.Tag == AnimaSlashRules.Tag)
                {
                    AnimaSplitLine(zone);

                    if (!Zones.Contains(zone))
                    {
                        continue;
                    }
                }

                if (zone.Velocity.sqrMagnitude > 0f)
                {
                    zone.Center += zone.Velocity * FixedStep * zone.PlaybackRate;
                }

                if (zone.Tag == "BossCharge")
                {

                    Boss.Position = zone.Center;

                    if (TickIndex % 2 == 0 && zone.Velocity.sqrMagnitude > .001f)
                    {

                        var trail = Circle(
                            zone.Center,
                            DawnPatternRules.ChargeTrailRadius,
                            0,
                            DawnPatternRules.ChargeTrailSeconds,
                            0,
                            DawnPatternRules.ChargeTrailDamage,
                            "ChargeTrail");

                        trail.RoomId = zone.RoomId;
                        trail.OwnerId = -1;
                        trail.SourceAction = zone.Id;
                        trail.GroundOnly = true;
                        AddZone(trail);

                    }

                }

                if (zone.Follow)
                {
                    foreach (PlayerState owner in Players)
                    {
                        if (owner.Id == zone.OwnerId && owner.RoomId == zone.RoomId)
                        {
                            zone.Center = owner.Position + zone.Offset;
                        }
                    }

                    // 2026-12-10 HitSpec.FollowToStart (an object created where a staged-move caster stands): it stays from its start on.
                    //  Read from the skill's own table (no zone field: the snapshot layout is unchanged).
                    if (zone.FromPlayer && zone.Age >= zone.Telegraph && RaidPcLunge.StaysFromStart(Players, zone))
                    {
                        zone.Follow = false;
                    }
                }

                if (!zone.FromPlayer && !IsRoomHazard(zone) && previousAge < zone.Telegraph)

                {

                    if (zone.Age >= zone.Telegraph)
                    {
                        ResolveNabelObjectiveImpact(zone);

                        if (!Zones.Contains(zone))
                        {
                            continue;
                        }
                    }

                    if (zone.Tag == "DawnMeteorImpact")
                    {
                        Emit("MeteorImpact", zone.Center, zone.Id, -1);
                    }

                    if (zone.Tag == "DawnMeteorShockwave")
                    {
                        Emit("MeteorShockwave", zone.Center, zone.Id, -1);
                    }

                    if (IsStompZone(zone))
                    {
                        Emit("StompImpact", Boss.Position, zone.Id, -1);
                    }

                    Boss.AttackTime = .25f;

                    if (!bossActionStarted)

                    {

                        Boss.ActionSequence++;

                        Boss.ActionElapsed = 0f;

                        Boss.ActionDuration = Boss.Phase == 1 ? 1f : .9f;

                        bossActionStarted = true;

                    }

                }

                if (!zone.FromPlayer)
                {
                    HitNenGuardObjects(zone);
                    HitIceFences(zone);
                }

                if (zone.FromPlayer)

                {

                    PullPotentialThunder(zone, previousAge);

                    if (ConsumeAssimilateProbe(zone)
                        || ConsumeElementObject(zone, previousAge)
                        || ConsumeNenObjectFlight(zone, previousAge))
                    {
                        continue;
                    }

                    FeedNenFlowers(zone);
                    DamageNabelObjectives(zone);

                    DamageNabelCorridorMobs(zone);
                    DamageSpzZombies(zone); // 2026-12-09 restore round 8: Spirazzi's zombies (RaidSimulation.SpirazziMain.cs)
                    DamageBakalMainTargets(zone); // 2026-12-01 Bakal main-pattern soldiers / prisons / fireballs / pump notes (BakalMainCore.cs)

                    DamageReliefDrone(zone); // 2026-11-20 relief drone (RaidSimulation.RaidBuffs.cs)

                    DamageProtoTowers(zone); // v205 the prototype's Tower_Calling towers (RaidSimulation.ProtoTowerCalling.cs)

                    if (IsNabel && DamageNabelH1Orb(zone))
                    {
                        continue; // 2026-11-21 작열 1: the orb is the hit target while the boss is non-targeted (RaidSimulation.NabelHeatMain1.cs)
                    }

                    if (zone.RoomId != BossRoomId || Boss.TransitionTime > 0f || BossUntargetable || Boss.Hp <= 0f || HasHit(zone, -1))
                    {
                        continue;
                    }

                    if (PlayerZoneHits(zone, -1, CurrentBossHurtCentre, CurrentBossHurtboxHalfSize))
                    {
                        DamageBoss(zone);

                        if (IsNabel)
                        {
                            NabelW2BossHitBy(zone);
                        }
                    } // 2026-11-21 round 14 내려치는 빛 etc_51 / etc_56 basic-attack counter

                }

                else

                {

                    foreach (PlayerState player in Players)

                    {

                        // 2026-12-10 Anima ring: the ring zone only checks ([CHECK TIME] 100 ms, AnimaRingCheck); its hits are AnimaBcRingHit zones,
                        //  each for its own player
                        // PROJECT RULE: directional failure is personal. DragonHit uses a small
                        // circle, so a party member at the same point needs a target check.
                        if (zone.Tag == AnimaBcRing || (zone.Tag == AnimaBcRingHit || IsErgon && zone.Tag == "ErgonGaze") && player.Id != zone.TargetId)
                        {
                            continue;
                        }

                        if (player.RoomId != zone.RoomId
                            || player.Hp <= 0f
                            || PracticeInvulnerable
                            || (zone.Tag == "ChargeTrail" ? TickIndex < player.NextChargeBurnTick : HasHit(zone, player.Id)))
                        {
                            continue;
                        }

                        // Hit immunity protects HP, but must not swallow a valid Tab

                        // parry and its mechanic callback. This branch can only enter

                        // DamagePlayer when its first guard branch will block the hit.

                        if (zone.OnlyParty >= 0 && PartyOf(player) != zone.OnlyParty)
                        {
                            continue;
                        }

                        if (IsNabel && (NabelM2WallSkips(zone, player) || NabelM0Skips(zone, player) || NabelFireRowSkips(zone, player)))
                        {
                            continue;
                        }

                        if (player.Invulnerable > 0f
                            && !(zone.Tag == AnimaBcRingHit && OnlyHitImmune(player))
                            && !(IsNabel && NabelAttackGuardable(zone) && NabelGuard.CanBlock(player.Guard, TickIndex, zone.GuardCue > 0)))
                        {
                            continue;
                        }

                        if (zone.GroundOnly && Mathf.Max(player.JumpHeight, SkillElevation(player)) >= JumpDodgeHeight)
                        {

                            if (zone.Age <= zone.Telegraph + FixedStep + CollisionEpsilon
                                && Intersects(zone, player.Position, PlayerHurtboxHalfSize))
                            {
                                Emit(
                                    zone.Tag == "DawnMeteorShockwave" ? "MeteorJumpAvoid" : "JumpAvoid",
                                    player.Position,
                                    zone.Id,
                                    player.Id);
                            }

                            continue;

                        }

                        if (AboveZposLimit(zone, player))
                        {
                            continue; // 2026-12-10 original [ZPOS] [<=] n (RaidSimulation.JumpZ.cs)
                        }


                        // an APPEND HIT lands on its target wherever the first hit of the check knocked it (AnimaRingCheck chose it)
                        if (zone.Tag == AnimaBcRingHit || NenPlayerIntersects(zone, player))
                        {
                            DamagePlayer(zone, player);
                        }
                    }

                }

            }

        }



        private bool HasHit(AttackZone zone, int targetId)

        {

            if (zone.Skill == (int)Palm.Id && (zone.HitIndex == 1 && targetId == -1000 - zone.RestoredPalmVictim ||
               zone.HitIndex == 2 && targetId != -1000 - zone.RestoredPalmVictim))
            {
                return true;
            }

            if (zone.RestoredProjectileSpent)
            {
                return true;
            }

            if (zone.RestoredGate && targetId != zone.TargetId)
            {
                return true;
            }

            if (zone.RestoredNenGrabVictim != 0 && targetId != zone.RestoredNenGrabVictim)
            {
                return true;
            }

            HashSet<int> targets;

            if (zone.RestoredDarkMode == 2 && zone.TargetId != targetId)
            {
                return true;
            }

            var skill = RepeatedContactSkill(zone);

            if (skill != null)
            {
                foreach (var hit in zone.Contacts)
                {
                    if (hit.Target == targetId)
                    {
                        return hit.Count >= skill.ContactLimit || zone.Age + .00001f < hit.NextAge;
                    }
                }

                return false;
            }

            return _hitTargets.TryGetValue(zone.Id, out targets) && targets.Contains(targetId);

        }



        private void MarkHit(AttackZone zone, int targetId)

        {
            DarkMarkOnHit(zone, targetId);
            GrabHitInvincible(zone); // 2026-12-08 열파참 / 블러드러스트 / 블러드 스내치 (RaidSimulation.SkillInvincible.cs)
            MarkLateDarkContact(zone, targetId);

            HashSet<int> targets;

            var skill = RepeatedContactSkill(zone);

            if (skill != null)
            {
                int i = Array.FindIndex(zone.Contacts, h => h.Target == targetId);

                if (i < 0)
                {
                    i = zone.Contacts.Length;
                    Array.Resize(ref zone.Contacts, i + 1);
                    zone.Contacts[i].Target = targetId;
                }

                zone.Contacts[i].Count++;
                zone.Contacts[i].NextAge = zone.Age + skill.ContactInterval;
                return;
            }

            if (!_hitTargets.TryGetValue(zone.Id, out targets))

            {

                targets = new HashSet<int>();
                _hitTargets[zone.Id] = targets;

            }

            targets.Add(targetId);

            if (zone.RestoredSingleContact)
            {
                zone.RestoredProjectileSpent = true;
            }

            if (!zone.FromPlayer || zone.Skill < SkillBook.LegacySkillCount)
            {
                return;
            }

            int group = SkillBook.HitFor(zone.Skill, zone.HitIndex)?.SourceContactGroup ?? 0;

            if (group == 0)
            {
                return;
            }

            foreach (var other in Zones)
            {
                if (other.Id == zone.Id || other.OwnerId != zone.OwnerId || other.SourceAction != zone.SourceAction ||
                   other.Skill != zone.Skill || other.RoomId != zone.RoomId || !other.FromPlayer ||
                   SkillBook.HitFor(other.Skill, other.HitIndex)?.SourceContactGroup != group)
                {
                    continue;
                }

                if (!_hitTargets.TryGetValue(other.Id, out var marked))
                {
                    _hitTargets[other.Id] = marked = new HashSet<int>();
                }

                marked.Add(targetId);
            }

        }



        public bool PlayerInvulnerable(PlayerState player) => player.Hp > 0 &&
            (PracticeInvulnerable || player.Invulnerable > 0 || DarkTemplarHidden(player) || DarkSplitInvulnerable(player));

        private void DamagePlayer(AttackZone zone, PlayerState player)

        {

            if (DarkTemplarHidden(player) || DarkSplitInvulnerable(player))
            {
                return;
            }

            if (NenGuardProtects(player))
            {
                MarkHit(zone, player.Id);
                return;
            }

            if (zone.Tag == "NabelAnimaPathFinal" && AnimaPathProtected(player.Id))
            {
                MarkHit(zone, player.Id);
                Emit("AnimaBarrierBlock", player.Position, zone.Id, player.Id);
                return;
            }

            if (zone.Tag == "NabelAnimaKick" && AnimaSurviveProtected(player.Id))
            {
                MarkHit(zone, player.Id);
                Emit("AnimaBarrierBlock", player.Position, zone.Id, player.Id);
                return;
            }

            MarkHit(zone, player.Id);

            if (IsNabel && NabelAttackGuardable(zone) && NabelGuard.TryBlock(player.Guard, TickIndex, zone.GuardCue > 0))
            {

                NabelGuardOutcome(player, zone, true);

                Emit(zone.GuardCue > 0 ? "Parry" : "GuardBlock", player.Position, zone.GuardCue, player.Id);

                // v131 user rule: a successful parry gives 0.5 s of hit immunity; v136 ("무적 판정도 줄 것"): an ordinary block too, so a

                //  hit blocked at the end of the 1.15 s window is not followed at once by the next one

                player.Invulnerable = Mathf.Max(player.Invulnerable, ParryGraceSeconds);

                if (zone.Tag == AnimaDsSlash)
                {
                    AnimaAtt2Parried();
                }

                if (zone.Tag == EldirHepFall || zone.Tag == EldirPulseExp)
                {
                    EldirPulseParried(zone); // v184
                }

                if (zone.Tag == EldirDaSlam)
                {
                    EldirArcParried(zone); // v192 attack 20's frame-6 parrying checker
                }

                if (zone.Tag == ProtoNsCounterHit)
                {
                    ProtoNsParried(zone); // v194 the prototype's _k_1 parrying checker -> _k_Parry (violet only)
                }

                if (zone.Tag == ProtoDaRectHit)
                {
                    ProtoDaParried(zone); // v195 the prototype's Dash_Attack_3 parrying checker -> Dash_Attack_Parry (violet only)
                }

                if (zone.Tag == ProtoSpRingHit)
                {
                    ProtoSpParried(zone); // v196 the prototype's Spinning_3 parrying checker -> Spinning_Parry (violet only)
                }

                if (zone.Tag == ProtoDdLastHit)
                {
                    ProtoDdParried(zone); // v199 the prototype's Dril_Drop_2 parrying checker -> Drill_Drop_Parry (violet only)
                }

                if (zone.Tag == ProtoIsRingHit)
                {
                    ProtoIsParried(zone); // v201 the prototype's Inifinity_Slash_2 parrying checker -> Inifinity_Slash_Parry (violet only)
                }

                if (zone.Tag == ProtoOlEndHit)
                {
                    ProtoOlParried(zone); // v202 the prototype's Overload_2_End parrying checker -> Overload_Parry (violet only)
                }

                if (zone.Tag == ProtoTcTowerExHit)
                {
                    ProtoTcParried(zone); // v205 the prototype's Tower_Attack_4 parrying checker -> Tower_Attack_4_Parry (violet only)
                }

                if (zone.Tag == ProtoSdSlashHit || zone.Tag == ProtoSdCounterHit)
                {
                    ProtoSdParried(zone); // v203 the prototype's Sword_Dance checkers -> _k_Parry, ON CHARACTER PARRYING SUCCESS (violet only)
                }

                if (zone.Tag == NabelSm1LandTag)
                {
                    NabelSm1Parried(zone); // 2026-11-21 혹한의 회랑 etc_74 parrying checker
                }

                if (zone.Tag == NabelH2DropTag)
                {
                    NabelH2Parried(player); // 2026-11-21 round 11 작열 2 etc_34 parrying checker
                }

                if (zone.Tag == NabelW1LandTag)
                {
                    NabelW1Parried(player); // 2026-11-21 round 13 전류 폭우 attack_23 parrying checker
                }

                if (IsNabel)
                {
                    NabelSm2PlayerParried(player); // 2026-11-21 서리 태풍: a parried hit keeps the carried cube (behaviour 5)
                }

                if (zone.Tag == AnimaA11Line)
                {
                    AnimaA11Parried(zone); // v129: a parried anti cube stops (no waves)
                }

                if (zone.GuardCue > 0 && zone.RoomId == BossRoomId)
                {
                    Boss.Stagger = Mathf.Min(99, Boss.Stagger + 18 / ParryNeutralizeScale);

                    if (IsErgon)
                    {
                        ErgonParryGauge(); // 2026-12-11 Ergon recovery lock / [UNINTERRUPTIBLE] hold (RaidSimulation.ErgonNeutralize.cs)
                    }
                }

                return; // 2026-11-22: Bakal divides by its own gauge (ParryNeutralizeScale); v94: a parry in a banish room does not touch the boss

            }

            // Room mechanics consume a percentage of max HP independent of equipment defence.

            NabelGuardOutcome(player, zone, false);

            // Shared hit immunity still prevents simultaneous overlapping fire pulses stacking.

            float damage = zone.Tag == "RoomMeteorImpact" ? player.MaxHp * RoomMeteorHpFraction :

                zone.Tag == "RoomBurn"
                    ? player.MaxHp * RoomBurnHpFraction
                    : zone.Damage * (100f / (100f + player.EquipmentDefence * RaidBerserkerBuffs.DefenceMul(player)));
            damage *= IncomingDamageScale;
            damage *= SetDamageTaken(player); // 2026-12-01 16211 solo damage reduce 10 %
            damage *= HismarBerserkTaken(player); // 2026-12-03 Hismar berserk gauge: HIT DAMAGE RATE (RaidSimulation.HismarBerserk.cs; multiplies the other modifiers, 미확인)

            if (zone.Tag != "RoomMeteorImpact" && zone.Tag != "RoomBurn")
            {
                damage = WithAuraShield(player, damage);
            }

            damage = AbsorbMuseDamage(player, damage);
            damage = AbsorbHolyShield(player, damage); // 2026-12-11 16205 칠흑 shield (RaidSimulation.HolyUnholy.cs)
            damage = SetSkillsIncoming(player, damage); // 2026-12-11 set equipment skills (RaidSimulation.SetSkills.cs)

            if (player.NenRoarProtectionUntil > TickIndex)
            {
                damage *= .4f;
            }

            damage *= VpTaken(player) * ElementVeilProtection(player); // v139 VP "받는 피해 감소" during the cast

            bool swordGuard = ApplyDarkSwordGuard(zone, player, ref damage);
            bool fenceArmor = IceFenceProtects(player);

            if (fenceArmor && zone.Tag != "RoomMeteorImpact" && zone.Tag != "RoomBurn")
            {
                damage *= .9f;
            }

            bool mirrorArmor = DarkMirrorArmorActive(player) && damage > 0f;
            ApplyDarkMirrorProtection(zone, player, ref damage);

            if (TryNenFlowerGuard(player, zone, damage))
            {
                return;
            }

            player.Hp = Mathf.Max(IsErgon && ErgonQaHpFloor ? 1f : 0f, player.Hp - damage); // p1check QA (default off): the damage is unchanged, HP stops at 1
            if (IsErgon && !zone.FromPlayer) ErgonP2PlayerHurt(player); // 2026-12-12 Ergon p2 stage 3: atk0_aura Destroy (RaidSimulation.ErgonP2Mains.cs)

            if (damage <= 0)
            {
                Emit("MuseShieldBlock", player.Position, zone.Damage, player.Id);
                return;
            }

            ElementOnPlayerHit(player); // 2026-11-21 얼음 공주 bracelet [hit] freeze (RaidSimulation.Elements.cs)

            if (IsNabel)
            {
                NabelSphereOnDamage(player, zone); // v95 ClearSphereManager: ON DAMAGE MOVE PARENT
            }

            if (IsNabel)
            {
                NabelSm2PlayerDamaged(player, zone); // 2026-11-21 서리 태풍 cube Follow: ON DAMAGE CHARACTER MOVE PARENT -> Drop
            }

            if (IsErgon)
            {
                ErgonPlayerDamaged(player); // 2026-12-11 stage 3: emblemfinder_extreme T6 (c:extreme_mode 1): a marked player who is hit loses the mark (RaidSimulation.ErgonPillars.cs)
            }

            if (zone.Tag == "ChargeTrail")
            {

                player.NextChargeBurnTick = TickIndex + 60;

                Emit("Damage", player.Position, damage, player.Id);

                return; // Small burns never juggle, stun or knock the player back.

            }

            if (swordGuard
                || mirrorArmor
                || fenceArmor
                || player.RestoredPalmArmored && player.ActiveSkill == Palm.Id && player.ActionElapsed < player.ActionDuration
                || SetSuperArmor(player)
                || BakalImmuneActive)
            {
                Emit("Damage", player.Position, damage, player.Id);
                return;
            } // 2026-11-20 set super armor ([buff] superarmor / ap 408): no hit reaction

            player.StunTime = player.MuseBuffs.ResistUntil > TickIndex ? .14f : .2f;

            if (NabelP1GridZone(zone))
            {
                // bottomexp.atk: down, lift 100. The prone interval uses the project floor recovery.
                player.JumpVelocity = 100f * 1.15f / 56f;
                player.JumpSpeedGravity = false;
                player.RestoredDownUntil = TickIndex + SourceBuffTicks(2f * player.JumpVelocity / JumpGravity + .55f);
            }
            else if (IsErgon && !zone.FromPlayer && ErgonDownLift(zone.Tag, out float ergonLift))
            {
                // 2026-12-11 Ergon p1done: the .atk [down] + lift (RaidSimulation.ErgonField.cs ErgonDownLift), the NabelP1GridZone rule
                player.JumpVelocity = ergonLift * 1.15f / 56f;
                player.JumpSpeedGravity = false;
                player.RestoredDownUntil = TickIndex + SourceBuffTicks(2f * player.JumpVelocity / JumpGravity + .55f);
            }

            player.Running = false;

            _runBlocked[player.Id] = true;

            player.LungeTime = 0f;


            player.AttackTime = 0f;

            CancelPlayerAction(player);

            Vector2 knock = player.Position - zone.Center;

            if (knock.sqrMagnitude < .001f)
            {
                knock = player.Position - Boss.Position;
            }

            if (knock.sqrMagnitude < .001f)
            {
                knock = Vector2.left;
            }

            player.Position = ArenaMoveFor(player, player.Position, player.Position + knock.normalized * .55f);

            Emit("Damage", player.Position, damage, player.Id);

            if (IsErgon && !zone.FromPlayer && ErgonHitWav(zone.Tag, out int ergonWav))
            {
                Emit("ErgonHitWav", player.Position, ergonWav, player.Id); // 2026-12-11 Ergon p1done: the .atk [hit wav] (RaidSimulation.ErgonField.cs)
            }

            if (!IsErgon && !zone.FromPlayer && MonsterHitWav(zone.Tag, out int hw)) Emit("MonHitWav", player.Position, hw, player.Id); // 2026-12-12 the .atk [hit wav] (RaidSimulation.HitWav.cs)

        }



        long OrdinaryBossHpFloor() // 2026-12-11 integer HP lines (RaidHp.PercentOf): the 50 % gate is exactly MaxHp / 2
        {
            long floor = !IsNabel && IntroEnabled && Boss.Phase == 1 && BakalBossHere ? RaidHp.PercentOf(Boss.MaxHp, 50) : 0;

            if (BakalBossHere && BakalLockGrade > 0)
            {
                floor = Math.Max(floor, RaidHp.PercentOf(Boss.MaxHp, BakalLockPercent));
            }

            floor = Math.Max(floor, DragonPhaseHpFloor()); // 2026-12-09 restore round 4: dragon HP LIMIT ON / IMPROVED INVINCIBLE (RaidSimulation.DragonPhase.cs)
            return floor;
        }

        private void DamageBoss(AttackZone zone)

        {

            if (!TrainingMobHittable)
            {
                return; // 수련의 방: nothing summoned, or the monster is in its Last action
            }

            MarkHit(zone, -1);

            if (DamageNabelShield(zone))
            {
                return;
            }

            var damageOwner = Players.Find(p => p.Id == zone.OwnerId);

            float elementDamage = PartyAdjustedDamage(
                ElementDamageBoss(zone),
                damageOwner,
                zone) * DarkCriticalDamage(
                    zone,
                    -1) * ElementMagicCritical(
                        zone,
                        -1); // 2026-11-21 element multiplier (RaidSimulation.Elements.cs; = zone.Damage without an element)
            float amount = elementDamage * (NabelMechanicVulnerable
                ? NabelVulnerableRate
                : Boss.StaggerTime > 0f ? 1.3f : 1f) * NabelBossDamageTakenRateFor(damageOwner) * (DragonVulnerable
                    ? DragonRules.VulnRate
                    : 1f) * BakalAccelRate * BakalMainTakenRate * HismarBerserkDealt(damageOwner) * SkasaMazeDealt(damageOwner) * SkasaMazeTaken * SpzMainTaken * PackRuptureTaken() * ErgonTakenRate
                * (IsErgon && damageOwner != null ? 1f + ErgonRewardPercent(damageOwner.Id) / 100f : 1f); // 2026-12-11 Ergon Neutralize.act -35 % reduce (RaidSimulation.ErgonNeutralize.cs); 2026-12-11 16211 파열 (Set16211.cs); 2026-12-09 restore round 8: Spirazzi bead buff (RaidSimulation.SpirazziMain.cs) // 2026-12-09 restore round 7: Skasa breath FINAL DAMAGE +100 % / boss -40 % (RaidSimulation.SkasaMaze.cs); // 2026-12-03 Hismar berserk ATTACK DAMAGE RATE (RaidSimulation.HismarBerserk.cs); 2026-12-01 groggy -90 % (BakalMainCore.cs) // round 19 공략 가속 x2.25 (RaidSimulation.BakalRoute.cs)

            // Bakal keeps its half-HP gate. Nabel named encounters deplete to zero,

            // then the phase controller clears remaining hits before refilling phase two.

            long floor = OrdinaryBossHpFloor(); // 2026-11-20 HP lock (RaidSimulation.BakalRoute.cs)

            if (InDragonBossRoom && (DragonAction == DragonActLast || CurrentDragonDead))
            {
                return;
            }

            // 2026-12-11 integer enemy HP (RaidHp): this hit's damage is rounded once here (half away from zero) and clamped to the HP
            //  above the floor; everything below (records, gauges, the Damage event) uses the same whole number
            long dealt = Math.Min(RaidHp.Hit(amount), Math.Max(0L, Boss.Hp - floor));
            amount = dealt;

            // No phantom hit sound, combo or stagger at the phase-transition HP floor.

            if (amount <= 0f)
            {
                return;
            }

            BakalMainRecordDamage(amount, damageOwner); // 2026-12-01 WildCannonMap PLAYER DAMAGE RECORD (BakalMainsP2.cs)
            ApplyNenContactStatus(zone, null, amount);
            ApplyGateElementDose(zone, null, amount);
            ApplyMuseConfuse(zone, null); // 2026-12-10 드랍 더 비트 VP2 혼란: bosses are not immune (.mob [immune active status])
            RecoverMuseResource(damageOwner, zone);

            SetOnAttackSuccess(zone, Boss.Position); // 2026-11-20 set options [attack success]

            SetOnDamageDealt(zone, amount); // 2026-11-20 구원의 이기 release accumulation

            if (zone.FromPlayer)
            {
                VpOnContact(zone, -1); // v139 VP heal / miss watch
            }

            Boss.Hp = Math.Max(floor, Boss.Hp - dealt);

            if (IsTraining)
            {
                TrainingAfterDamage(); // 수련의 방: "HP 무한대" refills, a finite gauge ends the monster (RaidSimulation.Training.cs)
            }

            Emit("Damage", Boss.Position, amount, -1);

            Events[Events.Count - 1].SourceId = zone.OwnerId;
            Events[Events.Count - 1].FeedbackKey = $"hit/{zone.OwnerId}/{zone.SourceAction}/{zone.HitIndex}";

            var contact = Events[Events.Count - 1];

            contact.Skill = zone.Skill;
            contact.SourceAction = zone.SourceAction;

            // (2026-11-20 FrameCapacityExceeded fix: the duplicate "SetDamage" log event is gone; the server log reads this hit's SourceAction)

            contact.HitIndex = zone.HitIndex;
            contact.Facing = zone.Facing;

            var owner = Players.Find(p => p.Id == zone.OwnerId);

            if (owner != null && owner.ActionSequence == zone.SourceAction)
            {

                contact.Combo = owner.BasicComboStep;
                contact.Frenzy = owner.ActionFrenzy;

                // A new zone advances in its creation tick; latch the contact boundary so

                // the cosmetic hold does not park the explosion just before its first frame.

                contact.ActionTime = Mathf.Max(owner.ActionElapsed + FixedStep * owner.ActionRate, zone.Telegraph);

            }

            if (BakalHalfReached || HismarHalfReached) return;
            if (InDragonBossRoom)
            {
                DragonGauge(amount);
                return;
            } // 2026-11-20 Skasa's own neutralize gauge (RaidSimulation.Skasa.cs)

            if (IsErgon)
            {
                ErgonGauge(elementDamage); // 2026-12-11 Ergon's own [neutralize info] (RaidSimulation.ErgonNeutralize.cs); never the Dawn stagger
                return;
            }

            if (Boss.StaggerTime > 0f || Boss.Hp <= 0f || NabelMechanicVulnerable)
            {
                return;
            }

            // v121 (user 2026-11-11: "무력화가 너무 자주 터져"): in the Nabel raid the fixed steps (4 / 18 / 22 / 45 per hit, written

            //  for the old damage scale) broke the gauge every three hits. Source .mob [neutralize info]: [hp percent gauge]

            //  100.0, [destroy gauge increase rate] 1.5 -- read here as: the gauge is 100 % of the boss's max HP in damage, and

            //  each break makes the next one 1.5 times as large. Not known: the per-skill neutralize values of the original.

            // 2026-11-21 기본값 (미확인): the neutralize gauge takes the damage after the element multiplier (elementDamage)
            if (IsNabel)
            {
                Boss.Stagger += 100f * elementDamage / (Mathf.Max(1f, Boss.MaxHp) * NabelNeutralizeScale);
            }

            // 2026-11-22 BAKAL-VARIETY round 1 (user approved "나벨과 같은 방식"): Bakal (phases 1 and 2) uses the Nabel line above with its own
            //  bakal.mob [neutralize info] (BakalNeutralizeScale, RaidSimulation.BakalNeutralize.cs). The Dawn per-hit steps below stay
            //  only for a non-Nabel boss that is not Bakal (none in the current content; dragons returned above through DragonGauge).
            else if (BakalNeutralizeGauge)
            {
                Boss.Stagger += 100f * elementDamage * BakalNeutralizeGaugeScale / (Mathf.Max(
                    1f,
                    Boss.MaxHp) * BakalNeutralizeScale); // x BakalNeutralizeGaugeScale: 프로젝트 해석 (user-approved 2026-11-22)
            }
            else
            {

                // 2026-11-20 original-% damage: the Dawn per-hit steps (1000 / 300 / 200) in the new unit (x RaidBalance.DawnDamageToSim)

                Boss.Stagger += elementDamage >= 1000f * RaidBalance.DawnDamageToSim
                    ? 45f
                    : elementDamage >= 300f * RaidBalance.DawnDamageToSim
                        ? 22f
                        : elementDamage >= 200f * RaidBalance.DawnDamageToSim ? 18f : 4f;
            }

            if (NabelMajorMechanicActive)
            {
                Boss.Stagger = Mathf.Min(99, Boss.Stagger);
            }

            ProtoSdClampGauge(); // v203 E6: a [UNINTERRUPTIBLE] Sword_Dance action holds the gauge at 0.1 (RaidSimulation.ProtoSwordDance.cs)

            if (IsTraining)
            {
                Boss.Stagger = 0f; // sandbag.mob has no [neutralize info] (only the challenge sandbag has one)
            }

            if (Boss.Stagger >= 100f && !ProtectedVolleyActive)
            {
                BeginStagger();
            }
        }



        private bool ProtectedVolleyActive => NabelSm2NeutralizeLimited
            || NabelCoopPreparing
            || NabelMajorMechanicActive
            || AnimaSurviveRunning
            || AnimaScreenRunning
            || Anima2Protected
            || NabelMechanicVulnerable
            || (ProgramPattern == 6 || ProgramPattern == DawnPatternRules.Charge)
            || Zones.Any(z => !z.FromPlayer
                && (z.Tag == "DawnMeteorImpact" || z.Tag == "DawnMeteorShockwave" || z.Tag == "BossCharge" || z.Tag == DawnPatternRules.Flight));



        private void BeginStagger()

        {

            if (NabelMechanicVulnerable)
            {
                Boss.Stagger = 0f;
                return;
            }

            if (IsNabel && NabelMechanicKind >= 0 && !NabelMajorMechanicActive)
            {
                ClearNabelMechanic();
            }

            CancelBossProgram();

            Boss.Stagger = 0f;
            Boss.StaggerTime = 3.5f;
            Boss.AttackTime = 0f;

            if (IsNabel || BakalNeutralizeGauge)
            {
                NabelNeutralizeCount++; // 2026-11-22: Bakal counts its breaks in the same field (x 1.75 per break)
            }

            BakalAiStaggered(); // 2026-11-30 a neutralize ends a non-[UNINTERRUPTIBLE] Bakal action (RaidSimulation.BakalAi.cs)
            Anima2Neutralized(); // v211 Anima phase 2 neutralize.act: o:groggy_bonus_rate = 75

            if (IsNabel && NabelStage == 1 && NabelBossPhase == 1)
            {
                EldirRemoveStructures(); // v184 neutralize.act: Build_Up_Remove / Tower_Remove / Drone_Remove / PulseBomb_Remove / HEP_Remove
            }

            CancelBossAction();

            Boss.PatternName = "무력화 · 공격 기회";

            ClearEnemyZones();
            _patternRemaining = IsNabel ? Mathf.Max(_patternRemaining, .7f) : .7f;
            PendingPattern = -1;
            PendingPatternTick = 0; // v68: a stagger never shortens the Nabel pattern gap

            Emit("Stagger", Boss.Position, 3.5f, -1);

        }



        // Footprint collisions are original demo geometry. Sprite height does not expand

        // the depth lane; safe-zone edges require the complete hurtbox to fit inside.

        // the Dawn Overkill ellipse's widening; v140: never on the PC Finale's original [ATTACK BOX] boxes (v138 RaidPcSkills)

        public static float ZoneHorizontalScale(AttackZone zone)

            => zone.FromPlayer
                && zone.Skill == (int)SkillId.ExtremeOverkill
                && !RaidPcSkills.Has(SkillBook.Get(SkillId.ExtremeOverkill).Key)
                ? SkillBook.OverkillHorizontalScale
                : 1f;



        public static bool Intersects(AttackZone zone, Vector2 target, Vector2 halfSize)

        {

            if (zone.Tag == EldirPopShot || zone.Tag == "NabelEldirNumberSnipe")
            {
                return EldirPopRules.AimRect(EldirPx(zone.Offset), EldirPx(target)); // v187 [TARGET POS] 0 0
            }

            if (zone.Tag == AnimaScreenLineTag)
            {
                return AnimaScreenIntersects(zone, target, halfSize);
            }

            if (zone.Tag != null && zone.Tag.StartsWith("AnimaWl", StringComparison.Ordinal))
            {
                return AnimaLowIntersects(zone, target); // v122
            }

            if (zone.Tag == AnimaSlashRules.Tag)
            {
                return AnimaSlashRules.Intersects(zone, target, halfSize, CollisionEpsilon);
            }

            if (zone.Shape == ZoneShape.Sector)
            {
                return SectorGeometry.Intersects(zone, target, halfSize, CollisionEpsilon);
            }

            if ((zone.Shape == ZoneShape.Circle || zone.Shape == ZoneShape.Donut)
                && zone.Tag != null
                && zone.Tag.StartsWith("NabelEl", StringComparison.Ordinal))

            { // v79 source [DISTANCE] on object centres: dome d < size/2, ring inner/2 < d < out/2.

                // Floor depth = y-axis rate 0.29 (generator CHECK ANGLE) -- measured in the original footage: the

                // fire_clear CENTER WARNING ellipse is 1370 x 400 px (3.42:1 = 1/0.29). Map y counts 1/0.29 times.

                if (zone.Tag.EndsWith("Warn", StringComparison.Ordinal))
                {
                    return false; // CREATE SIMPLE WARNING only
                }

                float dx = (target.x - zone.Center.x) * 56f, dy = (target.y - zone.Center.y) * 32f / .29f;

                float dist = (float)Math.Sqrt(dx * dx + dy * dy), rad = zone.Radius * 56f;

                if (!(dist < rad && (zone.Shape != ZoneShape.Donut || dist > zone.InnerRadius * 56f)))
                {
                    return false;
                }

                if (zone.AngleDegrees <= 0f)
                {
                    return true;
                }

                // generator CHECK ANGLE: centre o:custom_value_4, width 40, y-axis rate 0.29 (map y px grow downward)

                float ang = (float)(Math.Atan2(
                    ((target.y - zone.Center.y) * 32f) / .29f,
                    (target.x - zone.Center.x) * 56f) * 180.0 / Math.PI);

                float diff = ((ang - zone.RotationDegrees) % 360f + 540f) % 360f - 180f;

                return Math.Abs(diff) <= zone.AngleDegrees * .5f;

            }

            if (zone.Shape == ZoneShape.Box
                && zone.Tag != null
                && zone.Tag.StartsWith("NabelElBan", StringComparison.Ordinal)
                && zone.Tag.EndsWith("Rect", StringComparison.Ordinal))

            { // v94 energyattack punch / dashattack exp: IS IN RECT AREA (RECT INFO length x width [ANGLE]) on the character position, map px

                float rad = zone.RotationDegrees * (float)Math.PI / 180f, cx = (float)Math.Cos(rad), cy = (float)Math.Sin(rad);

                float rx = (target.x - zone.Center.x) * 56f, ry = (target.y - zone.Center.y) * 32f;

                return Math.Abs(rx * cx + ry * cy) <= zone.HalfSize.x * 56f && Math.Abs(-rx * cy + ry * cx) <= zone.HalfSize.y * 32f;

            }

            if (zone.Shape == ZoneShape.Box
                && zone.Tag != null
                && zone.Tag.StartsWith("NabelEl", StringComparison.Ordinal)
                && zone.Tag.EndsWith("Punch", StringComparison.Ordinal))
            {

                // v81 punchattackat exp: IS IN RECT AREA (RECT INFO 2000 x size_y, PARENT OFFSET 0 0) on the character position

                return Math.Abs(target.x - zone.Center.x) <= zone.HalfSize.x && Math.Abs(target.y - zone.Center.y) <= zone.HalfSize.y;
            }

            if (zone.Shape == ZoneShape.Box
                && zone.RotationDegrees != 0f
                && zone.Tag != null
                && zone.Tag.StartsWith("NabelEl", StringComparison.Ordinal))

            { // v77 gravity core line: CHECK RECT INTERSECTION TO DAMAGEBOX (rotated 1800 x 40 rect vs the player's box, map px, SAT)

                float rad = zone.RotationDegrees * (float)Math.PI / 180f, cx = (float)Math.Cos(rad), cy = (float)Math.Sin(rad);

                float rx = (target.x - zone.Center.x) * 56f, ry = (target.y - zone.Center.y) * 32f;

                float L = zone.HalfSize.x * 56f, W = zone.HalfSize.y * 32f, bx = halfSize.x * 56f, by = halfSize.y * 32f;

                float along = rx * cx + ry * cy, across = -rx * cy + ry * cx;

                if (Math.Abs(along) > L + bx * Math.Abs(cx) + by * Math.Abs(cy))
                {
                    return false;
                }

                if (Math.Abs(across) > W + bx * Math.Abs(cy) + by * Math.Abs(cx))
                {
                    return false;
                }

                if (Math.Abs(rx) > bx + L * Math.Abs(cx) + W * Math.Abs(cy))
                {
                    return false;
                }

                return Math.Abs(ry) <= by + L * Math.Abs(cy) + W * Math.Abs(cx);

            }

            if (zone.Tag == "DawnMeteorImpact")
            {
                halfSize = Vector2.zero; // Preserve Dawn direct-impact ground-anchor targeting; geometry is the visible ellipse.
            }

            Vector2 d = target - zone.Center;

            float horizontalScale = ZoneHorizontalScale(zone);

            // Map the ellipse and target AABB into the original circle's coordinate space.

            // Normalizing both values retains exact edge overlap without widening the Y lane.

            d.x /= horizontalScale;
            halfSize.x /= horizontalScale;

            if (zone.Shape == ZoneShape.Box)
            {
                return Mathf.Abs(d.x) <= zone.HalfSize.x + halfSize.x + CollisionEpsilon
                    && Mathf.Abs(d.y) <= zone.HalfSize.y + halfSize.y + CollisionEpsilon;
            }

            float nearX = Mathf.Max(Mathf.Abs(d.x) - halfSize.x, 0f);

            float nearY = Mathf.Max(Mathf.Abs(d.y) - halfSize.y, 0f);

            if (zone.Shape == ZoneShape.Ellipse)

            {

                if (zone.HalfSize.x <= 0f || zone.HalfSize.y <= 0f)
                {
                    return false;
                }

                float normalizedX = nearX / zone.HalfSize.x, normalizedY = nearY / zone.HalfSize.y;

                return normalizedX * normalizedX + normalizedY * normalizedY <= 1f + CollisionEpsilon;

            }

            if (nearX * nearX + nearY * nearY > zone.Radius * zone.Radius + CollisionEpsilon)
            {
                return false;
            }

            if (zone.Shape == ZoneShape.Circle)
            {
                return true;
            }

            float farX = Mathf.Abs(d.x) + halfSize.x;

            float farY = Mathf.Abs(d.y) + halfSize.y;

            return farX * farX + farY * farY > zone.InnerRadius * zone.InnerRadius + CollisionEpsilon;

        }



        bool BakalHalfReached => BakalBossHere && Boss.Phase == 1 && Boss.Hp > 0
            && Boss.Hp <= RaidHp.PercentOf(Boss.MaxHp, 50);

        private void BeginPhaseTwo()

        {

            CancelBossProgram();

            Boss.Phase = 2;
            Boss.TransitionTime = 1.2f;
            PendingPattern = -1;
            PendingPatternTick = 0;

            if (BakalNeutralizeGauge)
            {
                NabelNeutralizeCount = 0; // 2026-11-22 프로젝트 해석: Bakal phase 2 starts its own gauge count, as each Nabel phase does
            }

            Boss.StaggerTime = Boss.Stagger = Boss.AttackTime = 0f;

            CancelBossAction();

            Boss.PatternName = "폭룡왕 각성 · 2페이즈";
            BakalAiPhaseChanged(); // 2026-11-30 phase-2 cooltimes start at the phase's first think (RaidSimulation.BakalAi.cs)

            ClearEnemyZones();
            _patternRemaining = .6f;

            // v165 (user 2026-11-12: "메테오패턴도 마찬가지야. 2페이즈 전환시에 남아있어"): the room meteors of phase 1 -- marks, falling

            //  impacts, burning ground, charge trails -- end with phase 1 instead of being kept frozen through the change.

            foreach (var zone in Zones.ToArray())
            {
                if (!zone.FromPlayer && IsRoomHazard(zone))
                {
                    RemoveZone(zone);
                }
            }

            RoomFires.Clear();
            MarkTarget = -1;
            MarkTargets = System.Array.Empty<int>();
            MarkDeadline = 0;
            PendingRoomMarkTick = 0;

            NextRoomMarkTick = System.Math.Max(NextRoomMarkTick, TickIndex + 31);

            Emit("Phase", Boss.Position, 2f, -1);

            if (IntroEnabled)
            {
                StartPhaseTransition();
            }
        }



        public void ForcePattern(int index)

        {

            if (!IsNabel && BakalAiActive)
            {
                ForceBakalAct(index);
                return;
            } // 2026-11-30 Bakal: index = the original attack slot (RaidSimulation.BakalAi.cs)
            if (!DawnPatternRules.Enabled(index))
            {
                return;
            }

            CancelBossProgram();

            if (Mode != EncounterMode.Fighting)
            {
                return;
            }

            Boss.StaggerTime = Boss.TransitionTime = 0f;

            CancelBossAction();

            ClearEnemyZones();

            if (index == DawnPatternRules.Charge)
            {
                SelectionOrdinal = Math.Max(0, SelectionOrdinal);
                BeginBossProgram(index, BossPatternProgram.Default(index, SelectionOrdinal, playerCount: Players.Count));
            }

            else
            {
                BeginPattern(index);
            }
        }



        private int ChoosePattern()

        {

            int[] pool = Boss.Phase == 1 ? new[] { 0, 5 } : new[] { 0, 1, 4, 5 };

            int next = pool[(int)(NextRandom() % (uint)pool.Length)];

            if (next == _lastPattern)
            {
                next = pool[(Array.IndexOf(pool, next) + 1) % pool.Length];
            }

            return next;

        }



        private void BeginPattern(int pattern, bool publish = true)

        {

            _lastPattern = pattern;

            float end = 0f;

            switch (pattern)

            {

                case 0:

                    Boss.PatternName = "전방 공격 · 등 뒤로 회피";

                    PlayerState target = ClosestAlivePlayer();

                    int facing = target != null && target.Position.x > Boss.Position.x ? 1 : -1;

                    var front = Box(
                        Boss.Position + new Vector2(facing * 2.1f, 0f),
                        new Vector2(2.15f, .85f),
                        .9f,
                        .2f,
                        .75f,
                        18f,
                        DawnPatternRules.FrontStrike);

                    front.Facing = facing;
                    AddEnemy(front, 0f, ref end);

                    break;

                case 1:

                    Boss.PatternName = "메테오 낙인";

                    foreach (PlayerState player in Players)

                    {

                        if (player.Hp <= 0f || player.RoomId != BossRoomId)
                        {
                            continue;
                        }

                        Vector2 locked = player.Position;

                        AddEnemy(Circle(locked, 1.15f, 1.2f, .2f, .6f, 22f, Boss.PatternName), 0f, ref end);

                        float side = (NextRandom() & 1u) == 0 ? -1f : 1f;

                        Vector2 second = ClampPosition(locked + new Vector2(side * 2.1f, .7f));

                        AddEnemy(Circle(second, 1.1f, 1.2f, .2f, .6f, 22f, Boss.PatternName), .7f, ref end);

                    }

                    break;

                case 4:

                    BeginFlameFlight(ref end);

                    break;

                case 6:

                    Boss.PatternName = "Dawn 메테오 · 직격 이동 / 충격파 점프";

                    float fall = DawnPatternRules.StartHeight / DawnPatternRules.FallSpeed;

                    var targets = Players.Where(p => p.Hp > 0 && p.RoomId == BossRoomId).OrderBy(p => p.Id).ToArray();

                    for (int wave = 0; wave < DawnPatternRules.MeteorCount && targets.Length > 0; wave++)

                    {

                        var player = targets[wave % targets.Length];

                        float delay = wave * DawnPatternRules.MeteorInterval;

                        var impact = Ellipse(
                            player.Position,
                            new Vector2(DawnPatternRules.HalfWidth, DawnPatternRules.HalfDepth),
                            fall,
                            .12f,
                            1.5f,
                            DawnPatternRules.ImpactDamage,
                            "DawnMeteorImpact");

                        AddEnemy(impact, delay, ref end);

                        var shock = Box(Vector2.zero, new Vector2(9f, 3f), fall, .14f, .5f, 16f, "DawnMeteorShockwave");
                        shock.GroundOnly = true;

                        AddEnemy(shock, delay, ref end);

                    }

                    break;

                default:

                    Boss.PatternName = StompTag;

                    for (int wave = 0; wave < 3; wave++)

                    {

                        AttackZone ground = Box(Vector2.zero, new Vector2(9f, 3f), .9f, .14f, .3f, 16f, Boss.PatternName);

                        ground.GroundOnly = true;

                        AddEnemy(ground, wave * 1.3f, ref end);

                    }

                    break;

            }

            _patternRemaining = end + .6f;

            if (publish)
            {
                Emit("Pattern", Boss.Position, pattern, -1);
            }
        }



        private PlayerState ClosestAlivePlayer()

        {

            PlayerState best = null;
            float distance = float.MaxValue;

            foreach (PlayerState player in Players)

            {

                if (player.Hp <= 0f || player.RoomId != BossRoomId)
                {
                    continue;
                }

                float next = (player.Position - Boss.Position).sqrMagnitude;

                if (next < distance)
                {
                    best = player;
                    distance = next;
                }

            }

            return best;

        }



        private void AddEnemy(AttackZone zone, float delay, ref float end)
        {
            if (IsStompZone(zone) || zone.Tag == DawnPatternRules.Flight)
            {
                // Both the body and its contact cue need to use one server-selected direction.
                var target = ClosestAlivePlayer();
                zone.Facing = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            }

            zone.Age = -delay;
            zone.OwnerId = -1;

            AddZone(zone);

            end = Mathf.Max(end, delay + zone.Telegraph + zone.ActiveTime + zone.Recovery);

        }



        private void AddZone(AttackZone zone)

        {

            zone.Id = _nextZoneId++;

            Zones.Add(zone);

        }



        private static AttackZone Box(Vector2 center, Vector2 half, float tell, float active, float recovery, float damage, string tag)

        {

            return new AttackZone
            {
                Center = center,
                HalfSize = half,
                Shape = ZoneShape.Box,
                Telegraph = tell,
                ActiveTime = active,
                Recovery = recovery,
                Damage = damage,
                Tag = tag
            };

        }



        private static AttackZone Ellipse(Vector2 center, Vector2 half, float tell, float active, float recovery, float damage, string tag)

        {

            return new AttackZone
            {
                Center = center,
                HalfSize = half,
                Shape = ZoneShape.Ellipse,
                Telegraph = tell,
                ActiveTime = active,
                Recovery = recovery,
                Damage = damage,
                Tag = tag
            };

        }



        private static AttackZone Circle(Vector2 center, float radius, float tell, float active, float recovery, float damage, string tag)

        {

            return new AttackZone
            {
                Center = center,
                Radius = radius,
                Shape = ZoneShape.Circle,
                Telegraph = tell,
                ActiveTime = active,
                Recovery = recovery,
                Damage = damage,
                Tag = tag
            };

        }



        private void ClearEnemyZones()

        {

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (!Zones[i].FromPlayer
                    && !IsRoomHazard(Zones[i])
                    && !(Zones[i].Tag != null && Zones[i].Tag.StartsWith("NabelElBan", StringComparison.Ordinal)))
                {
                    _hitTargets.Remove(Zones[i].Id);
                    Zones.RemoveAt(i);
                } // v94: banish-room objects are independent of the boss
            }
        }



        private void RemoveZone(AttackZone zone)

        {

            _hitTargets.Remove(zone.Id);
            Zones.Remove(zone);

        }



        private bool CheckEnd()
        {
            if (IsTraining)
            {
                return false; // 수련의 방: no clear, no defeat, no time limit (the map has no time-limit tag)
            }

            if (Boss.Hp <= 0f && !(IsNabel && NabelCorridor) && !InDragon && !(BakalRouteEnabled && !BakalBossHere) && !ErgonShifting /* 2026-12-12 the players act during Last_PhaseShift */)
            {
                if (IsNabel && NabelBossPhase == 1)
                {
                    BeginNabelPhaseTransition();
                    return true;
                }

                if (AdvanceNabelEncounter())
                {
                    return true;
                }

                if (IsErgon)
                {
                    if (ErgonBeginPhaseShift() || ErgonBeginFinalShift() || ErgonFinalLastHold() /* 2026-12-12 p3 B4: Last.act 3500 ms, then the clear (RaidSimulation.ErgonP3End.cs) */)
                    {
                        return true; // Only defeating the final form ends this encounter.
                    }
                }

                End(EncounterMode.Victory);
                return true;
            }

            if (InterfereAllAway)
            {
                WipeDeadlineTick = 0;

                if (Elapsed >= TimeLimit)
                {
                    End(EncounterMode.Defeat);
                    return true;
                }

                return false;
            } // 2026-12-06 the whole party fights in another party's dungeon (RaidSimulation.Interfere.cs)
            bool anyAlive = false;

            foreach (PlayerState player in Players)
            {
                if (player.Hp > 0f)
                {
                    anyAlive = true;
                    break;
                }
            }

            if (anyAlive)
            {
                WipeDeadlineTick = 0;
            }
            else if (IsErgon && ReviveCharges == 0 && Elapsed < TimeLimit
                && Players.Any(p => !p.Departed && !p.Disconnected))
            {
                if (WipeDeadlineTick == 0) WipeDeadlineTick = TickIndex + ErgonRetryTicks;
                return true;
            }
            else if (ReviveCharges > 0 && Players.Any(p => !p.Departed && !p.Disconnected))
            {

                if (WipeDeadlineTick == 0)
                {
                    WipeDeadlineTick = TickIndex + 600;
                }

                if (TickIndex < WipeDeadlineTick && Elapsed < TimeLimit)
                {
                    return false;
                }
            }

            if (!anyAlive || Elapsed >= TimeLimit)
            {
                End(EncounterMode.Defeat);
                return true;
            }

            return false;

        }



        private void End(EncounterMode mode)

        {

            Mode = mode;
            Zones.Clear();
            _hitTargets.Clear();
            ResetRooms();

            Boss.AttackTime = 0f;

            CancelBossAction();

            foreach (PlayerState player in Players)
            {
                CancelPlayerAction(player);
            }

            Boss.PatternName = mode == EncounterMode.Victory ? "토벌 성공" : "도전 종료";

            Emit(mode == EncounterMode.Victory ? "Victory" : "Defeat", Boss.Position, Elapsed, -1);

        }



        private void Emit(string kind, Vector2 position, float value, int targetId)

        {

            // targetId is a player slot for most events but some carry another number (a reward, a mob, a stage). An id that is

            //  not a slot must never index Players: with one player it threw on the host's look-ahead and dropped the connection

            //  (user report 2026-11-10: NabelFieldClear carried the reward id 1..3 as targetId).

            bool slot = targetId >= 0 && targetId < Players.Count;

            Events.Add(new CombatEvent
            {
                Kind = kind,
                Position = position,
                Value = value,
                TargetId = targetId,

                RoomId = slot ? Players[targetId].RoomId : BossRoomId,

                FeedbackKey = kind == "Skill" && slot ? $"skill/{targetId}/{Players[targetId].ActionSequence}" : ""
            });

        }



        private void AgeEvents()

        {

            for (int i = Events.Count - 1; i >= 0; i--)

            {

                Events[i].Age += FixedStep;

                if (Events[i].Age > 1.6f)
                {
                    Events.RemoveAt(i);
                }
            }

        }



        private uint NextRandom()

        {

            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;

            return _random;

        }



        private static float Down(float value)
        {
            return Mathf.Max(0f, value - FixedStep);
        }

        // the definition the player's current action plays (dash attack / frenzy basics are their own defs)
        private static SkillDef CurrentActionDef(PlayerState player, SkillId? skill = null) => player.ActionDashAttack
            ? RaidDashAttack.Attack
            : player.ActionFrenzy
                ? RaidFrenzy.Attack(player.BasicComboStep)
                : SkillBook.For(player, skill ?? player.ActiveSkill);

        private static float AdvanceAction(float elapsed, float duration, float rate = 1f)
        {
            return duration > 0f ? Mathf.Min(duration, elapsed + FixedStep * rate) : 0f;
        }

        private static Vector2 ClampPosition(Vector2 p)
        {
            return new Vector2(Mathf.Clamp(p.x, -9f, 9f), Mathf.Clamp(p.y, -3f, 3f));
        }

        // v76: Nabel's second form fights on the source map 100012638 (1568 px, round platform mask); elsewhere the Dawn box.

        public bool NabelArenaActive => IsNabel && NabelStage == 2 && NabelBossPhase == 2 && !NabelCorridor;

        private Vector2 ArenaMove(Vector2 from, Vector2 to)
        {
            return InDragonBossRoom
                ? DragonRules.Move(CurrentDragonGeo, from, to)
                : NabelArenaActive
                    ? NabelArena.Move(from, to)
                    : NabelPhase1Active
                        ? NabelP1Clamp(to)
                        : AnimaRoomActive
                            ? AnimaRoomClamp(to)
                            : Anima2RoomActive
                                ? Anima2RoomClamp(to)
                                : EldirRoomActive ? EldirRoomClamp(to) : IsTraining ? TrainingMove(from, to) : IsErgon ? ErgonMove(from, to) /* 2026-12-11 map 100011750 */ : ClampPosition(to);
        }

        // v94: the banish rooms (maps 100012635 / 100012636) are a plain rectangle, x 16..1552, y 192..588.

        private Vector2 ArenaMoveFor(PlayerState player, Vector2 from, Vector2 to)
        {
            return NabelBanSideRoom(player.RoomId)
                ? NabelBanClamp(to)
                : SpzSideMove(player)
                ? SpzMove(player, from, to) /* 2026-12-09 restore round 8: Spirazzi's eight neighbouring maps (RaidSimulation.SpirazziMain.cs) */
                : SkasaMazeSideMove(player)
                ? SkasaMazeMove(player, from, to) /* 2026-12-09 restore round 7: Skasa's 439 / 441 / maze walls (RaidSimulation.SkasaMaze.cs) */
                : HismarSideRoomActive(player)
                    ? DragonRules.Move(HismarSideGeo, from, to) /* round 22: Hismar's other arena map */ : ArenaMove(from, to);
        }

    }

}





