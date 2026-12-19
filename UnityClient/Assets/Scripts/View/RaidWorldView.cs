using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: the root of the raid's GameObject world. Created by the raid side when the raid first draws a floor and destroyed when the raid
    // ends (or its scene unloads). Phase 4.5 holds the map backdrop, 4.6 the ground band pass, 4.7 the actor pass (ActorViews); 4.8 adds the cover pass.
    public sealed class RaidWorldView : MonoBehaviour
    {
        public WorldCamera WorldCamera
        {
            get; private set;
        }

        public MapBackgroundView Background
        {
            get; private set;
        }

        // Phase 4.6: the pass of the ground band (room fires, doors, warnings, ground effects: everything the raid drew between the backdrop and the actors)
        public WorldDrawPass GroundPass
        {
            get; private set;
        }

        // Phase 4.7: the actor pass (players, bosses, summons, structures: ActorViews / CharacterViews with their PartViews)
        public ActorPass ActorPass
        {
            get; private set;
        }

        // Phase 4.8: the cover pass (covers, front / pattern effects, warnings, hit effects, overlays: layer 4, after the actors, before the HUD)
        public ActorPass CoverPass
        {
            get; private set;
        }

        public static RaidWorldView Create(Shader worldAlpha, System.Func<string, GameObject> characterPrefab)
        {
            var root = new GameObject("RaidWorldView");
            var view = root.AddComponent<RaidWorldView>();
            var cameraObject = new GameObject("World camera");
            cameraObject.transform.SetParent(root.transform, false);
            view.WorldCamera = cameraObject.AddComponent<WorldCamera>();
            var cam = view.WorldCamera.Camera; // creates the Camera component
            if (cam == null)
            {
                throw new System.InvalidOperationException("world camera");
            }

            var background = new GameObject("Map background");
            background.transform.SetParent(root.transform, false);
            view.Background = background.AddComponent<MapBackgroundView>();
            view.GroundPass = WorldDrawPass.Create(
                root.transform,
                "Ground pass",
                worldAlpha,
                0); // null when the shader is missing: the band then stays IMGUI
            view.ActorPass = ActorPass.Create(root.transform, worldAlpha, characterPrefab);       // same: null = the actor band stays IMGUI
            if (view.ActorPass != null)
            {
                view.CoverPass = ActorPass.Create(
                    root.transform,
                    worldAlpha,
                    null,
                    "Cover pass",
                    "COVER_BATCH",
                    view.ActorPass); // shares the pages; null = the cover band stays IMGUI
            }

            return view;
        }

        // Show: the layers and the matrix of this frame. visible false = nothing but the black clear (IMGUI covers the screen itself).
        public void Present(bool visible, MapLayerSpec[] layers, in Matrix4x4 gui, in MapSpaceContext ctx)
        {
            WorldCamera.Sync(Screen.width, Screen.height);

            if (!visible || layers == null)
            {
                Background.Hide();
                return;
            }

            Background.SetViewMatrix(gui);
            Background.Show(layers, ctx);
        }

        public void Dispose()
        {
            DnfSprite.ClearSprites();
            Destroy(gameObject);
        }
    }
}
