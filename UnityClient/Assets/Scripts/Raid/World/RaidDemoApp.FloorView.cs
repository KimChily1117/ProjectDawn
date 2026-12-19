using System;
using System.Collections.Generic;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 4.5 (Docs/architecture/phase45-character-view-design-20261205.md section 7): the bottom layer of the raid world -- the map backdrop -- is GameObjects.
    //  Which backdrop applies is decided here from the sim state (PickFloor, the same conditions the IMGUI floors used); the pictures and rects
    //  come from the DungeonMapAssets (Resources/DungeonMaps/<key>.asset). RaidWorldView (View/) draws them with an orthographic camera before IMGUI,
    //  and IMGUI -- always on top of every camera -- keeps drawing everything above the backdrop, so the draw order stays right without a render texture.
    //  Space: the world camera is one world unit per screen pixel (View/WorldCamera.cs); the backdrop root carries the same matrix the IMGUI draw had
    //  (letterbox * Nabel / Skasa camera), so a layer rect in virtual-screen px lands on the same pixels at any window size. The screen shake is part of
    //  ScreenPoint / the layer rects, exactly as before.
    //  Timing: the view is placed in LateUpdate (before the camera renders) from the state of that frame. Whether it is shown follows the previous
    //  frame's OnGUI (a floor drawn last frame = shown), so on the first frame of a floor and the first frame after it the view lags one frame.
    public sealed partial class RaidDemoApp
    {
        internal enum FloorKind : byte
        {
            None, Generic, NabelBan, NabelField, NabelPhase1, NabelAnima, NabelAnima2, NabelEldir, NabelArena, NabelStage, BakalRoute, BakalPrelude
        }

        // The backdrop of this frame: which branch of the old floor chain applies, and the dungeon map key (null = no picture, the branch still draws its overlays)
        internal struct FloorPick
        {
            public FloorKind Kind;
            public string Key;
        }

        RaidWorldView worldView;
        FloorPick floorPick;
        int floorPickFrame = -1, floorLastDrawFrame = -1000, floorPresentedFrame = -1;
        readonly Dictionary<string, MapLayerSpec[]> floorLayers = new Dictionary<string, MapLayerSpec[]>();
        Func<Vector2, Vector2> floorProject;
        Func<MapLayerSpec, Texture2D> floorLoad;
        readonly string[] nabelFieldFloorKeys = new string[NabelFieldRoomCount];
        static readonly string[] BakalPreludeFloorKeys = BuildPreludeKeys();

        static string[] BuildPreludeKeys()
        {
            var keys = new string[RaidSimulation.BakalPreludeMaps.Length];

            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = FloorKeys.Bakal(RaidSimulation.BakalPreludeMaps[i].ToString());
            }

            return keys;
        }

        // true while the backdrop GameObjects are on screen (the IMGUI side then leaves the first 720 rows to them)
        bool FloorViewShowing => worldView != null
            && floorPresentedFrame == Time.frameCount; // placed this frame in LateUpdate; a frame without it (first floor frame, floor resuming) falls back to the IMGUI backdrop, exactly the old picture

        // ---------------- screen / camera matrices (pure: no GUI state) ----------------
        // the 1280 x 800 frame centred in the window (DrawAppGui)
        static Matrix4x4 LetterboxMatrix()
        {
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            return Matrix4x4.TRS(
                new Vector3((Screen.width - 1280 * scale) * .5f, (Screen.height - 800 * scale) * .5f, 0),
                Quaternion.identity,
                new Vector3(scale, scale, 1));
        }

        // GUI.matrix at DrawRoomFloor in DrawGame: the letterbox, the 16:9 room fit, then the Nabel camera / the dragon camera
        Matrix4x4 BattleViewMatrix()
        {
            var m = LetterboxMatrix();
            float pan = RoomPan;

            if (Mathf.Abs(pan) > .01f)
            {
                m = m * RoomPanMatrix(pan); // 2026-12-06 16:9 round 2 (RaidDemoApp.ViewFrame.cs): DrawGame's ApplyRoomPan
            }

            if (sim.IsNabel)
            {
                m = NabelCameraMatrix(m, NabelCombatZoom);
            }
            else if (sim.InDragonBossRoom)
            {
                m = SkasaCameraMatrix(m);
            }
            else if (sim.IsTraining)
            {
                m = TrainingCameraMatrix(m);
            }
            else if (sim.IsErgon)
            {
                m = ErgonCameraMatrix(m); // 2026-12-11 깨어난 숲 (극): follow camera on map 100011750 (Bosses/Ergon/ErgonPresenter.cs)
            }

            return m;
        }

        // ---------------- which backdrop ----------------
        MapLayerSpec[] FloorLayers(string key)
        {
            if (key == null)
            {
                return null;
            }

            MapLayerSpec[] layers;

            if (!floorLayers.TryGetValue(key, out layers))
            {
                var asset = AssetManagerLoadMap(key);
                layers = asset != null ? asset.Resolve() : null;
                floorLayers[key] = layers;
            }

            return layers;
        }

        ProjectDawn.View.DungeonMapAsset AssetManagerLoadMap(string key) => ProjectDawn.App.AssetManager.LoadDungeonMap(key);

        // the picture of the map exists (the old code drew nothing, or fell back to the next picture, when a Resources.Load came back null)
        bool FloorHasPicture(string key)
        {
            var layers = FloorLayers(key);

            if (layers == null)
            {
                return false;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].kind == MapLayerKind.Texture)
                {
                    return ProjectDawn.App.AssetManager.LoadMapTexture(layers[i]) != null;
                }
            }

            return false;
        }

        FloorPick FloorPickNow()
        {
            if (floorPickFrame != Time.frameCount)
            {
                floorPick = PickFloor();
                floorPickFrame = Time.frameCount;
            }

            return floorPick;
        }

        // the order of the old DrawRoomFloor chain: Nabel floors, Bakal route, Bakal road, then the generic arena / corridor / battlefield
        FloorPick PickFloor()
        {
            if (sim == null)
            {
                return default(FloorPick);
            }

            if (sim.IsNabel)
            {
                return PickNabelFloor();
            }
            if (sim.IsTraining)
            {
                // 2026-12-08 수련의 방: the original room map 36250 at 1:1
                string trainingKey = FloorKeys.TrainingMapKeys[sim.TrainingMapIndex]; // 2026-12-09 던전 설정: the chosen map
                return new FloorPick { Kind = FloorKind.Generic, Key = FloorHasPicture(trainingKey) ? trainingKey : null };
            }
            if (sim.IsErgon)
            {
                // 2026-12-11 깨어난 숲 (극) phase 1: the original boss room map 100011750 at 1:1 (Resources/Ergon/100011750)
                //  2026-12-12 phase 2: the phase-shift map from Last_PhaseShift f36, then 100011751 (moon) / 100012217 (sun)
                if (sim.ErgonPhase3) return new FloorPick { Kind = FloorKind.Generic, Key = FloorHasPicture(FloorKeys.Ergon3) ? FloorKeys.Ergon3 : null }; // 2026-12-12 p3: map 100011752
                string ergonKey = sim.ErgonShiftMapShown ? FloorKeys.ErgonShift
                    : sim.ErgonPhaseNow == 2 ? (sim.ErgonP2Light ? FloorKeys.Ergon2Light : FloorKeys.Ergon2) : FloorKeys.Ergon;
                return new FloorPick { Kind = FloorKind.Generic, Key = FloorHasPicture(ergonKey) ? ergonKey : FloorHasPicture(FloorKeys.Ergon) ? FloorKeys.Ergon : null };
            }

            string key = null;

            if (sim.InBakalCamp)
            {
                key = FloorKeys.Bakal(BakalRouteRules.CampMap);
            }
            else if (sim.InDragon)
            {
                key = FloorKeys.Bakal(sim.InDragonBossRoom
                    ? BakalView.DragonBossMapKey()
                    : BakalMapKey(sim.BakalCurrentMapId)); // round 22: DragonBossMapKey = Hismar's second arena 100007457 when viewed
            }

            if (key != null && FloorHasPicture(key))
            {
                return new FloorPick { Kind = FloorKind.BakalRoute, Key = key };
            }

            if (sim.BakalPrelude)
            {
                key = BakalPreludeFloorKeys[Mathf.Clamp(sim.BakalPreludeRoom, 0, BakalPreludeFloorKeys.Length - 1)];

                if (key != null && FloorHasPicture(key))
                {
                    return new FloorPick { Kind = FloorKind.BakalPrelude, Key = key };
                }
            }

            // generic: the original 430..438 / 759..767 maps in Bakal's rooms (decision 18), else the phase-two battlefield / side room / arena
            key = BakalRoomFloorKey();

            if (key == null || !FloorHasPicture(key))
            {
                key = sim.PhaseTwoBattlefieldActive
                    ? FloorKeys.BakalPhaseTwo
                    : (sim.BakalPrelude || sim.RoomsEnabled && ViewedRoom != 4) && FloorHasPicture(FloorKeys.Corridor)
                        ? FloorKeys.Corridor
                        : FloorKeys.Arena;

                if (!FloorHasPicture(key))
                {
                    key = null;
                }
            }

            return new FloorPick { Kind = FloorKind.Generic, Key = key };
        }

        FloorPick PickNabelFloor()
        {
            if (NabelView.NabelBanViewing)
            {
                return new FloorPick { Kind = FloorKind.NabelBan, Key = FloorKeys.NabelSide }; // v94 banish rooms
            }

            if (NabelFieldRoomView)
            { // v97 raid field rooms + the boss gate; a missing room picture falls through to the arenas below
                string key = sim.NabelInNightmare
                    ? FloorKeys.NabelNightmare
                    : nabelFieldFloorKeys[sim.NabelCell]
                        ?? (nabelFieldFloorKeys[sim.NabelCell] = FloorKeys.NabelField(
                            sim.NabelCell,
                            RaidSimulation.NabelCellName(sim.NabelCell)));

                if (key != null && FloorHasPicture(key))
                {
                    return new FloorPick { Kind = FloorKind.NabelField, Key = key };
                }
            }

            if (sim.NabelPhase1Active)
            {
                return new FloorPick
                {
                    Kind = FloorKind.NabelPhase1,
                    Key = FloorKeys.NabelSide
                }; // v109 phase-1 arena: source map 100012634
            }

            if (sim.AnimaRoomActive)
            {
                return new FloorPick { Kind = FloorKind.NabelAnima, Key = FloorKeys.NabelAnima };
            }

            if (sim.Anima2RoomActive)
            {
                return new FloorPick { Kind = FloorKind.NabelAnima2, Key = FloorKeys.NabelAnima2 };
            }

            if (sim.EldirRoomActive)
            { // v132 Eldir: source maps eldirh/100012615 (phase 1) / 100012620 (the prototype)
                bool second = sim.NabelBossPhase == 2;
                string id = second ? FloorKeys.EldirPhaseTwo : FloorKeys.EldirPhaseOne;

                if (second)
                {
                    int fr = Array.IndexOf<int>(ProtoFrenzyRules.Rooms, ViewedRoom);

                    if (fr >= 0)
                    {
                        if (FloorHasPicture(FloorKeys.Eldir(FloorKeys.EldirFrenzyRooms[fr])))
                        {
                            id = FloorKeys.EldirFrenzyRooms[fr];
                        }
                    } // v204 Frenzy: the corner rooms 0 / 2 / 6 / 8
                    else
                    {
                        int er = ViewedRoom == 1 ? 0 : ViewedRoom == 3 ? 1 : ViewedRoom == 5 ? 2 : ViewedRoom == 7 ? 3 : -1;

                        if (er >= 0 && FloorHasPicture(FloorKeys.Eldir(FloorKeys.EldirEdgeRooms[er])))
                        {
                            id = FloorKeys.EldirEdgeRooms[er];
                        }
                    } // v205 Tower_Calling: the edge rooms 1 / 3 / 5 / 7
                }

                return new FloorPick { Kind = FloorKind.NabelEldir, Key = FloorKeys.Eldir(id) };
            }

            if (sim.NabelArenaActive)
            {
                return new FloorPick { Kind = FloorKind.NabelArena, Key = FloorKeys.NabelArena }; // v76 source map 100012638
            }

            // the stage pictures (camp, mob rooms): the named phase-two picture of Anima / Eldir, else the stage floor (+ the phase-two background over the upper 430 rows)
            int stage = Mathf.Clamp(sim.NabelStage, 0, 2);
            bool named = sim.NabelBossPhase == 2 && sim.NabelStage < 2 && FloorHasPicture(FloorKeys.StageKey(stage, true));
            bool overlay = sim.NabelStage == 2 && sim.NabelBossPhase == 2;
            return new FloorPick { Kind = FloorKind.NabelStage, Key = FloorKeys.StageKey(stage, named || overlay) };
        }

        // ---------------- drawing ----------------
        // DrawRoomFloor, backdrop step. Normal path: ask for the view (created on the first floor drawn) and remember this frame drew a floor.
        //  imguiBackdrop: lay the layers with IMGUI right here (GUI.matrix as it is now).
        void FloorBackdrop(FloorPick pick, bool imguiBackdrop)
        {
            if (imguiBackdrop)
            {
                if (pick.Key != null)
                {
                    DrawFloorBackdropImgui(pick.Key);
                }

                return;
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            floorLastDrawFrame = Time.frameCount;

            if (worldView == null)
            {
                worldView = RaidWorldView.Create(
                    ProjectDawn.App.AssetManager.LoadWorldShader("WorldAlpha"),
                    ProjectDawn.App.AssetManager.LoadCharacterPrefab);
            }

            if (floorPresentedFrame != Time.frameCount && pick.Key != null)
            {
                DrawFloorBackdropImgui(pick.Key); // the view is not up for this frame yet: lay the same layers with IMGUI so no frame shows the wrong picture
            }
        }

        MapSpaceContext FloorContext()
        {
            if (floorProject == null)
            {
                floorProject = ScreenPoint;
                floorLoad = ProjectDawn.App.AssetManager.LoadMapTexture;
            }

            return new MapSpaceContext { Project = floorProject, Kick = DawnShake(), LoadTexture = floorLoad };
        }

        // The IMGUI draw of a dungeon map's layers: what every floor drew before phase 4.5. Still used by the Bakal intro's last shot and by
        //  the --qa-floor-compare check (RaidDemoApp.FloorCompare.cs), which lays the same layers both ways and compares the pixels.
        void DrawFloorBackdropImgui(string key)
        {
            var layers = FloorLayers(key);

            if (layers == null)
            {
                return;
            }

            var ctx = FloorContext();
            var saved = GUI.color;
            bool previousMissing = false;

            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];

                if (layer.onlyIfPreviousMissing && !previousMissing)
                {
                    continue;
                }

                Texture2D texture = null;

                if (layer.kind == MapLayerKind.Texture)
                {
                    texture = ctx.LoadTexture(layer);
                    previousMissing = texture == null;

                    if (texture == null)
                    {
                        continue;
                    }
                }
                else
                {
                    previousMissing = false;
                }

                Rect rect = MapLayerMath.ResolveRect(layer, ctx);
                GUI.color = layer.color;

                if (texture == null)
                {
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                }
                else if (layer.fit == MapLayerFit.ScaleAndCrop)
                {
                    GUI.DrawTexture(rect, texture, ScaleMode.ScaleAndCrop);
                }
                else
                {
                    GUI.DrawTexture(rect, texture);
                }
            }

            GUI.color = saved;
        }

        // ---------------- per frame (LateUpdate, before the cameras render) ----------------
        void UpdateFloorView()
        {
            bool live = inGame && sim != null && net != null;

            if (live && !sim.IsNabel && sim.InDragonBossRoom)
            {
                SkasaCameraStep(); // the dragon camera follow, once a frame (RaidDemoApp.BakalSkasa.cs)
            }

            if (worldView == null)
            {
                return;
            }

            if (!live || Time.frameCount - floorLastDrawFrame > 240)
            {
                if (dawnHud != null)
                {
                    dawnHud.Backdrop(false, false);
                }

                DisposeFloorView();
                return;
            } // nothing stays alive after the raid / without a floor
            floorPick = PickFloor();
            floorPickFrame = Time.frameCount;
            bool wanted = floorLastDrawFrame >= Time.frameCount - 1;
            var layers = wanted ? FloorLayers(floorPick.Key) : null;

            if (layers == null)
            {
                worldView.Present(false, null, Matrix4x4.identity, default(MapSpaceContext));

                if (dawnHud != null)
                {
                    dawnHud.Backdrop(false, false);
                }

                return;
            }

            worldView.Present(true, layers, BattleViewMatrix(), FloorContext());
            floorPresentedFrame = Time.frameCount;
            floorStripWanted = !LayersCoverStrip(layers);

            if (dawnHud != null)
            {
                dawnHud.Backdrop(
                    true,
                    floorStripWanted); // Phase 4.5 fix: the overlay HUD canvas must not paint its Arena / vignette over the backdrop (the old IMGUI floor covered both)
            }
        }
        bool floorStripWanted;

        // the rows under the first 720 (the strip the vignette shows): true when the floor's layers stop above them (a 1280 x 720 picture), false when a full-height fill / world-anchored map covers them
        static bool LayersCoverStrip(MapLayerSpec[] layers)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];

                if (l.onlyIfPreviousMissing)
                {
                    continue;
                }

                if (l.anchor != MapLayerAnchor.Screen || l.offset.y + l.size.y >= 800f)
                {
                    return true;
                }
            }

            return false;
        }

        internal void DisposeFloorView()
        {
            if (worldView == null)
            {
                return;
            }

            worldView.Dispose();
            worldView = null;
            floorLastDrawFrame = -1000;
        }
    }
}
