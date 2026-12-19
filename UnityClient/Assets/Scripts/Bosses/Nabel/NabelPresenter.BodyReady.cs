using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-07 Phase B (incoming_second QA 2:3, 12p: a 479 ms freeze when incoming_second ended): the phase-2 body atlases
    //  NabelFire/body (Nabel2_Phase.img) and NabelFire/body_eft (its glow, source size since Tools/ImportNabelHiRes.py) were still
    //  decoded on the main thread by the first DrawNabelFireBody -> GetSheet. The ordinary Nabel preload (UpdateNabelPreload, one atlas
    //  per 0.5 s, paused during incomings / transitions) had not reached them on that route. Here both are asked for on the worker pool
    //  AHEAD of the ordinary queue as soon as the phase-2 body can come next (Nabel phase 1, the phase transition, the shared-HP route
    //  standing on Nabel's battlefield, incoming_second), and a decoded copy waiting for a quiet frame is uploaded at once while a
    //  full-screen moment hides it (the transition's black / cinematic, any time during incoming_second, before the body frames).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            static readonly string[] NabelBodyIds = { "nf_body", "nf_body_eft" };
            BkEffect[] nabelBodyFx;
            bool nabelBodyAsked;

            bool NabelBodySoon => A.sim != null && A.sim.IsNabel && A.inGame && (A.sim.NabelPhase1Active || A.sim.NabelStage == 2 && A.sim.NabelPhaseTransitionActive
             || A.sim.NabelSecondIncomingRoom || A.sim.NabelShareOn && A.sim.NabelLocation == RaidSimulation.NabelBossField(2));

            // RaidFrameSim, once a frame (via PumpNabelPhase2Hd)
            internal void PrepareNabelBody()
            {
                if (A.sim == null || !A.sim.IsNabel)
                {
                    nabelBodyAsked = false;
                    nabelBodyFx = null;
                    return;
                }

                if (!NabelBodySoon)
                {
                    return;
                }

                if (!nabelBodyAsked)
                {
                    nabelBodyAsked = true;
                    var doc = Resources.Load<TextAsset>("NabelFire/manifest");

                    if (doc == null)
                    {
                        return;
                    }

                    var d = JsonUtility.FromJson<NfDoc>(doc.text);
                    Resources.UnloadAsset(doc);
                    nabelBodyFx = new BkEffect[NabelBodyIds.Length];

                    if (d.effects != null)
                    {
                        foreach (var e in d.effects)
                        {
                            for (int k = 0; k < NabelBodyIds.Length; k++)
                            {
                                if (e.id == NabelBodyIds[k])
                                {
                                    nabelBodyFx[k] = e;
                                }
                            }
                        }
                    }

                    foreach (var e in nabelBodyFx)
                    {
                        if (e == null || A.sheets.ContainsKey(e.resource) || atlasMissing.Contains(e.resource))
                        {
                            continue;
                        }

                        var c = e;

                        if (atlasPoolOn)
                        {
                            A.RequestAtlas(c.resource, _ => A.GetSheet(c.resource, c.width, c.height, c.frames), true);
                        }
                    }

                    Debug.Log("[NABEL_BODY] asked body/body_eft ahead");
                }

                if (nabelBodyFx == null)
                {
                    return;
                }

                float n2s = N2sAge;
                bool hidden = A.sim.NabelPhaseTransitionActive
                    || n2s >= 0; // whole incoming_second (body drawn only after it): 12p run hires-12p23-172512 p9 entered at n2s 6.9 s, past the old .5..4.9 window, and paid a 1.08 s upload at the first body frame
                if (!hidden)
                {
                    return;
                }

                foreach (var e in nabelBodyFx)
                {
                    if (e == null || A.sheets.ContainsKey(e.resource))
                    {
                        continue;
                    }

                    for (int i = 0; i < atlasHeld.Count; i++)
                    {
                        var job = atlasHeld[i];

                        if (job.Resource != e.resource || job.Abandoned || job.Pixels == null)
                        {
                            continue;
                        }

                        atlasHeld.RemoveAt(i);
                        A.FinishAtlas(job);
                        Debug.Log("[NABEL_BODY] held upload " + e.resource);
                        return; // one per frame
                    }
                }
            }
        }
    }
}
