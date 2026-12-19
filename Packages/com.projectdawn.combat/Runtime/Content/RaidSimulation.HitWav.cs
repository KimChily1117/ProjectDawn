#nullable disable
namespace DnfRaidDemo
{
    // 2026-12-12 sound audit round 2 item 4: monster -> player hit sounds. DamagePlayer emits "MonHitWav" (Value = index into HitWavTags,
    //  TargetId = the player) for a monster zone whose tag Tools/ImportHitWavAudio.py tied to the original .atk [hit wav]; the client then
    //  plays that tag instead of the generic sqrswda_hit_ (UnityClient/Assets/Scripts/Audio/RaidDemoApp.HitWav.cs). Index 0 = the original
    //  .atk has no [hit wav] (the zone plays none). Zones without evidence are not in the table and keep the generic sound (미확인 list:
    //  Resources/Sound/hit_wavs.json "unmapped", reasons in Research/sound-audit-20261212/hit-evidence.json). Ergon keeps ErgonHitWav.
    public partial class RaidSimulation
    {
        public static bool MonsterHitWav(string tag, out int wav)
        {
            wav = -1;
            return tag != null && HitWavByZone.TryGetValue(tag, out wav);
        }
    }
}
