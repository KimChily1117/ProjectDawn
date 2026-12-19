using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ProjectDawn.Network;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool dawnAuto, dawnVerified;
        float dawnStartAt = -1, dawnVerifySeconds, dawnNextCapture = 2, dawnShakeUntil, dawnShakePower;
        readonly HashSet<string> dawnFeedback = new HashSet<string>();

        void BeginDawn()
        {
            try
            {
                netManager.Release();
                sim = new RaidSimulation(4);
                netManager.Create();
                PreloadCutscenes();
                PrepareDawnHud();
                net.StartDawn(hostAddress, int.Parse(portText));
                net.Dawn.PersonalFeedback += e =>
                {
                    fxFromPrediction++;

                    if (net.Dawn.TestLosing
                    && fxLostLogs++ < 80)
                    {
                        Debug.Log("[TEST_LOST_FX] predicted while presses are being lost: " + e.Kind + " key=" + e.FeedbackKey);
                    }

                    OnPredictedHit(e);

                    if (AcceptFeedback(e))
                    {
                        PlayOriginal(e);
                    }
                };
                net.Dawn.FeedbackRetracted += OnFeedbackRetracted;
                ResetFeedbackRecords();
                inGame = true;
                pauseMenu = showHelp = false;
                accumulator = 0;
                dash = jump = false;
                pressedSkills = 0;
                playedEvents.Clear();
                dawnFeedback.Clear();
                ResetHitFeedback();
                displayPositions.Clear();
                displayHeights.Clear();
                animations.Clear();
                string[] args = Environment.GetCommandLineArgs();
                dawnAuto = Array.IndexOf(args, "--dawn-auto") >= 0;
                int verify = Array.IndexOf(args, "--verify-seconds");

                if (verify >= 0 && verify + 1 < args.Length)
                {
                    float.TryParse(args[verify + 1], out dawnVerifySeconds);
                }

                dawnStartAt = -1;
                dawnVerified = false;
                dawnNextCapture = 2;
            }
            catch (Exception e)
            {
                message = "서버 접속 실패: " + e.Message;
                netManager.Release();
                sim = null;
                inGame = false;
                Debug.LogException(e);
            }
        }

        bool AcceptFeedback(CombatEvent e)
        {
            if (sim != null && !RaidPartyPresentationPolicy.Visible(e, ViewedRoom))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(e.FeedbackKey) && !dawnFeedback.Add(e.FeedbackKey))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(e.FeedbackKey))
            {
                NoteFeedbackShown(e);
            }

            if (e.Kind == "NabelMobHit" || e.Kind == "ProtoTcTowerHit")
            {
                var c = e.Clone();
                c.Kind = "Damage";
                c.TargetId = -1;
                PersonalContact(c);
            }
            else
            {
                PersonalContact(e); // v205 + the prototype's towers
            }

            // Meteor kick is driven by the displayed zone activation, never a second delayed confirmation.
            if (e.Kind == "Phase" || e.Kind == "Stagger" || e.Kind == "Skill" && SkillBook.Get((SkillId)(int)e.Value).Tier > 0)
            {
                dawnShakeUntil = Time.unscaledTime + .32f;
                dawnShakePower = 6;
            }

            // ACT601657 frame14 [SHAKE] POWER7 TIME1000.
            if (e.Kind == "AnimaSplitFailBlast")
            {
                dawnShakeUntil = Time.unscaledTime + 1f;
                dawnShakePower = 7;
            }

            return true;
        }

        // 2026-12-06 option window 화면 흔들림 (끄기 / 부드럽게 / 강하게) x 화면 흔들림 강도 (RaidDemoApp.UiOption.cs ShakeScale)
        Vector2 DawnShake() => DawnShakeRaw() * ShakeScale;

        Vector2 DawnShakeRaw()
        {
            if (net == null)
            {
                return Vector2.zero;
            }

            Vector2 personal = ContactShake() + MeteorCameraKick();

            if (!net.IsDawn || Time.unscaledTime >= dawnShakeUntil)
            {
                return Vector2.ClampMagnitude(personal, RaidPartyPresentationPolicy.CombinedShakeLimit);
            }

            float fade = Mathf.Clamp01((dawnShakeUntil - Time.unscaledTime) * 8);
            return Vector2.ClampMagnitude(
                personal + new Vector2(Mathf.Sin(Time.unscaledTime * 97), Mathf.Cos(Time.unscaledTime * 113)) * dawnShakePower * fade,
                RaidPartyPresentationPolicy.CombinedShakeLimit);
        }

        void DrawDawnParty()
        {
            DrawSquadMode();
            int row = 0;

            foreach (var p in sim.Players)
            {
                if (p.Id == net.LocalPlayerId)
                {
                    continue;
                }

                float y = 746 + row++ * 16;
                Label(new Rect(980, y - 3, 50, 16), (p.Id + 1) + "P", 11, Color.white);
                Bar(new Rect(1018, y, 175, 5), p.Hp / p.MaxHp, p.Hp > 0 ? cyan : Color.gray);
                Label(new Rect(1200, y - 3, 55, 16), Mathf.CeilToInt(p.Hp).ToString(), 10, Color.gray);
            }
        }
        bool pairCastSeen;
        int pairCapturePhase;

        PlayerCommand OutragePairCommand()
        {
            int slot = net.LocalPlayerId;
            var cmd = new PlayerCommand { PlayerId = slot };

            if (!net.Connected || sim.Mode != EncounterMode.Fighting)
            {
                return cmd;
            }

            if (sim.InBakalCamp)
            {
                cmd.Move = Vector2.right;
                cmd.Run = true;
                return cmd;
            }

            if (slot != 0)
            {
                return cmd;
            }

            var p = sim.Players[slot];

            if (p.ActiveSkill == SkillId.OutrageBreak && p.ActionDuration > 0)
            {
                pairCastSeen = true;
                cmd.Move = new Vector2(p.ActionFacing, 0); // Keep the forward jump selected through takeoff.
                return cmd;
            }

            if (pairCastSeen || sim.BakalTravelBusy || p.Hp <= 0f)
            {
                return cmd;
            }

            var target = sim.NabelObjectives.Find(o => o.Active && o.Kind == NabelObjectiveKind.CorridorMob && o.RoomId == p.RoomId);

            if (target == null)
            {
                return cmd;
            }

            Vector2 delta = (Vector2)target.Position - (Vector2)p.Position;
            int facing = delta.x < 0f ? -1 : 1;
            float landingDistance = RaidOutrage.LandingOffset(facing, facing, 0).x;
            Vector2 approach = delta - new Vector2(landingDistance, 0);

            if (Mathf.Abs(approach.x) > 1.5f || Mathf.Abs(approach.y) > .7f)
            {
                cmd.Move = approach.normalized;
                return cmd;
            }

            cmd.Move = new Vector2(facing, 0);

            if (p.Facing == facing)
            {
                cmd.Skills = PlayerCommand.Bit(SkillId.OutrageBreak);
            }

            return cmd;
        }

        void CaptureOutragePair()
        {
            if (pairCapturePhase >= 2 || sim.Players.Count == 0)
            {
                return;
            }

            var p = sim.Players[0];

            if (p.ActiveSkill != SkillId.OutrageBreak || p.ActionDuration <= 0f)
            {
                return;
            }

            float threshold = pairCapturePhase == 0 ? RaidOutrage.Takeoff + .1f : RaidOutrage.Impact;

            if (p.ActionElapsed < threshold)
            {
                return;
            }

            string phase = pairCapturePhase++ == 0 ? "flight" : "impact";
            string name = "outrage-" + p.ActionSequence + "-" + phase + ".png";
            Directory.CreateDirectory(smokeDirectory);

            if (captureFrameNames.Count == 0)
            {
                StartCoroutine(CaptureEndOfFrame());
            }

            captureFrameNames.Add(name);
            Debug.Log(FormattableString.Invariant($"[OUTRAGE_PAIR_VIEW] slot={net.LocalPlayerId} actor=0 seq={p.ActionSequence} phase={phase} tick={sim.TickIndex} age={p.ActionElapsed:F3} x={p.Position.x:F3} y={p.Position.y:F3} fromX={p.OutrageOrigin.x:F3} toX={p.OutrageLanding.x:F3}"));
        }

        PlayerCommand DawnAutoCommand()
        {
            if (TrainingStreamQa && sim.IsTraining) return TrainingStreamCommand();
            // PROJECT RULE: keep all four local QA clients walking at cleared gates.
            // The normal bot handles combat, leader decisions and all other locations.
            if (BakalStreamQa && sim.BakalPrelude && !sim.BakalGateOpen &&
                (sim.InBakalCamp || sim.BakalPreludeRoomCleared))
                return new PlayerCommand { PlayerId = net.LocalPlayerId, Run = true, Move = Vector2.right };

            if (DawnRaidTransport.OutragePairQa)
            {
                return OutragePairCommand();
            }

            if (sim.IsNabel || sim.BakalPrelude)
            {
                return NabelAutoCommand();
            }

            if (sim.InDragon)
            {
                return SkasaAutoCommand(); // 2026-11-20 (RaidDemoApp.BakalSkasa.cs)
            }

            if (QaErgonCamWalk)
            {
                var qc = QaErgonCamWalkCommand();

                if (qc != null)
                {
                    return qc;
                }
            } // 2026-12-12 QA only, default OFF (Qa/Modes/RaidDemoApp.ErgonCamQa.cs)

            if (QaErgonSolve)
            {
                var qe = QaErgonSolveCommand();

                if (qe != null)
                {
                    return qe;
                }
            } // 2026-12-11 QA only, default OFF (RaidDemoApp.ErgonSolveQa.cs)

            if (QaBakalDoor)
            {
                var qd = QaBakalDoorCommand();

                if (qd != null)
                {
                    return qd;
                }
            } // 2026-12-07 QA only, default OFF (RaidDemoApp.QaBakalDoor.cs)
            if (phaseTwoValidation)
            {
                return PhaseTwoValidationCommand();
            }

            if (impactShowcase)
            {
                return ImpactShowcaseCommand();
            }

            int id = net.LocalPlayerId;
            var command = RaidShowcase.Command(sim, id);
            var p = sim.Players[id];
            command.Skills = 0;
            command.Basic = sim.Elapsed < 6;

            // 2026-11-20 QA bot only: a bot left in a side room (no meteor mark on it) walks back through the door toward Bakal's centre room
            if (sim.RoomsEnabled && p.Hp > 0 && p.RoomId != sim.BossRoomId && System.Array.IndexOf(sim.MarkTargets, id) < 0)
            {
                int br = sim.BossRoomId,
                    rx = p.RoomId % 3,
                    ry = p.RoomId / 3,
                    dx = (br < 9
                    ? br % 3
                    : 1) - rx,
                    dy = (br < 9 ? br / 3 : 1) - ry;
                dx = System.Math.Sign(dx);
                dy = System.Math.Sign(dy);
                var door = dx != 0
                    ? new Vector2(dx * 9.2f, 0)
                    : new Vector2(0, -dy * 3.1f); // 2026-12-01 stage 4: toward the room Bakal is in
                command.Move = (door - (Vector2)p.Position).normalized;
                command.Basic = false;
                return command;
            }

            if (p.Invulnerable > 0)
            {
                command.Jump = command.Dash = false;
            }

            bool groundSoon = false;
            bool danger = false;

            foreach (var zone in sim.Zones)
            {
                if (zone.Tag == "ChargeTrail"
                    || zone.RoomId != p.RoomId
                    || zone.FromPlayer
                    || zone.Age < 0
                    || zone.Age > zone.Telegraph + zone.ActiveTime)
                {
                    continue;
                }

                if (zone.GroundOnly && zone.Telegraph - zone.Age < .65f)
                {
                    groundSoon = true;
                }

                // React only to the same current-time telegraph shown on screen; no hidden finalization-delay offset.
                if (zone.GroundOnly && zone.Telegraph - zone.Age < .26f && zone.Telegraph - zone.Age > .15f)
                {
                    command.Jump |= p.JumpHeight <= .001f && p.Invulnerable <= 0;
                }

                if (!zone.GroundOnly && RaidSimulation.Intersects(zone, p.Position, RaidSimulation.PlayerHurtboxHalfSize))
                {
                    danger = true;

                    if (zone.Telegraph - zone.Age < .35f
                        && zone.Telegraph - zone.Age > .1f
                        && p.Cooldowns[(int)SkillId.Dash] <= 0
                        && p.Invulnerable <= 0)
                    {
                        command.Dash = true;
                    }

                    // 2026-11-20 round 2, QA bot only: solo takes all four meteor waves (pattern 6, 1.45 s apart) while Tab dodge cools
                    // for 1.6 s, so on the Bakal route the bot also runs out of a pending zone instead of standing in it.
                    if (sim.BakalRouteEnabled && !command.Dash && zone.Age < zone.Telegraph)
                    {
                        var away = (Vector2)p.Position - (Vector2)zone.Center;
                        command.Move = away.sqrMagnitude > .0001f ? away.normalized : Vector2.right;
                        command.Run = true;
                        command.Basic = false;
                        return command;
                    }
                }
            }

            command.Basic = sim.Elapsed < 6 && !danger && !groundSoon;

            // round 8 QA diagnostics (Bakal route bot only): why the bot does or does not attack, every 5 s
            if (sim.BakalRouteEnabled && sim.TickIndex % 300 == 0)
            {
                string tags = "";

                foreach (var z in sim.Zones)
                {
                    if (!z.FromPlayer
                        && z.RoomId == p.RoomId
                        && z.Age >= 0
                        && z.Age <= z.Telegraph + z.ActiveTime
                        && RaidSimulation.Intersects(z, p.Position, RaidSimulation.PlayerHurtboxHalfSize))
                    {
                        tags += z.Tag + "/" + z.GroundOnly + " ";
                    }
                }

                Debug.Log("[BAKAL_BOT] t=" + sim.TickIndex + " ph=" + sim.Boss.Phase + " room=" + p.RoomId + " danger=" + danger + " ground=" + groundSoon + " atk=" + p.AttackTime.ToString("F2") + " dy=" + (p.Position.y - sim.Boss.Position.y).ToString("F2") + " dx=" + (p.Position.x - sim.Boss.Position.x).ToString("F2") + " untg=" + sim.BossUntargetable + " jump=" + p.JumpHeight.ToString("F2") + " marks=" + sim.MarkTargets.Length + " zones=" + tags);
            }

            // 2026-11-20 round 2, QA bot only (no gameplay rule): on the Bakal route the bot keeps basic-attacking whenever it is
            // safe and keeps Berserk up, like the harness bot (BalanceTests/NabelHpMeasure.cs). Before this the live bot stopped
            // basic attacks after 6 s and only fired skills, which left solo Bakal phase 2 under-damaged until the party wiped.
            bool bakalBot = sim.BakalRouteEnabled;

            // round 8, QA bot only: drink the ordinary HP potion below 45 % HP (the same Potion input a player presses).
            if (bakalBot && p.Hp > 0 && p.Hp < p.MaxHp * .45f && p.PotionCharges > 0 && sim.TickIndex >= p.NextPotionTick)
            {
                command.Potion = true;
            }

            if (bakalBot)
            {
                command.Basic = !danger
                    && !groundSoon
                    && p.JumpHeight <= 0
                    && Mathf.Abs(p.Position.y - sim.Boss.Position.y) < .9f
                    && !sim.BossUntargetable;
            }

            if (bakalBot
                && p.Job == CharacterJob.Berserker
                && p.BerserkTime <= 1
                && p.Cooldowns[(int)SkillId.Berserk] <= 0
                && p.Mp >= SkillBook.Get(SkillId.Berserk).Mp
                && !danger)
            {
                command.Skills = PlayerCommand.Bit(SkillId.Berserk);
                command.Basic = false;
                return EvadeCharge(RoomAutoCommand(command));
            }

            // round 13 (Q9, QA bot only): the Bakal-route bot basic-attacks whenever it is safe (round 2), so AttackTime was almost never 0
            //  and the skill branch below never ran -- in solo phase 2 (no walking between rooms) 634 of 646 commands were basic attacks
            //  (66..103 per hit against 13 k..54 k for a skill; D:/ProjectDawnRuns/skasa-1p-bakal-solo13-214340 confirmed-audit.txt).
            //  The route bot now offers a ready skill even during the basic chain (the sim applies it when the action allows).
            if (!danger
                && !groundSoon
                && (p.AttackTime <= 0 || bakalBot)
                && p.JumpHeight <= 0
                && Mathf.Abs(p.Position.y - sim.Boss.Position.y) < .9f)
            {
                if (p.Job == CharacterJob.Muse)
                {
                    foreach (var museSkill in new[] { SkillId.MuseLovelyTempo, SkillId.MuseNightDream, SkillId.MuseCultureShock })
                    {
                        if (p.Cooldowns[(int)museSkill] <= 0 && p.Mp >= SkillBook.Get(museSkill).Mp)
                        {
                            command.Skills = PlayerCommand.Bit(museSkill);
                            break;
                        }
                    }

                    command.Basic = command.Skills == 0;
                    return EvadeCharge(RoomAutoCommand(command));
                }

                if (p.OverkillTime > 0 && p.OverkillAge > 1.2f)
                {
                    command.Skills = PlayerCommand.Bit(SkillId.ExtremeOverkill);
                    return command;
                }

                for (int i = 1; i < SkillBook.Count; i++)
                {
                    if (!SkillBook.CanUse(p.Job, (SkillId)i)
                        || i == 3
                        || i % sim.Players.Count != id
                        || net.Dawn.Skills.Contains(i)
                        || sim.Elapsed < 4 + i * 2.2f)
                    {
                        continue;
                    }

                    var skill = SkillBook.All[i];

                    if (p.Cooldowns[i] <= 0 && p.Mp >= skill.Mp)
                    {
                        command.Skills = PlayerCommand.Bit(skill.Id);

                        if (bakalBot)
                        {
                            command.Basic = false;
                        }

                        break;
                    }
                }
            }

            if (sim.Elapsed > 7 && sim.Elapsed < 7.2f && id == 0)
            {
                command.Dash = true;
            }

            return EvadeCharge(RoomAutoCommand(command));
        }

        void UpdateDawnVerification()
        {
            if (net.Dawn.Connected && dawnStartAt < 0)
            {
                dawnStartAt = Time.realtimeSinceStartup;
            }

            if (dawnStartAt < 0 || dawnVerifySeconds <= 0)
            {
                return;
            }

            if (DawnRaidTransport.OutragePairQa)
            {
                CaptureOutragePair();
            }

            float elapsed = Time.realtimeSinceStartup - dawnStartAt;

            if (elapsed >= dawnNextCapture && elapsed < dawnVerifySeconds)
            {
                Capture("play-" + ((int)dawnNextCapture).ToString("D3") + ".png");
                dawnNextCapture += 8;
            }

            if (elapsed >= dawnVerifySeconds && !dawnVerified)
            {
                dawnVerified = true;
                net.Dawn.WriteAudit(smokeDirectory);
                Capture("final.png");
                File.WriteAllText(Path.Combine(smokeDirectory, "render-result.json"), JsonUtility.ToJson(new DawnRenderResult
                {
                    errors = errors,
                    frames = frameCount,
                    repaints = guiRepaints,
                    width = Screen.width,
                    height = Screen.height,
                    localSlot = net.LocalPlayerId,
                    players = sim.Players.Count,
                    autoInput = dawnAuto
                }, true));
                Debug.Log("[DAWN_UNITY_VERIFIED] slot=" + net.LocalPlayerId + " frames=" + frameCount + " errors=" + errors);
            }

            if (dawnVerified && elapsed > dawnVerifySeconds + 2)
            {
                QuitWithEvidence(errors == 0 ? 0 : 1);
            }
        }

        [Serializable]
        class DawnRenderResult
        {
            public int errors, frames, repaints, width, height, localSlot, players;
            public bool autoInput;
        }
    }
}
