using System;
using System.Linq;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        //  적용중인 쿨타임 1초 감소 (최대 25초) - 신수력 소모 시 - 밤과 꿈 : 아군에게 회복 효과 적용 시 - 달콤한 칸타빌레 : 아군에게 버프 적용 시 - 센세이션 : 속성 피해량 증가 효과
        //  적용 시 (쿨타임 5초)". The text sits in the Sound of Muse variation options (vp1/vp2), so it needs one of them chosen; squad bots (no VP loadout) always have it.
        //  Modelled: spirit consumption = a completed score; Night and Dream / Sweet Cantabile = applied to at least one ally besides the Muse; Sensation = a Muse hit on an enemy
        //  (the debuff is not applied in single play, so Players.Count > 1), at most once per 5 s (the 5 s only runs while a trim actually happened). Only the cool time that is
        //  running is cut, never below 0; the counter resets when On the Stage (or FINALE through the link) starts a new cool time. Original numbers beyond the text: not in the .skl.
        public const float StageCdTrimStep = 1f, StageCdTrimMax = 25f;
        public const int StageSensationIcdTicks = 300;

        public static bool StageCdTrimActive(PlayerState p) => p != null
            && p.Job == CharacterJob.Muse
            && (p.Id >= SquadBots.IdBase || RaidVpEffects.Choice(p, SkillId.MuseSoundOfMuse) > 0);

        bool MuseStageTrim(PlayerState p)
        {
            if (!StageCdTrimActive(p))
            {
                return false;
            }

            int i = (int)SkillId.MuseOnTheStage;
            float cd = p.Cooldowns[i], room = StageCdTrimMax - p.Muse.StageCdTrimmed;

            if (cd <= 0f || room <= 0f)
            {
                return false;
            }

            float d = Math.Min(StageCdTrimStep, Math.Min(room, cd));
            p.Muse.StageCdTrimmed += d;
            p.Cooldowns[i] = cd - d;
            return true;
        }

        void MuseStageSensationTrim(PlayerState p)
        {
            if (p == null || Players.Count < 2 || TickIndex < p.Muse.SensationReadyTick || !StageCdTrimActive(p))
            {
                return;
            }

            if (MuseStageTrim(p))
            {
                p.Muse.SensationReadyTick = TickIndex + StageSensationIcdTicks;
            }
        }

        bool MuseHasAlly(PlayerState p) => MuseRecipients(p, false).Any();

        bool CanBeginMuseSkill(PlayerState p, SkillId skill)
        {
            if (p.Job != CharacterJob.Muse)
            {
                return true;
            }

            if (skill == SkillId.MuseEncore)
            {
                return p.Muse.EncoreAvailable && TickIndex < p.Muse.EncoreUntilTick && p.Muse.Mode == MusePerformanceMode.None;
            }

            if (skill == SkillId.MuseFanService)
            {
                return ReviveCharges > 0
                    && Players.Any(t => t.Id != p.Id && t.RoomId == p.RoomId && t.Hp <= 0 && !t.Departed && !t.Disconnected);
            }

            return true;
        }

        bool HandleMusePerformanceInput(PlayerState p, PlayerCommand command)
        {
            if (p.Job != CharacterJob.Muse || p.Muse.Mode == MusePerformanceMode.None)
            {
                return false;
            }

            if (p.Disconnected || p.Departed || p.Hp <= 0)
            {
                CancelMuseMusic(p);
                return false;
            }

            bool song = p.Muse.Mode == MusePerformanceMode.Power || p.Muse.Mode == MusePerformanceMode.Groove;

            if (command != null && song)
            {
                var backstep = SkillBook.BackstepFor(p.Job);

                if (backstep != null && command.Pressed(backstep.Id) && p.EnhancedBackstepUntil <= TickIndex &&
                   p.Mp >= backstep.Mp && p.JumpHeight <= 0 && p.JumpVelocity <= 0)
                {
                    // The same backstep key interrupts a song and consumes the attack-cancel cooldown.
                    CancelMuseMusic(p);

                    if (TrySkill(p, backstep.Id))
                    {
                        ProtectEnhancedBackstep(p, backstep, false);
                        return true;
                    }
                }

                // Music may be cancelled into an awakening; ordinary attacks cannot leak through note keys.
                foreach (var awakening in new[] { SkillId.MuseFinale, SkillId.MuseOnTheStage, SkillId.MuseIntro })
                {
                    if (command.Pressed(awakening)
                        && p.Cooldowns[(int)awakening] <= 0
                        && p.Mp >= SkillBook.Get(awakening).Mp
                        && !AwakeningLinkBlocked(p, SkillBook.Get(awakening)))
                    {
                        CancelMuseMusic(p);
                        TrySkill(p, awakening);
                        return true;
                    }
                }

                if (command.CancelMusePerformance || command.Guard || command.Dash)
                {
                    CancelMuseMusic(p);
                    return false;
                }
            }

            if (command != null && command.MuseNote > 0)
            {
                var result = MuseMusicRules.Feed(p.Muse, command.MuseNote, TickIndex);
                CompleteMuseMusic(p, result);
            }

            p.Running = false;
            return true;
        }

        void CancelMuseMusic(PlayerState p)
        {
            p.Muse.Mode = MusePerformanceMode.None;
            p.Muse.AwakeningBuffTick = 0;
            p.Muse.AwakeningEndTick = 0;
            MuseNoteInputQueue.Clear(p);
            p.AttackTime = 0;
            CancelPlayerAction(p);
            Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
        }

        void ApplyMuseSong(PlayerState p, SkillId skill)
        {
            if (p.Job != CharacterJob.Muse)
            {
                return;
            }

            var m = p.Muse;

            if (skill == SkillId.MuseEffectorPower || skill == SkillId.MuseEffectorGroove)
            {
                MuseNoteInputQueue.Clear(p);
                // Deterministic source-independent note generation; never consumes the boss-pattern RNG.
                int note = 1 + (int)(((uint)TickIndex * 1664525u + (uint)p.Id * 1013904223u + (uint)p.ActionSequence) % 3u);
                MuseMusicRules.Begin(
                    m,
                    skill == SkillId.MuseEffectorPower ? MusePerformanceMode.Power : MusePerformanceMode.Groove,
                    TickIndex,
                    note,
                    null);
                p.AttackTime = 5f;
                p.ActionDuration = 5f;
                p.ActionRate = 1;
                Emit("MuseMusicStart", p.Position, (int)m.Mode, p.Id);
                return;
            }

            if (skill == SkillId.MuseFinale || skill == SkillId.MuseOnTheStage)
            {
                MuseNoteInputQueue.Clear(p);
                uint random = (uint)(TickIndex + 1) * 747796405u + (uint)(p.Id + 1) * 2891336453u;
                var notes = new int[6];

                for (int i = 0; i < notes.Length; i++)
                {
                    random = random * 1664525u + 1013904223u;
                    notes[i] = 1 + (int)(random % 3);
                }

                int castTick = TickIndex;
                // Source callbacks: ready 360ms + A 1080ms + B's StartInputEncore 240ms.
                int inputDelay = skill == SkillId.MuseFinale ? 101 : 76;
                MuseMusicRules.Begin(
                    m,
                    skill == SkillId.MuseFinale ? MusePerformanceMode.Finale : MusePerformanceMode.OnTheStage,
                    castTick + inputDelay,
                    1,
                    notes);
                m.UntilTick = castTick + (int)Math.Round(SkillBook.Get(skill).Duration * 60);
                m.AwakeningEndTick = m.UntilTick;
                // Source FINALE first-awakening link: ready 360ms + A's AppendBuff 480ms.
                // Stage: source A 420ms + B01 AppendBuff 840ms; state stitching is provisional.
                m.AwakeningBuffTick = castTick + (skill == SkillId.MuseFinale ? 51 : 76);
                m.AwakeningBuffApplied = false;
                m.EncoreAvailable = false;
                m.EncoreDurationTicks = 0;
                m.EncoreSourceSkill = (int)skill;
                m.LastAwakeningTick = castTick;
                // v208: each awakening's own original value (no Dawn x24 scale), see MuseRules.AwakeningStrength.
                m.LastAwakeningStrength = MuseRules.AwakeningStrength(skill, MuseRules.SpiritScale(p));
                m.LastAwakeningSpeed = MuseRules.AwakeningSpeed(skill);
                // v208 cooldown link (FinaleSpecialStory_explain "링크한 스킬의 쿨타임이 함께 적용됩니다 / 링크한 스킬이 쿨타임인 경우, 진(眞) 각성기를 사용할 수 없습니다"),
                //  2026-12-02 r2 (user): FINALE puts the linked On the Stage on ITS OWN cool time (as if it had been cast); On the Stage cast touches nothing else, FINALE keeps
                //  its own 270 s and is refused while On the Stage cools (AwakeningLinkBlocked + ApplyAwakeningLink in TrySkill, RaidAwakeningLink.cs), so FINALE -> On the Stage -> FINALE works.
                return;
            }

            if (skill == SkillId.MuseEncore)
            {
                m.EncoreAvailable = false;
                ApplyMuseAwakening(p, m.EncoreDurationTicks, true);
                Emit("MuseEncore", p.Position, m.EncoreDurationTicks / 60f, p.Id);
                return;
            }

            if (skill == SkillId.MuseLovelyTempo)
            {
                foreach (var t in MuseRecipients(p, true, 900))
                {
                    var b = t.MuseBuffs;
                    float strength = t.Id == p.Id ? 0 : MuseRules.SourceTempoStrengthLevel1 * MuseRules.SpiritScale(p);

                    if (b.TempoUntil > TickIndex && b.TempoStrength > strength)
                    {
                        continue;
                    }

                    b.TempoUntil = RaidMaintenanceBuffs.UntilTick(TickIndex, 18000);/*v210 indefinite (source 300 s)*/
                    b.TempoSource = p.Id;
                    b.TempoStrength = strength;
                    b.TempoAttack = t.Id == p.Id ? 0 : MuseRules.SourceTempoAttackLevel1 * MuseRules.SpiritScale(p);
                    b.TempoSelfDamage = t.Id == p.Id ? .13f : 0;
                    Emit("MuseTempo", t.Position, strength, t.Id);
                }
            }

            if (skill == SkillId.MuseNightDream)
            {
                foreach (var t in MuseRecipients(p, true))
                {
                    MuseHeal(t, t.MaxHp * .15f, p.Id); // Dawn healing amount.
                }

                if (MuseHasAlly(p))
                {
                    MuseStageTrim(p);
                }
            } // heal applied to an ally
            if (skill == SkillId.MuseMainStar)
            {
                foreach (var t in MuseRecipients(p, true))
                {
                    var b = t.MuseBuffs;

                    if (b.MainStarMaxHpBonus <= 0)
                    {
                        b.MainStarMaxHpBonus = t.MaxHp * .10f;
                        t.MaxHp += b.MainStarMaxHpBonus;
                        t.Hp += b.MainStarMaxHpBonus;
                    }

                    b.MainStarUntil = RaidMaintenanceBuffs.UntilTick(TickIndex, 18000); // v210 indefinite (source 300 s)
                }
            }

            if (skill == SkillId.MuseFanService)
            {
                // Reuse the existing shared raid revive budget. No additional client-created lives.
                foreach (var t in Players.OrderBy(t => t.Id))
                {
                    if (ReviveCharges <= 0)
                    {
                        break;
                    }

                    if (t.Id == p.Id || t.RoomId != p.RoomId || t.Hp > 0 || t.Departed || t.Disconnected)
                    {
                        continue;
                    }

                    ReviveCharges--;
                    t.Hp = t.MaxHp * .5f;
                    t.Invulnerable = 3;
                    t.StunTime = t.AttackTime = t.DashTime = t.LungeTime = 0;
                    t.JumpHeight = t.JumpVelocity = 0;
                    CancelPlayerAction(t);
                    WipeDeadlineTick = 0;
                    Emit("Revive", t.Position, t.Hp, t.Id);
                }
            }
        }

        // Only where the live raid's automatic buffs are on (RaidContentState sets AutoBuffs): bare fixtures keep their exact damage.
        public bool SoloMuseCompensation(PlayerState p) => AutoBuffs
            && Players.Count == 1
            && p.Job == CharacterJob.Berserker
            && p.Hp > 0
            && !p.Departed;
        // 프로젝트 해석 (user-approved 2026-11-22, NOT original data): "1인으로 뮤즈가 입장하면 딜러만큼 쌔게해줘. 뮤즈로도 솔플되게".
        //  A Muse who entered ALONE (entry roster Players.Count == 1, the same test as RaidSingle) hits as hard as a solo dealer: her own skill
        //  hits (basic + skills, the zone multiplier in RaidSimulation.cs) are scaled by SoloMuseDamageRate. Measured value
        //  (Research/SOLO-MUSE-DAMAGE-20261122.md, BalanceTests solo-muse / FULL_RUN_SOLO_MUSE). Not applied: 2-4 player parties, the
        //  Berserker, the buffs the Muse gives others (MuseRules.DamageMultiplier is unchanged), set / element proc hits. Gated on AutoBuffs
        //  like SoloMuseCompensation (live raids set it; bare fixtures keep their exact damage). Stateless (roster + job + AutoBuffs are in the
        //  checkpoint), so the client replay computes the same zone damage and predicted HP does not roll back.
        // Keep the previously calibrated solo total after applying the real profession passives.
        public const float SoloMuseDamageRate = 25f / MuseRules.ProfessionDamage;

        public bool SoloMuseDamage(PlayerState p) => AutoBuffs && Players.Count == 1 && p != null && p.Job == CharacterJob.Muse;

        public float SoloMuseDamageMul(PlayerState p) => SoloMuseDamage(p) ? SoloMuseDamageRate : 1f;

        void UpdateMuseBuffs()
        {
            foreach (var p in Players)
            {
                var m = p.Muse;
                var b = p.MuseBuffs;

                if (b.MainStarMaxHpBonus > 0 && b.MainStarUntil <= TickIndex)
                {
                    p.MaxHp -= b.MainStarMaxHpBonus;
                    p.Hp = Math.Min(p.Hp, p.MaxHp);
                    b.MainStarMaxHpBonus = 0;
                }

                if (p.Hp <= 0 || p.Departed)
                {
                    if (m.Mode != MusePerformanceMode.None)
                    {
                        CancelMuseMusic(p);
                    }

                    if (b.MainStarMaxHpBonus > 0)
                    {
                        p.MaxHp -= b.MainStarMaxHpBonus;
                        p.Hp = Math.Min(p.Hp, p.MaxHp);
                    }

                    p.MuseBuffs = new MusePartyBuffState();
                    m.EncoreAvailable = false;
                    continue;
                }

                if (p.Disconnected && m.Mode != MusePerformanceMode.None)
                {
                    CancelMuseMusic(p);
                }

                // v100 (user 2026-11-10: 1인 플레이는 뮤즈 버프가 적용된 상태로 보정): boss HP is sized per entrant for a party of three
                //  Berserkers and a Muse (RaidBalance), so a lone Berserker always carries Lovely Tempo at the values a reference Muse
                //  (Spirit 2500, SpiritScale 1) gives a party member. Timed Muse effects (awakening, song results) are not granted.
                if (SoloMuseCompensation(p) && b.TempoUntil < TickIndex + 600)
                {
                    b.TempoUntil = RaidMaintenanceBuffs.UntilTick(TickIndex, 18000);
                    b.TempoStrength = MuseRules.SourceTempoStrengthLevel1;
                    b.TempoAttack = MuseRules.SourceTempoAttackLevel1;
                    b.TempoSelfDamage = 0;
                }

                if (b.HealUntil >= TickIndex && b.NextHealTick > 0 && TickIndex >= b.NextHealTick)
                {
                    b.NextHealTick += 60;
                    MuseHeal(p, p.MaxHp * b.HealFraction, b.TempoSource);
                }

                if (b.ShieldUntil <= TickIndex)
                {
                    b.ShieldHp = 0;
                }

                if (m.EncoreAvailable && m.EncoreUntilTick <= TickIndex)
                {
                    m.EncoreAvailable = false;
                }

                if (m.AwakeningBuffTick > 0 && !m.AwakeningBuffApplied && TickIndex >= m.AwakeningBuffTick)
                {
                    m.AwakeningBuffApplied = true;
                    ApplyMuseAwakening(
                        p,
                        m.EncoreSourceSkill == (int)SkillId.MuseFinale ? MuseRules.FinaleTicks : MuseRules.StageTicks,
                        false);
                }

                if (m.AwakeningEndTick > 0 && TickIndex >= m.AwakeningEndTick)
                {
                    m.AwakeningEndTick = 0;

                    if (m.Correct >= 3)
                    {
                        m.EncoreDurationTicks = (5 + Math.Min(3, m.Correct - 3)) * 60;
                        m.EncoreUntilTick = TickIndex + 3600;
                        m.EncoreAvailable = true;
                        Emit("MuseEncoreReady", p.Position, m.EncoreDurationTicks / 60f, p.Id);
                    }
                }

                if (m.Mode != MusePerformanceMode.None)
                {
                    var before = m.Mode;
                    CompleteMuseMusic(p, MuseMusicRules.Timeout(m, TickIndex));

                    if (m.Mode == MusePerformanceMode.None && before != MusePerformanceMode.None)
                    {
                        MuseNoteInputQueue.Clear(p);
                    }
                }

                // Legacy display fields are derived compatibility values, never a second damage multiplier.
                p.MusePowerUntilTick = Math.Max(b.TempoUntil, b.AwakeningUntil);
                p.MuseSpeedUntilTick = Math.Max(b.SpeedUntil, b.AwakeningUntil);
                p.MusePowerSource = b.AwakeningUntil > TickIndex ? b.AwakeningSource : b.TempoSource;
            }
        }
    }
}
