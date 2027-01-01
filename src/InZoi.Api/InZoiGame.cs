using UE4SS;

namespace InZoi.Api;

public sealed partial class InZoiGame : IDisposable
{
    private const string DefaultGroupName = "InZoi.NET";

    public InZoiGame(Log log, string groupName = DefaultGroupName) : this(log, new NativeCommandDispatcher(), groupName)
    {
    }

    internal InZoiGame(Log log, ICommandDispatcher dispatcher, string groupName = DefaultGroupName)
    {
        Commands = new CommandClient(this, dispatcher);
        Events = new GameEvents(this, log);
        InteractionMenu = new InteractionMenu(this, log, groupName);
        Creator = new Creator(this, log);
    }

    public CommandClient Commands { get; }

    public Creator Creator { get; }

    public GameEvents Events { get; }

    public InteractionMenu InteractionMenu { get; }

    public static InZoiGame For(Mod mod) => mod.Own(new InZoiGame(mod.Log, mod.Name));

    public Zoi GetZoi(long id) => new(this, id);

    public GameObject GetObject(long id) => new(this, id);

    public Vehicle GetVehicle(long id) => new(this, id);

    public Household GetHousehold(long id) => new(this, id);

    public Business GetBusiness(long id) => new(this, id);

    public Household? FindHousehold() => NativeCurrency.FindHousehold() is var id and > 0 ? GetHousehold(id) : null;

    public long? FindMoney(string currencyId = CurrencyIds.Mew) => NativeCurrency.FindBalance(currencyId);

    public IDisposable BlockSaving() => Blockade.Saving.Hold();

    public IDisposable BlockLoading() => Blockade.Loading.Hold();

    public IDisposable HideCommandMessages() => new CommandMessages();

    public IDisposable FilterRescues(Func<Zoi, bool> isAllowed) => new RescueFilter(id => isAllowed(new Zoi(this, id)));

    public IDisposable FilterCameraModes(Func<CameraModeType, CameraModeType, CameraModeType> choose) => new CameraFilter(choose);

    public IDisposable UnlockFirstPerson() => new FirstPersonUnlock();

    public IDisposable AllowVehicles(Func<Zoi, Vehicle, bool> isAllowed) =>
        new VehicleAccess((zoi, vehicle) => isAllowed(new Zoi(this, zoi), new Vehicle(this, vehicle)));

    public async Task<Zoi> GetPlayerAsync(CancellationToken cancellationToken = default) =>
        (await Entities.GetPossessedAsync(cancellationToken).ConfigureAwait(false)).EntityId
        ?? throw new InvalidOperationException("The player controls no Zoi.");

    public void Dispose()
    {
        Creator.Dispose();
        InteractionMenu.Dispose();
        Events.Dispose();
    }
}
