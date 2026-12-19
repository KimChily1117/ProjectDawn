using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-11-21 element / status, client side (sim: RaidSimulation.Elements.cs, report Research/ELEMENT-STATUS-IMPL-20261121.md).
    //  Original resources only (Tools/ImportNabelFireArt.py --only=st_freeze,st_freeze_die,eq_lightning):
    //   * freeze on a mob: common/activestatus/animation/renewal/freeze4_00 + freeze4_01 (nf_st_freeze), held on its last frame while
    //     NabelObjective.FrozenUntilTick is ahead of the drawn tick (the state is on the mob, so the live display copy carries it);
    //     a mob that died frozen plays freezedie.ani (nf_st_freeze_die). Which of freeze1..4 the engine picks is 미확인.
    //   * 16208 낙뢰: natureobject/3rd_lightning EpicLightningBottom_00 + EpicLightningFront_00 (nf_eq_lightning) at the strike event.
    //   * sounds R_CONDITION_FREEZE / R_CONDITION_FREEZE_BREAK / R_MON_ELEC_MULTI_HIT: played through the imported sound set when the
    //     files are there (not imported yet -> silent; see the report checklist).
    //  No LINQ and no per-frame allocation here (the once-per-event sound set is keyed by numbers).
    public sealed partial class RaidDemoApp
    {
        readonly HashSet<long> elementSoundPlayed = new HashSet<long>();
        const float FreezeHoldLast = 1.099f; // nf_st_freeze is 1100 ms: hold its last frame for the rest of the freeze

        void DrawMobFreeze(NabelObjective o, Vector2 body, float scale)
        {
            if (o == null || sim == null || o.FrozenUntilTick <= 0)
            {
                return;
            }

            if (!o.Active)
            {   // died while frozen: the break animation from its death tick
                if (o.State != RaidSimulation.MobDead || o.FrozenUntilTick <= o.StateStartTick)
                {
                    return;
                }

                float dead = (PresentationVisualTick - o.StateStartTick) / 60f;

                if (dead < 0f || dead > .6f)
                {
                    return;
                }

                LoadNabelFire();
                NfDraw("nf_st_freeze_die", dead, body, scale, o.Direction < 0 ? 1 : -1, false);
                return;
            }

            int left = o.FrozenUntilTick - sim.TickIndex;

            if (left <= 0)
            {
                return;
            }

            // the freeze start is not kept: the clip runs from the larger of the item durations (3 s) back from the end, then holds
            float age = Mathf.Min(FreezeHoldLast, Mathf.Max(0f, 3f - left / 60f));
            LoadNabelFire();
            NfDraw("nf_st_freeze", age, body, scale, o.Direction < 0 ? 1 : -1, false);
        }

        // true = drawn / handled here
        bool DrawElementEvent(CombatEvent ev)
        {
            if (ev.Kind == "SetLightning")
            {
                if (ev.Age < .96f)
                {
                    LoadNabelFire();
                    NfDraw("nf_eq_lightning", ev.Age, ScreenPoint(ev.Position), 1.15f, ev.Facing < 0 ? -1 : 1, false);
                }

                ElementSound(ev, 1, "R_MON_ELEC_MULTI_HIT");
                return true;
            }

            if (ev.Kind == "SetBlueDragon")
            {   // 2026-12-01 16204 청룡 승천: rising_sun BlueDragonBottom_00 + Back_01 + Front_10 (nf_eq_bluedragon, 1.98 s; events live 1.6 s)
                LoadNabelFire();
                NfDraw("nf_eq_bluedragon", ev.Age, ScreenPoint(ev.Position), 1.15f, ev.Facing < 0 ? -1 : 1, false);
                ElementSound(ev, 4, "R_MON_DARK_HIT"); // Blue_normal.atk [hit wav]
                return true;
            }

            if (ev.Kind == "StatusFreeze")
            {
                ElementSound(ev, 2, "R_CONDITION_FREEZE");
                return true;
            }

            if (ev.Kind == "StatusFreezeBreak")
            {
                ElementSound(ev, 3, "R_CONDITION_FREEZE_BREAK");
                return true;
            }

            if (ev.Kind == "ElementGrant")
            {
                return true; // no original weapon-element effect found yet (원본 리소스 규칙: not drawn)
            }

            return false;
        }

        void ElementSound(CombatEvent ev, int kind, string tag)
        {
            if (ev.Age > .3f || audioSource == null || sim == null)
            {
                return;
            }

            int born = sim.TickIndex - Mathf.RoundToInt(ev.Age * 60f);
            long key = ((long)born << 24) ^ ((long)kind << 20) ^ (long)(Mathf.RoundToInt(ev.Value) & 0xfffff) ^ ((long)(ev.SourceId + 1) << 40);

            if (!elementSoundPlayed.Add(key))
            {
                return;
            }

            if (elementSoundPlayed.Count > 4096)
            {
                elementSoundPlayed.Clear();
            }

            var clips = NabelCueClips(tag);

            if (clips.Length == 0)
            {
                return;
            }

            audioSource.PlayOneShot(clips[UnityEngine.Random.Range(0, clips.Length)], .5f);
        }
    }
}
