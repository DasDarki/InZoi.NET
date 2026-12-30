using UE4SS.Interop;

namespace InZoi.Api;

internal static unsafe class NativeVehicle
{
    private const string CreatePattern =
        "E8 ?? ?? ?? ?? 48 8B 9D 08 01 00 00 48 85 DB 0F 84 ?? ?? ?? ?? F6 43 08 03 0F 84 ?? ?? ?? ?? 44 39 6C 24 48 48 "
        + "8D 15 ?? ?? ?? ?? 41 B8 01 00 00 00 48 8D 4D D0 48 0F 45 54 24 40 E8 ?? ?? ?? ?? 48 8D 55 D0 48 8B CB E8 ?? ?? "
        + "?? ??";

    private const string PlacePattern =
        "48 8D 55 00 48 8B 01 FF 90 40 02 00 00 48 8B 8D 08 01 00 00 B2 01 E8 ?? ?? ?? ?? 48 8B 85 08 01 00 00 4C 8D 45 "
        + "E8 48 8D 55 00 C6 80 24 05 00 00 03 48 8B 85 08 01 00 00 C6 80 10 05 00 00 01 48 8B 8D 08 01 00 00 E8 ?? ?? ?? "
        + "?? 48 8B BD 08 01 00 00 48 8D 45 A0 48 81 C7 A0 05 00 00";

    private const string RegisterPattern =
        "48 8B 95 08 01 00 00 4C 8D 0D ?? ?? ?? ?? 4C 8D 45 80 C6 44 24 20 01 48 8D 4D E0 0F 10 82 00 04 00 00 0F 10 8A "
        + "F0 03 00 00 F2 0F 11 85 90 00 00 00 48 8B 85 90 00 00 00 48 89 85 A8 00 00 00 F2 0F 10 85 A8 00 00 00 F2 0F 11 "
        + "45 90 0F 29 4D 80 E8 ?? ?? ?? ?? 48 8B 8D 08 01 00 00 4C 39 6D E0 7F 0C B2 36 E8 ?? ?? ?? ?? E9 ?? ?? ?? ?? B2 "
        + "03 E8 ?? ?? ?? ?? 48 8B 8D 08 01 00 00 E8 ?? ?? ?? ?? 48 8B 8D 08 01 00 00 33 D2 E8 ?? ?? ?? ??";

    private const string ColorPattern = "48 8B 45 D8 48 89 83 18 05 00 00 48 8B 95 08 01 00 00";

    private const string RecallPattern =
        "48 8D 4C 24 40 E8 ?? ?? ?? ?? 48 8B 5C 24 40 48 85 DB 74 38 F6 43 08 03 74 32 48 8B CB E8 ?? ?? ?? ?? 48 85 C0 74 "
        + "1B F6 40 08 03 74 15 80 BB 10 05 00 00 00 74 58 48 8B C8 E8 ?? ?? ?? ?? 84 C0 75 0A B2 0D 48 8B CB E8 ?? ?? ?? ??";

    private const int SetModelCall = 0x47;
    private const int SetPolicyCall = 0x16;
    private const int SetOriginCall = 0x46;
    private const int NoTemplateReference = 0x07;
    private const int RegisterCall = 0x50;
    private const int DestroyCall = 0x64;
    private const int EnableCall = 0x70;
    private const int AddToTrafficCall = 0x7C;
    private const int SetAutonomyCall = 0x8A;
    private const int FindCall = 0x05;
    private const int RecallDestroyCall = 0x47;

    private const int SetTransformMethod = 0x240 / 8;
    private const int SetOwnerMethod = 0x290 / 8;
    private const int LocationOffset = 0x3F0;
    private const int IsOwnerlessOffset = 0x510;
    private const int ColorOffset = 0x518;
    private const int ControlOffset = 0x524;

    private const byte DrivablePolicy = 1;
    private const byte NoControl = 3;
    private const byte EnabledFlags = 3;
    private const byte RecalledReason = 0x0D;
    private const byte NotRegisteredReason = 0x36;

    private static readonly Lazy<Functions> Native = new(FindFunctions);

    public static long Create(string modelId, string? colorId, Vector location, double yaw, double pitch, double roll, long? owner)
    {
        var functions = Native.Value;
        var model = UnrealName.Create(modelId);
        nint instance = 0;
        ((delegate* unmanaged<nint*, long*, nint*>)functions.Create)(&instance, &model);
        if (instance == 0)
        {
            return 0;
        }

        var position = stackalloc double[] { location.X, location.Y, location.Z };
        var rotation = stackalloc double[] { pitch, yaw, roll };
        ((delegate* unmanaged<nint, long*, void>)functions.SetModel)(instance, &model);
        ((delegate* unmanaged<nint, double*, double*, byte, void>)(*(nint**)instance)[SetTransformMethod])(instance, position, rotation, 0);
        ((delegate* unmanaged<nint, byte, void>)functions.SetPolicy)(instance, DrivablePolicy);
        *(byte*)(instance + ControlOffset) = NoControl;
        *(bool*)(instance + IsOwnerlessOffset) = owner is null;
        if (owner is { } ownerId)
        {
            ((delegate* unmanaged<nint, long*, void>)(*(nint**)instance)[SetOwnerMethod])(instance, &ownerId);
        }

        ((delegate* unmanaged<nint, double*, double*, void>)functions.SetOrigin)(instance, position, rotation);
        if (!string.IsNullOrEmpty(colorId))
        {
            *(long*)(instance + ColorOffset) = UnrealName.Create(colorId);
        }

        long entityId = 0;
        ((delegate* unmanaged<long*, nint, double*, nint, byte, long*>)functions.Register)(&entityId, instance, position, functions.NoTemplate, 1);
        if (entityId <= 0)
        {
            ((delegate* unmanaged<nint, byte, void>)functions.Destroy)(instance, NotRegisteredReason);
            return 0;
        }

        ((delegate* unmanaged<nint, byte, void>)functions.Enable)(instance, EnabledFlags);
        ((delegate* unmanaged<nint, void>)functions.AddToTraffic)(instance);
        ((delegate* unmanaged<nint, byte, void>)functions.SetAutonomy)(instance, 0);
        return entityId;
    }

    public static bool Destroy(long entityId)
    {
        var instance = Find(entityId);
        if (instance == 0)
        {
            return false;
        }

        ((delegate* unmanaged<nint, byte, void>)Native.Value.Destroy)(instance, RecalledReason);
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

    private static Functions FindFunctions()
    {
        var create = NativeCode.FindFunction(CreatePattern);
        var place = NativeCode.FindFunction(PlacePattern);
        var register = NativeCode.FindFunction(RegisterPattern);
        var recall = NativeCode.FindFunction(RecallPattern);
        var destroy = NativeCode.GetCallTarget(register + DestroyCall);
        if (NativeCode.FindAll(ColorPattern).Count == 0 || NativeCode.GetCallTarget(recall + RecallDestroyCall) != destroy)
        {
            throw new EntryPointNotFoundException("The vehicle functions were not found. The game version may not be supported.");
        }

        var reference = register + NoTemplateReference;
        return new Functions(
            NativeCode.GetCallTarget(create),
            NativeCode.GetCallTarget(create + SetModelCall),
            NativeCode.GetCallTarget(place + SetPolicyCall),
            NativeCode.GetCallTarget(place + SetOriginCall),
            reference + 7 + *(int*)(reference + 3),
            NativeCode.GetCallTarget(register + RegisterCall),
            destroy,
            NativeCode.GetCallTarget(register + EnableCall),
            NativeCode.GetCallTarget(register + AddToTrafficCall),
            NativeCode.GetCallTarget(register + SetAutonomyCall),
            NativeCode.GetCallTarget(recall + FindCall));
    }

    private sealed record Functions(
        nint Create,
        nint SetModel,
        nint SetPolicy,
        nint SetOrigin,
        nint NoTemplate,
        nint Register,
        nint Destroy,
        nint Enable,
        nint AddToTraffic,
        nint SetAutonomy,
        nint Find);
}
