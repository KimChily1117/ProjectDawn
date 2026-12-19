using System;
using System.Collections;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-01 (user: "간헐적으로 발생하는 패턴 공격중 화면깜빡이는 현상" = the whole screen goes black for a frame or two):
    //  per-frame evidence for dark frames in a PLAYED game. Default OFF; nothing below runs without the switch.
    //    switch:  --trace-flicker   (or the environment variable PROJECT_DAWN_TRACE_FLICKER=1)
    //  After every finished frame of a raid (WaitForEndOfFrame: the camera and the whole OnGUI repaint are done, the picture is what gets
    //  presented) the middle column of the back buffer is read (1 px wide: boss HUD, world, skill HUD). When its world part holds nothing
    //  brighter than 10 / 255 the row at 40 % of the height is read too, and a frame whose column AND row are that dark is counted as dark.
    //    [FLICKER_DARK] begin ...  the first dark frame after a normal one: what every known full-screen dark layer reads in that frame
    //                              (known=...; "known=none" is the case to investigate), the route / boss / local player state
    //    [FLICKER_DARK] end ...    how many frames and milliseconds the dark stretch lasted, hudDark = the HUD part was dark too
    //    [FLICKER_DIM] ...         the column's mean dropped under 35 % of its running mean without being black (a missing floor, a cover)
    //    [FLICKER_SUMMARY] ...     totals when the raid screen is left / the game closes (ReportFlickerProbe)
    //  Cost while ON: one 1 x H read-back a frame (two on dark frames) -- it lowers an uncapped frame rate, so it is a QA switch only.
    //  Notes: Research/flicker-20261201/README.md.
    public sealed partial class RaidDemoApp
    {
        static readonly bool flickerTrace = Array.IndexOf(Environment.GetCommandLineArgs(), "--trace-flicker") >= 0
            || Environment.GetEnvironmentVariable("PROJECT_DAWN_TRACE_FLICKER") == "1";
        const int FlickerRoomFade = 0, FlickerSources = 4;
        readonly float[] flickerAlpha = new float[FlickerSources]; // largest alpha a full-screen dark layer drew with in this frame
        bool flickerStarted, flickerDark, flickerDarkHud;
        int flickerDarkFrames, flickerRuns, flickerDims, flickerLogged, flickerFrames, flickerDarkTotal;
        float flickerDarkStart, flickerMean = -1, flickerLongestMs;
        int flickerLongestFrames;
        Texture2D flickerColumn, flickerRow;

        // A draw rule reports the alpha of the full-screen dark layer it is about to draw (repaint only).
        void FlickerNote(int source, float alpha)
        {
            if (!flickerTrace || Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (alpha > flickerAlpha[source])
            {
                flickerAlpha[source] = alpha;
            }
        }

        // Called once a repaint (RaidDemoApp.RoomTransition.cs DrawRoomTravelFade): starts the end-of-frame reader on first use.
        void FlickerTick()
        {
            if (!flickerTrace || flickerStarted)
            {
                return;
            }

            flickerStarted = true;
            StartCoroutine(FlickerProbe());
            Application.quitting += ReportFlickerProbe;
            Debug.Log("[FLICKER_TRACE] on " + Screen.width + "x" + Screen.height + " cap=" + Application.targetFrameRate);
        }

        IEnumerator FlickerProbe()
        {
            var wait = new WaitForEndOfFrame();

            while (true)
            {
                yield return wait;
                bool raid = inGame && sim != null && net != null && sim.Players.Count > 0 && (!flowMode || AtRaid);

                if (!raid)
                {
                    if (flickerFrames > 0)
                    {
                        ReportFlickerProbe();
                    }

                    flickerMean = -1;

                    for (int i = 0; i < FlickerSources; i++)
                    {
                        flickerAlpha[i] = 0;
                    }

                    continue;
                }

                int w = Screen.width, h = Screen.height;

                if (w < 16 || h < 16)
                {
                    continue;
                }

                if (flickerColumn == null || flickerColumn.height != h)
                {
                    if (flickerColumn != null)
                    {
                        Destroy(flickerColumn);
                    }

                    flickerColumn = new Texture2D(1, h, TextureFormat.RGB24, false);
                }

                flickerColumn.ReadPixels(new Rect(w / 2, 0, 1, h), 0, 0, false);
                var col = flickerColumn.GetRawTextureData<byte>();
                // rows run bottom-up: skill HUD = the lowest 14 %, boss HUD = the top 18 %, the world between them
                int hudLow = (int)(h * .14f), hudHigh = (int)(h * .82f), worldMax = 0, hudMax = 0;
                long worldSum = 0;

                for (int y = 0; y < h; y++)
                {
                    int i = y * 3, v = Mathf.Max(col[i], Mathf.Max(col[i + 1], col[i + 2]));

                    if (y >= hudLow && y < hudHigh)
                    {
                        if (v > worldMax)
                        {
                            worldMax = v;
                        }

                        worldSum += v;
                    }
                    else if (v > hudMax)
                    {
                        hudMax = v;
                    }
                }

                float mean = worldSum / (float)Mathf.Max(1, hudHigh - hudLow);
                bool dark = worldMax <= 10;

                if (dark)
                {   // confirm with a row through the world part (a dark column alone can be a dark strip of the map)
                    if (flickerRow == null || flickerRow.width != w)
                    {
                        if (flickerRow != null)
                        {
                            Destroy(flickerRow);
                        }

                        flickerRow = new Texture2D(w, 1, TextureFormat.RGB24, false);
                    }

                    flickerRow.ReadPixels(new Rect(0, (int)(h * .6f), w, 1), 0, 0, false);
                    var row = flickerRow.GetRawTextureData<byte>();
                    int rowMax = 0;
                    // the letterbox bars of a wide window are black by design: only the 1280 x 800 frame counts
                    float scale = Mathf.Min(w / 1280f, h / 800f);
                    int x0 = (int)((w - 1280 * scale) * .5f) + 2, x1 = w - x0;

                    for (int x = x0; x < x1; x++)
                    {
                        int i = x * 3, v = Mathf.Max(row[i], Mathf.Max(row[i + 1], row[i + 2]));

                        if (v > rowMax)
                        {
                            rowMax = v;
                        }
                    }

                    dark = rowMax <= 10;
                }

                flickerFrames++;

                if (dark)
                {
                    flickerDarkTotal++;

                    if (!flickerDark)
                    {
                        flickerDark = true;
                        flickerDarkHud = true;
                        flickerDarkFrames = 0;
                        flickerDarkStart = Time.realtimeSinceStartup;
                        flickerRuns++;

                        if (flickerLogged < 400)
                        {
                            flickerLogged++;
                            Debug.Log("[FLICKER_DARK] begin " + FlickerState(hudMax));
                        }
                    }

                    flickerDarkFrames++;

                    if (hudMax > 10)
                    {
                        flickerDarkHud = false;
                    }
                }
                else
                {
                    if (flickerDark)
                    {
                        FlickerEnd();
                    }

                    if (flickerMean > 12 && mean < flickerMean * .35f)
                    {
                        flickerDims++;

                        if (flickerLogged < 400)
                        {
                            flickerLogged++;
                            Debug.Log("[FLICKER_DIM] mean=" + mean.ToString(
                                "F1",
                                System.Globalization.CultureInfo.InvariantCulture) + " running=" + flickerMean.ToString(
                                    "F1",
                                    System.Globalization.CultureInfo.InvariantCulture) + " " + FlickerState(hudMax));
                        }
                    }

                    flickerMean = flickerMean < 0 ? mean : flickerMean * .9f + mean * .1f;
                }

                for (int i = 0; i < FlickerSources; i++)
                {
                    flickerAlpha[i] = 0;
                }
            }
        }

        void FlickerEnd()
        {
            float ms = (Time.realtimeSinceStartup - flickerDarkStart) * 1000f;
            flickerDark = false;

            if (ms > flickerLongestMs)
            {
                flickerLongestMs = ms;
                flickerLongestFrames = flickerDarkFrames;
            }

            if (flickerLogged < 400)
            {
                flickerLogged++;
                Debug.Log("[FLICKER_DARK] end frames=" + flickerDarkFrames + " ms=" + ms.ToString(
                    "F0",
                    System.Globalization.CultureInfo.InvariantCulture) + " hudDark=" + flickerDarkHud + " frame=" + Time.frameCount + " tick=" + (sim != null
                        ? sim.TickIndex
                        : -1));
            }
        }

        // What the frame that was just presented was drawn from. Only called for a line that is logged.
        string FlickerState(int hudMax)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var p = sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)];
            // every full-screen dark layer the draw code has, and what it reads in this frame
            string known = "";

            if (flickerAlpha[FlickerRoomFade] > .5f)
            {
                known += "roomFade(" + flickerAlpha[FlickerRoomFade].ToString("F2", inv) + ") ";
            }

            float bakalFade = sim.IsNabel ? 0 : sim.BakalFadeAlpha;

            if (bakalFade > .5f)
            {
                known += "bakalFade(" + bakalFade.ToString("F2", inv) + ") ";
            }

            if (!sim.IsNabel && sim.BakalDungeonMoving)
            {
                known += "bakalTravel ";
            }

            if (sim.NabelTransition)
            {
                known += "nabelTravel ";
            }

            if (sim.NabelPhaseTransitionActive || AnimaPhaseAwaiting)
            {
                known += "nabelCinematic ";
            }

            if (sim.IntroActive)
            {
                known += "bakalIntro ";
            }

            if (sim.PhaseTransitionActive)
            {
                known += "bakalPhaseTwo ";
            }

            if (ClearCinematicActive)
            {
                known += "clearCinematic ";
            }

            if (RaidRewardsVisible)
            {
                known += "rewards ";
            }

            if (flowBusy)
            {
                known += "flowBusy ";
            }

            if (known.Length == 0)
            {
                known = "none";
            }

            string place = sim.IsNabel
                            ? "nabel stage=" + sim.NabelStage + "/" + sim.NabelBossPhase + " mech=" + sim.NabelMechanicKind + " corridor=" + sim.NabelCorridor + " camp=" + sim.NabelInCamp
                            : "bakal loc=" + sim.BakalLocation + " dragon=" + sim.BakalDragon + " sub=" + sim.BakalSubRoom + " act=" + sim.DragonAction + "/" + sim.DragonSub + " rooms=" + sim.RoomsEnabled;
            return "frame=" + Time.frameCount + " tick=" + sim.TickIndex + " frameMs=" + (Time.unscaledDeltaTime * 1000f).ToString(
                "F1",
                inv) + " " + Screen.width + "x" + Screen.height
                + " hudMax=" + hudMax + " known=" + known.Trim() + " " + place + " viewRoom=" + ViewedRoom + " confirmedRoom=" + (net.IsDawn
                    ? net.Dawn.ConfirmedLocalRoom
                    : p.RoomId)
                + " me=(" + p.Position.x.ToString(
                    "F2",
                    inv) + "," + p.Position.y.ToString(
                        "F2",
                        inv) + ") room=" + p.RoomId + " hp=" + p.Hp.ToString(
                            "F0",
                            inv) + " skill=" + (int)p.ActiveSkill + " attack=" + (p.AttackTime > 0
                    ? 1
                    : 0) + " stun=" + (p.StunTime > 0 ? 1 : 0) + " jump=" + p.JumpHeight.ToString("F2", inv)
                + " intent=(" + roomTravelIntent.x.ToString(
                    "F0",
                    inv) + "," + roomTravelIntent.y.ToString("F0", inv) + ") cutIns=" + ultimatePlaying.Count + " zones=" + sim.Zones.Count
                + " atlases=" + probeAtlases + " first=" + (probeFirst ?? "-") + " menu=" + (pauseMenu ? 1 : 0) + " cmd=" + (commandWindow
                    ? 1
                    : 0);
        }

        // Totals, written when the raid screen is left and when the game closes.
        void ReportFlickerProbe()
        {
            if (!flickerTrace || flickerFrames == 0)
            {
                return;
            }

            if (flickerDark)
            {
                FlickerEnd();
            }

            Debug.Log("[FLICKER_SUMMARY] frames=" + flickerFrames + " darkFrames=" + flickerDarkTotal + " darkRuns=" + flickerRuns + " dims=" + flickerDims
                            + " longestMs=" + flickerLongestMs.ToString(
                                "F0",
                                System.Globalization.CultureInfo.InvariantCulture) + " longestFrames=" + flickerLongestFrames);
            flickerFrames = flickerDarkTotal = flickerRuns = flickerDims = 0;
            flickerLongestMs = 0;
            flickerLongestFrames = 0;
        }
    }
}
