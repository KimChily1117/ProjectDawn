using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Explicit offline presentation review. No gallery state enters network messages or SQL.
        CharacterJob galleryJob;
        bool skillGallery, galleryShowCutscenes, galleryIssued, galleryOverkillFinishIssued;
        Vector2 galleryGateAim;
        bool galleryLateMobs,
            galleryLateAim,
            galleryFlowerGrow,
            galleryFlowerFed,
            galleryMoveCast,
            galleryPalmMobs,
            galleryAirLantern,
            galleryFullCharge,
            galleryBossOnly,
            galleryFaceLeft,
            galleryFixedStep,
            galleryPerformance,
            galleryMuse;

        bool SuppressGalleryCutscenes
        {
            get
            {
                return skillGallery && !galleryShowCutscenes;
            }
        }
        KeyCode galleryHudKey;
        SkillDef gallerySkill;

        KeyCode GalleryHudPress()
        {
            if (galleryHudKey == KeyCode.None || galleryIssued || gallerySkill == null || sim.Elapsed < .5f)
            {
                return KeyCode.None;
            }

            LoadSlotBindings();
            int slot = Array.IndexOf(customSlotKeys, galleryHudKey);

            if (slot < 0)
            {
                return KeyCode.None;
            }

            galleryIssued = true;
            string assigned = slots[slot] == SkillId.Basic ? "" : SkillBook.Get(slots[slot], LocalJob).Key;
            Debug.Log("[GALLERY_HUD_KEY] key=" + galleryHudKey + " slot=" + (slot + 1) + " assigned=" + assigned +
                " expected=" + gallerySkill.Key + " input=offline-synthetic");
            return galleryHudKey;
        }
        int galleryOrdinal;
        float galleryFps = 60f;
        string galleryRoot;
        readonly GalleryResult galleryResult = new GalleryResult();

        bool galleryOriginalDraws, galleryFollowBasic;
        float galleryTargetX;

        [Serializable]
        sealed class GalleryOriginalDraw
        {
            public string img, clip;
            public bool pivot;
            public int frame;
            public float x, y, bodyShear;
        }
        readonly List<GalleryOriginalDraw> galleryDraws = new List<GalleryOriginalDraw>();

        void CaptureOriginalSkillDraw(
            string image,
            int frame,
            string clip,
            Vector2 anchor,
            float scale,
            int facing,
            float offsetX,
            float offsetY,
            bool pivot = false)
        {
            if (sim == null || sim.Players.Count == 0)
            {
                return;
            }

            Vector2 delta = (anchor - ScreenPoint(sim.Players[0].Position)) / 1.15f;
            galleryDraws.Add(new GalleryOriginalDraw
            {
                img = image,
                frame = frame,
                clip = clip,
                pivot = pivot,
                bodyShear = image == "caster-body" ? importedCasterShear : 0,
                x = delta.x + facing * offsetX * scale / 1.15f,
                y = delta.y + offsetY * scale / 1.15f
            });
        }

        [Serializable]
        sealed class GalleryJobObject
        {
            public string key, anchor, track;
            public int sequence, zoneId, hitIndex, assimilateMode, target;
            public float charge;
            public bool liveZone;
            public float x, y, sourceSeconds, zoneX, zoneY, airHeight;
        }

        GalleryJobObject[] CaptureJobObjectPositions()
        {
            if (!IsImportedJob(galleryJob))
            {
                return null;
            }

            var observed = new List<GalleryJobObject>();

            foreach (var item in importedObjectTracks)
            {
                var track = item.Value;

                if (track.room != ViewedRoom || sim.Elapsed < track.started)
                {
                    continue;
                }

                int sequence = track.sequence;
                var zone = sim.Zones.Find(z => z.FromPlayer
                    && z.Id == track.zoneId
                    && z.OwnerId == track.owner
                    && z.SourceAction == sequence);
                var at = ImportedTrackAt(track);
                observed.Add(new GalleryJobObject
                {
                    key = track.source.key,
                    sequence = sequence,
                    track = track.source.track,
                    anchor = track.source.anchor
                        ?? (track.source.followParent ? "owner" : track.source.atZoneCenter ? "zone" : "cast origin"),
                    airHeight = track.airHeight,
                    zoneId = track.zoneId,
                    hitIndex = track.source.hitIndex,
                    assimilateMode = track.source.assimilateMode,
                    target = zone?.TargetId ?? 0,
                    charge = zone?.RestoredChargeFraction ?? 0,
                    x = at.x,
                    y = at.y,
                    sourceSeconds = (sim.Elapsed - track.started) * track.rate,
                    liveZone = zone != null,
                    zoneX = zone?.Center.x ?? 0,
                    zoneY = zone?.Center.y ?? 0
                });
            }

            foreach (var zone in sim.Zones)
            {
                if (RaidSimulation.IsSmallDragonZone(zone) && zone.RoomId == ViewedRoom)
                {
                    observed.Add(new GalleryJobObject
                    {
                        key = "dawn-dragon-hitbox",
                        hitIndex = zone.HitIndex,
                        zoneId = zone.Id,
                        liveZone = true,
                        zoneX = zone.Center.x,
                        zoneY = zone.Center.y,
                        sourceSeconds = zone.Age
                    });
                }
            }

            return observed.ToArray();
        }

        [Serializable]
        sealed class GalleryFrame
        {
            public string file, phase, activeSkill;
            public float seconds, actionSeconds, actionDuration, x, y, frenzySeconds;
            public int tick, actionSequence, combo, decoyUntil, downUntil, variant, nenChainStep, hodorMotion;
            public int chargeMove, flowerGrade, jihadStage, darkSplitTarget;
            public float jihadX, jihadY;
            public bool splitMoved, tigerActive;
            public int[] mobFrozen, mobFrostSlow, mobArcticSlow, mobDarkHeld, mobImmolation;
            public float[] mobX, mobY;
            public float bossHp;
            public bool preAssimilate, preThunder;
            public bool hodorActive;
            public float hodorX, hodorY;
            public bool grabFailed;
            public float decoyX, decoyY;
            public GalleryJobObject[] sourceObjects;
            public GalleryOriginalDraw[] originalDraws;
            public int[] contactIndices;
            public float[] contactActionTimes;
        }

        [Serializable]
        sealed class GalleryContact
        {
            public int hit, target, sequence;
            public string kind, feedbackKey;
            public float seconds, actionSeconds, damage, x, y;
        }

        [Serializable]
        sealed class GalleryClip
        {
            public string key, name, kind, look, sourceReplayKey;
            public bool commandIssued, actionObserved, complete, secondCommandIssued, secondActionObserved, authoritativeSkillEvent;
            public float duration, observedDuration, damage;
            public List<GalleryFrame> frames = new List<GalleryFrame>();
            public List<GalleryContact> contacts = new List<GalleryContact>();
            public List<float> realFrameMs = new List<float>();
        }

        [Serializable]
        sealed class GalleryResult
        {
            public string source = "Actual Unity end-of-frame render; isolated offline training simulation";
            public string scope = "Presentation and command acceptance only; not original-game accuracy or network validation";
            public string startedUtc;
            public int schema = 1, width, height, errors;
            public float requestedFps;
            public bool completed, cutscenesEnabled;
            public List<GalleryClip> skills = new List<GalleryClip>();
        }

        // Call after parsing --output and before --flow/--dawn dispatch in Awake.
        bool StartSkillGallery(string[] args)
        {
            int flag = Array.IndexOf(args, "--skill-gallery");

            if (flag < 0)
            {
                return false;
            }

            skillGallery = true;

            switch (Arg("--gallery-gate-element", ""))
            {
                case "fire":
                    galleryGateAim = Vector2.right;
                    break;
                case "water":
                    galleryGateAim = Vector2.up;
                    break;
                case "dark":
                    galleryGateAim = Vector2.left;
                    break;
                case "light":
                    galleryGateAim = Vector2.down;
                    break;
            }

            galleryLateMobs = Array.IndexOf(args, "--gallery-condition-mobs") >= 0;
            galleryLateAim = Array.IndexOf(args, "--gallery-jihad-aim") >= 0;
            galleryFlowerGrow = Array.IndexOf(args, "--gallery-grow-flower") >= 0;
            galleryMoveCast = Array.IndexOf(args, "--gallery-move-on-cast") >= 0;
            galleryPalmMobs = Array.IndexOf(args, "--gallery-palm-mobs") >= 0;
            galleryAirLantern = Array.IndexOf(args, "--gallery-air-lantern") >= 0;
            galleryFullCharge = Array.IndexOf(args, "--gallery-full-charge") >= 0;
            galleryBossOnly = Array.IndexOf(args, "--gallery-boss-only") >= 0;
            galleryOriginalDraws = Array.IndexOf(args, "--gallery-original-draws") >= 0;
            galleryFollowBasic = Array.IndexOf(args, "--gallery-follow-basic") >= 0;
            float.TryParse(Arg("--gallery-target-x", "0"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out galleryTargetX);
            galleryMuse = Array.IndexOf(args, "--gallery-muse") >= 0;
            galleryJob = galleryMuse ? CharacterJob.Muse : JobFromArgument(Arg("--gallery-job", "berserker"));
            galleryFaceLeft = Array.IndexOf(args, "--gallery-face-left") >= 0;
            galleryFixedStep = Array.IndexOf(args, "--gallery-fixed-step") >= 0;
            string reviewedKey = Arg("--gallery-hud-key", "");

            if (reviewedKey.Length != 0 && (!Enum.TryParse(reviewedKey, true, out galleryHudKey) ||
                !ValidSlotKey(galleryHudKey)))
            {
                Debug.LogError("[SKILL_GALLERY] Unknown HUD key " + reviewedKey);
                Application.Quit(2);
                return true;
            }

            galleryPerformance = Array.IndexOf(args, "--gallery-performance") >= 0;

            if (galleryPerformance)
            {
                galleryFixedStep = false;
            }

            galleryShowCutscenes = Array.IndexOf(args, "--gallery-cutscenes") >= 0;
            string only = flag + 1 < args.Length && !args[flag + 1].StartsWith("--", StringComparison.Ordinal) ? args[flag + 1] : null;
            int fpsArg = Array.IndexOf(args, "--gallery-fps");
            int fps;

            if (fpsArg >= 0 && fpsArg + 1 < args.Length && int.TryParse(args[fpsArg + 1], out fps))
            {
                galleryFps = Mathf.Clamp(fps, 4, 60);
            }

            var selected = new List<SkillDef>();

            foreach (var def in only == null ? SkillBook.SkillsForJob(galleryJob) : SkillBook.All)
            {
                if ((only == null && SkillBook.CanUse(galleryJob, def.Id))
                    || (only != null && Array.IndexOf(only.Split(','), def.Key) >= 0))
                {
                    selected.Add(def);
                }
            }

            if (selected.Count == 0)
            {
                Debug.LogError("[SKILL_GALLERY] Unknown skill key: " + only);
                Application.Quit(2);
                return true;
            }

            galleryRoot = Path.Combine(smokeDirectory, "skill-gallery");

            if (Directory.Exists(galleryRoot))
            {
                Debug.LogError("[SKILL_GALLERY] Use a new --output directory; refusing to replace " + galleryRoot);
                Application.Quit(2);
                return true;
            }

            Directory.CreateDirectory(galleryRoot);
            galleryResult.startedUtc = DateTime.UtcNow.ToString("o");
            galleryResult.requestedFps = galleryFps;

            if (galleryFixedStep)
            {
                galleryResult.scope += "; deterministic offline render stepping, NOT realtime performance evidence";
            }

            galleryResult.cutscenesEnabled = galleryShowCutscenes;
            // Stable default layered avatar, independent of this PC's saved wardrobe. No preferences are written.
            localLook = bk.defaultLook ?? localLook;
            StartCoroutine(RunSkillGallery(selected));
            return true;
        }

        PlayerCommand SkillGalleryCommand(int id)
        {
            var command = new PlayerCommand { PlayerId = id };

            if (gallerySkill == null)
            {
                return command;
            }

            if (sim.Elapsed < .5f)
            {
                if ((gallerySkill.Key == "darktemplar_7" || gallerySkill.Key == "nenmaster_17" || galleryAirLantern && gallerySkill.Key == "elementalist_15")
                    && sim.Elapsed > .32f
                    && sim.Elapsed < .36f)
                {
                    command.Jump = true;
                }

                if (gallerySkill.Key == "nenmaster_84")
                {
                    command.Run = true;
                    command.Move = new Vector2(sim.Players[id].Facing, 0);
                    command.Basic = sim.Elapsed >= .21f && sim.Elapsed <= .29f;
                }

                return command;
            }

            var galleryActor = sim.Players[id];

            if (gallerySkill.Key == "nenmaster_84"
                && !galleryIssued
                && (!galleryActor.RestoredNenDashBasic || galleryActor.ActionElapsed < .40f))
            {
                return command;
            }

            bool fromHit = gallerySkill.Key == "elementalist_3" || gallerySkill.Key == "darktemplar_6";

            if (fromHit && !galleryIssued && sim.Players[id].StunTime <= 0 && sim.Players[id].RestoredDownUntil <= sim.TickIndex)
            {
                return command;
            }

            if (gallerySkill.SourceListIndex == 190 && !galleryIssued)
            {
                var recovering = sim.Players[id];

                if (recovering.RestoredDownUntil <= sim.TickIndex || recovering.JumpHeight > 0 || recovering.JumpVelocity > 0)
                {
                    return command;
                }
            }

            if (gallerySkill.Kind == SkillKind.Basic)
            {
                command.Basic = sim.Elapsed < 2.1f;
                galleryIssued |= command.Basic;
            }
            else if (!galleryIssued)
            {
                galleryIssued = true;

                if (gallerySkill.Kind == SkillKind.Dodge)
                {
                    command.Dash = true;
                }
                else
                {
                    command.Skills = PlayerCommand.Bit(gallerySkill.Id);
                }
            }

            if (gallerySkill.Key == "nenmaster_84" && galleryActor.RestoredNenChainStep == 1 && galleryActor.ActionElapsed >= .21f)
            {
                command.Skills = PlayerCommand.Bit(gallerySkill.Id);
            }

            if (gallerySkill.Key == "nenmaster_17" && galleryActor.RestoredNenStompContact && galleryActor.RestoredNenChainStep < 8)
            {
                command.Skills = PlayerCommand.Bit(gallerySkill.Id);
            }

            if (gallerySkill.Key == "elementalist_55"
                && galleryActor.RestoredThunderReady > 0
                && sim.TickIndex >= galleryActor.RestoredThunderReady)
            {
                command.Basic = true;
            }

            if (gallerySkill.Key == "darktemplar_2" && galleryActor.ActiveSkill == gallerySkill.Id &&
                galleryActor.RestoredDarkVariant < 4 && galleryActor.ActionElapsed >= .19f)
            {
                command.Skills = PlayerCommand.Bit(gallerySkill.Id);
            }

            if (gallerySkill.Key == "darktemplar_79" && galleryActor.ActiveSkill == gallerySkill.Id &&
                            galleryActor.RestoredDarkVariant == 0 && galleryActor.ActionElapsed >= .51f)
            {
                command.Skills = PlayerCommand.Bit(gallerySkill.Id);
            }

            if (galleryLateAim && gallerySkill.Key == "darktemplar_105" && galleryActor.RestoredLateJihadStage == 1)
            {
                command.SkillHold = galleryActor.ActionElapsed < .97f;

                if (galleryActor.ActionElapsed >= .37f && galleryActor.ActionElapsed < .87f)
                {
                    command.Move = new Vector2(.28f, .09f);
                }
            }

            if (galleryFlowerGrow && gallerySkill.Key == "nenmaster_67")
            {
                if (!galleryFlowerFed && sim.Elapsed >= 3f)
                {
                    var seed = sim.Zones.FirstOrDefault(z => z.FromPlayer && z.Skill == (int)gallerySkill.Id && z.HitIndex == 0);

                    if (seed != null)
                    {
                        galleryFlowerFed = true;
                        var owner = sim.Players[id];
                        // Controlled light hit uses the real seed hurtbox, threshold and growth state machine.
                        owner.RestoredNenKhaiSource = 1;
                        sim.Boss.Position = seed.Center;
                        sim.Zones.Add(new AttackZone
                        {
                            Id = 98702,
                            FromPlayer = true,
                            OwnerId = id,
                            RoomId = owner.RoomId,
                            Skill = (int)SkillId.Basic,
                            Shape = ZoneShape.Box,
                            HalfSize = new Vector2(.02f, .02f),
                            Center = seed.Center,
                            Damage = 10000f,
                            ActiveTime = .08f,
                            Tag = "GalleryFlowerLight"
                        });
                    }
                }

                if (galleryFlowerFed && sim.Elapsed > 4 && sim.Elapsed < 4.08f)
                {
                    command.Skills = PlayerCommand.Bit(gallerySkill.Id);
                }
            }

            if (galleryMoveCast && gallerySkill.Key == "elementalist_31" && sim.Elapsed < 3.15f)
            {
                command.SkillHold = true;

                if (sim.Elapsed >= .9f && sim.Elapsed < 2.6f)
                {
                    command.Move = sim.Elapsed < 2f ? Vector2.right : Vector2.left;
                    command.Run = sim.Elapsed >= 1.3f;
                }
            }

            if (gallerySkill.Key == "elementalist_34" && galleryIssued && sim.Elapsed < .75f)
            {
                command.Move = galleryGateAim;
            }

            if (galleryFullCharge && gallerySkill.ChargeFullAt > 0 && sim.Elapsed < .58f + gallerySkill.ChargeFullAt)
            {
                command.SkillHold = true;
            }

            if (galleryFollowBasic && galleryIssued && sim.Elapsed >= 1.8f && sim.Elapsed < 7.3f)
            {
                command.Basic = true;
            }

            // Show the actual four-hit conversion after a normal Frenzy cast, not a forced sprite state.
            if (gallerySkill.Id == SkillId.Frenzy && sim.Elapsed >= 1.5f && sim.Elapsed < 3.1f)
            {
                command.Basic = true;
            }

            // v138: Triple Slash is pressed again during each slash (all five), Hop Smash is held for the full 200 ms charge
            if (gallerySkill.Id == SkillId.TripleSlash && sim.Elapsed >= .6f && sim.Elapsed < 3.2f && sim.TickIndex % 12 == 0)
            {
                command.Skills = PlayerCommand.Bit(SkillId.TripleSlash);
            }

            if (gallerySkill.Id == SkillId.HopSmash && sim.Elapsed >= .5f && sim.Elapsed < .8f)
            {
                command.SkillHold = true;
            }

            if (gallerySkill.Id == SkillId.ExtremeOverkill
                && galleryIssued
                && !galleryOverkillFinishIssued
                && sim.Elapsed >= 1.6f
                && sim.Players[id].AttackTime <= 0f)
            {
                // First press equips the blood sword; a later ordinary press releases its finisher.
                galleryOverkillFinishIssued = true;
                command.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
            }

            return command;
        }

        float GalleryDuration(SkillDef def)
        {
            float end = Mathf.Max(3.8f, .5f + def.Duration + 3.5f);

            foreach (var hit in def.Hits)
            {
                end = Mathf.Max(
                    end,
                    .5f + hit.Delay + hit.Telegraph + hit.Active + hit.Recovery + (Mathf.Max(1, hit.Repeat) - 1) * hit.Interval + .5f);
            }

            foreach (var cue in def.Fx)
            {
                BkEffect effect;
                float tail = fx.TryGetValue(cue.Effect, out effect) ? effect.frameCount / Mathf.Max(1f, effect.fps) : 1f;
                end = Mathf.Max(end, .5f + cue.Delay + Mathf.Max(cue.Loop, tail) + .3f);
            }

            if (def.Id == SkillId.Frenzy)
            {
                end = Mathf.Max(end, 4f);
            }

            if (def.Id == SkillId.ExtremeOverkill)
            {
                end = Mathf.Max(end, 7f);
            }

            // Bound artifact size; metadata records the requested and observed duration.
            if (def.Key == "nenmaster_67")
            {
                return 23.5f;
            }

            if (def.Key == "elementalist_25")
            {
                return 12f;
            }

            return Mathf.Min(galleryFollowBasic ? Mathf.Max(end, 8f) : end, 12f);
        }

        IEnumerator RunSkillGallery(List<SkillDef> selected)
        {
            yield return null;

            foreach (SkillDef def in selected)
            {
                galleryOrdinal++;
                gallerySkill = def;
                galleryFlowerFed = false;
                galleryIssued = false;
                galleryOverkillFinishIssued = false;
                Begin(NetworkRole.Offline);

                if (sim == null || net == null)
                {
                    Debug.LogError("[SKILL_GALLERY] Offline startup failed");
                    break;
                }

                // A fresh Start resets cooldowns, buffered commands, combos and all prior effect events.
                sim.AutoBuffs = false;
                sim.Start();
                var caster = SkillBook.CanUse(galleryJob, def.Id) ? galleryJob : SelectableJobs.First(j => SkillBook.CanUse(j, def.Id));
                bool muse = caster == CharacterJob.Muse;
                sim.ConfigureJobs(new[] { caster });
                SetLocalJob(caster);

                if (galleryHudKey != KeyCode.None && Enum.TryParse(Arg("--gallery-rebind-slot", ""), true, out KeyCode initial))
                {
                    LoadSlotBindings();
                    bindingSlot = Array.IndexOf(customSlotKeys, initial);
                    bindingMode = bindingSlot >= 0;

                    if (bindingMode)
                    {
                        slots[bindingSlot] = def.Id;
                        HandleSlotBinding(new Event { type = EventType.KeyDown, keyCode = galleryHudKey }, false);
                    }

                    bindingMode = false;
                }

                if (caster == CharacterJob.FemaleElementalist)
                {
                    sim.Players[0].RestoredPreAssimilateProfile = Array.IndexOf(
                        Environment.GetCommandLineArgs(),
                        "--gallery-pre-assimilate") >= 0;
                    sim.Players[0].RestoredElementPotentialOff = Array.IndexOf(
                        Environment.GetCommandLineArgs(),
                        "--gallery-pre-thunder") >= 0;
                    sim.Players[0].RestoredThunderStrikeUnlearned = Array.IndexOf(
                        Environment.GetCommandLineArgs(),
                        "--gallery-pre-thunder") >= 0;
                }

                sim.PracticeInvulnerable = true;
                // Keep the isolated review clock running through high-damage finishers and their tails.
                sim.Boss.MaxHp = sim.Boss.Hp = 10000000;
                sim.Boss.StaggerTime = 10000f;
                sim.Boss.PatternName = "스킬 검토용 고정 표적";
                sim.Boss.Position = new Vector2(galleryTargetX, 0f);
                sim.Players[0].Position = new Vector2(galleryFaceLeft ? 2f : -2f, 0f);
                sim.Players[0].Facing = galleryFaceLeft ? -1 : 1;

                if ((def.Key == "darktemplar_46" || def.Key == "elementalist_365" || def.Key == "nenmaster_9") && !galleryBossOnly)
                {
                    var owner = sim.Players[0];
                    sim.ContentId = ProjectDawn.Combat.RaidCatalog.Nabel;
                    sim.NabelCorridor = true;
                    sim.NabelObjectives.Add(new NabelObjective
                    {
                        Id = 901,
                        Kind = NabelObjectiveKind.CorridorMob,
                        RoomId = owner.RoomId,
                        Position = owner.Position + new Vector2((def.Key == "nenmaster_9" ? 38f : 110f) * 1.15f / 56f * owner.Facing, 0),
                        Hp = 100000,
                        MaxHp = 100000,
                        NextActionTick = 9999
                    });
                }

                if (galleryLateMobs)
                {
                    var owner = sim.Players[0];
                    sim.ContentId = ProjectDawn.Combat.RaidCatalog.Nabel;
                    sim.NabelCorridor = true;
                    sim.Boss.Position = new Vector2(-6, 2);

                    // Multiple normal targets exercise independent status rolls without forcing a proc.
                    for (int mi = 0; mi < 4; mi++)
                    {
                        sim.NabelObjectives.Add(new NabelObjective
                        {
                            Id = 921 + mi,
                            Kind = NabelObjectiveKind.CorridorMob,
                            RoomId = owner.RoomId,
                            Position = new Vector2(-.5f + mi * .43f, (mi % 2) * .16f),
                            Hp = 100000,
                            MaxHp = 100000,
                            NextActionTick = 9999
                        });
                    }
                }

                if (galleryPalmMobs && def.Key == "elementalist_14")
                {
                    var owner = sim.Players[0];
                    owner.Position = new Vector2(3.8f, 0);
                    sim.ContentId = ProjectDawn.Combat.RaidCatalog.Nabel;
                    sim.NabelCorridor = true;
                    sim.Boss.Position = new Vector2(-6f, 2f);
                    int mobId = 911;

                    foreach (float x in new[] { 5.0f, 6.85f })
                    {
                        sim.NabelObjectives.Add(new NabelObjective
                        {
                            Id = mobId++,
                            Kind = NabelObjectiveKind.CorridorMob,
                            RoomId = owner.RoomId,
                            Position = new Vector2(x, 0),
                            Hp = 100000,
                            MaxHp = 100000,
                            NextActionTick = 9999
                        });
                    }
                }

                if (def.SourceListIndex == 190 || def.Key == "elementalist_3" || def.Key == "darktemplar_6")
                {
                    // Exercise the normal grid attack, down window, ground contact and skill command.
                    sim.PracticeInvulnerable = false;
                    var downed = sim.Players[0];
                    sim.Zones.Add(new AttackZone
                    {
                        Id = 900190,
                        RoomId = downed.RoomId,
                        FromPlayer = false,
                        Tag = def.Key == "darktemplar_6" ? "GalleryOrdinaryHit" : RaidSimulation.NabelP1GridTag,
                        Shape = ZoneShape.Box,
                        Center = downed.Position,
                        HalfSize = new Vector2(1, 1),
                        Damage = 1f,
                        Age = -.6f,
                        Telegraph = 0,
                        ActiveTime = .1f,
                        Recovery = .1f,
                        OwnerId = -1
                    });
                }

                if (def.Id == SkillId.ExtremeOverkill)
                {
                    sim.Boss.Position = sim.Players[0].Position + new Vector2(SkillBook.OverkillImpactForward * sim.Players[0].Facing, 0);
                }

                sim.Players[0].Look = IsImportedJob(caster)
                    ? "job:" + JobKey(caster) + "|skin:default"
                    : muse ? "job:muse|skin:default" : localLook;
                {
                    int gvp;

                    if (int.TryParse(Arg("--gallery-vp", "0"), out gvp) && gvp > 0)
                    {
                        sim.Players[0].SkillVp[(int)def.Id] = gvp;
                        sim.Players[0].VpLoaded = true;
                    }
                } // v142 review a VP pattern variant
                var clip = new GalleryClip
                {
                    key = def.Key,
                    sourceReplayKey = galleryAirLantern && def.Key == "elementalist_15"
                        ? "elementalist_42"
                        : galleryMoveCast && def.Key == "elementalist_31" ? "elementalist_38" : null,
                    name = def.Name,
                    kind = def.Kind.ToString(),
                    look = sim.Players[0].Look,
                    duration = GalleryDuration(def)
                };
                galleryResult.skills.Add(clip);
                var seenContacts = new HashSet<CombatEvent>();
                string directory = Path.Combine(galleryRoot, def.Key);
                Directory.CreateDirectory(directory);
                float next = 0f;

                while (sim.Elapsed < clip.duration)
                {
                    yield return new WaitForEndOfFrame();
                    var p = sim.Players[0];

                    foreach (var e in sim.Events)
                    {
                        if (e.Kind == "Skill" && e.TargetId == p.Id && Mathf.RoundToInt(e.Value) == (int)def.Id)
                        {
                            clip.authoritativeSkillEvent = true;

                            if (def.Duration <= 0)
                            {
                                clip.actionObserved = true;
                            }
                        }

                        if (!(e.Kind == "Damage" && e.TargetId < 0 || e.Kind == "NabelMobHit")
                            || e.SourceId != p.Id
                            || e.Skill != (int)def.Id
                            || !seenContacts.Add(e))
                        {
                            continue;
                        }

                        clip.contacts.Add(new GalleryContact
                        {
                            kind = e.Kind,
                            feedbackKey = e.FeedbackKey,
                            hit = e.HitIndex,
                            target = e.TargetId,
                            sequence = e.SourceAction,
                            seconds = sim.Elapsed - e.Age,
                            actionSeconds = e.ActionTime,
                            damage = e.Value,
                            x = e.Position.x,
                            y = e.Position.y
                        });
                    }

                    if (galleryPerformance)
                    {
                        clip.realFrameMs.Add(Time.unscaledDeltaTime * 1000f);
                    }

                    clip.commandIssued = galleryIssued;
                    clip.secondCommandIssued = galleryOverkillFinishIssued;

                    if (def.Id == SkillId.ExtremeOverkill
                        && galleryOverkillFinishIssued
                        && p.ActionSequence >= 2
                        && p.ActiveSkill == def.Id)
                    {
                        clip.secondActionObserved = true;
                    }

                    if ((p.ActionSequence > 0 && p.ActiveSkill == def.Id)
                        || (def.Kind == SkillKind.Dodge && p.Cooldowns[(int)SkillId.Dash] > 0f))
                    {
                        clip.actionObserved = true;
                    }

                    if (galleryPerformance)
                    {
                        continue;
                    }

                    if (sim.Elapsed + .0001f < next)
                    {
                        continue;
                    }

                    string filename = "frame-" + clip.frames.Count.ToString("D4") + ".png";
                    Texture2D captured = IsImportedJob(galleryJob) ? ReadJobPreviewFrame() : ScreenCapture.CaptureScreenshotAsTexture();

                    try
                    {
                        File.WriteAllBytes(Path.Combine(directory, filename), captured.EncodeToPNG());
                    }
                    finally
                    {
                        Destroy(captured);
                    }

                    clip.frames.Add(new GalleryFrame
                    {
                        file = def.Key + "/" + filename,
                        seconds = sim.Elapsed,
                        tick = sim.TickIndex,
                        sourceObjects = CaptureJobObjectPositions(),
                        originalDraws = galleryOriginalDraws ? galleryDraws.ToArray() : null,
                        contactIndices = sim.Events.Where(e => e.Kind == "Damage"
                            && e.SourceId == 0
                            && e.TargetId < 0
                            && e.Age < RaidSimulation.FixedStep * .5f)
                            .Select(e => e.HitIndex)
                            .ToArray(),
                        contactActionTimes = sim.Events.Where(e => e.Kind == "Damage"
                            && e.SourceId == 0
                            && e.TargetId < 0
                            && e.Age < RaidSimulation.FixedStep * .5f)
                            .Select(e => e.ActionTime)
                            .ToArray(),
                        jihadStage = p.RestoredLateJihadStage,
                        jihadX = p.RestoredLateJihadPoint.x,
                        jihadY = p.RestoredLateJihadPoint.y,
                        darkSplitTarget = p.RestoredLateSplitTarget,
                        splitMoved = p.RestoredLateSplitMoved,
                        tigerActive = p.Job == CharacterJob.FemaleNenMaster && RaidNenTiger.Active(p),
                        mobFrozen = galleryLateMobs ? sim.NabelObjectives.Select(o => o.FrozenUntilTick).ToArray() : null,
                        mobFrostSlow = galleryLateMobs ? sim.NabelObjectives.Select(o => o.RestoredLateFrostHeadUntil).ToArray() : null,
                        mobArcticSlow = galleryLateMobs ? sim.NabelObjectives.Select(o => o.RestoredLateArcticUntil).ToArray() : null,
                        mobDarkHeld = galleryLateMobs ? sim.NabelObjectives.Select(o => o.RestoredLateDarkHoldUntil).ToArray() : null,
                        mobImmolation = galleryLateMobs ? sim.NabelObjectives.Select(o => o.RestoredLateImmolationUntil).ToArray() : null,
                        mobX = galleryLateMobs ? sim.NabelObjectives.Select(o => o.Position.x).ToArray() : null,
                        mobY = galleryLateMobs ? sim.NabelObjectives.Select(o => o.Position.y).ToArray() : null,
                        bossHp = sim.Boss.Hp,
                        flowerGrade = def.Key == "nenmaster_67"
                            ? sim.Zones.Where(z => z.Skill == (int)def.Id)
                                .Select(z => RaidSimulation.NenFlowerGrade(z.RestoredNenFlowerPower))
                                .DefaultIfEmpty(0)
                                .Max()
                            : 0,
                        chargeMove = p.RestoredChargeMove,
                        preThunder = p.RestoredThunderStrikeUnlearned,
                        preAssimilate = p.RestoredPreAssimilateProfile,
                        hodorActive = p.RestoredHodorActive,
                        hodorMotion = p.RestoredHodorAnimation,
                        hodorX = p.RestoredHodorPosition.x,
                        hodorY = p.RestoredHodorPosition.y,
                        nenChainStep = p.RestoredNenChainStep,
                        decoyUntil = p.RestoredDecoyUntil,
                        decoyX = p.RestoredDecoyOrigin.x,
                        decoyY = p.RestoredDecoyOrigin.y,
                        downUntil = p.RestoredDownUntil,
                        variant = p.RestoredDarkVariant,
                        grabFailed = p.RestoredKeepFailed,
                        activeSkill = p.ActiveSkill.ToString(),
                        actionSeconds = p.ActionElapsed,
                        actionDuration = p.ActionDuration,
                        actionSequence = p.ActionSequence,
                        combo = p.BasicComboStep,
                        x = p.Position.x,
                        y = p.Position.y,
                        frenzySeconds = p.FrenzyTime,
                        phase = sim.Elapsed < .5f
                            ? "idle"
                            : p.ActionDuration > 0 && p.ActionElapsed < p.ActionDuration ? "action" : "effect-tail"
                    });
                    next = galleryFixedStep ? next + 1f / galleryFps : sim.Elapsed + 1f / galleryFps;
                }

                clip.observedDuration = sim.Elapsed;
                clip.damage = sim.Boss.MaxHp - sim.Boss.Hp;
                clip.complete = clip.actionObserved && (galleryPerformance ? clip.realFrameMs.Count > 0 : clip.frames.Count > 0);

                if (def.Id == SkillId.ExtremeOverkill)
                {
                    clip.complete &= clip.secondActionObserved;
                }

                SaveSkillGallery();
                Debug.Log("[SKILL_GALLERY] " + def.Key + " frames=" + clip.frames.Count + " cast=" + clip.actionObserved);
            }

            gallerySkill = null;
            pauseMenu = true;
            galleryResult.completed = galleryResult.skills.Count == selected.Count;

            foreach (var clip in galleryResult.skills)
            {
                galleryResult.completed &= clip.complete;
            }

            SaveSkillGallery();
            Application.Quit(galleryResult.completed && errors == 0 ? 0 : 1);
        }

        void SaveSkillGallery()
        {
            galleryResult.width = Screen.width;
            galleryResult.height = Screen.height;
            galleryResult.errors = errors;
            File.WriteAllText(Path.Combine(galleryRoot, "gallery.json"), JsonUtility.ToJson(galleryResult, true));
        }

        // Call at the end of DrawGame, under its existing 1280 x 800 GUI matrix.
        void DrawSkillGallery()
        {
            if (!skillGallery || gallerySkill == null || galleryHudKey != KeyCode.None)
            {
                return;
            }

            Fill(new Rect(18, 132, 850, 55), new Color(0f, 0f, 0f, .85f));
            Label(
                new Rect(30, 137, 820, 25),
                "스킬 검토 " + galleryOrdinal + " · " + gallerySkill.Name + " [" + gallerySkill.Key + "]",
                18,
                Color.white,
                true);
            Label(
                new Rect(30, 164, 820, 18),
                "실제 렌더링 · 고정 표적 · " + sim.Elapsed.ToString("F2") + "s · 컷신 " + (galleryShowCutscenes ? "표시" : "숨김"),
                12,
                cyan);
        }
    }
}
