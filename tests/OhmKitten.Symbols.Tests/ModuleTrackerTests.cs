using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class ModuleTrackerTests
{
    private static readonly SourceLocation BeginLocation = new("main", 2, 1);
    private static readonly SourceLocation EndLocation = new("main", 9, 1);

    [Fact]
    public void ModuleLimitMatchesTheOriginalManualValue()
    {
        Assert.Equal(254, ModuleLimits.MaxModules);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var tracker = new ModuleTracker();
        SourceLocation? invalidLocation = new SourceLocation();

        Assert.Throws<ArgumentException>(() => tracker.OpenModule("M", invalidLocation));
        Assert.Throws<ArgumentException>(() => tracker.CloseModule(invalidLocation));
    }

    [Fact]
    public void BalancedPairIsClean()
    {
        var tracker = new ModuleTracker();

        Assert.Empty(tracker.OpenModule("MOD", BeginLocation));
        Assert.True(tracker.IsModuleOpen);
        Assert.Equal(1, tracker.ModuleCount);
        Assert.Equal(1, tracker.CurrentModuleIndex);
        Assert.Equal("MOD", tracker.CurrentModuleName);
        Assert.Equal(BeginLocation, tracker.CurrentModuleLocation);

        Assert.Empty(tracker.CloseModule(EndLocation));
        Assert.False(tracker.IsModuleOpen);
        Assert.Equal(1, tracker.ModuleCount);
        Assert.Equal(0, tracker.CurrentModuleIndex);
        Assert.Null(tracker.CurrentModuleName);
        Assert.Null(tracker.CurrentModuleLocation);

        Assert.Empty(tracker.CollectUnclosedModuleDiagnostics());
    }

    [Fact]
    public void AnonymousModuleNameIsKeptVerbatim()
    {
        var tracker = new ModuleTracker();

        Assert.Empty(tracker.OpenModule(null, null));
        Assert.True(tracker.IsModuleOpen);
        Assert.Null(tracker.CurrentModuleName);
        Assert.Null(tracker.CurrentModuleLocation);

        Assert.Empty(tracker.CloseModule(null));
        Assert.False(tracker.IsModuleOpen);
    }

    [Fact]
    public void EndWithoutBeginReportsMissingBegin()
    {
        var tracker = new ModuleTracker();

        var diagnostics = tracker.CloseModule(EndLocation);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-CMD-002", diagnostic.Code.Value);
        Assert.Equal("Missing $BEGIN: no $BEGIN is open.", diagnostic.Message);
        Assert.Equal(EndLocation, diagnostic.Location);
        Assert.Equal(0, tracker.ModuleCount);
        Assert.False(tracker.IsModuleOpen);
    }

    [Fact]
    public void NestedBeginReportsMissingEndAndKeepsTheOldModule()
    {
        var tracker = new ModuleTracker();
        tracker.OpenModule("FIRST", BeginLocation);

        var diagnostics = tracker.OpenModule("SECOND", EndLocation);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-CMD-002", diagnostic.Code.Value);
        Assert.Equal("Missing $END: a $BEGIN is already open.", diagnostic.Message);
        Assert.Equal(EndLocation, diagnostic.Location);
        Assert.Equal(1, tracker.ModuleCount);
        Assert.True(tracker.IsModuleOpen);
        Assert.Equal("FIRST", tracker.CurrentModuleName);
        Assert.Equal(BeginLocation, tracker.CurrentModuleLocation);
    }

    [Fact]
    public void UnclosedModuleReportsMissingEndAtTheBeginPosition()
    {
        var tracker = new ModuleTracker();
        tracker.OpenModule("MOD", BeginLocation);

        var diagnostics = tracker.CollectUnclosedModuleDiagnostics();

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-CMD-002", diagnostic.Code.Value);
        Assert.Equal("Missing $END: the last $BEGIN has no $END.", diagnostic.Message);
        Assert.Equal(BeginLocation, diagnostic.Location);
    }

    [Fact]
    public void SequentialModulesCountUp()
    {
        var tracker = new ModuleTracker();

        for (var index = 0; index < 3; index++)
        {
            Assert.Empty(tracker.OpenModule("M", null));
            Assert.Equal(index + 1, tracker.CurrentModuleIndex);
            Assert.Empty(tracker.CloseModule(null));
        }

        Assert.Equal(3, tracker.ModuleCount);
        Assert.False(tracker.IsModuleOpen);
    }

    [Fact]
    public void TwoHundredFiftyFourthModuleOpensAndTwoHundredFiftyFifthIsRejected()
    {
        var tracker = new ModuleTracker();
        for (var index = 0; index < 254; index++)
        {
            Assert.Empty(tracker.OpenModule("M", null));
            Assert.Empty(tracker.CloseModule(null));
        }

        Assert.Equal(254, tracker.ModuleCount);

        var diagnostics = tracker.OpenModule("OVER", EndLocation);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-CMD-002", diagnostic.Code.Value);
        Assert.Equal("Too many modules!: more than 254 modules are defined.", diagnostic.Message);
        Assert.Equal(EndLocation, diagnostic.Location);
        Assert.Equal(254, tracker.ModuleCount);
        Assert.False(tracker.IsModuleOpen);
    }
}
