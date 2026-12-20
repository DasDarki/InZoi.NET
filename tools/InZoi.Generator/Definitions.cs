using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace InZoi.Generator;

internal sealed record Definitions(List<CommandDefinition> Commands, List<EventDefinition> Events, SortedDictionary<string, string[]> Identifiers)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static Definitions Read(string path) => Deserialize<Definitions>(JsonNode.Parse(File.ReadAllText(path)));

    public static T Deserialize<T>(JsonNode? node) => node.Deserialize<T>(Options) ?? throw new InvalidDataException("A definition is empty.");

    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options) + "\n");
    }
}

internal sealed record CommandDefinition(string Id, string Access, string Scope, bool Experimental, ParameterDefinition[] Params, JsonObject? Returns)
{
    public string Category => Id[..Id.LastIndexOf('.')];

    public string Action => Id[(Id.LastIndexOf('.') + 1)..];
}

internal sealed record ParameterDefinition(string Name, string Type, bool Optional, string[]? Enum = null);

internal sealed record EventDefinition(string Name, FieldDefinition[] Fields);

internal sealed record FieldDefinition(string Name, string Type);
