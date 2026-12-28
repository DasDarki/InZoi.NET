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
    }

    public CommandClient Commands { get; }

    public GameEvents Events { get; }

    public InteractionMenu InteractionMenu { get; }

    public static InZoiGame For(Mod mod) => mod.Own(new InZoiGame(mod.Log, mod.Name));

    public Zoi GetZoi(long id) => new(this, id);

    public GameObject GetObject(long id) => new(this, id);

    public Vehicle GetVehicle(long id) => new(this, id);

    public Household GetHousehold(long id) => new(this, id);

    public Business GetBusiness(long id) => new(this, id);

    public async Task<Zoi> GetPlayerAsync(CancellationToken cancellationToken = default) =>
        (await Entities.GetPossessedAsync(cancellationToken).ConfigureAwait(false)).EntityId
        ?? throw new InvalidOperationException("The player controls no Zoi.");

    public void Dispose()
    {
        InteractionMenu.Dispose();
        Events.Dispose();
    }
}
