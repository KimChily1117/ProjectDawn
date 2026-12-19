using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // User-directed palette override. Keep source atlas bytes/alpha intact; lift opaque black
        // ink to blood red at decode time rather than a multiply tint (which cannot recolor black).
        static bool UsesRedBloodPalette(string resource)
        {
            return resource == "Art/fx/bk_rave_loop" || resource == "Art/fx/bk_rave_finish"
                || resource == "Art/fx/bk_bloodsword" || resource == "Art/fx/bk_bloodsword_exp";
        }

        static void ApplyRedBloodPalette(Texture2D texture)
        {
            var pixels = texture.GetPixels32();

            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];

                if (p.a == 0)
                {
                    continue;
                }

                byte brightness = (byte)Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                pixels[i] = new Color32((byte)Mathf.Max(160, brightness), (byte)(p.g * .22f), (byte)(p.b * .18f), p.a);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
        }

        // Visual tracks outlive the actor's recovery. They never create hits; skill elevation is shared simulation state.
        sealed class SkillTrack
        {
            public int Actor, Sequence, Facing, RoomId;
            public SkillDef Def;
            public float Rate = 1f;
            public float Start, CancelAt = float.PositiveInfinity, FadeAt = -1; // FadeAt: unscaled time a refused cast's effects began to fade (v169)
            public Vector2 Origin;
            public Vector2? GroundLanding;
            public bool? GroundCommitted;
            // 2026-12-10 casts that move by the original's own stages (SkillDef.Lunges): how far the caster has gone from Origin (world
            //  units, forward) while this cast is its action, and that distance latched per spawned effect at its creation (NaN = not yet)
            public float LungeTravel;
            public float[] SpawnTravel;
        }
        readonly List<SkillTrack> skillTracks = new List<SkillTrack>();
        float trackClock = -1;
        long trackPlace;
        bool trackPlaceKnown;
        RaidSimulation trackSimulation;

        static bool ForegroundSkill(SkillId id) => ((int)id < 21 || SkillBook.IsSwordmanCommon(id)) && id != SkillId.Dash;
        readonly Dictionary<int, Vector2> foregroundSkillFeet = new Dictionary<int, Vector2>();

        void DrawSkillTracks(PlayerState p, Vector2 foot, bool behind, bool foregroundPass = false)
        {
            if (IsImportedJob(p.Job))
            {
                return;
            }

            float savedOpacity = partySkillOpacity;
            bool savedRemote = renderingRemoteSkill;
            renderingRemoteSkill = p.Id != net.LocalPlayerId && net.Role != NetworkRole.Offline;

            try
            {
                DrawSkillTracksCore(p, foot, behind, foregroundPass);
            }
            finally
            {
                partySkillOpacity = savedOpacity;
                renderingRemoteSkill = savedRemote;
                drawAlphaScale = 1f;
            } // v169: never leak a fading cast's alpha into later draws
        }

        void DrawSkillTracksCore(PlayerState p, Vector2 foot, bool behind, bool foregroundPass)
        {
            // DrawPlayer passes a hit-stop clone. World effects must instead use the
            // unheld projected actor, for every slot (including the local player).
            var physical = PlayerById(p.Id);

            if (physical != null && physical.ActionSequence == p.ActionSequence)
            {
                p = physical;
            }

            if (!ReferenceEquals(trackSimulation, sim) && sim.Elapsed < trackClock || sim.Elapsed < trackClock - .1f)
            {
                skillTracks.Clear();
            }

            trackSimulation = sim;
            trackClock = sim.Elapsed;
            // v165 (user 2026-11-12: 방을 옮기면 스킬 이펙트가 남는다): the effects of casts belong to the room they were cast in --
            //  a move to another room, the entry into the boss room and a phase change end them all.
            // v169: the room / phase change clean-up moved to ClearPresentationOnPlaceChange (every frame, all leftovers at once)
            skillTracks.RemoveAll(x => x.FadeAt >= 0
                && Time.unscaledTime - x.FadeAt >= ProjectDawn.Network.RaidPartyPresentationPolicy.RetractFadeSeconds);
            float now = sim.Elapsed + PresentationExtrapolation();
            skillTracks.RemoveAll(x => now - x.Start > 14f);
            SkillTrack current = null;

            foreach (var track in skillTracks)
            {
                if (track.Actor == p.Id && track.Sequence == p.ActionSequence && track.FadeAt < 0)
                {
                    current = track; // a fading (refused) cast is never continued by a new one
                }
            }

            bool armedCast = p.ActiveSkill == SkillId.ExtremeOverkill && !p.ActionOverkillFinish;

            // v137: a PC-scripted skill draws its original ALS layers with the body (RaidDemoApp.BerserkerPc.cs), never these Dawn cues;
            // v138: its track carries the original spawned objects instead (DrawPcSpawns)
            if (current == null && p.ActionDuration > 0 && SkillBook.Valid(p.ActiveSkill) && !armedCast)
            {
                var def = SkillBook.For(p, p.ActiveSkill); // v142 VP variant (its own spawned objects)
                // Recover the cast origin if the first observed snapshot is already mid-lunge.
                float actionAge = p.ActionElapsed;
                // Remote positions already include the approved lunge projection.
                // Subtracting only the confirmed part would shift all grounded FX forward.
                float advanced = Mathf.Clamp(actionAge - def.AdvanceDelay, 0f, def.AdvanceUntil) * def.Advance;
                current = new SkillTrack
                {
                    Actor = p.Id,
                    Sequence = p.ActionSequence,
                    Facing = p.ActionFacing,
                    RoomId = p.RoomId,
                    Def = def,
                    Rate = p.ActionRate,
                    Start = sim.Elapsed - actionAge / p.ActionRate,
                    Origin = p.Position - new Vector2(advanced * p.ActionFacing, 0f)
                };
                skillTracks.Add(current);
            }

            foreach (var track in skillTracks)
            {
                drawAlphaScale = 1f;

                if (track.Actor != p.Id || track.RoomId != p.RoomId)
                {
                    continue;
                }

                if (track.Def.Id == SkillId.OutrageBreak)
                {
                    if (!track.GroundCommitted.HasValue)
                    {
                        ProjectDawn.Combat.RaidVector authoritativeLanding = p.OutrageLanding;
                        track.GroundCommitted = net != null && net.IsDawn
                            ? net.Dawn.OutrageFloorStatus(p.Id, track.Sequence, out authoritativeLanding)
                            : ProjectDawn.Network.RaidPartyPresentationPolicy.OutrageFloorStatus(p, track.Sequence);

                        if (track.GroundCommitted == true)
                        {
                            track.GroundLanding = authoritativeLanding;
                        }
                        else if (p.OutrageSequence == track.Sequence)
                        {
                            track.GroundLanding = p.OutrageLanding;
                        }
                    }

                    if (track.GroundCommitted == false || !track.GroundLanding.HasValue ||
                        (!track.GroundCommitted.HasValue && p.ActionSequence >= track.Sequence && p.OutrageSequence != track.Sequence))
                    {
                        continue;
                    }
                }

                bool fading = track.FadeAt >= 0;

                if (fading)
                {
                    drawAlphaScale = ProjectDawn.Network.RaidPartyPresentationPolicy.RetractAlpha(Time.unscaledTime - track.FadeAt);
                }

                if (PcScripted(p, track.Def.Id) || MusePcSpawns(p, track.Def.Id))
                {
                    partySkillOpacity = renderingRemoteSkill ? FxAlphaParty : FxAlphaMine; // 2026-12-06 option window effect opacity
                    bool owns = track.Sequence == p.ActionSequence && p.ActionDuration > 0 && !fading;

                    if (owns && p.ActionElapsed < p.ActionDuration)
                    {
                        track.Rate = p.ActionRate;
                        track.Start = sim.Elapsed - p.ActionElapsed / Mathf.Max(.1f, p.ActionRate);
                    }

                    float pcAge = (now - track.Start) * track.Rate;

                    if (track.Def.Id == SkillId.RagingFury)
                    {
                        pcAge = RaidRagingFury.EffectAge(now - track.Start, track.Rate);
                    }

                    if (track.Def.Id == SkillId.Khazan)
                    { // v140 the summon lives 12 s of wall time once out; a recast recalls the older one
                        if (skillTracks.Exists(o => o != track
                            && o.Actor == track.Actor
                            && o.Def.Id == SkillId.Khazan
                            && o.Start > track.Start))
                        {
                            continue;
                        }

                        pcAge = RaidPcLoadout.KazanSourceAge(now - track.Start, track.Rate);
                    }

                    // the server keeps a cast's queued hits when its action is cut (CancelPlayerAction), so its objects keep playing too
                    if (track.Def.Id == SkillId.BloodyRave && p.VpBerserkerReplacedSeq == track.Sequence)
                    {
                        continue;
                    }

                    bool hop = track.Def.Id == SkillId.HopSmash; // v138 the shockwave lands where the hop ends and grows with the charge
                    // 2026-12-10 look-only VP keys (RaidPcSkills.PresentationKey: Bloody Rave VP1 / VP2, Brutal Crusher VP1): the manifest spawns
                    //  carry the original positions / scales (Brutal VP1's main pair + the two extra objects' talisman B pairs at +100 / +200 ms,
                    //  175 / 350 px ahead, depth +25 / -25 px, 0.9; Rave VP2's slash 130 %), so the VP range is not applied on top
                    int lookVp = RaidVpEffects.Choice(p, track.Def.Id);
                    string lookKey = RaidPcSkills.PresentationKey(track.Def, lookVp);
                    bool ownLook = lookKey != track.Def.Key;

                    if (track.Def.Lunges != null && p.ActionSequence == track.Sequence && p.ActionDuration > 0f)
                    {
                        track.LungeTravel = (p.Position.x - track.Origin.x) * track.Facing;
                    }
                    DrawPcSpawns(PcSkillByKey(lookKey), pcAge, track.Origin, track.Def.Advance, track.Def.AdvanceDelay, track.Def.AdvanceUntil, track.Facing, behind
                        && !foregroundPass, foregroundPass, track.Def.Id == SkillId.BloodSword
                        && p.FizzleSeq == track.Sequence
                        ? .5f
                        : float.PositiveInfinity, // v141 a thrust that reached nobody: no explosion

                        hop
                            ? RaidHopSmash.DistanceWorld(p.HopCharge)
                            : 0f, ownLook ? 1f : (hop
                                ? RaidHopSmash.WaveScale(p.HopCharge)
                                : 1f) * RaidVpEffects.Of(
                                    p,
                                    track.Def.Id).Range, track.GroundLanding, track.Def.Id, lookVp, track.Rate, track.Def.Lunges != null ? track : null);
                    continue;
                }

                if ((p.Job == CharacterJob.Berserker && ForegroundSkill(track.Def.Id)) != foregroundPass)
                {
                    continue;
                }

                using var fxScope = FxSlow(); // 2026-12-03 effect playback rate: Berserker cue effects and Muse original stages (the PC-scripted branch above scopes DrawPcSpawns itself)
                partySkillOpacity = renderingRemoteSkill ? (track.Def.Id == SkillId.BloodRiven ? .10f : .25f) : 1f;
                bool ownsAction = track.Sequence == p.ActionSequence && p.ActionDuration > 0 && !fading;

                // Reconcile a cast's clock with its accepted action, not the time that
                // its first network snapshot happened to reach this renderer. Once
                // recovery ends, retain this origin clock for independent world tails.
                if (ownsAction && p.ActionElapsed < p.ActionDuration)
                {
                    track.Rate = p.ActionRate;
                    track.Start = sim.Elapsed - p.ActionElapsed / Mathf.Max(.1f, p.ActionRate);
                }

                // Hit-stop holds the caster's pose/held weapon, not independent world VFX.
                // Repeated impacts must not keep rewinding a vortex or a ground eruption.
                float age = track.Def.Id == SkillId.RagingFury
                    ? RaidRagingFury.EffectAge(now - track.Start, track.Rate)
                    : (now - track.Start) * track.Rate;

                if (!ownsAction && age < track.Def.Lock - .025f)
                {
                    track.CancelAt = Mathf.Min(track.CancelAt, age);
                }

                if (DrawMuseTrack(track, age, ownsAction ? foot : ScreenPoint(track.Origin), behind))
                {
                    continue;
                }

                foreach (var cue in track.Def.Fx)
                {
                    // Berserker effects cover actors in the foreground pass; Muse keeps its layers.
                    bool cueBehind = !foregroundPass && (track.Def.Id == SkillId.ExtremeOverkill || cue.Behind);

                    if (cueBehind != behind || cue.Delay > track.CancelAt || (!ownsAction && !cue.Grounded))
                    {
                        continue;
                    }

                    float time = age - cue.Delay;

                    if (time < 0)
                    {
                        continue;
                    }

                    float travel = Mathf.Clamp(cue.Delay - track.Def.AdvanceDelay, 0f, track.Def.AdvanceUntil) * track.Def.Advance;
                    var anchor = cue.Grounded ? ScreenPoint(track.Origin + new Vector2(travel * track.Facing, 0f)) : foot;
                    var at = anchor + new Vector2(cue.Offset.x * track.Facing * 56, -cue.Offset.y * 32);
                    float envelope = cue.Loop > 0 ? Mathf.Clamp01(Mathf.Min(time / .05f, (cue.Loop - time) / .12f)) : 1f;
                    var savedMatrix = GUI.matrix;
                    DrawEffect(cue.Effect, time, at, 1.15f * cue.Scale * ExistingForegroundSize(track.Def.Id), track.Facing,
                        new Color(1, 1, 1, cue.Alpha * envelope), cue.Loop > 0, cue.Loop > 0
                            ? cue.Loop
                            : FxSpan(cue.Duration)); // 2026-12-03 a one-shot with its own length plays over length / rate
                    GUI.matrix = savedMatrix;
                }
            }
        }

        void DrawOverkillSword(PlayerState p, Vector2 foot, Color tint)
        {
            if (p.OverkillTime <= 0 || p.Hp <= 0)
            {
                return;
            }

            if (p.OverkillTime < 10)
            {
                float frequency = Mathf.Lerp(3f, 10f, 1f - p.OverkillTime / 10f);
                tint = Color.Lerp(tint, Color.white, .5f + .5f * Mathf.Sin(p.OverkillAge * frequency * Mathf.PI));
                tint.a *= .65f + .35f * Mathf.Abs(Mathf.Sin(p.OverkillAge * frequency * Mathf.PI));
            }

            // Original sword-normal IMG frame 2: fully charged back sword, not an invented shape.
            var savedMatrix = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(SkillBook.OverkillHorizontalScale, 1), foot);
            DrawEffect("rv_hellbenter_sword_normal", 2f, foot, 1.15f, p.Facing, tint, false);
            GUI.matrix = savedMatrix;
        }

        // Observed body phases, not original ANI durations. Avoid playing the 48 poses uniformly:
        // rapid four-cut opening, jump/slam, held embedded blade, pull-out, recovery.
        static float DestructionBodyFrame(float age)
        {
            if (age < 1.4f)
            {
                return Mathf.Min(21, Mathf.Floor(age / 1.4f * 22));
            }

            if (age < 2f)
            {
                return 22 + Mathf.Min(9, Mathf.Floor((age - 1.4f) / .6f * 10));
            }

            if (age < 3.8f)
            {
                return 32 + Mathf.Min(5, Mathf.Floor((age - 2f) / 1.8f * 6));
            }

            if (age < 5.3f)
            {
                return 38 + Mathf.Min(6, Mathf.Floor((age - 3.8f) / 1.5f * 7));
            }

            return 45 + Mathf.Min(2, Mathf.Floor((age - 5.3f) / 1.3f * 3));
        }

    }
}
