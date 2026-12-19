#nullable disable
namespace DnfRaidDemo
{
    public struct NenShockMark
    {
        public int Until, Skill, SourceAction;
        public float SourcePercent;
    }

    public struct NenTargetShock
    {
        public NenShockMark Owner0, Owner1, Owner2, Owner3;

        public NenShockMark ForOwner(int id)
        {
            switch (id)
            {
                case 0:
                    return Owner0;
                case 1:
                    return Owner1;
                case 2:
                    return Owner2;
                default:
                    return Owner3;
            }
        }

        internal void Remember(int id, NenShockMark mark)
        {
            if (id < 0 || id > 3 || ForOwner(id).Until > mark.Until)
            {
                return;
            }

            switch (id)
            {
                case 0:
                    Owner0 = mark;
                    break;
                case 1:
                    Owner1 = mark;
                    break;
                case 2:
                    Owner2 = mark;
                    break;
                case 3:
                    Owner3 = mark;
                    break;
            }
        }
    }

    public struct NenShockDose
    {
        public int Owner, Skill, Action, Hit, Next, Until, Pending, Used, Phase, Room;
        public float Tenth;
        public bool PeriodicBurn;
    }

    public partial class BossState
    {
        public NenTargetShock RestoredNenShock;
        public NenShockDose[] RestoredLateNenDoses = System.Array.Empty<NenShockDose>();
    }

    public sealed partial class NabelObjective
    {
        public NenTargetShock RestoredNenShock;
        public NenShockDose[] RestoredLateNenDoses = System.Array.Empty<NenShockDose>();
        public int RestoredNenStunUntil;
    }

    public partial class RaidSimulation
    {
        void ApplyNenContactStatus(AttackZone z, NabelObjective mob, float dealt)
        {
            if (!z.FromPlayer || z.Skill < 0 || z.Damage <= 0f || dealt <= 0f)
            {
                return;
            }

            ref var doses = ref (mob == null ? ref Boss.RestoredLateNenDoses : ref mob.RestoredLateNenDoses);
            // A real hit can consume existing shock doses but cannot recursively count its own settlement.
            NenShockContact(ref doses, z.OwnerId);
            bool tiger = z.Skill == (int)SkillId.Basic && z.PlainBasicStep >= 24 && z.PlainBasicStep <= 26;

            if (z.Skill < SkillBook.LegacySkillCount && !tiger)
            {
                return;
            }

            TrackNenStompContact(z);
            var d = SkillBook.Get((SkillId)z.Skill);

            if (!tiger && d.OwnerJob != CharacterJob.FemaleNenMaster)
            {
                return;
            }

            // Dungeon ACT: chance in percent, duration in milliseconds. The attack-name
            // coefficient is recorded on the target. No periodic rule is specified by this ACT.
            int ms, chanceTenths;
            float percent;

            switch (tiger ? -79 : d.SourceListIndex)
            {
                case -79:
                    chanceTenths = 1000;
                    ms = 7000;
                    percent = .166740005f;
                    break;
                case 9:
                    if (z.HitIndex != 3 || z.RestoredNenGrabVictim == 0)
                    {
                        return;
                    }

                    chanceTenths = 1700;
                    ms = 10000;
                    percent = 39.37990395f;
                    break;
                case 12:
                    chanceTenths = 222 + (int)System.Math.Round(650f * z.RestoredChargeFraction);
                    ms = 3000;
                    percent = 13.7632003f * (1f + 1.31f * z.RestoredChargeFraction);
                    break;
                case 16:
                    chanceTenths = 1138;
                    ms = 7000;
                    percent = 18.3860009f;
                    break;
                case 26:
                    chanceTenths = 1000;
                    ms = 2900;
                    percent = 266.1416183f;
                    break;
                case 129:
                    if (z.HitIndex < 3)
                    {
                        return;
                    }

                    chanceTenths = 904;
                    ms = 3000;
                    percent = 14.0058007f;
                    break;
                case 100:
                    var caster = Players.Find(x => x.Id == z.OwnerId);
                    if (caster != null && RaidVpEffects.Choice(caster, d.Id) == 1)
                    {
                        caster.NenRoarProtectionUntil = TickIndex + RaidSetEffects.Ticks(3000);
                    }

                    return;
                case 25:
                    var striker = Players.Find(x => x.Id == z.OwnerId);
                    if (mob != null && !NabelMobElite(mob.Variant) && striker != null && RaidVpEffects.Choice(striker, d.Id) == 2)
                    {
                        mob.RestoredNenStunUntil = System.Math.Max(mob.RestoredNenStunUntil, TickIndex + RaidSetEffects.Ticks(5000));
                    }

                    return;
                case 15:
                    if (mob == null || NabelMobElite(mob.Variant))
                    {
                        return;
                    }

                    var roarOwner = Players.Find(x => x.Id == z.OwnerId);
                    if (roarOwner != null && RaidVpEffects.Choice(roarOwner, d.Id) == 1)
                    {
                        mob.RestoredLateDarkHoldUntil = System.Math.Max(
                            mob.RestoredLateDarkHoldUntil,
                            TickIndex + RaidSetEffects.Ticks(3000));
                        return;
                    }
                    mob.RestoredNenStunUntil = System.Math.Max(mob.RestoredNenStunUntil, TickIndex + RaidSetEffects.Ticks(7138));
                    if (mob.State == 1)
                    {
                        mob.State = 0;
                        mob.StateStartTick = TickIndex;
                    }
                    return;
                default:
                    return;
            }

            if (chanceTenths < 1000 && NextRandom() % 1000u >= chanceTenths)
            {
                return;
            }

            var mark = new NenShockMark
            {
                Skill = z.Skill,
                SourceAction = z.SourceAction,
                Until = TickIndex + RaidSetEffects.Ticks(ms),
                SourcePercent = percent
            };
            var hit = SkillBook.HitFor(z.Skill, z.HitIndex, z.PlainBasicStep, CharacterJob.FemaleNenMaster);

            if (hit != null && hit.Damage > 0f)
            {
                float direct = hit.Damage * (d.SourceListIndex == 12 ? 1f + 1.31f * z.RestoredChargeFraction : 1f);
                var dose = new NenShockDose
                {
                    Owner = z.OwnerId,
                    Skill = z.Skill,
                    Action = z.SourceAction,
                    Hit = z.HitIndex,
                    Next = TickIndex + RaidSetEffects.Ticks(500),
                    Until = mark.Until,
                    Tenth = dealt * percent / direct * .1f,
                    Phase = mob == null ? Boss.Phase : 0,
                    Room = z.RoomId
                };
                var next = new NenShockDose[doses.Length + 1];
                System.Array.Copy(doses, next, doses.Length);
                next[doses.Length] = dose;
                doses = next;
            }

            if (mob != null)
            {
                mob.RestoredNenShock.Remember(z.OwnerId, mark);
            }
            else
            {
                Boss.RestoredNenShock.Remember(z.OwnerId, mark);
            }
        }

        void NenShockContact(ref NenShockDose[] doses, int attacker)
        {
            if (doses.Length == 0)
            {
                return;
            }

            bool changed = false;

            for (int i = 0; i < doses.Length; i++)
            {
                var d = doses[i];

                if (d.PeriodicBurn || d.Owner != attacker || TickIndex > d.Until || d.Used + d.Pending >= 10)
                {
                    continue;
                }

                if (!changed)
                {
                    doses = (NenShockDose[])doses.Clone();
                    changed = true;
                }

                d.Pending++;
                doses[i] = d;
            }
        }

        void SettleNenShock()
        {
            SettleNenShockTarget(ref Boss.RestoredLateNenDoses, null);

            foreach (var mob in NabelObjectives)
            {
                if (mob.RestoredLateNenDoses.Length != 0)
                {
                    SettleNenShockTarget(ref mob.RestoredLateNenDoses, mob);
                }
            }
        }

        void SettleNenShockTarget(ref NenShockDose[] doses, NabelObjective mob)
        {
            if (doses.Length == 0)
            {
                return;
            }

            bool boss = mob == null;

            if (boss ? Boss.Hp <= 0 || Boss.TransitionTime > 0f : !mob.Active || mob.Hp <= 0)
            {
                doses = System.Array.Empty<NenShockDose>();
                return;
            }

            System.Collections.Generic.List<NenShockDose> keep = null;

            for (int i = 0; i < doses.Length; i++)
            {
                var d = doses[i];
                bool invalid = boss ? (d.Room != BossRoomId || d.Phase != Boss.Phase) : d.Room != mob.RoomId;
                bool expired = TickIndex >= d.Until;

                if (!invalid && !expired && TickIndex < d.Next)
                {
                    if (keep != null)
                    {
                        keep.Add(d);
                    }

                    continue;
                }

                if (keep == null)
                {
                    keep = new System.Collections.Generic.List<NenShockDose>(doses.Length);

                    for (int j = 0; j < i; j++)
                    {
                        keep.Add(doses[j]);
                    }
                }

                if (invalid)
                {
                    continue;
                }

                if (d.PeriodicBurn && TickIndex >= d.Next && d.Used < 10)
                {
                    d.Pending = 1;
                }

                if (d.Pending > 0)
                {
                    float amount = d.Pending * d.Tenth;

                    if (boss)
                    {
                        if (BossUntargetable || InDragonBossRoom && (DragonAction == DragonActLast || CurrentDragonDead))
                        {
                            continue;
                        }

                        long dealt = System.Math.Min(RaidHp.Hit(amount), System.Math.Max(0L, Boss.Hp - OrdinaryBossHpFloor())); // 2026-12-11 one rounded tick
                        Boss.Hp -= dealt;
                        amount = dealt;

                        if (InDragonBossRoom && amount > 0)
                        {
                            DragonGauge(amount);
                        }
                    }
                    else
                    {
                        amount = System.Math.Min((float)RaidHp.Hit(amount), mob.Hp); // 2026-12-11 one rounded tick (whole-number mob HP)
                        mob.Hp -= amount;
                    }

                    if (amount > 0)
                    {
                        Emit(boss ? "Damage" : "NabelMobHit", boss ? Boss.Position : mob.Position, amount, boss ? -1 : -1000 - mob.Id);
                        var hit = Events[Events.Count - 1];
                        hit.SourceId = d.Owner;
                        hit.Skill = -1;
                        hit.SourceAction = d.Action;
                        hit.HitIndex = -1;
                        hit.RoomId = d.Room;
                        string status = d.PeriodicBurn ? "burn" : "shock";
                        hit.FeedbackKey = $"{status}/{d.Room}/{(boss ? -1 : mob.Id)}/{d.Owner}/{d.Action}/{d.Hit}/{TickIndex}";

                        if (!boss && mob.Hp <= 0 && mob.Active)
                        {
                            mob.Active = false;
                            mob.State = MobDead;
                            mob.StateStartTick = TickIndex;
                            Emit("NabelMobDown", mob.Position, mob.Id, d.Owner);
                        }
                    }

                    d.Used += d.Pending;
                    d.Pending = 0;
                }

                d.Next += RaidSetEffects.Ticks(500);

                if (!expired && d.Used < 10)
                {
                    keep.Add(d);
                }
            }

            if (keep != null)
            {
                doses = keep.ToArray();
            }
        }
    }
}
