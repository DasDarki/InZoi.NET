namespace InZoi.Api;

public sealed class Vehicle(InZoiGame game, long id) : Entity(game, id)
{
    public Task<EntityVehicleInfoResult> GetInfoAsync(CancellationToken cancellationToken = default) =>
        Game.Entities.GetVehicleInfoAsync(this, cancellationToken);
}
