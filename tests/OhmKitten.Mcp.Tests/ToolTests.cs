using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using OhmKitten.Composition;
using Xunit;

namespace OhmKitten.Mcp.Tests;

public class ToolTests : IDisposable
{
    private readonly OhmAssembler assembler = KittenTools.CreateAssembler();
    private KittenTools Tools => new(assembler);
    public void Dispose() => assembler.Dispose();

    private const string Source = " ORG 1000H\nSTART: DB 42\n PUBLIC START\n";
    private const string Bad = " ORG 1000H\n EXIT\n";

    private static JsonElement Data(CallToolResult result)
    {
        var json = result.StructuredContent!.Value;
        Assert.True(json.GetProperty("success").GetBoolean(), json.ToString());
        return json.GetProperty("data");
    }

    private Module Sample => new("main", Data(Tools.AssembleToObject(Source)).GetProperty("objectBase64").GetString()!);
    private string Archive => Data(Tools.LibraryCreate([Sample])).GetProperty("archiveBase64").GetString()!;

    private static void CheckImage(JsonElement data)
    {
        var image = data.GetProperty("images")[0];
        Assert.Equal(4096, image.GetProperty("startAddress").GetInt32());
        Assert.Equal("Kg==", image.GetProperty("bytesBase64").GetString());
    }

    [Fact]
    public void Assemble() => CheckImage(Data(Tools.Assemble(Source)));

    [Fact]
    public void AssembleToObjectAndLink() => CheckImage(Data(Tools.Link([Sample])));

    [Fact]
    public void NamespacePlacementSurvivesSerialization()
    {
        var obj = Data(Tools.AssembleToObject(" NAMESPACE CODE\ndest: DB 42"));
        var module = new Module("main", obj.GetProperty("objectBase64").GetString()!);
        CheckImage(Data(Tools.Link([module], new(Mode: "a",
            NamespacePlacements: [new("CODE", 0xFFF, 16)]))));
    }

    [Fact]
    public void CreateAndList() =>
        Assert.Equal("main", Data(Tools.LibraryList(Archive)).GetProperty("modules")[0].GetString());

    [Fact]
    public void AddAndList()
    {
        var obj = Data(Tools.AssembleToObject(" ORG 2000H\n DB 1\n")).GetProperty("objectBase64").GetString()!;
        var updated = Data(Tools.LibraryAdd(Archive, [new("first", obj), new("second", obj)]));
        var modules = Data(Tools.LibraryList(updated.GetProperty("archiveBase64").GetString()!)).GetProperty("modules");
        Assert.Equal(new[] { "first", "main", "second" }, modules.EnumerateArray().Select(m => m.GetString()));
    }

    [Fact]
    public void Extract() =>
        Assert.Equal(Sample.ObjectBase64, Data(Tools.LibraryExtract(Archive, "main")).GetProperty("objectBase64").GetString());

    [Fact]
    public void Symbols()
    {
        foreach (var result in new[] { Tools.GetSymbols(source: Source), Tools.GetSymbols(objectBase64: Sample.ObjectBase64) })
            Assert.Contains(Data(result).GetProperty("symbols").EnumerateArray(), s => s.GetProperty("name").GetString() == "START");
    }

    [Theory]
    [InlineData("assemble")]
    [InlineData("assemble_to_object")]
    [InlineData("link")]
    [InlineData("library_create")]
    [InlineData("library_add")]
    [InlineData("library_list")]
    [InlineData("library_extract")]
    [InlineData("get_symbols")]
    public void FailuresAreData(string name)
    {
        var result = name switch
        {
            "assemble" => Tools.Assemble(Bad, options: new(StopBatchOnError: true)),
            "assemble_to_object" => Tools.AssembleToObject(Bad),
            "link" => Tools.Link([Sample], new(Mode: "b")),
            "library_create" => Tools.LibraryCreate([Sample, Sample]),
            "library_add" => Tools.LibraryAdd(Archive, [Sample]),
            "library_list" => Tools.LibraryList("AA=="),
            "library_extract" => Tools.LibraryExtract(Archive, "missing"),
            _ => Tools.GetSymbols(objectBase64: "AA==")
        };
        Assert.False(result.IsError);
        var json = result.StructuredContent!.Value;
        Assert.False(json.GetProperty("success").GetBoolean());
        var issue = json.GetProperty("diagnostics")[0];
        Assert.Equal("error", issue.GetProperty("severity").GetString());
        Assert.NotEmpty(issue.GetProperty("code").GetString()!);
        Assert.NotEmpty(issue.GetProperty("message").GetString()!);
        Assert.True(issue.TryGetProperty("location", out var location));
        if (name == "assemble")
        {
            Assert.Equal("main", location.GetProperty("sourceName").GetString());
            Assert.NotEmpty(json.GetProperty("prompts").EnumerateArray());
        }
    }

    [Fact]
    public async Task StdioRoundTrip()
    {
        var runtime = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
        var dotnet = Path.GetFullPath(Path.Combine(runtime, "../../..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        var start = new ProcessStartInfo(dotnet)
        {
            ArgumentList = { typeof(KittenTools).Assembly.Location },
            RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false
        };
        using var host = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        async Task Send(object message) => await host.StandardInput.WriteLineAsync(JsonSerializer.Serialize(message));
        async Task<JsonElement> Read() =>
            JsonSerializer.Deserialize<JsonElement>((await host.StandardOutput.ReadLineAsync(timeout.Token))!);
        async Task<JsonElement> Call(int id, string method, object parameters)
        {
            await Send(new { jsonrpc = "2.0", id, method, @params = parameters });
            var reply = await Read();
            Assert.Equal(id, reply.GetProperty("id").GetInt32());
            Assert.True(reply.TryGetProperty("result", out var result), reply.ToString());
            return result;
        }
        try
        {
            var init = await Call(1, "initialize", new
            {
                protocolVersion = "2025-06-18", capabilities = new { elicitation = new { } },
                clientInfo = new { name = "test", version = "1" }
            });
            Assert.True(init.GetProperty("capabilities").TryGetProperty("tools", out _));
            Assert.Contains("原作者：大貫信昭（OHM-Z80）、監督：ぽっぽ、マネージャー：藤堂胡桃、実装担当：雪代 晶、ピック",
                init.GetProperty("instructions").GetString());
            await Send(new { jsonrpc = "2.0", method = "notifications/initialized" });
            var list = await Call(2, "tools/list", new { });
            var names = list.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString());
            Assert.Equal(new[] { "assemble", "assemble_to_object", "get_symbols", "library_add", "library_create",
                "library_extract", "library_list", "link" }, names.Order(StringComparer.Ordinal));
            var assembled = await Call(3, "tools/call", new { name = "assemble", arguments = new { source = Source } });
            CheckImage(assembled.GetProperty("structuredContent").GetProperty("data"));

            await Send(new { jsonrpc = "2.0", id = 4, method = "tools/call", @params = new
            {
                name = "assemble", arguments = new { source = Bad, options = new { stopBatchOnError = true } }
            } });
            var prompt = await Read();
            Assert.Equal("elicitation/create", prompt.GetProperty("method").GetString());
            await Send(new { jsonrpc = "2.0", id = prompt.GetProperty("id"),
                result = new { action = "accept", content = new { answer = true } } });
            var failure = (await Read()).GetProperty("result").GetProperty("structuredContent");
            Assert.Empty(failure.GetProperty("prompts").EnumerateArray());
            Assert.NotEmpty(failure.GetProperty("diagnostics").EnumerateArray());
        }
        finally
        {
            host.StandardInput.Close();
            if (!host.HasExited) host.Kill();
        }
    }
}
