using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v95 예정된 멸망 전조 -- server rules: RaidSimulation.NabelClearSphere.cs. Original resources only:
    //   clearsphere Start / Wait / Activate / Absorb DestroyW_00 (the glass sphere), Effect/BoomDome063_00 (explosion of the guard
    //   circle), Exp/Casting001_00 (absorbed into Nabel), FailEffect/FinishExGravity_Back04 (clearend hits), the casting effect
    //   object of clearstart, and the monster-HP shield bar interface/newstyle/windows/monster_hp/hp_shield/shieldbg.img.
    //  stopexp.act names Exp/BoomRadial016_00.ani, which is not in the data, so a guarded sphere just disappears.
    //  Engine behaviour that is not in the data (assumed): the shield bar covers the share of the given shield that is left and
    //   plays its 30 frames at 15 fps.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            Texture2D nabelShieldBar;

            sealed class CsFx
            {
                public string Id;
                public Vector2 At;
                public float Start, Lift;
            }
            readonly List<CsFx> csFx = new List<CsFx>();
            readonly HashSet<int> csSeen = new HashSet<int>();

            void DrawNabelClearSpheres()
            {
                if (A.sim == null || !A.sim.IsNabel || !A.sim.NabelArenaActive || NabelBanViewing)
                {
                    return;
                }

                A.LoadNabelFire();
                const int N = RaidSimulation.SphereN;
                var o = A.sim.NabelSpheres;
                float now = Time.unscaledTime;

                for (int b = 0; b + N <= o.Count; b += N)
                {
                    int state = (int)o[b + 1];
                    float age = (A.sim.TickIndex - (int)o[b + 2]) / 60f;
                    var at = A.ScreenPoint(NabelArena.ToWorld(o[b + 3], o[b + 4])) - new Vector2(0, o[b + 5]);
                    A.NfDraw(
                        state == 0 ? "nf_sph_start" : state == 3 ? "nf_sph_activate" : state == 4 ? "nf_sph_absorb" : "nf_sph_wait",
                        state == 1 || state == 2 ? A.sim.Elapsed : age,
                        at,
                        1,
                        1,
                        true);
                }

                foreach (var z in A.sim.Zones)
                { // activatewait.act f15: BoomDome063_00 at the sphere (z 130)
                    if (z.FromPlayer
                        || z.Tag == null
                        || z.RoomId != A.ViewedRoom
                        || !z.Tag.EndsWith("Sphere", StringComparison.Ordinal)
                        || !z.Tag.StartsWith("NabelEl", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (z.Age >= z.Telegraph && csSeen.Add(z.Id))
                    {
                        csFx.Add(new CsFx { Id = "nf_sph_boom", At = z.Center, Start = now, Lift = 130 });
                    }
                }

                if (csSeen.Count > 2048)
                {
                    csSeen.Clear();
                }

                csFx.RemoveAll(f => now - f.Start > 2f);

                foreach (var f in csFx)
                {
                    A.NfDraw(f.Id, now - f.Start, A.ScreenAt(f.At, f.Lift), 1, 1, false);
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (e.Kind == "NabelSphereAbsorb" && e.Age < .9f)
                    { // absorb.act f3: Casting001_00 at the sphere and on Nabel (COVER)
                        A.NfDraw("nf_sph_cast", e.Age, A.ScreenAt(e.Position, 150), 1, 1, false);
                        A.NfDraw("nf_sph_cast", e.Age, A.ScreenAt(A.sim.Boss.Position, A.sim.NabelBossZ), 1, 1, false);
                    }

                    if (e.Kind == "NabelClearEndHit" && e.Age < 1.25f)
                    {
                        A.NfDraw("nf_clearend_fx", e.Age, A.ScreenPoint(e.Position), 1, 1, false); // clearend.act frames 10 15 .. 45
                    }
                }
            }

            // The original shield bar over the boss HP bar while the MONSTER SHIELD APPENDAGE is up.
            void DrawNabelShieldBar(Rect rect)
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelShield <= 0)
                {
                    return;
                }

                if (nabelShieldBar == null)
                {
                    nabelShieldBar = DnfRaidDemo.RaidDemoApp.LoadContentTexture("MonsterShield/shieldbg");
                }

                if (nabelShieldBar == null)
                {
                    return;
                }

                float share = Mathf.Clamp01(A.sim.NabelShieldShare);
                int frame = Mathf.FloorToInt(Time.unscaledTime * 15f) % 30;
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(rect.x, rect.y, rect.width * share, rect.height),
                    nabelShieldBar,
                    new Rect(0, 1f - (frame + 1) / 30f, share, 1f / 30f));
            }

            // phase 5i: 21 lines moved to RaidDemoApp.NabelBots.cs
        }
    }
}
