using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        const string DarkObjectRoot = "@source/passiveobject/character/swordman/animation/";

        void ReadDarkEvolutionTracks()
        {
            int next = jobFx.objects.Length;

            void Bind(
                string key,
                int choice,
                int hit,
                string path,
                int lead = 0,
                bool cover = true,
                float size = 1f,
                string projection = null)
            {
                string motion = DarkObjectRoot + path + ".ani";

                if (!importedStacks.TryGetValue("darktemplar/" + motion, out var stack))
                {
                    Debug.LogError("Missing Dark Templar evolution animation " + motion);
                    return;
                }

                var item = new JobFxObject
                {
                    key = key,
                    track = motion,
                    trigger = "zone",
                    motion = motion,
                    hitIndex = hit,
                    index = next++,
                    duration = stack.duration,
                    firstHitMs = lead,
                    rate = 1f,
                    scale = size,
                    cover = cover,
                    atZoneCenter = true,
                    perZone = true,
                    projection = projection,
                    darkEvolution = choice
                };
                var binding = (key, hit);

                if (!importedObjects.TryGetValue(binding, out var tracks))
                {
                    importedObjects[binding] = tracks = new List<JobFxObject>();
                }

                tracks.Add(item);
            }

            Bind("darktemplar_43", 2, 0, "atdarkcohesion/vp2/darkcohesionvpexplosionfrontb_00");
            // 2026-12-10: Black Mirror VP2 object body (VPStartFront_00 / VPExplosionFront_06) and Dark Split VP1 Front_06 are the engine's
            //  own tracks now (original-effects.json darktemplar_69_vp2_body_start / _body_explosion at 360 / 660 ms, darktemplar_70_vp1_front
            //  at 0 ms; Research/newjob-vp-engine-fx-20261210/SPEC.md 2.2 / 2.3)
            Bind("darktemplar_71", 1, 2, "atdarkcruel/vp1slash/atdarkcruelvpeffectfront_08", 120);
            Bind("darktemplar_71", 1, 2, "atdarkcruel/vp1slash/atdarkcruelvphitfront_13");
            Bind("darktemplar_71", 2, 2, "atdarkcruel/vp2slash/atdarkcruelvp2attack_11");
            Bind("darktemplar_78", 1, 0, "atimmolation/vp1/immolationvp1startbottom_00", 120, false);
            Bind("darktemplar_78", 1, 0, "atimmolation/vp1/immolationvp1start_02", 120);
            Bind("darktemplar_78", 1, 3, "atimmolation/vp1/immolationvp1attack_body");

            for (int n = 0; n < 4; n++)
            {
                Bind("darktemplar_105", 2, n, n == 3 ? "atjihad/vp/vpjihadcrackb_11" : "atjihad/vp/vpjihadcracka_00", 0, n == 3);
            }

            // 2026-12-10: barrels 1..4 (this laser scaled down at hits 6 / 12 / 18 / 24) were stand-ins for the four VP1 small cannons; the
            //  engine's own atdeusexray/vp/atdeusexrayvplaser_00 tracks draw them now (original-effects.json darktemplar_106_vp1_laser0..3,
            //  Research/newjob-vp-engine-fx-20261210/SPEC.md 2.1)
            Bind("darktemplar_106", 1, 0, "atdeusexray/atdeusexraylaserattack_00", 0, true, 1f, "darkRayMuzzle");
        }

        static bool DarkEvolutionTrack(PlayerState owner, SkillDef def, AttackZone zone, JobFxObject item)
        {
            int v = RaidVpEffects.Choice(owner, def.Id);

            if (item.darkEvolution != 0)
            {
                return v == item.darkEvolution && (zone == null || zone.RestoredDarkMode != 3);
            }

            if (v == 0)
            {
                return true;
            }

            switch (def.SourceListIndex)
            {
                case 69:
                    return v != 2 || zone == null;
                case 70:
                    return v != 1 || (zone != null ? zone.HitIndex == 0 : item.track == "darktemplar_70_starta_bottom");
                case 71:
                    return v != 1
                        || (zone != null ? zone.HitIndex == 0 : item.track == "darktemplar_71_eng_atdarkcruelfirstattackbottom_00");
                case 77:
                    return v != 2 || zone != null;
                case 78:
                    return v != 1;
                case 105:
                    return v != 2;
                case 106:
                    return v != 1 || zone == null;
                default:
                    return true;
            }
        }

        static bool DarkEvolutionBody(PlayerState p, SkillDef def)
        {
            if (def.OwnerJob != CharacterJob.FemaleDarkTemplar)
            {
                return false;
            }

            int v = RaidVpEffects.Choice(p, def.Id);
            return v != 0 && (def.SourceListIndex == 69 && v == 2 || def.SourceListIndex == 70 && v == 1 ||
                def.SourceListIndex == 71 && v == 1 || def.SourceListIndex == 78 && v == 1 ||
                def.SourceListIndex == 105 || def.SourceListIndex == 106 && v == 1);
        }
    }
}
