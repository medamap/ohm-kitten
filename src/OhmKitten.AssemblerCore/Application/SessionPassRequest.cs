using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>Immutable inputs for one pass executed by <see cref="ISessionPassEngine"/>.</summary>
public sealed class SessionPassRequest
{
    public SessionPassRequest(
        int passNumber,
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration configuration,
        ISessionPassState? previousPassState = null)
    {
        if (passNumber is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(passNumber), passNumber, "A session pass must be 1 or 2.");
        }

        ArgumentNullException.ThrowIfNull(sourceStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);
        ArgumentNullException.ThrowIfNull(configuration);

        PassNumber = passNumber;
        SourceStore = sourceStore;
        EntrySource = entrySource;
        Configuration = configuration;
        PreviousPassState = previousPassState;
    }

    public int PassNumber { get; }

    public ISourceStore SourceStore { get; }

    public string EntrySource { get; }

    public AssemblySessionConfiguration Configuration { get; }

    /// <summary>Pass 1 state supplied to pass 2 for forward-reference resolution; null during pass 1.</summary>
    public ISessionPassState? PreviousPassState { get; }
}
