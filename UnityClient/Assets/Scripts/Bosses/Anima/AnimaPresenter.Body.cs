using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // v171 (boss motion audit 2026-11-13, Research/BOSS-MOTION-AUDIT-20261113.md): Anima phase-1 low / mid attacks play the BODY
    //  animation of their own source actions. Until v170 the body showed one of four shared poses during all eleven attacks
    //  (DrawNabelBoss: idle / cast / attack / stagger, switched by "any zone still in its telegraph"), so it stuttered between cast
    //  and idle whenever a warning ended and never showed the source motion (kick, throw, jump, casting hold).
    //  Clips: Tools/ImportAnimaBody.py -> Resources/AnimaBody (every action's BASE ANI: frame order, DELAY, IMAGE POS; in-ANI repeat
    //  Clock: every attack has a clock zone (RaidSimulation.AnimaLow.cs); the attack's start tick = sim.TickIndex - clock.Age * 60,
    //  which is the same number on every confirmed snapshot and inside a prediction replay, so a restored snapshot or a replay never
    //  restarts the clip. The chain boundaries are the server's own action boundaries (the source [SET ATTACK ACTION] frames).
    //  Facing: the source [SET DIRECTION] of each action (clock.Facing where the server keeps it); the idle pose keeps the last one.
    //  Not reproduced (no confirmed formula): the height of the PARABOLA jumps (cube_spear, out_corn) -- the body slides on the floor.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            internal sealed class AbChain
            {
                public string Tag;
                public string[] Clips;
                public float[] Starts;
                public float Total;
                public int Facing;
            } // Facing: 0 clock.Facing, 1 fixed right, 2 keep, 3 farthest player per action, 4 Attack_11 rule
            static readonly AbChain[] AbChains ={
   new AbChain{Tag=RaidSimulation.AnimaWlClock,Clips=new[]{"ab_width_laser"},Starts=new[]{0f},Total=RaidSimulation.AnimaWidthLaserSeconds},
   new AbChain{Tag=RaidSimulation.AnimaFtClock,Clips=new[]{"ab_front_throw"},Starts=new[]{0f},Total=RaidSimulation.AnimaFrontThrowSeconds},
   new AbChain
   {
       Tag=RaidSimulation.AnimaBcClock,
       Clips=new[]{"ab_big_cube_1","ab_big_cube_2","ab_big_cube_3"},
       Starts=new[]{0f,2.6f,7.03f},
       Total=RaidSimulation.AnimaBigCubeSeconds
   },
   new AbChain
   {
       Tag=RaidSimulation.AnimaCsClock,
       Clips=new[]{"ab_cube_spear_1","ab_cube_spear_2","ab_cube_spear_3"},
       Starts=new[]{0f,5.38f,9.79f},
       Total=RaidSimulation.AnimaCubeSpearSeconds,
       Facing=3
   },
   new AbChain
   {
       Tag=RaidSimulation.AnimaOcClock,
       Clips=new[]{"ab_out_corn_1","ab_out_corn_2","ab_out_corn_3"},
       Starts=new[]{0f,RaidSimulation.AnimaOutCornAct,RaidSimulation.AnimaOutCornAct*2},
       Total=RaidSimulation.AnimaOutCornSeconds
   },
   new AbChain
   {
       Tag=RaidSimulation.AnimaClClock,
       Clips=new[]{"ab_cube_laser_1","ab_cube_laser_2"},
       Starts=new[]{0f,RaidSimulation.AnimaCubeLaserAct},
       Total=RaidSimulation.AnimaCubeLaserSeconds,
       Facing=1
   },
   new AbChain
   {
       Tag=RaidSimulation.AnimaDsClock,
       Clips=new[]{"ab_diagonal_spear_1","ab_diagonal_spear_2","ab_diagonal_spear_3"},
       Starts=new[]{0f,RaidSimulation.AnimaDiagonalAct2,RaidSimulation.AnimaDiagonalAct3},
       Total=RaidSimulation.AnimaDiagonalSpearSeconds,
       Facing=2
   },
   new AbChain{Tag=RaidSimulation.AnimaA10Clock,Clips=new[]{"ab_attack_10"},Starts=new[]{0f},Total=RaidSimulation.AnimaAttack10Seconds},
   new AbChain
   {
       Tag=RaidSimulation.AnimaA9Clock,
       Clips=new[]{"ab_attack_9_0","ab_attack_9_1","ab_attack_9_2"},
       Starts=new[]{0f,RaidSimulation.AnimaAttack9Act1,RaidSimulation.AnimaAttack9Act2},
       Total=RaidSimulation.AnimaAttack9Seconds
   },
   new AbChain
   {
       Tag=RaidSimulation.AnimaA11Clock,
       Clips=new[]{"ab_attack_11_0","ab_attack_11_1"},
       Starts=new[]{0f,RaidSimulation.AnimaA11Act1},
       Total=RaidSimulation.AnimaA11Seconds,
       Facing=4
   },
  };
            bool animaBodyLoaded;
            internal AbChain abChain;
            internal float abStartTick;
            int abFacingStep = -1;

            int abFacing => A.sim != null && A.sim.AnimaBodyFacing < 0
                ? -1
                : 1; // 2026-11-30: the sim keeps it (RaidMonsterPose.cs UpdateMonsterPoseState, same rules as below)
                     // v171b verification trace (--trace-anima-body): one log line when a clip starts (how far into the clip the first drawn frame is),
                     //  when its start tick moves after a snapshot / replay, when the shown clip time runs backwards, and when it ends.
            static readonly bool abTrace = Array.IndexOf(
                Environment.GetCommandLineArgs(),
                "--trace-anima-body") >= 0;
            float abLastAge;
            int abFrames, abShifts, abRewinds;
            float abMaxShift;

            void AbEnd(string why)
            {
                if (abChain != null && abTrace)
                {
                    Debug.Log("[ANIMA_BODY] end tag=" + abChain.Tag + " why=" + why + " age=" + abLastAge.ToString("0.000") + " total=" + abChain.Total.ToString("0.000") + " frames=" + abFrames + " shifts=" + abShifts + " maxShiftTicks=" + abMaxShift.ToString("0.000") + " rewinds=" + abRewinds + " simTick=" + A.sim.TickIndex);
                }

                abChain = null;
            }

            void LoadAnimaBody()
            {
                if (animaBodyLoaded)
                {
                    return;
                }

                animaBodyLoaded = true;
                var doc = Resources.Load<TextAsset>("AnimaBody/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                }
            }
            // v173: the remaining body states (neutralize, groggy, the three gimmicks, death). Their clips already are the source ANIs
            //  (Tools/Research/anima1_gimmick_clip_check.py: 18 / 18 identical; anima_stagger = neutralize.ani, anima_die_body = die.ani), so
            //  only their clocks and the missing transitions changed. Every clock comes from state a live client has (the display state is
            //  built from an explicit list of fields, DawnRaidTransport): Boss.StaggerTime, NabelVulnerableUntilTick, NabelMechanic*,
            //  NabelPhaseTransitionStartTick, zones.
            //  --trace-anima-body logs these states with the same lines as the attack clips (start / rewind / end).
            string abSKey;
            float abSStart, abSLast, abSMaxShift;
            int abSFrames, abSShifts, abSRewinds;

            internal void AbState(string key, float start, float age)
            {
                if (!abTrace)
                {
                    return;
                }

                if (key != abSKey || Mathf.Abs(start - abSStart) > 3f)
                {
                    AbStateEnd("next");
                    abSKey = key;
                    abSFrames = abSShifts = abSRewinds = 0;
                    abSMaxShift = 0;
                    abSLast = -1;
                    Debug.Log("[ANIMA_BODY] start tag=" + key + " startTick=" + start.ToString("0.00") + " simTick=" + A.sim.TickIndex + " visTick=" + A.PresentationVisualTick.ToString("0.00") + " firstAgeMs=" + ((A.PresentationVisualTick - start) * 1000f / 60f).ToString("0") + " state=1");
                }
                else if (Mathf.Abs(start - abSStart) > .05f)
                {
                    abSShifts++;
                    abSMaxShift = Mathf.Max(abSMaxShift, Mathf.Abs(start - abSStart));
                }

                abSStart = start;

                if (age < abSLast - .0005f)
                {
                    abSRewinds++;
                    Debug.Log("[ANIMA_BODY] rewind tag=" + key + " from=" + abSLast.ToString("0.000") + " to=" + age.ToString("0.000") + " simTick=" + A.sim.TickIndex);
                }

                abSLast = age;
                abSFrames++;

                if (Qa.StateCaptures && (key.StartsWith("neutralize") || key.StartsWith("groggy") || key == "die"))
                {
                    if (abSFrames == 1)
                    {
                        abCapIdx = 0;
                    }

                    while (abCapIdx < AbCapAges.Length && age >= AbCapAges[abCapIdx])
                    {
                        if (age < AbCapAges[abCapIdx] + .12f)
                        {
                            Qa.Capture("state-" + key + "-" + ((int)start) + "-" + ((int)(AbCapAges[abCapIdx] * 1000f)).ToString("00000") + ".png");
                        }

                        abCapIdx++;
                    }
                }
            }
            // v174 --capture-anima-states (with --trace-anima-body): screenshots at fixed ages of the neutralize / groggy / death body states
            //  and 0.15 s / 0.7 s after they end (left-over effects).
            // (the --capture-anima-states switch itself, abCapture, stays in RaidDemoApp.AnimaShared.cs: LegacyBossQa reads it for IBossQaHooks)
            static readonly float[] AbCapAges = { .05f, .3f, .55f, .75f, 1f, 1.2f, 1.5f, 2f, 3f, 3.4f, 10f, 20f };
            int abCapIdx, abAfterStep;
            float abAfterTick = -1;
            string abAfterKey;

            void AbCaptureAfter()
            {
                if (abAfterTick < 0)
                {
                    return;
                }

                float d = A.PresentationVisualTick - abAfterTick;

                if (abAfterStep == 0 && d >= 9f)
                {
                    abAfterStep = 1;
                    Qa.Capture("after-" + abAfterKey + "-" + ((int)abAfterTick) + "-150.png");
                }
                else if (abAfterStep == 1 && d >= 42f)
                {
                    Qa.Capture("after-" + abAfterKey + "-" + ((int)abAfterTick) + "-700.png");
                    abAfterTick = -1;
                }
            }

            internal void AbStateEnd(string why)
            {
                if (abSKey != null && abTrace)
                {
                    Debug.Log("[ANIMA_BODY] end tag=" + abSKey + " why=" + why + " age=" + abSLast.ToString("0.000") + " total=0 frames=" + abSFrames + " shifts=" + abSShifts + " maxShiftTicks=" + abSMaxShift.ToString("0.000") + " rewinds=" + abSRewinds + " simTick=" + A.sim.TickIndex);
                }

                if (Qa.StateCaptures && abSKey != null && (abSKey.StartsWith("neutralize") || abSKey.StartsWith("groggy")))
                {
                    abAfterTick = A.PresentationVisualTick;
                    abAfterStep = 0;
                    abAfterKey = abSKey;
                }

                abSKey = null;
            }
            // Neutralize: neutralize.act plays Neutralize.ani until its frame 6 (1080 ms: [SET CUSTOM ACTION] 17 = Neutralize_Groogy.act), then
            //  groogy_1.ani loops (3 x 300 ms) for the rest of the neutralized time. Until v172 the 1260 ms clip held its last frame.
            //  Clock: the server sets Boss.StaggerTime = 3.5 s when the gauge breaks and counts it down, so the elapsed time is 3.5 - StaggerTime.
            public const float AnimaNeutralizeSeconds = 3.5f, AnimaNeutralizeToLoop = 1.08f;
            // v174 (found in the live run v174-4p-off80: 135-149 start shifts and 1-8 one-tick rewinds per neutralize and client): the display
            //  state keeps the CONFIRMED Boss.StaggerTime (RaidPresentationTimeline: boss.StaggerTime=final.Boss.StaggerTime) while its tick is
            //  the displayed one, so 3.5 - StaggerTime measured against the displayed tick moved with every snapshot. The start is now the
            //  confirmed tick minus the elapsed stagger time, latched per neutralize (a later value within 6 ticks is the same neutralize).
            float abNeutStart = -1;

            float AnimaNeutralizeStartTick()
            {
                int tick = A.net != null && A.net.IsDawn ? A.net.Dawn.ConfirmedTick : A.sim.TickIndex;
                float start = Mathf.Round(tick - (AnimaNeutralizeSeconds - A.sim.Boss.StaggerTime) * 60f);

                if (abNeutStart < 0 || Mathf.Abs(start - abNeutStart) > 6f)
                {
                    abNeutStart = start;
                }

                return abNeutStart;
            }
            // v182 (user 2026-11-14: "너무 느리게 재생" -> "서버길이에 맞춰주자"): the source's whole sequence is played inside the SERVER's state
            //  length, so the body and its effect layers run at  source length / server length:
            //   neutralize   Neutralize 1080 ms + Neutralize_Groogy TARGET CASTING 9000 ms = 10080 ms in the server's 3.5 s  -> x 2.88
            //   parry groggy Att_2_Groogy 600 ms + its loop 4000 ms = 4600 ms in the server's 240 ticks (4 s)                 -> x 1.15
            //   gimmick groggy Groogy 600 ms + o:groogy_time 15000 ms = 15600 ms in the server's 1500 ticks (25 s)          -> x 1 (the rate is
            //                never below 1: nothing is slowed down, the loop simply repeats for longer)
            //  Until v181 everything ran at the source's own delays (x 1). The clocks (start ticks) are unchanged.
            public const float AnimaNeutralizeRate = (1.08f + 9f) / AnimaNeutralizeSeconds,
                AnimaAtt2GroggyRate = (.6f + 4f) / (RaidSimulation.AnimaAtt2GroggyTicks / 60f);

            internal bool DrawAnimaNeutralizeBody(Vector2 at)
            {
                if (A.sim.NabelStage != 0 || A.sim.NabelBossPhase != 1 || A.sim.Boss.StaggerTime <= 0)
                {
                    return false;
                }

                float start = AnimaNeutralizeStartTick(), age = Mathf.Max(0, (A.PresentationVisualTick - start) / 60f);
                AbState("neutralize", start, age);
                float t = age * AnimaNeutralizeRate;

                if (t < AnimaNeutralizeToLoop)
                {
                    return A.DrawEffect("anima_stagger", t, at, 1.05f, abFacing, A.BossContactTint(), false);
                }

                return A.AnimaClip(
                    "split_boss_groggy",
                    t - AnimaNeutralizeToLoop,
                    at,
                    1.05f * abFacing,
                    1.05f); // groogy_1.ani (the same ANI as Neutralize_Groogy.act)
            }
            // Groggy start tick from the state every client has: NabelVulnerableUntilTick - the groggy's length. The diagonal spear's parry
            //  groggy (Att_2_Groogy, 240 ticks) is told from a gimmick's (1500 ticks) by its clock zone, marked 9 by the server when it is
            //  cut; decided once per groggy (the zone expires before the groggy ends).
            // 2026-11-30: decided once per groggy by the sim (RaidMonsterPose.cs; the same zone test, made on the tick the groggy starts)
            bool abGroggyAtt2 => A.sim != null && A.sim.AnimaGroggyAtt2;

            float AnimaGroggyStartTick() => A.sim.AnimaGroggyStartTick;
            // The facing the idle pose keeps between attacks (the source body does not snap back to one side).
            internal int AnimaBodyFacing => A.sim.NabelStage == 0 && A.sim.NabelBossPhase == 1 ? abFacing : -1;
            float abClockSeen;
            // v178 trace (--trace-anima-body): enemy areas of the DISPLAY state that were on screen, are missing in a frame and come back, and
            //  display ticks that step back. One summary line every 600 ticks.
            readonly Dictionary<string, int> zfPrev = new Dictionary<string, int>(),
                zfGone = new Dictionary<string, int>(),
                zfTags = new Dictionary<string, int>();
            readonly List<string> zfTmp = new List<string>();
            int zfFrame = -1, zfTotal, zfTickBack, zfLastTick = -1, zfLogTick, zfFrames, zfMaxGap;
            // state flapping: the display state's main fields going A -> B -> A within 30 frames; areas whose age steps back; the boss jumping back
            string zfSig = "", zfSigPrev = "";
            int zfSigFrame, zfFlaps, zfAgeBack, zfBossBack, zfFlapLogged;
            readonly Dictionary<int, float> zfAges = new Dictionary<int, float>();
            Vector2 zfBoss, zfBossPrev;
            int zfBossFrame;

            internal void TraceZoneFlicker()
            {
                if (!abTrace || A.sim == null || zfFrame == Time.frameCount)
                {
                    return;
                }

                zfFrame = Time.frameCount;
                zfFrames++;

                if (A.sim.TickIndex < zfLastTick)
                {
                    zfTickBack++;
                }

                zfLastTick = A.sim.TickIndex;
                var zones = A.sim.Zones;
                zfTmp.Clear();
                {
                    string sig = A.sim.NabelStage + "/" + A.sim.NabelBossPhase + "/" + A.sim.NabelMechanicKind + "/" + A.sim.NabelMechanicPulse + "/" + A.sim.NabelMechanicStartTick + "/" + A.sim.NabelMechanicProgress + "/" + (A.sim.NabelMechanicVulnerable
                        ? 1
                        : 0) + "/" + A.sim.ProgramPattern + "/" + A.sim.ProgramStart + "/" + A.sim.Boss.ActionSequence + "/" + (A.sim.Boss.StaggerTime > 0
                            ? 1
                            : 0) + "/" + (A.sim.NabelTransition ? 1 : 0) + "/" + A.sim.NabelObjectives.Count;

                    if (sig != zfSig)
                    {
                        if (sig == zfSigPrev && zfFrame - zfSigFrame <= 30)
                        {
                            zfFlaps++;

                            if (zfFlapLogged < 40)
                            {
                                zfFlapLogged++;
                                Debug.Log("[STATE_FLAP] tick=" + A.sim.TickIndex + " frames=" + (zfFrame - zfSigFrame) + " a=" + sig + " b=" + zfSig);
                            }
                        }

                        zfSigPrev = zfSig;
                        zfSig = sig;
                        zfSigFrame = zfFrame;
                    }

                    Vector2 bp = A.sim.Boss.Position;

                    if ((bp - zfBoss).sqrMagnitude > .0025f)
                    {
                        if ((bp - zfBossPrev).sqrMagnitude < .0001f && zfFrame - zfBossFrame <= 30)
                        {
                            zfBossBack++;
                        }

                        zfBossPrev = zfBoss;
                        zfBoss = bp;
                        zfBossFrame = zfFrame;
                    }

                    for (int i = 0; i < zones.Count; i++)
                    {
                        var z = zones[i];

                        if (z.FromPlayer)
                        {
                            continue;
                        }

                        if (zfAges.TryGetValue(z.Id, out float was) && z.Age < was - .02f)
                        {
                            zfAgeBack++;
                        }

                        zfAges[z.Id] = z.Age;
                    }

                    if (zfAges.Count > 3000)
                    {
                        zfAges.Clear();
                    }
                }

                for (int i = 0; i < zones.Count; i++)
                {
                    var z = zones[i];

                    if (z.FromPlayer || z.Tag == null)
                    {
                        continue;
                    }

                    string key = z.Tag + "|" + (A.sim.TickIndex - Mathf.RoundToInt(z.Age * 60f)) + "|" + z.SourceAction;
                    zfTmp.Add(key);

                    if (zfGone.TryGetValue(key, out int since))
                    {
                        zfGone.Remove(key);
                        zfTotal++;
                        zfMaxGap = Mathf.Max(zfMaxGap, zfFrame - since);
                        zfTags.TryGetValue(z.Tag, out int n);
                        zfTags[z.Tag] = n + 1;
                    }
                }

                foreach (var k in zfPrev.Keys)
                {
                    if (!zfTmp.Contains(k))
                    {
                        zfGone[k] = zfFrame;
                    }
                }

                zfPrev.Clear();

                for (int i = 0; i < zfTmp.Count; i++)
                {
                    zfPrev[zfTmp[i]] = zfFrame;
                }

                if (zfGone.Count > 400)
                {
                    zfGone.Clear();
                }

                if (A.sim.TickIndex - zfLogTick >= 600)
                {
                    zfLogTick = A.sim.TickIndex;
                    var sb = new System.Text.StringBuilder();

                    foreach (var kv in zfTags)
                    {
                        sb.Append(kv.Key).Append(':').Append(kv.Value).Append(' ');
                    }

                    Debug.Log("[ZONE_FLICKER] tick=" + A.sim.TickIndex + " frames=" + zfFrames + " vanishReturn=" + zfTotal + " maxGapFrames=" + zfMaxGap + " tickBack=" + zfTickBack + " stateFlaps=" + zfFlaps + " ageBack=" + zfAgeBack + " bossBack=" + zfBossBack + " stage=" + A.sim.NabelStage + "/" + A.sim.NabelBossPhase + " tags=" + sb);
                }
            }

            internal bool DrawAnimaAttackBody(Vector2 at)
            {
                if (A.sim.NabelStage != 0 || A.sim.NabelBossPhase != 1)
                {
                    AbEnd("phase");
                    return false;
                }

                // v171b: only state that every client has -- the clock zone and the boss. (v171 also asked sim.AnimaLowUntil, which is 0 on a live
                //  client: there the clip never started. Found by the four-client run, Research/BOSS-MOTION-VERIFY-20261113.md.)
                if (A.sim.Boss.StaggerTime > 0 || A.sim.NabelMechanicVulnerable)
                {
                    AbEnd("stagger");
                    return false;
                } // cut by a groggy, or neutralized
                LoadAnimaBody();
                AttackZone clock = null;
                AbChain chain = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    var z = zones[i];

                    if (z.FromPlayer || z.Age < 0 || z.Tag == null || z.Tag.Length < 12 || z.Tag[z.Tag.Length - 1] != 'k')
                    {
                        continue;
                    }

                    for (int c = 0; c < AbChains.Length; c++)
                    {
                        if ((object)z.Tag == (object)AbChains[c].Tag || z.Tag == AbChains[c].Tag)
                        {
                            if (z.Age < AbChains[c].Total
                                && !(z.SourceAction == 9 && AbChains[c].Facing == 2)
                                && (clock == null || z.Age < clock.Age))
                            {
                                clock = z;
                                chain = AbChains[c];
                            } // not a finished clock, not the diagonal spear cut by its parry groggy (SourceAction 9)
                            break;
                        }
                    }
                }

                if (clock != null)
                {
                    float start = A.sim.TickIndex - clock.Age * 60f;

                    if (chain != abChain || Mathf.Abs(start - abStartTick) > 3f)
                    { // another attack (not the same one seen again after a snapshot)
                        AbEnd("next");
                        abFacingStep = -1;
                        abFrames = abShifts = abRewinds = 0;
                        abMaxShift = 0;
                        abLastAge = -1;

                        if (abTrace)
                        {
                            Debug.Log("[ANIMA_BODY] start tag=" + chain.Tag + " startTick=" + start.ToString("0.00") + " simTick=" + A.sim.TickIndex + " visTick=" + A.PresentationVisualTick.ToString("0.00") + " firstAgeMs=" + ((A.PresentationVisualTick - start) * 1000f / 60f).ToString("0") + " clockAge=" + clock.Age.ToString("0.000") + " lowUntil=" + A.sim.AnimaLowUntil);
                        }
                    }
                    else if (Mathf.Abs(start - abStartTick) > .05f)
                    {
                        abShifts++;
                        abMaxShift = Mathf.Max(abMaxShift, Mathf.Abs(start - abStartTick));
                    }

                    abChain = chain;
                    abStartTick = start;
                    abClockSeen = A.PresentationVisualTick;
                }
                // v174 (live run v174-4p-off80-162931: after the 3.5 s neutralize the cancelled cube laser's body clip went on for 9.6 s): the
                //  latched chain only bridges a clock that is missing for a moment; a clock gone for 0.2 s was removed by the server (neutralize,
                //  gimmick start, phase change: ClearEnemyZones) and the action is over.
                else if (abChain != null && A.PresentationVisualTick - abClockSeen > 12f)
                {
                    AbEnd("cleared");
                }

                if (abChain == null)
                {
                    return false;
                }

                float age = Mathf.Max(0, (A.PresentationVisualTick - abStartTick) / 60f);

                if (age >= abChain.Total)
                {
                    AbEnd("total");
                    return false;
                }

                if (age < abLastAge - .0005f)
                {
                    abRewinds++;

                    if (abTrace)
                    {
                        Debug.Log("[ANIMA_BODY] rewind tag=" + abChain.Tag + " from=" + abLastAge.ToString("0.000") + " to=" + age.ToString("0.000") + " simTick=" + A.sim.TickIndex);
                    }
                }

                abLastAge = age;
                abFrames++;
                int step = 0;

                for (int i = 1; i < abChain.Starts.Length; i++)
                {
                    if (age >= abChain.Starts[i])
                    {
                        step = i;
                    }
                }

                if (clock != null)
                {
                    UpdateAnimaBodyFacing(clock, step, age);
                }

                AbStateEnd("attack");
                return A.DrawEffect(abChain.Clips[step], age - abChain.Starts[step], at, 1.05f, abFacing, A.BossContactTint(), true);
            }

            // 2026-11-30: the facing rules (modes 0-4) moved to the sim (RaidSimulation.UpdateMonsterPoseState); the client reads sim.AnimaBodyFacing
            void UpdateAnimaBodyFacing(AttackZone clock, int step, float age)
            {
            }

        }
    }
}
