// 2026-12-19 Dawn Balance MCP: Project Dawn의 헤드리스 전투 시뮬레이션(ProjectDawn.Combat)을
//  AI 코딩 에이전트(Claude Code 등)가 MCP 도구로 호출하게 하는 stdio 서버.
//  stdout은 MCP 메시지 전용이므로 로그는 모두 stderr로 보낸다.
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();
await builder.Build().RunAsync();
