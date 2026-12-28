namespace InZoi.Api;

public sealed record InteractionRelationship(
    bool IsFamily = false,
    double Romance = 0,
    double Friendship = 0,
    double Business = 0,
    double Family = 0)
{
    internal static InteractionRelationship Create(RelationshipsListRelationshipData data) => new(
        data.IsFamily,
        GetValue(data, nameof(Romance)),
        GetValue(data, nameof(Friendship)),
        GetValue(data, nameof(Business)),
        GetValue(data, nameof(Family)));

    private static double GetValue(RelationshipsListRelationshipData data, string name) => data.Stats.GetValueOrDefault(name)?.Value ?? 0;
}
