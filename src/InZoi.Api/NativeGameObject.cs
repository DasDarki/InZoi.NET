using UE4SS.Interop;

namespace InZoi.Api;

internal static unsafe class NativeGameObject
{
    private const string CreatePattern =
        "E8 ?? ?? ?? ?? 48 8B 4D 6F 48 85 C9 0F 84 ?? ?? ?? ?? F6 41 08 03 0F 84 ?? ?? ?? ?? 48 89 5D B7 48 89 75 BF 48 "
        + "85 F6 74 08 F0 FF 46 08 48 8B 4D 6F 48 8D 55 B7 E8 ?? ?? ?? ?? 48 8B 5D 6F 48 8D 15 ?? ?? ?? ?? 44 39 6D 9F 48 "
        + "8D 4D 17 41 B8 01 00 00 00 48 0F 45 55 97 48 8B 03 48 8B B8 80 02 00 00 E8 ?? ?? ?? ?? 48 8B CB 48 8B 10 FF D7 "
        + "48 8B 45 6F 4C 8D 4D D7 44 88 6C 24 28 48 8D 4D C7 41 B0 03 C6 80 D8 08 00 00 01 48 8D 05 ?? ?? ?? ?? 48 8B 55 "
        + "6F 48 89 44 24 20 0F 10 82 F0 03 00 00 0F 10 8A 00 04 00 00 0F 11 45 D7 F2 0F 11 4D E7 E8 ?? ?? ?? ?? 4C 39 6D "
        + "C7 7F 0B 48 8B 4D 6F B2 36 E8 ?? ?? ?? ??";

    private const string RemovePattern =
        "E8 ?? ?? ?? ?? 48 8B 4C 24 78 48 85 C9 74 0D F6 41 08 03 74 07 B2 33 E8 ?? ?? ?? ??";

    private const string RotatePattern =
        "48 8B B0 30 02 00 00 E8 ?? ?? ?? ?? 48 8B D0 48 8B CB FF D6 48 8B 4C 24 40 49 8B 56 04 48 8B 01 FF 90 80 02 00 "
        + "00";

    private const string SetSitePattern = "C6 87 D8 08 00 00 00 FF 90 F8 01 00 00";

    private const string SetParentPattern = "4C 8B 02 48 8B 05 ?? ?? ?? ?? 4D 85 C0 49 0F 4F C0 48 89 81 F0 01 00 00 C3";

    private const int RegisterCall = 0xB1;
    private const int NoEntityReference = 0x8A;
    private const int DestroyCall = 0xC2;
    private const int RemoveCall = 0x17;

    private const int RotateMethod = 0x230 / 8;
    private const int SetSiteMethod = 0x1F8 / 8;
    private const int SetTableIdMethod = 0x280 / 8;
    private const int IsOutsideOfSitesOffset = 0x8D8;
    private const int LocationOffset = 0x3F0;

    private const byte RegisterFlags = 3;
    private const byte NotRegisteredReason = 0x36;
    private const byte RemovedReason = 0x33;

    private static readonly Lazy<Functions> Native = new(FindFunctions);
    private static readonly Lazy<nint> SetParent = new(FindSetParent);

    public static long Create(string tableId, Vector location, double yaw, long? site)
    {
        var functions = Native.Value;
        var setParent = site is null ? 0 : SetParent.Value;
        var name = UnrealName.Create(tableId);
        nint instance = 0;
        ((delegate* unmanaged<nint*, long*, nint*>)functions.Create)(&instance, &name);
        if (instance == 0)
        {
            return 0;
        }

        var methods = *(nint**)instance;
        var rotation = stackalloc double[] { 0, yaw, 0 };
        ((delegate* unmanaged<nint, double*, void>)methods[RotateMethod])(instance, rotation);
        ((delegate* unmanaged<nint, long, void>)methods[SetTableIdMethod])(instance, name);
        *(bool*)(instance + IsOutsideOfSitesOffset) = site is null;
        if (site is { } siteId)
        {
            ((delegate* unmanaged<nint, long*, void>)methods[SetSiteMethod])(instance, &siteId);
            ((delegate* unmanaged<nint, long*, void>)setParent)(instance, &siteId);
        }

        var position = stackalloc double[] { location.X, location.Y, location.Z };
        long entityId = 0;
        ((delegate* unmanaged<long*, nint, byte, double*, nint, byte, long*>)functions.Register)(&entityId, instance, RegisterFlags, position, functions.NoEntity, 0);
        if (entityId > 0)
        {
            return entityId;
        }

        ((delegate* unmanaged<nint, byte, void>)functions.Destroy)(instance, NotRegisteredReason);
        return 0;
    }

    public static bool Destroy(long entityId)
    {
        var instance = Find(entityId);
        if (instance == 0)
        {
            return false;
        }

        ((delegate* unmanaged<nint, byte, void>)Native.Value.Destroy)(instance, RemovedReason);
        return true;
    }

    public static Vector? FindLocation(long entityId)
    {
        var instance = Find(entityId);
        if (instance == 0)
        {
            return null;
        }

        var location = (double*)(instance + LocationOffset);
        return new Vector(location[0], location[1], location[2]);
    }

    private static nint Find(long entityId)
    {
        nint instance = 0;
        ((delegate* unmanaged<nint*, long*, nint*>)Native.Value.Find)(&instance, &entityId);
        return instance;
    }

    private static nint FindSetParent() =>
        NativeCode.FindAll(SetSitePattern).Count > 0
            ? NativeCode.FindFunction(SetParentPattern)
            : throw new EntryPointNotFoundException("The site functions were not found. The game version may not be supported.");

    private static Functions FindFunctions()
    {
        var create = NativeCode.FindFunction(CreatePattern);
        var remove = NativeCode.FindFunction(RemovePattern);
        var destroy = NativeCode.GetCallTarget(create + DestroyCall);
        if (NativeCode.FindAll(RotatePattern).Count == 0 || NativeCode.GetCallTarget(remove + RemoveCall) != destroy)
        {
            throw new EntryPointNotFoundException("The object functions were not found. The game version may not be supported.");
        }

        var reference = create + NoEntityReference;
        return new Functions(
            NativeCode.GetCallTarget(create),
            NativeCode.GetCallTarget(create + RegisterCall),
            NativeCode.GetCallTarget(remove),
            destroy,
            reference + 7 + *(int*)(reference + 3));
    }

    private sealed record Functions(nint Create, nint Register, nint Find, nint Destroy, nint NoEntity);
}
