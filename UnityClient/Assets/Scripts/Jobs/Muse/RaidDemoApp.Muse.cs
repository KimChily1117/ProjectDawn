using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Mobile removal round 1 (2026-11-19): the Muse body is only the PC archer avatar (MusePc / AvatarPc/archer).
        // The DNFM catalog, wardrobe and clip retiming are gone; LoadMuse only registers the PC original art.
        void LoadMuse()
        {
            LoadMuseOriginalArt();
        }

        void DrawMuse(PlayerState player, RaidMotion.Pose pose, Vector2 foot, float scale, Color tint)
        {
            string clip = pose.Clip;
            float time = pose.Time;

            if (clip == "muse_basic")
            {
                clip = player.BasicComboStep == 1 ? "muse_basic2" : player.BasicComboStep == 2 ? "muse_basic3" : clip;
            }

            if (DrawMusePcSkill(player, foot, scale, pose.Facing, tint))
            {
                return; // v143 PC skill chain with its layers
            }

            MusePcRetime(player, ref clip, ref time); // v141 PC body: its own clip and clock
            // v149: the original muzzle effect of the basic attack (PC manifest, keyed by the clip)
            BpSkill basicFx = null;
            bool basic = player.ActiveSkill == SkillId.Basic && player.ActionDuration > 0;

            if (basic && MusePcReady && clip.StartsWith("muse_"))
            {
                musePcSkills.TryGetValue("musefx_" + clip.Substring(5), out basicFx);
            }

            if (basicFx != null)
            {
                DrawPcSpawns(basicFx, time, player.Position, 0f, 0f, 0f, pose.Facing, true, false, float.PositiveInfinity);
            }

            DrawMusePose(clip, time, pose.Once, foot, scale, pose.Facing, tint, player.Look);

            if (basicFx != null)
            {
                DrawPcSpawns(basicFx, time, player.Position, 0f, 0f, 0f, pose.Facing, false, true, float.PositiveInfinity);
            }
        }

        void DrawMuseIdle(Vector2 foot, float scale, int facing, Color color, bool walking = false, string look = null)
        {
            DrawMusePose(walking ? "muse_walk" : "muse_idle", Time.unscaledTime, false, foot, scale, facing, color, look);
        }

        void DrawMusePose(string name, float time, bool once, Vector2 foot, float scale, int facing, Color color, string look = null)
        {
            // PC archer body: the look's parts ("skin:default" = bodies.json defaultLook) + the look's weapon (MuseLayersFor)
            museDrawLook = look;
            DrawMusePcPose(name, time, once, foot, scale, facing, color);
        }
    }
}
