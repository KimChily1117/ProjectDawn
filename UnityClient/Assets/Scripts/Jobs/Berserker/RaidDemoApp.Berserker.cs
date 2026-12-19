using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // Berserker presentation: layered avatar, skill effects, DNF-style skill HUD, skill window and
    // inventory. All of it reads simulation snapshots only; combat stays in RaidSimulation.
    public sealed partial class RaidDemoApp
    {
        // PC avatar import (2026-11-19, Tools/ImportPcAvatarParts.py): zGuess = provisional depth ("깊이 미확인"); option name / tier and the raw
        //  .equ [grade] / [rarity] (-1 = none; grade label mapping 미확인), id = first .equ id, icon = cell of the part's original icon sheet
        //  (AvatarPc/<job>/icons/<part>, -1 = none); a layer without frames keeps its rows in the atlas file header (AvatarAtlasHeader).
        // value: the layer's [layer variation] value when the catalog stores it (the three new jobs, Tools/ImportJobAvatarHideRules.py);
        //  0 = not stored (Berserker / Muse look it up from hide.json defaults by the letter in the resource name)
        // add (2026-12-01, Tools/ApplyJobWeaponDepth.py): a weapon glow layer (letter + digit 1) authored on an opaque black field = additive
        [Serializable]
        class BkLayer
        {
            public string resource;
            public int width, height, z;
            public int[] frames;
            public bool zGuess;
            public int value;
            public bool add;
        }

        [Serializable]
        class BkOption
        {
            public string code;
            public BkLayer[] layers;
            public string name, tier;
            public int grade = -1, rarity = -1, id, ids, palette, icon = -1;
            public bool zGuess;
        }

        [Serializable]
        class BkPart
        {
            public string part, name;
            public BkOption[] options;
            public int iconCols, iconCell, icons;
            [NonSerialized] public string iconRes;
        }

        [Serializable]
        class BkWeapon
        {
            public string code, kind, name;
            public BkLayer[] layers;
        }

        [Serializable]
        class BkEffect
        {
            public string id, resource, blendHint;
            public int width, height, frameCount;
            public float fps, canvasWidth, canvasHeight, scale;
            public float[] anchor;
            public int[] frames;
            // v130: original ANI timing -- atlas frame per step and its DELAY (s); once = hold the last frame instead of looping
            public int[] sequence;
            public float[] durations;
            public bool once;
            public bool loop; // v133c composed manifests (AlsCompose) record whether the source stack loops
            // v130 mob attack clips: start of the source hit frame (s), from the action's [FRAME] trigger
            public float hit;
        }

        [Serializable]
        class BkUi
        {
            public string name, resource;
            public int[] frames;
        }

        [Serializable]
        class BkClip
        {
            public string name;
            public int[] frames;
            public float[] durations, originX, originY, scaleX, scaleY;
        }

        [Serializable]
        class BkCut
        {
            public string id, resource;
            public float fps;
            public int[] sizes;
        }

        [Serializable]
        class BkFrenzy
        {
            public BkLayer back, front;
            public int[] poses, rearOnlyBodyFrames;
        }

        [Serializable]
        class BkBodyWeapon
        {
            public string effect;
            public int[] frames, frameOffsets;
            public float[] durations, offset;
        }

        [Serializable]
        class BkDoc
        {
            public string defaultLook;
            public float footX, footY;
            public BkPart[] parts;
            public BkWeapon[] weapons;
            public BkEffect[] effects;
            public BkUi[] ui;
            public BkClip[] skillClips;
            public BkCut[] cutscenes;
            public BkFrenzy frenzy;
            public BkBodyWeapon bloodSword;
        }

        // Atlas rows are flattened groups of 7: frame, atlasX, atlasY, w, h, canvasX, canvasY.
        sealed class Sheet
        {
            public Texture2D Texture;
            public int Width, Height;
            public int[] Rows;
            public readonly Dictionary<int, int> ByFrame = new Dictionary<int, int>();
            public int[] Order;
            public float ErgonRetireAfter;
            public bool UseUnnoted; // 2026-12-06: built by a pool ready callback; its first GetSheet is the first real use (NoteAtlasUse)
        }

        static readonly string[] PartOrder = { "weapon", "hair", "cap", "face", "neck", "coat", "pants", "belt", "shoes", "skin" };
        const string LookPref = "bk_look_v1", SlotPref = "bk_slots_v2";

        BkDoc bk;
        readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        readonly Dictionary<string, BkEffect> fx = new Dictionary<string, BkEffect>();
        readonly Dictionary<string, List<BkLayer>> lookLayers = new Dictionary<string, List<BkLayer>>();
        string localLook;
        readonly SkillId[] slots = new SkillId[14];
        bool skillWindow, inventoryWindow;
        string inventoryTab = "weapon";
        int selectedSkill = (int)SkillId.BloodSword, draggingSkill = -1;
        Vector2 inventoryScroll;
        readonly Color blood = new Color(.86f, .12f, .1f);

        void LoadBerserker()
        {
            TextAsset text = Resources.Load<TextAsset>("Art/berserker");
            bk = text != null ? JsonUtility.FromJson<BkDoc>(text.text) : new BkDoc();
            NoIcons(bk);

            foreach (var extraPath in new[] { "AvatarImport/catalog", "AvatarPc/swordman/catalog" })
            {
                var extraText = Resources.Load<TextAsset>(extraPath);

                if (extraText != null)
                {
                    var extra = JsonUtility.FromJson<BkDoc>(extraText.text);
                    bool pc = extraPath.StartsWith("AvatarPc/", StringComparison.Ordinal);

                    if (pc)
                    {
                        SetIconResources(extra, "swordman");
                    }
                    else
                    {
                        NoIcons(extra);
                    }

                    var parts = new List<BkPart>(bk.parts ?? new BkPart[0]);

                    foreach (var part in extra.parts ?? new BkPart[0])
                    {
                        var target = parts.Find(x => x.part == part.part);

                        if (target == null)
                        {
                            parts.Add(part);
                        }
                        else
                        {
                            var options = new List<BkOption>(target.options);
                            var byCode = new Dictionary<string, BkOption>();

                            foreach (var o in options)
                            {
                                if (o.code != null && !byCode.ContainsKey(o.code))
                                {
                                    byCode[o.code] = o; // stage 2: ~900 options a part
                                }
                            }

                            foreach (var option in part.options)
                            {
                                BkOption same;

                                if (!byCode.TryGetValue(option.code ?? "", out same))
                                {
                                    same = null;
                                }
                                else if (option.code == null)
                                {
                                    same = null;
                                }

                                if (same == null && option.code != null)
                                {
                                    byCode[option.code] = option;
                                }

                                if (same == null)
                                {
                                    options.Add(option);
                                }
                                // the Art / AvatarImport option keeps its layers; the PC catalog gives it its name, grade and original icon
                                else if (pc && option.icon >= 0)
                                {
                                    same.name = option.name;
                                    same.tier = option.tier;
                                    same.grade = option.grade;
                                    same.rarity = option.rarity;
                                    same.id = option.id;
                                    same.ids = option.ids;
                                    same.icon = option.icon;
                                }
                            }

                            target.options = options.ToArray();

                            if (pc)
                            {
                                target.iconRes = part.iconRes;
                                target.iconCols = part.iconCols;
                                target.iconCell = part.iconCell;
                            }
                        }
                    }

                    bk.parts = parts.ToArray();

                    if (pc)
                    {
                        AddAvatarExtraOptions(bk, "swordman");
                    }

                    var weapons = new List<BkWeapon>(bk.weapons ?? new BkWeapon[0]);

                    foreach (var weapon in extra.weapons ?? new BkWeapon[0])
                    {
                        if (!weapons.Exists(x => x.code == weapon.code))
                        {
                            weapons.Add(weapon);
                        }
                    }

                    bk.weapons = weapons.ToArray();
                }
            }

            if (bk.effects != null)
            {
                foreach (BkEffect effect in bk.effects)
                {
                    fx[effect.id] = effect;
                }
            }

            // Skill clips are stretched over each skill's action duration.
            Art player;

            if (bk.skillClips != null && art.TryGetValue("player", out player))
            {
                var clips = new List<Clip>(player.clips);

                foreach (BkClip clip in bk.skillClips)
                {
                    float duration = 1f;

                    foreach (SkillDef def in SkillBook.All)
                    {
                        if (def.Clip == clip.name)
                        {
                            duration = def.Duration;
                        }
                    }

                    clips.Add(new Clip
                    {
                        name = clip.name,
                        frames = clip.frames,
                        durations = clip.durations,
                        fps = clip.frames.Length / Mathf.Max(.05f, duration)
                    });
                }

                for (int i = 0; i < RaidFrenzy.ComboCount; i++)
                {
                    clips.Add(new Clip
                    {
                        name = RaidFrenzy.Clip(i),
                        frames = RaidFrenzy.Frames[i],
                        durations = RaidFrenzy.FrameTimes[i],
                        fps = 20f
                    });
                }

                clips.Add(new Clip
                {
                    name = "pc_normalwave",
                    frames = RaidNormalWave.BodyFrames,
                    durations = RaidNormalWave.BodyTimes,
                    fps = 36f
                });
                clips.Add(new Clip
                {
                    name = RaidDashAttack.Clip,
                    frames = RaidDashAttack.Frames,
                    durations = RaidDashAttack.FrameTimes,
                    fps = 20f
                });
                player.clips = clips.ToArray();
            }

            localLook = StoredLook(LookPref);

            if (!LoadSlots())
            {
                DefaultSlots();
            }
        }

        static void NoIcons(BkDoc doc)
        {
            if (doc == null || doc.parts == null)
            {
                return;
            }

            foreach (var p in doc.parts)
            {
                if (p.options != null)
                {
                    foreach (var o in p.options)
                    {
                        if (o.tier == null)
                        {
                            o.icon = -1;
                        }
                    }
                }
            }
        }

        static void SetIconResources(BkDoc doc, string job)
        {
            if (doc == null || doc.parts == null)
            {
                return;
            }

            foreach (var p in doc.parts)
            {
                p.iconRes = p.icons > 0 ? "AvatarPc/" + job + "/icons/" + p.part : null;
            }
        }

        // ---------- look ----------
        static Dictionary<string, string> ParseLook(string look)
        {
            var map = new Dictionary<string, string>();

            if (string.IsNullOrEmpty(look))
            {
                return map;
            }

            foreach (string item in look.Split('|'))
            {
                int colon = item.IndexOf(':');

                if (colon > 0)
                {
                    map[item.Substring(0, colon)] = item.Substring(colon + 1);
                }
            }

            return map;
        }

        static string JoinLook(Dictionary<string, string> map)
        {
            var parts = new List<string>();

            foreach (var pair in map)
            {
                parts.Add(pair.Key + ":" + pair.Value);
            }

            return string.Join("|", parts.ToArray());
        }

        List<BkLayer> LayersFor(string look)
        {
            if (string.IsNullOrEmpty(look))
            {
                look = bk.defaultLook ?? "";
            }

            List<BkLayer> layers;

            if (lookLayers.TryGetValue(look, out layers))
            {
                return layers;
            }

            layers = new List<BkLayer>();
            Dictionary<string, string> map = ParseLook(look);
            var hidden = AvatarHiddenFor(
                "swordman",
                map); // 2026-11-21 original [hide equipment] / [hide layer] (tong skins, hair-hiding caps)
            if (bk.parts != null)
            {
                foreach (BkPart part in bk.parts)
                {
                    string code;

                    if (!map.TryGetValue(part.part, out code))
                    {
                        continue;
                    }

                    foreach (BkOption option in part.options)
                    {
                        if (option.code == code)
                        {
                            AddVisibleLayers(hidden, part.part, option, layers);
                        }
                    }
                }
            }

            string weapon;

            // v140: the PC look has no "no weapon" choice; an empty slot (older saves made while a Dawn item set the weapon) draws the default sword
            if ((!map.TryGetValue("weapon", out weapon) || string.IsNullOrEmpty(weapon)) && !string.IsNullOrEmpty(bk.defaultLook))
            {
                ParseLook(bk.defaultLook).TryGetValue("weapon", out weapon);
            }

            if (bk.weapons != null && !string.IsNullOrEmpty(weapon))
            {
                foreach (BkWeapon item in bk.weapons)
                {
                    if (item.code == weapon && !hidden.WeaponReplaced)
                    {
                        layers.AddRange(item.layers);
                    }
                }
            }

            layers.AddRange(hidden.Expand); // 2026-11-21 the tong skin's [expand ani] layers (RaidDemoApp.AvatarHide.cs)
            layers.Sort((a, b) => a.z.CompareTo(b.z));

            if (lookLayers.Count > 64)
            {
                lookLayers.Clear();
            }

            lookLayers[look] = layers;
            return layers;
        }

        void Equip(string part, string code)
        {
            // PC avatar import (2026-11-19): a Muse look is made explicit first ("skin:default" -> the default parts) so one part can change
            Dictionary<string, string> map = ParseLook(IsMuseLook(localLook) ? MuseExplicitLook(localLook) : localLook);
            map[part] = code;
            localLook = JoinLook(map);

            if (flowMode)
            {
                FlowSendAppearance();
            }
            else
            {
                PlayerPrefs.SetString(LookPref, localLook);
                PlayerPrefs.Save();
            }
        }

        string Equipped(string part)
        {
            string code;
            return ParseLook(localLook).TryGetValue(part, out code) ? code : "";
        }

        // Mobile removal round 1 (2026-11-19): a look saved in PlayerPrefs from the deleted DNFM wardrobes (job:swordsmanmobile|..., a
        //  Muse wardrobe look) is dropped on read; the PC default look is used instead. The server resets stored looks the same way.
        //  PC avatar import (2026-11-19): a Muse look with PC archer part codes (digits) is a real look now; the DNFM ones used "body0000" style
        //  codes and a weapon without "<kind>:" (the server checks every code against its allow list in any case).
        static bool IsMuseLook(string look) => !string.IsNullOrEmpty(look) && look.StartsWith("job:muse|", StringComparison.Ordinal);

        static bool IsRemovedMobileLook(string look)
        {
            if (string.IsNullOrEmpty(look))
            {
                return false;
            }

            if (look.StartsWith("job:swordsmanmobile|", StringComparison.Ordinal))
            {
                return true;
            }

            if (!IsMuseLook(look))
            {
                return false;
            }

            foreach (var kv in ParseLook(look))
            {
                if (kv.Key == "job")
                {
                    continue;
                }

                if (kv.Key == "weapon")
                {
                    if (kv.Value.IndexOf(':') <= 0)
                    {
                        return true;
                    }

                    continue;
                }

                if (kv.Key == "skin" && kv.Value == "default")
                {
                    continue;
                }

                foreach (char c in kv.Value)
                {
                    if (c < '0' || c > '9')
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        string StoredLook(string key)
        {
            string look = PlayerPrefs.GetString(key, bk.defaultLook ?? "");
            return IsRemovedMobileLook(look) ? bk.defaultLook ?? "" : look;
        }

        // Keep each player's look current: local edits apply instantly, the partner's arrives by network.
        void SyncLooks()
        {
            // An offline replay owns all of its recorded looks, including seat zero.
            if (forestReader != null || sim == null || net == null)
            {
                return;
            }

            if (net.IsDawn)
            {
                if (!flowMode && sim.Players.Count > net.LocalPlayerId)
                {
                    sim.Players[net.LocalPlayerId].Look = localLook;
                }

                return;
            }

            if (net.Role == NetworkRole.Client)
            {
                net.SetLocalLook(localLook);
                return;
            }

            sim.Looks[0] = localLook;

            if (sim.Players.Count > 0)
            {
                sim.Players[0].Look = localLook;
            }

            if (net.Role == NetworkRole.Host && sim.Players.Count > 1)
            {
                sim.Looks[1] = net.RemoteLook;
                sim.Players[1].Look = net.RemoteLook;
            }
        }

        // ---------- atlas drawing ----------
        Sheet GetSheet(string resource, int width, int height, int[] rows)
        {
            Sheet sheet;

            if (sheets.TryGetValue(resource, out sheet))
            {
                if (sheet.ErgonRetireAfter > 0) sheet.ErgonRetireAfter = Time.unscaledTime + 2f;
                if (sheet.UseUnnoted)
                {
                    sheet.UseUnnoted = false;
                    NoteAtlasUse(resource);
                }

                return sheet;
            }

            sheet = new Sheet
            {
                Texture = LoadAtlas(resource),
                Width = width,
                Height = height,
                Rows = rows ?? new int[0],
                UseUnnoted = atlasNoteDeferred
            };

            // Block padding extends the right and bottom only. The source
            // frame table is top-left based, so only UV denominators change.
            if (sheet.Texture != null && (sheet.Texture.format == TextureFormat.BC7 ||
                (sheet.Texture.format == TextureFormat.DXT5 && resource.StartsWith("Ergon/full/", StringComparison.Ordinal))))
            {
                sheet.Width = sheet.Texture.width;
                sheet.Height = sheet.Texture.height;
            }

            if (sheet.Rows.Length == 0)
            {
                int[] header;

                if (atlasHeaderRows.TryRemove(resource, out header))
                {
                    sheet.Rows = header;
                }
            }

            var order = new List<int>();

            for (int i = 0; i + 6 < sheet.Rows.Length; i += 7)
            {
                sheet.ByFrame[sheet.Rows[i]] = i;
                order.Add(sheet.Rows[i]);
            }

            sheet.Order = order.ToArray();
            sheets[resource] = sheet;
            return sheet;
        }

        // Atlases are stored as PNG bytes and decoded when a look or effect is first drawn.
        // v162 (user 2026-11-12: "스프라이트를 틈틈히 로딩... 병목이 생기는거같음"): every decode is timed and logged, so the log shows
        //  which atlases are still read in the middle of a fight ("combat") instead of on a loading screen ("quiet").
        static bool atlasLoadCombat;
        static int atlasLoadsCombat;
        static float atlasLoadCombatMs;

        static Texture2D LoadAtlas(string resource)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            NoteAtlasUse(resource);
            Texture2D loaded;
            bool pooled = TakePooledAtlas(resource, out loaded); // v162: decoded ahead on a worker thread
            if (!pooled)
            {
                loaded = LoadAtlasNow(resource);
                probeAtlases++;

                if (probeFirst == null)
                {
                    probeFirst = resource;
                }

                if (atlasLoadCombat && probeStack == null)
                {
                    probeStack = resource + " <- " + CompactStack();
                }
            }

            TextureKeys.Register(loaded, resource); // Phase 4.7: PartViews / the character preview name their original picture
            float ms = (float)watch.Elapsed.TotalMilliseconds;

            if (atlasLoadCombat && !pooled)
            {
                atlasLoadsCombat++;
                atlasLoadCombatMs += ms;
            }

            Debug.Log("[ATLAS_LOAD] " + (pooled ? "pool" : atlasLoadCombat ? "combat" : "quiet") + " ms=" + ms.ToString(
                "F1",
                System.Globalization.CultureInfo.InvariantCulture) + " size=" + (loaded != null
                ? loaded.width + "x" + loaded.height
                : "missing") + " frame=" + Time.frameCount + " res=" + resource);
            return loaded;
        }

        // who asked for an atlas that was not ready: the few script frames above LoadAtlas
        static string CompactStack()
        {
            var trace = new System.Diagnostics.StackTrace(2, false);
            var names = new List<string>();

            for (int i = 0; i < trace.FrameCount && names.Count < 7; i++)
            {
                var m = trace.GetFrame(i).GetMethod();

                if (m != null)
                {
                    names.Add(m.Name);
                }
            }

            return string.Join(" <- ", names);
        }

        static Texture2D LoadAtlasNow(string resource)
        {
            var probe = System.Diagnostics.Stopwatch.StartNew();

            if (resource.StartsWith(JobAvatarPrefix, StringComparison.Ordinal))
            {
                return ReadJobAvatarTexture(resource);
            }

            TextAsset data = Resources.Load<TextAsset>(resource);

            if (data == null)
            {
                return null;
            }

            byte[] png = data.bytes;
            probeReadMs += (float)probe.Elapsed.TotalMilliseconds;
            probe.Restart();
            png = AvatarAtlasHeader(resource, png);

            // 2026-12-07: a PNG larger than the GPU's texture limit is refused here (no texture, the sheet draws nothing) instead of being
            //  handed to LoadImage -- the same rule as the atlas pool's skip (RaidDemoApp.AtlasPool.cs FinishAtlas / TakePooledAtlas).
            if (png != null
                && png.Length >= 24
                && png[12] == (byte)'I'
                && png[13] == (byte)'H'
                && png[14] == (byte)'D'
                && png[15] == (byte)'R')
            {
                int pw = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19],
                    ph = png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23],
                    limit = SystemInfo.maxTextureSize;

                if (pw <= 0 || ph <= 0 || pw > limit || ph > limit)
                {
                    Resources.UnloadAsset(data);
                    Debug.Log("[ATLAS_LOAD] refused " + resource + " size=" + pw + "x" + ph + " limit=" + limit);
                    return null;
                }
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            bool redBlood = UsesRedBloodPalette(resource);

            if (!(redBlood ? texture.LoadImage(png, false) : LoadContentPng(ref texture, png, true)))
            {
                return null;
            }

            probeDecodeMs += (float)probe.Elapsed.TotalMilliseconds;

            if (redBlood)
            {
                ApplyRedBloodPalette(texture);
            }

            Resources.UnloadAsset(data);
            return texture;
        }

        // PC avatar import (2026-11-19): an AvatarPc part atlas = "DRW1" + int32 n + n int16 rows (frame, atlasX, atlasY, w, h, canvasX,
        //  canvasY)* + PNG (Tools/ImportPcAvatarParts.py), so catalog.json carries no frame rows. The rows wait here until GetSheet takes them.
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int[]> atlasHeaderRows = new System.Collections.Concurrent.ConcurrentDictionary<string, int[]>();

        static byte[] AvatarAtlasHeader(string resource, byte[] data)
        {
            if (data == null
                || data.Length < 8
                || data[0] != (byte)'D'
                || data[1] != (byte)'R'
                || data[2] != (byte)'W'
                || data[3] != (byte)'1')
            {
                return data;
            }

            int n = BitConverter.ToInt32(data, 4), off = 8 + 2 * n;

            if (n < 0 || off > data.Length)
            {
                return data;
            }

            var rows = new int[n];

            for (int i = 0; i < n; i++)
            {
                rows[i] = BitConverter.ToInt16(data, 8 + 2 * i);
            }

            atlasHeaderRows[resource] = rows;
            var png = new byte[data.Length - off];
            Buffer.BlockCopy(data, off, png, 0, png.Length);
            return png;
        }

        // Draws one atlas frame so that canvas point (originX, originY) lands on screen point "at".
        static void DrawRow(Sheet sheet, int row, Vector2 at, float originX, float originY, float scale, Color color)
        {
            if (sheet.Texture == null)
            {
                return;
            }

            int[] r = sheet.Rows;
            float w = r[row + 3], h = r[row + 4];
            var screen = new Rect(at.x + (r[row + 5] - originX) * scale, at.y + (r[row + 6] - originY) * scale, w * scale, h * scale);
            var uv = new Rect(r[row + 1] / (float)sheet.Width, 1f - (r[row + 2] + h) / sheet.Height, w / sheet.Width, h / sheet.Height);
            color.a *= drawAlphaScale; // v169: a retracted effect fades out (RaidDemoApp.FeedbackRetract.cs)
            GUI.color = color;
            WorldDraw.DrawTextureWithTexCoords(screen, sheet.Texture, uv);
            GUI.color = Color.white;
        }
        static float drawAlphaScale = 1f;

        const string WeaponFrenzy = "frenzy sword", WeaponBloodSword = "blood sword", WeaponOverkill = "overkill sword";

        void DrawAvatar(
            string look,
            int frame,
            Vector2 foot,
            float scale,
            int facing,
            Color color,
            bool frenzy = false,
            bool hideWeapon = false)
        {
            if (!string.IsNullOrEmpty(look) && look.StartsWith("job:muse|", StringComparison.Ordinal))
            {
                DrawMuseIdle(foot, scale, facing, color, false, look);
                return;
            }

            Matrix4x4 saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), foot);
            }

            bool rearSword = frenzy && bk.frenzy != null && bk.frenzy.rearOnlyBodyFrames != null
                            && Array.IndexOf(bk.frenzy.rearOnlyBodyFrames, frame) >= 0;

            // Phase 4.7: the frenzy sword pictures are the character's weapon effect, the layers its avatar (one AvatarLook: RaidDemoApp.AvatarLook.cs)
            if (frenzy)
            {
                using (ActorPass.Group(PartGroup.Weapon))
                {
                    DrawFrenzyLayer(frame, foot, scale, color, false);
                }
            }

            if (rearSword)
            {
                using (ActorPass.Group(PartGroup.Weapon))
                {
                    DrawFrenzyLayer(frame, foot, scale, color, true);
                }
            }

            var avatarLook = AvatarLookFor(CharacterJob.Berserker, look);
            var avatarLayers = avatarLook.Layers ?? LayersFor(look);
            var character = ActorPass.CurrentCharacter;

            if (character != null)
            {
                character.ShowLook(look, avatarLook.Look);
            }

            using (ActorPass.Group(PartGroup.Avatar))
            {
                foreach (BkLayer layer in avatarLayers)
                {
                    if (hideWeapon && layer.resource.IndexOf("/weapon/", StringComparison.Ordinal) >= 0)
                    {
                        continue; // Art / AvatarImport / AvatarPc weapons
                    }

                    Sheet sheet = GetSheet(layer.resource, layer.width, layer.height, layer.frames);
                    ActorPass.SetLabel(layer.resource);
                    int row;

                    if (sheet.ByFrame.TryGetValue(frame, out row))
                    {
                        DrawLayerRow(layer, sheet, row, foot, bk.footX, bk.footY, scale, color);
                    }
                }
            }

            if (frenzy && !rearSword)
            {
                using (ActorPass.Group(PartGroup.Weapon))
                {
                    DrawFrenzyLayer(frame, foot, scale, color, true);
                }
            }

            if (frenzy && character != null && character.Weapon != null)
            {
                character.Weapon.Show(WeaponFrenzy);
            }

            GUI.matrix = saved;
        }

        bool HasBloodSword(PlayerState p, float age)
        {
            return RaidMotion.BloodSwordWeapon(p, age) && bk.bloodSword != null
                && fx.ContainsKey(bk.bloodSword.effect);
        }

        // sword_normal.img uses a 281x142 local canvas, aligned with the 500x500 body canvas.
        // It replaces the equipped weapon during this action; it is not a free-running world FX.
        void DrawBloodSword(PlayerState p, Vector2 foot, Color tint, float age)
        {
            if (!HasBloodSword(p, age))
            {
                return;
            }

            BkBodyWeapon weapon = bk.bloodSword;
            BkEffect effect = fx[weapon.effect];
            int frame = RaidMotion.Frame(weapon.frames, effect.fps, weapon.durations, age, true);
            Sheet sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);
            int row;

            if (!sheet.ByFrame.TryGetValue(frame, out row))
            {
                return;
            }

            Matrix4x4 saved = GUI.matrix;

            if (p.ActionFacing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), foot);
            }

            float dx = weapon.offset[0], dy = weapon.offset[1];

            if (weapon.frameOffsets != null)
            {
                for (int i = 0; i + 2 < weapon.frameOffsets.Length; i += 3)
                {
                    if (weapon.frameOffsets[i] == frame)
                    {
                        dx += weapon.frameOffsets[i + 1];
                        dy += weapon.frameOffsets[i + 2];
                        break;
                    }
                }
            }

            DrawRow(sheet, row, foot, bk.footX - dx, bk.footY - dy, 1.15f, tint);
            GUI.matrix = saved;
        }

        void DrawFrenzyLayer(int bodyFrame, Vector2 foot, float scale, Color color, bool front)
        {
            if (bk.frenzy == null || bk.frenzy.poses == null)
            {
                return;
            }

            BkLayer layer = front ? bk.frenzy.front : bk.frenzy.back;

            if (layer == null)
            {
                return;
            }

            // Poses: body frame, source sword frame, canvas offset x/y. Attack offsets remain zero.
            int[] poses = bk.frenzy.poses;

            for (int i = 0; i + 3 < poses.Length; i += 4)
            {
                if (poses[i] == bodyFrame)
                {
                    // Preserve the project's non-attack hand placement; replace only its texture.
                    Sheet sheet = GetSheet(layer.resource, layer.width, layer.height, layer.frames);
                    int row;

                    if (sheet.ByFrame.TryGetValue(poses[i + 1], out row))
                    {
                        DrawRow(sheet, row, foot, bk.footX - poses[i + 2], bk.footY - poses[i + 3], scale, color);
                    }

                    return;
                }
            }
        }

        // Thumbnail of a single part option, centred in a box (inventory item icon).
        void DrawLayersInBox(BkLayer[] layers, Rect box, int frame)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            var found = new List<KeyValuePair<Sheet, int>>();
            var foundLayers = new List<BkLayer>();
            var sorted = new List<BkLayer>(layers);
            sorted.Sort((a, b) => a.z.CompareTo(b.z));

            foreach (BkLayer layer in sorted)
            {
                Sheet sheet = GetSheet(layer.resource, layer.width, layer.height, layer.frames);
                int row;

                if (!sheet.ByFrame.TryGetValue(frame, out row))
                {
                    continue;
                }

                int[] r = sheet.Rows;
                minX = Mathf.Min(minX, r[row + 5]);
                minY = Mathf.Min(minY, r[row + 6]);
                maxX = Mathf.Max(maxX, r[row + 5] + r[row + 3]);
                maxY = Mathf.Max(maxY, r[row + 6] + r[row + 4]);
                found.Add(new KeyValuePair<Sheet, int>(sheet, row));
                foundLayers.Add(layer);
            }

            if (found.Count == 0)
            {
                Label(box, "없음", 12, Color.gray, false, TextAnchor.MiddleCenter);
                return;
            }

            float scale = Mathf.Min((box.width - 6) / Mathf.Max(1, maxX - minX), (box.height - 6) / Mathf.Max(1, maxY - minY), 1.6f);
            Vector2 at = new Vector2(box.center.x - (maxX - minX) * scale * .5f, box.center.y - (maxY - minY) * scale * .5f);

            for (int i = 0; i < found.Count; i++)
            {
                DrawLayerRow(foundLayers[i], found[i].Key, found[i].Value, at, minX, minY, scale, Color.white);
            }
        }

        // Plays an effect whose anchor sits on "point". Returns false once a one-shot effect has ended.
        // v130: frame of an original-timed clip at 'time' s; a clip that does not loop holds its last frame.
        static int SequenceFrame(int[] sequence, float[] durations, float time, bool loop)
        {
            float total = 0;

            foreach (var d in durations)
            {
                total += d;
            }

            if (total <= 0)
            {
                return sequence[0];
            }

            if (loop)
            {
                time %= total;
            }
            else if (time >= total)
            {
                return sequence[sequence.Length - 1];
            }

            for (int i = 0; i < durations.Length; i++)
            {
                if (time < durations[i])
                {
                    return sequence[i];
                }

                time -= durations[i];
            }

            return sequence[sequence.Length - 1];
        }

        static bool HasSequence(BkEffect e) => e.durations != null
            && e.sequence != null
            && e.durations.Length > 0
            && e.sequence.Length == e.durations.Length;

        static int EffectFrameAt(BkEffect effect, int count, float time, bool loop, float duration)
            => HasSequence(effect)
                ? SequenceFrame(effect.sequence, effect.durations, time, loop && !effect.once)
                : RaidMotion.AtlasFrame(count, effect.fps, time, loop, duration);

        // Whole clip length in seconds (original DELAY sum, or frames / fps).
        static float EffectLength(BkEffect e)
        {
            if (HasSequence(e))
            {
                float t = 0;

                foreach (var d in e.durations)
                {
                    t += d;
                }

                return t;
            }

            return e.fps > 0 ? e.frameCount / e.fps : 0;
        }

        bool DrawEffect(string id, float time, Vector2 point, float scale, int facing, Color color, bool loop, float duration = 0f)
        {
            color.a *= partySkillOpacity;
            scale *= BerserkerFxSize(id);
            id = SkasaPhase2Body(id); // 2026-12-09 restore round 5: Skasa phase 2 draws its body clips from skasa_p2.img (BakalPresenter.SkasaPhase2.cs)
            id = HismarPhase2Body(id); // 2026-12-09 restore round 6: Hismar draws its body clips from hismar_2p.img after PhaseShift frame 30 (BakalPresenter.HismarPhase2.cs)
            id = SpirazziPhase2Body(id); // 2026-12-09 restore round 4: Spirazzi phase 2 draws its body clips from sparazzi_2p.img (BakalPresenter.SpirazziPhase2.cs)

            // 2026-12-03 effect playback rate (RaidDemoApp.EffectPlayback.cs): fxRate is 1 outside the effect passes. A one-shot given a
            //  `duration` is fitted to the caller's own window (a sim zone's active time, or a window the caller already stretched by
            //  FxSpan), so it is not scaled again here.
            if (fxRate != 1f && (loop || duration <= 0f))
            {
                time *= fxRate;
            }

            BkEffect effect;

            if (time < 0 || !fx.TryGetValue(id, out effect))
            {
                return false;
            }

            if (effect.blendHint == "premul" && TryDrawHdClip(id, effect, time, point, scale, facing, color, loop, duration))
            {
                return true; // 2026-12-12 transition: source-size pages of a composed clip (Effects/RaidDemoApp.HdClipPages.cs)
            }

            // A late snapshot can already be past a one-shot. Resolve its clock before
            // touching a cold atlas. Older sheets still require the row-derived frame count.
            int frame = effect.frameCount > 0 ? EffectFrameAt(effect, effect.frameCount, time, loop, duration) : 0;
            if (frame < 0) return false;
            Sheet sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);

            if (sheet.Order.Length == 0 || sheet.Texture == null)
            {
                return false;
            }

            // Old manifests have no count. Max ID + 1 preserves gaps even for that fallback.
            int count = effect.frameCount > 0 ? effect.frameCount : sheet.Order[sheet.Order.Length - 1] + 1;
            if (effect.frameCount <= 0) frame = EffectFrameAt(effect, count, time, loop, duration);

            if (frame < 0)
            {
                return false;
            }

            int row;

            if (!sheet.ByFrame.TryGetValue(frame, out row))
            {
                return true;
            }

            if (effect.blendHint == "premul")
            {
                return DrawPremulFrame(effect, sheet, row, point, scale, facing, color); // v89 original layer stacks
            }

            if (IsBossPatternAdditive(id) || id == "anima2_screen_white" || id == "eldir2_wall_glow" || id == "muse_heal_song" || id == "eldir2_phase_aura" || id == "anima2_phase_aura" || id == "anima2_incoming"
                            || id == "anima2_arrival" || id.StartsWith("anima2_arrival_", StringComparison.Ordinal)
                            || id == "anima_parry_wave" || id == "anima_yellow_flare" || id == "anima1_split_sphere" || id == "anima1_path_yellow_glow" || id == "anima1_path_violet" || id == "anima2_cube_glow" || id == "anima2_ground_mark" || id == "anima2_cube_explosion" || id == "anima2_wave" || id == "eldir2_hit_electric")
            {
                return DrawAlphaAdditiveFrame(effect, sheet, row, point, scale, facing, color);
            }

            Matrix4x4 saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), point);
            }

            bool restored = id.StartsWith("bk_cruel", StringComparison.Ordinal) || id.StartsWith("bk_scratch", StringComparison.Ordinal)
                            || id.StartsWith("bk_fatal", StringComparison.Ordinal) || id.StartsWith("bk_rampant", StringComparison.Ordinal);
            float fps = duration > 0 && !loop ? count / duration : effect.fps;
            float fraction = time * fps - Mathf.Floor(time * fps);
            float blend = restored
                ? Mathf.Clamp01((fraction - 1 + Mathf.Min(.5f, .03f * fps)) / Mathf.Max(.001f, Mathf.Min(.5f, .03f * fps)))
                : 0;
            int next = frame + 1 < count ? frame + 1 : loop ? 0 : frame;

            if (blend > 0 && next != frame && sheet.ByFrame.TryGetValue(next, out var nextRow))
            {
                var previous = color;
                previous.a *= 1 - blend;
                DrawDenseBerserkerRow(id, sheet, row, point, effect.anchor[0], effect.anchor[1], scale, previous);
                DrawRow(sheet, row, point, effect.anchor[0], effect.anchor[1], scale, previous);
                color.a *= blend;
                DrawDenseBerserkerRow(id, sheet, nextRow, point, effect.anchor[0], effect.anchor[1], scale, color);
                DrawRow(sheet, nextRow, point, effect.anchor[0], effect.anchor[1], scale, color);
            }
            else
            {
                DrawDenseBerserkerRow(id, sheet, row, point, effect.anchor[0], effect.anchor[1], scale, color);
                DrawRow(sheet, row, point, effect.anchor[0], effect.anchor[1], scale, color);
            }

            GUI.matrix = saved;
            return true;
        }

        Texture2D Ui(string folder, int index)
        {
            string key = "Art/ui/" + folder + "/" + index.ToString("D4");
            Texture2D texture;

            if (!textures.TryGetValue(key, out texture))
            {
                texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture(key);
                textures[key] = texture;
            }

            return texture;
        }

        // v137 (user 2026-11-12: "스킬아이콘도 다 원작"): the PC icon each skill's .skl [icon] names (Character/<Job>/Effect/SkillIcon.img),
        //  by SkillDef.Key -> (job, skill/<job>skill.lst index); Tools/Research/pc_skill_catalog.py, Resources/PcSkillIcons/catalog.json.
        static readonly Dictionary<string, string> PcSkillIconPath = new Dictionary<string, string> {
            {
                "gorecross",
                "swordman/64"
            },{"bloodlust","swordman/31"},{"frenzy","swordman/76"},{"berserk","swordman/40"},{"scratch","swordman/346"},
            {"ragingfury","swordman/24"},{"cruel","swordman/347"},{"rage","swordman/278"},{"bloodyrave","swordman/79"},
            {
                "bloodsword",
                "swordman/103"
            },
            {"outrage","swordman/81"},{"awaken1","swordman/85"},
            {
                "bloodsnatch",
                "swordman/279"
            },{"brutal","swordman/348"},{"bloodboom","swordman/237"},
            {"fatalblood","swordman/318"},{"awaken2","swordman/238"},{"rampant","swordman/339"},{"awaken3","swordman/345"},
            {
                "normalwave",
                "swordman/20"
            },{"upperslash","swordman/46"},{"tripleslash","swordman/8"},{"hopsmash","swordman/65"},{"vaneslash","swordman/58"},
            {
                "moonlightslash",
                "swordman/77"
            },
            {"thrust","swordman/11"},{"ashenfork","swordman/16"},{"hardattack","swordman/5"},{"khazan","swordman/25"},
            {"muse_warmingup","archer/36"},
            {
                "muse_activeequalizer",
                "archer/37"
            },{"muse_nightanddream","archer/38"},{"muse_hotdebut","archer/39"},
            {"muse_effectorpower","archer/41"},{"muse_cultureshock","archer/69"},
            {
                "muse_effectorgroove",
                "archer/42"
            },{"muse_busking","archer/45"},
            {"muse_vivid","archer/46"},{"muse_lovelytempo","archer/48"},{"muse_poppingspectrum","archer/49"},{"muse_dacapo","archer/50"},
            {"muse_powerforte","archer/52"},
            {
                "muse_soundofmuse",
                "archer/54"
            },{"muse_onthestage","archer/57"},{"muse_dropthebeat","archer/58"},
            {"muse_fanservice","archer/59"},{"muse_dazzlingscene","archer/60"},{"muse_specialopening","archer/62"},
            {
                "muse_variationoflight",
                "archer/64"
            },
            // common skills copied from the source template (RaidSimulation.ElementBuffs): BackStep.skl #169 / QuickStanding #190
            {"berserker_backstep","swordman/169"},
            {
                "berserker_quickstanding",
                "swordman/190"
            },{"muse_backstep","archer/169"},{"muse_quickstanding","archer/190"},
            {"muse_introshineonme","archer/65"},
            {
                "muse_dreamingtrilogy",
                "archer/67"
            },{"muse_finale","archer/68"},{"muse_mainstar","archer/44"},
            // 2026-12-10 도약 (JumpPowerUp.skl #175, Character/Common/SkillIcon.img 6; RaidLeap.cs)
            {"leap","swordman/175"},{"muse_leap","archer/175"},
        };

        Texture2D SkillIcon(SkillDef def)
        {
            if (def == null)
            {
                return null;
            }

            if (def.OwnerJob.HasValue && IsImportedJob(def.OwnerJob.Value))
            {
                return SourceSkillIcon(SameNamedSkillSource(def));
            }

            string pc;

            if ((def.Key != null && PcSkillIconPath.TryGetValue(def.Key, out pc))
                || (def.Icon != null && PcSkillIconPath.TryGetValue(def.Icon, out pc)))
            {
                Texture2D original;
                string pcKey = "PcSkillIcons/" + pc;

                if (!textures.TryGetValue(pcKey, out original))
                {
                    original = DnfRaidDemo.RaidDemoApp.LoadContentTexture(pcKey);
                    textures[pcKey] = original;
                }

                if (original != null)
                {
                    return original;
                }
            }

            if (MuseRules.IsPlayable(def.Id))
            {
                return SourceSkillIcon(SameNamedSkillSource(def));
            }

            if (def.Key.StartsWith("muse_"))
            {
                return null; // the DNFM Muse icon folder is deleted; non-playable Muse kit has no icon
            }

            if (def.Icon == null)
            {
                return null;
            }

            string key = "Art/skillicon/" + def.Icon;
            Texture2D texture;

            if (!textures.TryGetValue(key, out texture))
            {
                texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture(key);
                textures[key] = texture;
            }

            return texture;
        }

        void UiDraw(string folder, int index, Rect rect, Color? color = null)
        {
            Texture2D texture = Ui(folder, index);

            if (texture != null)
            {
                TintTexture(texture, rect, color ?? Color.white);
            }
        }

        // In-game popup frame (9 pieces) over a dark fill.
        void Window(Rect r, string title)
        {
            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .35f));
            Fill(r, new Color(.03f, .03f, .045f, .93f));
            const float c = 6;
            UiDraw("window", 4, new Rect(r.x + c, r.y + c, r.width - 2 * c, r.height - 2 * c));
            UiDraw("window", 0, new Rect(r.x, r.y, c, c));
            UiDraw("window", 1, new Rect(r.x + c, r.y, r.width - 2 * c, c));
            UiDraw("window", 2, new Rect(r.xMax - c, r.y, c, c));
            UiDraw("window", 3, new Rect(r.x, r.y + c, c, r.height - 2 * c));
            UiDraw("window", 5, new Rect(r.xMax - c, r.y + c, c, r.height - 2 * c));
            UiDraw("window", 6, new Rect(r.x, r.yMax - c, c, c));
            UiDraw("window", 7, new Rect(r.x + c, r.yMax - c, r.width - 2 * c, c));
            UiDraw("window", 8, new Rect(r.xMax - c, r.yMax - c, c, c));
            Fill(new Rect(r.x + 8, r.y + 8, r.width - 16, 30), new Color(.16f, .1f, .06f, .8f));
            Label(new Rect(r.x + 18, r.y + 10, r.width - 80, 26), title, 17, gold, true);
        }

        bool CloseButton(Rect window)
        {
            Rect close = new Rect(window.xMax - 36, window.y + 11, 24, 24);
            Texture2D x = Ui("common", close.Contains(Event.current.mousePosition) ? 7 : 6);

            if (x != null)
            {
                WorldDraw.DrawTexture(close, x, ScaleMode.ScaleToFit);
            }

            return GUI.Button(close, GUIContent.none, GUIStyle.none);
        }

        // ---------- slots ----------
        bool LoadSlots()
        {
            string saved = AccountPrefs.GetString(JobSlotPref, "");
            string[] items = saved.Split(',');

            if (LocalJob == CharacterJob.Muse && AccountPrefs.GetInt(JobSlotPref + "/pc-music-v1", 0) == 0)
            {
                AccountPrefs.SetInt(JobSlotPref + "/pc-music-v1", 1);

                // Reset only the retired Muse prototype loadout. Berserker custom slots are untouched.
                if (Array.Exists(items, item => item == "21" || item == "22" || item == "23") || string.IsNullOrEmpty(saved))
                {
                    return false;
                }
            }

            if (items.Length != slots.Length)
            {
                return false;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                int value;

                if (!int.TryParse(items[i], out value))
                {
                    return false;
                }

                slots[i] = SelectableRuntimeSkill(value) && Array.IndexOf(slots, (SkillId)value, 0, i) < 0 ? (SkillId)value : SkillId.Basic;
            }

            return true;
        }

        void DefaultSlots()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = SkillId.Basic;
            }

            foreach (SkillDef def in SkillBook.SkillsForJob(LocalJob))
            {
                int index = Array.IndexOf(SkillBook.SlotKeys, def.Slot);

                if (index >= 0)
                {
                    slots[index] = def.Id;
                }
            }

            SaveSlots();
        }

        void SaveSlots()
        {
            var values = new string[slots.Length];

            for (int i = 0; i < slots.Length; i++)
            {
                values[i] = ((int)slots[i]).ToString();
            }

            AccountPrefs.SetString(JobSlotPref, string.Join(",", values));
            AccountPrefs.Save();
        }

        void Assign(int slot, SkillId skill)
        {
            if (slots[slot] == skill)
            {
                return;
            }

            int source = Array.IndexOf(slots, skill);

            if (source >= 0)
            {
                slots[source] = slots[slot];
            }

            slots[slot] = skill;
            SaveSlots();
        }

        // Latched slot presses since the last fixed step.
        long pressedSkills;

        void ReadSlotKeys()
        {
            if (MuseManualPerformanceActive)
            {
                SampleMuseMusicInput();
                var mode = MuseLocalPlayer.Muse.Mode;

                if (mode == MusePerformanceMode.Power || mode == MusePerformanceMode.Groove)
                {
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (MuseRules.IsAwakening(slots[i]) && Input.GetKeyDown(SlotKey(i))
                                        && SlotKey(i) != KeyCode.A && SlotKey(i) != KeyCode.S && SlotKey(i) != KeyCode.D)
                        {
                            pressedSkills |= PlayerCommand.Bit(slots[i]);
                        }
                    }
                }

                return;
            }

            ClearMuseMusicKeys();
            KeyCode reviewedKey = skillGallery ? GalleryHudPress() : KeyCode.None;

            for (int i = 0; i < slots.Length; i++)
            {
                KeyCode key = SlotKey(i);

                if ((Input.GetKeyDown(key) || key == reviewedKey) && !CommandKeyConsumed(key) && slots[i] != SkillId.Basic)
                {
                    pressedSkills |= PlayerCommand.Bit(slots[i]);
                }
            }
        }

        // ---------- in-battle presentation ----------
        int PlayerFrame(RaidMotion.Pose pose)
        {
            if (pose.Clip == "nabel_guard")
            {
                return 60; // User-selected original atlas pose, 2026-11-07.
            }

            Art entry;

            if (!art.TryGetValue("player", out entry))
            {
                return 39;
            }

            Clip clip = entry.clips[0];

            foreach (Clip candidate in entry.clips)
            {
                if (candidate.name == pose.Clip)
                {
                    clip = candidate;
                    break;
                }
            }

            return DnfAnimator.FrameAt(
                clip.frames,
                clip.fps,
                clip.durations,
                RaidSkillMotionTiming.Pc(pose.Clip, pose.Time),
                pose.Once); // Phase 4.7: the view's ANI player (same rule as RaidMotion.Frame)
        }

        // ActionElapsed stops at the action's end, so effects keep their own clock (simulation time since the
        // cast). Each one-shot effect then plays to its last frame and disappears; loops stop at their Loop time.
        readonly Dictionary<int, KeyValuePair<int, float>> effectClock = new Dictionary<int, KeyValuePair<int, float>>();

        float EffectAge(PlayerState p)
        {
            KeyValuePair<int, float> clock;

            if (!effectClock.TryGetValue(p.Id, out clock) || clock.Key != p.ActionSequence || sim.Elapsed < clock.Value)
            {
                clock = new KeyValuePair<int, float>(p.ActionSequence, sim.Elapsed - p.ActionElapsed / p.ActionRate);
                effectClock[p.Id] = clock;
            }

            return (sim.Elapsed - clock.Value + PresentationExtrapolation()) * p.ActionRate;
        }

        void DrawActionEffects(PlayerState p, Vector2 foot, bool behind)
        {
            DrawMuseOriginalCompleted(p, foot, behind);
            DrawSkillTracks(p, foot, behind);
        }

        // 2·3차 각성: the transformation art replaces the avatar for its window of the action.
        bool DrawTransformation(PlayerState p, Vector2 foot, Color tint)
        {
            if (!SkillBook.Valid(p.ActiveSkill) || p.ActionDuration <= 0 || p.Hp <= 0)
            {
                return false;
            }

            if (PcScripted(p, p.ActiveSkill))
            {
                return false; // v138 the PC script draws its own body (RaidDemoApp.BerserkerPc.cs)
            }

            SkillDef def = SkillBook.Get(p.ActiveSkill, p.Job);
            float age = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;

            if (def.BodyFx == null || age < def.BodyFrom || age >= def.BodyUntil || age >= p.ActionDuration)
            {
                return false;
            }

            float duration = Mathf.Min(def.BodyUntil, p.ActionDuration) - def.BodyFrom;

            if (p.ActiveSkill == SkillId.Destruction)
            {
                BkEffect body;

                if (fx.TryGetValue(def.BodyFx, out body))
                {
                    float frame = DestructionBodyFrame(age - def.BodyFrom);
                    return DrawEffect(def.BodyFx, frame / Mathf.Max(1, body.fps), foot, 1.15f, p.ActionFacing, tint, false);
                }
            }

            return DrawEffect(def.BodyFx, age - def.BodyFrom, foot, 1.15f, p.ActionFacing, tint, false, duration);
        }

        void DrawPlayerZoneEffect(AttackZone zone, Vector2 point, bool foregroundPass = false)
        {
            float savedOpacity = partySkillOpacity;
            bool savedRemote = renderingRemoteSkill;
            renderingRemoteSkill = zone.OwnerId != net.LocalPlayerId && net.Role != NetworkRole.Offline;
            partySkillOpacity = renderingRemoteSkill
                ? FxAlphaParty
                : FxAlphaMine; // 2026-12-06 option window 캐릭터 / 파티원 스킬 이펙트 투명도 (RaidDemoApp.UiOption.cs)
            try
            {
                DrawPlayerZoneEffectCore(zone, point, foregroundPass);
            }
            finally
            {
                partySkillOpacity = savedOpacity;
                renderingRemoteSkill = savedRemote;
            }
        }

        void DrawPlayerZoneEffectCore(AttackZone zone, Vector2 point, bool foregroundPass)
        {
            if (zone.Skill < 0 || zone.Skill >= SkillBook.Count)
            {
                return;
            }

            if ((zone.Skill == (int)SkillId.GoreCross) != foregroundPass)
            {
                return;
            }

            var zoneOwner = sim.Players.Find(p => p.Id == zone.OwnerId);

            if (zoneOwner != null && IsImportedJob(zoneOwner.Job))
            {
                return;
            }

            using var fxScope = FxSlow(); // 2026-12-03 effect playback rate (EffectPlayback.cs); a duration-fitted one-shot such as Gore Cross keeps its zone window
            if (zoneOwner != null && zoneOwner.Job == CharacterJob.Muse)
            {
                if (!DrawMuseOriginalProjectile(zone, point))
                {
                    DrawMuseProjectile(zone, point);
                }

                return;
            }

            SkillDef def = SkillBook.All[zone.Skill];
            float t = zone.Age - zone.Telegraph;

            if (def.Id == SkillId.GoreCross)
            {
                DrawEffect(
                    def.ZoneFx,
                    t,
                    point,
                    SkillBook.GoreCrossVisualScale,
                    zone.Facing,
                    new Color(1, 1, 1, .95f),
                    false,
                    zone.ActiveTime);
            }
            else if (def.ZoneFx != null)
            {
                DrawEffect(def.ZoneFx, t, point, 1.45f, zone.Facing, new Color(1, 1, 1, .95f), true);
            }
            // 2026-12-08 (user: "검정 모션이 아니고 붉은색 검기"): the basic attack zone no longer draws Art/skill_sidewind (black strokes, not an original
            //  resource). The swing picture is the weapon image's own afterimage, and under Frenzy the original blood trail (DrawFrenzyTrail).
        }

        // Original awakening cut-ins: 1각 illustration slide, 2각 Blood Evil band, 3각 Neo full-screen scene.
        // Falls back to the nearest earlier frame that exists, so a missing file never blanks the scene.
        Texture2D CutFrame(BkCut cut, int index)
        {
            for (int i = index; i >= 0; i--)
            {
                string key = cut.resource + i.ToString("D4");
                Texture2D texture;

                if (!textures.TryGetValue(key, out texture))
                {
                    texture = LoadAtlas(key);
                    textures[key] = texture;
                }

                if (texture != null)
                {
                    return texture;
                }
            }

            return null;
        }

        // Decoding a 1067x600 frame on first display stalls that frame; decode every cut-in up front.
        bool cutscenesLoaded;

        void PreloadCutscenes()
        {
            // 2026-11-30: the old Art/cutscene frames are no longer drawn; the local job's original cut-ins are queued instead
            if (cutscenesLoaded)
            {
                return;
            }

            cutscenesLoaded = true;
            ultimatePreloadedJob = (CharacterJob)(-1);
        }

        BkCut FindCut(string id)
        {
            if (bk.cutscenes != null)
            {
                foreach (BkCut cut in bk.cutscenes)
                {
                    if (cut.id == id)
                    {
                        return cut;
                    }
                }
            }

            return null;
        }

        // 2026-11-30 (user: "컷신 부분에 자막같은거 다 빼주고 원작처럼 각성기 컷신 수정"): the self-made Berserker cut-in (red tint, black band,
        //  slide, tuned fps, "N차 각성 · NP" + skill-name captions) is gone. Every job's cut-ins now play the original
        //  etc/ultimateskillcutscene.etc entries (RaidDemoApp.UltimateCutscene.cs); the Muse stage scenes stay (original skill ANIs).
        void DrawAwakeningCut()
        {
            if (SuppressGalleryCutscenes)
            {
                return;
            }

            foreach (PlayerState p in sim.Players)
            {
                if (SkillBook.Valid(p.ActiveSkill) && p.ActionDuration > 0)
                {
                    DrawMuseOriginalAwakening(p);
                }
            }

            UpdateUltimateCuts();
            DrawUltimateCuts();
            DrawRaidBuffCuts(); // 2026-12-07 raid-buff use illustrations (RaidDemoApp.RaidBuffCutscene.cs)
        }

        // ---------- HUD ----------
        void DrawSkillHud(PlayerState local)
        {
            skillHudDrawn = true;

            if (UiSkillHud(local))
            {
                return; // phase 4.9: the uGUI HUD (main.xui, RaidDemoApp.UiHud.cs) replaces the IMGUI bottom HUD
            }

            DrawTrackedCooldowns(local);

            if (DrawOriginalSkillHud(local))
            {
                return;
            }

            Fill(new Rect(0, 708, 1280, 92), new Color(0, 0, 0, .55f));
            // Orbs: original HUD globes, filled from the bottom.
            DrawOrb(1, new Rect(330, 708, 88, 88), local.Hp / local.MaxHp, Mathf.CeilToInt(local.Hp / local.MaxHp * 100) + "%");
            DrawBuffCasting(local);

            if (sim != null && sim.PlayerInvulnerable(local))
            {
                Label(new Rect(340, 711, 68, 20), "무적", 13, cyan, true, TextAnchor.MiddleCenter);
            }

            DrawOrb(
                2,
                new Rect(862, 708, 88, 88),
                local.MaxMp > 0 ? local.Mp / local.MaxMp : 0,
                Mathf.FloorToInt(local.MaxMp > 0 ? local.Mp / local.MaxMp * 100 : 0) + "%");
            Fill(new Rect(424, 710, 432, 88), new Color(.04f, .04f, .06f, .9f));
            Outline(new Rect(424, 710, 432, 88), new Color(.35f, .27f, .17f), 1);

            for (int i = 0; i < slots.Length; i++)
            {
                Rect box = SlotRect(i);
                DrawSlot(box, slots[i], local, SlotLabel(i));
            }

            // Active buff row above the slots.
            float bx = 428;

            if (local.FrenzyTime > 0)
            {
                DrawBuff(ref bx, SkillId.Frenzy, local.FrenzyTime);
            }

            if (local.BerserkTime > 0)
            {
                DrawBuff(ref bx, SkillId.Berserk, local.BerserkTime);
            }

            if (local.OverkillTime > 0)
            {
                DrawBuff(ref bx, SkillId.ExtremeOverkill, local.OverkillTime);
            }

            DrawMuseSupportHud(local);
        }

        void DrawBuff(ref float x, SkillId skill, float seconds, float y = 682)
        {
            Texture2D icon = SkillIcon(SkillBook.Get(skill));

            if (icon != null)
            {
                WorldDraw.DrawTexture(new Rect(x, y, 24, 24), icon);
            }

            Label(
                new Rect(x + 27, y + 3, 90, 20),
                SkillBook.Get(skill).Name + (skill == SkillId.Frenzy || skill == SkillId.Berserk && RaidMaintenanceBuffs.Indefinite
                    ? " ON"
                    : seconds < 100 ? " " + Mathf.CeilToInt(seconds) + "s" : ""),
                12,
                new Color(1, .5f, .45f),
                true);
            x += 110;
        }

        // 2026-12-03 PC HUD: with the original 2026 centre panel the slots follow center_default.xui (skillSlot/exSkillSlot Image 32x32 at
        // x 93+30*col, y 20 / 50 inside the 385x97 canvas) at the HUD's 2x scale; canvas origin (256,612); frame art is 28x28 at offset (2,2) -> 56 px.
        Rect SlotRect(int i)
        {
            if (originalHud.ContainsKey("pcSlot") && originalHud.ContainsKey("bottomFrame"))
            {
                return new Rect(446 + (i % 7) * 60, 656 + (i / 7) * 60, 56, 56);
            }

            return new Rect(459 + (i % 7) * 52, 703 + (i / 7) * 36, 50, 34);
        }

        void DrawSlot(Rect box, SkillId skill, PlayerState local, string key)
        {
            bool pcSlot = originalHud.ContainsKey("pcSlot") && box.width >= 54;
            Rect iconRect = pcSlot
                ? new Rect(box.x + 3, box.y + 3, box.width - 6, box.height - 6)
                : new Rect(box.x + (box.width - box.height + 4) * .5f, box.y + 2, box.height - 4, box.height - 4);

            if (pcSlot)
            {
                OriginalHud("pcSlot", box);
            }
            else if (!OriginalHud("slotSmall", new Rect(iconRect.x - 2, iconRect.y - 2, iconRect.width + 4, iconRect.height + 4)))
            {
                UiDraw("hud", 33, box, Color.white);
            }

            if (skill != SkillId.Basic)
            {
                SkillDef def = SkillBook.Get(skill);
                HandleCooldownPin(def, box);
                Texture2D icon = SkillIcon(def);
                bool armed = skill == SkillId.ExtremeOverkill && local != null && local.OverkillTime > 0;
                bool mpShort = !armed && local != null && local.Mp < def.Mp;

                if (icon != null)
                {
                    TintTexture(icon, iconRect, mpShort ? new Color(.45f, .55f, 1f) : Color.white);
                }

                if (local != null)
                {
                    float cd = SkillUseCooldown(local, skill);
                    // v139 a stacked VP ("2회 스택형"): usable while a charge is left; the shade shows the running recharge
                    var vpEffect = RaidVpEffects.Of(local, skill);

                    if (vpEffect.Charges > 0)
                    {
                        int left = vpEffect.Charges - local.ChargesUsed[(int)skill];
                        Label(
                            new Rect(iconRect.x + 2, iconRect.y + 1, iconRect.width - 4, 14),
                            left.ToString(),
                            11,
                            left > 0 ? gold : Color.gray,
                            true,
                            TextAnchor.UpperLeft);
                    }

                    if (cd > 0)
                    {
                        DrawCooldownCover(iconRect, cd, vpEffect.Charges > 0 ? vpEffect.ChargeSeconds : def.Cooldown * vpEffect.Cool);

                        if (armed)
                        {
                            Outline(iconRect, gold, 3); // the summoned sword waits for the re-input while its cool time already runs
                        }
                    }
                    else if (def.Kind == SkillKind.Awakening)
                    {
                        Outline(iconRect, gold, armed ? 3 : 1);
                    }

                    if (def.SourceCombatLevel > 0)
                    {
                        Label(
                            iconRect,
                            pcSlot ? "Lv." + def.SourceCombatLevel : "Lv" + def.SourceCombatLevel,
                            pcSlot ? 11 : 9,
                            Color.white,
                            true,
                            TextAnchor.UpperLeft);
                    }

                    if (armed)
                    {
                        Label(iconRect, "재입력", 10, Color.white, true, TextAnchor.MiddleCenter);
                    }

                    if (RaidBerserkerBuffs.IsToggle(skill))
                    {
                        Label(
                            iconRect,
                            RaidBerserkerBuffs.IsActive(local, skill) ? "ON" : "OFF",
                            10,
                            Color.white,
                            true,
                            TextAnchor.LowerCenter);
                    }
                }
            }

            Label(new Rect(box.xMax - 15, box.yMax - 15, 14, 14), key, pcSlot ? 12 : 11, gold, true, TextAnchor.LowerRight);
        }

        void DrawCooldownCover(Rect icon, float remaining, float duration)
        {
            float ratio = Mathf.Clamp01(remaining / Math.Max(.01f, duration));
            Fill(new Rect(icon.x, icon.y, icon.width, icon.height * ratio), new Color(0, 0, 0, .68f));
            string text = remaining < 10 ? Math.Max(.1f, remaining).ToString("0.0") : Mathf.CeilToInt(remaining).ToString();
            Label(icon, text, 13, Color.white, true, TextAnchor.MiddleCenter);
        }

        void DrawOrb(int index, Rect rect, float fraction, string text)
        {
            Texture2D orb = Ui("orb", index);
            fraction = Mathf.Clamp01(fraction);
            TintTexture(Ui("hud", 4) ?? Texture2D.whiteTexture, rect, new Color(1, 1, 1, .9f));

            if (orb != null)
            {
                if (index == 1 && sim != null && net != null)
                {
                    float trail = Mathf.Clamp01(playerTrails[net.LocalPlayerId].Value);
                    WorldDraw.BeginGroup(new Rect(rect.x, rect.y + rect.height * (1 - trail), rect.width, rect.height * trail));
                    TintTexture(disc, new Rect(0, -rect.height * (1 - trail), rect.width, rect.height), Color.white);
                    WorldDraw.EndGroup();
                }

                Rect part = new Rect(rect.x, rect.y + rect.height * (1 - fraction), rect.width, rect.height * fraction);
                WorldDraw.DrawTextureWithTexCoords(part, orb, new Rect(0, 0, 1, fraction));
            }

            Label(rect, text, 15, Color.white, true, TextAnchor.MiddleCenter);
        }

        void DrawBossBar(Rect rect, float fraction)
        {
            if (originalHud.ContainsKey("bossRed"))
            {
                OriginalHud("bossFrame", new Rect(rect.x - 22, rect.y - 18, rect.width + 44, 50));
                OriginalHud("bossBack", rect);
                OriginalFill("bossWhite", rect, bossTrail.Value, Color.white);
                OriginalFill("bossRed", rect, fraction, Color.white);
                return;
            }

            Texture2D frame = Ui("bosshp", 14), fill = Ui("bosshp", 7);
            Fill(rect, new Color(.06f, .04f, .04f, .9f));
            Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(bossTrail.Value), rect.height), Color.white);

            if (fill != null)
            {
                TintTexture(fill, new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), new Color(1f, .42f, .36f));
            }
            else
            {
                Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), new Color(.78f, .16f, .12f));
            }

            if (frame != null)
            {
                TintTexture(frame, new Rect(rect.x - 4, rect.y - 3, rect.width + 8, rect.height + 8), new Color(1, 1, 1, .85f));
            }
        }

        // ---------- windows ----------
        bool AnyWindow
        {
            get
            {
                return skillWindow || inventoryWindow || commandWindow || infoWindow || hotkeyWindow;
            }
        }

        void DrawSkillWindow()
        {
            DrawOriginalSkillWindow();
        }

        void DrawInventoryWindow()
        {
            if (flowMode && !flowWardrobe)
            {
                DrawOriginalEquipmentWindow();
            }
            else
            {
                DrawOriginalAvatarWindow();
            }
        }

        static KeyValuePair<string, KeyValuePair<string, BkLayer[]>> Entry(string code, string name, BkLayer[] layers)
        {
            return new KeyValuePair<string, KeyValuePair<string, BkLayer[]>>(
                code,
                new KeyValuePair<string, BkLayer[]>(name, layers ?? new BkLayer[0]));
        }

        // --ui-review: captures menu, inventory, skill window and every skill in practice mode, then quits.
        bool uiReview;
        int reviewStep = -1;
        float reviewNext;

        void UpdateUiReview()
        {
            float age = Time.realtimeSinceStartup - startedAt;

            if (age < reviewNext)
            {
                return;
            }

            reviewStep++;

            switch (reviewStep)
            {
                case 0:
                    reviewNext = 2f;
                    return;
                case 1:
                    Capture("ui-menu.png");
                    reviewNext = age + .3f;
                    return;
                case 2:
                    inventoryWindow = true;
                    reviewNext = age + 1f;
                    return;
                case 3:
                    Capture("ui-inventory.png");
                    reviewNext = age + .3f;
                    return;
                case 4:
                    inventoryWindow = false;
                    skillWindow = true;
                    reviewNext = age + 1f;
                    return;
                case 5:
                    Capture("ui-skills.png");
                    reviewNext = age + .3f;
                    return;
                case 6:
                    skillWindow = false;
                    Begin(NetworkRole.Offline);
                    sim.PracticeInvulnerable = true;
                    reviewNext = age + 1.2f;
                    return;
            }

            int index = reviewStep - 7;
            var order = new List<SkillDef>();
            int only = Array.IndexOf(Environment.GetCommandLineArgs(), "--review-only");
            string onlyKey = only >= 0 && only + 1 < Environment.GetCommandLineArgs().Length
                ? Environment.GetCommandLineArgs()[only + 1]
                : null;

            foreach (SkillDef def in SkillBook.All)
            {
                if (def.Kind != SkillKind.Basic && def.Kind != SkillKind.Dodge && (onlyKey == null || def.Key == onlyKey))
                {
                    order.Add(def);
                }
            }

            if (index >= order.Count * 2)
            {
                Application.Quit(errors == 0 ? 0 : 1);
                return;
            }

            SkillDef skill = order[index / 2];
            PlayerState player = sim.Players[0];

            if (index % 2 == 0)
            {
                player.Position = sim.Boss.Position + new Vector2(-2.6f, 0f);
                player.Facing = 1;
                player.Mp = player.MaxMp;
                sim.Boss.Hp = RaidHp.PercentOf(sim.Boss.MaxHp, 90);
                pressedSkills |= PlayerCommand.Bit(skill.Id);
                reviewNext = age + Mathf.Min(.9f, skill.Duration * .55f);
            }
            else
            {
                Capture("skill-" + skill.Key + ".png");
                reviewNext = age + skill.Duration + .5f;
            }
        }

        string PartName(string part)
        {
            if (part == "weapon")
            {
                return "무기";
            }

            if (bk.parts != null)
            {
                foreach (BkPart item in bk.parts)
                {
                    if (item.part == part)
                    {
                        return item.name;
                    }
                }
            }

            return part;
        }
    }
}

