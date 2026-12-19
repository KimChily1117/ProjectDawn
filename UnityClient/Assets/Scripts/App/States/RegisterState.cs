namespace ProjectDawn.App
{
    // Member sign-up form (the old flow showed it inside the "Login" stage). Busy = "Registering".
    public sealed class RegisterState : AppStateBase
    {
        public RegisterState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Register;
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
                return "Registering";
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
