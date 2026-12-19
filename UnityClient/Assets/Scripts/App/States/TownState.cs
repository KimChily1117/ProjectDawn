using System.Collections;

namespace ProjectDawn.App
{
    public sealed class TownState : AppStateBase
    {
        public TownState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Town;
            }
        }

        public override string RequiredScene
        {
            get
            {
                return "DawnTown";
            }
        }

        public override string LegacyName
        {
            get
            {
                return "Town";
            }
        }

        // Town hotkeys (I / U / M / K), walking, the gate to the dungeon entrance.
        public override bool Update()
        {
            App.FlowTownUpdate();
            return false;
        }

        public override bool UpdateAuto()
        {
            return App.FlowAutoTown();
        }

        public override GuiResult OnGUI()
        {
            return App.FlowDrawTown();
        }

        // Original town art, merchant, town HUD.
        public override IEnumerator Prepare(FlowArgs args)
        {
            PrepareScene();
            App.FlowTownPrepare();
            yield break;
        }
    }
}
