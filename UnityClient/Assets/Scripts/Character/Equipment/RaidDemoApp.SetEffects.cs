using System.Collections.Generic;
using DnfRaidDemo;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-11-20 set options (Research/SET-OPTIONS-20261120.md), client side:
    //  * [장비 옵션 조작키] = B by default (rebindable since 2026-12-11, see LatchEquipmentCommandKey) -> PlayerCommand.EquipmentCommand
    //  * 구원의 이기 gauge: the original particle of the step (ap 402 [string data] Anton_Epic/1..6, [float data] 1 20 40 60 80 100) on the fighter
    //  * open: the Berserker's weapon look becomes ap 407's swordman lswd variation 45 0 (lswd:4500); the Muse has no row and keeps her bow
    public sealed partial class RaidDemoApp
    {
        bool equipmentCommandPressed;
        static readonly string[] IkiGaugeFx =
        {
            "nf_eq_iki_g1",
            "nf_eq_iki_g2",
            "nf_eq_iki_g3",
            "nf_eq_iki_g4",
            "nf_eq_iki_g5",
            "nf_eq_iki_g6"
        };
        readonly Dictionary<string, string> ikiLookCache = new Dictionary<string, string>();

        // QA only (--set-qa): open the 구원의 이기 as soon as the gauge is full, and capture the set-option moments of the local fighter
        bool setQa, setQaRead;
        int setQaOpenShots, setQaBuffShots, setQaGaugeShot = -1, setQaProcShots, setQaLastProcCount;

        PlayerCommand SetQaCommand(PlayerCommand cmd)
        {
            if (!setQaRead)
            {
                setQaRead = true;
                setQa = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--set-qa") >= 0;
            }

            if (!setQa || sim == null || cmd.PlayerId < 0 || cmd.PlayerId >= sim.Players.Count)
            {
                return cmd;
            }

            var p = sim.Players[cmd.PlayerId];

            if (RaidSetEffects.IkiActive(p)
                && p.IkiOpenUntil == 0
                && p.IkiGauge >= RaidSetEffects.IkiGaugeMax
                && sim.TickIndex >= p.IkiReadyTick)
            {
                cmd.EquipmentCommand = true;
            }

            int step = RaidSetEffects.IkiParticleStep(p.IkiGauge);

            if (RaidSetEffects.IkiActive(p) && p.IkiOpenUntil == 0 && step > setQaGaugeShot && step >= 2)
            {
                setQaGaugeShot = step;
                Capture("set-iki-gauge" + (step + 1) + ".png");
            }

            if (p.IkiOpenUntil > 0 && setQaOpenShots < p.IkiOpenCount && setQaOpenShots < 3)
            {
                setQaOpenShots = p.IkiOpenCount;
                Capture("set-iki-open" + p.IkiOpenCount + ".png");
            }

            if (sim.TickIndex < p.SetBuffUntil && setQaBuffShots < 2 && p.SetBuffUntil - sim.TickIndex > 1100)
            {
                setQaBuffShots++;
                Capture("set-wesley-buff" + setQaBuffShots + ".png");
            }

            if (p.SetProcCount != setQaLastProcCount)
            {
                setQaLastProcCount = p.SetProcCount;

                if (setQaProcShots < 2)
                {
                    setQaProcShots++;
                    Capture("set-proc" + setQaProcShots + ".png");
                }
            }

            if (setQa && Time.frameCount % 600 == 0)
            {
                Debug.Log("[SET_QA] tick=" + sim.TickIndex + " set=" + p.PcSetId + " gauge=" + p.IkiGauge + " open=" + (p.IkiOpenUntil > 0) + " opens=" + p.IkiOpenCount + " procs=" + p.SetProcCount + " buff=" + (sim.TickIndex < p.SetBuffUntil) + " superArmor=" + sim.SetSuperArmor(p) + " atkRate=" + p.ActionRate.ToString("0.000"));
            }

            return cmd;
        }

        // round 2 QA (--walk-qa, coordinator request: town-walk checklist screens): in town walk 1.6 s then stand 1.2 s; in the raid a single
        //  press walk, a same-direction double tap (RaidRunInput, the same class the keyboard uses) run, then a dodge -- each captured
        int walkQaDir, walkQaStep;
        bool walkQaPrevHeld, walkQaDashed;
        bool walkQa, walkQaRead;
        float walkQaTownAt = -1f, walkQaRaidAt = -1f;
        bool walkQaTownDone;
        int walkQaShots;
        readonly RaidRunInput walkQaRun = new RaidRunInput();

        bool WalkQaOn()
        {
            if (!walkQaRead)
            {
                walkQaRead = true;
                walkQa = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--walk-qa") >= 0;
            }

            return walkQa;
        }

        bool RunWalkQaTown()
        {
            if (!WalkQaOn() || walkQaTownDone)
            {
                return false;
            }

            if (walkQaTownAt < 0f)
            {
                walkQaTownAt = Time.unscaledTime;
            }

            float t = Time.unscaledTime - walkQaTownAt;

            if (t > 1.0f && (walkQaShots & 1) == 0)
            {
                walkQaShots |= 1;
                Capture("town-walk.png");
            }

            if (t > 2.4f && (walkQaShots & 2) == 0)
            {
                walkQaShots |= 2;
                Capture("town-idle.png");
            }

            if (t > 2.8f)
            {
                walkQaTownDone = true;
                return false;
            }

            return true;
        }

        Vector2 WalkQaTownDelta(Vector2 delta, float x)
        {
            if (!WalkQaOn() || walkQaTownDone || walkQaTownAt < 0f)
            {
                return delta;
            }

            float t = Time.unscaledTime - walkQaTownAt;
            return t < 1.6f ? new Vector2(x > 0f ? -1f : 1f, 0f) : Vector2.zero;
        }

        PlayerCommand WalkQaRaid(PlayerCommand cmd)
        {
            if (!WalkQaOn() || sim == null || sim.Mode != EncounterMode.Fighting || cmd.PlayerId < 0 || cmd.PlayerId >= sim.Players.Count)
            {
                return cmd;
            }

            var p = sim.Players[cmd.PlayerId];

            if (p.Hp <= 0f)
            {
                return cmd;
            }

            float now = Time.unscaledTime;

            if (walkQaRaidAt < 0f)
            {
                if (sim.TickIndex < 360)
                {
                    return cmd;
                }

                walkQaRaidAt = now;
                walkQaRun.Reset();
            }

            float t = now - walkQaRaidAt;

            if (t > 3.4f)
            {
                return cmd;
            }

            if (walkQaDir == 0)
            {
                walkQaDir = p.Position.x > 0f ? -1 : 1;
            }

            int dir = walkQaDir;
            bool held;

            // key-down edges come from the held level; the double tap is a press / release / press on three consecutive calls (a few frames,
            //  inside the 0.25 s window whatever the frame rate)
            if (t < 1.2f)
            {
                held = true;
            }
            else if (t < 1.5f)
            {
                held = false;
            }
            else if (walkQaStep == 0)
            {
                held = true;
                walkQaStep = 1;
            }
            else if (walkQaStep == 1)
            {
                held = false;
                walkQaStep = 2;
            }
            else
            {
                held = t < 3.0f;
            }

            bool pressed = held && !walkQaPrevHeld;
            walkQaPrevHeld = held;
            walkQaRun.SampleKeys(held && dir < 0, held && dir > 0, pressed && dir < 0, pressed && dir > 0, now);
            cmd.Move = held ? new Vector2(dir, 0f) : Vector2.zero;
            cmd.Run = walkQaRun.Running;
            cmd.Basic = false;
            cmd.Skills = 0;
            cmd.Jump = false;
            cmd.Dash = t >= 3.0f && !walkQaDashed;

            if (cmd.Dash)
            {
                walkQaDashed = true;
            }

            if (t > .8f && (walkQaShots & 4) == 0)
            {
                walkQaShots |= 4;
                Capture("raid-walk.png");
            }

            if (t > 2.4f && (walkQaShots & 8) == 0)
            {
                walkQaShots |= 8;
                Capture("raid-run.png");
                Debug.Log("[WALK_QA] run=" + walkQaRun.Running + " tick=" + sim.TickIndex);
            }

            if (t > 3.1f && (walkQaShots & 16) == 0)
            {
                walkQaShots |= 16;
                Capture("raid-dodge.png");
            }

            return cmd;
        }

        // 2026-12-11 (user: "장비 옵션 b키 ... esc를 통해서 부여"): the key is rebindable in the original key setting window (Esc -> 게임 설정 ->
        //  단축키 설정, RaidDemoApp.UiHotkey.cs). Original: ONE function <25::hotkey_102> 장비 옵션 조작키 = clientonly/hotkeysystem_ver3.co
        //  [key] `I99` `dungeon` `left` (= the (USEITEMSKILL) token of the sets' [command] blocks). Research/bkey-ui-20261211/NOTES.md.
        //  Default: the older original tables (clientonly/hotkeysystem.co, hotkeysystem_ver2.co) give VK 20 = Caps Lock; the current _ver3 table
        //  has no default column (the live default is 미확인). PROJECT RULE: the default stays B (this game's key since 2026-11-20).
        //  PROJECT RULE: saved per job next to the skill slot keys (JobSlotPref + "/equipKey"), same allowed keys as the slots (ValidSlotKey).
        const KeyCode DefaultEquipmentKey = KeyCode.B;
        KeyCode customEquipmentKey = DefaultEquipmentKey;

        string EquipmentKeyPref => JobSlotPref + "/equipKey";

        KeyCode LoadEquipmentKey()
        {
            KeyCode key;
            return System.Enum.TryParse(AccountPrefs.GetString(EquipmentKeyPref, ""), out key) && ValidSlotKey(key) ? key : DefaultEquipmentKey;
        }

        KeyCode EquipmentKey()
        {
            LoadSlotBindings(); // loads customEquipmentKey with the job's slot keys
            return customEquipmentKey;
        }

        void LatchEquipmentCommandKey()
        {
            if (hotkeyWindow)
            {
                return; // the key setting window takes key presses (PROJECT RULE)
            }

            equipmentCommandPressed |= Input.GetKeyDown(EquipmentKey());
        }

        // the look drawn in battle: the 구원의 이기 open swaps the Berserker's weapon part (cached, no allocation per frame)
        string LookOf(PlayerState p)
        {
            if (p == null)
            {
                return "";
            }

            if (p.Job != CharacterJob.Berserker || sim == null || !RaidSetEffects.IkiOpen(p, sim.TickIndex) || string.IsNullOrEmpty(p.Look))
            {
                return p.Look;
            }

            string v;

            if (ikiLookCache.TryGetValue(p.Look, out v))
            {
                return v;
            }

            var parts = p.Look.Split('|');
            bool found = false;

            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("weapon:", System.StringComparison.Ordinal))
                {
                    parts[i] = "weapon:" + RaidSetEffects.IkiOpenWeaponLook;
                    found = true;
                }
            }

            v = found ? string.Join("|", parts) : p.Look + "|weapon:" + RaidSetEffects.IkiOpenWeaponLook;
            ikiLookCache[p.Look] = v;
            return v;
        }

        // round 2: 자연의 수호자 spell objects (PlayerState.SetObjects, RaidSetEffects.ObjectLifeMs) -- the original MOTION stacks
        //  (Tools/ImportNabelFireArt.py eq_nat_*), staged by the .act triggers; a finished non-looping stage holds its last frame until
        //  the object's DESTROY. Black Swarm (48602) has no image (its .ptl particles are not imported).
        void DrawSetObjects(PlayerState owner)
        {
            if (owner == null || owner.SetObjects == null || sim == null)
            {
                return;
            }

            LoadNabelFire();

            for (int s = 0; s < RaidSetEffects.ObjectSlots; s++)
            {
                int k = s * RaidSetEffects.ObjectStride;
                int po = (int)owner.SetObjects[k];

                if (po == 0 || (int)owner.SetObjects[k + 3] != ViewedRoom)
                {
                    continue;
                }

                float age = (sim.TickIndex - owner.SetObjects[k + 4]) * RaidSimulation.FixedStep;

                if (age < 0)
                {
                    continue;
                }

                var at = new Vector2(owner.SetObjects[k + 1], owner.SetObjects[k + 2]);
                int facing = owner.SetObjects[k + 5] < 0 ? -1 : 1;
                Vector2 foot = ScreenPoint(at);

                switch (po)
                {
                    case 48610:
                        if (age < .89f)
                        {
                            NatStage("nf_eq_nat_48610", age, foot, facing);
                        }
                        else if (age < 1.49f)
                        {
                            NatStage("nf_eq_nat_48611", age - .89f, foot, facing);
                        }

                        break;
                    case 48614:
                        if (age < 2.31f)
                        {
                            NatStage(
                                "nf_eq_nat_10575",
                                age,
                                ScreenPoint(at + new Vector2(0f, 5f * RaidPcSkills.HitScale / RaidPcSkills.PxY)),
                                facing);
                        }

                        if (age < 2.88f)
                        {
                            NatStage("nf_eq_nat_48614", age, foot, facing);
                        }

                        break;
                    case 48620:
                        if (age < 3.6f)
                        {
                            NatStage("nf_eq_nat_48620", age, foot, facing);
                        }

                        if (age >= 1.2f && age < 2.401f)
                        {
                            NatStage("nf_eq_nat_48621", age - 1.2f, foot, facing);
                        }

                        break;
                    case 48612:
                        if (age < 1.15f)
                        {
                            NatStage("nf_eq_nat_48612", age, foot, facing);
                        }

                        if (age >= .88f && age < 2.03f)
                        {
                            float t = age - .88f, moving = Mathf.Max(0f, t - .08f);
                            var last = at + new Vector2(
                                400f * moving * facing * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                                owner.SetObjects[k + 6] * moving * RaidPcSkills.HitScale / RaidPcSkills.PxY);
                            NatStage("nf_eq_nat_48613", t, ScreenPoint(last), facing);
                        }
                        break;
                }
            }
        }

        void NatStage(string id, float age, Vector2 foot, int facing)
        {
            BkEffect e;

            if (!fx.TryGetValue(id, out e))
            {
                return;
            }

            float len = EffectLength(e);

            if (len > 0f && age >= len)
            {
                age = len - .001f; // hold the last frame until the object's DESTROY
            }

            NfDraw(id, age, foot, 1.15f, facing, false);
        }

        // the gauge particle around the fighter (behind = false: drawn after the body, like the original's character-attached effect)
        void DrawSetEffects(PlayerState p, Vector2 foot, int facing)
        {
            if (p == null || !RaidSetEffects.IkiActive(p) || p.Hp <= 0f || sim == null)
            {
                return;
            }

            if (p.IkiOpenUntil > 0)
            {
                return; // ap 402 is removed while open
            }

            int step = RaidSetEffects.IkiParticleStep(p.IkiGauge);

            if (step < 0)
            {
                return;
            }

            LoadNabelFire();
            NfDraw(IkiGaugeFx[step], Time.unscaledTime, foot, 1.15f, facing, true);
        }
    }
}
