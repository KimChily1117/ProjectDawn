using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

namespace ProjectDawn.Cloud;

// The browser session, protocol code, patch authorization and game ticket have
// separate namespaces. Only a live browser session can back any of the three exchanges.
public sealed class PortalAuth : IDisposable
{
    readonly ConnectionMultiplexer? redis;
    readonly Dictionary<string,(string Value, DateTimeOffset Until)> cache = new();
    readonly SymmetricSecurityKey key;
    readonly JsonWebTokenHandler jwt = new();
    readonly TimeProvider clock;
    readonly AuthRateLimits launches = new();
    const string Issuer = "projectdawn-gateway", Audience = "projectdawn-portal";
    static readonly TimeSpan Lifetime = TimeSpan.FromHours(4);
    static string RandomId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    static bool Valid(string? id) => id is { Length: 64 } && id.All(char.IsAsciiHexDigit);
    static string CacheKey(string purpose, string id) =>
        "dawn:portal:v1:" + purpose + ":" + Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(id)));

    public PortalAuth(string? redisConfig = null, string? signingKey = null, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        var bytes = string.IsNullOrEmpty(signingKey) ? RandomNumberGenerator.GetBytes(32) : Convert.FromBase64String(signingKey);
        if (bytes.Length < 32) throw new ArgumentException("DAWN_PORTAL_KEY requires at least 32 bytes");
        key = new SymmetricSecurityKey(bytes);
        if (!string.IsNullOrWhiteSpace(redisConfig)) redis = ConnectionMultiplexer.Connect(redisConfig);
    }

    public Action<string,string,string>? TicketIssued { get; init; }
    readonly CancellationTokenSource monitor = new();
    public async Task TrackOnline(Gateway gateway)
    {
        if (redis == null) return;
        while (!monitor.IsCancellationRequested)
        {
            try
            {
                await redis.GetDatabase().StringSetAsync("dawn:local:v1:online",gateway.Online,TimeSpan.FromSeconds(15));
            }
            catch (Exception e) when(e is RedisException or TimeoutException or ObjectDisposedException) { }
            try { await Task.Delay(5000,monitor.Token); }
            catch (OperationCanceledException) { return; }
        }
    }
    public void Dispose() { monitor.Cancel(); redis?.Dispose(); }

    async Task<string> Save(string kind, string value, TimeSpan ttl)
    {
        var id = RandomId();
        string name = CacheKey(kind, id);
        if (redis != null)
        {
            if (!await redis.GetDatabase().StringSetAsync(name, value, ttl, When.NotExists))
                throw new InvalidOperationException("Portal storage unavailable");
        }
        else lock (cache)
        {
            if (cache.Count >= 4096)
            {
                foreach (var item in cache.Where(p => p.Value.Until <= clock.GetUtcNow()).ToArray()) cache.Remove(item.Key);
                if (cache.Count >= 4096) throw new InvalidOperationException("Portal busy");
            }
            cache.Add(name, (value, clock.GetUtcNow() + ttl));
        }
        return id;
    }

    async Task<string?> Read(string kind, string? id, bool take = false)
    {
        if (!Valid(id)) return null;
        string name = CacheKey(kind, id!);
        if (redis != null)
        {
            var db = redis.GetDatabase();
            return (string?)(take ? await db.StringGetDeleteAsync(name) : await db.StringGetAsync(name));
        }
        lock (cache)
        {
            if (!cache.TryGetValue(name, out var entry)) return null;
            if (take || entry.Until <= clock.GetUtcNow()) cache.Remove(name);
            return entry.Until > clock.GetUtcNow() ? entry.Value : null;
        }
    }

    async Task<(string? Account, string? Sid)> Session(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 2048) return default;
        var result = await jwt.ValidateTokenAsync(token, new TokenValidationParameters {
            ValidIssuer = Issuer, ValidAudience = Audience, IssuerSigningKey = key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ValidateIssuerSigningKey = true,
            ValidateLifetime = true, ClockSkew = TimeSpan.Zero
        });
        if (!result.IsValid) return default;
        string? sid = result.ClaimsIdentity.FindFirst("sid")?.Value;
        var account = await Read("session", sid);
        return account == null ? default : (account, sid);
    }

    public async Task<bool> Consume(string account, string ticket, CancellationToken token)
    {
        var sid = await Read("ticket", ticket, true).WaitAsync(token);
        return sid != null && await Read("session", sid).WaitAsync(token) == account;
    }

    record Input(string? Account, string? Password, string? Code, string? Replay, int? PlayerId);
    public int ForestPort { get; init; } = 28183;
    static readonly HttpClient forest = new(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false });
    static readonly SemaphoreSlim reads = new(3);
    async Task<IResult> StreamReplay(HttpContext ctx, string id)
    {
        if (!reads.Wait(0)) return Results.StatusCode(429);
        try
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            using var item=await forest.GetAsync($"http://127.0.0.1:{ForestPort}/api/ergon/{id}",
                HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            if (!item.IsSuccessStatusCode) return Results.StatusCode((int)item.StatusCode);
            if (item.Content.Headers.ContentLength is not (>=16 and <=100663296)) return Results.StatusCode(502);
            ctx.Response.ContentType="application/octet-stream";
            ctx.Response.ContentLength=item.Content.Headers.ContentLength;
            await item.Content.CopyToAsync(ctx.Response.Body,timeout.Token);
            return Results.Empty;
        }
        finally { reads.Release(); }
    }

    // Bind to loopback only. The portal forwards /api/auth/* on its own origin.
    public WebApplication CreateApi(Gateway gateway, Uri origin, int port,
        Action<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>? https = null,
        Action<WebApplication>? protect = null)
    {
        if (!ReferenceEquals(gateway.Portal, this) || origin.AbsolutePath != "/" || origin.Query != "" ||
            origin.Fragment != "" || origin.UserInfo != "" ||
            !(origin.Scheme == "https" || (origin.IsLoopback && origin.Scheme == "http")))
            throw new ArgumentException("Invalid DAWN_PORTAL_ORIGIN");
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => {
            options.Limits.MaxRequestBodySize = 4096;
            if (https == null) options.Listen(IPAddress.Loopback, port);
            else {
                if (origin.Scheme != "https" || protect == null) throw new ArgumentException("HTTPS protection required");
                https(options);
            }
        });
        var app = builder.Build();
        var secure = origin.Scheme == "https";
        var cookie = secure ? "__Host-dawn" : "dawn-local";
        var options = new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict,
            Secure = secure, Path = "/" };
        app.Use(async (ctx, next) => {
            ctx.Response.Headers.CacheControl = "no-store";
            try { await next(ctx); }
            catch (JsonException) { ctx.Response.StatusCode = 400; }
            catch (BadHttpRequestException e) { ctx.Response.StatusCode = e.StatusCode; }
            catch (Exception e) when (!ctx.Response.HasStarted)
            {
                Console.Error.WriteLine("[PORTAL_UNAVAILABLE] " + e.GetType().Name);
                ctx.Response.StatusCode = 503;
            }
        });
        protect?.Invoke(app);
        app.MapPost("/api/auth/{action}", async Task<IResult> (HttpContext ctx, string action) => {
            var request = ctx.Request;
            if (!request.HasJsonContentType() || request.Headers["X-Dawn-Client"].Count != 1)
                return Results.StatusCode(403);
            bool native = action is "claim" or "ticket" or "replay";
            if (native ? request.Headers["X-Dawn-Client"] != "launcher" || request.Headers.ContainsKey("Origin")
                : request.Headers["X-Dawn-Client"] != "portal" || request.Headers.Origin != origin.GetLeftPart(UriPartial.Authority))
                return Results.StatusCode(403);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            deadline.CancelAfter(TimeSpan.FromSeconds(8));
            var data = await request.ReadFromJsonAsync<Input>(deadline.Token);
            if (data == null) return Results.BadRequest();
            if (native)
            {
                var binding = await Read(action switch { "claim"=>"launch", "replay"=>"replay", _=>"patch" }, data.Code, true);
                if (binding == null) return Results.Unauthorized();
                var parts = binding.Split('.');
                var id = parts[0];
                var user = await Read("session", id);
                if (user == null) return Results.Unauthorized();
                if (parts.Length == 2 && Valid(parts[1]))
                {
                    if (action == "replay") return await StreamReplay(ctx,parts[1]);
                    var next = action == "claim" ? await Save("patch",binding,Lifetime)
                        : await Save("replay",binding,TimeSpan.FromSeconds(90));
                    return Results.Ok(new { account=user, code=next, replay=parts[1] });
                }
                if (action=="replay" || parts.Length!=1) return Results.Unauthorized();
                var grant = action == "claim" ? await Save("patch", id, Lifetime)
                    : await Save("ticket", id, TimeSpan.FromSeconds(90));
                if (action=="ticket") TicketIssued?.Invoke(grant,request.Headers["X-Dawn-Version"].ToString(),request.Headers["X-Dawn-Bytes"].ToString());
                return Results.Ok(new { account = user, code = grant });
            }

            var (account, sid) = await Session(request.Cookies[cookie]);
            switch (action)
            {
                case "register":
                case "login":
                    if (!MemberPasswords.ValidId(data.Account) || !MemberPasswords.ValidPassword(data.Password))
                        return Results.BadRequest();
                    string user = data.Account!.ToLowerInvariant();
                    int status = await gateway.PasswordAuth(ctx.Connection.RemoteIpAddress!.ToString(),
                        user, data.Password!, action == "register", deadline.Token);
                    if (status == 4) return Results.StatusCode(429);
                    if (status == 2) return Results.NoContent();
                    if (status != 1) return Results.Unauthorized();
                    if (sid != null) await Read("session", sid, true);
                    sid = await Save("session", user, Lifetime);
                    var signed = jwt.CreateToken(new SecurityTokenDescriptor {
                        Issuer = Issuer, Audience = Audience, Expires = DateTime.UtcNow.Add(Lifetime),
                        Claims = new Dictionary<string,object> { ["sub"] = user, ["sid"] = sid },
                        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
                    });
                    ctx.Response.Cookies.Append(cookie, signed, options);
                    return Results.Ok(new { account = user, character = await gateway.MainCharacter(user, deadline.Token) });
                case "session":
                    return Results.Ok(new { account, character = await gateway.MainCharacter(account, deadline.Token) });
                case "characters":
                    if (account == null || sid == null) return Results.Unauthorized();
                    if (data.Account != account) return Results.StatusCode(409);
                    if (data.PlayerId is <= 0) return Results.BadRequest();
                    if (!launches.Allow("characters/" + account, 30, 60000, Environment.TickCount64))
                        return Results.StatusCode(429);
                    var characters = await gateway.PortalCharacters(account, data.PlayerId, deadline.Token);
                    if (characters == null) return Results.NotFound();
                    return Results.Ok(new { account, characters, character = characters.FirstOrDefault() });
                case "logout":
                    if (sid != null) await Read("session", sid, true);
                    ctx.Response.Cookies.Delete(cookie, options);
                    return Results.NoContent();
                case "launch":
                    if (sid == null) return Results.Unauthorized();
                    if (!launches.Allow("launch/" + account, 10, 60000, Environment.TickCount64))
                        return Results.StatusCode(429);
                    if (data.Replay != null && !Valid(data.Replay)) return Results.BadRequest();
                    var launch = data.Replay == null ? sid : sid + "." + data.Replay.ToUpperInvariant();
                    return Results.Ok(new { code = await Save("launch", launch, TimeSpan.FromSeconds(60)) });
                default: return Results.NotFound();
            }
        });
        return app;
    }
}
