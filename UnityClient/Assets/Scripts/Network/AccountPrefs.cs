using System;
using System.Collections.Generic;
using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using UnityEngine;

namespace DnfRaidDemo
{
    // Personal settings with the PlayerPrefs calls. Before a login (and offline) they are the PC's PlayerPrefs; after it they are the
    // account's own set in memory, loaded from the server and saved back as a whole a second after the last change.
    // Each process keeps its own set, so two clients with different accounts on one PC do not mix.
    public static class AccountPrefs
    {
        public enum Kind { Text, Int, Float }

        public struct Key
        {
            public readonly string Name;
            public readonly Kind Kind;

            public Key(string name, Kind kind = Kind.Text)
            {
                Name = name;
                Kind = kind;
            }
        }

        [Serializable]
        sealed class Unsent
        {
            public int revision;
            public string[] keys, values;
        }

        const float SaveDelay = 1f, RetryDelay = 15f;
        const string UnsentPref = "Dawn.AccountUnsent/";
        static Dictionary<string, string> _values; // null = not logged in: PlayerPrefs
        static string _account;
        static int _revision, _request;
        static bool _changed, _unsaved;
        static float _sendAt;
        static Action<IMessage> _send;

        public static bool Bound => _values != null;

        public static bool HasKey(string key) => _values != null ? _values.ContainsKey(key) : PlayerPrefs.HasKey(key);

        public static string GetString(string key, string fallback = "")
        {
            string v;
            return _values == null ? PlayerPrefs.GetString(key, fallback) : _values.TryGetValue(key, out v) ? v : fallback;
        }

        public static int GetInt(string key, int fallback = 0)
        {
            int v;
            return _values == null ? PlayerPrefs.GetInt(key, fallback)
                : int.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        public static float GetFloat(string key, float fallback = 0f)
        {
            float v;
            return _values == null ? PlayerPrefs.GetFloat(key, fallback)
                : float.TryParse(GetString(key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        // the PC copy is kept too: it is what the next start shows before the login
        public static void SetString(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            Put(key, value);
        }

        public static void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            Put(key, value.ToString(CultureInfo.InvariantCulture));
        }

        public static void SetFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            Put(key, value.ToString("R", CultureInfo.InvariantCulture));
        }

        public static void DeleteKey(string key)
        {
            PlayerPrefs.DeleteKey(key);
            if (_values != null && _values.Remove(key)) Touch();
        }

        public static void Save() => PlayerPrefs.Save();

        static void Put(string key, string value)
        {
            string old;
            if (_values == null || _values.TryGetValue(key, out old) && old == value) return;
            _values[key] = value;
            Touch();
        }

        static void Touch()
        {
            _changed = _unsaved = true;
            _sendAt = Time.realtimeSinceStartup + SaveDelay;
        }

        // the server's set, received right before the login answer
        public static void Bind(string account, S_AccountSettings loaded, IEnumerable<Key> keys, Action<IMessage> send)
        {
            Unbind();

            if (loaded.Result != "Loaded")
            {
                Debug.Log("[SETTINGS] server has no settings store: this PC's settings are used");
                return;
            }

            _account = account;
            _revision = loaded.Revision;
            _send = send;
            var values = new Dictionary<string, string>();
            var unsent = ReadUnsent();
            string from = "server";

            if (unsent != null && unsent.revision == _revision)
            {
                // the last session ended before its change was saved, and nobody saved since
                for (int i = 0; i < unsent.keys.Length; i++) values[unsent.keys[i]] = unsent.values[i];
                from = "unsent";
            }
            else if (_revision == 0)
            {
                foreach (var k in keys)
                {
                    if (!PlayerPrefs.HasKey(k.Name)) continue;
                    values[k.Name] = k.Kind == Kind.Int ? PlayerPrefs.GetInt(k.Name).ToString(CultureInfo.InvariantCulture)
                        : k.Kind == Kind.Float ? PlayerPrefs.GetFloat(k.Name).ToString("R", CultureInfo.InvariantCulture)
                        : PlayerPrefs.GetString(k.Name);
                }

                from = "this PC";
            }
            else
            {
                foreach (var e in loaded.Entries) values[e.Key] = e.Value;
            }

            _values = values;

            foreach (var k in keys)
            {
                if (!values.ContainsKey(k.Name)) PlayerPrefs.DeleteKey(k.Name);
                else if (k.Kind == Kind.Int) PlayerPrefs.SetInt(k.Name, GetInt(k.Name));
                else if (k.Kind == Kind.Float) PlayerPrefs.SetFloat(k.Name, GetFloat(k.Name));
                else PlayerPrefs.SetString(k.Name, values[k.Name]);
            }

            if (from == "server") PlayerPrefs.DeleteKey(UnsentPref + _account);
            else if (values.Count > 0) Touch();
            PlayerPrefs.Save();
            Debug.Log("[SETTINGS] loaded from " + from + ": " + values.Count + " entries, revision " + _revision);
        }

        public static void Unbind()
        {
            Flush();
            _values = null;
            _account = null;
            _send = null;
            _changed = _unsaved = false;
        }

        public static void Saved(S_AccountSettings reply)
        {
            if (_values == null) return;

            if (reply.Result == "Saved")
            {
                _revision = reply.Revision;

                if (reply.RequestId == _request && !_changed)
                {
                    _unsaved = false;
                    PlayerPrefs.DeleteKey(UnsentPref + _account);
                    Debug.Log("[SETTINGS] saved, revision " + _revision);
                }
                else
                {
                    WriteUnsent();
                }
            }
            else
            {
                Debug.LogWarning("[SETTINGS] not saved: " + reply.Result);
                if (reply.Result == "Invalid") _unsaved = false; // the same set would be refused again; the next change tries anew
            }
        }

        public static void Tick()
        {
            if (_unsaved && Time.realtimeSinceStartup >= _sendAt) Push();
        }

        // quitting or changing the account: send what is waiting, and keep it on the PC until the server confirms
        public static void Flush()
        {
            if (_values != null && _changed) Push();
        }

        static void Push()
        {
            _changed = false;
            _sendAt = Time.realtimeSinceStartup + RetryDelay;
            WriteUnsent();

            try
            {
                var m = new C_AccountSettings { RequestId = ++_request };
                foreach (var e in _values) m.Entries.Add(new AccountSetting { Key = e.Key, Value = e.Value });
                _send(m);
            }
            catch (Exception e) when (e is System.IO.IOException || e is ObjectDisposedException || e is InvalidOperationException)
            {
                Debug.Log("[SETTINGS] send failed, kept for the next login: " + e.GetType().Name);
            }
        }

        static void WriteUnsent()
        {
            var u = new Unsent { revision = _revision, keys = new string[_values.Count], values = new string[_values.Count] };
            int i = 0;

            foreach (var e in _values)
            {
                u.keys[i] = e.Key;
                u.values[i++] = e.Value;
            }

            PlayerPrefs.SetString(UnsentPref + _account, JsonUtility.ToJson(u));
            PlayerPrefs.Save();
        }

        static Unsent ReadUnsent()
        {
            string json = PlayerPrefs.GetString(UnsentPref + _account, "");
            if (json.Length == 0) return null;

            try
            {
                var u = JsonUtility.FromJson<Unsent>(json);
                return u != null && u.keys != null && u.values != null && u.keys.Length == u.values.Length ? u : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
