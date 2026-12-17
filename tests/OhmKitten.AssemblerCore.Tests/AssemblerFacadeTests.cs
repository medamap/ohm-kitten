using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.AssemblerCore.Presentation;
using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class AssemblerFacadeTests
{
    [Fact]
    public void AddAssemblerCoreWiresFacadeToSessionAndEliminatesNotImplementedFailure()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISessionPassEngine>(new StubPassEngine(emitBytes: [0xAF, 0xC9], origin: 0x3000));

        Assert.Same(services, services.AddAssemblerCore());
        services.AddAssemblerCore();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IAssemblerFacade));

        using var provider = services.BuildServiceProvider();
        var facade = provider.GetRequiredService<IAssemblerFacade>();

        var objResult = facade.AssembleToObject(
            new Dictionary<string, string> { ["main"] = "LD A,0\nRET" },
            "main");

        Assert.True(objResult.IsSuccess);
        Assert.Single(objResult.Value.Segments);
        Assert.Equal(new byte[] { 0xAF, 0xC9 }, objResult.Value.Segments[0].CopyBytes());

        var asmResult = facade.Assemble("LD A,0\nRET");
        Assert.True(asmResult.Success);
        Assert.Equal(new byte[] { 0xAF, 0xC9 }, asmResult.Image.ToArray());
        Assert.Single(asmResult.PlacedImages);
        Assert.Equal((ushort)0x3000, asmResult.PlacedImages[0].StartAddress.Value);
    }

    [Fact]
    public void AssembleAndAssembleToObjectReturnDiagnosticsInsteadOfThrowingOnAssemblyErrors()
    {
        var diagCode = DiagnosticCode.TryCreate("OHM-SYN-001", out var code) ? code : throw new InvalidOperationException();
        var diagnostic = new Diagnostic(diagCode, new SourceLocation("main", 1, 1), "Syntax error");

        var services = new ServiceCollection();
        services.AddSingleton<ISessionPassEngine>(new StubPassEngine(diagnostic: diagnostic));
        services.AddAssemblerCore();

        using var provider = services.BuildServiceProvider();
        var facade = provider.GetRequiredService<IAssemblerFacade>();

        var objResult = facade.AssembleToObject(new Dictionary<string, string> { ["main"] = "BAD" }, "main");
        Assert.True(objResult.IsFailure);
        Assert.Equal("OHM-SYN-001", objResult.Error.Code);
        Assert.Equal("Syntax error", objResult.Error.Message);

        var asmResult = facade.Assemble("BAD", "main");
        Assert.False(asmResult.Success);
        Assert.True(asmResult.Image.IsEmpty);
        Assert.Null(asmResult.SourceObject);
        Assert.Single(asmResult.Diagnostics);
        Assert.Equal(diagCode, asmResult.Diagnostics[0].Code);
    }

    [Fact]
    public void AssembleUsesInjectedSessionImagePlacerAndConvertsPlacementErrorToDiagnostic()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISessionPassEngine>(new StubPassEngine(emitBytes: [0x00], origin: 0x1000));
        services.AddSingleton<ISessionImagePlacer>(new FailingImagePlacer(new Error("LNK_UNRESOLVED_EXTERNAL", "Unresolved symbol FOO.")));
        services.AddAssemblerCore();

        using var provider = services.BuildServiceProvider();
        var facade = provider.GetRequiredService<IAssemblerFacade>();

        var result = facade.Assemble("NOP");
        Assert.False(result.Success);
        Assert.True(result.Image.IsEmpty);
        Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-LNK-001", result.Diagnostics[0].Code.Value);
        Assert.Contains("LNK_UNRESOLVED_EXTERNAL", result.Diagnostics[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FacadeRejectsNullArgumentsAndBlankEntrySource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISessionPassEngine>(new StubPassEngine(emitBytes: [0x00], origin: 0x1000));
        services.AddAssemblerCore();

        using var provider = services.BuildServiceProvider();
        var facade = provider.GetRequiredService<IAssemblerFacade>();

        Assert.Throws<ArgumentNullException>(() => facade.AssembleToObject((IReadOnlyDictionary<string, string>)null!, "main"));
        Assert.Throws<ArgumentNullException>(() => facade.Assemble((IReadOnlyDictionary<string, string>)null!, "main"));
        Assert.Throws<ArgumentNullException>(() => facade.Assemble((ISourceStore)null!, "main"));
        Assert.Throws<ArgumentNullException>(() => facade.Assemble((string)null!, "main"));
        Assert.Throws<ArgumentException>(() => facade.AssembleToObject(new Dictionary<string, string>(), ""));
        Assert.Throws<ArgumentException>(() => facade.AssembleToObject(new Dictionary<string, string>(), " "));
        Assert.Throws<ArgumentException>(() => facade.Assemble("NOP", ""));
    }

    private sealed class StubPassEngine : ISessionPassEngine
    {
        private readonly byte[] _emitBytes;
        private readonly ushort _origin;
        private readonly Diagnostic? _diagnostic;

        public StubPassEngine(byte[]? emitBytes = null, ushort origin = 0x1000, Diagnostic? diagnostic = null)
        {
            _emitBytes = emitBytes ?? Array.Empty<byte>();
            _origin = origin;
            _diagnostic = diagnostic;
        }

        public SessionPassExecutionResult ExecutePass(SessionPassRequest request, ISessionRuntimeBridge bridge)
        {
            if (_diagnostic.HasValue && request.PassNumber == 1)
            {
                bridge.ReportDiagnostic(_diagnostic.Value);
            }

            SourceObject? obj = null;
            if (request.PassNumber == 2 && !_diagnostic.HasValue)
            {
                var segment = new Segment(
                    new SegmentId("seg0"),
                    SegmentPlacement.AtAddress(new Address(_origin)),
                    _emitBytes);
                obj = new SourceObject(
                    new SourceObjectMetadata(request.Configuration.CpuId, request.Configuration.DialectId, "1.0", "0.1.0", request.Configuration.Credits),
                    new[] { segment },
                    Array.Empty<PublicSymbol>(),
                    Array.Empty<ExternalReference>(),
                    Array.Empty<Fixup>(),
                    Array.Empty<SourceMapEntry>());
            }

            return new SessionPassExecutionResult(new StubPassState(request.PassNumber), Array.Empty<SessionListingRow>(), obj);
        }

        public IReadOnlyList<Diagnostic> CollectUndefinedDiagnostics(ISessionPassState pass1State, ISessionPassState pass2State) =>
            Array.Empty<Diagnostic>();

        public IReadOnlyList<Diagnostic> CheckPhase(ISessionPassState pass1State, ISessionPassState pass2State) =>
            Array.Empty<Diagnostic>();
    }

    private sealed class StubPassState : ISessionPassState
    {
        public StubPassState(int passNumber) => PassNumber = passNumber;

        public int PassNumber { get; }

        public IReadOnlyList<SessionSymbolSnapshot> Symbols => Array.Empty<SessionSymbolSnapshot>();
    }

    private sealed class FailingImagePlacer : ISessionImagePlacer
    {
        private readonly Error _error;

        public FailingImagePlacer(Error error)
        {
            _error = error;
        }

        public Result<IReadOnlyList<PlacedImage>> Place(string entrySource, SourceObject sourceObject) =>
            Result<IReadOnlyList<PlacedImage>>.Failure(_error);
    }
}
