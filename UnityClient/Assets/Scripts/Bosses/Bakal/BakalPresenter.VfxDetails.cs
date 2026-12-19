using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            bool bakalVfxDetailsLoaded;

            void LoadBakalVfxDetails()
            {
                if (bakalVfxDetailsLoaded)
                {
                    return;
                }

                bakalVfxDetailsLoaded = true;
                var text = Resources.Load<TextAsset>("BakalVfxDetails/manifest");

                if (text == null)
                {
                    return;
                }

                foreach (var effect in JsonUtility.FromJson<OriginalWorldDocument>(text.text).effects)
                {
                    A.fx[effect.id] = effect;
                    A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                }
            }

            // Visual attachment is reconstructed. The approved zone age is the sole playback clock;
            // no hit time, authority, selection or collision geometry is changed here.
            bool DrawBakalVfxDetails(AttackZone zone)
            {
                if (A.sim.IsNabel || zone.FromPlayer || zone.RoomId != A.ViewedRoom || zone.Age < 0)
                {
                    return false;
                }

                bool front = zone.Tag == DawnPatternRules.FrontStrike, charge = zone.Tag == "BossCharge";

                if (!front && !charge)
                {
                    return false;
                }

                LoadBakalOriginal();

                if (bakalOriginalOk)
                {
                    return true; // 2026-11-30: the original action's own SUB ANI / ALS layers replace these placed sprites (RaidDemoApp.BakalOriginal.cs)
                }

                LoadBakalVfxDetails();

                if (!A.fx.ContainsKey("bakal_detail_bakalpunch"))
                {
                    return false;
                }

                float age = zone.Age - zone.Telegraph;

                if (age > zone.ActiveTime + zone.Recovery)
                {
                    return true;
                }

                int facing = charge ? (zone.Velocity.x < 0 ? -1 : 1) : zone.Facing;

                if (age < 0)
                {
                    // Moderate cast glow leaves the red ground footprint readable.
                    A.DrawEffect(
                        "bakal_detail_bakalpunchcasting",
                        zone.Age,
                        A.ScreenAt(charge ? zone.Offset : A.sim.Boss.Position, 65),
                        .55f,
                        facing,
                        new Color(1, 1, 1, .7f),
                        false,
                        Mathf.Max(.01f, zone.Telegraph));
                }
                else if (front)
                {
                    string id = A.sim.Boss.Phase == 2 ? "breathshoot" : "bakalpunch";
                    A.DrawEffect(
                        "bakal_detail_" + id,
                        age,
                        A.ScreenPoint(zone.Center),
                        A.sim.Boss.Phase == 2 ? 2.2f : 1.2f,
                        facing,
                        Color.white,
                        false,
                        Mathf.Max(.01f, zone.ActiveTime + zone.Recovery));
                }
                else if (age < zone.ActiveTime)
                {
                    A.DrawEffect(
                        "bakal_detail_dusta",
                        age,
                        A.ScreenPoint(zone.Center) - new Vector2(facing * 50, 0),
                        .65f,
                        facing,
                        new Color(1, 1, 1, .72f),
                        false,
                        Mathf.Max(.01f, zone.ActiveTime));
                }

                return true;
            }
        }
    }
}
