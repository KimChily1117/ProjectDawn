using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // App-scoped service: sources/cache/output volume. Combat cue timing stays in presentation.
    public sealed class RaidAudioManager : IDisposable
    {
        readonly GameObject owner;
        readonly RaidOptionsManager options;
        readonly List<AudioSource> sources = new List<AudioSource>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly float previousVolume;
        bool disposed;

        public RaidAudioManager(GameObject owner, RaidOptionsManager options)
        {
            this.owner = owner;
            this.options = options;
            previousVolume = AudioListener.volume;
            options.Changed += ApplyVolume;
            ApplyVolume();
        }

        void ApplyVolume()
        {
            AudioListener.volume = options.EffectiveVolume;
        }

        public AudioSource CreateSource(GameObject sourceOwner = null)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(RaidAudioManager));
            }

            var source = (sourceOwner != null ? sourceOwner : owner).AddComponent<AudioSource>();
            source.playOnAwake = false;
            sources.Add(source);
            return source;
        }

        public AudioClip LoadSound(string name)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(RaidAudioManager));
            }

            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if (!clips.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>("Sound/" + name);
                clips[name] = clip;
            }

            return clip;
        }

        // 2026-12-12 clear reward windows: an original sound outside Resources/Sound (UiReward/Sounds/<tag>), cached like LoadSound.
        public AudioClip LoadResourceSound(string resourcePath)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(RaidAudioManager));
            }

            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            if (!clips.TryGetValue("@" + resourcePath, out var clip))
            {
                clip = Resources.Load<AudioClip>(resourcePath);
                clips["@" + resourcePath] = clip;
            }

            return clip;
        }

        public bool PlaySound(AudioSource source, string name, float volume)
        {
            // Preserve the rejected awakening-dialogue exclusion across callers.
            if (string.IsNullOrEmpty(name) || name.StartsWith("sm_ac_berserker_", StringComparison.Ordinal))
            {
                return false;
            }

            var clip = LoadSound(name);

            if (source == null || clip == null)
            {
                return false;
            }

            source.PlayOneShot(clip, volume);
            return true;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            options.Changed -= ApplyVolume;

            foreach (var source in sources)
            {
                if (source != null)
                {
                    source.Stop();
                    UnityEngine.Object.Destroy(source);
                }
            }

            sources.Clear();
            clips.Clear(); // Resources are shared; do not unload assets owned by other views.
            AudioListener.volume = previousVolume;
        }
    }
}
