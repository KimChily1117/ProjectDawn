using ProjectDawn.Combat;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 p3 B2 -- the target crystal 109119017 (target_box.obj, sec-A3a §2-8 / sec-B3 §2): one per player, the actual hit point
        //  of most phase-3 attacks. Use the simulation's fixed torso height plus the interpolated jump,
        //  "not shown on other seats' clients" -> drawn for the local player only. Actions: targetbox_start (360 ms) -> targetbox_loop.
        //  PROJECT RULE (sim, RaidSimulation.ErgonP3Common.cs): the crystal exists from the battle start for every living player in the room.
        internal sealed partial class ErgonPresenter
        {
            // Events survive only 1.6s. Remember a confirmed hold through its final 0.4s.
            int crystalBattle, crystalOwner, crystalTick, crystalHoldUntil, crystalMutedThrough;

            bool P3CrystalFeedback(RaidSimulation sim, PlayerState p, Vector2 at, float ms, float ex)
            {
                int tick = sim.TickIndex;
                if (crystalBattle != sim.ErgonP3BattleTick || crystalOwner != p.Id || tick < crystalTick)
                {
                    crystalBattle = sim.ErgonP3BattleTick;
                    crystalOwner = p.Id;
                    crystalHoldUntil = crystalMutedThrough = 0;
                }
                crystalTick = tick;
                if (p.StunTime <= 0f) crystalHoldUntil = 0;
                float hitMs = float.PositiveInfinity;
                for (int j = sim.Events.Count - 1; j >= 0; --j)
                {
                    var ev = sim.Events[j];
                    if (ev.TargetId != p.Id) continue;
                    int born = tick - Mathf.RoundToInt(ev.Age * 60f);
                    if (born < crystalBattle) continue;
                    if (ev.Kind == "ErgonP3Hold" || ev.Kind == "ErgonFinalHold")
                    {
                        if (p.StunTime > 0f)
                            crystalHoldUntil = Mathf.Max(crystalHoldUntil, born + Mathf.RoundToInt(ev.Value * .06f));
                    }
                    else if (ev.Kind == "ErgonP3BulletHit" && born > crystalMutedThrough)
                        hitMs = Mathf.Min(hitMs, (ev.Age + ex) * 1000f);
                }

                if (sim.PlayerInvulnerable(p) || tick < crystalHoldUntil)
                {
                    crystalMutedThrough = tick;
                    // Both disabled states have the same black placeholder body. Use their shared
                    // blue star attachment, cycling only its visible middle section while disabled.
                    return P3Fx("ergon3_a_passiveobject_target_box_target_box_target_off_back_00",
                        300f + ms % 1420f, at, 1);
                }

                // The hit clip replaces the loop, never layered over it.
                return hitMs < 520f && P3Fx("ergon3_po_target_box_targetbox_hit_bullet", hitMs, at, 1);
            }

            void P3Crystal(RaidSimulation sim, float ex)
            {
                int battle = sim.ErgonP3BattleTick;

                if (battle == 0 || A.net == null)
                {
                    return;
                }

                foreach (var p in sim.Players)
                {
                    if (p.Id != A.net.LocalPlayerId || !sim.ErgonP3HasCrystal(p))
                    {
                        continue;
                    }

                    // Use the same interpolated ground position and jump as DrawPlayerActor.
                    var ground = A.displayPositions.TryGetValue(p.Id, out var shown) ? shown : (Vector2)p.Position;
                    float jump = A.displayHeights.TryGetValue(p.Id, out var height) ? height : p.JumpHeight;
                    var at = A.ScreenAt(ground, sim.ErgonP3CrystalHeight(p) + (jump - p.JumpHeight) * ErgonRules.HeightPx);
                    float ms = (sim.TickIndex - battle) * 1000f / 60f + ex * 1000f;
                    const string start = "ergon3_po_target_box_targetbox_start", loop = "ergon3_po_target_box_targetbox_loop";

                    // Match the actual speed modifier, including the time left after leaving a field.
                    if (sim.ErgonP3Slowed(p) && !sim.ErgonP3Ex6CutIn)
                    {
                        PrepareCueStrokes();
                        EntryStroke(at, 21f, new Color(.37f, .85f, 1f, .92f));
                    }

                    int stack = sim.ErgonP3Stack(p);
                    if (stack > 0 && !sim.ErgonP3Ex6CutIn)
                    {
                        A.StampUrWorldGauge(A.ScreenAt(ground, 0), 1000 + sim.ErgonFaceNow,
                            (float)stack / sim.ErgonP3StackMax, new Color32(198, 112, 245, 255), $"침식 {stack}/{sim.ErgonP3StackMax}");
                    }

                    if (P3CrystalFeedback(sim, p, at, ms, ex)) continue;
                    if (ms < 360f)
                    {
                        P3Fx(start, ms, at, 1);
                    }
                    else
                    {
                        P3Fx(loop, ms - 360f, at, 1, true);
                    }
                }
            }
        }
    }
}
