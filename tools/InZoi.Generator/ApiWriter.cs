using System.Text;

namespace InZoi.Generator;

internal sealed class ApiWriter(Configuration configuration, Definitions definitions)
{
    private const string Game = "InZoiGame";

    private readonly Dictionary<string, string> _enumerations = [];
    private readonly SourceBuilder _enumerationSource = CreateSource();

    public void Write()
    {
        Directory.CreateDirectory(configuration.Output);
        foreach (var file in Directory.EnumerateFiles(configuration.Output, "*.g.cs"))
        {
            File.Delete(file);
        }

        var results = CreateSource();
        var resultWriter = new ResultWriter(configuration, results);
        var commands = definitions.Commands
            .Where(command => !configuration.ExcludedCategories.Contains(command.Category))
            .Select(command => CreateMethod(command, resultWriter))
            .ToArray();
        foreach (var owner in commands.GroupBy(command => command.Owner))
        {
            Save(owner.Key, WriteOwner(owner.Key, [.. owner]));
        }

        Save("Results", results);
        Save("Enumerations", _enumerationSource);
        Save("Events", WriteEvents(resultWriter));
        Save("Identifiers", WriteIdentifiers());
        Save("GameJsonContext", WriteJsonContext(resultWriter.RootTypes));
        Console.WriteLine($"{commands.Length} commands written to {configuration.Output}");
    }

    private Method CreateMethod(CommandDefinition command, ResultWriter results)
    {
        var rule = configuration.GameCommands.Contains(command.Id)
            ? null
            : configuration.Owners.FirstOrDefault(owner =>
                owner.Categories?.Contains(command.Category) != false && command.Params.Any(parameter => parameter.Name == owner.Parameter));
        var parameters = command.Params
            .Where(parameter => parameter.Name != rule?.Parameter && !(rule is not null && parameter.Name == rule.Parameter + "s"))
            .OrderBy(parameter => parameter.Optional)
            .ToArray();
        return new Method(command, rule?.Type ?? Game, rule?.Parameter, parameters, results.WriteResult(command));
    }

    private SourceBuilder WriteOwner(string owner, Method[] methods)
    {
        var source = CreateSource();
        var isFlattened = methods.ToLookup(method => owner != Game
            ? configuration.FlattenedCategories.Contains(method.Command.Category)
            : method.Command.Category == "game");
        var categories = isFlattened[false].GroupBy(method => GetCategoryName(method.Command.Category)).OrderBy(category => category.Key, StringComparer.Ordinal).ToArray();
        source.Line();
        source.Block($"public partial class {owner}", () =>
        {
            foreach (var category in categories)
            {
                source.Line($"public {owner}{category.Key} {category.Key} => new(this);");
            }

            foreach (var method in isFlattened[true])
            {
                WriteMethod(source, method, "this");
            }
        });
        foreach (var category in categories)
        {
            source.Line();
            source.Block($"public readonly struct {owner}{category.Key}({owner} owner)", () =>
            {
                foreach (var method in category)
                {
                    WriteMethod(source, method, "owner");
                }
            });
        }

        return source;
    }

    private void WriteMethod(SourceBuilder source, Method method, string owner)
    {
        var name = Names.ToPascalCase(method.Command.Action) + "Async";
        var parameters = method.Parameters
            .Select(parameter => $"{GetParameterType(method.Command, parameter)}{(parameter.Optional ? "?" : "")} {Names.ToCamelCase(parameter.Name)}{(parameter.Optional ? " = null" : "")}")
            .Append("CancellationToken cancellationToken = default");
        var returnType = method.Result is null ? "Task" : $"Task<{method.Result}>";
        source.Line();
        source.Block($"public {returnType} {name}({string.Join(", ", parameters)})", () =>
        {
            source.Line("var arguments = new CommandArguments();");
            if (method.SelfParameter is not null)
            {
                source.Line($"arguments.Add(\"{method.SelfParameter}\", {owner});");
            }

            foreach (var parameter in method.Parameters)
            {
                var value = Names.ToCamelCase(parameter.Name);
                var text = parameter.Enum is null ? value : $"{value}{(parameter.Optional ? "?" : "")}.ToCommandText()";
                source.Line($"arguments.Add(\"{parameter.Name}\", {text});");
            }

            var call = method.Result is null ? "ExecuteAsync" : $"ExecuteAsync<{method.Result}>";
            source.Line($"return {owner}.Commands.{call}(\"{method.Command.Id}\", arguments, cancellationToken);");
        });
    }

    private string GetParameterType(CommandDefinition command, ParameterDefinition parameter)
    {
        if (parameter.Enum is not null)
        {
            return GetEnumeration(parameter);
        }

        if (parameter.Type == "string" && parameter.Name.EndsWith("entity_ids", StringComparison.Ordinal))
        {
            return "IEnumerable<Entity>";
        }

        return parameter.Type switch
        {
            "bool" => "bool",
            "int" => "long",
            "float" => "double",
            "entityId" when configuration.ParameterTypes.TryGetValue(command.Id, out var type) => type,
            "entityId" => configuration.EntityTypes.GetValueOrDefault(parameter.Name, "Entity"),
            _ => "string"
        };
    }

    private string GetEnumeration(ParameterDefinition parameter)
    {
        var key = string.Join('|', parameter.Enum!);
        if (_enumerations.TryGetValue(key, out var known))
        {
            return known;
        }

        var name = Names.ToPascalCase(parameter.Name) + "Option";
        for (var number = 2; _enumerations.ContainsValue(name); number++)
        {
            name = $"{Names.ToPascalCase(parameter.Name)}Option{number}";
        }

        _enumerations[key] = name;
        _enumerationSource.Line();
        _enumerationSource.Block($"public enum {name}", () =>
        {
            foreach (var value in parameter.Enum!)
            {
                _enumerationSource.Line($"{Names.ToPascalCase(value)},");
            }
        });
        _enumerationSource.Line();
        _enumerationSource.Block($"internal static class {name}Extensions", () =>
            _enumerationSource.Block($"public static string ToCommandText(this {name} value) => value switch", () =>
            {
                foreach (var value in parameter.Enum!)
                {
                    _enumerationSource.Line($"{name}.{Names.ToPascalCase(value)} => \"{value}\",");
                }

                _enumerationSource.Line("_ => throw new ArgumentOutOfRangeException(nameof(value))");
            }, "};"));
        return name;
    }

    private SourceBuilder WriteEvents(ResultWriter results)
    {
        var source = CreateSource();
        var events = definitions.Events.Select(definition => (Definition: definition, Type: Names.ToPascalCase(definition.Name) + "Event")).ToArray();
        foreach (var (definition, type) in events)
        {
            source.Line();
            source.Block($"public sealed record {type}", () =>
            {
                foreach (var field in definition.Fields)
                {
                    var name = field.Name.ToLowerInvariant();
                    var fieldType = field.Type switch
                    {
                        "entityId" => configuration.EntityTypes.GetValueOrDefault(name, "Entity") + "?",
                        "int" => "long",
                        "bool" => "bool",
                        "float" => "double",
                        _ => "string"
                    };
                    source.Line($"[JsonPropertyName(\"{name}\")]");
                    source.Line($"public {fieldType} {Names.ToPascalCase(name)} {{ get; init; }}{(fieldType == "string" ? " = \"\";" : "")}");
                    source.Line();
                }
            });
            results.RootTypes.Add(type);
        }

        WriteSubscriptions(source, "GameEvents", events, "Subscribe");
        WriteSubscriptions(source, "ZoiEvents", events.Where(entry => entry.Definition.Fields.Any(field => field is { Name: "entity_id", Type: "entityId" })), "SubscribeOwn");
        return source;
    }

    private static void WriteSubscriptions(SourceBuilder source, string owner, IEnumerable<(EventDefinition Definition, string Type)> events, string method)
    {
        source.Line();
        source.Block($"public sealed partial class {owner}", () =>
        {
            foreach (var (definition, type) in events)
            {
                var filter = method == "SubscribeOwn" ? ", payload => payload.EntityId" : "";
                source.Line($"public IDisposable On{Names.ToPascalCase(definition.Name)}(Action<{type}> handler) => {method}(\"{definition.Name}\", handler{filter});");
            }
        });
        if (owner == "GameEvents")
        {
            source.Line();
            source.Block("internal static class EventNames", () =>
                source.Line($"public static readonly string[] All = [{string.Join(", ", events.Select(entry => $"\"{entry.Definition.Name}\""))}];"));
        }
    }

    private SourceBuilder WriteIdentifiers()
    {
        var source = CreateSource();
        foreach (var (name, values) in definitions.Identifiers)
        {
            source.Line();
            source.Block($"public static class {name}", () =>
            {
                var used = new HashSet<string> { name };
                foreach (var value in values)
                {
                    var member = Names.ToPascalCase(value);
                    while (!used.Add(member))
                    {
                        member += "_";
                    }

                    source.Line($"public const string {member} = \"{value}\";");
                }
            });
        }

        return source;
    }

    private static SourceBuilder WriteJsonContext(IEnumerable<string> types)
    {
        var source = CreateSource();
        source.Line();
        source.Line("[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]");
        foreach (var type in types.Distinct())
        {
            source.Line($"[JsonSerializable(typeof({type}))]");
        }

        source.Line("internal sealed partial class GameJsonContext : JsonSerializerContext;");
        return source;
    }

    private string GetCategoryName(string category) => configuration.CategoryNames.GetValueOrDefault(category) ?? Names.ToPascalCase(category);

    private void Save(string name, SourceBuilder source) =>
        File.WriteAllText(Path.Combine(configuration.Output, name + ".g.cs"), $"namespace {configuration.Namespace};\n{source}".Insert(0, Header), new UTF8Encoding(false));

    private static SourceBuilder CreateSource() => new();

    private const string Header = "// <auto-generated />\n#nullable enable\n#pragma warning disable\nusing System.Text.Json;\nusing System.Text.Json.Serialization;\n\n";

    private sealed record Method(CommandDefinition Command, string Owner, string? SelfParameter, ParameterDefinition[] Parameters, string? Result);
}
