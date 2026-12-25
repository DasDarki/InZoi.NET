using System.Runtime.InteropServices;
using UE4SS.Interop;

namespace InZoi.Api;

internal sealed unsafe class NativeCommandArguments : IDisposable
{
    private const int InlineElements = 128;
    private const int NoIndex = -1;

    private readonly Header* _header;
    private readonly Element* _elements;

    public NativeCommandArguments(IReadOnlyDictionary<string, string> arguments)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(arguments.Count, InlineElements);
        _header = (Header*)NativeMemory.AlignedAlloc((nuint)sizeof(Header), 16);
        *_header = new Header { MaximumBits = InlineElements, FirstFreeIndex = NoIndex };
        if (arguments.Count == 0)
        {
            return;
        }

        _elements = (Element*)NativeMemory.Alloc((nuint)arguments.Count, (nuint)sizeof(Element));
        foreach (var (index, (name, value)) in arguments.Index())
        {
            _elements[index] = new Element
            {
                Name = UnrealName.Create(name),
                Value = NativeString.Create(value),
                NextIndex = index - 1
            };
            _header->AllocatedElements[index / 32] |= 1u << (index % 32);
        }

        _header->Elements = _elements;
        _header->Count = _header->Capacity = _header->BitCount = arguments.Count;
        _header->FirstBucket = arguments.Count - 1;
        _header->BucketCount = 1;
    }

    public nint Address => (nint)_header;

    public void Dispose()
    {
        for (var index = 0; index < _header->Count; index++)
        {
            _elements[index].Value.Free();
        }

        NativeMemory.Free(_elements);
        NativeMemory.AlignedFree(_header);
    }

    [StructLayout(LayoutKind.Explicit, Size = 96)]
    private struct Header
    {
        [FieldOffset(16)]
        public Element* Elements;

        [FieldOffset(24)]
        public int Count;

        [FieldOffset(28)]
        public int Capacity;

        [FieldOffset(32)]
        public fixed uint AllocatedElements[InlineElements / 32];

        [FieldOffset(56)]
        public int BitCount;

        [FieldOffset(60)]
        public int MaximumBits;

        [FieldOffset(64)]
        public int FirstFreeIndex;

        [FieldOffset(72)]
        public int FirstBucket;

        [FieldOffset(88)]
        public int BucketCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Element
    {
        public long Name;
        public NativeString Value;
        public int NextIndex;
        public int BucketIndex;
    }
}
