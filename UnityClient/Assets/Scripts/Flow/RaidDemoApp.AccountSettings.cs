using System;
using System.Collections.Generic;
using Google.Protobuf;
using Google.Protobuf.Protocol;

namespace DnfRaidDemo
{
    // The personal settings an account keeps on the server (AccountPrefs): slots, keys, commands and seals, cooldown alerts, VP, volume, options.
    // Not among them: 수직 동기화 / 프레임 제한 and the window size (they belong to the PC), and the mute (every start is muted).
    public sealed partial class RaidDemoApp
    {
        static List<AccountPrefs.Key> AccountSettingKeys()
        {
            var keys = new List<AccountPrefs.Key> { new AccountPrefs.Key(SkillCommandsPref) };

            foreach (CharacterJob job in Enum.GetValues(typeof(CharacterJob)))
            {
                string slots = SlotPref + "/" + (int)job;
                keys.Add(new AccountPrefs.Key(slots));
                keys.Add(new AccountPrefs.Key(slots + "/keys"));
                keys.Add(new AccountPrefs.Key(slots + "/equipKey"));
                keys.Add(new AccountPrefs.Key(CooldownPinPref(job)));
                keys.Add(new AccountPrefs.Key(slots + "/upper-elements", AccountPrefs.Kind.Int));
                keys.Add(new AccountPrefs.Key(slots + "/pc-music-v1", AccountPrefs.Kind.Int));
                if (IsImportedJob(job)) keys.Add(new AccountPrefs.Key(SkillCommandsPref + "/" + (int)job));
            }

            keys.Add(new AccountPrefs.Key("skill_vp_v1"));
            keys.Add(new AccountPrefs.Key("nen_illusion_v1", AccountPrefs.Kind.Int));
            keys.Add(new AccountPrefs.Key("Dawn.MasterVolume", AccountPrefs.Kind.Float));

            foreach (string option in new[] { "ShakeMode", "ShakePower", "MyFx", "PartyFx", "CutAll", "CutParty", "UiRate", "BottomAlpha" })
            {
                keys.Add(new AccountPrefs.Key("Dawn.Opt." + option, AccountPrefs.Kind.Int));
            }

            return keys;
        }

        bool AccountSettingsPacket(IMessage message)
        {
            var settings = message as S_AccountSettings;
            if (settings == null) return false;

            if (settings.RequestId != 0)
            {
                AccountPrefs.Saved(settings);
                return true;
            }

            var connection = net.Dawn;
            AccountPrefs.Bind(flowAccount.Trim(), settings, AccountSettingKeys(), m => connection.SendFlow(m));
            ReloadPersonalSettings();
            return true;
        }

        // everything below was read once and kept: read it again from the account's set
        void ReloadPersonalSettings()
        {
            commandSettingsLoaded = false;
            customSlotKeys = null;
            trackedCooldowns.Clear();
            slotsJob = (CharacterJob)(-1); // the slots load with the character (SetLocalJob)
            goLoaded = false;
            options.Reload();
        }
    }
}
