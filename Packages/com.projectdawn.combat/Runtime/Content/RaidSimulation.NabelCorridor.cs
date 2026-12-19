#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v66 (user): clearing a named boss no longer drops the party straight into the next one. A corridor room of
    // ordinary mobs follows; once it is cleared the exit opens on the right, and walking through it enters the next
    // named encounter. Mob counts, HP, speed and damage are Dawn tuning (no source data).
    public partial class RaidSimulation
    {
        public const int NabelCorridorMobCount = 6, NabelCorridorAttackTicks = 120, NabelCorridorTellTicks = 30;
        public const int NabelMobHitStunTicks = 18;
        public const float NabelCorridorMobSpeed = 1.3f, NabelCorridorMobReach = 1.05f, NabelCorridorMobDamage = 4f, NabelCorridorExitX = 8.2f;
        public static readonly Vector2 NabelCorridorMobHalf = new Vector2(.35f, .25f);
        public bool NabelCorridor;
        // v69 (user): the raid runs mob room -> Anima -> mob room -> Eldir -> mob room -> Nabel. The live server enables the
        // opening room (RaidContentState); bare simulations used by fixtures still start on Anima.
        public bool NabelEntryCorridor;
        public int NabelCorridorStartTick, NabelCorridorClearTick = -1, NabelCorridorNext;
        // Mob kinds (NabelObjective.Variant). 10+ are Traumat elites from the raid's named packs.
        public const int MobSeeker = 0, MobBot = 1, MobIceman = 2, MobDestruction = 10, MobGrasping = 11, MobTragedy = 12;

        public static bool NabelMobElite(int variant) => variant >= 10 && variant < 20 || variant >= 30;

        public static Vector2 NabelMobHalf(int variant) => NabelMobElite(variant) ? new Vector2(.7f, .4f) : NabelCorridorMobHalf;

        public static float NabelMobReach(int variant) => NabelMobElite(variant) ? 1.6f : NabelCorridorMobReach;
        public bool NabelCorridorCleared => NabelCorridor && NabelCorridorClearTick >= 0;
        // Room mobs (the Nabel field rooms and the Bakal road rooms), user tuning:
        //  v96  잡몹방은 핵앤슬래시 느낌 -- 스킬 범위 안의 몹이 전부 맞고 터진다.
        //  v99  (2026-11-10) "체력을 더 낮춰 스킬 1~2개에 죽도록, 그 대신 적을 많이":
        //   * RoomMobHp is a flat value, no longer a share of the boss HP (that made a Bakal road mob 2,880 HP with four
        //     players and a solo Nabel field mob 22 HP). The Berserker's damage skills total 220..1300 at base damage, so 400
        //     falls to two casts of the weakest one and to one cast of most (NabelSwarmTests checks this against SkillBook).
        //   * every source mob stands RoomMobCopies times: itself plus copies at RoomMobCopyOffset, all present at once
        //     (one group, no waves). The source rooms hold 7..9 (Nabel) / 8 (Bakal) mobs.
        //   * a hit deals RoomMobDamageRate of NabelCorridorMobDamage: the v96 half, divided by the copies, so a room's total
        //     pressure stays where it was.
        public const int RoomMobCopies = 3;
        // v162 (user 2026-11-12: "잡몹 히트 느낌 내기 위해서 잡몹체력을 지금 보다 한 5~6배정도 상향"): 400 -> 2200 (x5.5), so a mob takes several hits.
        // USER DECISION 2026-11-20 (verbatim answer): "주력 스킬 1~2개로 죽게" -- after the original-% rebuild a room mob (Nabel field rooms,
        //  Bakal road rooms; normal and elite alike, flat, many at once as in v99) dies to one or two casts of the Berserker's MAIN skills.
        //  Main skills = the Berserker's own class actives (growtype-3 job line), not the awakenings (Tier > 0), not the swordman common
        //  skills (고어 크로스, 붕산격, 블러드러스트, 어퍼 슬래쉬, 단공참, ...), not the basic attack: original cast % at the applied level
        //  43,018 (블러드 스크래치) .. 321,268 (램펀트 매드니스). Weak skills stay weak like the original (basic attack, 어퍼 슬래쉬, 쓰러스트).
        //  HP = 2 x the weakest main skill's cast damage at the default loadout (16201 + default greatsword) under the raid's standing buffs
        //  (Frenzy + Berserk on at entry, the passives), floored to whole units -- so the weakest takes two casts, the rest one or two.
        public static readonly SkillId[] RoomMobMainSkills ={SkillId.BloodSword,SkillId.RagingFury,SkillId.BloodyRave,SkillId.OutrageBreak,SkillId.BloodBoom,SkillId.Rage,
   SkillId.BrutalCrusher,SkillId.BloodSnatch,SkillId.RampantMadness,SkillId.FatalBlood,SkillId.CruelEngage,SkillId.BloodScratch};

        public static float MainSkillCastDamage(SkillId id)
        {
            var d = SkillBook.Get(id);
            float rate = 0f;

            foreach (var h in d.Hits)
            {
                rate += h.Damage * Math.Max(1, h.Repeat);
            }

            // 2026-12-11: "the default loadout" includes the reference loadout (칭호 / 크리쳐 / 아티팩트 / 오라 / 아바타 옵션 / 엠블렘,
            //  RaidReferenceLoadout.cs) while it is on -- the same rule, so the weakest main skill still takes two casts (116,262 -> 176,562).
            //  Off (the test projects, PROJECT_DAWN_REFERENCE_LOADOUT=0): the equipment-only term as before.
            var wearer = new PlayerState { Job = CharacterJob.Berserker };

            if (RaidReferenceLoadout.Enabled)
            {
                wearer.PcSetId = RaidPcLoadout.DefaultSet;
                wearer.PcWeaponId = RaidPcLoadout.DefaultWeapon(CharacterJob.Berserker);
                RaidPcLoadout.Apply(wearer);
            }

            return rate * RaidPcLoadout.AttackTerm(null, wearer) * RaidBerserkerBuffs.Passive(id) * RaidBerserkerBuffs.Frenzy * RaidBerserkerBuffs.Reckless;
        }

        static float MobHpRule()
        {
            float min = float.MaxValue;

            foreach (var id in RoomMobMainSkills)
            {
                min = Math.Min(min, MainSkillCastDamage(id));
            }

            return (float)Math.Floor(2f * min);
        }
        public static readonly float RoomMobHp = MobHpRule();
        public const float RoomMobDamageRate = .5f / RoomMobCopies;
        static readonly Vector2[] RoomMobCopyOffset = { new Vector2(0, 0), new Vector2(.55f, .45f), new Vector2(-.55f, -.45f) };

        // One source mob -> RoomMobCopies room mobs around its source position.
        void SpawnRoomMobs(int kind, Vector2 at, int order, int facing)
        {
            for (int c = 0; c < RoomMobCopies; c++)
            {
                var p = at + RoomMobCopyOffset[c];
                p = new Vector2(Mathf.Clamp(p.x, -7.5f, 7.5f), Mathf.Clamp(p.y, -2.6f, 2.6f));
                NabelObjectives.Add(new NabelObjective
                {
                    Id = NabelObjectives.Count + 1,
                    Kind = NabelObjectiveKind.CorridorMob,
                    OwnerId = -1,
                    Position = p,
                    Anchor = p,
                    Destination = p,
                    Required = 1,
                    Hp = RoomMobHp,
                    MaxHp = RoomMobHp,
                    SpawnTick = TickIndex,
                    StateStartTick = TickIndex,
                    NextActionTick = TickIndex + 60 + ((order * RoomMobCopies + c) % 12) * 7,
                    Variant = kind,
                    Direction = facing,
                    RoomId = BossRoom
                });
            }
        }

        public static bool NabelMobFightable(NabelObjective o) => o.Active && o.Kind == NabelObjectiveKind.CorridorMob;
        // v70 (user): the raid is a dungeon of battlefields on a 3x3 grid. Steps 0..5 = mob room, Anima, mob room, Eldir,
        // mob room, Nabel; each room's door faces the next room, and walking through it moves the party there (arriving on
        // the opposite side). A cleared boss room stays as an empty room whose door leads on to the next mob room.
        public static readonly int[] NabelDungeonGridX =
        {
            0,
            1,
            1,
            2,
            2,
            1
        },
            NabelDungeonGridY = { 2, 2, 1, 1, 0, 0 }; // grid rows grow downward
        public const int NabelDungeonSteps = 6;
        public int NabelDungeonStep;
        public bool NabelBossRoomCleared;

        public static bool NabelDungeonBossStep(int step) => step % 2 == 1;

        // Door direction (world, y up) from a step toward the next one.
        public static Vector2 NabelDoorDirection(int step)
        {
            int s = Math.Max(0, Math.Min(NabelDungeonSteps - 2, step));
            return new Vector2(
                Math.Sign(NabelDungeonGridX[s + 1] - NabelDungeonGridX[s]),
                -Math.Sign(NabelDungeonGridY[s + 1] - NabelDungeonGridY[s]));
        }

        public static Vector2 NabelDoorPoint(int step)
        {
            var d = NabelDoorDirection(step);
            return new Vector2(d.x * 8.6f, d.y * 2.8f);
        }

        public static bool NabelThroughDoor(int step, Vector2 p)
        {
            var d = NabelDoorDirection(step);
            return d.x > 0 ? p.x >= NabelCorridorExitX : d.x < 0 ? p.x <= -NabelCorridorExitX : d.y > 0 ? p.y >= 2.6f : p.y <= -2.6f;
        }

        // Party arrival position in the next room: just inside the side opposite the door it came through.
        public static Vector2 NabelArrival(Vector2 came, int id)
        {
            if (came.x != 0)
            {
                return new Vector2(-came.x * 7f, (id - 1.5f) * .7f);
            }

            return new Vector2((id - 1.5f) * 1.1f, -came.y * 2.2f);
        }

        void ArriveParty(Vector2 came)
        {
            foreach (var p in Players)
            {
                p.Position = NabelArrival(came, p.Id);
                p.RoomId = BossRoom;
                p.JumpHeight = p.JumpVelocity = 0;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }
        }

        // Named boss down: the room stays (cleared) with its door open toward the next mob room.
        void BeginNabelBossRoomCleared()
        {
            ClearNabelMechanic();
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1e6f;
            AnimaScreenOpenerTick = -1;
            // v97: the party returns to the field room NabelReturnDelayTicks after the kill (NabelCorridorStartTick = return tick)
            NabelCorridor = true;
            NabelBossRoomCleared = true;
            NabelCorridorStartTick = TickIndex + NabelReturnDelayTicks;
            NabelCorridorClearTick = TickIndex;
            NabelCorridorNext = NabelStage + 1; // (the cell is kept: the party returns to the same room)
            Boss.Position = new Vector2(40, 0);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = 0;

            foreach (var p in Players)
            {
                if (p.Hp > 0)
                {
                    p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * .2f);
                }
            }

            NabelLocation = NabelBossField(NabelStage);
            NabelDungeonStep = NabelCellOfField(NabelLocation);
            CompleteNabelField();
            Boss.PatternName = NabelPatternRules.Name(NabelStage, 2) + " 처치 · Insert/N 상황판에서 다음 전장 선택";
            Emit("NabelStageClear", Boss.Position, NabelStage, -1);
            GrantNamedRaidBuff(); // 2026-11-20 user: a named kill gives one random raid buff (RaidSimulation.RaidBuffs.cs)
        }
        // v101 mob hit reactions (user 2026-11-10: 띄워지고 넘어지는 기능, 밀려나거나 -- 타격 피드백).
        //  Which hit pushes, launches or knocks down, and how hard, is the source attack info of the skill (HitSpec.Push / Lift /
        //  Reaction). How the engine turns those numbers into motion is not in the data; this model is an assumption:
        //   * push aside = horizontal speed in px/s, lift up = upward speed in px/s, gravity MobGravityPx (px/s^2);
        //   * [damage]: hit stun, sliding with the push (fading over the stun). A mob in the air is kept up by the hit's lift;
        //   * [down]: launched (or dropped where it stands when lift is 0), lies MobLyingTicks, then stands up;
        //   * [none]: no reaction. A hit on a lying mob only restarts its time on the floor;
        //   * a killed mob flies with the killing hit like a live one (its body is shown until it lands).
        //  Height = NabelObjective.StartHeight (px), upward speed = ArcHeight (px/s), horizontal speed = Anchor.x (world units/s).
        public const int MobAir = 3, MobLying = 4, MobDead = 9, MobLyingTicks = 45, MobBodyTicks = 90;
        public const float MobGravityPx = 1100f;

        void MobReact(NabelObjective o, HitSpec spec, float away, bool killed)
        {
            float push = spec != null ? spec.Push : 30f, lift = spec != null ? spec.Lift : 0f;
            int reaction = spec != null ? spec.Reaction : HitReaction.Damage;

            if (reaction == HitReaction.None && !killed)
            {
                return;
            }

            o.Anchor = new Vector2(away * push / 56f, 0);
            o.Direction = -(int)away;
            bool air = o.State == MobAir;

            if (air || reaction == HitReaction.Down || killed && lift > 0)
            {
                if (air)
                {
                    o.ArcHeight = Mathf.Max(o.ArcHeight, lift); // juggle: the hit's lift keeps it up
                }
                else
                {
                    o.StartHeight = 0;
                    o.ArcHeight = lift;
                }

                if (o.ArcHeight > 0 || o.StartHeight > 0)
                {
                    o.State = MobAir;
                    o.StateStartTick = TickIndex;
                    return;
                }

                o.State = MobLying;
                o.StateStartTick = TickIndex;
                o.NextActionTick = TickIndex + MobLyingTicks;
                return; // knocked down on the spot
            }

            if (o.State == MobLying)
            {
                o.NextActionTick = TickIndex + MobLyingTicks;
                return;
            }

            o.State = 2;
            o.StateStartTick = TickIndex;
            o.NextActionTick = TickIndex + NabelMobHitStunTicks;
        }

        // One tick in the air; landing puts a live mob on the floor.
        void MobFly(NabelObjective o)
        {
            o.ArcHeight -= MobGravityPx * FixedStep;
            o.StartHeight += o.ArcHeight * FixedStep;
            o.Position = new Vector2(Mathf.Clamp(o.Position.x + o.Anchor.x * FixedStep, -7.5f, 7.5f), o.Position.y);

            if (o.StartHeight > 0)
            {
                return;
            }

            o.StartHeight = 0;
            o.ArcHeight = 0;
            o.Anchor = Vector2.zero;

            if (o.Active)
            {
                o.State = MobLying;
                o.StateStartTick = TickIndex;
                o.NextActionTick = TickIndex + MobLyingTicks;
                Emit("NabelMobLand", o.Position, o.Id, -1);
            }
        }

        // v149 Bloody Rave pulls ordinary room mobs only (never the boss, never an elite): RaidPcSkills.RaveAttract*
        void RaveAttraction()
        {
            foreach (var p in Players)
            {
                if (p.Hp <= 0
                    || p.Departed
                    || p.ActiveSkill != SkillId.BloodyRave
                    || p.ActionDuration <= 0
                    || p.ActionElapsed >= p.ActionDuration)
                {
                    continue;
                }

                int choice = RaidVpEffects.Choice(p, SkillId.BloodyRave);

                // 2026-12-10 round 2: Gathering Rave (VP1) pulls over its own start body's 'Start / Stop Attraction' (0-485 ms)
                if (p.ActionElapsed < RaidPcSkills.RaveAttractFrom(choice)
                    || p.ActionElapsed >= RaidPcSkills.RaveAttractUntil(choice)
                    || !RaidPcSkills.Has("bloodyrave"))
                {
                    continue;
                }

                float k = RaidPcSkills.HitScale;
                float range = RaidPcSkills.RaveAttractRange * k * (choice == 2 ? 1.3f : 1f);
                var to = p.Position + new Vector2(p.ActionFacing * RaidPcSkills.RaveAttractKeep * k / RaidPcSkills.PxX, 0);
                float sx = (RaidPcSkills.RaveAttractSpeedX + (choice == 1
                    ? 200f
                    : 0f)) * k / RaidPcSkills.PxX * p.ActionRate * FixedStep,
                    sy = RaidPcSkills.RaveAttractSpeedY * k / RaidPcSkills.PxY * p.ActionRate * FixedStep;

                foreach (var o in NabelObjectives)
                {
                    if (!o.Active
                        || o.Kind != NabelObjectiveKind.CorridorMob
                        || o.RoomId != p.RoomId
                        || NabelMobElite(o.Variant)
                        || o.State == MobAir)
                    {
                        continue;
                    }

                    float dx = (o.Position.x - p.Position.x) * RaidPcSkills.PxX, dy = (o.Position.y - p.Position.y) * RaidPcSkills.PxY;

                    if ((choice != 1 && dx * p.ActionFacing < 0f) || dx * dx + dy * dy > range * range)
                    {
                        continue;
                    }

                    if (choice == 1 && p.VpHealSeq != p.ActionSequence)
                    {
                        p.VpHealSeq = p.ActionSequence;
                        float recovered = p.MaxHp * RaidVpEffects.Of(p, SkillId.BloodyRave).Heal;
                        p.Hp = Mathf.Min(p.MaxHp, p.Hp + recovered);
                        Emit("VpHeal", p.Position, recovered, p.Id);
                    }

                    float nx = o.Position.x + Mathf.Clamp(
                        to.x - o.Position.x,
                        -sx,
                        sx),
                        ny = o.Position.y + Mathf.Clamp(to.y - o.Position.y, -sy, sy);
                    o.Position = new Vector2(Mathf.Clamp(nx, -7.5f, 7.5f), Mathf.Clamp(ny, -2.6f, 2.6f));
                }
            }
        }

        void DamageNabelCorridorMobs(AttackZone zone)
        {
            if (!NabelCorridor)
            {
                return;
            }

            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.CorridorMob).ToArray())
            {
                if (zone.RoomId != o.RoomId
                    || HasHit(zone, -1000 - o.Id)
                    || !PlayerZoneHits(zone, -1000 - o.Id, o.Position, NabelMobHalf(o.Variant)))
                {
                    continue;
                }

                float dmg = PartyAdjustedDamage(
                    ElementDamageMob(zone, o),
                    Players.Find(p => p.Id == zone.OwnerId),
                    zone) * DarkCriticalDamage(
                        zone,
                        -1000 - o.Id) * ElementMagicCritical(
                            zone,
                            -1000 - o.Id); // 2026-11-21 element multiplier against the mob's .mob resistances (RaidSimulation.Elements.cs)
                dmg = RaidHp.Hit(dmg); // 2026-12-11 one rounded hit: mob HP stays a whole number (RaidHp)
                MarkHit(zone, -1000 - o.Id);
                SetOnDamageDealt(zone, Mathf.Min(o.Hp, dmg));
                o.Hp = Mathf.Max(0, o.Hp - dmg);

                if (zone.FromPlayer)
                {
                    VpOnContact(zone, -1000 - o.Id);
                    SetOnAttackSuccess(zone, o.Position);
                } // v139 VP heal / miss watch; 2026-11-20 set [attack success]
                  // v72 (user): ordinary mobs flinch (hit stun, interrupting a wind-up); elites keep super armor.
                  // v101 (user): the hit's source reaction pushes, launches or knocks the mob down (MobReact).
                var attacker = Players.Find(p => p.Id == zone.OwnerId);
                float away = attacker != null && attacker.Position.x > o.Position.x ? -1 : 1;
                var spec = zone.RestoredChargeFraction >= .9999f && zone.Skill >= SkillBook.LegacySkillCount &&
                    SkillBook.Get((SkillId)zone.Skill).OwnerJob == CharacterJob.FemaleNenMaster && SkillBook.Get((SkillId)zone.Skill).SourceListIndex == 12 ?
                    FullNenBallReaction : zone.ElementEvolution > 0 && attacker != null
                        ? SkillBook.AssimilateHit(SkillBook.For(attacker, (SkillId)zone.Skill), zone.HitIndex)
                        : zone.RestoredAssimilate != 0
                            ? SkillBook.AssimilateZoneHit(zone)
                            : SkillBook.HitFor(
                                zone.Skill,
                                zone.HitIndex,
                                zone.PlainBasicStep,
                                attacker != null ? attacker.Job : CharacterJob.Berserker,
                                zone.RestoredDarkVariant);

                if (zone.NoDown && spec != null && spec.Reaction == HitReaction.Down)
                {
                    spec = new HitSpec { Push = spec.Push, Lift = 0, Reaction = HitReaction.Damage };
                } // v139 VP "다운되지 않고 경직"
                if (!NabelMobElite(o.Variant))
                {
                    if (attacker != null && o.Hp > 0f)
                    {
                        int evolution = RaidVpEffects.Choice(attacker, (SkillId)zone.Skill);

                        if (zone.Skill == (int)SkillId.OutrageBreak && evolution == 1)
                        {
                            o.Position += (zone.Center - o.Position) * .25f;
                        }

                        if (zone.Skill == (int)SkillId.FatalBlood && evolution == 1)
                        {
                            o.Position += (attacker.Position + new Vector2(attacker.Facing * 150f * SourceWorldX, 0f) - o.Position) * .5f;
                        }

                        if (zone.Skill == (int)SkillId.BloodyRave && evolution == 1)
                        {
                            away = zone.Facing;
                        }
                    }

                    if (o.Hp > 0f && MuseRules.IsStageHit(zone))
                    {
                        MuseStagePull(o, zone); // 2026-12-10 드랍 더 비트 VP2 [attraction] (RaidSimulation.MuseVp.cs)
                    }

                    if (zone.Skill == (int)Palm.Id)
                    {
                        spec = zone.HitIndex == 0 ? PalmThrow : zone.HitIndex == 1 ? PalmContact : PalmWall;
                        away = zone.HitIndex == 2 ? -zone.Facing : zone.Facing;
                    }

                    if (o.Hp <= 0 || o.RestoredLateDarkHoldUntil <= TickIndex)
                    {
                        MobReact(o, spec, away, o.Hp <= 0);
                    }

                    if (zone.Skill == (int)Palm.Id && o.Hp > 0)
                    {
                        AddPalmContact(zone, o);
                    }
                }

                if (o.Hp > 0)
                {
                    ApplyNenContactStatus(zone, o, dmg);
                    ApplyGateElementDose(zone, o, dmg);
                    ApplyChargedThunderStun(zone, o);
                    ApplyElementIceStatus(zone, o);
                    ApplyMuseConfuse(zone, o); // 2026-12-10 드랍 더 비트 VP2 혼란 (RaidSimulation.MuseVp.cs)
                }

                if (o.Variant == MobNightmare)
                {
                    NightmareDamaged(o, zone.OwnerId); // 2026-11-20 stay cut (RaidSimulation.RaidBuffs.cs)
                }

                Emit("NabelMobHit", o.Position, dmg, zone.OwnerId);
                // v73: contact identity (same shape as boss hits) so the attacker's client can show its own hit at once.
                {
                    var hitEv = Events[Events.Count - 1];
                    hitEv.SourceId = zone.OwnerId;
                    hitEv.Skill = zone.Skill;
                    hitEv.SourceAction = zone.SourceAction;
                    hitEv.HitIndex = zone.HitIndex;
                    hitEv.Facing = zone.Facing;
                    hitEv.FeedbackKey = $"mob/{o.Id}/{zone.OwnerId}/{zone.SourceAction}/{zone.HitIndex}";
                }

                // (2026-11-20 FrameCapacityExceeded fix: no separate "SetDamage" event -- it repeated this hit for a server log line; the log reads
                //  the hit's SourceAction instead, GameRoom_RaidSetLog.cs)
                if (o.Hp <= 0)
                {
                    o.Active = false;
                    o.State = MobDead;
                    o.StateStartTick = TickIndex;
                    Emit("NabelMobDown", o.Position, o.Id, zone.OwnerId);
                }
            }
        }

        void UpdateNabelCorridor()
        {
            if (!NabelCorridor)
            {
                return;
            }

            UpdateBakalPreludeDoor();

            if (!NabelCorridor)
            {
                return;
            }

            UpdateNabelFieldReturn();
            UpdateNabelPortals();

            if (!NabelCorridor)
            {
                return;
            }

            var alive = Players.Where(p => p.Hp > 0 && !p.Departed).ToArray();

            foreach (var o in NabelObjectives)
            {
                if (!o.Active
                    && o.Kind == NabelObjectiveKind.CorridorMob
                    && o.State == MobDead
                    && (o.StartHeight > 0 || o.ArcHeight > 0)
                    && TickIndex - o.StateStartTick < MobBodyTicks)
                {
                    MobFly(o);
                }
            }

            RaveAttraction();

            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.CorridorMob && o.Variant != MobNightmare))
            { // 2026-11-20 the nightmare monster: attack x0, stands
                IceFenceSlow(o);
                var target = alive.OrderBy(p => (p.Position - o.Position).sqrMagnitude).FirstOrDefault();

                if (target == null)
                {
                    break;
                }

                var to = target.Position - o.Position;

                if (o.State == MobAir)
                {
                    MobFly(o);
                    continue;
                }

                if (o.State == MobLying)
                { // on the floor after a launch / knockdown, then back on its feet
                    if (TickIndex >= o.NextActionTick)
                    {
                        o.State = 0;
                        o.StateStartTick = TickIndex;
                        o.NextActionTick = TickIndex + 40;
                    }

                    continue;
                }

                if (MobFrozen(o) || o.RestoredNenStunUntil > TickIndex || o.RestoredLateDarkHoldUntil > TickIndex)
                {
                    continue; // 2026-11-21 freeze: stands still, no swing (RaidSimulation.Elements.cs)
                }

                if (o.State == 2)
                { // hit stun: slides with the hit's push (it fades out over the stun), then resumes
                    float left = 1f - (TickIndex - o.StateStartTick) / (float)NabelMobHitStunTicks;

                    if (left > 0)
                    {
                        o.Position = new Vector2(Mathf.Clamp(o.Position.x + o.Anchor.x * left * FixedStep, -7.5f, 7.5f), o.Position.y);
                    }

                    if (TickIndex >= o.NextActionTick)
                    {
                        o.State = 0;
                        o.StateStartTick = TickIndex;
                        o.NextActionTick = TickIndex + 40;
                    }

                    continue;
                }

                if (o.State == 1)
                { // winding up a swing
                    if (TickIndex >= o.NextActionTick)
                    {
                        o.State = 0;
                        o.StateStartTick = TickIndex;
                        o.NextActionTick = TickIndex + NabelCorridorAttackTicks;
                    }

                    continue;
                }

                // Mobs are never pinned to a wall, so players can reach both sides of them.
                float reach = NabelMobReach(o.Variant);
                bool elite = NabelMobElite(o.Variant);

                if (o.ElementBlindUntil > TickIndex && to.magnitude > reach)
                {
                    continue;
                }

                if (to.magnitude > reach * .85f)
                {
                    var next = o.Position + to.normalized * Mathf.Min(
                        to.magnitude,
                        NabelCorridorMobSpeed * (elite ? .75f : 1f) * ElementMobSpeed(o) * FixedStep);
                    o.Position = new Vector2(Mathf.Clamp(next.x, -7.5f, 7.5f), Mathf.Clamp(next.y, -2.6f, 2.6f));
                    o.Direction = to.x < 0 ? -1 : 1;
                }
                else if (TickIndex >= o.NextActionTick)
                {
                    o.State = 1;
                    o.StateStartTick = TickIndex;
                    o.NextActionTick = TickIndex + NabelCorridorTellTicks;
                    o.Direction = to.x < 0 ? -1 : 1;
                    float end = 0;
                    var z = Circle(
                        o.Position + new Vector2(o.Direction * (elite ? .9f : .45f), 0),
                        elite ? 1.3f : .75f,
                        NabelCorridorTellTicks * FixedStep * (elite ? 1.6f : 1f) / ElementMobSpeed(o, true),
                        .1f,
                        .2f,
                        NabelCorridorMobDamage * (elite ? 2 : RoomMobDamageRate),
                        "NabelMobSwing");
                    AddEnemy(z, 0, ref end);
                    z.RoomId = o.RoomId;
                }
            }

            if (NabelCorridorClearTick < 0 && !NabelObjectives.Any(o => o.Active && o.Kind == NabelObjectiveKind.CorridorMob))
            {
                NabelCorridorClearTick = TickIndex;

                if (BakalPrelude)
                {
                    OnBakalPreludeRoomCleared();
                    return;
                }

                if (!NabelInCamp && NabelCell >= 0)
                {
                    NabelCellClearedMask |= 1L << NabelCell; // v102: the cell stays empty
                }

                if (NabelLocation == NabelPlainCell)
                {
                    Boss.PatternName = NabelCellName(NabelCell) + " 정리 · 포탈로 옆 칸 이동";
                    Emit("NabelCorridorClear", Vector2.zero, NabelStage, -1);
                    return;
                }

                if (NabelLocation >= 0 && NabelFieldIsBoss(NabelLocation) && !NabelFieldCleared(NabelLocation))
                { // v97: the room is empty -> the boss gate opens
                    Boss.PatternName = "게이트 개방 · 중앙 원 안에서 입장";
                    Emit("NabelGateOpen", NabelGatePoint, NabelFieldBossStage(NabelLocation), -1);
                }
                else
                {
                    CompleteNabelField();
                    Boss.PatternName = "전장 정리 완료 · Insert/N 상황판에서 다음 전장 선택";
                }

                Emit("NabelCorridorClear", Vector2.zero, NabelStage, -1);
            }
        }
    }
}
