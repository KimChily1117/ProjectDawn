using System;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly bool animaFirstQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--anima-first-qa") >= 0;
        bool AnimaFirstQa => animaFirstQa || offlineDealerBot;
        int animaQaLastKind = -1, animaQaLastActiveKind = -1, animaQaSuccessMask, animaGuardCaptures, animaGuardLast = -1;
        string animaQaLastKey = "";

        bool UpdateAnimaFirstQa()
        {
            if (offlineDealerBot)
            {
                return false; // Interactive helpers do not emit QA screenshots.
            }

            var local = sim.Players[net.LocalPlayerId];

            if (local.Job == CharacterJob.Berserker
                && local.Guard.ActiveUntil > sim.TickIndex
                && animaGuardCaptures < 3
                && animaGuardLast != local.Guard.LastPressTick)
            {
                animaGuardLast = local.Guard.LastPressTick;
                animaGuardCaptures++;

                if (!recordFour)
                {
                    Capture("guard60-" + sim.TickIndex + ".png");
                }

                Debug.Log("[ANIMA_GUARD_POSE] frame=60 slot=" + local.Id + " tick=" + sim.TickIndex);
            }

            int kind = sim.NabelMechanicKind;

            if (kind >= 7 && kind <= 9)
            {
                animaQaLastActiveKind = kind;
            }

            string key = kind + ":" + sim.NabelMechanicProgress + ":" + sim.NabelMechanicPulse + ":" + sim.NabelMechanicVulnerable;

            if (key != animaQaLastKey)
            {
                if (animaQaLastActiveKind >= 7 && animaQaLastActiveKind <= 9 && kind == -1 && sim.NabelMechanicVulnerable)
                {
                    animaQaSuccessMask |= 1 << (animaQaLastActiveKind - 7);
                }

                Debug.Log("[ANIMA_QA] tick=" + sim.TickIndex + " kind=" + kind + " progress=" + sim.NabelMechanicProgress + " phase=" + sim.NabelMechanicPulse + " successMask=" + animaQaSuccessMask);

                if (!recordFour && (kind >= 7 && kind <= 9 || animaQaLastKind >= 7 && animaQaLastKind <= 9))
                {
                    Capture("anima-" + sim.TickIndex + "-" + kind + "-" + sim.NabelMechanicProgress + ".png");
                }

                animaQaLastKey = key;
                animaQaLastKind = kind;
            }

            return animaQaSuccessMask == 7;
        }
    }
}
