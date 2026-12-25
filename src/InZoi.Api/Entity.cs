namespace InZoi.Api;

public partial class Entity(InZoiGame game, long id) : IEquatable<Entity>
{
    public long Id { get; } = id;

    public InZoiGame Game { get; } = game;

    internal CommandClient Commands => Game.Commands;

    public Zoi AsZoi() => new(Game, Id);

    public GameObject AsObject() => new(Game, Id);

    public Vehicle AsVehicle() => new(Game, Id);

    public bool Equals(Entity? other) => other is not null && other.Id == Id;

    public override bool Equals(object? obj) => Equals(obj as Entity);

    public override int GetHashCode() => Id.GetHashCode();

    public override string ToString() => $"{GetType().Name} {Id}";

    public static bool operator ==(Entity? left, Entity? right) => left?.Equals(right) ?? right is null;

    public static bool operator !=(Entity? left, Entity? right) => !(left == right);
}
