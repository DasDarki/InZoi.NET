using System.Text.Json;
using System.Text.Json.Nodes;

namespace InZoi.Generator;

internal sealed record Configuration
{
    public required string Definitions { get; init; }

    public required string Output { get; init; }

    public required string Namespace { get; init; }

    public required string[] ExcludedCategories { get; init; }

    public required OwnerRule[] Owners { get; init; }

    public required string[] GameCommands { get; init; }

    public required string[] FlattenedCategories { get; init; }

    public required Dictionary<string, string> CategoryNames { get; init; }

    public required Dictionary<string, string> EntityTypes { get; init; }

    public required Dictionary<string, string> ParameterTypes { get; init; }

    public required Dictionary<string, string> RecordEntityTypes { get; init; }

    public required Dictionary<string, string> Identifiers { get; init; }

    public required string[] DictionaryProperties { get; init; }

    public required string[] DecimalProperties { get; init; }

    public required Dictionary<string, JsonObject> Samples { get; init; }

    public static Configuration Read(string path)
    {
        var configuration = JsonSerializer.Deserialize<Configuration>(File.ReadAllText(path), JsonSerializerOptions.Web)
            ?? throw new InvalidDataException($"{path} is empty.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        return configuration with
        {
            Definitions = Path.GetFullPath(configuration.Definitions, directory),
            Output = Path.GetFullPath(configuration.Output, directory)
        };
    }
}

internal sealed record OwnerRule(string Type, string Parameter, string[]? Categories = null);
