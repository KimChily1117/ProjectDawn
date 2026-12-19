using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-20 raid buff window (backtick + 1..5), the relief drone and the nightmare monster -- client side of RaidSimulation.RaidBuffs.cs.
    //  Art / sound: Tools/ImportNabelRaidBuff.py (Resources/NabelRaidBuff, NabelAudio/Sfx/nabel_buff_*), original resources only.
    //  Layout (contents/2025/artificialgodraid/ui/artificialgodraidmainboardwindow.xui, miniboard at (-20, 0) of the 800 x 600 window):
    //   top_frame (613, -2) Navigation.img 0; buffBtn_0..4 at top_frame + (66 / 90 / 114 / 137 / 162, 43), 19 x 19, PartyBuff.img
    //   0 / 4 / 2 / 3 / 1 (disabled 5 / 9 / 7 / 8 / 6); num_shortcut (-1, 13) Small_Stroke_White 1..5; num_count (14, -1) TimeSmall;
    //   cool_time_gauge (-2, -2) 23 x 23 Navigation.img Max 11 / Over 60 (its FreeGauge mask is not imported: drawn as a vertical fill);
    //   buff_txt (50, 67) 147 x 11 colour 114 126 141; tooltip bufftooltip.xui Tooltip.img 0 (252 x 74), title (32, 8) 16 pt
    //   161 246 252, detail (4, 39). Shown at the board's own scale 1.2 with its origin (160, 0) (RaidDemoApp.NabelBoard.cs).
    //  Active buff icons: Interface/status_icon.img 469 Interfere / 470 AddDamage / 471 Invincible (the drone's +65 % shares AddDamage's
    //   buff_add_damage object, so it shows 470 too; the prototype T20 icon CONTENT ICON 244 is 미확인).
    //  2026-12-07 (user): only a party leader may press them (RaidSimulation.IsPartyLeader); the others see the disabled art, no message.
    //  Data reads only fields DawnRaidTransport copies (RaidBuff*, Relief*, EldirObjects, NabelObjectives, NabelRetreat*).
    public sealed partial class RaidDemoApp
    {
        int raidBuffPressed;
        float raidBuffQaAt;
        bool raidBuffArtLoaded;
        int raidBuffHover = -1;
        static readonly int[] RaidBuffBtnX = { 66, 90, 114, 137, 162 };
        static readonly int[] RaidBuffIcon = { 0, 4, 2, 3, 1 };
        static readonly string[] RaidBuffGrantText =
        {
            "네임드 처치 보상 · " + RaidBuffRules.Names[0] + " +1",
            "네임드 처치 보상 · " + RaidBuffRules.Names[1] + " +1",
            "네임드 처치 보상 · " + RaidBuffRules.Names[2] + " +1",
            "네임드 처치 보상 · " + RaidBuffRules.Names[3] + " +1",
            "네임드 처치 보상 · " + RaidBuffRules.Names[4] + " +1"
        };
        bool RaidBuffModifierHeld => Input.GetKey(KeyCode.BackQuote);

        void LoadRaidBuffArt()
        {
            if (raidBuffArtLoaded)
            {
                return;
            }

            raidBuffArtLoaded = true;
            var doc = Resources.Load<TextAsset>("NabelRaidBuff/manifest");

            if (doc != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }
        }

        // input sampling (called with the other gameplay keys): backtick held + 1..5
        void LatchRaidBuffKeys()
        {
            if (sim == null || !sim.IsNabel || !RaidBuffModifierHeld)
            {
                return;
            }

            for (int n = 1; n <= 5; n++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n))
                {
                    raidBuffPressed = n;
                }
            }
        }
        static readonly bool QaDummySeat = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_DUMMY") == "1";

        PlayerCommand ApplyRaidBuffCommand(PlayerCommand cmd)
        {
            if (sim == null || !sim.IsNabel)
            {
                raidBuffPressed = 0;
                return cmd;
            }

            // QA bots (--dawn-auto, host slot only): use what the data allows when it helps -- 수호자의 염원 / 안개신의 보호 in a boss fight,
            //  조력자의 지원 when revives are missing, 구원의 손길 in a retreat stay. Ordinary inputs, the server validates.
            if (net.IsDawn && dawnAuto && sim.IsPartyLeader(net.LocalPlayerId) && Time.unscaledTime >= raidBuffQaAt && raidBuffPressed == 0)
            {
                bool boss = !sim.NabelCorridor && !sim.NabelInCamp && sim.Boss.Hp > 0 && sim.Mode == EncounterMode.Fighting;
                int pick = -1;

                if (QaRaidShield
                    && boss
                    && sim.RaidBuffUsable(RaidBuffRules.Invincible)
                    && !sim.RaidBuffInvincibleActive
                    && sim.RaidBuffInvincibleUntilTick <= 0)
                {
                    pick = RaidBuffRules.Invincible; // 2026-12-06 QA only (--qa-raid-shield): the shield first, once
                }
                else if (sim.NabelRetreatLocked && QaRetreatAfter <= 0 && sim.RaidBuffUsable(RaidBuffRules.ClearNightmare))
                {
                    pick = RaidBuffRules.ClearNightmare;
                }
                else if (sim.ReviveCharges < RaidBuffRules.RestoreReviveCharges && sim.RaidBuffUsable(RaidBuffRules.Restore))
                {
                    pick = RaidBuffRules.Restore;
                }
                // 꿈의 간섭 (2026-11-20 project mapping): in a cleared field room the board teleports to the next boss battlefield (RaidDemoApp.NabelBoard.cs)
                // 2026-12-06 12p QA: PROJECT_DAWN_QA_DUMMY=1 (the headless dummy seats of a one-real-client run) never spends the raid-wide 꿈의 간섭 charge
                else if (!QaDummySeat
                    && InterfereQaTargetReady()
                    && !sim.NabelInCamp
                    && sim.NabelCorridor
                    && sim.NabelCanTravel
                    && !sim.NabelGateOpen
                    && !sim.RaidBuffInterfereActive
                    && sim.RaidBuffUsable(RaidBuffRules.Interfere))
                {
                    pick = RaidBuffRules.Interfere;
                }
                else if (boss && sim.RaidBuffUsable(RaidBuffRules.AddDamage) && !sim.RaidBuffDamageActive && !sim.ReliefBuffActive)
                {
                    pick = RaidBuffRules.AddDamage;
                }
                else if (boss
                    && sim.NabelMajorMechanicActive
                    && sim.RaidBuffUsable(RaidBuffRules.Invincible)
                    && !sim.RaidBuffInvincibleActive)
                {
                    pick = RaidBuffRules.Invincible;
                }

                if (pick >= 0)
                {
                    raidBuffPressed = pick + 1;
                    raidBuffQaAt = Time.unscaledTime + 3f;
                    Debug.Log("[RAID_BUFF_QA] press=" + (pick + 1) + " tick=" + sim.TickIndex);
                }
            }

            if (!sim.IsPartyLeader(net.LocalPlayerId))
            {
                raidBuffPressed = 0; // 2026-12-07 user rule: party leaders only (the server drops other seats' presses too)
            }

            if (raidBuffPressed > 0)
            {
                cmd.RaidBuff = raidBuffPressed;
            }

            raidBuffPressed = 0;
            return cmd;
        }

        void RbPart(int frame, Vector2 at, float scale, Color tint)
        {
            BkEffect e;

            if (!fx.TryGetValue("rb_parts", out e))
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
        static readonly Color RbTitle = new Color(
            161 / 255f,
            246 / 255f,
            252 / 255f),
            RbText = new Color(114 / 255f, 126 / 255f, 141 / 255f),
            RbDetail = new Color(.62f, .8f, 1f);
        // screen HUD. 2026-11-20 user ("우상단에 붙여주고. 타이머를 게이지랑 숫자로 보여주면 좋을거같아."): the window is anchored to the top-right
        //  corner under the clock / connection line / "B1 아니마" board box (x 1065..1272, y 152..239 at the window's own 1:1 size), and every
        //  timer shows a gauge AND seconds: a button's recharge with the xui's cool_time_gauge images (Navigation.img Over 60 covering the part
        //  still to go; its FreeGauge mask is not imported, so the cover is cut top-down instead of masked) and the remaining seconds in the
        //  xui's num_count digits (TimeSmall.img); an active buff (status_icon 470 / 471) the same pair under the frame. No strings per frame.
        static readonly Vector2 RbTop = new Vector2(1272 - 207, 100); // round 2: one window, in the place of the removed location box
                                                                      // draws a non-negative number right-aligned at "right" with TimeSmall digits (frames 500..509); returns the left edge
        float RbDigits(int value, Vector2 right, Color tint)
        {
            BkEffect e;

            if (!fx.TryGetValue("rb_parts", out e))
            {
                return right.x;
            }

            var sh = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sh.Texture == null)
            {
                return right.x;
            }

            float x = right.x;
            value = Mathf.Max(0, value);

            do
            {
                int d = value % 10;
                value /= 10;
                int row;

                if (sh.ByFrame.TryGetValue(500 + d, out row))
                {
                    float w = sh.Rows[row + 3];
                    x -= w + 1;
                    DrawRow(sh, row, new Vector2(x - sh.Rows[row + 5], right.y - sh.Rows[row + 6]), 0, 0, 1, tint);
                }
            } while (value > 0);

            return x;
        }

        // the same digits centred on x (cooldown seconds over the icon, as the game's quick slots show them)
        void RbDigitsCentre(int value, Vector2 centre, Color tint)
        {
            BkEffect e;

            if (!fx.TryGetValue("rb_parts", out e))
            {
                return;
            }

            var sh = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sh.Texture == null)
            {
                return;
            }

            float w = 0;
            int v = Mathf.Max(0, value);

            do
            {
                int row;

                if (sh.ByFrame.TryGetValue(500 + v % 10, out row))
                {
                    w += sh.Rows[row + 3] + 1;
                }

                v /= 10;
            } while (v > 0);

            RbDigits(value, new Vector2(centre.x + w * .5f, centre.y), tint);
        }

        void RbGauge(Vector2 at, float left01)
        { // the part still to go covered by Over (60), 23 x 23 around a 19 x 19 icon
            if (left01 <= 0)
            {
                return;
            }

            WorldDraw.BeginGroup(new Rect(at.x - 2, at.y - 2, 23, 23 * Mathf.Clamp01(left01)));
            RbPart(60, Vector2.zero, 1, new Color(1, 1, 1, .85f));
            WorldDraw.EndGroup();
        }

        void DrawRaidBuffHud()
        {
            if (sim == null || !sim.IsNabel || sim.Mode != EncounterMode.Fighting)
            {
                return;
            }

            LoadRaidBuffArt();
            var top = RbTop;
            var mouse = Event.current.mousePosition;
            // 2026-12-06 follow-up 2 (task 3): with the uGUI HUD the frame, buttons, timer and minimap are the original miniboard / minimapdungeon
            //  (RaidDemoApp.UiMinimap.cs); this pass keeps the hover tooltip and the grant / use notices
            bool ugui = nmRoot != null;

            if (ugui)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    uhMiniStamp = Time.frameCount;
                }
            }
            else
            {
                RbPart(0, top, 1, Color.white);
                raidBuffHover = -1;
            }

            for (int i = 0; i < RaidBuffRules.Count && !ugui; i++)
            {
                var b = top + new Vector2(RaidBuffBtnX[i], 43);
                int stack = sim.RaidBuffStack(i);
                bool usable = sim.RaidBuffUsableBy(
                    net.LocalPlayerId,
                    i); // 2026-12-07: a non-leader sees every button in its original disabled art
                RbPart(100 + RaidBuffIcon[i] + (usable ? 0 : 5), b, 1, Color.white);
                float left = sim.RaidBuffRechargeLeft(i);
                int until = 0, total = 1;

                // round 3 (user: the time limit takes the window's black strip): a running buff shows its time on its own button -- 꿈의 간섭 on 1,
                //  수호자의 염원 and the relief drone's +65 % (the same buff_add_damage) on 3, 안개신의 보호 on 4 -- gauge + seconds in the buff colour
                if (i == RaidBuffRules.Interfere && sim.RaidBuffInterfereActive)
                {
                    until = sim.RaidBuffInterfereUntilTick;
                    total = RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.Invincible && sim.RaidBuffInvincibleActive)
                {
                    until = sim.RaidBuffInvincibleUntilTick;
                    total = RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.AddDamage && (sim.RaidBuffDamageActive || sim.ReliefBuffActive))
                {
                    bool relief = sim.ReliefBuffActive && sim.ReliefBuffUntilTick >= sim.RaidBuffDamageUntilTick;
                    until = relief ? sim.ReliefBuffUntilTick : sim.RaidBuffDamageUntilTick;
                    total = relief ? ReliefDroneRules.BuffTicks : RaidBuffRules.DurationMs[i] * 60 / 1000;
                }

                if (until > 0)
                {
                    int lt = Mathf.Max(0, until - sim.TickIndex);
                    RbGauge(b, lt / (float)Mathf.Max(1, total));
                    RbDigitsCentre(Mathf.CeilToInt(lt / 60f), b + new Vector2(10, 6), RbTitle);
                }
                else if (left > 0 && stack < RaidBuffRules.MaxStack[i])
                {
                    RbGauge(b, left / RaidBuffRules.RechargeSeconds[i]);
                    RbDigitsCentre(Mathf.CeilToInt(left), b + new Vector2(10, 6), Color.white);
                }

                RbPart(401 + i, b + new Vector2(-1, 13), 1, new Color(173 / 255f, 217 / 255f, 223 / 255f));
                RbPart(500 + Mathf.Clamp(stack, 0, 9), b + new Vector2(14, -1), 1, Color.white);
                var r = new Rect(b.x, b.y, 19, 19);

                if (r.Contains(mouse))
                {
                    raidBuffHover = i;

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        raidBuffPressed = i + 1;
                        Event.current.Use();
                    }
                }
            }

            if (!ugui)
            {
                DrawRaidTimerStrip(top); // round 3: the time limit in the window's black strip
            }

            if (raidBuffHover >= 0)
            {
                int i = raidBuffHover;

                if (!ugui)
                {
                    Label(new Rect(top.x + 50, top.y + 67, 147, 11), RaidBuffRules.Names[i], 9, RbText, false, TextAnchor.MiddleCenter);
                }

                var tp = new Vector2(Mathf.Min(mouse.x - 252, 1280 - 252), Mathf.Min(mouse.y + 18, 800 - 74));

                if (tp.x < 0)
                {
                    tp.x = 0;
                }

                BkEffect e;

                if (fx.TryGetValue("rb_parts", out e))
                {
                    var sh = GetSheet(e.resource, e.width, e.height, e.frames);
                    int row;

                    if (sh.Texture != null && sh.ByFrame.TryGetValue(200, out row))
                    { // Tooltip.img 0 stretched to the xui 252 x 74
                        int[] rr = sh.Rows;
                        var uv = new Rect(
                            rr[row + 1] / (float)sh.Width,
                            1f - (rr[row + 2] + rr[row + 4]) / (float)sh.Height,
                            rr[row + 3] / (float)sh.Width,
                            rr[row + 4] / (float)sh.Height);
                        WorldDraw.DrawTextureWithTexCoords(new Rect(tp.x, tp.y, 252, 74), sh.Texture, uv);
                    }
                }

                Label(new Rect(tp.x + 32, tp.y + 8, 187, 21), RaidBuffRules.Names[i], 16, RbTitle, true);
                Label(new Rect(tp.x + 4, tp.y + 39, 244, 24), RaidBuffRules.Explain[i], 10, RbDetail);
            }

            // a named kill's grant (2026-11-20) and a use: the buff's name / its original notice line, 3 s
            // 2026-12-06 follow-up 5: with the uGUI HUD these lines are the centre notice (noticetextwindow.xui, RaidDemoApp.UiRaidHud.cs)
            for (int k = 0; k < sim.Events.Count; k++)
            {
                var ev = sim.Events[k];

                if (ev.Age > 3f)
                {
                    continue;
                }

                int g = (int)ev.Value;

                if (UrReady)
                {
                    if (ev.Kind == "RaidBuffGrant")
                    {
                        StampUrNotice(g < RaidBuffRules.Count ? RaidBuffGrantText[g] : "네임드 처치 보상 · 파티 회복", null);
                    }
                    else if (ev.Kind == "RaidBuffUse" && g >= 0 && g < RaidBuffRules.Count)
                    {
                        StampUrNotice(RaidBuffRules.Notice[g], null);
                    }

                    continue;
                }

                if (ev.Kind == "RaidBuffGrant")
                {
                    Label(
                        new Rect(340, 300, 600, 26),
                        g < RaidBuffRules.Count ? RaidBuffGrantText[g] : "네임드 처치 보상 · 파티 회복",
                        18,
                        RbTitle,
                        true,
                        TextAnchor.MiddleCenter);
                }
                else if (ev.Kind == "RaidBuffUse" && g >= 0 && g < RaidBuffRules.Count)
                {
                    Label(new Rect(340, 328, 600, 24), RaidBuffRules.Notice[g], 16, RbTitle, true, TextAnchor.MiddleCenter);
                }
            }

            // the nightmare stay (original help text, nabel_help_normal_5)
            if (sim.NabelRetreatLocked
                && sim.NabelObjectives.Exists(o => o.Active
                    && o.Kind == NabelObjectiveKind.CorridorMob
                    && o.Variant == RaidSimulation.MobNightmare))
            {
                if (UrReady)
                {
                    StampUrNotice(null, "우측에 존재하는 몬스터 처치 시 체류 시간이 감소합니다.");
                }
                else
                {
                    Label(
                        new Rect(340, 360, 600, 24),
                        "우측에 존재하는 몬스터 처치 시 체류 시간이 감소합니다.",
                        15,
                        new Color(1, .8f, .6f),
                        true,
                        TextAnchor.MiddleCenter);
                }
            }
        }
        // 2026-11-20 round 2 (user: "남은 시간 20분은 ... 비율로 보여주고 그 안에 숫자로 ... 얼마안남았을땐 빨간색으로 변경(원작 리소스가 있음)", then
        //  "검정이 줄기보단 거기에 푸른빛의 막대가있음"): the raid's own time gauge (timelineinfo_renew.xui / info.xui battle_state_img): the black
        //  blue bar Navigation.img 28 (123 x 7; its frame 29 is the strip itself since round 3) cut to the share of time left, the remain_time digits TimeNum.img
        //  (0-9, 10 = ':') inside; when little time is left the red bar 30 (139 x 7) of the same set.
        //  The switch to red at 180 s left is a project value (the original threshold was not found: 미확인).
        public const float RbTimerRedSeconds = 180f;
        // round 3 (user: "제한시간을 그 광폭게이지 자리 지금 주먹 아이콘이있는곳에 푸른색바로"): the bar lives in top_frame's black strip. The xui has no
        //  control for that strip, so its rect is measured from Navigation.img 0 itself: the black run x 12..167, y 8..22 (156 x 15).
        static readonly Rect RbStrip = new Rect(12, 8, 156, 15);

        void DrawRaidTimerStrip(Vector2 top)
        {
            BkEffect e;

            if (!fx.TryGetValue("rb_parts", out e))
            {
                return;
            }

            var sh = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sh.Texture == null)
            {
                return;
            }

            float left = Mathf.Max(0, sim.TimeLimit - sim.Elapsed), f = sim.TimeLimit > 0 ? Mathf.Clamp01(left / sim.TimeLimit) : 0;
            bool red = left <= RbTimerRedSeconds;
            int br;

            if (!sh.ByFrame.TryGetValue(red ? 830 : 828, out br))
            {
                return;
            }

            int[] rr = sh.Rows;
            var inner = new Rect(top.x + RbStrip.x + 1, top.y + RbStrip.y + 2, RbStrip.width - 2, RbStrip.height - 4);
            var uv = new Rect(
                rr[br + 1] / (float)sh.Width,
                1f - (rr[br + 2] + rr[br + 4]) / (float)sh.Height,
                rr[br + 3] / (float)sh.Width * f,
                rr[br + 4] / (float)sh.Height); // the bar image cut at the share left
            WorldDraw.DrawTextureWithTexCoords(new Rect(inner.x, inner.y, inner.width * f, inner.height), sh.Texture, uv);
            int s = (int)left, m = s / 60;
            s %= 60;
            const float k = 1.4f;
            float w = (4 * 6 + 3) * k, x = inner.x + (inner.width - w) * .5f, y = inner.y + (inner.height - 8 * k) * .5f;
            RbTimerDigit(sh, 850 + m / 10 % 10, ref x, y, k);
            RbTimerDigit(sh, 850 + m % 10, ref x, y, k);
            RbTimerDigit(sh, 860, ref x, y + k, k);
            RbTimerDigit(sh, 850 + s / 10, ref x, y, k);
            RbTimerDigit(sh, 850 + s % 10, ref x, y, k);
        }

        void RbTimerDigit(Sheet sh, int frame, ref float x, float y, float k)
        {
            int row;

            if (!sh.ByFrame.TryGetValue(frame, out row))
            {
                return;
            }

            DrawRow(sh, row, new Vector2(x - sh.Rows[row + 5] * k, y - sh.Rows[row + 6] * k), 0, 0, k, Color.white);
            x += sh.Rows[row + 3] * k;
        }

        // world layer (inside the Nabel camera): relief drone body + the party auras
        void DrawRaidBuffWorld()
        {
            if (sim == null || !sim.IsNabel)
            {
                return;
            }

            LoadRaidBuffArt();
            LoadCorridorArt();
            var list = sim.EldirObjects;

            for (int k = 0; k < list.Count; k++)
            {
                var o = list[k];

                if (o.Kind != NabelObjectiveKind.ReliefDrone || o.RoomId != ViewedRoom)
                {
                    continue;
                }

                float age = (PresentationVisualTick - o.StateStartTick) / 60f;

                if (!o.Active)
                {
                    if (age < .7f)
                    {
                        DrawCorridorSeeker(o, "down", age, new Color(1, 1, 1, Mathf.Clamp01(1.4f - age * 2f)));
                    }

                    continue;
                }

                bool hit = o.State == 2 && age < .18f;
                DrawCorridorSeeker(o, hit ? "hit" : "idle", hit ? age : sim.Elapsed + o.Id * .37f, hit ? MobHitFlash : Color.white);
                // 2026-12-06 follow-up 5: the self-made HP bar + "장기전 구제 드론" caption over the drone are removed (no original)
            }

            bool dmg = sim.ReliefBuffActive || sim.RaidBuffDamageActive;
            int until = Mathf.Max(
                sim.ReliefBuffActive ? sim.ReliefBuffUntilTick : 0,
                sim.RaidBuffDamageActive ? sim.RaidBuffDamageUntilTick : 0);
            int endedAt = Mathf.Max(sim.ReliefBuffUntilTick, sim.RaidBuffDamageUntilTick);
            float sinceEnd = (PresentationVisualTick - endedAt) / 60f;
            using var fxScope = FxSlow(); // 2026-12-03 effect playback rate (EffectPlayback.cs): the auras / shield / helper effects; the drone body above stays at 1x
            for (int k = 0; k < sim.Players.Count; k++)
            {
                var p = sim.Players[k];

                if (p.Departed || p.Hp <= 0 || p.RoomId != ViewedRoom)
                {
                    continue;
                }

                var at = ScreenPoint(p.Position) - new Vector2(0, Mathf.Max(0, p.JumpHeight) * 65);

                if (dmg)
                {
                    float on = (PresentationVisualTick - (until - (sim.ReliefBuffActive
                        ? ReliefDroneRules.BuffTicks
                        : RaidBuffRules.DurationMs[RaidBuffRules.AddDamage] * 60 / 1000))) / 60f;

                    if (on < FxSpan(.8f))
                    {
                        DrawEffect("rb_aura_start", on, at, 1f, p.Facing, Color.white, false);
                    }
                    else
                    {
                        DrawEffect("rb_aura_loop", on, at, 1f, p.Facing, Color.white, true);
                    }
                }
                else if (endedAt > 0 && sinceEnd >= 0 && sinceEnd < FxSpan(.45f))
                {
                    DrawEffect("rb_aura_end", sinceEnd, at, 1f, p.Facing, Color.white, false);
                }

                DrawRaidBuffShield(p);
            }

            for (int k = 0; k < sim.Events.Count; k++)
            {
                var e = sim.Events[k];

                if (e.Kind != "RaidBuffUse" || e.Age > FxSpan(1.6f))
                {
                    continue;
                }

                int i = (int)e.Value;

                if (i == RaidBuffRules.Restore)
                {
                    for (int j = 0; j < sim.Players.Count; j++)
                    {
                        var p = sim.Players[j];

                        if (!p.Departed && p.RoomId == ViewedRoom)
                        {
                            DrawEffect("rb_helper", e.Age, ScreenPoint(p.Position), 1f, p.Facing, Color.white, false);
                        }
                    }
                }

                if (i == RaidBuffRules.ClearNightmare)
                {
                    for (int j = 0; j < sim.Players.Count; j++)
                    {
                        var p = sim.Players[j];

                        if (!p.Departed && p.RoomId == ViewedRoom)
                        {
                            DrawEffect("rb_teleport_end", e.Age, ScreenPoint(p.Position), 1f, p.Facing, Color.white, false);
                        }
                    }
                }
            }
        }
        // 2026-12-06 (user: "보호막이 안맞아") the invincible shield = buff_invincible.obj: action 0 (SafeSphere_00 + SUB _01.._03) switches to action 1
        //  (loop, SafeSphere_04 + _05 / _06) at its frame 3 = 1000 ms, the symbol's end -> action 2 (SafeSphere_07 + _08.._10, destroyed at frame 3).
        //  ATTACH: [TELEPORT] [POS] TARGET 0 / TARGET 25 * o:scale / TARGET 80 * o:scale + [SET MOVE PARENT WITH AXIS] 1 1 1 -> the target's
        //  x, map y + 25 (deeper) and z + 80 (up, the target's jump included), in map px; o:scale = t:getScale() (READING: 1, players are not scaled).
        //  Art: Tools/ImportNabelRaidBuff.py rb_shield_start / _loop / _end (the full act stacks).
        static readonly bool QaRaidShield = System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),
            "--qa-raid-shield") >= 0;
        int rbShieldShots;

        void DrawRaidBuffShield(PlayerState p)
        {
            int until = sim.RaidBuffInvincibleUntilTick;

            if (until <= 0)
            {
                return;
            }

            int start = until - RaidBuffRules.DurationMs[RaidBuffRules.Invincible] * 60 / 1000;
            float age = (PresentationVisualTick - start) / 60f, past = (PresentationVisualTick - until) / 60f;

            if (QaRaidShield && dawnAuto && net != null && p.Id == net.LocalPlayerId && Event.current.type == EventType.Repaint)
            { // QA captures: start / loop / end
                void S(int bit, string n)
                {
                    if ((rbShieldShots & bit) != 0)
                    {
                        return;
                    }

                    rbShieldShots |= bit;
                    Capture(n);
                    Debug.Log("[RB_SHIELD_QA] " + n + " tick=" + sim.TickIndex + " age=" + age.ToString("0.00") + " past=" + past.ToString("0.00"));
                }

                if (age >= .15f)
                {
                    S(1, "rb-shield-start-0.15s.png");
                }

                if (age >= .5f)
                {
                    S(2, "rb-shield-start-0.5s.png");
                }

                if (age >= 3f)
                {
                    S(4, "rb-shield-loop-3s.png");
                }

                if (age >= 6f)
                {
                    S(8, "rb-shield-loop-6s.png");
                }

                if (past >= .2f)
                {
                    S(16, "rb-shield-end-0.2s.png");
                }

                if (past >= .7f)
                {
                    S(32, "rb-shield-end-0.7s.png");
                }
            }

            const float sc = 1f;
            Vector2 shown;

            if (!displayPositions.TryGetValue(p.Id, out shown))
            {
                shown = p.Position; // the drawn body position (smoothed), as the body pass uses
            }

            var at = ScreenAt(shown - new Vector2(0, 25f * sc / 32f), 80f * sc + Mathf.Max(0, p.JumpHeight) * 65f);

            if (sim.RaidBuffInvincibleActive)
            {
                float sw = FxSpan(1f);

                if (age < sw)
                {
                    DrawEffect("rb_shield_start", age, at, 1f, 1, Color.white, false);
                }
                else
                {
                    DrawEffect("rb_shield_loop", age - sw, at, 1f, 1, Color.white, true);
                }
            }
            else if (sim.IsNabel && past >= 0f && past < FxSpan(1.7f))
            {
                DrawEffect("rb_shield_end", past, at, 1f, 1, Color.white, false);
            }
        }

        // sounds (audio.xml tags of the raid_buff objects)
        bool PlayRaidBuffEvent(CombatEvent ev)
        {
            string tag = null;

            if (ev.Kind == "ReliefBuffStart")
            {
                tag = "NABEL_BUFF_GUARDIAN_START";
            }
            else if (ev.Kind == "RaidBuffUse")
            {
                int i = (int)ev.Value;
                tag = i == RaidBuffRules.AddDamage
                    ? "NABEL_BUFF_GUARDIAN_START"
                    : i == RaidBuffRules.Invincible
                        ? "NABEL_BUFF_SHIELD_START"
                        : i == RaidBuffRules.Restore
                            ? "NABEL_BUFF_HELPER"
                            : i == RaidBuffRules.ClearNightmare
                                ? "NABEL_BUFF_TELEPORT_START"
                                : i == RaidBuffRules.Interfere ? "NABEL_BUFF_GLITCH_START" : null;
            }
            else if (ev.Kind == "ReliefDroneSpawn"
                || ev.Kind == "ReliefDroneHit"
                || ev.Kind == "ReliefDroneDown"
                || ev.Kind == "RaidBuffCharge"
                || ev.Kind == "RaidBuffGrant"
                || ev.Kind == "NightmareSpawn"
                || ev.Kind == "NightmareStayCut")
            {
                return true;
            }
            else
            {
                return false;
            }

            if (tag != null && audioSource != null)
            {
                var clips = NabelCueClips(tag);

                if (clips.Length > 0)
                {
                    audioSource.PlayOneShot(clips[0], .55f);
                }
            }

            return true;
        }
    }
}
