using UE4SS.Objects;

namespace InZoi.Api;

public sealed class Character(ObjectHandle handle) : UObject(handle), IUnrealObject<Character>
{
    static string IUnrealObject<Character>.ClassPath => "/Script/BlueClient.B1Character";

    static Character IUnrealObject<Character>.Create(ObjectHandle handle) => new(handle);

    public long EntityId => Get<UnrealStruct>("EntityID").Get<long>("Value");

    public GrowthStep GrowthStep => (GrowthStep)(Get<UObject?>("AgingComponent")?.Get<int>("GrowthStep") ?? 0);

    internal static Character? Find(long entityId) => FindAll<Character>().FirstOrDefault(character => character.EntityId == entityId);
}
