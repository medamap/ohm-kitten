using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class NativeObjectDeterminismTests
{
    [Fact]
    public void SameInputAlwaysYieldsIdenticalBytes()
    {
        var format = CreateFormat();
        var source = ObjectFixtures.CreateRichObject();

        var first = format.Write(source);
        for (var iteration = 0; iteration < 100; iteration++)
        {
            Assert.Equal(first, format.Write(ObjectFixtures.CreateRichObject()));
        }
    }

    [Fact]
    public void StringTableIsSortedRegardlessOfSourceMapOrder()
    {
        var format = CreateFormat();
        var forward = CreateTwoSourceObject(reverse: false);
        var reverse = CreateTwoSourceObject(reverse: true);

        var forwardStrings = StringsPayload(format.Write(forward));
        var reverseStrings = StringsPayload(format.Write(reverse));

        Assert.Equal(new[] { "a.asm", "z.asm" }, forwardStrings);
        Assert.Equal(forwardStrings, reverseStrings);
    }

    private static string[] StringsPayload(byte[] file)
    {
        var slice = ObjectFileEncoding.WalkSections(file)
            .Single(section => section.Kind == ObjectFileEncoding.SectionStrings);
        return ObjectFileEncoding.DecodeStringsPayload(file, slice);
    }

    private static SourceObject CreateTwoSourceObject(bool reverse)
    {
        var code = new SegmentId("code");
        var entries = new[]
        {
            new SourceMapEntry(new SegmentPosition(code, 0), new SourceLocation("z.asm", 1, 1)),
            new SourceMapEntry(new SegmentPosition(code, 1), new SourceLocation("a.asm", 2, 2)),
        };
        return new SourceObject(
            new SourceObjectMetadata("z80", "ohm-z80", "1.0", "1.0.0", ObjectFixtures.CustomCredits),
            new[] { new Segment(code, SegmentPlacement.Unassigned, new byte[] { 0x00, 0x00 }) },
            sourceMap: reverse ? entries.Reverse().ToArray() : entries);
    }

    private static ISourceObjectFormat CreateFormat()
    {
        using var provider = new ServiceCollection().AddObjectIO().BuildServiceProvider();
        return provider.GetRequiredService<ISourceObjectFormat>();
    }
}
