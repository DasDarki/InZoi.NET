using UE4SS.Objects;

namespace InZoi.Api;

public static class SiteLayout
{
    private const string SiteClass = "B1SiteArea";
    private const string ObjectClass = "B1GameObject";
    private const string ContainerPath = "/Script/BlueUtils.B2SiteEntireSaveData";
    private const string LayoutProperty = "BuiltData";
    private const string AuthorProperty = "AuthorName";
    private const string RoofsProperty = "Roofs";

    private static readonly string[] Openings = ["CutWalls", "MaskWalls"];

    private static readonly string[] Contents =
    [
        "Graphs", "CustomWalls", "CustomWallDecos", "CustomRoomBottomFloor", "CustomBottomFloor", "CustomRoomCeilFloor", "CustomCeilFloor",
        "GroundSpaces", "CeilingSpaces", "RoofSpaces", "SpaceStructureArray"
    ];

    public static UObject? FindSite(string siteId) => UObject.FindAll(SiteClass).FirstOrDefault(site => site.Get<string>("SiteId") == siteId);

    public static string? Export(string siteId)
    {
        if (FindSite(siteId) is not { } site)
        {
            return null;
        }

        var container = UnrealStruct.New(ContainerPath);
        var layout = container.Get<UnrealStruct>(LayoutProperty);
        var author = layout.Get<string>(AuthorProperty);
        if (!NativeSite.Save(site, layout))
        {
            return null;
        }

        layout.Set(AuthorProperty, author);
        Simplify(layout.Get<UnrealArray<UnrealStruct>>("GroundFloors"), 1);
        Simplify(layout.Get<UnrealArray<UnrealStruct>>("Basements"), 0);

        return container.ExportText(LayoutProperty);
    }

    public static bool Apply(string siteId, string layout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layout);
        if (FindSite(siteId) is not { } site)
        {
            return false;
        }

        var container = UnrealStruct.New(ContainerPath);
        container.ImportText(LayoutProperty, layout);
        var objects = UObject.FindAll(ObjectClass).Where(item => IsPlacedOn(item, site)).ToArray();
        return NativeSite.Load(site, container.Get<UnrealStruct>(LayoutProperty), objects);
    }

    public static void Attach(UObject site, UObject actor) => NativeSite.Attach(site, actor);

    private static bool IsPlacedOn(UObject actor, UObject site) =>
        actor.Call<UObject?>("GetAttachParentActor")?.Address == site.Address
        && NativeGameObject.FindLocation(actor.Get<UnrealStruct>("EntityID").Get<long>("Value")) is not null;

    private static void Simplify(UnrealArray<UnrealStruct> floors, int minimum)
    {
        var count = 0;
        for (var index = 0; index < floors.Count; index++)
        {
            var floor = floors[index];
            floor.Get<UnrealArray<UnrealStruct>>(RoofsProperty).Clear();
            foreach (var wall in floor.Get<UnrealArray<UnrealStruct>>("CustomWalls"))
            {
                foreach (var opening in Openings)
                {
                    wall.Get<UnrealArray<UnrealStruct>>(opening).Clear();
                }
            }

            if (Contents.Any(name => floor.Get<UnrealArray<UnrealStruct>>(name).Count > 0))
            {
                count = index + 1;
            }
        }

        floors.Resize(Math.Max(count, Math.Min(floors.Count, minimum)));
    }
}
