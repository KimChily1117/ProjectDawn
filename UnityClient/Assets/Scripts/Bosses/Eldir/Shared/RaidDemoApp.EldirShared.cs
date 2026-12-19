using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 5c: Eldir helpers that other bosses and jobs call (EldirClipTurned: the prototype's Laser_Surge; EsK: Berserker PC / Muse;
    //  DnfUi: Bakal mains / dragons, 서리 태풍), left in RaidDemoApp when the Eldir code moved to Scripts/Bosses/Eldir (EldirPresenter).
    public sealed partial class RaidDemoApp
    {
        // a timeline clip turned by deg (screen degrees, y down) and stretched by (sx, sy) around 'at'
        void EldirClipTurned(string id, float t, Vector2 at, float deg, float sx, float sy)
        {
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(
                at,
                Quaternion.Euler(0, 0, deg),
                Vector3.one) * Matrix4x4.Scale(new Vector3(sx, sy, 1)) * Matrix4x4.TRS(
                -(Vector3)at,
                Quaternion.identity,
                Vector3.one);
            AnimaClip(id, t, at);
            GUI.matrix = saved;
        }

        float EsK(string id)
        {
            BkEffect e;
            return fx.TryGetValue(id, out e) && e.scale > 0 ? 1f / e.scale : 1f;
        }

        // DNF UI space (800 x 600, centred in the 1067 x 600 screen) -> this screen, matched to DrawSourceScreenGauge (k = 1280 / 1067,
        //  the gauge bottom 503 -> 620). Reference 19:25: the value's circle sits over the "안전 기준치 200" gauge at x 533 / 1067.
        static Vector2 DnfUi(float x, float y)
        {
            const float k = 1280f / 1067f;
            return new Vector2(640 + (x - 400) * k, 620 + (y - 503) * k);
        }
    }
}
