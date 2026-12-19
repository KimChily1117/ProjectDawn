using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-01 hit-sync (user: "보스 전투중에 뭐에 공격해서 맞았는지 식별이 안돼"): Anima phase 2's low groups 3..6 -- Cube_Normal (attack 7),
    //  Cube_Kick (15), Cube_Attack (18), Safe_Zone (24) -- run on the server since v213 (RaidSimulation.Anima2LowB.cs) but had NO client
    //  presentation at all: the v214 client draws the groups 0..2 only. Live solo run hs-1p-anima2-162558: every hit of these groups arrived
    //  with nothing on screen but the boss's body (Research/hit-sync-20261201/NOTES.md).
    // This file is the first step: the source [CREATE SIMPLE WARNING]s of those objects, drawn with the original SystemSimpleWarning layers
    //  (RaidDemoApp.SimpleWarning.cs) from the objects' own state -- sizes / times / colours are the act data quoted in
    //  Research/anima-p2-20261119/P2-LOW-A7 / A15 / A18 / A24-*-SPEC.md and in the server file's "Client contract".
    // NOT drawn yet (their ANIs are not imported -- needs the importer round on the DNF install; nothing is substituted): the cubes, golden
    //  lines (ScreenAttack / ScreenGuided art, the lines' own Start / Loop / End are their cue in the source), booms, Safe_Zone's ring / floor
    //  generators (the safe circle itself), HSBC / flash. Until then those hits still have no body of their own; the F2 hit-source overlay
    //  (RaidDemoApp.HitSync.cs) names them.
    // Readings, as the specs mark them: a warning without [DESTROY WHEN ACTION CHANGE] in the quoted data lives its TIME + POST TIME; the
    //  antimatter warnings are drawn for the custom_00 action only (its start tick is the object's StateStartTick; the next action's start
    //  replaces it in the live state).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
          // called from DrawAnima2Ground's SIMPLE WARNING pass (floor layer, Clositer_Red = tone 0, GREEN = tone 3)
            void DrawAnima2LowBWarnings()
            {
                var list = A.sim.EldirObjects;
                int local = A.net != null ? A.net.LocalPlayerId : -1;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2NormalBigCube:
                            { // bigcube_parring basic ON SET: BOX POS XY PARENT 0 PARENT 0, SIZE 2000 58, TIME 2000, POST 950, ROTATE ANGLE o:plusangle (18), Clositer_Red
                                float age = A.PnsLife(o);

                                if (age > 2.95f)
                                {
                                    break;
                                }

                                var start = o.State == 0
                                    ? (Vector2)o.Position
                                    : (Vector2)o.Anchor; // the cube's place when it was made (State 1 slides from Anchor)
                                float rad = o.Hp * Mathf.Deg2Rad; // positive angle = up the screen (P2-LOW-A7 4-2: a band tilted 18 degrees up to the right)
                                var mid = A.ScreenAt(A2Off(start, 1000f * Mathf.Cos(rad), -1000f * Mathf.Sin(rad)), 0);
                                var saved = A.MapSpace(mid);
                                RotateLocal(-o.Hp, mid);
                                A.DrawSimpleWarningBox(mid, 2000, 58, age, 2f, .95f, 0);
                                GUI.matrix = saved;
                                break;
                            }
                        case NabelObjectiveKind.Anima2NormalGuide: // ScreenGuided custom_00: CIRCLE SIZE 200, TIME 100000, [NO GAUGE], COLOR GREEN, [ONLY TARGET CLIENT] (its seat's player)
                            if (o.State == 1 && o.OwnerId == local)
                            {
                                A.DrawSimpleWarningCircleAt(A.ScreenAt(o.Position, 0), 200, 0, Mathf.Clamp01(A.PnsAge(o) / SwAppear), 1, 3);
                            }

                            break;
                        case NabelObjectiveKind.Anima2KickAnti: // attack_4 antimatter custom_00: CIRCLE POS XY TARGET 0 TARGET 0, SIZE 300 x o:scale (450), TIME 1100, POST 200
                            if (o.State == 1)
                            {
                                A.DrawSimpleWarningCircle(A.ScreenAt(o.Position, 0), 300f * o.Hp, A.PnsAge(o), 1.1f, .2f, 0);
                            }

                            break;
                        case NabelObjectiveKind.Anima2AttackAnti: // attack_6 antimatter custom_00: SIZE 300 x o:scale (360), TIME o:warning_time - 500 (900), POST 200
                            if (o.State == 1)
                            {
                                A.DrawSimpleWarningCircle(
                                    A.ScreenAt(o.Position, 0),
                                    300f * o.Hp,
                                    A.PnsAge(o),
                                    Mathf.Max(.1f, (o.Variant - 500) / 1000f),
                                    .2f,
                                    0);
                            }

                            break;
                        case NabelObjectiveKind.Anima2KickMini:
                        case NabelObjectiveKind.Anima2AttackMini: // anticube: at every hop's start CIRCLE SIZE 300 at the landing, TIME 800 (attack_4) / 1000 (attack_6), POST 200
                            if ((o.Progress & 1) != 0 && o.NextActionTick > 0)
                            {
                                A.DrawSimpleWarningCircle(
                                    A.ScreenAt(o.Destination, 0),
                                    300,
                                    (A.PresentationVisualTick - o.SlashReadyTick) / 60f,
                                    o.NextActionTick / 1000f,
                                    .2f,
                                    0);
                            }

                            break;
                        case NabelObjectiveKind.Anima2AttackBig: // attack_6 bigcube basic ON SET: CIRCLE SIZE 600, TIME o:delay_time (3000), POST 200, FOLLOWING + CIRCLE SIZE 400 [NO GAUGE]
                            if (o.State == 0)
                            {
                                var at = A.ScreenAt(o.Position, 0);
                                float age = A.PnsLife(o);
                                A.DrawSimpleWarningCircle(at, 600, age, Mathf.Max(.1f, o.Hp / 1000f), .2f, 0);
                                A.DrawSimpleWarningCircleAt(at, 400, 0, Mathf.Clamp01(age / SwAppear), 1, 0);
                            }
                            break;
                        case NabelObjectiveKind.Anima2SafeLaser:
                            { // laser_warning custom_00 first pass: BOX POS XY PARENT -1500 PARENT 0, SIZE 5000 o:attack_y (150), TIME 3500, POST 2000, FOLLOWING TARGET FALSE TRUE
                                if (o.State < 1)
                                {
                                    break;
                                }

                                float age = A.PnsLife(o) - 1f / 60f;

                                if (age < 0 || age > 5.5f)
                                {
                                    break;
                                }

                                int f = o.Direction < 0 ? -1 : 1;
                                var mid = A.ScreenAt(
                                    A2Off(o.Position, f * 1000f, 0),
                                    0); // from 1500 px behind it, 5000 px forward: the centre is 1000 px in front
                                var saved = A.MapSpace(mid);
                                A.DrawSimpleWarningBox(mid, 5000, o.Hp > 0 ? o.Hp : 150, age, 3.5f, 2f, 0);
                                A.DrawSimpleWarningBox(
                                    mid,
                                    5000,
                                    80,
                                    age,
                                    3.5f,
                                    2f,
                                    0,
                                    true); // 2026-12-01 r2: the same behaviour's second warning (pobj 453548 000250): same POS / TIME / POST, SIZE 5000 80, [NO GAUGE] -- was missing
                                GUI.matrix = saved;
                                break;
                            }
                    }
                }
            }
        }
    }
}
