using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v141 Muse PC remake, step M1 (user 2026-11-12: "뮤즈 PC 리메이크"): the Muse's body is the PC archer avatar (Resources/AvatarPc/archer,
    //  252 ac_body poses) playing the original archer ANIs (Resources/MusePc/bodies.json, Tools/ImportMusePcBodies.py): frame order,
    //  per-frame DELAY and IMAGE POS from the source. Base motions answer the clip names the motion code already asks for; a Muse skill
    //  plays its own body chain ("pc_" + skill key) on the action's source clock and holds its last frame. PC avatar import 2026-11-19: the
    //  Muse wears the parts of her look (MuseLayersFor) and shares the PC wardrobe (RaidDemoApp.Wardrobe.cs). Mobile removal round 1 (2026-11-19)
    //  deleted the old DNFM body; there is no other Muse body.
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class MusePcClip
        {
            public string name;
            public int[] frames;
            public float[] durations;
            public int[] ox, oy;
            public bool loop;
        }

        [Serializable]
        class MusePcDoc
        {
            public float footX, footY;
            public string defaultLook;
            public MusePcClip[] clips;
        }
        MusePcDoc musePc;
        readonly Dictionary<string, MusePcClip> musePcClips = new Dictionary<string, MusePcClip>();
        List<BkLayer> musePcLayers;
        bool musePcTried;

        bool MusePcReady
        {
            get
            {
                LoadMusePc();
                return musePcLayers != null && musePcLayers.Count > 0;
            }
        }

        void LoadMusePc()
        {
            if (musePcTried)
            {
                return;
            }

            musePcTried = true;
            var bodies = Resources.Load<TextAsset>("MusePc/bodies");
            var avatar = Resources.Load<TextAsset>("AvatarPc/archer/catalog");

            if (bodies == null || avatar == null)
            {
                return;
            }

            musePc = JsonUtility.FromJson<MusePcDoc>(bodies.text);

            foreach (var c in musePc.clips ?? new MusePcClip[0])
            {
                musePcClips[c.name] = c;
            }

            var cat = museAvatarCatalog = JsonUtility.FromJson<BkDoc>(avatar.text);
            SetIconResources(cat, "archer");
            AddAvatarExtraOptions(cat, "archer");
            var look = ParseLook(musePc.defaultLook);
            var layers = new List<BkLayer>();

            foreach (BkPart part in cat.parts ?? new BkPart[0])
            {
                string code;

                if (!look.TryGetValue(part.part, out code))
                {
                    continue;
                }

                foreach (BkOption option in part.options ?? new BkOption[0])
                {
                    if (option.code == code)
                    {
                        layers.AddRange(option.layers ?? new BkLayer[0]);
                        break;
                    }
                }
            }

            layers.Sort((a, b) => a.z.CompareTo(b.z));
            musePcLayers = layers;
            // v143 step M2: the skills' body chains with their .ani.als layers and image bodies (Tools/ImportBerserkerPcSkills.py --job-archer)
            var man = Resources.Load<TextAsset>("MusePc/manifest");

            if (man != null)
            {
                var doc = JsonUtility.FromJson<BpDoc>(man.text);

                foreach (var e in doc.effects ?? new BkEffect[0])
                {
                    fx[e.id] = e;
                }

                foreach (var s in doc.skills ?? new BpSkill[0])
                {
                    musePcSkills[s.key] = s;
                }
            }
        }
        readonly Dictionary<string, BpSkill> musePcSkills = new Dictionary<string, BpSkill>();
        // PC equipment round 2 (2026-11-19): the Muse holds her equipped bow. The look's weapon part ("weapon:sbow:3501", set by the server
        //  from the equipped PC weapon) picks the archer avatar weapon (AvatarPc/archer/catalog.json weapons, Tools/ImportPcAvatars.py
        //  --weapons-only); no weapon part = the default 117000251 bow. Weapon layer depth: [layer variation] order, body split 미확인.
        // PC avatar import (2026-11-19): the Muse look carries her avatar parts too ("job:muse|skin:<code>|hair:<code>|...|weapon:<kind>:<code>",
        //  AvatarPc/archer catalog, Tools/ImportPcAvatarParts.py). "skin:default" (or no skin) = the MusePc/bodies.json defaultLook parts;
        //  parts named in the look replace those, "part:" (empty) takes the part off. Layers are cached per look string.
        BkDoc museAvatarCatalog;
        string museDrawLook;
        readonly Dictionary<string, List<BkLayer>> museLookLayers = new Dictionary<string, List<BkLayer>>();
        const string MuseDefaultBow = "sbow:3501";

        // part -> code of a Muse look with the default parts filled in (no "job" / "weapon" keys)
        Dictionary<string, string> MuseLookParts(string look)
        {
            LoadMusePc();
            var given = ParseLook(look);
            var parts = new Dictionary<string, string>();
            string skin;
            bool def = !given.TryGetValue("skin", out skin) || skin == "default";

            if (def && musePc != null)
            {
                foreach (var kv in ParseLook(musePc.defaultLook))
                {
                    parts[kv.Key] = kv.Value;
                }
            }

            foreach (var kv in given)
            {
                if (kv.Key == "job" || kv.Key == "weapon" || kv.Key == "skin" && kv.Value == "default")
                {
                    continue;
                }

                parts[kv.Key] = kv.Value;
            }

            return parts;
        }

        // the explicit form of a Muse look ("skin:default" expanded), used before a part is changed in the wardrobe
        string MuseExplicitLook(string look)
        {
            var parts = MuseLookParts(look);
            var given = ParseLook(look);
            var map = new Dictionary<string, string>();
            map["job"] = "muse";

            foreach (var p in new[] { "skin", "hair", "cap", "face", "neck", "coat", "belt", "pants", "shoes" })
            {
                string c;

                if (parts.TryGetValue(p, out c))
                {
                    map[p] = c;
                }
            }

            string w;

            if (given.TryGetValue("weapon", out w) && !string.IsNullOrEmpty(w))
            {
                map["weapon"] = w;
            }

            return JoinLook(map);
        }

        List<BkLayer> MuseLayersFor(string look)
        {
            string key = look ?? "";
            List<BkLayer> layers;

            if (museLookLayers.TryGetValue(key, out layers))
            {
                return layers;
            }

            string weapon = null;

            if (!string.IsNullOrEmpty(look))
            {
                int at = look.IndexOf("|weapon:", StringComparison.Ordinal);

                if (at >= 0)
                {
                    weapon = look.Substring(at + 8);
                    int bar = weapon.IndexOf('|');

                    if (bar >= 0)
                    {
                        weapon = weapon.Substring(0, bar);
                    }
                }
            }

            if (string.IsNullOrEmpty(weapon))
            {
                weapon = MuseDefaultBow;
            }

            bool plain = string.IsNullOrEmpty(look)
                || look == AppearanceMuseDefault
                || look.StartsWith(AppearanceMuseDefault + "|weapon:", StringComparison.Ordinal);

            if (plain || museAvatarCatalog == null)
            {
                layers = new List<BkLayer>(musePcLayers);
            }
            else
            {
                layers = new List<BkLayer>();
                var parts = MuseLookParts(look);
                var hidden = AvatarHiddenFor(
                    "archer",
                    parts); // 2026-11-21 original [hide equipment] / [hide layer] (RaidDemoApp.AvatarHide.cs)
                foreach (BkPart part in museAvatarCatalog.parts ?? new BkPart[0])
                {
                    string code;

                    if (!parts.TryGetValue(part.part, out code) || string.IsNullOrEmpty(code))
                    {
                        continue;
                    }

                    foreach (BkOption option in part.options ?? new BkOption[0])
                    {
                        if (option.code == code)
                        {
                            AddVisibleLayers(hidden, part.part, option, layers);
                            break;
                        }
                    }
                }
            }

            bool weaponReplaced = false;

            if (!plain && museAvatarCatalog != null)
            {
                var hiddenNow = AvatarHiddenFor("archer", MuseLookParts(look));
                layers.AddRange(hiddenNow.Expand);
                weaponReplaced = hiddenNow.WeaponReplaced;
            } // 2026-11-21 [expand ani]
            if (museAvatarCatalog != null && museAvatarCatalog.weapons != null && !weaponReplaced)
            {
                foreach (BkWeapon w in museAvatarCatalog.weapons)
                {
                    if (w.code == weapon && w.layers != null)
                    {
                        layers.AddRange(w.layers);
                        break;
                    }
                }
            }

            layers.Sort((a, b) => a.z.CompareTo(b.z));

            if (museLookLayers.Count > 64)
            {
                museLookLayers.Clear();
            }

            museLookLayers[key] = layers;
            return layers;
        }
        const string AppearanceMuseDefault = "job:muse|skin:default";

        void DrawMusePcFrame(int frame, Vector2 at, float scale, Color color)
        {
            var avatarLook = AvatarLookFor(CharacterJob.Muse, museDrawLook); // Phase 4.7: one AvatarLook (RaidDemoApp.AvatarLook.cs)
            var character = ActorPass.CurrentCharacter;

            if (character != null)
            {
                character.ShowLook(museDrawLook, avatarLook.Look);
            }

            using (ActorPass.Group(PartGroup.Avatar))
            {
                foreach (BkLayer layer in avatarLook.Layers)
                {
                    Sheet sheet = GetSheet(layer.resource, layer.width, layer.height, layer.frames);
                    int row;
                    ActorPass.SetLabel(layer.resource);

                    if (sheet.ByFrame.TryGetValue(frame, out row))
                    {
                        DrawLayerRow(layer, sheet, row, at, musePc.footX, musePc.footY, scale, color);
                    }
                }
            }
        }

        // a running Muse skill from the PC manifest: its phase's back layers, the avatar frame (or the phase's own image body), front layers;
        // source clock, the last frame held when the action outlasts the chain
        bool DrawMusePcSkill(PlayerState p, Vector2 foot, float scale, int facing, Color tint)
        {
            if (!MusePcReady
                || p.ActionDuration <= 0f
                || p.ActionElapsed >= p.ActionDuration
                || p.ActiveSkill == SkillId.Basic
                || !SkillBook.Valid(p.ActiveSkill))
            {
                return false;
            }

            museDrawLook = p.Look;
            BpSkill s;

            if (!musePcSkills.TryGetValue(MusePcSkillKey(p, p.ActiveSkill), out s)
                || s.phases == null
                || s.phases.Length == 0)
            {
                return false;
            }

            float t = p.ActionElapsed;

            if (s.castStretch && s.length > 0f)
            {
                t *= s.length / p.ActionDuration;
            }

            BpPhase ph = s.phases[s.phases.Length - 1];
            int phIndex = s.phases.Length - 1;

            for (int i = 0; i < s.phases.Length; i++)
            {
                var x = s.phases[i];

                if (t >= x.start && t < x.start + x.length)
                {
                    ph = x;
                    phIndex = i;
                    break;
                }
            }

            float pt = Mathf.Clamp(t - ph.start, 0, Mathf.Max(0, ph.length - .0001f));
            // v151 On the Stage: the dancer's floor shadow (onthestageb0N_shadow.ani from 'CreateBodyShadowEffect': 180 ms into the first part, at
            //  once in the others) -- the shadow ANI's avatar frame flipped to 70 % under the feet, black at 102 / 255
            MusePcClip sh;
            float st = pt - (phIndex == 0 ? .18f : 0f);

            if (s.key == "muse_onthestage"
                && st >= 0f
                && musePcClips.TryGetValue("pc_muse_onthestage_shadow" + phIndex, out sh)
                && st < MusePcLength(sh))
            {
                int si = 0;
                float sa = st;

                for (; si < sh.frames.Length - 1; si++)
                {
                    if (sa < sh.durations[si])
                    {
                        break;
                    }

                    sa -= sh.durations[si];
                }

                Matrix4x4 keep = GUI.matrix;
                GUIUtility.ScaleAroundPivot(new Vector2(facing < 0 ? -1f : 1f, -.7f), foot);
                DrawMusePcFrame(
                    sh.frames[si],
                    foot + new Vector2(sh.ox[si], sh.oy[si]) * scale,
                    scale,
                    new Color(0f, 0f, 0f, .4f * tint.a));
                GUI.matrix = keep;
            }

            if (!string.IsNullOrEmpty(ph.body))
            {
                using (ActorPass.Group(PartGroup.Avatar))
                {
                    DrawEffect(ph.body, pt, foot, scale * EsK(ph.body), facing, tint, ph.loop);
                }

                return true;
            }

            int k = 0;
            float acc = 0;

            for (; k < ph.frames.Length - 1; k++)
            {
                if (pt < acc + ph.durations[k])
                {
                    break;
                }

                acc += ph.durations[k];
            }

            if (!string.IsNullOrEmpty(ph.back))
            {
                using (ActorPass.Group(PartGroup.BackFx))
                {
                    DrawEffect(ph.back, pt, foot, scale * EsK(ph.back), facing, tint, ph.loop);
                }
            }

            Matrix4x4 saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), foot);
            }

            DrawMusePcFrame(ph.frames[k], foot + new Vector2(ph.ox[k], ph.oy[k]) * scale, scale, tint);
            GUI.matrix = saved;

            if (!string.IsNullOrEmpty(ph.front))
            {
                using (ActorPass.Group(PartGroup.FrontFx))
                {
                    DrawEffect(ph.front, pt, foot, scale * EsK(ph.front), facing, tint, ph.loop);
                }
            }

            return true;
        }

        // v144: this Muse skill has original passive-object effects in the PC manifest
        bool MusePcSpawns(PlayerState p, SkillId id)
        {
            if (p == null || p.Job != CharacterJob.Muse || !SkillBook.Valid(id) || !MusePcReady)
            {
                return false;
            }

            BpSkill s;
            return musePcSkills.TryGetValue(MusePcSkillKey(p, id), out s) && s.spawns != null && s.spawns.Length > 0;
        }

        static float MusePcLength(MusePcClip c)
        {
            float t = 0f;

            foreach (float d in c.durations)
            {
                t += d;
            }

            return t;
        }

        // the PC clip and clock for this player's pose: a running Muse skill plays its body chain on the source clock; basic / air attacks
        // are spread over the action as before
        bool MusePcRetime(PlayerState p, ref string clip, ref float time)
        {
            if (!MusePcReady)
            {
                return false;
            }

            bool acting = p.ActionDuration > 0f && p.ActionElapsed < p.ActionDuration;

            if (acting && p.ActiveSkill != SkillId.Basic && SkillBook.Valid(p.ActiveSkill))
            {
                string chain = "pc_" + MusePcSkillKey(p, p.ActiveSkill); // 2026-12-10 VP2 bodies (pc_muse_<skill>_vp2) when imported

                if (musePcClips.ContainsKey(chain))
                {
                    clip = chain;
                    time = p.ActionElapsed;
                    return true;
                }
            }

            MusePcClip c;

            if (acting && (clip.Contains("basic") || clip == "muse_air_attack") && musePcClips.TryGetValue(clip, out c))
            {
                time = Mathf.Clamp01(time / p.ActionDuration) * MusePcLength(c);
            }

            return true;
        }

        bool DrawMusePcPose(string name, float time, bool once, Vector2 foot, float scale, int facing, Color color)
        {
            if (!MusePcReady)
            {
                return false;
            }

            MusePcClip c;

            if (!musePcClips.TryGetValue(name, out c) && !musePcClips.TryGetValue("muse_idle", out c))
            {
                return false;
            }

            float total = Mathf.Max(.001f, MusePcLength(c)),
                t = once || !c.loop
                ? Mathf.Clamp(time, 0f, total - .0001f)
                : Mathf.Repeat(time, total);
            int i = 0;

            for (; i < c.frames.Length - 1; i++)
            {
                if (t < c.durations[i])
                {
                    break;
                }

                t -= c.durations[i];
            }

            Matrix4x4 saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), foot);
            }

            DrawMusePcFrame(c.frames[i], foot + new Vector2(c.ox[i], c.oy[i]) * scale, scale, color);
            GUI.matrix = saved;
            return true;
        }
    }
}
