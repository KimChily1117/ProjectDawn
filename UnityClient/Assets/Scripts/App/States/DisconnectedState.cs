namespace ProjectDawn.App
{
    // Entered from any state (ConnectionLost). Keeps the current scene; the login form shown here reconnects (Busy = "Connecting").
    public sealed class DisconnectedState : AppStateBase
    {
        public DisconnectedState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Disconnected;
            }
        }

        public override string LegacyName
        {
            get
            {
                return "Disconnected";
            }
        }

        public override string BusyName
        {
            get
            {
                return "Connecting";
            }
        }

        public override GuiResult OnGUI()
        {
            App.FlowDrawLogin();
            return GuiResult.Done;
        }
    }
}
