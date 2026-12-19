using System.Collections;
using DnfRaidDemo;

namespace ProjectDawn.App
{
    // Client skeleton phase 3: one screen of the app. States do not decide transitions: they turn packets and buttons into
    // FlowManager.Fire(FlowEvent) calls, and FlowTable says what happens. The drawing and update bodies of the screens (and of the raid)
    // still live in RaidDemoApp (its partial files); the hooks below call into them through the internal Flow* bridge
    // (RaidDemoApp.FlowBridge.cs), the states decide what runs when.
    public abstract class AppStateBase
    {
        protected readonly AppContext ctx;

        protected AppStateBase(AppContext context)
        {
            ctx = context;
        }

        protected RaidDemoApp App
        {
            get
            {
                return ctx.Legacy;
            }
        }

        protected FlowManager Flow
        {
            get
            {
                return ctx.Flow;
            }
        }

        public abstract FlowStateId Id
        {
            get;
        }

        // Scene this state needs (DawnLogin / DawnTown / Demo); null = keeps the current scene.
        public virtual string RequiredScene
        {
            get
            {
                return null;
            }
        }

        // The name the old string stage carried; flow-audit, [FPS] / capture logs and the trace comparison still read it.
        public abstract string LegacyName
        {
            get;
        }

        // Server-wait display inside the screen (Connecting / Registering / Creating are not states): the legacy stage name while busy.
        public virtual string BusyName
        {
            get
            {
                return null;
            }
        }

        public bool Busy
        {
            get; internal set;
        }

        public string StageName
        {
            get
            {
                return Busy && BusyName != null ? BusyName : LegacyName;
            }
        }

        // Between scene activation and Enter (via-loading rows only): camera / music / scene art, atlas preload.
        // Driven frame by frame by FlowManager (no extra frame is added), then Args.Ready runs.
        public virtual IEnumerator Prepare(FlowArgs args)
        {
            PrepareScene();
            yield break;
        }

        // What every destination did first: the scene's camera / title texts, then the screen's music.
        protected void PrepareScene()
        {
            App.FlowSceneActivated(RequiredScene);
            App.FlowMusic(LegacyName);
        }

        // Called when Args.Ready has run (the old code logged the time it took for the raid).
        public virtual void AfterReady(float milliseconds)
        {
        }

        public virtual void Enter(bool audit)
        {
            Busy = false;

            if (audit)
            {
                App.FlowSetStage(LegacyName);
            }
        }

        public virtual void Exit()
        {
            Busy = false;
        }

        // Per frame while this state is current and no transition runs. Returns true when the rest of the flow update must be skipped.
        public virtual bool Update()
        {
            return false;
        }

        // Scripted --flow-auto / QA clients: what the unattended player does on this screen (UpdateFlow gates it). True = stop the flow update now.
        public virtual bool UpdateAuto()
        {
            return false;
        }

        // IMGUI of the screen (called from RaidDemoApp.DrawFlow in the 1280x800 matrix).
        public virtual GuiResult OnGUI()
        {
            return GuiResult.Pass;
        }
    }
}
