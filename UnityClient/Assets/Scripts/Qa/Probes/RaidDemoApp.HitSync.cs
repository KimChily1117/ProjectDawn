using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-01 hit-sync diagnostic (user: "보스 전투중에 뭐에 공격해서 맞았는지 식별이 안돼. 클라쪽이랑 서버 싱크가 안맞나봄").
    // Default OFF. It only reads confirmed and drawn state -- no rule, input or network message is touched.
    //   --trace-hit-sync     one [HIT_SYNC] log line and one row of <output>/hit-sync.tsv for every confirmed hit / guard / barrier on a
    //                        player: the enemy area that reached it (tag, id, shape, telegraph), the server tick of the hit, the confirmed
    //                        tick and the drawn (display) tick when this client learned it, how long the area had been in the drawn state
    //                        before it hit, where the victim was drawn against where the server had it, the boss clock / body clip.
    //   --capture-hit-sync   with the trace: a screenshot of the frame in which the local player's hit arrived (hit-<tick>-<tag>.png,
    //                        at most 4 per tag, 300 per run).
    //   F2 (the existing "판정 범위" debug key) or the trace: for 2.5 s after the local player was hit the screen names the area that hit
    //                        and outlines where it really reached (the server's own Intersects test sampled round the victim).
    // How the source is found: RaidSimulation.ZoneHasHit (the once-per-target record, part of every snapshot) -- an enemy area that has
    //  reached the player in this confirmed state and not in the previous one. DawnRaidTransport.ConfirmedStep hands over every final
    //  frame in order, so an area that only lives three ticks is still seen.
    // Stats: Tools/Research/hit_sync_stats.py <run folder>.
    public sealed partial class RaidDemoApp
    {
        static readonly bool hitSyncTrace = Array.IndexOf(Environment.GetCommandLineArgs(), "--trace-hit-sync") >= 0;
        static readonly bool hitSyncCapture = Array.IndexOf(Environment.GetCommandLineArgs(), "--capture-hit-sync") >= 0;
        bool HitSyncOn => hitSyncTrace || showBoxes;

        sealed class HitSyncRecord
        {
            public int Tick, Slot, ConfirmedTick, PreviousTick, Candidates, Mechanic, Stage, Phase;
            public string Kind, Clocks, Same;
            public float Value;
            public AttackZone Zone;
            public bool Guessed;
            public Vector2 Before, After, Boss;
        }
        DawnRaidTransport hitSyncTransport;
        readonly List<HitSyncRecord> hitSyncPending = new List<HitSyncRecord>();
        readonly Dictionary<int, int> hitSyncFirstShown = new Dictionary<int, int>(), hitSyncFirstConfirmed = new Dictionary<int, int>();
        readonly Dictionary<string, int> hitSyncCaptures = new Dictionary<string, int>();
        const int HitSyncRing = 256;
        readonly int[] hitSyncRingTick = new int[HitSyncRing];
        readonly Vector2[] hitSyncRingPos = new Vector2[HitSyncRing];
        StreamWriter hitSyncFile;
        int hitSyncCount, hitSyncCaptured;
        // the last hit on the local player, for the on-screen name / outline
        HitSyncRecord hitSyncLast;
        float hitSyncLastAt = -10f;
        int hitSyncLastShown, hitSyncLastLag;
        bool[] hitSyncGrid;
        const int HitGridW = 41, HitGridH = 27;
        const float HitGridCell = .4f;

        static string HsF(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        // Called once a frame right after net.Poll(sim).
        void UpdateHitSync()
        {
            if (net == null || !net.IsDawn || sim == null)
            {
                return;
            }

            if (!HitSyncOn)
            {
                if (hitSyncPending.Count > 0)
                {
                    hitSyncPending.Clear();
                }

                return;
            }

            if (!ReferenceEquals(hitSyncTransport, net.Dawn))
            {
                hitSyncTransport = net.Dawn;
                hitSyncPending.Clear();
                hitSyncFirstShown.Clear();
                hitSyncFirstConfirmed.Clear();

                if (hitSyncTransport != null)
                {
                    hitSyncTransport.ConfirmedStep += OnHitSyncStep;
                }

                if (hitSyncTrace)
                {
                    Debug.Log("[HIT_SYNC] start trace=" + hitSyncTrace + " capture=" + hitSyncCapture);
                }
            }

            // what the drawn state has: the display tick each enemy area was first in it (Age >= 0: nothing is drawn before), and where
            //  the local player was drawn at each display tick
            int display = sim.TickIndex;
            var zones = sim.Zones;

            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];

                if (!z.FromPlayer && z.Age >= 0 && !hitSyncFirstShown.ContainsKey(z.Id))
                {
                    hitSyncFirstShown[z.Id] = display;
                }
            }

            if (hitSyncFirstShown.Count > 40000)
            {
                hitSyncFirstShown.Clear();
            }

            if (hitSyncFirstConfirmed.Count > 40000)
            {
                hitSyncFirstConfirmed.Clear();
            }

            int local = net.LocalPlayerId;

            if (local >= 0 && local < sim.Players.Count)
            {
                int k = ((display % HitSyncRing) + HitSyncRing) % HitSyncRing;
                hitSyncRingTick[k] = display;
                hitSyncRingPos[k] = sim.Players[local].Position;
            }

            if (hitSyncPending.Count == 0)
            {
                return;
            }

            foreach (var r in hitSyncPending)
            {
                string tag = r.Zone == null ? "UNKNOWN" : (r.Guessed ? "?" : "") + (r.Zone.Tag ?? "");
                int firstShown = int.MaxValue, firstConfirmed = r.ConfirmedTick, found;
                bool everShown = false;

                if (r.Zone != null && hitSyncFirstShown.TryGetValue(r.Zone.Id, out found))
                {
                    everShown = true;
                    firstShown = found;
                }

                if (r.Zone != null && hitSyncFirstConfirmed.TryGetValue(r.Zone.Id, out found))
                {
                    firstConfirmed = found;
                }

                int shownTicks = everShown ? r.Tick - firstShown : -9999, knownTicks = r.Tick - firstConfirmed, lagTicks = display - r.Tick;
                float posErr = -1f;

                if (r.Slot == local)
                {
                    int k = (((r.Tick - 1) % HitSyncRing) + HitSyncRing) % HitSyncRing;

                    if (hitSyncRingTick[k] == r.Tick - 1 && r.PreviousTick == r.Tick - 1)
                    {
                        var d = hitSyncRingPos[k] - r.Before;
                        posErr = Mathf.Sqrt(d.x * 56f * d.x * 56f + d.y * 32f * d.y * 32f);
                    }
                }

                float dist = -1f;

                if (r.Zone != null)
                {
                    var d = r.Before - (Vector2)r.Zone.Center;
                    dist = Mathf.Sqrt(d.x * 56f * d.x * 56f + d.y * 32f * d.y * 32f);
                }

                string body = AnimaView.abChain != null
                    ? AnimaView.abChain.Tag + "@" + HsF((PresentationVisualTick - AnimaView.abStartTick) / 60f)
                    : "-";
                var z = r.Zone;
                string row = string.Join("\t", new[] {
                    r.Tick.ToString(), r.Slot.ToString(), r.Slot == local ? "1" : "0", r.Kind, HsF(r.Value), tag, z == null
                        ? "-1"
                        : z.Id.ToString(), r.Candidates.ToString(),
                    z == null ? "-" : z.Shape.ToString(), z == null ? "0" : HsF(z.Telegraph), z == null ? "0" : HsF(z.ActiveTime), z == null
                        ? "0"
                        : HsF(z.Age - (r.ConfirmedTick - r.Tick) * RaidSimulation.FixedStep),
                    z == null
                        ? "0"
                        : z.GuardCue.ToString(), knownTicks.ToString(), shownTicks.ToString(), lagTicks.ToString(), r.ConfirmedTick.ToString(), display.ToString(),
                    HsF(posErr), HsF(dist), r.Stage + ":" + r.Phase, r.Mechanic.ToString(), r.Clocks, body, r.Same });
                hitSyncCount++;

                if (hitSyncTrace)
                {
                    Debug.Log("[HIT_SYNC] tick=" + r.Tick + " slot=" + r.Slot + " local=" + (r.Slot == local
                        ? 1
                        : 0) + " kind=" + r.Kind + " value=" + HsF(r.Value) + " tag=" + tag + " zone=" + (z == null ? -1 : z.Id)
                        + " shownTicks=" + shownTicks + " knownTicks=" + knownTicks + " lagTicks=" + lagTicks + " lagMs=" + Mathf.RoundToInt(lagTicks * 1000f / 60f) + " confirmedTick=" + r.ConfirmedTick + " displayTick=" + display
                        + " posErrPx=" + HsF(posErr) + " distPx=" + HsF(dist) + " mech=" + r.Mechanic + " clocks=" + r.Clocks + " body=" + body + " same=" + r.Same);

                    try
                    {
                        if (hitSyncFile == null)
                        {
                            Directory.CreateDirectory(smokeDirectory);
                            hitSyncFile = new StreamWriter(Path.Combine(smokeDirectory, "hit-sync.tsv"), false) { AutoFlush = true };
                            hitSyncFile.WriteLine("tick\tslot\tlocal\tkind\tvalue\ttag\tzone\tcandidates\tshape\ttele_s\tactive_s\tage_at_hit_s\tcue\tknown_ticks\tshown_ticks\tlag_ticks\tconfirmed_tick\tdisplay_tick\tpos_err_px\tdist_px\tstage\tmech\tclocks\tbody\tsame_tick_events");
                        }

                        hitSyncFile.WriteLine(row);
                    }
                    catch (IOException) { }

                    if (hitSyncCapture && r.Slot == local && hitSyncCaptured < 300)
                    {
                        int n;
                        hitSyncCaptures.TryGetValue(tag, out n);

                        if (n < 4)
                        {
                            hitSyncCaptures[tag] = n + 1;
                            hitSyncCaptured++;
                            Capture("hit-" + r.Tick.ToString("D6") + "-" + tag.Replace("?", "q") + ".png");
                        }
                    }
                }

                if (r.Slot == local && r.Kind == "Damage")
                {
                    hitSyncLast = r;
                    hitSyncLastAt = Time.unscaledTime;
                    hitSyncLastShown = shownTicks;
                    hitSyncLastLag = lagTicks;

                    // where the area really reached at the hit: the server's own test, sampled round the victim (once per hit)
                    if (hitSyncGrid == null)
                    {
                        hitSyncGrid = new bool[HitGridW * HitGridH];
                    }

                    for (int gy = 0; gy < HitGridH; gy++)
                    {
                        for (int gx = 0; gx < HitGridW; gx++)
                        {
                            hitSyncGrid[gy * HitGridW + gx] = z != null
                                && RaidSimulation.Intersects(
                                    z,
                                    (Vector2)r.Before + new Vector2((gx - HitGridW / 2) * HitGridCell, (gy - HitGridH / 2) * HitGridCell),
                                    RaidSimulation.PlayerHurtboxHalfSize);
                        }
                    }
                }
            }

            hitSyncPending.Clear();
        }

        // Every final frame, in order (inside net.Poll): the hits the newer confirmed state has and the older one did not.
        void OnHitSyncStep(RaidSimulation before, RaidSimulation now)
        {
            if (!HitSyncOn || before == null || now == null)
            {
                return;
            }

            var zones = now.Zones;

            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];

                if (!z.FromPlayer && !hitSyncFirstConfirmed.ContainsKey(z.Id))
                {
                    hitSyncFirstConfirmed[z.Id] = now.TickIndex;
                }
            }

            var events = now.Events;
            int slots = now.Players.Count;

            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];

                if (e.TargetId < 0 || e.TargetId >= slots || e.TargetId >= before.Players.Count)
                {
                    continue;
                }

                if (e.Kind != "Damage"
                    && e.Kind != "GuardBlock"
                    && e.Kind != "Parry"
                    && e.Kind != "AnimaBarrierBlock"
                    && e.Kind != "MuseShieldBlock")
                {
                    continue;
                }

                int tick = now.TickIndex - Mathf.RoundToInt(e.Age * 60f);

                if (tick <= before.TickIndex)
                {
                    continue; // the previous confirmed state already had it
                }

                AttackZone source = null;
                int candidates = 0;
                bool guessed = false;

                for (int k = 0; k < zones.Count; k++)
                {
                    var z = zones[k];

                    if (z.FromPlayer || !now.ZoneHasHit(z.Id, e.TargetId) || before.ZoneHasHit(z.Id, e.TargetId))
                    {
                        continue;
                    }

                    candidates++;

                    if (source == null)
                    {
                        source = z;
                    }
                }

                if (source == null)
                { // the area left the state in the same step: an area of the older state that was (about to be) active over the victim
                    var at = before.Players[e.TargetId].Position;
                    var old = before.Zones;
                    int room = before.Players[e.TargetId].RoomId;

                    for (int k = 0; k < old.Count; k++)
                    {
                        var z = old[k];

                        if (z.FromPlayer
                            || z.RoomId != room
                            || z.Age + RaidSimulation.FixedStep * 2 < z.Telegraph
                            || z.Age > z.Telegraph + z.ActiveTime)
                        {
                            continue;
                        }

                        if (!RaidSimulation.Intersects(z, at, RaidSimulation.PlayerHurtboxHalfSize))
                        {
                            continue;
                        }

                        source = z;
                        guessed = true;
                        break;
                    }
                }

                string clocks = "", same = "";

                for (int k = 0; k < zones.Count; k++)
                {
                    var z = zones[k];

                    if (!z.FromPlayer && z.Age >= 0 && z.Tag != null && z.Tag.EndsWith("Clock", StringComparison.Ordinal))
                    {
                        clocks += (clocks.Length > 0 ? "," : "") + z.Tag + "@" + HsF(z.Age);
                    }
                }

                for (int k = 0; k < events.Count; k++)
                {
                    var o = events[k];

                    if (o == e
                        || now.TickIndex - Mathf.RoundToInt(o.Age * 60f) != tick
                        || o.Kind == "Skill"
                        || (o.Kind == "Damage" && o.TargetId < 0))
                    {
                        continue;
                    }

                    if (same.IndexOf(o.Kind, StringComparison.Ordinal) < 0)
                    {
                        same += (same.Length > 0 ? "," : "") + o.Kind;
                    }
                }

                hitSyncPending.Add(new HitSyncRecord
                {
                    Tick = tick,
                    Slot = e.TargetId,
                    Kind = e.Kind,
                    Value = e.Value,
                    Zone = source != null ? source.Clone() : null,
                    Guessed = guessed,
                    Candidates = candidates,
                    ConfirmedTick = now.TickIndex,
                    PreviousTick = before.TickIndex,
                    Before = before.Players[e.TargetId].Position,
                    After = now.Players[e.TargetId].Position,
                    Boss = now.Boss.Position,
                    Mechanic = now.NabelMechanicKind,
                    Stage = now.NabelStage,
                    Phase = now.NabelBossPhase,
                    Clocks = clocks.Length > 0 ? clocks : "-",
                    Same = same.Length > 0 ? same : "-"
                });

                if (hitSyncPending.Count > 512)
                {
                    hitSyncPending.RemoveAt(0);
                }
            }
        }

        // World pass (camera space). Debug presentation only: shown with F2 / --trace-hit-sync, never in normal play.
        void DrawHitSyncOverlay()
        {
            if (!HitSyncOn || hitSyncLast == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float since = Time.unscaledTime - hitSyncLastAt;

            if (since < 0 || since > 2.5f || hitSyncLast.Stage != sim.NabelStage)
            {
                return;
            }

            float alpha = Mathf.Clamp01((2.5f - since) / .5f);
            var r = hitSyncLast;
            var fill = new Color(1f, .15f, .9f, .22f * alpha);

            if (hitSyncGrid != null)
            {
                for (int gy = 0; gy < HitGridH; gy++)
                {
                    int run = -1;

                    for (int gx = 0; gx <= HitGridW; gx++)
                    {
                        bool on = gx < HitGridW && hitSyncGrid[gy * HitGridW + gx];

                        if (on && run < 0)
                        {
                            run = gx;
                        }
                        else if (!on && run >= 0)
                        {
                            var a = ScreenPoint((Vector2)r.Before + new Vector2(
                                (run - HitGridW / 2 - .5f) * HitGridCell,
                                (gy - HitGridH / 2 + .5f) * HitGridCell));
                            var b = ScreenPoint((Vector2)r.Before + new Vector2(
                                (gx - HitGridW / 2 - .5f) * HitGridCell,
                                (gy - HitGridH / 2 - .5f) * HitGridCell));
                            Fill(new Rect(a.x, a.y, b.x - a.x, b.y - a.y), fill);
                            run = -1;
                        }
                    }
                }
            }

            var at = ScreenPoint(r.Before);
            Outline(new Rect(at.x - 14, at.y - 8, 28, 16), new Color(1, 1, 0, alpha), 2);
            string tag = r.Zone == null ? "UNKNOWN" : (r.Guessed ? "?" : "") + r.Zone.Tag;
            string warn = hitSyncLastShown <= -9999
                ? "영역 미표시"
                : hitSyncLastShown <= 0 ? "영역 사전 표시 없음" : "영역 표시 " + Mathf.RoundToInt(hitSyncLastShown * 1000f / 60f) + " ms 전부터";
            Label(
                new Rect(at.x - 260, at.y - 250, 520, 24),
                "피격 원인  " + tag,
                17,
                new Color(1, 1, .2f, alpha),
                true,
                TextAnchor.MiddleCenter);
            Label(
                new Rect(at.x - 260, at.y - 228, 520, 20),
                warn + "  ·  확정 표시 +" + Mathf.RoundToInt(hitSyncLastLag * 1000f / 60f) + " ms  ·  틱 " + r.Tick,
                13,
                new Color(1, 1, 1, alpha),
                false,
                TextAnchor.MiddleCenter);
        }
    }
}
