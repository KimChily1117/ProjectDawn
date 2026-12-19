namespace ProjectDawn.App
{
    // Character creation screens (pcScreen / name popup) and the friend-mode automatic creation. Busy = "Creating".
    public sealed class CharacterCreateState : AppStateBase
    {
        public CharacterCreateState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.CharacterCreate;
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
                return "Characters";
            }
        }

        public override string BusyName
        {
            get
            {
                return "Creating";
            }
        }

        public override bool UpdateAuto()
        {
            if (!Busy)
            {
                App.FlowAutoCharacters();
            }

            return false;
        }

        // Friend mode creates the character automatically: the login chrome with "Creating" while waiting; otherwise the creation screens.
        public override GuiResult OnGUI()
        {
            if (Busy)
            {
                App.FlowDrawLogin();
                return GuiResult.Done;
            }

            App.FlowDrawCharacters();
            return GuiResult.DoneNoFade;
        }
    }
}
