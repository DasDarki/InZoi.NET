using UE4SS.Objects;

namespace InZoi.Api;

internal sealed class CommandMessages : IDisposable
{
    private const string AssetClass = "B1CatTalkDataAsset";
    private const string TextProperty = "UserCheatSuccessTextStrId";
    private const string NoText = "None";

    private static int _holders;
    private static UObject? _asset;
    private static string _text = NoText;

    private bool _isDisposed;

    public CommandMessages()
    {
        if (_holders == 0)
        {
            var asset = UObject.FindAll(AssetClass).FirstOrDefault(asset => asset.IsValid && asset.Get<string>(TextProperty) is { Length: > 0 } text && text != NoText)
                ?? throw new InvalidOperationException("The messages of the game are not loaded.");
            _text = asset.Get<string>(TextProperty)!;
            asset.Set(TextProperty, NoText);
            _asset = asset;
        }

        _holders++;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _holders--;
        if (_holders == 0 && _asset is { IsValid: true } asset)
        {
            asset.Set(TextProperty, _text);
        }
    }
}
