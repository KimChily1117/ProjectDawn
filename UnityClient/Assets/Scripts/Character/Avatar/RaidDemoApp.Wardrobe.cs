using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // PC avatar import (user 2026-11-19: "아바타 파츠 좀 오래걸려도 많이 조합할수있게 넣어줘 레어아바타는 필수 포함!"):
    //  one PC wardrobe for both jobs -- Berserker = bk (Art/berserker + AvatarImport + AvatarPc/swordman), Muse = AvatarPc/archer
    //  (Tools/ImportPcAvatarParts.py). Cells show the ORIGINAL item icon (AvatarPc/<job>/icons/<part>, 30 px cells of the 28 px
    //  item/avatar/<job>/<pre>_a<part>.img frames); only the worn look in the preview loads real part atlases. Filter tabs
    //  (전체 / 레어 / 상급 / 기타 / 깊이 미확인) + name/code search; lists are rebuilt only when job, part, filter or search change.
    //  Rare (raw .equ [grade] 3; the grade label mapping is 미확인) = violet name / cell frame as requested by the user.
    //  zGuess = a layer with a provisional depth ("깊이 미확인", Research/pc-avatar-import-20261119/depth_unverified.txt).
    //  Closing the wardrobe destroys every avatar part atlas the current looks do not draw (ReleaseWardrobeAtlases).
    public sealed partial class RaidDemoApp
    {
        sealed class WardrobeEntry
        {
            public string Code, Label, Search;
            public BkOption Option;
            public BkWeapon Weapon;
            public BkPart Part;
            public bool Rare, Guess;
            public Texture2D WeaponIcon;
            public bool WeaponIconTried;
            public JobAvatarOption JobOption;
            public JobAvatarPart JobPart; // the three new jobs (RaidDemoApp.ImportedAvatars.cs)
        }
        // 2026-11-29 (user): the three new jobs use this wardrobe too -- their 8 parts, names as in the Berserker window
        // 2026-12-01 full extraction: the new jobs' skin avatars are a wardrobe part too ("|skin:<code>" after the look prefix)
        // 2026-12-01 (user: "무기 선택은 내가 하나 고를수있게"): + the weapon part, the job's original weapon looks (Tools/ImportJobWeaponLooks.py,
        //  catalog part "weapon"). Equipping a weapon sets its own look (server EquipmentAppearance); a pick here wins until the next equip.
        static readonly string[] JobWardrobeParts = { "weapon", "skin", "hair", "cap", "face", "neck", "coat", "belt", "pants", "shoes" };
        string[] WardrobeParts => IsImportedJob(LocalJob) ? JobWardrobeParts : PartOrder;

        static string JobPartLabel(string part)
        {
            if (part == "skin")
            {
                return "피부";
            }

            if (part == "weapon")
            {
                return "무기";
            }

            int i = Array.IndexOf(JobAvatarParts, part);
            return i >= 0 ? JobAvatarLabels[i] : part;
        }

        string WardrobePartName(string part)
        {
            if (IsImportedJob(LocalJob))
            {
                return JobPartLabel(part);
            }

            return PartName(part);
        }
        string WardrobeJobBasic => JobDefaultLook(LocalJob);

        // the local look of a new job, or its basic look when the stored one belongs to another job
        string WardrobeJobLook()
        {
            string basic = WardrobeJobBasic;
            return localLook != null && (localLook == basic || localLook.StartsWith(basic + "|", StringComparison.Ordinal))
                ? localLook
                : basic;
        }
        readonly Dictionary<string, Texture2D> jobPartIcons = new Dictionary<string, Texture2D>();

        Texture2D JobPartIconSheet(JobAvatarCatalog catalog, JobAvatarPart part, JobAvatarOption option)
        {
            bool bulk = option.layers != null && option.layers.Length > 0 && option.layers[0].resource.IndexOf('@') >= 0;

            if (!bulk)
            {
                if (catalog.icons == null && !jobPartIcons.ContainsKey("#base"))
                {
                    try
                    {
                        catalog.icons = ReadJobAvatarTexture(JobAvatarPrefix + JobKey(LocalJob) + "/icons");
                    }
                    catch
                    {
                        jobPartIcons["#base"] = null;
                    }
                }

                return catalog.icons;
            }

            string path = part.iconPath
                ?? (part.iconPath = JobAvatarPrefix + JobKey(LocalJob) + "/" + part.part + "-icons"); // no per-cell string
            if (!jobPartIcons.TryGetValue(path, out var tex))
            {
                try
                {
                    tex = ReadJobAvatarTexture(path);
                }
                catch
                {
                    tex = null;
                }

                jobPartIcons[path] = tex;
            }

            return tex;
        }

        List<WardrobeEntry> JobWardrobeAll(string part)
        {
            var list = new List<WardrobeEntry>();
            var catalog = JobAvatars(LocalJob);

            if (catalog == null)
            {
                return list;
            }

            var p = Array.Find(catalog.parts, x => x.part == part);

            if (p == null)
            {
                return list;
            }

            string name = JobPartLabel(part), jobKey = JobKey(LocalJob);

            foreach (var o in p.options)
            {
                string label = o.code == p.defaultCode
                    ? (o.code.Length == 0 ? "해제" : "기본 " + name)
                    : !string.IsNullOrEmpty(o.name) ? o.name : name + " " + o.code;
                bool guess = o.zGuess;

                if (!guess && o.layers != null)
                {
                    foreach (var l in o.layers)
                    {
                        if (l.zGuess)
                        {
                            guess = true;
                            break;
                        }
                    }
                }

                list.Add(new WardrobeEntry
                {
                    Code = o.code ?? "",
                    Label = label,
                    Search = (label + " " + o.code + " " + o.name).ToLowerInvariant() + AvatarSearchExtra(jobKey, part, o.code),
                    JobOption = o,
                    JobPart = p,
                    Rare = o.tier == "rare",
                    Guess = guess
                });
            }

            return list;
        }
        static readonly Color RareViolet = new Color(.70f, .42f, 1f), GuessOrange = new Color(1f, .62f, .2f);
        static readonly string[] WardrobeFilterNames = { "전체", "레어", "상급", "기타", "깊이?" };
        // per job (0 Berserker, 1 Muse): part -> entries; the shown list remembers what it was built for (no per-frame strings)
        readonly Dictionary<string, List<WardrobeEntry>>[] wardrobeAll =
        {
            new Dictionary<string, List<WardrobeEntry>>(),
            new Dictionary<string, List<WardrobeEntry>>(),
            new Dictionary<string, List<WardrobeEntry>>()
        };
        int WardrobeJobIndex => IsImportedJob(LocalJob) ? 10 + (int)LocalJob : WardrobeMuse ? 1 : 0;
        readonly List<WardrobeEntry> wardrobeShown = new List<WardrobeEntry>();
        string wardrobeShownPart, wardrobeShownSearch, wardrobeSearch = "", wardrobeLookFor;
        int wardrobeFilter, wardrobeShownFilter = -1, wardrobeShownJob = -1;
        Dictionary<string, string> wardrobeLookParts = new Dictionary<string, string>();
        readonly Dictionary<string, Texture2D> wardrobeIcons = new Dictionary<string, Texture2D>();
        Dictionary<string, string> weaponIconByLook;
        WardrobeEntry wardrobeHover;
        bool wardrobeWasOpen;

        bool WardrobeMuse => LocalJob == CharacterJob.Muse;

        BkDoc WardrobeDoc()
        {
            if (WardrobeMuse)
            {
                LoadMusePc();
                return museAvatarCatalog ?? new BkDoc();
            }

            return bk;
        }

        // the full entry list of a part for the current job (cached)
        List<WardrobeEntry> WardrobeAll(string part)
        {
            bool muse = WardrobeMuse;
            bool imported = IsImportedJob(LocalJob);
            var cache = wardrobeAll[imported ? 2 : muse ? 1 : 0];

            if (imported && wardrobeImportedFor != LocalJob)
            {
                cache.Clear();
                wardrobeImportedFor = LocalJob;
            }

            List<WardrobeEntry> list;

            if (cache.TryGetValue(part, out list))
            {
                return list;
            }

            if (imported)
            {
                list = JobWardrobeAll(part);
                cache[part] = list;
                return list;
            }

            list = new List<WardrobeEntry>();
            var doc = WardrobeDoc();

            if (part == "weapon")
            {
                // weapon avatars are a later round: the Muse's weapon look follows the equipped bow (server), so only that one is listed
                if (muse)
                {
                    foreach (var w in doc.weapons ?? new BkWeapon[0])
                    {
                        if (w.code == WardrobeEquipped("weapon"))
                        {
                            list.Add(WeaponEntry(w));
                        }
                    }
                }
                else
                {
                    foreach (var w in doc.weapons ?? new BkWeapon[0])
                    {
                        list.Add(WeaponEntry(w));
                    }
                }
            }
            else
            {
                foreach (var p in doc.parts ?? new BkPart[0])
                {
                    if (p.part == part)
                    {
                        bool hasNone = false;

                        foreach (var o in p.options ?? new BkOption[0])
                        {
                            if (string.IsNullOrEmpty(o.code))
                            {
                                hasNone = true;
                            }

                            bool guess = o.zGuess;

                            if (!guess && o.layers != null)
                            {
                                foreach (var l in o.layers)
                                {
                                    if (l.zGuess)
                                    {
                                        guess = true;
                                        break;
                                    }
                                }
                            }

                            string label = string.IsNullOrEmpty(o.code)
                                ? "해제"
                                : !string.IsNullOrEmpty(o.name) ? o.name : p.name + " " + o.code;
                            list.Add(new WardrobeEntry
                            {
                                Code = o.code ?? "",
                                Label = label,
                                Search = (label + " " + o.code).ToLowerInvariant() + AvatarSearchExtra(
                                    muse ? "archer" : "swordman",
                                    part,
                                    o.code),
                                Option = o,
                                Part = p,
                                Rare = o.tier == "rare",
                                Guess = guess
                            });
                        }

                        // the Muse may take an accessory part off (server allow list: "" for cap / face / neck / belt)
                        if (muse && !hasNone && (part == "cap" || part == "face" || part == "neck" || part == "belt"))
                        {
                            list.Insert(0, new WardrobeEntry { Code = "", Label = "해제", Search = "해제", Part = p });
                        }
                    }
                }
            }

            cache[part] = list;
            return list;
        }

        WardrobeEntry WeaponEntry(BkWeapon w)
        {
            string label = w.name + " " + w.code.Substring(w.code.IndexOf(':') + 1);
            return new WardrobeEntry { Code = w.code, Label = label, Search = (label + " " + w.code).ToLowerInvariant(), Weapon = w };
        }

        // filtered + searched list, rebuilt only when its key changes
        List<WardrobeEntry> WardrobeShown(string part)
        {
            int job = WardrobeJobIndex;

            if (job == wardrobeShownJob
                && wardrobeFilter == wardrobeShownFilter
                && part == wardrobeShownPart
                && wardrobeSearch == wardrobeShownSearch)
            {
                return wardrobeShown;
            }

            wardrobeShownJob = job;
            wardrobeShownFilter = wardrobeFilter;
            wardrobeShownPart = part;
            wardrobeShownSearch = wardrobeSearch;
            wardrobeShown.Clear();
            string q = (wardrobeSearch ?? "").Trim().ToLowerInvariant();
            // all digits = an item id (prefix of any original .equ id of the option) or a code; otherwise name / code text
            bool numeric = q.Length > 0;

            foreach (char c in q)
            {
                if (c < '0' || c > '9')
                {
                    numeric = false;
                    break;
                }
            }

            string idToken = numeric ? AvatarIdToken + q : null;

            foreach (var e in WardrobeAll(part))
            {
                if (numeric)
                {
                    if (e.Code.IndexOf(q, StringComparison.Ordinal) < 0 && e.Search.IndexOf(idToken, StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }
                }
                else if (q.Length > 0 && e.Search.IndexOf(q, StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                string tier = e.Option != null ? e.Option.tier : e.JobOption != null ? e.JobOption.tier : null;

                if (wardrobeFilter == 1 && !e.Rare)
                {
                    continue;
                }

                if (wardrobeFilter == 2 && tier != "advanced")
                {
                    continue;
                }

                if (wardrobeFilter == 3 && (e.Rare || tier == "advanced"))
                {
                    continue;
                }

                if (wardrobeFilter == 4 && !e.Guess)
                {
                    continue;
                }

                wardrobeShown.Add(e);
            }

            return wardrobeShown;
        }
        // part -> worn code of the local look (Muse: default parts filled in); recomputed only when the look changes
        CharacterJob wardrobeImportedFor = (CharacterJob)(-1);
        string wardrobeJobLookFor;
        Dictionary<string, string> wardrobeJobLookParts = new Dictionary<string, string>();

        string WardrobeEquipped(string part)
        {
            if (IsImportedJob(LocalJob))
            {
                // parsed once per look (this runs for every cell every frame)
                string jobLook = WardrobeJobLook();

                if (!ReferenceEquals(wardrobeJobLookFor, jobLook))
                {
                    wardrobeJobLookFor = jobLook;
                    wardrobeJobLookParts = ParseLook(jobLook);
                }

                string worn;

                if (wardrobeJobLookParts.TryGetValue(part, out worn) && !(part == "skin" && worn == "default"))
                {
                    return worn;
                }

                var catalog = JobAvatars(LocalJob);
                var p = catalog == null ? null : Array.Find(catalog.parts, x => x.part == part);
                return p != null ? p.defaultCode ?? "" : "";
            }

            if (!ReferenceEquals(wardrobeLookFor, localLook))
            {
                wardrobeLookFor = localLook;
                wardrobeLookParts = IsMuseLook(localLook) ? MuseLookParts(localLook) : ParseLook(localLook);

                if (IsMuseLook(localLook))
                {
                    string w;
                    var given = ParseLook(localLook);
                    wardrobeLookParts["weapon"] = given.TryGetValue("weapon", out w) ? w : MuseDefaultBow;
                }

                wardrobeAll[1].Remove("weapon");
                wardrobeShownJob = -1; // the Muse weapon list is the worn bow only
            }

            string code;
            return wardrobeLookParts.TryGetValue(part, out code) ? code : "";
        }

        WardrobeEntry WardrobeWorn(string part)
        {
            string code = WardrobeEquipped(part);

            foreach (var e in WardrobeAll(part))
            {
                if (e.Code == code)
                {
                    return e;
                }
            }

            return null;
        }

        Texture2D WardrobeIconSheet(BkPart part)
        {
            if (part == null || string.IsNullOrEmpty(part.iconRes))
            {
                return null;
            }

            Texture2D tex;

            if (wardrobeIcons.TryGetValue(part.iconRes, out tex))
            {
                return tex;
            }

            var data = Resources.Load<TextAsset>(part.iconRes);

            if (data != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

                if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref tex, data.bytes))
                {
                    Destroy(tex);
                    tex = null;
                }

                Resources.UnloadAsset(data);
            }

            wardrobeIcons[part.iconRes] = tex;
            return tex;
        }

        Texture2D WeaponLookIcon(WardrobeEntry e)
        {
            if (e.WeaponIconTried)
            {
                return e.WeaponIcon;
            }

            e.WeaponIconTried = true;

            if (weaponIconByLook == null)
            {
                weaponIconByLook = new Dictionary<string, string>();
                var cat = flowCatalog;

                if (cat == null)
                {
                    var text = Resources.Load<TextAsset>("DawnEquipment/catalog");

                    if (text != null)
                    {
                        cat = JsonUtility.FromJson<EquipmentCatalog>(text.text);
                    }
                }

                if (cat != null && cat.weapons != null)
                {
                    foreach (var d in cat.weapons)
                    {
                        if (!string.IsNullOrEmpty(d.appearanceWeapon)
                            && !string.IsNullOrEmpty(d.iconPath)
                            && !weaponIconByLook.ContainsKey(d.appearanceWeapon))
                        {
                            weaponIconByLook[d.appearanceWeapon] = d.iconPath;
                        }
                    }
                }
            }

            string path;

            if (weaponIconByLook.TryGetValue(e.Code, out path))
            {
                e.WeaponIcon = DnfRaidDemo.RaidDemoApp.LoadContentTexture(path);
            }

            return e.WeaponIcon;
        }

        // one wardrobe cell: the original item icon; an option without one (legacy / Art-only) falls back to its first-pose layers
        void DrawWardrobeCell(WardrobeEntry e, Rect box)
        {
            if (e.JobOption != null)
            {
                var o = e.JobOption;

                if (o.icon < 0 || string.IsNullOrEmpty(o.code))
                {
                    // 2026-12-11 (user: "아이콘하고 아이템 비어보이게하지말아줘"): a part without an item icon (the job's default 0000 part) shows
                    //  its own original picture like the Berserker cells below, not its code
                    if (!string.IsNullOrEmpty(o.code) && o.layers != null && o.layers.Length > 0)
                    {
                        DrawLayersInBox(o.layers, box, 39);
                    }
                    else
                    {
                        Label(box, o.code.Length == 0 ? "해제" : o.code, 8, originalText, false, TextAnchor.MiddleCenter);
                    }

                    return;
                }

                var tex = JobPartIconSheet(JobAvatars(LocalJob), e.JobPart, o);

                if (tex == null)
                {
                    Label(box, o.code, 8, originalText, false, TextAnchor.MiddleCenter);
                    return;
                }

                int columns = tex.width / 48, rows = tex.height / 48;

                if (columns <= 0 || rows <= 0)
                {
                    return;
                }

                WorldDraw.DrawTextureWithTexCoords(
                    box,
                    tex,
                    new Rect((o.icon % columns) / (float)columns, 1 - (o.icon / columns + 1) / (float)rows, 1f / columns, 1f / rows));
                return;
            }

            if (e.Weapon != null)
            {
                var icon = WeaponLookIcon(e);

                if (icon != null)
                {
                    WorldDraw.DrawTexture(box, icon, ScaleMode.ScaleToFit);
                }
                else
                {
                    DrawLayersInBox(e.Weapon.layers, box, 39);
                }

                return;
            }

            if (e.Option == null || string.IsNullOrEmpty(e.Code))
            {
                Label(box, "해제", 9, originalText, false, TextAnchor.MiddleCenter);
                return;
            }

            var sheet = e.Option.icon >= 0 ? WardrobeIconSheet(e.Part) : null;

            if (sheet != null && e.Part.iconCols > 0 && e.Part.iconCell > 0)
            {
                int c = e.Option.icon, cell = e.Part.iconCell;
                float x = c % e.Part.iconCols * cell + 1, y = c / e.Part.iconCols * cell + 1, s = cell - 2;
                WorldDraw.DrawTextureWithTexCoords(
                    box,
                    sheet,
                    new Rect(x / sheet.width, 1f - (y + s) / sheet.height, s / sheet.width, s / sheet.height));
            }
            else if (e.Option.layers != null && e.Option.layers.Length > 0)
            {
                DrawLayersInBox(e.Option.layers, box, 39);
            }
            else
            {
                Label(box, e.Code, 8, originalText, false, TextAnchor.MiddleCenter);
            }
        }

        void WardrobeEquip(WardrobeEntry e)
        {
            if (WardrobeMuse && e.Weapon != null)
            {
                return; // the Muse's weapon look follows the equipped bow
            }

            if (e.JobPart != null)
            {
                // same look format as before: "job:<key>|skin:default" + the non-default parts in JobWardrobeParts order (a skin avatar
                //  is a later "|skin:<code>"; the prefix's "skin:default" is not repeated)
                var selection = ParseLook(WardrobeJobLook());

                if (e.Code == e.JobPart.defaultCode)
                {
                    selection.Remove(e.JobPart.part);
                }
                else
                {
                    selection[e.JobPart.part] = e.Code;
                }

                string next = WardrobeJobBasic;

                foreach (var key in JobWardrobeParts)
                {
                    if (selection.TryGetValue(key, out var code) && !(key == "skin" && code == "default"))
                    {
                        next += "|" + key + ":" + code;
                    }
                }

                ApplyJobAvatar(next);
                SyncLooks();
                int loaded = 0;

                foreach (var kv in sheets)
                {
                    if (kv.Key.StartsWith(JobAvatarPrefix, StringComparison.Ordinal))
                    {
                        loaded++;
                    }
                }

                if (loaded > 80)
                {
                    ReleaseWardrobeAtlases();
                }

                return;
            }

            Equip(inventoryTab, e.Code);
            SyncLooks();
        }

        void WardrobeDefaultLook()
        {
            if (IsImportedJob(LocalJob))
            {
                ApplyJobAvatar(WardrobeJobBasic);
                SyncLooks();
                return;
            }

            if (WardrobeMuse)
            {
                string w;
                var given = ParseLook(localLook);
                localLook = AppearanceMuseDefault + (given.TryGetValue("weapon", out w) && !string.IsNullOrEmpty(w) ? "|weapon:" + w : "");
            }
            else
            {
                localLook = JobDefaultLook(LocalJob);
            }

            if (flowMode)
            {
                FlowSendAppearance();
            }
            else
            {
                PlayerPrefs.SetString(LookPref, localLook);
                PlayerPrefs.Save();
            }

            SyncLooks();
        }

        string WardrobeGuessLetters(BkOption o)
        {
            if (o == null || o.layers == null)
            {
                return "";
            }

            string s = "";

            foreach (var l in o.layers)
            {
                if (l.zGuess)
                {
                    string r = l.resource;
                    int slash = r.LastIndexOf('/');
                    string f = r.Substring(slash + 1);
                    s += (s.Length > 0 ? ", " : "") + f.Substring(Math.Min(f.Length, o.code.Length));
                }
            }

            return s;
        }

        // side-panel texts, rebuilt only when the shown entry / the counts change (no per-frame strings)
        GUIStyle wardrobeWrap14, wardrobeWrap11;
        WardrobeEntry wardrobeInfoFor;
        bool wardrobeInfoSet;
        string wardrobeInfoName = "", wardrobeInfoLine = "", wardrobeInfoGuess = "";
        int wardrobeCountAll = -1, wardrobeCountShown = -1;
        string wardrobeCountShort = "", wardrobeCountLong = "";

        void WardrobeInfo(WardrobeEntry e)
        {
            if (wardrobeInfoSet && ReferenceEquals(e, wardrobeInfoFor))
            {
                return;
            }

            wardrobeInfoSet = true;
            wardrobeInfoFor = e;
            wardrobeInfoLine = "";
            wardrobeInfoGuess = "";

            if (e == null)
            {
                wardrobeInfoName = "기본 외형";
                return;
            }

            wardrobeInfoName = e.Rare ? "[레어] " + e.Label : e.Label;

            if (e.JobOption != null)
            {
                var jo = e.JobOption;
                wardrobeInfoLine = e.Code.Length == 0 ? "" : jo.id > 0
                    ? "코드 " + e.Code + "  ·  .equ " + jo.id + (jo.ids > 1
                        ? " 외 " + (jo.ids - 1)
                        : "") + "  ·  grade " + jo.grade + " / rarity " + (jo.rarity < 0
                        ? "-"
                        : jo.rarity.ToString()) + (jo.palette > 0
                        ? "  ·  팔레트 " + jo.palette
                        : "")
                    : "코드 " + e.Code + "  ·  " + JobName(LocalJob) + " 원본 아바타";

                if (e.Guess)
                {
                    wardrobeInfoGuess = "깊이 미확인 레이어가 있습니다  (임시 순서, 원작 화면과 대조 필요)";
                }

                // 2026-12-01 original hiding for the new jobs too (hide.json next to their catalog)
                if (e.JobPart != null && e.Code.Length > 0)
                {
                    string hides = AvatarHideText(JobKey(LocalJob), e.JobPart.part, e.Code);

                    if (hides.Length > 0)
                    {
                        wardrobeInfoLine += (wardrobeInfoLine.Length > 0 ? "  ·  " : "") + hides;
                    }
                }

                return;
            }

            var o = e.Option;

            if (o != null && !string.IsNullOrEmpty(o.tier))
            {
                wardrobeInfoLine = "코드 " + o.code + "  ·  .equ " + o.id + "  ·  grade " + o.grade + " / rarity " + (o.rarity < 0
                    ? "-"
                    : o.rarity.ToString()) + (o.palette > 0
                    ? "  ·  팔레트 " + o.palette
                    : "");
            }
            else if (e.Weapon != null)
            {
                wardrobeInfoLine = WardrobeMuse ? "무기 외형은 장착한 무기를 따릅니다." : "무기 외형 " + e.Code;
            }

            if (e.Guess)
            {
                wardrobeInfoGuess = "깊이 미확인 레이어: " + WardrobeGuessLetters(o) + "  (임시 순서, 원작 화면과 대조 필요)";
            }

            // 2026-11-21 original [tong avatar] / [hide equipment] (RaidDemoApp.AvatarHide.cs)
            if (o != null && e.Part != null)
            {
                string hides = AvatarHideText(WardrobeMuse ? "archer" : "swordman", e.Part.part, o.code);

                if (hides.Length > 0)
                {
                    wardrobeInfoLine += (wardrobeInfoLine.Length > 0 ? "  ·  " : "") + hides;
                }
            }
        }

        void WardrobeTexts(int all, int shown)
        {
            if (all == wardrobeCountAll && shown == wardrobeCountShown)
            {
                return;
            }

            wardrobeCountAll = all;
            wardrobeCountShown = shown;
            wardrobeCountShort = shown != all ? "보유 외형  " + all + "  ·  표시 " + shown : "보유 외형  " + all;
            wardrobeCountLong = shown != all ? "보유 외형 " + all + "종  ·  표시 " + shown + "종" : "보유 외형 " + all + "종";
        }

        // ---------- release when the wardrobe closes ----------
        bool WardrobeOpenNow => inventoryWindow && (!flowMode || flowWardrobe);

        void WardrobeTick()
        {
            bool open = WardrobeOpenNow;

            if (open == wardrobeWasOpen)
            {
                return;
            }

            wardrobeWasOpen = open;

            if (open)
            {
                Debug.Log("[WARDROBE] open job=" + JobName(LocalJob) + " sheets=" + sheets.Count + MemoryLine());
            }
            else
            {
                ReleaseWardrobeAtlases();
            }
        }

        static string MemoryLine()
        {
            return " monoMB=" + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20) + " allocatedMB=" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20)
                + " reservedMB=" + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20) + " gfxMB=" + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20);
        }

        static bool IsAvatarAtlas(string resource) => resource.StartsWith(JobAvatarPrefix, StringComparison.Ordinal)
            || resource.StartsWith("AvatarPc/", StringComparison.Ordinal)
            || resource.StartsWith("AvatarImport/", StringComparison.Ordinal)
            || resource.StartsWith("Art/avatar/", StringComparison.Ordinal);

        void KeepLook(string look, HashSet<string> keep)
        {
            foreach (var job in SelectableJobs)
            {
                if (!IsImportedJob(job) || look == null || !look.StartsWith("job:" + JobKey(job) + "|", StringComparison.Ordinal))
                {
                    continue;
                }

                var worn = JobLayers(job, look);

                if (worn != null)
                {
                    foreach (var layer in worn)
                    {
                        keep.Add(layer.resource);
                    }
                }

                return;
            }

            var layers = IsMuseLook(look) ? (MusePcReady ? MuseLayersFor(look) : null) : LayersFor(look);

            if (layers != null)
            {
                foreach (var l in layers)
                {
                    keep.Add(l.resource);
                }
            }
        }

        void ReleaseWardrobeAtlases()
        {
            var keep = new HashSet<string>();
            KeepLook(localLook, keep);

            if (musePcLayers != null)
            {
                foreach (var l in musePcLayers)
                {
                    keep.Add(l.resource);
                }
            }

            if (sim != null)
            {
                foreach (var p in sim.Players)
                {
                    if (p != null)
                    {
                        KeepLook(p.Look, keep);
                    }
                }
            }

            foreach (var p in flowPeople.Values)
            {
                if (p != null)
                {
                    KeepLook(p.Appearance, keep);
                }
            }

            var drop = new List<string>();

            foreach (var kv in sheets)
            {
                if (IsAvatarAtlas(kv.Key) && !keep.Contains(kv.Key))
                {
                    drop.Add(kv.Key);
                }
            }

            foreach (var key in drop)
            {
                var t = sheets[key].Texture;

                if (t != null)
                {
                    Destroy(t);
                }

                sheets.Remove(key);
            }

            int icons = 0;

            foreach (var t in wardrobeIcons.Values)
            {
                if (t != null)
                {
                    Destroy(t);
                    icons++;
                }
            }

            wardrobeIcons.Clear();
            wardrobeAll[0].Clear();
            wardrobeAll[1].Clear();
            wardrobeAll[2].Clear();
            wardrobeShownJob = -1;
            wardrobeShown.Clear();
            wardrobeHover = null;
            wardrobeInfoSet = false;

            foreach (var t in jobPartIcons.Values)
            {
                if (t != null)
                {
                    Destroy(t);
                }
            }

            jobPartIcons.Clear();

            foreach (var c in jobAvatarCatalogs.Values)
            {
                if (c != null && c.icons != null)
                {
                    Destroy(c.icons);
                    c.icons = null;
                }
            }

            if (jobSlotIcons != null)
            {
                Destroy(jobSlotIcons);
            }

            jobSlotIcons = null;
            jobIconPath = null;
            lookLayers.Clear();
            museLookLayers.Clear();
            ClearAvatarLooks(); // Phase 4.7: the AvatarLooks hold the same lists
            Resources.UnloadUnusedAssets();
            Debug.Log("[WARDROBE] close released=" + drop.Count + " icons=" + icons + " kept=" + keep.Count + " sheets=" + sheets.Count + MemoryLine());
        }

        // ---------- QA (--avatar-qa [--avatar-qa-set N] [--avatar-qa-hold S]) ----------
        // In town before the auto flow continues: wardrobe captures (all / rare filter), wear one full rare set (8 parts sharing the first two
        //  name words -- the grouping heuristic of Research/pc-avatars-20261119/rare_sets.py), capture the worn preview and a search, hold the
        //  window S seconds (FPS with the wardrobe open), close it (atlas release logged) and let the flow go on to the raid with that look.
        int avatarQaStage;
        float avatarQaAt;
        const int AvatarQaDone = 12;
        string avatarQaSetName;

        void AvQaNext(int stage)
        {
            avatarQaStage = stage;
            avatarQaAt = Time.unscaledTime;
        }

        bool RunAvatarQaTown()
        {
            var args = Environment.GetCommandLineArgs();

            if (Array.IndexOf(args, "--avatar-qa") < 0 || avatarQaStage >= AvatarQaDone)
            {
                return false;
            }

            if (flowAppearancePending || Time.realtimeSinceStartup - flowAt < 1.5f)
            {
                return true;
            }

            float age = Time.unscaledTime - avatarQaAt;

            switch (avatarQaStage)
            {
                case 0:
                    inventoryWindow = true;
                    flowWardrobe = true;
                    weaponCollectionOpen = false;
                    inventoryTab = "coat";
                    wardrobeFilter = 0;
                    wardrobeSearch = "";
                    inventoryScroll = Vector2.zero;
                    AvQaNext(1);
                    break;
                case 1:
                    if (age > 1.5f)
                    {
                        Capture("av-wardrobe-all.png");
                        AvQaNext(2);
                    }
                    break;
                case 2:
                    if (age > .3f)
                    {
                        wardrobeFilter = 1;
                        AvQaNext(3);
                    }
                    break;
                case 3:
                    if (age > 1.5f)
                    {
                        Capture("av-wardrobe-rare.png");
                        AvQaNext(4);
                    }
                    break;
                case 4:
                    if (age > .3f)
                    {
                        string look = RareSetLook(out avatarQaSetName);
                        FlowRecord("AvatarQaRequest set=" + avatarQaSetName + " look=" + look);

                        if (!string.IsNullOrEmpty(look))
                        {
                            localLook = look;
                            FlowSendAppearance();
                        }

                        AvQaNext(5);
                    }
                    break;
                case 5:
                    if (age > 2f)
                    {
                        FlowRecord("AvatarQaWorn set=" + avatarQaSetName + " look=" + localLook);
                        inventoryTab = "coat";
                        AvQaNext(6);
                    }
                    break;
                case 6:
                    if (age > 2f)
                    {
                        Capture("av-rare-worn.png");
                        AvQaNext(7);
                    }
                    break;
                case 7:
                    if (age > .3f)
                    {
                        inventoryTab = "cap";
                        wardrobeFilter = 0;
                        wardrobeSearch = AvatarQaSearchWord();
                        inventoryScroll = Vector2.zero;
                        AvQaNext(8);
                    }
                    break;
                case 8:
                    if (age > 1.5f)
                    {
                        Capture("av-search.png");
                        AvQaNext(9);
                    }
                    break;
                case 9:
                    {
                        float hold = 0;
                        float.TryParse(
                            Arg("--avatar-qa-hold", "0"),
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out hold);

                        if (age > hold)
                        {
                            wardrobeSearch = "";
                            inventoryWindow = false;
                            AvQaNext(10);
                        }
                    }
                    break;
                case 10:
                    if (age > 1.5f)
                    {
                        FlowRecord("AvatarQaDone look=" + localLook);
                        avatarQaStage = AvatarQaDone;
                        flowAt = Time.realtimeSinceStartup;
                    }
                    break;
            }

            return true;
        }

        string AvatarQaSearchWord()
        {
            if (string.IsNullOrEmpty(avatarQaSetName))
            {
                return "레어";
            }

            int space = avatarQaSetName.IndexOf(' ');
            return space > 0 ? avatarQaSetName.Substring(space + 1) : avatarQaSetName;
        }

        // a full rare set of the current job: the n-th (sorted) name group that covers all 8 non-skin parts
        string RareSetLook(out string setName)
        {
            setName = "";
            var doc = WardrobeDoc();

            if (doc.parts == null)
            {
                return null;
            }

            string[] wanted = { "hair", "cap", "face", "neck", "coat", "belt", "pants", "shoes" };
            var groups = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

            foreach (var p in doc.parts)
            {
                if (Array.IndexOf(wanted, p.part) < 0 || p.options == null)
                {
                    continue;
                }

                foreach (var o in p.options)
                {
                    if (o.tier != "rare" || string.IsNullOrEmpty(o.name) || o.layers == null || o.layers.Length == 0)
                    {
                        continue;
                    }

                    var w = o.name.Split(' ');

                    if (w.Length < 2)
                    {
                        continue;
                    }

                    string key = w[0] + " " + w[1];
                    Dictionary<string, string> g;

                    if (!groups.TryGetValue(key, out g))
                    {
                        groups[key] = g = new Dictionary<string, string>();
                    }

                    if (!g.ContainsKey(p.part))
                    {
                        g[p.part] = o.code;
                    }
                }
            }

            var full = new List<string>();

            foreach (var kv in groups)
            {
                if (kv.Value.Count == wanted.Length)
                {
                    full.Add(kv.Key);
                }
            }

            if (full.Count == 0)
            {
                return null;
            }

            int n;

            if (!int.TryParse(Arg("--avatar-qa-set", ""), out n))
            {
                n = 0;

                foreach (char c in flowAccount ?? "")
                {
                    n += c;
                }
            }

            setName = full[((n % full.Count) + full.Count) % full.Count];
            var map = ParseLook(IsMuseLook(localLook)
                ? MuseExplicitLook(localLook)
                : string.IsNullOrEmpty(localLook) ? bk.defaultLook ?? "" : localLook);

            foreach (var kv in groups[setName])
            {
                map[kv.Key] = kv.Value;
            }

            return JoinLook(map);
        }
    }
}
