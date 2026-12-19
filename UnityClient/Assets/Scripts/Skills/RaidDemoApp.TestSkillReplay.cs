using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        HashSet<string> sourceReplayKeys;
        string sourceReplayKey;
        string sourceReplayProblem;
        VideoPlayer sourceReplayPlayer;
        RenderTexture sourceReplayTexture;
        int sourceReplayLastDrawFrame;

        // 2026-12-06 follow-up 4: the uGUI skill window plays the replay of the shown skill in its explain box (RaidDemoApp.UiSkill.cs)
        bool HasTestReplay(string key)
        {
            if (sourceReplayKeys == null)
            {
                sourceReplayKeys = new HashSet<string>(StringComparer.Ordinal);
                string folder = ImportedJobPath("SkillReplays");

                if (Directory.Exists(folder))
                {
                    foreach (string path in Directory.GetFiles(folder, "*.mp4"))
                    {
                        sourceReplayKeys.Add(Path.GetFileNameWithoutExtension(path));
                    }
                }
            }

            return !string.IsNullOrEmpty(key) && sourceReplayKeys.Contains(key);
        }

        void StartTestReplay(string key, bool muted = false)
        {
            StopTestReplay();
            jobPreviewKey = "";
            sourceReplayKey = key;
            sourceReplayLastDrawFrame = Time.frameCount;
            var host = new GameObject("TestSkillReplay");
            host.transform.SetParent(transform, false);
            sourceReplayTexture = new RenderTexture(640, 480, 0, RenderTextureFormat.ARGB32);
            sourceReplayTexture.Create();
            sourceReplayPlayer = host.AddComponent<VideoPlayer>();
            sourceReplayPlayer.playOnAwake = false;
            sourceReplayPlayer.isLooping = true;
            sourceReplayPlayer.skipOnDrop = false;
            sourceReplayPlayer.waitForFirstFrame = true;
            sourceReplayPlayer.renderMode = VideoRenderMode.RenderTexture;
            sourceReplayPlayer.targetTexture = sourceReplayTexture;
            sourceReplayPlayer.source = VideoSource.Url;
            sourceReplayPlayer.url = new Uri(Path.GetFullPath(ImportedJobPath("SkillReplays/" + key + ".mp4"))).AbsoluteUri;
            var sound = host.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            sound.mute = muted;
            sourceReplayPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            sourceReplayPlayer.controlledAudioTrackCount = 1;
            sourceReplayPlayer.EnableAudioTrack(0, true);
            sourceReplayPlayer.SetTargetAudioSource(0, sound);
            sourceReplayPlayer.prepareCompleted += PlayPreparedTestReplay;
            sourceReplayPlayer.errorReceived += OnTestReplayError;
            sourceReplayPlayer.Prepare();
        }

        void PlayPreparedTestReplay(VideoPlayer video)
        {
            if (video == sourceReplayPlayer)
            {
                video.Play();
            }
        }

        void OnTestReplayError(VideoPlayer video, string message)
        {
            if (video != sourceReplayPlayer)
            {
                return;
            }

            sourceReplayProblem = message;
            FlowRecord("TestSkillReplay " + sourceReplayKey + " " + message);
        }

        void TickTestReplay()
        {
            if (sourceReplayKey != null && ((!skillWindow && !originalWindowsPreview) ||
                Time.frameCount - sourceReplayLastDrawFrame > 2))
            {
                StopTestReplay();
            }
        }

        void StopTestReplay()
        {
            if (sourceReplayPlayer != null)
            {
                sourceReplayPlayer.prepareCompleted -= PlayPreparedTestReplay;
                sourceReplayPlayer.errorReceived -= OnTestReplayError;
                sourceReplayPlayer.Stop();
                sourceReplayPlayer.targetTexture = null;
                Destroy(sourceReplayPlayer.gameObject);
                sourceReplayPlayer = null;
            }

            if (sourceReplayTexture != null)
            {
                sourceReplayTexture.Release();
                Destroy(sourceReplayTexture);
                sourceReplayTexture = null;
            }

            sourceReplayKey = null;
            sourceReplayProblem = null;
        }
    }
}
