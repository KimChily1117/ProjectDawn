using UnityEngine;

namespace ProjectDawn.UI
{
    // 2026-12-12 원본 게임설정 두 항목 "UI 크기" / "하단 UI 투명도" (사용자 결정 "원본대로 넣고 분석해서 넣어").
    //  값과 식만 여기 있다(순수 함수). 화면에 붙이는 쪽: UI/Hud/RaidDemoApp.BottomUiAlpha.cs, UI/RaidDemoApp.UiRate.cs.
    public static class UiOptionRules
    {
        // Etc/UnifiedOption/UnifiedOption.ctp "system account" 묶음 dbkey 순서 (판독: ctp_tokens.py)
        //  0x47 MAHU = 하단 UI 투명도: 기본 100, 0..100.  0x57 CONR = UI 크기: 기본 75, 0..100.
        public const int BottomAlphaDefault = 100, UiRateDefault = 75;

        public static int Lerp(int lo, int hi, int v, int range)
        {
            if (v >= range)
            {
                return hi;
            }

            if (v <= 0)
            {
                return lo;
            }

            return (int)((hi - lo) * (float)v / range + lo);
        }

        public static float RoundF(float x) => x >= 0 ? Mathf.Floor(x + .5f) : -Mathf.Floor(-x + .5f);

        //  (100 이면 255 = 불투명, 0 이면 35)
        public static int BottomAlphaByte(int v) => Mathf.Min((int)RoundF(v * 2.2f), 220) + 35;

        public const int OpaqueAlpha = 255, FadeMs = 300;

        //  min = clamp((roundf(배율 * 100) - 100) / 2, 0, 50) (C 정수 나눗셈), 실제 값 = Lerp(min, 100, v, 100)
        public static int EffectiveUiRate(int v, float dpiScale)
        {
            int min = ((int)RoundF(dpiScale * 100f) - 100) / 2;
            min = Mathf.Clamp(min, 0, 50);
            return Lerp(min, 100, v, 100);
        }

        //  화면이 기준보다 작으면("최소 크기") 값을 100으로 고정 = UI 크기 설정이 적용되지 않는다(optionwindow_149).
        //  출력 높이 = Lerp(화면 높이, 600, r, 100). 값 100 = 원본 UI 공간이 화면을 채움(지금까지의 배율), 0 = 화면 1픽셀 = UI 1단위.
        public static int CanvasHeight(int screenW, int screenH, int rate)
        {
            int baseW = BaseWidth(screenW, screenH);

            if (screenW < baseW || screenH < 600)
            {
                rate = 100;
            }

            return Lerp(screenH, 600, rate, 100);
        }

        //  우리는 창 크기가 자유라 화면비로 고른다 (PROJECT RULE).
        public static int BaseWidth(int screenW, int screenH)
        {
            float a = screenH > 0 ? screenW / (float)screenH : 16f / 9f;

            if (Mathf.Abs(a - 1.6f) < .02f)
            {
                return 960;
            }

            return Mathf.Abs(a - 4f / 3f) < .02f ? 800 : 1067;
        }

        //  HUD 칸: 가로 a = (int)((W - 800 + 1) * 0.5) .. W - a, 세로 H - 70 .. H.
        //  캐릭터 칸: 발(sx, sy) 기준 가로 sx - 16 .. sx + 16, 세로 sy - 40 .. sy. 네 비교 모두 등호 없음.
        public static bool Overlaps(float canvasW, float canvasH, float left, float right, float top, float bottom)
        {
            int w = (int)canvasW, h = (int)canvasH;
            int a = (int)((w - 800 + 1) * .5f);
            return left < w - a && top < h && right > a && bottom > h - 70;
        }

        public const float CharHalfWidth = 16, CharHeight = 40;
    }
}
