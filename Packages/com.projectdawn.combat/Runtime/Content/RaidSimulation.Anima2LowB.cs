#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v213 (2026-11-19): Anima phase 2's remaining four low groups, server simulation only, on the v212 framework (RaidSimulation.Anima2Low.cs:
    //   tick helpers A2At / A2Fire, the boss's one INTERPOLATION record, object moves, the neutralize / kick clear lists, A2EndGroup -> idle).
    //   low 3 = attack 7 Cube_Normal (Cube_Normal_0 -> etc 6 Cube_Normal_1, attack_3), low 4 = attack 15 Cube_Kick (one action, attack_4),
    //   low 5 = attack 18 Cube_Attack (_0 -> attack 19 _1, attack_6), low 6 = attack 24 Safe_Zone (_0 -> attack 25 _1, attack_11).
    // Specs: Research/anima-p2-20261119/P2-LOW-A7-CUBE-NORMAL-SPEC.md, P2-LOW-A15-CUBE-KICK-SPEC.md, P2-LOW-A18-CUBE-ATTACK-SPEC.md,
    //   P2-LOW-A24-SAFE-ZONE-SPEC.md (every number below is their tables). Engine rules: NOTES.md + ENGINE-Q* (2026-11-19 included); the specs'
    //   open items that ENGINE-Q7 settled are applied as settled:
    //   * ENGINE-Q7-EXPR: getCurrentBaseAniFrameDelay(a, b) = the DELAY sum of frames a..b, both ends (CN2 / CK3 / CA6): Cube_Normal_0 (2,2) =
    //     120, (28,52) = 3750; Cube_Kick (38,39) = 3000 -> castingcube ARG 2500; Cube_Attack_0 (11,24) = 1400 -> antimatter warning_time 1400.
    //     getRandomAliveMemberSeatIndex / ...Except (CN3): uniform over the alive party members' seats, -1 when none. randomSelect /
    //     randomSelectExcept (CK1): v[random mod count] over the remaining candidates. [DISTANCE Y] (SZ11) = |dy| in map px, no 0.29.
    //     [NOT HAVE FOLLOWING OBJECT] PASSIVE n (SZ4): drops a player that has an alive object of index n following it. [WHICH] [JUST PLAYER]
    //     (CA3) = party characters in the map, not dead (the project has no revival state: isInRevivalState = 0). legacyRandom (Safe_Zone_0's
    //     unused att_10_xpos) = lo + random mod (hi - lo) -- consumed for the random stream only.
    //   * ENGINE-Q7-MOVE: [NEXT BEHAVIOR] n runs at the move's end update on the mover (CN9 -> the attack_3 big cube lives 800 ms in Loop; CA7);
    //     [IGNORE MOVABLE POS] keeps the computed point (CA8; the map-edge clip is unconfirmed -- not clipped here); [ROTATION] a b = the object
    //     rotation (drawing; the client derives it from the move's progress); TELEPORT PARENT x = owner x + (target facing right ? + : -) value
    //     (CK4: the Cube_Kick line at 180 deg moves x - 50 facing right, + 50 facing left); SET ROTATE BY RADIAN only rotates the drawing, so the
    //     here (CN12 / CK-E1): the rect runs 2000 px from the line towards o:angle (positive = screen up), +-1000 wide = the o:angle half plane;
    //     SUB ANI a = the base ANI's start frame (CA1: attack_6_1_sub starts at Cube_Attack_1 f6 -- drawing only).
    //   * ENGINE-Q7-HIT: [matching attack info] maps etc action k to [etc attack info] k (CN7 -> the attack_3 big cube's Loop = etc 0 =
    //     antimatter.atk 150); a passive without it keeps its [attack info] (CK6 -> the attack_4 antimatter's custom_01 = attack_4
    //     antimatter.atk 300); [COUNTER DAMAGE] 1 = the boss's counter-hit frames (no part of these patterns); passives without [DESTROY WHEN
    //     ACTION CHANGE] survive the boss's action changes; neutralize.act / kick.act [CHECK TIME] 100 lists (read in v212) hold EVERY object
    //     index of these four groups (109129079..081, 109129109 / 110, 109128890, 109129111..116, 109128881, 109128893..895) -> the existing
    //     clear removes them (SZ13 settled by the data).
    //   * IS CHARACTER PARRYING ACTIVE STATE (CN14 / CK5) = a player in its parry action. Dawn: NabelGuard.IsActive (the armed guard window --
    //     the project's parry action; marked). The golden lines' BURST (ACTIVE STATUS BURST 100 -1 10000 1, status 18) goes only to players NOT
    //     in that state; BURST's effect is UNCONFIRMED -> event "Anima2GoldLineBurst" only, no gameplay effect. The set WHICH LAST
    //     "the players this strike hit" (emitted when the hit zone is made, before the project's guard decides).
    // User decisions in force: seatIndex = the engine raid branch -> ProtoDashSeat (1P / 2P / 3P = 1 / 2 / 3, the 4th player -1). The seat
    //   seatIndex(): marked), so with four players the list is {1, 2, 3, -1} and a -1 pick matches the 4th player through t:seatIndex() == -1
    //   (data literal; NEEDS THE USER if a -1 pick should mean "nobody"). Data-as-written for unreachable / odd frames (the v212 rule):
    //   * Cube_Normal_0 f13 move [OFFSET] 20 0 -20 sends the boss to z -20 (below the floor, CN4) -- applied literally; CHANGE FLOATING HEIGHT
    //     is not modelled (as v212);
    //   * Cube_Attack bigcube B2: SET CUSTOM ACTION 0 (its ON SET starts INTERPOLATION [TIME] 500 OFFSET 0 0 -getZ() = z 0 -> 0) runs BEFORE
    //     TELEPORT ... MAP 1000, so the record overwrites z 1000 on the next update: z is 1000 for one tick, the 500 ms "fall" stays at 0 (CA10);
    //   * the golden lines of Cube_Normal keep FOLLOWING TARGET during End (no REMOVE MOVE PARENT in 464560's End) until fixed / destroyed;
    //   * a ScreenGuided whose seat player is not in the map never sets ready (its custom_00 CK finds nobody) -> its line can never fix.
    // Readings that are NOT engine-confirmed (each the most direct reading of the data; v212 framework readings apply unchanged):
    //   * the player's objectHeight (ZPOS_SETTING target_height = t:objectHeight() * 0.5) = AnimaSplitTargetHeight 60 px (the project's
    //     existing estimate); ScreenGuided's objectHeight = 0 (the fixed line sits at the cube's z 70);
    //   * SET DIRECTION TO TARGET (Cube_Kick f10, CK2) keeps the facing; SET DIRECTION TO MAP XPOS 760 at x == 760 keeps it (SZ5);
    //   * WHICH ENEMY without IS DAMAGE ENABLE (the attack_3 big cube's IS IN RECT) = players in the map (the hit zone still meets the guard);
    //     IS DAMAGE ENABLE 3 = 1 = A2DamageEnable (as every prototype group);
    //   * the trigger pass of an object stops after its own SET CUSTOM ACTION (the new action's triggers start next update);
    //   * a [CHECK TIME 10] pass (Safe_Zone circle) fires once per tick from the second evaluation (60 Hz > 10 ms; SZ7: the engine's pass rate
    //     is one per update, ENGINE-Q7-HIT 4) -> 151 passes = ~2.5 s, as the data's castingcube 2500;
    //   * the PARABOLA of a passive starts at its current z: the attack_4 / attack_6 antimatter rose to z 70 (floating height 0 + no gravity
    //     modelled, CK7), so the first hop of a mini cube peaks at 70 + 100 = 170 (POS TARGET 0 TARGET 0 TARGET 0 = the antimatter's z,
    //     ENGINE-Q-PASSIVE-TARGET 3 -- the A18 spec's "z 0" contradicts that rule and is not followed);
    //   * SIMPLE WARNING / AREA GENERATOR / FIGURE SHADER / OBJECT SCALE / SET ALPHA / CREATE ANIMATION OBJECT / HSBC / FLASH / SHAKE / sounds
    //     are presentation (the client draws them from the objects' state and the events).
    // Client contract (add to the v212 one):
    //   * clock zone SourceAction = 100 + source attack number: 107 Cube_Normal_0 (7780 ms ANI, switches at f58 7630), 156 Cube_Normal_1
    //     (6260; it is etc action 6, not an attack -> 150 + etc number, so it never meets a future 100 + attack code), 115 Cube_Kick_0 (8500),
    //     118 Cube_Attack_0 (5300, switch 5200), 119 Cube_Attack_1 (6250), 124 Safe_Zone_0 (3700, switch 3580), 125 Safe_Zone_1 (2380).
    //   * objects (EldirObjects; State 0 basic, k + 1 = custom_k; Position floor point, StartHeight z px, Direction +1 / -1):
    //     Anima2NormalManager (109129079) Hp xpos, MaxHp ypos, Variant plusangle; State 1 (custom_00).
    //     Anima2NormalBigCube (109129081) Hp plusangle (18); State 0 = warning box (2000 x 58 at 18 deg, 2000 + 950), 1 = Loop (sliding;
    //       Destination = the slide end, ACCEL 800 ms).
    //     Anima2NormalBoom (109129080) State 1 start, 2 loop, 3 boom (circle 160).
    //     Anima2NormalLine (ScreenAttack 109129109) Variant o:angle, Required o:time, Hp type (1 = has a guide), Counter guide Id, OwnerId the
    //       followed player (-1 none), ArcHeight 1 = fixed / not following, MaxHp the target seat; State 1 Start, 2 Loop, 3 End (strikes at
    //       +1200 ms, gone at +1620).
    //     Anima2NormalGuide (ScreenGuided 109129110) Counter its line Id, OwnerId the seat's player (ONLY that client draws the green circle +
    //       chain), MaxHp seat, Required 1 = ready, Destination its target point; State 0 start (180 ms move), 1 wait, 2 change_start, 3
    //       change_loop, 4 end.
    //     Anima2KickLine (109128890) Variant o:angle, Required o:time, Direction = the boss's reverse; State 1 Start (f5 300), 2 Loop, 3 End.
    //     Anima2KickAnti (109129111) Hp scale 1.5, Variant rotate (-r0); State 0 rise, 1 warning (circle 450), 2 boom.
    //     Anima2KickMini (109129112) Variant summon angle, Required hop 1..3; Destination = the next landing (warning circle 300).
    //     Anima2CubeBoom (109129113, both attack_4 and attack_6) Hp scale, Variant alpha (1 = the alpha ANI).
    //     Anima2AttackAnti (109129115) Hp scale 1.2, Variant warning_time (1400; warning = 900 + 200); State 0 rise, 1 warning, 2 boom.
    //     Anima2AttackMini (109129116) Variant summon angle, Required hop 1..3, State 0 out, 1 back, 2 gone; Destination = the next landing.
    //     Anima2AttackBig (109128881) OwnerId the followed player, Hp delay_time, MaxHp follow_time, Counter 1 = released; State 0 warning
    //       (600 / 400 circles), 1 fall, 2 floor field (r 300, every 400 ms x 10).
    //     Cube_Attack_1's spread_circle 109129114 is the v212 Anima2ReliveRing (same object / act: Variant Warning_Time 2500, Hp Current_Size,
    //       MaxHp ArcRing_Max) -- its hits keep the tag Anima2ReliveRingHit.
    //     Anima2SafeWarn (109128893) OwnerId P1, Hp B_Scale (600 -> 200), TrackingOffset (Offset_X, Offset_Y) px; State 0 follow x, 1 fixed.
    //     Anima2SafeCircle (109128894) OwnerId P1, Hp C_Scale (3 -> 1), Variant Current_Size (ring generator 500 -> 5600), Counter 1 = fixed;
    //       State 0 follow, 1 fixed + damage outside r 200.
    //     Anima2SafeLaser (109128895) OwnerId P2, Counter 1 = y fixed; State 1 warning (5000 x 150 box, 3500 + 2000), 2 raised (z 70),
    //       3 firing (|dy| <= 75, every 100 ms).
    //   * hit zones (TargetId = the player; SourceAction = the object's Id): Anima2NormalCubeHit (150), Anima2NormalBoomHit (150),
    //     Anima2NormalLineHit (300, two per strike), Anima2KickLineHit (300), Anima2KickAntiHit (300), Anima2CubeBoomHit (150),
    //     Anima2AttackAntiHit (100), Anima2AttackFieldHit (100), Anima2ReliveRingHit (150, the Cube_Attack ring), Anima2SafeCircleHit (100),
    //     Anima2SafeLaserHit (100).
    //   * events (targetId -1 unless noted): Anima2CastingCube (value castingtime), Anima2LowScreen (1 HSBC on, 2 HSBC off + shake / blur,
    //     3 flash, 4 kick effect, 5 shaking only -- new), Anima2ArtifactHide / Show, Anima2LowTeleport, Anima2GoldLineStrike (value line Id),
    //     Anima2GoldLineFix (value guide Id, target = the guide's player), Anima2GoldLineBurst (value line Id, target = the player),
    //     Anima2NormalCubeEnd (value cube Id), Anima2NormalBoom (value boom Id), Anima2KickAntiBoom / Anima2AttackAntiBoom (value Id),
    //     Anima2CubeBoom (value Id), Anima2AttackBigLand (value Id), Anima2AttackBigStop (value Id), Anima2SafeLaserFix / Anima2SafeLaserFire
    //     (value Id), plus the hit tags (value = SourceAction, target = the player).
    public partial class RaidSimulation
    {
        public const float Anima2NormalCubeBonus = 150f,
            Anima2NormalBoomBonus = 150f,
            Anima2GoldLineBonus = 300f,
            Anima2KickAntiBonus = 300f,
            Anima2CubeBoomBonus = 150f,
         Anima2AttackBonus = 100f,
            Anima2SafeBonus = 100f; // [damage bonus new] of attack_3 antimatter / boom, screenattack + attack_4 antimatter, cubeboom, attack_6, attack_11
        public const string Anima2NormalCubeHit = "Anima2NormalCubeHit",
            Anima2NormalBoomHit = "Anima2NormalBoomHit",
            Anima2NormalLineHit = "Anima2NormalLineHit",
         Anima2KickLineHit = "Anima2KickLineHit",
            Anima2KickAntiHit = "Anima2KickAntiHit",
            Anima2CubeBoomHit = "Anima2CubeBoomHit",
            Anima2AttackAntiHit = "Anima2AttackAntiHit",
         Anima2AttackFieldHit = "Anima2AttackFieldHit",
            Anima2SafeCircleHit = "Anima2SafeCircleHit",
            Anima2SafeLaserHit = "Anima2SafeLaserHit";
        public const float A2PlayerHalfHeightPx = AnimaSplitTargetHeight; // t:objectHeight() * 0.5 of a player -- the project's estimate (unconfirmed)
        const float A2DegToRad = 0.0174533f; // degreeToRadian
        static readonly int[] A2AttackMiniAngles =
        {
            -90,
            -60,
            -30,
            0,
            30,
            60,
            90,
            120,
            150,
            180,
            -120,
            -150,
            -180
        }; // cube_attack antimatter custom_01 B3
        static readonly int[] A2NormalCx = { 75, -75, -75, 75 },
            A2NormalCy = { -130, -130, 0, 0 },
            A2NormalCa = { 45, 135, 225, 315 },
            A2NormalCt =
        {
            2400,
            2350,
            2300,
            2250
        }; // Cube_Normal_1 B4..B7
        [ThreadStatic] static RaidDamageBoxes.Box[] a2Boxes;

        int A2LenB(int act)
        {
            switch (act)
            {
                case 7:
                    return 7780;
                case 56:
                    return 6260;
                case 15:
                    return 8500;
                case 18:
                    return 5300;
                case 19:
                    return 6250;
                case 24:
                    return 3700;
                case 25:
                    return 2380;
            }

            return 0;
        }

        int A2SwitchB(int act)
        {
            switch (act)
            {
                case 7:
                    return 7630;
                case 18:
                    return 5200;
                case 24:
                    return 3580;
            }

            return -1;
        }

        // ---------------- helpers ----------------
        bool A2ParryActive(PlayerState p) => NabelGuard.IsActive(
            p.Guard,
            TickIndex); // IS CHARACTER PARRYING ACTIVE STATE (Dawn's parry action, marked)
        void A2FaceX(float x)
        {
            var b = A2BossPx;

            if (x > b.x)
            {
                Anima2LowI[A2IFacing] = 1;
            }
            else if (x < b.x)
            {
                Anima2LowI[A2IFacing] = -1;
            }
        } // SET DIRECTION TO MAP XPOS
          // getRandomAliveMemberSeatIndex / getRandomExceptAliveMemberSeatIndex: party slot order, alive members, seat = ProtoDashSeat
          //  2026-12-06 user decision (12-player interfere): the boss's one-by-one action picks from the owner party's seats only (guests: area hits)
        int A2RandomSeat(bool except, int ex)
        {
            var list = new System.Collections.Generic.List<int>();

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || !OwnerPartySeat(p))
                {
                    continue;
                }

                int s = ProtoDashSeat(p);

                if (except && s == ex)
                {
                    continue;
                }

                list.Add(s);
            }

            if (list.Count == 0)
            {
                return -1;
            }

            return list[(int)(NextRandom() % (uint)list.Count)];
        }

        // WHICH PLAYER + t:seatIndex() == seat
        PlayerState A2SeatPlayer(int seat)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (A2InMap(p) && OwnerPartySeat(p) && ProtoDashSeat(p) == seat)
                {
                    return p;
                }
            }

            return null;
        }

        int A2OwnerAliveCount()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (A2InMap(Players[i]) && OwnerPartySeat(Players[i]))
                {
                    n++;
                }
            }

            return n;
        } // owner party (user decision 2026-12-06)
        bool A2HasFollower(PlayerState p, NabelObjectiveKind kind)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && o.OwnerId == p.Id && o.Counter == 0)
                {
                    return true;
                }
            }

            return false;
        }

        void A2SetAll(NabelObjectiveKind kind, int state)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind)
                {
                    A2Set(o, state);
                }
            }
        }

        void A2Teleport(float x, float y, float z)
        {
            A2BossTo(Math.Max(Anima2RoomMinX, Math.Min(Anima2RoomMaxX, x)), Math.Max(Anima2RoomMinY, Math.Min(Anima2RoomMaxY, y)));
            Anima2LowF[A2FBossZ] = z;
            Emit("Anima2LowTeleport", Boss.Position, 0, -1);
        }

        // ---------------- the boss's actions ----------------
        void A2OnSetB(int act)
        {
            var I = Anima2LowI;

            switch (act)
            {
                case 7:
                    I[A2ITargetX] = -240;
                    I[A2ITargetY] = 560;
                    break; // Init_target_pos: c:leftmapX - 250, c:downmapY - 20, att_3_angle 18
                case 15:
                    { // ROTATE_RANDOM: r0 = rs(-60, 60, 180), r1 / r2 = randomSelectExcept over the rest
                        int[] v = { -60, 60, 180 };
                        int r0 = v[(int)(NextRandom() % 3u)];
                        int[] rest = Array.FindAll(v, a => a != r0);
                        int r1 = rest[(int)(NextRandom() % 2u)];
                        int[] last = Array.FindAll(v, a => a != r0 && a != r1);
                        int r2 = last[(int)(NextRandom() % 1u)];
                        I[A2IV0] = r0;
                        I[A2IV1] = r1;
                        I[A2IV2] = r2;
                        break;
                    }
                case 24:
                    NextRandom();
                    break; // RANDOM_POS_SETTING o:att_10_xpos = legacyRandom(120, 1200) (never read)
            }
        }

        int A2PassB(int act, int S)
        {
            var I = Anima2LowI;
            var F = Anima2LowF;
            int req = -1, k;

            bool At(int ms) => A2At(S, ms);

            switch (act)
            {
                case 7: // ---- Cube_Normal_0 ----
                    if (At(120))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 120, -1);
                        Emit("Anima2LowScreen", Boss.Position, 1, -1);
                    } // f1: castingcube (2,2) = 120, HSBC 12580
                    if (At(360))
                    {
                        I[A2IRep] = TickIndex; // f3 T3: CREATE_LINE_CUBE ON -> T4 (EX 100, REPEAT 6, IMMEDIATE) in the same pass
                    }

                    if (I[A2IRep] >= 0 && (k = A2Fire(I[A2IRep], 100, true, true, 6)) >= 0)
                    {
                        A2NormalManagerSpawn(I[A2ITargetX]);
                        I[A2ITargetX] += 220;
                    } // B4 + Plus_target_pos
                    if (At(1520))
                    { // f13: PICK_TARGET, T5 line A (seat target_1), T7 the move
                        I[A2IV0] = A2RandomSeat(false, 0);
                        I[A2IV1] = A2RandomSeat(true, I[A2IV0]);
                        var p = A2SeatPlayer(I[A2IV0]);

                        if (p != null)
                        {
                            A2NormalLineFollow(p, 90, 4500, A2Rr(100, 330), 323, I[A2IV0]);
                        }

                        A2BossMoveSelf(
                            20,
                            -20,
                            A2RevAccel,
                            A2MvFrame | A2MvStop,
                            1520,
                            180); // [FRAME] 13 14 OFFSET 20 0 -20 REVERSE ACCEL (z -20: data literal, CN4)
                    }
                    if (At(1580))
                    { // f14 T6: <= 1 living player -> target_1 (rr(1200,1488)), else target_2 (rr(1100,1438))
                        if (A2OwnerAliveCount() <= 1)
                        {
                            var p = A2SeatPlayer(I[A2IV0]);

                            if (p != null)
                            {
                                A2NormalLineFollow(p, -90, 4500, A2Rr(1200, 1488), 532, I[A2IV0]);
                            }
                        }
                        else
                        {
                            var p = A2SeatPlayer(I[A2IV1]);

                            if (p != null)
                            {
                                A2NormalLineFollow(p, -90, 4500, A2Rr(1100, 1438), 532, I[A2IV1]);
                            }
                        }
                    }
                    if (At(2180))
                    { // f19: o:getX() <= centermapX -> RIGHT, DEST (170, 360, 0); else LEFT, DEST (1414, 480, 0); [FRAME] 19 26 UNIFORM
                        bool left = A2BossPx.x <= 760f;
                        I[A2IFacing] = left ? 1 : -1;
                        A2BossMove(left ? 170 : 1414, left ? 360 : 480, 0, A2Uniform, A2MvFrame | A2MvStop, 2180, 800);
                    }
                    if (At(2980))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 3750, -1); // f27: getCurrentBaseAniFrameDelay(28, 52) = 3750
                    }

                    if (At(7630))
                    { // f58: artifactcube custom 2 + teleport-out effect (T10), SET CUSTOM ACTION 6 (T11)
                        if (A2Artifact)
                        {
                            Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                        }

                        req = 56;
                    }
                    break;
                case 56: // ---- Cube_Normal_1 (etc 6) ----
                    if (At(400) && A2Artifact)
                    {
                        Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                        A2Teleport(760, 390, 0);
                    } // f1: TELEPORT MAP c:centermapX c:centermapY MAP 0
                    if (At(850))
                    {
                        I[A2IV0] = 4;
                        I[A2IRep] = TickIndex;
                    } // f4: INIT_setaction_cnt 4, CREATE_SCREENATTACK ON (EX 50, REPEAT 4, IMMEDIATE)
                    if (I[A2IRep] >= 0 && (k = A2Fire(I[A2IRep], 50, true, true, 4)) >= 0)
                    { // DO BEHAVIOR ME o:setaction_cnt -> B4..B7
                        var b = A2BossPx;
                        int c = I[A2IV0] - 4;

                        if (c >= 0 && c < 4)
                        {
                            A2NormalLine(b.x + A2NormalCx[c], b.y + A2NormalCy[c], 0, A2NormalCa[c], A2NormalCt[c], 0, -1, 0, -1, -1);
                        }

                        I[A2IV0]++;
                    }
                    if (At(1390))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 3000, -1);
                        Emit("Anima2LowScreen", Boss.Position, 3, -1);
                    } // f14 + FLASH SCREEN 800 2800 100
                    if (At(5070))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 4, -1);
                        Emit("Anima2LowScreen", Boss.Position, 2, -1);
                    } // f16: ScreenKick, HSBC OFF, radial blur
                    break;
                case 15: // ---- Cube_Kick_0 ----
                    if (At(700) && A2Artifact)
                    {
                        Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                    }

                    if (At(1200) && A2Artifact)
                    {
                        Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                        A2Teleport(760, 390, 0);
                    } // f10 (SET DIRECTION TO TARGET: facing kept, CK2)
                    if (At(1700))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 1, -1);
                    }

                    if (At(1760))
                    { // f15: line A (r0, 2000) + antimatter POS 60 0 0 ARG (1.5, -r0)
                        var b = A2BossPx;
                        int f = I[A2IFacing];
                        A2KickLine(b.x, b.y, F[A2FBossZ], -f, I[A2IV0], 2000);
                        var a = A2Spawn(NabelObjectiveKind.Anima2KickAnti, b.x + 60 * f, b.y, 0, f, -1);
                        a.Hp = 1.5f;
                        a.Variant = -I[A2IV0];
                        A2ObjMove(a, a.Position, 70, 600, true, 0); // basic: [FRAME] 0 9 OFFSET 0 0 70 ACCEL
                    }
                    if (At(2420))
                    {
                        var b = A2BossPx;
                        int f = I[A2IFacing];
                        A2KickLine(b.x, b.y, F[A2FBossZ], -f, I[A2IV1], 7000);
                        A2KickLine(b.x, b.y, F[A2FBossZ], -f, I[A2IV2], 7000);
                    }
                    if (At(3590))
                    {
                        A2BossMoveSelf(70, 70, A2Parabola, A2MvFrame, 3590, 240);
                        Emit("Anima2LowScreen", Boss.Position, 5, -1);
                    } // f30..33 PARABOLA, SHAKE 3 500
                    if (At(3650))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.Anima2KickAnti)
                            {
                                A2KickAntiBoom(o);
                            }
                        } // f31
                    }

                    if (At(4250))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 2500, -1); // f37: (38, 39) = 3000 - 500
                    }

                    if (At(6200))
                    {
                        A2SetAll(NabelObjectiveKind.Anima2KickLine, 3); // f39: every golden line -> End
                    }

                    if (At(7400))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 4, -1);
                        Emit("Anima2LowScreen", Boss.Position, 2, -1);
                    } // f40
                    break;
                case 18: // ---- Cube_Attack_0 ----
                    if (At(700) && A2Artifact)
                    {
                        Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                    }

                    if (At(1200) && A2Artifact)
                    {
                        Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                        A2Teleport(660, 390, 0);
                        A2FaceX(760);
                    } // f10: TELEPORT MAP 660 390 0, toward x 760
                    if (At(1400))
                    { // f12: antimatter POS 150 0 0 ARG (1.2, (11,24) = 1400); castingcube 1000; GET TARGET RANDOM 2 -> bigcube ARG (3000, 2000)
                        var b = A2BossPx;
                        int f = I[A2IFacing];
                        var a = A2Spawn(NabelObjectiveKind.Anima2AttackAnti, b.x + 150 * f, b.y, 0, f, -1);
                        a.Hp = 1.2f;
                        a.Variant = 1400;
                        A2ObjMove(a, a.Position, 70, 600, true, 0);
                        Emit("Anima2CastingCube", Boss.Position, 1000, -1);

                        foreach (var p in A2RandomPlayers(2))
                        {
                            var q = Anima2Px(p.Position);
                            var c = A2Spawn(NabelObjectiveKind.Anima2AttackBig, q.x, q.y, 0, f, p.Id);
                            c.Hp = 3000;
                            c.MaxHp = 2000;
                        }

                        Emit("Anima2LowScreen", Boss.Position, 1, -1);
                    }
                    if (At(2900))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.Anima2AttackAnti)
                            {
                                A2AttackAntiBoom(o);
                            }
                        } // f27
                    }

                    if (At(5200))
                    {
                        req = 19; // f31 SET ATTACK ACTION 19
                    }

                    break;
                case 19: // ---- Cube_Attack_1 ----
                    if (At(0))
                    {
                        A2FaceX(760);
                        A2BossMove(760, 390, 0, A2Uniform, A2MvFrame, 0, 480);
                    } // f0: [FRAME] 0 5 DEST (760, 390, 0) UNIFORM
                    if (At(480))
                    {
                        var b = A2BossPx;
                        var r = A2Spawn(NabelObjectiveKind.Anima2ReliveRing, b.x, b.y, 0, I[A2IFacing], -1);
                        r.Hp = 500;
                        r.MaxHp = 2500;
                        r.Variant = 2500;
                        r.Counter = 0;
                    } // f6 spread_circle ARG 2500 -1 80 250 2500 500
                    if (At(700))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 1800, -1);
                    }

                    if (At(2900))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 2, -1); // f10 SHAKING 5 150 + HSBC OFF
                    }

                    break;
                case 24: // ---- Safe_Zone_0 ----
                    if (At(240))
                    { // f2: T1 GET TARGET RANDOM 1 -> safe_warning + circle_warning on P1; T5 castingcube 2500
                        foreach (var p in A2RandomPlayers(1))
                        {
                            var q = Anima2Px(p.Position);
                            var w = A2Spawn(NabelObjectiveKind.Anima2SafeWarn, q.x, 400, 0, -1, p.Id);
                            w.Hp = 600;
                            var c = A2Spawn(NabelObjectiveKind.Anima2SafeCircle, q.x, q.y, 0, 1, p.Id);
                            c.Hp = 3f;
                            c.Variant = 500;
                        }

                        Emit("Anima2CastingCube", Boss.Position, 2500, -1);
                    }
                    if (At(1040))
                    { // f10: a player without safe_warning following it (else anyone) -> laser_warning ARG 5000 150, FOLLOWING TARGET 0 1 0
                        var cand = new System.Collections.Generic.List<PlayerState>();

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (A2InMap(p) && !A2HasFollower(p, NabelObjectiveKind.Anima2SafeWarn))
                            {
                                cand.Add(p);
                            }
                        }

                        PlayerState t = null;

                        if (cand.Count > 0)
                        {
                            t = cand[(int)(NextRandom() % (uint)cand.Count)];
                        }
                        else
                        {
                            var any = A2RandomPlayers(1);

                            if (any.Length > 0)
                            {
                                t = any[0];
                            }
                        }

                        if (t != null)
                        {
                            A2SafeLaserSpawn(t);
                        }
                    }
                    if (At(3480))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && (o.Kind == NabelObjectiveKind.Anima2SafeWarn || o.Kind == NabelObjectiveKind.Anima2SafeCircle))
                            {
                                A2Set(o, 1);
                                o.Counter = 1;
                            }
                        }
                    } // f34 custom 0 (REMOVE MOVE PARENT)
                    if (At(3580))
                    {
                        req = 25;
                    }

                    break;
                case 25: // ---- Safe_Zone_1 ----
                    if (At(400) && A2Artifact)
                    {
                        Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                    }

                    if (At(500))
                    {
                        var l = A2Find(NabelObjectiveKind.Anima2SafeLaser);

                        if (l != null)
                        {
                            var q = Anima2Px(l.Position);
                            A2Teleport(q.x, q.y, l.StartHeight);
                        }
                    } // f5 TELEPORT onto the laser
                    if (At(900))
                    {
                        var l = A2Find(NabelObjectiveKind.Anima2SafeLaser);

                        if (l != null)
                        {
                            A2SetAll(NabelObjectiveKind.Anima2SafeLaser, 2);

                            for (int i = 0; i < EldirObjects.Count; i++)
                            {
                                var o = EldirObjects[i];

                                if (o.Active && o.Kind == NabelObjectiveKind.Anima2SafeLaser)
                                {
                                    o.StartHeight += 70;
                                }
                            }

                            A2FaceX(760);
                        } // custom 1: TELEPORT z + 70
                        if (A2Artifact)
                        {
                            Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                        }
                    }
                    if (At(1660))
                    {
                        if (A2Find(NabelObjectiveKind.Anima2SafeLaser) != null)
                        {
                            A2SetAll(NabelObjectiveKind.Anima2SafeLaser, 3);

                            for (int i = 0; i < EldirObjects.Count; i++)
                            {
                                var o = EldirObjects[i];

                                if (o.Active && o.Kind == NabelObjectiveKind.Anima2SafeLaser)
                                {
                                    Emit("Anima2SafeLaserFire", o.Position, o.Id, -1);
                                }
                            }

                            Emit("Anima2LowScreen", Boss.Position, 5, -1);
                        }
                    } // f9
                    if (At(2230))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active
                                && (o.Kind == NabelObjectiveKind.Anima2SafeWarn || o.Kind == NabelObjectiveKind.Anima2SafeCircle || o.Kind == NabelObjectiveKind.Anima2SafeLaser))
                            {
                                o.Active = false;
                            }
                        }
                    } // f13 DESTROY
                    break;
            }

            return req;
        }

        // ---------------- objects ----------------
        void A2UpdateB(NabelObjective o)
        {
            switch (o.Kind)
            {
                case NabelObjectiveKind.Anima2NormalManager:
                    A2NormalManager(o);
                    break;
                case NabelObjectiveKind.Anima2NormalBigCube:
                    A2NormalBigCube(o);
                    break;
                case NabelObjectiveKind.Anima2NormalBoom:
                    A2NormalBoom(o);
                    break;
                case NabelObjectiveKind.Anima2NormalLine:
                case NabelObjectiveKind.Anima2KickLine:
                    A2GoldLine(o);
                    break;
                case NabelObjectiveKind.Anima2NormalGuide:
                    A2NormalGuide(o);
                    break;
                case NabelObjectiveKind.Anima2KickAnti:
                    A2KickAnti(o);
                    break;
                case NabelObjectiveKind.Anima2KickMini:
                case NabelObjectiveKind.Anima2AttackMini:
                    A2Mini(o);
                    break;
                case NabelObjectiveKind.Anima2CubeBoom:
                    A2CubeBoom(o);
                    break;
                case NabelObjectiveKind.Anima2AttackAnti:
                    A2AttackAnti(o);
                    break;
                case NabelObjectiveKind.Anima2AttackBig:
                    A2AttackBig(o);
                    break;
                case NabelObjectiveKind.Anima2SafeWarn:
                    A2SafeWarn(o);
                    break;
                case NabelObjectiveKind.Anima2SafeCircle:
                    A2SafeCircle(o);
                    break;
                case NabelObjectiveKind.Anima2SafeLaser:
                    A2SafeLaser(o);
                    break;
            }
        }

        // ---- low 3 Cube_Normal ----
        // Atk3_Manager 109129079 POS 0 0 0 FIX RIGHT ARG (0, x, 560, 18): basic -> ActionNum 0 -> custom_00 (ON SET: bigcube_parring at (x, y, 0))
        void A2NormalManagerSpawn(int x)
        {
            var b = A2BossPx;
            var m = A2Spawn(NabelObjectiveKind.Anima2NormalManager, b.x, b.y, 0, 1, -1);
            m.Hp = x;
            m.MaxHp = 560;
            m.Variant = 18;
            A2Set(m, 1);
            var c = A2Spawn(NabelObjectiveKind.Anima2NormalBigCube, x, 560, 0, 1, -1);
            c.Hp = 18; // default direction = the manager's (RIGHT)
        }

        // custom_00: T1 EX 1700 x1 -> T2 (EX 100 x10 IMMEDIATE): cubeboom at (xpos, ypos), then xpos += 125, ypos -= 40; T3 > 5000 DESTROY
        void A2NormalManager(NabelObjective m)
        {
            int S = m.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1, k;
            int t2 = b + A2FirstFire(1700, true);

            if ((k = A2Fire(t2, 100, true, true, 10)) >= 0)
            {
                var o = A2Spawn(NabelObjectiveKind.Anima2NormalBoom, m.Hp + 125 * k, m.MaxHp - 40 * k, 0, m.Direction, -1);
                o.Variant = 0;
                A2Set(o, 1);
            } // basic: SET CUSTOM ROTATE o:rotate (ARG 0), custom 0
            if (A2Fire(b, 5000, false) >= 0)
            {
                m.Active = false;
            }
        }

        void A2NormalBigCube(NabelObjective c)
        {
            if (c.State == 1 && A2ObjMoveStep(c))
            {
                c.Active = false;
                Emit("Anima2NormalCubeEnd", c.Position, c.Id, -1);
                return;
            } // [NEXT BEHAVIOR] 3: End_04_02 + DESTROY
            int S = c.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (c.State == 0)
            {
                if (A2Fire(b, 1900, true) >= 0)
                {
                    A2Set(c, 1);
                }

                return;
            } // basic T1 EX 1900 -> Loop
            var cp = Anima2Px(c.Position);
            double a = c.Hp * A2DegToRad;
            float ex = cp.x + (float)(1250 * Math.Cos(a)), ey = cp.y - (float)(1250 * Math.Sin(a)); // getRotatePosX / Y (.., 1250)
            if (c.Required == 0)
            {
                c.Required = 1;
                A2ObjMove(c, A2W(ex, ey), 0, 800, true, A2ONext);
            } // T0 LIMIT 1 [FRAME] 0: [TIME] 800 ACCEL NEXT BEHAVIOR 3
            if (A2Fire(b, 5000, false) >= 0 || cp.x < -1000 || cp.x > 3000)
            {
                c.Active = false;
                Emit("Anima2NormalCubeEnd", c.Position, c.Id, -1);
                return;
            } // T2 / T3
            if (A2Fire(
                b,
                100,
                true,
                true) >= 0) // T5: WHICH ENEMY + IS IN RECT 2000 x 58 towards getRotatePos(.., 1250) -> APPEND HIT (etc 0 = antimatter.atk)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!A2InMap(p))
                    {
                        continue;
                    }

                    if (A2InRect(cp.x, cp.y, ex, ey, 2000, 58, Anima2Px(p.Position)))
                    {
                        A2Hit(p, Anima2NormalCubeBonus, Anima2NormalCubeHit, c.Id);
                    }
                }
            }
        }

        // cubeboom 109129080: custom_00 [FRAME] 17 (1020) -> custom_01 EX 3600 -> custom_02 (ON SET: CIRCLE DIAMETER 160 + DAMAGE ENABLE 1 -> APPEND HIT once)
        //  [FRAME] 5 (3240) -> DESTROY
        void A2NormalBoom(NabelObjective o)
        {
            int S = o.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (o.State == 1)
            {
                if (A2At(S, 1020))
                {
                    A2Set(o, 2);
                }

                return;
            }

            if (o.State == 2)
            {
                if (A2Fire(b, 3600, true) >= 0)
                {
                    A2Set(o, 3);
                    Emit("Anima2NormalBoom", o.Position, o.Id, -1);
                    var op = Anima2Px(o.Position);

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!A2DamageEnable(p))
                        {
                            continue;
                        }

                        if (A2Dist(op, Anima2Px(p.Position)) <= 80)
                        {
                            A2Hit(p, Anima2NormalBoomBonus, Anima2NormalBoomHit, o.Id);
                        }
                    }
                }

                return;
            }

            if (o.State == 3 && A2At(S, 3240))
            {
                o.Active = false;
            }
        }

        // ScreenAttack 109129109 type 1 on a player: POS TARGET 0 TARGET 0 TARGET target_height, FOLLOWING TARGET, FIX RIGHT, ARG (1, angle, time,
        //  move_x, move_y, seat)
        void A2NormalLineFollow(PlayerState p, int angle, int time, int mx, int my, int seat)
        {
            var q = Anima2Px(p.Position);
            A2NormalLine(q.x, q.y, A2Z(p) + A2PlayerHalfHeightPx, angle, time, 1, p.Id, mx, my, seat);
        }

        void A2NormalLine(float x, float y, float z, int angle, int time, int type, int owner, int mx, int my, int seat)
        {
            var l = A2Spawn(NabelObjectiveKind.Anima2NormalLine, x, y, z, 1, owner);
            l.Variant = angle;
            l.Required = time;
            l.Hp = type;
            l.MaxHp = seat;
            l.ArcHeight = owner >= 0 ? 0 : 1;

            if (type == 1)
            { // basic B1: ScreenGuided POS TARGET 0 TARGET 0 MAP 70, FIX RIGHT, ARG (id, move_x, move_y, seat), SCALE 0.7
                var g = A2Spawn(NabelObjectiveKind.Anima2NormalGuide, x, y, 70, 1, -1);
                g.Counter = l.Id;
                g.MaxHp = seat;
                var sp = A2SeatPlayer(seat);
                g.OwnerId = sp != null ? sp.Id : -1;
                float gy = my <= 260 ? 260 : my >= 560 ? 550 : my; // POS_CHECK
                A2ObjMove(g, A2W(mx, gy), 70, 180, false, A2OStop); // f0 [FRAME] 0 2 DEST (xpos, ypos, getZ) UNIFORM STOP MOVE UNABLE POS
                l.Counter = g.Id;
            }

            A2Set(l, 1); // custom 0 (Start)
        }

        // Cube_Kick 109128890: POS TARGET 0 0 0 (the boss), USE MY REVERSE DIRECTION, ARG (angle, time); basic ON SET TELEPORT, custom 0
        void A2KickLine(float x, float y, float z, int dir, int angle, int time)
        {
            var l = A2Spawn(NabelObjectiveKind.Anima2KickLine, x, y, z, dir, -1);
            l.Variant = angle;
            l.Required = time;
            l.ArcHeight = 1;

            if (angle == -60 || angle == 60)
            {
                l.Position = A2W(x, y - 100); // TELEPORT PARENT 0 PARENT -100 PARENT 0
            }
            else if (angle == 180)
            {
                l.Position = A2W(
                    x + (dir > 0 ? -50 : 50),
                    y); // TELEPORT PARENT -50: x - 50 facing right, + 50 facing left (ENGINE-Q7-MOVE 4)
            }

            A2Set(l, 1);
        }

        // the golden lines: Start [FRAME] 5 -> Loop (CHECK TIME o:time / o:time - 1200) -> End: f1 (1200) strike, f9 (1620) DESTROY
        void A2GoldLine(NabelObjective l)
        {
            bool normal = l.Kind == NabelObjectiveKind.Anima2NormalLine;

            if (l.ArcHeight == 0 && l.OwnerId >= 0)
            {
                var p = A2Player(l.OwnerId);

                if (p != null && !p.Departed)
                {
                    l.Position = p.Position;
                }
            } // FOLLOWING TARGET (x, y)
            int S = l.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (l.State == 1)
            {
                if (A2At(S, normal ? 480 : 300))
                {
                    A2Set(l, 2);
                }

                return;
            }

            if (l.State == 2)
            {
                if (A2Fire(b, normal ? (int)l.Required : (int)l.Required - 1200, false, false, 1) >= 0)
                {
                    A2Set(l, 3);
                    return;
                }

                if (normal && A2Fire(b, 100, false) >= 0)
                {
                    A2GoldFix(l); // T2
                }

                return;
            }

            if (l.State != 3)
            {
                return;
            }

            if (A2At(S, 1620))
            {
                l.Active = false;
                return;
            } // T1 f9 DESTROY
            if (A2At(S, 1200))
            { // T2 strike, T3 the line's ScreenGuided -> custom 3, T5 shake
                A2GoldStrike(l, normal ? 2 : 1, normal ? Anima2NormalLineHit : Anima2KickLineHit);

                if (normal && l.Counter > 0)
                {
                    var g = A2ById(l.Counter);

                    if (g != null && g.Kind == NabelObjectiveKind.Anima2NormalGuide)
                    {
                        A2Set(g, 4);
                    }
                }
            }

            if (normal && A2Fire(b, 100, false) >= 0)
            {
                A2GoldFix(l); // T6 (End also fixes)
            }
        }

        // T2 / T6: its ready ScreenGuided (IS ETC ACTION 0, parent_id) within [DISTANCE] 100 -> TELEPORT onto it (z + objectHeight / 2 = z), the
        //  cube -> custom 1, SET TRIGGER ENABLE OFF + REMOVE MOVE PARENT TARGET
        void A2GoldFix(NabelObjective l)
        {
            if (l.Hp != 1 || l.Counter <= 0 || l.ArcHeight != 0)
            {
                return; // type 1 only; fixed lines have T2 / T6 OFF
            }

            var g = A2ById(l.Counter);

            if (g == null || g.Kind != NabelObjectiveKind.Anima2NormalGuide || g.State != 1 || g.Required != 1)
            {
                return;
            }

            if (A2Dist(Anima2Px(l.Position), Anima2Px(g.Position)) > 100)
            {
                return;
            }

            l.Position = g.Position;
            l.StartHeight = g.StartHeight;
            l.ArcHeight = 1; // fixed: T2 / T6 OFF, REMOVE MOVE PARENT TARGET
            A2Set(g, 2);
            Emit("Anima2GoldLineFix", g.Position, g.Id, g.OwnerId >= 0 && g.OwnerId < Players.Count ? g.OwnerId : -1);
        }

        // WHICH ENEMY + IS DAMAGE ENABLE 3 + CHECK RECT INTERSECTION TO DAMAGEBOX 2000 x 2000 [ANGLE] o:angle [POS OFFSET] 0 0 -> APPEND HIT x hits;
        //  ON ATTACK SUCCESS: NOT IS CHARACTER PARRYING ACTIVE STATE -> ACTIVE STATUS BURST (event only)
        void A2GoldStrike(NabelObjective l, int hits, string tag)
        {
            Emit("Anima2GoldLineStrike", l.Position, l.Id, -1);
            var lp = Anima2Px(l.Position);
            float oy = lp.y - l.StartHeight;

            if (a2Boxes == null)
            {
                a2Boxes = new RaidDamageBoxes.Box[8];
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2DamageEnable(p))
                {
                    continue;
                }

                var q = Anima2Px(p.Position);
                float pz = A2Z(p);
                int n = PlayerDamageBoxes(p, a2Boxes);
                bool hit = false;

                for (int k = 0; k < n && !hit; k++)
                {
                    var bx = a2Boxes[k];
                    hit = ProtoSlashRules.ScreenRectHits(
                        lp.x,
                        oy,
                        l.Variant,
                        l.Direction,
                        2000,
                        2000,
                        q.x + bx.X + bx.W * .5f,
                        q.y - pz - bx.Z - bx.H * .5f,
                        bx.W * .5f,
                        bx.H * .5f);
                }

                if (!hit)
                {
                    continue;
                }

                for (int h = 0; h < hits; h++)
                {
                    A2Hit(p, Anima2GoldLineBonus, tag, l.Id);
                }

                if (!A2ParryActive(p))
                {
                    Emit("Anima2GoldLineBurst", p.Position, l.Id, p.Id);
                }
            }
        }

        // ScreenGuided 109129110: basic (move 180 ms) f3 -> custom_00 (ready = 1 when its seat's player is in the map), custom_01 [FRAME] 10 (600)
        //  -> custom_02, custom_03 [FRAME] 23 (1380) -> DESTROY
        void A2NormalGuide(NabelObjective g)
        {
            if (g.State == 0)
            {
                A2ObjMoveStep(g);
            }

            int S = g.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            if (g.State == 0)
            {
                if (A2At(S, 180))
                {
                    A2Set(g, 1);

                    if (A2SeatPlayer((int)g.MaxHp) != null)
                    {
                        g.Required = 1;
                    }
                }

                return;
            }

            if (g.State == 2)
            {
                if (A2At(S, 600))
                {
                    A2Set(g, 3);
                }

                return;
            }

            if (g.State == 4 && A2At(S, 1380))
            {
                g.Active = false;
            }
        }

        // ---- low 4 Cube_Kick: antimatter 109129111 ----
        void A2KickAnti(NabelObjective a)
        {
            if (a.State == 0)
            {
                A2ObjMoveStep(a);
            }

            int S = a.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (a.State == 0)
            {
                if (A2At(S, 600))
                {
                    A2Set(a, 1);
                }

                return;
            } // f10 -> custom_00 (warning circle 300 x scale)
            if (a.State != 2)
            {
                return;
            }

            if (A2Fire(b, 1500, false) >= 0)
            {
                a.Active = false;
                return;
            } // T2 > 1500 DESTROY
            if (a.Required == 0)
            { // T3 LIMIT 1: five anti cubes, ARG 180 - o:rotate + (-60, -30, 0, 30, 60)
                a.Required = 1;
                var ap = Anima2Px(a.Position);

                for (int k = -60; k <= 60; k += 30)
                {
                    var m = A2Spawn(NabelObjectiveKind.Anima2KickMini, ap.x, ap.y, a.StartHeight, a.Direction, -1);
                    m.Variant = 180 - a.Variant + k;
                }
            }
        }

        // custom_01 ON SET: boom effect + WHICH ENEMY [DISTANCE] <= 300 * scale * 0.5 + IS DAMAGE ENABLE 3 -> APPEND HIT (attack_4 antimatter.atk)
        void A2KickAntiBoom(NabelObjective a)
        {
            A2Set(a, 2);
            Emit("Anima2KickAntiBoom", a.Position, a.Id, -1);
            var ap = Anima2Px(a.Position);
            float r = 300f * a.Hp * .5f;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2DamageEnable(p))
                {
                    continue;
                }

                if (A2Dist(ap, Anima2Px(p.Position)) <= r)
                {
                    A2Hit(p, Anima2KickAntiBonus, Anima2KickAntiHit, a.Id);
                }
            }
        }

        // ---- low 5 Cube_Attack: antimatter 109129115 ----
        void A2AttackAnti(NabelObjective a)
        {
            if (a.State == 0)
            {
                A2ObjMoveStep(a);
            }

            int S = a.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (a.State == 0)
            {
                if (A2At(S, 600))
                {
                    A2Set(a, 1);
                }

                return;
            } // f10 -> custom_00 (warning 300 x scale, warning_time - 500 + 200)
            if (a.State != 2)
            {
                return;
            }

            if (A2Fire(b, 1500, false) >= 0)
            {
                a.Active = false;
                return;
            }

            if (a.Required == 0)
            {
                a.Required = 1;
                var ap = Anima2Px(a.Position);

                foreach (int ang in A2AttackMiniAngles)
                {
                    var m = A2Spawn(NabelObjectiveKind.Anima2AttackMini, ap.x, ap.y, a.StartHeight, a.Direction, -1);
                    m.Variant = ang;
                }
            } // T3 LIMIT 1
        }

        void A2AttackAntiBoom(NabelObjective a)
        { // custom_01 ON SET: [DISTANCE] <= 300 * scale * 0.5 (180) + DAMAGE ENABLE 3 (no ZPOS) -> APPEND HIT
            A2Set(a, 2);
            Emit("Anima2AttackAntiBoom", a.Position, a.Id, -1);
            var ap = Anima2Px(a.Position);
            float r = 300f * a.Hp * .5f;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2DamageEnable(p))
                {
                    continue;
                }

                if (A2Dist(ap, Anima2Px(p.Position)) <= r)
                {
                    A2Hit(p, Anima2AttackBonus, Anima2AttackAntiHit, a.Id);
                }
            }
        }

        // anticube 109129112 (attack_4: three hops out) / 109129116 (attack_6: three out, custom_00 three back, custom_01 LIMIT 1 DESTROY):
        //  LIMIT 1 -> warning at the landing + INTERPOLATION [TIME] T OFFSET (300 cos A, 300 sin A x 0.3, 100) PARABOLA USE MY DIRECTION BASE
        //  [ROTATION] 0 dir x 360 [IGNORE MOVABLE POS] NEXT BEHAVIOR n -> boom 109129113 at (x, y, 0) + the next hop; B3 boom + DESTROY / custom
        void A2Mini(NabelObjective o)
        {
            bool six = o.Kind == NabelObjectiveKind.Anima2AttackMini;
            int ms = six ? 1000 : 800;

            if (A2ObjMoveStep(o))
            {
                int n = o.Required;
                var op = Anima2Px(o.Position);
                A2CubeBoomSpawn(op.x, op.y, 1f, six && o.State == 1 && n == 3 ? 1 : 0); // custom_00 B3: boom ARG 1 1 (alpha)
                if (n < 3)
                {
                    o.Required = n + 1;
                    A2Hop(o, o.State == 0 ? 1 : -1, ms);
                }
                else if (!six)
                {
                    o.Active = false;
                }
                else if (o.State == 0)
                {
                    A2Set(o, 1);
                    o.Required = 0;
                }
                else
                {
                    A2Set(o, 2);
                }

                return;
            }

            int S = o.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            if (o.State == 2)
            {
                o.Active = false;
                return;
            } // custom_01 LIMIT 1 DESTROY
            if (o.Required == 0)
            {
                o.Required = 1;
                A2Hop(o, o.State == 0 ? 1 : -1, ms);
            }
        }

        void A2Hop(NabelObjective o, int sign, int ms)
        {
            double a = o.Variant * A2DegToRad;
            float ox = (float)(300 * Math.Cos(a)) * sign, oy = (float)(300 * Math.Sin(a) * 0.3) * sign;
            var op = Anima2Px(o.Position);

            if (o.Direction < 0)
            {
                ox = -ox;
            }

            A2ObjMove(o, A2W(op.x + ox, op.y + oy), o.StartHeight + 100, ms, false, A2OParabola | A2ONext | A2OIgnore);
        }

        // boom 109129113 POS TARGET 0 TARGET 0 MAP 0, ARG (scale, alpha): next update T1 / T2: DAMAGE ENABLE 3 + [DISTANCE] <= 150 x scale + [ZPOS]
        //  <= 100 -> APPEND HIT (cubeboom antimatter.atk), once; > 3000 DESTROY
        NabelObjective A2CubeBoomSpawn(float x, float y, float scale, int alpha)
        {
            var o = A2Spawn(NabelObjectiveKind.Anima2CubeBoom, x, y, 0, 1, -1);
            o.Hp = scale;
            o.Variant = alpha;
            return o;
        }

        void A2CubeBoom(NabelObjective o)
        {
            int S = o.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            if (o.Counter == 0)
            {
                o.Counter = 1;
                Emit("Anima2CubeBoom", o.Position, o.Id, -1);
                var op = Anima2Px(o.Position);
                float r = 150f * o.Hp;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!A2DamageEnable(p) || A2Z(p) > 100)
                    {
                        continue;
                    }

                    if (A2Dist(op, Anima2Px(p.Position)) <= r)
                    {
                        A2Hit(p, Anima2CubeBoomBonus, Anima2CubeBoomHit, o.Id);
                    }
                }
            }

            if (A2Fire(S + 1, 3000, false) >= 0)
            {
                o.Active = false;
            }
        }

        // bigcube 109128881: FOLLOWING TARGET 1 1 0 until > follow_time (REMOVE MOVE PARENT); >= delay_time x1: SET CUSTOM ACTION 0 (ON SET:
        //  [TIME] 500 OFFSET 0 0 -getZ() UNIFORM NEXT BEHAVIOR 1) then TELEPORT MAP 1000 (data order, CA10); NEXT BEHAVIOR 1: boom ARG 2.0 +
        //  custom_01: LIMIT 1 -> T1 > 4000 DESTROY, T2 EX 400 x10 IMMEDIATE: [DISTANCE] <= 300 + DAMAGE ENABLE 3 + [ZPOS] <= 100 -> APPEND HIT
        void A2AttackBig(NabelObjective c)
        {
            if (c.State == 0 && c.Counter == 0)
            {
                var p = A2Player(c.OwnerId);

                if (p != null && !p.Departed)
                {
                    c.Position = p.Position;
                }
            }

            if (c.State == 1 && A2ObjMoveStep(c))
            {
                var cp = Anima2Px(c.Position);
                A2CubeBoomSpawn(cp.x, cp.y, 2f, 0);
                A2Set(c, 2);
                Emit("Anima2AttackBigLand", c.Position, c.Id, -1);
                return;
            }

            int S = c.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (c.State == 0)
            {
                if (c.Counter == 0 && A2Fire(b, (int)c.MaxHp, false) >= 0)
                {
                    c.Counter = 1;
                    Emit("Anima2AttackBigStop", c.Position, c.Id, -1);
                }

                if (A2Fire(b, (int)c.Hp, true, false, 1) >= 0)
                {
                    A2Set(c, 1);
                    A2ObjMove(c, c.Position, c.StartHeight - c.StartHeight, 500, false, A2ONext);
                    c.StartHeight = 1000f;
                }

                return;
            }

            if (c.State != 2)
            {
                return;
            }

            if (A2Fire(b, 4000, false) >= 0)
            {
                c.Active = false;
                return;
            }

            if (A2Fire(b, 400, true, true, 10) >= 0)
            {
                var cp = Anima2Px(c.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!A2DamageEnable(p) || A2Z(p) > 100)
                    {
                        continue;
                    }

                    if (A2Dist(cp, Anima2Px(p.Position)) <= 300)
                    {
                        A2Hit(p, Anima2AttackBonus, Anima2AttackFieldHit, c.Id);
                    }
                }
            }
        }

        // ---- low 6 Safe_Zone ----
        // safe_warning 109128893: x follows P1 (FOLLOWING TARGET 1 0 0), y 400; basic T1 every pass while it has a move parent: Offset = parent -
        //  self, B_Scale = clamp(B_Scale - 2.66376, 200, 600); custom_00 = REMOVE MOVE PARENT (Counter 1)
        void A2SafeWarn(NabelObjective w)
        {
            var p = w.Counter == 0 ? A2Player(w.OwnerId) : null;

            if (p != null && !p.Departed)
            {
                var q = Anima2Px(p.Position);
                w.Position = A2W(q.x, Anima2Px(w.Position).y);
            }

            if (TickIndex <= w.StateStartTick || w.State != 0 || p == null)
            {
                return;
            }

            var wp = Anima2Px(w.Position);
            var pp = Anima2Px(p.Position);
            w.TrackingOffset = new Vector2(pp.x - wp.x, pp.y - wp.y);
            w.Hp = Math.Max(200f, Math.Min(600f, w.Hp - 2.66376f));
        }

        // circle_warning 109128894: x, y follow P1; basic T1 CHECK TIME 10: C_Scale = clamp(C_Scale - 0.0133188, 1, 3), T2 > 4500 REMOVE MOVE PARENT;
        //  custom_00: T1 EX 50 x30 IMMEDIATE Current_Size += 170 (ring generators), T2 LIMIT 1 > 500 -> T3 ON, T3 > 300: [DISTANCE] >= 200 +
        //  DAMAGE ENABLE 1 + [ZPOS] <= 100 -> APPEND HIT (attack_11 antimatter.atk)
        void A2SafeCircle(NabelObjective c)
        {
            if (c.Counter == 0)
            {
                var p = A2Player(c.OwnerId);

                if (p != null && !p.Departed)
                {
                    c.Position = p.Position;
                }
            }

            int S = c.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1, k;

            if (c.State == 0)
            {
                if (A2Fire(b, 10, false) >= 0)
                {
                    c.Hp = Math.Max(1f, Math.Min(3f, c.Hp - 0.0133188f));
                }

                if (c.Counter == 0 && A2Fire(b, 4500, false) >= 0)
                {
                    c.Counter = 1;
                }

                return;
            }

            if ((k = A2Fire(b, 50, true, true, 30)) >= 0)
            {
                c.Variant = 500 + 170 * (k + 1);
            }

            if (c.Required == 0 && A2Fire(b, 500, false, false, 1) >= 0)
            {
                c.Required = TickIndex; // T3 ON: its base = this pass
            }

            if (c.Required > 0 && A2Fire(c.Required, 300, false) >= 0)
            {
                var cp = Anima2Px(c.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!A2DamageEnable(p) || A2Z(p) > 100)
                    {
                        continue;
                    }

                    if (A2Dist(cp, Anima2Px(p.Position)) >= 200)
                    {
                        A2Hit(p, Anima2SafeBonus, Anima2SafeCircleHit, c.Id);
                    }
                }
            }
        }

        // laser_warning 109128895 at P2 (FOLLOWING TARGET 0 1 0), ARG 5000 150: basic ON SET: the circle on the right half -> RIGHT, x 100, else LEFT,
        //  x 1500 (TELEPORT MAP x TARGET 0 MAP 0), custom 0
        void A2SafeLaserSpawn(PlayerState t)
        {
            var q = Anima2Px(t.Position);
            var l = A2Spawn(NabelObjectiveKind.Anima2SafeLaser, q.x, q.y, 0, 1, t.Id);
            l.Hp = 150;
            var c = A2Find(NabelObjectiveKind.Anima2SafeCircle);

            if (c == null)
            {
                return; // no circle: stays in basic
            }

            bool right = Anima2Px(c.Position).x >= 760f;
            l.Direction = right ? 1 : -1;
            l.Position = A2W(right ? 100 : 1500, q.y);
            l.StartHeight = 0;
            A2Set(l, 1);
        }

        void A2SafeLaser(NabelObjective l)
        {
            if (l.Counter == 0)
            {
                var p = A2Player(l.OwnerId);

                if (p != null && !p.Departed)
                {
                    var lp = Anima2Px(l.Position);
                    l.Position = A2W(lp.x, Anima2Px(p.Position).y);
                }
            }

            int S = l.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (l.State == 1)
            {
                if (l.Counter == 0 && A2Fire(b, 2000, false) >= 0)
                {
                    l.Counter = 1;
                    Emit("Anima2SafeLaserFix", l.Position, l.Id, -1);
                }

                return;
            } // custom_00 T2 > 2000 REMOVE MOVE PARENT
            if (l.State != 3)
            {
                return;
            }

            if (A2Fire(b, 2500, true) >= 0)
            {
                l.Active = false;
                return;
            } // T2 EX 2500 DESTROY
            if (A2Fire(b, 100, true, true) >= 0)
            { // T1 EX 100 IMMEDIATE: [DISTANCE Y] <= o:attack_y * 0.5 + DAMAGE ENABLE 1 -> APPEND HIT
                float ly = Anima2Px(l.Position).y, half = l.Hp * .5f;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!A2DamageEnable(p))
                    {
                        continue;
                    }

                    if ((int)Math.Abs(Anima2Px(p.Position).y - ly) <= half)
                    {
                        A2Hit(p, Anima2SafeBonus, Anima2SafeLaserHit, l.Id);
                    }
                }
            }
        }
    }
}
