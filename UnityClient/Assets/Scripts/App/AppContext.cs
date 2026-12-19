namespace ProjectDawn.App
{
    // Client skeleton phase 2: plain holder of the managers, handed to consumers (no service locator).
    public sealed class AppContext
    {
        public AudioManager Audio;
        public AssetManager Asset;
        public NetManager Net;
        public DawnSceneManager Scene;
        public FlowManager Flow;
        public ProjectDawn.UI.UiManager Ui; // phase 4.9 uGUI layers (created by AppRoot, not a Boot.unity object)
        // The result / reward window (a UI window over Raid and Town, not a state).
        public RewardsWindow Rewards;
        // The legacy RaidDemoApp (set right after it is created); the flow states reach the not yet moved drawing / update code through it.
        public DnfRaidDemo.RaidDemoApp Legacy;
    }
}
