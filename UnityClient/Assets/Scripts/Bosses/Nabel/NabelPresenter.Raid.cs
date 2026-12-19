using System;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
          // phase 5i: 20 lines moved to RaidDemoApp.NabelShared.cs
          // Phase 4.5: the base colours and map pictures of the Nabel floors are GameObjects (dungeon maps "nabel-*", chosen by PickNabelFloor in
          //  RaidDemoApp.FloorView.cs); this draws what each floor puts above its picture. Returns false only when this is not Nabel.
            internal bool DrawNabelFloor(FloorPick pick)
            {
                if (!A.sim.IsNabel)
                {
                    return false;
                }

                switch (pick.Kind)
                {
                    case FloorKind.NabelBan:
                        DrawNabelBanFloorOver();
                        return true; // v94 banish rooms (maps 100012635 / 100012636)
                    case FloorKind.NabelField:
                        A.DrawNabelFieldFloorOver();
                        return true; // v97 raid field rooms + the boss gate
                    case FloorKind.NabelPhase1:
                        DrawNabelPhase1FloorOver();
                        return true; // v109 phase-1 arena: source map 100012634
                    case FloorKind.NabelAnima: // v128 Anima phase 1: source map anima/100012613 at 1:1 (Tools/ComposeAnimaMap.py, canvas top = map y -300)
                        using (A.FxSlow())
                        {
                            A.AnimaView.DrawAnimaPathFloor();
                            A.AnimaView.DrawAnimaFindFloor();
                        }
                        return true;
                    case FloorKind.NabelAnima2: // v132 Anima phase 2: source map anima/100012614 at 1:1 (Tools/ComposeAnimaMap.py, canvas top = map y -300)
                        using (A.FxSlow())
                        {
                            A.AnimaView.DrawAnimaPathFloor();
                            A.AnimaView.DrawAnimaFindFloor();
                        }
                        if (A.sim.NabelCoopRooms)
                        { // the personal-room doors at the movable box's edges
                            A.DrawRoomDoor(-1, 0, RaidSimulation.AnimaFindPixelToWorld(70, 412), "◀");
                            A.DrawRoomDoor(1, 0, RaidSimulation.AnimaFindPixelToWorld(1498, 412), "▶");
                            A.DrawRoomDoor(0, -1, RaidSimulation.AnimaFindPixelToWorld(778, 250), "▲");
                            A.DrawRoomDoor(0, 1, RaidSimulation.AnimaFindPixelToWorld(778, 560), "▼");
                        }
                        return true;
                    case FloorKind.NabelEldir: // v132 Eldir: source maps eldirh/100012615 (phase 1) / 100012620 (the prototype) at 1:1; v204 Frenzy corner rooms, v205 Tower_Calling edge rooms
                        if (A.sim.NabelCoopRooms)
                        { // the personal-room doors at the movable box's edges
                            A.DrawRoomDoor(-1, 0, RaidSimulation.EldirMap(60, 340), "◀");
                            A.DrawRoomDoor(1, 0, RaidSimulation.EldirMap(1510, 340), "▶");
                            A.DrawRoomDoor(0, -1, RaidSimulation.EldirMap(785, 215), "▲");
                            A.DrawRoomDoor(0, 1, RaidSimulation.EldirMap(785, 468), "▼");
                        }
                        return true;
                    case FloorKind.NabelArena: // v76 source map 100012638 at 1:1 (composed: Tools/ComposeBakalRaidMap.py, canvas top = map y -300)
                        DrawNabelParryFlash();
                        using (A.FxSlow())
                        {
                            DrawNabelFireFxFloor();
                            DrawNabelBuildings();
                            DrawNabelFireMain2Floor();
                            DrawNabelFireMain0Floor();
                            DrawNabelSecondIncomingFloor();
                        } // 2026-12-07 + incoming_second BOTTOM layer // 2026-12-03 effect passes at EffectPlaybackRate
                        return true;
                }

                A.LoadNabelArt(); // the stage picture (distant scenery, not a walkable floor) is a GameObject too; the arena below it is preserved by the effects
                using (A.FxSlow())
                {
                    A.AnimaView.DrawAnimaPathFloor();
                    A.AnimaView.DrawAnimaFindFloor();
                }

                if (A.sim.NabelCoopRooms)
                {
                    A.DrawRoomDoor(-1, 0, new Vector2(-8.8f, 0), "◀");
                    A.DrawRoomDoor(1, 0, new Vector2(8.8f, 0), "▶");
                    A.DrawRoomDoor(0, -1, new Vector2(0, 2.85f), "▲");
                    A.DrawRoomDoor(0, 1, new Vector2(0, -2.85f), "▼");
                }

                return true;
            }

            internal bool DrawNabelBoss()
            {
                if (!A.sim.IsNabel)
                {
                    return false;
                }

                if (A.sim.NabelCorridor)
                {
                    return true; // mob room: no named boss on screen
                }

                A.LoadNabelArt();
                var at = A.ScreenPoint(A.sim.Boss.Position);

                if (DrawNabelP1IncomingBoss(at))
                {
                    return true; // v110: the appearance stack replaces the body while it plays
                }

                if (DrawNabelSecondIncomingBody(at))
                {
                    return true; // 2026-12-07 incoming_second.act: its own motion stack (RaidDemoApp.NabelIncomingSecond.cs)
                }

                A.AnimaView.DrawAnimaGroggyFx(true);

                if (A.AnimaView.DrawAnimaSourceBoss())
                {
                    A.AnimaView.DrawAnimaGroggyFx(false);
                    return true;
                }

                if (DrawNabelFireBody(at))
                {
                    A.AnimaView.DrawAnimaGroggyFx(false);
                    return true;
                } // v75 source Nabel phase-2 motions
                if (DrawNabelP1Body(at))
                {
                    A.AnimaView.DrawAnimaGroggyFx(false);
                    return true;
                } // 2026-11-21 Nabel phase-1 actions' own BASE ANIs (RaidDemoApp.NabelP1Body.cs)
                if (A.AnimaView.DrawAnimaNeutralizeBody(at))
                {
                    A.AnimaView.DrawAnimaGroggyFx(false);
                    return true;
                } // v173 neutralize.ani -> groogy_1 loop on the server's stagger clock
                if (A.AnimaView.DrawAnimaAttackBody(at))
                {
                    A.AnimaView.DrawAnimaGroggyFx(false);
                    return true;
                } // v171 Anima low / mid attacks: the source action's own body ANI (RaidDemoApp.AnimaBody.cs)
                if (A.AnimaView.DrawAnima2Body(at))
                {
                    return true; // v214 Anima phase 2: Incoming_0 / Custom_00 / Groogy / Kick / low 0-2 BASE ANIs on the server clock (RaidDemoApp.Anima2Low.cs)
                }

                A.AnimaView.AbStateEnd("idle"); // v173 trace: no state clip is drawn any more
                if (A.ProtoView.DrawProtoNsBody(at))
                {
                    return true; // v194 the prototype's Normal_Slash 0 / 1 / 2: the actions' own BASE ANIs (RaidDemoApp.ProtoNormalSlash.cs)
                }

                if (A.BossViews.BossBody(at))
                {
                    return true; // phase 5 boss slot (Eldir v183..: the attack actions' own BASE ANIs; Scripts/Bosses/Eldir)
                }

                string pose = A.sim.Boss.StaggerTime > 0
                    ? "stagger"
                    : A.sim.Boss.AttackTime > 0
                        ? "attack"
                        : A.sim.Zones.Exists(z => !z.FromPlayer && z.Age >= 0 && z.Age < z.Telegraph) ? "cast" : "idle";
                // v130: the poses are the original ANIs (RaidDemoApp.Berserker SequenceFrame); each starts from its first frame when the pose
                //  changes and runs at the original DELAYs (until v129 a mixed clock at 16 fps made the bosses move 1.9-2.4 times too fast).
                // 2026-11-30: the pose's start is the sim's (MonsterPoseState, RaidMonsterPose.cs; same pose rule) -- was this client's first sight of it
                float poseAge = Mathf.Max(0, (A.PresentationVisualTick - A.sim.BossPoseStartTick) / 60f);
                A.DrawEffect(
                    A.NabelActor + "_" + pose,
                    poseAge,
                    at,
                    A.sim.NabelStage == 2 ? 1.25f : 1.05f,
                    A.AnimaView.AnimaBodyFacing,
                    A.BossContactTint(),
                    true); // v171 Anima keeps the facing of her last action
                A.AnimaView.DrawAnimaGroggyFx(false);
                return true;
            }

            internal bool DrawNabelWarning(AttackZone z)
            {
                if (A.sim.IsNabel && !z.FromPlayer && Anima2ZoneTag(z.Tag))
                {
                    return true; // v214 Anima phase 2 clock and hits: drawn by RaidDemoApp.Anima2Low.cs
                }

                if (A.sim.IsNabel && !z.FromPlayer && A.BossViews.Zone(z))
                {
                    return true; // phase 5 boss slot: Eldir's zones (Eldir* / NabelEldir* tags; Scripts/Bosses/Eldir/EldirPresenter.cs)
                }

                // (phase 5j: the prototype's zones -- v194 Normal_Slash: clock and hits, drawn by its own passes -- are in the Zone slot above, after Eldir's)
                if (A.sim.IsNabel && !z.FromPlayer && A.AnimaView.DrawAnimaLowZone(z))
                {
                    return true; // v122 Anima low attacks: source warnings and effects (RaidDemoApp.AnimaLow.cs)
                }

                if (!A.sim.IsNabel || z.FromPlayer || z.Tag == null || !z.Tag.StartsWith("Nabel", StringComparison.Ordinal))
                {
                    return false;
                }

                if (z.Tag == "NabelAnimaLure" && A.sim.NabelStage == 0)
                {
                    A.AnimaView.DrawAnimaArcBand(z);
                    return true;
                }

                if (A.AnimaView.DrawAnimaFindBoom(z))
                {
                    return true;
                }

                if (A.AnimaView.DrawAnimaSurviveZone(z))
                {
                    return true;
                }

                if (A.AnimaView.DrawAnimaScreenZone(z))
                {
                    return true;
                }

                if (DrawNabelBanWarning(z))
                {
                    return true; // v94 banish-room objects
                }

                if (RaidSimulation.NabelP1GridZone(z))
                {
                    return true; // v109 bottomexp has no SIMPLE WARNING: its own animation is the cue (RaidDemoApp.NabelPhase1.cs)
                }

                if (z.Tag == "NabelAnimaArcWarning")
                { // cube_defense_2 [CREATE SIMPLE WARNING] ARC RING SIZE Max_distance 2200 / Min 150, warning 1500, Clositer_Red
                    A.DrawSimpleWarningArc(
                        A.ScreenPoint(z.Center),
                        z.Radius * 112,
                        z.InnerRadius * 112,
                        z.RotationDegrees,
                        z.AngleDegrees,
                        z.Age + A.PresentationExtrapolation(),
                        z.Telegraph,
                        .2f,
                        0);
                    return true;
                }

                if (z.Tag == "NabelAnimaLure")
                {
                    return true; // the 8 bands: Boom_05 / Bottom_00 (AnimaView.DrawAnimaArcBand), no warning of their own
                }

                if (z.Shape == ZoneShape.Sector)
                {
                    A.DrawSectorWarning(z);
                    return true;
                }

                if (z.Tag == AnimaSlashRules.Tag)
                {
                    return true; // Source [cover] pass is drawn once after the actors.
                }

                if (z.Tag == "NabelAnimaSplitFinal")
                {
                    return true; // Grabbed players: source shows the cube bind, not a floor warning.
                }

                if (z.Age < 0 || z.Age > z.Telegraph + z.ActiveTime + .2f)
                {
                    return true;
                }

                var at = A.ScreenPoint(z.Center);
                float left = z.Telegraph - z.Age;
                bool active = left <= 0;
                Color c = z.GuardCue > 0
                    ? (z.GuardCue == 1 || left <= .2f ? Color.white : new Color(.75f, .35f, 1))
                    : z.GroundOnly ? new Color(.2f, .8f, 1) : new Color(1, .18f, .12f);
                float w = z.Shape == ZoneShape.Box || z.Shape == ZoneShape.Ellipse
                    ? z.HalfSize.x * 112
                    : z.Radius * 112,
                    h = (z.Shape == ZoneShape.Box || z.Shape == ZoneShape.Ellipse ? z.HalfSize.y : z.Radius) * A.WorldScreenY * 2;
                var rect = new Rect(at.x - w * .5f, at.y - h * .5f, w, h);

                if (z.Tag.StartsWith("NabelEl", StringComparison.Ordinal))
                { // v74 phase-2 element domes / rings (domeattackat SIMPLE WARNING)
                  // v83 (user: 자작 그림 금지): only source [CREATE SIMPLE WARNING]s are drawn, from the original layers (RaidDemoApp.SimpleWarning.cs).
                  //  domeattackat CIRCLE o:size (Clositer_Red / VIOLET), ringattackat RING out/inner, fire_clear CENTER WARNING CIRCLE 2000,
                  //  customparryingobject CIRCLE 280 VIOLET, punchattackat BOX 2000 x size_y. Objects without a SIMPLE WARNING
                  //  (gravitycircleat, gravitycorelineat, firebottomexp, fire_clear_0 hit-all) draw nothing here: their own ANI is the cue.
                    if (DrawNabelP1SpearWarning(z, at))
                    {
                        return true; // v107 phase-1 falling spear marker (dropspearchaser)
                    }

                    bool violet = z.GuardCue == 2;
                    float age = A.WarningFrameAge(z), time = z.Telegraph; // [TIME] = telegraph; [POST TIME] 200 ms (domeattackat 100 ms)
                    if (z.Tag.EndsWith("Punch", StringComparison.Ordinal))
                    {
                        A.DrawSimpleWarningBox(
                            at,
                            z.HalfSize.x * 2 * 56,
                            z.HalfSize.y * 2 * A.WorldScreenY,
                            age,
                            time,
                            .2f,
                            violet ? 1 : 0);
                        return true;
                    }

                    if (z.Tag.EndsWith("ClearWarn", StringComparison.Ordinal) || z.Tag.EndsWith("ClearParry", StringComparison.Ordinal))
                    {
                        A.DrawSimpleWarningCircle(at, z.Radius * 112, age, time, .2f, violet ? 1 : 0);
                        return true;
                    }

                    if (z.Tag.EndsWith("Dome", StringComparison.Ordinal) || z.Tag.EndsWith("DomeParry", StringComparison.Ordinal))
                    {
                        A.DrawSimpleWarningCircle(at, z.Radius * 112, age, time, .1f, violet ? 1 : 0);
                        return true;
                    }

                    if (z.Tag.EndsWith("DomeWhite", StringComparison.Ordinal))
                    {
                        A.DrawSimpleWarningCircle(at, z.Radius * 112, age, time, .2f, 2);
                        return true;
                    } // domeattackfalling: Asrahan_White
                    if (z.Tag.EndsWith("Sphere", StringComparison.Ordinal))
                    {
                        A.DrawSimpleWarningCircle(at, z.Radius * 112, age, time, .2f, 1);
                        return true;
                    } // v95 clearsphere activatewait: CIRCLE 200 VIOLET TIME 1500
                    if (z.Tag.EndsWith("Ring", StringComparison.Ordinal) || z.Tag.EndsWith("RingParry", StringComparison.Ordinal))
                    {
                        A.DrawSimpleWarningRing(at, z.Radius * 112, z.InnerRadius * 112, age, time, .2f, violet ? 1 : 0);
                        return true;
                    }

                    return true; // Arc (TYPE ARC RING, engine shape unrecovered), Line, Gravity, Pillar, Heat, Building, MainFail: no self-drawn floor
                }

                if (z.Tag == "NabelAnimaSplitLanding" || z.Tag == "NabelAnimaTargetDrop" || z.Tag == "NabelAnimaBomb")
                { // both source Clositer_Red SIMPLE WARNING floor ellipses
                  // Source ACT colour is red for ordinary bounces, violet for the
                  // eligible parry. The warning centre/footprint comes from the same
                  // server schedule as damage; this thin outline is a Dawn rendering fit.
                    bool violet = AnimaSourceVisualRules.SplitLandingIsPurple(z.GuardCue);
                    Color hue = violet
                        ? new Color(.78f, .25f, 1f)
                        : new Color(1f, .16f, .24f); // ref 08:15: pink-red outline (Clositer_Red)
                    float fill = AnimaSourceVisualRules.SplitLandingFill(A.WarningFrameAge(z), z.Telegraph);
                    var sphere = A.sim.NabelObjectives.Find(o => o.Active
                        && o.Kind == NabelObjectiveKind.AnimaSphere
                        && o.Id == z.SourceAction
                        && o.RoomId == z.RoomId);

                    if (sphere != null)
                    {
                        // Both the airborne body and this fill use the same fractional render tick
                        // and destination. At contact the body reaches this centre and fill is 1.
                        // ACT620650 warning is DESTROY WHEN ACTION CHANGE: the landing action
                        // removes it at contact. Do not keep a full ring over the impact.
                        if (sphere.State != RaidSimulation.AnimaSplitBounce && sphere.State != RaidSimulation.AnimaSplitHalfStartup)
                        {
                            return true;
                        }

                        fill = AnimaSourceVisualRules.SphereLandingFill(sphere, A.PresentationVisualTick);
                        at = A.ScreenPoint(A.AnimaView.AnimaShownDestination(sphere));
                        rect = new Rect(at.x - w * .5f, at.y - h * .5f, w, h);
                    }
                    else if (active)
                    {
                        if (z.Tag == "NabelAnimaBomb")
                        {
                            A.AnimaView.DrawAnimaBombImpact(z, at);
                        }

                        return true;
                    }

                    if (z.Tag == "NabelAnimaBomb")
                    {
                        A.AnimaView.DrawAnimaBombFall(z, at);
                    }

                    // v86: source SIMPLE WARNING layers (RaidDemoApp.SimpleWarning.cs); the growing copy follows the same fill as before.
                    A.DrawSimpleWarningCircleAt(at, w, fill, 1, 1, violet ? 1 : 0, false, h / Mathf.Max(1, w * .29f));
                    return true;
                }

                if (z.Tag == "NabelAnimaAntiWarning")
                {
                    var save = GUI.matrix;
                    RotateLocal(-z.RotationDegrees, at);
                    A.DrawSimpleWarningBox(at, rect.width, rect.height, A.WarningFrameAge(z), Mathf.Max(.01f, z.Telegraph), .2f, 1);
                    GUI.matrix = save;
                    return true; // v86 source BOX warning, VIOLET
                }

                float progress = Mathf.Clamp01(A.WarningFrameAge(z) / Mathf.Max(.01f, z.Telegraph));

                if (z.Tag == "NabelAnimaTrackerWave")
                {
                    // Source ring art follows the confirmed expanding damage radius (not a fixed screen-wide flash).
                    float fit = Mathf.Max(.01f, z.Radius * 56 / 75f);
                    A.AnimaClip("tracker_wave", z.Age, at, fit, fit * 32 / 56);
                    return true; // v86: the self-drawn ring over the source art is removed
                }

                // v86 (user: 아니마·엘디르 가드 패턴도 교체된 리소스로): every remaining telegraph uses the source SIMPLE WARNING layers,
                //  violet for guard / parry cues, red otherwise. These zones keep their Dawn hit areas, so the 0.29-deep source ellipse is
                //  stretched to the zone's own floor ratio. The self-written "C 점프" / "붉은 영역 회피" captions are removed.
                if (!active || z.Age < z.Telegraph + .2f)
                {
                    if (z.Shape == ZoneShape.Box)
                    {
                        A.DrawSimpleWarningBox(
                            at,
                            rect.width,
                            rect.height,
                            z.Age,
                            Mathf.Max(.01f, z.Telegraph),
                            .2f,
                            z.GuardCue > 0 ? 1 : 0);
                    }
                    else if (z.InnerRadius > 0 && z.InnerRadius < z.Radius)
                    {
                        A.DrawSimpleWarningRing(at, w, z.InnerRadius * 112, z.Age,
                            Mathf.Max(.01f, z.Telegraph), .2f, z.GuardCue > 0 ? 1 : 0);
                    }
                    else
                    {
                        A.DrawSimpleWarningCircle(
                            at,
                            w,
                            z.Age,
                            Mathf.Max(.01f, z.Telegraph),
                            .2f,
                            z.GuardCue > 0 ? 1 : 0,
                            false,
                            h / Mathf.Max(1, w * .29f));
                    }
                }

                if (active)
                {
                    // Original image families; exact ANI/role binding remains a documented reconstruction.
                    string effect = BossPatternEffectId(z.Tag, A.sim.NabelStage);

                    if (effect != null)
                    {
                        float scale = A.BossPatternEffectScale(effect, w), duration = Mathf.Max(.12f, z.ActiveTime + z.Recovery);
                        int facing = z.Facing == 0 ? 1 : z.Facing;

                        if (A.fx.ContainsKey(effect + "_normal"))
                        {
                            A.DrawEffect(
                                effect + "_normal",
                                z.Age - z.Telegraph,
                                at,
                                scale,
                                facing,
                                WithAlpha(Color.white, .72f),
                                false,
                                duration);
                        }

                        A.DrawEffect(effect, z.Age - z.Telegraph, at, scale, facing, WithAlpha(Color.white, .72f), false, duration);
                    }

                }

                return true;
            }

            internal void DrawNabelOverlay()
            {
                if (!A.sim.IsNabel)
                {
                    return;
                }

                A.LoadNabelArt();
                var local = A.sim.Players[Mathf.Clamp(A.net.LocalPlayerId, 0, A.sim.Players.Count - 1)];
                // Phase 4.8: world parts -> the cover pass section "Nabel world overlay"; the coop HUD / clear-QTE bar are HUD art: IMGUI in their place (4.9)
                using (Cover(ProjectDawn.View.CoverSections.NabelWorld))
                {
                    DrawNabelObjectives();
                    using (ProjectDawn.View.WorldDraw.Imgui())
                    {
                        A.DrawNabelCoopHud();
                        DrawNabelClearQte();
                    }
                    var guardView = GUI.matrix;
                    A.ApplyNabelCamera(A.NabelCombatZoom);

                    //  stance: thin ring (frame 3, 80 px) around the body for ~0.4 s after the press (TTS guide 0:34);
                    //  success: "GUARD" text (frame 6) to the upper right of the body for ~0.6 s (TTS 0:35, nabel.mp4 6:00).
                    foreach (var p in A.sim.Players)
                    {
                        if (p.RoomId == A.ViewedRoom && p.Hp > 0 && p.Guard.LastPressTick >= 0)
                        {
                            float ga = (A.sim.TickIndex - p.Guard.LastPressTick) / 60f;

                            if (ga < 0 || ga >= .4f)
                            {
                                continue;
                            }

                            var at = A.ScreenPoint(p.Position);
                            float lift = Mathf.Max(p.JumpHeight, 0) * 65;
                            A.GuardPart(3, new Vector2(at.x - 46, at.y - 55 - lift - 46), 1.15f, new Color(1, 1, 1, 1 - ga / .4f));
                        }
                    }

                    // v178: the guard-success effect of the source -- contents/system/characterparryingsystem/passive/resultpassive/action/success.act
                    //  (and perfect.act): ArtificialRaid/ParringNabelRaid_04.ani with its 25 ALS layers at TARGET 0 / +1 / Z 60, MY DIRECTION, for every
                    //  guard success. Until v177: three of those layers picked by eye (cross core, wave, glass), drawn for violet parries only.
                    //  Not drawn yet: the ANI's [FLASH] (white 100 ms, then black fading 400 ms, bottom layer) and [SHAKE] 200 ms power 6.
                    foreach (var e in A.sim.Events)
                    {
                        if (e.RoomId == A.ViewedRoom && (e.Kind == "Parry" || e.Kind == "GuardBlock") && e.Age < FxSpan(1.45f))
                        {
                            using var fxScope = A.FxSlow();
                            var at = A.ScreenPoint(e.Position);
                            int facing = e.TargetId >= 0 && e.TargetId < A.sim.Players.Count ? A.sim.Players[e.TargetId].Facing : 1;

                            if (!A.AnimaClip("parry_nabelraid", e.Age, at - new Vector2(0, 60), facing < 0 ? -1f : 1f, 1f)
                                && e.Kind == "Parry"
                                && e.Age < .65f)
                            {
                                A.DrawEffect("nabel_parry_flash", e.Age, at - new Vector2(0, 50), .9f, 1, Color.white, false);
                                A.DrawEffect("anima_parry_wave", e.Age, at - new Vector2(0, 50), .55f, facing, Color.white, false);
                                A.DrawEffect("anima_parry_glass", e.Age, at - new Vector2(0, 50), .7f, facing, Color.white, false);
                            }
                        }
                    }

                    foreach (var e in A.sim.Events)
                    {
                        if (e.RoomId == A.ViewedRoom && (e.Kind == "Parry" || e.Kind == "GuardBlock") && e.Age < .65f)
                        {
                            var at = A.ScreenPoint(e.Position);
                            A.GuardPart(
                                6,
                                new Vector2(at.x + 5, at.y - 103),
                                1,
                                new Color(1, 1, 1, e.Age < .45f ? 1 : 1 - (e.Age - .45f) / .2f));
                        }
                    }

                    A.DrawRaidBuffWorld(); // 2026-11-20 relief drone, buff auras (RaidDemoApp.RaidBuff.cs)
                    GUI.matrix = guardView;
                }
                using var overlays = Cover(ProjectDawn.View.CoverSections.Overlays);

                A.AnimaView.TraceZoneFlicker();
                A.DrawNabelMaskReview();
                A.AnimaView.DrawAnimaFindOverlay();
                A.AnimaView.DrawAnimaSurviveOverlay();
                A.AnimaView.DrawAnimaScreenOverlay();
                A.DrawNabelCorridorOverlay();
                A.AnimaView.DrawAnimaGroggyFlash();

                if (A.sim.NabelTransition)
                {
                    float elapsed = 3 - (A.sim.NabelTransitionUntil - A.sim.TickIndex) / 60f;
                    float a = Mathf.Clamp01(Mathf.Min(elapsed / .35f, (3 - elapsed) / .5f));
                    Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, a));
                }
            }

            // phase 5i: 78 lines moved to RaidDemoApp.NabelBots.cs
        }
    }
}
