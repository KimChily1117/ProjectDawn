using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 (sound audit, Research/sound-audit-20261212/AUDIT.md bakal_mobs): the Bakal mob dungeon's dragon soldiers / drakes play
        //  their original act sounds. Data: Resources/Sound/room_mob_sounds.json (Tools/ImportRoomMobAudio.py: each mob's first [attack
        //  action], [damage action 1] and Last.act [SOUND] / [SOUND EX] tags with the frame's ms in the act's BASE ANI). Read-only view of
        //  the sim state the client already has (NabelObjective.State 1 swing / 2 hit stun, Active false = dead); no sim change.
        //  - a swing (State 1) schedules the attack cues at their ms from the swing start; cues still pending when the swing ends are
        //    dropped (the Dawn swing is shorter than some original attacks).
        //  - a hit stun (State 2) or a launch (MobAir) plays the damage tag once (the original damage act runs on any hit); death (Active
        //    turns false) plays the die tag once.
        //  - RANDOM tags pick by PROB; an item without a file is silence (audio.xml).
        //  2026-12-12 round 2: + the Nabel corridor / field mobs (seeker 0, bot 1, seeker_1 3): their acts' [PLAY SOUND] / [PLAY SOUND EX]
        //  triggers (frame ms + DELAY, rs(a,b) as prob) and the .mob [attack sound] / [damage sound] / [die sound] voices (played at the
        //  state's start: the engine's timing for those fields is 미확인).
        //  PROJECT RULE (not in the data): volume .35 (the other raid one-shots' range); at most RmMaxPerFrame plays a frame (a room has up to
        //  24 mobs); the elite (MobDragonSoldierBoss) has no damage / die [SOUND] in its acts -> silent then, as in the data.
        [Serializable]
        sealed class RmCue
        {
            public string state, tag;
            public int ms;
            public float prob; // 2026-12-12 round 2: a trigger's rs(a,b) pick (0 / absent = always)
        }

        [Serializable]
        sealed class RmMob
        {
            public int variant;
            public RmCue[] cues;
        }

        [Serializable]
        sealed class RmObj
        {
            public string id;
            public RmCue[] cues;
            public int loopFrom, loopTo; // the ANI's [LOOP START] .. [LOOP END] (ms; -1 = no loop): cues inside repeat with it
        }

        [Serializable]
        sealed class RmDoc
        {
            public RmMob[] mobs;
            public RmObj[] objects; // 2026-12-12 round 2: Nabel shared objects (monsterdead, the open field gate)
            public TsTag[] tags;
        }

        sealed class RmTrack
        {
            public int state, stateTick;
            public bool alive;
            public float swingAt = -1f;
            public int swingNext;
        }

        const float RmVolume = .35f;
        const int RmMaxPerFrame = 3;
        RmDoc rmDoc;
        bool rmTried;
        readonly Dictionary<int, RmMob> rmByVariant = new Dictionary<int, RmMob>();
        readonly Dictionary<int, RmTrack> rmTracks = new Dictionary<int, RmTrack>();
        AudioSource rmSource;
        int rmPlays;

        // called from UpdateSounds (RaidDemoApp.Sound.cs)
        void UpdateRoomMobSounds()
        {
            if (sim == null || !(sim.BakalPrelude || sim.IsNabel) || audioManager == null) // 2026-12-12 round 2: + the Nabel corridor / field mobs
            {
                rmTracks.Clear();
                return;
            }

            if (!rmTried)
            {
                rmTried = true;
                var text = Resources.Load<TextAsset>("Sound/room_mob_sounds");
                rmDoc = text != null ? JsonUtility.FromJson<RmDoc>(text.text) : null;

                if (rmDoc?.mobs != null)
                {
                    foreach (var m in rmDoc.mobs)
                    {
                        rmByVariant[m.variant] = m;
                    }

                    foreach (var t in rmDoc.tags ?? new TsTag[0])
                    {
                        tsTags[t.tag] = t; // shared tag rows (RaidDemoApp.TownSound.cs TsFind / TsPick)
                    }
                }
                else
                {
                    Debug.LogWarning("[MOB_SOUND] Resources/Sound/room_mob_sounds missing (Tools/ImportRoomMobAudio.py)");
                }
            }

            if (rmDoc == null)
            {
                return;
            }

            if (rmSource == null)
            {
                rmSource = audioManager.CreateSource();
            }

            int budget = RmMaxPerFrame;
            float now = Time.unscaledTime;

            if (sim.IsNabel)
            {
                NabelObjectSounds(ref budget);
            }

            foreach (var o in sim.NabelObjectives)
            {
                if (o.Kind != NabelObjectiveKind.CorridorMob || !(sim.IsNabel ? !IsBakalMob(o.Variant) : IsBakalMob(o.Variant)) || !rmByVariant.TryGetValue(o.Variant, out var mob))
                {
                    continue;
                }

                if (!rmTracks.TryGetValue(o.Id, out var tr))
                {
                    rmTracks[o.Id] = new RmTrack { state = o.State, stateTick = o.StateStartTick, alive = o.Active };
                    continue; // first sight: no sound for a state already running
                }

                if (tr.alive && !o.Active)
                {
                    RoomMobCue(mob, "die", 0, o.Id, ref budget);
                    tr.swingAt = -1f;
                }
                else if (o.Active && (o.State != tr.state || o.StateStartTick != tr.stateTick))
                {
                    if (o.State == 1)
                    {
                        tr.swingAt = now;
                        tr.swingNext = 0;
                    }
                    else
                    {
                        tr.swingAt = -1f;

                        if (o.State == 2 || o.State == RaidSimulation.MobAir)
                        {
                            RoomMobCue(mob, "damage", 0, o.Id, ref budget);
                        }
                    }
                }

                tr.alive = o.Active;
                tr.state = o.State;
                tr.stateTick = o.StateStartTick;

                if (tr.swingAt >= 0f && o.Active && o.State == 1)
                {
                    float ms = (now - tr.swingAt) * 1000f;
                    int i = 0;

                    foreach (var c in mob.cues)
                    {
                        if (c.state != "attack")
                        {
                            continue;
                        }

                        if (i++ < tr.swingNext || c.ms > ms)
                        {
                            continue;
                        }

                        tr.swingNext = i;
                        RoomMobPlay(c.tag, o.Id, "attack", ref budget, c.prob);
                    }
                }
            }
        }

        void RoomMobCue(RmMob mob, string state, int maxMs, int id, ref int budget)
        {
            foreach (var c in mob.cues)
            {
                if (c.state == state && c.ms <= maxMs)
                {
                    RoomMobPlay(c.tag, id, state, ref budget, c.prob);
                }
            }
        }

        // 2026-12-12 round 2 (Research/sound-audit-20261212 nabel_objects): the shared objects this client draws in a field room --
        //  monsterdead basic.act on the boss-kill return ([ON SET ACTION] PLAY SOUND NABEL_UI_MAP_TRANSITION_01, with the flash that
        //  RaidDemoApp.NabelField.cs draws from NabelCorridorStartTick) and the open gate's GateColor_18.ani (frame 0 OB_NABEL_GATE_APPEAR,
        //  frame 1 OB_NABEL_GATE_OPEN_GLITCH_LOOP_01 inside [LOOP START] .. [LOOP END], so it comes again every loop) from
        //  NabelCorridorClearTick, the clock DrawNabelFieldGate draws nf_gate_open with. A state first seen more than a second late plays
        //  only what comes after (no catch-up).
        int rmDeadKey = int.MinValue, rmGateKey = int.MinValue;
        float rmDeadPrev, rmGatePrev;

        void NabelObjectSounds(ref int budget)
        {
            if (rmDoc.objects == null || !NabelFieldRoomView)
            {
                rmDeadKey = rmGateKey = int.MinValue;
                return;
            }

            foreach (var ob in rmDoc.objects)
            {
                bool dead = ob.id == "monsterdead";
                bool on = dead ? sim.NabelBossRoomCleared : ob.id == "gate_open" && sim.NabelGateOpen;
                int key = dead ? sim.NabelCorridorStartTick : sim.NabelCorridorClearTick;
                float ms = (PresentationVisualTick - key) / 60f * 1000f;

                if (!on || ms < 0f)
                {
                    if (dead) rmDeadKey = int.MinValue; else rmGateKey = int.MinValue;
                    continue;
                }

                ref int seenKey = ref (dead ? ref rmDeadKey : ref rmGateKey);
                ref float prev = ref (dead ? ref rmDeadPrev : ref rmGatePrev);

                if (seenKey != key)
                {
                    seenKey = key;
                    prev = ms > 1000f ? ms : -1f; // joined late: no catch-up
                }

                foreach (var c in ob.cues)
                {
                    float at = c.ms;

                    if (ob.loopFrom >= 0 && ob.loopTo > ob.loopFrom && c.ms >= ob.loopFrom && ms >= c.ms)
                    {
                        float period = ob.loopTo - ob.loopFrom;
                        at = c.ms + Mathf.Floor((ms - c.ms) / period) * period; // the latest repeat at or before now
                    }

                    if (at > prev && at <= ms)
                    {
                        RoomMobPlay(c.tag, -1, ob.id, ref budget, c.prob);
                    }
                }

                prev = ms;
            }
        }

        void RoomMobPlay(string tagName, int id, string state, ref int budget, float prob = 0f)
        {
            if (budget <= 0 || !TsFind(tagName, out var tag))
            {
                return;
            }

            if (prob > 0f && prob < 1f && tsRandom.NextDouble() >= prob)
            {
                return; // the act picked another behavior (rs)
            }

            string file = TsPick(tag);

            if (file == null)
            {
                return; // a silent RANDOM item
            }

            budget--;

            if (audioManager.PlaySound(rmSource, file, RmVolume))
            {
                rmPlays++;
                Debug.Log("[MOB_SOUND] play mob=" + id + " state=" + state + " tag=" + tagName + " file=" + file + " n=" + rmPlays);
            }
        }
    }
}
