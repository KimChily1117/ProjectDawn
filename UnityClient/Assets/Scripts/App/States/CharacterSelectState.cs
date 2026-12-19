namespace ProjectDawn.App
{
    public sealed class CharacterSelectState : AppStateBase
    {
        public CharacterSelectState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.CharacterSelect;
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

        public override bool UpdateAuto()
        {
            App.FlowAutoCharacters();
            return false;
        }

        public override GuiResult OnGUI()
        {
            App.FlowDrawCharacters();
            return GuiResult.DoneNoFade;
        }
    }
}
