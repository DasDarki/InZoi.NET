namespace InZoi.Api;

internal sealed class Blockade(string pattern, byte[] code)
{
    private readonly CodePatch _patch = new(pattern);
    private int _holders;

    public static Blockade Saving { get; } = new(
        "40 57 48 83 EC 20 8B 81 88 02 00 00 48 8B F9 0B 81 84 02 00 00 0B 81 80 02 00 00 0B 81 7C 02 00 00 0F 85 ?? ?? ?? ?? 38 81 78 02 00 00 0F 85 ?? ?? ?? ??",
        [0x31, 0xC0, 0xC3]);

    public static Blockade Loading { get; } = new(
        "40 55 56 41 54 41 56 41 57 48 8D AC 24 60 FE FF FF 48 81 EC A0 02 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 85 80 01 00 00 45 33 E4 44 88 45 A8 44 89 64 24 70 4C 8B F2 8B 81 88 02 00 00",
        [0xC3]);

    public IDisposable Hold()
    {
        _patch.Apply(code);
        _holders++;
        return new Holder(this);
    }

    private void Release()
    {
        if (--_holders == 0)
        {
            _patch.Restore();
        }
    }

    private sealed class Holder(Blockade blockade) : IDisposable
    {
        private bool _isReleased;

        public void Dispose()
        {
            if (!_isReleased)
            {
                _isReleased = true;
                blockade.Release();
            }
        }
    }
}
