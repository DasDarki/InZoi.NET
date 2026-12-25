using System.Text.Json;
using System.Text.Json.Serialization;

namespace InZoi.Api;

internal sealed class EntityConverter<T>(Func<long, T> create) : JsonConverter<T> where T : Entity
{
    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var id = reader.GetInt64();
        return id > 0 ? create(id) : null;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Id);
}
