using OhmKitten.AssemblerCore.Application;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class SessionSwitchSetTests
{
    [Fact]
    public void Defaults_enable_L_and_disable_other_switches()
    {
        var switches = SessionSwitchSet.Default;

        Assert.True(switches.IsEnabled(SessionSwitchId.CheckUndefinedInLabelDefinitions));
        Assert.False(switches.IsEnabled(SessionSwitchId.ListAddressesWithoutObject));
        Assert.False(switches.IsEnabled(SessionSwitchId.StopBatchOnError));
        Assert.False(switches.IsEnabled(SessionSwitchId.AllowMultiStatement));
        Assert.False(switches.IsEnabled(SessionSwitchId.MultiplicativePrecedence));
        Assert.False(switches.IsEnabled(SessionSwitchId.ListInPass1));
        Assert.False(switches.IsEnabled(SessionSwitchId.ConfirmBeforeSave));
    }

    [Fact]
    public void Priority_is_api_override_over_source_sw_over_default()
    {
        var switches = SessionSwitchSet.FromApiOverrides(new Dictionary<SessionSwitchId, bool?>
        {
            [SessionSwitchId.AllowMultiStatement] = false,
            [SessionSwitchId.AllowLowerCaseMnemonics] = null
        });

        Assert.True(switches.TryApplySourceDirective("+M, +K", out var updated));
        Assert.False(updated.IsEnabled(SessionSwitchId.AllowMultiStatement)); // API false beats $SW +M
        Assert.True(updated.IsEnabled(SessionSwitchId.AllowLowerCaseMnemonics)); // $SW +K beats default false
    }

    [Fact]
    public void TryApplySourceDirective_accepts_prefix_and_suffix_signs_and_rejects_invalid()
    {
        var switches = SessionSwitchSet.Default;

        Assert.True(switches.TryApplySourceDirective("M+ -L +1 ?+", out var updated));
        Assert.True(updated.IsEnabled(SessionSwitchId.AllowMultiStatement));
        Assert.False(updated.IsEnabled(SessionSwitchId.CheckUndefinedInLabelDefinitions));
        Assert.True(updated.IsEnabled(SessionSwitchId.ListInPass1));
        Assert.True(updated.IsEnabled(SessionSwitchId.ConfirmBeforeSave));

        Assert.False(switches.TryApplySourceDirective("", out _));
        Assert.False(switches.TryApplySourceDirective("+Z", out _));
        Assert.False(switches.TryApplySourceDirective("M", out _));
    }
}
