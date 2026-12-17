using System.Globalization;
using System.Text;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>
/// Renders listing documents to text. Row layout (address, object bytes, source
/// text, provenance annotations) is provisional until original-listing evidence
/// fixes it; the switch-linked behaviors (A/T/pass label) follow design §6.
/// </summary>
internal sealed class ListingFormatter : IListingFormatter
{
    private const int ObjectBytesPerRow = 4;

    public string Format(ListingDocument document, ListingOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);

        var output = new StringBuilder();
        output.Append("; OHM-Z80 assembly listing (pass ");
        output.Append(document.Pass.ToString(CultureInfo.InvariantCulture));
        output.Append(")\n");
        output.Append("; ");
        output.Append(document.Credits);
        output.Append('\n');

        for (var index = 0; index < document.Lines.Count; index++)
        {
            WriteLine(output, document.Lines[index], options);
        }

        return output.ToString();
    }

    private static void WriteLine(StringBuilder output, ListingLine line, ListingOptions options)
    {
        var bytes = line.Bytes.Span;
        var text = options.ExpandTabsInListing ? ExpandTabs(line.Text, options.TabWidth) : line.Text;

        if (bytes.Length == 0)
        {
            WriteDataRow(output, line.Address, bytes, text, 0, options.ListAddressesWithoutObject);
        }
        else
        {
            WriteDataRow(output, line.Address, bytes, text, 0, showAddress: true);
            for (var offset = ObjectBytesPerRow; offset < bytes.Length; offset += ObjectBytesPerRow)
            {
                var continuation = line.Address.HasValue
                    ? new Address((ushort)(line.Address.Value.Value + offset))
                    : (Address?)null;
                WriteDataRow(output, continuation, bytes, string.Empty, offset, showAddress: true);
            }
        }

        WriteProvenance(output, line.Provenance);
    }

    private static void WriteDataRow(
        StringBuilder output,
        Address? address,
        ReadOnlySpan<byte> bytes,
        string text,
        int offset,
        bool showAddress)
    {
        var rowStart = output.Length;

        if (showAddress && address.HasValue)
        {
            output.Append(address.Value.Value.ToString("X4", CultureInfo.InvariantCulture));
        }
        else
        {
            output.Append("    ");
        }

        output.Append("  ");

        var rowLength = Math.Min(ObjectBytesPerRow, bytes.Length - offset);
        for (var index = 0; index < ObjectBytesPerRow; index++)
        {
            if (index < rowLength)
            {
                output.Append(bytes[offset + index].ToString("X2", CultureInfo.InvariantCulture));
                output.Append(' ');
            }
            else
            {
                output.Append("   ");
            }
        }

        if (text.Length == 0)
        {
            while (output.Length > rowStart && output[output.Length - 1] == ' ')
            {
                output.Length--;
            }
        }
        else
        {
            output.Append("  ");
            output.Append(text);
        }

        output.Append('\n');
    }

    private static void WriteProvenance(StringBuilder output, LineProvenance provenance)
    {
        for (var index = 0; index < provenance.IncludeChain.Count; index++)
        {
            var frame = provenance.IncludeChain[index];
            output.Append("; include: ");
            WriteLocation(output, frame.IncludeLocation);
            output.Append(" -> ");
            output.Append(frame.IncludedSourceName);
            output.Append('\n');
        }

        for (var index = 0; index < provenance.ExpansionChain.Count; index++)
        {
            var frame = provenance.ExpansionChain[index];
            output.Append("; expand: ");
            WriteLocation(output, frame.CallLocation);
            output.Append(" -> ");
            WriteLocation(output, frame.DefinitionLocation);
            output.Append(" (");
            output.Append(frame.Kind == ExpansionKind.Macro ? frame.Name : "REPT");
            output.Append(")\n");
        }
    }

    private static void WriteLocation(StringBuilder output, SourceLocation location)
    {
        output.Append(location.SourceName);
        output.Append(':');
        output.Append(location.Line.ToString(CultureInfo.InvariantCulture));
        output.Append(':');
        output.Append(location.Column.ToString(CultureInfo.InvariantCulture));
    }

    private static string ExpandTabs(string text, int tabWidth)
    {
        if (text.IndexOf('\t') < 0)
        {
            return text;
        }

        var output = new StringBuilder(text.Length);
        var column = 0;
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\t')
            {
                do
                {
                    output.Append(' ');
                    column++;
                }
                while (column % tabWidth != 0);
            }
            else
            {
                output.Append(text[index]);
                column++;
            }
        }

        return output.ToString();
    }
}
