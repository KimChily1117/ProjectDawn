#nullable disable
using System;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    //  CNSkillInvincibleAppendage is on the character OR the current body frame has no [DAMAGE BOX] / is UNBREAKABLE. Windows that come from
    //  the body ANI are anchored on the action clock (the same clock that plays those frames here); code-set times are real seconds.
    //   From  = action-clock second the window opens (runs to the end of the action); < 0 = none during the action
    //   Start = real seconds of invincibility from the cast
    //   Tail  = real seconds after the action ends by itself (not when another skill replaces it)
    //  Not here (reported 미확인 / needs a grab or performance model): 열파참 / 블러드러스트 / 블러드 스내치 (only after a successful grab),
    //  아웃레이지 브레이크 base (ready-stage length is engine-driven), 유명세, 핫 데뷔.
    public static class RaidSkillInvincible
    {
        public struct Window
        {
            public float From, Start, Tail;
        }

        static readonly Window None = new Window { From = -1 };

        public static Window Of(CharacterJob job, SkillDef d)
        {
            if (d == null)
            {
                return None;
            }

            if (job == CharacterJob.Berserker)
            {
                // 붕산격 hopsmash.skl static[10] = 500: CNSkillInvincibleAppendage for 500 ms when the state ends into stand; none during the skill
                return d.Id == SkillId.HopSmash ? new Window { From = -1, Tail = .5f } : None;
            }

            if (d.OwnerJob != job)
            {
                return None;
            }

            if (job == CharacterJob.FemaleDarkTemplar)
            {
                switch (d.SourceListIndex)
                {
                    case 60: return new Window { From = 0 };    // 섀도 하이딩: every body frame of enter / hide / exit has no DAMAGE BOX
                    case 61: return new Window { From = .36f }; // 섀도 스내쳐: Casting_body 6 frames / 360 ms hittable (superarmor); Hide_body no box, Attack_body UNBREAKABLE
                }
            }
            else if (job == CharacterJob.FemaleNenMaster)
            {
                switch (d.SourceListIndex)
                {
                    case 2: return new Window { From = -1, Start = .6f, Tail = .1f };  // 크라우치: [level info] column 3 = 600 ms from the sit, static[0] = 100 ms after standing
                    case 25: return new Window { From = .228f };                       // 섬광환격: Cast_body 168 ms + Attack01 frames 0-1 (60 ms) hittable, no DAMAGE BOX after
                    case 120: return new Window { From = .14f };                       // 천뢰분신보: Start_body 14 frames / 140 ms hittable, StartRush .. End no DAMAGE BOX
                }
            }

            return None;
        }
    }

    public partial class RaidSimulation
    {
        //  when the character lands into stand, removed at once when another skill state starts.
        const float EnhancedBackstepTail = .8f;

        // the live action is the enhanced backstep that started EnhancedBackstepUntil's cool time (40 s cancel / 30 s hit, ElementBuffs.cs)
        bool EnhancedBackstepLive(PlayerState p)
        {
            var step = SkillBook.BackstepFor(p.Job);

            if (step == null || p.ActiveSkill != step.Id || p.ActionDuration <= 0f || p.EnhancedBackstepUntil <= TickIndex)
            {
                return false;
            }

            int left = p.EnhancedBackstepUntil - TickIndex, hitTicks = SourceBuffTicks(30f), cancelTicks = SourceBuffTicks(40f);
            int age = left > hitTicks ? cancelTicks - left : hitTicks - left;
            return age >= 0 && age * FixedStep <= p.ActionDuration / Math.Max(.01f, p.ActionRate) + 4 * FixedStep;
        }

        //  +500 ms for 열파참 (vaneslash.skl static[0]) and 블러드 스내치 (bloodsnatch.skl static[17]); 블러드러스트 has nothing after.
        //  PROJECT RULE (user 2026-12-08: "히트 되면 무적하는걸로"): there is no grab model here and raid bosses cannot be grabbed, so any
        //  hit of the skill on any target counts as the grab. Set once as the rest of the action + the tail (not dropped when the action is cut).
        void GrabHitInvincible(AttackZone zone)
        {
            if (zone == null || !zone.FromPlayer || zone.OwnerId < 0 || zone.OwnerId >= Players.Count)
            {
                return;
            }

            float tail;

            if (zone.Skill == (int)SkillId.VaneSlash || zone.Skill == (int)SkillId.BloodSnatch)
            {
                tail = .5f;
            }
            else if (zone.Skill == (int)SkillId.Bloodlust)
            {
                tail = 0f;
            }
            else
            {
                return;
            }

            var p = Players[zone.OwnerId];

            if (p.Job != CharacterJob.Berserker || p.Hp <= 0f || (int)p.ActiveSkill != zone.Skill || zone.SourceAction != p.ActionSequence
                || p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration)
            {
                return;
            }

            p.Invulnerable = Math.Max(p.Invulnerable, (p.ActionDuration - p.ActionElapsed) / Math.Max(.01f, p.ActionRate) + tail);
        }

        // 크라우치 (user 2026-12-08: "크라우치 c로 캔슬도 가능해야해"). crouch.skl [special feature] "점프 키 입력 시 스킬 종료": the jump key
        //  stands the character up at once; the 100 ms after-standing window applies as when the pose runs out (static[0]).
        bool StandFromCrouch(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleNenMaster || p.Hp <= 0f || p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration)
            {
                return false;
            }

            var d = CurrentActionDef(p);

            if (d == null || d.OwnerJob != CharacterJob.FemaleNenMaster || d.SourceListIndex != 2)
            {
                return false;
            }

            p.ActionElapsed = p.ActionDuration;
            p.AttackTime = 0f;
            p.Invulnerable = Math.Max(p.Invulnerable, RaidSkillInvincible.Of(p.Job, d).Tail);
            return true;
        }

        void CastSkillInvincible(PlayerState p, SkillDef def)
        {
            var w = RaidSkillInvincible.Of(p.Job, def);

            if (w.Start > 0f)
            {
                p.Invulnerable = Math.Max(p.Invulnerable, w.Start);
            }
        }

        // every tick an action advances; `before` = the action clock before this tick
        void RefreshSkillInvincible(PlayerState p, float before)
        {
            if (p == null || p.Hp <= 0f || p.ActionDuration <= 0f || before >= p.ActionDuration)
            {
                return;
            }

            bool ended = p.ActionElapsed >= p.ActionDuration;

            if (EnhancedBackstepLive(p))
            {
                p.Invulnerable = Math.Max(p.Invulnerable, ended ? EnhancedBackstepTail : 2 * FixedStep);
                return;
            }

            var w = RaidSkillInvincible.Of(p.Job, CurrentActionDef(p));

            if (ended)
            {
                if (w.Tail > 0f)
                {
                    p.Invulnerable = Math.Max(p.Invulnerable, w.Tail);
                }
            }
            else if (w.From >= 0f && p.ActionElapsed >= w.From)
            {
                p.Invulnerable = Math.Max(p.Invulnerable, 2 * FixedStep);
            }
        }
    }
}
