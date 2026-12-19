using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 Nabel phase-2 QTE input fix (user "응, 고쳐줘", Research/NABEL-QTE-INPUT-20261121.md):
    //  * X / Space are latched every Nabel frame and sent as TimingTap / SpecialTap; the server reads them only for the grabbed player
    //    (ConsumeNabelClearQte / ConsumeNabelQte). Before, the latch was gated on the old coop QTE (NabelQteActor), so the scheduled-doom grab
    //    (NabelClearGrabbed) never received keys, and a gate on the confirmed state also dropped keys pressed before the grab was confirmed.
    //  * the Space gauge is drawn with a local prediction (+150 per local press, -600 / s like the server), never below the confirmed gauge.
    //  * --clear-qte-keys-qa: the auto bot walks into the violet clear circle and parries it (command level), and while grabbed presses X / Space
    //    through the SAME latch as a human (injected key-down frames) -> [QTE_KEY] client lines; the server logs [QTE_RECV] per received tap.
    public sealed partial class RaidDemoApp
    {
        readonly bool clearQteKeysQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--clear-qte-keys-qa") >= 0;
        int qteKeysX, qteKeysSpace, qteQaLastX = -1000, qteQaLastSpace = -1000, qteSentX, qteSentSpace, qtePredKey = -1;
        float qtePredGauge;
        bool LocalClearGrabbed => sim != null && net != null && net.LocalPlayerId >= 0 && sim.NabelAnyQteActor(net.LocalPlayerId);

        void LatchNabelQteKeys()
        {
            bool x = Input.GetKeyDown(KeyCode.X) || ClearQteQaKey(true), space = Input.GetKeyDown(KeyCode.Space) || ClearQteQaKey(false);
            nabelTimingPressed |= x;
            nabelSpecialPressed |= space;

            if (!x && !space)
            {
                return;
            }

            bool grabbed = LocalClearGrabbed;

            if (space && grabbed && sim.NabelClearGrabbed == net.LocalPlayerId && sim.NabelClearQtePhase == 2)
            {
                qtePredGauge = Mathf.Min(RaidSimulation.NabelClearGaugeMax, qtePredGauge + RaidSimulation.NabelClearGaugeUp);
            }

            if (grabbed || clearQteKeysQa)
            {
                if (x)
                {
                    qteKeysX++;
                }

                if (space)
                {
                    qteKeysSpace++;
                }

                Debug.Log("[QTE_KEY] frame=" + Time.frameCount + " tick=" + sim.TickIndex + " grabbed=" + grabbed + " phase=" + sim.NabelClearQtePhase + " round=" + sim.NabelClearQteRound + " x=" + x + " space=" + space + " latchedX=" + qteKeysX + " latchedSpace=" + qteKeysSpace);
            }
        }

        // injected key-down frames (QA only): X once inside the green window, Space about every 100 ms
        bool ClearQteQaKey(bool timing)
        {
            if (!clearQteKeysQa || sim == null || net == null || sim.NabelClearGrabbed != net.LocalPlayerId)
            {
                return false;
            }

            int phase = sim.NabelClearQtePhase, f = Time.frameCount;

            if (timing)
            {
                if (phase != 1 || f - qteQaLastX < 20)
                {
                    return false;
                }

                float cur = sim.NabelClearCursor * 100f;

                if (cur < sim.NabelClearQteWindow + 8 || cur > sim.NabelClearQteWindow + 22)
                {
                    return false;
                }

                qteQaLastX = f;
                return true;
            }

            if (phase != 2 || Time.realtimeSinceStartup - qteQaLastSpace * .001f < .1f)
            {
                return false;
            }

            qteQaLastSpace = (int)(Time.realtimeSinceStartup * 1000f);
            return true;
        }

        PlayerCommand ApplyClearQteKeysQa(PlayerCommand cmd)
        {
            if (!clearQteKeysQa || sim == null || !sim.IsNabel)
            {
                return cmd;
            }

            if (LocalClearGrabbed)
            {
                var c = new PlayerCommand { PlayerId = cmd.PlayerId, TimingTap = nabelTimingPressed, SpecialTap = nabelSpecialPressed };

                if (c.TimingTap || c.SpecialTap)
                {
                    if (c.TimingTap)
                    {
                        qteSentX++;
                    }

                    if (c.SpecialTap)
                    {
                        qteSentSpace++;
                    }

                    Debug.Log("[QTE_SEND] tick=" + sim.TickIndex + " x=" + c.TimingTap + " space=" + c.SpecialTap + " sentX=" + qteSentX + " sentSpace=" + qteSentSpace);
                }

                return c;
            }

            var p = sim.Players[cmd.PlayerId];

            foreach (var z in sim.Zones)
            {
                if (z.Tag == null || !z.Tag.EndsWith("ClearParry", StringComparison.Ordinal) || z.RoomId != p.RoomId)
                {
                    continue;
                }

                float left = z.Telegraph - z.Age;
                var c = new PlayerCommand { PlayerId = cmd.PlayerId };
                var to = (Vector2)z.Center - (Vector2)p.Position;

                if (to.magnitude > .15f)
                {
                    c.Move = to.normalized;
                    c.Run = true;
                }

                if (left < .14f && left > .025f && p.Guard.Charges > 0 && sim.TickIndex - clearQaGuardAt > 20)
                {
                    c.Guard = true;
                    clearQaGuardAt = sim.TickIndex;
                    c.Move = Vector2.zero;
                }

                return c;
            }

            cmd.TimingTap |= nabelTimingPressed;
            cmd.SpecialTap |= nabelSpecialPressed;
            return cmd;
        }

        // HUD gauge: local prediction over the confirmed value (reset per round / phase)
        float NabelClearGaugeShown()
        {
            int key = sim.NabelClearQteRound * 4 + sim.NabelClearQtePhase;

            if (key != qtePredKey)
            {
                qtePredKey = key;
                qtePredGauge = 0;
            }

            if (Event.current == null || Event.current.type == EventType.Repaint)
            {
                qtePredGauge = Mathf.Max(0, qtePredGauge - 600f * Time.unscaledDeltaTime);
            }

            qtePredGauge = Mathf.Max(qtePredGauge, sim.NabelClearQteGauge);
            return sim.NabelClearGrabbed == net.LocalPlayerId ? qtePredGauge : sim.NabelClearQteGauge;
        }
    }
}
