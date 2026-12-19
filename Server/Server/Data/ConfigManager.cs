using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Server.Data
{
    [Serializable]
    public class ServerConfig
    {
        public string dataPath;
        public string connectionString;
        // 2026-11-30 Neople Open API key (user: "API 달아놓고 써도 돼"): live-server character lookup is done by the server only,
        //  so the key never ships in the client build. Local: flow-server.config.json.
        public string neopleApiKey;
    }

    public class ConfigManager
    {
        public static ServerConfig Config
        {
            get; private set;
        }

        public static string ConfigPath
        {
            get; private set;
        }

        public static void LoadConfig()
        {
            string path = Environment.GetEnvironmentVariable("PROJECT_DAWN_CONFIG_PATH");

            if (string.IsNullOrWhiteSpace(path))
            {
                path = File.Exists("config.json") ? "config.json" : Path.Combine(AppContext.BaseDirectory, "config.json");
            }

            ConfigPath = Path.GetFullPath(path);
            string text = File.ReadAllText(ConfigPath);
            Config = JsonConvert.DeserializeObject<ServerConfig>(text)
                ?? throw new InvalidDataException("Server config must be a JSON object.");

            if (string.IsNullOrWhiteSpace(Config.dataPath))
            {
                throw new InvalidDataException("Server config must specify dataPath.");
            }

            Config.dataPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ConfigPath), Config.dataPath));
            // 2026-12-01: a deployed host may pass the Neople key by environment instead of the config file (never logged)
            string neopleKey = Environment.GetEnvironmentVariable("PROJECT_DAWN_NEOPLE_API_KEY");

            if (!string.IsNullOrWhiteSpace(neopleKey))
            {
                Config.neopleApiKey = neopleKey.Trim();
            }
        }


    }


}
