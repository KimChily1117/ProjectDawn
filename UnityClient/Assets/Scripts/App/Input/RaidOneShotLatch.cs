namespace DnfRaidDemo
{
    // 2026-11-20 (user: "부활키가 한번에 안눌리는 이슈"): a momentary key is seen in Update (every rendered frame, 300+ fps) but read by
    //  the fixed 60 Hz tick (ReadCommand). At 300 fps only about one frame in five runs a tick, so the press has to survive the frames
    //  in between. F5 (revive) used to be a plain bool that UpdateSkillCommands cleared every frame while the player was dead (its
    //  "commands disabled" reset requires HP > 0), so F5 only worked when it landed on a tick frame. The latch is cleared only where the
    //  press is really consumed (Take, in ReadCommand) or deliberately thrown away (Cancel: chat opened/closed, encounter start, Anima wait).
    public sealed class RaidOneShotLatch
    {
        bool pending;

        public bool Pending
        {
            get
            {
                return pending;
            }
        }

        public void Press(bool down)
        {
            if (down)
            {
                pending = true;
            }
        }

        public bool Take()
        {
            bool value = pending;
            pending = false;
            return value;
        }

        public void Cancel()
        {
            pending = false;
        }
    }
}
