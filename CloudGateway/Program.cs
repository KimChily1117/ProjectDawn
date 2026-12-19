using System.Net;
using System.Security.Cryptography.X509Certificates;
using ProjectDawn.Cloud;

class Program
{
    static async Task<int> Main()
    {
        try
        {
            string Need(string name) => Environment.GetEnvironmentVariable(name) is string value && !string.IsNullOrWhiteSpace(value)
                ? value
                : throw new InvalidOperationException("Required configuration: " + name);

            var cert = X509CertificateLoader.LoadPkcs12FromFile(
                Need("DAWN_TLS_PFX"),
                Environment.GetEnvironmentVariable("DAWN_TLS_PASSWORD"),
                OperatingSystem.IsWindows() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet);

            if (!cert.HasPrivateKey || cert.NotAfter.ToUniversalTime() <= DateTime.UtcNow)
            {
                throw new InvalidOperationException("TLS certificate unavailable or expired");
            }

            string? authConnection = Environment.GetEnvironmentVariable("DAWN_AUTH_DB_CONNECTION_STRING");
            IMemberAccounts? members = string.IsNullOrWhiteSpace(authConnection)
                ? null
                : new MySqlMemberAccounts(authConnection, int.Parse(Environment.GetEnvironmentVariable("DAWN_MAX_ACCOUNTS") ?? "64"));
            var invites = members == null ? new InviteRegistry(File.ReadAllText(Need("DAWN_INVITES_FILE"))) : null;
            int port = int.Parse(Environment.GetEnvironmentVariable("DAWN_PUBLIC_PORT") ?? "28443");
            int backend = int.Parse(Environment.GetEnvironmentVariable("DAWN_BACKEND_PORT") ?? "28182");
            var origin = Environment.GetEnvironmentVariable("DAWN_PORTAL_ORIGIN");
            using var portal = string.IsNullOrWhiteSpace(origin) ? null : new PortalAuth(
                Environment.GetEnvironmentVariable("DAWN_REDIS"), Environment.GetEnvironmentVariable("DAWN_PORTAL_KEY"));
            if (portal != null && members == null) throw new InvalidOperationException("Member accounts required");
            var bind = Environment.GetEnvironmentVariable("DAWN_LOOPBACK_ONLY") == "1"
                ? IPAddress.Loopback : IPAddress.Any;
            var demo=Environment.GetEnvironmentVariable("DAWN_DEMO_TIMER")=="1" ? new DemoLifetime(0) : null;
            await using var gateway = new Gateway(bind, port, backend, cert, invites, members: members, portal: portal) { Lifetime=demo, QueueLogins=Environment.GetEnvironmentVariable("DAWN_QUEUE_LOGINS")=="1" };
            if (portal!=null && bind.Equals(IPAddress.Loopback)) _=portal.TrackOnline(gateway);
            if(demo!=null) _=demo.MonitorLinux(gateway);
            await using var api = portal?.CreateApi(gateway, new Uri(origin!), int.Parse(
                Environment.GetEnvironmentVariable("DAWN_PORTAL_PORT") ?? "28185"));
            if (api != null) await api.StartAsync();
            gateway.Start();
            Console.WriteLine("[DAWN_TLS_READY] port=" + gateway.Port + " auth=" + (members == null ? "invites" : "members"));
            await gateway.RunAsync();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("[DAWN_GATEWAY_FAILED] " + e.GetType().Name);
            return 1;
        }
    }
}
