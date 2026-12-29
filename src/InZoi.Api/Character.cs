using UE4SS.Objects;

namespace InZoi.Api;

public sealed class Character(ObjectHandle handle) : UObject(handle), IUnrealObject<Character>
{
    private const string SpawnClass = "/Game/Characters/BP_B1Character.BP_B1Character_C";
    private const string SettingName = "AppearanceSetting";

    private static readonly string[] OmittedBodyValues = ["BaseBodyMassRatio", "BodyMassRatio", "BaseMuscleMass", "MuscleMass"];

    static string IUnrealObject<Character>.ClassPath => "/Script/BlueClient.B1Character";

    static Character IUnrealObject<Character>.Create(ObjectHandle handle) => new(handle);

    public long EntityId => Get<UnrealStruct>("EntityID").Get<long>("Value");

    public GrowthStep GrowthStep => (GrowthStep)(Get<UObject?>("AgingComponent")?.Get<int>("GrowthStep") ?? 0);

    private UObject AppearanceComponent => Get<UObject?>("AppearanceComponent") ?? throw new InvalidOperationException("The character has no appearance.");

    public static Character Spawn(UObject world, Vector location, double yaw)
    {
        var spawnClass = Find(SpawnClass) ?? throw new InvalidOperationException("The character class is not loaded.");
        var position = UnrealStruct.New("/Script/CoreUObject.Vector");
        position.Set("X", location.X);
        position.Set("Y", location.Y);
        position.Set("Z", location.Z);
        var rotation = UnrealStruct.New("/Script/CoreUObject.Rotator");
        rotation.Set("Yaw", yaw);
        var actor = GetLibrary("B1FunctionLibrary").Call<UObject?>("B1SpawnActorFromClass", world, spawnClass, position, rotation);
        return actor?.As<Character>() ?? throw new InvalidOperationException("The game did not create the character.");
    }

    public string ExportAppearance() => AppearanceComponent.ExportText(SettingName);

    public void ApplyAppearance(string appearance)
    {
        var component = AppearanceComponent;
        var body = component.Get<UnrealStruct>(SettingName).Get<UnrealStruct>("Body");
        foreach (var name in OmittedBodyValues)
        {
            body.Set(name, 0f);
        }

        component.ImportText(SettingName, appearance);
        NativeAppearance.Refresh(component.Address);
    }

    public static string CreateRandomAppearance()
    {
        var seed = Random.Shared.Next().ToString();
        var attribute = GetLibrary("B1CharacterAttributeBlueprintLibrary").Call<UnrealStruct>("CreateArbitraryCharacterWithAccessoryAttribute", seed);
        return attribute.ExportText(SettingName);
    }

    public void Destroy() => Call("K2_DestroyActor");

    internal static Character? Find(long entityId) => FindAll<Character>().FirstOrDefault(character => character.EntityId == entityId);

    private static UObject GetLibrary(string name) => Find($"/Script/BlueClient.Default__{name}") ?? throw new InvalidOperationException($"{name} is not loaded.");
}
