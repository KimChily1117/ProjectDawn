#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    public enum NabelObjectiveKind
    {
        Dice, DirectionNode, Researcher, SecurityTower, AnimaTarget, AnimaPickup, AnimaTracker, AnimaSplitPickup, AnimaSphere, AnimaPathTile, AnimaPathMarker, AnimaPathShield, AnimaAntiMatter, EldirNumber, EldirNumberPanel, EldirSnipe, AnimaGrab, AnimaFindCube, AnimaSurviveOrb, AnimaSurviveCube, AnimaScreenCube, AnimaScreenLine, CorridorMob, EldirDrone, EldirBuildUp, EldirTower, EldirArcStrike, EldirRadialPulse, EldirHammerRing, EldirPulseBomb, EldirHep, EldirPopMaker, EldirPopScreen, EldirPopAim, EldirLaserDrone, EldirMissileDrone, EldirDroneMissile, EldirLargeDrone, EldirArcSphere, EldirArcDrone,
        // v194 the prototype's Normal_Slash objects (RaidSimulation.ProtoNormalSlash.cs; keep them together: ProtoNsKind is this range)
        ProtoRingSlash, ProtoPulseBullet, ProtoBulletConverter, ProtoTargetWarning, ProtoSlashTarget, ProtoScreenSlash, ProtoSlashLine, ProtoSlashDisc, ProtoSlashBottom,
        // v195 the prototype's Dash_Attack objects (RaidSimulation.ProtoDashAttack.cs; inside the same ProtoNsKind range -- keep ProtoPulseDrone last)
        ProtoTargetObject, ProtoDashWarning, ProtoDroneManager, ProtoPulseDrone,
        // v196 the prototype's Spinning objects (RaidSimulation.ProtoSpinning.cs; same ProtoNsKind range -- keep ProtoSpinningHit last)
        ProtoScreenSlashExManager, ProtoScreenSlashEx, ProtoRingEffecter, ProtoSpinningHit,
        // v198 the prototype's Crack_Field objects (RaidSimulation.ProtoCrackField.cs; same ProtoNsKind range)
        ProtoCrackWarning, ProtoScreenSlashArea,
        // v199 the prototype's Dril_Drop objects (RaidSimulation.ProtoDrilDrop.cs; same ProtoNsKind range -- keep ProtoDrillCrack last)
        ProtoDrillLine, ProtoDrillCircle, ProtoDrillCrack,
        // v200 the prototype's Laser_Surge objects (RaidSimulation.ProtoLaserSurge.cs; same ProtoNsKind range)
        ProtoLaserCircle, ProtoLaserNormal, ProtoLaserBottom, ProtoSwordDanceManager,
        // v201 the prototype's Infinity_Slash object (RaidSimulation.ProtoInfinitySlash.cs; same ProtoNsKind range -- keep ProtoLastAttackWarning last)
        ProtoLastAttackWarning,
        // v202 the prototype's Overload objects (RaidSimulation.ProtoOverload.cs; same ProtoNsKind range)
        ProtoOlManager, ProtoOlAttack, ProtoOlShock, ProtoOlSphere, ProtoOlField, ProtoOlWave,
        // v203 the prototype's Sword_Dance objects (RaidSimulation.ProtoSwordDance.cs; same ProtoNsKind range -- keep ProtoSdPull last)
        ProtoSdTarget, ProtoSdLaserTarget, ProtoSdDrone, ProtoSdWarnCircle, ProtoSdWarnLine, ProtoSdPull,
        // v204 the prototype's Frenzy objects (RaidSimulation.ProtoFrenzy.cs; OUTSIDE the ProtoNsKind range on purpose -- they are not on
        //  neutralize.act's list and live in the four rooms; FzKind is this range, keep ProtoFzStayGrab last)
        ProtoFzManager, ProtoFzCreater, ProtoFzNightmare, ProtoFzSight, ProtoFzCatch, ProtoFzUserStack, ProtoFzHitStack, ProtoFzManagerGrab, ProtoFzStayGrab,
        // v205 the prototype's Tower_Calling objects (RaidSimulation.ProtoTowerCalling.cs; OUTSIDE the ProtoNsKind range -- they live in every room;
        //  TcKind is this range, keep ProtoTcLastBoom last). The towers' pulse_bullets are ProtoPulseBullet (NS) with RoomId = the tower room.
        ProtoTcTower, ProtoTcManager, ProtoTcPenalty, ProtoTcTeleporter, ProtoTcTarget, ProtoTcNonTarget, ProtoTcLastTele, ProtoTcMega, ProtoTcAssist, ProtoTcAttacker,
        ProtoTcRing, ProtoTcDesBoom, ProtoTcRestore, ProtoTcLastBoom,
        // v212 Anima phase 2 low groups 0 / 1 / 2 (RaidSimulation.Anima2Low.cs; EldirObjects, keep them together: Anima2LowKind is this range,
        //  keep Anima2SurviveBomb last). Appended at the end so every older value keeps its number.
        Anima2ReliveManager, Anima2ReliveCube, Anima2ReliveRing, Anima2LineManager, Anima2LineCube, Anima2LineLaser, Anima2LineWarn,
        Anima2SurviveFloor, Anima2SurviveManager, Anima2SurviveMask, Anima2SurviveCube, Anima2SurviveBomb,
        // v213 Anima phase 2 low groups 3..6 (RaidSimulation.Anima2LowB.cs; same Anima2LowKind range -- keep Anima2SafeLaser last now)
        Anima2NormalManager, Anima2NormalBigCube, Anima2NormalBoom, Anima2NormalLine, Anima2NormalGuide,
        Anima2KickLine, Anima2KickAnti, Anima2KickMini, Anima2CubeBoom,
        Anima2AttackAnti, Anima2AttackMini, Anima2AttackBig,
        Anima2SafeWarn, Anima2SafeCircle, Anima2SafeLaser,
        // 2026-11-20 "장기전 구제 드론" (RaidSimulation.RaidBuffs.cs; EldirObjects, outside every range above)
        ReliefDrone,
        // 2026-11-20 냉룡 스카사's objects (RaidSimulation.Skasa.cs; EldirObjects): normalattackexp, icecrack, icecrackexp
        SkasaIceBoom, SkasaIceCrack, SkasaIceCrackExp,
        // round 10: 광룡 히스마 (RaidSimulation.Hismar.cs): hismargroundexplosionsmall (warning stage, then the crash);
        //  사룡 스피라찌 (RaidSimulation.Spirazzi.cs): normalatt_0.obj / normalatt_2.obj hit checkers
        HismarCrash, SpirazziHit0, SpirazziHit2,
        // round 21 (RaidSimulation.DragonGimmicks21.cs): Hismar WideExplosion explosion / generator, Spirazzi BigPoisonSwamp, poison drop, tail thorn
        HismarWideExp, SpirazziSwamp, SpirazziDrop, SpirazziThorn,
        // round 22 (RaidSimulation.HismarRoarCenter.cs): Hismar's HismarKillDropStoneGenerator (109107763; its stones are derived, not objects)
        HismarKillStoneGen,
        // round 23 (RaidSimulation.HismarRound23.cs): Hismar's stone-area warning 109093365, stone area 109093363, Roar objects (Variant 0 HismarRoar 109087019 / 1 HismarRoarGround 109107761)
        HismarStoneWarn, HismarStoneArea, HismarRoar,
        // 2026-11-22 BAKAL-VARIETY round 1 (RaidSimulation.BakalVariety.cs): Skasa WingAttack's wingslashexp 109086889, Hismar RoarShoot's 109087020
        SkasaWingExp, HismarRoarShoot,
        // 2026-12-09 BAKAL DRAGONS RESTORE round 1 (RaidSimulation.SkasaRestore.cs): Skasa icefog 109086903, icewavecreator 109086894, icewave 109086895,
        //  iceboom 109086906, skasawarningpassive_2 109086933, skasaicebombpassive_0 109086932, skasatargetpassive_5_move 109086925, skasatargetpassive_10 109086926
        SkasaIceFog, SkasaIceWaveCreator, SkasaIceWave, SkasaIceBomb, SkasaIceBombWarn, SkasaIceGlacier, SkasaBreathMover, SkasaBreathMark,
        // 2026-12-09 BAKAL DRAGONS RESTORE round 2 (RaidSimulation.HismarRestore.cs): Hismar WhipTailDummy 109087021, WingAttack 109093368, RushStoneBlast
        //  109087025, FlyRushTarget 109106055, FlyRushGroundGenerator 109107759, FlyRushGround 109106054, FlyRushGroundLineUp / Down 109107771 / 2
        HismarWhipDummy, HismarWingWind, HismarRushStone, HismarFlyTarget, HismarFlyGroundGen, HismarFlyGround, HismarFlyLine,
        // 2026-12-09 BAKAL DRAGONS RESTORE round 3 (RaidSimulation.SpirazziRestore.cs): Spirazzi PoisonBreath cloud, ChaseDrop target / drop / bomb, PoisonRain manager
        SpirazziPoisonCloud, SpirazziChaseTarget, SpirazziChaseDrop, SpirazziChaseBomb, SpirazziRainManager,
        // 2026-12-09 BAKAL DRAGONS RESTORE round 4 (RaidSimulation.SpirazziPhase2.cs): Spirazzi phase-2 TailPut tailputtarget 109085205
        SpirazziTailTarget,
        // 2026-12-09 BAKAL DRAGONS RESTORE round 5 (RaidSimulation.SkasaPhase2.cs): Skasa icefloor 109086890, icicle 109086892, icepillar 109086893,
        //  blizzard 109086891, snowfall 109086911, telephone 109086912
        SkasaIceFloor, SkasaIcicle, SkasaIcePillar, SkasaBlizzard, SkasaSnowfall, SkasaTelephone,
        // 2026-12-09 BAKAL DRAGONS RESTORE round 6 (RaidSimulation.HismarPhase2.cs): Hismar RoarFront safeplacedropstone 109107768, roar blast
        //  generators (rings 109087034 / straight 109107766 / curve 109107767), blastpit 109093367
        HismarRfStone, HismarRfGen, HismarRfPit,
        // 2026-12-09 restore round 7: Skasa 2PhaseMain maze (RaidSimulation.SkasaMaze.cs)
        SkasaMazeCreator, SkasaMazeColumn, SkasaMazeWall, SkasaMazeBlizzard, SkasaMazeBreath, SkasaMazeFarBlizzard,
        // 2026-12-09 restore round 8: Spirazzi PoisonFume main -- energy balls, zombies, smokes (RaidSimulation.SpirazziMain.cs)
        SpzBall, SpzZombie, SpzBeadSmoke, SpzWarriorSmoke, SpzSpawnSmoke
    }

    [Serializable]
    public sealed partial class NabelObjective
    {
        public int Id, OwnerId, Progress, Required;
        public int RoomId = 4, Direction;
        public int SlashReadyTick; // Anima half-cube basic-action delay; included in authoritative snapshots.
                                   // Source ACT state clocks belong to the verified simulation, never to a local VFX timer.
        public int SpawnTick, State, StateStartTick, NextActionTick, Counter, Variant;
        public Vector2 Destination, TrackingOffset;
        public float StartHeight, ArcHeight;
        public NabelObjectiveKind Kind;
        public Vector2 Position, Anchor;
        // 2026-12-11 NOT converted to long with the boss HP (RaidHp): Hp / MaxHp are also the generic float slots of many object kinds
        //  (Proto* angles / radii / speeds / scales, Anima2 timers -- see the per-kind comments). A mob's / tower's real HP stays a whole
        //  number because every hit is rounded once (RaidHp.Hit) before it is subtracted, and every real objective HP is < 2^24 (exact in float).
        public float Hp, MaxHp;
        public bool Active = true;
        public int RestoredDisenchantedUntil, RestoredIceSlowUntil;
        public int RestoredLateFrostHeadUntil, RestoredLateArcticUntil;
        public int RestoredPullZone; // 2026-12-01 round 6: the Night Hollow suction zone id pulling this mob (0 = none; RaidSimulation.ElementObjects.cs NightHollowPull)
        public int FrozenUntilTick, AuraTicks; // 2026-11-21 corridor-mob freeze end tick / 얼음 공주 aura clock (RaidSimulation.Elements.cs)
        public NabelObjective Clone() => (NabelObjective)MemberwiseClone();
    }

    public partial class RaidSimulation
    {
        // v132: Anima phase 2 is on its source map at 1:1 (56 x 32 px a unit); these keep their map px from the old 119.4 x 66.7 units
        //  (orbit 4.5 x 2.1 units, lure 9, centre y .5, dice .525 x .375).
        public const float AnimaOrbitRadiusX = 537f / Anima2PxX,
            AnimaOrbitRadiusY = 140f / Anima2PxY,
            AnimaLureRange = 1075f / Anima2PxX,
            AnimaLureAngleDegrees = 70f,
            AnimaLureTelegraph = 1.2f;
        public const float AnimaOrbitCenterY = 33f / Anima2PxY, AnimaDiceHalfWidth = 63f / Anima2PxX, AnimaDiceHalfHeight = 25f / Anima2PxY;
        public const int AnimaOrbitPeriodTicks = 480;

        public static Vector2 AnimaOrbitPosition(int owner, int playerCount, float tick, int startTick)
        {
            double phase = ((tick - startTick) / AnimaOrbitPeriodTicks + (double)owner / Math.Max(1, playerCount)) * Math.PI * 2;
            return new Vector2((float)Math.Cos(phase) * AnimaOrbitRadiusX, AnimaOrbitCenterY + (float)Math.Sin(phase) * AnimaOrbitRadiusY);
        }
        // All timings/counts/geometry below are Dawn adaptations, not recovered original coefficients.
        public List<NabelObjective> NabelObjectives = new List<NabelObjective>();
        public int NabelMechanicKind = -1, NabelMechanicStartTick, NabelMechanicEndTick, NabelMechanicNextPulse;
        public int NabelMechanicProgress, NabelMechanicRequired, NabelMechanicTargetId = -1, NabelMechanicPulse;
        public int NabelVulnerableUntilTick;

        public bool NabelMajorMechanicActive => IsNabel
            && (NabelMechanicKind == 0 || NabelMechanicKind == 1 || NabelMechanicKind == 3 || NabelMechanicKind == 4 || NabelMechanicKind == 6 || NabelMechanicKind >= 7 && NabelMechanicKind <= 10)
            && TickIndex < NabelMechanicEndTick;

        // An authored success window is authoritative until this exact tick. Ordinary
        // stagger and an early host proposal must not shorten or restart its clock.
        public bool IsNabelPatternLocked(long atTick) => IsNabel && atTick < NabelVulnerableUntilTick;
        public bool NabelMechanicVulnerable => IsNabelPatternLocked(TickIndex);

        // v192e: the damage-taken multiplier of the current vulnerable window (one source for DamageBoss and the client's banner)
        // v211: Anima phase 2's Groogy (600 ms before Groogy_Loop's appendage) is locked at 100 % (RaidSimulation.Anima2Ai.cs Anima2BeginGroggy)
        public float NabelVulnerableRate => Anima2GroggyLoopTick >= 0 && TickIndex < Anima2GroggyLoopTick
            ? 1f
            : TickIndex < AnimaAtt2GroggyUntil ? AnimaAtt2GroggyRate : TickIndex < EldirGroggyUntil ? EldirGroggyRatePct / 100f : 1.5f;

        void ClearNabelMechanic()
        {
            ResetNabelCoop();
            NabelObjectives.Clear();
            NabelMechanicKind = -1;
            NabelMechanicStartTick = NabelMechanicEndTick = NabelMechanicNextPulse = 0;
            NabelMechanicProgress = NabelMechanicRequired = NabelMechanicPulse = 0;
            NabelMechanicTargetId = -1;
            NabelVulnerableUntilTick = 0;
        }

        void BeginNabelNamedMechanic(int pattern, PlayerState target)
        {
            ClearNabelMechanic();
            NabelMechanicKind = NabelStage * 3 + pattern;

            if (NabelStage == 1)
            {
                ProtoMainStarted(); // v193 the prototype's scheduled main (stand-in mechanic) began
            }

            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + 1800;
            NabelMechanicNextPulse = TickIndex + 45;
            NabelMechanicTargetId = target?.Id ?? 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = .8f;
            var alive = Players.Where(p => p.Hp > 0 && !p.Departed).ToArray();

            if (alive.Length == 0)
            {
                NabelMechanicKind = -1;
                return;
            }

            if (NabelMechanicKind == 0)
            {
                Boss.PatternName = "희망은 무의미한 거야 · 표적 폭발을 이동 주사위에 유도";

                for (int i = 0; i < alive.Length; i++)
                {
                    Objective(
                        NabelObjectiveKind.Dice,
                        new Vector2((-4 + i * 2.5f) * 119.4f / Anima2PxX, (i % 2 == 0 ? -1 : 1) * 80f / Anima2PxY),
                        alive[i].Id,
                        2,
                        1); // v132 same map px as before
                }
            }
            else if (NabelMechanicKind == 1)
            {
                Boss.PatternName = "진정한 의미의 가족은 없어 · 빛나는 방향에 표적 배치";

                foreach (var p in alive)
                {
                    Objective(NabelObjectiveKind.AnimaFindCube, Vector2.zero, p.Id, AnimaFindRequired, 1);
                }
            }
            else if (NabelMechanicKind == 3)
            {
                Boss.PatternName = "악몽 구현화 · 시선을 돌려 연구원을 폭발에 유도";

                for (int i = 0; i < Math.Max(2, alive.Length); i++)
                {
                    Objective(
                        NabelObjectiveKind.Researcher,
                        new Vector2(i % 2 == 0 ? -6 : 6, i < 2 ? -1.6f : 1.6f),
                        alive[i % alive.Length].Id,
                        1,
                        1);
                }
            }
            else if (NabelMechanicKind == 4)
            {
                Boss.PatternName = "보안 시스템 구축 · 타워 파괴 후 폭발 지역 탈출";

                for (int i = 0; i < 4; i++)
                {
                    Objective(
                        NabelObjectiveKind.SecurityTower,
                        new Vector2(i % 2 == 0 ? -5 : 5, i < 2 ? -1.4f : 1.4f),
                        -1,
                        1,
                        1200f * RaidBalance.DawnDamageToSim * Players.Count); // 2026-11-20 Dawn 1200 in the new damage unit
                }
            }
            else if (NabelMechanicKind == 2)
            {
                Boss.PatternName = "내 타겟에 손대지 마 · 구슬로 보호막, 아니면 큐브에 혼자 숨기";
                SetupAnimaSurvive(); // attack_9 cube_big_survive (v61)
            }
            else
            {
                NabelMechanicEndTick = TickIndex + 510;
                Boss.PatternName = "순환 경계 · 파동 점프와 보라 빛 가드";
            }

            SetupNabelCoop();

            if (NabelMechanicKind == 0)
            {
                foreach (var o in NabelObjectives)
                {
                    o.Anchor = Vector2.zero;
                    o.Position = AnimaOrbitPosition(o.OwnerId, Players.Count, TickIndex, NabelMechanicStartTick);
                }
            }

            NabelMechanicRequired = NabelObjectives.Sum(o => o.Required);
            _patternRemaining = (NabelMechanicEndTick - TickIndex) * FixedStep + 1.5f;
            Emit("NabelMechanicStart", Boss.Position, NabelMechanicKind, -1);
        }

        void Objective(NabelObjectiveKind kind, Vector2 position, int owner, int required, float hp)
        {
            NabelObjectives.Add(new NabelObjective
            {
                Id = NabelObjectives.Count + 1,
                Kind = kind,
                Position = position,
                Anchor = position,
                Destination = position,
                OwnerId = owner,
                Required = required,
                Hp = hp,
                MaxHp = hp,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex
            });
        }

        void UpdateNabelMechanics()
        {
            UpdateNabelP1Spears(); // v107 phase-1 spear markers follow their players
            if (IsNabel && NabelObjectives.Count > 0)
            {
                ExpireEldirBarriers(); // v133b Scan_Survival barriers outlive the judgement
            }

            if (NabelCorridor && (IsNabel || BakalPrelude))
            {
                UpdateNabelCorridor();
                return;
            }

            if (NabelElementCycleActive)
            {
                UpdateNabelBanish(); // v94 banish rooms run beside whatever the boss does
            }

            if (NabelElementCycleActive)
            {
                UpdateNabelClearSphere(); // v95 clear spheres, clearstart / clearend
            }

            if (NabelElementCycleActive && NabelMechanicKind < 0)
            {
                UpdateNabelElementCycle();
                return;
            } // v74 Nabel phase-2 element cycle
            if (IsNabel
                && AnimaScreenOpenerTick >= 0
                && TickIndex >= AnimaScreenOpenerTick
                && NabelMechanicKind < 0
                && !NabelMechanicVulnerable
                && ProgramPattern < 0)
            {
                AnimaScreenOpenerTick = -1;
                BeginAnimaScreen();
                return;
            }

            if (!IsNabel || NabelMechanicKind < 0)
            {
                return;
            }

            if (NabelMechanicKind == 10)
            {
                UpdateEldirNumbers();
                return;
            }

            if (AnimaSplitFailing)
            {
                UpdateAnimaSplitFailure();
                return;
            }

            // Split timeout / lost target plays the source attack_8_2 sequence, not the generic box.
            if (TickIndex >= NabelMechanicEndTick && NabelMechanicKind == 8 && NabelMechanicPulse != -2)
            {
                BeginAnimaSplitFailure(NabelMechanicPulse == -1);
                return;
            }

            if (TickIndex >= NabelMechanicEndTick && FinishAnimaFindTimeout())
            {
                return;
            }

            if (TickIndex >= NabelMechanicEndTick)
            {
                bool major = NabelMechanicKind == 0
                    || NabelMechanicKind == 1
                    || NabelMechanicKind == 3
                    || NabelMechanicKind == 4
                    || NabelMechanicKind == 6
                    || NabelMechanicKind >= 7 && NabelMechanicKind <= 10;
                ResetNabelCoop();
                ClearEnemyZones();
                NabelObjectives.Clear();
                NabelMechanicKind = -1;
                _patternRemaining = Mathf.Max(_patternRemaining, NabelPatternGap);

                if (major)
                {
                    Emit("NabelMechanicFailed", Boss.Position, 0, -1);
                    float end = 0;
                    AddEnemy(Box(NabelRoomBoxCentre, NabelRoomBoxHalf, .7f, .1f, .3f, 30, "NabelFailure"), 0, ref end);
                }

                return;
            }

            if (NabelMechanicKind == 1)
            {
                UpdateAnimaFind();
                return;
            }

            if (NabelMechanicKind == 2)
            {
                UpdateAnimaSurvive();
                return;
            }

            if (NabelMechanicKind == AnimaScreenKind)
            {
                UpdateAnimaScreen();
                return;
            }

            if (NabelMechanicKind == 8)
            {
                UpdateAnimaSplit();
                return;
            }

            if (NabelMechanicKind == 9)
            {
                UpdateAnimaPath();
                return;
            }

            if (NabelMechanicKind == 7)
            {
                UpdateAnimaFirstTracker();
                return;
            }

            if (NabelMechanicKind == 6)
            {
                UpdateNabelDoom();
                return;
            }

            if (NabelMechanicKind == 4 && NabelCoop.TowerResolveTick > 0)
            {
                if (TickIndex >= NabelCoop.TowerResolveTick)
                {
                    CompleteNabelMechanic();
                }

                return;
            }

            foreach (var o in NabelObjectives.Where(o => o.Active))
            {
                if (o.Kind == NabelObjectiveKind.Dice)
                {
                    o.Position = AnimaOrbitPosition(o.OwnerId, Players.Count, TickIndex, NabelMechanicStartTick);
                }

                if (o.Kind == NabelObjectiveKind.Researcher)
                {
                    var owner = Players.FirstOrDefault(p => p.Id == o.OwnerId && p.Hp > 0 && !p.Departed) ?? ClosestAlivePlayer();

                    if (owner != null)
                    {
                        var delta = o.Position - owner.Position;
                        bool watched = delta.x * owner.Facing > .1f && Math.Abs(delta.y) < 2.5f;

                        if (!watched)
                        {
                            var to = owner.Position - o.Position;
                            o.Position += to.normalized * Mathf.Min(to.magnitude, FixedStep * 1.5f);
                        }
                    }
                }
            }

            if (NabelMechanicKind == 0)
            {
                UpdateAnimaCubeDefense();
            }

            if (TickIndex < NabelMechanicNextPulse)
            {
                return;
            }

            NabelMechanicNextPulse = TickIndex + (NabelMechanicKind == 3 ? 150 : NabelMechanicKind == 0 ? AnimaCubePulseTicks : 120);
            NabelMechanicPulse++;
            float duration = 0;

            if (NabelMechanicKind == 0 || NabelMechanicKind == 1 || NabelMechanicKind == 3)
            {
                string tag = NabelMechanicKind == 0
                    ? "NabelAnimaLure"
                    : NabelMechanicKind == 1 ? "NabelDirectionLure" : "NabelResearchLure";

                foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed))
                {
                    if (NabelMechanicKind == 1 && p.Id != NabelMechanicTargetId)
                    {
                        continue;
                    }

                    var objective = NabelObjectives.FirstOrDefault(o => o.Active && o.RoomId == p.RoomId);

                    if (NabelMechanicKind == 0 && objective == null)
                    {
                        continue;
                    }

                    if (NabelMechanicKind == 0)
                    {
                        SpawnAnimaCubeArc(p, objective);
                        continue;
                    }

                    AttackZone z;

                    if (NabelMechanicKind == 0)
                    {
                        // Freeze heading at announcement. Both the warning and the later impact use
                        // this same sector, including objective hits and other participants in the room.
                        float heading = p.Position.sqrMagnitude > .000001f
                            ? (float)(Math.Atan2(p.Position.y, p.Position.x) * 180 / Math.PI)
                            : (p.Facing < 0 ? 180f : 0f);
                        z = new AttackZone
                        {
                            Shape = ZoneShape.Sector,
                            Center = Vector2.zero,
                            Radius = AnimaLureRange,
                            RotationDegrees = heading,
                            AngleDegrees = AnimaLureAngleDegrees,
                            Telegraph = AnimaLureTelegraph,
                            ActiveTime = .12f,
                            Recovery = .35f,
                            Damage = 18,
                            Tag = tag
                        };
                    }
                    else
                    {
                        z = Circle(p.Position, NabelMechanicKind == 3 ? 1.6f : 1.3f, 1.05f, .12f, .35f, 18, tag);
                    }

                    z.TargetId = p.Id;
                    AddEnemy(z, 0, ref duration);
                    z.RoomId = p.RoomId;
                }
            }
            else if (NabelMechanicKind == 4)
            {
                var z = Box(NabelRoomBoxCentre, NabelRoomBoxHalf, 1.05f, .1f, .3f, 18, "NabelSecurityGuard");
                z.GuardCue = 2;
                AddEnemy(z, 0, ref duration);
            }
            else if (NabelMechanicKind == 2)
            {
                foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed).Take(2))
                {
                    AddEnemy(Circle(p.Position, 1.6f, .75f, .15f, .3f, 20, "NabelAnimaHazard"), 0, ref duration);
                }

                var z = Box(Vector2.zero, new Vector2(9, 3), 1.15f, .12f, .3f, 22, "NabelAnimaWave");
                z.GroundOnly = true;
                AddEnemy(z, 0, ref duration);
            }
            else
            {
                var z = Box(NabelRoomBoxCentre, NabelRoomBoxHalf, 1.1f, .12f, .3f, 22, "NabelEldirWave");
                z.GroundOnly = true;
                AddEnemy(z, 0, ref duration);
                var guard = Box(
                    new Vector2(0, NabelMechanicPulse % 2 == 0 ? -1.2f : 1.2f),
                    new Vector2(9, .55f),
                    .7f,
                    .1f,
                    .2f,
                    18,
                    "NabelEldirGuard");
                guard.GuardCue = 2;
                AddEnemy(guard, 0, ref duration);
            }
        }

        void ResolveNabelObjectiveImpact(AttackZone zone)
        {
            if (!NabelMajorMechanicActive)
            {
                return;
            }

            if (ResolveAnimaFindImpact(zone))
            {
                return;
            }

            NabelObjectiveKind kind;

            if (zone.Tag == "NabelAnimaLure")
            {
                kind = NabelObjectiveKind.Dice;
            }
            else if (zone.Tag == "NabelDirectionLure")
            {
                kind = NabelObjectiveKind.DirectionNode;
            }
            else if (zone.Tag == "NabelResearchLure")
            {
                kind = NabelObjectiveKind.Researcher;
            }
            else
            {
                return;
            }

            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == kind).ToArray())
            {
                if (zone.RoomId != o.RoomId)
                {
                    continue;
                }

                if (kind == NabelObjectiveKind.DirectionNode && o.Id != NabelMechanicProgress + 1)
                {
                    continue;
                }

                var objectiveHalfSize = kind == NabelObjectiveKind.Dice
                    ? new Vector2(AnimaDiceHalfWidth, AnimaDiceHalfHeight)
                    : new Vector2(.35f, .25f);

                if (HasHit(zone, -1000 - o.Id) || !Intersects(zone, o.Position, objectiveHalfSize))
                {
                    continue;
                }

                // cube_defense: one fill per clone attack (the band group shares SourceAction).
                if (kind == NabelObjectiveKind.Dice && zone.SourceAction > 0 && o.Counter == zone.SourceAction)
                {
                    continue;
                }

                MarkHit(zone, -1000 - o.Id);

                if (kind == NabelObjectiveKind.Dice)
                {
                    o.Counter = zone.SourceAction;
                }

                AdvanceNabelObjective(o);

                if (!NabelMajorMechanicActive)
                {
                    break;
                }
            }
        }

        void DamageNabelObjectives(AttackZone zone)
        {
            if (!NabelMajorMechanicActive || NabelMechanicKind != 4)
            {
                return;
            }

            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.SecurityTower).ToArray())
            {
                if (zone.RoomId != o.RoomId)
                {
                    continue;
                }

                if (HasHit(zone, -1000 - o.Id) || !Intersects(zone, o.Position, new Vector2(.65f, .5f)))
                {
                    continue;
                }

                float dealt = RaidHp.Hit(PartyAdjustedDamage(zone.Damage, Players.Find(p => p.Id == zone.OwnerId), zone)); // 2026-12-11 one rounded hit
                MarkHit(zone, -1000 - o.Id);
                o.Hp = Mathf.Max(0, o.Hp - dealt);
                Emit("NabelObjectiveHit", o.Position, dealt, zone.OwnerId);

                if (o.Hp <= 0)
                {
                    int at = Array.IndexOf(NabelOuterRing, o.RoomId);
                    float end = 0;

                    foreach (int room in new[] { NabelOuterRing[at], NabelOuterRing[(at + 7) % 8], NabelOuterRing[(at + 1) % 8] })
                    {
                        var blast = Box(NabelRoomBoxCentre, NabelRoomBoxHalf, 2.4f, .12f, .3f, 95, "NabelTowerExplosion");
                        AddEnemy(blast, 0, ref end);
                        blast.RoomId = room;
                    }

                    AdvanceNabelObjective(o);
                }

                if (!NabelMajorMechanicActive)
                {
                    break;
                }
            }
        }

        void AdvanceNabelObjective(NabelObjective o)
        {
            o.Progress++;
            NabelMechanicProgress++;
            Emit("NabelMechanicProgress", o.Position, NabelMechanicProgress, -1);

            if (o.Progress >= o.Required)
            {
                o.Active = false;
                o.Hp = 0;
                Emit("NabelObjectiveBroken", o.Position, o.Id, -1);
                Events[Events.Count - 1].RoomId = o.RoomId;
            }

            NabelCoopProgress(o);

            if (NabelMechanicProgress < NabelMechanicRequired)
            {
                return;
            }

            if (NabelMechanicKind == 4)
            {
                NabelCoop.TowerResolveTick = TickIndex + 160;
                return;
            }

            CompleteNabelMechanic();
        }

        void CompleteNabelMechanic()
        {
            int kind = NabelMechanicKind; // v211
            ResetNabelCoop();
            NabelMechanicKind = -1;
            NabelVulnerableUntilTick = TickIndex + NabelGroggyTicks;
            ClearEnemyZones();
            CancelBossProgram();
            PendingPattern = -1;
            PendingPatternTick = 0;
            Boss.Stagger = 0;
            _patternRemaining = NabelPatternGap;
            Boss.PatternName = "패턴 파훼 · 받는 피해 50% 증가";
            Emit("NabelMechanicSuccess", Boss.Position, 6, -1);

            if (Anima2AiActive)
            {
                Anima2BeginGroggy(kind); // v211 Anima phase 2: Groogy -> Groogy_Loop 15 s at the source rate (replaces the 25 s x 1.5 here)
            }
        }
    }
}
