using System;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Use the same job markers as the server's AppearanceCatalog.PcDefault.
        // The original swordsman catalog stores an explicit set of base parts.
        string JobDefaultLook(CharacterJob job) => job == CharacterJob.Berserker
            ? bk?.defaultLook ?? ""
            : "job:" + JobKey(job) + "|skin:default";

        string StoredJobLook(CharacterJob job, string key)
        {
            string look = UnityEngine.PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(look) && !IsRemovedMobileLook(look))
            {
                bool matches = job == CharacterJob.Berserker
                    ? !look.StartsWith("job:", StringComparison.Ordinal)
                    : look.StartsWith("job:" + JobKey(job) + "|", StringComparison.Ordinal);
                if (matches) return look;
            }
            return JobDefaultLook(job);
        }
    }
}
