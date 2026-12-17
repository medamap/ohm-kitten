using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class DollarCommandSourceResolverTests
{
    private static readonly SourceLocation HeadLocation = new("main", 3, 5);

    [Fact]
    public void AddSyntaxRegistersOneResolvableSourceResolver()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IDollarCommandSourceResolver));

        using var provider = services.BuildServiceProvider();
        var resolver = provider.GetRequiredService<IDollarCommandSourceResolver>();
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "RET"
        });

        Assert.True(resolver.TryResolve(
            DollarCommandNode.FromParts(DollarCommandKind.Include, "$INCLUDE", "SUB.ASM"),
            new SourceResolutionContext(0),
            store,
            HeadLocation,
            out var result));
        Assert.NotNull(result);
        Assert.True(result!.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var resolver = CreateResolver();
        var command = DollarCommandNode.FromParts(DollarCommandKind.Include, "$INCLUDE", "SUB.ASM");
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>());

        Assert.Throws<ArgumentNullException>(() =>
            resolver.TryResolve(null!, new SourceResolutionContext(0), store, HeadLocation, out _));
        Assert.Throws<ArgumentNullException>(() =>
            resolver.TryResolve(command, new SourceResolutionContext(0), null!, HeadLocation, out _));
        Assert.Throws<ArgumentException>(() =>
            resolver.TryResolve(command, new SourceResolutionContext(0), store, default, out _));
    }

    [Theory]
    [InlineData(DollarCommandKind.Sw)]
    [InlineData(DollarCommandKind.List)]
    [InlineData(DollarCommandKind.Begin)]
    [InlineData(DollarCommandKind.End)]
    [InlineData(DollarCommandKind.If)]
    [InlineData(DollarCommandKind.If1)]
    [InlineData(DollarCommandKind.If2)]
    [InlineData(DollarCommandKind.Else)]
    [InlineData(DollarCommandKind.Endif)]
    [InlineData(DollarCommandKind.Deferred)]
    [InlineData(DollarCommandKind.Unknown)]
    public void OtherKindsAreLeftForLaterStages(DollarCommandKind kind)
    {
        var resolver = CreateResolver();
        var store = new RecordingStore(new Dictionary<string, string>());

        Assert.False(resolver.TryResolve(
            DollarCommandNode.FromParts(kind, "$X", "Y"),
            new SourceResolutionContext(0),
            store,
            HeadLocation,
            out var result));
        Assert.Null(result);
        Assert.Equal(0, store.Calls);
    }

    [Fact]
    public void IncludeResolvesThroughTheStore()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "LD A,0"
        });

        Assert.True(TryResolve(DollarCommandKind.Include, "SUB.ASM", 0, store, out var result));
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal("LD A,0", result.ResolvedText);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void ChainResolvesThroughTheStoreAtEntryDepth()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["NEXT"] = "RET"
        });

        Assert.True(TryResolve(DollarCommandKind.Chain, "NEXT", 0, store, out var result));
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal("RET", result.ResolvedText);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void EmptySourceTextStillCountsAsSuccess()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["EMPTY"] = string.Empty
        });

        Assert.True(TryResolve(DollarCommandKind.Include, "EMPTY", 0, store, out var result));
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal(string.Empty, result.ResolvedText);
    }

    [Fact]
    public void StoreIsAskedWithTheOperandTextAsWritten()
    {
        var store = new RecordingStore(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "RET"
        });

        Assert.True(TryResolve(DollarCommandKind.Include, "SUB.ASM", 0, store, out var result));
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal(1, store.Calls);
        Assert.Equal("SUB.ASM", store.LastName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void IncludeInsideTheNestingLimitResolves(int depth)
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "RET"
        });

        Assert.True(TryResolve(DollarCommandKind.Include, "SUB.ASM", depth, store, out var result));
        Assert.NotNull(result);
        Assert.True(result!.Success);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void IncludePastTheNestingLimitFailsWithoutTouchingTheStore(int depth)
    {
        var store = new RecordingStore(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "RET"
        });

        Assert.True(TryResolve(DollarCommandKind.Include, "SUB.ASM", depth, store, out var result));
        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.Equal(string.Empty, result.ResolvedText);
        Assert.Equal(0, store.Calls);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CMD-001", diagnostic.Code.Value);
        Assert.Equal(HeadLocation, diagnostic.Location);
        Assert.StartsWith("Can't $INCLUDE!", diagnostic.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ChainInsideAnIncludeFailsWithoutTouchingTheStore(int depth)
    {
        var store = new RecordingStore(new Dictionary<string, string>
        {
            ["NEXT"] = "RET"
        });

        Assert.True(TryResolve(DollarCommandKind.Chain, "NEXT", depth, store, out var result));
        Assert.NotNull(result);
        Assert.False(result!.Success);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CMD-001", diagnostic.Code.Value);
        Assert.Equal(HeadLocation, diagnostic.Location);
        Assert.StartsWith("Can't $CHAIN!", diagnostic.Message);
    }

    [Theory]
    [InlineData(DollarCommandKind.Include, "Can't $INCLUDE!")]
    [InlineData(DollarCommandKind.Chain, "Can't $CHAIN!")]
    public void MissingNameFailsWithTheOriginalHead(DollarCommandKind kind, string head)
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>());

        Assert.True(TryResolve(kind, "MISSING", 0, store, out var result));
        Assert.NotNull(result);
        Assert.False(result!.Success);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CMD-001", diagnostic.Code.Value);
        Assert.Equal(HeadLocation, diagnostic.Location);
        Assert.StartsWith(head, diagnostic.Message);
        Assert.Contains("MISSING", diagnostic.Message);
    }

    [Theory]
    [InlineData(DollarCommandKind.Include, "Can't $INCLUDE!")]
    [InlineData(DollarCommandKind.Chain, "Can't $CHAIN!")]
    public void EmptyOperandFailsBeforeTheStoreLookup(DollarCommandKind kind, string head)
    {
        var store = new RecordingStore(new Dictionary<string, string>());

        Assert.True(TryResolve(kind, string.Empty, 0, store, out var result));
        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.Equal(0, store.Calls);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CMD-001", diagnostic.Code.Value);
        Assert.StartsWith(head, diagnostic.Message);
    }

    [Fact]
    public void ConstraintFailureWinsOverAMissingName()
    {
        var store = new RecordingStore(new Dictionary<string, string>());

        Assert.True(TryResolve(DollarCommandKind.Include, "MISSING", 4, store, out var result));
        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.Equal(0, store.Calls);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.StartsWith("Can't $INCLUDE!", diagnostic.Message);
        Assert.DoesNotContain("MISSING", diagnostic.Message);
    }

    [Fact]
    public void ParserOutputFlowsIntoTheResolver()
    {
        var parserServices = new ServiceCollection();
        parserServices.AddSyntax();
        using var parserProvider = parserServices.BuildServiceProvider();
        var parser = parserProvider.GetRequiredService<IDollarCommandParser>();
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "RET"
        });

        Assert.True(parser.TryParse(
            StatementNode.FromText("$INCLUDE SUB.ASM", 9),
            "main",
            12,
            out var parsed));
        Assert.NotNull(parsed);

        var resolver = CreateResolver();
        Assert.True(resolver.TryResolve(
            parsed!.Node,
            new SourceResolutionContext(0),
            store,
            new SourceLocation("main", 12, 9),
            out var result));
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal("RET", result.ResolvedText);
    }

    private static bool TryResolve(
        DollarCommandKind kind,
        string operand,
        int depth,
        ISourceStore store,
        out SourceResolutionResult? result) =>
        CreateResolver().TryResolve(
            DollarCommandNode.FromParts(kind, "$X", operand),
            new SourceResolutionContext(depth),
            store,
            HeadLocation,
            out result);

    private static IDollarCommandSourceResolver CreateResolver()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IDollarCommandSourceResolver>();
    }

    private sealed class RecordingStore : ISourceStore
    {
        private readonly Dictionary<string, string> _sources;

        internal RecordingStore(Dictionary<string, string> sources)
        {
            _sources = sources;
        }

        internal int Calls { get; private set; }

        internal string? LastName { get; private set; }

        public bool TryGetSource(string name, out string? text)
        {
            Calls++;
            LastName = name;
            return _sources.TryGetValue(name, out text);
        }
    }
}
