#nullable disable
using System;
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 2페이즈 stage 1 -- the passive objects of the moon AI attacks (p2/sec-A2 §2, §5) as rows of the shared
    //  int[] ErgonObj table (kinds 40-47; RaidSimulation.ErgonObjects.cs packing / snapshot / Clone / transport are unchanged).
    //  Geometry = the phase-1 engine reading (map px, DISTANCE = trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)), CHECK ANGLE (c, w) = |c - t| <= w / 2,
    //  a left-facing object mirrors its angles a -> 180 - a). Hits: DragonHit with the object's own .atk [damage bonus]; one hit per player per
    //  object unless an object evaluates several separate windows (atk10_generator's five bands).
    //  Kinds:
    //   40 Tail      atk9_tailattack 109119132 (o:time, outer, inner, rotate, ani_scale, create_count): its ARC RING warning until o:time, then
    //                one APPEND HIT inner/2 < D < outer/2 and CHECK ANGLE rotate 110 (Atk9_TailAttack.atk bonus 300); MoonBoom display 660 ms
    //   41 Band      atk10_generator 109119126 (rotate): bands k = 0..4 at 50 k ms, 150 + 150 k < D < 300 + 150 k, CHECK ANGLE 10 + rotate 120,
    //                ZPOS < 180 -> atk7_attackobject 109119141 APPEND HIT (MoonSlashAttackObject.atk bonus 300); the row stays 860 ms (display)
    //   42 Slash     moonslash 109119138 (attack_range, scale): SET X SPEED 2000, every 30 ms D < attack_range and ZPOS < 180 x scale
    //                (MoonSlash.atk bonus 600), 2000 ms; range < 0 = MoveDummy (no hit)
    //   43 BottomExp moonbottomexp 109119184 (scale): Exp at once, D < 150, ZPOS < 180 (Atk5_BottomExp.atk bonus 300), DESTROY at 1160
    //   44 ExpGen    moonexpgenerator 109123141 (speed 2000, term 80, count 10, wait 750): CHECK TIME EX 80 REPEAT 10 IMMEDIATE -> moonexp x2 at
    //                (0, rr(-15, -10)) and (100, rr(10, 15)); DESTROY at term x count + 1000
    //   45 MoonExp   moonexp 109123140 (start rr(100, 200), wait 750): Start -> +600 Loop -> +wait Exp: D < 150, ZPOS < 180 (bonus 300), +740 DESTROY
    //   46 WarnBox   SIMPLE WARNING BOX (w, h, rot, time, post), display only
    //   47 WarnArc   SIMPLE WARNING ARC RING (outer, angle, inner, time, post, rot), display only
    //  2026-12-12 stage 2 (the sun AI, RaidSimulation.ErgonP2Sun.cs): 48 SunGen, 49 SunRing, 50 SunSlash, 51 SunFx
    public static partial class ErgonP2ObjRules
    {
        public const int Tail = 40, Band = 41, Slash = 42, BottomExp = 43, ExpGen = 44, MoonExp = 45, WarnBox = 46, WarnArc = 47,
            SunGen = 48, SunRing = 49, SunSlash = 50, SunFx = 51, First = 40, Last = 78; // 2026-12-12 stage 3: 52-62 (RaidSimulation.ErgonP2Mains.cs), stage 4: 63-78 (RaidSimulation.ErgonP2Mains2.cs)
        public const float BonusAttack10 = 500, BonusAttack12 = 500, BonusTail = 300, BonusBand = 300, BonusSlash = 600, BonusBottom = 300, BonusMoonExp = 300,
            // stage 2 (p2/sec-A2 §0-2 / §3): ATTACK_16 / 17 / 19 500, ATTACK_20 / 21 600, SunExp.atk 300, MoonSlashAttackObject.atk 100
            BonusAttack16 = 500, BonusAttack17 = 500, BonusAttack19 = 500, BonusAttack20 = 600, BonusAttack21 = 600, BonusSunExp = 300, BonusSunSlash = 100;
        public const int BoomShowMs = 660; // MoonBoom_Bottom.ani 660 ms (display window of an exploded tail / band)
        public const int MoonExpRadius = 150;
        public const int SlashMs = 2000, SlashHitMs = 30, BottomMs = 1160, MoonExpStartMs = 600, MoonExpEndMs = 740;
    }

    public partial class RaidSimulation
    {
        // ErgonObjStep4's fallback (RaidSimulation.ErgonField.cs): false = unknown kind (killed)
        bool ErgonObjStepP2(int i, int k, double ms, double pms, float x, float y)
        {
            switch (k)
            {
                case ErgonP2ObjRules.Tail: ErgonP2TailStep(i, ms, pms, x, y); return true;
                case ErgonP2ObjRules.Band: ErgonP2BandStep(i, ms, pms, x, y); return true;
                case ErgonP2ObjRules.Slash: ErgonP2SlashStep(i, ms, pms, x, y); return true;
                case ErgonP2ObjRules.BottomExp:
                    if (pms < 0)
                    {
                        ErgonP2Burst(i, x, y, 150, 180, ErgonP2ObjRules.BonusBottom, "ErgonP2Bottom"); // moonbottomexp atk5_bottomexp.atk: no [hit wav]
                    }

                    if (ms >= ErgonP2ObjRules.BottomMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
                case ErgonP2ObjRules.ExpGen: ErgonP2GenStep(i, ms, pms, x, y); return true;
                case ErgonP2ObjRules.MoonExp:
                {
                    float exp = ErgonMoonExpImpactMs(i);

                    if (pms < exp && ms >= exp)
                    {
                        ErgonP2Burst(i, x, y, ErgonP2ObjRules.MoonExpRadius, 180, ErgonP2ObjRules.BonusMoonExp, "ErgonP2Exp");
                    }

                    if (ms >= exp + ErgonP2ObjRules.MoonExpEndMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
                }
                case ErgonP2ObjRules.WarnBox:
                    if (ms >= ErgonObjP(i, 3) + ErgonObjP(i, 4))
                    {
                        ErgonKill(i);
                    }

                    return true;
                case ErgonP2ObjRules.WarnArc:
                    if (ms >= ErgonObjP(i, 3) + ErgonObjP(i, 4))
                    {
                        ErgonKill(i);
                    }

                    return true;
            }

            return ErgonP2SunObjStep(i, k, ms, pms, x, y); // 2026-12-12 stage 2 kinds 48-51 (RaidSimulation.ErgonP2Sun.cs)
        }

        public float ErgonMoonExpImpactMs(int i) =>
            ErgonObjP(i, 0) + ErgonP2ObjRules.MoonExpStartMs + ErgonObjP(i, 1);

        // one APPEND HIT evaluation around (x, y): D < r, ZPOS < zMax
        void ErgonP2Burst(int i, float x, float y, float r, float zMax, float bonus, string tag)
        {
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= zMax)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - x, q.y - y) < r)
                {
                    ErgonObjHit(i, p, bonus, tag);
                }
            }
        }

        void ErgonP2TailStep(int i, double ms, double pms, float x, float y)
        {
            float time = ErgonObjP(i, 0), outer = ErgonObjP(i, 1), inner = ErgonObjP(i, 2), rot = ErgonObjP(i, 3);

            if (pms < time && ms >= time)
            {
                float world = ErgonWorldAngle(rot, ErgonObjDir(i));

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    int d = ErgonEngineDistance(q.x - x, q.y - y);

                    if (d > inner * .5f && d < outer * .5f && ErgonAngleIn(ErgonEngineAngle(q.x - x, q.y - y), world, 110))
                    {
                        ErgonObjHit(i, p, ErgonP2ObjRules.BonusTail, "ErgonP2Tail");
                    }
                }
            }

            if (ms >= time + ErgonP2ObjRules.BoomShowMs)
            {
                ErgonKill(i);
            }
        }

        void ErgonP2BandStep(int i, double ms, double pms, float x, float y)
        {
            float world = ErgonWorldAngle(10 + ErgonObjP(i, 0), ErgonObjDir(i));

            for (int k = 0; k < 5; k++)
            {
                double at = 50.0 * k;

                if (!(pms < at && ms >= at))
                {
                    continue;
                }

                float lo = 150 + 150 * k, hi = 300 + 150 * k;

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) >= 180)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    int d = ErgonEngineDistance(q.x - x, q.y - y);

                    if (d > lo && d < hi && ErgonAngleIn(ErgonEngineAngle(q.x - x, q.y - y), world, 120))
                    {
                        DragonHit(p, ErgonP2ObjRules.BonusBand, "ErgonP2Band", ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Act]);
                    }
                }
            }

            if (ms >= 200 + ErgonP2ObjRules.BoomShowMs)
            {
                ErgonKill(i);
            }
        }

        // current x of a 2000 px/s mover
        public float ErgonP2MoverX(int i, double ms) => ErgonObjX(i) + ErgonObjDir(i) * 2f * (float)ms;

        void ErgonP2SlashStep(int i, double ms, double pms, float x, float y)
        {
            float range = ErgonObjP(i, 0), scale = ErgonObjP(i, 1);

            if (range > 0 && Math.Floor(ms / ErgonP2ObjRules.SlashHitMs) > Math.Floor(Math.Max(0, pms) / ErgonP2ObjRules.SlashHitMs))
            {
                float cx = ErgonP2MoverX(i, ms);

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) >= 180 * scale)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);

                    if (ErgonEngineDistance(q.x - cx, q.y - y) < range)
                    {
                        ErgonObjHit(i, p, ErgonP2ObjRules.BonusSlash, "ErgonP2Slash");
                    }
                }
            }

            if (ms >= ErgonP2ObjRules.SlashMs)
            {
                ErgonKill(i);
            }
        }

        void ErgonP2GenStep(int i, double ms, double pms, float x, float y)
        {
            float term = ErgonObjP(i, 1), count = ErgonObjP(i, 2), wait = ErgonObjP(i, 3);
            int dir = ErgonObjDir(i);

            for (int n = 0; n < (int)count; n++)
            {
                double at = term * n;

                if (pms < at && ms >= at)
                {
                    float cx = ErgonObjX(i) + dir * 2f * (float)at;
                    ErgonSpawn(ErgonP2ObjRules.MoonExp, cx, y + ErRr(-15, -10), dir, ErRr(100, 200), wait);
                    ErgonSpawn(ErgonP2ObjRules.MoonExp, cx + 100 * dir, y + ErRr(10, 15), dir, ErRr(100, 200), wait);
                }
            }

            if (ms >= term * count + 1000)
            {
                ErgonKill(i);
            }
        }
    }
}
