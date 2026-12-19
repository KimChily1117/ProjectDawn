namespace ProjectDawn.App
{
    // Initial state: AppRoot is up, RaidDemoApp.BeginFlow fires AppReady. The old string stage started as "Login".
    public sealed class BootState : AppStateBase
    {
        public BootState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Boot;
            }
        }

        public override string LegacyName
        {
            get
            {
                return "Login";
            }
        }

        public override bool UpdateAuto()
        {
            App.FlowAutoLogin();
            return false;
        }

        public override GuiResult OnGUI()
        {
            App.FlowDrawLogin();
            return GuiResult.Done;
        }
    }
}
