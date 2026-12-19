using System;
using System.Collections.Generic;
using System.Linq;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        IEnumerable<PlayerState> MuseRecipients(
            PlayerState caster,
            bool includeSelf,
            float sourceRadius = 1000) => Players.Where(p => p.Hp > 0
            && !p.Departed
            && !p.Disconnected
            && p.RoomId == caster.RoomId
            && (includeSelf || p.Id != caster.Id)
            && (p.Position - caster.Position).sqrMagnitude <= (sourceRadius / 56f) * (sourceRadius / 56f));

        void ApplyMuseAwakening(PlayerState caster, int duration, bool encore)
        {
            foreach (var p in MuseRecipients(caster, true))
            {
                var b = p.MuseBuffs;
                var m = caster.Muse;

                // 2026-12-02: OnTheStage_explain / FinaleSpecialStory_explain "스킬 시전 시 파티원에게 아드레날린 랩소디 버프의 효과가 1회 적용되며, 뮤즈 자신에게는
                //  유명세의 효과도 함께 적용된다" -- the party members get ONE Adrenaline Rhapsody (the score-5 effect: 12 s, amplifies Lovely Tempo x1.1) at the cast; not on an encore.
                if (!encore && p.Id != caster.Id)
                {
                    b.RhapsodyUntil = Math.Max(b.RhapsodyUntil, TickIndex + 720);
                }

                // Multiple buffers do not multiply awakenings; stronger active effect wins. v208: FINALE (399.8 at spirit 2500) therefore replaces an
                //  active On the Stage (366.8) and an On the Stage cast during FINALE is skipped. Whether the original overwrites in one slot is
                //  unconfirmed (Research/muse-awakening-20261119.md 미확인 4) -- kept as before. One Muse cannot overlap them (cooldown link).
                float strength = p.Id == caster.Id ? 0 : m.LastAwakeningStrength;

                if (b.AwakeningUntil > TickIndex && b.AwakeningStrength > strength)
                {
                    continue;
                }

                bool same = b.AwakeningSource == caster.Id && b.AwakeningUntil > TickIndex;
                b.AwakeningUntil = (encore && same ? b.AwakeningUntil : TickIndex) + duration;
                b.AwakeningStrength = strength;
                b.AwakeningSpeed = m.LastAwakeningSpeed;
                b.AwakeningSource = caster.Id;
                Emit(encore ? "MuseEncoreBuff" : "MuseAwakeningBuff", p.Position, b.AwakeningStrength, p.Id);
            }
        }

        void CompleteMuseMusic(PlayerState p, MuseMusicResult result)
        {
            var m = p.Muse;

            if (result.Kind == MuseMusicResultKind.AwakeningNote)
            {
                if (result.Correct)
                {
                    m.Power = Math.Min(10, m.Power + 1);
                    m.Groove = Math.Min(10, m.Groove + 1);
                }

                Emit(result.Correct ? "MuseNoteSuccess" : "MuseNoteMiss", p.Position, m.Cursor, p.Id);
                return;
            }

            if (result.Kind == MuseMusicResultKind.Progress || result.Kind == MuseMusicResultKind.FixedComplete)
            {
                Emit("MuseNoteSuccess", p.Position, m.Cursor, p.Id);
                return;
            }

            if (result.Kind == MuseMusicResultKind.SongFailed)
            {
                MuseNoteInputQueue.Clear(p);
                p.AttackTime = 0;
                CancelPlayerAction(p);
                Emit("MuseSongFailed", p.Position, result.ScoreId, p.Id);
                return;
            }

            if (result.Kind != MuseMusicResultKind.SongComplete)
            {
                return;
            }

            MuseNoteInputQueue.Clear(p);
            p.AttackTime = 0;
            CancelPlayerAction(p);
            MuseStageTrim(p); // spirit consumed
            if (result.ScoreId == 3 && MuseHasAlly(p))
            {
                MuseStageTrim(p); // Sweet Cantabile buff applied to an ally
            }

            m.CompletedScore = result.ScoreId;
            m.CompletedScoreTick = TickIndex;
            m.CompletedScoreEnhanced = result.Enhanced;
            // Play the completed score for one second (Dawn recovery); the source layer uses its own frame times.
            p.ActionElapsed = 0;
            p.ActionDuration = 1;
            p.AttackTime = 1;
            p.ActionRate = 1;

            if (result.Enhanced)
            {
                p.Invulnerable = Math.Max(p.Invulnerable, .5f); // Dawn's completed-song protection length.
            }

            foreach (var t in MuseRecipients(p, true))
            {
                var b = t.MuseBuffs;
                int extra = result.Enhanced ? 1 : 0;

                // v210: an indefinite Tempo / 오늘의 주인공 has nothing to extend (RaidMaintenanceBuffs); timed ones keep the source extension.
                if (b.TempoUntil > TickIndex && !RaidMaintenanceBuffs.IsIndefinite(b.TempoUntil))
                {
                    b.TempoUntil += 900 * (1 + extra);
                }

                if (b.MainStarUntil > TickIndex && !RaidMaintenanceBuffs.IsIndefinite(b.MainStarUntil))
                {
                    b.MainStarUntil += 900 * (1 + extra);
                }

                switch (result.ScoreId)
                {
                    case 1:
                        t.StunTime = 0;
                        if (result.Enhanced)
                        {
                            b.ResistUntil = TickIndex + 600;
                        }

                        break;
                    case 2:
                        b.ShieldUntil = TickIndex + 120 + 90 * extra;
                        b.ShieldHp = Math.Max(b.ShieldHp, p.MaxHp * .04f);
                        break;
                    case 3:
                        b.HealUntil = TickIndex + 300;
                        b.NextHealTick = TickIndex + 60;
                        b.HealFraction = .064f * (result.Enhanced ? 1.5f : 1);
                        break;
                    case 4:
                        b.SpeedUntil = TickIndex + 900;
                        b.SpeedBonus = .15f + (result.Enhanced ? .10f : 0); // 2026-12-11 feelhappy.skl level 10 (growtype max) row 15000 / 150 / 150 / 150 -> +15.0 % (was the level 1 row 105); 유명세 static 5 x 0.1 = +10.0 %
                        break;
                    case 5:
                        b.RhapsodyUntil = TickIndex + 720;
                        break;
                    case 6:
                        b.RangeUntil = TickIndex + 1200 + 600 * extra;
                        b.RangeBonus = .105f;
                        break;
                }
            }

            Emit(result.Enhanced ? "MuseSongEnhanced" : "MuseSongComplete", p.Position, result.ScoreId, p.Id);
        }

        void MuseHeal(PlayerState p, float amount, int source)
        {
            float restored = Math.Min(Math.Max(0, amount), p.MaxHp - p.Hp);

            if (restored <= 0)
            {
                return;
            }

            p.Hp += restored;
            Emit("Heal", p.Position, restored, p.Id);
            Events[Events.Count - 1].SourceId = source;
        }

        float AbsorbMuseDamage(PlayerState p, float amount)
        {
            if (MuseRules.IsPlaying(p) || p.Muse.CompletedScore > 0 && TickIndex < p.Muse.CompletedScoreTick + 60)
            {
                amount *= .8f;
            }

            var b = p.MuseBuffs;

            if (b.ShieldUntil > TickIndex && b.ShieldHp > 0)
            {
                float blocked = Math.Min(amount, b.ShieldHp);
                b.ShieldHp -= blocked;
                amount -= blocked;

                if (b.ShieldHp <= 0)
                {
                    Emit("MuseShieldBreak", p.Position, blocked, p.Id);
                }
            }

            return amount;
        }

        void RecoverMuseResource(PlayerState p, AttackZone hit)
        {
            if (p != null && p.Job == CharacterJob.Muse)
            {
                MuseStageSensationTrim(p); // Sensation: the Muse's hit puts the elemental damage debuff on the enemy
            }

            if (p == null || p.Job != CharacterJob.Muse || MuseRules.IsAwakening((SkillId)hit.Skill))
            {
                return;
            }

            if (p.Muse.LastResourceAction >= hit.SourceAction)
            {
                return;
            }

            // Dawn policy: one bar per successful action, not per target or multihit frame.
            p.Muse.LastResourceAction = hit.SourceAction;
            p.Muse.LastResourceHit = hit.HitIndex;
            p.Muse.Power = Math.Min(10, p.Muse.Power + 1);
            p.Muse.Groove = Math.Min(10, p.Muse.Groove + 1);
        }
    }
}
