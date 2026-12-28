namespace InZoi.Api;

[Flags]
public enum InteractionTargets
{
    None = 0,
    Characters = 1,
    Objects = 2,
    Vehicles = 4,
    All = Characters | Objects | Vehicles
}
