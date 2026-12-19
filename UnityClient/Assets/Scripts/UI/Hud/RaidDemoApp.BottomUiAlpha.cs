using System;
using ProjectDawn.Combat;
using ProjectDawn.UI;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-12 원본 게임설정 "하단 UI 투명도" (화면 탭, ui/optionwindowver3/optionmain.xui 줄 graphicpanel7: 슬라이드 515, 값 글자 514;
    //  도움말 optionwindow_153 "던전에서 캐릭터와 하단 인터페이스가 겹칠 경우 설정한 투명도가 적용됩니다.").
    //  PROJECT RULE: "던전" = 레이드 / 수련의 방 전투 화면(AtRaid). 마을은 원본처럼 255.
    //  PROJECT RULE: 캐릭터 칸 네 점(발 +-16, 발 위 40 맵 px)을 우리 화면 변환(BattleViewMatrix)으로 화면에 옮긴 뒤 UI 캔버스 단위로 비교한다
    //   (원본은 게임 화면 좌표와 UI 캔버스 크기를 그대로 비교한다; UI 크기 100에서는 둘이 같다. 줌 때 x는 줌을 안 곱하는 원본의 차이는 따르지 않음).
    //  저장: PlayerPrefs "Dawn.Opt.BottomAlpha". QA: --opt-bottom-alpha N (이번 실행만), PROJECT_DAWN_QA_UIOPT=1 이면 [UIOPT] 로그.
    public sealed partial class RaidDemoApp
    {
        int goBottomAlpha = UiOptionRules.BottomAlphaDefault;
        CanvasGroup buaGroup;
        bool buaOver;
        int buaStart = UiOptionRules.OpaqueAlpha, buaShown = UiOptionRules.OpaqueAlpha, buaDuration;
        float buaTimerAt = -1;
        static readonly bool QaUiOpt = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_UIOPT") == "1";

        void UpdateBottomUiAlpha()
        {
            if (uhBottom == null)
            {
                return;
            }

            if (buaGroup == null)
            {
                buaGroup = uhBottom.GetComponent<CanvasGroup>() ?? uhBottom.gameObject.AddComponent<CanvasGroup>();
            }

            PlayerState p = null;

            if (AtRaid && sim != null && net != null)
            {
                int id = net.LocalPlayerId;
                p = sim.Players.Find(x => x.Id == id);
            }

            int alpha;

            if (p == null)
            {
                // no room object in the original (town, loading): 255 at once, no fade
                alpha = UiOptionRules.OpaqueAlpha;
                buaOver = false;
                buaTimerAt = -1;
                buaDuration = 0;
                buaStart = alpha;
            }
            else
            {
                bool over = BottomUiOverlap(p);

                if (over != buaOver)
                {
                    buaOver = over;
                    buaTimerAt = Time.unscaledTime;
                    buaDuration = UiOptionRules.FadeMs;
                    buaStart = buaShown;

                    if (QaUiOpt)
                    {
                        Debug.Log("[UIOPT] bottom overlap=" + over + " target=" + (over ? UiOptionRules.BottomAlphaByte(goBottomAlpha) : 255) + " from=" + buaStart);
                    }
                }

                int target = over ? UiOptionRules.BottomAlphaByte(goBottomAlpha) : UiOptionRules.OpaqueAlpha;
                int elapsed = buaTimerAt < 0 ? 0 : (int)((Time.unscaledTime - buaTimerAt) * 1000f);
                alpha = UiOptionRules.Lerp(buaStart, target, elapsed, buaDuration);
            }

            if (alpha != buaShown || Mathf.Abs(buaGroup.alpha - alpha / 255f) > .0001f)
            {
                buaShown = alpha;
                buaGroup.alpha = alpha / 255f;
            }

            // QA (PROJECT_DAWN_QA_UIOPT=1): one shot 0.5 s after each overlap change, at most 8
            if (QaUiOpt && p != null && buaTimerAt >= 0 && buaQaShotAt != buaTimerAt && Time.unscaledTime - buaTimerAt > .5f && buaQaShots < 8)
            {
                buaQaShotAt = buaTimerAt;
                string name = "uiopt-bottom-" + (buaQaShots++).ToString("00") + (buaOver ? "-over" : "-clear") + "-a" + buaShown + "-t" + sim.TickIndex + ".png";
                Capture(name);
                Debug.Log("[UIOPT] shot=" + name + " option=" + goBottomAlpha + " alpha=" + buaShown);
            }
        }

        float buaQaShotAt = -1;
        int buaQaShots;

        bool BottomUiOverlap(PlayerState p)
        {
            Vector2 shown;

            if (!displayPositions.TryGetValue(p.Id, out shown))
            {
                shown = p.Position;
            }

            var m = BattleViewMatrix();
            var foot = ScreenAt(shown, Mathf.Max(0, p.JumpHeight) * 65f); // frame px, y down
            float up = UiOptionRules.CharHeight * MapFitY;
            Vector2 l = m.MultiplyPoint3x4(foot - new Vector2(UiOptionRules.CharHalfWidth, 0)),
                r = m.MultiplyPoint3x4(foot + new Vector2(UiOptionRules.CharHalfWidth, 0)),
                f = m.MultiplyPoint3x4(foot),
                t = m.MultiplyPoint3x4(foot - new Vector2(0, up));
            // screen px (GUI, y down) -> UI canvas units (CanvasScaler matches height: one factor)
            float k = UiManager.ReferenceHeight / Mathf.Max(1f, Screen.height);
            return UiOptionRules.Overlaps(Screen.width * k, UiManager.ReferenceHeight, l.x * k, r.x * k, t.y * k, f.y * k);
        }
    }
}
