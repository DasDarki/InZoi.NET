using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using UE4SS.Interop;

namespace InZoi.Api;

internal sealed unsafe partial class CodePatch(string pattern, int offset = 0)
{
    private const uint WritableCode = 0x40;
    private const uint CommittedMemory = 0x3000;
    private const int ReturnSize = 14;

    private byte[] _original = [];

    public nint Function { get; private set; }

    public bool IsApplied { get; private set; }

    public static byte[] CreateJump(nint target)
    {
        byte[] code = [0x48, 0xB8, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xE0];
        BinaryPrimitives.WriteInt64LittleEndian(code.AsSpan(2), target);
        return code;
    }

    public nint CreateEntry(int copiedBytes)
    {
        Find();
        var entry = VirtualAlloc(0, (nuint)(copiedBytes + ReturnSize), CommittedMemory, WritableCode);
        if (entry == 0)
        {
            throw new Win32Exception();
        }

        new ReadOnlySpan<byte>((void*)Function, copiedBytes).CopyTo(new Span<byte>((void*)entry, copiedBytes));
        var end = new Span<byte>((void*)(entry + copiedBytes), ReturnSize);
        ReadOnlySpan<byte> jumpWithoutRegister = [0xFF, 0x25, 0, 0, 0, 0];
        jumpWithoutRegister.CopyTo(end);
        BinaryPrimitives.WriteInt64LittleEndian(end[jumpWithoutRegister.Length..], Function + copiedBytes);
        return entry;
    }

    public void Apply(ReadOnlySpan<byte> code)
    {
        if (IsApplied)
        {
            return;
        }

        Find();

        _original = new ReadOnlySpan<byte>((void*)Function, code.Length).ToArray();
        Write(code);
        IsApplied = true;
    }

    public void Restore()
    {
        if (IsApplied)
        {
            Write(_original);
            IsApplied = false;
        }
    }

    private void Find()
    {
        if (Function == 0)
        {
            Function = NativeCode.FindFunction(pattern) + offset;
        }
    }

    private void Write(ReadOnlySpan<byte> code)
    {
        if (!VirtualProtect(Function, (nuint)code.Length, WritableCode, out var protection))
        {
            throw new Win32Exception();
        }

        code.CopyTo(new Span<byte>((void*)Function, code.Length));
        VirtualProtect(Function, (nuint)code.Length, protection, out _);
        FlushInstructionCache(GetCurrentProcess(), Function, (nuint)code.Length);
    }

    [LibraryImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtect(nint address, nuint size, uint protection, out uint previous);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial nint VirtualAlloc(nint address, nuint size, uint kind, uint protection);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FlushInstructionCache(nint process, nint address, nuint size);

    [LibraryImport("kernel32")]
    private static partial nint GetCurrentProcess();
}
