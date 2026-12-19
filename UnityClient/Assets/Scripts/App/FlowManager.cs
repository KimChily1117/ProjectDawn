using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.App
{
    // Client skeleton phase 3: owns "which screen are we on" and the only table of transitions (FlowTable).
    //  - Fire(event) looks the (state, event) row up; unknown combinations are ignored with a "[FLOW_IGNORED] state event" log.
    //  - A row with ViaLoading runs the loading-screen sequence here (fade, DawnLoading, scene load via DawnSceneManager,
    //    destination Prepare, Ready action, Enter, fade in). Loading is not a state: while it runs Current is null.
    //  - Events that arrive while a via-loading transition runs are queued and replayed against the new state afterwards,
    //    except ConnectionLost, which cancels the transition and runs at once.
    // The legacy RaidDemoApp still draws and updates the screens; it is reached through AppContext.Legacy (internal Flow* bridge).
    [DefaultExecutionOrder(100)]
    public sealed class FlowManager : ManagerBase
    {
        struct Pending
        {
            public FlowEvent Event;
            public FlowArgs Args;
        }

        // What the Esc menu chose while leaving the raid: runs once the town is reached (FlowEvent.AfterTownAction resolves it).
        public enum AfterTown
        {
            None, CharacterSelect, Logout, Quit
        }

        AppContext ctx;
        FlowTable table;
        readonly Dictionary<FlowStateId, AppStateBase> states = new Dictionary<FlowStateId, AppStateBase>();
        readonly Queue<Pending> queue = new Queue<Pending>();
        AppStateBase current;
        bool transitioning;
        Coroutine running;
        Coroutine lateRaidReveal;

        public FlowTable Table
        {
            get
            {
                return table;
            }
        }

        // null while the loading screen sequence runs (the old string stage was "Loading" then).
        public AppStateBase Current
        {
            get
            {
                return current;
            }
        }

        public FlowStateId Id
        {
            get
            {
                return current == null ? FlowStateId.None : current.Id;
            }
        }

        public bool Is(FlowStateId id)
        {
            return current != null && current.Id == id;
        }

        // From the start of a via-loading transition until its last fade-in frame (the old flowBusy of FlowTransition).
        public bool Transitioning
        {
            get
            {
                return transitioning;
            }
        }

        public bool IsLoading
        {
            get
            {
                return current == null && transitioning;
            }
        }

        public bool Busy
        {
            get
            {
                return current != null && current.Busy;
            }
        }

        // The old string stage ("Login", "Connecting", "Characters", "Creating", "Loading", "Town", ...): logs and flow-audit only.
        public string StageName
        {
            get
            {
                return current == null ? "Loading" : current.StageName;
            }
        }

        public AppStateBase State(FlowStateId id)
        {
            return states[id];
        }

        // ---- after-town reservation (3f) ----
        public AfterTown Reserved
        {
            get; private set;
        }

        public float ReservedAt
        {
            get; private set;
        }

        public void Reserve(AfterTown action)
        {
            Reserved = action;
            ReservedAt = Time.realtimeSinceStartup;
        }

        public void ClearReservation()
        {
            Reserved = AfterTown.None;
        }

        // Row 16c (phase 4d): the server did not move us to the town (encounter already ending, transfer refused). The Esc menu code
        // polls this every frame while a reservation is waiting; the old 20 s limit moved here from RaidDemoApp.SystemMenu.
        public const float AfterTownTimeoutSeconds = 20f;

        public bool PollAfterTownTimeout()
        {
            if (Reserved == AfterTown.None || Time.realtimeSinceStartup - ReservedAt <= AfterTownTimeoutSeconds)
            {
                return false;
            }

            return Fire(FlowEvent.AfterTownTimeout);
        }

        public override void Init(AppContext context)
        {
            ctx = context;
            Reserved = AfterTown.None;
            table = FlowTable.CreateDefault();

            foreach (var s in new AppStateBase[]
            {
                new BootState(ctx), new LoginState(ctx), new RegisterState(ctx), new CharacterSelectState(ctx), new CharacterCreateState(ctx),
                new TownState(ctx), new MatchingState(ctx), new RaidLoadingState(ctx), new RaidState(ctx), new DisconnectedState(ctx),
            })
            {
                states[s.Id] = s;
            }

            current = states[FlowStateId.Boot];
        }

        public override void Shutdown()
        {
            StopAllCoroutines();
            queue.Clear();
            transitioning = false;
        }

        // Returns false when the event was ignored (no row). Queued events return true.
        public bool Fire(FlowEvent ev, FlowArgs args = null)
        {
            if (ev == FlowEvent.AfterTownAction)
            {
                // The reservation turns into the real event; a reserved quit is not a flow transition (the caller quits).
                var reserved = Reserved;
                Reserved = AfterTown.None;

                if (reserved == AfterTown.CharacterSelect)
                {
                    ev = FlowEvent.MenuCharacterSelect;
                }
                else if (reserved == AfterTown.Logout)
                {
                    ev = FlowEvent.Logout;
                }
                else
                {
                    return false;
                }
            }

            if (ev == FlowEvent.AfterTownTimeout)
            {
                // No table row (16c): the raid stays, the reservation is dropped. The legacy side writes the flow record and shows the
                // message; a reserved quit is carried out there (it is not a flow transition).
                var expired = Reserved;
                Reserved = AfterTown.None;

                if (expired == AfterTown.None)
                {
                    return false;
                }

                ctx.Legacy.FlowAfterTownTimeout(expired);
                return true;
            }

            if (ev == FlowEvent.ConnectionLost)
            {
                CancelTransition();
            }
            else if (current == null)
            {
                return Defer(ev, args);   // loading screen phase: no state yet
            }

            var row = table.Find(Id, ev);

            if (row == null)
            {
                Debug.Log("[FLOW_IGNORED] " + StageName + " " + ev);
                return false;
            }

            // The fade-in after the arrival is already the new state (as the old flowStage was): non-loading rows run at once,
            // a second loading transition waits for the first to finish.
            if (row.ViaLoading && transitioning)
            {
                return Defer(ev, args);
            }

            var from = current;
            var to = states[row.To];
            if (lateRaidReveal != null && (row.ViaLoading || from != to))
            {
                StopCoroutine(lateRaidReveal);
                lateRaidReveal = null;
                ctx.Legacy.FlowFade = 0;
            }

            if (args != null && args.Begin != null)
            {
                args.Begin();
            }

            Debug.Log("[FLOW] " + (from == null ? FlowStateId.None : from.Id) + "->" + row.To + " " + ev);

            if (row.ViaLoading)
            {
                if (from != null)
                {
                    from.Exit();
                }

                transitioning = true;
                current = null;
                running = StartCoroutine(Seamless(to) ? RunSeamless(to, args ?? new FlowArgs()) : Run(to, args ?? new FlowArgs()));
            }
            else if (from == to)
            {
                to.Enter(row.Audit);
            }
            else
            {
                if (from != null)
                {
                    from.Exit();
                }

                current = to;
                to.Enter(row.Audit);
                // A slow party can start after the cards have completely faded in. Only the
                // loading -> raid edge owns the reveal, never an in-raid resync or phase move.
                if (!transitioning && from?.Id == FlowStateId.RaidLoading && ev == FlowEvent.RaidStart)
                    lateRaidReveal = StartCoroutine(RevealArrival(from.LegacyName, true, true));
            }

            return true;
        }

        bool Defer(FlowEvent ev, FlowArgs args)
        {
            queue.Enqueue(new Pending { Event = ev, Args = args });
            Debug.Log("[FLOW_QUEUED] " + StageName + " " + ev);
            return true;
        }

        // Stop a running via-loading transition and forget the queued events (ConnectionLost only).
        void CancelTransition()
        {
            if (lateRaidReveal != null)
            {
                StopCoroutine(lateRaidReveal);
                lateRaidReveal = null;
            }
            ctx.Legacy.FlowFade = 0;
            if (running != null)
            {
                StopCoroutine(running);
            }

            if (seamlessRunning)
            {
                seamlessRunning = false;
                ctx.Legacy.FlowSeamlessCards = false;
                ctx.Legacy.FlowFadePause = false;
            } // the black hold must not outlive it
            running = null;
            transitioning = false;
            queue.Clear();

            if (current != null)
            {
                current.Exit();
            }
        }

        // Server wait shown inside the current screen (Connecting / Registering / Creating): the state does not change.
        public void BeginBusy()
        {
            if (current == null)
            {
                return;
            }

            current.Busy = true;
            ctx.Legacy.FlowSetStage(current.StageName);
        }

        // The wait ended without a state change (the sign-up attempt failed): the screen stays, "Login" is written as before.
        public void EndBusy()
        {
            if (current == null)
            {
                return;
            }

            current.Busy = false;
            ctx.Legacy.FlowSetStage(current.StageName);
        }

        // QA fixtures (matching preview) put the flow on a screen without any row, record or hook, as the old direct stage assignment did.
        public void ForceState(FlowStateId id)
        {
            current = states[id];
        }

        // 2026-12-06 no-loading entry (RaidDemoApp.SeamlessEntry, default ON since 2026-12-07; --no-seamless-entry = old path): raid and town transfers skip the loading screen.
        bool seamlessRunning;

        bool Seamless(AppStateBase to)
        {
            return ctx.Legacy.FlowSeamlessEntry && (to.Id == FlowStateId.RaidLoading || to.Id == FlowStateId.Town);
        }

        // The seamless variant of Run: fade to black, the destination scene straight away (no DawnLoading scene, no 1.2 s minimum),
        //  the destination's Prepare (RaidLoadingState: entry set only), Ready (C_SceneReady / C_EnterGame), Enter -- then the screen stays
        //  black until the arrival (raid: S_RaidStart moved the flow on to Raid; town: S_EnterGame gave the player) or until
        //  SeamlessRevealSeconds, after which a raid shows the party loading cards (a member is still loading), then fades in.
        //  The same flow records as Run ("TransitionBegin", "LoadingShown" = the destination scene is loaded) so the trace tools still match.
        IEnumerator RunSeamless(AppStateBase to, FlowArgs args)
        {
            var app = ctx.Legacy;
            var scenes = ctx.Scene;
            string scene = to.RequiredScene, state = to.LegacyName;
            seamlessRunning = true;
            float began = Time.realtimeSinceStartup;
            app.FlowBusy = true;
            app.FlowTarget = state;
            app.FlowProgress = 0;
            app.FlowSeamlessCards = false;
            app.FlowRecord("TransitionBegin " + scene);
            app.FlowRecord("SeamlessEntry " + state);
            app.FlowTransitionCleanup();
            // 2026-12-07 polish (Phase B: fade + scene 0.72-1.00 s): the destination scene loads during the fade-out (activation still held
            //  until the screen is black). Unity queues other async loads (the atlas pool's Resources.LoadAsync) behind a held scene load,
            //  so the read-ahead pauses for these 0.35 s at most.
            // 2026-12-07 polish round 2 (Nabel fadeAndSceneS 1.12-1.35 s after the scene load moved into the fade): the main-thread atlas
            //  work pauses until the scene is active (FlowFadePause); the fade's own frames are logged (fadeS / fadeFrames / fadeMaxMs).
            app.FlowFadePause = true;
            var op = scenes.BeginLoad(scene);
            float t = 0, fadeBegan = Time.realtimeSinceStartup, fadeMax = 0;
            int fadeFrames = 0;

            while (t < .35f)
            {
                t += Time.unscaledDeltaTime;
                fadeFrames++;
                fadeMax = Mathf.Max(fadeMax, Time.unscaledDeltaTime);
                app.FlowFade = Mathf.Clamp01(t / .35f);
                app.FlowProgress = scenes.Progress(op);
                yield return null;
            }

            float fadeSeconds = Time.realtimeSinceStartup - fadeBegan;
            app.FlowFade = 1;
            app.FlowPresentationCameraEnabled(false);
            float fadedAt = Time.realtimeSinceStartup;

            while (!scenes.IsReadyToActivate(op))
            {
                app.FlowProgress = scenes.Progress(op);
                yield return null;
            }

            app.FlowRecord("LoadingShown " + scene);
            float loadedAt = Time.realtimeSinceStartup;
            scenes.Activate(op);

            while (!op.isDone)
            {
                yield return null;
            }

            app.FlowFadePause = false;
            float sceneAt = Time.realtimeSinceStartup;
            var prepare = to.Prepare(args);

            while (prepare.MoveNext())
            {
                yield return prepare.Current;
            }

            app.FlowProgress = 1;
            float readyAt = Time.realtimeSinceStartup;
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();

                if (args.Ready != null)
                {
                    args.Ready();
                }

                to.AfterReady((float)watch.Elapsed.TotalMilliseconds);
            }
            current = to;
            to.Enter(true);
            // black until the arrival; the raid's first frames (LoadNabelArt, the HUD build) run inside it
            float hold = Time.realtimeSinceStartup;
            bool raid = to.Id == FlowStateId.RaidLoading;

            while (Time.realtimeSinceStartup - hold < DnfRaidDemo.RaidDemoApp.SeamlessRevealSeconds
                && (raid ? current == to : !app.FlowHasMe))
            {
                yield return null;
            }

            bool arrived = raid ? current != to : app.FlowHasMe;

            if (!arrived && raid && current == to)
            {
                app.FlowSeamlessCards = true;
                app.FlowRecord("SeamlessPartyCards");
            }

            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[SEAMLESS_ENTRY] {0} fadeAndSceneS={1:F2} prepareS={2:F2} readyMs={3:F0} holdS={4:F2} arrived={5} totalBlackS={6:F2} loadAfterFadeS={7:F2} activateS={8:F2} fadeS={9:F2} fadeFrames={10} fadeMaxMs={11:F0}",
                state, sceneAt - began, readyAt - sceneAt, (hold - readyAt) * 1000, Time.realtimeSinceStartup - hold, arrived, Time.realtimeSinceStartup - began, loadedAt - fadedAt, sceneAt - loadedAt, fadeSeconds, fadeFrames, fadeMax * 1000));
            var reveal = RevealArrival(state, raid);
            while (reveal.MoveNext()) yield return reveal.Current;
            app.FlowBusy = false;
            app.FlowCapture("scene-" + state + ".png");
            seamlessRunning = false;
            running = null;
            transitioning = false;

            while (queue.Count > 0 && !transitioning)
            {
                var next = queue.Dequeue();
                Fire(next.Event, next.Args);
            }
        }

        // The old FlowTransition(scene, state, ready): the loading-screen sequence, frame for frame.
        // Shared by seamless entry, the party-card fallback and the loading-screen path.
        // PROJECT RULE: start on an opaque rendered frame and cap any one frame at 50 ms.
        // The measured first-frame load of 1.6 s must not consume the whole 300 ms curve.
        IEnumerator RevealArrival(string state, bool raid, bool late = false)
        {
            var app = ctx.Legacy;
            bool dungeonStart = false;
            float t = 0f, duration = .35f;
            int frames = 0;
            app.FlowFade = 1;
            while (t < duration)
            {
                if (raid && !dungeonStart && current?.Id == FlowStateId.Raid)
                {
                    // S_RaidStart can also arrive while the party cards are being revealed.
                    dungeonStart = true;
                    duration = DnfRaidDemo.DungeonStartFade.Seconds;
                    frames = 0;
                    t = 0f;
                    app.FlowFade = 1f;
                    yield return null;
                    continue;
                }
                t += dungeonStart ? Mathf.Min(Time.unscaledDeltaTime, .05f) : Time.unscaledDeltaTime;
                app.FlowFade = dungeonStart ? DnfRaidDemo.DungeonStartFade.Alpha(t) : 1 - Mathf.Clamp01(t / duration);
                frames++;
                // A packet may arrive on the very last card frame. Finish in this same step.
                if (t < duration) yield return null;
            }
            app.FlowFade = 0;
            if (late) lateRaidReveal = null;
            app.FlowRecord(string.Format("SeamlessReveal {0} dungeonStart={1} ms={2:0} frames={3}", state, dungeonStart, t * 1000, frames));
        }

        IEnumerator Run(AppStateBase to, FlowArgs args)
        {
            var app = ctx.Legacy;
            var scenes = ctx.Scene;
            string scene = to.RequiredScene, state = to.LegacyName;
            app.FlowBusy = true;
            app.FlowTarget = state;
            app.FlowProgress = 0;
            app.FlowRecord("TransitionBegin " + scene);
            app.FlowTransitionCleanup();
            float t = 0;

            while (t < .35f)
            {
                t += Time.unscaledDeltaTime;
                app.FlowFade = Mathf.Clamp01(t / .35f);
                yield return null;
            }

            app.FlowPresentationCameraEnabled(false);
            yield return scenes.LoadLoadingScene();
            app.FlowFade = 0;
            float begin = Time.realtimeSinceStartup;
            var op = scenes.BeginLoad(scene);

            while (!scenes.IsReadyToActivate(op) || Time.realtimeSinceStartup - begin < 1.2f)
            {
                app.FlowProgress = scenes.Progress(op);
                yield return null;
            }

            app.FlowRecord("LoadingShown " + scene);
            app.FlowCapture("loading-" + state + ".png");
            yield return new WaitForEndOfFrame();
            scenes.Activate(op);

            while (!op.isDone)
            {
                yield return null;
            }

            // Destination prepare (camera, music, scene art, atlas preload) frame for frame, then the Ready action (C_EnterGame / C_SceneReady ...).
            var prepare = to.Prepare(args);

            while (prepare.MoveNext())
            {
                yield return prepare.Current;
            }

            app.FlowProgress = 1;
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();

                if (args.Ready != null)
                {
                    args.Ready();
                }

                to.AfterReady((float)watch.Elapsed.TotalMilliseconds);
            }
            current = to;
            to.Enter(true);
            var reveal = RevealArrival(state, to.Id == FlowStateId.RaidLoading);
            while (reveal.MoveNext()) yield return reveal.Current;
            app.FlowBusy = false;
            app.FlowCapture("scene-" + state + ".png");
            running = null;
            transitioning = false;

            while (queue.Count > 0 && !transitioning)
            {
                var next = queue.Dequeue();
                Fire(next.Event, next.Args);
            }
        }
    }
}
