using System.Runtime.InteropServices;
using System.Text.Json;
using UE4SS;
using UE4SS.Interop;
using UE4SS.Objects;

namespace InZoi.Api;

public sealed class Creator : IDisposable
{
    private const string CompletionPattern =
        "40 55 56 41 55 48 8D 6C 24 B9 48 81 EC 00 01 00 00 80 B9 BB 09 00 00 00 44 0F B6 EA 48 8B F1 0F 85 ?? ?? ?? ??";

    private const int CompletionMovableSize = 17;
    private const int TraitOffset = 0x2778;
    private const int AmbitionOffset = 0x2790;

    private static readonly PatchedFunction Completion = CreateCompletion();

    private static Creator? _active;

    private readonly InZoiGame _game;
    private readonly Log _log;
    private Action<CreatorCompletion>? _handler;
    private bool _isApplied;
    private bool _isClosing;

    internal Creator(InZoiGame game, Log log)
    {
        _game = game;
        _log = log;
    }

    public bool IsOpen => UObject.FindFirst("B1CharacterCustomizeUIHandler")?.Get<UObject?>("CharacterCustomizationWidget") is { IsValid: true };

    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        if (IsOpen)
        {
            return;
        }

        var radial = UObject.FindFirst("B1RadialMenuUIHandler") ?? throw new InvalidOperationException("The radial menu is not available.");
        radial.Call("ExecuteCharacterCustomize");
        for (var attempt = 0; attempt < 120; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var blocking = await _game.UserInterface.GetBlockingAsync(cancellationToken);
            if (IsOpen && !blocking.Loading)
            {
                return;
            }

            await Task.Delay(250, cancellationToken);
        }

        throw new TimeoutException("The character creator did not open.");
    }

    public IDisposable Intercept(Action<CreatorCompletion> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (_active is not null && _active != this)
        {
            throw new InvalidOperationException("Another creator is already intercepting completions.");
        }

        if (!_isApplied)
        {
            Completion.Prepare();
            _active = this;
            try
            {
                Completion.Apply();
                _isApplied = true;
            }
            catch
            {
                _active = null;
                throw;
            }
        }

        _handler = handler;
        return new Interception(this, handler);
    }

    public CreatorData Read()
    {
        var handler = UObject.FindFirst("B1CharacterCustomizeUIHandler") ?? throw new InvalidOperationException("The character creator is not available.");
        var widget = handler.Get<UObject?>("CharacterCustomizationWidget");
        if (widget is not { IsValid: true })
        {
            throw new InvalidOperationException("The character creator is not open.");
        }

        var name = ReadText(widget, "BW_WBP_NameEdit", "BW_Text_FullName");
        var appearance = FindAppearance();
        var ageId = ReadAgeId(appearance);
        var traitId = ReadName(handler.Address, TraitOffset);
        var ambitionId = ReadName(handler.Address, AmbitionOffset);
        return new CreatorData(name, ageId, traitId, ambitionId, appearance);
    }

    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        _isClosing = true;
        try
        {
            for (var attempt = 0; attempt < 40; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var window = await FindWindowAsync(cancellationToken);
                if (window is null)
                {
                    var state = await _game.GetStateAsync(cancellationToken);
                    if (!IsOpen && !state.Loading)
                    {
                        return;
                    }

                    await Task.Delay(250, cancellationToken);
                    continue;
                }

                var blocking = await _game.UserInterface.GetBlockingAsync(cancellationToken);
                if (blocking.PopupCount > 0)
                {
                    if (blocking.PrimaryDetail == "CharacterCustomize_BackButton_SaveCustomization")
                    {
                        await _game.UserInterface.ClickPopupButtonAsync(popupId: blocking.PrimaryDetail, listKey: "btn1", cancellationToken: cancellationToken);
                    }
                    else
                    {
                        await _game.UserInterface.DismissAsync(cancellationToken: cancellationToken);
                    }

                    await Task.Delay(250, cancellationToken);
                    continue;
                }

                try
                {
                    await _game.UserInterface.ClickAsync(@ref: $"{window}/BW_WBP_CommonTitle/BW_Button_Back", cancellationToken: cancellationToken);
                }
                catch (CommandException)
                {
                    await Task.Delay(500, cancellationToken);
                    continue;
                }

                for (var index = 0; index < 20; index++)
                {
                    await Task.Delay(150, cancellationToken);
                    var popup = await _game.UserInterface.GetBlockingAsync(cancellationToken);
                    if (popup.PrimaryDetail == "CharacterCustomize_BackButton_SaveCustomization")
                    {
                        await _game.UserInterface.ClickPopupButtonAsync(popupId: popup.PrimaryDetail, listKey: "btn1", cancellationToken: cancellationToken);
                        break;
                    }

                    if (!IsOpen)
                    {
                        break;
                    }
                }
            }

            throw new TimeoutException("The character creator did not close.");
        }
        finally
        {
            _isClosing = false;
        }
    }

    public void Dispose()
    {
        _handler = null;
        if (_active == this)
        {
            _active = null;
        }

        if (_isApplied)
        {
            Completion.Restore();
            _isApplied = false;
        }
    }

    private static unsafe string ReadName(nint address, int offset)
    {
        var value = *(long*)(address + offset);
        return UnrealName.GetText(value);
    }

    private static string ReadAgeId(string appearance)
    {
        const string prefix = "GrowthStep=";
        var index = appearance.LastIndexOf(prefix, StringComparison.Ordinal);
        if (index < 0)
        {
            return string.Empty;
        }

        var start = index + prefix.Length;
        var end = start;
        while (end < appearance.Length && (char.IsLetterOrDigit(appearance[end]) || appearance[end] == '_'))
        {
            end++;
        }

        return appearance[start..end];
    }

    private static string ReadText(UObject widget, string containerName, string textName)
    {
        try
        {
            return widget.Get<UObject?>(containerName)?.Get<UObject?>(textName)?.Get<string>("Text") ?? string.Empty;
        }
        catch (Exception exception) when (exception is MissingMemberException or InvalidCastException)
        {
            return string.Empty;
        }
    }

    private static string FindAppearance()
    {
        var candidates = UObject.FindAll<Character>()
            .Where(character => character.IsValid && character.FullName.Contains("BP_B1AppearanceCharacter_C", StringComparison.Ordinal))
            .Select(character =>
            {
                try
                {
                    return character.ExportAppearance();
                }
                catch (Exception)
                {
                    return string.Empty;
                }
            })
            .Where(text => text.Length > 0)
            .ToArray();
        return candidates.Length > 0
            ? candidates.MaxBy(text => text.Length)!
            : throw new InvalidOperationException("The edited character was not found.");
    }

    private async Task<string?> FindWindowAsync(CancellationToken cancellationToken)
    {
        var windows = await _game.UserInterface.ListWindowsAsync(cancellationToken);
        return windows.GetProperty("windows").EnumerateArray()
            .Select(item => item.GetProperty("window").GetString() ?? string.Empty)
            .FirstOrDefault(name => name.StartsWith("WBP_CharacterCustomize_v3_C", StringComparison.Ordinal));
    }

    private static unsafe PatchedFunction CreateCompletion() =>
        new(CompletionPattern, CompletionMovableSize, (nint)(delegate* unmanaged<nint, byte, void>)&ReceiveCompletion);

    private static unsafe void Apply(byte flag, nint instance)
    {
        var active = _active;
        if (active is not null && !active._isClosing && active._handler is { } handler)
        {
            var completion = new CreatorCompletion(flag != 0);
            try
            {
                handler(completion);
            }
            catch (Exception exception)
            {
                active._log.Error("The creator completion handler failed", exception);
            }

            if (completion.IsSkipped)
            {
                return;
            }
        }

        ((delegate* unmanaged<nint, byte, void>)Completion.Original)(instance, flag);
    }

    [UnmanagedCallersOnly]
    private static void ReceiveCompletion(nint instance, byte flag) => Apply(flag, instance);

    private sealed class Interception(Creator creator, Action<CreatorCompletion> handler) : IDisposable
    {
        public void Dispose()
        {
            if (creator._handler != handler)
            {
                return;
            }

            creator._handler = null;
            if (creator._isApplied)
            {
                Completion.Restore();
                creator._isApplied = false;
            }

            if (_active == creator)
            {
                _active = null;
            }
        }
    }
}

public sealed record CreatorData(string Name, string AgeId, string TraitId, string AmbitionId, string Appearance);

public sealed class CreatorCompletion(bool isConfirmed)
{
    public bool IsConfirmed { get; } = isConfirmed;

    public bool IsSkipped { get; private set; }

    public void SkipOriginal() => IsSkipped = true;
}
