namespace ProjectDawn.App
{
    // Seam for the per-raid presenters of phase 5 (BossPresenterBase and its Bakal / Nabel / Eldir classes will implement this).
    // RaidState owns the list: it calls Enter when the raid state is entered, Update after the legacy raid frame, Draw after the
    // legacy raid layers, Exit when the raid state is left (the list is cleared then). Nothing implements it yet.
    public interface IRaidPresenter
    {
        void Enter(AppContext context);

        void Update();

        void Draw();

        void Exit();
    }
}
