namespace InZoi.Api;

public sealed partial class GameObject(InZoiGame game, long id) : Entity(game, id)
{
    public Task<EntityObjectInfoResult> GetInfoAsync(CancellationToken cancellationToken = default) =>
        Game.Entities.GetObjectInfoAsync(this, cancellationToken);
}
