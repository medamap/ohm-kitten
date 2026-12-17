using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Fluent builder for <see cref="OhmAssembler.Create(Action{OhmAssemblerBuilder}?)"/>
/// (design v1.0 §8.1, addendum §2.2).
/// CPU packs are registered explicitly; no reflection discovery or hardcoded CPU tables are used.
/// </summary>
public sealed class OhmAssemblerBuilder
{
    private readonly List<ResolvedCpuPack> _cpuPacks = new();
    private readonly List<Action<IServiceCollection>> _serviceConfigurators = new();

    internal IReadOnlyList<ResolvedCpuPack> CpuPacks => _cpuPacks;

    internal IReadOnlyList<Action<IServiceCollection>> ServiceConfigurators => _serviceConfigurators;

    /// <summary>Registers a resolved CPU definition pack.</summary>
    public OhmAssemblerBuilder AddCpuPack(ResolvedCpuPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        _cpuPacks.Add(pack);
        return this;
    }

    /// <summary>Registers a verified CPU definition pack.</summary>
    public OhmAssemblerBuilder AddCpuPack(VerifiedCpuPack verifiedPack)
    {
        ArgumentNullException.ThrowIfNull(verifiedPack);
        _cpuPacks.Add(verifiedPack.Pack);
        return this;
    }

    /// <summary>Registers multiple resolved CPU definition packs.</summary>
    public OhmAssemblerBuilder AddCpuPacks(IEnumerable<ResolvedCpuPack> packs)
    {
        ArgumentNullException.ThrowIfNull(packs);
        foreach (var pack in packs)
        {
            AddCpuPack(pack);
        }

        return this;
    }

    /// <summary>Applies additional service registrations after standard composition wiring.</summary>
    public OhmAssemblerBuilder ConfigureServices(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _serviceConfigurators.Add(configure);
        return this;
    }
}
