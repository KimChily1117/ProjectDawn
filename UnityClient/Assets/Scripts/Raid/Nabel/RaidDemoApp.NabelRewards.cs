using ProjectDawn.View;
using System;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool nabelRewardLoaded;
        bool IsNabelReward => Rewards.IsNabel;
        readonly Color nabelTeal = new Color(.42f, .94f, .84f);

        void NabelRewardArt(string id, int frame, Vector2 point, float scale = 1, float alpha = 1, Rect? clip = null)
        {
            if (!nabelRewardLoaded)
            {
                nabelRewardLoaded = true;
                var text = Resources.Load<TextAsset>("NabelRewards/manifest");

                if (text != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(text.text).effects)
                    {
                        fx[e.id] = e;
                    }
                }
            }

            if (!fx.TryGetValue(id, out var effect) || effect.blendHint?.StartsWith("mask-only") == true)
            {
                return;
            }

            var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);

            if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(Mathf.Clamp(frame, 0, effect.frameCount - 1), out var row))
            {
                return;
            }

            var tint = new Color(1, 1, 1, alpha);

            // UI rendering bypasses world skill density, size and party-opacity policies.
            if (effect.blendHint == "additive")
            {
                if (Event.current.type != EventType.Repaint)
                {
                    return;
                }

                if (museAlphaAdditive == null)
                {
                    var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                    if (shader != null)
                    {
                        museAlphaAdditive = new Material(shader);
                    }
                }

                if (museAlphaAdditive == null)
                {
                    return;
                }

                var r = sheet.Rows;
                var rect = new Rect(
                    point.x + (r[row + 5] - effect.anchor[0]) * scale,
                    point.y + (r[row + 6] - effect.anchor[1]) * scale,
                    r[row + 3] * scale,
                    r[row + 4] * scale);
                var uv = new Rect(
                    (float)r[row + 1] / sheet.Width,
                    1f - (float)(r[row + 2] + r[row + 4]) / sheet.Height,
                    (float)r[row + 3] / sheet.Width,
                    (float)r[row + 4] / sheet.Height);
                var bounds = clip ?? new Rect(36, 32, 1208, 724);
                var cut = Rect.MinMaxRect(
                    Mathf.Max(rect.x, bounds.x),
                    Mathf.Max(rect.y, bounds.y),
                    Mathf.Min(rect.xMax, bounds.xMax),
                    Mathf.Min(rect.yMax, bounds.yMax));

                if (cut.width <= 0 || cut.height <= 0)
                {
                    return;
                }

                var cropped = new Rect(
                    uv.x + (cut.x - rect.x) / rect.width * uv.width,
                    uv.y + (rect.yMax - cut.yMax) / rect.height * uv.height,
                    uv.width * cut.width / rect.width,
                    uv.height * cut.height / rect.height);
                WorldDraw.DrawTexture(cut, sheet.Texture, cropped, 0, 0, 0, 0, tint, museAlphaAdditive);
            }
            else
            {
                DrawRow(sheet, row, point, effect.anchor[0], effect.anchor[1], scale, tint);
            }
        }

        string NabelClearTime()
        {
            if (Rewards.Packet.Summary == null)
            {
                return "클리어 시간 기록 없음";
            }

            var t = TimeSpan.FromMilliseconds(Rewards.Packet.Summary.ElapsedMs);
            return "클리어 타임  " + ((int)t.TotalMinutes).ToString("00") + "분 " + t.Seconds.ToString("00") + "초";
        }

        int NabelRewardLocalSlot()
        {
            var own = Rewards.Packet.Entries.FirstOrDefault(e => e.Name == flowCharacter);
            return own != null ? own.Slot : net != null ? net.LocalPlayerId : 0;
        }

        void NabelRewardPortrait(RaidReward entry, Rect clip, float scale)
        {
            var player = sim?.Players.FirstOrDefault(p => p.Id == entry.Slot);

            if (player == null)
            {
                return;
            }

            WorldDraw.BeginGroup(clip);

            // The avatar layers are clipped to the portrait panel, never over item labels.
            if (IsImportedJob(player.Job))
            {
                DrawImportedPose(
                    player.Job,
                    "idle",
                    Time.unscaledTime,
                    new Vector2(clip.width * .5f, clip.height * .94f),
                    scale,
                    1,
                    Color.white,
                    look: player.Look);
            }
            else if (player.Job == CharacterJob.Muse)
            {
                DrawMuseIdle(new Vector2(clip.width * .5f, clip.height * .94f), scale, 1, Color.white, false, player.Look);
            }
            else if (art.ContainsKey("player"))
            {
                int frame = art["player"].clips.First(c => c.name == "idle").frames[0];
                DrawAvatar(player.Look, frame, new Vector2(clip.width * .5f, clip.height * .94f), scale, 1, Color.white, false, true);
            }

            WorldDraw.EndGroup();
        }

        bool DrawNabelRewards()
        {
            var packet = Rewards.Packet;
            bool history = packet.Status == "History", pending = packet.Status == "Pending";
            float age = RewardAge, reveal = Rewards.RevealAt < 0 ? float.NegativeInfinity : Time.realtimeSinceStartup - Rewards.RevealAt;
            var ordered = packet.Entries.OrderBy(e => e.Slot).ToArray();
            int local = NabelRewardLocalSlot();
            bool finished = !pending && reveal >= ordered.Length * 1.8f;
            int page = history ? 2 : age < 2 ? 0 : age < 5 || pending ? 1 : finished ? 3 : 2;

            if ((finished || history) && Rewards.NabelPage >= 0)
            {
                page = Rewards.NabelPage;
            }

            Fill(new Rect(0, 0, 1280, 800), new Color(.009f, .025f, .04f));
            NabelRewardArt("reward_background", 0, new Vector2(0, 40), 1.2f);
            NabelRewardArt("reward_bg_loop", (int)(age * 12) % 30, new Vector2(640, 400), 1.2f, .52f);
            NabelRewardArt("reward_emblem", 0, new Vector2(640, 410), 1.5f, .38f);
            // v120 (user: 원본으로): the self-drawn frame around the screen is gone -- the source window has only back.ani behind it
            Label(new Rect(180, 49, 920, 24), "만들어진 신 나벨 레이드 · 태초의 경계", 17, nabelTeal, false, TextAnchor.MiddleCenter);
            NabelRewardArt("reward_success_text", 0, new Vector2(640, page == 0 ? 315 : 112), 1.42f, Mathf.Clamp01(age / .65f));

            if (age < 1.6f)
            {
                NabelRewardArt("reward_title_glow", (int)(age * 20), new Vector2(640, page == 0 ? 292 : 89), 1, .4f);
            }

            Label(
                new Rect(330, page == 0 ? 365 : 151, 620, 30),
                NabelClearTime(),
                20,
                new Color(.85f, .93f, .91f),
                false,
                TextAnchor.MiddleCenter);

            if (page == 1)
            {
                Label(new Rect(430, 210, 420, 35), "개인 보상 목록", 25, nabelTeal, true, TextAnchor.MiddleCenter);
                var own = ordered.FirstOrDefault(e => e.Slot == local) ?? ordered.FirstOrDefault();

                if (own != null)
                {
                    NabelRewardPortrait(own, new Rect(200, 265, 240, 315), 2.2f);
                    Label(new Rect(200, 585, 240, 28), own.Name, 18, Color.white, true, TextAnchor.MiddleCenter);
                    WorldDraw.BeginGroup(new Rect(470, 275, 590, 300));
                    Label(new Rect(20, 0, 540, 28), pending ? "보상 저장 확인 중" : "획득한 보상", 18, nabelTeal, true);

                    if (!pending && own.Eligible)
                    {
                        DrawNabelItemRow(new Rect(20, 48, 540, 72), null, "토벌 인장", own.Amount.ToString("N0"));

                        if (own.EquipmentTemplate > 0)
                        {
                            DrawNabelItemRow(
                                new Rect(20, 136, 540, 72),
                                OriginalItemIcon(new ItemInfo { IconPath = own.EquipmentIcon }),
                                own.EquipmentName,
                                "1");
                        }
                        else
                        {
                            Label(
                                new Rect(20, 140, 520, 56),
                                own.Reason == "ClearInventoryFull" ? "인벤토리가 가득 차 장비는 지급되지 않았습니다." : "추가 장비 없음",
                                16,
                                Color.gray);
                        }
                    }
                    else if (!pending)
                    {
                        Label(new Rect(20, 55, 540, 80), RewardExclusionText(own.Reason), 18, Color.gray);
                    }

                    WorldDraw.EndGroup();
                }
            }
            else if (page == 2)
            {
                float remaining = -reveal;
                Label(
                    new Rect(330, 210, 620, 32),
                    remaining > 0 ? "조사 보상 공개 준비" : "공격대 보상 카드",
                    24,
                    nabelTeal,
                    true,
                    TextAnchor.MiddleCenter);

                if (remaining > 0 && !pending)
                {
                    DrawOriginalCountdown(
                        Mathf.Clamp(Mathf.CeilToInt(remaining), 1, 3),
                        Mathf.Repeat(3 - remaining, 1),
                        new Vector2(640, 290),
                        88);
                }

                for (int i = 0; i < ordered.Length; i++)
                {
                    DrawNabelRewardCard(ordered[i], i, ordered.Length, reveal - i * 1.8f, local, pending, history);
                }
            }
            else if (page == 3)
            {
                DrawNabelContributions(ordered);
            }

            if (page > 0)
            {
                Label(
                    new Rect(170, 650, 940, 26),
                    pending ? "저장 완료 후 카드가 공개됩니다." : history ? "저장된 토벌 기록" : finished ? "보상 지급 완료 · 전투 결과를 확인하세요" : "조사대원의 보상을 순서대로 공개합니다.",
                    15,
                    new Color(.65f, .8f, .77f),
                    false,
                    TextAnchor.MiddleCenter);

                if (finished || history)
                {
                    if (GUI.Button(new Rect(310, 692, 170, 36), "개인 보상", Style(16, nabelTeal, true, TextAnchor.MiddleCenter)))
                    {
                        Rewards.NabelPage = 1;
                    }

                    if (GUI.Button(new Rect(490, 692, 140, 36), "카드", Style(16, nabelTeal, true, TextAnchor.MiddleCenter)))
                    {
                        Rewards.NabelPage = 2;
                    }

                    if (GUI.Button(new Rect(640, 692, 140, 36), "기여도", Style(16, nabelTeal, true, TextAnchor.MiddleCenter)))
                    {
                        Rewards.NabelPage = 3;
                    }

                    if (GUI.Button(
                        new Rect(790, 692, 190, 36),
                        history || rewardUiPreview ? "확인" : "마을로 돌아가기",
                        Style(16, nabelTeal, true, TextAnchor.MiddleCenter)))
                    {
                        if (history || rewardUiPreview)
                        {
                            HideRaidRewards();
                        }
                        else if (net != null && net.IsDawn)
                        {
                            net.Dawn.SendFlow(new C_RaidLeave { Encounter = packet.Encounter });
                        }
                    }
                }
            }

            if (!history && !pending && finished)
            {
                Label(
                    new Rect(960, 49, 250, 24),
                    "자동 복귀 " + Mathf.CeilToInt(Mathf.Max(0, RewardFinishedAt + 15 - Time.realtimeSinceStartup)) + "초",
                    14,
                    Color.gray,
                    false,
                    TextAnchor.MiddleRight);
            }

            if (rewardUiPreview)
            {
                Label(new Rect(45, 768, 1190, 24), "UI 검증용 가상 데이터 · 실제 보상 지급 없음", 15, Color.yellow, false, TextAnchor.MiddleCenter);
            }

            GUI.color = Color.white;
            return true;
        }

        // A bar drawn with the source [TARGET CASTING] gauge parts: background (88 x 10) stretched over the rect, the grey
        //  fill (86 x 8) tinted and cut to the ratio.
        void NabelGaugeBar(Rect r, float ratio, Color tint)
        {
            if (!castGaugeLoaded)
            {
                castGaugeLoaded = true;
                var doc = Resources.Load<TextAsset>("BossPatternGauge/manifest");

                if (doc != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                    {
                        fx[e.id] = e;
                    }
                }
            }

            BkEffect g;

            if (!fx.TryGetValue("bpg_parts", out g))
            {
                return;
            }

            var sh = GetSheet(g.resource, g.width, g.height, g.frames);
            int bg, fill;

            if (sh.Texture == null || !sh.ByFrame.TryGetValue(1, out bg) || !sh.ByFrame.TryGetValue(2, out fill))
            {
                return;
            }

            var q = sh.Rows;
            WorldDraw.DrawTextureWithTexCoords(
                r,
                sh.Texture,
                new Rect(
                    q[bg + 1] / (float)sh.Width,
                    1f - (q[bg + 2] + q[bg + 4]) / (float)sh.Height,
                    q[bg + 3] / (float)sh.Width,
                    q[bg + 4] / (float)sh.Height));
            ratio = Mathf.Clamp01(ratio);

            if (ratio <= 0)
            {
                return;
            }

            float px = r.width / 88f, py = r.height / 10f;
            GUI.color = tint;
            WorldDraw.DrawTextureWithTexCoords(
                new Rect(r.x + px, r.y + py, (r.width - 2 * px) * ratio, r.height - 2 * py),
                sh.Texture,
                new Rect(
                    q[fill + 1] / (float)sh.Width,
                    1f - (q[fill + 2] + q[fill + 4]) / (float)sh.Height,
                    q[fill + 3] / (float)sh.Width * ratio,
                    q[fill + 4] / (float)sh.Height));
            GUI.color = Color.white;
        }

        void DrawNabelItemRow(Rect rect, Texture2D icon, string name, string count)
        {
            // v120: no self-drawn row box. In the source (rewarditemslot.xui) an ordinary row is only the 28 x 28 item slot
            //  (Interface2/reward_ver3.0/reward.img 16 at 10,9) with the name beside it; the 176 x 46 plate (frame 17) belongs to
            //  the "special" (PC-room) row and is not used here.
            {
                LoadNabelBoardArt();
                BkEffect rowFx;

                if (fx.TryGetValue("nb_rewardrow", out rowFx))
                {
                    var rs = GetSheet(rowFx.resource, rowFx.width, rowFx.height, rowFx.frames);
                    int rr;

                    if (rs.Texture != null && rs.ByFrame.TryGetValue(16, out rr))
                    {
                        var q = rs.Rows;
                        WorldDraw.DrawTextureWithTexCoords(
                            new Rect(rect.x + 11, rect.y + 9, 54, 54),
                            rs.Texture,
                            new Rect(
                                q[rr + 1] / (float)rs.Width,
                                1f - (q[rr + 2] + q[rr + 4]) / (float)rs.Height,
                                q[rr + 3] / (float)rs.Width,
                                q[rr + 4] / (float)rs.Height));
                    }
                }
            }

            if (icon != null)
            {
                WorldDraw.DrawTexture(new Rect(rect.x + 14, rect.y + 12, 48, 48), icon, ScaleMode.ScaleToFit);
            }

            Label(
                new Rect(rect.x + 80, rect.y + 10, rect.width - 160, 52),
                ShortOriginalName(name, rect.width - 160, 17),
                17,
                new Color(.9f, .85f, .65f),
                true,
                TextAnchor.MiddleLeft);
            Label(new Rect(rect.xMax - 80, rect.y + 10, 65, 52), "×" + count, 19, Color.white, true, TextAnchor.MiddleRight);
        }

        void DrawNabelRewardCard(RaidReward e, int index, int count, float opened, int local, bool pending, bool history)
        {
            float x = (1280 - count * 276) * .5f + index * 276;
            bool self = e.Slot == local;
            bool shown = !pending && (history || opened >= 1.1f);
            var center = new Vector2(x + 138, 435);
            NabelRewardPortrait(e, new Rect(x + 88, 280, 100, 100), .9f);
            Label(
                new Rect(x + 10, 244, 256, 28),
                ShortOriginalName(e.Name, 256, 16),
                16,
                self ? nabelTeal : Color.white,
                true,
                TextAnchor.MiddleCenter);
            NabelRewardArt(self ? "reward_card_back_my" : "reward_card_back_other", 0, center, 1.45f);

            if (!shown)
            {
                NabelRewardArt(
                    self ? "reward_card_my_reveal" : "reward_card_other_reveal",
                    opened < 0 ? 8 : Mathf.Clamp(8 + (int)(opened * 22), 8, 32),
                    center,
                    1.35f);
            }

            if (shown)
            {
                WorldDraw.BeginGroup(new Rect(x + 28, 390, 220, 97));

                if (e.Eligible)
                {
                    var icon = e.EquipmentTemplate > 0 ? OriginalItemIcon(new ItemInfo { IconPath = e.EquipmentIcon }) : null;

                    if (icon != null)
                    {
                        WorldDraw.DrawTexture(new Rect(88, 4, 44, 44), icon, ScaleMode.ScaleToFit);
                    }

                    Label(
                        new Rect(5, 51, 210, 23),
                        e.EquipmentTemplate > 0 ? ShortOriginalName(e.EquipmentName, 210, 13) : "토벌 인장",
                        13,
                        new Color(1, .88f, .62f),
                        true,
                        TextAnchor.MiddleCenter);
                    Label(new Rect(5, 75, 210, 20), "인장 × " + e.Amount, 12, nabelTeal, false, TextAnchor.MiddleCenter);
                }
                else
                {
                    Label(new Rect(5, 20, 210, 65), "보상 대상 아님", 16, Color.gray, false, TextAnchor.MiddleCenter);
                }

                WorldDraw.EndGroup();
                NabelRewardArt("reward_frame_primeval_my", 0, center, 1.45f, .75f);
            }

            // Per-card FX clip protects adjacent card names and the global navigation HUD.
            if (opened >= 1.1f && opened < 1.85f)
            {
                NabelRewardArt("reward_primeval_box", (int)((opened - 1.1f) * 20), center, .9f, .6f, new Rect(x, 300, 276, 310));
            }

            Label(
                new Rect(x + 10, 548, 256, 26),
                self ? "내 보상" : "조사대 보상",
                14,
                self ? nabelTeal : Color.gray,
                false,
                TextAnchor.MiddleCenter);
        }

        void DrawNabelContributions(RaidReward[] roster)
        {
            var summary = Rewards.Packet.Summary;

            if (summary == null || summary.Members.Count == 0)
            {
                Label(new Rect(240, 310, 800, 100), "이 기록에는 기여도 집계가 없습니다.", 23, nabelTeal, false, TextAnchor.MiddleCenter);
                return;
            }

            var members = summary.Members.ToArray();
            var ace = members.OrderByDescending(m => m.BossDamage.Sum()).ThenBy(m => m.Slot).First();
            var entry = roster.FirstOrDefault(e => e.Slot == ace.Slot);
            // v120: no self-drawn panel behind the ace (this page has no source counterpart; only text and original parts remain)
            Label(new Rect(80, 237, 310, 34), "전장의 에이스", 27, nabelTeal, true, TextAnchor.MiddleCenter);

            if (entry != null)
            {
                NabelRewardPortrait(entry, new Rect(120, 278, 230, 270), 2.2f);
                Label(new Rect(80, 552, 310, 28), entry.Name, 20, Color.white, true, TextAnchor.MiddleCenter);
            }

            Label(new Rect(80, 590, 310, 24), "보스 피해량 1위 · 파티 기준", 14, Color.gray, false, TextAnchor.MiddleCenter);
            Label(new Rect(438, 215, 770, 32), "보스별 공격 기여도", 23, nabelTeal, true);
            string[] names = { "아니마", "엘디르", "나벨" };

            for (int stage = 0; stage < 3; stage++)
            {
                float x = 438 + stage * 252;
                Label(new Rect(x, 260, 240, 28), names[stage], 20, Color.white, true);
                long total = members.Sum(m => m.BossDamage.Count > stage ? m.BossDamage[stage] : 0);

                for (int i = 0; i < members.Length; i++)
                {
                    var m = members[i];
                    long damage = m.BossDamage.Count > stage ? m.BossDamage[stage] : 0;
                    float ratio = total > 0 ? (float)damage / total : 0;
                    var name = roster.FirstOrDefault(e => e.Slot == m.Slot)?.Name ?? "참가자";
                    float y = 305 + i * 64;
                    Label(new Rect(x, y, 155, 22), ShortOriginalName(name, 155, 14), 14, Color.white);
                    Label(new Rect(x + 155, y, 80, 22), (ratio * 100).ToString("0.0") + "%", 14, nabelTeal, false, TextAnchor.MiddleRight);
                    NabelGaugeBar(
                        new Rect(x, y + 27, 234, 9),
                        ratio,
                        nabelTeal); // v120: the source gauge bar parts (bosspatterngauge.img 1 / 2)
                }
            }

            var healer = members.OrderByDescending(m => m.Healing).First();
            var guard = members.OrderByDescending(m => m.Guards).First();
            string hn = roster.FirstOrDefault(e => e.Slot == healer.Slot)?.Name
                ?? "",
                gn = roster.FirstOrDefault(e => e.Slot == guard.Slot)?.Name ?? "";
            Label(
                new Rect(438, 575, 770, 28),
                "회복 지원  " + hn + "  " + healer.Healing.ToString("N0") + "     가드 성공  " + gn + "  " + guard.Guards + "회",
                16,
                nabelTeal,
                true);
            Label(new Rect(438, 610, 770, 25), "이 파티의 보스별 피해 비율과 실제 회복량을 표시합니다.", 12, Color.gray);
        }
    }
}
