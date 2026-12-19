using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // Ground-plane body bounds calibrated to the enlarged renderer, not wing/tail pixels.
    // Shared by prediction, server collision and the debug overlay.
    public static class RaidBossGeometry
    {
        public static Vector2 Hurtbox(int phase) => phase >= 2 ? new Vector2(2.8f, 1f) : new Vector2(1.7f, .8f);
    }
}
