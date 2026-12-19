using ProjectDawn.View;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v72 Bakal mob dungeon (server: RaidSimulation.BakalPrelude). Two rooms of the raid's own dragon soldiers / drakes,
    // then the party leader's "입장하시겠습니까?" confirm and a dungeon-to-dungeon move into the Bakal dungeon.
    public sealed partial class RaidDemoApp
    {
        bool bakalEnterPressed;
        float bakalQaEnterAt = -1;
        string bakalPreludeLogKey;
        int bakalSwipeRoom = -1;
        float bakalSwipeAt = -10;

        // Room backdrop: the raid's own 왕의 길 map for this room (Tools/ComposeBakalRaidMap.py, native map scale).
        // Phase 4.5: the map picture is a GameObject (dungeon map "bakal-<id>"); nothing is drawn above it here.
        bool DrawBakalPreludeFloor(FloorPick pick)
        {
            return pick.Kind == FloorKind.BakalPrelude;
        }

        // DNF room move: the screen swipes to black and back as the party arrives in the next room.
        void DrawBakalRoomSwipe()
        {
            if (sim == null || !sim.BakalPrelude)
            {
                return;
            }

            if (bakalSwipeRoom != sim.BakalPreludeRoom)
            {
                if (bakalSwipeRoom >= 0)
                {
                    bakalSwipeAt = Time.unscaledTime;
                }

                bakalSwipeRoom = sim.BakalPreludeRoom;
            }

            float t = (Time.unscaledTime - bakalSwipeAt) / .55f;

            if (t < 0 || t > 1)
            {
                return;
            }

            float edge = Mathf.SmoothStep(0, 1, t) * 1480 - 100; // black panel slides out to the right, soft leading edge
            Fill(new Rect(edge, 0, 1380, 720), Color.black);

            for (int i = 0; i < 10; i++)
            {
                Fill(new Rect(edge - 100 + i * 10, 0, 10, 720), new Color(0, 0, 0, i / 10f));
            }
        }
        bool LocalIsBakalLeader => sim != null && net != null && net.LocalPlayerId == sim.BakalPartyLeader;
        // Intro time measured from the Bakal dungeon entry (0 without the prelude).
        float BakalIntroSeconds => (sim.TickIndex - sim.EncounterIntroStartTick) / 60f;

        PlayerCommand ApplyBakalGateCommand(PlayerCommand cmd)
        {
            if (sim == null || sim.IsNabel)
            {
                return cmd;
            }

            string key = sim.BakalPrelude + "/" + sim.BakalPreludeRoom + "/" + sim.BakalGateOpen + "/" + sim.BakalDungeonMoveTick;

            if (key != bakalPreludeLogKey)
            {
                bakalPreludeLogKey = key;
                Debug.Log("[BAKAL_PRELUDE] prelude/room/gate/move=" + key + " tick=" + sim.TickIndex + " leader=" + sim.BakalPartyLeader + " local=" + (net != null
                    ? net.LocalPlayerId
                    : -1));
            }

            if (!sim.BakalPrelude || !sim.BakalGateOpen || sim.BakalDungeonMoveTick >= 0 || sim.BakalRouteEnabled)
            {
                bakalQaEnterAt = -1;
                return cmd;
            } // 2026-11-20: with the route the board sends the destination
              // QA/recording: the auto leader confirms after the prompt has been on screen for ~3 s.
            if (net.IsDawn && dawnAuto && LocalIsBakalLeader)
            {
                if (bakalQaEnterAt < 0)
                {
                    bakalQaEnterAt = Time.unscaledTime + 3f;
                }
                else if (Time.unscaledTime >= bakalQaEnterAt)
                {
                    bakalEnterPressed = true;
                }
            }

            if (bakalEnterPressed && LocalIsBakalLeader)
            {
                cmd.BakalEnter = true;
            }

            bakalEnterPressed = false;
            return cmd;
        }

        static string BakalMobArt(int v) => v == RaidSimulation.MobDrake
            ? "drake"
            : v == RaidSimulation.MobDrakeSoldier ? "drakesoldier" : v == RaidSimulation.MobDrakeRider ? "drakerider" : "dragonsoldier";

        static float BakalMobScale(int v) => v == RaidSimulation.MobDragonSoldierBoss
            ? 1.05f
            : v == RaidSimulation.MobDragonSoldier ? .72f : v == RaidSimulation.MobDrakeSoldier ? 1.18f : .85f;

        static bool IsBakalMob(int v) => v >= 20;

        void DrawBakalMob(NabelObjective o, string anim, float age, Color tint)
        {
            var at = ScreenPoint(o.Position);
            bool elite = RaidSimulation.NabelMobElite(o.Variant);
            float w = elite ? 120 : 70, up = Mathf.Max(
                0,
                o.StartHeight), sh = 1f / (1f + up / 120f); // v101: lifted by its height, the shadow stays
            TintTexture(ring, new Rect(at.x - w * sh * .5f, at.y - w * sh * .15f, w * sh, w * sh * .3f), new Color(0, 0, 0, .4f * tint.a));
            string id = "corridor_" + BakalMobArt(o.Variant) + "_" + anim;
            float clip = anim == "down" ? MobHoldLast(id, age) : age;
            var body = at - new Vector2(MobShake(o.Variant), up);
            DrawEffect(
                id,
                clip,
                body,
                BakalMobScale(o.Variant),
                o.Direction < 0 ? 1 : -1,
                tint,
                anim != "down"); // hit loops for the whole stun (a 1-frame clip would otherwise end and vanish)
            DrawMobWhiteLayer(
                id,
                clip,
                body,
                BakalMobScale(o.Variant),
                o.Direction < 0 ? 1 : -1,
                MobWhiteLayer(o.Variant) * tint.a,
                anim != "down"); // v104 source layer effect
            DrawMobFreeze(o, body, 1.15f); // 2026-11-21 freeze (RaidDemoApp.ElementStatus.cs)
            DrawMobConfuse(o, body); // 2026-12-10 CONFUSE from 드랍 더 비트 VP2 (RaidDemoApp.MuseVp.cs)
        }

        // World pass: mobs (with HP bars) and the fallen, drawn on the Bakal side-room floor before the players.
        void DrawBakalPreludeWorld()
        {
            if (sim == null || !sim.BakalPrelude)
            {
                return;
            }

            LoadCorridorArt();

            foreach (var o in sim.NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.CorridorMob && IsBakalMob(o.Variant))
                .OrderByDescending(o => o.Position.y))
            {
                if (!o.Active)
                {
                    if (o.State != 9)
                    {
                        continue;
                    }

                    float dead = (PresentationVisualTick - o.StateStartTick) / 60f;
                    bool flying = o.StartHeight > 0;

                    if (dead > .7f && !flying)
                    {
                        continue; // v101: a thrown body stays until it lands
                    }

                    {
                        float pa;
                        bool pr = PredictedMobHit(o.Id, out pa);
                        MobHitClock(o, pr, pa);
                    } // v104: the killing blow shakes and flashes the body too
                    DrawBakalMob(o, flying ? "hit" : "down", dead, new Color(1, 1, 1, flying ? 1 : Mathf.Clamp01(1.4f - dead * 2f)));
                    continue;
                }

                var at = ScreenPoint(o.Position);
                bool swing = o.State == 1;
                float stateAge = (PresentationVisualTick - o.StateStartTick) / 60f;
                var hitEv = MobHitEvent(o.Id);

                if (hitEv != null && hitEv.Age >= .18f)
                {
                    hitEv = null;
                }

                bool hit = hitEv != null; // v108: cached per frame
                var near = NearestAlive(o.Position);
                bool walking = near != null
                    && ((Vector2)near.Position - (Vector2)o.Position).magnitude > RaidSimulation.NabelMobReach(o.Variant) * .9f;
                float preAge;
                bool pre = PredictedMobHit(o.Id, out preAge);
                bool stunned = o.State == 2 || pre;

                if (stunned)
                {
                    hit = true; // v72 hit stun (server state), v73 own hits pre-shown
                }

                bool thrown = o.State == RaidSimulation.MobAir || o.State == RaidSimulation.MobLying; // v101 launched / on the floor
                string anim = MobReactAnim(o, swing ? "attack" : hit ? "hit" : walking ? "walk" : "idle");
                // One-shot clips play from their own start (hit from the hit event), so a struck mob never drops out of view.
                MobHitClock(o, pre, preAge); // v104: the flash is the source white layer (DrawBakalMob), no hand-made tint
                DrawBakalMob(
                    o,
                    anim,
                    thrown || swing ? stateAge : hit ? (pre ? preAge : o.State == 2 ? stateAge : hitEv.Age) : sim.Elapsed + o.Id * .37f,
                    swing ? new Color(1, .8f, .8f) : Color.white);
                mobHitAgeNow = 99;
                bool elite = RaidSimulation.NabelMobElite(o.Variant);
                float hp = SmoothHp(
                    1000 + o.Id,
                    Mathf.Clamp01(o.Hp / Mathf.Max(1, o.MaxHp))),
                    bw = elite ? 120 : 56,
                    top = elite ? 250 : 165;
                Fill(new Rect(at.x - bw * .5f, at.y - top, bw, elite ? 7 : 5), Color.black);
                Fill(new Rect(at.x - bw * .5f, at.y - top, bw * hp, elite ? 7 : 5), new Color(.95f, .3f, .25f));

                if (elite)
                {
                    Label(
                        new Rect(at.x - 110, at.y - top - 24, 220, 22),
                        "정예 용병사",
                        15,
                        new Color(1, .75f, .55f),
                        true,
                        TextAnchor.MiddleCenter);
                }

                if (swing && stateAge < .5f)
                {
                    Label(new Rect(at.x - 20, at.y - top - 50, 40, 24), "!", 22, new Color(1, .4f, .3f), true, TextAnchor.MiddleCenter);
                }
            }

            // The door to the next room opens once the room is cleared: the original blue pathgate (gatedown circle +
            // gateup light pillar) with the orange pathcontrol arrow above it (user reference).
            if (sim.BakalPreludeRoomCleared && !sim.BakalGateOpen && sim.BakalPreludeRoom < RaidSimulation.BakalPreludeMobs.Length - 1)
            {
                LoadRoomGateArt();
                var door = ScreenPoint(new Vector2(8.75f, 0));
                float t = Time.unscaledTime;

                if (gateCircle != null)
                {
                    GateFrame(gateCircle, Mathf.FloorToInt(t * 20) % 29, door, 1.25f, true);
                }

                if (gatePillar != null)
                {
                    GateFrame(gatePillar, Mathf.FloorToInt(t * 20) % 29, door + new Vector2(0, 6), 1.2f, false);
                }

                if (gateArrow != null)
                {
                    GateFrame(gateArrow, 13, door + new Vector2(0, -205 + Mathf.Sin(t * 6) * 6), 1.4f, false);
                }
                // phase 4.9 follow-up 5: the self-made "inside / needed" count under the gate is removed
            }

            BakalView.DrawBakalRoadSideDoors(); // round 19 walking routes (RaidDemoApp.BakalRound19.cs)
        }

        // HUD. phase 4.9 follow-up 5: the self-made camp / road captions ("작전 주둔지", "오른쪽 끝으로 이동하면 왕의 길 (n/m)", "상황판(N) 또는
        //  오른쪽 끝 -> ...", "왕의 길 n / m", "바칼 레이드 · 잡몹 던전", "잔당 처치 n / m", "잠시 후 파티 전원이 ...") and the self-made entry dialog
        //  (dead since the route: BakalRouteEnabled is always on with the prelude) are removed -- no original strings. The original gate countdown
        //  digits stay (camp and road), and so does the black fade of the dungeon move.
        void DrawBakalPreludeHud()
        {
            if (sim == null || sim.IsNabel || (!sim.BakalPrelude && !sim.BakalDungeonMoving))
            {
                return;
            }

            if (sim.BakalDungeonMoveTick >= 0)
            {
                DrawBakalDungeonMove();
                return;
            }

            int secs = sim.BakalDoorSecondsLeft;

            if (secs > 0)
            { // DNF: 3+ in the gate -> 5 4 3 2 1 then the whole party moves
                float frac = ((sim.BakalDoorCountdownStartTick + RaidSimulation.BakalDoorCountdownTicks - sim.TickIndex) % 60) / 60f;
                LoadRoomGateArt();

                if (gateDigit != null)
                {
                    GateFrame(
                        gateDigit,
                        Mathf.Clamp(secs, 0, 9),
                        new Vector2(640, 300),
                        1.1f + .35f * frac,
                        true,
                        new Color(1, 1, 1, .55f + .45f * frac));
                }
            }
        }

        void DrawBakalDungeonMove()
        {
            float age = (sim.TickIndex - sim.BakalDungeonMoveTick) / 60f, total = RaidSimulation.BakalDungeonMoveTicks / 60f;
            float alpha = Mathf.Clamp01(age / .45f) * Mathf.Clamp01((total + .4f - age) / .4f);
            Fill(
                new Rect(0, 0, 1280, 720),
                new Color(0, 0, 0, alpha)); // phase 4.9 follow-up 5: the self-made destination line and bar are removed
        }

        // ---- mob feedback (user): damage numbers, and the common monster HP bar with the original portrait ----
        void DrawMobDamage(CombatEvent ev)
        {
            var copy = new CombatEvent
            {
                Kind = "Damage",
                Position = ev.Position + new ProjectDawn.Combat.RaidVector(0, .05f),
                Value = ev.Value,
                Age = ev.Age,
                TargetId = -1,
                SourceId = ev.TargetId,
                RoomId = ev.RoomId
            };
            var at = ScreenPoint(copy.Position);

            if (DrawOriginalDamage(copy, at))
            {
                return;
            }

            Label(
                new Rect(at.x - 65 + Mathf.Sin(ev.Value) * 22, at.y - 150 - ev.Age * 52, 130, 42),
                Mathf.RoundToInt(ev.Value).ToString(),
                ev.Value >= 500 ? 30 : 23,
                new Color(1, .9f, .57f, 1 - ev.Age),
                true,
                TextAnchor.MiddleCenter);
        }

        static string BakalMobName(int v) => v == RaidSimulation.MobDragonSoldierBoss
            ? "정예 용병사"
            : v == RaidSimulation.MobDragonSoldier
                ? "용병사"
                : v == RaidSimulation.MobDrake ? "드레이크" : v == RaidSimulation.MobDrakeSoldier ? "드레이크 병사" : "드레이크 라이더";

        // Source [face image] Monster/monsterFace.img indices from each .mob (dragon_soldier 2186, drake 2187, drake_rider/soldier 2188).
        static int BakalMobFace(int v) => v == RaidSimulation.MobDragonSoldier || v == RaidSimulation.MobDragonSoldierBoss
            ? 2186
            : v == RaidSimulation.MobDrake ? 2187 : 2188;
        readonly System.Collections.Generic.Dictionary<int, Texture2D> bakalFaces = new System.Collections.Generic.Dictionary<int, Texture2D>();
        int bakalHudMobId = -1;
        float bakalHudTrail = 1, bakalHudHoldUntil;

        NabelObjective BakalHudTarget()
        {
            int local = net != null ? net.LocalPlayerId : 0;
            var mine = sim.Events.Where(e => e.Kind == "NabelMobHit" && e.TargetId == local && e.Age < .3f)
                .OrderBy(e => e.Age)
                .FirstOrDefault();
            var mobs = sim.NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.CorridorMob).ToList();

            if (mine != null)
            {
                var hitMob = mobs.OrderBy(o => ((Vector2)o.Position - (Vector2)mine.Position).sqrMagnitude).FirstOrDefault();

                if (hitMob != null && hitMob.Id != bakalHudMobId)
                {
                    bakalHudMobId = hitMob.Id;
                    bakalHudTrail = Mathf.Clamp01(hitMob.Hp / Mathf.Max(1, hitMob.MaxHp));
                }
            }

            var current = mobs.FirstOrDefault(o => o.Id == bakalHudMobId);

            if (current != null && (current.Active || Time.unscaledTime < bakalHudHoldUntil))
            {
                if (current.Active)
                {
                    bakalHudHoldUntil = Time.unscaledTime + 1.5f;
                }

                return current;
            }

            var me = sim.Players.FirstOrDefault(p => p.Id == local);

            if (me == null)
            {
                return null;
            }

            var near = mobs.Where(o => o.Active).OrderBy(o => ((Vector2)o.Position - (Vector2)me.Position).sqrMagnitude).FirstOrDefault();

            if (near != null && near.Id != bakalHudMobId)
            {
                bakalHudMobId = near.Id;
                bakalHudTrail = Mathf.Clamp01(near.Hp / Mathf.Max(1, near.MaxHp));
                bakalHudHoldUntil = Time.unscaledTime + 1.5f;
            }

            return near;
        }

        void DrawBakalMobHealth()
        {
            var o = BakalHudTarget();

            if (o == null)
            {
                return;
            }

            Rect frame = new Rect(16, 79, 801, 97.5f), fill = new Rect(80.5f, 110.5f, 733.5f, 30);
            Fill(new Rect(75, 78, 725, 30), new Color(.035f, .025f, .025f, .96f));
            OriginalHud("bossRaidFrame", frame);
            OriginalHud("bossRaidEmpty", fill);
            float ratio = SmoothHp(1000 + o.Id, o.Active ? Mathf.Clamp01(o.Hp / Mathf.Max(1, o.MaxHp)) : 0);
            bakalHudTrail = Mathf.MoveTowards(Mathf.Max(bakalHudTrail, ratio), ratio, Time.unscaledDeltaTime * .8f);
            OriginalFill("bossRaidWhite", fill, Mathf.Max(ratio, bakalHudTrail), Color.white);
            OriginalFill("bossRaidRed", fill, ratio, Color.white);

            if (ratio > 0 && ratio < bakalHudTrail - .001f)
            {
                OriginalHud("bossHitGlint", new Rect(fill.x + fill.width * ratio - 4.5f, fill.y - 3, 9, 36), new Color(1, 1, 1, .65f));
            }

            int face = BakalMobFace(o.Variant);
            Texture2D tex;

            if (!bakalFaces.TryGetValue(face, out tex))
            {
                tex = DnfRaidDemo.RaidDemoApp.LoadContentTexture("BakalRaidMaps/face_" + face);

                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                }

                bakalFaces[face] = tex;
            }

            if (tex != null)
            {
                GUI.color = Color.white;
                WorldDraw.DrawTexture(new Rect(33, 104, 44, 44), tex);
            }

            bool elite = RaidSimulation.NabelMobElite(o.Variant);
            Label(
                new Rect(84, 80, 460, 25),
                (elite ? "[정예] " : "") + BakalMobName(o.Variant) + "   ·   Lv.140",
                18,
                elite ? new Color(1, .75f, .45f) : new Color(1, .9f, .7f),
                true);
            Label(new Rect(640, 80, 150, 25), (ratio * 100).ToString("0.0") + "%", 20, Color.white, true, TextAnchor.MiddleRight);
            Label(
                new Rect(84, 113, 600, 22),
                DnfStats.ScaledDamage(o.Active ? o.Hp : 0).ToString("N0") + " / " + DnfStats.ScaledDamage(o.MaxHp).ToString("N0"),
                13,
                new Color(1, 1, 1, .92f),
                true);
            Label(new Rect(24, 168, 850, 25), sim.Boss.PatternName, 14, gold);
        }

        // Black fade for every room / dungeon move (sim-timed, so all clients fade together).
        void DrawBakalFade()
        {
            if (sim == null || sim.IsNabel)
            {
                return;
            }

            float a = sim.BakalFadeAlpha;

            if (a <= 0)
            {
                return;
            }

            Fill(new Rect(-20, -20, 1320, 760), new Color(0, 0, 0, a));
        }
        // ---- original room gate / countdown art (Tools/ImportRoomGateArt.py) ----
        Sheet gatePillar, gateCircle, gateArrow, gateDigit;
        bool gateArtLoaded;

        void LoadRoomGateArt()
        {
            if (gateArtLoaded)
            {
                return;
            }

            gateArtLoaded = true;
            var doc = Resources.Load<TextAsset>("RoomGate/manifest");

            if (doc == null)
            {
                return;
            }

            foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
            {
                var sh = GetSheet(e.resource, e.width, e.height, e.frames);

                if (e.id == "gate_pillar")
                {
                    gatePillar = sh;
                }
                else if (e.id == "gate_circle")
                {
                    gateCircle = sh;
                }
                else if (e.id == "gate_arrow")
                {
                    gateArrow = sh;
                }
                else if (e.id == "gate_digit")
                {
                    gateDigit = sh;
                }
            }
        }

        // Draw a source frame bottom-centred on 'at' (centred when 'centre').
        void GateFrame(Sheet sheet, int frame, Vector2 at, float scale, bool centre, Color? tint = null)
        {
            int row;

            if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(frame, out row))
            {
                return;
            }

            float w = sheet.Rows[row + 3] * scale, h = sheet.Rows[row + 4] * scale;
            DrawRow(sheet, row, new Vector2(at.x - w * .5f, centre ? at.y - h * .5f : at.y - h), 0, 0, scale, tint ?? Color.white);
        }
    }
}
