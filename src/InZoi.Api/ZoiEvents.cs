namespace InZoi.Api;

public sealed partial class ZoiEvents
{
    private readonly Zoi _zoi;

    internal ZoiEvents(Zoi zoi) => _zoi = zoi;

    private IDisposable SubscribeOwn<T>(string name, Action<T> handler, Func<T, Zoi?> getZoi) =>
        _zoi.Game.Events.Subscribe<T>(name, payload =>
        {
            if (_zoi.Equals(getZoi(payload)))
            {
                handler(payload);
            }
        });
}
