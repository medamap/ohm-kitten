using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class CpuAssemblyStateTests
{
    [Fact]
    public void EmptyStateHoldsNothing()
    {
        Assert.Equal(0, CpuAssemblyState.Empty.Count);
        Assert.False(CpuAssemblyState.Empty.TryGetValue("M", out _));
        Assert.False(CpuAssemblyState.Empty.Satisfies(new StateCondition("M", StateConditionOperator.Equals, "1")));
    }

    [Fact]
    public void InitialValuesSeedDeclaredVariables()
    {
        var state = CpuAssemblyState.FromInitialValues(new[]
        {
            new AssemblerStateVariable("M", new[] { "0", "1" }, "1"),
            new AssemblerStateVariable("X", new[] { "0", "1" }, "0"),
        });

        Assert.Equal(2, state.Count);
        Assert.True(state.TryGetValue("M", out var m));
        Assert.Equal("1", m);
        Assert.True(state.Satisfies(new StateCondition("X", StateConditionOperator.Equals, "0")));
        Assert.True(state.Satisfies(new StateCondition("X", StateConditionOperator.NotEquals, "1")));
        Assert.False(state.Satisfies(new StateCondition("X", StateConditionOperator.Equals, "1")));
    }

    [Fact]
    public void InvalidDeclarationsAreSkipped()
    {
        var state = CpuAssemblyState.FromInitialValues(new[]
        {
            new AssemblerStateVariable(" ", new[] { "0" }, "0"),
            new AssemblerStateVariable("M", new[] { "0", "1" }, "9"),
        });

        Assert.Equal(0, state.Count);
    }

    [Fact]
    public void WithReplacesAndKeepsOrder()
    {
        var state = CpuAssemblyState.Empty.With("X", "0").With("M", "1").With("X", "1");

        Assert.Equal(2, state.Count);
        Assert.True(state.TryGetValue("X", out var x));
        Assert.Equal("1", x);
        Assert.Equal(state, CpuAssemblyState.Empty.With("M", "1").With("X", "1"));
        Assert.NotEqual(state, CpuAssemblyState.Empty.With("M", "1"));
    }

    [Fact]
    public void StateVariableValidity()
    {
        Assert.True(new AssemblerStateVariable("M", new[] { "0", "1" }, "1").IsValid);
        Assert.False(new AssemblerStateVariable("M", Array.Empty<string>(), "1").IsValid);
        Assert.False(new AssemblerStateVariable("M", new[] { "0", "1" }, "9").IsValid);
        Assert.False(new AssemblerStateVariable("M", new[] { "0", " " }, "0").IsValid);
        Assert.False(new AssemblerStateVariable(" ", new[] { "0" }, "0").IsValid);
    }

    [Fact]
    public void StateTransitionValidity()
    {
        Assert.True(new StateTransition("SEP", "M", "1").IsValid);
        Assert.False(new StateTransition(" ", "M", "1").IsValid);
        Assert.False(new StateTransition("SEP", " ", "1").IsValid);
        Assert.False(new StateTransition("SEP", "M", " ").IsValid);
    }
}
