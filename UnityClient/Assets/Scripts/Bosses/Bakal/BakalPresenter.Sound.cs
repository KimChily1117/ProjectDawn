using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-12 sound audit round 2 (Research/sound-audit-20261212/AUDIT.md, Tools/ImportBakalBodySounds.py): the Bakal and dragon body
    //  sounds the project never played, from the original data only.
    //  1. Body clips (Resources/Sound/pose_sounds.json): the simulation already reports the original body ANI and frame of the boss
    //     (RaidSimulation.MonsterBodyPose(-1): Bakal phase 1 / 2 every action, RaidSimulation.BakalBody.cs; the dragons' base actions,
    //     RaidMonsterPose.cs DragonBody). Each clip's cues = its ANI's [PLAY SOUND] frames + the [SOUND EX] / [SOUND] and frame-triggered
    //     [PLAY SOUND] of every act whose [BASE ANI] is that ANI. A cue plays when its frame is entered; a [LOOP] pass replays the ANI's
    //     own sounds only (the act sounds are once per action), a restarted one-shot clip (Bakal's stomp waves) plays all again.
    //     PROJECT RULE: when the clip changes or the frame jumps more than SkipLimit frames (a late join, a hitch), only the frame now
    //     shown plays -- a backlog of skipped frames is not played at once.
    //  2. Dragon actions without a body pose (Resources/Sound/bakal_dragon_sounds_audit.json, loaded by RaidDemoApp.LoadDragonCues next to
    //     bakal_dragon_sounds.json): DragonCueActSa maps the sim action / sub to the original act; the links are the ones the simulation
    //     files state in their headers (RaidSimulation.BakalVariety.cs, SkasaPhase2.cs, SkasaMaze.cs, HismarPhase2.cs, SpirazziMain.cs).
    //  Sounds go through RaidDemoApp.PlaySound (RaidAudioManager). Reads only fields DawnRaidTransport copies (Boss, Dragon*, MonsterPoseState).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            [Serializable]
            sealed class PsCue
            {
                public int frame;
                public string tag;
                public int once; // 1 = an act sound ([SOUND EX] / triggered [PLAY SOUND]): once per action, not again when a looping clip wraps
            }

            [Serializable]
            sealed class PsClip
            {
                public string id;
                public PsCue[] cues;
            }

            [Serializable]
            sealed class PsTag
            {
                public string tag;
                public string[] files;
                public float[] probs;
            }

            [Serializable]
            sealed class PsDoc
            {
                public PsClip[] clips;
                public PsTag[] tags;
            }

            const int SkipLimit = 3;
            const float PoseVolume = .75f;
            Dictionary<string, PsClip> psClips;
            Dictionary<string, PsTag> psTags;
            bool psLoaded;
            RaidDamageBoxes.Clip psClip;
            int psFrame = -1, psPlays;

            // true while the original body sounds own the Bakal body (RaidDemoApp.Sound.cs then skips its older per-event Bakal stand-ins)
            internal bool PoseSoundsOwnBakal { get; private set; }

            void LoadPoseSounds()
            {
                if (psLoaded)
                {
                    return;
                }

                psLoaded = true;
                var t = Resources.Load<TextAsset>("Sound/pose_sounds");

                if (t == null)
                {
                    Debug.LogWarning("[BAKAL_SOUND] Resources/Sound/pose_sounds missing (Tools/ImportBakalBodySounds.py)");
                    return;
                }

                var doc = JsonUtility.FromJson<PsDoc>(t.text);
                psClips = new Dictionary<string, PsClip>(StringComparer.Ordinal);
                psTags = new Dictionary<string, PsTag>(StringComparer.Ordinal);

                if (doc.tags != null)
                {
                    foreach (var g in doc.tags)
                    {
                        psTags[g.tag] = g;
                    }
                }

                if (doc.clips != null)
                {
                    foreach (var c in doc.clips)
                    {
                        psClips[c.id] = c;
                    }
                }
            }

            string PsPick(string tag)
            {
                PsTag g;

                if (!psTags.TryGetValue(tag, out g) || g.files == null)
                {
                    return null;
                }

                float r = (float)A.soundRandom.NextDouble() * 100f, acc = 0;

                for (int i = 0; i < g.files.Length && i < g.probs.Length; i++)
                {
                    acc += g.probs[i];

                    if (r < acc)
                    {
                        return string.IsNullOrEmpty(g.files[i]) ? null : g.files[i];
                    }
                } // the rest of 100 % = silence
                return null;
            }

            // called every frame from RaidDemoApp.UpdateDragonCues
            internal void UpdatePoseSounds()
            {
                var sim = A.sim;
                bool bakal = sim != null && A.inGame && sim.IsBakalContent && sim.Mode == EncounterMode.Fighting && sim.BakalPoseKind >= 0;
                bool dragon = sim != null && A.inGame && sim.InDragonBossRoom && sim.Mode == EncounterMode.Fighting && A.ViewedRoom == RaidSimulation.BossRoom;
                MonsterPose pose;

                if (!bakal && !dragon || !sim.MonsterBodyPose(-1, out pose) || pose.Clip == null)
                {
                    PoseSoundsOwnBakal = false;
                    psClip = null;
                    psFrame = -1;
                    return;
                }

                LoadPoseSounds();
                PoseSoundsOwnBakal = bakal && psClips != null;

                if (psClips == null)
                {
                    return;
                }

                int from;
                bool wrapped = false;

                if (!ReferenceEquals(pose.Clip, psClip) || psFrame < 0)
                {
                    from = pose.Frame; // a new clip: only the frame now shown
                }
                else if (pose.Frame < psFrame)
                {
                    from = pose.Frame <= SkipLimit ? 0 : pose.Frame; // the clip looped / restarted: its frames play again
                    wrapped = pose.Clip.Loop; // a [LOOP] pass replays the ANI's own sounds only; a restarted one-shot is a new action
                }
                else if (pose.Frame == psFrame)
                {
                    return;
                }
                else
                {
                    from = pose.Frame - psFrame > SkipLimit + 1 ? pose.Frame : psFrame + 1;
                }

                psClip = pose.Clip;
                psFrame = pose.Frame;
                PsClip c;

                if (!psClips.TryGetValue(pose.Clip.Id, out c) || c.cues == null)
                {
                    return;
                }

                foreach (var q in c.cues)
                {
                    if (q.frame < from || q.frame > pose.Frame || wrapped && q.once != 0)
                    {
                        continue;
                    }

                    string file = PsPick(q.tag);
                    psPlays++;
                    Debug.Log((dragon ? "[DRAGON_SOUND] pose dragon=" + sim.BakalDragon : "[BAKAL_SOUND] pose phase=" + sim.Boss.Phase) + " clip=" + c.id + " frame=" + q.frame
                     + " tag=" + q.tag + " file=" + (file ?? "silent") + " n=" + psPlays);

                    if (file != null)
                    {
                        A.PlaySound(file, PoseVolume);
                    }
                }
            }

            // ================= dragon actions without a body pose -> original act (bakal_dragon_sounds_audit.json) =================
            internal string DragonCueActSa(int d, int a)
            {
                if (A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;

                if (d == DragonRules.Skasa)
                {
                    if (a == RaidSimulation.DragonActSkasaWing)
                    {
                        return sub == 0 ? "sa_wing_jump" : "sa_wing_attack";
                    }

                    if (a == RaidSimulation.DragonActSkasaMove)
                    {
                        return sub == 0 ? "sa_move_ready" : "sa_move_attack";
                    }

                    if (a == RaidSimulation.DragonActSkasaMainDive)
                    {
                        return "sa_p1_dive";
                    }

                    if (a == RaidSimulation.DragonActSkasaMainTrace)
                    {
                        return "sa_p1_trace";
                    }

                    if (a == RaidSimulation.DragonActSkasaMainAttack)
                    {
                        return "sa_p1_attack";
                    }

                    if (a == RaidSimulation.DragonActSkasaMainRoar)
                    {
                        return "sa_p1_roar";
                    }

                    if (a == RaidSimulation.DragonActSkasaWeather)
                    {
                        return "sa_weather";
                    }

                    if (a == RaidSimulation.DragonActSkasaGroggy)
                    {
                        return "sa_groggy";
                    }

                    if (a == RaidSimulation.DragonActSkasaMazeDive)
                    {
                        return "sa_p2_dive";
                    }

                    if (a == RaidSimulation.DragonActSkasaMoveMap)
                    {
                        return "sa_p2_movemap";
                    }

                    if (a == RaidSimulation.DragonActSkasaCasting)
                    {
                        return "sa_p2_casting";
                    }

                    if (a == RaidSimulation.DragonActSkasaMazeBreath)
                    {
                        return "sa_p2_breath";
                    }

                    if (a == RaidSimulation.DragonActSkasaGroggy2)
                    {
                        return "sa_groggy2";
                    }

                    if (a == RaidSimulation.DragonActPhaseShift)
                    {
                        return sub == SkasaPhase2Rules.SubDive ? "sa_ps_dive" : sub == SkasaPhase2Rules.SubJump ? "sa_ps_jump" : sub == SkasaPhase2Rules.SubChange ? "sa_ps_change" : null;
                    }

                    return null;
                }

                if (d == DragonRules.Hismar)
                {
                    if (a == RaidSimulation.DragonActPhaseShift)
                    {
                        return sub == HismarP2Rules.SubRc ? "hm_ps_rc" : sub == HismarP2Rules.SubReady ? "hm_ps_ready" : sub == HismarP2Rules.SubShift ? "hm_ps_shift" : null;
                    }

                    if (a == RaidSimulation.DragonActHismarRoarFront)
                    {
                        return sub >= HismarP2Rules.RfReady && sub <= HismarP2Rules.RfFinish ? RfKeys[sub - HismarP2Rules.RfReady] : null;
                    }

                    if (a == RaidSimulation.DragonActHismarGroggy)
                    {
                        return "hm_groggy2";
                    }

                    if (a == RaidSimulation.DragonActHismarRoarShoot)
                    {
                        return sub == BakalVarietyRules.SubReady ? "hm_rs_0" : sub == BakalVarietyRules.SubMoveBack ? "hm_rs_1" : sub == BakalVarietyRules.SubShoot ? "hm_rs_2" : null;
                    }

                    return null;
                }

                if (d == DragonRules.Spirazzi)
                {
                    if (a == RaidSimulation.DragonActSpzAtt1)
                    {
                        return "sp_att1";
                    }

                    if (a == RaidSimulation.DragonActSpzBite)
                    {
                        return sub == 0 ? "sp_bite_0" : "sp_bite_1";
                    }

                    if (a == RaidSimulation.DragonActSpzPressure)
                    {
                        return "sp_press";
                    }

                    if (a == RaidSimulation.DragonActSpzFume)
                    {
                        return "sp_fume";
                    }

                    if (a == RaidSimulation.DragonActSpzSockStart)
                    {
                        return "sp_sock_s";
                    }

                    if (a == RaidSimulation.DragonActSpzSockLoop)
                    {
                        return "sp_sock_l";
                    }

                    if (a == RaidSimulation.DragonActSpzSockEnd)
                    {
                        return "sp_sock_e";
                    }

                    if (a == RaidSimulation.DragonActSpzGlider)
                    {
                        return "sp_glider";
                    }

                    if (a == RaidSimulation.DragonActSpzSpawnZombie)
                    {
                        return "sp_zombie";
                    }

                    if (a == RaidSimulation.DragonActSpzFrenzy)
                    {
                        return "sp_frenzy";
                    }
                }

                return null;
            }

            static readonly string[] RfKeys = { "hm_rf_0", "hm_rf_1", "hm_rf_2", "hm_rf_3", "hm_rf_4", "hm_rf_5", "hm_rf_6", "hm_rf_7" };
        }
    }
}
