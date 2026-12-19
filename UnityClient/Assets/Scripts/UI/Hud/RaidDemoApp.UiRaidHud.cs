using ProjectDawn.Combat;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-06 Phase 4.9 follow-up 5 (user: "남은 UI 작업도 전부 원본으로 진행해"): the raid-screen parts that were still IMGUI, on the Hud layer
    //  under the uGUI HUD root, from Resources/UiNRaid (Tools/ImportXuiUi.py group 'nraid', Tools/xui_groups_nraid.py):
    //  1. [TARGET CASTING] screen gauges (EX GAUGE MODE; Nabel cast / Anima split / Eldir scan / 서리 태풍 / prototype / Bakal mains / Hismar):
    //     face = the ACT's [IMG] frame (Monster/MonsterFace.img, Harlem_Assault face or a BossPatternGauge.img icon), bar back
    //     BossPatternGauge.img #1 + fill #2 tinted by the ACT's [COLOR], name above the bar (white outline 13). Layout as the v86 IMGUI gauge
    //     (measured on nabel.mp4 5:58: face box 23 x 21 left, bar to x 118 along the bottom, bottom-centre at frame y 620). Removed: the
    //     self-drawn black face box and its 1 px line (an engine line sampled off the footage, no data).
    //  2. the custom parrying QTE: contents/2025/artificialgodraid/ui/monsterpatternui/customparryingui.xui as is (background NabelUI #8,
    //     PlayControl: PlayGauge #1, SuccessArea #4 + Left / Right, Handle with Disable / Enable medallions, keyui_back Tutorial_Control #77 with
    //     keyui_keyText "X" (<20::cargoPassword_123>), remain_time_txt "나벨..!!" (<20::custom_parrying_0>); InputControl: InputTotalGauge #0,
    //     InputCurrentGauge #4, key Tutorial_Control #84, "외면하지마, 떠올려!!" (<20::custom_parrying_1>)), over the grabbed player's head.
    //     Used by the 예정된 멸망 clear QTE and the pattern-6 coop QTE (both follow [CUSTOM PARRYING APPENDAGE], parry-system-source.md).
    //     Replaces the IMGUI parts and the self-made "X" caption (the original key text exists: keyui_keyText).
    //  3. Muse note selection, live key echo and performance progress (uGUI).
    public sealed partial class RaidDemoApp
    {
        UiAtlas urAtlas;
        UiFactory urF;
        RectTransform urRoot;
        bool UrReady => urRoot != null;
        const string UrBpg = "interface2/dungeon/bosspatterngauge.img#", UrMuse = "character/archer/effect/sensation/gage/museui.img#";

        void BuildUrHud()
        {
            if (urAtlas == null)
            {
                urAtlas = UiAtlas.Load("UiNRaid/uinraid");
            }

            if (urAtlas == null || uhF == null)
            {
                return;
            }

            urF = new UiFactory(uhF.Ui, urAtlas);
            urRoot = uhF.Node(uhRoot, "raid screen parts (follow-up 5)", 0, 0, 0, 0);
            UhStretch(urRoot);

            for (int i = 0; i < UrGaugeSlots; i++)
            {
                urGauge[i] = BuildUrGauge(i);
            }

            BuildUrQte();
            BuildUrMuse();
            BuildUrNotice();
            BuildUrCount(); // 2026-12-11 Ergon main-pattern count (RaidDemoApp.UiRaidCount.cs)
            BuildUaPanel(); // 2026-12-06 the 12p raid party status window (RaidDemoApp.UiAlliance.cs)
        }

        // ================= 4. centre notice (raid buff grant / use, nightmare stay help) =================
        // ui/noticetext/noticetextwindow.xui (layout from the UiFlow atlas, as the flow notices): white outlined body + yellow sub line
        RectTransform urNotice;
        Text urNoticeBody, urNoticeSub;
        int urNoticeStamp = -100;
        string urNoticeBodyText, urNoticeSubText;

        void BuildUrNotice()
        {
            var atlas = UiAtlas.Load("UiFlow/uiflow");
            var layout = atlas != null ? atlas.Layout("ui/noticetext/noticetextwindow.xui") : null;
            urNotice = urF.Node(urRoot, "raid notice (noticetextwindow.xui)", 0, 0, 800, 200);
            urNotice.anchorMin = urNotice.anchorMax = new Vector2(.5f, .5f);
            urNotice.pivot = new Vector2(.5f, 1);
            urNotice.anchoredPosition = new Vector2(0, 100);
            int label = layout != null ? layout.Find("2") : -1, subAt = layout != null ? layout.Find("sub") : -1;
            int lineHeight = label >= 0 ? Mathf.RoundToInt(layout.AttrFloat(label, "lineHeight", 24)) : 24;
            var yellow = new Color32(255, 221, 105, 255);
            urNoticeBody = urF.Text(urNotice, "body", 0, 0, 800, lineHeight, 16, Color.white, true, 1);
            urNoticeSub = urF.Text(urNotice, "sub", subAt >= 0
                ? layout.Nodes[subAt].x
                : 100, subAt >= 0 ? layout.Nodes[subAt].y : 30, 600, 20, 14,
                subAt >= 0 ? layout.AttrColor(subAt, "TextColor", yellow) : (Color)yellow, true, 1);
            urNoticeBody.text = urNoticeSub.text = "";
            UhShow(urNotice, false);
        }

        // called from the IMGUI pass on Repaint (DrawRaidBuffHud); body / sub may be null
        void StampUrNotice(string body, string sub)
        {
            if (!UrReady || urNotice == null || !UhRepaint)
            {
                return;
            }

            if (urNoticeStamp != Time.frameCount)
            {
                urNoticeStamp = Time.frameCount;
                urNoticeBodyText = urNoticeSubText = null;
            }

            if (body != null)
            {
                urNoticeBodyText = urNoticeBodyText == null ? body : urNoticeBodyText + "\n" + body;
            }

            if (sub != null)
            {
                urNoticeSubText = sub;
            }
        }

        bool UpdateUrNotice()
        {
            if (urNotice == null)
            {
                return false;
            }

            bool on = UhFresh(urNoticeStamp);
            UhShow(urNotice, on);

            if (!on)
            {
                return false;
            }

            string b = urNoticeBodyText ?? "", u = urNoticeSubText ?? "";

            if (urNoticeBody.text != b)
            {
                urNoticeBody.text = b;
            }

            if (urNoticeSub.text != u)
            {
                urNoticeSub.text = u;
            }

            return true;
        }

        // frame (1280 x 800 letterbox) point -> top-left based position in the stretched Hud root (canvas units, 600 high)
        static Vector2 UrFrameToUi(Vector2 frame)
        {
            float letter = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * letter) * .5f,
                oy = (Screen.height - 800 * letter) * .5f,
                k = UiManager.ReferenceHeight / Mathf.Max(
                1f,
                Screen.height);
            return new Vector2((ox + frame.x * letter) * k, (oy + frame.y * letter) * k);
        }

        static void UrPlace(RectTransform rt, Vector2 topLeft)
        {
            var p = new Vector2(Mathf.Round(topLeft.x), -Mathf.Round(topLeft.y));

            if (rt.anchoredPosition != p)
            {
                rt.anchoredPosition = p;
            }
        }

        // ================= 1. screen gauges =================
        const int UrGaugeSlots = 4;

        sealed class UrGauge
        {
            public RectTransform Root;
            public Image Face, Fill;
            public Text Name;
            public int FaceShown = -1;
            public float FillShown = -1;
            public Color32 Tint;
            public string NameShown;
            public int Stamp = -10;
            public int Id;
            public float T, Dy;
            public Color32 Col;
            public string Text;
            public bool World, WorldShown;
            public Vector2 At;
            public Color FaceTint = Color.white, NameCol = Color.white, FaceTintShown = Color.white, NameColShown = Color.white;
        }
        readonly UrGauge[] urGauge = new UrGauge[UrGaugeSlots];
        int urGaugeFrame = -1, urGaugeUsed;

        UrGauge BuildUrGauge(int i)
        {
            var g = new UrGauge();
            g.Root = urF.Node(urRoot, "screen gauge " + i, 0, 0, 118, 21);
            g.Root.anchorMin = g.Root.anchorMax = new Vector2(.5f, 0);
            g.Root.pivot = new Vector2(.5f, 0);
            const float barK = 95f / 88f; // the bar spans x 23..118 (back #1 is 88 x 10 native)
            g.Face = urF.Stretch(g.Root, "face", UrBpg + "1", 0, 0, 23, 21);
            float barH = 10 * barK, barY = 21 - barH;
            urF.Frame(g.Root, "back", UrBpg + "1", 23, barY, barK, barK);
            g.Fill = urF.Frame(g.Root, "fill", UrBpg + "2", 23, barY, barK, barK);
            g.Fill.type = Image.Type.Filled;
            g.Fill.fillMethod = Image.FillMethod.Horizontal;
            g.Fill.fillOrigin = 0;
            g.Name = urF.Text(g.Root, "name", 23, -4, 95, 13, 13, Color.white, true, 1);
            g.Name.alignment = TextAnchor.MiddleCenter;
            UhShow(g.Root, false);
            return g;
        }

        // Called by DrawSourceScreenGauge (Repaint): one gauge per call in this frame; dy = the caller's GUI.matrix shift (Bakal stacks -48 / -96).
        UrGauge NextUrGauge()
        {
            if (!UrReady || !UhRepaint)
            {
                return null;
            }

            if (urGaugeFrame != Time.frameCount)
            {
                urGaugeFrame = Time.frameCount;
                urGaugeUsed = 0;
            }

            if (urGaugeUsed >= UrGaugeSlots)
            {
                return null;
            }

            var g = urGauge[urGaugeUsed++];
            g.Stamp = Time.frameCount;
            g.World = false;
            g.FaceTint = Color.white;
            g.NameCol = Color.white;
            return g;
        }

        void StampUrGauge(int faceFrame, float t, Color32 col, string name)
        {
            StampUrGauge(faceFrame, t, col, name, Color.white, Color.white);
        }

        void StampUrGauge(int faceFrame, float t, Color32 col, string name, Color faceTint, Color nameCol)
        {
            var g = NextUrGauge();

            if (g == null)
            {
                return;
            }

            var base0 = LetterboxMatrix();
            g.Id = faceFrame;
            g.T = Mathf.Clamp01(t);
            g.Col = col;
            g.Text = name;
            g.FaceTint = faceTint;
            g.NameCol = nameCol;
            g.Dy = (GUI.matrix.m13 - base0.m13) * UiManager.ReferenceHeight / Mathf.Max(1f, Screen.height);
        }

        // [MY CASTING GAUGE] over a player: foot = the player's point in the CURRENT GUI.matrix (world / camera space); the gauge bottom sits
        //  170 world px above it (the IMGUI layout), the gauge itself is UI-sized (original UI part, native 118 wide).
        void StampUrWorldGauge(Vector2 foot, int faceFrame, float t, Color32 col, string name)
        {
            var g = NextUrGauge();

            if (g == null)
            {
                return;
            }

            var toFrame = LetterboxMatrix().inverse * GUI.matrix;
            var f = toFrame.MultiplyPoint3x4(new Vector3(foot.x, foot.y - 170, 0));
            g.World = true;
            g.At = UrFrameToUi(new Vector2(f.x, f.y));
            g.Id = faceFrame;
            g.T = Mathf.Clamp01(t);
            g.Col = col;
            g.Text = name;
        }

        // BossPatternGauge #1/#2 are in UiNRaid. #3 is only in Ergon/manifest_p3.
        Sprite ergonRecoveryIcon;
        Sprite ErgonRecoveryIcon()
        {
            if (!fx.TryGetValue("ergon3_ui_parts", out var e)) return null;
            var sheet = GetSheet(e.resource, e.width, e.height, e.frames);
            if (sheet == null || !sheet.Texture || !sheet.ByFrame.TryGetValue(3, out int i)) return null;
            if (ergonRecoveryIcon && ergonRecoveryIcon.texture == sheet.Texture) return ergonRecoveryIcon;
            if (ergonRecoveryIcon) Destroy(ergonRecoveryIcon);
            var r = sheet.Rows;
            ergonRecoveryIcon = UnityEngine.Sprite.Create(sheet.Texture,
                new Rect(r[i+1], sheet.Height - r[i+2] - r[i+4], r[i+3], r[i+4]),
                new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
            return ergonRecoveryIcon;
        }

        static string UrFacePiece(int id)
        {
            if (id >= 4000)
            {
                return "monster/harlem_assault/monsterface.img#" + (id - 4000);
            }

            if (id >= 3000)
            {
                return "monster/monsterface.img#" + (id - 1000);
            }

            if (id >= 2000)
            {
                return UrBpg + (id - 2000);
            }

            return null;
        }

        bool UpdateUrGauges()
        {
            bool any = false;

            for (int i = 0; i < UrGaugeSlots; i++)
            {
                var g = urGauge[i];
                bool on = g != null && UhFresh(g.Stamp);

                if (g != null)
                {
                    UhShow(g.Root, on);
                }

                if (!on)
                {
                    continue;
                }

                any = true;

                if (g.World != g.WorldShown)
                {
                    g.WorldShown = g.World;

                    if (g.World)
                    {
                        g.Root.anchorMin = g.Root.anchorMax = new Vector2(0, 1);
                        g.Root.pivot = new Vector2(.5f, 0);
                    }
                    else
                    {
                        g.Root.anchorMin = g.Root.anchorMax = new Vector2(.5f, 0);
                        g.Root.pivot = new Vector2(.5f, 0);
                    }
                }

                // screen gauge: bottom at frame y 620 of 800 = 135 canvas units above the bottom (when the frame fills the height)
                var pos = g.World ? new Vector2(Mathf.Round(g.At.x), -Mathf.Round(g.At.y)) : new Vector2(0, Mathf.Round(135 - g.Dy));

                if (g.Root.anchoredPosition != pos)
                {
                    g.Root.anchoredPosition = pos;
                }

                if (g.FaceTint != g.FaceTintShown)
                {
                    g.FaceTintShown = g.FaceTint;
                    g.Face.color = g.FaceTint;
                }

                if (g.NameCol != g.NameColShown)
                {
                    g.NameColShown = g.NameCol;
                    g.Name.color = g.NameCol;
                }

                if (g.Id != g.FaceShown || g.Id == 2003 && (!g.Face.sprite || !g.Face.sprite.texture))
                {
                    g.FaceShown = g.Id;
                    var piece = UrFacePiece(g.Id);
                    g.Face.sprite = g.Id == 2003 ? ErgonRecoveryIcon() : piece != null ? urAtlas.Sprite(piece) : null;
                    g.Face.enabled = g.Face.sprite != null;
                }

                float q = Mathf.Round(g.T * 86) / 86f;

                if (q != g.FillShown)
                {
                    g.FillShown = q;
                    g.Fill.fillAmount = q;
                }

                if (!g.Tint.Equals(g.Col))
                {
                    g.Tint = g.Col;
                    g.Fill.color = g.Col;
                }

                if (g.Text != g.NameShown)
                {
                    g.NameShown = g.Text;
                    g.Name.text = g.Text ?? "";
                }
            }

            return any;
        }

        // ================= 2. custom parrying QTE (customparryingui.xui) =================
        RectTransform urQteRoot;
        XuiView urQte;
        RectTransform urQtePlayGauge, urQteArea, urQteRight, urQteHandle, urQteKeyPlay, urQteInput;
        Image urQteEnable, urQteDisable, urQteInputFill;
        Text urQteRoundText;
        int urQteStamp = -10, urQtePhase;
        Vector2 urQteAt;
        float urQteWindow, urQteWidth, urQteCursor, urQteGauge;
        bool urQteSelf;
        int urQtePhaseShown = -1;
        float urQteAreaShown = -1, urQteCursorShown = -1, urQteGaugeShown = -1;
        int urQteSelfShown = -1;

        void BuildUrQte()
        {
            var layout = urAtlas.Layout("contents/2025/artificialgodraid/ui/monsterpatternui/customparryingui.xui");

            if (layout == null)
            {
                return;
            }

            urQteRoot = urF.Node(urRoot, "customparryingui.xui", 0, 0, 160, 80);
            urQte = XuiBuilder.Build(
                urF,
                layout,
                urQteRoot,
                -1,
                new System.Collections.Generic.HashSet<string> { "ReadyGauge", "keyui_downBack", "keyui_disableBack", "speech_txt" });
            urQtePlayGauge = urQte.Rect("PlayControl/PlayGauge");
            urQteArea = urQte.Rect("PlayControl/SuccessArea");
            urQteRight = urQte.Rect("PlayControl/SuccessArea/Right");
            urQteHandle = urQte.Rect("PlayControl/Handle");
            urQteEnable = urQte.Image("PlayControl/Handle/Enable");
            urQteDisable = urQte.Image("PlayControl/Handle/Disable");
            urQteKeyPlay = urQte.Rect("PlayControl/keyui_root");
            urQteRoundText = urQte.Text("PlayControl/remain_time_txt");
            urQteInput = urQte.Rect("InputControl");
            urQteInputFill = urQte.Gauge("InputControl/InputGauge/InputCurrentGauge");
            UhShow(urQteRoot, false);
        }

        // Called by the IMGUI QTE passes (Repaint) with the grabbed player's frame point.
        void StampUrQte(Vector2 frameAt, int phase, float window, float width, float cursor, float gauge, bool self)
        {
            if (!UrReady || urQteRoot == null || !UhRepaint)
            {
                return;
            }

            urQteStamp = Time.frameCount;
            urQteAt = frameAt;
            urQtePhase = phase;
            urQteWindow = window;
            urQteWidth = width;
            urQteCursor = cursor;
            urQteGauge = gauge;
            urQteSelf = self;
        }

        bool UpdateUrQte()
        {
            bool on = urQteRoot != null && UhFresh(urQteStamp);
            UhShow(urQteRoot, on);

            if (!on)
            {
                return false;
            }

            // the PlayGauge (153 wide at (-4,20) of baseControl) centred over the player, its top 150 frame px above the feet (v83 footage layout)
            var at = UrFrameToUi(urQteAt) - new Vector2(-4 + 76.5f, 150 * .75f + 20);
            UrPlace(urQteRoot, at);

            if (urQtePhase != urQtePhaseShown)
            {
                urQtePhaseShown = urQtePhase;
                bool timing = urQtePhase == 1;
                UhShow(urQtePlayGauge, timing);
                UhShow(urQteArea, timing);
                UhShow(urQteHandle, timing);
                UhShow(urQteRoundText, timing);
                UhShow(urQteInput, !timing);
                urQteSelfShown = -1;
            }

            int self = urQteSelf ? 1 : 0;

            if (self != urQteSelfShown)
            {
                urQteSelfShown = self;
                UhShow(urQteKeyPlay, urQteSelf && urQtePhase == 1);
                var key = urQte.Rect("InputControl/InputGauge/keyui_root");
                UhShow(key, urQteSelf);
            }

            if (urQtePhase == 1)
            {
                float a = Mathf.Round(urQteWindow * 153) + urQteWidth * 1000;

                if (a != urQteAreaShown && urQteArea != null)
                {
                    urQteAreaShown = a;
                    float x0 = Mathf.Round(153 * urQteWindow), w = Mathf.Max(1, Mathf.Round(153 * urQteWidth));
                    urQteArea.anchoredPosition = new Vector2(-4 + x0, -24);
                    urQteArea.sizeDelta = new Vector2(w, 5);
                    var img = urQteArea.Find("img") as RectTransform;

                    if (img != null)
                    {
                        img.sizeDelta = new Vector2(w, img.sizeDelta.y);
                    }

                    if (urQteRight != null)
                    {
                        urQteRight.anchoredPosition = new Vector2(w - 7, 6);
                    }
                }

                float c = Mathf.Round(Mathf.Clamp01(urQteCursor) * 153);

                if (c != urQteCursorShown && urQteHandle != null)
                {
                    urQteCursorShown = c;
                    urQteHandle.anchoredPosition = new Vector2(-9 + c, -22);
                    bool inside = urQteCursor >= urQteWindow && urQteCursor <= urQteWindow + urQteWidth;

                    if (urQteEnable != null)
                    {
                        urQteEnable.enabled = inside;
                    }

                    if (urQteDisable != null)
                    {
                        urQteDisable.enabled = !inside;
                    }
                }
            }
            else if (urQteInputFill != null)
            {
                float g = Mathf.Round(Mathf.Clamp01(urQteGauge) * 153) / 153f;

                if (g != urQteGaugeShown)
                {
                    urQteGaugeShown = g;
                    urQteInputFill.fillAmount = g;
                }
            }

            return true;
        }

        // ================= 3. Muse performance panel (MuseUI.img) =================
        // The key strip echoes local input immediately. Only simulation state advances a score.
        RectTransform urMuseRoot, urMuseIdle, urMusePlay;
        Image urMusePowerIdle, urMuseGrooveIdle, urMuseTime;
        Text urMuseTitle, urMuseHint, urMuseHistory, urMuseNotice;
        readonly Image[] urKeys = new Image[3], urRows = new Image[3];
        readonly Text[] urNames = new Text[3], urCosts = new Text[3];
        readonly float[] urPressedUntil = new float[3];
        const int MuseColumns = 6;
        readonly Image[] urCells = new Image[3 * MuseColumns], urIcons = new Image[3 * MuseColumns];
        readonly Text[] urLetters = new Text[3 * MuseColumns];
        readonly int[] urFrames = new int[3 * MuseColumns];
        static readonly string[] MuseNext = { "", "다음   A", "다음   S", "다음   D" };
        static readonly string[] MuseBonus = { "", "추가 음표   A", "추가 음표   S", "추가 음표   D" };
        static readonly string[] NoteLabels = { "", "A", "S", "D" };
        static readonly Color MuseGold = new Color32(255, 215, 111, 255), MuseMint = new Color32(104, 255, 202, 255),
            MuseMuted = new Color32(151, 162, 193, 255);
        int urMuseStamp = -10, urStart = -1, urLastCursor, urLastCorrect, urLastAdlib, urTimeFrame;
        long urEncounter = -1;
        MusePerformanceMode urMode;
        float urNoticeUntil, urFeedbackUntil;
        string urFeedback = "", urHistory = "";
        bool urCancelled;
        static readonly string[] MuseCosts = { "", "1칸", "2칸", "3칸", "4칸", "5칸" };
        string urHistoryLine = "";
        int urGaugeValue = -1, urSuccessCount = -1, urScoreLength = -1;
        string urLastHint = "", urLastFeedback = "";

        readonly Image[] urKeyRings = new Image[3], urStepRings = new Image[3 * MuseColumns];
        readonly Sprite[] urMuseSprites = new Sprite[42];

        // Layout coordinates are relative to the instrument, in source pixels.
        const float MuseScale = 1.6f;
        const int MuseTop = 24;
        static int MusePx(int n) => Mathf.RoundToInt(n * MuseScale);
        Image urScorePlate, urAwakePlate;
        float urPulseStart, urHoldUntil;
        readonly MuseBurst[] urBursts = new MuseBurst[8];
        int urBurstNext, urBonusCell = -1;
        sealed class MuseBurst
        {
            public RawImage Base, Glow;
            public float Started;
            public int First, Second, Frame;
            public Vector2 Center;
            public bool Live;
        }

        RawImage MuseLayer(bool additive)
        {
            var node = urF.Node(urMuseRoot, additive ? "Note light" : "Note impact", 0,0,1,1);
            var image = node.gameObject.AddComponent<RawImage>();
            image.material = additive ? urF.Ui.AdditiveMaterial : urF.Ui.GraphicMaterial;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        void MuseImpact(int cell, int first, int second, float now)
        {
            if (cell < 0 || cell >= urCells.Length) return;
            var b = urBursts[urBurstNext++ % urBursts.Length];
            var rect = urCells[cell].rectTransform;
            b.Center = urMusePlay.anchoredPosition + rect.anchoredPosition + new Vector2(rect.rect.width,-rect.rect.height)*.5f;
            b.First = first;
            b.Second = second;
            b.Frame = -1;
            b.Started = now;
            b.Live = true;
        }

        void MuseLayerFrame(RawImage image, int frame, Vector2 center)
        {
            image.enabled = false;
            if (frame < 0 || !fx.TryGetValue("muse_src_note_28ab45f9", out var e)) return;
            var s = GetSheet(e.resource,e.width,e.height,e.frames);
            if (!s.Texture || !s.ByFrame.TryGetValue(frame,out int i)) return;
            var r = s.Rows;
            float w = r[i+3], h = r[i+4];
            image.texture = s.Texture;
            image.uvRect = new Rect(r[i+1]/(float)s.Width,1-(r[i+2]+h)/s.Height,w/s.Width,h/s.Height);
            image.rectTransform.sizeDelta = new Vector2(w,h)*MuseScale;
            image.rectTransform.anchoredPosition = center + new Vector2(-w,h)*(.5f*MuseScale);
            image.enabled = true;
        }

        void AnimateMuseBursts(float now, bool reset)
        {
            foreach (var b in urBursts)
            {
                if (!b.Live) continue;
                float age = now - b.Started;
                if (reset || age >= .36f)
                {
                    b.Live = b.Base.enabled = b.Glow.enabled = false;
                    b.Base.texture = b.Glow.texture = null;
                    continue;
                }
                bool fine = b.First >= 40;
                int f = Mathf.Min(fine ? 9 : 4, (int)(age/(fine ? .035f : .06f)));
                if (f != b.Frame)
                {
                    b.Frame = f;
                    MuseLayerFrame(b.Base,b.First+f,b.Center);
                    MuseLayerFrame(b.Glow,b.Second < 0 ? -1 : b.Second+f,b.Center);
                }
                float a = Mathf.Clamp01((.36f-age)/(fine ? .01f : .06f));
                b.Base.color = b.First == 35 ? new Color(1,.565f,0,a) : new Color(1,1,1,a);
                b.Glow.color = b.First == 35 ? new Color(1,.945f,.47f,a) : new Color(1,1,1,a);
            }
        }

        void BuildUrMuse()
        {
            for (int index = 0; index < urMuseSprites.Length; index++)
                urMuseSprites[index] = urAtlas.Sprite(UrMuse + index);
            urMuseRoot = urF.Node(urRoot, "Muse performance", 0, 0, 350, 221);
            urMuseRoot.anchorMin = urMuseRoot.anchorMax = urMuseRoot.pivot = Vector2.zero;
            urMuseRoot.anchoredPosition = new Vector2(10, 83);
            urMuseIdle = urF.Node(urMuseRoot, "Sensation", 0, 177, 230, 44);
            urF.Stretch(urMuseIdle, "gauge plate", UrMuse + "1", 13, -1, 220, 46);
            urF.Stretch(urMuseIdle, "speaker", UrMuse + "0", 0, 4, 34, 36);
            urF.Frame(urMuseIdle, "power back", UrMuse + "5", 38, 0);
            urMusePowerIdle = UrMuseGauge(urMuseIdle, "power", UrMuse + "6", 38, 0);
            urF.Frame(urMuseIdle, "groove back", UrMuse + "3", 38, 22);
            urMuseGrooveIdle = UrMuseGauge(urMuseIdle, "groove", UrMuse + "4", 38, 22);
            urMuseNotice = urF.Text(urMuseRoot, "result", 3, 148, 316, 24, 16, MuseMint, true, 0, true);
            urMusePlay = urF.Node(urMuseRoot, "Score", 0, 0, 350, 172);
            urScorePlate = urF.Stretch(urMusePlay, "score plate", UrMuse + "2", MusePx(24), MuseTop, MusePx(204), MusePx(86));
            urAwakePlate = urF.Stretch(urMusePlay, "awakening plate", UrMuse + "32", MusePx(21), MuseTop+MusePx(12), MusePx(187), MusePx(62));
            urF.Stretch(urMusePlay, "speaker stack", UrMuse + "33", 0, MuseTop, MusePx(36), MusePx(78));
            urF.Stretch(urMusePlay, "music on", UrMuse + "40", 6, MuseTop+35, 43, 54);
            urMuseTitle = urF.Text(urMusePlay, "mode", 53, 2, 138, 20, 14, Color.white, true, 0, true);
            urMuseHint = urF.Text(urMusePlay, "next", 165, 2, 178, 20, 14, MuseGold, true, 2, true);
            for (int r = 0; r < 3; r++)
            {
                int y = MuseTop + MusePx(6 + 22 * r);
                urRows[r] = urF.Stretch(urMusePlay, "score", UrMuse + "1", MusePx(32), y, 300, 34);
                urNames[r] = urF.Text(urRows[r].transform, "name", 135, 7, 116, 19, 13, Color.white, true, 0);
                urCosts[r] = urF.Text(urRows[r].transform, "cost", 258, 8, 30, 18, 12, MuseMuted, true, 2);
            }
            for (int i = 0; i < urCells.Length; i++)
            {
                urCells[i] = urF.Stretch(urMusePlay, "step", UrMuse + "10", 0, 0, 25, 34);
                urStepRings[i] = urF.Stretch(urCells[i].transform, "cursor", UrMuse + "28", -5, -2, 35, 38);
                urIcons[i] = urF.Stretch(urCells[i].transform, "note", UrMuse + "11", 5, 0, 15, 18);
                urLetters[i] = urF.Text(urCells[i].transform, "key", 0, 16, 25, 18, 14, Color.white, true, 1, true);
            }
            urF.Stretch(urMusePlay, "timer base", UrMuse + "29", 52, 139, 288, 3);
            urMuseTime = urF.Gauge(urMusePlay, "time", UrMuse + "30", 52, 139, 288, 3);
            for (int k = 0; k < 3; k++)
            {
                urKeys[k] = urF.Stretch(urMusePlay, "pressed " + NoteLabels[k+1], UrMuse + "10", 52 + k*36, 144, 31, 26);
                urKeyRings[k] = urF.Stretch(urKeys[k].transform, "press", UrMuse + "25", -5, -7, 41, 40);
                urKeyRings[k].rectTransform.pivot = new Vector2(.5f,.5f);
                urKeyRings[k].rectTransform.anchoredPosition = new Vector2(15.5f,-13);
                urF.Text(urKeys[k].transform, "key", 0, 3, 31, 22, 16, Color.white, true, 1, true).text = NoteLabels[k+1];
            }
            urMuseHistory = urF.Text(urMusePlay, "inputs", 157, 146, 185, 22, 14, Color.white, true, 2, true);
            for (int i=0; i<urBursts.Length; i++)
                urBursts[i] = new MuseBurst { Base = MuseLayer(false), Glow = MuseLayer(true) };
            UhShow(urMuseRoot, false);
        }

        void MuseEcho(int note)
        {
            urPressedUntil[note-1] = Time.unscaledTime + .36f;
            if (urHistory.Length >= 13) urHistory = urHistory.Substring(2);
            urHistory += (urHistory.Length == 0 ? "" : " ") + NoteLabels[note];
            urHistoryLine = "입력   " + urHistory;
        }

        void MuseResetEcho()
        {
            System.Array.Clear(urPressedUntil, 0, 3);
            urHistory = urHistoryLine = "";
            urCancelled = false;
        }

        void MuseCell(int i, int note, int x, int y, int[] frames, bool current, bool done, bool dim)
        {
            UhShow(urCells[i], true);
            var pos = new Vector2(x, -y);
            if (urCells[i].rectTransform.anchoredPosition != pos) urCells[i].rectTransform.anchoredPosition = pos;
            int frame = frames != null && note >= 1 && note <= frames.Length ? frames[note-1] : -1;
            if (urFrames[i] != frame)
            {
                urFrames[i] = frame;
                urIcons[i].sprite = frame > 0 ? urMuseSprites[frame] : null;
                urIcons[i].enabled = urIcons[i].sprite != null;
            }
            urLetters[i].text = note >= 1 && note <= 3 ? NoteLabels[note] : "?";
            int glow = frame >= 17 ? 28 : frame >= 14 ? 26 : 25;
            urCells[i].sprite = urMuseSprites[current ? (glow == 28 ? 9 : glow-2) : 10];
            urCells[i].color = current ? Color.white : new Color(1,1,1,dim ? .25f : .65f);
            urStepRings[i].sprite = urMuseSprites[glow];
            if (current)
            {
                float phase = Mathf.Repeat(Time.unscaledTime - urPulseStart, .8f);
                urStepRings[i].color = new Color(1,1,1,.8f*Mathf.Clamp01(1-Mathf.Abs(phase-.39f)/.39f));
            }
            UhShow(urStepRings[i],current);
            urLetters[i].color = dim ? MuseMuted : done ? MuseMint : Color.white;
            urIcons[i].color = dim || done ? new Color(1,1,1,.45f) : Color.white;
        }

        Image UrMuseGauge(Transform parent, string name, string piece, float x, float y)
        {
            var img = urF.Frame(parent, name, piece, x, y);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            return img;
        }

        void StampUrMuse()
        {
            if (UrReady && UhRepaint)
            {
                urMuseStamp = Time.frameCount;
            }
        }

        bool UpdateUrMuse()
        {
            var p = MuseLocalPlayer;
            bool on = urMuseRoot != null && UhFresh(urMuseStamp) && p != null && p.Job == CharacterJob.Muse && p.Hp > 0;
            UhShow(urMuseRoot, on);
            if (!on) return false;
            RenderMusePanel(p.Muse, sim.TickIndex, MuseEncounterKey);
            return true;
        }

        void RenderMusePanel(MusePerformanceState state, int tick, long encounter)
        {
            float now = Time.unscaledTime;
            if (urEncounter != encounter) AnimateMuseBursts(now,true);
            if (urEncounter != encounter)
            {
                urBonusCell = -1;
                urHoldUntil = 0;
                urEncounter = encounter;
                urMode = MusePerformanceMode.None;
                urNoticeUntil = 0;
            }
            urMusePowerIdle.fillAmount = Mathf.Clamp01(state.Power / 10f);
            urMuseGrooveIdle.fillAmount = Mathf.Clamp01(state.Groove / 10f);
            bool active = state.Mode != MusePerformanceMode.None;
            if (!active && urBonusCell >= 0 && state.CompletedScoreTick >= urStart && state.Cursor > urLastCursor)
            {
                bool bonusAdlib = state.AdlibReadyTick > urLastAdlib;
                if (state.CompletedScoreEnhanced)
                    MuseImpact(urBonusCell,bonusAdlib ? 20 : 15,bonusAdlib ? 25 : 15,now);
                urHoldUntil = now + .36f;
                urMuseHint.text = bonusAdlib ? "애드리브" : state.CompletedScoreEnhanced ? "강화 성공" : "추가 음표 실패";
                urLastHint = null;
                urMuseHistory.text = urHistoryLine;
                UhShow(urStepRings[urBonusCell],false);
                for (int k=0;k<3;k++) UhShow(urKeyRings[k],now < urPressedUntil[k]);
            }
            urBonusCell = -1;
            if (!active) AnimateMuseBursts(now,false);
            bool holding = !active && now < urHoldUntil;
            UhShow(urMusePlay, active || holding);
            UhShow(urMuseNotice, !active && !holding);
            if (!active)
            {
                if (urMode != MusePerformanceMode.None)
                {
                    bool songEnd = urMode == MusePerformanceMode.Power || urMode == MusePerformanceMode.Groove;
                    bool complete = state.CompletedScore > 0 && state.CompletedScoreTick >= urStart;
                    string name = "";
                    if (complete) foreach (var score in MuseMusicRules.Scores)
                        if (score.Id == state.CompletedScore) name = score.Name;
                    bool low = false;
                    if (songEnd && !complete && urHistory.Length != 0 && state.PrefixCount == 0)
                        foreach (var score in MuseMusicRules.Scores)
                            if (score.Mode == urMode && NoteLabels[score.Notes[0]][0] == urHistory[0])
                                low = (urMode == MusePerformanceMode.Power ? state.Power : state.Groove) < score.Cost;
                    urMuseNotice.text = !songEnd ? "연주 성공 " + state.Correct + " / " + state.Notes.Length :
                        complete ? name + (state.CompletedScoreEnhanced ? "  강화 성공" : "  발동") :
                        urCancelled ? "연주 취소" : low ? "신수력 부족" : "연주 종료";
                    if (urHistory.Length > 0) urMuseNotice.text += "   [ " + urHistory + " ]";
                    urMuseNotice.color = complete || !songEnd ? MuseMint : MuseMuted;
                    urNoticeUntil = Mathf.Max(now,urHoldUntil) + 1.1f;
                }
                urMode = MusePerformanceMode.None;
                if (now >= urNoticeUntil)
                {
                    urMuseNotice.color = MuseGold;
                    urMuseNotice.text = state.EncoreAvailable && tick < state.EncoreUntilTick ? "V   앵콜 가능" : "";
                }
                return;
            }
            bool groove = state.Mode == MusePerformanceMode.Groove;
            // Sensation: Power consumes red, Groove consumes blue.
            bool power = state.Mode == MusePerformanceMode.Power;
            bool song = groove || power;
            bool random = song && state.PendingScore >= 0;
            bool ready = tick >= state.StartTick;
            bool fresh = urStart != state.StartTick || urMode != state.Mode;
            if (fresh)
            {
                LoadMuseOriginalArt();
                urHoldUntil = 0;
                urPulseStart = now;
                UhShow(urScorePlate,song);
                UhShow(urAwakePlate,!song);
                urMode = state.Mode;
                urStart = state.StartTick;
                urLastCursor = urLastCorrect = 0;
                urLastAdlib = state.AdlibReadyTick;
                urFeedbackUntil = 0;
                if (museKeysStart != urStart || museKeysMode != urMode || museKeyEncounter != encounter) MuseResetEcho();
            }
            int previous = urLastCursor;
            bool adlib = state.AdlibReadyTick > urLastAdlib;
            if (state.Cursor != previous || (ready && tick == state.StartTick)) urPulseStart = now;
            if (state.Cursor > urLastCursor)
            {
                urFeedback = state.AdlibReadyTick > urLastAdlib ? "애드리브" :
                    state.Correct - urLastCorrect < state.Cursor - urLastCursor ? "실패" : "성공";
                urFeedbackUntil = now + .36f;
            }
            urLastCursor = state.Cursor;
            urLastCorrect = state.Correct;
            urLastAdlib = state.AdlibReadyTick;
            LoadMuseMusicUi();
            Color tint = !song ? MuseGold : (Color)(power ? new Color32(255,127,177,255) : new Color32(103,211,255,255));
            urMuseTitle.color = tint;
            int gauge = groove ? state.Groove : state.Power;
            if (fresh || urGaugeValue != gauge)
            {
                urGaugeValue = gauge;
                urMuseTitle.text = song ? (groove ? "GROOVE" : "POWER") + "   " + gauge + " / 10" :
                state.Mode == MusePerformanceMode.Finale ? "FINALE" : "ON THE STAGE";
            }
            var frames = !song ? museMusicUi?.goldNotes : power ? museMusicUi?.redNotes : museMusicUi?.blueNotes;
            int used = 0, row = 0;
            string hint = "첫 음표로 악보 선택";
            if (song)
            {
                foreach (var score in MuseMusicRules.Scores)
                {
                    if (score.Mode != state.Mode || row >= 3) continue;
                    bool selected = state.PrefixCount > 0 && state.Notes.Length > 0 && state.Notes[0] == score.Notes[0];
                    bool poor = gauge < score.Cost;
                    bool dim = poor || state.PrefixCount > 0 && !selected;
                    urRows[row].rectTransform.anchoredPosition = new Vector2(MusePx(32),-MuseTop-MusePx(6+row*22));
                    UhShow(urRows[row], true);
                    urRows[row].color = selected ? Color.white : new Color(1,1,1,dim ? .15f : .48f);
                    urNames[row].text = score.Name;
                    urNames[row].color = dim ? MuseMuted : selected ? tint : Color.white;
                    urCosts[row].text = poor ? "부족" : MuseCosts[score.Cost];
                    urCosts[row].color = poor ? new Color(1,.45f,.46f) : MuseMuted;
                    int cursor = selected ? state.PrefixCount : 0;
                    for (int j=0; j<score.Notes.Length && j<5; j++)
                    {
                        int note = score.Notes[j];
                        bool current = !dim && cursor == j;
                        MuseCell(used++,note,MusePx(32+j*16),MuseTop+MusePx(6+row*22),frames,current,j<cursor,dim);
                        if (selected && j>=previous && j<cursor)
                            MuseImpact(used-1,adlib ? 20 : 0,adlib ? 25 : power ? 10 : 5,now);
                        if (selected && current) hint = MuseNext[note];
                    }
                    if (selected && random && state.RandomNote >= 1 && state.RandomNote <= 3)
                    {
                        hint = MuseBonus[state.RandomNote];
                        urBonusCell = used;
                        MuseCell(used++,state.RandomNote,MusePx(32+score.Notes.Length*16),MuseTop+MusePx(6+row*22),museMusicUi?.goldNotes,true,false,false);
                    }
                    row++;
                }
            }
            else
            {
                int count = Mathf.Min(MuseColumns,state.Notes.Length);
                for (int j=0; j<count; j++)
                {
                    int note = state.Notes[j];
                    MuseCell(used++,note,MusePx(25+j*25)+7,MuseTop+MusePx(13),frames,ready && j==state.Cursor,j<state.Cursor,!ready);
                    if (j>=previous && j<state.Cursor)
                    {
                        bool miss = urFeedback == "실패";
                        MuseImpact(used-1,adlib ? 50 : miss ? 40 : 35,adlib ? 60 : miss ? -1 : 35,now);
                    }
                }
                hint = !ready ? "입력 준비" : state.Cursor >= count ? "입력 완료" : MuseNext[state.Notes[state.Cursor]];
                if (fresh || urSuccessCount != state.Correct || urScoreLength != count)
                {
                    urScoreLength = count;
                    urSuccessCount = state.Correct;
                    urNames[0].text = "성공  " + state.Correct + " / " + count;
                }
                urNames[0].color = MuseMint;
                urCosts[0].text = "";
                urRows[0].rectTransform.anchoredPosition = new Vector2(MusePx(32),-MuseTop-MusePx(42));
                urRows[0].color = Color.clear;
                UhShow(urRows[0],true);
                row = 1;
            }
            for (; row<3; row++) UhShow(urRows[row],false);
            for (; used<urCells.Length; used++) UhShow(urCells[used],false);
            AnimateMuseBursts(now,false);
            string feedback = now < urFeedbackUntil ? urFeedback : "";
            if (urLastFeedback != feedback || urLastHint != hint)
            {
                urLastHint = hint;
                urLastFeedback = feedback;
                urMuseHint.text = feedback.Length == 0 ? hint : feedback + "   " + hint;
            }
            urMuseHistory.text = urHistory.Length != 0 ? urHistoryLine : song ? "Space   연주 취소" : "A   S   D";
            for (int i=0; i<3; i++)
            {
                bool pressed = now < urPressedUntil[i] || ready && Input.GetKey(i==0 ? KeyCode.A : i==1 ? KeyCode.S : KeyCode.D);
                urKeys[i].sprite = urMuseSprites[pressed ? (song ? power ? 24 : 23 : 9) : 10];
                urKeyRings[i].sprite = urMuseSprites[song ? power ? 26 : 25 : 28];
                float remaining = Mathf.Clamp01((urPressedUntil[i]-now)/.36f);
                urKeyRings[i].color = new Color(1,1,1,Mathf.Max(.2f,remaining));
                urKeyRings[i].rectTransform.localScale = Vector3.one*(1+.18f*remaining);
                UhShow(urKeyRings[i],pressed);
            }
            int timeFrame = power ? 31 : 30;
            if (timeFrame != urTimeFrame)
            {
                urTimeFrame = timeFrame;
                urMuseTime.sprite = urMuseSprites[timeFrame];
            }
            urMuseTime.fillAmount = Mathf.Clamp01((state.UntilTick - tick)/(float)Mathf.Max(1,state.UntilTick - state.StartTick));
        }

        // per frame from UpdateUiHud
        bool UpdateUrHud()
        {
            if (!UrReady)
            {
                return false;
            }

            bool a = UpdateUrGauges(), b = UpdateUrQte(), c = UpdateUrMuse(), d = UpdateUrNotice(), e = UpdateUaPanel(), f = UpdateUrCount();
            bool any = a || b || c || d || e || f;
            UhShow(urRoot, any);
            return any;
        }
    }
}
