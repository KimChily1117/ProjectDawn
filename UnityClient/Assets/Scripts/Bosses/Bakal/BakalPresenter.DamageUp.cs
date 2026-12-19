using ProjectDawn.View;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-03 Bakal break window (RaidBalance.BakalBreakRule; user: "딜 증가(패턴 파훼 성공 그로기), 무력화 때 생기는 파티클 이펙트 사용"):
    //  while sim.BakalBreakWindow is on, the boss emits the original damage-up particle
    //  Common/CommonEffect/Particle/status_effect/amplificationDamage.ptl (Research/bakal-balance-20261203/FINDINGS.md):
    //   [creation pos] 320 280 80 / [create area size] 40 40 40 -> a 40 map px box around the body, 80 map px above the ground;
    //   [creation frequency] 4 (unit 미확인: read as 60 fps frames = one particle every 66.7 ms); [life time] 800; [transparent value] 100 40;
    //   [gravity] 150 (sign 미확인: drawn rising, 150 map px/s^2); object amplificationDamage.ani = DamageUp.img #0 (Resources/BakalDragons/
    //   damage_up.png, canvas offset 7 2), IMAGE POS -20 -20, RATE 0.1x0.2 (300 ms) -> 0.8x0.8 (400 ms) -> 0.3x0.4 (300 ms), INTERPOLATION,
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            struct DamageUpParticle
            {
                public Vector2 World;
                public float Z, Born;
            }
            readonly List<DamageUpParticle> damageUp = new List<DamageUpParticle>();
            Texture2D damageUpTexture;
            bool damageUpLoaded;
            float damageUpNextEmit;
            System.Random damageUpRandom = new System.Random(7);
            const float DamageUpEvery = 4f / 60f, DamageUpLife = .8f, DamageUpGravity = 150f, DamageUpZ = 80f, DamageUpBox = 40f;
            static readonly float[] DamageUpMs = { 300, 400, 300 };
            static readonly Vector2[] DamageUpRate = { new Vector2(.1f, .2f), new Vector2(.8f, .8f), new Vector2(.3f, .4f) };

            bool DamageUpVisible => A.sim != null && A.sim.BakalBreakWindow && (A.sim.InDragonBossRoom || A.sim.BakalBossHere && !A.sim.BakalMainHidden && A.ViewedRoom == A.sim.BossRoomId)
             && A.sim.Boss.Hp > 0 && RaidBalance.BakalBreakRule;

            void DrawBakalDamageUp()
            {
                if (Event.current.type != EventType.Repaint)
                {
                    return;
                }

                float now = Time.unscaledTime;

                if (DamageUpVisible)
                {
                    if (damageUpNextEmit < now - .5f)
                    {
                        damageUpNextEmit = now;
                    }

                    while (damageUpNextEmit <= now)
                    {
                        float rx = (float)(damageUpRandom.NextDouble() - .5) * DamageUpBox,
                            ry = (float)(damageUpRandom.NextDouble() - .5) * DamageUpBox,
                            rz = (float)(damageUpRandom.NextDouble() - .5) * DamageUpBox;
                        damageUp.Add(new DamageUpParticle
                        {
                            World = A.sim.Boss.Position + new Vector2(rx / 56f, ry / 32f),
                            Z = DamageUpZ + rz,
                            Born = damageUpNextEmit
                        });
                        damageUpNextEmit += DamageUpEvery;
                    }
                }

                damageUp.RemoveAll(q => now - q.Born >= DamageUpLife);

                if (damageUp.Count == 0)
                {
                    return;
                }

                if (!damageUpLoaded)
                {
                    damageUpLoaded = true;
                    damageUpTexture = DnfRaidDemo.RaidDemoApp.LoadContentTexture("BakalDragons/damage_up");
                }

                if (damageUpTexture == null)
                {
                    return;
                }

                if (A.museAlphaAdditive == null)
                {
                    var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                    if (shader != null)
                    {
                        A.museAlphaAdditive = new Material(shader);
                    }
                }

                if (A.museAlphaAdditive == null)
                {
                    return;
                }

                foreach (var q in damageUp)
                {
                    float age = now - q.Born, ms = age * 1000f;
                    int f = 0;

                    while (f < 2 && ms >= DamageUpMs[f])
                    {
                        ms -= DamageUpMs[f];
                        f++;
                    }

                    Vector2 rate = f < 2 ? Vector2.Lerp(DamageUpRate[f], DamageUpRate[f + 1], ms / DamageUpMs[f]) : DamageUpRate[2];
                    float alpha = Mathf.Lerp(1f, .4f, age / DamageUpLife) * drawAlphaScale;
                    Vector2 at = A.ScreenAt(q.World, q.Z + .5f * DamageUpGravity * age * age);
                    // IMAGE POS -20 -20 + canvas offset (7, 2) is the sprite's top-left at RATE 1; IMAGE RATE scales about the ANI origin
                    var rect = new Rect(
                        at.x + (-20 + 7) * rate.x,
                        at.y + (-20 + 2) * rate.y * A.MapFitY,
                        damageUpTexture.width * rate.x,
                        damageUpTexture.height * rate.y * A.MapFitY);
                    WorldDraw.DrawTexture(
                        rect,
                        damageUpTexture,
                        new Rect(0, 0, 1, 1),
                        0,
                        0,
                        0,
                        0,
                        new Color(1, 1, 1, alpha),
                        A.museAlphaAdditive);
                }
            }
        }
    }
}
