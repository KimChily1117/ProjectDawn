using System;
using UnityEngine;

namespace DnfRaidDemo
{
    // Owns preferences, not the options window or gameplay pause state.
    public sealed class RaidOptionsManager
    {
        public float MasterVolume
        {
            get; private set;
        }

        public bool Muted
        {
            get; private set;
        }

        public bool TestMuted
        {
            get;
        }
        public float EffectiveVolume => Muted || TestMuted ? 0f : MasterVolume;
        public event Action Changed;
        readonly Action<float, bool> save;

        public RaidOptionsManager(float volume, bool muted, bool testMuted, Action<float, bool> save)
        {
            MasterVolume = Mathf.Clamp01(volume);
            Muted = muted;
            TestMuted = testMuted;
            this.save = save;
        }

        public static RaidOptionsManager Load(string[] args)
        {
            // User 2026-11-10: every build starts with 음소거 ON in the Esc menu (so tests and recordings are silent), and the
            // player turns sound on from Esc -> 환경 설정 whenever they want to listen. "--mute" no longer locks the toggle;
            // "--sound-on" starts audible. The mute state is per session (not saved), the volume is saved.
            bool soundOn = Array.IndexOf(args, "--sound-on") >= 0;
            return new RaidOptionsManager(soundOn ? .65f : AccountPrefs.GetFloat("Dawn.MasterVolume", .8f), !soundOn, false,
                (volume, muted) =>
                {
                    AccountPrefs.SetFloat("Dawn.MasterVolume", volume);
                    AccountPrefs.Save();
                });
        }

        // after a login: the account's own volume ("--sound-on" keeps its test volume)
        public void Reload()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--sound-on") >= 0)
            {
                return;
            }

            MasterVolume = Mathf.Clamp01(AccountPrefs.GetFloat("Dawn.MasterVolume", .8f));
            Changed?.Invoke();
        }

        public void SetVolume(float value)
        {
            value = Mathf.Clamp01(value);

            if (Mathf.Abs(value - MasterVolume) <= .001f)
            {
                return;
            }

            MasterVolume = value;
            Commit();
        }

        public void ToggleMute()
        {
            if (TestMuted)
            {
                return; // Test override is never persisted as the user's preference.
            }

            Muted = !Muted;
            Commit();
        }

        void Commit()
        {
            save?.Invoke(MasterVolume, Muted);
            Changed?.Invoke();
        }
    }
}
