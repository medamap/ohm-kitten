using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Boundary discipline: the generator (unit-pinned), the boundary suite through the pack verifier, and the checked-in cases covering exactly the generated sets.</summary>
public sealed class CorpusBoundaryTests
{
    [Fact]
    public void ForWidth8_YieldsMinMaxAndOneOutside()
    {
        var values = BoundaryValues.ForWidth(8);

        Assert.Equal(
            new[] { ("min", 0u), ("max", 255u), ("max-plus-1", 256u) },
            values);
    }

    [Fact]
    public void ForWidth16_YieldsMinMaxAndOneOutside()
    {
        var values = BoundaryValues.ForWidth(16);

        Assert.Equal(
            new[] { ("min", 0u), ("max", 65535u), ("max-plus-1", 65536u) },
            values);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    [InlineData(-1)]
    public void OutOfRangeWidths_Throw(int bits) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => BoundaryValues.ForWidth(bits));

    [Fact]
    public void BoundarySuite_PassesThroughPackVerifier()
    {
        var cases = CorpusSuites.LoadSuite("boundary");
        var pack = CorpusSuites.ResolveWithKit("corpus-boundary", CorpusSuites.ToKit(cases));

        var report = PackFixtures.Verifier().Verify(pack, CorpusCaseAssembler.Wired());

        Assert.True(report.FailedCount == 0, CorpusValidTests.Describe(report));
        Assert.Equal(cases.Count, report.PassedCount);
        Assert.Equal(0, report.UndeterminedCount);
        Assert.True(report.IsAccepted);
    }

    [Fact]
    public void BoundaryCases_CoverExactlyTheGeneratedSets()
    {
        var cases = CorpusSuites.LoadSuite("boundary");
        var seen = new Dictionary<string, Dictionary<string, uint>>(StringComparer.Ordinal);

        foreach (var @case in cases)
        {
            var (field, slot) = ParseBoundaryId(@case.Id);
            var value = DecimalOperandOf(@case.Source);
            if (!seen.TryGetValue(field, out var slots))
            {
                slots = new Dictionary<string, uint>(StringComparer.Ordinal);
                seen[field] = slots;
            }

            slots[slot] = value;
        }

        Assert.Equal(2, seen.Count);
        AssertCovers("imm8", 8, seen);
        AssertCovers("imm16", 16, seen);
    }

    private static void AssertCovers(string field, int bits, Dictionary<string, Dictionary<string, uint>> seen)
    {
        Assert.True(seen.TryGetValue(field, out var slots));
        var generated = BoundaryValues.ForWidth(bits);
        Assert.Equal(generated.Count, slots.Count);
        foreach (var (slot, value) in generated)
        {
            Assert.True(slots.TryGetValue(slot, out var actual));
            Assert.Equal(value, actual);
        }
    }

    private static uint DecimalOperandOf(string source)
    {
        var comma = source.IndexOf(',');
        Assert.True(comma >= 0);
        var text = source.Substring(comma + 1).Trim();
        Assert.True(uint.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value));
        return value;
    }

    private static (string Field, string Slot) ParseBoundaryId(string id)
    {
        Assert.StartsWith("boundary-", id, StringComparison.Ordinal);
        var rest = id.Substring("boundary-".Length);
        string field;
        string slot;
        if (rest.StartsWith("imm8-", StringComparison.Ordinal))
        {
            field = "imm8";
            slot = rest.Substring("imm8-".Length);
        }
        else if (rest.StartsWith("imm16-", StringComparison.Ordinal))
        {
            field = "imm16";
            slot = rest.Substring("imm16-".Length);
        }
        else
        {
            throw new CorpusFormatException(string.Concat(id, ": boundary field must be imm8 or imm16."));
        }

        Assert.True(
            string.Equals(slot, "min", StringComparison.Ordinal)
            || string.Equals(slot, "max", StringComparison.Ordinal)
            || string.Equals(slot, "max-plus-1", StringComparison.Ordinal));
        return (field, slot);
    }
}
