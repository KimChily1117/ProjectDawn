namespace ProjectDawn.Bosses
{
    // Phase 5: the only way boss presenters reach QA / review code (A/B state captures today). Phase 6 moves the QA code to its own
    //  assembly and hands an implementation in; a release build gets BossQaHooks.None. Presenters must not read QA switches or call the
    //  capture code directly.
    public interface IBossQaHooks
    {
        // --capture-anima-states: presenters save a PNG per pattern state slot (keys and slots stay the presenter's own).
        bool StateCaptures
        {
            get;
        }

        void Capture(string fileName);
    }

    public sealed class BossQaHooks : IBossQaHooks
    {
        public static readonly IBossQaHooks None = new BossQaHooks();

        BossQaHooks()
        {
        }

        public bool StateCaptures
        {
            get
            {
                return false;
            }
        }

        public void Capture(string fileName)
        {
        }
    }
}
