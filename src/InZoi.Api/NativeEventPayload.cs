using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using UE4SS.Interop;

namespace InZoi.Api;

[StructLayout(LayoutKind.Explicit)]
internal unsafe struct NativeEventPayload
{
    [FieldOffset(0)]
    private Field _inlineFields;

    [FieldOffset(320)]
    private Field* _allocatedFields;

    [FieldOffset(328)]
    private int _count;

    public string ToJson()
    {
        var json = new JsonObject();
        fixed (Field* inlineFields = &_inlineFields)
        {
            var fields = _allocatedFields is null ? inlineFields : _allocatedFields;
            for (var index = 0; index < _count; index++)
            {
                json[UnrealName.GetText(fields[index].Name).ToLowerInvariant()] = fields[index].ToJson();
            }
        }

        return json.ToJsonString();
    }

    private enum FieldKind : byte
    {
        Integer = 0,
        Number = 1,
        Boolean = 2,
        Text = 3,
        Structure = 4,
        Entity = 5
    }

    [StructLayout(LayoutKind.Explicit, Size = 80)]
    private struct Field
    {
        [FieldOffset(0)]
        public long Name;

        [FieldOffset(8)]
        public FieldKind Kind;

        [FieldOffset(16)]
        public long Integer;

        [FieldOffset(24)]
        public double Number;

        [FieldOffset(32)]
        public byte Boolean;

        [FieldOffset(40)]
        public NativeString Text;

        public readonly JsonNode? ToJson() => Kind switch
        {
            FieldKind.Integer or FieldKind.Entity => Integer,
            FieldKind.Number => Number,
            FieldKind.Boolean => Boolean != 0,
            FieldKind.Text => Text.ToString(),
            _ => null
        };
    }
}
