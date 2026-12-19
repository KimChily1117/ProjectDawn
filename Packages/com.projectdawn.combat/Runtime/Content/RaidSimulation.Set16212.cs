#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16212 마력의 영역 (가득찬 마력의 영역) equipment skills.
    //  16212_setskill01 in Research/set-skills-20261211/strings_16207_16210_16212.txt):
    //   [마공핵]: [time] 500 1 500 + not ap 42224 -> ap 42224 -> [passive object] 109128793 Magic_CenterBall_epic.obj. CenterBall_Dummy_epic.act
    //    teleports to the master, makes three 109128792 orbit balls (looks: no attack trigger) and [SET CUSTOM ACTION] 3 = Defense.
    //   일반모드 = CenterBall_Defense_epic.act: [SET MOVE PARENT WITH AXIS] 1 1 1 (rides on the wearer); [CHECK TIME] 1000 -> passive object
    //    109128781 Magic_CenterBall_Wave.obj [ARG VAR] 3 -> Wave_Dummy.act custom action 2 = Wave_Epic.act, attack info ball_epic_me.atk
    //    [equipment object damage] 779700 (0.1 % units) = 77,970 % ("마력 파동 피해량 : 77,970%"); Wave_Epic.ani frames 200/80/80/80 ms,
    //    [ATTACK CIRCLE] -200 -57 -125 400 115 300 on every frame, no reset -> ONE hit at spawn, radius 200 px (text "범위 : 200px") x 57.5 px
    //    depth. The 1000 ms trigger is on only while an enemy exists (triggers 5 / 6: [WHICH MONSTER] [IS DAMAGE ENABLE] every 100 ms).
    //    [CHECK TIME] 250: master without ap 42226 -> [SCRIPT APPENDAGE] 42227 -> epic.etc [on start appendage] 42227 -> [temporary type
    //    buff] ap 41656 attack_buff_dummy.apd `change status` move speed 250 (+25 %), ap 41657 attack_buff.apd `super armor`, ap 42226.
    //   추적모드 = [use command] (B) [cooltime] 5000 [grouping cooltime index] 0 toggles ap 41655 (on: [on start appendage] 41655 -> 109128053
    //    chase_bonus_dummy -> 109119484 chase_bonus_manager). The ball: CenterBall_Chase_epic.act ([WHICH MONSTER] [DISTANCE] <= 2000
    //    [GET TARGET] 1 `PRIORITY` `HIGH`, spline 500 ms) -> CenterBall_Attack_epic.act: [CHECK TIME] 1000 wave [ARG VAR] 7 = Wave_Epic_enemy
    //    (ball_epic_enemy.atk 460400 = 46,040 %, [ATTACK CIRCLE] -200 -42 ... 400 85 -> 200 x 42.5 px), [CHECK TIME] 500 re-target +
    //    [INTERPOLATION MOVE TARGET] 1000 ms `ACCEL`; [CHECK TIME] 250 with ap 42226 -> [SCRIPT APPENDAGE OFF] 41656 / 41657 / 42226 (the
    //    move speed and super armor end). Back to 일반 (B again): CenterBall_Return_epic.act spline 500 ms to the master, then Defense.
    //   마공 탄환: [my appendage] 41655 + [attack success] [cooltime] 1000 -> 109119485 chase_bonus_sign; chase_manager_loop.act [CHECK TIME]
    //    100 sees it -> four 109119486 chase_bonus_attack (custom action 1 = chase_attack_epic.act on Crystal_dummy.ani 10 x 50 ms):
    //    [GET TARGET] 1 `PRIORITY` `HIGH` within [DISTANCE] <= 1000, frame 9 (450 ms) [APPEND HIT AT DAMAGER POS] on that target,
    //    chase_attack_epic.atk 40850 each -> 4 x 4,085 % = 16,340 % ("마력 탄환 피해량 : 16,340%").
    //  미확인 / PROJECT RULE: `PRIORITY HIGH` = the boss, else an elite mob, else the mob with the highest HP MAX (RaidDarkEvolution's rule);
    //   distances are measured from the wearer; the spline / ACCEL paths are linear / quadratic ease-in here; the manager poll delay is taken
    //   as 100 ms; the B -> ball-action link (attack / return reacters 109128791 / 109128790) is engine-side, read from the text ("일반 <->
    //   추적") + ap 41655; the buffs switch at the action change (the original polls every 250 ms); the move speed +25 % needs the shared
    //   SetMoveSpeedBonus (MagicRealmMoveBonus below, lead diff); "[추적 타겟]" is the same PRIORITY HIGH target (no separate mark state).
    //   Events for the client: SetRealmMode, SetRealmWave, SetRealmBullet.
    public static class RaidMagicRealm
    {
        public const int Set = 16212;
        public const int SpawnMs = 500, WaveEveryMs = 1000, TravelMs = 500, RetargetMs = 500, MoveMs = 1000, CommandCoolMs = 5000;
        public const int BulletCoolMs = 1000, BulletPollMs = 100, BulletHitMs = 450, Bullets = 4;
        public const float NormalRate = 779700f / 1000f, ChaseRate = 460400f / 1000f, BulletRate = 40850f / 1000f;
        public const float WaveRadiusPx = 200f, NormalDepthPx = 57.5f, ChaseDepthPx = 42.5f, ChaseRangePx = 2000f, BulletRangePx = 1000f;
        public const float BulletHitPx = 1f, MoveSpeed = .25f;
        public const string WaveTag = "SetSkill16212Wave", BulletTag = "SetSkill16212Bullet";
        public const int Normal = 0, Chase = 1;

        // SetSkillI slots (ticks stored + 1, 0 = none)
        public const int IInit = 0, ISpawnAt = 1, IMode = 2, ITravelEnd = 3, ISettled = 4, IWaveNext = 5, IRetargetNext = 6, IMoveStart = 7,
            ICmdReady = 8, IBulletReady = 9, IBulletAt = 10, IBulletRoom = 11, IBulletFacing = 12;
        // SetSkillF slots
        public const int FBallX = 0, FBallY = 1, FFromX = 2, FFromY = 3, FToX = 4, FToY = 5;

        public static bool Worn(PlayerState p) => p != null && RaidSetEffects.SetPointTiers && RaidPcLoadout.EffectSet(p) == Set;

        public static int Mode(PlayerState p) => Worn(p) ? p.SetSkillI[IMode] : Normal;

        // ap 41656 / 41657 / 42226: the ball sits in 일반모드 (Defense action)
        public static bool Buffs(PlayerState p) => Worn(p) && p.SetSkillI[ISettled] == 1 && p.SetSkillI[IMode] == Normal;
    }

    public partial class RaidSimulation
    {
        // ap 41656 move speed + 250 (0.1 %) = +25 % (fraction, like the other Set*SpeedBonus parts) -- not yet added in SetMoveSpeedBonus
        public float MagicRealmMoveBonus(PlayerState p) => RaidMagicRealm.Buffs(p) ? RaidMagicRealm.MoveSpeed : 0f;

        partial void Tick16212(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            if (!RaidMagicRealm.Worn(p))
            {
                return;
            }

            var I = p.SetSkillI;
            var F = p.SetSkillF;

            if (I[RaidMagicRealm.IInit] == 0)
            {
                I[RaidMagicRealm.IInit] = 1;
                I[RaidMagicRealm.ISpawnAt] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.SpawnMs) + 1;
                I[RaidMagicRealm.IMode] = RaidMagicRealm.Normal;
            }

            if (I[RaidMagicRealm.ISpawnAt] > 0)
            {
                if (TickIndex < I[RaidMagicRealm.ISpawnAt] - 1)
                {
                    return;
                }

                I[RaidMagicRealm.ISpawnAt] = 0; // the ball appears on the wearer in 일반모드
                Settle16212(p);
                Emit("SetRealmMode", p.Position, RaidMagicRealm.Normal, p.Id);
            }

            if (p.Hp <= 0f || p.Departed)
            {
                return;
            }

            bool pressed = false;

            foreach (var c in commands)
            {
                if (c.PlayerId == p.Id && c.EquipmentCommand)
                {
                    pressed = true;
                }
            }

            if (pressed && TickIndex >= I[RaidMagicRealm.ICmdReady] - 1)
            {
                I[RaidMagicRealm.ICmdReady] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.CommandCoolMs) + 1;
                I[RaidMagicRealm.IMode] = I[RaidMagicRealm.IMode] == RaidMagicRealm.Normal ? RaidMagicRealm.Chase : RaidMagicRealm.Normal;
                I[RaidMagicRealm.ISettled] = 0;
                I[RaidMagicRealm.ITravelEnd] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.TravelMs) + 1;
                I[RaidMagicRealm.IMoveStart] = TickIndex + 1;
                F[RaidMagicRealm.FFromX] = F[RaidMagicRealm.FBallX];
                F[RaidMagicRealm.FFromY] = F[RaidMagicRealm.FBallY];
                Emit("SetRealmMode", p.Position, I[RaidMagicRealm.IMode], p.Id);
            }

            bool chase = I[RaidMagicRealm.IMode] == RaidMagicRealm.Chase;

            if (I[RaidMagicRealm.ISettled] == 0)
            { // chase (spline to the target) / return (spline to the wearer), 500 ms
                Vector2 to = chase && RealmStrongest(p, RaidMagicRealm.ChaseRangePx, out var t) ? t : p.Position;
                float k = Mathf.Clamp((TickIndex - (I[RaidMagicRealm.IMoveStart] - 1)) / (float)Math.Max(1, RaidSetEffects.Ticks(RaidMagicRealm.TravelMs)), 0f, 1f);
                F[RaidMagicRealm.FBallX] = F[RaidMagicRealm.FFromX] + (to.x - F[RaidMagicRealm.FFromX]) * k;
                F[RaidMagicRealm.FBallY] = F[RaidMagicRealm.FFromY] + (to.y - F[RaidMagicRealm.FFromY]) * k;

                if (TickIndex >= I[RaidMagicRealm.ITravelEnd] - 1)
                {
                    Settle16212(p);
                }
            }
            else if (!chase)
            {
                F[RaidMagicRealm.FBallX] = p.Position.x; // rides on the wearer
                F[RaidMagicRealm.FBallY] = p.Position.y;
            }
            else
            {
                if (TickIndex >= I[RaidMagicRealm.IRetargetNext] - 1)
                {
                    I[RaidMagicRealm.IRetargetNext] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.RetargetMs) + 1;

                    if (RealmStrongest(p, RaidMagicRealm.ChaseRangePx, out var t))
                    {
                        F[RaidMagicRealm.FFromX] = F[RaidMagicRealm.FBallX];
                        F[RaidMagicRealm.FFromY] = F[RaidMagicRealm.FBallY];
                        F[RaidMagicRealm.FToX] = t.x;
                        F[RaidMagicRealm.FToY] = t.y;
                        I[RaidMagicRealm.IMoveStart] = TickIndex + 1;
                    }
                }

                if (I[RaidMagicRealm.IMoveStart] > 0)
                { // `ACCEL` over 1000 ms (quadratic ease-in here)
                    float k = Mathf.Clamp((TickIndex - (I[RaidMagicRealm.IMoveStart] - 1)) / (float)RaidSetEffects.Ticks(RaidMagicRealm.MoveMs), 0f, 1f);
                    k *= k;
                    F[RaidMagicRealm.FBallX] = F[RaidMagicRealm.FFromX] + (F[RaidMagicRealm.FToX] - F[RaidMagicRealm.FFromX]) * k;
                    F[RaidMagicRealm.FBallY] = F[RaidMagicRealm.FFromY] + (F[RaidMagicRealm.FToY] - F[RaidMagicRealm.FFromY]) * k;
                }
            }

            // the wave every 1000 ms of the settled action, only while an enemy exists
            if (I[RaidMagicRealm.ISettled] == 1 && TickIndex >= I[RaidMagicRealm.IWaveNext] - 1)
            {
                I[RaidMagicRealm.IWaveNext] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.WaveEveryMs) + 1;

                if (SetEnemiesNear(p, float.MaxValue).Count > 0)
                {
                    var at = new Vector2(F[RaidMagicRealm.FBallX], F[RaidMagicRealm.FBallY]);
                    AddZone(new AttackZone
                    {
                        Center = at,
                        HalfSize = new Vector2(
                            RaidMagicRealm.WaveRadiusPx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                            (chase ? RaidMagicRealm.ChaseDepthPx : RaidMagicRealm.NormalDepthPx) * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                        Shape = ZoneShape.Ellipse,
                        Telegraph = 0f,
                        ActiveTime = FixedStep,
                        Recovery = 0f,
                        Damage = (chase ? RaidMagicRealm.ChaseRate : RaidMagicRealm.NormalRate) * RaidPcLoadout.AttackTerm(this, p),
                        Tag = RaidMagicRealm.WaveTag,
                        FromPlayer = true,
                        RoomId = p.RoomId,
                        OwnerId = p.Id,
                        SourceAction = -16212,
                        HitIndex = 0,
                        Skill = -1,
                        Facing = p.Facing,
                        Age = 0f
                    });
                    var e = Emit2("SetRealmWave", at, I[RaidMagicRealm.IMode], -1);
                    e.SourceId = p.Id;
                    e.RoomId = p.RoomId;
                    e.Facing = p.Facing;
                }
            }

            // 마공 탄환: four hits at 450 ms on the PRIORITY HIGH target within 1000 px
            if (I[RaidMagicRealm.IBulletAt] > 0 && TickIndex >= I[RaidMagicRealm.IBulletAt] - 1)
            {
                I[RaidMagicRealm.IBulletAt] = 0;

                if (chase && RealmStrongest(p, RaidMagicRealm.BulletRangePx, out var t))
                {
                    for (int h = 0; h < RaidMagicRealm.Bullets; h++)
                    {
                        AddZone(new AttackZone
                        {
                            Center = t,
                            HalfSize = new Vector2(
                                RaidMagicRealm.BulletHitPx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                                RaidMagicRealm.BulletHitPx * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                            Shape = ZoneShape.Ellipse,
                            Telegraph = 0f,
                            ActiveTime = FixedStep,
                            Recovery = 0f,
                            Damage = RaidMagicRealm.BulletRate * RaidPcLoadout.AttackTerm(this, p),
                            Tag = RaidMagicRealm.BulletTag,
                            FromPlayer = true,
                            RoomId = I[RaidMagicRealm.IBulletRoom],
                            OwnerId = p.Id,
                            SourceAction = -16213,
                            HitIndex = h,
                            Skill = -1,
                            Facing = I[RaidMagicRealm.IBulletFacing],
                            Age = 0f
                        });
                    }

                    var e = Emit2("SetRealmBullet", t, RaidMagicRealm.Bullets, -1);
                    e.SourceId = p.Id;
                    e.RoomId = I[RaidMagicRealm.IBulletRoom];
                }
            }
        }

        void Settle16212(PlayerState p)
        {
            var I = p.SetSkillI;
            I[RaidMagicRealm.ISettled] = 1;
            I[RaidMagicRealm.ITravelEnd] = 0;
            I[RaidMagicRealm.IWaveNext] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.WaveEveryMs) + 1;
            I[RaidMagicRealm.IRetargetNext] = TickIndex + 1;
            I[RaidMagicRealm.IMoveStart] = 0;

            if (I[RaidMagicRealm.IMode] == RaidMagicRealm.Normal)
            {
                p.SetSkillF[RaidMagicRealm.FBallX] = p.Position.x;
                p.SetSkillF[RaidMagicRealm.FBallY] = p.Position.y;
            }
        }

        // `PRIORITY` `HIGH` (미확인 rule): the boss (its hurt centre), else an elite mob, else the mob with the highest HP MAX, within px of the wearer
        bool RealmStrongest(PlayerState p, float px, out Vector2 at)
        {
            at = p.Position;

            if (p.RoomId == BossRoomId && Boss.Hp > 0f && !BossUntargetable && Boss.TransitionTime <= 0f && SetDistancePx(p, Boss.Position) <= px)
            {
                at = CurrentBossHurtCentre;
                return true;
            }

            NabelObjective best = null;

            foreach (var o in NabelObjectives)
            {
                if (!o.Active || o.RoomId != p.RoomId || o.Kind != NabelObjectiveKind.CorridorMob || SetDistancePx(p, o.Position) > px)
                {
                    continue;
                }

                bool elite = NabelMobElite(o.Variant);

                if (best == null || elite && !NabelMobElite(best.Variant)
                    || elite == NabelMobElite(best.Variant) && (o.MaxHp > best.MaxHp || o.MaxHp == best.MaxHp && o.Id < best.Id))
                {
                    best = o;
                }
            }

            if (best == null)
            {
                return false;
            }

            at = best.Position;
            return true;
        }

        partial void Hit16212(PlayerState p, AttackZone zone, Vector2 target)
        {
            if (!RaidMagicRealm.Worn(p) || zone == null || zone.Tag == RaidMagicRealm.WaveTag || zone.Tag == RaidMagicRealm.BulletTag)
            {
                return; // the set's own objects are not [attack success] sources (the SetZone rule)
            }

            var I = p.SetSkillI;

            if (I[RaidMagicRealm.IMode] != RaidMagicRealm.Chase || TickIndex < I[RaidMagicRealm.IBulletReady] - 1)
            {
                return;
            }

            I[RaidMagicRealm.IBulletReady] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.BulletCoolMs) + 1;
            I[RaidMagicRealm.IBulletAt] = TickIndex + RaidSetEffects.Ticks(RaidMagicRealm.BulletPollMs + RaidMagicRealm.BulletHitMs) + 1;
            I[RaidMagicRealm.IBulletRoom] = p.RoomId;
            I[RaidMagicRealm.IBulletFacing] = p.Facing;
        }

        partial void SuperArmor16212(PlayerState p, ref bool on)
        {
            if (RaidMagicRealm.Buffs(p))
            {
                on = true; // ap 41657 `super armor`
            }
        }
    }
}
