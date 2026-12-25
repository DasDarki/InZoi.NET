using UE4SS;

namespace InZoi.Api;

public sealed partial class InZoiGame : IDisposable
{
    public InZoiGame(Log log) : this(log, new NativeCommandDispatcher())
    {
    }

    internal InZoiGame(Log log, ICommandDispatcher dispatcher)
    {
        Commands = new CommandClient(this, dispatcher);
        Events = new GameEvents(this, log);
    }

    public CommandClient Commands { get; }

    public GameEvents Events { get; }

    public static InZoiGame For(Mod mod) => mod.Own(new InZoiGame(mod.Log));

    public Zoi GetZoi(long id) => new(this, id);

    public GameObject GetObject(long id) => new(this, id);

    public Vehicle GetVehicle(long id) => new(this, id);

    public Household GetHousehold(long id) => new(this, id);

    public Business GetBusiness(long id) => new(this, id);

    public async Task<Zoi> GetPlayerAsync(CancellationToken cancellationToken = default) =>
        (await Entities.GetPossessedAsync(cancellationToken).ConfigureAwait(false)).EntityId
        ?? throw new InvalidOperationException("The player controls no Zoi.");

    public void Dispose() => Events.Dispose();
}
