using ProjectDawn.View;
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        static readonly Color BossTakenGrey = new Color32(
            183,
            183,
            183,
            255),
            BossTakenOrange = new Color32(255, 170, 0, 255),
            BossTakenRed = new Color32(255, 0, 0, 255);
        static int bossTakenTextValue = -1;
        static string bossTakenTextCache = "";

        static string BossTakenText(int pct, long tick)
        {
            if (pct != bossTakenTextValue)
            {
                bossTakenTextValue = pct;
                bossTakenTextCache = pct + "%";
                Debug.Log("[BOSSRATE] tick " + tick + " " + pct + "%");
            }

            return bossTakenTextCache;
        } // log on change only: lets a 4-client run compare host and guests
        // 2026-12-01 one HP-bar line = 1,000,000 sim units (was 1e9 points at 1,000 points per unit; the unit is now 500,000 points,
        //  RaidSkillRates.OriginalPerSim) -- the line count stays what it was
        const long HpBarLine = (long)(1000000.0 * DnfStats.DamageScale);
        DawnHudView dawnHud;

        [Serializable]
        class DawnMeteorClip
        {
            public string name;
            public float[] times;
            public string[] resources, names;
        }

        [Serializable]
        class DawnMeteorClips
        {
            public DawnMeteorClip[] clips;
        }
        DawnMeteorClips dawnMeteorClips;
        readonly Dictionary<string, Sprite> dawnMeteorSprites = new Dictionary<string, Sprite>();

        void PrepareDawnHud()
        {
            if (dawnHud == null)
            {
                dawnHud = new GameObject("Project Dawn original HUD").AddComponent<DawnHudView>();
                dawnHud.Initialize(
                    () =>
                {
                    inventoryWindow = !inventoryWindow;
                    skillWindow = false;
                },
                    () =>
                {
                    skillWindow = !skillWindow;
                    inventoryWindow = false;
                },
                    arena,
                    vignette);
            }

            dawnMeteorClips = JsonUtility.FromJson<DawnMeteorClips>(Resources.Load<TextAsset>("DawnOriginal/meteor-clips").text);

            foreach (var clip in dawnMeteorClips.clips)
            {
                for (int i = 0; i < clip.resources.Length; i++)
                {
                    string key = clip.resources[i] + "#" + clip.names[i];

                    if (!dawnMeteorSprites.ContainsKey(key))
                    {
                        var sprites = Resources.LoadAll<Sprite>(clip.resources[i]);
                        dawnMeteorSprites[key] = string.IsNullOrEmpty(clip.names[i])
                            ? sprites.First()
                            : sprites.Single(x => x.name == clip.names[i]);
                    }
                }
            }
        }

        void DrawDawnHud(PlayerState local)
        {
            if (UiHudReady)
            {
                DrawDawnHudUi(local);
                return;
            }

            DrawSkillHud(local);
            DrawDawnRoster(local);

            if (sim.BakalPrelude)
            {
                DrawBakalMobHealth();
            }
            else if (!sim.IsNabel && sim.BakalRouteEnabled && !sim.BakalBossHere && !sim.InDragonBossRoom)
            {
            } // 2026-11-20: Skasa's start rooms
            else if (sim.InDragonBossRoom && sim.CurrentDragonDead)
            {
            }
            else if (sim.IsNabel && sim.NabelCorridor && !sim.NabelInNightmare)
            {
            } // 2026-12-07 no boss in the room (camp, field mob room, interfere approach/gate room): no boss bar
            else if (!HideAnimaTransitionBossHud)
            {
                DrawOriginalBossHealth();
                DrawBakalLockOnBossBar(); // 2026-11-20 HP lock (RaidDemoApp.BakalSkasa.cs)
                // 2026-12-03 PC HUD (monsterhpbar_2024/boss.xui at 1.5x, frame origin (16,79)): name line at (43,3) -> "Lv140 보스-폭룡왕 바칼" as in the live client
                //  (Bakal Lv140 from the live screenshot, dragons Lv100 from their .mob; Nabel's level is not recovered -> no prefix).
                Label(
                    new Rect(80.5f, 81, 600, 25),
                    sim.IsNabel
                        ? NabelPatternRules.Name(sim.NabelStage, sim.NabelBossPhase) + " · PHASE " + sim.NabelBossPhase
                        : sim.InDragonBossRoom
                            ? DragonHudName[Mathf.Clamp(sim.BakalDragon, 0, 2)]
                            : "Lv140 보스-폭룡왕 바칼   ·   PHASE " + sim.Boss.Phase,
                    18,
                    new Color(1, .9f, .7f),
                    true);
                // percent text control (199,25) size 172 centred -> centred on the 489x20 bar, two decimals ("59.94%")
                Label(
                    new Rect(77.5f, 112, 733.5f, 30),
                    RaidHp.Percent(sim.Boss.Hp, sim.Boss.MaxHp).ToString("0.00") + "%",
                    20,
                    Color.white,
                    true,
                    TextAnchor.MiddleCenter);
                // 2026-12-03 user: "체력바 옆에있는 곱하기 숫자 비율은 제거" -> the x<lines>/<total> counter is not drawn
                Label(new Rect(84, 113, 520, 22), DnfStats.ScaledDamage(sim.Boss.Hp).ToString("N0"), 13, new Color(1, 1, 1, .9f), true);
                // neutralize_container.xui: surround (frame 20, 214x16) at boss.xui (320,44) -> (496,145) at 1.5x; gauge (10,3) 139x8 with frame 22;
                //  damage_increase_icon_1 (frame 19) at (145,-1) + frame offset (9,2), its text at (169,2). The text shows the gauge percentage (the original
                //  shows the groggy damage-increase there; that value is not wired for our bosses).
                OriginalHud("bossStaggerFrame", new Rect(496, 145, 321, 24));
                // 2026-12-03 user: "무력게이지가 차오르는게 아니고 깎여야해" -> the gauge shows what is LEFT (100 - Stagger), empty while groggy
                bool groggyGauge = sim.Boss.StaggerTime > 0
                    || sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActNeutralize;
                float gaugeLeft = groggyGauge ? 0f : Mathf.Clamp(100f - sim.Boss.Stagger, 0f, 100f);
                OriginalFill("bossStaggerGold", new Rect(511, 149.5f, 208.5f, 12), gaugeLeft / 100f, Color.white);
                // the icon and number = the boss's whole damage-taken rate (user 2026-12-05 "지금 받는 피해량을 다 보여주면 좋겠어"; sim.BossTakenRateHud).
                //  (exactly 100 % = orange as in the original, user 2026-12-05 "원본대로 주황"). The counter (blue) state is not applied (meaning unknown).
                {
                    int taken = Mathf.Max(0, Mathf.RoundToInt(sim.BossTakenRateHud * 100f));
                    Color takenTint = taken < 100 ? BossTakenGrey : taken <= 125 ? BossTakenOrange : BossTakenRed;
                    OriginalHud("pcBossDmgIcon", new Rect(727, 146.5f, 21, 18), takenTint);
                    Label(new Rect(749.5f, 148, 70, 16), BossTakenText(taken, sim.TickIndex), 13, takenTint, true, TextAnchor.MiddleLeft);
                }
                bool groggyNow = sim.Boss.StaggerTime > 0 || sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActNeutralize;
                Label(new Rect(80, 144, 410, 20), groggyNow ? "무력화! 지금 공격하세요" : "무력화 게이지", 12, groggyNow ? cyan : gold);

                if (!sim.NabelElementCycleActive)
                {
                    Label(new Rect(24, 168, 850, 25), sim.Boss.PatternName + "  ·  " + PatternHint(sim.Boss.PatternName), 14, gold);
                }

                DrawNabelElementHud();
            }

            float left = Mathf.Max(0, sim.TimeLimit - sim.Elapsed);

            // round 3: Nabel shows its time limit in the raid buff window's strip (RaidDemoApp.RaidBuff.cs DrawRaidTimerStrip); Bakal keeps the text clock
            // round 8 (user 2026-11-20 "기존에있던 타이머는 삭제해도돼"): Bakal's separate text clock is removed; the time shows only in the
            //  bakalhud gauge slot (RaidDemoApp.BakalSkasa.cs DrawBakalBuffHud). The connection line moves under that widget.
            if (!sim.IsNabel && !sim.BakalRouteEnabled && !sim.IsTraining && !sim.IsErgon) // 수련의 방: no time limit; 2026-12-11 깨어난 숲 (극): no Bakal timer (its 3600 s [dungeon timeout] has no HUD yet)
            {
                Label(
                    new Rect(1090, 17, 150, 40),
                    ((int)left / 60).ToString("00") + ":" + ((int)left % 60).ToString("00"),
                    30,
                    Color.white,
                    true,
                    TextAnchor.MiddleRight);
            }

            Label(
                new Rect(910, sim.BakalRouteEnabled && !sim.RoomsEnabled ? 146 : sim.BakalRouteEnabled ? 404 : 76, 345, 20),
                net.Dawn.ClockTrusted ? "연결 " + (net.Dawn.ClockRttUs / 1000) + " ms · 타이밍 보정 활성" : "연결 상태 확인 중 · 기본 판정",
                12,
                new Color(.65f, .8f, .85f),
                false,
                TextAnchor.MiddleRight);
            Label(
                new Rect(370, 773, 540, 20),
                (sim.IsNabel ? "Tab 패링" : "Tab 긴급회피") + "  ·  C 점프  ·  Space 커맨드  ·  K 스킬  ·  I 가방",
                12,
                new Color(.8f, .75f, .65f),
                false,
                TextAnchor.MiddleCenter);
        }

        // Phase 4.9: the uGUI HUD (RaidDemoApp.UiHud.cs) draws the party frames (Party_base cards since follow-up 2), the boss bar (boss.xui + neutralize) and
        //  the damage-taken icon; this pass only stamps when they show. Removed with the move (self-made, no original): the "PHASE n" suffix,
        //  the pattern name / hint line, "무력화 게이지" / "무력화! 지금 공격하세요", the HP number under the bar, the connection line and the
        //  key-help line; the party portraits, HP % / numbers and the Muse "♪" line (the trimmed party frame has none of them).
        void DrawDawnHudUi(PlayerState local)
        {
            DrawSkillHud(local);

            if (UhRepaint)
            {
                uhPartyStamp = Time.frameCount;
                uhPartyLocal = local;
            }

            DrawUhPartyFacesImgui(); // follow-up 2: the party card portraits (avatar heads) over the composited HUD layer
            if (sim.BakalPrelude)
            {
                if (uhMobRoot == null)
                {
                    DrawBakalMobHealth();
                }
                else if (UhRepaint)
                {
                    uhMobStamp = Time.frameCount; // 2026-12-08 원본 잡몹 바 normal.xui (RaidDemoApp.UiMobBar.cs)
                }
            }
            else if (!sim.IsNabel && sim.BakalRouteEnabled && !sim.BakalBossHere && !sim.InDragonBossRoom)
            {
            }
            else if (sim.InDragonBossRoom && sim.CurrentDragonDead)
            {
            }
            else if (sim.IsNabel && sim.NabelCorridor && !sim.NabelInNightmare)
            {
                DrawNabelElementHud();
            } // 2026-12-07 no boss in the room (camp, field mob room, interfere approach/gate room): no top boss bar; weather slot stays
            else if (!HideAnimaTransitionBossHud && sim.TrainingMobHere) // 2026-12-09 수련의 방: no bar while no monster is summoned
            {
                if (UhRepaint)
                {
                    uhBossStamp = Time.frameCount;
                }

                if (UhFresh(uhBossStamp))
                {
                    DrawBakalLockOnBossBar();
                }

                DrawNabelElementHud();
            }

            // round 8 (user 2026-11-20): Bakal's time shows only in the bakalhud gauge slot; the text clock stays only for the non-route Bakal
            if (!sim.IsNabel && !sim.BakalRouteEnabled && !sim.IsTraining && !sim.IsErgon) // 수련의 방: no time limit; 2026-12-11 깨어난 숲 (극): no Bakal timer (its 3600 s [dungeon timeout] has no HUD yet)
            {
                float left = Mathf.Max(0, sim.TimeLimit - sim.Elapsed);
                Label(
                    new Rect(1090, 17, 150, 40),
                    ((int)left / 60).ToString("00") + ":" + ((int)left % 60).ToString("00"),
                    30,
                    Color.white,
                    true,
                    TextAnchor.MiddleRight);
            }
        }
        Texture2D bossHudPortrait;

        void DrawOriginalBossHealth()
        {
            // Draw after the opaque IMGUI battlefield, in the same pass as the rest of the HUD.
            // The original canvas sits behind that pass; alpha was never a showcase override.
            // Native 534x65 surround and its matching 489x20 segmented gauge, uniformly 1.5x.
            Rect frame = new Rect(16, 79, 801, 97.5f), fill = new Rect(77.5f, 112, 733.5f, 30); // boss.xui hp_bar (41,22) 489x20 at 1.5x
            // Both original surrounds contain opaque black pixels. They are backgrounds,
            // never overlays: putting either over HP hides even a full health gauge.
            Fill(new Rect(75, 78, 725, 30), new Color(.035f, .025f, .025f, .96f));
            OriginalHud("bossRaidFrame", frame);
            OriginalHud("bossRaidEmpty", fill);
            float ratio = SmoothHp(-1, Mathf.Clamp01((float)RaidHp.Fraction(sim.Boss.Hp, sim.Boss.MaxHp))); // v73 gathered, smooth drain
            OriginalFill(
                "bossRaidWhite",
                fill,
                Mathf.Max(ratio, dawnHud != null ? dawnHud.BossDamageFraction : bossTrail.Value),
                Color.white);
            // Keep the source gauge pixels opaque; do not hybrid-blend a different monster gauge.
            // PC client: segmented green line (monster_hp_ver2 frame 15); the red/orange/green/blue/purple line-colour cycle is not wired, so green always.
            OriginalFill(originalHud.ContainsKey("pcBossGreen") ? "pcBossGreen" : "bossRaidRed", fill, ratio, Color.white);

            if (ratio > 0 && ratio < Mathf.Max(ratio, dawnHud != null ? dawnHud.BossDamageFraction : bossTrail.Value) - .001f)
            {
                OriginalHud("bossHitGlint", new Rect(fill.x + fill.width * ratio - 4.5f, fill.y - 3, 9, 36), new Color(1, 1, 1, .65f));
            }

            if (bossHudPortrait == null)
            {
                bossHudPortrait = DnfRaidDemo.RaidDemoApp.LoadContentTexture("Art/boss1/0000");
            }

            if (sim.IsNabel)
            {
                LoadNabelArt();
                DrawEffect(NabelActor + "_idle", 0, new Vector2(53.5f, 152), .17f, 1, Color.white, true);
            }
            else if (sim.InDragonBossRoom)
            {
                var face = BakalMap(DragonFaceKey[Mathf.Clamp(sim.BakalDragon, 0, 2)]);

                if (face != null)
                {
                    face.filterMode = FilterMode.Point;
                    GUI.color = Color.white;
                    WorldDraw.DrawTexture(new Rect(35.5f, 109, 36, 36), face);
                }
            } // skasa.mob [face image] MonsterFace.img 2209
            else if (bossHudPortrait != null)
            {
                GUI.color = Color.white;
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(39, 109, 29, 36),
                    bossHudPortrait,
                    new Rect(
                        235f / bossHudPortrait.width,
                        (bossHudPortrait.height - 192f) / bossHudPortrait.height,
                        65f / bossHudPortrait.width,
                        80f / bossHudPortrait.height));
            }
        }

        void DrawDawnRoster(PlayerState local)
        {
            // Absolute combat slots, never rotated to put the local player first.
            for (int slot = 0; slot < 4; slot++)
            {
                int seat = PartyCardSlot(slot, local.Id);
                var p = sim.Players.FirstOrDefault(player => player.Id == seat); // 2026-12-06 local party (twelve-seat Nabel room)
                float x = 20 + slot * 225;
                OriginalHud("partyFrame", new Rect(x, 8, 210, 66));
                Fill(new Rect(x, 8, 218, 2), slot == local.Id ? cyan : new Color(.54f, .43f, .28f));
                OriginalHud("partyBase", new Rect(x + 4, 13, 196.5f, 43.5f));

                if (p == null)
                {
                    Label(new Rect(x + 54, 16, 156, 35), (slot + 1) + "P  비어 있음", 13, Color.gray);
                    continue;
                }

                WorldDraw.BeginGroup(new Rect(x + 4, 13, 43, 48));
                // The same layered appearance as town and combat, clipped to head/shoulders.
                int portraitFrame = art["player"].clips.First(c => c.name == "idle").frames[0];

                if (IsImportedJob(p.Job))
                {
                    DrawImportedPose(
                        p.Job,
                        "idle",
                        0,
                        new Vector2(22, p.Job == CharacterJob.FemaleElementalist ? 130 : p.Job == CharacterJob.FemaleNenMaster ? 170 : 195),
                        1.6f,
                        1,
                        p.Hp > 0 ? Color.white : Color.gray,
                        look: p.Look);
                }
                else
                {
                    DrawAvatar(
                        p.Look,
                        portraitFrame,
                        new Vector2(25, p.Job == CharacterJob.Muse ? 142 : 185),
                        1.6f,
                        1,
                        p.Hp > 0 ? Color.white : Color.gray,
                        false,
                        true);
                }

                WorldDraw.EndGroup();
                string nickname = (p.Departed
                    ? "[퇴장] "
                    : p.Disconnected ? "[재접속 대기] " : "") + (string.IsNullOrEmpty(p.Name) ? JobName(p.Job) : p.Name);
                string displayName = nickname;
                int keep = nickname.Length;
                var nameStyle = Style(12, slot == local.Id ? cyan : Color.white, true);

                while (keep > 4 && nameStyle.CalcSize(new GUIContent((slot + 1) + "P  " + displayName)).x > 112)
                {
                    keep--;
                    int head = keep / 2;
                    displayName = nickname.Substring(0, head) + "…" + nickname.Substring(nickname.Length - (keep - head));
                }

                GUI.Label(new Rect(x + 49, 14, 112, 19), new GUIContent((slot + 1) + "P  " + displayName, nickname), nameStyle);
                float power = MuseBuffSeconds(p, p.MusePowerUntilTick), speed = MuseBuffSeconds(p, p.MuseSpeedUntilTick, true);

                if (power > 0 || speed > 0)
                {
                    Label(
                        new Rect(x + 49, 63, 160, 16),
                        "♪ " + (power > 0
                            ? (MuseBuffIndefinite(p) ? "공격 " : "공격 " + Mathf.CeilToInt(power) + "초 ")
                            : "") + (speed > 0 ? "속도 " + Mathf.CeilToInt(speed) + "초" : ""),
                        11,
                        new Color(.6f, 1, .78f));
                }

                HealthBar(
                    new Rect(x + 49, 38.5f, 148.5f, 4.5f),
                    p.Hp / Mathf.Max(1, p.MaxHp),
                    playerTrails[p.Id].Value,
                    p.Hp > 0 ? new Color(.85f, .18f, .2f) : Color.gray);
                OriginalFill("partyMp", new Rect(x + 49, 47.5f, 148.5f, 4.5f), p.Mp / Mathf.Max(1, p.MaxMp), Color.white);
                Label(
                    new Rect(x + 171, 14, 35, 19),
                    Mathf.CeilToInt(p.Hp / Mathf.Max(1, p.MaxHp) * 100) + "%",
                    12,
                    p.Hp > 0 ? Color.white : Color.gray,
                    true,
                    TextAnchor.MiddleRight);
                Label(
                    new Rect(x + 49, 52, 156, 15),
                    p.Hp <= 0 ? "전투 불능" : DnfStats.Scaled(p.Hp).ToString("N0") + " / " + DnfStats.Scaled(p.MaxHp).ToString("N0"),
                    10,
                    new Color(.82f, .82f, .85f));
            }
        }

        void DrawDawnMeteor(AttackZone zone, Vector2 point)
        {
            if (!sim.IsNabel && BossViews.MeteorZone(zone, point))
            {
                return; // phase 5 boss slot (Bakal) // 2026-11-30 original summonmeteotarget / summonmeteo (RaidDemoApp.BakalOriginal.cs)
            }

            if (dawnMeteorClips == null || (zone.Tag != "DawnMeteorImpact" && zone.Tag != "RoomMeteorImpact"))
            {
                return;
            }

            bool falling = zone.Age < zone.Telegraph;
            float time = falling ? zone.Age : zone.Age - zone.Telegraph;
            var fallingPoint = point + RaidMeteorVisual.Offset(zone.Age, zone.Telegraph);

            if (falling && RaidMeteorVisual.FallProgress(zone.Age, zone.Telegraph) > 0)
            {
                var savedColor = GUI.color;

                for (int trail = 2; trail >= 1; trail--)
                {
                    GUI.color = new Color(1, .52f, .25f, trail == 2 ? .12f : .24f);
                    MeteorSprite(
                        1,
                        time,
                        point + RaidMeteorVisual.Offset(zone.Age - trail * .018f, zone.Telegraph),
                        .4f * DawnPatternRules.VisualScale,
                        true);
                }

                GUI.color = savedColor;
                MeteorSprite(1, time * 1.8f, fallingPoint, .4f * DawnPatternRules.VisualScale, true);
                MeteorSprite(0, time * 1.8f, fallingPoint, .4f * DawnPatternRules.VisualScale, true);
            }
            else if (!falling)
            {
                MeteorSprite(2, time * 1.3f, point, 1.1f, false);

                if (time < .24f)
                {
                    OriginalWorld("world_impact_wave", point, 1.1f, time, Color.white, false, .24f);
                }
            }

            if (zone.Age < .5f)
            {
                MeteorSprite(3, zone.Age, point, .55f, false);
            }
        }

        void MeteorSprite(int index, float time, Vector2 anchor, float scale, bool loop)
        {
            var clip = dawnMeteorClips.clips[index];

            if (loop)
            {
                time %= clip.times[clip.times.Length - 1] + 1f / 12;
            }

            int frame = 0;

            for (int i = 0; i < clip.times.Length; i++)
            {
                if (clip.times[i] <= time)
                {
                    frame = i;
                }
            }

            var sprite = dawnMeteorSprites[clip.resources[frame] + "#" + clip.names[frame]];
            var texture = sprite.texture;
            var uv = sprite.textureRect;
            var box = new Rect(
                anchor.x - sprite.pivot.x * scale,
                anchor.y - (sprite.rect.height - sprite.pivot.y) * scale,
                sprite.rect.width * scale,
                sprite.rect.height * scale);
            WorldDraw.DrawTextureWithTexCoords(
                box,
                texture,
                new Rect(uv.x / texture.width, uv.y / texture.height, uv.width / texture.width, uv.height / texture.height));
        }
    }
}

