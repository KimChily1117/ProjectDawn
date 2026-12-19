using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v139 (user 2026-11-12: "VP 효과" -- the VP choice): the skill window's "스킬 특성" page, laid out after the original
    //  ui/skill/skillshopvppage.xui (skill row: icon in hud.img#98 + name; two VP cards 160 x 132: NinePatch_Resource.img #85 / #86 hover /
    //  #87 selected, the VP type icon Skillshop2.img #99 / #100, name, tags; Skillshop2.img #108 behind a chosen card), texts from the PC
    //  Skill.kor.str (Resources/PcSkillIcons/vp.json, Tools/ExportVpTexts.py). Choices are kept in PlayerPrefs "skill_vp_v1" and reach the
    //  server once per encounter (RaidVp loadout); offline they apply at once.
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class VpText
        {
            public int n, damage, cool, level;
            public string name, tags, explain;
        }

        [Serializable]
        class VpSkillText
        {
            public string skill, key, source, name;
            public VpText[] vps;
        } // key: new-job SkillBook key (2026-11-30)
        [Serializable]
        class VpTextDoc
        {
            public VpSkillText[] skills;
        }
        Dictionary<SkillId, VpSkillText> vpTexts;
        SkillId vpDetailSkill = SkillId.Basic;
        int vpDetailChoice;

        void LoadVpTexts()
        {
            if (vpTexts != null)
            {
                return;
            }

            vpTexts = new Dictionary<SkillId, VpSkillText>();

            foreach (var job in new[] { CharacterJob.FemaleDarkTemplar, CharacterJob.FemaleElementalist, CharacterJob.FemaleNenMaster })
            {
                foreach (var id in RaidVpEffects.JobSkills(job))
                {
                    var def = SkillBook.Get(id);
                    var forms = new VpText[2];

                    for (int i = 0; i < 2; i++)
                    {
                        var effect = RaidVpEffects.Get(id, i + 1);
                        forms[i] = new VpText
                        {
                            n = i + 1,
                            name = i == 0 ? "위력 강화" : "재사용 단축",
                            damage = Mathf.RoundToInt((effect.Damage - 1) * 1000),
                            cool = Mathf.RoundToInt((effect.Cool - 1) * 1000),
                            explain = "ProjectDawn 전투 특성. 판정 범위 " + (effect.Range * 100).ToString("0") + "%."
                        };
                    }

                    vpTexts[id] = new VpSkillText { name = def.Name, vps = forms };
                }
            }

            var overridePath = System.IO.Path.Combine(Application.streamingAssetsPath, "PcSkillVp.json");
            var text = System.IO.File.Exists(overridePath)
                ? System.IO.File.ReadAllText(overridePath)
                : Resources.Load<TextAsset>("PcSkillIcons/vp")?.text;

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            foreach (var s in JsonUtility.FromJson<VpTextDoc>(text).skills ?? new VpSkillText[0])
            {
                SkillId id;

                if (!string.IsNullOrEmpty(s.key))
                {
                    var def = Array.Find(SkillBook.All, d => d != null && d.Key == s.key);

                    if (def != null && vpTexts.ContainsKey(def.Id))
                    {
                        vpTexts[def.Id] = s;
                    }
                } // original VP names / texts of the new jobs
                else if (Enum.TryParse(s.skill, out id))
                {
                    vpTexts[id] = s;
                }
            }
        }

        static int[] LoadVpChoices()
        {
            var c = new int[SkillBook.Count];

            foreach (var item in AccountPrefs.GetString("skill_vp_v1", "").Split(','))
            {
                int eq = item.IndexOf('=');
                int id, vp;

                if (eq > 0
                    && int.TryParse(item.Substring(0, eq), out id)
                    && int.TryParse(item.Substring(eq + 1), out vp)
                    && id >= 0
                    && id < c.Length
                    && vp >= 0
                    && vp <= 2)
                {
                    c[id] = vp;
                }
            }

            return c;
        }

        void SaveVpChoice(SkillId id, int vp)
        {
            var c = LoadVpChoices();
            c[(int)id] = vp;
            AccountPrefs.SetString(
                "skill_vp_v1",
                string.Join(",", Enumerable.Range(0, c.Length).Where(i => c[i] > 0).Select(i => i + "=" + c[i])));
            AccountPrefs.Save();

            // offline the local simulation is authoritative: apply now; online the next encounter sends the loadout
            if (net != null && net.Role == NetworkRole.Offline && sim != null)
            {
                var p = PlayerById(net.LocalPlayerId);

                if (p != null)
                {
                    RaidVp.Apply(RaidVp.Pack(c, p.Job, RaidNetwork.LocalNenStanding), p);
                    p.VpLoaded = true;
                }
            }

            ResendVpOnline();
        }

        // 2026-12-10 (user: VP "적힌 캔슬" did not work in the raid): online, a VP changed in the encounter is sent now instead of at the
        //  next entry (the server applies every loadout input; RaidSimulation VpLoadout)
        void ResendVpOnline()
        {
            if (net?.Dawn == null || sim == null)
            {
                return;
            }

            var p = PlayerById(net.LocalPlayerId);

            if (p != null)
            {
                net.Dawn.ResendVpLoadout(RaidNetwork.LocalVpPacked(p.Job));
            }
        }

        // 2026-12-03 Nen Master 분신: choose 의지를 담은 넨 (#119) or 환영폭쇄 (#69); same save/apply rules as a VP choice
        void SaveNenStanding(bool standing)
        {
            AccountPrefs.SetInt("nen_illusion_v1", standing ? 1 : 0);
            AccountPrefs.Save();

            if (net != null && net.Role == NetworkRole.Offline && sim != null)
            {
                var p = PlayerById(net.LocalPlayerId);

                if (p != null && p.Job == CharacterJob.FemaleNenMaster)
                {
                    p.NenStandingIllusion = standing;
                }
            }

            ResendVpOnline();
        }

        static string VpNumbers(VpText v)
        {
            var parts = new List<string>();

            if (v.damage != 0)
            {
                parts.Add("공격력 " + (v.damage > 0 ? "+" : "") + (v.damage / 10f).ToString("0.#") + "%");
            }

            if (v.cool != 0)
            {
                parts.Add("쿨타임 " + (v.cool / 10f).ToString("0.#") + "%");
            }

            if (v.level != 0)
            {
                parts.Add("버프 레벨 +" + v.level + "%");
            }

            return string.Join("  ", parts);
        }
    }
}
