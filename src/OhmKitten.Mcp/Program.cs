using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OhmKitten.Mcp;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(_ => KittenTools.CreateAssembler());
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<KittenTools>();
await builder.Build().RunAsync();
