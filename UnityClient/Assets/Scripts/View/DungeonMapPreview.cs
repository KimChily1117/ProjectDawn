using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.5: edit-mode preview of a DungeonMapAsset. It drives the SAME MapBackgroundView the raid uses (default world projection, no shake,
    // no camera), so what the Scene view shows is what the raid draws. Add it to any GameObject, or use the button in the DungeonMapAsset inspector.
    [ExecuteAlways, RequireComponent(typeof(MapBackgroundView))]
    public sealed class DungeonMapPreview : MonoBehaviour
    {
        public DungeonMapAsset map;
        MapBackgroundView view;

        void OnEnable()
        {
            Refresh();
        }

        void OnValidate()
        {
            Refresh();
        }

        void Update()
        {
            if (!Application.isPlaying)
            {
                Refresh();
            }
        }   // follows inspector edits of the asset

        public void Refresh()
        {
            if (view == null)
            {
                view = GetComponent<MapBackgroundView>();
            }

            if (view == null)
            {
                return;
            }

            if (map == null)
            {
                view.Hide();
                return;
            }

            view.SetViewMatrix(Matrix4x4.identity);
            view.Show(map.Resolve(), MapSpaceContext.Preview);
        }

        void OnDisable()
        {
            if (view != null)
            {
                view.Hide();
            }
        }
    }
}
