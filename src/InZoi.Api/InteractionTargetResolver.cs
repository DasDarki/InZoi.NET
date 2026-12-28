using UE4SS.Objects;

namespace InZoi.Api;

internal sealed unsafe class InteractionTargetResolver
{
    private const string TalkContext = """{"isSelf":false}""";

    private readonly Handler _talk = new("B1TalkInteractionUIHandler", 56);
    private readonly Handler _interaction = new("B1InteractionUIHandler", 192);

    public InteractionMenuContext Resolve(InteractionMenuContext context, string json)
    {
        var handler = context.Kind == InteractionTargets.Characters && json == TalkContext ? _talk : _interaction;
        if (handler.FindTarget() is not { } target)
        {
            return context;
        }

        if (context.Kind != InteractionTargets.Characters)
        {
            return context.WithTarget(target.Get<UnrealStruct>("EntityID").Get<long>("Value"), GrowthStep.Unknown);
        }

        return target.TryAs<Character>(out var character) ? context.WithTarget(character.EntityId, character.GrowthStep) : context;
    }

    private sealed class Handler(string className, int targetOffset)
    {
        private UObject? _instance;

        public UObject? FindTarget()
        {
            if (_instance is not { IsValid: true })
            {
                _instance = UObject.FindFirst(className);
            }

            if (_instance is null)
            {
                return null;
            }

            var target = new UObject(*(ObjectHandle*)(_instance.Address + targetOffset));
            return target.IsValid ? target : null;
        }
    }
}
