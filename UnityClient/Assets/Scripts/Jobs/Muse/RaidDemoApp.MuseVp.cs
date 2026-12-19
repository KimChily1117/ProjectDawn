using System.Collections.Generic;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-10 Muse VP2 objects whose life the simulation decides (RaidSimulation.MuseVp.cs, Research/muse-vp-patterns-20261210):
    //  드랍 더 비트 VP2 stage (AmpStart_00 840 ms -> AmpLoop_00 until the explosion, AmpBack* behind; StageExplosion_00 / Back at the
    //  explosion, the amp fading over 300 ms), 사운드 오브 뮤즈 VP2 session (Drum / Guitar / Keyboard_Body + its wave), 스페셜 오프닝 VP2
    //  camera flash, and CONFUSE (Common/ActiveStatus/Animation/Renewal/Confuse_00.ani at head height, R_CONDITION_CONFUSE).
    //  Effects: Resources/MusePc presentation-only keys muse_dropthebeat_vp2_stage / muse_soundofmuse_vp2_session /
    //  muse_specialopening_vp2_flash (Tools/ImportBerserkerPcSkills.py --job-archer), nf_st_confuse (Tools/ImportNabelFireArt.py).
    public sealed partial class RaidDemoApp
    {
        const string JobStateMuseVp = "뮤즈 VP 오브젝트";
        const float MuseAmpStart = .84f, MuseStageFade = .3f;
        //  (60 ms) attaches FrontLoop_00 / BackLoop_00 and starts the BigBottom_00 timer (500 ms, first at once); MiniBottomA / B
        //  alternate on a 300 ms timer from the object's creation (first at once). Floor effects (layer field 2 = bottom) at the stage point.
        //  Order: the timer zeroes its count at the first check and adds one per fire (1401489a0: 140148a29, 140148d96), 1413e05a0 reads
        //  it after the fire (1401485a0) and odd = MiniBottomB -> B, A, B, ... Each effect is turned rand % 12 x 30 degrees: ADD_EFFECT
        //  fixed hash of the stage and the fire number picks it, so every client shows the same one).
        const float MuseStageCreateEffect = .06f, MuseBigBottomEvery = .5f, MuseMiniBottomEvery = .3f, MuseBottomLength = .72f;
        const float RaidMuseWaveDepth = MuseRules.WaveDepthPx * RaidPcSkills.HitScale / RaidPcSkills.PxY;
        readonly HashSet<long> museVpSoundPlayed = new HashSet<long>();

        // the chosen VP2 pattern's own manifest key (muse_<skill>_vp2) when the manifest has it, else the base skill's key
        string MusePcSkillKey(PlayerState p, SkillId id)
        {
            string key = SkillBook.Get(id, CharacterJob.Muse).Key;

            if (p == null || musePcSkills == null)
            {
                return key;
            }

            string vp = SkillBook.ForUnscaled(p, id).Key;
            return vp != key && musePcSkills.ContainsKey(vp) ? vp : key;
        }

        BpSpawn MuseVpSpawn(string key, int index)
        {
            if (!MusePcReady)
            {
                return null;
            }

            BpSkill s;
            return musePcSkills.TryGetValue(key, out s) && s.spawns != null && index >= 0 && index < s.spawns.Length ? s.spawns[index] : null;
        }

        void DrawMuseVpSpawn(string key, int index, float age, Vector2 at, float scale, int facing, float alpha, bool loop)
        {
            var sp = MuseVpSpawn(key, index);

            if (sp == null || age < 0f || !loop && age >= sp.length)
            {
                return;
            }

            DrawEffect(sp.effect, age, at, 1.15f * EsK(sp.effect) * scale, facing, new Color(1f, 1f, 1f, alpha), loop);
        }

        // the object's [PLAY SOUND] frames, once each (key = player, object birth, spawn, sound)
        void MuseVpSounds(PlayerState p, string key, int index, int born, float age)
        {
            var sp = MuseVpSpawn(key, index);

            if (sp == null || sp.sounds == null || audioSource == null)
            {
                return;
            }

            for (int i = 0; i < sp.sounds.Length; i++)
            {
                float t = sp.sounds[i].time;

                if (age >= t && age < t + .3f)
                {
                    MuseVpPlay(sp.sounds[i].tag, p, born, index * 16 + i);
                }
            }
        }

        void MuseVpPlay(string tag, PlayerState p, int born, int slot)
        {
            long k = ((long)(p.Id + 1) << 48) ^ ((long)born << 12) ^ slot;

            if (!museVpSoundPlayed.Add(k))
            {
                return;
            }

            if (museVpSoundPlayed.Count > 4096)
            {
                museVpSoundPlayed.Clear();
                museVpSoundPlayed.Add(k);
            }

            string name = PcSoundName(tag);

            if (name != null)
            {
                PlaySound(name, net != null && p.Id == net.LocalPlayerId ? .6f : .35f);
            }
        }

        bool MuseVpVisible(PlayerState p) => p != null && p.Job == CharacterJob.Muse && sim != null && p.Id >= 0 && p.Id < sim.Players.Count
            && ReferenceEquals(sim.Players[p.Id], p) && MusePcReady;

        Matrix4x4 museBottomSave;
        const float MuseEqEffectEvery = MuseRules.EqEffectEveryMs / 1000f;
        const float RaidMuseEqEffectDepth = 10f * RaidPcSkills.HitScale / RaidPcSkills.PxY;

        //  one pair every const 17 = 500 ms from its creation (the first at once) while it lives; a started pair plays out
        void DrawMuseVpEqualizer(PlayerState p, bool front)
        {
            if (p.MuseVpEqBornTick <= 0 || p.MuseVpEqRoom != ViewedRoom)
            {
                return;
            }

            const string k = "muse_dacapo_vp2_equalizer";
            var sp = MuseVpSpawn(k, front ? 0 : 1);
            float age = (PresentationVisualTick - p.MuseVpEqBornTick) / 60f, life = (p.MuseVpEqUntilTick - p.MuseVpEqBornTick) / 60f;

            if (sp == null || age < 0f)
            {
                return;
            }

            var at = ScreenPoint((Vector2)p.MuseVpEqPos + new Vector2(0f, front ? -RaidMuseEqEffectDepth : RaidMuseEqEffectDepth));

            for (int n = Mathf.Max(0, Mathf.CeilToInt((age - sp.length) / MuseEqEffectEvery)); n * MuseEqEffectEvery <= age && n * MuseEqEffectEvery < life; n++)
            {
                DrawMuseVpSpawn(k, front ? 0 : 1, age - n * MuseEqEffectEvery, at, 1f, p.MuseVpEqFacing, 1f, false);
            }
        }

        // one of the 12 turns (rand % 12 x 30 degrees) for a floor effect; the caller restores GUI.matrix from museBottomSave
        void MuseBottomTurn(PlayerState p, int n, Vector2 at)
        {
            museBottomSave = GUI.matrix;
            uint h = (uint)(p.MuseVpStageBornTick * 73856093) ^ (uint)((p.Id + 1) * 19349663) ^ (uint)(n * 83492791);
            h ^= h >> 13;
            h *= 0x5bd1e995u;
            h ^= h >> 15;
            int step = (int)(h % 12u);

            if (step != 0)
            {
                RotateLocal(step * 30f, at);
            }
        }

        // behind the actors (DrawPlayerActor): the stage's AmpBack* / StageExplosionBack layers
        void DrawMuseVpBack(PlayerState p)
        {
            if (!MuseVpVisible(p))
            {
                return;
            }

            DrawMuseVpEqualizer(p, false);

            if (p.MuseVpStageBornTick <= 0 || p.MuseVpStageRoom != ViewedRoom)
            {
                return;
            }

            const string k = "muse_dropthebeat_vp2_stage";
            float tick = PresentationVisualTick;
            float age = (tick - p.MuseVpStageBornTick) / 60f;
            var at = ScreenPoint(p.MuseVpStagePos);
            float size = p.MuseVpStageSize > 0f ? p.MuseVpStageSize : 1f;
            int explode = p.MuseVpStageExplodeTick;

            if (age < 0f)
            {
                return;
            }

            // floor effects: fired while the stage is in state 2 / 3 (before the explosion); one already fired plays out
            float live = explode == 0 || tick < explode ? age : (explode - p.MuseVpStageBornTick) / 60f;

            for (int n = Mathf.Max(0, Mathf.CeilToInt((age - MuseBottomLength) / MuseMiniBottomEvery)); n * MuseMiniBottomEvery <= live; n++)
            {
                MuseBottomTurn(p, n, at);
                DrawMuseVpSpawn(k, n % 2 == 0 ? 10 : 9, age - n * MuseMiniBottomEvery, at, 1f, p.MuseVpStageFacing, 1f, false);
                GUI.matrix = museBottomSave;
            }

            for (int n = Mathf.Max(0, Mathf.CeilToInt((age - MuseStageCreateEffect - MuseBottomLength) / MuseBigBottomEvery));
                 MuseStageCreateEffect + n * MuseBigBottomEvery <= live; n++)
            {
                MuseBottomTurn(p, 1000 + n, at);
                DrawMuseVpSpawn(k, 8, age - MuseStageCreateEffect - n * MuseBigBottomEvery, at, size, p.MuseVpStageFacing, 1f, false);
                GUI.matrix = museBottomSave;
            }

            if (explode == 0 || tick < explode)
            {
                if (p.MuseVpStageUntilTick > sim.TickIndex)
                {
                    if (age >= MuseStageCreateEffect)
                    {
                        DrawMuseVpSpawn(k, 7, age - MuseStageCreateEffect, at, size, p.MuseVpStageFacing, 1f, true); // BackLoop_00
                    }

                    DrawMuseVpSpawn(k, age < MuseAmpStart ? 3 : 4, age < MuseAmpStart ? age : age - MuseAmpStart, at, size, p.MuseVpStageFacing, 1f,
                        age >= MuseAmpStart);
                }

                return;
            }

            float ea = (tick - explode) / 60f;

            if (ea < MuseStageFade)
            {
                DrawMuseVpSpawn(k, 4, Mathf.Max(0f, age - MuseAmpStart), at, size, p.MuseVpStageFacing, 1f - ea / MuseStageFade, true);
            }

            DrawMuseVpSpawn(k, 5, ea, at, size, p.MuseVpStageFacing, 1f, false);
        }

        // over the actors (the skill-effect cover section): the stage, the session and its wave, the camera flash
        void DrawMuseVpFront(PlayerState p)
        {
            if (!MuseVpVisible(p))
            {
                return;
            }

            float tick = PresentationVisualTick;
            DrawMuseVpEqualizer(p, true);

            if (p.MuseVpStageBornTick > 0 && p.MuseVpStageRoom == ViewedRoom)
            {
                const string k = "muse_dropthebeat_vp2_stage";
                float age = (tick - p.MuseVpStageBornTick) / 60f;
                var at = ScreenPoint(p.MuseVpStagePos);
                float size = p.MuseVpStageSize > 0f ? p.MuseVpStageSize : 1f;
                int explode = p.MuseVpStageExplodeTick;

                if (age >= 0f && (explode == 0 || tick < explode))
                {
                    if (p.MuseVpStageUntilTick > sim.TickIndex)
                    {
                        DrawMuseVpSpawn(k, age < MuseAmpStart ? 0 : 1, age < MuseAmpStart ? age : age - MuseAmpStart, at, size, p.MuseVpStageFacing, 1f,
                            age >= MuseAmpStart);

                        if (age >= MuseStageCreateEffect)
                        {
                            DrawMuseVpSpawn(k, 6, age - MuseStageCreateEffect, at, size, p.MuseVpStageFacing, 1f, true); // FrontLoop_00
                        }
                    }
                }
                else if (age >= 0f)
                {
                    float ea = (tick - explode) / 60f;

                    if (ea < MuseStageFade)
                    {
                        DrawMuseVpSpawn(k, age - MuseAmpStart < 0f ? 0 : 1, age < MuseAmpStart ? age : age - MuseAmpStart, at, size, p.MuseVpStageFacing,
                            1f - ea / MuseStageFade, age >= MuseAmpStart);
                    }

                    DrawMuseVpSpawn(k, 2, ea, at, size, p.MuseVpStageFacing, 1f, false);
                    MuseVpSounds(p, k, 2, explode, ea); // DROP_THE_BEAT_EXP_L
                }
            }

            if (p.MuseVpSessionBornTick > 0 && p.MuseVpSessionRoom == ViewedRoom)
            {
                const string k = "muse_soundofmuse_vp2_session";
                float age = (tick - p.MuseVpSessionBornTick) / 60f;
                int kind = Mathf.Clamp(p.MuseVpSessionKind, 0, 2);
                var at = ScreenPoint(p.MuseVpSessionPos);

                if (age >= 0f && age < 4f)
                {
                    DrawMuseVpSpawn(k, kind, age, at, 1f, p.MuseVpSessionFacing, 1f, false);
                    MuseVpSounds(p, k, kind, p.MuseVpSessionBornTick, age);
                    // 'CreateSessionSoundWave' f0 (0, 1, 50): the wave object one px nearer, 50 px up
                    Vector2 wave = (Vector2)p.MuseVpSessionPos - new Vector2(0f, RaidMuseWaveDepth);
                    DrawMuseVpSpawn(k, 3, age, ScreenAt(wave, 50f * RaidPcSkills.HitScale), 1f, p.MuseVpSessionFacing, 1f, false);
                }
            }

            if (p.MuseVpFlashBornTick > 0 && p.MuseVpFlashRoom == ViewedRoom && tick < p.MuseVpFlashUntilTick + 1)
            {
                float age = (tick - p.MuseVpFlashBornTick) / 60f;

                if (age >= 0f)
                {
                    //  round 2: MuseVpFlashPos follows the caster (RaidSimulation.TickMuseFlash)
                    DrawMuseVpSpawn("muse_specialopening_vp2_flash", 0, age, ScreenPoint(p.MuseVpFlashPos), 1f, p.MuseVpFlashFacing, 1f, true);
                    MuseVpPlayOnce("SPECIAL_OPENING_CAMERA_FLASH", p, p.MuseVpFlashBornTick, 255, age);
                }
            }
        }

        void MuseVpPlayOnce(string tag, PlayerState p, int born, int slot, float age)
        {
            if (age < .3f)
            {
                MuseVpPlay(tag, p, born, slot);
            }
        }

        // CONFUSE over a mob's head: the head = its height key (the same table as The Gate's target key, RaidSimulation.GateTargetHeight);
        //  a mob without a proven height is not drawn
        void DrawMobConfuse(NabelObjective o, Vector2 body)
        {
            if (o == null || sim == null || !o.Active || o.MuseVpConfuseUntilTick <= sim.TickIndex)
            {
                return;
            }

            int height = sim.GateTargetHeight(-1000 - o.Id);

            if (height < 0)
            {
                return;
            }

            LoadNabelFire();
            float age = (PresentationVisualTick - o.MuseVpConfuseStartTick) / 60f;
            NfDraw("nf_st_confuse", Mathf.Max(0f, age), body - new Vector2(0f, height * MapFitY), 1.15f, o.Direction < 0 ? 1 : -1, true);
        }

        void DrawBossConfuse()
        {
            if (sim == null || sim.Boss == null || sim.Boss.Hp <= 0f || !sim.MuseConfused(sim.Boss) || sim.BossRoomId != ViewedRoom)
            {
                return;
            }

            int height = sim.GateTargetHeight(-1);

            if (height < 0)
            {
                return;
            }

            LoadNabelFire();
            float age = (PresentationVisualTick - sim.Boss.MuseVpConfuseStartTick) / 60f;
            NfDraw("nf_st_confuse", Mathf.Max(0f, age), ScreenAt(sim.Boss.Position, height), 1.15f, 1, true);
        }

        // StatusConfuse (RaidSimulation.ApplyMuseConfuse): R_CONDITION_CONFUSE on the first application
        bool DrawMuseVpEvent(CombatEvent ev)
        {
            if (ev.Kind == "StatusConfuse")
            {
                if (ev.Age <= .3f && sim != null)
                {
                    int born = sim.TickIndex - Mathf.RoundToInt(ev.Age * 60f);
                    long k = (3L << 60) ^ ((long)born << 20) ^ (Mathf.RoundToInt(ev.Value) & 0xfffff);

                    if (museVpSoundPlayed.Add(k))
                    {
                        string name = PcSoundName("R_CONDITION_CONFUSE");

                        if (name != null)
                        {
                            PlaySound(name, .45f);
                        }
                    }
                }

                return true;
            }

            return ev.Kind == "MuseStageExplode" || ev.Kind == "MuseAutoBusking"; // drawn from the player state
        }
    }
}
