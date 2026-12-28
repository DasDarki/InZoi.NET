namespace InZoi.Api;

internal sealed record InteractionActor(long Id, GrowthStep GrowthStep, IReadOnlyDictionary<long, InteractionRelationship> Relationships)
{
    public InteractionRelationship GetRelationship(long targetId) => Relationships.GetValueOrDefault(targetId) ?? new InteractionRelationship();
}
