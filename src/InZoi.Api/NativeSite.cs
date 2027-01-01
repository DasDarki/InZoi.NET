using UE4SS.Interop;
using UE4SS.Objects;

namespace InZoi.Api;

internal static unsafe class NativeSite
{
    private const string LoadPattern = "41 B1 01 48 8B CE 45 0F B6 C1 E8 ?? ?? ?? ?? 48 8B 4C 24 38 E8 ?? ?? ?? ??";

    private const string FinishPattern =
        "48 8B 13 41 B0 01 48 8B 4C 24 38 E8 ?? ?? ?? ?? 48 83 C3 08 48 3B DF 75 E7 48 8D 05 ?? ?? ?? ?? 4C 89 6D D8 48 "
        + "89 45 C0 48 8D 55 B0 48 8D 05 ?? ?? ?? ?? 49 8B CF 48 89 45 B0 E8 ?? ?? ?? ?? 4C 39 6D B0 74 15 48 8B 45 D8 48 "
        + "8D 4D C0 48 85 C0 48 0F 45 C8 48 8B 01 FF 50 10 49 8B CF E8 ?? ?? ?? ?? 48 8B 4C 24 38 E8 ?? ?? ?? ?? 48 8B 4C "
        + "24 38 E8 ?? ?? ?? ??";

    private const string SavePattern =
        "E8 ?? ?? ?? ?? 48 85 C0 74 17 8B 48 08 C1 E9 1E F6 C1 01 75 0C 49 8D 57 10 48 8B C8 E8 ?? ?? ?? ?? 45 33 F6";

    private const string ClearPattern =
        "48 85 C9 0F 84 ?? ?? ?? ?? 48 83 EC 78 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 44 24 60 8B 41 08 0F BA E0 1E 0F 82 "
        + "?? ?? ?? ?? 48 81 C1 F8 02 00 00 E8 ?? ?? ?? ??";

    private const int LoadCall = 0x0A;
    private const int PrepareCall = 0x14;
    private const int AttachCall = 0x0B;
    private const int StorageReference = 0x19;
    private const int RebuildReference = 0x2C;
    private const int ForEachFloorCall = 0x3A;
    private const int RoomsCall = 0x5D;
    private const int ObjectsCall = 0x67;
    private const int BoundsCall = 0x71;
    private const int SaveCall = 0x1C;

    private const int SiteObjectOffset = 0x2F8;
    private const int CallbackSize = 8;
    private const int CallbackStorage = 2;

    private const string GroundProperty = "GroundSetting";
    private const string DynamicGroundProperty = "UseDynamicGround";

    private static readonly Lazy<Functions> Native = new(FindFunctions);

    public static bool Save(UObject site, UnrealStruct layout)
    {
        var data = FindData(site);
        if (data == 0)
        {
            return false;
        }

        ((delegate* unmanaged<nint, nint, void>)Native.Value.Save)(data, NativeCode.GetAddress(layout));
        return true;
    }

    public static bool Load(UObject site, UnrealStruct layout, IEnumerable<UObject> objects)
    {
        var functions = Native.Value;
        var data = FindData(site);
        if (data == 0)
        {
            return false;
        }

        ((delegate* unmanaged<nint, void>)functions.Clear)(site.Address);
        LoadWithoutGround(functions, site, data, layout);
        ((delegate* unmanaged<nint, void>)functions.Prepare)(site.Address);
        Rebuild(functions, data);
        foreach (var item in objects)
        {
            Attach(site, item);
        }

        ((delegate* unmanaged<nint, void>)functions.UpdateRooms)(data);
        ((delegate* unmanaged<nint, void>)functions.UpdateObjects)(site.Address);
        ((delegate* unmanaged<nint, void>)functions.UpdateBounds)(site.Address);
        return true;
    }

    public static void Attach(UObject site, UObject item) =>
        ((delegate* unmanaged<nint, nint, byte, void>)Native.Value.Attach)(site.Address, item.Address, 1);

    private static void LoadWithoutGround(Functions functions, UObject site, nint data, UnrealStruct layout)
    {
        var ground = site.Get<UnrealStruct>(GroundProperty);
        var hasGround = ground.Get<bool>(DynamicGroundProperty);
        ground.Set(DynamicGroundProperty, false);
        try
        {
            ((delegate* unmanaged<nint, nint, byte, void>)functions.Load)(data, NativeCode.GetAddress(layout), 1);
        }
        finally
        {
            ground.Set(DynamicGroundProperty, hasGround);
        }
    }

    private static void Rebuild(Functions functions, nint data)
    {
        var callback = stackalloc nint[CallbackSize];
        new Span<nint>(callback, CallbackSize).Clear();
        callback[0] = functions.RebuildFloor;
        callback[CallbackStorage] = functions.CallbackStorage;
        ((delegate* unmanaged<nint, nint*, void>)functions.ForEachFloor)(data, callback);
    }

    private static nint FindData(UObject site) => ((delegate* unmanaged<nint, nint>)Native.Value.FindData)(site.Address + SiteObjectOffset);

    private static Functions FindFunctions()
    {
        var load = NativeCode.FindFunction(LoadPattern);
        var finish = NativeCode.FindFunction(FinishPattern);
        var save = NativeCode.FindFunction(SavePattern);
        return new Functions(
            NativeCode.GetCallTarget(save),
            NativeCode.GetCallTarget(save + SaveCall),
            NativeCode.FindFunction(ClearPattern),
            NativeCode.GetCallTarget(load + LoadCall),
            NativeCode.GetCallTarget(load + PrepareCall),
            NativeCode.GetCallTarget(finish + AttachCall),
            GetReference(finish + StorageReference),
            GetReference(finish + RebuildReference),
            NativeCode.GetCallTarget(finish + ForEachFloorCall),
            NativeCode.GetCallTarget(finish + RoomsCall),
            NativeCode.GetCallTarget(finish + ObjectsCall),
            NativeCode.GetCallTarget(finish + BoundsCall));
    }

    private static nint GetReference(nint instruction) => instruction + 7 + *(int*)(instruction + 3);

    private sealed record Functions(
        nint FindData,
        nint Save,
        nint Clear,
        nint Load,
        nint Prepare,
        nint Attach,
        nint CallbackStorage,
        nint RebuildFloor,
        nint ForEachFloor,
        nint UpdateRooms,
        nint UpdateObjects,
        nint UpdateBounds);
}
