using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-01 live-server character lookup (user 2026-11-30, memory neople-api-avatar-import.md):
    //  wardrobe ("아바타 정보" side panel) -> [캐릭터 조회] -> server + nickname -> the server asks the Neople Open API (the key stays on
    //  the server) -> nickname / server / job / adventure + worn avatars (clone looks included) -> job check against the current
    //  character -> [옷장에서 찾기] puts that look into the wardrobe search on its part tab; the user equips from the grid (no collect
    //  step). The panel takes the side panel's place, so the wardrobe grid on the right stays live while it is open.
    //  Window pieces = the original chrome/tab/button/slot frames already used by the wardrobe (RaidDemoApp.OriginalWindows.cs).
    public sealed partial class RaidDemoApp
    {
        bool liveLookupOpen, liveLookupPending, liveServerListOpen;
        int liveLookupRequest;
        string liveServerId = "cain", liveName = "", liveStatus = "";
        readonly List<LiveServer> liveServers = new List<LiveServer>();
        readonly List<LiveCharacter> liveResults = new List<LiveCharacter>();
        LiveCharacter liveCharacter;
        Vector2 liveResultScroll, liveSlotScroll;
        int liveWalk = -1; // "모두 찾기": index into the findable slots, -1 = not walking
        float liveLookupSentAt;

        // ---------------------------------------------------------------------------------------------------------------------
        // ADAPTER -- the only place that calls the wardrobe agent's functions (RaidDemoApp.Wardrobe.cs / AvatarIndex.cs are not edited here).
        // ---------------------------------------------------------------------------------------------------------------------
        enum LiveFind
        {
            Unknown, Found, Missing, NoPart
        }

        // wired 2026-12-01 to the wardrobe agent's API (RaidDemoApp.AvatarIndex.cs): WardrobeFindByName / WardrobeItemStatus.
        LiveFind LiveWardrobeFind(CharacterJob job, LiveAvatarSlot slot, out string part, out string status)
        {
            part = slot.Part;
            status = null;

            if (string.IsNullOrEmpty(part) || Array.IndexOf(WardrobeParts, part) < 0)
            {
                return LiveFind.NoPart;
            }

            if (job != LocalJob)
            {
                return LiveFind.Unknown;
            }

            string name = LiveLookName(slot);

            if (name.Length == 0)
            {
                return LiveFind.Missing;
            }

            if (WardrobeFindByName(job, name, out var found, out _))
            {
                if (!string.IsNullOrEmpty(found))
                {
                    part = found;
                }

                return LiveFind.Found;
            }

            status = WardrobeItemStatus(job, 0, name);
            return LiveFind.Missing;
        }

        // opens the wardrobe with this look in the search box; the wardrobe jumps to the matching part itself
        void LiveWardrobeSearch(string part, string query)
        {
            WardrobeSearchFor(query ?? "");
        }

        static string LiveNorm(string s) => new string((s ?? "").Where(ch => !char.IsWhiteSpace(ch)).ToArray()).ToLowerInvariant();

        // the look the slot shows: a clone avatar shows its clone, otherwise the item itself
        static string LiveLookName(LiveAvatarSlot slot) => !string.IsNullOrEmpty(slot.CloneItemName) ? slot.CloneItemName : slot.ItemName;

        // ---------------------------------------------------------------------------------------------------------------------
        // network
        // ---------------------------------------------------------------------------------------------------------------------
        void OpenLiveLookup()
        {
            if (net?.Dawn == null || flowMe == null)
            {
                return;
            }

            liveLookupOpen = true;
            liveServerListOpen = false;
            liveWalk = -1;

            if (liveServers.Count == 0 && !liveLookupPending)
            {
                SendLiveLookup(0, null, null);
            }
        }

        void SendLiveLookup(int action, string name, string characterId)
        {
            if (net?.Dawn == null)
            {
                return;
            }

            liveLookupPending = true;
            liveLookupSentAt = Time.unscaledTime;
            liveStatus = action == 0 ? "서버 목록을 불러오는 중…" : "조회 중…";
            net.Dawn.SendFlow(new C_LiveCharacterLookup
            {
                RequestId = ++liveLookupRequest,
                Action = action,
                ServerId = liveServerId ?? "",
                CharacterName = name ?? "",
                CharacterId = characterId ?? ""
            });
        }

        // called from RaidDemoApp.Flow.cs for S_LiveCharacterLookup
        void OnLiveLookup(S_LiveCharacterLookup answer)
        {
            if (answer.RequestId != liveLookupRequest)
            {
                return; // a stale answer
            }

            liveLookupPending = false;

            if (answer.Servers.Count > 0)
            {
                liveServers.Clear();
                liveServers.AddRange(answer.Servers.Select(s => s.Clone()));

                if (!liveServers.Any(s => s.ServerId == liveServerId))
                {
                    liveServerId = liveServers[0].ServerId;
                }
            }

            if (answer.Action == 1)
            {
                liveResults.Clear();
                liveCharacter = null;
                liveWalk = -1;
            }

            if (answer.Result == "Ok")
            {
                if (answer.Action == 1)
                {
                    liveResults.AddRange(answer.Characters.Select(c => c.Clone()));

                    if (liveResults.Count == 1)
                    {
                        liveCharacter = liveResults[0];
                    }
                }
                else if (answer.Action == 2 && answer.Characters.Count > 0)
                {
                    liveCharacter = answer.Characters[0].Clone();
                    liveWalk = -1;
                    int i = liveResults.FindIndex(c => c.CharacterId == liveCharacter.CharacterId);

                    if (i >= 0)
                    {
                        liveResults[i] = liveCharacter;
                    }
                }

                liveStatus = answer.Action == 0 ? "" : liveResults.Count > 1
                    && answer.Action == 1 ? liveResults.Count + "명을 찾았습니다. 캐릭터를 선택하세요." :
                    liveCharacter != null && !liveCharacter.DetailsLoaded ? "아바타 정보를 불러오지 못했습니다. 다시 선택하세요." : "";
            }
            else
            {
                liveStatus = LiveResultText(answer.Result);
            }

            liveSlotScroll = Vector2.zero;
        }

        static string LiveResultText(string result)
        {
            switch (result)
            {
                case "NotFound":
                    return "해당 서버에서 그 닉네임의 캐릭터를 찾지 못했습니다.";
                case "Busy":
                    return "잠시 후 다시 조회하세요.";
                case "RateLimited":
                    return "조회 요청이 많습니다. 10초 뒤 다시 시도하세요.";
                case "Timeout":
                    return "Neople 응답이 늦습니다. 다시 시도하세요.";
                case "Unavailable":
                    return "Neople 서버에 연결할 수 없습니다(점검 중일 수 있음).";
                case "NoKey":
                    return "서버에 Neople API 키가 설정되지 않았습니다.";
                case "BadRequest":
                    return "서버와 닉네임을 확인하세요.";
                default:
                    return "조회하지 못했습니다.";
            }
        }

        string LiveServerName(string id) => id == "all" ? "전체" : liveServers.FirstOrDefault(s => s.ServerId == id)?.ServerName ?? id;

        // original item-rarity colours (DNF item name colours)
        static Color LiveRarityColor(string rarity)
        {
            switch (rarity)
            {
                case "언커먼":
                    return new Color(.41f, .84f, .93f);
                case "레어":
                    return RareViolet;
                case "유니크":
                    return new Color(1f, 0f, 1f);
                case "레전더리":
                    return new Color(1f, .47f, 0f);
                case "에픽":
                    return new Color(1f, .71f, 0f);
                case "태초":
                    return new Color(.36f, 1f, .78f);
                default:
                    return Color.white;
            }
        }

        // why the looked-up character's avatars cannot be searched for the current character ("" = they can)
        string LiveJobBlock(LiveCharacter c)
        {
            if (c == null)
            {
                return "캐릭터를 선택하세요.";
            }

            if (c.Job < 0)
            {
                return c.JobName + " " + c.JobGrowName + " - 이 프로젝트에서 플레이할 수 없는 직업이라 옷장에서 찾을 수 없습니다.";
            }

            if ((CharacterJob)c.Job != LocalJob)
            {
                return "직업이 다릅니다: 조회한 캐릭터는 " + JobName((CharacterJob)c.Job) + ", 현재 캐릭터는 " + JobName(LocalJob) + "입니다.";
            }

            if (!c.DetailsLoaded)
            {
                return "아바타 정보를 아직 받지 못했습니다.";
            }

            return "";
        }

        List<LiveAvatarSlot> LiveFindable(LiveCharacter c) => c == null ? new List<LiveAvatarSlot>() :
            c.Avatars.Where(s => !string.IsNullOrEmpty(s.Part) && Array.IndexOf(WardrobeParts, s.Part) >= 0 && LiveLookName(s).Length > 0)
                .ToList();

        // ---------------------------------------------------------------------------------------------------------------------
        // the panel (drawn in place of "아바타 정보"; returns true when it was drawn)
        // ---------------------------------------------------------------------------------------------------------------------
        // entry button, drawn by the wardrobe side panel next to "기본 외형으로"
        void DrawLiveLookupEntry(Rect r)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && net?.Dawn != null && flowMe != null && AtTown; // raid rooms drop flow packets
            if (OriginalActionButton(r, "캐릭터 조회"))
            {
                OpenLiveLookup();
            }

            GUI.enabled = enabled;
        }

        bool DrawLiveLookupPanel(Rect side)
        {
            if (!liveLookupOpen)
            {
                return false;
            }

            if (liveLookupPending && Time.unscaledTime - liveLookupSentAt > 12f)
            {
                liveLookupPending = false;
                liveStatus = LiveResultText("Timeout");
            }

            if (OriginalChrome(side, "캐릭터 조회"))
            {
                liveLookupOpen = false;
                liveServerListOpen = false;
                return true;
            }

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !liveServerListOpen; // the open server list is drawn last; nothing under it takes clicks
            float x = side.x + 14, w = side.width - 28;

            // search row
            Label(new Rect(x, side.y + 36, 44, 24), "서버", 13, originalText, false, TextAnchor.MiddleLeft);
            var serverBox = new Rect(x + 46, side.y + 36, 104, 24);

            if (OriginalTab(serverBox, LiveServerName(liveServerId) + "  ▼", true) && !liveLookupPending)
            {
                liveServerListOpen = true;
            }

            Label(new Rect(x + 160, side.y + 36, 54, 24), "닉네임", 13, originalText, false, TextAnchor.MiddleLeft);
            // Enter in the nickname box searches (read before the TextField sees the key)
            bool enter = Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == "LiveLookupName";
            GUI.SetNextControlName("LiveLookupName");
            liveName = GUI.TextField(
                new Rect(x + 212, side.y + 36, w - 212, 24),
                liveName ?? "",
                12,
                Style(13, Color.white, false, TextAnchor.MiddleLeft, true));
            GUI.enabled = enabled && !liveServerListOpen && !liveLookupPending && liveName.Trim().Length > 0;
            bool search = OriginalActionButton(new Rect(x + w - 90, side.y + 66, 90, 26), "검색");

            if (enter && GUI.enabled)
            {
                search = true;
                Event.current.Use();
            }

            if (search)
            {
                SendLiveLookup(1, liveName.Trim(), null);
            }

            GUI.enabled = enabled && !liveServerListOpen;
            Label(new Rect(x, side.y + 66, w - 96, 26), liveLookupPending ? "조회 중…" : liveStatus, 12, cyan, false, TextAnchor.MiddleLeft);

            float y = side.y + 98;

            // several hits (server "전체"): pick one
            if (liveResults.Count > 1)
            {
                OriginalPiece("chrome", 15, new Rect(x, y, w, 21));
                Label(new Rect(x + 6, y, w - 12, 21), "검색 결과 " + liveResults.Count, 11, gold, true);
                var view = new Rect(x, y + 22, w, 104);
                liveResultScroll = GUI.BeginScrollView(
                    view,
                    liveResultScroll,
                    new Rect(0, 0, w - 16, Mathf.Max(view.height, liveResults.Count * 26)));

                for (int i = 0; i < liveResults.Count; i++)
                {
                    var c = liveResults[i];
                    var row = new Rect(0, i * 26, w - 16, 24);
                    bool picked = liveCharacter != null && liveCharacter.CharacterId == c.CharacterId;
                    OriginalPiece("chrome", picked ? 13 : 15, row);
                    Label(new Rect(row.x + 6, row.y, 120, 24), c.CharacterName, 12, Color.white, picked, TextAnchor.MiddleLeft);
                    Label(
                        new Rect(row.x + 126, row.y, row.width - 130, 24),
                        c.ServerName + " · Lv" + c.Level + " · " + c.JobGrowName,
                        11,
                        originalText,
                        false,
                        TextAnchor.MiddleLeft);

                    if (GUI.Button(row, GUIContent.none, GUIStyle.none) && !liveLookupPending)
                    {
                        liveCharacter = c;
                        liveWalk = -1;

                        if (!c.DetailsLoaded)
                        {
                            liveServerId = c.ServerId;
                            SendLiveLookup(2, null, c.CharacterId);
                        }
                    }
                }

                GUI.EndScrollView();
                y += 132;
            }

            var ch = liveCharacter;

            if (ch != null)
            {
                // character card
                OriginalPiece("chrome", 15, new Rect(x, y, w, 21));
                Label(new Rect(x + 6, y, w - 12, 21), "조회한 캐릭터", 11, gold, true);
                Label(new Rect(x + 4, y + 24, w - 8, 22), ch.CharacterName, 16, Color.white, true);
                Label(
                    new Rect(x + 4, y + 46, w - 8, 18),
                    ch.ServerName + " 서버 · Lv " + ch.Level + " · " + ch.JobName + " " + ch.JobGrowName,
                    12,
                    originalText);
                string adventure = string.IsNullOrEmpty(ch.AdventureName) ? "모험단 정보 없음" : "모험단 " + ch.AdventureName;

                if (!string.IsNullOrEmpty(ch.GuildName))
                {
                    adventure += " · 길드 " + ch.GuildName;
                }

                Label(new Rect(x + 4, y + 64, w - 8, 18), adventure, 12, originalText);
                string block = LiveJobBlock(ch);
                Label(new Rect(x + 4, y + 84, w - 8, 18), block.Length == 0
                    ? "직업 일치 · " + JobName(LocalJob) + " 옷장에서 찾을 수 있습니다."
                    : block, 11,
                    block.Length == 0 ? new Color(.25f, 1f, .5f) : GuessOrange);
                y += 106;

                // worn avatar slots
                OriginalPiece("chrome", 15, new Rect(x, y, w, 21));
                Label(new Rect(x + 6, y, w - 12, 21), "착용 아바타 " + ch.Avatars.Count, 11, gold, true);
                var listView = new Rect(x, y + 22, w, side.yMax - 52 - (y + 22));
                const float rowH = 40;
                liveSlotScroll = GUI.BeginScrollView(
                    listView,
                    liveSlotScroll,
                    new Rect(0, 0, w - 16, Mathf.Max(listView.height, ch.Avatars.Count * rowH)));

                for (int i = 0; i < ch.Avatars.Count; i++)
                {
                    var s = ch.Avatars[i];
                    var row = new Rect(0, i * rowH, w - 16, rowH - 2);

                    if (row.yMax < liveSlotScroll.y || row.y > liveSlotScroll.y + listView.height)
                    {
                        continue;
                    }

                    bool walking = liveWalk >= 0 && LiveFindable(ch).IndexOf(s) == liveWalk;
                    OriginalPiece("chrome", walking ? 13 : 15, new Rect(row.x, row.y, row.width, row.height));
                    Label(new Rect(row.x + 4, row.y + 1, 72, 18), s.SlotName.Replace(" 아바타", ""), 11, originalText);
                    string look = LiveLookName(s);
                    Label(
                        new Rect(row.x + 76, row.y + 1, row.width - 146, 18),
                        ShortOriginalName(look, row.width - 150, 12),
                        12,
                        LiveRarityColor(s.Rarity),
                        false);
                    string sub = !string.IsNullOrEmpty(s.CloneItemName)
                        ? "클론 · " + ShortOriginalName(s.ItemName, row.width - 190, 10)
                        : s.Rarity;
                    string status = null;
                    var find = block.Length == 0 ? LiveWardrobeFind((CharacterJob)ch.Job, s, out _, out status) : LiveFind.Unknown;
                    string mark = find == LiveFind.Found ? "옷장에 있음" : find == LiveFind.NoPart ? "옷장 부위 없음" :
                        find == LiveFind.Missing ? (status == null || status == "unknown" ? "옷장에 없음" : "옷장에 없음 (" + status + ")") : "";
                    Label(new Rect(row.x + 76, row.y + 19, row.width - 146, 17), sub + (mark.Length > 0 ? "  ·  " + mark : ""), 10,
                        find == LiveFind.Found ? cyan : find == LiveFind.Missing ? GuessOrange : originalText);
                    GUI.enabled = enabled && !liveServerListOpen && block.Length == 0 && find != LiveFind.NoPart && look.Length > 0;

                    if (OriginalActionButton(new Rect(row.xMax - 66, row.y + 7, 64, 24), "찾기"))
                    {
                        LiveWardrobeSearch(s.Part, look);
                    }

                    GUI.enabled = enabled && !liveServerListOpen;
                }

                GUI.EndScrollView();

                // all slots, one part at a time (the wardrobe search shows one part)
                var all = LiveFindable(ch);
                GUI.enabled = enabled && !liveServerListOpen && block.Length == 0 && all.Count > 0;
                string walkLabel = liveWalk < 0
                    ? "옷장에서 모두 찾기"
                    : liveWalk + 1 < all.Count ? "다음 부위 (" + (liveWalk + 2) + "/" + all.Count + ")" : "처음부터 (" + all.Count + "개)";

                if (OriginalActionButton(new Rect(x, side.yMax - 44, 200, 30), walkLabel))
                {
                    liveWalk = liveWalk < 0 || liveWalk + 1 >= all.Count ? 0 : liveWalk + 1;
                    LiveWardrobeSearch(all[liveWalk].Part, LiveLookName(all[liveWalk]));
                }

                GUI.enabled = enabled && !liveServerListOpen;
            }
            else if (liveResults.Count == 0)
            {
                WrapLabel(new Rect(x, y + 4, w, 120),
                    "본섭(라이브 서버) 캐릭터의 서버와 닉네임을 입력하면 착용 중인 아바타를 보여 줍니다.\n" +
                    "현재 캐릭터와 직업이 같으면 [찾기]로 그 아바타를 옷장 검색에 띄우고, 옷장에서 골라 착용하세요.\n" +
                    "조회는 Neople Open API를 통해 서버가 대신 수행합니다.", 12, originalText);
            }

            if (OriginalActionButton(new Rect(side.xMax - 14 - 130, side.yMax - 44, 130, 30), "아바타 정보로"))
            {
                liveLookupOpen = false;
                liveServerListOpen = false;
            }

            GUI.enabled = enabled;

            // the server list, last so it lies over everything else
            if (liveServerListOpen)
            {
                var list = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("all", "전체") };
                list.AddRange(liveServers.Select(s => new KeyValuePair<string, string>(s.ServerId, s.ServerName)));
                var box = new Rect(serverBox.x, serverBox.yMax + 1, serverBox.width, list.Count * 23 + 2);
                Fill(box, new Color(.025f, .025f, .028f, .98f));

                if (Event.current.type == EventType.MouseDown
                    && !box.Contains(Event.current.mousePosition)
                    && !serverBox.Contains(Event.current.mousePosition))
                {
                    liveServerListOpen = false;
                    Event.current.Use();
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var r = new Rect(box.x + 1, box.y + 1 + i * 23, box.width - 2, 22);

                    if (OriginalTab(r, list[i].Value, list[i].Key == liveServerId))
                    {
                        liveServerId = list[i].Key;
                        liveServerListOpen = false;
                    }
                }

                if (liveServers.Count == 0)
                {
                    Label(new Rect(box.x, box.yMax + 2, 200, 18), "서버 목록을 받는 중…", 11, originalText);
                }
            }

            return true;
        }
    }
}
