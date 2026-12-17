namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Immutable snapshot of the 12 assembler switches with priority resolution:
/// API override &gt; source-level $SW temporary change &gt; default (design v1.0 §2.1 R9, §6).
/// </summary>
public sealed class SessionSwitchSet : IEquatable<SessionSwitchSet>
{
    public const int SwitchCount = 12;

    private static readonly bool[] Defaults =
    [
        false, // A: ListAddressesWithoutObject
        false, // B: StopBatchOnError
        false, // C: ColonAsDataSeparator
        false, // K: AllowLowerCaseMnemonics
        true,  // L: CheckUndefinedInLabelDefinitions (ON by default so phase checks run unless disabled)
        false, // M: AllowMultiStatement
        false, // S: SaveObjectPerFileInSplitAssembly
        false, // T: ExpandTabsInListing
        false, // Y: MultiplicativePrecedence
        false, // 1: ListInPass1
        false, // ?: ConfirmBeforeSave
        false  // %: AllowPercentLeadingSymbols
    ];

    private readonly bool?[] _apiOverrides;
    private readonly bool?[] _sourceOverrides;

    private SessionSwitchSet(bool?[] apiOverrides, bool?[] sourceOverrides)
    {
        _apiOverrides = apiOverrides;
        _sourceOverrides = sourceOverrides;
    }

    /// <summary>Returns a switch set with no API or source overrides (all defaults).</summary>
    public static SessionSwitchSet Default { get; } = new(new bool?[SwitchCount], new bool?[SwitchCount]);

    /// <summary>Creates a switch set from API-level nullable overrides.</summary>
    public static SessionSwitchSet FromApiOverrides(IReadOnlyDictionary<SessionSwitchId, bool?>? apiOverrides)
    {
        var api = new bool?[SwitchCount];
        if (apiOverrides is not null)
        {
            foreach (var pair in apiOverrides)
            {
                ValidateSwitchId(pair.Key);
                api[(int)pair.Key] = pair.Value;
            }
        }

        return new SessionSwitchSet(api, new bool?[SwitchCount]);
    }

    /// <summary>Returns the effective boolean value of a switch (API &gt; $SW &gt; default).</summary>
    public bool IsEnabled(SessionSwitchId switchId)
    {
        ValidateSwitchId(switchId);
        var index = (int)switchId;
        return _apiOverrides[index] ?? _sourceOverrides[index] ?? Defaults[index];
    }

    /// <summary>Returns the API override for a switch, or null if unspecified.</summary>
    public bool? GetApiOverride(SessionSwitchId switchId)
    {
        ValidateSwitchId(switchId);
        return _apiOverrides[(int)switchId];
    }

    /// <summary>Returns the current source-level $SW override, or null if unset.</summary>
    public bool? GetSourceOverride(SessionSwitchId switchId)
    {
        ValidateSwitchId(switchId);
        return _sourceOverrides[(int)switchId];
    }

    /// <summary>
    /// Returns a new <see cref="SessionSwitchSet"/> with a source-level $SW change applied.
    /// If an API override exists for <paramref name="switchId"/>, the API override still wins
    /// when <see cref="IsEnabled"/> is queried (design v1.0 §2.1 R9).
    /// </summary>
    public SessionSwitchSet WithSourceOverride(SessionSwitchId switchId, bool value)
    {
        ValidateSwitchId(switchId);
        var nextSource = (bool?[])_sourceOverrides.Clone();
        nextSource[(int)switchId] = value;
        return new SessionSwitchSet(_apiOverrides, nextSource);
    }

    /// <summary>
    /// Tries to apply a $SW operand string (comma- or whitespace-separated tokens like
    /// <c>+M</c>, <c>-K</c>, <c>M+</c>, <c>K-</c>) and returns the updated switch set.
    /// </summary>
    public bool TryApplySourceDirective(string operandText, out SessionSwitchSet updated)
    {
        ArgumentNullException.ThrowIfNull(operandText);

        var nextSource = (bool?[])_sourceOverrides.Clone();
        var span = operandText.AsSpan().Trim();
        if (span.IsEmpty)
        {
            updated = this;
            return false;
        }

        var index = 0;
        var appliedAny = false;
        while (index < span.Length)
        {
            while (index < span.Length && (span[index] == ' ' || span[index] == '\t' || span[index] == ','))
            {
                index++;
            }

            if (index >= span.Length)
            {
                break;
            }

            var start = index;
            while (index < span.Length && span[index] != ' ' && span[index] != '\t' && span[index] != ',')
            {
                index++;
            }

            var token = span.Slice(start, index - start);
            if (!TryParseSwitchToggle(token, out var switchId, out var enabled))
            {
                updated = this;
                return false;
            }

            nextSource[(int)switchId] = enabled;
            appliedAny = true;
        }

        if (!appliedAny)
        {
            updated = this;
            return false;
        }

        updated = new SessionSwitchSet(_apiOverrides, nextSource);
        return true;
    }

    /// <summary>Maps an original single-character switch alias (ASCII case-insensitive for letters) to its typed id.</summary>
    public static bool TryParseAlias(char alias, out SessionSwitchId switchId)
    {
        var normalized = alias >= 'a' && alias <= 'z' ? (char)(alias - ('a' - 'A')) : alias;
        switch (normalized)
        {
            case 'A': switchId = SessionSwitchId.ListAddressesWithoutObject; return true;
            case 'B': switchId = SessionSwitchId.StopBatchOnError; return true;
            case 'C': switchId = SessionSwitchId.ColonAsDataSeparator; return true;
            case 'K': switchId = SessionSwitchId.AllowLowerCaseMnemonics; return true;
            case 'L': switchId = SessionSwitchId.CheckUndefinedInLabelDefinitions; return true;
            case 'M': switchId = SessionSwitchId.AllowMultiStatement; return true;
            case 'S': switchId = SessionSwitchId.SaveObjectPerFileInSplitAssembly; return true;
            case 'T': switchId = SessionSwitchId.ExpandTabsInListing; return true;
            case 'Y': switchId = SessionSwitchId.MultiplicativePrecedence; return true;
            case '1': switchId = SessionSwitchId.ListInPass1; return true;
            case '?': switchId = SessionSwitchId.ConfirmBeforeSave; return true;
            case '%': switchId = SessionSwitchId.AllowPercentLeadingSymbols; return true;
            default: switchId = default; return false;
        }
    }

    public bool Equals(SessionSwitchSet? other)
    {
        if (other is null)
        {
            return false;
        }

        for (var i = 0; i < SwitchCount; i++)
        {
            if (_apiOverrides[i] != other._apiOverrides[i]
                || _sourceOverrides[i] != other._sourceOverrides[i])
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is SessionSwitchSet other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        for (var i = 0; i < SwitchCount; i++)
        {
            hash.Add(_apiOverrides[i]);
            hash.Add(_sourceOverrides[i]);
        }

        return hash.ToHashCode();
    }

    private static bool TryParseSwitchToggle(ReadOnlySpan<char> token, out SessionSwitchId switchId, out bool enabled)
    {
        if (token.Length == 2)
        {
            if ((token[0] == '+' || token[0] == '-') && TryParseAlias(token[1], out switchId))
            {
                enabled = token[0] == '+';
                return true;
            }

            if ((token[1] == '+' || token[1] == '-') && TryParseAlias(token[0], out switchId))
            {
                enabled = token[1] == '+';
                return true;
            }
        }

        switchId = default;
        enabled = false;
        return false;
    }

    private static void ValidateSwitchId(SessionSwitchId switchId)
    {
        if (!Enum.IsDefined(typeof(SessionSwitchId), switchId))
        {
            throw new ArgumentOutOfRangeException(nameof(switchId), switchId, "Unknown session switch identifier.");
        }
    }
}
