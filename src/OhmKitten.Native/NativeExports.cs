using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using OhmKitten.AssemblerCore.Presentation;
using OhmKitten.Composition;

namespace OhmKitten.Native;

public static unsafe class NativeExports
{
    private const int Ok = 0;
    private const int Diagnostics = 1;
    private const int InvalidArgument = 2;
    private const int InternalError = 3;

    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly Lazy<OhmAssembler> Assembler = new(CreateAssembler);

    private static OhmAssembler CreateAssembler()
    {
        using var stream = typeof(NativeExports).Assembly.GetManifestResourceStream("z80.pack.json")
            ?? throw new InvalidOperationException("Missing embedded Z80 pack.");
        using var reader = new StreamReader(stream);
        return CpuPackAssemblerFactory.Create(reader.ReadToEnd());
    }

    // Sequential layouts mirror ohm_kitten.h.
    public struct Image
    {
        public byte* Bytes;
        public nuint Length;
        public ushort Address;
    }

    public struct Diagnostic
    {
        public byte* Code;
        public byte* Message;
        public byte* SourceName;
        public int Line;
        public int Column;
    }

    public struct Result
    {
        public Image* Images;
        public nuint ImageCount;
        public Diagnostic* Diagnostics;
        public nuint DiagnosticCount;
    }

    [UnmanagedCallersOnly(EntryPoint = "ohm_assemble", CallConvs = [typeof(CallConvCdecl)])]
    public static int Assemble(byte* source, byte* name, Result** output)
    {
        if (output == null)
            return InvalidArgument;

        *output = null;
        if (source == null)
            return InvalidArgument;

        Result* result = null;
        try
        {
            var text = Utf8.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(source));
            var entry = name == null ? "main" : Utf8.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name));
            if (string.IsNullOrWhiteSpace(entry))
                return InvalidArgument;

            var assembly = Assembler.Value.Facade.Assemble(text, entry);
            if (!assembly.Success && assembly.Diagnostics.Count == 0)
                return InternalError;

            result = (Result*)NativeMemory.AllocZeroed((nuint)sizeof(Result));
            if (assembly.Success)
                CopyImages(assembly, result);
            else
                CopyDiagnostics(assembly, result);

            *output = result;
            return assembly.Success ? Ok : Diagnostics;
        }
        catch (DecoderFallbackException)
        {
            return InvalidArgument;
        }
        catch (Exception)
        {
            // Managed exceptions must never cross the ABI.
            return InternalError;
        }
        finally
        {
            if (*output == null)
                Release(result);
        }
    }

    private static void CopyImages(AssemblyResult assembly, Result* result)
    {
        if (assembly.PlacedImages.Count == 0)
            return;

        var count = (nuint)assembly.PlacedImages.Count;
        result->Images = (Image*)NativeMemory.AllocZeroed(count, (nuint)sizeof(Image));
        result->ImageCount = count;
        for (int i = 0; i < assembly.PlacedImages.Count; i++)
        {
            var image = assembly.PlacedImages[i];
            ref var target = ref result->Images[i];
            target.Address = image.StartAddress.Value;
            target.Length = (nuint)image.Length;
            target.Bytes = (byte*)NativeMemory.Alloc(target.Length);
            image.Bytes.Span.CopyTo(new Span<byte>(target.Bytes, image.Length));
        }
    }

    private static void CopyDiagnostics(AssemblyResult assembly, Result* result)
    {
        var count = (nuint)assembly.Diagnostics.Count;
        result->Diagnostics = (Diagnostic*)NativeMemory.AllocZeroed(count, (nuint)sizeof(Diagnostic));
        result->DiagnosticCount = count;
        for (int i = 0; i < assembly.Diagnostics.Count; i++)
        {
            var diagnostic = assembly.Diagnostics[i];
            ref var target = ref result->Diagnostics[i];
            target.Code = (byte*)Marshal.StringToCoTaskMemUTF8(diagnostic.Code.Value);
            target.Message = (byte*)Marshal.StringToCoTaskMemUTF8(diagnostic.Message);
            if (diagnostic.Location is { } location)
            {
                target.SourceName = (byte*)Marshal.StringToCoTaskMemUTF8(location.SourceName);
                target.Line = location.Line;
                target.Column = location.Column;
            }
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ohm_free", CallConvs = [typeof(CallConvCdecl)])]
    public static void Free(Result* result) => Release(result);

    // Zero-initialized arrays also allow cleanup after a partial copy.
    private static void Release(Result* result)
    {
        if (result == null)
            return;

        for (nuint i = 0; i < result->ImageCount; i++)
            NativeMemory.Free(result->Images[i].Bytes);
        for (nuint i = 0; i < result->DiagnosticCount; i++)
        {
            var diagnostic = result->Diagnostics[i];
            Marshal.FreeCoTaskMem((nint)diagnostic.Code);
            Marshal.FreeCoTaskMem((nint)diagnostic.Message);
            Marshal.FreeCoTaskMem((nint)diagnostic.SourceName);
        }
        NativeMemory.Free(result->Images);
        NativeMemory.Free(result->Diagnostics);
        NativeMemory.Free(result);
    }
}
