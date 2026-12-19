using UnityEngine;
using ProjectDawn.View;
namespace DnfRaidDemo
{
    // 2026-11-20 Bakal redesign, client side (server: RaidSimulation.BakalRoute.cs / RaidSimulation.Skasa.cs; report
    //  Research/BAKAL-SKASA-IMPL-20261120.md). Reads only fields DawnRaidTransport copies (Bakal* / Skasa* scalars, BakalStash, Boss,
    //  EldirObjects, Players). Art: Tools/ImportBakalSkasa.py (Resources/BakalSkasa), Tools/ComposeBakalRoute.py (Resources/BakalRaidMaps).
    //  No LINQ / no allocation in the per-frame draw paths below (cached textures, fixed arrays, constant strings).
    public sealed partial class RaidDemoApp
    {
        bool bakalSkasaArtLoaded;

        void LoadBakalSkasaArt()
        {
            if (bakalSkasaArtLoaded)
            {
                return;
            }

            bakalSkasaArtLoaded = true;

            // round 10: Hismar / Spirazzi art (Tools/ImportBakalDragons.py) is decoded with Skasa's from the raid start (SheetSoon = worker-thread
            //  decode), so the body atlases (10 / 11 MB PNG) are ready before the party reaches a dragon room
            foreach (var m in BakalArtManifests)
            {
                var doc = Resources.Load<TextAsset>(m);

                if (doc == null)
                {
                    continue;
                }

                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }
        }
        static readonly string[] BakalArtManifests =
        {
            "BakalSkasa/manifest",
            "BakalDragons/manifest",
            "BakalSkasa/dive",
            "BakalDragons/gimmick",
            "BakalDragons/roarcenter",
            "BakalDragons/hismar23",
            "BakalDragons/variety",
            "BakalDragons/skasarestore", // 2026-12-09 restore round 1 (Tools/ImportSkasaRestore.py)
            "BakalDragons/hismarrestore", // 2026-12-09 restore round 2 (Tools/ImportHismarRestore.py)
            "BakalDragons/spirazzirestore", // 2026-12-09 restore round 3 (Tools/ImportSpirazziRestore.py)
            "BakalDragons/spirazziphase2", // 2026-12-09 restore round 4 (Tools/ImportSpirazziPhase2.py)
            "BakalDragons/skasaphase2", // 2026-12-09 restore round 5 (Tools/ImportSkasaPhase2.py)
            "BakalDragons/hismarphase2", // 2026-12-09 restore round 6 (Tools/ImportHismarPhase2.py)
            "BakalDragons/skasamaze", // 2026-12-09 restore round 7 (Tools/ImportSkasaMaze.py)
            "BakalDragons/spirazzimain" // 2026-12-09 restore round 8 (Tools/ImportSpirazziMain.py)
        }; // 2026-11-22 BAKAL-VARIETY round 1 (Tools/ImportBakalVariety.py) // round 23: + Hismar stone area / Roar (Tools/ImportHismarRound23.py) // round 22: + Hismar RoarCenter / path gate (Tools/ImportHismarRoarCenter.py) // round 20 + gimmick (Tools/ImportDragonGimmicks.py); round 19: + Skasa DiveAttack (Tools/ImportSkasaDive.py)
           // ---------------- backdrops ----------------
        readonly System.Collections.Generic.Dictionary<string, Texture2D> bakalRouteMaps = new System.Collections.Generic.Dictionary<string, Texture2D>();

        Texture2D BakalMap(string key)
        {
            Texture2D t;

            if (!bakalRouteMaps.TryGetValue(key, out t))
            {
                t = DnfRaidDemo.RaidDemoApp.LoadContentTexture("BakalRaidMaps/" + key);
                bakalRouteMaps[key] = t;
            }

            return t;
        }

        // decision 18: Bakal's 3 x 3 rooms on the original maps (dgn map specification: (x, y) -> 430 + 3y + x; phase 2 759 + 3y + x via 931).
        //  Phase 4.5: the dungeon map key of the room on screen (names in FloorKeys), null outside Bakal's own rooms.
        string BakalRoomFloorKey()
        {
            if (sim == null || sim.IsNabel || !sim.BakalBossHere)
            {
                return null;
            }

            if (ViewedRoom == RaidSimulation.BakalExtraRoom)
            {
                return FloorKeys.Bakal(FloorKeys.BakalExtraRoom); // 2026-12-01 stage 4: FarBreath room (2,3) (dgn map 2 3 100007931)
            }

            int room = Mathf.Clamp(ViewedRoom, 0, 8);
            return FloorKeys.Bakal(sim.PhaseTwoBattlefieldActive ? FloorKeys.BakalP2Rooms[room] : FloorKeys.BakalP1Rooms[room]);
        }

        Texture2D BakalPhaseTwoChangeMap() => BakalMap("100007931");

        static string BakalMapKey(int id) => id == 100007445
            ? "100007445"
            : id == 100007439
                ? "100007439"
                : id == 100007459
                    ? "100007459"
                    : id == 100007446
                        ? "100007446"
                        : id == 100007497
                            ? "100007497"
                            : id == 100007498
                                ? "100007498"
                                : id == 100007499
                                    ? "100007499"
                                    : id == 100007500 ? "100007500" : ""; // the picture names are FloorKeys.DragonRoomMaps
        public const float DragonMapRowsAbove = 63f; // canvas rows above the 720-row view (top 300 - placement 237)
        static readonly string[] DragonWideMaps = { "100007440_wide", "100007456_wide", "100007451_wide" };
        // ---------------- dragon camera (decision 18: the wide boss maps, camera follows the local player) ----------------
        float skasaCamX = SkasaRules.CentreX, qaPanX = -1;
        int skasaCamTick = -1, skasaCamDragon = -1, skasaCamMap = -1;

        // Phase 4.5: the state step (follow lerp) runs once per frame in LateUpdate (UpdateFloorView), before the world camera renders; the IMGUI draw
        //  and the GameObject backdrop both read the same state through SkasaCameraMatrix, so they cannot drift apart.
        void SkasaCameraStep()
        {
            var g = ViewDragonGeo; // 2026-12-09 restore round 7: the viewed map of Skasa's maze
            var me = sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)];
            Vector2 shown;

            if (!displayPositions.TryGetValue(me.Id, out shown))
            {
                shown = me.Position;
            }

            float hv = ViewHalfW,
                target = g.MapW <= hv * 2
                ? g.MapW * .5f
                : Mathf.Clamp(
                    shown.x * DragonRules.PxX + g.CentreX,
                    hv,
                    g.MapW - hv); // 2026-12-06 16:9: clamp with the window's half width (RaidDemoApp.ViewFrame.cs)
            if (skasaCamTick < 0 || skasaCamDragon != sim.BakalDragon || skasaCamMap != ViewSideMap || Mathf.Abs(target - skasaCamX) > 900)
            {
                skasaCamX = target;
            }
            else
            {
                skasaCamX = Mathf.Lerp(skasaCamX, target, 1 - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            }

            if (qaPanX > 0)
            {
                skasaCamX = qaPanX; // round 13 live room tour (QA)
            }

            skasaCamTick = sim.TickIndex;
            skasaCamDragon = sim.BakalDragon;
            skasaCamMap = ViewSideMap; // round 8: Skasa's maze map or Spirazzi's side map
        }

        void ApplySkasaCamera()
        {
            GUI.matrix = SkasaCameraMatrix(GUI.matrix);
        }

        Matrix4x4 SkasaCameraMatrix(Matrix4x4 current)
        {
            var g = ViewDragonGeo;
            // 2026-11-30 the dragons' original incoming camera objects (RaidDemoApp.BakalOriginal.cs DragonIncomingCamera)
            float camX = skasaCamX;

            if (BakalView.DragonIncomingCamera(out float cw, out float cx, out float cz, out float cdy))
            {
                // 2026-12-03 (user: the Skasa incoming showed the room behind below the scene): the zoom-out / vertical pan may only show rows the original
                //  map canvas has. The *_wide maps now carry the whole composed canvas (DragonMapRowsAbove rows above the old crop, 1140 rows in all), so the
                //  800-row frame stays inside it: zoom >= frame / canvas, dy and camX clamped to the canvas (the engine's camera-bounds rule is 미확인).
                var wideMap = BakalMap(BakalView.DragonBossMapKey());
                float rowsAbove = wideMap != null && wideMap.height > 720
                    ? DragonMapRowsAbove
                    : 0,
                    rowsAll = wideMap != null ? wideMap.height : 720;
                cz = Mathf.Max(Mathf.Max(cz, 800f / rowsAll + .001f), Mathf.Min(1f, WindowViewW / g.MapW + .001f));
                float half = 400f / cz; // 2026-12-06 16:9: nor columns past the map's width
                cdy = Mathf.Clamp(cdy, -rowsAbove - 400f + half, rowsAll - rowsAbove - 400f - half);
                float marginX = ViewHalfW / Mathf.Min(cz, 1f);
                camX = Mathf.Clamp(
                    Mathf.Lerp(skasaCamX, cx, cw),
                    Mathf.Min(marginX, g.MapW * .5f),
                    Mathf.Max(g.MapW - marginX, g.MapW * .5f));
                current = current * Matrix4x4.TRS(
                    new Vector3(640, 400, 0),
                    Quaternion.identity,
                    new Vector3(cz, cz, 1)) * Matrix4x4.Translate(new Vector3(-640, -400 - cdy, 0));
            }

            return current * Matrix4x4.Translate(new Vector3(g.CentreX - camX, 0, 0));
        }

        // Phase 4.5: the map picture is a GameObject (dungeon maps "bakal-<map>"; wide boss maps: the whole composed canvas, rows -63..1077, placed by the dragon's geometry);
        //  round 22: DragonBossMapKey = Hismar's second arena 100007457 when viewed (RaidDemoApp.BakalRound22Hismar.cs). This draws the doors above it.
        bool DrawBakalRouteFloor(FloorPick pick)
        {
            if (pick.Kind != FloorKind.BakalRoute)
            {
                return false;
            }

            DrawSkasaDoors();

            if (sim.InDragon && !sim.InDragonBossRoom)
            {
                PrewarmDragonArt(sim.BakalDragon);
            }

            return true;
        }
        // round 13 ([HITCH] hm_body 295 ms / hm_inc_back 373 ms at the first Hismar frame in dragons-1p-solo-b): the raid-start queue does not keep
        //  the dragon atlases, so the start room (2..5 s before the boss room) queues that dragon's atlases again on the worker pool (SheetSoon)
        int prewarmedDragon = -1;

        void PrewarmDragonArt(int d)
        {
            if (prewarmedDragon == d)
            {
                return;
            }

            prewarmedDragon = d; // once per dragon per session (SheetSoon skips loaded atlases)
            string pre = d == DragonRules.Hismar ? "hm_" : d == DragonRules.Spirazzi ? "sp_" : "sk_";

            foreach (var kv in fx)
            {
                if (kv.Key.StartsWith(pre, System.StringComparison.Ordinal))
                {
                    SheetSoon(kv.Value);
                }
            }
        }
        // ---------------- dragon bodies / objects: phase 5f moved to Scripts/Bosses/Bakal/BakalPresenter.Dragons.cs ----------------
        float SkasaAge => (PresentationVisualTick - sim.DragonActionTick) / 60f;
        float DragonSubAge => (PresentationVisualTick - sim.DragonSubTick) / 60f;
        // QA bots in a dragon dungeon: the start rooms' doors (Skasa 445 down, 439 right; Hismar 459 / Spirazzi 446 down), then the boss like the named bosses
        static readonly bool SkasaQaWalkOut = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_SKASA_WALKOUT") == "1";

        // round 8: dragon rooms' door portals (forward door + the walk-back door once the dragon is dead), the rooms' own portal art
        void DrawSkasaDoors()
        {
            if (sim == null || !sim.InDragon || sim.BakalTravelBusy)
            {
                return;
            }

            int f = sim.BakalSubRoom < sim.CurrentDragonBossRoom ? sim.DragonForwardDoor : 0, b = sim.DragonBackDoor;

            for (int k = 0; k < 2; k++)
            {
                int code = k == 0 ? f : b;

                if (code == 0)
                {
                    continue;
                }

                Vector2 at;

                if (sim.InDragonBossRoom)
                {
                    at = ScreenPoint(DragonRules.World(sim.CurrentDragonGeo, 30f, 328f));
                }
                else
                {
                    var v = RaidSimulation.DragonDoorVector(code);
                    at = ScreenPoint(new Vector2(v.x * 8.8f, v.y * 2.85f));
                }

                OriginalWorld("world_room_portal", at + new Vector2(0, 18), .38f, sim.TickIndex / 60f, Color.white);
                Label(
                    new Rect(at.x - 28, at.y - 23, 56, 46),
                    code == 1 ? "▶" : code == 2 ? "▲" : code == 3 ? "◀" : "▼",
                    23,
                    Color.white,
                    true,
                    TextAnchor.MiddleCenter);

                if (k == 1 && code == 2 && sim.BakalSubRoom == 0)
                {
                    Label(new Rect(at.x - 90, at.y + 24, 180, 20), "폭룡왕 바칼", 14, gold, true, TextAnchor.MiddleCenter);
                }
            } // round 19: the outer door walks on to Bakal
        }

        PlayerCommand SkasaAutoCommand()
        {
            int id = net.LocalPlayerId;
            var p = sim.Players[id];

            if (sim.BakalSubRoom < sim.CurrentDragonBossRoom || sim.CurrentDragonDead)
            {
                var c = new PlayerCommand { PlayerId = id };

                if (p.Hp <= 0)
                {
                    if (sim.ReviveCharges > 0)
                    {
                        c.Revive = true;
                    }

                    return c;
                }

                // round 8 QA (PROJECT_DAWN_QA_SKASA_WALKOUT=1): after the kill the bot walks back through the rooms -> out
                if (sim.CurrentDragonDead && SkasaQaWalkOut && sim.DragonBackDoor != 0 && sim.TickIndex - sim.BakalArrivedTick < 120)
                {
                    return c; // stand 2 s per room (captures)
                }

                if (sim.CurrentDragonDead && SkasaQaWalkOut && sim.DragonBackDoor != 0)
                {
                    var w = RaidSimulation.DragonDoorVector(sim.DragonBackDoor);
                    c.Move = new Vector2(w.x, w.y);
                    c.Run = true;
                    return c;
                }

                if (sim.CurrentDragonDead)
                {
                    return c;
                }

                var d = sim.DragonDoorDirection;
                var goal = d.x > 0 ? new Vector2(9.5f, (id - 1.5f) * .5f) : new Vector2((id - 1.5f) * .8f, -3.2f);
                c.Move = (goal - (Vector2)p.Position).magnitude > .15f ? (goal - (Vector2)p.Position).normalized : Vector2.zero;
                return c;
            }

            return NabelAutoCommand();
        }
        // ---------------- the situation board (bakalmainfull.xui, Tools/ImportBakalSkasa.py "ui") ----------------
        bool bakalBoardOpen;
        int bakalBoardConfirm = -1, bakalTravelPressed = -1, bakalBuffPressed;
        float bakalQaTravelAt, bakalQaBuffAt;
        string bakalRouteLogKey = "";
        static readonly bool QaBakalHismarFirst = System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),
            "--bakal-hismar-first") >= 0;
        static readonly bool qaBakalSkasaFirst = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--bakal-skasa-first") >= 0;

        void BkbPart(string sheetId, int frame, Vector2 at, float scale, Color tint)
        {
            BkEffect e;

            if (!fx.TryGetValue(sheetId, out e))
            {
                return;
            }

            var sh = GetSheet(e.resource, e.width, e.height, e.frames);
            int row;

            if (sh.Texture != null && sh.ByFrame.TryGetValue(frame, out row))
            {
                DrawRow(sh, row, at, 0, 0, scale, tint);
            }
        }
        // slot positions (bakalmainfull.xui UIContainer Pos)
        static readonly int[] BoardSlotXY ={1,47,52, 2,113,52, 3,47,116, 4,113,116, 5,47,180, 6,47,244, 8,319,52, 9,388,52, 10,452,52, 11,518,52, 13,504,111, 14,308,175, 15,368,175, 16,437,175, 17,504,175, 18,571,175,
   22,73,294, 21,127,294, 20,181,294, 19,235,294, 27,640,164, 28,700,164, 29,760,164, 30,760,292, 31,760,424, 32,700,424, 33,640,424, 34,47,346, 35,47,410, 36,47,474, 37,113,474, 38,47,538, 39,113,538,
   41,308,413, 42,368,413, 43,437,413, 44,504,413, 45,571,413, 46,505,477, 48,319,538, 49,388,538, 50,452,538, 51,518,538};
        static readonly Vector2 BoardOrigin = new Vector2(240, 60);
        static readonly Vector2 BkBakal = new Vector2(
            384,
            208),
            BkSkasa = new Vector2(659, 292),
            BkSparazzi = new Vector2(197, 178),
            BkHismar = new Vector2(202, 411),
            BkCamp1 = new Vector2(15, 281),
            BkCamp2 = new Vector2(535, 39),
            BkCamp3 = new Vector2(535, 525);
        static readonly Vector2[] BkGate = { new Vector2(180, 36), new Vector2(277, 276), new Vector2(540, 277), new Vector2(180, 520) };

        Vector2 BoardCellPoint()
        { // the party's cell (PositionMark)
            if (sim.InBakalCamp)
            {
                return BkCamp1 + new Vector2(12, 0);
            }

            if (sim.BakalLocation == BakalRouteRules.LocRoad)
            {
                int r = Mathf.Clamp(sim.BakalPreludeRoom, 0, 3);
                return new Vector2(BoardSlotXY[(16 + r) * 3 + 1] + 5, BoardSlotXY[(16 + r) * 3 + 2]);
            }

            if (sim.InDragon)
            {
                return BoardDragonSlot(sim.BakalDragon) + new Vector2(15, 0);
            }

            return BkBakal + new Vector2(55, 0);
        }

        void HandleBakalBoardKeys()
        {
            if (sim == null || !sim.BakalRouteEnabled || Event.current.type != EventType.KeyDown || ChatBlocksInput)
            {
                return;
            }

            // round 13 (handover: stray N keys in QA runs, e.g. solo12 ticks 750..1464): they are real key events reaching the focused QA window
            //  (the Korean IME's ㅜ is the N key -- typing elsewhere while a QA client has focus). QA auto clients (--dawn-auto) ignore the board keys
            //  and log them; a played client is unchanged.
            if (dawnAuto && (Event.current.keyCode == KeyCode.Insert || Event.current.keyCode == KeyCode.N))
            {
                Debug.Log("[BAKAL_BOARD_LOCAL_IGNORED] key=" + Event.current.keyCode + " tick=" + sim.TickIndex);
                Event.current.Use();
                return;
            }

            if (Event.current.keyCode == KeyCode.Insert || Event.current.keyCode == KeyCode.N)
            {
                bakalBoardOpen = !bakalBoardOpen;
                bakalBoardConfirm = -1;
                Debug.Log("[BAKAL_BOARD_LOCAL] key=" + Event.current.keyCode + " open=" + bakalBoardOpen + " tick=" + sim.TickIndex);
                Event.current.Use();
            }
            else if (bakalBoardOpen && Event.current.keyCode == KeyCode.Escape)
            {
                bakalBoardOpen = false;
                bakalBoardConfirm = -1;
                Event.current.Use();
            }
        }
        const int BakalRetreatConfirmCode = 99;
        bool bakalRetreatPressed;
        static readonly bool QaBakalRetreat = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_BAKAL_RETREAT") == "1";
        bool LocalIsBakalLeaderNow => sim != null && net != null && net.LocalPlayerId == sim.BakalPartyLeader;

        int BakalQaDestination()
        {
            {
                int busy = AllianceQaBusyDestination();

                if (busy >= 0)
                {
                    return busy;
                }
            } // 2026-12-06 QA only, default OFF (RaidDemoApp.Alliance.cs)
            int next = -1;

            for (int d = 0; d < DragonRules.Count && next < 0; d++)
            {
                if (sim.BakalCanTravelTo(BakalRouteRules.DestDragon(d)))
                {
                    next = BakalRouteRules.DestDragon(d); // round 10: board order Skasa, Hismar, Spirazzi
                }
            }

            if (qaBakalSkasaFirst && next >= 0)
            {
                return next;
            }

            if (QaBakalHismarFirst && sim.BakalCanTravelTo(BakalRouteRules.DestHismar))
            {
                return BakalRouteRules.DestHismar; // 2026-12-06 QA only (--bakal-hismar-first): the Hismar gauge captures
            }

            if (!sim.BakalEnteredOnce && sim.BakalCanTravelTo(BakalRouteRules.DestBakal))
            {
                return BakalRouteRules.DestBakal;
            }

            if (next >= 0 && sim.BakalHpLocked)
            {
                return next;
            }

            if (sim.BakalCanTravelTo(BakalRouteRules.DestBakal))
            {
                return BakalRouteRules.DestBakal;
            }

            return next;
        }

        PlayerCommand ApplyBakalBoardCommand(PlayerCommand cmd)
        {
            if (sim == null || !sim.BakalRouteEnabled)
            {
                bakalTravelPressed = -1;
                return cmd;
            }

            if (sim.BakalMoveDest >= BakalRouteRules.DestSkasa && sim.BakalMoveDest < BakalRouteRules.DestSkasa + DragonRules.Count)
            {
                PrewarmDragonArt(sim.BakalMoveDest - BakalRouteRules.DestSkasa); // the 2.7 s travel fade
            }

            string key = sim.BakalLocation + "/" + sim.BakalDragon + "/" + sim.BakalSubRoom + "/" + sim.BakalBoardOpen + "/" + sim.DragonDeadMask + "/" + sim.BakalHpLocked;

            if (key != bakalRouteLogKey)
            {
                bakalRouteLogKey = key;
                Debug.Log("[BAKAL_ROUTE] loc/dragon/sub/board/deadMask/locked=" + key + " tick=" + sim.TickIndex + " leader=" + sim.BakalPartyLeader + " local=" + net.LocalPlayerId + " tickets=" + sim.BakalBuffTickets.ToString("x5"));
            }

            // QA only: the auto pick waits until the board is really on screen (4 s after a Skasa kill) and then 2 s more,
            // so the live run shows kill plate -> board (round 2 check).
            bool qaKillHold = sim.InDragon
                && sim.CurrentDragonDead
                && sim.DragonDeathTick >= 0
                && sim.TickIndex - sim.DragonDeathTick < 240;

            if (net.IsDawn && dawnAuto && LocalIsBakalLeaderNow && sim.BakalBoardOpen && (qaKillHold || SkasaQaWalkOut && sim.InDragon))
            {
                bakalQaTravelAt = 0;
            }
            else if (net.IsDawn && dawnAuto && LocalIsBakalLeaderNow && sim.BakalBoardOpen)
            {
                if (bakalQaTravelAt <= 0)
                {
                    bakalQaTravelAt = Time.unscaledTime + 3f;
                }
                else if (Time.unscaledTime >= bakalQaTravelAt)
                {
                    int d = BakalQaDestination();

                    if (d >= 0)
                    {
                        bakalTravelPressed = d;
                        Debug.Log("[BAKAL_ROUTE_QA] travel=" + d + " tick=" + sim.TickIndex);
                    }

                    bakalQaTravelAt = Time.unscaledTime + 4f;
                }
            }
            else if (!sim.BakalBoardOpen)
            {
                bakalQaTravelAt = 0;
            }

            if (bakalRetreatPressed)
            {
                cmd.NabelRetreat = true;
                Debug.Log("[BAKAL_RETREAT_PRESS] tick=" + sim.TickIndex);
            }

            bakalRetreatPressed = false;

            // QA only (PROJECT_DAWN_QA_BAKAL_RETREAT=1): the leader retreats once, 8 s into the first dragon room fight, then uses 퇴로 확보 in the next dungeon
            if (QaBakalRetreat
                && net.IsDawn
                && dawnAuto
                && LocalIsBakalLeaderNow
                && sim.BakalRetreatCount == 0
                && sim.InDragonBossRoom
                && sim.DragonAction != RaidSimulation.DragonActIncoming
                && sim.TickIndex - sim.DragonEntryTick > 480)
            {
                cmd.NabelRetreat = true;
                Debug.Log("[BAKAL_RETREAT_QA] tick=" + sim.TickIndex);
            }

            if (bakalTravelPressed >= 0 && LocalIsBakalLeaderNow)
            {
                cmd.NabelTravel = bakalTravelPressed;
            }

            bakalTravelPressed = -1;
            return cmd;
        }

        void DrawBakalBoardHud()
        {
            if (sim == null || !sim.BakalRouteEnabled || sim.Mode != EncounterMode.Fighting)
            {
                return;
            }

            HandleBakalBoardKeys();
            LoadBakalSkasaArt();
            // the kill / grant notices stay readable for 4 s (the whole kill plate, user 2026-11-20 round 8) before the board opens by itself (it can still be opened with N / the HUD button)
            bool recentKill = sim.InDragon
                && sim.CurrentDragonDead
                && sim.DragonDeathTick >= 0
                && sim.TickIndex - sim.DragonDeathTick < 240;
            // user 2026-11-20 answer Q10: after a dragon kill the board does NOT open by itself (only the kill panel); it opens with N / the HUD button
            bool dragonKilledHere = sim.InDragon && sim.CurrentDragonDead;
            bool open = bakalBoardOpen || sim.BakalBoardOpen && bakalBoardConfirm != -2 && !recentKill && !dragonKilledHere;

            // phase 4.9 follow-up 5: the self-made retreat-penalty and "상황판(N)에서 목적지를 선택하세요" lines are removed (no original string)
            if (!open)
            {
                return;
            }

            var o = BoardOrigin;
            BkbPart("bk_board", 0, o, 1, Color.white);

            if (sim.BakalRoadCleared)
            {
                BkbPart("bk_nav", 73, o + new Vector2(79, 298), 1, Color.white); // colorRoad_03: the road 22 -> 19
            }

            for (int i = 0; i + 2 < BoardSlotXY.Length; i += 3)
            {
                BkbPart("bk_nav", 33, o + new Vector2(BoardSlotXY[i + 1], BoardSlotXY[i + 2]), 1, Color.white); // BaseSlot color_00
            }

            BkbPart("bk_nav", 69, o + BkCamp1, 1, Color.white);
            BkbPart("bk_nav", 69, o + BkCamp2, 1, new Color(1, 1, 1, .6f));
            BkbPart("bk_nav", 69, o + BkCamp3, 1, new Color(1, 1, 1, .6f));

            for (int g = 0; g < BkGate.Length; g++)
            {
                BkbPart("bk_slot", 2, o + BkGate[g], 1, Color.white);
                BkbPart("bk_nav", 54, o + BkGate[g] + new Vector2(6, 3), 1, Color.white);
            } // hatcheries: drawn only (decision 4)
              // dragons: slotdragon.xui monster container at (-36, -53): dragonface, linegauge (3, 84) Nav 38 / 39
              // round 10: all three dragons (MonsterSlot 7 / 8 blue = Skasa, 5 / 6 gold = Hismar, 3 / 4 green = Spirazzi: alive / dead, read by colour)
            for (int d = 0; d < DragonRules.Count; d++)
            {
                DrawBoardDragon(BoardDragonSlot(d), BoardDragonFace[d] + (sim.DragonIsDead(d) ? 1 : 0), DragonBoardHp(d), true);
            }

            // Bakal: slotbakal.xui bg MonsterSlot 20, linegauge (2, 131): Nav 44 / 45, lock_00..02 (3 / 18 / 37, 2): Nav 47 + 48
            BkbPart("bk_slot", 20, o + BkBakal, 1, Color.white);
            var g0 = o + BkBakal + new Vector2(2, 131);
            BkbPart("bk_nav", 44, g0, 1, Color.white);
            float hp = Mathf.Clamp01(sim.BakalHpFraction);
            WorldDraw.BeginGroup(new Rect(g0.x + 3, g0.y + 3, 100 * hp, 8));
            BkbPart("bk_nav", 46, Vector2.zero, 1, Color.white);
            WorldDraw.EndGroup(); // CNGauge MaxImgIndex 46 (Base 45 = empty)
            int grade = sim.BakalLockGrade;

            for (int i = 0; i < grade && i < 3; i++)
            {
                var l = g0 + new Vector2(i == 0 ? 3 : i == 1 ? 18 : 37, 2);
                BkbPart("bk_nav", 47, l, 1, Color.white);
                BkbPart("bk_nav", 48, l + new Vector2(3, -1), 1, Color.white);
            }

            // the party (PositionMark: Party_Mark_Medium 11) and the open destinations (SelectedPin: PartyPinSlot_Large 24)
            var cell = o + BoardCellPoint();
            BkbPart("bk_mark", 11, cell + new Vector2(-8, -22), 1.4f, Color.white);
            bool canB = sim.BakalCanTravelTo(BakalRouteRules.DestBakal);

            if (canB)
            {
                BkbPart("bk_pin", 24, o + BkBakal + new Vector2(47, -22), 1, Color.white);
            }

            for (int d = 0; d < DragonRules.Count; d++)
            {
                if (sim.BakalCanTravelTo(BakalRouteRules.DestDragon(d)))
                {
                    BkbPart("bk_pin", 24, o + BoardDragonSlot(d) + new Vector2(7, -74), 1, Color.white);
                }
            }

            Label(new Rect(o.x + 10, o.y + 6, 400, 22), "폭룡왕 바칼 레이드 · 상황판", 15, gold, true);
            Label(
                new Rect(o.x + 10, o.y + 572, 600, 20),
                sim.BakalBoardOpen ? (LocalIsBakalLeaderNow ? "이동할 곳을 클릭하세요 (파티 전원 이동)" : "파티장이 목적지를 선택하는 중") : "N / Esc 닫기",
                12,
                Color.white,
                true);

            if (bakalBoardOpen && BoardButtonPlain(new Rect(o.x + 739, o.y + 567, 54, 24), "닫기"))
            {
                bakalBoardOpen = false;
                bakalBoardConfirm = -1;
            }

            // round 15: 후퇴 (Nabel's board button; the server checks BakalCanRetreat) -- any member
            if (sim.BakalCanRetreat && bakalBoardConfirm < 0 && BoardButtonPlain(new Rect(o.x + 679, o.y + 567, 54, 24), "후퇴"))
            {
                bakalBoardConfirm = BakalRetreatConfirmCode;
            }

            var e = Event.current;

            if (LocalIsBakalLeaderNow && sim.BakalBoardOpen && bakalBoardConfirm < 0 && e.type == EventType.MouseDown && e.button == 0)
            {
                if (canB && new Rect(o.x + BkBakal.x, o.y + BkBakal.y, 110, 150).Contains(e.mousePosition))
                {
                    bakalBoardConfirm = BakalRouteRules.DestBakal;
                    e.Use();
                }
                else
                {
                    for (int d = 0; d < DragonRules.Count; d++)
                    {
                        var ds = BoardDragonSlot(d);

                        if (sim.BakalCanTravelTo(BakalRouteRules.DestDragon(d))
                            && new Rect(o.x + ds.x - 36, o.y + ds.y - 53, 83, 105).Contains(e.mousePosition))
                        {
                            bakalBoardConfirm = BakalRouteRules.DestDragon(d);
                            e.Use();
                            break;
                        }
                    }
                }
            }

            if (bakalBoardConfirm == BakalRetreatConfirmCode)
            {
                var rb = new Rect(461, 300, 359, 150);
                BkbPart("bk_alert", 1, new Vector2(rb.x, rb.y), 1, Color.white);
                Label(new Rect(rb.x, rb.y + 22, rb.width, 26), "작전 주둔지로 후퇴하시겠습니까?", 17, Color.white, true, TextAnchor.MiddleCenter);
                Label(
                    new Rect(rb.x, rb.y + 52, rb.width, 20),
                    "후퇴 페널티: 주둔지 " + RaidSimulation.NabelRetreatPenaltyFor(sim.BakalRetreatCount + 1) + "초 대기 (퇴로 확보는 페널티 없음)",
                    12,
                    new Color(1, .75f, .6f),
                    false,
                    TextAnchor.MiddleCenter);

                if (BoardButtonPlain(new Rect(rb.x + 80, rb.y + 96, 110, 32), "확인"))
                {
                    bakalRetreatPressed = true;
                    bakalBoardConfirm = -1;
                    bakalBoardOpen = false;
                }
                else if (BoardButtonPlain(new Rect(rb.x + 230, rb.y + 96, 110, 32), "취소"))
                {
                    bakalBoardConfirm = -1;
                }

                return;
            }

            if (bakalBoardConfirm >= 0)
            {
                var box = new Rect(461, 300, 359, 150);
                BkbPart(
                    "bk_alert",
                    1,
                    new Vector2(box.x, box.y),
                    1,
                    Color.white); // gainbuffinfo.xui img_back_single (alert_message_monster 1)
                {
                    int cd = BakalRouteRules.DragonOfDest(bakalBoardConfirm);
                    Label(
                        new Rect(box.x, box.y + 28, box.width, 26),
                        cd >= 0 && cd < DragonRules.Count ? BoardConfirmText[cd] : "폭룡왕 바칼의 던전으로 이동하시겠습니까?",
                        17,
                        Color.white,
                        true,
                        TextAnchor.MiddleCenter);
                }
                Label(
                    new Rect(box.x, box.y + 58, box.width, 20),
                    "파티원 전원이 함께 이동합니다",
                    13,
                    new Color(.75f, .8f, .9f),
                    false,
                    TextAnchor.MiddleCenter);

                if (BoardButtonPlain(new Rect(box.x + 80, box.y + 96, 110, 32), "확인"))
                {
                    bakalTravelPressed = bakalBoardConfirm;
                    bakalBoardConfirm = -1;
                    bakalBoardOpen = false;
                }
                else if (BoardButtonPlain(new Rect(box.x + 230, box.y + 96, 110, 32), "취소"))
                {
                    bakalBoardConfirm = -1;
                }
            }
        }
        static readonly string[] BoardConfirmText = { "냉룡 스카사의 던전으로 이동하시겠습니까?", "광룡 히스마의 던전으로 이동하시겠습니까?", "사룡 스피라찌의 던전으로 이동하시겠습니까?" };
        static readonly int[] BoardDragonFace = { 7, 5, 3 };
        // the boss bar: name + [level] 100 (.mob), face MonsterFace.img 2209 / 2210 / 2211 ([face image])
        static readonly string[] DragonHudName = { "Lv100 보스-냉룡 스카사", "Lv100 보스-광룡 히스마", "Lv100 보스-사룡 스피라찌" };
        static readonly string[] DragonFaceKey = { "face_2209", "face_2210", "face_2211" };

        Vector2 BoardDragonSlot(int d) => d == DragonRules.Hismar ? BkHismar : d == DragonRules.Spirazzi ? BkSparazzi : BkSkasa;

        float DragonBoardHp(int d)
        {
            if (sim.DragonIsDead(d))
            {
                return 0;
            }

            if (sim.InDragonBossRoom && sim.BakalDragon == d)
            {
                return Mathf.Clamp01((float)RaidHp.Fraction(sim.Boss.Hp, sim.Boss.MaxHp));
            }

            if ((sim.DragonStashedMask & (1 << d)) != 0)
            {
                var st = sim.DragonStash(d);
                return Mathf.Clamp01((float)RaidHp.Fraction(st.Hp, st.MaxHp));
            }

            return 1;
        }

        void DrawBoardDragon(Vector2 slot, int face, float hp, bool built)
        {
            var o = BoardOrigin + slot;
            var m = o + new Vector2(-36, -53);
            BkbPart("bk_slot", face, m, 1, built ? Color.white : new Color(.75f, .75f, .75f, .85f));
            var g = m + new Vector2(3, 84);
            BkbPart("bk_nav", 38, g, 1, Color.white);
            WorldDraw.BeginGroup(new Rect(g.x + 3, g.y + 3, 73 * Mathf.Clamp01(hp), 6));
            BkbPart("bk_nav", 40, Vector2.zero, 1, Color.white);
            WorldDraw.EndGroup(); // CNGauge MaxImgIndex 40
        }

        // the board's own 54 x 24 button frames (Bakal_GameNavigation.img 62 normal / 63 hover; the xui gohome button), stretched to the rect
        bool BoardButtonPlain(Rect r, string text)
        {
            bool over = r.Contains(Event.current.mousePosition);
            BkEffect e;

            if (fx.TryGetValue("bk_nav", out e))
            {
                var sh = GetSheet(e.resource, e.width, e.height, e.frames);
                int row;

                if (sh.Texture != null && sh.ByFrame.TryGetValue(over ? 63 : 62, out row))
                {
                    int[] rr = sh.Rows;
                    WorldDraw.DrawTextureWithTexCoords(
                        r,
                        sh.Texture,
                        new Rect(
                            rr[row + 1] / (float)sh.Width,
                            1f - (rr[row + 2] + rr[row + 4]) / (float)sh.Height,
                            rr[row + 3] / (float)sh.Width,
                            rr[row + 4] / (float)sh.Height));
                }
            }

            Label(r, text, 14, Color.white, true, TextAnchor.MiddleCenter);

            if (over && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                Event.current.Use();
                return true;
            }

            return false;
        }
        // ---------------- commander buffs: the original raid HUD widget (user 2026-11-20 "상황판은 이래야하고" + reference screenshot) ----------------
        //  Layout = contents/2022/bakalraid/xui/main/bakalhud.xui (209 x 114): bg Bakal_GameNavigation.img 1; bakalGauge image 11 at (63, 13) with
        //  the CNGauge angerGauge (max 10) at (62, 14) and its gaugeRate text (64, 16); openBtn (175, 6) 27 x 27 Up 2 / Over 3 (opens the board);
        //  coinCount text (34, 33) colour 221 197 147; npc_00..04 (56 + 29k, 38) = bakalhudnpc.xui: faceBtn Icon/Bakal_PartyBuff.img (26 x 26),
        //  countTxt (-32, 0) 59 wide right-aligned (the tickets), keyNumber (6, 17) TimeSmall colour 255 130 187 (the key 1..5), dimImg 5 alpha 128;
        //  explainBuff (52, 69) colour 166 86 118; clearCountPanel (52, 82): minimalClearText_0..2 "x00" at (30 / 71 / 112, 4).
        //  PROJECT MAPPINGS: the anger gauge (Bakal rage is not in this build, decision 14) shows the 600 s time limit; the coin count shows the
        //  revive charges (권의지계 -> revive +3, decision 8). Not found / 미확인: which Bakal_PartyBuff.img frame belongs to which buff (the button
        //  is set per buff at run time; frames 0..4 are used here in [buff info] order), the explainBuff string, the CircleGauge cooldown art
        //  (PartyBuffCooltime.ani is not imported: the cooldown is shown with dimImg cut to the time left + the TimeSmall seconds).
        static readonly int[] BakalBuffIcon = { 0, 1, 2, 3, 4 };

        void LatchBakalBuffKeys()
        {
            if (sim == null || sim.IsNabel || !RaidBuffModifierHeld)
            {
                return;
            }

            for (int n = 1; n <= 5; n++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n))
                {
                    bakalBuffPressed = n;
                }
            }
        }

        PlayerCommand ApplyBakalBuffCommand(PlayerCommand cmd)
        {
            if (sim == null || sim.IsNabel)
            {
                bakalBuffPressed = 0;
                return cmd;
            }

            // QA bots (--dawn-auto, the leader): 퇴로 확보 when Bakal locks (shows the camp return), the others in a fight when they help
            if (net.IsDawn
                && dawnAuto
                && sim.IsPartyLeader(net.LocalPlayerId)
                && Time.unscaledTime >= bakalQaBuffAt
                && bakalBuffPressed == 0
                && sim.Mode == EncounterMode.Fighting)
            {
                bool fight = (sim.BakalBossHere || sim.InDragonBossRoom) && sim.Boss.Hp > 0 && !sim.IntroActive && !sim.DragonCinematic;
                int pick = -1;

                if (sim.BakalBossHere && sim.BakalHpLocked && sim.BakalBuffUsable(BakalBuffRules.CampTeleport))
                {
                    pick = BakalBuffRules.CampTeleport;
                }
                else if (fight && sim.BakalBuffUsable(BakalBuffRules.AddDamage) && !sim.BakalDamageActive)
                {
                    pick = BakalBuffRules.AddDamage;
                }
                else if (fight && sim.BakalBuffUsable(BakalBuffRules.AllImmune) && !sim.BakalImmuneActive)
                {
                    pick = BakalBuffRules.AllImmune;
                }
                else if (fight && sim.BakalBuffUsable(BakalBuffRules.Invincible) && !sim.BakalInvincibleActive)
                {
                    pick = BakalBuffRules.Invincible;
                }
                else if (sim.ReviveCharges < 3 && sim.BakalBuffUsable(BakalBuffRules.AddCoin))
                {
                    pick = BakalBuffRules.AddCoin;
                }

                if (pick >= 0)
                {
                    bakalBuffPressed = pick + 1;
                    bakalQaBuffAt = Time.unscaledTime + 4f;
                    Debug.Log("[BAKAL_BUFF_QA] press=" + (pick + 1) + " tick=" + sim.TickIndex);
                }
            }

            if (!sim.IsPartyLeader(net.LocalPlayerId))
            {
                bakalBuffPressed = 0; // 2026-12-07 user rule: party leaders only (the server drops other seats' presses too)
            }

            if (bakalBuffPressed > 0)
            {
                cmd.RaidBuff = bakalBuffPressed;
            }

            bakalBuffPressed = 0;

            // QA only: one ordinary Tab dodge in Bakal so the live run shows the dodge cooldown on the HUD
            if (net.IsDawn
                && dawnAuto
                && sim.BakalBossHere
                && !sim.IntroActive
                && (bakalQaShots & 4096) != 0
                && (bakalQaShots & 8192) == 0
                && sim.TickIndex % 120 == 0)
            {
                cmd.Dash = true;
            }

            return cmd;
        }

        // phase 4.9 follow-up 5: the widget is uGUI at the original bakalhud.xui layout (RaidDemoApp.UiBakal.cs, buttons / tooltip / board button
        //  there); this pass only stamps the frame. The self-made active-buff lines and the 공략 가속 line / banner under it (DrawBakalAccelHud)
        //  have no original string and are gone.
        void DrawBakalBuffHud()
        {
            if (sim == null || sim.IsNabel || !sim.BakalRouteEnabled || sim.Mode != EncounterMode.Fighting)
            {
                return;
            }

            if (UhRepaint)
            {
                bkHudStamp = Time.frameCount;
            }
        }
        // ---------------- QA captures (--flow-auto / --dawn-auto runs only): one PNG per state, for the live-run report ----------------
        int bakalQaShots;
        float bakalQaBoardSince = -1, bakalQaSkasaSince = -1, bakalQaBakalSince = -1;
        static readonly bool QaRoomTour = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ROOM_TOUR") == "1";
        int tourDone, tourStop = -1;
        float tourAt;

        void RoomTourCaptures(float now)
        {
            if (sim.BakalLocation == BakalRouteRules.LocRoad && sim.BakalFadeAlpha <= 0)
            {
                int bit = 1 << (8 + Mathf.Clamp(sim.BakalPreludeRoom, 0, 3));

                if ((tourDone & bit) == 0 && sim.TickIndex - sim.BakalRoomArrivedTick > 40)
                {
                    tourDone |= bit;
                    Capture("tour-road-" + (497 + sim.BakalPreludeRoom) + ".png");
                }
            }

            if (sim.InDragon && !sim.InDragonBossRoom && sim.BakalFadeAlpha <= 0)
            {
                int bit = 1 << (12 + sim.BakalDragon * 2 + sim.BakalSubRoom);

                if ((tourDone & bit) == 0 && sim.TickIndex - sim.BakalArrivedTick > 20)
                {
                    tourDone |= bit;
                    Capture("tour-" + DragonQaKey[sim.BakalDragon] + "-room" + sim.BakalSubRoom + ".png");
                }
            }

            if (!sim.InDragonBossRoom || sim.DragonAction != RaidSimulation.DragonActStay)
            {
                if (tourStop >= 0)
                {
                    tourStop = -1;
                    qaPanX = -1;
                }

                return;
            }

            int db = 1 << sim.BakalDragon;

            if ((tourDone & db) != 0)
            {
                return;
            }

            var g = sim.CurrentDragonGeo;
            const int stops = 5;

            if (tourStop < 0)
            {
                tourStop = 0;
                tourAt = now + .4f;
                qaPanX = 640 + 0 * (g.MapW - 1280) / (stops - 1);
                return;
            }

            if (now < tourAt)
            {
                return;
            }

            Capture("tour-" + DragonQaKey[sim.BakalDragon] + "-pan" + tourStop + ".png");
            tourStop++;

            if (tourStop >= stops)
            {
                tourDone |= db;
                tourStop = -1;
                qaPanX = -1;
                return;
            }

            qaPanX = 640 + tourStop * (g.MapW - 1280) / (stops - 1);
            tourAt = now + .4f;
        }
        readonly int[] dragonQaShots = new int[3];
        static readonly string[] DragonQaKey = { "skasa", "hismar", "spirazzi" };

        void BakalQaCaptures()
        {
            if (sim == null || sim.IsNabel || !dawnAuto || Event.current.type != EventType.Repaint)
            {
                return;
            }

            var me = sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)];
            float now = Time.unscaledTime;

            void Shot(int bit, string name)
            {
                if ((bakalQaShots & bit) != 0)
                {
                    return;
                }

                bakalQaShots |= bit;
                Capture(name);
                Debug.Log("[BAKAL_QA_CAPTURE] " + name + " tick=" + sim.TickIndex + " loc=" + sim.BakalLocation + " sub=" + sim.BakalSubRoom + " board=" + sim.BakalBoardOpen + " killDt=" + (sim.DragonDeathTick >= 0
                    ? sim.TickIndex - sim.DragonDeathTick
                    : -1));
            }

            BakalView.BvQaCaptures(); // 2026-11-22 BAKAL-VARIETY round 1: one capture per new dragon action (RaidDemoApp.BakalVariety.cs)
            if (sim.InBakalCamp && sim.TickIndex > 120)
            {
                Shot(1, "bakal-camp.png");
            }

            // round 15: the retreat stay (penalty) and the penalty-free 퇴로 확보 return
            if (sim.InBakalCamp && sim.BakalRetreatLocked && sim.BakalRetreatLockSeconds < 8f)
            {
                Shot(1 << 27, "bakal-retreat-stay.png");
            }

            if (sim.InBakalCamp
                && !sim.BakalRetreatLocked
                && sim.BakalRetreatCount > 0
                && sim.BakalBoardOpen
                && (bakalQaShots & (1 << 27)) != 0)
            {
                Shot(1 << 28, "bakal-retreat-stay-over.png");
            }

            if (sim.InBakalCamp && sim.Events.Exists(e => e.Kind == "BakalCampReturn" && e.Age > .6f && e.Age < 2f))
            {
                Shot(1 << 29, "bakal-camp-return-free.png");
            }

            if (sim.BakalLocation == BakalRouteRules.LocRoad && sim.BakalPreludeRoom == 1 && sim.BakalFadeAlpha <= 0)
            {
                Shot(2, "bakal-road-498.png");
            }

            if (sim.BakalBoardOpen)
            {
                if (bakalQaBoardSince < 0)
                {
                    bakalQaBoardSince = now;
                }
                else if (now - bakalQaBoardSince > 1.2f)
                {
                    Shot(4, "bakal-board.png");
                }
            }
            else
            {
                bakalQaBoardSince = -1;
            }

            // round 10: per dragon (dragonQaShots[d], names "<dragon>-..."): start room, incoming at 1 / 3 / 5 s (the Incoming presentation), the boss
            //  room, both attacks, the kill + kill plate timing, the walk-out
            // round 13 (user 2026-11-21 "맵이 너무 별로야"): live room tour -- PROJECT_DAWN_QA_ROOM_TOUR=1 pans each wide dragon room over its whole width
            //  (5 stops, 0.4 s each) and captures every stop, and captures every road room; the captures are reviewed before a report
            if (QaRoomTour)
            {
                RoomTourCaptures(now);
            }

            if (sim.InDragon)
            {
                int d = Mathf.Clamp(sim.BakalDragon, 0, 2);
                string k = DragonQaKey[d];

                void DShot(int bit, string name)
                {
                    if ((dragonQaShots[d] & bit) != 0)
                    {
                        return;
                    }

                    dragonQaShots[d] |= bit;
                    Capture(k + "-" + name);
                    Debug.Log("[BAKAL_QA_CAPTURE] " + k + "-" + name + " tick=" + sim.TickIndex + " dragon=" + d + " sub=" + sim.BakalSubRoom + " act=" + sim.DragonAction + " killDt=" + (sim.DragonDeathTick >= 0
                        ? sim.TickIndex - sim.DragonDeathTick
                        : -1));
                }

                bool dead = sim.CurrentDragonDead;

                if (sim.BakalSubRoom == 0 && sim.BakalFadeAlpha <= 0 && !dead)
                {
                    DShot(8, "room-start.png");
                }

                if (sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActIncoming)
                {
                    if (SkasaAge > 1f)
                    {
                        DShot(16, "incoming-1s.png");
                    }

                    if (SkasaAge > 3f)
                    {
                        DShot(1 << 24, "incoming-3s.png");
                    }

                    if (SkasaAge > 4.5f)
                    {
                        DShot(1 << 25, "incoming-4.5s.png");
                    }
                }

                if (sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActStay)
                {
                    if (bakalQaSkasaSince < 0)
                    {
                        bakalQaSkasaSince = now;
                    }
                    else if (now - bakalQaSkasaSince > 1.5f)
                    {
                        DShot(32, "room.png");
                    }
                }
                else
                {
                    bakalQaSkasaSince = -1;
                }

                if (sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActAttack0 && SkasaAge > 1.4f)
                {
                    DShot(64, "attack0.png");
                }

                if (sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActAttack1 && SkasaAge > 1.5f)
                {
                    DShot(128, "attack1.png");
                }

                if (sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActNeutralize && SkasaAge > .5f)
                {
                    DShot(1 << 26, "neutralize.png");
                }

                if (sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActLast && SkasaAge > .8f)
                {
                    DShot(256, "last.png");
                }

                if (sim.InDragonBossRoom && dead && sim.DragonBackDoor != 0 && DragonRules.Px(sim.CurrentDragonGeo, me.Position).x < 420)
                {
                    DShot(1 << 20, "walkout-door.png");
                }

                if (dead && sim.BakalSubRoom < sim.CurrentDragonBossRoom && sim.BakalFadeAlpha <= 0)
                {
                    DShot(1 << 21, "walkback-room" + sim.BakalSubRoom + ".png");
                }

                if (dead && sim.DragonDeathTick >= 0)
                {
                    int dt = sim.TickIndex - sim.DragonDeathTick;

                    if (dt >= 60 && dt < 120)
                    {
                        DShot(32768, "kill-1s.png");
                    }

                    if (dt >= 210 && dt < 235)
                    {
                        DShot(65536, "kill-3.5s.png");
                    }

                    if (dt >= 270 && dt < 300)
                    {
                        DShot(131072, "kill-4.5s.png");
                    }
                }
            }

            if (sim.BakalBossHere && !sim.IntroActive && !sim.PhaseTransitionActive)
            {
                if (bakalQaBakalSince < 0)
                {
                    bakalQaBakalSince = now;
                }
                else if (now - bakalQaBakalSince > 2f)
                {
                    Shot(512, "bakal-original-bg.png");
                }
            }
            else
            {
                bakalQaBakalSince = -1;
            }

            if (sim.BakalBossHere && sim.PhaseTwoBattlefieldActive && !sim.PhaseTransitionActive)
            {
                Shot(1024, "bakal-original-bg-p2.png");
            }

            if (sim.BakalBossHere && sim.BakalHpLocked)
            {
                Shot(2048, "bakal-hp-lock.png");
            }

            if (sim.BakalBossHere && !sim.IntroActive && me.Hp > 0 && me.Cooldowns[(int)SkillId.Dash] <= 0 && (bakalQaShots & 512) != 0)
            {
                Shot(4096, "bakal-dodge-ready.png");
            }

            if (sim.BakalBossHere && me.Cooldowns[(int)SkillId.Dash] > .8f)
            {
                Shot(8192, "bakal-dodge-cooling.png");
            }

            if ((sim.BakalDamageActive || sim.BakalInvincibleActive || sim.BakalImmuneActive)
                && (sim.BakalBossHere || sim.InDragonBossRoom))
            {
                Shot(16384, "bakal-buff-active.png");
            }
        }

        // ---------------- notices (alert_message_monster plate + original strings) ----------------
        void DrawBakalRouteNotices()
        {
            if (sim == null || sim.IsNabel || sim.IsErgon)
            {
                return;
            }

            LoadBakalSkasaArt();
            BakalQaCaptures();
            HismarGaugeQaCaptures();
            DrawDragonIncoming(); // round 11: the dragons' original Incoming (RaidDemoApp.BakalDragonFx.cs)
            BakalView.DrawHismarRcHud(); // round 22: RoarCenter notice / dialogs / casting + pattern gauges (RaidDemoApp.BakalRound22Hismar.cs)
            BakalView.DrawHismarR23Hud(); // round 23: the Roar's 주베닐 hint dialog (RaidDemoApp.BakalRound23Hismar.cs)
            BakalView.DrawSkasaMazeHud(); // 2026-12-09 restore round 7: TARGET CASTING <7::Skasa_breath>, notices, Sara's hint
            BakalView.DrawSpzMainHud(); // 2026-12-09 restore round 8: TARGET CASTING <7::Sparazzi_Raid_Main_Pattern>, count, notices, Rosa's hints
                                          // the kill plate follows the confirmed death tick (the event window is only 1.6 s): 4 s, in the room of the dragon that died
            if (sim.InDragon && sim.CurrentDragonDead && sim.DragonDeathTick >= 0 && sim.TickIndex - sim.DragonDeathTick < 240)
            {
                DrawSkasaKillPlate((sim.TickIndex - sim.DragonDeathTick) / 60f);
            }
            // phase 4.9 follow-up 5: the BakalBuffUse / BakalCampReturn lines (original strings Briefing_Msg_07 / _11) are the uGUI bakalMsgNoti notice
            //  (RaidDemoApp.UiBakal.cs); the self-made BakalHpLock line is removed (the original lock marker on the boss bar stays)
        }
        // the kill texts (String 7 Bakal_<Dragon>Die / Bakal_<Dragon>DieMsg, String 8 NPC lines: Bakal_SaraDieSkasa / Bakal_JuvenilDieHisma /
        //  Bakal_RosaDieSparazzi) on the alert_message_monster plate; the buff grant line "파티가 [%s] 처치! [A], [B] 버프가 보급됩니다!"
        static readonly string[] DragonDieMsg = { "영원한 한기가 바칼님을 지키리니...", "포효로 남아 폭룡왕을 도우리라!", "죽음의 기운이 정전을 보좌하리라." };
        static readonly string[] DragonDieNpc =
        {
            "스카사가 쓰러졌어요.\n이것으로 한기가 한풀 꺾이겠군요.  - 사라 웨인",
            "히스마를 쓰러뜨렸군!\n이것으로 전력을 다듬을 수 있겠어.  - 주베닐",
            "스피라찌를 봉인했습니다. 잘하셨어요.\n독기가 사라졌으니 한숨 돌릴 수 있겠습니다.  - 로자 유르겐"
        };

        void DrawSkasaKillPlate(float age)
        {
            int d = Mathf.Clamp(sim.BakalDragon, 0, 2);
            var plate = new Rect(461, 170, 359, 127);
            float a = Mathf.Clamp01((4f - age) * 2);
            BkbPart("bk_alert", 1, new Vector2(plate.x, plate.y), 1, new Color(1, 1, 1, a));
            Label(
                new Rect(plate.x, plate.y + 14, plate.width, 30),
                DragonRules.DieText[d],
                22,
                new Color(1, .92f, .4f, a),
                true,
                TextAnchor.MiddleCenter);
            Label(
                new Rect(plate.x, plate.y + 48, plate.width, 20),
                DragonDieMsg[d],
                13,
                new Color(.85f, .9f, 1f, a),
                false,
                TextAnchor.MiddleCenter);
            Label(
                new Rect(plate.x, plate.y + 72, plate.width, 40),
                DragonDieNpc[d],
                11,
                new Color(.8f, .8f, .8f, a),
                false,
                TextAnchor.MiddleCenter);
            int ga = sim.BakalBuffGrantA, gb = sim.BakalBuffGrantB;

            if (ga >= 0 && gb >= 0)
            {
                Label(
                    new Rect(plate.x - 60, plate.y + 132, plate.width + 120, 44),
                    "파티가 [" + DragonRules.Names[d] + "] 처치!\n[" + BakalBuffRules.Names[Mathf.Clamp(
                        ga,
                        0,
                        4)] + "], [" + BakalBuffRules.Names[Mathf.Clamp(gb, 0, 4)] + "] 버프가 보급됩니다!",
                    16,
                    new Color(1, .95f, .7f, a),
                    true,
                    TextAnchor.MiddleCenter);
            }
        }

        // HP lock marker on the boss bar (the board's own lock art, Nav 47 + 48, at the lock share of the gauge)
        void DrawBakalLockOnBossBar()
        {
            if (sim == null || !sim.BakalBossHere || sim.BakalLockGrade <= 0)
            {
                return;
            }

            LoadBakalSkasaArt();
            var fill = HudBossFillFrame;
            float x = fill.x + fill.width * sim.BakalLockFraction, k = fill.height / 30f; // phase 4.9: on the uGUI boss.xui hp_bar
            BkbPart("bk_nav", 47, new Vector2(x - 10 * k, fill.y + 5 * k), 2f * k, Color.white);
            BkbPart("bk_nav", 48, new Vector2(x - 4 * k, fill.y + 3 * k), 2f * k, Color.white);
            // phase 4.9: the self-made "체력 잠금" caption is removed (no original text; the original lock marker stays)
        }

        // ---------------- Tab emergency dodge state (user 2026-11-20: shown where the Nabel parry charges are) ----------------
        //  No original Bakal emergency-dodge UI exists in the raid data (the Tab dodge is this project's move: SkillId.Dash, 1.6 s cooldown, one
        //  use). Shown with the guard HUD's original slot ring / recharge sweep (GuardGaugeHud) in its first slot, plus the raid TimeSmall digits.
        //  Phase 4.9 follow-up 5: with the uGUI HUD this ring is uGUI (RaidDemoApp.UiBakal.cs UpdateUhBakalDodge); this IMGUI version is only the
        //  legacy HUD's fallback (RaidDemoApp.OriginalCombatArt.cs, when the uGUI HUD is not built), like DrawNabelGuardHud next to it.
        void DrawBakalDodgeHud(PlayerState local)
        {
            if (sim == null || sim.IsNabel || local == null)
            {
                return;
            }

            if (!guardHudLoaded)
            {
                guardHudLoaded = true;
                var t = Resources.Load<TextAsset>("GuardGaugeHud/manifest");

                if (t != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(t.text).effects)
                    {
                        fx[e.id] = e;
                    }
                }
            }

            LoadRaidBuffArt();
            var orb = HudOrbCentre;
            float R = HudOrbRadius;
            var at = orb + new Vector2(-1.84f, -.34f) * R;
            float slotScale = .73f * R / 34f; // phase 4.9: around the uGUI HP orb
            float left = Mathf.Max(0, local.Cooldowns[(int)SkillId.Dash]);
            const float total = 1.6f;
            HudPart("gh_slot", 0, at, 30, 30, slotScale, Color.white);
            float progress = left <= 0 ? 1f : 1f - Mathf.Clamp01(left / total);
            HudPart(
                "gh_sweep",
                Mathf.Clamp(Mathf.RoundToInt(progress * 32), 0, 32),
                at,
                30,
                30,
                slotScale,
                left <= 0 ? new Color32(222, 72, 251, 255) : new Color32(222, 72, 251, 150));

            if (left > 0)
            {
                RbDigitsCentre(Mathf.CeilToInt(left), at + new Vector2(0, -4), Color.white);
            }
        }
    }
}
