using System;
using System.Threading.Tasks;
using Google.Protobuf.Protocol;
using Server.Game.Storage;

namespace Server
{
    // Personal settings: sent once right before the login answer, saved whenever the client changes one (also inside a raid).
    // SQL runs on a worker, one save per connection at a time; a newer request replaces the one still waiting.
    public partial class ClientSession
    {
        readonly object _settingsGate = new object();
        C_AccountSettings _settingsNext;
        bool _settingsSaving;

        void SendAccountSettings() => Send(AccountSettings.Load(AccountDbId));

        public void HandleAccountSettings(C_AccountSettings packet)
        {
            if (packet == null || ConnectionClosed || AccountDbId <= 0)
            {
                return;
            }

            if (!AccountSettings.Valid(packet.Entries))
            {
                Send(new S_AccountSettings { RequestId = packet.RequestId, Result = "Invalid" });
                return;
            }

            lock (_settingsGate)
            {
                _settingsNext = packet;

                if (_settingsSaving)
                {
                    return;
                }

                _settingsSaving = true;
            }

            int account = AccountDbId;
            Task.Run(() => SaveSettings(account));
        }

        void SaveSettings(int account)
        {
            while (true)
            {
                C_AccountSettings packet;

                lock (_settingsGate)
                {
                    packet = _settingsNext;
                    _settingsNext = null;

                    if (packet == null)
                    {
                        _settingsSaving = false;
                        return;
                    }
                }

                var reply = new S_AccountSettings { RequestId = packet.RequestId, Result = "Unavailable" };

                try
                {
                    if (AccountSettings.Ready)
                    {
                        reply.Revision = AccountSettings.Save(account, packet.Entries);
                        reply.Result = "Saved";
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("[SETTINGS][SAVE_FAILED] Account=" + account + " " + e.GetType().Name);
                }

                if (!ConnectionClosed)
                {
                    Send(reply);
                }
            }
        }
    }
}
