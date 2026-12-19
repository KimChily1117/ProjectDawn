using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Google.Protobuf.Protocol;
using Newtonsoft.Json.Linq;

namespace Server.Game.LiveLookup
{
    // 2026-12-01 live-server character lookup (user 2026-11-30, memory neople-api-avatar-import.md): the server alone calls the
    //  Neople Open API (https://api.neople.co.kr/df) with the key from flow-server.config.json `neopleApiKey`; the client sends only
    //  the typed server + nickname. Endpoints: /servers, /servers/{s}/characters?characterName=&wordType=match,
    //  /servers/{s}/characters/{id}/equip/avatar (the avatar answer already carries the character details: adventureName, guildName).
    //  Never log the key or the request URL (the key is a query parameter); exceptions are logged by type name only.
    public sealed class NeopleLiveLookup : IDisposable
    {
        public const string BaseAddress = "https://api.neople.co.kr/df/";
        public const int ActionServers = 0, ActionSearch = 1, ActionDetails = 2;
        public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
        static readonly TimeSpan ServerListTtl = TimeSpan.FromHours(1), CharacterTtl = TimeSpan.FromSeconds(60);
        static readonly TimeSpan CallerCooldown = TimeSpan.FromSeconds(1), RateLimitBackoff = TimeSpan.FromSeconds(10);
        const int MaxCacheEntries = 256, MaxSearchRows = 10, MaxConcurrentCalls = 4;

        // the eight live servers as /df/servers answered on 2026-12-01 -- only the fallback when the list call fails
        public static readonly IReadOnlyList<KeyValuePair<string, string>> FallbackServers = new[]
        {
            new KeyValuePair<string, string>("cain", "카인"), new KeyValuePair<string, string>("diregie", "디레지에"),
            new KeyValuePair<string, string>("siroco", "시로코"), new KeyValuePair<string, string>("prey", "프레이"),
            new KeyValuePair<string, string>("casillas", "카시야스"), new KeyValuePair<string, string>("hilder", "힐더"),
            new KeyValuePair<string, string>("anton", "안톤"), new KeyValuePair<string, string>("bakal", "바칼"),
        };

        readonly HttpClient http;
        readonly Func<string> apiKey;
        readonly Func<DateTime> clock;
        readonly SemaphoreSlim gate = new SemaphoreSlim(MaxConcurrentCalls, MaxConcurrentCalls);
        readonly ConcurrentDictionary<string, (DateTime expires, string body)> cache = new ConcurrentDictionary<string, (DateTime, string)>();
        readonly ConcurrentDictionary<string, DateTime> callerLast = new ConcurrentDictionary<string, DateTime>();
        DateTime rateLimitedUntil = DateTime.MinValue;
        int httpCalls;
        public int HttpCalls => httpCalls;

        public NeopleLiveLookup(
            Func<string> apiKey,
            HttpMessageHandler handler = null,
            TimeSpan? timeout = null,
            Func<DateTime> clock = null)
        {
            this.apiKey = apiKey ?? (() => null);
            this.clock = clock ?? (() => DateTime.UtcNow);
            http = handler == null ? new HttpClient() : new HttpClient(handler, false);
            http.BaseAddress = new Uri(BaseAddress);
            http.Timeout = timeout ?? DefaultTimeout;
            http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }

        static readonly Lazy<NeopleLiveLookup> shared = new Lazy<NeopleLiveLookup>(() =>
            new NeopleLiveLookup(() => Data.ConfigManager.Config?.neopleApiKey));
        public static NeopleLiveLookup Shared => shared.Value;

        public void Dispose()
        {
            http.Dispose();
            gate.Dispose();
        }

        // ---- job / slot mapping (strings verified against /df/jobs on 2026-12-01) ----
        // Neople reuses the jobGrowId values per branch position across base jobs: branch 1 / 2 / 3, tiers 1st..眞.
        static readonly string[] Branch1 =
        {
            "df3870efe8e8754011cd12fa03cd275f",
            "4ec01f4ae3728c080f28a72213b6df10",
            "80ec67d0356defa46a989914caca5820",
            "37495b941da3b1661bc900e68ef3b2c6"
        };
        static readonly string[] Branch2 =
        {
            "1ea78ae210f681a799feb4403a5c1e85",
            "981d675414f83b926db5f54e5347eec0",
            "8022a99e29b5e4845985fe1d79a233f3",
            "618326026de1a1f1cfba5dbd0b8396e7"
        };
        static readonly string[] Branch3 =
        {
            "a9a4ef4552d46e39cf6c874a51126410",
            "460822c3780a9bc3fbe9485cc89c44a4",
            "15ce2751ab9c8302f39636cdb7c3dcfa",
            "6d459bc74ba73ee4fe5cdc4655400193"
        };

        sealed class JobRule
        {
            public DnfRaidDemo.CharacterJob Job;
            public string JobId, JobName;
            public string[] Grows, GrowIds;
        }
        static readonly JobRule[] JobRules =
        {
            new JobRule
            {
                Job = DnfRaidDemo.CharacterJob.Berserker,
                JobId = "41f1cdc2ff58bb5fdc287be0db2a8df3",
                JobName = "귀검사(남)",
                GrowIds = Branch3,
                Grows = new[] { "버서커", "헬벤터", "블러드 이블", "眞 버서커" }
            },
            new JobRule
            {
                Job = DnfRaidDemo.CharacterJob.Muse,
                JobId = "b9cb48777665de22c006fabaf9a560b3",
                JobName = "아처",
                GrowIds = Branch1,
                Grows = new[] { "뮤즈", "헤드라이너", "트렌드세터", "眞 뮤즈" }
            },
            new JobRule
            {
                Job = DnfRaidDemo.CharacterJob.FemaleDarkTemplar,
                JobId = "1645c45aabb008c98406b3a16447040d",
                JobName = "귀검사(여)",
                GrowIds = Branch2,
                Grows = new[] { "다크템플러", "암제", "네메시스", "眞 다크템플러" }
            },
            new JobRule
            {
                Job = DnfRaidDemo.CharacterJob.FemaleElementalist,
                JobId = "3909d0b188e9c95311399f776e331da5",
                JobName = "마법사(여)",
                GrowIds = Branch1,
                Grows = new[] { "엘레멘탈마스터", "아크메이지", "오버마인드", "眞 엘레멘탈마스터" }
            },
            new JobRule
            {
                Job = DnfRaidDemo.CharacterJob.FemaleNenMaster,
                JobId = "a7a059ebe9e6054c0644b40ef316d6e9",
                JobName = "격투가(여)",
                GrowIds = Branch1,
                Grows = new[] { "넨마스터", "백화요란", "염제 폐월수화", "眞 넨마스터" }
            },
        };

        /// <summary>CharacterJob of a live character, or -1 when the class is not playable in this project (or not yet advanced).</summary>
        public static int MapJob(string jobId, string jobGrowId, string jobName, string jobGrowName)
        {
            foreach (var r in JobRules)
            {
                if (jobId == r.JobId && jobGrowId != null && Array.IndexOf(r.GrowIds, jobGrowId) >= 0)
                {
                    return (int)r.Job;
                }

                if (jobName == r.JobName && jobGrowName != null && Array.IndexOf(r.Grows, jobGrowName.Trim()) >= 0)
                {
                    return (int)r.Job;
                }
            }

            return -1;
        }

        /// <summary>Neople avatar slotId -> the project's wardrobe part key ("" = no wardrobe part, e.g. aura).</summary>
        public static string MapSlot(string slotId)
        {
            switch (slotId)
            {
                case "HEADGEAR":
                    return "cap";
                case "HAIR":
                    return "hair";
                case "FACE":
                    return "face";
                case "BREAST":
                    return "neck";
                case "JACKET":
                    return "coat";
                case "PANTS":
                    return "pants";
                case "WAIST":
                    return "belt";
                case "SHOES":
                    return "shoes";
                case "SKIN":
                    return "skin";
                case "WEAPON":
                    return "weapon";
                default:
                    return "";
            }
        }

        // ---- request validation ----
        static readonly Regex ServerIdPattern = new Regex("^[a-z]{2,16}$", RegexOptions.CultureInvariant);
        static readonly Regex CharacterIdPattern = new Regex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant);

        static bool ValidName(string name) => name.Length >= 1 && name.Length <= 24 && !name.Any(char.IsControl) && name.IndexOf('/') < 0;

        sealed class NeopleFailure : Exception
        {
            public readonly string Result;

            public NeopleFailure(string result)
            {
                Result = result;
            }
        }

        /// <summary>One lookup. <paramref name="caller"/> keys the per-session cooldown (null = no cooldown, tests).</summary>
        public async Task<S_LiveCharacterLookup> LookupAsync(
            C_LiveCharacterLookup request,
            string caller,
            CancellationToken cancel = default)
        {
            var response = new S_LiveCharacterLookup { RequestId = request?.RequestId ?? 0, Action = request?.Action ?? 0 };

            if (request == null)
            {
                response.Result = "BadRequest";
                return response;
            }

            var watch = Stopwatch.StartNew();
            int callsBefore = httpCalls;

            try
            {
                if (string.IsNullOrWhiteSpace(apiKey()))
                {
                    throw new NeopleFailure("NoKey");
                }

                switch (request.Action)
                {
                    case ActionServers:
                        await AddServers(response, cancel).ConfigureAwait(false);
                        break;
                    case ActionSearch:
                        {
                            string server = (request.ServerId ?? "").Trim(), name = (request.CharacterName ?? "").Trim();

                            if (server != "all" && !ServerIdPattern.IsMatch(server) || !ValidName(name))
                            {
                                throw new NeopleFailure("BadRequest");
                            }

                            Throttle(caller);
                            var rows = await GetJson(
                                "servers/" + server + "/characters?characterName=" + Uri.EscapeDataString(name) + "&wordType=match&limit=" + MaxSearchRows,
                                CharacterTtl,
                                cancel)
                                .ConfigureAwait(false);
                            var names = await ServerNames(cancel).ConfigureAwait(false);

                            foreach (var row in (rows["rows"] as JArray ?? new JArray()).OfType<JObject>().Take(MaxSearchRows))
                            {
                                response.Characters.Add(Character(row, names));
                            }

                            // one hit: its avatars come with the answer; a failed second call still returns the hit (details_loaded = false)
                            if (response.Characters.Count == 1)
                            {
                                try
                                {
                                    await FillDetails(response.Characters[0], names, cancel).ConfigureAwait(false);
                                }
                                catch (NeopleFailure) { }
                                catch (HttpRequestException) { }
                                catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { }
                            }

                            response.Result = response.Characters.Count == 0 ? "NotFound" : "Ok";
                            break;
                        }
                    case ActionDetails:
                        {
                            string server = (request.ServerId ?? "").Trim(), id = (request.CharacterId ?? "").Trim();

                            if (!ServerIdPattern.IsMatch(server) || !CharacterIdPattern.IsMatch(id))
                            {
                                throw new NeopleFailure("BadRequest");
                            }

                            Throttle(caller);
                            var names = await ServerNames(cancel).ConfigureAwait(false);
                            var character = new LiveCharacter { ServerId = server, CharacterId = id, Job = -1 };
                            await FillDetails(character, names, cancel).ConfigureAwait(false);
                            response.Characters.Add(character);
                            response.Result = "Ok";
                            break;
                        }
                    default:
                        throw new NeopleFailure("BadRequest");
                }

                if (string.IsNullOrEmpty(response.Result))
                {
                    response.Result = "Ok";
                }
            }
            catch (NeopleFailure f)
            {
                response.Result = f.Result;

                if (request.Action == ActionServers)
                {
                    AddFallbackServers(response);
                }
            }
            catch (OperationCanceledException)
            {
                response.Result = cancel.IsCancellationRequested ? "Failed" : "Timeout";
            }
            catch (HttpRequestException)
            {
                response.Result = "Unavailable";
            }
            catch (Exception e)
            {
                response.Result = "Failed";
                Console.WriteLine("[LIVE_LOOKUP] error " + e.GetType().Name);
            }

            Console.WriteLine($"[LIVE_LOOKUP] action={request.Action} result={response.Result} rows={response.Characters.Count} calls={httpCalls - callsBefore} ms={watch.ElapsedMilliseconds}");
            return response;
        }

        void Throttle(string caller)
        {
            var now = clock();

            if (now < rateLimitedUntil)
            {
                throw new NeopleFailure("RateLimited");
            }

            if (caller == null)
            {
                return;
            }

            if (callerLast.TryGetValue(caller, out var last) && now - last < CallerCooldown)
            {
                throw new NeopleFailure("Busy");
            }

            callerLast[caller] = now;

            if (callerLast.Count > 4096)
            {
                foreach (var old in callerLast.Where(p => now - p.Value > TimeSpan.FromMinutes(5)).ToList())
                {
                    callerLast.TryRemove(old.Key, out _);
                }
            }
        }

        public void ForgetCaller(string caller)
        {
            if (caller != null)
            {
                callerLast.TryRemove(caller, out _);
            }
        }

        async Task AddServers(S_LiveCharacterLookup response, CancellationToken cancel)
        {
            var names = await ServerNames(cancel).ConfigureAwait(false);

            foreach (var pair in names)
            {
                response.Servers.Add(new LiveServer { ServerId = pair.Key, ServerName = pair.Value });
            }

            response.Result = "Ok";
        }

        static void AddFallbackServers(S_LiveCharacterLookup response)
        {
            if (response.Servers.Count > 0)
            {
                return;
            }

            foreach (var pair in FallbackServers)
            {
                response.Servers.Add(new LiveServer { ServerId = pair.Key, ServerName = pair.Value });
            }
        }

        async Task<List<KeyValuePair<string, string>>> ServerNames(CancellationToken cancel)
        {
            try
            {
                var json = await GetJson("servers", ServerListTtl, cancel).ConfigureAwait(false);
                var list = (json["rows"] as JArray ?? new JArray()).OfType<JObject>()
                    .Select(r => new KeyValuePair<string, string>((string)r["serverId"] ?? "", (string)r["serverName"] ?? ""))
                    .Where(p => p.Key.Length > 0).ToList();

                if (list.Count > 0)
                {
                    return list;
                }
            }
            catch (NeopleFailure f) when (f.Result != "NoKey" && f.Result != "RateLimited") { }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { }

            return FallbackServers.ToList();
        }

        static LiveCharacter Character(JObject row, List<KeyValuePair<string, string>> names)
        {
            var c = new LiveCharacter();
            ApplyCharacter(c, row, names);
            return c;
        }

        static void ApplyCharacter(LiveCharacter c, JObject row, List<KeyValuePair<string, string>> names)
        {
            string S(string key) => (string)row[key] ?? "";

            if (row["serverId"] != null)
            {
                c.ServerId = S("serverId");
            }

            c.ServerName = names.FirstOrDefault(p => p.Key == c.ServerId).Value ?? c.ServerId;

            if (row["characterId"] != null)
            {
                c.CharacterId = S("characterId");
            }

            if (row["characterName"] != null)
            {
                c.CharacterName = S("characterName");
            }

            if (row["level"] != null)
            {
                c.Level = (int?)row["level"] ?? 0;
            }

            if (row["fame"] != null && row["fame"].Type == JTokenType.Integer)
            {
                c.Fame = (int)row["fame"];
            }

            if (row["jobName"] != null)
            {
                c.JobName = S("jobName");
            }

            if (row["jobGrowName"] != null)
            {
                c.JobGrowName = S("jobGrowName");
            }

            if (row["adventureName"] != null)
            {
                c.AdventureName = S("adventureName");
            }

            if (row["guildName"] != null)
            {
                c.GuildName = S("guildName");
            }

            c.Job = MapJob(S("jobId"), S("jobGrowId"), c.JobName, c.JobGrowName);
        }

        async Task FillDetails(LiveCharacter c, List<KeyValuePair<string, string>> names, CancellationToken cancel)
        {
            var json = await GetJson("servers/" + c.ServerId + "/characters/" + c.CharacterId + "/equip/avatar", CharacterTtl, cancel)
                .ConfigureAwait(false);
            ApplyCharacter(c, json, names);
            c.Avatars.Clear();

            foreach (var slot in (json["avatar"] as JArray ?? new JArray()).OfType<JObject>())
            {
                var clone = slot["clone"] as JObject;
                string slotId = (string)slot["slotId"] ?? "";
                c.Avatars.Add(new LiveAvatarSlot
                {
                    SlotId = slotId,
                    SlotName = (string)slot["slotName"] ?? "",
                    ItemId = (string)slot["itemId"] ?? "",
                    ItemName = (string)slot["itemName"] ?? "",
                    Rarity = (string)slot["itemRarity"] ?? "",
                    CloneItemId = (string)clone?["itemId"] ?? "",
                    CloneItemName = (string)clone?["itemName"] ?? "",
                    Part = MapSlot(slotId),
                });
            }

            c.DetailsLoaded = true;
        }

        // GET {BaseAddress}{path}&apikey=...; the cache key is the path WITHOUT the key; failures are never cached.
        async Task<JObject> GetJson(string path, TimeSpan ttl, CancellationToken cancel)
        {
            var now = clock();

            if (cache.TryGetValue(path, out var hit) && hit.expires > now)
            {
                return JObject.Parse(hit.body);
            }

            if (now < rateLimitedUntil)
            {
                throw new NeopleFailure("RateLimited");
            }

            string key = apiKey();

            if (string.IsNullOrWhiteSpace(key))
            {
                throw new NeopleFailure("NoKey");
            }

            if (!await gate.WaitAsync(TimeSpan.FromSeconds(2), cancel).ConfigureAwait(false))
            {
                throw new NeopleFailure("Busy");
            }

            string body;
            HttpStatusCode status;

            try
            {
                Interlocked.Increment(ref httpCalls);
                using (var timeout = new CancellationTokenSource(http.Timeout))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancel, timeout.Token))
                using (var message = new HttpRequestMessage(
                    HttpMethod.Get,
                    path + (path.IndexOf('?') >= 0 ? "&" : "?") + "apikey=" + Uri.EscapeDataString(key.Trim())))
                using (var answer = await http.SendAsync(message, linked.Token).ConfigureAwait(false))
                {
                    status = answer.StatusCode;
                    body = await answer.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                gate.Release();
            }

            JObject json;

            try
            {
                json = JObject.Parse(body ?? "");
            }
            catch (Newtonsoft.Json.JsonException)
            {
                throw new NeopleFailure((int)status >= 500 ? "Unavailable" : "Failed");
            }

            var error = json["error"] as JObject;

            if (error != null || (int)status >= 400)
            {
                string code = (string)error?["code"] ?? "";
                string result = Classify((int)status, code);

                if (result == "RateLimited")
                {
                    rateLimitedUntil = clock() + RateLimitBackoff;
                }

                if (result == "NoKey")
                {
                    Console.WriteLine("[LIVE_LOOKUP] Neople rejected the configured key (code " + code + ")");
                }

                throw new NeopleFailure(result);
            }

            if (cache.Count >= MaxCacheEntries)
            {
                foreach (var old in cache.Where(p => p.Value.expires <= now).Select(p => p.Key).ToList())
                {
                    cache.TryRemove(old, out _);
                }
            }

            if (cache.Count >= MaxCacheEntries)
            {
                cache.Clear();
            }

            cache[path] = (now + ttl, body);
            return json;
        }

        // Neople error codes (developers.neople.co.kr): API002 = request limit, API001/API003/API004 = key problems,
        //  DNF000 = bad server id, DNF001 = no such character, DNF980 = maintenance, DNF999/API901 = their system error.
        public static string Classify(int status, string code)
        {
            switch (code)
            {
                case "API002":
                    return "RateLimited";
                case "API001":
                case "API003":
                case "API004":
                    return "NoKey";
                case "DNF000":
                case "API000":
                case "API900":
                    return "BadRequest";
                case "DNF001":
                    return "NotFound";
                case "DNF980":
                case "DNF999":
                case "API901":
                    return "Unavailable";
            }

            if (status == 429)
            {
                return "RateLimited";
            }

            if (status == 404)
            {
                return "NotFound";
            }

            if (status >= 500)
            {
                return "Unavailable";
            }

            if (status == 401 || status == 403)
            {
                return "NoKey";
            }

            return "Failed";
        }
    }
}
