using System;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

namespace Server.Game.Storage
{
    public static class AuctionHttp
    {
        public static HttpListener Start(int port = 28183)
        {
            var server = new HttpListener();
            server.Prefixes.Add($"http://127.0.0.1:{port}/api/auctions/");
            server.Prefixes.Add($"http://127.0.0.1:{port}/api/ergon/");
#if NET10_0_OR_GREATER
            if (CombatLog.Enabled) server.Prefixes.Add($"http://127.0.0.1:{port}/api/lab/");
#endif
            try { server.Start(); }
            catch { server.Close(); throw; }
            _ = Serve(server);
            return server;
        }

        static async Task Serve(HttpListener server)
        {
            while (server.IsListening)
            {
                try
                {
                    var context = await server.GetContextAsync();
                    if (context.Request.Url.AbsolutePath.StartsWith("/api/ergon/", StringComparison.Ordinal))
                    {
                        _ = ForestBoard.Serve(context);
                        continue;
                    }
#if NET10_0_OR_GREATER
                    if(context.Request.Url.AbsolutePath.StartsWith("/api/lab/",StringComparison.Ordinal))
                    {
                        _=ServeLab(context);
                        continue;
                    }
#endif
                    using var response = context.Response;
                    response.Headers["Access-Control-Allow-Origin"] = "*";
                    response.Headers["Cache-Control"] = "no-store";
                    response.ContentType = "application/json; charset=utf-8";
                    var request = context.Request;
                    if (request.HttpMethod != "GET") { response.StatusCode = 405; continue; }
                    if (request.Url.AbsolutePath != "/api/auctions/") { response.StatusCode = 404; continue; }
                    string query = request.QueryString["q"] ?? "";
                    if (query.Length > 60 || !int.TryParse(request.QueryString["page"] ?? "0", out int page) ||
                        page < 0 || page > 10000) { response.StatusCode = 400; continue; }
                    Satisfy(response, query, page);
                }
                catch (Exception ex) when (ex is HttpListenerException || ex is ObjectDisposedException || ex is System.IO.IOException)
                {
                    if (!server.IsListening) return;
                }
            }
        }

#if NET10_0_OR_GREATER
        static async Task ServeLab(HttpListenerContext context)
        {
            using var response=context.Response;
            if (context.Request.HttpMethod!="GET" || context.Request.UserHostName!=$"127.0.0.1:{context.Request.LocalEndPoint.Port}") { response.StatusCode=403; return; }
            try
            {
                bool report=context.Request.Url.AbsolutePath=="/api/lab/report";
                bool status=context.Request.Url.AbsolutePath=="/api/lab/outbox";
                var data=status ? JsonSerializer.SerializeToUtf8Bytes(new {
                    pending=CombatLog.Pending, retries=CombatLog.Errors,
                    failed=CombatLog.Dropped, delivered=CombatLog.Saved
                }) : report ? await CombatLog.Report() : System.Text.Encoding.UTF8.GetBytes(LabPage.Html);
                response.ContentType=(report || status) ? "application/json" : "text/html; charset=utf-8";
                response.Headers["Cache-Control"]="no-store";
                response.ContentLength64=data.Length;
                await response.OutputStream.WriteAsync(data,0,data.Length);
            }
            catch(Exception){try{response.StatusCode=503;}catch{response.Abort();}}
        }
#endif

        static void Satisfy(HttpListenerResponse response, string query, int page)
        {
            try
            {
                byte[] Fetch()
                {
                var result = AuctionService.Search(query, page);
                var bytes = JsonSerializer.SerializeToUtf8Bytes(new {
                    page, more = result.More,
                    listings = result.Rows.Select(row => new {
                        id = row.ListingId.ToString(), templateId = row.TemplateId, name = row.ItemName,
                        quantity = row.Quantity, unitPrice = row.UnitPrice, total = row.UnitPrice * row.Quantity,
                        expiresMs = row.ExpiresMs, reinforcement = row.Reinforcement, status = row.Status
                    })
                });
                return bytes;
                }
#if NET10_0_OR_GREATER
                var bytes = DawnData.Auction(query,page,Fetch);
#else
                var bytes = Fetch();
#endif
                response.ContentLength64 = bytes.Length;
                response.OutputStream.Write(bytes, 0, bytes.Length);
            }
            catch (Exception e)
            {
                Console.WriteLine("[AUCTION_API] " + e.GetType().Name);
                response.StatusCode = 503;
            }
        }
    }
}
