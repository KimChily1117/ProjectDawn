using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-07 Phase B QA only (default OFF; client env):
    //  PROJECT_DAWN_QA_HIRES_SHOTS=1   one capture as the clock passes each mark: Nabel phase-1 incoming (cut + body), the phase-2 transition
    //                                  picture (2Scene_Main), phase-2 combat (body + glow). Files qa-hires-<old|new>-*.png, [QA_HIRES] lines.
    //  PROJECT_DAWN_QA_HIRES_OLD=<dir> the SAME build shows the art as it was before the hi-res round (same-moment A/B): the 640 x 360
    //                                  transition atlas (NabelCinematic fallback), and the old body_eft (0.4) / p1inc_body (0.5, one stack) /
    //                                  p1inc_cut (0.35) atlases + manifest rows read from <dir> (old_*.bytes, old-effects.json).
    public sealed partial class RaidDemoApp
    {
        static readonly bool QaHiResShots = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_HIRES_SHOTS") == "1";
        static readonly string QaHiResOld = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_HIRES_OLD");
        static bool QaHiResOldOn => !string.IsNullOrEmpty(QaHiResOld);
        BkEffect[] qaOldFx;
        bool qaOldTried;
        static readonly float[] QaCutMarks = { .8f, 1.6f },
            QaIncMarks = { 1f, 2.5f, 4f, 5.5f },
            QaTrMarks =
        {
            2.6f,
            3.5f,
            4.5f,
            5.5f,
            6.5f
        },
            QaP2Marks = { 2f, 4f, 6f, 9f };
        int qaCutNext, qaIncNext, qaTrNext, qaP2Next, qaIncKey = int.MinValue, qaTrKey = int.MinValue;
        float qaP2Start = -1;

        void QaHiRes()
        {
            if (QaHiResOldOn)
            {
                QaHiResOldArt();
            }

            if (!QaHiResShots || sim == null || !sim.IsNabel || !inGame)
            {
                return;
            }

            string tag = QaHiResOldOn ? "old" : "new";
            float a = NabelView.P1IncAge;

            if (a >= 0)
            {
                if (sim.NabelTransitionUntil != qaIncKey)
                {
                    qaIncKey = sim.NabelTransitionUntil;
                    qaCutNext = qaIncNext = 0;
                }

                float t = a - RaidSimulation.NabelP1IncomingCutSeconds;

                if (qaCutNext < QaCutMarks.Length && a >= QaCutMarks[qaCutNext])
                {
                    QaHiResShot(tag, "p1cut", qaCutNext++, a);
                }
                else if (qaIncNext < QaIncMarks.Length && t >= QaIncMarks[qaIncNext])
                {
                    QaHiResShot(tag, "p1inc", qaIncNext++, t);
                }
            }

            if (sim.NabelStage == 2 && sim.NabelPhaseTransitionActive && sim.NabelPhaseTransitionStartTick >= 0)
            {
                if (sim.NabelPhaseTransitionStartTick != qaTrKey)
                {
                    qaTrKey = sim.NabelPhaseTransitionStartTick;
                    qaTrNext = 0;
                }

                float s = (sim.TickIndex - sim.NabelPhaseTransitionStartTick) * RaidSimulation.FixedStep;

                if (qaTrNext < QaTrMarks.Length && s >= QaTrMarks[qaTrNext])
                {
                    QaHiResShot(tag, "p2trans", qaTrNext++, s);
                }
            }

            bool p2 = sim.NabelStage == 2
                && sim.NabelBossPhase == 2
                && !sim.NabelPhaseTransitionActive
                && !sim.NabelSecondIncomingActive
                && !sim.NabelCorridor;

            if (!p2)
            {
                qaP2Start = -1;
                return;
            }

            if (qaP2Start < 0)
            {
                qaP2Start = Time.unscaledTime;
                qaP2Next = 0;
            }

            float p = Time.unscaledTime - qaP2Start;

            if (qaP2Next < QaP2Marks.Length && p >= QaP2Marks[qaP2Next])
            {
                QaHiResShot(tag, "p2body", qaP2Next++, p);
            }
        }

        void QaHiResShot(string tag, string what, int n, float t)
        {
            string name = "qa-hires-" + tag + "-" + what + "-" + n.ToString("00") + "-" + t.ToString(
                "0.00",
                System.Globalization.CultureInfo.InvariantCulture) + "s.png";
            Capture(name);
            Debug.Log("[QA_HIRES] " + name + " hd=" + NabelPhase2HdAvailable + " hdTex=" + (nabelHdTex != null) + " fps=" + (1f / Mathf.Max(
                1e-4f,
                Time.unscaledDeltaTime)).ToString("0") + " tick=" + sim.TickIndex);
        }

        // keep the old entries in place (the Nabel loaders may register the new ones again at any time)
        void QaHiResOldArt()
        {
            nabelHdState = -1; // NabelPhase2HdAvailable = false: the old 640 x 360 atlas path
            if (!qaOldTried)
            {
                qaOldTried = true;

                try
                {
                    var doc = JsonUtility.FromJson<BkDoc>(File.ReadAllText(Path.Combine(QaHiResOld, "old-effects.json")));
                    qaOldFx = doc.effects;

                    foreach (var e in qaOldFx)
                    {
                        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                        {
                            filterMode = FilterMode.Bilinear,
                            wrapMode = TextureWrapMode.Clamp
                        };
                        tex.LoadImage(File.ReadAllBytes(Path.Combine(QaHiResOld, "old_" + e.resource.Substring(6) + ".bytes")), true);
                        var sh = new Sheet { Texture = tex, Width = e.width, Height = e.height, Rows = e.frames };
                        var order = new List<int>();

                        for (int i = 0; i + 6 < sh.Rows.Length; i += 7)
                        {
                            sh.ByFrame[sh.Rows[i]] = i;
                            order.Add(sh.Rows[i]);
                        }

                        sh.Order = order.ToArray();
                        sheets[e.resource] = sh;
                    }

                    Debug.Log("[QA_HIRES] old art loaded " + qaOldFx.Length);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[QA_HIRES] old art: " + ex.Message);
                    qaOldFx = null;
                }
            }

            if (qaOldFx == null)
            {
                return;
            }

            foreach (var e in qaOldFx)
            {
                BkEffect have;

                if (!fx.TryGetValue(e.id, out have) || !ReferenceEquals(have, e))
                {
                    fx[e.id] = e;
                }
            }

            fx.Remove("nf_p1inc_body_b");
            fx.Remove("nf_p1inc_body_f");
        }
    }
}
