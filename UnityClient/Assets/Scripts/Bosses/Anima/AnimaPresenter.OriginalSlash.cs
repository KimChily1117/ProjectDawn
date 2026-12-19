using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
          // (the timeline JSON types AnimaSlash* stay in RaidDemoApp.AnimaShared.cs: Eldir numbers and Muse original read them too)
            AnimaSlashTimeline animaSlashTimeline;
            bool animaSlashArtLoaded;
            readonly HashSet<int> animaSlashQaZones = new HashSet<int>();
            readonly HashSet<string> animaSlashQaStages = new HashSet<string>();
            int animaSlashQaCaptures;
            int animaSlashQaLastCaptureFrame = -1;

            internal void LoadAnimaSlashArt()
            {
                if (animaSlashArtLoaded)
                {
                    return;
                }

                animaSlashArtLoaded = true;
                var manifest = Resources.Load<TextAsset>("AnimaOriginalSlash/manifest");

                if (manifest != null)
                {
                    foreach (var effect in JsonUtility.FromJson<BkDoc>(manifest.text).effects)
                    {
                        A.fx[effect.id] = effect;
                        A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                    }
                }

                var timeline = Resources.Load<TextAsset>("AnimaOriginalSlash/timeline");

                if (timeline != null)
                {
                    animaSlashTimeline = JsonUtility.FromJson<AnimaSlashTimeline>(timeline.text);
                }
            }

            // cube_slash.obj uses [cover]. Render once above actors and other skills, rather than
            // the old phase-two blockline fitted into a narrow floor warning. Its clock is the
            // approved AttackZone clock shared with damage; local hit-stop never delays this cue.
            void DrawAnimaSourceSlash(AttackZone zone)
            {
                if (zone.Tag != AnimaSlashRules.Tag || zone.Age < 0 || zone.Age >= zone.Telegraph + zone.ActiveTime + zone.Recovery)
                {
                    return;
                }

                LoadAnimaSlashArt();
                string effect = AnimaSlashRules.EffectAt(zone, out var seconds);
                string stageId = effect.Substring("anima1_slash_".Length);
                AnimaSlashStage stage = null;

                if (animaSlashTimeline != null && animaSlashTimeline.stages != null)
                {
                    foreach (var candidate in animaSlashTimeline.stages)
                    {
                        if (candidate.id == stageId)
                        {
                            stage = candidate;
                            break;
                        }
                    }
                }

                var point = A.ScreenPoint(zone.Center);
                var saved = GUI.matrix;
                RotateLocal(-AnimaSlashRules.AngleDegrees(zone), point);

                if (stage == null)
                {
                    // Missing art must leave the exact attack footprint visible, without a fabricated source effect.
                    var rect = new Rect(point.x + AnimaSlashRules.OriginalOffsetX, point.y - AnimaSlashRules.OriginalOffsetY - AnimaSlashRules.OriginalThickness * .5f,
                        AnimaSlashRules.OriginalLength, AnimaSlashRules.OriginalThickness);
                    Fill(rect, new Color(.75f, .35f, 1f, zone.Age >= zone.Telegraph ? .7f : .3f));
                    Outline(rect, Color.white, 1);
                }
                else
                {
                    foreach (var layer in stage.layers)
                    {
                        A.DrawAnimaSlashLayer(layer, seconds, point);
                    }
                }

                GUI.matrix = saved;
                GUI.color = Color.white;
                RecordAnimaSlashQa(zone, stageId, stage == null ? 0 : stage.layers.Length);
            }

            void RecordAnimaSlashQa(AttackZone zone, string stage, int layers)
            {
                if (zone.SourceAction != 601656)
                {
                    return;
                }

                if (!A.AnimaFirstQa || Event.current.type != EventType.Repaint || animaSlashQaLastCaptureFrame == Time.frameCount)
                {
                    return;
                }

                if (!animaSlashQaZones.Contains(zone.Id))
                {
                    if (animaSlashQaZones.Count >= 2)
                    {
                        return;
                    }

                    animaSlashQaZones.Add(zone.Id);
                }

                // End frame 0 holds for 180 ms and frame 1 for 1020 ms. Capture its actual
                // contact phase instead of presenting the beginning of end as a damage moment.
                if (stage == "end" && zone.Age < zone.Telegraph)
                {
                    return;
                }

                string key = zone.Id + "-" + stage;

                if (!animaSlashQaStages.Add(key))
                {
                    return;
                }

                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                "[ANIMA_SOURCE_SLASH] zone={0} stage={1} tick={2} angle={3:F1} tell={4:F3} age={5:F3} active={6} layers={7} source=approved-act snapshot=27",
                                zone.Id, stage, A.sim.TickIndex, zone.RotationDegrees, zone.Telegraph, zone.Age, zone.Age >= zone.Telegraph
                                    && zone.Age < zone.Telegraph + zone.ActiveTime, layers));

                if (!A.recordFour && animaSlashQaCaptures++ < 6)
                {
                    // Unity retains one CaptureScreenshot request per frame. Defer the other
                    // source zone before marking its stage as observed, so both files survive.
                    animaSlashQaLastCaptureFrame = Time.frameCount;
                    Qa.Capture("anima-source-slash-" + key + ".png");
                }
            }

            // phase 5h: 84 lines moved to RaidDemoApp.AnimaShared.cs (shared with kept code)
        }
    }
}
