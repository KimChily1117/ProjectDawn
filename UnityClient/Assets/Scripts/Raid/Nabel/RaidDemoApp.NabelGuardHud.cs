using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        void GuardPart(int frame, Vector2 at, float scale, Color tint)
        {
            BkEffect e;

            if (!fx.TryGetValue("guard_parts", out e))
            {
                return;
            }

            var sheet = GetSheet(e.resource, e.width, e.height, e.frames);
            int row;

            if (sheet.ByFrame.TryGetValue(frame, out row))
            {
                DrawRow(sheet, row, at, 0, 0, scale, tint);
            }
        }
        // v85 guard charges on the HUD -- original parts and layout (user: 자작 그림 금지):
        //  slot ring  = Interface2/hud/SpecialGauge/SpecialGaugeCommon.img frame 0, recharge ring = frame 1 tinted 222,72,251
        //  charge     = ArtificialGodRaidGuardIcon.img (guardget / guarduse ANIs use this icon),
        //  use flash  = guarduse_00.ani: icon LINEARDODGE, 66 ms scale 1 -> 1.4, then 198 ms 1.4 -> 1.5 while alpha 255 -> 0.
        //  Layout measured on the original HUD (TTS guide 0:24): three slots on an arc at the upper-left of the HP orb, in orb
        //  radii (-1.84,-0.34) (-1.61,-1.00) (-1.14,-1.55), filled from the bottom; slot diameter 0.73 R, icon 0.64 R.
        //  Not shown: guardget glitter (Common/CommonUI/Light/Glitter_Item.img not imported yet), key label (the original has none).
        bool guardHudLoaded;
        int guardHudCharges = -1, guardUseSlot = -1;
        float guardUseAt = -10;

        void HudPart(string id, int frame, Vector2 centre, float cx, float cy, float scale, Color tint, bool add = false)
        {
            BkEffect e;

            if (!fx.TryGetValue(id, out e))
            {
                return;
            }

            var s = GetSheet(e.resource, e.width, e.height, e.frames);
            int row;

            if (s.Texture == null || !s.ByFrame.TryGetValue(frame, out row))
            {
                return;
            }

            if (!add)
            {
                DrawRow(s, row, centre, cx, cy, scale, tint);
                return;
            }

            var r = s.Rows;
            SwBlit(
                s,
                row,
                new Rect(
                    centre.x + (r[row + 5] - cx) * scale,
                    centre.y + (r[row + 6] - cy) * scale,
                    r[row + 3] * scale,
                    r[row + 4] * scale),
                tint,
                true);
        }

        void DrawNabelGuardHud(PlayerState local)
        {
            if (!guardHudLoaded)
            {
                guardHudLoaded = true;
                var t = Resources.Load<TextAsset>("GuardGaugeHud/manifest");

                if (t != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(t.text).effects)
                    {
                        fx[e.id] = e;
                    }
                }
            }

            var orb = HudOrbCentre;
            float R = HudOrbRadius; // the HP orb (phase 4.9: the uGUI main.xui hpStartPos; IMGUI hpBox (288,660,108,108) radius 54 before)
            Vector2[] at =
            {
                orb + new Vector2(-1.84f, -.34f) * R,
                orb + new Vector2(-1.61f, -1f) * R,
                orb + new Vector2(-1.14f, -1.55f) * R
            };
            float slotScale = .73f * R / 34f, iconScale = .64f * R / 20f;
            int charges = Mathf.Clamp(local.Guard.Charges, 0, 3);

            if (guardHudCharges > charges)
            {
                guardUseSlot = charges;
                guardUseAt = Time.unscaledTime;
            }

            guardHudCharges = charges;

            for (int i = 0; i < 3; i++)
            {
                HudPart("gh_slot", 0, at[i], 30, 30, slotScale, Color.white);

                if (i < charges)
                {
                    HudPart("guard_icon", 0, at[i], 10, 10, iconScale, Color.white);
                }
                else if (i == charges && local.Guard.NextChargeTick >= 0)
                {
                    float progress = 1 - Mathf.Clamp01((local.Guard.NextChargeTick - sim.TickIndex) / (float)NabelGuard.RechargeTicks);
                    HudPart(
                        "gh_sweep",
                        Mathf.Clamp(Mathf.RoundToInt(progress * 32), 0, 32),
                        at[i],
                        30,
                        30,
                        slotScale,
                        new Color32(222, 72, 251, 255));
                }
            }

            float u = Time.unscaledTime - guardUseAt;

            if (guardUseSlot >= 0 && guardUseSlot < 3 && u < .264f)
            {
                float sc = u < .066f
                    ? Mathf.Lerp(1, 1.4f, u / .066f)
                    : Mathf.Lerp(1.4f, 1.5f, (u - .066f) / .198f),
                    a = u < .066f ? 1 : 1 - (u - .066f) / .198f;
                HudPart("guard_icon", 0, at[guardUseSlot], 10, 10, iconScale * sc, new Color(1, 1, 1, a), true);
            }
        }

        void QuitWithEvidence(int code = 0, [System.Runtime.CompilerServices.CallerMemberName] string caller = "unknown")
        {
            Debug.Log("[APP_QUIT_REQUEST] caller=" + caller + " code=" + code + " flow=" + FlowStageName + " tick=" + (sim == null
                ? -1
                : sim.TickIndex));
            Application.Quit(code);
        }

        void OnApplicationQuit()
        {
            // Diagnostics only: never suppress a user's attempt to close the application.
            FlushCaptureWrites();

            if (flowMode && !flowAuditWritten && net != null && sim != null)
            {
                try
                {
                    WriteFlowAudit();
                    flowAuditWritten = true;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Exit flow audit: " + e.Message);
                }
            }

            try
            {
                System.IO.Directory.CreateDirectory(smokeDirectory);
                System.IO.File.WriteAllText(System.IO.Path.Combine(smokeDirectory, "exit-state.txt"),
                 "utc=" + System.DateTime.UtcNow.ToString("O") + "\nflow=" + FlowStageName + "\ntick=" + (sim == null
                     ? -1
                     : sim.TickIndex) +
                 "\nmode=" + (sim == null ? "none" : sim.Mode.ToString()) + "\nerrors=" + errors + "\n" + System.Environment.StackTrace);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Exit diagnostics: " + e.Message);
            }
        }
    }
}
