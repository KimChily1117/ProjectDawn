using System;
using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-09 수련의 방, second round (user: "수련의 방 미비된 기능 더 넣어보자" -> 소환·제거와 몬스터 설정 / 전투 리포트 / 타이머·스탑워치).
    //  Original data: Research/training-room-20261208/REPORT.md 3.2 .. 3.6, outline/*.outline.txt, lists/string__ui.kor.str.txt.
    //  Art and layouts: Tools/xui_groups_training.py -> Resources/UiTraining (Tools/ImportXuiUi.py training).
    //
    //  연습설정   ui/timetrainingroom/trainingdungeonmain.xui (572 x 296, HAlign LEFT / VAlign TOP, AlignOffset 1, 12) with its side tab
    //            (TrainingDungeon_ver3 #60 "연습설정", IDC_BTN_SHOW) and the hotkeys + / -.
    //            Working controls: btnSelectMonster (샌드백 / 황금 샌드백), IDC_MONSTER_HPMAX (HP 무한대, HP 100 % .. 10 %),
    //            IDC_PROC_TYPE_RADIO (일반 / 스탑워치 / 타이머), cbTime ([timer list] 10 / 15 / 20 / 25 / 30 / 40 / 60 초), btnSummon (Insert),
    //            btnUnSummon (Delete), btnReturnToVillage (F12), btnResetSkillCoolTime (BackSpace), btnDmgAnal (전투 분석).
    //            "각종 설정과 수치는 소환 시 적용됩니다" (time_training_text_03): the choices travel with the summon op only.
    //            Everything else of the window is drawn faded and does nothing (던전 설정, 레벨, 상태이상, 피격 조건, the character buffs
    //            and check boxes, 입장상태초기화, 아이템발동, 챌린지 열람): not built.
    //  시간      IDC_TIME_DRAW (TrainingDungeon_ver3 #16, 140 x 29 at 424, 476 of the window): 스탑워치 counts up from the summon, 타이머
    //            counts down ("몬스터 소환시 시간 기록을 시작하고, 제거 시 종료됩니다." / "몬스터 소환시 지정한 시간만큼 시간이 줄어듭니다.").
    //  결과      timetrainingresult.xui "데미지 결과" when a timer ran out (or its monster died), timetrainingtimeresult.xui "격파 시간"
    //            when a stopwatch ended (TIME_TEXT format "999` 59`` 59" = minutes, seconds, hundredths as the layout's sample text).
    //  전투 리포트 ui/skill/skillanalysisreporter.xui (522 x 467): 스킬 / 사용횟수 / 총합데미지 / 평균데미지 / 점유율, nine rows, 총합, 리셋하기.
    //
    //  PROJECT RULES (the original engine behaviour is 미확인, REPORT 6):
    //   - the window title "수련의 방" (the xui has no TitleString), the monster picker as a small list under btnSelectMonster instead of the
    //     tree window trainingdungeonsummonmonster.xui (two monsters only), the text of the time plate (font / digits are engine-drawn);
    //   - 데미지 결과 shows this character's summed shown damage of the timer (solo room: the first row only; the face slot stays empty,
    //     this client has no portrait sprite); a timer ended by Delete shows no result;
    //   - 전투 리포트: 사용횟수 = casts ("Skill" events; skills without a cast event, e.g. 평타, count their hits), 평균데미지 = 총합 / 사용횟수,
    //     점유율 = 총합 / all, rows ordered by 총합; the sort buttons, 그래프 tab, share buttons, DPS 보기 and the combo boxes are not built.
    public sealed partial class RaidDemoApp
    {
        // ---------------- choices and ops ----------------
        int tdKind = 1, tdHp, tdProc, tdTimer = 4; // HP 0 = 무한대; tdTimer = index into RaidSimulation.TrainingTimerList (30 초)
        bool tdShown = true, tdReport, tdWasRoom, tdWasRaid;
        int tdResult; // 0 none, 1 데미지 결과, 2 격파 시간
        int tdSeqSeen = -1, tdEndSeen = -1;
        double tdResultDamage;
        int tdResultTicks;
        static readonly string[] TdMonsterNames = { "샌드백", "황금 샌드백" };
        static readonly int[] TdMonsterFaces = { 1452, 2189 };
        static readonly int[] TdHpValues = { 0, 100, 90, 80, 70, 60, 50, 40, 30, 20, 10 };
        static string TdHpName(int pct) => pct == 0 ? "HP 무한대" : "HP " + pct + "%";

        void TdSend(long op)
        {
            if (InTrainingRoom && net != null && net.Dawn != null)
            {
                net.Dawn.SendTrainingOp(op);
            }
        }

        void TdReset()
        {
            TdSend(RaidSimulation.TrainingOp(RaidSimulation.TrOpReset));
            TrainingMeterClear();
        }

        void TdSummon()
        {
            int sec = tdProc == 2 ? RaidSimulation.TrainingTimerList[Mathf.Clamp(tdTimer, 0, RaidSimulation.TrainingTimerList.Length - 1)] : 0;
            TdSend(RaidSimulation.TrainingOp(RaidSimulation.TrOpSummon, tdKind, tdHp, tdProc, sec));
            FlowRecord("TrainingSummon kind=" + tdKind + " hp=" + tdHp + " proc=" + tdProc + " sec=" + sec);
        }

        // 2026-12-09 던전 설정 (user: "맵도 바꿀수있어야하는거아니야?"): the slot shows the chosen dungeon ([slot image] + name of
        //  etc/timetrainingdungeonlist.etc), "던전 설정 적용" sends it. The original opens the 던전 선택 tree (trainingdungeonselectdungeon.xui,
        //  an engine-drawn CNTree); here the slot opens the same kind of list the monster button has (three dungeons are built).
        int tdMap, tdMapShown = -1;
        Image tdSlotImage;
        Text tdSlotName;
        static readonly string[] TdSlotArt =
        {
            "interface2/timetrainingroom/trainingdungeon_selectdungeonslot.img#0",
            "contents/2025/artificialgodraid/worldmap/dungeonslot/artificialgod.img#0",
            "contents/2022/110levelextensionsystem/contentsguide/equipmentcontentsguide/equipmentguiderenew.img#10",
        };

        void TdApplyMap()
        {
            TdSend(RaidSimulation.TrainingOp(RaidSimulation.TrOpMap, tdMap));
            TrainingMeterClear();
            FlowRecord("TrainingMap map=" + tdMap + " id=" + RaidSimulation.TrainingMapIds[Mathf.Clamp(tdMap, 0, RaidSimulation.TrainingMaps - 1)]);
        }

        void TdRemove()
        {
            TdSend(RaidSimulation.TrainingOp(RaidSimulation.TrOpRemove));
            FlowRecord("TrainingRemove");
        }

        // ---------------- per frame ----------------
        const string TdWc = "interface/windowcommon.img#", TdVer3 = "interface2/timetrainingroom/trainingdungeon_ver3.img#";
        static readonly Color32 TdTextColor = new Color32(230, 230, 230, 255), TdHot = new Color32(255, 227, 101, 255);
        GameObject tdRoot, tdResRoot1, tdResRoot2, tdRepRoot;
        RectTransform tdWin, tdPlate, tdOpenList, tdRepWin;
        Text tdPlateText;
        XuiView tdView, tdRes1, tdRes2, tdRep;
        XuiLayout tdL;
        bool tdFailed;
        sealed class TdCheck
        {
            public UiButton b;
            public Func<bool> get;
        }
        sealed class TdCombo
        {
            public Text text;
            public Func<string> get;
            public CanvasGroup group;
            public Func<bool> on;
        }
        readonly List<TdCheck> tdChecks = new List<TdCheck>();
        readonly List<TdCombo> tdCombos = new List<TdCombo>();
        Image tdFace;
        Text tdName;
        UiButton tdUnSummon;
        int tdFaceShown = -1;

        void UpdateUiTrainingRoom()
        {
            bool room = InTrainingRoom && UiHudReady;
            // 2026-12-09 (user: the 전투 리포트 in the ordinary dungeons too): the report counts in every raid; a new raid starts it again
            bool raid = inGame && sim != null && UiHudReady;

            if (raid != tdWasRaid)
            {
                tdWasRaid = raid;
                tdReport = false;
                TdReportClear();
                trainingSeen.Clear();
            }

            if (raid && !room)
            {
                TrainingMeterRead(); // in the room UpdateTrainingHud reads the events
            }

            if (!room)
            {
                if (tdWasRoom)
                {
                    tdWasRoom = false;
                    TdSetActive(tdRoot, false);
                    TdSetActive(tdResRoot1, false);
                    TdSetActive(tdResRoot2, false);
                }

                if (raid)
                {
                    UpdateTdReport();
                }
                else
                {
                    TdSetActive(tdRepRoot, false);
                }

                return;
            }

            var tr = sim.Training;

            if (!tdWasRoom)
            {
                // entering: the window is open, nothing is shown from the room before
                tdWasRoom = true;
                tdShown = true;
                tdResult = 0;
                tdSeqSeen = tr[RaidSimulation.TrSeq];
                tdEndSeen = tr[RaidSimulation.TrSeq];
                tdMap = sim.TrainingMapIndex;
            }

            if (tdRoot == null && !tdFailed)
            {
                BuildUiTrainingMain();
            }

            if (tdRoot == null || tdPlate == null)
            {
                return;
            }

            TdSetActive(tdRoot, true);

            if (tdWin.gameObject.activeSelf != tdShown)
            {
                tdWin.gameObject.SetActive(tdShown);

                if (!tdShown && tdOpenList != null)
                {
                    tdOpenList.gameObject.SetActive(false);
                    tdOpenList = null;
                }
            }

            // a new summon: the damage text starts again and an open result closes
            if (tr[RaidSimulation.TrSeq] != tdSeqSeen)
            {
                tdSeqSeen = tr[RaidSimulation.TrSeq];
                tdResult = 0;
                TrainingMeterClear();
            }

            // the clock ended: the result window
            if (tr[RaidSimulation.TrClockEnd] > 0 && tdEndSeen != tr[RaidSimulation.TrSeq])
            {
                tdEndSeen = tr[RaidSimulation.TrSeq];
                int how = tr[RaidSimulation.TrEndKind];

                if (tr[RaidSimulation.TrProc] == 1)
                {
                    tdResult = 2;
                    tdResultTicks = Mathf.Max(0, tr[RaidSimulation.TrClockEnd] - tr[RaidSimulation.TrClockStart]);
                }
                else if (tr[RaidSimulation.TrProc] == 2 && how != RaidSimulation.TrEndRemoved)
                {
                    tdResult = 1;
                }

                FlowRecord("TrainingClockEnd proc=" + tr[RaidSimulation.TrProc] + " how=" + how + " ticks="
                    + (tr[RaidSimulation.TrClockEnd] - tr[RaidSimulation.TrClockStart]) + " damage=" + (long)trainingTotal);
            }

            if (tdShown)
            {
                foreach (var c in tdChecks)
                {
                    bool on = c.get();

                    if (c.b.Checked != on)
                    {
                        c.b.Checked = on;
                        c.b.Refresh();
                    }
                }

                foreach (var c in tdCombos)
                {
                    string s = c.get();

                    if (c.text.text != s)
                    {
                        c.text.text = s;
                    }

                    if (c.group != null)
                    {
                        c.group.alpha = c.on() ? 1f : .45f;
                        c.group.blocksRaycasts = c.on();
                    }
                }

                if (tdFaceShown != tdKind)
                {
                    tdFaceShown = tdKind;

                    if (tdFace != null)
                    {
                        tdFace.sprite = trAtlas.Sprite("monster/monsterface.img#" + TdMonsterFaces[tdKind - 1]);
                        tdFace.enabled = tdFace.sprite != null;
                    }

                    if (tdName != null)
                    {
                        tdName.text = TdMonsterNames[tdKind - 1];
                    }
                }

                if (tdMapShown != tdMap)
                {
                    tdMapShown = tdMap;

                    if (tdSlotImage != null)
                    {
                        tdSlotImage.sprite = trAtlas.Sprite(TdSlotArt[tdMap]);
                        tdSlotImage.enabled = tdSlotImage.sprite != null;
                    }

                    if (tdSlotName != null)
                    {
                        tdSlotName.text = RaidSimulation.TrainingMapNames[tdMap];
                    }
                }

                if (tdUnSummon != null && tdUnSummon.Interactable != sim.TrainingMobHere)
                {
                    tdUnSummon.Interactable = sim.TrainingMobHere;
                    tdUnSummon.Refresh();
                }
            }

            UpdateTdPlate(tr);
            UpdateTdResults();
            UpdateTdReport();
        }

        // faded and deaf (not built). GetComponent on a missing component is a fake null in the editor: no ?? here
        static void TdFade(Transform t)
        {
            var g = t.GetComponent<CanvasGroup>();

            if (g == null)
            {
                g = t.gameObject.AddComponent<CanvasGroup>();
            }

            g.alpha = .45f;
            g.interactable = false;
            g.blocksRaycasts = false;
        }

        static void TdSetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on)
            {
                go.SetActive(on);
            }
        }

        static string TdTime(int ticks)
        {
            int cs = Mathf.Max(0, ticks) * 100 / 60;
            return (cs / 6000) + "` " + (cs / 100 % 60).ToString("00") + "`` " + (cs % 100).ToString("00");
        }

        void UpdateTdPlate(int[] tr)
        {
            bool on = tr[RaidSimulation.TrProc] != 0 && tr[RaidSimulation.TrClockStart] > 0;

            if (tdPlate.gameObject.activeSelf != on)
            {
                tdPlate.gameObject.SetActive(on);
            }

            if (!on)
            {
                return;
            }

            int end = tr[RaidSimulation.TrClockEnd] > 0 ? tr[RaidSimulation.TrClockEnd] : sim.TickIndex;
            int run = Mathf.Max(0, end - tr[RaidSimulation.TrClockStart]);
            int show = tr[RaidSimulation.TrProc] == 2 ? Mathf.Max(0, tr[RaidSimulation.TrTimerSec] * 60 - run) : run;
            string s = TdTime(show);

            if (tdPlateText.text != s)
            {
                tdPlateText.text = s;
            }
        }

        // ---------------- 연습설정 (trainingdungeonmain.xui) ----------------
        void BuildUiTrainingMain()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return;
            }

            tdFailed = true; // one try: a build that throws is not repeated every frame
            trAtlas = UiAtlas.Load("UiTraining/uitraining");
            var L = trAtlas != null ? trAtlas.Layout("ui/timetrainingroom/trainingdungeonmain.xui") : null;

            if (L == null)
            {
                Debug.LogError("[UI_LAYER] training main layout missing (Tools/ImportXuiUi.py training)");
                return;
            }

            ui.EnsureEventSystem();

            if (trF == null)
            {
                trF = new UiFactory(ui, trAtlas);
            }

            tdL = L;
            var nodes = L.Nodes;
            tdRoot = new GameObject("training main (timetrainingroom/trainingdungeonmain.xui)", typeof(RectTransform));
            var root = (RectTransform)tdRoot.transform;
            root.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(root);
            // POPUPWINDOW 572 x 296 at AlignOffset 1, 12; the tab hangs 23 px to its left, so the window starts 25 px in
            float w = nodes[0].w, h = nodes[0].h;
            const float winX = 26, winY = 12;
            tdWin = trF.Node(root, "TrainingDungeonMain", winX, winY, w, h);
            UiChrome(trF, tdWin, w, h, "수련의 방", () => tdShown = false);
            var skip = new HashSet<string>
            {
                "IDC_MONSTER_STATE_MAIN", "dungeonList", "monsterList", "ToolTip", "1000", "btnTogglePvP", "btnToggleDraw", "IDC_TIME_DRAW",
                "cbBuffCri",
            };
            var v = tdView = XuiBuilder.Build(trF, L, tdWin, -1, skip);
            int board = 2; // the window's own NinePatch #83 board: the combo boxes' body (engine-drawn in the original)
            var bp = L.Img(board, "imageIndex");
            var border = XuiBuilder.NineBorder(trF, L, board, bp);

            // the side tab stays when the window is hidden
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].parent == -1 && nodes[i].cls == "CNUIControlImage" && v.Rects[i] != null && (L.Img(i, "imageIndex") ?? "").EndsWith("#60"))
                {
                    v.Rects[i].SetParent(root, false);
                    UiFactory.TopLeft(v.Rects[i], winX + nodes[i].x, winY + nodes[i].y, nodes[i].w, nodes[i].h);
                    int show = L.Find("IDC_BTN_SHOW");

                    if (show >= 0 && v.Buttons[show] != null)
                    {
                        foreach (var im in v.Rects[show].GetComponentsInChildren<Image>(true))
                        {
                            im.color = new Color(1, 1, 1, 0); // Alpha=0: a click area over the tab picture
                        }

                        v.Buttons[show].Clicked = () => tdShown = !tdShown;
                    }

                    // "연습설정" in a 10 px column (lineNum 4): one character a line
                    for (int k = 0; k < nodes.Length; k++)
                    {
                        if (nodes[k].parent == i && nodes[k].cls == "CNUIControlText" && v.Texts[k] != null)
                        {
                            v.Texts[k].text = string.Join("\n", L.Attr(k, "string", "").ToCharArray());
                            v.Texts[k].alignment = TextAnchor.UpperCenter;
                            v.Texts[k].horizontalOverflow = HorizontalWrapMode.Overflow;
                            v.Texts[k].verticalOverflow = VerticalWrapMode.Overflow;
                            v.Texts[k].lineSpacing = .95f;
                            v.Texts[k].raycastTarget = false;
                        }
                    }
                }
            }

            // check boxes and radios (engine-drawn art: windowcommon #49.. / #138..)
            for (int i = 0; i < nodes.Length; i++)
            {
                var rt = v.Rects[i];

                if (rt == null || nodes[i].cls != "CNCheckBox" || v.Buttons[i] != null)
                {
                    continue;
                }

                v.Buttons[i] = TdCheckArt(L, i, rt);
            }

            TdRadio(v, "IDC_PROC_NORMAL", 0);
            TdRadio(v, "IDC_PROC_STOP_WATCH", 1);
            TdRadio(v, "IDC_PROC_TIMER", 2);

            // combo boxes
            string[] hpNames = new string[TdHpValues.Length];

            for (int k = 0; k < hpNames.Length; k++)
            {
                hpNames[k] = TdHpName(TdHpValues[k]);
            }

            string[] timeNames = new string[RaidSimulation.TrainingTimerList.Length];

            for (int k = 0; k < timeNames.Length; k++)
            {
                timeNames[k] = RaidSimulation.TrainingTimerList[k] + "초";
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                var rt = v.Rects[i];

                if (rt == null || nodes[i].cls != "CNComboBoxEx")
                {
                    continue;
                }

                string id = nodes[i].id;
                bool wired = id == "IDC_MONSTER_HPMAX" || id == "cbTime";
                trF.Stretch(rt, "body", bp, 0, 0, nodes[i].w, nodes[i].h, border);
                trF.Frame(rt, wired ? "arrow (windowcommon #59)" : "arrow (windowcommon #62)", TdWc + (wired ? 59 : 62), nodes[i].w - 17, 1);
                var t = trF.Text(rt, "text", 6, 0, nodes[i].w - 26, nodes[i].h, 11, TdTextColor, false, 0);
                t.alignment = TextAnchor.MiddleLeft;

                if (id == "IDC_MONSTER_HPMAX")
                {
                    tdCombos.Add(new TdCombo { text = t, get = () => TdHpName(tdHp) });
                    TdList(rt, bp, border, nodes[i].w, nodes[i].h, hpNames, k => tdHp = TdHpValues[k]);
                }
                else if (id == "cbTime")
                {
                    // the time list matters for 타이머 only
                    var g = rt.gameObject.AddComponent<CanvasGroup>();
                    tdCombos.Add(new TdCombo { text = t, get = () => timeNames[Mathf.Clamp(tdTimer, 0, timeNames.Length - 1)], group = g, on = () => tdProc == 2 });
                    TdList(rt, bp, border, nodes[i].w, nodes[i].h, timeNames, k => tdTimer = k);
                }
                else
                {
                    // not built: the original's first item where the string table names it, faded
                    t.text = id == "cbLevel" ? "120"
                        : id == "IDC_MONSTER_ACTIVSTATUS" ? "상태이상 설정"
                        : id == "IDC_COMBOX_BUF_HPMAX" ? "HP 설정"
                        : id == "IDC_COMBOX_BUF_MPMAX" ? "MP 설정"
                        : id == "cbBuffCoolTime" ? "쿨타임 0% 감소"
                        : id == "cbBuffStat" ? "능력치+0"
                        : id == "cbBuffElement" ? "속성강화+0"
                        : id == "cbBuffSpeed" ? "속도+0%" : "";
                    TdFade(rt);
                }
            }

            // the monster button: face, name, a two-row list
            int face = L.Find("monsterFace"), name = L.Find("monsterName"), dungeon = L.Find("monsterDungeon"), lockImage = L.Find("monsterLockImage");
            tdFace = face >= 0 ? v.Images[face] : null;
            tdName = name >= 0 ? v.Texts[name] : null;
            tdFaceShown = -1;

            if (dungeon >= 0 && v.Texts[dungeon] != null)
            {
                v.Texts[dungeon].text = "수련의 방"; // summon-list.md: both monsters' category
            }

            if (lockImage >= 0 && v.Rects[lockImage] != null)
            {
                v.Rects[lockImage].gameObject.SetActive(false);
            }

            int select = L.Find("btnSelectMonster");

            if (select >= 0 && v.Rects[select] != null)
            {
                var list = TdList(v.Rects[select], bp, border, nodes[select].w, nodes[select].h, TdMonsterNames, k => tdKind = k + 1);

                if (v.Buttons[select] != null)
                {
                    v.Buttons[select].Clicked = () => TdToggleList(list);
                }
            }

            // buttons
            TdButton(v, "btnSummon", TdSummon, "소환(Ins)");
            tdUnSummon = TdButton(v, "btnUnSummon", TdRemove, null);
            TdButton(v, "btnReturnToVillage", TrainingLeave, null);
            TdButton(v, "btnResetSkillCoolTime", TdReset, "쿨타임\n초기화"); // lineNum 2 in a 50 px button (where the original breaks the line: 미확인)
            TdButton(v, "btnResetCharacter", null, "입장상태\n초기화");
            TdButton(v, "btnExecuteItemOption", null, "아이템\n발동");
            TdButton(v, "btnDmgAnal", ToggleBattleReport, null);

            // not built: faded, no clicks
            foreach (string id in new[]
            {
                "btnDungeonSettingToolTip", "IDC_MONSTER_STATE_BTN", "WorldmapBuffPanel", "MaxCritical",
                "StuckRate", "SaveEquipmentParameter", "RemoveBurning", "shortcut", "btnResetCharacter", "btnExecuteItemOption", "btnShowChallengeRank",
                "btnClearPreset", "btnSavePreset",
            })
            {
                int i = L.Find(id);

                if (i < 0 || v.Rects[i] == null)
                {
                    continue;
                }

                if (v.Buttons[i] != null)
                {
                    v.Buttons[i].Clicked = null;
                    v.Buttons[i].Interactable = false;
                    v.Buttons[i].Refresh();
                }

                TdFade(v.Rects[i]);
            }

            // 던전 설정: the slot (picture + name), its list, the apply button
            int dungeonName = L.Find("Txt_DungeonName"), slot = L.Find("DungeonSlotBg"), slotImage = L.Find("Img_DungeonSlot");
            tdSlotName = dungeonName >= 0 ? v.Texts[dungeonName] : null;
            tdSlotImage = slotImage >= 0 ? v.Images[slotImage] : null;
            tdMapShown = -1;

            if (tdSlotImage == null && slot >= 0 && v.Rects[slot] != null)
            {
                // the layout's placeholder picture (NoblesseCode.img #1) is not imported: the picture node is made here, under the name
                var holder = slotImage >= 0 && v.Rects[slotImage] != null ? v.Rects[slotImage] : trF.Node(v.Rects[slot], "Img_DungeonSlot", 3, 3, 168, 73);

                if (holder.parent == v.Rects[slot])
                {
                    holder.SetAsFirstSibling();
                }

                tdSlotImage = holder.GetComponent<Image>();

                if (tdSlotImage == null)
                {
                    tdSlotImage = holder.gameObject.AddComponent<Image>();
                    tdSlotImage.material = UiLayers.GraphicMaterial;
                }

                tdSlotImage.raycastTarget = false;
            }

            if (tdSlotName != null)
            {
                tdSlotName.raycastTarget = false;
            }

            foreach (string id in new[] { "DungeonSlotOver", "Selected" })
            {
                int i = L.Find(id);

                if (i >= 0 && v.Rects[i] != null)
                {
                    v.Rects[i].gameObject.SetActive(false); // IsEnable=false: the hover / chosen glow of the tree's slots
                }
            }

            if (slot >= 0 && v.Rects[slot] != null)
            {
                TdList(v.Rects[slot], bp, border, nodes[slot].w, nodes[slot].h, RaidSimulation.TrainingMapNames, k => tdMap = k);
            }

            TdButton(v, "Btn_ApplyDungeonSetting", TdApplyMap, null);

            // the time plate: its own node, at the window's offsets
            int plate = L.Find("IDC_TIME_DRAW");
            float px = plate >= 0 ? nodes[plate].x : 424, py = plate >= 0 ? nodes[plate].y : 476;
            tdPlate = trF.Node(root, "IDC_TIME_DRAW", winX + px, winY + py, 140, 29);
            trF.Frame(tdPlate, "plate (TrainingDungeon_ver3 #16)", TdVer3 + 16, 0, 0);
            tdPlateText = trF.Text(tdPlate, "time", 0, 0, 140, 29, 14, Color.white, true, 1);
            tdPlateText.alignment = TextAnchor.MiddleCenter;
            tdPlate.gameObject.SetActive(false);
            tdRoot.SetActive(false);
            ui.Adopt(tdRoot, UiLayer.Window);
            FlowRecord("UiTrainingMainBuilt nodes=" + nodes.Length);
        }

        UiButton TdCheckArt(XuiLayout L, int i, RectTransform rt)
        {
            var n = L.Nodes[i];
            bool radio = n.parent >= 0 && L.Nodes[n.parent].cls == "CNRadioButton";
            int b0 = radio ? 138 : 49;
            var b = XuiBuilder.ButtonOn(trF, rt, TdWc + b0, TdWc + (b0 + 1), TdWc + (b0 + 2), TdWc + (b0 + 3), Vector2.zero, null, null, Vector2.zero, false);
            b.Check = trAtlas.Sprite(TdWc + (b0 + 2));
            string cap = L.Attr(i, "ButtonName");

            if (!string.IsNullOrEmpty(cap))
            {
                var t = trF.Text(rt, "caption", 16, 0, Mathf.Max(20, n.w - 16), 15, 11, TdTextColor, false, 0);
                t.alignment = TextAnchor.MiddleLeft;
                t.text = cap;
                t.raycastTarget = false;
            }

            b.Interactable = false; // enabled by the wiring
            return b;
        }

        void TdRadio(XuiView v, string id, int value)
        {
            int i = v.Layout.Find(id);

            if (i < 0 || v.Buttons[i] == null)
            {
                Debug.LogWarning("[TRAINING] radio not found " + id);
                return;
            }

            var b = v.Buttons[i];
            b.Interactable = true;
            b.Clicked = () => tdProc = value;
            tdChecks.Add(new TdCheck { b = b, get = () => tdProc == value });
        }

        UiButton TdButton(XuiView v, string id, Action click, string label)
        {
            int i = v.Layout.Find(id);

            if (i < 0 || v.Buttons[i] == null)
            {
                Debug.LogWarning("[TRAINING] button not found " + id);
                return null;
            }

            v.Buttons[i].Clicked = click;

            if (label != null && v.Buttons[i].Label != null)
            {
                v.Buttons[i].Label.text = label;
            }

            return v.Buttons[i];
        }

        // a drop-down list under a control: the board, one 18 px row an item. Lives under the window so it draws over the later controls.
        RectTransform TdList(RectTransform under, string bp, Vector4 border, float w, float h, string[] items, Action<int> pick)
        {
            float lh = items.Length * 18 + 4;
            var list = trF.Node(under, "list", 0, h, w, lh);
            trF.Stretch(list, "board", bp, 0, 0, w, lh, border).raycastTarget = true;

            for (int k = 0; k < items.Length; k++)
            {
                var t = trF.Text(list, "item", 6, 2 + k * 18, w - 12, 18, 11, TdTextColor, false, 0);
                t.alignment = TextAnchor.MiddleLeft;
                t.text = items[k];
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k;
                s.Hovered = (kk, on) => t.color = on ? TdHot : TdTextColor;
                s.Clicked = (kk, btn, n) =>
                {
                    if (btn != 0)
                    {
                        return;
                    }

                    pick(kk);
                    TdToggleList(list);
                };
            }

            list.SetParent(tdWin, true);
            list.gameObject.SetActive(false);

            // a combo opens it by a click on its body; btnSelectMonster wires its own button
            if (under.GetComponent<UiButton>() == null && under.GetComponentInChildren<UiButton>() == null)
            {
                var hit = under.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = UiLayers.GraphicMaterial;
                var open = under.gameObject.AddComponent<UiSlot>();
                open.Clicked = (k, btn, n) =>
                {
                    if (btn == 0)
                    {
                        TdToggleList(list);
                    }
                };
            }

            return list;
        }

        void TdToggleList(RectTransform list)
        {
            bool open = !list.gameObject.activeSelf;

            if (tdOpenList != null && tdOpenList != list)
            {
                tdOpenList.gameObject.SetActive(false);
            }

            list.gameObject.SetActive(open);
            tdOpenList = open ? list : null;

            if (open)
            {
                list.SetAsLastSibling();
            }
        }

        // ---------------- 데미지 결과 / 격파 시간 ----------------
        void UpdateTdResults()
        {
            if (tdResult == 1 && tdResRoot1 == null)
            {
                tdResRoot1 = BuildTdResult("ui/timetrainingroom/timetrainingresult.xui", "데미지 결과", "IDC_CLOSE", out tdRes1);

                if (tdRes1 != null)
                {
                    // solo room: the first row only
                    foreach (string id in new[] { "IDC_2ND", "IDC_3RD", "IDC_4TH" })
                    {
                        int i = tdRes1.Layout.Find(id);

                        if (i >= 0 && tdRes1.Rects[i] != null)
                        {
                            tdRes1.Rects[i].gameObject.SetActive(false);
                        }
                    }
                }
            }

            if (tdResult == 2 && tdResRoot2 == null)
            {
                tdResRoot2 = BuildTdResult("ui/timetrainingroom/timetrainingtimeresult.xui", "격파 시간", "CLOSE_BTN", out tdRes2);
            }

            TdSetActive(tdResRoot1, tdResult == 1);
            TdSetActive(tdResRoot2, tdResult == 2);
            var me = PlayerById(net.LocalPlayerId);
            string who = flowMe != null && !string.IsNullOrEmpty(flowMe.Name) ? flowMe.Name : me != null ? me.Name : "";

            if (tdResult == 1 && tdRes1 != null)
            {
                // the last hits of the timer may still arrive for a moment: the live sum
                tdResultDamage = trainingTotal;
                TdSetText(tdRes1, "IDC_NAME_1ST", who);
                TdSetText(tdRes1, "IDC_DAMAGE_1ST", ((long)tdResultDamage).ToString("N0"));
            }
            else if (tdResult == 2 && tdRes2 != null)
            {
                TdSetText(tdRes2, "NAME_TEXT", who);
                TdSetText(tdRes2, "TIME_TEXT", TdTime(tdResultTicks));
            }
        }

        static void TdSetText(XuiView v, string id, string s)
        {
            int i = v.Layout.Find(id);

            if (i >= 0 && v.Texts[i] != null && v.Texts[i].text != s)
            {
                v.Texts[i].text = s;
            }
        }

        GameObject BuildTdResult(string xui, string title, string closeId, out XuiView view)
        {
            view = null;
            var ui = UiLayers;
            var L = trAtlas != null ? trAtlas.Layout(xui) : null;

            if (ui == null || L == null)
            {
                Debug.LogError("[UI_LAYER] training result layout missing " + xui);
                tdResult = 0;
                return null;
            }

            var go = new GameObject("training result (" + xui + ")", typeof(RectTransform));
            var root = (RectTransform)go.transform;
            root.SetParent(ui.Root(UiLayer.Top), false);
            UhStretch(root);
            // POPUPWINDOW HAlign CENTER / VAlign TOP, AlignOffset 0, 178, inside the engine-drawn chrome (+12, +32 as the confirm window)
            float w = L.Nodes[0].w, h = L.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = trF.Node(root, "window", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, 1f);
            win.anchoredPosition = new Vector2(0, -178);
            UiChrome(trF, win, cw, ch, L.Attr(0, "TitleString", title), () => tdResult = 0);
            var body = trF.Node(win, "body", 6, 26, w, h);
            view = XuiBuilder.Build(trF, L, body, -1, new HashSet<string>());

            // the title's line (TrainingDungeon_ver3 #17, 382 x 5) is written at x -205: where the engine puts it is 미확인; centred here
            for (int i = 0; i < L.Nodes.Length; i++)
            {
                if (view.Rects[i] != null && (L.Img(i, "imageIndex") ?? "").EndsWith("trainingdungeon_ver3.img#17"))
                {
                    UiFactory.TopLeft(view.Rects[i], (w - L.Nodes[i].w) / 2f, L.Nodes[i].y, L.Nodes[i].w, L.Nodes[i].h);
                }
            }

            int close = L.Find(closeId);

            if (close >= 0 && view.Buttons[close] != null)
            {
                view.Buttons[close].Clicked = () => tdResult = 0;
            }

            go.SetActive(false);
            ui.Adopt(go, UiLayer.Top);
            return go;
        }

        // ---------------- 전투 리포트 (skillanalysisreporter.xui) ----------------
        sealed class TdSkillRow
        {
            public int skill, casts, hits;
            public double total;
        }

        readonly Dictionary<int, TdSkillRow> tdRows = new Dictionary<int, TdSkillRow>();
        readonly List<TdSkillRow> tdSorted = new List<TdSkillRow>();
        bool tdRowsDirty = true;
        int tdRepScroll;
        const int TdRepRows = 9;
        readonly RawImage[] tdRepIcon = new RawImage[TdRepRows];
        readonly Text[] tdRepRank = new Text[TdRepRows], tdRepName = new Text[TdRepRows];
        readonly Text[,] tdRepCell = new Text[TdRepRows, 4];
        readonly Text[] tdRepTotal = new Text[3];
        Text tdRepSetting, tdRepWhere;

        TdSkillRow TdRow(int skill)
        {
            TdSkillRow r;

            if (!tdRows.TryGetValue(skill, out r))
            {
                tdRows[skill] = r = new TdSkillRow { skill = skill };
            }

            tdRowsDirty = true;
            return r;
        }

        void TdReportHit(int skill, double shown)
        {
            var r = TdRow(skill);
            r.hits++;
            r.total += shown;
        }

        void TdReportCast(int skill)
        {
            TdRow(skill).casts++;
        }

        // the 내 정보 window's 전투 button (AnalysisDamageButton) and the room's 전투 분석 button
        void ToggleBattleReport()
        {
            if (!(inGame && sim != null))
            {
                return; // nothing to report in town
            }

            tdReport = !tdReport;

            if (tdReport && tdRepRoot != null)
            {
                tdRepRoot.transform.SetAsLastSibling();
            }
        }

        void TdReportClear()
        {
            tdRows.Clear();
            tdRowsDirty = true;
            tdRepScroll = 0;
        }

        void UpdateTdReport()
        {
            if (tdReport && tdRepRoot == null)
            {
                BuildTdReport();
            }

            TdSetActive(tdRepRoot, tdReport);

            if (!tdReport || tdRepRoot == null)
            {
                return;
            }

            // wheel over the window: more than nine skills
            float wheel = Input.mouseScrollDelta.y;

            if (wheel != 0 && tdRows.Count > TdRepRows)
            {
                var m = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

                if (UiLayers.ScreenRect(tdRepWin).Contains(m))
                {
                    tdRepScroll = Mathf.Clamp(tdRepScroll + (wheel < 0 ? 1 : -1), 0, tdRows.Count - TdRepRows);
                    tdRowsDirty = true;
                }
            }

            string setting = !sim.IsTraining ? ""
                : TdMonsterNames[Mathf.Clamp(sim.Training[RaidSimulation.TrKind], 1, 2) - 1] + " / " + TdHpName(sim.Training[RaidSimulation.TrHpPct])
                + (sim.Training[RaidSimulation.TrProc] == 1 ? " / 스탑워치"
                    : sim.Training[RaidSimulation.TrProc] == 2 ? " / 타이머 " + sim.Training[RaidSimulation.TrTimerSec] + "초" : " / 일반");
            string where = sim.IsTraining ? "수련의 방" : "";

            if (tdRepWhere != null && tdRepWhere.text != where)
            {
                tdRepWhere.text = where;
            }

            if (tdRepSetting != null && tdRepSetting.text != setting)
            {
                tdRepSetting.text = setting;
            }

            if (!tdRowsDirty)
            {
                return;
            }

            tdRowsDirty = false;
            tdSorted.Clear();
            double all = 0;
            int uses = 0;

            foreach (var r in tdRows.Values)
            {
                tdSorted.Add(r);
                all += r.total;
                uses += r.casts > 0 ? r.casts : r.hits;
            }

            tdSorted.Sort((a, b) => b.total != a.total ? b.total.CompareTo(a.total) : a.skill.CompareTo(b.skill));
            tdRepScroll = Mathf.Clamp(tdRepScroll, 0, Mathf.Max(0, tdSorted.Count - TdRepRows));
            var me = PlayerById(net.LocalPlayerId);

            for (int k = 0; k < TdRepRows; k++)
            {
                int at = k + tdRepScroll;
                bool on = at < tdSorted.Count;
                tdRepIcon[k].gameObject.SetActive(on);
                tdRepRank[k].text = on ? (at + 1).ToString() : "";

                for (int c = 0; c < 4; c++)
                {
                    if (!on)
                    {
                        tdRepCell[k, c].text = "";
                    }
                }

                tdRepName[k].text = "";

                if (!on)
                {
                    continue;
                }

                var r = tdSorted[at];
                var def = r.skill >= 0 ? (me != null ? SkillBook.Get((SkillId)r.skill, me.Job) : SkillBook.Get((SkillId)r.skill)) : null;
                var icon = def != null ? SkillIcon(def) : null;
                tdRepIcon[k].texture = icon;
                tdRepIcon[k].enabled = icon != null;

                if (icon == null)
                {
                    tdRepName[k].text = def != null && !string.IsNullOrEmpty(def.Name) ? def.Name : "기타"; // no icon (평타, set effects): the name
                }

                int n = r.casts > 0 ? r.casts : r.hits;
                tdRepCell[k, 0].text = n.ToString("N0");
                tdRepCell[k, 1].text = ((long)r.total).ToString("N0");
                tdRepCell[k, 2].text = n > 0 ? ((long)(r.total / n)).ToString("N0") : "0";
                tdRepCell[k, 3].text = all > 0 ? (r.total / all * 100).ToString("0.0") + "%" : "0.0%";
            }

            tdRepTotal[0].text = uses.ToString("N0");
            tdRepTotal[1].text = ((long)all).ToString("N0");
            tdRepTotal[2].text = uses > 0 ? ((long)(all / uses)).ToString("N0") : "0";
        }

        void BuildTdReport()
        {
            var ui = UiLayers;

            if (trAtlas == null)
            {
                trAtlas = UiAtlas.Load("UiTraining/uitraining"); // opened outside the room first
            }

            if (trF == null && ui != null && trAtlas != null)
            {
                ui.EnsureEventSystem();
                trF = new UiFactory(ui, trAtlas);
            }

            var L = trAtlas != null ? trAtlas.Layout("ui/skill/skillanalysisreporter.xui") : null;

            if (ui == null || L == null)
            {
                Debug.LogError("[UI_LAYER] training report layout missing (Tools/ImportXuiUi.py training)");
                tdReport = false;
                return;
            }

            var nodes = L.Nodes;
            tdRepRoot = new GameObject("training report (skill/skillanalysisreporter.xui)", typeof(RectTransform));
            var root = (RectTransform)tdRepRoot.transform;
            root.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(root);
            // POPUPWINDOW 522 x 467, HAlign CENTER / VAlign MIDDLE, AlignOffset -28, 10
            float w = nodes[0].w, h = nodes[0].h, cw = w + 12, ch = h + 32;
            var win = tdRepWin = trF.Node(root, "SkillAnalysisReporter", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            win.anchoredPosition = new Vector2(-28, -10);
            UiChrome(trF, win, cw, ch, L.Attr(0, "TitleString", "전투 리포트"), () => tdReport = false);
            var body = trF.Node(win, "body", 6, 26, w, h);
            var skip = new HashSet<string> { "TAB", "30", "COMBO_1", "COMBO_2", "ESICON", "IDC_TIMELINE_BTN" };
            var v = tdRep = XuiBuilder.Build(trF, L, body, -1, skip);

            // not built: share buttons, the two check boxes (art + caption, faded)
            for (int i = 0; i < nodes.Length; i++)
            {
                var rt = v.Rects[i];

                if (rt == null)
                {
                    continue;
                }

                if (nodes[i].cls == "CNCheckBox" && v.Buttons[i] == null)
                {
                    v.Buttons[i] = TdCheckArt(L, i, rt);
                    TdFade(rt);
                }
                else if (nodes[i].id.StartsWith("SHARE_") || nodes[i].id == "totalShare")
                {
                    if (v.Buttons[i] != null)
                    {
                        v.Buttons[i].Interactable = false;
                        v.Buttons[i].Refresh();
                    }

                    TdFade(rt);
                }
            }

            TdButton(v, "IDC_RESET", TdReportClear, null);
            int whereNode = L.Find("DUNGEON_TEXT");
            tdRepWhere = whereNode >= 0 ? v.Texts[whereNode] : null;
            int data = L.Find("IDC_TRAINING_BUFF_DATA");
            tdRepSetting = data >= 0 ? v.Texts[data] : null;
            // rows: rank (28), icon (42, 72 + 34 i, 28 x 28), then the four columns under their header buttons
            float[] colX = { 79, 184, 289, 394 }, colW = { 104, 104, 104, 105 };

            for (int k = 0; k < TdRepRows; k++)
            {
                float y = 72 + 34 * k;
                tdRepRank[k] = trF.Text(body, "rank", 22, y + 8, 18, 13, 11, TdTextColor, false, 1);
                tdRepRank[k].alignment = TextAnchor.MiddleCenter;
                var ir = trF.Node(body, "icon", 42, y, 28, 28);
                tdRepIcon[k] = ir.gameObject.AddComponent<RawImage>();
                tdRepIcon[k].raycastTarget = false;
                tdRepIcon[k].material = trF.Ui.GraphicMaterial;
                tdRepName[k] = trF.Text(body, "name", 40, y + 8, 38, 13, 10, TdTextColor, false, 0);
                tdRepName[k].alignment = TextAnchor.MiddleLeft;
                tdRepName[k].horizontalOverflow = HorizontalWrapMode.Overflow;

                for (int c = 0; c < 4; c++)
                {
                    tdRepCell[k, c] = trF.Text(body, "cell", colX[c], y + 8, colW[c], 13, 11, TdTextColor, false, 1);
                    tdRepCell[k, c].alignment = TextAnchor.MiddleCenter;
                }
            }

            // 총합 row: totalCount / totalDamage / totalAvg (board 20, 52 + 59 / 164 / 269, 337)
            for (int c = 0; c < 3; c++)
            {
                tdRepTotal[c] = trF.Text(body, "total", colX[c], 52 + 336, colW[c], 15, 11, TdTextColor, false, 1);
                tdRepTotal[c].alignment = TextAnchor.MiddleCenter;
            }

            tdRowsDirty = true;
            tdRepRoot.SetActive(false);
            ui.Adopt(tdRepRoot, UiLayer.Window);
            FlowRecord("UiTrainingReportBuilt nodes=" + nodes.Length);
        }
    }
}
