using System.Text;
using UE4SS.Interop;
using UE4SS.Objects;

namespace InZoi.Api;

public static unsafe class ObjectDesign
{
    private const string DataPath = "/Script/BlueClient.B1GalleryProp";
    private const string ObjectDataProperty = "GameObjectSaveData";
    private const string DefaultObjectPath = "/Script/BlueClient.Default__B1GameObject";
    private const string CustomizationProperty = "CustomizeData";
    private const string DetailsProperty = "ObjectMetaData";

    private const string SavePattern =
        "48 8D 97 A8 09 00 00 48 8D 8E 18 01 00 00 E8 ?? ?? ?? ?? 48 8D 97 78 05 00 00 48 8D 8E 28 01 00 00 E8 ?? ?? ?? ??";

    private const string LoadPattern =
        "49 8D 97 28 01 00 00 83 7A 08 01 7E 08 49 8B CE E8 ?? ?? ?? ?? 49 8D 97 38 01 00 00 49 8B CE E8 ?? ?? ?? ??";

    private const int SaveMethod = 0x878 / 8;
    private const int LoadMethod = 0x880 / 8;
    private const int LargestMethodSize = 0x1000;
    private const int ObjectDataOffset = 0xE8;
    private const int DetailsOffset = 0x140;
    private const int MapSize = 0x50;
    private const int MapCapacityOffset = 0x2C;
    private const int MapFirstFreeOffset = 0x30;
    private const int MapBitCount = 128;
    private const int TransformSize = 0x60;
    private const int TransformAlignment = 16;

    private static readonly string[] Details = ["StairsObjectData", "RoofObjectData", "PillarObjectData", "FenceObjectData"];

    private static readonly Lazy<bool> IsSupported = new(() => IsLayoutKnown() && IsAt(SaveMethod, SavePattern) && IsAt(LoadMethod, LoadPattern));

    public static string Export(UObject actor)
    {
        var data = Save(actor).Get<UnrealStruct>(ObjectDataProperty);
        var details = data.Get<UnrealStruct>(DetailsProperty);
        var defaults = UnrealStruct.New(DataPath).Get<UnrealStruct>(ObjectDataProperty).Get<UnrealStruct>(DetailsProperty);
        var text = new StringBuilder();
        var customization = data.Get<UnrealArray<UnrealStruct>>(CustomizationProperty);
        for (var index = customization.Count - 1; index >= 0; index--)
        {
            if (customization[index].Get<int>("Index") < 0)
            {
                customization.RemoveAt(index);
            }
        }

        if (customization.Count > 0)
        {
            text.Append(CustomizationProperty).Append('=').Append(data.ExportText(CustomizationProperty)).Append('\n');
        }

        foreach (var name in Details)
        {
            var value = details.ExportText(name);
            if (value != defaults.ExportText(name))
            {
                text.Append(name).Append('=').Append(value).Append('\n');
            }
        }

        return text.ToString().TrimEnd('\n');
    }

    public static void Apply(UObject actor, string design)
    {
        var saved = Save(actor);
        var data = saved.Get<UnrealStruct>(ObjectDataProperty);
        var details = data.Get<UnrealStruct>(DetailsProperty);
        foreach (var line in design.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = line.IndexOf('=');
            var name = separator < 0 ? line : line[..separator];
            var value = line[(separator + 1)..];
            if (name == CustomizationProperty)
            {
                data.Get<UnrealArray<UnrealStruct>>(name).Clear();
                if (value.Length > 0)
                {
                    data.ImportText(name, value);
                }
            }
            else if (Details.Contains(name))
            {
                details.ImportText(name, value);
            }
            else
            {
                throw new ArgumentException($"{name} is not a part of a design.", nameof(design));
            }
        }

        Load(actor, saved);
    }

    private static UnrealStruct Save(UObject actor)
    {
        VerifySupport();
        var data = UnrealStruct.New(DataPath);
        var memory = stackalloc byte[TransformSize + TransformAlignment];
        var origin = (double*)(((nint)memory + TransformAlignment - 1) & -TransformAlignment);
        new Span<double>(origin, TransformSize / sizeof(double)).Clear();
        origin[3] = 1;
        origin[8] = origin[9] = origin[10] = 1;
        ((delegate* unmanaged<nint, nint, double*, void>)GetMethod(actor, SaveMethod))(actor.Address, NativeCode.GetAddress(data), origin);
        return data;
    }

    private static void Load(UObject actor, UnrealStruct data)
    {
        var entities = stackalloc byte[MapSize];
        new Span<byte>(entities, MapSize).Clear();
        *(int*)(entities + MapCapacityOffset) = MapBitCount;
        *(int*)(entities + MapFirstFreeOffset) = -1;
        ((delegate* unmanaged<nint, nint, byte*, void>)GetMethod(actor, LoadMethod))(actor.Address, NativeCode.GetAddress(data), entities);
    }

    private static void* GetMethod(UObject actor, int index) => (*(void***)actor.Address)[index];

    private static bool IsLayoutKnown()
    {
        var container = UnrealStruct.New(DataPath);
        var data = container.Get<UnrealStruct>(ObjectDataProperty);
        var details = data.Get<UnrealStruct>(DetailsProperty);
        return NativeCode.GetAddress(data) - NativeCode.GetAddress(container) == ObjectDataOffset
            && NativeCode.GetAddress(details) - NativeCode.GetAddress(data) == DetailsOffset;
    }

    private static bool IsAt(int index, string pattern)
    {
        var matches = NativeCode.FindAll(pattern);
        var start = (nint)GetMethod(UObject.Find(DefaultObjectPath)!, index);
        return matches.Count == 1 && matches[0] > start && matches[0] < start + LargestMethodSize;
    }

    private static void VerifySupport()
    {
        if (!IsSupported.Value)
        {
            throw new EntryPointNotFoundException("The design functions were not found. The game version may not be supported.");
        }
    }
}
