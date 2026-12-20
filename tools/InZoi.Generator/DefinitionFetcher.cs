using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace InZoi.Generator;

internal sealed partial class DefinitionFetcher(GameServer server, Configuration configuration)
{
    private const int PageSize = 100;

    public async Task FetchAsync()
    {
        var commands = new List<CommandDefinition>();
        foreach (var id in await GetCommandIdsAsync())
        {
            var help = await server.CallToolAsync("cli_help", new JsonObject { ["command"] = id });
            var definition = Definitions.Deserialize<CommandDefinition>(JsonNode.Parse(help.Text[(help.Text.IndexOf("\n{\"id\"", StringComparison.Ordinal) + 1)..]));
            commands.Add(definition with { Returns = NormalizeSchema(definition.Returns) as JsonObject });
        }

        await InferReturnsAsync(commands);
        var events = Definitions.Deserialize<List<EventDefinition>>((await server.ExecuteAsync("event.list")).ReadJson());
        var identifiers = new SortedDictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (name, table) in configuration.Identifiers)
        {
            var rows = await server.ExecuteAsync("data.list_rows", new JsonObject { ["alias"] = table });
            identifiers[name] = Definitions.Deserialize<string[]>(rows.ReadJson());
        }

        commands.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
        events.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
        new Definitions(commands, events, identifiers).Write(configuration.Definitions);
        Console.WriteLine($"{commands.Count} commands, {events.Count} events and {identifiers.Count} identifier tables fetched");
    }

    private async Task<List<string>> GetCommandIdsAsync()
    {
        var ids = new List<string>();
        for (var hasMore = true; hasMore;)
        {
            var page = await server.CallToolAsync("cli_list", new JsonObject { ["limit"] = PageSize, ["offset"] = ids.Count });
            var found = CommandLine().Matches(page.Text).Select(match => match.Groups[1].Value).ToArray();
            ids.AddRange(found);
            hasMore = found.Length == PageSize;
        }

        return ids;
    }

    private async Task InferReturnsAsync(List<CommandDefinition> commands)
    {
        var inference = new SchemaInference(configuration);
        var variables = await GetVariablesAsync();
        for (var index = 0; index < commands.Count; index++)
        {
            var command = commands[index];
            if (command.Returns?["properties"] is not null || command.Returns?["items"]?["properties"] is not null
                || !configuration.Samples.TryGetValue(command.Id, out var sample))
            {
                continue;
            }

            var arguments = new JsonObject(sample.Select(argument => KeyValuePair.Create(argument.Key, Resolve(argument.Value, variables))));
            var response = await server.ExecuteAsync(command.Id, arguments);
            if (response.IsError || response.ReadJson() is not { } value)
            {
                Console.Error.WriteLine($"No sample for {command.Id}: {response.Text}");
                continue;
            }

            commands[index] = command with { Returns = inference.Infer(value) };
        }
    }

    private async Task<Dictionary<string, JsonNode?>> GetVariablesAsync()
    {
        var characters = (await server.ExecuteAsync("world.list_characters", new JsonObject { ["limit"] = 1 })).ReadJson();
        var objects = (await server.ExecuteAsync("entity.scan_objects", new JsonObject { ["limit"] = 1, ["radius"] = 1000 })).ReadJson();
        return new Dictionary<string, JsonNode?>
        {
            ["$player"] = (await server.ExecuteAsync("entity.get_possessed")).ReadJson()?["entity_id"],
            ["$character"] = characters?["characters"]?[0]?["entity_id"],
            ["$object"] = objects?["objects"]?.AsArray().FirstOrDefault()?["entity_id"]
        };
    }

    private static JsonNode? Resolve(JsonNode? value, Dictionary<string, JsonNode?> variables) =>
        value is JsonValue text && text.TryGetValue<string>(out var name) && variables.TryGetValue(name, out var variable)
            ? variable?.DeepClone()
            : value?.DeepClone();

    private static JsonNode? NormalizeSchema(JsonNode? schema)
    {
        if (schema is not JsonObject value)
        {
            return schema?.DeepClone();
        }

        var normalized = new JsonObject { ["type"] = value["type"]?.DeepClone() };
        if (value["properties"] is JsonObject properties)
        {
            normalized["properties"] = new JsonObject(properties.Select(property => KeyValuePair.Create(property.Key, NormalizeSchema(property.Value))));
        }

        if (value["items"] is { } items)
        {
            normalized["items"] = NormalizeSchema(items);
        }

        return normalized;
    }

    [GeneratedRegex(@"^\s*(?:\(experimental\) |\[Experimental\] )?([a-z0-9_]+(?:\.[a-z0-9_]+)+) - ", RegexOptions.Multiline)]
    private static partial Regex CommandLine();
}
