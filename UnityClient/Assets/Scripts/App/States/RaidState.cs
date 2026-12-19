using System.Collections.Generic;

namespace ProjectDawn.App
{
    // The raid (phase 4b): the one place that decides what runs each frame while the raid is on screen.
    //  Update: the flow auto-client bookkeeping, then the raid frame in its old order (HUD / window keys, input latches + fixed ticks +
    //          presentation, sounds / verification / warm-up), then the attached presenters.
    //  OnGUI : the raid layers (background, DrawGame + frame bars, windows, help, chat, revive, leave button, skill commands), then the presenters.
    // The bodies of those parts stay in RaidDemoApp (RaidDemoApp.RaidFrame.cs and the partials it calls) until the job / boss presenters take them.
    // Rewards are not drawn here: RewardsWindow is drawn before the screen state, over the raid and over the town.
    public sealed class RaidState : AppStateBase
    {
        readonly List<IRaidPresenter> presenters = new List<IRaidPresenter>();

        public RaidState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Raid;
            }
        }

        public override string RequiredScene
        {
            get
            {
                return "Demo";
            }
        }

        public override string LegacyName
        {
            get
            {
                return "Raid";
            }
        }

        // ---- presenter seam (phase 5) ----
        public IList<IRaidPresenter> Presenters
        {
            get
            {
                return presenters;
            }
        }

        public void AddPresenter(IRaidPresenter presenter)
        {
            if (presenter == null || presenters.Contains(presenter))
            {
                return;
            }

            presenters.Add(presenter);

            if (Flow != null && Flow.Is(FlowStateId.Raid))
            {
                presenter.Enter(ctx);   // attached while the raid is already on screen
            }
        }

        public void RemovePresenter(IRaidPresenter presenter)
        {
            if (presenters.Remove(presenter))
            {
                presenter.Exit();
            }
        }

        public override void Enter(bool audit)
        {
            base.Enter(audit);

            // A second S_RaidStart while fighting enters the raid state again without a leave: the presenters start over.
            foreach (var presenter in presenters)
            {
                presenter.Enter(ctx);
            }
        }

        public override void Exit()
        {
            foreach (var presenter in presenters)
            {
                presenter.Exit();
            }

            presenters.Clear();
            App.FlowWorldViewExit();   // phase 4.5: the backdrop GameObjects live only while the raid is on screen
            base.Exit();
        }

        public override bool Update()
        {
            App.FlowRaidUpdate();
            App.RaidFrameKeys();
            App.RaidFrameSim();
            App.RaidFrameEnd();

            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].Update();
            }

            return true;   // the raid frame is complete; RaidDemoApp.Update returns after it
        }

        public override GuiResult OnGUI()
        {
            App.DrawRaidLayers();

            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].Draw();
            }

            return GuiResult.Complete;
        }
    }
}
