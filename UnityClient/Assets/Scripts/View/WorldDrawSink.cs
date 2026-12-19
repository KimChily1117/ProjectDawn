using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: what the WorldDraw funnels record into. Phase 4.6 had one kind (WorldDrawPass: anonymous quad batches for the ground band);
    // phase 4.7 adds the actor pass (ActorPass: every picture lands on a PartView of the ActorView that is drawing). Both follow the same
    // rules: record only while WorldDraw.Begin ... End runs (Repaint events), draw what is pending with their own camera onto the target when
    // asked (band end, or right before an IMGUI text label so the label keeps its place in the call order).
    public abstract class WorldDrawSink : MonoBehaviour
    {
        // QA: while true the funnels also paint with IMGUI (the A/B check lays every call both ways)
        public bool Mirror;

        public abstract int QuadCount
        {
            get;
        }     // quads recorded since BeginRecording
        public abstract int BatchCount
        {
            get;
        }    // draw batches (renderers) pending
        public abstract int RenderCount
        {
            get;
        }   // Render() calls since BeginRecording
        public abstract void BeginRecording();

        public abstract void AddQuad(Texture tex, in Rect rect, in Rect uv, Color color, Material mat, int snapMode);

        // draws what was recorded since the last Reset into target (null = the screen / back buffer); keeps it for another Render
        public abstract void Render(RenderTexture target);

        // the pending pictures are done (drawn): forget them for the next Render
        public abstract void Reset();

        public abstract void EndRecording();
    }

    // The screen corners of one IMGUI-style quad (shared by the passes so the ground band and the actors place pixels the same way).
    public static class QuadGeometry
    {
        // rect is in the space GUI.matrix (m) maps to screen px (y down). snapMode places the corners of an axis-aligned quad on whole screen
        // pixels the way the IMGUI draw does (measured by the 4.6 A/B probe, RaidDemoApp.GroundPass.cs): 0 none, 1 round every corner,
        // 2 floor the near corner and ceil the far one, 3 round the origin and the size. false = entirely off a screen of w x h.
        public static bool Corners(in Matrix4x4 m, in Rect rect, int snapMode, int screenW, int screenH,
            out float tlx, out float tly, out float trx, out float try_, out float brx, out float bry, out float blx, out float bly)
        {
            float a = m.m00, b = m.m01, c = m.m03, d = m.m10, e = m.m11, f = m.m13;
            float x0 = rect.x, x1 = rect.x + rect.width, y0 = rect.y, y1 = rect.y + rect.height;

            if (b == 0f && d == 0f)
            {
                float ux0 = a * x0 + c, ux1 = a * x1 + c, uy0 = e * y0 + f, uy1 = e * y1 + f;

                if (snapMode != 0)
                {
                    float sx0, sx1, sy0, sy1;

                    if (snapMode == 1)
                    {
                        sx0 = Mathf.Round(ux0);
                        sx1 = Mathf.Round(ux1);
                        sy0 = Mathf.Round(uy0);
                        sy1 = Mathf.Round(uy1);
                    }
                    else if (snapMode == 2)
                    {
                        sx0 = ux1 >= ux0 ? Mathf.Floor(ux0) : Mathf.Ceil(ux0);
                        sx1 = ux1 >= ux0 ? Mathf.Ceil(ux1) : Mathf.Floor(ux1);
                        sy0 = uy1 >= uy0 ? Mathf.Floor(uy0) : Mathf.Ceil(uy0);
                        sy1 = uy1 >= uy0 ? Mathf.Ceil(uy1) : Mathf.Floor(uy1);
                    }
                    else
                    {
                        sx0 = Mathf.Round(ux0);
                        sx1 = sx0 + Mathf.Round(ux1 - ux0);
                        sy0 = Mathf.Round(uy0);
                        sy1 = sy0 + Mathf.Round(uy1 - uy0);
                    }

                    if (ux1 > ux0)
                    {
                        sx1 = Mathf.Max(sx1, sx0 + 1);
                    }
                    else if (ux1 < ux0)
                    {
                        sx1 = Mathf.Min(sx1, sx0 - 1);
                    }

                    if (uy1 > uy0)
                    {
                        sy1 = Mathf.Max(sy1, sy0 + 1);
                    }
                    else if (uy1 < uy0)
                    {
                        sy1 = Mathf.Min(sy1, sy0 - 1);
                    }

                    ux0 = sx0;
                    ux1 = sx1;
                    uy0 = sy0;
                    uy1 = sy1;
                }

                tlx = blx = ux0;
                trx = brx = ux1;
                tly = try_ = uy0;
                bly = bry = uy1;
            }
            else
            {
                tlx = a * x0 + b * y0 + c;
                tly = d * x0 + e * y0 + f;
                trx = a * x1 + b * y0 + c;
                try_ = d * x1 + e * y0 + f;
                brx = a * x1 + b * y1 + c;
                bry = d * x1 + e * y1 + f;
                blx = a * x0 + b * y1 + c;
                bly = d * x0 + e * y1 + f;
            }

            float minx = Mathf.Min(Mathf.Min(tlx, trx), Mathf.Min(brx, blx)), maxx = Mathf.Max(Mathf.Max(tlx, trx), Mathf.Max(brx, blx));
            float miny = Mathf.Min(Mathf.Min(tly, try_), Mathf.Min(bry, bly)), maxy = Mathf.Max(Mathf.Max(tly, try_), Mathf.Max(bry, bly));
            return !(maxx < 0f || minx > screenW || maxy < 0f || miny > screenH);
        }
    }
}
