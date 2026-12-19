using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v87 fire_normal_3 buildings (building.obj) from the original art (Resources/NabelBuilding, Tools/ImportNabelBuildingArt.py):
    //  Animation/Building/Loop.ani (Defence_Min.img frame 1 at IMAGE POS -94,-224), basic.act TELEPORT z 700 + start.act 150 ms
    //  drop, loop.act GREEN BOX 300 x 80 warning (NO GAUGE), exp.act: Exp/DefenceMinExFire_12.ani (frame 5 for 3240 ms, 60 ms
    //  tinted 40,15,0, then gone) while the object moves 200 px away from the map centre in 1000 ms (ACCEL).
    //  Not imported yet: the explosion ANIs that exp.act creates (CREATE_ANIMATION / CREATE_EXP_ANIMATION).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            [Serializable]
            class NbDoc
            {
                public BkEffect[] effects;
                public NfClip[] clips;
            }
            readonly Dictionary<string, NfClip> nbClips = new Dictionary<string, NfClip>();
            Sheet nbSheet;
            bool nbLoaded;

            // v88 heatarea (fire middle): the two 2000 x 3000 fields at 40 degrees beside the target. The original FireAreaLoop ANI
            //  (DistortFractalMap.img + distortion) is not imported yet; until then the fields are shown with the original
            //  SIMPLE WARNING box layers (Clositer_Red, no gauge) so the hit area is never invisible. See the direction doc.
            // v89: heatarea objects FOLLOW the target at x -200 (o:angle 40) and x +200 (o:angle 220); start.act (Start ani, 550 ms
            //  until loop.act) then loop.act [MOTION] FireAreaLoop_00 + _01.._29, SET ROTATE BY RADIAN o:angle. commontargetmark on the
            //  target: start (1200 ms) -> loop. Composed from the original stacks (Tools/AlsCompose.py), premultiplied atlases.
            void DrawNabelHeatAreas()
            {
                if (A.sim == null
                    || A.sim.NabelHeat == null
                    || A.sim.NabelHeat[0] < 0
                    || A.sim.NabelHeat[0] >= A.sim.Players.Count
                    || A.sim.TickIndex >= A.sim.NabelHeat[2])
                {
                    return;
                }

                A.LoadNabelFire();
                var target = A.ScreenPoint(A.sim.Players[A.sim.NabelHeat[0]].Position);
                float markAge = (A.sim.TickIndex - (A.sim.NabelHeat[1] - 180)) / 60f; // commontargetmark from fire_middle_0 start (heat objects at +3000 ms)
                if (markAge >= 0)
                {
                    if (markAge < 1.2f)
                    {
                        A.NfDraw("nf_target_start", markAge, target, 1, 1, false);
                    }
                    else
                    {
                        A.NfDraw("nf_target_loop", markAge - 1.2f, target, 1, 1, true);
                    }
                }

                float age = (A.sim.TickIndex - A.sim.NabelHeat[1]) / 60f;

                if (age < 0)
                {
                    return;
                }

                for (int side = 0; side < 2; side++)
                {
                    var c = target + new Vector2(side == 0 ? -200 : 200, 0);
                    float angle = side == 0 ? RaidSimulation.NabelHeatAngle : RaidSimulation.NabelHeatAngle + 180;
                    var saved = GUI.matrix;
                    RotateLocal(-angle, c);

                    if (age < 1.07f)
                    {
                        A.NfDraw("nf_heat_start", age, c, 1, 1, false);
                    }

                    if (age >= .55f)
                    {
                        A.NfDraw("nf_heat_loop", age - .55f, c, 1, 1, true);
                    }

                    GUI.matrix = saved;
                }
            }

            void DrawNabelBuildings()
            {
                DrawNabelHeatAreas();

                if (A.sim == null || A.sim.NabelBuildings == null || A.sim.NabelBuildings.Count < 5)
                {
                    return;
                }

                if (!nbLoaded)
                {
                    nbLoaded = true;
                    var doc = Resources.Load<TextAsset>("NabelBuilding/manifest");

                    if (doc != null)
                    {
                        var d = JsonUtility.FromJson<NbDoc>(doc.text);

                        foreach (var e in d.effects)
                        {
                            nbSheet = A.GetSheet(e.resource, e.width, e.height, e.frames);
                        }

                        foreach (var c in d.clips)
                        {
                            nbClips[c.name] = c;
                        }
                    }
                }

                if (nbSheet == null || nbSheet.Texture == null)
                {
                    return;
                }

                NfClip loop, exp;

                if (!nbClips.TryGetValue("loop", out loop) || !nbClips.TryGetValue("exp", out exp))
                {
                    return;
                }

                var b = A.sim.NabelBuildings;

                for (int i = 0; i + 4 < b.Count; i += 5)
                {
                    float x = b[i], y = b[i + 1];
                    int spawn = (int)b[i + 2], boom = (int)b[i + 3], value = (int)b[i + 4];

                    if (A.sim.TickIndex < spawn)
                    {
                        continue;
                    }

                    float sinceSpawn = (A.sim.TickIndex - spawn) / 60f * 1000f, sinceBoom = (A.sim.TickIndex - boom) / 60f * 1000f;

                    if (sinceBoom < 0 && sinceSpawn >= 150)
                    { // loop.act safe box
                      // v92 loop.act GREEN BOX 300 x 80 with [DIRECTION] away from Nabel: the strip from the building to 300 px behind it
                        float len = RaidSimulation.NabelBuildingSafeLength; // lane to the map edge (see NabelBuildingSafeLength for the footage measurement)
                        var c = A.ScreenPoint(NabelArena.ToWorld(x + len * .5f * RaidSimulation.NabelBuildingSafeDir(x, value), y));
                        A.DrawSimpleWarningBox(c, len, 80, 1f, 1000f, .2f, 3, true);
                    }

                    bool middle = value >= 100; // fire_middle_0_0 building: NotSafe after the tick, no explosion
                    NfClip clip = sinceBoom >= 0 && !middle ? exp : loop;
                    int f = 0;
                    Color tint = Color.white;

                    if (sinceBoom >= 0 && !middle)
                    {
                        float acc = 0;
                        f = -1;

                        for (int k = 0; k < clip.delays.Length; k++)
                        {
                            if (sinceBoom < acc + clip.delays[k])
                            {
                                f = k;
                                break;
                            }

                            acc += clip.delays[k];
                        }

                        if (f < 0 || f >= 3)
                        {
                            continue;
                        }

                        if (f == 2)
                        {
                            tint = new Color32(40, 15, 0, 255);
                        }

                        x = RaidSimulation.NabelBuildingExpX(x, sinceBoom / 1000f);
                    }

                    int row;

                    if (!nbSheet.ByFrame.TryGetValue(clip.frames[f], out row))
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(NabelArena.ToWorld(x, y));
                    at.y -= Mathf.Lerp(700, 0, Mathf.Clamp01(sinceSpawn / 150f));

                    if (sinceBoom >= 0 && !middle)
                    { // exp.act: Exp/DefenceMinExFire_00 stack (BOTTOM, follows the building) from the action start,
                        A.LoadNabelFire();                 //  frame 2 (3240 ms) Dummy/DefenceMinExFire_11 burst + DashLine_05 (SCALE -1 1) at frame 0
                        A.NfDraw("nf_building_exp", sinceBoom / 1000f, at, 1, 1, false);

                        if (sinceBoom >= 3240)
                        {
                            A.NfDraw("nf_building_boom", (sinceBoom - 3240) / 1000f, at, 1, 1, false);
                        }

                        if (sinceBoom < 450)
                        {
                            A.NfDraw("nf_dash", sinceBoom / 1000f, at, 1, -1, false);
                        }
                    }

                    var saved = GUI.matrix;

                    if (value % 2 == 1 && !middle)
                    {
                        GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), at); // FIX DIRECTION LEFT for odd values
                    }

                    DrawRow(nbSheet, row, at + new Vector2(clip.px[f], clip.py[f]), nbSheet.Rows[row + 5], nbSheet.Rows[row + 6], 1, tint);
                    GUI.matrix = saved;
                }
            }
        }
    }
}
