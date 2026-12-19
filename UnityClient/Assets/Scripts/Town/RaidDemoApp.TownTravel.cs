using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        void DrawTownWalkExit()
        {
            // 2026-12-05: the Seria room's way out is the original portal in the right door (SeriaRoom objects in DawnTown, TownTravelRules
            //  PrivateExit*); the self-made arrow / label stays only on the public side.
            if (!AtTown || flowCamera == null || flowMe == null || flowNabelDistrict || !flowPublic)
            {
                return;
            }

            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * scale) * .5f, oy = (Screen.height - 800 * scale) * .5f;
            var world = flowCamera.WorldToScreenPoint(new Vector3(TownTravelRules.PublicExitX, TownTravelRules.ExitY, 0));
            var at = new Vector2((world.x - ox) / scale, (Screen.height - world.y - oy) / scale);
            OriginalWorld("world_room_portal", at + new Vector2(0, 18), .48f, Time.unscaledTime, Color.white);
            // phase 4.9: the self-made "◀ 세리아방" / "화살표 방향으로 걸어서 이동" captions are removed (the original portal effect stays)
        }
    }
}
