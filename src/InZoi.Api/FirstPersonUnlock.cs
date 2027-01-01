namespace InZoi.Api;

internal sealed class FirstPersonUnlock : IDisposable
{
    private static readonly byte[] ReturnTrue = [0xB0, 0x01, 0xC3];

    private static readonly CodePatch Check = new(
        "48 83 EC 28 E8 ?? ?? ?? ?? 84 C0 74 10 E8 ?? ?? ?? ?? 84 C0 74 07 B0 01 48 83 C4 28 C3 32 C0 48 83 C4 28 C3 CC CC CC CC CC CC CC CC CC CC CC CC 48 8B C4 55 57 41 56");

    private static int _holders;

    private bool _isDisposed;

    public FirstPersonUnlock()
    {
        Check.Apply(ReturnTrue);
        _holders++;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (--_holders == 0)
        {
            Check.Restore();
        }
    }
}
