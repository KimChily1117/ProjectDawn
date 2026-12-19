namespace ProjectDawn.App
{
    // Account / member / friend login. Busy = "Connecting" (waiting for the server).
    public sealed class LoginState : AppStateBase
    {
        public LoginState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Login;
            }
        }

        public override string RequiredScene
        {
            get
            {
                return "DawnLogin";
            }
        }

        public override string LegacyName
        {
            get
            {
                return "Login";
            }
        }

        public override string BusyName
        {
            get
            {
                return "Connecting";
            }
        }

        public override bool UpdateAuto()
        {
            if (!Busy)
            {
                App.FlowAutoLogin();
            }

            return false;
        }

        public override GuiResult OnGUI()
        {
            App.FlowDrawLogin();
            return GuiResult.Done;
        }
    }
}
