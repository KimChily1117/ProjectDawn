#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B2 -- 은자 에르곤 극 3페이즈: action.lua, the slot cool times, the per-player stack gauge / slow / time hold, and the
    //  passive objects every slot shares (Research/ergon-extreme-20261211/p3/sec-A3a-normals-0-6.md §1-§2, sec-B3-ex.md §2-6).
    //  State: ErgonP2Var slots 45-71 (below), rows ErgonP3Obj 202-209. The slot chains are RaidSimulation.ErgonP3NormalsA.cs (A0-A6) and
    //  ErgonP3NormalsB.cs (A7-A12); they spawn the shared objects through the Spawn* helpers here and hurt players through ErgonP3Hurt.
    //
    //  Geometry (PROJECT RULE): "CHECK CIRCLE / RECT INTERSECTION TO DAMAGEBOX" on the crystal 109119017 = a screen-space circle / rect
    //   (x = map x, y = map y - z) against the drawn crystal point (CrystalInBand / CrystalInRect). The crystal has no DAMAGE BOX in its
    //   ANIs (target_loop_00..05 checked) and rides on its owner (POS 0 1 0, half the owner's height); its engine hit box is 미확인.
    //   [DISTANCE] and [IS IN RECT AREA] read the ground point. Body boxes stay for ATTACK BOX moves and the sphere's ALL ENEMY blast.
    //   Every living player has a crystal from the battle start on (PROJECT RULE: its first creator is 미확인, sec-C3 §5 / B3 #13); the "no crystal" branches therefore never run.
    //  Angles: degrees, 0 = +x (mirrored by the row's Dir), positive = up the screen (map y decreases): a point at angle a and distance D is
    //   (x + Dir D cos a, y - D sin a); a bullet ARG angle b moves along (Dir cos b, sin b) (SET SPEED y down), so the spawners pass -a.
    public static partial class ErgonP3Rules
    {
        public const int CrystalTorsoHeight = 72;
        // ErgonP2Var slots of B2 (shared): stack gauge per seat, its last-increase tick, slow-until tick, time-hold HP counter, cool times, think
        public const int PStack0 = 45, PStackTick0 = 49, PSlow0 = 53, PTbHp0 = 57, PCool0 = 61; // 61..73 = slots 0..12 ready tick
        public const int PThink = 74, PThinkOdd = 75;
        // 76..99: slot files (A: 76-87, B: 88-99); 100..127: B3
        public const int ThinkTermTicksA = 7, ThinkTermTicksB = 8; // [think term] 125 ms = 7.5 ticks -> 7 / 8 alternating (PROJECT RULE 9)
        public static readonly int[] SlotFirstMs = { 10000, 100000, 10000, 10000, 10000, 10000, 10000, 10000, 100000, 100000, 10000, 10000, 10000 };
        public static readonly int[] SlotCoolMs = { 80000, 150000, 80000, 80000, 80000, 80000, 80000, 80000, 150000, 150000, 80000, 80000, 80000 };
        public static readonly int[] RareSlots = { 1, 8, 9 }; // action.lua 15-33: math.random(0, 2)
        public static readonly int[] CommonSlots = { 0, 2, 3, 4, 5, 6, 7, 10, 11, 12 }; // action.lua 39-108: math.random(0, 9)
        public const int StackSolo = 100, StackParty = 167, StackDownCoolMs = 5000, StackDownTermMs = 1000; // followobject.obj
        public const int SlowMs = 1000; // ACTIVE STATUS SLOW 100 -1 1000 50 50 (reading: 1000 ms, move x .5; 미확인 argument order)
        public const float SlowMove = .5f;
        public const int TbHoldMs = 2000, TbHpStep = 25; // timebomb_hold_object ARG 2000; target_box Hold: o:TimeBomb_HP += 25 -> RESTORE HP -n %
        public const float BulletBonus = 120; // bullet/attackinfo/bullet.atk
        public const int BulletStack = 20, BulletRadius = 13, BulletHitMs = 100, BulletAreaMs = 1000, BulletLastMs = 1340, BulletSlowCheckMs = 50, BulletSlowHitMs = 500; // B3: Bullet_Slow.act T1 / T6 / T7 / T10 CHECK TIME 50, T3 CHECK TIME EX 500 IMMEDIATE
        public const int LineBoomShowMs = 720; // line_boom boom_0 / boom_1 (720 ms)
        public const int TbBoomMs = 1160, TbStack = 75; // TimeBulletCircle_Last_00 / line Boom
        public static int SlotAct(int slot) => 3100 + slot;
        public static int EtcAct(int etc) => 3200 + etc;
    }

    public static partial class ErgonP3Obj
    {
        // shared rows. P = the .obj ARG values (x100 in the row, ErgonObjP reads them back)
        public const int Bullet = 202;     // 109119009 bullet: P0 angle, P1 speed, P2 Bullet_Time, P3 Out_Time, P4 z; Cur 0 Stand / 1 Slow / 2 Last; Cnt = out tick
        public const int LineBoom = 203;   // 109120195 line_boom: P0 angle, P1 speed, P2 Pre_Delay, P3 Out_Time, P4 z; Cur = warning 0 / 1 (rs(0,1)); Hit = fired
        public const int FanGen = 204;     // 109119281 moon_0_dummy: P0 start, P1 end, P2 count, P3 speed, P4 distance, P5 Pre_Delay, P6 Out_Time, P7 z; Cnt = made
        public const int RingGen = 205;    // 109120509 attack_2_bulletdummy (Cur 0) / 109119025 attack_ex_0_0_bulletdummy (Cur 1): Cnt = made
        public const int TbCircle = 206;   // 109119280 timebomb_circle: P0 time, P1 scale, P2 start delay, P3 following, P4 attack id; Aux = followed id + 1; Cur 0 Start / 1 Loop / 2 Boom; Cnt = phase tick
        public const int TbLine = 207;     // 109119282 timebomb_line: P0 time, P1 half width, P2 angle, P3 start delay, P4 following; Cur / Cnt as TbCircle
        public const int MoveTarget = 208; // 109119013 move_target: P0 attack id; Aux = followed id + 1 (A4 follows a player)
        public const int HoldMark = 209;   // 109119284 timebomb_hold_object (display): Aux = player id + 1, P0 Hold_Time
        public const int CommonLast = 219;
    }

    public partial class RaidSimulation
    {
        // ---------------- action.lua (L.begin_pattern) ----------------
        void StepErgonFinalThink()
        {
            var q = ErgonP2Var;
            var v = ErgonAiVar;

            int act = v[ErgonRules.VAct];

            if (q[ErgonP3Rules.PBattle] == 0 || (act != ErgonP3Rules.ActStay && act >= 0) || ErgonNeutralized || Boss.Hp <= 0) // idle = Stay or the [waiting action] (-1)
            {
                return;
            }

            if (q[ErgonP3Rules.PThink] == 0)
            {
                q[ErgonP3Rules.PThink] = TickIndex; // first think on the first idle tick after the battle start

                for (int s = 0; s < ErgonP3Rules.SlotFirstMs.Length; s++)
                {
                    q[ErgonP3Rules.PCool0 + s] = q[ErgonP3Rules.PBattle] + ErgonP3Rules.SlotFirstMs[s] * 60 / 1000; // first cool from the battle start (미확인 base)
                }
            }

            if (TickIndex < q[ErgonP3Rules.PThink] || ErgonAiHold || !ErgonP3BeforeThink())
            {
                return;
            }

            q[ErgonP3Rules.PThinkOdd] ^= 1;
            q[ErgonP3Rules.PThink] = TickIndex + (q[ErgonP3Rules.PThinkOdd] != 0 ? ErgonP3Rules.ThinkTermTicksA : ErgonP3Rules.ThinkTermTicksB);

            // isTargetAttackArea(2000, 2000, 1000, 1000): a living character in the boss room (argument meaning 미확인, Codex reading kept)
            if (ErgonTarget() == null)
            {
                return;
            }

            int slot = ErHalf() ? ErgonP3Rules.RareSlots[ErRr(0, 2)] : ErgonP3Rules.CommonSlots[ErRr(0, 9)];

            if (TickIndex < q[ErgonP3Rules.PCool0 + slot])
            {
                return; // isSkillCooltime -> no re-pick, setAction(-1)
            }

            q[ErgonP3Rules.PCool0 + slot] = TickIndex + ErgonP3Rules.SlotCoolMs[slot] * 60 / 1000;
            BeginErgonAct(ErgonP3Rules.SlotAct(slot), false);
        }

        // tests / QA: jump straight into the phase-3 battle (arrival placement + E22 f31 / f32 state, idle Stay), and force a slot
        public void ForceErgonP3Battle()
        {
            PlaceErgonPhase3();
            ErgonP2Var[ErgonP3Rules.PBattle] = TickIndex;
            ErgonP2Var[ErgonP3Rules.PGauge] = TickIndex;
            ErgonP2Var[ErgonP2Rules.PArrive] = TickIndex - ErgonFinalBattleMs * 60 / 1000;
            ErgonAiVar[ErgonRules.VInit] = 1;
            BeginErgonAct(ErgonP3Rules.ActStay, false);
            Boss.Position = ErgonAt(ErgonP3Rules.RevealX, ErgonP3Rules.RevealY);
            ErgonP3ProcStart(); // B3: E22 f31 Proc T3 / T6 / T11 (ErgonP3Ex.cs)
            ErgonP3GaugeStart(); // B3: E22 f32 Gauge_Start
        }

        public void ForceErgonP3Slot(int slot) => BeginErgonAct(ErgonP3Rules.SlotAct(slot), false);
        public int TestSpawnErgonBullet(float x, float y, float z, float angle, float speed) => SpawnErgonBullet(x, y, z, 1, angle, speed);
        public int TestSpawnErgonLineBoom(float x, float y, float z, int dir, float angle, float speed, float pre) => SpawnErgonLineBoom(x, y, z, dir, angle, speed, pre);
        public int TestSpawnErgonTbCircle(float x, float y, int follow, float time, float scale, float start, float following) =>
            SpawnErgonTbCircle(x, y, follow, time, scale, start, following);

        // B3 hook: the EX scheduler may take the idle tick first (ErgonP3Ex.cs); true = the lua may think
        partial void ErgonP3ExBeforeThink(ref bool lua);

        bool ErgonP3BeforeThink()
        {
            bool lua = true;
            ErgonP3ExBeforeThink(ref lua);
            return lua;
        }

        // ---------------- players: stack gauge, slow, hold ----------------
        int ErgonP3Seat(PlayerState p)
        {
            int s = SeatInParty(p);
            return s < 0 ? -1 : s & 3;
        }

        public int ErgonP3StackMax => PartyCountForErgon() <= 1 ? ErgonP3Rules.StackSolo : ErgonP3Rules.StackParty; // partyMemberCount() == 1 -> 100

        int PartyCountForErgon()
        {
            int n = 0;

            foreach (var p in Players)
            {
                if (!p.Departed)
                {
                    n++;
                }
            }

            return n;
        }

        public int ErgonP3Stack(PlayerState p)
        {
            int s = ErgonP3Seat(p);
            return s < 0 || !ErgonPhase3 ? 0 : ErgonP2Var[ErgonP3Rules.PStack0 + s];
        }

        // [ADD STACK GAUGE APPENDAGE] n (clamped 0..max; the full gauge's chasing sphere is stage B3)
        void ErgonP3AddStack(PlayerState p, int n)
        {
            int s = ErgonP3Seat(p);

            if (s < 0 || n == 0)
            {
                return;
            }

            var q = ErgonP2Var;
            q[ErgonP3Rules.PStack0 + s] = Math.Max(0, Math.Min(ErgonP3StackMax, q[ErgonP3Rules.PStack0 + s] + n));

            if (n > 0)
            {
                q[ErgonP3Rules.PStackTick0 + s] = TickIndex;
            }

            ErgonP3StackChanged(p, q[ErgonP3Rules.PStack0 + s]);
        }

        partial void ErgonP3StackChanged(PlayerState p, int value); // B3: full gauge -> Activate

        // the per-player target crystal 109119017 (PROJECT RULE: every living player in the boss room carries one from the battle start;
        //  its contact = the drawn crystal point, see CrystalInBand / CrystalInRect) -- the client draws it at the owner (ErgonPresenter.P3Crystal.cs)
        public bool ErgonP3HasCrystal(PlayerState p) => ErgonPhase3 && ErgonP2Var[ErgonP3Rules.PBattle] != 0 && ErgonCanHit(p);

        public int ErgonP3BattleTick => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PBattle] : 0;

        public bool ErgonP3Slowed(PlayerState p)
        {
            int s = ErgonP3Seat(p);
            return s >= 0 && ErgonPhase3 && TickIndex < ErgonP2Var[ErgonP3Rules.PSlow0 + s];
        }

        // RaidSimulation.cs move speed hook: the ACTIVE STATUS SLOW of the time-bullet circle / line
        public float ErgonP3MoveCut(PlayerState p) => ErgonP3Slowed(p) ? ErgonP3Rules.SlowMove : 0f;

        void ErgonP3Slow(PlayerState p)
        {
            if (PlayerInvulnerable(p)) return;
            int s = ErgonP3Seat(p);

            if (s >= 0)
            {
                ErgonP2Var[ErgonP3Rules.PSlow0 + s] = Math.Max(ErgonP2Var[ErgonP3Rules.PSlow0 + s], TickIndex + ErgonP3Rules.SlowMs * 60 / 1000);
            }
        }

        // time-bullet boom: stack +n, timebomb_hold_object ARG 2000 (BEGIN GRAB), the crystal's Hold: RESTORE HP -TimeBomb_HP % (25, 50, ...)
        bool ErgonP3TimeHold(PlayerState p, int stack)
        {
            // Reject the entire contact, including the party gauge debit at the caller.
            if (!ErgonCanHit(p) || PlayerInvulnerable(p)) return false;
            int s = ErgonP3Seat(p);
            ErgonP3AddStack(p, stack);
            p.StunTime = Math.Max(p.StunTime, ErgonP3Rules.TbHoldMs / 1000f);
            ErgonSpawn(ErgonP3Obj.HoldMark, ErgonPx(p.Position).x, ErgonPx(p.Position).y, 1, ErgonP3Rules.TbHoldMs);

            if (s >= 0)
            {
                var q = ErgonP2Var;
                q[ErgonP3Rules.PTbHp0 + s] += ErgonP3Rules.TbHpStep;
                // RESTORE HP -n %: of the max HP (PROJECT RULE; the engine's % base is 미확인)
                float cut = p.MaxHp * q[ErgonP3Rules.PTbHp0 + s] / 100f;
                p.Hp = Math.Max(0f, p.Hp - cut);
            }

            Emit("ErgonP3Hold", p.Position, ErgonP3Rules.TbHoldMs, p.Id);
            return true;
        }

        // one damaging hit on p from row i (or the boss when i < 0): APPEND HIT bonus + ADD STACK GAUGE + the B3 extras
        //  (HP LOSS k x c:HP_Loss_Grade, c:Attack_Ex_Gauge -a / -b) through ErgonP3HurtExtra
        bool ErgonP3Hurt(int i, PlayerState p, float bonus, int stack, int lossK, int gaugeSolo, int gaugeFour, string tag, bool once = true)
        {
            // Resolve immunity before consuming contact or applying stack, gauge,
            // and hit feedback. DamagePlayer runs later and only protects HP.
            if (!ErgonCanHit(p) || PlayerInvulnerable(p))
            {
                return false;
            }

            if (i >= 0)
            {
                int b = i * ErgonObjRules.Stride, bit = 1 << (p.Id & 31);

                if (once && (ErgonObj[b + ErgonObjRules.Hit] & bit) != 0)
                {
                    return false;
                }

                ErgonObj[b + ErgonObjRules.Hit] |= bit;
            }

            ErgonAiVar[ErgonRules.VLastHits]++;
            DragonHit(p, bonus, tag, i >= 0 ? ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Act] : ErgonAiVar[ErgonRules.VAct]);
            ErgonP3AddStack(p, stack);
            ErgonP3HurtExtra(p, lossK, gaugeSolo, gaugeFour);
            return true;
        }

        partial void ErgonP3HurtExtra(PlayerState p, int lossK, int gaugeSolo, int gaugeFour); // B3

        void StepErgonP3Players()
        {
            if (ErgonP2Var[ErgonP3Rules.PBattle] == 0)
            {
                return;
            }

            var q = ErgonP2Var;

            foreach (var p in Players)
            {
                int s = ErgonP3Seat(p);

                if (s < 0)
                {
                    continue;
                }

                // On: no increase for Stack_Down_Cool 5000 -> CHECK TIME EX 1000 IMMEDIATE: ADD STACK GAUGE -1
                int since = (TickIndex - q[ErgonP3Rules.PStackTick0 + s]) * 1000 / 60;

                if (q[ErgonP3Rules.PStack0 + s] > 0 && since >= ErgonP3Rules.StackDownCoolMs)
                {
                    int prev = (TickIndex - 1 - q[ErgonP3Rules.PStackTick0 + s]) * 1000 / 60;

                    if (prev < ErgonP3Rules.StackDownCoolMs
                        || (since - ErgonP3Rules.StackDownCoolMs) / ErgonP3Rules.StackDownTermMs != (prev - ErgonP3Rules.StackDownCoolMs) / ErgonP3Rules.StackDownTermMs)
                    {
                        q[ErgonP3Rules.PStack0 + s]--;
                    }
                }
            }
        }

        public bool ErgonEx1Relay => ErgonP3ExOn && ErgonP3ExSlot == ErgonP3Rules.ExSlotFirst + 1;

        // Screen-plane distances use the visible crystal. Floor attacks retain ErgonEngineDistance.
        public float ErgonP3CrystalHeight(PlayerState p) => CrystalZB(p) - 1f;

        float CrystalDistanceSquared(PlayerState p, float x, float y)
        {
            var pos = ErgonPx(p.Position);
            float dx = pos.x - x, dy = pos.y - ErgonP3CrystalHeight(p) - y;
            return dx * dx + dy * dy;
        }

        // Shots target the point shown by P3Crystal. The body triggers of the same objects need NOT HAVE FOLLOWING OBJECT 109119017.
        public bool ErgonExProjectileTouches(PlayerState p, float x, float y, float radius) =>
            ErgonCanHit(p) && CrystalInBand(p, x, y, 0, radius);

        bool CrystalInBand(PlayerState p, float x, float y, float inner, float outer)
        {
            float d2 = CrystalDistanceSquared(p, x, y);
            return d2 >= inner * inner && d2 <= outer * outer;
        }

        // Every phase-3 CHECK RECT / CIRCLE INTERSECTION on a crystal carrier filters IS INDEX 109119017.
        // Same rect as GiantRectHits, tested against the crystal point instead of the body boxes.
        public bool CrystalInRect(PlayerState p, float x, float y, float angle, int dir, float len, float wid, float off)
        {
            var q = ErgonPx(p.Position);
            double a = angle * Math.PI / 180;
            float ox = x + (float)(dir * Math.Cos(a)) * off, oy = y - (float)Math.Sin(a) * off;
            return ProtoSlashRules.ScreenRectHits(ox, oy, angle, dir, len, wid, q.x, q.y - ErgonP3CrystalHeight(p), 0, 0);
        }

        public bool ErgonGroundInRect(PlayerState p, float x, float y, float angle, int dir, float len, float wid)
        {
            var q = ErgonPx(p.Position);
            return ProtoSlashRules.ScreenRectHits(x, y, angle, dir, len, wid, q.x, q.y, 0, 0);
        }

        // ---------------- shared object spawners (x, y = map px; z = height px) ----------------
        int SpawnErgonBullet(float x, float y, float z, int dir, float angle, float speed, float bulletTime = 0, float outTime = 5000)
        {
            return ErgonSpawn(ErgonP3Obj.Bullet, x, y, dir, angle, speed, bulletTime, outTime, z);
        }

        int SpawnErgonLineBoom(float x, float y, float z, int dir, float angle, float speed = 400, float preDelay = 1000, float outTime = 5000)
        {
            int i = ErgonSpawn(ErgonP3Obj.LineBoom, x, y, dir, angle, speed, preDelay, outTime, z);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] = ErRr(0, 1); // rs(0, 1) -> warning_0 / warning_1
            }

            return i;
        }

        // 109119281: one bullet per update (PROJECT RULE: one per sim tick), n = 1..count
        int SpawnErgonFan(float x, float y, float z, int dir, float start, float end, int count = 10, float speed = 300, float dist = 0,
            float preDelay = 1000, float outTime = 5000)
        {
            return ErgonSpawn(ErgonP3Obj.FanGen, x, y, dir, start, end, count, speed, dist, preDelay, outTime, z);
        }

        // 109120509 (direction sign -1 / +1; Point_Num_Max 20, gap 18, start rr(0, gap), radius +10 per 50 ms)
        int SpawnErgonRingSeq(float x, float y, float z, int dir, int direction)
        {
            int i = ErgonSpawn(ErgonP3Obj.RingGen, x, y, dir, direction == 1 ? -18 : 18, ErRr(0, 18), 20, 0, 0, z);
            return i;
        }

        // 109119025 (Point_Num_Max, Circle_Radius, Start_Angle; angle += 360 / Max per 50 ms)
        int SpawnErgonRingFixed(float x, float y, float z, int dir, int count, float radius, float startAngle)
        {
            int i = ErgonSpawn(ErgonP3Obj.RingGen, x, y, dir, 360f / Math.Max(1, count), startAngle, count, radius, 1, z);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] = 1;
            }

            return i;
        }

        // 109119280 timebomb_circle; follow = the player id it follows (-1 none) during the following time
        int SpawnErgonTbCircle(float x, float y, int follow, float time = 10000, float scale = 100, float startDelay = 1920, float following = 1920, int attackId = 0)
        {
            int i = ErgonSpawn(ErgonP3Obj.TbCircle, x, y, 1, time, scale, startDelay, following, attackId);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = follow + 1;
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt] = TickIndex;
            }

            return i;
        }

        // 109119282 timebomb_line (Line_Width = half width)
        int SpawnErgonTbLine(float x, float y, int follow, float time = 5000, float halfWidth = 50, float angle = 150, float startDelay = 1000, float following = 1920)
        {
            int i = ErgonSpawn(ErgonP3Obj.TbLine, x, y, 1, time, halfWidth, angle, startDelay, following);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = follow + 1;
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt] = TickIndex;
            }

            return i;
        }

        int SpawnErgonMoveTarget(float x, float y, int attackId, int follow = -1)
        {
            int i = ErgonSpawn(ErgonP3Obj.MoveTarget, x, y, 1, attackId);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = follow + 1;
            }

            return i;
        }

        // the newest live row of a kind (optionally with P0 == attack id), -1 none
        int ErgonP3Find(int kind, int attackId = int.MinValue, int pIndex = 0)
        {
            int best = -1, born = int.MinValue;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] != kind || (attackId != int.MinValue && (int)Math.Round(ErgonObjP(i, pIndex)) != attackId))
                {
                    continue;
                }

                if (ErgonObj[b + ErgonObjRules.Born] >= born)
                {
                    born = ErgonObj[b + ErgonObjRules.Born];
                    best = i;
                }
            }

            return best;
        }

        PlayerState ErgonP3PlayerById(int id)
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

        // GET TARGET RANDOM n among the living players (the crystals); returns how many were written
        int ErgonP3RandomTargets(PlayerState[] into, int n)
        {
            int live = 0;

            foreach (var p in Players)
            {
                if (ErgonCanHit(p))
                {
                    live++;
                }
            }

            int got = 0;

            for (int k = 0; k < n && live > 0; k++)
            {
                int pick = ErRr(0, live - 1), seen = 0;

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || Array.IndexOf(into, p, 0, got) >= 0)
                    {
                        continue;
                    }

                    if (seen++ == pick)
                    {
                        into[got++] = p;
                        live--;
                        break;
                    }
                }
            }

            return got;
        }

        void ErgonSetRowPos(int i, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(x * 8);
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(y * 8);
        }

        void ErgonSetP(int i, int p, float value) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.P0 + p] = (int)Math.Round(value * 100);

        // CHECK TIME (EX) term on a row / phase clock (ms, prevAge = the previous tick's value); immediate = also on the first evaluated
        //  tick. A 1e-6 ms epsilon keeps float noise in the tick clocks from firing one term twice (or missing it).
        static bool ErEvery(double age, double prevAge, double term, bool immediate)
        {
            const double eps = 1e-6;

            if (age < -eps)
            {
                return false;
            }

            if (immediate && prevAge < -eps)
            {
                return true;
            }

            return term > 0 && age + eps >= term && Math.Floor((age + eps) / term) != Math.Floor((Math.Max(0, prevAge) + eps) / term);
        }

        // ---------------- shared object steps: 1 keep, 0 kill, -1 not mine ----------------
        int ErgonP3CommonObjStep(int i, int k)
        {
            if (k < ErgonP3Obj.Bullet || k > ErgonP3Obj.CommonLast)
            {
                return -1;
            }

            double age = ErgonObjMs(i), prev = age - 1000.0 / 60.0;
            int b = i * ErgonObjRules.Stride;

            switch (k)
            {
                case ErgonP3Obj.Bullet: return ErgonP3BulletStep(i, b, age, prev) ? 1 : 0;
                case ErgonP3Obj.LineBoom: return ErgonP3LineBoomStep(i, b, age) ? 1 : 0;
                case ErgonP3Obj.FanGen: return ErgonP3FanStep(i, b) ? 1 : 0;
                case ErgonP3Obj.RingGen: return ErgonP3RingStep(i, b, age, prev) ? 1 : 0;
                case ErgonP3Obj.TbCircle: return ErgonP3TbStep(i, b, age, prev, false) ? 1 : 0;
                case ErgonP3Obj.TbLine: return ErgonP3TbStep(i, b, age, prev, true) ? 1 : 0;
                case ErgonP3Obj.MoveTarget:
                    ErgonP3Follow(i, b, 1e9);
                    return age < 10000 ? 1 : 0; // [time limit] 10000
                case ErgonP3Obj.HoldMark: return age < ErgonObjP(i, 0) ? 1 : 0;
            }

            return 0;
        }

        void ErgonP3Follow(int i, int b, double followMs)
        {
            int who = ErgonObj[b + ErgonObjRules.Aux] - 1;

            if (who < 0 || ErgonObjMs(i) >= followMs)
            {
                return;
            }

            var p = ErgonP3PlayerById(who);

            if (p != null && !p.Departed)
            {
                var px = ErgonPx(p.Position);
                ErgonSetRowPos(i, px.x, px.y + 1); // POS 0 1 0 / 0 0 TARGET 0, FOLLOWING 1 1 x
            }
        }

        // 109119009: SET SPEED along the angle, 100 ms hit (r 13), 1000 ms area check (-100, -250) .. (1600, 650) -> Out_Time -> Last 1340
        bool ErgonP3BulletStep(int i, int b, double age, double prev)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];

            if (cur == 2)
            {
                return TickIndex - ErgonObj[b + ErgonObjRules.Cnt] < ErgonP3Rules.BulletLastMs * 60 / 1000; // bullet_last f15 DESTROY, speed 0
            }

            if (age >= 30000)
            {
                return false; // [time limit] 30000
            }

            double a = ErgonObjP(i, 0) * Math.PI / 180;
            float speed = ErgonObjP(i, 1) * (cur == 1 ? .1f : 1f) * FixedStep; // Slow act: speed x 0.1
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i) + (float)(dir * Math.Cos(a)) * speed, y = ErgonObjY(i) + (float)Math.Sin(a) * speed;
            ErgonSetRowPos(i, x, y);

            if (ErEvery(age, prev, ErgonP3Rules.BulletAreaMs, false) && ErgonObj[b + ErgonObjRules.Cnt] == 0
                && (x < -100 || x > 1600 || y < -250 || y > 650))
            {
                ErgonObj[b + ErgonObjRules.Cnt] = TickIndex; // out of the area: Out_Time later -> Last
            }

            int outAt = ErgonObj[b + ErgonObjRules.Cnt];

            if (outAt != 0 && cur != 2 && (TickIndex - outAt) * 1000f / 60f >= ErgonObjP(i, 3))
            {
                ErgonObj[b + ErgonObjRules.Cur] = 2;
                ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                return true;
            }

            // B3: Aux2 = the tick the Slow act was set (0 = Stand); EX files flip Cur directly, so the step notices the change here
            if (cur == 1 && ErgonObj[b + ErgonObjRules.Aux2] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
            }
            else if (cur == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = 0;
            }

            int slowTicks = cur == 1 ? TickIndex - ErgonObj[b + ErgonObjRules.Aux2] : -1;

            // Slow T1 / T6 / T10 / T7: every 50 ms, outside every circle (109119280 / 109119014 / 109122907), rect (109119282) and ring (109119283) -> Stand
            //  (the three flags only go 1 -> 0 inside one Slow act: PROJECT RULE B3-5 the union check per 50 ms, equal unless a zone moves away and back)
            if (cur == 1 && slowTicks > 0 && slowTicks % 3 == 0 && !ErgonP3InAnyTimeBullet(x, y, ErgonObjP(i, 4)))
            {
                ErgonObj[b + ErgonObjRules.Cur] = 0;
                ErgonObj[b + ErgonObjRules.Aux2] = 0;
            }

            // Stand: 100 ms; Slow T3: CHECK TIME EX 500 IMMEDIATE from the Slow act start
            if (cur == 1 ? slowTicks % 30 == 0 : ErEvery(age, prev, ErgonP3Rules.BulletHitMs, true))
            {
                float z = ErgonObjP(i, 4);

                foreach (var p in Players)
                {
                    if (ErgonExProjectileTouches(p, x, y - z, ErgonP3Rules.BulletRadius))
                    {
                        // crystal branch: ADD STACK GAUGE 20 + APPEND HIT, HP LOSS 3 x grade, gauge -9n / -3n; the bullet is spent
                        if (!ErgonP3Hurt(i, p, ErgonP3Rules.BulletBonus, ErgonP3Rules.BulletStack, 3, 9, 3, "ergon3_bullet")) continue;
                        Emit("ErgonP3BulletHit", ErgonAt(x, y), 0, p.Id);
                        return false;
                    }
                }
            }

            return true;
        }

        // 109120195: warning until Pre_Delay, then boom (720 ms) + bullet ARG (-Angle, Speed, 0, Out_Time)
        bool ErgonP3LineBoomStep(int i, int b, double age)
        {
            float pre = ErgonObjP(i, 2);

            if (age >= pre && ErgonObj[b + ErgonObjRules.Hit] == 0)
            {
                ErgonObj[b + ErgonObjRules.Hit] = 1;
                SpawnErgonBullet(ErgonObjX(i), ErgonObjY(i), ErgonObjP(i, 4), ErgonObj[b + ErgonObjRules.Dir], -ErgonObjP(i, 0), ErgonObjP(i, 1), 0, ErgonObjP(i, 3));
            }

            return age < pre + ErgonP3Rules.LineBoomShowMs;
        }

        bool ErgonP3FanStep(int i, int b)
        {
            int n = ++ErgonObj[b + ErgonObjRules.Cnt];
            int max = (int)Math.Round(ErgonObjP(i, 2));

            if (n > max)
            {
                return false;
            }

            float start = ErgonObjP(i, 0), end = ErgonObjP(i, 1), dist = ErgonObjP(i, 4), pre = ErgonObjP(i, 5), z = ErgonObjP(i, 7);
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float ang = start + (end - start) / Math.Max(1, max) * n;
            double r = ang * Math.PI / 180;
            float x = ErgonObjX(i) + dir * dist * (float)Math.Cos(r), y = ErgonObjY(i) - dist * (float)Math.Sin(r);

            if (pre > 0)
            {
                SpawnErgonLineBoom(x, y, z, dir, ang, ErgonObjP(i, 3), pre, ErgonObjP(i, 6));
            }
            else
            {
                SpawnErgonBullet(x, y, z, dir, -ang, ErgonObjP(i, 3), 0, ErgonObjP(i, 6)); // + BulletWarningShoot_00 (client)
            }

            return n < max;
        }

        // RingGen: Cur 0 = 109120509 (gap P0, angle P1, max P2, radius grows +10), Cur 1 = 109119025 (step P0, angle P1, max P2, radius P3 fixed);
        //  CHECK TIME 50: line_boom ARG (angle, 500, 2000 - Timer_Plus), Timer_Plus += 50
        bool ErgonP3RingStep(int i, int b, double age, double prev)
        {
            if (!ErEvery(age, prev, 50, false))
            {
                return true;
            }

            int n = ++ErgonObj[b + ErgonObjRules.Cnt];
            int max = (int)Math.Round(ErgonObjP(i, 2));
            bool fixedRadius = ErgonObj[b + ErgonObjRules.Cur] == 1;
            float ang = ErgonObjP(i, 1) + ErgonObjP(i, 0);
            ErgonSetP(i, 1, ang);
            float radius = fixedRadius ? ErgonObjP(i, 3) : ErgonObjP(i, 3) + 10;

            if (!fixedRadius)
            {
                ErgonSetP(i, 3, radius);
            }

            int dir = ErgonObj[b + ErgonObjRules.Dir];
            double r = ang * Math.PI / 180;
            float x = ErgonObjX(i) + dir * radius * (float)Math.Cos(r), y = ErgonObjY(i) - radius * (float)Math.Sin(r);
            SpawnErgonLineBoom(x, y, ErgonObjP(i, 5), dir, ang, 500, 2000 - 50 * (n - 1));
            return n < max;
        }

        // 109119280 / 109119282: Start (start delay) -> Loop (time) -> Boom (1160 ms, f0 effects) -> DESTROY
        bool ErgonP3TbStep(int i, int b, double age, double prev, bool line)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double phase = (TickIndex - ErgonObj[b + ErgonObjRules.Cnt]) * 1000.0 / 60.0, phasePrev = phase - 1000.0 / 60.0;
            ErgonP3Follow(i, b, ErgonObjP(i, line ? 4 : 3));
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (cur)
            {
                case 0:
                    if (phase >= ErgonObjP(i, line ? 3 : 2))
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 1;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                    }

                    return true;
                case 1:
                    // Keep the initial movement grace. Contact is sampled every 200 ms (circle) or 100 ms (strip).
                    if (ErEvery(phase, phasePrev, line ? 100 : 200, true))
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && ErgonP3TbTouches(i, p, line))
                            {
                                ErgonP3Slow(p);
                            }
                        }
                    }

                    if (ErEvery(phase, phasePrev, line ? 100 : 50, true))
                    {
                        ErgonP3SlowBulletsIn(i, line);
                    }

                    if (phase >= ErgonObjP(i, 0))
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 2;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;

                        // Boom f0: crystals inside -> ADD STACK GAUGE 75 + timebomb_hold ARG 2000; bullets inside -> SET STAND;
                        //  gauge -20 fixed (party < 4, not multiplied by the hit count, sec-B3-ex.md §2-1) / -5 x n (party 4) (B3)
                        int tbHits = 0;

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && ErgonP3TbTouches(i, p, line))
                            {
                                if (ErgonP3TimeHold(p, ErgonP3Rules.TbStack)) tbHits++;
                            }
                        }

                        if (tbHits > 0)
                        {
                            ErgonP3ExGaugeMinus(20, 5 * tbHits);
                        }

                        ErgonP3StandBulletsIn(i);
                        Emit("ErgonP3TimeBoom", ErgonAt(x, y), line ? 1 : 0, -1);
                    }

                    return true;
                default:
                    return phase < ErgonP3Rules.TbBoomMs; // f9 DESTROY
            }
        }

        public bool ErgonP3TbTouches(int i, PlayerState p, bool line)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (line)
            {
                // CHECK RECT INTERSECTION RECT 4000 x Width*2, OFFSET -2000 0, ANGLE Line_Angle
                float w = ErgonObjP(i, 1);
                return CrystalInRect(p, x, y, ErgonObjP(i, 2), 1, 4000, w * 2, -2000);
            }

            return CrystalInBand(p, x, y, 0, ErgonObjP(i, 1)); // radius 100 x Circle_Size (= Circle_Scale / 100)
        }

        bool ErgonP3PointInTb(int i, float px, float py)
        {
            int k = ErgonObjKind(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (k == ErgonP3Obj.TbCircle)
            {
                float r = ErgonObjP(i, 1);
                return (px - x) * (px - x) + (py - y) * (py - y) <= r * r;
            }

            double a = ErgonObjP(i, 2) * Math.PI / 180;
            float dx = px - x, dy = -(py - y);
            float along = (float)(dx * Math.Cos(a) + dy * Math.Sin(a)), across = (float)(-dx * Math.Sin(a) + dy * Math.Cos(a));
            return Math.Abs(along) <= 3000 && Math.Abs(across) <= ErgonObjP(i, 1); // the line's corners at +-3000 (Start: Line_Length 3000)
        }

        bool ErgonP3InAnyTimeBullet(float px, float py, float z = 0)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int k = ErgonObjKind(i);

                if ((k == ErgonP3Obj.TbCircle || k == ErgonP3Obj.TbLine) && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == 1 && ErgonP3PointInTb(i, px, py))
                {
                    return true;
                }
            }

            return ErgonP3ExInTimeZone(px, py, z); // B3: EX rings 109119283 / timebomb_ex_0 109122907 (ErgonP3Ex.cs)
        }

        void ErgonP3SlowBulletsIn(int t, bool line)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] == ErgonP3Obj.Bullet && ErgonObj[b + ErgonObjRules.Cur] == 0 && ErgonP3PointInTb(t, ErgonObjX(i), ErgonObjY(i)))
                {
                    ErgonObj[b + ErgonObjRules.Cur] = 1;
                }
            }
        }

        // The expired field has already left Loop. Release only bullets outside
        // all remaining active fields, regardless of row processing order.
        void ErgonP3StandBulletsIn(int t)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] == ErgonP3Obj.Bullet && ErgonObj[b + ErgonObjRules.Cur] == 1 &&
                    ErgonP3PointInTb(t, ErgonObjX(i), ErgonObjY(i)) &&
                    !ErgonP3InAnyTimeBullet(ErgonObjX(i), ErgonObjY(i), ErgonObjP(i, 4)))
                {
                    ErgonObj[b + ErgonObjRules.Cur] = 0;
                }
            }
        }
    }
}
