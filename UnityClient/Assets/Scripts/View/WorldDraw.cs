using System;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.6: the draw funnels of the raid world. Every picture the raid draws goes through one of these instead of GUI.DrawTexture /
    // GUI.DrawTextureWithTexCoords / Graphics.DrawTexture. Outside a recording pass they are exactly those IMGUI calls. While a WorldDrawPass records
    // (Begin ... End) they hand the quad -- with the current GUI.matrix, GUI.color and material -- to the pass instead, so the same drawing code
    // paints GameObjects (View/WorldDrawPass.cs) without knowing it. Only the Repaint event records (OnGUI runs once per event; the other events
    // draw nothing in IMGUI either).
    public static class WorldDraw
    {
        static WorldDrawSink current; // Phase 4.7: the ground pass (WorldDrawPass) or the actor pass (ActorPass); 4.8: or the cover pass (ActorPass)
        // Phase 4.8: a stretch of a recording band that IMGUI draws itself (Imgui(): HUD art inside the band; BeginGroup: a clip group).
        //  The pass is drawn up to that point and stops recording until the stretch ends, so the stretch keeps its place in the call order.
        //  In a QA mirror frame (A/B) the stretch is not drawn at all instead (like text labels there: it would only reach one of the two pictures).
        static WorldDrawSink paused;
        static int suppress, groupDepth;
        static byte groupHold;
        static readonly Rect FullUv = new Rect(0, 0, 1, 1);
        static bool warnedUnsupported;
        public static int FrameQuads, FrameBatches, FrameRenders, FramePasses; // summed over the passes of the frame (RaidDemoApp's [FPS] line reads and clears them)

        public static bool Active
        {
            get
            {
                return current != null;
            }
        }

        public static WorldDrawSink Current
        {
            get
            {
                return current;
            }
        }

        // Phase 4.8: pass is recording but paused for an IMGUI stretch (End still finishes it)
        public static bool Holding(WorldDrawSink pass)
        {
            return pass != null && ReferenceEquals(paused, pass);
        }

        // IMGUI 제거 A단계 (2026-12-08): OnGUI 밖(LateUpdate)에서 그리는 중인지. 이때는 Event.current가 없으므로
        //  그리기 코드의 "Repaint 이벤트일 때만 그린다" 검사는 Event.current 대신 Painting을 본다.
        static bool offGui;

        // 지금 그림을 그려도 되는 순간인지: OnGUI의 Repaint 이벤트, 또는 OnGUI 밖 그리기(BeginOffGui ... End) 중.
        public static bool Painting
        {
            get
            {
                return offGui || (Event.current != null && Event.current.type == EventType.Repaint);
            }
        }

        public static void Begin(WorldDrawSink pass)
        {
            current = null;
            paused = null;
            suppress = 0;

            if (pass == null || Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            pass.BeginRecording();
            current = pass;
        }

        // IMGUI 제거 A단계: OnGUI 밖에서 패스 녹화를 시작한다. 그리기 코드는 OnGUI 안과 똑같이 GUI.matrix / GUI.color를 쓰고
        //  (둘 다 OnGUI 밖에서도 읽고 쓸 수 있음, 2026-12-08 batchmode 확인), 결과는 End(target)으로 렌더 텍스처에 그린다.
        //  녹화 중에는 IMGUI로 그려지는 것이 없어야 한다(글자, 그룹 클리핑은 이 경로에서 쓰지 않는다).
        public static void BeginOffGui(WorldDrawSink pass)
        {
            current = null;
            paused = null;
            suppress = 0;

            if (pass == null)
            {
                return;
            }

            offGui = true;
            pass.BeginRecording();
            current = pass;
        }

        // Leaves recording, draws what is left of the pass onto the screen (the IMGUI draws that follow land on top of it).
        public static void End()
        {
            End(null);
        }

        // target: null = 화면(OnGUI 안), 렌더 텍스처 = OnGUI 밖 그리기의 결과를 받을 곳 (UI 레이어 텍스처 등)
        public static void End(RenderTexture target)
        {
            var pass = current != null ? current : paused;
            current = null;
            paused = null;
            suppress = 0;
            offGui = false;

            if (pass == null)
            {
                return;
            }

            pass.Render(target);
            FrameQuads += pass.QuadCount;
            FrameBatches += pass.BatchCount;
            FrameRenders += pass.RenderCount;
            FramePasses++;

            if (!pass.Mirror)
            {
                pass.Reset();
            }

            pass.EndRecording();
        }

        // Before IMGUI draws something itself inside a recording band (a text label): paint what the band has so far, so the label lands in
        // call order, between the quads before it and the quads after it. false = the QA mirror frame: skip the IMGUI draw (it would go to the
        // comparison texture).
        public static bool BeginImgui()
        {
            var pass = current;

            if (pass == null)
            {
                return true;
            }

            if (pass.Mirror || suppress > 0)
            {
                return false;
            }

            pass.Render(null);
            pass.Reset();
            FrameBatches += 0; // counted at End; a text label only splits the band
            return true;
        }

        // ---------------- Phase 4.8: stretches IMGUI draws itself inside a band ----------------
        public struct Hold : IDisposable
        {
            internal byte kind; // 0 nothing held, 1 recording paused, 2 suppressed (mirror frame)
            public void Dispose()
            {
                Release(kind);
                kind = 0;
            }
        }

        // HUD / UI art that sits inside a band in the call order: IMGUI draws it (phase 4.9 moves it), the band around it stays GameObjects.
        public static Hold Imgui()
        {
            return new Hold { kind = Take() };
        }

        static byte Take()
        {
            var pass = current;

            if (pass == null)
            {
                return 0;
            }

            if (pass.Mirror)
            {
                suppress++;
                return 2;
            }

            pass.Render(null);
            pass.Reset(); // what the band drew so far goes under the stretch
            paused = pass;
            current = null;
            return 1;
        }

        static void Release(byte kind)
        {
            if (kind == 1)
            {
                if (current == null && paused != null)
                {
                    current = paused;
                }

                paused = null;
            }
            else if (kind == 2 && suppress > 0)
            {
                suppress--;
            }
        }

        // GUI.BeginGroup clips (and offsets) what follows; the pass cannot clip, so inside a recording band the whole group (nested ones ride on
        //  the outermost) is a stretch IMGUI draws itself. Pair with WorldDraw.EndGroup.
        public static void BeginGroup(Rect rect)
        {
            groupDepth++;

            if (groupDepth == 1)
            {
                groupHold = Take();
            }

            GUI.BeginGroup(rect);
        }

        public static void EndGroup()
        {
            GUI.EndGroup();

            if (groupDepth > 0 && --groupDepth == 0 && groupHold != 0)
            {
                Release(groupHold);
                groupHold = 0;
            }
        }

        static void Unsupported(string what)
        {
            if (warnedUnsupported)
            {
                return;
            }

            warnedUnsupported = true;
            Debug.LogWarning("[WORLDPASS] " + what + " inside a recording band is not supported by the world pass (drawn by IMGUI, wrong order); first seen at frame " + Time.frameCount);
        }

        // ---------------- GUI.DrawTexture ----------------
        public static void DrawTexture(Rect position, Texture image)
        {
            var p = current;

            if (p != null && suppress > 0)
            {
                return;
            }

            if (p != null)
            {
                p.AddQuad(image, position, FullUv, GUI.color, null, GuiSnapMode);

                if (!p.Mirror)
                {
                    return;
                }
            }

            GUI.DrawTexture(position, image);
        }

        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode)
        {
            var p = current;

            if (p != null && suppress > 0)
            {
                return;
            }

            if (p != null)
            {
                Fit(position, image, scaleMode, out var rect, out var uv);
                p.AddQuad(image, rect, uv, GUI.color, null, GuiSnapMode);

                if (!p.Mirror)
                {
                    return;
                }
            }

            GUI.DrawTexture(position, image, scaleMode);
        }

        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend)
        {
            var p = current;

            if (p != null && suppress > 0)
            {
                return;
            }

            if (p != null)
            {
                Fit(position, image, scaleMode, out var rect, out var uv);
                p.AddQuad(image, rect, uv, GUI.color, null, GuiSnapMode);

                if (!p.Mirror)
                {
                    return;
                }
            }

            GUI.DrawTexture(position, image, scaleMode, alphaBlend);
        }

        // the nine-slice / tint overload: UI only
        public static void DrawTexture(
            Rect position,
            Texture image,
            ScaleMode scaleMode,
            bool alphaBlend,
            float imageAspect,
            Color color,
            Vector4 borderWidths,
            float borderRadius)
        {
            if (current != null && suppress > 0)
            {
                return;
            }

            if (current != null)
            {
                Unsupported("GUI.DrawTexture with borders");
            }

            GUI.DrawTexture(position, image, scaleMode, alphaBlend, imageAspect, color, borderWidths, borderRadius);
        }

        public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords)
        {
            var p = current;

            if (p != null && suppress > 0)
            {
                return;
            }

            if (p != null)
            {
                p.AddQuad(image, position, texCoords, GUI.color, null, GuiSnapMode);

                if (!p.Mirror)
                {
                    return;
                }
            }

            GUI.DrawTextureWithTexCoords(position, image, texCoords);
        }

        public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords, bool alphaBlend)
        {
            var p = current;

            if (p != null && suppress > 0)
            {
                return;
            }

            if (p != null)
            {
                p.AddQuad(image, position, texCoords, GUI.color, null, GuiSnapMode);

                if (!p.Mirror)
                {
                    return;
                }
            }

            GUI.DrawTextureWithTexCoords(position, image, texCoords, alphaBlend);
        }

        // ---------------- Graphics.DrawTexture (the screen-rect form with a material) ----------------
        public static void DrawTexture(
            Rect screenRect,
            Texture texture,
            Rect sourceRect,
            int leftBorder,
            int rightBorder,
            int topBorder,
            int bottomBorder,
            Color color,
            Material mat)
        {
            var p = current;

            if (p != null && suppress > 0)
            {
                return;
            }

            if (p != null && leftBorder == 0 && rightBorder == 0 && topBorder == 0 && bottomBorder == 0)
            {
                p.AddQuad(texture, screenRect, sourceRect, color, mat, GraphicsSnapMode);

                if (!p.Mirror)
                {
                    return;
                }
            }
            else if (p != null)
            {
                Unsupported("Graphics.DrawTexture with borders");
            }

            Graphics.DrawTexture(screenRect, texture, sourceRect, leftBorder, rightBorder, topBorder, bottomBorder, color, mat);
        }

        // How the pass places the corners of a quad on screen pixels (WorldDrawPass.AddQuad snapMode), per IMGUI call form; set from the A/B probe.
        public static int GuiSnapMode = 3, GraphicsSnapMode = 3; // mode 3 (round origin, round size) matched IMGUI best in the --qa-ground-compare probe (96 cases: 11 off vs 42 for corner rounding, 85 for none)

        static void Fit(Rect position, Texture image, ScaleMode mode, out Rect rect, out Rect uv)
        {
            rect = position;
            uv = FullUv;

            if (mode == ScaleMode.StretchToFill || image == null || position.height <= 0f)
            {
                return;
            }

            float imageAspect = image.height > 0 ? (float)image.width / image.height : 1f, destAspect = position.width / position.height;

            if (mode == ScaleMode.ScaleToFit)
            {
                if (destAspect > imageAspect)
                {
                    float adjust = imageAspect / destAspect;
                    rect = new Rect(
                        position.xMin + position.width * (1f - adjust) * .5f,
                        position.yMin,
                        adjust * position.width,
                        position.height);
                }
                else
                {
                    float adjust = destAspect / imageAspect;
                    rect = new Rect(
                        position.xMin,
                        position.yMin + position.height * (1f - adjust) * .5f,
                        position.width,
                        adjust * position.height);
                }
            }
            else
            {
                if (destAspect > imageAspect)
                {
                    float adjust = imageAspect / destAspect;
                    uv = new Rect(0, (1f - adjust) * .5f, 1, adjust);
                }
                else
                {
                    float adjust = destAspect / imageAspect;
                    uv = new Rect(.5f - adjust * .5f, 0, adjust, 1);
                }
            }
        }
    }
}
