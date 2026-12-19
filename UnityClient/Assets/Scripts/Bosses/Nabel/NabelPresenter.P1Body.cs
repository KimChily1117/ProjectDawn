using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 6 (user: 나벨 1페이즈 보스 몸체 동작). Phase-1 body = the BASE ANI of the action the server runs
    //  (Tools/ImportNabelP1Body.py -> Resources/NabelP1Body: every nabel_1phase action's ANI, original frame order / DELAY / IMAGE POS;
    //  no phase-1 body ANI has an in-ANI repeat section). Until round 5 phase 1 showed the shared idle pose (nabel_idle, x1.25) after
    //  the incoming. Clock: the server's NabelBodyClip / NabelBodyClipTick (RaidSimulation.NabelP1Body.cs; both are in the live display
    //  state, DawnRaidTransport), so a snapshot or a replay never restarts a clip. Scale 1 on the 1:1 source map; height = NabelBossZ
    //  (which already holds the mob's floating height 50, o:const_nabel_height). Presentation only.
    //  States from data every client has: the 혹한의 회랑 hidden segment (NabelP1Wx[SmHidden]: nothing drawn), neutralize
    //  (Boss.StaggerTime: neutralize.ani loop), the groggy chain etc_59 -> etc_60 loop -> etc_61 on NabelVulnerableUntilTick.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            bool np1BodyLoaded;
            string[] np1Ids; // clip code - 1000 -> effect id (built once: no strings per frame)
            void LoadNabelP1Body()
            {
                if (np1BodyLoaded)
                {
                    return;
                }

                np1BodyLoaded = true;
                var doc = Resources.Load<TextAsset>("NabelP1Body/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                }

                np1Ids = new string[2000];

                for (int n = 0; n < 100; n++)
                {
                    string a = "np1_a" + n, e = "np1_e" + n;

                    if (A.fx.ContainsKey(a))
                    {
                        np1Ids[RaidSimulation.P1BodyAttack - 1000 + n] = a;
                    }

                    if (A.fx.ContainsKey(e))
                    {
                        np1Ids[RaidSimulation.P1BodyEtc - 1000 + n] = e;
                    }
                }
            }

            string Np1Id(int clip)
            {
                int i = clip - 1000;
                return np1Ids != null && i >= 0 && i < np1Ids.Length ? np1Ids[i] : null;
            }

            bool DrawNabelP1Body(Vector2 at)
            {
                if (A.sim == null || !A.sim.NabelPhase1Active)
                {
                    return false;
                }

                LoadNabelP1Body();

                if (np1Ids == null)
                {
                    return false;
                }

                var w = A.sim.NabelP1Wx;

                if (w != null && w.Length > RaidSimulation.SmHidden && w[RaidSimulation.SmHidden] != 0)
                {
                    return true; // 혹한의 회랑 teleports: the body is gone
                }

                int facing = A.sim.NabelBossFacing < 0 ? -1 : 1;
                at.y -= A.sim.NabelBossZ;
                var tint = A.BossContactTint();

                if (A.sim.Boss.StaggerTime > 0)
                {
                    return A.DrawEffect("np1_neutralize", A.sim.Elapsed, at, 1f, facing, tint, true);
                }

                int clip = A.sim.NabelBodyClip;
                float ageMs = (A.PresentationVisualTick - A.sim.NabelBodyClipTick) * 1000f / 60f;

                if (clip == RaidSimulation.P1BodyGroggy && A.sim.NabelVulnerableUntilTick > A.PresentationVisualTick)
                {
                    // GROGGY 0 etc_59 (1700 ms) -> GROGGY 1 etc_60 (480 ms loop) -> GROGGY 2 etc_61 (2960 ms) ending with the groggy (reading: the
                    //  source switches on o:groggy_max_time; the server's groggy is NabelVulnerableUntilTick)
                    float left = (A.sim.NabelVulnerableUntilTick - A.PresentationVisualTick) * 1000f / 60f;

                    if (ageMs < 1700f)
                    {
                        return A.DrawEffect("np1_e59", ageMs / 1000f, at, 1f, facing, tint, false);
                    }

                    if (left > 2960f)
                    {
                        return A.DrawEffect("np1_e60", (ageMs - 1700f) / 1000f, at, 1f, facing, tint, true);
                    }

                    return A.DrawEffect("np1_e61", (2960f - left) / 1000f, at, 1f, facing, tint, false);
                }

                string id = Np1Id(clip);
                BkEffect e;

                if (id != null && ageMs >= 0 && A.fx.TryGetValue(id, out e))
                {
                    float ms = RaidSimulation.NabelP1BodyAgeMs(clip, ageMs);

                    if (e.loop || ms < EffectLength(e) * 1000f)
                    {
                        return A.DrawEffect(id, ms / 1000f, at, 1f, facing, tint, e.loop);
                    }
                }

                return A.DrawEffect("np1_stay", A.sim.Elapsed, at, 1f, facing, tint, true); // stay.act between actions
            }
        }
    }
}
