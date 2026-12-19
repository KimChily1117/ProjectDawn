using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v137 (user 2026-11-12: "버서커 스킬도 전부 다 원작 리소스 원작 연출 (자체 제작 금지)로 리메이킹"): a Berserker skill with a PC script
    //  (Resources/BerserkerPc, Tools/ImportBerserkerPcSkills.py) plays its original body ANI chain on the PC avatar -- body frame index,
    //  per-frame DELAY and IMAGE POS offset -- with the ANIs' .ani.als layers composed behind (depth < 0) and in front of (depth > 0) the
    //  body. The skill's length on the server is that chain (RaidPcSkills), so the action clock maps 1:1 to the source timeline.
    //  Mobile removal round 1 (2026-11-19): every Berserker is drawn this way (the DNFM look and its clips are deleted).
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class BpSound
        {
            public float time;
            public string tag;
        }

        [Serializable]
        class BpPhase
        {
            public string ani, back, front, body;
            public float start, length;
            public int[] frames;
            public float[] durations, ox, oy;
            public bool loop;
            public BpSound[] sounds;
        }

        // v138: what the engine spawns besides the body (passive objects / draw-only effect ANIs), world-anchored where the caster stood at that moment
        [Serializable]
        class BpSpawn
        {
            public string effect, layer;
            public float time, x, y, length, until = -1;
            public bool loop, follow, self;
            // 2026-12-10 the object's ANI plays at 100 % whatever the caster's attack speed (no rate copy in the original's creation callback;
            //  Research/berserker-speed-scale-20261210/AUDIT.md "공통 원인 C"): its frames, grow and move run in real time after its creation
            public bool detach;
            // 2026-12-10 round 3: made >= 0 = the cast-clock moment this spawn's maker (an object with its own timer) was created; the spawn
            //  floor = [static data] 5 = 30 %): the flipbook runs at that fraction of its source speed
            public float made = -1f, rate;
            public float stretch;
            //  absent / 0 = 1. Scales the drawing about the object point; the point itself (x, y) is not scaled
            public float scale;
            // 2026-12-10 round 2 (Gore Cross, Research/berserker-vp-visuals-20261210/SPEC.md section 8): grow = [factor, seconds]: the scale
            //  object's .ptl [straight line] mover (1439c7560) -- speed a -> b over term, then b ([keep last value]). Absent = none
            public float[] grow, move;
            public BpSound[] sounds;
        }

        // v138: a PC-scripted cast plays the [PLAY SOUND] tags of its body ANIs (and of its spawned objects) at their source times;
        //  tag -> Resources/Sound/<tag lower case>[ _NN variants]. Returns false when the skill has no PC script (the Dawn cue list plays).
        bool SchedulePcSkillSounds(CombatEvent ev, SkillId skill, PlayerState p)
        {
            if (!PcScripted(p, skill))
            {
                return false;
            }

            var s = PcSkillByKey(PcKey(p, skill));

            if (s == null)
            {
                return false;
            }

            PcSoundCast(p);
            float volume = ev.TargetId == net.LocalPlayerId ? .7f : .42f;

            // objectLead < 0: `offset + time` on the cast clock. Otherwise the list belongs to an object created at `offset` (cast clock)
            //  whose own clock is real time: its sound plays objectLead + time / objectRate real seconds after the creation.
            void Add(BpSound[] list, float offset, float objectLead = -1f, float objectRate = 1f)
            {
                if (list == null)
                {
                    return;
                }

                foreach (var snd in list)
                {
                    var name = PcSoundName(snd.tag);

                    if (name == null)
                    {
                        continue;
                    }

                    if (objectLead >= 0f)
                    {
                        ScheduleSkill(name, offset, volume, ev, skill, p, objectLead + snd.time / Mathf.Max(.01f, objectRate));
                    }
                    else
                    {
                        ScheduleSkill(name, offset + snd.time, volume, ev, skill, p);
                    }
                }
            }

            int choice = RaidVpEffects.Choice(p, skill);

            foreach (var ph in s.phases ?? new BpPhase[0])
            {
                // phase sound times are already skill times
                Add(ph.sounds, 0f);
            }

            foreach (var sp in s.spawns ?? new BpSpawn[0])
            {
                float start = RaidPcSkills.BerserkerSpawnTime(skill, choice, sp.time);

                if (sp.detach || sp.made >= 0f)
                {
                    // 2026-12-11 the same clock as the spawn's picture (DrawBerserkerPc...: created on the cast clock, then real time;
                    //  a self-timed maker's spawn starts (time - made) real seconds after the maker; a non-detached one plays at the
                    //  caster's rate, a detached one at its own ANI rate)
                    float lead = sp.made >= 0f ? Mathf.Max(0f, start - sp.made) : 0f;
                    float created = sp.made >= 0f ? Mathf.Min(start, sp.made) : start;
                    Add(sp.sounds, created, lead, sp.detach ? (sp.rate > 0f ? sp.rate : 1f) : Mathf.Max(.01f, p == null ? 1f : p.ActionRate));
                }
                else
                {
                    Add(sp.sounds, start);
                }
            }      // spawn sound times are object-local
            return true;
        }

        // v156 (user 2026-11-12: "암호화된거 한번 봐봐"): the original tag rules from audio.dat (Tools/ImportPcAudioTags.py -> Sound/pc_tags.json).
        //  RANDOM: one item by PROB, an item without a tag is silence. RANDOMGROUP: one branch per cast (drawn once per group from the cast's
        //  seed -- when the engine redraws it is not read: per cast is an assumption), each PLAYTAG plays its item of that branch or nothing.
        [Serializable]
        class PcTagFile
        {
            public string tag, name;
        }

        [Serializable]
        class PcTagItem
        {
            public string tag, branch;
            public float prob;
        }

        [Serializable]
        class PcTagRandom
        {
            public string id;
            public PcTagItem[] items;
        }

        [Serializable]
        class PcTagBranch
        {
            public string id;
            public float prob;
        }

        [Serializable]
        class PcTagGroup
        {
            public PcTagBranch[] branches;
        }

        [Serializable]
        class PcTagPlay
        {
            public string id;
            public int group;
            public PcTagItem[] items;
        }

        [Serializable]
        class PcTagDoc
        {
            public PcTagFile[] files;
            public PcTagRandom[] randoms;
            public PcTagGroup[] groups;
            public PcTagPlay[] plays;
        }
        PcTagDoc pcTags;
        bool pcTagsTried;
        int pcSoundSeed;
        readonly Dictionary<string, string> pcTagFiles = new Dictionary<string, string>();
        readonly Dictionary<string, PcTagRandom> pcTagRandoms = new Dictionary<string, PcTagRandom>();
        readonly Dictionary<string, PcTagPlay> pcTagPlays = new Dictionary<string, PcTagPlay>();

        void LoadPcTags()
        {
            if (pcTagsTried)
            {
                return;
            }

            pcTagsTried = true;
            var asset = Resources.Load<TextAsset>("Sound/pc_tags");

            if (asset == null)
            {
                return;
            }

            pcTags = JsonUtility.FromJson<PcTagDoc>(asset.text);

            foreach (var f in pcTags.files ?? new PcTagFile[0])
            {
                pcTagFiles[f.tag] = f.name;
            }

            foreach (var r in pcTags.randoms ?? new PcTagRandom[0])
            {
                pcTagRandoms[r.id] = r;
            }

            foreach (var p in pcTags.plays ?? new PcTagPlay[0])
            {
                pcTagPlays[p.id] = p;
            }
        }

        // the cast whose tags are resolved next: its random-group branches stay the same for all of its sounds
        void PcSoundCast(PlayerState p)
        {
            pcSoundSeed = p == null ? 0 : p.Id * 100003 + p.ActionSequence * 31 + 7;
        }

        bool PcTagResolve(string tag, int depth, out string name)
        {
            name = null;
            LoadPcTags();

            if (string.IsNullOrEmpty(tag) || depth > 6)
            {
                return true; // silence
            }

            string file;

            if (pcTagFiles.TryGetValue(tag, out file))
            {
                name = file;
                return true;
            }

            PcTagRandom rnd;

            if (pcTagRandoms.TryGetValue(tag, out rnd))
            {
                float total = 0;

                foreach (var i in rnd.items)
                {
                    total += i.prob;
                }

                if (total <= 0)
                {
                    return true;
                }

                float roll = (float)soundRandom.NextDouble() * total;

                foreach (var i in rnd.items)
                {
                    roll -= i.prob;

                    if (roll < 0)
                    {
                        return PcTagResolve(i.tag, depth + 1, out name);
                    }
                }

                return true;
            }

            PcTagPlay play;

            if (pcTagPlays.TryGetValue(tag, out play))
            {
                var g = pcTags.groups[play.group];
                float total = 0;

                foreach (var b in g.branches)
                {
                    total += b.prob;
                }

                if (total <= 0)
                {
                    return true;
                }

                float roll = (float)new System.Random(pcSoundSeed * 7919 + play.group).NextDouble() * total;
                string branch = null;

                foreach (var b in g.branches)
                {
                    roll -= b.prob;

                    if (roll < 0)
                    {
                        branch = b.id;
                        break;
                    }
                }

                foreach (var i in play.items)
                {
                    if (i.branch == branch)
                    {
                        return PcTagResolve(i.tag, depth + 1, out name);
                    }
                }

                return true;
            }

            return false; // not an original tag we know: the older name rule below
        }
        readonly Dictionary<string, string> pcSoundNames = new Dictionary<string, string>();

        string PcSoundName(string tag)
        {
            if (string.IsNullOrEmpty(tag))
            {
                return null;
            }

            string original;

            if (PcTagResolve(tag, 0, out original))
            {
                return original;
            }

            string resolved;

            if (pcSoundNames.TryGetValue(tag, out resolved))
            {
                return resolved;
            }

            string low = tag.ToLowerInvariant();
            resolved = null;

            // R_ / RG_ tags are native random voice groups: the variants named without the prefix (Tools/ImportBerserkerPcAudio.py, assumption)
            if (low.StartsWith("r_", StringComparison.Ordinal) || low.StartsWith("rg_", StringComparison.Ordinal))
            {
                low = low.Substring(low.IndexOf('_') + 1);
            }

            foreach (var n in soundNames)
            {
                if (n == low)
                {
                    resolved = low;
                    break;
                }

                if (resolved == null && n.StartsWith(low + "_", StringComparison.Ordinal))
                {
                    resolved = low + "_";
                }
            }

            pcSoundNames[tag] = resolved;
            return resolved;
        }

        [Serializable]
        class BpSkill
        {
            public string key;
            public float length;
            public BpPhase[] phases;
            public BpSpawn[] spawns;
            //  the chain is stretched over the action (the Berserker path always does; the Muse path checks this flag)
            public bool castStretch;
        }

        [Serializable]
        class BpDoc
        {
            public BkEffect[] effects;
            public BpSkill[] skills;
        }
        Dictionary<string, BpSkill> bpSkills;

        void LoadBerserkerPc()
        {
            if (bpSkills != null)
            {
                return;
            }

            bpSkills = new Dictionary<string, BpSkill>();
            var t = Resources.Load<TextAsset>("BerserkerPc/manifest");

            if (t == null)
            {
                return;
            }

            var doc = JsonUtility.FromJson<BpDoc>(t.text);

            foreach (var e in doc.effects ?? new BkEffect[0])
            {
                fx[e.id] = e;
            }

            foreach (var s in doc.skills ?? new BpSkill[0])
            {
                if (s.key == "ragingfury" && s.spawns != null)
                {
                    foreach (var spawn in s.spawns)
                    {
                        if (spawn.effect == "bp_ragingfury_s0")
                        {
                            spawn.time = RaidRagingFury.PillarAtlasStart;
                        }
                    }
                }

                bpSkills[s.key] = s;
            }
        }

        bool PcScripted(PlayerState p, SkillId id)
        {
            if (p == null || p.Job != CharacterJob.Berserker || !SkillBook.Valid(id))
            {
                return false;
            }

            LoadBerserkerPc();
            return bpSkills.ContainsKey(SkillBook.Get(id, p.Job).Key);
        }

        // the PC script key of a cast: the Extreme Overkill summon (first press) plays its own cast chain "awaken1arm" (v138)
        static string PcKey(PlayerState p, SkillId id) => id == SkillId.ExtremeOverkill && !p.ActionOverkillFinish
            ? "awaken1arm"
            : RaidPcSkills.PresentationKey(SkillBook.For(p, id), RaidVpEffects.Choice(p, id)); // v142 the chosen VP's pattern variant (2026-12-10 + look-only VP keys)
                                        // the PC script of the player's current action (null: not a PC-scripted Berserker action)
        BpSkill PcSkillOf(PlayerState p)
        {
            if (p == null || p.Job != CharacterJob.Berserker || !SkillBook.Valid(p.ActiveSkill) || p.ActionDuration <= 0)
            {
                return null;
            }

            float age = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;

            if (age < 0 || age >= p.ActionDuration)
            {
                return null;
            }

            LoadBerserkerPc();
            BpSkill s;
            return bpSkills.TryGetValue(PcKey(p, p.ActiveSkill), out s) ? s : null;
        }

        // v138 Hop Smash charge: its slot key held (RaidSimulation.HopSmash.cs reads PlayerCommand.SkillHold)
        bool HoldSkillKeyDown()
        {
            var actor = sim != null && sim.Players.Count > 0 ? PlayerById(net == null ? 0 : net.LocalPlayerId) : null;

            if (actor != null && (actor.RestoredDownUntil > sim.TickIndex || actor.RestoredQuickStart > 0) && Input.GetKey(KeyCode.C))
            {
                return true;
            }

            if (actor != null
                && actor.ActiveSkill == SkillId.BloodyRave
                && actor.ActionDuration > 0
                && RaidVpEffects.Choice(actor, SkillId.BloodyRave) == 2)
            {
                var key = raveCommandTerminal == ProjectDawn.Network.SkillCommandKeys.Z ? KeyCode.Z :
                    raveCommandTerminal == ProjectDawn.Network.SkillCommandKeys.Space ? KeyCode.Space :
                    raveCommandTerminal == ProjectDawn.Network.SkillCommandKeys.X ? KeyCode.X :
                    raveCommandTerminal == ProjectDawn.Network.SkillCommandKeys.C ? KeyCode.C : KeyCode.None;

                if (key != KeyCode.None && Input.GetKey(key))
                {
                    return true;
                }
            }

            if (actor != null && actor.ActiveSkill == SkillId.BloodyRave && actor.ActionElapsed > 0f)
            {
                raveCommandTerminal = ProjectDawn.Network.SkillCommandKeys.None;
            }

            for (int i = 0; i < slots.Length && i < SkillBook.SlotKeyCodes.Length; i++)
            {
                if (!SkillBook.Valid(slots[i]) || !Input.GetKey(SlotKey(i)))
                {
                    continue;
                }

                var skill = SkillBook.Get(slots[i], LocalJob);

                if (skill.SourceListIndex == 190
                    || slots[i] == SkillId.HopSmash
                    || slots[i] == SkillId.BloodyRave && RaidVpEffects.Choice(actor, slots[i]) == 2
                    || skill.ChargeFullAt > 0f
                    || skill.OwnerJob == CharacterJob.FemaleDarkTemplar && skill.SourceListIndex == 105)
                {
                    return true;
                }
            }

            return false;
        }

        BpSkill PcSkillByKey(string key)
        {
            LoadBerserkerPc();
            BpSkill s;

            if (key == null)
            {
                return null;
            }

            if (bpSkills.TryGetValue(key, out s))
            {
                return s;
            }

            return MusePcReady && musePcSkills.TryGetValue(key, out s) ? s : null;
        } // v144 + the Muse manifest
          // Spawned objects of a PC-scripted cast: bottom / back layers in the actor's behind pass, front layers in the Berserker foreground pass.
          // age = the cast's source clock (track clock x action rate); origin = where the caster stood (plus the cast's own advance).
        Vector2 PcSpawnScreenPoint(Vector2 origin, Vector2? landing, float travel, int facing, float sourceX, float sourceDepth)
        {
            Vector2 floor = landing ?? (origin + new Vector2(travel * facing, 0f));
            return ScreenPoint(floor) + new Vector2(sourceX * RaidPcSkills.HitScale * facing, sourceDepth * RaidPcSkills.HitScale);
        }

        void DrawPcSpawns(
            BpSkill s,
            float age,
            Vector2 origin,
            float advance,
            float advanceDelay,
            float advanceUntil,
            int facing,
            bool behindPass,
            bool foregroundPass,
            float cancelAt,
            float extraTravel = 0f,
            float spawnScale = 1f,
            Vector2? groundLanding = null,
            SkillId evolvedSkill = SkillId.Basic,
            int evolution = 0,
            float actionRate = 1f,
            SkillTrack lungeTrack = null)
        {
            if (s == null || s.spawns == null)
            {
                return;
            }

            const float S = 1.15f;
            int spawnIndex = -1;

            foreach (var sp in s.spawns)
            {
                spawnIndex++;
                bool front = sp.layer == "front";

                if (front ? !foregroundPass : (foregroundPass || !behindPass))
                {
                    continue;
                }

                if ((sp.made >= 0f ? sp.made : sp.time) > cancelAt)
                {
                    continue; // a cancelled cast never reaches later spawns (an object already made still runs its own timer)
                }

                float start = RaidPcSkills.BerserkerSpawnTime(evolvedSkill, evolution, sp.time);
                float lead = 0f; // real seconds between the maker's creation and this spawn's start

                if (sp.made >= 0f)
                {
                    lead = Mathf.Max(0f, start - sp.made);
                    start = Mathf.Min(start, sp.made);
                }

                float t = age - start;

                if (t < 0)
                {
                    continue;
                }

                if (sp.detach || sp.made >= 0f)
                {
                    t = t / Mathf.Max(.01f, actionRate) - lead; // source clock -> real seconds since the object's creation

                    if (t < 0)
                    {
                        continue;
                    }

                    if (!sp.detach)
                    {
                        t *= actionRate; // made on the maker's real timer, played at the caster's rate
                    }
                }

                float aniRate = sp.rate > 0f ? sp.rate : 1f;

                // 2026-12-03 effect playback rate: a free-standing one-shot plays slower and its visible window is stretched by the same factor
                //  (the clip length is compared with the slowed age); a stretched spawn is tied to the cast body and an `until` spawn to the cast clock
                float spawnRate = 1f;

                if (sp.stretch > 0f)
                {
                    if (t >= sp.stretch)
                    {
                        continue;
                    }

                    t *= sp.length / sp.stretch;
                } // r2: frame delays rewritten to the cast body's length (Frenzy Cast.ani)
                else
                {
                    spawnRate = EffectPlaybackRate;

                    if (sp.until > 0 ? age >= sp.until : (!sp.loop && t * spawnRate * aniRate >= sp.length))
                    {
                        continue;
                    }
                }

                float travel = Mathf.Clamp(
                    ((sp.follow || sp.self) ? Mathf.Max(age, sp.time) : sp.time) - advanceDelay,
                    0f,
                    advanceUntil) * advance;

                if (lungeTrack != null)
                {
                    // 2026-12-10 a cast that moves by the original's own stages (SkillDef.Lunges: key-dependent, so not a fixed formula):
                    //  an attached effect rides the caster; a free one stays where the caster stood when it was created
                    if (lungeTrack.SpawnTravel == null || lungeTrack.SpawnTravel.Length != s.spawns.Length)
                    {
                        lungeTrack.SpawnTravel = new float[s.spawns.Length];

                        for (int i = 0; i < lungeTrack.SpawnTravel.Length; i++)
                        {
                            lungeTrack.SpawnTravel[i] = float.NaN;
                        }
                    }

                    if (sp.follow || sp.self)
                    {
                        travel = lungeTrack.LungeTravel;
                    }
                    else
                    {
                        if (float.IsNaN(lungeTrack.SpawnTravel[spawnIndex]))
                        {
                            lungeTrack.SpawnTravel[spawnIndex] = lungeTrack.LungeTravel;
                        }

                        travel = lungeTrack.SpawnTravel[spawnIndex];
                    }
                }
                // 2026-12-10 round 2: the object's own growth / travel on the effect's clock (the same clock the picture's frames use)
                float objectAge = t * spawnRate, objectScale = sp.scale > 0f ? sp.scale : 1f, objectTravel = 0f;

                if (sp.grow != null && sp.grow.Length == 2 && sp.grow[1] > 0f)
                {
                    objectScale *= Mathf.Lerp(1f, sp.grow[0], objectAge / sp.grow[1]);
                }

                if (sp.move != null && sp.move.Length == 3 && sp.move[2] > 0f)
                {
                    float a = sp.move[0], b = sp.move[1], term = sp.move[2];
                    objectTravel = objectAge < term
                        ? (a + (b - a) * objectAge / (2f * term)) * objectAge
                        : (a + b) * .5f * term + (objectAge - term) * b;
                }

                var at = PcSpawnScreenPoint(
                    origin,
                    groundLanding,
                    travel + extraTravel,
                    facing,
                    sp.x + objectTravel,
                    sp.y); // y: source depth px (down = nearer)
                using (new FxRateScope(this, spawnRate))
                {
                    DrawEffect(sp.effect, t * aniRate, at, S * EsK(sp.effect) * spawnScale * objectScale, facing, Color.white, sp.loop || sp.until > 0);
                }
            }
        }

        // 2026-12-08 (user: "프렌지 이펙트하고(궤적)"): the Frenzy ground combo's original blood trail, one flipbook per step
        //  (frenzy/sword1-4, sword2-4, sword3-2, sword4-2 -> bp_frenzytrail1..4, Tools/ImportBerserkerPcSkills.py). The source clock runs over the
        //  step's original body length (frenzy1..4.ani 700 / 640 / 640 / 600 ms) scaled to this action. Steps 1-2 swing in front, 3-4 behind the body.
        static readonly float[] FrenzyTrailBodySeconds = { .70f, .64f, .64f, .60f };

        void DrawFrenzyTrail(PlayerState p, Vector2 foot, int facing, bool behindPass)
        {
            if (p.ActiveSkill != SkillId.Basic || !p.ActionFrenzy || p.ActionDashAttack || p.ActionAirborne || p.ActionDuration <= 0f)
            {
                return;
            }

            int step = Mathf.Clamp(p.BasicComboStep, 0, 3);

            if ((step >= 2) != behindPass)
            {
                return;
            }

            float age = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;
            float u = age / p.ActionDuration;

            if (u < 0f || u >= 1f)
            {
                return;
            }

            LoadBerserkerPc();
            string id = "bp_frenzytrail" + (step + 1);

            if (fx.ContainsKey(id))
            {
                DrawEffect(id, u * FrenzyTrailBodySeconds[step], foot, 1.15f * EsK(id), facing, Color.white, false);
            }
        }

        bool DrawBerserkerPcSkill(PlayerState p, Vector2 foot, Color tint, int facing)
        {
            var s = PcSkillOf(p);

            if (s == null || s.phases == null || s.phases.Length == 0)
            {
                return false;
            }

            float age = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;
            float t = s.length > 0 && p.ActionDuration > 0 ? age * (s.length / p.ActionDuration) : age;
            float heldLoop = -1f;

            // 2026-12-10 Bloody Rave VP looks (RaidPcSkills.PresentationKey): their bodies are not the simulation's timeline (the base Rave).
            //  VP1 (round 2): a real variant ("bloodyrave_vp1", start body 935 ms + finish body) -- the ordinary path below plays it.
            //  VP2: CP_Start / CP_Loop / CP_End add up to the base 1.51 s with 'Create Slash' at 1.12 s like the base body (1:1); while the
            //  simulation holds the cast (VpBerserkerHeldTicks, at the slash point 1.12 s) the CP_Loop body (sub 4, the held pose) loops.
            if (p.ActiveSkill == SkillId.BloodyRave && s.key == "bloodyrave_vp2" && p.ActionDuration > 0)
            {
                t = age * (SkillBook.Get(SkillId.BloodyRave).Duration / p.ActionDuration);

                if (p.VpBerserkerHeldTicks > 0 && s.phases.Length == 3
                    && p.ActionElapsed <= RaidPcSkills.RaveAttractEnd + p.ActionRate * RaidSimulation.FixedStep)
                {
                    heldLoop = p.VpBerserkerHeldTicks * RaidSimulation.FixedStep * p.ActionRate;
                }
            }

            BpPhase ph = s.phases[s.phases.Length - 1];

            for (int i = 0; i < s.phases.Length; i++)
            {
                var x = s.phases[i];

                if (t >= x.start && t < x.start + x.length)
                {
                    ph = x;
                    break;
                }
            }

            if (heldLoop >= 0f)
            {
                ph = s.phases[1];
                t = ph.start + (ph.length > 0f ? heldLoop % ph.length : 0f);
            }

            float pt = Mathf.Clamp(t - ph.start, 0, Mathf.Max(0, ph.length - .0001f));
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

            const float S = 1.15f; // the client's character scale (bodies, the attached ALS layers and, on the server, the attack boxes)
                                   // v138 awakening bodies drawn from a skill image (Blood Riven change / jump / circle, Destruction's blood demon): no avatar in that phase
            if (!string.IsNullOrEmpty(ph.body))
            {
                DrawEffect(ph.body, pt, foot, S * EsK(ph.body), facing, tint, ph.loop);
                return true;
            }

            if (!string.IsNullOrEmpty(ph.back))
            {
                DrawEffect(ph.back, pt, foot, S * EsK(ph.back), facing, tint, ph.loop);
            }

            var body = foot + new Vector2(ph.ox[k] * facing, ph.oy[k]) * S;
            DrawAvatar(LookOf(p), ph.frames[k], body, S, facing, tint, RaidFrenzy.SwordVisible(p), false);

            if (!string.IsNullOrEmpty(ph.front))
            {
                DrawEffect(ph.front, pt, foot, S * EsK(ph.front), facing, tint, ph.loop);
            }

            return true;
        }
    }
}
