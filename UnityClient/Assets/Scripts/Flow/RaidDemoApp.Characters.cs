using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using UnityEngine;
using UnityEngine.Video;
using ProjectDawn.App;
namespace DnfRaidDemo
{
    // 2026-11-19 (C-1, Research/PC-REPLACEMENTS-SPEC-20261119.md): the DNFM character screen is replaced with the PC originals.
    //  2026-12-08 IMGUI 제거 A단계: 이 파일은 화면 상태와 원본 데이터만 가진다. 그리는 코드는 RaidDemoApp.UiCharacters.cs (uGUI + ActorPass).
    //  - select: ui/selectcharacterver2/selectcharacterunder.xui over background_large.img #0 (1067 x 600). Slots stand the real PC avatar
    //    (Berserker PC body / Muse PC body idle) on the slot magic circle; no portraits. The slot positions are not in any xui (engine
    //    placed) -- see Research/PC-SELECT-SCREEN-20261119.md, 미확인.
    //  - create: ui/charactercreatever2/mainwindow.xui -> createcharacter_1depth.xui (job) -> createcharacter_2depth.xui (class), name popup
    //    characternamecheckpopup.xui. 1depth illustration = the original Bink video (etc/charactercreate/charactercreatevideofile.etc)
    //    converted by Tools/ImportPcCharacterUi.py to VP8+alpha .webm.
    //  The xui space (1067 x 600) is drawn uniformly scaled into the 1280 x 800 layout (width fit, centred, black above / below).
    //  Pieces: Resources/PcCharacterUi/{group}/NNN.png drawn at xui Pos + the IMG canvas offset kept in frames.json.
    public sealed partial class RaidDemoApp
    {
        CharacterJob creationJob, slotsJob = (CharacterJob)(-1);

        CharacterJob LocalJob => flowMe != null ? (CharacterJob)flowMe.Job :
         inGame && sim != null && net != null && net.LocalPlayerId >= 0 && net.LocalPlayerId < sim.Players.Count
             ? sim.Players[net.LocalPlayerId].Job
             : creationJob;
        string JobSlotPref => SlotPref + "/" + (int)LocalJob;

        void SetLocalJob(CharacterJob job)
        {
            if (slotsJob == job)
            {
                return;
            }

            if (!flowMode)
            {
                string key = IsImportedJob(job) ? LookPref + "/" + JobKey(job) : LookPref;
                localLook = StoredJobLook(job, key);
            }

            slotsJob = job;

            if (!LoadSlots())
            {
                DefaultSlots();
            }

            selectedSkill = (int)FirstJobSkill(job);
            draggingSkill = -1;
            skillWindow = inventoryWindow = false;
            weaponCollectionOpen = false;
            weaponCollectionFamily = "";
            weaponCollectionSearch = "";
            weaponCollectionPage = 0;
            weaponCollectionSelected = 0;
            FlowRecord("CharacterJob " + JobName(job));
        }

        // ---- original pieces -------------------------------------------------------------------------------------------------------------
        const int pcgBackground = 0,
            pcgMain = 1,
            pcgDumi = 2,
            pcgJobBtn = 3,
            pcgMark = 4,
            pcgClassBtn = 5,
            pcgIllust = 6,
            pcgWeapon = 7,
            pcgCommon = 8,
            pcgNine = 9,
            pcgSelect = 10,
            pcgSelectBg = 11,
            pcgAddImg = 12;
        static readonly string[] pcUiGroups =
        {
            "cc_background",
            "cc_main",
            "cc_dumi",
            "cc_jobbtn",
            "cc_mark",
            "cc_classbtn",
            "cc_classillust",
            "cc_weaponicon",
            "cc_common",
            "ninepatch",
            "sc_main",
            "sc_background",
            "addimg"
        };

        [Serializable]
        class PcUiFrame
        {
            public string key;
            public int x, y, w, h;
        }

        [Serializable]
        class PcUiFrameDoc
        {
            public PcUiFrame[] frames;
        }

        sealed class PcUiPiece
        {
            public string path;
            public int x, y, w, h;
            public Texture2D tex;
            public bool tried;
        }
        readonly Dictionary<int, PcUiPiece> pcUiPieces = new Dictionary<int, PcUiPiece>();
        bool pcUiLoaded;
        const float PcUiW = 1067f, PcUiH = 600f;
        // NinePatch_Resource.img frames are stored small (e.g. 56 x 24 for a 76 x 24 button); the engine's slice border is not in the data
        //  (미확인) -- 6 px keeps each frame's drawn border lines intact
        static readonly Vector4 pcUiNineBorder = new Vector4(6, 6, 6, 6);

        void PcUiLoad()
        {
            if (pcUiLoaded)
            {
                return;
            }

            pcUiLoaded = true;
            var t = Resources.Load<TextAsset>("PcCharacterUi/frames");

            if (t == null)
            {
                FlowRecord("PcCharacterUiMissing");
                return;
            }

            var doc = JsonUtility.FromJson<PcUiFrameDoc>(t.text);

            foreach (var f in doc.frames ?? new PcUiFrame[0])
            {
                int slash = f.key.IndexOf('/');

                if (slash < 0)
                {
                    continue;
                }

                int g = Array.IndexOf(pcUiGroups, f.key.Substring(0, slash));
                int i;

                if (g < 0 || !int.TryParse(f.key.Substring(slash + 1), out i))
                {
                    continue;
                }

                pcUiPieces[g * 1000 + i] = new PcUiPiece
                {
                    path = "PcCharacterUi/" + pcUiGroups[g] + "/" + i.ToString("000"),
                    x = f.x,
                    y = f.y,
                    w = f.w,
                    h = f.h
                };
            }
        }

        PcUiPiece PcUiPieceOf(int g, int i)
        {
            PcUiPiece p;

            if (!pcUiPieces.TryGetValue(g * 1000 + i, out p))
            {
                return null;
            }

            if (!p.tried)
            {
                p.tried = true;
                p.tex = DnfRaidDemo.RaidDemoApp.LoadContentTexture(p.path);
            }

            return p.tex != null ? p : null;
        }

        static readonly Color pcUiText = new Color(
            .82f,
            .8f,
            .74f),
            pcUiGold = new Color(1f, .86f, .55f),
            pcUiDim = new Color(.5f, .49f, .46f);

        // createcharacter_1depth.xui character_job_00 .. _17 Pos (root space)
        static readonly int[] pcJobSlotX = { 101, 311, 101, 311, 101, 171, 241, 241, 241, 102, 171, 171, 311, 101, 171, 171, 241, 313 };
        static readonly int[] pcJobSlotY = { 34, 34, 104, 104, 174, 104, 174, 34, 104, 314, 314, 34, 174, 244, 174, 244, 244, 244 };
        // job 0 = 귀검사(남) (character_job_name_0_00), job 16 = 아처 (category_job_076); classes in charactercreatemode column order,
        //  growtype names (String/Character.kor.str); class button faces classbtn.img (판독)
        static readonly string[] pcSlayerClasses = { "웨펀마스터", "소울브링어", "버서커", "아수라", "검귀" };
        static readonly int[] pcSlayerFaces = { 3, 4, 5, 6, 7 };
        static readonly string[] pcArcherClasses = { "뮤즈", "트래블러", "헌터", "비질란테" };
        static readonly int[] pcArcherFaces = { 73, 74, 75, 76 };
        // selectgrow_1..3: 1st awakening / 2nd awakening / 眞 (growtype_name 91 92 303, 414 415 416); classillust.img per stage (판독);
        //  explain = [concept] <4::character_awaken_0_3_N> / <4::character_awaken_16_1_N>
        static readonly string[] pcBerserkerStages = { "헬벤터", "블러드 이블", "眞 버서커" }, pcMuseStages = { "헤드라이너", "트렌드세터", "眞 뮤즈" };
        static readonly int[] pcBerserkerIllust = { 2, 7, 12 }, pcMuseIllust = { 216, 221, 226 };
        static readonly string[] pcBerserkerConcept = { "카잔증후군을 받아들인 귀검사", "혈기를 형상화 할 수 있는 경지에 이른 자", "혈기의 극에 달해 모든 것을 파멸시키는 자" };
        static readonly string[] pcMuseConcept = { "선현궁 연주로 아군의 사기를 북돋우는 궁수", "새로운 음악과 퍼포먼스로 무장한 선계의 셀럽", "조화로운 선율로 모두를 하나로 만드는 아티스트" };
        const string pcSlayerClassList = "웨펀마스터, 소울브링어, 버서커, 아수라, 검귀", pcArcherClassList = "뮤즈, 트래블러, 헌터, 비질란테";

        // ---- screen state ---------------------------------------------------------------------------------------------------------------
        int pcScreen;            // 0 select, 1 create job (1depth), 2 create class (2depth)
        bool pcNamePopup;
        int pcCreateJob;         // 0 귀검사(남) or 16 아처
        int pcStage = 1;           // 2depth selectgrow 1..3
        int pcSelectedSlot;
        VideoPlayer pcIllustVideo;
        RenderTexture pcIllustTexture;
        int pcIllustJob = -1;
        // select ver2 slots (under-window space). 미확인: no xui holds them. y from Ani_MagicCircleOn (Pos 572,228, IMAGE POS -65,-106 = slot
        //  centre) -> slot top 122; the four slots are centred under the page widget (BTN_Page 344,440 + BG -29 / 168 -> centre x 399).
        static readonly int[] pcSelectSlotX = { 124, 264, 404, 544 };
        const int pcSelectSlotY = 122;
        // selectcharacterunder.xui is laid out for an 800-wide window: its bottom bar (Pos -94, 1067 wide) starts at the screen's left edge,
        //  so the window origin is x 94 of the 1067 background (판독)
        const float pcUnderX = 94f;

        void UpdateCharacterSelection()
        {
            if (originalWindowsPreview && originalPreviewPage == 3)
            {
                SyncUiCharacters(true); // 원본 창 미리보기 3쪽 = 캐릭터 선택 화면
                return;
            }

            UpdateMuseValidation();
            // IMGUI 제거 A단계 (2026-12-08): 화면은 uGUI + GameObject (RaidDemoApp.UiCharacters.cs). 예전 OnGUI 그리기와 같은 조건:
            //  캐릭터 선택 상태, 또는 생성 상태(대기 중 아님).
            SyncUiCharacters(flowMode && AtCharacters);
            bool visible = flowMode && AtCharacters && !flowBusy;

            if (!visible)
            {
                if (pcIllustVideo != null)
                {
                    PcIllustRelease();
                }

                if (!AtCharacters)
                {
                    pcScreen = 0;
                    pcNamePopup = false;
                }

                return;
            }

            if (pcScreen == 1 && !IsImportedJob(creationJob))
            {
                PcIllustPlay(pcCreateJob);
            }
            else if (pcIllustVideo != null && pcIllustVideo.isPlaying)
            {
                pcIllustVideo.Stop();
                pcIllustJob = -1;
            }
        }

        void PcIllustPlay(int job)
        {
            if (pcIllustJob == job)
            {
                return;
            }

            pcIllustJob = job;

            if (pcIllustVideo == null)
            {
                var go = new GameObject("PC creation illustration");
                go.transform.SetParent(transform, false);
                pcIllustVideo = go.AddComponent<VideoPlayer>();
                pcIllustVideo.playOnAwake = false;
                pcIllustVideo.isLooping = true;
                pcIllustVideo.skipOnDrop = true;
                pcIllustVideo.audioOutputMode = VideoAudioOutputMode.None;
                pcIllustVideo.renderMode = VideoRenderMode.RenderTexture;
                pcIllustTexture = new RenderTexture(1067, 600, 0, RenderTextureFormat.ARGB32);
                pcIllustTexture.Create();
                pcIllustVideo.targetTexture = pcIllustTexture;
                pcIllustVideo.errorReceived += (source, error) => FlowRecord("PcIllustVideoError " + error);
            }

            pcIllustVideo.Stop();
            // charactercreatevideofile.etc: 0 = 01_CC_Mghost.bk2, 16 = 15_CC_archer.bk2
            string name = job == 16 ? "15_CC_archer" : "01_CC_Mghost";
            var clip = Resources.Load<VideoClip>("PcCharacterUi/video/" + name);
            pcIllustVideo.clip = clip;

            if (clip == null)
            {
                FlowRecord("PcIllustVideoMissing " + name);
                return;
            }

            pcIllustVideo.source = VideoSource.VideoClip;
            pcIllustVideo.Play();
        }

        void PcIllustRelease()
        {
            pcIllustVideo.Stop();
            Destroy(pcIllustVideo.gameObject);
            pcIllustVideo = null;
            pcIllustJob = -1;

            if (pcIllustTexture != null)
            {
                pcIllustTexture.Release();
                Destroy(pcIllustTexture);
                pcIllustTexture = null;
            }
        }

        void PcOpenCreate()
        {
            pcScreen = 1;
            pcStage = 1;
            pcCreateJob = CreationIndex(creationJob);
            flow.Fire(FlowEvent.OpenCreate);
        }

        bool museValidationCapturedCharacters;
        float nextMuseCapture = 8;

        void UpdateMuseValidation()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--muse-validation") < 0)
            {
                return;
            }

            if (AtCharacters && !flowBusy && !museValidationCapturedCharacters)
            {
                museValidationCapturedCharacters = true;
                StartCoroutine(CaptureMuseSelection());
            }

            if (AtRaid && sim != null && sim.Elapsed >= nextMuseCapture)
            {
                Capture("muse-combat-" + ((int)nextMuseCapture).ToString("000") + ".png");
                FlowRecord("MusePartyState tick=" + sim.TickIndex + " " + string.Join(
                    "|",
                    sim.Players.Select(p => p.Id + ":" + p.Job + ":action=" + p.ActiveSkill + ":hp=" + p.Hp + ":power=" + p.MusePowerUntilTick + ":speed=" + p.MuseSpeedUntilTick)));
                nextMuseCapture += 8;
            }
        }

        System.Collections.IEnumerator CaptureMuseSelection()
        {
            yield return new WaitForSecondsRealtime(.3f);
            yield return new WaitForEndOfFrame();
            Capture("character-selection.png");
        }
    }
}
