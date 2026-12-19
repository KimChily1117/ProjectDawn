using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 은자 에르곤 극 1페이즈 stage 3 -- the moon-stone objects of RaidSimulation.ErgonObj (RaidSimulation.ErgonPillars.cs /
        //  ErgonMains.cs) on the same presenter slots as ErgonPresenter.Objects.cs / Objects2.cs (Warnings / CoverEffects; map space through
        //  MapSpace, sizes in map px, arcs in the engine's circle-space angles). Each warning is the object's own [CREATE SIMPLE WARNING]
        //  (dump/objects-annotated.txt):
        //   - groundcrashrock Basic T4 FRAME 1 (warning 1): CIRCLE 900 TIME 1700 POST 200
        //   - fallingcrashrock Basic T3 FRAME 1: CIRCLE 900 TIME o:warning POST 200
        //   - targetingcrashrock Basic: CIRCLE 500 TIME 2300 POST 200 and CIRCLE 250 TIME 0 POST 1300, both FOLLOWING TARGET (the row follows
        //     its player for 1300 ms in the sim)
        //   - straightcrashrock BasicStraight T1 FRAME 2: CIRCLE 900 TIME 2000 POST 200
        //   - emblemfinder_extreme Loop: ARC RING 300 x 72, ARC RING SIZE 100, TIME 0 POST 3000, COLOR GREEN, toward the hidden gimmick
        //     monster (TIME FOR ARC ANGLE TO FOLLOW TARGET 60000) -- drawn only for the marked (local) player
        //  Visibility (per local player): ergon_hiddengimmick 109016955 is drawn while Incoming / Stay only for the player its T6 recorded
        //  (sim row Aux2 = that player id + 1, a marked player within 250); Last / Last_Explosion are drawn for everyone.
        //  PROJECT RULES (STAGE3.md): wildcannoncrashrock's warning is the meetpoint's (not dumped as a row): CIRCLE 900 TIME 2000 POST 200 at
        //  the meeting point, ending on the explosion (2500 after the throw); the crash rock's z (450 at the boss, QUINT IN to 0 over the throw)
        //  is drawn as a screen height; the pillar / direct-pillar 30 s TARGET CASTING gauges and the pillar Explosion's 3000 x 3000 hit
        //  are not drawn (four uGUI gauge slots; no warning in the data); the finder's personal MY CASTING gauge face
        //  (HermitErgon_bar.img 11, USE FACELESS FRAME) is not imported: drawn faceless.
        internal sealed partial class ErgonPresenter
        {
            float ErStateMs(RaidSimulation sim, int i) => (sim.TickIndex - sim.ErgonObjField(i, ErgonObjRules.Aux)) * 1000f / 60f + A.PresentationExtrapolation() * 1000f;

            bool ErgonLocalOwns(RaidSimulation sim, int i) => A.net != null && sim.ErgonObjField(i, ErgonObjRules.Aux2) - 1 == A.net.LocalPlayerId;

            // Composed atlas frames include sublayer changes, so their indices cannot
            // stand in for action frames. Keep the action clocks from the base manifest.
            const float FallingWarningSec = .6f, StraightWarningSec = 2.15f;
            const float StraightBasicMs = 3430f, FinderLoopMs = 240f;

            // true when the kind is a stage-3 kind (drawn here)
            bool DrawErgonWarning3(RaidSimulation sim, int i, int k, Vector2 at, float age, int dir, float x, float y)
            {
                float P(int n) => sim.ErgonObjP(i, n);

                switch (k)
                {
                    case ErgonObjRules.GroundCrash:
                        if ((int)P(0) == 1)
                        {
                            A.DrawSimpleWarningCircle(at, 900, age - .6f, 1.7f, .2f, 0);
                        }

                        return true;
                    case ErgonObjRules.FallingCrash:
                    {
                        A.DrawSimpleWarningCircle(at, 900, age - FallingWarningSec, Mathf.Max(.001f, P(0) / 1000f), .2f, 0);
                        return true;
                    }
                    case ErgonObjRules.TargetCrash:
                        A.DrawSimpleWarningCircle(at, 500, age, 2.3f, .2f, 0);
                        A.DrawSimpleWarningCircle(at, 250, age, .001f, 1.3f, 0, true);
                        return true;
                    case ErgonObjRules.StraightCrash:
                    {
                        A.DrawSimpleWarningCircle(at, 900, age - StraightWarningSec, 2f, .2f, 0);
                        return true;
                    }
                    case ErgonObjRules.CannonCrash:
                    {
                        if ((int)P(0) != 1)
                        {
                            return true;
                        }

                        float boom = (float)RaidSimulation.ErgonWildThrowAt(P(5)) + 2500;
                        float ex = P(6) + P(3) * dir;
                        A.DrawSimpleWarningCircle(at + new Vector2(ex - x, P(7) - y), 900, age - (boom - 2000) / 1000f, 2f, .2f, 0);
                        return true;
                    }
                    case ErgonObjRules.Finder:
                    {
                        int arcTick = sim.ErgonObjField(i, ErgonObjRules.Hit);

                        if (arcTick >= 0 && ErgonLocalOwns(sim, i) && sim.ErgonObjField(i, ErgonObjRules.Cur) == ErgonObjRules.FLive)
                        {
                            float arcAge = (sim.TickIndex - arcTick) / 60f + A.PresentationExtrapolation();
                            float heading = RaidSimulation.ErgonWorldAngle(sim.ErgonObjField(i, ErgonObjRules.Cnt) / 10f, 1);
                            A.DrawSimpleWarningArc(at, 300, 100, heading, 72, arcAge, .001f, 3f, 3, false); // GREEN = tone 3
                        }

                        return true;
                    }
                    case ErgonObjRules.Pillar:
                        if (sim.ErgonObjField(i, ErgonObjRules.Cur) == ErgonObjRules.PLoop
                            && A.net != null && sim.ErgonFinderOf(A.net.LocalPlayerId) < 0)
                            A.DrawSimpleWarningCircleAt(at, RaidSimulation.ErgonPillarRadius * 2, 0, 1, 1, 4, true);
                        return true;
                    case ErgonObjRules.Hidden:
                        int hidden = sim.ErgonObjField(i, ErgonObjRules.Cur);
                        if (ErgonLocalOwns(sim, i) && (hidden == ErgonObjRules.HIncoming || hidden == ErgonObjRules.HStay))
                            A.DrawSimpleWarningCircleAt(at, RaidSimulation.ErgonHiddenRadius * 2, 0, 1, 1, 3, true);
                        return true;
                    case ErgonObjRules.CrashRock:
                    case ErgonObjRules.EnergyExp:
                    case ErgonObjRules.PillarDirect:
                    case ErgonObjRules.FloorZone:
                        return true;
                }

                return DrawErgonWarning4(sim, i, k, at, age, dir, x, y); // p1done kinds 30..36 (ErgonPresenter.Field.cs)
            }

            static string PillarClip(int state)
            {
                switch (state)
                {
                    case ErgonObjRules.PBasic: return "ergon_pillar_start";
                    case ErgonObjRules.PDimmed: return "ergon_pillar_dimmed";
                    case ErgonObjRules.PWaitEnd: return "ergon_pillar_waitend";
                    case ErgonObjRules.PDamage: return "ergon_pillar_hit";
                    case ErgonObjRules.PEnd:
                    case ErgonObjRules.PDestroy: return "ergon_pillar_end";
                    case ErgonObjRules.PExplosion: return "ergon_pillar_explosion";
                    default: return "ergon_pillar_loop"; // Loop / Loop_NoCasting (and Change: the same Loop.ani)
                }
            }

            // refvideo (2026-12-12, Research/ergon-extreme-20261211/refvideo/REFCOMPARE.md R4): the emblempillar's pattern MARK (the leaf / wind
            //  / ergon emblem above each pillar; reference 4:50 / 4:54, refcompare/r4-pillar-mark-*.png). emblempillar actions
            //  (dump/objects-annotated.txt): Basic T1 FRAME 0 Pattern/Start/<type>Pattern_05.ani, Loop T3 ON SET Pattern/Loop/<type>Pattern_03.ani,
            //  Damage / Loop_Dimmed Pattern/Loop_Dimmed/<type>Pattern_03.ani, End / Destroy Pattern/End/<type>Pattern_00.ani, each [POS] TARGET 0
            //  TARGET 1 TARGET 190, DIRECTION RIGHT, DESTROY WHEN ACTION CHANGE (Loop_NoCasting / Wait_End / Explosion make none). The type is
            //  the sim's P0 (ErgonSpawnPillar: action_index 1 leaf -> 0, 2 wind -> 1, 3 ergon -> 2). Composed "_full" clips
            //  (manifest_layers.json), already imported, were not drawn before.
            //  PROJECT RULE: the multi-mark Basic behaviours B4..B7 (two marks 45 px apart, o:type 2 / 3 pillars) are not drawn: phase 1 only
            //  spawns type 1 pillars (one mark).
            static readonly string[] ErgonMarkType = { "leaf", "wind", "ergon" };
            static readonly string[] ErgonMarkKind = { "start_{0}pattern_05", "loop_{0}pattern_03", "loop_dimmed_{0}pattern_03", "end_{0}pattern_00" };
            static string[,] ergonMarkIds; // [kind, type] clip ids, built once (no per-frame strings)

            void DrawErgonPillarMark(RaidSimulation sim, int i, int state, float sms, float x, float y)
            {
                int type = (int)sim.ErgonObjP(i, 0);

                if (type < 0 || type > 2)
                {
                    return;
                }

                int kind;

                switch (state)
                {
                    case ErgonObjRules.PBasic: kind = 0; break;
                    case ErgonObjRules.PLoop: kind = 1; break;
                    case ErgonObjRules.PDamage:
                    case ErgonObjRules.PDimmed: kind = 2; break;
                    case ErgonObjRules.PEnd:
                    case ErgonObjRules.PDestroy: kind = 3; break;
                    default: return;
                }

                if (ergonMarkIds == null)
                {
                    ergonMarkIds = new string[ErgonMarkKind.Length, ErgonMarkType.Length];

                    for (int a = 0; a < ErgonMarkKind.Length; a++)
                    {
                        for (int b = 0; b < ErgonMarkType.Length; b++)
                        {
                            ergonMarkIds[a, b] = "ergon_a_emblempillar_pattern_" + string.Format(ErgonMarkKind[a], ErgonMarkType[b]) + "_full";
                        }
                    }
                }

                ErFull(ergonMarkIds[kind, type], sms / 1000f, A.ScreenAt(RaidSimulation.ErgonAt(x, y), 190), 1, kind == 1 || kind == 2);
            }

            static bool PillarLoops(int state) => state == ErgonObjRules.PLoop || state == ErgonObjRules.PNoCast || state == ErgonObjRules.PDimmed
                || state == ErgonObjRules.PWaitEnd;

            // true when the kind is drawn here
            bool DrawErgonCover3(RaidSimulation sim, int i, int k, float ms, float x, float y, int dir)
            {
                float sms = ErStateMs(sim, i);
                // The targeted rock's start action begins at 2300 ms and its rise at frame 1 (+150).
                if (k == ErgonObjRules.GroundCrash || k == ErgonObjRules.FallingCrash ||
                    k == ErgonObjRules.TargetCrash || k == ErgonObjRules.CannonCrash)
                {
                    float rise = ms - (k == ErgonObjRules.TargetCrash ? 2450f : 1200f);
                    if (rise >= 0f && rise < 900f)
                        ErFull(RockRiseFront, rise * .001f, ErScreen(x, y + 1), dir, false);
                }

                switch (k)
                {
                    case ErgonObjRules.GroundCrash:
                        if (ms < 1400)
                        {
                            A.DrawEffect("ergon_groundcrash_basic", ms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon_groundcrash_loop", (ms - 1400) / 1000f, ErScreen(x, y), 1f, 1, Color.white, true);
                        }

                        return true;
                    case ErgonObjRules.FallingCrash:
                        A.DrawEffect("ergon_falling_basic", ms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        return true;
                    case ErgonObjRules.TargetCrash:
                        if (ms < 2300)
                        {
                            A.DrawEffect("ergon_targeting_base", ms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon_targeting_start", (ms - 2300) / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        }

                        return true;
                    case ErgonObjRules.CrashRock:
                    {
                        int state = sim.ErgonObjField(i, ErgonObjRules.Aux2);

                        if (state == ErgonObjRules.CExplosion)
                        {
                            A.DrawEffect("ergon_crashrock_explosion", sms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        }
                        else if (state == ErgonObjRules.CThrow)
                        {
                            float u = Mathf.Clamp01((sms - 200) / 310f), q = Mathf.Pow(u, 5);
                            A.DrawEffect("ergon_crashrock_throw", sms / 1000f, A.ScreenAt(RaidSimulation.ErgonAt(x, y), 450 * (1 - q)), 1f, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon_crashrock_basic", sms / 1000f, A.ScreenAt(RaidSimulation.ErgonAt(x, y), 450), 1f, dir, Color.white, false);
                        }

                        return true;
                    }
                    case ErgonObjRules.CannonCrash:
                    case ErgonObjRules.StraightCrash:
                    {
                        int state = sim.ErgonObjField(i, ErgonObjRules.Aux2);
                        bool straight = k == ErgonObjRules.StraightCrash;

                        if (state == ErgonObjRules.CExplosion)
                        {
                            A.DrawEffect("ergon_crashrock_explosion", sms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                            return true;
                        }

                        float throwAt = straight
                            ? (sim.ErgonObjField(i, ErgonObjRules.Cnt) > 0 ? (sim.ErgonObjField(i, ErgonObjRules.Cnt) - sim.ErgonObjField(i, ErgonObjRules.Born)) * 1000f / 60f : float.MaxValue)
                            : (float)RaidSimulation.ErgonWildThrowAt(sim.ErgonObjP(i, 5));
                        string basic = straight ? "ergon_wildcannon_basicstraight" : "ergon_wildcannon_basic";
                        float basicMs = straight ? StraightBasicMs : 1400;

                        if (ms >= throwAt)
                        {
                            A.DrawEffect("ergon_wildcannon_throw", (ms - throwAt) / 1000f, ErScreen(x, y), 1f, dir, Color.white, true);
                        }
                        else if (basicMs > 0 && ms < basicMs)
                        {
                            A.DrawEffect(basic, ms / 1000f, ErScreen(x, y), 1f, dir, Color.white, false);
                        }
                        else
                        {
                            A.DrawEffect("ergon_wildcannon_loop", (ms - Mathf.Max(0, basicMs)) / 1000f, ErScreen(x, y), 1f, dir, Color.white, true);
                        }

                        return true;
                    }
                    case ErgonObjRules.EnergyExp:
                        if (ms >= 2650)
                        {
                            A.DrawEffect("ergon_energy_expl", (ms - 2650) / 1000f, ErScreen(sim.ErgonObjP(i, 0), sim.ErgonObjP(i, 1)), 1f, 1, Color.white, false);
                        }
                        else if (ms >= 1200)
                        {
                            A.DrawEffect("ergon_energy_warn", (ms - 1200) / 1000f, ErScreen(sim.ErgonObjP(i, 0), sim.ErgonObjP(i, 1)), 1f, 1, Color.white, false);
                        }

                        return true; // Basic = dummy.ani: nothing while it flies (0..1200)
                    case ErgonObjRules.Pillar:
                    case ErgonObjRules.PillarDirect:
                    {
                        int state = sim.ErgonObjField(i, ErgonObjRules.Cur);
                        string clip = k == ErgonObjRules.PillarDirect && state == ErgonObjRules.PBasic ? "ergon_pillar_direct" : PillarClip(state);
                        var at = ErScreen(x, y);
                        float seconds = sms * .001f;
                        // The explosion is stored at 40% and has no base-id alias. Draw its
                        // full premultiplied layers with inverse scale, preserving the base fallback.
                        if (state != ErgonObjRules.PExplosion || !ErFull(MoonExplosion, seconds, at, 1, false))
                            A.DrawEffect(clip, seconds, at, 1f, 1, Color.white, PillarLoops(state));
                        if (state == ErgonObjRules.PBasic && k == ErgonObjRules.Pillar && seconds < 1.05f)
                            ErFull(MoonLight, seconds, at, dir, false);
                        if (state == ErgonObjRules.PEnd)
                            ErFull(MoonEnd, seconds, at, dir, false);

                        if (k == ErgonObjRules.Pillar)
                        {
                            DrawErgonPillarMark(sim, i, state, sms, x, y);
                        }

                        return true;
                    }
                    case ErgonObjRules.Hidden:
                    {
                        int state = sim.ErgonObjField(i, ErgonObjRules.Cur);

                        if (state == ErgonObjRules.HLast)
                        {
                            A.DrawEffect("ergon_hidden_last", sms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        }
                        else if (state == ErgonObjRules.HLastExp)
                        {
                            A.DrawEffect("ergon_hidden_lastexp", sms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                        }
                        else if (ErgonLocalOwns(sim, i))
                        {
                            if (state == ErgonObjRules.HIncoming)
                            {
                                A.DrawEffect("ergon_hidden_incoming", sms / 1000f, ErScreen(x, y), 1f, 1, Color.white, false);
                            }
                            else
                            {
                                A.DrawEffect("ergon_hidden_stay", sms / 1000f, ErScreen(x, y), 1f, 1, Color.white, true);
                            }
                        }

                        return true;
                    }
                    case ErgonObjRules.Finder:
                    {
                        // p1check: the body is a BOTTOM-layer picture (emblemfinder_extreme.obj [layer] bottom): GroundObjects draws it
                        //  (DrawErgonFinderBody); the personal casting gauge is a gauge over the player, so it stays here
                        var owner = sim.Players.Find(p => p.Id == sim.ErgonObjField(i, ErgonObjRules.Aux2) - 1);

                        if (sim.ErgonObjField(i, ErgonObjRules.Cur) == ErgonObjRules.FLive && owner != null && ErgonLocalOwns(sim, i))
                        { // B6 MY CASTING GAUGE: TIME o:timer + 1116, red reverse, faceless (the bar's IMG is not imported)
                            float total = sim.ErgonObjP(i, 0) + ErgonObjRules.FinderGaugeExtraMs;
                            A.StampUrWorldGauge(A.ScreenAt(owner.Position, 0), 0, 1f - Mathf.Clamp01(sms / total), new Color32(255, 0, 0, 255), "길을 찾는 중"); // <7::Ergon_Phase_1_MoonStone_Radar>
                        }

                        return true;
                    }
                    case ErgonObjRules.FloorZone:
                        return true; // WarnRing / Warn precede the active floor in ErgonPresenter.Impacts.cs
                }

                return DrawErgonCover4(sim, i, k, ms, x, y, dir); // p1done kinds 30..36 (ErgonPresenter.Field.cs)
            }

            // p1check: emblemfinder_extreme's own clips at the marked player's feet, in the ground band (ErgonPresenter.Field.cs GroundObjects)
            void DrawErgonFinderBody(RaidSimulation sim, int i)
            {
                float sms = ErStateMs(sim, i);
                int state = sim.ErgonObjField(i, ErgonObjRules.Cur);
                var owner = sim.Players.Find(p => p.Id == sim.ErgonObjField(i, ErgonObjRules.Aux2) - 1);
                var at = owner != null ? A.ScreenAt(owner.Position, 0) : ErScreen(sim.ErgonObjX(i), sim.ErgonObjY(i));

                if (state == ErgonObjRules.FLive)
                {
                    bool loop = sms >= FinderLoopMs;
                    float t = (loop ? sms - FinderLoopMs : sms) * .001f;
                    ErFull(loop ? MoonFinderLoop : MoonFinderStart, t, at + Vector2.down * A.MapFitY, 1, loop);
                    A.DrawEffect(loop ? "ergon_finder_loop" : "ergon_finder_start", t, at, 1f, 1, Color.white, loop);
                }
                else
                {
                    ErFull(MoonFinderEnd, sms * .001f, at + Vector2.down * A.MapFitY, 1, false);
                    string clip = state == ErgonObjRules.FEnd ? "ergon_finder_end" : state == ErgonObjRules.FDamageDestroy ? "ergon_finder_damagedestroy" : "ergon_finder_destroy";
                    A.DrawEffect(clip, sms / 1000f, at, 1f, 1, Color.white, false);
                }
            }
        }
    }
}
