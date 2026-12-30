using UE4SS.Objects;

namespace InZoi.Api;

public sealed class Vehicle(InZoiGame game, long id) : Entity(game, id)
{
    private const string ActorClass = "B1VehiclePawn";
    private const string EnterInteraction = "EnterVehicle_Driver";
    private const string ExitInteraction = "ExitVehicle";

    public static Vehicle? Create(
        InZoiGame game,
        string modelId,
        Vector location,
        double yaw = 0,
        double pitch = 0,
        double roll = 0,
        string? colorId = null,
        Zoi? owner = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        var entityId = NativeVehicle.Create(modelId, colorId, location, yaw, pitch, roll, owner?.Id);
        return entityId > 0 ? new Vehicle(game, entityId) : null;
    }

    public UObject? FindActor() => UObject.FindAll(ActorClass).FirstOrDefault(actor => actor.Get<UnrealStruct>("EntityID").Get<long>("Value") == Id);

    public Vector? FindLocation() => NativeVehicle.FindLocation(Id);

    public double? FindSpeed()
    {
        if (FindActor()?.Call<UnrealStruct>("GetVelocity") is not { } velocity)
        {
            return null;
        }

        return Math.Sqrt(Math.Pow(velocity.Get<double>("X"), 2) + Math.Pow(velocity.Get<double>("Y"), 2) + Math.Pow(velocity.Get<double>("Z"), 2));
    }

    public Task EnterAsync(Zoi zoi, CancellationToken cancellationToken = default) =>
        zoi.Interactions.ExecuteAsync(EnterInteraction, this, cancellationToken: cancellationToken);

    public Task ExitAsync(Zoi zoi, CancellationToken cancellationToken = default) =>
        zoi.Interactions.ExecuteAsync(ExitInteraction, this, cancellationToken: cancellationToken);

    public bool Destroy() => NativeVehicle.Destroy(Id);

    public Task<EntityVehicleInfoResult> GetInfoAsync(CancellationToken cancellationToken = default) =>
        Game.Entities.GetVehicleInfoAsync(this, cancellationToken);
}
