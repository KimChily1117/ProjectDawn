using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-08 잡몹 체력바 (사용자: "잡몹 체력바는 잡몹 전용이 있어서 그걸로 수정해줘").
    //  원본 contents/system/monsterhpbar_2024/normal.xui (534 x 67): background monster_hp_ver2.img #1, 이름 (43,14), 초상 (13,20) 24 x 24,
    //  whiteHistoryImg #7 / hp_bar_back #2 / hp_bar_front #3 at (41,33) 489 x 9. window.xui 가 normal_container 를 boss_container 와 같은
    //  (0,90)에 둔다. 예전에는 보스 레이드 틀(bossRaidFrame)을 빌려 IMGUI로 그렸다 (DrawBakalMobHealth, uGUI가 없을 때만 남김).
    //  - 줄 색: #2..#6 (빨강·주황·초록·파랑·보라) 순환 규칙은 미확인 → 한 줄짜리 잡몹이라 #2(hp_bar_back 기본값)를 줄 색으로 쓴다.
    //  - 이름: "Lv140 " + .mob 이름. 예전의 "[정예]" / "· Lv.140" / % / 체력 숫자 / 패턴 이름 줄은 원본에 없어 뺐다.
    public sealed partial class RaidDemoApp
    {
        static readonly HashSet<string> UhMobSkip = new HashSet<string> {
            "hp_bar_back", "hp_bar_front", "whiteHistoryImg", // 아래에서 history / line 게이지로 다시 만든다
            "line_count", "infinity", "icon_pos",
            "ignite_only", "damage_increase_olny", "neutralize", "neutralize_tooltip" }; // 보스 시스템 (점화 / 무력화)

        RectTransform uhMobRoot;
        XuiView uhMob;
        Image uhMobFront, uhMobHistory, uhMobFace;
        Text uhMobName;
        int uhMobStamp = -10, uhMobFaceShown = -1;
        string uhMobNameShown;

        void BuildUhMob()
        {
            var layout = uhAtlas.Layout("contents/system/monsterhpbar_2024/normal.xui");

            if (layout == null)
            {
                Debug.LogWarning("[UI_HUD] normal.xui missing: run Tools/ImportXuiUi.py hud");
                return;
            }

            uhMobRoot = uhF.Node(uhRoot, "normal.xui (잡몹)", 0, 90, 534, 67);
            uhMob = XuiBuilder.Build(uhF, layout, uhMobRoot, -1, UhMobSkip);
            var top = uhMob.Rects[0];
            var bar = uhF.Node(top, "hp_bar", 41, 33, 489, 9);
            bar.SetSiblingIndex(1); // 배경 위, 이름 / 초상 아래
            uhMobHistory = uhF.Gauge(bar, "whiteHistoryImg", "interface/newstyle/windows/monster_hp/monster_hp_ver2.img#7", 0, 0, 489, 9);
            uhMobFront = uhF.Gauge(bar, "line", "interface/newstyle/windows/monster_hp/monster_hp_ver2.img#2", 0, 0, 489, 9);
            uhMobName = uhMob.Text("name");
            var faceAt = uhMob.Rect("face");
            var faceImg = uhMob.Image("face");

            if (faceImg != null)
            {
                faceImg.enabled = false;
            }

            uhMobFace = uhF.Frame(faceAt, "portrait", UhBossFacePiece(2186), 0, 0);
            uhMobFace.enabled = false;
            UhShow(uhMobRoot, false);
        }

        void UpdateUhMob()
        {
            var o = BakalHudTarget();

            if (o == null)
            {
                UhShow(uhMobRoot, false);
                return;
            }

            float ratio = SmoothHp(1000 + o.Id, o.Active ? Mathf.Clamp01(o.Hp / Mathf.Max(1, o.MaxHp)) : 0);
            bakalHudTrail = Mathf.MoveTowards(Mathf.Max(bakalHudTrail, ratio), ratio, Time.unscaledDeltaTime * .8f);
            uhMobFront.fillAmount = ratio;
            uhMobHistory.fillAmount = Mathf.Max(ratio, bakalHudTrail);
            string name = BakalMobName(o.Variant);

            if (!ReferenceEquals(name, uhMobNameShown))
            {
                uhMobNameShown = name;

                if (uhMobName != null)
                {
                    uhMobName.text = "Lv140 " + name;
                }
            }

            int face = BakalMobFace(o.Variant);

            if (face != uhMobFaceShown)
            {
                uhMobFaceShown = face;
                uhMobFace.sprite = uhAtlas.Sprite(UhBossFacePiece(face));
                uhMobFace.enabled = uhMobFace.sprite != null;
            }
        }
    }
}
