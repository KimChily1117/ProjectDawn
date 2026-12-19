using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            bool bakalPatternsLoaded;

            internal void LoadBakalPatterns()
            {
                if (bakalPatternsLoaded)
                {
                    return;
                }

                bakalPatternsLoaded = true;
                var text = Resources.Load<TextAsset>("BakalPatterns/manifest");

                if (text != null)
                {
                    foreach (var effect in JsonUtility.FromJson<OriginalWorldDocument>(text.text).effects)
                    {
                        A.fx[effect.id] = effect;
                        A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                    }
                }
            }

            void PatternBody(string key, float progress, Vector2 foot, int facing)
            {
                BkEffect effect;

                if (!A.fx.TryGetValue("bakal_pattern_" + key, out effect))
                {
                    return;
                }

                int frame = Mathf.Clamp(Mathf.FloorToInt(progress * effect.frameCount), 0, effect.frameCount - 1);
                var sheet = A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                int row;
                var matrix = GUI.matrix;

                if (facing < 0)
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), foot);
                }

                if (sheet.ByFrame.TryGetValue(frame, out row))
                {
                    DrawRow(
                        sheet,
                        row,
                        foot,
                        effect.anchor[0],
                        effect.anchor[1],
                        A.sim.Boss.Phase == 2 ? 1.32f : 1.508f,
                        A.BossContactTint());
                }

                GUI.matrix = matrix;
            }

            bool DrawBakalPatternBody(Vector2 foot)
            {
                LoadBakalPatterns();
                string phase = A.sim.Boss.Phase == 2 ? "p2_" : "p1_";
                var flight = A.sim.Zones.Find(z => z.Tag == DawnPatternRules.Flight && z.Age >= 0);

                if (flight != null)
                {
                    if (flight.Age < .3f)
                    {
                        PatternBody(
                            A.sim.Boss.Phase == 2 ? "p2_takeoff" : "p1_cast",
                            flight.Age / .3f,
                            foot - new Vector2(0, flight.Age * 700),
                            flight.Facing);
                        return true;
                    }

                    if (A.sim.BossAirborne)
                    {
                        return true;
                    }

                    if (flight.Age < DawnPatternRules.FlightSeconds + .9f)
                    {
                        float progress = (flight.Age - DawnPatternRules.FlightSeconds) / .9f;
                        PatternBody(
                            A.sim.Boss.Phase == 2 ? "p2_landing" : "p1_strike",
                            progress,
                            foot - new Vector2(0, Mathf.Pow(1 - progress, 2) * 360),
                            flight.Facing);
                        return true;
                    }
                }

                var charge = A.sim.Zones.Find(z => z.Tag == "BossCharge" && z.Age >= 0 && z.Age < z.Telegraph + z.ActiveTime + z.Recovery);

                if (charge != null)
                {
                    int facing = Mathf.Abs(charge.Velocity.x) > .01f ? (charge.Velocity.x > 0 ? 1 : -1) : A.bossFacing;
                    A.bossFacing = facing;

                    if (charge.Age < charge.Telegraph)
                    {
                        PatternBody(phase + "cast", charge.Age / charge.Telegraph, foot, facing);
                    }
                    else if (charge.Age < charge.Telegraph + charge.ActiveTime)
                    {
                        PatternBody(phase + "charge", Mathf.Repeat((charge.Age - charge.Telegraph) * 3, 1), foot, facing);
                    }
                    else
                    {
                        PatternBody(
                            phase + "cast",
                            1 - (charge.Age - charge.Telegraph - charge.ActiveTime) / charge.Recovery,
                            foot,
                            facing);
                    }

                    return true;
                }

                var front = A.sim.Zones.Find(z => z.Tag == DawnPatternRules.FrontStrike && z.Age >= 0);

                if (front == null)
                {
                    return false;
                }

                A.bossFacing = front.Facing;
                // Contact anchor chosen by frame inspection; shared telegraph is the damage boundary.
                float contact = A.sim.Boss.Phase == 2 ? 7f / 12f : 10f / 19f;
                float pose = front.Age < front.Telegraph ? contact * Mathf.Clamp01(front.Age / front.Telegraph) :
                    Mathf.Lerp(contact, 1, Mathf.Clamp01((front.Age - front.Telegraph) / (front.ActiveTime + front.Recovery)));
                PatternBody(phase + (A.sim.Boss.Phase == 2 ? "breath" : "strike"), pose, foot, front.Facing);
                return true;
            }

            bool DrawBakalPatternEffect(AttackZone zone)
            {
                if (zone.Tag == DawnPatternRules.Flight)
                {
                    return true;
                }

                if (zone.Tag != DawnPatternRules.FrontStrike && zone.Tag != DawnPatternRules.FlameBreath)
                {
                    return false;
                }

                if (zone.Age < zone.Telegraph || zone.Age > zone.Telegraph + zone.ActiveTime + zone.Recovery)
                {
                    return true;
                }

                LoadBakalPatterns();
                float age = zone.Age - zone.Telegraph;
                float alpha = Mathf.Clamp01(1 - Mathf.Max(0, age - zone.ActiveTime) / Mathf.Max(.01f, zone.Recovery));

                if (zone.Tag == DawnPatternRules.FrontStrike)
                {
                    LoadBakalOriginal();

                    if (bakalOriginalOk)
                    {
                        return true; // 2026-11-30: drawn by Head_1 / Normal_1 layers (RaidDemoApp.BakalOriginal.cs)
                    }

                    A.OriginalWorld(
                        "bakal_pattern_blast",
                        A.ScreenPoint(zone.Center),
                        .6f,
                        age,
                        WithAlpha(Color.white, alpha),
                        false,
                        zone.ActiveTime + zone.Recovery);
                    return true;
                }

                // Ground footprint stays visible; the original flame pillars occupy this exact lane.
                for (int i = -4; i <= 4; i++)
                {
                    var at = A.ScreenPoint(zone.Center + new Vector2(i * 2f, 0));
                    A.OriginalWorld(
                        "bakal_pattern_flame_pillar",
                        at,
                        .42f,
                        age,
                        WithAlpha(Color.white, alpha),
                        false,
                        zone.ActiveTime + zone.Recovery);
                }

                return true;
            }

            internal void DrawBakalFlightHint()
            {
                // phase 4.9 follow-up 5: the self-made flight hint line is removed (no original string); kept as a hook for RaidDemoApp.cs
            }
        }
    }
}
