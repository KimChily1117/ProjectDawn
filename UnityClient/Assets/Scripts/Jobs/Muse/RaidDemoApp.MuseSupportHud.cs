using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        MusePartyBuffState MuseConfirmedBuffs(PlayerState player) => net != null && net.IsDawn
            ? net.Dawn.ConfirmedMuseBuffs(player.Id) : player.MuseBuffs;
        int MuseBuffClock => net != null && net.IsDawn ? net.Dawn.ConfirmedTick : sim.TickIndex;

        float MuseBuffSeconds(PlayerState player, int untilTick, bool speed = false)
        {
            if (sim == null || player.Hp <= 0 || player.Departed)
            {
                return 0;
            }

            var buffs = MuseConfirmedBuffs(player);
            untilTick = speed ? Mathf.Max(buffs.SpeedUntil, buffs.AwakeningUntil) : Mathf.Max(buffs.TempoUntil, buffs.AwakeningUntil);
            return Mathf.Max(0, untilTick - MuseBuffClock) * RaidSimulation.FixedStep;
        }

        // v210: the attack buff (Tempo, or an awakening on top of it) has no end while an indefinite Tempo is up.
        bool MuseBuffIndefinite(PlayerState player) => sim != null
            && player.Hp > 0
            && !player.Departed
            && RaidMaintenanceBuffs.IsIndefinite(MuseConfirmedBuffs(player).TempoUntil);

        void DrawMuseSupportHud(PlayerState player)
        {
            if (player == null || player.Hp <= 0 || player.Departed)
            {
                return;
            }

            var buffs = MuseConfirmedBuffs(player);
            float x = 459;
            DrawMuseSupportBadge(ref x, SkillId.MuseLovelyTempo, buffs.TempoUntil, "러블리 템포");
            DrawAwakeningBuffIcon(
                ref x,
                buffs.AwakeningUntil); // 2026-12-02 original icon + status_icon_line glow + shrinking gauge (RaidDemoApp.AwakeningBuffIcon.cs)
            if (buffs.SpeedUntil > MuseBuffClock)
            {
                DrawMuseSupportBadge(
                    ref x,
                    SkillId.MuseEffectorPower,
                    buffs.SpeedUntil,
                    "속도 +" + Mathf.RoundToInt(buffs.SpeedBonus * 100) + "%");
            }
            else if (buffs.ShieldUntil > MuseBuffClock)
            {
                DrawMuseSupportBadge(ref x, SkillId.MuseEffectorGroove, buffs.ShieldUntil, "보호막 " + Mathf.CeilToInt(buffs.ShieldHp));
            }
        }

        void DrawMuseSupportBadge(ref float x, SkillId skill, int untilTick, string benefit)
        {
            float seconds = Mathf.Max(0, untilTick - MuseBuffClock) * RaidSimulation.FixedStep;

            if (seconds <= 0)
            {
                return;
            }

            // v210 (user 2026-11-19 "버프는 일단 무한지속이 맞고"): an indefinite maintenance buff shows no countdown.
            bool indefinite = RaidMaintenanceBuffs.IsIndefinite(untilTick);
            var box = new Rect(
                x,
                546,
                168,
                27); // 2026-12-03 PC HUD rework: lane above the pinned-cooldown row (was 650, now inside the quickslot grid)
            Fill(box, new Color(.035f, .055f, .075f, .92f));
            Outline(box, new Color(.32f, .61f, .67f, .7f), 1);
            var icon = SkillIcon(SkillBook.Get(skill));

            if (icon != null)
            {
                WorldDraw.DrawTexture(new Rect(x + 3, 549, 21, 21), icon, ScaleMode.ScaleToFit);
            }

            Label(
                new Rect(x + 29, 549, 136, 21),
                indefinite ? benefit : benefit + " · " + Mathf.CeilToInt(seconds) + "초",
                12,
                new Color(.65f, 1, .85f),
                true);
            x += 174;
        }
    }
}
