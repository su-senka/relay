using Shouldly;
using Relay.Infra.Persistence.Jobs;

namespace Relay.Unit.Jobs;

public sealed class HangfireDispatchContextTests
{
    [Fact]
    public void DispatchId_IsNull_WhenNoScopeActive()
    {
        var sut = new HangfireDispatchContext();

        sut.DispatchId.ShouldBeNull();
    }

    [Fact]
    public void BeginScope_SetsDispatchId_ThenRestoresOnDispose()
    {
        var sut = new HangfireDispatchContext();

        using (sut.BeginScope("outbox:42"))
        {
            sut.DispatchId.ShouldBe("outbox:42");
        }

        sut.DispatchId.ShouldBeNull();
    }

    [Fact]
    public void BeginScope_Nested_InnerWins_AndOuterIsRestored()
    {
        var sut = new HangfireDispatchContext();

        using (sut.BeginScope("job:100"))
        {
            sut.DispatchId.ShouldBe("job:100");

            using (sut.BeginScope("outbox:7"))
            {
                sut.DispatchId.ShouldBe("outbox:7");
            }

            sut.DispatchId.ShouldBe("job:100");
        }

        sut.DispatchId.ShouldBeNull();
    }

    [Fact]
    public async Task DispatchId_FlowsAcrossAwait_WithinScope()
    {
        var sut = new HangfireDispatchContext();

        using (sut.BeginScope("job:abc"))
        {
            await Task.Yield();
            sut.DispatchId.ShouldBe("job:abc");
        }
    }
}
