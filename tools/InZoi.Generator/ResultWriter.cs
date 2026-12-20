using System.Text.Json.Nodes;

namespace InZoi.Generator;

internal sealed class ResultWriter(Configuration configuration, SourceBuilder source)
{
    private static readonly string[] VectorProperties = ["x", "y", "z"];
    private static readonly string[] RotationProperties = ["pitch", "yaw", "roll"];

    private readonly HashSet<string> _records = [];

    public List<string> RootTypes { get; } = [];

    public string? WriteResult(CommandDefinition command)
    {
        if (command.Returns is null)
        {
            return null;
        }

        var action = command.Action.StartsWith("get_", StringComparison.Ordinal) ? command.Action["get_".Length..] : command.Action;
        var name = Names.ToPascalCase($"{command.Category}_{action}");
        var nested = new List<(string Name, JsonObject Schema)>();
        var isObject = command.Returns["properties"] is JsonObject { Count: > 0 };
        var type = isObject ? name + "Result" : GetType(command.Returns, name, nested);
        if (isObject)
        {
            WriteRecord(type, (JsonObject)command.Returns["properties"]!);
        }

        foreach (var (nestedName, schema) in nested)
        {
            WriteRecord(nestedName, schema);
        }

        RootTypes.Add(type);
        return type;
    }

    private void WriteRecord(string name, JsonObject properties)
    {
        if (!_records.Add(name))
        {
            throw new InvalidDataException($"The type {name} was generated twice.");
        }

        source.Line();
        var nested = new List<(string Name, JsonObject Schema)>();
        source.Block($"public sealed record {name}", () =>
        {
            foreach (var (property, schema) in properties)
            {
                var type = GetPropertyType(name, property, schema as JsonObject ?? [], nested);
                source.Line($"[JsonPropertyName(\"{property}\")]");
                source.Line($"public {type} {Names.ToPascalCase(property)} {{ get; init; }}{GetInitializer(type)}");
                source.Line();
            }
        });
        foreach (var (nestedName, schema) in nested)
        {
            WriteRecord(nestedName, schema);
        }
    }

    private static string GetInitializer(string type) => type switch
    {
        "string" => " = \"\";",
        _ when type.StartsWith("IReadOnlyList<", StringComparison.Ordinal) => " = [];",
        _ when type.StartsWith("IReadOnlyDictionary<", StringComparison.Ordinal) => $" = new {type["IReadOnly".Length..]}();",
        _ => ""
    };

    private string GetPropertyType(string record, string property, JsonObject schema, List<(string, JsonObject)> nested)
    {
        if ((string?)schema["type"] == "integer" && GetEntityType(record, property) is { } entity)
        {
            return entity + "?";
        }

        if ((string?)schema["type"] == "array" && (string?)schema["items"]?["type"] == "integer" && GetEntityType(record, Names.ToSingular(property)) is { } itemEntity)
        {
            return $"IReadOnlyList<{itemEntity}>";
        }

        var type = GetType(schema, GetStem(record) + Names.ToPascalCase(Names.ToSingular(property)), nested);
        return schema["properties"] is JsonObject { Count: > 0 } ? type + "?" : type;
    }

    private string GetType(JsonObject schema, string name, List<(string, JsonObject)> nested)
    {
        switch ((string?)schema["type"])
        {
            case "string":
                return "string";
            case "boolean":
                return "bool";
            case "integer":
                return "long";
            case "number":
                return "double";
            case "array" when schema["items"] is JsonObject items:
                return $"IReadOnlyList<{GetType(items, name, nested)}>";
            case "object" when schema["additionalProperties"] is JsonObject values:
                return $"IReadOnlyDictionary<string, {GetType(values, name, nested)}>";
            case "object" when schema["properties"] is JsonObject { Count: > 0 } properties:
                if (Matches(properties, VectorProperties))
                {
                    return "Vector";
                }

                if (Matches(properties, RotationProperties))
                {
                    return "Rotation";
                }

                nested.Add((name + "Data", properties));
                return name + "Data";
            default:
                return "JsonElement";
        }
    }

    private string? GetEntityType(string record, string property)
    {
        if (property == "entity_id" && configuration.RecordEntityTypes.Keys.FirstOrDefault(record.EndsWith) is { } recordName)
        {
            return configuration.RecordEntityTypes[recordName];
        }

        if (configuration.EntityTypes.TryGetValue(property, out var type))
        {
            return type;
        }

        return property.EndsWith("entity_id", StringComparison.Ordinal) ? "Entity" : null;
    }

    private static string GetStem(string record) =>
        record.EndsWith("Result", StringComparison.Ordinal) ? record[..^"Result".Length] : record[..^"Data".Length];

    private static bool Matches(JsonObject properties, string[] names) =>
        properties.Count == names.Length && names.All(properties.ContainsKey);
}
