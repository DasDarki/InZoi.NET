namespace InZoi.Api;

public sealed partial class Zoi(InZoiGame game, long id) : Entity(game, id)
{
    public ZoiEvents Events => new(this);

    public Character? FindActor() => Character.Find(Id);
}
