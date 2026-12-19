using System;
using System.Collections.Generic;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    // Phase 5j: the prototype's clip helpers (PnsLen / PnsOnce / PnsTurned / PnsAge / PnsLife) stay in RaidDemoApp when the prototype
    //  code moved to Scripts/Bosses/Proto (ProtoPresenter): Anima phase 2 (AnimaPresenter.Phase2*.cs) draws its clips with them too.
    public sealed partial class RaidDemoApp
    {
        // from ProtoPresenter.NormalSlash.cs (phase 5j: shared, stays in RaidDemoApp)
        // ---------------- clip helpers ----------------
        readonly Dictionary<string, float> pnsLen = new Dictionary<string, float>();

        float PnsLen(string id)
        {
            float v;

            if (pnsLen.TryGetValue(id, out v))
            {
                return v;
            }

            LoadAnimaMechanicArt();
            v = 0;
            AnimaSlashStage s;

            if (animaSourceClips.TryGetValue(id, out s) && s.layers != null)
            {
                foreach (var l in s.layers)
                {
                    if (l.loop)
                    {
                        v = float.MaxValue;
                        break;
                    }

                    v = Mathf.Max(v, (l.delayMs + l.durationMs) / 1000f);
                }
            }

            pnsLen[id] = v;
            return v;
        }

        // a one-shot clip: drawn only inside its own length (an animation object ends with its ANI, it is not held on the last frame)
        bool PnsOnce(string id, float t, Vector2 at, float sx = 1, float sy = 1)
        {
            if (t < 0 || t >= PnsLen(id))
            {
                return false;
            }

            return AnimaClip(id, t, at, sx, sy);
        }

        // a clip turned by deg ([ROTATE BY DEGREE]: positive = up on screen) in map space, mirrored for a left-facing object
        void PnsTurned(string id, float t, Vector2 at, int face, float deg, float s = 1)
        {
            if (t < 0 || t >= PnsLen(id))
            {
                return;
            }

            var saved = MapSpace(at);

            if (face < 0)
            {
                GUI.matrix = GUI.matrix * Matrix4x4.TRS(
                    at,
                    Quaternion.identity,
                    Vector3.one) * Matrix4x4.Scale(new Vector3(-1, 1, 1)) * Matrix4x4.TRS(
                    -(Vector3)at,
                    Quaternion.identity,
                    Vector3.one);
            }

            if (deg != 0)
            {
                RotateLocal(-deg, at);
            }

            AnimaClip(id, t, at, s, s);
            GUI.matrix = saved;
        }

        // from ProtoPresenter.NormalSlash.cs (phase 5j: shared, stays in RaidDemoApp)
        float PnsAge(NabelObjective o) => (PresentationVisualTick - o.StateStartTick) / 60f;

        float PnsLife(NabelObjective o) => (PresentationVisualTick - o.SpawnTick) / 60f;
    }
}
