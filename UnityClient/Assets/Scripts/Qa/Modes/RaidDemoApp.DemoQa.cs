using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-03 QA only, default OFF: --qa-demo <scenario> (alias --qa-nen-illusion-demo = nen-illusion-bomb). Tools/Research/Run-Demos.ps1 runs one scenario per harness run and
    //  Tools/Research/make_gif.py turns <run>/pN/demo-<scenario>/ into a GIF. A scenario = job + forced IN-MEMORY slot layout / VP choices + a timed list of key presses through
    //  slot -> PlayerCommand.Skills bit -> the normal command path + a recording window + crop. No sim rule, no PlayerPrefs write. Logs [QA_DEMO] / [QA_NEN].
    public sealed class DemoStep
    {
        public int Press = -1;        // SourceListIndex of the skill to press (-2 = toggle the squad mode like the L key); -1 = none
        public float Mx, My, Dur = .5f; // move held for Dur seconds after the press (or alone when Press < 0)
        public bool Immediate;        // press at once (chain follow-up) instead of waiting for ready + cool time
        public DemoStep(int press, float dur = .5f, float mx = 0, float my = 0, bool immediate = false)
        {
            Press = press;
            Dur = dur;
            Mx = mx;
            My = my;
            Immediate = immediate;
        }
    }

    public sealed class DemoScenario
    {
        public string Name;
        public CharacterJob Job;
        public Dictionary<int, int> Vp = new Dictionary<int, int>();   // SourceListIndex -> VP choice 1/2
        public DemoStep[] Steps = new DemoStep[0];
        public float Tail = 3f, CropW = 560, CropH = 350;               // UI space 1280x800; CropW 0 = full frame
        public bool Special, NeedBoss = true, Observe, OnCinematic, Passive, SkillBar, NenStanding;
        public int ObserveSkill = -1;
    }

    public static class DemoQa
    {
        static readonly string[] args = Environment.GetCommandLineArgs();
        public static readonly string Name = Resolve();
        public static bool On => Name != null;
        public static bool Squad => Name == "squad-modes";

        static string Resolve()
        {
            if (Array.IndexOf(args, "--qa-nen-illusion-demo") >= 0)
            {
                return "nen-illusion-bomb";
            }

            int i = Array.IndexOf(args, "--qa-demo");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static DemoStep S(int p, float d = .5f, float mx = 0, float my = 0, bool im = false) => new DemoStep(p, d, mx, my, im);

        static DemoScenario Sc(string n, CharacterJob j, params DemoStep[] s) => new DemoScenario { Name = n, Job = j, Steps = s };
        public static readonly DemoScenario[] All = {
   new DemoScenario
   {
       Name = "nen-illusion-bomb",
       Job = CharacterJob.FemaleNenMaster,
       Special = true,
       NenStanding = true,
       CropW = 640,
       CropH = 400
   },
   new DemoScenario
   {
       Name = "nen-gigong-kwae",
       Job = CharacterJob.FemaleNenMaster,
       Vp = { { 16, 1 } },
       Steps = new[] { S(16, 2.5f), S(16, 2.5f) },
       Tail = 2
   },
   new DemoScenario
   {
       Name = "nen-thunderrush-smoke",
       Job = CharacterJob.FemaleNenMaster,
       Steps = new[] { S(128, .9f), S(128, .9f, 0, 0, true), S(128, 1.2f, 0, 0, true), S(128, 2f) },
       Tail = 2
   }, // 미확인: chain follow-ups assumed = re-press of the same key
   new DemoScenario { Name = "nen-flower-throw", Job = CharacterJob.FemaleNenMaster, Steps = new[] { S(67, 3f), S(67, 3f) }, Tail = 2 },
   new DemoScenario { Name = "dt-buckshot", Job = CharacterJob.FemaleDarkTemplar, Steps = new[] { S(66, 2.5f), S(66, 2.5f) }, Tail = 2 },
   // party end effect is remoteOnly: p2 (a Berserker, observer) records the caster p1; p1 records itself too
   new DemoScenario
   {
       Name = "dt-punishment",
       Job = CharacterJob.FemaleDarkTemplar,
       Steps = new[] { S(104, 5f) },
       Tail = 4,
       Observe = true,
       ObserveSkill = 104
   },
   new DemoScenario
   {
       Name = "elem-halloween",
       Job = CharacterJob.FemaleElementalist,
       Steps = new[] { S(27, 4f), S(27, 4f) },
       Tail = 2,
       CropW = 760,
       CropH = 600
   },
   new DemoScenario
   {
       Name = "elem-blink",
       Job = CharacterJob.FemaleElementalist,
       Steps = new[] { S(423, 1.2f, -1, 0), S(423, 1.2f, 1, 0), S(423, 1.2f, 0, 0) },
       Tail = 1.5f
   }, // left / right / no input = forward
   // last-element glyph needs the element burn buff (29) then element spells; 26 / 57 are the two Assimilate variants, 31 the fourth element -- best effort, orbs not verified
   new DemoScenario
   {
       Name = "elem-assimilate",
       Job = CharacterJob.FemaleElementalist,
       Steps = new[] { S(29, 2f), S(57, 3f), S(26, 4f), S(31, 3f), S(57, 3f), S(26, 4f) },
       Tail = 2
   },
   new DemoScenario
   {
       Name = "muse-awakening-link",
       Job = CharacterJob.Muse,
       Passive = true,
       SkillBar = true,
       NeedBoss = false,
       Tail = 32,
       CropW = 440,
       CropH = 190
   },
   new DemoScenario { Name = "skasa-incoming", Job = CharacterJob.Berserker, OnCinematic = true, NeedBoss = false, CropW = 0 },
   new DemoScenario
   {
       Name = "squad-modes",
       Job = CharacterJob.Berserker,
       NeedBoss = false,
       CropW = 0,
       Tail = 3,
       Steps = new[] { S(-1, 6f), S(-2, 7f), S(-2, 5f) }
   },
  };
        public static DemoScenario Current => All.FirstOrDefault(s => s.Name == Name);
        public static bool NenStanding => Current != null && Current.NenStanding;

        // VP choices forced into the loadout RaidNetwork.LocalVpPacked sends (memory only)
        public static void ApplyVp(int[] choices, CharacterJob job)
        {
            var sc = Current;

            if (sc == null || sc.Job != job)
            {
                return;
            }

            foreach (var kv in sc.Vp)
            {
                var d = SkillBook.SkillsForJob(job).FirstOrDefault(x => x.SourceListIndex == kv.Key);

                if (d != null && (int)d.Id < choices.Length)
                {
                    choices[(int)d.Id] = kv.Value;
                }
            }
        }
    }

    public sealed partial class RaidDemoApp
    {
        SkillId[] demoLayout;
        DemoScenario demoSc;
        readonly Dictionary<int, SkillId> demoIds = new Dictionary<int, SkillId>();
        int demoStep = -1, demoFocus = -1, demoFrame;
        float demoStepAt, demoStart = -1, demoEndAt = -1, demoPressAt = -100;
        bool demoPressed, demoRecording, demoStop, demoWasCine;
        string demoDir;
        // nen-illusion-bomb machine
        int nenStep, nenRound, nenBornSeen = -1;
        float nenStepAt, nenPressAt = -100, nenBombAt = -100, nenBossHpAtBomb, nenLastLog = -100;
        bool nenBombChecked = true;
        readonly HashSet<int> nenBombSeen = new HashSet<int>();
        SkillId nenQaSkill = SkillId.Basic;

        SkillId DemoId(int idx)
        {
            SkillId id;

            if (demoIds.TryGetValue(idx, out id))
            {
                return id;
            }

            var d = SkillBook.SkillsForJob(demoSc.Job).FirstOrDefault(x => x.SourceListIndex == idx);
            id = d != null ? d.Id : SkillId.Basic;
            demoIds[idx] = id;

            if (d == null)
            {
                Debug.Log("[QA_DEMO] UNRESOLVED skill source index " + idx + " for " + demoSc.Job);
            }

            return id;
        }

        void DemoApplySlots()
        {
            if (demoLayout == null)
            {
                demoLayout = new SkillId[slots.Length];

                for (int i = 0; i < demoLayout.Length; i++)
                {
                    demoLayout[i] = SkillId.Basic;
                }

                foreach (SkillDef def in SkillBook.SkillsForJob(demoSc.Job))
                {
                    int index = Array.IndexOf(SkillBook.SlotKeys, def.Slot);

                    if (index >= 0)
                    {
                        demoLayout[index] = def.Id;
                    }
                }

                var want = demoSc.Steps.Where(s => s.Press >= 0).Select(s => s.Press).Distinct().ToList();

                if (demoSc.Special)
                {
                    want.Add(8);
                }

                foreach (int idx in want)
                {
                    SkillId id = DemoId(idx);

                    if (id == SkillId.Basic || Array.IndexOf(demoLayout, id) >= 0)
                    {
                        continue;
                    }

                    int free = Array.IndexOf(demoLayout, SkillId.Basic);

                    if (free >= 0)
                    {
                        demoLayout[free] = id;
                    }
                    else
                    {
                        Debug.Log("[QA_DEMO] no free slot for " + idx);
                    }
                }

                if (demoSc.Special)
                {
                    nenQaSkill = DemoId(8);
                }

                Debug.Log("[QA_DEMO] " + demoSc.Name + " layout (memory only, PlayerPrefs untouched): " + string.Join(
                    " ",
                    Enumerable.Range(0, demoLayout.Length).Select(i => SlotLabel(i) + "=" + demoLayout[i])));
            }

            for (int i = 0; i < slots.Length && i < demoLayout.Length; i++)
            {
                if (slots[i] != demoLayout[i])
                {
                    slots[i] = demoLayout[i];
                }
            }
        }

        long DemoPress(PlayerState p, int idx, string why)
        {
            if (idx == -2)
            {
                ToggleSquadMode();
                Debug.Log("[QA_DEMO] press L squadFollow=" + squadFollow + " t=" + sim.Elapsed.ToString("F2"));
                return 0;
            }

            SkillId id = DemoId(idx);
            int slot = Array.IndexOf(slots, id);

            if (id == SkillId.Basic || slot < 0)
            {
                Debug.Log("[QA_DEMO] press " + idx + " NO-SLOT");
                return 0;
            }

            Debug.Log("[QA_DEMO] press tick=" + sim.TickIndex + " t=" + sim.Elapsed.ToString("F2") + " key=" + SlotLabel(slot) + " skill=" + idx + " " + why + " cd=" + p.Cooldowns[(int)id].ToString("F1") + " mp=" + (int)p.Mp);
            return PlayerCommand.Bit(id);
        }

        PlayerCommand DemoCommand(PlayerCommand c)
        {
            if (!DemoQa.On || sim == null || net == null || c == null || c.PlayerId < 0 || c.PlayerId >= sim.Players.Count)
            {
                return c;
            }

            if (demoSc == null)
            {
                demoSc = DemoQa.Current;

                if (demoSc == null)
                {
                    Debug.LogError("[QA_DEMO] unknown scenario " + DemoQa.Name);
                    demoSc = new DemoScenario { Name = "unknown" };
                }
            }

            PlayerState p = sim.Players[c.PlayerId];

            if (p.Job != demoSc.Job || demoSc.Name == "unknown")
            {
                return demoSc.Observe ? DemoObserve(c, p) : c;
            }

            if (!demoSc.Passive && !demoSc.OnCinematic)
            {
                DemoApplySlots();
            }

            if (demoStart < 0)
            {
                demoStart = Time.unscaledTime;
                Debug.Log("[QA_DEMO] start " + demoSc.Name + " tick=" + sim.TickIndex + " job=" + p.Job + " nenStanding=" + p.NenStandingIllusion + " (PlayerPrefs nen_illusion_v1=" + PlayerPrefs.GetInt(
                    "nen_illusion_v1",
                    0) + ")");
            }

            demoFocus = p.Id;

            if (demoStep == 99)
            {
                return c;
            }

            if (demoSc.OnCinematic)
            {
                return DemoCinematic(c);
            }

            if (demoSc.Passive)
            {
                if (!demoRecording && sim.Elapsed >= 4f)
                {
                    DemoStartRecording(p.Id);
                    demoEndAt = Time.unscaledTime + demoSc.Tail;
                }

                if (demoRecording && Time.unscaledTime >= demoEndAt)
                {
                    DemoFinish();
                }

                return c; // MuseAwakeningQa scripts the presses
            }

            if (demoSc.Special)
            {
                return NenIllusionDemo(c, p);
            }

            if (p.Hp <= 0 || sim.CinematicActive || sim.NabelAnyQteActor(p.Id))
            {
                return c;
            }

            float now = Time.unscaledTime, since = now - demoStepAt;
            Vector2 boss = sim.Boss.Position;
            float dist = (boss - (Vector2)p.Position).magnitude;
            bool ready = p.AttackTime <= 0f && p.JumpHeight <= .01f && p.Invulnerable <= 0f;

            if (demoStep < 0)
            {
                bool atBoss = !demoSc.NeedBoss
                    ? sim.Elapsed >= 3f
                    : sim.Mode == EncounterMode.Fighting && p.RoomId == sim.BossRoomId && dist < 2.5f && ready && sim.Elapsed >= 3f;

                if (atBoss || now - demoStart > 40f)
                {
                    DemoStartRecording(p.Id);
                    demoStep = 0;
                    demoStepAt = now;
                    demoPressed = false;
                }

                return c;
            }

            if (demoStep < demoSc.Steps.Length)
            {
                DemoStep st = demoSc.Steps[demoStep];
                c.Skills = 0;
                c.Basic = false;

                if (!demoPressed)
                {
                    bool go = st.Press == -1
                        || st.Press == -2
                        || st.Immediate
                        || (ready && p.Cooldowns[(int)DemoId(st.Press)] <= 0f)
                        || now - demoStepAt > 9f;

                    if (!go)
                    {
                        return c;
                    }

                    demoPressed = true;
                    demoPressAt = now;
                    demoStepAt = now;

                    if (st.Press != -1)
                    {
                        c.Skills |= DemoPress(p, st.Press, "step " + demoStep);
                    }
                    else
                    {
                        Debug.Log("[QA_DEMO] wait step " + demoStep + " t=" + sim.Elapsed.ToString("F2"));
                    }
                }

                if (st.Mx != 0 || st.My != 0)
                {
                    c.Move = new Vector2(st.Mx, st.My).normalized;
                }

                if (now - demoPressAt >= st.Dur)
                {
                    demoStep++;
                    demoPressed = false;
                    demoStepAt = now;

                    if (demoStep >= demoSc.Steps.Length)
                    {
                        demoEndAt = now + demoSc.Tail;
                    }
                }

                return c;
            }

            if (now >= demoEndAt)
            {
                DemoFinish();
            }

            return c;
        }

        // a client that is not the scenario's job (e.g. the Berserker next to the Dark Templar): records the caster while the caster's skill is playing
        PlayerCommand DemoObserve(PlayerCommand c, PlayerState me)
        {
            if (demoStep == 99)
            {
                return c;
            }

            if (demoStart < 0)
            {
                demoStart = Time.unscaledTime;
            }

            if (!demoRecording)
            {
                foreach (var o in sim.Players)
                {
                    if (o.Id == me.Id || o.Job != demoSc.Job || o.ActionDuration <= 0)
                    {
                        continue;
                    }

                    var d = SkillBook.SkillsForJob(demoSc.Job).FirstOrDefault(x => x.SourceListIndex == demoSc.ObserveSkill);

                    if (d != null && o.ActiveSkill == d.Id)
                    {
                        Debug.Log("[QA_DEMO] observer sees the caster (player " + o.Id + ") cast " + d.Name + " t=" + sim.Elapsed.ToString("F2"));
                        demoFocus = o.Id;
                        DemoStartRecording(o.Id);
                        demoEndAt = Time.unscaledTime + demoSc.Tail + 2f;
                        break;
                    }
                }
            }
            else if (Time.unscaledTime >= demoEndAt)
            {
                DemoFinish();
            }

            return c;
        }

        PlayerCommand DemoCinematic(PlayerCommand c)
        {
            bool cine = sim.DragonCinematic; // Skasa / dragon INCOMING (incoming.act, 4.18 s + the original incoming camera)
            if (cine && !demoWasCine)
            {
                demoWasCine = true;
                Debug.Log("[QA_DEMO] incoming start t=" + sim.Elapsed.ToString("F2") + " tick=" + sim.TickIndex + " dragon=" + sim.BakalDragon);
                DemoStartRecording(c.PlayerId);
                demoEndAt = Time.unscaledTime + 30f;
            }
            else if (!cine && demoWasCine)
            {
                Debug.Log("[QA_DEMO] incoming end t=" + sim.Elapsed.ToString("F2"));
                demoEndAt = Time.unscaledTime + 2.5f;
                demoWasCine = false;
            }

            if (demoRecording && !demoWasCine && Time.unscaledTime >= demoEndAt)
            {
                DemoFinish();
            }

            return c;
        }

        void DemoFinish()
        {
            demoStop = true;
            demoStep = 99;
            Debug.Log("[QA_DEMO] done " + demoSc.Name + " frames=" + demoFrame);
            FlowRecord("QaDemoDone " + demoSc.Name);
        }

        // ---- nen-illusion-bomb: contact explosion near the boss, then cast away + re-press, twice ----
        void NenGo(int step)
        {
            nenStep = step;
            nenStepAt = Time.unscaledTime;
            Debug.Log("[QA_NEN] step " + step + " round=" + nenRound + " t=" + sim.Elapsed.ToString("F2"));
        }

        long NenPress(PlayerState p, string why) => DemoPress(p, 8, why);

        void NenObserve(PlayerState p)
        {
            bool alive = sim.NenIllusionAlive(p);

            if (p.NenIllusionBornTick != nenBornSeen && p.NenIllusionUntilTick > 0)
            {
                nenBornSeen = p.NenIllusionBornTick;
                Debug.Log("[QA_NEN] NenIllusionStart tick=" + sim.TickIndex + " born=" + p.NenIllusionBornTick + " until=" + p.NenIllusionUntilTick + " pos=" + p.NenIllusionPos + " standing=" + p.NenStandingIllusion);
            }

            foreach (var e in sim.Events)
            {
                if (e.Kind != "NenIllusionBomb" || e.TargetId != p.Id || !nenBombSeen.Add(e.SourceAction))
                {
                    continue;
                }

                nenBombAt = Time.unscaledTime;
                nenBossHpAtBomb = sim.Boss.Hp;
                nenBombChecked = false;
                Debug.Log("[QA_NEN] NenIllusionBomb kind=" + (Mathf.RoundToInt(e.Value) == 1
                    ? "re-press"
                    : "contact") + " reason=" + e.Value + " tick=" + sim.TickIndex + " t=" + sim.Elapsed.ToString("F2") + " pos=" + e.Position + " bossHp=" + sim.Boss.Hp.ToString("F0"));
            }

            foreach (var z in sim.Zones)
            {
                if (!z.FromPlayer
                    || z.OwnerId != p.Id
                    || z.Skill != (int)nenQaSkill
                    || z.HitIndex != RaidSimulation.NenIllusionBombHit
                    || !nenBombSeen.Add(-1000000 - z.SourceAction))
                {
                    continue;
                }

                Debug.Log("[QA_NEN] bomb zone tick=" + sim.TickIndex + " damage=" + z.Damage.ToString("F1") + " half=" + z.HalfSize + " active=" + z.ActiveTime);
            }

            if (!nenBombChecked && Time.unscaledTime - nenBombAt >= .8f)
            {
                nenBombChecked = true;
                Debug.Log("[QA_NEN] bomb result bossHp " + nenBossHpAtBomb.ToString("F0") + " -> " + sim.Boss.Hp.ToString("F0"));
            }

            if (Time.unscaledTime - nenLastLog >= 1f)
            {
                nenLastLog = Time.unscaledTime;
                Debug.Log("[QA_NEN] state step=" + nenStep + " round=" + nenRound + " tick=" + sim.TickIndex + " alive=" + alive + " cd=" + p.Cooldowns[(int)nenQaSkill].ToString("F1") + " bossHp=" + sim.Boss.Hp.ToString("F0"));
            }
        }

        PlayerCommand NenIllusionDemo(PlayerCommand c, PlayerState p)
        {
            if (nenQaSkill == SkillId.Basic)
            {
                return c;
            }

            if (nenStep == 0 && !demoRecording && demoStep < 0)
            {
                demoStep = 0;
                nenStepAt = Time.unscaledTime;
            }

            NenObserve(p);

            if (p.Hp <= 0 || sim.CinematicActive || sim.NabelAnyQteActor(p.Id))
            {
                return c;
            }

            float now = Time.unscaledTime, since = now - nenStepAt, cd = p.Cooldowns[(int)nenQaSkill];
            Vector2 boss = sim.Boss.Position;
            Vector2 pos = p.Position;
            float dist = (boss - pos).magnitude;
            bool ready = p.AttackTime <= 0f && p.JumpHeight <= .01f && p.Invulnerable <= 0f, alive = sim.NenIllusionAlive(p);

            if (nenStep > 0)
            {
                c.Skills = 0;
                c.Basic = false;
            }

            switch (nenStep)
            {
                case 0:
                    if (sim.Mode == EncounterMode.Fighting && p.RoomId == sim.BossRoomId && dist < 2.5f && ready && sim.Elapsed >= 3f
                        || since > 40f)
                    {
                        DemoStartRecording(p.Id);
                        NenGo(1);
                    }
                    break;
                case 1:
                    if (cd <= 0f && ready && (dist < 2.6f || since > 25f) && now - nenPressAt > .5f)
                    {
                        nenPressAt = now;
                        c.Skills |= NenPress(p, "contact-cast");
                        NenGo(2);
                    }
                    break;
                case 2:
                    // 2026-12-03 staging: the illusion stands at the cast spot under the caster; walk toward the screen middle for 1.2 s so it shows
                    if (alive && nenBombAt <= nenStepAt && since > .4f && since < 1.6f)
                    {
                        c.Move = new Vector2(ScreenPoint(pos).x > 640f ? -1f : 1f, 0f);
                        c.Run = true;
                    }
                    if (nenBombAt > nenStepAt)
                    {
                        if (now - nenBombAt >= 1.5f)
                        {
                            NenGo(3);
                        }
                    }
                    else if (since > 4f)
                    {
                        Debug.Log("[QA_NEN] contact: NO bomb within 4 s");
                        NenGo(3);
                    }
                    break;
                case 3:
                    {
                        Vector2 away = (Vector2)pos - (Vector2)boss;
                        away = away.sqrMagnitude < .01f ? Vector2.right : away.normalized;
                        // 2026-12-03 staging: step away toward the middle of the screen (the camera clamps at the room wall, so "away from the boss" could
                        //  park the caster -- and the standing illusion -- at the screen edge)
                        {
                            float sx = ScreenPoint(boss).x;
                            float sideX = sx > 640f ? -1f : 1f; /* ScreenPoint = the 1280 x 800 UI space */
                            away = new Vector2(sideX, away.y * .3f).normalized;
                        }

                        if (since > 2.5f && dist < 4f)
                        {
                            away = new Vector2(away.x, -Mathf.Sign(.01f + pos.y) * .9f).normalized;
                        }

                        if (dist < 6f && since < 7f)
                        {
                            c.Move = away;
                            c.Run = true;
                        }
                        else
                        {
                            c.Move = Vector2.zero;
                        }

                        if (cd <= 0f && ready && (dist >= 5.5f || since > 12f))
                        {
                            NenGo(4);
                        }
                    }
                    break;
                case 4:
                    if (cd <= 0f && ready && now - nenPressAt > .5f)
                    {
                        nenPressAt = now;
                        c.Skills |= NenPress(p, "away-cast");
                        NenGo(5);
                    }
                    break;
                case 5:
                    if (alive && sim.TickIndex >= p.NenIllusionBornTick && since > 1.4f)
                    {
                        c.Skills |= NenPress(p, "re-press");
                        NenGo(6);
                    }
                    else if (since > 6f)
                    {
                        Debug.Log("[QA_NEN] away cast: illusion never stood");
                        NenGo(6);
                    }
                    break;
                case 6:
                    if ((now - nenBombAt >= 1.6f && nenBombAt > nenStepAt) || since > 5f)
                    {
                        if (nenRound == 0)
                        {
                            nenRound = 1;
                            NenGo(1);
                        }
                        else
                        {
                            NenGo(7);
                        }
                    }
                    break;
                case 7:
                    if (since > 1.5f)
                    {
                        Debug.Log("[QA_NEN] demo done");
                        DemoFinish();
                    }
                    break;
            }

            return c;
        }

        // ---- recording: ~22 fps of the game view (JPG q88) + the focus player's screen pixel and the crop size; only while the demo runs ----
        void DemoStartRecording(int focus)
        {
            if (demoRecording)
            {
                return;
            }

            demoRecording = true;
            demoFocus = focus;
            demoDir = Path.Combine(smokeDirectory, "demo-" + demoSc.Name);
            Directory.CreateDirectory(demoDir);
            Debug.Log("[QA_DEMO] recording -> " + demoDir);
            StartCoroutine(DemoRecordCo());
        }

        IEnumerator DemoRecordCo()
        {
            string index = Path.Combine(demoDir, "frames.jsonl");
            float next = 0;
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            while (!demoStop)
            {
                yield return new WaitForEndOfFrame();

                if (Time.realtimeSinceStartup < next || sim == null || demoFocus < 0 || demoFocus >= sim.Players.Count)
                {
                    continue;
                }

                next = Mathf.Max(next + 1f / 22f, Time.realtimeSinceStartup - .02f);

                try
                {
                    PlayerState p = sim.Players[demoFocus];
                    Vector2 displayed;

                    if (!displayPositions.TryGetValue(p.Id, out displayed))
                    {
                        displayed = p.Position;
                    }

                    Vector2 ui = ScreenPoint(displayed);
                    float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
                    float px = (Screen.width - 1280 * scale) * .5f + ui.x * scale,
                        py = (Screen.height - 800 * scale) * .5f + ui.y * scale - 70f * scale;

                    if (demoSc.SkillBar)
                    {
                        px = (Screen.width - 1280 * scale) * .5f + 640 * scale;
                        py = (Screen.height - 800 * scale) * .5f + 695 * scale;
                    }

                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    string file = "frame-" + (demoFrame++).ToString("D5") + ".jpg";
                    File.WriteAllBytes(Path.Combine(demoDir, file), tex.EncodeToJPG(88));
                    Destroy(tex);
                    File.AppendAllText(index, "{\"file\":\"" + file + "\",\"t\":" + Time.realtimeSinceStartup.ToString(
                        "F3",
                        inv) + ",\"tick\":" + sim.TickIndex + ",\"w\":" + Screen.width + ",\"h\":" + Screen.height +
                     ",\"px\":" + px.ToString(
                         "F1",
                         inv) + ",\"py\":" + py.ToString(
                             "F1",
                             inv) + ",\"cw\":" + (demoSc.CropW * scale).ToString(
                                 "F0",
                                 inv) + ",\"ch\":" + (demoSc.CropH * scale).ToString("F0", inv) + "}\n");
                }
                catch (Exception e)
                {
                    Debug.LogError("[QA_DEMO] capture failed " + e.Message);
                }
            }

            Debug.Log("[QA_DEMO] recording stopped frames=" + demoFrame);
        }
    }
}
