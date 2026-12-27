using OhmKitten.Pure.Cli;
using Xunit;

namespace OhmKitten.Pure.Cli.Tests;

public sealed class AssemblyModeCliTests
{
    [Fact]
    public void ContradictoryModeOptionsFail()
    {
        using var errors = new StringWriter();
        var exit = PureZ80CliApp.Run(["--modern", "--traditional", "main.asm"], TextWriter.Null, errors);
        Assert.Equal(PureZ80CliApp.ExitUsageOrIoError, exit);
        Assert.Contains("cannot be combined", errors.ToString());
    }

    [Fact]
    public void ForceTraditionalAllowsOutputAndKeepsAssemblyWarning()
    {
        var source = Path.GetTempFileName();
        var output = source + ".bin";
        try
        {
            File.WriteAllText(source, " NAMESPACE DATA\nitem: DW item+3");
            using var errors = new StringWriter();
            Assert.Equal(PureZ80CliApp.ExitAssemblyError,
                PureZ80CliApp.Run([source, "--modern", "-o", output], TextWriter.Null, errors));
            Assert.False(File.Exists(output));
            Assert.Equal(PureZ80CliApp.ExitSuccess,
                PureZ80CliApp.Run([source, "--modern", "--force-traditional", "-o", output], TextWriter.Null, errors));
            Assert.Contains("warning OHM-LNK-061", errors.ToString());
            Assert.Equal(new byte[] { 3, 0 }, File.ReadAllBytes(output));
        }
        finally
        {
            File.Delete(source);
            File.Delete(output);
        }
    }
}
