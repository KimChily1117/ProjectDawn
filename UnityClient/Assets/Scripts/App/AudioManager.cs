using System;
using DnfRaidDemo;
using UnityEngine;

namespace ProjectDawn.App
{
    // Client skeleton phase 2: owns the options (volume / mute) and the RaidAudioManager (sources, clip cache, listener volume).
    // The AudioListener itself stays on RaidDemoApp's "Presentation camera" until the raid state moves.
    // Only static access allowed in the whole app: the Play facade below (see the design doc).
    [DefaultExecutionOrder(-300)]
    public sealed class AudioManager : ManagerBase
    {
        static AudioManager instance;

        public RaidOptionsManager Options
        {
            get; private set;
        }

        public RaidAudioManager Core
        {
            get; private set;
        }

        public override void Init(AppContext ctx)
        {
            Options = RaidOptionsManager.Load(Environment.GetCommandLineArgs());
            Core = new RaidAudioManager(gameObject, Options);
            instance = this;
        }

        public override void Shutdown()
        {
            if (instance == this)
            {
                instance = null;
            }

            if (Core != null)
            {
                Core.Dispose();
                Core = null;
            }
        }

        // Allowed static facade (design decision 2).
        public static bool Play(AudioSource source, string name, float volume)
        {
            return instance != null && instance.Core != null && instance.Core.PlaySound(source, name, volume);
        }
    }
}
