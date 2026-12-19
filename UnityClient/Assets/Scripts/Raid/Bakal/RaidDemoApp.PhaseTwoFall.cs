using UnityEngine;
using ProjectDawn.View;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Presentation-only fall: shared cinematic time, unchanged authoritative positions/rooms.
        // PROJECT RULE: keep the falling party visible. Use each job's existing
        // airborne and landing clips with a continuous vertical offset.
        static RaidMotion.Pose DescentPose(PlayerState player, float elapsed, float landed)
        {
            bool muse = player.Job == CharacterJob.Muse;
            if (landed < 0)
                return new RaidMotion.Pose(muse ? "muse_jump_fall" : "jump_fall", elapsed, true, player.Facing);
            if (landed < .24f)
                return new RaidMotion.Pose(muse ? "muse_jump_land" : "land", landed * .42f, true, player.Facing);
            return new RaidMotion.Pose(muse ? "muse_idle" : "idle", landed - .24f, false, player.Facing);
        }

        static float DropOffset(float progress, float height)
        {
            float t = Mathf.Clamp01(progress);
            return height * (1f - t * t);
        }

        bool HismarDescent(out float elapsed, out float landed)
        {
            elapsed = landed = 0;
            if (!sim.InDragonBossRoom || sim.BakalDragon != DragonRules.Hismar ||
                sim.DragonAction != RaidSimulation.DragonActPhaseShift || sim.DragonSub != HismarP2Rules.SubShift)
                return false;
            float t = DragonSubAge;
            elapsed = t - HismarP2Rules.ShiftMapMs * .001f;
            landed = t - HismarP2Rules.ShiftLandMs * .001f;
            return elapsed >= 0 && landed < .24f;
        }
        const float PlayerFallStart = 6.7f, PlayerFallReveal = 8f, PlayerFallLand = 8.35f;

        // PROJECT RULE: cover the screen once. The camera descends through
        // Bakal's start/middle/end strip or Hismar's own 458 cliff, never a grid.
        Material descentMaterial;

        static Vector4 DescentUv(Sheet sheet, int frame)
        {
            int row = sheet.ByFrame[frame];
            var a = sheet.Rows;
            return new Vector4((a[row + 1] + .5f) / sheet.Width, 1f - (a[row + 2] + a[row + 4] - .5f) / sheet.Height,
                (a[row + 3] - 1f) / sheet.Width, (a[row + 4] - 1f) / sheet.Height);
        }

        void DrawDescent(Texture2D texture, float progress, float opacity, Sheet strip)
        {
            if (Event.current.type != EventType.Repaint || texture == null || opacity <= 0) return;
            if (descentMaterial == null)
            {
                var shader = Resources.Load<Shader>("BakalPhase2/PhaseDescent");
                if (shader == null || !shader.isSupported) return;
                descentMaterial = new Material(shader);
            }
            if (strip != null)
            {
                descentMaterial.SetVector("_Top", DescentUv(strip, 0));
                descentMaterial.SetVector("_Middle", DescentUv(strip, 1));
                descentMaterial.SetVector("_End", DescentUv(strip, 2));
            }
            descentMaterial.SetVector("_Motion", new Vector4(progress, strip == null ? 1 : 0, opacity, 1));
            WorldDraw.DrawTexture(new Rect(0, 0, 1280, 720), texture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, descentMaterial);
        }

        void DrawHismarDropWall(Matrix4x4 view)
        {
            if (!HismarDescent(out var elapsed, out var landed) || landed >= 0) return;
            float u = Mathf.Clamp01(elapsed / ((HismarP2Rules.ShiftLandMs - HismarP2Rules.ShiftMapMs) * .001f));
            var save = GUI.matrix;
            try
            {
                GUI.matrix = view * CinemaCoverMatrix(0);
                DrawDescent(BakalMap("100007458_wide"), u, 1f - Mathf.SmoothStep(0f, 1f, (u - .7f) / .3f), null);
            }
            finally { GUI.matrix = save; }
        }

        void DrawPhaseTwoPlayerFall(float time)
        {
            if (time < PlayerFallStart)
            {
                return;
            }

            if (time < PlayerFallReveal)
            {
                float u = Mathf.Clamp01((time - PlayerFallStart) / (PlayerFallReveal - PlayerFallStart));
                float reveal = Mathf.SmoothStep(0f, 1f, (u - .78f) / .22f);
                if (phaseTwoBattlefield != null && reveal > 0)
                {
                    var r = CentredMapRect(phaseTwoBattlefield);
                    r.y += (1f - reveal) * 370f;
                    WorldDraw.DrawTexture(r, phaseTwoBattlefield);
                }
                if (fx.TryGetValue("p2_fall_background", out var effect))
                {
                    var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                    DrawDescent(sheet.Texture, u, 1f - reveal, sheet);
                }
                Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, 1f - Mathf.Clamp01(u * 9f)));
            }

            foreach (var player in sim.Players)
            {
                if (player.Departed || player.RoomId != ViewedRoom || (player.Hp <= 0 && time < PlayerFallLand))
                {
                    continue;
                }

                Vector2 ground = ScreenPoint(player.Position);
                float elapsed = time - PlayerFallStart, landed = time - PlayerFallLand;
                Vector2 foot = ground - Vector2.up * DropOffset(elapsed / (PlayerFallLand - PlayerFallStart), 385f);
                var pose = DescentPose(player, elapsed, landed);

                if (landed >= 0)
                {
                    OriginalWorld("world_actor_shadow", ground, .4f, 0, Color.white);
                }

                // 2026-12-03: each job's own renderer (the Berserker avatar path drew a wrong body for the new jobs and the Muse -- user report)
                if (IsImportedJob(player.Job))
                {
                    DrawImportedPlayer(player, pose, foot, Color.white);
                }
                else if (player.Job == CharacterJob.Muse)
                {
                    DrawMuse(player, pose, foot, 1.15f, Color.white);
                }
                else
                {
                    DrawAvatar(
                        LookOf(player),
                        PlayerFrame(pose),
                        foot,
                        1.15f,
                        pose.Facing,
                        Color.white,
                        RaidFrenzy.SwordVisible(player),
                        false);
                }

                if (landed >= 0 && landed < 1.1f)
                {
                    EncounterEffect("landing_a", landed, ground, 1.2f, .65f);
                    EncounterEffect("landing_b", landed, ground, 1.2f, .9f);
                    OriginalWorld("world_impact_wave", ground, .65f, landed, Color.white, false, .48f);
                }
            }
        }
    }
}
