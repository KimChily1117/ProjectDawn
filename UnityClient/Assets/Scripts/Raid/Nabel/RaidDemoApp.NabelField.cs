using System;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v97 raid field rooms (server: RaidSimulation.NabelField). Source: Research/nabel-source-20261109/.
    //  room  raidfield/<cell map>.map tiles + [animation] objects -> Resources/NabelArena/field_<cell> (Tools/ComposeNabelFieldRooms.py)
    //  gate  etcpassiveobject/raidobjectgate at the room centre (562,294):
    //         closed  etc_close_gate.act   GateColor_03 at [SCALE] 0.3 1.0
    //         open    etc_<boss>.act       GateColor_18 + GateEf_08, the boss picture through the stencil mask
    //                                      (baked: Tools/BakeNabelGatePortraits.py), [CREATE SIMPLE WARNING] CIRCLE 180 GREEN [NO GAUGE]
    //  The gate's dialog is hard-coded in the client and its text is an unreadable string id: captions follow the reference
    //  video (youtu.be/FVRX9E_MyUQ 0:13); the frame and buttons are the original window chrome (RaidDemoApp.OriginalWindows).
    //  Boss kill: banner "<boss> 처치!" (caption), then etcpassiveobject/monsterdead basic.act on the return:
    //    [DRAW UI LAYER ANIMATION] MapChange_00.ani 2700 ms + LastWave_00.ani 780 ms at the screen centre (nf_mapchange / nf_lastwave),
    //    [FLASH SCREEN] 450 / 750 / 450 ms RGBA 0 0 0 225 on the CLOSEBACK layer (drawn over the room, under the actors).
    //    Not reproduced: [SCREEN EFFECT GLITCH] (2 s) and the sound NABEL_UI_MAP_TRANSITION_01.
    public sealed partial class RaidDemoApp
    {
        const int NabelFieldRoomCount = 49; // v102: one room per cell of the 7x7 board (phase 4.5: the pictures are DungeonMapAssets "nabel-field-<cell>")
        bool nabelGateAsk, nabelGateInside;
        // The field art has its own manifest: Resources/NabelFire loads about 1.5 GB of phase-2 atlases at once (Tools/SplitNabelFieldArt.py).
        bool nabelFieldArtLoaded;

        void LoadNabelField()
        {
            if (nabelFieldArtLoaded)
            {
                return;
            }

            nabelFieldArtLoaded = true;
            var doc = Resources.Load<TextAsset>("NabelField/manifest");

            if (doc == null)
            {
                return;
            }

            foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
            {
                fx[e.id] = e;
                SheetSoon(e);
            } // 2026-11-20 queued, not decoded in one frame
        }

        static string NabelGatePic(int stage) => stage <= 0 ? "anima" : stage == 1 ? "eldirh" : "nabel";

        bool NabelFieldRoomView => sim != null
            && sim.IsNabel
            && sim.NabelCorridor
            && !sim.BakalPrelude
            && !sim.NabelInCamp
            && !sim.NabelReturning
            && sim.NabelCell >= 0
            && sim.NabelCell < NabelFieldRoomCount;

        // Phase 4.5: the black base and the room picture are GameObjects (dungeon maps "nabel-field-<cell>" / "nabel-nightmare", canvas top = map y -300); this draws what goes above.
        void DrawNabelFieldFloorOver()
        {
            if (sim.NabelBossRoomCleared)
            { // monsterdead [FLASH SCREEN] on the back layer: in 450 ms, hold 750 ms, out 450 ms, alpha 225
                float t = (PresentationVisualTick - sim.NabelCorridorStartTick) / 60f,
                    a = t < 0
                    ? 0
                    : t < .45f ? t / .45f : t < 1.2f ? 1 : Mathf.Clamp01(1 - (t - 1.2f) / .45f);

                if (a > 0)
                {
                    Fill(new Rect(-400, -300, 2080, 1400), new Color(0, 0, 0, a * 225f / 255f));
                }
            }

            DrawNabelFieldGate();
            DrawNabelPortals();
        }
        // Portals to the neighbouring cells of an empty room.
        //  2026-11-21 (user: "나벨 포탈이 너무 시인성이 안좋아. 정확하게 화살표랑 포탈이랑 매칭시키고 포탈 범위 화면 전범위로"):
        //  door art  = the field's own pathgate objects (field_0.dgn [pathgate object] -> seon/normal_dungeon/etcpassiveobject/pathgate
        //              left / right / up / down "normal": SeonGateLeft / Right / Down+Up ANI stacks, Tools/ImportNabelPortalArt.py)
        //              drawn at each map's own [pathgate pos] (RaidSimulation.NabelCellGatePx) -- the left door on the left wall, etc.
        //  arrow     = interface2/pathcontrol.img 11 left / 12 up / 13 right / 14 down (RoomGate atlas), placed on the room side of
        //              its own door and pointing through it, bobbing in that direction.
        //  2026-12-06 4.9 cleanup: the self-made labels beside the arrow ("B4 · 빈 방" destination / "0 / 4" party count + seconds) are
        //              removed: the original Seon pathgate (SeonGate* ANIs, [pathgate pos]) and pathcontrol.img arrows carry no name plate or
        //              count, and no raid portal name / count control was found in the xui or img data (NOT FOUND). The board (Insert / N) names
        //              the cells.
        //  range     = the whole side (server RaidSimulation.NabelPortalOf); the door and arrow of a side are only drawn when the
        //              neighbour exists, i.e. exactly when that side moves the party.
        //  Not from data: the arrow's distance from the door (the engine draws no room-clear arrow from scripts we could read).
        bool nabelPortalArtLoaded;
        static readonly string[] NabelPortalArt = { "np_left", "np_right", "np_vertical", "np_vertical" };
        static readonly int[] NabelPortalArrowFrame = { 11, 13, 12, 14 };

        void LoadNabelPortalArt()
        {
            if (nabelPortalArtLoaded)
            {
                return;
            }

            nabelPortalArtLoaded = true;
            var doc = Resources.Load<TextAsset>("NabelPortal/manifest");

            if (doc == null)
            {
                return;
            }

            foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
            {
                fx[e.id] = e;
                SheetSoon(e);
            }
        }

        // Door art position (screen) of a side: the map's [pathgate pos].
        Vector2 NabelPortalDoorScreen(int cell, int d)
        {
            int k = Mathf.Clamp(cell, 0, 48) * 8 + d * 2;
            return ScreenPoint(RaidSimulation.NabelFieldToWorld(RaidSimulation.NabelCellGatePx[k], RaidSimulation.NabelCellGatePx[k + 1]));
        }

        void DrawNabelPortals()
        {
            if (!sim.NabelPortalsOpen)
            {
                return;
            }

            LoadRoomGateArt();
            LoadNabelPortalArt();
            float t = Time.unscaledTime, bob = Mathf.Sin(t * 6) * 8;

            for (int d = 0; d < 4; d++)
            {
                int to = RaidSimulation.NabelNeighbourCell(sim.NabelCell, d);

                if (to < 0)
                {
                    continue;
                }

                var door = NabelPortalDoorScreen(sim.NabelCell, d);
                NfDraw(NabelPortalArt[d], t, door, 1f, 1, true);
                // arrow on the room side of its door, pointing (and bobbing) through it
                Vector2 arrow = d == RaidSimulation.NabelPortalLeft ? door + new Vector2(
                    170 - bob,
                    -70) : d == RaidSimulation.NabelPortalRight ? door + new Vector2(
                    -170 + bob,
                    -70)
                 : d == RaidSimulation.NabelPortalUp
                     ? door + new Vector2(0, -205 - bob)
                     : door + new Vector2(
                         0,
                         -110 + bob); // down: the door stands on the bottom edge, the arrow on its pillar just inside the lower strip
                if (gateArrow != null)
                {
                    GateFrame(gateArrow, NabelPortalArrowFrame[d], arrow, 2f, true);
                }
            }
        }

        void DrawNabelFieldGate()
        {
            if (!sim.NabelGateClosed && !sim.NabelGateOpen)
            {
                return;
            }

            LoadNabelField();
            var at = ScreenPoint(RaidSimulation.NabelGatePoint);

            if (sim.NabelGateClosed)
            {
                var m = GUI.matrix;
                GUI.matrix = m * Matrix4x4.TRS(
                    new Vector3(at.x, at.y, 0),
                    Quaternion.identity,
                    new Vector3(.3f, 1, 1)) * Matrix4x4.TRS(new Vector3(-at.x, -at.y, 0), Quaternion.identity, Vector3.one);
                NfDraw("nf_gate_closed", sim.Elapsed, at, 1, 1, true);
                GUI.matrix = m;
                return;
            }

            float age = Mathf.Max(0, (PresentationVisualTick - sim.NabelCorridorClearTick) / 60f);
            DrawSimpleWarningCircleAt(at, RaidSimulation.NabelGateRadiusPx * 2, 0, 1, 1, 3); // green, no gauge
            NfDraw("nf_gate_open", age, at, 1, 1, true);
            string pic = "nf_gate_pic_" + NabelGatePic(RaidSimulation.NabelFieldBossStage(sim.NabelLocation));

            if (age < 1.6f)
            {
                NfDraw(pic + "_in", age, at, 1, 1, false);
            }
            else
            {
                NfDraw(pic, age, at, 1, 1, true);
            }
        }

        // Walking into the circle opens the confirm; cancelling closes it until the player leaves the circle and comes back.
        void DrawNabelGateDialog()
        {
            if (sim == null || !sim.IsNabel || !sim.NabelGateOpen || nabelBoardOpen || sim.Players.Count == 0)
            {
                nabelGateAsk = nabelGateInside = false;
                return;
            }

            var me = sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)];
            bool inside = sim.NabelNearGate(me);

            // 2026-12-07 꿈의 간섭 (original mode): the held boss field's RaidObjectGate asks <9::ArtificialGod_Interfere_Confirm> instead of the plain
            //  question -- stepping into the circle sends C_RaidInterfere 1 for the party holding the field; the server answers with the confirm window
            //  (remaining battle time, RaidDemoApp.Interfere.cs). Only the leader's request counts (server: NotLeader, log-only).
            if (sim.NabelInInterfereApproach)
            {
                if (IfQaHoldGate)
                {
                    nabelGateInside = false;
                    nabelGateAsk = false;
                    return;
                }

                if (inside && !nabelGateInside)
                {
                    int holder = InterfereHolderOfField(sim.NabelLocation);

                    if (holder >= 0)
                    {
                        InterfereRequest(holder);
                    }
                    else
                    {
                        FlowRecord("InterfereGate no holder field=" + sim.NabelLocation);
                    }
                }

                nabelGateInside = inside;
                nabelGateAsk = false;
                return;
            }

            if (inside && !nabelGateInside)
            {
                nabelGateAsk = true;
            }

            if (!inside)
            {
                nabelGateAsk = false;
            }

            nabelGateInside = inside;

            if (!nabelGateAsk)
            {
                return;
            }

            var box = new Rect(470, 246, 340, 136);
            bool closed = OriginalChrome(box, "알림");
            Label(
                new Rect(box.x + 10, box.y + 34, box.width - 20, 22),
                NabelBossName(RaidSimulation.NabelFieldBossStage(sim.NabelLocation)),
                15,
                gold,
                true,
                TextAnchor.MiddleCenter);
            Label(
                new Rect(box.x + 10, box.y + 56, box.width - 20, 22),
                "해당 전장으로 입장하시겠습니까?",
                14,
                originalText,
                false,
                TextAnchor.MiddleCenter);
            bool yes = OriginalActionButton(new Rect(box.x + 54, box.y + 94, 104, 26), "확인"),
                no = OriginalActionButton(new Rect(box.x + 182, box.y + 94, 104, 26), "취소")
                || closed;

            if (Event.current.type == EventType.KeyDown && !ChatBlocksInput)
            {
                if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                {
                    yes = true;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.Escape)
                {
                    no = true;
                    Event.current.Use();
                }
            }

            if (yes)
            {
                nabelTravelPressed = sim.NabelLocation;
                nabelGateAsk = false;
            }
            else if (no)
            {
                nabelGateAsk = false;
            }
        }

        // "<boss> 처치!" from the kill to the return, then the source map change animation over the field room.
        // v111 boss-kill banner from the original art (ui/messagebosskill/messagebosskill.img, Tools/ImportNabelKillBanner.py):
        //  frame 0 = the dark band, 1 = Nabel, 2 / 3 = Anima first / second form, 4 / 15 = Eldir first / second form. Every
        //  frame carries its offset on one 800 x 200 canvas; the band lies over the lower part of the portrait.
        //  The wording follows the reference footage ("인공신 아니마 저지!"); the text is drawn with the UI font as in the game.
        //  Not taken from data: how the game fades the banner in and out (engine UI code), so only a short fade is used.
        void DrawNabelKillBanner(int stage, int phase, float alpha, float centreY)
        {
            if (alpha <= 0)
            {
                return;
            }

            LoadNabelField();
            BkEffect e;

            if (!fx.TryGetValue("nf_killbanner", out e))
            {
                return;
            }

            var sheet = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sheet.Texture == null)
            {
                return;
            }

            int portrait = stage <= 0 ? (phase == 2 ? 3 : 2) : stage == 1 ? (phase == 2 ? 15 : 4) : 1, row;
            var origin = new Vector2(240, centreY - 100);
            var tint = new Color(1, 1, 1, alpha);

            if (sheet.ByFrame.TryGetValue(portrait, out row))
            {
                DrawRow(sheet, row, origin, 0, 0, 1f, tint);
            }

            if (sheet.ByFrame.TryGetValue(0, out row))
            {
                DrawRow(sheet, row, origin, 0, 0, 1f, tint);
            }

            Label(
                new Rect(origin.x + 76, origin.y + 129, 650, 71),
                NabelPatternRules.Name(stage, phase) + " 저지!",
                30,
                new Color(1, 1, 1, alpha),
                true,
                TextAnchor.MiddleCenter);
        }

        // First-form kill of Anima / Eldir: the banner covers the start of the death action (before the scene transition).
        void DrawNabelPhaseKillBanner()
        {
            if (sim == null || !sim.IsNabel || !sim.NabelPhaseTransitionActive || sim.NabelStage > 1)
            {
                return;
            }

            float t = (PresentationVisualTick - sim.NabelPhaseTransitionStartTick) / 60f;
            float a = Mathf.Clamp01(t / .15f) * Mathf.Clamp01((3.3f - t) / .3f); // Anima die.act: the cube transition starts at 3.3 s
            DrawNabelKillBanner(sim.NabelStage, 1, a, 258);
        }

        void DrawNabelStageBanner()
        {
            if (sim == null || !sim.IsNabel || !sim.NabelCorridor || !sim.NabelBossRoomCleared)
            {
                return;
            }

            float t = (PresentationVisualTick - sim.NabelCorridorStartTick) / 60f; // seconds since the return (negative before it)
            if (t < 0)
            {
                float a = Mathf.Clamp01((t + RaidSimulation.NabelReturnDelayTicks / 60f) / .15f);
                DrawNabelKillBanner(sim.NabelStage, 2, a, 258); // v111: the original banner art instead of a text-only line
                return;
            }

            if (t >= 2.7f)
            {
                return;
            }

            LoadNabelField();
            var c = new Vector2(640, 360); // [CENTER POS]; the source screen is 600 px high, this one 720
            NfDraw("nf_mapchange", t, c, 1.2f, 1, false);

            if (t < .78f)
            {
                NfDraw("nf_lastwave", t, c, 1.2f, 1, false);
            }
        }
        // 2026-12-07 꿈의 간섭 entry screen: map_action_0.act (RaidObjectGate dungeons 100004102..116, not the field maps) on the start map with
        //  ARTIFICIAL_GOD_RAID_BUFF_INTERFERE + another party present: behavior 14 CREATE ANIMATION Common/Animation/Glitch_Bg_00.ani at the UI
        //  full-screen centre (SCREEN), behavior 15 deletes it after 1000 ms. Here: the first frames of this party's own boss room entered through
        //  the interfere confirm (RaidSimulation.NabelEnteredWithInterfere). Art: Tools/ImportNabelFireArt.py --only=glitchbg -> Resources/NabelField.
        bool ifGlitchWas;
        float ifGlitchAt = -9;
        public const float InterfereGlitchSeconds = 1f;

        void DrawInterfereGlitch()
        {
            if (sim == null || !sim.IsNabel)
            {
                return;
            }

            if (Event.current.type == EventType.Repaint)
            {
                bool e = sim.NabelEnteredWithInterfere;

                if (e && !ifGlitchWas)
                {
                    ifGlitchAt = Time.realtimeSinceStartup;
                    FlowRecord("InterfereGlitch");
                }

                ifGlitchWas = e;
            }

            float t = Time.realtimeSinceStartup - ifGlitchAt;

            if (t < 0 || t >= InterfereGlitchSeconds)
            {
                return;
            }

            LoadNabelField();
            NfDraw("nf_glitchbg", t, new Vector2(640, 360), 1.2f, 1, false); // same UI-centre placement as nf_mapchange
        }

        // QA / review helper: walk to the open gate and confirm it.
        bool NabelGateAutoCommand(ref PlayerCommand cmd, float holdSeconds, ref float insideSince)
        {
            if (sim == null || !sim.NabelGateOpen || sim.Players.Count == 0)
            {
                return false;
            }

            var me = sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)];

            if (!sim.NabelNearGate(me))
            {
                insideSince = -1;
                var to = (Vector2)RaidSimulation.NabelGatePoint + new Vector2(.4f, 0) - (Vector2)me.Position;
                cmd.Move = to.normalized;
                cmd.Basic = false;
                cmd.Skills = 0;
                return true;
            }

            if (insideSince < 0)
            {
                insideSince = Time.unscaledTime;
            }

            cmd.Basic = false;
            cmd.Skills = 0;

            if (Time.unscaledTime - insideSince >= holdSeconds && !sim.NabelInInterfereApproach)
            {
                cmd.NabelTravel = sim.NabelLocation; // the approach gate asks through C_RaidInterfere instead
            }

            return true;
        }
    }
}
