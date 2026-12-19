#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 STAGE 3 -- the moon-stone objects (Research/ergon-extreme-20261211/sec-B §1.7, sec-C §5, P1-SPEC §H;
    //  notes stage3/STAGE3.md). Rows of the same int[] ErgonObj table as stage 1 / 2 (the Ergon counterpart of BakalObjLive / NabelObjectives:
    //  one compact row per passive object or summoned monster, packed by the snapshot, Clone deep copy, DawnRaidTransport copy).
    //   groundcrashrock 109119047  Basic 600 600 80 120 900 80 (f1 600 warning CIRCLE 900 TIME 1700 POST 200, f4 1400 Loop = waits)
    //   crashrock 109119046        Basic 2090 (f7 1990 Throw), Throw end.ani 570 (f2-5 200..510 QUINT IN, f7 520 lands), Explosion 50 x 17 + 330
    //   energyexplosion 109119051  PARABOLA 0..1200 to (lr(150,1300), lr(150,550)), Warning 1500 (f29 1450 -> Explosion), Explosion 20 x 50
    //   emblempillar 109119044     Basic 320 1430 100 (f1 320 SUMMON 109016955, f2 1750 Loop), Damage 50 x 5 80 (f5 250 -> Loop_Dimmed),
    //                              End 50 50 80 1380 100 (f4 1560), Explosion 500 1000 50 130 350 50 1360 (f3-4 1550..2030, f6 2080 DESTROY)
    //   ergon_hiddengimmick 109016955  Incoming 2500, Last 80 x 3 (f2 160 -> Last_Explosion), Last_Explosion 50 50 150 200 50 50 260 x 3 80 (f9 1330)
    //   emblemfinder_extreme 109119075  Basic RangeStart 180 60 80 (f1 180 radar gauge, f2 240 Loop), End 1536 80 (f1 1536 DESTROY)
    //   emblempillardirect 109123389  Direct 320 1250 100 (f2 1570 Loop_Direct), Explosion_Direct as Explosion (f3-4, RESET 150, f6 DESTROY)
    //   wildcannoncrashrock 109119077  Basic 1200 80 120 1000 (f3 1400 Loop), meetpoint CrushBigRock_1.ani f10 960 -> Throw 1500 + 1000
    //   targetingcrashrock 109119070  Base 1300 500 500 1200 (f1 1300 stops following, f2 1800 crashrock, f3 2300 Start 150 80 120 1000 80)
    //  PROJECT RULES / readings (flagged in STAGE3.md):
    //   - SUPER DAMAGE push (velocity v, 150 ms) = the player moved v x 0.15 map px away from the object at once (the sim has no forced-move
    //     state; SIT is not modelled); IMPROVED INVINCIBLE n ms = PlayerState.Invulnerable;
    //   - "state 0 or 14 / damage enable / damagebox" = alive and in the boss room (ErgonCanHit), the stage-1 reading;
    //   - the pillar's 30 s TARGET CASTING runs from the first Loop and is not restarted when Loop_Dimmed returns to Loop (T2's 30500 backs it);
    //   - APPEND HIT with a RESET period hits once per player per period inside the frame window (pillar Explosion 300 ms -> 1550 / 1850,
    //     Explosion_Direct 150 ms -> 1550 / 1700 / 1850 / 2000); the ATTACK BOX part of the same frames is the first of those hits;
    //   - wildcannoncrashrock Throw SPLINE: a quadratic path through the guide (-d / 2, d / 2 x dir) to (-d, 0), then CIRC IN +2d;
    //   - a crashrock whose target is gone explodes where it is (no data for that case).
    //  Not built (listed): ergonclone at crashrock f5 and the meetpoint's clone body (display), stackobject 109119072, successball 109119048
    //  (no creator in the data), hiddenemblembottom 109119041 floor mark and emblemfinderstencil 109119074 (stencil mask), the .atk reactions.
    public static partial class ErgonObjRules
    {
        public const int GroundCrash = 18, CrashRock = 19, EnergyExp = 20, Pillar = 21, Hidden = 22, Finder = 23, PillarDirect = 24,
            CannonCrash = 25, TargetCrash = 26,
            StraightCrash = 27, FallingCrash = 28, FloorZone = 29; // MP4 rocks / the MP1_3 floor rings (RaidSimulation.ErgonMains.cs)
        // pillar states (= emblempillar etc index; 10 = Basic)
        public const int PLoop = 0, PEnd = 1, PExplosion = 2, PDestroy = 4, PWaitEnd = 5, PDamage = 6, PDimmed = 7, PNoCast = 8, PBasic = 10;
        // hidden gimmick states (= its etc index; 9 = Stay)
        public const int HIncoming = 1, HLast = 2, HLastExp = 3, HStay = 9;
        // finder states (0 = Basic / Loop, 1 End, 2 Destroy, 3 DamageDestroy)
        public const int FLive = 0, FEnd = 1, FDestroy = 2, FDamageDestroy = 3;
        // crash rock states
        public const int CBasic = 0, CThrow = 1, CExplosion = 2;
        public const float BonusCrashRock = 350, BonusWildCrash = 150, BonusTargetCrash = 300, BonusEnergyExp = 300, BonusPillar = 3000;
        public const int PillarCastMs = 30000, FinderTimerMs = 10000, FinderGaugeExtraMs = 1116, CrashLandMs = 2510;
    }

    public partial class RaidSimulation
    {
        PlayerState ErgonPlayer(int id)
        {
            foreach (var p in Players)
            {
                if (p.Id == id)
                {
                    return p;
                }
            }

            return null;
        }

        int Ef(int i, int f) => ErgonObj[i * ErgonObjRules.Stride + f];

        void EfSet(int i, int f, int value) => ErgonObj[i * ErgonObjRules.Stride + f] = value;

        void EpSet(int i, int p, float value) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.P0 + p] = (int)Math.Round(value * 100);

        void ErgonMoveRow(int i, float x, float y)
        {
            EfSet(i, ErgonObjRules.X8, (int)Math.Round(x * 8));
            EfSet(i, ErgonObjRules.Y8, (int)Math.Round(y * 8));
        }

        void ErgonRowState(int i, int field, int state)
        {
            EfSet(i, field, state);
            EfSet(i, ErgonObjRules.Aux, TickIndex);
        }

        double ErgonRowStateMs(int i) => (TickIndex - Ef(i, ErgonObjRules.Aux)) * 1000.0 / 60.0;

        // ms since the row's state started, on this tick and the previous tick
        bool ErgonRowAt(int i, double at)
        {
            double s = ErgonRowStateMs(i);
            return s >= at && s - 1000.0 / 60.0 < at;
        }

        // SUPER DAMAGE push away from (x, y) (PROJECT RULE in the header) + IMPROVED INVINCIBLE
        void ErgonPushPlayer(PlayerState p, float x, float y, float velocity, float invincibleMs)
        {
            // Match the stone's 1/8 px grid before normalizing. Otherwise
            // consecutive pushbacks amplify tiny Mono/CoreCLR movement drift.
            var feet = ErgonPx(p.Position);
            var q = new Vector2((float)Math.Round(feet.x * 8) / 8f, (float)Math.Round(feet.y * 8) / 8f);
            float dx = q.x - x, dy = (q.y - y) / ErgonRules.Rate, l = (float)Math.Sqrt(dx * dx + dy * dy);

            if (l < .001f)
            {
                dx = 1;
                dy = 0;
                l = 1;
            }

            float s = velocity * .15f;
            p.Position = ErgonMove(p.Position, ErgonAt(q.x + dx / l * s, q.y + dy / l * s * ErgonRules.Rate));
            p.Invulnerable = Math.Max(p.Invulnerable, invincibleMs / 1000f);
        }

        // ---- counts read by the Proc / the acts / the client ----
        // emblempillar rows in `state` (-1 = any)
        public int ErgonPillarCount(int state)
        {
            int n = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.Pillar && (state < 0 || Ef(i, ErgonObjRules.Cur) == state))
                {
                    n++;
                }
            }

            return n;
        }

        int ErgonHiddenOf(int msi, int type)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.Hidden && (int)ErgonObjP(i, 1) == msi && (type < 0 || (int)ErgonObjP(i, 0) == type))
                {
                    return i;
                }
            }

            return -1;
        }

        // the live (not ending) finder row of player id, optionally with moon_stone_index msi
        public int ErgonFinderOf(int playerId, int msi = -1)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.Finder && Ef(i, ErgonObjRules.Aux2) == playerId + 1 && Ef(i, ErgonObjRules.Cur) == ErgonObjRules.FLive
                    && (msi < 0 || (int)ErgonObjP(i, 1) == msi))
                {
                    return i;
                }
            }

            return -1;
        }

        bool ErgonAnyMainRunning => ErgonAiVar[ErgonRules.VMp1State] > 0 || ErgonAiVar[ErgonRules.VMp3State] > 0 || ErgonAiVar[ErgonRules.VMp4State] > 0;

        // ---------------- spawns ----------------
        // groundcrashrock (warning, type, moon_stone_index, is_main); f0 crashrock at the boss TARGET (rr(-300, 300), 0, z 450)
        int ErgonSpawnGroundCrash(float x, float y, int warning, int type, int msi, int isMain)
        {
            int i = ErgonSpawn(ErgonObjRules.GroundCrash, x, y, 1, warning, type, msi, isMain);
            var s = ErgonBossPx;
            ErgonSpawnCrashRock(s.x + ErRr(-300, 300), s.y, 0, type, msi, isMain, 0);
            return i;
        }

        int ErgonSpawnCrashRock(float x, float y, int warning, int type, int msi, int isMain, int isCenter)
        {
            int i = ErgonSpawn(ErgonObjRules.CrashRock, x, y, 1, warning, type, msi, isMain, isCenter);

            if (i >= 0)
            {
                ErgonRowState(i, ErgonObjRules.Aux2, ErgonObjRules.CBasic);
                EfSet(i, ErgonObjRules.Aux, TickIndex);
            }

            return i;
        }

        // the explosion shared by crashrock / wildcannoncrashrock: SPHERE r400 (x 400, y 116, z 400), energyexplosion x 7, emblempillar,
        //  is_main -> wildcannonbigrock x 3 (ARG 1 / 0 / 2 = is_to_target; o:position stays 1)
        void ErgonMoonStoneExplode(int i, float x, float y, int type, int msi, int isCenter, int isMain)
        {
            ErgonRowState(i, ErgonObjRules.Aux2, ErgonObjRules.CExplosion);
            EfSet(i, ErgonObjRules.Aux, TickIndex);
            ErgonMoveRow(i, x, y);

            for (int k = 0; k < 7; k++)
            {
                ErgonSpawn(ErgonObjRules.EnergyExp, x, y, 1, ErLr(150, 1300), ErLr(150, 550), ErLr(150, 200), x, y);
            }

            ErgonSpawnPillar(x, y, type, msi, isCenter);

            if (isMain == 1)
            {
                ErgonSpawnCannonAim(1);
                ErgonSpawnCannonAim(0);
                ErgonSpawnCannonAim(2);
            }
        }

        // wildcannonbigrock: o:position = 1 always (no ARG reaches it); is_to_target 2 aims at a random player, else the far wall
        void ErgonSpawnCannonAim(int isToTarget)
        {
            ErgonSpawnCannon(1);

            if (isToTarget > 1)
            {
                var t = ErgonPlayer(ErgonRandomSeat());

                for (int i = ErgonObjRules.Cap - 1; i >= 0; i--)
                {
                    if (ErgonObjKind(i) == ErgonObjRules.Cannon && Ef(i, ErgonObjRules.Born) == TickIndex)
                    {
                        if (t != null)
                        {
                            var q = ErgonPx(t.Position);
                            EpSet(i, 2, q.x);
                            EpSet(i, 3, q.y);
                        }

                        break;
                    }
                }
            }
        }

        // emblempillar (type, moon_stone_index, is_center)
        int ErgonSpawnPillar(float x, float y, int type, int msi, int isCenter)
        {
            int i = ErgonSpawn(ErgonObjRules.Pillar, x, y, 1, type, msi, isCenter);

            if (i >= 0)
            {
                if (type == 1)
                {
                    EpSet(i, 0, ErLr(1, 4) - 1); // action_index legacyRandom(1, 4): 1 leaf -> type 0, 2 wind -> 1, 3 ergon -> 2 (NEXT_TYPE)
                }

                ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.PBasic);
            }

            return i;
        }

        // emblempillardirect (MP1_4 / MP3_5 f6-8)
        int ErgonSpawnPillarDirect(float x, float y)
        {
            int i = ErgonSpawn(ErgonObjRules.PillarDirect, x, y, 1);

            if (i >= 0)
            {
                ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.PBasic);
            }

            return i;
        }

        void ErgonPillarSetState(int i, int state)
        {
            if (state == ErgonObjRules.PEnd || state == ErgonObjRules.PDestroy || state == ErgonObjRules.PWaitEnd || state == ErgonObjRules.PNoCast)
            {
                EfSet(i, ErgonObjRules.Flags, Ef(i, ErgonObjRules.Flags) | 4); // TARGET CASTING CANCEL
            }

            if (state == ErgonObjRules.PLoop && Ef(i, ErgonObjRules.Cnt) == 0)
            {
                EfSet(i, ErgonObjRules.Cnt, TickIndex); // the 30 s casting start (header reading)
            }

            if (state == ErgonObjRules.PExplosion)
            {
                EfSet(i, ErgonObjRules.Hit, 0);
                EfSet(i, ErgonObjRules.Flags, Ef(i, ErgonObjRules.Flags) | 4);
            }

            ErgonRowState(i, ErgonObjRules.Cur, state);
        }

        // ---------------- per tick (called from UpdateErgonObjects' default) ----------------
        bool ErgonObjStep3(int i, int k, double ms, double pms, float x, float y)
        {
            switch (k)
            {
                case ErgonObjRules.GroundCrash:
                    if (ms >= 15000)
                    {
                        ErgonKill(i); // safety: its crashrock always lands at 2510
                    }

                    return true;
                case ErgonObjRules.CrashRock: ErgonCrashRockStep(i, x, y); return true;
                case ErgonObjRules.EnergyExp: ErgonEnergyExpStep(i, ms, pms); return true;
                case ErgonObjRules.Pillar: ErgonPillarStep(i, x, y); return true;
                case ErgonObjRules.Hidden: ErgonHiddenStep(i, x, y); return true;
                case ErgonObjRules.Finder: ErgonFinderStep(i); return true;
                case ErgonObjRules.PillarDirect: ErgonPillarDirectStep(i); return true;
                case ErgonObjRules.CannonCrash: ErgonCannonCrashStep(i, ms, pms); return true;
                case ErgonObjRules.TargetCrash: ErgonTargetCrashStep(i, ms, pms); return true;
                case ErgonObjRules.StraightCrash: ErgonStraightCrashStep(i); return true;
                case ErgonObjRules.FallingCrash: ErgonFallingCrashStep(i, ms, pms); return true;
                case ErgonObjRules.FloorZone: ErgonFloorZoneStep(i, ms); return true;
                default: return ErgonObjStep4(i, k, ms, pms, x, y); // p1done kinds 30-36 (RaidSimulation.ErgonField.cs)
            }
        }

        // crashrock: Basic 1990 -> Throw (nearest groundcrashrock / targetingcrashrock with warning 1, same type and index) -> lands 520 ->
        //  DESTROY the target, Explosion SPHERE r400 f0-2 (0..150), f17 850 DESTROY
        void ErgonCrashRockStep(int i, float x, float y)
        {
            int state = Ef(i, ErgonObjRules.Aux2);
            double s = ErgonRowStateMs(i);

            if (state == ErgonObjRules.CBasic && s >= 1990)
            {
                int best = -1;
                float bd = float.MaxValue;

                for (int j = 0; j < ErgonObjRules.Cap; j++)
                {
                    int kj = ErgonObjKind(j);

                    if ((kj == ErgonObjRules.GroundCrash || kj == ErgonObjRules.TargetCrash || kj == ErgonObjRules.FallingCrash) && (int)ErgonObjP(j, 0) >= 1
                        && (int)ErgonObjP(j, 1) == (int)ErgonObjP(i, 1) && (int)ErgonObjP(j, 2) == (int)ErgonObjP(i, 2))
                    {
                        float d = ErgonEngineDistance(ErgonObjX(j) - x, ErgonObjY(j) - y);

                        if (d < bd)
                        {
                            bd = d;
                            best = j;
                        }
                    }
                }

                EfSet(i, ErgonObjRules.Cur, best + 1);
                EpSet(i, 5, x);
                EpSet(i, 6, y);
                EpSet(i, 7, best >= 0 ? ErgonObjX(best) : x);
                EpSet(i, 8, best >= 0 ? ErgonObjY(best) : y);
                ErgonRowState(i, ErgonObjRules.Aux2, ErgonObjRules.CThrow);
                return;
            }

            if (state == ErgonObjRules.CThrow)
            {
                double u = Math.Min(1, Math.Max(0, (s - 200) / 310.0)), q = Math.Pow(u, 5); // f2-5 QUINT IN (200 .. 510)
                float fx = ErgonObjP(i, 5), fy = ErgonObjP(i, 6), tx = ErgonObjP(i, 7), ty = ErgonObjP(i, 8);
                ErgonMoveRow(i, (float)(fx + (tx - fx) * q), (float)(fy + (ty - fy) * q));

                if (s >= 520)
                {
                    int target = Ef(i, ErgonObjRules.Cur) - 1;

                    if (target >= 0 && (ErgonObjKind(target) == ErgonObjRules.GroundCrash || ErgonObjKind(target) == ErgonObjRules.TargetCrash
                        || ErgonObjKind(target) == ErgonObjRules.FallingCrash))
                    {
                        ErgonKill(target);
                    }

                    ErgonMoonStoneExplode(i, tx, ty, (int)ErgonObjP(i, 1), (int)ErgonObjP(i, 2), (int)ErgonObjP(i, 4), (int)ErgonObjP(i, 3));
                }

                return;
            }

            if (state == ErgonObjRules.CExplosion)
            {
                if (s <= 150)
                {
                    ErgonSphereHits(i, x, y, 400, 116, 400, ErgonObjRules.BonusCrashRock, "ErgonCrashRock");
                }

                if (s >= 850)
                {
                    ErgonKill(i);
                }
            }
        }

        // ATTACK SPHERE [-r, -ry, -rz, 2r, 2ry, 2rz] around (x, y): the ellipsoid foot test (once per player per row)
        void ErgonSphereHits(int i, float x, float y, float rx, float ry, float rz, float bonus, string tag)
        {
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                float dx = (q.x - x) / rx, dy = (q.y - y) / ry, dz = ErgonPz(p) / rz;

                if (dx * dx + dy * dy + dz * dz <= 1)
                {
                    ErgonObjHit(i, p, bonus, tag);
                }
            }
        }

        // energyexplosion: 0..1200 parabola to (P0, P1) apex P2 (start P3, P4); Warning 1200..2650; Explosion CIRCLE [-89, -25, 0, 177, 50, 180]
        //  f0-2 (2650..2800); DESTROY at the end of the Explosion ANI (3650)
        public Vector2 ErgonEnergyExpAt(int i, double ms)
        {
            double u = Math.Min(1, ms / 1200.0);
            return new Vector2((float)(ErgonObjP(i, 3) + (ErgonObjP(i, 0) - ErgonObjP(i, 3)) * u), (float)(ErgonObjP(i, 4) + (ErgonObjP(i, 1) - ErgonObjP(i, 4)) * u));
        }

        public static float ErgonEnergyExpHeight(float apex, double ms) => ms >= 1200 ? 0 : (float)(apex * 4 * (ms / 1200.0) * (1 - ms / 1200.0));

        void ErgonEnergyExpStep(int i, double ms, double pms)
        {
            if (pms < 1200 && ms >= 1200)
            {
                ErgonMoveRow(i, ErgonObjP(i, 0), ErgonObjP(i, 1));
            }

            if (ms >= 2650 && ms <= 2800)
            {
                float x = ErgonObjP(i, 0), y = ErgonObjP(i, 1);

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) > 180)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    float dx = (q.x - x) / 88.5f, dy = (q.y - y) / 25f;

                    if (dx * dx + dy * dy <= 1)
                    {
                        ErgonObjHit(i, p, ErgonObjRules.BonusEnergyExp, "ErgonEnergyExp");
                    }
                }
            }

            if (ms >= 3650)
            {
                ErgonKill(i);
            }
        }

        // emblempillar (sec-C 5.3 / sec-D D6)
        void ErgonPillarStep(int i, float x, float y)
        {
            int state = Ef(i, ErgonObjRules.Cur), type = (int)ErgonObjP(i, 0), msi = (int)ErgonObjP(i, 1);
            double s = ErgonRowStateMs(i);
            bool every200 = (TickIndex - Ef(i, ErgonObjRules.Aux)) % 12 == 0;

            switch (state)
            {
                case ErgonObjRules.PBasic:
                    if (ErgonRowAt(i, 320))
                    {
                        float hx, hy; // f1 SUMMON MONSTER 109016955 ARG (type, index) (boss 918 table)

                        if ((int)ErgonObjP(i, 2) == 1)
                        {
                            hx = ErLr(500, 900);
                            hy = ErLr(250, 400);
                        }
                        else
                        {
                            hx = ErgonPillarSummonX[ErLr(0, 5)];
                            hy = ErLr(150, 500);
                        }

                        int h = ErgonSpawn(ErgonObjRules.Hidden, hx, hy, 1, type, msi);

                        if (h >= 0)
                        {
                            ErgonRowState(h, ErgonObjRules.Cur, ErgonObjRules.HIncoming);
                        }
                    }

                    if (s >= 1750)
                    {
                        ErgonPillarSetState(i, ErgonObjRules.PLoop);
                    }

                    return;
                case ErgonObjRules.PLoop:
                case ErgonObjRules.PDimmed:
                case ErgonObjRules.PNoCast:
                {
                    // T0 (200 ms): the paired monster is gone or in Last / Last_Explosion (type_1 == -1 for every type-1 pillar) -> End
                    int h = ErgonHiddenOf(msi, type);

                    if (every200 && (h < 0 || Ef(h, ErgonObjRules.Cur) == ErgonObjRules.HLast || Ef(h, ErgonObjRules.Cur) == ErgonObjRules.HLastExp))
                    {
                        ErgonPillarSetState(i, ErgonObjRules.PEnd);
                        return;
                    }

                    // TARGET CASTING 30000 -> NEXT BEHAVIOR Explosion (T2 30500 is the backup)
                    if (state != ErgonObjRules.PNoCast && Ef(i, ErgonObjRules.Cnt) != 0 && TickIndex - Ef(i, ErgonObjRules.Cnt) >= ErgonMsTicks(ErgonObjRules.PillarCastMs))
                    {
                        ErgonPillarSetState(i, ErgonObjRules.PExplosion);
                        ErgonPillarExplodeStart(type);
                        return;
                    }

                    // PROJECT RULE: sample contact every simulation step. At 200 ms a player
                    // can traverse the whole narrow depth of a pillar between samples.
                    if (state == ErgonObjRules.PLoop)
                    {
                        ErgonPillarMark(i, x, y, msi);
                    }
                    else if (state == ErgonObjRules.PDimmed && (TickIndex - Ef(i, ErgonObjRules.Aux)) % 30 == 0) // T0 500 IMMEDIATE
                    {
                        var p = ErgonPlayer(Ef(i, ErgonObjRules.Aux2) - 1);

                        if (p == null || !ErgonCanHit(p) || ErgonFinderOf(p.Id) < 0 || ErgonFinderAnyOf(msi) < 0)
                        {
                            EfSet(i, ErgonObjRules.Aux2, 0);
                            ErgonPillarSetState(i, ErgonObjRules.PLoop);
                        }
                    }

                    return;
                }
                case ErgonObjRules.PDamage:
                    if (s >= 250)
                    {
                        ErgonPillarSetState(i, ErgonObjRules.PDimmed);
                    }

                    return;
                case ErgonObjRules.PEnd:
                    if (s >= 1560)
                    {
                        if (ErgonAnyMainRunning)
                        {
                            ErgonPillarSetState(i, ErgonObjRules.PWaitEnd); // f4: a main pattern state > 0 -> Wait_End (the Proc counts it)
                        }
                        else
                        {
                            ErgonKill(i);
                        }
                    }

                    return;
                case ErgonObjRules.PWaitEnd:
                    if (ErgonIdle && !ErgonInRecovery)
                    {
                        ErgonKill(i); // the boss IS TARGET STATE 0
                    }

                    return;
                case ErgonObjRules.PDestroy:
                    if (s >= 1560)
                    {
                        ErgonKill(i);
                    }

                    return;
                case ErgonObjRules.PExplosion:
                    if (s >= 1550 && s < 2030)
                    {
                        int period = (int)((s - 1550) / 300); // APPEND HIT, RESET every 300 ms (header)

                        if (period != Ef(i, ErgonObjRules.Aux2))
                        {
                            EfSet(i, ErgonObjRules.Aux2, period);
                            EfSet(i, ErgonObjRules.Hit, 0);
                        }

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p))
                            {
                                ErgonObjHit(i, p, ErgonObjRules.BonusPillar, "ErgonPillarExplosion"); // ATK -1500 -1500 0 3000 3000 1500: the whole map
                            }
                        }
                    }

                    if (s >= 2080)
                    {
                        ErgonKill(i);
                    }

                    return;
            }
        }

        static readonly int[] ErgonPillarSummonX = { 200, 400, 650, 900, 1400 }; // randomSelect(200, 400, 650, 900, 1400)

        // Explosion f0: same-type 109016955 / 109119041 DESTROY (FILTER o:type == t:type only, data), main states 1 -> 2
        void ErgonPillarExplodeStart(int type)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.Hidden && (int)ErgonObjP(j, 0) == type)
                {
                    ErgonKill(j);
                }
            }

            var v = ErgonAiVar;

            for (int s = ErgonRules.VMp1State; s <= ErgonRules.VMp4State; s++)
            {
                if (v[s] == 1)
                {
                    v[s] = 2;
                }
            }

            Emit("ErgonPillarExplosion", Boss.Position, type, -1);
        }

        int ErgonFinderAnyOf(int msi)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.Finder && (int)ErgonObjP(j, 1) == msi && Ef(j, ErgonObjRules.Cur) == ErgonObjRules.FLive)
                {
                    return j;
                }
            }

            return -1;
        }

        // Loop T4 (200 ms): a random player without 109119075 within DISTANCE < 90 -> push 1000 / invincible 750 / mark (seat, 10000, index)
        void ErgonPillarMark(int i, float x, float y, int msi)
        {
            int n = 0;

            foreach (var p in Players)
            {
                if (ErgonPillarCandidate(p, x, y))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return;
            }

            int pick = (int)(NextRandom() % (uint)n);

            foreach (var p in Players)
            {
                if (ErgonPillarCandidate(p, x, y) && pick-- == 0)
                {
                    ErgonPushPlayer(p, x, y, 1000, 750);
                    var q = ErgonPx(p.Position);
                    int f = ErgonSpawn(ErgonObjRules.Finder, q.x, q.y, 1, ErgonObjRules.FinderTimerMs, msi);

                    if (f >= 0)
                    {
                        EfSet(f, ErgonObjRules.Aux2, p.Id + 1);
                        ErgonRowState(f, ErgonObjRules.Cur, ErgonObjRules.FLive);
                        EfSet(f, ErgonObjRules.Hit, -1); // no arc yet
                    }

                    EfSet(i, ErgonObjRules.Aux2, p.Id + 1);
                    ErgonPillarSetState(i, ErgonObjRules.PDamage);
                    Emit("ErgonMark", p.Position, msi, p.Id);
                    return;
                }
            }
        }

        public const int ErgonPillarRadius = 90, ErgonHiddenRadius = 70;
        bool ErgonPillarCandidate(PlayerState p, float x, float y)
        {
            if (!ErgonCanHit(p) || ErgonFinderOfAny(p.Id) >= 0)
            {
                return false;
            }

            var q = ErgonPx(p.Position);
            return ErgonEngineDistance(q.x - x, q.y - y) < ErgonPillarRadius;
        }

        int ErgonFinderOfAny(int playerId)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.Finder && Ef(j, ErgonObjRules.Aux2) == playerId + 1)
                {
                    return j;
                }
            }

            return -1;
        }

        // ergon_hiddengimmick 109016955 (P1-SPEC §H): P0 type, P1 parent_id; Aux2 = last_seat_index + 1 (0 = -1)
        void ErgonHiddenStep(int i, float x, float y)
        {
            int state = Ef(i, ErgonObjRules.Cur), msi = (int)ErgonObjP(i, 1);
            double s = ErgonRowStateMs(i);

            if (state == ErgonObjRules.HLast)
            {
                if (s >= 160)
                {
                    ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.HLastExp); // f2 -> Last_Explosion
                }

                return;
            }

            if (state == ErgonObjRules.HLastExp)
            {
                if (s >= 1330)
                {
                    ErgonKill(i); // f9 DESTROY (and the paired finder, already ending)
                }

                return;
            }

            if (state == ErgonObjRules.HIncoming && s >= 2500)
            {
                ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.HStay);
            }

            // T5: the paired pillar is gone -> DESTROY
            // Use the same (type, stone index) pairing as ErgonHiddenOf.
            int pillar = -1;
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.Pillar && (int)ErgonObjP(j, 1) == msi
                    && (int)ErgonObjP(j, 0) == (int)ErgonObjP(i, 0))
                {
                    pillar = j;
                    break;
                }
            }

            if (pillar < 0)
            {
                ErgonKill(i);
                return;
            }

            int seat = Ef(i, ErgonObjRules.Aux2) - 1;
            var owner = seat >= 0 ? ErgonPlayer(seat) : null;

            // T7 / T12: the recorded player is gone, dead, unmarked or (T7) farther than 251 -> forget (hide again)
            if (seat >= 0)
            {
                int f = owner != null ? ErgonFinderOf(owner.Id, msi) : -1;
                var q = owner != null ? ErgonPx(owner.Position) : default;

                if (owner == null || !ErgonCanHit(owner) || f < 0 || ErgonEngineDistance(q.x - x, q.y - y) > 251)
                {
                    EfSet(i, ErgonObjRules.Aux2, 0);
                    seat = -1;
                    owner = null;
                }
            }

            // T6: last_seat_index == -1 and a player marked by THIS pillar (moon_stone_index == parent_id) within 250 -> record, visible to that client
            if (seat < 0)
            {
                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonFinderOf(p.Id, msi) < 0)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);

                    if (ErgonEngineDistance(q.x - x, q.y - y) <= 250)
                    {
                        EfSet(i, ErgonObjRules.Aux2, p.Id + 1);
                        owner = p;
                        Emit("ErgonHiddenSeen", ErgonAt(x, y), msi, p.Id);
                        break;
                    }
                }
            }

            // T2: the recorded marked player within 70 -> push 700 / invincible 750, Last (the pillar is solved)
            if (owner != null)
            {
                var q = ErgonPx(owner.Position);

                if (ErgonEngineDistance(q.x - x, q.y - y) <= ErgonHiddenRadius)
                {
                    // The boss judges before the next object update. Commit the
                    // paired pillar in the same tick as the reward, not on its
                    // next 200 ms poll. Never resurrect a destroyed/failed pair.
                    int stage = Ef(pillar, ErgonObjRules.Cur);
                    if (stage != ErgonObjRules.PLoop && stage != ErgonObjRules.PDimmed &&
                        stage != ErgonObjRules.PNoCast && stage != ErgonObjRules.PDamage)
                        return;
                    if (ErgonAction == ErgonRules.ActMP1_4 || ErgonAction == ErgonRules.ActMP3_4 ||
                        ErgonAction == ErgonRules.ActMP3_5 || ErgonAction == ErgonRules.ActMP4_7)
                        return;
                    ErgonPillarSetState(pillar, ErgonObjRules.PEnd);
                    ErgonPushPlayer(owner, x, y, 700, 750);
                    ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.HLast);
                    int f = ErgonFinderOf(owner.Id, msi);

                    if (f >= 0)
                    {
                        ErgonFinderEnd(f, ErgonObjRules.FEnd); // Last ON SET: the paired finder -> End
                    }

                    GiveErgonReward(owner, 15, 15);
                    Emit("ErgonPillarSolved", ErgonAt(x, y), msi, owner.Id);
                }
            }
        }

        void ErgonFinderEnd(int f, int state)
        {
            ErgonRowState(f, ErgonObjRules.Cur, state);
        }

        // emblemfinder_extreme 109119075: follows its owner; Loop arc every 3000 IMMEDIATE toward the paired monster, End at timer
        void ErgonFinderStep(int i)
        {
            int state = Ef(i, ErgonObjRules.Cur), msi = (int)ErgonObjP(i, 1);
            var owner = ErgonPlayer(Ef(i, ErgonObjRules.Aux2) - 1);
            double s = ErgonRowStateMs(i);

            if (owner == null || !ErgonCanHit(owner))
            {
                ErgonKill(i); // T3 / T4: owner gone, reviving or dead
                return;
            }

            var q = ErgonPx(owner.Position);
            ErgonMoveRow(i, q.x, q.y);

            if (state != ErgonObjRules.FLive)
            {
                if (s >= (state == ErgonObjRules.FEnd ? 1536 : 320))
                {
                    ErgonKill(i); // End f1 1536; Destroy / DamageDestroy play RangeStart (320) and go
                }

                return;
            }

            // T8: two marks on one seat -> the larger moon_stone_index destroys itself
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (j != i && ErgonObjKind(j) == ErgonObjRules.Finder && Ef(j, ErgonObjRules.Aux2) == Ef(i, ErgonObjRules.Aux2)
                    && Ef(j, ErgonObjRules.Cur) == ErgonObjRules.FLive && msi > (int)ErgonObjP(j, 1))
                {
                    ErgonKill(i);
                    return;
                }
            }

            int h = ErgonHiddenOf(msi, -1);
            bool anyHidden = false;

            for (int j = 0; j < ErgonObjRules.Cap && !anyHidden; j++)
            {
                anyHidden = ErgonObjKind(j) == ErgonObjRules.Hidden;
            }

            if (!anyHidden)
            {
                ErgonFinderEnd(i, ErgonObjRules.FDestroy); // T5
                return;
            }

            double loop = s - 240; // f2 240 -> Loop

            if (loop >= 0)
            {
                // T0 CHECK TIME EX 3000 IMMEDIATE: the green ARC RING toward the paired monster (angle kept for the client)
                if (h >= 0 && (Ef(i, ErgonObjRules.Hit) < 0 || TickIndex - Ef(i, ErgonObjRules.Hit) >= ErgonMsTicks(3000)))
                {
                    EfSet(i, ErgonObjRules.Hit, TickIndex);
                    EfSet(i, ErgonObjRules.Cnt, (int)Math.Round(ErgonEngineAngle(ErgonObjX(h) - q.x, ErgonObjY(h) - q.y) * 10));
                }

                if (loop >= ErgonObjP(i, 0))
                {
                    ErgonFinderEnd(i, ErgonObjRules.FEnd); // T2 CHECK TIME EX o:timer
                }
            }
        }

        // emblemfinder_extreme T6 (c:extreme_mode 1): the owner took enemy damage -> DamageDestroy (called from DamagePlayer)
        void ErgonPlayerDamaged(PlayerState p)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.Finder && Ef(j, ErgonObjRules.Aux2) == p.Id + 1 && Ef(j, ErgonObjRules.Cur) == ErgonObjRules.FLive)
                {
                    ErgonFinderEnd(j, ErgonObjRules.FDamageDestroy);
                    Emit("ErgonMarkLost", p.Position, (int)ErgonObjP(j, 1), p.Id);
                }
            }
        }

        // emblempillardirect: Direct f2 1570 -> Loop_Direct; CHECK TIME 1500 -> Explosion_Direct; 10000 / boss state 0 (500 ms) -> Destroy
        void ErgonPillarDirectStep(int i)
        {
            int state = Ef(i, ErgonObjRules.Cur);
            double s = ErgonRowStateMs(i);

            switch (state)
            {
                case ErgonObjRules.PBasic:
                    if (s >= 1570)
                    {
                        ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.PLoop);
                    }

                    return;
                case ErgonObjRules.PLoop:
                    if (s >= 1500)
                    {
                        ErgonDirectExplode(i);
                    }
                    else if ((TickIndex - Ef(i, ErgonObjRules.Aux)) % 30 == 0 && ErgonIdle)
                    {
                        ErgonKill(i);
                    }

                    return;
                case ErgonObjRules.PExplosion:
                    if (s >= 1550 && s < 2030)
                    {
                        int period = (int)((s - 1550) / 150);

                        if (period != Ef(i, ErgonObjRules.Aux2))
                        {
                            EfSet(i, ErgonObjRules.Aux2, period);
                            EfSet(i, ErgonObjRules.Hit, 0);
                        }

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p))
                            {
                                ErgonObjHit(i, p, ErgonObjRules.BonusPillar, "ErgonPillarDirect"); // Explosion_Big.atk, no distance condition
                            }
                        }
                    }

                    if (s >= 2080)
                    {
                        ErgonKill(i);
                    }

                    return;
            }
        }

        void ErgonDirectExplode(int i)
        {
            EfSet(i, ErgonObjRules.Aux2, -1);
            EfSet(i, ErgonObjRules.Hit, 0);
            ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.PExplosion);
        }

        // wildcannoncrashrock (warning, type, index, distance, is_main, delay): Loop 1400 + delay -> meetpoint -> f10 960 Throw: 1500 back
        //  along the spline, 1000 CIRC IN +2d, then Explosion (warning 1) or DESTROY. Throw start / origin kept in Aux2 / P6 P7.
        public static Vector2 ErgonWildCrashOffset(float d, int dir, double t)
        {
            if (t <= 0)
            {
                return default;
            }

            if (t < 1500)
            {
                double u = t / 1500.0;
                // quadratic through G = (-d / 2, d / 2 dir) at u = .5: control C = 2G - (P0 + P2) / 2
                double cx = 2 * (-d / 2.0) - (-d) / 2.0, cy = 2 * (d / 2.0 * dir);
                double x = 2 * (1 - u) * u * cx + u * u * -d, y = 2 * (1 - u) * u * cy;
                return new Vector2((float)x * dir, (float)y);
            }

            double w = Math.Min(1, (t - 1500) / 1000.0), k = 1 - Math.Sqrt(1 - w * w);
            return new Vector2((float)((-d + 2 * d * k) * dir), 0);
        }

        public static double ErgonWildThrowAt(float delay) => 1400 + delay + 960; // Loop + CHECK TIME o:delay -> meetpoint f10

        void ErgonCannonCrashStep(int i, double ms, double pms)
        {
            float d = ErgonObjP(i, 3), delay = ErgonObjP(i, 5);
            int dir = ErgonObjDir(i), state = Ef(i, ErgonObjRules.Aux2);
            double t = ms - ErgonWildThrowAt(delay);

            if (state == ErgonObjRules.CExplosion)
            {
                double s = ErgonRowStateMs(i);

                if (s <= 150)
                {
                    ErgonSphereHits(i, ErgonObjX(i), ErgonObjY(i), 400, 116, 400, ErgonObjRules.BonusWildCrash, "ErgonWildCrash");
                }

                if (s >= 850)
                {
                    ErgonKill(i);
                }

                return;
            }

            if (t >= 2500)
            {
                float ox = ErgonObjP(i, 6), oy = ErgonObjP(i, 7), ex = ox + d * dir;

                if ((int)ErgonObjP(i, 0) == 1)
                {
                    ErgonMoonStoneExplode(i, ex, oy, (int)ErgonObjP(i, 1), (int)ErgonObjP(i, 2), 0, (int)ErgonObjP(i, 4));
                }
                else
                {
                    ErgonKill(i);
                }

                return;
            }

            if (t > 0)
            {
                var o = ErgonWildCrashOffset(d, dir, t);
                ErgonMoveRow(i, ErgonObjP(i, 6) + o.x, ErgonObjP(i, 7) + o.y);
            }
        }

        // targetingcrashrock: follows its player 0..1300, f2 1800 crashrock (0, type, index, is_main), f3 2300 Start: f2 230 ATTACK CIRCLE
        //  [-150, -45, 0, 300, 90, 133] (TargetingCrashRock.atk 300), f3 350 -> Loop (waits for the crashrock)
        void ErgonTargetCrashStep(int i, double ms, double pms)
        {
            if (ms < 1300)
            {
                var p = ErgonPlayer(Ef(i, ErgonObjRules.Aux2) - 1);

                if (p != null && ErgonCanHit(p))
                {
                    var q = ErgonPx(p.Position);
                    ErgonMoveRow(i, q.x, q.y);
                }
            }

            if (pms < 1800 && ms >= 1800)
            {
                var s = ErgonBossPx;
                ErgonSpawnCrashRock(s.x + ErRr(-300, 300), s.y, 0, (int)ErgonObjP(i, 1), (int)ErgonObjP(i, 2), (int)ErgonObjP(i, 3), 0);
            }

            if (ms >= 2530 && ms <= 2650)
            {
                float x = ErgonObjX(i), y = ErgonObjY(i);

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) > 133)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    float dx = (q.x - x) / 150f, dy = (q.y - y) / 45f;

                    if (dx * dx + dy * dy <= 1)
                    {
                        ErgonObjHit(i, p, ErgonObjRules.BonusTargetCrash, "ErgonTargetCrash");
                    }
                }
            }

            if (ms >= 15000)
            {
                ErgonKill(i); // safety: its crashrock lands at ~4310
            }
        }

        int ErgonSpawnWildCrash(float x, float y, int dir, int warning, int type, int msi, float distance, int isMain, float delay)
        {
            int i = ErgonSpawn(ErgonObjRules.CannonCrash, x, y, dir, warning, type, msi, distance, isMain, delay, x, y);

            if (i >= 0)
            {
                EfSet(i, ErgonObjRules.Aux2, ErgonObjRules.CBasic);
            }

            return i;
        }

        int ErgonSpawnTargetCrash(PlayerState p, int warning, int type, int msi, int isMain)
        {
            var q = ErgonPx(p.Position);
            int i = ErgonSpawn(ErgonObjRules.TargetCrash, q.x, q.y, 1, warning, type, msi, isMain);

            if (i >= 0)
            {
                EfSet(i, ErgonObjRules.Aux2, p.Id + 1);
            }

            return i;
        }

        // the start of every main pattern (MP1 / MP3 ON SET, MP4 start and f12, the groggy starts): pillars -> Destroy, hidden monsters
        //  DESTROY, finders / emblemfinder 043 / quakeshape DESTROY
        void ErgonClearMoonStones(bool killQuakes)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                int k = ErgonObjKind(j);

                if (k == ErgonObjRules.Pillar && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.PDestroy)
                {
                    ErgonPillarSetState(j, ErgonObjRules.PDestroy);
                }
                else if (k == ErgonObjRules.Hidden || k == ErgonObjRules.Finder || killQuakes && k == ErgonObjRules.Quake)
                {
                    ErgonKill(j);
                }
            }
        }
    }
}
