using System;
using ProjectDawn.UI;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-12 원본 게임설정 "UI 크기" (화면 탭, ui/optionwindowver3/optionmain.xui 줄 graphicpanel5: 슬라이드 143, 값 글자 144).
    //     (optionwindow_149 "최소 크기일 경우 UI 크기 설정은 적용되지 않습니다").
    //   - 옛 "16:9모드 UI 크기 최소 / 중간 / 최대"(new_Option_Window_72-75)는 지금 창(ver3 / ver4 xui)에 쓰이지 않는다 -> 넣지 않음.
    //  PROJECT RULE: 게임 안(마을 / 매칭 / 레이드)에서만 적용한다. 로그인 / 캐릭터 선택 / 로딩은 1067 x 600 그림이 화면을 채워야 해서 100으로 둔다.
    //  PROJECT RULE: 슬라이드를 끄는 중에는 적용하지 않고 놓을 때 적용한다(끄는 동안 창 배율이 바뀌면 슬라이드가 마우스를 따라가지 못한다).
    //  저장: PlayerPrefs "Dawn.Opt.UiRate" (RaidDemoApp.UiOption.cs GoLoad / GoSave). QA: --opt-ui-rate N (이번 실행만, 저장 안 함).
    public sealed partial class RaidDemoApp
    {
        int goUiRate = UiOptionRules.UiRateDefault, goUiRateApplied = UiOptionRules.UiRateDefault;
        int uiRateLogged = -1;
        GoSlider goUiRateSlide; // the option window's slide 143 (set when the window is built)

        static float UiDpiScale => Screen.dpi > 0 ? Screen.dpi / 96f : 1f;

        bool UiRateInGame => AtTown || AtRaid || AtMatching || rewardUiPreview;

        void UpdateUiRate()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return;
            }

            if (goDrag == null || goDrag != goUiRateSlide)
            {
                goUiRateApplied = goUiRate; // the UI 크기 slide is not being dragged
            }

            int rate = UiRateInGame ? UiOptionRules.EffectiveUiRate(goUiRateApplied, UiDpiScale) : 100;
            int h = UiOptionRules.CanvasHeight(Screen.width, Screen.height, rate);
            ui.SetCanvasHeight(h);

            QaUiRateShots();

            if (uiRateLogged != h)
            {
                uiRateLogged = h;
                Debug.Log(FormattableString.Invariant(
                    $"[UIOPT] ui-rate option={goUiRateApplied} effective={rate} dpi={Screen.dpi:0} screen={Screen.width}x{Screen.height} canvas={Screen.width * h / (float)Mathf.Max(1, Screen.height):0}x{h} inGame={UiRateInGame}"));
            }
        }

        // QA (PROJECT_DAWN_QA_UIOPT_WINDOW=1, client env, default OFF): 8 s into the raid captures the plain screen, then opens the option
        //  window on its 화면 tab and captures it 1 s later (uiopt-raid-r<rate>.png / uiopt-window-r<rate>.png), then closes it.
        static readonly bool QaUiOptWindow = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_UIOPT_WINDOW") == "1";
        float qaUoRaidAt = -1;
        int qaUoStep;

        void QaUiRateShots()
        {
            if (!QaUiOptWindow || qaUoStep >= 3 || !AtRaid || sim == null)
            {
                return;
            }

            if (qaUoRaidAt < 0)
            {
                qaUoRaidAt = Time.unscaledTime;
            }

            float age = Time.unscaledTime - qaUoRaidAt;
            string tag = "r" + goUiRate + "-" + Screen.width + "x" + Screen.height;

            if (qaUoStep == 0 && age > 8)
            {
                qaUoStep = 1;
                Capture("uiopt-raid-" + tag + ".png");
            }
            else if (qaUoStep == 1 && age > 9)
            {
                qaUoStep = 2;
                optionWindow = true;
                goTab = 0;
            }
            else if (qaUoStep == 2 && age > 10.5f)
            {
                qaUoStep = 3;
                Capture("uiopt-window-" + tag + ".png");
                Debug.Log("[UIOPT] window shot " + tag + " canvas=" + UiManager.ReferenceWidth.ToString("0") + "x" + UiManager.ReferenceHeight.ToString("0"));
            }
        }

        // a window laid out top-left in the 1067 x 600 xui space keeps the same offset from the canvas centre (the original centres popup
        //  windows in the UI canvas; with UI 크기 < 100 the canvas is larger than 1067 x 600)
        static void UiKeepCentred(RectTransform rt)
        {
            var p = rt.anchoredPosition;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.anchoredPosition = new Vector2(p.x - UiManager.OriginalWidth * .5f, p.y + UiManager.OriginalHeight * .5f);
        }
    }
}
