namespace InZoi.Api;

internal sealed class PatchedFunction(string pattern, int movableSize, nint replacement, int offset = 0)
{
    private readonly CodePatch _patch = new(pattern, offset);

    public nint Original { get; private set; }

    public void Prepare()
    {
        if (Original == 0)
        {
            Original = _patch.CreateEntry(movableSize);
        }
    }

    public void Apply() => _patch.Apply(CodePatch.CreateJump(replacement));

    public void Restore() => _patch.Restore();
}
