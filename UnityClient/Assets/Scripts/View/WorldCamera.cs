using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: the orthographic camera of the GameObject world. One world unit = one screen pixel, y up, so a GameObject at the position
    // the IMGUI draw would have used (letterbox + camera matrix applied by its parent) lands on exactly the same pixels at any window size.
    // Screen pixel (sx, sy_down) <-> world (sx, -sy_down); the camera looks at the screen centre.
    // It renders after the legacy Presentation camera (depth 0, black clear) and before IMGUI, which Unity always draws over every camera.
    [DisallowMultipleComponent]
    public sealed class WorldCamera : MonoBehaviour
    {
        public const float Depth = 10f;
        Camera camera_;

        public Camera Camera
        {
            get
            {
                if (camera_ == null)
                {
                    camera_ = GetComponent<Camera>();

                    if (camera_ == null)
                    {
                        camera_ = gameObject.AddComponent<Camera>();
                    }

                    camera_.orthographic = true;
                    camera_.clearFlags = CameraClearFlags.SolidColor;
                    camera_.backgroundColor = Color.black;
                    camera_.depth = Depth;
                    camera_.nearClipPlane = 0.1f;
                    camera_.farClipPlane = 100f;
                    camera_.allowMSAA = false;
                    camera_.allowHDR = false;
                    camera_.useOcclusionCulling = false;
                    camera_.cullingMask = ~((1 << WorldDrawPass.Layer) | ActorPass.CameraMask); // the world draw passes are rendered by their own cameras (View/WorldDrawPass.cs, View/ActorPass.cs)
                }

                return camera_;
            }
        }

        // Call every frame before the camera renders (the window can be resized).
        public void Sync(int screenWidth, int screenHeight)
        {
            var cam = Camera;
            cam.orthographicSize = screenHeight * .5f;
            transform.position = new Vector3(screenWidth * .5f, -screenHeight * .5f, -10f);
            transform.rotation = Quaternion.identity;
        }
    }
}
