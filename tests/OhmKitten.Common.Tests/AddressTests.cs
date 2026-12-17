using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class AddressTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(65535, 65535)]
    [InlineData(42, 42)]
    public void TryCreateAcceptsValuesInTheZ80AddressSpace(int input, int expected)
    {
        Assert.True(Address.TryCreate(input, out var address));
        Assert.Equal((ushort)expected, address.Value);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void TryCreateRejectsValuesOutsideTheZ80AddressSpace(int input)
    {
        Assert.False(Address.TryCreate(input, out _));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(65535, -1, 65534)]
    [InlineData(120, 20, 140)]
    public void TryAddAcceptsOffsetsThatRemainInRange(int initial, int offset, int expected)
    {
        var address = new Address((ushort)initial);

        Assert.True(address.TryAdd(offset, out var result));
        Assert.Equal((ushort)expected, result.Value);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(65535, 1)]
    [InlineData(65535, int.MaxValue)]
    [InlineData(0, int.MinValue)]
    public void TryAddRejectsOverflowAndUnderflow(int initial, int offset)
    {
        var address = new Address((ushort)initial);

        Assert.False(address.TryAdd(offset, out _));
    }

    [Fact]
    public void AddressEqualityAndOrderingUseTheNumericValue()
    {
        var first = new Address(0x1234);
        var equal = new Address(0x1234);
        var later = new Address(0x1235);

        Assert.Equal(first, equal);
        Assert.True(first == equal);
        Assert.True(first != later);
        Assert.True(first.CompareTo(later) < 0);
    }
}
