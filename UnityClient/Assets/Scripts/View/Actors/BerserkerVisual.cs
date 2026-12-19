namespace ProjectDawn.View
{
    // Phase 4.7: Berserker: Frenzy / Blood Sword / awakening transformations are drawn as weapon and avatar parts; the job state here is the Nabel guard stance.
    [UnityEngine.DisallowMultipleComponent]
    public sealed class BerserkerVisual : JobVisual
    {
        public override string JobKey
        {
            get
            {
                return "berserker";
            }
        }
    }
}
