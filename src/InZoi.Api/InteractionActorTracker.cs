using UE4SS;

namespace InZoi.Api;

internal sealed class InteractionActorTracker(InZoiGame game, Log log, Func<long, Character?> findCharacter)
{
    private const float RefreshInterval = 1;

    private Character? _character;
    private long _characterId;
    private float _secondsUntilRefresh;
    private bool _isRefreshing;
    private string? _lastFailure;

    public InteractionActor? Current { get; private set; }

    public void Tick(float deltaSeconds)
    {
        _secondsUntilRefresh -= deltaSeconds;
        if (_secondsUntilRefresh > 0 || _isRefreshing)
        {
            return;
        }

        _secondsUntilRefresh = RefreshInterval;
        _ = RefreshAsync();
    }

    public void Clear() => Current = null;

    internal async Task RefreshAsync()
    {
        _isRefreshing = true;
        try
        {
            var actor = await game.GetPlayerAsync();
            if (Current?.Id != actor.Id)
            {
                Current = null;
            }

            var list = await actor.Relationships.ListAsync();
            Current = new InteractionActor(
                actor.Id,
                GetGrowthStep(actor.Id),
                list.Relationships
                    .Where(relationship => relationship.TargetId is not null)
                    .ToDictionary(relationship => relationship.TargetId!.Id, InteractionRelationship.Create));
            _lastFailure = null;
        }
        catch (Exception exception)
        {
            Current = null;
            Report(exception);
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private GrowthStep GetGrowthStep(long id)
    {
        if (_characterId != id || _character is not { IsValid: true })
        {
            _character = findCharacter(id);
            _characterId = id;
        }

        return _character?.GrowthStep ?? GrowthStep.Unknown;
    }

    private void Report(Exception exception)
    {
        if (exception is CommandException or InvalidOperationException or TimeoutException || exception.Message == _lastFailure)
        {
            return;
        }

        _lastFailure = exception.Message;
        log.Error("Reading the relationships of the player failed", exception);
    }
}
