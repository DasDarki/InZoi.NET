using System.Text.Json.Nodes;

namespace InZoi.Api;

public sealed record InteractionMenuContext(
    InteractionTargets Kind,
    bool IsSelf,
    string? ObjectId = null,
    string? TemplateId = null,
    string? Category = null)
{
    public IReadOnlyList<string> Tags { get; init; } = [];

    public Zoi? Actor { get; init; }

    public Entity? Target { get; init; }

    public GrowthStep ActorGrowthStep { get; init; }

    public GrowthStep TargetGrowthStep { get; init; }

    public InteractionRelationship? Relationship { get; init; }

    public bool AreAdults => ActorGrowthStep.IsAdult() && TargetGrowthStep.IsAdult();

    internal long? TargetId { get; init; }

    internal long? ActorId { get; init; }

    internal static InteractionMenuContext Parse(string target, string json)
    {
        var values = JsonNode.Parse(json) as JsonObject ?? [];
        return new InteractionMenuContext(
            ParseKind(target),
            values["isSelf"]?.GetValue<bool>() ?? false,
            values["objectDataTableId"]?.GetValue<string>(),
            values["objectTemplateId"]?.GetValue<string>(),
            values["objectCategory"]?.GetValue<string>())
        {
            Tags = [.. (values["objectTags"] as JsonArray ?? []).Select(tag => tag!.GetValue<string>())]
        };
    }

    internal static InteractionTargets ParseKind(string target) => target.ToLowerInvariant() switch
    {
        "character" => InteractionTargets.Characters,
        "object" => InteractionTargets.Objects,
        "vehicle" => InteractionTargets.Vehicles,
        _ => InteractionTargets.None
    };

    internal InteractionMenuContext WithTarget(long id, GrowthStep growthStep) => this with { TargetId = id, TargetGrowthStep = growthStep };

    internal InteractionMenuContext WithActor(InteractionActor actor) => this with
    {
        ActorId = actor.Id,
        ActorGrowthStep = actor.GrowthStep,
        Relationship = Kind == InteractionTargets.Characters && !IsSelf && TargetId is { } targetId ? actor.GetRelationship(targetId) : null
    };

    internal InteractionMenuContext For(InZoiGame game) => this with
    {
        Actor = ActorId is { } actorId ? game.GetZoi(actorId) : null,
        Target = TargetId is { } targetId ? new Entity(game, targetId) : null
    };
}
