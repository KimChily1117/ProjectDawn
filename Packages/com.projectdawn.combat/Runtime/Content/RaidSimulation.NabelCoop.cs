#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    [Serializable]
    public sealed class NabelCoopState
    {
        public int GuardMask, QtePhase = -1, QteActor = -1, QteStart, QteProgress, LastTap = -100, LastTimingCycle = -1, TowerResolveTick;
        public long Shield; // 2026-12-11 integer enemy HP (snapshot v115, RaidHp)

        public NabelCoopState Clone() => (NabelCoopState)MemberwiseClone();
    }

    public partial class RaidSimulation
    {
        // Procedures from the normal four-player guide. Windows, HP and decay are Dawn tuning,
        // not coefficients recovered from the original server. All state is replayed by C#.
        public NabelCoopState NabelCoop = new NabelCoopState();

        public bool NabelCoopRooms => IsNabel
            && (NabelMechanicKind == 0 || NabelMechanicKind == 4 || ProtoTcDoorsActive); // v205: + Tower_Calling's towerattack_managers (their GATE ENABLE doors)
                                                                                         // 2026-11-21 (Research/NABEL-QTE-INPUT-20261121.md): any QTE that owns this player's X / Space -- the old coop QTE (kind 6) or the
                                                                                         //  phase-2 scheduled-doom grab (fire_clear_1, NabelClearGrabbed). The client used only NabelQteActor, so the grab never latched its keys.
        public bool NabelAnyQteActor(int id) => id >= 0 && (NabelQteActor(id) || NabelClearGrabbed == id);

        public bool NabelQteActor(int slot) => IsNabel && NabelMechanicKind == 6 && NabelCoop.QteActor == slot && NabelCoop.QtePhase >= 1;

        // v179 (user 2026-11-13: "QTE 규칙부터"): this older clash QTE now follows the source's [CUSTOM PARRYING APPENDAGE]
        //  (nabel_2phase/passiveobject/customparryingobject/action/activate.act; the same values RaidSimulation.NabelClearQte.cs uses):
        //   timing bar  PLAY TIME 2000 ms = four 500 ms passes, green zone 30 % wide starting at rr(30,60) %, CHANCE 4 presses,
        //               ONE X press inside the zone opens the input gauge at once;
        //   input gauge INPUT PLAY TIME 2500 ms, MAX 1000, +150 a press, -20 every 33 ms;
        //   two rounds (the appendage is created twice). One success keeps the mechanic alive (groggy once the shield is gone),
        //   two successes also give the selected player the +20 % buff (guide: "2회 성공 시 딜 +20%").
        //  Until v178: 750 ms passes, a fixed 35..65 % zone, three hits needed, a 30-step gauge without decay, one round.
        //  Not from data: the second round starts right after the first (the source starts it on the object's FRAME 2).
        //  State reuses NabelCoopState's ints, so the snapshot format is unchanged: timing phase -- QteProgress = X presses used,
        //  LastTimingCycle = zone start %; input phase -- QteProgress = gauge; LastTap = round (0 / 1) + 10 x successes.
        public float NabelTimingCursor
        {
            get
            {
                int t = Math.Max(0, ClearMs(NabelCoop.QteStart));
                int pass = t / NabelClearPassMs;
                float f = (t % NabelClearPassMs) / (float)NabelClearPassMs;
                return pass % 2 == 0 ? f : 1f - f;
            }
        }
        public int NabelQteWindow => NabelCoop.LastTimingCycle;
        public int NabelQteRound => NabelCoop.LastTap < 0 ? 0 : NabelCoop.LastTap % 10;
        public int NabelQteSuccesses => NabelCoop.LastTap < 0 ? 0 : NabelCoop.LastTap / 10;

        void StartNabelQteRound(int round, int successes)
        {
            var q = NabelCoop;
            q.QtePhase = 1;
            q.QteStart = TickIndex;
            q.QteProgress = 0;
            q.LastTimingCycle = 30 + (int)(NextRandom() % 31u);
            q.LastTap = round + 10 * successes;
        }

        void EndNabelQteRound(bool success)
        {
            var q = NabelCoop;
            int round = NabelQteRound, won = NabelQteSuccesses + (success ? 1 : 0);

            if (round == 0)
            {
                StartNabelQteRound(1, won);
                return;
            }

            q.LastTap = 1 + 10 * won;
            q.QteProgress = 0;

            if (won <= 0)
            {
                NabelMechanicEndTick = TickIndex;
                return;
            }

            q.QtePhase = 3;

            if (won >= 2)
            {
                var p = Players[q.QteActor];
                p.NabelClashDamageUntilTick = TickIndex + 1800;
                Emit("NabelClashBuff", p.Position, 30, p.Id);
            }
        }

        // Normal-raid firsthand guide (Sanso, 2025-05-01): the selected player gets
        // +20% for 30 seconds after completing the clash inputs. Not a party groggy bonus.
        // v205: x Tower_Calling's proc T20 appendage (EQUIPMENT PHYSICAL / MAGICAL ATTACK RATE 30 -> +30 %, ProtoTcAttackRate) -- the one multiplier
        //  both attack paths (RaidSimulation.cs StartSkill, HopSmash) already apply
        public float NabelClashDamageMultiplier(PlayerState p) => (IsNabel && TickIndex < p.NabelClashDamageUntilTick
            ? 1.2f
            : 1f) * AttackRateBuff(p) * BakalMainDamage(p); // 2026-12-01 Bakal main-pattern FINAL DAMAGE / fever (BakalMainCore.cs) // 2026-11-20: T20 / relief drone / 수호자의 염원, the largest (RaidSimulation.RaidBuffs.cs)
                                                            // v123 guard policy (user 2026-11-11: "일반공격도 패링하면 1개 소모하고 막을수있게. 보라,흰색 패링은 성공하면 반환"):
                                                            //  * pressing guard spends one charge (NabelGuard.Begin);
                                                            //  * during its window every ordinary enemy attack is blocked -- the charge stays spent;
                                                            //  * a violet / white attack (GuardCue > 0) blocked in the window gives the charge back (NabelGuard.TryBlock).
                                                            //  Not blockable (first my choice, confirmed by the user 2026-11-12: "지금처럼 유지", also with the v136 1.15 s guard): the punishing
                                                            //  blows of a failed pattern -- tags containing Kick, Final,
                                                            //  Fail or ClearEnd -- so a guard cannot skip a mechanic.
        public static bool NabelAttackGuardable(AttackZone z)
        {
            if (z.FromPlayer)
            {
                return false;
            }

            if (z.GuardCue > 0)
            {
                return true;
            }

            if (z.Damage <= 0 || z.Tag == null)
            {
                return false;
            }

            return z.Tag.IndexOf("Kick", StringComparison.Ordinal) < 0
                && z.Tag.IndexOf("Final", StringComparison.Ordinal) < 0
                && z.Tag.IndexOf("Fail", StringComparison.Ordinal) < 0
                && z.Tag.IndexOf("ClearEnd", StringComparison.Ordinal) < 0;
        }
        static readonly int[] NabelPersonalRooms = { 1, 3, 5, 7 };
        static readonly int[] NabelOuterRing = { 0, 1, 2, 5, 8, 7, 6, 3 };

        void NabelMoveRoom(PlayerState p, int room)
        {
            p.RoomId = room;
            p.RoomChangedTick = TickIndex;
            p.Position = Vector2.zero;
            p.AttackTime = p.LungeTime = p.DashTime = 0;
            CancelPlayerAction(p);
            p.JumpHeight = p.JumpVelocity = 0;
            Emit("RoomEnter", p.Position, room, p.Id);
        }

        void ResetNabelCoop()
        {
            if (IsNabel)
            {
                foreach (var p in Players)
                {
                    if (p.RoomId != BossRoom)
                    {
                        NabelMoveRoom(p, BossRoom);
                    }
                }
            }

            NabelCoop = new NabelCoopState();
        }

        void SetupNabelCoop()
        {
            if (NabelMechanicKind == 0)
            {
                for (int i = 0; i < NabelObjectives.Count; i++)
                {
                    var o = NabelObjectives[i];
                    o.RoomId = NabelPersonalRooms[i];
                    o.Required = 4;
                    o.Anchor = o.Position = new Vector2(2, 0);
                    NabelMoveRoom(Players[o.OwnerId], o.RoomId);
                }
            }
            else if (NabelMechanicKind == 1)
            {
                SetupAnimaFind(); // find_cube: two players per dark map, hidden safe cubes (v60)
            }
            else if (NabelMechanicKind == 4)
            {
                int[] rooms = { 0, 2, 8, 6 };

                for (int i = 0; i < NabelObjectives.Count; i++)
                {
                    var o = NabelObjectives[i];
                    o.RoomId = rooms[i];
                    o.Anchor = o.Position = Vector2.zero;
                }

                // Buffer in centre is a party convenience, not an asserted original role restriction.
                var alive = Players.Where(p => p.Hp > 0 && !p.Departed).ToArray();
                var center = alive.FirstOrDefault(p => p.Job == CharacterJob.Muse) ?? alive.Last();
                NabelMechanicTargetId = center.Id;
                int j = 0;

                foreach (var p in alive)
                {
                    if (p != center)
                    {
                        NabelMoveRoom(p, NabelPersonalRooms[(j++ + (int)(SelectionRoll % 4)) % 4]);
                    }
                }

                if (alive.Length == 1)
                {
                    NabelMoveRoom(center, 1); // Explicit solo test fallback, not original four-player policy.
                }
            }
        }

        public bool CanNabelTravel(int slot, int destination)
        {
            if (!NabelCoopRooms || destination < 0 || destination >= 9)
            {
                return false;
            }

            var p = Players[slot];

            if (NabelMechanicKind != 0 && NabelMechanicKind != 4 && ProtoTcDoorsActive)
            {
                return ProtoTcDoorOpen(p.RoomId, destination); // v205 the departure room's GATE ENABLE door
            }

            if (NabelMechanicKind == 0)
            {
                if (NabelObjectives.Any(o => o.OwnerId == slot && o.Active))
                {
                    return false;
                }

                return destination == BossRoom || NabelObjectives.Any(o => o.RoomId == destination && o.Active);
            }

            return Players.Count == 1 || p.Id != NabelMechanicTargetId && destination != BossRoom;
        }

        void NabelCoopProgress(NabelObjective o)
        {
            if (NabelMechanicKind == 0 && !o.Active)
            {
                var owner = Players[o.OwnerId];

                if (owner.RoomId == o.RoomId)
                {
                    NabelMoveRoom(owner, BossRoom);
                }
            }
        }
        // Protect the short telegraphed setup too: three damage dealers must not
        // cancel every cooperation pattern before its active state has been entered.
        int NabelPreparingPattern => ProgramPattern >= 0 ? ProgramPattern : PendingPattern;

        public bool NabelCoopPreparing => IsNabel && NabelPreparingPattern >= 0 &&
         ((NabelBossPhase == 1 && NabelStage == 0) || (NabelBossPhase == 1 && NabelStage == 1 && NabelPreparingPattern == 3) || (NabelStage == 2 && NabelPreparingPattern == 4) ||
          (NabelBossPhase == 2 && NabelStage < 2 && (NabelPreparingPattern == 0 || NabelPreparingPattern == 1)));

        void BeginNabelDoom()
        {
            ClearNabelMechanic();
            NabelMechanicKind = 6;
            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + 1800;
            NabelCoop.QtePhase = 0;
            NabelCoop.QteStart = TickIndex;
            NabelMechanicNextPulse = TickIndex + 180;
            _patternRemaining = 32;
            Boss.PatternName = "예정된 멸망 · 중앙의 보라색 공격을 가드";
            float end = 0;
            var z = Circle(Vector2.zero, 2.6f, 2.4f, .10f, .35f, 25, "NabelDoomEntry");
            z.GuardCue = 2;
            AddEnemy(z, 0, ref end);
        }

        void NabelGuardOutcome(PlayerState player, AttackZone zone, bool success)
        {
            AnimaSplitGuard(player, zone, success);

            if (success && zone.Tag != null && zone.Tag.EndsWith("DomeWhite", StringComparison.Ordinal))
            {
                NabelN3[1]++; // domeattackfalling: parrying_us_count
            }

            if (!success && zone.Tag != null && zone.Tag.EndsWith("DomeWhite", StringComparison.Ordinal))
            {
                BeginNabelBanish(player, zone); // v94 FallingObject_2
            }

            if (success
                && zone.Tag != null
                && zone.Tag.StartsWith("NabelEl", StringComparison.Ordinal)
                && zone.Tag.EndsWith("Sphere", StringComparison.Ordinal))
            {
                NabelSphereParried(zone); // v95 clearsphere stopexp.act
            }

            if (success && zone.GuardCue > 0 && zone.Tag != null && zone.Tag.StartsWith("NabelElBan", StringComparison.Ordinal))
            {
                NabelBanParry(player, zone); // v94 TARGET CASTING TIME 10000
            }

            if (success && NabelClearParrier < 0 && zone.Tag != null && zone.Tag.EndsWith("ClearParry", StringComparison.Ordinal))
            {
                NabelClearParrier = player.Id; // PARRYING_CHECK_TRIGGER: first parry
            }

            if (NabelMechanicKind != 6)
            {
                return;
            }

            if (zone.Tag == "NabelDoomEntry" && success)
            {
                NabelCoop.GuardMask |= 1 << player.Id;
            }

            if (zone.Tag == "NabelDoomSupport" && !success)
            {
                NabelCoop.Shield += RaidHp.Round((double)Boss.MaxHp * .015d); // 2026-12-11 integer shield
                Emit("NabelShield", Boss.Position, NabelCoop.Shield, -1);
            }
        }

        bool ConsumeNabelQte(PlayerState p, PlayerCommand input)
        {
            if (NabelBanHeld(p.Id))
            {
                p.AttackTime = p.DashTime = p.LungeTime = 0;
                p.JumpHeight = p.JumpVelocity = 0;
                CancelPlayerAction(p);
                return true;
            } // v94 BEGIN GRAB
            if (ConsumeNabelClearQte(p, input))
            {
                return true;
            }

            if (!NabelQteActor(p.Id))
            {
                return false;
            }

            p.AttackTime = p.DashTime = p.LungeTime = 0;
            CancelPlayerAction(p);

            if (input == null || p.Hp <= 0 || p.Departed || p.Disconnected)
            {
                return true;
            }

            if (NabelCoop.QtePhase == 1 && input.TimingTap)
            {
                float c = NabelTimingCursor * 100f;

                if (c >= NabelCoop.LastTimingCycle && c <= NabelCoop.LastTimingCycle + NabelClearWindowWidth)
                {
                    NabelCoop.QtePhase = 2;
                    NabelCoop.QteStart = TickIndex;
                    NabelCoop.QteProgress = 0;
                }
                else
                {
                    NabelCoop.QteProgress++;

                    if (NabelCoop.QteProgress >= NabelClearChances)
                    {
                        EndNabelQteRound(false);
                    }
                }
            }
            else if (NabelCoop.QtePhase == 2 && input.SpecialTap)
            {
                NabelCoop.QteProgress = Math.Min(NabelClearGaugeMax, NabelCoop.QteProgress + NabelClearGaugeUp);

                if (NabelCoop.QteProgress >= NabelClearGaugeMax)
                {
                    EndNabelQteRound(true);
                }
            }

            return true;
        }

        void UpdateNabelDoom()
        {
            var q = NabelCoop;

            if (q.QtePhase == 0 && TickIndex >= q.QteStart + 175)
            {
                var candidates = Players.Where(p => p.Hp > 0 && !p.Departed && !p.Disconnected && (q.GuardMask & (1 << p.Id)) != 0)
                    .ToArray();

                if (candidates.Length == 0)
                {
                    NabelMechanicEndTick = TickIndex;
                    return;
                }

                q.QteActor = candidates[(int)(SelectionRoll % (uint)candidates.Length)].Id;
                StartNabelQteRound(0, 0);
                Players[q.QteActor].Position = Vector2.zero;
                Boss.PatternName = "예정된 멸망 · 대상자는 X 타이밍, 이후 Space 연타";
            }

            if (q.QtePhase == 1 && ClearMs(q.QteStart) >= NabelClearTimingMs)
            {
                EndNabelQteRound(false);
            }
            else if (q.QtePhase == 2)
            {
                if ((TickIndex - q.QteStart) % 2 == 0 && TickIndex > q.QteStart)
                {
                    q.QteProgress = Math.Max(0, q.QteProgress - NabelClearGaugeDown); // 20 per 33 ms
                }

                if (ClearMs(q.QteStart) >= NabelClearInputMs)
                {
                    EndNabelQteRound(false);
                }
            }

            if (NabelMechanicKind != 6)
            {
                return;
            }

            if (q.QtePhase >= 1 && (Players[q.QteActor].Hp <= 0 || Players[q.QteActor].Departed))
            {
                NabelMechanicEndTick = TickIndex;
                return;
            }

            if (q.QtePhase == 3 && q.Shield <= 0)
            {
                CompleteNabelMechanic();
                return;
            }

            if (q.QtePhase < 1 || TickIndex < NabelMechanicNextPulse)
            {
                return;
            }

            NabelMechanicNextPulse = TickIndex + 120;
            float end = 0;

            foreach (var p in Players.Where(p => p.Id != q.QteActor && p.Hp > 0 && !p.Departed))
            {
                var z = Circle(p.Position, 1.4f, 1.15f, .10f, .25f, 20, "NabelDoomSupport");
                z.GuardCue = 2;
                z.TargetId = p.Id;
                AddEnemy(z, 0, ref end);
            }
        }

        bool DamageNabelShield(AttackZone z)
        {
            if (NabelElementCycleActive && NabelMechanicKind != 6)
            { // v95 MONSTER SHIELD APPENDAGE of the clear spheres: the shield takes the hit first
                if (NabelCoop.Shield <= 0)
                {
                    return false;
                }

                var who = Players.Find(p => p.Id == z.OwnerId);
                long dealt = RaidHp.Hit(PartyAdjustedDamage(z.Damage, who, z)); // 2026-12-11 one rounded hit
                NabelCoop.Shield = Math.Max(0L, NabelCoop.Shield - dealt);
                RecoverMuseResource(who, z);
                Emit("NabelShieldHit", Boss.Position, dealt, -1);

                if (NabelCoop.Shield <= 0)
                {
                    Emit("NabelShieldBreak", Boss.Position, 0, -1);
                }

                return true;
            }

            if (NabelMechanicKind != 6)
            {
                return false;
            }

            if (NabelCoop.Shield > 0)
            {
                var owner = Players.Find(p => p.Id == z.OwnerId);
                long damage = RaidHp.Hit(PartyAdjustedDamage(z.Damage, owner, z)); // 2026-12-11 one rounded hit
                NabelCoop.Shield = Math.Max(0L, NabelCoop.Shield - damage);
                RecoverMuseResource(owner, z);
                Emit("NabelShieldHit", Boss.Position, damage, -1);
            }

            return true;
        }
    }
}
