using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Google.Protobuf.Protocol;

namespace Server.Game.Storage
{
    // Personal settings of one account: key/value text the client owns. The server only limits size and shape;
    // nothing here changes a fight or an item.
    public static class AccountSettings
    {
        public const int MaxEntries = 128, MaxKey = 64, MaxValue = 16000;
        public const int MaxBytes = 40000; // one packet is at most 65,531 bytes

        static volatile bool _ready;
        static DateTime _nextCheck = DateTime.MinValue;
        static readonly object Gate = new object();

        // false = the migration has not run on this database; clients then keep their settings on the PC
        public static bool Ready
        {
            get
            {
                if (_ready) return true;

                lock (Gate)
                {
                    if (_ready || DateTime.UtcNow < _nextCheck) return _ready;
                    _nextCheck = DateTime.UtcNow.AddSeconds(30);

                    try
                    {
                        using (var t = new StorageTx())
                        {
                            t.Exec("SELECT COUNT(*) FROM " + StorageTx.T("AccountSettings") + " WHERE 1=0");
                        }

                        _ready = true;
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("[SETTINGS_SCHEMA_MISSING] " + e.GetType().Name + " (apply 20261217_AccountSettings.sql / MySql 009_account_settings.sql)");
                    }

                    return _ready;
                }
            }
        }

        public static bool Valid(IList<AccountSetting> entries)
        {
            if (entries == null || entries.Count == 0 || entries.Count > MaxEntries) return false;
            var seen = new HashSet<string>();
            int bytes = 0;

            foreach (var e in entries)
            {
                if (e.Key.Length == 0 || e.Key.Length > MaxKey || e.Value.Length > MaxValue || !seen.Add(e.Key)) return false;

                foreach (char c in e.Key)
                {
                    if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '.' || c == '/' || c == '-')) return false;
                }

                foreach (char c in e.Value)
                {
                    if (char.IsControl(c) || char.IsSurrogate(c)) return false;
                }

                bytes += e.Key.Length + Encoding.UTF8.GetByteCount(e.Value) + 8;
                if (bytes > MaxBytes) return false;
            }

            return true;
        }

        // revision 0 = the account has nothing saved yet
        public static S_AccountSettings Load(int account)
        {
            var reply = new S_AccountSettings { Result = "Unavailable" };
            if (account <= 0 || !Ready) return reply;

            try
            {
                using (var t = new StorageTx())
                {
                    var row = t.Rows("SELECT Revision,Data FROM " + StorageTx.T("AccountSettings") + " WHERE AccountDbId=@account", "@account", account).FirstOrDefault();

                    if (row != null)
                    {
                        foreach (var e in JsonSerializer.Deserialize<Dictionary<string, string>>((string)row[1]))
                        {
                            reply.Entries.Add(new AccountSetting { Key = e.Key, Value = e.Value });
                        }

                        reply.Revision = Convert.ToInt32(row[0]);
                    }
                }

                reply.Result = "Loaded";
            }
            catch (Exception e) when (e is System.Data.Common.DbException || e is JsonException)
            {
                // a login never fails because of its settings
                Console.WriteLine("[SETTINGS][LOAD_FAILED] Account=" + account + " " + e.GetType().Name);
                reply.Entries.Clear();
            }

            return reply;
        }

        // the whole set replaces the stored one; returns the new revision
        public static int Save(int account, IEnumerable<AccountSetting> entries)
        {
            string data = JsonSerializer.Serialize(entries.ToDictionary(e => e.Key, e => e.Value));

            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    using (var t = new StorageTx())
                    {
                        string table = StorageTx.T("AccountSettings");
                        var args = new object[] { "@account", account, "@data", data };

                        if (t.Exec("UPDATE " + table + " SET Revision=Revision+1,Data=@data,UpdatedUtc=" + StorageTx.Now + " WHERE AccountDbId=@account", args) == 0)
                        {
                            t.Exec("INSERT INTO " + table + "(AccountDbId,Revision,Data,UpdatedUtc) VALUES(@account,1,@data," + StorageTx.Now + ")", args);
                        }

                        int revision = Convert.ToInt32(t.Scalar("SELECT Revision FROM " + table + " WHERE AccountDbId=@account", "@account", account));
                        t.Commit();
                        return revision;
                    }
                }
                catch (System.Data.Common.DbException) when (attempt == 0)
                {
                    // two connections of one account inserted the first row together: the second try updates it
                }
            }
        }
    }
}
