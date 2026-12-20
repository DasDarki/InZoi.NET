using System.Text.Json;
using System.Text.Json.Nodes;

namespace InZoi.Generator;

internal sealed class SchemaInference(Configuration configuration)
{
    public JsonObject Infer(JsonNode? sample, string name = "") => sample switch
    {
        JsonObject value when configuration.DictionaryProperties.Contains(name) => new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = InferItems([.. value.Select(property => property.Value)])
        },
        JsonObject value => new JsonObject { ["type"] = "object", ["properties"] = InferProperties([value]) },
        JsonArray value => new JsonObject { ["type"] = "array", ["items"] = InferItems([.. value]) },
        JsonValue value => new JsonObject { ["type"] = InferScalar(value, name) },
        _ => []
    };

    private JsonObject InferItems(JsonNode?[] items)
    {
        if (items.Length > 0 && items.All(item => item is JsonObject))
        {
            return new JsonObject { ["type"] = "object", ["properties"] = InferProperties([.. items.Cast<JsonObject>()]) };
        }

        return items.Length > 0 ? Infer(items[0]) : [];
    }

    private JsonObject InferProperties(JsonObject[] samples)
    {
        var properties = new JsonObject();
        foreach (var property in samples.SelectMany(sample => sample).DistinctBy(property => property.Key))
        {
            var values = samples.Select(sample => sample[property.Key]).Where(value => value is not null).ToArray();
            var richest = values.MaxBy(value => value!.ToJsonString().Length);
            properties[property.Key] = Infer(richest, property.Key);
        }

        return properties;
    }

    private string InferScalar(JsonValue value, string name) => value.GetValueKind() switch
    {
        JsonValueKind.String => "string",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        _ => configuration.DecimalProperties.Contains(name) || value.ToJsonString().AsSpan().ContainsAny('.', 'e', 'E') ? "number" : "integer"
    };
}
