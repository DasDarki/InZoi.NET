using System.Runtime.InteropServices;

namespace InZoi.Api;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeString
{
    public char* Characters;
    public int Count;
    public int Capacity;

    public static NativeString Create(string text)
    {
        var count = text.Length + 1;
        var characters = (char*)NativeMemory.AllocZeroed((nuint)count, sizeof(char));
        text.CopyTo(new Span<char>(characters, text.Length));
        return new NativeString { Characters = characters, Count = count, Capacity = count };
    }

    public readonly void Free() => NativeMemory.Free(Characters);

    public override readonly string ToString() => Count > 1 ? new string(Characters, 0, Count - 1) : "";
}
