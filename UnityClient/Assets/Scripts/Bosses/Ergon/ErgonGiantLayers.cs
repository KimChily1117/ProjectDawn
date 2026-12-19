namespace DnfRaidDemo
{
    // Visual priority is the order the zones were announced. Pool indices
    // are recycled and can depend on earlier hits and player movement.
    internal static class ErgonGiantLayers
    {
        internal static bool AtDestination(RaidSimulation sim, int i)
        {
            // P6/P7 are the origin at crack start. Match GiantScreenStep's
            // fixed-point coordinates (1/8 px) and mirror only the X offset.
            float x = sim.ErgonObjP(i, 6) + sim.ErgonObjDir(i) * sim.ErgonObjP(i, 3);
            float y = sim.ErgonObjP(i, 7) + sim.ErgonObjP(i, 4);
            return sim.ErgonObjField(i, ErgonObjRules.X8) == (int)System.Math.Round(x * 8)
                && sim.ErgonObjField(i, ErgonObjRules.Y8) == (int)System.Math.Round(y * 8);
        }

        internal static int Collect(RaidSimulation sim, int[] rows)
        {
            int count = 0;
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (sim.ErgonObjKind(i) != ErgonGiantObj.Screen) continue;
                int born = sim.ErgonObjField(i, ErgonObjRules.Born);
                int pos = count++;
                while (pos > 0 && sim.ErgonObjField(rows[pos - 1], ErgonObjRules.Born) > born)
                {
                    rows[pos] = rows[pos - 1];
                    pos--;
                }
                rows[pos] = i;
            }
            return count;
        }
    }
}
