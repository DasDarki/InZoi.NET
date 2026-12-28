using System.Text.Json.Nodes;

namespace InZoi.Api;

public sealed record InteractionMenuContext(
    InteractionTargets Target,
    bool IsSelf,
    string? ObjectId = null,
    string? TemplateId = null,
    string? Category = null)
{
    public IReadOnlyList<string> Tags { get; init; } = [];

    internal static InteractionMenuContext Parse(string target, string json)
    {
        var values = JsonNode.Parse(json) as JsonObject ?? [];
        return new InteractionMenuContext(
            ParseTarget(target),
            values["isSelf"]?.GetValue<bool>() ?? false,
            values["objectDataTableId"]?.GetValue<string>(),
            values["objectTemplateId"]?.GetValue<string>(),
            values["objectCategory"]?.GetValue<string>())
        {
            Tags = [.. (values["objectTags"] as JsonArray ?? []).Select(tag => tag!.GetValue<string>())]
        };
    }

    internal static InteractionTargets ParseTarget(string target) => target.ToLowerInvariant() switch
    {
        "character" => InteractionTargets.Characters,
        "object" => InteractionTargets.Objects,
        "vehicle" => InteractionTargets.Vehicles,
        _ => InteractionTargets.None
    };
}
