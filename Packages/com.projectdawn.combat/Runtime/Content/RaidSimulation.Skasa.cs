#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 냉룡 스카사 (Skasa, 109014476) -- minimal original version (user decisions 11..13, 16, 18; Research/BAKAL-SKASA-IMPL-20261120.md).
    //  * skasa.mob: [HP MAX] * 42893 (Bakal * 149454 -> HP = 0.287 x Bakal's, decision 16 was the original ratio; since 2026-11-21 x RaidBalance.DragonPlaytimeFactor -- user playtime),
    //    [fix direction] left, [think term] 500, [cooltime] attack 0 / 1 = 10000 / 10000 ms, [init cooltime] 3000 / 3000 ms,
    //    [hitstun resistance] 100 (no flinch: Damage1 / Damage2 never play), [neutralize info] [hp percent gauge] 150.0
    //    [gauge recovery time] 20000 [destroy gauge increase rate] 1.75 [allow damage state info] 0 15000, [fixed height] 300.
    //  * ai/default.ai pattern Action: random 50 -> (random 30 -> target in attack area 500 100 150 150 + attack 0 ready -> NormalAttack;
    //    else target in area 100 500 250 250 + attack 1 ready -> TailAttack); the other half picks attacks 2..8 / 12 that this minimal
    //    version does not build (-> nothing, as the tree returns -1 for a skill in cooltime). DestinationSelect 11 / MoveMethod 0: the engine's
    //    meaning is 미확인 -> Skasa stands between attacks, the rule already used for Anima / Eldir / Nabel (BOSS-MOTION-AUDIT §3).
    //  * stay.act / move.act: Turn when Turn_CoolTime == 0 and no player is within sight; turn.act sets Turn_CoolTime at frame 3, proc.act
    //    clears it 2000 ms later; turn.ani 100 + 100 + 120 + 120 ms (frame 3 at 320 ms), SET FIX DIRECTION flips on remove.
    //  * attack_00_normalattack.act + Attack00_Body.ani (27 frames, 5510 ms): [ATTACK BOX] frames 4 / 12 (Default.atk Attack_00 bonus 100),
    //    [ATTACKRECT] RESET at 5 and 13, frame 13 CHANGE ATTACKINFO Attack_00_1 (bonus 200) for the boxes of frames 19..22; frames 19..20
    //    INTERPOLATION MOVE 300 px forward. Phase 1: frames 2 and 8 create five normalattackexp (109086913) each, 0 / 100 / 200 / 300 / 400 ms
    //    apart, at legacyRandom positions (server RNG here). Warnings: frame 0 circle (400, 45) 525, frame 5 circle (500, 10) 525, frame 13
    //    box (-50, 0) 1100 x 200, 1250 ms each (client).
    //  * normalattackexp.act + IceBoom_02.ani: warning 120 / 1250 ms; [ATTACK BOX] frames 1..3 (1300..1460 ms) (-50 -15 -10 100 30 h),
    //    NormalAttackExp.atk bonus 50; destroyed at frame 15 (2010 ms).
    //  * attack_01_tailattack.act + Attack01_Body.ani (2880 ms): warning (-500, 30) 700 / 1450 ms; frame 5 (1630 ms) icecrack.obj (109086887)
    //    at (-500, 30). icecrack.act: frame 0 (0..60 ms) enemies at [DISTANCE] < 350 and z < 50 hit once (IceCrack.atk bonus 150); frame 16
    //    warning 1360 / 1150 ms; frame 17 (3160 ms) icecrackexp.obj (109086888): frames 0..2 (0..180 ms) [DISTANCE] < 680, z < 500, the hit
    //    list reset at frames 1 and 2 (up to three hits, IceCrackExp.atk bonus 100); destroyed at frame 14 (840 ms).
    //  * neutralize.act: Neutralize.ani + 20000 ms appendage DAMAGE REDUCE -30 % (= x 1.3 damage taken); allow-damage 15 s.
    //  * incoming.act (Incoming_Body.ani, frame 30 = 4180 ms -> STAY), last.act (Last.ani 1680 ms).
    // 2026-12-09 restore round 5: phase 2 (HP LIMIT ON 50, Change_Phase_Jump / Change_Phase / Change_Phase_Dive) and the proc main schedule
    //  (1PhaseMain, WeatherChange + snowfall, telephone) are built in RaidSimulation.SkasaPhase2.cs; the 2-phase maze (attack 10) and the
    //  freeze stack stay excluded. Before round 5: only phase 1, HP LIMIT not applied.
    // PROJECT RULES (marked):
    //  the neutralize gauge reads [hp percent gauge] as the Nabel bosses do (100 % = that share of max HP in damage, x 1.75 per break);
    //  damage = DragonEngineBonus(bonus) (round 24: engine (100 + bonus) % x 21/150; was bonus x NabelDamagePerBonus); excluded: freeze stack, weather, 1PhaseMain, 2-phase maze, the
    //  incoming SUPER DAMAGE push. Player input is frozen during the incoming (the original keeps arrow keys only).
    public static class SkasaRules
    {
        // map 100007440: 14 tiles = 3136 px; walkable y 200..456 (IceDragon_*.til [pass type] rows 0..9 blocked at 20 px, [map tile] rows 38..39
        //  blocked at 12 px). One world unit = 56 x 32 map px (Eldir's rule); world y 0 = map y 328.
        public const float MapW = 3136f, CentreX = 1568f, CentreY = 328f, PxX = 56f, PxY = 32f;
        // 2026-12-08: movable area / points from DungeonRooms (Tools/GenerateDungeonRooms.py; original values unchanged, edits in Data/DungeonOverrides).
        public static readonly float MinX = DungeonRooms.Skasa.MinX, MaxX = DungeonRooms.Skasa.MaxX, MinY = DungeonRooms.Skasa.MinY, MaxY = DungeonRooms.Skasa.MaxY;
        // original reference values (the room itself places by DragonRules.Geo[0], which reads DungeonRooms.Skasa's "spawn" / "start")
        public const float SpawnX = 1300f, SpawnY = 300f, StartX = 187f, StartY = 289f; // bakalmonster.cos POSITION 1300 300; 440 [dungeon start area] 187 289
        public const float FarRightX = 2800f; // PROJECT RULE round 19 (user 2026-11-21): Skasa's start x at the room's far right (DragonRules.Geo[0].SpawnX)
        public const double HpRatio = 42893.0 / 149454.0;
        public const int NormalCoolMs = 10000, TailCoolMs = 10000, InitCoolMs = 3000, ThinkMs = 500, TurnMs = 440, TurnFlagMs = 320, TurnCoolMs = 2000;
        public const float AreaAFront = 500,
            AreaABack = 100,
            AreaAUp = 150,
            AreaADown = 150,
            AreaBFront = 100,
            AreaBBack = 500,
            AreaBUp = 250,
            AreaBDown = 250;
        public const int IncomingMs = 4180, NormalMs = 5510, TailMs = 2880, LastMs = 1680, NeutralizeMs = 15000, VulnMs = 20000, GaugeRecoveryMs = 20000;
        public const float GaugePercent = 150f, GaugeIncrease = 1.75f, VulnRate = 1.3f;
        public const float HeightPx = 65f; // player jump height world -> px (EldirMissileRules.HeightPx)
                                           // NormalAttack
        public const int NormalSegA0 = 1390,
            NormalSegA1 = 1490,
            NormalSegB0 = 2970,
            NormalSegB1 = 3090,
            NormalSegC0 = 4490,
            NormalSegC1 = 4970,
            LungeStart = 4490,
            LungeEnd = 4730;
        public const float LungePx = 300f, NormalBonusA = 100f, NormalBonusC = 200f;
        public static readonly int[] BoomSetMs = { 340, 1830 };
        // legacyRandom ranges (x0, x1, y0, y1) for the five explosions of each set (attack_00_normalattack.act behaviours 6..10 / 12..16)
        public static readonly int[] BoomRangeA =
        {
            555,
            705,
            -50,
            0,
            555,
            705,
            100,
            150,
            105,
            255,
            -50,
            0,
            105,
            255,
            100,
            150,
            305,
            505,
            0,
            100
        };
        public static readonly int[] BoomRangeB =
        {
            670,
            820,
            -85,
            -35,
            670,
            820,
            65,
            115,
            220,
            370,
            65,
            115,
            220,
            370,
            -85,
            -35,
            420,
            620,
            -35,
            85
        };
        // body [ATTACK BOX] x y z w d h per frame: f4, f12 (3 boxes each), f19..f22
        public static readonly short[] BoxF4 = { 299, -25, -34, 214, 144, 208, 140, 25, -34, 526, 50, 208, 219, -2, -34, 378, 95, 208 };
        public static readonly short[] BoxF12 = { 407, -58, -34, 202, 146, 188, 252, -13, -34, 495, 56, 188, 326, -34, -34, 352, 98, 188 };
        public static readonly short[] BoxF19 = { 5, -100, -4, 467, 200, 345 },
            BoxF20 = { 5, -100, -4, 591, 200, 345 },
            BoxF21 =
        {
            128,
            -100,
            0,
            622,
            200,
            345
        },
            BoxF22 = { 111, -100, 6, 671, 200, 345 };
        public static readonly int[] NormalCFrameMs = { 4490, 4610, 4730, 4850, 4970 };
        // IceBoom
        public const int BoomHit0 = 1300, BoomHit1 = 1460, BoomLifeMs = 2010, BoomWarnMs = 1250, BoomWarnSize = 120;
        public const float BoomBonus = 50f;
        public static readonly int[] BoomFrameMs = { 1300, 1360, 1410, 1460 };
        public static readonly short[][] BoomBoxes =
        {
            new short[] { -50, -15, -10, 100, 30, 100 },
            new short[] { -50, -15, -10, 100, 30, 121 },
            new short[] { -50, -15, -10, 100, 30, 156 }
        };
        // TailAttack / IceCrack / IceCrackExp
        public const int TailCrackMs = 1630, TailWarnMs = 1450, TailWarnSize = 700;
        public const float TailOffsetX = -500f, TailOffsetY = 30f;
        public const int CrackHitMs = 60, CrackExpAtMs = 3160, CrackLifeMs = 3970, CrackWarnAtMs = 1880, CrackWarnMs = 1150, CrackWarnSize = 1360;
        public const float CrackRange = 350f, CrackZ = 50f, CrackBonus = 150f;
        public const int ExpFrameMs = 60, ExpFrames = 3, ExpLifeMs = 840;
        public const float ExpRange = 680f, ExpZ = 500f, ExpBonus = 100f;
        // hurtbox: stay.ani [DAMAGE BOX] -149 -17 -50 482 55 428 (x forward)
        public const float HurtX = -149f, HurtY = -17f, HurtW = 482f, HurtD = 55f;

        public static Vector2 World(float px, float py) => new Vector2((px - CentreX) / PxX, (CentreY - py) / PxY);

        public static Vector2 Px(Vector2 w) => new Vector2(w.x * PxX + CentreX, CentreY - w.y * PxY);

        public static Vector2 Clamp(Vector2 w)
        {
            var p = Px(w);

            if (DungeonRooms.Skasa.Multi)
            {
                if (DungeonRooms.Skasa.Inside(p.x, p.y))
                {
                    return w;
                }

                DungeonRooms.Skasa.Nearest(p.x, p.y, out float mx, out float my);
                return World(mx, my);
            }

            if (p.x >= MinX && p.x <= MaxX && p.y >= MinY && p.y <= MaxY)
            {
                return w;
            }

            return World(Math.Max(MinX, Math.Min(MaxX, p.x)), Math.Max(MinY, Math.Min(MaxY, p.y)));
        }

        // [DISTANCE] = trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) between foot points in map px (RaidSimulation.Anima2Low.cs notes)
        public static int Distance(Vector2 a, Vector2 b)
        {
            double dx = a.x - b.x, dy = Math.Truncate((a.y - b.y) / .29);
            return (int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy));
        }

        public static int Ms(int ticks) => (int)((long)ticks * 1000 / 60);
    }

    public partial class RaidSimulation
    {
        // round 10: the shared dragon frame (rooms, doors, AI dispatch, neutralize, death) moved to RaidSimulation.Dragons.cs; Dragon* fields
        //  hold the state of the dragon whose room the party is in.
        public const string SkasaHitNormal = "SkasaNormalHit",
            SkasaHitBoom = "SkasaBoomHit",
            SkasaHitCrack = "SkasaCrackHit",
            SkasaHitExp = "SkasaCrackExpHit";
        public int SkasaBoomsMade, SkasaCrackMade, SkasaNormals, SkasaTails;
        public float SkasaLungeFromX;

        public static bool SkasaObjectKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SkasaIceBoom
            || k == NabelObjectiveKind.SkasaIceCrack
            || k == NabelObjectiveKind.SkasaIceCrackExp;

        // stay: the turn check (stay.act) every tick, the AI think every [think term]
        void ThinkSkasa()
        {
            if (TickIndex >= DragonTurnReady && !DragonAnyInSight())
            {
                BeginDragonTurn();
                return;
            }

            if (TickIndex < DragonNextThink)
            {
                return;
            }

            DragonNextThink = TickIndex + SkasaRules.ThinkMs * 60 / 1000;
            DragonThinks++;
            var t = DragonTarget();

            if (t == null)
            {
                return;
            }

            // 2026-11-22 BAKAL-VARIETY round 1 (user approved): the original default.ai pattern Action tree (SkasaAiPick, RaidSimulation.BakalVariety.cs)
            //  with attacks 2 WingAttack and 7 Skasa_Move built. KEPT unchanged (rounds 19 / 20, user request): every think that does not start an
            //  attack tries attack 6 DiveAttack, which starts as soon as its original 30 s cooltime has ended (TryStartSkasaDive) -- the tree's own 6,
            //  a -1 (cooltime / target outside the area) and the unbuilt picks 3 / 4 / 5 / 8 / 12 all take that rule, as before.
            int pick = SkasaAiPick(t);

            if (pick == 0)
            {
                StartDragonAttack(0, SkasaRules.NormalCoolMs);
                SkasaNormals++;
                Emit("SkasaNormalAttack", Boss.Position, DragonFacing, -1);
                return;
            }

            if (pick == 1)
            {
                StartDragonAttack(1, SkasaRules.TailCoolMs);
                SkasaTails++;
                Emit("SkasaTailAttack", Boss.Position, DragonFacing, -1);
                return;
            }

            if (pick == 2)
            {
                StartSkasaWing();
                return;
            }

            if (pick == 7)
            {
                StartSkasaMove();
                return;
            }

            // 2026-12-09 BAKAL DRAGONS RESTORE round 1 (RaidSimulation.SkasaRestore.cs): 3 Breath, 4 Roar, 5 IceBoom, 12 BreathExp now play their
            //  original acts; 8 DiveBreath is still not built and keeps the dive rule below with 6 and -1.
            switch (pick)
            {
                case 3:
                    StartSkasaBreath();
                    return;
                case 4:
                    StartSkasaRoar();
                    return;
                case 5:
                    StartSkasaIceBoom();
                    return;
                case 12:
                    StartSkasaBreathExp();
                    return;
            }

            if (SkasaAction1)
            {
                return; // round 5: pattern Action_1 has no DiveAttack -- the kept dive rule waits for the window's end
            }

            TryStartSkasaDive(); // round 20: else Skasa stands (the original -1) when attack 6 is still cooling
        }

        void StepSkasaNormal(int ms)
        {
            // explosions: two sets of five, 100 ms apart
            while (SkasaBoomsMade < 10)
            {
                int set = SkasaBoomsMade / 5, k = SkasaBoomsMade % 5;

                if (ms < SkasaRules.BoomSetMs[set] + k * 100)
                {
                    break;
                }

                SpawnSkasaBoom(set == 0 ? SkasaRules.BoomRangeA : SkasaRules.BoomRangeB, k);
                SkasaBoomsMade++;
            }

            // lunge 300 px forward over frames 19..20
            if (ms >= SkasaRules.LungeStart)
            {
                float f = Math.Min(1f, (ms - SkasaRules.LungeStart) / (float)(SkasaRules.LungeEnd - SkasaRules.LungeStart));
                Boss.Position = SkasaRules.Clamp(new Vector2(
                    SkasaLungeFromX + DragonFacing * f * SkasaRules.LungePx / SkasaRules.PxX,
                    Boss.Position.y));
            }

            // body boxes; [ATTACKRECT] RESET at frames 5 and 13 -> one hit per player per segment (4 bits each)
            if (ms >= SkasaRules.NormalSegA0 && ms < SkasaRules.NormalSegA1)
            {
                DragonBodyBoxes(SkasaRules.BoxF4, 0, SkasaRules.NormalBonusA, SkasaHitNormal);
            }
            else if (ms >= SkasaRules.NormalSegB0 && ms < SkasaRules.NormalSegB1)
            {
                DragonBodyBoxes(SkasaRules.BoxF12, 1, SkasaRules.NormalBonusA, SkasaHitNormal);
            }
            else if (ms >= SkasaRules.NormalSegC0 && ms < SkasaRules.NormalSegC1)
            {
                int f = ms < 4610 ? 0 : ms < 4730 ? 1 : ms < 4850 ? 2 : 3;
                DragonBodyBoxes(
                    f == 0 ? SkasaRules.BoxF19 : f == 1 ? SkasaRules.BoxF20 : f == 2 ? SkasaRules.BoxF21 : SkasaRules.BoxF22,
                    2,
                    SkasaRules.NormalBonusC,
                    SkasaHitNormal);
            }

            if (ms >= SkasaRules.NormalMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        void StepSkasaTail(int ms)
        {
            if (SkasaCrackMade == 0 && ms >= SkasaRules.TailCrackMs)
            {
                SkasaCrackMade = 1;
                var at = SkasaRules.Clamp(Boss.Position + new Vector2(
                    DragonFacing * SkasaRules.TailOffsetX / SkasaRules.PxX,
                    -SkasaRules.TailOffsetY / SkasaRules.PxY));
                EldirObjects.Add(new NabelObjective
                {
                    Id = EldirNextId++,
                    Kind = NabelObjectiveKind.SkasaIceCrack,
                    Position = at,
                    Anchor = at,
                    Destination = at,
                    OwnerId = -1,
                    SpawnTick = TickIndex,
                    StateStartTick = TickIndex,
                    RoomId = BossRoom,
                    Direction = DragonFacing
                });
                Emit("SkasaIceCrack", at, 0, -1);
            }

            if (ms >= SkasaRules.TailMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        void SpawnSkasaBoom(int[] r, int k)
        {
            int x0 = r[k * 4], x1 = r[k * 4 + 1], y0 = r[k * 4 + 2], y1 = r[k * 4 + 3];
            float x = x0 + (int)(NextRandom() % (uint)(x1 - x0 + 1)), y = y0 + (int)(NextRandom() % (uint)(y1 - y0 + 1)); // legacyRandom(a, b): server RNG, ends included (미확인)
            var at = SkasaRules.Clamp(Boss.Position + new Vector2(DragonFacing * x / SkasaRules.PxX, -y / SkasaRules.PxY));
            EldirObjects.Add(new NabelObjective
            {
                Id = EldirNextId++,
                Kind = NabelObjectiveKind.SkasaIceBoom,
                Position = at,
                Anchor = at,
                Destination = at,
                OwnerId = -1,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                RoomId = BossRoom,
                Direction = (NextRandom() & 1) == 0 ? -1 : 1
            });
        }

        void UpdateSkasaObjects()
        {
            if (BakalDragon != DragonRules.Skasa)
            {
                return;
            }

            bool dead = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SkasaObjectKind(o.Kind))
                {
                    continue;
                }

                int ms = SkasaRules.Ms(TickIndex - o.SpawnTick);
                var c = SkasaRules.Px(o.Position);

                if (o.Kind == NabelObjectiveKind.SkasaIceBoom)
                {
                    if (ms >= SkasaRules.BoomHit0 && ms < SkasaRules.BoomHit1)
                    {
                        var box = SkasaRules.BoomBoxes[ms < 1360 ? 0 : ms < 1410 ? 1 : 2];

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, o.Direction, box, 0))
                            {
                                o.Counter |= bit;
                                DragonHit(p, SkasaRules.BoomBonus, SkasaHitBoom, o.Id);
                            }
                        }
                    }

                    if (ms >= SkasaRules.BoomLifeMs)
                    {
                        o.Active = false;
                        dead = true;
                    }
                }
                else if (o.Kind == NabelObjectiveKind.SkasaIceCrack)
                {
                    if (ms < SkasaRules.CrackHitMs)
                    {
                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                            {
                                continue;
                            }

                            if (p.JumpHeight * SkasaRules.HeightPx < SkasaRules.CrackZ
                                && SkasaRules.Distance(SkasaRules.Px(p.Position), c) < SkasaRules.CrackRange)
                            {
                                o.Counter |= bit;
                                DragonHit(p, SkasaRules.CrackBonus, SkasaHitCrack, o.Id);
                            }
                        }
                    }

                    if (o.State == 0 && ms >= SkasaRules.CrackExpAtMs)
                    {
                        o.State = 1;
                        EldirObjects.Add(new NabelObjective
                        {
                            Id = EldirNextId++,
                            Kind = NabelObjectiveKind.SkasaIceCrackExp,
                            Position = o.Position,
                            Anchor = o.Position,
                            Destination = o.Position,
                            OwnerId = -1,
                            SpawnTick = TickIndex,
                            StateStartTick = TickIndex,
                            RoomId = o.RoomId,
                            Direction = o.Direction
                        });
                        Emit("SkasaIceCrackExp", o.Position, 0, -1);
                    }

                    if (ms >= SkasaRules.CrackLifeMs)
                    {
                        o.Active = false;
                        dead = true;
                    }
                }
                else
                {
                    int f = ms / SkasaRules.ExpFrameMs;

                    if (f < SkasaRules.ExpFrames)
                    {
                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << (f * 4 + p.Id);

                            if ((o.Counter & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                            {
                                continue;
                            }

                            if (p.JumpHeight * SkasaRules.HeightPx < SkasaRules.ExpZ
                                && SkasaRules.Distance(SkasaRules.Px(p.Position), c) < SkasaRules.ExpRange)
                            {
                                o.Counter |= bit;
                                DragonHit(p, SkasaRules.ExpBonus, SkasaHitExp, o.Id);
                            }
                        }
                    }

                    if (ms >= SkasaRules.ExpLifeMs)
                    {
                        o.Active = false;
                        dead = true;
                    }
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && SkasaObjectKind(o.Kind));
            }
        }
    }
}
