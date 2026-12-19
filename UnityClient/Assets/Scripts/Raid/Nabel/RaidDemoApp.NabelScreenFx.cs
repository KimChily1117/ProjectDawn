using System;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // v115: two screen effects of the source cinematics.
        //
        // [SCREEN EFFECT] [TYPE] INOUT RADIAL BLUR [DURATION] ms [PARAM] strength samples x y z amount
        //  at the end of [DURATION] (blend = 1 - (1 - t) * amount); x y z is the world point the picture is pulled towards.
        //  Shader: Resources/NabelRadialBlur.shader. Reading, not measured: the progress t is taken as elapsed / duration, and
        //  1 / 800 (the stored engine value) is used for the step whatever the window size.
        Material nabelBlurMaterial;
        bool nabelBlurWanted;
        float nabelBlurStrength, nabelBlurSamples, nabelBlurBlend;
        Vector2 nabelBlurCentre;
        bool nabelBlurFlip = Array.IndexOf(
            Environment.GetCommandLineArgs(),
            "--blur-flip") >= 0,
            nabelBlurOff = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-blur") >= 0;

        // Called by a scene while its own drawing matrix is set: "point" is where the source position is drawn.
        void NabelRadialBlur(float age, float at, float seconds, float strength, float samples, Vector2 point, float amount)
        {
            if (age < at || age >= at + seconds || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float blend = Mathf.Max(0, 1 - (1 - (age - at) / seconds) * amount);

            if (blend >= 1)
            {
                return;
            }

            Vector3 s = GUI.matrix.MultiplyPoint(new Vector3(point.x, point.y, 0));
            nabelBlurWanted = true;
            nabelBlurStrength = strength;
            nabelBlurSamples = samples;
            nabelBlurBlend = blend;
            nabelBlurCentre = new Vector2(s.x / Mathf.Max(1, Screen.width), s.y / Mathf.Max(1, Screen.height));
        }

        // Applies the requested blur to what has been drawn so far this frame (the map and its objects, before the HUD).
        void DrawNabelScreenBlur()
        {
            if (Event.current.type != EventType.Repaint || !nabelBlurWanted)
            {
                return;
            }

            nabelBlurWanted = false;

            if (nabelBlurOff)
            {
                return;
            }

            if (nabelBlurMaterial == null)
            {
                var sh = Resources.Load<Shader>("NabelRadialBlur");

                if (sh == null || !sh.isSupported)
                {
                    return;
                }

                nabelBlurMaterial = new Material(sh);
            }

            var m = nabelBlurMaterial;
            m.SetFloat("_Strength", nabelBlurStrength);
            m.SetFloat("_Samples", nabelBlurSamples);
            m.SetFloat("_Blend", nabelBlurBlend);
            m.SetVector("_Centre", new Vector4(nabelBlurCentre.x, nabelBlurCentre.y, 0, 0));
            m.SetFloat("_FlipY", nabelBlurFlip ? 1 : 0);
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, m);
            GUI.matrix = saved;
        }
        // [CINEMA SCOPE] START / END. The engine plays UI/HUD/Animation/cinematic_00.ani (top) and cinematic_01.ani (bottom)
        //  on START and cinematic_close00 / 01.ani on END; all use hud.img frame 54 (800 x 65, black):
        //   open : 800 ms from [IMAGE POS] y -25 / 560, [IMAGE RATE] y 0.5, alpha 0  to  y -9 / 546, rate 0.7, alpha 255
        //   close: the same values the other way round in 800 ms.
        //  With the rate applied about the picture's centre the bars end at 0.75..46.25 and 555.75..601.25 of the 600 px
        //  source screen. Not from data: the picture is 800 px wide, here it is stretched over this screen's width, and the
        //  600 px layout is scaled to this window's height. Drawn with the HUD matrix that is current when it is called.
        float nabelScopeOpen = -1; // 0..1 this frame, -1 = not requested
        void NabelCinemaScope(float age, float start, float end)
        {
            if (age < start || age >= end + .8f)
            {
                return;
            }

            nabelScopeOpen = age < end ? Mathf.Clamp01((age - start) / .8f) : 1 - Mathf.Clamp01((age - end) / .8f);
        }

        void DrawNabelCinemaScope()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            // 2026-12-12 a boss presenter's own [CINEMA SCOPE] (BossPresenterBase.CinemaScopeOpen; Ergon start / phase change)
            float bossScope = sim != null && inGame ? BossViews.CinemaScopeOpen() : -1f;

            if (bossScope >= 0f)
            {
                nabelScopeOpen = Mathf.Max(nabelScopeOpen, bossScope);
            }

            if (nabelScopeOpen < 0)
            {
                return;
            }

            float k = nabelScopeOpen;
            nabelScopeOpen = -1;
            LoadNabelField();
            BkEffect e;

            if (!fx.TryGetValue("nf_cinemascope", out e))
            {
                return;
            }

            var sheet = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sheet.Texture == null)
            {
                return;
            }

            // the screen's edges in the coordinates of the matrix that is current (the HUD's)
            var inv = GUI.matrix.inverse;
            Vector3 p0 = inv.MultiplyPoint(Vector3.zero), p1 = inv.MultiplyPoint(new Vector3(Screen.width, Screen.height, 0));
            float u = (p1.y - p0.y) / 600f, rate = Mathf.Lerp(.5f, .7f, k), half = 65f * rate * .5f;
            float top = Mathf.Lerp(-25f, -9f, k) + 32.5f, bottom = Mathf.Lerp(560f, 546f, k) + 32.5f;
            var tint = new Color(1, 1, 1, k);
            TintTexture(sheet.Texture, new Rect(p0.x, p0.y + (top - half) * u, p1.x - p0.x, 2 * half * u), tint);
            TintTexture(sheet.Texture, new Rect(p0.x, p0.y + (bottom - half) * u, p1.x - p0.x, 2 * half * u), tint);
        }
    }
}
