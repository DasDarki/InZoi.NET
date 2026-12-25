using UE4SS;
using Xunit;

namespace InZoi.Api.Tests;

public sealed class EventTests : IDisposable
{
    private readonly InZoiGame _game = new(new Log("Test"), new FakeDispatcher(""));

    [Fact]
    public void DeliversEventsUntilUnsubscribed()
    {
        var emotions = new List<string>();
        var subscription = _game.GetZoi(42).Events.OnEmotionChanged(payload => emotions.Add(payload.ToEmotion));

        Receive(41, "Sad");
        Receive(42, "Curious");
        subscription.Dispose();
        Receive(42, "Calm");

        Assert.Equal(["Curious"], emotions);
    }

    public void Dispose() => _game.Dispose();

    private static void Receive(long zoi, string emotion)
    {
        EventBridge.Enqueue("emotion.changed", $$"""{"entity_id":{{zoi}},"to_emotion":"{{emotion}}"}""");
        EventBridge.DispatchPending();
    }
}
