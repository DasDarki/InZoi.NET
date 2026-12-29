using UE4SS.Objects;

namespace InZoi.Api;

public sealed partial class GameObject(InZoiGame game, long id) : Entity(game, id)
{
    private const string ActorClass = "B1GameObject";

    public static GameObject? Create(InZoiGame game, string tableId, Vector location, double yaw = 0, Entity? site = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableId);
        var entityId = NativeGameObject.Create(tableId, location, yaw, site?.Id);
        return entityId > 0 ? new GameObject(game, entityId) : null;
    }

    public UObject? FindActor() => UObject.FindAll(ActorClass).FirstOrDefault(actor => actor.Get<UnrealStruct>("EntityID").Get<long>("Value") == Id);

    public Vector? FindLocation() => NativeGameObject.FindLocation(Id);

    public bool Destroy() => NativeGameObject.Destroy(Id);

    public Task<EntityObjectInfoResult> GetInfoAsync(CancellationToken cancellationToken = default) =>
        Game.Entities.GetObjectInfoAsync(this, cancellationToken);
}
