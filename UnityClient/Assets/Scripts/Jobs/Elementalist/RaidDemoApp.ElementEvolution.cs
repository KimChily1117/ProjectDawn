using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        const string MageObjectArt = "@source/passiveobject/character/mage/animation/";
        static readonly string[] crystalRuneArt = { "fire", "ice", "dark", "light" };
        static readonly string[] crystalGrowArt ={
            "crystalofovermind/crystalofovermind_grow01_loop.ani","crystalofovermind/crystalofovermind_grow02_loop.ani",
            "crystalofovermind/crystalofovermind_grow03_loop.ani","crystalofovermind/crystalofovermind_grow04_loop.ani"};

        static bool CustomElementObject(int index, int choice) =>
            choice > 0 && (index == 34 || index == 307 || choice == 2 && (index == 27 || index == 55 || index == 58 || index == 59));

        // The job atlas stores the layer's authored scale (Quake's ordinary circle is 0.9, for example).
        // Zone dimensions already include charge, set, party and evolution modifiers. Apply their relative
        // change once to the layer, including when the object exists before the end of a charged cast.
        static float ElementTrackScale(PlayerState p, SkillDef def, AttackZone z, JobFxObject item)
        {
            if (z == null || def.OwnerJob != CharacterJob.FemaleElementalist || item.hitIndex < 0)
            {
                return 1f;
            }

            var pattern = SkillBook.For(p, (SkillId)z.Skill);
            int index = z.HitIndex;

            if (index < 0 || index >= pattern.Hits.Length || pattern.Hits[index].Half.x <= 0f)
            {
                return 1f;
            }

            return z.HalfSize.x / pattern.Hits[index].Half.x;
        }

        // ---- 2026-12-10 round 5 (Research/newjob-vp-engine-fx-20261210/SPEC.md section 9) ---------------------------------------------
        //  crystal when a spell is absorbed, <Element>_Loop_00 (1200 ms loop) when the Start effect ends, all four removed when the
        //  explosion object is created (zone age -0.20 s). The absorb moment = the frame the sim sets the bit of AttackZone.ElementRuneMask;
        //  a crystal first seen with the bit already set shows the loop at once.
        const float CrystalRuneStartSeconds = .30f, CrystalRuneLoopSeconds = 1.20f;
        readonly Dictionary<int, int> crystalRuneSeen = new Dictionary<int, int>();
        readonly Dictionary<(int zone, int element), float> crystalRuneSince = new Dictionary<(int, int), float>();
        RaidSimulation crystalRuneSim;

        void DrawCrystalRunes(AttackZone z, float age, System.Action<string, float, float, float, float, float> art)
        {
            if (crystalRuneSim != sim || crystalRuneSeen.Count > 64)
            {
                crystalRuneSim = sim;
                crystalRuneSeen.Clear();
                crystalRuneSince.Clear();
            }

            int before;
            bool known = crystalRuneSeen.TryGetValue(z.Id, out before);
            crystalRuneSeen[z.Id] = z.ElementRuneMask;

            for (int k = 0; k < crystalRuneArt.Length; k++)
            {
                if ((z.ElementRuneMask & (1 << k)) == 0)
                {
                    continue;
                }

                float since;

                if (!crystalRuneSince.TryGetValue((z.Id, k), out since) || since > sim.Elapsed)
                {
                    crystalRuneSince[(z.Id, k)] = since = known && (before & (1 << k)) == 0 ? sim.Elapsed : sim.Elapsed - CrystalRuneStartSeconds;
                }

                if (age >= -.20f)
                {
                    continue; // the explosion object destroys the rune handles
                }

                float t = sim.Elapsed - since;
                string name = "@elementalist_307/elementalist_307_vp2_rune_" + crystalRuneArt[k];

                if (t < CrystalRuneStartSeconds)
                {
                    art(name + "_start", t, CrystalRuneStartSeconds, 1f, 0f, 0f);
                }
                else
                {
                    art(name + "_loop", (t - CrystalRuneStartSeconds) % CrystalRuneLoopSeconds, CrystalRuneLoopSeconds, 1f, 0f, 0f);
                }
            }
        }

        // zoneScatter (Halloween Buster VP2 lanterns 1427c9340, Thunder Calling VP2 strikes 143e06c20): the zone object exists from
        //  zone hit 0 - leadMs; its timer 140149400(tickMs, ticks, 1, 1) fires at once and then every tickMs, `ticks` times, each time making
        //  perTick units at a random point of the disc (141fb6780: P(r = k) = k / (T[R] + 1), angle rand % 360, x = cos x r, y = sin x r x 0.29).
        //  The engine rand is not reproducible between clients: a hash of (owner, action sequence, unit) stands in for it, every row of one
        //  skill reads the same stream so the lantern, its particles and its explosion agree.
        sealed class ElementScatter
        {
            public JobFxObject item;
            public int owner, sequence, room, facing, skill, fired;
            public float birth, scale;
            public Vector2 centre;
        }
        readonly Dictionary<(int, int, int), ElementScatter> elementScatters = new Dictionary<(int, int, int), ElementScatter>();
        readonly List<(int, int, int)> elementScattersGone = new List<(int, int, int)>();

        void StartElementScatter(PlayerState owner, int sequence, SkillDef def, AttackZone zone, JobFxObject item)
        {
            var key = (owner.Id, sequence, item.index);

            if (elementScatters.ContainsKey(key) || item.scatter == null || item.scatter.Length != 4 || item.scatter[0] <= 0 ||
                item.scatter[3] <= 0 || item.scatterScale == null || item.scatterScale.Length != 2 || item.scatterScale[1] <= 0 ||
                item.elementPotential != 0 && zone.RestoredElementPotential != (item.elementPotential == 1))
            {
                return;
            }

            elementScatters[key] = new ElementScatter
            {
                item = item,
                owner = owner.Id,
                sequence = sequence,
                room = zone.RoomId,
                facing = zone.Facing,
                skill = zone.Skill,
                birth = sim.Elapsed - zone.Age - item.firstHitMs * .001f,
                scale = ElementTrackScale(owner, def, zone, item),
                centre = ImportedZonePosition(item, zone)
            };
        }

        void UpdateElementScatters()
        {
            if (elementScatters.Count == 0)
            {
                return;
            }

            elementScattersGone.Clear();

            foreach (var pair in elementScatters)
            {
                var f = pair.Value;
                float t = sim.Elapsed - f.birth;
                int tickMs = f.item.scatter[0], ticks = f.item.scatter[1], perTick = f.item.scatter[2];
                int due = t < 0f ? 0 : Mathf.Min(ticks, 1 + Mathf.FloorToInt(t * 1000f / tickMs));

                while (f.fired < due)
                {
                    int k = f.fired++;

                    for (int j = 0; j < perTick && j < 8; j++)
                    {
                        SpawnElementScatter(f, k, j, f.birth + k * tickMs * .001f);
                    }
                }

                if (f.fired >= ticks && t > ticks * tickMs * .001f + 1f)
                {
                    bool live = false;

                    foreach (var z in sim.Zones)
                    {
                        if (z.FromPlayer && z.OwnerId == f.owner && z.SourceAction == f.sequence && z.Skill == f.skill && z.HitIndex == 0)
                        {
                            live = true;
                            break;
                        }
                    }

                    if (!live)
                    {
                        elementScattersGone.Add(pair.Key);
                    }
                }
            }

            foreach (var key in elementScattersGone)
            {
                elementScatters.Remove(key);
            }
        }

        void SpawnElementScatter(ElementScatter f, int k, int j, float at)
        {
            var it = f.item;
            uint s = ImportedHash((uint)(f.owner + 1) * 73856093u ^ (uint)f.sequence * 19349663u ^ (uint)(k * 8 + j + 1) * 83492791u);

            if (s == 0)
            {
                s = 1u;
            }

            int Next(int mod)
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                return (int)(s % (uint)Mathf.Max(1, mod));
            }

            // 141fb6780 (N 1 path): r from the triangular table, whole-degree angle
            int radius = it.scatter[3], u = Next(radius * (radius + 1) / 2 + 1), r = 0;

            while (r < radius && r * (r + 1) / 2 < u)
            {
                r++;
            }

            float angle = Next(360) * Mathf.Deg2Rad;
            int dx = (int)(Mathf.Cos(angle) * r), dy = (int)(Mathf.Sin(angle) * r * 29f * .01f);
            bool lantern = it.scatterFall != null && it.scatterFall.Length == 5 && it.scatterFall[0] > 0;
            int fallX = 0, fallZ = 0, variant, facing;

            if (lantern)
            { // 1427c9340: start x = target -+ (xMin + rand % xRange) on the outer side, start z = zMin + rand % zRange, motion rand % 3
                fallX = it.scatterFall[1] + Next(it.scatterFall[2]);
                fallZ = it.scatterFall[3] + Next(it.scatterFall[4]);
                variant = Next(3);
                facing = dx < 0 ? 1 : -1;
            }
            else
            { // 143e06c20: y = object y + rand % range - minus (the disc y is dropped), direction flipped by rand & 1, A / B by rand & 1
                if (it.scatterY != null && it.scatterY.Length == 2)
                {
                    dy = Next(it.scatterY[0]) - it.scatterY[1];
                }

                facing = Next(2) == 1 ? -f.facing : f.facing;
                variant = Next(2);
            }

            float unit = (it.scatterScale[0] + Next(it.scatterScale[1])) * .01f;
            // map px -> world: map y grows toward the camera, world y away from it
            var target = f.centre + new Vector2(dx * RaidPcSkills.HitScale / RaidPcSkills.PxX, -dy * RaidPcSkills.HitScale / RaidPcSkills.PxY);
            float fallMs = lantern ? it.scatterFall[0] : 0f;

            void Add(int slot, float started, Vector2 where, float scale, float height, System.Action<ImportedObjectTrack> more)
            {
                var id = (f.owner, f.sequence, it.index, 2000 + (k * 8 + j) * 8 + slot);

                if (importedObjectTracks.ContainsKey(id))
                {
                    return;
                }

                var track = new ImportedObjectTrack
                {
                    source = it,
                    job = CharacterJob.FemaleElementalist,
                    room = f.room,
                    facing = facing,
                    owner = f.owner,
                    sequence = f.sequence,
                    zoneId = -1,
                    at = where,
                    started = started,
                    rate = 1f,
                    scale = it.scale * scale,
                    offsetScale = 1f,
                    airHeight = height
                };
                more?.Invoke(track);
                importedObjectTracks.Add(id, track);
            }

            if (it.scatterRole == "lanternBody")
            {
                if (variant == it.pickIndex)
                {
                    Add(0, at, target, unit * f.scale, 0f, track =>
                    {
                        track.lifeMs = fallMs;
                        track.loopMs = it.duration;
                        track.fallMs = fallMs;
                        track.fallPx = new Vector2(fallX, fallZ);
                    });
                }
            }
            else if (it.scatterRole == "lanternParticle")
            { // particle timer (every ms, -1, 0, 1): at 0, every, 2 x every .. while the lantern flies; made where the lantern is then
                float fallDeg = Mathf.Atan2(fallZ, fallX * facing) * Mathf.Rad2Deg;

                for (int q = 0; q < 8 && it.scatterEveryMs > 0 && q * it.scatterEveryMs < fallMs && it.scatterPartScale != null &&
                    it.scatterPartScale.Length == 2; q++)
                {
                    float left = 1f - q * it.scatterEveryMs / fallMs, part = (it.scatterPartScale[0] + Next(it.scatterPartScale[1])) * .01f;
                    Add(q, at + q * it.scatterEveryMs * .001f,
                        target + new Vector2(-facing * fallX * left * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f), part, fallZ * left,
                        track => track.aimDeg = facing > 0 ? fallDeg : fallDeg - 180f);
                }
            }
            else if (it.scatterRole == "lanternExplosion")
            {
                Add(0, at + fallMs * .001f, target, unit * f.scale, 0f, null);
            }
            else if (it.scatterRole == "bolt" && variant == it.pickIndex)
            {
                Add(0, at, target, unit * f.scale, 0f, null);
            }
        }

        void DrawElementEvolutionObjects(bool cover)
        {
            foreach (var z in sim.Zones)
            {
                if (!z.FromPlayer || z.RoomId != ViewedRoom || z.Skill < SkillBook.LegacySkillCount ||
                    z.OwnerId < 0 || z.OwnerId >= sim.Players.Count)
                {
                    continue;
                }

                var owner = sim.Players[z.OwnerId];

                if (owner.Job != CharacterJob.FemaleElementalist)
                {
                    continue;
                }

                var def = SkillBook.For(owner, (SkillId)z.Skill);
                int n = def.SourceListIndex;

                if (n != 113 && n != 307 && !(n == 111 && z.ElementEvolution == 1) && !CustomElementObject(n, z.ElementEvolution))
                {
                    continue;
                }

                bool ground = n == 113 || n == 111;

                if (cover == ground)
                {
                    continue;
                }

                int hit = z.HitIndex;
                float scale = hit >= 0 && hit < def.Hits.Length && def.Hits[hit].Half.x > 0 ? z.HalfSize.x / def.Hits[hit].Half.x : 1f;
                var foot = ScreenPoint(z.Center);
                var tint = new Color(1, 1, 1, ImportedPartyEffectAlpha(z.OwnerId));

                void Art(string motion, float age, float length, float size = 1f, float x = 0f, float y = 0f)
                {
                    if (age < 0 || age >= length)
                    {
                        return;
                    }

                    DrawImportedLayers(owner.Job, motion.StartsWith("@") ? motion : MageObjectArt + motion, age, foot + new Vector2(x, y),
                                            1.15f * scale * size, z.Facing, tint, true);
                }

                float age = z.Age;

                if (n == 111)
                {
                    if (hit == 0)
                    {
                        Art("elementalcurtain/elementalcurtain_groundcircle.ani", age, z.ActiveTime);
                    }
                }
                else if (n == 113)
                {
                    // MagicCircle.ani precedes the crack by 400 ms in CNElementalQuake. The native object uses 0.9..1.08 scale.
                    if (hit == 0)
                    {
                        Art("elementalquake/magiccircle.ani", age + .4f, .4f, .9f);
                    }
                }
                // n == 27 / n == 55 choice 2 (Halloween Buster VP2 lanterns, Thunder Calling VP2 strikes): the engine's own zoneScatter
                //  tracks (StartElementScatter below); the base tracks stay hidden through CustomElementObject
                else if (n == 34 && z.ElementEvolution == 1)
                {
                    int mask = RaidSimulation.GateElementMask(z);
                    string element = mask == 1 ? "red" : mask == 2 ? "blue" : mask == 4 ? "purple" : "yellow";
                    string prefix = "thegate/talisman/magiccircle" + element + "/";
                    Art(prefix + "magiccircle" + element + "_01.ani", age + .28f, .40f);
                    Art(prefix + "explosion" + element + (element == "purple" ? "_05.ani" : "_04.ani"), age, 1.3f);
                }
                else if (n == 34)
                {
                    // 2026-12-11 (user: "더 게이트 더 위에서 나와야"): VP2 얼티밋 게이트 = one TheGateVP.obj made at (static[32] 350, 0,
                    //  switches its motion Start -> Loop -> End (never moves it), so all three ANIs stand at that height. Was -370 px for
                    //  Start and -100 px for Loop / End. Map px (x 1.15 like the 350 px offset of the zone), projected by ScreenAt.
                    float lift = ScreenAt(z.Center, RaidSimulation.GateVpHeightPx * RaidPcSkills.HitScale).y - foot.y;

                    if (hit == 0)
                    {
                        Art("thegate/vp/thegatevpstart_00.ani", age + .28f, .28f, 1, 0, lift);
                    }

                    if (hit == 0)
                    {
                        Art("thegate/vp/thegatevploop_00.ani", age, 1.8f, 1, 0, lift);
                    }

                    if (hit == def.Hits.Length - 1)
                    {
                        Art("thegate/vp/thegatevpend_00.ani", age + .0f - z.ActiveTime, 1.04f, 1, 0, lift);
                    }
                }
                else if (n == 58)
                {
                    if (hit == 0)
                    {
                        Art("nighthollow/vp/vpblackholestart_05.ani", age, .30f);
                        Art("nighthollow/vp/vpblackholehold_06.ani", age - .30f, .48f);
                    }
                    else
                    {
                        Art("nighthollow/vp/vpblackholeboom_00.ani", age + .24f, 1.60f);
                    }
                }
                else if (n == 59)
                {
                    string prefix = z.RestoredElementPotential ? "elementalpotential/icearea/vp/vpicefield" : "icefield/vp/vpicefield";
                    Art(prefix + (hit == 0 ? (z.RestoredElementPotential ? "fronticep_03.ani" : "frontice_02.ani") :
                        (z.RestoredElementPotential
                            ? "explosionfrontp_03.ani"
                            : "explosionfront_02.ani")), age + (hit == 0 ? .06f : 0), hit == 0 ? .96f : 1.26f);
                }
                else if (n == 307)
                {
                    float since = age + (z.ElementEvolution == 1 ? 1.30f : 3.25f);

                    if (since >= 0 && age < -.20f)
                    {
                        int stage = z.ElementEvolution == 1 || since >= 1.95f ? 3 : since >= 1.25f ? 2 : since >= .60f ? 1 : 0;
                        Art(crystalGrowArt[stage], since % (stage == 3 ? 1.60f : 1.20f), 1.61f);
                    }

                    if (z.ElementEvolution == 0)
                    {
                        continue; // the other base object layers already carry the finish
                    }

                    if (z.ElementEvolution == 1)
                    {
                        Art("@elementalist_307", age + .20f, 1.58f);
                    }
                    else
                    {
                        Art("crystalofovermind/vp/crystalofovermind_finish_front_00.ani", age + .20f, 1.58f);
                        DrawCrystalRunes(z, age, Art);

                        for (int k = 0; k < crystalRuneArt.Length; k++)
                        {
                            if ((z.ElementRuneMask & (1 << k)) != 0)
                            {
                                Art("crystalofovermind/vp/" + crystalRuneArt[k] + "_finish_00.ani", age, .38f);
                            }
                        }
                    }
                }
            }
        }
    }
}
